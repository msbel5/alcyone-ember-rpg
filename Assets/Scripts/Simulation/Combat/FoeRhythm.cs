using System;
using EmberCrpg.Domain.Actors;

namespace EmberCrpg.Simulation.Combat
{
    public enum FoeBeat { None, DrawsBack, Springs, Lands }

    /// <summary>How a foe goes for somebody.</summary>
    public enum FoeMove { Strike, Leap, Bite, Web, Touch }

    /// <summary>
    /// The beat of one foe's blows: it draws back, the blow lands, it recovers. Drawing back is the player's
    /// moment to step away or raise a guard, recovering is the moment to strike. Seconds of play, not of the clock
    /// on the wall: the caller leaves out pauses and caps long frames. What a long frame ran over is taken off the next wait, so
    /// a slow machine meets the same fight as a fast one.
    /// </summary>
    public sealed class FoeRhythm
    {
        private float _wait;

        /// <summary>The arm is back and the feet are set. What it aims at may still walk away.</summary>
        public bool DrawnBack { get; private set; }
        /// <summary>It has left the ground.</summary>
        public bool InTheAir { get; private set; }
        public FoeMove Move { get; private set; }
        // One hit binds briefly. Reapplication refreshes, never stacks.
        public float WebSeconds { get; private set; }
        public void Snare() => WebSeconds = 1.4f;
        public float SecondsToContact { get; private set; }
        public float Progress => !DrawnBack ? 1f :
            Math.Max(0f, 1f - (_wait + (Move == FoeMove.Leap && !InTheAir ? FoeLeap.Flight : 0f)) / SecondsToContact);
        /// <summary>It has struck and is not ready again.</summary>
        public bool Recovers => !DrawnBack && _wait > 0f;

        public static FoeMove MoveFor(string role) => role switch
        {
            "monster_spider" => FoeMove.Web,
            "monster_wolf" => FoeMove.Bite,
            "monster_ghost" => FoeMove.Touch,
            _ => FoeMove.Strike
        };

        public static bool FacesTarget(GridPosition origin, GridPosition aimed, GridPosition now)
            => now.Floor == origin.Floor && (aimed.X - origin.X) * (now.X - origin.X)
                + (aimed.Y - origin.Y) * (now.Y - origin.Y) >= 0;

        public static float Windup(bool warden) => warden ? 1.1f : 0.6f;
        public static float Recovery(bool warden) => warden ? 2.2f : 1.8f;

        /// <summary>It would begin something new with the next tick.</summary>
        public bool IsReadyIn(float elapsed) => !DrawnBack && _wait - elapsed <= 0f;

        /// <summary>It lost its footing, or is still on its way, and needs so much longer.</summary>
        public void Stumble(float seconds) => _wait = Math.Max(0f, _wait) + seconds;

        /// <param name="inReach">There is something it could do now, and <paramref name="move"/> says what.</param>
        /// <summary><see cref="FoeBeat.Lands"/> says when, not whether: the caller measures the reach again.</summary>
        public FoeBeat Tick(float elapsed, bool inReach, bool warden, FoeMove move = FoeMove.Strike)
        {
            if (elapsed <= 0f) return FoeBeat.None;
            WebSeconds = Math.Max(0f, WebSeconds - elapsed);
            _wait -= elapsed;
            // Rounding at exact frame boundaries should not add a whole frame at just one refresh rate.
            if (_wait > 0.000001f) return FoeBeat.None;
            if (DrawnBack && Move == FoeMove.Leap && !InTheAir)
            {
                InTheAir = true;
                _wait += FoeLeap.Flight;
                return FoeBeat.Springs;
            }
            if (DrawnBack)
            {
                DrawnBack = InTheAir = false;
                _wait += Recovery(warden);
                return FoeBeat.Lands;
            }
            if (!inReach)
            {
                _wait = 0f;
                return FoeBeat.None;
            }
            DrawnBack = true;
            Move = move;
            _wait = move == FoeMove.Leap ? FoeLeap.Crouch : Windup(warden); // the whole of it, however long the frame was
            SecondsToContact = _wait + (move == FoeMove.Leap ? FoeLeap.Flight : 0f);
            return FoeBeat.DrawsBack;
        }
    }
}
