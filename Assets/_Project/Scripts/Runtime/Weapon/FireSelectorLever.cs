using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Рычаг переводчика огня справа на ствольной коробке. Схватить и сдвинуть вверх/вниз:
    /// три фиксированных положения — верх (предохранитель), середина (автомат), низ (одиночный).
    /// </summary>
    public class FireSelectorLever : XRBaseInteractable, IHandPoseSource
    {
        [SerializeField] WeaponConfig config;
        [SerializeField] Transform weaponRoot;
        [SerializeField] HandPose handPose;

        /// <summary>Запрошено новое положение (индекс FireMode).</summary>
        public event Action<FireMode> ModeRequested;

        /// <summary>Текущее положение, которое показывает рычаг (ставит Firearm).</summary>
        public FireMode CurrentMode { get; set; }

        float _startHeight;
        int _startIndex;

        protected override void Awake()
        {
            base.Awake();
            distanceCalculationMode = DistanceCalculationMode.ColliderVolume;
        }

        float Height(Vector3 p)
        {
            var root = weaponRoot != null ? weaponRoot : transform;
            return Vector3.Dot(p - root.position, root.up);
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            _startHeight = Height(args.interactorObject.GetAttachTransform(this).position);
            _startIndex = (int)CurrentMode;
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || !isSelected) return;

            float step = config != null ? config.selectorStepDistance : 0.025f;
            float dh = Height(interactorsSelecting[0].GetAttachTransform(this).position) - _startHeight;
            // Рука вниз → следующее положение (Safe → Auto → Single).
            int index = Mathf.Clamp(_startIndex + Mathf.RoundToInt(-dh / step), 0, 2);
            if (index != (int)CurrentMode) ModeRequested?.Invoke((FireMode)index);
        }

        public bool TryGetHandPose(IXRSelectInteractor interactor, out HandPose pose, out Transform anchor)
        {
            pose = handPose;
            anchor = null;
            return true;
        }
    }
}
