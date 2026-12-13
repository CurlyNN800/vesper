using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Vesper.Graybox;

internal static class VesperPolishPreview
{
        private static readonly string Folder = Path.GetFullPath("../Vesper-Cast-Media");

    public static void Capture()
    {
        Directory.CreateDirectory(Folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.40f, .43f, .47f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = Vector3.down * .07f;
        floor.transform.localScale = new Vector3(12, .12f, 12);
        floor.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            color = new Color(.22f, .24f, .25f)
        };
        LightAt("Key", new Vector3(49f, -32f, 0), 2f, new Color(1f, .88f, .73f));
        LightAt("Fill", new Vector3(23f, 118f, 0), 1.2f, new Color(.66f, .77f, 1f));

        var names = new[] { "RailInfected", "GauntHunter" };
        var models = names.Select(name =>
        {
            var prefab = Resources.Load<GameObject>("Infected/" + name);
            if (!prefab) throw new InvalidOperationException("Missing baked model: " + name);
            var obj = Object.Instantiate(prefab);
            var idle = Resources.Load<AnimationClip>("Infected/" + name + "_Idle");
            if (!idle) throw new InvalidOperationException("Missing Idle: " + name);
            idle.SampleAnimation(obj, .39f);
            return obj;
        }).ToArray();

        models[0].transform.SetPositionAndRotation(new Vector3(-.68f, 0, 0), Quaternion.Euler(0, -17f, 0));
        models[1].transform.SetPositionAndRotation(new Vector3(.68f, 0, .05f), Quaternion.Euler(0, 14f, 0));
        Shot("Infected", new Vector3(.15f, 1.23f, 3.5f), new Vector3(0, .85f, 0));
        Object.DestroyImmediate(models[0]);
        models[1].transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, -33f, 0));
        var attack = Resources.Load<AnimationClip>("Infected/GauntHunter_Attack");
        attack.SampleAnimation(models[1], .45f);
        Shot("Gaunt-attack", new Vector3(.36f, 1.1f, 2.85f), new Vector3(0, .79f, 0));

    }

    public static void CaptureMetro()
    {
        Directory.CreateDirectory(Folder);
        var metro = EditorSceneManager.OpenScene("Assets/_GAME/Scenes/Metro.unity");
        foreach (var root in metro.GetRootGameObjects())
        foreach (var item in root.GetComponentsInChildren<Transform>(true))
        {
            if (!item.name.StartsWith("Marker_", StringComparison.Ordinal))
                continue;
            foreach (var marker in item.GetComponentsInChildren<Renderer>(true))
                marker.enabled = false;
        }

        LightAt("Preview fill", new Vector3(66f, -29f, 0), 1.15f, new Color(.86f, .90f, 1f));
        var layout = GrayboxKit.LoadLayout();
        var pose = layout.Evaluate(layout.metro, layout.metroStationStart);
        var center = pose.position + pose.FlatRotation *
            new Vector3(2.75f, MetroGraybox.PlatformTop, layout.metroStationLength * .5f);
        Shot("Metro-survivor", center + pose.FlatRotation * new Vector3(1.05f, 1.65f, -1.50f), center + Vector3.up * .12f);
    }

    public static void CaptureMutant7()
    {
        var folder = Path.GetFullPath("../Vesper-Stride-Media");
        Directory.CreateDirectory(folder);
        var scene = EditorSceneManager.OpenScene("Assets/_GAME/Scenes/Metro.unity");
        foreach (var root in scene.GetRootGameObjects())
        foreach (var item in root.GetComponentsInChildren<Transform>(true))
            if (item.name.StartsWith("Marker_", StringComparison.Ordinal))
                foreach (var marker in item.GetComponentsInChildren<Renderer>(true))
                    marker.enabled = false;

        var layout = GrayboxKit.LoadLayout();
        var pose = layout.Evaluate(layout.metro, layout.metroStationStart);
        var position = pose.position + pose.FlatRotation *
            new Vector3(1.95f, MetroGraybox.PlatformTop + .015f, layout.metroStationLength * .57f);
        var prefab = Resources.Load<GameObject>("MonsterMutant7/Model");
        var instance = Object.Instantiate(prefab, position, pose.FlatRotation);
        var animator = instance.GetComponentInChildren<Animator>();
        animator.enabled = false;
        LightAt("Mutant rim", new Vector3(41f, 145f, 0), 1.65f, new Color(.81f, .83f, .82f));
        LightAt("Mutant fill", new Vector3(54f, -23f, 0), 1.20f, new Color(.91f, .87f, .83f));

        CaptureStride(animator, position, pose.FlatRotation, folder);
        var run = Resources.Load<AnimationClip>("MonsterMutant7/Run");
        SampleMutant(animator, run, .32f);
        Shot("Mutant-Metro-Run", position + pose.FlatRotation * new Vector3(.88f, 1.04f, 4.1f),
            position + Vector3.up * .86f, folder);

        var attack = Resources.Load<AnimationClip>("MonsterMutant7/Attack");
        SampleMutant(animator, attack, .49f);
        Shot("Mutant-Metro-Attack", position + pose.FlatRotation * new Vector3(-1.32f, 1.18f, 3.45f),
            position + Vector3.up * .86f, folder);
    }

    private static void CaptureStride(Animator animator, Vector3 position, Quaternion direction, string folder)
    {
        const int width = 1280, height = 720, fps = 30;
        var camera = new GameObject("Motion preview").AddComponent<Camera>();
        camera.fieldOfView = 40f;
        var target = RenderTexture.GetTemporary(width, height, 24);
        var frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        var video = new VideoTrackAttributes
        {
            frameRate = new MediaRational(fps), width = width, height = height,
            includeAlpha = false, bitRateMode = VideoBitrateMode.High
        };
        try
        {
            camera.targetTexture = target;
            using var encoder = new MediaEncoder(Path.Combine(folder, "Stride.mp4"), video);
            foreach (var name in new[] { "Walk", "Run" })
            {
                var clip = Resources.Load<AnimationClip>("MonsterMutant7/" + name);
                for (var i = 0; i < fps * 4; i++)
                {
                    var seconds = (float)i / fps;
                    SampleMutant(animator, clip, Mathf.Repeat(seconds / clip.length, 1f));
                    var angle = Mathf.Lerp(-62f, 20f, Mathf.SmoothStep(0f, 1f, seconds / 4f));
                    camera.transform.position = position + direction * Quaternion.Euler(0, angle, 0) * new Vector3(0, 1.12f, 3.95f);
                    camera.transform.LookAt(position + Vector3.up * 1.03f);
                    camera.Render();
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    frame.Apply();
                    encoder.AddFrame(frame);
                }
            }
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(frame);
            Object.DestroyImmediate(camera.gameObject);
        }
    }

    private static void SampleMutant(Animator animator, AnimationClip clip, float phase)
    {
        clip.SampleAnimation(animator.gameObject, clip.length * phase);
        var reference = animator.transform.Find("Character1_Reference");
        var offset = reference.localPosition;
        reference.localPosition = new Vector3(0f, offset.y, 0f);
    }

    private static void LightAt(string name, Vector3 rotation, float intensity, Color color)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = color;
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(rotation);
    }

    private static void Shot(string name, Vector3 eye, Vector3 subject, string folder = null)
    {
        var camera = new GameObject("Preview camera").AddComponent<Camera>();
        camera.transform.position = eye;
        camera.transform.LookAt(subject);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.085f, .102f, .115f);
        camera.fieldOfView = 42f;
        var previous = RenderTexture.active;
        var buffer = RenderTexture.GetTemporary(1280, 720, 24);
        var frame = new Texture2D(buffer.width, buffer.height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = buffer;
            camera.Render();
            RenderTexture.active = buffer;
            frame.ReadPixels(new Rect(0, 0, buffer.width, buffer.height), 0, 0);
            frame.Apply();
            File.WriteAllBytes(Path.Combine(folder ?? Folder, name + ".png"), frame.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(buffer);
            Object.DestroyImmediate(frame);
            Object.DestroyImmediate(camera.gameObject);
        }
    }
}
