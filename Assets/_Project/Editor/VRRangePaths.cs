using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRRange.EditorTools
{
    /// <summary>Пути и константы проекта для Editor-скриптов.</summary>
    public static class P
    {
        public const string Root = "Assets/_Project";
        public const string Prefabs = Root + "/Prefabs";
        public const string Materials = Root + "/Materials";
        public const string Textures = Root + "/Textures";
        public const string Meshes = Root + "/Meshes";
        public const string VFX = Root + "/VFX";
        public const string Audio = Root + "/Audio";
        public const string SO = Root + "/ScriptableObjects";
        public const string Poses = SO + "/HandPoses";
        public const string Scenes = Root + "/Scenes";
        public const string ScenePath = Scenes + "/Range.unity";

        public const string AksFbx = "Assets/Assets/aks-74u.fbx";
        public const string PolygonFbx = "Assets/Assets/Assaut_poligon.fbx";
        public const string CaseFbx = "Assets/Assets/Case.fbx";
        public const string TexRoot = "Assets/Assets/Assaut Textures";
        public const string LeftHandFbx = "Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models/LeftHand.fbx";
        public const string RightHandFbx = "Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models/RightHand.fbx";
        public const string TemplateRig = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Variant.prefab";
        public const string TmpFont = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        // Слои.
        public const int LayerWeapon = 6;
        public const int LayerMagazine = 7;
        public const int LayerCasing = 8;
        public const int LayerTarget = 9;
        public const int LayerPlayer = 10;
        public const int LayerPouch = 11;

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static void EnsureAllFolders()
        {
            foreach (var f in new[] { Prefabs, Materials, Textures, Meshes, VFX, Audio, SO, Poses, Scenes, Prefabs + "/FX", Audio + "/Generated" })
                EnsureFolder(f);
        }

        /// <summary>Создать или обновить ассет (сохраняя GUID, чтобы ссылки не ломались).</summary>
        public static T CreateOrReplace<T>(T asset, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(asset, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Загрузить или создать ScriptableObject.</summary>
        public static T LoadOrCreateSO<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }
    }
}
