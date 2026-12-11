using UnityEngine;
using UnityEngine.Audio;

namespace VRRange
{
    /// <summary>
    /// Проигрывание одноразовых звуков через пул AudioSource'ов (без Instantiate во время игры).
    /// Громкости групп Master / Weapons / Ambient / UI управляются через экспонированные параметры AudioMixer.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public const string MasterParam = "MasterVolume";
        public const string WeaponsParam = "WeaponsVolume";
        public const string AmbientParam = "AmbientVolume";
        public const string UIParam = "UIVolume";

        [SerializeField] AudioConfig config;
        [SerializeField] AudioMixer mixer;
        [SerializeField] AudioMixerGroup weaponsGroup;
        [SerializeField] AudioMixerGroup ambientGroup;
        [SerializeField] AudioMixerGroup uiGroup;
        [SerializeField, Range(8, 64)] int poolSize = 28;

        AudioSource[] _sources;
        float[] _startTimes;
        int[] _priorities;
        bool _useSpatializer;

        public AudioConfig Config => config;
        public AudioMixerGroup AmbientGroup => ambientGroup;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _useSpatializer = !string.IsNullOrEmpty(AudioSettings.GetSpatializerPluginName());

            _sources = new AudioSource[poolSize];
            _startTimes = new float[poolSize];
            _priorities = new int[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject("OneShot_" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.dopplerLevel = 0f;
                _sources[i] = src;
                _startTimes[i] = -999f;
            }
        }

        void OnEnable()
        {
            GameSettings.Changed += ApplyVolumes;
            ApplyVolumes();
        }

        void OnDisable()
        {
            GameSettings.Changed -= ApplyVolumes;
            if (Instance == this) Instance = null;
        }

        void Start() => ApplyVolumes();

        /// <summary>Применить громкости из настроек к микшеру.</summary>
        public void ApplyVolumes()
        {
            if (mixer != null)
            {
                mixer.SetFloat(MasterParam, LinearToDb(GameSettings.MasterVolume));
                mixer.SetFloat(WeaponsParam, LinearToDb(GameSettings.WeaponsVolume));
                mixer.SetFloat(AmbientParam, LinearToDb(GameSettings.AmbientVolume));
                mixer.SetFloat(UIParam, 0f);
                AudioListener.volume = 1f;
            }
            else
            {
                // Без микшера: общая громкость через AudioListener, групповые — множителем при проигрывании.
                AudioListener.volume = GameSettings.MasterVolume;
            }
        }

        public static float LinearToDb(float v) => v <= 0.0001f ? -80f : Mathf.Log10(v) * 20f;

        AudioMixerGroup GroupFor(AudioCategory c)
        {
            switch (c)
            {
                case AudioCategory.Ambient: return ambientGroup;
                case AudioCategory.UI: return uiGroup;
                default: return weaponsGroup;
            }
        }

        float CategoryVolume(AudioCategory c)
        {
            if (mixer != null) return 1f;
            switch (c)
            {
                case AudioCategory.Ambient: return GameSettings.AmbientVolume;
                case AudioCategory.Weapons: return GameSettings.WeaponsVolume;
                default: return 1f;
            }
        }

        /// <summary>Статический помощник: безопасно, если менеджера нет в сцене.</summary>
        public static void PlayAt(SoundEvent e, Vector3 position, float volumeScale = 1f, float pitchScale = 1f)
        {
            if (Instance != null) Instance.Play(e, position, volumeScale, pitchScale);
        }

        /// <summary>Проиграть звуковое событие в точке.</summary>
        public AudioSource Play(SoundEvent e, Vector3 position, float volumeScale = 1f, float pitchScale = 1f)
        {
            if (e == null || e.IsEmpty || volumeScale <= 0.001f) return null;
            var clip = e.PickClip();
            if (clip == null) return null;

            int idx = FindSource(e.priority);
            if (idx < 0) return null;

            var src = _sources[idx];
            src.Stop();
            src.transform.position = position;
            src.clip = clip;
            src.outputAudioMixerGroup = GroupFor(e.category);
            src.volume = e.volume * volumeScale * CategoryVolume(e.category);
            src.pitch = pitchScale * (1f + Random.Range(-e.pitchVariance, e.pitchVariance));
            src.spatialBlend = e.spatialBlend;
            src.minDistance = e.minDistance;
            src.maxDistance = Mathf.Max(e.minDistance + 0.01f, e.maxDistance);
            src.priority = e.priority;
            src.spatialize = _useSpatializer && e.spatialBlend > 0.5f;
            if (e.delay > 0f) src.PlayDelayed(e.delay);
            else src.Play();

            _startTimes[idx] = Time.unscaledTime + e.delay;
            _priorities[idx] = e.priority;
            return src;
        }

        int FindSource(int priority)
        {
            // Свободный источник.
            for (int i = 0; i < _sources.Length; i++)
            {
                if (!_sources[i].isPlaying && Time.unscaledTime >= _startTimes[i]) return i;
            }
            // Иначе — самый старый с приоритетом не выше нашего (больше число = ниже приоритет).
            int best = -1;
            float bestTime = float.MaxValue;
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_priorities[i] < priority) continue;
                if (_startTimes[i] < bestTime) { bestTime = _startTimes[i]; best = i; }
            }
            return best;
        }

        /// <summary>Остановить все одноразовые звуки (сброс стрельбища).</summary>
        public void StopAll()
        {
            for (int i = 0; i < _sources.Length; i++) _sources[i].Stop();
        }
    }
}
