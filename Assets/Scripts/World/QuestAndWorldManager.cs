using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.World
{
    public class QuestAndWorldManager : MonoBehaviour
    {
        public Transform demoVault;
        public RelayTower demoRelay;
        public const string DemoVaultId = "VAULT_HARBOR_01";
        public string Status { get; set; } = "Relais (rechts), Tresor (hinten rechts), Werkbank (links).";

        public bool HasOpenedDemoVault =>
            GameManager.Instance && GameManager.Instance.Progress.openedVaults.Contains(DemoVaultId);

        public void TryOpenDemoVault(Vector3 playerPosition)
        {
            var game = GameManager.Instance;
            if (!game || !demoVault || (playerPosition - demoVault.position).sqrMagnitude > 9f) return;
            if (!game.Progress.unlockedRelays.Contains(demoRelay.relayID))
            {
                Status = "Der Tresor braucht Strom vom Relais.";
                return;
            }
            if (HasOpenedDemoVault) return;
            game.Progress.openedVaults.Add(DemoVaultId);
            game.Progress.decryptModulesFound++;
            Status = "Tresor geöffnet. Upgrade an der Werkbank verfügbar.";
        }
    }
}
