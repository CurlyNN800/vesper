using UnityEditor;
using UnityEngine;
using Vesper.Debugging;
using Vesper.Level;

namespace Vesper.Graybox
{
    internal static class GrayboxDraisine
    {
        public static readonly Vector3 RigAnchorLocal = new Vector3(0f, 0.68f, -0.75f);

        public static DraisineDebugMover Build(Transform parent, LevelLayout layout)
        {
            var pose = layout.Evaluate(layout.forest, 0f);
            var draisine = GrayboxKit.Frame(parent, "Draisine", pose.position, pose.Rotation);
            var t = draisine.transform;

            GrayboxKit.Box(t, "Deck", new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 0.12f, 2.4f), GrayMat.Wood);
            GrayboxKit.Box(t, "Frame_L", new Vector3(-GrayboxTrack.RailHalfGauge, 0.5f, 0f), new Vector3(0.12f, 0.15f, 2.4f), GrayMat.Metal, false);
            GrayboxKit.Box(t, "Frame_R", new Vector3(GrayboxTrack.RailHalfGauge, 0.5f, 0f), new Vector3(0.12f, 0.15f, 2.4f), GrayMat.Metal, false);

            var wheelRotation = Quaternion.Euler(0f, 0f, 90f);
            var wheel = 0;
            for (var x = -1; x <= 1; x += 2)
            for (var z = -1; z <= 1; z += 2)
                GrayboxKit.Cylinder(t, $"Wheel_{wheel++}", new Vector3(x * GrayboxTrack.RailHalfGauge, 0.3f, z * 0.8f), 0.3f, 0.08f,
                    GrayMat.Metal, false, wheelRotation);

            GrayboxKit.Box(t, "Bench", new Vector3(0f, 0.905f, -0.75f), new Vector3(1.6f, 0.45f, 0.5f), GrayMat.Wood, false);
            GrayboxKit.Cylinder(t, "Lever_Post", new Vector3(0f, 1.13f, 0.25f), 0.06f, 0.9f, GrayMat.Metal, false);
            GrayboxKit.Box(t, "Lever_Beam", new Vector3(0f, 1.6f, 0.25f), new Vector3(0.08f, 0.08f, 1.6f), GrayMat.Metal, false);
            GrayboxKit.Box(t, "Lever_Handle_F", new Vector3(0f, 1.6f, 1.05f), new Vector3(1f, 0.05f, 0.05f), GrayMat.Metal, false);
            GrayboxKit.Box(t, "Lever_Handle_B", new Vector3(0f, 1.6f, -0.55f), new Vector3(1f, 0.05f, 0.05f), GrayMat.Metal, false);

            BuildTurret(t);
            DraisineModel.Build(t);
            Vesper.EditorCombat.PistolBuilder.Build(t);

            var rigAnchor = GrayboxKit.Group(t, "RigAnchor").transform;
            rigAnchor.localPosition = RigAnchorLocal;

            var cameraGo = GrayboxKit.Group(rigAnchor, "FallbackCamera");
            cameraGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.SetActive(false);

            var seat = rigAnchor.gameObject.AddComponent<DraisineSeat>();
            var serializedSeat = new SerializedObject(seat);
            serializedSeat.FindProperty("fallbackCamera").objectReferenceValue = cameraGo;
            serializedSeat.ApplyModifiedPropertiesWithoutUndo();

            draisine.AddComponent<DraisineDismount>();

            var mover = draisine.AddComponent<DraisineDebugMover>();
            var serialized = new SerializedObject(mover);
            serialized.FindProperty("layout").objectReferenceValue = layout;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return mover;
        }

        private static void BuildTurret(Transform draisine)
        {
            var metal = GrayboxKit.Mat(GrayMat.Metal);
            var hot = Vesper.EditorEnemies.MutantPrefabBuilder.Mat("Turret_Barrel", new Color(0.22f, 0.22f, 0.24f), Color.black);
            var root = GrayboxKit.Group(draisine, "Turret").transform;
            root.localPosition = new Vector3(0.75f, 0.68f, 0.2f);
            GrayboxKit.Cylinder(root, "Post", new Vector3(0f, 0.26f, 0f), 0.05f, 0.52f, GrayMat.Metal, false);
            GrayboxKit.Cylinder(root, "Base", new Vector3(0f, 0.02f, 0f), 0.16f, 0.04f, GrayMat.Metal, false);

            var yaw = GrayboxKit.Group(root, "Yaw").transform;
            yaw.localPosition = new Vector3(0f, 0.52f, 0f);
            GrayboxKit.Box(yaw, "Fork", new Vector3(0f, 0.04f, 0f), new Vector3(0.22f, 0.06f, 0.1f), GrayMat.Metal, false);
            var pitch = GrayboxKit.Group(yaw, "Pitch").transform;
            pitch.localPosition = new Vector3(0f, 0.1f, 0f);
            GrayboxKit.Box(pitch, "Receiver", new Vector3(0f, 0f, 0.02f), new Vector3(0.15f, 0.17f, 0.48f), GrayMat.Metal, false);
            GrayboxKit.Box(pitch, "Ammo_Box", new Vector3(-0.13f, -0.04f, 0.05f), new Vector3(0.1f, 0.14f, 0.2f), GrayMat.Wood, false);
            GrayboxKit.Box(pitch, "Shield", new Vector3(0f, 0.08f, 0.32f), new Vector3(0.5f, 0.32f, 0.02f), GrayMat.Metal, false);
            var barrel = GrayboxKit.Cylinder(pitch, "Barrel", new Vector3(0f, 0.01f, 0.72f), 0.03f, 0.9f, GrayMat.Metal, false, Quaternion.Euler(90f, 0f, 0f));
            barrel.GetComponent<MeshRenderer>().sharedMaterial = hot;
            GrayboxKit.Cylinder(pitch, "Jacket", new Vector3(0f, 0.01f, 0.45f), 0.045f, 0.3f, GrayMat.Metal, false, Quaternion.Euler(90f, 0f, 0f));
            var muzzle = GrayboxKit.Group(pitch, "Muzzle").transform;
            muzzle.localPosition = new Vector3(0f, 0.01f, 1.2f);
            GrayboxKit.Box(pitch, "Grip_Bar", new Vector3(0f, -0.05f, -0.34f), new Vector3(0.38f, 0.03f, 0.03f), GrayMat.Metal, false);
            GrayboxKit.Box(pitch, "Grip_Arm", new Vector3(0f, -0.04f, -0.25f), new Vector3(0.03f, 0.03f, 0.2f), GrayMat.Metal, false);

            Transform Handle(string name, float x)
            {
                var handle = GrayboxKit.Group(pitch, name).transform;
                handle.localPosition = new Vector3(x, -0.05f, -0.36f);
                GrayboxKit.Cylinder(handle, "Grip", new Vector3(0f, -0.06f, 0f), 0.025f, 0.13f, GrayMat.Wood, false);
                handle.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.09f, 0.18f, 0.09f);
                var interactable = handle.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
                interactable.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Single;
                handle.gameObject.AddComponent<Vesper.Turret.TurretHandle>();
                return handle;
            }

            var left = Handle("Handle_L", -0.17f);
            var right = Handle("Handle_R", 0.17f);

            var flashGo = GrayboxKit.Group(muzzle, "Flash");
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.range = 7f;
            flash.intensity = 4f;
            flash.color = new Color(1f, 0.75f, 0.45f);
            flash.shadows = LightShadows.None;

            var tracerGo = GrayboxKit.Group(root, "Tracer");
            var tracer = tracerGo.AddComponent<LineRenderer>();
            tracer.useWorldSpace = true;
            tracer.positionCount = 2;
            tracer.startWidth = 0.025f;
            tracer.endWidth = 0.01f;
            tracer.sharedMaterial = GrayboxKit.Mat(GrayMat.Lamp);
            tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracer.enabled = false;

            var turret = root.gameObject.AddComponent<Vesper.Turret.DraisineTurret>();
            turret.Setup(draisine, yaw, pitch, muzzle, left, right, barrel.GetComponent<MeshRenderer>(), flash, tracer);
        }
    }
}
