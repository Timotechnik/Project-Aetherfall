using Aetherfall.Audio;
using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.AI
{
    public class BossMonolithCore : MonoBehaviour
    {
        public float maxHealth = 3500f;
        public float currentHealth = 3500f;
        public int currentPhase = 1;

        private const float ArenaRadius = 55f;
        private const float WarningSeconds = 1.2f;
        private Vector3 lockedDirection;
        private LineRenderer aimLine;
        private int remainingShields;
        internal bool Fighting => encountered && !defeated && isActiveAndEnabled && player &&
            player.currentHealth > 0f && CampaignDirector.Instance && CampaignDirector.Instance.BossActive &&
            (player.transform.position - transform.position).sqrMagnitude <= ArenaRadius * ArenaRadius;
        public string Status => defeated ? "Besiegt" : !Fighting ? "Bereit" : warning
            ? $"Phase {currentPhase}/3 · Ausweichen! {warningTimer:0.0} s"
            : remainingShields > 0 ? $"Schildgeneratoren {remainingShields}/3"
            : $"Phase {currentPhase}/3 · Kern {currentHealth:0}/{maxHealth:0}";
        private float attackTimer;
        private float telegraphUntil;
        private float warningTimer;
        private bool warning;
        private readonly System.Collections.Generic.List<GameObject> encounterObjects=new System.Collections.Generic.List<GameObject>();
        private bool encountered;
        private bool defeated;
        private bool completionReported;
        private float initialGravity;
        private int encounterVariant;
        private Vector3 baseScale;
        private PlayerController player;
        private EnemyCollisionProbe sightProbe;
        private LineRenderer shieldRing,warningRing;
        private Material ringMaterial;
        private Light phaseLight;

        private Transform[] armorSegments;
        private Renderer[] armorRenderers;
        private Vector3[] armorRest;
        private float armorOpening;
        private Renderer[] resonancePanels;
        private void Start()
        {
            sightProbe=new EnemyCollisionProbe(transform);
            // Derive the decorative shell from the existing collider bounds.
            var hitbox=GetComponent<Collider>();
            if(!hitbox)return;
            float radius=Mathf.Max(hitbox.bounds.extents.x,hitbox.bounds.extents.z);
            if(radius<.1f)return;
            var shell=new GameObject("Archon segmented shell").transform;
            shell.SetParent(transform,false);
            armorSegments=new Transform[6];
            armorRenderers=new Renderer[6];armorRest=new Vector3[6];resonancePanels=new Renderer[6];
            for(int i=0;i<armorSegments.Length;i++)
            {
                float angle=i*Mathf.PI/3f;
                Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var part=WorldGenerator.Primitive(PrimitiveType.Cube,"Archon armor segment",transform.position+radial*radius*1.08f,
                    new Vector3(radius*.18f,radius*.85f,radius*.35f),new Color(.19f,.23f,.29f));
                part.transform.rotation=Quaternion.LookRotation(radial);
                part.transform.SetParent(shell,true);
                part.GetComponent<Collider>().enabled=false;
                WorldVisuals.ApplySurface(part.GetComponent<Renderer>(),WorldVisuals.Surface.Metal);
                armorSegments[i]=part.transform;
                armorRest[i]=part.transform.localPosition;
                armorRenderers[i]=part.GetComponent<Renderer>();
                var panel=WorldGenerator.Primitive(PrimitiveType.Cube,"Archon resonance panel",part.transform.position+radial*radius*.19f,
                    new Vector3(radius*.11f,radius*.57f,radius*.045f),new Color(.15f,.8f,1f));
                panel.transform.rotation=part.transform.rotation;
                panel.transform.SetParent(part.transform,true);
                panel.GetComponent<Collider>().enabled=false;
                resonancePanels[i]=panel.GetComponent<Renderer>();
            }
        }

        private LineRenderer CreateRing(string label)
        {
            var obj=new GameObject(label);obj.transform.SetParent(transform,false);
            var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=ringMaterial;
            line.useWorldSpace=true;line.loop=true;line.positionCount=48;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;line.enabled=false;
            return line;
        }

        private void LateUpdate()
        {
            if(!Fighting)
            {
                if(aimLine)aimLine.enabled=false;if(shieldRing)shieldRing.enabled=false;if(warningRing)warningRing.enabled=false;if(phaseLight)phaseLight.enabled=false;return;
            }
            if(!phaseLight)
            {
                var obj=new GameObject("Archon phase light");obj.transform.SetParent(transform,false);
                phaseLight=obj.AddComponent<Light>();phaseLight.type=LightType.Point;phaseLight.range=12f;phaseLight.shadows=LightShadows.None;
            }
            Color phase=currentPhase==1?new Color(.15f,.8f,1f):currentPhase==2?new Color(1f,.45f,.12f):new Color(.85f,.12f,1f);
            armorOpening=Mathf.MoveTowards(armorOpening,warning?1f:remainingShields>0?0f:.35f,Time.deltaTime*2f);
            if(armorSegments!=null)for(int i=0;i<armorSegments.Length;i++)
            {
                if(!armorSegments[i])continue;
                armorSegments[i].localPosition=armorRest[i]*(1f+armorOpening*.12f);
                WorldVisuals.SetColor(armorRenderers[i],Color.Lerp(new Color(.19f,.23f,.29f),phase,warning?.55f:.18f));
                WorldVisuals.SetColor(resonancePanels[i],Color.Lerp(phase*.45f,phase,.65f+.35f*Mathf.Sin(Time.time*4f+i)));
            }
            phaseLight.enabled=true;phaseLight.color=phase;phaseLight.intensity=warning?2.5f:1f;
            if(!ringMaterial)
            {
                var shader=Shader.Find("Sprites/Default");if(!shader)return;
                ringMaterial=new Material(shader);shieldRing=CreateRing("Shield status ring");warningRing=CreateRing("Shockwave warning ring");
                aimLine=CreateRing("Locked gravity shot");
                aimLine.loop=false;
                aimLine.positionCount=2;
                aimLine.startWidth=.12f;
                aimLine.endWidth=.035f;
                aimLine.startColor=aimLine.endColor=new Color(1f,.32f,.08f);
            }
            shieldRing.enabled=remainingShields>0;warningRing.enabled=warning;
            if(shieldRing.enabled)DrawRing(shieldRing,5.4f,0f,new Color(.1f,.8f,1f,.8f),.08f);
            aimLine.enabled=warning;
            if(warning)
            {
                aimLine.SetPosition(0,transform.position+lockedDirection*4f);
                aimLine.SetPosition(1,transform.position+lockedDirection*ArenaRadius);
            }
            if(warningRing.enabled)DrawRing(warningRing,Mathf.Lerp(6.5f,4.9f,1f-Mathf.Clamp01(warningTimer/WarningSeconds)),.6f,phase,.16f);
        }

        private void DrawRing(LineRenderer line,float radius,float height,Color color,float width)
        {
            line.startColor=line.endColor=color;line.startWidth=line.endWidth=width;
            for(int i=0;i<48;i++)
            {
                float angle=i*Mathf.PI*2f/48f;
                line.SetPosition(i,transform.position+new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius));
            }
        }

        private void OnDestroy(){if(ringMaterial)Destroy(ringMaterial);}

        private void Update()
        {
            player = PlayerController.Instance;
            if(defeated||!player||Time.timeScale==0f)return;
            if(!CampaignDirector.Instance||!CampaignDirector.Instance.BossActive)
            {if(encountered)ResetEncounter();return;}
            if(player.currentHealth<=0f){if(encountered)ResetEncounter();return;}
            if ((player.transform.position - transform.position).sqrMagnitude > ArenaRadius * ArenaRadius) {if(encountered)ResetEncounter();return;}
            if (!encountered) BeginEncounter();

            transform.Rotate(Vector3.up, 25f * currentPhase * Time.deltaTime);
            if(warning)
            {
                warningTimer=Mathf.Max(0f,telegraphUntil-Time.time);
                transform.localScale=baseScale*(1f+.04f*Mathf.Sin(Time.time*14f));
                if(Time.time<telegraphUntil)return;
                warning=false;
                warningTimer=0f;
                transform.localScale=baseScale;
                if(HasLineOfSight(player.transform.position))FireGravityShockwave();
                return;
            }
            attackTimer += Time.deltaTime;
            float interval=Mathf.Max(1.2f,3.5f-currentPhase*.7f)+(encounterVariant==1?.35f:0f);
            if(attackTimer<interval)return;
            attackTimer = 0f;
            if(!HasLineOfSight(player.transform.position))return;
            warning=true;
            warningTimer=WarningSeconds;
            telegraphUntil=Time.time+WarningSeconds;
            lockedDirection=(player.transform.position-transform.position).normalized;
        }

        private void BeginEncounter()
        {
            encountered = true;
            baseScale=transform.localScale;
            encounterVariant=Mathf.Abs(Mathf.RoundToInt(transform.position.x+transform.position.z))%3;
            initialGravity = player.gravity;
            ProceduralAudioManager.Instance?.PlayBossAlert();
            Vector3[][] formations =
            {
                new[] { new Vector3(-9,0,0), new Vector3(6,0,-8), new Vector3(-5,0,8) },
                new[] { new Vector3(8,0,4), new Vector3(-7,0,-7), new Vector3(0,0,10) },
                new[] { new Vector3(-10,0,5), new Vector3(9,0,-5), new Vector3(0,0,-11) }
            };
            Vector3[] offsets=formations[encounterVariant];
            remainingShields = offsets.Length;
            foreach (Vector3 offset in offsets)
            {
                Vector3 position = transform.position + offset;
                position.y = 1.5f;
                var generator = WorldGenerator.Primitive(PrimitiveType.Cube, "Schildgenerator", position,
                    new Vector3(1.5f, 2f, 1.5f), new Color(0.1f, 0.75f, 0.95f));
                generator.transform.SetParent(transform.parent, true);
                for(int side=-1;side<=1;side+=2)
                {
                    var rail=WorldGenerator.Primitive(PrimitiveType.Cube,"Generator armor",position+new Vector3(side*.85f,0,0),new Vector3(.22f,2.4f,1.3f),new Color(.22f,.28f,.33f));
                    rail.transform.SetParent(generator.transform,true);rail.GetComponent<Collider>().enabled=false;
                }
                var crystal=WorldGenerator.Primitive(PrimitiveType.Cube,"Generator resonance crystal",position+Vector3.up*1.65f,new Vector3(.65f,1.15f,.65f),new Color(.1f,.85f,1f));
                crystal.GetComponent<MeshFilter>().sharedMesh=WorldGenerator.CrystalMesh();
                crystal.transform.SetParent(generator.transform,true);crystal.GetComponent<Collider>().enabled=false;
                var shield=generator.AddComponent<BossShieldGenerator>();shield.boss=this;shield.visualCrystal=crystal.transform;
                encounterObjects.Add(generator);
            }
            GameManager.Instance.ShowStoryBanner("Der Archon ist abgeschirmt. Zerstöre die drei Schildgeneratoren.", 8f);
        }

        internal void RemoveShield()
        {
            if(!encountered||defeated||remainingShields<=0)return;
            remainingShields--;
            if (remainingShields == 0) GameManager.Instance.ShowStoryBanner("Schild deaktiviert. Archon-Kern verwundbar.", 5f);
        }

        public void TakeDamage(float amount)
        {
            if (!Fighting || Time.timeScale == 0f || remainingShields > 0 ||
                amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            currentHealth = Mathf.Max(0f, currentHealth - amount);
            if (currentHealth <= 0f)
            {
                defeated = true;
                if (player) player.gravity = initialGravity;
                ClearEncounterObjects();
                BossDestructionVisual.Spawn(transform.position,5f,new Color(.85f,.25f,1f));
                if (!completionReported)
                {
                    completionReported = true;
                    if(CampaignDirector.Instance)CampaignDirector.Instance.ReportBossDefeated();
                }
                Destroy(gameObject);
                return;
            }

            if (currentPhase == 1 && currentHealth < maxHealth * 0.66f)
            {
                currentPhase = 2;
                SpawnSupportDrones(3);
                GameManager.Instance.ShowStoryBanner("Phase 2. Der Archon ruft Wächter.", 5f);
            }
            if (currentPhase == 2 && currentHealth < maxHealth * 0.33f)
            {
                currentPhase = 3;
                if (player) player.gravity = -4.2f;
                SpawnSupportDrones(5);
                GameManager.Instance.ShowStoryBanner("Phase 3. Die Schwerkraft bricht ein.", 5f);
            }
        }

        private void FireGravityShockwave()
        {
            Vector3 direction = lockedDirection;
            if (direction.sqrMagnitude < .99f || !player || !HasLineOfSight(player.transform.position)) return;
            // Do not spawn on the far side of cover between core and muzzle.
            Vector3 start = transform.position + direction * 4.9f;
            if (Physics.CheckSphere(start, .6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                Physics.Raycast(transform.position, direction, 4.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            var orb = WorldGenerator.Primitive(PrimitiveType.Sphere, "Gravitationswelle",
                start, Vector3.one * 1.2f, new Color(0.85f, 0.1f, 0.95f));
            orb.transform.SetParent(transform.parent, true);
            var body = orb.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.velocity = direction * (22f + currentPhase * 6f);
            var projectile=orb.AddComponent<BossProjectile>();
            projectile.owner=this;
            projectile.phase=currentPhase;
            projectile.damage = 14f + currentPhase * 5f;
            projectile.InitializeVisual();
            encounterObjects.RemoveAll(item=>!item);
            encounterObjects.Add(orb);
            Destroy(orb, 5f);
        }

        private bool HasLineOfSight(Vector3 target)
        {
            if(!player||sightProbe==null)return false;
            return sightProbe.ClearSight(transform.position+Vector3.up*2f,
                target+Vector3.up*.4f,player.transform);
        }

        private void SpawnSupportDrones(int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                Vector3 position = transform.position + new Vector3(Mathf.Cos(angle) * 12f, 0f, Mathf.Sin(angle) * 12f);
                position.y = 1.5f;
                var drone=WorldGenerator.CreateEnemy(position,false);
                drone.transform.SetParent(transform.parent,true);
                encounterObjects.Add(drone.gameObject);
            }
        }

        private void ClearEncounterObjects()
        {
            foreach(var item in encounterObjects)if(item){item.SetActive(false);Destroy(item);}
            encounterObjects.Clear();
        }

        private void ResetEncounter()
        {
            if(player)player.gravity=initialGravity;
            ClearEncounterObjects();
            encountered=false;
            warning=false;
            warningTimer=0f;
            telegraphUntil=0f;
            transform.localScale=baseScale;
            attackTimer=0f;
            remainingShields=0;
            currentHealth=maxHealth;
            currentPhase=1;
            armorOpening=0f;
            if(armorSegments!=null)for(int i=0;i<armorSegments.Length;i++)if(armorSegments[i])armorSegments[i].localPosition=armorRest[i];
        }

        private void OnDisable()
        {
            if (encountered && !defeated) ResetEncounter();
            if (aimLine) aimLine.enabled=false;
            if (shieldRing) shieldRing.enabled=false;
            if (warningRing) warningRing.enabled=false;
            if (phaseLight) phaseLight.enabled=false;
        }
    }

    public class BossShieldGenerator : MonoBehaviour
    {
        public BossMonolithCore boss;
        private float health = 100f;
        internal Transform visualCrystal;
        private void Update()
        {
            if(!visualCrystal)return;
            visualCrystal.Rotate(Vector3.up,90f*Time.deltaTime,Space.World);
            visualCrystal.localPosition=new Vector3(0,.825f+Mathf.Sin(Time.time*3f)*.07f,0);
        }

        public void TakeDamage(float amount)
        {
            if (!boss || !boss.Fighting || Time.timeScale == 0f || health <= 0f ||
                amount<=0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            health -= amount;
            if(visualCrystal)
            {
                var renderer=visualCrystal.GetComponent<Renderer>();
                WorldVisuals.SetColor(renderer,Color.Lerp(new Color(1f,.22f,.08f),new Color(.1f,.85f,1f),Mathf.Clamp01(health/100f)));
            }
            if (health > 0f) return;
            BossDestructionVisual.Spawn(transform.position,1.8f,new Color(.15f,.85f,1f));
            if (boss) boss.RemoveShield();
            Destroy(gameObject);
        }
    }

    public class BossProjectile : MonoBehaviour
    {
        internal BossMonolithCore owner;
        private bool consumed;
        internal int phase;
        public float damage=20f;
        private Material trailMaterial;
        internal void InitializeVisual()
        {
            Color tint=phase==1?new Color(.2f,.8f,1f):phase==2?new Color(1f,.45f,.12f):new Color(.85f,.12f,1f);
            WorldVisuals.SetColor(GetComponent<Renderer>(),tint);
            var shader=Shader.Find("Sprites/Default");
            if(shader)
            {
                trailMaterial=new Material(shader);
                var trail=gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial=trailMaterial;trail.time=.22f;trail.minVertexDistance=.3f;
                trail.startWidth=.65f;trail.endWidth=.025f;
                trail.startColor=tint;trail.endColor=new Color(tint.r,tint.g,tint.b,0f);
                trail.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;trail.receiveShadows=false;
            }
        }
        private void OnDestroy(){if(trailMaterial)Destroy(trailMaterial);}

        private void OnCollisionEnter(Collision collision)
        {
            if (consumed) return;
            consumed = true;
            var player = collision.collider.GetComponentInParent<PlayerController>();
            if (player && owner && owner.Fighting && damage > 0f &&
                !float.IsNaN(damage) && !float.IsInfinity(damage)) player.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
    internal sealed class BossDestructionVisual : MonoBehaviour
    {
        private Material material;
        internal static void Spawn(Vector3 position,float radius,Color tint)
        {
            var shader=Shader.Find("Particles/Standard Unlit");if(!shader)return;
            var obj=new GameObject("Resonance destruction burst");obj.transform.position=position;
            var cleanup=obj.AddComponent<BossDestructionVisual>();cleanup.material=new Material(shader);
            var particles=obj.AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.loop=false;main.playOnAwake=false;main.duration=.2f;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.35f,.85f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(radius, radius*2f);
            main.startSize=new ParticleSystem.MinMaxCurve(.12f,.35f);
            main.startColor=tint;main.maxParticles=48;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=radius*.15f;
            var emission=particles.emission;emission.enabled=false;
            var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=cleanup.material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            particles.Play();particles.Emit(radius>3f?48:20);
            Destroy(obj,1.2f);
        }
        private void OnDestroy(){if(material)Destroy(material);}
    }
}