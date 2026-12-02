using UnityEngine;

namespace Aetherfall.AI
{
    public class HealthComponent : MonoBehaviour
    {
        public float maxHealth = 100f;
        public float currentHealth;
        public bool isPlayer = false;

        private void Awake() => currentHealth = maxHealth;

        public void TakeDamage(float amount)
        {
            if (currentHealth <= 0f || amount <= 0f) return;
            currentHealth -= amount;
            if (currentHealth <= 0f)
            {
                currentHealth = 0f;
                if (isPlayer) Core.GameManager.Instance?.RegisterPlayerDeath();
                else Destroy(gameObject);
            }
        }
    }
}
