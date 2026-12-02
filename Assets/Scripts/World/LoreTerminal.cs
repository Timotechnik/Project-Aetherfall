using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.World
{
    public class LoreTerminal : MonoBehaviour
    {
        public int loreIndex;

        private void Start()
        {
            if (GameManager.Instance.CurrentSave.collectedLogIds.Contains(loreIndex)) MarkCollected();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            GameManager.Instance.RegisterLoreFound(loreIndex);
            MarkCollected();
        }

        private void MarkCollected()
        {
            WorldVisuals.SetColor(GetComponent<Renderer>(), Color.gray);
            GetComponent<Collider>().enabled = false;
        }
    }
}
