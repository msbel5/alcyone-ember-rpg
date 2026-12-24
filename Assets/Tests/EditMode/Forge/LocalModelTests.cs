using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Forge
{
    // FRP-21: each local model is found, switched off and given up on its own.
    public sealed class LocalModelTests
    {
        private string _dir;

        [SetUp]
        public void SetUp() => _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ember-models-" + Guid.NewGuid().ToString("N"))).FullName;

        [TearDown]
        public void TearDown() => Directory.Delete(_dir, true);

        [Test]
        public void EachModelIsFoundOnItsOwn_AndHalfACopyIsNoCopy()
        {
            var list = new[]
            {
                new ModelEntry("text", ModelPacks.Text, 4, "", ""),
                new ModelEntry("unet", "sdxl-turbo/unet/model.onnx", 3, "", ""),
                new ModelEntry("weights", "sdxl-turbo/unet/model.onnx.data", 5, "", ""),
            };
            var text = ModelPacks.Files(list, ModelPacks.Text);
            var pictures = ModelPacks.Files(list, ModelPacks.SdxlTurbo);
            string mine = Path.Combine(_dir, "mine"), game = Path.Combine(_dir, "game");
            Assert.That(pictures.Select(file => file.Id), Is.EqualTo(new[] { "unet", "weights" }));
            Assert.That(ModelPacks.RootOf(text, mine, game), Is.Null);
            Assert.That(ModelPacks.MissingBytes(pictures, mine), Is.EqualTo(8));

            Put(game, ModelPacks.Text, 4);
            Put(game, "sdxl-turbo/unet/model.onnx", 3);
            Put(game, "sdxl-turbo/unet/model.onnx.data", 4);
            Assert.That(ModelPacks.RootOf(text, mine, game), Is.EqualTo(game));
            Assert.That(ModelPacks.RootOf(pictures, mine, game), Is.Null, "one byte is missing");

            Put(mine, "sdxl-turbo/unet/model.onnx", 3);
            Put(mine, "sdxl-turbo/unet/model.onnx.data", 5);
            Assert.That(ModelPacks.RootOf(pictures, mine, game), Is.EqualTo(mine));
            Assert.That(ModelPacks.RootOf(text, mine, game), Is.EqualTo(game), "the text model did not move with the pictures");
            Assert.That(ModelPacks.RootOf(ModelPacks.Files(list, ModelPacks.Sd15), mine, game), Is.EqualTo(game), "no list, nothing to compare with");
        }

        [TestCase("", false, false)]
        [TestCase("--ember-text-off", true, false)]
        [TestCase("--ember-forge-off", false, true)]
        [TestCase("--ember-forge-off --ember-text-off", true, true)]
        public void TextAndPicturesAreSwitchedOffSeparately(string options, bool text, bool pictures)
            => Assert.That(ModelPacks.SwitchedOff(("ember.exe " + options).Split(' ')), Is.EqualTo((text, pictures)));

        [Test]
        public async Task AModelThatCannotDrawItsFirstPicture_IsLeftForTheNextOne()
        {
            var card = new Painter { Answers = { null, null } };
            var processor = new Painter();
            var forge = new LocalPictureForge(new[] { ("card", (IAssetForge)card), ("processor", (IAssetForge)processor) });
            Assert.That(forge.Status(), Is.EqualTo((ModelStage.Installed, "card", "")), "a file on disk is not a working model");

            var first = await forge.GenerateAsync(Ask("a"), CancellationToken.None);
            Assert.That((first.Success, first.Source), Is.EqualTo((true, "processor")));
            Assert.That(forge.Status(), Is.EqualTo((ModelStage.Working, "processor", "1.5 s")));
            await forge.GenerateAsync(Ask("b"), CancellationToken.None);
            Assert.That((card.Asked, processor.Asked), Is.EqualTo((1, 2)), "the card is not tried again");
        }

        [Test]
        public async Task OnceAModelWorks_OneBadPictureIsOnlyABadPicture_AndACancelIsNoFailure()
        {
            var card = new Painter { Answers = { new byte[] { 1 }, null, new byte[] { 1 } } };
            var processor = new Painter();
            var forge = new LocalPictureForge(new[] { ("card", (IAssetForge)card), ("processor", (IAssetForge)processor) });
            await forge.GenerateAsync(Ask("a"), CancellationToken.None);
            Assert.That((await forge.GenerateAsync(Ask("b"), CancellationToken.None)).FailureReason, Is.EqualTo("broken"));
            Assert.That((await forge.GenerateAsync(Ask("c"), CancellationToken.None)).Source, Is.EqualTo("card"));
            Assert.That(processor.Asked, Is.Zero);

            var fresh = new LocalPictureForge(new[] { ("card", (IAssetForge)new Painter()), ("processor", (IAssetForge)processor) });
            Assert.That(async () => await fresh.GenerateAsync(Ask("d"), new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
            Assert.That(fresh.Status(), Is.EqualTo((ModelStage.Installed, "card", "")));
        }

        [Test]
        public async Task WithOneModelOnly_ItsFailureIsShown_AndTheNextPictureMayStillWork()
        {
            var only = new Painter { Answers = { null, new byte[] { 1 } } };
            var forge = new LocalPictureForge(new[] { ("card", (IAssetForge)new Painter { Installed = false }), ("processor", (IAssetForge)only) });
            Assert.That((await forge.GenerateAsync(Ask("a"), CancellationToken.None)).Success, Is.False);
            Assert.That(forge.Status(), Is.EqualTo((ModelStage.Failed, "processor", "broken")));
            Assert.That((await forge.GenerateAsync(Ask("b"), CancellationToken.None)).Source, Is.EqualTo("processor"));
            Assert.That(forge.Status().Stage, Is.EqualTo(ModelStage.Working));

            var none = new LocalPictureForge(new[] { ("card", (IAssetForge)new Painter { Installed = false }) });
            Assert.That((none.IsAvailable(), none.Status().Stage), Is.EqualTo((false, ModelStage.NotInstalled)));
        }

        [Test]
        public void TheCutOutModelIsNeverFetched()
        {
            using (var matte = new OnnxImageMatteService(_dir, OnnxExecutionProviderPreference.CpuOnly))
                Assert.That(() => matte.Matte(new byte[16], 2, 2), Throws.Exception);
            Assert.That(Directory.EnumerateFileSystemEntries(_dir), Is.Empty, "asking for it wrote nothing");
        }

        private static void Put(string root, string path, int length)
        {
            string file = ModelManifest.ResolvePath(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, new byte[length]);
        }

        private static AssetGenerationRequest Ask(string id) => new AssetGenerationRequest(id, AssetSubjectKind.Npc,
            WorldStyle.DarkFantasyGrim, WorldGenre.Survival, "ember", id, 64, 64, 7, id, "");

        // Fails when the next answer is null, draws when it is not, and draws when nobody prepared an answer.
        private sealed class Painter : IAssetForge
        {
            public bool Installed = true;
            public int Asked;
            public readonly List<byte[]> Answers = new List<byte[]>();

            public bool IsAvailable() => Installed;

            public Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancel)
            {
                cancel.ThrowIfCancellationRequested();
                byte[] answer = Asked < Answers.Count ? Answers[Asked] : new byte[] { 1 };
                Asked++;
                return Task.FromResult(answer == null ? AssetGenerationResult.Failed(request.RequestId, "broken")
                    : new AssetGenerationResult(request.RequestId, answer, "image/png", 1500, true, ""));
            }
        }
    }
}
