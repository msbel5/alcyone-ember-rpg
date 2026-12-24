using System;

namespace EmberCrpg.Simulation.Combat
{
    public enum FoeBeat { None, DrawsBack, Lands }

    /// <summary>
    /// The beat of one foe's blows: it draws back, the blow lands, it recovers. Drawing back is the player's
    /// moment to step away or raise a guard, recovering is the moment to strike. Seconds of play, not of the clock
    /// on the wall: the caller leaves out pauses and caps long frames.
    /// </summary>
    public sealed class FoeRhythm
    {
        private float _wait;

        /// <summary>The arm is back and the feet are set. What it aims at may still walk away.</summary>
        public bool DrawnBack { get; private set; }

        public static float Windup(bool warden) => warden ? 1.1f : 0.6f;
        public static float Recovery(bool warden) => warden ? 2.2f : 1.8f;

        /// <summary><see cref="FoeBeat.Lands"/> says when, not whether: the caller measures the reach again.</summary>
        public FoeBeat Tick(float elapsed, bool inReach, bool warden)
        {
            _wait = Math.Max(0f, _wait - elapsed);
            if (_wait > 0f) return FoeBeat.None;
            if (DrawnBack)
            {
                DrawnBack = false;
                _wait = Recovery(warden);
                return FoeBeat.Lands;
            }
            if (!inReach) return FoeBeat.None;
            DrawnBack = true;
            _wait = Windup(warden);
            return FoeBeat.DrawsBack;
        }
    }
}
