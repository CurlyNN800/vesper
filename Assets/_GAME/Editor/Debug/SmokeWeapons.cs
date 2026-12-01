using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Vesper.Combat;
using Vesper.Enemies;
using Vesper.Graybox;
using Vesper.Level;
using Vesper.Turret;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeWeapons
    {
        private const float HolsterReach = 0.6f;
        private const float HandleReach = 0.55f;
        private const float ZoneGap = 0.18f;

        static SmokeWeapons()
        {
            SmokeProbe.RegisterBeforeFinale(Layout);
            SmokeProbe.RegisterBeforeFinale(PistolHands);
            SmokeProbe.RegisterBeforeFinale(Turrets);
        }

        private static int Rank(XRBaseInputInteractor interactor) =>
            (interactor is NearFarInteractor ? 4 : 2) + (interactor.isActiveAndEnabled ? 1 : 0);

        private static XRBaseInputInteractor FindHand(GloveHand hand)
        {
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null)
                return null;
            XRBaseInputInteractor best = null;
            foreach (var i in origin.GetComponentsInChildren<XRBaseInputInteractor>(true))
            {
                if (!(i is NearFarInteractor) && !(i is XRDirectInteractor))
                    continue;
                if (HapticsOutput.HandOf(i.transform) != hand)
                    continue;
                if (best == null || Rank(i) > Rank(best))
                    best = i;
            }

            return best;
        }

        private static void Wake(XRBaseInputInteractor interactor, List<GameObject> woken)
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

        private static void Sleep(List<GameObject> woken)
        {
            for (var i = woken.Count - 1; i >= 0; i--)
            {
                if (woken[i] != null)
                    woken[i].SetActive(false);
            }

            woken.Clear();
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++)
                yield return null;
        }

        private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        private static IEnumerator Layout(SmokeProbe.SmokeContext c)
        {
            var selector = WeaponSelector.Instance;
            var seat = Object.FindFirstObjectByType<DraisineSeat>();
            if (selector == null || seat == null || selector.Holster == null)
            {
                c.Check(false, "Компоновка: нет WeaponSelector, сиденья или кобуры");
                yield break;
            }

            var s = seat.transform;
            var eye = seat.SeatEyeHeight;
            var head = s.TransformPoint(new Vector3(0f, eye, 0f));
            var chest = s.TransformPoint(new Vector3(0f, eye - 0.38f, 0.08f));
            var shoulderL = s.TransformPoint(new Vector3(-0.19f, eye - 0.25f, 0f));
            var shoulderR = s.TransformPoint(new Vector3(0.19f, eye - 0.25f, 0f));

            var holster = selector.Holster.position;
            var toHead = Vector3.Distance(holster, head);
            var toShoulder = Mathf.Min(Vector3.Distance(holster, shoulderL), Vector3.Distance(holster, shoulderR));
            c.Check(toHead <= HolsterReach && toShoulder <= HolsterReach,
                $"Кобура достижима сидя: от головы {toHead:0.00} м, от ближнего плеча {toShoulder:0.00} м (предел {HolsterReach} м), обе руки: {Vector3.Distance(holster, shoulderL):0.00}/{Vector3.Distance(holster, shoulderR):0.00} м");

            var zones = new List<(string name, Vector3 point)> { ("кобура", holster) };
            var turrets = new List<DraisineTurret>(DraisineTurret.All);
            c.Check(turrets.Count == 2, $"Турелей на дрезине: {turrets.Count}");
            var sides = 0;
            foreach (var turret in turrets)
            {
                if (turret == null)
                    continue;
                turret.ResetAim();
                var right = selector.transform.InverseTransformPoint(turret.transform.position).x > 0f;
                sides |= right ? 1 : 2;
                foreach (var handle in new[] { turret.HandleLeft, turret.HandleRight })
                {
                    if (handle == null)
                        continue;
                    var d = Vector3.Distance(handle.position, chest);
                    c.Check(d <= HandleReach, $"Ручка {turret.name}/{handle.name} от груди {d:0.00} м (предел {HandleReach} м), высота над настилом {s.InverseTransformPoint(handle.position).y:0.00} м");
                    zones.Add(($"{turret.name}/{handle.name}", handle.position));
                }
            }

            c.Check(sides == 3, "Турели по обе стороны дрезины");

            var brake = Object.FindFirstObjectByType<BrakeLever>();
            if (brake != null)
            {
                var point = brake.transform.TransformPoint(Vector3.up * DraisineModel.BrakeHandleHeight);
                var reach = Mathf.Min(Vector3.Distance(point, shoulderL), Vector3.Distance(point, shoulderR));
                c.Check(reach <= HolsterReach, $"Тормоз достижим: от плеча {reach:0.00} м");
                zones.Add(("тормоз", point));
            }
            else
            {
                c.Check(false, "Рычаг тормоза BrakeLever не найден");
            }

            var worst = float.MaxValue;
            var worstPair = "";
            for (var i = 0; i < zones.Count; i++)
            for (var j = i + 1; j < zones.Count; j++)
            {
                var d = Vector3.Distance(zones[i].point, zones[j].point);
                if (d >= worst)
                    continue;
                worst = d;
                worstPair = $"{zones[i].name} — {zones[j].name}";
            }

            c.Check(worst >= ZoneGap, $"Зоны рук не мешают друг другу: ближе всех {worstPair} {worst:0.00} м (минимум {ZoneGap} м)");

            var pump = Object.FindFirstObjectByType<LeverPump>();
            if (pump != null)
            {
                var l = pump.transform;
                var a = l.TransformPoint(new Vector3(-DraisineModel.LeverHalfWidth, 0f, -DraisineModel.LeverHalfLength));
                var b = l.TransformPoint(new Vector3(DraisineModel.LeverHalfWidth, 0f, -DraisineModel.LeverHalfLength));
                var near = float.MaxValue;
                var nearName = "";
                foreach (var zone in zones)
                {
                    var d = SegmentDistance(zone.point, a, b);
                    if (d >= near)
                        continue;
                    near = d;
                    nearName = zone.name;
                }

                c.Check(near >= ZoneGap, $"Рычаг разгона не мешает: до задней ручки ближе всех {nearName} {near:0.00} м");
            }

            var colliders = selector.transform.Find(DraisineModel.CollidersName);
            var blocked = new List<string>();
            if (colliders != null)
            {
                foreach (var box in colliders.GetComponentsInChildren<Collider>())
                {
                    foreach (var zone in zones)
                    {
                        if (Vector3.Distance(box.ClosestPoint(zone.point), zone.point) < 0.06f)
                            blocked.Add($"{box.name}↔{zone.name}");
                    }
                }
            }

            c.Check(colliders != null && blocked.Count == 0, $"Коллайдеры корпуса не перекрывают зоны рук{(blocked.Count > 0 ? ": " + string.Join(", ", blocked) : "")}");
            yield return null;
        }

        private static void Place(Mutant mutant, Transform muzzle, float distance)
        {
            if (mutant == null || muzzle == null)
                return;
            var body = mutant.GetComponent<Collider>();
            var offset = body != null ? body.bounds.center - mutant.transform.position : Vector3.up;
            mutant.transform.position = muzzle.position + muzzle.forward * distance - offset;
            Physics.SyncTransforms();
        }

        private static IEnumerator PistolHands(SmokeProbe.SmokeContext c)
        {
            var selector = WeaponSelector.Instance;
            var spawner = MutantSpawner.Instance;
            var health = PlayerHealth.Instance;
            if (selector == null || selector.Pistol == null || selector.PistolGrab == null || spawner == null)
            {
                c.Check(false, "Пистолет: нет WeaponSelector, пистолета или MutantSpawner");
                yield break;
            }

            var pistol = selector.Pistol;
            var grab = selector.PistolGrab;
            var lastShot = default(PistolShot);
            var shotSeen = false;
            void OnShot(PistolShot shot)
            {
                lastShot = shot;
                shotSeen = true;
            }

            if (health != null)
                health.Invulnerable = true;
            c.mover.SetTargetSpeed(0f);
            spawner.DespawnAll();
            Pistol.PistolFired += OnShot;
            var woken = new List<GameObject>();
            foreach (var hand in new[] { GloveHand.Left, GloveHand.Right })
            {
                var interactor = FindHand(hand);
                if (interactor == null)
                {
                    c.Check(false, $"Пистолет ({hand}): интерактор руки не найден");
                    continue;
                }

                Wake(interactor, woken);
                selector.Select(WeaponMode.Turret);
                yield return c.Wait(0.4f);

                interactor.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)grab);
                yield return c.Wait(0.3f);
                var heldBy = grab.isSelected && grab.interactorsSelecting.Count > 0 && ReferenceEquals(grab.interactorsSelecting[0], interactor);
                c.Check(heldBy && selector.Current == WeaponMode.Pistol,
                    $"Пистолет взят {interactor.GetType().Name} ({hand}), режим сам переключился: {selector.Current}");

                var mutant = spawner.SpawnScripted(pistol.Muzzle.position + pistol.Muzzle.forward * 1.6f, Quaternion.identity);
                Place(mutant, pistol.Muzzle, 1.6f);
                yield return null;
                Place(mutant, pistol.Muzzle, 1.6f);
                var hp = mutant != null ? mutant.Health : 0f;
                var shots = pistol.ShotCount;
                shotSeen = false;

                var reader = interactor.activateInput;
                var mode = reader.inputSourceMode;
                reader.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                reader.QueueManualState(true, 1f, true, false);
                for (var f = 0; f < 30 && pistol.ShotCount == shots; f++)
                {
                    Place(mutant, pistol.Muzzle, 1.6f);
                    yield return null;
                }

                reader.QueueManualState(false, 0f, false, true);
                yield return Frames(3);
                reader.inputSourceMode = mode;
                var byTrigger = pistol.ShotCount > shots;
                c.Check(byTrigger, $"Курок (activate) {hand} → WeaponSelector → Pistol.Fire: выстрелов {pistol.ShotCount - shots}");

                if (!byTrigger)
                {
                    yield return c.Wait(0.35f);
                    Place(mutant, pistol.Muzzle, 1.6f);
                    selector.RequestFire();
                    yield return null;
                }

                var damaged = mutant != null && mutant.Health < hp;
                c.Check(shotSeen && lastShot.hand == hand && damaged,
                    $"Пуля {hand} попала в мутанта: урон {(mutant != null ? hp - mutant.Health : 0f):0}, попадание {(lastShot.hit != null ? lastShot.hit.name : "нет")}, рука в событии {lastShot.hand}");

                if (mutant != null)
                    mutant.Despawn();
                interactor.EndManualInteraction();
                yield return c.Wait(0.5f);
                c.Check(!selector.PistolHeld && pistol.transform.IsChildOf(selector.Holster) && selector.Current == WeaponMode.Turret,
                    $"Пистолет вернулся в кобуру ({hand}), режим сам: {selector.Current}");
                yield return c.Wait(0.35f);
            }

            Pistol.PistolFired -= OnShot;
            Sleep(woken);
            selector.Select(WeaponMode.Turret);
            if (health != null)
                health.Invulnerable = false;
        }

        private static IEnumerator Turrets(SmokeProbe.SmokeContext c)
        {
            var selector = WeaponSelector.Instance;
            var turrets = new List<DraisineTurret>(DraisineTurret.All);
            if (selector == null || turrets.Count < 2)
            {
                c.Check(false, $"Турели: нужно две, найдено {turrets.Count}");
                yield break;
            }

            selector.Select(WeaponMode.Turret);
            yield return null;

            turrets[0].SetDesktopManned(true);
            turrets[1].SetDesktopManned(true);
            c.Check(!turrets[0].DesktopManned && turrets[1].DesktopManned && DraisineTurret.Instance == turrets[1],
                "Рабочий стол: занят один пулемёт, второй отпущен, Instance — последний взятый");
            turrets[1].SetDesktopManned(false);

            var woken = new List<GameObject>();
            foreach (var turret in turrets)
            {
                var right = selector.transform.InverseTransformPoint(turret.transform.position).x > 0f;
                var hand = right ? GloveHand.Right : GloveHand.Left;
                var interactor = FindHand(hand);
                var handleTransform = right ? turret.HandleRight : turret.HandleLeft;
                var handle = handleTransform != null ? handleTransform.GetComponent<XRSimpleInteractable>() : null;
                if (interactor == null || handle == null)
                {
                    c.Check(false, $"Турель {turret.name}: нет интерактора руки {hand} или ручки");
                    continue;
                }

                Wake(interactor, woken);
                yield return c.WaitFor(() => !turret.Overheated, 8f);
                interactor.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)handle);
                yield return c.Wait(0.3f);
                c.Check(handle.isSelected && turret.HandCount == 1, $"Турель {turret.name}: ручка {handle.name} взята рукой {hand}, рук {turret.HandCount}");

                var shots = turret.ShotCount;
                var reader = interactor.activateInput;
                var mode = reader.inputSourceMode;
                reader.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                reader.QueueManualState(true, 1f, true, false);
                yield return c.WaitFor(() => turret.ShotCount >= shots + 3, 1.5f);
                reader.QueueManualState(false, 0f, false, true);
                yield return Frames(3);
                reader.inputSourceMode = mode;
                var fired = turret.ShotCount - shots;
                yield return c.Wait(0.2f);
                var after = turret.ShotCount;
                yield return c.Wait(0.3f);
                c.Check(fired >= 3 && turret.ShotCount == after, $"Турель {turret.name} стреляет от курка {hand}: выстрелов {fired}, после отпускания курка тихо");
                c.Check(DraisineTurret.Instance == turret, $"DraisineTurret.Instance — последняя использованная ({(DraisineTurret.Instance != null ? DraisineTurret.Instance.name : "нет")})");

                interactor.EndManualInteraction();
                yield return c.Wait(0.3f);
                c.Check(turret.HandCount == 0, $"Турель {turret.name}: ручка отпущена");
            }

            Sleep(woken);
        }
    }
}
