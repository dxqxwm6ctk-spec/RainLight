using UnityEngine;

namespace Tiny
{
    // The garden floods: a sheet of water creeps in from behind and keeps coming, slower
    // than the little one can run but faster than it can dawdle. It's the reason to move
    // on. Touching it drowns you; after a respawn it falls back a little way behind the
    // checkpoint and waits a moment before it comes again. It stops short of the shed,
    // which stands on bricks above the water.
    public class FloodFront : MonoBehaviour
    {
        public Transform Water;          // a unit cube scaled to the flooded stretch
        public ParticleSystem Foam;      // churning at the leading edge
        public float StartX = -10f;      // where the front begins (behind the start)
        public float BackX = -40f;       // where the flooded stretch begins
        public float MaxX = 54f;         // it never reaches the shed
        public float Speed = 0.85f;      // units per second (the little one runs 3.2)
        public float StartDelay = 4f;
        public float ResetLag = 8f;      // after a respawn: this far behind the checkpoint
        public float ResetDelay = 2.5f;
        public float SurfaceY = 0.22f;   // a couple of centimetres - deep enough to drown in
        public float Thickness = 3f;

        public float Front { get; private set; }
        float _waitUntil;

        void Start()
        {
            Front = StartX;
            _waitUntil = Time.time + StartDelay;
            Apply();
        }

        void Update()
        {
            if (Time.time >= _waitUntil) Front = Mathf.Min(Front + Speed * Time.deltaTime, MaxX);
            Apply();

            var game = TinyGame.Instance;
            if (game == null || game.Busy || game.Player == null) return;
            var p = game.Player.transform.position;
            if (p.x < Front - 0.15f && p.y < SurfaceY - 0.05f)
            {
                TinySounds.Splash();
                game.Die();
            }
        }

        void Apply()
        {
            // A gentle swell on the surface so it reads as moving water, not a floor.
            float y = SurfaceY + Mathf.Sin(Time.time * 1.7f) * 0.025f;
            if (Water)
            {
                Water.position = new Vector3((BackX + Front) * 0.5f, y - Thickness * 0.5f, Water.position.z);
                Water.localScale = new Vector3(Mathf.Max(Front - BackX, 0.01f), Thickness, Water.localScale.z);
            }
            if (Foam) Foam.transform.position = new Vector3(Front, y, Foam.transform.position.z);
        }

        // Resettable sends this when the player respawns.
        void OnReset()
        {
            var game = TinyGame.Instance;
            float cp = game && game.Respawn ? game.Respawn.position.x : StartX + ResetLag;
            Front = Mathf.Min(Front, cp - ResetLag);
            _waitUntil = Time.time + ResetDelay;
            Apply();
        }
    }
}
