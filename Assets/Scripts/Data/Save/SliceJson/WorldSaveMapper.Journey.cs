using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Data.Save
{
    public static partial class WorldSaveMapper
    {
        private static JourneySaveData ToJourneyData(Journey journey) => journey == null ? null : new JourneySaveData
        {
            rules = journey.Rules, from = journey.From, to = journey.To,
            startX = journey.Start.X, startY = journey.Start.Y, startEast = journey.Start.East, startNorth = journey.Start.North,
            legX = journey.Legs.Select(leg => leg.X).ToArray(), legY = journey.Legs.Select(leg => leg.Y).ToArray(),
            legKind = journey.Legs.Select(leg => (int)leg.Kind).ToArray(), legWait = journey.Legs.Select(leg => leg.Wait).ToArray(),
            legMinutes = journey.Legs.Select(leg => leg.Minutes).ToArray(), legFare = journey.Legs.Select(leg => leg.Fare).ToArray(),
            leg = journey.Leg, minutes = journey.Minutes, status = (int)journey.Status, paidLeg = journey.PaidLeg, spent = journey.Spent,
            events = journey.Events.ToArray(), waiting = journey.Waiting, coming = journey.Coming, comingAt = journey.ComingAt, delay = journey.Delay, watched = journey.Watched,
            comingWho = journey.ComingWho, waitingWho = journey.WaitingWho, haltedAt = journey.HaltedAt, sailsAt = journey.SailsAt, travellers = journey.Travellers,
        };

        private static WayfarerSaveData[] ToWayfarerData(List<Wayfarer> rows) => (rows ?? new List<Wayfarer>()).Select(row => new WayfarerSaveData
        {
            who = row.Who.Value, town = row.Town, wagon = row.Wagon, cartX = row.Cart.X, cartY = row.Cart.Y, leavesAt = row.LeavesAt, homeAt = row.HomeAt, flees = row.Flees,
        }).ToArray();

        private static List<Wayfarer> ToWayfarers(WayfarerSaveData[] rows) => (rows ?? Array.Empty<WayfarerSaveData>()).Where(row => row != null && row.who != 0UL).Select(row => new Wayfarer
        {
            Who = new ActorId(row.who), Town = row.town, Wagon = row.wagon, Cart = new GridPosition(row.cartX, row.cartY), LeavesAt = row.leavesAt, HomeAt = row.homeAt, Flees = row.flees,
        }).ToList();

        // A row that does not add up is no journey. The party then stands where it was last seen and may plan anew.
        private static Journey ToJourney(JourneySaveData data)
        {
            int legs = data?.legX?.Length ?? 0;
            if (legs == 0 || data.to == 0UL || !Enum.IsDefined(typeof(JourneyStatus), data.status) || data.leg < 0 || data.leg > legs || data.minutes < 0
                || new[] { data.legY, data.legKind, data.legWait, data.legMinutes, data.legFare }.Any(row => row == null || row.Length != legs)) return null;
            var journey = new Journey
            {
                Rules = data.rules, From = data.from, To = data.to, Start = new WorldSpot(data.startX, data.startY, data.startEast, data.startNorth),
                Leg = data.leg, Minutes = data.minutes, Status = (JourneyStatus)data.status, PaidLeg = data.paidLeg, Spent = data.spent,
                Events = new List<string>(data.events ?? Array.Empty<string>()), Waiting = Named(data.waiting), Coming = Named(data.coming), ComingAt = data.comingAt, Delay = Math.Max(0, data.delay), Watched = data.watched,
                ComingWho = data.comingWho, WaitingWho = data.waitingWho, HaltedAt = data.haltedAt, SailsAt = data.sailsAt, Travellers = Math.Max(0, data.travellers),
            };
            for (int i = 0; i < legs; i++)
                journey.Legs.Add(new JourneyLeg { X = data.legX[i], Y = data.legY[i], Kind = (WayKind)data.legKind[i], Wait = data.legWait[i], Minutes = data.legMinutes[i], Fare = data.legFare[i] });
            if (journey.Status == JourneyStatus.Event && journey.Waiting == null) journey.Status = JourneyStatus.Halted;
            return journey;
        }

        private static PlaceSaveData[] ToPlaceData(List<OverlandSettlement> places) => (places ?? new List<OverlandSettlement>()).Select(place => new PlaceSaveData
        {
            id = place.Id.Value, x = place.TilePosition.X, y = place.TilePosition.Y, name = place.Name,
        }).ToArray();

        private static List<OverlandSettlement> ToDelves(PlaceSaveData[] rows) => (rows ?? Array.Empty<PlaceSaveData>()).Where(row => row != null && row.id != 0UL && row.x >= 0 && row.y >= 0 && !string.IsNullOrWhiteSpace(row.name))
            .Select(row => new OverlandSettlement(new SettlementId(row.id), SettlementKind.Dungeon, new GridPosition(row.x, row.y), row.name, "dungeon")).ToList();

        private static FerrySaveData[] ToFerryData(List<Ferry> ferries) => (ferries ?? new List<Ferry>()).Select(boat => new FerrySaveData { fromX = boat.FromX, fromY = boat.FromY, toX = boat.ToX, toY = boat.ToY }).ToArray();

        private static List<Ferry> ToFerries(FerrySaveData[] rows) => (rows ?? Array.Empty<FerrySaveData>()).Where(row => row != null)
            .Select(row => new Ferry { FromX = row.fromX, FromY = row.fromY, ToX = row.toX, ToY = row.toY }).ToList();

        private static string Named(string text) => string.IsNullOrEmpty(text) ? null : text; // the file knows no null
    }
}
