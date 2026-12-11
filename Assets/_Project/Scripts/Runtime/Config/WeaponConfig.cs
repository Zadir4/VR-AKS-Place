using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Все параметры оружия, которые можно менять без кода.
    /// Ассет: Assets/_Project/ScriptableObjects/AKS74U_WeaponConfig.asset
    /// </summary>
    [CreateAssetMenu(menuName = "VRRange/Weapon Config", fileName = "WeaponConfig")]
    public class WeaponConfig : ScriptableObject
    {
        [Header("Боепитание и темп")]
        [Tooltip("Ёмкость магазина")]
        public int magazineCapacity = 30;
        [Tooltip("Темп стрельбы, выстрелов в минуту")]
        public float roundsPerMinute = 600f;
        [Tooltip("Начальное положение переводчика")]
        public FireMode startMode = FireMode.Safe;

        [Header("Баллистика (мгновенный луч)")]
        [Tooltip("Дальность выстрела, м")]
        public float range = 300f;
        [Tooltip("Слои, по которым бьёт пуля (без оружия, рук, гильз)")]
        public LayerMask hitMask = ~0;
        [Tooltip("Импульс, передаваемый Rigidbody при попадании")]
        public float hitImpulse = 2f;

        [Header("Отдача (визуальная модель)")]
        [Tooltip("Смещение назад за выстрел, м (ТЗ: 0.02–0.03)")]
        public float recoilKickBack = 0.025f;
        [Tooltip("Подброс ствола за выстрел, градусы (ТЗ: 2–4)")]
        public float recoilKickUp = 3f;
        [Tooltip("Случайный разброс вверх/вбок в авто-режиме, градусы")]
        public Vector2 autoRecoilRandom = new Vector2(1.0f, 0.8f);
        [Tooltip("Множитель отдачи при хвате двумя руками")]
        [Range(0f, 1f)] public float twoHandRecoilMultiplier = 0.55f;
        [Tooltip("Жёсткость пружины возврата")]
        public float recoilSpring = 220f;
        [Tooltip("Демпфирование пружины возврата")]
        public float recoilDamping = 22f;
        [Tooltip("Предел накопленного смещения назад, м")]
        public float recoilMaxBack = 0.05f;
        [Tooltip("Предел накопленного подброса, градусы")]
        public float recoilMaxUp = 9f;

        [Header("Вибрация контроллеров")]
        public float hapticMainAmplitude = 0.7f;
        public float hapticMainDuration = 0.05f;
        public float hapticSupportAmplitude = 0.3f;
        public float hapticSupportDuration = 0.04f;
        public float hapticChargeAmplitude = 0.35f;
        public float hapticMagAmplitude = 0.25f;
        public float hapticSelectorAmplitude = 0.15f;

        [Header("Тряска камеры (Camera Offset)")]
        [Tooltip("Амплитуда тряски при силе 1.0, м")]
        public float cameraShakePosition = 0.004f;
        [Tooltip("Длительность тряски, с")]
        public float cameraShakeDuration = 0.08f;

        [Header("Затвор")]
        [Tooltip("Ход затворной рамы, м (у АК ≈ 0.11–0.13)")]
        public float boltTravel = 0.115f;
        [Tooltip("Доля хода, засчитываемая как задний упор")]
        [Range(0.5f, 1f)] public float boltRearThreshold = 0.92f;
        [Tooltip("Скорость возврата рамы пружиной, м/с")]
        public float boltReturnSpeed = 2.2f;
        [Tooltip("Длительность отката рамы при выстреле, с")]
        public float boltCycleTime = 0.06f;

        [Header("Переводчик")]
        [Tooltip("Углы рычага для Safe / Auto / Single, градусы")]
        public Vector3 selectorAngles = new Vector3(0f, 17f, 34f);
        [Tooltip("Смещение руки по вертикали для перехода на следующее положение, м")]
        public float selectorStepDistance = 0.025f;

        [Header("Спусковой крючок")]
        [Tooltip("Угол хода спускового крючка, градусы")]
        public float triggerAngle = 14f;
        [Tooltip("Порог аналогового курка, после которого происходит спуск")]
        [Range(0.1f, 1f)] public float triggerPullThreshold = 0.75f;
        [Tooltip("Порог отпускания (гистерезис)")]
        [Range(0f, 0.9f)] public float triggerResetThreshold = 0.4f;

        [Header("Магазин")]
        [Tooltip("Радиус зоны «примагничивания» магазина к шахте, м")]
        public float magSnapRadius = 0.06f;
        [Tooltip("Минимальное совпадение ориентации магазина (cos угла)")]
        [Range(-1f, 1f)] public float magSnapAlignment = 0.6f;
        [Tooltip("Пауза после отсоединения, до повторного примагничивания, с")]
        public float magReattachCooldown = 0.5f;
        [Tooltip("Время жизни брошенного магазина, с")]
        public float droppedMagLifetime = 30f;
        [Tooltip("Максимум свободных магазинов на сцене")]
        public int maxFreeMagazines = 8;

        [Header("Индикатор патронов")]
        public float indicatorMaxDistance = 0.6f;
        public float indicatorMaxAngle = 30f;
        public float indicatorFadeTime = 0.15f;

        [Header("Хват")]
        [Tooltip("Время плавного перехода между одним и двумя хватами, с")]
        public float twoHandBlendTime = 0.12f;
        [Tooltip("Дополнительный поворот пистолетной рукояти относительно контроллера (подстройка в шлеме), градусы")]
        public Vector3 gripRotationOffset = Vector3.zero;
        [Tooltip("Дополнительное смещение пистолетной рукояти относительно контроллера, м")]
        public Vector3 gripPositionOffset = Vector3.zero;

        [Header("Возврат на стол")]
        [Tooltip("Расстояние от огневого рубежа, после которого автомат возвращается, м")]
        public float returnDistance = 3f;
        [Tooltip("Задержка перед возвратом, с")]
        public float returnDelay = 3f;
        [Tooltip("Высота, ниже которой считаем, что объект провалился, м")]
        public float killHeight = -5f;

        [Header("Гильзы")]
        public int maxCasings = 30;
        public float casingLifetime = 10f;
        [Tooltip("Скорость выброса гильзы в локальных осях оружия (x вправо, y вверх, z вперёд), м/с")]
        public Vector3 casingEjectVelocity = new Vector3(2.6f, 1.4f, -0.6f);
        public Vector3 casingEjectRandom = new Vector3(0.6f, 0.5f, 0.4f);
        public float casingSpin = 25f;

        [Header("Дырки и попадания")]
        public int maxDecals = 60;
        public float decalSize = 0.025f;
        public float decalSurfaceOffset = 0.002f;
    }
}
