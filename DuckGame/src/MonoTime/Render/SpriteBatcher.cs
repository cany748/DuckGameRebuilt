using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace DuckGame
{
    /// <summary>
    /// This class handles the queueing of batch items into the GPU by creating the triangle tesselations
    /// that are used to draw the sprite textures. This class supports int.MaxValue number of sprites to be
    /// batched and will process them into short.MaxValue groups (strided by 6 for the number of vertices
    /// sent to the GPU).
    /// </summary>
    internal class MTSpriteBatcher
    {
        /// <summary>
        /// Initialization size for the batch item list and queue.
        /// </summary>
       // private const int InitialBatchSize = 256;
        /// <summary>
        /// The maximum number of batch items that can be processed per iteration
        /// </summary>
        //private const int MaxBatchSize = 5461;
        /// <summary>
        /// Initialization size for the vertex array, in batch units.
        /// </summary>
        //private const int InitialVertexArraySize = 256;
        /// <summary>The list of batch items to process.</summary>
        private readonly List<MTSpriteBatchItem> _batchItemList;
        private readonly List<MTSimpleSpriteBatchItem> _simpleBatchItemList;
        private readonly List<GeometryItem> _geometryBatch;
        private readonly List<GeometryItemTexture> _geometryBatchTextured;
        /// <summary>
        /// The available MTSpriteBatchItem queue so that we reuse these objects when we can.
        /// </summary>
        private readonly Queue<MTSpriteBatchItem> _freeBatchItemQueue;
        private readonly Queue<MTSimpleSpriteBatchItem> _freeSimpleBatchItemQueue;
        private readonly Queue<GeometryItem> _freeGeometryBatch;
        private readonly Queue<GeometryItemTexture> _freeGeometryBatchTextured;
        /// <summary>The target graphics device.</summary>
        private readonly GraphicsDevice _device;
        /// <summary>
        /// Vertex index array. The values in this array never change.
        /// </summary>
        private short[] _index;
        private short[] _simpleIndex;
        private short[] _geometryIndex;
        private short[] _texturedGeometryIndex;
        private VertexPositionColorTexture[] _vertexArray;
        private VertexPositionColor[] _simpleVertexArray;
        private VertexPositionColor[] _geometryVertexArray;
        private VertexPositionColorTexture[] _geometryVertexArrayTextured;
        private MTSpriteBatch _batch;
        //public static List<MTSpriteBatcher> mTSpriteBatchers = new List<MTSpriteBatcher>();
        private Comparison<MTSpriteBatchItem> CompareTexture = new Comparison<MTSpriteBatchItem>(CompareTextureFunc);
        private static Comparison<MTSpriteBatchItem> CompareDepth = new Comparison<MTSpriteBatchItem>(CompareDepthFunc);
        private static Comparison<MTSimpleSpriteBatchItem> CompareSimpleDepth = new Comparison<MTSimpleSpriteBatchItem>(CompareSimpleDepthFunc);
        private static Comparison<GeometryItem> CompareGeometryDepth = new Comparison<GeometryItem>(CompareGeometryDepthFunc);
        private static Comparison<GeometryItemTexture> CompareTexturedGeometryDepth = new Comparison<GeometryItemTexture>(CompareTexturedGeometryDepthFunc);
        private static Comparison<MTSpriteBatchItem> CompareReverseDepth = new Comparison<MTSpriteBatchItem>(CompareReverseDepthFunc);
        private static Comparison<MTSimpleSpriteBatchItem> CompareSimpleReverseDepth = new Comparison<MTSimpleSpriteBatchItem>(CompareSimpleReverseDepthFunc);
        private static Comparison<GeometryItem> CompareGeometryReverseDepth = new Comparison<GeometryItem>(CompareGeometryReverseDepthFunc);
        private static Comparison<GeometryItemTexture> CompareTexturedGeometryReverseDepth = new Comparison<GeometryItemTexture>(CompareTexturedGeometryReverseDepthFunc);
        public MTSpriteBatcher(GraphicsDevice device, MTSpriteBatch batch)
        {
            _device = device;
            _batch = batch;
            _batchItemList = new List<MTSpriteBatchItem>(256);
            //_freeBatchItemQueue = new Queue<MTSpriteBatchItem>(256);
            _simpleBatchItemList = new List<MTSimpleSpriteBatchItem>(256);
            _freeSimpleBatchItemQueue = new Queue<MTSimpleSpriteBatchItem>(256);
            _geometryBatch = new List<GeometryItem>(1);
            _freeGeometryBatch = new Queue<GeometryItem>(1);
            _geometryBatchTextured = new List<GeometryItemTexture>(1);
            _freeGeometryBatchTextured = new Queue<GeometryItemTexture>(1);
            EnsureArrayCapacity(256);
            EnsureSimpleArrayCapacity(256);
            EnsureGeometryArrayCapacity(256);
            EnsureTexturedGeometryArrayCapacity(256);
            //InitializePool(400);SPItemPool Needs Additional testing 
            //mTSpriteBatchers.Add(this);
        }
        //SPItemPool Needs Additional testing
        //public void InitializePool(int initialSize = 100)
        //{
        //    for (int i = 0; i < initialSize; i++)
        //    {
        //        MTSpriteBatchItem item = new MTSpriteBatchItem();
        //        item.inPool = true;
        //        _freeBatchItemQueue.Enqueue(item);
        //    }
        //}
        //public Queue<MTSpriteBatchItem> GetPool()
        //{
        //    return _freeBatchItemQueue;
        //}
        //public void ResetInitializePool(int initialSize = 100)
        //{
        //    while (_freeBatchItemQueue.Count > 0)
        //    {
        //        _freeBatchItemQueue.Dequeue();
        //    }
        //    for (int i = 0; i < initialSize; i++)
        //    {
        //        MTSpriteBatchItem item = new MTSpriteBatchItem();
        //        item.inPool = true;
        //        _freeBatchItemQueue.Enqueue(item);
        //    }
        //}
        public bool hasSimpleItems => _simpleBatchItemList.Count != 0;

        public bool hasGeometryItems => _geometryBatch.Count != 0;

        public bool hasTexturedGeometryItems => _geometryBatchTextured.Count != 0;

        /// <summary>
        /// Create an instance of MTSpriteBatchItem if there is none available in the free item queue. Otherwise,
        /// a previously allocated MTSpriteBatchItem is reused.
        /// </summary>
        /// <returns></returns>
        /// 
        public static void IntroSort(ref int[] data)
        {
            int partitionSize = Partition(ref data, 0, data.Length - 1);

            if (partitionSize < 16)
            {
                InsertionSort(ref data);
            }
            else if (partitionSize > (2 * Math.Log(data.Length)))
            {
                HeapSort(ref data);
            }
            else
            {
                QuickSortRecursive(ref data, 0, data.Length - 1);
            }
        }

        private static void InsertionSort(ref int[] data)
        {
            for (int i = 1; i < data.Length; ++i)
            {
                int j = i;

                while ((j > 0))
                {
                    if (data[j - 1] > data[j])
                    {
                        data[j - 1] ^= data[j];
                        data[j] ^= data[j - 1];
                        data[j - 1] ^= data[j];

                        --j;
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }

        private static void HeapSort(ref int[] data)
        {
            int heapSize = data.Length;

            for (int p = (heapSize - 1) / 2; p >= 0; --p)
                MaxHeapify(ref data, heapSize, p);

            for (int i = data.Length - 1; i > 0; --i)
            {
                int temp = data[i];
                data[i] = data[0];
                data[0] = temp;

                --heapSize;
                MaxHeapify(ref data, heapSize, 0);
            }
        }

        private static void MaxHeapify(ref int[] data, int heapSize, int index)
        {
            int left = (index + 1) * 2 - 1;
            int right = (index + 1) * 2;
            int largest = 0;

            if (left < heapSize && data[left] > data[index])
                largest = left;
            else
                largest = index;

            if (right < heapSize && data[right] > data[largest])
                largest = right;

            if (largest != index)
            {
                int temp = data[index];
                data[index] = data[largest];
                data[largest] = temp;

                MaxHeapify(ref data, heapSize, largest);
            }
        }

        private static void QuickSortRecursive(ref int[] data, int left, int right)
        {
            if (left < right)
            {
                int q = Partition(ref data, left, right);
                QuickSortRecursive(ref data, left, q - 1);
                QuickSortRecursive(ref data, q + 1, right);
            }
        }

        private static int Partition(ref int[] data, int left, int right)
        {
            int pivot = data[right];
            int temp;
            int i = left;

            for (int j = left; j < right; ++j)
            {
                if (data[j] <= pivot)
                {
                    temp = data[j];
                    data[j] = data[i];
                    data[i] = temp;
                    i++;
                }
            }

            data[right] = data[i];
            data[i] = pivot;

            return i;
        }








        // The depths in use this batch with their item lists. Plain arrays with their own sort and lookup:
        // List<float>.Sort() and Dictionary<float, T> go through shared generic code under Mono AOT, which
        // made them a visible cost. Same order as Array.Sort: NaN first, then ascending. The lookup matches
        // depths as float.Equals does: all NaNs are one key, and so are 0 and -0.
        private struct DepthSlot
        {
            public DepthList List;
        }

        private sealed class DepthKeys
        {
            private float[] _values = new float[64];
            private DepthSlot[] _lists = new DepthSlot[64];
            public int Count;
            private bool _hasNaN;

            private int[] _slotKeys = new int[256];
            private DepthSlot[] _slotLists = new DepthSlot[256];
            private int[] _usedSlots = new int[64];

            public float this[int index] => _values[index];

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public DepthList ListAt(int index) => _lists[index].List;

            private static unsafe int KeyBits(float value)
            {
                if (float.IsNaN(value))
                    return 0x7FC00000;
                if (value == 0f)
                    return 0;
                return *(int*)&value;
            }

            public DepthList Find(float value)
            {
                int bits = KeyBits(value);
                int mask = _slotKeys.Length - 1;
                int slot = (int)((uint)(bits * -1640531535) >> 16) & mask;
                while (true)
                {
                    DepthList list = _slotLists[slot].List;
                    if (list == null)
                        return null;
                    if (_slotKeys[slot] == bits)
                        return list;
                    slot = (slot + 1) & mask;
                }
            }

            private void Insert(int bits, DepthList list)
            {
                int mask = _slotKeys.Length - 1;
                int slot = (int)((uint)(bits * -1640531535) >> 16) & mask;
                while (_slotLists[slot].List != null)
                    slot = (slot + 1) & mask;
                _slotKeys[slot] = bits;
                _slotLists[slot].List = list;
                _usedSlots[Count - 1] = slot;
            }

            public void Add(float value, DepthList list)
            {
                if (Count == _values.Length)
                {
                    Array.Resize(ref _values, Count * 2);
                    Array.Resize(ref _lists, Count * 2);
                    Array.Resize(ref _usedSlots, Count * 2);
                }
                _values[Count] = value;
                _lists[Count].List = list;
                if (value != value)
                    _hasNaN = true;
                Count++;
                if (Count * 2 > _slotKeys.Length)
                {
                    _slotKeys = new int[_slotKeys.Length * 2];
                    _slotLists = new DepthSlot[_slotLists.Length * 2];
                    int count = Count;
                    for (int i = 0; i < count; i++)
                    {
                        Count = i + 1;
                        Insert(KeyBits(_values[i]), _lists[i].List);
                    }
                }
                else
                    Insert(KeyBits(value), list);
            }

            public void Clear()
            {
                DepthSlot[] lists = _lists;
                for (int i = 0; i < Count; i++)
                    lists[i].List = null;
                DepthSlot[] slots = _slotLists;
                int[] used = _usedSlots;
                for (int i = 0; i < Count; i++)
                    slots[used[i]].List = null;
                Count = 0;
                _hasNaN = false;
            }

            // The keys are distinct, so every correct sort gives the same order. About half of the batches
            // arrive in order already.
            public void Sort()
            {
                int count = Count;
                if (count <= 1)
                    return;
                float[] values = _values;
                if (!_hasNaN)
                {
                    for (int i = 1; i < count; i++)
                    {
                        if (values[i] < values[i - 1])
                        {
                            SortFast(0, count - 1);
                            return;
                        }
                    }
                    return;
                }
                for (int i = 1; i < count; i++)
                {
                    if (Less(values[i], values[i - 1]))
                    {
                        SortWithNaN(0, count - 1);
                        return;
                    }
                }
            }

            // x != x is IsNaN, which isn't inlined across assemblies under Mono AOT.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            private static bool Less(float a, float b) => a < b || (a != a && b == b);

            private void SortFast(int low, int high)
            {
                float[] values = _values;
                DepthSlot[] lists = _lists;
                while (high - low > 16)
                {
                    int mid = low + ((high - low) >> 1);
                    float a = values[low], b = values[mid], c = values[high];
                    float pivot = a < b ? (b < c ? b : (a < c ? c : a)) : (a < c ? a : (b < c ? c : b));
                    int i = low, j = high;
                    while (i <= j)
                    {
                        while (values[i] < pivot)
                            i++;
                        while (pivot < values[j])
                            j--;
                        if (i <= j)
                        {
                            float swap = values[i];
                            values[i] = values[j];
                            values[j] = swap;
                            DepthList swapList = lists[i].List;
                            lists[i].List = lists[j].List;
                            lists[j].List = swapList;
                            i++;
                            j--;
                        }
                    }
                    if (j - low < high - i)
                    {
                        if (low < j)
                            SortFast(low, j);
                        low = i;
                    }
                    else
                    {
                        if (i < high)
                            SortFast(i, high);
                        high = j;
                    }
                }
                for (int i = low + 1; i <= high; i++)
                {
                    float value = values[i];
                    DepthList list = lists[i].List;
                    int j = i - 1;
                    while (j >= low && value < values[j])
                    {
                        values[j + 1] = values[j];
                        lists[j + 1].List = lists[j].List;
                        j--;
                    }
                    values[j + 1] = value;
                    lists[j + 1].List = list;
                }
            }

            private void SortWithNaN(int low, int high)
            {
                float[] values = _values;
                DepthSlot[] lists = _lists;
                while (high - low > 12)
                {
                    float pivot = values[low + (high - low) / 2];
                    int i = low, j = high;
                    while (i <= j)
                    {
                        while (Less(values[i], pivot))
                            i++;
                        while (Less(pivot, values[j]))
                            j--;
                        if (i <= j)
                        {
                            float swap = values[i];
                            values[i] = values[j];
                            values[j] = swap;
                            DepthList swapList = lists[i].List;
                            lists[i].List = lists[j].List;
                            lists[j].List = swapList;
                            i++;
                            j--;
                        }
                    }
                    if (j - low < high - i)
                    {
                        SortWithNaN(low, j);
                        low = i;
                    }
                    else
                    {
                        SortWithNaN(i, high);
                        high = j;
                    }
                }
                for (int i = low + 1; i <= high; i++)
                {
                    float value = values[i];
                    DepthList list = lists[i].List;
                    int j = i - 1;
                    while (j >= low && Less(value, values[j]))
                    {
                        values[j + 1] = values[j];
                        lists[j + 1].List = lists[j].List;
                        j--;
                    }
                    values[j + 1] = value;
                    lists[j + 1].List = list;
                }
            }
        }

        private readonly DepthKeys keys = new DepthKeys();

        // The items of one depth, in the order they were drawn. A plain array: List<T> indexing goes through
        // shared generic code under Mono AOT, and DrawBatch reads every item through it.
        // An item reference wrapped in a struct: storing it into an array of these skips the array covariance
        // check that a store into MTSpriteBatchItem[] makes through a runtime helper under Mono.
        private struct ItemSlot
        {
            public MTSpriteBatchItem Item;
        }

        private sealed class DepthList
        {
            public ItemSlot[] Items = new ItemSlot[16];
            public int Count;

            public void Add(MTSpriteBatchItem item)
            {
                if (Count == Items.Length)
                    Array.Resize(ref Items, Count * 2);
                Items[Count++].Item = item;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public void Clear()
            {
                // Items live permanently in _itemArena (or StaticLayerCache when retained), so zeroing
                // Items[0..Count] does not free anything and only burns CPU on every batch.
                Count = 0;
            }
        }

        // Bump-allocated arena for per-batch items: avoids Push/Pop churn on thousands of sprites per frame
        // and uses struct slots to skip Mono's array covariance checks.
        private ItemSlot[] _itemArena = new ItemSlot[1024];
        private int _itemArenaUsed;

        private DepthSlot[] _freeDepthLists = new DepthSlot[64];
        private int _freeDepthListCount;

        // Consecutive sprites mostly share a depth; the bucket of the last one saves the table lookup.
        private float _lastDepth;
        private DepthList _lastDepthList;
        MTSpriteBatchItem LastSpriteBatchItem;
        public int batchlistCount = 0;
        public float depthmod = 1f;
        public MTSpriteBatchItem CreateBatchItem()
        {
            MTSpriteBatchItem batchItem = new MTSpriteBatchItem();
            _batchItemList.Add(batchItem);
            return batchItem;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private DepthList NewDepthList()
        {
            if (_freeDepthListCount > 0)
            {
                DepthList list = _freeDepthLists[--_freeDepthListCount].List;
                _freeDepthLists[_freeDepthListCount].List = null;
                return list;
            }
            return new DepthList();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private void FreeDepthList(DepthList list)
        {
            if (_freeDepthListCount == _freeDepthLists.Length)
                Array.Resize(ref _freeDepthLists, _freeDepthListCount * 2);
            _freeDepthLists[_freeDepthListCount++].List = list;
        }

        private DepthList DepthBucket(float depth)
        {
            if (_lastDepthList != null && depth == _lastDepth)
                return _lastDepthList;
            DepthList list = keys.Find(depth);
            if (list == null)
            {
                list = NewDepthList();
                keys.Add(depth, list);
            }
            _lastDepth = depth;
            _lastDepthList = list;
            return list;
        }

        private void RecycleBatchItems()
        {
            ItemSlot[] arena = _itemArena;
            int used = _itemArenaUsed;
            for (int i = 0; i < used; i++)
            {
                MTSpriteBatchItem item = arena[i].Item;
                if (item.retained)
                {
                    arena[i].Item = null;
                    continue;
                }
                if (item.Material != null)
                {
                    item.Material.batchItem = null;
                    item.Material = null;
                    item.NormalTexture = null;
                    item.MetaData = null;
                }
                item.Texture = null;
            }
            _itemArenaUsed = 0;
            int keyCount = keys.Count;
            for (int i = 0; i < keyCount; i++)
            {
                DepthList items = keys.ListAt(i);
                items.Count = 0;
                FreeDepthList(items);
            }
        }

        public MTSpriteBatchItem CreateBatchItemDepth(float Depth)
        {
            batchlistCount++;

            if (_itemArenaUsed == _itemArena.Length)
                Array.Resize(ref _itemArena, _itemArenaUsed * 2);
            MTSpriteBatchItem batchItem = _itemArena[_itemArenaUsed].Item;
            if (batchItem == null)
            {
                batchItem = new MTSpriteBatchItem();
                _itemArena[_itemArenaUsed].Item = batchItem;
            }
            _itemArenaUsed++;

            LastSpriteBatchItem = batchItem;

            DepthBucket(Depth * depthmod).Add(batchItem);
            return batchItem;
        }

        public IEnumerable<MTSpriteBatchItem> StealSpriteBatchItems()
        {
            for (int k = 0; k < keys.Count; k++)
            {
                DepthList depthcolleciton = keys.ListAt(k);
                for (int i = 0; i < depthcolleciton.Count; i++)
                {
                    yield return depthcolleciton.Items[i].Item;
                }
            }
        }
        public MTSpriteBatchItem StealLastBatchItem()
        {
            MTSpriteBatchItem batchItem = LastSpriteBatchItem;//_batchItemList[_batchItemList.Count - 1];
            if (batchItem != null)
            {
                batchItem.inPool = false;
            }
            else
            {
                batchItem = new MTSpriteBatchItem();
            }
            batchItem.retained = true;
            return batchItem;
        }

        public void SqueezeInItem(MTSpriteBatchItem item)
        {
            //if (item.Texture.Bounds == new Microsoft.Xna.Framework.Rectangle(0, 0, 128, 48))
            //{
            //    DevConsole.Log("uhh");
            //}
            batchlistCount += 1;
            item.retained = true;
            DepthBucket(item.Depth * depthmod).Add(item);
        }

        public MTSimpleSpriteBatchItem CreateSimpleBatchItem()
        {
            MTSimpleSpriteBatchItem simpleBatchItem = new MTSimpleSpriteBatchItem();
            _simpleBatchItemList.Add(simpleBatchItem);
            return simpleBatchItem;
        }

        public static GeometryItem CreateGeometryItem() => new GeometryItem()
        {
            temporary = false
        };

        public GeometryItem GetGeometryItem()
        {
            GeometryItem geometryItem;
            if (_freeGeometryBatch.Count > 0)
            {
                geometryItem = _freeGeometryBatch.Dequeue();
                geometryItem.material = null;
            }
            else
                geometryItem = new GeometryItem()
                {
                    temporary = true
                };
            geometryItem.Clear();
            return geometryItem;
        }

        public void SubmitGeometryItem(GeometryItem item)
        {
            if (_geometryBatch.Contains(item))
                return;
            _geometryBatch.Add(item);
        }

        public static GeometryItemTexture CreateTexturedGeometryItem() => new GeometryItemTexture()
        {
            temporary = false
        };

        public GeometryItemTexture GetTexturedGeometryItem()
        {
            GeometryItemTexture texturedGeometryItem;
            if (_freeGeometryBatch.Count > 0)
                texturedGeometryItem = _freeGeometryBatchTextured.Dequeue();
            else
                texturedGeometryItem = new GeometryItemTexture()
                {
                    temporary = true
                };
            texturedGeometryItem.Clear();
            return texturedGeometryItem;
        }

        public void SubmitTexturedGeometryItem(GeometryItemTexture item)
        {
            if (_geometryBatchTextured.Contains(item))
                return;
            _geometryBatchTextured.Add(item);
        }

        /// <summary>
        /// Resize and recreate the missing indices for the index and vertex position color buffers.
        /// </summary>
        /// <param name="numBatchItems"></param>
        private void EnsureArrayCapacity(int numBatchItems)
        {
            int num1 = 6 * numBatchItems;
            if (_index != null && num1 <= _index.Length)
                return;
            short[] numArray = new short[6 * numBatchItems];
            int num2 = 0;
            if (_index != null)
            {
                _index.CopyTo(numArray, 0);
                num2 = _index.Length / 6;
            }
            for (int index = num2; index < numBatchItems; ++index)
            {
                numArray[index * 6] = (short)(index * 4);
                numArray[index * 6 + 1] = (short)(index * 4 + 1);
                numArray[index * 6 + 2] = (short)(index * 4 + 2);
                numArray[index * 6 + 3] = (short)(index * 4 + 1);
                numArray[index * 6 + 4] = (short)(index * 4 + 3);
                numArray[index * 6 + 5] = (short)(index * 4 + 2);
            }
            _index = numArray;
            _vertexArray = new VertexPositionColorTexture[4 * numBatchItems];
        }

        private void EnsureSimpleArrayCapacity(int numBatchItems)
        {
            int num1 = 6 * numBatchItems;
            if (_simpleIndex != null && num1 <= _simpleIndex.Length)
                return;
            short[] numArray = new short[6 * numBatchItems];
            int num2 = 0;
            if (_simpleIndex != null)
            {
                _simpleIndex.CopyTo(numArray, 0);
                num2 = _simpleIndex.Length / 6;
            }
            for (int index = num2; index < numBatchItems; ++index)
            {
                numArray[index * 6] = (short)(index * 4);
                numArray[index * 6 + 1] = (short)(index * 4 + 1);
                numArray[index * 6 + 2] = (short)(index * 4 + 2);
                numArray[index * 6 + 3] = (short)(index * 4 + 1);
                numArray[index * 6 + 4] = (short)(index * 4 + 3);
                numArray[index * 6 + 5] = (short)(index * 4 + 2);
            }
            _simpleIndex = numArray;
            _simpleVertexArray = new VertexPositionColor[4 * numBatchItems];
        }

        private void EnsureGeometryArrayCapacity(int numTris)
        {
            int num1 = 3 * numTris;
            if (_geometryIndex != null && num1 <= _geometryIndex.Length)
                return;
            int targetTris = _geometryIndex != null ? Math.Max(numTris, (_geometryIndex.Length / 3) * 2) : numTris;
            short[] numArray = new short[3 * targetTris];
            int num2 = 0;
            if (_geometryIndex != null)
            {
                _geometryIndex.CopyTo(numArray, 0);
                num2 = _geometryIndex.Length / 3;
            }
            for (int index = num2; index < targetTris; ++index)
            {
                numArray[index * 3] = (short)(index * 3);
                numArray[index * 3 + 1] = (short)(index * 3 + 1);
                numArray[index * 3 + 2] = (short)(index * 3 + 2);
            }
            _geometryIndex = numArray;
            _geometryVertexArray = new VertexPositionColor[4 * targetTris];
        }

        private void EnsureTexturedGeometryArrayCapacity(int numTris)
        {
            int num1 = 3 * numTris;
            if (_texturedGeometryIndex != null && num1 <= _texturedGeometryIndex.Length)
                return;
            int targetTris = _texturedGeometryIndex != null ? Math.Max(numTris, (_texturedGeometryIndex.Length / 3) * 2) : numTris;
            short[] numArray = new short[3 * targetTris];
            int num2 = 0;
            if (_texturedGeometryIndex != null)
            {
                _texturedGeometryIndex.CopyTo(numArray, 0);
                num2 = _texturedGeometryIndex.Length / 3;
            }
            for (int index = num2; index < targetTris; ++index)
            {
                numArray[index * 3] = (short)(index * 3);
                numArray[index * 3 + 1] = (short)(index * 3 + 1);
                numArray[index * 3 + 2] = (short)(index * 3 + 2);
            }
            _texturedGeometryIndex = numArray;
            _geometryVertexArrayTextured = new VertexPositionColorTexture[4 * targetTris];
        }

        /// <summary>
        /// Reference comparison of the underlying Texture objects for each given MTSpriteBatchitem.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns>0 if they are not reference equal, and 1 if so.</returns>
        private static int CompareTextureFunc(MTSpriteBatchItem a, MTSpriteBatchItem b) => a.Texture != b.Texture ? 1 : 0;

        /// <summary>
        /// Compares the Depth of a against b returning -1 if a is less than b,
        /// 0 if equal, and 1 if a is greater than b. The test uses float.CompareTo(float)
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns>-1 if a is less than b, 0 if equal, and 1 if a is greater than b</returns>
        private static int CompareDepthFunc(MTSpriteBatchItem a, MTSpriteBatchItem b) => a.Depth.CompareTo(b.Depth);

        private static int CompareSimpleDepthFunc(MTSimpleSpriteBatchItem a, MTSimpleSpriteBatchItem b) => 0;

        private static int CompareGeometryDepthFunc(GeometryItem a, GeometryItem b) => a.depth.CompareTo(b.depth);

        private static int CompareTexturedGeometryDepthFunc(
          GeometryItemTexture a,
          GeometryItemTexture b)
        {
            return a.depth.CompareTo(b.depth);
        }

        /// <summary>
        /// Implements the opposite of CompareDepth, where b is compared against a.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns>-1 if b is less than a, 0 if equal, and 1 if b is greater than a</returns>
        private static int CompareReverseDepthFunc(MTSpriteBatchItem a, MTSpriteBatchItem b) => b.Depth.CompareTo(a.Depth);

        private static int CompareSimpleReverseDepthFunc(
          MTSimpleSpriteBatchItem a,
          MTSimpleSpriteBatchItem b)
        {
            return 0;
        }

        private static int CompareGeometryReverseDepthFunc(GeometryItem a, GeometryItem b) => b.depth.CompareTo(a.depth);

        private static int CompareTexturedGeometryReverseDepthFunc(
          GeometryItemTexture a,
          GeometryItemTexture b)
        {
            return b.depth.CompareTo(a.depth);
        }

        /// <summary>
        /// Sorts the batch items and then groups batch drawing into maximal allowed batch sets that do not
        /// overflow the 16 bit array indices for vertices.
        /// </summary>
        /// <param name="sortMode">The type of depth sorting desired for the rendering.</param>
        static int[] fixindex(List<int> lengths, int targetindex)
        {
            int totalindex = 0;
            int listindex = 0;
            int index = 0;
            while (listindex < lengths.Count)
            {
                if (index >= lengths[listindex])
                {
                    listindex += 1;
                    index = 0;
                    if (totalindex == targetindex)
                    {
                        break;
                    }

                }
                else
                {
                    if (totalindex == targetindex)
                    {
                        break;
                    }
                    totalindex += 1;
                    index += 1;
                }
            }
            return new int[] { listindex, index };
        }
        public static List<Tex2D> Texidonthave = new List<Tex2D>();
        public int biggestcount;
#if SWITCH
        private struct SubBatch
        {
            public int StartVertex;
            public int VertexCount;
            public Texture2D Texture;
            public Material Material;
            public MTSpriteBatchItem FirstItem;
        }

        private SubBatch[] _subBatches = new SubBatch[64];

        public void DrawBatch(SpriteSortMode sortMode)
        {
            if (batchlistCount == 0)
                return;
            keys.Sort();
            int keyindex = 0;
            int index1 = 0;
            int numBatchItems;
            DepthList mTSpriteBatchItems = keys.ListAt(keyindex);
            bool transitionEffect = _batch.transitionEffect;
            for (int count = batchlistCount; count > 0; count -= numBatchItems)
            {
                int totalVerts = 0;
                int subCount = 0;
                int subStart = 0;
                Tex2D Realtex2D = null;
                Texture2D texture2D = null;
                Material material = null;
                MTSpriteBatchItem subFirstItem = null;
                numBatchItems = count;
                if (numBatchItems > 5461)
                    numBatchItems = 5461;
                EnsureArrayCapacity(numBatchItems);
                VertexPositionColorTexture[] verts = _vertexArray;
                int num1 = 0;
                while (num1 < numBatchItems)
                {
                    while (index1 >= mTSpriteBatchItems.Count)
                    {
                        index1 = 0;
                        keyindex += 1;
                        mTSpriteBatchItems = keys.ListAt(keyindex);
                    }
                    MTSpriteBatchItem batchItem = mTSpriteBatchItems.Items[index1].Item;
                    if (!ReferenceEquals(batchItem.Texture, texture2D) || (batchItem.Material != null && !ReferenceEquals(batchItem.NormalTexture, Realtex2D)) || !ReferenceEquals(batchItem.Material, material))
                    {
                        if (totalVerts > subStart)
                        {
                            if (subCount == _subBatches.Length)
                                Array.Resize(ref _subBatches, subCount * 2);
                            _subBatches[subCount++] = new SubBatch
                            {
                                StartVertex = subStart,
                                VertexCount = totalVerts - subStart,
                                Texture = texture2D,
                                Material = material,
                                FirstItem = subFirstItem
                            };
                        }
                        material = transitionEffect ? null : batchItem.Material;
                        Realtex2D = batchItem.NormalTexture;
                        texture2D = batchItem.Texture;
                        subFirstItem = batchItem;
                        subStart = totalVerts;
                    }

                    verts[totalVerts++] = batchItem.vertexTL;
                    verts[totalVerts++] = batchItem.vertexTR;
                    verts[totalVerts++] = batchItem.vertexBL;
                    verts[totalVerts++] = batchItem.vertexBR;
                    num1++;
                    index1++;
                }
                if (totalVerts > subStart)
                {
                    if (subCount == _subBatches.Length)
                        Array.Resize(ref _subBatches, subCount * 2);
                    _subBatches[subCount++] = new SubBatch
                    {
                        StartVertex = subStart,
                        VertexCount = totalVerts - subStart,
                        Texture = texture2D,
                        Material = material,
                        FirstItem = subFirstItem
                    };
                }
                FlushSubBatches(totalVerts, subCount);
            }

            RecycleBatchItems();
            batchlistCount = 0;
            _lastDepthList = null;
            keys.Clear();
            LastSpriteBatchItem = null;
        }
#else
        public void DrawBatch(SpriteSortMode sortMode)
        {
            if (batchlistCount == 0)
                return;
            keys.Sort();
            int keyindex = 0;
            int index1 = 0;
            int numBatchItems;
            DepthList mTSpriteBatchItems = keys.ListAt(keyindex);
            for (int count = batchlistCount; count > 0; count -= numBatchItems)
            {
                int start = 0;
                int end = 0;
                Tex2D Realtex2D = null;
                Texture2D texture2D = null;
                Material material = null;
                numBatchItems = count;
                if (numBatchItems > 5461)
                    numBatchItems = 5461;
                EnsureArrayCapacity(numBatchItems);
                int num1 = 0;
                while (num1 < numBatchItems)
                {
                    while (index1 >= mTSpriteBatchItems.Count)
                    {
                        index1 = 0;
                        keyindex += 1;
                        mTSpriteBatchItems = keys.ListAt(keyindex);
                    }
                    MTSpriteBatchItem batchItem = mTSpriteBatchItems.Items[index1].Item;
                    if (batchItem.Texture != texture2D || (batchItem.Material != null && batchItem.NormalTexture != Realtex2D) || batchItem.Material != material)
                    {
                        FlushVertexArray(start, end);
                        if (material != null && batchItem.Material == null)
                            _batch.Setup();
                        material = _batch.transitionEffect ? null : batchItem.Material;
                        Realtex2D = batchItem.NormalTexture;
                        texture2D = batchItem.Texture;
                        start = end = 0;
                        if (!ReferenceEquals(_device.Textures[0], texture2D))
                            _device.Textures[0] = texture2D;
                        if (material != null)
                        {
                            material.batchItem = batchItem;
                            material.SetMatrixTransform(_batch.fullMatrix);
                            material.Apply();
                        }
                    }

                    _vertexArray[end++] = batchItem.vertexTL;
                    _vertexArray[end++] = batchItem.vertexTR;
                    _vertexArray[end++] = batchItem.vertexBL;
                    _vertexArray[end++] = batchItem.vertexBR;
                    num1++;
                    index1++;
                }
                FlushVertexArray(start, end);
            }

            RecycleBatchItems();
            batchlistCount = 0;
            _lastDepthList = null;
            keys.Clear();
            LastSpriteBatchItem = null;
        }
#endif
        //DevConsoleCommands.runv2
        public void DrawSimpleBatch(SpriteSortMode sortMode)
        {
            if (_simpleBatchItemList.Count == 0)
                return;
            switch (sortMode)
            {
                case SpriteSortMode.BackToFront:
                    DGList.Sort(_simpleBatchItemList, CompareSimpleReverseDepth);
                    break;
                case SpriteSortMode.FrontToBack:
                    DGList.Sort(_simpleBatchItemList, CompareSimpleDepth);
                    break;
            }
            int index1 = 0;
            int numBatchItems;
            for (int count = _simpleBatchItemList.Count; count > 0; count -= numBatchItems)
            {
                int start = 0;
                int end = 0;
                numBatchItems = count;
                if (numBatchItems > 5461)
                    numBatchItems = 5461;
                EnsureSimpleArrayCapacity(numBatchItems);
                int num1 = 0;
                while (num1 < numBatchItems)
                {
                    MTSimpleSpriteBatchItem simpleBatchItem = _simpleBatchItemList[index1];
                    VertexPositionColor[] simpleVertexArray1 = _simpleVertexArray;
                    int index2 = end;
                    int num2 = index2 + 1;
                    VertexPositionColor vertexTl = simpleBatchItem.vertexTL;
                    simpleVertexArray1[index2] = vertexTl;
                    VertexPositionColor[] simpleVertexArray2 = _simpleVertexArray;
                    int index3 = num2;
                    int num3 = index3 + 1;
                    VertexPositionColor vertexTr = simpleBatchItem.vertexTR;
                    simpleVertexArray2[index3] = vertexTr;
                    VertexPositionColor[] simpleVertexArray3 = _simpleVertexArray;
                    int index4 = num3;
                    int num4 = index4 + 1;
                    VertexPositionColor vertexBl = simpleBatchItem.vertexBL;
                    simpleVertexArray3[index4] = vertexBl;
                    VertexPositionColor[] simpleVertexArray4 = _simpleVertexArray;
                    int index5 = num4;
                    end = index5 + 1;
                    VertexPositionColor vertexBr = simpleBatchItem.vertexBR;
                    simpleVertexArray4[index5] = vertexBr;
                    _freeSimpleBatchItemQueue.Enqueue(simpleBatchItem);
                    ++num1;
                    ++index1;
                }
                FlushSimpleVertexArray(start, end);
            }
            _simpleBatchItemList.Clear();
        }

        public void DrawGeometryBatch(SpriteSortMode sortMode)
        {
            if (_geometryBatch.Count == 0)
                return;
            //_device.Textures[0] = null
            switch (sortMode)
            {
                case SpriteSortMode.BackToFront:
                    DGList.Sort(_geometryBatch, CompareGeometryReverseDepth);
                    break;
                case SpriteSortMode.FrontToBack:
                    DGList.Sort(_geometryBatch, CompareGeometryDepth);
                    break;
            }
            int num = 0;
            foreach (GeometryItem geometryItem in _geometryBatch)
                num += geometryItem.length;
            EnsureGeometryArrayCapacity((num + 1) / 3);
            Material material = null;
            int start = 0;
            int end = 0;
            foreach (GeometryItem geometryItem in _geometryBatch)
            {
                if (geometryItem.material != material)
                {
                    FlushGeometryVertexArray(start, end);
                    if (material != null && geometryItem.material == null)
                        _batch.ReapplyEffect(true);
                    material = geometryItem.material;
                    material?.Apply();
                }
                for (int index = 0; index < geometryItem.length; index += 3)
                {
                    _geometryVertexArray[end++] = geometryItem.vertices[index];
                    _geometryVertexArray[end++] = geometryItem.vertices[index + 1];
                    _geometryVertexArray[end++] = geometryItem.vertices[index + 2];
                }
                if (geometryItem.temporary)
                    _freeGeometryBatch.Enqueue(geometryItem);
            }
            FlushGeometryVertexArray(start, end);
            _geometryBatch.Clear();
        }

        public void DrawTexturedGeometryBatch(SpriteSortMode sortMode)
        {
            if (_geometryBatchTextured.Count == 0)
                return;
            switch (sortMode)
            {
                case SpriteSortMode.BackToFront:
                    DGList.Sort(_geometryBatchTextured, CompareTexturedGeometryReverseDepth);
                    break;
                case SpriteSortMode.FrontToBack:
                    DGList.Sort(_geometryBatchTextured, CompareTexturedGeometryDepth);
                    break;
            }
            int num1 = 0;
            foreach (GeometryItemTexture geometryItemTexture in _geometryBatchTextured)
                num1 += geometryItemTexture.length;
            EnsureTexturedGeometryArrayCapacity((num1 + 1) / 3);
            Texture2D texture2D = null;
            int start = 0;
            int end = 0;
            foreach (GeometryItemTexture geometryItemTexture in _geometryBatchTextured)
            {
                if (geometryItemTexture.texture != texture2D)
                {
                    FlushTexturedGeometryVertexArray(start, end);
                    texture2D = geometryItemTexture.texture;
                    start = end = 0;
                    _device.Textures[0] = texture2D;
                }
                for (int index1 = 0; index1 < geometryItemTexture.length; index1 += 3)
                {
                    VertexPositionColorTexture[] vertexArrayTextured1 = _geometryVertexArrayTextured;
                    int index2 = end;
                    int num2 = index2 + 1;
                    VertexPositionColorTexture vertex1 = geometryItemTexture.vertices[index1];
                    vertexArrayTextured1[index2] = vertex1;
                    VertexPositionColorTexture[] vertexArrayTextured2 = _geometryVertexArrayTextured;
                    int index3 = num2;
                    int num3 = index3 + 1;
                    VertexPositionColorTexture vertex2 = geometryItemTexture.vertices[index1 + 1];
                    vertexArrayTextured2[index3] = vertex2;
                    VertexPositionColorTexture[] vertexArrayTextured3 = _geometryVertexArrayTextured;
                    int index4 = num3;
                    end = index4 + 1;
                    VertexPositionColorTexture vertex3 = geometryItemTexture.vertices[index1 + 2];
                    vertexArrayTextured3[index4] = vertex3;
                }
                if (geometryItemTexture.temporary)
                    _freeGeometryBatchTextured.Enqueue(geometryItemTexture);
                geometryItemTexture.texture = null;
                FlushTexturedGeometryVertexArray(start, end);
            }
            _geometryBatchTextured.Clear();
        }

        /// <summary>
        /// Sends the triangle list to the graphics device. Here is where the actual drawing starts.
        /// </summary>
        /// <param name="start">Start index of vertices to draw. Not used except to compute the count of vertices to draw.</param>
        /// <param name="end">End index of vertices to draw. Not used except to compute the count of vertices to draw.</param>
#if SWITCH
        // DrawUserIndexedPrimitives uploads the (never changing) quad indices with every batch and orphans
        // its vertex buffer each time, which the console's GL driver pays for in allocations and syncs.
        // All quads of a DrawBatch chunk go into the ring buffer in ONE SetData upload, then each texture /
        // material sub-batch draws its slice via baseVertex. Geometry batches use a ring buffer + DrawPrimitives.
        private const int MaxQuadsPerFlush = 5461;
        private const int RingVertices = MaxQuadsPerFlush * 4 * 4;
        private static DynamicVertexBuffer _ringVertices;
        private static IndexBuffer _quadIndices;
        private static int _ringOffset;

        private const int GeoRingVertices = 32768;
        private static DynamicVertexBuffer _geoRingVertices;
        private static int _geoRingOffset;

        private void EnsureSpriteRing()
        {
            if (_quadIndices == null || _quadIndices.IsDisposed || _quadIndices.GraphicsDevice != _device)
            {
                short[] indices = new short[MaxQuadsPerFlush * 6];
                for (int quad = 0; quad < MaxQuadsPerFlush; ++quad)
                {
                    indices[quad * 6] = (short)(quad * 4);
                    indices[quad * 6 + 1] = (short)(quad * 4 + 1);
                    indices[quad * 6 + 2] = (short)(quad * 4 + 2);
                    indices[quad * 6 + 3] = (short)(quad * 4 + 1);
                    indices[quad * 6 + 4] = (short)(quad * 4 + 3);
                    indices[quad * 6 + 5] = (short)(quad * 4 + 2);
                }
                _quadIndices = new IndexBuffer(_device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
                _quadIndices.SetData(indices);
                _ringVertices = new DynamicVertexBuffer(_device, VertexPositionColorTexture.VertexDeclaration, RingVertices, BufferUsage.WriteOnly);
                _ringOffset = 0;
            }
        }

        private void FlushSubBatches(int totalVerts, int subCount)
        {
            if (totalVerts == 0 || subCount == 0)
                return;
            EnsureSpriteRing();
            SetDataOptions options = SetDataOptions.NoOverwrite;
            if (_ringOffset + totalVerts > RingVertices)
            {
                _ringOffset = 0;
                options = SetDataOptions.Discard;
            }
            int ringBase = _ringOffset;
            int stride = VertexPositionColorTexture.VertexDeclaration.VertexStride;
            _ringVertices.SetData(ringBase * stride, _vertexArray, 0, totalVerts, stride, options);
            _ringOffset += totalVerts;

            _device.SetVertexBuffer(_ringVertices);
            _device.Indices = _quadIndices;

            Material prevMaterial = null;
            for (int i = 0; i < subCount; i++)
            {
                ref SubBatch sb = ref _subBatches[i];
                if (prevMaterial != null && sb.Material == null)
                    _batch.Setup();
                prevMaterial = sb.Material;
                if (!ReferenceEquals(_device.Textures[0], sb.Texture))
                    _device.Textures[0] = sb.Texture;
                if (sb.Material != null)
                {
                    sb.Material.batchItem = sb.FirstItem;
                    sb.Material.SetMatrixTransform(_batch.fullMatrix);
                    sb.Material.Apply();
                }
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, ringBase + sb.StartVertex, 0, sb.VertexCount, 0, sb.VertexCount / 4 * 2);
                sb.Texture = null;
                sb.Material = null;
                sb.FirstItem = null;
            }
        }

        private void FlushGeometryVertexArray(int start, int end)
        {
            if (start == end)
                return;
            int numVertices = end - start;
            if (numVertices > GeoRingVertices)
            {
                _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _geometryVertexArray, 0, numVertices, _geometryIndex, 0, numVertices / 3, VertexPositionColor.VertexDeclaration);
                return;
            }
            if (_geoRingVertices == null || _geoRingVertices.IsDisposed || _geoRingVertices.GraphicsDevice != _device)
            {
                _geoRingVertices = new DynamicVertexBuffer(_device, VertexPositionColor.VertexDeclaration, GeoRingVertices, BufferUsage.WriteOnly);
                _geoRingOffset = 0;
            }
            SetDataOptions options = SetDataOptions.NoOverwrite;
            if (_geoRingOffset + numVertices > GeoRingVertices)
            {
                _geoRingOffset = 0;
                options = SetDataOptions.Discard;
            }
            int stride = VertexPositionColor.VertexDeclaration.VertexStride;
            _geoRingVertices.SetData(_geoRingOffset * stride, _geometryVertexArray, start, numVertices, stride, options);
            _device.SetVertexBuffer(_geoRingVertices);
            _device.DrawPrimitives(PrimitiveType.TriangleList, _geoRingOffset, numVertices / 3);
            _geoRingOffset += numVertices;
        }

        private void FlushTexturedGeometryVertexArray(int start, int end)
        {
            if (start == end)
                return;
            int numVertices = end - start;
            if (numVertices > RingVertices)
            {
                _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _geometryVertexArrayTextured, 0, numVertices, _texturedGeometryIndex, 0, numVertices / 3, VertexPositionColorTexture.VertexDeclaration);
                return;
            }
            EnsureSpriteRing();
            SetDataOptions options = SetDataOptions.NoOverwrite;
            if (_ringOffset + numVertices > RingVertices)
            {
                _ringOffset = 0;
                options = SetDataOptions.Discard;
            }
            int stride = VertexPositionColorTexture.VertexDeclaration.VertexStride;
            _ringVertices.SetData(_ringOffset * stride, _geometryVertexArrayTextured, start, numVertices, stride, options);
            _device.SetVertexBuffer(_ringVertices);
            _device.DrawPrimitives(PrimitiveType.TriangleList, _ringOffset, numVertices / 3);
            _ringOffset += numVertices;
        }
#else
        private void FlushVertexArray(int start, int end)
        {
            if (start == end)
                return;
            int numVertices = end - start;
            _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _vertexArray, 0, numVertices, _index, 0, numVertices / 4 * 2, VertexPositionColorTexture.VertexDeclaration);
        }

        private void FlushGeometryVertexArray(int start, int end)
        {
            if (start == end)
                return;
            int numVertices = end - start;
            _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _geometryVertexArray, 0, numVertices, _geometryIndex, 0, numVertices / 3, VertexPositionColor.VertexDeclaration);
        }

        private void FlushTexturedGeometryVertexArray(int start, int end)
        {
            if (start == end)
                return;
            int numVertices = end - start;
            _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _geometryVertexArrayTextured, 0, numVertices, _texturedGeometryIndex, 0, numVertices / 3, VertexPositionColorTexture.VertexDeclaration);
        }
#endif

        private void FlushSimpleVertexArray(int start, int end)
        {
            if (start == end)
                return;
            int numVertices = end - start;
            _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _simpleVertexArray, 0, numVertices, _simpleIndex, 0, numVertices / 4 * 2, VertexPositionColor.VertexDeclaration);
        }
    }
}
