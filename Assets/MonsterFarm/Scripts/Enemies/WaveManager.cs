using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using MonsterFarm.Core;

namespace MonsterFarm.Enemies
{
    [System.Serializable]
    public class WaveEntry
    {
        public EnemySpawner.EnemyType type;
        public int count;
    }

    [System.Serializable]
    public class WaveDefinition
    {
        public string label;
        public List<WaveEntry> entries = new List<WaveEntry>();
    }

    public class WaveManager : MonoBehaviour
    {
        public EnemySpawner spawner;
        public float spawnInterval = 0.6f;
        public float interWaveDelay = 2.5f;
        public int bossCoinReward = 250;

        public List<WaveDefinition> waves = new List<WaveDefinition>();

        public int CurrentWaveIndex { get; private set; } = -1;
        public int CurrentWaveNumber => CurrentWaveIndex + 1;
        public int TotalNormalWaves => waves.Count;

        public event System.Action<int> OnWaveStarted;
        public event System.Action<Enemy> OnBossSpawned;

        readonly List<Enemy> aliveEnemies = new List<Enemy>();
        Coroutine runRoutine;

        public void BeginRun()
        {
            if (runRoutine != null) StopCoroutine(runRoutine);
            ClearActiveEnemies();
            CurrentWaveIndex = -1;
            aliveEnemies.Clear();
            runRoutine = StartCoroutine(RunWaves());
        }

        public void StopRun()
        {
            if (runRoutine != null) { StopCoroutine(runRoutine); runRoutine = null; }
            ClearActiveEnemies();
            aliveEnemies.Clear();
        }

        void ClearActiveEnemies()
        {
            var leftover = new List<Enemy>(Enemy.ActiveEnemies);
            foreach (var e in leftover) if (e != null) Destroy(e.gameObject);
        }

        IEnumerator RunWaves()
        {
            for (int i = 0; i < waves.Count; i++)
            {
                CurrentWaveIndex = i;
                OnWaveStarted?.Invoke(CurrentWaveNumber);
                yield return StartCoroutine(SpawnWave(waves[i]));
                yield return new WaitUntil(() => aliveEnemies.Count == 0);

                bool isLastWave = i == waves.Count - 1;
                if (isLastWave)
                {
                    OnWaveStarted?.Invoke(waves.Count + 1);
                    GameManager.Instance.NotifyBossStarted();
                    var boss = spawner.Spawn(EnemySpawner.EnemyType.Boss);
                    RegisterEnemy(boss);
                    OnBossSpawned?.Invoke(boss);
                    yield return new WaitUntil(() => aliveEnemies.Count == 0);
                    GameManager.Instance.TriggerVictory(bossCoinReward);
                    yield break;
                }

                GameManager.Instance.NotifyWaveComplete();
                yield return new WaitForSeconds(interWaveDelay);
                GameManager.Instance.ResumeToPlaying();
            }
        }

        IEnumerator SpawnWave(WaveDefinition wave)
        {
            foreach (var entry in wave.entries)
            {
                for (int i = 0; i < entry.count; i++)
                {
                    var enemy = spawner.Spawn(entry.type);
                    RegisterEnemy(enemy);
                    yield return new WaitForSeconds(spawnInterval);
                }
            }
        }

        void RegisterEnemy(Enemy enemy)
        {
            aliveEnemies.Add(enemy);
            enemy.OnDeath += HandleEnemyDeath;
        }

        void HandleEnemyDeath(Enemy enemy)
        {
            enemy.OnDeath -= HandleEnemyDeath;
            aliveEnemies.Remove(enemy);
        }
    }
}
