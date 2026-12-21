using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Interactive wall-mounted hospital light switch.
    /// Strictly has 2 functions only: ON and OFF (instant toggle, no flickering).
    /// Stand near the switch and press E to turn room (or entire hospital) lights ON or OFF.
    /// </summary>
    public class HospitalLightSwitch : MonoBehaviour
    {
        private static readonly Color LedOnColor = new Color(0.35f, 0.92f, 0.58f, 1f);
        private static readonly Color LedOffColor = new Color(0.92f, 0.35f, 0.30f, 1f);

        [Header("Switch Identity & Target")]
        [SerializeField] private string switchId = "Switch_Room";
        [Tooltip("Use 'ALL' for a master switch controlling the entire hospital, or a zone name (e.g. MainEntrance, OperatingRoom, PatientRoom_101).")]
        [SerializeField] private string targetZoneName = "ALL";
        [SerializeField] private bool isSwitchOn = true;

        [Header("Interaction")]
        [SerializeField] private float interactionRadius = 2.1f;
        [SerializeField] private bool canPlayerInteract = true;

        [Header("Visual References")]
        [SerializeField] private SpriteRenderer switchRenderer;
        [SerializeField] private Sprite switchOnSprite;
        [SerializeField] private Sprite switchOffSprite;
        [SerializeField] private Light2D indicatorLight;
        [SerializeField] private Transform promptTransform;
        [SerializeField] private SpriteRenderer promptRenderer;

        [Header("Events")]
        public UnityEvent onSwitchedOn;
        public UnityEvent onSwitchedOff;

        private Transform playerTransform;
        private Vector3 promptBaseLocalPos = new Vector3(0f, 0.82f, 0f);
        private bool subscribedToManager;

        public string SwitchId => switchId;
        public string TargetZoneName => targetZoneName;
        public bool IsSwitchOn => isSwitchOn;

        private void Awake()
        {
            ResolveReferences();
            UpdateVisuals();
            if (promptRenderer != null) promptRenderer.enabled = false;
        }

        private void Start()
        {
            ResolveReferences();
            TrySubscribeManager();
            UpdateVisuals();
        }

        private void OnDisable()
        {
            if (subscribedToManager && HospitalLightingManager.Instance != null)
            {
                HospitalLightingManager.Instance.OnLightingEventTriggered -= HandleExternalLightingEvent;
                subscribedToManager = false;
            }
        }

        private void Update()
        {
            if (!subscribedToManager) TrySubscribeManager();
            if (!canPlayerInteract)
            {
                if (promptRenderer != null && promptRenderer.enabled) promptRenderer.enabled = false;
                return;
            }

            if (playerTransform == null)
            {
                GameObject p = GameObject.Find("Player");
                if (p != null) playerTransform = p.transform;
                if (playerTransform == null) return;
            }

            float distSq = ((Vector2)playerTransform.position - (Vector2)transform.position).sqrMagnitude;
            bool inRange = distSq <= interactionRadius * interactionRadius && IsClosestSwitchInRange(distSq);

            if (promptRenderer != null)
            {
                promptRenderer.enabled = inRange;
                if (inRange && promptTransform != null)
                {
                    float bob = Mathf.Sin(Time.time * 5.2f) * 0.06f;
                    promptTransform.localPosition = promptBaseLocalPos + new Vector3(0f, bob, 0f);
                }
            }

            if (inRange && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                ToggleSwitch();
            }
        }

        private bool IsClosestSwitchInRange(float myDistSq)
        {
            var all = FindObjectsByType<HospitalLightSwitch>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var other = all[i];
                if (other == null || other == this || !other.canPlayerInteract || !other.gameObject.activeInHierarchy) continue;
                float dSq = ((Vector2)playerTransform.position - (Vector2)other.transform.position).sqrMagnitude;
                if (dSq <= other.interactionRadius * other.interactionRadius && dSq < myDistSq - 0.001f)
                {
                    return false;
                }
            }
            return true;
        }

        [ContextMenu("Toggle Light Switch (ON / OFF)")]
        public void ToggleSwitch()
        {
            SetSwitchState(!isSwitchOn, applyLighting: true);
        }

        public void SetSwitchState(bool turnOn, bool applyLighting = true)
        {
            isSwitchOn = turnOn;
            UpdateVisuals();

            if (!applyLighting) return;

            HospitalLightingManager mgr = HospitalLightingManager.Instance != null
                ? HospitalLightingManager.Instance
                : FindFirstObjectByType<HospitalLightingManager>();

            if (mgr == null) return;

            bool isAll = string.IsNullOrWhiteSpace(targetZoneName) ||
                         string.Equals(targetZoneName.Trim(), "ALL", StringComparison.OrdinalIgnoreCase);
            string zone = isAll ? null : targetZoneName.Trim();

            if (isSwitchOn)
            {
                if (isAll) mgr.RestoreAllLighting();
                else mgr.RestoreZoneLighting(zone);
                onSwitchedOn?.Invoke();
            }
            else
            {
                // Instant clean OFF without flickering
                if (isAll) mgr.TriggerBlackoutAll(sputterBeforeOff: false);
                else mgr.TriggerZoneBlackout(zone, sputterBeforeOff: false);
                onSwitchedOff?.Invoke();
            }
        }

        private void HandleExternalLightingEvent(string eventString)
        {
            if (string.IsNullOrWhiteSpace(eventString)) return;

            string cmd = eventString;
            string zone = "ALL";
            int colon = eventString.IndexOf(':');
            if (colon > 0)
            {
                cmd = eventString.Substring(0, colon).Trim();
                zone = eventString.Substring(colon + 1).Trim();
            }

            bool affectsMe = string.Equals(zone, "ALL", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(zone, targetZoneName, StringComparison.OrdinalIgnoreCase);

            if (!affectsMe) return;

            string upper = cmd.ToUpperInvariant();
            if (upper.Contains("BLACKOUT") || upper.Contains("OFF"))
            {
                isSwitchOn = false;
                UpdateVisuals();
            }
            else if (upper.Contains("RESTORE") || upper.Contains("NORMAL") || upper.Contains("ON"))
            {
                isSwitchOn = true;
                UpdateVisuals();
            }
        }

        private void UpdateVisuals()
        {
            if (switchRenderer != null)
            {
                if (isSwitchOn && switchOnSprite != null) switchRenderer.sprite = switchOnSprite;
                else if (!isSwitchOn && switchOffSprite != null) switchRenderer.sprite = switchOffSprite;
            }

            if (indicatorLight != null)
            {
                indicatorLight.color = isSwitchOn ? LedOnColor : LedOffColor;
                indicatorLight.intensity = isSwitchOn ? 0.22f : 0.28f;
            }
        }

        private void TrySubscribeManager()
        {
            if (subscribedToManager) return;
            if (HospitalLightingManager.Instance != null)
            {
                HospitalLightingManager.Instance.OnLightingEventTriggered += HandleExternalLightingEvent;
                subscribedToManager = true;
            }
        }

        private void ResolveReferences()
        {
            if (switchRenderer == null) switchRenderer = GetComponent<SpriteRenderer>();

            if (indicatorLight == null)
            {
                Transform led = transform.Find("SwitchIndicatorLED");
                if (led != null) indicatorLight = led.GetComponent<Light2D>();
            }

            if (promptTransform == null)
            {
                promptTransform = transform.Find("PromptKeyE");
            }

            if (promptRenderer == null && promptTransform != null)
            {
                promptRenderer = promptTransform.GetComponent<SpriteRenderer>();
            }
        }

        public void Configure(
            string id,
            string zone,
            bool initialOn,
            Sprite onSp,
            Sprite offSp,
            Light2D ledLight,
            Transform promptTf,
            SpriteRenderer promptSr)
        {
            switchId = id;
            targetZoneName = string.IsNullOrEmpty(zone) ? "ALL" : zone;
            isSwitchOn = initialOn;
            switchRenderer = GetComponent<SpriteRenderer>();
            switchOnSprite = onSp;
            switchOffSprite = offSp;
            indicatorLight = ledLight;
            promptTransform = promptTf;
            promptRenderer = promptSr;
            UpdateVisuals();
        }
    }
}
