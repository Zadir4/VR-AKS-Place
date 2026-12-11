using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager.UI;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace VRRange.EditorTools
{
    /// <summary>
    /// Настройки проекта: слои, матрица столкновений, Android (ASTC, MSAA), фовеация OpenXR,
    /// симулятор XRI для проверки в редакторе.
    /// </summary>
    public static class ProjectSetup
    {
        [MenuItem("Tools/VRRange/1. Project Settings (layers, Android, XR)")]
        public static void Run()
        {
            P.EnsureAllFolders();
            SetupLayers();
            SetupPhysics();
            SetupAndroid();
            SetupOpenXR();
            SetupSimulator();
            AssetDatabase.SaveAssets();
            Debug.Log("[VRRange] Project settings applied");
        }

        static void SetupLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            void Set(int i, string name) => layers.GetArrayElementAtIndex(i).stringValue = name;
            Set(P.LayerWeapon, "Weapon");
            Set(P.LayerMagazine, "Magazine");
            Set(P.LayerCasing, "Casing");
            Set(P.LayerTarget, "Target");
            Set(P.LayerPlayer, "Player");
            Set(P.LayerPouch, "Pouch");
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetupPhysics()
        {
            // Гильзы не бьются об оружие, магазины, друг друга и игрока.
            Physics.IgnoreLayerCollision(P.LayerCasing, P.LayerWeapon, true);
            Physics.IgnoreLayerCollision(P.LayerCasing, P.LayerMagazine, true);
            Physics.IgnoreLayerCollision(P.LayerCasing, P.LayerCasing, true);
            Physics.IgnoreLayerCollision(P.LayerCasing, P.LayerPlayer, true);
            // Магазин в руке не толкает автомат (вставка в шахту).
            Physics.IgnoreLayerCollision(P.LayerMagazine, P.LayerWeapon, true);
            Physics.IgnoreLayerCollision(P.LayerWeapon, P.LayerPlayer, true);
            Physics.IgnoreLayerCollision(P.LayerMagazine, P.LayerPlayer, true);
            // Подсумок — только зона для руки, с физикой не взаимодействует.
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(P.LayerPouch, i, true);
            Physics.defaultSolverIterations = 8;
            Physics.reuseCollisionCallbacks = true;
            Time.fixedDeltaTime = 1f / 72f;
        }

        static void SetupAndroid()
        {
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.vrrange.aksrange");
            PlayerSettings.productName = "AKS VR Range";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            // Quest 3 на прошивках до v74 — Android 12L (API 32); шаблон ставил минимум 34 и APK не ставился.
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;

            // Качество Android: MSAA 4x, мягкие тени выключены, теней немного.
            var names = QualitySettings.names;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                if (names[i].Contains("Performance") || i == 1)
                {
                    QualitySettings.antiAliasing = 4;
                    QualitySettings.vSyncCount = 0;
                }
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static void SetupOpenXR()
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null) { Debug.LogWarning("[VRRange] OpenXR Android settings not found"); return; }
            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.foveatedRenderingApi = OpenXRSettings.BackendFovationApi.SRPFoveation;
            var fov = settings.GetFeature<FoveatedRenderingFeature>();
            if (fov != null) fov.enabled = true;
            else Debug.LogWarning("[VRRange] FoveatedRenderingFeature not found");
            EditorUtility.SetDirty(settings);
        }

        static void SetupSimulator()
        {
            // Импорт сэмпла XR Interaction Simulator установленного XRI (для проверки без шлема).
            const string simPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/XR Interaction Simulator/XR Interaction Simulator.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(simPath) == null)
            {
                var sample = Sample.FindByPackage("com.unity.xr.interaction.toolkit", "3.5.1")
                    .FirstOrDefault(s => s.displayName == "XR Interaction Simulator");
                if (!string.IsNullOrEmpty(sample.displayName) && !sample.isImported)
                {
                    sample.Import(Sample.ImportOptions.HideImportWindow);
                    AssetDatabase.Refresh();
                }
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(simPath);
            if (prefab == null)
            {
                var guids = AssetDatabase.FindAssets("XR Interaction Simulator t:Prefab");
                if (guids.Length > 0) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            var settingsAsset = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset");
            if (settingsAsset == null || prefab == null)
            {
                Debug.LogWarning("[VRRange] Simulator not configured (prefab or settings missing)");
                return;
            }
            var so = new SerializedObject(settingsAsset);
            so.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab").boolValue = true;
            so.FindProperty("m_AutomaticallyInstantiateInEditorOnly").boolValue = true;
            so.FindProperty("m_UseClassic").boolValue = false;
            so.FindProperty("m_SimulatorPrefab").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
