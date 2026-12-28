using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Interaction;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>How loud somebody speaks. It is chosen, and has nothing to do with any microphone.</summary>
    public enum Loudness { Whisper, Speak, Call }

    /// <summary>What reaches an ear. Each takes in the ones before it.</summary>
    public enum Heard { Nothing, AVoice, SomeWords, EveryWord }

    /// <summary>Somebody within earshot.</summary>
    public readonly struct Listener
    {
        public Listener(ActorRecord who, Heard level, bool sees, bool knowsWho) => (Who, Level, Sees, KnowsWho) = (who, level, sees, knowsWho);

        public ActorRecord Who { get; }
        public Heard Level { get; }
        public bool Sees { get; }
        /// <summary>They see who speaks, or know the voice. Hearing alone tells nobody a name.</summary>
        public bool KnowsWho { get; }
    }

    /// <summary>
    /// Who hears words spoken in the world and how much of them. A wall, a shut door and a ceiling swallow a part, through an
    /// open door or window it comes out again, rain and a full room cover it, and whoever sleeps hears little. The same rule
    /// for typed and for spoken words.
    /// </summary>
    public static class Hearing
    {
        // Cells as far as which every word, some of them, and the voice alone are heard.
        private static readonly (int Every, int Some, int Voice)[] Reach = { (2, 3, 5), (6, 9, 14), (15, 20, 28) };
        private const int Wall = 6, Ceiling = 5, Sleep = 8, Rain = 2, Crowd = 2, ManyPeople = 5, KnownVoice = 12;

        public static List<Listener> Around(WorldState world, TownScene town, GridPosition from, Loudness loud, Func<ActorRecord, bool> present, bool rains = false)
        {
            var speaker = CompanionService.FindPlayer(world);
            var near = world.Actors.Records.Where(actor => actor != null && actor.IsAlive && actor != speaker && actor.Role != ActorRole.Player && (present == null || present(actor))
                && actor.Position.On(0).ChebyshevDistanceTo(from.On(0)) <= Reach[(int)loud].Voice).ToList();
            var heard = new List<Listener>();
            foreach (var actor in near)
            {
                var level = Of(world, town, from, loud, actor, Math.Max(rains && town?.HouseOf(actor.Position) < 0 ? Rain : 0, // the louder noise covers the other
                    near.Count(other => other != actor && other.Position.ChebyshevDistanceTo(actor.Position) <= 3) >= ManyPeople ? Crowd : 0));
                if (level == Heard.Nothing) continue;
                bool sees = PlayerCrimeRules.Sees(world, actor, from);
                bool knows = sees || level >= Heard.SomeWords && Household.KnowsVisitor(world, actor.Id) && actor.Position.On(0).ChebyshevDistanceTo(from.On(0)) <= KnownVoice;
                heard.Add(new Listener(actor, level, sees, knows));
            }
            return heard.OrderByDescending(row => row.Level).ThenBy(row => row.Who.Position.ChebyshevDistanceTo(from)).ThenBy(row => row.Who.Id.Value).ToList();
        }

        /// <param name="noise">Cells the sounds round the listener take away.</param>
        public static Heard Of(WorldState world, TownScene town, GridPosition from, Loudness loud, ActorRecord listener, int noise = 0)
            => At(world, town, from, loud, listener.Position, listener.ActionState.CurrentAction == ActorActionType.Sleep, noise);

        /// <summary>The same for an ear at that spot.</summary>
        public static Heard At(WorldState world, TownScene town, GridPosition from, Loudness loud, GridPosition ear, bool asleep = false, int noise = 0)
        {
            int far = ear.On(0).ChebyshevDistanceTo(from.On(0));
            if (ear.Floor != from.Floor)
                far += Ceiling + (town != null && Under(town, from) != Under(town, ear) ? Wall : 0); // from the street to an upper room it is both
            else if (!Sight.Clear(world.NavView, from, ear)) far = Math.Min(far + Wall, ByAnOpening(world, town, from, ear));
            far += noise;
            if (asleep) far += Sleep;
            var (every, some, voice) = Reach[(int)loud];
            var level = far <= every ? Heard.EveryWord : far <= some ? Heard.SomeWords : far <= voice ? Heard.AVoice : Heard.Nothing;
            return asleep && level > Heard.AVoice ? Heard.AVoice : level; // it goes into their dream
        }

        private static int Under(TownScene town, GridPosition cell) => town.HouseOf(cell) is var house && house >= 0 ? town.Plan.GroundOf(house) : -1;

        // In or out by a door or a window that stands open, a step longer than the way itself.
        private static int ByAnOpening(WorldState world, TownScene town, GridPosition from, GridPosition to)
        {
            int best = int.MaxValue / 2;
            if (town == null || world.Fixtures == null) return best;
            int one = town.HouseOf(from), other = town.HouseOf(to);
            foreach (var state in world.Fixtures.Rows)
            {
                if (state.Id.Kind != FixtureKind.Door && state.Id.Kind != FixtureKind.Window || !state.Open && !(state.Id.Kind == FixtureKind.Window && state.Damage == FixtureDamage.Broken)
                    || !TownThings.TryFind(town, state.Id, out var opening) || opening.House != one && opening.House != other) continue;
                var gap = town.CellAt(opening.X, opening.Z, from.Floor);
                best = Math.Min(best, from.ChebyshevDistanceTo(gap) + gap.ChebyshevDistanceTo(to) + 1);
            }
            return best;
        }
    }
}
