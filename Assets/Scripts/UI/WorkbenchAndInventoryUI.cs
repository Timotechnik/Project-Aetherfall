using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using UnityEngine;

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

        private void Update()
        {
            var input = GameInput.Current;
            if (!input || CampaignConversation.ConsumesInput || GetComponent<MainMenuAndPauseUI>().IsMenuOpen) return;
            if (input.Datapad || IsOpen && input.Pause) Toggle();
        }

        private void Toggle()
        {
            IsOpen = !IsOpen;
            MainMenuAndPauseUI.SetOverlayState(IsOpen);
        }

        private void OnGUI()
        {
            if (!IsOpen) return;

            var game = GameManager.Instance;
            var state = game.CurrentSave;
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 820f, Screen.height / 490f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float x = (Screen.width / scale - 720f) / 2f;
            float y = (Screen.height / scale - 425f) / 2f;
            GUI.Box(new Rect(x, y, 720, 425), "DATAPAD");
            if (GUI.Button(new Rect(x + 540, y + 35, 155, 32), "Schließen")) Toggle();
            if (GUI.Button(new Rect(x + 25, y + 35, 152, 32), "Werkbank")) selectedTab = 0;
            if (GUI.Button(new Rect(x + 188, y + 35, 153, 32),
                $"Lore ({state.collectedLogIds.Count+state.fieldArchiveIds.Count}/{StoryData.LoreEntries.Length+30})")) selectedTab = 1;
            if (GUI.Button(new Rect(x + 341, y + 35, 90, 32), "Sektoren")) selectedTab = 2;

            if (GUI.Button(new Rect(x + 438, y + 35, 95, 32), "Missionen")) selectedTab = 3;

            if (selectedTab == 0) DrawWorkshop(x, y, game);
            else if (selectedTab == 1) DrawLore(x, y, state);
            else if (selectedTab == 2)
            {
                if (GUI.Button(new Rect(x + 25, y + 82, 145, 30), "Weltkarte")) sectorPage = 0;
                if (GUI.Button(new Rect(x + 182, y + 82, 145, 30), "Siedlungen")) sectorPage = 1;
                if (GUI.Button(new Rect(x + 339, y + 82, 145, 30), "Relais und Tresore")) sectorPage = 2;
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
            GUI.matrix = previous;
        }

        private static void DrawWorkshop(float x, float y, GameManager game)
        {
            var state = game.CurrentSave;
            float damage = 1f + (state.weaponUpgradeLevel - 1 + state.plasmaUpgrades) * 0.25f;
            GUI.Label(new Rect(x + 25, y + 87, 670, 30), $"Upgrade-Kerne {state.upgradeCores} · Waffenstärke ×{damage:F2}");
            bool enabled = GUI.enabled;
            GUI.enabled = state.upgradeCores > 0;
            if (GUI.Button(new Rect(x + 25, y + 134, 450, 41), $"Plasma-Lauf · +25 % Schaden · Stufe {state.plasmaUpgrades}"))
            {
                state.plasmaUpgrades++;
                state.upgradeCores--;
                game.SaveProgress();
            }
            if (GUI.Button(new Rect(x + 25, y + 185, 450, 41), $"Anzug-Reaktor · +25 maximales Leben · Stufe {state.suitUpgrades}"))
            {
                state.suitUpgrades++;
                state.upgradeCores--;
                var player = PlayerController.Instance;
                if (player)
                {
                    player.maxHealth = 100f + state.suitUpgrades * 25f;
                    player.Heal(25f);
                }
                game.SaveProgress();
            }
            if (GUI.Button(new Rect(x + 25, y + 236, 450, 41), $"Kinetik-Kondensator · +35 % Wurfkraft · Stufe {state.gloveUpgrades}"))
            {
                state.gloveUpgrades++;
                state.upgradeCores--;
                game.SaveProgress();
            }
            GUI.enabled = enabled;
        }

        private void DrawLore(float x, float y, SaveData state)
        {
            var archives=FieldArchiveWorld.Instance;
            if (GUI.Button(new Rect(x+25,y+80,210,32),$"Alte Logs {state.collectedLogIds.Count}/{StoryData.LoreEntries.Length}"))
            { fieldLore=false;scrollPosition=Vector2.zero; }
            if (GUI.Button(new Rect(x+246,y+80,245,32),$"Feldarchive {archives?.FoundCount??0}/30"))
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
