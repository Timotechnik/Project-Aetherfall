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

        private void LateUpdate()
        {
            if (limbs == null)
            {
                var parts = new System.Collections.Generic.List<Transform>();
                foreach (Transform child in transform)
                    if (child.name == "Arm" || child.name == "Bein" || child.name == "Fuß")
                        parts.Add(child);
                limbs = parts.ToArray();
                restingRotations = new Quaternion[limbs.Length];
                for (int i = 0; i < limbs.Length; i++)
                    restingRotations[i] = limbs[i].localRotation;
                previousPosition = transform.position;
            }
            var player=PlayerController.Instance;
            if(!player||(player.transform.position-transform.position).sqrMagnitude>180f*180f)
            {previousPosition=transform.position;return;}
            if (Time.deltaTime <= 0f) return;
            Vector3 displacement = transform.position - previousPosition;
            previousPosition = transform.position;
            displacement.y = 0f;
            float speed = displacement.magnitude / Time.deltaTime;
            gaitPhase = Mathf.Repeat(gaitPhase + displacement.magnitude * 5f, Mathf.PI * 2f);
            float amplitude = Mathf.Clamp01(speed / 2f) * 22f;
            for (int i = 0; i < limbs.Length; i++)
            {
                var limb = limbs[i];
                if (!limb) continue;
                float side = limb.localPosition.x < 0f ? -1f : 1f;
                float phase = limb.name == "Arm" ? -side : side;
                Quaternion target = restingRotations[i] *
                    Quaternion.Euler(windingUp&&limb.name=="Arm"?-55f:Mathf.Sin(gaitPhase) * amplitude * phase, 0f, 0f);
                limb.localRotation = Quaternion.Slerp(limb.localRotation, target,
                    1f - Mathf.Exp(-14f * Time.deltaTime));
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
            Vector3 offset = target - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance < 0.01f) return;

            float step = Mathf.Min(distance, moveSpeed * Time.deltaTime);
            Vector3 forward = offset / distance;
            if (TryMove(forward, step)) return;

            // Probe both sides for solid ground as well as obstacle clearance.
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? turnBias : -turnBias;
                Vector3 alternative = Quaternion.AngleAxis(side * 55f, Vector3.up) * forward;
                if (!TryMove(alternative, step)) continue;
                turnBias = side;
                return;
            }
        }

        private bool TryMove(Vector3 direction, float step)
        {
            Vector3 next = transform.position + direction * step;
            if (!CampaignTerrain.IsInside(next) || !Grounded(ref next)) return false;

            Vector3 origin = transform.position + direction * 0.52f;
            if (Physics.SphereCast(origin, 0.24f, direction, out _, 0.24f + step,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

            transform.position = next;
            return true;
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
            health -= amount;
            if (health <= 0f) Destroy(gameObject);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody && collision.relativeVelocity.magnitude > 12f)
                TakeDamage(collision.relativeVelocity.magnitude * 3.5f);
        }
    }
}
