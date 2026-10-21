using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class GrayboxTrack
    {
        public const float RailHalfGauge = 0.79f;
        public const float RailWidth = 0.07f;
        public const float RailHeight = 0.15f;
        public const float SleeperSpacing = 0.7f;
        public const float SleeperLength = 2.6f;
        public const float SleeperThickness = 0.15f;
        public const float SleeperWidth = 0.25f;
        public const float BedDepth = RailHeight + SleeperThickness;

        private const float ChunkLength = 50f;
        private const float RailSampleStep = 1f;

        public static SplineContainer Build(Transform parent, LevelLayout layout, LevelLayout.TrackSegment segment, bool sleepers)
        {
            var go = GrayboxKit.Group(parent, segment.trackName);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var container = go.AddComponent<SplineContainer>();
            container.Splines = new[] { BuildSpline(layout, segment) };

            var simple = new[] { GrayboxKit.Mat(GrayMat.Rails), GrayboxKit.Mat(GrayMat.Sleepers), GrayboxKit.Mat(GrayMat.Ballast) };
            var detailed = new[]
            {
                GrayboxKit.Mat(GrayMat.Rails), GrayboxKit.Mat(GrayMat.RailHead), GrayboxKit.Mat(GrayMat.Sleepers), GrayboxKit.Mat(GrayMat.Metal), GrayboxKit.Mat(GrayMat.Ballast)
            };

            var index = 0;
            for (var from = 0f; from < segment.length - 0.01f; from += ChunkLength)
            {
                var to = Mathf.Min(segment.length, from + ChunkLength);
                var origin = layout.Evaluate(segment, from).position;
                var chunk = GrayboxKit.Group(go.transform, $"Rails_{index:00}");
                chunk.transform.position = origin;
                var near = GrayboxKit.MeshObject(chunk.transform, "LOD0", origin, BuildDetailed(layout, segment, from, to, origin, sleepers), detailed, false, false);
                var far = GrayboxKit.MeshObject(chunk.transform, "LOD1", origin, BuildChunk(layout, segment, from, to, origin, sleepers), simple, false, false);
                var lod = chunk.AddComponent<LODGroup>();
                lod.fadeMode = LODFadeMode.None;
                lod.SetLODs(new[]
                {
                    new LOD(0.22f, new Renderer[] { near.GetComponent<MeshRenderer>() }),
                    new LOD(0.008f, new Renderer[] { far.GetComponent<MeshRenderer>() })
                });
                lod.RecalculateBounds();
                GrayboxKit.MarkStatic(chunk);
                index++;
            }

            return container;
        }

        public static Spline BuildSpline(LevelLayout layout, LevelLayout.TrackSegment segment)
        {
            var spline = new Spline();
            var count = Mathf.Max(1, Mathf.CeilToInt(segment.length / layout.knotSpacing));
            var step = segment.length / count;

            for (var i = 0; i <= count; i++)
            {
                var pose = layout.Evaluate(segment, i * step);
                var tangentScale = Mathf.Sqrt(1f + pose.grade * pose.grade) * step / 3f;
                var rotation = Quaternion.LookRotation(pose.forward, Vector3.up);
                var knot = new BezierKnot(
                    pose.position,
                    new float3(0f, 0f, i == 0 ? 0f : -tangentScale),
                    new float3(0f, 0f, i == count ? 0f : tangentScale),
                    rotation);
                spline.Add(knot, TangentMode.Broken);
            }

            spline.Closed = false;
            return spline;
        }

        private static readonly Vector2[] RailProfile =
        {
            new Vector2(-0.036f, 0f), new Vector2(0.036f, 0f), new Vector2(0.037f, -0.042f), new Vector2(0.009f, -0.05f), new Vector2(0.009f, -0.128f),
            new Vector2(0.075f, -0.137f), new Vector2(0.075f, -RailHeight), new Vector2(-0.075f, -RailHeight), new Vector2(-0.075f, -0.137f),
            new Vector2(-0.009f, -0.128f), new Vector2(-0.009f, -0.05f), new Vector2(-0.037f, -0.042f)
        };

        private static readonly Vector2[] BallastProfile =
        {
            new Vector2(-2.35f, -0.62f), new Vector2(-1.55f, -BedDepth + 0.13f), new Vector2(1.55f, -BedDepth + 0.13f), new Vector2(2.35f, -0.62f)
        };

        private const float JointSpacing = 12.5f;

        private static float Hash(float d, int salt)
        {
            unchecked
            {
                var h = Mathf.RoundToInt(d * 100f) * 374761393 + salt * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        private static void Frame(LevelLayout.TrackPose pose, out Quaternion rotation, out Vector3 right, out Vector3 up)
        {
            rotation = Quaternion.LookRotation(pose.forward, Vector3.up);
            right = rotation * Vector3.right;
            up = rotation * Vector3.up;
        }

        private static void Extrude(MeshBuilder builder, int submesh, int topSubmesh, LevelLayout.TrackPose a, LevelLayout.TrackPose b, Vector2[] profile, float lateral,
            Vector3 origin, bool closed)
        {
            Frame(a, out _, out var ra, out var ua);
            Frame(b, out _, out var rb, out var ub);
            var ca = a.position + ra * lateral - origin;
            var cb = b.position + rb * lateral - origin;
            var count = closed ? profile.Length : profile.Length - 1;
            for (var k = 0; k < count; k++)
            {
                var p0 = profile[k];
                var p1 = profile[(k + 1) % profile.Length];
                var a0 = ca + ra * p0.x + ua * p0.y;
                var a1 = ca + ra * p1.x + ua * p1.y;
                var b0 = cb + rb * p0.x + ub * p0.y;
                var b1 = cb + rb * p1.x + ub * p1.y;
                var edge = p1 - p0;
                var normal = (ua * edge.x - ra * edge.y).normalized;
                if (Vector3.Dot(normal, ua) < -0.95f)
                    continue;
                builder.AddQuad(k == 0 ? topSubmesh : submesh, a0, b0, b1, a1, normal);
            }
        }

        private static Mesh BuildDetailed(LevelLayout layout, LevelLayout.TrackSegment segment, float from, float to, Vector3 origin, bool sleepers)
        {
            var builder = new MeshBuilder(5);
            var samples = Mathf.Max(1, Mathf.CeilToInt((to - from) / RailSampleStep));
            var step = (to - from) / samples;
            for (var i = 0; i < samples; i++)
            {
                var a = layout.Evaluate(segment, from + i * step);
                var b = layout.Evaluate(segment, from + (i + 1) * step);
                for (var side = -1; side <= 1; side += 2)
                    Extrude(builder, 0, 1, a, b, RailProfile, side * RailHalfGauge, origin, true);
                if (i % 2 == 0)
                {
                    var b2 = layout.Evaluate(segment, Mathf.Min(to, from + (i + 2) * step));
                    Extrude(builder, 4, 4, a, b2, BallastProfile, 0f, origin, false);
                }
            }

            for (var d = Mathf.Ceil(from / JointSpacing) * JointSpacing; d < to; d += JointSpacing)
            {
                var pose = layout.Evaluate(segment, d);
                Frame(pose, out var rotation, out var right, out var up);
                for (var side = -1; side <= 1; side += 2)
                {
                    foreach (var face in new[] { -1f, 1f })
                    {
                        var center = pose.position + right * (side * RailHalfGauge + face * 0.017f) - up * 0.088f - origin;
                        builder.AddBox(3, Matrix4x4.TRS(center, rotation, new Vector3(0.012f, 0.07f, 0.62f)));
                    }
                }
            }

            if (!sleepers)
                return builder.ToMesh($"{segment.trackName}_Detail_{from:000}");

            var first = Mathf.Ceil((from - SleeperSpacing * 0.5f) / SleeperSpacing) * SleeperSpacing + SleeperSpacing * 0.5f;
            for (var d = first; d < to; d += SleeperSpacing)
            {
                if (d < from)
                    continue;
                var jitter = (Hash(d, 1) - 0.5f) * 0.08f;
                var pose = layout.Evaluate(segment, d + jitter);
                Frame(pose, out var rotation, out var right, out var up);
                var yaw = Quaternion.AngleAxis((Hash(d, 2) - 0.5f) * 3f, up);
                var sink = Hash(d, 3) < 0.12f ? 0.025f : 0f;
                var r = yaw * rotation;
                var center = pose.position - up * (RailHeight + SleeperThickness * 0.5f + sink) + right * ((Hash(d, 4) - 0.5f) * 0.06f) - origin;
                builder.AddBox(2, Matrix4x4.TRS(center, r, new Vector3(SleeperLength * (0.97f + Hash(d, 5) * 0.05f), SleeperThickness, SleeperWidth)));
                for (var side = -1; side <= 1; side += 2)
                {
                    var plate = pose.position + right * (side * RailHalfGauge) - up * (RailHeight + 0.006f) - origin;
                    builder.AddBox(3, Matrix4x4.TRS(plate, rotation, new Vector3(0.32f, 0.014f, 0.19f)));
                }
            }

            return builder.ToMesh($"{segment.trackName}_Detail_{from:000}");
        }

        private static Mesh BuildChunk(LevelLayout layout, LevelLayout.TrackSegment segment, float from, float to, Vector3 origin, bool sleepers)
        {
            var builder = new MeshBuilder(3);
            var samples = Mathf.Max(1, Mathf.CeilToInt((to - from) / RailSampleStep));
            var step = (to - from) / samples;

            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < samples; i++)
                {
                    var a = layout.Evaluate(segment, from + i * step);
                    var b = layout.Evaluate(segment, from + (i + 1) * step);
                    AddRailPiece(builder, a, b, side * RailHalfGauge, origin);
                }
            }

            if (sleepers)
            {
                var first = Mathf.Ceil((from - SleeperSpacing * 0.5f) / SleeperSpacing) * SleeperSpacing + SleeperSpacing * 0.5f;
                for (var d = first; d < to; d += SleeperSpacing)
                {
                    if (d < from)
                        continue;
                    var pose = layout.Evaluate(segment, d);
                    var rotation = Quaternion.LookRotation(pose.forward, Vector3.up);
                    var up = rotation * Vector3.up;
                    var center = pose.position - up * (RailHeight + SleeperThickness * 0.5f) - origin;
                    builder.AddBox(1, Matrix4x4.TRS(center, rotation, new Vector3(SleeperLength, SleeperThickness, SleeperWidth)));
                }
            }

            for (var d = from; d < to - 0.01f; d += 5f)
                Extrude(builder, 2, 2, layout.Evaluate(segment, d), layout.Evaluate(segment, Mathf.Min(to, d + 5f)), BallastProfile, 0f, origin, false);

            return builder.ToMesh($"{segment.trackName}_Chunk_{from:000}");
        }

        private static void AddRailPiece(MeshBuilder builder, LevelLayout.TrackPose a, LevelLayout.TrackPose b, float lateral, Vector3 origin)
        {
            Corners(a, lateral, origin, out var aTopL, out var aTopR, out var aBotL, out var aBotR, out var aUp, out var aRight);
            Corners(b, lateral, origin, out var bTopL, out var bTopR, out var bBotL, out var bBotR, out _, out _);

            builder.AddQuad(0, aTopL, bTopL, bTopR, aTopR, aUp);
            builder.AddQuad(0, aTopL, aBotL, bBotL, bTopL, -aRight);
            builder.AddQuad(0, aTopR, bTopR, bBotR, aBotR, aRight);
        }

        private static void Corners(LevelLayout.TrackPose pose, float lateral, Vector3 origin,
            out Vector3 topL, out Vector3 topR, out Vector3 botL, out Vector3 botR, out Vector3 up, out Vector3 right)
        {
            var rotation = Quaternion.LookRotation(pose.forward, Vector3.up);
            up = rotation * Vector3.up;
            right = rotation * Vector3.right;
            var center = pose.position + right * lateral - origin;
            var half = right * (RailWidth * 0.5f);
            topL = center - half;
            topR = center + half;
            botL = topL - up * RailHeight;
            botR = topR - up * RailHeight;
        }
    }
}
