using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;
using Vesper.Audio;
using Vesper.Cutscenes;
using Vesper.UI;

namespace Vesper.Finale
{
    public class FinaleSequence : MonoBehaviour
    {
        public const string RecordId = "transmitter_record";
        public const string VideoStubLine = "[ВИДЕО ФИНАЛА]";

        public static readonly (float time, string line)[] RecordLines =
        {
            (0.55f, "Журнал. 23:40 — периметр прорван."),
            (5.89f, "23:52 — восточный блок не отвечает."),
            (11.37f, "00:10 — ставлю запись на автомат."),
            (16.0f, "Кто уцелел — уходите к лесу."),
            (18.85f, "Огни оставляю.")
        };

        public enum Stage
        {
            None,
            Record,
            LightsOut,
            Flood,
            Video,
            Done
        }

        [Header("Запись ночи разгрома")]
        [Tooltip("Слот transmitter_record. Пусто — берётся Resources/Audio/transmitter_record, нет и его — заглушка")]
        [SerializeField] private AudioClip record;
        [Tooltip("Пауза после щелчка передатчика до записи, с")]
        [SerializeField, Min(0f)] private float recordDelay = 1f;
        [Tooltip("Длина заглушки записи (шум рации и субтитр), с")]
        [SerializeField, Min(1f)] private float recordStubSeconds = 6f;
        [SerializeField, Range(0f, 1f)] private float recordVolume = 0.9f;

        [Header("Огни гаснут")]
        [SerializeField, Range(8f, 12f)] private float lightsOutSeconds = 10f;

        [Header("Свет заливает всё")]
        [SerializeField, Range(3f, 4f)] private float floodSeconds = 3.5f;
        [SerializeField] private Color floodColor = new Color(1f, 0.98f, 0.92f, 1f);

        [Header("Видео финала")]
        [Tooltip("Слот видео. Пусто — заглушка: чёрный экран с надписью")]
        [SerializeField] private VideoClip finaleVideo;
        [SerializeField, Min(0.5f)] private float videoStubSeconds = 3f;
        [Tooltip("Удары пульса в заглушке видео: громкость каждого удара")]
        [SerializeField] private float[] heartbeatFade = { 1f, 0.55f, 0.25f };

        [Tooltip("Белый засвет держится поверх экрана после старта видео (видео начинается с белого), с")]
        [SerializeField, Min(0f)] private float unfloodDelay = 0.3f;
        [Tooltip("За сколько белый засвет вокруг экрана уходит в чёрное, пока на видео белое превращается в луч фонаря, с")]
        [SerializeField, Min(0.1f)] private float unfloodSeconds = 1.2f;

        private Coroutine routine;
        private Coroutine unflood;
        private bool videoStarted;
        private GameObject sphere;
        private Material material;
        private AudioSource voice;
        private VideoPlayer video;
        private float savedVolume = -1f;

        public static FinaleSequence Instance { get; private set; }

        public bool Running => routine != null;
        public Stage Current { get; private set; }
        public float Flood { get; private set; }
        public bool RecordIsStub { get; private set; }
        public bool VideoIsStub { get; private set; }
        public float RecordSeconds { get; private set; }
        public int Heartbeats { get; private set; }
        public float LightsOutSeconds => lightsOutSeconds;
        public float FloodSeconds => floodSeconds;
        public float VideoStubSeconds => videoStubSeconds;

        private void Awake() => Instance = this;

        private void OnEnable()
        {
            FinaleEvents.FinaleStarted += OnFinaleStarted;
            GameFlow.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            FinaleEvents.FinaleStarted -= OnFinaleStarted;
            GameFlow.StateChanged -= OnStateChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Clear();
        }

        private void OnFinaleStarted()
        {
            if (routine == null)
                routine = StartCoroutine(Routine());
        }

        private void OnStateChanged(GameFlow.State state)
        {
            if (state == GameFlow.State.Playing || state == GameFlow.State.Paused)
                return;
            if (routine != null)
                StopCoroutine(routine);
            routine = null;
            Clear();
        }

        private IEnumerator Routine()
        {
            Flood = 0f;
            Heartbeats = 0;
            Current = Stage.Record;
            yield return new WaitForSeconds(recordDelay);
            Vesper.Events.EventDirector.Instance?.StopNarration();
            yield return PlayRecord();

            var cutscenes = CutscenePlayer.Instance;
            if (cutscenes != null && !cutscenes.IsDisabled("Finale") &&
                Vesper.Events.EventDirector.Instance?.Trigger(Vesper.Events.TrackEventKind.Finale) == true)
            {
                Current = Stage.Done;
                routine = null;
                yield break;
            }

            Current = Stage.LightsOut;
            var lights = BaseLights.Instance;
            Debug.Log($"[Finale] Огни базы гаснут по одному за {lightsOutSeconds:0.#} с ({(lights != null ? lights.Lit : 0)} огней)", this);
            if (lights != null)
                lights.Extinguish(lightsOutSeconds);
            yield return new WaitForSeconds(lightsOutSeconds);

            Current = Stage.Flood;
            Debug.Log($"[Finale] Свет заливает всё за {floodSeconds:0.#} с, звук уходит в тишину, капсула в 0", this);
            FinaleEvents.RaiseFlooding();
            BuildSphere();
            savedVolume = AudioListener.volume;
            for (var t = 0f; t < floodSeconds; t += Time.deltaTime)
            {
                var k = Mathf.Clamp01(t / floodSeconds);
                Set(Mathf.SmoothStep(0f, 1f, k));
                AudioListener.volume = savedVolume * (1f - k);
                yield return null;
            }

            Set(1f);
            AudioListener.volume = 0f;
            CutsceneEvents.RaiseSilence("Finale");
            yield return null;
            RestoreVolume();

            Current = Stage.Video;
            yield return PlayVideo();

            Current = Stage.Done;
            routine = null;
            FinaleEvents.RaiseEnded();
        }

        private IEnumerator PlayRecord()
        {
            var clip = record != null ? record : Resources.Load<AudioClip>("Audio/" + RecordId);
            RecordIsStub = clip == null;
            var transmitter = Transmitter.Current;
            var go = new GameObject("TransmitterRecord");
            go.transform.position = transmitter != null ? transmitter.transform.position : transform.position;
            voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 1.5f;
            voice.maxDistance = 25f;
            voice.volume = recordVolume * AudioManager.MasterVolume * (RecordIsStub ? AudioManager.Trim(AudioManager.Static) : 1f);
            voice.clip = RecordIsStub ? AudioManager.ClipFor(AudioManager.Static) : clip;
            voice.loop = RecordIsStub;
            RecordSeconds = RecordIsStub ? Mathf.Max(recordStubSeconds, RecordLines[RecordLines.Length - 1].time + 1.3f) : clip.length;
            Debug.Log(RecordIsStub
                ? $"[Finale] Запись ночи разгрома: заглушка {RecordSeconds:0.#} с (шум рации, субтитры записи ×{RecordLines.Length}), слот {RecordId} пуст"
                : $"[Finale] Запись ночи разгрома: {clip.name}, {RecordSeconds:0.#} с, субтитры ×{RecordLines.Length}", this);
            if (voice.clip != null)
                voice.Play();
            var start = Time.time;
            if (!RecordIsStub && record == null)
                SubtitleCard.PlayTimed(this, RecordId, string.Empty, RecordSeconds);
            else
            {
                for (var i = 0; i < RecordLines.Length; i++)
                {
                    var (time, line) = RecordLines[i];
                    if (time >= RecordSeconds)
                        break;
                    while (Time.time - start < time)
                        yield return null;
                    var until = i + 1 < RecordLines.Length ? Mathf.Min(RecordLines[i + 1].time, RecordSeconds) : RecordSeconds;
                    SubtitleCard.Show(line, Mathf.Max(.1f, until - (Time.time - start)));
                }
            }

            while (Time.time - start < RecordSeconds)
                yield return null;
            SubtitleCard.Hide();
            voice.Stop();
        }

        private IEnumerator PlayVideo()
        {
            var cutscene = VideoCutscene.For(VideoCutscene.FinaleId);
            if (cutscene != null)
            {
                if (material != null)
                    material.renderQueue = 4005;
                videoStarted = false;
                CutsceneEvents.Started += OnVideoStarted;
                unflood = StartCoroutine(Unflood());
                yield return cutscene.Play();
                CutsceneEvents.Started -= OnVideoStarted;
                StopUnflood();
                ClearSphere();
                VideoIsStub = cutscene.IsStub;
                Heartbeats = cutscene.Pulses;
                yield break;
            }

            VideoIsStub = finaleVideo == null;
            var shell = Overlay(Color.black, false, 4000);
            var text = Overlay(Color.white, true, 4001);
            TitleCard.Show(VideoIsStub ? VideoStubLine : string.Empty, shell, text, new Color(0.86f, 0.84f, 0.8f));
            Destroy(shell);
            Destroy(text);
            ClearSphere();

            if (VideoIsStub)
            {
                Debug.Log($"[Finale] Видео финала: заглушка {videoStubSeconds:0.#} с (чёрный экран, «{VideoStubLine}»), пульс ×{heartbeatFade.Length}", this);
                var beats = Mathf.Max(1, heartbeatFade.Length);
                var step = videoStubSeconds / beats;
                for (var i = 0; i < beats; i++)
                {
                    if (i < heartbeatFade.Length)
                    {
                        AudioManager.Play(AudioManager.Heartbeat, heartbeatFade[i]);
                        CutsceneEvents.RaiseHeartbeat("Finale");
                        Heartbeats++;
                    }

                    yield return new WaitForSeconds(step);
                }

                yield break;
            }

            var camera = Camera.main;
            if (camera == null)
                yield break;
            Debug.Log($"[Finale] Видео финала: {finaleVideo.name}, {finaleVideo.length:0.#} с", this);
            video = camera.gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.renderMode = VideoRenderMode.CameraNearPlane;
            video.targetCamera = camera;
            video.aspectRatio = VideoAspectRatio.FitInside;
            video.audioOutputMode = VideoAudioOutputMode.Direct;
            video.isLooping = false;
            video.clip = finaleVideo;
            video.Prepare();
            for (var waited = 0f; !video.isPrepared && waited < 10f; waited += Time.deltaTime)
                yield return null;
            video.Play();
            var limit = (float)finaleVideo.length + 2f;
            yield return null;
            for (var waited = 0f; video.isPlaying && waited < limit; waited += Time.deltaTime)
                yield return null;
            Destroy(video);
            video = null;
        }

        private void OnVideoStarted(string id)
        {
            if (id == VideoCutscene.FinaleId)
                videoStarted = true;
        }

        private IEnumerator Unflood()
        {
            while (!videoStarted)
                yield return null;
            for (var t = 0f; t < unfloodDelay; t += Time.unscaledDeltaTime)
                yield return null;
            for (var t = 0f; t < unfloodSeconds && material != null; t += Time.unscaledDeltaTime)
            {
                var c = floodColor;
                c.a = 1f - Mathf.SmoothStep(0f, 1f, t / unfloodSeconds);
                material.SetColor("_Color", c);
                yield return null;
            }

            unflood = null;
            ClearSphere();
        }

        private void StopUnflood()
        {
            if (unflood != null)
                StopCoroutine(unflood);
            unflood = null;
        }

        private static Material Overlay(Color color, bool alpha, int queue)
        {
            var shader = Shader.Find("Vesper/Overlay");
            if (shader == null)
                return null;
            var result = new Material(shader) { renderQueue = queue };
            result.SetColor("_Color", color);
            result.SetFloat("_UseAlpha", alpha ? 1f : 0f);
            return result;
        }

        private void BuildSphere()
        {
            var camera = Camera.main;
            material = Overlay(floodColor, false, 4001);
            if (camera == null || material == null)
                return;
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "FinaleLight";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(camera.transform, false);
            sphere.transform.localScale = Vector3.one * 0.6f;
            var renderer = sphere.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Set(0f);
        }

        private void Set(float value)
        {
            Flood = value;
            if (material == null)
                return;
            var c = floodColor;
            c.a = value;
            material.SetColor("_Color", c);
        }

        private void RestoreVolume()
        {
            if (savedVolume < 0f)
                return;
            AudioListener.volume = savedVolume;
            savedVolume = -1f;
        }

        private void ClearSphere()
        {
            if (sphere != null)
                Destroy(sphere);
            if (material != null)
                Destroy(material);
            sphere = null;
            material = null;
        }

        private void Clear()
        {
            CutsceneEvents.Started -= OnVideoStarted;
            StopUnflood();
            RestoreVolume();
            ClearSphere();
            if (voice != null)
                Destroy(voice.gameObject);
            if (video != null)
                Destroy(video);
            voice = null;
            video = null;
        }
    }
}
