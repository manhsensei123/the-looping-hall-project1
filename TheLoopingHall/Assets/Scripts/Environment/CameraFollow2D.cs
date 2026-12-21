using UnityEngine;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Smoothly follows the existing Player in 2D while preserving orthographic camera settings.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float smoothSpeed = 8f;
        [SerializeField] private Vector3 offset = new Vector3(0f, 0f, -10f);
        [SerializeField] private bool clampToBounds = false;
        [SerializeField] private Vector2 minBounds = new Vector2(0f, 0f);
        [SerializeField] private Vector2 maxBounds = new Vector2(112f, 80f);

        private void Start()
        {
            if (target == null)
            {
                GameObject playerObj = GameObject.Find("Player");
                if (playerObj != null)
                {
                    target = playerObj.transform;
                }
            }

            if (target != null)
            {
                transform.position = GetClampedPosition(target.position + offset);
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 desired = GetClampedPosition(target.position + offset);
            transform.position = Vector3.Lerp(transform.position, desired, smoothSpeed * Time.deltaTime);
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        public void SetBounds(Vector2 min, Vector2 max)
        {
            minBounds = min;
            maxBounds = max;
            clampToBounds = true;
        }

        private Vector3 GetClampedPosition(Vector3 pos)
        {
            if (clampToBounds)
            {
                pos.x = Mathf.Clamp(pos.x, minBounds.x, maxBounds.x);
                pos.y = Mathf.Clamp(pos.y, minBounds.y, maxBounds.y);
            }
            pos.z = offset.z;
            return pos;
        }
    }
}
