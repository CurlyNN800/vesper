using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vesper.Combat;
using Vesper.Graybox;
using Object = UnityEngine.Object;

namespace Vesper.EditorArt
{
    internal static class VesperPistolVisual
    {
        private const string Asset = "Assets/_GAME/Models/ServicePistol/service_pistol_1k.gltf";
        private const string Visual = "ServicePistolMesh";

        public static void BakeIntoCore()
        {
            var scene = EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"));
            var pistol = Object.FindFirstObjectByType<Pistol>(FindObjectsInactive.Include);
            if (!pistol || !pistol.Muzzle)
                throw new InvalidOperationException("Core pistol or muzzle is missing.");

            var host = pistol.Muzzle.parent;
            var old = host.Find("Model");
            if (old)
                foreach (var renderer in old.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = false;
            Attach(host, pistol.Muzzle.localPosition, .205f);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save the pistol in Core.");
        }

        public static Transform Attach(Transform host, Vector3 muzzle, float length)
        {
            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(Asset);
            if (!imported) throw new InvalidOperationException("Missing Poly Haven Service Pistol.");
            var previous = host.Find(Visual);
            if (previous) Object.DestroyImmediate(previous.gameObject);

            var model = Object.Instantiate(imported, host, false);
            model.name = Visual;
            var parts = model.GetComponentsInChildren<MeshRenderer>(true);
            var slide = parts.Single(part => part.name.EndsWith("slide_a", StringComparison.Ordinal));
            var front = parts.Single(part => part.name.EndsWith("trigger_a", StringComparison.Ordinal)).transform;
            var rear = parts.Single(part => part.name.EndsWith("hammer_a", StringComparison.Ordinal)).transform;
            foreach (var part in parts)
                part.enabled = part.name.EndsWith("_a", StringComparison.Ordinal);

            var direction = model.transform.InverseTransformDirection(front.position - rear.position);
            model.transform.localRotation = Quaternion.Euler(0, direction.x > 0 ? -90f : 90f, 0);
            var bounds = ActiveBoundsInHost(parts, host);
            model.transform.localScale *= length / bounds.size.z;
            bounds = ActiveBoundsInHost(parts, host);
            var slideCenter = host.InverseTransformPoint(slide.bounds.center);
            model.transform.localPosition += muzzle - new Vector3(slideCenter.x, slideCenter.y, bounds.max.z);
            return slide.transform;
        }

        private static Bounds ActiveBoundsInHost(MeshRenderer[] parts, Transform host)
        {
            var first = true;
            var result = new Bounds();
            foreach (var part in parts.Where(part => part.enabled))
            {
                var mesh = part.GetComponent<MeshFilter>().sharedMesh.bounds;
                var map = host.worldToLocalMatrix * part.transform.localToWorldMatrix;
                foreach (int x in new[] { -1, 1 })
                foreach (int y in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    var point = map.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, new Vector3(x, y, z)));
                    if (first) { result = new Bounds(point, Vector3.zero); first = false; }
                    else result.Encapsulate(point);
                }
            }
            return result;
        }
    }
}
