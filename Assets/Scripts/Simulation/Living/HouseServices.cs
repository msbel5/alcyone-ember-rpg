using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// Who serves a guest in one of the houses that are open to everybody. A service is a person at work: without
    /// somebody of that trade in the same room there is none, whatever the sign over the door says. Asked for the
    /// prompt and asked again when the coin changes hands. All distances are metres from the middle of the town.
    /// </summary>
    public static class HouseServices
    {
        /// <summary>As far from the middle of a wall as a body stands that has come in.</summary>
        public const float Indoors = 0.35f;

        /// <summary>In gold.</summary>
        public const int BedPrice = 5;

        /// <summary>The one who serves there now, or null and the reason a guest can act on.</summary>
        /// <param name="guestFloor">Nobody serves through the ceiling.</param>
        /// <param name="forABed">The host comes when a guest calls for a bed, from below or from upstairs.</param>
        public static ActorRecord HostOf(WorldState world, TownPlan plan, SettlementId town, GridPosition centre, int house,
            float guestX, float guestZ, out string refusal, int guestFloor = 0, bool forABed = false)
        {
            refusal = "There is nobody here to serve you.";
            if (world?.NpcSeeds == null || plan == null || house < 0 || house >= plan.Buildings.Count) return null;
            var place = plan.Buildings[house];
            if (!HouseShape.IsInMainRoom(place, guestX - place.OriginX, guestZ - place.OriginZ, Indoors))
            {
                refusal = "Step inside first.";
                return null;
            }

            ActorRecord host = null;
            int best = int.MaxValue;
            string away = null;
            foreach (var seed in world.NpcSeeds)
            {
                int rank = seed == null || !seed.Home.Equals(town) || World.WagonDrivers.IsDriver(seed.Id) ? int.MaxValue : RankOf(plan.UseOf(house), seed.Role);
                if (rank >= best || !world.Actors.TryGet(Residents.BodyOf(seed.Id), out var person) || !person.IsAlive) continue;
                var at = person.Position.Translate(-centre.X, -centre.Y);
                if (!HouseShape.IsInside(place, at.X - place.OriginX, at.Y - place.OriginZ, 0f))
                {
                    away = away ?? person.Name + " is out. Come back later.";
                    continue;
                }
                // An innkeeper gets up for a late guest, the others open in the morning.
                if (person.ActionState.CurrentAction == ActorActionType.Sleep && plan.UseOf(house) != HouseUse.Inn)
                {
                    away = person.Name + " is asleep. Come back in the morning.";
                    continue;
                }
                bool lies = person.ActionState.CurrentAction == ActorActionType.Sleep; // and gets up
                if (!forABed && !lies && at.Floor != guestFloor)
                {
                    away = person.Name + (at.Floor > guestFloor ? " is upstairs." : " is downstairs.");
                    continue;
                }
                host = person;
                best = rank;
            }
            if (host == null) refusal = away ?? refusal;
            return host;
        }

        /// <summary>0 for the one whose house it is, more for a helper, and the largest number for everybody else.</summary>
        public static int RankOf(HouseUse house, NpcRole role)
        {
            switch (house)
            {
                case HouseUse.Inn: return role == NpcRole.Innkeeper ? 0 : int.MaxValue;
                case HouseUse.Temple: return role == NpcRole.Priest ? 0 : role == NpcRole.Healer ? 1 : int.MaxValue;
                case HouseUse.Shop: return role == NpcRole.Merchant ? 0 : role == NpcRole.Blacksmith ? 1 : int.MaxValue;
                case HouseUse.Market: return role == NpcRole.Merchant ? 0 : int.MaxValue;
                case HouseUse.Study: return role == NpcRole.Sage || role == NpcRole.Scholar ? 0 : int.MaxValue;
                default: return int.MaxValue;
            }
        }
    }
}
