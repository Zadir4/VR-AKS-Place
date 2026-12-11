using UnityEngine;
using UnityEngine.UI;

namespace VRRange
{
    /// <summary>
    /// World-space меню настроек. Открывается кнопкой Menu на левом контроллере, появляется перед игроком,
    /// управляется лучом правого контроллера. Все значения — в PlayerPrefs через <see cref="GameSettings"/>.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Slider masterVolume;
        [SerializeField] Slider weaponsVolume;
        [SerializeField] Slider ambientVolume;
        [SerializeField] Toggle cameraShake;
        [SerializeField] Slider cameraShakeStrength;
        [SerializeField] Toggle smoothTurn;
        [SerializeField] Button resetRange;
        [SerializeField] Button close;
        [Tooltip("Расстояние от головы, м")]
        [SerializeField] float distance = 0.9f;
        [Tooltip("Насколько ниже уровня глаз, м")]
        [SerializeField] float dropBelowEyes = 0.15f;

        bool _open;
        bool _syncing;

        void Start()
        {
            Bind(masterVolume, v => GameSettings.MasterVolume = v);
            Bind(weaponsVolume, v => GameSettings.WeaponsVolume = v);
            Bind(ambientVolume, v => GameSettings.AmbientVolume = v);
            Bind(cameraShakeStrength, v => GameSettings.CameraShakeStrength = v);
            if (cameraShake != null) cameraShake.onValueChanged.AddListener(v => { if (!_syncing) { GameSettings.CameraShakeEnabled = v; Click(); } });
            if (smoothTurn != null) smoothTurn.onValueChanged.AddListener(v => { if (!_syncing) { GameSettings.SmoothTurn = v; Click(); } });
            if (resetRange != null) resetRange.onClick.AddListener(() => { Click(); if (RangeManager.Instance != null) RangeManager.Instance.ResetRange(); });
            if (close != null) close.onClick.AddListener(() => { Click(); SetOpen(false); });
            SyncFromSettings();
            SetOpen(false);
        }

        void Bind(Slider s, System.Action<float> apply)
        {
            if (s == null) return;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.onValueChanged.AddListener(v => { if (!_syncing) apply(v); });
        }

        void SyncFromSettings()
        {
            _syncing = true;
            if (masterVolume != null) masterVolume.SetValueWithoutNotify(GameSettings.MasterVolume);
            if (weaponsVolume != null) weaponsVolume.SetValueWithoutNotify(GameSettings.WeaponsVolume);
            if (ambientVolume != null) ambientVolume.SetValueWithoutNotify(GameSettings.AmbientVolume);
            if (cameraShakeStrength != null) cameraShakeStrength.SetValueWithoutNotify(GameSettings.CameraShakeStrength);
            if (cameraShake != null) cameraShake.SetIsOnWithoutNotify(GameSettings.CameraShakeEnabled);
            if (smoothTurn != null) smoothTurn.SetIsOnWithoutNotify(GameSettings.SmoothTurn);
            _syncing = false;
        }

        void Click()
        {
            var a = AudioManager.Instance;
            if (a != null && a.Config != null && PlayerRig.Instance != null && PlayerRig.Instance.HeadTransform != null)
                a.Play(a.Config.uiClick, PlayerRig.Instance.HeadTransform.position);
        }

        void Update()
        {
            if (VRInput.Instance != null && VRInput.Instance.MenuPressedThisFrame())
            {
                SetOpen(!_open);
                Debug.Log(_open ? "[VRRange] Меню открыто" : "[VRRange] Меню закрыто");
            }
        }

        public void SetOpen(bool open)
        {
            _open = open;
            if (panel != null) panel.SetActive(open);
            if (PlayerRig.Instance != null) PlayerRig.Instance.SetMenuOpen(open);
            if (open)
            {
                SyncFromSettings();
                PlaceInFrontOfPlayer();
            }
        }

        void PlaceInFrontOfPlayer()
        {
            var head = PlayerRig.Instance != null ? PlayerRig.Instance.HeadTransform : (Camera.main != null ? Camera.main.transform : null);
            if (head == null) return;
            var fwd = head.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            transform.SetPositionAndRotation(head.position + fwd * distance + Vector3.down * dropBelowEyes, Quaternion.LookRotation(fwd, Vector3.up));
        }
    }
}
