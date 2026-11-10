using System.Collections.Generic;
using UnityEngine;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class ForestFeatures
    {
        public const float HutS = 104f;
        public const float HutLateral = 7f;
        public const float HutHalfLength = 2.2f;
        public const float HutHalfWidth = 2f;

        public const float StartS = 40f;
        public const float StartLateral = -16f;
        public const float GullyDepth = 2.4f;
        public const float GullyInnerS = 8f;
        public const float GullyOuterS = 16f;
        public const float GullyInnerLateral = 6f;
        public const float GullyOuterLateral = 12f;
        public const float PitS = 44f;
        public const float PitLateral = -19.5f;

        public const float SwampStopS = 200f;

        public const float House2S = 380f;
        public const float House2Lateral = -9f;
        public const float House2HalfLength = 3f;
        public const float House2HalfWidth = 2.5f;

        public const float SwampStart = 160f;
        public const float SwampEnd = 236f;
        public const float SwampRamp = 14f;
        public const float SwampDepth = 1.9f;
        public const float WaterDrop = 1.45f;
        public const float SwampHalfWidth = 46f;

        public const float ForkS = 528f;
        public const float BoothS = 535f;
        public const float BoothLateral = -5.8f;
        public const float BoothHalf = 1.25f;
        public const string BranchTrackName = "Forest_SideBranch";
        public const float BranchClearance = 3.2f;

        public const float VistaStart = 700f;
        public const float VistaInner = 6.5f;
        public const float VistaOuter = 50f;
        public const float MastViewS = 712f;
        public const float MastViewLateral = -13f;

        private static readonly LevelLayout.TrackLeg[] BranchLegs =
        {
            new LevelLayout.TrackLeg(30f, 4f),
            new LevelLayout.TrackLeg(40f, 14f, -0.2f),
            new LevelLayout.TrackLeg(60f, 14f, -0.5f),
            new LevelLayout.TrackLeg(70f, 8f, -0.6f)
        };

        private static LevelLayout cachedLayout;
        private static LevelLayout.TrackSegment branch;
        private static readonly List<Vector3> BranchPoints = new List<Vector3>();
        private static Rect branchBounds;

        public static void Refresh(LevelLayout layout)
        {
            cachedLayout = layout;
            var fork = layout.Evaluate(layout.forest, ForkS);
            branch = new LevelLayout.TrackSegment
            {
                trackName = BranchTrackName,
                legs = new List<LevelLayout.TrackLeg>(BranchLegs),
                start = fork.position,
                startYaw = fork.yaw
            };

            var total = 0f;
            foreach (var leg in BranchLegs)
                total += leg.length;

            BranchPoints.Clear();
            var length = total;
            for (var d = 0f; d <= total; d += 2f)
            {
                var p = layout.Evaluate(branch, d).position;
                var lateral = MainLateral(layout, p, out var s);
                if (Mathf.Abs(lateral) > layout.forestGroundHalfWidth - 12f || s > layout.forest.length - 40f)
                {
                    length = d;
                    break;
                }

                BranchPoints.Add(p);
            }

            branch.length = length;
            branch.end = layout.Evaluate(branch, length).position;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var p in BranchPoints)
            {
                min = Vector2.Min(min, new Vector2(p.x, p.z));
                max = Vector2.Max(max, new Vector2(p.x, p.z));
            }

            branchBounds = Rect.MinMaxRect(min.x - 18f, min.y - 18f, max.x + 18f, max.y + 18f);
        }

        private static void Ensure(LevelLayout layout)
        {
            if (cachedLayout != layout || branch == null)
                Refresh(layout);
        }

        public static LevelLayout.TrackSegment Branch(LevelLayout layout)
        {
            Ensure(layout);
            return branch;
        }

        public static float MainLateral(LevelLayout layout, Vector3 world, out float s)
        {
            var segment = layout.forest;
            var best = float.MaxValue;
            s = 0f;
            for (var t = -layout.forestGroundBehindStart; t <= segment.length; t += 10f)
            {
                var p = layout.Evaluate(segment, t).position;
                var d = (new Vector2(p.x, p.z) - new Vector2(world.x, world.z)).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    s = t;
                }
            }

            for (var i = 0; i < 2; i++)
            {
                var pose = layout.Evaluate(segment, s);
                s += Vector3.Dot(world - pose.position, pose.FlatForward);
            }

            var final = layout.Evaluate(segment, s);
            return Vector3.Dot(world - final.position, final.Right);
        }

        public static float BranchDistance(LevelLayout layout, Vector3 world, out float bedY)
        {
            Ensure(layout);
            bedY = 0f;
            if (BranchPoints.Count < 2 || !branchBounds.Contains(new Vector2(world.x, world.z)))
                return float.MaxValue;

            var best = float.MaxValue;
            var flat = new Vector2(world.x, world.z);
            for (var i = 0; i + 1 < BranchPoints.Count; i++)
            {
                var a = BranchPoints[i];
                var b = BranchPoints[i + 1];
                var a2 = new Vector2(a.x, a.z);
                var ab = new Vector2(b.x, b.z) - a2;
                var t = Mathf.Clamp01(Vector2.Dot(flat - a2, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                var d = (a2 + ab * t - flat).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bedY = Mathf.Lerp(a.y, b.y, t) - GrayboxTrack.BedDepth;
                }
            }

            return Mathf.Sqrt(best);
        }

        public static float SwampMask(float s)
        {
            var into = Mathf.Min(s - SwampStart, SwampEnd - s);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(into / SwampRamp));
        }

        public static float SwampDrop(float s, float lateral)
        {
            var swamp = SwampMask(s);
            if (swamp <= 0f)
                return 0f;
            var abs = Mathf.Abs(lateral);
            var bank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.4f, 6f, abs));
            var edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwampHalfWidth - 8f, SwampHalfWidth + 6f, abs));
            return SwampDepth * swamp * bank * edge;
        }

        public static float GullyMask(float s, float lateral)
        {
            var ds = Mathf.Max(0f, Mathf.Abs(s - StartS) - GullyInnerS) / (GullyOuterS - GullyInnerS);
            var dl = Mathf.Max(0f, Mathf.Abs(lateral - StartLateral) - GullyInnerLateral) / (GullyOuterLateral - GullyInnerLateral);
            var d = Mathf.Sqrt(ds * ds + dl * dl);
            var track = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 8f, Mathf.Abs(lateral)));
            return (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d))) * track;
        }

        public static float GullyDrop(float s, float lateral) => GullyDepth * GullyMask(s, lateral);

        public static float WaterY(LevelLayout layout, float s) => layout.Evaluate(layout.forest, s).position.y - GrayboxTrack.BedDepth - WaterDrop;

        public static float FlatMask(float s, float lateral)
        {
            var hut = RectDistance(s, lateral, HutS - HutHalfLength - 1f, HutS + HutHalfLength + 1f, HutLateral - HutHalfWidth - 2f, HutLateral + HutHalfWidth + 1.5f);
            var booth = RectDistance(s, lateral, BoothS - BoothHalf - 1f, BoothS + BoothHalf + 1f, BoothLateral - BoothHalf - 1f, BoothLateral + BoothHalf + 1f);
            var house = RectDistance(s, lateral, House2S - House2HalfLength - 1f, House2S + House2HalfLength + 1f, House2Lateral - House2HalfWidth - 1f, House2Lateral + House2HalfWidth + 2f);
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(Mathf.Min(hut, booth), house) / 6f);
        }

        private static float RectDistance(float s, float lateral, float s0, float s1, float l0, float l1)
        {
            var ds = Mathf.Max(0f, Mathf.Max(s0 - s, s - s1));
            var dl = Mathf.Max(0f, Mathf.Max(l0 - lateral, lateral - l1));
            return Mathf.Sqrt(ds * ds + dl * dl);
        }

        public static bool InHut(float s, float lateral, float margin) =>
            RectDistance(s, lateral, HutS - HutHalfLength, HutS + HutHalfLength, HutLateral - HutHalfWidth, HutLateral + HutHalfWidth + 0.8f) < margin;

        public static bool InBooth(float s, float lateral, float margin) =>
            RectDistance(s, lateral, BoothS - BoothHalf, BoothS + BoothHalf, BoothLateral - BoothHalf, BoothLateral + BoothHalf) < margin;

        public static bool InHouse2(float s, float lateral, float margin) =>
            RectDistance(s, lateral, House2S - House2HalfLength, House2S + House2HalfLength, House2Lateral - House2HalfWidth, House2Lateral + House2HalfWidth + 1f) < margin;

        public static bool InStartArea(float s, float lateral) => s > -6f && s < StartS + 18f && lateral < -2f && lateral > StartLateral - 16f;

        public static bool InSwamp(float s, float lateral) => SwampMask(s) > 0.25f && Mathf.Abs(lateral) > 2.5f && Mathf.Abs(lateral) < SwampHalfWidth - 4f;

        public static bool InVista(float s, float lateral) => s > VistaStart && lateral < -VistaInner && lateral > -VistaOuter;

        public static bool Excluded(LevelLayout layout, float s, float lateral)
        {
            if (InHut(s, lateral, 1.8f) || InBooth(s, lateral, 1.6f) || InSwamp(s, lateral) || InVista(s, lateral) || InHouse2(s, lateral, 2.5f) || InStartArea(s, lateral))
                return true;
            if (s < ForkS - 6f)
                return false;
            var pose = layout.Evaluate(layout.forest, s);
            return BranchDistance(layout, pose.position + pose.Right * lateral, out _) < BranchClearance;
        }
    }
}
