using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Generation;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.CharacterCreation;
using EmberCrpg.Simulation.CharacterCreation;
using EmberCrpg.Simulation.Forge;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Tests.EditMode.Forge
{
    /// <summary>FRP-23: what a picture shows follows from the person, the thing or the event it stands for.</summary>
    public sealed class PictureTests
    {
        private static readonly string Root = FindRoot();
        private static readonly string[] Signs = CharacterCreationCatalog.Birthsigns.Select(sign => sign.Id).ToArray();
        private static readonly string[] Alignments =
            { "lawful_good", "neutral_good", "chaotic_good", "lawful_neutral", "true_neutral", "chaotic_neutral", "lawful_evil", "neutral_evil", "chaotic_evil" };
        private static readonly string[] Classes = { "warrior", "mage", "rogue", "scholar", "diplomat", "wanderer" };

        private static string FindRoot()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
                    if (File.Exists(Path.Combine(folder.FullName, Database))) return folder.FullName;
            return null;
        }

        private const string Database = "Assets/Resources/GeneratedAssets/GeneratedAssetDatabase.asset";

        private static WorldProfile Profile(WorldStyle style = WorldStyle.DarkFantasyGrim, WorldGenre genre = WorldGenre.Survival)
            => new WorldProfile(style, genre, 7, 1000, 4, 4, 100, "grim", "survival", "tavern");

        // Every picture that a person of the given role may wear: role -> file names.
        private static ILookup<string, string> People()
        {
            Assume.That(Root, Is.Not.Null, "the project folder is not here");
            var records = Regex.Split(File.ReadAllText(Path.Combine(Root, Database)).Replace("\r\n", "\n"), "(?m)^  - stableId: ").Skip(1);
            return records.Where(record => record.StartsWith("characterbillboard-"))
                .Select(record => (Role: Regex.Match(record, "(?m)^      role: (.*)$").Groups[1].Value.Trim(),
                    File: Path.GetFileNameWithoutExtension(Regex.Match(record, "(?m)^    spritePath: (.*)$").Groups[1].Value.Trim())))
                .Where(row => Enum.TryParse(row.Role, true, out NpcRole _))
                .ToLookup(row => row.Role, row => row.File);
        }

        [Test]
        public void EveryFigureInTheStreet_IsOnePersonThatTheWordsKnow_AndNoTradeHasOnlyOneFace()
        {
            var people = People();
            foreach (var figure in people.SelectMany(role => role).Distinct())
            {
                Assert.That(FigureLooks.Knows(figure), figure);
                Assert.That(File.Exists(Path.Combine(Root, "Assets/StreamingAssets/Generated/Core", figure + ".png")), figure);
            }
            foreach (NpcRole role in Enum.GetValues(typeof(NpcRole)))
            {
                string name = role.ToString().ToLowerInvariant();
                if (role == NpcRole.None) continue;
                Assert.That(people[name].Distinct().Count(), Is.GreaterThan(1), name);
                Assert.That(people[name].Intersect(new[] { "npc_healer", "npc_innkeeper", "npc_noble", "npc_scholar" }), Is.Empty, "two people in one picture");
            }
        }

        [Test]
        public void APerson_KeepsTheirFace_AndLooksLikeTheirFigure()
        {
            var first = new NpcLikeness(Profile(), 27, 12, "npc_guard", "art_guard_watchman", BiomeKind.Tundra);
            var again = new NpcLikeness(Profile(), 27, 12, "npc_guard", "art_guard_watchman", BiomeKind.Tundra);
            Assert.That((again.Key, again.Portrait.Prompt, again.Tint), Is.EqualTo((first.Key, first.Portrait.Prompt, first.Tint)));
            Assert.That(PromptComposers.CacheKey(again.Portrait), Is.EqualTo(PromptComposers.CacheKey(first.Portrait)));
            Assert.That(first.Portrait.Prompt, Does.Contain("a man with a full brown beard, wearing a blue kettle helmet").And.Contain("snow on the shoulders"));

            var namesake = new NpcLikeness(Profile(), 27, 13, "npc_guard", "art_guard_watchman", BiomeKind.Tundra);
            var otherPast = new NpcLikeness(Profile(), 28, 12, "npc_guard", "art_guard_watchman", BiomeKind.Tundra);
            Assert.That(new[] { first.Key, namesake.Key, otherPast.Key }, Is.Unique);
            Assert.That(new[] { first, namesake, otherPast }.Select(likeness => PromptComposers.CacheKey(likeness.Portrait)), Is.Unique);
        }

        [Test]
        public void ThePlayer_LooksTheWayTheyChose_AndAnotherRollChangesOnlyTheFace()
        {
            var answers = new[] { "a", "b", "c", "a", "a", "b", "b", "b", "a", "b" };
            var kiln = PlayerLikeness.Describe("diplomat", "the_kiln", "neutral_good", answers, WorldStyle.HighFantasy, 82);
            Assert.That(PlayerLikeness.Describe("diplomat", "the_kiln", "neutral_good", answers, WorldStyle.HighFantasy, 82).ToCanonicalJson(),
                Is.EqualTo(kiln.ToCanonicalJson()));
            var faces = Enumerable.Range(0, 1000).Select(roll =>
                PlayerLikeness.Describe("diplomat", "the_kiln", "neutral_good", answers, WorldStyle.HighFantasy, 82u + (uint)roll)).ToList();
            Assert.That(faces.Select(face => face.ClothingStyle + face.Accessory + face.MoodKeywords[0] + face.DistinctiveFeatures[2] + face.DistinctiveFeatures[3]).Distinct().Count(), Is.EqualTo(1));
            Assert.That(faces.Select(face => face.ArchetypeId + face.DistinctiveFeatures[0] + face.DistinctiveFeatures[1]).Distinct().Count(), Is.EqualTo(48), "every mixture of 2 x 3 x 8 comes up");
            Assert.That(faces[1].ToCanonicalJson(), Is.Not.EqualTo(faces[0].ToCanonicalJson()), "the very next roll is another face");

            var thief = PlayerLikeness.Describe("rogue", "the_wisp", "chaotic_neutral", new[] { "a", "b", "c", "a", "a", "c", "b", "b", "a", "b" }, WorldStyle.HighFantasy, 82);
            Assert.That(PortraitPromptBuilder.Build(kiln), Does.Contain("a frost-scarred cheek").And.Contain("a dark cloak with a silver clasp").And.Contain("a fired clay kiln pendant"));
            Assert.That(PortraitPromptBuilder.Build(thief), Does.Contain("a knife scar on the chin").And.Contain("a hooded cloak").And.Contain("a silver wisp charm"));
        }

        [Test]
        public void EveryLook_CanBeSaved_AndAModelMayAddOneThingOnly()
        {
            var manifest = GenericNpcBaseManifest.CreateDefault();
            foreach (var role in Classes)
                foreach (var sign in Signs)
                    foreach (var alignment in Alignments)
                        foreach (var answer in new[] { "a", "b", "c" })
                        {
                            var look = PlayerLikeness.Describe(role, sign, alignment, Enumerable.Repeat(answer, 10).ToArray(), WorldStyle.SteampunkRevolution, 5);
                            Assert.That(NpcPromptJsonValidator.TryValidate(look.ToCanonicalJson(), manifest, out _, out var why), why);
                            look = PlayerLikeness.WithDetail(look, " A thin silver earring.\n");
                            Assert.That(look.DistinctiveFeatures.Last(), Is.EqualTo("a thin silver earring"));
                            Assert.That(NpcPromptJsonValidator.TryValidate(look.ToCanonicalJson(), manifest, out _, out why), why);
                        }
            var own = PlayerLikeness.Describe("mage", "the_ash", "true_neutral", null, WorldStyle.LowFantasy, 5);
            foreach (var chatter in new[] { null, "", "Sure! Here is a detail: he wears a ring", "{\"a\":1}", "one two three four five six seven", "3 rings" })
                Assert.That(PlayerLikeness.WithDetail(own, chatter), Is.SameAs(own), chatter);
            Assert.That(PlayerLikeness.InShort(own.ToCanonicalJson()), Does.StartWith("a ").And.EndsWith("in a chalk-marked dark blue robe"));
            Assert.That(PlayerLikeness.InShort(null), Is.EqualTo("a hooded traveller"));
        }

        // The painter reads 77 pieces of a sentence and drops the rest without a word.
        [Test]
        public void NoDescription_IsLongerThanThePainterReads()
        {
            var people = People();
            string words = Path.Combine(Root, "Assets/StreamingAssets/Models/sdxl-turbo/tokenizer/vocab.json");
            Assume.That(File.Exists(words), "the picture model is not on this computer");
            var type = typeof(PromptComposers).Assembly.GetType("EmberCrpg.Simulation.Forge.ClipBpeTokenizer");
            var reader = type.GetMethod("LoadFromVocab").Invoke(null, new object[] { words });
            var cut = type.GetMethod("Tokenize");
            var longest = new Dictionary<string, (int Pieces, string Text)>();
            void Read(string kind, string prompt)
            {
                var pieces = (long[])cut.Invoke(reader, new object[] { prompt, 200, 49406, 49407 });
                int count = Array.IndexOf(pieces, 49407L) + 1;
                if (!longest.TryGetValue(kind, out var most) || count > most.Pieces) longest[kind] = (count, prompt);
            }

            var styles = (WorldStyle[])Enum.GetValues(typeof(WorldStyle));
            var figures = people.SelectMany(role => role).Distinct().ToArray();
            for (int i = 0; i < 3000; i++)
                Read("person", new NpcLikeness(Profile(styles[i % styles.Length]), i, (ulong)i * 31, "npc_guard", figures[i % figures.Length], (BiomeKind)(i / 7 % 8 + 1)).Portrait.Prompt);
            for (int i = 0; i < 3000; i++)
                Read("player", ImageGenKindTemplate.For(AssetKind.Portrait).PromptScaffold.Replace("{subject}", PortraitPromptBuilder.Build(
                    PlayerLikeness.WithDetail(PlayerLikeness.Describe(Classes[i % 6], Signs[i / 6 % 12], Alignments[i / 5 % 9],
                        Enumerable.Repeat(((char)('a' + i / 11 % 3)).ToString(), 10).ToArray(), styles[i % 5], (uint)i), "a thin silver earring"))));
            foreach (WorldGenre genre in Enum.GetValues(typeof(WorldGenre)))
                foreach (var thing in new[] { "worn_iron_sword", "forged_iron_sword", "tarnished_delve_key" })
                    Read("thing", StoryPictures.Keepsake(Adventure(genre: genre), thing).Prompt);
            for (int i = 0; i < 1000; i++)
                Read("scene", StoryPictures.Ending(Ended(i % 2 == 0, PlayerLikeness.Describe(Classes[i % 6], "the_ash", "true_neutral", null, styles[i % 5], (uint)i), styles[i % 5]),
                    (BiomeKind)(i / 3 % 8 + 1)).Prompt);
            foreach (var most in longest) TestContext.WriteLine($"{most.Key}: {most.Value.Pieces} pieces: {most.Value.Text}");
            Assert.That(longest.Values.Select(most => most.Pieces), Has.All.LessThanOrEqualTo(77));
        }

        private static WorldState Adventure(WorldStyle style = WorldStyle.DarkFantasyGrim, WorldGenre genre = WorldGenre.Survival)
        {
            var world = new WorldState { IsShortAdventure = true, WorldProfile = Profile(style, genre) };
            world.EnsureInvariants();
            return world;
        }

        private static WorldState Ended(bool byTheOath, NpcPromptJson look, WorldStyle style = WorldStyle.DarkFantasyGrim)
        {
            var world = Adventure(style);
            world.PlayerProfile = new PlayerCreationProfile("warrior", "the_ash", "true_neutral", "court", null, null, null, 1u, 1u, look?.ToCanonicalJson(), null);
            world.MainQuest.Act = 4;
            world.MainQuest.KeptPact = byTheOath;
            world.MainQuest.ReturnedHome = true;
            return world;
        }

        [Test]
        public void TheLastPicture_ComesAfterTheEnd_AndShowsTheWayItWent()
        {
            var look = PlayerLikeness.Describe("wanderer", "the_beacon", "true_neutral", null, WorldStyle.LowFantasy, 3);
            var blade = Ended(false, look);
            var oath = Ended(true, look);
            var home = StoryPictures.Ending(blade, BiomeKind.Forest);
            var door = StoryPictures.Ending(oath, BiomeKind.Forest);
            Assert.That(home.Prompt, Does.Contain("inn table").And.Contain("weathered green travel cloak").And.Contain("dark pine forest"));
            Assert.That(door.Prompt, Does.Contain("sealed stone door").And.Contain("weathered green travel cloak"));
            Assert.That(home.RequestId, Is.Not.EqualTo(door.RequestId));
            Assert.That(StoryPictures.Ending(blade, BiomeKind.Forest).Prompt, Is.EqualTo(home.Prompt));
            Assert.That(home.IsAwaited && door.IsAwaited);

            blade.MainQuest.ReturnedHome = false;
            Assert.That(StoryPictures.Ending(blade, BiomeKind.Forest), Is.Null, "nobody is home yet");
            Assert.That(StoryPictures.Ending(Adventure(), BiomeKind.Forest), Is.Null);
            Assert.That(StoryPictures.Ending(new WorldFactory().Create(3), BiomeKind.Forest), Is.Null);
            Assert.That(StoryPictures.Keepsake(blade, "healing_potion"), Is.Null);
            Assert.That(StoryPictures.Keepsake(blade, "tarnished_delve_key").Prompt, Does.Contain("a grain measure"));
            Assert.That(StoryPictures.Keepsake(Adventure(genre: WorldGenre.MonsterHunt), "tarnished_delve_key").Prompt, Does.Contain("a fang"));
        }

        // A model that knows the answer: whatever noise it is asked about, it points at the same picture.
        [Test]
        public void TheSampler_ArrivesAtThePictureTheModelMeans([Values(12, 20)] int steps)
        {
            var levels = DpmSolver.NoiseLevels();
            Assert.That(levels.Length, Is.EqualTo(1000));
            Assert.That(levels[999], Is.EqualTo(14.6146).Within(0.001));
            var noise = Enumerable.Range(0, 64).Select(i => (float)Math.Sin(i * 12.9898) * 1.5f).ToArray();
            var meant = Enumerable.Range(0, 64).Select(i => i % 7 / 3f - 1f).ToArray();
            var asked = new List<float>();
            var painted = DpmSolver.Sample(noise, steps, (picture, step) =>
            {
                asked.Add(step);
                int below = Math.Min(998, (int)step);
                double level = Math.Exp(Math.Log(levels[below]) + (step - below) * (Math.Log(levels[below + 1]) - Math.Log(levels[below])));
                return picture.Select((value, i) => (float)((value * Math.Sqrt(level * level + 1) - meant[i]) / level)).ToArray();
            });
            Assert.That(asked, Is.Ordered.Descending);
            Assert.That((asked[0], asked.Count), Is.EqualTo((999f, steps)).Within(0.01));
            for (int i = 0; i < meant.Length; i++) Assert.That(painted[i], Is.EqualTo(meant[i]).Within(0.02), "at " + i);
        }

        [Test]
        public void AFace_IsPaintedWithoutGuidance_AndOnlyAFullFigureWithIt()
        {
            float Guided(AssetKind kind) => PromptComposers.TurboGuidance(PromptComposers.Of("x", kind, "a man", default, default, "calm", 1));
            Assert.That(Guided(AssetKind.Portrait), Is.Zero, "a guided face comes out burnt");
            Assert.That(Guided(AssetKind.StoryScene), Is.Zero);
            Assert.That(Guided(AssetKind.NpcBillboard), Is.GreaterThan(1f));
            var local = PromptComposers.Of("npc_local_guard", AssetKind.NpcBillboard, "a guard", default, default, "", 1);
            Assert.That(PromptComposers.TurboGuidance(local), Is.GreaterThan(1f).And.LessThan(Guided(AssetKind.NpcBillboard)),
                "the local figure needs its negative prompt without burning out its eyes");
        }

        [Test]
        public void ADamagedPicture_IsNoticed_AndTheNoteBesideItKeepsNoSecrets()
        {
            string root = Path.Combine(Path.GetTempPath(), "ember-pictures-" + Guid.NewGuid().ToString("N"));
            try
            {
                var cache = new AssetForgeCache(root);
                var request = new NpcLikeness(Profile(), 27, 12, "npc_guard", "art_guard_watchman").Portrait;
                var png = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3, 4, 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 };
                Assert.That(cache.TryRead(request, out var nothing), Is.False);
                Assert.That(nothing, Is.Null);

                string path = cache.Write(request, new AssetGenerationResult(request.RequestId, png, "image/png", 1, true, "", source: "SD 1.5"));
                Assert.That(cache.TryRead(request, out var kept) && kept.Source == "SD 1.5");
                string note = File.ReadAllText(path + ".txt");
                Assert.That(note, Does.Contain("source: SD 1.5").And.Contain("seed: " + request.Seed).And.Not.Contain("beard"));

                File.WriteAllBytes(path, png.Take(12).ToArray());
                Assert.That(cache.TryRead(request, out var half), Is.False);
                Assert.That(half.FailureReason, Is.EqualTo(AssetForgeCache.Damaged));

                File.Delete(path + ".txt"); // the way older builds left it
                Assert.That(cache.TryRead(request, out half), Is.False);
                Assert.That(half.FailureReason, Is.EqualTo(AssetForgeCache.Damaged));
                File.WriteAllBytes(path, png);
                Assert.That(cache.TryRead(request, out _), Is.True);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
