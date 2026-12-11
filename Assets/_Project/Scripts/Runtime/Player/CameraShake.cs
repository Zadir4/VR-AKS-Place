using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Очень лёгкая тряска при выстреле. Применяется только к Camera Offset (родитель камеры),
    /// трекинговая камера не трогается. Отключается в настройках.
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        [SerializeField] Transform target;

        Vector3 _offset;
        float _timeLeft, _duration, _amplitude;
        float _seed;

        void Awake()
        {
            Instance = this;
            if (target == null) target = transform;
            _seed = Random.value * 100f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Добавить импульс тряски. amplitude — в метрах при силе настроек 1.0.</summary>
        public void Kick(float amplitude, float duration)
        {
            if (!GameSettings.CameraShakeEnabled) return;
            float a = amplitude * GameSettings.CameraShakeStrength;
            if (a <= 0f) return;
            _amplitude = Mathf.Max(_amplitude * (_timeLeft / Mathf.Max(_duration, 0.0001f)), a);
            _duration = Mathf.Max(0.01f, duration);
            _timeLeft = _duration;
        }

        void LateUpdate()
        {
            // Снимаем прошлое смещение, чтобы не мешать XR Origin, который тоже может двигать Camera Offset.
            target.localPosition -= _offset;
            _offset = Vector3.zero;
            if (_timeLeft <= 0f) return;

            _timeLeft -= Time.deltaTime;
            float k = Mathf.Clamp01(_timeLeft / _duration);
            k *= k; // быстрое затухание
            float t = Time.time * 60f + _seed;
            _offset = new Vector3(
                (Mathf.PerlinNoise(t, 0.1f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(0.3f, t) - 0.5f) * 2f,
                (Mathf.PerlinNoise(t, t * 0.5f) - 0.5f) * 1f) * (_amplitude * k);
            target.localPosition += _offset;
        }

        void OnDisable()
        {
            if (target != null) target.localPosition -= _offset;
            _offset = Vector3.zero;
        }
    }
}
