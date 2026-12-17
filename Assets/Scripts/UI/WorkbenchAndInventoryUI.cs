using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherfall.UI
{
    [DefaultExecutionOrder(-140)]
    public class WorkbenchAndInventoryUI : MonoBehaviour
    {
        private readonly SettlementDirectory settlements = new SettlementDirectory();
        private int sectorPage;
        private readonly WorldMapView worldMap = new WorldMapView();
        public bool IsOpen { get; private set; }
        private int selectedTab;
        private bool fieldLore;
        private int upgradeChoice;
        private Vector2 scrollPosition;

        private void Update()
        {
            if(!IsOpen&&Time.timeScale>0f)worldMap.RecordPosition();
            var input = GameInput.Current;
            if (!input || CampaignConversation.ConsumesInput || GetComponent<MainMenuAndPauseUI>().IsMenuOpen) return;
            var pad=Gamepad.current;
            if (input.Datapad || IsOpen && (input.Pause || (pad!=null&&pad.buttonEast.wasPressedThisFrame))) {Toggle();return;}
            if(!IsOpen||pad==null)return;
            if(pad.leftShoulder.wasPressedThisFrame)selectedTab=(selectedTab+3)%4;
            if(pad.rightShoulder.wasPressedThisFrame)selectedTab=(selectedTab+1)%4;
            if(selectedTab==0)
            {
                if(pad.dpad.up.wasPressedThisFrame)upgradeChoice=(upgradeChoice+2)%3;
                if(pad.dpad.down.wasPressedThisFrame)upgradeChoice=(upgradeChoice+1)%3;
                if(pad.buttonSouth.wasPressedThisFrame)BuyUpgrade(GameManager.Instance,upgradeChoice);
            }
            if(selectedTab==1)
            {
                if(pad.dpad.left.wasPressedThisFrame||pad.dpad.right.wasPressedThisFrame){fieldLore=!fieldLore;scrollPosition=Vector2.zero;}
                scrollPosition.y=Mathf.Max(0,scrollPosition.y-pad.rightStick.ReadValue().y*260f*Time.unscaledDeltaTime);
            }
            if(selectedTab==3)GetComponent<CampaignJournal>().ReadController(pad);
            if(selectedTab==2)
            {
                if(pad.leftTrigger.wasPressedThisFrame)sectorPage=(sectorPage+2)%3;
                if(pad.rightTrigger.wasPressedThisFrame)sectorPage=(sectorPage+1)%3;
                if(sectorPage==0)worldMap.ReadController(pad);
                else if(sectorPage==1)settlements.ReadController(pad);
            }
        }

        private void OnDestroy(){worldMap.ReleaseOverhead();}

        private void Toggle()
        {
            IsOpen = !IsOpen;
            if(!IsOpen)worldMap.ReleaseOverhead();
            MainMenuAndPauseUI.SetOverlayState(IsOpen);
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                var player=PlayerController.Instance;
                var activeGame=GameManager.Instance;
                if(player&&activeGame&&activeGame.HasStarted&&Time.timeScale>0f&&worldMap.TryReturnTarget(out Vector3 target))
                {
                    using var navigationSurface=new InterfaceSurface(960f,540f);
                    Vector3 delta=target-player.transform.position;
                    Vector3 local=player.transform.InverseTransformDirection(delta);
                    float angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
                    string direction=Mathf.Abs(angle)<25f?"Geradeaus":Mathf.Abs(angle)>155f?"Umkehren":angle>0?"Rechts":"Links";
                    string height=delta.y>1.5f?" · höher":delta.y< -1.5f?" · tiefer":"";
                    Rect hint=new Rect((navigationSurface.Width-280f)*.5f,navigationSurface.Height-95f,280f,58f);
                    InterfaceSurface.Panel(hint,"RÜCKWEG");
                    GUI.Label(new Rect(hint.x+12,hint.y+26,256,26),$"{direction} · {delta.magnitude:F1} m{height}",InterfaceSurface.Text(15,TextAnchor.MiddleCenter));
                }
                return;
            }

            var game = GameManager.Instance;
            var state = game.CurrentSave;
            InterfaceSurface.ShadeScreen();
            using var surface = new InterfaceSurface(765f, 475f);
            Rect panel = surface.Centered(720f, 425f);
            float x = panel.x;
            float y = panel.y;
            InterfaceSurface.Panel(panel, Gamepad.current!=null?"DATAPAD · L1/R1 Register · Kreis Schließen":"DATAPAD");
            if (GUI.Button(new Rect(x + 551, y + 34, 144, 37), "Schließen"))
            {
                Toggle();
                return;
            }
            if (InterfaceSurface.Tab(new Rect(x + 25, y + 34, 126, 37), "Werkbank", selectedTab == 0)) selectedTab = 0;
            if (InterfaceSurface.Tab(new Rect(x + 160, y + 34, 126, 37), "Lore", selectedTab == 1)) selectedTab = 1;
            if (InterfaceSurface.Tab(new Rect(x + 295, y + 34, 116, 37), "Sektoren", selectedTab == 2)) selectedTab = 2;
            if (InterfaceSurface.Tab(new Rect(x + 420, y + 34, 122, 37), "Missionen", selectedTab == 3)) selectedTab = 3;

            if (selectedTab == 0) DrawWorkshop(x, y, game);
            else if (selectedTab == 1) DrawLore(x, y, state);
            else if (selectedTab == 2)
            {
                if (InterfaceSurface.Tab(new Rect(x + 25, y + 82, 145, 30), "Weltkarte", sectorPage == 0)) sectorPage = 0;
                if (InterfaceSurface.Tab(new Rect(x + 182, y + 82, 145, 30), "Siedlungen", sectorPage == 1)) sectorPage = 1;
                if (InterfaceSurface.Tab(new Rect(x + 339, y + 82, 145, 30), "Relais und Tresore", sectorPage == 2)) sectorPage = 2;
                if (sectorPage == 0) worldMap.Draw(x + 25, y + 115);
                else if (sectorPage == 1) settlements.Draw(x + 25, y + 128);
                else
                {
                    GUI.Label(new Rect(x + 25, y + 127, 665, 27), $"Tresore {state.vaultsOpened}/3");
                    for (int i = 0; i < 6; i++)
                    {
                        string status = state.activeRelayIds.Contains(i) ? "synchronisiert" : "offen";
                        GUI.Label(new Rect(x + 25, y + 162 + i * 31, 660, 26), $"Sektor-Relais {i + 1:00} · {status}");
                    }
                }
            }
            else GetComponent<CampaignJournal>().Draw(x, y);
        }

        private void DrawWorkshop(float x, float y, GameManager game)
        {
            var state = game.CurrentSave;
            float damage = 1f + (state.weaponUpgradeLevel - 1 + state.plasmaUpgrades) * 0.25f;
            GUI.Label(new Rect(x + 25, y + 87, 670, 30), $"Upgrade-Kerne {state.upgradeCores} · Waffenstärke ×{damage:F2}");
            if(Gamepad.current!=null)InterfaceSurface.Fill(new Rect(x+16,y+134+51*upgradeChoice,4,41),InterfaceSurface.Accent);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && state.upgradeCores > 0;
            if (GUI.Button(new Rect(x + 25, y + 134, 450, 41), $"Plasma-Lauf · +25 % Schaden · Stufe {state.plasmaUpgrades}")) BuyUpgrade(game,0);
            GUI.enabled = enabled && state.upgradeCores > 0;
            if (GUI.Button(new Rect(x + 25, y + 185, 450, 41), $"Anzug-Reaktor · +25 maximales Leben · Stufe {state.suitUpgrades}")) BuyUpgrade(game,1);
            GUI.enabled = enabled && state.upgradeCores > 0;
            if (GUI.Button(new Rect(x + 25, y + 236, 450, 41), $"Kinetik-Kondensator · +35 % Wurfkraft · Stufe {state.gloveUpgrades}")) BuyUpgrade(game,2);
            GUI.enabled = enabled;
            InterfaceSurface.Panel(new Rect(x+490,y+134,205,143),"AUSRÜSTUNG");
            var player=PlayerController.Instance;
            var weapon=player?player.GetComponent<WeaponSystem>():null;
            var style=InterfaceSurface.Text(14);
            GUI.Label(new Rect(x+502,y+162,181,40),weapon?weapon.currentWeapon.ToString():"Keine Waffe aktiv",style);
            if(weapon)
            {
                int index=(int)weapon.currentWeapon;
                if(index>=0&&index<weapon.currentAmmo.Length&&index<weapon.reserveAmmo.Length)
                    GUI.Label(new Rect(x+502,y+204,181,24),$"Munition {weapon.currentAmmo[index]}/{weapon.reserveAmmo[index]}",style);
            }
            GUI.Label(new Rect(x+502,y+234,181,24),$"Kerne: {state.upgradeCores}",style);
            InterfaceSurface.Panel(new Rect(x+25,y+292,670,106),"RESSOURCEN UND BEDIENUNG");
            GUI.Label(new Rect(x+37,y+320,646,24),$"Versorgungsmarken: {state.supplyTokens} · Anzugstufe: {state.suitUpgrades} · Kinetikstufe: {state.gloveUpgrades}",style);
            GUI.Label(new Rect(x+37,y+350,646,40),Gamepad.current!=null?"Steuerkreuz: Upgrade wählen · Kreuz: kaufen · L1/R1: Register":"Upgrade auswählen, um einen verfügbaren Kern einzusetzen.",style);
        }

        private static void BuyUpgrade(GameManager game,int choice)
        {
            if(!game)return;
            var state=game.CurrentSave;
            if(state.upgradeCores<=0)return;
            if(choice==0)state.plasmaUpgrades++;
            else if(choice==1)
            {
                state.suitUpgrades++;
                var player=PlayerController.Instance;
                if(player){player.maxHealth=100f+25f*state.suitUpgrades;player.Heal(25f);}
            }
            else if(choice==2)state.gloveUpgrades++;
            else return;
            state.upgradeCores--;
            game.SaveProgress();
        }

        private void DrawLore(float x, float y, SaveData state)
        {
            var archives=FieldArchiveWorld.Instance;
            if (InterfaceSurface.Tab(new Rect(x+25,y+80,210,32),$"Alte Logs {state.collectedLogIds.Count}/{StoryData.LoreEntries.Length}",!fieldLore))
            { fieldLore=false;scrollPosition=Vector2.zero; }
            if (InterfaceSurface.Tab(new Rect(x+246,y+80,245,32),$"Feldarchive {archives?.FoundCount??0}/30",fieldLore))
            { fieldLore=true;scrollPosition=Vector2.zero; }
            if(fieldLore)
            {
                if(!archives)return;
                var textStyle=new GUIStyle(GUI.skin.label){wordWrap=true};
                var content=new System.Collections.Generic.List<string>();
                foreach(var e in archives.Entries)
                    if(archives.Found(e))content.Add(e.Title+" · "+e.Hint+"\n"+e.Body);
                if(content.Count==0)content.Add("Noch kein Feldarchiv gefunden. Achte beim Erkunden abseits der Wege auf schwache Datensignale.");
                float total=0;
                foreach(string s in content)total+=textStyle.CalcHeight(new GUIContent(s),610)+12;
                scrollPosition=GUI.BeginScrollView(new Rect(x+25,y+124,665,272),scrollPosition,new Rect(0,0,635,Mathf.Max(270,total)));
                float top=0;
                foreach(string s in content)
                {
                    float h=textStyle.CalcHeight(new GUIContent(s),610);
                    GUI.Label(new Rect(8,top,610,h),s,textStyle);
                    top+=h+12;
                }
                GUI.EndScrollView();
                return;
            }
            if(state.collectedLogIds.Count==0)
            {
                GUI.Label(new Rect(x+25,y+124,665,30),"Noch keine Daten-Logs geborgen.");
                return;
            }
            scrollPosition = GUI.BeginScrollView(new Rect(x + 25, y + 124, 665, 272), scrollPosition,
                new Rect(0, 0, 635, Mathf.Max(270, state.collectedLogIds.Count * 64)));
            var style = new GUIStyle(GUI.skin.label) { wordWrap = true };
            for (int i = 0; i < state.collectedLogIds.Count; i++)
            {
                int id = state.collectedLogIds[i];
                if (id >= 0 && id < StoryData.LoreEntries.Length)
                    GUI.Label(new Rect(8, i * 64, 610, 62), StoryData.LoreEntries[id], style);
            }
            GUI.EndScrollView();
        }
    }
}