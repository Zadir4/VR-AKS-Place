using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace VRRange
{
    /// <summary>
    /// Поза оружия от рук:
    /// — одна рука: оружие следует за рукой в её точке хвата;
    /// — рукоять + цевьё: положение задаёт основная рука, направление ствола — вектор от основной руки ко второй,
    ///   крен — от основной руки;
    /// — смена конфигурации хвата сглаживается, без рывков.
    /// </summary>
    public class WeaponGrabTransformer : XRBaseGrabTransformer
    {
        [SerializeField] WeaponConfig config;

        protected override RegistrationMode registrationMode => RegistrationMode.SingleAndMultiple;

        IXRSelectInteractor _lastPrimary;
        IXRSelectInteractor _lastSecondary;
        Pose _blendFromLocal;      // поза «до» в системе основной руки
        float _blendT = 1f;
        Pose _lastOutput;
        bool _hasOutput;

        public override void OnGrab(XRGrabInteractable grabInteractable)
        {
            base.OnGrab(grabInteractable);
            _hasOutput = false;
            _lastPrimary = null;
            _lastSecondary = null;
            _blendT = 1f;
        }

        public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
        {
            var weapon = grabInteractable as WeaponGrabInteractable;
            var selecting = grabInteractable.interactorsSelecting;
            if (weapon == null || selecting.Count == 0) return;

            // Основная рука: на пистолетной рукояти, иначе — первая схватившая.
            var primary = weapon.FiringInteractor ?? selecting[0];
            var secondary = weapon.FiringInteractor != null ? weapon.SupportInteractor : null;

            var primaryAttach = primary.GetAttachTransform(grabInteractable);
            var localPrimary = weapon.GetLocalAttachPose(primary);
            Pose result = FollowOne(primaryAttach, localPrimary);

            if (secondary != null)
            {
                var secondaryAttach = secondary.GetAttachTransform(grabInteractable);
                var localSecondary = weapon.GetLocalAttachPose(secondary);
                Vector3 worldDir = secondaryAttach.position - primaryAttach.position;
                Vector3 localDir = localSecondary.position - localPrimary.position;
                if (worldDir.sqrMagnitude > 1e-4f && localDir.sqrMagnitude > 1e-4f)
                {
                    // Крен берём от основной руки: «верх» оружия при одноручном хвате.
                    Vector3 up = result.rotation * Vector3.up;
                    Quaternion worldLook = Quaternion.LookRotation(worldDir.normalized, up);
                    Quaternion localLook = Quaternion.LookRotation(localDir.normalized, Vector3.up);
                    Quaternion rot = worldLook * Quaternion.Inverse(localLook);
                    result = new Pose(primaryAttach.position - rot * localPrimary.position, rot);
                }
            }

            // Смена конфигурации хвата → плавный переход из прошлой позы.
            if (primary != _lastPrimary || secondary != _lastSecondary)
            {
                if (_hasOutput && _lastPrimary != null)
                {
                    // Запоминаем прошлую позу относительно текущей основной руки, чтобы переход «ехал» вместе с рукой.
                    var inv = Quaternion.Inverse(primaryAttach.rotation);
                    _blendFromLocal = new Pose(inv * (_lastOutput.position - primaryAttach.position), inv * _lastOutput.rotation);
                    _blendT = 0f;
                }
                _lastPrimary = primary;
                _lastSecondary = secondary;
            }

            if (_blendT < 1f)
            {
                if (updatePhase == XRInteractionUpdateOrder.UpdatePhase.Dynamic)
                {
                    float time = config != null ? config.twoHandBlendTime : 0.12f;
                    _blendT = Mathf.Clamp01(_blendT + Time.deltaTime / Mathf.Max(0.01f, time));
                }
                float s = Mathf.SmoothStep(0f, 1f, _blendT);
                var fromPos = primaryAttach.position + primaryAttach.rotation * _blendFromLocal.position;
                var fromRot = primaryAttach.rotation * _blendFromLocal.rotation;
                result = new Pose(Vector3.Lerp(fromPos, result.position, s), Quaternion.Slerp(fromRot, result.rotation, s));
            }

            targetPose = result;
            _lastOutput = result;
            _hasOutput = true;
        }

        static Pose FollowOne(Transform attach, Pose local)
        {
            Quaternion rot = attach.rotation * Quaternion.Inverse(local.rotation);
            Vector3 pos = attach.position - rot * local.position;
            return new Pose(pos, rot);
        }
    }
}
