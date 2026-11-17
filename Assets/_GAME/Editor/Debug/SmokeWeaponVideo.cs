using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Platform;
using Vesper.Turret;

namespace Vesper.EditorDebug
{
    internal static class SmokeWeaponVideo
    {
        public static IEnumerator Weapons(SmokeProbe.SmokeContext c)
        {
            var selector = WeaponSelector.Instance;
            c.Check(selector != null, "Переключатель оружия на дрезине (WeaponSelector)");
            if (selector == null)
                yield break;
            var pistol = selector.Pistol;
            var turret = DraisineTurret.Instance;
            var muzzle = pistol != null ? pistol.transform.Find("Muzzle") : null;
            var grab = pistol != null ? pistol.GetComponent<XRGrabInteractable>() : null;
            var source = pistol != null ? pistol.GetComponent<AudioSource>() : null;
            c.Check(pistol != null && muzzle != null && grab != null && source != null && source.clip != null,
                $"Пистолет: Muzzle {(muzzle != null ? "есть" : "нет")}, XRGrabInteractable {(grab != null ? "есть" : "нет")}, звук {(source != null && source.clip != null ? source.clip.name : "нет")}");
            c.Check(pistol != null && selector.Holster != null && pistol.transform.IsChildOf(selector.Holster),
                $"Пистолет в кобуре на дрезине ({(selector.Holster != null ? selector.Holster.parent.name : "нет кобуры")})");
            c.Check(selector.Current == WeaponMode.Turret && turret != null && turret.enabled, $"Старт в режиме турели ({selector.Current})");

            var before = selector.FireRequests;
            selector.RequestFire();
            c.Check(selector.FireRequests == before, "В режиме турели выстрел пистолета не вызывается");
            selector.Toggle();
            yield return null;
            c.Check(selector.Current == WeaponMode.Pistol && turret != null && !turret.enabled, $"Переключение → пистолет, турель выключена ({selector.Current})");
            selector.RequestFire();
            c.Check(selector.FireRequests == before + 1, $"В режиме пистолета вызывается Pistol.Fire() (вызовов {selector.FireRequests - before})");
            selector.Toggle();
            yield return null;
            c.Check(selector.Current == WeaponMode.Turret && turret != null && turret.enabled, $"Переключение → турель, турель включена ({selector.Current})");
            c.Check(pistol != null && pistol.transform.IsChildOf(selector.Holster), "После переключения пистолет в кобуре");
        }

        public static IEnumerator Video(SmokeProbe.SmokeContext c)
        {
            var prologue = VideoCutscene.For(VideoCutscene.PrologueId);
            var finale = VideoCutscene.For(VideoCutscene.FinaleId);
            c.Check(prologue != null && finale != null, $"Видео-катсцены в Core: пролог {(prologue != null ? "есть" : "нет")}, финал {(finale != null ? "есть" : "нет")}");
            if (prologue == null)
                yield break;
            c.Check(prologue.Plays == 0, "Пролог в batch-пробе при старте пропущен (VideoCutscene.SkipOnStart)");
            c.Check(prologue.Motion != null && prologue.Motion.marks.Count > 0 && finale != null && finale.Motion != null && finale.Motion.marks.Count > 0,
                $"Таймлайны меток капсулы: пролог {(prologue.Motion != null ? prologue.Motion.marks.Count : 0)}, финал {(finale != null && finale.Motion != null ? finale.Motion.marks.Count : 0)}");
            var finalePulses = 0;
            if (finale != null && finale.Motion != null)
                foreach (var m in finale.Motion.marks)
                    if (m.kind == CutsceneMotionKind.Pulse)
                        finalePulses++;
            var prologuePulses = 0;
            foreach (var m in prologue.Motion.marks)
                if (m.kind == CutsceneMotionKind.Pulse)
                    prologuePulses++;
            c.Check(finalePulses > 0 && prologuePulses == 0, $"Пульс только в финале (катсцена с могилой): финал {finalePulses}, пролог {prologuePulses}");

            var motion = Object.FindFirstObjectByType<PlatformMotion>();
            motion?.ResetPeakVideo();
            var heartbeats = c.heartbeats;
            var routine = prologue.Play();
            var host = Object.FindFirstObjectByType<Vesper.UI.GameFlow>();
            host.StartCoroutine(routine);
            yield return c.WaitFor(() => prologue.Playing, 5f);
            yield return c.Wait(0.5f);
            var screen = GameObject.Find("VideoScreen_" + prologue.Id);
            c.Check(prologue.Playing && screen != null && Time.timeScale == 0f,
                $"Пролог идёт на экране в VR ({prologue.Source}, {prologue.Duration:0.0} с), мир на паузе (timeScale {Time.timeScale})");
            yield return c.WaitFor(() => !prologue.Playing, prologue.Duration + 10f);
            c.Check(!prologue.Playing && Time.timeScale == 1f && GameObject.Find("VideoScreen_" + prologue.Id) == null,
                $"Пролог закончился за {prologue.Time:0.0} с, экран убран, мир идёт");
            c.Check(prologue.Motion != null && prologue.MarksFired == prologue.Motion.marks.Count,
                $"Метки капсулы пролога сработали: {prologue.MarksFired} из {(prologue.Motion != null ? prologue.Motion.marks.Count : 0)}");
            c.Check(motion != null && motion.PeakVideo > 1f && motion.PeakVideo <= 12.01f,
                $"Капсула двигалась по меткам видео: пик {(motion != null ? motion.PeakVideo : 0f):0.0}° (предел 12°)");
            c.Check(prologue.VoicesPlayed == (prologue.Voices != null ? prologue.Voices.lines.Count : 0),
                $"Реплики товарища в прологе: {prologue.VoicesPlayed} (заглушек {prologue.VoiceStubs})");
            c.Check(c.heartbeats == heartbeats, "В прологе пульса нет");
            yield return c.Wait(2.5f);
            c.Check(motion == null || motion.VideoOffset.magnitude < 0.05f, $"После пролога капсула выровнена ({(motion != null ? motion.VideoOffset.magnitude : 0f):0.00}°)");
        }
    }
}
