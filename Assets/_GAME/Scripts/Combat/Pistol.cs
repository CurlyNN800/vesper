using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.Audio;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Level;

namespace Vesper.Combat
{
    public struct PistolShot
    {
        public Vector3 origin;
        public Vector3 direction;
        public Vector3 end;
        public Collider hit;
        public bool damaged;
        public GloveHand hand;
    }

    public class Pistol : MonoBehaviour
    {
        public const string MuzzleName = "Muzzle";

        [Header("Узлы")]
        [SerializeField] private Transform muzzle;
        [SerializeField] private Light flashLight;
        [SerializeField] private Renderer flashGlow;
        [SerializeField] private Renderer impactGlow;

        [Header("Стрельба")]
        [SerializeField, Min(0f)] private float damage = 35f;
        [SerializeField, Min(1f)] private float range = 60f;
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField, Min(0.05f)] private float cooldown = 0.3f;

        [Header("Эффекты")]
        [SerializeField, Min(0.01f)] private float flashTime = 0.05f;
        [SerializeField, Min(0.01f)] private float impactTime = 0.12f;
        [Tooltip("Рывок капсулы от выстрела, градусы")]
        [SerializeField, Range(0f, 3f)] private float kickDegrees = 0.8f;
        [SerializeField, Min(0.05f)] private float kickDuration = 0.18f;

        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
        private AudioSource source;
        private AudioClip slideCycle;
        private Transform slide;
        private Vector3 slideRest;
        private Vector3 slideTravel;
        private float slideStarted = float.NegativeInfinity;
        private XRGrabInteractable grab;
        private DraisineDismount dismount;
        private float nextShot;
        private float flashUntil;
        private float impactUntil;

        public static event Action<PistolShot> PistolFired;

        public Transform Muzzle => muzzle;
        public int ShotCount { get; private set; }

        public void Setup(Transform muzzleNode, Light flash, Renderer flashRenderer, Renderer impactRenderer)
        {
            muzzle = muzzleNode;
            flashLight = flash;
            flashGlow = flashRenderer;
            impactGlow = impactRenderer;
        }

        private void Awake()
        {
            if (muzzle == null)
                muzzle = transform.Find(MuzzleName);
            source = GetComponent<AudioSource>();
            slideCycle = Resources.Load<AudioClip>("Audio/pistol_slide_cycle");
            var model = muzzle != null ? muzzle.parent.Find("ServicePistolMesh") : null;
            if (model)
            {
                foreach (var part in model.GetComponentsInChildren<Transform>(true))
                {
                    if (!part.name.EndsWith("slide_a", StringComparison.Ordinal)) continue;
                    slide = part;
                    slideRest = slide.localPosition;
                    slideTravel = slide.parent.InverseTransformVector(-muzzle.forward * .026f);
                    break;
                }
            }
            grab = GetComponent<XRGrabInteractable>();
            if (impactGlow != null)
                impactGlow.transform.SetParent(null, true);
            Show(false, false);
        }

        private void OnDestroy()
        {
            if (impactGlow != null && impactGlow.transform.parent == null)
                Destroy(impactGlow.gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => PistolFired = null;

        private void Update()
        {
            Show(Time.time < flashUntil, Time.time < impactUntil);
            if (slide)
            {
                var elapsed = Time.time - slideStarted;
                var travel = Mathf.InverseLerp(0f, .036f, elapsed) * (1f - Mathf.InverseLerp(.048f, .115f, elapsed));
                slide.localPosition = slideRest + slideTravel * travel;
            }
        }

        private void Show(bool flash, bool impact)
        {
            if (flashLight != null)
                flashLight.enabled = flash;
            if (flashGlow != null)
                flashGlow.enabled = flash;
            if (impactGlow != null)
                impactGlow.enabled = impact;
        }

        public void Fire()
        {
            if (muzzle == null || Time.time < nextShot)
                return;
            nextShot = Time.time + cooldown;
            ShotCount++;

            var origin = muzzle.position;
            var direction = muzzle.forward;
            var end = origin + direction * range;
            var normal = -direction;
            Collider hit = null;
            var count = Physics.RaycastNonAlloc(origin, direction, hitBuffer, range, hitMask, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                if (IsOwn(hitBuffer[i].collider) || hitBuffer[i].distance >= best)
                    continue;
                best = hitBuffer[i].distance;
                hit = hitBuffer[i].collider;
                end = hitBuffer[i].point;
                normal = hitBuffer[i].normal;
            }

            var damaged = false;
            if (hit != null)
            {
                var target = hit.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive)
                {
                    target.TakeDamage(damage, end, direction);
                    damaged = true;
                }

                if (impactGlow != null)
                    impactGlow.transform.position = end + normal * 0.03f;
                impactUntil = Time.time + impactTime;
            }

            flashUntil = Time.time + flashTime;
            slideStarted = Time.time;
            Show(true, hit != null);
            PlaySound();
            Kick(direction);
            PistolFired?.Invoke(new PistolShot { origin = origin, direction = direction, end = end, hit = hit, damaged = damaged, hand = Hand() });
        }

        private void PlaySound()
        {
            if (source == null)
                return;
            var clip = source.clip != null ? source.clip : AudioManager.ClipFor(AudioManager.Gunshot);
            if (clip == null)
                return;
            source.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            source.PlayOneShot(clip, AudioManager.EffectsMaster);
            if (slideCycle)
                source.PlayOneShot(slideCycle, AudioManager.EffectsMaster * .30f);
        }

        private void Kick(Vector3 direction)
        {
            var selector = WeaponSelector.Instance;
            if (kickDegrees <= 0f || selector == null)
                return;
            if (dismount == null)
                dismount = selector.GetComponent<DraisineDismount>();
            if (dismount != null && dismount.OnFoot)
                return;
            var local = selector.transform.InverseTransformDirection(direction);
            var tilt = new Vector2(local.z, -local.x);
            if (tilt.sqrMagnitude < 1e-4f)
                return;
            tilt = tilt.normalized * kickDegrees;
            CutsceneEvents.RaiseMotion("pistol", new CutsceneMotionMark { kind = CutsceneMotionKind.Jolt, pitch = tilt.x, roll = tilt.y, duration = kickDuration, strength = 1f });
        }

        private GloveHand Hand()
        {
            if (grab == null || !grab.isSelected || grab.interactorsSelecting.Count == 0)
                return GloveHand.Right;
            return HapticsOutput.HandOf(grab.interactorsSelecting[0].transform);
        }

        private bool IsOwn(Collider c)
        {
            if (c == null || c.transform.IsChildOf(transform))
                return true;
            var selector = WeaponSelector.Instance;
            if (selector != null && c.transform.IsChildOf(selector.transform))
                return true;
            return c.GetComponentInParent<XROrigin>() != null;
        }
    }
}
