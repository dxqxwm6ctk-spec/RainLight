using UnityEngine;

namespace Tiny
{
    // Remembers its starting pose; put back when the player respawns so a puzzle
    // can never end up unsolvable.
    public class Resettable : MonoBehaviour
    {
        // Once the player has a checkpoint beyond this X, leave this object as it is
        // (e.g. a bridge already lowered stays lowered).
        public float KeepAfterCheckpointX = float.PositiveInfinity;

        Vector3 _pos;
        Quaternion _rot;
        bool _kinematic;
        Rigidbody _rb;

        void Awake()
        {
            _pos = transform.position;
            _rot = transform.rotation;
            _rb = GetComponent<Rigidbody>();
            if (_rb) _kinematic = _rb.isKinematic;
        }

        public virtual void ResetState()
        {
            var game = TinyGame.Instance;
            if (game != null && game.Respawn != null && game.Respawn.position.x > KeepAfterCheckpointX) return;
            if (_rb)
            {
                if (!_rb.isKinematic) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; }
                _rb.isKinematic = _kinematic;
                _rb.position = _pos;
                _rb.rotation = _rot;
            }
            transform.SetPositionAndRotation(_pos, _rot);
            SendMessage("OnReset", SendMessageOptions.DontRequireReceiver);
        }
    }
}
