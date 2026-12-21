using UnityEngine;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Sorts Player and floor-standing furniture accurately by their grounded base/feet world Y,
    /// ensuring correct front/behind occlusion regardless of sprite pivot height.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public class YSortByFeet : MonoBehaviour
    {
        [SerializeField] private float feetOffsetY = 0f;
        [SerializeField] private bool updateEveryFrame = false;

        private SpriteRenderer sr;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            UpdateSortingOrder();
        }

        private void OnEnable()
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            UpdateSortingOrder();
        }

        private void LateUpdate()
        {
            if (updateEveryFrame || !Application.isPlaying)
            {
                UpdateSortingOrder();
            }
        }

        public void UpdateSortingOrder()
        {
            if (sr == null) return;
            float feetY = transform.position.y + feetOffsetY * transform.lossyScale.y;
            sr.sortingOrder = Mathf.RoundToInt(-feetY * 100f);
        }

        public void Configure(float offsetY, bool dynamicObject)
        {
            feetOffsetY = offsetY;
            updateEveryFrame = dynamicObject;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            UpdateSortingOrder();
        }
    }
}
