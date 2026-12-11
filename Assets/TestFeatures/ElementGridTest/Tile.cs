using System;
using Unity.Entities;
using Unity.Mathematics;

namespace ElementGrid
{
    [Serializable, InternalBufferCapacity(0)]
    internal struct Tile : IBufferElementData
    {
        public float water, fire, wood, wind, charge;

        internal float Value(int index)
        {
            switch (index)
            {
                case 0: return water;
                case 1: return fire;
                case 2: return wood;
                case 3: return wind;
                default: return charge;
            }
        }

        internal void Set(int index, float value)
        {
            value = math.max(0f, value);
            switch (index)
            {
                case 0: water = value; break;
                case 1: fire = value; break;
                case 2: wood = value; break;
                case 3: wind = value; break;
                case 4: charge = value; break;
            }
        }

        internal void React()
        {
            ExtinguishFire();
            if (wood > 0)
            {
                GrowWood();
                //LimitCharge();
                IgniteWood();
                BurnWood();
            }
            GenerateWind();
            DecayCharge();
            DecayWind();
        }

        // 熄火：水和火按相同数值抵消。
        void ExtinguishFire()
        {
            float extinguish = math.min(2, math.min(water, fire));
            fire -= extinguish;
            water -= extinguish;
        }

        // 养木：把本次实际吸收的水转为等量的木。
        void GrowWood()
        {
            wood += AbsorbWater();
        }

        // 吸水：扣除水，返回实际吸收量。
        float AbsorbWater()
        {
            float absorbed = math.min(1, water);
            water -= absorbed;
            return absorbed;
        }

        // 断电：有木的地块最多保留 10 点电。
        void LimitCharge()
        {
            charge = math.min(charge, 10);
        }

        // 引燃：无火时消耗电，用木点起初始火焰。
        void IgniteWood()
        {
            if (charge >= 20)
            {
                charge -= 3;
                float spark = math.min(3, wood);
                wood -= spark;
                fire += spark;
            }
        }

        // 燃木：基础燃木和风助燃的木一起转成火。
        void BurnWood()
        {
            if (fire > 0)
            {
                float burn = math.min(wood, 1);
                float total = burn + FanFlames(wood - burn);
                wood -= total;
                fire += total;
            }
        }

        // 助燃：只为基础燃木后还可烧的木消耗风，返回额外燃木量。
        float FanFlames(float remainingWood)
        {
            float boost = math.min(math.max(0, remainingWood), math.min(1, wind));
            wind -= boost;
            return boost;
        }

        // 生风：消耗一部分剩余的火，生成等量的风。
        void GenerateWind()
        {
            float draft = math.min(1, fire * 0.1f);
            fire -= draft;
            wind += draft;
        }

        // 渐弱：每步减少电值，下限为零。
        void DecayCharge()
        {
            charge = math.max(0, charge - 0.5f);
        }

        // 渐弱：每步减少风值，下限为零。
        void DecayWind()
        {
            wind = math.max(0, wind - 0.5f);
        }
    }
}
