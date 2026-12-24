using System.Collections.Generic;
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

        /// <summary>False when the prop is a whole room, where looking at a wall does not mean aiming at it.</summary>
        public virtual bool CanBeAimedAt => true;

        public abstract bool InReach(Vector3 player);

        public abstract void Use();

        protected virtual void OnEnable() => Enabled.Add(this);
        protected virtual void OnDisable() => Enabled.Remove(this);

        public static InteractProp Nearest(Vector3 player)
        {
            InteractProp best = null;
            float bestSqr = float.MaxValue;
            foreach (var prop in Enabled)
            {
                float sqr = (prop.transform.position - player).sqrMagnitude;
                if (sqr >= bestSqr || !prop.InReach(player)) continue;
                best = prop;
                bestSqr = sqr;
            }
            return best;
        }
    }
}
