using System.Collections.Generic;
using UnityEngine;

namespace MonsterFarm.Core
{
    // Minimal reusable pool. Used for projectiles so rapid weapon fire never
    // allocates/destroys GameObjects at runtime (keeps mobile GC pressure low).
    public class ObjectPool : MonoBehaviour
    {
        [SerializeField] GameObject prefab;
        [SerializeField] int prewarmCount = 10;
        readonly Queue<GameObject> pool = new Queue<GameObject>();

        public static ObjectPool CreateRuntime(GameObject prefab, int prewarm, Transform parent)
        {
            var go = new GameObject(prefab.name + "_Pool");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<ObjectPool>();
            p.prefab = prefab;
            p.prewarmCount = prewarm;
            p.Prewarm();
            return p;
        }

        void Prewarm()
        {
            for (int i = 0; i < prewarmCount; i++)
            {
                var obj = Instantiate(prefab, transform);
                obj.SetActive(false);
                pool.Enqueue(obj);
            }
        }

        public GameObject Get(Vector3 position, Quaternion rotation)
        {
            GameObject obj = pool.Count > 0 ? pool.Dequeue() : Instantiate(prefab);
            obj.transform.SetParent(null);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.SetActive(true);
            return obj;
        }

        public void Release(GameObject obj)
        {
            obj.SetActive(false);
            obj.transform.SetParent(transform, false);
            pool.Enqueue(obj);
        }
    }
}
