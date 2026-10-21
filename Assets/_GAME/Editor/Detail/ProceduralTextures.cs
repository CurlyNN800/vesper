using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal enum DetailTex
    {
        Concrete,
        Rust,
        Dirt,
        Bark,
        Wood,
        Tiles,
        Metal,
        Rock,
        Foliage,
        Fabric,
        FogNoise
    }

    internal static class ProceduralTextures
    {
        public const string Folder = "Assets/_GAME/Textures/Detail";

        private delegate void Recipe(float u, float v, int seed, out Color color, out float height);

        private struct Spec
        {
            public Recipe recipe;
            public float normalStrength;
        }

        public static string AlbedoPath(DetailTex tex) => $"{Folder}/T_{tex}.png";
        public static string NormalPath(DetailTex tex) => $"{Folder}/T_{tex}_N.png";

        public static Texture2D Albedo(DetailTex tex) => AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath(tex));
        public static Texture2D Normal(DetailTex tex) => AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath(tex));

        public static bool AllExist()
        {
            foreach (DetailTex tex in Enum.GetValues(typeof(DetailTex)))
            {
                if (Albedo(tex) == null || Normal(tex) == null)
                    return false;
            }

            return true;
        }

        public static void EnsureAll(int size, int seed, bool force)
        {
            if (!force && AllExist())
                return;

            GrayboxKit.EnsureFolder(Folder);
            var values = (DetailTex[])Enum.GetValues(typeof(DetailTex));
            for (var i = 0; i < values.Length; i++)
            {
                var tex = values[i];
                if (!force && Albedo(tex) != null && Normal(tex) != null)
                    continue;

                EditorUtility.DisplayProgressBar("Detail: текстуры", tex.ToString(), (float)i / values.Length);
                Generate(tex, size, seed + i * 101);
            }

            AssetDatabase.Refresh();
            foreach (var tex in values)
            {
                Configure(AlbedoPath(tex), false);
                Configure(NormalPath(tex), true);
            }
        }

        private static Spec SpecOf(DetailTex tex) => tex switch
        {
            DetailTex.Concrete => new Spec { recipe = Concrete, normalStrength = 1.6f },
            DetailTex.Rust => new Spec { recipe = Rust, normalStrength = 3f },
            DetailTex.Dirt => new Spec { recipe = Dirt, normalStrength = 3f },
            DetailTex.Bark => new Spec { recipe = Bark, normalStrength = 6f },
            DetailTex.Wood => new Spec { recipe = Wood, normalStrength = 3f },
            DetailTex.Tiles => new Spec { recipe = Tiles, normalStrength = 4f },
            DetailTex.Metal => new Spec { recipe = Metal, normalStrength = 1.5f },
            DetailTex.Rock => new Spec { recipe = Rock, normalStrength = 4f },
            DetailTex.Foliage => new Spec { recipe = Foliage, normalStrength = 4f },
            DetailTex.FogNoise => new Spec { recipe = FogNoise, normalStrength = 1f },
            _ => new Spec { recipe = Fabric, normalStrength = 2f }
        };

        private static void Generate(DetailTex tex, int size, int seed)
        {
            var spec = SpecOf(tex);
            var colors = new Color[size * size];
            var heights = new float[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    spec.recipe((x + 0.5f) / size, (y + 0.5f) / size, seed, out var color, out var height);
                    colors[y * size + x] = color;
                    heights[y * size + x] = height;
                }
            }

            var normals = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var l = heights[y * size + (x - 1 + size) % size];
                    var r = heights[y * size + (x + 1) % size];
                    var d = heights[((y - 1 + size) % size) * size + x];
                    var u = heights[((y + 1) % size) * size + x];
                    var k = spec.normalStrength * size / 256f;
                    var n = new Vector3((l - r) * k, (d - u) * k, 1f).normalized;
                    normals[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            Save(AlbedoPath(tex), colors, size);
            Save(NormalPath(tex), normals, size);
        }

        private static void Save(string path, Color[] pixels, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.SetPixels(pixels);
            texture.Apply(false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        private static void Configure(string path, bool normal)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                return;

            var changed = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type)
            {
                importer.textureType = type;
                changed = true;
            }

            if (importer.sRGBTexture == normal)
            {
                importer.sRGBTexture = !normal;
                changed = true;
            }

            if (importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel != 2 || !importer.mipmapEnabled)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 2;
                importer.mipmapEnabled = true;
                changed = true;
            }

            if (changed)
                importer.SaveAndReimport();
        }

        private static float Hash(int x, int y, int seed) => DetailMesh.Hash(seed, x, y);

        private static float Noise(float u, float v, int px, int py, int seed)
        {
            var x = u * px;
            var y = v * py;
            var x0 = Mathf.FloorToInt(x);
            var y0 = Mathf.FloorToInt(y);
            var fx = x - x0;
            var fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            var xa = Mod(x0, px);
            var xb = Mod(x0 + 1, px);
            var ya = Mod(y0, py);
            var yb = Mod(y0 + 1, py);
            var a = Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx);
            var b = Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float Fbm(float u, float v, int px, int py, int octaves, int seed, float gain = 0.5f)
        {
            var sum = 0f;
            var amplitude = 0.5f;
            var norm = 0f;
            for (var i = 0; i < octaves; i++)
            {
                sum += Noise(u, v, px, py, seed + i * 31) * amplitude;
                norm += amplitude;
                amplitude *= gain;
                px *= 2;
                py *= 2;
            }

            return sum / norm;
        }

        private static float Fbm(float u, float v, int period, int octaves, int seed) => Fbm(u, v, period, period, octaves, seed);

        private static Vector2 Cells(float u, float v, int period, int seed)
        {
            var x = u * period;
            var y = v * period;
            var cx = Mathf.FloorToInt(x);
            var cy = Mathf.FloorToInt(y);
            var f1 = 9f;
            var f2 = 9f;
            for (var j = -1; j <= 1; j++)
            {
                for (var i = -1; i <= 1; i++)
                {
                    var gx = cx + i;
                    var gy = cy + j;
                    var wx = Mod(gx, period);
                    var wy = Mod(gy, period);
                    var px = gx + Hash(wx, wy, seed);
                    var py = gy + Hash(wx, wy, seed + 7);
                    var d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    if (d < f1)
                    {
                        f2 = f1;
                        f1 = d;
                    }
                    else if (d < f2)
                    {
                        f2 = d;
                    }
                }
            }

            return new Vector2(f1, f2);
        }

        private static float Smooth(float edge0, float edge1, float x)
        {
            var t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static int Mod(int a, int m) => ((a % m) + m) % m;

        private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

        private static void Concrete(float u, float v, int seed, out Color color, out float height)
        {
            var n = Fbm(u, v, 4, 6, seed);
            var fine = Fbm(u, v, 32, 3, seed + 1);
            var stains = Fbm(u, v, 2, 4, seed + 2);
            var pits = Cells(u, v, 40, seed + 3).x;
            var sparse = Smooth(0.62f, 0.7f, Fbm(u, v, 9, 2, seed + 4));
            var pit = (1f - Smooth(0.015f, 0.05f, pits)) * sparse;
            var tone = Mathf.Lerp(0.36f, 0.5f, n) + (fine - 0.5f) * 0.06f;
            tone *= 1f - 0.22f * Smooth(0.55f, 0.75f, stains);
            tone *= 1f - pit * 0.2f;
            color = Rgb(tone * 1.02f, tone, tone * 0.96f);
            height = n * 0.6f + fine * 0.4f - pit * 0.12f;
        }

        private static void Rust(float u, float v, int seed, out Color color, out float height)
        {
            var mask = Fbm(u, v, 4, 6, seed) + (Fbm(u, v, 16, 3, seed + 1) - 0.5f) * 0.4f;
            var rust = Smooth(0.42f, 0.55f, mask);
            var detail = Fbm(u, v, 24, 4, seed + 2);
            var metal = Rgb(0.28f, 0.29f, 0.3f) * (0.85f + detail * 0.3f);
            var oxide = Color.Lerp(Rgb(0.3f, 0.13f, 0.06f), Rgb(0.55f, 0.27f, 0.11f), detail);
            var spots = 1f - Smooth(0.08f, 0.16f, Cells(u, v, 20, seed + 3).x) * 0.4f;
            color = Color.Lerp(metal, oxide, rust) * spots;
            color.a = 1f;
            height = rust * 0.5f + detail * 0.5f;
        }

        private static void Dirt(float u, float v, int seed, out Color color, out float height)
        {
            var n = Fbm(u, v, 4, 6, seed);
            var grass = Smooth(0.5f, 0.62f, Fbm(u, v, 3, 4, seed + 1));
            var pebbleCell = Cells(u, v, 26, seed + 2).x;
            var sparse = Smooth(0.55f, 0.68f, Fbm(u, v, 6, 2, seed + 3));
            var pebble = (1f - Smooth(0.05f, 0.13f, pebbleCell)) * sparse;
            var litter = Smooth(0.58f, 0.7f, Fbm(u, v, 18, 3, seed + 4));
            var soil = Color.Lerp(Rgb(0.16f, 0.13f, 0.1f), Rgb(0.27f, 0.22f, 0.16f), n);
            var moss = Color.Lerp(Rgb(0.11f, 0.14f, 0.08f), Rgb(0.18f, 0.21f, 0.11f), n);
            color = Color.Lerp(Color.Lerp(soil, moss, grass), Rgb(0.24f, 0.18f, 0.12f), litter * 0.45f);
            color = Color.Lerp(color, Rgb(0.3f, 0.29f, 0.27f), pebble * 0.5f);
            height = n * 0.7f + pebble * 0.25f + litter * 0.1f;
        }

        private static void Bark(float u, float v, int seed, out Color color, out float height)
        {
            var ridges = 1f - Mathf.Abs(Fbm(u, v, 12, 2, 5, seed) * 2f - 1f);
            var detail = Fbm(u, v, 32, 8, 3, seed + 1);
            var lichen = Smooth(0.62f, 0.7f, Fbm(u, v, 4, 4, seed + 2));
            var r = Mathf.Pow(ridges, 1.5f);
            var bark = Color.Lerp(Rgb(0.09f, 0.07f, 0.055f), Rgb(0.3f, 0.25f, 0.2f), r * 0.8f + detail * 0.2f);
            color = Color.Lerp(bark, Rgb(0.32f, 0.34f, 0.28f), lichen * 0.6f);
            height = r * 0.8f + detail * 0.2f;
        }

        private static void Wood(float u, float v, int seed, out Color color, out float height)
        {
            const int planks = 4;
            var plank = Mathf.FloorToInt(v * planks);
            var local = v * planks - plank;
            var grain = Fbm(u + Hash(plank, 0, seed), v, 2, 48, 4, seed + 1);
            var weather = Fbm(u, v, 4, 4, seed + 2);
            var gap = Smooth(0.0f, 0.04f, local) * Smooth(1f, 0.96f, local);
            var tone = 0.75f + Hash(plank, 3, seed) * 0.3f;
            var wood = Color.Lerp(Rgb(0.22f, 0.15f, 0.09f), Rgb(0.42f, 0.31f, 0.2f), grain) * tone;
            var gray = Rgb(0.35f, 0.33f, 0.3f) * (0.8f + grain * 0.3f);
            color = Color.Lerp(wood, gray, Smooth(0.45f, 0.7f, weather) * 0.7f) * Mathf.Lerp(0.25f, 1f, gap);
            color.a = 1f;
            height = grain * 0.4f + gap * 0.6f;
        }

        private static void Tiles(float u, float v, int seed, out Color color, out float height)
        {
            const int count = 8;
            var tx = Mathf.FloorToInt(u * count);
            var ty = Mathf.FloorToInt(v * count);
            var fx = u * count - tx;
            var fy = v * count - ty;
            var edge = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
            var tile = Smooth(0.03f, 0.06f, edge);
            var missing = Hash(tx, ty, seed) < 0.05f;
            var variation = 0.85f + Hash(tx, ty, seed + 1) * 0.2f;
            var dirt = Fbm(u, v, 4, 5, seed + 2);
            var crack = 1f - Smooth(0f, 0.025f, Mathf.Abs(Cells(u, v, 6, seed + 3).y - Cells(u, v, 6, seed + 3).x));
            var surface = Rgb(0.7f, 0.7f, 0.64f) * variation;
            surface *= 1f - 0.45f * Smooth(0.45f, 0.75f, dirt);
            surface *= 1f - crack * 0.5f;
            var grout = Rgb(0.2f, 0.2f, 0.19f) * (0.7f + dirt * 0.4f);
            if (missing)
            {
                color = Rgb(0.22f, 0.21f, 0.2f) * (0.8f + dirt * 0.3f);
                height = 0f;
                return;
            }

            color = Color.Lerp(grout, surface, tile);
            color.a = 1f;
            height = tile * 0.8f - crack * 0.2f;
        }

        private static void Metal(float u, float v, int seed, out Color color, out float height)
        {
            var n = Fbm(u, v, 4, 5, seed);
            var scratches = Smooth(0.8f, 0.9f, Fbm(u, v, 64, 2, 2, seed + 1));
            var grime = Smooth(0.5f, 0.75f, Fbm(u, v, 3, 4, seed + 2));
            var tone = Mathf.Lerp(0.2f, 0.3f, n) + scratches * 0.12f;
            tone *= 1f - grime * 0.4f;
            color = Rgb(tone, tone * 1.02f, tone * 1.06f);
            height = n * 0.5f - scratches * 0.2f;
        }

        private static void Rock(float u, float v, int seed, out Color color, out float height)
        {
            var n = Fbm(u, v, 3, 6, seed);
            var cells = Cells(u, v, 6, seed + 1);
            var crack = 1f - Smooth(0f, 0.04f, cells.y - cells.x);
            var moss = Smooth(0.55f, 0.68f, Fbm(u, v, 4, 4, seed + 2));
            var stone = Rgb(0.3f, 0.3f, 0.29f) * (0.8f + n * 0.5f);
            color = Color.Lerp(stone, Rgb(0.14f, 0.17f, 0.1f), moss * 0.8f) * (1f - crack * 0.6f);
            color.a = 1f;
            height = n - crack * 0.4f;
        }

        private static void Foliage(float u, float v, int seed, out Color color, out float height)
        {
            var leaves = Cells(u, v, 24, seed);
            var leaf = Smooth(0.5f, 0.1f, leaves.x);
            var n = Fbm(u, v, 4, 4, seed + 1);
            var tone = 0.6f + Hash(Mathf.FloorToInt(u * 24), Mathf.FloorToInt(v * 24), seed) * 0.5f;
            color = Color.Lerp(Rgb(0.04f, 0.07f, 0.04f), Color.Lerp(Rgb(0.09f, 0.15f, 0.07f), Rgb(0.17f, 0.2f, 0.09f), n) * tone, leaf);
            color.a = 1f;
            height = leaf * 0.8f + n * 0.2f;
        }

        private static void FogNoise(float u, float v, int seed, out Color color, out float height)
        {
            var n = Fbm(u, v, 3, 5, seed) * 0.7f + Fbm(u, v, 8, 3, seed + 1) * 0.3f;
            var d = Smooth(0.32f, 0.78f, n);
            color = new Color(d, d, d, 1f);
            height = d;
        }

        private static void Fabric(float u, float v, int seed, out Color color, out float height)
        {
            var weave = (Mathf.Sin(u * Mathf.PI * 2f * 96f) * Mathf.Sin(v * Mathf.PI * 2f * 96f)) * 0.5f + 0.5f;
            var n = Fbm(u, v, 4, 5, seed);
            var stains = Smooth(0.55f, 0.75f, Fbm(u, v, 3, 4, seed + 1));
            var cloth = Color.Lerp(Rgb(0.25f, 0.26f, 0.2f), Rgb(0.36f, 0.36f, 0.3f), n) * (0.9f + weave * 0.15f);
            color = cloth * (1f - stains * 0.35f);
            color.a = 1f;
            height = weave * 0.3f + n * 0.4f;
        }
    }
}
