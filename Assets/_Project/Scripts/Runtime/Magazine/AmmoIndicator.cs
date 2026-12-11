using TMPro;
using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Индикатор патронов «[07/30]» рядом с магазином. Виден только когда магазин в руке
    /// и игрок на него смотрит (ближе 0.6 м, угол меньше ~30°). Плавное появление 0.15 с.
    /// Плашка повёрнута к камере по горизонтали; обычный depth test — не просвечивает сквозь руку.
    /// </summary>
    public class AmmoIndicator : MonoBehaviour
    {
        [SerializeField] MagazineInteractable magazine;
        [SerializeField] WeaponConfig config;
        [SerializeField] TextMeshPro text;
        [Tooltip("Центр корпуса магазина")]
        [SerializeField] Transform bodyCenter;
        [Tooltip("Смещение плашки от центра магазина в сторону игрока, м")]
        [SerializeField] float towardViewer = 0.03f;
        [SerializeField] float sideOffset = 0.0f;
        [SerializeField] float heightOffset = 0.0f;

        static string[] _labels;
        int _shownRounds = -1, _shownCapacity = -1;
        float _alpha;
        Color _baseColor;

        void Awake()
        {
            if (text != null)
            {
                _baseColor = text.color;
                SetAlpha(0f);
            }
        }

        void OnEnable()
        {
            _alpha = 0f;
            SetAlpha(0f);
            _shownRounds = -1;
        }

        static string Label(int rounds, int capacity)
        {
            // Строки создаются один раз: без аллокаций при смене числа.
            if (capacity == 30)
            {
                if (_labels == null)
                {
                    _labels = new string[31];
                    for (int i = 0; i <= 30; i++) _labels[i] = $"[{i:00}/30]";
                }
                return _labels[Mathf.Clamp(rounds, 0, 30)];
            }
            return $"[{rounds:00}/{capacity:00}]";
        }

        void LateUpdate()
        {
            if (text == null || magazine == null) return;
            var head = PlayerRig.Instance != null ? PlayerRig.Instance.HeadTransform : (Camera.main != null ? Camera.main.transform : null);
            if (head == null) return;

            var center = bodyCenter != null ? bodyCenter.position : magazine.transform.position;
            float maxDist = config != null ? config.indicatorMaxDistance : 0.6f;
            float maxAngle = config != null ? config.indicatorMaxAngle : 30f;
            float fade = config != null ? config.indicatorFadeTime : 0.15f;

            bool visible = false;
            Vector3 toMag = center - head.position;
            float dist = toMag.magnitude;
            if (magazine.isSelected && dist < maxDist && dist > 0.001f)
                visible = Vector3.Angle(head.forward, toMag) < maxAngle;

            float target = visible ? 1f : 0f;
            _alpha = Mathf.MoveTowards(_alpha, target, Time.deltaTime / Mathf.Max(0.01f, fade));
            bool show = _alpha > 0.001f;
            if (text.enabled != show) text.enabled = show;
            if (!show) return;

            // Текст — только при изменении.
            var state = magazine.State;
            if (state != null && (state.Rounds != _shownRounds || state.Capacity != _shownCapacity))
            {
                _shownRounds = state.Rounds;
                _shownCapacity = state.Capacity;
                text.text = Label(_shownRounds, _shownCapacity);
            }
            SetAlpha(_alpha);

            // Плашка между магазином и игроком, развёрнута к камере только по горизонтали.
            Vector3 flat = toMag; flat.y = 0f;
            if (flat.sqrMagnitude < 1e-6f) flat = head.forward;
            flat.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            transform.SetPositionAndRotation(
                center - flat * towardViewer + right * sideOffset + Vector3.up * heightOffset,
                Quaternion.LookRotation(flat, Vector3.up));
        }

        void SetAlpha(float a)
        {
            if (text == null) return;
            var c = _baseColor;
            c.a = _baseColor.a * a;
            text.color = c;
        }
    }
}
