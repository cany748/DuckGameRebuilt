using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace DuckGame
{
    public class QuadTreeObjectList : IEnumerable<Thing>, IEnumerable
    {
        private HashSet<Thing> _emptyList = new HashSet<Thing>();
        private HashSet<Thing> _bigList = new HashSet<Thing>();
        private HashSet<Thing> _addThings = new HashSet<Thing>();
        private HashSet<Thing> _removeThings = new HashSet<Thing>();
        private MultiMap<Type, Thing, HashSet<Thing>> _objectsByType = new MultiMap<Type, Thing, HashSet<Thing>>();
        private MultiMap<Type, Thing, HashSet<Thing>> _staticObjectsByType = new MultiMap<Type, Thing, HashSet<Thing>>();
        private MultiMap<Type, Thing, HashSet<Thing>> _allObjectsByType = new MultiMap<Type, Thing, HashSet<Thing>>();
        private QuadTree _quadTree = new QuadTree(4, new Vec2(-2304f, -2304f), 4608f, 64);
        private List<CollisionIsland> _islands = new List<CollisionIsland>();
        private bool _autoRefresh;
        private bool _useTree;
        public bool objectsDirty;

        public HashSet<Thing> RealupdateList = new HashSet<Thing>();
        public HashSet<Thing> updateList => _bigList;

        public void RandomizeObjectOrder()
        {
            _bigList = new HashSet<Thing>(_bigList.OrderBy(x => Rando.Int(999999)).ToList());
            ClearDynamicSnapshots();
        }

        public QuadTree quadTree => _quadTree;

        public List<CollisionIsland> GetIslands(Vec2 point)
        {
            List<CollisionIsland> islands = new List<CollisionIsland>();
            foreach (CollisionIsland island in _islands)
            {
                if (!island.willDie && (point - island.owner.position).lengthSq < island.radiusSquared)
                    islands.Add(island);
            }
            return islands;
        }

        public List<CollisionIsland> GetIslandsForCollisionCheck(Vec2 point)
        {
            List<CollisionIsland> forCollisionCheck = new List<CollisionIsland>();
            foreach (CollisionIsland island in _islands)
            {
                if (!island.willDie && (point - island.owner.position).lengthSq < island.radiusCheckSquared)
                    forCollisionCheck.Add(island);
            }
            return forCollisionCheck;
        }

        public CollisionIsland GetIsland(Vec2 point, CollisionIsland ignore = null)
        {
            foreach (CollisionIsland island in _islands)
            {
                if (!island.willDie && island != ignore && (point - island.owner.position).lengthSq < island.radiusSquared)
                    return island;
            }
            return null;
        }

        public void AddIsland(MaterialThing t) => _islands.Add(new CollisionIsland(t, this));

        public void RemoveIsland(CollisionIsland i)
        {
            if (i.things.Count != 0)
            {
                i.owner = i.things.First();
                for (int index = 0; index < i.things.Count; ++index)
                {
                    MaterialThing materialThing = i.things.ElementAt(index);
                    if (materialThing != i.owner)
                    {
                        int count = i.things.Count;
                        materialThing.UpdateIsland();
                        if (i.things.Count != count)
                            --index;
                    }
                }
            }
            else
                i.willDie = true;
        }

        public void UpdateIslands()
        {
        }

        public bool useTree
        {
            get => _useTree;
            set => _useTree = value;
        }

        public QuadTreeObjectList(bool automatic = false, bool tree = true)
        {
            _autoRefresh = automatic;
            _useTree = tree;
        }

        internal void Reserve(int expectedThings)
        {
            if (expectedThings > 64)
            {
                _bigList.EnsureCapacity(expectedThings);
                _addThings.EnsureCapacity(expectedThings);
            }
        }

        public List<Thing> ToList()
        {
            List<Thing> list = new List<Thing>();
            list.AddRange(_bigList);
            return list;
        }

        public IEnumerable<Thing> this[Type key]
        {
            get
            {
                if (key == typeof(Thing))
                    return _bigList;
                HashSet<Thing> list;
                return _allObjectsByType.TryGetValue(key, out list) ? list : (IEnumerable<Thing>)_emptyList;
            }
        }

        public int CountType<T>()
        {
            HashSet<Thing> list;
            return _allObjectsByType.TryGetValue(typeof(T), out list) ? list.Count : 0;
        }

        // Collision queries scan these sets many times per frame and the sets change only in RefreshState,
        // so they are handed out as arrays indexed by dense TypeIndex ID, rebuilt after a change.
        private Thing[][] _dynamicSnapshotsByType = Array.Empty<Thing[]>();

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public Thing[] GetDynamicObjects(int typeId, Type key)
        {
            Thing[][] table = _dynamicSnapshotsByType;
            if ((uint)typeId < (uint)table.Length)
            {
                Thing[] cached = table[typeId];
                if (cached != null)
                    return cached;
            }
            return BuildDynamicSnapshot(typeId, key);
        }

        public Thing[] GetDynamicObjects(Type key) => GetDynamicObjects(TypeIndex.Get(key), key);

        private Thing[] BuildDynamicSnapshot(int typeId, Type key)
        {
            HashSet<Thing> list;
            if (key == typeof(Thing))
                list = _bigList;
            else if (!_objectsByType.TryGetValue(key, out list))
                list = _emptyList;
            Thing[] snapshot = list.Count == 0 ? Array.Empty<Thing>() : new Thing[list.Count];
            if (snapshot.Length > 0)
                list.CopyTo(snapshot);
            if (typeId >= _dynamicSnapshotsByType.Length)
            {
                int newLen = _dynamicSnapshotsByType.Length == 0 ? 64 : _dynamicSnapshotsByType.Length;
                while (newLen <= typeId)
                    newLen *= 2;
                Array.Resize(ref _dynamicSnapshotsByType, newLen);
            }
            _dynamicSnapshotsByType[typeId] = snapshot;
            return snapshot;
        }

        private void ClearDynamicSnapshots()
        {
            if (_dynamicSnapshotsByType.Length > 0)
                Array.Clear(_dynamicSnapshotsByType, 0, _dynamicSnapshotsByType.Length);
        }

        private void InvalidateDynamicSnapshot(int typeId)
        {
            if ((uint)typeId < (uint)_dynamicSnapshotsByType.Length)
                _dynamicSnapshotsByType[typeId] = null;
        }

        public HashSet<Thing> GetStaticObjects(Type key)
        {
            if (key == typeof(Thing))
                return _bigList;
            HashSet<Thing> list;
            return _staticObjectsByType.TryGetValue(key, out list) ? list : _emptyList;
        }

        //private IEnumerable<Thing> GetIslandObjects(System.Type t, Vec2 pos, float radiusSq)
        //{
        //    IEnumerable<Thing> first = new List<Thing>();
        //    foreach (CollisionIsland island in this._islands)
        //    {
        //        if ((island.owner.position - pos).lengthSq - radiusSq < island.radiusCheckSquared)
        //            first = first.Concat<Thing>(island.things);
        //    }
        //    return first;
        //}

        private bool[] _hasStaticByType = new bool[128];

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public bool HasStaticObjects(int typeId) =>
            typeId == TypeId<Thing>.Id || ((uint)typeId < (uint)_hasStaticByType.Length && _hasStaticByType[typeId]);

        public bool HasStaticObjects(Type key) => HasStaticObjects(TypeIndex.Get(key));

        public int Count => _bigList.Count;

        public void Add(Thing obj)
        {
            _addThings.Add(obj);
            if (!_autoRefresh)
                return;
            RefreshState();
        }

        public void AddRange(ObjectList list)
        {
            foreach (Thing thing in list)
                Add(thing);
        }

        public void Remove(Thing obj)
        {
            _removeThings.Add(obj);
            if (!_autoRefresh)
                return;
            RefreshState();
        }

        public void Clear()
        {
            RealupdateList.Clear();
            _bigList.Clear();
            _addThings.Clear();
            _objectsByType.Clear();
            ClearDynamicSnapshots();
            _staticObjectsByType.Clear();
            Array.Clear(_hasStaticByType, 0, _hasStaticByType.Length);
            _quadTree.Clear();
            _allObjectsByType.Clear();
            Buckets.Clear();
            Array.Clear(_gridsByType, 0, _gridsByType.Length);
            _fluidPuddleGrid = null;
            _materialGrid = null;
            _blockFineGrid = null;
        }

        public bool Contains(Thing obj) => _bigList.Contains(obj);

        public void CleanAddList()
        {
            foreach (Thing removeThing in _removeThings)
                _addThings.Remove(removeThing);
        }

        public static float offset = 4000000.0f;
        public static float cellsize = 100f;
        private Vec2[] GetIdForObjThing(Vec2 Topleft, Vec2 Bottomright)
        {
            int top = (int)((Bottomright.y + offset) / cellsize);
            int left = (int)((Topleft.x + offset) / cellsize);
            int bottom = (int)((Topleft.y + offset) / cellsize);
            int right = (int)((Bottomright.x + offset) / cellsize);
            Vec2[] Chunk = new Vec2[(right - left + 1) * (top - bottom + 1)];
            int N = -1;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    N += 1;
                    Chunk[N] = new Vec2(x, y);
                }
            }
            return Chunk;
        }
        private Vec2[] GetIdForObj(Vec2 Position, float width, float height) // rect
        {
            height = height * 0.5f;
            width = width * 0.5f;
            int top = (int)((Position.y + height + offset) / cellsize);
            int bottom = (int)((Position.y - height + offset) / cellsize);
            int right = (int)((Position.x + width + offset) / cellsize);
            int left = (int)((Position.x - width + offset) / cellsize);
            //if (MostAssigned)
            //{
            //    top = (int)Math.Min(TopLeftMost.y, top);
            //    bottom = (int)Math.Max(BottomRightMost.y, bottom);
            //    right = (int)Math.Min(BottomRightMost.x, right);
            //    left = (int)Math.Max(TopLeftMost.x, left);
            //}
            Vec2[] Chunk = new Vec2[(right - left + 1) * (top - bottom + 1)];
            int N = -1;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    N += 1;
                    Chunk[N] = new Vec2(x, y);
                }
            }
            return Chunk;
        }
        //public bool IsNotInHashSet(Vec2[] values)
        //{
        //    foreach (var value in values)
        //    {
        //        if (usedIds.Contains(value))
        //        {
        //            return false;
        //        }
        //    }
        //    return true;
        //}

        internal struct ThingSlot
        {
            public Thing Item;
        }

        internal struct MaterialThingSlot
        {
            public MaterialThing Item;
        }

        internal sealed class CellList
        {
            public ThingSlot[] Items = new ThingSlot[4];
            public int Count;

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public void Add(Thing item)
            {
                if (Count == Items.Length)
                    Array.Resize(ref Items, Count * 2);
                Items[Count++].Item = item;
            }

            public void RemoveIdentity(Thing item)
            {
                ThingSlot[] items = Items;
                int count = Count;
                // Moving objects are added after static level tiles, so scanning from the tail finds them in
                // a few iterations while preserving exact list order.
                for (int i = count - 1; i >= 0; i--)
                {
                    if (ReferenceEquals(items[i].Item, item))
                    {
                        int last = count - 1;
                        for (int j = i; j < last; j++)
                            items[j].Item = items[j + 1].Item;
                        items[last].Item = null;
                        Count = last;
                        return;
                    }
                }
            }
        }

        internal struct CellListSlot
        {
            public CellList List;
        }

        // Inverted per-type spatial grid: one flat 32x16 cell window (3200x1600 world px, 4 KB) centered on
        // the first registered thing of that type, plus an open-addressed long-keyed overflow table for far
        // cells. Eliminates Dictionary<Vec2, ...> and Dictionary<int, List<Thing>> lookups from every query.
        internal sealed class TypeCellGrid
        {
            public const int Width = 32;
            public const int Height = 16;
            public const int Shift = 5;
            public int OriginX;
            public int OriginY;
            public bool HasOrigin;
            public readonly CellListSlot[] Dense = new CellListSlot[Width * Height];

            private long[] _ovKeys;
            private CellListSlot[] _ovVals;
            private int _ovCount;

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public CellList Get(int x, int y)
            {
                int lx = x - OriginX;
                int ly = y - OriginY;
                if ((uint)lx < Width && (uint)ly < Height)
                    return Dense[(ly << Shift) | lx].List;
                return _ovKeys != null ? FindOverflow(x, y) : null;
            }

            public CellList GetOrCreate(int x, int y)
            {
                if (!HasOrigin)
                {
                    OriginX = x - (Width >> 1);
                    OriginY = y - (Height >> 1);
                    HasOrigin = true;
                }
                int lx = x - OriginX;
                int ly = y - OriginY;
                if ((uint)lx < Width && (uint)ly < Height)
                {
                    int idx = (ly << Shift) | lx;
                    CellList c = Dense[idx].List;
                    if (c == null)
                        Dense[idx].List = c = new CellList();
                    return c;
                }
                return GetOrCreateOverflow(x, y);
            }

            private CellList FindOverflow(int x, int y)
            {
                long key = ((long)x << 32) | (uint)y;
                int mask = _ovKeys.Length - 1;
                int slot = unchecked(x * 73856093 ^ y * 19349663) & mask;
                while (true)
                {
                    CellList c = _ovVals[slot].List;
                    if (c == null)
                        return null;
                    if (_ovKeys[slot] == key)
                        return c;
                    slot = (slot + 1) & mask;
                }
            }

            private CellList GetOrCreateOverflow(int x, int y)
            {
                if (_ovKeys == null)
                {
                    _ovKeys = new long[32];
                    _ovVals = new CellListSlot[32];
                }
                else if ((_ovCount + 1) * 2 > _ovKeys.Length)
                {
                    long[] oldKeys = _ovKeys;
                    CellListSlot[] oldVals = _ovVals;
                    int newLen = oldKeys.Length * 2;
                    int newMask = newLen - 1;
                    _ovKeys = new long[newLen];
                    _ovVals = new CellListSlot[newLen];
                    for (int i = 0; i < oldKeys.Length; i++)
                    {
                        CellList c = oldVals[i].List;
                        if (c == null)
                            continue;
                        long k = oldKeys[i];
                        int ox = (int)(k >> 32);
                        int oy = (int)k;
                        int s = unchecked(ox * 73856093 ^ oy * 19349663) & newMask;
                        while (_ovVals[s].List != null)
                            s = (s + 1) & newMask;
                        _ovKeys[s] = k;
                        _ovVals[s].List = c;
                    }
                }
                long key = ((long)x << 32) | (uint)y;
                int mask = _ovKeys.Length - 1;
                int slot = unchecked(x * 73856093 ^ y * 19349663) & mask;
                while (true)
                {
                    CellList c = _ovVals[slot].List;
                    if (c == null)
                    {
                        c = new CellList();
                        _ovKeys[slot] = key;
                        _ovVals[slot].List = c;
                        _ovCount++;
                        return c;
                    }
                    if (_ovKeys[slot] == key)
                        return c;
                    slot = (slot + 1) & mask;
                }
            }
        }

        internal sealed class FineCellGrid
        {
            private readonly int _width;
            private readonly int _height;
            private readonly int _shift;
            private int _originX;
            private int _originY;
            private bool _hasOrigin;
            private readonly CellListSlot[] _dense;
            private long[] _ovKeys;
            private CellListSlot[] _ovVals;
            private int _ovCount;

            public FineCellGrid(int shift, int height)
            {
                _shift = shift;
                _width = 1 << shift;
                _height = height;
                _dense = new CellListSlot[_width * height];
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public CellList Get(int x, int y)
            {
                int lx = x - _originX;
                int ly = y - _originY;
                if ((uint)lx < (uint)_width && (uint)ly < (uint)_height)
                    return _dense[(ly << _shift) | lx].List;
                return _ovKeys != null ? FindOverflow(x, y) : null;
            }

            public CellList GetOrCreate(int x, int y)
            {
                if (!_hasOrigin)
                {
                    _originX = x - (_width >> 1);
                    _originY = y - (_height >> 1);
                    _hasOrigin = true;
                }
                int lx = x - _originX;
                int ly = y - _originY;
                if ((uint)lx < (uint)_width && (uint)ly < (uint)_height)
                {
                    int idx = (ly << _shift) | lx;
                    CellList c = _dense[idx].List;
                    if (c == null)
                        _dense[idx].List = c = new CellList();
                    return c;
                }
                return GetOrCreateOverflow(x, y);
            }

            private CellList FindOverflow(int x, int y)
            {
                long key = ((long)x << 32) | (uint)y;
                int mask = _ovKeys.Length - 1;
                int slot = unchecked(x * 73856093 ^ y * 19349663) & mask;
                while (true)
                {
                    CellList c = _ovVals[slot].List;
                    if (c == null)
                        return null;
                    if (_ovKeys[slot] == key)
                        return c;
                    slot = (slot + 1) & mask;
                }
            }

            private CellList GetOrCreateOverflow(int x, int y)
            {
                if (_ovKeys == null)
                {
                    _ovKeys = new long[32];
                    _ovVals = new CellListSlot[32];
                }
                else if ((_ovCount + 1) * 2 > _ovKeys.Length)
                {
                    long[] oldKeys = _ovKeys;
                    CellListSlot[] oldVals = _ovVals;
                    int newLen = oldKeys.Length * 2;
                    int newMask = newLen - 1;
                    _ovKeys = new long[newLen];
                    _ovVals = new CellListSlot[newLen];
                    for (int i = 0; i < oldKeys.Length; i++)
                    {
                        CellList c = oldVals[i].List;
                        if (c == null)
                            continue;
                        long k = oldKeys[i];
                        int ox = (int)(k >> 32);
                        int oy = (int)k;
                        int s = unchecked(ox * 73856093 ^ oy * 19349663) & newMask;
                        while (_ovVals[s].List != null)
                            s = (s + 1) & newMask;
                        _ovKeys[s] = k;
                        _ovVals[s].List = c;
                    }
                }
                long key = ((long)x << 32) | (uint)y;
                int mask = _ovKeys.Length - 1;
                int slot = unchecked(x * 73856093 ^ y * 19349663) & mask;
                while (true)
                {
                    CellList c = _ovVals[slot].List;
                    if (c == null)
                    {
                        c = new CellList();
                        _ovKeys[slot] = key;
                        _ovVals[slot].List = c;
                        _ovCount++;
                        return c;
                    }
                    if (_ovKeys[slot] == key)
                        return c;
                    slot = (slot + 1) & mask;
                }
            }
        }

        private TypeCellGrid[] _gridsByType = new TypeCellGrid[128];
        private TypeCellGrid _fluidPuddleGrid;
        private TypeCellGrid _materialGrid;
        private FineCellGrid _blockFineGrid;
        private static int[] _smallFireTypeIds;

        private static int[] GetSmallFireTypeIds()
        {
            if (_smallFireTypeIds == null)
                _smallFireTypeIds = new int[] { TypeId<SmallFire>.Id, TypeId<ITeleport>.Id };
            return _smallFireTypeIds;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal TypeCellGrid GetGrid(int typeId)
        {
            TypeCellGrid[] grids = _gridsByType;
            return (uint)typeId < (uint)grids.Length ? grids[typeId] : null;
        }

        private TypeCellGrid GetOrCreateGrid(int typeId)
        {
            if (typeId >= _gridsByType.Length)
            {
                int newLen = _gridsByType.Length;
                while (newLen <= typeId)
                    newLen *= 2;
                Array.Resize(ref _gridsByType, newLen);
            }
            TypeCellGrid grid = _gridsByType[typeId];
            if (grid == null)
            {
                _gridsByType[typeId] = grid = new TypeCellGrid();
                if (typeId == TypeId<FluidPuddle>.Id)
                    _fluidPuddleGrid = grid;
                else if (typeId == TypeId<MaterialThing>.Id)
                    _materialGrid = grid;
            }
            return grid;
        }

        private void UpdateFineGrids(Thing thing, float tlx, float tly, float brx, float bry, float leniancy)
        {
            if (thing is Block)
            {
                if (!float.IsNaN(tlx) && !float.IsNaN(tly) && !float.IsNaN(brx) && !float.IsNaN(bry))
                {
                    float pad = thing is IDontMove ? 0f : 8f;
                    int bl = (int)(tlx - pad + offset) >> 4;
                    int bt = (int)(tly - pad + offset) >> 4;
                    int br = (int)(brx + pad + offset) >> 4;
                    int bb = (int)(bry + pad + offset) >> 4;
                    if (bl != thing._blockFineL || bt != thing._blockFineT || br != thing._blockFineR || bb != thing._blockFineB)
                    {
                        FineCellGrid bg = _blockFineGrid ?? (_blockFineGrid = new FineCellGrid(7, 64));
                        if (thing._blockFineL != int.MinValue)
                        {
                            for (int x = thing._blockFineL; x <= thing._blockFineR; x++)
                                for (int y = thing._blockFineT; y <= thing._blockFineB; y++)
                                    bg.Get(x, y)?.RemoveIdentity(thing);
                        }
                        for (int x = bl; x <= br; x++)
                            for (int y = bt; y <= bb; y++)
                                bg.GetOrCreate(x, y).Add(thing);
                        thing._blockFineL = bl;
                        thing._blockFineT = bt;
                        thing._blockFineR = br;
                        thing._blockFineB = bb;
                    }
                }
            }
        }

        private void RemoveFineGrids(Thing thing)
        {
            if (thing._blockFineL != int.MinValue)
            {
                FineCellGrid bg = _blockFineGrid;
                if (bg != null)
                {
                    for (int x = thing._blockFineL; x <= thing._blockFineR; x++)
                        for (int y = thing._blockFineT; y <= thing._blockFineB; y++)
                            bg.Get(x, y)?.RemoveIdentity(thing);
                }
                thing._blockFineL = int.MinValue;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal CellList GetCell(int typeId, int x, int y)
        {
            TypeCellGrid grid = GetGrid(typeId);
            return grid != null ? grid.Get(x, y) : null;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal CellList CollisionPointCell(Vec2 point, int typeId)
        {
            TypeCellGrid grid = GetGrid(typeId);
            if (grid == null)
                return null;
            return grid.Get((int)((point.x + offset) / cellsize), (int)((point.y + offset) / cellsize));
        }

        internal Thing CollisionPointFastBlock(float px, float py)
        {
            FineCellGrid grid = _blockFineGrid;
            if (grid == null)
                return null;
            CellList cell = grid.Get((int)(px + offset) >> 4, (int)(py + offset) >> 4);
            if (cell == null)
                return null;
            ThingSlot[] items = cell.Items;
            int count = cell.Count;
            for (int i = 0; i < count; i++)
            {
                Thing thing = items[i].Item;
                if (!thing.removeFromLevel && thing.ContainsPoint(px, py))
                    return thing;
            }
            return null;
        }

        internal FluidPuddle CollisionPointFluidPuddle(float px, float py)
        {
            TypeCellGrid grid = _fluidPuddleGrid;
            if (grid == null)
                return null;
            CellList cell = grid.Get((int)((px + offset) / cellsize), (int)((py + offset) / cellsize));
            if (cell == null)
                return null;
            ThingSlot[] items = cell.Items;
            int count = cell.Count;
            for (int i = 0; i < count; i++)
            {
                Thing thing = items[i].Item;
                if (!thing.removeFromLevel && thing.ContainsPoint(px, py))
                    return System.Runtime.CompilerServices.Unsafe.As<FluidPuddle>(thing);
            }
            return null;
        }

        public IEnumerable<Thing> GetThings(Vec2 Position, float width, float height, Type t)
        {
            if (float.IsNaN(width) || float.IsNaN(height))
            {
                yield break;
            }
            TypeCellGrid grid = GetGrid(TypeIndex.Get(t));
            if (grid == null)
                yield break;
            Vec2[] ids = GetIdForObj(Position, width, height);
            if (ids.Length == 1)
            {
                CellList outputthings = grid.Get((int)ids[0].x, (int)ids[0].y);
                if (outputthings != null)
                {
                    for (int i = 0; i < outputthings.Count; i++)
                        yield return outputthings.Items[i].Item;
                }
            }
            else
            {
                if (_queryIds > Int32.MaxValue - 1)
                    _queryIds = 0;
                int queryId = _queryIds++;
                for (int i = 0; i < ids.Length; i++)
                {
                    Vec2 bucket = ids[i];
                    CellList outputthings = grid.Get((int)bucket.x, (int)bucket.y);
                    if (outputthings != null)
                    {
                        for (int j = 0; j < outputthings.Count; j++)
                        {
                            Thing item = outputthings.Items[j].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                yield return item;
                            }
                        }
                    }
                }
            }
        }
        private int _queryIds = 0;

        public void GetThingsInto(Vec2 Position, float width, float height, Type t, List<Thing> into) =>
            GetThingsInto(Position, width, height, TypeIndex.Get(t), into);

        // GetThings(Position, width, height, t) written into a list: the same things in the same order.
        public void GetThingsInto(Vec2 Position, float width, float height, int typeId, List<Thing> into)
        {
            if (float.IsNaN(width) || float.IsNaN(height))
                return;
            TypeCellGrid grid = GetGrid(typeId);
            if (grid == null)
                return;
            height = height * 0.5f;
            width = width * 0.5f;
            int top = (int)((Position.y + height + offset) / cellsize);
            int bottom = (int)((Position.y - height + offset) / cellsize);
            int right = (int)((Position.x + width + offset) / cellsize);
            int left = (int)((Position.x - width + offset) / cellsize);
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, bottom);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                        into.Add(items[i].Item);
                }
                return;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                into.Add(item);
                            }
                        }
                    }
                }
            }
        }

        public Thing CollisionLineFirst(Vec2 p1, Vec2 p2, Type t) =>
            CollisionLineFirst(p1, p2, TypeIndex.Get(t));

        // The first thing GetThings(p1, p2, t) (the line cells) would yield that is still in the level and
        // touches the segment (Level.CollisionLine), without the iterator and the cell array.
        public Thing CollisionLineFirst(Vec2 p1, Vec2 p2, int typeId)
        {
            TypeCellGrid grid = GetGrid(typeId);
            if (grid == null)
                return null;
            int y0 = (int)((p2.y + offset) / cellsize);
            int y1 = (int)((p1.y + offset) / cellsize);
            int x0 = (int)((p2.x + offset) / cellsize);
            int x1 = (int)((p1.x + offset) / cellsize);
            int top = y1 < y0 ? y1 : y0;
            int bottom = y0 < y1 ? y1 : y0;
            int left = x1 < x0 ? x1 : x0;
            int right = x0 < x1 ? x1 : x0;
            if (LineLeniancy != 0)
            {
                top -= LineLeniancy;
                bottom += LineLeniancy;
                left -= LineLeniancy;
                right += LineLeniancy;
            }
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, top);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Thing item = items[i].Item;
                        if (!item.removeFromLevel && Collision.Line(p1, p2, item))
                            return item;
                    }
                }
                return null;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                if (!item.removeFromLevel && Collision.Line(p1, p2, item))
                                    return item;
                            }
                        }
                    }
                }
            }
            return null;
        }

        public void CollisionLineAllInto(Vec2 p1, Vec2 p2, int typeId, List<object> into)
        {
            TypeCellGrid grid = GetGrid(typeId);
            if (grid == null)
                return;
            int y0 = (int)((p2.y + offset) / cellsize);
            int y1 = (int)((p1.y + offset) / cellsize);
            int x0 = (int)((p2.x + offset) / cellsize);
            int x1 = (int)((p1.x + offset) / cellsize);
            int top = y1 < y0 ? y1 : y0;
            int bottom = y0 < y1 ? y1 : y0;
            int left = x1 < x0 ? x1 : x0;
            int right = x0 < x1 ? x1 : x0;
            if (LineLeniancy != 0)
            {
                top -= LineLeniancy;
                bottom += LineLeniancy;
                left -= LineLeniancy;
                right += LineLeniancy;
            }
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, top);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Thing item = items[i].Item;
                        if (!item.removeFromLevel && Collision.Line(p1, p2, item))
                            into.Add(item);
                    }
                }
                return;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                if (!item.removeFromLevel && Collision.Line(p1, p2, item))
                                    into.Add(item);
                            }
                        }
                    }
                }
            }
        }

        internal void WakeRectPhysicsObjects(Vec2 p1, Vec2 p2)
        {
            TypeCellGrid grid = GetGrid(TypeId<PhysicsObject>.Id);
            if (grid == null)
                return;
            float p1x = p1.x, p1y = p1.y, p2x = p2.x, p2y = p2.y;
            float minX = p1x < p2x ? p1x : p2x;
            float maxX = p1x < p2x ? p2x : p1x;
            float minY = p1y < p2y ? p1y : p2y;
            float maxY = p1y < p2y ? p2y : p1y;
            if (float.IsNaN(minX) || float.IsNaN(maxX) || float.IsNaN(minY) || float.IsNaN(maxY))
                return;
            int left = (int)((minX - 16f + offset) / cellsize);
            int right = (int)((maxX + 16f + offset) / cellsize);
            int bottom = (int)((minY - 16f + offset) / cellsize);
            int top = (int)((maxY + 16f + offset) / cellsize);
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, bottom);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        PhysicsObject po = System.Runtime.CompilerServices.Unsafe.As<PhysicsObject>(items[i].Item);
                        if (po.sleeping && !po.removeFromLevel && po.OverlapsRect(p1x, p1y, p2x, p2y))
                            po.sleeping = false;
                    }
                }
                return;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                PhysicsObject po = System.Runtime.CompilerServices.Unsafe.As<PhysicsObject>(item);
                                if (po.sleeping && !po.removeFromLevel && po.OverlapsRect(p1x, p1y, p2x, p2y))
                                    po.sleeping = false;
                            }
                        }
                    }
                }
            }
        }

        internal void WakeLinePhysicsObjects(Vec2 p1, Vec2 p2)
        {
            TypeCellGrid grid = GetGrid(TypeId<PhysicsObject>.Id);
            if (grid == null)
                return;
            int y0 = (int)((p2.y + offset) / cellsize);
            int y1 = (int)((p1.y + offset) / cellsize);
            int x0 = (int)((p2.x + offset) / cellsize);
            int x1 = (int)((p1.x + offset) / cellsize);
            int top = y1 < y0 ? y1 : y0;
            int bottom = y0 < y1 ? y1 : y0;
            int left = x1 < x0 ? x1 : x0;
            int right = x0 < x1 ? x1 : x0;
            if (LineLeniancy != 0)
            {
                top -= LineLeniancy;
                bottom += LineLeniancy;
                left -= LineLeniancy;
                right += LineLeniancy;
            }
            bool horizontal = p1.y == p2.y;
            float hMinX = p1.x <= p2.x ? p1.x : p2.x;
            float hMaxX = p1.x <= p2.x ? p2.x : p1.x;
            float hY = p1.y;
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, top);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        PhysicsObject po = System.Runtime.CompilerServices.Unsafe.As<PhysicsObject>(items[i].Item);
                        if (po.sleeping && !po.removeFromLevel && (horizontal ? po.OverlapsHLine(hMinX, hMaxX, hY) : Collision.Line(p1, p2, po)))
                            po.sleeping = false;
                    }
                }
                return;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                PhysicsObject po = System.Runtime.CompilerServices.Unsafe.As<PhysicsObject>(item);
                                if (po.sleeping && !po.removeFromLevel && (horizontal ? po.OverlapsHLine(hMinX, hMaxX, hY) : Collision.Line(p1, p2, po)))
                                    po.sleeping = false;
                            }
                        }
                    }
                }
            }
        }

        public IEnumerable<Thing> GetThings(Vec2 p1, Vec2 p2, Type t) //Line
        {
            TypeCellGrid grid = GetGrid(TypeIndex.Get(t));
            if (grid == null)
                yield break;
            Vec2[] ids = GetIdForLine(p1, p2);
            if (ids.Length == 1)
            {
                CellList outputthings = grid.Get((int)ids[0].x, (int)ids[0].y);
                if (outputthings != null)
                {
                    for (int i = 0; i < outputthings.Count; i++)
                        yield return outputthings.Items[i].Item;
                }
            }
            else
            {
                if (_queryIds > Int32.MaxValue - 1)
                    _queryIds = 0;
                int queryId = _queryIds++;
                for (int i = 0; i < ids.Length; i++)
                {
                    Vec2 bucket = ids[i];
                    CellList outputthings = grid.Get((int)bucket.x, (int)bucket.y);
                    if (outputthings != null)
                    {
                        for (int j = 0; j < outputthings.Count; j++)
                        {
                            Thing item = outputthings.Items[j].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                yield return item;
                            }
                        }
                    }
                }
            }
        }
        // Cell coordinates are whole numbers. Vec2's own hash (x.GetHashCode() + y.GetHashCode()) puts every
        // cell of a diagonal into the same hash bucket, so lookups walked long chains.
        private sealed class CellComparer : IEqualityComparer<Vec2>
        {
            public bool Equals(Vec2 a, Vec2 b) => a.x == b.x && a.y == b.y;

            public int GetHashCode(Vec2 cell) => unchecked((int)cell.x * 73856093 ^ (int)cell.y * 19349663);
        }

        public Dictionary<Vec2, Dictionary<int, List<Thing>>> Buckets = new Dictionary<Vec2, Dictionary<int, List<Thing>>>(new CellComparer());
        
        public static float Leniancy = 9f;
        public static int LineLeniancy = 0;
        private static bool IsNonCollidingParticle(Thing thing) =>
            thing is Ember || thing is WaterSplash || thing is TinyBubble || thing is SmallSmoke || thing is Spark || thing is WoodDebris || thing is JetpackSmoke || thing is Feather;

        public void UpdateObject(Thing thing)  //float size = Math.Max(Math.Max(thing.right - thing.left, thing.bottom - thing.top), 16);
        {

            float leniancy = Leniancy;

            //Currently 'AutoBlock' and 'BlockGroup' have an overrideLeniancy of 22
            //It makes a clip in space05 behave like it does in vanilla, they used to have a leniancy of 0 so i hope stuff doesn't break
            //-Lucky 26/4/2025
            if (thing.overrideLeniancy != -1) leniancy = thing.overrideLeniancy;

            Vec2 rawTL = thing.topLeft;
            Vec2 rawBR = thing.bottomRight;
            UpdateFineGrids(thing, rawTL.x, rawTL.y, rawBR.x, rawBR.y, leniancy);

            Vec2 topLeft = rawTL - new Vec2(leniancy), bottomRight = rawBR + new Vec2(leniancy);
            // Nearly every call finds the thing in the cells it already occupies. The cell list of a box is
            // a grid walked column by column, so its length, first and last cell identify it: compare those
            // before building a new list.
            int top = (int)((bottomRight.y + offset) / cellsize);
            int left = (int)((topLeft.x + offset) / cellsize);
            int bottom = (int)((topLeft.y + offset) / cellsize);
            int right = (int)((bottomRight.x + offset) / cellsize);
            int count = (right - left + 1) * (top - bottom + 1);
            Vec2[] current = thing.Buckets;
            if (count > 0 && right >= left && current.Length == count && current[0].x == left && current[0].y == bottom
                && current[count - 1].x == right && current[count - 1].y == top)
            {
                return;
            }
            Vec2[] buckets = GetIdForObjThing(topLeft, bottomRight);
            if (current.Length == buckets.Length)
            {
                bool same = true;
                for (int i = 0; i < current.Length; i++)
                {
                    if (current[i].x != buckets[i].x || current[i].y != buckets[i].y)
                    {
                        same = false;
                        break;
                    }
                }
                if (same)
                    return;
            }
            if (!IsNonCollidingParticle(thing))
            {
                int[] typeIds = thing is SmallFire ? GetSmallFireTypeIds() : GetBaseTypeIdsWithThing(thing.GetType());
                for (int ti = 0; ti < typeIds.Length; ti++)
                {
                    TypeCellGrid grid = GetOrCreateGrid(typeIds[ti]);
                    for (int ci = 0; ci < current.Length; ci++)
                    {
                        CellList cell = grid.Get((int)current[ci].x, (int)current[ci].y);
                        cell?.RemoveIdentity(thing);
                    }
                    for (int ci = 0; ci < buckets.Length; ci++)
                    {
                        grid.GetOrCreate((int)buckets[ci].x, (int)buckets[ci].y).Add(thing);
                    }
                }
            }
            thing.Buckets = buckets;
        }

        // Dense TypeIndex IDs of a type's base types (Editor.AllBaseTypes) plus typeof(Thing), computed once per type.
        private static readonly Dictionary<Type, int[]> BaseTypeIdsWithThing = new Dictionary<Type, int[]>();
        private static readonly Dictionary<Type, int[]> BaseTypeIdsOnly = new Dictionary<Type, int[]>();
        private static Dictionary<Type, List<Type>> _baseTypeKeysSource;

        private static int[] GetBaseTypeIdsWithThing(Type type)
        {
            if (_baseTypeKeysSource != Editor.AllBaseTypes)
            {
                BaseTypeIdsWithThing.Clear();
                BaseTypeIdsOnly.Clear();
                _baseTypeKeysSource = Editor.AllBaseTypes;
            }
            if (!BaseTypeIdsWithThing.TryGetValue(type, out int[] ids))
            {
                List<Type> baseTypes = Editor.AllBaseTypes[type];
                int thingId = TypeId<Thing>.Id;
                bool hasThing = false;
                int[] onlyIds = new int[baseTypes.Count];
                for (int i = 0; i < baseTypes.Count; i++)
                {
                    int id = TypeIndex.Get(baseTypes[i]);
                    onlyIds[i] = id;
                    if (id == thingId)
                        hasThing = true;
                }
                BaseTypeIdsOnly[type] = onlyIds;
                if (hasThing)
                    ids = onlyIds;
                else
                {
                    ids = new int[onlyIds.Length + 1];
                    Array.Copy(onlyIds, ids, onlyIds.Length);
                    ids[onlyIds.Length] = thingId;
                }
                BaseTypeIdsWithThing[type] = ids;
            }
            return ids;
        }

        private static int[] GetBaseTypeIdsOnly(Type type)
        {
            if (_baseTypeKeysSource != Editor.AllBaseTypes || !BaseTypeIdsOnly.TryGetValue(type, out int[] ids))
            {
                GetBaseTypeIdsWithThing(type);
                ids = BaseTypeIdsOnly[type];
            }
            return ids;
        }

        public void RegisterObject(Thing thing)
        {
            if (thing is Fluid)
                return;

            Vec2 rawTL = thing.topLeft;
            Vec2 rawBR = thing.bottomRight;
            Vec2[] buckets = GetIdForObjThing(rawTL, rawBR);
            thing.Buckets = buckets;
            thing.oldposition = thing.position;
            if (IsNonCollidingParticle(thing))
                return;
            float leniancy = thing.overrideLeniancy != -1 ? thing.overrideLeniancy : Leniancy;
            UpdateFineGrids(thing, rawTL.x, rawTL.y, rawBR.x, rawBR.y, leniancy);
            int[] typeIds = thing is SmallFire ? GetSmallFireTypeIds() : GetBaseTypeIdsWithThing(thing.GetType());
            for (int ti = 0; ti < typeIds.Length; ti++)
            {
                TypeCellGrid grid = GetOrCreateGrid(typeIds[ti]);
                for (int ci = 0; ci < buckets.Length; ci++)
                {
                    grid.GetOrCreate((int)buckets[ci].x, (int)buckets[ci].y).Add(thing);
                }
            }
        }
        // HashSet<int> objects;
        public IEnumerable<Thing> GetNearby(Thing thing, Type t)
        {
            return GetThings(thing.position, thing.right - thing.left, thing.bottom - thing.top, t);
        }
        // CollisionRectAll for a caller that consumes everything at once: the same things in the same
        // order, written into a list instead of coming through an iterator and a temporary cell array.
        // Only the things still in the level that overlap p1..p2 are kept (Level.CollisionRectAllDan's
        // test, done during the walk).
        // The first thing CollisionRectAll(p1, p2, t) would yield that is still in the level, is not ignore
        // and overlaps p1..p2 (Level.CollisionRect), without the iterator and the cell array.
        public Thing CollisionRectFirst(Vec2 p1, Vec2 p2, Type t, Thing ignore) =>
            CollisionRectFirst(p1, p2, TypeIndex.Get(t), ignore);

        public Thing CollisionRectFirst(Vec2 p1, Vec2 p2, int typeId, Thing ignore)
        {
            TypeCellGrid grid = GetGrid(typeId);
            if (grid == null)
                return null;
            float minX = p1.x < p2.x ? p1.x : p2.x;
            float maxX = p1.x < p2.x ? p2.x : p1.x;
            float minY = p1.y < p2.y ? p1.y : p2.y;
            float maxY = p1.y < p2.y ? p2.y : p1.y;
            if (float.IsNaN(minX) || float.IsNaN(maxX) || float.IsNaN(minY) || float.IsNaN(maxY))
                return null;
            int left = (int)((minX - 16f + offset) / cellsize);
            int right = (int)((maxX + 16f + offset) / cellsize);
            int bottom = (int)((minY - 16f + offset) / cellsize);
            int top = (int)((maxY + 16f + offset) / cellsize);
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, bottom);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Thing item = items[i].Item;
                        if (!item.removeFromLevel && item != ignore && item.OverlapsRect(p1, p2))
                            return item;
                    }
                }
                return null;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                if (!item.removeFromLevel && item != ignore && item.OverlapsRect(p1, p2))
                                    return item;
                            }
                        }
                    }
                }
            }
            return null;
        }

        // Non-generic MaterialThing rect query writing into a struct-wrapped slot array: eliminates Mono's
        // virt_stelemref_class_small_idepth (and its dmb ish barrier), castclass_with_cache, and rgctx
        // overhead from the hot PhysicsObject.UpdatePhysics() sweeps.
        internal void CollisionRectAllMaterial(Vec2 p1, Vec2 p2, MaterialThing ignore, ref MaterialThingSlot[] into, out int outCount)
        {
            outCount = 0;
            TypeCellGrid grid = _materialGrid;
            if (grid == null)
                return;
            float p1x = p1.x, p1y = p1.y, p2x = p2.x, p2y = p2.y;
            float minX = p1x < p2x ? p1x : p2x;
            float maxX = p1x < p2x ? p2x : p1x;
            float minY = p1y < p2y ? p1y : p2y;
            float maxY = p1y < p2y ? p2y : p1y;
            if (float.IsNaN(minX) || float.IsNaN(maxX) || float.IsNaN(minY) || float.IsNaN(maxY))
                return;
            int left = (int)((minX - 16f + offset) / cellsize);
            int right = (int)((maxX + 16f + offset) / cellsize);
            int bottom = (int)((minY - 16f + offset) / cellsize);
            int top = (int)((maxY + 16f + offset) / cellsize);
            MaterialThingSlot[] dst = into;
            int written = 0;
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, bottom);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Thing item = items[i].Item;
                        if (!ReferenceEquals(item, ignore) && !item.removeFromLevel && item.OverlapsRect(p1x, p1y, p2x, p2y))
                        {
                            if (dst == null || written == dst.Length)
                            {
                                Array.Resize(ref dst, dst == null ? 16 : dst.Length * 2);
                                into = dst;
                            }
                            dst[written++].Item = System.Runtime.CompilerServices.Unsafe.As<MaterialThing>(item);
                        }
                    }
                }
                outCount = written;
                return;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                if (!ReferenceEquals(item, ignore) && !item.removeFromLevel && item.OverlapsRect(p1x, p1y, p2x, p2y))
                                {
                                    if (dst == null || written == dst.Length)
                                    {
                                        Array.Resize(ref dst, dst == null ? 16 : dst.Length * 2);
                                        into = dst;
                                    }
                                    dst[written++].Item = System.Runtime.CompilerServices.Unsafe.As<MaterialThing>(item);
                                }
                            }
                        }
                    }
                }
            }
            outCount = written;
        }

        internal void CollisionCircleAllMaterial(Vec2 center, float radius, ref MaterialThingSlot[] into, out int outCount)
        {
            outCount = 0;
            if (float.IsNaN(radius))
                return;
            TypeCellGrid grid = _materialGrid;
            if (grid == null)
                return;
            int top = (int)((center.y + radius + offset) / cellsize);
            int bottom = (int)((center.y - radius + offset) / cellsize);
            int right = (int)((center.x + radius + offset) / cellsize);
            int left = (int)((center.x - radius + offset) / cellsize);
            MaterialThingSlot[] dst = into;
            int written = 0;
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, bottom);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Thing item = items[i].Item;
                        if (!item.removeFromLevel && Collision.Circle(center, radius, item))
                        {
                            if (dst == null || written == dst.Length)
                            {
                                Array.Resize(ref dst, dst == null ? 16 : dst.Length * 2);
                                into = dst;
                            }
                            dst[written++].Item = System.Runtime.CompilerServices.Unsafe.As<MaterialThing>(item);
                        }
                    }
                }
                outCount = written;
                return;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                if (!item.removeFromLevel && Collision.Circle(center, radius, item))
                                {
                                    if (dst == null || written == dst.Length)
                                    {
                                        Array.Resize(ref dst, dst == null ? 16 : dst.Length * 2);
                                        into = dst;
                                    }
                                    dst[written++].Item = System.Runtime.CompilerServices.Unsafe.As<MaterialThing>(item);
                                }
                            }
                        }
                    }
                }
            }
            outCount = written;
        }

        public void CollisionRectAll(Vec2 p1, Vec2 p2, Type t, List<Thing> into) =>
            CollisionRectAll(p1, p2, TypeIndex.Get(t), into);

        public void CollisionRectAll<T>(Vec2 p1, Vec2 p2, int typeId, List<T> into)
        {
            TypeCellGrid grid = GetGrid(typeId);
            if (grid == null)
                return;
            float minX = p1.x < p2.x ? p1.x : p2.x;
            float maxX = p1.x < p2.x ? p2.x : p1.x;
            float minY = p1.y < p2.y ? p1.y : p2.y;
            float maxY = p1.y < p2.y ? p2.y : p1.y;
            if (float.IsNaN(minX) || float.IsNaN(maxX) || float.IsNaN(minY) || float.IsNaN(maxY))
                return;
            int left = (int)((minX - 16f + offset) / cellsize);
            int right = (int)((maxX + 16f + offset) / cellsize);
            int bottom = (int)((minY - 16f + offset) / cellsize);
            int top = (int)((maxY + 16f + offset) / cellsize);
            if (left == right && top == bottom)
            {
                CellList cellThings = grid.Get(left, bottom);
                if (cellThings != null)
                {
                    ThingSlot[] items = cellThings.Items;
                    int count = cellThings.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Thing item = items[i].Item;
                        if (!item.removeFromLevel && item.OverlapsRect(p1, p2))
                            into.Add((T)(object)item);
                    }
                }
                return;
            }
            if (_queryIds > Int32.MaxValue - 1)
                _queryIds = 0;
            int queryId = _queryIds++;
            for (int x = left; x <= right; x++)
            {
                for (int y = bottom; y <= top; y++)
                {
                    CellList cellThings = grid.Get(x, y);
                    if (cellThings != null)
                    {
                        ThingSlot[] items = cellThings.Items;
                        int count = cellThings.Count;
                        for (int i = 0; i < count; i++)
                        {
                            Thing item = items[i].Item;
                            if (item._queryId != queryId)
                            {
                                item._queryId = queryId;
                                if (!item.removeFromLevel && item.OverlapsRect(p1, p2))
                                    into.Add((T)(object)item);
                            }
                        }
                    }
                }
            }
        }

        public IEnumerable<Thing> CollisionRectAll(Vec2 p1, Vec2 p2, Type t)
        {
            float Width = p1.x - p2.x;
            float Height = p1.y - p2.y;
            Width = Width > 0 ? Width : -Width;
            Height = Height > 0 ? Height : -Height;
            Width += cellsize * 2;
            Height += cellsize * 2;
            Vec2 position = new Vec2(p1.x + (Width / 2), p1.y + (Height / 2));
            return GetThings(position, Width, Height, t);
        }
        public IEnumerable<Thing> CollisionLineAll(Vec2 p1, Vec2 p2, Type t)
        {
            return GetThings(p1, p2, t);
        }

        public Vec2[] GetIdForLine(Vec2 p1, Vec2 p2)
        {
            int y0 = (int)((p2.y + offset) / cellsize);
            int y1 = (int)((p1.y + offset) / cellsize);
            int x0 = (int)((p2.x + offset) / cellsize);
            int x1 = (int)((p1.x + offset) / cellsize);
            int top = y1 < y0 ? y1 : y0;
            int bottom = y0 < y1 ? y1 : y0;
            int left = x1 < x0 ? x1 : x0;
            int right = x0 < x1 ? x1 : x0;
            if (LineLeniancy != 0)
            {
                top -= LineLeniancy;
                bottom += LineLeniancy;
                left -= LineLeniancy;
                right += LineLeniancy;
            }


            Vec2[] Chunks = new Vec2[(right - left + 1) * (bottom - top + 1)];
            int N = -1;
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    N += 1;
                    Chunks[N] = new Vec2(x, y);
                }
            }
            return Chunks;
        }
        public IEnumerable<Thing> CollisionCircleAll(Vec2 position, float radius, Type t)
        {
            return GetThings(position, radius * 2, radius * 2, t);
        }
        private static readonly List<Thing> EmptyThingList = new List<Thing>(0);

        public ICollection<Thing> CollisionPointAll(Vec2 point, Type t)
        {
            CellList cell = CollisionPointCell(point, TypeIndex.Get(t));
            if (cell == null || cell.Count == 0)
                return EmptyThingList;
            List<Thing> result = new List<Thing>(cell.Count);
            for (int i = 0; i < cell.Count; i++)
                result.Add(cell.Items[i].Item);
            return result;
        }
        public List<Thing> CollisionPointAllFast(Vec2 point, Type t)
        {
            CellList cell = CollisionPointCell(point, TypeIndex.Get(t));
            if (cell == null || cell.Count == 0)
                return EmptyThingList;
            List<Thing> result = new List<Thing>(cell.Count);
            for (int i = 0; i < cell.Count; i++)
                result.Add(cell.Items[i].Item);
            return result;
        }
        public void RemoveDan(Thing thing)
        {
            RemoveFineGrids(thing);
            Vec2[] buckets = thing.Buckets;
            if (buckets.Length > 0)
            {
                if (!IsNonCollidingParticle(thing))
                {
                    int[] typeIds = thing is SmallFire ? GetSmallFireTypeIds() : GetBaseTypeIdsWithThing(thing.GetType());
                    for (int ti = 0; ti < typeIds.Length; ti++)
                    {
                        TypeCellGrid grid = GetGrid(typeIds[ti]);
                        if (grid == null)
                            continue;
                        for (int ci = 0; ci < buckets.Length; ci++)
                        {
                            CellList cell = grid.Get((int)buckets[ci].x, (int)buckets[ci].y);
                            cell?.RemoveIdentity(thing);
                        }
                    }
                }
                thing.Buckets = Array.Empty<Vec2>();
            }
        }
        private void RemoveUpdateList(Thing removeThing)
        {
            if (!removeThing.shouldbeinupdateloop) //|| removeThing is Block || removeThing is AutoPlatform || removeThing is Nubber || WindowFrame)
                return;
            RealupdateList.Remove(removeThing);
        }
        private void AddUpdateList(Thing removeThing)
        {
            if (!removeThing.shouldbeinupdateloop && ModLoader.ShouldOptimizations) //|removeThing is Block || removeThing is AutoPlatform || removeThing is Nubber)
                return;
            RealupdateList.Add(removeThing);
        }
        public void RefreshState()
        {
            foreach (Thing removeThing in _removeThings)
            {
                removeThing.level = null;
                if (removeThing is IDontMove && _useTree)
                {
                    removeItem(_staticObjectsByType, removeThing);
                    _quadTree.Remove(removeThing);
                }
                else
                    removeItem(_objectsByType, removeThing);
                RemoveUpdateList(removeThing);
                RemoveDan(removeThing);
                if (_bigList.Remove(removeThing))
                    InvalidateDynamicSnapshot(TypeId<Thing>.Id);
                objectsDirty = true;
            }
            _removeThings.Clear();
            foreach (Thing addThing in _addThings)
            {
                AddUpdateList(addThing);
                if (!_bigList.Contains(addThing))
                {
                    RegisterObject(addThing);
                    _bigList.Add(addThing);
                    InvalidateDynamicSnapshot(TypeId<Thing>.Id);
                }
                addThing.level = Level.current;
                if (addThing is IDontMove && _useTree)
                {
                    addItem(_staticObjectsByType, addThing);
                    _quadTree.Add(addThing);
                }
                else
                    addItem(_objectsByType, addThing);
                objectsDirty = true;
            }
            _addThings.Clear();
        }

        private void addItem(MultiMap<Type, Thing, HashSet<Thing>> list, Thing obj)
        {
            Type objType = obj.GetType();
            List<Type> baseTypes = Editor.AllBaseTypes[objType];
            bool isDynamic = list == _objectsByType;
            int[] baseIds = GetBaseTypeIdsOnly(objType);
            for (int i = 0; i < baseTypes.Count; i++)
            {
                Type key = baseTypes[i];
                list.Add(key, obj);
                _allObjectsByType.Add(key, obj);
                int id = baseIds[i];
                if (isDynamic)
                    InvalidateDynamicSnapshot(id);
                else
                {
                    if (id >= _hasStaticByType.Length)
                    {
                        int newLen = _hasStaticByType.Length;
                        while (newLen <= id)
                            newLen *= 2;
                        Array.Resize(ref _hasStaticByType, newLen);
                    }
                    _hasStaticByType[id] = true;
                }
            }
        }

        private void removeItem(MultiMap<Type, Thing, HashSet<Thing>> list, Thing obj)
        {
            Type objType = obj.GetType();
            List<Type> baseTypes = Editor.AllBaseTypes[objType];
            bool isDynamic = list == _objectsByType;
            int[] baseIds = GetBaseTypeIdsOnly(objType);
            for (int i = 0; i < baseTypes.Count; i++)
            {
                Type key = baseTypes[i];
                list.Remove(key, obj);
                _allObjectsByType.Remove(key, obj);
                int id = baseIds[i];
                if (isDynamic)
                    InvalidateDynamicSnapshot(id);
                else if ((uint)id < (uint)_hasStaticByType.Length)
                    _hasStaticByType[id] = _staticObjectsByType.ContainsKey(key);
            }
        }

        public IEnumerator<Thing> GetEnumerator() => _bigList.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => _bigList.GetEnumerator();

        public void Draw()
        {
            if (!DevConsole.showIslands)
                return;
            int num = 0;
            foreach (CollisionIsland island in _islands)
            {
                Graphics.DrawCircle(island.owner.position, island.radiusCheck, Color.Red * 0.7f, depth: ((Depth)0.9f), iterations: 64);
                Graphics.DrawCircle(island.owner.position, island.radius, Color.Blue * 0.3f, depth: ((Depth)0.9f), iterations: 64);
                Graphics.DrawString(Convert.ToString(num), island.owner.position, Color.Red, (Depth)1f);
                foreach (Thing thing in island.things)
                {
                    if (thing != island.owner)
                        Graphics.DrawString(Convert.ToString(num), thing.position, Color.White, (Depth)1f);
                }
                ++num;
            }
        }
    }
}
