using UnityEngine;
using UnityEngine.Events;

namespace TheLoopingHall.Environment
{
    public enum HospitalLightEventType
    {
        Flicker = 0,
        Blackout = 1,
        FlickerThenBlackout = 2,
        RestoreNormal = 3
    }

    /// <summary>
    /// Trigger zone (or remotely callable event node) that causes hospital lights
    /// to flicker violently or turn completely OFF when the Player enters or when activated by code.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class HospitalLightTriggerZone : MonoBehaviour
    {
        [Header("Trigger Identity")]
        [Tooltip("Unique name used to identify or remotely invoke this trigger.")]
        [SerializeField] private string triggerId = "Trigger_LightFlicker";

        [Header("Lighting Action")]
        [SerializeField] private HospitalLightEventType eventType = HospitalLightEventType.Flicker;
        [Tooltip("Leave empty or 'ALL' to affect the entire hospital, or enter a zone name (e.g. LoopingCorridor, OperatingRoom, MainCorridor).")]
        [SerializeField] private string targetZoneName = "ALL";
        [Tooltip("For Flicker: 0 = flicker indefinitely; > 0 = flicker for N seconds then restore. For FlickerThenBlackout: seconds of flicker before complete blackout.")]
        [SerializeField] private float flickerDurationSeconds = 0f;

        [Header("Activation Rules")]
        [SerializeField] private bool triggerOnPlayerEnter = true;
        [SerializeField] private bool triggerOnce = true;

        [Header("Optional Extra Callbacks (Audio / Dialogue / Sanity)")]
        public UnityEvent onTriggered;

        private bool hasTriggered;

        public string TriggerId => triggerId;
        public bool HasTriggered => hasTriggered;

        private void Reset()
        {
            var col = GetComponent<BoxCollider2D>();
            if (col != null) col.isTrigger = true;
        }

        private void Awake()
        {
            var col = GetComponent<BoxCollider2D>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!triggerOnPlayerEnter) return;
            if (triggerOnce && hasTriggered) return;

            if (IsPlayerCollider(other))
            {
                ActivateTrigger();
            }
        }

        private static bool IsPlayerCollider(Collider2D other)
        {
            if (other == null) return false;
            if (other.name == "Player") return true;
            if (other.GetComponent<player_movement>() != null) return true;
            if (other.transform.root != null && other.transform.root.GetComponent<player_movement>() != null) return true;
            return false;
        }

        /// <summary>
        /// Fires this lighting event immediately (can be called from OnTriggerEnter2D, Dialogue, Timeline, or C#).
        /// </summary>
        [ContextMenu("Activate Trigger Now")]
        public void ActivateTrigger()
        {
            if (triggerOnce && hasTriggered) return;
            hasTriggered = true;

            HospitalLightingManager mgr = HospitalLightingManager.Instance != null
                ? HospitalLightingManager.Instance
                : FindFirstObjectByType<HospitalLightingManager>();

            if (mgr == null)
            {
                Debug.LogWarning($"[HospitalLightTriggerZone] '{triggerId}' activated, but no HospitalLightingManager found in scene.");
                return;
            }

            bool allHospital = string.IsNullOrWhiteSpace(targetZoneName) ||
                               string.Equals(targetZoneName.Trim(), "ALL", System.StringComparison.OrdinalIgnoreCase);
            string zone = allHospital ? null : targetZoneName.Trim();

            switch (eventType)
            {
                case HospitalLightEventType.Flicker:
                    if (allHospital) mgr.TriggerFlickerAll(flickerDurationSeconds);
                    else mgr.TriggerZoneFlicker(zone, flickerDurationSeconds);
                    break;

                case HospitalLightEventType.Blackout:
                    if (allHospital) mgr.TriggerBlackoutAll(sputterBeforeOff: true);
                    else mgr.TriggerZoneBlackout(zone, sputterBeforeOff: true);
                    break;

                case HospitalLightEventType.FlickerThenBlackout:
                    float dur = flickerDurationSeconds > 0.1f ? flickerDurationSeconds : 2.0f;
                    if (allHospital) mgr.TriggerFlickerThenBlackoutAll(dur);
                    else mgr.TriggerZoneFlickerThenBlackout(zone, dur);
                    break;

                case HospitalLightEventType.RestoreNormal:
                    if (allHospital) mgr.RestoreAllLighting();
                    else mgr.RestoreZoneLighting(zone);
                    break;
            }

            Debug.Log($"[HospitalLightTriggerZone] Triggered '{triggerId}' ({eventType}, Scope={(allHospital ? "ALL" : zone)})");
            onTriggered?.Invoke();
        }

        public void ResetTriggerState()
        {
            hasTriggered = false;
        }

        /// <summary>
        /// Static helper so any external script can trigger a placed scene trigger by its triggerId or GameObject name.
        /// </summary>
        public static bool TriggerById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            var all = FindObjectsByType<HospitalLightTriggerZone>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].triggerId, id, System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(all[i].gameObject.name, id, System.StringComparison.OrdinalIgnoreCase))
                {
                    all[i].ActivateTrigger();
                    return true;
                }
            }
            return false;
        }

        public void Configure(
            string id,
            HospitalLightEventType type,
            string zone,
            float duration,
            bool onEnter = true,
            bool once = true)
        {
            triggerId = id;
            eventType = type;
            targetZoneName = string.IsNullOrEmpty(zone) ? "ALL" : zone;
            flickerDurationSeconds = duration;
            triggerOnPlayerEnter = onEnter;
            triggerOnce = once;
        }

        private void OnDrawGizmos()
        {
            var col = GetComponent<BoxCollider2D>();
            if (col == null) return;

            Color c = eventType == HospitalLightEventType.Blackout || eventType == HospitalLightEventType.FlickerThenBlackout
                ? new Color(0.95f, 0.30f, 0.25f, 0.28f)
                : new Color(0.95f, 0.85f, 0.30f, 0.28f);

            Gizmos.color = c;
            Vector3 center = transform.TransformPoint(col.offset);
            Vector3 size = new Vector3(col.size.x * transform.lossyScale.x, col.size.y * transform.lossyScale.y, 0.1f);
            Gizmos.DrawCube(center, size);
            Gizmos.color = new Color(c.r, c.g, c.b, 0.85f);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
