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
        public bool HasSavedCampaign { get; private set; }
        public bool SaveFailed { get; private set; }
        private float bannerTimer;
        private bool reloadInProgress;
        private float nextAutosave;

        private void Awake()
        {
            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            HasSavedCampaign = SaveSystem.TryLoad(out var data);
            CurrentSave = data ?? new SaveData();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnWorldReloaded;
            Instance = null;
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
            if (Input.GetKeyDown(KeyCode.F5)) SaveProgress(true);
            if(Time.unscaledTime>=nextAutosave&&PlayerController.Instance&&!PlayerController.Instance.IsInVehicle)
            {nextAutosave=Time.unscaledTime+60f;SaveProgress();}
        }

        public void ContinueCampaign()
        {
            if (!HasStarted && CampaignDirector.Instance)
                CampaignDirector.Instance.ShowTrackedBriefing();
            HasStarted = true;
        }
        public void NewCampaign()
        {
            var newSave = new SaveData();
            // Do not discard the active campaign when the new save cannot be written.
            if (!Persist(newSave)) return;
            CurrentSave = newSave;
            HasStarted = true;
            ShowStoryBanner("", 0f);
            ReloadWorld();
        }

        public void ShowStoryBanner(string text, float duration = 6f)
        {
            ActiveBannerText = text;
            bannerTimer = duration;
        }

        public void RegisterLoreFound(int index)
        {
            if (!HasStarted || reloadInProgress || index < 0 || index >= StoryData.LoreEntries.Length || CurrentSave.collectedLogIds.Contains(index)) return;
            CurrentSave.collectedLogIds.Add(index);
            CurrentSave.loreCollected = CurrentSave.collectedLogIds.Count;
            ShowStoryBanner("DATEN-LOG: " + StoryData.LoreEntries[index], 8f);
            ProceduralAudioManager.Instance?.PlayLogPickup();
            SaveProgress();
        }

        public void RegisterVaultOpened(int id)
        {
            if (!HasStarted||reloadInProgress||id<0||id>=3||CurrentSave.openedVaultIds.Contains(id)) return;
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
            if (reloadInProgress||!HasStarted) return;
            var player=PlayerController.Instance;
            if(player)
            {
                var glove=player.GetComponent<KineticGlove>();
                if(glove)glove.ReleaseObject(false);
                CaptureWeapons(player);
                var kind = CampaignDirector.Instance ? CampaignDirector.Instance.Objective?.Kind : null;
                if (CurrentSave.weaponAmmo?.Length == 5 && CurrentSave.weaponReserve?.Length == 5 &&
                    (kind == ObjectiveKind.Boss || kind == ObjectiveKind.Defense || kind == ObjectiveKind.Escort))
                    AmmoSupply.EnsureMinimum(CurrentSave.weaponAmmo, CurrentSave.weaponReserve, kind == ObjectiveKind.Boss);
            }
            CurrentSave.deathsCount++;
            CurrentSave.playerHealth = 100f + 25f * CurrentSave.suitUpgrades;
            Persist(CurrentSave);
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
            nextAutosave=Time.unscaledTime+60f;
        }

        public bool SaveProgress(bool manual = false)
        {
            if (!HasStarted || reloadInProgress) return false;
            var player = PlayerController.Instance;
            if (player && player.currentHealth > 0f)
            {
                if (IsSafeCheckpoint(player))
                    CurrentSave.playerPosition = player.transform.position;
                CurrentSave.playerHealth = player.currentHealth;
            }
            if(player&&player.currentHealth>0f)CaptureWeapons(player);
            bool saved = Persist(CurrentSave);
            if (manual && saved) ShowStoryBanner("Spielstand gespeichert.", 3f);
            return saved;
        }

        private bool Persist(SaveData data)
        {
            bool saved = SaveSystem.Save(data);
            SaveFailed = !saved;
            if (saved) HasSavedCampaign = true;
            return saved;
        }

        private void CaptureWeapons(PlayerController player)
        {
            var weapons=player.GetComponent<WeaponSystem>();
            if(!weapons)return;
            CurrentSave.weaponAmmo=(int[])weapons.currentAmmo.Clone();
            CurrentSave.weaponReserve=(int[])weapons.reserveAmmo.Clone();
            CurrentSave.selectedWeapon=(int)weapons.currentWeapon;
        }

        private static bool IsSafeCheckpoint(PlayerController player)
        {
            if(!player||player.IsInVehicle||!player.Controller.enabled||!player.Controller.isGrounded)return false;
            return CheckpointPlacement.CanRecord(player.transform.position);
        }

        private void OnApplicationQuit()
        {
            if(HasStarted&&!reloadInProgress)SaveProgress();
        }

        private void OnApplicationPause(bool paused)
        {
            if(paused&&HasStarted&&!reloadInProgress)SaveProgress();
        }
    }
}
