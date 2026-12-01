using System.Collections;
using UnityEditor;
using UnityEngine;
using Vesper.Combat;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Flashbacks;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeFlashback
    {
        private const string SmokeKey = "Vesper.SmokeProbe.Active";

        static SmokeFlashback()
        {
            SmokeProbe.RegisterBeforeFinale(Run);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SmokeKey, false))
                Flashback.AutoTrigger = false;
        }

        private static IEnumerator Run(SmokeProbe.SmokeContext c)
        {
            var station = c.director != null ? c.director.List.Find(TrackEventKind.Station) : null;
            c.Check(station != null, "Флешбэк: есть событие Station");
            if (station == null)
                yield break;
            var peaceful = PeacefulMode.Enabled;
            PeacefulMode.Enabled = false;
            yield return c.Ride(station.distance + 5f, 0f);
            yield return c.WaitFor(() => Flashback.Instance != null, 20f);
            var fb = Flashback.Instance;
            c.Check(fb != null && fb.Stage != null && !fb.Stage.activeSelf && !fb.Running, "Флешбэк: Flashback_Station в метро, постановка выключена");
            if (fb == null)
            {
                PeacefulMode.Enabled = peaceful;
                yield break;
            }

            var health = PlayerHealth.Instance;
            var fails = health != null ? health.FailCount : 0;
            var defaultDuration = fb.Duration;
            c.Check(defaultDuration >= 40f && defaultDuration <= 60f, $"Флешбэк: длительность по умолчанию {defaultDuration:0} с (40–60)");
            Flashback.AutoTrigger = true;
            Flashback.Rearm();
            var runs = Flashback.RunCount;
            fb.Duration = 14f;

            yield return c.Ride(fb.ZoneFrom - 6f, 4f);
            yield return c.WaitFor(() => c.mover.GlobalDistance > fb.ZoneFrom + 8f, 15f);
            c.mover.SetBrake(1f);
            yield return c.WaitFor(() => fb.Running, 8f);
            c.mover.SetBrake(0f);
            c.Check(fb.Running && Flashback.RunCount == runs + 1, $"Флешбэк: торможение у платформы запускает его (запусков {Flashback.RunCount - runs})");
            c.Check(fb.Stage.activeSelf, "Флешбэк: постановка включена (свет, товарищ, третий)");
            yield return c.Wait(1.5f);
            c.Check(fb.LightsOn, "Флешбэк: свет станции горит");
            c.mover.SetTargetSpeed(4f);
            yield return c.Wait(2f);
            c.Check(c.mover.Speed < 0.2f, $"Флешбэк: дрезина удержана у станции ({c.mover.Speed:0.00} м/с)");
            var minHealth = float.MaxValue;
            var end = Time.realtimeSinceStartup + 25f;
            while (fb.Running && Time.realtimeSinceStartup < end)
            {
                if (health != null)
                {
                    minHealth = Mathf.Min(minHealth, health.Health);
                    health.DebugHit(30f);
                }

                yield return c.Wait(0.5f);
            }

            c.Check(!fb.Running, $"Флешбэк закончился сам ({fb.Elapsed:0.0} с из {fb.Duration:0})");
            c.Check(!fb.Stage.activeSelf && !fb.LightsOn && fb.LiveMutants == 0, "Флешбэк: по выходу свет, силуэты и мутанты флешбэка выключены");
            c.Check(fb.Spawned > 0 && fb.PeakMutants <= 6, $"Флешбэк: мутантов заспавнено {fb.Spawned}, одновременно до {fb.PeakMutants} (≤ 6)");
            c.Check(fb.Jolts > 0, $"Флешбэк: рывков капсулы {fb.Jolts}");
            c.Check(health == null || (health.Health > 0f && !health.Failing && health.FailCount == fails && minHealth > 0f && !health.FlashbackShield),
                $"Флешбэк: игрок не умирает (минимум здоровья {(health != null ? minHealth : 0f):0}, провалов {(health != null ? health.FailCount - fails : 0)})");
            yield return c.Wait(1f);
            c.Check(c.mover.Speed > 0.5f, $"Флешбэк: после выхода дрезина снова едет ({c.mover.Speed:0.0} м/с)");

            yield return c.Ride(fb.ZoneFrom - 6f, 4f);
            yield return c.WaitFor(() => c.mover.GlobalDistance > fb.ZoneFrom + 8f, 15f);
            c.mover.SetBrake(1f);
            yield return c.Wait(3f);
            c.mover.SetBrake(0f);
            c.Check(!fb.Running && Flashback.RunCount == runs + 1, "Флешбэк: повторный въезд и остановка не запускают его снова");

            Flashback.Rearm();
            c.Check(fb.Begin() && fb.Running, "Флешбэк: Begin() запускает вручную");
            yield return c.Wait(1.5f);
            fb.Skip();
            yield return null;
            c.Check(!fb.Running && !fb.Stage.activeSelf && fb.LiveMutants == 0, "Флешбэк: Skip() (клавиша оператора) сразу выключает всё");

            PeacefulMode.Enabled = true;
            Flashback.Rearm();
            fb.Begin();
            yield return c.Wait(5f);
            c.Check(fb.Running && fb.LiveMutants <= 2, $"Флешбэк в мирном режиме: нападающих нет (живых мутантов {fb.LiveMutants}, только сценарные)");
            fb.Skip();
            yield return null;

            fb.Duration = defaultDuration;
            Flashback.AutoTrigger = false;
            PeacefulMode.Enabled = peaceful;
            c.mover.SetTargetSpeed(0f);
            yield return c.Stop();
        }
    }
}
