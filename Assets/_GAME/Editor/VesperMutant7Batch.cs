using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using Vesper.EditorArt;
using UnityEngine;
using Vesper.EditorCutscenes;
using Vesper.EditorSetup;
using Object = UnityEngine.Object;

internal static class VesperMutant7Batch
{
    private const string Source = "Assets/MonsterMutant 7";
    private const string Output = "Assets/_GAME/Resources/MonsterMutant7";

    public static void Build()
    {
        try
        {
            Prepare();
            VesperPolishPreview.CaptureMutant7();
            if (!CutsceneVideoRenderer.RenderAll())
                throw new InvalidOperationException("Vesper cutscene render failed.");
            VesperBuild.BatchTo("Build-Stride");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void BuildVoice()
    {
        try
        {
            ValidateVoice();
            VesperBuild.BatchTo("Build-Voice");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    [Serializable]
    private sealed class VoiceIndex
    {
        public VoiceTrack[] tracks;
    }

    [Serializable]
    private sealed class VoiceTrack
    {
        public string id;
        public float seconds;
        public VoiceLine[] lines;
    }

    [Serializable]
    private sealed class VoiceLine
    {
        public float time;
        public string text;
    }

    private static void ValidateVoice()
    {
        var index = Resources.Load<TextAsset>("VoiceSubtitles");
        var tracks = index == null ? null : JsonUtility.FromJson<VoiceIndex>(index.text)?.tracks;
        if (tracks == null || tracks.Length != 20 || tracks.Select(track => track.id).Distinct().Count() != 20)
            throw new InvalidOperationException("Voice build needs 20 distinct subtitle tracks.");

        foreach (var track in tracks)
        {
            var clip = Resources.Load<AudioClip>("Audio/" + track.id);
            if (clip == null || Mathf.Abs(clip.length - track.seconds) > .06f ||
                track.lines.Length == 0 || track.lines[0].time != 0f)
                throw new InvalidOperationException("Audio and subtitle timing do not match for " + track.id);
            var prior = -1f;
            foreach (var line in track.lines)
            {
                if (line.time <= prior || line.time >= clip.length || string.IsNullOrWhiteSpace(line.text))
                    throw new InvalidOperationException("Invalid subtitle timing for " + track.id);
                prior = line.time;
            }
        }

        Debug.Log("[VESPER VOICE] Checked all 20 imported clips against their subtitle timestamps.");
    }

    public static void BuildPov()
    {
        try
        {
            foreach (var name in new[] { "Metro", "Base" })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/_GAME/Scenes/{name}.unity");
                var removed = 0;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var figure in root.GetComponentsInChildren<Transform>(true))
                    if (figure.name.StartsWith("Survivor_", StringComparison.Ordinal) && VesperHumanModels.RemoveCap(figure))
                        removed++;

                if (removed > 0)
                    EditorSceneManager.SaveScene(scene);
                Debug.Log($"[VESPER POV] {name}: {removed} bodies updated");
            }

            if (!CutsceneVideoRenderer.RenderAll())
                throw new InvalidOperationException("Vesper cutscene render failed.");
            VesperBuild.BatchTo("Build-POV");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void Prepare()
    {
        if (!AssetDatabase.IsValidFolder(Output))
            AssetDatabase.CreateFolder("Assets/_GAME/Resources", "MonsterMutant7");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/Prefab/Base mesh MonsterMutant7 skin1.prefab");
        if (prefab == null)
            throw new InvalidOperationException("Monster Mutant 7 prefab is missing.");

        var root = new GameObject("Monster Mutant 7");
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            var material = PrepareMaterial();
            foreach (var renderer in renderers)
            {
                // The legacy prefab's separate teeth drift away from the head with this imported rig.
                if (renderer.name is "teeth1" or "teeth2")
                {
                    renderer.enabled = false;
                    continue;
                }

                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            }

            var bindPose = model.GetComponentsInChildren<Transform>()
                .Select(joint => (joint, joint.localPosition, joint.localRotation, joint.localScale)).ToArray();
            SaveClip("Idle", "idle1", model);
            SaveClip("Walk", "walk3", model);
            SaveClip("Run", "run3", model);
            SaveClip("Attack", "attack1", model);
            SaveClip("Jump", "jump", model);
            SaveClip("Death", "death1", model);
            SaveClip("Alert", "rage", model);
            SaveClip("Hit", "gethit1", model);
            foreach (var (joint, position, rotation, scale) in bindPose)
            {
                joint.localPosition = position;
                joint.localRotation = rotation;
                joint.localScale = scale;
            }

            PrefabUtility.SaveAsPrefabAsset(root, Output + "/Model.prefab");
            AssetDatabase.SaveAssets();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static AnimationClip SaveClip(string label, string name, GameObject model)
    {
        var path = $"{Source}/Animations/MutantMonster2@{name}.fbx";
        var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(candidate => !candidate.name.StartsWith("__preview__", StringComparison.Ordinal));
        if (source == null)
            throw new InvalidOperationException("Missing authored animation: " + path);

        var destination = $"{Output}/{label}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(destination);
        if (clip == null)
        {
            clip = Object.Instantiate(source);
            AssetDatabase.CreateAsset(clip, destination);
        }
        else
        {
            EditorUtility.CopySerialized(source, clip);
        }
        clip.name = label;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = label == "Idle" || label == "Walk" || label == "Run" || label == "Attack";
        settings.keepOriginalPositionXZ = true;
        settings.keepOriginalOrientation = true;
        settings.keepOriginalPositionY = true;
        settings.loopBlendPositionXZ = false;
        settings.loopBlendPositionY = true;
        settings.loopBlendOrientation = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        var hips = model.GetComponentsInChildren<Transform>().First(joint => joint.name == "Character1_Hips");
        var bindings = AnimationUtility.GetCurveBindings(clip);
        var bound = bindings.Count(binding => binding.path.Length > 0 && model.transform.Find(binding.path) != null);
        clip.SampleAnimation(model, .12f * clip.length);
        var pose = hips.localRotation;
        var start = hips.localPosition;
        clip.SampleAnimation(model, .47f * clip.length);
        var angle = Quaternion.Angle(pose, hips.localRotation);
        var movement = (hips.localPosition - start).magnitude;
        if (bound < 25 || (angle < .05f && movement < .001f))
            throw new InvalidOperationException($"Clip {name} isn't moving the imported rig ({bound} bindings, {angle:F2}°, {movement:F3}).");
        Debug.Log($"[Mutant7] {label} <- {source.name}: {clip.length:F2}s, {bound} bindings, hips {angle:F1}°");
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static Material PrepareMaterial()
    {
        var destination = Output + "/Body.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(destination);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, destination);
        }
        var textures = Source + "/Texture/textures skin1 body v2/1_";
        material.SetColor("_BaseColor", new Color(.86f, .85f, .81f));
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + "Albedo.tga"));
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + "Normal.tga"));
        material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + "metalic+gloss.tga"));
        material.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + "Occlusion.tga"));
        material.SetFloat("_Cull", 0f);
        material.SetFloat("_Metallic", .26f);
        material.SetFloat("_Smoothness", .36f);
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.EnableKeyword("_OCCLUSIONMAP");
        EditorUtility.SetDirty(material);
        return material;
    }
}