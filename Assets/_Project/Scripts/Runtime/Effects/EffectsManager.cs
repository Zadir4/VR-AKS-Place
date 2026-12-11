using System.Collections.Generic;
using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Все часто спавнящиеся эффекты — через пулы: гильзы (≤30, 10 с), целые патроны,
    /// дырки от пуль (≤60, старые переиспользуются), всплески попаданий по типам поверхностей.
    /// </summary>
    public class EffectsManager : MonoBehaviour
    {
        public static EffectsManager Instance { get; private set; }

        [System.Serializable]
        public class SurfaceImpact
        {
            public SurfaceType surface;
            public PooledLifetime prefab;
            [Tooltip("Оставлять ли дырку от пули (на песке — нет, только облачко)")]
            public bool leaveDecal = true;
        }

        [SerializeField] WeaponConfig config;
        [SerializeField] PooledLifetime casingPrefab;
        [SerializeField] PooledLifetime liveRoundPrefab;
        [SerializeField] PooledLifetime decalPrefab;
        [SerializeField] PooledLifetime respawnEffectPrefab;
        [SerializeField] SurfaceImpact[] impacts;
        [SerializeField] int impactsPerSurface = 6;
        [SerializeField] int liveRounds = 6;

        RecyclingPool<PooledLifetime> _casings, _rounds, _decals, _respawn;
        RecyclingPool<PooledLifetime>[] _impactPools;
        Transform _decalRoot;
        readonly Dictionary<int, Target> _targetCache = new Dictionary<int, Target>(64);

        void Awake()
        {
            Instance = this;
            int maxCasings = config != null ? config.maxCasings : 30;
            int maxDecals = config != null ? config.maxDecals : 60;
            if (casingPrefab != null) _casings = new RecyclingPool<PooledLifetime>(casingPrefab, maxCasings, transform);
            if (liveRoundPrefab != null) _rounds = new RecyclingPool<PooledLifetime>(liveRoundPrefab, liveRounds, transform);
            _decalRoot = new GameObject("Decals").transform;
            _decalRoot.SetParent(transform, false);
            if (decalPrefab != null)
            {
                _decals = new RecyclingPool<PooledLifetime>(decalPrefab, maxDecals, _decalRoot);
                // Перед переиспользованием дырка возвращается под общий корень (могла висеть на мишени).
                _decals.OnRelease = d => { if (d != null) d.transform.SetParent(_decalRoot, false); };
            }
            if (respawnEffectPrefab != null) _respawn = new RecyclingPool<PooledLifetime>(respawnEffectPrefab, 2, transform);

            if (impacts != null)
            {
                _impactPools = new RecyclingPool<PooledLifetime>[impacts.Length];
                for (int i = 0; i < impacts.Length; i++)
                    if (impacts[i] != null && impacts[i].prefab != null)
                        _impactPools[i] = new RecyclingPool<PooledLifetime>(impacts[i].prefab, impactsPerSurface, transform);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Выброс стреляной гильзы.</summary>
        public void EjectCasing(Transform port, Vector3 weaponVelocity) => Eject(_casings, port, weaponVelocity, config != null ? config.casingLifetime : 10f);

        /// <summary>Выброс целого патрона при повторном взводе.</summary>
        public void EjectLiveRound(Transform port, Vector3 weaponVelocity) => Eject(_rounds, port, weaponVelocity * 0.5f, config != null ? config.casingLifetime : 10f, 0.55f);

        void Eject(RecyclingPool<PooledLifetime> pool, Transform port, Vector3 weaponVelocity, float lifetime, float speedScale = 1f)
        {
            if (pool == null || port == null) return;
            var c = pool.Get();
            var t = c.transform;
            t.SetPositionAndRotation(port.position, port.rotation);
            c.MarkSpawned(lifetime);
            c.gameObject.SetActive(true);
            var rb = c.Body;
            if (rb == null) return;
            rb.position = port.position;
            rb.rotation = port.rotation;

            Vector3 v = config != null ? config.casingEjectVelocity : new Vector3(2.6f, 1.4f, -0.6f);
            Vector3 r = config != null ? config.casingEjectRandom : new Vector3(0.6f, 0.5f, 0.4f);
            v = new Vector3(v.x + Random.Range(-r.x, r.x), v.y + Random.Range(-r.y, r.y), v.z + Random.Range(-r.z, r.z)) * speedScale;
            // Оси порта совпадают с осями оружия: x — вправо, y — вверх, z — вперёд.
            rb.linearVelocity = port.rotation * v + weaponVelocity;
            float spin = config != null ? config.casingSpin : 25f;
            rb.angularVelocity = new Vector3(Random.Range(-spin, spin), Random.Range(-spin, spin), Random.Range(-spin, spin));
        }

        /// <summary>Попадание пули: дырка + всплеск + звук.</summary>
        public void SpawnImpact(in RaycastHit hit, SurfaceType surface)
        {
            int idx = FindImpactIndex(surface);
            bool decal = idx < 0 || impacts[idx].leaveDecal;

            if (idx >= 0 && _impactPools[idx] != null)
            {
                var fx = _impactPools[idx].Get();
                fx.transform.SetPositionAndRotation(hit.point + hit.normal * 0.01f, Quaternion.LookRotation(hit.normal));
                fx.MarkSpawned(2.5f);
                fx.gameObject.SetActive(true);
                if (fx.Particles != null) fx.Particles.Play(true);
            }

            if (decal && _decals != null) PlaceDecal(hit);

            var audio = AudioManager.Instance;
            if (audio != null && audio.Config != null) audio.Play(audio.Config.HitFor(surface), hit.point);
        }

        int FindImpactIndex(SurfaceType surface)
        {
            if (impacts == null) return -1;
            int fallback = -1;
            for (int i = 0; i < impacts.Length; i++)
            {
                if (impacts[i] == null || _impactPools[i] == null) continue;
                if (impacts[i].surface == surface) return i;
                if (impacts[i].surface == SurfaceType.Wood && fallback < 0) fallback = i;
            }
            return fallback;
        }

        void PlaceDecal(in RaycastHit hit)
        {
            var d = _decals.Get();
            var t = d.transform;
            float offset = config != null ? config.decalSurfaceOffset : 0.002f;
            float size = config != null ? config.decalSize : 0.025f;
            t.SetParent(_decalRoot, false);
            t.SetPositionAndRotation(hit.point + hit.normal * offset,
                Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            t.localScale = Vector3.one * size * Random.Range(0.85f, 1.15f);

            // Цепляем к мишени / Rigidbody, чтобы дырка двигалась вместе с объектом.
            Transform parent = null;
            var target = FindTarget(hit.collider);
            if (target != null) parent = target.transform;
            else if (hit.rigidbody != null) parent = hit.rigidbody.transform;
            if (parent != null) t.SetParent(parent, true);

            d.MarkSpawned(float.MaxValue);
            d.gameObject.SetActive(true);
        }

        /// <summary>Мишень по коллайдеру (с кэшем, без GetComponent на каждый выстрел).</summary>
        public Target FindTarget(Collider c)
        {
            if (c == null) return null;
            int id = c.GetInstanceID();
            if (_targetCache.TryGetValue(id, out var t)) return t;
            t = c.GetComponentInParent<Target>();
            _targetCache[id] = t;
            return t;
        }

        /// <summary>Эффект появления оружия на столе.</summary>
        public void PlayRespawn(Vector3 position)
        {
            if (_respawn == null) return;
            var fx = _respawn.Get();
            fx.transform.position = position;
            fx.MarkSpawned(2f);
            fx.gameObject.SetActive(true);
            if (fx.Particles != null) fx.Particles.Play(true);
        }

        void Update()
        {
            ExpirePool(_casings);
            ExpirePool(_rounds);
            ExpirePool(_respawn);
            if (_impactPools != null)
                for (int i = 0; i < _impactPools.Length; i++) ExpirePool(_impactPools[i]);
        }

        static void ExpirePool(RecyclingPool<PooledLifetime> pool)
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Capacity; i++)
            {
                if (!pool.IsBusy(i)) continue;
                var item = pool[i];
                if (item.Expired || item.transform.position.y < -20f) pool.Release(item);
            }
        }

        /// <summary>Убрать гильзы, патроны и дырки (сброс стрельбища).</summary>
        public void ClearAll()
        {
            _casings?.ReleaseAll();
            _rounds?.ReleaseAll();
            _decals?.ReleaseAll();
            if (_impactPools != null)
                foreach (var p in _impactPools) p?.ReleaseAll();
        }
    }
}
