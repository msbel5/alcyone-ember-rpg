using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Process;

// Design note:
// ActorRecord is Sprint 1's deterministic actor state bag for movement, combat, dialogue, and saves.
// Inputs: core identity, role, stats, vitals, position, and narrow combat fields.
// Outputs: mutable pure-Domain actor state with no Unity dependency.
// Bible reference: ARCHITECTURE.md Part 1, PRD FR-01/FR-02/FR-04.
namespace EmberCrpg.Domain.Actors
{
    /// <summary>Pure actor record used by slice simulation and save/load mapping.</summary>
    public sealed class ActorRecord
    {
        private readonly List<string> _topicIds;
        private readonly List<string> _askedTopicIds;
        private readonly List<ActorJobPreference> _jobPreferences;

        public ActorRecord(
            ActorId id,
            string name,
            ActorRole role,
            EmberStatBlock stats,
            ActorVitals vitals,
            GridPosition position,
            int accuracy,
            int dodge,
            int armor,
            int baseDamage,
            IEnumerable<string> topicIds = null,
            IEnumerable<ActorJobPreference> jobPreferences = null,
            ActorScheduleState scheduleState = default,
            ActorNeeds needs = default,
            ActorMood mood = default,
            MemoryComponent memory = null,
            GridPosition? home = null,
            GridPosition? dayAnchor = null,
            ActorActionState actionState = default)
        {
            Id = id;
            Name = name;
            Role = role;
            Stats = stats;
            Vitals = vitals;
            Position = position;
            Home = home ?? position;
            DayAnchor = dayAnchor ?? position;
            Accuracy = accuracy;
            Dodge = dodge;
            Armor = armor;
            BaseDamage = baseDamage;
            _topicIds = topicIds == null ? new List<string>() : new List<string>(topicIds);
            _askedTopicIds = new List<string>();
            _jobPreferences = new List<ActorJobPreference>();
            ApplyJobPreferences(jobPreferences);
            ScheduleState = scheduleState;
            ActionState = actionState;
            Needs = needs;
            Mood = mood;
            Memory = memory ?? (id.IsEmpty ? null : new MemoryComponent(id));
            if (Memory != null && !Memory.OwnerId.Equals(id))
                throw new ArgumentException("Actor memory owner must match the actor id.", nameof(memory));
        }

        public ActorId Id { get; }
        public string Name { get; }
        public ActorRole Role { get; }
        public EmberStatBlock Stats { get; }
        public GridPosition Position { get; private set; }
        public GridPosition Home { get; private set; }
        public GridPosition DayAnchor { get; private set; }
        public ActorVitals Vitals { get => _vitals; private set => _vitals = value; }
        private ActorVitals _vitals;
        /// <summary>How many times health was lost. First aid treats each wound once.</summary>
        public int Wounds { get; private set; }
        public int Accuracy { get; }
        public int Dodge { get; }
        public int Armor { get; }
        public int BaseDamage { get; }
        public bool IsAlive => !_vitals.IsDead;
        public IReadOnlyList<string> TopicIds => _topicIds;
        public IReadOnlyList<string> AskedTopicIds => _askedTopicIds;
        public IReadOnlyList<ActorJobPreference> JobPreferences => _jobPreferences;
        public ActorScheduleState ScheduleState { get; private set; }
        public ActorActionState ActionState { get { WriteDownTheNight(); return _actionState; } private set { EndTheNight(); _actionState = value; } }
        private ActorActionState _actionState;
        /// <summary>What they do right now. Asked of everybody several times a minute, so the whole state is not handed over for it.</summary>
        public ActorActionType CurrentAction => _actionState.CurrentAction;
        public ActorNeeds Needs { get { WriteDownTheNight(); return _needs; } private set { EndTheNight(); _needs = value; } }
        private ActorNeeds _needs;
        public ActorMood Mood { get { WriteDownTheNight(); return _mood; } private set { EndTheNight(); _mood = value; } }
        private ActorMood _mood;
        public MemoryComponent Memory { get; private set; }

        // Nearly everybody stands where they stood a minute ago, and asking them again gives the same answer. These two
        // marks say what they were asked under: the outlook in which they found nothing to do, and the hour in which they
        // had nowhere to go. Whatever changes about the person clears both. They are derived and never saved.
        private long _idleUnder, _standsIn;
        internal World.ActorStore Keeper;
        internal int Place;
        public bool IsIdleUnder(long outlook) => _idleUnder == outlook;
        public bool StandsIn(long hour) => _standsIn == hour;

        public void FoundNothingToDo(long outlook)
        {
            _idleUnder = outlook;
            if (_standsIn > 0) Rest();
        }

        public void HasNowhereToGo(long hour)
        {
            _standsIn = hour;
            if (_idleUnder > 0) Rest();
        }

        /// <summary>Nobody looks at this person again before something stirs them, or everybody.</summary>
        public void Rest() => Keeper?.Attend(this, false);

        public void Stir()
        {
            EndTheNight();
            _idleUnder = _standsIn = 0;
            Keeper?.Attend(this, true);
        }

        // A night that nobody disturbs is not written down minute by minute. Whoever reads what it changes, or changes
        // it, finds it written down up to the present minute.
        private long _sleepsSince = -1;

        /// <summary>From now on every minute is like the last one, until something stirs this sleeper.</summary>
        public void SleepsUndisturbed()
        {
            if (Keeper == null) return;
            _sleepsSince = Keeper.MinutesOf(this);
            Rest();
        }

        private void WriteDownTheNight()
        {
            if (_sleepsSince < 0) return;
            int minutes = (int)(Keeper.MinutesOf(this) - _sleepsSince);
            if (minutes == 0) return;
            _sleepsSince += minutes;
            (_actionState, _needs, _mood) = Keeper.Night(_actionState, _needs, _mood, minutes);
        }

        internal void EndTheNight()
        {
            if (_sleepsSince < 0) return;
            WriteDownTheNight();
            _sleepsSince = -1;
        }

        public void MoveTo(GridPosition position)
        {
            Position = position;
            Stir();
        }

        /// <summary>A new bed, and a new place to spend the day.</summary>
        public void Rehome(GridPosition home, GridPosition dayAnchor)
        {
            Home = home;
            DayAnchor = dayAnchor;
            Stir();
        }

        public ActorRecord WithHomeAndAnchor(GridPosition home, GridPosition dayAnchor)
        {
            var copy = new ActorRecord(
                Id,
                Name,
                Role,
                Stats,
                Vitals,
                Position,
                Accuracy,
                Dodge,
                Armor,
                BaseDamage,
                _topicIds,
                _jobPreferences,
                ScheduleState,
                Needs,
                Mood,
                Memory,
                home,
                dayAnchor);
            copy.ReplaceAskedTopics(_askedTopicIds);
            copy.Wounds = Wounds;
            // W32: the mapper once dropped Home/DayAnchor on this copy path ("sleeping pile" bug);
            // ActionState must not repeat that class of loss.
            copy.ApplyActionState(ActionState);
            return copy;
        }

        public void ApplyVitals(ActorVitals vitals)
        {
            if (vitals.Health.Current < Vitals.Health.Current) Wounds++;
            Vitals = vitals;
            Stir();
        }

        public void RestoreWounds(int wounds) => Wounds = wounds;

        public void RecordTopic(string topicId)
        {
            if (!_askedTopicIds.Contains(topicId))
                _askedTopicIds.Add(topicId);
        }

        public void ReplaceAskedTopics(IEnumerable<string> topicIds)
        {
            _askedTopicIds.Clear();
            if (topicIds == null)
                return;

            foreach (var topicId in topicIds)
            {
                RecordTopic(topicId);
            }
        }

        public void ApplyJobPreferences(IEnumerable<ActorJobPreference> preferences)
        {
            if (preferences == null)
            {
                _jobPreferences.Clear();
                Stir();
                return;
            }

            var replacement = new List<ActorJobPreference>();

            foreach (var preference in preferences)
            {
                if (replacement.Any(existing => existing.Kind == preference.Kind))
                    throw new InvalidOperationException($"ActorRecord already has a preference for {preference.Kind}.");

                replacement.Add(preference);
            }

            _jobPreferences.Clear();
            _jobPreferences.AddRange(replacement);
            Stir();
        }

        public void ApplyScheduleState(ActorScheduleState scheduleState)
        {
            ScheduleState = scheduleState;
            Stir();
        }

        // CONSTRAINT (single writer): only ActionLifecycleSystem may call this in simulation code.
        // Save/load (ActorSaveMapper) is the second legitimate caller. Anything else is a puppet-master
        // regression — FieldOwnershipRegistry lists the owner; the W32 review gate greps call sites.
        public void ApplyActionState(ActorActionState actionState)
        {
            ActionState = actionState;
            Stir();
        }

        public void ApplyNeeds(ActorNeeds needs)
        {
            Needs = needs;
            Stir();
        }

        public void ApplyMood(ActorMood mood)
        {
            Mood = mood;
            Stir();
        }

        public void ApplyMemory(MemoryComponent memory)
        {
            if (memory == null)
                throw new ArgumentNullException(nameof(memory));
            if (!memory.OwnerId.Equals(Id))
                throw new ArgumentException("Actor memory owner must match the actor id.", nameof(memory));

            Memory = memory;
        }
    }
}
