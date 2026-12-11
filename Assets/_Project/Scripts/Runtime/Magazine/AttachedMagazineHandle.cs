using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Присоединённый магазин как деталь оружия. Его можно взять (Grip), но он не выходит из шахты,
    /// пока не нажат Trigger (защёлка). После нажатия магазин отделяется и остаётся в руке.
    /// </summary>
    public class AttachedMagazineHandle : XRBaseInteractable, IHandPoseSource
    {
        [SerializeField] HandPose handPose;

        /// <summary>Рука, держащая магазин, нажала защёлку.</summary>
        public event Action<IXRSelectInteractor> ReleaseRequested;

        protected override void Awake()
        {
            base.Awake();
            distanceCalculationMode = DistanceCalculationMode.ColliderVolume;
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || !isSelected) return;
            var interactor = interactorsSelecting[0];
            if (interactor is XRBaseInputInteractor input && input.activateInput.ReadWasPerformedThisFrame())
                ReleaseRequested?.Invoke(interactor);
        }

        public bool TryGetHandPose(IXRSelectInteractor interactor, out HandPose pose, out Transform anchor)
        {
            pose = handPose;
            anchor = null;
            return true;
        }
    }
}
