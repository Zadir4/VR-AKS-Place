using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Фон пустыни: бесшовный 2D-луп ветра и редкие порывы — 3D-источники в случайных местах вокруг игрока.
    /// </summary>
    public class AmbientAudio : MonoBehaviour
    {
        [SerializeField] AudioConfig config;
        [SerializeField] AudioSource loopSource;
        [SerializeField] float gustRadiusMin = 12f;
        [SerializeField] float gustRadiusMax = 35f;

        float _nextGust;

        void Start()
        {
            if (config == null && AudioManager.Instance != null) config = AudioManager.Instance.Config;
            if (loopSource != null && config != null && !config.windLoop.IsEmpty)
            {
                loopSource.clip = config.windLoop.PickClip();
                loopSource.loop = true;
                loopSource.spatialBlend = 0f;
                loopSource.volume = config.windLoop.volume;
                if (AudioManager.Instance != null && AudioManager.Instance.AmbientGroup != null)
                    loopSource.outputAudioMixerGroup = AudioManager.Instance.AmbientGroup;
                // Случайная стартовая позиция — чтобы не звучало одинаково при каждом запуске.
                loopSource.timeSamples = Random.Range(0, Mathf.Max(1, loopSource.clip.samples - 1));
                loopSource.Play();
            }
            ScheduleGust();
        }

        void ScheduleGust()
        {
            var r = config != null ? config.gustInterval : new Vector2(8f, 20f);
            _nextGust = Time.time + Random.Range(r.x, r.y);
        }

        void Update()
        {
            if (config == null || Time.time < _nextGust) return;
            ScheduleGust();
            if (config.windGusts.IsEmpty) return;
            var head = PlayerRig.Instance != null ? PlayerRig.Instance.HeadTransform : null;
            Vector3 center = head != null ? head.position : transform.position;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float rad = Random.Range(gustRadiusMin, gustRadiusMax);
            var pos = center + new Vector3(Mathf.Cos(ang) * rad, Random.Range(1f, 6f), Mathf.Sin(ang) * rad);
            AudioManager.PlayAt(config.windGusts, pos, Random.Range(0.6f, 1f));
        }
    }
}
