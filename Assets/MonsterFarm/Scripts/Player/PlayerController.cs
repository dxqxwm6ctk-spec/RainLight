using UnityEngine;
using MonsterFarm.Core;

namespace MonsterFarm.Player
{
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 4f;
        public float rotationSpeed = 10f;
        public ArenaBounds bounds;
        public ParticleSystem dustVfx;

        IMoveInput input;
        Vector3 startPosition;
        Quaternion startRotation;

        void Awake()
        {
            input = new KeyboardInputProvider();
            startPosition = transform.position;
            startRotation = transform.rotation;

            // A cross-scene reference like this can be dropped if the tractor is ever
            // re-saved as a standalone prefab asset; re-acquire it from the scene as a fallback.
            if (bounds == null)
            {
                var boundsObj = GameObject.Find("ArenaBounds");
                if (boundsObj != null) bounds = boundsObj.GetComponent<ArenaBounds>();
            }
        }

        // Swap in a touch/joystick provider later without touching the rest of this class.
        public void SetInputProvider(IMoveInput provider)
        {
            input = provider;
        }

        void Update()
        {
            if (GameManager.Instance == null) return;
            var state = GameManager.Instance.State;
            if (state != GameState.Playing && state != GameState.Boss)
            {
                if (dustVfx != null && dustVfx.isEmitting) dustVfx.Stop();
                return;
            }

            Vector2 move = input != null ? input.GetMoveInput() : Vector2.zero;
            Vector3 dir = new Vector3(move.x, 0f, move.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            if (dir.sqrMagnitude > 0.001f)
            {
                Vector3 newPos = transform.position + dir * moveSpeed * Time.deltaTime;
                if (bounds != null) newPos = bounds.Clamp(newPos);
                transform.position = newPos;

                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);

                if (dustVfx != null && !dustVfx.isEmitting) dustVfx.Play();
            }
            else if (dustVfx != null && dustVfx.isEmitting)
            {
                dustVfx.Stop();
            }
        }

        public void ResetPosition()
        {
            transform.SetPositionAndRotation(startPosition, startRotation);
        }
    }
}
