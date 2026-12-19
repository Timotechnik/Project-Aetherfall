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
        private WorkbenchAndInventoryUI datapad;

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
            var campaign = CampaignDirector.Instance;
            if (!game || !game.HasStarted || !player || !campaign || Time.timeScale == 0f) return;

            using var surface = new InterfaceSurface(1120f, 630f);
            GUIStyle text = InterfaceSurface.Text();
            bool compact = PlayerPrefs.GetInt(InterfaceSurface.CompactHudKey, 0) != 0;
            var settlements = SettlementWorld.Instance;
            var services = WorldLifeServices.Instance;
            string localPrompt = settlements ? settlements.NearbyPrompt : null;
            if (string.IsNullOrEmpty(localPrompt) && services) localPrompt = services.NearbyPrompt;

            if(!weapons)weapons=player.GetComponent<WeaponSystem>();
            if(!glove)glove=player.GetComponent<KineticGlove>();
            if(!datapad)datapad=FindObjectOfType<WorkbenchAndInventoryUI>();
            if(datapad&&datapad.IsOpen)return;
            Vector3 returnTarget=Vector3.zero;
            bool returning=datapad&&datapad.TryReturnTarget(out returnTarget);
            DrawMission(surface, text, player, campaign);
            if(returning)DrawNavigation(surface,player,returnTarget);
            else if(campaign.SceneObjective)DrawNavigation(surface,player,campaign.SceneObjective.Marker);
            DrawSuit(surface.Width, text, player);

            var town = settlements ? settlements.Tracked : null;
            if (town != null)
            {
                InterfaceSurface.Panel(new Rect(15f, 124f, 320f, 54f), "SIEDLUNG");
                GUI.Label(new Rect(27f, 150f, 296f, 24f),
                    $"{town.Name}", text);
                if(!returning&&!campaign.SceneObjective)DrawNavigation(surface,player,town.Center);
            }

            float right = surface.Width - 263f;
            if (FieldArchiveWorld.Instance && FieldArchiveWorld.Instance.SignalNearby)
            {
                InterfaceSurface.Panel(new Rect(right, 135f, 248f, 54f), "ERKUNDUNG");
                GUI.Label(new Rect(right + 12f, 161f, 224f, 24f), "Schwaches Datensignal in der Nähe", text);
            }
            if (!compact)
            {
                InterfaceSurface.Panel(new Rect(right, 200f, 248f, services ? 96f : 74f), "SEKTOR 09");
                GUI.Label(new Rect(right + 12f, 226f, 224f, 24f),
                    DynamicWeatherAndZones.Clock + " · " + DynamicWeatherAndZones.WeatherLabel, text);
                if (services)
                    GUI.Label(new Rect(right + 12f, 250f, 224f, 21f),
                        $"{InventoryRules.Quantity(game.CurrentSave,InventoryRules.SupplyTokenId)} Marken · Hilfe {services.CompletedCount}/10", text);
                GUI.Label(new Rect(right+12f,services?274f:250f,224f,21f),
                    $"Stufe {game.CurrentSave.characterLevel} · {game.CurrentSave.characterExperience} XP · {InventoryRules.Quantity(game.CurrentSave,InventoryRules.UpgradeCoreId)} Kerne",text);
                string civilian = SettlementLife.Instance ? SettlementLife.Instance.NearbyDescription : null;
                if (string.IsNullOrEmpty(civilian) && CivilianTraffic.Instance) civilian = CivilianTraffic.Instance.NearbyDescription;
                if (!string.IsNullOrEmpty(civilian) && string.IsNullOrEmpty(localPrompt))
                    GUI.Label(new Rect(27f, 189f, 296f, 58f), civilian, text);
            }

            Vector2 aimPoint = surface.FromViewport(new Vector3(.5f, .5f, 0f));
            if(!player.IsInVehicle)
            {
                Color reticle=glove&&glove.IsHoldingObject?InterfaceSurface.Accent:new Color(1f,1f,1f,.85f);
                InterfaceSurface.Fill(new Rect(aimPoint.x-10f,aimPoint.y-1f,6f,2f),reticle);
                InterfaceSurface.Fill(new Rect(aimPoint.x+4f,aimPoint.y-1f,6f,2f),reticle);
                InterfaceSurface.Fill(new Rect(aimPoint.x-1f,aimPoint.y-10f,2f,6f),reticle);
                InterfaceSurface.Fill(new Rect(aimPoint.x-1f,aimPoint.y+4f,2f,6f),reticle);
            }
            var objective = campaign.SceneObjective;
            if (objective && string.IsNullOrEmpty(localPrompt)) localPrompt = objective.Prompt ?? campaign.Objective?.Instruction;
            if (!string.IsNullOrEmpty(localPrompt))
                DrawMessage(surface, surface.Height * .65f, "AKTION", localPrompt,
                    Application.isMobilePlatform ? 395f : 535f, 65f);

            var archon = objective ? objective.Archon : null;
            if (archon && archon.Fighting)
            {
                float width = Mathf.Min(460f, surface.Width - 690f);
                float left = (surface.Width - width) * .5f;
                InterfaceSurface.Panel(new Rect(left, 185f, width, 59f), "ARCHON");
                GUI.Label(new Rect(left + 8f, 209f, width - 16f, 27f), archon.Status,
                    InterfaceSurface.Text(16, TextAnchor.MiddleCenter));
            }
            var history = EnvironmentStoryWorld.Instance;
            if (game.SaveFailed)
                DrawMessage(surface, 21f, "SPEICHERFEHLER", "Fortschritt noch nicht gesichert. Im Pausenmenü erneut speichern.",
                    Mathf.Min(620f, surface.Width - 680f), 116f);
            else if (!string.IsNullOrEmpty(game.ActiveBannerText))
                DrawMessage(surface, 21f, "NACHRICHT", game.ActiveBannerText, Mathf.Min(620f, surface.Width - 680f), 116f);
            else if (!compact && history && history.Nearby != null && history.Discovered(history.Nearby))
            {
                var record = history.Nearby;
                DrawMessage(surface, 21f, record.Title, history.CurrentText(record), Mathf.Min(490f, surface.Width - 680f), 116f);
            }
        }

        private static void DrawMission(InterfaceSurface surface, GUIStyle text, PlayerController player, CampaignDirector campaign)
        {
            var mission = campaign.TrackedMission;
            var objective = campaign.Objective;
            var sceneObjective = campaign.SceneObjective;
            InterfaceSurface.Panel(new Rect(15f, 15f, 320f, 100f), mission == null ? "MISSIONEN" : campaign.Catalog.Chapters[mission.Chapter]);
            string title = mission?.Title ?? "Keine Mission ausgewählt";
            GUI.Label(new Rect(27f, 41f, 296f, 38f), title, InterfaceSurface.Text(16));
            if (mission != null && objective != null && sceneObjective)
            {
                GUI.Label(new Rect(27f, 80f, 296f, 33f),
                    $"Ziel {campaign.TrackedStep + 1}/{mission.Objectives.Count} · {objective.Site.Name}", text);
            }
            else
            {
                string hint = Application.isMobilePlatform ? "Datapad antippen · Missionen" : "Tab · Datapad öffnen";
                GUI.Label(new Rect(27f, 80f, 296f, 24f), hint, text);
            }
        }

        private void DrawSuit(float width, GUIStyle text, PlayerController player)
        {
            float x = width - 263f;
            InterfaceSurface.Panel(new Rect(x,15f,248f,110f),"KINETIK-ANZUG");
            float health=player.maxHealth>0f?Mathf.Clamp01(player.currentHealth/player.maxHealth):0f;
            float energy=Mathf.Clamp01(player.suitEnergy/100f);
            Color healthColor=health<.25f?new Color(1f,.42f,.32f):new Color(.45f,.9f,.62f);
            GUI.Label(new Rect(x+12f,39f,110f,20f),$"LP {player.currentHealth:0}/{player.maxHealth:0}",text);
            GUI.Label(new Rect(x+128f,39f,108f,20f),$"Energie {player.suitEnergy:0}%",text);
            InterfaceSurface.Fill(new Rect(x+12f,61f,108f,6f),new Color(.2f,.3f,.35f));
            InterfaceSurface.Fill(new Rect(x+128f,61f,108f,6f),new Color(.2f,.3f,.35f));
            InterfaceSurface.Fill(new Rect(x+12f,61f,108f*health,6f),healthColor);
            InterfaceSurface.Fill(new Rect(x+128f,61f,108f*energy,6f),InterfaceSurface.Accent);
            if(weapons)
            {
                int index=(int)weapons.currentWeapon;
                if(index>=0&&index<weapons.currentAmmo.Length&&index<weapons.reserveAmmo.Length)
                {
                    GUI.Label(new Rect(x+12f,72f,132f,24f),weapons.currentWeapon.ToString(),text);
                    var ammoStyle=InterfaceSurface.Text(18,TextAnchor.MiddleRight);
                    ammoStyle.normal.textColor=weapons.currentAmmo[index]==0?new Color(1f,.45f,.32f):Color.white;
                    GUI.Label(new Rect(x+144f,69f,92f,28f),weapons.AmmoLabel,ammoStyle);
                }
            }
            if(weapons && weapons.Reloading)
            {
                float elapsed = Mathf.Clamp01((Time.time-weapons.ReloadStarted)/weapons.ReloadDuration);
                InterfaceSurface.Fill(new Rect(x+12f,103f,224f*elapsed,5f),InterfaceSurface.Accent);
            }
            else if(glove&&glove.IsHoldingObject)
                GUI.Label(new Rect(x+12f,98f,224f,23f),"KINETIK · Objekt gehalten",text);
            else if(player.IsInVehicle)
                GUI.Label(new Rect(x+12f,98f,224f,23f),"FAHRZEUG · Steuerung aktiv",text);
        }

        private static string Heading(PlayerController player, Vector3 direction)
        {
            float angle = Vector3.SignedAngle(player.transform.forward, Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
            return Mathf.Abs(angle) <= 15f ? "voraus" : Mathf.Abs(angle) >= 150f ? "hinter dir" : angle < 0f ? "links" : "rechts";
        }

        private static void DrawNavigation(InterfaceSurface surface,PlayerController player,Vector3 target)
        {
            Vector3 delta=target-player.transform.position;
            var camera=Camera.main;
            Vector3 forward=Vector3.ProjectOnPlane(camera?camera.transform.forward:player.transform.forward,Vector3.up);
            if(forward.sqrMagnitude<.001f)forward=Vector3.ProjectOnPlane(player.transform.forward,Vector3.up);
            if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
            forward.Normalize();
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            Vector3 local=new Vector3(Vector3.Dot(delta,right),delta.y,Vector3.Dot(delta,forward));
            float angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            Vector2 center=new Vector2(surface.Width*.5f,surface.Height-95f);
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(angle,center);
            GUI.Label(new Rect(center.x-18,center.y-18,36,36),"▲",InterfaceSurface.Text(30,TextAnchor.MiddleCenter));
            GUI.matrix=matrix;
            GUI.Label(new Rect(center.x-55,center.y+18,110,24),$"{delta.magnitude:F0} m",InterfaceSurface.Text(16,TextAnchor.MiddleCenter));
        }

        private static void DrawMessage(InterfaceSurface surface, float y, string title, string body, float width, float maxTextHeight)
        {
            float x = (surface.Width - width) / 2f;
            var style = InterfaceSurface.Text(15);
            float height = Mathf.Min(maxTextHeight, style.CalcHeight(new GUIContent(body), width - 24f));
            InterfaceSurface.Panel(new Rect(x, y, width, height + 42f), title);
            GUI.Label(new Rect(x + 12f, y + 29f, width - 24f, height + 5f), body, style);
        }
    }
}