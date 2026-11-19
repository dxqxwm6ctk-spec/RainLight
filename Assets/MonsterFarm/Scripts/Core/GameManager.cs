using System;
using UnityEngine;
using MonsterFarm.Player;
using MonsterFarm.Enemies;
using MonsterFarm.Weapons;

namespace MonsterFarm.Core
{
    // Central state machine for the MVP. The whole game lives in a single scene;
    // "screens" are UI panels toggled by state rather than separate loaded scenes,
    // which keeps coin/upgrade persistence trivial and avoids reload hitches on mobile.
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Scene References")]
        public Transform PlayerTransform;
        public TractorStats PlayerStats;
        public PlayerController PlayerController;
        public WeaponController PlayerWeapon;
        public WaveManager WaveManager;
        public UpgradeManager UpgradeManager;

        public GameState State { get; private set; } = GameState.MainMenu;
        public event Action<GameState> OnStateChanged;

        GameState stateBeforePause;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Start()
        {
            ReacquirePlayerRefsIfNeeded();
            UpgradeManager.Init(PlayerWeapon, PlayerStats);
            SetState(GameState.MainMenu);
        }

        // Inspector-wired component references can occasionally desync from PlayerTransform
        // (e.g. across a mid-session domain reload). Transform survives; re-fetch the rest from it.
        void ReacquirePlayerRefsIfNeeded()
        {
            if (PlayerTransform == null) return;
            if (PlayerStats == null) PlayerStats = PlayerTransform.GetComponent<TractorStats>();
            if (PlayerController == null) PlayerController = PlayerTransform.GetComponent<PlayerController>();
            if (PlayerWeapon == null) PlayerWeapon = PlayerTransform.GetComponent<WeaponController>();
        }

        public void SetState(GameState newState)
        {
            State = newState;
            Time.timeScale = newState == GameState.Paused ? 0f : 1f;
            OnStateChanged?.Invoke(newState);
        }

        public void StartGame()
        {
            ReacquirePlayerRefsIfNeeded();
            PlayerStats.ResetHealth();
            PlayerController.ResetPosition();
            WaveManager.BeginRun();
            SetState(GameState.Playing);
        }

        public void NotifyWaveComplete()
        {
            SetState(GameState.WaveComplete);
        }

        public void NotifyBossStarted()
        {
            SetState(GameState.Boss);
        }

        public void ResumeToPlaying()
        {
            SetState(GameState.Playing);
        }

        public void TriggerVictory(int bonusCoins)
        {
            CoinManager.Instance.AddCoins(bonusCoins);
            SetState(GameState.Victory);
        }

        public void TriggerDefeat()
        {
            WaveManager.StopRun();
            SetState(GameState.Defeat);
        }

        public void TogglePause()
        {
            if (State == GameState.Paused)
            {
                SetState(stateBeforePause);
            }
            else if (State == GameState.Playing || State == GameState.Boss)
            {
                stateBeforePause = State;
                SetState(GameState.Paused);
            }
        }

        public void GoToMainMenu()
        {
            WaveManager.StopRun();
            SetState(GameState.MainMenu);
        }
    }
}
