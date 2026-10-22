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

        [Serializable]
        public struct RoughZone
        {
            public string name;
            [Tooltip("Начало, глобальная дистанция, м")] public float from;
            [Tooltip("Конец, глобальная дистанция, м")] public float to;
            [Tooltip("Сила неровностей 0–1 (1 — разбитый старый путь)")] [Range(0f, 1f)] public float strength;
            [Tooltip("Плавный вход и выход, м. 0 — общий «Плавность зон»")] [Min(0f)] public float fade;

            public RoughZone(string name, float from, float to, float strength, float fade = 0f)
            {
                this.name = name;
                this.from = from;
                this.to = to;
                this.strength = strength;
                this.fade = fade;
            }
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
                new TrackLeg(120f, -12f, -2.5f),
                new TrackLeg(20f),
                new TrackLeg(60f),
                new TrackLeg(40f)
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
        [Tooltip("Сколько метров перед петлёй выглядят как её конец — чтобы при взгляде назад в момент переноса не было шва")]
        [Min(0f)] public float metroLoopGuardBehind = 20f;
        [Tooltip("Сколько метров после петли выглядят как её начало — взгляд вперёд в момент переноса")]
        [Min(0f)] public float metroLoopGuardAhead = 40f;

        [Header("База")]
        public float baseHangarLength = 40f;
        [Tooltip("Где путь выходит из тоннеля на поверхность, м от начала базового пути")]
        public float basePortalDistance = 14f;
        [Tooltip("За сколько метров до начала двора базы (BaseHangarStart) стоят ворота")]
        public float baseGateOffset = 8f;

        [Header("Неровности пути (для платформы)")]
        public bool trackRoughness = true;
        [Tooltip("Сила неровностей там, где путь в порядке (0–1)")]
        [Range(0f, 1f)] public float roughCalm = 0.3f;
        [Tooltip("Просадки и горбы при силе 1, м (±)")]
        [Min(0f)] public float roughDip = 0.07f;
        [Tooltip("Перекос — разница высот левого и правого рельса при силе 1, м (±)")]
        [Min(0f)] public float roughCant = 0.06f;
        [Tooltip("Просадка на стыке рельсов при силе 1, м")]
        [Min(0f)] public float roughJoint = 0.018f;
        [Tooltip("Плавность зон по умолчанию, м")]
        [Min(0f)] public float roughFade = 15f;
        public int roughSeed = 1977;
        [Tooltip("Зоны применяются по порядку: каждая плавно подмешивает свою силу. Пусто — заполнится по умолчанию.")]
        public List<RoughZone> roughZones = new List<RoughZone>();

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
        public const float RailGauge = 1.58f;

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

        public int IndexOf(TrackSegment segment)
        {
            for (var i = 0; i < LocationCount; i++)
            {
                if (GetSegment(i) == segment)
                    return i;
            }

            return -1;
        }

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
        public float MetroLoopZoneStart => Mathf.Max(0f, metroLoopStart - metroLoopGuardBehind);
        public float MetroLoopZoneEnd => Mathf.Max(MetroLoopEnd, Mathf.Min(metro.length, MetroLoopEnd + metroLoopGuardAhead));
        public bool InMetroLoopZone(float metroDistance) => metroDistance >= MetroLoopZoneStart && metroDistance < MetroLoopZoneEnd;

        // Где внутри модуля петли окажется точка зоны: всё, что в зоне, повторяется с периодом metroLoopLength.
        public float MetroLoopPhase(float metroDistance) => Mathf.Repeat(metroDistance - metroLoopStart, Mathf.Max(1f, metroLoopLength));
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

        private void OnEnable()
        {
            Recalculate();
            EnsureRoughZones();
        }

        private void OnValidate()
        {
            Recalculate();
            EnsureRoughZones();
        }

        private void EnsureRoughZones()
        {
            if (roughZones == null || roughZones.Count == 0)
                roughZones = DefaultRoughZones();
        }

        [ContextMenu("Сбросить зоны неровностей")]
        private void ResetRoughZones()
        {
            Recalculate();
            roughZones = DefaultRoughZones();
        }

        public List<RoughZone> DefaultRoughZones()
        {
            var metroOffset = forest.length;
            var baseOffset = forest.length + metro.length;
            return new List<RoughZone>
            {
                // ForestFeatures.SwampStart … SwampEnd (160–236 м) с запасом
                new RoughZone("Болотная насыпь", 150f, 246f, 1f),
                new RoughZone("Подход к мосту", ForestBridgeStart - 45f, ForestBridgeStart - 1f, 0.9f, 10f),
                new RoughZone("Мост", ForestBridgeStart + 1f, ForestBridgeEnd - 1f, 0.12f, 4f),
                new RoughZone("Съезд с моста", ForestBridgeEnd + 1f, ForestBridgeEnd + 22f, 0.65f, 6f),
                new RoughZone("Станция", metroOffset + metroStationStart, metroOffset + MetroStationEnd, 0.15f, 10f),
                new RoughZone("Подъём к базе", baseOffset + basePortalDistance + 4f, baseOffset + baseTrack.length - 30f, 0.85f),
                new RoughZone("Разбитый конец пути", baseOffset + baseTrack.length - 30f, baseOffset + baseTrack.length + 5f, 1f, 10f)
            };
        }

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

        // Сила неровностей 0–1 в точке пути. В зоне петли метро всегда 0, чтобы повтор модуля был без шва.
        public float Roughness(float globalDistance)
        {
            if (!trackRoughness)
                return 0f;

            var strength = roughCalm;
            if (roughZones != null)
            {
                foreach (var zone in roughZones)
                    strength = Mathf.Lerp(strength, zone.strength, ZoneWeight(globalDistance, zone.from, zone.to, zone.fade > 0f ? zone.fade : roughFade));
            }

            var metroOffset = forest.length;
            var loop = ZoneWeight(globalDistance, metroOffset + MetroLoopZoneStart, metroOffset + MetroLoopZoneEnd, 10f);
            return Mathf.Clamp01(strength) * (1f - loop);
        }

        // Высота верха левого и правого рельса относительно идеального пути, м (+ вверх).
        public void RailHeights(float globalDistance, out float left, out float right)
        {
            var k = Roughness(globalDistance);
            if (k <= 0f)
            {
                left = 0f;
                right = 0f;
                return;
            }

            var d = globalDistance;
            // Длинные волны (7–11 м) дают основной плавный наклон, короткие (3–5 м) — мелкую дрожь.
            var dip = (Noise(d / 7.3f, 11.3f) * 0.8f + Noise(d / 3.4f, 37.1f) * 0.2f) * roughDip;
            var cant = (Noise(d / 11f, 71.7f) * 0.8f + Noise(d / 4.6f, 93.9f) * 0.2f) * roughCant;
            JointDips(d, out var jointLeft, out var jointRight);
            left = k * (dip + cant * 0.5f - jointLeft);
            right = k * (dip - cant * 0.5f - jointRight);
        }

        // Путь в точке: тангаж и крен самих рельсов.
        public TrackTilt SampleTrack(float globalDistance)
        {
            const float half = 0.25f;
            RailHeights(globalDistance, out var left, out var right);
            RailHeights(globalDistance - half, out var l0, out var r0);
            RailHeights(globalDistance + half, out var l1, out var r1);
            var grade = Mathf.Atan(EvaluateGlobal(globalDistance).grade) * Mathf.Rad2Deg;
            var bump = Mathf.Atan2((l1 + r1 - l0 - r0) * 0.5f, half * 2f) * Mathf.Rad2Deg;
            return new TrackTilt
            {
                gradePitch = grade,
                bumpPitch = bump,
                pitch = grade + bump,
                roll = Mathf.Atan2(left - right, RailGauge) * Mathf.Rad2Deg,
                heave = (left + right) * 0.5f,
                roughness = Roughness(globalDistance)
            };
        }

        // Тележка с двумя осями на ±halfWheelbase от центра: так дрезина «ложится» на неровности.
        public TrackTilt SampleVehicle(float globalDistance, float halfWheelbase)
        {
            halfWheelbase = Mathf.Max(0.05f, halfWheelbase);
            RailHeights(globalDistance + halfWheelbase, out var frontLeft, out var frontRight);
            RailHeights(globalDistance - halfWheelbase, out var rearLeft, out var rearRight);
            var front = (frontLeft + frontRight) * 0.5f;
            var rear = (rearLeft + rearRight) * 0.5f;
            var grade = Mathf.Atan(EvaluateGlobal(globalDistance).grade) * Mathf.Rad2Deg;
            var bump = Mathf.Atan2(front - rear, halfWheelbase * 2f) * Mathf.Rad2Deg;
            return new TrackTilt
            {
                gradePitch = grade,
                bumpPitch = bump,
                pitch = grade + bump,
                roll = Mathf.Atan2((frontLeft - frontRight + rearLeft - rearRight) * 0.5f, RailGauge) * Mathf.Rad2Deg,
                heave = (front + rear) * 0.5f,
                roughness = Roughness(globalDistance)
            };
        }

        private float Noise(float x, float salt) => (Mathf.PerlinNoise(x + roughSeed * 0.618f, salt + roughSeed * 0.137f) - 0.5f) * 2f;

        private void JointDips(float d, out float left, out float right)
        {
            const float spacing = 12.5f;
            const float width = 0.6f;
            var joint = Mathf.Round(d / spacing) * spacing;
            var x = (d - joint) / width;
            var shape = Mathf.Exp(-x * x);
            var seed = Mathf.RoundToInt(joint / spacing) * 7919 + roughSeed * 104729;
            left = roughJoint * shape * (0.55f + 0.45f * Hash01(seed));
            right = roughJoint * shape * (0.55f + 0.45f * Hash01(seed + 1));
        }

        private static float Hash01(int value)
        {
            unchecked
            {
                var h = (uint)value * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xffff) / 65535f;
            }
        }

        private static float ZoneWeight(float d, float from, float to, float fade)
        {
            var outside = Mathf.Max(from - d, d - to, 0f);
            if (outside <= 0f)
                return 1f;
            if (fade <= 0f)
                return 0f;
            var t = Mathf.Clamp01(1f - outside / fade);
            return t * t * (3f - 2f * t);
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
