using UnityEngine;
using UnityEngine.Tilemaps;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Ensures TilemapCollider2D and CompositeCollider2D geometry are always built
    /// both in Edit Mode and Play Mode so wall collisions are never empty.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Tilemap))]
    [RequireComponent(typeof(TilemapCollider2D))]
    public class TilemapCollisionSync : MonoBehaviour
    {
        private void OnEnable()
        {
            RebuildCollision();
        }

        private void Start()
        {
            RebuildCollision();
        }

        public void RebuildCollision()
        {
            var tm = GetComponent<Tilemap>();
            var tmCol = GetComponent<TilemapCollider2D>();
            var compCol = GetComponent<CompositeCollider2D>();

            if (tm != null)
            {
                tm.CompressBounds();
                tm.RefreshAllTiles();
            }

            if (tmCol != null)
            {
                tmCol.ProcessTilemapChanges();
            }

            if (compCol != null && compCol.enabled)
            {
                compCol.GenerateGeometry();
            }
        }
    }
}
