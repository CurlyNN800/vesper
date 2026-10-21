using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vesper.Graybox
{
    internal class MeshBuilder
    {
        private static readonly Vector3[] BoxNormals =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back
        };

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int>[] triangles;

        public MeshBuilder(int submeshCount)
        {
            triangles = new List<int>[submeshCount];
            for (var i = 0; i < submeshCount; i++)
                triangles[i] = new List<int>();
        }

        public int VertexCount => vertices.Count;

        public void AddTriangle(int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
                (b, c) = (c, b);

            var index = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (var i = 0; i < 3; i++)
                normals.Add(normal);
            uvs.Add(Vector2.zero);
            uvs.Add(Vector2.right);
            uvs.Add(Vector2.up);
            triangles[submesh].Add(index);
            triangles[submesh].Add(index + 1);
            triangles[submesh].Add(index + 2);
        }

        public void AddQuad(int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
                (b, d) = (d, b);

            var index = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (var i = 0; i < 4; i++)
                normals.Add(normal);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(1f, 0f));
            var list = triangles[submesh];
            list.Add(index);
            list.Add(index + 1);
            list.Add(index + 2);
            list.Add(index);
            list.Add(index + 2);
            list.Add(index + 3);
        }

        public void AddBox(int submesh, Matrix4x4 transform)
        {
            foreach (var n in BoxNormals)
            {
                var u = new Vector3(n.y, n.z, n.x);
                var v = Vector3.Cross(n, u);
                var c = n * 0.5f;
                var a = transform.MultiplyPoint3x4(c - u * 0.5f - v * 0.5f);
                var b = transform.MultiplyPoint3x4(c - u * 0.5f + v * 0.5f);
                var d = transform.MultiplyPoint3x4(c + u * 0.5f + v * 0.5f);
                var e = transform.MultiplyPoint3x4(c + u * 0.5f - v * 0.5f);
                var normal = transform.MultiplyVector(n).normalized;
                AddQuad(submesh, a, b, d, e, normal);
            }
        }

        public void AddGrid(int submesh, Vector3[,] points, System.Func<int, int, bool> skipQuad = null, System.Func<int, int, int> submeshOf = null)
        {
            var rows = points.GetLength(0);
            var cols = points.GetLength(1);
            var start = vertices.Count;
            for (var i = 0; i < rows; i++)
            {
                for (var j = 0; j < cols; j++)
                {
                    vertices.Add(points[i, j]);
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(points[i, j].x * 0.1f, points[i, j].z * 0.1f));
                }
            }

            for (var i = 0; i < rows - 1; i++)
            {
                for (var j = 0; j < cols - 1; j++)
                {
                    if (skipQuad != null && skipQuad(i, j))
                        continue;
                    var list = triangles[submeshOf != null ? submeshOf(i, j) : submesh];
                    var p00 = start + i * cols + j;
                    var p01 = p00 + 1;
                    var p10 = p00 + cols;
                    var p11 = p10 + 1;
                    list.Add(p00);
                    list.Add(p10);
                    list.Add(p11);
                    list.Add(p00);
                    list.Add(p11);
                    list.Add(p01);
                }
            }
        }

        public Mesh ToMesh(string name, bool recalculateNormals = false)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = triangles.Length;
            for (var i = 0; i < triangles.Length; i++)
                mesh.SetTriangles(triangles[i], i);
            if (recalculateNormals)
                mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
