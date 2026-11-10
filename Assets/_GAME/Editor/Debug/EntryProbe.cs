using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using Vesper.Debugging;
using Vesper.Desktop;
using Vesper.Events;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class EntryProbe
    {
        private const string ActiveKey = "Vesper.EntryProbe.Active";
        private const string StartKey = "Vesper.EntryProbe.Start";
        private const float TimeoutSeconds = 300f;

        private static Runner runner;

        static EntryProbe()
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        [MenuItem("Vesper/Debug/Entry Probe (Play)", priority = 212)]
        private static void Menu() => Batch();

        public static void Batch()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetString(StartKey, DateTime.UtcNow.Ticks.ToString());
            EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
            EditorApplication.isPlaying = true;
        }

        private static void Watchdog()
        {
            if (!long.TryParse(SessionState.GetString(StartKey, ""), out var ticks))
                return;
            if ((DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalSeconds > TimeoutSeconds)
            {
                runner?.Flush("ТАЙМАУТ");
                Finish(3);
            }
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode)
                return;
            runner = new Runner();
            EditorApplication.update += runner.Tick;
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(ActiveKey);
            SessionState.EraseString(StartKey);
            if (Application.isBatchMode)
                EditorApplication.Exit(code);
            else
                EditorApplication.isPlaying = false;
        }

        private sealed class Runner
        {
            private readonly StringBuilder log = new StringBuilder();
            private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            private LevelLayout layout;
            private DraisineDebugMover mover;
            private DraisineDismount dismount;
            private XROrigin origin;
            private CharacterController controller;
            private DesktopMode desktop;
            private readonly List<ContinuousMoveProvider> movers = new List<ContinuousMoveProvider>();
            private int failures;
            private bool done;

            public Runner() => stack.Push(Main());

            public void Tick()
            {
                if (done || !EditorApplication.isPlaying)
                    return;
                try
                {
                    while (stack.Count > 0)
                    {
                        var top = stack.Peek();
                        if (!top.MoveNext())
                        {
                            stack.Pop();
                            continue;
                        }

                        if (top.Current is IEnumerator nested)
                        {
                            stack.Push(nested);
                            continue;
                        }

                        return;
                    }

                    Flush("готово");
                    Complete(failures == 0 ? 0 : 1);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Flush("исключение");
                    Complete(4);
                }
            }

            private void Complete(int code)
            {
                done = true;
                EditorApplication.update -= Tick;
                Finish(code);
            }

            public void Flush(string status) => Debug.Log($"[EntryProbe] {status}, провалов {failures}\n{log}");

            private IEnumerator Wait(float seconds)
            {
                var end = Time.realtimeSinceStartup + seconds;
                while (Time.realtimeSinceStartup < end)
                    yield return null;
            }

            private IEnumerator WaitFor(Func<bool> condition, float timeout)
            {
                var end = Time.realtimeSinceStartup + timeout;
                while (!condition() && Time.realtimeSinceStartup < end)
                    yield return null;
            }

            private IEnumerator Main()
            {
                var deadline = Time.realtimeSinceStartup + 30f;
                while ((mover == null || EventDirector.Instance == null || Camera.main == null) && Time.realtimeSinceStartup < deadline)
                {
                    mover = UnityEngine.Object.FindFirstObjectByType<DraisineDebugMover>();
                    yield return null;
                }

                var flow = Vesper.UI.GameFlow.Instance;
                if (flow != null)
                {
                    Vesper.Level.StartOnFoot.Skip = true;
                    flow.ConfirmSafety();
                    flow.StartGame();
                }

                var god = Vesper.Combat.PlayerHealth.Instance;
                if (god != null)
                    god.Invulnerable = true;
                layout = GrayboxKit.LoadLayout();
                ForestFeatures.Refresh(layout);
                dismount = mover.GetComponent<DraisineDismount>();
                desktop = UnityEngine.Object.FindFirstObjectByType<DesktopMode>();
                log.Append($"DesktopMode: {(desktop != null ? desktop.IsActive.ToString() : "нет")}\n");

                ForestSpots.HutFrame(layout, out var hutPos, out var hutRot);
                yield return Visit("Домик обходчика", ForestFeatures.HutS - 1f, hutPos, hutRot, new[]
                {
                    new Vector3(-ForestFeatures.HutHalfWidth - 1.4f, 0f, 0f),
                    new Vector3(-ForestFeatures.HutHalfWidth - 0.3f, 0f, 0f),
                    new Vector3(-0.6f, 0f, 0f),
                    new Vector3(0.6f, 0f, 0.4f)
                });

                var boothPose = layout.Evaluate(layout.forest, ForestFeatures.BoothS);
                var boothPos = ForestGraybox.GroundPoint(layout, ForestFeatures.BoothS, ForestFeatures.BoothLateral);
                const float h = ForestFeatures.BoothHalf;
                yield return Visit("Будка стрелочника", ForestFeatures.BoothS - 2f, boothPos, boothPose.FlatRotation, new[]
                {
                    new Vector3(-0.3f, 0f, -h - 1.4f),
                    new Vector3(-0.3f, 0f, -h - 0.2f),
                    new Vector3(-0.3f, 0f, -h + 0.6f),
                    new Vector3(-0.4f, 0f, 0f)
                });

                var metroOffset = layout.forest.length;
                var stationPose = layout.Evaluate(layout.metro, layout.metroStationStart);
                var half = layout.metroStationLength * 0.5f;
                yield return Visit("Станция метро: платформа, тело, записка", metroOffset + layout.metroStationStart + half, stationPose.position, stationPose.FlatRotation, new[]
                {
                    new Vector3(2.3f, 0f, half),
                    new Vector3(3.6f, 0f, half + 0.5f),
                    new Vector3(1.9f, 0f, half + 7f)
                });

                var passageS = layout.metroAmbushStart + layout.metroModuleLength * 1.5f;
                var passagePose = layout.Evaluate(layout.metro, passageS);
                yield return Visit("Тоннель: боковой ход", metroOffset + passageS - 1f, passagePose.position, passagePose.FlatRotation, new[]
                {
                    new Vector3(-2.2f, 0f, 0f),
                    new Vector3(-4.5f, 0f, 0f),
                    new Vector3(-9f, 0f, 0f)
                });

                BaseGraybox.Frame(layout, out var basePos, out var baseRot);
                var yard = basePos + baseRot * new Vector3(BaseGraybox.DoorX, BaseGraybox.FloorTop + 0.1f, 8f);
                yield return Visit("Бункер базы", layout.TotalLength - 3f, basePos, baseRot, new[]
                {
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.RampStart + 0.3f),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.RampEnd + 0.2f),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.BunkerZ0 + BaseGraybox.Wall * 0.5f),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.BunkerZ0 + 1.4f),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.RadioDoorZ),
                    new Vector3(BaseGraybox.CorridorX1 + BaseGraybox.Partition * 0.5f, 0f, BaseGraybox.RadioDoorZ),
                    new Vector3(11.8f, 0f, BaseGraybox.RadioDoorZ),
                    new Vector3(BaseGraybox.CorridorX1 + BaseGraybox.Partition * 0.5f, 0f, BaseGraybox.RadioDoorZ),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.RadioDoorZ),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.BarracksDoorZ),
                    new Vector3(BaseGraybox.CorridorX0 - BaseGraybox.Partition * 0.5f, 0f, BaseGraybox.BarracksDoorZ),
                    new Vector3(7f, 0f, BaseGraybox.BarracksDoorZ),
                    new Vector3(BaseGraybox.CorridorX0 - BaseGraybox.Partition * 0.5f, 0f, BaseGraybox.BarracksDoorZ),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.BarracksDoorZ),
                    new Vector3(BaseGraybox.DoorX, 0f, BaseGraybox.InfirmaryDoorZ),
                    new Vector3(BaseGraybox.CorridorX1 + BaseGraybox.Partition * 0.5f, 0f, BaseGraybox.InfirmaryDoorZ),
                    new Vector3(11.8f, 0f, BaseGraybox.InfirmaryDoorZ)
                }, yard);
            }

            private void Bind()
            {
                origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
                controller = origin != null ? origin.GetComponent<CharacterController>() : null;
                movers.Clear();
                if (origin != null)
                    movers.AddRange(origin.GetComponentsInChildren<ContinuousMoveProvider>(true));
            }

            private IEnumerator Visit(string title, float stopAt, Vector3 framePos, Quaternion frameRot, Vector3[] localRoute, Vector3? teleport = null)
            {
                log.Append($"\n== {title} ==\n");
                if (!dismount.OnFoot)
                {
                    mover.PlaceAt(stopAt);
                    var index = layout.Locate(stopAt, out _);
                    yield return WaitFor(() => UnityEngine.SceneManagement.SceneManager.GetSceneByName(layout.GetSceneName(index)).isLoaded, 20f);
                    yield return Wait(1.5f);
                    var ok = dismount.TryDismount();
                    log.Append($"  сход: {ok} {dismount.Message}\n");
                    yield return Wait(0.6f);
                }

                Bind();
                if (origin == null || controller == null)
                {
                    log.Append("  ✗ нет XR Origin / CharacterController\n");
                    failures++;
                    yield break;
                }

                if (teleport.HasValue)
                {
                    origin.transform.position = teleport.Value;
                    Physics.SyncTransforms();
                    yield return Wait(0.5f);
                }

                log.Append($"  CC: enabled={controller.enabled} r={controller.radius:0.00} h={controller.height:0.00} center={controller.center} step={controller.stepOffset} skin={controller.skinWidth} layer={LayerMask.LayerToName(origin.gameObject.layer)}\n");
                log.Append($"  движение: {string.Join(", ", movers.Select(m => $"{m.name} en={m.isActiveAndEnabled} speed={m.moveSpeed}"))}\n");
                var childColliders = origin.GetComponentsInChildren<Collider>(true).Where(c => c != controller && c.enabled && !c.isTrigger).Select(c => $"{c.name}({c.GetType().Name})").ToList();
                log.Append($"  твёрдые коллайдеры на риге: {(childColliders.Count == 0 ? "нет" : string.Join(", ", childColliders))}\n");

                foreach (var local in localRoute)
                {
                    var target = framePos + frameRot * local;
                    var reached = false;
                    var start = Time.realtimeSinceStartup;
                    var lastProgress = Time.realtimeSinceStartup;
                    var best = float.MaxValue;
                    while (Time.realtimeSinceStartup - start < 14f)
                    {
                        var feet = Feet();
                        var delta = target - feet;
                        delta.y = 0f;
                        var distance = delta.magnitude;
                        if (distance < 0.2f)
                        {
                            reached = true;
                            break;
                        }

                        if (distance < best - 0.05f)
                        {
                            best = distance;
                            lastProgress = Time.realtimeSinceStartup;
                        }
                        else if (Time.realtimeSinceStartup - lastProgress > 2f)
                            break;

                        Steer(delta);
                        yield return null;
                    }

                    Steer(Vector3.zero);
                    var at = Feet();
                    var localAt = Quaternion.Inverse(frameRot) * (at - framePos);
                    if (reached)
                    {
                        log.Append($"  ✓ {local} (стоим в {localAt:F2})\n");
                        continue;
                    }

                    failures++;
                    log.Append($"  ✗ застрял по пути к {local}: ноги {localAt:F2}, до цели {(target - at).With(y: 0f).magnitude:0.00} м, " +
                               $"freeZone={dismount.InFreeZone} leash={dismount.LeashDistance:0.0}/{dismount.LeashRadius}, grounded={controller.isGrounded}\n");
                    log.Append($"    рядом: {Around(at, target)}\n");
                    log.Append($"    flags={controller.collisionFlags} vel={controller.velocity} originY={origin.transform.position.y - framePos.y:0.00} camLocal={origin.Camera.transform.localPosition}\n");
                    var dir = (target - at).With(y: 0f).normalized;
                    var cr = controller.radius;
                    foreach (var x in Physics.CapsuleCastAll(at + Vector3.up * (cr + 0.01f) - dir * 0.2f, at + Vector3.up * (controller.height - cr) - dir * 0.2f, cr, dir, 1f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (x.collider.transform.IsChildOf(origin.transform))
                            continue;
                        log.Append($"      ▶ каст: {x.distance - 0.2f:0.00} м {Path(x.collider.transform)} точка y={x.point.y - at.y:0.00} нормаль {x.normal:F2}\n");
                    }

                    for (var dz = -0.4f; dz <= 0.41f; dz += 0.4f)
                    for (var df = -0.4f; df <= 1.21f; df += 0.4f)
                    {
                        var p = at + dir * df + Vector3.Cross(Vector3.up, dir) * dz + Vector3.up * 3f;
                        var hits = Physics.RaycastAll(p, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore)
                            .Where(x => !x.collider.transform.IsChildOf(origin.transform))
                            .OrderBy(x => x.distance)
                            .Select(x => $"{x.collider.name}:{x.point.y - at.y:0.00}");
                        log.Append($"      ↓ вперёд {df:0.0} вбок {dz:0.0}: {string.Join(", ", hits)}\n");
                    }

                    foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.9f, 1.3f, ~0, QueryTriggerInteraction.Collide))
                    {
                        if (c.transform.IsChildOf(origin.transform))
                            continue;
                        var b = c.bounds;
                        log.Append($"      · {Path(c.transform)} [{c.GetType().Name}{(c.isTrigger ? ", trigger" : "")}, слой {LayerMask.LayerToName(c.gameObject.layer)}] " +
                                   $"y {b.min.y - at.y:0.00}..{b.max.y - at.y:0.00}, ближайшая точка {(c.ClosestPoint(at + Vector3.up * 0.9f) - at):F2}\n");
                    }
                    break;
                }

                yield return Wait(0.2f);
                origin.transform.position = mover.transform.position + mover.transform.right * 2f;
                Physics.SyncTransforms();
                yield return Wait(0.3f);
                var mounted = dismount.ForceMount();
                log.Append($"  посадка обратно: {mounted}\n");
                yield return Wait(0.5f);
            }

            private Vector3 Feet()
            {
                var cam = origin.Camera.transform.position;
                var bottom = origin.transform.TransformPoint(controller.center) - origin.transform.up * (controller.height * 0.5f);
                return new Vector3(cam.x, bottom.y, cam.z);
            }

            private void Steer(Vector3 worldDirection)
            {
                var input = Vector2.zero;
                if (worldDirection.sqrMagnitude > 1e-6f)
                {
                    var forward = Vector3.ProjectOnPlane(origin.transform.forward, Vector3.up).normalized;
                    var yaw = Vector3.SignedAngle(forward, worldDirection.normalized, Vector3.up);
                    desktop?.Look(yaw, 0f);
                    input = Vector2.up;
                }

                foreach (var m in movers)
                {
                    m.leftHandMoveInput.inputSourceMode = UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputValueReader.InputSourceMode.ManualValue;
                    m.leftHandMoveInput.manualValue = input;
                }
            }

            private string Around(Vector3 feet, Vector3 target)
            {
                var r = controller.radius + controller.skinWidth + 0.08f;
                var bottom = feet + Vector3.up * (r + controller.stepOffset * 0.5f);
                var top = feet + Vector3.up * Mathf.Max(r, controller.height - r);
                var dir = (target - feet).With(y: 0f).normalized;
                var hits = Physics.OverlapCapsule(bottom + dir * 0.1f, top + dir * 0.1f, r, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(origin.transform))
                    .Select(c => $"{Path(c.transform)} [{c.GetType().Name}, слой {LayerMask.LayerToName(c.gameObject.layer)}]")
                    .Distinct().ToList();
                var ahead = Physics.CapsuleCastAll(bottom - dir * 0.3f, top - dir * 0.3f, controller.radius, dir, 1.8f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(x => !x.collider.transform.IsChildOf(origin.transform))
                    .OrderBy(x => x.distance)
                    .Take(3)
                    .Select(x => $"{x.distance - 0.3f:0.00} м {Path(x.collider.transform)} (точка y={x.point.y - feet.y:0.00})")
                    .ToList();
                var cast = ahead.Count > 0 ? "; впереди: " + string.Join(", ", ahead) : "; впереди пусто 1.5 м";
                return (hits.Count == 0 ? "ничего" : string.Join(" | ", hits)) + cast;
            }

            private static string Path(Transform t)
            {
                var parts = new List<string>();
                for (var i = 0; t != null && i < 4; i++, t = t.parent)
                    parts.Insert(0, t.name);
                return string.Join("/", parts);
            }
        }

        private static Vector3 With(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
    }
}
