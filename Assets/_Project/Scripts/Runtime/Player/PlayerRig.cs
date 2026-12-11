using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace VRRange
{
    /// <summary>
    /// Точка доступа к частям XR-рига: камера, Camera Offset, интеракторы рук.
    /// Применяет настройку поворота (snap / плавный) и включает луч правой руки, когда открыто меню.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerRig : MonoBehaviour
    {
        public static PlayerRig Instance { get; private set; }

        [SerializeField] Camera head;
        [Tooltip("Родитель камеры — к нему применяется тряска (не к трекинговой камере)")]
        [SerializeField] Transform cameraOffset;
        [SerializeField] NearFarInteractor leftInteractor;
        [SerializeField] NearFarInteractor rightInteractor;
        [SerializeField] ControllerInputActionManager leftInputManager;
        [SerializeField] ControllerInputActionManager rightInputManager;

        public Camera Head => head;
        public Transform HeadTransform => head != null ? head.transform : null;
        public Transform CameraOffset => cameraOffset;
        public NearFarInteractor LeftInteractor => leftInteractor;
        public NearFarInteractor RightInteractor => rightInteractor;

        bool _menuOpen;

        void Awake()
        {
            Instance = this;
            if (head == null) head = Camera.main;
            // Дальний захват предметов выключен: брать оружие и магазины можно только рукой.
            SetFarCasting(false);
        }

        void OnEnable()
        {
            GameSettings.Changed += ApplySettings;
            ApplySettings();
        }

        void OnDisable() => GameSettings.Changed -= ApplySettings;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void ApplySettings()
        {
            bool smooth = GameSettings.SmoothTurn;
            // Поворот правым стиком (левый стик — ходьба).
            if (rightInputManager != null) rightInputManager.smoothTurnEnabled = smooth;
            if (leftInputManager != null) leftInputManager.smoothTurnEnabled = false;
        }

        /// <summary>Меню открыто: правая рука получает луч для UI.</summary>
        public void SetMenuOpen(bool open)
        {
            _menuOpen = open;
            SetFarCasting(open);
        }

        void SetFarCasting(bool rightOn)
        {
            if (rightInteractor != null) rightInteractor.enableFarCasting = rightOn;
            if (leftInteractor != null) leftInteractor.enableFarCasting = false;
        }

        public NearFarInteractor GetInteractor(InteractorHandedness hand) =>
            hand == InteractorHandedness.Left ? leftInteractor : rightInteractor;

        public bool MenuOpen => _menuOpen;
    }
}
