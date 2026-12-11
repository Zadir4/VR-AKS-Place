using UnityEditor;
using UnityEngine;

namespace VRRange.EditorTools
{
    /// <summary>Конфиги (WeaponConfig/AudioConfig), позы рук и префабы эффектов на Particle System.</summary>
    public static class AssetFactory
    {
        public const string WeaponConfigPath = P.SO + "/AKS74U_WeaponConfig.asset";
        public const string AudioConfigPath = P.SO + "/AudioConfig.asset";

        [MenuItem("Tools/VRRange/2. Configs, Hand Poses, VFX")]
        public static void Run()
        {
            P.EnsureAllFolders();
            CreateWeaponConfig();
            P.LoadOrCreateSO<AudioConfig>(AudioConfigPath);
            CreatePoses();
            CreateVfx();
            AssetDatabase.SaveAssets();
            Debug.Log("[VRRange] Configs, poses, VFX created");
        }

        public static WeaponConfig CreateWeaponConfig()
        {
            bool isNew = AssetDatabase.LoadAssetAtPath<WeaponConfig>(WeaponConfigPath) == null;
            var cfg = P.LoadOrCreateSO<WeaponConfig>(WeaponConfigPath);
            // Маска пули задаётся всегда (зависит от слоёв проекта), остальное — только при создании.
            int ignore = (1 << P.LayerWeapon) | (1 << P.LayerMagazine) | (1 << P.LayerCasing) | (1 << P.LayerPlayer) |
                         (1 << P.LayerPouch) | (1 << 5) | (1 << 2) | (1 << 1);
            cfg.hitMask = ~ignore;
            if (isNew) cfg.startMode = FireMode.Safe;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        public static WeaponConfig WeaponConfig => AssetDatabase.LoadAssetAtPath<WeaponConfig>(WeaponConfigPath);
        public static AudioConfig AudioConfig => AssetDatabase.LoadAssetAtPath<AudioConfig>(AudioConfigPath);

        // ── Позы рук ──
        public static HandPose Pose(string name) => AssetDatabase.LoadAssetAtPath<HandPose>($"{P.Poses}/{name}.asset");

        static void CreatePoses()
        {
            MakePose("Relaxed", 0.15f, 0.1f, 0.15f, 0.2f, 0.25f);
            MakePose("PistolGrip", 0.7f, 0.35f, 0.85f, 0.9f, 0.9f, true, 0.72f);
            MakePose("Handguard", 0.55f, 0.7f, 0.75f, 0.8f, 0.8f);
            MakePose("Stock", 0.6f, 0.8f, 0.85f, 0.85f, 0.85f);
            MakePose("Magazine", 0.5f, 0.6f, 0.65f, 0.7f, 0.7f);
            MakePose("ChargingHandle", 0.55f, 0.55f, 0.75f, 0.8f, 0.85f);
            MakePose("Selector", 0.45f, 0.2f, 0.6f, 0.75f, 0.8f);
        }

        static void MakePose(string name, float thumb, float index, float middle, float ring, float little, bool trigger = false, float pulled = 0.75f)
        {
            var p = P.LoadOrCreateSO<HandPose>($"{P.Poses}/{name}.asset");
            p.thumb = thumb; p.index = index; p.middle = middle; p.ring = ring; p.little = little;
            p.indexFollowsTrigger = trigger;
            p.indexTriggerPulled = pulled;
            EditorUtility.SetDirty(p);
        }

        // ── Эффекты ──
        public const string FlashPrefab = P.Prefabs + "/FX/FX_MuzzleFlash.prefab";
        public const string SmokePrefab = P.Prefabs + "/FX/FX_MuzzleSmoke.prefab";
        public const string ImpactSandPrefab = P.Prefabs + "/FX/FX_Impact_Sand.prefab";
        public const string ImpactWoodPrefab = P.Prefabs + "/FX/FX_Impact_Wood.prefab";
        public const string ImpactMetalPrefab = P.Prefabs + "/FX/FX_Impact_Metal.prefab";
        public const string ImpactStonePrefab = P.Prefabs + "/FX/FX_Impact_Stone.prefab";
        public const string RespawnPrefab = P.Prefabs + "/FX/FX_WeaponRespawn.prefab";

        static Material _puff, _puffAdd, _spark, _debris, _star, _flame;

        static void CreateVfx()
        {
            var puffTex = TextureFactory.SoftPuff();
            var sparkTex = TextureFactory.Spark();
            var debrisTex = TextureFactory.Debris();
            var starTex = TextureFactory.MuzzleStar();
            var flameTex = TextureFactory.FlameCone();
            TextureFactory.BulletHole();
            TextureFactory.Sand();
            TextureFactory.Pouch();

            _puff = MaterialFactory.Particle("M_FX_Puff", puffTex, false);
            _puffAdd = MaterialFactory.Particle("M_FX_PuffAdd", puffTex, true);
            _spark = MaterialFactory.Particle("M_FX_Spark", sparkTex, true);
            _debris = MaterialFactory.Particle("M_FX_Debris", debrisTex, false);
            _star = MaterialFactory.Particle("M_FX_MuzzleStar", starTex, true);
            _flame = MaterialFactory.Particle("M_FX_Flame", flameTex, true);

            BuildFlash();
            BuildSmoke();
            BuildImpact(ImpactSandPrefab, new Color(0.78f, 0.64f, 0.45f, 0.75f), new Color(0.6f, 0.48f, 0.32f), false, 16, 0.12f, 0.35f, 1.3f);
            BuildImpact(ImpactWoodPrefab, new Color(0.55f, 0.45f, 0.33f, 0.5f), new Color(0.45f, 0.3f, 0.16f), false, 6, 0.05f, 0.14f, 0.7f, splinters: true);
            BuildImpact(ImpactStonePrefab, new Color(0.62f, 0.58f, 0.52f, 0.55f), new Color(0.45f, 0.43f, 0.4f), false, 7, 0.06f, 0.18f, 0.9f);
            BuildImpact(ImpactMetalPrefab, new Color(0.6f, 0.58f, 0.55f, 0.35f), new Color(1f, 0.75f, 0.35f), true, 4, 0.04f, 0.1f, 0.5f);
            BuildRespawn();
        }

        static GameObject NewPS(string name, out ParticleSystem ps)
        {
            var go = new GameObject(name);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 0;
            return go;
        }

        static void Burst(ParticleSystem ps, int min, int max)
        {
            var em = ps.emission;
            em.enabled = true;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)min, (short)max) });
        }

        static ParticleSystem.MinMaxGradient Fade(Color c, float holdEnd = 0.25f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(c.a * 0.8f, holdEnd), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        static void Save(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        /// <summary>Вспышка: звезда (1–2 кадра) + небольшой конус огня вдоль оси ствола (+Z).</summary>
        static void BuildFlash()
        {
            // Корень — звезда; конус и боковые выбросы — дочерние системы (Play(true) запускает всё).
            var starGo = NewPS("FX_MuzzleFlash", out var star);
            var root = starGo;
            var m = star.main;
            m.duration = 0.05f;
            m.startLifetime = 0.028f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.17f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(1f, 0.85f, 0.6f, 1f);
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.maxParticles = 4;
            Burst(star, 2, 2);
            var sh = star.shape; sh.enabled = false;
            var sr = starGo.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Billboard;
            sr.sharedMaterial = _star;

            var coneGo = NewPS("FlameCone", out var cone);
            coneGo.transform.SetParent(root.transform, false);
            m = cone.main;
            m.duration = 0.05f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            m.startColor = new Color(1f, 0.7f, 0.35f, 1f);
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.maxParticles = 10;
            Burst(cone, 4, 6);
            sh = cone.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 14f;
            sh.radius = 0.005f;
            var cr = coneGo.GetComponent<ParticleSystemRenderer>();
            cr.renderMode = ParticleSystemRenderMode.Stretch;
            cr.velocityScale = 0.012f;
            cr.lengthScale = 2.2f;
            cr.sharedMaterial = _flame;

            // Боковые «лепестки» пламегасителя.
            var sideGo = NewPS("SidePuffs", out var side);
            sideGo.transform.SetParent(root.transform, false);
            m = side.main;
            m.duration = 0.05f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.02f, 0.035f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
            m.startColor = new Color(1f, 0.6f, 0.25f, 0.9f);
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.maxParticles = 8;
            Burst(side, 3, 4);
            sh = side.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 70f;
            sh.radius = 0.004f;
            var sr2 = sideGo.GetComponent<ParticleSystemRenderer>();
            sr2.renderMode = ParticleSystemRenderMode.Stretch;
            sr2.velocityScale = 0.01f;
            sr2.lengthScale = 1.5f;
            sr2.sharedMaterial = _flame;

            Save(root, FlashPrefab);
        }

        /// <summary>Дым: полупрозрачные клубы, медленно расходятся и поднимаются, гаснут за 1–1.5 с. Лимит частиц.</summary>
        static void BuildSmoke()
        {
            var go = NewPS("FX_MuzzleSmoke", out var ps);
            var m = ps.main;
            m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(0.82f, 0.8f, 0.76f, 0.22f);
            m.gravityModifier = -0.025f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 36;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.01f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 4f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(new Color(1f, 1f, 1f, 1f), 0.15f);
            var vel = ps.limitVelocityOverLifetime;
            vel.enabled = true;
            vel.limit = 0.25f;
            vel.dampen = 0.15f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _puff;
            Save(go, SmokePrefab);
        }

        static void BuildImpact(string path, Color dustColor, Color chipColor, bool sparks, int dustCount, float dustMin, float dustMax, float dustLife, bool splinters = false)
        {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            var ps = root.AddComponent<ParticleSystem>();
            // Корневая система — облачко (вдоль нормали, ось +Z).
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.playOnAwake = false;
            m.loop = false;
            m.duration = 0.5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(dustLife * 0.6f, dustLife);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(dustMin, dustMax);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = dustColor;
            m.gravityModifier = 0.08f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = dustCount + 4;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(dustCount * 0.7f), (short)dustCount) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 28f;
            sh.radius = 0.01f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.8f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(Color.white, 0.2f);
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true; lim.limit = 0.3f; lim.dampen = 0.2f;
            var rr = root.GetComponent<ParticleSystemRenderer>();
            rr.sharedMaterial = _puff;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rr.receiveShadows = false;

            // Осколки / щепки / искры.
            var chipsGo = NewPS("Chips", out var chips);
            chipsGo.transform.SetParent(root.transform, false);
            m = chips.main;
            m.duration = 0.3f;
            m.startLifetime = sparks ? new ParticleSystem.MinMaxCurve(0.12f, 0.3f) : new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            m.startSpeed = sparks ? new ParticleSystem.MinMaxCurve(3f, 8f) : new ParticleSystem.MinMaxCurve(1.5f, 4f);
            m.startSize = sparks ? new ParticleSystem.MinMaxCurve(0.006f, 0.012f) : new ParticleSystem.MinMaxCurve(splinters ? 0.008f : 0.006f, splinters ? 0.02f : 0.014f);
            m.startColor = chipColor;
            m.gravityModifier = sparks ? 0.6f : 1f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 16;
            Burst(chips, sparks ? 6 : 5, sparks ? 12 : 10);
            sh = chips.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = sparks ? 50f : 35f;
            sh.radius = 0.005f;
            var cr = chipsGo.GetComponent<ParticleSystemRenderer>();
            if (sparks || splinters)
            {
                cr.renderMode = ParticleSystemRenderMode.Stretch;
                cr.velocityScale = sparks ? 0.02f : 0.008f;
                cr.lengthScale = sparks ? 1f : 2.5f;
            }
            cr.sharedMaterial = sparks ? _spark : _debris;

            root.AddComponent<PooledLifetime>();
            Save(root, path);
        }

        static void BuildRespawn()
        {
            var go = NewPS("FX_WeaponRespawn", out var ps);
            var m = ps.main;
            m.duration = 0.6f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            m.startColor = new Color(1f, 0.85f, 0.55f, 0.5f);
            m.gravityModifier = -0.15f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 40;
            Burst(ps, 24, 30);
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(0.6f, 0.05f, 0.25f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(Color.white, 0.3f);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _puffAdd;
            go.AddComponent<PooledLifetime>();
            Save(go, RespawnPrefab);
        }
    }
}
