using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>One resident as the town screen shows them. Needs are pressure: 0 is content, 100 is desperate.</summary>
    public readonly struct TownPerson
    {
        public TownPerson(string name, string role, string doing, int hunger, int fatigue, int thirst)
        { Name = name; Role = role; Doing = doing; Hunger = hunger; Fatigue = fatigue; Thirst = thirst; }

        public readonly string Name, Role, Doing;
        public readonly int Hunger, Fatigue, Thirst;
    }

    /// <summary>The settlement the player stands in: who lives there, what they eat from and what they talk about.</summary>
    public sealed class TownReport
    {
        public string Name;
        public int Food, AtWork;
        /// <summary>The families of its houses, and for how many days they have bread. -1 where nobody has counted yet.</summary>
        public int Families, FamilyDays = -1;
        public string News, Trouble;
        public readonly List<TownPerson> People = new List<TownPerson>();
    }

    public sealed partial class DomainSimulationAdapter
    {
        public TownReport ReadTown()
        {
            var here = CurrentSettlementOrStart;
            var site = SettlementSiteId(here);
            var town = new TownReport { Name = ResolveStartingSettlementName() };
            foreach (var actor in _world.Actors.Records)
            {
                if (actor == null || !actor.IsAlive || actor.Role == ActorRole.Player) continue;
                var seed = ResolveNpcForActor(actor);
                // A hostile in hiding is not public knowledge, so the list leaves them out.
                if (seed == null || !seed.Home.Equals(here) || seed.Role == EmberCrpg.Domain.Worldgen.NpcRole.Outlaw) continue;
                if (actor.ActionState.CurrentIntent is ActorIntent.Work or ActorIntent.Plant or ActorIntent.Harvest or ActorIntent.Watch) town.AtWork++;
                town.People.Add(new TownPerson(actor.Name, seed.Role.ToString(), EmberCrpg.Simulation.Overland.Wayfarers.IsAway(_world, actor.Id) ? "away on the road" : DescribeActivity(actor) ?? DescribeTrouble(actor),
                    actor.Needs.Hunger.Value, actor.Needs.Fatigue.Value, actor.Needs.Thirst.Value));
            }
            town.People.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

            var foods = FoodPileCache.FoodTags(_world);
            foreach (var entry in FoodPileCache.Build(_world, foods))
                if (entry.Pile.SiteId.Equals(site))
                    foreach (var food in foods) town.Food += entry.Pile.Get(food);
            if (_world.Overland?.FactsOf(here) is { } facts && FamilyStores.Mouths(_world, facts) is > 0 and var mouths)
            {
                town.Families = mouths;
                if (FamilyStores.Of(_world, here.Value) is { } larder) town.FamilyDays = larder.Food / mouths;
            }
            town.News = _world.Rumors?.FindLast(rumor => rumor.SiteId.Equals(site))?.Text;
            town.Trouble = TownTrouble(site, town);
            return town;
        }

        // What anybody can see for themselves by walking round: empty larder, cold forge.
        private string TownTrouble(EmberCrpg.Domain.Core.SiteId site, TownReport town)
        {
            if (town.FamilyDays == 0) return "The families have nothing left at home. Some speak of leaving.";
            if (town.Food < town.People.Count) return town.Food == 0 ? "The larder is empty." : "Food is running short.";
            bool forge = false;
            foreach (var bench in _world.Worksites.Records)
                forge |= bench.SiteId.Equals(site) && bench.IsActive && bench.Kind == EmberCrpg.Domain.Process.WorksiteKind.Furnace;
            int Stock(string tag) => EmberCrpg.Simulation.Inventory.SettlementTradeService.TownStock(_world, site, tag);
            if (forge && Stock("iron_ore") < 2) return "The forge is cold, there is no ore.";
            if (forge && Stock("fuel") < 1) return "The forge is cold, there is no fuel.";
            return null;
        }

        private string DescribeTrouble(ActorRecord actor)
        {
            switch (EmberCrpg.Simulation.Living.Actions.BlockedRoutes.Last(_world, actor.Id, _world.Time))
            {
                case ActorIntent.None: return null;
                case ActorIntent.Eat: return "cannot reach the food";
                case ActorIntent.Rest: return "cannot reach their bed";
                case ActorIntent.Work: return "cannot reach the workplace";
                default: return "finds the way blocked";
            }
        }
    }
}
