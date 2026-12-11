using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRange.EditorTools
{
    /// <summary>Собственные URP-материалы проекта (исходные материалы ассетов не изменяются).</summary>
    public static class MaterialFactory
    {
        public const string LitShader = "Universal Render Pipeline/Lit";
        public const string UnlitShader = "Universal Render Pipeline/Unlit";
        public const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static void ClearCache() => Cache.Clear();

        static Material Get(string name, string shader)
        {
            if (Cache.TryGetValue(name, out var m) && m != null) return m;
            string path = $"{P.Materials}/{name}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (m == null)
            {
                m = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh) m.shader = sh;
            Cache[name] = m;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Lit(string name, Color color, float metallic, float smoothness, Texture2D baseMap = null, Texture2D normal = null, Vector2? tiling = null, float normalScale = 1f)
        {
            var m = Get(name, LitShader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetTexture("_BaseMap", baseMap);
            var t = tiling ?? Vector2.one;
            m.SetTextureScale("_BaseMap", t);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", t);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }
            m.enableInstancing = true;
            return m;
        }

        static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
        }

        public static Material Particle(string name, Texture2D tex, bool additive, Color? color = null)
        {
            var m = Get(name, ParticleShader);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color ?? Color.white);
            MakeTransparent(m, additive);
            m.enableInstancing = true;
            return m;
        }

        public static Material UnlitTransparent(string name, Texture2D tex, Color color)
        {
            var m = Get(name, UnlitShader);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            MakeTransparent(m, false);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Материал по текстурам из «Assaut Textures» (база + копия нормалей).</summary>
        public static Material FromTextureSet(string name, string folder, string prefix, float metallic, float smoothness, Vector2? tiling = null)
        {
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{P.TexRoot}/{folder}/{prefix}_Base_color.png");
            var normal = TextureFactory.NormalCopy($"{P.TexRoot}/{folder}/{prefix}_Normal_OpenGL.png");
            return Lit(name, Color.white, metallic, smoothness, baseMap, normal, tiling);
        }

        // ── Оружие ──
        public static Material WeaponMaterialFor(string fbxMaterialName)
        {
            switch (fbxMaterialName)
            {
                case "h-190": return Lit("M_AK_Blued", new Color(0.075f, 0.075f, 0.08f), 0.65f, 0.48f);
                case "stell": return Lit("M_AK_Steel", new Color(0.36f, 0.37f, 0.39f), 0.9f, 0.6f);
                case "copper": return Lit("M_AK_Copper", new Color(0.74f, 0.45f, 0.24f), 1f, 0.68f);
                case "bakelite (orange)": return Lit("M_AK_MagBakelite", new Color(0.40f, 0.16f, 0.075f), 0f, 0.58f);
                case "bakelite (red)": return Lit("M_AK_GripBakelite", new Color(0.30f, 0.10f, 0.055f), 0f, 0.52f);
                case "wood (walnut)": return Lit("M_AK_Wood", new Color(0.38f, 0.17f, 0.075f), 0f, 0.45f);
                default: return Lit("M_AK_Blued", new Color(0.075f, 0.075f, 0.08f), 0.65f, 0.48f);
            }
        }

        public static Material CasingMaterial() => Lit("M_Casing_Lacquer", new Color(0.36f, 0.31f, 0.17f), 0.75f, 0.62f);
        public static Material Glove() => Lit("M_Glove", new Color(0.13f, 0.12f, 0.10f), 0f, 0.3f);
    }
}
