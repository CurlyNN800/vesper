using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Vesper.Combat;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.Platform;
using Vesper.Turret;
using Vesper.UI;
using Vesper.Visuals;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeImmersion
    {
        private sealed class FakeGloves : IGloveBackend
        {
            public int left;
            public int right;
            public int stops;
            public int worst;

            public bool Available => true;
            public bool Connected => true;
            public string Status => "проба";

            public void Tick(bool wanted)
            {
            }

            public void Play(bool leftHand, int[] motors, int milliseconds)
            {
                if (leftHand)
                    left++;
                else
                    right++;
                foreach (var m in motors)
                    worst = Mathf.Max(worst, m);
                if (motors.Length != HapticsOutput.Motors || milliseconds <= 0)
                    worst = 1000;
            }

            public void StopAll() => stops++;

            public void Shutdown()
            {
            }

            public int Total => left + right;
        }

        private static int errors;
        private static int beatsBefore;

        static SmokeImmersion()
        {
            SmokeProbe.RegisterBeforeFinale(Motion);
            SmokeProbe.RegisterBeforeFinale(Mutants);
            SmokeProbe.RegisterBeforeFinale(Gloves);
            SmokeProbe.RegisterBeforeFinale(Hands);
            SmokeProbe.RegisterBeforeFinale(Visuals);
            SmokeProbe.RegisterBeforeFinale(Looks);
            SmokeProbe.RegisterBeforeFinale(DustJump);
            SmokeProbe.Register(Menu);
            SmokeProbe.Register(FinalePulse);
        }

        private static IEnumerator Place(SmokeProbe.SmokeContext c, float distance, float speed)
        {
            yield return c.Ride(distance, speed);
            yield return c.Wait(1.2f);
        }

        private static IEnumerator Motion(SmokeProbe.SmokeContext c)
        {
            var motion = Object.FindFirstObjectByType<PlatformMotion>();
            c.Check(motion != null, "Motion cueing: PlatformMotion в Core");
            if (motion == null)
                yield break;
            var health = PlayerHealth.Instance;
            health.Invulnerable = true;
            MutantSpawner.Instance.DespawnAll();
            var cue = motion.Cueing;
            var bridge = c.director.List.Find(TrackEventKind.Bridge).distance;

            yield return Place(c, bridge - 120f, 0f);
            yield return c.Wait(1.5f);
            cue.ResetPeaks();
            yield return c.Wait(1.5f);
            c.Check(cue.PeakSum < 0.02f, $"Стоим: слагаемые молчат (пик {cue.PeakSum:0.000}°)");
            var rest = motion.Output;
            yield return c.Wait(1f);
            c.Check((motion.Output - rest).magnitude < 0.05f, $"Стоим: капсула неподвижна (дрейф {(motion.Output - rest).magnitude:0.000}°)");

            cue.ResetPeaks();
            var worst = new Vector4(0f, 0f, 0f, 0f);
            var up = 0f;
            var down = 0f;
            c.mover.SetTargetSpeed(12f);
            var end = Time.realtimeSinceStartup + 11f;
            while (Time.realtimeSinceStartup < end)
            {
                up = Mathf.Max(up, cue.ValueOf(MotionCueing.Term.Surge).x);
                worst = Widen(worst, motion.Output);
                yield return null;
            }

            c.Check(up > 0.5f, $"Разгон наклоняет назад: до {up:0.00}°");
            var steady = Mathf.Abs(cue.ValueOf(MotionCueing.Term.Surge).x);
            c.Check(steady < 0.15f, $"На постоянной скорости {c.mover.Speed:0.0} м/с тангаж от ускорения ушёл ({steady:0.00}°)");
            c.Check(cue.CountOf(MotionCueing.Term.Track) >= 4 && cue.PeakOf(MotionCueing.Term.Track) > 0.2f,
                $"Стыки и неровности: толчков {cue.CountOf(MotionCueing.Term.Track)}, пик {cue.PeakOf(MotionCueing.Term.Track):0.00}°");
            c.mover.SetTargetSpeed(0f);
            c.mover.SetBrake(1f);
            end = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < end)
            {
                down = Mathf.Min(down, cue.ValueOf(MotionCueing.Term.Surge).x);
                worst = Widen(worst, motion.Output);
                yield return null;
            }

            c.mover.SetBrake(0f);
            c.Check(down < -0.5f, $"Торможение наклоняет вперёд: до {down:0.00}°");

            var turn = 0f;
            var sign = 0f;
            for (var d = 40f; d < c.layout.TotalLength - 120f; d += 5f)
            {
                var k = Mathf.DeltaAngle(c.layout.EvaluateGlobal(d).yaw, c.layout.EvaluateGlobal(d + 15f).yaw);
                if (Mathf.Abs(k) <= Mathf.Abs(sign))
                    continue;
                sign = k;
                turn = d;
            }

            yield return Place(c, Mathf.Max(1f, turn - 45f), 9f);
            cue.ResetPeaks();
            var roll = 0f;
            end = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < end && c.mover.GlobalDistance < turn + 16f)
            {
                var v = cue.ValueOf(MotionCueing.Term.Curve).y;
                if (c.mover.GlobalDistance > turn && Mathf.Abs(v) > Mathf.Abs(roll))
                    roll = v;
                worst = Widen(worst, motion.Output);
                yield return null;
            }

            c.Check(Mathf.Abs(roll) > 0.3f && Mathf.Sign(roll) == Mathf.Sign(sign), $"Поворот на {turn:0} м ({sign:0.0}° за 15 м): крен в сторону поворота {roll:0.00}°");

            yield return Place(c, 930f, 6f);
            cue.ResetPeaks();
            var rough = cue.CountOf(MotionCueing.Term.Track);
            yield return c.WaitFor(() => c.mover.GlobalDistance > 958.4f, 12f);
            rough = cue.CountOf(MotionCueing.Term.Track);
            yield return c.WaitFor(() => c.mover.GlobalDistance > 961f, 4f);
            var passed = cue.CountOf(MotionCueing.Term.Track) - rough;
            c.Check(passed >= 2, $"Стрелка на 960 м: толчков двух осей {passed}");

            yield return Place(c, bridge - 120f, 0f);
            yield return c.Wait(1.5f);
            cue.ResetPeaks();
            var hit = new PlayerHitInfo { damage = 10f, strength = 0.8f, direction = c.mover.transform.right, localDirection = Vector3.right, side = -1f };
            health.Hit(hit);
            yield return c.Wait(0.25f);
            c.Check(cue.CountOf(MotionCueing.Term.PlayerHit) == 1 && cue.PeakOf(MotionCueing.Term.PlayerHit) > 0.4f, $"Попадание по игроку: рывок {cue.PeakOf(MotionCueing.Term.PlayerHit):0.00}°");
            yield return c.Wait(1.2f);
            c.Check(cue.Sum.magnitude < 0.05f, $"После рывка сумма вернулась к нулю ({cue.Sum.magnitude:0.000}°)");

            cue.ResetPeaks();
            var turret = DraisineTurret.Instance;
            var key = new GameObject("SmokeHand").transform;
            key.SetParent(turret.transform, false);
            turret.AddHand(key);
            turret.SetTrigger(key, true);
            end = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < end)
            {
                worst = Widen(worst, motion.Output);
                yield return null;
            }

            turret.SetTrigger(key, false);
            turret.RemoveHand(key);
            Object.Destroy(key.gameObject);
            c.Check(cue.CountOf(MotionCueing.Term.Turret) > 0 && cue.PeakOf(MotionCueing.Term.Turret) > 0.05f,
                $"Турель: толчков {cue.CountOf(MotionCueing.Term.Turret)}, пик {cue.PeakOf(MotionCueing.Term.Turret):0.00}°");

            cue.ResetPeaks();
            for (var i = 0; i < 30; i++)
            {
                cue.Kick(MotionCueing.Term.PlayerHit, new Vector2(1f, 1f), 6f);
                cue.Kick(MotionCueing.Term.MutantHit, new Vector2(1f, 0.5f), 6f);
            }

            end = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < end)
            {
                worst = Widen(worst, motion.Output);
                yield return null;
            }

            c.Check(cue.PeakSum <= cue.totalLimit + 0.01f && cue.PeakSum > cue.totalLimit * 0.9f, $"60 рывков сразу: сумма не больше предела ({cue.PeakSum:0.00}° из {cue.totalLimit:0.0}°)");
            c.Check(worst.x >= -FuturiftOutput.OfficialPitchMax - 0.01f && worst.y <= -FuturiftOutput.OfficialPitchMin + 0.01f && Mathf.Max(-worst.z, worst.w) <= FuturiftOutput.OfficialRollLimit + 0.01f,
                $"Итог в пределах платформы: тангаж {worst.x:0.0}…{worst.y:0.0}°, крен {worst.z:0.0}…{worst.w:0.0}°");
            var intensity = PlatformSettings.Intensity;
            PlatformSettings.Intensity = 0f;
            yield return c.Wait(0.2f);
            cue.ResetPeaks();
            health.Hit(hit);
            yield return c.Wait(0.3f);
            c.Check(cue.PeakSum < 0.01f, $"Интенсивность 0 в меню: слагаемые выключены ({cue.PeakSum:0.000}°)");
            PlatformSettings.Intensity = intensity;
            health.Invulnerable = false;
        }

        private static Vector4 Widen(Vector4 range, Vector2 tilt) =>
            new Vector4(Mathf.Min(range.x, tilt.x), Mathf.Max(range.y, tilt.x), Mathf.Min(range.z, tilt.y), Mathf.Max(range.w, tilt.y));

        private static IEnumerator Mutants(SmokeProbe.SmokeContext c)
        {
            var spawner = MutantSpawner.Instance;
            var health = PlayerHealth.Instance;
            var motion = Object.FindFirstObjectByType<PlatformMotion>();
            health.Invulnerable = true;
            var bridge = c.director.List.Find(TrackEventKind.Bridge).distance;
            yield return Place(c, bridge - 150f, 0f);
            spawner.DespawnAll();
            c.mover.SetTargetSpeed(5f);
            yield return c.Wait(3f);

            var draisine = c.mover.transform;
            var chaser = spawner.Spawn(draisine.position - draisine.forward * 16f + draisine.right * 4f, draisine.rotation, 1f, Mutant.Behaviour.Chaser);
            c.Check(chaser != null && chaser.Rig != null && chaser.Sounds != null && chaser.Sounds.Spatial, "Преследователь: риг и пространственный звук на месте");
            if (chaser == null)
                yield break;
            var gap = (chaser.transform.position - draisine.position).magnitude;
            var swing = 0f;
            var nearest = gap;
            var end = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < end && chaser.Current != Mutant.State.Attack)
            {
                swing = Mathf.Max(swing, chaser.Rig.Motion);
                nearest = Mathf.Min(nearest, (chaser.transform.position - draisine.position).magnitude);
                yield return null;
            }

            c.Check(chaser.Current == Mutant.State.Attack, $"Преследователь догнал дрезину на {c.mover.Speed:0.0} м/с: {gap:0.0} → {nearest:0.0} м ({chaser.Current})");
            c.Check(swing > 15f && chaser.Rig.Steps > 4, $"Анимация бега: мах ноги до {swing:0}°, шагов {chaser.Rig.Steps}");
            c.Check(chaser.Sounds.StepSounds > 2 && chaser.Sounds.Growls > 0, $"Звук: шагов {chaser.Sounds.StepSounds}, рычаний {chaser.Sounds.Growls}");
            c.Shot("mutant_run", chaser.transform.position + chaser.transform.right * 2.6f + Vector3.up * 1.2f, -chaser.transform.right + Vector3.down * 0.1f);

            var bursts = MutantFx.HitBursts;
            chaser.TakeDamage(5f, chaser.transform.position + Vector3.up, chaser.transform.forward * -1f);
            yield return null;
            yield return null;
            c.Check(chaser.IsAlive && chaser.Stagger > 0f && chaser.Rig.Flinch > 0.2f && MutantFx.HitBursts == bursts + 1,
                $"Реакция на попадание: вздрагивание {chaser.Rig.Flinch:0.00}, замедление {chaser.Stagger:0.00} с, брызги ×{MutantFx.HitBursts - bursts}");
            var deaths = MutantFx.DeathBursts;
            chaser.TakeDamage(1000f, chaser.transform.position + Vector3.up, -chaser.transform.forward);
            yield return c.Wait(0.5f);
            c.Check(!chaser.IsAlive && MutantFx.DeathBursts == deaths + 1, $"Смерть: падение и эффект ×{MutantFx.DeathBursts - deaths}");
            spawner.DespawnAll();

            motion.Cueing.ResetPeaks();
            var leaper = spawner.Spawn(draisine.position - draisine.forward * 8f + draisine.right * 3f, draisine.rotation, 1f, Mutant.Behaviour.Leaper);
            var clung = false;
            var hitsAtCling = 0;
            var off = 0f;
            end = Time.realtimeSinceStartup + 25f;
            while (leaper != null && Time.realtimeSinceStartup < end)
            {
                if (leaper.Current == Mutant.State.Cling)
                {
                    if (!clung)
                        c.Shot("mutant_cling", draisine.position + draisine.right * 4f - draisine.forward * 3f + Vector3.up * 2f, -draisine.right + draisine.forward * 0.7f + Vector3.down * 0.25f);
                    clung = true;
                    hitsAtCling = Mathf.Max(hitsAtCling, leaper.Hits);
                    off = Mathf.Max(off, draisine.InverseTransformPoint(leaper.transform.position).magnitude);
                }
                else if (clung)
                    break;

                yield return null;
            }

            c.Check(leaper != null && leaper.Leaps > 0 && clung, $"Прыгун запрыгнул на дрезину (прыжков {(leaper != null ? leaper.Leaps : 0)})");
            c.Check(hitsAtCling >= 1 && off < 2f, $"Прыгун висит на борту и бьёт: ударов {hitsAtCling}, от центра дрезины не дальше {off:0.00} м");
            c.Check(leaper != null && leaper.IsAlive && leaper.Current != Mutant.State.Cling, "Прыгун спрыгнул и снова гонится");
            c.Check(motion.Cueing.CountOf(MotionCueing.Term.MutantHit) > 0 && motion.Cueing.PeakOf(MotionCueing.Term.MutantHit) > 0.4f,
                $"Удар мутанта по дрезине → рывок капсулы: ×{motion.Cueing.CountOf(MotionCueing.Term.MutantHit)}, пик {motion.Cueing.PeakOf(MotionCueing.Term.MutantHit):0.00}°");

            spawner.DespawnAll();
            leaper = spawner.Spawn(draisine.position - draisine.forward * 6f - draisine.right * 3f, draisine.rotation, 1f, Mutant.Behaviour.Leaper);
            yield return c.WaitFor(() => leaper == null || leaper.Current == Mutant.State.Cling, 20f);
            var was = leaper != null && leaper.Current == Mutant.State.Cling;
            PeacefulMode.Enabled = true;
            yield return c.Wait(0.3f);
            c.Check(was && !leaper.gameObject.activeSelf, "Мирный режим убирает прыгуна прямо с борта");
            c.Check(spawner.Spawn(draisine.position - draisine.forward * 6f, draisine.rotation, 1f, Mutant.Behaviour.Chaser) == null, "В мирном режиме новые не появляются");
            PeacefulMode.Enabled = false;
            var hotkeys = Object.FindFirstObjectByType<Vesper.Debugging.DebugHotkeys>();
            var f8 = hotkeys.SpawnMutantAhead();
            c.Check(f8 != null && f8.Kind == Mutant.Behaviour.Ambush, "F8 по-прежнему ставит мутанта в засаду впереди");
            hotkeys.KillNearestMutant();
            yield return c.Wait(0.2f);
            c.Check(f8 != null && !f8.IsAlive, "F3 убивает его");
            spawner.DespawnAll();
            c.mover.SetTargetSpeed(0f);
            health.Invulnerable = false;
        }

        private static void CountErrors(string text, string stack, LogType type)
        {
            if (type != LogType.Log && (text.Contains("aptic") || stack.Contains("Haptics") || stack.Contains("Glove")))
                errors++;
        }

        private static IEnumerator Gloves(SmokeProbe.SmokeContext c)
        {
            var output = HapticsOutput.Instance;
            c.Check(output != null, "HapticsOutput в Core");
            if (output == null)
                yield break;
            var wasEnabled = GloveSettings.Enabled;
            var wasStrength = GloveSettings.Strength;
            var real = HapticsOutput.Backend;
            Application.logMessageReceived += CountErrors;
            errors = 0;
            GloveSettings.Enabled = true;
            GloveSettings.Strength = 1f;
            c.Check(real != null && !real.Connected, $"Без Player и перчаток игра идёт, состояние: {(real != null ? real.Status : "нет")}");
            var sdk = BhapticsBackend.FindType(BhapticsBackend.TypeName) != null;
            var installed = System.IO.Directory.Exists("Assets/Plugins/Bhaptics");
            c.Check(sdk == installed && real.Available == installed, installed ? $"Официальный SDK bHaptics подключён ({BhapticsBackend.TypeName})" : $"Папки SDK нет, игра идёт без неё: {real.Status}");
            var missing = new BhapticsBackend("", "", "missing.Type");
            missing.Tick(true);
            missing.Play(true, new int[HapticsOutput.Motors], 50);
            missing.StopAll();
            missing.Shutdown();
            c.Check(!missing.Available && !missing.Connected, $"Без SDK слой молчит: {missing.Status}");
            foreach (HapticsOutput.Kind kind in System.Enum.GetValues(typeof(HapticsOutput.Kind)))
                output.Play(kind, GloveHand.Both, 1f);
            yield return c.Wait(0.6f);
            c.Check(errors == 0, $"Все паттерны без перчаток: ошибок в логе {errors}");

            var fake = new FakeGloves();
            HapticsOutput.Backend = fake;
            yield return null;
            var health = PlayerHealth.Instance;
            health.Invulnerable = true;
            var controllers = ControllerHaptics.Instance;
            var vibro = controllers != null ? controllers.CountOf(ControllerHaptics.Kind.PlayerHit) : 0;

            yield return Expect(c, output, fake, HapticsOutput.Kind.PlayerHit, true, true, "попадание по игроку",
                () => health.Hit(new PlayerHitInfo { damage = 5f, strength = 1f, direction = Vector3.right, localDirection = Vector3.right, side = -1f }));
            c.Check(controllers == null || controllers.CountOf(ControllerHaptics.Kind.PlayerHit) > vibro, "Вибрация контроллеров работает вместе с перчатками");

            var turret = DraisineTurret.Instance;
            var hand = new GameObject("SmokeHand").transform;
            hand.SetParent(turret.transform, false);
            yield return Expect(c, output, fake, HapticsOutput.Kind.TurretShot, true, true, "выстрел турели", () =>
            {
                turret.AddHand(hand);
                turret.SetTrigger(hand, true);
            });
            turret.SetTrigger(hand, false);
            turret.RemoveHand(hand);
            Object.Destroy(hand.gameObject);

            var selector = WeaponSelector.Instance;
            selector.Select(WeaponMode.Pistol);
            yield return null;
            yield return Expect(c, output, fake, HapticsOutput.Kind.PistolShot, false, true, "выстрел пистолета (правая рука)", () => selector.RequestFire());
            selector.Select(WeaponMode.Turret);

            var spawner = MutantSpawner.Instance;
            var bridge = c.director.List.Find(TrackEventKind.Bridge).distance;
            yield return Place(c, bridge - 150f, 0f);
            spawner.DespawnAll();
            c.mover.SetTargetSpeed(4f);
            yield return c.Wait(1.5f);
            var d = c.mover.transform;
            yield return Expect(c, output, fake, HapticsOutput.Kind.MutantHit, true, true, "удар мутанта по дрезине",
                () => spawner.Spawn(d.position - d.forward * 5f + d.right * 3f, d.rotation, 1f, Mutant.Behaviour.Leaper), 20f);
            spawner.DespawnAll();
            c.mover.SetTargetSpeed(0f);

            var leverEvents = 0;
            void OnLever(GloveHand h) => leverEvents++;
            HapticsOutput.LeverStroked += OnLever;
            yield return Expect(c, output, fake, HapticsOutput.Kind.LeverStroke, true, false, "ход рычага, левая рука", () => HapticsOutput.LeverStroke(GloveHand.Left));
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var interactors = new List<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(true));
            var rightHand = interactors.Find(i => HapticsOutput.HandOf(i.transform) == GloveHand.Right);
            var leftHand = interactors.Find(i => HapticsOutput.HandOf(i.transform) == GloveHand.Left);
            c.Check(rightHand != null && leftHand != null, "Руки рига различаются: левая и правая");
            yield return Expect(c, output, fake, HapticsOutput.Kind.LeverStroke, false, true, "ход рычага через Transform правой руки", () => HapticsOutput.LeverStroke(rightHand.transform));
            HapticsOutput.LeverStroked -= OnLever;
            c.Check(leverEvents == 2, $"Событие LeverStroked: ×{leverEvents}");

            yield return Expect(c, output, fake, HapticsOutput.Kind.Grab, true, false, "захват предмета левой рукой", () =>
                leftHand.selectEntered.Invoke(new UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs { interactorObject = leftHand as UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor }));
            leftHand.selectExited.Invoke(new UnityEngine.XR.Interaction.Toolkit.SelectExitEventArgs { interactorObject = leftHand as UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor });

            var beats = output.CountOf(HapticsOutput.Kind.Heartbeat);
            typeof(HapticsOutput).GetMethod("OnHeartbeat", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(output, new object[] { "Smoke" });
            yield return null;
            c.Check(output.CountOf(HapticsOutput.Kind.Heartbeat) == beats, "Пульс вне финальной катсцены в перчатки не идёт");

            var dark = DarkHourDirector.Instance;
            var before = output.CountOf(HapticsOutput.Kind.DarkHour);
            var e = c.director.List.Find(TrackEventKind.DarkHour);
            Object.FindFirstObjectByType<Vesper.Debugging.DebugHotkeys>().JumpToDarkHour();
            yield return c.WaitFor(() => dark.Running, 25f);
            yield return c.Wait(3.5f);
            c.Check(output.CountOf(HapticsOutput.Kind.DarkHour, true) > 0 && output.CountOf(HapticsOutput.Kind.DarkHour, false) > 0 && output.CountOf(HapticsOutput.Kind.DarkHour) - before >= 4,
                $"Тряска глухого часа на обеих руках: ×{output.CountOf(HapticsOutput.Kind.DarkHour) - before}");
            dark.Abort();
            yield return c.Wait(1f);

            var sent = fake.Total;
            GloveSettings.Enabled = false;
            foreach (HapticsOutput.Kind kind in System.Enum.GetValues(typeof(HapticsOutput.Kind)))
                output.Play(kind, GloveHand.Both, 1f);
            yield return c.Wait(0.5f);
            c.Check(fake.Total == sent && fake.stops > 0, "Перчатки выключены в настройках: команд нет, остановка отправлена");
            GloveSettings.Enabled = true;
            fake.worst = 0;
            GloveSettings.Strength = 0.5f;
            output.Play(HapticsOutput.Kind.PlayerHit, GloveHand.Both, 1f);
            yield return c.Wait(0.5f);
            c.Check(fake.worst > 0 && fake.worst <= 50, $"Сила 50%: мотор не выше {fake.worst} из 100");
            c.Check(errors == 0, $"Перчатки: ошибок и предупреждений в логе {errors}");

            beatsBefore = output.CountOf(HapticsOutput.Kind.Heartbeat, true);
            HapticsOutput.Backend = real;
            GloveSettings.Enabled = wasEnabled;
            GloveSettings.Strength = wasStrength;
            Application.logMessageReceived -= CountErrors;
            health.Invulnerable = false;
        }

        private static IEnumerator Expect(SmokeProbe.SmokeContext c, HapticsOutput output, FakeGloves fake, HapticsOutput.Kind kind, bool left, bool right, string what, System.Action act, float timeout = 2f)
        {
            yield return c.Wait(0.4f);
            var l = output.CountOf(kind, true);
            var r = output.CountOf(kind, false);
            var fl = fake.left;
            var fr = fake.right;
            act();
            yield return c.WaitFor(() => output.CountOf(kind) > l + r, timeout);
            yield return c.Wait(0.4f);
            var gotLeft = output.CountOf(kind, true) > l;
            var gotRight = output.CountOf(kind, false) > r;
            c.Check(gotLeft == left && gotRight == right && (fake.left > fl || !left) && (fake.right > fr || !right),
                $"Перчатки, {what}: левая {output.CountOf(kind, true) - l}, правая {output.CountOf(kind, false) - r}, команд {fake.left - fl}/{fake.right - fr}");
        }

        private static int Rank(XRBaseInteractor interactor) =>
            (interactor is NearFarInteractor || interactor is XRDirectInteractor ? 2 : 0) + (interactor.isActiveAndEnabled ? 1 : 0);

        private static XRBaseInteractor FindHand(GloveHand hand, IXRSelectInteractable target, XRInteractionManager manager)
        {
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            XRBaseInteractor best = null;
            foreach (var i in origin.GetComponentsInChildren<XRBaseInteractor>(true))
            {
                if (HapticsOutput.HandOf(i.transform) != hand || !(i is IXRSelectInteractor) || i is XRPokeInteractor || i is XRRayInteractor)
                    continue;
                if (best == null || Rank(i) > Rank(best))
                    best = i;
            }

            return best;
        }

        private static void Wake(XRBaseInteractor interactor, List<GameObject> woken)
        {
            for (var t = interactor.transform; t != null; t = t.parent)
            {
                if (t.gameObject.activeSelf)
                    continue;
                t.gameObject.SetActive(true);
                woken.Add(t.gameObject);
            }

            interactor.enabled = true;
        }

        private static IEnumerator Hands(SmokeProbe.SmokeContext c)
        {
            var output = HapticsOutput.Instance;
            var turret = DraisineTurret.Instance;
            var selector = WeaponSelector.Instance;
            var manager = Object.FindFirstObjectByType<XRInteractionManager>();
            if (output == null || turret == null || selector == null || manager == null)
            {
                c.Check(false, "Руки: не найдены перчатки, турель, переключатель или XRInteractionManager");
                yield break;
            }

            var wasEnabled = GloveSettings.Enabled;
            var wasStrength = GloveSettings.Strength;
            var real = HapticsOutput.Backend;
            GloveSettings.Enabled = true;
            GloveSettings.Strength = 1f;
            var fake = new FakeGloves();
            HapticsOutput.Backend = fake;
            var health = PlayerHealth.Instance;
            health.Invulnerable = true;
            MutantSpawner.Instance.DespawnAll();
            var woken = new List<GameObject>();
            var left = FindHand(GloveHand.Left, null, manager);
            var right = FindHand(GloveHand.Right, null, manager);
            c.Check(left != null && right != null, $"Руки: интеракторы {(left != null ? left.GetType().Name : "нет")} и {(right != null ? right.GetType().Name : "нет")}");
            if (left == null || right == null)
                yield break;
            Wake(left, woken);
            Wake(right, woken);
            yield return c.Wait(1.5f);

            selector.Select(WeaponMode.Turret);
            yield return null;
            foreach (var hand in new[] { GloveHand.Left, GloveHand.Right })
            {
                var isLeft = hand == GloveHand.Left;
                var interactor = isLeft ? left : right;
                var handle = (isLeft ? turret.HandleLeft : turret.HandleRight).GetComponentInParent<XRSimpleInteractable>();
                var grabs = output.CountOf(HapticsOutput.Kind.Grab, isLeft);
                var otherGrabs = output.CountOf(HapticsOutput.Kind.Grab, !isLeft);
                interactor.StartManualInteraction((IXRSelectInteractable)handle);
                yield return c.Wait(0.3f);
                c.Check(handle.isSelected && turret.HandCount == 1, $"Турель одной рукой ({hand}): ручка взята по-настоящему, рук на турели {turret.HandCount}");
                c.Check(output.CountOf(HapticsOutput.Kind.Grab, isLeft) == grabs + 1 && output.CountOf(HapticsOutput.Kind.Grab, !isLeft) == otherGrabs, $"Захват ручки отдаёт только в руку {hand}");
                var attach = ((IXRInteractor)interactor).GetAttachTransform(handle);
                yield return c.WaitFor(() => !turret.Overheated, 8f);
                yield return Expect(c, output, fake, HapticsOutput.Kind.TurretShot, isLeft, !isLeft, $"турель одной рукой ({hand})", () => turret.SetTrigger(attach, true));
                turret.SetTrigger(attach, false);
                interactor.EndManualInteraction();
                yield return c.Wait(0.5f);
                c.Check(turret.HandCount == 0, $"Ручка отпущена ({hand})");
            }

            var grab = selector.Pistol.GetComponent<XRGrabInteractable>();
            foreach (var hand in new[] { GloveHand.Left, GloveHand.Right })
            {
                var isLeft = hand == GloveHand.Left;
                var interactor = isLeft ? left : right;
                selector.Select(WeaponMode.Turret);
                yield return c.Wait(0.3f);
                yield return Expect(c, output, fake, HapticsOutput.Kind.Grab, isLeft, !isLeft, $"пистолет взят из кобуры ({hand})", () => interactor.StartManualInteraction((IXRSelectInteractable)grab));
                c.Check(selector.PistolHeld && selector.Current == WeaponMode.Pistol, $"Пистолет в руке ({hand}), режим {selector.Current}");
                yield return Expect(c, output, fake, HapticsOutput.Kind.PistolShot, isLeft, !isLeft, $"выстрел пистолета в руке ({hand})", () => selector.RequestFire());
                interactor.EndManualInteraction();
                yield return c.Wait(0.5f);
                c.Check(!selector.PistolHeld && selector.Pistol.transform.IsChildOf(selector.Holster), $"Пистолет вернулся в кобуру ({hand})");
            }

            selector.Select(WeaponMode.Turret);
            foreach (var go in woken)
                go.SetActive(false);
            HapticsOutput.Backend = real;
            GloveSettings.Enabled = wasEnabled;
            GloveSettings.Strength = wasStrength;
            health.Invulnerable = false;
        }

        private sealed class Puddle
        {
            public Vector3 center;
            public float area;
        }

        private static List<Puddle> FindPuddles()
        {
            var list = new List<Puddle>();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null || !renderer.enabled)
                        continue;
                    var materials = renderer.sharedMaterials;
                    for (var m = 0; m < materials.Length; m++)
                    {
                        if (materials[m] == null || materials[m].shader.name != "Vesper/Puddle")
                            continue;
                        var sub = renderer.isPartOfStaticBatch ? renderer.subMeshStartIndex + m : m;
                        using (var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh))
                        {
                            if (sub >= data[0].subMeshCount)
                                continue;
                            using (var vertices = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp))
                            using (var indices = new Unity.Collections.NativeArray<int>(data[0].GetSubMesh(sub).indexCount, Unity.Collections.Allocator.Temp))
                            {
                                data[0].GetVertices(vertices);
                                data[0].GetIndices(indices, sub);
                                var matrix = renderer.isPartOfStaticBatch ? Matrix4x4.identity : renderer.localToWorldMatrix;
                                for (var i = 0; i + 2 < indices.Length; i += 3)
                                    Add(list, matrix.MultiplyPoint3x4(vertices[indices[i]]), matrix.MultiplyPoint3x4(vertices[indices[i + 1]]), matrix.MultiplyPoint3x4(vertices[indices[i + 2]]));
                            }
                        }
                    }
                }
            }

            return list;
        }

        private static void Add(List<Puddle> list, Vector3 a, Vector3 b, Vector3 d)
        {
            var normal = Vector3.Cross(b - a, d - a);
            var area = normal.magnitude * 0.5f;
            if (area < 1e-5f || normal.y / (area * 2f) < 0.9f)
                return;
            var center = (a + b + d) / 3f;
            foreach (var p in list)
            {
                if ((p.center - center).sqrMagnitude > 1.5f)
                    continue;
                p.center = Vector3.Lerp(p.center, center, area / (p.area + area));
                p.area += area;
                return;
            }

            list.Add(new Puddle { center = center, area = area });
        }

        private static Color[] Grab(Vector3 position, Vector3 forward, string name)
        {
            var go = new GameObject("LookCamera");
            var camera = go.AddComponent<Camera>();
            camera.CopyFrom(Camera.main);
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var rt = new RenderTexture(960, 540, 24);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            var pixels = tex.GetPixels();
            var folder = System.Environment.GetEnvironmentVariable("VESPER_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            }

            camera.targetTexture = null;
            Object.Destroy(tex);
            Object.Destroy(rt);
            Object.Destroy(go);
            return pixels;
        }

        private static (float a, float b, float change) Measure(Color[] a, Color[] b)
        {
            var sa = 0f;
            var sb = 0f;
            var diff = 0f;
            for (var i = 0; i < a.Length; i++)
            {
                sa += a[i].grayscale;
                sb += b[i].grayscale;
                diff += Mathf.Abs(a[i].grayscale - b[i].grayscale);
            }

            return (sa / a.Length, sb / b.Length, diff / a.Length);
        }

        private static float Nearest(LevelLayout layout, Vector3 point)
        {
            var best = 0f;
            var bestDistance = float.MaxValue;
            for (var d = 0f; d < layout.TotalLength; d += 1f)
            {
                var sqr = (layout.EvaluateGlobal(d).position - point).sqrMagnitude;
                if (sqr >= bestDistance)
                    continue;
                bestDistance = sqr;
                best = d;
            }

            return best;
        }

        private static IEnumerator Looks(SmokeProbe.SmokeContext c)
        {
            var low = GraphicsQuality.Low;
            GraphicsQuality.Low = false;
            PlayerHealth.Instance.Invulnerable = true;
            var reflections = PuddleReflections.Instance;
            foreach (var scene in new[] { "Forest", "Metro", "Base" })
            {
                var at = scene == "Forest" ? c.director.List.Find(TrackEventKind.Bridge).distance - 20f : scene == "Metro" ? c.director.List.Find(TrackEventKind.Station).distance + 20f : c.layout.TotalLength - 60f;
                yield return Place(c, at, 0f);
                var puddles = FindPuddles();
                puddles.RemoveAll(p => p.area < 0.3f);
                c.Check(puddles.Count > 0, $"{scene}: луж с площадью больше 0,3 м²: {puddles.Count}");
                if (puddles.Count == 0)
                    continue;
                var origin = c.mover.transform.position;
                puddles.Sort((x, y) => (x.center - origin).sqrMagnitude.CompareTo((y.center - origin).sqrMagnitude));
                for (var n = 0; n < Mathf.Min(3, puddles.Count); n++)
                {
                    var puddle = puddles[n];
                    if (scene != "Base")
                    {
                        yield return c.Ride(Mathf.Max(0f, Nearest(c.layout, puddle.center) - 3f), 0f);
                        yield return c.Wait(1f);
                    }

                    var captures = reflections.Captures;
                    yield return c.WaitFor(() => reflections.Captures >= captures + 2, 10f);
                    yield return c.Wait(1f);
                    var back = Vector3.ProjectOnPlane(Camera.main.transform.position - puddle.center, Vector3.up).normalized;
                    var eye = puddle.center + back * 2.4f + Vector3.up * 1.2f;
                    var look = puddle.center - eye;
                    Grab(eye, look, $"puddle_{scene}_{n}_warm");
                    var on = Grab(eye, look, $"puddle_{scene}_{n}_on");
                    reflections.enabled = false;
                    var off = Grab(eye, look, $"puddle_{scene}_{n}_off");
                    reflections.enabled = true;
                    yield return null;
                    var (a, b, change) = Measure(on, off);
                    c.log.Append($"  · {scene}, лужа {n} ({puddle.area:0.0} м², {puddle.center}): с отражением {a:0.0000}, без {b:0.0000}, разница {change:0.00000}\n");
                }
            }

            var bounce = BaseBounce.Instance;
            yield return Place(c, c.layout.TotalLength - 60f, 0f);
            var walkable = GameObject.Find("Walkable");
            c.Check(walkable != null, "Base: Walkable найден для снимков света");
            if (walkable != null)
            {
                var t = walkable.transform;
                var f = Vesper.Graybox.BaseGraybox.InnerFloor + 1.6f;
                var spots = new[]
                {
                    ("yard", new Vector3(0f, Vesper.Graybox.BaseGraybox.FloorTop + 1.7f, -6.5f), new Vector3(0.45f, -0.2f, 1f)),
                    ("entrance", new Vector3(Vesper.Graybox.BaseGraybox.DoorX, Vesper.Graybox.BaseGraybox.FloorTop + 1.7f, Vesper.Graybox.BaseGraybox.BunkerZ0 - 6f), new Vector3(0f, -0.1f, 1f)),
                    ("corridor", new Vector3(Vesper.Graybox.BaseGraybox.DoorX, f, Vesper.Graybox.BaseGraybox.BunkerZ0 + 1.2f), new Vector3(0f, -0.12f, 1f)),
                    ("barracks", new Vector3(6.35f, f, 23.5f), new Vector3(0f, -0.2f, 1f)),
                    ("radio", new Vector3(10.7f, f, 23.5f), new Vector3(1f, -0.35f, 0.15f)),
                    ("infirmary", new Vector3(12.2f, f, 28.6f), new Vector3(0.6f, -0.35f, 1f))
                };
                var main = Camera.main;
                var go = new GameObject("VantageCamera") { tag = "MainCamera" };
                var vantage = go.AddComponent<Camera>();
                vantage.CopyFrom(main);
                vantage.targetTexture = null;
                main.enabled = false;
                foreach (var (name, local, forward) in spots)
                {
                    go.transform.position = t.TransformPoint(local);
                    yield return c.Wait(0.4f);
                    var eye = go.transform.position;
                    var look = t.TransformDirection(forward);
                    Grab(eye, look, $"base_{name}_warm");
                    var lit = bounce.Lit;
                    var on = Grab(eye, look, $"base_{name}_on");
                    bounce.enabled = false;
                    var off = Grab(eye, look, $"base_{name}_off");
                    bounce.enabled = true;
                    var (a, b, change) = Measure(on, off);
                    c.log.Append($"  · Base, {name}: горит отражённых {lit}, яркость {b:0.0000} → {a:0.0000} (разница {change:0.0000})\n");
                }

                main.enabled = true;
                Object.Destroy(go);
            }

            yield return null;
            GraphicsQuality.Low = low;
            PlayerHealth.Instance.Invulnerable = false;
        }

        private static IEnumerator DustJump(SmokeProbe.SmokeContext c)
        {
            var low = GraphicsQuality.Low;
            GraphicsQuality.Low = false;
            var air = AirParticles.Instance;
            var loop = c.director.List.Find(TrackEventKind.Loop);
            yield return c.Ride(loop.distance - 4f, 0f);
            yield return c.Wait(2f);
            var count = air.Alive;
            var before = new Vector3[count];
            for (var i = 0; i < count; i++)
                before[i] = air.RelativeOf(i);
            var eye = Camera.main.transform.position;
            c.mover.Teleport(c.mover.GlobalDistance - 60f);
            yield return null;
            yield return null;
            var moved = (Camera.main.transform.position - eye).magnitude;
            var kept = 0;
            for (var i = 0; i < count && air.Alive == count; i++)
            {
                if ((air.RelativeOf(i) - before[i]).magnitude < 0.3f)
                    kept++;
            }

            c.Check(count > 0 && moved > 50f && kept >= count * 0.95f, $"Пыль при переносе на {moved:0} м остаётся на местах вокруг игрока: {kept} из {count}");
            yield return c.Ride(loop.distance - 30f, 0f);
            GraphicsQuality.Low = low;
        }

        private static IEnumerator Visuals(SmokeProbe.SmokeContext c)
        {
            var fog = MetroVolumetrics.Instance;
            var grade = LocationGrade.Instance;
            var air = AirParticles.Instance;
            var puddles = PuddleReflections.Instance;
            var bounce = BaseBounce.Instance;
            c.Check(fog != null && grade != null && air != null && puddles != null && bounce != null, "Графика: туман, цвет, пыль, лужи и свет базы в Core");
            if (fog == null || grade == null || air == null || puddles == null || bounce == null)
                yield break;
            foreach (var shader in new[] { "Vesper/MetroFog", "Vesper/Particle", "Vesper/Puddle" })
            {
                var s = Shader.Find(shader);
                c.Check(s != null && s.isSupported && !ShaderUtil.ShaderHasError(s), $"Шейдер {shader} собран без ошибок");
            }

            var low = GraphicsQuality.Low;
            GraphicsQuality.Low = false;
            foreach (var scene in new[] { "Forest", "Metro", "Base" })
            {
                var e = scene == "Metro" ? c.director.List.Find(TrackEventKind.Station) : scene == "Base" ? c.director.List.Find(TrackEventKind.BaseView) : c.director.List.events.Find(x => x.scene == scene && x.distance > 300f);
                yield return c.Ride(scene == "Base" ? c.layout.TotalLength - 60f : e.distance + 20f, 0f);
                yield return c.Wait(5.5f);
                var metro = scene == "Metro";
                c.Check(grade.CurrentScene == scene && grade.Weight > 0.5f, $"{scene}: цвет, зерно и виньетка локации (вес {grade.Weight:0.0})");
                c.Check(air.CurrentScene == scene && air.Alive > 50, $"{scene}: пыль и пепел, частиц {air.Alive}");
                c.Check(fog.FogVisible == metro && (fog.Headlight != null && fog.Headlight.enabled) == metro, $"{scene}: объёмный туман и фара {(metro ? "включены" : "выключены")} (вес {fog.Weight:0.0}, ламп в тумане {fog.LampCount})");
                c.Check(puddles.Captures > 0 && puddles.Weight > 0.5f, $"{scene}: отражение для луж снято {puddles.Captures} раз");
                if (metro)
                    c.Check(fog.LampCount > 0, $"Metro: лампы светят в тумане ({fog.LampCount})");
                if (scene == "Base")
                    c.Check(bounce.Count > 0 && bounce.Lit > 0, $"Base: отражённый свет ламп, источников {bounce.Count}, горит {bounce.Lit}");
                var eye = Camera.main.transform.position;
                c.Shot("immersion_" + scene, eye, c.mover.transform.forward);
                c.Shot("immersion_ground_" + scene, eye + c.mover.transform.right * 1.7f, c.mover.transform.forward + Vector3.down * 0.45f);
                GraphicsQuality.Low = true;
                yield return null;
                yield return null;
                c.Check(!fog.FogVisible && (fog.Headlight == null || !fog.Headlight.enabled) && grade.Weight <= 0f && air.Alive == 0 && puddles.Weight <= 0f && bounce.Lit == 0, $"{scene}: низкое качество всё выключает");
                c.Shot("immersion_low_" + scene, eye, c.mover.transform.forward);
                GraphicsQuality.Low = false;
                yield return null;
            }

            GraphicsQuality.Low = low;
            var stack = VolumeManager.instance.stack;
            var blur = stack.GetComponent<MotionBlur>();
            var lens = stack.GetComponent<LensDistortion>();
            c.Check((blur == null || blur.intensity.value <= 0f) && (lens == null || Mathf.Abs(lens.intensity.value) < 0.01f), "Размытия движения и искажения линзы нет");
        }

        private static IEnumerator Menu(SmokeProbe.SmokeContext c)
        {
            var flow = GameFlow.Instance;
            c.Check(flow != null && !flow.SettingsOpen, "Страница настроек закрыта");
            var page = flow != null ? System.Array.Find(Resources.FindObjectsOfTypeAll<Transform>(), t => t.name == "Settings" && t.gameObject.scene.IsValid()) : null;
            var text = "";
            if (page != null)
            {
                foreach (var label in page.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                    text += label.text + "|";
            }

            c.Check(text.Contains("Перчатки") && text.Contains("Сила перчаток"), $"В настройках есть перчатки и их сила ({text.Length} знаков)");
            yield return null;
        }

        private static IEnumerator FinalePulse(SmokeProbe.SmokeContext c)
        {
            var output = HapticsOutput.Instance;
            var finale = FinaleSequence.Instance;
            c.Check(output != null && output.CountOf(HapticsOutput.Kind.Heartbeat) > 0 && finale != null && finale.Heartbeats > 0 && output.CountOf(HapticsOutput.Kind.Heartbeat, true) - beatsBefore == finale.Heartbeats,
                $"Пульс финальной катсцены ушёл в перчатки: {(output != null ? output.CountOf(HapticsOutput.Kind.Heartbeat, true) - beatsBefore : 0)} из {(finale != null ? finale.Heartbeats : 0)}");
            yield return null;
        }
    }
}
