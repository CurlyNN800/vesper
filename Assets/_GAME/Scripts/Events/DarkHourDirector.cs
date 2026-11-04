using System.Collections.Generic;
using UnityEngine;
using Vesper.Atmosphere;
using Vesper.Audio;
using Vesper.Combat;
using Vesper.Finale;
using Vesper.Glitch;
using Vesper.Level;
using Vesper.Visuals;

namespace Vesper.Events
{
    public class DarkHourDirector : MonoBehaviour
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [Header("Ход события")]
        [SerializeField, Range(15f, 20f)] private float duration = 18f;
        [Tooltip("Скорость дрезины на время события, м/с")]
        [SerializeField, Min(0f)] private float speedLimit = 0.8f;
        [Tooltip("За сколько секунд мигающие лампы гаснут совсем")]
        [SerializeField, Min(0.1f)] private float lampFlicker = 2.2f;
        [SerializeField, Min(0.1f)] private float lanternFlicker = 3.4f;
        [Tooltip("За сколько секунд до конца свет начинает возвращаться")]
        [SerializeField, Min(0.5f)] private float returnLead = 3f;
        [SerializeField, Min(0.1f)] private float darkenSeconds = 2.5f;
        [Tooltip("Лампы дальше этого от дрезины не трогаем, м")]
        [SerializeField, Min(1f)] private float lampRadius = 70f;
        [SerializeField, Min(1f)] private float fogMultiplier = 1.5f;

        [Header("Рёв")]
        [SerializeField] private float[] roarTimes = { 4.5f, 9f, 13.5f };
        [Tooltip("Откуда идёт рёв, в осях дрезины, м")]
        [SerializeField] private Vector3[] roarOffsets = { new Vector3(-7f, 0.5f, -5f), new Vector3(8f, 0.5f, 2f), new Vector3(-2f, 0.5f, 10f) };
        [SerializeField, Range(0.3f, 1f)] private float roarPitch = 0.62f;
        [SerializeField, Range(0f, 1f)] private float roarVolume = 1f;

        [Header("Качка дрезины")]
        [SerializeField, Range(0f, 2f)] private float swayPitch = 0.5f;
        [SerializeField, Range(0f, 2f)] private float swayRoll = 0.8f;
        [SerializeField, Min(0.05f)] private float swayFrequency = 0.9f;

        [Header("Вибрация")]
        [SerializeField, Min(0.1f)] private float tremorInterval = 1.5f;
        [SerializeField, Range(0f, 1f)] private float tremorStrength = 0.35f;

        [Header("Фонарь дрезины")]
        [SerializeField] private Color lanternColor = new Color(1f, 0.78f, 0.5f);
        [SerializeField, Min(0f)] private float lanternIntensity = 1.4f;
        [SerializeField, Min(0.5f)] private float lanternRange = 7f;

        private readonly List<Light> lamps = new List<Light>();
        private readonly List<LampFlicker> flickers = new List<LampFlicker>();
        private readonly List<GlitchHandle> lampHandles = new List<GlitchHandle>();
        private GlitchHandle lanternHandle;
        private EventDirector director;
        private ITrackProgress progress;
        private ITrackSpeedLimit limiter;
        private ITrackSway sway;
        private LevelLayout layout;
        private Transform draisine;
        private Light lantern;
        private TimeOfDayPreset previous;
        private TrackEvent current;
        private float elapsed;
        private float nextTremor;
        private int nextRoar;
        private bool lampsDark;
        private bool lanternDark;
        private bool returning;

        public static DarkHourDirector Instance { get; private set; }

        public bool Played { get; private set; }
        public bool Running => current != null;
        public int RunCount { get; private set; }
        public int RoarCount { get; private set; }
        public int LampCount => lamps.Count;
        public int LitLamps => lamps.FindAll(l => l != null && l.enabled).Count;
        public Light Lantern => lantern;
        public float Duration => duration;
        public float Elapsed => elapsed;
        public float SpeedLimit => speedLimit;

        private void Awake() => Instance = this;

        private void Start()
        {
            director = EventDirector.Instance;
            if (director == null)
            {
                enabled = false;
                return;
            }

            progress = director.Progress;
            limiter = progress as ITrackSpeedLimit;
            sway = progress as ITrackSway;
            draisine = (progress as Component)?.transform;
            var arrival = FindFirstObjectByType<BaseArrival>();
            layout = arrival != null ? arrival.Layout : null;
            director.Subscribe(TrackEventKind.DarkHour, OnEnter);
            director.Jumped += OnJumped;
            PlayerHealth.Failed += OnFailed;
            BuildLantern();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            PlayerHealth.Failed -= OnFailed;
            if (director != null)
            {
                director.Unsubscribe(TrackEventKind.DarkHour, OnEnter);
                director.Jumped -= OnJumped;
            }

            Abort();
        }

        private void BuildLantern()
        {
            var mount = draisine != null ? FindChild(draisine, "LanternMount") : null;
            if (mount == null)
            {
                Debug.LogWarning("[DarkHour] На дрезине нет LanternMount: фонаря не будет.", this);
                return;
            }

            var go = new GameObject("LanternLight");
            go.transform.SetParent(mount, false);
            lantern = go.AddComponent<Light>();
            lantern.type = LightType.Point;
            lantern.color = lanternColor;
            lantern.intensity = lanternIntensity;
            lantern.range = lanternRange;
            lantern.shadows = LightShadows.None;
            lantern.enabled = false;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == childName)
                    return t;
            }

            return null;
        }

        public void MarkPlayed() => Played = true;

        private void OnJumped(TrackEvent e)
        {
            Abort();
            if (e != null && e.kind == TrackEventKind.DarkHour)
                Played = false;
        }

        private void OnFailed(float checkpoint) => Abort();

        private void OnEnter(TrackEvent e)
        {
            if (Played || current != null)
                return;
            Played = true;
            RunCount++;
            current = e;
            elapsed = 0f;
            nextRoar = 0;
            nextTremor = 0f;
            RoarCount = 0;
            lampsDark = false;
            lanternDark = false;
            returning = false;
            limiter?.SetSpeedLimit(this, speedLimit);
            CollectLamps();
            lampHandles.Clear();
            foreach (var lamp in lamps)
                lampHandles.Add(GlitchKit.Flicker(this, lamp, null, lampFlicker + 1f));
            if (lantern != null)
            {
                lantern.enabled = true;
                lanternHandle = GlitchKit.Flicker(this, lantern, null, lanternFlicker + 1f, 9f, 0.6f);
            }

            var time = TimeOfDayController.Instance;
            if (time != null)
            {
                previous = time.Target;
                time.BlendTo(time.DeadHour, darkenSeconds);
            }

            AtmosphereApplier.SetFogMultiplier(this, fogMultiplier);
            Glitch(0.7f, 1.6f);
            DarkHourEvents.RaiseStarted(duration);
        }

        private void CollectLamps()
        {
            lamps.Clear();
            flickers.Clear();
            var center = draisine != null ? draisine.position : Vector3.zero;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Point || !light.enabled || (draisine != null && light.transform.IsChildOf(draisine)))
                    continue;
                if ((light.transform.position - center).sqrMagnitude > lampRadius * lampRadius)
                    continue;
                lamps.Add(light);
                var flicker = light.GetComponent<LampFlicker>();
                if (flicker != null)
                    flickers.Add(flicker);
            }
        }

        private void Update()
        {
            UpdateLanternZone();
            if (current == null)
                return;

            var d = progress.GlobalDistance;
            if (d < current.distance - 30f || d > current.distance + 25f)
            {
                Debug.Log("[DarkHour] Дрезина ушла с места события, глухой час прерван.", this);
                Abort();
                return;
            }

            elapsed += Time.deltaTime;
            DarkHourEvents.RaiseTick(duration - elapsed);
            UpdateLights();
            UpdateRoars();
            UpdateSway();
            UpdateTremor();
            if (elapsed >= duration)
                Finish();
        }

        private void UpdateLanternZone()
        {
            if (lantern == null || current != null || layout == null || progress == null)
                return;
            var index = layout.Locate(progress.GlobalDistance, out _);
            lantern.enabled = layout.GetSceneName(index) == "Metro";
        }

        private void UpdateLights()
        {
            if (!lampsDark && elapsed >= lampFlicker)
            {
                lampsDark = true;
                foreach (var handle in lampHandles)
                    handle.Restore();
                lampHandles.Clear();
                foreach (var lamp in lamps)
                {
                    if (lamp != null)
                        GlitchKit.LightOff(this, lamp);
                }

                foreach (var flicker in flickers)
                {
                    if (flicker != null && flicker.Glow != null)
                        GlitchKit.PropertyBlock(this, flicker.Glow, block => block.SetColor(EmissionId, Color.black));
                }
            }

            if (!lanternDark && elapsed >= lanternFlicker)
            {
                lanternDark = true;
                lanternHandle?.Restore();
                lanternHandle = null;
                if (lantern != null)
                    GlitchKit.LightOff(this, lantern);
            }

            if (!returning && elapsed >= duration - returnLead)
                BeginReturn();
        }

        private void BeginReturn()
        {
            returning = true;
            GlitchKit.RestoreAll(this);
            foreach (var lamp in lamps)
            {
                if (lamp != null)
                    GlitchKit.Flicker(this, lamp, null, returnLead * 0.6f, 10f, 0.6f);
            }

            if (lantern != null)
                GlitchKit.Flicker(this, lantern, null, returnLead * 0.4f, 10f, 0.7f);
            var time = TimeOfDayController.Instance;
            if (time != null && previous != null)
                time.BlendTo(previous, returnLead);
            AtmosphereApplier.SetFogMultiplier(this, 1f);
            Glitch(0.4f, 1.5f);
        }

        private void UpdateRoars()
        {
            if (nextRoar >= roarTimes.Length || elapsed < roarTimes[nextRoar])
                return;
            var offset = roarOffsets.Length > 0 ? roarOffsets[nextRoar % roarOffsets.Length] : Vector3.back * 6f;
            var at = draisine != null ? draisine.TransformPoint(offset) : offset;
            AudioManager.PlayAt(AudioManager.Growl, at, roarVolume, roarPitch);
            RoarCount++;
            nextRoar++;
            ControllerHaptics.Instance?.Rumble(1f);
            Glitch(0.9f, 1.2f);
        }

        private void UpdateSway()
        {
            if (sway == null)
                return;
            var envelope = Envelope();
            var t = Time.time * swayFrequency;
            sway.SetSway((Mathf.PerlinNoise(t, 3.1f) - 0.5f) * 2f * swayPitch * envelope, (Mathf.PerlinNoise(t, 7.7f) - 0.5f) * 2f * swayRoll * envelope);
        }

        private void UpdateTremor()
        {
            if (elapsed < nextTremor)
                return;
            nextTremor = elapsed + tremorInterval;
            ControllerHaptics.Instance?.Rumble(tremorStrength * Envelope());
        }

        private float Envelope()
        {
            var rise = Mathf.SmoothStep(0f, 1f, elapsed / 1.5f);
            var fall = Mathf.SmoothStep(0f, 1f, (duration - elapsed) / returnLead);
            return Mathf.Min(rise, fall);
        }

        private static void Glitch(float amount, float seconds)
        {
            if (!GraphicsQuality.Effects)
                return;
            GlitchLook.Pulse(amount, seconds);
            AudioManager.Play(AudioManager.Glitch, 0.7f, 0.85f);
        }

        private void Finish()
        {
            Release();
            Debug.Log($"[DarkHour] Свет вернулся, рёв ×{RoarCount}, ламп {lamps.Count}", this);
        }

        public void Abort()
        {
            if (current == null)
                return;
            var time = TimeOfDayController.Instance;
            if (time != null && previous != null && !returning)
                time.SetImmediate(previous);
            Release();
        }

        private void Release()
        {
            current = null;
            GlitchKit.RestoreAll(this);
            limiter?.ClearSpeedLimit(this);
            sway?.SetSway(0f, 0f);
            AtmosphereApplier.SetFogMultiplier(this, 1f);
            DarkHourEvents.RaiseEnded();
        }
    }
}
