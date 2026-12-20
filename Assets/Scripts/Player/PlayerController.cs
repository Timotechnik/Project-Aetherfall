using Aetherfall.Core;
using Aetherfall.Campaign;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }
        public float walkSpeed = 6.5f;
        public float sprintSpeed = 10.5f;
        public float jumpForce = 7.5f;
        public float gravity = -19.81f;
        public float mouseSensitivity = 2.2f;
        public float maxHealth = 100f;
        public float currentHealth = 100f;
        public float suitEnergy = 100f;

        public Camera playerCamera;
        public bool IsInVehicle { get; set; }
        public CharacterController Controller { get; private set; }

        private float verticalSpeed;
        private AudioSource waterAudio;
        private ParticleSystem waterSplash;
        private Material waterSplashMaterial;
        private AudioClip waterStep;
        private float waterStepDistance;
        private float groundStepDistance;
        private AudioClip[] groundSteps;
        private static readonly int FoliageMotion=Shader.PropertyToID("_AetherfallPlayerMotion");
        private static readonly int WaterMotion=Shader.PropertyToID("_AetherfallWaterMotion");
        private float pitch;
        private bool crouched;
        private WaterTraversalState waterState;
        private Vector3 lastWaterStatePosition;
        private bool hasWaterStatePosition;
        private float standingHeight;
        private Vector3 standingCenter;
        private float normalFov;
        private Vector3 cameraRest;
        private Transform viewmodel;
        private float viewmodelPhase;
        private WeaponSystem weapons;
        private Transform rifle;
        private Vector3 rifleRest;
        private Transform magazine,barrel,handguard;
        private Vector3 magazineRest,barrelScale,guardScale;
        private int displayedWeapon=-1;
        private readonly Transform[] weaponStyles=new Transform[5];
        private static readonly float[] WeaponLengths={.65f,1f,1.15f,1.25f,1.35f};
        private static readonly float[] WeaponWidths={.85f,1f,1.25f,.9f,1.8f};
        private Light muzzleFlash;
        private ParticleSystem muzzleParticles;
        private float visualShotTime=float.NegativeInfinity;
        private Transform muzzle;
        private Vector3 muzzleRest;
        private Transform muzzleEffect;
        private KineticGlove kineticGlove;
        private Transform gloveModel,gloveCore;
        private Vector3 gloveRest,coreRest;
        private Light gloveLight;
        private float gloveBlend;
        private LineRenderer gloveBeam;
        private Material gloveBeamMaterial;
        private Material muzzleMaterial;
        private Transform[] gloveFingers;
        private Quaternion[] fingerRest;
        private float launchVisual;

        internal void ReturnToWorld(Vector3 position)
        {
            WildLandscapeStreamer.Instance?.EnsureSolidsNear(position);
            bool enabled=Controller.enabled;
            Controller.enabled=false;
            transform.position=position;
            verticalSpeed=0f;
            Controller.enabled=enabled;
            Physics.SyncTransforms();
        }

        private void Awake()
        {
            Instance = this;
            Controller = GetComponent<CharacterController>();
            gameObject.tag = "Player";
            gameObject.layer = 2; // The player's own camera rays ignore its collider.

            if (playerCamera) return;
            var cameraObject = new GameObject("PlayerCamera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            playerCamera = cameraObject.AddComponent<Camera>();
            playerCamera.nearClipPlane = 0.05f;
            cameraObject.AddComponent<AudioListener>();
        }

        private void Start()
        {
            waterAudio=gameObject.AddComponent<AudioSource>();
            waterAudio.playOnAwake=false;
            waterAudio.spatialBlend=0f;
            const int sampleRate=22050;
            var samples=new float[sampleRate/4];
            var random=new System.Random(2719);
            float filtered=0f;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/samples.Length;
                filtered=Mathf.Lerp(filtered,(float)random.NextDouble()*2f-1f,.24f);
                samples[i]=filtered*Mathf.Sin(Mathf.PI*t)*Mathf.Exp(-3f*t)*.65f;
            }
            waterStep=AudioClip.Create("Procedural water splash",samples.Length,1,sampleRate,false);
            waterStep.SetData(samples,0);
            groundSteps=new AudioClip[3];
            for(int kind=0;kind<groundSteps.Length;kind++)
            {
                var data=new float[sampleRate/6];
                float noise=0f;
                for(int i=0;i<data.Length;i++)
                {
                    float t=(float)i/data.Length;
                    noise=Mathf.Lerp(noise,(float)random.NextDouble()*2f-1f,kind==0?.12f:kind==1?.35f:.75f);
                    data[i]=(noise*.7f+Mathf.Sin(t*48f)*.3f)*Mathf.Sin(Mathf.PI*t)*Mathf.Exp(-5f*t);
                }
                groundSteps[kind]=AudioClip.Create("Ground contact "+kind,data.Length,1,sampleRate,false);
                groundSteps[kind].SetData(data,0);
            }
            var splashShader=Shader.Find("Particles/Standard Unlit");
            if(splashShader)
            {
                var splashObject=new GameObject("Water contact droplets");
                splashObject.transform.SetParent(transform,false);
                waterSplash=splashObject.AddComponent<ParticleSystem>();
                waterSplash.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var splashMain=waterSplash.main;
                splashMain.loop=false;splashMain.playOnAwake=false;
                splashMain.simulationSpace=ParticleSystemSimulationSpace.World;
                splashMain.maxParticles=96;
                splashMain.startLifetime=new ParticleSystem.MinMaxCurve(.25f,.55f);
                splashMain.startSize=new ParticleSystem.MinMaxCurve(.025f,.075f);
                splashMain.startColor=new Color(.72f,.88f,.95f,.8f);
                splashMain.gravityModifier=1f;
                var splashEmission=waterSplash.emission;splashEmission.enabled=false;
                var splashShape=waterSplash.shape;splashShape.enabled=false;
                waterSplashMaterial=new Material(splashShader);
                var splashRenderer=splashObject.GetComponent<ParticleSystemRenderer>();
                splashRenderer.sharedMaterial=waterSplashMaterial;
                splashRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            standingHeight=Controller.height;
            standingCenter=Controller.center;
            normalFov=playerCamera.fieldOfView;
            cameraRest=playerCamera.transform.localPosition;
            viewmodel=Aetherfall.Graphics.ProceduralAssetFactory.BuildViewmodelWeapon(playerCamera.transform).transform;
            weapons=GetComponent<WeaponSystem>();
            kineticGlove=GetComponent<KineticGlove>();
            gloveModel=viewmodel.Find("KineticGloveEmitter");
            if(gloveModel)
            {
                gloveRest=gloveModel.localPosition;
                var fingers=new System.Collections.Generic.List<Transform>();
                foreach(Transform child in gloveModel)if(child.name=="Finger armor")fingers.Add(child);
                gloveFingers=fingers.ToArray();fingerRest=new Quaternion[gloveFingers.Length];
                for(int i=0;i<gloveFingers.Length;i++)fingerRest[i]=gloveFingers[i].localRotation;
                gloveCore=gloveModel.Find("Emitter core");
                if(gloveCore)
                {
                    coreRest=gloveCore.localScale;
                    gloveLight=gloveCore.gameObject.AddComponent<Light>();
                    gloveLight.type=LightType.Point;gloveLight.color=new Color(.1f,.8f,1f);
                    gloveLight.range=1.5f;gloveLight.shadows=LightShadows.None;gloveLight.enabled=false;
                    var shader=Shader.Find("Sprites/Default");
                    if(shader)
                    {
                        gloveBeamMaterial=new Material(shader);
                        var beamObject=new GameObject("Kinetic energy tether");
                        beamObject.transform.SetParent(gloveCore,false);
                        gloveBeam=beamObject.AddComponent<LineRenderer>();
                        gloveBeam.sharedMaterial=gloveBeamMaterial;
                        gloveBeam.useWorldSpace=true;gloveBeam.positionCount=7;
                        gloveBeam.startWidth=.025f;gloveBeam.endWidth=.008f;
                        gloveBeam.startColor=new Color(.2f,.9f,1f,.85f);
                        gloveBeam.endColor=new Color(.1f,.6f,1f,.35f);
                        gloveBeam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        gloveBeam.receiveShadows=false;gloveBeam.enabled=false;
                    }
                }
            }
            rifle=viewmodel.Find("ModularRifleMesh");
            if(rifle)
            {
                rifleRest=rifle.localPosition;
                for(int i=0;i<weaponStyles.Length;i++)weaponStyles[i]=rifle.Find("WeaponStyle"+i);
                magazine=rifle.Find("Magazine");barrel=rifle.Find("Barrel");handguard=rifle.Find("Handguard");
                muzzle=rifle.Find("Muzzle");
                if(muzzle)
                {
                    var flash=new GameObject("Shot flash");
                    muzzleRest=muzzle.localPosition;
                    muzzleEffect=flash.transform;
                    flash.transform.SetParent(rifle,false);
                    flash.transform.localPosition=muzzle.localPosition+Vector3.forward*.04f;
                    muzzleFlash=flash.AddComponent<Light>();
                    muzzleFlash.type=LightType.Point;
                    muzzleFlash.color=new Color(1f,.68f,.27f);
                    muzzleFlash.range=2.2f;
                    muzzleFlash.shadows=LightShadows.None;
                    muzzleFlash.enabled=false;
                    muzzleParticles=flash.AddComponent<ParticleSystem>();
                    muzzleParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main=muzzleParticles.main;
                    main.loop=false;main.playOnAwake=false;main.startLifetime=.07f;main.startSpeed=1.5f;main.startSize=.065f;main.startColor=new Color(1f,.65f,.2f);main.maxParticles=24;
                    var emission=muzzleParticles.emission;emission.enabled=false;
                    var shape=muzzleParticles.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=18f;shape.radius=.015f;
                    var shader=Shader.Find("Particles/Standard Unlit");
                    if(shader)
                    {
                        var renderer=muzzleParticles.GetComponent<ParticleSystemRenderer>();
                        muzzleMaterial=new Material(shader);
                        muzzleMaterial.name="Muzzle particles";
                        renderer.sharedMaterial=muzzleMaterial;
                    }
                }
                if(magazine)magazineRest=magazine.localPosition;
                if(barrel)barrelScale=barrel.localScale;
                if(handguard)guardScale=handguard.localScale;
            }
            var save = GameManager.Instance.CurrentSave;
            maxHealth = 100f + 25f * save.suitUpgrades;
            currentHealth = Mathf.Clamp(save.playerHealth, 1f, maxHealth);
        }

        private void OnDestroy()
        {
            if (Instance == this) { Instance = null; Shader.SetGlobalVector(FoliageMotion,Vector4.zero); Shader.SetGlobalVector(WaterMotion,Vector4.zero); }
            if(waterStep)Destroy(waterStep);
            if(groundSteps!=null)foreach(var clip in groundSteps)if(clip)Destroy(clip);
            if(waterSplashMaterial)Destroy(waterSplashMaterial);
            if(gloveBeamMaterial)Destroy(gloveBeamMaterial);
            if(muzzleMaterial)Destroy(muzzleMaterial);
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!input || Time.timeScale == 0f || currentHealth <= 0f)
            {
                if(currentHealth<=0f)
                {
                    waterState=WaterTraversalState.Dry;
                    hasWaterStatePosition=false;
                    waterStepDistance=0f;
                }
                Shader.SetGlobalVector(FoliageMotion,Vector4.zero);
                Shader.SetGlobalVector(WaterMotion,Vector4.zero);
                groundStepDistance=waterStepDistance=0f;
                return;
            }
            float sensitivity=mouseSensitivity*(input.Aim&&!IsInVehicle?.48f:1f);
            playerCamera.fieldOfView=Mathf.Lerp(playerCamera.fieldOfView,input.Aim&&!IsInVehicle?normalFov*.68f:normalFov,1f-Mathf.Exp(-12f*Time.deltaTime));
            pitch = Mathf.Clamp(pitch - input.Look.y * sensitivity, -85f, 85f);
            playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(0f, input.Look.x * sensitivity, 0f);
            if (IsInVehicle)
            {
                waterState=WaterTraversalState.Dry;
                hasWaterStatePosition=false;
                Shader.SetGlobalVector(FoliageMotion,Vector4.zero); Shader.SetGlobalVector(WaterMotion,Vector4.zero);
                waterStepDistance=0f;
                verticalSpeed=0f;
                playerCamera.transform.localPosition=Vector3.Lerp(playerCamera.transform.localPosition,cameraRest,1f-Mathf.Exp(-12f*Time.deltaTime));
                return;
            }

            if(input.Crouch)
            {
                if(!crouched)crouched=true;
                else
                {
                    Vector3 top=transform.TransformPoint(standingCenter+Vector3.up*(standingHeight*.5f-Controller.radius));
                    if(!Physics.CheckSphere(top,Controller.radius*.95f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))crouched=false;
                }
            }
            float height=crouched?standingHeight*.65f:standingHeight;
            Controller.height=height;
            Controller.center=standingCenter-Vector3.up*((standingHeight-height)*.5f);
            playerCamera.transform.localPosition=Vector3.Lerp(playerCamera.transform.localPosition,cameraRest-Vector3.up*(standingHeight-height),1f-Mathf.Exp(-12f*Time.deltaTime));
            Vector3 movement = Vector3.ClampMagnitude(transform.right * input.Move.x + transform.forward * input.Move.y,1f);
            Vector3 footPosition=transform.TransformPoint(Controller.center-Vector3.up*(Controller.height*.5f));
            if(hasWaterStatePosition&&(transform.position-lastWaterStatePosition).sqrMagnitude>100f)
            {
                waterState=WaterTraversalState.Dry;
                waterStepDistance=0f;
            }
            lastWaterStatePosition=transform.position;
            hasWaterStatePosition=true;
            Vector4 waterWind=Shader.GetGlobalVector("_AetherfallWind");
            float waterDepth=0f,waterSurface=0f,waterBedDepth=0f;
            bool waterArea=WaterLandscape.Shore(footPosition.x,footPosition.z)<0f;
            if(waterArea)
            {
                float level=WaterLandscape.WaterLevel(footPosition.x,footPosition.z);
                waterBedDepth=Aetherfall.Campaign.WorldAtlas.Height(footPosition.x,footPosition.z,out float bedHeight)
                    ?Mathf.Max(0f,level-bedHeight):1f;
                waterSurface=WaterLandscape.SurfaceHeight(footPosition.x,footPosition.z,Time.time,waterBedDepth,waterWind);
                waterDepth=Mathf.Max(0f,waterSurface-footPosition.y);
            }
            float immersion=Mathf.Clamp01(waterDepth/Mathf.Max(.1f,Controller.height));
            bool inWater=waterArea&&footPosition.y<waterSurface+.08f;
            waterState=WaterLandscape.AdvanceTraversalState(waterState,inWater,immersion);
            bool swimming=waterState==WaterTraversalState.Swimming;
            bool sprinting=!swimming&&!crouched&&!input.Aim&&input.Boost&&
                input.Move.sqrMagnitude>.01f&&suitEnergy>5f;
            suitEnergy=Mathf.Clamp(suitEnergy+(sprinting?-18f:12f)*Time.deltaTime,0f,100f);
            float activeGravity=DynamicWeatherAndZones.GetZone(transform.position)==1?gravity*.45f:gravity;
            if(swimming)
            {
                float cameraAboveFeet=Mathf.Max(.1f,playerCamera.transform.position.y-footPosition.y);
                float targetFootHeight=waterSurface-cameraAboveFeet+.18f;
                float buoyancy=Mathf.Clamp(4.5f*(targetFootHeight-footPosition.y)-2.5f*verticalSpeed,-8f,8f);
                verticalSpeed=Mathf.Clamp(verticalSpeed+buoyancy*Time.deltaTime,-2.5f,2.5f);
                if(input.Jump&&!crouched)verticalSpeed=Mathf.Max(verticalSpeed,1.3f);
            }
            else if (Controller.isGrounded)
            {
                if (verticalSpeed < 0f) verticalSpeed = -2f;
                if (input.Jump&&!crouched) verticalSpeed = jumpForce;
            }
            if(!swimming)verticalSpeed += activeGravity * Time.deltaTime;
            var collisions=Controller.Move((movement * (swimming?walkSpeed*.48f:(sprinting ? sprintSpeed : walkSpeed*(crouched?.48f:input.Aim?.65f:1f))*Mathf.Lerp(1f,.48f,immersion)) + Vector3.up * verticalSpeed) * Time.deltaTime);
            Vector3 feet=transform.TransformPoint(Controller.center-Vector3.up*(Controller.height*.5f));
            Vector3 velocity=Controller.velocity;
            float contactSpeed=(Controller.isGrounded||swimming)?Mathf.Clamp01(new Vector2(velocity.x,velocity.z).magnitude/4f):0f;
            Shader.SetGlobalVector(FoliageMotion,new Vector4(feet.x,feet.y,feet.z,contactSpeed));
            float surface=WaterLandscape.WaterLevel(feet.x,feet.z);
            if(WaterLandscape.Shore(feet.x,feet.z)<0f)
            {
                float level=WaterLandscape.WaterLevel(feet.x,feet.z);
                float depth=Aetherfall.Campaign.WorldAtlas.Height(feet.x,feet.z,out float bedHeight)
                    ?Mathf.Max(0f,level-bedHeight):1f;
                surface=WaterLandscape.SurfaceHeight(feet.x,feet.z,Time.time,depth,waterWind);
            }
            bool wet=WaterLandscape.Shore(feet.x,feet.z)<0f&&feet.y<surface+.08f;
            float wakeSpeed=wet?Mathf.Clamp01(velocity.magnitude/4f):0f;
            Shader.SetGlobalVector(WaterMotion,new Vector4(feet.x,surface,feet.z,wakeSpeed));
            if(wet&&wakeSpeed>.08f)
            {
                waterStepDistance+=new Vector2(velocity.x,velocity.z).magnitude*Time.deltaTime;
                if(waterStepDistance>=(swimming?1.4f:.85f))
                {
                    waterStepDistance=0f;
                    if(waterAudio&&waterStep)waterAudio.PlayOneShot(waterStep,Mathf.Lerp(.12f,.55f,wakeSpeed));
                    if(waterSplash)
                    {
                        int count=Mathf.RoundToInt(Mathf.Lerp(4f,14f,wakeSpeed));
                        for(int i=0;i<count;i++)
                        {
                            float angle=i*2.399963f;
                            Vector3 radial=new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                            var droplet=new ParticleSystem.EmitParams();
                            droplet.position=new Vector3(feet.x,surface+.025f,feet.z)+radial*.12f;
                            droplet.velocity=radial*(.4f+wakeSpeed)+Vector3.up*(.8f+wakeSpeed*1.6f)+velocity*.15f;
                            waterSplash.Emit(droplet,1);
                        }
                    }
                }
            }
            else waterStepDistance=0f;
            if(!wet&&Controller.isGrounded&&contactSpeed>.05f)
            {
                groundStepDistance+=new Vector2(velocity.x,velocity.z).magnitude*Time.deltaTime;
                if(groundStepDistance>=(crouched?.65f:sprinting?1.8f:1.15f))
                {
                    groundStepDistance=0f;
                    if(Physics.Raycast(feet+Vector3.up*.25f,Vector3.down,out var groundHit,.8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    {
                        int kind=groundHit.normal.y<.82f?2:0;
                        if(Aetherfall.Campaign.WorldAtlas.SampleSurface(groundHit.point.x,groundHit.point.z,out var worldSurfaceSample))
                        {
                            if(worldSurfaceSample.RoadMask>.45f||worldSurfaceSample.Materials.Ground.w>.5f||
                               worldSurfaceSample.Materials.Secondary.x>.35f||worldSurfaceSample.Materials.Secondary.z>.35f)kind=2;
                            else if(worldSurfaceSample.Materials.Ground.z>worldSurfaceSample.Materials.Ground.x&&
                                    worldSurfaceSample.Materials.Ground.z>worldSurfaceSample.Materials.Ground.y)kind=1;
                        }
                        else
                        {
                            var surfaceName=groundHit.collider.gameObject.name.ToLowerInvariant();
                            if(surfaceName.Contains("road")||surfaceName.Contains("asphalt")||surfaceName.Contains("straße"))kind=2;
                            else if(surfaceName.Contains("grass")||surfaceName.Contains("wiese"))kind=1;
                        }
                        if(waterAudio&&groundSteps!=null)waterAudio.PlayOneShot(groundSteps[kind],crouched?.12f:sprinting?.48f:.28f);
                    }
                }
            }
            else groundStepDistance=0f;
            if((collisions&CollisionFlags.Above)!=0&&verticalSpeed>0f)verticalSpeed=0f;
            if (transform.position.y < -15f) TakeDamage(currentHealth);
        }

        private void LateUpdate()
        {
            if(!viewmodel)return;
            bool visible=!IsInVehicle&&currentHealth>0f&&!Aetherfall.UI.CampaignConversation.ConsumesInput;
            if(viewmodel.gameObject.activeSelf!=visible)viewmodel.gameObject.SetActive(visible);
            if(!visible||Time.deltaTime<=0f){if(muzzleFlash)muzzleFlash.enabled=false;if(gloveBeam)gloveBeam.enabled=false;if(gloveLight)gloveLight.enabled=false;return;}
            var input=GameInput.Current;
            if(!input)return;
            float speed=Controller.velocity.magnitude;
            float motion=Controller.isGrounded?Mathf.Clamp01(speed/6.5f):0f;
            viewmodelPhase=Mathf.Repeat(viewmodelPhase+Time.deltaTime*(4f+motion*6f),Mathf.PI*2f);
            float amplitude=input.Aim?.003f:.012f;
            Vector3 offset=new Vector3(Mathf.Sin(viewmodelPhase)*motion*amplitude,Mathf.Cos(viewmodelPhase*2f)*motion*amplitude,0);
            if(input.Aim)offset+=new Vector3(-.12f,.025f,.045f);
            if(gloveModel&&kineticGlove)
            {
                bool holding=kineticGlove.IsHoldingObject;
                gloveBlend=Mathf.MoveTowards(gloveBlend,holding?1f:0f,Time.deltaTime*6f);
                if(kineticGlove.ConsumedFireFrame==Time.frameCount)launchVisual=1f;
                else launchVisual=Mathf.MoveTowards(launchVisual,0f,Time.deltaTime*5f);
                float pulse=launchVisual;
                if(gloveFingers!=null)for(int i=0;i<gloveFingers.Length;i++)
                    gloveFingers[i].localRotation=fingerRest[i]*Quaternion.Euler(0,0,gloveBlend*25f-pulse*15f);
                gloveModel.localPosition=gloveRest+new Vector3(.045f,.09f,.12f)*gloveBlend-Vector3.forward*pulse*.045f;
                gloveModel.localRotation=Quaternion.Euler(-22f*gloveBlend,8f*gloveBlend,12f*gloveBlend);
                if(gloveCore)gloveCore.localScale=coreRest*(1f+gloveBlend*(.2f+.1f*Mathf.Sin(Time.time*12f)));
                if(gloveBeam&&gloveCore)
                {
                    var body=kineticGlove.HeldBody;
                    gloveBeam.enabled=holding&&body;
                    if(gloveBeam.enabled)
                    {
                        Vector3 start=gloveCore.position,end=body.worldCenterOfMass;
                        for(int i=0;i<7;i++)
                        {
                            float t=i/6f;
                            float wave=Mathf.Sin(t*Mathf.PI)*Mathf.Sin(Time.time*14f+t*12f)*.035f;
                            gloveBeam.SetPosition(i,Vector3.Lerp(start,end,t)+playerCamera.transform.right*wave);
                        }
                    }
                }
                if(gloveLight){gloveLight.enabled=gloveBlend>.01f||pulse>0f;gloveLight.intensity=gloveBlend*1.3f+pulse*2f;}
            }
            if(rifle&&weapons)
            {
                int selected=Mathf.Clamp((int)weapons.currentWeapon,0,4);
                if(displayedWeapon!=selected)
                {
                    displayedWeapon=selected;
                    for(int i=0;i<weaponStyles.Length;i++)if(weaponStyles[i])weaponStyles[i].gameObject.SetActive(i==selected);
                    if(barrel)barrel.localScale=Vector3.Scale(barrelScale,new Vector3(WeaponWidths[selected],WeaponLengths[selected],WeaponWidths[selected]));
                    if(muzzle&&barrel)
                    {
                        muzzle.localPosition=muzzleRest+Vector3.forward*(barrelScale.y*(WeaponLengths[selected]-1f));
                        if(muzzleEffect)muzzleEffect.localPosition=muzzle.localPosition+Vector3.forward*.04f;
                    }
                    if(handguard)handguard.localScale=Vector3.Scale(guardScale,new Vector3(WeaponWidths[selected],WeaponWidths[selected],WeaponLengths[selected]));
                    if(magazine)magazine.gameObject.SetActive(selected!=4);
                }
                float shotAge=Time.time-WeaponSystem.LastShotTime;
                if(muzzleParticles&&WeaponSystem.LastShotTime!=visualShotTime&&shotAge>=0f&&shotAge<.1f)
                {
                    visualShotTime=WeaponSystem.LastShotTime;
                    muzzleParticles.Emit(8);
                }
                if(muzzleFlash)
                {
                    muzzleFlash.enabled=shotAge>=0f&&shotAge<.055f;
                    if(muzzleFlash.enabled)muzzleFlash.intensity=2.5f*(1f-shotAge/.055f);
                }
                float kick=shotAge>=0f&&shotAge<.22f?Mathf.Exp(-shotAge*19f):0f;
                float reload=0f;
                if(weapons.ReloadWeapon==(int)weapons.currentWeapon&&weapons.ReloadDuration>0f)
                {
                    float t=(Time.time-weapons.ReloadStarted)/weapons.ReloadDuration;
                    if(t>=0f&&t<1f)reload=Mathf.Sin(t*Mathf.PI);
                }
                if(magazine)magazine.localPosition=magazineRest+Vector3.down*(reload*.15f);
                rifle.localPosition=rifleRest+new Vector3(0,-reload*.19f,-kick*.065f);
                rifle.localRotation=Quaternion.Euler(-kick*8f+reload*32f,0,reload*18f);
            }
            float blend=1f-Mathf.Exp(-12f*Time.deltaTime);
            viewmodel.localPosition=Vector3.Lerp(viewmodel.localPosition,offset,blend);
            viewmodel.localRotation=Quaternion.Slerp(viewmodel.localRotation,Quaternion.Euler(-input.Look.y*.35f,input.Look.x*.35f,0),blend);
        }

        internal void FocusConversation(Vector3 target,float dt)
        {
            if(!playerCamera||IsInVehicle)return;
            Vector3 direction=target-playerCamera.transform.position;
            Vector3 flat=Vector3.ProjectOnPlane(direction,Vector3.up);
            if(flat.sqrMagnitude<.01f)return;
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),120f*dt);
            float goal=-Mathf.Atan2(direction.y,flat.magnitude)*Mathf.Rad2Deg;
            pitch=Mathf.MoveTowards(pitch,Mathf.Clamp(goal,-65f,65f),95f*dt);
            playerCamera.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }

        public void TakeDamage(float amount)
        {
            if (currentHealth <= 0f || amount <= 0f || float.IsNaN(amount)) return;
            currentHealth = Mathf.Max(0f, currentHealth - amount);
            if (currentHealth <= 0f) GameManager.Instance.OnPlayerDeath();
        }

        public void Heal(float amount)
        {
            if(currentHealth>0f&&amount>0f&&!float.IsNaN(amount))currentHealth=Mathf.Min(maxHealth,currentHealth+amount);
        }
    }
}