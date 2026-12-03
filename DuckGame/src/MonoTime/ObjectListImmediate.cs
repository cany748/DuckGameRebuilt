using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace DuckGame
{
    // Dense sequential integer IDs for System.Type, avoiding Dictionary<Type, ...> + RuntimeType.Equals
    // and Type.GetHashCode() + GenericEqualityComparer<int>.Equals on hot collision queries under Mono AOT.
    internal static class TypeIndex
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<Type, int> Map = new Dictionary<Type, int>(256);
        private static int _nextId;

        public static int Get(Type type)
        {
            lock (Sync)
            {
                if (!Map.TryGetValue(type, out int id))
                {
                    id = _nextId++;
                    Map[type] = id;
                }
                return id;
            }
        }
    }

    internal static class TypeId<T>
    {
        public static readonly int Id = TypeIndex.Get(typeof(T));
    }

    public class ObjectListImmediate : IEnumerable<Thing>, IEnumerable
    {
        private HashSet<Thing> _emptyList = new HashSet<Thing>();
        private HashSet<Thing> _bigList = new HashSet<Thing>();
        private MultiMap<System.Type, Thing, HashSet<Thing>> _objectsByType = new MultiMap<System.Type, Thing, HashSet<Thing>>();

        public List<Thing> ToList()
        {
            List<Thing> list = new List<Thing>();
            list.AddRange(_bigList);
            return list;
        }

        public HashSet<Thing> this[System.Type key]
        {
            get
            {
                if (key == typeof(Thing))
                    return _bigList;
                return _objectsByType.ContainsKey(key) ? _objectsByType[key] : _emptyList;
            }
        }

        // this[key] as an array in the set's enumeration order, indexed by dense TypeIndex ID:
        // avoids Dictionary<Type, ...> + RuntimeType.Equals in quadtree queries.
        private Thing[][] _itemsByType = Array.Empty<Thing[]>();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Thing[] Items(int typeId, System.Type key)
        {
            Thing[][] table = _itemsByType;
            if ((uint)typeId < (uint)table.Length)
            {
                Thing[] cached = table[typeId];
                if (cached != null)
                    return cached;
            }
            return BuildItems(typeId, key);
        }

        public Thing[] Items(System.Type key) => Items(TypeIndex.Get(key), key);

        private Thing[] BuildItems(int typeId, System.Type key)
        {
            HashSet<Thing> set = this[key];
            Thing[] items;
            if (set.Count == 0)
                items = Array.Empty<Thing>();
            else
            {
                items = new Thing[set.Count];
                set.CopyTo(items);
            }
            if (typeId >= _itemsByType.Length)
            {
                int newLen = _itemsByType.Length == 0 ? 64 : _itemsByType.Length;
                while (newLen <= typeId)
                    newLen *= 2;
                Array.Resize(ref _itemsByType, newLen);
            }
            _itemsByType[typeId] = items;
            return items;
        }

        private void Changed()
        {
            if (_itemsByType.Length > 0)
                Array.Clear(_itemsByType, 0, _itemsByType.Length);
        }

        public int Count => _bigList.Count;

        public void Add(Thing obj)
        {
            foreach (System.Type key in Editor.AllBaseTypes[obj.GetType()])
                _objectsByType.Add(key, obj);
            _bigList.Add(obj);
            Changed();
        }

        public void AddRange(ObjectListImmediate list)
        {
            foreach (Thing thing in list)
                Add(thing);
        }

        public void Remove(Thing obj)
        {
            foreach (System.Type key in Editor.AllBaseTypes[obj.GetType()])
                _objectsByType.Remove(key, obj);
            _bigList.Remove(obj);
            Changed();
        }

        public void Clear()
        {
            _bigList.Clear();
            _objectsByType.Clear();
            Changed();
        }

        public bool Contains(Thing obj) => _bigList.Contains(obj);

        public IEnumerator<Thing> GetEnumerator() => _bigList.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
