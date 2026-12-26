using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.UI
{
    public class GameHUD : MonoBehaviour
    {
        private WeaponSystem weapons;
        private KineticGlove glove;

        private void Start()
        {
            var player = PlayerController.Instance;
            if (!player) return;
            weapons = player.GetComponent<WeaponSystem>();
            glove = player.GetComponent<KineticGlove>();
        }

        private void OnGUI()
        {
            var game = GameManager.Instance;
            var player = PlayerController.Instance;
            if (!game || !player || Time.timeScale == 0f) return;
            var save = game.CurrentSave;
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            var campaign = CampaignDirector.Instance;
            var mission = campaign.TrackedMission;
            var settlements = SettlementWorld.Instance;
            string localPrompt = settlements ? settlements.NearbyPrompt : null;
            if(string.IsNullOrEmpty(localPrompt)&&WorldLifeServices.Instance)localPrompt=WorldLifeServices.Instance.NearbyPrompt;
            GUI.Box(new Rect(15, 15, 305, 96), mission == null ? "SEKTOR 09" : campaign.Catalog.Chapters[mission.Chapter]);
            string title = mission?.Title ?? "Hauptgeschichte abgeschlossen";
            GUI.Label(new Rect(24, 39, 289, 20), title);
            var objective = campaign.SceneObjective;
            if (objective)
            {
                Vector3 direction = objective.Marker - player.transform.position;
                float angle = Vector3.SignedAngle(player.transform.forward, Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
                string heading = Mathf.Abs(angle) <= 15f ? "voraus" : Mathf.Abs(angle) >= 150f ? "hinter dir" : angle < 0f ? "links" : "rechts";
                GUI.Label(new Rect(24, 60, 289, 20),
                    $"{campaign.Objective.Site.Name} · {Mathf.RoundToInt(direction.magnitude)} m · {heading}");
                GUI.Label(new Rect(24, 79, 289, 20), $"Ziel {campaign.TrackedStep + 1}/{mission.Objectives.Count} · Tab / Datapad");
                Vector3 marker = player.playerCamera.WorldToViewportPoint(objective.Marker + Vector3.up * 2.8f);
                if (marker.z > 3f && marker.z < 300f && marker.x > 0.19f && marker.x < 0.81f && marker.y > 0.15f && marker.y < 0.83f)
                {
                    var color = GUI.color;
                    GUI.color = new Color(0.82f, 0.95f, 1f, 0.95f);
                    GUI.Box(new Rect(marker.x * width - 19f, (1f - marker.y) * height - 19f, 38f, 30f), "◇");
                    GUI.color = color;
                }
                string instruction = localPrompt ?? objective.Prompt ?? campaign.Objective.Instruction;
                float maxWidth = Mathf.Min(width - 30f, 560);
                GUI.Box(new Rect((width - maxWidth) / 2f, height * 0.69f, maxWidth, 46), "");
                GUI.Label(new Rect((width - maxWidth) / 2f + 10, height * 0.69f + 4f, maxWidth - 20f, 38f),
                    instruction, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true });
            }
            else
            {
                GUI.Label(new Rect(24, 62, 289, 20), "Im Datapad stehen weitere Nebenmissionen.");
                if (!string.IsNullOrEmpty(localPrompt))
                    GUI.Box(new Rect(width / 2f - 230f, height * 0.69f, 460f, 46f), "");
                if(!string.IsNullOrEmpty(localPrompt))GUI.Label(new Rect(width / 2f - 220f,height*.69f+4,440f,38f),localPrompt,new GUIStyle(GUI.skin.label){wordWrap=true,alignment=TextAnchor.MiddleCenter});
            }

            var trackedTown = settlements ? settlements.Tracked : null;
            if (trackedTown != null)
            {
                Vector3 toTown = trackedTown.Center - player.transform.position;
                float angle = Vector3.SignedAngle(player.transform.forward, Vector3.ProjectOnPlane(toTown, Vector3.up), Vector3.up);
                string direction = Mathf.Abs(angle) <= 15f ? "voraus" : Mathf.Abs(angle) >= 150f ? "hinter dir" : angle < 0f ? "links" : "rechts";
                GUI.Box(new Rect(15, 117, 305, 27),
                    $"{trackedTown.Name} · {Mathf.RoundToInt(toTown.magnitude)} m · {direction}");
                Vector3 marker = player.playerCamera.WorldToViewportPoint(trackedTown.Center + Vector3.up * 5f);
                if (marker.z > 18f && marker.z < 300f && marker.x > 0.12f && marker.x < 0.88f && marker.y > 0.15f && marker.y < 0.83f)
                {
                    var color = GUI.color;
                    GUI.color = new Color(0.8f, 1f, 0.72f);
                    GUI.Box(new Rect(marker.x * width - 18f, (1f - marker.y) * height - 19f, 36f, 30f), "◎");
                    GUI.color = color;
                }
            }

            GUI.Box(new Rect(width - 245, 15, 230, 89), "KINETIK-ANZUG");
            GUI.Label(new Rect(width - 235, 39, 220, 20), $"Stufe {save.characterLevel} · Leben {player.currentHealth:0}/{player.maxHealth:0} · Energie {player.suitEnergy:0} %");
            if (weapons)
            {
                int index = (int)weapons.currentWeapon;
                GUI.Label(new Rect(width - 235, 59, 220, 20), $"{weapons.currentWeapon} · {weapons.currentAmmo[index]}/{weapons.reserveAmmo[index]}");
            }
            if (glove && glove.IsHoldingObject)
                GUI.Label(new Rect(width - 235, 79, 220, 20), "Handschuh hält ein Objekt");

            if (FieldArchiveWorld.Instance && FieldArchiveWorld.Instance.SignalNearby)
                GUI.Box(new Rect(width - 245, 111, 230, 29), "Schwaches Datensignal in der Nähe");
            GUI.Label(new Rect(width / 2f - 4f, height / 2f - 10f, 18, 20), "+");
            GUI.Box(new Rect(width-245,145,230,25),DynamicWeatherAndZones.Clock+" · "+DynamicWeatherAndZones.WeatherLabel);
            if(WorldLifeServices.Instance)GUI.Box(new Rect(width-245,174,230,25),"Versorgung: "+InventoryRules.Quantity(save,InventoryRules.SupplyTokenId)+" Marken · Kerne "+InventoryRules.Quantity(save,InventoryRules.UpgradeCoreId)+" · Hilfe "+WorldLifeServices.Instance.CompletedCount+"/10");
            string civilian=SettlementLife.Instance?SettlementLife.Instance.NearbyDescription:null;
            if(string.IsNullOrEmpty(civilian)&&CivilianTraffic.Instance)civilian=CivilianTraffic.Instance.NearbyDescription;
            if(!string.IsNullOrEmpty(civilian)&&string.IsNullOrEmpty(localPrompt))
                GUI.Box(new Rect(15,152,305,48),civilian);
            if (!string.IsNullOrEmpty(game.ActiveBannerText))
            {
                float bannerWidth = Mathf.Min(width - 36f, 650f);
                float left = (width - bannerWidth) / 2f;
                float bannerY = trackedTown == null ? 120f : 153f;
                GUI.Box(new Rect(left, bannerY, bannerWidth, 73), "NACHRICHT");
                GUI.Label(new Rect(left + 15, bannerY + 27f, bannerWidth - 30, 43), game.ActiveBannerText,
                    new GUIStyle(GUI.skin.label) { wordWrap = true });
            }
            var history=EnvironmentStoryWorld.Instance;
            if(history && history.Nearby!=null && history.Discovered(history.Nearby) && !CampaignConversation.ConsumesInput &&
                string.IsNullOrEmpty(game.ActiveBannerText))
            {
                var record=history.Nearby;
                float panelWidth=Mathf.Min(width-40,490);
                float left=(width-panelWidth)/2f;
                float top=trackedTown==null?122f:152f;
                var style=new GUIStyle(GUI.skin.label){wordWrap=true};
                string body=record.Title+"\n"+history.CurrentText(record);
                float h=style.CalcHeight(new GUIContent(body),panelWidth-22);
                GUI.Box(new Rect(left,top,panelWidth,h+34),"ORTSGESCHICHTE");
                GUI.Label(new Rect(left+11,top+24,panelWidth-22,h),body,style);
            }
            GUI.matrix = previous;
        }
    }
}
