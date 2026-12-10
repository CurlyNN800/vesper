using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.Combat;
using Vesper.Detail;
using Vesper.Graybox;
using Vesper.Turret;

namespace Vesper.EditorCombat
{
    internal static class PistolBuilder
    {
        public const string HolsterName = "Holster";
        public const string PistolName = "Pistol";
        public const string MuzzleName = Pistol.MuzzleName;
        private const string ShotClipPath = "Assets/_GAME/Resources/Audio/gunshot.wav";

        public static readonly Vector3 HolsterLocal = new Vector3(0f, 1.35f, -0.28f);
        public static readonly Vector3 HolsterEuler = new Vector3(80f, 0f, 0f);
        private static readonly Vector3 MuzzleLocal = new Vector3(0f, 0.012f, 0.118f);

        [MenuItem("Vesper/Build/Pistol and Holster", priority = 120)]
        private static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                RebuildInCore();
        }

        public static bool RebuildInCore()
        {
            var scene = EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            var mover = Object.FindFirstObjectByType<Vesper.Debugging.DraisineDebugMover>(FindObjectsInactive.Include);
            if (mover == null)
            {
                Debug.LogError("[Pistol] В Core нет дрезины.");
                return false;
            }

            var ok = Build(mover.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene) && ok;
        }

        public static bool Build(Transform draisine)
        {
            for (var i = draisine.childCount - 1; i >= 0; i--)
            {
                if (draisine.GetChild(i).name == HolsterName)
                    Object.DestroyImmediate(draisine.GetChild(i).gameObject);
            }

            var oldSelector = draisine.GetComponent<WeaponSelector>();
            if (oldSelector != null)
                Object.DestroyImmediate(oldSelector);

            var holster = GrayboxKit.Group(draisine, HolsterName).transform;
            holster.localPosition = HolsterLocal;
            holster.localRotation = Quaternion.Euler(HolsterEuler);
            BuildHolsterModel(draisine, holster);

            var slot = GrayboxKit.Group(holster, "Slot").transform;
            var pistolGo = GrayboxKit.Group(slot, PistolName);
            var pistolRoot = pistolGo.transform;
            Emit(pistolRoot, "Model", PistolMesh(), true);

            var muzzle = GrayboxKit.Group(pistolRoot, MuzzleName).transform;
            muzzle.localPosition = MuzzleLocal;
            var flash = GrayboxKit.PointLight(muzzle, "Flash", muzzle.position, 4f, 3f, new Color(1f, 0.75f, 0.45f));
            flash.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            flash.enabled = false;
            var flashGlow = GrayboxKit.Halo(muzzle, "Flash_Glow", muzzle.position, GrayboxKit.GlowMat("PistolFlash", new Color(3f, 1.7f, 0.7f), 0.14f, 0.9f), 0.14f);
            flashGlow.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            flashGlow.enabled = false;
            var impactGlow = GrayboxKit.Halo(pistolRoot, "Impact", muzzle.position, GrayboxKit.GlowMat("PistolImpact", new Color(2.2f, 1.3f, 0.6f), 0.16f, 0.85f), 0.16f);
            impactGlow.enabled = false;
            var attach = GrayboxKit.Group(pistolRoot, "Attach").transform;
            attach.localPosition = new Vector3(0f, -0.045f, -0.055f);
            attach.localRotation = Quaternion.Euler(-15f, 0f, 0f);

            var body = pistolGo.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;

            var slide = pistolGo.AddComponent<BoxCollider>();
            slide.center = new Vector3(0f, 0.01f, 0.03f);
            slide.size = new Vector3(0.032f, 0.045f, 0.19f);
            var grip = pistolGo.AddComponent<BoxCollider>();
            grip.center = new Vector3(0f, -0.05f, -0.055f);
            grip.size = new Vector3(0.034f, 0.1f, 0.05f);

            var grab = pistolGo.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = false;
            grab.attachTransform = attach;
            grab.selectMode = InteractableSelectMode.Single;
            grab.retainTransformParent = true;

            var source = pistolGo.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 40f;
            source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ShotClipPath);
            if (source.clip == null)
                Debug.LogWarning($"[Pistol] Нет звука выстрела {ShotClipPath}");

            var pistol = pistolGo.AddComponent<Pistol>();
            pistol.Setup(muzzle, flash, flashGlow, impactGlow);
            pistolRoot.localPosition = Vector3.zero;
            pistolRoot.localRotation = Quaternion.identity;

            var selector = draisine.gameObject.AddComponent<WeaponSelector>();
            selector.Setup(pistol, grab, slot);

            var turrets = draisine.GetComponentsInChildren<DraisineTurret>(true).Length;
            var ok = source.clip != null && selector != null && muzzle.parent == pistolRoot && pistol.Muzzle == muzzle && grab.interactionLayers.value != 0;
            Debug.Log($"[Pistol] Пистолет в кобуре {holster.localPosition:F2}, ствол {MuzzleName} {muzzle.localPosition:F3}, звук {(source.clip != null ? source.clip.name : "нет")}, " +
                      $"переключатель турели ({turrets})/пистолет на {draisine.name}: {(ok ? "готово" : "с ошибками")}");
            return ok;
        }

        private static void Emit(Transform parent, string name, DetailMesh mesh, bool shadows)
        {
            var go = DetailKit.Emit(parent, name, mesh, shadows);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private static DetailMesh PistolMesh()
        {
            var m = new DetailMesh(Vector3.zero);
            var r = Quaternion.identity;
            m.Box(DetailMat.Metal, new Vector3(0f, 0.017f, 0.03f), r, new Vector3(0.026f, 0.024f, 0.18f));
            m.Box(DetailMat.Metal, new Vector3(0f, 0.031f, 0.03f), r, new Vector3(0.02f, 0.006f, 0.17f));
            for (var i = 0; i < 6; i++)
                m.Box(DetailMat.Rust, new Vector3(0f, 0.018f, -0.045f + i * 0.006f), r, new Vector3(0.0275f, 0.018f, 0.0025f));
            m.Box(DetailMat.Metal, new Vector3(0.0135f, 0.02f, 0.035f), r, new Vector3(0.002f, 0.009f, 0.022f));
            m.Box(DetailMat.Rust, new Vector3(0f, 0.037f, 0.112f), r, new Vector3(0.004f, 0.006f, 0.004f));
            m.Box(DetailMat.Rust, new Vector3(-0.005f, 0.037f, -0.054f), r, new Vector3(0.004f, 0.006f, 0.005f));
            m.Box(DetailMat.Rust, new Vector3(0.005f, 0.037f, -0.054f), r, new Vector3(0.004f, 0.006f, 0.005f));
            m.Cylinder(DetailMat.Metal, new Vector3(0f, 0.012f, 0.1f), new Vector3(0f, 0.012f, 0.121f), 0.0075f, 0.0075f, 8);
            m.Cylinder(DetailMat.Cable, new Vector3(0f, 0.012f, 0.1205f), new Vector3(0f, 0.012f, 0.1212f), 0.0045f, 0.0045f, 8);

            m.Box(DetailMat.DarkPaint, new Vector3(0f, -0.002f, 0.035f), r, new Vector3(0.024f, 0.016f, 0.15f));
            m.Box(DetailMat.DarkPaint, new Vector3(0f, -0.011f, 0.086f), r, new Vector3(0.018f, 0.006f, 0.04f));

            var gripRotation = Quaternion.Euler(-16f, 0f, 0f);
            m.Box(DetailMat.DarkPaint, new Vector3(0f, -0.052f, -0.052f), gripRotation, new Vector3(0.026f, 0.095f, 0.036f));
            m.Box(DetailMat.Wood, new Vector3(0.0138f, -0.05f, -0.052f), gripRotation, new Vector3(0.002f, 0.078f, 0.03f));
            m.Box(DetailMat.Wood, new Vector3(-0.0138f, -0.05f, -0.052f), gripRotation, new Vector3(0.002f, 0.078f, 0.03f));
            for (var i = 0; i < 5; i++)
            {
                var y = -0.022f - i * 0.013f;
                var z = -0.045f - i * 0.0037f;
                m.Box(DetailMat.Cable, new Vector3(0f, y, z - 0.0185f), gripRotation, new Vector3(0.022f, 0.003f, 0.002f));
            }

            m.Box(DetailMat.Metal, new Vector3(0f, -0.1f, -0.067f), gripRotation, new Vector3(0.024f, 0.008f, 0.04f));
            m.Box(DetailMat.Rust, new Vector3(0f, -0.105f, -0.066f), gripRotation, new Vector3(0.012f, 0.004f, 0.008f));

            m.Box(DetailMat.DarkPaint, new Vector3(0f, -0.024f, 0.028f), r, new Vector3(0.016f, 0.003f, 0.05f));
            m.Box(DetailMat.DarkPaint, new Vector3(0f, -0.016f, 0.052f), Quaternion.Euler(30f, 0f, 0f), new Vector3(0.016f, 0.017f, 0.003f));
            m.Box(DetailMat.Metal, new Vector3(0f, -0.016f, 0.012f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.006f, 0.016f, 0.004f));

            m.Box(DetailMat.Metal, new Vector3(0f, 0.027f, -0.064f), Quaternion.Euler(-35f, 0f, 0f), new Vector3(0.008f, 0.014f, 0.006f));
            m.Box(DetailMat.Metal, new Vector3(-0.0135f, -0.006f, -0.03f), r, new Vector3(0.003f, 0.008f, 0.012f));
            return m;
        }

        private static void BuildHolsterModel(Transform draisine, Transform holster)
        {
            var m = new DetailMesh(Vector3.zero);
            var r = Quaternion.identity;
            m.Box(DetailMat.Fabric, new Vector3(0f, 0.004f, 0.045f), r, new Vector3(0.044f, 0.052f, 0.2f));
            m.Box(DetailMat.Fabric, new Vector3(0f, 0.004f, -0.06f), r, new Vector3(0.05f, 0.06f, 0.012f));
            m.Box(DetailMat.Cable, new Vector3(0f, 0.004f, 0.148f), r, new Vector3(0.036f, 0.04f, 0.008f));
            m.Box(DetailMat.Rust, new Vector3(0f, 0.035f, -0.02f), r, new Vector3(0.05f, 0.006f, 0.02f));
            m.Box(DetailMat.Rust, new Vector3(0f, 0.035f, 0.08f), r, new Vector3(0.05f, 0.006f, 0.02f));
            m.Box(DetailMat.Fabric, new Vector3(0.026f, 0.02f, -0.07f), Quaternion.Euler(0f, 0f, 20f), new Vector3(0.004f, 0.05f, 0.016f));
            var go = DetailKit.Emit(holster, "Holster_Model", m, true);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            var bracket = new DetailMesh(Vector3.zero);
            var top = HolsterLocal + Quaternion.Euler(HolsterEuler) * new Vector3(0f, 0.035f, 0.03f);
            var foot = new Vector3(HolsterLocal.x, 0.68f, top.z + 0.03f);
            bracket.Cylinder(DetailMat.Rust, foot, top, 0.012f, 0.012f, 6);
            bracket.Box(DetailMat.Rust, foot, r, new Vector3(0.07f, 0.008f, 0.07f));
            var stand = DetailKit.Emit(draisine, "Holster_Bracket", bracket, true);
            stand.transform.localPosition = Vector3.zero;
            stand.transform.localRotation = Quaternion.identity;
            stand.transform.SetParent(holster, true);
        }
    }
}
