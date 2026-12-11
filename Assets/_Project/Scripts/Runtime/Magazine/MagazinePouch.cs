using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Подсумок на поясе. Следует за головой по горизонтали и повороту по Y с задержкой.
    /// Рука в зоне подсумка + Grip → в руке появляется полный магазин 30/30. Запас бесконечный.
    /// </summary>
    public class MagazinePouch : XRBaseInteractable
    {
        [SerializeField] WeaponConfig config;
        [SerializeField] Transform head;
        [Tooltip("Пол рига (XR Origin) — для расчёта высоты пояса")]
        [SerializeField] Transform floor;
        [Tooltip("Высота пояса как доля роста (высоты глаз)")]
        [SerializeField] float beltHeightFactor = 0.62f;
        [SerializeField] float minBeltHeight = 0.6f;
        [Tooltip("Смещение подсумка относительно центра тела (x — вправо, z — вперёд), м")]
        [SerializeField] Vector3 bodyOffset = new Vector3(-0.08f, 0f, 0.14f);
        [Tooltip("Скорость следования по позиции")]
        [SerializeField] float followPosition = 10f;
        [Tooltip("Скорость следования по повороту")]
        [SerializeField] float followYaw = 3f;
        [Tooltip("Поворот головы до этого угла не разворачивает пояс")]
        [SerializeField] float yawDeadZone = 20f;
        [SerializeField] Renderer pouchRenderer;
        [SerializeField] Color idleColor = new Color(0.25f, 0.22f, 0.15f, 0.35f);
        [SerializeField] Color hoverColor = new Color(0.9f, 0.75f, 0.3f, 0.55f);

        float _yaw;
        IXRSelectInteractor _pending;
        MaterialPropertyBlock _mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        protected override void Awake()
        {
            base.Awake();
            _mpb = new MaterialPropertyBlock();
            distanceCalculationMode = DistanceCalculationMode.ColliderVolume;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (head == null && Camera.main != null) head = Camera.main.transform;
            if (head != null) _yaw = head.eulerAngles.y;
            SetColor(idleColor);
        }

        void LateUpdate()
        {
            if (head == null) return;
            // Поворот по Y с задержкой; мелкие повороты головы (в пределах мёртвой зоны) пояс не крутят.
            float headYaw = head.eulerAngles.y;
            float diff = Mathf.DeltaAngle(_yaw, headYaw);
            if (Mathf.Abs(diff) > yawDeadZone)
            {
                float targetYaw = headYaw - Mathf.Sign(diff) * yawDeadZone;
                _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-followYaw * Time.deltaTime));
            }

            float floorY = floor != null ? floor.position.y : 0f;
            float eye = head.position.y - floorY;
            float beltY = floorY + Mathf.Max(minBeltHeight, eye * beltHeightFactor);
            var rot = Quaternion.Euler(0f, _yaw, 0f);
            var target = new Vector3(head.position.x, beltY, head.position.z) + rot * bodyOffset;
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-followPosition * Time.deltaTime));
            transform.rotation = rot;
        }

        protected override void OnHoverEntered(HoverEnterEventArgs args)
        {
            base.OnHoverEntered(args);
            SetColor(hoverColor);
        }

        protected override void OnHoverExited(HoverExitEventArgs args)
        {
            base.OnHoverExited(args);
            if (!isHovered) SetColor(idleColor);
        }

        void SetColor(Color c)
        {
            if (pouchRenderer == null) return;
            _mpb.SetColor(BaseColorId, c);
            pouchRenderer.SetPropertyBlock(_mpb);
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            // Подмена выбора делается в ProcessInteractable, вне колбэка выбора.
            _pending = args.interactorObject;
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || _pending == null) return;

            var interactor = _pending;
            _pending = null;
            var mgr = MagazineManager.Instance;
            if (mgr == null || !isSelected) return;

            var attach = interactor.GetAttachTransform(this);
            // Магазин «как банка в кулаке»: верх — вверх, горловина над кулаком.
            var rot = attach.rotation;
            var pos = attach.position + rot * new Vector3(0f, 0.075f, 0.01f);
            int capacity = config != null ? config.magazineCapacity : 30;
            var mag = mgr.Spawn(new MagazineState(capacity), pos, rot);

            interactionManager.SelectExit(interactor, this);
            if (mag != null)
            {
                interactionManager.SelectEnter(interactor, mag);
                var audio = AudioManager.Instance;
                if (audio != null && audio.Config != null) audio.Play(audio.Config.magazineFromPouch, pos);
                Haptics.Send(interactor, 0.2f, 0.03f);
            }
        }
    }
}
