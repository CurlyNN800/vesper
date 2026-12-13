using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;
using Vesper.Audio;
using Vesper.Events;
using Vesper.UI;

namespace Vesper.Cutscenes
{
    public class VideoCutscene : MonoBehaviour
    {
        public const string PrologueId = "Prologue";
        public const string FinaleId = "Finale";

        [SerializeField] private string id = PrologueId;

        [Header("Источник")]
        [Tooltip("Файл видео: путь от StreamingAssets или полный путь (mp4, webm). Если файла нет — играет клип ниже")]
        [SerializeField] private string videoPath = "Video/Prologue.mp4";
        [Tooltip("Клип-заглушка или готовый клип в проекте")]
        [SerializeField] private VideoClip clip;
        [Tooltip("Если нет ни файла, ни клипа: сколько держать чёрный экран, с")]
        [SerializeField, Min(0.5f)] private float stubSeconds = 10f;
        [SerializeField] private string stubLine = "[ВИДЕО]";
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        [Header("Капсула")]
        [SerializeField] private CutsceneMotionTrack motion;

        [Header("Голос товарища")]
        [SerializeField] private CutsceneVoiceTrack voices;
        [Tooltip("Метки пульса разрешены (пульс звучит только в катсцене с могилой)")]
        [SerializeField] private bool allowPulse;
        [Tooltip("Играть звуки выстрела и пульса из игры поверх настоящего видео. У заглушки звучат всегда")]
        [SerializeField] private bool soundsOverVideo;

        [Header("Запуск")]
        [Tooltip("Играть при старте игры с начала пути")]
        [SerializeField] private bool playOnStart;
        [Tooltip("Останавливать мир (монстры, дрезина), пока идёт видео")]
        [SerializeField] private bool freezeWorld = true;

        [Header("Экран в VR")]
        [SerializeField] private Material screenMaterial;
        [SerializeField] private Material backdropMaterial;
        [SerializeField, Min(0.5f)] private float screenDistance = 3f;
        [SerializeField, Min(0.5f)] private float screenWidth = 3.6f;

        private static readonly List<VideoCutscene> All = new List<VideoCutscene>();

        private GameObject screen;
        private GameObject backdrop;
        private Material screenInstance;
        private RenderTexture texture;
        private VideoPlayer player;
        private AudioSource audioSource;
        private bool skip;
        private bool startChecked;
        private int nextMark;
        private int nextVoice;
        private AudioSource voiceSource;

        public static VideoCutscene Active { get; private set; }
        public static bool SkipOnStart { get; set; }

        public string Id => id;
        public bool Playing { get; private set; }
        public bool IsStub { get; private set; }
        public bool FromFile { get; private set; }
        public string Source { get; private set; }
        public float Time { get; private set; }
        public float Duration { get; private set; }
        public int MarksFired { get; private set; }
        public int Pulses { get; private set; }
        public int Plays { get; private set; }
        public CutsceneMotionTrack Motion => motion;
        public CutsceneVoiceTrack Voices => voices;
        public int VoicesPlayed { get; private set; }
        public int VoiceStubs { get; private set; }
        public string VideoPath => videoPath;

        public static VideoCutscene For(string cutsceneId)
        {
            foreach (var v in All)
            {
                if (v != null && v.id == cutsceneId && v.isActiveAndEnabled)
                    return v;
            }

            return null;
        }

        public void SetVoices(CutsceneVoiceTrack track) => voices = track;

        public void Setup(string cutsceneId, string path, VideoClip stub, CutsceneMotionTrack track, bool pulse, bool onStart, Material screenMat, Material backdropMat, float seconds, string line)
        {
            id = cutsceneId;
            videoPath = path;
            clip = stub;
            motion = track;
            allowPulse = pulse;
            playOnStart = onStart;
            screenMaterial = screenMat;
            backdropMaterial = backdropMat;
            stubSeconds = seconds;
            stubLine = line;
        }

        private void OnEnable()
        {
            All.Add(this);
            GameFlow.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            All.Remove(this);
            GameFlow.StateChanged -= OnStateChanged;
            if (Playing)
                Cleanup();
        }

        public void Skip() => skip = true;

        private void OnStateChanged(GameFlow.State state)
        {
            if (player != null)
            {
                if (state == GameFlow.State.Paused)
                    player.Pause();
                else if (state == GameFlow.State.Playing && Playing)
                    player.Play();
            }

            if (!playOnStart || startChecked || state != GameFlow.State.Playing)
                return;
            startChecked = true;
            StartCoroutine(StartRoutine());
        }

        private IEnumerator StartRoutine()
        {
            yield return null;
            var progress = EventDirector.Instance != null ? EventDirector.Instance.Progress : null;
            if (SkipOnStart || (progress != null && progress.GlobalDistance > 2f))
            {
                Debug.Log($"[Video] {id}: пропуск при старте", this);
                yield break;
            }

            yield return Play();
        }

        public string ResolvedPath()
        {
            if (string.IsNullOrWhiteSpace(videoPath))
                return null;
            var path = Path.IsPathRooted(videoPath) ? videoPath : Path.Combine(Application.streamingAssetsPath, videoPath);
            return File.Exists(path) ? path : null;
        }

        public IEnumerator Play()
        {
            if (Playing || (Active != null && Active != this))
                yield break;
            Active = this;
            Playing = true;
            Plays++;
            skip = false;
            nextMark = 0;
            nextVoice = 0;
            VoicesPlayed = 0;
            VoiceStubs = 0;
            voices?.Sort();
            MarksFired = 0;
            Pulses = 0;
            Time = 0f;
            motion?.Sort();

            var file = ResolvedPath();
            FromFile = file != null;
            IsStub = !FromFile && (clip == null || clip.name.StartsWith("Stub_"));
            BuildScreen();

            var prepared = false;
            if (FromFile || clip != null)
            {
                player = screen.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.isLooping = false;
                player.skipOnDrop = true;
                player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                player.renderMode = VideoRenderMode.RenderTexture;
                player.aspectRatio = VideoAspectRatio.FitInside;
                audioSource = screen.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
                audioSource.volume = volume * AudioManager.MasterVolume;
                player.audioOutputMode = VideoAudioOutputMode.AudioSource;
                player.SetTargetAudioSource(0, audioSource);
                if (FromFile)
                {
                    player.source = VideoSource.Url;
                    player.url = file;
                }
                else
                {
                    player.source = VideoSource.VideoClip;
                    player.clip = clip;
                }

                player.Prepare();
                for (var waited = 0f; !player.isPrepared && waited < 10f; waited += UnityEngine.Time.unscaledDeltaTime)
                    yield return null;
                prepared = player.isPrepared;
                if (prepared)
                {
                    var width = (int)Mathf.Max(16, player.width);
                    var height = (int)Mathf.Max(16, player.height);
                    texture = new RenderTexture(width, height, 0) { name = $"Video_{id}" };
                    player.targetTexture = texture;
                    screenInstance.SetTexture("_MainTex", texture);
                    FitScreen((float)width / height);
                    Duration = (float)player.length;
                    player.Play();
                }
                else
                {
                    Debug.LogWarning($"[Video] {id}: видео не подготовилось за 10 с, показываю заглушку", this);
                    Destroy(player);
                    player = null;
                }
            }

            if (!prepared)
            {
                IsStub = true;
                Duration = stubSeconds;
                SubtitleCard.Show(stubLine, stubSeconds);
            }

            Source = FromFile ? file : prepared ? clip.name : "чёрный экран";
            Debug.Log($"[Video] ▶ {id}: {Source}, {Duration:0.0} с, меток {(motion != null ? motion.marks.Count : 0)}{(IsStub ? ", заглушка" : "")}", this);
            CutsceneEvents.RaiseStarted(id);

            var started = false;
            var clock = 0f;
            while (!skip)
            {
                Freeze(true);
                var paused = GameFlow.Instance != null && GameFlow.Instance.Current == GameFlow.State.Paused;
                if (player != null)
                {
                    if (player.isPlaying)
                        started = true;
                    Time = Mathf.Max(Time, (float)player.time);
                    if (started && !player.isPlaying && !paused)
                        break;
                    if (!started && clock > 3f)
                        break;
                    if (!paused)
                        clock += UnityEngine.Time.unscaledDeltaTime;
                    if (clock > Duration + 3f)
                        break;
                }
                else
                {
                    if (!paused)
                        Time += UnityEngine.Time.unscaledDeltaTime;
                    if (Time >= Duration)
                        break;
                }

                if (screenInstance != null)
                {
                    var edge = Mathf.Min(Mathf.Clamp01(Time / .55f), Mathf.Clamp01((Duration - Time) / .7f));
                    var fade = Mathf.SmoothStep(0f, 1f, edge);
                    var tint = id == PrologueId ? new Color(1f, .93f, .84f) : new Color(.93f, .96f, 1f);
                    screenInstance.SetColor("_Color", tint * fade);
                }
                FireMarks(Time);
                PlayVoices(Time);
                yield return null;
            }

            if (!skip)
                FireMarks(Time);
            Debug.Log($"[Video] ■ {id}: {Time:0.0} с, меток сработало {MarksFired}, пульс ×{Pulses}, реплик {VoicesPlayed} (заглушек {VoiceStubs}){(skip ? ", пропущено" : "")}", this);
            Cleanup();
            CutsceneEvents.RaiseEnded(id);
        }

        private void PlayVoices(float time)
        {
            if (voices == null)
                return;
            while (nextVoice < voices.lines.Count && voices.lines[nextVoice].time <= time)
                PlayVoice(voices.lines[nextVoice++]);
        }

        private void PlayVoice(CutsceneVoiceLine line)
        {
            var clip = line.clip;
            if (clip == null && !string.IsNullOrEmpty(line.resourceId))
                clip = Resources.Load<AudioClip>("Audio/" + line.resourceId);
            var stub = clip == null;
            if (stub)
                clip = AudioManager.ClipFor(AudioManager.Voice);
            if (voiceSource == null && screen != null)
            {
                voiceSource = screen.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
                voiceSource.spatialBlend = 0f;
            }

            var seconds = stub ? Mathf.Max(0.5f, line.stubSeconds) : clip.length;
            if (voiceSource != null && clip != null)
            {
                voiceSource.clip = clip;
                voiceSource.loop = stub;
                voiceSource.volume = (line.volume > 0f ? line.volume : 1f) * AudioManager.MasterVolume * (stub ? AudioManager.Trim(AudioManager.Voice) : 1f);
                voiceSource.Play();
                if (stub)
                    StartCoroutine(StopVoiceAfter(seconds));
            }

            if (!string.IsNullOrEmpty(line.subtitle))
                SubtitleCard.PlayTimed(this, stub ? string.Empty : line.resourceId, line.subtitle, seconds);
            VoicesPlayed++;
            if (stub)
                VoiceStubs++;
            Debug.Log($"[Video] {id}: реплика на {line.time:0.0} с — {(stub ? $"заглушка {seconds:0.#} с, слот {line.resourceId}" : clip.name)}, субтитр «{line.subtitle}»", this);
        }

        private IEnumerator StopVoiceAfter(float seconds)
        {
            var source = voiceSource;
            yield return new WaitForSecondsRealtime(seconds);
            if (source != null && source == voiceSource)
                source.Stop();
        }

        private void FireMarks(float time)
        {
            if (motion == null)
                return;
            while (nextMark < motion.marks.Count && motion.marks[nextMark].time <= time)
            {
                var mark = motion.marks[nextMark++];
                if (time == float.PositiveInfinity && mark.kind != CutsceneMotionKind.Level)
                    continue;
                Fire(mark);
            }
        }

        private void Fire(CutsceneMotionMark mark)
        {
            var sounds = IsStub || soundsOverVideo;
            switch (mark.kind)
            {
                case CutsceneMotionKind.Pulse:
                    if (!allowPulse)
                    {
                        Debug.LogWarning($"[Video] {id}: метка пульса на {mark.time:0.0} с пропущена — пульс только в катсцене с могилой", this);
                        return;
                    }

                    Pulses++;
                    if (sounds)
                        AudioManager.Play(AudioManager.Heartbeat, Mathf.Max(0.05f, mark.strength));
                    CutsceneEvents.RaiseHeartbeat(id);
                    break;
                case CutsceneMotionKind.Gunshot:
                    if (sounds)
                        AudioManager.Play(AudioManager.Gunshot, 1f);
                    CutsceneEvents.RaiseFinaleShot(id);
                    break;
            }

            MarksFired++;
            CutsceneEvents.RaiseMotion(id, mark);
        }

        private void Freeze(bool on)
        {
            if (!freezeWorld || GameFlow.Instance == null || GameFlow.Instance.Current != GameFlow.State.Playing)
                return;
            UnityEngine.Time.timeScale = on ? 0f : 1f;
        }

        private void BuildScreen()
        {
            var camera = Camera.main;
            var anchor = camera != null && camera.transform.parent != null ? camera.transform.parent : camera != null ? camera.transform : transform;

            backdrop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            backdrop.name = $"VideoBackdrop_{id}";
            Destroy(backdrop.GetComponent<Collider>());
            backdrop.transform.SetParent(camera != null ? camera.transform : anchor, false);
            backdrop.transform.localScale = Vector3.one * 1.2f;
            var backRenderer = backdrop.GetComponent<MeshRenderer>();
            backRenderer.sharedMaterial = backdropMaterial;
            backRenderer.shadowCastingMode = ShadowCastingMode.Off;
            backRenderer.receiveShadows = false;
            backdrop.SetActive(backdropMaterial != null);

            screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = $"VideoScreen_{id}";
            Destroy(screen.GetComponent<Collider>());
            screen.transform.SetParent(anchor, false);
            var eye = camera != null ? anchor.InverseTransformPoint(camera.transform.position) : Vector3.up * 1.2f;
            var forward = camera != null ? anchor.InverseTransformDirection(camera.transform.forward) : Vector3.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 1e-4f ? Vector3.forward : forward.normalized;
            screen.transform.localPosition = eye + forward * screenDistance;
            screen.transform.localRotation = Quaternion.LookRotation(forward, Vector3.up);
            FitScreen(16f / 9f);
            var renderer = screen.GetComponent<MeshRenderer>();
            screenInstance = screenMaterial != null ? new Material(screenMaterial) : new Material(Shader.Find("Vesper/VideoScreen"));
            screenInstance.SetTexture("_MainTex", Texture2D.blackTexture);
            renderer.sharedMaterial = screenInstance;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void FitScreen(float aspect)
        {
            if (screen != null)
                screen.transform.localScale = new Vector3(screenWidth, screenWidth / Mathf.Max(0.1f, aspect), 1f);
        }

        private void Cleanup()
        {
            Freeze(false);
            SubtitleCard.Hide();
            if (player != null)
                player.Stop();
            if (screen != null)
                Destroy(screen);
            if (backdrop != null)
                Destroy(backdrop);
            if (screenInstance != null)
                Destroy(screenInstance);
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }

            screen = null;
            backdrop = null;
            screenInstance = null;
            texture = null;
            player = null;
            audioSource = null;
            voiceSource = null;
            Playing = false;
            if (Active == this)
                Active = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            Active = null;
        }
    }
}
