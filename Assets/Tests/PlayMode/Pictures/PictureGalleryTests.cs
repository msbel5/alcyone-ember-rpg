using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.CharacterCreation;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.Forge;
using EmberCrpg.Tests.PlayMode.Support;
using EmberCrpg.Ui.Foundation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Pictures
{
    /// <summary>
    /// FRP-23 ART-01 and ART-02 with a painter that answers when the test says so: one picture is one request, the next
    /// visit finds it on the disk, and a late one never lands on the wrong face.
    /// </summary>
    public sealed class PictureGalleryTests
    {
        private sealed class SlowPainter : IAssetForge
        {
            public readonly List<(AssetGenerationRequest Request, TaskCompletionSource<AssetGenerationResult> Answer)> Asked
                = new List<(AssetGenerationRequest, TaskCompletionSource<AssetGenerationResult>)>();
            public bool Ready = true;

            public bool IsAvailable() => Ready;

            public Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancellationToken)
            {
                Asked.Add((request, new TaskCompletionSource<AssetGenerationResult>()));
                return Asked[Asked.Count - 1].Answer.Task;
            }

            public void Paints(int which, byte[] png) => Asked[which].Answer.SetResult(
                new AssetGenerationResult(Asked[which].Request.RequestId, png, "image/png", 1, true, "", source: "a test"));

            public void Fails(int which) => Asked[which].Answer.SetResult(AssetGenerationResult.Failed(Asked[which].Request.RequestId, "no paint"));
        }

        private string _folder;
        private SlowPainter _painter;
        private NpcPortraitGallery _gallery;
        private Sprite _sketch;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "ember-gallery-" + Guid.NewGuid().ToString("N"));
            ForgeLocator.SetAssetForge(_painter = new SlowPainter());
            _gallery = new NpcPortraitGallery(_folder);
        }

        [TearDown]
        public void TearDown()
        {
            _gallery.Dispose();
            ForgeLocator.Clear();
            UiSurfaceLocator.Clear();
            EmberWorldGenIntent.PlayerPortraitPng = null;
            for (int tries = 0; Directory.Exists(_folder); tries++) // the last picture may still be on its way to the disk
                try { Directory.Delete(_folder, true); }
                catch (IOException) when (tries < 40) { Thread.Sleep(50); }
        }

        private static AssetGenerationRequest Face(ulong person)
            => new NpcLikeness(new WorldProfile(WorldStyle.LowFantasy, WorldGenre.Survival, 7u, 100, 4, 3, 50, "grim", "survival", "crossroads"),
                27, person, "npc_guard", "art_guard_watchman").Portrait;

        private (Sprite Picture, PictureState State) Look(AssetGenerationRequest at) => _gallery.Look(at,
            () => _sketch = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 2, 2), Vector2.zero));

        // The width tells the pictures apart.
        private static byte[] Png(int width)
        {
            var texture = new Texture2D(width, 4);
            var png = texture.EncodeToPNG();
            Object.Destroy(texture);
            return png;
        }

        private static IEnumerator Until(Func<bool> done, string what)
        {
            for (float since = Time.realtimeSinceStartup; !done();)
            {
                Assert.That(Time.realtimeSinceStartup - since, Is.LessThan(10f), "waited in vain for " + what);
                yield return null;
            }
        }

        private string[] OnDisk => Directory.Exists(_folder) ? Directory.GetFiles(_folder, "*.png", SearchOption.AllDirectories) : new string[0];

        [UnityTest]
        public IEnumerator LegacyPainting_ReplacesTheLibrarySketch_EvenIfDiskFinishesAfterSpawn()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var figures = typeof(ForgeLocator).Assembly.GetType("EmberCrpg.Presentation.Ember.Forge.LocalFigureSprites", true);
            string name = "legacy_" + Guid.NewGuid().ToString("N");
            var request = (AssetGenerationRequest)figures.GetMethod("FigureRequest", flags).Invoke(null, new object[] { name, true });
            var disk = new AssetForgeCache(Path.Combine(_folder, "local-figures"));
            disk.Write(request, new AssetGenerationResult(request.RequestId, Png(12), "image/png", 1, true, ""));
            var actor = new GameObject("Slow library read");
            var picture = actor.AddComponent<SpriteRenderer>();
            var sketch = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 2, 2), Vector2.zero);
            try
            {
                var ready = (Sprite)figures.GetMethod("Look", flags).Invoke(null, new object[] { name, false, _folder });
                picture.sprite = ready != null ? ready : sketch;
                RuntimeFigureBody.On(actor, picture, name, 1.8f, false);
                var body = actor.GetComponent<RuntimeFigureBody>();
                var refresh = typeof(RuntimeFigureBody).GetMethod("TryPainting", BindingFlags.NonPublic | BindingFlags.Instance);
                var pending = typeof(RuntimeFigureBody).GetField("_needsPainting", BindingFlags.NonPublic | BindingFlags.Instance);
                yield return Until(() =>
                {
                    if ((bool)pending.GetValue(body)) refresh.Invoke(body, null);
                    return picture.sprite != sketch;
                }, "the original painting");
                Assert.That(picture.sprite.name, Is.EqualTo(request.RequestId));
                Assert.That(_painter.Asked, Is.Empty);
            }
            finally
            {
                ((IDictionary)figures.GetField("Pictures", flags).GetValue(null)).Remove(name);
                if (picture.sprite != null && picture.sprite != sketch)
                {
                    Object.Destroy(picture.sprite.texture);
                    Object.Destroy(picture.sprite);
                }
                Object.Destroy(sketch);
                Object.Destroy(actor);
            }
        }

        [UnityTest]
        public IEnumerator Lightweight_ReusesLocalFigure_AndOnlyRefreshesTheUnfinishedPortrait()
        {
            // An isolated cache and unique figure keep the player's drawings out of this test.
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var figures = typeof(ForgeLocator).Assembly.GetType("EmberCrpg.Presentation.Ember.Forge.LocalFigureSprites", true);
            string name = "test_" + Guid.NewGuid().ToString("N");
            var request = (AssetGenerationRequest)figures.GetMethod("RequestFor", flags).Invoke(null, new object[] { name });
            var disk = new AssetForgeCache(Path.Combine(_folder, "local-figures"));
            disk.Write(request, new AssetGenerationResult(request.RequestId, Png(12), "image/png", 1, true, ""));
            var lookup = figures.GetMethod("Look", flags);
            Sprite Street() => (Sprite)lookup.Invoke(null, new object[] { name, false, _folder });

            var painted = Face(17);
            Look(painted);
            yield return Until(() => _painter.Asked.Count == 1, "the portrait");
            _painter.Paints(0, Png(8));
            yield return Until(() => Look(painted).State == PictureState.Painted, "the finished portrait");
            var finished = Look(painted).Picture;
            _painter.Ready = false;
            var waiting = Face(18);
            int sketches = 0;
            Sprite body = null;
            Sprite Sketch()
            {
                sketches++;
                var source = body == null ? Texture2D.whiteTexture : body.texture;
                return Sprite.Create(source, new Rect(0, 0, 2, 2), Vector2.zero);
            }

            try
            {
                var initial = _gallery.Look(waiting, Sketch).Picture;
                yield return Until(() => (body = Street()) != null, "the saved street figure without a model");
                var updated = _gallery.Look(waiting, Sketch).Picture;
                Assert.That(updated, Is.Not.SameAs(initial));
                Assert.That(updated.texture, Is.SameAs(body.texture));
                for (int i = 0; i < 30; ++i)
                {
                    Assert.That(Street(), Is.SameAs(body));
                    Assert.That(_gallery.Look(waiting, Sketch).Picture, Is.SameAs(updated));
                    Assert.That(_gallery.Look(painted, Sketch).Picture, Is.SameAs(finished));
                }
                Assert.That(sketches, Is.EqualTo(2));
                Assert.That(_painter.Asked.Count, Is.EqualTo(1), "only the first portrait requested paint");
            }
            finally
            {
                ((IDictionary)figures.GetField("Pictures", flags).GetValue(null)).Remove(name);
                if (body != null) { Object.Destroy(body.texture); Object.Destroy(body); }
            }
        }

        [UnityTest]
        public IEnumerator APicture_IsAskedForOnce_AndTheNextVisitFindsItOnTheDisk()
        {
            var face = Face(12);
            Assert.That(Look(face).State, Is.EqualTo(PictureState.Waiting));
            yield return Until(() => _painter.Asked.Count == 1, "the request");
            for (int i = 0; i < 30; i++)
            {
                Assert.That(Look(face), Is.EqualTo((_sketch, PictureState.Waiting)));
                yield return null;
            }
            _painter.Paints(0, Png(6));
            yield return Until(() => Look(face).State == PictureState.Painted, "the painting");
            Assert.That(Look(face).Picture.texture.width, Is.EqualTo(6));
            yield return Until(() => OnDisk.Length == 1, "the file");
            Assert.That(ForgeLocator.PictureSource, Is.EqualTo("a test"));

            _gallery.Dispose();
            _gallery = new NpcPortraitGallery(_folder);
            _painter.Ready = false;
            yield return Until(() => Look(face).State == PictureState.Painted, "the painting from the disk");
            Assert.That(Look(face).Picture.texture.width, Is.EqualTo(6));
            Assert.That(_painter.Asked.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator AFailedOrDamagedPicture_IsPaintedAgain_OnlyWhenThePlayerSaysSo()
        {
            var face = Face(12);
            Look(face);
            yield return Until(() => _painter.Asked.Count == 1, "the request");
            _painter.Fails(0);
            yield return Until(() => Look(face).State == PictureState.Failed, "the failure");
            for (int i = 0; i < 30; i++) { Look(face); yield return null; }
            Assert.That((_painter.Asked.Count, Look(face).Picture), Is.EqualTo((1, _sketch)));
            _gallery.DrawAgain(face);
            _gallery.DrawAgain(face); // twice in one frame is still one picture
            yield return Until(() => _painter.Asked.Count == 2, "the second request");
            _painter.Paints(1, Png(6));
            yield return Until(() => Look(face).State == PictureState.Painted && OnDisk.Length == 1, "the painting");
            _gallery.DrawAgain(face);
            yield return null;
            Assert.That(_painter.Asked.Count, Is.EqualTo(2), "a good picture is not painted over");

            // Half a file is noticed. The sketch stands in for it, and nothing is paid for without a word from the player.
            _gallery.Dispose();
            File.WriteAllBytes(OnDisk[0], File.ReadAllBytes(OnDisk[0]).Take(20).ToArray());
            _gallery = new NpcPortraitGallery(_folder);
            yield return Until(() => Look(face).State == PictureState.Damaged, "the damage to be noticed");
            for (int i = 0; i < 30; i++) { Look(face); yield return null; }
            Assert.That((_painter.Asked.Count, Look(face).Picture), Is.EqualTo((2, _sketch)));
            _gallery.DrawAgain(face);
            yield return Until(() => _painter.Asked.Count == 3, "the third request");
            _painter.Paints(2, Png(8));
            yield return Until(() => Look(face).State == PictureState.Painted, "the new painting");
            Assert.That(Look(face).Picture.texture.width, Is.EqualTo(8));
        }

        [UnityTest]
        public IEnumerator OnlySoManyPaintingsStayInMemory_AndTheRestComesBackFromTheDisk()
        {
            for (int i = 0; i < 30; i++)
            {
                int person = i;
                Look(Face((ulong)person));
                yield return Until(() => _painter.Asked.Count == person + 1, "request " + person);
                _painter.Paints(person, Png(4 + person));
                yield return Until(() => Look(Face((ulong)person)).State == PictureState.Painted && OnDisk.Length == person + 1, "painting " + person);
            }
            Assert.That(_gallery.Paintings, Is.EqualTo(NpcPortraitGallery.MostPainted));
            yield return Until(() => Look(Face(0)).State == PictureState.Painted, "the first one again");
            Assert.That((Look(Face(0)).Picture.texture.width, _painter.Asked.Count), Is.EqualTo((4, 30)));
        }

        [UnityTest]
        public IEnumerator AnAnswerThatComesAfterTheWorldIsGone_ChangesNothing()
        {
            Look(Face(12));
            yield return Until(() => _painter.Asked.Count == 1, "the request");
            _gallery.Dispose();
            _painter.Paints(0, Png(6));
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That((_gallery.Paintings, OnDisk.Length), Is.EqualTo((0, 0)));
        }

        [UnityTest]
        public IEnumerator FourRollsOfTheFace_AnsweredBackwards_LeaveTheLastOne()
        {
            UiSurfaceLocator.Clear();
            UiSurfaceLocator.Register(new TestUiSurface());
            var creation = CharacterCreationController.CreateForTests(42u, "{ invalid json }");
            creation.SetCommanderIdentity("Aria", "42", "tactician");
            creation.Continue();
            creation.SetWorldMood("grim");
            creation.SetPlayerCalling("survival");
            creation.SetFateBegins("crossroads");
            for (int i = 0; i < 10; i++) creation.SelectAnswerByIndex(i % 3);
            creation.SelectBirthsign("the_ember");
            creation.Continue();
            creation.RollAllAttributes();
            creation.KeepThisRoll();
            creation.Continue();
            creation.SelectClass("mage");
            creation.SelectAlignment("neutral_good");
            creation.ToggleSkill("insight");
            creation.ToggleSkill("deception");
            creation.Continue();
            Assert.That(creation.CurrentStep, Is.EqualTo(CharacterCreationController.CreationStep.Portrait));
            for (int roll = 1; roll <= 4; roll++)
            {
                int asked = roll;
                yield return Until(() => _painter.Asked.Count == asked, "request " + asked);
                if (roll < 4) creation.RerollPortrait();
            }
            Assert.That(_painter.Asked.Select(a => a.Request.Seed).Distinct().Count(), Is.EqualTo(4), "four faces");
            var faces = Enumerable.Range(0, 4).Select(i => Png(4 + i)).ToArray();
            for (int i = 3; i >= 0; i--)
            {
                _painter.Paints(i, faces[i]);
                yield return null;
                yield return null;
                Assert.That(EmberWorldGenIntent.PlayerPortraitPng, Is.EqualTo(faces[3]), $"after answer {i + 1}");
            }
            Object.Destroy(creation.gameObject);
        }
    }
}
