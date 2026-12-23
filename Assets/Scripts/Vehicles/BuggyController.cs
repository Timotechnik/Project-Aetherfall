using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using UnityEngine;

namespace Aetherfall.Vehicles
{
    [RequireComponent(typeof(Rigidbody))]
    public class BuggyController : MonoBehaviour
    {
        public float motorForce = 28f;
        public float steerSpeed = 75f;
        public float boostMultiplier = 1.65f;
        public float maxForwardSpeed=27f;
        public float maxReverseSpeed=9f;
        public float enterDistance = 4.5f;
        [Min(0f)] public float maxWinchTension = 3600f;

        private Rigidbody body;
        private Rigidbody winchTarget;
        private static BuggyController activeWinch;
        internal static bool IsAttached(Rigidbody freight) =>
            activeWinch && freight && activeWinch.winchTarget == freight;

        internal static void Detach(Rigidbody freight)
        {
            if (IsAttached(freight)) activeWinch.ReleaseWinch();
        }
        private LineRenderer cable;
        private Material cableMaterial;
        private readonly RaycastHit[] winchHits = new RaycastHit[16];
        private Vector3 Anchor => transform.position + transform.forward * 2.25f - Vector3.up * .25f;
        private PlayerController driver;
        private float lastVehicleYaw;
        private readonly System.Collections.Generic.List<Transform> wheelVisuals=new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.List<Quaternion> wheelRest=new System.Collections.Generic.List<Quaternion>();
        private readonly System.Collections.Generic.List<bool> frontWheel=new System.Collections.Generic.List<bool>();
        private Transform steeringWheel;
        private Quaternion steeringRest;
        private float wheelSpin,visualSteer;
        private readonly System.Collections.Generic.List<Vector3> wheelCenters=new System.Collections.Generic.List<Vector3>();
        private readonly System.Collections.Generic.List<float> suspensionOffsets=new System.Collections.Generic.List<float>();
        private readonly RaycastHit[] suspensionHits=new RaycastHit[12];
        private Light headlight;
        private ParticleSystem dust;
        private Material dustMaterial;
        private readonly System.Collections.Generic.List<Renderer> brakeLamps=new System.Collections.Generic.List<Renderer>();
        private MaterialPropertyBlock lampProperties;
        private float dustBudget;
        private int dustSide;
        private TextMesh speedDisplay;
        private Light boostGlow;
        private int displayedSpeed=-1;
        private Vector3 seatOffset = new Vector3(0f, 0.75f, 0.25f);

        internal bool HasDriver(PlayerController player) => driver==player;
        internal void ParkForBoundaryReturn(Vector3 position)
        {
            var occupant=driver;
            ReturnToWorld(position);
            driver=null;
            if(occupant)
            {
                occupant.IsInVehicle=false;
                occupant.Controller.enabled=true;
            }
        }

        internal void ReturnToWorld(Vector3 position)
        {
            ReleaseWinch();
            body.velocity=Vector3.zero;
            body.angularVelocity=Vector3.zero;
            body.position=position;
            transform.position=position;
            if(driver)driver.ReturnToWorld(transform.TransformPoint(seatOffset));
            Physics.SyncTransforms();
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 850f;
            body.drag = 1.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.centerOfMass = new Vector3(0f, -0.4f, 0f);
        }

        private void Start()
        {
            // Rotate visual-only copies; the original wheel colliders remain stationary.
            var children=new System.Collections.Generic.List<Transform>();
            foreach(Transform child in transform)children.Add(child);
            foreach(var child in children)
            {
                if(child.name!="Rad")continue;
                var pivot=new GameObject("Wheel visual pivot").transform;
                pivot.SetParent(transform,false);pivot.localPosition=child.localPosition;
                foreach(var part in children)
                {
                    if(part.name!="Rad"&&part.name!="Radnabe"&&part.name!="Radbolzen")continue;
                    if(Vector3.Distance(part.localPosition,child.localPosition)>.48f)continue;
                    var source=part.GetComponent<MeshRenderer>();
                    var mesh=part.GetComponent<MeshFilter>();
                    if(!source||!mesh)continue;
                    var copy=new GameObject(part.name+" visual");
                    copy.transform.SetParent(pivot,false);
                    copy.transform.localPosition=part.localPosition-child.localPosition;
                    copy.transform.localRotation=part.localRotation;
                    copy.transform.localScale=part.localScale;
                    copy.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                    var renderer=copy.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials=source.sharedMaterials;
                    var properties=new MaterialPropertyBlock();source.GetPropertyBlock(properties);renderer.SetPropertyBlock(properties);
                    source.enabled=false;
                }
                wheelVisuals.Add(pivot);wheelRest.Add(pivot.localRotation);frontWheel.Add(child.localPosition.z>0f);
                wheelCenters.Add(child.localPosition);suspensionOffsets.Add(0f);
            }
            foreach(var child in children)
                if(child.name=="Rücklicht"&&child.GetComponent<Renderer>())brakeLamps.Add(child.GetComponent<Renderer>());
            lampProperties=new MaterialPropertyBlock();
            var dustShader=Shader.Find("Particles/Standard Unlit");
            if(dustShader)
            {
                var obj=new GameObject("Wheel dust");obj.transform.SetParent(transform,false);
                dust=obj.AddComponent<ParticleSystem>();dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=dust.main;main.loop=false;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startLifetime=.65f;main.startSize=.32f;main.maxParticles=64;main.startColor=new Color(.55f,.48f,.37f,.55f);
                var emission=dust.emission;emission.enabled=false;
                var shape=dust.shape;shape.enabled=false;
                dustMaterial=new Material(dustShader);dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=dustMaterial;
            }
            var instrument=transform.Find("Instrumentenanzeige");
            if(instrument)
            {
                var digits=new GameObject("Speed display");digits.transform.SetParent(transform,false);
                digits.transform.localPosition=instrument.localPosition+Vector3.up*.025f;
                digits.transform.localRotation=Quaternion.Euler(90,0,0);
                speedDisplay=digits.AddComponent<TextMesh>();
                speedDisplay.anchor=TextAnchor.MiddleCenter;speedDisplay.alignment=TextAlignment.Center;
                speedDisplay.fontSize=48;speedDisplay.characterSize=.045f;speedDisplay.color=Color.white;
                speedDisplay.text="0 km/h";
            }
            var boostLamp=new GameObject("Boost exhaust glow");boostLamp.transform.SetParent(transform,false);
            boostLamp.transform.localPosition=new Vector3(0,.1f,-2.35f);
            boostGlow=boostLamp.AddComponent<Light>();boostGlow.type=LightType.Point;boostGlow.color=new Color(.2f,.65f,1f);
            boostGlow.range=2.5f;boostGlow.shadows=LightShadows.None;boostGlow.enabled=false;
            steeringWheel=transform.Find("Lenkrad");
            if(steeringWheel)steeringRest=steeringWheel.localRotation;
            var lamp=new GameObject("Driving headlight");lamp.transform.SetParent(transform,false);
            lamp.transform.localPosition=new Vector3(0,.35f,2.25f);lamp.transform.localRotation=Quaternion.Euler(8,0,0);
            headlight=lamp.AddComponent<Light>();headlight.type=LightType.Spot;headlight.range=24f;headlight.spotAngle=65f;
            headlight.color=new Color(1f,.92f,.72f);headlight.intensity=2f;headlight.shadows=LightShadows.None;headlight.enabled=false;
        }

        private void Update()
        {
            var input = GameInput.Current;
            var player = PlayerController.Instance;
            if (!input || !player || player.currentHealth <= 0f || Time.timeScale == 0f ||
                CampaignConversation.ConsumesInput) return;

            if (input.Interact)
            {
                if (driver) {input.ConsumeInteraction();ExitBuggy();}
                else if (!player.IsInVehicle && !player.IsMotionLocked && player.Controller.enabled && player.Controller.isGrounded && Vector3.ProjectOnPlane(body.velocity,Vector3.up).magnitude <= 3f && Vector3.Distance(player.transform.position, transform.position) <= enterDistance)
                {input.ConsumeInteraction();EnterBuggy(player);}
            }
            if (driver && input.Glove) UseMagnetWinch();
        }

        private void LateUpdate()
        {
            float speed=Vector3.Dot(body.velocity,transform.forward);
            wheelSpin=Mathf.Repeat(wheelSpin+speed/.525f*Mathf.Rad2Deg*Time.deltaTime,360f);
            var input=GameInput.Current;
            visualSteer=Mathf.MoveTowards(visualSteer,driver&&input?input.Move.x*25f:0f,Time.deltaTime*120f);
            for(int i=0;i<wheelVisuals.Count;i++)
            {
                wheelVisuals[i].localRotation=Quaternion.Euler(0,frontWheel[i]?visualSteer:0f,0)*wheelRest[i]*Quaternion.Euler(wheelSpin,0,0);
                Vector3 origin=transform.TransformPoint(wheelCenters[i]+Vector3.up*.4f);
                int hits=Physics.RaycastNonAlloc(origin,-transform.up,suspensionHits,1.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float nearest=float.PositiveInfinity;
                for(int h=0;h<hits;h++)
                    if(suspensionHits[h].collider&&suspensionHits[h].rigidbody!=body)nearest=Mathf.Min(nearest,suspensionHits[h].distance);
                float target=float.IsInfinity(nearest)?-.12f:Mathf.Clamp(.925f-nearest,-.12f,.12f);
                suspensionOffsets[i]=Mathf.Lerp(suspensionOffsets[i],target,1f-Mathf.Exp(-14f*Time.deltaTime));
                wheelVisuals[i].localPosition=wheelCenters[i]+Vector3.up*suspensionOffsets[i];
            }
            if(steeringWheel)steeringWheel.localRotation=steeringRest*Quaternion.Euler(0,visualSteer*2f,0);
            if(headlight)headlight.enabled=driver&&driver.currentHealth>0f;
            float throttle=driver&&input?(input.UsingController?input.Accelerate-input.Brake:input.Move.y):0f;
            int kmh=Mathf.RoundToInt(Vector3.ProjectOnPlane(body.velocity,Vector3.up).magnitude*3.6f);
            if(speedDisplay&&kmh!=displayedSpeed){displayedSpeed=kmh;speedDisplay.text=kmh+" km/h";}
            if(boostGlow)
            {
                bool active=driver&&input&&input.Boost&&throttle>.1f&&!input.Handbrake&&driver.currentHealth>0f;
                boostGlow.intensity=Mathf.MoveTowards(boostGlow.intensity,active?2.2f:0f,Time.deltaTime*12f);
                boostGlow.enabled=boostGlow.intensity>.01f;
            }
            bool braking=driver&&input&&(input.Handbrake||throttle*speed<-.5f);
            foreach(var lamp in brakeLamps)
            {
                lamp.GetPropertyBlock(lampProperties);
                lampProperties.SetColor("_Color",braking?new Color(1f,.28f,.12f):new Color(.75f,.08f,.06f));
                lamp.SetPropertyBlock(lampProperties);
            }
            if(dust&&driver&&Mathf.Abs(speed)>2f&&Time.deltaTime>0f)
            {
                dustBudget+=Time.deltaTime*Mathf.Min(20f,Mathf.Abs(speed)*1.5f);
                if(dustBudget>=1f)
                {
                    int count=Mathf.Min(4,Mathf.FloorToInt(dustBudget));dustBudget-=count;
                    for(int i=0;i<count;i++)
                    {
                        Vector3 origin=transform.TransformPoint(new Vector3((dustSide++&1)==0?-1.2f:1.2f,.1f,-1.4f));
                        int hits=Physics.RaycastNonAlloc(origin,Vector3.down,suspensionHits,1.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                        RaycastHit ground=default;float nearest=float.PositiveInfinity;
                        for(int h=0;h<hits;h++)
                        {
                            var hit=suspensionHits[h];
                            if(!hit.collider||hit.rigidbody==body||hit.collider.transform.IsChildOf(transform)||hit.distance>=nearest)continue;
                            nearest=hit.distance;ground=hit;
                        }
                        if(!ground.collider)continue;
                        var p=new ParticleSystem.EmitParams();p.position=ground.point+Vector3.up*.08f;
                        p.velocity=-transform.forward*Mathf.Sign(speed)*1.2f+Vector3.up*.7f;dust.Emit(p,1);
                    }
                }
            }
            else dustBudget=0f;
            if (cable)
            {
                cable.enabled = driver && winchTarget;
                if (cable.enabled)
                {
                    cable.SetPosition(0, Anchor);
                    cable.SetPosition(1, winchTarget.worldCenterOfMass);
                }
            }
            if (!driver) return;
            float yaw=transform.eulerAngles.y;
            driver.transform.Rotate(0,Mathf.DeltaAngle(lastVehicleYaw,yaw),0,Space.World);
            lastVehicleYaw=yaw;
            driver.transform.position = transform.TransformPoint(seatOffset);
            if (transform.position.y < -15f) driver.TakeDamage(driver.currentHealth);
        }

        private void FixedUpdate()
        {
            var input = GameInput.Current;
            if (!driver || driver.currentHealth<=0f)
            {
                if (winchTarget) ReleaseWinch();
                return;
            }
            if (!input || CampaignConversation.ConsumesInput) return;

            if (winchTarget) PullFreight();
            float throttle = input.UsingController ? input.Accelerate-input.Brake : input.Move.y;
            if(input.Handbrake)throttle=0f;
            float steer = input.Move.x;
            float boost = input.Boost ? boostMultiplier : 1f;
            float speed=Vector3.Dot(body.velocity,transform.forward);
            bool braking=throttle*speed<0f&&Mathf.Abs(speed)>1f;
            float limit=throttle>=0?maxForwardSpeed*boost:maxReverseSpeed;
            bool grounded=Physics.Raycast(body.position+Vector3.up*.2f,Vector3.down,1.8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(!grounded)return;
            if(braking||Mathf.Abs(speed)<limit)
                body.AddForce(transform.forward*(throttle*motorForce*(braking?1.6f:boost)),ForceMode.Acceleration);
            Vector3 lateral=transform.right*Vector3.Dot(body.velocity,transform.right);
            body.AddForce(-lateral*(input.Handbrake?2f:5f),ForceMode.Acceleration);
            if(input.Handbrake)
                body.AddForce(-Vector3.ProjectOnPlane(body.velocity,Vector3.up)*5f,ForceMode.Acceleration);
            if (body.velocity.sqrMagnitude > 0.64f)
            {
                float direction = Vector3.Dot(body.velocity, transform.forward) < 0f ? -1f : 1f;
                body.MoveRotation(body.rotation * Quaternion.Euler(0, steer * steerSpeed * direction * Time.fixedDeltaTime, 0));
            }
        }

        private void EnterBuggy(PlayerController player)
        {
            player.GetComponent<KineticGlove>()?.ReleaseObject(false);
            driver = player;
            player.IsInVehicle = true;
            player.Controller.enabled = false;
            player.transform.rotation = transform.rotation;
            lastVehicleYaw=transform.eulerAngles.y;
            GameManager.Instance.ShowStoryBanner(GameInput.Current.UsingController?"Buggy: R2 Gas · L2 Bremse/Rückwärts · X Handbremse · L3 Boost · R1 Winde · Dreieck Aussteigen":"Buggy: Bewegen zum Fahren, Sprint für Boost, Handschuh für die Winde, Aktion zum Aussteigen.", 6f);
        }

        private void ExitBuggy()
        {
            if(Vector3.ProjectOnPlane(body.velocity,Vector3.up).magnitude>3f)
            {GameManager.Instance.ShowStoryBanner("Zum Aussteigen zuerst bremsen.",2f);return;}
            Vector3 exit=Vector3.zero;
            bool found=false;
            for(int i=0;i<16;i++)
            {
                float angle=(i%8)*45f+90f;
                Vector3 candidate=transform.position+Quaternion.Euler(0,angle,0)*transform.forward*(i<8?3f:4.5f);
                if(!Physics.Raycast(candidate+Vector3.up*2f,Vector3.down,out var ground,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(ground.rigidbody||ground.normal.y<.75f)continue;
                float radius=driver.Controller.radius;
                float height=Mathf.Max(driver.Controller.height,2f*radius);
                candidate.y=ground.point.y+height*.5f-driver.Controller.center.y+.08f;
                Vector3 center=candidate+driver.Controller.center;
                float half=height*.5f-radius;
                if(Physics.CheckCapsule(center-Vector3.up*half,center+Vector3.up*half,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                exit=candidate;found=true;break;
            }
            if(!found)
            {
                GameManager.Instance.ShowStoryBanner("Kein freier Ausstieg. Fahre ein Stück weiter.",3f);
                return;
            }
            driver.transform.position = exit;
            driver.Controller.enabled = true;
            driver.IsInVehicle = false;
            ReleaseWinch();
            driver = null;
            GameManager.Instance.SaveProgress();
        }

        private void OnDestroy()
        {
            if(dustMaterial)Destroy(dustMaterial);
            if(cableMaterial)Destroy(cableMaterial);
        }

        private void OnDisable() => ReleaseWinch();

        private void ReleaseWinch()
        {
            if (activeWinch == this) activeWinch = null;
            winchTarget = null;
            if (cable) cable.enabled = false;
        }

        private Rigidbody FirstBody(Vector3 origin, Vector3 direction, float distance)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, winchHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == winchHits.Length) return null;
            float nearest = float.PositiveInfinity;
            Rigidbody result = null;
            for (int i = 0; i < count; i++)
            {
                var hit = winchHits[i];
                if (hit.rigidbody == body || hit.distance >= nearest) continue;
                nearest = hit.distance;
                result = hit.rigidbody; // A static wall masks anything behind it.
            }
            return result;
        }

        private void UseMagnetWinch()
        {
            if (winchTarget) { ReleaseWinch(); return; }
            Vector3 origin = transform.position - Vector3.up * .25f;
            for (int i = 0; i < 3; i++)
            {
                var candidate = FirstBody(origin + Vector3.up * (i * .35f), transform.forward, 20f);
                if (!candidate || candidate.isKinematic || candidate.mass > 150f ||
                    candidate.GetComponent<Aetherfall.AI.BossProjectile>()) continue;
                if (activeWinch) activeWinch.ReleaseWinch();
                activeWinch = this;
                winchTarget = candidate;
                break;
            }
            if (!winchTarget)
            {
                GameManager.Instance.ShowStoryBanner("Keine freie Fracht vor dem Buggy in 20 m Reichweite.", 2f);
                return;
            }
            if (!cable)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader) return;
                cableMaterial = new Material(shader);
                var obj = new GameObject("Magnetwinde");
                obj.transform.SetParent(transform, false);
                cable = obj.AddComponent<LineRenderer>();
                cable.sharedMaterial = cableMaterial;
                cable.useWorldSpace = true;
                cable.positionCount = 2;
                cable.startWidth = cable.endWidth = .045f;
                cable.startColor = cable.endColor = new Color(.15f,.85f,1f);
                cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cable.receiveShadows = false;
            }
        }

        private void PullFreight()
        {
            Vector3 delta = winchTarget.worldCenterOfMass - Anchor;
            float length = delta.magnitude;
            if (winchTarget.isKinematic || length > 20f || length < 1.2f ||
                Vector3.Dot(delta, transform.forward) <= 0f ||
                FirstBody(Anchor, delta / length, length + .05f) != winchTarget)
            {
                ReleaseWinch();
                return;
            }
            Vector3 direction = -delta / length;
            float speed = Vector3.Dot(winchTarget.velocity - body.velocity, direction);
            float targetSpeed = Mathf.Clamp((length - 1f) * 2.5f, 0f, 6f);
            float acceleration = Mathf.Clamp((targetSpeed - speed) * 6f, -24f, 24f);
            // A cable can pull but cannot push. Apply equal and opposite forces.
            float tension = Mathf.Clamp(acceleration * winchTarget.mass, 0f, maxWinchTension);
            Vector3 force = direction * tension;
            winchTarget.AddForce(force, ForceMode.Force);
            body.AddForceAtPosition(-force, Anchor, ForceMode.Force);
        }
    }
}
