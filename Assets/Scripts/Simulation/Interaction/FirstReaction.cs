using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// What the people of a house do in the very minute in which something breaks, or in which they find a stranger in it. Each decides
    /// from what they see and hear, from their own wounds and temper, and from whether there is a way out. A cry is a sound with a place:
    /// whoever hears it knows where it came from and what was called, and no more.
    /// </summary>
    public static class FirstReaction
    {
        /// <summary>Cells at which one stops and speaks.</summary>
        public const int SpeakingDistance = 3;
        private const int Lasts = 20, Patience = 3, SafeCells = 2, FarthestWay = 60;
        private static readonly EmberLogger Log = EmberLog.For("alarm");

        // ----- the choice, and nothing else

        /// <param name="sees">They see who it is about. Otherwise they have only heard something.</param>
        /// <param name="armed">That one carries a weapon.</param>
        /// <param name="wayOut">There is a way out that does not lead past them.</param>
        public static (Reaction Reaction, string Because) Choose(bool sees, bool hurt, bool armed, bool standsUp, bool wayOut)
        {
            if (!sees) return hurt ? (Reaction.Hides, "hurt") : standsUp ? (Reaction.Looks, "heard it and is not afraid") : (Reaction.Hides, "heard it and is afraid");
            if (!hurt && standsUp) return (Reaction.Warns, armed ? "stands up to a blade" : "nobody is armed");
            if (!hurt && !armed) return (Reaction.Warns, "nobody is armed");
            string why = hurt ? "hurt" : "the stranger is armed";
            return wayOut ? (Reaction.Flees, why) : (Reaction.Hides, why + ", and there is no way out");
        }

        // ----- who is startled

        /// <summary>Something was done to this house just now. Whoever of its people saw or heard it reacts with this step.</summary>
        public static void Startle(DeedScene at, int house, PropertyCrime kind, string matter)
        {
            foreach (var person in Household.Of(at.World, at.Town, at.Town.Plan.GroundOf(house)))
            {
                if (at.Present != null && !at.Present(person)) continue;
                bool sees = Knows(at.World, person, PlayerCrimeRules.Seen, matter), hears = Knows(at.World, person, PropertyCrimeRules.Heard, PropertyCrimeRules.HeardOf(matter));
                if (sees || hears) React(at, person, matter, sees, kind);
            }
        }

        /// <summary>Once a minute while the player is in this place: whoever finds a stranger in their house, and whoever is startled
        /// already looks again at what is before them now.</summary>
        public static void Minute(DeedScene at)
        {
            var world = at.World;
            int house = at.House < 0 ? -1 : at.Town.Plan.GroundOf(at.House);
            bool stranger = house >= 0 && !Household.Welcomes(world, at.Town, house, at.Actor);
            if (stranger)
                foreach (var person in Household.Of(world, at.Town, house))
                    if ((at.Present == null || at.Present(person)) && Sees(at, person)) React(at, person, StrangerIn(at, house), true, null);
            foreach (var alarm in world.Alarms.ToList())
            {
                if (!world.Actors.TryGet(alarm.Person, out var person) || !person.IsAlive || at.Present != null && !at.Present(person)) continue;
                if (alarm.Reaction == Reaction.Answers) { if (Sees(at, person)) alarm.Goal = at.Cell; continue; }
                bool sees = Sees(at, person);
                if (sees && alarm.Reaction == Reaction.Looks) React(at, person, alarm.Matter, true, null, again: true); // now they see who it was
                else if (alarm.Reaction == Reaction.Warns) Warn(at, person, alarm, sees, stranger);
                else if (alarm.Reaction is Reaction.Flees or Reaction.Hides && sees) React(at, person, alarm.Matter, true, null, again: true); // the way may be shut now, or open
            }
        }

        // They wait for the stranger to go, and call the watch when that does not happen.
        private static void Warn(DeedScene at, ActorRecord person, AlarmRecord alarm, bool sees, bool stranger)
        {
            if (sees) alarm.Goal = at.Cell;
            if (!sees || !stranger) alarm.Until = Math.Min(alarm.Until, at.World.Time.TotalMinutes + Patience);
            else if (!alarm.Called && at.World.Time.TotalMinutes - alarm.Since >= Patience) CallForHelp(at, person, alarm, "Watch! There is somebody in my house!");
        }

        private static void React(DeedScene at, ActorRecord person, string matter, bool sees, PropertyCrime? kind, bool again = false)
        {
            var world = at.World;
            var alarm = world.Alarms.Find(known => known.Person.Equals(person.Id));
            if (alarm != null && alarm.Matter == matter && !again) return;
            long now = world.Time.TotalMinutes;
            if (alarm == null && Knows(world, person, ActorMemory.Startled, matter)) return; // they have been through this one
            var health = person.Vitals.Health;
            bool way = WayOut(at, person, out var outside);
            var (reaction, because) = Choose(sees, health.Current * 2 < health.Max, IsArmed(world), Temper.StandsUp(world, person), way);
            var goal = reaction is Reaction.Looks or Reaction.Warns ? at.Cell : reaction == Reaction.Flees ? outside : Farthest(at, person);
            if (alarm == null) world.Alarms.Add(alarm = new AlarmRecord { Person = person.Id, Since = now });
            bool changed = alarm.Reaction != reaction;
            (alarm.Reaction, alarm.Goal, alarm.Matter, alarm.Because, alarm.Until) = (reaction, goal, matter, because, now + Lasts);
            if (!changed) return;
            alarm.Since = now;
            world.NpcMemory.GetOrCreate(person.Id).RecordEvent(new InteractionEvent(world.Time, ActorMemory.Startled, sees ? at.Actor.Id : default, reaction.ToString(), matter, 0, at.Cell));
            Log.Info($"action=react actor={person.Id.Value} reaction={reaction} because=\"{because}\" sees={sees} way_out={way} goal={goal.X},{goal.Y} tick={now}");
            string words = WordsFor(reaction, sees, kind, at);
            if (reaction is Reaction.Flees || reaction == Reaction.Hides && sees) CallForHelp(at, person, alarm, words);
            else Cry(at, person, words, Loudness.Speak, matter, forHelp: false);
        }

        private static string WordsFor(Reaction reaction, bool sees, PropertyCrime? kind, DeedScene at)
        {
            switch (reaction)
            {
                case Reaction.Looks: return "Who's there?";
                case Reaction.Hides when !sees: return "Who's there? I will call the watch!";
                case Reaction.Hides: return "Help! Somebody help me!";
                case Reaction.Flees: return at.House >= 0 ? "Help! There is somebody in my house!" : "Help! Watch!";
                default: return kind == PropertyCrime.Damage ? "Stop that! What did my house do to you?" : kind == PropertyCrime.Theft ? "Put that back!" : "Who are you? What do you want in my house?";
            }
        }

        // ----- a cry

        private static void CallForHelp(DeedScene at, ActorRecord person, AlarmRecord alarm, string words)
        {
            alarm.Called = true;
            Cry(at, person, words, Loudness.Call, alarm.Matter, forHelp: true);
        }

        public const string Cries = "cries:";

        private static void Cry(DeedScene at, ActorRecord who, string words, Loudness loud, string matter, bool forHelp)
        {
            var world = at.World;
            int woken = 0, answering = 0;
            foreach (var row in Hearing.Around(world, at.Town, who.Position, loud, at.Present))
            {
                if (row.Who == who || row.Who.Role == ActorRole.Enemy || CompanionService.IsCompanion(world, row.Who.Id)) continue;
                bool asleep = row.Who.ActionState.CurrentAction == ActorActionType.Sleep;
                if (forHelp || asleep && loud == Loudness.Call)
                {
                    // Where it came from, and what kind of cry it was. Not who did it, not what, and not how much.
                    world.NpcMemory.GetOrCreate(row.Who.Id).RecordEvent(new InteractionEvent(world.Time, PropertyCrimeRules.Heard, default, "somebody calling for help", PropertyCrimeRules.HeardOf(matter), 0, who.Position));
                    if (asleep) woken++;
                }
                if (!forHelp || asleep || row.Who.Role != ActorRole.Guard || world.Alarms.Exists(known => known.Person.Equals(row.Who.Id))) continue;
                world.Alarms.Add(new AlarmRecord { Person = row.Who.Id, Reaction = Reaction.Answers, Goal = who.Position, Matter = matter, Because = "heard a call for help", Since = world.Time.TotalMinutes, Until = world.Time.TotalMinutes + Lasts * 2 });
                world.NpcMemory.NewWitnesses.Add(row.Who.Id);
                answering++;
            }
            world.Events.Append(new WorldEvent(world.Time, WorldEventKind.ActorTalked, who.Id, Residents.SiteOf(at.Town.Town), Cries + loud + ":" + words));
            Log.Info($"action=cry actor={who.Id.Value} loud={loud} for_help={forHelp} woken={woken} answering={answering} tick={world.Time.TotalMinutes}");
        }

        /// <summary>What was called and how loud, when this event is a cry; or null.</summary>
        public static string Cried(WorldEvent evt, out Loudness loud)
        {
            loud = Loudness.Speak;
            if (evt?.Reason == null || !evt.Reason.StartsWith(Cries, StringComparison.Ordinal)) return null;
            int end = evt.Reason.IndexOf(':', Cries.Length);
            return end > 0 && Enum.TryParse(evt.Reason.Substring(Cries.Length, end - Cries.Length), out loud) ? evt.Reason.Substring(end + 1) : null;
        }

        // ----- where they can go

        // The front door, unless the way to it leads past the one they are afraid of.
        private static bool WayOut(DeedScene at, ActorRecord person, out GridPosition outside)
        {
            int house = at.Town.HouseOf(person.Position);
            outside = Refuge(at, person);
            if (house < 0) return Leads(at, person.Position, outside);
            var (x, z) = at.Town.Plan.Doorstep(at.Town.Plan.GroundOf(house)) is var step ? (step.X, step.Y) : (0, 0);
            var door = at.Town.CellAt(x, z);
            if (!Leads(at, person.Position, door)) return false;
            if (at.Cell.ChebyshevDistanceTo(door) <= SafeCells) return false; // somebody stands in it
            outside = door;
            return true;
        }

        // To the nearest guard, else to the middle of the town, where people are.
        private static GridPosition Refuge(DeedScene at, ActorRecord person)
            => at.World.Actors.Records.Where(guard => guard.Role == ActorRole.Guard && guard.IsAlive && (at.Present == null || at.Present(guard)))
                .OrderBy(guard => guard.Position.ChebyshevDistanceTo(person.Position)).ThenBy(guard => guard.Id.Value).FirstOrDefault()?.Position ?? at.Town.Centre;

        // Step by step as they would walk it, and never close to the danger, unless it is there that they begin.
        private static bool Leads(DeedScene at, GridPosition from, GridPosition to)
        {
            int near = from.ChebyshevDistanceTo(at.Cell);
            for (int i = 0; i < FarthestWay && !from.Equals(to); i++)
            {
                var step = MovementService.RouteToward(from, to, at.World.NavView, 1);
                if (!step.Moved) return step.Outcome != MovementStepOutcome.NoRoute;
                from = step.Position;
                int gap = from.Floor == at.Cell.Floor ? from.ChebyshevDistanceTo(at.Cell) : int.MaxValue;
                if (gap < SafeCells && gap <= near) return false;
                near = Math.Max(near, Math.Min(gap, SafeCells));
            }
            return true;
        }

        // The spot of the room farthest from the danger that one gets to without passing it.
        private static GridPosition Farthest(DeedScene at, ActorRecord person)
        {
            int house = at.Town.HouseOf(person.Position);
            var best = person.Position;
            for (int x = -6; x <= 6; x++)
                for (int y = -6; y <= 6; y++)
                {
                    var cell = person.Position.Translate(x, y);
                    if (at.Town.HouseOf(cell) != house || !((IWorldNavigability)at.World).IsWalkable(cell) || cell.ChebyshevDistanceTo(at.Cell) <= best.ChebyshevDistanceTo(at.Cell) || !Leads(at, person.Position, cell)) continue;
                    best = cell;
                }
            return best;
        }

        // ----- what is so

        private static bool Sees(DeedScene at, ActorRecord person) => PlayerCrimeRules.CanBearWitness(person) && PlayerCrimeRules.Sees(at.World, person, at.Cell);

        private static bool Knows(WorldState world, ActorRecord person, string type, string matter)
            => world.NpcMemory != null && world.NpcMemory.TryGet(person.Id, out var memory) && memory.Remembers(type) && memory.Events.Any(known => known.EventType == type && known.ItemTemplateId == matter);

        /// <summary>One stranger in one house on one day.</summary>
        private static string StrangerIn(DeedScene at, int house) => FormattableString.Invariant($"stranger/{at.Town.KeyOf(house)}/{at.World.Time.TotalMinutes / GameTime.MinutesPerDay}");

        public static bool IsArmed(WorldState world) => world.PlayerEquipment != null && !world.PlayerEquipment.GetEquippedItemId(EquipmentSlot.Weapon).IsEmpty;
    }
}
