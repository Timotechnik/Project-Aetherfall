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

        private int remainingShields;
        private float attackTimer;
        private float warningTimer;
        private bool warning;
        private readonly System.Collections.Generic.List<GameObject> encounterObjects=new System.Collections.Generic.List<GameObject>();
        private bool encountered;
        private bool defeated;
        private float initialGravity;
        private PlayerController player;

        private void Update()
        {
            player = PlayerController.Instance;
            if(defeated||!player||Time.timeScale==0f)return;
            if(!CampaignDirector.Instance||!CampaignDirector.Instance.BossActive)
            {if(encountered)ResetEncounter();return;}
            if(player.currentHealth<=0f)return;
            if ((player.transform.position - transform.position).sqrMagnitude > 55f * 55f) {if(encountered)ResetEncounter();return;}
            if (!encountered) BeginEncounter();

            transform.Rotate(Vector3.up, 25f * currentPhase * Time.deltaTime);
            if(warning)
            {
                warningTimer-=Time.deltaTime;
                if(warningTimer<=0f){warning=false;FireGravityShockwave();}
                return;
            }
            attackTimer += Time.deltaTime;
            if (attackTimer < Mathf.Max(1.2f, 3.5f - currentPhase * 0.7f)) return;
            attackTimer = 0f;
            warning=true;
            warningTimer=.65f;
        }

        private void BeginEncounter()
        {
            encountered = true;
            initialGravity = player.gravity;
            ProceduralAudioManager.Instance?.PlayBossAlert();
            Vector3[] offsets = { new Vector3(-9, 0, 0), new Vector3(6, 0, -8), new Vector3(-5, 0, 8) };
            remainingShields = offsets.Length;
            foreach (Vector3 offset in offsets)
            {
                Vector3 position = transform.position + offset;
                position.y = 1.5f;
                var generator = WorldGenerator.Primitive(PrimitiveType.Cube, "Schildgenerator", position,
                    new Vector3(1.5f, 2f, 1.5f), new Color(0.1f, 0.75f, 0.95f));
                generator.transform.SetParent(transform.parent, true);
                generator.AddComponent<BossShieldGenerator>().boss = this;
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
            if (!encountered || defeated || remainingShields > 0 || amount <= 0f || float.IsNaN(amount) || !CampaignDirector.Instance || !CampaignDirector.Instance.BossActive) return;
            currentHealth = Mathf.Max(0f, currentHealth - amount);
            if (currentHealth <= 0f)
            {
                defeated = true;
                if (player) player.gravity = initialGravity;
                ClearEncounterObjects();
                CampaignDirector.Instance.ReportBossDefeated();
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
            orb.AddComponent<BossProjectile>();
            encounterObjects.RemoveAll(item=>!item);
            encounterObjects.Add(orb);
            Destroy(orb, 5f);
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
            attackTimer=0f;
            remainingShields=0;
            currentHealth=maxHealth;
            currentPhase=1;
        }

        private void OnDisable()
        {
            if (encountered && player) player.gravity = initialGravity;
        }

        private void OnGUI()
        {
            if (!encountered || defeated || !player || Time.timeScale == 0f ||
                (player.transform.position - transform.position).sqrMagnitude > 55f * 55f) return;
            float width = Mathf.Min(Screen.width - 30f, 460f);
            string health = remainingShields > 0 ? $"Schildgeneratoren {remainingShields}/3" : $"{currentHealth:0} / {maxHealth:0} HP";
            GUI.Box(new Rect((Screen.width - width) / 2f, 18f, width, 34f), $"Archon-Kern · Phase {currentPhase}/3 · {health}"+(warning?" · Angriff!":""));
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
        private void OnCollisionEnter(Collision collision)
        {
            var player = collision.collider.GetComponentInParent<PlayerController>();
            if (player) player.TakeDamage(20f);
            Destroy(gameObject);
        }
    }
}
