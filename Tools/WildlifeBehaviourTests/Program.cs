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

    private static void CheckHumanMotion()
    {
        int prior=checkedCount;
        Require(HumanMotionRules.CanRoll(true,true,true,true,false,false,1f,12f),"grounded moving sprint/crouch roll");
        for(int i=0;i<64;i++)
        {
            bool g=(i&1)!=0,d=(i&2)!=0,b=(i&4)!=0,c=(i&8)!=0,a=(i&16)!=0,h=(i&32)!=0;
            Require(HumanMotionRules.CanRoll(g,d,b,c,a,h,1f,12f)==(g&&d&&b&&c&&!a&&!h),"roll gates");
        }
        Require(!HumanMotionRules.CanRoll(true,true,true,true,false,false,.1f,100f),"no standing roll");
        Require(!HumanMotionRules.CanRoll(true,true,true,true,false,false,1f,11.99f),"roll energy gate");
        var motion=new HumanMotionState();
        Require(motion.BeginRoll()&&!motion.BeginRoll()&&motion.Locked,"single active roll");
        float last=-1f;
        for(int i=0;i<=100;i++)
        {
            float t=i/100f,x=HumanMotionRules.RollTurn(t);
            Require(x>=last&&x<=360f,"monotone full roll");
            Require(HumanMotionRules.RollTuck(t)>=0f&&HumanMotionRules.RollTuck(t)<=1f,"bounded tuck");
            Require(HumanMotionRules.RollSpeed(t)>=2.2f&&HumanMotionRules.RollSpeed(t)<=6.01f,"bounded displacement rate");
            float grip=HumanMotionRules.GripAmount(t),carry=HumanMotionRules.CarryAmount(t);
            Require(grip>=0f&&grip<=1f&&carry>=0f&&carry<=1f,"bounded reach and grip");
            if(carry>1e-5f)Require(HumanMotionRules.Contact(t),"object lift only after contact");
            last=x;
        }
        Require(HumanMotionRules.RollTurn(0f)==0f&&HumanMotionRules.RollTurn(1f)==360f,"full revolution");
        motion.Advance(.30f);motion.EndRoll();Require(!motion.Locked,"collision cancels roll");
        motion.Land(2f);Require(!motion.Recovering,"small steps don't trigger landing");
        motion.Land(12f);Require(motion.Locked&&motion.ImpactStrength==1f,"hard landing");
        Require(!motion.BeginRoll(),"recovery prevents roll");
        for(int i=0;i<100;i++)motion.Advance(.02f);
        Require(!motion.Recovering&&!motion.Locked&&motion.ImpactStrength==0f,"recovery terminates");
        Require(motion.BeginRoll(),"roll after recovery");motion.Advance(2f);
        Require(!motion.Rolling&&motion.RollPhase==1f,"large delta finite");
        motion.Land(float.NaN);Require(!motion.Locked,"invalid impact");
        motion.Reset();Require(!motion.Recovering&&!motion.Rolling,"teleport/vehicle/death reset");
        Console.WriteLine($"HUMAN_MOTION_RULES_PASS {checkedCount-prior} production timing, contact and transition assertions.");
    }

    private static void CheckRegionalWeather()
    {
        int prior=checkedCount;
        for(int zone=-1;zone<=5;zone++)
        {
            bool valid=zone>=0&&zone<5, rain=zone==0||zone==3;
            Require(RegionalWeatherRules.IsRainZone(zone)==rain,"precipitation zone identity");
            for(int i=0;i<=100;i++)
            {
                float storm=i/100f;
                foreach(bool roof in new[]{false,true})
                foreach(bool legacy in new[]{false,true})
                {
                    float r=RegionalWeatherRules.RainStrength(storm,zone,roof);
                    float a=RegionalWeatherRules.AerosolStrength(storm,zone,roof);
                    Require(r>=0f&&r<=1f&&a>=0f&&a<=1f&&!(r>0f&&a>0f),
                        "rain and aerosol never share a regional emission");
                    Require((r>0f)==(valid&&rain&&!roof&&storm>.24f)&&
                            (a>0f)==(valid&&!rain&&!roof&&storm>.24f),
                        "precipitation threshold and shelter");
                    Require(RegionalWeatherRules.RainEmission(storm,zone,roof,legacy)*1.35f<=RegionalWeatherRules.RainParticleCap&&
                            RegionalWeatherRules.AerosolEmission(storm,zone,roof,legacy)*3.5f<=RegionalWeatherRules.AerosolParticleCap,
                        "emission lifetime fits particle budgets");
                }
            }
        }
        Require(RegionalWeatherRules.RainStrength(float.NaN,0,false)==0f&&
            RegionalWeatherRules.RainStrength(float.PositiveInfinity,0,false)==0f&&
            RegionalWeatherRules.AerosolStrength(float.NaN,2,false)==0f,"invalid weather input");
        Require(RegionalWeatherRules.DaylightAt(240f)>.99f&&RegionalWeatherRules.DaylightAt(960f)==0f,
            "saved campaign noon and midnight");

        float baseline=RegionalWeatherRules.BaselineWetness(.6f);
        float rainWet=RegionalWeatherRules.StepWetness(baseline,1f,.6f,.2f,.4f,120f);
        float dryNight=RegionalWeatherRules.StepWetness(rainWet,0f,.6f,0f,.2f,60f);
        float drySun=RegionalWeatherRules.StepWetness(rainWet,0f,.6f,1f,1f,60f);
        Require(rainWet>.95f&&dryNight<rainWet&&dryNight>baseline&&drySun<dryNight&&drySun>baseline,
            "rain accumulates; sun and airflow accelerate drying");
        float subdivided=baseline;
        for(int i=0;i<120;i++)subdivided=RegionalWeatherRules.StepWetness(subdivided,1f,.6f,.2f,.4f,1f);
        Require(Math.Abs(subdivided-rainWet)<.00001f,"frame-rate independent constant forcing");
        Require(RegionalWeatherRules.StepWetness(.5f,1f,.6f,.2f,.4f,0f)==.5f&&
            RegionalWeatherRules.StepWetness(.5f,1f,.6f,.2f,.4f,float.NaN)==.5f,"paused/invalid step");
        Require(RegionalWeatherRules.StepWetness(float.NaN,1f,float.NaN,float.NaN,float.NaN,1f)>=0f,
            "invalid inputs do not leak NaN");

        float StormThrough300(float t,int zone)=>t<300f?1f:0f;
        float peak=RegionalWeatherRules.ReconstructWetness(300f,0,.6f,.4f,StormThrough300);
        float after=RegionalWeatherRules.ReconstructWetness(330f,0,.6f,.4f,StormThrough300);
        float later=RegionalWeatherRules.ReconstructWetness(600f,0,.6f,.4f,StormThrough300);
        Require(peak>.98f&&after<peak&&after>baseline&&later<after&&later>=baseline,
            "wetness survives rain stop and gradually drains");
        Require(after==RegionalWeatherRules.ReconstructWetness(330f,0,.6f,.4f,StormThrough300),
            "reload at identical play time reconstructs identical wetness");
        Require(RegionalWeatherRules.ReconstructWetness(1200f,0,.6f,.4f,StormThrough300)==baseline,
            "old rain leaves finite history");
        Require(RegionalWeatherRules.ReconstructWetness(300f,2,.6f,.4f,StormThrough300)==baseline,
            "dust never creates a rainfall water film");
        Require(RegionalWeatherRules.ReconstructWetness(0f,0,.6f,.4f,StormThrough300)==baseline&&
            RegionalWeatherRules.ReconstructWetness(float.NaN,0,.6f,.4f,StormThrough300)==baseline&&
            RegionalWeatherRules.ReconstructWetness(1f,9,.6f,.4f,StormThrough300)==0f,"save and zone boundaries");
        for(int second=0;second<1500;second+=7)
        {
            for(int zone=0;zone<5;zone++)
            {
                int samples=0;
                float mostRecent=-1f;
                float value=RegionalWeatherRules.ReconstructWetness(second,zone,.6f,.4f,(t,z)=>{
                    Require(t>=0f&&t<=second&&t>=mostRecent&&z==zone,"valid deterministic weather history");
                    mostRecent=t;samples++;return t%100f<50f?.9f:.1f;
                });
                Require(RegionalWeatherRules.Finite(value)&&value>=baseline-.0001f&&value<=1f&&samples<=62,
                    "bounded history work and wetness");
                Require(RegionalWeatherRules.IsRainZone(zone)||samples==0,"no historical sampling for nonrain zones");
            }
        }
        float blend=RegionalWeatherRules.BlendWetness(.8f,.1f,.02f);
        Require(blend>.78f&&blend<.8f&&RegionalWeatherRules.BlendWetness(.8f,.1f,0f)==.8f,
            "no visible wetness jump at region boundary");
        Require(RegionalWeatherRules.BlendWetness(.8f,.1f,20f)<.101f,"render scalar converges");
        Require(RegionalWeatherRules.NeedsRefresh(-1,0,float.NaN,0f)&&
            RegionalWeatherRules.NeedsRefresh(0,3,7f,7f)&&
            RegionalWeatherRules.NeedsRefresh(0,0,9f,8f)&&
            RegionalWeatherRules.NeedsRefresh(0,0,5f,6f)&&
            !RegionalWeatherRules.NeedsRefresh(0,0,5f,5.99f),"bounded refresh, load and zone change");
        Console.WriteLine($"REGIONAL_WEATHER_RULES_PASS {checkedCount-prior} assertions for precipitation, wetting/drying, replay and bounded transition.");
    }

    private static void CheckUndergrowthTessellation()
    {
        int prior=checkedCount,positions=0;
        const int full=LandscapeStreamingRules.FullDetail,mid=LandscapeStreamingRules.MediumDetail,far=LandscapeStreamingRules.FarDetail;
        float Square(float d)=>d*d;
        foreach(bool legacy in new[]{false,true})
        {
            float nearEnter=legacy?50f:70f,nearExit=legacy?75f:100f;
            float midEnter=legacy?120f:180f,midExit=legacy?160f:225f;
            int Tier(float d,int current)=>LandscapeStreamingRules.UndergrowthTier(Square(d),current,legacy);
            Require(Tier(nearEnter,-1)==full&&Tier(nearEnter+.01f,-1)==mid,"initial near boundary");
            Require(Tier(nearExit,full)==full&&Tier(nearExit+.01f,full)==mid,"retain full tier until exit");
            Require(Tier(nearEnter+.01f,mid)==mid&&Tier(nearEnter,mid)==full,"near upgrade hysteresis");
            Require(Tier(midEnter,far)==mid&&Tier(midEnter+.01f,far)==far,"medium upgrade threshold");
            Require(Tier(midExit,mid)==mid&&Tier(midExit+.01f,mid)==far,"medium exit threshold");
            Require(Tier(0f,far)==full&&Tier(2000f,full)==far,"teleport chooses appropriate tier directly");
            Require(LandscapeStreamingRules.UndergrowthTier(float.NaN,full,legacy)==far&&
                    LandscapeStreamingRules.UndergrowthTier(float.PositiveInfinity,full,legacy)==far&&
                    LandscapeStreamingRules.UndergrowthTier(-1f,full,legacy)==far,"invalid squared distance does not request full geometry");
            int tier=full,changes=0;
            for(int step=0;step<600;step++)
            {
                float distance=nearEnter+(nearExit-nearEnter)*.5f+(step%2==0?1f:-1f);
                int next=Tier(distance,tier);
                if(next!=tier)changes++;
                tier=next;
            }
            Require(changes==0,"camera motion inside hysteresis does not rebuild");
            // Eligibility and collision lattice remain unchanged. Count theoretical blade
            // triangle budgets for identical instance counts, not real GPU measurements.
            for(int pz=-850;pz<=950;pz+=180)
            for(int px=-1150;px<=1250;px+=180)
            {
                int cells=0,near=0,triangles=0,oldTriangles=0;
                for(int z=0;z<20;z++)
                for(int x=0;x<27;x++)
                {
                    float d=LandscapeStreamingRules.DistanceSquared(px,pz,LandscapeStreamingRules.Center(-1150,x),
                        LandscapeStreamingRules.Center(-850,z));
                    if(!LandscapeStreamingRules.Request(d,legacy))continue;
                    int level=LandscapeStreamingRules.UndergrowthTier(d,-1,legacy);
                    if(level==full)near++;
                    cells++;
                    oldTriangles+=9;
                    triangles+=2*LandscapeStreamingRules.GrassSections(level)-1;
                }
                Require(near>0&&near<cells&&triangles<oldTriangles,"local full detail and distant tessellation savings across atlas");
                positions++;
            }
        }
        Require(LandscapeStreamingRules.GrassSections(full)==5&&LandscapeStreamingRules.GrassSections(mid)==3&&
                LandscapeStreamingRules.GrassSections(far)==2,"authored near blade, reduced middle and far segment counts");
        for(int requested=3;requested<=128;requested++)
        {
            int leafMid=LandscapeStreamingRules.LeafSegments(requested,mid);
            int leafFar=LandscapeStreamingRules.LeafSegments(requested,far);
            int stemMid=LandscapeStreamingRules.StemSides(requested,mid);
            int stemFar=LandscapeStreamingRules.StemSides(requested,far);
            Require(LandscapeStreamingRules.LeafSegments(requested,full)==requested&&
                LandscapeStreamingRules.StemSides(requested,full)==requested,"near tessellation exact identity");
            Require(3<=leafFar&&leafFar<=leafMid&&leafMid<=requested&&3<=stemFar&&stemFar<=stemMid&&stemMid<=requested,
                "all supported leaf and stem profiles remain bounded and monotonic");
        }
        for(int have=0;have<=2;have++)
        for(int want=0;want<=2;want++)
        {
            Require(LandscapeStreamingRules.NeedsUndergrowth(false,true,have,want),"unbuilt cell needs a generation");
            Require(!LandscapeStreamingRules.NeedsUndergrowth(true,true,have,want),"empty cells never rebuild for detail");
            Require(LandscapeStreamingRules.NeedsUndergrowth(true,false,have,want)==(have!=want),"only a differing ready tier needs replacement");
        }
        Require(LandscapeStreamingRules.PreemptUndergrowth(Square(161),Square(80))&&
            !LandscapeStreamingRules.PreemptUndergrowth(Square(160),Square(80))&&
            !LandscapeStreamingRules.PreemptUndergrowth(Square(161),Square(81))&&
            !LandscapeStreamingRules.PreemptUndergrowth(float.NaN,0f),"preempt distant jobs only for close work");
        Console.WriteLine($"UNDERGROWTH_LOD_RULES_PASS {checkedCount-prior} assertions, {positions} atlas/profile samples; shared blade geometry triangles 9/5/3.");
    }

    private static void CheckWorldVegetationCoverage()
    {
        int prior=checkedCount;
        foreach(bool legacy in new[]{false,true})
        {
            float visible=LandscapeStreamingRules.DetailVisibleRadius(legacy);
            float load=LandscapeStreamingRules.DetailLoadRadius(legacy);
            float retain=LandscapeStreamingRules.DetailRetainRadius(legacy);
            Require(visible+65f<load&&load<retain&&retain<LandscapeStreamingRules.RetainRadius(legacy),
                "detail residency contains renderer hysteresis, but is shorter than solids");
            Require(LandscapeStreamingRules.RequestDetail(load*load,legacy)&&!LandscapeStreamingRules.RequestDetail((load+.1f)*(load+.1f),legacy),
                "detail prefetch boundary");
            Require(LandscapeStreamingRules.RetainDetail(retain*retain,legacy)&&!LandscapeStreamingRules.RetainDetail((retain+.1f)*(retain+.1f),legacy),
                "detail retention boundary");
            Require(!LandscapeStreamingRules.RequestDetail(float.NaN,legacy),"invalid detail distance");
        }
        foreach(var bounds in new[]{(-1150f,1250f),(-850f,950f)})
        {
            int cells=LandscapeStreamingRules.Count(bounds.Item1,bounds.Item2);
            float previous=bounds.Item1-1f;
            for(int cell=0;cell<cells;cell++)
            for(int sample=0;sample<64;sample++)
            {
                float start=bounds.Item1+cell*LandscapeStreamingRules.CellSize;
                float end=Math.Min(bounds.Item2,start+LandscapeStreamingRules.CellSize);
                float low=LandscapeStreamingRules.StratumPosition(bounds.Item1,bounds.Item2,cell,64,sample,0d);
                float high=LandscapeStreamingRules.StratumPosition(bounds.Item1,bounds.Item2,cell,64,sample,.999999999d);
                Require(low>previous&&high>=low&&high<end,"ordered nonoverlapping positions including shortened edge cell");
                previous=high;
            }
        }
        Require(LandscapeStreamingRules.MeadowGround(.55f,0f,10f,.98f),"vegetated land");
        Require(!LandscapeStreamingRules.MeadowGround(.55f,.5f,10f,.98f),"no blades on road");
        Require(!LandscapeStreamingRules.MeadowGround(.55f,0f,-1f,.98f),"no blades underwater");
        Require(!LandscapeStreamingRules.MeadowGround(.55f,0f,10f,.6f),"no blades on cliffs");
        Require(!LandscapeStreamingRules.MeadowGround(float.NaN,0f,10f,.98f),"no invalid ground");
        Console.WriteLine($"WORLD_VEGETATION_COVERAGE_RULES_PASS {checkedCount-prior} assertions");
    }

    private static void CheckEuropeanTrees()
    {
        int prior=checkedCount;
        var keys=new System.Collections.Generic.HashSet<int>();
        var speciesSeen=new System.Collections.Generic.HashSet<EuropeanTreeSpecies>();
        var ages=new System.Collections.Generic.HashSet<int>();
        for(int i=0;i<EuropeanTreeRules.SpeciesCount;i++)
        {
            var species=(EuropeanTreeSpecies)i;
            var p=EuropeanTreeRules.Get(species);
            Require(p.Height>p.CrownRadius&&p.CrownStart>0f&&p.CrownStart<.7f&&p.TrunkRadius>0f&&
                p.LeafLength>p.LeafWidth&&p.Branches>=10,"valid authored tree profile");
            for(int age=0;age<EuropeanTreeRules.AgeCount;age++)
            for(int form=0;form<EuropeanTreeRules.FormCount;form++)
            for(int reference=0;reference<2;reference++)
                Require(keys.Add(EuropeanTreeRules.CacheKey(species,age,form,reference==1)),"no cache alias between species/age/form");
            for(int k=0;k<=100;k++)
            {
                float width=EuropeanTreeRules.CrownEnvelope(species,k*.01f);
                Require(width>0f&&width<=1.00001f,"bounded positive crown envelope");
            }
        }
        for(int i=0;i<1000;i++)
        {
            uint seed=EuropeanTreeRules.Hash(i*13,-i*7,i%8);
            Require(seed==EuropeanTreeRules.Hash(i*13,-i*7,i%8),"stable per-position seed");
            int age=EuropeanTreeRules.Age(seed);
            ages.Add(age);
            Require(age>=0&&age<3&&EuropeanTreeRules.Form(seed)>=0&&EuropeanTreeRules.Form(seed)<2,"bounded cache coordinates");
            foreach(int region in new[]{0,3})
            foreach(float moisture in new[]{.2f,.45f,.68f})
            foreach(float shore in new[]{15f,100f})
                speciesSeen.Add(EuropeanTreeRules.Select(region,moisture,shore,seed,false));
            Require(EuropeanTreeRules.Select(3,.8f,15f,seed,true)==EuropeanTreeSpecies.Oak,"reference oak stays oak");
            var bank=EuropeanTreeRules.Select(0,.60f,20f,seed,false);
            Require(bank==EuropeanTreeSpecies.Willow||bank==EuropeanTreeSpecies.Alder||bank==EuropeanTreeSpecies.Birch,"riparian species");
            var dry=EuropeanTreeRules.Select(0,.2f,100f,seed,false);
            Require(dry!=EuropeanTreeSpecies.Willow&&dry!=EuropeanTreeSpecies.Alder,"no wetland specialists in dry upland");
        }
        Require(speciesSeen.Count==7&&ages.Count==3,"all seven habitat profiles and three ages reached");
        Require(EuropeanTreeRules.AgeHeight(0)<EuropeanTreeRules.AgeHeight(1)&&EuropeanTreeRules.AgeHeight(1)<EuropeanTreeRules.AgeHeight(2),"height increases by age");
        Require(EuropeanTreeRules.AgeRadius(0)<EuropeanTreeRules.AgeRadius(1)&&EuropeanTreeRules.AgeRadius(1)<EuropeanTreeRules.AgeRadius(2),"trunk thickens by age");
        Require(EuropeanTreeRules.CrownEnvelope(EuropeanTreeSpecies.Spruce,0f)>EuropeanTreeRules.CrownEnvelope(EuropeanTreeSpecies.Spruce,1f)*5f,"spruce tapered canopy");
        Console.WriteLine($"EUROPEAN_TREE_RULES_PASS {checkedCount-prior} assertions; seven species, three ages, two forms.");
    }

    private static void CheckAerialFauna()
    {
        int prior=checkedCount;
        foreach(bool insect in new[]{false,true})
        {
            Require(AerialFaunaRules.Limit(insect,true)<AerialFaunaRules.Limit(insect,false),"legacy aerial budget");
            Require(AerialFaunaRules.SpawnMin(insect)<AerialFaunaRules.SpawnMax(insect)&&
                AerialFaunaRules.SpawnMax(insect)+AerialFaunaRules.PathRadius(insect)<AerialFaunaRules.RetireDistance(insect),
                "aerial spawn/retire hysteresis");
            Require(AerialFaunaRules.ActiveWeather(insect,12f,.1f)&&!AerialFaunaRules.ActiveWeather(insect,0f,.1f)&&
                !AerialFaunaRules.ActiveWeather(insect,12f,.95f),"day and storm activity gates");
            Require(AerialFaunaRules.Habitat(insect,.65f,.01f,12f,.95f,.05f),"open vegetation habitat");
            Require(!AerialFaunaRules.Habitat(insect,.65f,.3f,12f,.95f,.05f)&&
                !AerialFaunaRules.Habitat(insect,.65f,.01f,-1f,.95f,.05f)&&
                !AerialFaunaRules.Habitat(insect,.65f,.01f,12f,.6f,.05f)&&
                !AerialFaunaRules.Habitat(insect,.65f,.01f,12f,.95f,.8f),"roads, water, cliffs, dense forest excluded");
            Require(AerialFaunaRules.Height(0f,insect)==0&&AerialFaunaRules.Height(1f,insect)<1e-5f,"grounded takeoff and landing");
            float max=AerialFaunaRules.Height(.5f,insect);
            for(int i=0;i<=100;i++)
            {
                var t=i*.01f;float h=AerialFaunaRules.Height(t,insect);
                Require(h>=0f&&h<=max+1e-5f,"bounded flight height");
                Require(Math.Abs(h-AerialFaunaRules.Height(1f-t,insect))<1e-5f,"continuous symmetric takeoff/landing");
            }
        }
        Console.WriteLine($"AERIAL_FAUNA_RULES_PASS {checkedCount-prior} assertions");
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
        int cols=LandscapeStreamingRules.Count(-1150f,1250f), rows=LandscapeStreamingRules.Count(-850f,950f);
        Require(cols==27&&rows==20,"complete deterministic habitat lattice");
        int cells=0,maximumQuality=0,maximumLegacy=0,maxUrgent=0;
        var sectors=new System.Collections.Generic.HashSet<(int,int)>();
        for(int z=0;z<rows;z++)
        for(int x=0;x<cols;x++)
        {
            float cx=LandscapeStreamingRules.Center(-1150f,x),cz=LandscapeStreamingRules.Center(-850f,z);
            Require(cx==-1105f+90f*x&&cz==-805f+90f*z,"original center and seed indices");
            int sx=LandscapeStreamingRules.Sector(x),sz=LandscapeStreamingRules.Sector(z);
            Require(sx>=0&&sx<10&&sz>=0&&sz<8,"valid 240 m sector ownership");
            sectors.Add((sx,sz));
            Require(LandscapeStreamingRules.DistanceSquared(cx,cz,cx,cz)==0f,"own cell ready");
            Require(LandscapeStreamingRules.DistanceSquared(cx+80f,cz-80f,cx,cz)==0f,"edge and jitter reach");
            Require(LandscapeStreamingRules.DistanceSquared(cx+83f,cz+84f,cx,cz)==25f,"distance to padded footprint");
            cells++;
        }
        Require(sectors.Count==80&&cells==540,"real atlas lattice coverage");
        foreach(bool legacy in new[]{false,true})
        {
            float load=LandscapeStreamingRules.LoadRadius(legacy),retain=LandscapeStreamingRules.RetainRadius(legacy);
            Require(load>LandscapeStreamingRules.VisibleRadius(legacy)+65f&&retain>load,"render and unload hysteresis");
            Require(LandscapeStreamingRules.Request(load*load,legacy)&&!LandscapeStreamingRules.Request((load+.1f)*(load+.1f),legacy),"request boundary");
            Require(LandscapeStreamingRules.Retain((load+1)*(load+1),legacy)&&!LandscapeStreamingRules.Retain((retain+.1f)*(retain+.1f),legacy),"retention boundary");
            for(int pz=-850;pz<=950;pz+=90)
            for(int px=-1150;px<=1250;px+=90)
            {
                int resident=0,urgent=0;
                for(int z=0;z<rows;z++)
                for(int x=0;x<cols;x++)
                {
                    float d=LandscapeStreamingRules.DistanceSquared(px,pz,LandscapeStreamingRules.Center(-1150,x),LandscapeStreamingRules.Center(-850,z));
                    bool request=LandscapeStreamingRules.Request(d,legacy);
                    bool keep=LandscapeStreamingRules.Retain(d,legacy);
                    bool collision=LandscapeStreamingRules.Urgent(d);
                    Require(!request||keep,"requested cells cannot be evicted");
                    Require(!collision||request,"collision safety within prefetch");
                    if(keep)resident++;
                    if(collision)urgent++;
                }
                Require(resident<cells,"a local player never needs whole-world residency");
                if(legacy)maximumLegacy=Math.Max(maximumLegacy,resident);
                else maximumQuality=Math.Max(maximumQuality,resident);
                maxUrgent=Math.Max(maxUrgent,urgent);
            }
        }
        Require(maximumLegacy<maximumQuality&&maxUrgent<25,"bounded local growth");
        Require(LandscapeStreamingRules.Priority(0,true)<LandscapeStreamingRules.Priority(200*200,false),"near detail before distant solids");
        Require(LandscapeStreamingRules.Priority(0,false)<LandscapeStreamingRules.Priority(0,true),"solids before detail");
        Require(!LandscapeStreamingRules.Request(float.NaN,false)&&!LandscapeStreamingRules.Request(float.PositiveInfinity,false),"invalid distances rejected");
        Require(LandscapeStreamingRules.Continue(0,100,4)&&!LandscapeStreamingRules.Continue(1,4,4)&&
            !LandscapeStreamingRules.Continue(LandscapeStreamingRules.MaxSlices,0,4),"dual step/time scheduling cap");
        int atlasTiles=0,maxTileCells=0;
        for(int z=0;z<LandscapeStreamingRules.AtlasRows;z++)
        for(int x=0;x<LandscapeStreamingRules.AtlasColumns;x++)
        {
            float cx=LandscapeStreamingRules.TileCenter(-1150,1250,LandscapeStreamingRules.AtlasColumns,x);
            float cz=LandscapeStreamingRules.TileCenter(-850,950,LandscapeStreamingRules.AtlasRows,z);
            Require(cx==-850+600*x&&cz==-550+600*z,"map projection fits exact world extents");
            int tileCells=0;
            for(int j=0;j<rows;j++)
            for(int k=0;k<cols;k++)
            {
                float cellX=LandscapeStreamingRules.Center(-1150,k),cellZ=LandscapeStreamingRules.Center(-850,j);
                bool directlyVisible=Math.Abs(cellX-cx)<=300+LandscapeStreamingRules.CellReach&&
                    Math.Abs(cellZ-cz)<=300+LandscapeStreamingRules.CellReach;
                bool selected=LandscapeStreamingRules.TileIntersects(cellX,cellZ,cx,cz,300,300);
                Require(!directlyVisible||selected,"tile cannot omit intersecting cell");
                if(selected)tileCells++;
            }
            maxTileCells=Math.Max(maxTileCells,tileCells);
            atlasTiles++;
        }
        Require(atlasTiles==12&&maxTileCells<cells/4,"limited map capture residency");
        Require(LandscapeStreamingRules.AtlasColumns*LandscapeStreamingRules.AtlasTilePixels==1024&&
            LandscapeStreamingRules.AtlasRows*LandscapeStreamingRules.AtlasTilePixels==768,"unchanged map resolution");
        Console.WriteLine($"ATLAS_TILE_RULES_PASS {atlasTiles} tiles, at most {maxTileCells} candidate cells per capture tile.");
        Console.WriteLine($"LANDSCAPE_RULES_PASS {cells} candidate cells / {sectors.Count} sectors; sampled max eligible retention quality={maximumQuality}, legacy={maximumLegacy}, urgent={maxUrgent}.");
        int routineCases=0;
        var dutyKinds=new System.Collections.Generic.HashSet<CivilDuty>();
        for(int chapter=1;chapter<=5;chapter++)
        for(int slot=0;slot<6;slot++)
        {
            Require(ResidentRoutineRules.ValidId($"P{chapter}-{slot+1}",chapter,out int parsed)&&parsed==slot,"stable resident identity");
            Require(ResidentRoutineRules.Partner(ResidentRoutineRules.Partner(slot))==slot&&ResidentRoutineRules.Partner(slot)!=slot,"reciprocal social pair");
            dutyKinds.Add(ResidentRoutineRules.Duty(chapter,slot,false));
            dutyKinds.Add(ResidentRoutineRules.Duty(chapter,slot,true));
            var phases=new System.Collections.Generic.HashSet<CivilRoutine>();
            int shift=slot*3;
            for(int minute=0;minute<1440;minute++)
            {
                float hour=(minute+.5f)/60f;
                bool day=ResidentRoutineRules.OnShift(hour,shift);
                CivilDuty duty=ResidentRoutineRules.Duty(chapter,slot,!day);
                CivilRoutine calm=ResidentRoutineRules.Routine(hour,shift,slot,duty,false);
                CivilRoutine weatherRoutine=ResidentRoutineRules.Routine(hour,shift,slot,duty,true);
                phases.Add(calm);
                Require(calm==ResidentRoutineRules.Routine(hour+24f,shift,slot,duty,false),"daily repeat");
                Require(calm!=CivilRoutine.DayWork||day,"day task on shift");
                Require(calm!=CivilRoutine.NightWork||!day,"night task off day shift");
                Require(weatherRoutine==CivilRoutine.WeatherPause?
                    duty==CivilDuty.Carry||duty==CivilDuty.Patrol||duty==CivilDuty.Garden:weatherRoutine==calm,"weather changes outdoor work only");
                CivilRoutine other=ResidentRoutineRules.Routine(hour,ResidentRoutineRules.Partner(slot)*3,
                    ResidentRoutineRules.Partner(slot),CivilDuty.Log,false);
                Require((calm==CivilRoutine.Social)==(other==CivilRoutine.Social),"shared meeting window");
                routineCases++;
            }
            Require(phases.Contains(CivilRoutine.DayWork)&&phases.Contains(CivilRoutine.NightWork)&&phases.Contains(CivilRoutine.Social),"each authored worker has meaningful daily phases");
            if(slot!=5)Require(phases.Contains(CivilRoutine.Rest),"rest schedule");
        }
        Require(dutyKinds.Count==9,"all nine productive duty types used");
        Require(!ResidentRoutineRules.ValidId("P6-1",6,out _)&&!ResidentRoutineRules.ValidId("P1-7",1,out _)&&!ResidentRoutineRules.ValidId("P2-1",1,out _),"invalid role identity rejected");
        Require(ResidentRoutineRules.WeatherHold(.82f,false)&&!ResidentRoutineRules.WeatherHold(.81f,false)&&ResidentRoutineRules.WeatherHold(.59f,true)&&!ResidentRoutineRules.WeatherHold(.57f,true),"storm hysteresis");
        Require(ResidentRoutineRules.ResidentNear(130f*130f,true)&&!ResidentRoutineRules.ResidentNear(130f*130f,false),"resident retention hysteresis");
        Require(!ResidentRoutineRules.TravellerNear(1f,false)&&ResidentRoutineRules.TravellerNear(120f*120f,true)&&!ResidentRoutineRules.TravellerNear(120f*120f,false),"traveller spawn separation and retention");
        Require(ResidentRoutineRules.AlternateLeg(0f,0)!=ResidentRoutineRules.AlternateLeg(45f,0),"mobile duties change route leg");
        Require(ResidentRoutineRules.SpeakingTurn(5f,0)!=ResidentRoutineRules.SpeakingTurn(5f,1),"paired gestures alternate");
        Require(ResidentRoutineRules.CrossesFixture(-2,0,2,0,0,0)&&
            !ResidentRoutineRules.CrossesFixture(-2,1.1f,2,1.1f,0,0)&&
            !ResidentRoutineRules.CrossesFixture(-.88f,0,-.88f,3,0,0),"logical fixture avoidance");
        var graph=new float[6,6];
        void Edge(int a,int b,float cost){graph[a,b]=cost;graph[b,a]=cost;}
        Edge(0,1,1);Edge(1,2,1);Edge(2,5,1);Edge(0,3,2);Edge(3,4,2);Edge(4,5,2);
        Require(string.Join(",",ResidentRoutineRules.Route(graph,0,5))=="0,1,2,5","shortest route");
        var blocked=new bool[6];blocked[1]=true;
        Require(string.Join(",",ResidentRoutineRules.Route(graph,0,5,blocked))=="0,3,4,5","occupied corridor detour");
        blocked[4]=true;Require(ResidentRoutineRules.Route(graph,0,5,blocked).Length==0,"fully blocked court safely waits");
        Require(ResidentRoutineRules.Route(graph,0,0).Length==1&&ResidentRoutineRules.Route(graph,-1,5).Length==0,"path limits");
        for(int time=0;time<10000;time+=7)
        {
            float phase=ResidentRoutineRules.JourneyPhase(time,87.5f,3,1);
            float d=ResidentRoutineRules.JourneyDistance(phase,87.5f);
            Require(phase>=0f&&phase<175f&&d>=0f&&d<=87.5f,"bounded out-and-back distance");
            Require(phase==ResidentRoutineRules.JourneyPhase(time,87.5f,3,1),"traffic resumes deterministic phase");
        }
        Console.WriteLine($"CIVILIAN_RULES_PASS 30 resident profiles, {dutyKinds.Count} duty types, {routineCases} minute-level schedule cases, route/fixture/traffic checks.");
        CheckRegionalWeather();
        CheckUndergrowthTessellation();
        CheckWorldVegetationCoverage();
        CheckEuropeanTrees();
        CheckAerialFauna();
        CheckHumanMotion();
        Console.WriteLine($"WILDLIFE_RULES_PASS {checkedCount} assertions against production C#.");
        return 0;
    }
}
