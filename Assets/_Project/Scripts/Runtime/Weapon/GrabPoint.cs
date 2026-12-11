using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>Тип точки хвата оружия.</summary>
    public enum GripType
    {
        /// <summary>Пистолетная рукоять — основная, с неё стреляют.</summary>
        PistolGrip,
        /// <summary>Цевьё — вторая рука, задаёт направление ствола.</summary>
        Handguard,
        /// <summary>Приклад/накладка — просто держать (автомат «висит» в руке).</summary>
        Stock
    }

    /// <summary>
    /// Точка хвата на оружии. Якоря (leftAnchor/rightAnchor) — «виртуальная поза контроллера»
    /// для каждой руки: при хвате оружие выравнивается так, чтобы якорь совпал с контроллером.
    /// </summary>
    public class GrabPoint : MonoBehaviour
    {
        public GripType type = GripType.PistolGrip;
        [Tooltip("Якорь для левой руки")]
        public Transform leftAnchor;
        [Tooltip("Якорь для правой руки")]
        public Transform rightAnchor;
        [Tooltip("Коллайдеры, касание которых означает хват за эту точку")]
        public Collider[] colliders;
        [Tooltip("Поза пальцев")]
        public HandPose handPose;
        [Tooltip("Рука визуально прилипает к якорю")]
        public bool snapHand = true;
        [Tooltip("Держать в той позе, в которой схватили (без выравнивания по якорю)")]
        public bool dynamicAttach;

        Pose _leftRest, _rightRest;
        bool _cached;

        public Transform GetAnchor(InteractorHandedness hand) =>
            hand == InteractorHandedness.Left && leftAnchor != null ? leftAnchor : (rightAnchor != null ? rightAnchor : leftAnchor);

        /// <summary>Запомнить позы якорей относительно корня оружия в покое (без отдачи).</summary>
        public void CacheRest(Transform root)
        {
            if (leftAnchor != null) _leftRest = Relative(root, leftAnchor);
            if (rightAnchor != null) _rightRest = Relative(root, rightAnchor);
            _cached = true;
        }

        /// <summary>Поза якоря относительно корня оружия в покое.</summary>
        public Pose GetRestPose(InteractorHandedness hand, Transform root)
        {
            if (!_cached) CacheRest(root);
            bool left = hand == InteractorHandedness.Left && leftAnchor != null;
            if (left) return _leftRest;
            return rightAnchor != null ? _rightRest : _leftRest;
        }

        public static Pose Relative(Transform root, Transform t)
        {
            var inv = Quaternion.Inverse(root.rotation);
            return new Pose(inv * (t.position - root.position), inv * t.rotation);
        }

        /// <summary>Квадрат расстояния от точки до ближайшего коллайдера точки хвата.</summary>
        public float SqrDistanceTo(Vector3 worldPoint)
        {
            float best = float.MaxValue;
            if (colliders == null) return best;
            for (int i = 0; i < colliders.Length; i++)
            {
                var c = colliders[i];
                if (c == null || !c.enabled) continue;
                var p = c.ClosestPoint(worldPoint);
                float d = (p - worldPoint).sqrMagnitude;
                if (d < best) best = d;
            }
            return best;
        }
    }
}
