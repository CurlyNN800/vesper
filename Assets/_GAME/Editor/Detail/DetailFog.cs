using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal static class DetailFog
    {
        private static readonly (DetailMat mat, float height)[] Layers =
        {
            (DetailMat.GroundFog, 0.45f),
            (DetailMat.GroundFogHigh, 1.35f)
        };

        public static int Build(Transform parent, Func<float, float, Vector3> ground, float from, float to, float halfWidth,
            Func<float, float> fade, float chunk = 50f, float step = 5f, float lateralStep = 7f, float lift = 0f, string name = "GroundFog")
        {
            var group = GrayboxKit.Group(parent, name).transform;
            var columns = Mathf.Max(2, Mathf.CeilToInt(halfWidth * 2f / lateralStep) + 1);
            var count = 0;
            for (var start = from; start < to - 0.01f; start += chunk)
            {
                var end = Mathf.Min(to, start + chunk);
                var rows = Mathf.Max(2, Mathf.CeilToInt((end - start) / step) + 1);
                var origin = ground(start, 0f);
                foreach (var layer in Layers)
                {
                    var vertices = new List<Vector3>(rows * columns);
                    var uvs = new List<Vector2>(rows * columns);
                    var normals = new List<Vector3>(rows * columns);
                    var any = false;
                    for (var i = 0; i < rows; i++)
                    {
                        var s = Mathf.Lerp(start, end, i / (rows - 1f));
                        var f = Mathf.Clamp01(fade(s));
                        any |= f > 0.001f;
                        for (var j = 0; j < columns; j++)
                        {
                            var u = Mathf.Lerp(-1f, 1f, j / (columns - 1f));
                            vertices.Add(ground(s, u * halfWidth) + Vector3.up * (layer.height + lift) - origin);
                            uvs.Add(new Vector2(u, f));
                            normals.Add(Vector3.up);
                        }
                    }

                    if (!any)
                        continue;

                    var triangles = new List<int>((rows - 1) * (columns - 1) * 6);
                    for (var i = 0; i < rows - 1; i++)
                    {
                        for (var j = 0; j < columns - 1; j++)
                        {
                            var a = i * columns + j;
                            var b = a + 1;
                            var c = a + columns;
                            var d = c + 1;
                            triangles.Add(a);
                            triangles.Add(c);
                            triangles.Add(d);
                            triangles.Add(a);
                            triangles.Add(d);
                            triangles.Add(b);
                        }
                    }

                    var mesh = new Mesh { name = $"GroundFog_{count:00}" };
                    mesh.SetVertices(vertices);
                    mesh.SetUVs(0, uvs);
                    mesh.SetNormals(normals);
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateBounds();

                    var go = new GameObject($"Fog_{count:00}_{layer.mat}");
                    go.transform.SetParent(group, false);
                    go.transform.position = origin;
                    go.AddComponent<MeshFilter>().sharedMesh = GrayboxKit.StoreMesh(mesh, go.transform);
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = DetailMaterials.Get(layer.mat);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    count++;
                }
            }

            return count;
        }
    }
}
