using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        // PLAYTEST FIX ("baslangic hikayesi yok"): the intro narrative existed only in a log
        // line. A NEW GAME raises this flag; the in-game UI shows the story overlay ONCE.
        public static bool JustCreatedWorld;
        public static string OpeningHook = string.Empty;

        /// <summary>F31: configure the three-act spine at world seed — the FINAL delve is the
        /// LAST Dungeon in the overland list (deterministic per seed), the piece requirement
        /// adapts to the world's delve count, and the intro lands in the journal narrative.</summary>
        private void ConfigureMainQuest()
        {
            var map = _world?.Overland;
            if (map == null || _world.MainQuest == null) return;
            int delveCount = 0;
            ulong finalId = 0UL;
            string finalName = "?";
            for (int i = 0; i < map.Settlements.Count; i++)
            {
                if (map.Settlements[i].Kind != EmberCrpg.Domain.Overland.SettlementKind.Dungeon) continue;
                delveCount++;
                finalId = map.Settlements[i].Id.Value;
                finalName = map.Settlements[i].Name;
            }
            _world.MainQuest.Configure(delveCount, finalId);
            JustCreatedWorld = true; // PLAYTEST: the intro overlay consumes this once
            var first = ReadQuestGuidance();
            OpeningHook = _world.LastNarrative =
                "The ember under the world has a name, and the old stones remember it. It was cut into copper once, and the copper was broken " +
                $"into {(_world.MainQuest.RequiredInscriptions == 3 ? "three" : _world.MainQuest.RequiredInscriptions.ToString())} pieces and hidden in the ruins. Whoever brings them together and has them read learns what keeps the ember, and where." +
                (first.HasTarget ? "\n\n" + first.Line : string.Empty);
            UnityEngine.Debug.Log(
                $"[MainQuest] intro: three acts armed — pieces={_world.MainQuest.RequiredInscriptions}, " +
                $"finalDelve='{finalName}' (id={finalId}), delves={delveCount}.");
        }

        // Older games could send the player to a delve across the water where no ship goes. Whoever loads one hears of a boat.
        private void MendTheStory()
        {
            if (RouseTheWarden() is { } news)
                _world.MainQuest.Story.Add(new EmberCrpg.Domain.Quest.StoryEntry { Minutes = _world.Time.TotalMinutes, Text = $"{FinalDelveName()}. {news}" });
            var at = _world.Journey is { OnBoard: true } journey ? new EmberCrpg.Domain.Overland.WorldSpot(journey.Legs[LastAtSea(journey)].X, journey.Legs[LastAtSea(journey)].Y) : PlayerSpot;
            foreach (var delve in EmberCrpg.Simulation.Overland.StoryWays.Mend(_world, at))
            {
                var boat = _world.MainQuest.Ferries[_world.MainQuest.Ferries.Count - 1];
                var quay = NearestPlace(new EmberCrpg.Domain.Overland.WorldSpot(boat.FromX, boat.FromY), out _);
                _world.MainQuest.Story.Add(new EmberCrpg.Domain.Quest.StoryEntry { Minutes = _world.Time.TotalMinutes,
                    Text = $"A boatman near {quay?.Name ?? "the shore"} has found a landing by {delve.Name}. He takes travellers across, there and back for one fare." });
                UnityEngine.Debug.Log($"[MainQuest] action=ferry to={delve.Id.Value} from={boat.FromX},{boat.FromY} landing={boat.ToX},{boat.ToY} result=opened");
            }
        }

        /// <summary>The copper is read, and what waits in the last delve changes with it.</summary>
        private bool ReadTheCopper(out string line, bool alone = false)
        {
            if (!_world.MainQuest.TryConsultSage(out line, alone)) return false;
            if (!_world.IsShortAdventure) line += " " + EmberCrpg.Simulation.Quest.LastWatch.Missing;
            if (RouseTheWarden() is { } news) line += " " + news;
            return true;
        }

        private string RouseTheWarden()
        {
            string news = EmberCrpg.Simulation.Quest.LastWatch.Rouse(_world);
            if (news != null) UnityEngine.Debug.Log($"[MainQuest] action=rouse delve={_world.MainQuest.FinalDelveId} result=done");
            return news;
        }

        /// <summary>F31: the capital — the first CITY in the overland list (deterministic);
        /// falls back to the starting settlement's name when no city rolled.</summary>
        public string CapitalSettlementName()
        {
            var map = _world?.Overland;
            if (map == null) return null;
            for (int i = 0; i < map.Settlements.Count; i++)
                if (map.Settlements[i].Kind == EmberCrpg.Domain.Overland.SettlementKind.City)
                    return map.Settlements[i].Name;
            return StartingSettlementName;
        }

        /// <summary>F31: the final delve's NAME for the driver's travel leg.</summary>
        public string FinalDelveName()
        {
            var map = _world?.Overland;
            var quest = _world?.MainQuest;
            if (map == null || quest == null) return null;
            for (int i = 0; i < map.Settlements.Count; i++)
                if (map.Settlements[i].Id.Value == quest.FinalDelveId)
                    return map.Settlements[i].Name;
            return null;
        }

        /// <summary>F31 ACT 2: the sage reads the joined inscription (the proof driver speaks for
        /// the E-key dialog; the act gate refuses early consultations honestly).</summary>
        public string ProofConsultSage()
        {
            var quest = _world?.MainQuest;
            if (quest == null) return "MAINQUEST: no spine.";
            if (!ReadTheCopper(out var line))
                return $"MAINQUEST: the sage has nothing for you (act={quest.Act}, " +
                       $"pieces={quest.InscriptionsFound}/{quest.RequiredInscriptions}).";
            _world.LastNarrative = line;
            UnityEngine.Debug.Log($"[MainQuest] sage: {line} (act={quest.Act})");
            return "MAINQUEST: " + line;
        }

        /// <summary>F34: every settlement name — the marathon's travel roulette wheel.</summary>
        public System.Collections.Generic.List<string> ProofListSettlementNames()
        {
            var names = new System.Collections.Generic.List<string>();
            var map = _world?.Overland;
            if (map == null) return names;
            for (int i = 0; i < map.Settlements.Count; i++)
                names.Add(map.Settlements[i].Name);
            return names;
        }

        public string ProofMainQuestSnapshot()
        {
            var quest = _world?.MainQuest;
            return quest == null
                ? "MAINQUEST: none"
                : $"MAINQUEST act={quest.Act} pieces={quest.InscriptionsFound}/{quest.RequiredInscriptions} " +
                  $"final={quest.FinalDelveId} complete={quest.IsComplete}";
        }
    }
}
