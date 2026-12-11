using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>Вибрация контроллера через интерактор XRI.</summary>
    public static class Haptics
    {
        public static void Send(IXRInteractor interactor, float amplitude, float duration)
        {
            if (interactor is XRBaseInputInteractor input && amplitude > 0f)
                input.SendHapticImpulse(amplitude, duration);
        }
    }
}
