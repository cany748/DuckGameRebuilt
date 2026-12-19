using Microsoft.Xna.Framework.Graphics;
using System.IO;

namespace DuckGame
{
    public class Tex2D : Tex2DBase
    {
        protected Texture2D _base;
        public bool skipSpriteAtlas;
        private RenderTarget2D _effectTexture;

        public RenderTarget2D effectTexture
        {
            get
            {
                if (_effectTexture == null)
                    _effectTexture = new RenderTarget2D(width, height);
                return _effectTexture;
            }
        }
        public string Namebase
        {
            get
            {
                return _base.Name;
            }
            set
            {
                _base.Name = value;
                _atlasCount = -1;
            }
        }
        public Texture2D Texbase => _base;

        // The sprite atlas offset of a texture doesn't change, but looking it up hashes the texture
        // name on every sprite drawn; the cache follows the atlas dictionary and the texture name.
        private System.Collections.Generic.Dictionary<string, Microsoft.Xna.Framework.Rectangle> _atlasDictionary;
        private int _atlasCount = -1;
        private Texture2D _atlasBase;
        private string _atlasName;
        private bool _atlasFound;
        private Microsoft.Xna.Framework.Rectangle _atlasOffset;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal bool TryGetAtlasOffset(out Microsoft.Xna.Framework.Rectangle offset)
        {
            System.Collections.Generic.Dictionary<string, Microsoft.Xna.Framework.Rectangle> atlas = Content.offests;
            if (!ReferenceEquals(atlas, _atlasDictionary) || atlas.Count != _atlasCount || !ReferenceEquals(_base, _atlasBase) || !ReferenceEquals(_base?.Name, _atlasName))
                RefreshAtlasOffset(atlas);
            offset = _atlasOffset;
            return _atlasFound;
        }

        private void RefreshAtlasOffset(System.Collections.Generic.Dictionary<string, Microsoft.Xna.Framework.Rectangle> atlas)
        {
            _atlasDictionary = atlas;
            _atlasCount = atlas.Count;
            _atlasBase = _base;
            string name = _base?.Name;
            _atlasName = name;
            // The atlas is built from the PNGs; a texture loaded from an XNB of another size (the 14x14 button
            // icons are 13x14 in the atlas) would read the neighbouring sprite past the edge, so it is drawn
            // from its own texture.
            _atlasFound = name != null && atlas.TryGetValue(name, out _atlasOffset)
                && _atlasOffset.Width >= width && _atlasOffset.Height >= height;
        }
        public override object nativeObject => _base;

        // _base.Width/Height cached for the Switch build: read for every sprite drawn, and a texture never
        // changes size. Only BigBoyTex2D overrides width/height.
        internal int _baseWidth = -1;
        internal int _baseHeight = -1;
        internal bool _isScaled;

#if SWITCH
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal int FastWidth() => _isScaled ? width : _baseWidth;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal int FastHeight() => _isScaled ? height : _baseHeight;
#else
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal int FastWidth() => width;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal int FastHeight() => height;
#endif

        private void SetBase(Texture2D tex)
        {
            _base = tex;
            _baseWidth = tex == null ? -1 : tex.Width;
            _baseHeight = tex == null ? -1 : tex.Height;
            _atlasCount = -1;
        }

#if SWITCH
        public override int width => _base == null ? -1 : _baseWidth;

        public override int height => _base == null ? -1 : _baseHeight;
#else
        // Desktop mods may set _base themselves.
        public override int width => _base == null ? -1 : _base.Width;

        public override int height => _base == null ? -1 : _base.Height;
#endif

        internal Tex2D(Texture2D tex, string texName, short curTexIndex = 0)
          : base(texName, curTexIndex)
        {
            SetBase(tex);
            _frameWidth = tex.Width;
            _frameHeight = tex.Height;
        }

        public Tex2D(int width, int height)
          : base("__internal", 0)
        {
            SetBase(new Texture2D(Graphics.device, width, height, false, SurfaceFormat.Color));
            _frameWidth = width;
            _frameHeight = height;
            Content.AssignTextureIndex(this);
        }
        public void SaveAsPng(Stream stream, int width, int height)
        {
            if (_base == null)
                return;
            _base.SaveAsPng(stream, width, height);
        }
        public override void GetData<T>(T[] data)
        {
            if (_base == null)
                return;
            _base.GetData(data);
        }

        public override Color[] GetData()
        {
            if (_base == null)
                return null;
            Color[] data = new Color[_base.Width * _base.Height];
            _base.GetData(data);
            return data;
        }

        public Color[,] GetData2D()
        {
            Color[] rawData = GetData();
            Color[,] data2D = new Color[_base.Width, _base.Height];
            
            for (int y = 0, i = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++, i++)
                {
                    data2D[x, y] = rawData[i];
                }
            }

            return data2D;
        }

        public override void SetData<T>(T[] colors)
        {
            if (_base == null)
                return;
            _base.SetData(colors);
        }

        public override void SetData(Color[] colors)
        {
            if (_base == null)
                return;
            _base.SetData(colors);
        }

        protected override void DisposeNative()
        {
            if (_base == null)
                return;
            if (!Graphics.disposingObjects)
            {
                lock (Graphics.objectsToDispose)
                    Graphics.objectsToDispose.Add(_base);
            }
            SetBase(null);
        }

        public static implicit operator Texture2D(Tex2D tex) => tex._base;

        public static implicit operator Tex2D(Texture2D tex)
        {
            return Content.GetTex2D(tex);
        }
    }
}
