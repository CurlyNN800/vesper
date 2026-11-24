using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal enum DetailMat
    {
        Bark,
        DeadWood,
        Foliage,
        Rock,
        Dirt,
        Rust,
        Metal,
        Equipment,
        Wood,
        Concrete,
        Tiles,
        Fabric,
        Paper,
        Cable,
        DarkPaint,
        Puddle,
        LampGlow,
        DialGlow,
        Sign,
        Ash,
        Cloth,
        GroundFog,
        GroundFogHigh,
        Impostor,
        Snow,
        Blood,
        Chalk,
        RedPaint
    }

    internal static class DetailMaterials
    {
        public const string Folder = "Assets/_GAME/Materials/Detail";
        public const string TriplanarShader = "Vesper/TriplanarSimpleLit";
        public const string PuddleShader = "Vesper/Puddle";
        public const string RimShader = "Vesper/MoonRimSimpleLit";
        public const string SignTexturePath = ProceduralTextures.Folder + "/T_StationSign.png";

        private const string SimpleLit = "Universal Render Pipeline/Simple Lit";
        private const string Lit = "Universal Render Pipeline/Lit";

        public static readonly Color LampGlowColor = new Color(2.2f, 1.7f, 1.1f);

        private struct Spec
        {
            public DetailTex? tex;
            public Color tint;
            public float tiling;
            public float specular;
            public float smoothness;
            public Color emission;
            public bool lit;
            public bool rim;
            public bool puddle;
        }

        private static readonly Dictionary<DetailMat, Material> Cache = new Dictionary<DetailMat, Material>();
        private static readonly Dictionary<GrayMat, Material> TexturedCache = new Dictionary<GrayMat, Material>();

        private static Spec SpecOf(DetailMat mat) => mat switch
        {
            DetailMat.Bark => new Spec { tex = DetailTex.Bark, tint = Color.white, tiling = 1f, specular = 0.05f, smoothness = 0.15f, rim = true },
            DetailMat.DeadWood => new Spec { tex = DetailTex.Bark, tint = new Color(0.8f, 0.78f, 0.74f), tiling = 1f, specular = 0.05f, smoothness = 0.2f, rim = true },
            DetailMat.Foliage => new Spec { tex = DetailTex.Foliage, tint = Color.white, tiling = 0.6f, specular = 0.05f, smoothness = 0.2f, rim = true },
            DetailMat.Snow => new Spec { tint = new Color(0.58f, 0.61f, 0.68f), tiling = 1f, specular = 0.15f, smoothness = 0.35f },
            DetailMat.Impostor => new Spec { tex = DetailTex.Foliage, tint = new Color(0.42f, 0.47f, 0.45f), tiling = 0.5f, specular = 0.01f, smoothness = 0.05f, rim = true },
            DetailMat.Rock => new Spec { tex = DetailTex.Rock, tint = Color.white, tiling = 0.5f, specular = 0.08f, smoothness = 0.2f },
            DetailMat.Dirt => new Spec { tex = DetailTex.Dirt, tint = Color.white, tiling = 0.5f, specular = 0.03f, smoothness = 0.1f },
            DetailMat.Rust => new Spec { tex = DetailTex.Rust, tint = Color.white, tiling = 0.5f, specular = 0.15f, smoothness = 0.3f },
            DetailMat.Metal => new Spec { tex = DetailTex.Metal, tint = Color.white, tiling = 0.5f, specular = 0.35f, smoothness = 0.45f },
            DetailMat.Equipment => new Spec { tex = DetailTex.Metal, tint = new Color(0.6f, 0.72f, 0.55f), tiling = 1f, specular = 0.25f, smoothness = 0.4f },
            DetailMat.Wood => new Spec { tex = DetailTex.Wood, tint = Color.white, tiling = 0.5f, specular = 0.08f, smoothness = 0.25f },
            DetailMat.Concrete => new Spec { tex = DetailTex.Concrete, tint = Color.white, tiling = 0.33f, specular = 0.05f, smoothness = 0.2f },
            DetailMat.Tiles => new Spec { tex = DetailTex.Tiles, tint = Color.white, tiling = 0.625f, specular = 0.4f, smoothness = 0.6f },
            DetailMat.Fabric => new Spec { tex = DetailTex.Fabric, tint = Color.white, tiling = 1f, specular = 0.02f, smoothness = 0.1f },
            DetailMat.Paper => new Spec { tint = new Color(0.55f, 0.53f, 0.47f), tiling = 1f, specular = 0.02f, smoothness = 0.1f },
            DetailMat.Cable => new Spec { tint = new Color(0.035f, 0.035f, 0.035f), tiling = 1f, specular = 0.3f, smoothness = 0.5f },
            DetailMat.DarkPaint => new Spec { tex = DetailTex.Metal, tint = new Color(0.3f, 0.3f, 0.3f), tiling = 1f, specular = 0.2f, smoothness = 0.35f },
            DetailMat.Puddle => new Spec { tint = new Color(0.02f, 0.024f, 0.03f), tiling = 1f, smoothness = 0.93f, lit = true, puddle = true },
            DetailMat.LampGlow => new Spec { tint = new Color(1f, 0.92f, 0.75f), tiling = 1f, emission = LampGlowColor },
            DetailMat.Ash => new Spec { tex = DetailTex.Concrete, tint = new Color(0.16f, 0.15f, 0.14f), tiling = 1f, specular = 0.02f, smoothness = 0.05f },
            DetailMat.Cloth => new Spec { tex = DetailTex.Fabric, tint = new Color(1.6f, 1.5f, 1.35f), tiling = 2f, specular = 0.02f, smoothness = 0.1f },
            DetailMat.DialGlow => new Spec { tint = new Color(0.3f, 0.6f, 0.35f), tiling = 1f, emission = new Color(0.25f, 1.1f, 0.35f) },
            DetailMat.Blood => new Spec { tint = new Color(0.16f, 0.01f, 0.012f), tiling = 1f, smoothness = 0.85f, lit = true },
            DetailMat.Chalk => new Spec { tint = new Color(0.72f, 0.7f, 0.64f), tiling = 1f, specular = 0f, smoothness = 0.02f },
            DetailMat.RedPaint => new Spec { tex = DetailTex.Metal, tint = new Color(0.62f, 0.09f, 0.065f), tiling = 1f, specular = 0.2f, smoothness = 0.35f },
            _ => new Spec { tint = Color.white, tiling = 1f, specular = 0.1f, smoothness = 0.3f }
        };

        public static Material Get(DetailMat mat)
        {
            if (Cache.TryGetValue(mat, out var cached) && cached != null)
                return cached;

            if (mat == DetailMat.GroundFog || mat == DetailMat.GroundFogHigh)
                return Fog(mat);

            var path = $"{Folder}/Detail_{mat}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var spec = SpecOf(mat);
            var shader = ShaderFor(spec);
            if (material == null)
            {
                GrayboxKit.EnsureFolder(Folder);
                material = new Material(shader);
                Configure(material, mat, spec);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (shader != null && material.shader != shader)
            {
                material.shader = shader;
                Configure(material, mat, spec);
                EditorUtility.SetDirty(material);
            }

            Cache[mat] = material;
            return material;
        }

        public static void Rebuild()
        {
            Cache.Clear();
            TexturedCache.Clear();
            foreach (DetailMat mat in System.Enum.GetValues(typeof(DetailMat)))
            {
                if (mat == DetailMat.GroundFog || mat == DetailMat.GroundFogHigh)
                {
                    Get(mat);
                    continue;
                }

                var material = Get(mat);
                Configure(material, mat, SpecOf(mat));
                EditorUtility.SetDirty(material);
            }

            foreach (GrayMat type in System.Enum.GetValues(typeof(GrayMat)))
            {
                var material = Textured(type);
                if (material != null)
                    EditorUtility.SetDirty(material);
            }
        }

        private static Shader ShaderFor(Spec spec)
        {
            if (spec.puddle)
            {
                var puddle = Shader.Find(PuddleShader);
                if (puddle != null)
                    return puddle;
                Debug.LogError($"[Detail] Не найден шейдер {PuddleShader}.");
            }

            if (spec.rim)
            {
                var rim = Shader.Find(RimShader);
                if (rim != null)
                    return rim;
                Debug.LogError($"[Detail] Не найден шейдер {RimShader}.");
            }

            return Shader.Find(spec.lit ? Lit : SimpleLit);
        }

        private static Material Fog(DetailMat mat)
        {
            var path = $"{Folder}/Detail_{mat}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Vesper/GroundFog");
            if (material == null)
            {
                GrayboxKit.EnsureFolder(Folder);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            var high = mat == DetailMat.GroundFogHigh;
            material.shader = shader;
            material.enableInstancing = true;
            material.SetTexture("_NoiseTex", ProceduralTextures.Albedo(DetailTex.FogNoise));
            material.SetFloat("_Scale", high ? 0.022f : 0.04f);
            material.SetFloat("_Opacity", high ? 0.32f : 0.6f);
            material.SetVector("_Wind", high ? new Vector4(-0.4f, 0.5f, 0f, 0f) : new Vector4(0.6f, 0.25f, 0f, 0f));
            material.SetFloat("_SoftDepth", high ? 2f : 1.2f);
            material.SetFloat("_NearFade", high ? 4f : 2.5f);
            material.renderQueue = high ? 2989 : 2990;
            EditorUtility.SetDirty(material);
            Cache[mat] = material;
            return material;
        }

        private static void Configure(Material material, DetailMat mat, Spec spec)
        {
            material.enableInstancing = true;
            material.SetColor("_BaseColor", spec.tint);
            if (spec.puddle)
            {
                material.SetFloat("_Smoothness", spec.smoothness);
                return;
            }

            var albedo = spec.tex.HasValue ? ProceduralTextures.Albedo(spec.tex.Value) : null;
            var normal = spec.tex.HasValue ? ProceduralTextures.Normal(spec.tex.Value) : null;
            if (mat == DetailMat.Sign)
                albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(SignTexturePath);

            material.SetTexture("_BaseMap", albedo);
            material.SetTextureScale("_BaseMap", Vector2.one * spec.tiling);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.DisableKeyword("_NORMALMAP");
            }

            if (spec.lit)
            {
                material.SetFloat("_Smoothness", spec.smoothness);
                material.SetFloat("_Metallic", 0f);
            }
            else
            {
                material.SetColor("_SpecColor", new Color(spec.specular, spec.specular, spec.specular, spec.smoothness));
                material.SetFloat("_SpecularHighlights", 1f);
                material.EnableKeyword("_SPECULAR_COLOR");
            }

            if (spec.emission.maxColorComponent > 0f)
            {
                material.SetColor("_EmissionColor", spec.emission);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
            }
        }

        private static float LoopAligned(float tiling)
        {
            var layout = AssetDatabase.LoadAssetAtPath<Vesper.Level.LevelLayout>(GrayboxKit.LayoutPath);
            if (layout == null)
                return tiling;
            layout.Recalculate();
            var jump = layout.Evaluate(layout.metro, layout.MetroLoopEnd).position - layout.Evaluate(layout.metro, layout.metroLoopStart).position;
            var along = Mathf.Max(Mathf.Abs(jump.x), Mathf.Abs(jump.z));
            if (along < 1f)
                return tiling;
            return Mathf.Max(1f, Mathf.Round(along * tiling)) / along;
        }

        public static Material Textured(GrayMat type)
        {
            if (TexturedCache.TryGetValue(type, out var cached) && cached != null)
                return cached;

            DetailTex tex;
            float tiling;
            Color tint;
            float specular;
            float smoothness;
            switch (type)
            {
                case GrayMat.Ground: tex = DetailTex.Dirt; tiling = 0.25f; tint = Color.white; specular = 0.03f; smoothness = 0.1f; break;
                case GrayMat.Rails: tex = DetailTex.Rust; tiling = 1f; tint = new Color(0.85f, 0.85f, 0.85f); specular = 0.4f; smoothness = 0.45f; break;
                case GrayMat.Sleepers: tex = DetailTex.Wood; tiling = 0.6f; tint = new Color(0.6f, 0.55f, 0.5f); specular = 0.05f; smoothness = 0.15f; break;
                case GrayMat.TreeTrunk: tex = DetailTex.Bark; tiling = 0.6f; tint = Color.white; specular = 0.05f; smoothness = 0.15f; break;
                case GrayMat.TreeFoliage: tex = DetailTex.Foliage; tiling = 0.4f; tint = Color.white; specular = 0.05f; smoothness = 0.2f; break;
                case GrayMat.Concrete: tex = DetailTex.Concrete; tiling = LoopAligned(0.3f); tint = Color.white; specular = 0.05f; smoothness = 0.2f; break;
                case GrayMat.Metal: tex = DetailTex.Rust; tiling = 0.4f; tint = Color.white; specular = 0.2f; smoothness = 0.35f; break;
                case GrayMat.Wood: tex = DetailTex.Wood; tiling = 0.5f; tint = Color.white; specular = 0.08f; smoothness = 0.25f; break;
                case GrayMat.RailHead: tex = DetailTex.Metal; tiling = 1.5f; tint = new Color(1.05f, 1.05f, 1.08f); specular = 0.55f; smoothness = 0.7f; break;
                case GrayMat.Ballast: tex = DetailTex.Rock; tiling = 4.5f; tint = new Color(0.72f, 0.7f, 0.66f); specular = 0.04f; smoothness = 0.1f; break;
                case GrayMat.Path: tex = DetailTex.Dirt; tiling = 0.45f; tint = new Color(0.82f, 0.72f, 0.6f); specular = 0.03f; smoothness = 0.08f; break;
                default: return null;
            }

            var shader = Shader.Find(TriplanarShader);
            if (shader == null)
            {
                Debug.LogError($"[Detail] Не найден шейдер {TriplanarShader}.");
                return null;
            }

            var path = $"{Folder}/Textured_{type}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var created = material == null;
            if (created)
            {
                GrayboxKit.EnsureFolder(Folder);
                material = new Material(shader);
            }

            material.shader = shader;
            material.enableInstancing = true;
            material.SetTexture("_BaseMap", ProceduralTextures.Albedo(tex));
            material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            material.SetColor("_BaseColor", tint);
            material.SetColor("_SpecColor", new Color(specular, specular, specular, smoothness));
            var normal = ProceduralTextures.Normal(tex);
            material.SetTexture("_BumpMap", normal);
            material.DisableKeyword("_NORMALMAP");
            if (normal != null)
                material.EnableKeyword("_TRIPLANAR_NORMAL");
            else
                material.DisableKeyword("_TRIPLANAR_NORMAL");

            if (created)
                AssetDatabase.CreateAsset(material, path);

            TexturedCache[type] = material;
            return material;
        }

        public static int SwapGraybox(Scene scene, bool textured)
        {
            var map = new Dictionary<Material, Material>();
            foreach (GrayMat type in System.Enum.GetValues(typeof(GrayMat)))
            {
                var flat = GrayboxKit.Mat(type);
                var tex = Textured(type);
                if (flat == null || tex == null)
                    continue;
                if (textured)
                    map[flat] = tex;
                else
                    map[tex] = flat;
            }

            var swapped = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.name.EndsWith("_Graybox"))
                    continue;

                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    var changed = false;
                    for (var i = 0; i < materials.Length; i++)
                    {
                        if (materials[i] != null && map.TryGetValue(materials[i], out var replacement))
                        {
                            materials[i] = replacement;
                            changed = true;
                        }
                    }

                    if (!changed)
                        continue;

                    Undo.RecordObject(renderer, "Swap Graybox Materials");
                    renderer.sharedMaterials = materials;
                    swapped++;
                }
            }

            return swapped;
        }

        public static void NoShadows(Renderer renderer) => renderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
