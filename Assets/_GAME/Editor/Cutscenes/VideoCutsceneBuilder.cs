using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;
using Vesper.Cutscenes;
using Vesper.Graybox;

namespace Vesper.EditorCutscenes
{
    internal static class VideoCutsceneBuilder
    {
        public const string GroupName = "VideoCutscenes";
        private const string VideoFolder = "Assets/_GAME/Video";
        private const string TrackFolder = "Assets/_GAME/Data/Cutscenes";
        private const string MaterialFolder = "Assets/_GAME/Materials/Video";
        private const string StreamingFolder = "Assets/StreamingAssets/Video";
        private const int Width = 640;
        private const int Height = 360;
        private const int Fps = 30;

        private struct Spec
        {
            public string id;
            public string path;
            public float seconds;
            public bool pulse;
            public bool onStart;
            public string line;
            public CutsceneMotionMark[] marks;
            public CutsceneVoiceLine[] voices;
        }

        private static CutsceneMotionMark M(float time, CutsceneMotionKind kind, float pitch, float roll, float duration, float strength, string label) =>
            new CutsceneMotionMark { time = time, kind = kind, pitch = pitch, roll = roll, duration = duration, strength = strength, label = label };

        private static CutsceneVoiceLine V(float time, string resourceId, string subtitle, float stubSeconds) =>
            new CutsceneVoiceLine { time = time, resourceId = resourceId, subtitle = subtitle, stubSeconds = stubSeconds, volume = 1f };

        private static readonly Spec[] Specs =
        {
            new Spec
            {
                id = VideoCutscene.PrologueId,
                path = "Video/Prologue.mp4",
                seconds = 20.5f,
                pulse = false,
                onStart = true,
                line = "[ВИДЕО ПРОЛОГА]",
                voices = new[] { V(9.5f, "voice_companion_prologue", "\u0427\u0451\u0440\u0442, \u0437\u0430\u0436\u043c\u0438, \u0441\u0438\u043b\u044c\u043d\u0435\u0435 \u0437\u0430\u0436\u043c\u0438. \u0421\u0435\u0439\u0447\u0430\u0441\u2026 \u0441\u0435\u0439\u0447\u0430\u0441 \u0447\u0442\u043e-\u043d\u0438\u0431\u0443\u0434\u044c \u043f\u0440\u0438\u0434\u0443\u043c\u0430\u0435\u043c.", 4.8f) },
                marks = new[]
                {
                    M(0f, CutsceneMotionKind.Level, 0f, 0f, 0.5f, 1f, "старт, капсула в 0"),
                    M(2f, CutsceneMotionKind.Shake, 3f, 3f, 3f, 0.6f, "нападение монстра у путей"),
                    M(3.3f, CutsceneMotionKind.Jolt, 6f, -4f, 0.6f, 1f, "удар: герой смертельно ранен"),
                    M(3.6f, CutsceneMotionKind.Fall, 8f, -6f, 0.5f, 1f, "герой падает"),
                    M(6f, CutsceneMotionKind.Gunshot, -3f, 0f, 0.4f, 1f, "товарищ стреляет в монстра"),
                    M(15.2f, CutsceneMotionKind.Level, 0f, 0f, 2f, 1f, "затемнение, выравнивание перед игрой у путей")
                }
            },
            new Spec
            {
                id = VideoCutscene.FinaleId,
                path = "Video/Finale.mp4",
                seconds = 32.5f,
                pulse = true,
                onStart = false,
                line = "[ВИДЕО ФИНАЛА]",
                voices = new[] { V(15.9f, "voice_companion_grave", "\u0425\u043e\u0442\u044c \u0442\u0435\u0431\u044f \u043f\u043e-\u0447\u0435\u043b\u043e\u0432\u0435\u0447\u0435\u0441\u043a\u0438\u2026 \u041c\u0435\u043d\u044f \u0442\u043e\u0436\u0435 \u0437\u0430\u0446\u0435\u043f\u0438\u043b\u043e. \u0421\u043a\u043e\u0440\u043e \u043a \u0432\u0430\u043c.", 3.6f) },
                marks = new[]
                {
                    M(0f, CutsceneMotionKind.Level, 0f, 0f, 0.5f, 1f, "старт, капсула в 0"),
                    M(22.8f, CutsceneMotionKind.Gunshot, -4f, 0f, 0.5f, 1f, "выстрел товарища"),
                    M(23.05f, CutsceneMotionKind.Fall, 9.5f, 6.5f, 0.6f, 1f, "падение (рывок капсулы)"),
                    M(24.1f, CutsceneMotionKind.Pulse, -1.5f, 0f, 0.3f, 1f, "пульс товарища, громкий"),
                    M(25.3f, CutsceneMotionKind.Pulse, -1.2f, 0f, 0.3f, 0.8f, "пульс"),
                    M(26.7f, CutsceneMotionKind.Pulse, -1f, 0f, 0.3f, 0.6f, "пульс угасает"),
                    M(28.1f, CutsceneMotionKind.Pulse, -0.8f, 0f, 0.3f, 0.4f, "пульс угасает"),
                    M(29.4f, CutsceneMotionKind.Pulse, -0.6f, 0f, 0.3f, 0.25f, "последний удар"),
                    M(29.7f, CutsceneMotionKind.Level, 0f, 0f, 2.5f, 1f, "надпись VESPER, выравнивание")
                }
            }
        };

        [MenuItem("Vesper/Build/Video Cutscenes", priority = 121)]
        private static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                RebuildInCore(false);
        }

        public static bool RebuildInCore(bool forceStubs)
        {
            var scene = EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            var flow = Object.FindFirstObjectByType<Vesper.UI.GameFlow>(FindObjectsInactive.Include);
            if (flow == null)
            {
                Debug.LogError("[Video] В Core нет GameFlow.");
                return false;
            }

            var parent = flow.transform.parent != null ? flow.transform.parent : flow.transform;
            var ok = Build(parent, forceStubs);
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene) && ok;
        }

        public static bool Build(Transform parent, bool forceStubs = false)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                if (parent.GetChild(i).name == GroupName)
                    Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }

            GrayboxKit.EnsureFolder(StreamingFolder);
            Materials(out var screen, out var backdrop);
            var group = GrayboxKit.Group(parent, GroupName).transform;
            var ok = true;
            foreach (var spec in Specs)
            {
                var track = Track(spec);
                var clip = Stub(spec, track, forceStubs);
                ok &= clip != null && track != null;
                var go = GrayboxKit.Group(group, spec.id);
                var cutscene = go.AddComponent<VideoCutscene>();
                cutscene.Setup(spec.id, spec.path, clip, track, spec.pulse, spec.onStart, screen, backdrop, spec.seconds, spec.line);
                cutscene.SetVoices(VoiceTrack(spec));
                Debug.Log($"[Video] {spec.id}: файл StreamingAssets/{spec.path}, заглушка {(clip != null ? AssetDatabase.GetAssetPath(clip) : "нет")}, " +
                          $"меток {(track != null ? track.marks.Count : 0)}, пульс {(spec.pulse ? "разрешён" : "запрещён")}, при старте {(spec.onStart ? "да" : "нет")}");
            }

            return ok;
        }

        private static void Materials(out Material screen, out Material backdrop)
        {
            GrayboxKit.EnsureFolder(MaterialFolder);
            screen = LoadOrCreate($"{MaterialFolder}/VideoScreen.mat", "Vesper/VideoScreen");
            backdrop = LoadOrCreate($"{MaterialFolder}/VideoBackdrop.mat", "Vesper/Overlay");
            if (backdrop != null)
            {
                backdrop.SetColor("_Color", Color.black);
                backdrop.SetFloat("_UseAlpha", 0f);
                backdrop.renderQueue = 4000;
                EditorUtility.SetDirty(backdrop);
            }
        }

        private static Material LoadOrCreate(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[Video] Нет шейдера {shaderName}");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
                material.shader = shader;

            return material;
        }

        private static CutsceneMotionTrack Track(Spec spec)
        {
            var path = $"{TrackFolder}/Motion_{spec.id}.asset";
            var track = AssetDatabase.LoadAssetAtPath<CutsceneMotionTrack>(path);
            if (track != null)
            {
                track.marks = new List<CutsceneMotionMark>(spec.marks);
                track.Sort();
                EditorUtility.SetDirty(track);
                AssetDatabase.SaveAssetIfDirty(track);
                return track;
            }
            GrayboxKit.EnsureFolder(TrackFolder);
            track = ScriptableObject.CreateInstance<CutsceneMotionTrack>();
            track.marks = new List<CutsceneMotionMark>(spec.marks);
            track.Sort();
            AssetDatabase.CreateAsset(track, path);
            return track;
        }

        private static CutsceneVoiceTrack VoiceTrack(Spec spec)
        {
            var path = $"{TrackFolder}/Voice_{spec.id}.asset";
            var track = AssetDatabase.LoadAssetAtPath<CutsceneVoiceTrack>(path);
            if (track != null)
            {
                var lines = new List<CutsceneVoiceLine>(spec.voices ?? new CutsceneVoiceLine[0]);
                for (var i = 0; i < lines.Count; i++)
                {
                    var old = track.lines.Find(l => l.resourceId == lines[i].resourceId);
                    if (old.clip != null)
                    {
                        var line = lines[i];
                        line.clip = old.clip;
                        lines[i] = line;
                    }
                }

                track.lines = lines;
                track.Sort();
                EditorUtility.SetDirty(track);
                AssetDatabase.SaveAssetIfDirty(track);
                return track;
            }
            GrayboxKit.EnsureFolder(TrackFolder);
            track = ScriptableObject.CreateInstance<CutsceneVoiceTrack>();
            track.lines = new List<CutsceneVoiceLine>(spec.voices ?? new CutsceneVoiceLine[0]);
            track.Sort();
            AssetDatabase.CreateAsset(track, path);
            return track;
        }

        private static VideoClip Stub(Spec spec, CutsceneMotionTrack track, bool force)
        {
            GrayboxKit.EnsureFolder(VideoFolder);
            var path = $"{VideoFolder}/Stub_{spec.id}.webm";
            var existing = AssetDatabase.LoadAssetAtPath<VideoClip>(path);
            if (existing != null && !force && Mathf.Abs((float)existing.length - spec.seconds) < 0.5f)
                return existing;

            var frames = Mathf.CeilToInt(spec.seconds * Fps);
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var pixels = new Color32[Width * Height];
            var attributes = new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps),
                width = Width,
                height = Height,
                includeAlpha = false,
                bitRateMode = VideoBitrateMode.Low
            };

            var full = Path.GetFullPath(path);
            using (var encoder = new MediaEncoder(full, attributes))
            {
                for (var f = 0; f < frames; f++)
                {
                    Paint(pixels, f / (float)Fps, spec.seconds, track);
                    texture.SetPixels32(pixels);
                    texture.Apply(false);
                    encoder.AddFrame(texture);
                }
            }

            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<VideoClip>(path);
        }

        private static Color32 KindColor(CutsceneMotionKind kind) => kind switch
        {
            CutsceneMotionKind.Gunshot => new Color32(230, 40, 30, 255),
            CutsceneMotionKind.Fall => new Color32(240, 150, 30, 255),
            CutsceneMotionKind.Jolt => new Color32(240, 210, 60, 255),
            CutsceneMotionKind.Shake => new Color32(80, 140, 240, 255),
            CutsceneMotionKind.Pulse => new Color32(220, 70, 140, 255),
            CutsceneMotionKind.Tilt => new Color32(90, 200, 120, 255),
            _ => new Color32(150, 150, 150, 255)
        };

        private static void Paint(Color32[] pixels, float t, float length, CutsceneMotionTrack track)
        {
            var flash = 0f;
            var tint = new Color32(255, 255, 255, 255);
            var pulse = 0f;
            if (track != null)
            {
                foreach (var m in track.marks)
                {
                    var since = t - m.time;
                    if (since < 0f)
                        continue;
                    switch (m.kind)
                    {
                        case CutsceneMotionKind.Gunshot:
                        case CutsceneMotionKind.Jolt:
                        case CutsceneMotionKind.Fall:
                            if (since < 0.35f)
                            {
                                var k = 1f - since / 0.35f;
                                if (k > flash)
                                {
                                    flash = k;
                                    tint = KindColor(m.kind);
                                }
                            }

                            break;
                        case CutsceneMotionKind.Pulse:
                            if (since < 0.3f)
                                pulse = Mathf.Max(pulse, (1f - since / 0.3f) * Mathf.Max(0.2f, m.strength));
                            break;
                        case CutsceneMotionKind.Shake:
                            if (since < m.duration)
                                flash = Mathf.Max(flash, 0.12f * (Mathf.Sin(since * 40f) * 0.5f + 0.5f));
                            break;
                    }
                }
            }

            var bg = new Color32(12, 12, 14, 255);
            var barY0 = 24;
            var barY1 = 40;
            var fill = Mathf.RoundToInt(Mathf.Clamp01(t / Mathf.Max(0.1f, length)) * (Width - 40)) + 20;
            var cx = Width / 2;
            var cy = Height / 2 + 20;
            var radius = 20f + pulse * 60f;
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    Color32 c = bg;
                    if (flash > 0f)
                        c = Color32.Lerp(bg, tint, flash);
                    if (pulse > 0f)
                    {
                        var dx = x - cx;
                        var dy = y - cy;
                        if (dx * dx + dy * dy < radius * radius)
                            c = Color32.Lerp(c, KindColor(CutsceneMotionKind.Pulse), 0.4f + 0.6f * pulse);
                    }

                    if (y >= barY0 && y <= barY1 && x >= 20 && x < Width - 20)
                        c = x < fill ? new Color32(200, 200, 200, 255) : new Color32(50, 50, 55, 255);
                    pixels[y * Width + x] = c;
                }
            }

            if (track == null)
                return;
            foreach (var m in track.marks)
            {
                var x = 20 + Mathf.RoundToInt(Mathf.Clamp01(m.time / Mathf.Max(0.1f, length)) * (Width - 40));
                var color = KindColor(m.kind);
                for (var y = barY1 + 2; y < barY1 + 18; y++)
                for (var dx = -2; dx <= 2; dx++)
                {
                    var px = Mathf.Clamp(x + dx, 0, Width - 1);
                    pixels[y * Width + px] = color;
                }
            }
        }
    }
}
