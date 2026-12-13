using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Vesper.EditorArt
{
    internal static class VesperHumanModels
    {
        private const string Root = "Assets/_GAME/Models/Humans/";

        private static GameObject Spawn(string asset, Transform parent)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + asset + ".glb");
            if (!source) throw new InvalidOperationException("Missing human model: " + asset);
            var actor = Object.Instantiate(source, parent, false);
            actor.name = asset;
            foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            foreach (var animation in actor.GetComponentsInChildren<Animation>(true))
                animation.enabled = false;
            return actor;
        }

        public static Action AttachToFigure(Transform figure, Transform hips, out Transform leftHand, out Transform rightHand,
            bool bareheaded,
            params (string joint, Transform pivot, string next, Transform end)[] links)
        {
            var original = figure.GetComponentsInChildren<MeshRenderer>(true);
            var actor = Spawn("SecurityGuard", figure);
            if (bareheaded)
                RemoveCap(actor.transform);
            var joints = actor.GetComponentsInChildren<Transform>(true).ToDictionary(joint => joint.name);
            bool swapSides = actor.transform.InverseTransformPoint(joints["UpperArm_R"].position).x > 0f;
            Transform Resolve(string name)
            {
                if (swapSides && name.EndsWith("_R", StringComparison.Ordinal))
                    return joints[name.Substring(0, name.Length - 1) + "L"];
                if (swapSides && name.EndsWith("_L", StringComparison.Ordinal))
                    return joints[name.Substring(0, name.Length - 1) + "R"];
                return joints[name];
            }
            leftHand = Resolve("Hand_R");
            rightHand = Resolve("Hand_L");
            foreach (var renderer in original) renderer.enabled = false;

            var binding = new List<(Transform joint, Transform pivot, Quaternion offset)>();
            foreach (var (name, pivot, next, end) in links)
            {
                var joint = Resolve(name);
                if (end != null)
                {
                    var sourceAxis = Resolve(next).position - joint.position;
                    var targetAxis = end.position - pivot.position;
                    joint.rotation = Quaternion.FromToRotation(sourceAxis, targetAxis) * joint.rotation;
                }
                binding.Add((joint, pivot, Quaternion.Inverse(pivot.rotation) * joint.rotation));
            }

            var modelHips = joints["Hips"];
            joints["Neck"].localPosition -= Vector3.up * .027f;
            joints["Head"].localScale = new Vector3(1.055f, .98f, 1.015f);
            var forearm = Resolve("LowerArm_R");
            var wrist = Resolve("Hand_R");
            var wristAxis = wrist.position - forearm.position;
            foreach (var renderer in original)
            {
                bool bandage = renderer.name.StartsWith("Bandage", StringComparison.Ordinal);
                bool bite = renderer.name.StartsWith("Bite", StringComparison.Ordinal);
                if (!bandage && !bite) continue;
                var part = renderer.transform;
                part.SetParent(forearm, false);
                var alignment = Quaternion.FromToRotation(Vector3.down, wristAxis.normalized);
                var position = Vector3.Lerp(forearm.position, wrist.position, bandage ? .82f : .63f);
                part.SetPositionAndRotation(position - alignment * new Vector3(0f, bandage ? -.04f : -.20f, 0f), alignment);
                part.localScale = Vector3.one * .83f;
                renderer.enabled = true;
            }
            // Camera.Render in edit mode can reuse the previous skin pose between samples.
            var surfaces = actor.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(skin => skin.enabled).Select(skin =>
                {
                    var display = new GameObject(skin.name + " posed");
                    display.transform.SetParent(skin.transform, false);
                    var mesh = new Mesh { name = skin.name + " pose" };
                    mesh.MarkDynamic();
                    display.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var material = skin.sharedMaterial;
                    if (skin.name == "GuardSurface_6" && bareheaded)
                        material = actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "GuardSurface_0").sharedMaterial;
                    display.AddComponent<MeshRenderer>().sharedMaterial = material;
                    skin.enabled = false;
                    return (skin, mesh);
                }).ToArray();
            return () =>
            {
                modelHips.position = hips.position;
                foreach (var (joint, pivot, offset) in binding)
                    joint.rotation = pivot.rotation * offset;
                foreach (var (skin, mesh) in surfaces)
                    skin.BakeMesh(mesh);
            };
        }

        internal static bool RemoveCap(Transform figure)
        {
            var changed = false;
            foreach (var renderer in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.enabled && renderer.name is "GuardSurface_7" or "GuardSurface_9")
                {
                    renderer.enabled = false;
                    changed = true;
                }
            }
            return changed;
        }

        public static void Body(Transform parent, Vector3 ground, Quaternion heading, int pose, int seed)
        {
            var body = Spawn("SecurityGuard", parent);
            body.name = $"Survivor_{seed}";
            var joints = body.GetComponentsInChildren<Transform>(true).ToDictionary(joint => joint.name);
            AimArm("UpperArm_L", "LowerArm_L", new Vector3(-.60f, -.75f, .20f));
            AimArm("UpperArm_R", "LowerArm_R", new Vector3(.43f, -.90f, -.08f));
            joints["LowerLeg_R"].Rotate(Vector3.right, 12f + seed % 17, Space.World);
            joints["Head"].Rotate(Vector3.up, -17f + seed % 36, Space.World);
            RemoveCap(body.transform);

            var attitude = pose == 1 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.Euler(-90f, 0f, 180f);
            body.transform.SetPositionAndRotation(ground + heading * Vector3.back * .92f, heading * attitude);
            float bottom = float.PositiveInfinity;
            var baked = new Mesh();
            try
            {
                foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(baked);
                    foreach (var vertex in baked.vertices)
                        bottom = Mathf.Min(bottom, skin.transform.TransformPoint(vertex).y);
                }
            }
            finally { Object.DestroyImmediate(baked); }
            if (!float.IsPositiveInfinity(bottom))
                body.transform.position += Vector3.up * (ground.y + .018f - bottom);

            void AimArm(string upper, string lower, Vector3 direction)
            {
                var arm = joints[upper];
                var current = joints[lower].position - arm.position;
                if (Vector3.Dot(current, direction) < 0f &&
                    Mathf.Sign(current.x) != Mathf.Sign(direction.x))
                    direction.x *= -1f;
                arm.rotation = Quaternion.FromToRotation(current, direction) * arm.rotation;
            }
        }
    }
}
