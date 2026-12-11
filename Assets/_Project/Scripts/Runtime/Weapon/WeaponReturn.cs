using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRRange
{
    /// <summary>
    /// Если автомат упал рядом — остаётся там. Если он дальше 3 м от огневого рубежа, вне зоны
    /// или провалился — через 3 с возвращается на стол с эффектом появления. Состояние сохраняется.
    /// </summary>
    public class WeaponReturn : MonoBehaviour
    {
        [SerializeField] WeaponConfig config;
        [SerializeField] XRGrabInteractable grab;
        [Tooltip("Огневой рубеж (центр зоны)")]
        [SerializeField] Transform firingLine;
        [Tooltip("Поза автомата на столе")]
        [SerializeField] Transform restPose;
        [Tooltip("Допустимая зона (если задана): вне её — возврат")]
        [SerializeField] Collider allowedArea;

        Rigidbody _rb;
        float _outsideSince = -1f;

        void Awake() => _rb = GetComponent<Rigidbody>();

        void Update()
        {
            if (grab != null && grab.isSelected)
            {
                _outsideSince = -1f;
                return;
            }

            if (IsOutside())
            {
                if (_outsideSince < 0f) _outsideSince = Time.time;
                float delay = config != null ? config.returnDelay : 3f;
                if (Time.time - _outsideSince >= delay) ReturnToTable();
            }
            else _outsideSince = -1f;
        }

        bool IsOutside()
        {
            var p = transform.position;
            float kill = config != null ? config.killHeight : -5f;
            if (p.y < kill) return true;
            if (allowedArea != null && !allowedArea.bounds.Contains(p)) return true;
            if (firingLine == null) return false;
            var d = p - firingLine.position;
            d.y = 0f;
            float max = config != null ? config.returnDistance : 3f;
            return d.sqrMagnitude > max * max;
        }

        /// <summary>Мгновенно вернуть на стол (используется и сбросом стрельбища).</summary>
        public void ReturnToTable()
        {
            _outsideSince = -1f;
            if (restPose == null) return;
            if (grab != null && grab.isSelected)
            {
                // Принудительно отпустить из всех рук.
                var mgr = grab.interactionManager;
                for (int i = grab.interactorsSelecting.Count - 1; i >= 0; i--)
                    mgr.SelectExit(grab.interactorsSelecting[i], grab);
            }
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.position = restPose.position;
                _rb.rotation = restPose.rotation;
            }
            transform.SetPositionAndRotation(restPose.position, restPose.rotation);
            if (EffectsManager.Instance != null) EffectsManager.Instance.PlayRespawn(restPose.position);
            var audio = AudioManager.Instance;
            if (audio != null && audio.Config != null) audio.Play(audio.Config.weaponRespawn, restPose.position);
        }
    }
}
