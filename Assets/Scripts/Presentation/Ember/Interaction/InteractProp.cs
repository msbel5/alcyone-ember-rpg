using System.Collections.Generic;
using EmberCrpg.Presentation.Ember.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Interaction
{
    /// <summary>
    /// A thing the player uses with the interact key: a chest, a hearth, an altar, a counter. Props never read
    /// the key themselves; <see cref="EmberPlayerInteractRaycaster"/> picks one target for each press.
    /// </summary>
    public abstract class InteractProp : MonoBehaviour
    {
        private static readonly List<InteractProp> Enabled = new List<InteractProp>();

        /// <summary>What the key does here, for example "Open the chest".</summary>
        public abstract string Prompt { get; }

        /// <summary>Why the key does nothing here right now, for example "Dreni is out. Come back later.", or null.</summary>
        public virtual string Obstacle => null;

        /// <summary>False when the prop is a whole room, where looking at a wall does not mean aiming at it.</summary>
        public virtual bool CanBeAimedAt => true;

        /// <summary>True when <see cref="InReach"/> has looked for walls itself. A door belongs to both sides of one.</summary>
        public virtual bool KnowsItsWalls => false;

        /// <summary>One of many small things side by side: it is meant only when the crosshair is on it.</summary>
        public virtual bool NeedsAim => false;

        /// <summary>There is more to do with it than the one thing the key does.</summary>
        public virtual bool HasMore => false;

        /// <summary>Opens the page with everything that can be done.</summary>
        public virtual void ShowMore() { }

        public abstract bool InReach(Vector3 player);

        public abstract void Use();

        protected virtual void OnEnable() => Enabled.Add(this);
        protected virtual void OnDisable() => Enabled.Remove(this);

        private const float InView = 60f, AtHand = 0.7f, Room = 1000f;

        /// <summary>What one means who looks this way and at nothing in particular: the service of the room, else the nearest
        /// thing before the eyes. A chest in the temple has to be looked at.</summary>
        public static InteractProp Nearest(Vector3 player, Vector3 forward)
        {
            InteractProp best = null;
            float least = float.MaxValue;
            forward.y = 0f;
            foreach (var prop in Enabled)
            {
                if (prop.NeedsAim) continue;
                var gap = prop.transform.position - player;
                gap.y = 0f;
                float far = gap.magnitude;
                if (!prop.CanBeAimedAt) far -= Room;
                else if (far > AtHand && Vector3.Angle(forward, gap) > InView) continue;
                if (far >= least || !prop.InReach(player) || !prop.KnowsItsWalls && !UnderOneRoof(player, prop.transform.position)) continue;
                best = prop;
                least = far;
            }
            return best;
        }

        /// <summary>In the same house or both in the open. A wall between two metres makes them far apart.</summary>
        public static bool UnderOneRoof(Vector3 player, Vector3 other)
        {
            foreach (var house in BuildingAccessibilityVolume.All)
                if (house.Contains(other) != house.Contains(player)) return false;
            return true;
        }
    }
}
