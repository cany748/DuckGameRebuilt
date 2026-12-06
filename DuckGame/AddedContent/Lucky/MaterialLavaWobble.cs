using Microsoft.Xna.Framework.Graphics;
using System;

namespace DuckGame
{
    public class MaterialLavaWobble : FullscreenMaterial
    {
        private readonly EffectParameter _pTime;
        private readonly EffectParameter _pMult;
        private readonly EffectParameter _pGL;
        private readonly EffectParameter _pGR;
        private readonly EffectParameter _pGT;
        private readonly EffectParameter _pGB;
        private readonly EffectParameter _pUvL;
        private readonly EffectParameter _pUvB;
        private readonly EffectParameter _pUvT;
        private readonly EffectParameter _pUvR;

        public MaterialLavaWobble(FluidPuddle thing)
        {
            theOne = thing;
            _effect = Content.Load<MTEffect>("Shaders/lavaWobble");
            if (_effect != null && _effect.effect != null)
            {
                EffectParameterCollection p = _effect.effect.Parameters;
                _pTime = p["time"];
                _pMult = p["mult"];
                _pGL = p["gL"];
                _pGR = p["gR"];
                _pGT = p["gT"];
                _pGB = p["gB"];
                _pUvL = p["uvL"];
                _pUvB = p["uvB"];
                _pUvT = p["uvT"];
                _pUvR = p["uvR"];
            }
        }
        public float time;
        public Vec2 topLeft;
        public Vec2 bottomRight;
        public FluidPuddle theOne;
        public float mult;
        public override void Apply()
        {
            if (MonoMain.UpdateLerpState) time += 0.07f;

            float halfX = Maths.Clamp(theOne.collisionSize.x * 0.5f, 0f, 16f);
            topLeft = theOne.topLeft - new Vec2(halfX, Maths.Clamp(theOne.collisionSize.y, 16f, 48f));
            bottomRight = theOne.bottomRight + new Vec2(halfX, 0f);

            //transform from game to screen to uv
            _pTime?.SetValue(time);
            _pMult?.SetValue(mult * DGRSettings.HeatWaveMultiplier);
            _pGL?.SetValue(topLeft.x);
            _pGR?.SetValue(bottomRight.x);
            _pGT?.SetValue(topLeft.y);
            _pGB?.SetValue(bottomRight.y);

            int width = (int)Resolution._device.PreferredBackBufferWidth;
            int height = (int)Resolution._device.PreferredBackBufferHeight;
            Camera cam = Level.current.camera;

            if (Math.Abs(((float)width / (float)height) - cam.aspect) > 0.01f)
            {
                height = (int)(width / cam.aspect) + 1;
            }

            Matrix camMat = cam.getMatrix();
            Vec3 vec3 = Vec3.Transform(new Vec3(topLeft.x, topLeft.y, 0f), camMat);
            _pUvL?.SetValue(vec3.x / width);
            _pUvB?.SetValue(vec3.y / height);
            vec3 = Vec3.Transform(new Vec3(bottomRight.x, bottomRight.y, 0f), camMat);
            _pUvT?.SetValue(vec3.y / height);
            _pUvR?.SetValue(vec3.x / width);

            Graphics.device.SamplerStates[1] = SamplerState.PointClamp;
            base.Apply();
        }
    }
}
