using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Visuals;
using Feature = Vesper.Visuals.GraphicsQuality.Feature;
using Object = UnityEngine.Object;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeGraphics
    {
        private static readonly int PuddleWeightId = Shader.PropertyToID("_VesperPuddleWeight");
        private static readonly int FogWeightId = Shader.PropertyToID("_VesperMetroFogWeight");
        private static readonly int BeamColorId = Shader.PropertyToID("_VesperBeamColor");

        static SmokeGraphics() => SmokeProbe.RegisterBeforeFinale(Features);

        private static bool Active(Feature feature)
        {
            switch (feature)
            {
                case Feature.Fog:
                    var fog = MetroVolumetrics.Instance;
                    return fog.Weight > 0.1f && fog.FogVisible && fog.Headlight != null && fog.Headlight.enabled && Beam() > 0f;
                case Feature.Grade:
                    return LocationGrade.Instance.Weight > 0.5f;
                case Feature.Particles:
                    return AirParticles.Instance.Alive > 50 && Dust() > 50;
                case Feature.Reflections:
                    return PuddleReflections.Instance.Weight > 0.5f && Shader.GetGlobalFloat(PuddleWeightId) > 0.5f;
                default:
                    return BaseBounce.Instance.Lit > 0 && BounceLights() > 0;
            }
        }

        private static bool Inactive(Feature feature)
        {
            switch (feature)
            {
                case Feature.Fog:
                    var fog = MetroVolumetrics.Instance;
                    return fog.Weight <= 0f && !fog.FogVisible && (fog.Headlight == null || !fog.Headlight.enabled) && Beam() <= 0f && Shader.GetGlobalFloat(FogWeightId) <= 0f;
                case Feature.Grade:
                    return LocationGrade.Instance.Weight <= 0f;
                case Feature.Particles:
                    return AirParticles.Instance.Alive == 0 && Dust() == 0 && MutantFx.Alive == 0;
                case Feature.Reflections:
                    return PuddleReflections.Instance.Weight <= 0f && Shader.GetGlobalFloat(PuddleWeightId) <= 0f;
                default:
                    return BaseBounce.Instance.Lit == 0 && BounceLights() == 0;
            }
        }

        private static float Beam() => ((Vector3)Shader.GetGlobalVector(BeamColorId)).magnitude;

        private static int Dust()
        {
            var child = AirParticles.Instance.transform.Find("AirParticles");
            return child != null ? child.GetComponent<ParticleSystem>().particleCount : 0;
        }

        private static int BounceLights()
        {
            var count = 0;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.enabled && light.name.StartsWith("BaseBounce_"))
                    count++;
            }

            return count;
        }

        private static bool Expected(Feature feature, string scene) =>
            feature == Feature.Fog ? scene == "Metro" : feature != Feature.BaseLight || scene == "Base";

        private static IEnumerator Features(SmokeProbe.SmokeContext c)
        {
            var ready = MetroVolumetrics.Instance != null && LocationGrade.Instance != null && AirParticles.Instance != null && PuddleReflections.Instance != null && BaseBounce.Instance != null;
            c.Check(ready, "Переключатели графики: все системы в Core");
            if (!ready)
                yield break;

            var all = (Feature[])Enum.GetValues(typeof(Feature));
            c.Check(all.Length == GraphicsQuality.FeatureCount, $"Переключателей графики: {GraphicsQuality.FeatureCount}");
            var low = GraphicsQuality.Low;
            var kept = new bool[all.Length];
            GraphicsQuality.Low = false;
            var health = PlayerHealth.Instance;
            var invulnerable = health.Invulnerable;
            health.Invulnerable = true;
            for (var i = 0; i < all.Length; i++)
            {
                kept[i] = GraphicsQuality.Get(all[i]);
                GraphicsQuality.Set(all[i], true);
            }

            foreach (var scene in new[] { "Forest", "Metro", "Base" })
            {
                var e = scene == "Forest" ? c.director.List.events.Find(x => x.scene == scene && x.distance > 300f) : c.director.List.Find(TrackEventKind.Station);
                yield return c.Ride(scene == "Base" ? c.layout.TotalLength - 60f : e.distance + 20f, 0f);
                yield return c.WaitFor(() => Array.TrueForAll(all, f => Expected(f, scene) ? Active(f) : Inactive(f)), 10f);
                yield return Scene(c, scene, all);
            }

            Persistence(c, all);
            Labels(c, all);
            yield return Bursts(c);
            yield return Comfort(c);

            for (var i = 0; i < all.Length; i++)
                GraphicsQuality.Set(all[i], kept[i]);
            GraphicsQuality.Low = low;
            health.Invulnerable = invulnerable;
            yield return c.Ride(c.director.List.Find(TrackEventKind.Loop).distance - 30f, 0f);
        }

        private static IEnumerator Scene(SmokeProbe.SmokeContext c, string scene, Feature[] all)
        {
            foreach (var feature in all)
            {
                if (!Expected(feature, scene))
                {
                    c.Check(Inactive(feature), $"{scene}: {feature} здесь не работает");
                    continue;
                }

                var before = Active(feature);
                GraphicsQuality.Set(feature, false);
                yield return c.WaitFor(() => Inactive(feature), 0.5f);
                var off = Inactive(feature);
                var others = "";
                foreach (var other in all)
                {
                    if (other != feature && Expected(other, scene) && !Active(other))
                        others += other + " ";
                }

                GraphicsQuality.Set(feature, true);
                yield return c.WaitFor(() => Active(feature), 10f);
                var back = Active(feature);
                c.Check(before && off && others == "" && back,
                    $"{scene}: {feature} — до: {before}, выключается полностью: {off}, задело: {(others == "" ? "ничего" : others)}, снова включено: {back}");
            }
        }

        private static void Persistence(SmokeProbe.SmokeContext c, Feature[] all)
        {
            var states = typeof(GraphicsQuality).GetField("States", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as Array;
            var wrong = "";
            foreach (var feature in all)
            {
                foreach (var value in new[] { false, true })
                {
                    GraphicsQuality.Set(feature, value);
                    if (states != null)
                        Array.Clear(states, 0, states.Length);
                    if (PlayerPrefs.GetInt("Vesper.Gfx." + feature, -1) != (value ? 1 : 0) || GraphicsQuality.Get(feature) != value)
                        wrong += $"{feature}={value} ";
                }
            }

            c.Check(states != null && wrong == "", $"Переключатели графики сохраняются {(wrong == "" ? "" : "— не сохранились: " + wrong)}");
        }

        private static void Labels(SmokeProbe.SmokeContext c, Feature[] all)
        {
            var fired = 0;
            void OnFeature(Feature f, bool v) => fired++;
            GraphicsQuality.FeatureChanged += OnFeature;
            var ok = true;
            foreach (var feature in all)
            {
                ok &= GraphicsQuality.On(feature) && GraphicsQuality.LabelOf(feature).EndsWith(": вкл");
                GraphicsQuality.Set(feature, false);
                ok &= !GraphicsQuality.On(feature) && GraphicsQuality.LabelOf(feature).EndsWith(": выкл");
                GraphicsQuality.Set(feature, true);
            }

            GraphicsQuality.Low = true;
            foreach (var feature in all)
                ok &= !GraphicsQuality.On(feature) && GraphicsQuality.Get(feature) && GraphicsQuality.LabelOf(feature).EndsWith("выкл (низкое качество)");
            GraphicsQuality.Low = false;
            GraphicsQuality.FeatureChanged -= OnFeature;
            c.Check(ok && fired == all.Length * 2, $"Подписи переключателей графики верны, событий {fired}");
        }

        private static IEnumerator Bursts(SmokeProbe.SmokeContext c)
        {
            var eye = Camera.main.transform;
            var point = eye.position + eye.forward * 3f;
            MutantFx.Death(point, Vector3.up);
            var on = MutantFx.Alive;
            GraphicsQuality.Set(Feature.Particles, false);
            yield return c.WaitFor(() => MutantFx.Alive == 0, 0.5f);
            var cleared = MutantFx.Alive;
            MutantFx.Hit(point, Vector3.up, 1f);
            MutantFx.Death(point, Vector3.up);
            var off = MutantFx.Alive;
            GraphicsQuality.Set(Feature.Particles, true);
            c.Check(on > 0 && cleared == 0 && off == 0, $"Кровь и пепел мутантов: с частицами {on}, без них {cleared} и {off}");
        }

        private static string Sickening(VolumeProfile profile)
        {
            var found = "";
            if (profile.TryGet(out MotionBlur blur) && blur.active && blur.intensity.overrideState && blur.intensity.value > 0f)
                found += "MotionBlur ";
            if (profile.TryGet(out LensDistortion lens) && lens.active && lens.intensity.overrideState && Mathf.Abs(lens.intensity.value) > 0f)
                found += "LensDistortion ";
            if (profile.TryGet(out ChromaticAberration chroma) && chroma.active && chroma.intensity.overrideState && chroma.intensity.value > 0f)
                found += "ChromaticAberration ";
            if (profile.TryGet(out PaniniProjection panini) && panini.active && panini.distance.overrideState && panini.distance.value > 0f)
                found += "PaniniProjection ";
            if (profile.TryGet(out DepthOfField focus) && focus.active && focus.mode.overrideState && focus.mode.value != DepthOfFieldMode.Off)
                found += "DepthOfField ";
            return found;
        }

        private static IEnumerator Comfort(SmokeProbe.SmokeContext c)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var found = Sickening(AssetDatabase.LoadAssetAtPath<VolumeProfile>(path));
                c.Check(found == "", $"Профиль {path} без укачивающих эффектов {found}");
            }

            yield return c.WaitFor(() => GlitchLook.Weight <= 0.001f && MemoryLook.Weight <= 0.001f, 20f);
            yield return null;
            yield return null;
            var volumes = new List<string>();
            foreach (var volume in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                var profile = volume.HasInstantiatedProfile() ? volume.profile : volume.sharedProfile;
                if (volume.weight <= 0f || profile == null)
                    continue;
                var found = Sickening(profile);
                if (found != "")
                    volumes.Add($"{volume.name}: {found}");
            }

            c.Check(volumes.Count == 0, $"Действующие Volume без укачивающих эффектов {string.Join(", ", volumes)}");
            var stack = VolumeManager.instance.stack;
            var blur = stack.GetComponent<MotionBlur>();
            var lens = stack.GetComponent<LensDistortion>();
            var chroma = stack.GetComponent<ChromaticAberration>();
            var panini = stack.GetComponent<PaniniProjection>();
            var focus = stack.GetComponent<DepthOfField>();
            c.Check(!blur.IsActive() && !lens.IsActive() && !chroma.IsActive() && !panini.IsActive() && !focus.IsActive(),
                $"Стек постобработки: размытие {blur.intensity.value:0.00}, линза {lens.intensity.value:0.00}, хроматика {chroma.intensity.value:0.00}, панини {panini.distance.value:0.00}, глубина резкости {focus.mode.value}");
        }
    }
}
