using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace VRRange
{
    /// <summary>
    /// Настройки производительности Quest на старте: фиксированный фовеатный рендеринг (если поддерживается),
    /// масштаб буфера, частота 72 Гц по умолчанию у Quest 3.
    /// </summary>
    public class XRPerformanceSettings : MonoBehaviour
    {
        [Tooltip("Уровень Fixed Foveated Rendering 0..1 (0 — выключен)")]
        [Range(0f, 1f)] [SerializeField] float foveationLevel = 0.6f;
        [Tooltip("Масштаб рендер-буфера глаза (1 — нативный)")]
        [Range(0.7f, 1.3f)] [SerializeField] float eyeTextureResolutionScale = 1f;

        static readonly List<XRDisplaySubsystem> Displays = new List<XRDisplaySubsystem>();
        bool _applied;

        void Start()
        {
            XRSettings.eyeTextureResolutionScale = eyeTextureResolutionScale;
            Application.targetFrameRate = -1; // частоту задаёт XR-рантайм (72 Гц)
            QualitySettings.vSyncCount = 0;
        }

        void Update()
        {
            if (_applied) return;
            SubsystemManager.GetSubsystems(Displays);
            for (int i = 0; i < Displays.Count; i++)
            {
                var d = Displays[i];
                if (!d.running) continue;
                // Фиксированный (не по взгляду) фовеатный рендеринг.
                d.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;
                d.foveatedRenderingLevel = foveationLevel;
                _applied = true;
            }
        }
    }
}
