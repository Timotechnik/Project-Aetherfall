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
        public string Status
        {
            get
            {
                if (defeated) return "Besiegt";
                if (telegraphing) return "Ausweichen";
                if (remainingShields > 0) return "Abgeschirmt";
                return $"Phase {currentPhase}";
            }
        }
        public float maxHealth = 3500f;
        public float currentHealth = 3500f;
        public int currentPhase = 1;

        private int remainingShields;
        private float attackTimer;
        private float telegraphUntil;
        private bool encountered;
        private bool defeated;
        private bool telegraphing;
        private bool completionReported;
        private float initialGravity;
        private int encounterVariant;
        private Vector3 baseScale;
        private PlayerController player;

        private void Update()
        {
            player = PlayerController.Instance;
            if (defeated || !player || Time.timeScale == 0f || !CampaignDirector.Instance || !CampaignDirector.Instance.BossActive) return;
            if ((player.transform.position - transform.position).sqrMagnitude > 55f * 55f) return;
            if (!encountered) BeginEncounter();

            transform.Rotate(Vector3.up, 25f * currentPhase * Time.deltaTime);
            attackTimer += Time.deltaTime;
            if (telegraphing)
            {
                if (Time.time < telegraphUntil)
                {
                    transform.localScale = baseScale * (1f + 0.04f * Mathf.Sin(Time.time * 14f));
                    return;
                }
                telegraphing = false;
                transform.localScale = baseScale;
                attackTimer = 0f;
                if (HasLineOfSight(player.transform.position)) FireGravityShockwave();
                return;
            }
            float interval = Mathf.Max(1.2f, 3.5f - currentPhase * 0.7f) + (encounterVariant == 1 ? 0.35f : 0f);
            if (attackTimer < interval) return;
            attackTimer = 0f;
            if (!HasLineOfSight(player.transform.position)) return;
            telegraphing = true;
            telegraphUntil = Time.time + Mathf.Max(0.45f, 0.9f - currentPhase * 0.1f);
            transform.localScale = baseScale * (1f + 0.04f * Mathf.Sin(Time.time * 14f));
        }

        private void BeginEncounter()
        {
            encountered = true;
            baseScale = transform.localScale;
            initialGravity = player.gravity;
            encounterVariant = Mathf.Abs(Mathf.RoundToInt(transform.position.x + transform.position.z)) % 3;
            ProceduralAudioManager.Instance?.PlayBossAlert();
            Vector3[][] formations =
            {
                new[] { new Vector3(-9, 0, 0), new Vector3(6, 0, -8), new Vector3(-5, 0, 8) },
                new[] { new Vector3(8, 0, 4), new Vector3(-7, 0, -7), new Vector3(0, 0, 10) },
                new[] { new Vector3(-10, 0, 5), new Vector3(9, 0, -5), new Vector3(0, 0, -11) }
            };
            Vector3[] offsets = formations[encounterVariant];
            remainingShields = offsets.Length;
            foreach (Vector3 offset in offsets)
            {
                Vector3 position = transform.position + offset;
                position.y = 1.5f;
                var generator = WorldGenerator.Primitive(PrimitiveType.Cube, "Schildgenerator", position,
                    new Vector3(1.5f, 2f, 1.5f), new Color(0.1f, 0.75f, 0.95f));
                generator.transform.SetParent(transform.parent, true);
                generator.AddComponent<BossShieldGenerator>().boss = this;
            }
            GameManager.Instance.ShowStoryBanner("Der Archon ist abgeschirmt. Zerstöre die drei Schildgeneratoren.", 8f);
        }

        internal void RemoveShield()
        {
            remainingShields--;
            if (remainingShields == 0) GameManager.Instance.ShowStoryBanner("Schild deaktiviert. Archon-Kern verwundbar.", 5f);
        }

        public void TakeDamage(float amount)
        {
            if (!encountered || defeated || remainingShields > 0 || amount <= 0f) return;
            currentHealth = Mathf.Max(0f, currentHealth - amount);
            if (currentHealth <= 0f)
            {
                defeated = true;
                telegraphing = false;
                transform.localScale = baseScale;
                if (player) player.gravity = initialGravity;
                if (!completionReported)
                {
                    completionReported = true;
                    if (CampaignDirector.Instance) CampaignDirector.Instance.ReportBossDefeated();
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
            Vector3 direction = (player.transform.position - transform.position).normalized;
            var orb = WorldGenerator.Primitive(PrimitiveType.Sphere, "Gravitationswelle",
                transform.position + direction * 4.9f, Vector3.one * 1.2f, new Color(0.85f, 0.1f, 0.95f));
            orb.transform.SetParent(transform.parent, true);
            var body = orb.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.velocity = direction * (22f + currentPhase * 6f);
            var projectile = orb.AddComponent<BossProjectile>();
            projectile.damage = 14f + currentPhase * 5f;
            Destroy(orb, 5f);
        }

        private bool HasLineOfSight(Vector3 target)
        {
            Vector3 origin = transform.position + Vector3.up * 2f;
            Vector3 end = target + Vector3.up * 0.4f;
            Vector3 direction = end - origin;
            if (direction.sqrMagnitude < 0.01f) return true;
            var hits = Physics.RaycastAll(origin, direction.normalized, direction.magnitude + 0.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                return hit.collider.GetComponentInParent<PlayerController>() != null;
            }
            return true;
        }

        private void SpawnSupportDrones(int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                Vector3 position = transform.position + new Vector3(Mathf.Cos(angle) * 12f, 0f, Mathf.Sin(angle) * 12f);
                position.y = 1.5f;
                WorldGenerator.CreateEnemy(position, false).transform.SetParent(transform.parent, true);
            }
        }

        private void OnDisable()
        {
            if (encountered && player && !completionReported) player.gravity = initialGravity;
        }

        private void OnGUI()
        {
            if (!encountered || defeated || !player || Time.timeScale == 0f ||
                (player.transform.position - transform.position).sqrMagnitude > 55f * 55f) return;
            float width = Mathf.Min(Screen.width - 30f, 460f);
            string health = remainingShields > 0 ? $"Schildgeneratoren {remainingShields}/3" : $"{currentHealth:0} / {maxHealth:0} HP";
            GUI.Box(new Rect((Screen.width - width) / 2f, 18f, width, 34f), $"Archon-Kern · Phase {currentPhase}/3 · {health}");
        }
    }

    public class BossShieldGenerator : MonoBehaviour
    {
        public BossMonolithCore boss;
        private float health = 100f;

        public void TakeDamage(float amount)
        {
            if (health <= 0f) return;
            health -= amount;
            if (health > 0f) return;
            if (boss) boss.RemoveShield();
            Destroy(gameObject);
        }
    }

    public class BossProjectile : MonoBehaviour
    {
        public float damage = 20f;

        private void OnCollisionEnter(Collision collision)
        {
            var player = collision.collider.GetComponentInParent<PlayerController>();
            if (player) player.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
