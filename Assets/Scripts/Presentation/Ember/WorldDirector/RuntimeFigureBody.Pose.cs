using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    public sealed partial class RuntimeFigureBody
    {
        private GameObject _prop, _seat;
        private string _tool;

        private void Pose()
        {
            bool still = _goes < .05f && !_foe;
            bool eating = still && _actor?.ActionKind == "ConsumeFood";
            bool working = still && _actor?.ActionKind is "PerformWork" or "PlantSeed" or "HarvestCrop";
            _sit = Mathf.MoveTowards(_sit, eating ? 1f : 0f, Time.deltaTime * 3f);
            _work = Mathf.MoveTowards(_work, working ? 1f : 0f, Time.deltaTime * 4f);
            bool carrying = Time.frameCount - _lastGrasp <= 1 && _lanternHand >= 0;
            float stroke = .5f + .5f * Mathf.Sin(Time.time * 4.2f + _odd);
            var swings = _made.Body.Swings;
            int hand = swings[1] ? 1 : swings[0] ? 0 : -1;
            var trunk = _bones[0];
            if (_sit > 0f)
            {
                // The sole stays on the floor as the thigh turns from vertical to horizontal.
                float radians = _sit * Mathf.PI * .5f;
                float length = (_made.Joints[2] - _made.Joints[3]).magnitude;
                trunk.localPosition += Vector3.down * (length * (1f - Mathf.Cos(radians)));
                trunk.localRotation *= Quaternion.Euler(6f * _sit, 0f, 0f);
            }
            for (int side = 0; side < 2; side++)
            {
                int hip = Sculpture.FirstLeg + 2 * side;
                if (_sit > 0f)
                {
                    _bones[hip].localRotation *= Quaternion.Euler(-96f * _sit, 0f, 0f);
                    _bones[hip + 1].localRotation *= Quaternion.Euler(90f * _sit, 0f, 0f);
                }
                if (!_made.Body.Swings[side]) continue;
                int shoulder = Sculpture.FirstArm + 2 * side;
                float arm = (side == 0 ? 1f : -1f) * 24f * Mathf.Cos(_stride * 2f * Mathf.PI) * _goes, elbow = -20f * _goes;
                if (carrying && side == _lanternHand) (arm, elbow) = (-23f, -32f);
                else if (side == hand)
                {
                    arm -= _work * (24f + 34f * stroke) + 30f * _sit;
                    elbow -= _work * (24f + 48f * stroke) + _sit * (48f + 45f * stroke);
                }
                else (arm, elbow) = (arm - 12f * _sit, elbow - 18f * _sit);
                _bones[shoulder].localRotation = Quaternion.Euler(arm, 0f, (side == 0 ? -4f : 4f) * _goes);
                _bones[shoulder + 1].localRotation = Quaternion.Euler(elbow, 0f, 0f);
            }
            // Whoever has no hand free bends over the work.
            if (_work > 0f) _bones[Sculpture.Chest].localRotation *= Quaternion.Euler((hand < 0 ? 12f + 8f * stroke : 6f * stroke) * _work, 0f, 0f);
            SetProps(carrying || hand < 0 ? null : eating ? "held_cup" : working ? "held_hammer" : null, hand);
        }

        // A pose is a view of the action. It grants no item or collision to the simulation.
        private GameObject Prop(string name, Transform parent)
        {
            var obj = RuntimeGoods.Build(parent, name);
            obj.GetComponent<Collider>().enabled = false;
            return obj;
        }

        private void SetProps(string tool, int hand = -1)
        {
            if (_tool != tool)
            {
                _tool = tool;
                if (_prop != null) { _prop.SetActive(false); Destroy(_prop); }
                if (tool != null)
                {
                    int elbow = Sculpture.FirstArm + 2 * hand + 1;
                    _prop = Prop(tool, _bones[elbow]);
                    _prop.transform.localScale = Vector3.one / _tall;
                    _prop.transform.localPosition = _made.Hands[hand] - _made.Joints[elbow];
                    _prop.transform.localRotation = Quaternion.Euler(86f, 0, 0);
                }
            }
            if (_seat == null && tool == "held_cup")
            {
                _seat = Prop("meal_stool", _stand);
                _seat.transform.localScale = new Vector3(1f / _tall, .26f / .45f, 1f / _tall);
            }
            if (_seat != null) _seat.SetActive(tool == "held_cup");
        }
    }
}
