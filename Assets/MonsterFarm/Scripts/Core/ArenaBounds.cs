using UnityEngine;

namespace MonsterFarm.Core
{
    // Defines the playable farm arena rectangle: keeps the tractor inside it
    // and gives spawners a ring of points just outside it to spawn enemies from.
    public class ArenaBounds : MonoBehaviour
    {
        public Vector2 min = new Vector2(-18, -18);
        public Vector2 max = new Vector2(18, 18);

        public Vector3 Clamp(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, min.x, max.x);
            pos.z = Mathf.Clamp(pos.z, min.y, max.y);
            return pos;
        }

        public Vector3 RandomEdgePoint(float outsideMargin = 3f)
        {
            int side = Random.Range(0, 4);
            float x, z;
            switch (side)
            {
                case 0: x = Random.Range(min.x, max.x); z = max.y + outsideMargin; break;
                case 1: x = Random.Range(min.x, max.x); z = min.y - outsideMargin; break;
                case 2: x = min.x - outsideMargin; z = Random.Range(min.y, max.y); break;
                default: x = max.x + outsideMargin; z = Random.Range(min.y, max.y); break;
            }
            return new Vector3(x, 0f, z);
        }
    }
}
