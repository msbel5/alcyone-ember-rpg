using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Interaction;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>One thing the player said aloud, and what it did. The words themselves are in here nowhere.</summary>
    public sealed class Utterance
    {
        public long Number;
        public Loudness Loud;
        /// <summary>What it was about, in a word everybody may know: "the watch", a name of the town, or "something".</summary>
        public string About;
        public List<Listener> Listeners;
        /// <summary>Whoever was meant and has heard it, or null.</summary>
        public ActorRecord Addressed;
        /// <summary>They stand close enough to talk: what was said is what they are asked.</summary>
        public bool OpensATalk;
        /// <summary>What the one who was meant calls back when no talk can begin from there. By rule, never written by a model.</summary>
        public string Answer;
        /// <summary>One other person who has something to say to it, and what.</summary>
        public ActorRecord Bystander;
        public string Aside;
    }

    /// <summary>
    /// Words the player says to the world and not to the Dungeon Master. Said once, they are one event: whoever was meant
    /// answers first, at most one other says something, and everybody else only looks up and remembers what it was about.
    /// </summary>
    public static class PublicSpeech
    {
        public const string Memory = "heard_aloud";
        private const int TalkCells = 4;
        private static readonly EmberLogger Log = EmberLog.For("say");

        private static readonly (string Words, string About)[] Matters =
        {
            (@"watch|patrol|guard duty|nights? of", "the watch"), (@"lanterns?|lamp", "a lantern"), (@"caravans?|wagons?|trade", "the caravans"), (@"warden|ember|inscription|copper", "the old story"),
            (@"wol(?:f|ves)|outlaws?|bandits?|thie(?:f|ves)|murder|robbed", "danger on the roads"), (@"bread|food|hungry|harvest|wheat", "the bread"), (@"beds?|room|sleep", "a bed"),
            (@"gold|coins?|pay|price|buy|sell", "money"), (@"heal|wounds?|hurt|sick", "somebody hurt"), (@"work|job|errand", "work"),
        };

        private static readonly (string Words, Func<NpcRole, bool> Is)[] Trades =
        {
            (@"guards?|watchm[ae]n|soldier", role => role == NpcRole.Guard || role == NpcRole.Knight), (@"innkeeper|barkeep|landlord|landlady|host", role => role == NpcRole.Innkeeper),
            (@"merchant|trader|shopkeeper", role => role == NpcRole.Merchant), (@"(?:black)?smith", role => role == NpcRole.Blacksmith), (@"priest|priestess|father|mother|healer", role => role == NpcRole.Priest || role == NpcRole.Healer),
            (@"farmer", role => role == NpcRole.Farmer), (@"sage|scholar", role => role == NpcRole.Sage || role == NpcRole.Scholar),
        };

        /// <param name="faced">The person who stands before the player and is looked at, or empty.</param>
        /// <param name="present">Who is really there.</param>
        public static Utterance Say(WorldState world, TownScene town, GridPosition from, string words, Loudness loud, ActorId faced, Func<ActorRecord, bool> present, bool rains = false)
        {
            string text = (words ?? string.Empty).Trim();
            if (text.Length == 0) return null;
            var said = new Utterance { Number = ++world.SpokenAloud, Loud = loud, Listeners = Hearing.Around(world, town, from, loud, present, rains) };
            // That one hears every word. Somebody who walks is some cells ahead of their own body already, and the player speaks to the body.
            if (world.Actors.TryGet(faced, out var before) && before.IsAlive && before.ActionState.CurrentAction != ActorActionType.Sleep)
            {
                said.Listeners.RemoveAll(row => row.Who == before);
                said.Listeners.Insert(0, new Listener(before, Heard.EveryWord, sees: true, knowsWho: true));
            }
            said.About = AboutWhat(world, town, text);
            var awake = said.Listeners.Where(row => row.Who.ActionState.CurrentAction != ActorActionType.Sleep && row.Who.Role != ActorRole.Enemy).ToList();
            var named = awake.Where(row => row.Level >= Heard.SomeWords && IsNamed(world, row.Who, text)).ToList();
            var meant = named.Count > 0 ? named[0] : awake.Where(row => row.Who.Id.Equals(faced)).Concat(awake.Where(row => row.Level == Heard.EveryWord && row.Sees && row.Who.Position.ChebyshevDistanceTo(from) <= TalkCells + 1)).FirstOrDefault();
            if (meant.Who != null)
            {
                said.Addressed = meant.Who;
                said.OpensATalk = meant.Level == Heard.EveryWord && meant.Sees && (meant.Who.Id.Equals(faced) || meant.Who.Position.ChebyshevDistanceTo(from) <= TalkCells);
                if (!said.OpensATalk) said.Answer = CallBack(meant);
            }
            var aside = awake.FirstOrDefault(row => row.Who != said.Addressed && row.Level == Heard.EveryWord && Residents.SeedOf(world, row.Who.Id)?.Role == NpcRole.Guard && said.About is "the watch" or "danger on the roads");
            if (aside.Who != null)
                (said.Bystander, said.Aside) = (aside.Who, said.About == "the watch" ? "We can always use another pair of eyes at night." : "If you know something about that, tell the watch.");

            var player = CompanionService.FindPlayer(world);
            world.NpcMemory ??= new NpcMemoryStore();
            foreach (var row in said.Listeners)
            {
                if (row.Level == Heard.AVoice)
                {
                    if (loud == Loudness.Call && row.Who.ActionState.CurrentAction == ActorActionType.Sleep) // a call in the night gets people up
                        world.NpcMemory.GetOrCreate(row.Who.Id).RecordEvent(new InteractionEvent(world.Time, PropertyCrimeRules.Heard, default, "somebody calling in the night", "called/" + said.Number.ToString(CultureInfo.InvariantCulture), 0, from));
                    continue; // a voice tells nobody what it was about
                }
                bool caught = row.Level == Heard.EveryWord || ((ulong)said.Number + row.Who.Id.Value) % 2UL == 0UL; // of some words the right one, or not
                world.NpcMemory.GetOrCreate(row.Who.Id).RecordEvent(new InteractionEvent(world.Time, Memory, row.KnowsWho ? player?.Id ?? default : default,
                    caught ? said.About : "something", "aloud/" + said.Number.ToString(CultureInfo.InvariantCulture), 0, from));
            }
            int Count(Heard level) => said.Listeners.Count(row => row.Level == level);
            Log.Info($"id={said.Number} loud={loud} about=\"{said.About}\" every={Count(Heard.EveryWord)} some={Count(Heard.SomeWords)} voice={Count(Heard.AVoice)} meant={said.Addressed?.Id.Value ?? 0} "
                + $"talk={said.OpensATalk} aside={said.Bystander?.Id.Value ?? 0} tick={world.Time.TotalMinutes}");
            return said;
        }

        private static string CallBack(Listener meant) => meant.Level == Heard.EveryWord ? meant.Sees ? "I hear you. Come over here, I will not shout across the street." : "Who is that? Come where I can see you."
            : meant.Level == Heard.SomeWords ? "What was that? I only caught half of it." : null; // a voice without words: they look round

        private static bool IsNamed(WorldState world, ActorRecord person, string text)
        {
            string first = (person.Name ?? string.Empty).Split(' ')[0];
            if (first.Length > 2 && Has(text, Regex.Escape(first))) return true;
            var role = Residents.SeedOf(world, person.Id)?.Role;
            return role != null && Trades.Any(trade => trade.Is(role.Value) && Has(text, trade.Words));
        }

        private static string AboutWhat(WorldState world, TownScene town, string text)
        {
            foreach (var (words, about) in Matters) if (Has(text, words)) return about;
            if (world.Overland != null)
                foreach (var place in world.Overland.Settlements) if (place.Name.Length > 3 && text.IndexOf(place.Name, StringComparison.OrdinalIgnoreCase) >= 0) return place.Name;
            if (town != null)
                foreach (var seed in world.NpcSeeds) if (seed != null && seed.Home.Equals(town.Town) && Has(text, Regex.Escape(seed.Name.Split(' ')[0]))) return seed.Name;
            return "something";
        }

        private static bool Has(string text, string words) => Regex.IsMatch(text, @"\b(?:" + words + @")\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
