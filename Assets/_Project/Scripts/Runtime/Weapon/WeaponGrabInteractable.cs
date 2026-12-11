using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// XRGrabInteractable с несколькими точками хвата (мультивыбор XRI).
    /// При хвате выбирается ближайшая к руке точка; позу оружия считает <see cref="WeaponGrabTransformer"/>.
    /// </summary>
    public class WeaponGrabInteractable : XRGrabInteractable, IHandPoseSource
    {
        [Header("VRRange")]
        [SerializeField] GrabPoint[] grabPoints;
        [Tooltip("Небольшая надбавка к расстоянию, чтобы мелкие детали (рукоять затвора, рычаг, магазин) выигрывали у корпуса")]
        [SerializeField] float distanceBias = 0.015f;

        readonly Dictionary<IXRSelectInteractor, GrabPoint> _assigned = new Dictionary<IXRSelectInteractor, GrabPoint>(2);
        readonly Dictionary<IXRSelectInteractor, Transform> _dynamicAttach = new Dictionary<IXRSelectInteractor, Transform>(2);
        readonly List<Transform> _dynamicPool = new List<Transform>(2);

        public GrabPoint[] GrabPoints => grabPoints;

        /// <summary>Рука на пистолетной рукояти (с неё стреляют), иначе null.</summary>
        public IXRSelectInteractor FiringInteractor { get; private set; }

        /// <summary>Есть ли хват двумя руками: рукоять + цевьё.</summary>
        public bool IsTwoHanded => FiringInteractor != null && SupportInteractor != null;

        /// <summary>Вторая рука на цевье при удержании за рукоять.</summary>
        public IXRSelectInteractor SupportInteractor
        {
            get
            {
                for (int i = 0; i < interactorsSelecting.Count; i++)
                {
                    var it = interactorsSelecting[i];
                    if (it == FiringInteractor) continue;
                    if (_assigned.TryGetValue(it, out var gp) && gp.type == GripType.Handguard) return it;
                }
                return null;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            for (int i = 0; i < 2; i++)
            {
                var t = new GameObject("DynamicAttach_" + i).transform;
                t.SetParent(transform, false);
                _dynamicPool.Add(t);
            }
            CacheRestPoses();
        }

        /// <summary>Запомнить позы якорей без отдачи. Вызывать после изменения якорей.</summary>
        public void CacheRestPoses()
        {
            if (grabPoints == null) return;
            foreach (var gp in grabPoints)
                if (gp != null) gp.CacheRest(transform);
        }

        public bool TryGetGrabPoint(IXRSelectInteractor interactor, out GrabPoint gp) =>
            _assigned.TryGetValue(interactor, out gp);

        /// <summary>Поза точки хвата руки относительно корня оружия (в покое).</summary>
        public Pose GetLocalAttachPose(IXRSelectInteractor interactor)
        {
            if (_dynamicAttach.TryGetValue(interactor, out var dyn))
                return new Pose(dyn.localPosition, dyn.localRotation);
            if (_assigned.TryGetValue(interactor, out var gp))
                return gp.GetRestPose(interactor.handedness, transform);
            return Pose.identity;
        }

        GrabPoint FindClosest(Vector3 p)
        {
            GrabPoint best = null;
            float bestD = float.MaxValue;
            if (grabPoints == null) return null;
            foreach (var gp in grabPoints)
            {
                if (gp == null) continue;
                float d = gp.SqrDistanceTo(p);
                if (d < bestD) { bestD = d; best = gp; }
            }
            return best;
        }

        public override DistanceInfo GetDistance(Vector3 position)
        {
            var info = base.GetDistance(position);
            float d = Mathf.Sqrt(info.distanceSqr) + distanceBias;
            info.distanceSqr = d * d;
            return info;
        }

        public override Transform GetAttachTransform(IXRInteractor interactor)
        {
            if (interactor is IXRSelectInteractor si)
            {
                if (_dynamicAttach.TryGetValue(si, out var dyn)) return dyn;
                if (_assigned.TryGetValue(si, out var gp))
                {
                    var a = gp.GetAnchor(interactor.handedness);
                    if (a != null) return a;
                }
            }
            return base.GetAttachTransform(interactor);
        }

        protected override void OnSelectEntering(SelectEnterEventArgs args)
        {
            var interactor = args.interactorObject;
            var attach = interactor.GetAttachTransform(this);
            var gp = FindClosest(attach.position);
            if (gp != null)
            {
                _assigned[interactor] = gp;
                if (gp.dynamicAttach && _dynamicPool.Count > 0)
                {
                    var t = _dynamicPool[_dynamicPool.Count - 1];
                    _dynamicPool.RemoveAt(_dynamicPool.Count - 1);
                    t.SetPositionAndRotation(attach.position, attach.rotation);
                    _dynamicAttach[interactor] = t;
                }
                if (gp.type == GripType.PistolGrip && FiringInteractor == null)
                    FiringInteractor = interactor;
            }
            base.OnSelectEntering(args);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            var interactor = args.interactorObject;
            _assigned.Remove(interactor);
            if (_dynamicAttach.TryGetValue(interactor, out var t))
            {
                _dynamicAttach.Remove(interactor);
                _dynamicPool.Add(t);
            }
            if (FiringInteractor == interactor)
            {
                FiringInteractor = null;
                // Если рукоять перехватила другая рука — она становится основной.
                foreach (var kv in _assigned)
                    if (kv.Value.type == GripType.PistolGrip) { FiringInteractor = kv.Key; break; }
            }
        }

        public bool TryGetHandPose(IXRSelectInteractor interactor, out HandPose pose, out Transform anchor)
        {
            pose = null;
            anchor = null;
            if (!_assigned.TryGetValue(interactor, out var gp)) return false;
            pose = gp.handPose;
            if (gp.snapHand && !gp.dynamicAttach) anchor = gp.GetAnchor(interactor.handedness);
            return true;
        }
    }
}
