using System.IO;
using UnityEditor;
using UnityEngine;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal static class StationSignBaker
    {
        private const int Width = 1024;
        private const int Height = 192;
        private const int FontSize = 128;

        private static readonly Color Background = new Color(0.78f, 0.76f, 0.69f);
        private static readonly Color Letters = new Color(0.12f, 0.1f, 0.09f);
        private static readonly Color Border = new Color(0.2f, 0.18f, 0.15f);

        public static void Bake(string text, int seed)
        {
            GrayboxKit.EnsureFolder(ProceduralTextures.Folder);
            var pixels = new Color[Width * Height];
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var border = x < 10 || x >= Width - 10 || y < 10 || y >= Height - 10;
                    var inner = x < 18 || x >= Width - 18 || y < 18 || y >= Height - 18;
                    var color = border ? Border : inner ? Background * 0.9f : Background;
                    pixels[y * Width + x] = color;
                }
            }

            if (!DrawText(pixels, Width, new RectInt(0, 0, Width, Height), text, Letters, FontSize, 80f, 50f))
                Debug.LogWarning("[Detail] Не удалось отрисовать текст вывески — вывеска будет без надписи.");

            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var u = (float)x / Width;
                    var v = (float)y / Height;
                    var grime = Mathf.PerlinNoise(u * 6f + seed, v * 1.5f) * 0.6f + Mathf.PerlinNoise(u * 40f, v * 8f + seed) * 0.4f;
                    var drip = Mathf.PerlinNoise(u * 60f + seed, 0.5f) * (1f - v);
                    var k = 1f - Smooth(0.45f, 0.85f, grime) * 0.45f - Smooth(0.6f, 0.9f, drip) * 0.25f;
                    var c = pixels[y * Width + x] * k;
                    c.a = 1f;
                    pixels[y * Width + x] = c;
                }
            }

            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply(false);
            File.WriteAllBytes(DetailMaterials.SignTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(DetailMaterials.SignTexturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(DetailMaterials.SignTexturePath) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
        }

        // Атлас табличек: строки сверху вниз, каждая width × rowHeight, у каждой свой цвет букв.
        public static void BakeRows(string path, string[] rows, Color[] letters, int width, int rowHeight, int seed)
        {
            GrayboxKit.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            var height = rowHeight * rows.Length;
            var pixels = new Color[width * height];
            var enamel = new Color(0.86f, 0.86f, 0.82f);
            var rim = new Color(0.16f, 0.17f, 0.18f);
            var drawn = true;
            for (var r = 0; r < rows.Length; r++)
            {
                var y0 = (rows.Length - 1 - r) * rowHeight;
                for (var y = 0; y < rowHeight; y++)
                for (var x = 0; x < width; x++)
                {
                    var edge = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, rowHeight - 1 - y));
                    pixels[(y0 + y) * width + x] = edge < 10 ? rim : enamel;
                }

                if (!string.IsNullOrEmpty(rows[r]))
                    drawn &= DrawText(pixels, width, new RectInt(0, y0, width, rowHeight), rows[r], letters[Mathf.Min(r, letters.Length - 1)], FontSize, 50f, 70f);
            }

            if (!drawn)
                Debug.LogWarning($"[Detail] Не удалось отрисовать текст в {path} (нужна видеокарта: Unity без -nographics) — таблички будут пустыми.");

            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var u = (float)x / width;
                var v = (float)y / height;
                var rust = Mathf.PerlinNoise(u * 9f + seed, v * 9f) * 0.6f + Mathf.PerlinNoise(u * 45f, v * 45f + seed) * 0.4f;
                var k = 1f - Smooth(0.55f, 0.85f, rust) * 0.5f;
                var c = pixels[y * width + x] * k;
                c.a = 1f;
                pixels[y * width + x] = c;
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply(false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 4;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
        }

        private static float Smooth(float edge0, float edge1, float x)
        {
            var t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static bool DrawText(Color[] pixels, int width, RectInt area, string text, Color letters, int fontSize, float padX, float padY)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                return false;

            font.RequestCharactersInTexture(text, fontSize, FontStyle.Bold);
            var source = font.material.mainTexture;
            if (source == null)
                return false;

            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var atlas = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
            atlas.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            atlas.Apply(false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            var textWidth = 0;
            foreach (var c in text)
            {
                if (font.GetCharacterInfo(c, out var info, fontSize, FontStyle.Bold))
                    textWidth += info.advance;
            }

            if (textWidth <= 0)
            {
                Object.DestroyImmediate(atlas);
                return false;
            }

            var scale = Mathf.Min((area.width - padX) / textWidth, (area.height - padY) / (fontSize * 0.75f));
            var penX = area.x + (area.width - textWidth * scale) * 0.5f;
            var baseline = area.y + area.height * 0.5f - fontSize * 0.36f * scale;

            foreach (var c in text)
            {
                if (!font.GetCharacterInfo(c, out var info, fontSize, FontStyle.Bold))
                    continue;

                var x0 = Mathf.FloorToInt(penX + info.minX * scale);
                var x1 = Mathf.CeilToInt(penX + info.maxX * scale);
                var y0 = Mathf.FloorToInt(baseline + info.minY * scale);
                var y1 = Mathf.CeilToInt(baseline + info.maxY * scale);
                for (var y = Mathf.Max(area.y, y0); y < Mathf.Min(area.yMax, y1); y++)
                {
                    var fy = Mathf.InverseLerp(baseline + info.minY * scale, baseline + info.maxY * scale, y + 0.5f);
                    for (var x = Mathf.Max(area.x, x0); x < Mathf.Min(area.xMax, x1); x++)
                    {
                        var fx = Mathf.InverseLerp(penX + info.minX * scale, penX + info.maxX * scale, x + 0.5f);
                        var uv = info.uvBottomLeft + (info.uvBottomRight - info.uvBottomLeft) * fx + (info.uvTopLeft - info.uvBottomLeft) * fy;
                        var coverage = atlas.GetPixelBilinear(uv.x, uv.y).a;
                        var index = y * width + x;
                        pixels[index] = Color.Lerp(pixels[index], letters, coverage);
                    }
                }

                penX += info.advance * scale;
            }

            Object.DestroyImmediate(atlas);
            return true;
        }
    }
}
