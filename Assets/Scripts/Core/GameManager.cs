using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherfall.Core
{
    public enum GameState { ExploringHub, InStoryMission, InEngineCutscene, WorkbenchUI, Paused, GameOver }

    [Serializable]
    public class CampaignProgress
    {
        public int currentAct = 1; // Akte 1 bis 6
        public int deathsCount = 0; // Muss 0 bleiben fuer "Perfect Run"
        public float totalPlaytimeSeconds = 0f;
        public List<string> unlockedRelays = new List<string>();
        public List<string> openedVaults = new List<string>();
        public List<string> collectedLogs = new List<string>();
        public int decryptModulesFound = 0; // 3 benoetigt fuer Basis-Monolith (Akt 6)
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public GameState CurrentState { get; private set; } = GameState.ExploringHub;
        public CampaignProgress Progress = new CampaignProgress();

        public event Action<GameState> OnStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SetState(CurrentState);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (CurrentState != GameState.Paused && CurrentState != GameState.GameOver)
                Progress.totalPlaytimeSeconds += Time.deltaTime;
        }

        public void SetState(GameState newState)
        {
            CurrentState = newState;
            Cursor.lockState = (newState == GameState.WorkbenchUI || newState == GameState.Paused || newState == GameState.GameOver)
                ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = (Cursor.lockState == CursorLockMode.None);
            OnStateChanged?.Invoke(newState);
        }

        public void RegisterPlayerDeath()
        {
            Progress.deathsCount++;
            SetState(GameState.GameOver);
            Debug.LogWarning("Spieler gestorben. Perfect-Run-Status verloren.");
        }

        public void CompleteAct(int actNumber)
        {
            if (actNumber >= Progress.currentAct && actNumber < 6)
            {
                Progress.currentAct = actNumber + 1;
                SetState(GameState.ExploringHub);
            }
        }

        public bool CanEnterMonolith() => Progress.decryptModulesFound >= 3 && Progress.currentAct >= 5;
        public void RestartCurrentScene()
        {
            SetState(GameState.ExploringHub);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
