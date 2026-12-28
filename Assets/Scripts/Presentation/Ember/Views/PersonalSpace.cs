using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// People do not walk through each other. Whoever comes towards somebody goes a little to the right, whoever stands with
    /// somebody on one spot stands beside them, and each of the two does half of it. Only the figures give way: where a person
    /// is in the world does not change by it.
    /// </summary>
    public static class PersonalSpace
    {
        /// <summary>Metres from the middle of one body to the middle of the other.</summary>
        public const float Shoulders = 0.75f;
        /// <summary>As far as anybody leaves their way for it. The next cell may be a wall.</summary>
        public const float Farthest = 0.5f;
        internal const float Ahead = 1.2f; // seconds, in which one can step half of it aside
        private static readonly CrowdFrame Street = new CrowdFrame();
        private static int _frame = -1;

        internal static void Invalidate() => _frame = -1;

        /// <summary>Where this figure wants to stand, measured from its way, so that nobody is in its space now or in a moment.</summary>
        /// <param name="aside">Where it stands already.</param>
        public static Vector3 Apart(ActorView self, Vector3 feet, Vector3 aside, Vector3 pace)
        {
            // One pose per neighbour for this frame, regardless of which actor Unity updates first.
            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
                Street.Clear();
                foreach (var view in ActorView.Shown)
                    if (view.Bed == null && !view.HasFallen)
                        Street.Add(view.DomainActorId.Value, view.GetInstanceID(), view.transform.position, view.Pace);
            }
            return Street.Apart(self.GetInstanceID(), self.transform.position.y, feet, aside, pace);
        }

        /// <summary>The whole step that would keep the two apart, or none when they do not meet.</summary>
        /// <param name="gap">From the other one to this one.</param>
        /// <param name="self">Two who are alike in everything still have two numbers.</param>
        public static Vector3 Step(Vector3 gap, Vector3 pace, Vector3 others, int self, int other)
        {
            gap.y = 0f;
            var towards = new Vector3(pace.x - others.x, 0f, pace.z - others.z);
            bool moving = towards.sqrMagnitude > 0.04f;
            if (moving) gap += towards * Mathf.Clamp(-Vector3.Dot(gap, towards) / towards.sqrMagnitude, 0f, Ahead);
            float apart = gap.magnitude;
            if (apart > Shoulders - 0.01f) return Vector3.zero;
            if (apart > 0.05f) return gap * ((Shoulders - apart) / apart);
            // Straight at each other: everybody keeps to the right. On one spot one goes left and one right, and of three no two the same way.
            var along = moving ? towards : pace.sqrMagnitude > 0.04f ? new Vector3(pace.x, 0f, pace.z) : Quaternion.Euler(0f, (self ^ other) & 127, 0f) * Vector3.forward;
            return Vector3.Cross(Vector3.up, along.normalized) * (moving || self < other ? Shoulders : -Shoulders);
        }
    }
}
