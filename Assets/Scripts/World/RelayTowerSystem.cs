using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using UnityEngine;

namespace Aetherfall.World
{
    public class RelayTowerSystem : MonoBehaviour
    {
        public int relayId;
        public Vector3 activationPoint;
        public string sectorName = "Sektor-Relais";

        private void Start()
        {
            if (GameManager.Instance.CurrentSave.activeRelayIds.Contains(relayId)) MarkActivated();
        }

        private void Update()
        {
            var player = PlayerController.Instance;
            var input = GameInput.Current;
            if (!player || player.IsInVehicle || !input || !input.Interact || Time.timeScale == 0f ||
                CampaignConversation.ConsumesInput ||
                Vector3.Distance(activationPoint, player.transform.position) > 2.2f) return;

            var game = GameManager.Instance;
            var save = game.CurrentSave;
            if (save.activeRelayIds.Contains(relayId)) return;
            input.ConsumeInteraction();
            save.activeRelayIds.Add(relayId);
            int cores=InventoryRules.Quantity(save,InventoryRules.UpgradeCoreId);
            InventoryRules.Add(save,InventoryRules.UpgradeCoreId,2);
            int gained=InventoryRules.Quantity(save,InventoryRules.UpgradeCoreId)-cores;
            game.ShowStoryBanner(sectorName + " synchronisiert. "+
                (gained>0?"+"+gained+" Upgrade-Kerne":"Kernlager voll")+" und Kartendaten.", 6f);
            game.SaveProgress();
            ProceduralAudioManager.Instance?.PlayLogPickup();
            MarkActivated();
        }

        private void MarkActivated()
        {
            WorldVisuals.SetColor(GetComponent<Renderer>(), Color.green);
            enabled = false;
        }
    }
}
