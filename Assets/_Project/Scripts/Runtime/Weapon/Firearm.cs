using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Автомат: связывает чистую логику (<see cref="WeaponState"/>, <see cref="TriggerMechanism"/>)
    /// с вводом, визуалом деталей, магазином, стрельбой raycast'ом, отдачей, эффектами и звуком.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class Firearm : MonoBehaviour
    {
        [Header("Конфиги")]
        [SerializeField] WeaponConfig config;

        [Header("Хват и детали")]
        [SerializeField] WeaponGrabInteractable grab;
        [SerializeField] ChargingHandle chargingHandle;
        [SerializeField] FireSelectorLever selectorLever;
        [SerializeField] AttachedMagazineHandle attachedMagHandle;

        [Header("Подвижные части модели")]
        [Tooltip("Затворная рама с рукоятью")]
        [SerializeField] Transform boltCarrier;
        [SerializeField] Transform selectorVisual;
        [SerializeField] Transform triggerVisual;

        [Header("Точки")]
        [SerializeField] Transform muzzle;
        [Tooltip("Окно выброса справа: оси совпадают с осями оружия")]
        [SerializeField] Transform ejectionPort;
        [Tooltip("Поза присоединённого магазина (корень префаба магазина совпадает с ней)")]
        [SerializeField] Transform magazineSocket;

        [Header("Присоединённый магазин")]
        [SerializeField] GameObject attachedMagRoot;
        [SerializeField] GameObject attachedMagFull;
        [SerializeField] GameObject attachedMagEmpty;

        [Header("Эффекты")]
        [SerializeField] WeaponRecoil recoil;
        [SerializeField] MuzzleEffects muzzleEffects;

        public WeaponState State { get; private set; }
        public WeaponConfig Config => config;
        public WeaponGrabInteractable Grab => grab;
        public Rigidbody Body { get; private set; }

        /// <summary>Каждый выстрел (для счётчиков, отладки).</summary>
        public event Action Fired;

        /// <summary>Для автотестов Play Mode: принудительное значение спуска (−1 — выключено).</summary>
        public float DebugTriggerValue { get; set; } = -1f;
        /// <summary>Для автотестов: пристыковать магазин без руки.</summary>
        public void DebugAttachMagazine(MagazineInteractable mag) => AttachMagazine(mag);
        /// <summary>Для автотестов: полный цикл затвора (как рукой).</summary>
        public void DebugCycleBolt() => OnBoltCycled();

        TriggerMechanism _trigger;
        bool _triggerHeld;
        float _shotAnim;           // 0..1, откат рамы при выстреле
        Vector3 _boltRestLocal, _boltAxisLocal;
        Quaternion _selectorRest, _triggerRest;
        Vector3 _selectorAxisLocal, _triggerAxisLocal;
        float _selectorAngle;
        Vector3 _lastPos, _velocity;
        float _magBlockUntil;
        MagazineInteractable _magBlockedFor;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            State = new WeaponState(config != null ? config.startMode : FireMode.Safe);
            _trigger = new TriggerMechanism(config != null ? config.roundsPerMinute : 600f);

            // Ось хода рамы: «назад» оружия в локальных координатах родителя рамы (модель масштабирована).
            if (boltCarrier != null)
            {
                _boltRestLocal = boltCarrier.localPosition;
                _boltAxisLocal = boltCarrier.parent.InverseTransformVector(-transform.forward);
            }
            if (selectorVisual != null)
            {
                _selectorRest = selectorVisual.localRotation;
                // Рычаг вращается вокруг поперечной оси оружия (X — вправо).
                _selectorAxisLocal = Quaternion.Inverse(selectorVisual.rotation) * transform.right;
            }
            if (triggerVisual != null)
            {
                _triggerRest = triggerVisual.localRotation;
                _triggerAxisLocal = Quaternion.Inverse(triggerVisual.rotation) * transform.right;
            }
            ApplyGripOffsets();
        }

        /// <summary>Подстройка пистолетной рукояти из конфига (поворот/смещение относительно контроллера).</summary>
        void ApplyGripOffsets()
        {
            if (config == null || grab == null || grab.GrabPoints == null) return;
            if (config.gripRotationOffset == Vector3.zero && config.gripPositionOffset == Vector3.zero) return;
            foreach (var gp in grab.GrabPoints)
            {
                if (gp == null || gp.type != GripType.PistolGrip) continue;
                foreach (var a in new[] { gp.leftAnchor, gp.rightAnchor })
                {
                    if (a == null) continue;
                    a.localRotation *= Quaternion.Euler(config.gripRotationOffset);
                    a.localPosition += a.localRotation * config.gripPositionOffset;
                }
            }
            grab.CacheRestPoses();
        }

        void OnEnable()
        {
            if (chargingHandle != null)
            {
                chargingHandle.ReachedRear += OnBoltRear;
                chargingHandle.Cycled += OnBoltCycled;
            }
            if (selectorLever != null) selectorLever.ModeRequested += OnModeRequested;
            if (attachedMagHandle != null) attachedMagHandle.ReleaseRequested += OnMagReleaseRequested;
            if (grab != null) grab.selectEntered.AddListener(OnGrabbed);
            _lastPos = transform.position;
            RefreshAttachedMagazine();
            ApplySelectorImmediate();
        }

        void OnDisable()
        {
            if (chargingHandle != null)
            {
                chargingHandle.ReachedRear -= OnBoltRear;
                chargingHandle.Cycled -= OnBoltCycled;
            }
            if (selectorLever != null) selectorLever.ModeRequested -= OnModeRequested;
            if (attachedMagHandle != null) attachedMagHandle.ReleaseRequested -= OnMagReleaseRequested;
            if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
        }

        AudioConfig Audio => AudioManager.Instance != null ? AudioManager.Instance.Config : null;

        void Play(SoundEvent e, Vector3 pos, float vol = 1f)
        {
            var a = AudioManager.Instance;
            if (a != null) a.Play(e, pos, vol);
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (grab.interactorsSelecting.Count == 1 && Audio != null) Play(Audio.weaponGrab, transform.position);
            Haptics.Send(args.interactorObject, 0.15f, 0.03f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) _velocity = (transform.position - _lastPos) / dt;
            _lastPos = transform.position;

            var firing = grab != null ? grab.FiringInteractor : null;
            HandleTrigger(firing, dt);
            HandleButtons(firing);
            CheckMagazineInsertion();
            UpdateVisuals(dt);
        }

        // ───────────────────────── Спуск ─────────────────────────

        void HandleTrigger(IXRSelectInteractor firing, float dt)
        {
            float value = 0f;
            if (firing is XRBaseInputInteractor input) value = input.activateInput.ReadValue();
            bool debug = DebugTriggerValue >= 0f;
            if (debug) value = DebugTriggerValue;

            float pull = config != null ? config.triggerPullThreshold : 0.75f;
            float reset = config != null ? config.triggerResetThreshold : 0.4f;
            if (!_triggerHeld && value >= pull) _triggerHeld = true;
            else if (_triggerHeld && value <= reset) _triggerHeld = false;
            if (firing == null && !debug) _triggerHeld = false;

            // Затвор оттянут рукой — спуск не срабатывает.
            bool boltForward = chargingHandle == null || chargingHandle.Offset < 0.005f;
            var result = _trigger.Tick(State, _triggerHeld && boltForward, dt);

            for (int i = 0; i < result.Shots; i++) FireShot(firing);
            if (result.DryClick)
            {
                if (Audio != null) Play(Audio.dryFire, triggerVisual != null ? triggerVisual.position : transform.position);
                Haptics.Send(firing, 0.1f, 0.02f);
            }

            if (triggerVisual != null)
            {
                float angle = (config != null ? config.triggerAngle : 14f) * value;
                triggerVisual.localRotation = _triggerRest * Quaternion.AngleAxis(angle, _triggerAxisLocal);
            }
        }

        void FireShot(IXRSelectInteractor firing)
        {
            bool twoHanded = grab != null && grab.IsTwoHanded;
            Vector3 origin = muzzle != null ? muzzle.position : transform.position;
            Vector3 dir = muzzle != null ? muzzle.forward : transform.forward;

            // Пуля — мгновенный луч.
            float range = config != null ? config.range : 300f;
            int mask = config != null ? config.hitMask.value : ~0;
            if (Physics.Raycast(origin, dir, out var hit, range, mask, QueryTriggerInteraction.Ignore))
            {
                var fx = EffectsManager.Instance;
                var target = fx != null ? fx.FindTarget(hit.collider) : null;
                var surface = Surfaces.Resolve(hit.collider, target);
                if (fx != null) fx.SpawnImpact(hit, surface);
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                    hit.rigidbody.AddForceAtPosition(dir * (config != null ? config.hitImpulse : 2f), hit.point, ForceMode.Impulse);
                if (target != null) target.OnHit(new HitInfo(hit.point, hit.normal, hit.collider, target, surface));
            }

            // Эффекты, звук, отдача, вибрация.
            if (muzzleEffects != null) muzzleEffects.Play();
            if (EffectsManager.Instance != null) EffectsManager.Instance.EjectCasing(ejectionPort, _velocity);
            if (Audio != null)
            {
                Play(Audio.shot, origin);
                Play(Audio.shotTail, origin);
            }
            if (recoil != null) recoil.Kick(twoHanded, State.Mode == FireMode.Auto);
            if (config != null)
            {
                Haptics.Send(firing, config.hapticMainAmplitude, config.hapticMainDuration);
                var support = grab != null ? grab.SupportInteractor : null;
                Haptics.Send(support, config.hapticSupportAmplitude, config.hapticSupportDuration);
                if (CameraShake.Instance != null && firing != null)
                    CameraShake.Instance.Kick(config.cameraShakePosition, config.cameraShakeDuration);
            }
            _shotAnim = 1f;
            RefreshAttachedMagazine();
            Fired?.Invoke();
        }

        // ───────────────────────── Кнопки ─────────────────────────

        void HandleButtons(IXRSelectInteractor firing)
        {
            var vrInput = VRInput.Instance;
            if (vrInput == null || firing == null) return;
            var hand = firing.handedness;
            // A/X на руке с рукоятью — магазин выпадает.
            if (vrInput.PrimaryPressedThisFrame(hand)) DropMagazine();
            // B/Y — переводчик по кругу.
            if (vrInput.SecondaryPressedThisFrame(hand)) SetMode(WeaponState.NextMode(State.Mode));
        }

        void OnModeRequested(FireMode mode)
        {
            SetMode(mode);
            if (selectorLever != null && selectorLever.isSelected)
                Haptics.Send(selectorLever.interactorsSelecting[0], config != null ? config.hapticSelectorAmplitude : 0.15f, 0.02f);
        }

        public void SetMode(FireMode mode)
        {
            if (State.Mode == mode) return;
            State.SetMode(mode);
            if (selectorLever != null) selectorLever.CurrentMode = mode;
            if (Audio != null) Play(Audio.selectorSwitch, selectorVisual != null ? selectorVisual.position : transform.position);
            if (grab != null && grab.FiringInteractor != null)
                Haptics.Send(grab.FiringInteractor, config != null ? config.hapticSelectorAmplitude : 0.15f, 0.02f);
        }

        // ───────────────────────── Затвор ─────────────────────────

        void OnBoltRear()
        {
            if (Audio != null) Play(Audio.boltBack, boltCarrier != null ? boltCarrier.position : transform.position);
            if (chargingHandle != null && chargingHandle.HoldingInteractor != null)
                Haptics.Send(chargingHandle.HoldingInteractor, config != null ? config.hapticChargeAmplitude : 0.35f, 0.04f);
        }

        void OnBoltCycled()
        {
            var result = State.CycleBolt();
            if (result.EjectedLiveRound)
            {
                if (EffectsManager.Instance != null) EffectsManager.Instance.EjectLiveRound(ejectionPort, _velocity);
                if (Audio != null) Play(Audio.liveRoundEject, ejectionPort != null ? ejectionPort.position : transform.position);
            }
            if (Audio != null) Play(Audio.boltForward, boltCarrier != null ? boltCarrier.position : transform.position);
            var h = chargingHandle != null ? chargingHandle.HoldingInteractor : null;
            Haptics.Send(h ?? (grab != null ? grab.FiringInteractor : null), config != null ? config.hapticChargeAmplitude : 0.35f, 0.05f);
            RefreshAttachedMagazine();
        }

        // ───────────────────────── Магазин ─────────────────────────

        void CheckMagazineInsertion()
        {
            if (State.HasMagazine || magazineSocket == null) return;
            var held = MagazineInteractable.Held;
            if (held.Count == 0) return;

            float radius = config != null ? config.magSnapRadius : 0.06f;
            float align = config != null ? config.magSnapAlignment : 0.6f;
            for (int i = 0; i < held.Count; i++)
            {
                var mag = held[i];
                if (mag == null) continue;
                float dist = Vector3.Distance(mag.transform.position, magazineSocket.position);

                if (mag == _magBlockedFor)
                {
                    // Только что вынутый магазин не прилипает обратно, пока не покинет зону.
                    if (dist > radius * 2f || Time.time > _magBlockUntil + 5f) _magBlockedFor = null;
                    else continue;
                }

                if (dist > radius) continue;
                if (Vector3.Dot(mag.transform.up, magazineSocket.up) < align) continue;
                if (Vector3.Dot(mag.transform.forward, magazineSocket.forward) < 0.2f) continue;
                AttachMagazine(mag);
                break;
            }
        }

        void AttachMagazine(MagazineInteractable mag)
        {
            if (!State.AttachMagazine(mag.State)) return;

            // Магазин «примагничивается»: рука отпускает его, физический объект уходит в пул.
            IXRSelectInteractor hand = mag.isSelected ? mag.interactorsSelecting[0] : null;
            if (hand != null) mag.interactionManager.SelectExit(hand, mag);
            if (mag.Manager != null) mag.Manager.Despawn(mag);
            else mag.gameObject.SetActive(false);

            RefreshAttachedMagazine();
            if (Audio != null) Play(Audio.magInsert, magazineSocket.position);
            Haptics.Send(hand, config != null ? config.hapticMagAmplitude : 0.25f, 0.04f);
            if (grab != null) Haptics.Send(grab.FiringInteractor, (config != null ? config.hapticMagAmplitude : 0.25f) * 0.6f, 0.03f);
        }

        /// <summary>Отсоединить магазин. hand — рука, которая его забирает (или null — выпадает).</summary>
        MagazineInteractable DetachMagazine(IXRSelectInteractor hand)
        {
            if (!State.HasMagazine || magazineSocket == null) return null;
            var mgr = MagazineManager.Instance;
            var state = State.DetachMagazine();
            RefreshAttachedMagazine();
            if (Audio != null) Play(Audio.magRelease, magazineSocket.position);
            if (mgr == null) return null;

            var mag = mgr.Spawn(state, magazineSocket.position, magazineSocket.rotation);
            if (mag == null) return null;
            _magBlockedFor = mag;
            _magBlockUntil = Time.time + (config != null ? config.magReattachCooldown : 0.5f);
            if (hand == null && mag.Body != null)
            {
                mag.Body.linearVelocity = _velocity - magazineSocket.up * 0.6f;
                mag.Body.angularVelocity = Vector3.zero;
            }
            return mag;
        }

        void OnMagReleaseRequested(IXRSelectInteractor hand)
        {
            // Защёлка нажата: магазин остаётся в руке, которая его держит.
            var handle = attachedMagHandle;
            var mag = DetachMagazine(hand);
            if (handle != null && handle.isSelected) handle.interactionManager.SelectExit(hand, handle);
            if (mag != null) mag.interactionManager.SelectEnter(hand, mag);
            Haptics.Send(hand, config != null ? config.hapticMagAmplitude : 0.25f, 0.04f);
        }

        /// <summary>Сброс магазина кнопкой A/X: магазин выпадает.</summary>
        public void DropMagazine()
        {
            if (!State.HasMagazine) return;
            if (attachedMagHandle != null && attachedMagHandle.isSelected)
            {
                // Если магазин держали второй рукой — он остаётся в этой руке.
                OnMagReleaseRequested(attachedMagHandle.interactorsSelecting[0]);
                return;
            }
            DetachMagazine(null);
        }

        void RefreshAttachedMagazine()
        {
            bool has = State != null && State.HasMagazine;
            if (attachedMagRoot != null && attachedMagRoot.activeSelf != has) attachedMagRoot.SetActive(has);
            if (!has) return;
            bool empty = State.Magazine.IsEmpty;
            if (attachedMagFull != null && attachedMagFull.activeSelf == empty) attachedMagFull.SetActive(!empty);
            if (attachedMagEmpty != null && attachedMagEmpty.activeSelf != empty) attachedMagEmpty.SetActive(empty);
        }

        // ───────────────────────── Визуал ─────────────────────────

        void UpdateVisuals(float dt)
        {
            // Рама: max(рука, откат при выстреле).
            if (boltCarrier != null)
            {
                float travel = config != null ? config.boltTravel : 0.115f;
                float cycle = config != null ? config.boltCycleTime : 0.06f;
                _shotAnim = Mathf.MoveTowards(_shotAnim, 0f, dt / Mathf.Max(0.01f, cycle));
                // Откат: быстро назад и обратно (треугольный профиль).
                float shotOffset = (1f - Mathf.Abs(_shotAnim * 2f - 1f)) * travel * (_shotAnim > 0f ? 1f : 0f);
                float manual = chargingHandle != null ? chargingHandle.Offset : 0f;
                float offset = Mathf.Max(manual, shotOffset);
                boltCarrier.localPosition = _boltRestLocal + _boltAxisLocal * offset;
            }

            // Рычаг переводчика плавно доходит до положения.
            if (selectorVisual != null)
            {
                float target = SelectorAngle(State.Mode);
                _selectorAngle = Mathf.MoveTowards(_selectorAngle, target, 600f * dt);
                selectorVisual.localRotation = _selectorRest * Quaternion.AngleAxis(_selectorAngle, _selectorAxisLocal);
            }
        }

        float SelectorAngle(FireMode m)
        {
            var a = config != null ? config.selectorAngles : new Vector3(0f, 17f, 34f);
            return m == FireMode.Safe ? a.x : (m == FireMode.Auto ? a.y : a.z);
        }

        void ApplySelectorImmediate()
        {
            if (selectorLever != null) selectorLever.CurrentMode = State.Mode;
            _selectorAngle = SelectorAngle(State.Mode);
        }

        /// <summary>Полный сброс (стрельбище): без магазина, не взведён, на предохранителе.</summary>
        public void ResetWeapon()
        {
            State.Reset(config != null ? config.startMode : FireMode.Safe);
            _trigger.Reset();
            _shotAnim = 0f;
            if (chargingHandle != null) chargingHandle.ResetHandle();
            if (recoil != null) recoil.ResetRecoil();
            if (muzzleEffects != null) muzzleEffects.Clear();
            RefreshAttachedMagazine();
            ApplySelectorImmediate();
        }
    }
}
