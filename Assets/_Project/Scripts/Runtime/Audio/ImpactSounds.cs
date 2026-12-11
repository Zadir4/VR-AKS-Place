using UnityEngine;

namespace VRRange
{
    /// <summary>Какой профиль звуков ударов использует объект.</summary>
    public enum ImpactProfileKind
    {
        Weapon,
        Magazine,
        Casing,
        LiveRound
    }

    /// <summary>
    /// Звук удара Rigidbody о поверхность: громкость и вариант (лёгкий/тяжёлый) зависят от relativeVelocity,
    /// тип поверхности — от коллайдера. Кулдаун защищает от «пулемёта» при скольжении.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ImpactSounds : MonoBehaviour
    {
        public ImpactProfileKind profile = ImpactProfileKind.Weapon;
        [Tooltip("Множитель громкости (например, тише для гильз на песке)")]
        public float volumeScale = 1f;

        float _lastTime = -10f;
        Rigidbody _rb;

        void Awake() => _rb = GetComponent<Rigidbody>();

        ImpactSoundProfile GetProfile(AudioConfig cfg)
        {
            switch (profile)
            {
                case ImpactProfileKind.Magazine: return cfg.magazineImpacts;
                case ImpactProfileKind.Casing: return cfg.casingImpacts;
                case ImpactProfileKind.LiveRound: return cfg.liveRoundImpacts;
                default: return cfg.weaponImpacts;
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            // Удерживаемый в руке (кинематический) объект не «звенит» при касаниях.
            if (_rb.isKinematic) return;
            var mgr = AudioManager.Instance;
            if (mgr == null || mgr.Config == null) return;

            var p = GetProfile(mgr.Config);
            float now = Time.time;
            if (now - _lastTime < p.cooldown) return;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < p.minVelocity) return;
            _lastTime = now;

            var surface = Surfaces.Resolve(collision.collider);
            bool heavy = speed >= p.heavyVelocity;
            var e = p.Resolve(surface, heavy);
            float t = Mathf.InverseLerp(p.minVelocity, p.maxVelocity, speed);
            float vol = Mathf.Lerp(0.15f, 1f, t) * volumeScale;
            // Песок глушит металлический звон.
            if (surface == SurfaceType.Sand) vol *= 0.55f;

            var point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            mgr.Play(e, point, vol);
        }
    }
}
