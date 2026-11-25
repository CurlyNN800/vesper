using System.Collections;
using UnityEditor;
using UnityEngine;
using Vesper.Audio;
using Vesper.Combat;
using Vesper.Enemies;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeAudio
    {
        private static readonly string[] Ids =
        {
            "amb_forest", "amb_metro", "amb_base", "amb_dark", "draisine_roll", "rail_joint", "lever", "draisine_hit",
            "growl", "mutant_attack", "mutant_die", "mutant_hit", "hit", "struggle", "paper", "paper_close",
            "step_gravel", "step_concrete", "overheat", "weapon_switch", "turret_ready", "flashlight", "radio_dock",
            "mount", "dismount", "tree_creak", "howl", "owl", "distant_metal", "distant_growl", "dark_start", "fail", "siren",
            DraisineSounds.SquealId, DraisineSounds.CreakId, DraisineSounds.WindId
        };

        static SmokeAudio()
        {
            SmokeProbe.Register(Sounds);
            SmokeProbe.RegisterBeforeFinale(Reverb);
            SmokeProbe.RegisterBeforeFinale(Ride);
        }

        private static IEnumerator Sounds(SmokeProbe.SmokeContext c)
        {
            foreach (var id in Ids)
            {
                var clip = AudioManager.Has(id) ? AudioManager.ClipFor(id) : null;
                c.Check(clip != null && clip.length > 0.05f && clip.frequency >= 44100, $"Звук {id}: {(clip != null ? $"{clip.length:0.00} с, {clip.frequency} Гц, каналов {clip.channels}" : "нет файла")}");
            }

            var scape = Object.FindFirstObjectByType<Soundscape>();
            c.Check(scape != null && scape.Joints > 0, $"Soundscape: стыков {(scape != null ? scape.Joints : -1)}, шагов {(scape != null ? scape.Steps : -1)}, фон {(scape != null ? scape.CurrentBed : "нет")}");
            yield return null;
        }

        private static IEnumerator Place(SmokeProbe.SmokeContext c, float distance, float speed)
        {
            yield return c.Ride(distance, speed);
            MutantSpawner.Instance.DespawnAll();
            yield return c.Wait(2.5f);
        }

        private static IEnumerator Reverb(SmokeProbe.SmokeContext c)
        {
            var reverb = Object.FindFirstObjectByType<TunnelReverb>();
            c.Check(reverb != null && reverb.Zone != null, "Эхо: TunnelReverb с AudioReverbZone создан сам");
            if (reverb == null || reverb.Zone == null)
                yield break;
            var health = PlayerHealth.Instance;
            health.Invulnerable = true;
            var layout = c.layout;
            var metro = layout.forest.length;
            var baseStart = metro + layout.metro.length;

            yield return Place(c, 200f, 0f);
            c.Check(!reverb.Active && reverb.Amount < 0.01f, $"Эхо в лесу выключено (сила {reverb.Amount:0.00})");

            yield return c.Ride(metro + 80f, 0f);
            var steps = 0;
            var last = reverb.Amount;
            var jump = 0f;
            var end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end)
            {
                var delta = Mathf.Abs(reverb.Amount - last);
                if (delta > 0.0001f)
                    steps++;
                jump = Mathf.Max(jump, delta - Time.unscaledDeltaTime / reverb.BlendSeconds);
                last = reverb.Amount;
                yield return null;
            }

            var tunnelDecay = reverb.DecayTime;
            c.Check(reverb.Active && reverb.Current.tunnel > 0.95f && reverb.RoomLevel > -1500f, $"Эхо в тоннеле: сила {reverb.Amount:0.00}, уровень {reverb.RoomLevel:0} мБ, затухание {tunnelDecay:0.0} с");
            c.Check(steps >= 3 && jump < 0.1f, $"Эхо нарастает плавно: кадров перехода {steps}, лишний скачок {Mathf.Max(0f, jump):0.000}");
            var camera = Camera.main;
            c.Check(camera != null && Vector3.Distance(reverb.Zone.transform.position, camera.transform.position) < reverb.Zone.minDistance, "Зона эха следует за слушателем");

            var room = reverb.RoomLevel;
            var lowest = reverb.Amount;
            c.mover.Teleport(metro + 100f);
            end = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < end)
            {
                lowest = Mathf.Min(lowest, reverb.Amount);
                yield return null;
            }

            c.Check(lowest > 0.95f && Mathf.Abs(reverb.RoomLevel - room) < 20f, $"Перенос внутри тоннеля эхо не рвёт: минимум {lowest:0.00}, уровень {reverb.RoomLevel:0} мБ");

            yield return Place(c, metro + (layout.metroStationStart + layout.MetroStationEnd) * 0.5f, 0f);
            c.Check(reverb.Current.station > 0.95f && reverb.DecayTime > tunnelDecay + 0.5f, $"Эхо зала станции: зал {reverb.Current.station:0.00}, затухание {reverb.DecayTime:0.0} с");

            var slope = reverb.Evaluate(layout, baseStart + layout.basePortalDistance + 60f);
            var yard = reverb.Evaluate(layout, layout.TotalLength - 5f);
            var loop = reverb.Evaluate(layout, metro + layout.metroLoopStart);
            var loopEnd = reverb.Evaluate(layout, metro + layout.MetroLoopEnd);
            c.Check(yard.yard > 0.95f && yard.tunnel < 0.01f && slope.yard > 0.1f && slope.yard < yard.yard, $"Эхо базы: подъём {slope.yard:0.00}, двор {yard.yard:0.00}, тоннель {yard.tunnel:0.00}");
            c.Check(Mathf.Abs(loop.tunnel - loopEnd.tunnel) < 0.001f && loop.tunnel > 0.95f, $"Петля: эхо на концах одинаковое ({loop.tunnel:0.00} / {loopEnd.tunnel:0.00})");

            yield return Place(c, 200f, 0f);
            c.Check(!reverb.Active, $"Эхо ушло после метро (сила {reverb.Amount:0.00})");

            var dry = 0;
            foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source.spatialBlend > 0f && source.bypassReverbZones)
                    dry++;
            }

            var ui = AudioManager.Instance != null ? AudioManager.Instance.GetComponent<AudioSource>() : null;
            c.Check(dry == 0 && ui != null && ui.reverbZoneMix <= 0f, $"Объёмных источников мимо эха: {dry}; интерфейс сухой");
            health.Invulnerable = false;
        }

        private static IEnumerator Ride(SmokeProbe.SmokeContext c)
        {
            var sounds = Object.FindFirstObjectByType<DraisineSounds>();
            c.Check(sounds != null, "Звуки дрезины: DraisineSounds создан сам");
            if (sounds == null)
                yield break;
            var health = PlayerHealth.Instance;
            health.Invulnerable = true;

            yield return Place(c, 180f, 0f);
            c.Check(Mathf.Abs(sounds.Curvature) > 0.001f && sounds.Squeal < 0.01f && sounds.SquealVolume < 0.01f, $"Стоим в повороте (кривизна {sounds.Curvature:0.0000}): визга нет ({sounds.Squeal:0.00})");
            var creaks = sounds.Creaks;
            yield return c.Wait(2f);
            c.Check(sounds.Creaks == creaks, $"Стоим: дрезина не скрипит ({sounds.Creaks - creaks})");

            yield return Place(c, 135f, 9f);
            var peak = 0f;
            var volume = 0f;
            var end = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end)
            {
                peak = Mathf.Max(peak, sounds.Squeal);
                volume = Mathf.Max(volume, sounds.SquealVolume);
                yield return null;
            }

            c.Check(peak > 0.3f && volume > 0.02f, $"Поворот на {c.mover.Speed:0.0} м/с: визг {peak:0.00}, громкость {volume:0.00}");
            c.Check(sounds.Wind > 0.2f, $"Ветер на ходу: {sounds.Wind:0.00}");

            yield return Place(c, 262f, 2f);
            creaks = sounds.Creaks;
            yield return c.Wait(10f);
            var slow = sounds.Creaks - creaks;
            var slowRate = sounds.CreakRate;
            c.Check(sounds.Squeal < 0.02f, $"Прямая на {c.mover.Speed:0.0} м/с: визга нет ({sounds.Squeal:0.00})");

            yield return Place(c, 270f, 8f);
            yield return c.Wait(3f);
            MutantSpawner.Instance.DespawnAll();
            creaks = sounds.Creaks;
            yield return c.Wait(10f);
            var fast = sounds.Creaks - creaks;
            c.Check(fast > slow && sounds.CreakRate > slowRate * 1.5f, $"Скрип чаще на скорости: {slow} за 10 с ({slowRate:0.00}/с) → {fast} ({sounds.CreakRate:0.00}/с)");
            c.Check(sounds.Squeal < 0.02f, $"Прямая на {c.mover.Speed:0.0} м/с: визга нет ({sounds.Squeal:0.00})");

            peak = 0f;
            c.mover.SetTargetSpeed(0f);
            c.mover.SetBrake(1f);
            end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end)
            {
                peak = Mathf.Max(peak, sounds.Squeal);
                yield return null;
            }

            c.mover.SetBrake(0f);
            c.Check(peak > 0.2f && sounds.Squeal < 0.01f, $"Торможение визжит ({peak:0.00}) и стихает на остановке ({sounds.Squeal:0.00})");

            creaks = sounds.Creaks;
            c.mover.Push(0.2f);
            yield return c.Wait(0.1f);
            c.Check(sounds.Creaks == creaks + 1, $"Рычаг скрипит: {sounds.Creaks - creaks}");
            yield return c.Stop();
            health.Invulnerable = false;
        }
    }
}
