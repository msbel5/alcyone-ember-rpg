using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>
    /// Who is missing in this game, who sent them, who saw them leave and what the sage can read. Everything here
    /// follows from the saved world and the saved past of the player, so it never changes after the first day. A
    /// model may only word <see cref="MainQuestState.Reason"/>, once, before anybody has told it.
    /// </summary>
    public readonly struct MissingStory
    {
        private static readonly string[] LostNames = { "Miren", "Orren", "Ilya", "Joss", "Vale", "Sova" };

        // None of these can come out of the generator of the town's names.
        private static readonly (string Name, string Trade, NpcRole Role)[] Cast =
        {
            ("Dorn", "mason", NpcRole.Artisan), ("Elka", "mapmaker", NpcRole.Scholar), ("Hobb", "carter", NpcRole.Farmer),
            ("Tessa", "healer", NpcRole.Healer), ("Wil", "singer", NpcRole.Bard), ("Ansa", "weaver", NpcRole.Artisan),
        };

        private static readonly (string Errand, string Reason)[] Errands =
        {
            ("to relieve a sentry who died a century ago", "The bells below had begun to ring at night."),
            ("to bring back the watch roll that hangs below", "Without it nobody can say who still owes a night."),
            ("to count the graves of the first watch", "Somebody had been cutting fresh names into the stones."),
        };

        private static readonly string[] Numbers =
            { "no stroke", "one stroke", "two strokes", "three strokes", "four strokes", "five strokes", "six strokes", "seven strokes", "eight strokes", "nine strokes" };

        private readonly WorldState _world;
        private readonly int _past;
        private readonly uint _seed, _pick;

        public MissingStory(WorldState world)
        {
            _world = world;
            _past = world.PlayerProfile?.PersonalitySeed ?? 0;
            _seed = unchecked((uint)(world.RoomSeed ^ _past));
            _pick = unchecked(_seed * 2654435761u) >> 8;
        }

        public string Kin => _world.PlayerProfile?.MissingRelation ?? "old friend";
        public string Lost => LostNames[_seed % 6];
        public (string Name, string Trade, NpcRole Role) First => Cast[_pick % 6];
        public (string Name, string Trade, NpcRole Role) Second => Cast[(_pick % 6 + 1 + _pick / 6 % 5) % 6];
        public string Others => $"{First.Name} the {First.Trade} and {Second.Name} the {Second.Trade}";
        public NpcRole WitnessRole => _past % 3 == 1 ? NpcRole.Guard : NpcRole.Innkeeper;
        public string WitnessTitle => WitnessRole == NpcRole.Guard ? "guard" : "innkeeper";
        private (string Errand, string Reason) Errand => Errands[_pick / 30 % 3];

        /// <summary>The house that raised the town, as its chronicle tells it.</summary>
        public string Sender
        {
            get
            {
                int count = _world.Factions?.Count ?? 0;
                return count == 0 || _world.WorldProfile == null ? "The town council"
                    : _world.Factions.Records.ElementAt((int)_world.WorldProfile.Genre % count).Name;
            }
        }

        /// <summary>What the chronicle says the sage kept from the last search.</summary>
        public static string Token(WorldGenre genre) => genre switch
        {
            WorldGenre.PoliticalIntrigue => "a stolen seal",
            WorldGenre.MonsterHunt => "a broken fang",
            WorldGenre.MerchantEmpire => "a counterfeit coin",
            WorldGenre.Pilgrimage => "a pilgrim's votive",
            _ => "a split grain measure"
        };

        /// <summary>What the last witness and the player went through in the winter of the player's own past.</summary>
        public string Debt(string player)
        {
            bool guard = WitnessRole == NpcRole.Guard;
            string shared = Kin switch
            {
                "sibling" => guard ? $"You walked the wall with {player} in the hungry winter." : $"{player} brought game to your kitchen in the hungry winter. You still owe them a meal.",
                "partner in crime" => guard ? $"You once caught {player} with a hoarder's grain and looked away." : $"{player} left a sack of a hoarder's grain at your door in the hungry winter. You never told anyone.",
                _ => guard ? $"You guarded the winter stores with {player}." : $"{player} kept your ration book honest in the hungry winter. You still owe them a meal.",
            };
            return shared + (guard ? $" You distrust those who sent {Lost} below." : $" You saw {Lost} leave with the last caravan.");
        }

        /// <summary>The first words of the last witness, who knows the player.</summary>
        public string Welcome(string player)
        {
            bool guard = WitnessRole == NpcRole.Guard;
            string shared = Kin switch
            {
                "sibling" => guard ? "We walked the wall together that winter." : "You fed my kitchen that winter, and I still owe you a meal.",
                "partner in crime" => guard ? "I looked away once, when you carried that grain. Now I need you to look closely." : "I never told anyone who left that grain at my door.",
                _ => guard ? "We guarded the winter stores together, you and I." : "You kept my ration book honest that winter, and I still owe you a meal.",
            };
            return $"{player}. {shared} {Lost} is not back.";
        }

        /// <summary>Told by the last witness. From here on the reason is fixed.</summary>
        public string Account(string delve)
        {
            var quest = _world.MainQuest;
            if (string.IsNullOrEmpty(quest.Reason)) quest.Reason = Errand.Reason;
            return (WitnessRole == NpcRole.Guard ? string.Empty : $"{Lost} left me a note. ")
                + $"{Sender} sent {Lost}, {First.Name} and {Second.Name} {Errand.Errand}. {quest.Reason} "
                + "The dead keep watch down there until someone takes their place. "
                + $"Look for a strip of copper in the first room of {delve}.";
        }

        /// <summary>What a model has to know, and may not go beyond, when it words the reason.</summary>
        public DmKnowledge ReasonGround(string town, string delve) => new DmKnowledge().Add(string.Empty,
            $"{Sender} of {town} sent {Lost}, {First.Name} and {Second.Name} into {delve} {Errand.Errand}.");

        // The reason must not close one of the two ways out or hand the player a clue that is not there.
        private static readonly Regex Decides = new Regex(
            @"[“”""]|\b(?:keys?|locks?|doors?|seals?|oaths?|swear|sworn|wardens?|escaped?|dead|died|killed|you|your|I)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>One sentence of a model, taken only while nobody has told the reason yet.</summary>
        public static bool TryWordReason(MainQuestState quest, DmKnowledge ground, string line)
        {
            line = (line ?? string.Empty).Replace('\n', ' ').Trim();
            if (quest == null || !string.IsNullOrEmpty(quest.Reason) || line.Length < 15 || line.Length > 160
                || line.IndexOf('.') != line.Length - 1 || Decides.IsMatch(line) || !ground.Supports(line)) return false;
            quest.Reason = line;
            return true;
        }

        /// <summary>The sage's own knowledge: how deep the key lies in this very delve.</summary>
        public string Clue()
        {
            var quest = _world.MainQuest;
            string token = _world.WorldProfile == null ? "a thumb print" : Token(_world.WorldProfile.Genre);
            if (_world.Overland == null || !_world.Overland.TryGetSettlement(new SettlementId(quest.FinalDelveId), out var delve))
                return $"The mark of {token} is pressed into the copper.";
            var layout = new MultiRoomDungeonGenerator().Generate((int)TownPlan.At(_world.Overland, delve.TilePosition).Seed);
            int doors = DelvePlan.DoorsBeforeTheSeal(layout)[DelvePlan.KeyRoomId(layout)];
            return $"The mark of {token} is pressed into the copper, with {Numbers[doors < Numbers.Length ? doors : Numbers.Length - 1]} below it: "
                + "one for every door between the first room and the key.";
        }

        /// <summary>The living resident of that town with this role, or null.</summary>
        public static NpcSeedRecord Living(WorldState world, SettlementId town, NpcRole role)
        {
            if (world?.NpcSeeds != null)
                foreach (var npc in world.NpcSeeds)
                    if (npc != null && npc.Role == role && npc.Home.Equals(town)
                        && world.Actors.TryGet(Residents.BodyOf(npc.Id), out var body) && body.IsAlive) return npc;
            return null;
        }

        /// <summary>One person's own memory of the story. A shared one is worded the way they will say it to the player.</summary>
        public static void Remember(WorldState world, ActorId who, string words, bool shared = false)
        {
            if (!world.Actors.TryGet(who, out var actor) || !actor.IsAlive) return;
            world.NpcMemory ??= new NpcMemoryStore();
            var memory = world.NpcMemory.GetOrCreate(who);
            if (memory.Events.Any(known => known.SubjectId == words)) return;
            if (shared) memory.MarkDialogueSeen("met_player");
            memory.RecordEvent(new InteractionEvent(world.Time, "witnessed", CompanionService.FindPlayer(world)?.Id ?? default,
                words, shared ? NpcLocalVoice.Together : string.Empty, 0, actor.Position));
        }
    }
}
