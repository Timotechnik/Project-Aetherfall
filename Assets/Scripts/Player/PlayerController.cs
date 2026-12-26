using Aetherfall.Core;
using Aetherfall.Campaign;
using Aetherfall.World;
using Aetherfall.Graphics;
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
        private readonly HumanMotionState bodyMotion=new HumanMotionState();
        private Vector3 rollDirection;
        private bool previouslyGrounded,haveGroundContact;
        private float cameraActionDrop,cameraActionLean;
        public bool IsMotionLocked => bodyMotion.Locked || IsClimbing || IsMantling;
        public bool IsRolling => bodyMotion.Rolling;
        public float RollPhase => bodyMotion.RollPhase;
        public float LandingStrength => bodyMotion.ImpactStrength;
        public float LandingPhase => bodyMotion.RecoveryPhase;
        public bool IsAirborne => haveGroundContact&&!previouslyGrounded&&!IsInVehicle&&!IsClimbing&&!IsMantling&&waterState==WaterTraversalState.Dry;
        private WaterTraversalState waterState;
        private bool diving;
        public bool IsSwimming => waterState==WaterTraversalState.Swimming;
        public Vector3 ClimbSurfaceNormal => IsClimbing || IsMantling ? lastClimbNormal : Vector3.zero;
        public float MantleProgress => IsMantling ? Mathf.Clamp01(1f-mantleRemaining/1.5f) : 0f;
        private Vector3 lastClimbNormal;
        private Vector3 lastClimbContact;
        public Vector3 ClimbContactPoint => IsClimbing || IsMantling ? lastClimbContact : transform.position;
        public Vector3 MantleDestination => IsMantling ? mantleTarget : transform.position;
        private float mantleRemaining;
        private Vector3 mantleTarget;
        public bool IsMantling => mantleRemaining>0f;
        public bool IsClimbing { get; private set; }
        [Min(1f)] public float maxBreathSeconds=45f;
        private float breathRemaining=45f;
        public float BreathFraction => Mathf.Clamp01(breathRemaining/Mathf.Max(1f,maxBreathSeconds));
        public bool IsDiving => diving && waterState==WaterTraversalState.Swimming;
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
        private WeaponVisualRuntime weaponVisuals;
        private KineticGlove kineticGlove;
        private Transform gloveModel,gloveCore;
        private Vector3 gloveRest,coreRest;
        private Light gloveLight;
        private float gloveBlend;
        private LineRenderer gloveBeam;
        private Material gloveBeamMaterial;
        private Transform[] gloveFingers;
        private Quaternion[] fingerRest;
        private float launchVisual;

        public bool IsCrouched => crouched;

        public bool TryRecoverAt(Vector3 pelvisPosition)
        {
            if (TryRecoverCandidate(pelvisPosition)) return true;
            for (int ring = 1; ring <= 3; ring++)
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI / 4f;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * .25f);
                    if (TryRecoverCandidate(pelvisPosition + offset)) return true;
                }
            return false;
        }

        private bool TryRecoverCandidate(Vector3 pelvisPosition)
        {
            if (!Controller || !Controller.enabled || IsInVehicle || IsSwimming) return false;
            if (Vector3.Distance(transform.position, pelvisPosition) > 4f) return false;
            if (!Physics.Raycast(pelvisPosition + Vector3.up * .5f, Vector3.down, out var ground, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (ground.normal.y < .65f) return false;
            float radius = Controller.radius * .95f;
            float bottom = standingCenter.y - standingHeight * .5f;
            Vector3 position = ground.point - Vector3.up * bottom + Vector3.up * .04f;
            Vector3 low = position + transform.rotation * (standingCenter + Vector3.down * (standingHeight * .5f - radius));
            Vector3 high = position + transform.rotation * (standingCenter + Vector3.up * (standingHeight * .5f - radius));
            if (Physics.CheckCapsule(low, high, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float lowHeight = Mathf.Max(Controller.radius * 2f, standingHeight * .55f);
                Vector3 crouchHigh = low + Vector3.up * Mathf.Max(0f, lowHeight - radius * 2f);
                if (Physics.CheckCapsule(low, crouchHigh, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                crouched = true;
                Controller.height = lowHeight;
                Controller.center = new Vector3(standingCenter.x, bottom + lowHeight * .5f, standingCenter.z);
            }
            ReturnToWorld(position);
            return true;
        }

#if UNITY_EDITOR
        public void SetGameplayCaptureSpawn(Vector3 position)
        {
            ReturnToWorld(position);
        }
#endif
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

        public PhysicalCarry PhysicalCarry { get; private set; }
        private bool CarryingPhysically => PhysicalCarry && PhysicalCarry.Held;

        private void Awake()
        {
            PhysicalCarry = GetComponent<PhysicalCarry>();
            if (!PhysicalCarry) PhysicalCarry = gameObject.AddComponent<PhysicalCarry>();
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

        public LyraLocomotionAnimator BodyAnimator { get; private set; }
        private Transform lyraBodyRoot;
        public bool ThirdPersonBodyVisible { get; private set; }

        public void SetThirdPersonBodyVisible(bool visible)
        {
            ThirdPersonBodyVisible = visible;
            if (!lyraBodyRoot) return;
            foreach (var renderer in lyraBodyRoot.GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = visible ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }


        public bool AttachLyraBody()
        {
            if (BodyAnimator) return true;
            if (!Resources.Load<GameObject>("Characters/Lyra/LyraMpfbPrefab")) return false;
            Vector3 feet = transform.TransformPoint(Controller.center - Vector3.up * Controller.height * .5f);
            Transform body = StoryActor.Create(transform, "Lyra", feet, false);
            lyraBodyRoot = body;
            var old = body.GetComponentInChildren<LyraLocomotionController>(true);
            if (old) old.enabled = false;
            foreach (var shape in body.GetComponentsInChildren<Collider>(true)) shape.enabled = false;
            BodyAnimator = body.GetComponentInChildren<LyraLocomotionAnimator>(true);
            if (!BodyAnimator) BodyAnimator = body.gameObject.AddComponent<LyraLocomotionAnimator>();
            BodyAnimator.manualStep = false;
            BodyAnimator.CacheRig();
            return true;
        }

        private void Start()
        {
            if (AttachLyraBody())
            {
                SetThirdPersonBodyVisible(false);
            }
            else Debug.LogWarning("[Player] Anatomical Lyra body unavailable; full-body movement verification blocked.", this);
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
                weaponVisuals=rifle.gameObject.AddComponent<WeaponVisualRuntime>();
                weaponVisuals.Initialize(weapons);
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
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!input || Time.timeScale == 0f || currentHealth <= 0f)
            {
                if(currentHealth<=0f)
                {
                    bodyMotion.Reset();haveGroundContact=false;
                    waterState=WaterTraversalState.Dry;IsClimbing=false;mantleRemaining=0f;diving=false;breathRemaining=maxBreathSeconds;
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
                bodyMotion.Reset();haveGroundContact=false;
                cameraActionDrop=cameraActionLean=0f;
                waterState=WaterTraversalState.Dry;IsClimbing=false;mantleRemaining=0f;diving=false;breathRemaining=maxBreathSeconds;
                hasWaterStatePosition=false;
                Shader.SetGlobalVector(FoliageMotion,Vector4.zero); Shader.SetGlobalVector(WaterMotion,Vector4.zero);
                waterStepDistance=0f;
                verticalSpeed=0f;
                playerCamera.transform.localPosition=Vector3.Lerp(playerCamera.transform.localPosition,cameraRest,1f-Mathf.Exp(-12f*Time.deltaTime));
                return;
            }

            Vector3 movement = Vector3.ClampMagnitude(transform.right * input.Move.x + transform.forward * input.Move.y,1f);
            Vector3 footPosition=transform.TransformPoint(Controller.center-Vector3.up*(Controller.height*.5f));
            if(hasWaterStatePosition&&(transform.position-lastWaterStatePosition).sqrMagnitude>100f)
            {
                bodyMotion.Reset();haveGroundContact=false;
                waterState=WaterTraversalState.Dry;IsClimbing=false;mantleRemaining=0f;diving=false;breathRemaining=maxBreathSeconds;
                waterStepDistance=0f;
            }
            lastWaterStatePosition=transform.position;
            hasWaterStatePosition=true;
            Vector4 waterWind=Shader.GetGlobalVector("_AetherfallWind");
            float waterDepth=0f,waterSurface=0f,waterBedDepth=0f,waterBedElevation=0f;
            bool waterArea=WaterLandscape.Shore(footPosition.x,footPosition.z)<0f;
            if(waterArea)
            {
                float level=WaterLandscape.WaterLevel(footPosition.x,footPosition.z);
                waterBedDepth=Aetherfall.Campaign.WorldAtlas.Height(footPosition.x,footPosition.z,out float bedHeight)
                    ?Mathf.Max(0f,level-bedHeight):1f;
                waterBedElevation=level-waterBedDepth;
                waterSurface=WaterLandscape.SurfaceHeight(footPosition.x,footPosition.z,Time.time,waterBedDepth,waterWind);
                waterDepth=Mathf.Max(0f,waterSurface-footPosition.y);
            }
            float immersion=Mathf.Clamp01(waterDepth/Mathf.Max(.1f,Controller.height));
            bool inWater=waterArea&&footPosition.y<waterSurface+.08f;
            waterState=WaterLandscape.AdvanceTraversalState(waterState,inWater,immersion);
            bool swimming=waterState==WaterTraversalState.Swimming;
            if(!swimming)diving=false;
            else if(input.Jump)diving=false;
            else if(input.Crouch&&BreathFraction>.1f)diving=true;
            bool groundedBefore=Controller.isGrounded;
            bodyMotion.Advance(Time.deltaTime);
            if(bodyMotion.Rolling&&(!groundedBefore||waterState!=WaterTraversalState.Dry))bodyMotion.EndRoll();
            bool requestRoll=!IsMantling&&!IsClimbing&&HumanMotionRules.CanRoll(groundedBefore,waterState==WaterTraversalState.Dry,
                input.Boost,input.Crouch,input.Aim,(kineticGlove&&kineticGlove.IsHoldingObject)||CarryingPhysically,movement.sqrMagnitude,suitEnergy);
            if(requestRoll&&!bodyMotion.Recovering&&bodyMotion.BeginRoll())
            {
                rollDirection=movement.normalized;
                suitEnergy-=12f;
                crouched=false;
            }
            else if(input.Crouch&&!swimming&&!IsClimbing&&!IsMantling&&!bodyMotion.Rolling&&!bodyMotion.Recovering)
            {
                if(!crouched)crouched=true;
                else if(ClearToStand())crouched=false;
            }
            float tuck=bodyMotion.Rolling?HumanMotionRules.RollTuck(bodyMotion.RollPhase):0f;
            float compression=bodyMotion.Recovering?HumanMotionRules.LandingCompression(bodyMotion.RecoveryPhase,bodyMotion.ImpactStrength):0f;
            // Keep the bottom of the real collision capsule stationary. Never
            // expand into overhead geometry after a roll or landing.
            float minimumHeight=Mathf.Min(standingHeight,Controller.radius*2f+.04f);
            float desiredHeight=Mathf.Max(minimumHeight,standingHeight*Mathf.Min(crouched?.65f:1f,1f-.45f*tuck-.16f*compression));
            if(desiredHeight>Controller.height+.001f&&!ClearToStand())crouched=true;
            float height=crouched?Mathf.Min(desiredHeight,Mathf.Max(minimumHeight,standingHeight*.65f)):desiredHeight;
            if(height>Controller.height+.001f&&!ClearToStand())height=Controller.height;
            Controller.height=height;
            Controller.center=standingCenter-Vector3.up*((standingHeight-height)*.5f);
            cameraActionDrop=Mathf.Lerp(cameraActionDrop,.10f*tuck+.13f*compression,1f-Mathf.Exp(-16f*Time.deltaTime));
            cameraActionLean=Mathf.Lerp(cameraActionLean,bodyMotion.Rolling?Mathf.Sin(bodyMotion.RollPhase*Mathf.PI)*12f:compression*5f,1f-Mathf.Exp(-14f*Time.deltaTime));
            playerCamera.transform.localPosition=Vector3.Lerp(playerCamera.transform.localPosition,cameraRest-Vector3.up*(standingHeight-height+cameraActionDrop),1f-Mathf.Exp(-12f*Time.deltaTime));
            playerCamera.transform.localRotation=Quaternion.Euler(Mathf.Clamp(pitch+cameraActionLean,-85f,85f),0f,bodyMotion.Rolling?4f*Mathf.Sin(bodyMotion.RollPhase*Mathf.PI):0f);
            bool sprinting=!CarryingPhysically&&!swimming&&!crouched&&!IsMotionLocked&&!input.Aim&&input.Boost&&
                input.Move.sqrMagnitude>.01f&&suitEnergy>5f;
            suitEnergy=Mathf.Clamp(suitEnergy+(sprinting?-18f:12f)*Time.deltaTime,0f,100f);
            float activeGravity=DynamicWeatherAndZones.GetZone(transform.position)==1?gravity*.45f:gravity;
            if(swimming)
            {
                float cameraAboveFeet=Mathf.Max(.1f,playerCamera.transform.position.y-footPosition.y);
                float targetFootHeight=waterSurface-cameraAboveFeet+.18f;
                float buoyancy=Mathf.Clamp(4.5f*(targetFootHeight-footPosition.y)-2.5f*verticalSpeed,-8f,8f);
                if(!diving)verticalSpeed=Mathf.Clamp(verticalSpeed+buoyancy*Time.deltaTime,-2.5f,2.5f);
                // Crouch acts as a dive request in deep water; jump returns to the surface.
                if(diving)
                {
                    float bedClearance=Mathf.Max(0f,footPosition.y-waterBedElevation);
                    // Forward/backward input follows camera pitch while submerged.
                    float pitchDrive=playerCamera.transform.forward.y*input.Move.y*walkSpeed*.48f;
                    float desiredDiveSpeed=input.Move.sqrMagnitude>.01f?pitchDrive:-.65f;
                    float minimumVerticalSpeed=Mathf.Clamp((.35f-bedClearance)*3f,-1.8f,1.3f);
                    float descent=Mathf.Clamp(Mathf.Max(desiredDiveSpeed,minimumVerticalSpeed),-1.8f,1.3f);
                    verticalSpeed=Mathf.MoveTowards(verticalSpeed,descent,6f*Time.deltaTime);
                }
                else if(input.Jump)verticalSpeed=Mathf.Max(verticalSpeed,1.3f);
            }
            else if (Controller.isGrounded)
            {
                if (verticalSpeed < 0f) verticalSpeed = -2f;
                if (input.Jump&&!CarryingPhysically&&!crouched&&!IsMotionLocked) verticalSpeed = jumpForce;
            }
            // Assisted wall ascent: require deliberate forward+jump input and a nearby steep surface.
            bool wasClimbing=IsClimbing;
            bool climbing=false;
            Vector3 climbNormal=Vector3.zero;
            if(!CarryingPhysically&&!IsMantling&&!swimming&&!crouched&&!bodyMotion.Locked&&input.JumpHeld&&input.Move.y>.5f&&
                !(kineticGlove&&kineticGlove.IsHoldingObject)&&suitEnergy>5f)
            {
                Vector3 chest=footPosition+Vector3.up*(Controller.height*.65f);
                if(Physics.Raycast(chest,transform.forward,out var wall,Controller.radius+.65f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                    Mathf.Abs(wall.normal.y)<.25f&&(!wall.rigidbody||wall.rigidbody.isKinematic)&&
                    !wall.collider.transform.IsChildOf(transform))
                {
                    climbing=true;
                    climbNormal=Vector3.ProjectOnPlane(wall.normal,Vector3.up).normalized;
                    lastClimbNormal=climbNormal;
                    lastClimbContact=wall.point;
                    verticalSpeed=2.2f;
                    suitEnergy=Mathf.Max(0f,suitEnergy-(sprinting?4f:34f)*Time.deltaTime);
                }
            }
            IsClimbing=climbing;
            if(swimming||bodyMotion.Locked)mantleRemaining=0f;
            bool mantling=IsMantling;
            if(wasClimbing&&!climbing&&!swimming)
            {
                verticalSpeed=Mathf.Min(verticalSpeed,0f);
                if(input.Move.y>.5f&&input.JumpHeld&&lastClimbNormal.sqrMagnitude>.5f)
                {
                    Vector3 probe=footPosition-lastClimbNormal*(Controller.radius+.65f)+Vector3.up*(Controller.height+.4f);
                    if(Physics.Raycast(probe,Vector3.down,out var ledge,Controller.height+.5f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&ledge.normal.y>.75f&&
                        (!ledge.rigidbody||ledge.rigidbody.isKinematic)&&ledge.point.y>footPosition.y+.05f)
                    {
                        float radius=Controller.radius;
                        Vector3 bottom=ledge.point+Vector3.up*(radius+.08f);
                        Vector3 top=bottom+Vector3.up*Mathf.Max(0f,Controller.height-2f*radius);
                        if(!Physics.CheckCapsule(bottom,top,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        {
                            mantling=true;
                            mantleRemaining=1.5f;
                            mantleTarget=ledge.point+Vector3.up*.08f;
                            verticalSpeed=2.2f;
                        }
                    }
                }
            }
            bool headSubmerged=inWater&&playerCamera.transform.position.y<waterSurface-.08f;
            breathRemaining=Mathf.Clamp(breathRemaining+(headSubmerged?-1f:5f)*Time.deltaTime,0f,maxBreathSeconds);
            if(headSubmerged&&breathRemaining<=0f)
            {
                diving=false;
                TakeDamage(8f*Time.deltaTime);
                if(currentHealth<=0f)return;
            }
            if(!swimming&&!climbing&&!mantling)verticalSpeed += activeGravity * Time.deltaTime;
            Vector3 travel=movement*(swimming?walkSpeed*.48f:(sprinting?sprintSpeed:walkSpeed*(crouched?.48f:input.Aim?.65f:1f))*Mathf.Lerp(1f,.48f,immersion));
            if (CarryingPhysically) travel *= PhysicalCarry.SpeedScale * Mathf.Lerp(.25f, 1f, PhysicalCarry.Phase);
            // Carrying a heavy object increases locomotion effort without changing analog input.
            if(kineticGlove && kineticGlove.IsHoldingObject && kineticGlove.HeldBody)
            {
                float load = Mathf.Clamp01(kineticGlove.HeldBody.mass / 150f);
                travel *= Mathf.Lerp(1f, .55f, load);
            }
            if(mantling)
            {
                mantleRemaining=Mathf.Max(0f,mantleRemaining-Time.deltaTime);
                Vector3 remaining=mantleTarget-footPosition;
                verticalSpeed=Mathf.Clamp(remaining.y*6f,-1f,2.2f);
                travel=remaining.y>.12f?Vector3.zero:Vector3.ClampMagnitude(Vector3.ProjectOnPlane(remaining,Vector3.up)*5f,1.5f);
                if(remaining.sqrMagnitude<.025f)mantleRemaining=0f;
            }
            if(climbing)
            {
                Vector3 wallTangent=Vector3.Cross(climbNormal,Vector3.up).normalized;
                if(Vector3.Dot(wallTangent,transform.right)<0f)wallTangent=-wallTangent;
                travel=-climbNormal*.35f+wallTangent*Mathf.Clamp(input.Move.x,-1f,1f)*1.2f;
            }
            if(bodyMotion.Rolling)travel=rollDirection*HumanMotionRules.RollSpeed(bodyMotion.RollPhase);
            else if(bodyMotion.Recovering)travel*=1f-.76f*compression;
            float downwardSpeed=Mathf.Max(0f,-verticalSpeed);
            var collisions=Controller.Move((travel+Vector3.up*verticalSpeed)*Time.deltaTime);
            if(mantling&&((collisions&CollisionFlags.Above)!=0||((collisions&CollisionFlags.Sides)!=0&&travel.sqrMagnitude>.01f)))
                mantleRemaining=0f;
            // Discard blocked vertical momentum rather than accumulating it against geometry.
            if((collisions&CollisionFlags.Above)!=0&&verticalSpeed>0f)verticalSpeed=0f;
            if((collisions&CollisionFlags.Below)!=0&&verticalSpeed<0f)
                verticalSpeed=swimming?0f:-2f;
            bool groundedNow=(collisions&CollisionFlags.Below)!=0||Controller.isGrounded;
            if(bodyMotion.Rolling&&((collisions&CollisionFlags.Sides)!=0||!groundedNow))bodyMotion.EndRoll();
            if(haveGroundContact&&!previouslyGrounded&&groundedNow&&!swimming&&!climbing&&!mantling)bodyMotion.Land(downwardSpeed);
            if(swimming){bodyMotion.Reset();haveGroundContact=false;}
            else{haveGroundContact=true;previouslyGrounded=groundedNow;}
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

        private bool ClearToStand()
        {
            float bottom=standingCenter.y-standingHeight*.5f;
            float radius=Controller.radius*.95f;
            // Only the extra overhead volume, not the current occupied capsule
            // or the floor. The player's Ignore Raycast layer is excluded.
            float y=bottom+standingHeight-radius;
            float low=Mathf.Min(y,bottom+Controller.height-radius);
            return !Physics.CheckCapsule(transform.TransformPoint(new Vector3(standingCenter.x,low,standingCenter.z)),
                transform.TransformPoint(new Vector3(standingCenter.x,y,standingCenter.z)),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        private void LateUpdate()
        {
            if(!viewmodel)return;
            bool visible=!ThirdPersonBodyVisible&&!IsInVehicle&&currentHealth>0f&&!Aetherfall.UI.CampaignConversation.ConsumesInput;
            if(viewmodel.gameObject.activeSelf!=visible)viewmodel.gameObject.SetActive(visible);
            if(!visible||Time.deltaTime<=0f){if(weaponVisuals)weaponVisuals.HideEffects();if(gloveBeam)gloveBeam.enabled=false;if(gloveLight)gloveLight.enabled=false;return;}
            var input=GameInput.Current;
            if(!input)return;
            float speed=Controller.velocity.magnitude;
            float motion=Controller.isGrounded?Mathf.Clamp01(speed/6.5f):0f;
            viewmodelPhase=Mathf.Repeat(viewmodelPhase+Time.deltaTime*(4f+motion*6f),Mathf.PI*2f);
            float amplitude=input.Aim?.003f:.012f;
            Vector3 offset=new Vector3(Mathf.Sin(viewmodelPhase)*motion*amplitude,Mathf.Cos(viewmodelPhase*2f)*motion*amplitude,0);
            if(input.Aim)offset+=new Vector3(-.12f,.025f,.045f);
            float action=bodyMotion.Rolling?HumanMotionRules.RollTuck(bodyMotion.RollPhase):
                HumanMotionRules.LandingCompression(bodyMotion.RecoveryPhase,bodyMotion.ImpactStrength);
            offset+=new Vector3(0f,-.21f*action,-.10f*action);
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
            if(rifle&&weapons&&weaponVisuals)weaponVisuals.UpdateVisuals();
            float blend=1f-Mathf.Exp(-12f*Time.deltaTime);
            viewmodel.localPosition=Vector3.Lerp(viewmodel.localPosition,offset,blend);
            viewmodel.localRotation=Quaternion.Slerp(viewmodel.localRotation,Quaternion.Euler(-input.Look.y*.35f+action*24f,input.Look.x*.35f,action*7f),blend);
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