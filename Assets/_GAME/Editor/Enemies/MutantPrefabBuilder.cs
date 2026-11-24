using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Vesper.Enemies;
using Vesper.Graybox;

namespace Vesper.EditorEnemies
{
    internal static class MutantPrefabBuilder
    {
        public const string PrefabFolder = "Assets/_GAME/Prefabs";
        public const string MaterialFolder = "Assets/_GAME/Materials/Enemies";
        public const string PrefabPath = PrefabFolder + "/Mutant_Placeholder.prefab";

        [MenuItem("Vesper/Enemies/Build Mutant Prefab", priority = 70)]
        private static void BuildMenu() => Selection.activeObject = Build();

        public static Material Mat(string name, Color color, Color emission)
        {
            GrayboxKit.EnsureFolder(MaterialFolder);
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.35f);
            material.enableInstancing = true;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        private static Transform Bone(Transform parent, string name, Vector3 position)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent, false);
            bone.localPosition = position;
            return bone;
        }

        private static GameObject Limb(Transform parent, string name, Vector3 from, Vector3 to, float thickness, Material material, float widen = 1f)
        {
            var delta = to - from;
            var length = delta.magnitude + thickness * 0.5f;
            return Part(PrimitiveType.Capsule, parent, name, (from + to) * 0.5f, new Vector3(thickness * widen, length * 0.5f, thickness), Quaternion.FromToRotation(Vector3.up, delta.normalized), material);
        }

        public static Mutant Build()
        {
            GrayboxKit.EnsureFolder(PrefabFolder);
            var skin = Mat("Mutant_Skin", new Color(0.32f, 0.16f, 0.13f), Color.black);
            var eyes = Mat("Mutant_Eyes", new Color(0.4f, 0.02f, 0.02f), new Color(4f, 0.25f, 0.1f));

            var root = new GameObject("Mutant_Placeholder");
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.95f, 0f);
            capsule.height = 1.9f;
            capsule.radius = 0.35f;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;

            var bone = Mat("Mutant_Bone", new Color(0.55f, 0.5f, 0.42f), Color.black);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var hips = Bone(visual, "HipsBone", new Vector3(0f, 0.98f, -0.18f));
            Part(PrimitiveType.Sphere, hips, "Hips", Vector3.zero, new Vector3(0.44f, 0.36f, 0.4f), Quaternion.identity, skin);

            var spine = Bone(hips, "SpineBone", new Vector3(0f, 0.06f, 0.06f));
            var torso = Limb(spine, "Body", Vector3.zero, new Vector3(0f, 0.3f, 0.52f), 0.5f, skin, 1.25f);
            Part(PrimitiveType.Sphere, spine, "Chest", new Vector3(0f, 0.24f, 0.48f), new Vector3(0.6f, 0.48f, 0.5f), Quaternion.identity, skin);
            Part(PrimitiveType.Sphere, spine, "Belly", new Vector3(0f, 0.04f, 0.24f), new Vector3(0.42f, 0.34f, 0.44f), Quaternion.identity, skin);
            for (var i = 0; i < 6; i++)
                Part(PrimitiveType.Cube, spine, $"Spine_{i}", new Vector3(0f, 0.5f - i * 0.075f, 0.42f - i * 0.11f), new Vector3(0.035f, 0.17f - i * 0.016f, 0.05f), Quaternion.Euler(-34f, 0f, 0f), bone);
            foreach (var side in new[] { -1f, 1f })
            {
                for (var i = 0; i < 4; i++)
                    Part(PrimitiveType.Capsule, spine, $"Rib_{(side < 0f ? "L" : "R")}{i}", new Vector3(side * 0.24f, 0.2f - i * 0.05f, 0.52f - i * 0.1f), new Vector3(0.03f, 0.13f, 0.03f), Quaternion.Euler(35f, 0f, side * 28f), bone);
            }

            var neck = Bone(spine, "NeckBone", new Vector3(0f, 0.36f, 0.66f));
            Limb(neck, "Neck", new Vector3(0f, -0.06f, -0.06f), new Vector3(0f, 0.08f, 0.18f), 0.18f, skin);
            var head = Bone(neck, "HeadBone", new Vector3(0f, 0.09f, 0.2f));
            Part(PrimitiveType.Sphere, head, "Head", new Vector3(0f, 0.02f, 0.08f), new Vector3(0.28f, 0.26f, 0.4f), Quaternion.Euler(-8f, 0f, 0f), skin);
            Part(PrimitiveType.Cube, head, "Brow", new Vector3(0f, 0.1f, 0.22f), new Vector3(0.24f, 0.05f, 0.08f), Quaternion.Euler(18f, 0f, 0f), skin);
            for (var i = 0; i < 5; i++)
                Part(PrimitiveType.Cube, head, $"Tooth_{i}", new Vector3((i - 2) * 0.04f, -0.07f, 0.24f), new Vector3(0.015f, 0.06f, 0.015f), Quaternion.Euler(10f, 0f, 0f), bone);
            var jaw = Bone(head, "JawBone", new Vector3(0f, -0.06f, 0.02f));
            Part(PrimitiveType.Cube, jaw, "Jaw", new Vector3(0f, -0.05f, 0.14f), new Vector3(0.19f, 0.05f, 0.28f), Quaternion.Euler(12f, 0f, 0f), bone);
            foreach (var x in new[] { -0.075f, 0.075f })
                Part(PrimitiveType.Sphere, head, x < 0f ? "Eye_L" : "Eye_R", new Vector3(x, 0.06f, 0.25f), new Vector3(0.055f, 0.04f, 0.04f), Quaternion.identity, eyes)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var arms = new MutantRig.Limb[2];
            var legs = new MutantRig.Limb[2];
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                var name = i == 0 ? "L" : "R";
                var shoulder = Bone(spine, $"Shoulder_{name}", new Vector3(side * 0.32f, 0.3f, 0.52f));
                Part(PrimitiveType.Sphere, shoulder, $"ShoulderBall_{name}", Vector3.zero, Vector3.one * 0.2f, Quaternion.identity, skin);
                var elbowAt = new Vector3(side * 0.12f, -0.42f, 0.02f);
                Limb(shoulder, $"UpperArm_{name}", Vector3.zero, elbowAt, 0.14f, skin);
                var elbow = Bone(shoulder, $"Elbow_{name}", elbowAt);
                var wristAt = new Vector3(side * -0.02f, -0.4f, 0.22f);
                Limb(elbow, $"Forearm_{name}", Vector3.zero, wristAt, 0.11f, skin);
                var wrist = Bone(elbow, $"Wrist_{name}", wristAt);
                Part(PrimitiveType.Sphere, wrist, $"Palm_{name}", new Vector3(0f, -0.03f, 0.02f), new Vector3(0.12f, 0.12f, 0.08f), Quaternion.identity, skin);
                for (var k = 0; k < 4; k++)
                    Part(PrimitiveType.Cube, wrist, $"Claw_{name}{k}", new Vector3((k - 1.5f) * 0.035f, -0.14f, 0.05f), new Vector3(0.018f, 0.16f, 0.018f), Quaternion.Euler(-28f, 0f, (k - 1.5f) * 9f), bone);
                arms[i] = new MutantRig.Limb { upper = shoulder, lower = elbow, end = wrist };

                var hip = Bone(hips, $"Hip_{name}", new Vector3(side * 0.17f, -0.04f, 0.02f));
                var kneeAt = new Vector3(side * 0.03f, -0.43f, 0.2f);
                Limb(hip, $"Thigh_{name}", Vector3.zero, kneeAt, 0.18f, skin);
                var knee = Bone(hip, $"Knee_{name}", kneeAt);
                var ankleAt = new Vector3(0f, -0.4f, -0.2f);
                Limb(knee, $"Shin_{name}", Vector3.zero, ankleAt, 0.12f, skin);
                var ankle = Bone(knee, $"Ankle_{name}", ankleAt);
                Part(PrimitiveType.Cube, ankle, $"Foot_{name}", new Vector3(0f, -0.06f, 0.1f), new Vector3(0.12f, 0.07f, 0.3f), Quaternion.identity, skin);
                legs[i] = new MutantRig.Limb { upper = hip, lower = knee, end = ankle };
            }

            root.AddComponent<MutantRig>().Setup(hips, spine, neck, head, jaw, arms[0], arms[1], legs[0], legs[1]);
            root.AddComponent<MutantAudio>();
            var mutant = root.AddComponent<Mutant>();
            mutant.Setup(torso.GetComponent<MeshRenderer>(), visual);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab.GetComponent<Mutant>();
        }
    }
}
