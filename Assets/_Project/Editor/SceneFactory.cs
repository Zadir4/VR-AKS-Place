using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VRRange.EditorTools
{
    /// <summary>
    /// Сцена Range.unity: пустыня, полигон, огневой рубеж со столом, мишени, риг, системы, меню.
    /// Стрельба — в сторону +X (через арки стены полигона).
    /// </summary>
    public static class SceneFactory
    {
        // ── Компоновка ──
        public static readonly Vector3 Downrange = Vector3.right;
        /// <summary>Центр стола (на земле).</summary>
        public static readonly Vector3 TablePos = new Vector3(1.3f, 0f, -7f);
        public static readonly Vector3 PlayerStart = new Vector3(0.3f, 0f, -7f);
        const float WallX = 2.4f;

        /// <summary>Мишени: дистанция от стены по X, смещение по Z, тип (true — гонг).</summary>
        static readonly (float dist, float z, bool gong)[] Targets =
        {
            (8f, -2.2f, false),
            (12f, 2.6f, false),
            (18f, -0.4f, false),
            (25f, 4.5f, true),
            (35f, -5f, true),
            (50f, 1.5f, true),
            (70f, -8f, true),
            (95f, 6f, true),
            (125f, -1f, true),
        };

        [MenuItem("Tools/VRRange/6. Build Scene")]
        public static void Run()
        {
            P.EnsureAllFolders();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Lighting();
            var ground = Ground();
            var poly = Spawn(PrefabFactory.PolygonPath, Vector3.zero, Quaternion.identity);
            MakeTeleport(poly);

            // ── Огневой рубеж ──
            var range = new GameObject("FiringLine");
            range.transform.position = TablePos;
            var table = Spawn(PrefabFactory.TablePath, Vector3.zero, Quaternion.identity, range.transform);
            OrientTable(table);
            var tableBounds = RendererBounds(table);
            float tableTop = tableBounds.max.y;

            var rest = new GameObject("WeaponRestPose").transform;
            rest.SetParent(range.transform, false);
            rest.position = new Vector3(TablePos.x - 0.05f, tableTop + 0.035f, TablePos.z + 0.25f);
            // Автомат лежит на левом боку, ствол в сторону мишеней.
            rest.rotation = Quaternion.LookRotation(Downrange, Vector3.up) * Quaternion.Euler(0f, 0f, 90f);

            var weapon = Spawn(PrefabFactory.WeaponPath, rest.position, rest.rotation);
            var area = new GameObject("AllowedArea") { layer = 2 };
            var areaBox = area.AddComponent<BoxCollider>();
            areaBox.isTrigger = true;
            areaBox.center = new Vector3(-2.5f, 2f, -4f);
            areaBox.size = new Vector3(14f, 8f, 18f);
            var ret = weapon.GetComponent<WeaponReturn>();
            EU.Ref(ret, "firingLine", range.transform);
            EU.Ref(ret, "restPose", rest);
            EU.Ref(ret, "allowedArea", areaBox);

            // ── Мишени ──
            var targetsRoot = new GameObject("Targets").transform;
            foreach (var t in Targets)
            {
                var z = TablePos.z + t.z;
                var pos = new Vector3(WallX + t.dist, GroundHeight(WallX + t.dist, z), z);
                var rot = Quaternion.LookRotation(-Downrange, Vector3.up);
                var go = Spawn(t.gong ? PrefabFactory.TargetGongPath : PrefabFactory.TargetPaperPath, pos, rot, targetsRoot);
                go.name = $"{(t.gong ? "Gong" : "Paper")}_{t.dist:0}m";
            }

            // ── Игрок ──
            var rig = Spawn(RigFactory.RigPath, PlayerStart, Quaternion.LookRotation(Downrange, Vector3.up));

            // ── Системы ──
            var systems = Systems(weapon);

            // ── UI ──
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<XRUIInputModule>();
            Spawn(PrefabFactory.MenuPath, PlayerStart + new Vector3(0.9f, 1.3f, 0f), Quaternion.LookRotation(Downrange));

            EditorSceneManager.SaveScene(scene, P.ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(P.ScenePath, true) };

            BakeEnvironment();
            EditorSceneManager.SaveScene(scene, P.ScenePath);
            Debug.Log("[VRRange] Scene built: " + P.ScenePath);
        }

        static GameObject Spawn(string path, Vector3 pos, Quaternion rot, Transform parent = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new System.Exception("[VRRange] Нет префаба " + path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            return go;
        }

        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Ящик длинной стороной поперёк линии огня, на земле.</summary>
        static void OrientTable(GameObject table)
        {
            var t = table.transform;
            var parent = t.parent;
            t.rotation = Quaternion.Euler(0f, 90f, 0f);
            var b = RendererBounds(table);
            t.position += new Vector3(parent.position.x - b.center.x, -b.min.y, parent.position.z - b.center.z);
        }

        // ───────────────────────── Свет и небо ─────────────────────────

        static void Lighting()
        {
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(42f, 55f, 0f);

            var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "M_Skybox_Desert" };
            sky.SetFloat("_SunDisk", 2f);
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.75f);
            sky.SetColor("_SkyTint", new Color(0.52f, 0.56f, 0.62f));
            sky.SetColor("_GroundColor", new Color(0.62f, 0.52f, 0.40f));
            sky.SetFloat("_Exposure", 1.15f);
            sky = P.CreateOrReplace(sky, P.Materials + "/M_Skybox_Desert.mat");

            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.64f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.35f, 0.26f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.80f, 0.73f, 0.62f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 520f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 64;
        }

        static void BakeEnvironment()
        {
            // Только окружение (амбиент + отражения неба): без лайтмапов и realtime GI.
            var settings = new LightingSettings
            {
                name = "VRRange Lighting",
                bakedGI = false,
                realtimeGI = false,
                autoGenerate = false,
            };
            settings = P.CreateOrReplace(settings, P.Scenes + "/Range_LightingSettings.lighting");
            Lightmapping.lightingSettings = settings;
            if (!Lightmapping.Bake()) Debug.LogWarning("[VRRange] Lightmapping.Bake вернул false (отражения неба сгенерируются при открытии сцены)");
        }

        // ───────────────────────── Земля ─────────────────────────

        /// <summary>Высота песка: ровная площадка у полигона и вдоль линии огня, дальше — дюны.</summary>
        public static float GroundHeight(float x, float z)
        {
            // Расстояние от «коридора» стрельбы (полоса вдоль +X шириной ~60 м до 140 м).
            float corridor = Mathf.Max(Mathf.Abs(z + 7f) - 32f, 0f) + Mathf.Max(x - 140f, 0f) + Mathf.Max(-x - 40f, 0f);
            float flat = Mathf.Max(new Vector2(x + 3f, z + 4f).magnitude - 25f, 0f);
            float d = Mathf.Min(corridor * 1.4f, flat);
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 90f));
            float dunes = Mathf.PerlinNoise(x * 0.012f + 31.7f, z * 0.017f + 5.3f) * 16f
                        + Mathf.PerlinNoise(x * 0.04f + 2.1f, z * 0.035f + 9.9f) * 4f;
            float ripples = (Mathf.PerlinNoise(x * 0.09f + 4f, z * 0.09f + 8f) - 0.5f) * 0.25f;
            return -0.02f + w * dunes + ripples * Mathf.Clamp01(d / 10f);
        }

        static GameObject Ground()
        {
            const int N = 140;
            const float Size = 1100f;
            var verts = new Vector3[(N + 1) * (N + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[N * N * 6];
            // Сетка гуще в центре: координата = sign(t)·|t|^1.6 — мелкие клетки у полигона, крупные вдали.
            float Coord(int i)
            {
                float t = i / (float)N * 2f - 1f;
                return Mathf.Sign(t) * Mathf.Pow(Mathf.Abs(t), 1.6f) * Size * 0.5f;
            }
            for (int zi = 0; zi <= N; zi++)
            for (int xi = 0; xi <= N; xi++)
            {
                float x = Coord(xi) + 40f, z = Coord(zi);
                int k = zi * (N + 1) + xi;
                verts[k] = new Vector3(x, GroundHeight(x, z), z);
                uvs[k] = new Vector2(x, z) * 0.25f;
            }
            int ti = 0;
            for (int zi = 0; zi < N; zi++)
            for (int xi = 0; xi < N; xi++)
            {
                int a = zi * (N + 1) + xi, b = a + 1, c = a + N + 1, d = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
            var mesh = new Mesh { name = "Ground_Desert", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = P.CreateOrReplace(mesh, P.Meshes + "/Ground_Desert.asset");

            var go = new GameObject("Ground_Desert") { isStatic = true };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialFactory.Lit("M_Sand", new Color(0.93f, 0.80f, 0.62f), 0f, 0.12f,
                AssetDatabase.LoadAssetAtPath<Texture2D>(P.Textures + "/T_Sand.png"));
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<SurfaceMaterial>().surface = SurfaceType.Sand;
            return go;
        }

        // ───────────────────────── Телепорт ─────────────────────────

        static void MakeTeleport(GameObject poly)
        {
            var mask = InteractionLayerMask.GetMask("Teleport");
            foreach (var mr in poly.GetComponentsInChildren<MeshRenderer>())
            {
                if (!mr.name.StartsWith("Flore") && !mr.name.StartsWith("Second_Flore")) continue;
                var area = mr.gameObject.AddComponent<TeleportationArea>();
                area.interactionLayers = mask;
                area.colliders.Clear();
                area.colliders.Add(mr.GetComponent<Collider>());
            }

            // Песок вокруг полигона и вдоль линии огня (невидимая плоскость чуть выше земли).
            var go = new GameObject("TeleportArea_Sand") { layer = 2 };
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(-3f, -0.005f, -4f);
            box.size = new Vector3(26f, 0.01f, 30f);
            var ta = go.AddComponent<TeleportationArea>();
            ta.interactionLayers = mask;
            ta.colliders.Clear();
            ta.colliders.Add(box);
        }

        // ───────────────────────── Системы ─────────────────────────

        static GameObject Systems(GameObject weapon)
        {
            var root = new GameObject("Systems");
            var wcfg = AssetFactory.WeaponConfig;
            var acfg = AssetFactory.AudioConfig;
            var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(AudioFactory.MixerPath);

            var audioGo = EU.Child(root.transform, "Audio");
            var am = audioGo.AddComponent<AudioManager>();
            EU.Ref(am, "config", acfg);
            EU.Ref(am, "mixer", mixer);
            EU.Ref(am, "weaponsGroup", AudioFactory.Group("Weapons"));
            EU.Ref(am, "ambientGroup", AudioFactory.Group("Ambient"));
            EU.Ref(am, "uiGroup", AudioFactory.Group("UI"));

            var ambGo = EU.Child(root.transform, "Ambient");
            var src = ambGo.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.priority = 64;
            src.outputAudioMixerGroup = AudioFactory.Group("Ambient");
            var amb = ambGo.AddComponent<AmbientAudio>();
            EU.Ref(amb, "config", acfg);
            EU.Ref(amb, "loopSource", src);

            var fxGo = EU.Child(root.transform, "Effects");
            var fx = fxGo.AddComponent<EffectsManager>();
            EU.Ref(fx, "config", wcfg);
            EU.Ref(fx, "casingPrefab", Pooled(PrefabFactory.CasingPath));
            EU.Ref(fx, "liveRoundPrefab", Pooled(PrefabFactory.LiveRoundPath));
            EU.Ref(fx, "decalPrefab", Pooled(PrefabFactory.DecalPath));
            EU.Ref(fx, "respawnEffectPrefab", Pooled(PrefabFactory.FxDir + "/FX_WeaponRespawn.prefab"));
            var impacts = new List<(SurfaceType, string, bool)>
            {
                (SurfaceType.Sand, "FX_Impact_Sand", false),
                (SurfaceType.Wood, "FX_Impact_Wood", true),
                (SurfaceType.Paper, "FX_Impact_Wood", true),
                (SurfaceType.Stone, "FX_Impact_Stone", true),
                (SurfaceType.Metal, "FX_Impact_Metal", true),
            };
            var so = new SerializedObject(fx);
            var arr = so.FindProperty("impacts");
            arr.arraySize = impacts.Count;
            for (int i = 0; i < impacts.Count; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("surface").enumValueIndex = (int)impacts[i].Item1;
                e.FindPropertyRelative("prefab").objectReferenceValue = Pooled(PrefabFactory.FxDir + "/" + impacts[i].Item2 + ".prefab");
                e.FindPropertyRelative("leaveDecal").boolValue = impacts[i].Item3;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var magGo = EU.Child(root.transform, "Magazines");
            var mm = magGo.AddComponent<MagazineManager>();
            EU.Ref(mm, "prefab", AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFactory.MagazinePath).GetComponent<MagazineInteractable>());
            EU.Ref(mm, "config", wcfg);

            var rm = root.AddComponent<RangeManager>();
            EU.Ref(rm, "weapon", weapon.GetComponent<Firearm>());
            EU.Ref(rm, "weaponReturn", weapon.GetComponent<WeaponReturn>());

            root.AddComponent<VRInput>();
            root.AddComponent<XRPerformanceSettings>();
            return root;
        }

        static PooledLifetime Pooled(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) { Debug.LogError("[VRRange] Нет префаба " + path); return null; }
            return go.GetComponent<PooledLifetime>();
        }

        // ───────────────────────── Превью ─────────────────────────

        [MenuItem("Tools/VRRange/Debug/Render Previews")]
        public static void RenderPreviews()
        {
            EditorSceneManager.OpenScene(P.ScenePath, OpenSceneMode.Single);
            HideForPreview();
            // Риг в редакторе без шлема стоит на полу — для превью берём точку глаз вручную.
            var eye = PlayerStart + Vector3.up * 1.65f;
            PreviewRenderer.Shot("01_player_view.png", eye, eye + Downrange * 10f + Vector3.down * 0.3f, 75f);
            PreviewRenderer.Shot("02_top.png", new Vector3(-2f, 40f, -4f), new Vector3(-2f, 0f, -4f), 45f);
            PreviewRenderer.Shot("03_overview.png", new Vector3(-14f, 9f, 10f), new Vector3(2f, 0f, -2f), 60f);
            PreviewRenderer.Shot("04_range_far.png", eye + Vector3.up * 0.5f, eye + Downrange * 100f, 30f);
            PreviewRenderer.Shot("05_back.png", new Vector3(30f, 4f, 3f), new Vector3(0f, 1f, 0f), 50f);

            // Автомат на столе крупно.
            var w = Object.FindFirstObjectByType<Firearm>();
            if (w != null)
            {
                var c = w.transform.position;
                PreviewRenderer.Shot("10_weapon_table.png", c + new Vector3(-0.3f, 0.45f, -0.6f), c, 45f);
                PreviewRenderer.Shot("11_weapon_top.png", c + new Vector3(0f, 0.9f, 0f), c, 35f);
            }
            Debug.Log("[VRRange] Previews rendered to " + PreviewRenderer.OutDir);
        }

        static void HideForPreview()
        {
            // Виньетка и руки рига висят перед «глазом» превью-камеры — прячем риг и меню.
            foreach (var o in Object.FindObjectsByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsSortMode.None)) o.gameObject.SetActive(false);
            foreach (var m in Object.FindObjectsByType<SettingsMenu>(FindObjectsSortMode.None)) m.gameObject.SetActive(false);
        }

        public static void DebugViews()
        {
            EditorSceneManager.OpenScene(P.ScenePath, OpenSceneMode.Single);
            HideForPreview();
            var eye = PlayerStart + Vector3.up * 1.65f;
            PreviewRenderer.Shot("30_px.png", eye, eye + Vector3.right, 90f);
            PreviewRenderer.Shot("31_pz.png", eye, eye + Vector3.forward, 90f);
            PreviewRenderer.Shot("32_nz.png", eye, eye + Vector3.back, 90f);
            PreviewRenderer.Shot("33_up.png", eye, eye + Vector3.up, 90f);
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var b = r.bounds;
                if (b.Contains(eye) || (b.center - eye).magnitude < 3f)
                    Debug.Log($"[VRRange] near eye: {r.name} ({r.GetType().Name}) bounds {b.center:F2} {b.size:F2} mat {(r.sharedMaterial ? r.sharedMaterial.name : "-")}");
            }
        }

        /// <summary>Автомат, магазин и руки отдельно (проверка размеров, якорей, коллайдеров).</summary>
        [MenuItem("Tools/VRRange/Debug/Render Prefab Previews")]
        public static void RenderPrefabPreviews()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var bg = new Color(0.35f, 0.38f, 0.42f);
            var w = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFactory.WeaponPath));
            w.transform.Find("RecoilPivot/Model/AttachedMagazine").gameObject.SetActive(true);

            // Руки в позах якорей (пальцы не согнуты — только проверка положения кисти).
            void Hand(string prefab, Transform anchor, Vector3 pos, Vector3 rot)
            {
                var h = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));
                h.transform.SetPositionAndRotation(anchor.TransformPoint(pos), anchor.rotation * Quaternion.Euler(rot));
            }
            Hand(PrefabFactory.HandRightPath, w.transform.Find("Anchor_Pistol"), new Vector3(0.038f, 0.004f, 0.004f), new Vector3(0, 0, -90));
            Hand(PrefabFactory.HandLeftPath, w.transform.Find("Grip_Handguard/Anchor_Left"), new Vector3(-0.038f, 0.004f, 0.004f), new Vector3(0, 0, 90));

            // Отметки служебных точек.
            foreach (var n in new[] { "RecoilPivot/Muzzle", "RecoilPivot/EjectionPort", "RecoilPivot/MagazineSocket", "Anchor_Pistol" })
            {
                var t = w.transform.Find(n);
                if (t == null) { Debug.LogWarning("[VRRange] нет " + n); continue; }
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.transform.position = t.position;
                s.transform.localScale = Vector3.one * 0.012f;
            }
            Vector3 c = new Vector3(0f, 0f, 0.05f);
            PreviewRenderer.Shot("20_weapon_right.png", c + new Vector3(0.9f, 0.05f, 0f), c, 40f, clear: bg);
            PreviewRenderer.Shot("21_weapon_left.png", c + new Vector3(-0.9f, 0.05f, 0f), c, 40f, clear: bg);
            PreviewRenderer.Shot("22_weapon_top.png", c + new Vector3(0f, 0.9f, 0.001f), c, 40f, clear: bg);
            PreviewRenderer.Shot("23_weapon_pov.png", new Vector3(0.0f, 0.075f, -0.35f), new Vector3(0f, 0.02f, 1f), 70f, clear: bg);

            var m = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFactory.MagazinePath));
            m.transform.position = new Vector3(0f, 0f, 3f);
            var tmp = m.GetComponentInChildren<TMPro.TextMeshPro>();
            tmp.enabled = true;
            tmp.transform.position = m.transform.position + new Vector3(0.03f, -0.05f, 0.0f);
            tmp.transform.rotation = Quaternion.LookRotation(Vector3.left);
            PreviewRenderer.Shot("24_magazine.png", m.transform.position + new Vector3(0.45f, -0.05f, 0f), m.transform.position + new Vector3(0, -0.08f, 0.02f), 40f, clear: bg);

            // Логи габаритов для проверки.
            foreach (var col in w.GetComponentsInChildren<BoxCollider>(true))
                Debug.Log($"[VRRange] col {col.name}: center {col.bounds.center:F3} size {col.bounds.size:F3} trigger={col.isTrigger}");
            Debug.Log("[VRRange] weapon renderer bounds " + RendererBounds(w).ToString("F3"));
        }
    }
}
