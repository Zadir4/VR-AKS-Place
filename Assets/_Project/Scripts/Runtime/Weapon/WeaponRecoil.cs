using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Отдача через сам автомат: визуальная модель (узел RecoilPivot у рукояти) смещается назад на 2–3 см
    /// и поднимается на 2–4°, затем пружинно возвращается. Физика и хват не затрагиваются.
    /// </summary>
    public class WeaponRecoil : MonoBehaviour
    {
        [SerializeField] WeaponConfig config;
        [Tooltip("Узел, который качается (родитель визуальной модели), поворот — вокруг его начала")]
        [SerializeField] Transform pivot;

        // Состояние пружины: смещение назад (м), подброс (°), увод вбок (°) и их скорости.
        float _back, _backVel, _pitch, _pitchVel, _yaw, _yawVel;
        Vector3 _restPos;
        Quaternion _restRot;

        void Awake()
        {
            if (pivot == null) pivot = transform;
            _restPos = pivot.localPosition;
            _restRot = pivot.localRotation;
        }

        /// <summary>Импульс отдачи одного выстрела.</summary>
        public void Kick(bool twoHanded, bool auto)
        {
            float m = twoHanded && config != null ? config.twoHandRecoilMultiplier : 1f;
            float back = config != null ? config.recoilKickBack : 0.025f;
            float up = config != null ? config.recoilKickUp : 3f;
            Vector2 rnd = auto && config != null ? config.autoRecoilRandom : Vector2.zero;

            // Импульс задаём скоростью — пружина сама вернёт модель на место.
            _backVel += back * 28f * m;
            _pitchVel += (up + Random.Range(0f, rnd.x)) * 28f * m;
            _yawVel += Random.Range(-rnd.y, rnd.y) * 28f * m;
        }

        public void ResetRecoil()
        {
            _back = _backVel = _pitch = _pitchVel = _yaw = _yawVel = 0f;
            if (pivot != null) pivot.SetLocalPositionAndRotation(_restPos, _restRot);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float k = config != null ? config.recoilSpring : 220f;
            float d = config != null ? config.recoilDamping : 22f;

            Integrate(ref _back, ref _backVel, k, d, dt);
            Integrate(ref _pitch, ref _pitchVel, k, d, dt);
            Integrate(ref _yaw, ref _yawVel, k, d, dt);

            float maxBack = config != null ? config.recoilMaxBack : 0.05f;
            float maxUp = config != null ? config.recoilMaxUp : 9f;
            _back = Mathf.Clamp(_back, -0.01f, maxBack);
            _pitch = Mathf.Clamp(_pitch, -2f, maxUp);
            _yaw = Mathf.Clamp(_yaw, -maxUp * 0.5f, maxUp * 0.5f);

            // Ось Z оружия — вперёд, X — вправо: подброс = поворот вокруг -X.
            pivot.SetLocalPositionAndRotation(
                _restPos + Vector3.back * _back,
                _restRot * Quaternion.Euler(-_pitch, _yaw, 0f));
        }

        static void Integrate(ref float x, ref float v, float k, float d, float dt)
        {
            // Полунеявный Эйлер — устойчив при больших dt.
            v += (-k * x - d * v) * dt;
            x += v * dt;
        }
    }
}
