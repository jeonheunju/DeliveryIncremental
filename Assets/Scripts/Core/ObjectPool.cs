using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneSecondDelivery.Core
{
    /// <summary>
    /// 운송수단, 상자, 팝업 등 빈번하게 생성/소멸되는 오브젝트용 경량 제네릭 풀.
    /// </summary>
    public sealed class ObjectPool<T> where T : Component
    {
        private readonly Func<T> _factory;
        private readonly Transform _parent;
        private readonly Stack<T> _inactive = new Stack<T>();
        private readonly HashSet<T> _active = new HashSet<T>();

        public int ActiveCount => _active.Count;
        public int InactiveCount => _inactive.Count;

        public ObjectPool(Func<T> factory, Transform parent = null, int initialCount = 0)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _parent = parent;
            if (initialCount > 0)
            {
                Prewarm(initialCount);
            }
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                T instance = CreateNewInstance();
                instance.gameObject.SetActive(false);
                _inactive.Push(instance);
            }
        }

        public T Get()
        {
            T instance = _inactive.Count > 0 ? _inactive.Pop() : CreateNewInstance();
            if (_parent != null && instance.transform.parent != _parent)
            {
                instance.transform.SetParent(_parent, false);
            }

            instance.gameObject.SetActive(true);
            _active.Add(instance);
            return instance;
        }

        public void Release(T item)
        {
            if (item == null)
            {
                return;
            }

            _active.Remove(item);
            if (_parent != null)
            {
                item.transform.SetParent(_parent, false);
            }

            item.gameObject.SetActive(false);
            _inactive.Push(item);
        }

        public void Clear()
        {
            while (_inactive.Count > 0)
            {
                T item = _inactive.Pop();
                if (item != null)
                {
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }

            _active.Clear();
        }

        private T CreateNewInstance()
        {
            T instance = _factory.Invoke();
            if (_parent != null)
            {
                instance.transform.SetParent(_parent, false);
            }
            return instance;
        }
    }
}
