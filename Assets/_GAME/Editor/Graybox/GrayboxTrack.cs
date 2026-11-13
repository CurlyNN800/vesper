using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class GrayboxTrack
    {
        public const float RailHalfGauge = LevelLayout.RailGauge * 0.5f;
        public const float RailWidth = 0.07f;
        public const float RailHeight = 0.15f;
        public const float SleeperSpacing = 0.7f;
        public const float SleeperLength = 2.6f;
        public const float SleeperThickness = 0.15f;
        public const float SleeperWidth = 0.25f;
        public const float BedDepth = RailHeight + SleeperThickness;

        private const float ChunkLength = 50f;
        private const float RailSampleStep = 0.5f;
        private const float FarRailSampleStep = 1f;

        private readonly struct Track
        {
            public readonly LevelLayout layout;
            public readonly LevelLayout.TrackSegment segment;
            public readonly float offset;
            public readonly bool loop;
            public readonly float zoneStart;
            public readonly float zoneEnd;
            public readonly float loopStart;
            public readonly float loopLength;

            public Track(LevelLayout layout, LevelLayout.TrackSegment segment)
            {
                this.layout = layout;
                this.segment = segment;
                offset = layout.GetSegmentOffset(Mathf.Max(0, layout.IndexOf(segment)));
                loop = segment == layout.metro && layout.metroLoopLength > 1f;
                zoneStart = layout.MetroLoopZoneStart;
                zoneEnd = layout.MetroLoopZoneEnd;
                loopStart = layout.metroLoopStart;
                loopLength = layout.metroLoopLength;
            }

            public bool InZone(float s) => loop && s >= zoneStart && s < zoneEnd;

            public float Key(float s) => InZone(s) ? loopStart + Mathf.Repeat(s - loopStart, loopLength) : s;
        }

        private struct RailFrame
        {
            public Vector3 center;
            public Vector3 right;
            public Vector3 up;
            public Quaternion rotation;
        }

        public static SplineContainer Build(Transform parent, LevelLayout layout, LevelLayout.TrackSegment segment, bool sleepers)
        {
            var go = GrayboxKit.Group(parent, segment.trackName);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var container = go.AddComponent<SplineContainer>();
            container.Splines = new[] { BuildSpline(layout, segment) };

            var track = new Track(layout, segment);
            var index = 0;
            for (var from = 0f; from < segment.length - 0.01f; from += ChunkLength)
            {
                AddChunk(go.transform, $"Rails_{index:00}", track, from, Mathf.Min(segment.length, from + ChunkLength), sleepers);
                index++;
            }

            return container;
        }

        public static void BuildBehind(Transform parent, LevelLayout layout, LevelLayout.TrackSegment segment, float length, bool sleepers)
        {
            var track = new Track(layout, segment);
            var index = 0;
            for (var from = -length; from < -0.01f; from += ChunkLength)
            {
                AddChunk(parent, $"RailsBehind_{index:00}", track, from, Mathf.Min(0f, from + ChunkLength), sleepers);
                index++;
            }
        }

        private static void AddChunk(Transform parent, string name, Track track, float from, float to, bool sleepers)
        {
            var simple = new[] { GrayboxKit.Mat(GrayMat.Rails), GrayboxKit.Mat(GrayMat.Sleepers), GrayboxKit.Mat(GrayMat.Ballast) };
            var detailed = new[]
            {
                GrayboxKit.Mat(GrayMat.Rails), GrayboxKit.Mat(GrayMat.RailHead), GrayboxKit.Mat(GrayMat.Sleepers), GrayboxKit.Mat(GrayMat.Metal), GrayboxKit.Mat(GrayMat.Ballast)
            };
            var origin = track.layout.Evaluate(track.segment, from).position;
            var chunk = GrayboxKit.Group(parent, name);
            chunk.transform.position = origin;
            var near = GrayboxKit.MeshObject(chunk.transform, "LOD0", origin, BuildDetailed(track, from, to, origin, sleepers), detailed, false, false);
            var far = GrayboxKit.MeshObject(chunk.transform, "LOD1", origin, BuildChunk(track, from, to, origin, sleepers), simple, false, false);
            var lod = chunk.AddComponent<LODGroup>();
            lod.fadeMode = LODFadeMode.None;
            lod.SetLODs(new[]
            {
                new LOD(0.22f, new Renderer[] { near.GetComponent<MeshRenderer>() }),
                new LOD(0.008f, new Renderer[] { far.GetComponent<MeshRenderer>() })
            });
            lod.RecalculateBounds();
            GrayboxKit.MarkStatic(chunk);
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

        private static RailFrame Frame(Track t, float s)
        {
            var pose = t.layout.Evaluate(t.segment, s);
            t.layout.RailHeights(t.offset + s, out var left, out var right);
            var level = Quaternion.LookRotation(pose.forward, Vector3.up);
            var roll = Mathf.Atan2(left - right, LevelLayout.RailGauge) * Mathf.Rad2Deg;
            var rotation = level * Quaternion.Euler(0f, 0f, -roll);
            return new RailFrame
            {
                center = pose.position + level * Vector3.up * ((left + right) * 0.5f),
                right = rotation * Vector3.right,
                up = rotation * Vector3.up,
                rotation = rotation
            };
        }

        private static RailFrame Level(Track t, float s)
        {
            var pose = t.layout.Evaluate(t.segment, s);
            var rotation = Quaternion.LookRotation(pose.forward, Vector3.up);
            return new RailFrame { center = pose.position, right = rotation * Vector3.right, up = rotation * Vector3.up, rotation = rotation };
        }

        private static IEnumerable<float> Sleepers(Track t, float from, float to)
        {
            var first = Mathf.Ceil((from - SleeperSpacing * 0.5f) / SleeperSpacing) * SleeperSpacing + SleeperSpacing * 0.5f;
            for (var d = first; d < to; d += SleeperSpacing)
            {
                if (d < from || t.loop && d > t.zoneStart - SleeperSpacing * 0.5f && d < t.zoneEnd + SleeperSpacing * 0.5f)
                    continue;
                yield return d;
            }

            if (!t.loop)
                yield break;
            foreach (var d in ZoneGrid(t, SleeperSpacing, from, to))
                yield return d;
        }

        private static IEnumerable<float> Joints(Track t, float from, float to)
        {
            for (var d = Mathf.Ceil(from / JointSpacing) * JointSpacing; d < to; d += JointSpacing)
            {
                if (!t.InZone(d))
                    yield return d;
            }

            if (!t.loop)
                yield break;
            foreach (var d in ZoneGrid(t, JointSpacing, from, to))
                yield return d;
        }

        private static IEnumerable<float> ZoneGrid(Track t, float spacing, float from, float to)
        {
            var step = t.loopLength / Mathf.Max(1f, Mathf.Round(t.loopLength / spacing));
            var start = Mathf.Max(from, t.zoneStart);
            var end = Mathf.Min(to, t.zoneEnd);
            for (var k = Mathf.CeilToInt((start - t.loopStart) / step - 0.5f);; k++)
            {
                var d = t.loopStart + (k + 0.5f) * step;
                if (d >= end)
                    yield break;
                if (d >= start)
                    yield return d;
            }
        }

        private static void Extrude(MeshBuilder builder, int submesh, int topSubmesh, RailFrame a, RailFrame b, Vector2[] profile, float lateral,
            Vector3 origin, bool closed)
        {
            var ca = a.center + a.right * lateral - origin;
            var cb = b.center + b.right * lateral - origin;
            var count = closed ? profile.Length : profile.Length - 1;
            for (var k = 0; k < count; k++)
            {
                var p0 = profile[k];
                var p1 = profile[(k + 1) % profile.Length];
                var a0 = ca + a.right * p0.x + a.up * p0.y;
                var a1 = ca + a.right * p1.x + a.up * p1.y;
                var b0 = cb + b.right * p0.x + b.up * p0.y;
                var b1 = cb + b.right * p1.x + b.up * p1.y;
                var edge = p1 - p0;
                var normal = (a.up * edge.x - a.right * edge.y).normalized;
                if (Vector3.Dot(normal, a.up) < -0.95f)
                    continue;
                builder.AddQuad(k == 0 ? topSubmesh : submesh, a0, b0, b1, a1, normal);
            }
        }

        private static RailFrame[] Frames(Track t, float from, float to, float step, out int samples)
        {
            samples = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            var frames = new RailFrame[samples + 1];
            for (var i = 0; i <= samples; i++)
                frames[i] = Frame(t, Mathf.Lerp(from, to, (float)i / samples));
            return frames;
        }

        private static Mesh BuildDetailed(Track t, float from, float to, Vector3 origin, bool sleepers)
        {
            var builder = new MeshBuilder(5);
            var frames = Frames(t, from, to, RailSampleStep, out var samples);
            for (var i = 0; i < samples; i++)
            {
                for (var side = -1; side <= 1; side += 2)
                    Extrude(builder, 0, 1, frames[i], frames[i + 1], RailProfile, side * RailHalfGauge, origin, true);
            }

            for (var d = from; d < to - 0.01f; d += 2f)
                Extrude(builder, 4, 4, Level(t, d), Level(t, Mathf.Min(to, d + 2f)), BallastProfile, 0f, origin, false);

            foreach (var d in Joints(t, from, to))
            {
                var frame = Frame(t, d);
                for (var side = -1; side <= 1; side += 2)
                {
                    foreach (var face in new[] { -1f, 1f })
                    {
                        var center = frame.center + frame.right * (side * RailHalfGauge + face * 0.017f) - frame.up * 0.088f - origin;
                        builder.AddBox(3, Matrix4x4.TRS(center, frame.rotation, new Vector3(0.012f, 0.07f, 0.62f)));
                    }
                }
            }

            if (!sleepers)
                return builder.ToMesh($"{t.segment.trackName}_Detail_{from:000}");

            foreach (var d in Sleepers(t, from, to))
            {
                var key = t.Key(d);
                var jitter = (Hash(key, 1) - 0.5f) * 0.08f;
                var frame = Frame(t, d + jitter);
                var yaw = Quaternion.AngleAxis((Hash(key, 2) - 0.5f) * 3f, frame.up);
                var sink = Hash(key, 3) < 0.12f ? 0.025f : 0f;
                var r = yaw * frame.rotation;
                var center = frame.center - frame.up * (RailHeight + SleeperThickness * 0.5f + sink) + frame.right * ((Hash(key, 4) - 0.5f) * 0.06f) - origin;
                builder.AddBox(2, Matrix4x4.TRS(center, r, new Vector3(SleeperLength * (0.97f + Hash(key, 5) * 0.05f), SleeperThickness, SleeperWidth)));
                for (var side = -1; side <= 1; side += 2)
                {
                    var plate = frame.center + frame.right * (side * RailHalfGauge) - frame.up * (RailHeight + 0.006f) - origin;
                    builder.AddBox(3, Matrix4x4.TRS(plate, frame.rotation, new Vector3(0.32f, 0.014f, 0.19f)));
                }
            }

            return builder.ToMesh($"{t.segment.trackName}_Detail_{from:000}");
        }

        private static Mesh BuildChunk(Track t, float from, float to, Vector3 origin, bool sleepers)
        {
            var builder = new MeshBuilder(3);
            var frames = Frames(t, from, to, FarRailSampleStep, out var samples);
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < samples; i++)
                    AddRailPiece(builder, frames[i], frames[i + 1], side * RailHalfGauge, origin);
            }

            if (sleepers)
            {
                foreach (var d in Sleepers(t, from, to))
                {
                    var frame = Frame(t, d);
                    var center = frame.center - frame.up * (RailHeight + SleeperThickness * 0.5f) - origin;
                    builder.AddBox(1, Matrix4x4.TRS(center, frame.rotation, new Vector3(SleeperLength, SleeperThickness, SleeperWidth)));
                }
            }

            for (var d = from; d < to - 0.01f; d += 5f)
                Extrude(builder, 2, 2, Level(t, d), Level(t, Mathf.Min(to, d + 5f)), BallastProfile, 0f, origin, false);

            return builder.ToMesh($"{t.segment.trackName}_Chunk_{from:000}");
        }

        private static void AddRailPiece(MeshBuilder builder, RailFrame a, RailFrame b, float lateral, Vector3 origin)
        {
            Corners(a, lateral, origin, out var aTopL, out var aTopR, out var aBotL, out var aBotR);
            Corners(b, lateral, origin, out var bTopL, out var bTopR, out var bBotL, out var bBotR);

            builder.AddQuad(0, aTopL, bTopL, bTopR, aTopR, a.up);
            builder.AddQuad(0, aTopL, aBotL, bBotL, bTopL, -a.right);
            builder.AddQuad(0, aTopR, bTopR, bBotR, aBotR, a.right);
        }

        private static void Corners(RailFrame frame, float lateral, Vector3 origin, out Vector3 topL, out Vector3 topR, out Vector3 botL, out Vector3 botR)
        {
            var center = frame.center + frame.right * lateral - origin;
            var half = frame.right * (RailWidth * 0.5f);
            topL = center - half;
            topR = center + half;
            botL = topL - frame.up * RailHeight;
            botR = topR - frame.up * RailHeight;
        }
    }
}
