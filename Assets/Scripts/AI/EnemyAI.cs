using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.AI
{
    public class EnemyAI : MonoBehaviour
    {
        public enum EnemyArchetype { SynthetischerWaechter, ResonanzMutant }

        public EnemyArchetype archetype;
        public float health = 90f;
        public float detectionRange = 35f;
        public float attackRange = 18f;
        public float moveSpeed = 4.2f;
        public float attackDamage = 12f;
        public float attackCooldown = 1.4f;

        private float nextAttack;
        private float nextThink;
        private Vector3 home;
        private Vector3 destination;
        private Vector3 lastSeen;
        private float rememberUntil, attackAt, nextSight;
        private bool sees, windingUp;
        private float turnBias=1f;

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
        private LineRenderer attackTrace;
        private Material attackMaterial;
        private float traceUntil;

        private void LateUpdate()
        {
            if (limbs == null)
            {
                var parts = new System.Collections.Generic.List<Transform>();
                foreach (Transform child in transform)
                    if (child.name == "Arm" || child.name == "Bein" || child.name == "Fuß" || child.name=="Hand" || child.name=="Kniegelenk" || child.name=="Schienbeinpanzer")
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
            float amplitude = Mathf.Clamp01(speed / 2f) * 22f;
            UpdateDamageVisual();
            if(attackTrace&&Time.time>=traceUntil)attackTrace.enabled=false;
            for (int i = 0; i < limbs.Length; i++)
            {
                var limb = limbs[i];
                if (!limb) continue;
                float side = limb.localPosition.x < 0f ? -1f : 1f;
                bool arm=limb.name=="Arm"||limb.name=="Hand";
                float phase=arm?-side:side;
                float strike=Mathf.Clamp01(1f-(Time.time-lastAttackVisual)/.24f);
                float swing=Mathf.Sin(gaitPhase)*amplitude*phase;
                Quaternion target = restingRotations[i] *
                    Quaternion.Euler(arm?(windingUp?-55f:strike*65f+swing):swing,0f,0f);
                limb.localPosition=restingPositions[i]+Vector3.forward*(Mathf.Sin(gaitPhase)*phase*amplitude*.002f);
                limb.localRotation = Quaternion.Slerp(limb.localRotation, target,
                    1f - Mathf.Exp(-14f * Time.deltaTime));
            }
        }

        private void UpdateDamageVisual()
        {
            if(damageRenderers==null)return;
            float flash=Mathf.Clamp01(1f-(Time.time-lastDamage)/.18f);
            if(flash==0f&&previousFlash==0f)return;
            previousFlash=flash;
            for(int i=0;i<damageRenderers.Length;i++)
            {
                var renderer=damageRenderers[i];if(!renderer||!renderer.enabled)continue;
                renderer.GetPropertyBlock(visualProperties);
                visualProperties.SetColor("_Color",Color.Lerp(restingColors[i],new Color(1f,.32f,.22f),flash*.75f));
                renderer.SetPropertyBlock(visualProperties);
            }
        }

        private void Start()
        {
            home = destination = transform.position;
            if (archetype != EnemyArchetype.ResonanzMutant) return;
            attackRange = 2.6f;
            moveSpeed = 6.8f;
            attackDamage = 20f;
            health = 70f;
        }

        private void Update()
        {
            var player = PlayerController.Instance;
            if (!player || player.currentHealth <= 0f || Time.timeScale == 0f || health <= 0f) return;

            Vector3 target = player.transform.position;
            float distance = Vector3.Distance(target, transform.position);
            if(distance>180f){sees=false;windingUp=false;return;}
            if(Time.time>=nextSight)
            {
                nextSight=Time.time+.12f;
                sees=distance<=detectionRange&&HasLineOfSight(target);
            }
            if(sees){lastSeen=target;rememberUntil=Time.time+5f;}
            if(windingUp)
            {
                if(Time.time<attackAt)return;
                windingUp=false;
                lastAttackVisual=Time.time;
                if(archetype==EnemyArchetype.SynthetischerWaechter&&distance<=attackRange&&HasLineOfSight(target))
                    ShowAttackTrace(target+Vector3.up*.4f);
                if(distance<=attackRange&&HasLineOfSight(target))player.TakeDamage(attackDamage);
                nextAttack=Time.time+attackCooldown;
                return;
            }
            if (sees)
            {
                var advance = target - transform.position;
                advance.y = 0f;
                if (advance.sqrMagnitude > 0.05f) transform.rotation = Quaternion.LookRotation(advance);
                if (distance > attackRange) MoveTowards(target);
                else
                {
                    if (archetype == EnemyArchetype.SynthetischerWaechter)
                        MoveTowards(transform.position + transform.right * Mathf.Sin(Time.time + home.x) * 3f);
                    if (Time.time >= nextAttack)
                    {
                        windingUp=true;
                        attackAt=Time.time+(archetype==EnemyArchetype.ResonanzMutant?.38f:.24f);
                    }
                }
                return;
            }

            if(Time.time<rememberUntil&&(lastSeen-transform.position).sqrMagnitude>2f)
            {
                MoveTowards(lastSeen);return;
            }
            if (archetype == EnemyArchetype.ResonanzMutant &&
                Time.time - WeaponSystem.LastShotTime < 3f &&
                (WeaponSystem.LastShotPosition - transform.position).sqrMagnitude <= detectionRange * detectionRange)
            {
                MoveTowards(WeaponSystem.LastShotPosition);
                return;
            }

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + 3f;
                Vector2 patrol = Random.insideUnitCircle * 5f;
                destination = home + new Vector3(patrol.x, 0f, patrol.y);
            }
            MoveTowards(destination);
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
            Vector3 origin = transform.position + Vector3.up * 0.45f;
            Vector3 eye = target + Vector3.up * 0.4f;
            Vector3 direction = (eye - origin).normalized;
            if(!Physics.Linecast(origin + direction * 0.55f, eye,out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))return true;
            var player=PlayerController.Instance;
            return player&&(hit.transform==player.transform||hit.transform.IsChildOf(player.transform));
        }

        private void MoveTowards(Vector3 target)
        {
            target.y = transform.position.y;
            Vector3 next = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
            if (!CampaignTerrain.IsInside(next)||!Grounded(ref next)) return;
            Vector3 delta = next - transform.position;
            if (delta.sqrMagnitude < 0.0001f) return;
            delta.y=0f;
            if(delta.sqrMagnitude<.0001f)return;
            Vector3 direction = delta.normalized;
            Vector3 origin = transform.position + direction * 0.52f;
            if (!Physics.SphereCast(origin, 0.24f, direction, out _, 0.24f + delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {transform.position=next;return;}
            for(int i=0;i<2;i++)
            {
                Vector3 side=Quaternion.Euler(0,turnBias*(i==0?55f:-55f),0)*direction;
                Vector3 alternative=transform.position+side*delta.magnitude;
                if(CampaignTerrain.IsInside(alternative)&&Grounded(ref alternative)&&!Physics.SphereCast(transform.position+side*.52f,.24f,side,out _,.24f+delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {transform.position=alternative;return;}
            }
            turnBias=-turnBias;
        }

        private bool Grounded(ref Vector3 next)
        {
            // Probe ahead from below the capsule centre to avoid hitting our own body.
            Vector3 origin=new Vector3(next.x,transform.position.y-.45f,next.z);
            if(!Physics.Raycast(origin,Vector3.down,out var hit,2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                return false;
            if(Vector3.Angle(hit.normal,Vector3.up)>40f)return false;
            var capsule=GetComponent<CapsuleCollider>();
            float half=capsule?capsule.height*Mathf.Abs(transform.lossyScale.y)*.5f:1f;
            float y=hit.point.y+half;
            if(Mathf.Abs(y-transform.position.y)>.65f)return false;
            next.y=y;
            return true;
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || health <= 0f) return;
            lastDamage=Time.time;
            health -= amount;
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