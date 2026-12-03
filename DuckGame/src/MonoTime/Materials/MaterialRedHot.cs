using Microsoft.Xna.Framework.Graphics;

namespace DuckGame
{
    public class MaterialRedHot : Material
    {
        private Tex2D _goldTexture;
        private Thing _thing;
        public float intensity;
        private EffectParameter _pWidth;
        private EffectParameter _pHeight;
        private EffectParameter _pXpos;
        private EffectParameter _pYpos;
        private EffectParameter _pIntensity;

        public MaterialRedHot(Thing t)
        {
            spsupport = false;
            _effect = Content.Load<MTEffect>("Shaders/redhot");
            _goldTexture = Content.Load<Tex2D>("redHot");
            _thing = t;
            if (_effect?.effect != null)
            {
                EffectParameterCollection p = _effect.effect.Parameters;
                _pWidth = p["width"];
                _pHeight = p["height"];
                _pXpos = p["xpos"];
                _pYpos = p["ypos"];
                _pIntensity = p["intensity"];
            }
        }

        public override void Apply()
        {
            if (Graphics.device.Textures[0] != null)
            {
                Tex2D tex = _thing.graphic.texture;
                _pWidth?.SetValue(tex.frameWidth / tex.FastWidth());
                _pHeight?.SetValue(tex.frameHeight / tex.FastHeight());
                _pXpos?.SetValue(_thing.x);
                _pYpos?.SetValue(_thing.y);
                _pIntensity?.SetValue(intensity);
            }
            Graphics.device.Textures[1] = (Texture2D)_goldTexture;
            Graphics.device.SamplerStates[1] = SamplerState.PointWrap;
            base.Apply();
        }
    }
}
