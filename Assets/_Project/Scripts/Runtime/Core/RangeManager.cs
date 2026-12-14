using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// «Сбросить стрельбище»: все автоматы на свои столы (без магазина, не взведены), убрать магазины, гильзы и дырки.
    /// Автоматы находятся в сцене сами — при добавлении новой огневой позиции ничего привязывать не нужно.
    /// </summary>
    public class RangeManager : MonoBehaviour
    {
        public static RangeManager Instance { get; private set; }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ResetRange()
        {
            foreach (var weapon in FindObjectsByType<Firearm>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (weapon.TryGetComponent(out WeaponReturn weaponReturn)) weaponReturn.ReturnToTable();
                weapon.ResetWeapon();
            }
            if (MagazineManager.Instance != null) MagazineManager.Instance.DespawnAll();
            if (EffectsManager.Instance != null) EffectsManager.Instance.ClearAll();
        }
    }
}
