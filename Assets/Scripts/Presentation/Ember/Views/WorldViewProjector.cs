using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using WorldEventNarrator = EmberCrpg.Presentation.Visual.WorldEventNarrator;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>Pattern: projector. Why: keep world-state-to-scene sync out of the lifecycle host.</summary>
    public sealed class WorldViewProjector
    {
        private readonly IEmberSimulationClock _clock;
        private readonly IWorldViewReadModel _worldView;
        private ActorView[] _actorViews; // replaceable: late-spawned views must join the sync
        private readonly WorksiteView[] _worksiteViews;
        private readonly EventLogHudPanel _eventLogHud;
        private readonly WorldEventNarrator _eventNarrator = new WorldEventNarrator();
        private int _shownTick;

        public WorldViewProjector(
            IEmberSimulationClock clock,
            IWorldViewReadModel worldView,
            ActorView[] actorViews,
            WorksiteView[] worksiteViews,
            EventLogHudPanel eventLogHud)
        {
            _clock = clock;
            _worldView = worldView;
            _actorViews = actorViews ?? System.Array.Empty<ActorView>();
            _worksiteViews = worksiteViews ?? System.Array.Empty<WorksiteView>();
            _eventLogHud = eventLogHud;
        }

        /// <summary>INVARIANT FIX ('drifted 21m, deterministic'): views spawned AFTER host boot
        /// (streaming spawner, post-travel refills) never joined this once-captured array - they
        /// stood at their spawn anchor while their sim twins walked away. The host re-scans and
        /// swaps the array in whenever the spawner reports new views.</summary>
        public void ReplaceActorViews(ActorView[] actorViews)
        {
            _actorViews = actorViews ?? System.Array.Empty<ActorView>();
        }

        // Why: reuse the host's pre-existing world-to-scene projection without advancing simulation time.
        public void Project()
        {
            // More than a few minutes at once is a wait, a night or a load, nobody watched them walk.
            bool hoursWentBy = System.Math.Abs(_clock.TickIndex - _shownTick) > 5;
            _shownTick = _clock.TickIndex;
            for (int i = 0; i < _actorViews.Length; i++)
            {
                var actor = _actorViews[i];
                if (actor == null) continue; // despawned on site change (Unity destroyed-== null)
                ActorViewState state;
                bool resolved = actor.HasDomainActorId
                    ? _worldView.TryReadActor(actor.DomainActorId, out state)
                    : _worldView.TryReadActor(actor.DomainActorKey, out state);
                if (resolved)
                    actor.SetTarget(state, _worldView, hoursWentBy);
                else
                    actor.Leave();
            }

            for (int i = 0; i < _worksiteViews.Length; i++)
            {
                var worksite = _worksiteViews[i];
                if (_worldView.TryReadWorksite(worksite.name, out var state))
                    worksite.SetState(state);
            }
        }

        // Why: preserve the old tick order exactly: advance, sync scene views, then render the event log.
        public void ProjectTick(int tickIndex)
        {
            _clock.AdvanceTick(tickIndex);
            Project();
            _eventLogHud?.Render(_worldView.RecentWorldEvents(64), _eventNarrator);
        }
    }
}
