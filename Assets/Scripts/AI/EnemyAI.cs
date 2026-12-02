using Aetherfall.Campaign;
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
        public float attackRange = 18f;
        public float moveSpeed = 4.2f;
        public float attackDamage = 12f;
        public float attackCooldown = 1.4f;

        private EnemyCombatProfile profile;
        private CombatState state;
        private float maxHealth;
        private float nextAttack;
        private float nextThink;
        private float stateUntil;
        private float telegraphUntil;
        private float lastDamageTime;
        private Vector3 home;
        private Vector3 destination;
        private Vector3 lastKnownPlayer;
        private Vector3 coverPoint;
        private Renderer bodyRenderer;
        private Color baseColor;

        private void Start()
        {
            profile = EnemyCombatProfiles.For(transform.position);
            home = destination = lastKnownPlayer = transform.position;
            bool melee = archetype == EnemyArchetype.ResonanzMutant || profile.PrefersMelee;
            float difficulty = 1f + (profile.Difficulty - 1) * 0.08f;
            health *= difficulty;
            maxHealth = health;
            detectionRange = profile.DetectionRange;
            attackRange = melee ? Mathf.Min(profile.PreferredRange, 3.2f) : Mathf.Max(profile.PreferredRange, 10f);
            moveSpeed *= melee ? 1.35f : 1f;
            attackDamage *= difficulty;
            attackCooldown = Mathf.Max(0.7f, attackCooldown - (profile.Difficulty - 1) * 0.08f);
            bodyRenderer = GetComponentInChildren<Renderer>();
            if (bodyRenderer) baseColor = bodyRenderer.material.color;
            Enter(CombatState.Patrol);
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
                lastKnownPlayer = target;
                Face(target);
            }

            if (state == CombatState.Telegraph)
            {
                UpdateTelegraph(player, distance, sees);
                ApplyStateTint();
                return;
            }

            if (health / maxHealth <= profile.RetreatHealthFraction && state != CombatState.Retreat)
            {
                Enter(CombatState.Retreat);
                stateUntil = Time.time + 4f;
            }

            switch (state)
            {
                case CombatState.Retreat:
                    UpdateRetreat(target);
                    break;
                case CombatState.Exposed:
                    if (Time.time >= stateUntil) Enter(sees ? CombatState.Approach : CombatState.Investigate);
                    break;
                case CombatState.SeekCover:
                    UpdateCover(target, sees);
                    break;
                case CombatState.Approach:
                    UpdateApproach(player, distance, sees);
                    break;
                case CombatState.Investigate:
                    UpdateInvestigate();
                    break;
                default:
                    UpdatePatrol();
                    break;
            }
            ApplyStateTint();
        }

        private void Enter(CombatState next)
        {
            state = next;
            if (next == CombatState.Patrol) nextThink = 0f;
        }

        private void Face(Vector3 target)
        {
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.05f) transform.rotation = Quaternion.LookRotation(flat);
        }

        private void UpdateApproach(PlayerController player, float distance, bool sees)
        {
            if (!sees)
            {
                Enter(CombatState.Investigate);
                return;
            }
            if (distance <= attackRange && Time.time >= nextAttack)
            {
                BeginTelegraph();
                return;
            }
            if (Time.time - lastDamageTime < 2f && FindCover(player.transform.position))
            {
                Enter(CombatState.SeekCover);
                return;
            }
            if (distance > attackRange * 0.8f)
            {
                MoveTowards(player.transform.position);
                return;
            }
            Vector3 side = Vector3.Cross(Vector3.up, (player.transform.position - transform.position).normalized);
            float sway = Mathf.Sin(Time.time * 1.7f + home.x) * (archetype == EnemyArchetype.SynthetischerWaechter ? 3f : 1.2f);
            MoveTowards(transform.position + side * sway);
        }

        private void BeginTelegraph()
        {
            telegraphUntil = Time.time + Mathf.Max(0.4f, profile.TelegraphSeconds);
            nextAttack = telegraphUntil + attackCooldown;
            Enter(CombatState.Telegraph);
        }

        private void UpdateTelegraph(PlayerController player, float distance, bool sees)
        {
            if (Time.time < telegraphUntil) return;
            if (!sees || distance > attackRange + 0.5f || !CanHit(player, distance))
            {
                Enter(CombatState.Approach);
                return;
            }
            player.TakeDamage(attackDamage);
            stateUntil = Time.time + profile.ExposureSeconds;
            Enter(CombatState.Exposed);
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

        private bool FindCover(Vector3 playerPosition)
        {
            for (int i = 0; i < 10; i++)
            {
                float angle = (i / 10f) * Mathf.PI * 2f + home.z * 0.01f;
                Vector3 candidate = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * profile.CoverSearchRadius;
                if (!CanStandAt(candidate)) continue;
                Vector3 origin = candidate + Vector3.up * 0.65f;
                Vector3 eye = playerPosition + Vector3.up * 0.4f;
                if (HasLineOfSightFrom(origin, eye)) continue;
                coverPoint = candidate;
                return true;
            }
            return false;
        }

        private void UpdateCover(Vector3 playerPosition, bool sees)
        {
            if (coverPoint == Vector3.zero || !CanStandAt(coverPoint))
            {
                Enter(sees ? CombatState.Approach : CombatState.Investigate);
                return;
            }
            if (Vector3.Distance(transform.position, coverPoint) < 0.6f)
            {
                Face(playerPosition);
                if (Time.time - lastDamageTime > 3f) Enter(sees ? CombatState.Approach : CombatState.Investigate);
                return;
            }
            MoveTowards(coverPoint);
        }

        private void UpdateInvestigate()
        {
            if ((lastKnownPlayer - transform.position).sqrMagnitude < 2.25f)
            {
                Enter(CombatState.Patrol);
                return;
            }
            Face(lastKnownPlayer);
            MoveTowards(lastKnownPlayer);
        }

        private void UpdatePatrol()
        {
            bool heardShot = Time.time - WeaponSystem.LastShotTime < 3f &&
                (WeaponSystem.LastShotPosition - transform.position).sqrMagnitude <= detectionRange * detectionRange;
            if (heardShot)
            {
                lastKnownPlayer = WeaponSystem.LastShotPosition;
                Enter(CombatState.Investigate);
                return;
            }
            if (Time.time < nextThink)
            {
                MoveTowards(destination);
                return;
            }
            nextThink = Time.time + Random.Range(2.5f, 4.5f);
            for (int i = 0; i < 8; i++)
            {
                Vector2 offset = Random.insideUnitCircle * profile.PatrolRadius;
                Vector3 candidate = home + new Vector3(offset.x, 0f, offset.y);
                if (!CanStandAt(candidate)) continue;
                destination = candidate;
                break;
            }
            MoveTowards(destination);
        }

        private void UpdateRetreat(Vector3 playerPosition)
        {
            Vector3 away = transform.position - playerPosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.05f) away = transform.forward;
            Face(playerPosition);
            MoveTowards(transform.position + away.normalized * 6f);
            if (Time.time >= stateUntil && (playerPosition - transform.position).sqrMagnitude > detectionRange * detectionRange)
                Enter(CombatState.Patrol);
        }

        private void ApplyStateTint()
        {
            if (!bodyRenderer) return;
            if (state == CombatState.Telegraph)
                bodyRenderer.material.color = Color.Lerp(baseColor, profile.Accent, 0.55f + 0.45f * Mathf.Sin(Time.time * 14f));
            else if (state == CombatState.Exposed)
                bodyRenderer.material.color = Color.Lerp(baseColor, Color.yellow, 0.7f);
            else if (state == CombatState.Retreat)
                bodyRenderer.material.color = Color.Lerp(baseColor, Color.gray, 0.45f);
            else
                bodyRenderer.material.color = baseColor;
        }

        private bool HasLineOfSight(Vector3 target) =>
            HasLineOfSightFrom(transform.position + Vector3.up * 0.45f, target + Vector3.up * 0.4f);

        private bool HasLineOfSightFrom(Vector3 origin, Vector3 target)
        {
            Vector3 direction = (target - origin).normalized;
            return !Physics.Linecast(origin + direction * 0.55f, target,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private bool CanStandAt(Vector3 point)
        {
            if (!CampaignTerrain.IsInside(point)) return false;
            var overlaps = Physics.OverlapSphere(point + Vector3.up * 0.5f, 0.28f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in overlaps)
                if (hit && hit.transform != transform && !hit.transform.IsChildOf(transform)) return false;
            return true;
        }

        private void MoveTowards(Vector3 target)
        {
            if (TryStep(target)) return;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) return;
            Vector3 side = Vector3.Cross(Vector3.up, flat.normalized);
            if (TryStep(transform.position + side * 2.5f)) return;
            TryStep(transform.position - side * 2.5f);
        }

        private bool TryStep(Vector3 target)
        {
            target.y = transform.position.y;
            if (!CampaignTerrain.IsInside(target)) return false;
            Vector3 delta = target - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.0001f) return true;
            Vector3 direction = delta.normalized;
            float step = Mathf.Min(moveSpeed * Time.deltaTime, delta.magnitude);
            Vector3 next = transform.position + direction * step;
            if (!CampaignTerrain.IsInside(next)) return false;
            Vector3 origin = transform.position + Vector3.up * 0.5f + direction * 0.25f;
            if (Physics.SphereCast(origin, 0.24f, direction, out _, step + 0.25f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            transform.position = next;
            return true;
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || health <= 0f) return;
            if (profile == null)
            {
                profile = EnemyCombatProfiles.For(transform.position);
                maxHealth = Mathf.Max(1f, health);
            }
            float multiplier = state == CombatState.Exposed ? 1.6f : 1f;
            health -= amount * multiplier;
            lastDamageTime = Time.time;
            if (health <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            if (health / maxHealth <= profile.RetreatHealthFraction)
            {
                Enter(CombatState.Retreat);
                stateUntil = Time.time + 4f;
            }
            else if (state == CombatState.Telegraph)
            {
                Enter(CombatState.SeekCover);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody && collision.relativeVelocity.magnitude > 12f)
                TakeDamage(collision.relativeVelocity.magnitude * 3.5f);
        }
    }
}
