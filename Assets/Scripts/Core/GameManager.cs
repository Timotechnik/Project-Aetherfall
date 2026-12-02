using Aetherfall.Audio;
using Aetherfall.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherfall.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public SaveData CurrentSave { get; private set; }
        public string ActiveBannerText { get; private set; } = "";
        public bool HasStarted { get; private set; }
        private float bannerTimer;
        private bool reloadInProgress;

        private void Awake()
        {
            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            CurrentSave = SaveSystem.Load();
            ShowCurrentMission();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (!HasStarted || Time.timeScale == 0f || reloadInProgress) return;
            CurrentSave.playTimeSeconds += Time.deltaTime;
            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.deltaTime;
                if (bannerTimer <= 0f) ActiveBannerText = "";
            }
            if (Input.GetKeyDown(KeyCode.F5)) SaveProgress();
        }

        public void ContinueCampaign() => HasStarted = true;
        public void NewCampaign()
        {
            CurrentSave = new SaveData();
            HasStarted = true;
            SaveSystem.Save(CurrentSave);
            ShowCurrentMission();
            ReloadWorld();
        }

        public void ShowStoryBanner(string text, float duration = 6f)
        {
            ActiveBannerText = text;
            bannerTimer = duration;
        }

        private void ShowCurrentMission()
        {
            var mission = StoryData.Missions[CurrentSave.currentAct - 1];
            ShowStoryBanner(mission.Title + ": " + mission.CutsceneDialog, 12f);
        }

        public bool ActivateMission(int act)
        {
            if (CurrentSave.campaignCompleted || CurrentSave.currentAct != act) return false;
            if (act == StoryData.Missions.Count)
            {
                if (!CurrentSave.bossEncounterStarted)
                {
                    CurrentSave.bossEncounterStarted = true;
                    ShowStoryBanner("ARCHON-KERN AKTIV. Erreiche das Zentrum des Monolithen.", 9f);
                    SaveProgress();
                }
            }
            else
            {
                CurrentSave.currentAct++;
                ShowCurrentMission();
                SaveProgress();
            }
            return true;
        }

        public void CompleteCampaign()
        {
            if (!CurrentSave.bossEncounterStarted || CurrentSave.campaignCompleted) return;
            CurrentSave.campaignCompleted = true;
            string result = CurrentSave.deathsCount == 0 ? "Perfekter Lauf (0 Tode)." : $"Tode: {CurrentSave.deathsCount}";
            ShowStoryBanner("MONOLITH-KERN ZERSTÖRT. Kampagne abgeschlossen. " + result, 15f);
            SaveProgress();
        }

        public void RegisterLoreFound(int index)
        {
            if (index < 0 || index >= StoryData.LoreEntries.Length || CurrentSave.collectedLogIds.Contains(index)) return;
            CurrentSave.collectedLogIds.Add(index);
            CurrentSave.loreCollected = CurrentSave.collectedLogIds.Count;
            ShowStoryBanner("DATEN-LOG: " + StoryData.LoreEntries[index], 8f);
            ProceduralAudioManager.Instance?.PlayLogPickup();
            SaveProgress();
        }

        public void RegisterVaultOpened(int id)
        {
            if (CurrentSave.openedVaultIds.Contains(id)) return;
            CurrentSave.openedVaultIds.Add(id);
            CurrentSave.vaultsOpened = CurrentSave.openedVaultIds.Count;
            CurrentSave.weaponUpgradeLevel++;
            CurrentSave.upgradeCores++;
            ShowStoryBanner($"Tresor geöffnet. Waffen-Level {CurrentSave.weaponUpgradeLevel}, +1 Upgrade-Kern.", 6f);
            ProceduralAudioManager.Instance?.PlayLogPickup();
            SaveProgress();
        }

        public void OnPlayerDeath()
        {
            if (reloadInProgress) return;
            CurrentSave.deathsCount++;
            CurrentSave.playerHealth = 100f + 25f * CurrentSave.suitUpgrades;
            SaveSystem.Save(CurrentSave);
            ShowStoryBanner("Kritischer Schaden. Neustart am letzten Kontrollpunkt.", 5f);
            ReloadWorld();
        }

        private void ReloadWorld()
        {
            reloadInProgress = true;
            Time.timeScale = 1f;
            SceneManager.sceneLoaded += OnWorldReloaded;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void OnWorldReloaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnWorldReloaded;
            reloadInProgress = false;
        }

        public void SaveProgress()
        {
            var player = PlayerController.Instance;
            if (player && player.currentHealth > 0f)
            {
                if (!player.IsInVehicle && player.transform.position.y >= 0.5f)
                    CurrentSave.playerPosition = player.transform.position;
                CurrentSave.playerHealth = player.currentHealth;
            }
            SaveSystem.Save(CurrentSave);
        }
    }
}
