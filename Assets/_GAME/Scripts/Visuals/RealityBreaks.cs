using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Vesper.Audio;
using Vesper.Cutscenes;
using Vesper.Debugging;
using Vesper.Decay;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.UI;

namespace Vesper.Visuals
{
    public class RealityBreaks : MonoBehaviour
    {
        public enum Kind
        {
            Sky,
            Face,
            Hand,
            Beam
        }

        public const string ObjectName = "RealityBreaks";
        public const string StainName = "BloodStain";
        public const float MinDuration = 1.3f;
        public const float MaxDuration = 2.35f;

        private const float Fade = 0.28f;
        private const float BreakDistance = 0.85f;
        private const float BreakHeight = 1.05f;
        private const float VignetteDistance = 1.2f;
        private const float VignetteSize = 8f;
        private const float CombatRadius = 35f;
        private const int BreakQueue = 3995;
        private const int VignetteQueue = 3990;

        private static readonly string[] ImageNames = { "Breaks/break_sky", "Breaks/break_face", "Breaks/break_hand", "Breaks/break_beam" };
        private static readonly string[] VoiceNames = { "Audio/voice_companion_prologue", "Audio/voice_companion_grave" };
        private static readonly Vector2[] Intervals = { new Vector2(120f, 240f), new Vector2(40f, 90f), new Vector2(8f, 20f) };
        private static readonly float[][] Weights =
        {
            new[] { 0.5f, 0.2f, 0.15f, 0.15f },
            new[] { 0.2f, 0.3f, 0.3f, 0.2f },
            new[] { 0.1f, 0.3f, 0.2f, 0.4f }
        };

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int InnerId = Shader.PropertyToID("_Inner");
        private static readonly int OuterId = Shader.PropertyToID("_Outer");
        private static readonly int RingId = Shader.PropertyToID("_Ring");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField, Range(0f, 1f)] private float voiceChance = 0.5f;
        [SerializeField, Range(0f, 1f)] private float soundVolume = 0.22f;
        [SerializeField] private Color stainColor = new Color(0.11f, 0.03f, 0.018f);
        [SerializeField] private Vector2 stainSize = new Vector2(0.6f, 0.5f);
        [SerializeField] private Vector3 stainOffset = new Vector3(0.1f, 0f, 0.05f);

        public static RealityBreaks Instance { get; private set; }

        public static bool Suppressed { get; set; }

        private readonly Texture2D[] images = new Texture2D[4];
        private readonly bool[] procedural = new bool[4];
        private AudioClip[] voices;
        private AudioClip breath;
        private Material breakMaterial;
        private Material vignetteMaterial;
        private Material stainMaterial;
        private Transform breakQuad;
        private Transform vignetteQuad;
        private MeshRenderer breakRenderer;
        private MeshRenderer vignetteRenderer;
        private AudioSource sound;
        private Camera cam;
        private Component draisine;
        private ITrackProgress progress;
        private LevelLayout layout;
        private Transform bench;
        private Vector3 benchTop;
        private Transform stain;
        private AudioSource roll;
        private float nextResolve;
        private float nextBenchSearch;
        private float next = float.PositiveInfinity;
        private float decay;
        private float vignette;
        private float stainApplied = -1f;
        private float breakStart;
        private float breakDuration;
        private float breakPeak;
        private float soundStart;
        private float soundLength;
        private float soundPeak;
        private bool showing;
        private int lastKind = -1;
        private int location = -1;

        public bool Showing => showing;
        public int Shown { get; private set; }
        public float LastDuration { get; private set; }
        public Kind LastKind { get; private set; }
        public int Location => location;
        public float Decay => decay;
        public float VignetteAmount => vignette;
        public float StainAmount => stain != null && stain.gameObject.activeSelf ? stainApplied : 0f;
        public Transform Stain => stain;
        public float NextIn => next - Time.time;
        public bool HasOverlay => breakMaterial != null;
        public bool IsProcedural(Kind kind) => procedural[(int)kind];
        public bool Blocked => IsBlocked();

        public static Vector2 IntervalFor(int locationIndex)
        {
            if (!BreakSettings.Enabled)
                return new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var range = Intervals[Mathf.Clamp(locationIndex, 0, Intervals.Length - 1)];
            return range * BreakSettings.IntervalScale;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Suppressed = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                Ensure();
        }

        private static void Ensure()
        {
            if (Instance != null || FindFirstObjectByType<LevelStreamer>() == null)
                return;
            new GameObject(ObjectName).AddComponent<RealityBreaks>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            for (var i = 0; i < images.Length; i++)
            {
                images[i] = Resources.Load<Texture2D>(ImageNames[i]);
                procedural[i] = images[i] == null;
                if (procedural[i])
                    images[i] = Generate((Kind)i);
            }

            voices = new AudioClip[VoiceNames.Length];
            for (var i = 0; i < voices.Length; i++)
            {
                voices[i] = Resources.Load<AudioClip>(VoiceNames[i]);
                if (voices[i] != null)
                    voices[i].LoadAudioData();
            }

            breath = MakeBreath();
            BuildOverlay();
            BuildSound();
        }

        private void OnEnable()
        {
            BreakSettings.Changed += Reschedule;
        }

        private void OnDisable()
        {
            BreakSettings.Changed -= Reschedule;
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;
            Instance = null;
            AudioManager.Dullness = 0f;
            if (breakMaterial != null)
                Destroy(breakMaterial);
            if (vignetteMaterial != null)
                Destroy(vignetteMaterial);
            if (stainMaterial != null)
                Destroy(stainMaterial);
            if (breakQuad != null)
                Destroy(breakQuad.gameObject);
            if (vignetteQuad != null)
                Destroy(vignetteQuad.gameObject);
            if (stain != null)
                Destroy(stain.gameObject);
        }

        public void ForceBreak() => Begin();

        public void Reschedule()
        {
            if (!BreakSettings.Enabled || location < 0)
            {
                next = float.PositiveInfinity;
                return;
            }

            var range = IntervalFor(location);
            next = Time.time + Random.Range(range.x, range.y);
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextResolve)
            {
                nextResolve = Time.unscaledTime + 1f;
                Resolve();
            }

            UpdateDecay();
            if (showing)
                Animate();
            else if (Time.time >= next)
            {
                if (IsBlocked())
                    next = Time.time + Random.Range(3f, 6f);
                else
                    Begin();
            }

            UpdateSound();
            UpdateVignette();
        }

        private void Resolve()
        {
            if (breakMaterial != null && (breakQuad == null || vignetteQuad == null))
            {
                BuildQuads();
                cam = null;
            }

            var main = Camera.main;
            if (main != cam && main != null)
            {
                cam = main;
                Attach(breakQuad, BreakDistance);
                Attach(vignetteQuad, VignetteDistance);
            }

            if (draisine == null)
            {
                draisine = EventDirector.Instance != null ? EventDirector.Instance.Progress as Component : null;
                if (draisine == null)
                    draisine = FindFirstObjectByType<DraisineDebugMover>();
                progress = draisine != null ? draisine as ITrackProgress ?? draisine.GetComponent<ITrackProgress>() : null;
                bench = null;
                roll = null;
            }

            if (layout == null)
            {
                var layouts = Resources.FindObjectsOfTypeAll<LevelLayout>();
                layout = layouts.Length > 0 ? layouts[0] : null;
            }

            if (layout != null && progress != null)
            {
                var index = layout.Locate(progress.GlobalDistance, out _);
                if (index != location)
                {
                    location = index;
                    var range = IntervalFor(location);
                    if (float.IsInfinity(next) || next - Time.time > range.y)
                        Reschedule();
                }
            }

            if (draisine != null && bench == null && Time.unscaledTime >= nextBenchSearch)
            {
                nextBenchSearch = Time.unscaledTime + 5f;
                FindBench();
            }

            if (draisine != null && roll == null)
            {
                var loop = draisine.transform.Find("Loop_draisine_roll");
                roll = loop != null ? loop.GetComponent<AudioSource>() : null;
                if (roll != null)
                    AudioManager.Dull(roll);
            }
        }

        private void Attach(Transform quad, float distance)
        {
            if (quad == null || cam == null)
                return;
            quad.SetParent(cam.transform, false);
            quad.localPosition = new Vector3(0f, 0f, distance);
            quad.localRotation = Quaternion.identity;
        }

        private bool InGameplay()
        {
            var flow = GameFlow.Instance;
            if (flow != null && (flow.Current != GameFlow.State.Playing || flow.SettingsOpen))
                return false;
            var video = VideoCutscene.Active;
            return video == null || !video.Playing;
        }

        private bool IsBlocked()
        {
            if (Suppressed || cam == null || !InGameplay())
                return true;
            var player = CutscenePlayer.Instance;
            if (player != null && player.Playing)
                return true;
            if (MemoryLook.Weight > 0.05f || FinaleEvents.Started)
                return true;
            var spawner = MutantSpawner.Instance;
            if (spawner == null)
                return false;
            var eye = cam.transform.position;
            var active = spawner.Active;
            for (var i = 0; i < active.Count; i++)
            {
                var mutant = active[i];
                if (mutant != null && mutant.IsAlive && (mutant.transform.position - eye).sqrMagnitude < CombatRadius * CombatRadius)
                    return true;
            }

            return false;
        }

        private float Amount => decay * BreakSettings.Strength;

        private void UpdateDecay()
        {
            if (layout != null && progress != null)
            {
                var target = Mathf.Clamp01(progress.GlobalDistance / Mathf.Max(1f, layout.TotalLength * 0.97f));
                decay = Mathf.Abs(target - decay) > 0.08f ? target : Mathf.MoveTowards(decay, target, Time.deltaTime * 0.05f);
            }

            AudioManager.Dullness = Amount;
            UpdateStain();
        }

        private void UpdateVignette()
        {
            if (vignetteRenderer == null)
                return;
            var target = InGameplay() ? Amount : 0f;
            vignette = Mathf.MoveTowards(vignette, target, Time.unscaledDeltaTime * 0.5f);
            var visible = vignette > 0.005f && cam != null;
            if (vignetteRenderer.enabled != visible)
                vignetteRenderer.enabled = visible;
            if (!visible)
                return;
            vignetteMaterial.SetFloat(InnerId, Mathf.Lerp(0.44f, 0.22f, vignette));
            vignetteMaterial.SetFloat(OuterId, Mathf.Lerp(0.64f, 0.45f, vignette));
            vignetteMaterial.SetColor(ColorId, new Color(0f, 0f, 0f, 0.88f * Mathf.Clamp01(vignette * 3f)));
        }

        private void Begin()
        {
            if (breakRenderer == null || cam == null)
                return;
            var strength = BreakSettings.Strength;
            var kind = PickKind();
            lastKind = kind;
            LastKind = (Kind)kind;
            var image = images[kind];
            breakMaterial.SetTexture(MainTexId, image);
            var aspect = image != null && image.height > 0 ? (float)image.width / image.height : 1f;
            var height = Mathf.Max(BreakHeight, 2f * BreakDistance * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f) * 1.17f);
            var width = Mathf.Max(height * aspect, height * cam.aspect);
            breakQuad.localScale = new Vector3(width, height, 1f);
            breakQuad.localPosition = new Vector3(Random.Range(-0.04f, 0.04f), kind == (int)Kind.Face || kind == (int)Kind.Sky ? 0.06f : Random.Range(-0.04f, 0.02f), BreakDistance);
            breakDuration = Random.Range(Mathf.Lerp(MinDuration, 1.7f, strength), Mathf.Lerp(1.7f, MaxDuration, strength));
            breakPeak = Mathf.Lerp(0.3f, 0.85f, strength);
            breakStart = Time.unscaledTime;
            showing = true;
            breakRenderer.enabled = true;
            Animate();
            PlaySound(kind, strength);
        }

        private int PickKind()
        {
            var weights = Weights[Mathf.Clamp(location, 0, Weights.Length - 1)];
            var total = 0f;
            for (var i = 0; i < weights.Length; i++)
                total += i == lastKind ? weights[i] * 0.25f : weights[i];
            var pick = Random.value * total;
            for (var i = 0; i < weights.Length; i++)
            {
                pick -= i == lastKind ? weights[i] * 0.25f : weights[i];
                if (pick <= 0f)
                    return i;
            }

            return weights.Length - 1;
        }

        private void Animate()
        {
            var t = Time.unscaledTime - breakStart;
            if (breakRenderer == null)
            {
                showing = false;
                return;
            }

            if (t >= breakDuration || (GameFlow.Instance != null && GameFlow.Instance.Current != GameFlow.State.Playing))
            {
                showing = false;
                breakRenderer.enabled = false;
                LastDuration = t;
                Shown++;
                Reschedule();
                return;
            }

            var envelope = Mathf.Clamp01(Mathf.Min(t / Fade, (breakDuration - t) / Fade));
            var flash = Mathf.Clamp01(1f - t / 0.16f) * 0.25f * Mathf.Lerp(0.5f, 1f, BreakSettings.Strength);
            breakMaterial.SetColor(ColorId, new Color(1f, 1f, 1f, breakPeak * envelope));
            breakMaterial.SetFloat(FlashId, flash * envelope);
        }

        private void PlaySound(int kind, float strength)
        {
            if (sound == null || AudioManager.Muted)
                return;
            var useVoice = kind != (int)Kind.Sky && Random.value < voiceChance;
            var clip = useVoice ? voices[Random.Range(0, voices.Length)] : breath;
            if (clip == null || clip.loadState == AudioDataLoadState.Unloaded || clip.loadState == AudioDataLoadState.Failed)
                clip = breath;
            if (clip == null)
                return;
            sound.Stop();
            sound.clip = clip;
            if (clip == breath)
            {
                soundLength = clip.length;
                sound.time = 0f;
                sound.pitch = Random.Range(0.92f, 1.05f);
            }
            else
            {
                soundLength = Random.Range(0.5f, 0.9f);
                sound.time = Random.Range(0f, Mathf.Max(0f, clip.length - soundLength - 0.05f));
                sound.pitch = Random.Range(0.9f, 0.97f);
            }

            soundPeak = soundVolume * Mathf.Lerp(0.5f, 1f, strength) * AudioManager.MasterVolume;
            soundStart = Time.unscaledTime;
            sound.volume = 0f;
            sound.Play();
        }

        private void UpdateSound()
        {
            if (sound == null || !sound.isPlaying)
                return;
            var t = Time.unscaledTime - soundStart;
            if (t >= soundLength)
            {
                sound.Stop();
                return;
            }

            sound.volume = soundPeak * Mathf.Clamp01(Mathf.Min(t / 0.12f, (soundLength - t) / 0.18f));
        }

        private void FindBench()
        {
            foreach (var box in draisine.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.name != "Bench")
                    continue;
                bench = box.transform;
                benchTop = box.center + Vector3.up * (box.size.y * 0.5f + 0.006f);
                break;
            }

            if (bench == null)
            {
                foreach (var t in draisine.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Bench")
                        continue;
                    bench = t;
                    benchTop = new Vector3(0f, 0.03f, 0f);
                    break;
                }
            }

            if (bench == null)
                return;
            if (stain != null)
                Destroy(stain.gameObject);
            stain = BuildStain(bench).transform;
            stainApplied = -1f;
        }

        private void UpdateStain()
        {
            if (stain == null)
                return;
            var amount = Amount;
            if (Mathf.Abs(amount - stainApplied) < 0.002f)
                return;
            stainApplied = amount;
            var visible = amount > 0.03f;
            if (stain.gameObject.activeSelf != visible)
                stain.gameObject.SetActive(visible);
            if (!visible)
                return;
            var k = Mathf.Lerp(0.12f, 1f, Mathf.Sqrt(amount));
            stain.localScale = new Vector3(stainSize.x * k, 1f, stainSize.y * k);
        }

        private GameObject BuildStain(Transform parent)
        {
            var go = new GameObject(StainName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = benchTop + stainOffset;
            go.transform.localRotation = Quaternion.Euler(0f, 17f, 0f);
            go.transform.localScale = new Vector3(0.01f, 1f, 0.01f);
            go.AddComponent<MeshFilter>().sharedMesh = BlobMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            if (stainMaterial == null)
                stainMaterial = MakeStainMaterial();
            renderer.sharedMaterial = stainMaterial;
            go.SetActive(false);
            return go;
        }

        private Material MakeStainMaterial()
        {
            Material source = null;
            Material fallback = null;
            foreach (var renderer in draisine.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null)
                        continue;
                    if (fallback == null && material.HasProperty(BaseColorId))
                        fallback = material;
                    if (material.name.IndexOf("Blood", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        source = material;
                        break;
                    }
                }

                if (source != null)
                    break;
            }

            source ??= fallback;
            var result = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            result.name = "BloodStain_Runtime";
            if (result.HasProperty(BaseColorId))
                result.SetColor(BaseColorId, stainColor);
            if (result.HasProperty(ColorId))
                result.SetColor(ColorId, stainColor);
            if (result.HasProperty(SmoothnessId))
                result.SetFloat(SmoothnessId, 0.6f);
            if (result.HasProperty(EmissionId))
                result.SetColor(EmissionId, Color.black);
            result.DisableKeyword("_EMISSION");
            return result;
        }

        private static Mesh BlobMesh()
        {
            const int segments = 28;
            var vertices = new Vector3[segments + 1];
            var normals = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            var triangles = new int[segments * 3];
            normals[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (var i = 0; i < segments; i++)
            {
                var a = i * Mathf.PI * 2f / segments;
                var r = 0.5f * (0.78f + 0.14f * Mathf.Sin(a * 3f + 0.7f) + 0.08f * Mathf.Sin(a * 7f + 2.1f) + 0.05f * Mathf.Sin(a * 11f));
                var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                vertices[i + 1] = p;
                normals[i + 1] = Vector3.up;
                uvs[i + 1] = new Vector2(p.x + 0.5f, p.z + 0.5f);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % segments + 1;
                triangles[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "BloodStain" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildOverlay()
        {
            var shader = Shader.Find("Vesper/RealityBreak");
            if (shader == null)
            {
                Debug.LogWarning("[RealityBreaks] Нет шейдера Vesper/RealityBreak — прорывы и виньетка не показываются.");
                return;
            }

            breakMaterial = new Material(shader) { renderQueue = BreakQueue };
            breakMaterial.SetFloat(InnerId, 0.45f);
            breakMaterial.SetFloat(OuterId, 1f);
            breakMaterial.SetFloat(RingId, 0f);
            breakMaterial.SetColor(ColorId, new Color(1f, 1f, 1f, 0f));

            vignetteMaterial = new Material(shader) { renderQueue = VignetteQueue };
            vignetteMaterial.SetTexture(MainTexId, Texture2D.whiteTexture);
            vignetteMaterial.SetFloat(RingId, 1f);
            vignetteMaterial.SetFloat(FlashId, 0f);
            vignetteMaterial.SetColor(ColorId, new Color(0f, 0f, 0f, 0f));
            BuildQuads();
        }

        private void BuildQuads()
        {
            showing = false;
            if (breakQuad != null)
                Destroy(breakQuad.gameObject);
            if (vignetteQuad != null)
                Destroy(vignetteQuad.gameObject);
            breakRenderer = Quad("RealityBreak_Image", breakMaterial, out breakQuad);
            vignetteRenderer = Quad("RealityBreak_Vignette", vignetteMaterial, out vignetteQuad);
            vignetteQuad.localScale = new Vector3(VignetteSize, VignetteSize, 1f);
        }

        private MeshRenderer Quad(string name, Material material, out Transform quad)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(transform, false);
            quad = go.transform;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private void BuildSound()
        {
            var go = new GameObject("RealityBreak_Sound");
            go.transform.SetParent(transform, false);
            sound = go.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.loop = false;
            sound.spatialBlend = 0f;
            sound.volume = 0f;
            var filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 1300f;
            filter.lowpassResonanceQ = 1.2f;
        }

        private static AudioClip MakeBreath()
        {
            const int rate = 22050;
            const float seconds = 1.5f;
            var count = Mathf.CeilToInt(rate * seconds);
            var data = new float[count];
            var random = new System.Random(4242);
            var low = 0f;
            var lower = 0f;
            for (var i = 0; i < count; i++)
            {
                var t = i / (float)rate;
                var noise = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.18f;
                lower += (low - lower) * 0.05f;
                var hiss = low - lower * 0.6f;
                var inhale = t < 0.6f ? Mathf.Sin(t / 0.6f * Mathf.PI) : 0f;
                var exhale = t > 0.7f && t < 1.5f ? Mathf.Sin((t - 0.7f) / 0.8f * Mathf.PI) * 0.55f : 0f;
                var shake = 1f + 0.25f * Mathf.Sin(t * 37f);
                data[i] = Mathf.Clamp(hiss * (inhale + exhale) * shake * 1.6f, -1f, 1f);
            }

            var clip = AudioClip.Create("break_breath", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static Texture2D Generate(Kind kind)
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            var random = new System.Random(1000 + (int)kind);
            float[] mask = null;
            if (kind == Kind.Sky)
            {
                mask = new float[size * size];
                for (var b = 0; b < 5; b++)
                {
                    var side = b % 2 == 0 ? -0.05f : 1.05f;
                    var start = new Vector2(side, 0.55f + (float)random.NextDouble() * 0.5f);
                    var angle = side < 0f ? Between(random, -0.4f, 0.3f) : Mathf.PI + Between(random, -0.3f, 0.4f);
                    Branch(mask, size, random, start, angle, 0.45f, 0.035f, 4);
                }
            }

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var u = (x + 0.5f) / size;
                    var v = (y + 0.5f) / size;
                    var color = kind switch
                    {
                        Kind.Sky => Sky(u, v, mask[y * size + x], random),
                        Kind.Face => Face(u, v),
                        Kind.Hand => Hand(u, v),
                        _ => Beam(u, v)
                    };
                    pixels[y * size + x] = color;
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "break_" + kind.ToString().ToLowerInvariant() + "_procedural",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static float Between(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        private static void Branch(float[] mask, int size, System.Random random, Vector2 from, float angle, float length, float width, int depth)
        {
            var steps = Mathf.CeilToInt(length * size * 1.5f);
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var point = from;
            for (var s = 0; s <= steps; s++)
            {
                var k = s / (float)steps;
                var radius = Mathf.Lerp(width, width * 0.45f, k) * size;
                Stamp(mask, size, point * size, radius);
                direction = Rotate(direction, Between(random, -0.06f, 0.06f));
                point += direction * (length / steps);
                if (depth > 0 && s > 2 && random.NextDouble() < 2.2 / steps)
                    Branch(mask, size, random, point, Mathf.Atan2(direction.y, direction.x) + Between(random, 0.35f, 0.8f) * (random.NextDouble() < 0.5 ? -1f : 1f), length * 0.55f, width * 0.55f, depth - 1);
            }
        }

        private static Vector2 Rotate(Vector2 v, float a)
        {
            var c = Mathf.Cos(a);
            var s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private static void Stamp(float[] mask, int size, Vector2 center, float radius)
        {
            var r = Mathf.Max(0.6f, radius);
            var x0 = Mathf.Max(0, Mathf.FloorToInt(center.x - r - 1f));
            var x1 = Mathf.Min(size - 1, Mathf.CeilToInt(center.x + r + 1f));
            var y0 = Mathf.Max(0, Mathf.FloorToInt(center.y - r - 1f));
            var y1 = Mathf.Min(size - 1, Mathf.CeilToInt(center.y + r + 1f));
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                    var a = Mathf.Clamp01(r + 0.5f - d);
                    if (a > mask[y * size + x])
                        mask[y * size + x] = a;
                }
            }
        }

        private static Color32 Sky(float u, float v, float branch, System.Random random)
        {
            var sky = Color.Lerp(new Color(0.03f, 0.05f, 0.1f), new Color(0.12f, 0.18f, 0.34f), v);
            if (random.NextDouble() < 0.004)
                sky += new Color(0.5f, 0.5f, 0.55f);
            var color = Color.Lerp(sky, new Color(0.01f, 0.012f, 0.018f), branch);
            color.a = 1f;
            return color;
        }

        private static float Ellipse(float u, float v, float cx, float cy, float rx, float ry)
        {
            var dx = (u - cx) / rx;
            var dy = (v - cy) / ry;
            return Mathf.Sqrt(dx * dx + dy * dy) - 1f;
        }

        private static Color32 Face(float u, float v)
        {
            var glow = Mathf.Exp(-((u - 0.5f) * (u - 0.5f) * 6f + (v - 0.9f) * (v - 0.9f) * 5f));
            var back = Color.Lerp(new Color(0.03f, 0.03f, 0.035f), new Color(0.55f, 0.5f, 0.42f), glow);
            var head = Ellipse(u, v, 0.5f, 0.6f, 0.2f, 0.26f);
            var shoulders = Ellipse(u, v, 0.5f, 0.02f, 0.5f, 0.3f);
            var inside = Mathf.Min(head, shoulders);
            var body = Mathf.Clamp01(-inside * 30f);
            var rim = Mathf.Exp(-Mathf.Abs(inside) * 28f) * Mathf.Clamp01(v * 1.4f - 0.2f) * 0.35f;
            var skin = new Color(0.06f, 0.045f, 0.04f) + new Color(0.06f, 0.04f, 0.03f) * Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 4f) * Mathf.Clamp01((v - 0.45f) * 3f);
            var color = Color.Lerp(back, skin, body) + new Color(rim, rim * 0.9f, rim * 0.75f);
            color.a = 1f;
            return color;
        }

        private static Color32 Hand(float u, float v)
        {
            var wound = Mathf.Exp(-((u - 0.45f) * (u - 0.45f) + (v - 0.4f) * (v - 0.4f)) * 7f);
            var back = Color.Lerp(new Color(0.05f, 0.03f, 0.03f), new Color(0.32f, 0.03f, 0.025f), wound * (0.75f + 0.25f * Mathf.PerlinNoise(u * 9f, v * 9f)));
            var shape = Ellipse(u, v, 0.5f, 0.42f, 0.2f, 0.16f);
            for (var f = 0; f < 4; f++)
            {
                var fx = 0.38f + f * 0.08f;
                shape = Mathf.Min(shape, Ellipse(u, v, fx, 0.66f - Mathf.Abs(f - 1.5f) * 0.035f, 0.035f, 0.13f));
            }

            shape = Mathf.Min(shape, Ellipse(u, v, 0.28f, 0.5f, 0.11f, 0.04f));
            shape = Mathf.Min(shape, Ellipse(u, v, 0.55f, 0.15f, 0.13f, 0.2f));
            var inside = Mathf.Clamp01(-shape * 25f);
            var skin = Color.Lerp(new Color(0.16f, 0.11f, 0.09f), new Color(0.3f, 0.22f, 0.17f), Mathf.Clamp01(v * 1.2f));
            var blood = Mathf.Clamp01(Mathf.PerlinNoise(u * 7f + 3f, v * 7f) * 1.6f - 0.7f) * wound;
            skin = Color.Lerp(skin, new Color(0.28f, 0.02f, 0.02f), blood);
            var color = Color.Lerp(back, skin, inside);
            color.a = 1f;
            return color;
        }

        private static Color32 Beam(float u, float v)
        {
            var d2 = (u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f);
            var core = Mathf.Exp(-d2 * 60f);
            var halo = Mathf.Exp(-d2 * 9f) * 0.55f;
            var i = Mathf.Clamp01(core + halo);
            var color = Color.Lerp(new Color(0.02f, 0.02f, 0.025f), new Color(1f, 0.96f, 0.86f), i);
            color.a = 1f;
            return color;
        }
    }
}
