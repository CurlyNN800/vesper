using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vesper.Atmosphere;
using Vesper.Cutscenes;
using Vesper.Detail;
using Vesper.EditorEnemies;

namespace Vesper.EditorCutscenes
{
    internal static class CutsceneVideoRenderer
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const int Fps = 30;
        private const int SampleRate = 48000;
        private const int SamplesPerFrame = SampleRate / Fps;
        private const float FieldOfView = 60f;
        private const string OutputFolder = "Assets/StreamingAssets/Video";
        private const string StillsFolder = "Logs/CutsceneStills";
        private const string AudioFolder = "Assets/_GAME/Resources/Audio";

        private static readonly Vector3 Grave = new Vector3(3.6f, 0f, -22f);
        private static readonly Vector2 PrologueSpot = new Vector2(2f, 2f);
        private static readonly Color Jacket = new Color(0.62f, 0.66f, 0.56f);
        private static readonly Color Pants = new Color(0.5f, 0.5f, 0.47f);
        private static readonly Color Glove = new Color(0.36f, 0.34f, 0.32f);

        [MenuItem("Vesper/Video/Render Cutscene Videos", priority = 130)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[VideoRender] Сначала выйди из Play Mode.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                RenderAll();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (setup.Length > 0 && !string.IsNullOrEmpty(setup[0].path))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        public static void Batch()
        {
            var ok = false;
            try
            {
                ok = RenderAll();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }

            Debug.Log($"[VideoRender] Batch: {(ok ? "готово" : "с ошибками")}");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool RenderAll()
        {
            var only = Argument("-videoOnly");
            var flip = HasArgument("-videoFlip");
            var ok = true;
            Shot[] shots = { new Prologue(), new Finale() };
            foreach (var shot in shots)
            {
                if (!string.IsNullOrEmpty(only) && !string.Equals(only, shot.Id, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                ok &= Render(shot, flip);
            }

            AssetDatabase.Refresh();
            return ok;
        }

        private static string Argument(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                    return args[i + 1];
            }

            return null;
        }

        private static bool HasArgument(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        private static bool Render(Shot shot, bool flip)
        {
            var started = System.DateTime.Now;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "CutsceneVideo", antiAliasing = 1 };
            target.Create();
            var frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var path = Path.GetFullPath($"{OutputFolder}/{shot.Id}.mp4");
            try
            {
                var stage = BuildStage(shot);
                shot.Build(stage);
                stage.camera.targetTexture = target;
                for (var i = 0; i < 3; i++)
                {
                    shot.Pose(0f);
                    stage.camera.Render();
                }

                var frames = Mathf.RoundToInt(shot.Seconds * Fps);
                var mix = Mix(shot.Cues(), frames);
                Directory.CreateDirectory(Path.GetFullPath(OutputFolder));
                Directory.CreateDirectory(Path.GetFullPath(StillsFolder));
                if (File.Exists(path))
                    File.Delete(path);

                var stills = new HashSet<int>();
                for (var s = 0; s * Fps < frames; s++)
                    stills.Add(s * Fps);
                foreach (var s in shot.Stills)
                    stills.Add(Mathf.Clamp(Mathf.RoundToInt(s * Fps), 0, frames - 1));

                var video = new VideoTrackAttributes
                {
                    frameRate = new MediaRational(Fps),
                    width = Width,
                    height = Height,
                    includeAlpha = false,
                    bitRateMode = VideoBitrateMode.High
                };
                var audio = new AudioTrackAttributes
                {
                    sampleRate = new MediaRational(SampleRate),
                    channelCount = 2,
                    language = "ru"
                };

                var withAudio = !HasArgument("-videoMute");
                MediaEncoder created;
                try
                {
                    created = withAudio ? new MediaEncoder(path, video, audio) : new MediaEncoder(path, video);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[VideoRender] {shot.Id}: звуковая дорожка не поддержана ({e.Message}) — пишу без звука.");
                    withAudio = false;
                    if (File.Exists(path))
                        File.Delete(path);
                    created = new MediaEncoder(path, video);
                }

                var audioFailed = false;
                using (var encoder = created)
                using (var samples = new NativeArray<float>(SamplesPerFrame * 2, Allocator.Persistent))
                {
                    for (var f = 0; f < frames; f++)
                    {
                        var t = f / (float)Fps;
                        shot.Pose(t);
                        stage.camera.Render();
                        var previous = RenderTexture.active;
                        RenderTexture.active = target;
                        frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                        RenderTexture.active = previous;
                        if (stills.Contains(f))
                            File.WriteAllBytes(Path.GetFullPath($"{StillsFolder}/{shot.Id}_{t:00.00}.png"), frame.EncodeToPNG());
                        if (flip)
                            Flip(frame);
                        frame.Apply(false);
                        encoder.AddFrame(frame);
                        if (withAudio)
                        {
                            NativeArray<float>.Copy(mix, f * SamplesPerFrame * 2, samples, 0, SamplesPerFrame * 2);
                            if (!encoder.AddSamples(samples) && !audioFailed)
                            {
                                audioFailed = true;
                                Debug.LogWarning($"[VideoRender] {shot.Id}: AddSamples вернул false на кадре {f}.");
                            }
                        }

                        if (Application.isBatchMode)
                        {
                            if (f % (Fps * 5) == 0)
                                Debug.Log($"[VideoRender] {shot.Id}: кадр {f}/{frames}");
                        }
                        else if (f % 10 == 0 && EditorUtility.DisplayCancelableProgressBar("Видео катсцен", $"{shot.Id}: кадр {f}/{frames}", f / (float)frames))
                        {
                            Debug.LogWarning($"[VideoRender] {shot.Id}: отменено на кадре {f}");
                            return false;
                        }
                    }
                }

                var info = new FileInfo(path);
                var ok = info.Exists && info.Length > 0;
                Debug.Log($"[VideoRender] {shot.Id}: {(ok ? "записан" : "НЕ записан")} {path}, {frames} кадров ({shot.Seconds:0.0} с), {Width}×{Height} {Fps} fps, H.264{(withAudio && !audioFailed ? " + AAC стерео" : ", без звука")}, " +
                          $"{(ok ? info.Length / 1024 : 0)} КБ, за {(System.DateTime.Now - started).TotalSeconds:0} с; кадры для проверки — {Path.GetFullPath(StillsFolder)}");
                return ok;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[VideoRender] {shot.Id}: ошибка рендера — {e}");
                return false;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                RenderTexture.active = null;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(frame);
            }
        }

        private static void Flip(Texture2D texture)
        {
            var data = texture.GetPixelData<Color32>(0);
            var row = new Color32[Width];
            for (var y = 0; y < Height / 2; y++)
            {
                var a = y * Width;
                var b = (Height - 1 - y) * Width;
                NativeArray<Color32>.Copy(data, a, row, 0, Width);
                NativeArray<Color32>.Copy(data, b, data, a, Width);
                NativeArray<Color32>.Copy(row, 0, data, b, Width);
            }
        }

        private static float S(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        private static float Bump(float from, float to, float t, float edge) => S(from, from + edge, t) * (1f - S(to - edge, to, t));

        private static float Decay(float t, float at, float tau) => t < at - 0.002f ? 0f : Mathf.Exp(-Mathf.Max(0f, t - at) / tau);

        private static float Yaw(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        private static Vector3 Noise3(float t, float frequency, int seed) => new Vector3(
            Mathf.PerlinNoise(seed * 1.37f + 0.5f, t * frequency) * 2f - 1f,
            Mathf.PerlinNoise(seed * 2.11f + 7.3f, t * frequency) * 2f - 1f,
            Mathf.PerlinNoise(seed * 3.71f + 13.9f, t * frequency) * 2f - 1f);

        private static float GroundY(float x, float z)
        {
            var n = (Mathf.PerlinNoise(x * 0.07f + 13.1f, z * 0.07f + 4.7f) - 0.5f) * 0.7f + (Mathf.PerlinNoise(x * 0.31f + 2.3f, z * 0.31f + 8.9f) - 0.5f) * 0.14f;
            var track = Mathf.InverseLerp(1.7f, 6f, Mathf.Abs(x));
            var prologue = Mathf.InverseLerp(10f, 18f, Vector2.Distance(new Vector2(x, z), PrologueSpot));
            var grave = Mathf.InverseLerp(4f, 10f, Vector2.Distance(new Vector2(x, z), new Vector2(Grave.x, Grave.z)));
            return n * Mathf.Min(track, Mathf.Min(prologue, grave));
        }

        private static float TrackY(float x, float z)
        {
            var a = Mathf.Abs(x);
            return a < 1.25f ? 0.28f : a < 1.6f ? 0.16f : GroundY(x, z);
        }

        private static bool Blocked(List<Vector3> zones, float x, float z)
        {
            foreach (var zone in zones)
            {
                var dx = x - zone.x;
                var dz = z - zone.y;
                if (dx * dx + dz * dz < zone.z * zone.z)
                    return true;
            }

            return false;
        }

        private static Transform Pivot(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        private static GameObject Emit(Transform parent, string name, DetailMesh mesh, bool shadows)
        {
            var unityMesh = mesh.ToMesh(name, out var materials);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = mesh.Origin;
            go.AddComponent<MeshFilter>().sharedMesh = unityMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Part(Transform parent, string name, System.Action<DetailMesh> build, bool shadows = true)
        {
            var mesh = new DetailMesh(Vector3.zero);
            build(mesh);
            return Emit(parent, name, mesh, shadows);
        }

        private sealed class Stage
        {
            public Camera camera;
            public Transform world;
            public Volume volume;
            public Vignette vignette;
            public float vignetteBase;
            public Mesh quad;

            public Overlay Screen(string name, Material material, float distance)
            {
                var h = 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.12f;
                return new Overlay(this, name, material, distance, new Vector2(h * Width / Height, h));
            }

            public void SetVignette(float extra)
            {
                if (vignette != null)
                    vignette.intensity.Override(Mathf.Clamp01(vignetteBase + extra));
            }
        }

        private sealed class Overlay
        {
            private readonly MeshRenderer renderer;
            public readonly Material material;

            public Overlay(Stage stage, string name, Material material, float distance, Vector2 size)
            {
                this.material = material;
                var go = new GameObject(name);
                go.transform.SetParent(stage.camera.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, distance);
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = stage.quad;
                renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
            }

            public void Set(Color color)
            {
                material.SetColor("_Color", color);
                renderer.enabled = color.a > 0.002f;
            }

            public void Set(Color color, float progress)
            {
                material.SetFloat("_Progress", progress);
                Set(progress > 0.0001f ? color : Color.clear);
            }
        }

        private static Mesh QuadMesh()
        {
            var mesh = new Mesh { name = "VideoOverlay" };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            var white = new Color32(255, 255, 255, 255);
            mesh.colors32 = new[] { white, white, white, white };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            return mesh;
        }

        private static Material OverlayMaterial(int queue)
        {
            var material = new Material(Shader.Find("Vesper/Overlay")) { renderQueue = queue };
            material.SetFloat("_UseAlpha", 0f);
            material.SetColor("_Color", Color.clear);
            return material;
        }

        private static Material BloodMaterial(Texture color, Texture timing, int queue)
        {
            var material = new Material(Shader.Find("Vesper/OverlayBlood")) { renderQueue = queue };
            material.SetTexture("_MainTex", color);
            material.SetTexture("_TimeTex", timing);
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Progress", 0f);
            return material;
        }

        private static Stage BuildStage(Shot shot)
        {
            var stage = new Stage { quad = QuadMesh() };
            stage.world = new GameObject("World").transform;
            var keepouts = new List<Vector3> { new Vector3(Grave.x, Grave.z, 5f) };
            shot.Keepouts(keepouts);
            BuildGround(stage.world);
            BuildTrack(stage.world);
            BuildTrees(stage.world, keepouts);
            BuildUndergrowth(stage.world, shot);

            var preset = AtmosphereBuilder.Night;
            var values = preset != null ? preset.values : AtmosphereValues.Default;
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.Soft;
            moon.shadowBias = 0.05f;
            moon.shadowNormalBias = 0.4f;
            var sky = AtmosphereBuilder.SkyMaterial();
            AtmosphereApplier.ApplyRender(values, sky != null ? new Material(sky) : null, moon, AtmosphereBuilder.Reflection());
            DynamicGI.UpdateEnvironment();

            var profile = AtmosphereApplier.CreateProfile();
            AtmosphereApplier.ApplyProfile(profile, values);
            stage.volume = new GameObject("Grade").AddComponent<Volume>();
            stage.volume.isGlobal = true;
            stage.volume.priority = 10f;
            stage.volume.weight = 1f;
            stage.volume.sharedProfile = profile;
            if (profile.TryGet(out Vignette vignette))
            {
                stage.vignette = vignette;
                stage.vignetteBase = values.vignette;
            }

            var camera = new GameObject("VideoCamera").AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 400f;
            camera.allowHDR = true;
            camera.allowMSAA = true;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
            data.dithering = true;
            data.renderShadows = true;
            data.volumeLayerMask = ~0;
            stage.camera = camera;
            return stage;
        }

        private static void BuildGround(Transform root)
        {
            const float cell = 1.5f;
            const int nx = 120;
            const int nz = 130;
            const float x0 = -90f;
            const float z0 = -75f;
            var m = new DetailMesh(Vector3.zero);
            var index = new int[(nx + 1) * (nz + 1)];
            for (var j = 0; j <= nz; j++)
            for (var i = 0; i <= nx; i++)
            {
                var x = x0 + i * cell;
                var z = z0 + j * cell;
                var normal = new Vector3(GroundY(x - 0.5f, z) - GroundY(x + 0.5f, z), 1f, GroundY(x, z - 0.5f) - GroundY(x, z + 0.5f)).normalized;
                m.Tint = Color.Lerp(new Color(0.8f, 0.78f, 0.75f), new Color(1.05f, 1f, 0.95f), Mathf.PerlinNoise(x * 0.13f + 3f, z * 0.13f + 1f));
                index[j * (nx + 1) + i] = m.Point(new Vector3(x, GroundY(x, z), z), normal, new Vector2(x, z) * 0.25f);
            }

            for (var j = 0; j < nz; j++)
            for (var i = 0; i < nx; i++)
            {
                var a = index[j * (nx + 1) + i];
                var b = index[j * (nx + 1) + i + 1];
                var c = index[(j + 1) * (nx + 1) + i];
                var d = index[(j + 1) * (nx + 1) + i + 1];
                m.Face(DetailMat.Dirt, a, c, b, Vector3.up);
                m.Face(DetailMat.Dirt, b, c, d, Vector3.up);
            }

            Emit(root, "Ground", m, false);
        }

        private static void BuildTrack(Transform root)
        {
            const float from = -75f;
            const float to = 120f;
            const float length = to - from;
            const float mid = (from + to) * 0.5f;
            var bed = new DetailMesh(Vector3.zero);
            bed.Tint = new Color(0.8f, 0.8f, 0.78f);
            bed.Box(DetailMat.Rock, new Vector3(0f, 0.06f, mid), Quaternion.identity, new Vector3(3.2f, 0.2f, length));
            bed.Tint = new Color(0.7f, 0.68f, 0.66f);
            bed.Box(DetailMat.Rock, new Vector3(0f, -0.02f, mid), Quaternion.identity, new Vector3(4f, 0.12f, length));
            var random = new System.Random(5501);
            for (var z = from; z < to; z += 0.6f)
            {
                bed.Tint = Color.Lerp(new Color(0.6f, 0.58f, 0.55f), new Color(0.95f, 0.9f, 0.85f), (float)random.NextDouble());
                bed.Box(DetailMat.Wood, new Vector3(DetailKit.Range(random, -0.04f, 0.04f), 0.22f, z + DetailKit.Range(random, -0.03f, 0.03f)),
                    Quaternion.Euler(0f, DetailKit.Range(random, -2.5f, 2.5f), 0f), new Vector3(2.5f, 0.12f, 0.24f));
            }

            Emit(root, "Trackbed", bed, true);
            var rails = new DetailMesh(Vector3.zero);
            foreach (var x in new[] { -0.76f, 0.76f })
            {
                rails.Box(DetailMat.Rust, new Vector3(x, 0.355f, mid), Quaternion.identity, new Vector3(0.075f, 0.15f, length));
                rails.Box(DetailMat.Rust, new Vector3(x, 0.29f, mid), Quaternion.identity, new Vector3(0.15f, 0.025f, length));
                rails.Box(DetailMat.Metal, new Vector3(x, 0.438f, mid), Quaternion.identity, new Vector3(0.07f, 0.018f, length));
            }

            Emit(root, "Rails", rails, true);
        }

        private static void BuildTrees(Transform root, List<Vector3> keepouts)
        {
            var random = new System.Random(9137);
            var cells = new Dictionary<long, LodCells.Cell>();

            LodCells.Cell CellAt(Vector3 p)
            {
                var key = (long)Mathf.FloorToInt(p.x / 18f) * 100000 + Mathf.FloorToInt(p.z / 18f);
                if (!cells.TryGetValue(key, out var cell))
                {
                    cell = new LodCells.Cell { high = new DetailMesh(Vector3.zero), small = new DetailMesh(Vector3.zero), low = new DetailMesh(Vector3.zero) };
                    cells[key] = cell;
                }

                return cell;
            }

            var hide = new Vector3(8.9f, GroundY(8.9f, 10.6f), 10.6f);
            TreeKit.Pine(CellAt(hide), hide, Quaternion.Euler(0f, 40f, 1.5f), 14f, 0.32f, 2.2f, 6);
            var framing = new[] { new Vector3(-4.6f, 0f, 9f), new Vector3(10.5f, 0f, 4f), new Vector3(6.6f, 0f, -24.5f), new Vector3(-5.2f, 0f, -19f) };
            foreach (var f in framing)
            {
                var g = new Vector3(f.x, GroundY(f.x, f.z), f.z);
                TreeKit.Pine(CellAt(g), g, Quaternion.Euler(1f, f.x * 37f, -1f), 15f, 0.3f, 2.1f, 6);
            }

            for (var i = 0; i < 560; i++)
            {
                var side = random.NextDouble() < 0.5 ? -1f : 1f;
                var x = side * DetailKit.Range(random, 4.2f, 50f);
                var z = DetailKit.Range(random, -60f, 110f);
                var rotation = Quaternion.Euler(DetailKit.Range(random, -2.5f, 2.5f), DetailKit.Range(random, 0f, 360f), DetailKit.Range(random, -2.5f, 2.5f));
                var dead = DetailKit.Chance(random, 0.14f);
                var height = dead ? DetailKit.Range(random, 6f, 12f) : DetailKit.Range(random, 9f, 17f);
                var radius = dead ? DetailKit.Range(random, 0.14f, 0.28f) : DetailKit.Range(random, 0.18f, 0.34f);
                var crown = dead ? DetailKit.Range(random, 1.5f, 3f) : DetailKit.Range(random, 1.4f, 2.6f);
                var broken = DetailKit.Chance(random, 0.4f);
                var tiers = random.Next(5, 8);
                if (Blocked(keepouts, x, z))
                    continue;
                var ground = new Vector3(x, GroundY(x, z), z);
                if (dead)
                    TreeKit.Dead(CellAt(ground), random, ground, rotation, height, radius, crown, broken, false);
                else
                    TreeKit.Pine(CellAt(ground), ground, rotation, height, radius, crown, tiers);
            }

            var group = Pivot(root, "Forest", Vector3.zero);
            var keys = new List<long>(cells.Keys);
            keys.Sort();
            foreach (var key in keys)
            {
                var cell = cells[key];
                if (!cell.high.IsEmpty)
                    Emit(group, $"Trees_{key}", cell.high, true);
                if (!cell.small.IsEmpty)
                    Emit(group, $"Twigs_{key}", cell.small, false);
            }
        }

        private static void BuildUndergrowth(Transform root, Shot shot)
        {
            var random = new System.Random(4421);
            var clear = new List<Vector3>();
            shot.Clearings(clear);
            var m = new DetailMesh(Vector3.zero);

            void Scatter(Vector2 center, float radius, int grass, int ferns, int shrubs)
            {
                for (var i = 0; i < grass + ferns + shrubs; i++)
                {
                    var a = DetailKit.Range(random, 0f, Mathf.PI * 2f);
                    var r = radius * Mathf.Sqrt((float)random.NextDouble());
                    var x = center.x + Mathf.Cos(a) * r;
                    var z = center.y + Mathf.Sin(a) * r;
                    var size = DetailKit.Range(random, 0.3f, 0.65f);
                    var tint = TreeKit.GrassTint(random);
                    if (Mathf.Abs(x) < 1.8f || Blocked(clear, x, z))
                        continue;
                    var ground = new Vector3(x, GroundY(x, z), z);
                    if (i < grass)
                        TreeKit.Grass(m, random, ground, size, tint);
                    else if (i < grass + ferns)
                        TreeKit.Fern(m, random, ground, size, tint);
                    else
                        TreeKit.DeadShrub(m, random, ground, size + 0.2f);
                }
            }

            Scatter(PrologueSpot, 16f, 900, 110, 40);
            Scatter(new Vector2(Grave.x, Grave.z), 11f, 520, 60, 24);
            Scatter(new Vector2(0f, 40f), 40f, 900, 60, 40);
            Emit(root, "Undergrowth", m, false);
        }

        private static DetailMesh PistolMesh()
        {
            var method = typeof(Vesper.EditorCombat.PistolBuilder).GetMethod("PistolMesh", BindingFlags.NonPublic | BindingFlags.Static);
            if (method != null && method.Invoke(null, null) is DetailMesh mesh)
                return mesh;
            Debug.LogWarning("[VideoRender] Нет PistolBuilder.PistolMesh — стоит упрощённый пистолет.");
            var m = new DetailMesh(Vector3.zero);
            m.Box(DetailMat.Metal, new Vector3(0f, 0.017f, 0.03f), Quaternion.identity, new Vector3(0.026f, 0.03f, 0.18f));
            m.Box(DetailMat.DarkPaint, new Vector3(0f, -0.052f, -0.052f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.026f, 0.095f, 0.036f));
            return m;
        }

        private static Transform Pistol(Transform parent, string name)
        {
            var pivot = Pivot(parent, name, Vector3.zero);
            Emit(pivot, "Model", PistolMesh(), true);
            return Pivot(pivot, "Muzzle", new Vector3(0f, 0.012f, 0.118f));
        }

        private static Light Lantern(Transform parent, string name, Vector3 local, float intensity)
        {
            var pivot = Pivot(parent, name, local);
            Part(pivot, "Body", m =>
            {
                m.Tint = new Color(0.8f, 0.8f, 0.75f);
                m.Box(DetailMat.Rust, new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(0.12f, 0.02f, 0.12f));
                m.Box(DetailMat.Rust, new Vector3(0f, 0.19f, 0f), Quaternion.identity, new Vector3(0.11f, 0.02f, 0.11f));
                foreach (var x in new[] { -0.05f, 0.05f })
                foreach (var z in new[] { -0.05f, 0.05f })
                    m.Box(DetailMat.Rust, new Vector3(x, 0.1f, z), Quaternion.identity, new Vector3(0.012f, 0.17f, 0.012f));
                m.Tint = Color.white;
                m.Cylinder(DetailMat.LampGlow, new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.17f, 0f), 0.038f, 0.034f, 10);
                m.Tube(DetailMat.Metal, new[] { new Vector3(-0.05f, 0.2f, 0f), new Vector3(-0.03f, 0.27f, 0f), new Vector3(0.03f, 0.27f, 0f), new Vector3(0.05f, 0.2f, 0f) }, 0.004f, 5);
            });
            var light = Pivot(pivot, "Light", new Vector3(0f, 0.12f, 0f)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.intensity = intensity;
            light.range = 5.5f;
            light.shadows = LightShadows.None;
            return light;
        }

        private static Light Flash(Transform parent, string name)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.55f);
            light.range = 14f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }

        private sealed class Figure
        {
            public Transform root;
            public Transform hips;
            public Transform spine;
            public Transform head;
            public Transform shoulderL;
            public Transform shoulderR;
            public Transform elbowL;
            public Transform elbowR;
            public Transform handL;
            public Transform handR;
            public Transform hipL;
            public Transform hipR;
            public Transform kneeL;
            public Transform kneeR;

            public Vector3 HeadPoint => head.TransformPoint(0f, 0.1f, 0.06f);
        }

        private static Figure BuildFigure(Transform parent)
        {
            var f = new Figure();
            f.root = Pivot(parent, "Companion", Vector3.zero);
            f.hips = Pivot(f.root, "Hips", new Vector3(0f, 0.95f, 0f));
            f.spine = Pivot(f.hips, "Spine", Vector3.zero);
            Part(f.hips, "Pelvis", m =>
            {
                m.Tint = Pants;
                m.Blob(DetailMat.DarkPaint, new Vector3(0f, -0.02f, 0f), Quaternion.identity, new Vector3(0.17f, 0.12f, 0.12f), 9301, 0.05f, 5, 10, false);
            });
            Part(f.spine, "Torso", m =>
            {
                m.Tint = Jacket;
                m.Blob(DetailMat.DarkPaint, new Vector3(0f, 0.28f, 0f), Quaternion.identity, new Vector3(0.21f, 0.31f, 0.14f), 9302, 0.06f, 6, 12, false);
                m.Cylinder(DetailMat.DarkPaint, new Vector3(0f, 0.54f, 0f), new Vector3(0f, 0.65f, 0.01f), 0.075f, 0.062f, 8);
                m.Tint = Glove;
                m.Box(DetailMat.DarkPaint, new Vector3(0f, 0.31f, -0.17f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.3f, 0.38f, 0.14f));
                m.Box(DetailMat.Cable, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.36f, 0.05f, 0.25f));
                foreach (var x in new[] { -0.11f, 0.11f })
                    m.Box(DetailMat.Cable, new Vector3(x, 0.38f, -0.02f), Quaternion.Euler(0f, 0f, x * 30f), new Vector3(0.03f, 0.5f, 0.3f));
            });
            f.head = Pivot(f.spine, "Head", new Vector3(0f, 0.64f, 0.01f));
            Part(f.head, "Hood", m =>
            {
                m.Tint = new Color(0.45f, 0.47f, 0.42f);
                m.Blob(DetailMat.DarkPaint, new Vector3(0f, 0.12f, -0.025f), Quaternion.identity, new Vector3(0.128f, 0.138f, 0.13f), 9303, 0.05f, 6, 12, false);
                m.Tint = new Color(0.55f, 0.4f, 0.33f);
                m.Blob(DetailMat.DarkPaint, new Vector3(0f, 0.1f, 0.06f), Quaternion.identity, new Vector3(0.085f, 0.1f, 0.075f), 9304, 0.04f, 6, 10, false);
                m.Tint = new Color(0.3f, 0.28f, 0.27f);
                foreach (var x in new[] { -0.032f, 0.032f })
                    m.Blob(DetailMat.Cable, new Vector3(x, 0.12f, 0.128f), Quaternion.identity, new Vector3(0.013f, 0.008f, 0.006f), 9305, 0f, 3, 6, false);
            });

            foreach (var side in new[] { -1f, 1f })
            {
                var name = side < 0f ? "L" : "R";
                var shoulder = Pivot(f.spine, "Shoulder_" + name, new Vector3(side * 0.22f, 0.5f, 0f));
                Part(shoulder, "UpperArm_" + name, m =>
                {
                    m.Tint = Jacket;
                    m.Blob(DetailMat.DarkPaint, Vector3.zero, Quaternion.identity, new Vector3(0.075f, 0.07f, 0.075f), 9306, 0.05f, 4, 8, false);
                    m.Cylinder(DetailMat.DarkPaint, new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.29f, 0f), 0.066f, 0.056f, 8);
                });
                var elbow = Pivot(shoulder, "Elbow_" + name, new Vector3(0f, -0.29f, 0f));
                Part(elbow, "Forearm_" + name, m =>
                {
                    m.Tint = Jacket;
                    m.Cylinder(DetailMat.DarkPaint, new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.26f, 0f), 0.056f, 0.047f, 8);
                });
                var hand = Pivot(elbow, "Hand_" + name, new Vector3(0f, -0.27f, 0f));
                Part(hand, "Glove_" + name, m =>
                {
                    m.Tint = Glove;
                    m.Blob(DetailMat.DarkPaint, new Vector3(0f, -0.04f, 0.01f), Quaternion.identity, new Vector3(0.045f, 0.06f, 0.032f), 9310, 0.1f, 4, 8, false);
                });
                var hip = Pivot(f.hips, "Hip_" + name, new Vector3(side * 0.1f, -0.05f, 0f));
                Part(hip, "Thigh_" + name, m =>
                {
                    m.Tint = Pants;
                    m.Cylinder(DetailMat.DarkPaint, new Vector3(0f, 0.03f, 0f), new Vector3(0f, -0.44f, 0f), 0.082f, 0.066f, 8);
                });
                var knee = Pivot(hip, "Knee_" + name, new Vector3(0f, -0.44f, 0f));
                Part(knee, "Shin_" + name, m =>
                {
                    m.Tint = Pants;
                    m.Cylinder(DetailMat.DarkPaint, new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.4f, 0f), 0.064f, 0.055f, 8);
                    m.Tint = Glove;
                    m.Box(DetailMat.Cable, new Vector3(0f, -0.45f, 0.04f), Quaternion.identity, new Vector3(0.11f, 0.09f, 0.27f));
                });
                if (side < 0f)
                {
                    f.shoulderL = shoulder;
                    f.elbowL = elbow;
                    f.handL = hand;
                    f.hipL = hip;
                    f.kneeL = knee;
                }
                else
                {
                    f.shoulderR = shoulder;
                    f.elbowR = elbow;
                    f.handR = hand;
                    f.hipR = hip;
                    f.kneeR = knee;
                }
            }

            return f;
        }

        private struct Stance
        {
            public float hipsY;
            public float spineX;
            public float spineY;
            public float headX;
            public float headY;
            public float shL;
            public float shR;
            public float shLz;
            public float shRz;
            public float elL;
            public float elR;
            public float hipL;
            public float hipR;
            public float kneeL;
            public float kneeR;

            public static Stance Stand => new Stance { hipsY = 0.95f, shLz = -6f, shRz = 6f, elL = -10f, elR = -10f, kneeL = 3f, kneeR = 3f };

            public static Stance Walk(float phase, float amount)
            {
                var s = Stand;
                var sin = Mathf.Sin(phase);
                s.hipL = -24f * sin * amount;
                s.hipR = 24f * sin * amount;
                s.kneeL = 3f + 30f * amount * Mathf.Max(0f, Mathf.Sin(phase + 1.3f));
                s.kneeR = 3f + 30f * amount * Mathf.Max(0f, Mathf.Sin(phase + 1.3f + Mathf.PI));
                s.shL = 16f * sin * amount;
                s.shR = -16f * sin * amount;
                s.hipsY = 0.95f - 0.025f * amount * Mathf.Abs(Mathf.Cos(phase));
                s.spineX = 5f * amount;
                return s;
            }

            public static Stance Aim
            {
                get
                {
                    var s = Stand;
                    s.shR = -86f;
                    s.elR = 0f;
                    s.shRz = 0f;
                    s.spineY = -14f;
                    s.headX = 4f;
                    s.shL = -22f;
                    s.elL = -30f;
                    return s;
                }
            }

            public static Stance Kneel(float lean) => new Stance
            {
                hipsY = 0.5f, spineX = lean, headX = 22f, shL = -58f, shR = -64f, shLz = -4f, shRz = 4f, elL = -26f, elR = -18f,
                hipL = -82f, hipR = -70f, kneeL = 118f, kneeR = 104f
            };

            public static Stance Lerp(Stance a, Stance b, float k) => new Stance
            {
                hipsY = Mathf.Lerp(a.hipsY, b.hipsY, k),
                spineX = Mathf.Lerp(a.spineX, b.spineX, k),
                spineY = Mathf.Lerp(a.spineY, b.spineY, k),
                headX = Mathf.Lerp(a.headX, b.headX, k),
                headY = Mathf.Lerp(a.headY, b.headY, k),
                shL = Mathf.Lerp(a.shL, b.shL, k),
                shR = Mathf.Lerp(a.shR, b.shR, k),
                shLz = Mathf.Lerp(a.shLz, b.shLz, k),
                shRz = Mathf.Lerp(a.shRz, b.shRz, k),
                elL = Mathf.Lerp(a.elL, b.elL, k),
                elR = Mathf.Lerp(a.elR, b.elR, k),
                hipL = Mathf.Lerp(a.hipL, b.hipL, k),
                hipR = Mathf.Lerp(a.hipR, b.hipR, k),
                kneeL = Mathf.Lerp(a.kneeL, b.kneeL, k),
                kneeR = Mathf.Lerp(a.kneeR, b.kneeR, k)
            };

            public void Apply(Figure f)
            {
                f.hips.localPosition = new Vector3(0f, hipsY, 0f);
                f.spine.localRotation = Quaternion.Euler(spineX, spineY, 0f);
                f.head.localRotation = Quaternion.Euler(headX, headY, 0f);
                f.shoulderL.localRotation = Quaternion.Euler(shL, 0f, shLz);
                f.shoulderR.localRotation = Quaternion.Euler(shR, 0f, shRz);
                f.elbowL.localRotation = Quaternion.Euler(elL, 0f, 0f);
                f.elbowR.localRotation = Quaternion.Euler(elR, 0f, 0f);
                f.hipL.localRotation = Quaternion.Euler(hipL, 0f, 0f);
                f.hipR.localRotation = Quaternion.Euler(hipR, 0f, 0f);
                f.kneeL.localRotation = Quaternion.Euler(kneeL, 0f, 0f);
                f.kneeR.localRotation = Quaternion.Euler(kneeR, 0f, 0f);
            }
        }

        private sealed class Beast
        {
            public Transform root;
            public Transform visual;
            public Transform spine;
            public Transform neck;
            public Transform head;
            public Transform jaw;
            public Transform shoulderL;
            public Transform shoulderR;
            public Transform elbowL;
            public Transform elbowR;
            public Transform hipL;
            public Transform hipR;
            public Transform kneeL;
            public Transform kneeR;

            public Vector3 Chest => spine.TransformPoint(0f, 0.25f, 0.45f);
            public Vector3 HeadPoint => head.TransformPoint(0f, 0.02f, 0.12f);

            public static Beast Spawn(Transform parent)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MutantPrefabBuilder.PrefabPath);
                if (prefab == null)
                {
                    var built = MutantPrefabBuilder.Build();
                    prefab = built != null ? built.gameObject : null;
                }

                if (prefab == null)
                    throw new System.InvalidOperationException("нет префаба мутанта " + MutantPrefabBuilder.PrefabPath);
                var go = (GameObject)Object.Instantiate(prefab, parent);
                go.name = "Mutant";
                var b = new Beast { root = go.transform };
                b.visual = Find(b.root, "Visual");
                b.spine = Find(b.root, "SpineBone");
                b.neck = Find(b.root, "NeckBone");
                b.head = Find(b.root, "HeadBone");
                b.jaw = Find(b.root, "JawBone");
                b.shoulderL = Find(b.root, "Shoulder_L");
                b.shoulderR = Find(b.root, "Shoulder_R");
                b.elbowL = Find(b.root, "Elbow_L");
                b.elbowR = Find(b.root, "Elbow_R");
                b.hipL = Find(b.root, "Hip_L");
                b.hipR = Find(b.root, "Hip_R");
                b.kneeL = Find(b.root, "Knee_L");
                b.kneeR = Find(b.root, "Knee_R");
                return b;
            }

            private static Transform Find(Transform root, string name)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name)
                        return t;
                }

                throw new System.InvalidOperationException("в префабе мутанта нет кости " + name);
            }

            public void Pose(float drop, float spineX, float spineY, float neckX, float jawX, float shL, float shR, float elL, float elR, float thighL, float thighR, float shinL, float shinR)
            {
                visual.localPosition = new Vector3(0f, drop, 0f);
                spine.localRotation = Quaternion.Euler(spineX, spineY, 0f);
                neck.localRotation = Quaternion.Euler(neckX, 0f, 0f);
                jaw.localRotation = Quaternion.Euler(jawX, 0f, 0f);
                shoulderL.localRotation = Quaternion.Euler(shL, 0f, -8f);
                shoulderR.localRotation = Quaternion.Euler(shR, 0f, 8f);
                elbowL.localRotation = Quaternion.Euler(elL, 0f, 0f);
                elbowR.localRotation = Quaternion.Euler(elR, 0f, 0f);
                hipL.localRotation = Quaternion.Euler(thighL, 0f, 0f);
                hipR.localRotation = Quaternion.Euler(thighR, 0f, 0f);
                kneeL.localRotation = Quaternion.Euler(shinL, 0f, 0f);
                kneeR.localRotation = Quaternion.Euler(shinR, 0f, 0f);
            }
        }

        private struct Cue
        {
            public string clip;
            public float time;
            public float gain;
            public float pan;

            public Cue(string clip, float time, float gain, float pan = 0f)
            {
                this.clip = clip;
                this.time = time;
                this.gain = gain;
                this.pan = pan;
            }
        }

        private static float[] Mix(List<Cue> cues, int frames)
        {
            var length = frames * SamplesPerFrame;
            var mix = new float[length * 2];
            var cache = new Dictionary<string, float[]>();
            var layout = new Dictionary<string, Vector2Int>();
            foreach (var cue in cues)
            {
                if (!cache.TryGetValue(cue.clip, out var data))
                {
                    data = LoadWav(cue.clip, out var channels, out var rate);
                    cache[cue.clip] = data;
                    layout[cue.clip] = new Vector2Int(channels, rate);
                }

                if (data == null)
                    continue;
                var channelCount = layout[cue.clip].x;
                var source = data.Length / channelCount;
                var step = layout[cue.clip].y / (double)SampleRate;
                var start = Mathf.RoundToInt(cue.time * SampleRate);
                var left = cue.gain * Mathf.Min(1f, 1f - cue.pan);
                var right = cue.gain * Mathf.Min(1f, 1f + cue.pan);
                for (var i = 0;; i++)
                {
                    var o = start + i;
                    if (o >= length)
                        break;
                    var position = i * step;
                    var p = (int)position;
                    if (p + 1 >= source)
                        break;
                    if (o < 0)
                        continue;
                    var k = (float)(position - p);
                    var l = Mathf.Lerp(data[p * channelCount], data[(p + 1) * channelCount], k);
                    var r = channelCount > 1 ? Mathf.Lerp(data[p * channelCount + 1], data[(p + 1) * channelCount + 1], k) : l;
                    mix[o * 2] += l * left;
                    mix[o * 2 + 1] += r * right;
                }
            }

            for (var i = 0; i < mix.Length; i++)
                mix[i] = (float)System.Math.Tanh(mix[i] * 0.9f);
            return mix;
        }

        private static float[] LoadWav(string name, out int channels, out int rate)
        {
            channels = 1;
            rate = SampleRate;
            var path = Path.GetFullPath($"{AudioFolder}/{name}.wav");
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[VideoRender] Нет звука {path} — в дорожке пропущен.");
                return null;
            }

            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 44 || System.Text.Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || System.Text.Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
            {
                Debug.LogWarning($"[VideoRender] {name}.wav не WAV — пропущен.");
                return null;
            }

            var format = 1;
            var bits = 16;
            var offset = 12;
            var dataStart = -1;
            var dataLength = 0;
            while (offset + 8 <= bytes.Length)
            {
                var id = System.Text.Encoding.ASCII.GetString(bytes, offset, 4);
                var size = System.BitConverter.ToInt32(bytes, offset + 4);
                var body = offset + 8;
                if (id == "fmt ")
                {
                    format = System.BitConverter.ToUInt16(bytes, body);
                    channels = System.BitConverter.ToUInt16(bytes, body + 2);
                    rate = System.BitConverter.ToInt32(bytes, body + 4);
                    bits = System.BitConverter.ToUInt16(bytes, body + 14);
                }
                else if (id == "data")
                {
                    dataStart = body;
                    dataLength = Mathf.Min(size, bytes.Length - body);
                    break;
                }

                offset = body + size + (size & 1);
            }

            if (dataStart < 0 || channels < 1 || bits < 8 || rate <= 0)
            {
                Debug.LogWarning($"[VideoRender] {name}.wav: не понял формат — пропущен.");
                return null;
            }

            var stride = bits / 8;
            var count = dataLength / stride;
            count -= count % channels;
            var samples = new float[count];
            for (var i = 0; i < count; i++)
            {
                var p = dataStart + i * stride;
                samples[i] = format == 3 && bits == 32 ? System.BitConverter.ToSingle(bytes, p)
                    : bits == 16 ? System.BitConverter.ToInt16(bytes, p) / 32768f
                    : bits == 24 ? (bytes[p] | (bytes[p + 1] << 8) | ((sbyte)bytes[p + 2] << 16)) / 8388608f
                    : bits == 32 ? System.BitConverter.ToInt32(bytes, p) / 2147483648f
                    : (bytes[p] - 128) / 128f;
            }

            return samples;
        }

        private static void SplatterTextures(out Texture2D color, out Texture2D timing)
        {
            const int w = 960;
            const int h = 540;
            var cover = new float[w * h];
            var time = new float[w * h];
            for (var i = 0; i < time.Length; i++)
                time[i] = 1f;
            var random = new System.Random(6131);
            var center = new Vector2(1.3f, 0.6f);

            void Disc(Vector2 c, float r, float t0)
            {
                var x0 = Mathf.Max(0, Mathf.FloorToInt((c.x - r * 1.3f) * h));
                var x1 = Mathf.Min(w - 1, Mathf.CeilToInt((c.x + r * 1.3f) * h));
                var y0 = Mathf.Max(0, Mathf.FloorToInt((c.y - r * 1.3f) * h));
                var y1 = Mathf.Min(h - 1, Mathf.CeilToInt((c.y + r * 1.3f) * h));
                for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x / (float)h, y / (float)h);
                    var d = Vector2.Distance(p, c) / r;
                    d *= 1f + (Mathf.PerlinNoise(x * 0.045f + c.x * 31f, y * 0.045f + c.y * 17f) - 0.5f) * 0.5f;
                    if (d >= 1f)
                        continue;
                    var i = y * w + x;
                    cover[i] = Mathf.Max(cover[i], 1f - d);
                    time[i] = Mathf.Min(time[i], t0 + 0.08f * d * r / 0.16f);
                }
            }

            void Drip(Vector2 top, float length, float width, float t0)
            {
                var x0 = Mathf.Max(0, Mathf.FloorToInt((top.x - width * 3f) * h));
                var x1 = Mathf.Min(w - 1, Mathf.CeilToInt((top.x + width * 3f) * h));
                var y0 = Mathf.Max(0, Mathf.FloorToInt((top.y - length - width * 3f) * h));
                var y1 = Mathf.Min(h - 1, Mathf.CeilToInt(top.y * h));
                for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x / (float)h, y / (float)h);
                    var along = Mathf.Clamp01((top.y - p.y) / length);
                    var wobble = Mathf.Sin(along * 9f + top.x * 40f) * width * 0.6f;
                    var radius = width * Mathf.Lerp(1f, 0.6f, along) + (along > 0.93f ? width * 0.9f : 0f);
                    var d = Mathf.Abs(p.x - top.x - wobble) / radius;
                    if (p.y > top.y || p.y < top.y - length - radius || d >= 1f)
                        continue;
                    var i = y * w + x;
                    cover[i] = Mathf.Max(cover[i], (1f - d) * 0.9f);
                    time[i] = Mathf.Min(time[i], t0 + (1f - t0) * along);
                }
            }

            Disc(center, 0.17f, 0f);
            Disc(center + new Vector2(0.09f, -0.06f), 0.11f, 0.02f);
            for (var i = 0; i < 16; i++)
            {
                var a = DetailKit.Range(random, 0f, Mathf.PI * 2f);
                var d = DetailKit.Range(random, 0.1f, 0.34f);
                Disc(center + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d * 0.8f), DetailKit.Range(random, 0.025f, 0.075f), d * 0.5f);
            }

            for (var i = 0; i < 12; i++)
            {
                var a = DetailKit.Range(random, 0f, Mathf.PI * 2f);
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var reach = DetailKit.Range(random, 0.25f, 0.6f);
                for (var k = 0; k < 10; k++)
                {
                    var along = 0.14f + reach * k / 10f;
                    Disc(center + dir * along, 0.028f * (1f - k / 11f), Mathf.Min(0.3f, along * 0.45f));
                }
            }

            for (var i = 0; i < 70; i++)
            {
                var a = DetailKit.Range(random, 0f, Mathf.PI * 2f);
                var d = DetailKit.Range(random, 0.18f, 1f);
                Disc(center + new Vector2(Mathf.Cos(a) * d * 1.2f, Mathf.Sin(a) * d * 0.7f), DetailKit.Range(random, 0.004f, 0.02f), Mathf.Min(0.3f, d * 0.3f));
            }

            for (var i = 0; i < 9; i++)
            {
                var top = center + new Vector2(DetailKit.Range(random, -0.24f, 0.24f), DetailKit.Range(random, -0.12f, 0.02f));
                Drip(top, DetailKit.Range(random, 0.15f, 0.5f), DetailKit.Range(random, 0.005f, 0.011f), 0.32f);
            }

            color = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Video_BloodSplatter", wrapMode = TextureWrapMode.Clamp };
            timing = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { name = "Video_BloodSplatter_Time", wrapMode = TextureWrapMode.Clamp };
            var colors = new Color32[w * h];
            var times = new Color32[w * h];
            for (var i = 0; i < colors.Length; i++)
            {
                var f = cover[i];
                var alpha = Mathf.SmoothStep(0f, 1f, f * 7f);
                var c = Color.Lerp(new Color(0.3f, 0.015f, 0.01f), new Color(0.09f, 0f, 0f), Mathf.Clamp01(f * 1.8f));
                c.a = alpha * 0.96f;
                colors[i] = c;
                var tt = (byte)Mathf.RoundToInt(Mathf.Clamp01(time[i]) * 255f);
                times[i] = new Color32(tt, tt, tt, 255);
            }

            color.SetPixels32(colors);
            color.Apply(false);
            timing.SetPixels32(times);
            timing.Apply(false);
        }

        private abstract class Shot
        {
            protected Stage stage;

            public abstract string Id { get; }
            public abstract float Seconds { get; }
            public abstract float[] Stills { get; }
            public abstract void Keepouts(List<Vector3> list);
            public abstract void Clearings(List<Vector3> list);
            public abstract void Build(Stage target);
            public abstract void Pose(float t);
            public abstract List<Cue> Cues();
        }

        private sealed class Prologue : Shot
        {
            private const float Hit = 3.3f;
            private const float Land = 4.0f;
            private const float ShotA = 6.0f;
            private const float ShotB = 6.4f;
            private const float BeastFall = 6.45f;

            private static readonly Vector3 StandStart = new Vector3(1.9f, 1.65f, -0.6f);
            private static readonly Vector3 StandEnd = new Vector3(1.9f, 1.65f, 0.1f);
            private static readonly Vector3 Lying = new Vector3(1.75f, 0.22f, -0.3f);
            private static readonly Vector3 M0 = new Vector3(8f, 0f, 9.8f);
            private static readonly Vector3 M1 = new Vector3(2.6f, 0f, 2.6f);
            private static readonly Vector3 M2 = new Vector3(2f, 0.25f, 1.3f);
            private static readonly Vector3 M3 = new Vector3(1.85f, 0f, 1.25f);
            private static readonly Vector3 C0 = new Vector3(0.25f, 0.28f, 4.3f);
            private static readonly Vector3 C1 = new Vector3(0.25f, 0.28f, 5.2f);
            private static readonly Vector3 AimSpot = new Vector3(0.35f, 0.28f, 2.6f);
            private static readonly Vector3 KneelSpot = new Vector3(1f, 0.28f, 0f);

            private Beast beast;
            private Figure companion;
            private Transform muzzle;
            private Light muzzleLight;
            private Overlay black;
            private Overlay red;
            private Overlay flash;

            public override string Id => VideoCutscene.PrologueId;
            public override float Seconds => 14f;
            public override float[] Stills => new[] { 1.5f, 2.6f, 3.2f, 3.5f, 3.8f, 4.6f, 5.5f, 6.0f, 6.7f, 7.8f, 9f, 11f, 12.8f };

            public override void Keepouts(List<Vector3> list)
            {
                list.Add(new Vector3(2f, 1f, 4f));
                for (var k = 0f; k <= 1.001f; k += 0.1f)
                {
                    var p = Vector3.Lerp(M0, M1, k);
                    list.Add(new Vector3(p.x, p.z, 1.7f));
                }
            }

            public override void Clearings(List<Vector3> list)
            {
                list.Add(new Vector3(1.8f, 0.3f, 1.4f));
                list.Add(new Vector3(M0.x, M0.z, 0.8f));
                list.Add(new Vector3(Grave.x, Grave.z, 1.8f));
            }

            public override void Build(Stage target)
            {
                stage = target;
                var cast = Pivot(stage.world, "Cast", Vector3.zero);
                beast = Beast.Spawn(cast);
                companion = BuildFigure(cast);
                var gun = Pivot(companion.handR, "Grip", new Vector3(0f, -0.095f, 0.06f));
                gun.localRotation = Quaternion.Euler(90f, 0f, 0f);
                muzzle = Pistol(gun, "Pistol");
                Lantern(companion.handL, "Lantern", new Vector3(0f, -0.3f, 0f), 1.6f);
                muzzleLight = Flash(cast, "MuzzleFlash");
                red = stage.Screen("Hit", OverlayMaterial(4006), 0.1f);
                flash = stage.Screen("Flash", OverlayMaterial(4007), 0.1f);
                black = stage.Screen("Black", OverlayMaterial(4010), 0.1f);
            }

            public override List<Cue> Cues() => new List<Cue>
            {
                new Cue("step_gravel_1", 0.12f, 0.35f, 0.1f),
                new Cue("step_gravel_2", 0.62f, 0.32f, -0.1f),
                new Cue("growl_2", 1f, 0.75f, 0.55f),
                new Cue("mutant_attack_1", 2.7f, 0.95f, 0.3f),
                new Cue("hit_1", Hit, 1f),
                new Cue("hit_2", Land, 0.7f),
                new Cue("struggle", 4.15f, 0.8f),
                new Cue("growl_3", 4.55f, 0.85f, 0.1f),
                new Cue("mutant_attack_2", 5.25f, 0.75f, 0.1f),
                new Cue("gunshot", ShotA, 1f, -0.45f),
                new Cue("mutant_hit_1", ShotA + 0.05f, 0.7f, 0.15f),
                new Cue("gunshot", ShotB, 1f, -0.45f),
                new Cue("mutant_die_1", ShotB + 0.1f, 0.9f, 0.35f),
                new Cue("step_gravel_4", 7.55f, 0.4f, -0.4f),
                new Cue("step_gravel_5", 7.95f, 0.42f, -0.35f),
                new Cue("step_gravel_6", 8.3f, 0.45f, -0.3f)
            };

            private void PoseBeast(float t)
            {
                var hero = new Vector3(StandEnd.x, 0f, StandEnd.z);
                Vector3 position;
                float yaw;
                var roll = 0f;
                if (t < 1.7f)
                {
                    var rise = S(1f, 1.7f, t);
                    position = M0;
                    yaw = Yaw(M0, hero);
                    var jaw = 4f + 26f * S(1f, 1.25f, t) * (1f - S(1.45f, 1.7f, t));
                    beast.Pose(Mathf.Lerp(-0.32f, -0.08f, rise), Mathf.Lerp(36f, 22f, rise), 0f, 6f * Mathf.Sin(t * 3f) - 10f * rise, jaw,
                        Mathf.Lerp(-30f, -40f, rise), Mathf.Lerp(-30f, -40f, rise), -30f, -30f,
                        Mathf.Lerp(-58f, -28f, rise), Mathf.Lerp(-58f, -28f, rise), Mathf.Lerp(84f, 42f, rise), Mathf.Lerp(84f, 42f, rise));
                }
                else if (t < 3.05f)
                {
                    var k = Mathf.InverseLerp(1.7f, 3.05f, t);
                    var e = Mathf.SmoothStep(0f, 1f, k) * 0.35f + k * 0.65f;
                    position = Vector3.Lerp(M0, M1, e);
                    yaw = Yaw(M0, M1);
                    var phase = (t - 1.7f) * 2.8f * Mathf.PI * 2f;
                    var sin = Mathf.Sin(phase);
                    beast.Pose(-0.05f + 0.07f * Mathf.Abs(sin), 28f, 0f, -12f, 26f,
                        -30f - 45f * sin, -30f + 45f * sin, -35f, -35f,
                        -40f * sin, 40f * sin, 30f + 35f * Mathf.Max(0f, Mathf.Sin(phase + 1f)), 30f + 35f * Mathf.Max(0f, Mathf.Sin(phase + 1f + Mathf.PI)));
                }
                else if (t < 3.35f)
                {
                    var k = Mathf.InverseLerp(3.05f, 3.35f, t);
                    position = Vector3.Lerp(M1, M2, k) + Vector3.up * (0.35f * Mathf.Sin(k * Mathf.PI));
                    yaw = Yaw(M1, hero);
                    beast.Pose(0f, 12f, 0f, -16f, 40f, -120f, -120f, -10f, -10f, 22f, 22f, 60f, 60f);
                }
                else if (t < BeastFall)
                {
                    var k = S(3.35f, 4.1f, t);
                    position = Vector3.Lerp(M2, M3, k);
                    yaw = Mathf.LerpAngle(Yaw(M1, hero), 180f, k);
                    var w = (t - 3.35f) * Mathf.PI * 2f * 2.2f;
                    var hitA = Decay(t, ShotA, 0.14f);
                    var hitB = Decay(t, ShotB, 0.1f);
                    var spineX = Mathf.Lerp(12f, 38f + 6f * Mathf.Sin(w * 0.5f), k) - 14f * hitA;
                    var neckX = Mathf.Lerp(-16f, 15f + 12f * Mathf.Sin(w * 0.5f + 1f), k);
                    var jaw = Mathf.Lerp(40f, 25f + 15f * Mathf.Sin(w), k) + 15f * hitA;
                    var shL = Mathf.Lerp(-120f, -75f + 45f * Mathf.Sin(w), k);
                    var shR = Mathf.Lerp(-120f, -75f + 45f * Mathf.Sin(w + Mathf.PI), k);
                    beast.Pose(Mathf.Lerp(0f, -0.15f, k), spineX, 26f * hitA - 18f * hitB, neckX, jaw, shL, shR, -35f, -35f,
                        Mathf.Lerp(22f, -30f, k), Mathf.Lerp(22f, -30f, k), Mathf.Lerp(60f, 45f, k), Mathf.Lerp(60f, 45f, k));
                    position += new Vector3(0.12f * hitA, 0f, 0.05f * hitB);
                }
                else
                {
                    var k = Mathf.Clamp01((t - BeastFall) / 0.7f);
                    k *= k;
                    position = M3 + new Vector3(0.45f * k, 0f, 0.15f * k);
                    yaw = 180f + 20f * k;
                    roll = -82f * k;
                    beast.Pose(-0.15f, Mathf.Lerp(30f, 15f, k), -18f, Mathf.Lerp(10f, -10f, k), 32f, -40f, -20f, -15f, -15f, -30f, -10f, 45f, 20f);
                }

                beast.root.SetPositionAndRotation(position, Quaternion.AngleAxis(roll, Vector3.forward) * Quaternion.Euler(0f, yaw, 0f));
            }

            private void PoseCompanion(float t)
            {
                Vector3 position;
                float yaw;
                Stance stance;
                if (t < 1.2f)
                {
                    position = Vector3.Lerp(C0, C1, t / 1.2f);
                    yaw = 0f;
                    stance = Stance.Walk(t * Mathf.PI * 2f * 0.9f, 1f);
                }
                else if (t < 1.8f)
                {
                    var k = S(1.2f, 1.8f, t);
                    position = C1;
                    yaw = Mathf.LerpAngle(0f, Yaw(C1, beast.root.position), k);
                    stance = Stance.Lerp(Stance.Walk(1.2f * Mathf.PI * 2f * 0.9f, 1f), Stance.Stand, k);
                }
                else if (t < 3.4f)
                {
                    position = Vector3.Lerp(C1, AimSpot, S(1.8f, 3.3f, t));
                    yaw = Yaw(C1, AimSpot);
                    stance = Stance.Walk(t * Mathf.PI * 2f * 1.5f, 1.3f * (1f - S(3.1f, 3.4f, t)));
                }
                else if (t < 6.6f)
                {
                    position = AimSpot;
                    yaw = Yaw(AimSpot, beast.Chest);
                    stance = Stance.Lerp(Stance.Stand, Stance.Aim, S(3.4f, 3.8f, t));
                    stance.shR -= 14f * (Decay(t, ShotA, 0.09f) + Decay(t, ShotB, 0.09f));
                }
                else if (t < 7.3f)
                {
                    position = AimSpot;
                    yaw = Mathf.LerpAngle(Yaw(AimSpot, beast.Chest), Yaw(AimSpot, KneelSpot), S(6.7f, 7.3f, t));
                    stance = Stance.Lerp(Stance.Aim, Stance.Stand, S(6.6f, 7f, t));
                }
                else if (t < 8.3f)
                {
                    position = Vector3.Lerp(AimSpot, KneelSpot, S(7.3f, 8.3f, t));
                    yaw = Yaw(AimSpot, KneelSpot);
                    stance = Stance.Walk(t * Mathf.PI * 2f * 1.1f, S(7.3f, 7.5f, t) * (1f - S(8f, 8.3f, t)));
                }
                else
                {
                    position = KneelSpot;
                    yaw = Mathf.LerpAngle(Yaw(AimSpot, KneelSpot), 90f, S(8.3f, 8.7f, t));
                    stance = Stance.Lerp(Stance.Stand, Stance.Kneel(40f + 9f * S(9f, 13f, t)), S(8.3f, 8.95f, t));
                    stance.spineX += 1.5f * Mathf.Sin(t * 2.4f);
                    stance.headX += 3f * Mathf.Sin(t * 1.3f + 0.5f);
                }

                companion.root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                stance.Apply(companion);
            }

            private void PoseActors(float t)
            {
                PoseBeast(t);
                PoseCompanion(t);
            }

            private Vector3 Focus(float t)
            {
                PoseActors(t);
                var forward = new Vector3(1.4f, 1.3f, 14f);
                var beastFocus = Vector3.Lerp(beast.Chest, beast.HeadPoint, S(3f, 3.6f, t));
                if (t < BeastFall + 0.05f)
                    return Vector3.Lerp(forward, beastFocus, S(1f, 1.8f, t));
                var sky = Lying + new Vector3(0.3f, 2.6f, 1.2f);
                if (t < 7.3f)
                    return Vector3.Lerp(beast.HeadPoint, sky, S(BeastFall + 0.05f, 7.3f, t));
                return Vector3.Lerp(sky, companion.HeadPoint, S(7.3f, 8.6f, t));
            }

            private static Vector3 CameraPosition(float t)
            {
                var walk = Mathf.Clamp01(t / 1.1f);
                var stand = Vector3.Lerp(StandStart, StandEnd, 1f - (1f - walk) * (1f - walk));
                stand.y += 0.022f * Mathf.Sin(t * Mathf.PI * 2f * 1.8f) * (1f - S(0.9f, 1.2f, t));
                if (t <= Hit)
                    return stand;
                var k = Mathf.Clamp01((t - Hit) / (Land - Hit));
                var p = new Vector3(Mathf.Lerp(StandEnd.x, Lying.x, S(0f, 1f, k)), Mathf.Lerp(StandEnd.y, Lying.y, k * k), Mathf.Lerp(StandEnd.z, Lying.z, Mathf.Sin(k * Mathf.PI * 0.5f)));
                if (t > Land)
                {
                    p.y += 0.05f * Mathf.Abs(Mathf.Sin((t - Land) * 22f)) * Decay(t, Land, 0.1f);
                    p.y += 0.008f * Mathf.Sin(t * Mathf.PI * 2f * 0.35f);
                }

                return p;
            }

            private static float Shake(float t)
            {
                var a = 0.3f;
                a += 1.1f * S(2f, 3.2f, t) * (t < Hit ? 1f : 0f);
                a += 7f * Decay(t, Hit, 0.18f);
                a += 3.5f * Decay(t, Land, 0.15f);
                a += 1.8f * S(4.1f, 4.3f, t) * (1f - S(6.3f, 6.6f, t));
                a += 2.5f * Decay(t, ShotA, 0.1f) + 2.5f * Decay(t, ShotB, 0.1f);
                return a;
            }

            public override void Pose(float t)
            {
                var focus = Vector3.zero;
                for (var i = 0; i < 4; i++)
                    focus += Focus(Mathf.Max(0f, t - i * 0.08f));
                focus *= 0.25f;
                PoseActors(t);

                var position = CameraPosition(t);
                var fall = Mathf.Clamp01((t - Hit) / (Land - Hit));
                var roll = -10f * Mathf.Sin(Mathf.PI * fall) + 7f * S(Land, Land + 0.4f, t);
                var shake = Noise3(t, 11f, 3) * Shake(t) + Noise3(t, 1.2f, 8) * 0.7f;
                var look = focus - position;
                if (look.sqrMagnitude < 0.01f)
                    look = Vector3.forward;
                var rotation = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(shake.x, shake.y, shake.z * 0.6f + roll);
                stage.camera.transform.SetPositionAndRotation(position, rotation);

                muzzleLight.transform.position = muzzle.position;
                muzzleLight.intensity = 30f * (Decay(t, ShotA, 0.05f) + Decay(t, ShotB, 0.05f));
                muzzleLight.enabled = muzzleLight.intensity > 0.05f;

                var blackAlpha = Mathf.Max(1f - S(0f, 0.9f, t), 0.6f * Bump(Land - 0.02f, Land + 0.16f, t, 0.05f));
                blackAlpha = Mathf.Max(blackAlpha, 0.9f * Bump(11.2f, 11.6f, t, 0.12f));
                blackAlpha = Mathf.Max(blackAlpha, S(12.6f, 13.8f, t));
                black.Set(new Color(0f, 0f, 0f, blackAlpha));
                red.Set(new Color(0.6f, 0.04f, 0.03f, 0.5f * Decay(t, Hit, 0.15f)));
                flash.Set(new Color(1f, 0.9f, 0.75f, 0.22f * (Decay(t, ShotA, 0.045f) + Decay(t, ShotB, 0.045f))));
                stage.SetVignette(0.12f * S(Land, 5f, t) + 0.14f * S(9f, 13f, t));
            }
        }

        private sealed class Finale : Shot
        {
            private const float DigStart = 0.3f;
            private const float DigPeriod = 1.6f;
            private const int Digs = 4;
            private const float PlantEnd = DigStart + Digs * DigPeriod + 0.45f;
            private const float ShotTime = 12.6f;
            private const float FallStart = 12.85f;
            private const float Land = 13.6f;
            private const float TitleStart = 19.5f;
            private const float TitleWrite = 2.4f;
            private static readonly float[] Pulses = { 13.9f, 15.1f, 16.5f, 17.9f, 19.2f };
            private static readonly float[] PulseStrength = { 1f, 0.8f, 0.6f, 0.4f, 0.25f };

            private static readonly Vector3 Eye = Grave + new Vector3(1.55f, 1.62f, 0.25f);
            private static readonly Quaternion Body = Quaternion.Euler(0f, -68f, 0f);
            private static readonly Vector3 Right = Body * Vector3.right;
            private static readonly Vector3 Forward = Body * Vector3.forward;
            private static readonly Vector3 PileCenter = Grave + new Vector3(0.75f, 0f, 1.6f);
            private static readonly Vector3 Rest = Grave + new Vector3(0.45f, 0.35f, 0.3f);
            private static readonly Vector3 Carry = Grave + new Vector3(0.25f, 0.7f, 0.2f);
            private static readonly Vector3 Lie = new Vector3(Eye.x - Right.x * 0.8f, 0.14f, Eye.z - Right.z * 0.8f);

            private Transform mound;
            private Transform pile;
            private Transform shovel;
            private GameObject load;
            private Transform handR;
            private Transform handL;
            private Transform sleeveR;
            private Transform sleeveL;
            private Transform pistol;
            private Light shotLight;
            private Path3 pistolPath;
            private Overlay black;
            private Overlay flash;
            private Overlay blood;
            private Overlay title;

            public override string Id => VideoCutscene.FinaleId;
            public override float Seconds => 22f;
            public override float[] Stills => new[] { 0.9f, 1.2f, 2.3f, 3.5f, 5.6f, 7.2f, 8.5f, 10.5f, 11.9f, 12.3f, 12.6f, 12.7f, 13.2f, 13.7f, 15.2f, 17f, 19f, 20.5f, 21.9f };

            private static Vector3 Dig0 => PileCenter + Flat(Eye - PileCenter) * 0.45f + Vector3.up * 0.2f;
            private static Vector3 Dig1 => PileCenter + Flat(Eye - PileCenter) * 0.2f + Vector3.up * 0.1f;
            private static Vector3 Plant => new Vector3(Eye.x + Right.x * 0.45f + Forward.x * 0.75f, -0.12f, Eye.z + Right.z * 0.45f + Forward.z * 0.75f);
            private static Vector3 ShoulderR => Eye + Right * 0.2f - Vector3.up * 0.28f - Forward * 0.05f;
            private static Vector3 ShoulderL => Eye - Right * 0.2f - Vector3.up * 0.28f - Forward * 0.05f;
            private static Vector3 RestR => Eye + Right * 0.3f - Vector3.up * 1.0f - Forward * 0.12f;
            private static Vector3 RestL => Eye - Right * 0.3f - Vector3.up * 1.0f - Forward * 0.12f;

            private static Vector3 Flat(Vector3 v)
            {
                v.y = 0f;
                return v.normalized;
            }

            public override void Keepouts(List<Vector3> list)
            {
                list.Add(new Vector3(Eye.x, Eye.z, 4f));
                list.Add(new Vector3(2f, 1f, 3f));
            }

            public override void Clearings(List<Vector3> list)
            {
                list.Add(new Vector3(Grave.x, Grave.z, 1.75f));
                list.Add(new Vector3(PileCenter.x, PileCenter.z, 0.95f));
                list.Add(new Vector3(Eye.x, Eye.z, 0.7f));
                list.Add(new Vector3(Lie.x, Lie.z, 0.9f));
                list.Add(new Vector3(Plant.x, Plant.z, 0.4f));
            }

            public override void Build(Stage target)
            {
                stage = target;
                var props = Pivot(stage.world, "Props", Vector3.zero);
                mound = Pivot(props, "Grave", Grave);
                FinaleProps.Try("Video_Mound", () => FinaleProps.Mound(mound));
                pile = Pivot(props, "Pile", PileCenter);
                FinaleProps.Try("Video_EarthPile", () => FinaleProps.EarthPile(pile, Vector3.zero));
                shovel = Pivot(props, "Shovel", Rest);
                FinaleProps.Try("Video_Shovel", () => FinaleProps.Shovel(shovel, Vector3.zero, Vector3.zero));
                load = Part(shovel, "Load", m =>
                {
                    m.Tint = new Color(0.8f, 0.77f, 0.74f);
                    m.Blob(DetailMat.Dirt, new Vector3(0f, 0.1f, 0.035f), Quaternion.identity, new Vector3(0.075f, 0.065f, 0.045f), 7301, 0.35f, 4, 8, false);
                });
                foreach (var renderer in props.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (renderer.sharedMesh != null && AssetDatabase.Contains(renderer.sharedMesh))
                        Debug.LogWarning($"[VideoRender] Меш {renderer.sharedMesh.name} сохранён ассетом — сцена видео не безымянная?");
                }

                Lantern(props, "GroundLantern", Grave + new Vector3(0.35f, 0f, -1.6f), 1.8f);
                handR = Hand(props, "Hand_R");
                handL = Hand(props, "Hand_L");
                sleeveR = Sleeve(props, "Sleeve_R");
                sleeveL = Sleeve(props, "Sleeve_L");
                pistol = Pivot(props, "PistolRig", Vector3.zero);
                Pistol(pistol, "Pistol");
                shotLight = Flash(props, "ShotFlash");
                pistolPath = new Path3(
                    (11.3f, new Vector3(0.32f, -0.95f, 0.2f)),
                    (11.9f, new Vector3(0.2f, -0.42f, 0.48f)),
                    (12.25f, new Vector3(0.22f, -0.12f, 0.32f)),
                    (12.5f, new Vector3(0.16f, 0f, 0.06f)));

                SplatterTextures(out var splatter, out var splatterTime);
                blood = stage.Screen("Blood", BloodMaterial(splatter, splatterTime, 4005), 0.1f);
                flash = stage.Screen("Flash", OverlayMaterial(4007), 0.1f);
                black = stage.Screen("Black", OverlayMaterial(4010), 0.1f);
                var titleColor = Resources.Load<Texture2D>("Title/Vesper_Blood");
                var titleTime = Resources.Load<Texture2D>("Title/Vesper_Blood_Time");
                if (titleColor != null && titleTime != null && Shader.Find("Vesper/OverlayBlood") != null)
                    title = new Overlay(stage, "Title", BloodMaterial(titleColor, titleTime, 4012), 0.25f, new Vector2(0.24f, 0.24f * titleColor.height / titleColor.width));
                else
                    Debug.LogError("[VideoRender] Нет Resources/Title/Vesper_Blood(_Time) или шейдера Vesper/OverlayBlood — титра VESPER не будет.");
            }

            private static Transform Hand(Transform parent, string name)
            {
                var pivot = Pivot(parent, name, Vector3.zero);
                Part(pivot, "Glove", m =>
                {
                    m.Tint = Glove;
                    m.Blob(DetailMat.Fabric, Vector3.zero, Quaternion.identity, new Vector3(0.05f, 0.065f, 0.042f), 7310, 0.12f, 5, 9, false);
                    m.Blob(DetailMat.Fabric, new Vector3(0.03f, 0.02f, 0.035f), Quaternion.Euler(0f, 0f, -30f), new Vector3(0.018f, 0.04f, 0.018f), 7311, 0.1f, 3, 6, false);
                });
                return pivot;
            }

            private static Transform Sleeve(Transform parent, string name)
            {
                var pivot = Pivot(parent, name, Vector3.zero);
                Part(pivot, "Cloth", m =>
                {
                    m.Tint = Jacket;
                    m.Cylinder(DetailMat.Fabric, Vector3.zero, Vector3.up, 0.052f, 0.064f, 10);
                });
                return pivot;
            }

            public override List<Cue> Cues()
            {
                var cues = new List<Cue>();
                for (var i = 0; i < Digs; i++)
                {
                    cues.Add(new Cue("shovel", DigStart + (i + 0.3f) * DigPeriod, 0.85f, 0.25f));
                    cues.Add(new Cue(i % 2 == 0 ? "step_gravel_3" : "step_gravel_7", DigStart + (i + 0.72f) * DigPeriod, 0.4f, -0.15f));
                }

                cues.Add(new Cue("step_gravel_6", PlantEnd - 0.05f, 0.35f, 0.3f));
                cues.Add(new Cue("weapon_switch_1", 11.4f, 0.35f, 0.3f));
                cues.Add(new Cue("gunshot", ShotTime, 1f, 0.2f));
                cues.Add(new Cue("hit_3", Land, 0.6f, -0.2f));
                var gains = new[] { 1.3f, 1.05f, 0.8f, 0.55f, 0.32f };
                for (var i = 0; i < Pulses.Length; i++)
                    cues.Add(new Cue("heartbeat", Pulses[i], gains[i]));
                return cues;
            }

            private static void ShovelPose(float t, out Vector3 blade, out Quaternion rotation, out bool loaded, out float grown, out float push)
            {
                var cycle = (t - DigStart) / DigPeriod;
                var index = Mathf.FloorToInt(cycle);
                var u = cycle - index;
                var roll = 0f;
                var planted = 0f;
                loaded = false;
                push = 0f;
                if (t < DigStart)
                {
                    blade = Rest;
                    grown = 0f;
                }
                else if (index >= Digs)
                {
                    grown = 1f;
                    planted = S(DigStart + Digs * DigPeriod, PlantEnd, t);
                    blade = Vector3.Lerp(Rest, Plant, planted) + Vector3.up * (0.15f * Mathf.Sin(Mathf.PI * planted));
                }
                else
                {
                    grown = (index + S(0.7f, 0.8f, u)) / Digs;
                    if (u < 0.22f)
                    {
                        var k = S(0f, 0.22f, u);
                        blade = Vector3.Lerp(Rest, Dig0, k) + Vector3.up * (0.12f * Mathf.Sin(Mathf.PI * k));
                    }
                    else if (u < 0.38f)
                    {
                        push = S(0.22f, 0.38f, u);
                        blade = Vector3.Lerp(Dig0, Dig1, push);
                    }
                    else if (u < 0.62f)
                    {
                        var k = S(0.38f, 0.62f, u);
                        blade = Vector3.Lerp(Dig1, Carry, k) + Vector3.up * (0.15f * Mathf.Sin(Mathf.PI * k));
                        push = 1f - k;
                    }
                    else if (u < 0.78f)
                    {
                        blade = Carry + Vector3.up * (0.03f * Mathf.Sin((u - 0.62f) * 60f));
                        roll = 110f * S(0.62f, 0.74f, u);
                    }
                    else
                    {
                        blade = Vector3.Lerp(Carry, Rest, S(0.78f, 1f, u));
                        roll = 110f * (1f - S(0.78f, 0.92f, u));
                    }

                    loaded = u >= 0.34f && u < 0.72f;
                }

                var anchor = Eye + Right * 0.18f - Vector3.up * 0.9f + Forward * (0.2f + 0.15f * push);
                anchor = Vector3.Lerp(anchor, Plant + Vector3.up * 1.15f - Forward * 0.05f, planted);
                var handle = (anchor - blade).normalized;
                var face = Vector3.Lerp(Vector3.up, -Forward, planted);
                var z = Vector3.ProjectOnPlane(face, handle);
                if (z.sqrMagnitude < 1e-4f)
                    z = Vector3.ProjectOnPlane(-Forward, handle);
                rotation = Quaternion.AngleAxis(roll, handle) * Quaternion.LookRotation(z.normalized, handle);
            }

            private Vector3 PistolHand(float t) => Eye + Body * pistolPath.At(Mathf.Clamp(t, 11.3f, 12.5f));

            private Quaternion PistolRotation(float t)
            {
                var a = Quaternion.LookRotation(Body * new Vector3(0f, 0.22f, 1f), Vector3.up);
                var b = Quaternion.LookRotation(Body * new Vector3(-1f, 0.05f, -0.25f), Vector3.up);
                return Quaternion.Slerp(a, b, S(11.95f, 12.45f, t));
            }

            private Vector3 Focus(float t)
            {
                t = Mathf.Max(0f, t);
                ShovelPose(t, out var blade, out _, out _, out _, out _);
                var moundTop = Grave + new Vector3(0.25f, 0.2f, 0f);
                var rails = new Vector3(0f, 0.5f, Grave.z + 1.6f);
                var focus = Vector3.Lerp(moundTop, blade, 0.5f * (1f - S(6.8f, 7.6f, t)));
                focus = Vector3.Lerp(focus, rails, 0.75f * S(8.8f, 11.2f, t));
                return Vector3.Lerp(focus, PistolHand(t), 0.45f * S(11.3f, 11.8f, t) * (1f - S(12f, 12.4f, t)));
            }

            private static float Lean(float t)
            {
                if (t < DigStart || t >= DigStart + Digs * DigPeriod)
                    return 0f;
                var u = Mathf.Repeat((t - DigStart) / DigPeriod, 1f);
                return 0.09f * Bump(0.12f, 0.5f, u, 0.12f);
            }

            private static Vector3 StandPosition(float t) =>
                Eye + Forward * Lean(t) - Vector3.up * (0.5f * Lean(t)) + Vector3.up * (0.008f * Mathf.Sin(t * Mathf.PI * 2f * 0.3f));

            private Quaternion StandRotation(float t)
            {
                var focus = (Focus(t) + Focus(t - 0.1f) + Focus(t - 0.2f) + Focus(t - 0.3f)) * 0.25f;
                var rotation = Quaternion.LookRotation(focus - StandPosition(t), Vector3.up);
                var n = Noise3(t, 0.6f, 11) * 0.6f;
                var jolt = Decay(t, ShotTime, 0.11f);
                return rotation * Quaternion.Euler(n.x - 3f * jolt, n.y - 7f * jolt, n.z + 14f * jolt);
            }

            private static float Beats(float t)
            {
                var sum = 0f;
                for (var i = 0; i < Pulses.Length; i++)
                {
                    var x = t - Pulses[i];
                    if (x < -0.3f || x > 0.8f)
                        continue;
                    sum += PulseStrength[i] * (Mathf.Exp(-(x / 0.06f) * (x / 0.06f)) + 0.55f * Mathf.Exp(-((x - 0.24f) / 0.07f) * ((x - 0.24f) / 0.07f)));
                }

                return sum;
            }

            private static void Place(Transform sleeve, Vector3 hand, Vector3 shoulder)
            {
                var delta = shoulder - hand;
                sleeve.position = hand;
                sleeve.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
                sleeve.localScale = new Vector3(1f, delta.magnitude, 1f);
            }

            private void PoseProps(float t)
            {
                ShovelPose(t, out var blade, out var rotation, out var loaded, out var grown, out _);
                shovel.SetPositionAndRotation(blade, rotation);
                load.SetActive(loaded);
                mound.localScale = new Vector3(Mathf.Lerp(0.9f, 1f, grown), Mathf.Lerp(0.28f, 1f, grown), Mathf.Lerp(0.92f, 1f, grown));
                pile.localScale = new Vector3(Mathf.Lerp(1f, 0.8f, grown), Mathf.Lerp(1f, 0.68f, grown), Mathf.Lerp(1f, 0.8f, grown));

                var release = S(PlantEnd - 0.1f, PlantEnd + 0.4f, t);
                var gripR = blade + rotation * new Vector3(0f, 0.62f, 0.012f);
                var gripL = blade + rotation * new Vector3(0f, 1f, 0.015f);
                var right = Vector3.Lerp(gripR, RestR, release);
                var left = Vector3.Lerp(gripL, RestL, release);
                var rightRotation = Quaternion.Slerp(rotation, Body, release);
                var armed = t >= 11.3f && t < ShotTime + 0.02f;
                if (armed)
                {
                    right = PistolHand(t);
                    rightRotation = PistolRotation(t);
                    pistol.SetPositionAndRotation(right + rightRotation * new Vector3(0f, 0.05f, 0.055f), rightRotation);
                }

                pistol.gameObject.SetActive(armed);
                var rightVisible = (release < 0.999f || armed) && t < ShotTime + 0.02f;
                var leftVisible = release < 0.999f;
                handR.gameObject.SetActive(rightVisible);
                sleeveR.gameObject.SetActive(rightVisible);
                handL.gameObject.SetActive(leftVisible);
                sleeveL.gameObject.SetActive(leftVisible);
                handR.SetPositionAndRotation(right, rightRotation);
                handL.SetPositionAndRotation(left, Quaternion.Slerp(rotation, Body, release));
                Place(sleeveR, right, ShoulderR);
                Place(sleeveL, left, ShoulderL);
            }

            public override void Pose(float t)
            {
                PoseProps(t);
                Vector3 position;
                Quaternion rotation;
                var beats = Beats(t);
                if (t < FallStart)
                {
                    position = StandPosition(t);
                    rotation = StandRotation(t);
                }
                else
                {
                    var k = Mathf.Clamp01((t - FallStart) / (Land - FallStart));
                    var from = StandPosition(FallStart);
                    var lie = Quaternion.LookRotation(Grave + Vector3.up * 0.25f - Lie, Vector3.up) * Quaternion.Euler(0f, 0f, 78f);
                    position = new Vector3(Mathf.Lerp(from.x, Lie.x, S(0f, 1f, k)), Mathf.Lerp(from.y, Lie.y, k * k), Mathf.Lerp(from.z, Lie.z, S(0f, 1f, k)));
                    rotation = Quaternion.Slerp(StandRotation(FallStart), lie, Mathf.Pow(k, 1.4f));
                    if (t > Land)
                    {
                        position.y += 0.04f * Mathf.Abs(Mathf.Sin((t - Land) * 20f)) * Decay(t, Land, 0.1f);
                        var n = Noise3(t, 0.5f, 21) * 0.35f + Noise3(t, 16f, 5) * (3f * Decay(t, Land, 0.12f));
                        rotation *= Quaternion.Euler(n.x - 0.9f * beats, n.y, n.z);
                    }
                }

                if (t >= TitleStart - 0.3f)
                    rotation = Quaternion.LookRotation(Forward, Vector3.up);
                stage.camera.transform.SetPositionAndRotation(position, rotation);
                shotLight.transform.position = Eye + Right * 0.2f + Forward * 0.05f;
                shotLight.intensity = 40f * Decay(t, ShotTime, 0.05f);
                shotLight.enabled = shotLight.intensity > 0.05f;

                var dark = Mathf.Pow(S(Land + 0.1f, 19.1f, t), 1.3f);
                var blackAlpha = Mathf.Max(1f - S(0f, 0.8f, t), Mathf.Clamp01(dark + 0.3f * beats * (1f - dark)));
                if (t >= TitleStart - 0.3f)
                    blackAlpha = 1f;
                black.Set(new Color(0f, 0f, 0f, blackAlpha));
                flash.Set(new Color(1f, 0.95f, 0.85f, 0.95f * Decay(t, ShotTime, 0.07f)));
                var spread = t < ShotTime - 0.002f ? 0f : t < ShotTime + 0.15f ? 0.32f * S(ShotTime - 0.01f, ShotTime + 0.15f, t) : 0.32f + 0.68f * Mathf.Clamp01((t - ShotTime - 0.15f) / 6f);
                blood.Set(Color.white, spread);
                if (title != null)
                {
                    var elapsed = t - TitleStart;
                    var progress = elapsed < 0f ? 0f : elapsed < TitleWrite ? 0.62f * elapsed / TitleWrite : 0.62f + 0.38f * Mathf.Clamp01((elapsed - TitleWrite) / 6f);
                    title.Set(Color.white, progress);
                }

                stage.volume.weight = 1f - S(19f, 19.3f, t);
                stage.SetVignette(0.3f * S(Land, 18f, t) + 0.15f * beats);
            }
        }

        private sealed class Path3
        {
            private readonly AnimationCurve x = new AnimationCurve();
            private readonly AnimationCurve y = new AnimationCurve();
            private readonly AnimationCurve z = new AnimationCurve();

            public Path3(params (float time, Vector3 value)[] keys)
            {
                foreach (var key in keys)
                {
                    x.AddKey(key.time, key.value.x);
                    y.AddKey(key.time, key.value.y);
                    z.AddKey(key.time, key.value.z);
                }

                Smooth(x);
                Smooth(y);
                Smooth(z);
            }

            private static void Smooth(AnimationCurve curve)
            {
                for (var i = 0; i < curve.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                }
            }

            public Vector3 At(float t) => new Vector3(x.Evaluate(t), y.Evaluate(t), z.Evaluate(t));
        }
    }
}
