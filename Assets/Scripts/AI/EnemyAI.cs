using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.AI
{
    public class EnemyAI : MonoBehaviour
    {
        public enum EnemyArchetype { SynthetischerWaechter, ResonanzMutant }
        private enum CombatState { Patrol, Investigate, Approach, SeekCover, Telegraph, Exposed, Retreat }

        public EnemyArchetype archetype;
        public float health = 90f;
        public float detectionRange = 35f;
        [Range(0f,360f)] public float viewAngle=110f;
        public float attackRange = 18f;
        public float moveSpeed = 4.2f;
        public float attackDamage = 12f;
        public float attackCooldown = 1.4f;

        private EnemyCombatProfile profile;
        private CombatState state;
        private float maxHealth;
        private float nextAttack;
        private float nextThink;
        private Vector3 home;
        private Vector3 destination;
        private Vector3 lastKnownPlayer;
        private Vector3 coverPoint;
        private float stateUntil, telegraphUntil, lastDamageTime=float.NegativeInfinity, rememberUntil, nextSight, nextCoverSearch;
        private bool sees, windingUp, retreatTriggered;
        private float turnBias=1f;
        private EnemyCollisionProbe collisionProbe;
        private float navigationRadius=.5f, navigationHeight=2f;

        private Transform[] limbs;
        private Quaternion[] restingRotations;
        private Vector3 previousPosition;
        private float gaitPhase;
        private Vector3[] restingPositions;
        private Renderer[] damageRenderers;
        private Color[] restingColors;
        private MaterialPropertyBlock visualProperties;
        private float lastDamage=float.NegativeInfinity;
        private float lastAttackVisual=float.NegativeInfinity;
        private float previousFlash;
        private int previousVisualState = -1;
        private LineRenderer attackTrace;
        private Material attackMaterial;
        private float traceUntil;

        private void LateUpdate()
        {
            if (limbs == null)
            {
                var parts = new System.Collections.Generic.List<Transform>();
                foreach (Transform child in transform)
                    if (child.name == "Arm" || child.name == "Bein" || child.name == "Fuß" || child.name=="Hand" || child.name=="Kniegelenk" || child.name=="Schienbeinpanzer" || child.name=="Unterarmplatte" || child.name=="Unterarmwaffe" || child.name=="Unterarmwuchs" || child.name=="Fußpanzer")
                        parts.Add(child);
                limbs = parts.ToArray();
                restingRotations = new Quaternion[limbs.Length];
                for (int i = 0; i < limbs.Length; i++)
                    restingRotations[i] = limbs[i].localRotation;
                restingPositions=new Vector3[limbs.Length];
                for(int i=0;i<limbs.Length;i++)restingPositions[i]=limbs[i].localPosition;
                damageRenderers=GetComponentsInChildren<Renderer>();restingColors=new Color[damageRenderers.Length];
                visualProperties=new MaterialPropertyBlock();
                for(int i=0;i<damageRenderers.Length;i++)
                {
                    damageRenderers[i].GetPropertyBlock(visualProperties);
                    restingColors[i]=visualProperties.HasColor(Shader.PropertyToID("_Color"))?visualProperties.GetColor("_Color"):Color.white;
                }
                previousPosition = transform.position;
            }
            var player=PlayerController.Instance;
            if(attackTrace&&Time.time>=traceUntil)attackTrace.enabled=false;
            if(!player||(player.transform.position-transform.position).sqrMagnitude>180f*180f)
            {previousPosition=transform.position;return;}
            if (Time.deltaTime <= 0f) return;
            Vector3 displacement = transform.position - previousPosition;
            previousPosition = transform.position;
            displacement.y = 0f;
            float speed = displacement.magnitude / Time.deltaTime;
            gaitPhase = Mathf.Repeat(gaitPhase + displacement.magnitude * 5f, Mathf.PI * 2f);
            float amplitude = Mathf.Clamp01(speed / 2f) * (archetype==EnemyArchetype.ResonanzMutant?30f:19f);
            UpdateDamageVisual();
            if(attackTrace&&Time.time>=traceUntil)attackTrace.enabled=false;
            for (int i = 0; i < limbs.Length; i++)
            {
                var limb = limbs[i];
                if (!limb) continue;
                float side = limb.localPosition.x < 0f ? -1f : 1f;
                bool arm=limb.name=="Arm"||limb.name=="Hand"||limb.name.StartsWith("Unterarm");
                float phase=arm?-side:side;
                float strike=Mathf.Clamp01(1f-(Time.time-lastAttackVisual)/.24f);
                float swing=Mathf.Sin(gaitPhase)*amplitude*phase;
                Quaternion target = restingRotations[i] *
                    Quaternion.Euler(arm?(windingUp?-55f:strike*65f+swing):swing,0f,0f);
                float lift=!arm&&(limb.name=="Fuß"||limb.name=="Fußpanzer")?Mathf.Max(0f,Mathf.Sin(gaitPhase)*phase)*amplitude*.003f:0f;
                limb.localPosition=restingPositions[i]+Vector3.forward*(Mathf.Sin(gaitPhase)*phase*amplitude*.002f)+Vector3.up*lift;
                limb.localRotation = Quaternion.Slerp(limb.localRotation, target,
                    1f - Mathf.Exp(-14f * Time.deltaTime));
            }
        }

        private void UpdateDamageVisual()
        {
            if(damageRenderers==null)return;
            float flash=Mathf.Clamp01(1f-(Time.time-lastDamage)/.18f);
            bool pulsing=state==CombatState.Telegraph;
            if(flash==0f&&previousFlash==0f&&!pulsing&&previousVisualState==(int)state)return;
            previousFlash=flash;
            for(int i=0;i<damageRenderers.Length;i++)
            {
                var renderer=damageRenderers[i];if(!renderer||!renderer.enabled)continue;
                renderer.GetPropertyBlock(visualProperties);
                Color stateColor=restingColors[i];
                if(state==CombatState.Telegraph&&profile!=null)
                    stateColor=Color.Lerp(stateColor,profile.Accent,.55f+.45f*Mathf.Sin(Time.time*14f));
                else if(state==CombatState.Exposed)
                    stateColor=Color.Lerp(stateColor,Color.yellow,.7f);
                else if(state==CombatState.Retreat)
                    stateColor=Color.Lerp(stateColor,Color.gray,.45f);
                visualProperties.SetColor("_Color",Color.Lerp(stateColor,new Color(1f,.32f,.22f),flash*.75f));
                renderer.SetPropertyBlock(visualProperties);
            }
            previousVisualState=(int)state;
        }

        private void Start()
        {
            home = destination = lastKnownPlayer = transform.position;
            collisionProbe = new EnemyCollisionProbe(transform);
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule)
            {
                Vector3 scale = transform.lossyScale;
                navigationRadius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                navigationHeight = capsule.height * Mathf.Abs(scale.y);
            }
            if (!GetComponent<TransientCheckpointSurface>())
                gameObject.AddComponent<TransientCheckpointSurface>();
            if (archetype == EnemyArchetype.ResonanzMutant)
            {
                attackRange = 2.6f;
                moveSpeed = 6.8f;
                attackDamage = 20f;
                health = 70f;
            }
            profile=EnemyCombatProfiles.For(transform.position);
            bool melee=archetype==EnemyArchetype.ResonanzMutant||profile.PrefersMelee;
            float difficulty=1f+(profile.Difficulty-1)*.08f;
            health*=difficulty;
            maxHealth=health;
            detectionRange=profile.DetectionRange;
            attackRange=melee?Mathf.Min(profile.PreferredRange,3.2f):Mathf.Max(profile.PreferredRange,10f);
            moveSpeed*=melee?1.35f:1f;
            attackDamage*=difficulty;
            attackCooldown=Mathf.Max(.7f,attackCooldown-(profile.Difficulty-1)*.08f);
            Enter(CombatState.Patrol);
        }

        private void Update()
        {
            var player = PlayerController.Instance;
            if (!player || player.currentHealth <= 0f || Time.timeScale == 0f || health <= 0f) return;

            Vector3 target = player.transform.position;
            float distance = Vector3.Distance(target, transform.position);
            if(distance>180f)
            {
                sees=false;
                if(state==CombatState.Telegraph)Enter(CombatState.Patrol);
                return;
            }
            if(Time.time>=nextSight)
            {
                nextSight=Time.time+.12f;
                Vector3 bearing=Vector3.ProjectOnPlane(target-transform.position,Vector3.up);
                bool alerted=state!=CombatState.Patrol&&Time.time<rememberUntil;
                bool inView=bearing.sqrMagnitude<.01f||Vector3.Angle(transform.forward,bearing)<=viewAngle*.5f;
                sees=distance<=detectionRange&&(inView||alerted||distance<2f)&&HasLineOfSight(target);
            }
            if(sees){lastKnownPlayer=target;rememberUntil=Time.time+5f;}
            else if(state==CombatState.Patrol&&player.Controller&&player.Controller.isGrounded)
            {
                Vector3 velocity=player.Controller.velocity;
                velocity.y=0f;
                float speed=velocity.magnitude;
                float audibleRange=speed>7f?15f:speed>2f?6f:0f;
                if(audibleRange>0f&&distance<=audibleRange)
                {
                    lastKnownPlayer=target;
                    rememberUntil=Time.time+4f;
                    Enter(CombatState.Investigate);
                }
            }

            if(!retreatTriggered&&health<=maxHealth*profile.RetreatHealthFraction)
            {
                retreatTriggered=true;
                Enter(CombatState.Retreat);
                stateUntil=Time.time+3.5f;
            }

            if(state==CombatState.Telegraph)
            {
                UpdateTelegraph(player,target,distance);
                return;
            }

            if(state==CombatState.Exposed)
            {
                if(Time.time<stateUntil)return;
                Enter(sees?CombatState.Approach:CombatState.Investigate);
            }

            if(state==CombatState.Retreat)
            {
                UpdateRetreat(target);
                return;
            }

            if(state==CombatState.SeekCover)
            {
                UpdateCover();
                return;
            }

            if(state==CombatState.Approach)
            {
                UpdateApproach(player,target,distance);
                return;
            }

            if(state==CombatState.Investigate)
            {
                if(sees)Enter(CombatState.Approach);
                else UpdateInvestigation();
                return;
            }

            if(sees){Enter(CombatState.Approach);return;}
            UpdatePatrol();
        }

        private void Enter(CombatState next)
        {
            state=next;
            windingUp=next==CombatState.Telegraph;
        }

        private void UpdateTelegraph(PlayerController player,Vector3 target,float distance)
        {
            if (Time.time < telegraphUntil) return;
            windingUp=false;
            bool hit=distance<=attackRange&&HasLineOfSight(target);
            if(hit)
            {
                lastAttackVisual=Time.time;
                if(archetype==EnemyArchetype.SynthetischerWaechter)
                    ShowAttackTrace(target+Vector3.up*.4f);
                player.TakeDamage(attackDamage);
                Enter(CombatState.Exposed);
                stateUntil=Time.time+profile.ExposureSeconds;
            }
            else Enter(sees?CombatState.Approach:CombatState.Investigate);
            nextAttack=Time.time+attackCooldown;
        }

        private void UpdateApproach(PlayerController player,Vector3 target,float distance)
        {
            if(!sees)
            {
                Enter(CombatState.Investigate);
                return;
            }
            if(Time.time-lastDamageTime<1.1f&&Time.time>=nextCoverSearch)
            {
                nextCoverSearch=Time.time+.45f;
                if(FindCover(target))
                {
                    Enter(CombatState.SeekCover);
                    stateUntil=Time.time+profile.ExposureSeconds+1f;
                    return;
                }
            }
            Vector3 advance=target-transform.position;
            advance.y=0f;
            if(advance.sqrMagnitude>.05f)transform.rotation=Quaternion.LookRotation(advance);
            if(distance>attackRange)
            {
                MoveTowards(target);
                return;
            }
            if(archetype==EnemyArchetype.SynthetischerWaechter&&!profile.PrefersMelee&&distance<attackRange*.8f)
                MoveTowards(transform.position+transform.right*Mathf.Sin(Time.time+home.x)*2.5f);
            if(Time.time>=nextAttack)
            {
                Enter(CombatState.Telegraph);
                telegraphUntil=Time.time+profile.TelegraphSeconds;
            }
        }

        private void UpdateCover()
        {
            if(!CampaignTerrain.IsInside(coverPoint))
            {
                Enter(sees?CombatState.Approach:CombatState.Investigate);
                return;
            }
            if(Time.time>=stateUntil)
            {
                Enter(sees?CombatState.Approach:CombatState.Investigate);
                return;
            }
            if(Vector3.Distance(transform.position,coverPoint)>.75f)
            {
                MoveTowards(coverPoint);
            }
        }

        private void UpdateInvestigation()
        {
            if(Time.time<rememberUntil&&(lastKnownPlayer-transform.position).sqrMagnitude>2f)
            {
                MoveTowards(lastKnownPlayer);
                return;
            }
            Enter(CombatState.Patrol);
        }

        private void UpdateRetreat(Vector3 target)
        {
            if(Time.time>=stateUntil)
            {
                Enter(CombatState.Patrol);
                return;
            }
            Vector3 away=transform.position-target;
            away.y=0f;
            if(away.sqrMagnitude<.01f)away=-transform.forward;
            MoveTowards(transform.position+away.normalized*profile.CoverSearchRadius);
        }

        private void UpdatePatrol()
        {
            if(Time.time-WeaponSystem.LastShotTime<3f&&
                (WeaponSystem.LastShotPosition-transform.position).sqrMagnitude<=detectionRange*detectionRange)
            {
                lastKnownPlayer=WeaponSystem.LastShotPosition;
                rememberUntil=Time.time+3f;
                Enter(CombatState.Investigate);
                MoveTowards(lastKnownPlayer);
                return;
            }
            if (Time.time >= nextThink)
            {
                nextThink=Time.time+3f;
                for (int i = 0; i < 8; i++)
                {
                    Vector2 patrol=Random.insideUnitCircle*profile.PatrolRadius;
                    Vector3 candidate=home+new Vector3(patrol.x,0f,patrol.y);
                    if(!CampaignTerrain.IsInside(candidate)||
                        !collisionProbe.TryStep(candidate,navigationRadius,navigationHeight,out var grounded))continue;
                    destination=grounded;
                    break;
                }
            }
            MoveTowards(destination);
        }

        private bool FindCover(Vector3 target)
        {
            var player=PlayerController.Instance;
            if(!player)return false;
            for (int i = 0; i < 8; i++)
            {
                float angle=i*Mathf.PI/4f;
                float radius=profile.CoverSearchRadius*(i%2==0?.72f:1f);
                Vector3 candidate=transform.position+new Vector3(Mathf.Cos(angle)*radius,0f,Mathf.Sin(angle)*radius);
                if(!CampaignTerrain.IsInside(candidate)||
                    !collisionProbe.TryStep(candidate,navigationRadius,navigationHeight,out var grounded))continue;
                if(collisionProbe.ClearSight(grounded+Vector3.up*.65f,target+Vector3.up*.4f,player.transform))continue;
                coverPoint=grounded;
                return true;
            }
            return false;
        }

        private void ShowAttackTrace(Vector3 target)
        {
            if(!attackTrace)
            {
                var shader=Shader.Find("Sprites/Default");if(!shader)return;
                var obj=new GameObject("Guardian attack trace");obj.transform.SetParent(transform,false);
                attackTrace=obj.AddComponent<LineRenderer>();attackMaterial=new Material(shader);
                attackTrace.sharedMaterial=attackMaterial;attackTrace.useWorldSpace=true;attackTrace.positionCount=2;
                attackTrace.startWidth=.045f;attackTrace.endWidth=.015f;
                attackTrace.startColor=new Color(1f,.35f,.08f);attackTrace.endColor=new Color(1f,.65f,.2f,.4f);
                attackTrace.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;attackTrace.receiveShadows=false;
            }
            attackTrace.SetPosition(0,transform.TransformPoint(new Vector3(0,.45f,.35f)));
            attackTrace.SetPosition(1,target);attackTrace.enabled=true;traceUntil=Time.time+.09f;
        }

        private void OnDestroy()
        {
            if(attackTrace)Destroy(attackTrace.gameObject);
            if(attackMaterial)Destroy(attackMaterial);
        }

        private bool HasLineOfSight(Vector3 target)
        {
            var player = PlayerController.Instance;
            return player && collisionProbe.ClearSight(transform.position + Vector3.up * .45f,
                target + Vector3.up * .4f, player.transform);
        }

        private bool CanHit(PlayerController player, float distance)
        {
            if (distance > attackRange || !HasLineOfSight(player.transform.position)) return false;
            if (archetype == EnemyArchetype.ResonanzMutant || profile.PrefersMelee) return true;
            Vector3 origin = transform.position + Vector3.up * 0.75f;
            Vector3 eye = player.transform.position + Vector3.up * 0.4f;
            Vector3 direction = (eye - origin).normalized;
            return Physics.Raycast(origin, direction, out RaycastHit hit, distance + 1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PlayerController>() == player;
        }

        private void MoveTowards(Vector3 target)
        {
            Vector3 current = transform.position;
            target.y = current.y;
            Vector3 direct = Vector3.MoveTowards(current, target, moveSpeed * Time.deltaTime);
            Vector3 delta = direct - current;
            if (delta.sqrMagnitude < .000001f) return;
            if (!Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.24f, (direct - transform.position).normalized, out _, (direct - transform.position).magnitude + 0.25f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                collisionProbe.TryStep(direct, navigationRadius, navigationHeight, out var grounded))
            {
                transform.position = grounded;
                return;
            }

            // Prefer a consistent detour side, then try a wider sidestep rather
            // than repeatedly walking into the same obstruction.
            for (int i = 0; i < 4; i++)
            {
                float side = turnBias * (i % 2 == 0 ? 1f : -1f);
                float angle = i < 2 ? 55f : 90f;
                Vector3 alternative = current + Quaternion.Euler(0, side * angle, 0) * delta;
                if (!collisionProbe.TryStep(alternative, navigationRadius, navigationHeight, out grounded))
                    continue;
                transform.position = grounded;
                turnBias = side;
                return;
            }
            turnBias = -turnBias;
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount) || health <= 0f) return;
            lastDamage=Time.time;
            lastDamageTime=Time.time;
            health=Mathf.Max(0f,health-amount*(state == CombatState.Exposed ? 1.6f : 1f));
            if(state==CombatState.Telegraph)Enter(CombatState.Approach);
            if (health <= 0f)
            {
                foreach(var collider in GetComponentsInChildren<Collider>())collider.enabled=false;
                // Keep the defeated visual separate from gameplay; no corpse collider or AI.
                var corpse=new GameObject("Defeated enemy visual");
                corpse.transform.SetPositionAndRotation(transform.position,transform.rotation);
                corpse.transform.localScale=transform.lossyScale;
                var parts=new System.Collections.Generic.List<Transform>();
                foreach(Transform child in transform)parts.Add(child);
                foreach(var part in parts)part.SetParent(corpse.transform,true);
                corpse.AddComponent<EnemyDefeatVisual>();
                Destroy(gameObject);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody && collision.relativeVelocity.magnitude > 12f)
                TakeDamage(collision.relativeVelocity.magnitude * 3.5f);
        }
    }
    internal sealed class EnemyDefeatVisual : MonoBehaviour
    {
        private float age;
        private Vector3 origin;
        private Quaternion initial;
        private void Awake(){origin=transform.position;initial=transform.rotation;}
        private void Update()
        {
            age+=Time.deltaTime;
            float t=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(age/.55f));
            transform.rotation=initial*Quaternion.Euler(82f*t,0,0);
            transform.position=origin-Vector3.up*(.65f*t+Mathf.Clamp01((age-2f)/.8f)*.7f);
            if(age>=2.8f)Destroy(gameObject);
        }
    }
}