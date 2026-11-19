using UnityEngine;
using UnityEngine.UI;
using MonsterFarm.Core;
using MonsterFarm.Enemies;

namespace MonsterFarm.UI
{
    public class UIManager : MonoBehaviour
    {
        [Header("Panels")]
        public GameObject mainMenuPanel;
        public GameObject hudPanel;
        public GameObject waveBannerPanel;
        public GameObject upgradePanel;
        public GameObject victoryPanel;
        public GameObject defeatPanel;
        public GameObject pausePanel;

        [Header("HUD")]
        public Text waveText;
        public Text coinsText;
        public Text waveBannerText;
        public Image playerHpFill;
        public Image bossHpFill;
        public GameObject bossHpContainer;
        public Text bossNameText;

        [Header("Upgrade Screen")]
        public Text tractorHpLabel;
        public Text weaponDamageLabel;
        public Text tractorUpgradeButtonLabel;
        public Text weaponUpgradeButtonLabel;
        public Button tractorUpgradeButton;
        public Button weaponUpgradeButton;
        public Text upgradeCoinsText;

        [Header("End Screens")]
        public Text victoryCoinsText;
        public Text defeatWaveText;

        [Header("Buttons")]
        public Button startButton;
        public Button pauseButton;
        public Button resumeButton;
        public Button restartFromPauseButton;
        public Button mainMenuFromPauseButton;
        public Button victoryContinueButton;
        public Button defeatContinueButton;
        public Button playAgainButton;

        GameManager gm;

        void Start()
        {
            gm = GameManager.Instance;

            gm.OnStateChanged += HandleStateChanged;
            gm.WaveManager.OnWaveStarted += HandleWaveStarted;
            gm.WaveManager.OnBossSpawned += HandleBossSpawned;
            CoinManager.Instance.OnCoinsChanged += HandleCoinsChanged;
            gm.PlayerStats.OnHealthChanged += HandlePlayerHealthChanged;
            gm.UpgradeManager.OnUpgradesChanged += RefreshUpgradeScreen;

            startButton.onClick.AddListener(() => { Click(); gm.StartGame(); });
            pauseButton.onClick.AddListener(() => { Click(); gm.TogglePause(); });
            resumeButton.onClick.AddListener(() => { Click(); gm.TogglePause(); });
            restartFromPauseButton.onClick.AddListener(() => { Click(); gm.StartGame(); });
            mainMenuFromPauseButton.onClick.AddListener(() => { Click(); gm.GoToMainMenu(); });
            victoryContinueButton.onClick.AddListener(() => { Click(); OpenUpgradeScreen(); });
            defeatContinueButton.onClick.AddListener(() => { Click(); OpenUpgradeScreen(); });
            playAgainButton.onClick.AddListener(() => { Click(); upgradePanel.SetActive(false); gm.StartGame(); });
            tractorUpgradeButton.onClick.AddListener(() => { if (gm.UpgradeManager.TryUpgradeTractor()) Click(); });
            weaponUpgradeButton.onClick.AddListener(() => { if (gm.UpgradeManager.TryUpgradeWeapon()) Click(); });

            HandleStateChanged(gm.State);
            HandleCoinsChanged(CoinManager.Instance.Coins);
            HandlePlayerHealthChanged(gm.PlayerStats.CurrentHealth, gm.PlayerStats.maxHealth);
            RefreshUpgradeScreen();
        }

        static void Click() => AudioManager.Instance?.Play(SfxId.ButtonClick);

        void HandleStateChanged(GameState state)
        {
            mainMenuPanel.SetActive(state == GameState.MainMenu);
            hudPanel.SetActive(state == GameState.Playing || state == GameState.Boss || state == GameState.WaveComplete);
            waveBannerPanel.SetActive(state == GameState.WaveComplete);
            pausePanel.SetActive(state == GameState.Paused);
            victoryPanel.SetActive(state == GameState.Victory);
            defeatPanel.SetActive(state == GameState.Defeat);

            if (state != GameState.Victory && state != GameState.Defeat)
            {
                upgradePanel.SetActive(false);
            }
            if (state == GameState.Playing)
            {
                bossHpContainer.SetActive(false);
            }
            if (state == GameState.Victory)
            {
                victoryCoinsText.text = "COINS: " + CoinManager.Instance.Coins;
                AudioManager.Instance?.Play(SfxId.Victory);
            }
            if (state == GameState.Defeat)
            {
                defeatWaveText.text = "REACHED WAVE " + Mathf.Max(1, gm.WaveManager.CurrentWaveNumber);
                AudioManager.Instance?.Play(SfxId.Defeat);
            }
        }

        void HandleWaveStarted(int waveNumber)
        {
            bool isBoss = waveNumber > gm.WaveManager.TotalNormalWaves;
            if (waveText != null) waveText.text = isBoss ? "BOSS" : "WAVE " + waveNumber;
            if (waveBannerText != null) waveBannerText.text = isBoss ? "BOSS INCOMING" : "WAVE " + waveNumber + " CLEARED";
        }

        void HandleBossSpawned(Enemy boss)
        {
            bossHpContainer.SetActive(true);
            bossNameText.text = "MUTANT FARMER";
            boss.OnHealthChanged += HandleBossHealthChanged;
            boss.OnDeath += _ => bossHpContainer.SetActive(false);
            HandleBossHealthChanged(boss.CurrentHealth, boss.data.maxHp);
        }

        void HandleBossHealthChanged(int current, int max)
        {
            if (bossHpFill != null) bossHpFill.fillAmount = max > 0 ? (float)current / max : 0;
        }

        void HandleCoinsChanged(int coins)
        {
            coinsText.text = coins.ToString();
            upgradeCoinsText.text = "COINS: " + coins;
            RefreshUpgradeScreen();
        }

        void HandlePlayerHealthChanged(int current, int max)
        {
            if (playerHpFill != null) playerHpFill.fillAmount = max > 0 ? (float)current / max : 0;
        }

        public void OpenUpgradeScreen()
        {
            victoryPanel.SetActive(false);
            defeatPanel.SetActive(false);
            upgradePanel.SetActive(true);
            RefreshUpgradeScreen();
        }

        void RefreshUpgradeScreen()
        {
            var um = gm.UpgradeManager;
            tractorHpLabel.text = "HP  " + um.CurrentTractorHp + (um.TractorMaxed ? "  (MAX)" : "  ->  " + um.NextTractorHp);
            weaponDamageLabel.text = "DAMAGE  " + um.CurrentWeaponDamage + (um.WeaponMaxed ? "  (MAX)" : "  ->  " + um.NextWeaponDamage);
            tractorUpgradeButtonLabel.text = um.TractorMaxed ? "MAXED" : "UPGRADE - " + um.TractorUpgradeCost + " COINS";
            weaponUpgradeButtonLabel.text = um.WeaponMaxed ? "MAXED" : "UPGRADE - " + um.WeaponUpgradeCost + " COINS";
            tractorUpgradeButton.interactable = !um.TractorMaxed && CoinManager.Instance.Coins >= um.TractorUpgradeCost;
            weaponUpgradeButton.interactable = !um.WeaponMaxed && CoinManager.Instance.Coins >= um.WeaponUpgradeCost;
        }
    }
}
