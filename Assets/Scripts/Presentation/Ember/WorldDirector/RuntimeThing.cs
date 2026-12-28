using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Simulation.Interaction;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// A door, a chest, a bench or the well as the interact key finds it. It knows its address and nothing else: whether it
    /// can be reached, what the key does and what comes of it are asked of the rules each time.
    /// </summary>
    public sealed class RuntimeThing : InteractProp
    {
        public const string Page = "thing";
        private const float Farthest = 3.2f; // no thing is reached from farther away, so nothing is asked before

        /// <summary>The empty address stands for a thing of a scene without a world.</summary>
        public FixtureId Id { get; private set; }

        /// <summary>What the page shows, and the deed that waits on it for a yes.</summary>
        public static FixtureId OnPage { get; private set; }
        public static DeedCommand? Pending { get; private set; }

        private static DomainSimulationAdapter Game => EmberDomainAdapterLocator.Current as DomainSimulationAdapter;

        public static RuntimeThing Attach(GameObject body, FixtureId id)
        {
            var thing = body.AddComponent<RuntimeThing>();
            thing.Id = id;
            return thing;
        }

        public override string Prompt => Game?.OfferOf(Id).Prompt ?? string.Empty;
        public override string Obstacle => Game?.OfferOf(Id).Obstacle;
        public override bool HasMore => Game != null && Game.OfferOf(Id).HasMore;
        public override bool KnowsItsWalls => true;

        public override bool InReach(Vector3 player)
        {
            var gap = transform.position - player;
            return gap.x * gap.x + gap.z * gap.z < Farthest * Farthest && Game != null && Game.Reaches(Id);
        }

        public override void Use()
        {
            var verb = Game.OfferOf(Id).Verb;
            if (verb == Deed.Put || verb == Deed.Look && (Id.Kind == FixtureKind.Chest || Id.Kind == FixtureKind.Seal)) ShowMore(); // one chooses there
            else Do(new DeedCommand(verb, Id));
        }

        public override void ShowMore() => ShowPage(Id, null);

        /// <summary>What needs a yes goes to the page first. A chest that was opened shows what is in it.</summary>
        internal static void Do(DeedCommand wish)
        {
            var result = Game.Do(wish);
            if (result.Reason == "consent") ShowPage(wish.Target, wish);
            else if (result.Done && wish.Verb == Deed.Open && wish.Target.Kind == FixtureKind.Chest) ShowPage(wish.Target, null);
            else if (result.Done) Happened(wish);
        }

        /// <summary>The body follows what the rules decided. A door and a lid look for themselves.</summary>
        public static void Happened(DeedCommand wish)
        {
            if (wish.Verb == Deed.Sit || wish.Verb == Deed.Rise) RuntimeSeat.Follow(Game, wish);
        }

        private static void ShowPage(FixtureId id, DeedCommand? pending)
        {
            OnPage = id;
            Pending = pending;
            ScreenRequestSignal.Request(Page);
        }
    }
}
