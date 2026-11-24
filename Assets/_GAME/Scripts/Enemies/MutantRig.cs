using System;
using UnityEngine;

namespace Vesper.Enemies
{
    public class MutantRig : MonoBehaviour
    {
        [Serializable]
        public struct Limb
        {
            public Transform upper;
            public Transform lower;
            public Transform end;
        }

        [Header("Кости")]
        [SerializeField] private Transform hips;
        [SerializeField] private Transform spine;
        [SerializeField] private Transform neck;
        [SerializeField] private Transform head;
        [SerializeField] private Transform jaw;
        [SerializeField] private Limb armLeft;
        [SerializeField] private Limb armRight;
        [SerializeField] private Limb legLeft;
        [SerializeField] private Limb legRight;

        [Header("Шаг")]
        [Tooltip("Метров на полный цикл (два шага)")]
        [SerializeField, Min(0.3f)] private float stride = 2.6f;
        [SerializeField, Min(0.1f)] private float fullSpeed = 8f;
        [SerializeField, Min(1f)] private float blend = 9f;

        private Vector3 hipsRest;
        private bool ready;
        private float phase;
        private float seed;
        private float run;
        private float crouch;
        private float attack;
        private float leap;
        private float cling;
        private float dead;
        private float jawOpen;
        private float flinch;
        private Vector2 flinchDirection;
        private float lastSine;

        public event Action<float> Stepped;

        public int Steps { get; private set; }
        public float Motion { get; private set; }
        public float Flinch => flinch;
        public Transform Head => head;

        public void Setup(Transform hipsBone, Transform spineBone, Transform neckBone, Transform headBone, Transform jawBone, Limb leftArm, Limb rightArm, Limb leftLeg, Limb rightLeg)
        {
            hips = hipsBone;
            spine = spineBone;
            neck = neckBone;
            head = headBone;
            jaw = jawBone;
            armLeft = leftArm;
            armRight = rightArm;
            legLeft = leftLeg;
            legRight = rightLeg;
        }

        private void Awake()
        {
            ready = hips != null && spine != null && neck != null && head != null && jaw != null
                    && armLeft.lower != null && armRight.lower != null && legLeft.lower != null && legRight.lower != null;
            if (ready)
                hipsRest = hips.localPosition;
        }

        public void ResetPose()
        {
            seed = UnityEngine.Random.value * 100f;
            phase = UnityEngine.Random.value * Mathf.PI * 2f;
            run = 0f;
            crouch = 0f;
            attack = 0f;
            leap = 0f;
            cling = 0f;
            dead = 0f;
            jawOpen = 0f;
            flinch = 0f;
            Steps = 0;
            Motion = 0f;
        }

        public void Hit(Vector3 worldDirection, float strength)
        {
            var local = transform.InverseTransformDirection(worldDirection);
            flinchDirection = new Vector2(local.x, local.z).normalized;
            flinch = Mathf.Clamp01(Mathf.Max(flinch, Mathf.Lerp(0.5f, 1f, strength)));
        }

        public void OpenJaw(float amount) => jawOpen = Mathf.Max(jawOpen, Mathf.Clamp01(amount));

        public void Animate(Mutant.State state, float speed, float attackPhase, bool hiding, float dt)
        {
            if (!ready || dt <= 0f)
                return;

            var k = 1f - Mathf.Exp(-blend * dt);
            var isDead = state == Mutant.State.Dead;
            run = Mathf.Lerp(run, isDead ? 0f : Mathf.Clamp01(speed / fullSpeed), k);
            crouch = Mathf.Lerp(crouch, state == Mutant.State.Idle && hiding ? 1f : 0f, k * 0.5f);
            attack = Mathf.Lerp(attack, state == Mutant.State.Attack ? 1f : 0f, k);
            leap = Mathf.Lerp(leap, state == Mutant.State.Leap ? 1f : 0f, k * 1.5f);
            cling = Mathf.Lerp(cling, state == Mutant.State.Cling ? 1f : 0f, k);
            dead = Mathf.MoveTowards(dead, isDead ? 1f : 0f, dt * (isDead ? 2.2f : 10f));
            jawOpen = Mathf.MoveTowards(jawOpen, 0f, dt * 1.8f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 3.5f);

            if (!isDead)
                phase += speed / stride * Mathf.PI * 2f * dt;
            var sine = Mathf.Sin(phase);
            if (run > 0.05f && Mathf.Sign(sine) != Mathf.Sign(lastSine))
            {
                Steps++;
                Stepped?.Invoke(run);
            }

            lastSine = sine;
            Pose(attackPhase);
            Motion = Mathf.Abs(Mathf.DeltaAngle(0f, legLeft.upper.localEulerAngles.x));
        }

        private void Pose(float attackPhase)
        {
            var t = Time.time + seed;
            var breath = Mathf.Sin(t * 2.1f) * (1f - run) * (1f - dead);
            var sine = Mathf.Sin(phase);
            var alive = 1f - dead;
            var ground = 1f - Mathf.Max(leap, cling);

            var bob = Mathf.Abs(Mathf.Cos(phase)) * 0.09f * run * ground;
            hips.localPosition = hipsRest + new Vector3(0f, bob - crouch * 0.32f - dead * 0.1f + breath * 0.01f, 0f);
            hips.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 10f, run) - leap * 25f, sine * 9f * run * ground, Mathf.Cos(phase) * 4f * run * ground);

            var slash = attackPhase < 0.55f ? Mathf.SmoothStep(0f, 1f, attackPhase / 0.55f) : Mathf.SmoothStep(1f, -0.6f, (attackPhase - 0.55f) / 0.45f);
            slash *= Mathf.Max(attack, cling);
            var flinchPitch = -flinchDirection.y * flinch * 28f;
            var flinchRoll = -flinchDirection.x * flinch * 22f;
            spine.localRotation = Quaternion.Euler(crouch * 18f + breath * 2f - slash * 14f + dead * 24f + flinchPitch + leap * 20f, -sine * 12f * run * ground, flinchRoll + dead * 9f);

            var scan = Mathf.Sin(t * 0.7f) * 22f * (1f - run) * alive * (1f - attack);
            neck.localRotation = Quaternion.Euler(-crouch * 14f - run * 6f + dead * 35f + flinchPitch * 0.4f, scan * 0.5f, flinchRoll * 0.5f);
            head.localRotation = Quaternion.Euler(-run * 6f + dead * 20f, scan * 0.6f + Mathf.PerlinNoise(t * 3f, seed) * 8f * alive, dead * 25f);
            jaw.localRotation = Quaternion.Euler(Mathf.Max(jawOpen, Mathf.Max(attack * 0.6f, Mathf.Max(leap, dead * 0.7f))) * 32f + breath * 2f, 0f, 0f);

            Arm(armLeft, 1f, sine, slash);
            Arm(armRight, -1f, -sine, slash * 0.85f);
            Leg(legLeft, -sine, Mathf.Cos(phase));
            Leg(legRight, sine, -Mathf.Cos(phase));
        }

        private void Arm(Limb arm, float side, float swing, float slash)
        {
            var ground = 1f - Mathf.Max(leap, cling);
            var upper = swing * 48f * run * ground - slash * 85f - leap * 95f - cling * 100f + crouch * 12f + dead * 30f;
            var spread = side * (crouch * 14f + leap * 18f + dead * 35f);
            arm.upper.localRotation = Quaternion.Euler(upper, 0f, -spread);
            arm.lower.localRotation = Quaternion.Euler(-Mathf.Max(0f, swing) * 35f * run * ground - Mathf.Max(0f, slash) * 25f + leap * 25f + cling * 30f - dead * 15f, 0f, 0f);
            if (arm.end != null)
                arm.end.localRotation = Quaternion.Euler(slash * 30f + cling * 35f, 0f, 0f);
        }

        private void Leg(Limb leg, float swing, float lift)
        {
            var ground = 1f - Mathf.Max(leap, cling);
            var upper = -swing * 46f * run * ground - crouch * 42f + leap * 35f + cling * 18f - dead * 20f;
            var bend = Mathf.Max(0f, lift) * 58f * run * ground + crouch * 70f + leap * 45f + cling * 40f + dead * 30f;
            leg.upper.localRotation = Quaternion.Euler(upper, 0f, 0f);
            leg.lower.localRotation = Quaternion.Euler(bend, 0f, 0f);
            if (leg.end != null)
                leg.end.localRotation = Quaternion.Euler(-(upper + bend) * 0.55f * ground, 0f, 0f);
        }
    }
}
