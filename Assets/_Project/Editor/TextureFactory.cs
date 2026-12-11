using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRRange.EditorTools
{
    /// <summary>Процедурные текстуры для эффектов (вспышка, дым, искры, дырка от пули, песок).</summary>
    public static class TextureFactory
    {
        public static Texture2D MuzzleStar() => Make("T_MuzzleStar", 256, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f;
            float r = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Atan2(y, x);
            // Звезда: лучи разной длины + яркое ядро.
            float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 3.5f)), 18f) * 0.9f + Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f + 0.7f)), 30f) * 0.7f;
            float core = Mathf.Exp(-r * r * 26f);
            float glow = Mathf.Exp(-r * 4.5f) * 0.5f;
            float rayFall = Mathf.Clamp01(1f - r) ;
            float i = Mathf.Clamp01(core + glow + rays * rayFall * rayFall);
            var c = Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.95f, 0.75f), Mathf.Clamp01(core * 1.5f + 0.2f));
            return new Color(c.r, c.g, c.b, i);
        });

        public static Texture2D FlameCone() => Make("T_FlameCone", 128, (u, v) =>
        {
            // Вытянутое пламя: ярко у основания (v=0), к концу тает.
            float x = (u * 2f - 1f);
            float width = Mathf.Lerp(0.55f, 0.1f, v);
            float side = Mathf.Clamp01(1f - Mathf.Abs(x) / Mathf.Max(0.05f, width));
            float len = Mathf.Pow(1f - v, 1.4f);
            float n = 0.75f + 0.25f * Mathf.PerlinNoise(u * 9f, v * 4f);
            float i = side * side * len * n;
            var c = Color.Lerp(new Color(1f, 0.35f, 0.05f), new Color(1f, 0.9f, 0.6f), side * (1f - v));
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(i * 1.4f));
        });

        public static Texture2D SoftPuff() => Make("T_SoftPuff", 128, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f;
            float r = Mathf.Sqrt(x * x + y * y);
            float n = Mathf.PerlinNoise(u * 5f + 3.1f, v * 5f + 1.7f) * 0.6f + Mathf.PerlinNoise(u * 11f, v * 11f) * 0.4f;
            float a = Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r);
            a *= Mathf.Lerp(0.55f, 1f, n);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.3f));
        });

        public static Texture2D Spark() => Make("T_Spark", 64, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f;
            float r = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Exp(-r * r * 9f);
            return new Color(1f, 1f, 1f, a);
        });

        public static Texture2D Debris() => Make("T_Debris", 64, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f;
            float r = Mathf.Sqrt(x * x + y * y);
            float a = r < 0.55f ? 1f : Mathf.Clamp01((0.8f - r) * 4f);
            return new Color(1f, 1f, 1f, a);
        });

        public static Texture2D BulletHole() => Make("T_BulletHole", 128, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f;
            float r = Mathf.Sqrt(x * x + y * y);
            float ang = Mathf.Atan2(y, x);
            float jag = 0.06f * Mathf.Sin(ang * 7f) + 0.04f * Mathf.Sin(ang * 13f + 1.3f);
            float hole = r < 0.22f + jag * 0.5f ? 1f : 0f;
            float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.33f - jag) * 6f);
            float scorch = Mathf.Clamp01(1f - r / (0.85f + jag)) * 0.55f;
            float a = Mathf.Max(hole, Mathf.Max(ring * 0.9f, scorch));
            float shade = hole > 0.5f ? 0.02f : Mathf.Lerp(0.12f, 0.28f, ring);
            return new Color(shade, shade * 0.95f, shade * 0.9f, Mathf.Clamp01(a));
        });

        public static Texture2D Sand() => Make("T_Sand", 512, (u, v) =>
        {
            // Тайлящийся песок: периодический шум через тор.
            float n1 = TileNoise(u, v, 8f, 0.1f);
            float n2 = TileNoise(u, v, 32f, 5.3f);
            float n3 = TileNoise(u, v, 96f, 9.7f);
            float ripples = 0.5f + 0.5f * Mathf.Sin((u * 12f + n1 * 1.5f) * Mathf.PI * 2f);
            float k = n1 * 0.45f + n2 * 0.3f + n3 * 0.15f + ripples * 0.1f;
            var dark = new Color(0.70f, 0.56f, 0.38f);
            var light = new Color(0.92f, 0.80f, 0.60f);
            var c = Color.Lerp(dark, light, k);
            return new Color(c.r, c.g, c.b, 1f);
        }, true, false);

        public static Texture2D Pouch() => Make("T_PouchGrid", 64, (u, v) =>
        {
            float e = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            float a = e < 0.06f ? 1f : 0.35f;
            return new Color(1f, 1f, 1f, a);
        });

        static float TileNoise(float u, float v, float freq, float seed)
        {
            // Периодичный шум: смешиваем 4 сдвинутые выборки.
            float a = Mathf.PerlinNoise(u * freq + seed, v * freq + seed);
            float b = Mathf.PerlinNoise((u - 1f) * freq + seed, v * freq + seed);
            float c = Mathf.PerlinNoise(u * freq + seed, (v - 1f) * freq + seed);
            float d = Mathf.PerlinNoise((u - 1f) * freq + seed, (v - 1f) * freq + seed);
            float ab = Mathf.Lerp(a, b, u);
            float cd = Mathf.Lerp(c, d, u);
            return Mathf.Lerp(ab, cd, v);
        }

        static Texture2D Make(string name, int size, System.Func<float, float, Color> f, bool repeat = false, bool alpha = true)
        {
            string path = $"{P.Textures}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = alpha;
            imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            imp.sRGBTexture = true;
            imp.maxTextureSize = size;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Копия карты нормалей стороннего ассета с правильным импортом (оригинал не трогаем).</summary>
        public static Texture2D NormalCopy(string sourcePath)
        {
            if (!File.Exists(sourcePath)) return null;
            P.EnsureFolder(P.Textures + "/Normals");
            string dst = $"{P.Textures}/Normals/{Path.GetFileName(sourcePath)}";
            if (!File.Exists(dst))
            {
                AssetDatabase.CopyAsset(sourcePath, dst);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
            if (imp != null && (imp.textureType != TextureImporterType.NormalMap || imp.maxTextureSize != 1024))
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }
    }
}
