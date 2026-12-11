using UnityEditor;
using UnityEngine;

namespace VRRange.EditorTools
{
    /// <summary>Полная сборка проекта по шагам (то же, что пункты 1–6 меню по очереди).</summary>
    public static class BuildAll
    {
        [MenuItem("Tools/VRRange/Build Everything (1-6)", priority = 0)]
        public static void Run()
        {
            ProjectSetup.Run();
            AssetFactory.Run();
            AudioFactory.Run();
            PrefabFactory.Run();
            RigFactory.Run();
            SceneFactory.Run();
            Debug.Log("[VRRange] BUILD ALL DONE");
        }

        public static void SceneAndPreviews()
        {
            SceneFactory.Run();
            SceneFactory.RenderPreviews();
        }

        /// <summary>Для batchmode: пересобрать контент (без настроек проекта) и отрендерить превью.</summary>
        public static void ContentAndPreviews()
        {
            AssetFactory.Run();
            PrefabFactory.Run();
            RigFactory.Run();
            SceneFactory.Run();
            SceneFactory.RenderPreviews();
        }
    }
}
