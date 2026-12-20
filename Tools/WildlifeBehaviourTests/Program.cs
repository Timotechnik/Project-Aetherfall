using System;
using Aetherfall.Campaign;
using Aetherfall.World;

internal static class Program
{
    private static int checkedCount;
    private static void Require(bool condition,string name)
    {
        if(!condition)throw new InvalidOperationException(name);
        checkedCount++;
    }

    private static int Main()
    {
        Require(WildlifeBehaviour.SuitableGround(3.1f,.84f,.119f,.13f,true),"safe nursery");
        Require(!WildlifeBehaviour.SuitableGround(3f,.84f,.119f,.13f,true),"nursery shore clearance");
        Require(!WildlifeBehaviour.SuitableGround(3.1f,.839f,.119f,.13f,true),"nursery slope");
        Require(!WildlifeBehaviour.SuitableGround(3.1f,.84f,.12f,.13f,true),"road mask");
        Require(!WildlifeBehaviour.SuitableGround(3.1f,.84f,.119f,.129f,true),"forage density");
        Require(!WildlifeBehaviour.SuitableGround(float.NaN,1f,0f,1f,false),"NaN");
        Require(WildlifeBehaviour.MaySpawn(36f*36f,11,12),"spawn enter boundary");
        Require(!WildlifeBehaviour.MaySpawn(35.9f*35.9f,11,12),"spawn proximity");
        Require(WildlifeBehaviour.MaySpawn(210f*210f,11,12),"spawn outer boundary");
        Require(!WildlifeBehaviour.MaySpawn(211f*211f,11,12),"spawn distance");
        Require(!WildlifeBehaviour.MaySpawn(100f*100f,12,12),"population cap");
        Require(!WildlifeBehaviour.MaySleep(275f*275f)&&WildlifeBehaviour.MaySleep(276f*276f),"sleep hysteresis");

        Require(WildlifeBehaviour.IsFeedingTime(4f)&&!WildlifeBehaviour.IsFeedingTime(9f),"dawn");
        Require(WildlifeBehaviour.IsFeedingTime(17f)&&!WildlifeBehaviour.IsFeedingTime(22f),"dusk");
        Require(WildlifeBehaviour.IsFeedingTime(28f)&&WildlifeBehaviour.IsFeedingTime(-5f),"time wrap");
        Require(!WildlifeBehaviour.IsFeedingTime(float.NaN),"invalid hour");
        Require(WildlifeBehaviour.Seed(-1,4,0xD33)==WildlifeBehaviour.Seed(-1,4,0xD33),"seed replay");
        Require(WildlifeBehaviour.Seed(-1,4,0xD33)!=WildlifeBehaviour.Seed(4,-1,0xD33),"coordinate distinction");
        var seeds=new System.Collections.Generic.HashSet<uint>();
        for(int x=0;x<10;x++)
        for(int z=0;z<8;z++)
        for(int member=0;member<3;member++)
            Require(seeds.Add(WildlifeBehaviour.Seed(x,z,0xD33+member)),"unique world record seed");

        var deer=new DeerNeeds(.6f,.2f,.2f);
        Require(deer.Step(0f,5f,0f,20f,.5f,100f,false,DeerMotionState.Stand,false,.5f)==DeerMotionState.Graze,"dawn feeding");
        float hunger=deer.Hunger;
        for(int i=0;i<20;i++)deer.Step(1f,5f,0f,20f,.5f,100f,false,DeerMotionState.Graze,false,.5f);
        Require(deer.Hunger<hunger,"feeding reduces hunger");
        Require(deer.Step(1f,5f,0f,20f,.5f,10f,false,DeerMotionState.Stand,false,.5f)==DeerMotionState.Flee,"flight");
        Require(deer.Step(1f,5f,0f,20f,.5f,22f,false,DeerMotionState.Flee,false,.5f)==DeerMotionState.Flee,"alert hysteresis");
        for(int i=0;i<7;i++)deer.Step(1f,12f,0f,20f,.5f,100f,false,DeerMotionState.Stand,false,.5f);
        Require(deer.State!=DeerMotionState.Flee&&deer.Alarm==0f,"alarm recovery");
        Require(deer.Step(0f,12f,0f,20f,.5f,100f,true,DeerMotionState.Stand,false,.5f)==DeerMotionState.Flee,"direct group alarm");

        var thirst=new DeerNeeds(.1f,.9f,.1f);
        Require(thirst.Step(0f,12f,0f,8f,.3f,100f,false,DeerMotionState.Stand,false,.5f)==DeerMotionState.Walk,"seek bank");
        Require(thirst.Step(0f,12f,0f,1f,.3f,100f,false,DeerMotionState.Stand,false,.5f)==DeerMotionState.Walk,"face bank");
        Require(thirst.Step(0f,12f,0f,1f,.3f,100f,false,DeerMotionState.Stand,true,.5f)==DeerMotionState.Drink,"drink");
        float before=thirst.Thirst;
        for(int i=0;i<10;i++)thirst.Step(1f,12f,0f,1f,.3f,100f,false,DeerMotionState.Drink,true,.5f);
        Require(thirst.Thirst<before,"hydration");
        var inland=new DeerNeeds(.1f,.9f,.1f);
        Require(inland.Step(0f,12f,0f,1000f,.6f,100f,false,DeerMotionState.Stand,false,.6f)==DeerMotionState.Graze,"moist inland forage");
        var storm=new DeerNeeds(.1f,.1f,.1f);
        Require(storm.Step(0f,5f,.95f,20f,.6f,100f,false,DeerMotionState.Stand,false,.5f)==DeerMotionState.Stand,"storm shelter");
        float saved=storm.Hunger;
        storm.Step(0f,5f,.95f,20f,.6f,100f,false,DeerMotionState.Stand,false,.5f);
        Require(storm.Hunger==saved,"pause");
        storm.Step(float.NaN,5f,.95f,20f,.6f,100f,false,DeerMotionState.Stand,false,.5f);
        Require(storm.Hunger==saved,"invalid dt");

        int meadowCount=0,midCount=0,farCount=0;
        for(int p=-3;p<=3;p++)
        for(int x=0;x<MeadowStreamingRules.QualityCells;x++)
        for(int z=0;z<MeadowStreamingRules.QualityCells;z++)
        {
            uint seed=MeadowStreamingRules.CellSeed(p,4,x,z);
            bool near=MeadowStreamingRules.KeepCandidate(seed,0);
            bool mid=MeadowStreamingRules.KeepCandidate(seed,1);
            bool far=MeadowStreamingRules.KeepCandidate(seed,2);
            Require(near&&(!far||mid),"nested LOD sample");
            uint a=seed,b=MeadowStreamingRules.CellSeed(p,4,x,z);
            for(int i=0;i<5;i++)
                Require(MeadowStreamingRules.Next01(ref a)==MeadowStreamingRules.Next01(ref b),"stable sampled position/attributes");
            meadowCount++;
            if(mid)midCount++;
            if(far)farCount++;
        }
        Require(midCount>meadowCount*.55f&&midCount<meadowCount*.70f&&
            farCount>meadowCount*.33f&&farCount<meadowCount*.47f,"LOD candidate budgets");
        Require(MeadowStreamingRules.Tier(2,0,false)==0&&MeadowStreamingRules.Tier(3,0,false)==2&&
            MeadowStreamingRules.Tier(2,2,false)==2&&MeadowStreamingRules.Tier(1,2,false)==0,"LOD hysteresis");
        Require(MeadowStreamingRules.KeepLoaded(4,3)&&!MeadowStreamingRules.KeepLoaded(5,3),"outer retention");
        Require(MeadowStreamingRules.Tier(3,2,true)==0,"legacy detail policy");
        Console.WriteLine($"MEADOW_RULES_PASS stable strata: {meadowCount} master, {midCount} medium, {farCount} far.");
        Console.WriteLine($"WILDLIFE_RULES_PASS {checkedCount} assertions against production C#.");
        return 0;
    }
}
