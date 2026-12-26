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
        private Vector2 scrollPosition;

        private int upgradeChoice;
        private readonly GamepadMenuNavigation menuNavigation = new GamepadMenuNavigation();
        private Vector2 scrollPosition;
        private static readonly string[] UpgradeIds =
            { InventoryRules.PlasmaUpgradeId, InventoryRules.SuitUpgradeId, InventoryRules.GloveUpgradeId };

        private void Update()
        {
            if(!IsOpen&&Time.timeScale>0f)worldMap.RecordPosition();
            var input = GameInput.Current;
            if (!input || CampaignConversation.ConsumesInput || GetComponent<MainMenuAndPauseUI>().IsMenuOpen) return;
            var pad=GameInput.ActiveGamepad;
            if (input.Datapad || IsOpen && (input.Pause || (pad!=null&&pad.buttonEast.wasPressedThisFrame))) {Toggle();return;}
            if(!IsOpen||pad==null)return;
            GamepadMenuInput menuInput=menuNavigation.Read(pad);
            if(pad.leftShoulder.wasPressedThisFrame)selectedTab=(selectedTab+3)%4;
            if(pad.rightShoulder.wasPressedThisFrame)selectedTab=(selectedTab+1)%4;
            if(selectedTab==0)
            {
                if(menuInput.Up)upgradeChoice=(upgradeChoice+2)%3;
                if(menuInput.Down)upgradeChoice=(upgradeChoice+1)%3;
                if(pad.buttonSouth.wasPressedThisFrame)BuyUpgrade(GameManager.Instance,UpgradeIds[upgradeChoice]);
                if(menuInput.Left||menuInput.Right)
                {
                    var player=PlayerController.Instance;
                    var weapon=player?player.GetComponent<WeaponSystem>():null;
                    if(weapon)
                    {
                        int count=InventoryRules.WeaponCount;
                        int direction=menuInput.Left?-1:1;
                        var game=GameManager.Instance;
                        if(game)
                            for(int i=1;i<count;i++)
                            {
                                int index=(weapon.CurrentWeaponIndex+direction*i+count)%count;
                                if(!InventoryRules.IsUnlocked(game.CurrentSave,InventoryRules.WeaponId(index)))continue;
                                weapon.EquipWeapon(index);game.SaveProgress();break;
                            }
                    }
                }
            }
            if(selectedTab==1)
            {
                if(menuInput.Left||menuInput.Right){fieldLore=!fieldLore;scrollPosition=Vector2.zero;}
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

        internal bool TryReturnTarget(out Vector3 target)=>worldMap.TryReturnTarget(out target);

        private void OnDestroy(){worldMap.ReleaseOverhead();}

        private void Toggle()
        {
            menuNavigation.Reset(GameInput.ActiveGamepad);
            IsOpen = !IsOpen;
            if(!IsOpen)worldMap.ReleaseOverhead();
            else worldMap.PrepareOpen();
            MainMenuAndPauseUI.SetOverlayState(IsOpen);
        }

        private void OnGUI()
        {
            if (!IsOpen) return;

            var game = GameManager.Instance;
            var state = game.CurrentSave;
            InterfaceSurface.ShadeScreen();
            using var surface = new InterfaceSurface(765f, 475f);
            Rect panel = surface.Centered(720f, 425f);
            float x = panel.x;
            float y = panel.y;
            InterfaceSurface.Panel(panel, GameInput.ActiveGamepad!=null?"DATAPAD · L1/R1 Register · Kreis Schließen":"DATAPAD");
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

        private static void DrawWorkshop(float x, float y, GameManager game)
        {
            var state = game.CurrentSave;
            var player = PlayerController.Instance;
            var weapons = player ? player.GetComponent<WeaponSystem>() : null;
            float damage = 1f + (state.weaponUpgradeLevel - 1 + state.plasmaUpgrades) * 0.25f;
            int cores = InventoryRules.Quantity(state, InventoryRules.UpgradeCoreId);
            int tokens = InventoryRules.Quantity(state, InventoryRules.SupplyTokenId);
            GUI.Label(new Rect(x + 25, y + 82, 670, 22),
                $"Stufe {state.characterLevel} · XP {state.characterExperience} · {cores} Upgrade-Kerne · {tokens} Versorgungsmarken");
            GUI.Label(new Rect(x + 25, y + 105, 670, 22),
                $"Waffenstärke ×{damage:F2} · Plasma {state.plasmaUpgrades} · Anzug {state.suitUpgrades} · Kinetik {state.gloveUpgrades}");

            if(GameInput.ActiveGamepad!=null)InterfaceSurface.Fill(new Rect(x+16,y+134+48*upgradeChoice,4,41),InterfaceSurface.Accent);
            DrawUpgrade(x + 25, y + 134, game, InventoryRules.PlasmaUpgradeId, "Plasma-Lauf · +25 % Schaden", player);
            DrawUpgrade(x + 25, y + 182, game, InventoryRules.SuitUpgradeId, "Anzug-Reaktor · +25 maximales Leben", player);
            DrawUpgrade(x + 25, y + 230, game, InventoryRules.GloveUpgradeId, "Kinetik-Kondensator · +35 % Wurfkraft", player);

            GUI.Label(new Rect(x + 25, y + 276, 670, 22), "Ausrüstung · Waffe wählen");
            for (int index = 0; index < InventoryRules.WeaponCount; index++)
            {
                string weaponId = InventoryRules.WeaponId(index);
                bool unlocked = InventoryRules.IsUnlocked(state, weaponId);
                bool active = weapons && weapons.CurrentWeaponIndex == index;
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && unlocked && weapons;
                if (GUI.Button(new Rect(x + 25 + index * 130, y + 300, 124, 34),
                    (active ? "● " : "○ ") + InventoryRules.WeaponName(index)))
                {
                    weapons.EquipWeapon(index);
                    game.SaveProgress();
                }
                GUI.enabled = enabled;
            }
            if (weapons)
            {
                int index = weapons.CurrentWeaponIndex;
                GUI.Label(new Rect(x + 25, y + 340, 670, 22),
                    $"Munition {weapons.currentAmmo[index]}/{weapons.maxClipSize[index]} · Reserve {weapons.reserveAmmo[index]}");
            }
            GUI.Label(new Rect(x + 25, y + 365, 670, 22),
                $"Inventar · {InventoryRules.WeaponCount} Waffen · Anzug {InventoryRules.UpgradeLevel(state, InventoryRules.SuitUpgradeId)}/{InventoryRules.UpgradeMaxLevel(InventoryRules.SuitUpgradeId)} · Kinetik {InventoryRules.UpgradeLevel(state, InventoryRules.GloveUpgradeId)}/{InventoryRules.UpgradeMaxLevel(InventoryRules.GloveUpgradeId)}");
        }

        private static void DrawUpgrade(float x, float y, GameManager game, string id, string effect, PlayerController player)
        {
            var state = game.CurrentSave;
            int level = InventoryRules.UpgradeLevel(state, id);
            int max = InventoryRules.UpgradeMaxLevel(id);
            int cost = InventoryRules.UpgradeCost(state, id);
            bool maxed = level >= max;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !maxed && InventoryRules.Quantity(state, InventoryRules.UpgradeCoreId) >= cost;
            string label = maxed
                ? $"{effect} · MAX ({level})"
                : $"{effect} · Stufe {level}/{max} · {cost} Kern(e)";
            if (GUI.Button(new Rect(x, y, 450, 41), label))
            {
                BuyUpgrade(game,id);
            }
            GUI.enabled = enabled;
        }

        private static void BuyUpgrade(GameManager game,string id)
        {
            if(!game||!InventoryRules.TryUpgrade(game.CurrentSave,id))return;
            var player=PlayerController.Instance;
            if(id==InventoryRules.SuitUpgradeId&&player)
            {
                player.maxHealth=100f+game.CurrentSave.suitUpgrades*25f;
                player.Heal(25f);
            }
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
