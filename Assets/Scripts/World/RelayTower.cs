using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.World
{
    public class RelayTower : MonoBehaviour
    {
        public string relayID = "RELAY_HARBOR_01";
        public GameObject fogOfWarZone;
        public Light statusBeacon;

        private void Start()
        {
            if (GameManager.Instance && GameManager.Instance.Progress.unlockedRelays.Contains(relayID))
                ShowActivated();
        }

        public void ActivateRelay()
        {
            var progress = GameManager.Instance?.Progress;
            if (progress == null || progress.unlockedRelays.Contains(relayID)) return;
            progress.unlockedRelays.Add(relayID);
            ShowActivated();
            var world = FindObjectOfType<QuestAndWorldManager>();
            if (world) world.Status = "Relais aktiv. Der Tresor hat Strom.";
        }

        private void ShowActivated()
        {
            if (fogOfWarZone) fogOfWarZone.SetActive(false);
            if (statusBeacon) statusBeacon.color = Color.cyan;
        }
    }
}
