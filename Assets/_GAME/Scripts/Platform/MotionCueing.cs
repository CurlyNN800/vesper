using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Platform
{
    [Serializable]
    public class MotionCueing
    {
        public enum Term
        {
            Surge,
            Curve,
            Track,
            MutantHit,
            Turret,
            PlayerHit
        }

        public const int TermCount = 6;
        private const float HalfWheelbase = 0.8f;
        private const float FullSpeed = 8f;
        private const float StandSpeed = 0.05f;

        [Header("Общее")]
        [Tooltip("Общий множитель всех слагаемых. Сверху умножается на интенсивность из меню")]
        [Range(0f, 2f)] public float master = 1f;
        [Tooltip("Предел суммы всех слагаемых, градусы")]
        [Range(0f, 10f)] public float totalLimit = 6f;
        [Tooltip("За сколько секунд слагаемые плавно включаются и выключаются")]
        [Min(0.05f)] public float fadeSeconds = 0.5f;

        [Header("Продольное ускорение → тангаж")]
        [Range(0f, 3f)] public float surge = 1f;
        [Tooltip("Градусов на 1 м/с²")]
        [Range(0f, 4f)] public float surgeGain = 1.6f;
        [Range(0f, 8f)] public float surgeLimit = 4f;
        [Tooltip("Сглаживание ускорения, с")]
        [Min(0.02f)] public float surgeSmooth = 0.35f;
        [Tooltip("Затухание при долгом ускорении одного знака (washout), с")]
        [Min(0.2f)] public float surgeWashout = 3f;
        [Tooltip("Какая доля остаётся после затухания")]
        [Range(0f, 1f)] public float surgeFloor = 0.35f;

        [Header("Кривизна × скорость² → крен")]
        [Range(0f, 3f)] public float curve = 1f;
        [Tooltip("Градусов на 1 м/с² бокового ускорения")]
        [Range(0f, 30f)] public float curveGain = 10f;
        [Range(0f, 8f)] public float curveLimit = 4f;
        [Min(0.02f)] public float curveSmooth = 0.6f;

        [Header("Стыки, неровности, стрелки")]
        [Range(0f, 3f)] public float track = 1f;
        [Tooltip("Расстояние между стыками, м (как в LevelLayout)")]
        [Min(1f)] public float jointSpacing = 12.5f;
        [Range(0f, 3f)] public float jointPitch = 0.55f;
        [Range(0f, 3f)] public float roughAmplitude = 0.35f;
        [Tooltip("Длина неровности, м: частота = скорость / длина")]
        [Min(0.2f)] public float roughLength = 2.2f;
        [Tooltip("Дистанции стрелок по общему пути, м")]
        public float[] switches = { 960f, 1060f };
        [Range(0f, 3f)] public float switchRoll = 0.9f;

        [Header("Удары и выстрелы")]
        [Range(0f, 3f)] public float mutantHit = 1f;
        [Range(0f, 6f)] public float mutantHitDegrees = 1.8f;
        [Range(0f, 3f)] public float turret = 1f;
        [Range(0f, 2f)] public float turretDegrees = 0.3f;
        [Range(0f, 3f)] public float playerHit = 1f;
        [Range(0f, 6f)] public float playerHitDegrees = 1.5f;

        [Header("Форма рывка")]
        [Min(0.01f)] public float joltAttack = 0.05f;
        [Min(0.02f)] public float joltDecay = 0.18f;

        private struct Jolt
        {
            public Term term;
            public Vector2 amplitude;
            public float age;
            public float decay;
        }

        private readonly List<Jolt> jolts = new List<Jolt>();
        private readonly Vector2[] values = new Vector2[TermCount];
        private readonly float[] peaks = new float[TermCount];
        private readonly int[] counts = new int[TermCount];
        private float lastSpeed = float.NaN;
        private float lastDistance = float.NaN;
        private float accel;
        private float envelope = 1f;
        private float accelSign;
        private float lateral;
        private float weight;

        public Vector2 Sum { get; private set; }
        public float Acceleration => accel;
        public float LateralAcceleration => lateral;
        public float PeakSum { get; private set; }

        public Vector2 ValueOf(Term term) => values[(int)term];
        public float PeakOf(Term term) => peaks[(int)term];
        public int CountOf(Term term) => counts[(int)term];

        public void ResetPeaks()
        {
            Array.Clear(peaks, 0, peaks.Length);
            Array.Clear(counts, 0, counts.Length);
            PeakSum = 0f;
        }

        public void Forget()
        {
            lastSpeed = float.NaN;
            lastDistance = float.NaN;
            accel = 0f;
            accelSign = 0f;
            lateral = 0f;
            envelope = 1f;
            jolts.Clear();
        }

        public float Multiplier(Term term) => term switch
        {
            Term.Surge => surge,
            Term.Curve => curve,
            Term.Track => track,
            Term.MutantHit => mutantHit,
            Term.Turret => turret,
            _ => playerHit
        };

        public void Kick(Term term, Vector2 direction, float degrees)
        {
            if (direction.sqrMagnitude > 1e-6f)
                Add(term, direction.normalized * degrees, joltDecay);
        }

        private void Add(Term term, Vector2 amplitude, float decay)
        {
            if (amplitude.sqrMagnitude < 1e-8f)
                return;
            counts[(int)term]++;
            if (jolts.Count >= 24)
                jolts.RemoveAt(0);
            jolts.Add(new Jolt { term = term, amplitude = amplitude, decay = decay });
        }

        public Vector2 Step(float dt, bool active, float distance, float speed, float curvature, float roughness, float intensity)
        {
            weight = Mathf.MoveTowards(weight, active ? 1f : 0f, dt / fadeSeconds);
            Array.Clear(values, 0, values.Length);
            if (!active && weight <= 0f)
            {
                Forget();
                Sum = Vector2.zero;
                return Sum;
            }

            var first = float.IsNaN(lastDistance);
            var jumped = first || Mathf.Abs(distance - lastDistance) > 2f + Mathf.Abs(speed) * dt * 3f;
            var snapped = jumped || Mathf.Abs(speed - lastSpeed) > 0.6f + 8f * dt;
            if (dt > 1e-5f)
            {
                var raw = snapped ? 0f : Mathf.Clamp((speed - lastSpeed) / dt, -6f, 6f);
                accel = Mathf.Lerp(accel, raw, 1f - Mathf.Exp(-dt / surgeSmooth));
                lateral = Mathf.Lerp(lateral, Mathf.Clamp(curvature * speed * speed, -6f, 6f), 1f - Mathf.Exp(-dt / curveSmooth));
            }

            StepSurge(dt);
            values[(int)Term.Curve] = new Vector2(0f, Mathf.Clamp(lateral * curveGain, -curveLimit, curveLimit));
            if (active && !jumped)
                StepTrack(distance, speed, roughness);
            StepJolts(dt);

            lastSpeed = speed;
            lastDistance = distance;

            var sum = Vector2.zero;
            var scale = master * intensity * weight;
            for (var i = 0; i < TermCount; i++)
            {
                values[i] *= Multiplier((Term)i) * scale;
                peaks[i] = Mathf.Max(peaks[i], values[i].magnitude);
                sum += values[i];
            }

            Sum = Vector2.ClampMagnitude(sum, totalLimit);
            PeakSum = Mathf.Max(PeakSum, Sum.magnitude);
            return Sum;
        }

        private void StepSurge(float dt)
        {
            var sign = Mathf.Abs(accel) < 0.08f ? 0f : Mathf.Sign(accel);
            envelope = sign == 0f || sign != accelSign
                ? Mathf.MoveTowards(envelope, 1f, dt * 2f)
                : Mathf.Lerp(envelope, surgeFloor, 1f - Mathf.Exp(-dt / surgeWashout));
            accelSign = sign;
            values[(int)Term.Surge] = new Vector2(Mathf.Clamp(accel * surgeGain * envelope, -surgeLimit, surgeLimit), 0f);
        }

        private void StepTrack(float distance, float speed, float roughness)
        {
            var v = Mathf.Abs(speed);
            if (v < StandSpeed)
                return;
            var force = Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(v / FullSpeed));
            var decay = Mathf.Lerp(joltDecay, joltDecay * 0.6f, Mathf.Clamp01(v / (FullSpeed * 2f)));
            if (Crossed(distance + HalfWheelbase, lastDistance + HalfWheelbase))
                Add(Term.Track, new Vector2(jointPitch * force, 0f), decay);
            if (Crossed(distance - HalfWheelbase, lastDistance - HalfWheelbase))
                Add(Term.Track, new Vector2(-jointPitch * 0.8f * force, 0f), decay);
            if (switches != null)
            {
                foreach (var at in switches)
                {
                    if (Passed(distance + HalfWheelbase, lastDistance + HalfWheelbase, at))
                        Add(Term.Track, new Vector2(jointPitch * 0.8f * force, switchRoll * force), decay * 1.3f);
                    if (Passed(distance - HalfWheelbase, lastDistance - HalfWheelbase, at))
                        Add(Term.Track, new Vector2(-jointPitch * 0.6f * force, -switchRoll * force), decay * 1.3f);
                }
            }

            var x = distance / roughLength;
            var amplitude = roughAmplitude * roughness * force;
            values[(int)Term.Track] += new Vector2(Mathf.PerlinNoise(x, 5.1f) - 0.5f, Mathf.PerlinNoise(x, 9.7f) - 0.5f) * (2f * amplitude);
        }

        private bool Crossed(float now, float before) => Mathf.FloorToInt(now / jointSpacing) != Mathf.FloorToInt(before / jointSpacing);

        private static bool Passed(float now, float before, float at) => (before < at && now >= at) || (before > at && now <= at);

        private void StepJolts(float dt)
        {
            for (var i = jolts.Count - 1; i >= 0; i--)
            {
                var j = jolts[i];
                j.age += dt;
                if (j.age > joltAttack + j.decay * 5f)
                {
                    jolts.RemoveAt(i);
                    continue;
                }

                var shape = j.age < joltAttack ? j.age / joltAttack : Mathf.Exp(-(j.age - joltAttack) / j.decay);
                values[(int)j.term] += j.amplitude * shape;
                jolts[i] = j;
            }
        }
    }
}
