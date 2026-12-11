using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Физический магазин (вне оружия). Корень префаба — верх магазина (горловина),
    /// оси совпадают с осями оружия в присоединённом положении.
    /// Присоединённый магазин — часть оружия (<see cref="Firearm"/>), этот объект в это время в пуле.
    /// </summary>
    public class MagazineInteractable : XRGrabInteractable, IHandPoseSource
    {
        /// <summary>Все магазины, которые сейчас в руке (для проверки шахты без физики триггеров).</summary>
        public static readonly List<MagazineInteractable> Held = new List<MagazineInteractable>(4);

        [Header("VRRange")]
        [SerializeField] HandPose handPose;
        [Tooltip("Визуал снаряженного магазина (виден верхний патрон)")]
        [SerializeField] GameObject fullVisual;
        [Tooltip("Визуал пустого магазина")]
        [SerializeField] GameObject emptyVisual;

        public MagazineState State { get; private set; }
        public Rigidbody Body { get; private set; }
        public MagazineManager Manager { get; set; }

        /// <summary>Время, когда магазин стал свободным (для удаления через 30 с).</summary>
        public float FreeSince { get; private set; }
        public bool IsFree => gameObject.activeSelf && !isSelected;

        /// <summary>Нельзя снова примагнитить, пока магазин не покинет зону шахты.</summary>
        public bool BlockSnapUntilLeave { get; set; }
        public float BlockSnapUntilTime { get; set; }

        protected override void Awake()
        {
            base.Awake();
            Body = GetComponent<Rigidbody>();
            if (State == null) State = new MagazineState();
        }

        /// <summary>Подготовка экземпляра из пула.</summary>
        public void Init(MagazineState state)
        {
            State = state ?? new MagazineState();
            BlockSnapUntilLeave = false;
            BlockSnapUntilTime = 0f;
            FreeSince = Time.time;
            RefreshVisual();
        }

        public void RefreshVisual()
        {
            bool empty = State == null || State.IsEmpty;
            if (fullVisual != null && fullVisual.activeSelf == empty) fullVisual.SetActive(!empty);
            if (emptyVisual != null && emptyVisual.activeSelf != empty) emptyVisual.SetActive(empty);
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (!Held.Contains(this)) Held.Add(this);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            if (!isSelected)
            {
                Held.Remove(this);
                FreeSince = Time.time;
            }
        }

        protected override void OnDisable()
        {
            Held.Remove(this);
            base.OnDisable();
        }

        public bool TryGetHandPose(IXRSelectInteractor interactor, out HandPose pose, out Transform anchor)
        {
            pose = handPose;
            anchor = null;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Held.Clear();
    }
}
