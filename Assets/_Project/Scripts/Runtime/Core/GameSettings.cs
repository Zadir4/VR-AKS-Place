using System;
using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Пользовательские настройки (меню). Хранятся в PlayerPrefs.
    /// </summary>
    public static class GameSettings
    {
        const string KeyMaster = "vrrange.vol.master";
        const string KeyWeapons = "vrrange.vol.weapons";
        const string KeyAmbient = "vrrange.vol.ambient";
        const string KeyShake = "vrrange.shake.enabled";
        const string KeyShakeStrength = "vrrange.shake.strength";
        const string KeySmoothTurn = "vrrange.turn.smooth";

        static bool _loaded;
        static float _master = 1f, _weapons = 1f, _ambient = 0.8f, _shakeStrength = 0.35f;
        static bool _shake = true, _smoothTurn;

        /// <summary>Вызывается при любом изменении настроек.</summary>
        public static event Action Changed;

        public static float MasterVolume { get { Load(); return _master; } set => Set(ref _master, Mathf.Clamp01(value)); }
        public static float WeaponsVolume { get { Load(); return _weapons; } set => Set(ref _weapons, Mathf.Clamp01(value)); }
        public static float AmbientVolume { get { Load(); return _ambient; } set => Set(ref _ambient, Mathf.Clamp01(value)); }
        public static bool CameraShakeEnabled { get { Load(); return _shake; } set => Set(ref _shake, value); }
        /// <summary>Сила тряски 0..1. По умолчанию низкая.</summary>
        public static float CameraShakeStrength { get { Load(); return _shakeStrength; } set => Set(ref _shakeStrength, Mathf.Clamp01(value)); }
        public static bool SmoothTurn { get { Load(); return _smoothTurn; } set => Set(ref _smoothTurn, value); }

        static void Set<T>(ref T field, T value)
        {
            Load();
            if (Equals(field, value)) return;
            field = value;
            Save();
            Changed?.Invoke();
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _master = PlayerPrefs.GetFloat(KeyMaster, _master);
            _weapons = PlayerPrefs.GetFloat(KeyWeapons, _weapons);
            _ambient = PlayerPrefs.GetFloat(KeyAmbient, _ambient);
            _shake = PlayerPrefs.GetInt(KeyShake, _shake ? 1 : 0) != 0;
            _shakeStrength = PlayerPrefs.GetFloat(KeyShakeStrength, _shakeStrength);
            _smoothTurn = PlayerPrefs.GetInt(KeySmoothTurn, _smoothTurn ? 1 : 0) != 0;
        }

        static void Save()
        {
            PlayerPrefs.SetFloat(KeyMaster, _master);
            PlayerPrefs.SetFloat(KeyWeapons, _weapons);
            PlayerPrefs.SetFloat(KeyAmbient, _ambient);
            PlayerPrefs.SetInt(KeyShake, _shake ? 1 : 0);
            PlayerPrefs.SetFloat(KeyShakeStrength, _shakeStrength);
            PlayerPrefs.SetInt(KeySmoothTurn, _smoothTurn ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Сброс статического состояния при входе в Play Mode без перезагрузки домена.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _loaded = false;
            Changed = null;
        }
    }
}
