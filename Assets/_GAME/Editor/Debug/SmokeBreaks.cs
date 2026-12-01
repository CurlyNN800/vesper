using System.Collections;
using UnityEditor;
using UnityEngine;
using Vesper.Audio;
using Vesper.Combat;
using Vesper.Decay;
using Vesper.Enemies;
using Vesper.UI;
using Vesper.Visuals;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeBreaks
    {
        private struct Snapshot
        {
            public float decay;
            public float vignette;
            public float dull;
            public float stain;
            public float scale;
        }

        static SmokeBreaks()
        {
            SmokeProbe.RegisterBeforeFinale(Breaks);
            SmokeProbe.Register(Settings);
        }

        private static IEnumerator Place(SmokeProbe.SmokeContext c, int segment, float offset)
        {
            yield return c.Ride(c.layout.GetSegmentOffset(segment) + offset, 0f);
            yield return c.Wait(2.2f);
        }

        private static Snapshot Take(RealityBreaks breaks) => new Snapshot
        {
            decay = breaks.Decay,
            vignette = breaks.VignetteAmount,
            dull = AudioManager.Dullness,
            stain = breaks.StainAmount,
            scale = breaks.Stain != null && breaks.StainAmount > 0f ? breaks.Stain.localScale.x : 0f
        };

        private static IEnumerator Breaks(SmokeProbe.SmokeContext c)
        {
            var breaks = RealityBreaks.Instance != null ? RealityBreaks.Instance : Object.FindFirstObjectByType<RealityBreaks>();
            c.Check(breaks != null, "Прорывы реальности: компонент RealityBreaks в Core");
            if (breaks == null)
                yield break;
            c.Check(breaks.HasOverlay, "Прорывы: шейдер Vesper/RealityBreak найден, наложения созданы");

            var rate = BreakSettings.Rate;
            var strength = BreakSettings.Strength;
            var peaceful = PeacefulMode.Enabled;
            var health = PlayerHealth.Instance;
            if (health != null)
                health.Invulnerable = true;
            PeacefulMode.Enabled = true;
            MutantSpawner.Instance?.DespawnAll();
            BreakSettings.Rate = BreakSettings.Frequency.Normal;
            BreakSettings.Strength = 1f;
            RealityBreaks.Suppressed = false;

            yield return Place(c, 0, 30f);
            c.Check(breaks.Location == 0, $"Прорывы: в начале леса локация {breaks.Location} (ждали 0)");
            breaks.Reschedule();
            c.Check(breaks.NextIn >= 119f && breaks.NextIn <= 241f, $"Лес: следующий прорыв через {breaks.NextIn:0} с (120–240)");
            var early = Take(breaks);

            var shown = breaks.Shown;
            breaks.ForceBreak();
            c.Check(breaks.Showing, $"ForceBreak: вспышка показана ({breaks.LastKind}{(breaks.IsProcedural(breaks.LastKind) ? ", процедурная" : ", PNG")})");
            var start = Time.realtimeSinceStartup;
            yield return c.WaitFor(() => !breaks.Showing, 3f);
            var lasted = Time.realtimeSinceStartup - start;
            c.Check(!breaks.Showing && breaks.Shown == shown + 1, $"Вспышка погасла сама (показов {breaks.Shown - shown})");
            c.Check(breaks.LastDuration >= RealityBreaks.MinDuration - 0.02f && breaks.LastDuration <= RealityBreaks.MaxDuration + 0.05f && lasted <= RealityBreaks.MaxDuration + 0.25f,
                $"Длительность вспышки {breaks.LastDuration:0.00} с (по часам {lasted:0.00} с), норма 0.3–0.7");

            yield return Place(c, 1, 60f);
            c.Check(breaks.Location == 1, $"Прорывы: в метро локация {breaks.Location} (ждали 1)");
            breaks.Reschedule();
            c.Check(breaks.NextIn >= 39f && breaks.NextIn <= 91f, $"Метро: следующий прорыв через {breaks.NextIn:0} с (40–90)");

            yield return Place(c, 2, 20f);
            MutantSpawner.Instance?.DespawnAll();
            c.Check(breaks.Location == 2, $"Прорывы: на базе локация {breaks.Location} (ждали 2)");
            breaks.Reschedule();
            c.Check(breaks.NextIn >= 7f && breaks.NextIn <= 21f, $"База: следующий прорыв через {breaks.NextIn:0.0} с (8–20)");
            shown = breaks.Shown;
            yield return c.WaitFor(() => breaks.Shown > shown, 26f);
            c.Check(breaks.Shown > shown || breaks.Blocked, $"База: прорыв пришёл сам за ≤ 26 с (показов {breaks.Shown - shown}{(breaks.Blocked ? ", сейчас заблокирован" : "")})");

            var late = Take(breaks);
            c.Check(late.decay > early.decay + 0.4f, $"Угасание по пути: {early.decay:0.00} → {late.decay:0.00}");
            c.Check(late.vignette > early.vignette + 0.3f && late.vignette <= 1f, $"Виньетка сужается: {early.vignette:0.00} → {late.vignette:0.00}");
            c.Check(late.dull > early.dull + 0.3f, $"Звуки глохнут: {early.dull:0.00} → {late.dull:0.00} (−{late.dull * AudioDull.MaxCut * 100f:0}% громкости в конце)");
            c.Check(breaks.Stain != null && breaks.Stain.parent != null && breaks.Stain.parent.name == "Bench", $"Пятно крови — дочерний объект сиденья ({(breaks.Stain != null && breaks.Stain.parent != null ? breaks.Stain.parent.name : "нет")})");
            c.Check(late.stain > early.stain + 0.3f && late.scale > early.scale, $"Пятно растёт: {early.stain:0.00} → {late.stain:0.00}, масштаб {early.scale:0.00} → {late.scale:0.00}");

            RealityBreaks.Suppressed = true;
            c.Check(breaks.Blocked, "RealityBreaks.Suppressed блокирует прорывы");
            RealityBreaks.Suppressed = false;

            BreakSettings.Rate = BreakSettings.Frequency.Off;
            c.Check(float.IsInfinity(RealityBreaks.IntervalFor(2).x) && float.IsInfinity(breaks.NextIn), $"«Выкл»: прорывов не запланировано (через {breaks.NextIn} с)");
            shown = breaks.Shown;
            yield return c.Wait(4f);
            c.Check(breaks.Shown == shown, "«Выкл»: за 4 с на базе ни одной вспышки");

            BreakSettings.Rate = BreakSettings.Frequency.Often;
            c.Check(Mathf.Approximately(RealityBreaks.IntervalFor(2).y, 10f) && breaks.NextIn <= 10.5f, $"«Часто»: на базе 4–10 с (через {breaks.NextIn:0.0} с)");
            BreakSettings.Rate = BreakSettings.Frequency.Rare;
            c.Check(Mathf.Approximately(RealityBreaks.IntervalFor(0).x, 240f), "«Редко»: в лесу от 4 мин");

            BreakSettings.Strength = 0f;
            yield return c.Wait(2.5f);
            c.Check(AudioManager.Dullness < 0.01f && breaks.StainAmount < 0.01f && breaks.VignetteAmount < 0.1f,
                $"Сила 0%: глушение {AudioManager.Dullness:0.00}, пятно {breaks.StainAmount:0.00}, виньетка {breaks.VignetteAmount:0.00}");

            BreakSettings.Rate = rate;
            BreakSettings.Strength = strength;
            PeacefulMode.Enabled = peaceful;
            if (health != null)
                health.Invulnerable = false;
        }

        private static IEnumerator Settings(SmokeProbe.SmokeContext c)
        {
            var page = GameFlow.Instance != null ? System.Array.Find(Resources.FindObjectsOfTypeAll<Transform>(), t => t.name == "Settings" && t.gameObject.scene.IsValid()) : null;
            var text = "";
            if (page != null)
            {
                foreach (var label in page.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                    text += label.text + "|";
            }

            c.Check(text.Contains("Прорывы реальности") && text.Contains("Сила прорывов"), "В настройках есть частота и сила прорывов реальности");
            yield return null;
        }
    }
}
