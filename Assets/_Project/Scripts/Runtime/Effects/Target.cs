using System;
using UnityEngine;
using UnityEngine.Events;

namespace VRRange
{
    /// <summary>Данные попадания пули.</summary>
    public readonly struct HitInfo
    {
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly Collider Collider;
        public readonly Target Target;
        public readonly SurfaceType Surface;

        public HitInfo(Vector3 point, Vector3 normal, Collider collider, Target target, SurfaceType surface)
        {
            Point = point;
            Normal = normal;
            Collider = collider;
            Target = target;
            Surface = surface;
        }
    }

    /// <summary>
    /// Мишень. Событие OnHit(hitPoint, normal, target) — точка расширения для счёта, падающих мишеней, табло.
    /// </summary>
    public class Target : MonoBehaviour
    {
        [Tooltip("Материал мишени: металл — «дзынь», дерево/бумага — глухой звук")]
        public SurfaceType surface = SurfaceType.Metal;

        [Serializable] public class HitEvent : UnityEvent<Vector3, Vector3, Target> { }

        /// <summary>Попадание в эту мишень (для настройки в инспекторе).</summary>
        public HitEvent onHit = new HitEvent();

        /// <summary>Попадание в эту мишень (из кода).</summary>
        public event Action<HitInfo> Hit;

        /// <summary>Попадание в любую мишень на сцене.</summary>
        public static event Action<HitInfo> AnyHit;

        public void OnHit(in HitInfo info)
        {
            Hit?.Invoke(info);
            AnyHit?.Invoke(info);
            onHit.Invoke(info.Point, info.Normal, this);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => AnyHit = null;
    }
}
