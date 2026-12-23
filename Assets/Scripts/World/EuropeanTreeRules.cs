using System;

namespace Aetherfall.World
{
    internal enum EuropeanTreeSpecies { Oak, Beech, Birch, Spruce, Pine, Willow, Alder }

    // Shared by the actual tree generator and the engine-independent CI harness.
    // The dimensions are procedural art parameters in metres before local instance scale.
    internal static class EuropeanTreeRules
    {
        internal readonly struct Profile
        {
            internal readonly float Height, CrownRadius, TrunkRadius, CrownStart, Lean, Rise, LeafLength, LeafWidth;
            internal readonly int Branches;
            internal Profile(float height,float crown,float trunk,float start,float lean,float rise,
                float leafLength,float leafWidth,int branches)
            {
                Height=height; CrownRadius=crown; TrunkRadius=trunk; CrownStart=start;
                Lean=lean; Rise=rise; LeafLength=leafLength; LeafWidth=leafWidth; Branches=branches;
            }
        }

        internal const int SpeciesCount=7, AgeCount=3, FormCount=2;
        private static readonly Profile[] Profiles={
            new Profile(5.1f,2.1f,.27f,.32f,.17f,.28f,.135f,.052f,12), // oak: broad, irregular
            new Profile(6.2f,1.65f,.22f,.34f,.09f,.48f,.108f,.041f,13), // beech: tall rounded crown
            new Profile(5.8f,1.22f,.13f,.40f,.19f,.43f,.073f,.032f,11), // birch: slim taper
            new Profile(6.5f,1.48f,.16f,.12f,.045f,-.15f,.085f,.022f,16), // spruce: low skirt, tapering tiers
            new Profile(6.4f,1.66f,.20f,.57f,.24f,.13f,.125f,.018f,10), // pine: elevated umbrella
            new Profile(4.6f,2.15f,.24f,.27f,.21f,.09f,.145f,.018f,12), // willow: drooping outer shoots
            new Profile(5.4f,1.45f,.19f,.31f,.10f,.40f,.098f,.045f,12) // alder: moist sites, rounded crown
        };
        internal static Profile Get(EuropeanTreeSpecies species)=>Profiles[(int)species];

        internal static uint Hash(int x,int z,int variant)
        {
            unchecked
            {
                uint h=(uint)x*0x9E3779B1u^(uint)z*0x85EBCA77u^(uint)variant*0xC2B2AE3Du;
                h^=h>>16; h*=0x7FEB352Du; h^=h>>15; h*=0x846CA68Bu; h^=h>>16;
                return h;
            }
        }
        internal static EuropeanTreeSpecies Select(int region,float moisture,float shore,uint seed,bool referenceOak)
        {
            if(referenceOak)return EuropeanTreeSpecies.Oak;
            // Tilt the mix by habitat, not by arbitrary recolouring. A shore tree
            // still has to pass the real terrain, water and route exclusion gates.
            int roll=(int)(seed%100u);
            if(moisture>=.53f&&shore>=10f&&shore<=48f)
                return roll<45?EuropeanTreeSpecies.Willow:roll<80?EuropeanTreeSpecies.Alder:EuropeanTreeSpecies.Birch;
            if(moisture>=.67f)return roll<40?EuropeanTreeSpecies.Alder:roll<70?EuropeanTreeSpecies.Beech:EuropeanTreeSpecies.Oak;
            if(region==3)return roll<46?EuropeanTreeSpecies.Spruce:roll<72?EuropeanTreeSpecies.Pine:
                roll<90?EuropeanTreeSpecies.Birch:EuropeanTreeSpecies.Beech;
            if(moisture<.34f)return roll<65?EuropeanTreeSpecies.Pine:roll<86?EuropeanTreeSpecies.Birch:EuropeanTreeSpecies.Oak;
            return roll<43?EuropeanTreeSpecies.Oak:roll<76?EuropeanTreeSpecies.Beech:
                roll<91?EuropeanTreeSpecies.Birch:EuropeanTreeSpecies.Pine;
        }
        internal static int Age(uint seed)
        {
            uint roll=(seed>>8)%100u;
            return roll<31?0:roll<81?1:2;
        }
        internal static int Form(uint seed)=>(int)((seed>>16)&1u);
        internal static float AgeHeight(int age)=>age==0?.69f:age==1?1f:1.28f;
        internal static float AgeRadius(int age)=>age==0?.58f:age==1?1f:1.38f;
        internal static float AgeCrown(int age)=>age==0?.65f:age==1?1f:1.22f;
        internal static int CacheKey(EuropeanTreeSpecies species,int age,int form,bool referenceOak)
        {
            if((int)species<0||(int)species>=SpeciesCount||age<0||age>=AgeCount||form<0||form>=FormCount)
                throw new ArgumentOutOfRangeException(nameof(species));
            return (((int)species*AgeCount+age)*FormCount+form)*2+(referenceOak?1:0);
        }

        internal static float CrownEnvelope(EuropeanTreeSpecies species,float t)
        {
            t=Math.Max(0f,Math.Min(1f,t));
            switch(species)
            {
                case EuropeanTreeSpecies.Spruce: return .11f+.89f*(1f-t);
                case EuropeanTreeSpecies.Pine: return .35f+.65f*(float)Math.Sin(Math.PI*(.15f+.8f*t));
                case EuropeanTreeSpecies.Oak: return .28f+.72f*(float)Math.Sin(Math.PI*(.22f+.73f*t));
                case EuropeanTreeSpecies.Willow: return .52f+.48f*(float)Math.Sin(Math.PI*(.12f+.78f*t));
                case EuropeanTreeSpecies.Beech: return .18f+.82f*(float)Math.Sin(Math.PI*(.10f+.86f*t));
                case EuropeanTreeSpecies.Birch: return .16f+.84f*(float)Math.Sin(Math.PI*(.07f+.91f*t));
                default: return .21f+.79f*(float)Math.Sin(Math.PI*(.14f+.82f*t));
            }
        }
    }
}
