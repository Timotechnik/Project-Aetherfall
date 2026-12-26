using Aetherfall.Audio;
using Aetherfall.Campaign;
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

        public void ContinueCampaign()
        {
            if (!HasStarted && CampaignDirector.Instance)
                CampaignDirector.Instance.ShowTrackedBriefing();
            HasStarted = true;
        }
        public void NewCampaign()
        {
            CurrentSave = new SaveData();
            HasStarted = true;
            ShowStoryBanner("", 0f);
            SaveSystem.Save(CurrentSave);
            ReloadWorld();
        }

        public void ShowStoryBanner(string text, float duration = 6f)
        {
            ActiveBannerText = text;
            bannerTimer = duration;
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
            InventoryRules.GrantOnce(CurrentSave, "vault." + id + ".core", InventoryRules.UpgradeCoreId, 1);
            ShowStoryBanner($"Tresor geöffnet. Waffen-Level {CurrentSave.weaponUpgradeLevel}, " +
                $"Upgrade-Kerne {InventoryRules.Quantity(CurrentSave, InventoryRules.UpgradeCoreId)}.", 6f);
            ProceduralAudioManager.Instance?.PlayLogPickup();
            SaveProgress();
        }

        public void OnPlayerDeath()
        {
            if (reloadInProgress) return;
            CurrentSave.deathsCount++;
            CurrentSave.playerHealth = 100f + 25f * CurrentSave.suitUpgrades;
            CaptureRuntimeState();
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
            CaptureRuntimeState();
            SaveSystem.Save(CurrentSave);
        }

        private void CaptureRuntimeState()
        {
            var player = PlayerController.Instance;
            if (!player) return;
            var weapons = player.GetComponent<WeaponSystem>();
            if (weapons) weapons.CaptureToSave(CurrentSave);
            if (player.currentHealth > 0f)
            {
                if (!player.IsInVehicle && player.transform.position.y >= 0.5f)
                    CurrentSave.playerPosition = player.transform.position;
                CurrentSave.playerHealth = player.currentHealth;
            }
        }
    }
}
