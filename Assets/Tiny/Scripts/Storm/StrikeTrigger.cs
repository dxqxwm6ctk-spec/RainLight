using UnityEngine;

namespace Tiny
{
    // Story beat: the first time the player walks in, lightning strikes close by.
    [RequireComponent(typeof(Collider))]
    public class StrikeTrigger : MonoBehaviour
    {
        bool _done;

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (_done || other.GetComponentInParent<TinyPlayer>() == null) return;
            _done = true;
            Lightning.Strike();
        }
    }
}
