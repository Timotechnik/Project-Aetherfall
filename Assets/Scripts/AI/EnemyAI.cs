using Aetherfall.Core;
using Aetherfall.Weapons;
using UnityEngine;
using UnityEngine.AI;

namespace Aetherfall.AI
{
    public enum EnemyArchetype { SyntheticGuard, ResonanceMutant }

    [RequireComponent(typeof(NavMeshAgent), typeof(HealthComponent))]
    public class EnemyAI : MonoBehaviour
    {
        public EnemyArchetype archetype;
        public Transform[] patrolWaypoints;
        public float detectionRadius = 24f;
        public float attackRange = 14f;
        public float attackDamage = 12f;
        public float attackCooldown = 1.2f;

        private NavMeshAgent agent;
        private HealthComponent playerHealth;
        private int waypointIndex;
        private float nextAttackTime;

        private void Start()
        {
            agent = GetComponent<NavMeshAgent>();
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player) playerHealth = player.GetComponent<HealthComponent>();
            if (archetype == EnemyArchetype.ResonanceMutant) attackRange = 2.4f;
        }

        private void Update()
        {
            if (!agent.isOnNavMesh || !playerHealth) return;
            if (!playerHealth.isActiveAndEnabled || GameManager.Instance.CurrentState == GameState.GameOver)
            {
                if (agent.hasPath) agent.ResetPath();
                return;
            }

            Vector3 playerPosition = playerHealth.transform.position;
            float distance = Vector3.Distance(transform.position, playerPosition);
            if (distance <= detectionRadius && CanSee(playerPosition))
            {
                EngagePlayer(playerPosition, distance);
                return;
            }

            if (archetype == EnemyArchetype.ResonanceMutant &&
                Time.time - WeaponSystem.LastShotTime < 4f &&
                Vector3.Distance(transform.position, WeaponSystem.LastShotPosition) <= detectionRadius &&
                NavMesh.SamplePosition(WeaponSystem.LastShotPosition, out NavMeshHit sound, 3f, NavMesh.AllAreas))
            {
                agent.SetDestination(sound.position);
                return;
            }

            if (patrolWaypoints != null && patrolWaypoints.Length > 0 &&
                !agent.pathPending && (!agent.hasPath || agent.remainingDistance < 0.7f))
            {
                agent.SetDestination(patrolWaypoints[waypointIndex].position);
                waypointIndex = (waypointIndex + 1) % patrolWaypoints.Length;
            }
        }

        private bool CanSee(Vector3 target)
        {
            Vector3 eyeOffset = Vector3.up * 1.45f;
            Vector3 origin = transform.position + eyeOffset;
            origin += (target - transform.position).normalized * 0.55f;
            return !Physics.Linecast(origin, target + eyeOffset, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
        }

        private void EngagePlayer(Vector3 target, float distance)
        {
            if (distance > attackRange)
            {
                Vector3 offset = archetype == EnemyArchetype.SyntheticGuard
                    ? transform.right * Mathf.Sin(Time.time * 1.5f) * 3f : Vector3.zero;
                if (NavMesh.SamplePosition(target + offset, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    agent.SetDestination(hit.position);
                return;
            }

            if (agent.hasPath) agent.ResetPath();
            target.y = transform.position.y;
            if ((target - transform.position).sqrMagnitude > 0.01f) transform.LookAt(target);
            if (Time.time < nextAttackTime) return;
            nextAttackTime = Time.time + attackCooldown;
            playerHealth.TakeDamage(attackDamage);
        }
    }
}
