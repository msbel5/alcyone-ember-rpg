using EmberCrpg.Simulation.Combat;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>Both the flat and the jointed animal follow the same windup. Only recovery is local to the view.</summary>
    public readonly struct BeastAttackPose
    {
        public readonly FoeMove Move;
        public readonly float Gather, Stretch, Cast;

        public BeastAttackPose(FoeMove move, float progress, float remaining = 1f)
        {
            Move = move;
            float release = move == FoeMove.Web ? 0.48f : move == FoeMove.Touch ? 0.58f : 0.74f;
            Stretch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(release, 1f, progress)) * remaining;
            Gather = Mathf.SmoothStep(0f, 1f, progress / release) * (remaining - Stretch);
            // Silk is already moving while the spider is unfolding its forelegs.
            Cast = move == FoeMove.Web ? Mathf.InverseLerp(release, 1f, progress) : Stretch;
        }

        public static string Warning(FoeMove move) => move switch
        {
            FoeMove.Bite => "IT DRAWS BACK · BITE",
            FoeMove.Touch => "IT DRAWS BACK · COLD TOUCH",
            FoeMove.Web => "IT DRAWS BACK · WEB · SIDESTEP",
            FoeMove.Leap => "IT DRAWS BACK · LEAP · SIDESTEP",
            _ => "IT DRAWS BACK"
        };

        // Delta from the rest mesh. The jaw hinge and the sleeve move with their parent bones.
        public static Vector3 Jaw(Vector3 point)
        {
            var pivot = new Vector3(0f, 0.785f, 0.66f);
            float weight = Mathf.InverseLerp(0.65f, 0.74f, point.z) * Mathf.InverseLerp(0.781f, 0.758f, point.y);
            return (Quaternion.AngleAxis(23f, Vector3.right) * (point - pivot) + pivot - point) * weight;
        }

        public static Vector3 Sleeve(Vector3 point)
        {
            // Straighten one bent elbow. The hem and hood stay clear of this part of the rig.
            var elbow = new Vector3(-0.3f, 1.2f, 0.17f);
            var shoulder = new Vector3(-0.22f, 1.44f, 0.03f);
            float weight = Mathf.InverseLerp(-0.105f, -0.17f, point.x) * Mathf.InverseLerp(0.01f, 0.13f, point.z)
                * Mathf.InverseLerp(1.55f, 1.4f, point.y);
            var reach = Quaternion.AngleAxis(-52f, Vector3.right);
            var lower = reach * (elbow - shoulder) + shoulder + Quaternion.AngleAxis(-2f, Vector3.right) * (point - elbow);
            var arm = Vector3.Lerp(reach * (point - shoulder) + shoulder, lower, Mathf.InverseLerp(0.11f, 0.24f, point.z));
            return (arm - point) * weight;
        }
    }
}
