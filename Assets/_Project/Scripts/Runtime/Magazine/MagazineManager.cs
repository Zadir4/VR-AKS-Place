using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Пул физических магазинов. Свободных (брошенных) — не больше 8, каждый исчезает через 30 с,
    /// если его никто не держит.
    /// </summary>
    public class MagazineManager : MonoBehaviour
    {
        public static MagazineManager Instance { get; private set; }

        [SerializeField] MagazineInteractable prefab;
        [SerializeField] WeaponConfig config;

        RecyclingPool<MagazineInteractable> _pool;
        int MaxFree => config != null ? config.maxFreeMagazines : 8;
        float Lifetime => config != null ? config.droppedMagLifetime : 30f;

        void Awake()
        {
            Instance = this;
            // +3: в руках две штуки и запас на момент перехвата.
            _pool = new RecyclingPool<MagazineInteractable>(prefab, MaxFree + 3, transform, m => m.Manager = this);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Достать магазин из пула и поставить в позу. Возвращает активный объект.</summary>
        public MagazineInteractable Spawn(MagazineState state, Vector3 position, Quaternion rotation)
        {
            EnforceFreeLimit(MaxFree - 1);
            MagazineInteractable mag = null;
            // Ищем неактивный; если все заняты — самый старый свободный (не в руке).
            for (int i = 0; i < _pool.Capacity; i++)
            {
                if (!_pool.IsBusy(i)) { mag = _pool.Get(); break; }
            }
            if (mag == null)
            {
                var oldest = FindOldestFree();
                if (oldest == null) return null;
                _pool.Release(oldest);
                mag = _pool.Get();
            }

            mag.transform.SetPositionAndRotation(position, rotation);
            if (mag.Body != null)
            {
                mag.Body.position = position;
                mag.Body.rotation = rotation;
            }
            mag.Init(state);
            mag.gameObject.SetActive(true);
            if (mag.Body != null)
            {
                mag.Body.linearVelocity = Vector3.zero;
                mag.Body.angularVelocity = Vector3.zero;
            }
            return mag;
        }

        /// <summary>Вернуть магазин в пул (например, при присоединении к оружию).</summary>
        public void Despawn(MagazineInteractable mag)
        {
            if (mag == null) return;
            _pool.Release(mag);
        }

        MagazineInteractable FindOldestFree()
        {
            MagazineInteractable best = null;
            float bestTime = float.MaxValue;
            for (int i = 0; i < _pool.Capacity; i++)
            {
                if (!_pool.IsBusy(i)) continue;
                var m = _pool[i];
                if (!m.IsFree) continue;
                if (m.FreeSince < bestTime) { bestTime = m.FreeSince; best = m; }
            }
            return best;
        }

        void EnforceFreeLimit(int max)
        {
            int free = 0;
            for (int i = 0; i < _pool.Capacity; i++)
                if (_pool.IsBusy(i) && _pool[i].IsFree) free++;
            while (free > max)
            {
                var m = FindOldestFree();
                if (m == null) break;
                _pool.Release(m);
                free--;
            }
        }

        void Update()
        {
            float now = Time.time;
            float life = Lifetime;
            for (int i = 0; i < _pool.Capacity; i++)
            {
                if (!_pool.IsBusy(i)) continue;
                var m = _pool[i];
                if (m.IsFree && now - m.FreeSince > life) _pool.Release(m);
                // Провалился под пол — убрать сразу.
                else if (m.IsFree && m.transform.position.y < (config != null ? config.killHeight : -5f)) _pool.Release(m);
            }
        }

        /// <summary>Убрать все магазины (сброс стрельбища).</summary>
        public void DespawnAll()
        {
            _pool.ReleaseAll();
        }
    }
}
