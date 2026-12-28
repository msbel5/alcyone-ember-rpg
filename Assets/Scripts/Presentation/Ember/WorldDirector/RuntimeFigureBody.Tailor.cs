using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    public sealed partial class RuntimeFigureBody
    {
        // One tailored mesh per appearance and distance, independent of the optional image model.
        private static readonly Dictionary<(string, bool), Made> Tailored = new();

        private static Made Tailor(string name, bool fine)
        {
            if (Tailored.TryGetValue((name, fine), out var ready)) return ready;
            var (person, clothes) = FigureLooks.Of(name);
            float eye = FigureLooks.EyeHeightFraction(name);
            bool helm = clothes.Contains("helm") || name.Contains("guard"), hood = clothes.Contains("hood");
            bool plate = helm || clothes.Contains("plate");
            var coat = clothes.Contains("blue") || name.Contains("watchman") ? 0x355B84 : clothes.Contains("teal") ? 0x286366 :
                clothes.Contains("green") ? 0x405F45 : clothes.Contains("red") ? 0x923930 : clothes.Contains("grey") ? 0x687177 :
                clothes.Contains("black") ? 0x353238 : clothes.Contains("linen") ? 0xBA9565 : 0x7B503B;
            int hair = person.Contains("grey") || person.Contains("white") || person.Contains("old") ? 0xA79B8A :
                person.Contains("auburn") || person.Contains("ginger") ? 0x90432B : 0x392625;
            int skin = person.Contains("green-skinned") ? 0x809060 : person.Contains("pale") ? 0xE8BA94 : 0xBC805D;
            var colours = new[] { coat, skin, hair, 0x432C26, 0x252432, 0xD09A50, 0x827F78, 0xEDD7AE, 0x832E29, 0x211B1A };
            var cloth = new Texture2D(colours.Length, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int i = 0; i < colours.Length; i++)
                cloth.SetPixel(i, 0, new Color32((byte)(colours[i] >> 16), (byte)(colours[i] >> 8), (byte)colours[i], 255));
            cloth.Apply(false, true);

            const int count = Sculpture.FirstArm + 4;
            var joints = new Vector3[count];
            var soles = new Vector3[2];
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            var weights = new List<BoneWeight>();
            int sides = fine ? 10 : 6;
            // A strip of closed, tapered ellipses. The ends share a bone with the attached limb.
            void Piece(int bone, int shade, float x, float z, params (float y, float width, float depth)[] rings)
            {
                int first = points.Count;
                for (int r = 0; r < rings.Length; r++)
                {
                    var (y, width, depth) = rings[r];
                    int row = points.Count;
                    for (int s = 0; s < sides; s++)
                    {
                        float phi = 2 * Mathf.PI * s / sides;
                        points.Add(new Vector3(x + width * Mathf.Sin(phi), y, z + depth * Mathf.Cos(phi)));
                        weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                        uv.Add(new Vector2((shade + .5f) / colours.Length, .5f));
                        if (r == 0) continue;
                        int a = row + s, b = row + (s + 1) % sides;
                        indices.Add(a - sides); indices.Add(b - sides); indices.Add(a);
                        indices.Add(a); indices.Add(b - sides); indices.Add(b);
                    }
                }
                int last = points.Count - sides;
                for (int i = 1; i < sides - 1; i++)
                {
                    indices.Add(first); indices.Add(first + i + 1); indices.Add(first + i);
                    indices.Add(last); indices.Add(last + i); indices.Add(last + i + 1);
                }
            }
            joints[0] = new Vector3(0, .51f, 0);
            joints[1] = new Vector3(0, eye - .07f, 0);
            Piece(0, 0, 0, 0, (.415f,.11f,.075f),(.57f,.082f,.063f),(.744f,.114f,.083f),(.795f,.126f,.064f),(.822f,.045f,.044f));
            Piece(0, 3, 0, 0, (.524f,.103f,.074f),(.56f,.097f,.074f));
            Piece(0, clothes.Contains("scarf") ? 8 : 0, 0, 0, (.804f,.086f,.065f),(.858f,.045f,.042f));
            Piece(1, 1, 0, .007f, (eye-.065f,.029f,.034f),(eye-.036f,.047f,.051f),(eye+.023f,.05f,.055f),(eye+.05f,.035f,.041f));
            if (hood || helm || !person.Contains("bald"))
                Piece(1, helm ? 6 : hood ? 0 : 2, 0, -.003f, (eye+.012f,.056f,.065f),(eye+.034f,.057f,.065f),(1f,.021f,.028f));
            if (hood || person.Contains("long"))
                Piece(1, hood ? 0 : 2, 0, -.032f, (eye-.089f,.063f,.032f),(eye+.023f,.053f,.035f));
            if (fine)
            {
                Piece(0, 5, 0, .074f, (.527f,.016f,.005f),(.558f,.016f,.005f));
                Piece(1, 1, 0, .060f, (eye-.019f,.010f,.011f),(eye+.004f,.005f,.002f));
                Piece(1, 3, 0, .056f, (eye-.035f,.014f,.003f),(eye-.031f,.014f,.004f));
                if (person.Contains("beard") && !person.Contains("clean-shaven"))
                    Piece(1, 2, 0, .036f, (eye-.09f,.018f,.017f),(eye-.039f,.041f,.02f));
                if (clothes.Contains("apron"))
                    Piece(0, 3, 0, .065f, (.38f,.074f,.018f),(.548f,.072f,.014f),(.732f,.054f,.023f));
            }
            for (int side = 0; side < 2; side++)
            {
                int hip = Sculpture.FirstLeg + 2 * side, shoulder = Sculpture.FirstArm + 2 * side;
                joints[shoulder] = Of(FigureSculptor.ArmJoint(side, 0));
                joints[shoulder+1] = Of(FigureSculptor.ArmJoint(side, 1));
                var hand = Of(FigureSculptor.ArmJoint(side, 2));
                float sign = Mathf.Sign(hand.x), x = .049f * sign;
                joints[hip] = new Vector3(x,.495f,0);
                joints[hip+1] = new Vector3(x,.265f,.009f);
                soles[side] = new Vector3(x,0,0);
                Piece(hip, 4, x, 0, (.245f,.033f,.042f),(.436f,.051f,.061f),(.513f,.047f,.052f));
                Piece(hip+1, 3, x, 0, (.022f,.03f,.037f),(.185f,.041f,.043f),(.282f,.035f,.044f));
                Piece(hip+1, 3, x,.023f, (0f,.036f,.064f),(.03f,.037f,.068f),(.056f,.03f,.042f));
                Piece(shoulder, 0, sign*.125f, 0, (.61f,.029f,.031f),(.754f,.042f,.047f),(.81f,.031f,.033f));
                if (plate) Piece(shoulder, 6, sign*.122f,0, (.745f,.054f,.059f),(.79f,.052f,.061f),(.818f,.024f,.034f));
                Piece(shoulder+1, 3, sign*.14f,0, (.479f,.022f,.022f),(.588f,.031f,.034f),(.645f,.027f,.031f));
                Piece(shoulder+1, 1, hand.x,hand.z, (hand.y-.03f,.016f,.019f),(hand.y,.023f,.029f),(hand.y+.032f,.018f,.021f));
                if (!fine) continue;
                Piece(1, 9, sign*.021f,.058f, (eye-.005f,.009f,.005f),(eye+.004f,.009f,.005f));
                Piece(1, 2, sign*.021f,.058f, (eye+.007f,.013f,.005f),(eye+.012f,.014f,.003f));
                Piece(1, 1, sign*.048f,.002f, (eye-.024f,.008f,.01f),(eye+.006f,.01f,.01f));
            }
            var mesh = new Mesh { name = name + " tailored", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points);
            mesh.SetTriangles(indices, 0);
            mesh.SetUVs(0, uv);
            mesh.bindposes = joints.Select(j => Matrix4x4.Translate(-j)).ToArray();
            mesh.boneWeights = weights.ToArray();
            mesh.RecalculateNormals();
            var made = new Made { Joints = joints, Soles = soles, Ankles = soles.Select(s => s + Vector3.up * Ankle).ToArray(),
                Shape = mesh, Cloth = ClothOf(cloth), Back = .077f, FaceCount = indices.Count / 3 };
            Tailored.Add((name, fine), made);
            return made;
        }
    }
}
