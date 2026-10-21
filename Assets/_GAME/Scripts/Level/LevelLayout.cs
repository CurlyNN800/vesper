using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Level
{
    [CreateAssetMenu(fileName = "LevelLayout", menuName = "Vesper/Level Layout")]
    public class LevelLayout : ScriptableObject
    {
        [Serializable]
        public struct TrackLeg
        {
            [Min(1f)] public float length;
            [Tooltip("Поворот за участок, градусы (+ вправо)")] public float turn;
            [Tooltip("Подъём за участок, метры (+ вверх)")] public float rise;

            public TrackLeg(float length, float turn = 0f, float rise = 0f)
            {
                this.length = length;
                this.turn = turn;
                this.rise = rise;
            }
        }

        [Serializable]
        public class TrackSegment
        {
            public string trackName;
            public List<TrackLeg> legs = new List<TrackLeg>();

            [Header("Расчёт (заполняется автоматически)")]
            public Vector3 start;
            public float startYaw;
            public Vector3 end;
            public float endYaw;
            public float length;
        }

        public struct TrackPose
        {
            public Vector3 position;
            public Vector3 forward;
            public float yaw;
            public float grade;

            public Quaternion Rotation => Quaternion.LookRotation(forward, Vector3.up);
            public Quaternion FlatRotation => Quaternion.Euler(0f, yaw, 0f);
            public Vector3 FlatForward => FlatRotation * Vector3.forward;
            public Vector3 Right => FlatRotation * Vector3.right;

            public Vector3 Offset(float right, float up, float forwardOffset = 0f) =>
                position + Right * right + Vector3.up * up + FlatForward * forwardOffset;
        }

        [Header("Начало мира")]
        public Vector3 origin = Vector3.zero;
        public float originYaw;

        [Header("Сплайн")]
        [Min(0.5f)] public float knotSpacing = 5f;

        [Header("Сегменты пути")]
        public TrackSegment forest = new TrackSegment
        {
            trackName = "Forest_Track",
            legs = new List<TrackLeg>
            {
                new TrackLeg(120f),
                new TrackLeg(140f, 18f),
                new TrackLeg(140f, 0f, 3f),
                new TrackLeg(160f),
                new TrackLeg(140f, -22f, -3f),
                new TrackLeg(100f)
            }
        };

        public TrackSegment metro = new TrackSegment
        {
            trackName = "Metro_Track",
            legs = new List<TrackLeg>
            {
                new TrackLeg(60f),
                new TrackLeg(100f, 10f, -3f),
                new TrackLeg(100f),
                new TrackLeg(120f, -12f, -2f),
                new TrackLeg(20f),
                new TrackLeg(60f),
                new TrackLeg(40f, 0f, -0.5f)
            }
        };

        public TrackSegment baseTrack = new TrackSegment
        {
            trackName = "Base_Track",
            legs = new List<TrackLeg>
            {
                new TrackLeg(16f),
                new TrackLeg(110f, -8f, 5f),
                new TrackLeg(70f, 7f, 5f),
                new TrackLeg(20f, 0f, 1f)
            }
        };

        [Header("Лес")]
        public float forestBridgeCenter = 480f;
        public float forestBridgeLength = 30f;
        public float forestRavineDepth = 12f;
        public float forestGroundHalfWidth = 70f;
        public float forestGroundBehindStart = 40f;
        public int forestTreeCount = 300;
        public int forestTreeSeed = 1608;
        public float forestTreeMinRailDistance = 3f;
        public float forestClearingStart = 8f;
        public float forestClearingEnd = 48f;
        public float forestMutantSpawn1 = 300f;
        public float forestMutantSpawn2 = 520f;
        public float forestMutantSpawn3 = 650f;
        public float forestMutantSpawn4 = 760f;

        [Header("Метро")]
        public float metroModuleLength = 10f;
        public float metroStationStart = 160f;
        public float metroStationLength = 100f;
        public float metroAmbushStart = 260f;
        public float metroAmbushLength = 120f;
        public float metroDarkHourStop = 385f;
        public float metroLoopStart = 400f;
        public float metroLoopLength = 60f;

        [Header("База")]
        public float baseHangarLength = 40f;
        [Tooltip("Где путь выходит из тоннеля на поверхность, м от начала базового пути")]
        public float basePortalDistance = 14f;
        [Tooltip("За сколько метров до начала двора базы (BaseHangarStart) стоят ворота")]
        public float baseGateOffset = 8f;

        [Header("Сцены локаций")]
        public string forestScene = "Forest";
        public string metroScene = "Metro";
        public string baseScene = "Base";

        [Header("Стриминг")]
        [Tooltip("За сколько метров до конца текущего пути начинать грузить следующую локацию")]
        [Min(0f)] public float streamPreloadDistance = 150f;
        [Tooltip("Через сколько метров после перехода выгружать предыдущую локацию")]
        [Min(0f)] public float streamUnloadDistance = 100f;

        public const int LocationCount = 3;

        public float TotalLength => forest.length + metro.length + baseTrack.length;

        public TrackSegment GetSegment(int index) => index switch
        {
            0 => forest,
            1 => metro,
            _ => baseTrack
        };

        public string GetSceneName(int index) => index switch
        {
            0 => forestScene,
            1 => metroScene,
            _ => baseScene
        };

        public int IndexOfScene(string sceneName)
        {
            for (var i = 0; i < LocationCount; i++)
            {
                if (GetSceneName(i) == sceneName)
                    return i;
            }

            return -1;
        }

        public float GetSegmentOffset(int index)
        {
            var offset = 0f;
            for (var i = 0; i < index && i < LocationCount; i++)
                offset += GetSegment(i).length;
            return offset;
        }

        public int Locate(float globalDistance, out float localDistance)
        {
            var offset = 0f;
            for (var i = 0; i < LocationCount; i++)
            {
                var length = GetSegment(i).length;
                if (globalDistance < offset + length || i == LocationCount - 1)
                {
                    localDistance = Mathf.Max(0f, globalDistance - offset);
                    return i;
                }

                offset += length;
            }

            localDistance = 0f;
            return 0;
        }

        public float ForestBridgeStart => forestBridgeCenter - forestBridgeLength * 0.5f;
        public float ForestBridgeEnd => forestBridgeCenter + forestBridgeLength * 0.5f;
        public float MetroStationEnd => metroStationStart + metroStationLength;
        public float MetroAmbushEnd => metroAmbushStart + metroAmbushLength;
        public float MetroLoopEnd => metroLoopStart + metroLoopLength;
        public float BaseHangarStart => baseTrack.length - (baseHangarLength - 2f);
        public float BaseGateDistance => BaseHangarStart - baseGateOffset;

        public IEnumerable<TrackSegment> Segments
        {
            get
            {
                yield return forest;
                yield return metro;
                yield return baseTrack;
            }
        }

        private void OnEnable() => Recalculate();

        private void OnValidate() => Recalculate();

        public void Recalculate()
        {
            var position = origin;
            var yaw = originYaw;
            foreach (var segment in Segments)
            {
                if (segment == null)
                    continue;

                segment.start = position;
                segment.startYaw = yaw;
                segment.length = 0f;
                foreach (var leg in segment.legs)
                {
                    var pose = EvaluateLeg(position, yaw, leg, leg.length);
                    position = pose.position;
                    yaw = pose.yaw;
                    segment.length += leg.length;
                }

                segment.end = position;
                segment.endYaw = yaw;
            }
        }

        public TrackPose Evaluate(TrackSegment segment, float distance)
        {
            var position = segment.start;
            var yaw = segment.startYaw;

            if (distance < 0f)
                return Straight(position, yaw, distance);

            var remaining = distance;
            foreach (var leg in segment.legs)
            {
                if (remaining <= leg.length)
                    return EvaluateLeg(position, yaw, leg, remaining);

                var end = EvaluateLeg(position, yaw, leg, leg.length);
                position = end.position;
                yaw = end.yaw;
                remaining -= leg.length;
            }

            return Straight(position, yaw, remaining);
        }

        public float Project(TrackSegment segment, Vector3 world, out float lateral, float hint = float.NaN, float window = float.PositiveInfinity)
        {
            var from = -60f;
            var to = segment.length + 60f;
            if (!float.IsNaN(hint) && !float.IsInfinity(window))
            {
                from = Mathf.Max(from, hint - window);
                to = Mathf.Min(to, hint + window);
            }

            var best = float.MaxValue;
            var s = float.IsNaN(hint) ? 0f : Mathf.Clamp(hint, from, to);
            var step = Mathf.Clamp((to - from) / 40f, 1f, 8f);
            for (var t = from; t <= to; t += step)
            {
                var p = Evaluate(segment, t).position;
                var d = (p.x - world.x) * (p.x - world.x) + (p.z - world.z) * (p.z - world.z);
                if (d < best)
                {
                    best = d;
                    s = t;
                }
            }

            for (var i = 0; i < 3; i++)
            {
                var pose = Evaluate(segment, s);
                s = Mathf.Clamp(s + Vector3.Dot(world - pose.position, pose.FlatForward), from, to);
            }

            var final = Evaluate(segment, s);
            lateral = Vector3.Dot(world - final.position, final.Right);
            return s;
        }

        public float ProjectGlobal(int index, Vector3 world, out float lateral, float hintGlobal = float.NaN, float window = float.PositiveInfinity)
        {
            var offset = GetSegmentOffset(index);
            var hint = float.IsNaN(hintGlobal) ? float.NaN : hintGlobal - offset;
            return offset + Project(GetSegment(index), world, out lateral, hint, window);
        }

        public TrackPose EvaluateGlobal(float globalDistance)
        {
            var index = Locate(globalDistance, out var local);
            return Evaluate(GetSegment(index), local);
        }

        public bool IsStraightAndFlat(TrackSegment segment, float from, float to)
        {
            var a = Evaluate(segment, from);
            var b = Evaluate(segment, to);
            var expected = a.position + a.FlatForward * (to - from);
            return Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) < 0.01f
                   && Mathf.Abs(a.grade) < 1e-4f
                   && Mathf.Abs(b.grade) < 1e-4f
                   && (expected - b.position).sqrMagnitude < 1e-4f;
        }

        private static TrackPose Straight(Vector3 position, float yaw, float distance)
        {
            var forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return new TrackPose
            {
                position = position + forward * distance,
                forward = forward,
                yaw = yaw,
                grade = 0f
            };
        }

        private static TrackPose EvaluateLeg(Vector3 start, float startYaw, TrackLeg leg, float distance)
        {
            if (leg.length <= 0f)
                return Straight(start, startYaw, 0f);

            var u = Mathf.Clamp01(distance / leg.length);
            var heading0 = startYaw * Mathf.Deg2Rad;
            var curvature = leg.turn * Mathf.Deg2Rad / leg.length;
            var heading = heading0 + curvature * distance;

            float dx;
            float dz;
            if (Mathf.Abs(curvature) < 1e-7f)
            {
                dx = Mathf.Sin(heading0) * distance;
                dz = Mathf.Cos(heading0) * distance;
            }
            else
            {
                dx = (Mathf.Cos(heading0) - Mathf.Cos(heading)) / curvature;
                dz = (Mathf.Sin(heading) - Mathf.Sin(heading0)) / curvature;
            }

            var dy = leg.rise * u * u * (3f - 2f * u);
            var grade = leg.rise * 6f * u * (1f - u) / leg.length;

            return new TrackPose
            {
                position = start + new Vector3(dx, dy, dz),
                forward = new Vector3(Mathf.Sin(heading), grade, Mathf.Cos(heading)).normalized,
                yaw = startYaw + leg.turn * u,
                grade = grade
            };
        }
    }
}
