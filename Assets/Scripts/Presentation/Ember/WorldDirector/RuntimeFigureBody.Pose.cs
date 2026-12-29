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
                int shoulder = Sculpture.FirstArm + 2 * side;
                float arm = (side == 0 ? 1f : -1f) * 26f * Mathf.Cos(_stride * 2f * Mathf.PI) * _goes;
                float elbow = -26f * _goes;
                if (carrying && side == _lanternHand) (arm, elbow) = (-23f, -32f);
                else if (side == 1)
                {
                    arm -= _work * (30f + 46f * stroke) + 35f * _sit;
                    elbow -= _work * (8f + 52f * stroke) + _sit * (44f + 55f * stroke);
                }
                else arm -= 50f * _sit;
                _bones[shoulder].localRotation = Quaternion.Euler(arm, 0, (side == 0 ? -4 : 4) * _goes);
                _bones[shoulder + 1].localRotation = Quaternion.Euler(elbow, 0, 0);
            }
            SetProps(carrying ? null : eating ? "held_cup" : working ? "held_hammer" : null);
        }

        // A pose is a view of the action. It grants no item or collision to the simulation.
        private GameObject Prop(string name, Transform parent)
        {
            var obj = RuntimeGoods.Build(parent, name);
            obj.GetComponent<Collider>().enabled = false;
            return obj;
        }

        private void SetProps(string tool)
        {
            if (_tool != tool)
            {
                _tool = tool;
                if (_prop != null) { _prop.SetActive(false); Destroy(_prop); }
                if (tool != null)
                {
                    _prop = Prop(tool, _bones[9]);
                    _prop.transform.localScale = Vector3.one / _tall;
                    _prop.transform.localPosition = Of(FigureSculptor.ArmJoint(1,2)) - _made.Joints[9];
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
