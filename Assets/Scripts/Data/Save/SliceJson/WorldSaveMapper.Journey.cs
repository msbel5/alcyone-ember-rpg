using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Overland;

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

        private static string Named(string text) => string.IsNullOrEmpty(text) ? null : text; // the file knows no null
    }
}
