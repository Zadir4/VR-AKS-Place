using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Модель руки на контроллере с процедурными позами хвата.
    /// Свободная рука сгибает пальцы по Grip/Trigger; при хвате детали — поза детали
    /// и (если деталь задаёт якорь) рука визуально прилипает к ней.
    /// Ось сгиба каждого сустава вычисляется по bind-позе модели, поэтому подходит любая
    /// модель руки с суставами XR Hands (L_/R_IndexProximal и т.д.).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class HandVisual : MonoBehaviour
    {
        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

        [SerializeField] NearFarInteractor interactor;
        [SerializeField] InteractorHandedness handedness = InteractorHandedness.Right;
        [Tooltip("Корень модели руки (дочерний объект)")]
        [SerializeField] Transform handRoot;
        [Tooltip("Положение корня модели руки относительно позы контроллера, м")]
        [SerializeField] Vector3 positionOffset = new Vector3(0.038f, 0.004f, 0.004f);
        [Tooltip("Поворот модели руки относительно позы контроллера, градусы")]
        [SerializeField] Vector3 rotationOffset = new Vector3(0f, 0f, -90f);
        [Tooltip("Поза «расслабленной» руки (Grip/Trigger не нажаты)")]
        [SerializeField] HandPose relaxedPose;
        [Tooltip("Скорость сгибания пальцев")]
        [SerializeField] float curlSpeed = 16f;
        [Tooltip("Скорость «прилипания» руки к детали")]
        [SerializeField] float snapSpeed = 18f;

        [Header("Максимальные углы сгиба (проксимальная, средняя, дистальная фаланги)")]
        [SerializeField] Vector3 fingerMaxAngles = new Vector3(70f, 95f, 65f);
        [SerializeField] Vector3 thumbMaxAngles = new Vector3(25f, 35f, 55f);

        Transform[,] _joints = new Transform[5, 3];
        Quaternion[,] _rest = new Quaternion[5, 3];
        Vector3[,] _axes = new Vector3[5, 3];
        readonly float[] _curl = new float[5];
        bool _rigReady;

        IHandPoseSource _source;
        IXRSelectInteractable _selected;
        float _snapWeight;
        Pose _lastAnchorPose;

        public InteractorHandedness Handedness => handedness;
        public NearFarInteractor Interactor => interactor;

        void Awake()
        {
            BuildRig();
        }

        void OnEnable()
        {
            if (interactor != null)
            {
                interactor.selectEntered.AddListener(OnSelectEntered);
                interactor.selectExited.AddListener(OnSelectExited);
            }
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDisable()
        {
            if (interactor != null)
            {
                interactor.selectEntered.RemoveListener(OnSelectEntered);
                interactor.selectExited.RemoveListener(OnSelectExited);
            }
            Application.onBeforeRender -= OnBeforeRender;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            _selected = args.interactableObject;
            // Поиск компонента — только в момент хвата, не каждый кадр.
            _source = args.interactableObject.transform.GetComponent<IHandPoseSource>();
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.interactableObject != _selected) return;
            _selected = null;
            _source = null;
        }

        void BuildRig()
        {
            if (handRoot == null) return;
            string prefix = handedness == InteractorHandedness.Left ? "L_" : "R_";
            var wrist = FindDeep(handRoot, prefix + "Wrist");
            var indexProx = FindDeep(handRoot, prefix + "IndexProximal");
            var littleProx = FindDeep(handRoot, prefix + "LittleProximal");
            if (wrist == null || indexProx == null || littleProx == null)
            {
                Debug.LogWarning("[VRRange] HandVisual: суставы руки не найдены", this);
                return;
            }

            // Нормаль ладони по bind-позе: вектор от тыльной стороны в ладонь.
            var a = indexProx.position - wrist.position;
            var b = littleProx.position - wrist.position;
            var back = Vector3.Cross(a, b).normalized;
            var palm = handedness == InteractorHandedness.Right ? -back : back;

            for (int f = 0; f < 5; f++)
            {
                string n = prefix + FingerNames[f];
                if (f == 0)
                {
                    _joints[f, 0] = FindDeep(handRoot, n + "Metacarpal");
                    _joints[f, 1] = FindDeep(handRoot, n + "Proximal");
                    _joints[f, 2] = FindDeep(handRoot, n + "Distal");
                }
                else
                {
                    _joints[f, 0] = FindDeep(handRoot, n + "Proximal");
                    _joints[f, 1] = FindDeep(handRoot, n + "Intermediate");
                    _joints[f, 2] = FindDeep(handRoot, n + "Distal");
                }

                for (int j = 0; j < 3; j++)
                {
                    var t = _joints[f, j];
                    if (t == null) continue;
                    _rest[f, j] = t.localRotation;
                    // Направление фаланги — к следующему суставу (или к кончику).
                    Transform next = j < 2 ? _joints[f, j + 1] : (t.childCount > 0 ? t.GetChild(0) : null);
                    Vector3 dir = next != null ? (next.position - t.position).normalized : t.forward;
                    // Большой палец сгибается к центру ладони, остальные — к ладони.
                    Vector3 toward = f == 0 ? (palm + (littleProx.position - t.position).normalized * 0.7f).normalized : palm;
                    Vector3 axisWorld = Vector3.Cross(dir, toward);
                    if (axisWorld.sqrMagnitude < 1e-6f) axisWorld = t.right;
                    _axes[f, j] = Quaternion.Inverse(t.rotation) * axisWorld.normalized;
                }
            }
            _rigReady = true;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            UpdateFingers(dt);
            UpdatePlacement(dt);
        }

        [BeforeRenderOrder(200)]
        void OnBeforeRender()
        {
            // Повторная привязка после того, как XRI сдвинул оружие перед рендером.
            UpdatePlacement(0f);
        }

        void UpdateFingers(float dt)
        {
            if (!_rigReady) return;

            float grip = 0f, trigger = 0f;
            if (interactor != null)
            {
                grip = interactor.selectInput.ReadValue();
                trigger = interactor.activateInput.ReadValue();
            }

            HandPose pose = null;
            if (_source != null) _source.TryGetHandPose(interactor, out pose, out _);

            float k = 1f - Mathf.Exp(-curlSpeed * dt);
            for (int f = 0; f < 5; f++)
            {
                float target;
                if (pose != null)
                {
                    target = pose.Get(f);
                    if (f == 1 && pose.indexFollowsTrigger) target = Mathf.Lerp(pose.index, pose.indexTriggerPulled, trigger);
                }
                else
                {
                    float relaxed = relaxedPose != null ? relaxedPose.Get(f) : 0.15f;
                    // Свободная рука: Grip сжимает средний-мизинец и большой, Trigger — указательный.
                    float drive = f == 1 ? trigger : (f == 0 ? Mathf.Max(grip, trigger * 0.5f) * 0.8f : grip);
                    target = Mathf.Lerp(relaxed, 0.92f, drive);
                }
                _curl[f] = Mathf.Lerp(_curl[f], target, k);

                Vector3 max = f == 0 ? thumbMaxAngles : fingerMaxAngles;
                for (int j = 0; j < 3; j++)
                {
                    var t = _joints[f, j];
                    if (t == null) continue;
                    t.localRotation = _rest[f, j] * Quaternion.AngleAxis(max[j] * _curl[f], _axes[f, j]);
                }
            }
        }

        void UpdatePlacement(float dt)
        {
            if (handRoot == null) return;
            var offsetRot = Quaternion.Euler(rotationOffset);

            Transform anchor = null;
            if (_source != null) _source.TryGetHandPose(interactor, out _, out anchor);

            if (dt > 0f)
            {
                float target = anchor != null ? 1f : 0f;
                _snapWeight = Mathf.Lerp(_snapWeight, target, 1f - Mathf.Exp(-snapSpeed * dt));
                if (Mathf.Abs(target - _snapWeight) < 0.01f) _snapWeight = target;
            }

            // Поза по контроллеру.
            var ctrl = transform;
            Vector3 p = ctrl.TransformPoint(positionOffset);
            Quaternion r = ctrl.rotation * offsetRot;

            if (anchor != null) _lastAnchorPose = new Pose(anchor.position, anchor.rotation);
            if (_snapWeight > 0.0001f)
            {
                Vector3 ap = _lastAnchorPose.position + _lastAnchorPose.rotation * positionOffset;
                Quaternion ar = _lastAnchorPose.rotation * offsetRot;
                p = Vector3.Lerp(p, ap, _snapWeight);
                r = Quaternion.Slerp(r, ar, _snapWeight);
            }
            handRoot.SetPositionAndRotation(p, r);
        }
    }
}
