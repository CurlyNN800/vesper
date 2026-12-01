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
    }
}
