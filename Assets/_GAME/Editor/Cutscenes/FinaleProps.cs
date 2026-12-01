using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Vesper.Detail;

namespace Vesper.EditorCutscenes
{
    internal static class FinaleProps
    {
        private struct Frame
        {
            public Vector3 origin;
            public Quaternion rotation;

            public Frame(Vector3 origin, Vector3 euler)
            {
                this.origin = origin;
                rotation = Quaternion.Euler(euler);
            }

            public Vector3 P(Vector3 local) => origin + rotation * local;
            public Vector3 P(float x, float y, float z) => P(new Vector3(x, y, z));
            public Vector3 V(Vector3 local) => rotation * local;
            public Quaternion R(Vector3 euler) => rotation * Quaternion.Euler(euler);
            public Frame Child(Vector3 local, Vector3 euler) => new Frame { origin = P(local), rotation = R(euler) };
        }

        public static bool Try(string name, Func<GameObject> build)
        {
            try
            {
                var go = build();
                if (go != null)
                {
                    var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                    var materials = string.Join(", ", Array.ConvertAll(go.GetComponent<MeshRenderer>().sharedMaterials, m => m != null ? m.name : "null"));
                    Debug.Log($"[Cutscene] {name}: модель {mesh.vertexCount} вершин, {mesh.triangles.Length / 3} треугольников, размер {mesh.bounds.size:F2}, материалы {materials}.");
                    return true;
                }

                Debug.LogWarning($"[Cutscene] {name}: модель пустая, стоит примитив.");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Cutscene] {name}: модель не собралась ({e.Message}), стоит примитив.");
            }

            return false;
        }

        public static GameObject Mound(Transform parent)
        {
            var m = new DetailMesh(Vector3.zero);
            var random = new System.Random(4711);
            m.Tint = new Color(0.95f, 0.925f, 0.9f);
            m.Disc(DetailMat.Dirt, new Vector3(0f, 0.012f, 0f), 0.78f, 1.32f, 3f, 4712, 18);
            m.Tint = new Color(0.875f, 0.85f, 0.825f);
            m.Blob(DetailMat.Dirt, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.52f, 0.3f, 1.08f), 4713, 0.1f, 7, 16);
            m.Tint = new Color(0.775f, 0.75f, 0.725f);
            m.Blob(DetailMat.Dirt, new Vector3(0.04f, 0.13f, -0.08f), Quaternion.Euler(0f, 4f, 0f), new Vector3(0.36f, 0.2f, 0.82f), 4714, 0.2f, 5, 12);
            Clods(m, random, new Vector3(0f, 0.04f, 0f), new Vector3(0.52f, 0.3f, 1.08f), 30, 0.035f, 0.1f);
            Pebbles(m, random, Vector3.zero, new Vector2(0.75f, 1.25f), 9);
            Twig(m, random, new Vector3(-0.42f, 0.03f, 0.6f), 0.35f, 30f);
            Twig(m, random, new Vector3(0.38f, 0.04f, -0.75f), 0.28f, -60f);
            Twig(m, random, new Vector3(0.12f, 0.33f, 0.15f), 0.22f, 100f);
            return Emit(parent, "Mound", m, true);
        }

        public static GameObject Cross(Transform parent, Vector3 foot)
        {
            var m = new DetailMesh(Vector3.zero);
            var random = new System.Random(5150);
            var f = new Frame(foot, new Vector3(-3f, 4f, 2.5f));

            m.Tint = new Color(0.85f, 0.85f, 0.85f);
            m.Blob(DetailMat.Dirt, foot + new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(0.16f, 0.09f, 0.15f), 5151, 0.3f, 4, 9);
            Clods(m, random, foot + new Vector3(0f, 0.01f, 0f), new Vector3(0.16f, 0.09f, 0.15f), 6, 0.025f, 0.05f);

            m.Tint = new Color(0.8f, 0.775f, 0.75f);
            m.Box(DetailMat.Wood, f.P(0f, 0.5f, 0f), f.R(Vector3.zero), new Vector3(0.085f, 1.4f, 0.06f));
            m.Box(DetailMat.Wood, f.P(0.026f, 1.205f, 0f), f.R(new Vector3(0f, 0f, 38f)), new Vector3(0.05f, 0.03f, 0.058f));
            m.Box(DetailMat.Wood, f.P(-0.026f, 1.205f, 0f), f.R(new Vector3(0f, 0f, -38f)), new Vector3(0.05f, 0.03f, 0.058f));
            m.Tint = new Color(0.625f, 0.6f, 0.575f);
            m.Box(DetailMat.Wood, f.P(0.015f, 0.92f, -0.055f), f.R(new Vector3(0f, 0f, -4f)), new Vector3(0.62f, 0.075f, 0.045f));
            m.Tint = new Color(0.55f, 0.525f, 0.5f);
            m.Box(DetailMat.Wood, f.P(-0.005f, 0.71f, -0.0375f), f.R(new Vector3(0f, 0f, 2.5f)), new Vector3(0.21f, 0.11f, 0.015f));

            m.Tint = new Color(0.35f, 0.325f, 0.3f);
            foreach (var x in new[] { -0.3f, 0.32f })
                m.Box(DetailMat.Wood, f.P(x, 0.92f + x * 0.07f, -0.055f), f.R(new Vector3(0f, 0f, -4f)), new Vector3(0.012f, 0.078f, 0.047f));
            m.Box(DetailMat.Ash, f.P(0.012f, 0.32f, -0.0302f), f.R(new Vector3(0f, 0f, 3f)), new Vector3(0.004f, 0.32f, 0.002f));
            m.Box(DetailMat.Ash, f.P(-0.02f, 1.05f, -0.0302f), f.R(new Vector3(0f, 0f, -2f)), new Vector3(0.003f, 0.14f, 0.002f));
            m.Box(DetailMat.Ash, f.P(0.18f, 0.925f, -0.0776f), f.R(new Vector3(0f, 0f, -5f)), new Vector3(0.16f, 0.003f, 0.002f));

            m.Tint = Color.white;
            var strokes = new[]
            {
                new Vector4(-0.07f, 0.735f, 0.045f, 0f), new Vector4(-0.07f, 0.735f, 0.03f, 90f), new Vector4(-0.025f, 0.738f, 0.03f, 75f),
                new Vector4(0.0f, 0.736f, 0.028f, 105f), new Vector4(0.035f, 0.735f, 0.032f, 80f), new Vector4(0.065f, 0.737f, 0.03f, 100f),
                new Vector4(-0.05f, 0.69f, 0.07f, 2f), new Vector4(0.04f, 0.688f, 0.05f, -3f), new Vector4(0f, 0.672f, 0.12f, 1f)
            };
            foreach (var s in strokes)
                m.Box(DetailMat.Chalk, f.P(s.x, s.y, -0.0457f), f.R(new Vector3(0f, 0f, s.w + 2.5f)), new Vector3(s.z, 0.0045f, 0.0015f));

            Nail(m, f, new Vector3(-0.012f, 0.935f, -0.0775f), Vector3.zero, false);
            Nail(m, f, new Vector3(0.018f, 0.905f, -0.0775f), Vector3.zero, false);
            Nail(m, f, new Vector3(0.24f, 0.905f, -0.0775f), new Vector3(0f, 0f, 30f), true);
            Nail(m, f, new Vector3(-0.088f, 0.745f, -0.045f), Vector3.zero, false);
            Nail(m, f, new Vector3(0.083f, 0.678f, -0.045f), new Vector3(0f, 0f, -50f), true);

            var joint = f.P(0f, 0.92f, -0.024f);
            for (var i = -1; i <= 1; i += 2)
            {
                var axis = f.V(new Vector3(1f, i, 0f).normalized);
                var across = f.V(new Vector3(-i, 1f, 0f).normalized);
                for (var k = -1; k <= 1; k += 2)
                    Loop(m, DetailMat.Fabric, joint + axis * (k * 0.009f), axis, across, 0.064f, 0.062f, 0.0065f, 5160 + i * 3 + k);
            }

            Loop(m, DetailMat.Fabric, f.P(0.065f, 0.92f, -0.024f), f.V(Vector3.right), f.V(Vector3.up), 0.045f, 0.06f, 0.006f, 5170);
            m.Tube(DetailMat.Fabric, new[]
            {
                f.P(0.04f, 0.885f, -0.085f), f.P(0.055f, 0.83f, -0.088f), f.P(0.05f, 0.77f, -0.08f), f.P(0.062f, 0.72f, -0.083f)
            }, 0.0055f, 5);
            m.Tube(DetailMat.Fabric, new[]
            {
                f.P(-0.045f, 0.89f, -0.085f), f.P(-0.06f, 0.85f, -0.09f), f.P(-0.052f, 0.81f, -0.086f)
            }, 0.0055f, 5);
            for (var i = 0; i < 3; i++)
            {
                var root = f.P(0.062f, 0.72f, -0.083f);
                m.Cylinder(DetailMat.Fabric, root, root + f.V(new Vector3(-0.012f + i * 0.012f, -0.03f, 0.004f * i)), 0.0025f, 0.001f, 4, false);
            }

            var tagTop = f.P(-0.28f, 0.88f, -0.08f);
            m.Tube(DetailMat.Metal, new[] { tagTop, tagTop + f.V(new Vector3(0.006f, -0.04f, -0.004f)), tagTop + f.V(new Vector3(0f, -0.085f, 0f)) }, 0.0016f, 4);
            m.Box(DetailMat.Metal, tagTop + f.V(new Vector3(0f, -0.11f, 0f)), f.R(new Vector3(0f, 18f, 6f)), new Vector3(0.028f, 0.048f, 0.0025f));
            m.Box(DetailMat.Rust, tagTop + f.V(new Vector3(0.004f, -0.12f, -0.0015f)), f.R(new Vector3(0f, 18f, 6f)), new Vector3(0.016f, 0.02f, 0.0008f));

            Helmet(m, new Frame { origin = f.P(0.01f, 1.215f, 0.005f), rotation = f.R(new Vector3(-9f, 25f, 6f)) }, random);
            return Emit(parent, "Cross", m, true);
        }

        public static GameObject Radio(Transform parent, Vector3 foot, Vector3 euler)
        {
            var m = new DetailMesh(Vector3.zero);
            var random = new System.Random(6060);
            var f = new Frame(foot, euler);
            const float w = 0.24f;
            const float h = 0.3f;
            const float d = 0.12f;
            const float front = -d * 0.5f;

            m.Tint = new Color(0.8f, 0.775f, 0.75f);
            m.Blob(DetailMat.Dirt, f.P(0f, 0.005f, 0f), f.R(Vector3.zero), new Vector3(0.18f, 0.05f, 0.11f), 6061, 0.3f, 4, 10);

            m.Tint = new Color(0.75f, 0.75f, 0.725f);
            m.Box(DetailMat.Equipment, f.P(0f, h * 0.5f, 0f), f.R(Vector3.zero), new Vector3(w, h, d));
            m.Box(DetailMat.Equipment, f.P(0f, h + 0.008f, 0f), f.R(Vector3.zero), new Vector3(w - 0.02f, 0.016f, d - 0.015f));
            m.Tint = new Color(0.525f, 0.525f, 0.5f);
            m.Box(DetailMat.DarkPaint, f.P(0f, 0.175f, front - 0.003f), f.R(Vector3.zero), new Vector3(w - 0.03f, 0.21f, 0.006f));

            m.Tint = new Color(0.9f, 0.9f, 0.9f);
            foreach (var y in new[] { 0.008f, h - 0.006f })
            foreach (var z in new[] { front, -front })
                m.Box(DetailMat.Rust, f.P(0f, y, z), f.R(Vector3.zero), new Vector3(w + 0.004f, 0.014f, 0.01f));
            foreach (var x in new[] { -w * 0.5f, w * 0.5f })
            foreach (var z in new[] { front, -front })
                m.Box(DetailMat.Rust, f.P(x, h * 0.5f, z), f.R(Vector3.zero), new Vector3(0.012f, h + 0.004f, 0.012f));
            for (var i = 0; i < 7; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var y = DetailKit.Range(random, 0.03f, h - 0.03f);
                var z = DetailKit.Range(random, front + 0.015f, -front - 0.015f);
                m.Box(DetailMat.Rust, f.P(side * (w * 0.5f + 0.0008f), y, z), f.R(new Vector3(DetailKit.Range(random, -40f, 40f), 0f, 0f)),
                    new Vector3(0.002f, DetailKit.Range(random, 0.004f, 0.012f), DetailKit.Range(random, 0.02f, 0.06f)));
            }

            foreach (var x in new[] { -w * 0.5f + 0.022f, w * 0.5f - 0.022f })
            foreach (var y in new[] { 0.085f, 0.265f })
                m.Cylinder(DetailMat.Metal, f.P(x, y, front - 0.006f), f.P(x, y, front - 0.011f), 0.0055f, 0.0045f, 6);

            m.Tint = Color.white;
            foreach (var x in new[] { -0.058f, 0.058f })
            {
                m.Cylinder(DetailMat.Metal, f.P(x, 0.235f, front - 0.006f), f.P(x, 0.235f, front - 0.012f), 0.024f, 0.022f, 12);
                m.Cylinder(DetailMat.Cable, f.P(x, 0.235f, front - 0.012f), f.P(x, 0.235f, front - 0.036f), 0.017f, 0.015f, 10);
                m.Cylinder(DetailMat.Cable, f.P(x, 0.235f, front - 0.036f), f.P(x, 0.235f, front - 0.041f), 0.012f, 0.01f, 10);
                m.Box(DetailMat.Chalk, f.P(x, 0.235f + 0.009f, front - 0.0415f), f.R(new Vector3(0f, 0f, x * 300f)), new Vector3(0.002f, 0.009f, 0.001f));
                for (var t = 0; t < 7; t++)
                {
                    var a = (t - 3) * 22f * Mathf.Deg2Rad;
                    m.Box(DetailMat.Chalk, f.P(x + Mathf.Sin(a) * 0.031f, 0.235f + Mathf.Cos(a) * 0.031f, front - 0.0062f), f.R(new Vector3(0f, 0f, -a * Mathf.Rad2Deg)),
                        new Vector3(0.0018f, 0.006f, 0.0008f));
                }
            }

            m.Box(DetailMat.Metal, f.P(-0.01f, 0.152f, front - 0.0065f), f.R(Vector3.zero), new Vector3(0.11f, 0.04f, 0.003f));
            m.Box(DetailMat.DialGlow, f.P(-0.01f, 0.152f, front - 0.0085f), f.R(Vector3.zero), new Vector3(0.094f, 0.026f, 0.002f));
            for (var t = 0; t < 9; t++)
                m.Box(DetailMat.Cable, f.P(-0.05f + t * 0.01f, 0.157f, front - 0.0098f), f.R(Vector3.zero), new Vector3(0.0012f, t % 2 == 0 ? 0.01f : 0.006f, 0.0006f));
            m.Box(DetailMat.RedPaint, f.P(0.004f, 0.152f, front - 0.0099f), f.R(Vector3.zero), new Vector3(0.0018f, 0.024f, 0.0006f));

            m.Cylinder(DetailMat.Metal, f.P(0.083f, 0.152f, front - 0.006f), f.P(0.083f, 0.152f, front - 0.011f), 0.011f, 0.011f, 10);
            m.Cylinder(DetailMat.LampGlow, f.P(0.083f, 0.152f, front - 0.011f), f.P(0.083f, 0.152f, front - 0.017f), 0.0075f, 0.006f, 10);

            var toggles = new[] { -0.07f, -0.025f, 0.02f };
            for (var i = 0; i < toggles.Length; i++)
            {
                var x = toggles[i];
                var up = i == 1 ? -1f : 1f;
                m.Box(DetailMat.Metal, f.P(x, 0.095f, front - 0.0065f), f.R(Vector3.zero), new Vector3(0.024f, 0.032f, 0.003f));
                m.Cylinder(DetailMat.Metal, f.P(x, 0.095f, front - 0.008f), f.P(x, 0.095f, front - 0.016f), 0.008f, 0.007f, 8);
                var tip = f.P(x, 0.095f + up * 0.014f, front - 0.036f);
                m.Cylinder(DetailMat.Metal, f.P(x, 0.095f, front - 0.016f), tip, 0.0032f, 0.0024f, 6, false);
                m.Cylinder(DetailMat.Metal, tip, tip + f.V(new Vector3(0f, up * 0.002f, -0.006f)), 0.0042f, 0.0035f, 6);
                m.Box(DetailMat.Chalk, f.P(x, 0.071f, front - 0.0068f), f.R(Vector3.zero), new Vector3(0.014f, 0.0028f, 0.0008f));
            }

            m.Cylinder(DetailMat.Metal, f.P(0.075f, 0.09f, front - 0.006f), f.P(0.075f, 0.09f, front - 0.02f), 0.012f, 0.012f, 10);
            m.Cylinder(DetailMat.Rust, f.P(0.075f, 0.09f, front - 0.02f), f.P(0.075f, 0.09f, front - 0.023f), 0.0135f, 0.0135f, 10);

            var antennaBase = f.P(-0.08f, h + 0.016f, 0.02f);
            m.Cylinder(DetailMat.Metal, antennaBase, f.P(-0.08f, h + 0.05f, 0.02f), 0.016f, 0.013f, 10);
            m.Cylinder(DetailMat.Cable, f.P(-0.08f, h + 0.05f, 0.02f), f.P(-0.08f, h + 0.09f, 0.022f), 0.009f, 0.008f, 8);
            var antenna = new List<Vector3> { f.P(-0.08f, h + 0.09f, 0.022f) };
            var direction = f.V(new Vector3(-0.06f, 1f, 0.14f).normalized);
            var bend = f.V(new Vector3(0.02f, 0f, 0.03f));
            for (var i = 1; i <= 6; i++)
            {
                direction = (direction + bend * (i * 0.15f)).normalized;
                antenna.Add(antenna[i - 1] + direction * 0.18f);
            }

            for (var i = 0; i < antenna.Count - 1; i++)
            {
                var r = Mathf.Lerp(0.0055f, 0.0022f, i / (antenna.Count - 2f));
                m.Cylinder(DetailMat.Metal, antenna[i], antenna[i + 1], r, r * 0.92f, 6, false);
                m.Cylinder(DetailMat.Metal, antenna[i], antenna[i] + (antenna[i + 1] - antenna[i]).normalized * 0.012f, r * 1.35f, r * 1.35f, 6);
            }

            m.Cylinder(DetailMat.Metal, antenna[antenna.Count - 1], antenna[antenna.Count - 1] + direction * 0.012f, 0.0055f, 0.004f, 8);
            m.Tube(DetailMat.Fabric, new[]
            {
                antenna[3] + f.V(new Vector3(0.004f, 0f, 0f)), antenna[3] + f.V(new Vector3(0.03f, -0.04f, -0.01f)), antenna[3] + f.V(new Vector3(0.024f, -0.12f, -0.004f))
            }, 0.004f, 4);

            foreach (var x in new[] { -0.025f, 0.035f })
            {
                m.Cylinder(DetailMat.Metal, f.P(x, h + 0.016f, -0.015f), f.P(x, h + 0.034f, -0.015f), 0.011f, 0.011f, 8);
                m.Cylinder(DetailMat.Cable, f.P(x, h + 0.034f, -0.015f), f.P(x, h + 0.038f, -0.015f), 0.0075f, 0.0075f, 8);
            }

            m.Tube(DetailMat.Metal, new[]
            {
                f.P(0.04f, h + 0.016f, 0.03f), f.P(0.045f, h + 0.05f, 0.03f), f.P(0.075f, h + 0.068f, 0.03f), f.P(0.105f, h + 0.05f, 0.03f), f.P(0.11f, h + 0.016f, 0.03f)
            }, 0.006f, 6);

            m.Tint = new Color(0.7f, 0.675f, 0.625f);
            foreach (var x in new[] { -w * 0.5f - 0.005f, w * 0.5f + 0.005f })
            {
                m.Box(DetailMat.Fabric, f.P(x, h * 0.5f, 0.02f), f.R(Vector3.zero), new Vector3(0.006f, h + 0.02f, 0.04f));
                m.Box(DetailMat.Metal, f.P(x, h * 0.72f, 0.02f), f.R(Vector3.zero), new Vector3(0.01f, 0.03f, 0.046f));
            }

            m.Tube(DetailMat.Fabric, new[]
            {
                f.P(-w * 0.5f - 0.005f, h + 0.01f, 0.02f), f.P(-0.06f, h + 0.03f, 0.08f), f.P(0.07f, h - 0.02f, 0.14f), f.P(0.16f, 0.02f, 0.16f),
                f.P(0.24f, 0.006f, 0.08f), f.P(0.2f, 0.004f, -0.02f)
            }, 0.006f, 4);

            var socket = f.P(w * 0.5f, 0.06f, -0.02f);
            m.Cylinder(DetailMat.Metal, socket, f.P(w * 0.5f + 0.018f, 0.06f, -0.02f), 0.011f, 0.009f, 8);
            var coil = new List<Vector3>();
            for (var i = 0; i <= 64; i++)
            {
                var t = i / 64f;
                var axisPoint = Vector3.Lerp(new Vector3(w * 0.5f + 0.02f, 0.06f, -0.02f), new Vector3(w * 0.5f + 0.14f, 0.01f, -0.1f), t);
                var a = t * Mathf.PI * 2f * 9f;
                coil.Add(f.P(axisPoint + new Vector3(0f, Mathf.Cos(a) * 0.011f, Mathf.Sin(a) * 0.011f)));
            }

            m.Tube(DetailMat.Cable, coil, 0.0026f, 4);
            var handset = new Frame { origin = f.P(w * 0.5f + 0.2f, 0.022f, -0.13f), rotation = f.R(new Vector3(0f, 55f, 84f)) };
            m.Box(DetailMat.Cable, handset.P(0f, 0f, 0f), handset.R(Vector3.zero), new Vector3(0.03f, 0.16f, 0.034f));
            m.Box(DetailMat.Cable, handset.P(0f, 0.075f, -0.012f), handset.R(Vector3.zero), new Vector3(0.05f, 0.05f, 0.04f));
            m.Box(DetailMat.Cable, handset.P(0f, -0.075f, -0.012f), handset.R(Vector3.zero), new Vector3(0.05f, 0.05f, 0.04f));
            m.Box(DetailMat.Metal, handset.P(0.017f, 0f, 0f), handset.R(Vector3.zero), new Vector3(0.004f, 0.02f, 0.014f));

            m.Tint = new Color(0.7f, 0.675f, 0.65f);
            m.Blob(DetailMat.Dirt, f.P(-0.06f, 0.025f, front - 0.004f), f.R(Vector3.zero), new Vector3(0.07f, 0.03f, 0.012f), 6070, 0.35f, 3, 7, false);
            m.Blob(DetailMat.Dirt, f.P(w * 0.5f + 0.002f, 0.035f, 0.03f), f.R(Vector3.zero), new Vector3(0.008f, 0.03f, 0.05f), 6071, 0.35f, 3, 7, false);
            m.Blob(DetailMat.Dirt, f.P(0.08f, h + 0.02f, -0.03f), f.R(Vector3.zero), new Vector3(0.035f, 0.006f, 0.025f), 6072, 0.4f, 3, 7, false);
            m.Blob(DetailMat.Blood, f.P(-0.085f, 0.2f, front - 0.0068f), f.R(Vector3.zero), new Vector3(0.016f, 0.024f, 0.0015f), 6073, 0.45f, 3, 7, false);
            return Emit(parent, "Radio", m, true);
        }

        public static GameObject Shovel(Transform parent, Vector3 foot, Vector3 euler)
        {
            var m = new DetailMesh(Vector3.zero);
            var random = new System.Random(7070);
            var f = new Frame(foot, euler);

            m.Tint = new Color(0.8f, 0.8f, 0.8f);
            var outline = new[]
            {
                new Vector2(0f, -0.05f), new Vector2(0.055f, -0.025f), new Vector2(0.092f, 0.03f), new Vector2(0.1f, 0.12f), new Vector2(0.098f, 0.225f),
                new Vector2(0.06f, 0.24f), new Vector2(0.02f, 0.255f), new Vector2(-0.02f, 0.255f), new Vector2(-0.06f, 0.24f), new Vector2(-0.098f, 0.225f),
                new Vector2(-0.1f, 0.12f), new Vector2(-0.092f, 0.03f), new Vector2(-0.055f, -0.025f)
            };
            Plate(m, DetailMat.Rust, f, outline, new Vector2(0f, 0.12f), p => 0.022f * (p.x / 0.1f) * (p.x / 0.1f), 0.004f);
            foreach (var x in new[] { -0.06f, 0.06f })
                m.Box(DetailMat.Rust, f.P(x, 0.238f, 0.004f + 0.02f * x * x / 0.01f), f.R(new Vector3(0f, 0f, x > 0 ? -12f : 12f)), new Vector3(0.075f, 0.006f, 0.028f));
            m.Cylinder(DetailMat.Rust, f.P(0f, 0.2f, 0.004f), f.P(0f, 0.37f, 0.006f), 0.027f, 0.021f, 10);
            m.Cylinder(DetailMat.Metal, f.P(-0.024f, 0.33f, 0.006f), f.P(0.024f, 0.33f, 0.006f), 0.0045f, 0.0045f, 6);
            m.Box(DetailMat.Metal, f.P(0f, 0.15f, -0.0005f), f.R(Vector3.zero), new Vector3(0.012f, 0.16f, 0.006f));

            m.Tint = new Color(0.75f, 0.725f, 0.7f);
            for (var i = 0; i < 6; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var x = DetailKit.Range(random, -0.07f, 0.07f);
                var y = DetailKit.Range(random, -0.02f, 0.09f);
                var z = 0.022f * x * x / 0.01f + side * 0.0035f;
                m.Blob(DetailMat.Dirt, f.P(x, y, z), f.R(Vector3.zero), new Vector3(DetailKit.Range(random, 0.02f, 0.04f), DetailKit.Range(random, 0.015f, 0.03f), 0.006f),
                    7071 + i, 0.4f, 3, 7, false);
            }

            m.Tint = new Color(0.775f, 0.75f, 0.7f);
            var handle = new[] { f.P(0f, 0.34f, 0.006f), f.P(0.003f, 0.6f, 0.008f), f.P(0.001f, 0.86f, 0.012f), f.P(-0.004f, 1.1f, 0.015f) };
            for (var i = 0; i < handle.Length - 1; i++)
                m.Cylinder(DetailMat.Wood, handle[i], handle[i + 1], 0.019f - i * 0.0006f, 0.019f - (i + 1) * 0.0006f, 9, i == handle.Length - 2);
            m.Cylinder(DetailMat.Wood, handle[3], handle[3] + f.V(new Vector3(0f, 0.012f, 0f)), 0.017f, 0.011f, 9);

            m.Tint = Color.white;
            var cracks = new[] { new Vector3(0.52f, 0.13f, 30f), new Vector3(0.74f, 0.09f, 200f), new Vector3(0.95f, 0.11f, 120f), new Vector3(0.62f, 0.05f, 300f) };
            foreach (var c in cracks)
            {
                var radial = Quaternion.Euler(0f, c.z, 0f) * Vector3.forward;
                var center = f.P(0f, c.x, 0.01f) + f.V(radial * 0.0185f);
                m.Box(DetailMat.Ash, center, f.R(new Vector3(0f, c.z, 0f)) * Quaternion.Euler(0f, 0f, 4f), new Vector3(0.0028f, c.y, 0.004f));
                m.Box(DetailMat.Ash, center + f.V(Vector3.up * (c.y * 0.42f) + Quaternion.Euler(0f, c.z + 90f, 0f) * Vector3.forward * 0.004f),
                    f.R(new Vector3(0f, c.z, 0f)) * Quaternion.Euler(0f, 0f, -25f), new Vector3(0.0022f, c.y * 0.3f, 0.004f));
            }

            for (var i = 0; i < 4; i++)
            {
                var y = 0.7f + i * 0.016f;
                m.Cylinder(DetailMat.Cable, f.P(0.0015f, y, 0.0085f), f.P(0.0015f, y + 0.014f, 0.0086f), 0.0202f, 0.0202f, 9, false);
            }

            var wire = new List<Vector3>();
            for (var i = 0; i <= 24; i++)
            {
                var t = i / 24f;
                var a = t * Mathf.PI * 2f * 4f;
                wire.Add(f.P(0.001f + Mathf.Cos(a) * 0.0205f, 0.43f + t * 0.04f, 0.007f + Mathf.Sin(a) * 0.0205f));
            }

            m.Tube(DetailMat.Rust, wire, 0.0016f, 4);
            m.Box(DetailMat.Blood, f.P(0.004f, 0.98f, -0.0105f), f.R(new Vector3(0f, 0f, 8f)), new Vector3(0.016f, 0.05f, 0.002f));
            return Emit(parent, "Shovel", m, true);
        }

        public static GameObject Flashlight(Transform parent, Vector3 foot, Vector3 euler)
        {
            var m = new DetailMesh(Vector3.zero);
            var f = new Frame(foot, euler);

            m.Tint = new Color(0.55f, 0.55f, 0.55f);
            m.Cylinder(DetailMat.Equipment, f.P(0f, 0f, 0f), f.P(0f, 0f, 0.012f), 0.016f, 0.018f, 12);
            m.Cylinder(DetailMat.Equipment, f.P(0f, 0f, 0.012f), f.P(0f, 0f, 0.13f), 0.018f, 0.018f, 12, false);
            m.Tint = new Color(0.35f, 0.35f, 0.35f);
            for (var i = 0; i < 6; i++)
            {
                var z = 0.03f + i * 0.014f;
                m.Cylinder(DetailMat.Cable, f.P(0f, 0f, z), f.P(0f, 0f, z + 0.007f), 0.0192f, 0.0192f, 12, false);
            }

            m.Tint = new Color(0.6f, 0.6f, 0.6f);
            m.Cylinder(DetailMat.Equipment, f.P(0f, 0f, 0.13f), f.P(0f, 0f, 0.165f), 0.018f, 0.029f, 14, false);
            m.Cylinder(DetailMat.Equipment, f.P(0f, 0f, 0.165f), f.P(0f, 0f, 0.198f), 0.029f, 0.03f, 14);
            m.Tint = new Color(0.8f, 0.8f, 0.8f);
            m.Cylinder(DetailMat.Metal, f.P(0f, 0f, 0.197f), f.P(0f, 0f, 0.203f), 0.031f, 0.031f, 14, false);
            m.Tint = Color.white;
            m.Cylinder(DetailMat.LampGlow, f.P(0f, 0f, 0.2f), f.P(0f, 0f, 0.2015f), 0.025f, 0.025f, 14);
            m.Tint = new Color(0.3f, 0.3f, 0.3f);
            m.Box(DetailMat.Cable, f.P(0f, 0.0195f, 0.1f), f.R(Vector3.zero), new Vector3(0.012f, 0.004f, 0.018f));
            m.Tint = new Color(0.45f, 0.42f, 0.4f);
            m.Tube(DetailMat.Fabric, new[] { f.P(0f, -0.012f, 0.002f), f.P(0f, -0.03f, -0.02f), f.P(0f, -0.06f, -0.025f), f.P(0f, -0.08f, -0.012f) }, 0.003f, 4);
            m.Tint = new Color(0.8f, 0.8f, 0.8f);
            m.Box(DetailMat.Rust, f.P(0.012f, -0.01f, 0.075f), f.R(new Vector3(0f, 0f, 30f)), new Vector3(0.006f, 0.02f, 0.03f));
            m.Box(DetailMat.Blood, f.P(-0.0165f, 0.006f, 0.05f), f.R(new Vector3(0f, 0f, 70f)), new Vector3(0.012f, 0.002f, 0.022f));
            return Emit(parent, "Flashlight", m, true);
        }

        public static GameObject Stake(Transform parent, Vector3 foot, Vector3 euler, bool chalkMark) => Stake(parent, foot, euler, chalkMark, true);

        public static GameObject Stake(Transform parent, Vector3 foot, Vector3 euler, bool chalkMark, bool dirt)
        {
            var m = new DetailMesh(Vector3.zero);
            var random = new System.Random(9190);
            var f = new Frame(foot, euler);

            if (dirt)
            {
                m.Tint = new Color(0.85f, 0.85f, 0.85f);
                m.Blob(DetailMat.Dirt, f.P(0f, 0.005f, 0f), f.R(Vector3.zero), new Vector3(0.08f, 0.035f, 0.075f), 9191, 0.35f, 4, 9);
                Clods(m, random, f.P(0f, 0.005f, 0f), new Vector3(0.08f, 0.03f, 0.075f), 5, 0.012f, 0.025f);
            }

            m.Tint = new Color(0.8f, 0.775f, 0.75f);
            m.Box(DetailMat.Wood, f.P(0f, 0.25f, 0f), f.R(new Vector3(0f, 0f, 0.8f)), new Vector3(0.052f, 0.56f, 0.042f));
            m.Tint = new Color(0.7f, 0.68f, 0.65f);
            m.Cylinder(DetailMat.Wood, f.P(0f, -0.03f, 0f), f.P(0f, -0.16f, 0f), 0.028f, 0.004f, 4, false);
            m.Tint = new Color(0.9f, 0.88f, 0.85f);
            m.Box(DetailMat.DeadWood, f.P(-0.006f, 0.535f, 0f), f.R(new Vector3(0f, 0f, 9f)), new Vector3(0.05f, 0.018f, 0.04f));
            m.Box(DetailMat.DeadWood, f.P(0.014f, 0.548f, 0.004f), f.R(new Vector3(6f, 0f, -14f)), new Vector3(0.022f, 0.016f, 0.03f));
            m.Tint = new Color(0.45f, 0.43f, 0.4f);
            m.Box(DetailMat.Wood, f.P(0.012f, 0.16f, -0.0215f), f.R(new Vector3(0f, 0f, 4f)), new Vector3(0.003f, 0.22f, 0.002f));
            m.Box(DetailMat.Wood, f.P(-0.017f, 0.4f, -0.0215f), f.R(new Vector3(0f, 0f, -3f)), new Vector3(0.0025f, 0.12f, 0.002f));
            m.Tint = new Color(0.75f, 0.72f, 0.7f);
            m.Blob(DetailMat.Dirt, f.P(0.008f, 0.04f, -0.022f), f.R(Vector3.zero), new Vector3(0.022f, 0.03f, 0.003f), 9192, 0.4f, 3, 7, false);

            if (chalkMark)
                ChalkStroke(m, f.Child(StakeChalkTop, Vector3.zero));
            return Emit(parent, "Stake", m, true);
        }

        public static Vector3 StakeChalkTop => new Vector3(0.002f, 0.44f, -0.0218f);

        public static GameObject ChalkMark(Transform parent, Vector3 top, Vector3 euler)
        {
            var m = new DetailMesh(Vector3.zero);
            ChalkStroke(m, new Frame(top, euler));
            return Emit(parent, "Chalk_Mark", m, false);
        }

        private static void ChalkStroke(DetailMesh m, Frame f)
        {
            const float h = 0.17f;
            m.Tint = Color.white;
            m.Box(DetailMat.Chalk, f.P(0f, -h * 0.5f, -0.0008f), f.R(new Vector3(0f, 0f, 1.5f)), new Vector3(0.007f, h, 0.0016f));
            m.Box(DetailMat.Chalk, f.P(0.0035f, -h * 0.45f, -0.0009f), f.R(new Vector3(0f, 0f, 2.5f)), new Vector3(0.0025f, h * 0.8f, 0.0016f));
            m.Tint = new Color(0.85f, 0.85f, 0.85f);
            m.Box(DetailMat.Chalk, f.P(-0.001f, -h * 0.97f, -0.0009f), f.R(new Vector3(0f, 0f, -12f)), new Vector3(0.006f, 0.012f, 0.0016f));
        }

        public static GameObject EarthPile(Transform parent, Vector3 center)
        {
            var m = new DetailMesh(Vector3.zero);
            var random = new System.Random(8080);
            m.Tint = new Color(0.925f, 0.9f, 0.875f);
            m.Disc(DetailMat.Dirt, center + new Vector3(0f, 0.01f, 0f), 0.62f, 0.55f, 20f, 8081, 14);
            m.Tint = new Color(0.8f, 0.775f, 0.75f);
            m.Blob(DetailMat.Dirt, center + new Vector3(0f, 0.02f, 0f), Quaternion.Euler(0f, 20f, 0f), new Vector3(0.42f, 0.27f, 0.36f), 8082, 0.22f, 6, 12);
            m.Blob(DetailMat.Dirt, center + new Vector3(0.12f, 0.16f, -0.05f), Quaternion.Euler(0f, 50f, 0f), new Vector3(0.2f, 0.12f, 0.17f), 8083, 0.3f, 4, 9);
            Clods(m, random, center + new Vector3(0f, 0.02f, 0f), new Vector3(0.42f, 0.27f, 0.36f), 18, 0.03f, 0.09f);
            Pebbles(m, random, center, new Vector2(0.55f, 0.5f), 6);
            return Emit(parent, "Earth_Pile", m, true);
        }

        private static void Clods(DetailMesh m, System.Random random, Vector3 center, Vector3 radii, int count, float min, float max)
        {
            var tint = m.Tint;
            for (var i = 0; i < count; i++)
            {
                var theta = DetailKit.Range(random, 0f, Mathf.PI * 2f);
                var ground = DetailKit.Chance(random, 0.35f);
                var phi = ground ? 0f : DetailKit.Range(random, 0.1f, 1.25f);
                var spread = ground ? DetailKit.Range(random, 1.02f, 1.35f) : 0.97f;
                var p = center + new Vector3(Mathf.Cos(theta) * Mathf.Cos(phi) * radii.x * spread, Mathf.Sin(phi) * radii.y, Mathf.Sin(theta) * Mathf.Cos(phi) * radii.z * spread);
                if (ground)
                    p.y = 0.01f;
                var size = DetailKit.Range(random, min, max);
                var k = DetailKit.Range(random, 0.75f, 1.05f);
                m.Tint = new Color(0.8f, 0.775f, 0.75f);
                m.Blob(DetailMat.Dirt, p, Quaternion.Euler(DetailKit.Range(random, -25f, 25f), DetailKit.Range(random, 0f, 360f), DetailKit.Range(random, -25f, 25f)),
                    new Vector3(size, size * DetailKit.Range(random, 0.55f, 0.85f), size * DetailKit.Range(random, 0.7f, 1.1f)), random.Next(), 0.35f, 3, 6);
            }

            m.Tint = tint;
        }

        private static void Pebbles(DetailMesh m, System.Random random, Vector3 center, Vector2 radii, int count)
        {
            var tint = m.Tint;
            m.Tint = new Color(0.65f, 0.65f, 0.65f);
            for (var i = 0; i < count; i++)
            {
                var a = DetailKit.Range(random, 0f, Mathf.PI * 2f);
                var r = DetailKit.Range(random, 0.85f, 1.15f);
                var size = DetailKit.Range(random, 0.018f, 0.045f);
                m.Blob(DetailMat.Rock, center + new Vector3(Mathf.Cos(a) * radii.x * r, 0.008f, Mathf.Sin(a) * radii.y * r),
                    Quaternion.Euler(0f, DetailKit.Range(random, 0f, 360f), 0f), new Vector3(size, size * 0.6f, size * 0.8f), random.Next(), 0.3f, 3, 6);
            }

            m.Tint = tint;
        }

        private static void Twig(DetailMesh m, System.Random random, Vector3 start, float length, float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var points = new List<Vector3> { start };
            for (var i = 1; i <= 3; i++)
                points.Add(start + rotation * new Vector3(DetailKit.Range(random, -0.02f, 0.02f), DetailKit.Range(random, 0f, 0.012f), length * i / 3f));
            m.Tube(DetailMat.DeadWood, points, 0.006f, 4);
            var mid = points[2];
            m.Cylinder(DetailMat.DeadWood, mid, mid + rotation * new Vector3(0.05f, 0.01f, 0.04f), 0.004f, 0.0015f, 4, false);
        }

        private static void Nail(DetailMesh m, Frame f, Vector3 local, Vector3 bentEuler, bool bent)
        {
            var head = f.P(local);
            var outward = f.V(Vector3.back);
            m.Cylinder(DetailMat.Rust, head, head + outward * 0.004f, 0.0085f, 0.008f, 7);
            if (!bent)
                return;
            var shank = head + outward * 0.004f;
            var knee = shank + outward * 0.018f;
            m.Cylinder(DetailMat.Rust, shank, knee, 0.0025f, 0.0025f, 5, false);
            m.Cylinder(DetailMat.Rust, knee, knee + f.R(bentEuler) * Vector3.down * 0.022f, 0.0025f, 0.002f, 5);
        }

        private static void Loop(DetailMesh m, DetailMat mat, Vector3 center, Vector3 axis, Vector3 across, float ra, float rb, float radius, int seed)
        {
            var e1 = Vector3.ProjectOnPlane(across, axis).normalized;
            var e2 = Vector3.Cross(axis, e1).normalized;
            var points = new List<Vector3>();
            const int segments = 12;
            for (var i = 0; i <= segments; i++)
            {
                var a = i * Mathf.PI * 2f / segments;
                var wobble = 1f + (DetailMesh.Hash(seed, i % segments, 3) - 0.5f) * 0.12f;
                var square = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                square /= Mathf.Max(Mathf.Abs(square.x), Mathf.Abs(square.y)) * 0.75f + 0.25f;
                points.Add(center + (e1 * square.x * ra + e2 * square.y * rb) * wobble);
            }

            m.Tube(mat, points, radius, 5);
        }

        private static void Helmet(DetailMesh m, Frame f, System.Random random)
        {
            var tint = m.Tint;
            m.Tint = new Color(0.675f, 0.7f, 0.65f);
            m.Blob(DetailMat.Equipment, f.P(0f, 0f, 0f), f.R(Vector3.zero), new Vector3(0.125f, 0.115f, 0.14f), 5180, 0.04f, 6, 14);
            m.Cylinder(DetailMat.Equipment, f.P(0f, -0.042f, 0f), f.P(0f, -0.034f, 0f), 0.15f, 0.142f, 16);
            m.Tint = new Color(0.9f, 0.9f, 0.9f);
            for (var i = 0; i < 6; i++)
            {
                var a = DetailKit.Range(random, 0f, Mathf.PI * 2f);
                var e = DetailKit.Range(random, 0.15f, 1.1f);
                var p = new Vector3(Mathf.Cos(a) * Mathf.Cos(e) * 0.126f, Mathf.Sin(e) * 0.116f - 0.04f, Mathf.Sin(a) * Mathf.Cos(e) * 0.141f);
                m.Blob(DetailMat.Rust, f.P(p), f.rotation * Quaternion.FromToRotation(Vector3.up, p.normalized),
                    new Vector3(DetailKit.Range(random, 0.012f, 0.03f), 0.003f, DetailKit.Range(random, 0.01f, 0.024f)), random.Next(), 0.5f, 3, 7, false);
            }

            m.Tube(DetailMat.Fabric, new[] { f.P(-0.12f, -0.04f, 0.02f), f.P(-0.13f, -0.09f, 0.015f), f.P(-0.11f, -0.15f, 0.03f), f.P(-0.12f, -0.2f, 0.02f) }, 0.006f, 4);
            m.Tint = tint;
        }

        private static void Plate(DetailMesh m, DetailMat mat, Frame f, IReadOnlyList<Vector2> outline, Vector2 center, Func<Vector2, float> bend, float thickness)
        {
            var n = outline.Count;
            foreach (var side in new[] { -1f, 1f })
            {
                var normal = f.V(new Vector3(0f, 0f, side));
                var offset = side * thickness * 0.5f;
                var c = m.Point(f.P(center.x, center.y, bend(center) + offset), normal, center * 3f);
                var ring = new int[n];
                for (var i = 0; i < n; i++)
                    ring[i] = m.Point(f.P(outline[i].x, outline[i].y, bend(outline[i]) + offset), normal, outline[i] * 3f);
                for (var i = 0; i < n; i++)
                    m.Face(mat, c, ring[i], ring[(i + 1) % n], normal);
            }

            for (var i = 0; i < n; i++)
            {
                var a = outline[i];
                var b = outline[(i + 1) % n];
                var mid = (a + b) * 0.5f - center;
                var edge = (b - a).normalized;
                var outward2 = new Vector2(edge.y, -edge.x);
                if (Vector2.Dot(outward2, mid) < 0f)
                    outward2 = -outward2;
                var outward = f.V(new Vector3(outward2.x, outward2.y, 0f));
                var half = thickness * 0.5f;
                var p0 = m.Point(f.P(a.x, a.y, bend(a) - half), outward, new Vector2(0f, 0f));
                var p1 = m.Point(f.P(b.x, b.y, bend(b) - half), outward, new Vector2(1f, 0f));
                var p2 = m.Point(f.P(b.x, b.y, bend(b) + half), outward, new Vector2(1f, 0.05f));
                var p3 = m.Point(f.P(a.x, a.y, bend(a) + half), outward, new Vector2(0f, 0.05f));
                m.Face(mat, p0, p1, p2, outward);
                m.Face(mat, p0, p2, p3, outward);
            }
        }

        private static GameObject Emit(Transform parent, string name, DetailMesh mesh, bool shadows)
        {
            if (mesh.IsEmpty)
                return null;
            var go = DetailKit.Emit(parent, name, mesh, shadows);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.GetComponent<MeshRenderer>().shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }
}
