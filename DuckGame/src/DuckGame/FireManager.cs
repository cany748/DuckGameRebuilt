using System;

namespace DuckGame
{
    public class FireManager
    {
        private static int _curFireID;
        private static int _curUpdateID;
        private static int _curSmokeID;

        public static int GetFireID()
        {
            ++_curFireID;
            if (_curFireID > 20)
                _curFireID = 0;
            return _curFireID;
        }

        public static int GetSmokeID()
        {
            ++_curSmokeID;
            if (_curSmokeID > 20)
                _curSmokeID = 0;
            return _curSmokeID;
        }

        private static QuadTreeObjectList.MaterialThingSlot[] _fireHits = new QuadTreeObjectList.MaterialThingSlot[32];

        public static void Update()
        {
            if (Recorderator.Playing) return;
            QuadTreeObjectList things = Level.current.things;
            Thing[] fires = things.GetDynamicObjects(TypeId<SmallFire>.Id, typeof(SmallFire));
            for (int fi = 0; fi < fires.Length; fi++)
            {
                SmallFire litBy = (SmallFire)fires[fi];
                if (litBy.y >= -2000f && litBy.fireID == _curUpdateID && litBy.alpha > 0.5f)
                {
                    Thing thing = null;
                    if (litBy.stick != null && (litBy.stick is DartGun || litBy.stick is Chaindart))
                        thing = litBy.stick.owner;
                    litBy.doFloat = false;
                    things.CollisionCircleAllMaterial(litBy.position + new Vec2(0f, -4f), 6f, ref _fireHits, out int hitCount);
                    for (int hi = 0; hi < hitCount; hi++)
                    {
                        MaterialThing materialThing = _fireHits[hi].Item;
                        if (materialThing != thing)
                        {
                            materialThing.DoHeatUp(0.05f, litBy.position);
                            if (materialThing.isServerForObject)
                            {
                                if (materialThing is FluidPuddle)
                                {
                                    litBy.doFloat = true;
                                    FluidPuddle fluidPuddle = materialThing as FluidPuddle;
                                    if (fluidPuddle.data.flammable <= 0.5f && fluidPuddle.data.heat < 0.5f && fluidPuddle.data.douseFire > 0.5f)
                                    {
                                        Level.Remove(litBy);
                                        break;
                                    }
                                }
                                Duck duck = materialThing as Duck;
                                if (duck != null && (duck.slideBuildup > 0f && duck.sliding || duck.holdObject is Sword && (duck.holdObject as Sword)._slamStance))
                                {
                                    if (DGRSettings.S_ParticleMultiplier != 0)
                                    {
                                        SmallSmoke smallSmoke = SmallSmoke.New(litBy.x + Rando.Float(-1f, 1f), litBy.y + Rando.Float(-1f, 1f));
                                        smallSmoke.vSpeed -= Rando.Float(0.1f, 0.2f);
                                        Level.Add(smallSmoke);
                                    }
                                    Level.Remove(litBy);
                                }
                                else if (Rando.Float(1000f) < materialThing.flammable * 1000f && (litBy.whoWait == null || duck != litBy.whoWait))
                                    materialThing.Burn(litBy.position + new Vec2(0f, 4f), litBy);
                            }
                        }
                    }
                    if (hitCount > 0)
                        Array.Clear(_fireHits, 0, hitCount);
                }
            }
            Thing[] puddles = things.GetDynamicObjects(TypeId<FluidPuddle>.Id, typeof(FluidPuddle));
            Thing[] sparkList = null;
            for (int pi = 0; pi < puddles.Length; pi++)
            {
                FluidPuddle puddle = (FluidPuddle)puddles[pi];
                if (puddle.data.flammable <= 0.5)
                    puddle.onFire = false;
                else if (puddle.onFire && puddle.fireID == _curUpdateID && puddle.alpha > 0.5)
                {
                    things.CollisionRectAllMaterial(puddle.topLeft + new Vec2(0f, -4f), puddle.topRight + new Vec2(0f, 2f), puddle, ref _fireHits, out int hitCount);
                    for (int hi = 0; hi < hitCount; hi++)
                    {
                        MaterialThing materialThing = _fireHits[hi].Item;
                        if (materialThing.isServerForObject)
                        {
                            if ((!(materialThing is Duck duck) || duck.slideBuildup <= 0f) && Rando.Float(1000f) < materialThing.flammable * 1000f)
                                materialThing.Burn(puddle.position + new Vec2(0f, 4f), puddle);
                            materialThing.DoHeatUp(0.05f, puddle.position);
                        }
                    }
                    if (hitCount > 0)
                        Array.Clear(_fireHits, 0, hitCount);
                }
                else if (!puddle.onFire)
                {
                    if (sparkList == null)
                        sparkList = things.GetDynamicObjects(TypeId<Spark>.Id, typeof(Spark));
                    if (sparkList.Length > 0)
                    {
                        Rectangle rectangle = puddle.rectangle;
                        float rx1 = rectangle.x;
                        float rx2 = rx1 + rectangle.width;
                        float ry1 = rectangle.y;
                        float ry2 = ry1 + rectangle.height;
                        for (int si = 0; si < sparkList.Length; si++)
                        {
                            Spark sparks = (Spark)sparkList[si];
                            if (sparks.x > rx1 && sparks.x < rx2 && sparks.y > ry1 && sparks.y < ry2)
                            {
                                puddle.Burn(puddle.position, sparks);
                                break;
                            }
                        }
                    }
                }
            }
            Thing[] smokes = things.GetDynamicObjects(TypeId<ExtinguisherSmoke>.Id, typeof(ExtinguisherSmoke));
            for (int ei = 0; ei < smokes.Length; ei++)
            {
                ExtinguisherSmoke extinguisherSmoke = (ExtinguisherSmoke)smokes[ei];
                if (extinguisherSmoke.smokeID == _curUpdateID)
                {
                    foreach (SmallFire smallFire in Level.CheckCircleAll<SmallFire>(extinguisherSmoke.position + new Vec2(0f, -8f), 12f))
                    {
                        if (extinguisherSmoke.scale.x > 1f)
                            smallFire.SuckLife(10f);
                    }
                    things.CollisionCircleAllMaterial(extinguisherSmoke.position + new Vec2(0f, -8f), 4f, ref _fireHits, out int hitCount);
                    for (int hi = 0; hi < hitCount; hi++)
                    {
                        MaterialThing materialThing = _fireHits[hi].Item;
                        if (extinguisherSmoke.scale.x > 1f)
                            materialThing.spreadExtinguisherSmoke = 1f;
                        if (materialThing.physicsMaterial == PhysicsMaterial.Metal)
                            materialThing.DoFreeze(0.03f, extinguisherSmoke.position);
                        if (materialThing.onFire && Rando.Float(1000f) > materialThing.flammable * 650f)
                            materialThing.Extinquish();
                    }
                    if (hitCount > 0)
                        Array.Clear(_fireHits, 0, hitCount);
                }
            }
            ++_curUpdateID;
            if (_curUpdateID <= 20)
                return;
            _curUpdateID = 0;
        }
    }
}
