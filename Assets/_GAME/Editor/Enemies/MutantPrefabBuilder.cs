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

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var torso = Part(PrimitiveType.Capsule, visual, "Body", new Vector3(0f, 0.95f, 0f), new Vector3(0.7f, 0.95f, 0.6f), Quaternion.identity, skin);
            Part(PrimitiveType.Sphere, visual, "Head", new Vector3(0f, 1.72f, 0.12f), new Vector3(0.36f, 0.34f, 0.4f), Quaternion.identity, skin);
            foreach (var x in new[] { -0.09f, 0.09f })
                Part(PrimitiveType.Sphere, visual, x < 0f ? "Eye_L" : "Eye_R", new Vector3(x, 1.76f, 0.3f), Vector3.one * 0.07f, Quaternion.identity, eyes)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (var x in new[] { -0.42f, 0.42f })
                Part(PrimitiveType.Capsule, visual, x < 0f ? "Arm_L" : "Arm_R", new Vector3(x, 1.15f, 0.3f), new Vector3(0.16f, 0.45f, 0.16f), Quaternion.Euler(70f, 0f, x < 0f ? 10f : -10f), skin);

            var mutant = root.AddComponent<Mutant>();
            mutant.Setup(torso.GetComponent<MeshRenderer>(), visual);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab.GetComponent<Mutant>();
        }
    }
}
