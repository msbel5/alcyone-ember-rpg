using System.Collections.Generic;

namespace EmberCrpg.Domain.Overland
{
    public enum WayKind { Road = 0, OpenLand = 1, Ship = 2 }

    /// <summary>Underway the clock moves the party. Halted the player walks and camps. An event waits for an answer.</summary>
    public enum JourneyStatus { Underway = 1, Halted = 2, Event = 3 }

    /// <summary>The way from one tile to the next.</summary>
    public sealed class JourneyLeg
    {
        public int X, Y;
        public WayKind Kind;
        /// <summary>Minutes on the quay before the ship leaves.</summary>
        public int Wait;
        /// <summary>Minutes on the way itself.</summary>
        public int Minutes;
        /// <summary>Gold for the whole party, paid once when it goes on board.</summary>
        public int Fare;

        public JourneyLeg Copy() => (JourneyLeg)MemberwiseClone();
    }

    /// <summary>
    /// A journey underway: the way as it was laid and agreed to, and how far the party has come. The goal is only an
    /// intention. Where the party stands follows from the legs behind it and the minutes spent on the present one.
    /// </summary>
    public sealed class Journey
    {
        /// <summary>The rules that laid this way. A way is walked as it was agreed to, also when the rules have changed since.</summary>
        public int Rules;
        /// <summary>Settlement ids. From is 0 when the party set out from open land.</summary>
        public ulong From, To;
        public WorldSpot Start;
        public List<JourneyLeg> Legs = new List<JourneyLeg>();
        /// <summary>The leg the party is on, and the minutes it has spent on it, the wait for a ship included.</summary>
        public int Leg, Minutes;
        public JourneyStatus Status = JourneyStatus.Underway;
        /// <summary>The last leg whose fare was paid, or -1.</summary>
        public int PaidLeg = -1;
        /// <summary>Minutes of the whole journey so far, delays included.</summary>
        public int Spent;
        /// <summary>What happened on this road, oldest first: the leg and the name of the event.</summary>
        public List<string> Events = new List<string>();
        /// <summary>The event that waits for an answer, or null.</summary>
        public string Waiting;
        /// <summary>What this leg still has in store, and the minute of the leg at which it comes. Null for a quiet one.</summary>
        public string Coming;
        public int ComingAt;
        /// <summary>Whom the event is about, settled together with it and not chosen anew afterwards. 0 where it is about nobody, and
        /// in saves from before.</summary>
        public ulong ComingWho, WaitingWho;
        /// <summary>The minute of the world at which the party halted, 0 while it is underway.</summary>
        public long HaltedAt;
        /// <summary>How many travellers the fares are for.</summary>
        public int Travellers = 1;
        /// <summary>The minute at which the ship of the paid passage leaves, 0 without one.</summary>
        public long SailsAt;
        /// <summary>Minutes the party still loses on this spot, by waiting or by going round something.</summary>
        public int Delay;
        /// <summary>Seconds on the wall the player has looked on, over every halt and load.</summary>
        public double Watched;

        public JourneyLeg Now => Leg < Legs.Count ? Legs[Leg] : null;
        public bool IsAtGoal => Leg >= Legs.Count;
        public bool OnBoard => Now is { Kind: WayKind.Ship } leg && Minutes >= leg.Wait;

        public int MinutesLeft
        {
            get
            {
                int left = Delay - Minutes;
                for (int i = Leg; i < Legs.Count; i++) left += Legs[i].Wait + Legs[i].Minutes;
                return IsAtGoal ? 0 : left;
            }
        }

        /// <summary>Where the party is on the straight line between the middles of two tiles.</summary>
        public WorldSpot Spot(OverlandMap map)
        {
            var from = Leg == 0 ? Start : new WorldSpot(Legs[Leg - 1].X, Legs[Leg - 1].Y);
            var leg = Now;
            if (leg == null) return from;
            var (east, north) = from.To(new WorldSpot(leg.X, leg.Y), map);
            double part = leg.Minutes == 0 ? 1d : System.Math.Max(0, Minutes - leg.Wait) / (double)leg.Minutes;
            return from.Moved(east * part, north * part, map);
        }
    }
}
