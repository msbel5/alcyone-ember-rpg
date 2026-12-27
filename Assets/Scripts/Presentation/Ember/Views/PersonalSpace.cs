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
        private const float Ahead = 1.2f; // seconds, in which one can step half of it aside
        private const float Back = 0.25f;

        /// <summary>Where this figure wants to stand, measured from its way, so that nobody is in its space now or in a moment.</summary>
        /// <param name="aside">Where it stands already.</param>
        public static Vector3 Apart(ActorView self, Vector3 feet, Vector3 aside, Vector3 pace)
        {
            var at = feet + Vector3.MoveTowards(aside, Vector3.zero, Back); // nobody there: back to the middle of the way
            if (Yield(self, ref at, pace, 0f)) at = feet + aside;
            for (int round = 0; round < 2; round++) Yield(self, ref at, pace, 0.5f);
            return Vector3.ClampMagnitude(at - feet, Farthest);
        }

        private static bool Yield(ActorView self, ref Vector3 at, Vector3 pace, float share)
        {
            bool met = false;
            foreach (var other in ActorView.Shown)
            {
                if (other == self || other.Bed != null || other.HasFallen || Mathf.Abs(other.transform.position.y - self.transform.position.y) > 1f) continue;
                var way = Step(at - other.transform.position, pace, other.Pace, self.GetInstanceID(), other.GetInstanceID());
                if (way == Vector3.zero) continue;
                met = true;
                at += way * share;
            }
            return met;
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
