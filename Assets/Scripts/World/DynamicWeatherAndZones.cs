using Aetherfall.Campaign;
using Aetherfall.Core;
using System.Linq;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.World
{
    public class DynamicWeatherAndZones : MonoBehaviour
    {
        private static readonly (Color Fog, float Density, Color Sun)[] Weather =
        {
            (new Color(0.18f, 0.26f, 0.30f), 0.004f, new Color(0.85f, 0.92f, 1f)),
            (new Color(0.22f, 0.14f, 0.32f), 0.005f, new Color(0.95f, 0.75f, 1f)),
            (new Color(0.28f, 0.24f, 0.20f), 0.006f, new Color(1f, 0.85f, 0.65f)),
            (new Color(0.41f, 0.48f, 0.56f), 0.0025f, new Color(0.91f, 0.96f, 1f)),
            (new Color(0.12f, 0.05f, 0.18f), 0.008f, new Color(0.75f, 0.45f, 0.95f))
        };

        private Light sun;
        private Material regionalSky, previousSky;
        private float nextReflectionUpdate;
        private static readonly int SkyTint=Shader.PropertyToID("_SkyTint"), GroundTint=Shader.PropertyToID("_GroundColor"), Exposure=Shader.PropertyToID("_Exposure");
        private static readonly int GroundWetness=Shader.PropertyToID("_AetherfallWeatherWetness");
        private ParticleSystem weatherParticles;
        private Material weatherMaterial;
        private int particleZone=-1;
        private int currentZone = -1;
        private float nextZoneCheck;
        private float intensity=1f;
        private bool sheltered;
        private float nextShelterCheck;
        private readonly RaycastHit[] shelterHits=new RaycastHit[16];
        private float originalShadowStrength;
        private float smoothedStorm;
        private Vector2 smoothedWind=Vector2.right;
        private float smoothedWindStrength=.3f;
        private Vector2 cloudOffset;
        private Vector3 lastEmitterPosition;
        private bool emitterPositionKnown;
        private static readonly int FoliageWind = Shader.PropertyToID("_AetherfallWind");
        private static readonly float[] Wind={3.5f,.8f,2.4f,5.5f,1.1f};
        private static readonly float[] Vertical={-1.1f,.08f,.35f,-.5f,-.08f};
        private static readonly float[] GroundMoisture={.82f,.62f,.07f,.25f,.54f};
        private const float DaySeconds=1440f;
        public static float WorldHour => GameManager.Instance && GameManager.Instance.CurrentSave!=null ? Mathf.Repeat(8f+GameManager.Instance.CurrentSave.playTimeSeconds/DaySeconds*24f,24f):8f;
        public static string Clock => $"{Mathf.FloorToInt(WorldHour):00}:{Mathf.FloorToInt((WorldHour%1)*60):00}";
        internal static Quaternion SolarRotation(float hour)
        {
            float elevation=68f*Mathf.Sin((hour-6f)*Mathf.PI/12f);
            float azimuth=Mathf.Repeat(hour/24f*360f+35f,360f);
            return Quaternion.Euler(elevation,azimuth,0f);
        }
        public static Vector3 SolarDirection(float hour) => -(SolarRotation(hour)*Vector3.forward).normalized;
        public static Vector3 LunarDirection(float elapsedSeconds,float hour)
        {
            Vector3 sunDirection=SolarDirection(hour);
            Vector3 orbitalAxis=Vector3.Cross(Vector3.up,sunDirection).normalized;
            if(orbitalAxis.sqrMagnitude<.001f)orbitalAxis=Vector3.forward;
            float orbitalAngle=elapsedSeconds/(DaySeconds*29.53f)*360f;
            return (Quaternion.AngleAxis(orbitalAngle,orbitalAxis)*-sunDirection).normalized;
        }
        private static Quaternion LunarLightRotation(Vector3 moonDirection)
        {
            Vector3 lightDirection=-moonDirection;
            Vector3 up=Vector3.ProjectOnPlane(Vector3.up,lightDirection).normalized;
            if(up.sqrMagnitude<.001f)up=Vector3.forward;
            return Quaternion.LookRotation(lightDirection,up);
        }
        public static float LunarIllumination(float elapsedSeconds) =>
            .5f+.5f*Mathf.Cos(elapsedSeconds/DaySeconds*(2f*Mathf.PI/29.53f));
        // The same regional field drives both the player weather and nearby animals.
        private static float RegionalStorm(float elapsed,int zone) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.72f,Mathf.PerlinNoise(elapsed/125f,zone*3.1f+7)));

        public static float StormAt(Vector3 position,float elapsed) =>
            RegionalStorm(elapsed,Mathf.Clamp(GetZone(position),0,Weather.Length-1));

        public static string WeatherLabel {get;private set;}="Ruhig";
        // Only descending precipitation zones contribute rain; fog and drifting dust do not.
        public static float RainAtListener {get;private set;}
        public static float RainStrength(float storm,int zone,bool underRoof)
        {
            if(zone<0||zone>=Vertical.Length||underRoof||Vertical[zone]>=-.2f||
                float.IsNaN(storm)||float.IsInfinity(storm))return 0f;
            return Mathf.Clamp01((storm-.24f)/.76f);
        }
        private static readonly string[] StormNames={"Seewind","Resonanznebel","Schlackestaub","Höhenwind","Kühlnebel"};
        private static CampaignCatalog cachedCatalog;
        private static Vector2 zoneSample;
        private static float stableRadiusSquared;
        private static int sampledZone;

        public static int GetZone(Vector3 position)
        {
            var campaign = CampaignDirector.Instance;
            if (!campaign||campaign.Catalog==null) return 0;
            Vector2 point = new Vector2(position.x, position.z);
            if (cachedCatalog == campaign.Catalog && (point - zoneSample).sqrMagnitude <= stableRadiusSquared)
                return sampledZone;

            sampledZone=0;
            float nearest = float.PositiveInfinity;
            float runnerUp = float.PositiveInfinity;
            foreach (CampaignSite site in campaign.Catalog.Sites)
            {
                float dx = site.Position.x - point.x;
                float dz = site.Position.z - point.y;
                float distance = dx * dx + dz * dz;
                if (distance < nearest)
                {
                    runnerUp = nearest;
                    nearest = distance;
                    sampledZone = site.Chapter - 1;
                }
                else if (distance < runnerUp) runnerUp = distance;
            }
            // Distances to two sites can close by at most twice the distance travelled.
            // Reuse the result only while the winner is mathematically unchanged.
            float stableRadius = float.IsInfinity(nearest)||float.IsInfinity(runnerUp)?0f:Mathf.Max(0f, (Mathf.Sqrt(runnerUp) - Mathf.Sqrt(nearest)) * .49f);
            stableRadiusSquared = stableRadius * stableRadius;
            zoneSample = point;
            cachedCatalog = campaign.Catalog;
            return sampledZone;
        }

        private void Start()
        {
            sun = FindObjectsOfType<Light>().FirstOrDefault(light=>light.type==LightType.Directional);
            if(sun){intensity=sun.intensity;originalShadowStrength=sun.shadowStrength;}
            RenderSettings.fog=true;
            Shader.SetGlobalVector(FoliageWind, new Vector4(1f, 0f, .3f, 0f));
            CreateWeatherParticles();
            previousSky=RenderSettings.skybox;
            var skyShader=WorldRenderRange.LegacyMode?null:Resources.Load<Shader>("RegionalSky");
            if(!skyShader||!skyShader.isSupported)skyShader=Shader.Find("Skybox/Procedural");
            if(skyShader)
            {
                regionalSky=new Material(skyShader){name="Regional procedural sky"};
                RenderSettings.skybox=regionalSky;
            }
        }

        private void CreateWeatherParticles()
        {
            var shader=Shader.Find("Particles/Standard Unlit");
            if(!shader)return;
            weatherMaterial=new Material(shader){name="Regional weather particles"};
            var emitter=new GameObject("Regionaler Wettereffekt");
            emitter.transform.SetParent(transform,false);
            weatherParticles=emitter.AddComponent<ParticleSystem>();
            weatherParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=weatherParticles.main;
            main.loop=true;main.playOnAwake=false;main.maxParticles=96;
            main.startLifetime=3f;main.startSpeed=0f;main.startSize=new ParticleSystem.MinMaxCurve(.025f,.09f);
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            var shape=weatherParticles.shape;
            shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(22f,8f,22f);
            var velocity=weatherParticles.velocityOverLifetime;
            velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
            velocity.x=2f;velocity.y=-.3f;velocity.z=.7f;
            var emission=weatherParticles.emission;emission.rateOverTime=0f;
            var fade=weatherParticles.colorOverLifetime;
            fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},
                new[]{new GradientAlphaKey(0f,0f),new GradientAlphaKey(1f,.18f),new GradientAlphaKey(.75f,.72f),new GradientAlphaKey(0f,1f)});
            fade.color=new ParticleSystem.MinMaxGradient(gradient);
            var renderer=emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=weatherMaterial;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            weatherParticles.Play();
        }

        private void UpdateWeatherParticles(float storm)
        {
            if(Time.unscaledTime>=nextShelterCheck)
            {
                nextShelterCheck=Time.unscaledTime+.4f;
                bool previous=sheltered;sheltered=false;
                var player=PlayerController.Instance.transform;
                int count=Physics.RaycastNonAlloc(player.position+Vector3.up*.5f,Vector3.up,shelterHits,12f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++)if(shelterHits[i].collider&&!shelterHits[i].collider.transform.IsChildOf(player)&&!shelterHits[i].collider.attachedRigidbody){sheltered=true;break;}
                if(sheltered&&!previous&&weatherParticles)weatherParticles.Clear();
            }
            if(!weatherParticles)return;
            Vector3 emitterPosition=PlayerController.Instance.transform.position+Vector3.up*3f;
            if(emitterPositionKnown&&(emitterPosition-lastEmitterPosition).sqrMagnitude>900f)weatherParticles.Clear();
            lastEmitterPosition=emitterPosition;emitterPositionKnown=true;
            weatherParticles.transform.position=emitterPosition;
            if(particleZone!=currentZone)
            {
                particleZone=currentZone;
                weatherParticles.Clear();
                var main=weatherParticles.main;
                Color color=Color.Lerp(Weather[currentZone].Fog,Color.white,.45f);
                color.a=.65f;main.startColor=color;
                var velocity=weatherParticles.velocityOverLifetime;
                velocity.x=Wind[currentZone];
                velocity.y=Vertical[currentZone];
                main.startSize=currentZone==1||currentZone==4?new ParticleSystem.MinMaxCurve(.07f,.18f):new ParticleSystem.MinMaxCurve(.025f,.09f);
                main.startLifetime=currentZone==0?2.2f:currentZone==2?3.5f:3f;
                var noise=weatherParticles.noise;
                noise.enabled=!WorldRenderRange.LegacyMode;
                noise.strength=currentZone==3?.65f:.25f;
                noise.frequency=.35f;
                noise.scrollSpeed=.25f;
            }
            var airflow=weatherParticles.velocityOverLifetime;
            float windSpeed=Mathf.Lerp(.8f,7f,smoothedWindStrength);
            airflow.x=smoothedWind.x*windSpeed;
            airflow.z=smoothedWind.y*windSpeed;
            var emission=weatherParticles.emission;
            emission.rateOverTime=sheltered?0f:Mathf.Clamp01((storm-.24f)/.76f)*(WorldRenderRange.LegacyMode?12f:28f);
        }

        private void OnDestroy()
        {
            Shader.SetGlobalVector(FoliageWind, new Vector4(1f, 0f, .3f, 0f));
            Shader.SetGlobalFloat(GroundWetness,0f);
            RainAtListener=0f;
            WorldVisuals.SetAsphaltWetness(0f);
            WorldVisuals.SetFacadeEmission(0f);
            if(weatherParticles)Destroy(weatherParticles.gameObject);
            if(weatherMaterial)Destroy(weatherMaterial);
            if(regionalSky)
            {
                if(RenderSettings.skybox==regionalSky)RenderSettings.skybox=previousSky;
                Destroy(regionalSky);
            }
        }

        private void Update()
        {
            if (!PlayerController.Instance||Time.deltaTime<=0f) return;
            if(currentZone<0||Time.unscaledTime>=nextZoneCheck)
            {
                currentZone=Mathf.Clamp(GetZone(PlayerController.Instance.transform.position),0,Weather.Length-1);
                nextZoneCheck=Time.unscaledTime+.5f;
            }
            var weather=Weather[currentZone];
            float elapsed=GameManager.Instance&&GameManager.Instance.CurrentSave!=null?GameManager.Instance.CurrentSave.playTimeSeconds:0;
            float hour=WorldHour;
            float daylight=Mathf.Clamp01((Mathf.Sin((hour-6f)*Mathf.PI/12f)+.13f)*1.45f);
            Quaternion solarRotation=SolarRotation(hour);
            Vector3 sunDirection=-(solarRotation*Vector3.forward).normalized;
            Vector3 moonDirection=LunarDirection(elapsed,hour);
            float moonPhase=LunarIllumination(elapsed);
            float moonlight=(1f-daylight)*moonPhase;
            Quaternion lunarRotation=LunarLightRotation(moonDirection);
            Quaternion lightRotation=Quaternion.Slerp(lunarRotation,solarRotation,daylight);
            float dusk=Mathf.Clamp01(1f-Mathf.Min(Mathf.Abs(hour-6f),Mathf.Abs(hour-18f))/1.5f);
            // Weather varies continuously, deterministically with saved play time and region.
            float storm=RegionalStorm(elapsed,currentZone);
            smoothedStorm=Mathf.Lerp(smoothedStorm,storm,1f-Mathf.Exp(-Time.deltaTime*.65f));
            storm=smoothedStorm;
            float groundWetness=storm*GroundMoisture[currentZone];
            Shader.SetGlobalFloat(GroundWetness,groundWetness);
            WorldVisuals.SetAsphaltWetness(groundWetness);
            WorldVisuals.SetFacadeEmission((1f-Mathf.SmoothStep(.04f,.55f,daylight))*Mathf.Lerp(.82f,1f,storm));
            float angle=Mathf.Lerp(-65f,65f,Mathf.PerlinNoise(elapsed*.008f,currentZone*2.7f+19f))*Mathf.Deg2Rad;
            Vector2 targetWind=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            smoothedWind=Vector2.Lerp(smoothedWind,targetWind,1f-Mathf.Exp(-Time.deltaTime*.8f)).normalized;
            Vector2 wind=smoothedWind;
            float foliageStrength = Mathf.Lerp(.3f, .8f, Mathf.InverseLerp(.8f, 5.6f, Wind[currentZone]));
            foliageStrength = Mathf.Clamp01(foliageStrength + storm * .2f);
            smoothedWindStrength=Mathf.Lerp(smoothedWindStrength,foliageStrength,1f-Mathf.Exp(-Time.deltaTime*.8f));
            Shader.SetGlobalVector(FoliageWind, new Vector4(wind.x, wind.y, smoothedWindStrength, storm));
            cloudOffset+=wind*smoothedWindStrength*.004f*Time.deltaTime;
            UpdateWeatherParticles(storm);
            float rainTarget=RainStrength(storm,currentZone,sheltered);
            RainAtListener=Mathf.Lerp(RainAtListener,rainTarget,1f-Mathf.Exp(-Time.deltaTime*2f));
            WeatherLabel=storm>.62f?StormNames[currentZone]:storm>.24f?"Bewölkt":"Ruhig";
            float speed=1-Mathf.Exp(-Time.unscaledDeltaTime*1.1f);
            Color night=Color.Lerp(new Color(.035f,.045f,.075f),new Color(.075f,.095f,.155f),moonPhase);
            Color fog=Color.Lerp(night,weather.Fog,.25f+.75f*daylight);
            fog=Color.Lerp(fog,new Color(.42f,.27f,.19f),dusk*.16f);
            fog=Color.Lerp(fog,Color.Lerp(weather.Fog,new Color(.31f,.34f,.37f),.35f),storm*daylight*.32f);
            RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,fog,speed);
            RenderSettings.fogDensity=Mathf.Lerp(RenderSettings.fogDensity,weather.Density*(1f+storm*.9f+(1-daylight)*.25f),speed);
            Color nightAmbient=Color.Lerp(new Color(.035f,.045f,.075f),new Color(.11f,.14f,.22f),moonPhase);
            Color targetAmbient=Color.Lerp(nightAmbient,weather.Sun*.57f,daylight);
            RenderSettings.ambientLight=Color.Lerp(RenderSettings.ambientLight,targetAmbient,speed);
            if(regionalSky)
            {
                Color nightSky=Color.Lerp(new Color(.045f,.06f,.10f),new Color(.12f,.16f,.25f),moonPhase);
                Color daySky=Color.Lerp(weather.Sun,new Color(.48f,.51f,.56f),storm*.65f);
                regionalSky.SetColor(SkyTint,Color.Lerp(nightSky,daySky,daylight));
                regionalSky.SetColor(GroundTint,RenderSettings.fogColor);
                regionalSky.SetFloat(Exposure,Mathf.Lerp(.25f,1.15f,daylight)*(1f-storm*.25f));
                if(regionalSky.HasProperty("_CloudCover"))
                {
                    regionalSky.SetFloat("_CloudCover",Mathf.Lerp(0f,.92f,storm));
                    regionalSky.SetVector("_CloudOffset",new Vector4(cloudOffset.x,cloudOffset.y,0,0));
                    regionalSky.SetVector("_SunDirection",new Vector4(sunDirection.x,sunDirection.y,sunDirection.z,0));
                    if(regionalSky.HasProperty("_MoonDirection"))
                        regionalSky.SetVector("_MoonDirection",new Vector4(moonDirection.x,moonDirection.y,moonDirection.z,0));
                    if(regionalSky.HasProperty("_MoonPhase"))regionalSky.SetFloat("_MoonPhase",moonPhase);
                }
                if(!WorldRenderRange.LegacyMode&&Time.unscaledTime>=nextReflectionUpdate)
                {
                    nextReflectionUpdate=Time.unscaledTime+30f;
                    DynamicGI.UpdateEnvironment();
                }
            }
            if(sun)
            {
                Color sunlight=Color.Lerp(new Color(.30f,.39f,.62f),weather.Sun,daylight);
                sunlight=Color.Lerp(sunlight,new Color(1f,.68f,.42f),dusk*daylight*.38f);
                sun.color=Color.Lerp(sun.color,sunlight,speed);
                float targetIntensity=intensity*(.035f+.965f*daylight+.11f*moonlight)*(1f-storm*.28f);
                sun.intensity=Mathf.Lerp(sun.intensity,targetIntensity,speed);
                sun.transform.rotation=lightRotation;
                float lunarShadow=Mathf.Lerp(.025f,.23f,moonPhase);
                float targetShadow=Mathf.Lerp(lunarShadow,originalShadowStrength,daylight)*(1f-storm*.55f);
                sun.shadowStrength=Mathf.Lerp(sun.shadowStrength,targetShadow,speed);

            }
        }
    }
}