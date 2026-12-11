using System;
using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Пул фиксированного размера: все объекты создаются заранее, при нехватке переиспользуется
    /// самый старый активный (так ограничиваются гильзы, дырки, звуки). Без аллокаций после создания.
    /// </summary>
    public sealed class RecyclingPool<T> where T : Component
    {
        readonly T[] _items;
        readonly int[] _stamps;
        readonly bool[] _busy;
        int _counter;

        /// <summary>Вызывается перед тем, как объект будет переиспользован или возвращён (для сброса состояния).</summary>
        public Action<T> OnRelease;

        public int Capacity => _items.Length;

        public RecyclingPool(T prefab, int size, Transform parent, Action<T> onCreate = null)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            size = Mathf.Max(1, size);
            _items = new T[size];
            _stamps = new int[size];
            _busy = new bool[size];
            for (int i = 0; i < size; i++)
            {
                var item = UnityEngine.Object.Instantiate(prefab, parent);
                item.name = prefab.name + "_" + i;
                item.gameObject.SetActive(false);
                onCreate?.Invoke(item);
                _items[i] = item;
            }
        }

        public T this[int index] => _items[index];
        public bool IsBusy(int index) => _busy[index];

        /// <summary>Взять объект. Объект возвращается неактивным — активирует вызывающий код после настройки.</summary>
        public T Get()
        {
            int idx = -1;
            for (int i = 0; i < _items.Length; i++)
            {
                if (!_busy[i]) { idx = i; break; }
            }
            if (idx < 0)
            {
                // Нет свободных — переиспользуем самый старый.
                int oldest = int.MaxValue;
                for (int i = 0; i < _items.Length; i++)
                {
                    if (_stamps[i] < oldest) { oldest = _stamps[i]; idx = i; }
                }
                var old = _items[idx];
                OnRelease?.Invoke(old);
                old.gameObject.SetActive(false);
            }
            _busy[idx] = true;
            _stamps[idx] = ++_counter;
            return _items[idx];
        }

        /// <summary>Вернуть объект в пул.</summary>
        public void Release(T item)
        {
            int idx = IndexOf(item);
            if (idx < 0 || !_busy[idx]) return;
            _busy[idx] = false;
            OnRelease?.Invoke(item);
            if (item != null) item.gameObject.SetActive(false);
        }

        /// <summary>Вернуть все объекты в пул.</summary>
        public void ReleaseAll()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                if (!_busy[i]) continue;
                _busy[i] = false;
                OnRelease?.Invoke(_items[i]);
                if (_items[i] != null) _items[i].gameObject.SetActive(false);
            }
        }

        public int IndexOf(T item)
        {
            for (int i = 0; i < _items.Length; i++)
                if (ReferenceEquals(_items[i], item)) return i;
            return -1;
        }
    }
}
