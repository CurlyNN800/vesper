
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Vesper.Audio;
using Vesper.Cutscenes;
using Vesper.Desktop;
using Vesper.UI;

namespace Vesper.Finale
{
    internal sealed class FinaleControls : MonoBehaviour
    {
        private enum Step { Lantern, Marks, Lights, Radio, Done }

        private Transmitter transmitter;
        private Step step;
        private XRGrabInteractable lantern;
        private Transform lanternRest;
        private Light beam;
        private Transform marks;
        private Transform powerLever;
        private Transform lampGroup;
        private AudioSource tuningNoise;
        private IXRSelectInteractor hand;
        private Vector3 previousHand;
        private Quaternion previousTwist;
        private float reveal;
        private float tuned;
        private bool routePrompt;
        private float hintAt;

        internal float Tuned => tuned;

        private void Start()
        {
            transmitter = GetComponent<Transmitter>();
            var gate = FindGate();
            var outwards = gate != null ? -gate.forward : transform.forward;
            var right = gate != null ? gate.right : transform.right;
            var anchor = gate != null ? gate.position + Vector3.up * .32f : transmitter.Lever.position;
            var layout = new GameObject("Панель путевых огней").transform;
            layout.SetParent(transform, true);
            layout.SetPositionAndRotation(anchor + outwards * .55f, Quaternion.LookRotation(-outwards, Vector3.up));

            marks = OutpostDressing.Box(layout, "Три меловые черты", new Vector3(-.25f, .22f, 0f), new Vector3(.38f, .28f, .035f), OutpostDressing.Metal).transform;
            for (var i = 0; i < 3; i++)
            {
                var stroke = OutpostDressing.Box(marks, "Мел", new Vector3((i - 1) * .19f, 0f, -.61f),
                    new Vector3(.06f, .63f, .06f), OutpostDressing.Chalk);
                stroke.transform.localRotation = Quaternion.Euler(0f, 0f, -7f + 6f * i);
                stroke.GetComponent<Collider>().enabled = false;
            }

            var bracket = OutpostDressing.Box(layout, "Корпус рубильника", new Vector3(.23f, 0f, 0f),
                new Vector3(.26f, .27f, .10f), OutpostDressing.Metal);
            powerLever = OutpostDressing.Box(bracket.transform, "Ручка рубильника", new Vector3(0f, .03f, -.72f),
                new Vector3(.32f, .58f, .42f), OutpostDressing.Warning).transform;
            var power = powerLever.gameObject.AddComponent<XRSimpleInteractable>();
            power.selectEntered.AddListener(_ => SwitchLights());
            powerLever.localRotation = Quaternion.Euler(-28f, 0f, 0f);

            lampGroup = new GameObject("Путевые огни").transform;
            lampGroup.SetParent(layout, false);
            for (var i = 0; i < 2; i++)
            {
                var fixture = OutpostDressing.Box(lampGroup, "Путевой фонарь", new Vector3(i == 0 ? -.66f : .65f, .65f, -.07f),
                    new Vector3(.12f, .17f, .09f), OutpostDressing.Amber);
                fixture.GetComponent<Collider>().enabled = false;
                var lamp = fixture.AddComponent<Light>();
                lamp.color = new Color(1f, .57f, .21f);
                lamp.range = 4f;
                lamp.intensity = 2.2f;
                lamp.shadows = LightShadows.None;
            }
            lampGroup.gameObject.SetActive(false);

            lanternRest = new GameObject("Держатель фонаря").transform;
            lanternRest.SetParent(layout, true);
            lanternRest.SetPositionAndRotation(anchor + outwards * 1.65f + right * .28f - Vector3.up * .18f,
                Quaternion.LookRotation(-outwards));
            var torch = OutpostDressing.Box(lanternRest, "Фонарь", Vector3.zero, new Vector3(.095f, .10f, .27f), OutpostDressing.Metal);
            torch.transform.localScale = Vector3.one;
            torch.GetComponent<BoxCollider>().size = new Vector3(.125f, .13f, .3f);
            torch.GetComponent<Renderer>().enabled = false;
            if (!FitLanternModel(torch.transform))
            {
                var grip = OutpostDressing.Box(torch.transform, "Корпус фонаря", Vector3.zero, new Vector3(.09f, .095f, .25f), OutpostDressing.Metal);
                grip.GetComponent<Collider>().enabled = false;
            }
            var lens = OutpostDressing.Box(torch.transform, "Линза", new Vector3(0f, 0f, .145f),
                new Vector3(.12f, .12f, .035f), OutpostDressing.Amber);
            lens.GetComponent<Collider>().enabled = false;
            beam = lens.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.range = 9f;
            beam.spotAngle = 48f;
            beam.color = new Color(1f, .83f, .61f);
            beam.intensity = 4.2f;
            beam.enabled = false;
            var body = torch.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            lantern = torch.AddComponent<XRGrabInteractable>();
            lantern.movementType = XRBaseInteractable.MovementType.Instantaneous;
            lantern.throwOnDetach = false;
            lantern.selectEntered.AddListener(_ => TakeLantern());
            lantern.selectExited.AddListener(_ => beam.enabled = false);

            tuningNoise = gameObject.AddComponent<AudioSource>();
            tuningNoise.playOnAwake = false;
            tuningNoise.loop = true;
            tuningNoise.clip = AudioManager.ClipFor(AudioManager.Static);
            tuningNoise.spatialBlend = .85f;
            tuningNoise.minDistance = 1.1f;
            tuningNoise.maxDistance = 8f;
        }

        private bool FitLanternModel(Transform holder)
        {
            if (transmitter.LanternModel == null)
                return false;
            var model = Instantiate(transmitter.LanternModel, holder, false);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(model);
                return false;
            }
            foreach (var collider in model.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                if (OutpostDressing.Metal != null)
                {
                    var finishes = renderer.sharedMaterials;
                    for (var i = 0; i < finishes.Length; i++)
                        finishes[i] = OutpostDressing.Metal;
                    renderer.sharedMaterials = finishes;
                }
            }
            var span = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (span < .001f)
            {
                Destroy(model);
                return false;
            }
            var factor = .27f / span;
            var offset = holder.InverseTransformPoint(bounds.center);
            model.transform.localScale *= factor;
            model.transform.localPosition -= offset * factor;
            return true;
        }

        private Transform FindGate()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "GatePost_R" && Vector3.Distance(node.position, transform.position) < 70f)
                    return node;
            }
            return null;
        }

        private bool Live => FinaleEvents.Arrived && !FinaleEvents.Started &&
                             GameFlow.Instance?.Current == GameFlow.State.Playing;

        private void TakeLantern()
        {
            if (!Live || (step != Step.Lantern && step != Step.Marks))
                return;
            beam.enabled = true;
            if (step == Step.Marks)
                return;
            step = Step.Marks;
            AudioManager.PlayAt("outpost_lantern", beam.transform.position, .65f);
            Hint("Направьте фонарь на три меловые черты.", 4f);
        }

        private void SwitchLights()
        {
            if (!Live || step != Step.Lights)
                return;
            step = Step.Radio;
            powerLever.localRotation = Quaternion.Euler(28f, 0f, 0f);
            lampGroup.gameObject.SetActive(true);
            AudioManager.PlayAt("outpost_switch", powerLever.position, .8f);
            CutsceneEvents.RaiseRadioBeep("Путевые огни");
            Hint("Путевые огни включены. Настройте передатчик.", 5f);
        }

        internal void GrabTuner(IXRSelectInteractor interactor)
        {
            if (!Live)
                return;
            if (step != Step.Radio)
            {
                Hint(step == Step.Lights ? "Сначала включите путевые огни у ворот." : "Найдите фонарь у ворот.", 3f);
                return;
            }
            hand = interactor;
            previousHand = GripPosition();
            previousTwist = hand.transform.rotation;
        }

        internal void ReleaseTuner(IXRSelectInteractor interactor)
        {
            if (hand == interactor)
                hand = null;
        }

        private Vector3 GripPosition() => transmitter.GripPosition(hand);

        private void Update()
        {
            if (!Live)
            {
                if (tuningNoise != null && tuningNoise.isPlaying)
                    tuningNoise.Stop();
                return;
            }

            var camera = Camera.main;
            if (camera == null || lantern == null)
                return;
            var eye = camera.transform;
            var desktop = DesktopInput.Enabled;
            var keyboard = Keyboard.current;
            if (!routePrompt)
            {
                routePrompt = true;
                Hint(desktop ? "Найдите фонарь у ворот. E — поднять." : "Возьмите фонарь у ворот и осмотрите меловые черты.", 6f);
            }

            if (!lantern.isSelected && !desktop)
            {
                lantern.transform.SetParent(lanternRest, false);
                lantern.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            if (desktop && keyboard?.eKey.wasPressedThisFrame == true)
            {
                if (step == Step.Lantern && Vector3.Distance(eye.position, lanternRest.position) < 3f)
                    TakeLantern();
                else if (step == Step.Lights && Vector3.Distance(eye.position, powerLever.position) < 3f)
                    SwitchLights();
            }

            if (step == Step.Marks && beam.enabled)
            {
                if (desktop)
                {
                    lantern.transform.SetPositionAndRotation(eye.position + eye.right * .24f - eye.up * .21f + eye.forward * .42f, eye.rotation);
                }

                var delta = marks.position - beam.transform.position;
                var aimed = delta.sqrMagnitude < 49f && Vector3.Angle(beam.transform.forward, delta) < 23f;
                reveal = aimed ? reveal + Time.deltaTime : Mathf.Max(0f, reveal - Time.deltaTime * .75f);
                if (reveal >= .65f)
                {
                    step = Step.Lights;
                    if (desktop)
                        beam.enabled = false;
                    MemoryLook.FadeTo(.35f, .65f);
                    CancelInvoke(nameof(ClearMemory));
                    Invoke(nameof(ClearMemory), 2.15f);
                    CutsceneEvents.RaiseMemoryStarted("Gate marks");
                    Hint(desktop ? "Три черты. Мы уже были здесь. E — включить рубильник рядом." :
                        "Три черты. Мы уже были здесь. Потяните рубильник рядом.", 5f);
                }
            }

            if (step != Step.Radio)
                return;

            var desktopTuning = desktop && transmitter.PlayerNear && keyboard?.eKey.isPressed == true;
            var tuning = desktopTuning || hand != null;
            if (tuning)
            {
                if (!tuningNoise.isPlaying && tuningNoise.clip != null)
                    tuningNoise.Play();
                var movement = 0f;
                if (hand != null)
                {
                    var current = GripPosition();
                    var twist = hand.transform.rotation;
                    movement = Mathf.Min(.07f, Vector3.Distance(current, previousHand) + Quaternion.Angle(previousTwist, twist) * .0014f);
                    previousHand = current;
                    previousTwist = twist;
                }

                tuned = Mathf.Clamp01(tuned + (desktopTuning ? Time.deltaTime * .47f : movement * 2.35f));
                tuningNoise.volume = Mathf.Lerp(.55f, .06f, tuned) * AudioManager.EffectsMaster;
                tuningNoise.pitch = Mathf.Lerp(.8f, 1.12f, tuned);
                if (tuned >= 1f)
                {
                    tuningNoise.Stop();
                    AudioManager.PlayAt("outpost_lock", transmitter.Lever.position, .7f);
                    if (transmitter.Activate())
                        step = Step.Done;
                    else
                    {
                        tuned = .85f;
                        hand = null;
                        Hint("Поставьте рацию в слот передатчика.", 4f);
                    }
                }
            }
            else
            {
                if (tuningNoise.isPlaying)
                    tuningNoise.Stop();
                if (transmitter.PlayerNear && Time.time >= hintAt)
                    Hint(desktop ? "Удерживайте E для настройки частоты." : "Возьмитесь за ручку передатчика и плавно поверните её.", 3.5f);
            }
        }

        private void ClearMemory()
        {
            MemoryLook.FadeTo(0f, 1.25f);
            CutsceneEvents.RaiseMemoryEnded("Gate marks");
        }

        private void Hint(string text, float seconds)
        {
            SubtitleCard.Show(text, seconds);
            hintAt = Time.time + seconds + 1.5f;
        }
    }

    internal static class OutpostDressing
    {
        private static Material metal;
        private static Material warning;
        private static Material amber;
        private static Material chalk;

        internal static Material Metal => metal != null ? metal : metal = Make(new Color(.49f, .55f, .58f), .37f, .3f, true);
        internal static Material Warning => warning != null ? warning : warning = Make(new Color(.63f, .27f, .075f), .15f, .25f, true);
        internal static Material Amber => amber != null ? amber : amber = Make(new Color(1f, .51f, .14f), .05f, .32f, false, .65f);
        internal static Material Chalk => chalk != null ? chalk : chalk = Make(new Color(.83f, .83f, .72f), 0f, .1f, false, .12f);

        private static Material Make(Color color, float metallic, float smooth, bool textured, float emission = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                return null;
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smooth);
            if (textured)
                material.SetTexture("_BaseMap", Resources.Load<Texture2D>("Dressing/Metal032_Color"));
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            return material;
        }

        internal static GameObject Box(Transform parent, string label, Vector3 position, Vector3 scale, Material finish)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            if (finish != null)
                box.GetComponent<Renderer>().sharedMaterial = finish;
            return box;
        }
    }
}

