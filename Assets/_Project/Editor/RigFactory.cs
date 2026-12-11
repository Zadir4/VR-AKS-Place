using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace VRRange.EditorTools
{
    /// <summary>
    /// Prefab Variant шаблонного XR Origin: руки вместо моделей контроллеров, подсумок, тряска камеры,
    /// без прыжка (A занята сбросом магазина) и без взгляд-интерактора.
    /// </summary>
    public static class RigFactory
    {
        public const string RigPath = P.Prefabs + "/XR Rig VRRange.prefab";

        [MenuItem("Tools/VRRange/5. Player Rig")]
        public static void Run()
        {
            var baseRig = AssetDatabase.LoadAssetAtPath<GameObject>(P.TemplateRig);
            if (baseRig == null) { Debug.LogError("[VRRange] Шаблонный риг не найден: " + P.TemplateRig); return; }

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(baseRig);
            rig.name = "XR Rig VRRange";
            DumpHierarchy(rig);

            var origin = rig.GetComponent<XROrigin>();
            var cam = origin.Camera;
            var offset = origin.CameraFloorOffsetObject.transform;

            // Прыжок и взгляд — выключаем.
            foreach (var j in rig.GetComponentsInChildren<JumpProvider>(true)) j.gameObject.SetActive(false);
            foreach (var g in rig.GetComponentsInChildren<XRGazeInteractor>(true)) g.gameObject.SetActive(false);
            // Модели контроллеров и подсказки — заменяются руками.
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("Controller Visual") || t.name.Contains("Affordance Callouts") || t.name.StartsWith("Pinch_Pointer"))
                    t.gameObject.SetActive(false);
            // Подсказки шаблона скрыты — их контроллер взгляда иначе сыплет ошибками о неактивных объектах.
            foreach (var mb in rig.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null && mb.GetType().Name == "CalloutGazeController") mb.enabled = false;

            // Ближний захват должен видеть триггеры (подсумок, рукоятка затвора, переводчик).
            // В шаблоне маска ближнего захвата — только Default, а автомат, магазин и подсумок лежат на своих слоях:
            // без этих слоёв рука их не видит, хотя Grip нажимается (пальцы сгибаются).
            int nearMask = (1 << 0) | (1 << P.LayerWeapon) | (1 << P.LayerMagazine) | (1 << P.LayerPouch);
            foreach (var c in rig.GetComponentsInChildren<SphereInteractionCaster>(true))
            {
                c.physicsTriggerInteraction = QueryTriggerInteraction.Collide;
                c.physicsLayerMask = nearMask;
            }
            // Луч телепорта должен видеть зону песка (она на слое Ignore Raycast, чтобы не ловить пули).
            foreach (var ray in rig.GetComponentsInChildren<XRRayInteractor>(true))
                if (ray.name.Contains("Teleport")) ray.raycastMask |= 1 << 2;

            var nearFar = rig.GetComponentsInChildren<NearFarInteractor>(true);
            var left = nearFar.FirstOrDefault(n => n.handedness == InteractorHandedness.Left) ?? nearFar.FirstOrDefault(n => n.name.Contains("Left") || n.transform.parent.name.Contains("Left"));
            var right = nearFar.FirstOrDefault(n => n.handedness == InteractorHandedness.Right) ?? nearFar.FirstOrDefault(n => n != left);
            var managers = rig.GetComponentsInChildren<ControllerInputActionManager>(true);
            var leftMgr = managers.FirstOrDefault(m => m.name.Contains("Left"));
            var rightMgr = managers.FirstOrDefault(m => m.name.Contains("Right"));

            // Левый стик — плавное движение, правый — поворот + телепорт вперёд.
            if (leftMgr != null) EU.Bool(leftMgr, "m_SmoothMotionEnabled", true);
            if (rightMgr != null)
            {
                EU.Bool(rightMgr, "m_SmoothMotionEnabled", false);
                EU.Bool(rightMgr, "m_SmoothTurnEnabled", false);
            }

            // Руки.
            AddHand(left, InteractorHandedness.Left, PrefabFactory.HandLeftPath, new Vector3(-0.038f, 0.004f, 0.004f), new Vector3(0f, 0f, 90f));
            AddHand(right, InteractorHandedness.Right, PrefabFactory.HandRightPath, new Vector3(0.038f, 0.004f, 0.004f), new Vector3(0f, 0f, -90f));

            // Компоненты игрока.
            var pr = rig.GetComponent<PlayerRig>() ?? rig.AddComponent<PlayerRig>();
            EU.Ref(pr, "head", cam);
            EU.Ref(pr, "cameraOffset", offset);
            EU.Ref(pr, "leftInteractor", left);
            EU.Ref(pr, "rightInteractor", right);
            EU.Ref(pr, "leftInputManager", leftMgr);
            EU.Ref(pr, "rightInputManager", rightMgr);

            var shake = rig.GetComponent<CameraShake>() ?? rig.AddComponent<CameraShake>();
            EU.Ref(shake, "target", offset);

            // Подсумок на поясе (следует за головой с запаздыванием).
            var pouchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFactory.PouchPath);
            var pouch = (GameObject)PrefabUtility.InstantiatePrefab(pouchPrefab, rig.transform);
            var mp = pouch.GetComponent<MagazinePouch>();
            EU.Ref(mp, "head", cam.transform);
            EU.Ref(mp, "floor", rig.transform);

            // Сам риг — слой Player (оружие и магазины его не толкают). Руки и контроллеры — тоже.
            rig.layer = P.LayerPlayer;

            var saved = PrefabUtility.SaveAsPrefabAsset(rig, RigPath, out bool ok);
            Object.DestroyImmediate(rig);
            Debug.Log(ok ? "[VRRange] Rig variant saved" : "[VRRange] Rig save FAILED");
        }

        static void AddHand(NearFarInteractor interactor, InteractorHandedness hand, string prefabPath, Vector3 pos, Vector3 rot)
        {
            if (interactor == null) { Debug.LogError("[VRRange] NearFarInteractor для руки не найден: " + hand); return; }
            var controller = interactor.transform.parent != null ? interactor.transform.parent : interactor.transform;
            var hv = EU.Child(controller, hand == InteractorHandedness.Left ? "Hand Visual L" : "Hand Visual R", P.LayerPlayer);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), hv.transform);
            var visual = hv.AddComponent<HandVisual>();
            EU.Ref(visual, "interactor", interactor);
            EU.Int(visual, "handedness", (int)hand);
            EU.Ref(visual, "handRoot", model.transform);
            EU.Vec3(visual, "positionOffset", pos);
            EU.Vec3(visual, "rotationOffset", rot);
            EU.Ref(visual, "relaxedPose", AssetFactory.Pose("Relaxed"));
        }

        static void DumpHierarchy(GameObject rig)
        {
            var sb = new StringBuilder();
            void Walk(Transform t, int d)
            {
                sb.Append(' ', d * 2).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)").Append(" : ");
                sb.AppendLine(string.Join(", ", t.GetComponents<Component>().Select(c => c != null ? c.GetType().Name : "null")));
                foreach (Transform c in t) Walk(c, d + 1);
            }
            Walk(rig.transform, 0);
            System.IO.File.WriteAllText("Library/VRRangeRig.txt", sb.ToString());
        }
    }
}
