using UnityEditor;
using UnityEngine;
using Vesper.Graybox;

namespace Vesper.Detail
{
    public static class VisualsBuilder
    {
        private const string Folder = "Assets/_GAME/Resources/Visuals";
        private const int Size = 32;

        public static bool Build()
        {
            GrayboxKit.EnsureFolder(Folder);
            var fog = Material("MetroFog", "Vesper/MetroFog");
            var air = Material("AirParticle", "Vesper/Particle");
            var fx = Material("MutantFx", "Vesper/Particle");
            var lens = Material("HeadlightLens", "Universal Render Pipeline/Unlit");
            if (fog == null || air == null || fx == null || lens == null)
                return false;

            fog.SetTexture("_Noise", Noise());
            fog.SetFloat("_Density", 0.016f);
            fog.SetFloat("_Ambient", 0.3f);
            fog.SetFloat("_Beam", 6f);
            fog.SetFloat("_Lamps", 1.4f);
            air.SetFloat("_Reach", 8f);
            fx.SetFloat("_Reach", 45f);
            fx.SetFloat("_Ambient", 3.5f);
            fx.SetFloat("_NearFade", 0.3f);
            lens.SetColor("_BaseColor", new Color(2.6f, 2.1f, 1.4f));
            foreach (var material in new[] { fog, air, fx, lens })
                EditorUtility.SetDirty(material);
            var puddle = DetailMaterials.Get(DetailMat.Puddle);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Visuals] Материалы готовы, лужа: {puddle.shader.name}");
            return puddle.shader.name == "Vesper/Puddle";
        }

        private static Material Material(string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[Visuals] Не найден шейдер {shaderName}.");
                return null;
            }

            var path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            return material;
        }

        private static Texture3D Noise()
        {
            var path = $"{Folder}/FogNoise3D.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
            if (existing != null)
                return existing;

            var texture = new Texture3D(Size, Size, Size, TextureFormat.R8, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var pixels = new Color[Size * Size * Size];
            for (var z = 0; z < Size; z++)
            for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var value = Value(x, y, z, 4) * 0.55f + Value(x, y, z, 8) * 0.3f + Value(x, y, z, 16) * 0.15f;
                pixels[x + Size * (y + Size * z)] = new Color(Mathf.SmoothStep(0f, 1f, value), 0f, 0f, 1f);
            }

            texture.SetPixels(pixels);
            texture.Apply(true);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        private static float Value(int x, int y, int z, int period)
        {
            var scale = (float)period / Size;
            var fx = x * scale;
            var fy = y * scale;
            var fz = z * scale;
            var ix = Mathf.FloorToInt(fx);
            var iy = Mathf.FloorToInt(fy);
            var iz = Mathf.FloorToInt(fz);
            var tx = Mathf.SmoothStep(0f, 1f, fx - ix);
            var ty = Mathf.SmoothStep(0f, 1f, fy - iy);
            var tz = Mathf.SmoothStep(0f, 1f, fz - iz);
            float H(int a, int b, int c)
            {
                unchecked
                {
                    var h = (uint)(((ix + a) % period) * 374761393 + ((iy + b) % period) * 668265263 + ((iz + c) % period) * 2147483647 + period * 144665);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xffff) / 65535f;
                }
            }

            var a0 = Mathf.Lerp(Mathf.Lerp(H(0, 0, 0), H(1, 0, 0), tx), Mathf.Lerp(H(0, 1, 0), H(1, 1, 0), tx), ty);
            var a1 = Mathf.Lerp(Mathf.Lerp(H(0, 0, 1), H(1, 0, 1), tx), Mathf.Lerp(H(0, 1, 1), H(1, 1, 1), tx), ty);
            return Mathf.Lerp(a0, a1, tz);
        }
    }
}
