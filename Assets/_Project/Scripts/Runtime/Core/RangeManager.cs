using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// «Сбросить стрельбище»: автомат на стол (без магазина, не взведён), убрать магазины, гильзы и дырки.
    /// </summary>
    public class RangeManager : MonoBehaviour
    {
        public static RangeManager Instance { get; private set; }

        [SerializeField] Firearm weapon;
        [SerializeField] WeaponReturn weaponReturn;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ResetRange()
        {
            if (weaponReturn != null) weaponReturn.ReturnToTable();
            if (weapon != null) weapon.ResetWeapon();
            if (MagazineManager.Instance != null) MagazineManager.Instance.DespawnAll();
            if (EffectsManager.Instance != null) EffectsManager.Instance.ClearAll();
        }
    }
}
