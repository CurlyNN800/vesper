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
            var torso = Part(PrimitiveType.Capsule, visual, "Body", new Vector3(0f, 1.15f, 0.12f), new Vector3(0.62f, 0.62f, 0.48f), Quaternion.Euler(58f, 0f, 0f), skin);
            Part(PrimitiveType.Sphere, visual, "Chest", new Vector3(0f, 1.25f, 0.42f), new Vector3(0.58f, 0.46f, 0.5f), Quaternion.identity, skin);
            Part(PrimitiveType.Sphere, visual, "Hips", new Vector3(0f, 0.98f, -0.22f), new Vector3(0.46f, 0.36f, 0.4f), Quaternion.identity, skin);
            Part(PrimitiveType.Capsule, visual, "Neck", new Vector3(0f, 1.42f, 0.66f), new Vector3(0.18f, 0.16f, 0.18f), Quaternion.Euler(60f, 0f, 0f), skin);
            var head = Part(PrimitiveType.Sphere, visual, "Head", new Vector3(0f, 1.45f, 0.86f), new Vector3(0.3f, 0.26f, 0.42f), Quaternion.Euler(-8f, 0f, 0f), skin);
            Part(PrimitiveType.Cube, visual, "Jaw", new Vector3(0f, 1.33f, 0.93f), new Vector3(0.22f, 0.06f, 0.3f), Quaternion.Euler(18f, 0f, 0f), bone);
            foreach (var x in new[] { -0.075f, 0.075f })
                Part(PrimitiveType.Sphere, visual, x < 0f ? "Eye_L" : "Eye_R", new Vector3(x, 1.5f, 1.05f), new Vector3(0.06f, 0.04f, 0.04f), Quaternion.identity, eyes)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (var i = 0; i < 5; i++)
                Part(PrimitiveType.Cube, visual, $"Spine_{i}", new Vector3(0f, 1.45f - i * 0.11f + (i == 0 ? 0.02f : 0f), 0.45f - i * 0.17f), new Vector3(0.04f, 0.14f - i * 0.015f, 0.05f), Quaternion.Euler(-30f, 0f, 0f), bone);
            foreach (var side in new[] { -1f, 1f })
            {
                var name = side < 0f ? "L" : "R";
                Part(PrimitiveType.Capsule, visual, $"UpperArm_{name}", new Vector3(side * 0.36f, 1.15f, 0.55f), new Vector3(0.14f, 0.3f, 0.14f), Quaternion.Euler(35f, 0f, side * -18f), skin);
                Part(PrimitiveType.Capsule, visual, $"Forearm_{name}", new Vector3(side * 0.44f, 0.7f, 0.78f), new Vector3(0.11f, 0.32f, 0.11f), Quaternion.Euler(-20f, 0f, side * -6f), skin);
                for (var k = 0; k < 3; k++)
                    Part(PrimitiveType.Cube, visual, $"Claw_{name}{k}", new Vector3(side * (0.4f + k * 0.04f), 0.36f, 0.86f + k * 0.02f), new Vector3(0.02f, 0.16f, 0.02f), Quaternion.Euler(25f, 0f, side * (k - 1) * 12f), bone);
                Part(PrimitiveType.Capsule, visual, $"Thigh_{name}", new Vector3(side * 0.2f, 0.72f, -0.08f), new Vector3(0.17f, 0.28f, 0.17f), Quaternion.Euler(-35f, 0f, 0f), skin);
                Part(PrimitiveType.Capsule, visual, $"Shin_{name}", new Vector3(side * 0.22f, 0.32f, -0.22f), new Vector3(0.12f, 0.26f, 0.12f), Quaternion.Euler(28f, 0f, 0f), skin);
                Part(PrimitiveType.Cube, visual, $"Foot_{name}", new Vector3(side * 0.22f, 0.04f, -0.05f), new Vector3(0.12f, 0.06f, 0.3f), Quaternion.identity, skin);
            }

            head.name = "Head";

            var mutant = root.AddComponent<Mutant>();
            mutant.Setup(torso.GetComponent<MeshRenderer>(), visual);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab.GetComponent<Mutant>();
        }
    }
}
