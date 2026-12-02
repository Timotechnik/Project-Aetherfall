using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.World
{
    public class UpgradeVault : MonoBehaviour
    {
        public int vaultId;

        private void Start()
        {
            if (GameManager.Instance.CurrentSave.openedVaultIds.Contains(vaultId)) MarkOpened();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            GameManager.Instance.RegisterVaultOpened(vaultId);
            MarkOpened();
        }

        private void MarkOpened()
        {
            WorldVisuals.SetColor(GetComponent<Renderer>(), Color.green);
            GetComponent<Collider>().enabled = false;
        }
    }
}
