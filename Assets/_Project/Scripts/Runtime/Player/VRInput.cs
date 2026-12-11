using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Кнопки контроллеров, которых нет в стандартных действиях XRI: A/X, B/Y, Menu.
    /// Действия создаются один раз в коде (без аллокаций в Update).
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class VRInput : MonoBehaviour
    {
        public static VRInput Instance { get; private set; }

        InputAction _leftPrimary, _rightPrimary, _leftSecondary, _rightSecondary, _menu;

        void Awake()
        {
            Instance = this;
            _leftPrimary = Create("LeftPrimary", "<XRController>{LeftHand}/{PrimaryButton}");
            _rightPrimary = Create("RightPrimary", "<XRController>{RightHand}/{PrimaryButton}");
            _leftSecondary = Create("LeftSecondary", "<XRController>{LeftHand}/{SecondaryButton}");
            _rightSecondary = Create("RightSecondary", "<XRController>{RightHand}/{SecondaryButton}");
            _menu = Create("Menu", "<XRController>{LeftHand}/{MenuButton}");
            _menu.AddBinding("<XRController>{LeftHand}/menu");
            // Запасной способ: нажатие левого стика (на случай, если кнопку Menu перехватывает система).
            _menu.AddBinding("<XRController>{LeftHand}/{Primary2DAxisClick}");
            // Клавиатура — для отладки в редакторе / XR Device Simulator.
            _menu.AddBinding("<Keyboard>/m");
        }

        static InputAction Create(string name, string binding)
        {
            var a = new InputAction(name, InputActionType.Button);
            a.AddBinding(binding);
            return a;
        }

        void OnEnable()
        {
            _leftPrimary.Enable(); _rightPrimary.Enable();
            _leftSecondary.Enable(); _rightSecondary.Enable();
            _menu.Enable();
        }

        void OnDisable()
        {
            _leftPrimary.Disable(); _rightPrimary.Disable();
            _leftSecondary.Disable(); _rightSecondary.Disable();
            _menu.Disable();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _leftPrimary?.Dispose(); _rightPrimary?.Dispose();
            _leftSecondary?.Dispose(); _rightSecondary?.Dispose();
            _menu?.Dispose();
        }

        /// <summary>A (правая) / X (левая) нажата в этом кадре.</summary>
        public bool PrimaryPressedThisFrame(InteractorHandedness hand) =>
            hand == InteractorHandedness.Left ? _leftPrimary.WasPressedThisFrame() : _rightPrimary.WasPressedThisFrame();

        /// <summary>B (правая) / Y (левая) нажата в этом кадре.</summary>
        public bool SecondaryPressedThisFrame(InteractorHandedness hand) =>
            hand == InteractorHandedness.Left ? _leftSecondary.WasPressedThisFrame() : _rightSecondary.WasPressedThisFrame();

        public bool MenuPressedThisFrame() => _menu.WasPressedThisFrame();
    }
}
