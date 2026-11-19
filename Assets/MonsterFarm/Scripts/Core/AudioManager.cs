using System.Collections.Generic;
using UnityEngine;

namespace MonsterFarm.Core
{
    public enum SfxId { WeaponFire, EnemyHit, EnemyDeath, BossDeath, ButtonClick, Victory, Defeat }

    // Audio architecture only -- clips are left unassigned placeholders for the MVP.
    // Play() no-ops safely when a clip hasn't been provided yet.
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [System.Serializable]
        public class SfxEntry
        {
            public SfxId id;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
        }

        public SfxEntry[] sfxEntries = new SfxEntry[0];
        AudioSource source;
        Dictionary<SfxId, SfxEntry> lookup;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            lookup = new Dictionary<SfxId, SfxEntry>();
            foreach (var e in sfxEntries) if (e != null) lookup[e.id] = e;
        }

        public void Play(SfxId id)
        {
            if (lookup != null && lookup.TryGetValue(id, out var e) && e.clip != null)
            {
                source.PlayOneShot(e.clip, e.volume);
            }
        }
    }
}
