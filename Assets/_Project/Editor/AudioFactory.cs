using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace VRRange.EditorTools
{
    /// <summary>
    /// Звук: генерация заглушек, раскладка по слотам AudioConfig, AudioMixer (Master/Weapons/Ambient/UI).
    /// Слоты, в которых уже лежат «настоящие» клипы (не из Audio/Generated), не перезаписываются.
    /// </summary>
    public static class AudioFactory
    {
        public const string GenDir = P.Audio + "/Generated";
        public const string MixerPath = P.Audio + "/VRRangeMixer.mixer";

        [MenuItem("Tools/VRRange/3. Audio (placeholder sounds + mixer)")]
        public static void Run()
        {
            P.EnsureAllFolders();
            P.EnsureFolder(GenDir);
            GenerateAll();
            AssetDatabase.Refresh();
            AssignToConfig();
            CreateMixer();
            AssetDatabase.SaveAssets();
            Debug.Log("[VRRange] Audio done");
        }

        // ───────────────────── Генерация ─────────────────────

        static void GenerateAll()
        {
            Gen("shot", 4, Shot);
            Gen("shot_tail", 3, ShotTail);
            Gen("dry_click", 3, s => Click(s, 0.12f, 2400f, 0.02f, 0.5f));
            Gen("bolt_back", 2, BoltBack);
            Gen("bolt_forward", 3, BoltForward);
            Gen("mag_insert", 2, MagInsert);
            Gen("mag_release", 2, MagRelease);
            Gen("selector", 3, s => Click(s, 0.14f, 1500f, 0.035f, 0.9f));
            Gen("live_round_eject", 2, s => Tinkle(s, 0.35f, 2400f, 2));
            Gen("casing_metal", 4, s => Tinkle(s, 0.55f, 3000f, 3));
            Gen("casing_sand", 3, CasingSand);
            Gen("weapon_impact_light", 3, s => Knock(s, 0.25f, 700f, 0.05f, 0.6f));
            Gen("weapon_impact_heavy", 3, WeaponHeavy);
            Gen("weapon_impact_sand", 2, s => Thud(s, 0.35f, 350f, 0.07f));
            Gen("mag_impact_light", 3, s => Knock(s, 0.2f, 420f, 0.03f, 0.3f));
            Gen("mag_impact_heavy", 2, s => Knock(s, 0.35f, 300f, 0.06f, 0.5f, true));
            Gen("hit_metal", 3, HitMetal);
            Gen("hit_wood", 3, s => Thud(s, 0.3f, 900f, 0.05f, 180f));
            Gen("hit_paper", 2, s => Thud(s, 0.2f, 1800f, 0.03f));
            Gen("hit_sand", 3, s => Thud(s, 0.35f, 600f, 0.08f));
            Gen("hit_stone", 2, s => Knock(s, 0.3f, 900f, 0.02f, 0.2f, true));
            Gen("grab", 2, s => Rustle(s, 0.3f));
            Gen("pouch", 2, s => Rustle(s, 0.35f, true));
            Gen("respawn", 1, Whoosh);
            Gen("ui_click", 1, s => Click(s, 0.04f, 3200f, 0.008f, 0.4f));
            Gen("wind_gust", 3, WindGust);
            WindLoop();
        }

        static void Gen(string name, int variants, Func<int, float[]> f)
        {
            for (int v = 1; v <= variants; v++)
            {
                string path = $"{GenDir}/{name}_{v:00}.wav";
                var data = f(name.GetHashCode() * 31 + v * 7919);
                AudioSynth.WriteWav(path, data);
            }
        }

        static float[] Shot(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.6f);
            s.NoiseBurst(b, 0f, 0.0002f, 0.0035f, 1.6f, 14000f, 2500f, 0.02f);   // треск
            s.NoiseBurst(b, 0f, 0.0005f, 0.035f, 1.4f, 3500f, 120f);              // тело
            s.NoiseBurst(b, 0.002f, 0.002f, 0.11f, 0.8f, 900f);                   // средние
            s.Tone(b, 0f, s.Rnd(52f, 66f), 0.11f, 1.3f, 1.2f, 0.001f);            // удар по груди
            s.Tone(b, 0f, s.Rnd(95f, 120f), 0.06f, 0.6f, 0.8f, 0.001f);
            AudioSynth.SoftClip(b, 2.2f);
            AudioSynth.Normalize(b, 0.97f);
            AudioSynth.Fade(b, 0f, 0.08f);
            return b;
        }

        static float[] ShotTail(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(2.2f);
            s.NoiseBurst(b, 0f, 0.04f, 0.5f, 0.8f, 700f, 60f);
            // Отражения от дальних склонов.
            float t = s.Rnd(0.18f, 0.3f), g = 0.55f;
            for (int i = 0; i < 4; i++)
            {
                s.NoiseBurst(b, t, 0.03f, 0.18f + i * 0.08f, g, 900f - i * 150f, 80f);
                s.Tone(b, t, s.Rnd(45f, 70f), 0.15f, g * 0.6f, 0.5f, 0.01f);
                t += s.Rnd(0.25f, 0.45f);
                g *= 0.55f;
            }
            AudioSynth.Lowpass(b, 1400f);
            AudioSynth.Normalize(b, 0.8f);
            AudioSynth.Fade(b, 0.01f, 0.4f);
            return b;
        }

        static float[] Click(int seed, float len, float freq, float decay, float body)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(len);
            s.NoiseBurst(b, 0f, 0.0002f, 0.002f, 1f, 12000f, 2000f, 0.01f);
            s.Metal(b, 0f, freq * s.Rnd(0.9f, 1.1f), decay, 0.7f, 4, 0.8f);
            if (body > 0) s.Tone(b, 0f, s.Rnd(180f, 260f), 0.015f, body * 0.5f);
            AudioSynth.Normalize(b, 0.8f);
            AudioSynth.Fade(b, 0f, 0.01f);
            return b;
        }

        static float[] BoltBack(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.4f);
            s.NoiseBurst(b, 0f, 0.002f, 0.01f, 0.6f, 9000f, 1500f, 0.03f);
            s.NoiseBurst(b, 0.01f, 0.12f, 0.08f, 0.35f, 5000f, 1200f, 0.25f);      // скольжение
            s.Metal(b, 0.22f, s.Rnd(900f, 1100f), 0.05f, 0.9f, 5, 0.9f);        // удар в задний упор
            AudioSynth.Normalize(b, 0.85f);
            AudioSynth.Fade(b, 0f, 0.03f);
            return b;
        }

        static float[] BoltForward(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.35f);
            s.NoiseBurst(b, 0f, 0.01f, 0.02f, 0.25f, 6000f, 1500f, 0.05f);
            s.Metal(b, 0.045f, s.Rnd(700f, 850f), 0.07f, 1f, 6, 1f);
            s.Tone(b, 0.045f, s.Rnd(110f, 140f), 0.04f, 0.6f, 0.5f);
            s.NoiseBurst(b, 0.045f, 0.0003f, 0.015f, 0.8f, 7000f, 400f, 0.05f);
            AudioSynth.SoftClip(b, 1.5f);
            AudioSynth.Normalize(b, 0.9f);
            AudioSynth.Fade(b, 0f, 0.04f);
            return b;
        }

        static float[] MagInsert(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.3f);
            s.Knock(b, 0f, 380f, 0.03f, 0.6f);
            s.Metal(b, 0.06f, s.Rnd(1300f, 1600f), 0.035f, 0.9f, 4, 0.9f);
            AudioSynth.Normalize(b, 0.85f);
            AudioSynth.Fade(b, 0f, 0.03f);
            return b;
        }

        static float[] MagRelease(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.35f);
            s.Metal(b, 0f, s.Rnd(1500f, 1800f), 0.025f, 0.8f, 4, 0.8f);
            s.NoiseBurst(b, 0.02f, 0.03f, 0.05f, 0.25f, 3000f, 500f, 0.15f);
            s.Knock(b, 0.09f, 300f, 0.03f, 0.35f);
            AudioSynth.Normalize(b, 0.8f);
            AudioSynth.Fade(b, 0f, 0.03f);
            return b;
        }

        static float[] Tinkle(int seed, float len, float freq, int bounces)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(len);
            float t = 0f, g = 1f;
            for (int i = 0; i < bounces; i++)
            {
                s.Metal(b, t, freq * s.Rnd(0.9f, 1.2f), 0.09f, g, 5, 1.1f);
                t += s.Rnd(0.06f, 0.12f) * (1f - i * 0.2f);
                g *= s.Rnd(0.35f, 0.55f);
            }
            AudioSynth.Normalize(b, 0.7f);
            AudioSynth.Fade(b, 0f, 0.05f);
            return b;
        }

        static float[] CasingSand(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.15f);
            s.NoiseBurst(b, 0f, 0.001f, 0.015f, 0.8f, 2500f, 200f);
            s.Metal(b, 0f, s.Rnd(2600f, 3200f), 0.012f, 0.25f, 3, 0.6f);
            AudioSynth.Normalize(b, 0.5f);
            AudioSynth.Fade(b, 0f, 0.02f);
            return b;
        }

        static float[] Knock(int seed, float len, float freq, float decay, float metal, bool heavy = false)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(len);
            s.Knock(b, 0f, freq, decay, 1f);
            if (metal > 0) s.Metal(b, 0f, freq * 2.7f, decay * 1.5f, metal, 4, 0.7f);
            if (heavy) s.NoiseBurst(b, 0f, 0.001f, 0.05f, 0.4f, 1200f, 60f);
            AudioSynth.Normalize(b, 0.85f);
            AudioSynth.Fade(b, 0f, 0.03f);
            return b;
        }

        static float[] WeaponHeavy(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.7f);
            s.Knock(b, 0f, 160f, 0.06f, 1f);
            s.Metal(b, 0f, s.Rnd(420f, 520f), 0.16f, 0.9f, 6, 0.9f);
            s.Metal(b, s.Rnd(0.04f, 0.08f), s.Rnd(650f, 800f), 0.08f, 0.45f, 5, 0.8f);
            s.NoiseBurst(b, 0f, 0.001f, 0.06f, 0.5f, 2500f, 80f);
            AudioSynth.SoftClip(b, 1.4f);
            AudioSynth.Normalize(b, 0.9f);
            AudioSynth.Fade(b, 0f, 0.08f);
            return b;
        }

        static float[] Thud(int seed, float len, float lp, float decay, float tone = 0f)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(len);
            s.NoiseBurst(b, 0f, 0.001f, decay, 1f, lp, 40f);
            if (tone > 0) s.Tone(b, 0f, tone * s.Rnd(0.9f, 1.1f), decay * 0.8f, 0.7f, 0.3f);
            AudioSynth.Normalize(b, 0.85f);
            AudioSynth.Fade(b, 0f, 0.03f);
            return b;
        }

        static float[] HitMetal(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(1.2f);
            s.NoiseBurst(b, 0f, 0.0002f, 0.004f, 1f, 12000f, 1500f, 0.02f);
            float f = s.Rnd(520f, 680f);
            s.Tone(b, 0f, f, 0.55f, 0.9f);
            s.Tone(b, 0f, f * 2.41f, 0.35f, 0.55f);
            s.Tone(b, 0f, f * 4.03f, 0.22f, 0.35f);
            s.Tone(b, 0f, f * 5.97f, 0.12f, 0.2f);
            s.Tone(b, 0f, f * 1.51f, 0.4f, 0.25f);
            AudioSynth.Normalize(b, 0.9f);
            AudioSynth.Fade(b, 0f, 0.1f);
            return b;
        }

        static float[] Rustle(int seed, float len, bool velcro = false)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(len);
            int n = velcro ? 9 : 4;
            for (int i = 0; i < n; i++)
                s.NoiseBurst(b, s.Rnd(0f, len * 0.6f), 0.01f, velcro ? 0.012f : 0.05f, s.Rnd(0.3f, 0.7f), velcro ? 5000f : 2500f, 400f, 0.12f);
            s.Knock(b, len * 0.15f, 500f, 0.02f, 0.25f);
            AudioSynth.Normalize(b, 0.55f);
            AudioSynth.Fade(b, 0.01f, 0.04f);
            return b;
        }

        static float[] Whoosh(int seed)
        {
            var s = new AudioSynth(seed);
            var b = AudioSynth.Buffer(0.7f);
            s.NoiseBurst(b, 0f, 0.3f, 0.15f, 0.8f, 2000f, 300f);
            s.Tone(b, 0.25f, 880f, 0.3f, 0.15f);
            AudioSynth.Normalize(b, 0.5f);
            AudioSynth.Fade(b, 0.02f, 0.1f);
            return b;
        }

        static float[] WindGust(int seed)
        {
            var s = new AudioSynth(seed);
            float len = 4f;
            var b = AudioSynth.Buffer(len);
            // Плавная огибающая «порыва» и медленно гуляющий полосовой фильтр.
            float lp = 0f, hp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)AudioSynth.Rate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / len));
                env *= env;
                float cutoff = 500f + 900f * env + 200f * Mathf.PerlinNoise(t * 1.3f, seed * 0.001f);
                float a = AudioSynth.OnePole(cutoff);
                lp += a * (s.Noise() - lp);
                hp += AudioSynth.OnePole(150f) * (lp - hp);
                b[i] = (lp - hp) * env;
            }
            AudioSynth.Normalize(b, 0.6f);
            return b;
        }

        /// <summary>Бесшовный стерео-луп ветра 24 с (концы сведены кроссфейдом).</summary>
        static void WindLoop()
        {
            const float len = 24f, xf = 3f;
            int n = (int)((len + xf) * AudioSynth.Rate);
            var l = new float[n];
            var r = new float[n];
            var s = new AudioSynth(12345);
            float lpL = 0, lpR = 0, hpL = 0, hpR = 0, rumbleL = 0, rumbleR = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)AudioSynth.Rate;
                float mod = 0.55f + 0.45f * Mathf.PerlinNoise(t * 0.18f, 3.3f);
                float cutoff = 250f + 700f * Mathf.PerlinNoise(t * 0.25f, 7.1f);
                float a = AudioSynth.OnePole(cutoff);
                lpL += a * (s.Noise() - lpL);
                lpR += a * (s.Noise() - lpR);
                hpL += AudioSynth.OnePole(90f) * (lpL - hpL);
                hpR += AudioSynth.OnePole(90f) * (lpR - hpR);
                rumbleL += AudioSynth.OnePole(80f) * (s.Noise() - rumbleL);
                rumbleR += AudioSynth.OnePole(80f) * (s.Noise() - rumbleR);
                float panMod = 0.15f * (Mathf.PerlinNoise(t * 0.3f, 11f) - 0.5f);
                l[i] = ((lpL - hpL) * (1f + panMod) + rumbleL * 2.5f) * mod;
                r[i] = ((lpR - hpR) * (1f - panMod) + rumbleR * 2.5f) * mod;
            }
            // Кроссфейд: хвост (после len) плавно накладывается на начало.
            int total = (int)(len * AudioSynth.Rate), x = (int)(xf * AudioSynth.Rate);
            var outL = new float[total];
            var outR = new float[total];
            for (int i = 0; i < total; i++)
            {
                outL[i] = l[i];
                outR[i] = r[i];
                if (i < x)
                {
                    float k = i / (float)x;
                    float eqIn = Mathf.Sin(k * Mathf.PI * 0.5f), eqOut = Mathf.Cos(k * Mathf.PI * 0.5f);
                    outL[i] = l[i] * eqIn + l[total + i] * eqOut;
                    outR[i] = r[i] * eqIn + r[total + i] * eqOut;
                }
            }
            AudioSynth.Normalize(outL, 0.5f);
            AudioSynth.Normalize(outR, 0.5f);
            var inter = new float[total * 2];
            for (int i = 0; i < total; i++) { inter[i * 2] = outL[i]; inter[i * 2 + 1] = outR[i]; }
            AudioSynth.WriteWav($"{GenDir}/wind_loop_01.wav", inter, 2);
        }

        // ───────────────────── Раскладка по слотам ─────────────────────

        static AudioClip[] Clips(string name)
        {
            var list = new List<AudioClip>();
            for (int v = 1; v <= 8; v++)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{GenDir}/{name}_{v:00}.wav");
                if (c != null) list.Add(c);
            }
            return list.ToArray();
        }

        static bool IsPlaceholderOrEmpty(SoundEvent e) =>
            e.clips == null || e.clips.Length == 0 || e.clips.All(c => c == null || AssetDatabase.GetAssetPath(c).StartsWith(GenDir));

        static void Fill(SoundEvent e, string name)
        {
            if (e == null || !IsPlaceholderOrEmpty(e)) return;
            e.clips = Clips(name);
        }

        static void AssignToConfig()
        {
            ConfigureImporters();
            var cfg = P.LoadOrCreateSO<AudioConfig>(AssetFactory.AudioConfigPath);
            Fill(cfg.shot, "shot");
            Fill(cfg.shotTail, "shot_tail");
            Fill(cfg.dryFire, "dry_click");
            Fill(cfg.boltBack, "bolt_back");
            Fill(cfg.boltForward, "bolt_forward");
            Fill(cfg.magInsert, "mag_insert");
            Fill(cfg.magRelease, "mag_release");
            Fill(cfg.selectorSwitch, "selector");
            Fill(cfg.liveRoundEject, "live_round_eject");
            Fill(cfg.weaponGrab, "grab");
            Fill(cfg.magazineFromPouch, "pouch");
            Fill(cfg.weaponRespawn, "respawn");
            Fill(cfg.hitMetal, "hit_metal");
            Fill(cfg.hitWood, "hit_wood");
            Fill(cfg.hitPaper, "hit_paper");
            Fill(cfg.hitSand, "hit_sand");
            Fill(cfg.hitStone, "hit_stone");
            Fill(cfg.windLoop, "wind_loop");
            Fill(cfg.windGusts, "wind_gust");
            Fill(cfg.uiClick, "ui_click");

            FillImpacts(cfg.weaponImpacts, "weapon_impact_light", "weapon_impact_heavy", "weapon_impact_sand");
            FillImpacts(cfg.magazineImpacts, "mag_impact_light", "mag_impact_heavy", "weapon_impact_sand");
            FillImpacts(cfg.casingImpacts, "casing_metal", "casing_metal", "casing_sand");
            FillImpacts(cfg.liveRoundImpacts, "casing_metal", "casing_metal", "casing_sand");
            cfg.casingImpacts.defaultLight.volume = 0.5f;
            cfg.casingImpacts.defaultHeavy.volume = 0.8f;
            cfg.liveRoundImpacts.defaultLight.volume = 0.6f;
            EditorUtility.SetDirty(cfg);
        }

        static void FillImpacts(ImpactSoundProfile p, string light, string heavy, string sand)
        {
            Fill(p.defaultLight, light);
            Fill(p.defaultHeavy, heavy);
            if (p.defaultLight.maxDistance < 10f) p.defaultLight.maxDistance = 15f;
            if (p.defaultHeavy.maxDistance < 10f) p.defaultHeavy.maxDistance = 25f;
            if (p.perSurface == null || p.perSurface.Length == 0)
                p.perSurface = new[] { new SurfaceSounds { surface = SurfaceType.Sand } };
            foreach (var s in p.perSurface)
            {
                if (s.surface != SurfaceType.Sand) continue;
                Fill(s.light, sand);
                Fill(s.heavy, sand);
                s.light.maxDistance = s.heavy.maxDistance = 15f;
            }
        }

        static void ConfigureImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { GenDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (AudioImporter)AssetImporter.GetAtPath(path);
                bool loop = path.Contains("wind_loop");
                var st = imp.defaultSampleSettings;
                st.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                st.compressionFormat = AudioCompressionFormat.Vorbis;
                st.quality = 0.7f;
                st.preloadAudioData = true;
                imp.defaultSampleSettings = st;
                imp.forceToMono = !loop;
                imp.loadInBackground = loop;
                imp.SaveAndReimport();
            }
        }

        // ───────────────────── AudioMixer ─────────────────────

        /// <summary>
        /// Создание AudioMixer через внутренний API редактора (публичного нет).
        /// Если не удалось — AudioManager работает без микшера, шаг описан в SETUP.md.
        /// </summary>
        public static AudioMixer CreateMixer()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null && existing.FindMatchingGroups("Weapons").Length > 0) return existing;
            try
            {
                var asm = typeof(UnityEditor.Editor).Assembly;
                var ctrlType = asm.GetType("UnityEditor.Audio.AudioMixerController");
                var groupType = asm.GetType("UnityEditor.Audio.AudioMixerGroupController");
                const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

                var create = ctrlType.GetMethod("CreateMixerControllerAtPath", all);
                var controller = existing != null ? (object)existing : create.Invoke(null, new object[] { MixerPath });
                var master = ctrlType.GetProperty("masterGroup", all).GetValue(controller);
                var createGroup = ctrlType.GetMethods(all).First(m => m.Name == "CreateNewGroup" && m.GetParameters().Length == 2);
                var addChild = ctrlType.GetMethods(all).First(m => m.Name == "AddChildToParent");

                var groups = new Dictionary<string, object> { { "Master", master } };
                foreach (var name in new[] { "Weapons", "Ambient", "UI" })
                {
                    var g = createGroup.Invoke(controller, new object[] { name, false });
                    addChild.Invoke(controller, new[] { g, master });
                    groups[name] = g;
                }

                // Экспонируем громкость каждой группы.
                var pathType = asm.GetType("UnityEditor.Audio.AudioGroupParameterPath");
                var getVolGuid = groupType.GetMethod("GetGUIDForVolume", all);
                var addExposed = ctrlType.GetMethods(all).First(m => m.Name == "AddExposedParameter");
                foreach (var kv in groups)
                {
                    var guid = getVolGuid.Invoke(kv.Value, null);
                    var paramPath = Activator.CreateInstance(pathType, kv.Value, guid);
                    addExposed.Invoke(controller, new[] { paramPath });
                }

                // Переименовываем экспонированные параметры.
                var exposedProp = ctrlType.GetProperty("exposedParameters", all);
                var arr = (Array)exposedProp.GetValue(controller);
                var elemType = arr.GetType().GetElementType();
                var guidField = elemType.GetField("guid", all);
                var nameField = elemType.GetField("name", all);
                foreach (var kv in groups)
                {
                    var guid = getVolGuid.Invoke(kv.Value, null);
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var el = arr.GetValue(i);
                        if (!guidField.GetValue(el).Equals(guid)) continue;
                        nameField.SetValue(el, kv.Key + "Volume");
                        arr.SetValue(el, i);
                    }
                }
                exposedProp.SetValue(controller, arr);
                EditorUtility.SetDirty((UnityEngine.Object)controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[VRRange] AudioMixer created");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VRRange] AudioMixer creation failed: " + e);
            }
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        }

        public static AudioMixerGroup Group(string name)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) return null;
            var g = mixer.FindMatchingGroups(name);
            return g.FirstOrDefault(x => x.name == name);
        }
    }

    static class AudioSynthExt
    {
        /// <summary>Глухой удар: короткий низкий тон + приглушённый шум.</summary>
        public static void Knock(this AudioSynth s, float[] b, float start, float freq, float decay, float gain)
        {
            s.Tone(b, start, freq * s.Rnd(0.92f, 1.08f), decay, gain, 0.6f);
            s.NoiseBurst(b, start, 0.0005f, decay * 0.6f, gain * 0.6f, freq * 6f, 50f);
        }
    }
}
