using System.Collections.Generic;
using UnityEngine;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Real-time 2D Line-of-Sight occlusion mask for psychological horror exploration.
    /// Renders solid black over every room, corridor, and corner blocked from the player's
    /// eyesight by hospital walls, while keeping visible rooms, walls, and doorways clear.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PlayerLineOfSight2D : MonoBehaviour
    {
        [Header("Target & Wall Detection")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Vector2 eyeOriginOffset = new Vector2(-0.02f, -0.70f);
        [SerializeField] private LayerMask wallLayerMask;
        [SerializeField] private CompositeCollider2D wallCompositeCollider;

        [Header("Line-of-Sight Settings")]
        [SerializeField] [Range(90, 720)] private int baseRayCount = 360;
        [SerializeField] private float maxSightDistance = 26f;
        [SerializeField] private float outerFogRadius = 46f;
        [SerializeField] private float cornerSearchRadius = 22f;
        [SerializeField] private float cornerAngleEpsilon = 0.0008f;

        [Header("Near-Overhead Wall Visibility")]
        [Tooltip("Vertical wall height revealed when looking at a North-facing wall so its front surface stays visible while rooms behind it stay black.")]
        [SerializeField] private float northWallRevealHeight = 2.10f;
        [SerializeField] private float maxNorthRayPush = 6.5f;
        [SerializeField] private float sideWallRevealDepth = 0.35f;
        [SerializeField] [Range(0f, 0.8f)] private float softEdgeWidth = 0.22f;

        [Header("Appearance")]
        [SerializeField] private Color occlusionColor = Color.black;
        [SerializeField] private string sortingLayerName = "Decor";
        [SerializeField] private int sortingOrder = 10000;

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Mesh fogMesh;

        private readonly List<float> rayAngles = new List<float>(1024);
        private readonly List<Vector2> cachedWallVertices = new List<Vector2>(512);
        private readonly List<Vector2> pathBuffer = new List<Vector2>(128);
        private readonly RaycastHit2D[] rayHits = new RaycastHit2D[16];
        private ContactFilter2D wallContactFilter;

        private Vector3[] vertices;
        private Color32[] colors;
        private int[] triangles;
        private Vector2 lastOrigin = new Vector2(float.NaN, float.NaN);
        private bool wallVerticesCached;

        private void Awake()
        {
            meshFilter = GetComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();

            fogMesh = new Mesh { name = "LineOfSightOcclusionMesh" };
            fogMesh.MarkDynamic();
            meshFilter.sharedMesh = fogMesh;

            meshRenderer.sortingLayerName = sortingLayerName;
            meshRenderer.sortingOrder = sortingOrder;

            if (meshRenderer.sharedMaterial == null)
            {
                Shader sh = Shader.Find("TheLoopingHall/LineOfSightOcclusion");
                if (sh != null)
                {
                    Material runtimeMat = new Material(sh);
                    runtimeMat.SetColor("_Color", occlusionColor);
                    meshRenderer.sharedMaterial = runtimeMat;
                }
            }

            ResolveReferences();
            CacheWallVertices();
        }

        private void Start()
        {
            ResolveReferences();
            if (!wallVerticesCached) CacheWallVertices();
            RebuildOcclusionMesh(force: true);
        }

        private void LateUpdate()
        {
            if (playerTarget == null) return;
            RebuildOcclusionMesh(force: false);
        }

        private void OnDestroy()
        {
            if (fogMesh != null)
            {
                Destroy(fogMesh);
            }
        }

        private void ResolveReferences()
        {
            if (playerTarget == null)
            {
                GameObject p = GameObject.Find("Player");
                if (p != null) playerTarget = p.transform;
            }

            if (wallCompositeCollider == null)
            {
                GameObject wallObj = GameObject.Find("Collision_Tilemap");
                if (wallObj != null)
                {
                    wallCompositeCollider = wallObj.GetComponent<CompositeCollider2D>();
                }
            }

            if (wallLayerMask.value == 0)
            {
                int wallsLayer = LayerMask.NameToLayer("Walls");
                if (wallsLayer >= 0)
                {
                    wallLayerMask = 1 << wallsLayer;
                }
                else if (wallCompositeCollider != null)
                {
                    wallLayerMask = 1 << wallCompositeCollider.gameObject.layer;
                }
            }

            wallContactFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = wallLayerMask,
                useTriggers = false
            };
        }

        private void CacheWallVertices()
        {
            cachedWallVertices.Clear();
            if (wallCompositeCollider == null) return;

            Transform wallTf = wallCompositeCollider.transform;
            int pathCount = wallCompositeCollider.pathCount;
            for (int p = 0; p < pathCount; p++)
            {
                pathBuffer.Clear();
                wallCompositeCollider.GetPath(p, pathBuffer);
                for (int i = 0; i < pathBuffer.Count; i++)
                {
                    Vector2 worldPt = wallTf.TransformPoint(pathBuffer[i]);
                    cachedWallVertices.Add(worldPt);
                }
            }
            wallVerticesCached = cachedWallVertices.Count > 0;
        }

        private void RebuildOcclusionMesh(bool force)
        {
            if (playerTarget == null) return;

            Vector2 origin = (Vector2)playerTarget.position + eyeOriginOffset;
            if (!force && (origin - lastOrigin).sqrMagnitude < 0.00001f)
            {
                return;
            }
            lastOrigin = origin;

            // Keep mesh transform anchored cleanly at origin in world space
            transform.position = new Vector3(origin.x, origin.y, 0f);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            // 1. Collect uniform 360-degree angles + exact nearby wall corner angles
            rayAngles.Clear();
            float step = (Mathf.PI * 2f) / baseRayCount;
            for (int i = 0; i < baseRayCount; i++)
            {
                rayAngles.Add(-Mathf.PI + i * step);
            }

            float radiusSq = cornerSearchRadius * cornerSearchRadius;
            for (int i = 0; i < cachedWallVertices.Count; i++)
            {
                Vector2 delta = cachedWallVertices[i] - origin;
                if (delta.sqrMagnitude > radiusSq) continue;

                float angle = Mathf.Atan2(delta.y, delta.x);
                rayAngles.Add(angle - cornerAngleEpsilon);
                rayAngles.Add(angle);
                rayAngles.Add(angle + cornerAngleEpsilon);
            }

            rayAngles.Sort();

            // Deduplicate nearly identical angles
            int count = 0;
            const float minAngleGap = 0.00015f;
            for (int i = 0; i < rayAngles.Count; i++)
            {
                if (count == 0 || (rayAngles[i] - rayAngles[count - 1]) > minAngleGap)
                {
                    rayAngles[count++] = rayAngles[i];
                }
            }
            if (count < 3) return;

            // 2. Build inverted visibility ring mesh:
            //    Ring 0 (inner): transparent (alpha = 0)
            //    Ring 1 (mid):   solid black (alpha = 255) after softEdgeWidth
            //    Ring 2 (outer): solid black (alpha = 255) at outerFogRadius (well past camera edges)
            int vertCount = count * 3;
            int triCount = count * 12; // 2 quads per sector = 4 triangles = 12 indices

            if (vertices == null || vertices.Length != vertCount)
            {
                vertices = new Vector3[vertCount];
                colors = new Color32[vertCount];
                triangles = new int[triCount];
            }

            Color32 colClear = new Color32(
                (byte)Mathf.RoundToInt(occlusionColor.r * 255f),
                (byte)Mathf.RoundToInt(occlusionColor.g * 255f),
                (byte)Mathf.RoundToInt(occlusionColor.b * 255f),
                0);
            Color32 colSolid = new Color32(
                (byte)Mathf.RoundToInt(occlusionColor.r * 255f),
                (byte)Mathf.RoundToInt(occlusionColor.g * 255f),
                (byte)Mathf.RoundToInt(occlusionColor.b * 255f),
                (byte)Mathf.RoundToInt(occlusionColor.a * 255f));

            bool useSoftEdge = softEdgeWidth > 0.005f;

            for (int i = 0; i < count; i++)
            {
                float ang = rayAngles[i];
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));

                float innerDist = CastWallRay(origin, dir);
                float midDist = useSoftEdge ? Mathf.Min(outerFogRadius - 0.5f, innerDist + softEdgeWidth) : innerDist;

                int vi = i * 3;
                vertices[vi] = new Vector3(dir.x * innerDist, dir.y * innerDist, 0f);
                vertices[vi + 1] = new Vector3(dir.x * midDist, dir.y * midDist, 0f);
                vertices[vi + 2] = new Vector3(dir.x * outerFogRadius, dir.y * outerFogRadius, 0f);

                colors[vi] = useSoftEdge ? colClear : colSolid;
                colors[vi + 1] = colSolid;
                colors[vi + 2] = colSolid;

                int next = (i + 1) % count;
                int nvi = next * 3;
                int ti = i * 12;

                // Soft feather quad (inner -> mid)
                triangles[ti] = vi;
                triangles[ti + 1] = vi + 1;
                triangles[ti + 2] = nvi + 1;
                triangles[ti + 3] = vi;
                triangles[ti + 4] = nvi + 1;
                triangles[ti + 5] = nvi;

                // Solid pitch-black occlusion quad (mid -> outer)
                triangles[ti + 6] = vi + 1;
                triangles[ti + 7] = vi + 2;
                triangles[ti + 8] = nvi + 2;
                triangles[ti + 9] = vi + 1;
                triangles[ti + 10] = nvi + 2;
                triangles[ti + 11] = nvi + 1;
            }

            fogMesh.Clear();
            fogMesh.vertices = vertices;
            fogMesh.colors32 = colors;
            fogMesh.triangles = triangles;
            fogMesh.bounds = new Bounds(Vector3.zero, new Vector3(outerFogRadius * 2.2f, outerFogRadius * 2.2f, 4f));
        }

        private float CastWallRay(Vector2 origin, Vector2 dir)
        {
            int hitCount = Physics2D.Raycast(origin, dir, wallContactFilter, rayHits, maxSightDistance);
            RaycastHit2D bestHit = default;
            float bestDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hitCount; i++)
            {
                var h = rayHits[i];
                if (h.collider == null) continue;
                if (wallCompositeCollider != null && h.collider != wallCompositeCollider) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }

            if (!found)
            {
                return maxSightDistance;
            }

            RaycastHit2D hit = bestHit;
            float baseDist = hit.distance;

            // Compute desired push into the hit wall face so the wall you're looking at stays visible
            float desiredPush;
            if (hit.normal.y < -0.5f && dir.y > 0.15f)
            {
                // North wall: reveal full 2-tile-high hospital green & ceramic wall face
                desiredPush = Mathf.Min(maxNorthRayPush, northWallRevealHeight / Mathf.Max(0.22f, dir.y));
            }
            else
            {
                // Side/South wall: reveal crisp dark trim edge
                desiredPush = sideWallRevealDepth;
            }

            // Step-check inside wall collider so visibility NEVER leaks out the back of a wall into another room
            float safePush = 0f;
            const int steps = 8;
            Collider2D wallCol = wallCompositeCollider != null ? (Collider2D)wallCompositeCollider : hit.collider;

            for (int s = 1; s <= steps; s++)
            {
                float testPush = desiredPush * (s / (float)steps);
                Vector2 sample = origin + dir * (baseDist + testPush);
                if (wallCol.OverlapPoint(sample))
                {
                    safePush = testPush;
                }
                else
                {
                    break;
                }
            }

            return baseDist + safePush;
        }

        public void Configure(Transform target, CompositeCollider2D wallCollider, LayerMask wallsMask)
        {
            playerTarget = target;
            wallCompositeCollider = wallCollider;
            wallLayerMask = wallsMask;
        }
    }
}
