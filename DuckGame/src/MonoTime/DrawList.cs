using System.Collections.Generic;

namespace DuckGame
{
    public class DrawList
    {
        protected HashSet<Thing> _transparent = new HashSet<Thing>();
        protected HashSet<Thing> _opaque = new HashSet<Thing>();
        protected HashSet<Thing> _transparentRemove = new HashSet<Thing>();
        protected HashSet<Thing> _opaqueRemove = new HashSet<Thing>();

        // Bumped on every membership change, so caches of the drawn things know when to rebuild.
        public int version;

        private QuadTreeObjectList.ThingSlot[] _transparentBuf = System.Array.Empty<QuadTreeObjectList.ThingSlot>();
        private int _transparentCount;
        private int _transparentSnapshotVersion = -1;

        internal QuadTreeObjectList.ThingSlot[] GetTransparentArray(out int count)
        {
            if (_transparentSnapshotVersion != version)
            {
                int n = _transparent.Count;
                if (n > _transparentBuf.Length)
                {
                    int newLen = _transparentBuf.Length == 0 ? 64 : _transparentBuf.Length;
                    while (newLen < n)
                        newLen *= 2;
                    _transparentBuf = new QuadTreeObjectList.ThingSlot[newLen];
                }
                QuadTreeObjectList.ThingSlot[] buf = _transparentBuf;
                int i = 0;
                foreach (Thing t in _transparent)
                    buf[i++].Item = t;
                for (int j = i; j < _transparentCount; j++)
                    buf[j].Item = null;
                _transparentCount = i;
                _transparentSnapshotVersion = version;
            }
            count = _transparentCount;
            return _transparentBuf;
        }

        public void Add(Thing obj)
        {
            ++version;
            if (obj.opaque)
            {
                _opaque.Add(obj);
                _opaqueRemove.Remove(obj);
            }
            else
            {
                _transparent.Add(obj);
                _transparentRemove.Remove(obj);
            }
        }

        public void Remove(Thing obj)
        {
            ++version;
            if (obj.opaque)
                _opaque.Remove(obj);
            else
                _transparent.Remove(obj);
        }

        public void RemoveSoon(Thing obj)
        {
            ++version;
            if (obj.opaque)
                _opaqueRemove.Add(obj);
            else
                _transparentRemove.Add(obj);
        }

        public void Clear()
        {
            ++version;
            _transparent.Clear();
            _transparentRemove.Clear();
            _opaque.Clear();
            _opaqueRemove.Clear();
        }
    }
}
