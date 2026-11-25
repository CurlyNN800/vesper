using System;
using UnityEngine;
using Vesper.Cutscenes;
using Vesper.Level;

namespace Vesper.Audio
{
    public class TunnelReverb : MonoBehaviour
    {
        [Serializable]
        public struct Profile
        {
            [Tooltip("Общий уровень эха, мБ (−10000 — нет)")] [Range(-10000f, 0f)] public float room;
            [Range(-10000f, 0f)] public float roomHF;
            [Range(-10000f, 0f)] public float roomLF;
            [Tooltip("Затухание, с")] [Range(0.1f, 20f)] public float decay;
            [Range(0.1f, 2f)] public float decayHF;
            [Range(-10000f, 1000f)] public float reflections;
            [Range(0f, 0.3f)] public float reflectionsDelay;
            [Range(-10000f, 2000f)] public float reverb;
            [Range(0f, 0.1f)] public float reverbDelay;
            [Range(0f, 100f)] public float diffusion;
            [Range(0f, 100f)] public float density;
        }

        public struct Mix
        {
            public float tunnel;
            public float station;
            public float yard;

            public float Sum => tunnel + station + yard;
        }

        private const float Silent = -10000f;
        private const float MinAmount = 0.002f;
        private const float ZoneRadius = 200f;
        private const float SampleInterval = 0.1f;
        private const float FootWindow = 60f;

        [Header("Тоннель")]
        [SerializeField] private Profile tunnel = new Profile
        {
            room = -1000f, roomHF = -700f, roomLF = 0f, decay = 2.6f, decayHF = 0.6f, reflections = -700f, reflectionsDelay = 0.012f,
            reverb = 250f, reverbDelay = 0.02f, diffusion = 90f, density = 90f
        };

        [Header("Зал станции")]
        [SerializeField] private Profile station = new Profile
        {
            room = -1000f, roomHF = -500f, roomLF = -100f, decay = 4.2f, decayHF = 0.55f, reflections = -1000f, reflectionsDelay = 0.035f,
            reverb = -100f, reverbDelay = 0.045f, diffusion = 100f, density = 100f
        };

        [Header("Двор базы")]
        [SerializeField] private Profile yard = new Profile
        {
            room = -1400f, roomHF = -1500f, roomLF = -200f, decay = 1.4f, decayHF = 0.5f, reflections = -1800f, reflectionsDelay = 0.12f,
            reverb = -1400f, reverbDelay = 0.09f, diffusion = 40f, density = 100f
        };

        [Header("Переходы")]
        [Tooltip("Плавность по времени, с (перенос, чекпоинт, въезд)")]
        [SerializeField, Min(0.05f)] private float blendSeconds = 1.2f;
        [Tooltip("Как быстро эхо уходит на катсценах, с")]
        [SerializeField, Min(0.05f)] private float muteSeconds = 0.4f;
        [Tooltip("На каком расстоянии от портала эхо набирает силу, м")]
        [SerializeField, Min(0.1f)] private float portalFade = 12f;
        [SerializeField, Min(0.1f)] private float stationFade = 10f;
        [Tooltip("Доля эха двора на открытом подъёме к базе")]
        [SerializeField, Range(0f, 1f)] private float slopeAmount = 0.35f;

        private Soundscape scape;
        private AudioReverbZone zone;
        private Transform listener;
        private Mix target;
        private Mix current;
        private Mix applied;
        private float presence;
        private float appliedPresence = -1f;
        private float nextSample;

        public AudioReverbZone Zone => zone;

        public bool Active => zone != null && zone.enabled;

        public Mix Current => current;

        public float Amount => current.Sum * presence;

        public float RoomLevel => Active ? zone.room : Silent;

        public float DecayTime => Active ? zone.decayTime : 0f;

        public float BlendSeconds => blendSeconds;

        private void Awake()
        {
            scape = GetComponent<Soundscape>();
            var go = new GameObject("ReverbZone");
            go.transform.SetParent(transform, false);
            zone = go.AddComponent<AudioReverbZone>();
            zone.reverbPreset = AudioReverbPreset.User;
            zone.minDistance = ZoneRadius;
            zone.maxDistance = ZoneRadius * 2f;
            zone.HFReference = 5000f;
            zone.LFReference = 250f;
            zone.room = (int)Silent;
            zone.enabled = false;
        }

        private void OnDisable()
        {
            if (zone != null)
                zone.enabled = false;
            current = default;
            presence = 0f;
            appliedPresence = -1f;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextSample)
            {
                nextSample = Time.unscaledTime + SampleInterval;
                Sample();
            }

            var dt = Time.unscaledDeltaTime;
            var step = dt / blendSeconds;
            current.tunnel = Mathf.MoveTowards(current.tunnel, target.tunnel, step);
            current.station = Mathf.MoveTowards(current.station, target.station, step);
            current.yard = Mathf.MoveTowards(current.yard, target.yard, step);
            var dry = VideoCutscene.Active != null || (CutscenePlayer.Instance != null && CutscenePlayer.Instance.Playing);
            presence = Mathf.MoveTowards(presence, dry ? 0f : 1f, dt / muteSeconds);

            var wet = Amount > MinAmount;
            if (zone.enabled != wet)
            {
                zone.enabled = wet;
                appliedPresence = -1f;
            }

            if (!wet)
                return;
            if (listener != null)
                zone.transform.position = listener.position;
            if (appliedPresence != presence || applied.tunnel != current.tunnel || applied.station != current.station || applied.yard != current.yard)
                Apply();
        }

        private void Sample()
        {
            if (listener == null || !listener.gameObject.activeInHierarchy)
            {
                var camera = Camera.main;
                listener = camera != null ? camera.transform : null;
            }

            var layout = scape != null ? scape.Layout : null;
            var progress = scape != null ? scape.Progress : null;
            if (layout == null || progress == null)
            {
                target = default;
                return;
            }

            var distance = progress.GlobalDistance;
            if (scape.OnFoot && listener != null)
                distance = layout.ProjectGlobal(layout.Locate(distance, out _), listener.position, out _, distance, FootWindow);
            target = Evaluate(layout, distance);
        }

        public Mix Evaluate(LevelLayout layout, float distance)
        {
            var metro = layout.forest.length;
            var portal = metro + layout.metro.length + layout.basePortalDistance;
            var closed = Smooth(distance, metro - portalFade * 0.25f, metro + portalFade * 0.75f) * (1f - Smooth(distance, portal - portalFade * 0.5f, portal + portalFade));
            var half = stationFade * 0.5f;
            var hall = Smooth(distance, metro + layout.metroStationStart - half, metro + layout.metroStationStart + half)
                       * (1f - Smooth(distance, metro + layout.MetroStationEnd - half, metro + layout.MetroStationEnd + half));
            var mix = new Mix { tunnel = closed * (1f - hall), station = closed * hall };
            if (distance <= portal - portalFade * 0.5f)
                return mix;
            var gate = metro + layout.metro.length + layout.BaseGateDistance;
            mix.yard = (1f - closed) * Mathf.Lerp(slopeAmount, 1f, Smooth(distance, gate - 30f, gate + 10f));
            return mix;
        }

        private static float Smooth(float value, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        private void Apply()
        {
            applied = current;
            appliedPresence = presence;
            var sum = current.Sum;
            var a = current.tunnel / sum;
            var b = current.station / sum;
            var c = current.yard / sum;
            var gain = presence * (current.tunnel * Gain(tunnel.room) + current.station * Gain(station.room) + current.yard * Gain(yard.room));
            zone.room = (int)Mathf.Clamp(2000f * Mathf.Log10(Mathf.Max(gain, 1e-5f)), Silent, 0f);
            zone.roomHF = (int)(tunnel.roomHF * a + station.roomHF * b + yard.roomHF * c);
            zone.roomLF = (int)(tunnel.roomLF * a + station.roomLF * b + yard.roomLF * c);
            zone.decayTime = tunnel.decay * a + station.decay * b + yard.decay * c;
            zone.decayHFRatio = tunnel.decayHF * a + station.decayHF * b + yard.decayHF * c;
            zone.reflections = (int)(tunnel.reflections * a + station.reflections * b + yard.reflections * c);
            zone.reflectionsDelay = tunnel.reflectionsDelay * a + station.reflectionsDelay * b + yard.reflectionsDelay * c;
            zone.reverb = (int)(tunnel.reverb * a + station.reverb * b + yard.reverb * c);
            zone.reverbDelay = tunnel.reverbDelay * a + station.reverbDelay * b + yard.reverbDelay * c;
            zone.diffusion = tunnel.diffusion * a + station.diffusion * b + yard.diffusion * c;
            zone.density = tunnel.density * a + station.density * b + yard.density * c;
        }

        private static float Gain(float millibels) => Mathf.Pow(10f, millibels / 2000f);
    }
}
