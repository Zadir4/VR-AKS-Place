using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace VRRange.Tests
{
    /// <summary>
    /// Хват и меню без шлема: правый Near-Far Interactor переносится к пистолетной рукоятке,
    /// Grip подаётся вручную — автомат должен оказаться в руке; кнопка меню открывает панель.
    /// </summary>
    public class GrabMenuTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Range", LoadSceneMode.Single);
            for (int i = 0; i < 20; i++) yield return null;
            // Без шлема XR Input Modality Manager выключает контроллеры — включаем их вручную.
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb.GetType().Name == "XRInputModalityManager") mb.enabled = false;
            foreach (var nf in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                nf.transform.parent.gameObject.SetActive(true);
            yield return null;
            LogAssert.ignoreFailingMessages = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_fake != null) { InputSystem.RemoveDevice(_fake); _fake = null; }
            yield return null;
        }

        InputDevice _fake;

        static NearFarInteractor RightInteractor() =>
            Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(i => i.handedness == InteractorHandedness.Right);

        static void Dump(NearFarInteractor nf)
        {
            var near = nf.nearInteractionCaster as SphereInteractionCaster;
            Debug.Log($"[VRRange][grab] interactor active={nf.isActiveAndEnabled} layer={LayerMask.LayerToName(nf.gameObject.layer)} " +
                      $"interactionLayers={nf.interactionLayers.value} nearCasting={nf.enableNearCasting} farCasting={nf.enableFarCasting} " +
                      $"manager={(nf.interactionManager != null ? nf.interactionManager.name : "null")} " +
                      $"near={(near != null ? $"mask={near.physicsLayerMask.value} radius={near.castRadius} trig={near.physicsTriggerInteraction} enabled={near.enabled}" : "null")} " +
                      $"selectMode={nf.selectInput.inputSourceMode} pos={nf.transform.position:F3}");
            var group = nf.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRInteractionGroup>();
            if (group != null) Debug.Log($"[VRRange][grab] group={group.name} active={group.activeInteractor} focus={group.focusInteractor}");
            var targets = new List<IXRInteractable>();
            nf.GetValidTargets(targets);
            Debug.Log("[VRRange][grab] valid targets: " + string.Join(", ", targets.Select(t => (t as Component)?.name)));
        }

        [UnityTest]
        public IEnumerator RightHand_GrabsPistolGrip()
        {
            var fa = Object.FindFirstObjectByType<Firearm>();
            var grab = fa.GetComponent<XRGrabInteractable>();
            var nf = RightInteractor();
            Debug.Log($"[VRRange][grab] weapon interactionLayers={grab.interactionLayers.value} registered={grab.interactionManager != null} " +
                      $"colliders={string.Join(",", grab.colliders.Select(c => c.name + ":" + LayerMask.LayerToName(c.gameObject.layer)))}");

            var grip = fa.transform.Find("Grip_Pistol") ?? fa.GetComponentsInChildren<Transform>().First(t => t.name == "Grip_Pistol");
            var gripCol = grip.GetComponent<Collider>();
            // Контроллер держит TrackedPoseDriver; без шлема позы нет — двигаем сам контроллер.
            var controller = nf.transform.parent;
            for (int i = 0; i < 10; i++)
            {
                controller.position = gripCol.bounds.center;
                yield return null;
            }
            Dump(nf);

            nf.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
            nf.selectInput.QueueManualState(true, 1f);
            for (int i = 0; i < 10; i++)
            {
                controller.position = gripCol.bounds.center;
                yield return null;
            }
            Dump(nf);
            Assert.IsTrue(grab.isSelected, "Автомат не взят правой рукой");
            Assert.IsTrue(nf.interactablesSelected.Contains(grab), "Правая рука держит не автомат");

            nf.selectInput.QueueManualState(false, 0f);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(grab.isSelected, "Автомат не отпустился");
        }

        [UnityTest]
        public IEnumerator Pouch_GivesMagazine()
        {
            var pouch = Object.FindFirstObjectByType<MagazinePouch>();
            Assert.NotNull(pouch, "Нет подсумка");
            var nf = Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(i => i.handedness == InteractorHandedness.Left);
            var controller = nf.transform.parent;
            var col = pouch.GetComponentInChildren<Collider>();
            for (int i = 0; i < 10; i++) { controller.position = col.bounds.center; yield return null; }
            Dump(nf);
            nf.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
            nf.selectInput.QueueManualState(true, 1f);
            for (int i = 0; i < 10; i++) { controller.position = col.bounds.center; yield return null; }
            Dump(nf);
            Assert.IsTrue(nf.interactablesSelected.Any(s => (s as Component) != null && (s as Component).GetComponent<MagazineInteractable>() != null),
                "Из подсумка не взят магазин");
        }

        [UnityTest]
        public IEnumerator MenuButton_OpensMenu()
        {
            var menu = Object.FindFirstObjectByType<SettingsMenu>(FindObjectsInactive.Include);
            Assert.NotNull(menu, "Нет меню");
            var panel = menu.GetComponentsInChildren<Transform>(true).First(t => t.name == "Panel");
            Assert.IsFalse(panel.gameObject.activeInHierarchy, "Меню открыто на старте");

            // Виртуальный левый контроллер с кнопкой меню (как у Oculus Touch / Touch Plus в OpenXR).
            const string layout = @"{ ""name"": ""TestTouchController"", ""extend"": ""XRController"",
                ""controls"": [ { ""name"": ""menu"", ""layout"": ""Button"", ""usage"": ""MenuButton"", ""aliases"": [""menuButton""] } ] }";
            InputSystem.RegisterLayout(layout);
            _fake = InputSystem.AddDevice("TestTouchController");
            InputSystem.SetDeviceUsage(_fake, CommonUsages.LeftHand);
            yield return null;
            var button = (ButtonControl)_fake["menu"];
            using (StateEvent.From(_fake, out var ev)) { button.WriteValueIntoEvent(1f, ev); InputSystem.QueueEvent(ev); }
            yield return null;
            yield return null;
            using (StateEvent.From(_fake, out var ev)) { button.WriteValueIntoEvent(0f, ev); InputSystem.QueueEvent(ev); }
            yield return null;
            Assert.IsTrue(panel.gameObject.activeInHierarchy, "Панель меню не активна после открытия");
            var cam = Camera.main;
            var vp = cam.WorldToViewportPoint(panel.position);
            Debug.Log($"[VRRange][menu] panel pos={panel.position:F2} cam={cam.transform.position:F2} viewport={vp:F2} layer={LayerMask.LayerToName(panel.gameObject.layer)} culled={(cam.cullingMask & (1 << panel.gameObject.layer)) == 0}");
            Assert.IsTrue(vp.z > 0 && vp.x > 0 && vp.x < 1 && vp.y > 0 && vp.y < 1, "Меню вне поля зрения");
        }
    }
}
