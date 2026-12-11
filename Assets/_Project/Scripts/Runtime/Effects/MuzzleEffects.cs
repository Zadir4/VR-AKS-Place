using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Вспышка (1–2 кадра, случайный поворот вокруг оси ствола) и дым из дула.
    /// Источник света не используется (в URP-ассете Quest дополнительные источники выключены) — только эмиссия.
    /// </summary>
    public class MuzzleEffects : MonoBehaviour
    {
        [SerializeField] ParticleSystem flash;
        [Tooltip("Узел вспышки, который поворачивается вокруг оси ствола")]
        [SerializeField] Transform flashRotator;
        [SerializeField] ParticleSystem smoke;
        [SerializeField] int smokePerShot = 3;

        public void Play()
        {
            if (flashRotator != null)
                flashRotator.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            if (flash != null)
            {
                flash.Clear(true);
                flash.Play(true);
            }
            // Дым накапливается при очереди, лимит — maxParticles системы.
            if (smoke != null) smoke.Emit(smokePerShot);
        }

        public void Clear()
        {
            if (flash != null) flash.Clear(true);
            if (smoke != null) smoke.Clear(true);
        }
    }
}
