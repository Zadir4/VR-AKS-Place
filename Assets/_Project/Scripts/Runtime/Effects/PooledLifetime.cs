using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Объект из пула с ограниченным временем жизни (гильзы, патроны, частицы попаданий).
    /// Возврат в пул — через <see cref="EffectsManager"/>.
    /// </summary>
    public class PooledLifetime : MonoBehaviour
    {
        public float SpawnTime { get; private set; }
        public float Lifetime { get; set; } = 10f;
        public Rigidbody Body { get; private set; }
        public ParticleSystem Particles { get; private set; }

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Particles = GetComponent<ParticleSystem>();
        }

        public void MarkSpawned(float lifetime)
        {
            SpawnTime = Time.time;
            Lifetime = lifetime;
        }

        public bool Expired => Time.time - SpawnTime > Lifetime;
    }
}
