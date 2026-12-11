using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VRRange.EditorTools
{
    /// <summary>
    /// Префабы: АКС-74У, магазин, гильза/патрон, дырка от пули, руки, подсумок, мишени, окружение, меню.
    /// Модели сторонних ассетов не изменяются: оружие собирается из их мешей с собственными материалами,
    /// мишени/полигон/ящик — Prefab Variant'ы FBX с переопределёнными материалами и коллайдерами.
    /// </summary>
    public static class PrefabFactory
    {
        public const string WeaponPath = P.Prefabs + "/AKS74U.prefab";
        public const string MagazinePath = P.Prefabs + "/Magazine_AK74.prefab";
        public const string CasingPath = P.Prefabs + "/Casing_545.prefab";
        public const string LiveRoundPath = P.Prefabs + "/LiveRound_545.prefab";
        public const string DecalPath = P.Prefabs + "/Decal_BulletHole.prefab";
        public const string HandLeftPath = P.Prefabs + "/Hand_Left.prefab";
        public const string HandRightPath = P.Prefabs + "/Hand_Right.prefab";
        public const string PouchPath = P.Prefabs + "/MagazinePouch.prefab";
        public const string TargetGongPath = P.Prefabs + "/Target_Gong.prefab";
        public const string TargetPaperPath = P.Prefabs + "/Target_Paper.prefab";
        public const string PolygonPath = P.Prefabs + "/Env_Polygon.prefab";
        public const string TablePath = P.Prefabs + "/Env_Table.prefab";
        public const string MenuPath = P.Prefabs + "/SettingsMenu.prefab";
        public const string FxDir = P.Prefabs + "/FX";

        // Модель АКС: ствол вдоль −X модели, правая сторона +Z, масштаб ×10.
        static readonly Quaternion ModelRot = Quaternion.Euler(0f, 90f, 0f);
        const float ModelScale = 0.1f;

        [MenuItem("Tools/VRRange/4. Prefabs")]
        public static void Run()
        {
            P.EnsureAllFolders();
            MaterialFactory.ClearCache();
            BuildCasing(CasingPath, "54539 case", 0.0395f, ImpactProfileKind.Casing, 0.012f);
            BuildCasing(LiveRoundPath, "54539", 0.057f, ImpactProfileKind.LiveRound, 0.02f);
            BuildDecal();
            var magPose = BuildWeapon();
            BuildMagazine(magPose);
            BuildHand(P.LeftHandFbx, HandLeftPath);
            BuildHand(P.RightHandFbx, HandRightPath);
            BuildPouch();
            BuildTargets();
            BuildEnvironment();
            BuildMenu();
            AssetDatabase.SaveAssets();
            Debug.Log("[VRRange] Prefabs built");
        }

        // ───────────────────────── Оружие ─────────────────────────

        /// <summary>Поза меша магазина относительно гнезда + габариты (для префаба магазина).</summary>
        public struct MagGeometry
        {
            public Vector3 meshPos;
            public Quaternion meshRot;
            public Vector3 meshScale;
            public Mesh fullMesh, emptyMesh;
            public Material[] fullMats, emptyMats;
        }

        static GameObject LoadModel(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (m == null) throw new System.Exception("[VRRange] Модель не найдена: " + path);
            return m;
        }

        static Material[] OwnWeaponMaterials(Renderer r) =>
            r.sharedMaterials.Select(m => MaterialFactory.WeaponMaterialFor(m != null ? m.name : "")).ToArray();

        static GameObject CopyPart(Transform src, Transform parent, string name = null)
        {
            var go = EU.Child(parent, name ?? src.name);
            go.transform.localPosition = src.localPosition;
            go.transform.localRotation = src.localRotation;
            go.transform.localScale = src.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = OwnWeaponMaterials(src.GetComponent<MeshRenderer>());
            return go;
        }

        static MagGeometry BuildWeapon()
        {
            var cfg = AssetFactory.WeaponConfig;
            var audioCfg = AssetFactory.AudioConfig;
            var src = Object.Instantiate(LoadModel(P.AksFbx));
            src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform Part(string n) => src.transform.Find(n);

            int L = P.LayerWeapon;
            var root = new GameObject("AKS74U") { layer = L };

            // Точка вращения отдачи — у пистолетной рукоятки (там, где кисть).
            Vector3 M(float x, float y, float z) => ModelRot * new Vector3(x, y, z) * ModelScale;
            // Центр кулака (поза grip контроллера) — на оси рукоятки ~4 см ниже ствольной коробки.
            Vector3 gripAnchor = M(0.88f, -0.55f, 0f);

            var pivot = EU.Child(root.transform, "RecoilPivot").transform;
            pivot.localPosition = gripAnchor;
            var model = EU.Child(pivot, "Model").transform;
            model.localRotation = ModelRot;
            model.localScale = Vector3.one * ModelScale;
            model.position = Vector3.zero;

            var skip = new HashSet<string> { "54539", "54539 case", "ak74 30rnd bakelite mag", "ak74 30rnd empty bakelite mag" };
            var parts = new Dictionary<string, GameObject>();
            foreach (Transform c in src.transform)
            {
                if (skip.Contains(c.name) || c.GetComponent<MeshFilter>() == null) continue;
                parts[c.name] = CopyPart(c, model);
            }
            GameObject P_(string n) => parts.TryGetValue(n, out var g) ? g : null;

            // Пристыкованный магазин: полный и пустой меши в позе полного.
            var magSrc = Part("ak74 30rnd bakelite mag");
            var emptySrc = Part("ak74 30rnd empty bakelite mag");
            var attachedRoot = EU.Child(model, "AttachedMagazine");
            var attachedFull = CopyPart(magSrc, attachedRoot.transform, "Full");
            var attachedEmpty = EU.Child(attachedRoot.transform, "Empty");
            attachedEmpty.transform.localPosition = magSrc.localPosition;
            attachedEmpty.transform.localRotation = magSrc.localRotation;
            attachedEmpty.transform.localScale = magSrc.localScale;
            attachedEmpty.AddComponent<MeshFilter>().sharedMesh = emptySrc.GetComponent<MeshFilter>().sharedMesh;
            attachedEmpty.AddComponent<MeshRenderer>().sharedMaterials = OwnWeaponMaterials(emptySrc.GetComponent<MeshRenderer>());
            attachedEmpty.SetActive(false);

            // ── Служебные точки ──
            var hider = P_("aks74u flash hider");
            var hb = EU.VertexBounds(root.transform, hider);
            var muzzle = EU.Child(pivot, "Muzzle").transform;
            muzzle.position = new Vector3(hb.center.x, hb.center.y, hb.max.z + 0.005f);

            var port = EU.Child(pivot, "EjectionPort").transform;
            port.position = model.TransformPoint(new Vector3(-0.62f, 0.36f, 0.24f));

            var socket = EU.Child(pivot, "MagazineSocket").transform;
            socket.position = model.TransformPoint(new Vector3(-0.30f, 0.15f, 0f));

            // ── Эффекты ствола ──
            var fx = muzzle.gameObject.AddComponent<MuzzleEffects>();
            var flash = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "/FX_MuzzleFlash.prefab"), muzzle);
            var smoke = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "/FX_MuzzleSmoke.prefab"), muzzle);
            flash.transform.localPosition = Vector3.zero;
            flash.transform.localRotation = Quaternion.identity;
            smoke.transform.localPosition = Vector3.zero;
            smoke.transform.localRotation = Quaternion.identity;
            EU.Ref(fx, "flash", flash.GetComponent<ParticleSystem>());
            EU.Ref(fx, "flashRotator", flash.transform);
            EU.Ref(fx, "smoke", smoke.GetComponent<ParticleSystem>());

            // ── Физика ──
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 2.7f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var bodyGo = EU.Child(root.transform, "BodyColliders");
            EU.Box(bodyGo, EU.VertexBounds(bodyGo.transform, P_("aks74u receiver"), P_("aks74u dust cover")));
            EU.Box(bodyGo, EU.VertexBounds(bodyGo.transform, P_("aks74u barrel"), hider));

            // ── Точки хвата ──
            var gripPts = new List<GrabPoint>();

            // Пистолетная рукоятка: наклон ~18°, коробка вдоль оси рукоятки.
            var gripGo = EU.Child(root.transform, "Grip_Pistol");
            gripGo.transform.position = gripAnchor;
            gripGo.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            var gripCol = EU.Box(gripGo, EU.VertexBounds(gripGo.transform, P_("aks74u grip"), P_("aks74u trigga")), 0.004f);
            var gripAnchorT = EU.Child(root.transform, "Anchor_Pistol").transform;
            gripAnchorT.position = gripAnchor;
            gripPts.Add(MakeGrabPoint(gripGo, GripType.PistolGrip, gripAnchorT, gripAnchorT, gripCol, "PistolGrip", false));

            // Цевьё: якоря под левую/правую руку (кисть обхватывает ось ствола).
            var hg = P_("aks74u handguard");
            var hgGo = EU.Child(root.transform, "Grip_Handguard");
            var hgb = EU.VertexBounds(root.transform, hg);
            hgGo.transform.position = hgb.center;
            var hgCol = EU.Box(hgGo, EU.VertexBounds(hgGo.transform, hg), 0.008f);
            var hgL = EU.Child(hgGo.transform, "Anchor_Left").transform;
            hgL.position = hgb.center + Vector3.forward * 0.01f;
            hgL.rotation = Quaternion.LookRotation(Vector3.right, Vector3.forward);
            var hgR = EU.Child(hgGo.transform, "Anchor_Right").transform;
            hgR.position = hgb.center + Vector3.forward * 0.01f;
            hgR.rotation = Quaternion.LookRotation(Vector3.left, Vector3.forward);
            gripPts.Add(MakeGrabPoint(hgGo, GripType.Handguard, hgL, hgR, hgCol, "Handguard", false));

            // Приклад: держим как схватили.
            var stock = P_("aks74u stock");
            var stGo = EU.Child(root.transform, "Grip_Stock");
            var stb = EU.VertexBounds(root.transform, stock);
            stGo.transform.position = stb.center;
            var stCol = EU.Box(stGo, EU.VertexBounds(stGo.transform, stock), 0.004f);
            gripPts.Add(MakeGrabPoint(stGo, GripType.Stock, stGo.transform, stGo.transform, stCol, "Stock", true));

            var grab = root.AddComponent<WeaponGrabInteractable>();
            grab.colliders.Clear();
            grab.colliders.AddRange(new Collider[] { gripCol, hgCol, stCol });
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.attachEaseInTime = 0f;
            grab.throwOnDetach = true;
            grab.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Multiple;
            grab.addDefaultGrabTransformers = false;
            grab.useDynamicAttach = false;
            grab.trackScale = false;
            grab.smoothPosition = false;
            grab.smoothRotation = false;
            grab.distanceCalculationMode = XRBaseInteractable.DistanceCalculationMode.ColliderVolume;
            EU.Refs(grab, "grabPoints", gripPts.Cast<Object>().ToList());
            var xf = root.AddComponent<WeaponGrabTransformer>();
            EU.Ref(xf, "config", cfg);

            // ── Затворная рама (рукоятка справа) ──
            var chGo = EU.Child(pivot, "ChargingHandle");
            chGo.transform.position = model.TransformPoint(new Vector3(-1.05f, 0.33f, 0.31f));
            var chCol = chGo.AddComponent<BoxCollider>();
            chCol.isTrigger = true;
            chCol.size = new Vector3(0.05f, 0.045f, 0.06f);
            var ch = chGo.AddComponent<ChargingHandle>();
            ch.colliders.Clear();
            ch.colliders.Add(chCol);
            ch.distanceCalculationMode = XRBaseInteractable.DistanceCalculationMode.ColliderVolume;
            EU.Ref(ch, "config", cfg);
            EU.Ref(ch, "weaponRoot", root.transform);
            EU.Ref(ch, "handPose", AssetFactory.Pose("ChargingHandle"));

            // ── Переводчик огня (рычаг справа над рукояткой) ──
            var sel = P_("aks74u selector");
            var selGo = EU.Child(pivot, "SelectorLever");
            var selB = EU.VertexBounds(root.transform, sel);
            // Только передняя «лопатка» рычага (задняя часть — ось).
            var paddle = EU.VertexBounds(root.transform, new[] { sel }, p => p.z > selB.min.z + selB.size.z * 0.35f);
            selGo.transform.position = paddle.center;
            var selCol = selGo.AddComponent<BoxCollider>();
            selCol.isTrigger = true;
            selCol.size = paddle.size + new Vector3(0.024f, 0.03f, 0.016f);
            var lever = selGo.AddComponent<FireSelectorLever>();
            lever.colliders.Clear();
            lever.colliders.Add(selCol);
            lever.distanceCalculationMode = XRBaseInteractable.DistanceCalculationMode.ColliderVolume;
            EU.Ref(lever, "config", cfg);
            EU.Ref(lever, "weaponRoot", root.transform);
            EU.Ref(lever, "handPose", AssetFactory.Pose("Selector"));

            // ── Ручка пристыкованного магазина + тело для физики ──
            var magHandleGo = EU.Child(attachedRoot.transform, "MagHandle");
            var magB = EU.VertexBounds(magHandleGo.transform, attachedFull);
            var magCol = EU.Box(magHandleGo, magB, 0.01f, true);
            var amh = magHandleGo.AddComponent<AttachedMagazineHandle>();
            amh.colliders.Clear();
            amh.colliders.Add(magCol);
            amh.distanceCalculationMode = XRBaseInteractable.DistanceCalculationMode.ColliderVolume;
            EU.Ref(amh, "handPose", AssetFactory.Pose("Magazine"));
            var magPhys = EU.Child(attachedRoot.transform, "MagBody");
            EU.Box(magPhys, EU.VertexBounds(magPhys.transform, attachedFull));

            // ── Логика оружия ──
            var recoil = root.AddComponent<WeaponRecoil>();
            EU.Ref(recoil, "config", cfg);
            EU.Ref(recoil, "pivot", pivot);

            var fa = root.AddComponent<Firearm>();
            EU.Ref(fa, "config", cfg);
            EU.Ref(fa, "grab", grab);
            EU.Ref(fa, "chargingHandle", ch);
            EU.Ref(fa, "selectorLever", lever);
            EU.Ref(fa, "attachedMagHandle", amh);
            EU.Ref(fa, "boltCarrier", P_("aks74u bolt").transform);
            EU.Ref(fa, "selectorVisual", sel.transform);
            EU.Ref(fa, "triggerVisual", P_("aks74u trigga").transform);
            EU.Ref(fa, "muzzle", muzzle);
            EU.Ref(fa, "ejectionPort", port);
            EU.Ref(fa, "magazineSocket", socket);
            EU.Ref(fa, "attachedMagRoot", attachedRoot);
            EU.Ref(fa, "attachedMagFull", attachedFull);
            EU.Ref(fa, "attachedMagEmpty", attachedEmpty);
            EU.Ref(fa, "recoil", recoil);
            EU.Ref(fa, "muzzleEffects", fx);

            var ret = root.AddComponent<WeaponReturn>();
            EU.Ref(ret, "config", cfg);
            EU.Ref(ret, "grab", grab);

            var snd = root.AddComponent<ImpactSounds>();
            snd.profile = ImpactProfileKind.Weapon;

            EU.SetLayerRecursive(root, L);
            // Эффекты не участвуют в физике и лучах.
            EU.SetLayerRecursive(muzzle.gameObject, 2);

            // Геометрия магазина относительно гнезда — для префаба магазина.
            var g = new MagGeometry
            {
                meshPos = socket.InverseTransformPoint(attachedFull.transform.position),
                meshRot = Quaternion.Inverse(socket.rotation) * attachedFull.transform.rotation,
                meshScale = attachedFull.transform.lossyScale,
                fullMesh = attachedFull.GetComponent<MeshFilter>().sharedMesh,
                emptyMesh = attachedEmpty.GetComponent<MeshFilter>().sharedMesh,
                fullMats = attachedFull.GetComponent<MeshRenderer>().sharedMaterials,
                emptyMats = attachedEmpty.GetComponent<MeshRenderer>().sharedMaterials,
            };

            attachedRoot.SetActive(false); // оружие стартует без магазина
            Object.DestroyImmediate(src);
            EU.SavePrefab(root, WeaponPath);
            return g;
        }

        static GrabPoint MakeGrabPoint(GameObject go, GripType type, Transform left, Transform right, Collider col, string pose, bool dynamic)
        {
            var gp = go.AddComponent<GrabPoint>();
            gp.type = type;
            gp.leftAnchor = left;
            gp.rightAnchor = right;
            gp.colliders = new[] { col };
            gp.handPose = AssetFactory.Pose(pose);
            gp.snapHand = !dynamic;
            gp.dynamicAttach = dynamic;
            return gp;
        }

        // ───────────────────────── Магазин ─────────────────────────

        static void BuildMagazine(MagGeometry g)
        {
            var cfg = AssetFactory.WeaponConfig;
            var root = new GameObject("Magazine_AK74") { layer = P.LayerMagazine };

            GameObject Visual(string name, Mesh mesh, Material[] mats)
            {
                var v = EU.Child(root.transform, name);
                v.transform.localPosition = g.meshPos;
                v.transform.localRotation = g.meshRot;
                v.transform.localScale = g.meshScale;
                v.AddComponent<MeshFilter>().sharedMesh = mesh;
                v.AddComponent<MeshRenderer>().sharedMaterials = mats;
                return v;
            }
            var full = Visual("Full", g.fullMesh, g.fullMats);
            var empty = Visual("Empty", g.emptyMesh, g.emptyMats);
            empty.SetActive(false);

            // Два бокса: прямая верхняя часть и изогнутая нижняя.
            var all = EU.VertexBounds(root.transform, full);
            float split = all.max.y - all.size.y * 0.45f;
            var upper = EU.VertexBounds(root.transform, new[] { full }, p => p.y >= split);
            var lower = EU.VertexBounds(root.transform, new[] { full }, p => p.y < split + 0.005f);
            var c1 = EU.Box(root, upper);
            var c2 = EU.Box(root, lower);

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.angularDamping = 0.2f;

            var mag = root.AddComponent<MagazineInteractable>();
            mag.colliders.Clear();
            mag.colliders.Add(c1);
            mag.colliders.Add(c2);
            mag.movementType = XRBaseInteractable.MovementType.Instantaneous;
            mag.attachEaseInTime = 0f;
            mag.useDynamicAttach = true;
            mag.throwOnDetach = true;
            mag.trackScale = false;
            mag.smoothPosition = false;
            mag.smoothRotation = false;
            mag.distanceCalculationMode = XRBaseInteractable.DistanceCalculationMode.ColliderVolume;
            EU.Ref(mag, "handPose", AssetFactory.Pose("Magazine"));
            EU.Ref(mag, "fullVisual", full);
            EU.Ref(mag, "emptyVisual", empty);

            // Индикатор [NN/30].
            var center = EU.Child(root.transform, "BodyCenter").transform;
            center.localPosition = all.center;
            var ind = EU.Child(root.transform, "AmmoIndicator", 2);
            ind.transform.localPosition = all.center;
            var tmp = ind.AddComponent<TextMeshPro>();
            tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(P.TmpFont);
            tmp.fontSharedMaterial = AmmoTextMaterial(tmp.font);
            tmp.text = "[30/30]";
            tmp.fontSize = 0.16f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = new Color(1f, 0.93f, 0.7f, 1f);
            tmp.rectTransform.sizeDelta = new Vector2(0.12f, 0.03f);
            tmp.enabled = false;
            var ai = ind.AddComponent<AmmoIndicator>();
            EU.Ref(ai, "magazine", mag);
            EU.Ref(ai, "config", cfg);
            EU.Ref(ai, "text", tmp);
            EU.Ref(ai, "bodyCenter", center);

            var snd = root.AddComponent<ImpactSounds>();
            snd.profile = ImpactProfileKind.Magazine;

            EU.SetLayerRecursive(root, P.LayerMagazine);
            ind.layer = 2;
            EU.SavePrefab(root, MagazinePath);
        }

        static Material AmmoTextMaterial(TMP_FontAsset font)
        {
            var m = new Material(font.material) { name = "M_AmmoText" };
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
            m.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, 0.9f));
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.1f);
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            return P.CreateOrReplace(m, P.Materials + "/M_AmmoText.mat");
        }

        // ───────────────────────── Гильза / патрон ─────────────────────────

        static void BuildCasing(string path, string meshName, float length, ImpactProfileKind kind, float mass)
        {
            var src = Object.Instantiate(LoadModel(P.AksFbx));
            var part = src.transform.Find(meshName);
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path)) { layer = P.LayerCasing };
            var vis = EU.Child(root.transform, "Mesh");
            vis.transform.localScale = Vector3.one * (ModelScale * part.localScale.x);
            vis.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            var mats = part.GetComponent<MeshRenderer>().sharedMaterials
                .Select(m => m != null && m.name == "stell" ? MaterialFactory.CasingMaterial() : MaterialFactory.WeaponMaterialFor(m != null ? m.name : ""))
                .ToArray();
            var mr = vis.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(src);

            // Длинная ось меша — Z.
            var b = EU.VertexBounds(root.transform, vis);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.center = b.center;
            col.radius = Mathf.Max(0.0045f, Mathf.Min(b.size.x, b.size.y) * 0.5f);
            col.height = Mathf.Max(length, b.size.z);
            col.sharedMaterial = CasingPhysics();

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            root.AddComponent<PooledLifetime>();
            var snd = root.AddComponent<ImpactSounds>();
            snd.profile = kind;
            EU.SetLayerRecursive(root, P.LayerCasing);
            EU.SavePrefab(root, path);
        }

        static PhysicsMaterial CasingPhysics()
        {
            var m = new PhysicsMaterial("PM_Casing_Metal")
            {
                bounciness = 0.35f,
                dynamicFriction = 0.45f,
                staticFriction = 0.6f,
                bounceCombine = PhysicsMaterialCombine.Average,
            };
            return P.CreateOrReplace(m, P.Materials + "/PM_Casing_Metal.asset");
        }

        // ───────────────────────── Дырка от пули ─────────────────────────

        static void BuildDecal()
        {
            var root = new GameObject("Decal_BulletHole") { layer = 2 };
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            root.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = root.AddComponent<MeshRenderer>();
            var mat = MaterialFactory.UnlitTransparent("M_BulletHole", AssetDatabase.LoadAssetAtPath<Texture2D>(P.Textures + "/T_BulletHole.png"), Color.white);
            mat.renderQueue = 2550; // поверх непрозрачных, до прочей прозрачности
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            root.AddComponent<PooledLifetime>();
            root.transform.localScale = Vector3.one * 0.025f;
            EU.SavePrefab(root, DecalPath);
        }

        // ───────────────────────── Руки ─────────────────────────

        static void BuildHand(string fbx, string path)
        {
            var go = Object.Instantiate(LoadModel(fbx));
            go.name = System.IO.Path.GetFileNameWithoutExtension(path);
            var anim = go.GetComponent<Animator>();
            if (anim != null) Object.DestroyImmediate(anim);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.sharedMaterial = MaterialFactory.Glove();
                smr.updateWhenOffscreen = false;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.skinnedMotionVectors = false;
            }
            EU.SetLayerRecursive(go, P.LayerPlayer);
            EU.SavePrefab(go, path);
        }

        // ───────────────────────── Подсумок ─────────────────────────

        static void BuildPouch()
        {
            var root = new GameObject("MagazinePouch") { layer = P.LayerPouch };
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.16f, 0.24f, 0.12f);
            col.center = new Vector3(0f, -0.04f, 0f);

            var vis = EU.Child(root.transform, "Visual");
            vis.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            vis.transform.localScale = new Vector3(0.1f, 0.16f, 0.055f);
            vis.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var mr = vis.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialFactory.UnlitTransparent("M_Pouch", AssetDatabase.LoadAssetAtPath<Texture2D>(P.Textures + "/T_PouchGrid.png"), new Color(0.25f, 0.22f, 0.15f, 0.35f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Торчащий из подсумка верх магазина — подсказка, что отсюда берут магазины.
            var mag = AssetDatabase.LoadAssetAtPath<GameObject>(MagazinePath);
            if (mag != null)
            {
                var full = mag.transform.Find("Full");
                var preview = EU.Child(root.transform, "MagPreview");
                preview.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                var pv = EU.Child(preview.transform, "Mesh");
                pv.transform.localPosition = full.localPosition;
                pv.transform.localRotation = full.localRotation;
                pv.transform.localScale = full.localScale;
                pv.AddComponent<MeshFilter>().sharedMesh = full.GetComponent<MeshFilter>().sharedMesh;
                var pmr = pv.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = full.GetComponent<MeshRenderer>().sharedMaterials;
                pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var pouch = root.AddComponent<MagazinePouch>();
            pouch.colliders.Clear();
            pouch.colliders.Add(col);
            EU.Ref(pouch, "config", AssetFactory.WeaponConfig);
            EU.Ref(pouch, "pouchRenderer", mr);
            EU.SetLayerRecursive(root, P.LayerPouch);
            EU.SavePrefab(root, PouchPath);
        }

        // ───────────────────────── Мишени ─────────────────────────

        static void BuildTargets()
        {
            const string fbx = "Assets/Assets/Mishen.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null) { Debug.LogWarning("[VRRange] Mishen.fbx не найден — мишени не созданы"); return; }

            var red = MaterialFactory.FromTextureSet("M_Target_Red", "Mishen", "Red_Cylinder_Texture", 0.5f, 0.45f);
            var white = MaterialFactory.FromTextureSet("M_Target_White", "Mishen", "White_Cylinder_Texture.001", 0f, 0.2f);
            var wood = MaterialFactory.FromTextureSet("M_Target_Wood", "Mishen", "Tree_Cylinder_Texture", 0f, 0.25f);
            red.SetFloat("_Metallic", 0.55f);

            BuildTargetVariant(model, TargetGongPath, SurfaceType.Metal, red, white, wood);
            BuildTargetVariant(model, TargetPaperPath, SurfaceType.Paper, red, white, wood);
        }

        static void BuildTargetVariant(GameObject model, string path, SurfaceType surface, Material red, Material white, Material wood)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = System.IO.Path.GetFileNameWithoutExtension(path);
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    mats[i] = n.StartsWith("Tree") ? wood : n.StartsWith("White") ? white : red;
                }
                mr.sharedMaterials = mats;

                var mf = mr.GetComponent<MeshFilter>();
                var mc = mr.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = EU.CollisionCopy(mf.sharedMesh);
                bool stand = mats.Any(m => m == wood);
                if (stand) mr.gameObject.AddComponent<SurfaceMaterial>().surface = SurfaceType.Wood;
                else if (surface == SurfaceType.Paper) mr.gameObject.AddComponent<SurfaceMaterial>().surface = SurfaceType.Paper;
            }
            var t = inst.AddComponent<Target>();
            t.surface = surface;
            EU.SetLayerRecursive(inst, P.LayerTarget);
            EU.SavePrefab(inst, path);
        }

        // ───────────────────────── Окружение ─────────────────────────

        static void BuildEnvironment()
        {
            // Полигон.
            var poly = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel(P.PolygonFbx));
            poly.name = "Env_Polygon";
            foreach (var mr in poly.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    bool hasTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{P.TexRoot}/Polygon/{n}_Base_color.png") != null;
                    mats[i] = hasTex ? MaterialFactory.FromTextureSet("M_Poly_" + EU.Sanitize(n), "Polygon", n, 0f, 0.25f)
                                     : MaterialFactory.Lit("M_Poly_" + EU.Sanitize(n), new Color(0.6f, 0.55f, 0.45f), 0f, 0.2f);
                }
                mr.sharedMaterials = mats;
                mr.gameObject.isStatic = true;

                var mf = mr.GetComponent<MeshFilter>();
                var mc = mr.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = EU.CollisionCopy(mf.sharedMesh);
                var sm = mr.gameObject.AddComponent<SurfaceMaterial>();
                sm.surface = mr.name.Contains("Tent") ? SurfaceType.Paper : mr.name.Contains("Flore") ? SurfaceType.Sand : SurfaceType.Stone;
            }
            EU.SavePrefab(poly, PolygonPath);

            // Ящик-стол.
            var table = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel(P.CaseFbx));
            table.name = "Env_Table";
            var tmr = table.GetComponentInChildren<MeshRenderer>();
            tmr.sharedMaterial = MaterialFactory.FromTextureSet("M_Table_Case", "Case", "Case", 0.2f, 0.3f);
            var tb = EU.VertexBounds(tmr.transform, tmr.gameObject);
            var box = tmr.gameObject.AddComponent<BoxCollider>();
            box.center = tb.center;
            box.size = tb.size;
            tmr.gameObject.AddComponent<SurfaceMaterial>().surface = SurfaceType.Wood;
            table.isStatic = true;
            EU.SavePrefab(table, TablePath);
        }

        // ───────────────────────── Меню ─────────────────────────

        static void BuildMenu()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(P.TmpFont);
            var root = new GameObject("SettingsMenu", typeof(RectTransform)) { layer = 5 };
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            root.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            root.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(520f, 600f);
            rt.localScale = Vector3.one * 0.001f;

            var res = new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
            };

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = prt.offsetMax = Vector2.zero;
            var bg = panel.GetComponent<Image>();
            bg.sprite = res.background;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.12f, 0.11f, 0.09f, 0.92f);

            float y = -30f;
            TextMeshProUGUI Label(Transform parent, string text, float size, Vector2 pos, Vector2 dim, TextAlignmentOptions align)
            {
                var go = new GameObject("Label", typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var t = go.AddComponent<TextMeshProUGUI>();
                t.font = font;
                t.text = text;
                t.fontSize = size;
                t.alignment = align;
                t.color = new Color(0.95f, 0.9f, 0.8f);
                var r = (RectTransform)go.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = pos;
                r.sizeDelta = dim;
                return t;
            }

            Label(panel.transform, "Настройки", 40, new Vector2(0, y), new Vector2(460, 50), TextAlignmentOptions.Center);
            y -= 70f;

            Slider SliderRow(string name)
            {
                Label(panel.transform, name, 26, new Vector2(-105, y), new Vector2(230, 40), TextAlignmentOptions.MidlineLeft);
                var s = DefaultControls.CreateSlider(res).GetComponent<Slider>();
                s.name = "Slider_" + name;
                s.transform.SetParent(panel.transform, false);
                var r = (RectTransform)s.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(115, y - 10);
                r.sizeDelta = new Vector2(200, 24);
                s.minValue = 0f;
                s.maxValue = 1f;
                s.value = 1f;
                y -= 58f;
                return s;
            }

            Toggle ToggleRow(string name)
            {
                Label(panel.transform, name, 26, new Vector2(-60, y), new Vector2(320, 40), TextAlignmentOptions.MidlineLeft);
                var go = DefaultControls.CreateToggle(res);
                go.name = "Toggle_" + name;
                Object.DestroyImmediate(go.GetComponentInChildren<Text>().gameObject);
                go.transform.SetParent(panel.transform, false);
                var r = (RectTransform)go.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(180, y - 4);
                r.sizeDelta = new Vector2(34, 34);
                var bgT = (RectTransform)go.transform.Find("Background");
                bgT.anchorMin = Vector2.zero;
                bgT.anchorMax = Vector2.one;
                bgT.offsetMin = bgT.offsetMax = Vector2.zero;
                y -= 58f;
                return go.GetComponent<Toggle>();
            }

            Button ButtonRow(string name, float x, float width)
            {
                var go = DefaultControls.CreateButton(res);
                go.name = "Button_" + name;
                Object.DestroyImmediate(go.GetComponentInChildren<Text>().gameObject);
                go.transform.SetParent(panel.transform, false);
                var r = (RectTransform)go.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(x, y);
                r.sizeDelta = new Vector2(width, 56);
                go.GetComponent<Image>().color = new Color(0.85f, 0.72f, 0.45f);
                var t = Label(go.transform, name, 26, Vector2.zero, new Vector2(width, 56), TextAlignmentOptions.Center);
                var tr = (RectTransform)t.transform;
                tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
                tr.pivot = new Vector2(0.5f, 0.5f);
                tr.anchoredPosition = Vector2.zero;
                t.color = new Color(0.1f, 0.08f, 0.05f);
                return go.GetComponent<Button>();
            }

            var master = SliderRow("Общая громкость");
            var weapons = SliderRow("Оружие");
            var ambient = SliderRow("Окружение");
            var shake = ToggleRow("Тряска камеры");
            var shakeStr = SliderRow("Сила тряски");
            var smooth = ToggleRow("Плавный поворот");
            y -= 14f;
            var reset = ButtonRow("Сбросить стрельбище", -60, 300);
            var close = ButtonRow("Закрыть", 165, 130);

            panel.SetActive(false);
            var menu = root.AddComponent<SettingsMenu>();
            EU.Ref(menu, "panel", panel);
            EU.Ref(menu, "masterVolume", master);
            EU.Ref(menu, "weaponsVolume", weapons);
            EU.Ref(menu, "ambientVolume", ambient);
            EU.Ref(menu, "cameraShake", shake);
            EU.Ref(menu, "cameraShakeStrength", shakeStr);
            EU.Ref(menu, "smoothTurn", smooth);
            EU.Ref(menu, "resetRange", reset);
            EU.Ref(menu, "close", close);
            EU.SetLayerRecursive(root, 5);
            EU.SavePrefab(root, MenuPath);
        }
    }
}
