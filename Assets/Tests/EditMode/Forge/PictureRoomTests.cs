using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Forge
{
    /// <summary>FRP-37A, TUR-02: a card without room for the painter ends the whole game when it is tried. So it is asked
    /// first, a picture waits for its room as one single request, and everything else goes on.</summary>
    public sealed class PictureRoomTests
    {
        private const int Moment = 1400; // longer than the pause between two looks at the card

        [Test]
        public async Task WithTooLittleRoom_NothingIsOpened_AndOneRequestWaitsUntilThereIsSome()
        {
            var card = new Card(8000, budget: 3200, used: 900);
            var painter = new Painter(5000);
            var forge = Forge(card, painter);
            using (var manager = new GenerationManager(forge, resourceProbe: card, hasRoom: forge.HasRoom))
            {
                var first = manager.GenerateAsync(Ask("a"), AssetForgePriority.PlayerFacing, CancellationToken.None);
                var twice = manager.GenerateAsync(Ask("a"), AssetForgePriority.Background, CancellationToken.None);
                await Task.Delay(Moment);
                Assert.That((painter.Asked, first.IsCompleted, twice.IsCompleted), Is.EqualTo((0, false, false)));
                var (stage, model, why) = forge.Status();
                Assert.That((stage, model), Is.EqualTo((ModelStage.Waiting, "card")));
                Assert.That(why, Does.Contain("2.2 GB").And.Contain("free"), "the player can read why");
                Assert.That(card.Asked, Is.LessThan(12), "the card is not asked in every frame");

                card.Budget = 7600; // the other program is closed
                Assert.That((await first).Success && (await twice).Success, Is.True);
                Assert.That(painter.Asked, Is.EqualTo(1), "one picture for both");
                Assert.That(forge.Status().Stage, Is.EqualTo(ModelStage.Working));
            }
        }

        [Test]
        public async Task RoomThatIsTakenAwayWhileItDraws_StopsThePicture_AndItIsBegunAgainLater()
        {
            var card = new Card(8000, budget: 7600, used: 900);
            var painter = new Painter(5000) { WhileItDraws = () => card.Budget = 3000 };
            var room = new PictureRoom(card) { PauseSeconds = 1f };
            painter.Room = room;
            var forge = new LocalPictureForge(new[] { ("card", (IAssetForge)painter), ("processor", (IAssetForge)new Painter(0)) }, room);
            using (var manager = new GenerationManager(forge, resourceProbe: card, hasRoom: forge.HasRoom))
            {
                var picture = manager.GenerateAsync(Ask("a"), AssetForgePriority.PlayerFacing, CancellationToken.None);
                await Task.Delay(Moment);
                Assert.That((painter.Asked, picture.IsCompleted, forge.Status().Stage), Is.EqualTo((1, false, ModelStage.Waiting)), "it is no failure of the model");
                painter.WhileItDraws = null;
                card.Budget = 7600;
                var result = await picture;
                Assert.That((result.Success, result.Source, painter.Asked), Is.EqualTo((true, "card", 2)));
            }
        }

        [Test]
        public async Task ACardThatCannotBeRead_IsNotTried_AndACancelLeavesNothingBehind()
        {
            var card = new Card(8000, 7600, 900) { Known = false };
            var painter = new Painter(5000);
            var forge = Forge(card, painter);
            using (var manager = new GenerationManager(forge, resourceProbe: card, hasRoom: forge.HasRoom))
            using (var gone = new CancellationTokenSource())
            {
                var picture = manager.GenerateAsync(Ask("a"), AssetForgePriority.PlayerFacing, gone.Token);
                await Task.Delay(Moment);
                Assert.That((painter.Asked, forge.Status().Stage), Is.EqualTo((0, ModelStage.Waiting)));
                Assert.That(forge.Status().Detail, Does.Contain("cannot be read"));
                gone.Cancel(); // the player went somewhere else
                Assert.That(async () => await picture, Throws.InstanceOf<OperationCanceledException>());
                card.Known = true;
                var other = manager.GenerateAsync(Ask("b"), AssetForgePriority.PlayerFacing, CancellationToken.None);
                Assert.That((await other).RequestId, Is.EqualTo("b"));
                Assert.That(painter.Drawn, Is.EqualTo(new[] { "b" }), "nobody draws what nobody waits for");
            }
        }

        [Test]
        public async Task ACardThatIsTooSmallForever_IsLeftForAModelThatFits()
        {
            var card = new Card(4096, budget: 3600, used: 600);
            var large = new Painter(5000);
            var small = new Painter(1650);
            var forge = new LocalPictureForge(new[] { ("large", (IAssetForge)large), ("small", (IAssetForge)small) }, new PictureRoom(card));
            Assert.That(forge.HasRoom(), Is.True);
            Assert.That((await forge.GenerateAsync(Ask("a"), CancellationToken.None)).Source, Is.EqualTo("small"));
            Assert.That(large.Asked, Is.Zero);
        }

        [Test]
        public async Task WithRoom_OrOnTheProcessor_NothingChanges()
        {
            var card = new Card(8000, budget: 7400, used: 900);
            var painter = new Painter(5000);
            var forge = Forge(card, painter);
            Assert.That(forge.HasRoom(), Is.True);
            Assert.That((await forge.GenerateAsync(Ask("a"), CancellationToken.None)).Source, Is.EqualTo("card"));
            card.Budget = 0;
            var slow = new LocalPictureForge(new[] { ("processor", (IAssetForge)new Painter(0)) }, new PictureRoom(card));
            Assert.That(slow.HasRoom(), Is.True, "the processor has its own memory");
        }

        /// <summary>What a part really took is remembered for the next time.</summary>
        [Test]
        public void TheRoomLearnsWhatAPartTakes()
        {
            var card = new Card(8000, budget: 7400, used: 900);
            var room = new PictureRoom(card);
            Assert.That(room.For(Part(5000)).Fits, Is.True);
            card.Used = 900 + 6200;
            room.Learn(Part(5000), 900);
            card.Used = 900;
            Assert.That(room.For(Part(5000)).Fits, Is.False);
            Assert.That(room.For(Part(5000)).Ever, Is.True);
        }

        /// <summary>Found in the game: the figure model was opened while the painter drew. Its gigabyte counted as the painter's, and nobody was painted any more.</summary>
        [Test]
        public void WhatAnotherProgramTookMeanwhile_IsNotHeldAgainstAPartForEver()
        {
            var card = new Card(8192, budget: 8019, used: 1400);
            var room = new PictureRoom(card) { PatienceSeconds = 0.3f };
            var network = new PicturePart("network", 4898, 1250);
            card.Used = 1400 + 4898 + 1250 + 1000;
            room.Learn(network, 1400);
            card.Used = 1400;
            Assert.That(room.For(network).Fits, Is.False);
            Thread.Sleep(400);
            Assert.That(room.For(network).Fits, Is.True, "it is tried again with what it is known to take");

            var small = new PicturePart("small", 1000, 200);
            card.Used = 6000;
            room.LearnTooLittle(small); // that is no guess
            Assert.That(room.For(small).Fits, Is.False);
            Thread.Sleep(400);
            Assert.That(room.For(small).Fits, Is.False);
        }

        [Test]
        public void WhileTheFigureModelIsAtIt_ThePainterHoldsBack_AndSaysNothing()
        {
            var forge = Forge(new Card(8000, budget: 7600, used: 900), new Painter(5000));
            PictureRoom.Turn.Wait();
            try { Assert.That((forge.HasRoom(), forge.Status().Stage), Is.EqualTo((false, ModelStage.Installed))); }
            finally { PictureRoom.Turn.Release(); }
            Assert.That(forge.HasRoom(), Is.True);
        }

        /// <summary>Found in the game: 6523 MB were free, 6532 were asked for with the margin, and two people were never painted.</summary>
        [Test]
        public void WhereOnlyTheMarginIsMissing_ItWaitsAWhile_AndNotForEver()
        {
            var card = new Card(8192, budget: 8019, used: 1496); // 6523 free
            var room = new PictureRoom(card) { PatienceSeconds = 0.3f };
            PicturePart network = new PicturePart("network", 4898, 1250), words = new PicturePart("words", 2650, 250);
            Assert.That(room.For(words).Fits, Is.True);
            Assert.That(room.For(words, network).Fits, Is.False, "the place on screen comes first");
            Thread.Sleep(400);
            Assert.That(room.For(words, network).Fits, Is.True);
            Assert.That(room.For(words).Fits && room.For(network).Fits, Is.True, "the same picture opens one part after the other");

            card.Used = 2400; // now the network itself has no room
            Assert.That(room.For(network).Fits, Is.False);
            Thread.Sleep(400);
            Assert.That(room.For(network).Fits, Is.False, "that is never waived");
        }

        private static LocalPictureForge Forge(Card card, Painter painter)
            => new LocalPictureForge(new[] { ("card", (IAssetForge)painter), ("processor", (IAssetForge)new Painter(0)) }, new PictureRoom(card));

        private static AssetGenerationRequest Ask(string id) => new AssetGenerationRequest(id, AssetSubjectKind.Npc,
            WorldStyle.DarkFantasyGrim, WorldGenre.Survival, "ember", id, 64, 64, 7, id, "");

        private static PicturePart Part(long mb) => new PicturePart("large", mb, mb / 10);

        private sealed class Card : IResourceProbe
        {
            public volatile int Budget, Used, Asked;
            public volatile bool Known = true;
            private readonly int _card;

            public Card(int card, int budget, int used) => (_card, Budget, Used) = (card, budget, used);

            public VideoMemory Video()
            {
                Asked++;
                return Known ? new VideoMemory(_card, Budget, Used) : default;
            }

            public long AvailableVideoMemoryMb() => long.MaxValue;
            public long AvailableSystemMemoryMb() => long.MaxValue;
        }

        private sealed class Painter : IAssetForge, IGraphicsLoad
        {
            public int Asked;
            public Action WhileItDraws;
            public PictureRoom Room;
            public readonly List<string> Drawn = new List<string>();

            public Painter(long partMb) => Parts = partMb == 0 ? Array.Empty<PicturePart>() : new[] { new PicturePart("small", 100, 200), Part(partMb) };

            public IReadOnlyList<PicturePart> Parts { get; }
            public bool IsAvailable() => true;

            public Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancel)
            {
                cancel.ThrowIfCancellationRequested();
                Asked++;
                WhileItDraws?.Invoke();
                if (Room != null && !Room.For(Parts).Fits) return Task.FromResult(AssetGenerationResult.Failed(request.RequestId, PictureRoom.TooLittle));
                Drawn.Add(request.RequestId);
                return Task.FromResult(new AssetGenerationResult(request.RequestId, new byte[] { 1 }, "image/png", 1500, true, ""));
            }
        }
    }
}
