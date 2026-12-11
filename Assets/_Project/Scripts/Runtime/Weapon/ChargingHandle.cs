using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Рукоять затворной рамы (справа). Хватается свободной рукой и оттягивается назад вдоль оси
    /// ствольной коробки на ход рамы. Отпустили или вернули вперёд — рама возвращается пружиной.
    /// Полный цикл (задний упор → переднее положение) вызывает <see cref="Cycled"/>.
    /// </summary>
    public class ChargingHandle : XRBaseInteractable, IHandPoseSource
    {
        [SerializeField] WeaponConfig config;
        [Tooltip("Корень оружия: ось хода — его -Z (назад)")]
        [SerializeField] Transform weaponRoot;
        [SerializeField] HandPose handPose;

        /// <summary>Текущий ход рамы от рук, м (0 — переднее положение).</summary>
        public float Offset { get; private set; }
        /// <summary>Нормированный ход 0..1.</summary>
        public float Normalized => config != null && config.boltTravel > 0f ? Offset / config.boltTravel : 0f;
        public bool IsHeld => isSelected;
        public IXRSelectInteractor HoldingInteractor => isSelected ? interactorsSelecting[0] : null;

        /// <summary>Рама дошла до заднего упора.</summary>
        public event Action ReachedRear;
        /// <summary>Рама вернулась вперёд после заднего упора — полный цикл взвода.</summary>
        public event Action Cycled;

        float _grabAlong;
        float _grabOffset;
        bool _rearReached;

        float Travel => config != null ? config.boltTravel : 0.115f;

        protected override void Awake()
        {
            base.Awake();
            distanceCalculationMode = DistanceCalculationMode.ColliderVolume;
        }

        Vector3 RearAxis => weaponRoot != null ? -weaponRoot.forward : -transform.forward;

        /// <summary>Положение руки вдоль оси хода относительно оружия (оружие может двигаться в другой руке).</summary>
        float AlongAxis(Vector3 p)
        {
            var origin = weaponRoot != null ? weaponRoot.position : transform.position;
            return Vector3.Dot(p - origin, RearAxis);
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            var p = args.interactorObject.GetAttachTransform(this).position;
            _grabAlong = AlongAxis(p);
            _grabOffset = Offset;
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic) return;

            float travel = Travel;
            if (isSelected)
            {
                var p = interactorsSelecting[0].GetAttachTransform(this).position;
                float along = AlongAxis(p) - _grabAlong;
                Offset = Mathf.Clamp(_grabOffset + along, 0f, travel);
            }
            else if (Offset > 0f)
            {
                // Возвратная пружина.
                float speed = config != null ? config.boltReturnSpeed : 2.2f;
                Offset = Mathf.MoveTowards(Offset, 0f, speed * Time.deltaTime);
            }

            float rearThreshold = (config != null ? config.boltRearThreshold : 0.92f) * travel;
            if (!_rearReached && Offset >= rearThreshold)
            {
                _rearReached = true;
                ReachedRear?.Invoke();
            }
            else if (_rearReached && Offset <= travel * 0.08f)
            {
                _rearReached = false;
                Cycled?.Invoke();
            }
        }

        /// <summary>Сброс в переднее положение (сброс стрельбища).</summary>
        public void ResetHandle()
        {
            Offset = 0f;
            _rearReached = false;
        }

        public bool TryGetHandPose(IXRSelectInteractor interactor, out HandPose pose, out Transform anchor)
        {
            pose = handPose;
            anchor = null;
            return true;
        }
    }
}
