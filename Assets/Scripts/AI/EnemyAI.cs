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
            bool sees = distance <= detectionRange && HasLineOfSight(target);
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
                        nextAttack = Time.time + attackCooldown;
                        player.TakeDamage(attackDamage);
                    }
                }
                return;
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
            return !Physics.Linecast(origin + direction * 0.55f, eye, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void MoveTowards(Vector3 target)
        {
            target.y = transform.position.y;
            Vector3 next = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
            if (next.x <= -69 || next.x >= 209 || next.z <= -69 || next.z >= 209) return;
            Vector3 delta = next - transform.position;
            if (delta.sqrMagnitude < 0.0001f) return;
            Vector3 direction = delta.normalized;
            Vector3 origin = transform.position + direction * 0.52f;
            if (!Physics.SphereCast(origin, 0.24f, direction, out _, 0.24f + delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                transform.position = next;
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
