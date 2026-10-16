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

            var materials = sleepers
                ? new[] { GrayboxKit.Mat(GrayMat.Rails), GrayboxKit.Mat(GrayMat.Sleepers) }
                : new[] { GrayboxKit.Mat(GrayMat.Rails) };

            var index = 0;
            for (var from = 0f; from < segment.length - 0.01f; from += ChunkLength)
            {
                var to = Mathf.Min(segment.length, from + ChunkLength);
                var origin = layout.Evaluate(segment, from).position;
                var mesh = BuildChunk(layout, segment, from, to, origin, sleepers);
                var chunk = GrayboxKit.MeshObject(go.transform, $"Rails_{index:00}", origin, mesh, materials, false, false);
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

        private static Mesh BuildChunk(LevelLayout layout, LevelLayout.TrackSegment segment, float from, float to, Vector3 origin, bool sleepers)
        {
            var builder = new MeshBuilder(sleepers ? 2 : 1);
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
