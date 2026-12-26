using System;

namespace Aetherfall.World
{
    internal static class AerialFaunaRules
    {
        internal const int Birds=4, Butterflies=10;
        internal static int Limit(bool insect,bool legacy)=>insect?(legacy?4:Butterflies):(legacy?2:Birds);
        internal static bool ActiveWeather(bool insect,float hour,float storm)=>
            hour>=(insect?8f:5.5f)&&hour<=(insect?18.5f:20.5f)&&storm<(insect?.55f:.82f);
        internal static bool Habitat(bool insect,float density,float road,float shore,float slope,float forestFloor)=>
            LandscapeStreamingRules.MeadowGround(density,road,shore,slope)&&
            density>=(insect?.36f:.22f)&&forestFloor<(insect?.32f:.40f);
        internal static float SpawnMin(bool insect)=>insect?4f:18f;
        internal static float SpawnMax(bool insect)=>insect?14f:48f;
        internal static float RetireDistance(bool insect)=>insect?23f:80f;
        internal static float PathRadius(bool insect)=>insect?1.15f:5.2f;
        internal static float Height(float t,bool insect)=>(float)Math.Sin(Math.PI*Math.Max(0f,Math.Min(1f,t)))*(insect?.63f:3.2f);
        internal static float FlightDuration(bool insect)=>insect?6.5f:8.5f;
        internal static float RestDuration(bool insect)=>insect?2.8f:3.5f;
        internal static float Fraction(uint h)=>(h&0xffffffu)/16777216f;
    }
}
