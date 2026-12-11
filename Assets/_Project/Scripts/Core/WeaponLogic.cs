using System;

namespace VRRange
{
    /// <summary>Положение переводчика огня АК: верх — предохранитель, середина — автомат, низ — одиночный.</summary>
    public enum FireMode
    {
        Safe = 0,
        Auto = 1,
        Single = 2
    }

    /// <summary>Результат попытки произвести выстрел.</summary>
    public enum ShotResult
    {
        /// <summary>Спуск заблокирован (предохранитель).</summary>
        Blocked,
        /// <summary>В патроннике пусто — сухой щелчок.</summary>
        Dry,
        /// <summary>Выстрел произведён.</summary>
        Fired
    }

    /// <summary>Результат полного цикла затвора рукой (назад до упора и вперёд).</summary>
    public readonly struct BoltCycleResult
    {
        /// <summary>Из патронника был выброшен целый патрон.</summary>
        public readonly bool EjectedLiveRound;
        /// <summary>После цикла в патроннике есть патрон.</summary>
        public readonly bool Chambered;

        public BoltCycleResult(bool ejectedLiveRound, bool chambered)
        {
            EjectedLiveRound = ejectedLiveRound;
            Chambered = chambered;
        }
    }

    /// <summary>
    /// Состояние магазина. Патроны — только число, физически они не моделируются.
    /// </summary>
    public sealed class MagazineState
    {
        public const int DefaultCapacity = 30;

        public int Capacity { get; }
        public int Rounds { get; private set; }
        public bool IsEmpty => Rounds <= 0;

        public MagazineState(int capacity = DefaultCapacity, int rounds = -1)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            Capacity = capacity;
            Rounds = rounds < 0 ? capacity : Math.Min(rounds, capacity);
        }

        /// <summary>Подать один патрон. Возвращает false, если магазин пуст.</summary>
        public bool TryTakeRound()
        {
            if (Rounds <= 0) return false;
            Rounds--;
            return true;
        }

        /// <summary>Снарядить магазин полностью.</summary>
        public void Refill() => Rounds = Capacity;

        /// <summary>Задать количество патронов (ограничивается ёмкостью).</summary>
        public void SetRounds(int rounds) => Rounds = Math.Max(0, Math.Min(rounds, Capacity));
    }

    /// <summary>
    /// Чистая модель состояния автомата: патронник, магазин, переводчик.
    /// Учёт реалистичный (30+1): при взводе патрон уходит из магазина в патронник.
    /// </summary>
    public sealed class WeaponState
    {
        public bool RoundInChamber { get; private set; }
        public MagazineState Magazine { get; private set; }
        public FireMode Mode { get; private set; } = FireMode.Safe;

        public bool HasMagazine => Magazine != null;

        /// <summary>Всего доступных выстрелов: патронник + магазин.</summary>
        public int TotalRounds => (RoundInChamber ? 1 : 0) + (Magazine?.Rounds ?? 0);

        /// <summary>Срабатывает при любом изменении состояния (для UI/индикаторов).</summary>
        public event Action Changed;

        public WeaponState(FireMode mode = FireMode.Safe, bool roundInChamber = false, MagazineState magazine = null)
        {
            Mode = mode;
            RoundInChamber = roundInChamber;
            Magazine = magazine;
        }

        /// <summary>Присоединить магазин. Возвращает false, если магазин уже стоит.</summary>
        public bool AttachMagazine(MagazineState magazine)
        {
            if (magazine == null) throw new ArgumentNullException(nameof(magazine));
            if (Magazine != null) return false;
            Magazine = magazine;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Отсоединить магазин. Возвращает отсоединённый магазин или null.</summary>
        public MagazineState DetachMagazine()
        {
            var m = Magazine;
            if (m == null) return null;
            Magazine = null;
            Changed?.Invoke();
            return m;
        }

        /// <summary>
        /// Полный ход затворной рамы рукой назад и возврат вперёд.
        /// 1) патрон из патронника выбрасывается целым; 2) из магазина досылается следующий.
        /// </summary>
        public BoltCycleResult CycleBolt()
        {
            bool ejected = RoundInChamber;
            RoundInChamber = Magazine != null && Magazine.TryTakeRound();
            Changed?.Invoke();
            return new BoltCycleResult(ejected, RoundInChamber);
        }

        public void SetMode(FireMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            Changed?.Invoke();
        }

        /// <summary>Циклическое переключение: предохранитель → автомат → одиночный → предохранитель.</summary>
        public FireMode CycleMode()
        {
            SetMode(NextMode(Mode));
            return Mode;
        }

        public static FireMode NextMode(FireMode mode)
        {
            switch (mode)
            {
                case FireMode.Safe: return FireMode.Auto;
                case FireMode.Auto: return FireMode.Single;
                default: return FireMode.Safe;
            }
        }

        /// <summary>
        /// Попытка выстрела (спуск курка). При выстреле автоматика досылает следующий патрон из магазина.
        /// </summary>
        public ShotResult TryFire()
        {
            if (Mode == FireMode.Safe) return ShotResult.Blocked;
            if (!RoundInChamber) return ShotResult.Dry;

            // Выстрел: гильза уходит, рама досылает следующий патрон, если он есть.
            RoundInChamber = Magazine != null && Magazine.TryTakeRound();
            Changed?.Invoke();
            return ShotResult.Fired;
        }

        /// <summary>Полный сброс (для «Сбросить стрельбище»).</summary>
        public void Reset(FireMode mode = FireMode.Safe)
        {
            RoundInChamber = false;
            Magazine = null;
            Mode = mode;
            Changed?.Invoke();
        }
    }

    /// <summary>Итог обработки спускового механизма за один кадр.</summary>
    public struct TriggerTickResult
    {
        /// <summary>Сколько выстрелов произведено за кадр.</summary>
        public int Shots;
        /// <summary>Нужно проиграть сухой щелчок.</summary>
        public bool DryClick;
    }

    /// <summary>
    /// Ударно-спусковой механизм: одиночный/автоматический огонь с заданным темпом,
    /// сухой щелчок один раз на нажатие, без автоповтора.
    /// </summary>
    public sealed class TriggerMechanism
    {
        /// <summary>Максимум выстрелов за один кадр (защита от лавины при просадке FPS).</summary>
        public const int MaxShotsPerTick = 4;

        /// <summary>Допуск для накопленной погрешности float при сравнении таймера.</summary>
        const float Epsilon = 1e-4f;

        float _secondsPerShot;
        float _cooldown;
        bool _wasPressed;
        bool _dryLatched;

        public TriggerMechanism(float roundsPerMinute = 600f)
        {
            SetRate(roundsPerMinute);
        }

        public float SecondsPerShot => _secondsPerShot;
        public bool IsPressed => _wasPressed;

        public void SetRate(float roundsPerMinute)
        {
            if (roundsPerMinute <= 0f) throw new ArgumentOutOfRangeException(nameof(roundsPerMinute));
            _secondsPerShot = 60f / roundsPerMinute;
        }

        /// <summary>Сброс состояния механизма (например, при отпускании оружия).</summary>
        public void Reset()
        {
            _cooldown = 0f;
            _wasPressed = false;
            _dryLatched = false;
        }

        /// <summary>
        /// Обработать кадр. <paramref name="pressed"/> — нажат ли спуск (с учётом того, что оружие держат за рукоять
        /// и затвор в переднем положении).
        /// </summary>
        public TriggerTickResult Tick(WeaponState weapon, bool pressed, float deltaTime)
        {
            var result = new TriggerTickResult();
            if (weapon == null) throw new ArgumentNullException(nameof(weapon));

            if (_cooldown > 0f) _cooldown -= deltaTime;

            bool pressEdge = pressed && !_wasPressed;
            _wasPressed = pressed;

            if (!pressed)
            {
                _dryLatched = false;
                if (_cooldown < 0f) _cooldown = 0f;
                return result;
            }

            if (pressEdge)
            {
                _dryLatched = false;
                if (_cooldown < 0f) _cooldown = 0f;
            }

            switch (weapon.Mode)
            {
                case FireMode.Safe:
                    return result;

                case FireMode.Single:
                    if (!pressEdge || _cooldown > Epsilon) return result;
                    FireOnce(weapon, ref result);
                    return result;

                case FireMode.Auto:
                    int guard = 0;
                    while (_cooldown <= Epsilon && guard++ < MaxShotsPerTick)
                    {
                        if (!FireOnce(weapon, ref result)) break;
                    }
                    if (_cooldown < -_secondsPerShot) _cooldown = 0f; // не копим долг после остановки
                    return result;
            }
            return result;
        }

        bool FireOnce(WeaponState weapon, ref TriggerTickResult result)
        {
            var shot = weapon.TryFire();
            if (shot == ShotResult.Fired)
            {
                result.Shots++;
                _cooldown += _secondsPerShot;
                return true;
            }
            if (shot == ShotResult.Dry && !_dryLatched)
            {
                result.DryClick = true;
                _dryLatched = true;
            }
            return false;
        }
    }
}
