using EmberCrpg.Simulation.Combat;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>How a blow ended, as the player sees and hears it.</summary>
    public enum Blow { Hit, Miss, Blocked, Warded, OutOfReach, Fizzled }

    /// <summary>
    /// F10 hit-feel mirror ("savaşamadım" follow-up): the adapter raises a stamp when the player's strike
    /// lands or fells a world actor; ActorCombatFeedbackView instances poll the stamp and react (red flash,
    /// fall flat). Stamp pattern instead of a consume-flag because MANY views read the same feed — each
    /// remembers the last stamp it saw, so one event fans out without any consumer eating it.
    /// </summary>
    public static class WorldCombatFeedbackFeed
    {
        public static int HitStamp { get; private set; }
        public static ulong HitTargetId { get; private set; }
        // F29: what the strike LANDED ON — the bestiary's hit material ("flesh"/"bone"/"hide"/
        // "chitin"/"wail") keys the audio director's impact variant.
        public static string HitMaterial { get; private set; } = "flesh";
        public static int FelledStamp { get; private set; }
        public static ulong FelledTargetId { get; private set; }

        public static void RaiseHit(ulong targetActorId, string hitMaterial = "flesh")
        {
            HitTargetId = targetActorId;
            HitMaterial = string.IsNullOrEmpty(hitMaterial) ? "flesh" : hitMaterial;
            HitStamp++;
        }

        public static void RaiseFelled(ulong targetActorId)
        {
            FelledTargetId = targetActorId;
            FelledStamp++;
        }

        /// <summary>Who has drawn back for a blow, 0 for nobody. A state and not a stamp: it holds through a pause.</summary>
        public static ulong WindupId { get; private set; }
        public static int WindupStamp { get; private set; }

        // One windup stamp and one locked line in scene metres, shared by both body renderers.
        public static FoeMove Attack { get; private set; }
        public static ulong AttackTarget { get; private set; }
        public static (float X, float Z) AttackFrom { get; private set; }
        public static (float X, float Z) AttackTo { get; private set; }
        public static float AttackSeconds { get; private set; }
        public static float AttackProgress { get; private set; }

        public static void RaiseWindup(ulong attackerActorId, FoeMove move = FoeMove.Strike, ulong target = 0UL,
            (float X, float Z) from = default, (float X, float Z) to = default, float seconds = 0.6f)
        {
            Attack = move;
            AttackTarget = target;
            AttackFrom = from;
            AttackTo = to;
            AttackSeconds = seconds;
            AttackProgress = 0f;
            WindupId = attackerActorId;
            WindupStamp++;
            Crouch = default; // a leap says so right after
        }

        public static void AdvanceWindup(float progress) => AttackProgress = progress;

        public static float WebSeconds { get; internal set; }

        public static void CalmDown()
        {
            WindupId = AttackTarget = 0UL;
            WebSeconds = AttackProgress = AttackSeconds = 0f;
            Attack = FoeMove.Strike;
            Crouch = default;
        }

        /// <summary>Who crouches for a leap, from where, where it will come down, both in metres from the middle of the place, and how
        /// long that takes from now on.</summary>
        public static (ulong Id, (float X, float Z) From, (float X, float Z) To, float Seconds) Crouch { get; private set; }
        public static int CrouchStamp { get; private set; }

        public static void RaiseCrouch(ulong foe, (float X, float Z) from, (float X, float Z) to, float seconds)
        {
            Crouch = (foe, from, to, seconds);
            CrouchStamp++;
        }

        /// <summary>Who has left the ground, where it comes down, and how long it is in the air.</summary>
        public static (ulong Id, (float X, float Z) To, float Seconds) Leap { get; private set; }
        public static int LeapStamp { get; private set; }

        public static void RaiseLeap(ulong foe, (float X, float Z) to, float seconds)
        {
            Leap = (foe, to, seconds);
            LeapStamp++;
        }

        // F14: the ENEMY's own swing — its billboard lunges for 0.2s (attack tell without animation).
        public static int EnemyStrikeStamp { get; private set; }
        public static ulong EnemyStrikeId { get; private set; }

        public static void RaiseEnemyStrike(ulong attackerActorId)
        {
            WindupId = 0UL;
            AttackProgress = 1f;
            EnemyStrikeId = attackerActorId;
            EnemyStrikeStamp++;
        }

        // How the last blow ended, one each way. The HUD and the ear read these.
        public static int MyBlowStamp { get; private set; }
        public static Blow MyBlow { get; private set; }
        public static int MyBlowDamage { get; private set; }
        public static ulong MyBlowTargetId { get; private set; }

        public static void RaiseMyBlow(Blow blow, int damage = 0, ulong targetActorId = 0UL)
        {
            MyBlow = blow;
            MyBlowDamage = damage;
            MyBlowTargetId = targetActorId;
            MyBlowStamp++;
        }

        public static int FoeBlowStamp { get; private set; }
        public static Blow FoeBlow { get; private set; }
        public static int FoeBlowDamage { get; private set; }

        public static void RaiseFoeBlow(Blow blow, int damage = 0)
        {
            FoeBlow = blow;
            FoeBlowDamage = damage;
            FoeBlowStamp++;
        }
    }
}
