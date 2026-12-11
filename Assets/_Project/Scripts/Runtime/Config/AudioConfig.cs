using System;
using UnityEngine;

namespace VRRange
{
    /// <summary>Категория звука = группа AudioMixer.</summary>
    public enum AudioCategory
    {
        Weapons,
        Ambient,
        UI
    }

    /// <summary>Тип поверхности для звуков ударов и эффектов попаданий.</summary>
    public enum SurfaceType
    {
        Sand = 0,
        Wood = 1,
        Metal = 2,
        Paper = 3,
        Stone = 4
    }

    /// <summary>
    /// Слот звукового события: несколько вариантов, случайный выбор, разброс pitch ±5%.
    /// Пустой слот (нет клипов) просто ничего не играет.
    /// </summary>
    [Serializable]
    public class SoundEvent
    {
        public AudioClip[] clips = Array.Empty<AudioClip>();
        [Range(0f, 1.5f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchVariance = 0.05f;
        [Tooltip("1 = полностью 3D, 0 = 2D")]
        [Range(0f, 1f)] public float spatialBlend = 1f;
        public float minDistance = 1f;
        public float maxDistance = 40f;
        [Tooltip("Задержка старта, с (для хвоста эха)")]
        public float delay;
        public AudioCategory category = AudioCategory.Weapons;
        [Tooltip("Приоритет AudioSource (0 — самый высокий)")]
        [Range(0, 256)] public int priority = 128;

        [NonSerialized] int _lastIndex = -1;

        public bool IsEmpty => clips == null || clips.Length == 0;

        /// <summary>Случайный клип, по возможности не повторяющий предыдущий.</summary>
        public AudioClip PickClip()
        {
            if (IsEmpty) return null;
            if (clips.Length == 1) return clips[0];
            int i = UnityEngine.Random.Range(0, clips.Length);
            if (i == _lastIndex) i = (i + 1) % clips.Length;
            _lastIndex = i;
            return clips[i];
        }
    }

    /// <summary>Звуки удара о конкретную поверхность.</summary>
    [Serializable]
    public class SurfaceSounds
    {
        public SurfaceType surface;
        public SoundEvent light = new SoundEvent();
        public SoundEvent heavy = new SoundEvent();
    }

    /// <summary>
    /// Профиль звуков удара Rigidbody: громкость и вариант зависят от relativeVelocity.
    /// Если для поверхности есть отдельные звуки — используются они, иначе — звуки по умолчанию.
    /// </summary>
    [Serializable]
    public class ImpactSoundProfile
    {
        [Tooltip("Скорость удара, ниже которой звука нет, м/с")]
        public float minVelocity = 0.35f;
        [Tooltip("Скорость, начиная с которой играется «тяжёлый» вариант, м/с")]
        public float heavyVelocity = 2.2f;
        [Tooltip("Скорость, при которой громкость максимальна, м/с")]
        public float maxVelocity = 6f;
        [Tooltip("Минимальная пауза между звуками одного объекта, с")]
        public float cooldown = 0.1f;
        public SoundEvent defaultLight = new SoundEvent();
        public SoundEvent defaultHeavy = new SoundEvent();
        public SurfaceSounds[] perSurface = Array.Empty<SurfaceSounds>();

        public SoundEvent Resolve(SurfaceType surface, bool heavy)
        {
            if (perSurface != null)
            {
                for (int i = 0; i < perSurface.Length; i++)
                {
                    var s = perSurface[i];
                    if (s == null || s.surface != surface) continue;
                    var e = heavy ? s.heavy : s.light;
                    if (e != null && !e.IsEmpty) return e;
                    var other = heavy ? s.light : s.heavy;
                    if (other != null && !other.IsEmpty) return other;
                }
            }
            var d = heavy ? defaultHeavy : defaultLight;
            if (d != null && !d.IsEmpty) return d;
            return heavy ? defaultLight : defaultHeavy;
        }
    }

    /// <summary>
    /// Все звуковые слоты проекта. Ассет: Assets/_Project/ScriptableObjects/AudioConfig.asset
    /// </summary>
    [CreateAssetMenu(menuName = "VRRange/Audio Config", fileName = "AudioConfig")]
    public class AudioConfig : ScriptableObject
    {
        [Header("Оружие")]
        public SoundEvent shot = new SoundEvent { minDistance = 3f, maxDistance = 400f, priority = 0 };
        [Tooltip("Хвост эха на открытой местности, слышен после выстрела")]
        public SoundEvent shotTail = new SoundEvent { minDistance = 5f, maxDistance = 400f, spatialBlend = 0.5f, delay = 0.06f, priority = 10 };
        public SoundEvent dryFire = new SoundEvent { maxDistance = 15f };
        public SoundEvent boltBack = new SoundEvent { maxDistance = 15f };
        public SoundEvent boltForward = new SoundEvent { maxDistance = 20f };
        public SoundEvent magInsert = new SoundEvent { maxDistance = 15f };
        public SoundEvent magRelease = new SoundEvent { maxDistance = 15f };
        public SoundEvent selectorSwitch = new SoundEvent { maxDistance = 10f };
        public SoundEvent liveRoundEject = new SoundEvent { maxDistance = 10f };
        public SoundEvent weaponGrab = new SoundEvent { maxDistance = 8f, volume = 0.6f };
        public SoundEvent magazineFromPouch = new SoundEvent { maxDistance = 8f, volume = 0.6f };
        public SoundEvent weaponRespawn = new SoundEvent { maxDistance = 10f, volume = 0.7f };

        [Header("Удары о поверхности")]
        public ImpactSoundProfile weaponImpacts = new ImpactSoundProfile();
        public ImpactSoundProfile magazineImpacts = new ImpactSoundProfile();
        public ImpactSoundProfile casingImpacts = new ImpactSoundProfile { minVelocity = 0.25f, heavyVelocity = 1.6f, maxVelocity = 4f, cooldown = 0.08f };
        public ImpactSoundProfile liveRoundImpacts = new ImpactSoundProfile { minVelocity = 0.25f, heavyVelocity = 1.6f, maxVelocity = 4f, cooldown = 0.08f };

        [Header("Попадания пуль")]
        public SoundEvent hitMetal = new SoundEvent { minDistance = 4f, maxDistance = 300f, priority = 20 };
        public SoundEvent hitWood = new SoundEvent { minDistance = 3f, maxDistance = 200f, priority = 40 };
        public SoundEvent hitPaper = new SoundEvent { minDistance = 3f, maxDistance = 150f, priority = 40 };
        public SoundEvent hitSand = new SoundEvent { minDistance = 2f, maxDistance = 120f, priority = 60 };
        public SoundEvent hitStone = new SoundEvent { minDistance = 3f, maxDistance = 200f, priority = 40 };

        [Header("Фон")]
        [Tooltip("Бесшовный 2D-луп ветра")]
        public SoundEvent windLoop = new SoundEvent { spatialBlend = 0f, volume = 0.35f, category = AudioCategory.Ambient };
        [Tooltip("Редкие порывы ветра — 3D-источники вокруг игрока")]
        public SoundEvent windGusts = new SoundEvent { volume = 0.4f, minDistance = 5f, maxDistance = 60f, category = AudioCategory.Ambient, priority = 200 };
        public Vector2 gustInterval = new Vector2(8f, 20f);

        [Header("UI")]
        public SoundEvent uiClick = new SoundEvent { spatialBlend = 0f, volume = 0.5f, category = AudioCategory.UI };

        public SoundEvent HitFor(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Metal: return hitMetal;
                case SurfaceType.Wood: return hitWood;
                case SurfaceType.Paper: return hitPaper;
                case SurfaceType.Stone: return hitStone.IsEmpty ? hitWood : hitStone;
                default: return hitSand;
            }
        }
    }
}
