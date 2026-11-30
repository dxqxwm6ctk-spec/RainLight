using UnityEngine;

namespace Tiny
{
    public enum ZoneKind { Kill, Checkpoint, End }

    // A trigger volume that reacts to the player: kills, saves a checkpoint, or ends the level.
    [RequireComponent(typeof(Collider))]
    public class TriggerZone : MonoBehaviour
    {
        public ZoneKind Kind;
        public Transform RespawnPoint;   // checkpoints only; defaults to this transform
        public bool Water;               // kill zones: play a splash (drowning in a puddle)

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<TinyPlayer>() == null || TinyGame.Instance == null) return;
            switch (Kind)
            {
                case ZoneKind.Kill:
                    if (Water) TinySounds.Splash();
                    TinyGame.Instance.Die();
                    break;
                case ZoneKind.Checkpoint: TinyGame.Instance.SetCheckpoint(RespawnPoint ? RespawnPoint : transform); break;
                case ZoneKind.End: TinyGame.Instance.Finish(); break;
            }
        }
    }
}
