using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Vesper.Detail;

namespace Vesper.Graybox
{
    internal static class DraisineModel
    {
        private const float DeckTop = 0.68f;
        private const float AxleY = 0.3f;
        private const float AxleZ = 0.8f;
        private const float WheelRadius = 0.3f;
        private const string BodyPath = "Assets/_GAME/Models/Draisine/Draisine_Body.obj";
        private const string LeverPath = "Assets/_GAME/Models/Draisine/Draisine_Lever.obj";
        private const float SmoothingAngle = 50f;
        public static readonly Vector3 LeverPivot = new Vector3(0f, 1.42f, 0.62f);
        public const float LeverHalfLength = 0.875f;
        public const float LeverHalfWidth = 0.575f;
        public static readonly Vector3 BrakeLeverPivot = new Vector3(-0.45f, 1.13f, -0.9f);
        public const float BrakeHandleHeight = 0.32f;
        public const string BrakeLeverName = "BrakeLever";
        public const string TurretRightName = "Turret_R";
        public const string TurretLeftName = "Turret_L";
        public static readonly Vector3 TurretMountRight = new Vector3(0.6f, DeckTop, -0.42f);
        public const float TurretMountYaw = 60f;
        public const float TurretYawHeight = 0.59f;
        public const float TurretPitchHeight = 0.1f;
        public static readonly Vector3 TurretHandleLocal = new Vector3(0.12f, -0.05f, -0.28f);
        public static readonly Vector2 TurretYawLimitsRight = new Vector2(-55f, 95f);
        public static readonly Vector3 SeatEyeLocal = GrayboxDraisine.RigAnchorLocal + Vector3.up * 1.15f;
        public static readonly Vector3 ChestLocal = SeatEyeLocal + new Vector3(0f, -0.38f, 0.08f);

        private static readonly Dictionary<string, DetailMat> ImportedMaterials = new Dictionary<string, DetailMat>
        {
            { "Rust", DetailMat.Rust },
            { "RustDark", DetailMat.Rust },
            { "RustStain", DetailMat.Rust },
            { "Metal", DetailMat.Metal },
            { "Steel", DetailMat.Metal },
            { "Wood", DetailMat.Wood },
            { "WoodDark", DetailMat.Wood },
            { "Olive", DetailMat.DarkPaint },
            { "DarkPaint", DetailMat.DarkPaint },
            { "Glass", DetailMat.LampGlow },
            { "Blood", DetailMat.Blood },
            { "BloodDry", DetailMat.Blood },
            { "Chalk", DetailMat.Chalk },
            { "Red", DetailMat.RedPaint },
            { "Canvas", DetailMat.Fabric },
            { "Rope", DetailMat.Fabric },
            { "Rubber", DetailMat.Cable },
            { "Tape", DetailMat.Cable }
        };

        public static void Build(Transform draisine)
        {
            foreach (var renderer in draisine.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.transform.parent == draisine && renderer.name is "Deck" or "Frame_L" or "Frame_R" or "Bench" or "Lever_Post" or "Lever_Beam" or "Lever_Handle_F" or "Lever_Handle_B"
                    || renderer.name.StartsWith("Wheel_"))
                    renderer.enabled = false;
            }

            var body = new DetailMesh(Vector3.zero);
            var lever = new DetailMesh(Vector3.zero);
            var imported = Import(BodyPath, body) && Import(LeverPath, lever);
            if (!imported)
            {
                Debug.LogWarning($"[Draisine] Не найдены {BodyPath} и {LeverPath}: собрана процедурная модель.");
                var random = new System.Random(77);
                body = new DetailMesh(Vector3.zero);
                BuildFrame(body);
                BuildWheels(body);
                BuildDeck(body, random);
                BuildTower(body);
                BuildBench(body);
                BuildBrake(body);
                BuildExtras(body, random);
                lever = new DetailMesh(Vector3.zero);
                BuildLever(lever);
            }

            Emit(draisine, "Model", body, true);

            var mount = GrayboxKit.Group(draisine, "LanternMount").transform;
            mount.localPosition = new Vector3(-0.86f, 1.32f, -0.5f);
            if (!imported)
            {
                var bracket = new DetailMesh(Vector3.zero);
                bracket.Cylinder(DetailMat.Rust, new Vector3(-0.9f, DeckTop, -0.5f), new Vector3(-0.9f, 1.22f, -0.5f), 0.02f, 0.02f, 6);
                bracket.Cylinder(DetailMat.Rust, new Vector3(-0.9f, 1.22f, -0.5f), new Vector3(-0.86f, 1.22f, -0.5f), 0.015f, 0.015f, 5);
                bracket.Cylinder(DetailMat.Metal, new Vector3(-0.86f, 1.2f, -0.5f), new Vector3(-0.86f, 1.24f, -0.5f), 0.07f, 0.07f, 10);
                bracket.Cylinder(DetailMat.Metal, new Vector3(-0.86f, 1.24f, -0.5f), new Vector3(-0.86f, 1.3f, -0.5f), 0.075f, 0.075f, 10, false);
                Emit(draisine, "LanternBracket", bracket, true);
            }

            var leverRoot = GrayboxKit.Group(draisine, "Lever").transform;
            leverRoot.localPosition = LeverPivot;
            Emit(leverRoot, "Lever_Model", lever, true);
            SetupLever(leverRoot);
            BuildBrakeLever(draisine);
            BuildTurrets(draisine);
            BuildColliders(draisine);

            foreach (var renderer in draisine.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    foreach (var type in new[] { GrayMat.Metal, GrayMat.Wood })
                    {
                        if (materials[i] == GrayboxKit.Mat(type) && DetailMaterials.Textured(type) != null)
                        {
                            materials[i] = DetailMaterials.Textured(type);
                            changed = true;
                        }
                    }
                }

                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        public const string CollidersName = "Colliders";

        private static void SetupLever(Transform lever)
        {
            var box = lever.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(1.1f, 0.12f, 1.7f);
            var interactable = lever.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            interactable.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Single;
            var pump = lever.gameObject.AddComponent<Vesper.Level.LeverPump>();
            var serialized = new SerializedObject(pump);
            serialized.FindProperty("pivot").objectReferenceValue = lever;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBrakeLever(Transform draisine)
        {
            var root = GrayboxKit.Group(draisine, BrakeLeverName).transform;
            root.localPosition = BrakeLeverPivot;
            GrayboxKit.Cylinder(root, "Base", new Vector3(0f, 0.01f, 0f), 0.04f, 0.02f, GrayMat.Metal, false);
            GrayboxKit.Cylinder(root, "Shaft", new Vector3(0f, BrakeHandleHeight * 0.5f, 0f), 0.018f, BrakeHandleHeight, GrayMat.Metal, false);
            GrayboxKit.Cylinder(root, "Handle", new Vector3(0f, BrakeHandleHeight + 0.01f, 0f), 0.025f, 0.14f, GrayMat.Wood, false, Quaternion.Euler(0f, 0f, 90f));
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, BrakeHandleHeight, 0f);
            box.size = new Vector3(0.16f, 0.14f, 0.1f);
            var interactable = root.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            interactable.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Single;
            var brake = root.gameObject.AddComponent<Vesper.Level.BrakeLever>();
            var serialized = new SerializedObject(brake);
            serialized.FindProperty("pivot").objectReferenceValue = root;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static Vector3 TurretMount(float side) => new Vector3(TurretMountRight.x * side, TurretMountRight.y, TurretMountRight.z);

        public static Vector3 TurretHandleRest(float side, float handle)
        {
            var pitch = TurretMount(side) + Vector3.up * (TurretYawHeight + TurretPitchHeight);
            var local = new Vector3(TurretHandleLocal.x * handle, TurretHandleLocal.y, TurretHandleLocal.z);
            return pitch + Quaternion.Euler(0f, TurretMountYaw * side, 0f) * local;
        }

        public static void BuildTurrets(Transform draisine)
        {
            foreach (var name in new[] { "Turret", TurretRightName, TurretLeftName })
            {
                for (var i = draisine.childCount - 1; i >= 0; i--)
                {
                    if (draisine.GetChild(i).name == name)
                        Object.DestroyImmediate(draisine.GetChild(i).gameObject);
                }
            }

            BuildTurret(draisine, 1f);
            BuildTurret(draisine, -1f);
        }

        private static void BuildTurret(Transform draisine, float side)
        {
            var hot = Vesper.EditorEnemies.MutantPrefabBuilder.Mat("Turret_Barrel", new Color(0.22f, 0.22f, 0.24f), Color.black);
            var root = GrayboxKit.Group(draisine, side > 0f ? TurretRightName : TurretLeftName).transform;
            root.localPosition = TurretMount(side);
            root.localRotation = Quaternion.Euler(0f, TurretMountYaw * side, 0f);
            GrayboxKit.Cylinder(root, "Post", new Vector3(0f, TurretYawHeight * 0.5f, 0f), 0.04f, TurretYawHeight, GrayMat.Metal, false);
            GrayboxKit.Cylinder(root, "Base", new Vector3(0f, 0.02f, 0f), 0.14f, 0.04f, GrayMat.Metal, false);

            var yaw = GrayboxKit.Group(root, "Yaw").transform;
            yaw.localPosition = new Vector3(0f, TurretYawHeight, 0f);
            GrayboxKit.Box(yaw, "Fork", new Vector3(0f, 0.04f, 0f), new Vector3(0.2f, 0.06f, 0.1f), GrayMat.Metal, false);
            var pitch = GrayboxKit.Group(yaw, "Pitch").transform;
            pitch.localPosition = new Vector3(0f, TurretPitchHeight, 0f);
            GrayboxKit.Box(pitch, "Receiver", new Vector3(0f, 0f, 0.02f), new Vector3(0.14f, 0.16f, 0.44f), GrayMat.Metal, false);
            GrayboxKit.Box(pitch, "Ammo_Box", new Vector3(-0.12f * side, -0.04f, 0.05f), new Vector3(0.09f, 0.13f, 0.18f), GrayMat.Wood, false);
            GrayboxKit.Box(pitch, "Shield", new Vector3(0f, 0.08f, 0.3f), new Vector3(0.28f, 0.28f, 0.02f), GrayMat.Metal, false);
            var barrel = GrayboxKit.Cylinder(pitch, "Barrel", new Vector3(0f, 0.01f, 0.69f), 0.03f, 0.9f, GrayMat.Metal, false, Quaternion.Euler(90f, 0f, 0f));
            barrel.GetComponent<MeshRenderer>().sharedMaterial = hot;
            GrayboxKit.Cylinder(pitch, "Jacket", new Vector3(0f, 0.01f, 0.42f), 0.045f, 0.3f, GrayMat.Metal, false, Quaternion.Euler(90f, 0f, 0f));
            var muzzle = GrayboxKit.Group(pitch, "Muzzle").transform;
            muzzle.localPosition = new Vector3(0f, 0.01f, 1.17f);
            var gripZ = TurretHandleLocal.z;
            GrayboxKit.Box(pitch, "Grip_Bar", new Vector3(0f, TurretHandleLocal.y, gripZ + 0.01f), new Vector3(TurretHandleLocal.x * 2f + 0.05f, 0.03f, 0.03f), GrayMat.Metal, false);
            GrayboxKit.Box(pitch, "Grip_Arm", new Vector3(0f, -0.04f, (gripZ - 0.2f) * 0.5f), new Vector3(0.03f, 0.03f, -0.2f - gripZ), GrayMat.Metal, false);

            Transform Handle(string name, float x)
            {
                var handle = GrayboxKit.Group(pitch, name).transform;
                handle.localPosition = new Vector3(x, TurretHandleLocal.y, gripZ);
                GrayboxKit.Cylinder(handle, "Grip", new Vector3(0f, -0.06f, 0f), 0.025f, 0.13f, GrayMat.Wood, false);
                var collider = handle.gameObject.AddComponent<BoxCollider>();
                collider.center = new Vector3(0f, -0.05f, 0f);
                collider.size = new Vector3(0.09f, 0.18f, 0.09f);
                var interactable = handle.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
                interactable.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Single;
                handle.gameObject.AddComponent<Vesper.Turret.TurretHandle>();
                return handle;
            }

            var left = Handle("Handle_L", -TurretHandleLocal.x);
            var right = Handle("Handle_R", TurretHandleLocal.x);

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
            tracer.shadowCastingMode = ShadowCastingMode.Off;
            tracer.enabled = false;

            var limits = side > 0f ? TurretYawLimitsRight : new Vector2(-TurretYawLimitsRight.y, -TurretYawLimitsRight.x);
            var turret = root.gameObject.AddComponent<Vesper.Turret.DraisineTurret>();
            turret.Setup(draisine, yaw, pitch, muzzle, left, right, barrel.GetComponent<MeshRenderer>(), flash, tracer, limits, side > 0f);
        }

        public static int BuildColliders(Transform draisine)
        {
            for (var i = draisine.childCount - 1; i >= 0; i--)
            {
                if (draisine.GetChild(i).name == CollidersName)
                    Object.DestroyImmediate(draisine.GetChild(i).gameObject);
            }

            var root = GrayboxKit.Group(draisine, CollidersName).transform;
            var count = 0;
            void Box(string name, Vector3 center, Vector3 size)
            {
                var go = GrayboxKit.Group(root, name);
                go.transform.localPosition = center;
                go.AddComponent<BoxCollider>().size = size;
                count++;
            }

            Box("Bench", new Vector3(0f, 0.905f, -0.75f), new Vector3(1.6f, 0.45f, 0.5f));
            Box("LeverPost", new Vector3(0f, (DeckTop + LeverPivot.y - 0.08f) * 0.5f, LeverPivot.z), new Vector3(0.16f, LeverPivot.y - 0.08f - DeckTop, 0.18f));
            Box("Frame_L", new Vector3(-0.62f, 0.5f, 0f), new Vector3(0.1f, 0.2f, 2.5f));
            Box("Frame_R", new Vector3(0.62f, 0.5f, 0f), new Vector3(0.1f, 0.2f, 2.5f));
            foreach (var side in new[] { 1f, -1f })
                Box(side > 0f ? "TurretPost_R" : "TurretPost_L", TurretMount(side) + Vector3.up * ((TurretYawHeight - 0.02f) * 0.5f), new Vector3(0.09f, TurretYawHeight - 0.02f, 0.09f));
            return count;
        }

        public static bool RebuildCollidersInCore()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), UnityEditor.SceneManagement.OpenSceneMode.Single);
            var mover = Object.FindFirstObjectByType<Vesper.Debugging.DraisineDebugMover>(FindObjectsInactive.Include);
            if (mover == null)
            {
                Debug.LogError("[Draisine] В Core нет дрезины.");
                return false;
            }

            var count = BuildColliders(mover.transform);
            Debug.Log($"[Draisine] Коллайдеры корпуса: {count} (скамья, стойка рычага, рамы, две стойки турелей); рычаги и ручки — отдельные интерактивные объекты");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            return UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        public static bool RebuildInCore()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), UnityEditor.SceneManagement.OpenSceneMode.Single);
            var mover = Object.FindFirstObjectByType<Vesper.Debugging.DraisineDebugMover>(FindObjectsInactive.Include);
            if (mover == null)
            {
                Debug.LogError("[Draisine] В Core нет дрезины.");
                return false;
            }

            var draisine = mover.transform;
            foreach (var name in new[] { "Model", "LanternBracket", "LanternMount", "Lever", BrakeLeverName })
            {
                for (var i = draisine.childCount - 1; i >= 0; i--)
                {
                    if (draisine.GetChild(i).name == name)
                        Object.DestroyImmediate(draisine.GetChild(i).gameObject);
                }
            }

            Build(draisine);
            var ok = Vesper.EditorCombat.PistolBuilder.Build(draisine);
            ok = Verify(draisine) && ok;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            return UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene) && ok;
        }

        private static bool Verify(Transform draisine)
        {
            var model = draisine.Find("Model");
            var lever = draisine.Find("Lever/Lever_Model");
            var mount = draisine.Find("LanternMount");
            var turretRight = draisine.Find(TurretRightName);
            var turretLeft = draisine.Find(TurretLeftName);
            var brake = draisine.Find(BrakeLeverName);
            if (model == null || lever == null || mount == null || turretRight == null || turretLeft == null || brake == null)
            {
                Debug.LogError("[Draisine] После сборки нет Model, Lever/Lever_Model, LanternMount, BrakeLever или двух турелей.");
                return false;
            }

            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            int Near(Vector3 center, Vector3 half)
            {
                var count = 0;
                foreach (var v in vertices)
                {
                    var d = v - center;
                    if (Mathf.Abs(d.x) <= half.x && Mathf.Abs(d.y) <= half.y && Mathf.Abs(d.z) <= half.z)
                        count++;
                }

                return count;
            }

            var lantern = Near(mount.localPosition + Vector3.down * 0.07f, new Vector3(0.12f, 0.12f, 0.12f));
            var turrets = draisine.GetComponentsInChildren<Vesper.Turret.DraisineTurret>(true).Length;
            var chest = ChestLocal;
            var reach = 0f;
            foreach (var side in new[] { 1f, -1f })
            foreach (var handle in new[] { 1f, -1f })
                reach = Mathf.Max(reach, Vector3.Distance(chest, TurretHandleRest(side, handle)));
            var holster = draisine.Find(Vesper.EditorCombat.PistolBuilder.HolsterName);
            var holsterReach = holster != null ? Vector3.Distance(SeatEyeLocal, holster.localPosition) : float.MaxValue;
            var leverMesh = lever.GetComponent<MeshFilter>().sharedMesh;
            var leverPivot = lever.parent.localPosition;
            Debug.Log($"[Draisine] Model: {vertices.Length} вершин, {mesh.triangles.Length / 3} треугольников, {mesh.subMeshCount} материалов, bounds {mesh.bounds.min:F2}…{mesh.bounds.max:F2}. " +
                      $"Lever_Model: {leverMesh.vertexCount} вершин, bounds {leverMesh.bounds.min:F2}…{leverMesh.bounds.max:F2}, пивот {leverPivot:F2}. " +
                      $"У фонаря {mount.localPosition:F2}: {lantern} вершин. Турелей {turrets} ({turretRight.localPosition:F2} и {turretLeft.localPosition:F2}), " +
                      $"ручки до груди не дальше {reach:F2} м, кобура от глаз {holsterReach:F2} м, тормоз {brake.localPosition:F2}.");
            var ok = lantern > 0 && turrets == 2 && reach <= 0.55f && holsterReach <= 0.6f && Vector3.Distance(leverPivot, LeverPivot) < 0.001f;
            if (!ok)
                Debug.LogError("[Draisine] Фонарь, турели, кобура или рычаг не на своих местах.");
            return ok;
        }

        private static bool Import(string path, DetailMesh target)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                return false;

            if (!importer.isReadable || importer.importNormals != ModelImporterNormals.Calculate
                || importer.normalSmoothingSource != ModelImporterNormalSmoothingSource.FromAngle
                || !Mathf.Approximately(importer.normalSmoothingAngle, SmoothingAngle) || importer.addCollider)
            {
                importer.isReadable = true;
                importer.importNormals = ModelImporterNormals.Calculate;
                importer.normalSmoothingSource = ModelImporterNormalSmoothingSource.FromAngle;
                importer.normalSmoothingAngle = SmoothingAngle;
                importer.addCollider = false;
                importer.SaveAndReimport();
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
                return false;

            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                Append(target, filter.sharedMesh, filter.GetComponent<MeshRenderer>().sharedMaterials, filter.transform.localToWorldMatrix);
            return !target.IsEmpty;
        }

        private static void Append(DetailMesh target, Mesh mesh, Material[] sources, Matrix4x4 matrix)
        {
            var positions = mesh.vertices;
            var normals = mesh.normals;
            var points = new Dictionary<(int, int), int>();

            int Point(int index, int axis)
            {
                if (points.TryGetValue((index, axis), out var point))
                    return point;
                var position = matrix.MultiplyPoint3x4(positions[index]);
                var uv = axis == 0 ? new Vector2(position.z, position.y) : axis == 1 ? new Vector2(position.x, position.z) : new Vector2(position.x, position.y);
                point = target.Point(position, matrix.MultiplyVector(normals[index]).normalized, uv);
                points[(index, axis)] = point;
                return point;
            }

            for (var sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var mat = MaterialOf(sources[Mathf.Min(sub, sources.Length - 1)]);
                var triangles = mesh.GetTriangles(sub);
                for (var i = 0; i + 2 < triangles.Length; i += 3)
                {
                    var a = positions[triangles[i]];
                    var facing = matrix.MultiplyVector(Vector3.Cross(positions[triangles[i + 1]] - a, positions[triangles[i + 2]] - a));
                    var x = Mathf.Abs(facing.x);
                    var y = Mathf.Abs(facing.y);
                    var z = Mathf.Abs(facing.z);
                    var axis = x >= y && x >= z ? 0 : y >= z ? 1 : 2;
                    target.Triangle(mat, Point(triangles[i], axis), Point(triangles[i + 1], axis), Point(triangles[i + 2], axis));
                }
            }
        }

        private static DetailMat MaterialOf(Material source)
        {
            if (source != null && ImportedMaterials.TryGetValue(source.name, out var mat))
                return mat;
            Debug.LogWarning($"[Draisine] Нет соответствия для материала «{(source != null ? source.name : "null")}», взят Metal.");
            return DetailMat.Metal;
        }

        private static void Emit(Transform parent, string name, DetailMesh mesh, bool shadows)
        {
            var go = DetailKit.Emit(parent, name, mesh, shadows);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.GetComponent<MeshRenderer>().shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private static void Channel(DetailMesh m, Vector3 center, Vector3 size, bool alongZ)
        {
            var r = Quaternion.identity;
            m.Box(DetailMat.Rust, center, r, alongZ ? new Vector3(0.012f, size.y, size.z) : new Vector3(size.x, size.y, 0.012f));
            var flange = alongZ ? new Vector3(size.x, 0.012f, size.z) : new Vector3(size.x, 0.012f, size.z);
            m.Box(DetailMat.Rust, center + Vector3.up * (size.y * 0.5f - 0.006f), r, flange);
            m.Box(DetailMat.Rust, center - Vector3.up * (size.y * 0.5f - 0.006f), r, flange);
        }

        private static void BuildFrame(DetailMesh m)
        {
            const float y = 0.53f;
            foreach (var x in new[] { -0.62f, 0.62f })
            {
                Channel(m, new Vector3(x, y, 0f), new Vector3(0.07f, 0.16f, 2.5f), true);
                for (var z = -1.15f; z <= 1.16f; z += 0.23f)
                    m.Cylinder(DetailMat.Metal, new Vector3(x + Mathf.Sign(x) * 0.008f, y + 0.05f, z), new Vector3(x + Mathf.Sign(x) * 0.022f, y + 0.05f, z), 0.011f, 0.009f, 5);
            }

            foreach (var z in new[] { -1.2f, -0.4f, 0.4f, 1.2f })
                Channel(m, new Vector3(0f, y, z), new Vector3(1.24f, 0.13f, 0.06f), false);
            foreach (var z in new[] { -1f, 1f })
            {
                m.Box(DetailMat.Rust, new Vector3(0f, y - 0.02f, z * 1.26f), Quaternion.identity, new Vector3(1.5f, 0.12f, 0.03f));
                m.Box(DetailMat.Metal, new Vector3(0f, y - 0.02f, z * 1.32f), Quaternion.identity, new Vector3(0.12f, 0.05f, 0.1f));
                m.Cylinder(DetailMat.Metal, new Vector3(0f, y - 0.02f, z * 1.36f), new Vector3(0f, y + 0.06f, z * 1.36f), 0.025f, 0.025f, 6);
            }

            foreach (var x in new[] { -0.62f, 0.62f })
            foreach (var z in new[] { -AxleZ, AxleZ })
            {
                m.Box(DetailMat.DarkPaint, new Vector3(x, AxleY + 0.07f, z), Quaternion.identity, new Vector3(0.1f, 0.2f, 0.16f));
                m.Box(DetailMat.Metal, new Vector3(x, AxleY + 0.19f, z), Quaternion.identity, new Vector3(0.12f, 0.04f, 0.22f));
                m.Cylinder(DetailMat.Metal, new Vector3(x, AxleY, z), new Vector3(x + Mathf.Sign(x) * 0.07f, AxleY, z), 0.06f, 0.05f, 10);
            }
        }

        private static void BuildWheels(DetailMesh m)
        {
            foreach (var z in new[] { -AxleZ, AxleZ })
            {
                m.Cylinder(DetailMat.Metal, new Vector3(-0.72f, AxleY, z), new Vector3(0.72f, AxleY, z), 0.04f, 0.04f, 10);
                foreach (var side in new[] { -1f, 1f })
                {
                    var x = side * GrayboxTrack.RailHalfGauge;
                    var outer = x + side * 0.035f;
                    var inner = x - side * 0.035f;
                    m.Cylinder(DetailMat.Metal, new Vector3(inner, AxleY, z), new Vector3(outer, AxleY, z), WheelRadius, WheelRadius - 0.006f, 24);
                    m.Cylinder(DetailMat.Rust, new Vector3(inner - side * 0.02f, AxleY, z), new Vector3(inner, AxleY, z), WheelRadius + 0.028f, WheelRadius + 0.028f, 24);
                    m.Cylinder(DetailMat.Rust, new Vector3(x - side * 0.03f, AxleY, z), new Vector3(x + side * 0.03f, AxleY, z), WheelRadius - 0.035f, WheelRadius - 0.035f, 24, false);
                    m.Cylinder(DetailMat.DarkPaint, new Vector3(x - side * 0.05f, AxleY, z), new Vector3(x + side * 0.05f, AxleY, z), 0.075f, 0.07f, 12);
                    for (var k = 0; k < 6; k++)
                    {
                        var a = k * Mathf.PI / 3f;
                        var dir = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a));
                        m.Cylinder(DetailMat.DarkPaint, new Vector3(x, AxleY, z) + dir * 0.07f, new Vector3(x, AxleY, z) + dir * (WheelRadius - 0.04f), 0.022f, 0.016f, 5, false);
                    }

                    m.Cylinder(DetailMat.Metal, new Vector3(outer, AxleY, z), new Vector3(outer + side * 0.015f, AxleY, z), 0.035f, 0.03f, 6);
                }
            }
        }

        private static void BuildDeck(DetailMesh m, System.Random random)
        {
            const float plank = 0.2f;
            const float gap = 0.012f;
            for (var z = -1.2f + plank * 0.5f; z < 1.21f; z += plank + gap)
            {
                var drop = (float)random.NextDouble() * 0.006f;
                var length = 1.86f + (float)random.NextDouble() * 0.06f;
                var tilt = Quaternion.Euler(0f, ((float)random.NextDouble() - 0.5f) * 1.2f, ((float)random.NextDouble() - 0.5f) * 0.6f);
                m.Box(DetailMat.Wood, new Vector3(((float)random.NextDouble() - 0.5f) * 0.03f, DeckTop - 0.02f - drop, z), tilt, new Vector3(length, 0.04f, plank));
                foreach (var x in new[] { -0.62f, 0.62f })
                    m.Cylinder(DetailMat.Metal, new Vector3(x, DeckTop - drop, z - 0.05f), new Vector3(x, DeckTop + 0.004f - drop, z - 0.05f), 0.012f, 0.012f, 5);
            }

            foreach (var x in new[] { -0.95f, 0.95f })
                m.Box(DetailMat.DeadWood, new Vector3(x, DeckTop - 0.04f, 0f), Quaternion.identity, new Vector3(0.05f, 0.08f, 2.46f));
        }

        private static void BuildTower(DetailMesh m)
        {
            var top = LeverPivot - Vector3.up * 0.04f;
            foreach (var x in new[] { -0.32f, 0.32f })
            foreach (var z in new[] { -0.14f, 0.14f })
            {
                var foot = new Vector3(x, DeckTop, LeverPivot.z + z * 2.2f);
                var head = top + new Vector3(Mathf.Sign(x) * 0.06f, 0f, z * 0.25f);
                m.Cylinder(DetailMat.Rust, foot, head, 0.03f, 0.025f, 6);
                m.Box(DetailMat.Metal, foot + Vector3.up * 0.01f, Quaternion.identity, new Vector3(0.1f, 0.02f, 0.1f));
            }

            foreach (var y in new[] { 0.95f, 1.25f })
            {
                var k = (y - DeckTop) / (top.y - DeckTop);
                var half = Mathf.Lerp(0.32f, 0.06f, k);
                foreach (var z in new[] { -0.14f, 0.14f })
                {
                    var zz = LeverPivot.z + Mathf.Lerp(z * 2.2f, z * 0.25f, k);
                    m.Cylinder(DetailMat.Rust, new Vector3(-half, y, zz), new Vector3(half, y, zz), 0.015f, 0.015f, 5);
                }
            }

            m.Cylinder(DetailMat.Metal, top + new Vector3(-0.1f, 0f, 0f), top + new Vector3(0.1f, 0f, 0f), 0.05f, 0.05f, 12);
            m.Box(DetailMat.DarkPaint, top - Vector3.up * 0.06f, Quaternion.identity, new Vector3(0.18f, 0.06f, 0.12f));

            var gear = new Vector3(0f, AxleY, AxleZ);
            m.Cylinder(DetailMat.DarkPaint, gear + new Vector3(-0.07f, 0f, 0f), gear + new Vector3(0.07f, 0f, 0f), 0.19f, 0.19f, 18);
            m.Cylinder(DetailMat.Rust, gear + new Vector3(-0.075f, 0f, 0f), gear + new Vector3(0.075f, 0f, 0f), 0.16f, 0.16f, 18, false);
            m.Box(DetailMat.DarkPaint, gear + new Vector3(0f, 0.18f, -0.08f), Quaternion.Euler(20f, 0f, 0f), new Vector3(0.16f, 0.2f, 0.12f));
        }

        private static void BuildLever(DetailMesh m)
        {
            m.Box(DetailMat.Rust, Vector3.zero, Quaternion.identity, new Vector3(0.05f, 0.09f, 1.62f));
            m.Box(DetailMat.Rust, new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Vector3(0.09f, 0.012f, 1.62f));
            m.Box(DetailMat.Rust, new Vector3(0f, -0.05f, 0f), Quaternion.identity, new Vector3(0.09f, 0.012f, 1.62f));
            m.Box(DetailMat.Metal, Vector3.zero, Quaternion.identity, new Vector3(0.14f, 0.16f, 0.16f));
            foreach (var z in new[] { -0.8f, 0.8f })
            {
                m.Box(DetailMat.Rust, new Vector3(0f, 0f, z), Quaternion.identity, new Vector3(0.1f, 0.1f, 0.06f));
                m.Cylinder(DetailMat.Metal, new Vector3(-0.52f, 0f, z), new Vector3(0.52f, 0f, z), 0.016f, 0.016f, 8);
                foreach (var x in new[] { -0.33f, 0.33f })
                    m.Cylinder(DetailMat.Wood, new Vector3(x - 0.17f, 0f, z), new Vector3(x + 0.17f, 0f, z), 0.024f, 0.024f, 10);
            }

            var rodTop = new Vector3(0f, -0.02f, 0.55f);
            var crank = new Vector3(0.09f, AxleY - LeverPivot.y + 0.1f, AxleZ - LeverPivot.z);
            m.Cylinder(DetailMat.Rust, rodTop, crank, 0.022f, 0.022f, 6);
            m.Cylinder(DetailMat.Metal, rodTop + Vector3.left * 0.04f, rodTop + Vector3.right * 0.04f, 0.03f, 0.03f, 8);
            m.Cylinder(DetailMat.Metal, crank + Vector3.left * 0.03f, crank + Vector3.right * 0.03f, 0.03f, 0.03f, 8);
        }

        private static void BuildBench(DetailMesh m)
        {
            const float seat = 1.12f;
            const float z = -0.75f;
            for (var k = 0; k < 3; k++)
                m.Box(DetailMat.Wood, new Vector3(0f, seat, z - 0.16f + k * 0.16f), Quaternion.identity, new Vector3(1.6f, 0.04f, 0.14f));
            foreach (var x in new[] { -0.7f, 0.7f })
            {
                foreach (var dz in new[] { -0.2f, 0.2f })
                    m.Cylinder(DetailMat.Rust, new Vector3(x, DeckTop, z + dz), new Vector3(x, seat - 0.02f, z + dz), 0.02f, 0.02f, 6);
                m.Box(DetailMat.Rust, new Vector3(x, seat - 0.05f, z), Quaternion.identity, new Vector3(0.04f, 0.04f, 0.46f));
                m.Box(DetailMat.Rust, new Vector3(x, DeckTop + 0.15f, z), Quaternion.identity, new Vector3(0.02f, 0.02f, 0.42f));
            }

            foreach (var x in new[] { -0.7f, 0.7f })
                m.Cylinder(DetailMat.Rust, new Vector3(x, seat, z - 0.24f), new Vector3(x, seat + 0.42f, z - 0.3f), 0.018f, 0.018f, 6);
            foreach (var y in new[] { 0.22f, 0.36f })
                m.Box(DetailMat.Wood, new Vector3(0f, seat + y, z - 0.28f + y * 0.1f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(1.5f, 0.1f, 0.025f));
        }

        private static void BuildBrake(DetailMesh m)
        {
            var pivot = new Vector3(0.88f, DeckTop + 0.02f, -0.35f);
            var handle = pivot + new Vector3(0.04f, 0.72f, 0.12f);
            m.Box(DetailMat.Metal, pivot, Quaternion.identity, new Vector3(0.08f, 0.05f, 0.12f));
            m.Cylinder(DetailMat.Rust, pivot, handle, 0.016f, 0.014f, 6);
            m.Cylinder(DetailMat.Wood, handle - Vector3.up * 0.02f, handle + Vector3.up * 0.12f, 0.024f, 0.024f, 8);
            m.Box(DetailMat.Metal, pivot + new Vector3(0.02f, 0.08f, 0.03f), Quaternion.Euler(20f, 0f, 0f), new Vector3(0.03f, 0.18f, 0.012f));
            var shoe = new Vector3(GrayboxTrack.RailHalfGauge + 0.0f, AxleY + 0.05f, -AxleZ + WheelRadius + 0.04f);
            m.Cylinder(DetailMat.Rust, pivot + Vector3.down * 0.02f, shoe + Vector3.up * 0.05f, 0.012f, 0.012f, 5);
            m.Box(DetailMat.DarkPaint, shoe, Quaternion.Euler(-30f, 0f, 0f), new Vector3(0.08f, 0.14f, 0.05f));
        }

        private static void BuildExtras(DetailMesh m, System.Random random)
        {
            var box = new Vector3(-0.55f, DeckTop + 0.13f, -1.05f);
            m.Box(DetailMat.Wood, box, Quaternion.Euler(0f, 4f, 0f), new Vector3(0.55f, 0.26f, 0.28f));
            m.Box(DetailMat.DeadWood, box + Vector3.up * 0.135f, Quaternion.Euler(0f, 4f, 0f), new Vector3(0.57f, 0.02f, 0.3f));
            m.Cylinder(DetailMat.Metal, box + new Vector3(-0.1f, 0.17f, 0f), box + new Vector3(0.1f, 0.17f, 0f), 0.01f, 0.01f, 5, false);
            m.Box(DetailMat.Rust, new Vector3(0.55f, DeckTop + 0.04f, -1.05f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.6f, 0.04f, 0.05f));
            m.Box(DetailMat.Rust, new Vector3(0.5f, DeckTop + 0.03f, -1.12f), Quaternion.Euler(0f, 30f, 0f), new Vector3(0.05f, 0.03f, 0.4f));

            var post = new Vector3(-0.9f, DeckTop, 1.15f);
            m.Cylinder(DetailMat.Rust, post, post + Vector3.up * 1.05f, 0.02f, 0.018f, 6);
            m.Box(DetailMat.Rust, post + new Vector3(0.08f, 1.03f, 0f), Quaternion.identity, new Vector3(0.16f, 0.015f, 0.015f));
            m.Cylinder(DetailMat.Rust, post + new Vector3(0.15f, 1.03f, 0f), post + new Vector3(0.15f, 0.97f, 0f), 0.008f, 0.008f, 4, false);

            for (var i = 0; i < 6; i++)
            {
                var p = new Vector3(((float)random.NextDouble() - 0.5f) * 1.6f, DeckTop + 0.002f, ((float)random.NextDouble() - 0.5f) * 2.2f);
                m.Disc(DetailMat.Ash, p, 0.08f + (float)random.NextDouble() * 0.18f, 0.06f + (float)random.NextDouble() * 0.12f, (float)random.NextDouble() * 180f, random.Next(), 7);
            }
        }
    }
}
