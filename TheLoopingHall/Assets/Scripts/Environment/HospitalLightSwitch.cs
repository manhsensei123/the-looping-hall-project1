using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Interactive wall-mounted room/corridor light switch.
    /// Strictly has 2 functions: ON and OFF (instant, no flicker).
    /// LOCKED when Hospital Main Power is OFF: cannot turn lights ON until the
    /// MainPowerBreakerPanel is restored, displaying a red No-Power icon instead.
    /// </summary>
    public class HospitalLightSwitch : MonoBehaviour
    {
        private static readonly Color LedOnColor = new Color(0.35f, 0.92f, 0.58f, 1f);
        private static readonly Color LedOffColor = new Color(0.92f, 0.35f, 0.30f, 1f);

        [Header("Switch Identity & Target")]
        [SerializeField] private string switchId = "Switch_Room";
        [SerializeField] private string targetZoneName = "MainEntrance";
        [SerializeField] private bool isSwitchOn = true;

        [Header("Interaction")]
        [SerializeField] private float interactionRadius = 2.1f;
        [SerializeField] private bool canPlayerInteract = true;

        [Header("Visual References")]
        [SerializeField] private SpriteRenderer switchRenderer;
        [SerializeField] private Sprite switchOnSprite;
        [SerializeField] private Sprite switchOffSprite;
        [SerializeField] private Sprite promptKeyESprite;
        [SerializeField] private Sprite promptNoPowerSprite;
        [SerializeField] private Light2D indicatorLight;
        [SerializeField] private Transform promptTransform;
        [SerializeField] private SpriteRenderer promptRenderer;

        [Header("Events")]
        public UnityEvent onSwitchedOn;
        public UnityEvent onSwitchedOff;
        public UnityEvent onBlockedByNoPower;

        private Transform playerTransform;
        private Vector3 promptBaseLocalPos = new Vector3(0f, 0.82f, 0f);
        private bool subscribedToManager;
        private float noPowerShakeTimer;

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
                HospitalLightingManager.Instance.OnMainPowerChanged -= HandleMainPowerChanged;
                subscribedToManager = false;
            }
        }

        private void Update()
        {
            if (!subscribedToManager) TrySubscribeManager();

            if (noPowerShakeTimer > 0f)
            {
                noPowerShakeTimer -= Time.deltaTime;
            }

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

            bool hasMainPower = HasMainPower();

            if (promptRenderer != null)
            {
                promptRenderer.enabled = inRange;
                if (inRange)
                {
                    if (!hasMainPower && promptNoPowerSprite != null)
                    {
                        promptRenderer.sprite = promptNoPowerSprite;
                    }
                    else if (promptKeyESprite != null)
                    {
                        promptRenderer.sprite = promptKeyESprite;
                    }

                    if (promptTransform != null)
                    {
                        float bob = Mathf.Sin(Time.time * 5.2f) * 0.06f;
                        float shakeX = noPowerShakeTimer > 0f ? Mathf.Sin(Time.time * 55f) * 0.08f : 0f;
                        promptTransform.localPosition = promptBaseLocalPos + new Vector3(shakeX, bob, 0f);
                    }
                }
            }

            if (inRange && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                ToggleSwitch();
            }
        }

        private bool HasMainPower()
        {
            var mgr = HospitalLightingManager.Instance;
            return mgr == null || mgr.IsMainPowerOn;
        }

        private bool IsClosestSwitchInRange(float myDistSq)
        {
            // Yield to MainPowerBreakerPanel if closer
            var breakers = FindObjectsByType<MainPowerBreakerPanel>(FindObjectsSortMode.None);
            for (int i = 0; i < breakers.Length; i++)
            {
                if (breakers[i] == null || !breakers[i].gameObject.activeInHierarchy) continue;
                float dSq = ((Vector2)playerTransform.position - (Vector2)breakers[i].transform.position).sqrMagnitude;
                if (dSq < myDistSq - 0.001f && dSq <= breakers[i].InteractionRadius * breakers[i].InteractionRadius)
                {
                    return false;
                }
            }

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
            HospitalLightingManager mgr = HospitalLightingManager.Instance != null
                ? HospitalLightingManager.Instance
                : FindFirstObjectByType<HospitalLightingManager>();

            // HARD POWER LOCK: When Main Power is OFF, room switches CANNOT turn lights ON!
            if (mgr != null && !mgr.IsMainPowerOn)
            {
                isSwitchOn = false;
                noPowerShakeTimer = 0.45f;
                UpdateVisuals();
                Debug.Log($"[HospitalLightSwitch] '{switchId}' has no power! Restore MainPowerBreakerPanel first.");
                onBlockedByNoPower?.Invoke();
                return;
            }

            isSwitchOn = turnOn;
            UpdateVisuals();

            if (!applyLighting || mgr == null) return;

            string zone = string.IsNullOrWhiteSpace(targetZoneName) ? "MainEntrance" : targetZoneName.Trim();

            if (isSwitchOn)
            {
                if (mgr.RestoreZoneLighting(zone))
                {
                    onSwitchedOn?.Invoke();
                }
            }
            else
            {
                // Instant clean OFF without flickering
                mgr.TriggerZoneBlackout(zone, sputterBeforeOff: false);
                onSwitchedOff?.Invoke();
            }
        }

        private void HandleMainPowerChanged(bool powerOn)
        {
            isSwitchOn = powerOn;
            UpdateVisuals();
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
            else if (HasMainPower() && (upper.Contains("RESTORE") || upper.Contains("NORMAL") || upper.Contains("ON")))
            {
                isSwitchOn = true;
                UpdateVisuals();
            }
        }

        private void UpdateVisuals()
        {
            bool hasPower = HasMainPower();
            bool effectiveOn = hasPower && isSwitchOn;

            if (switchRenderer != null)
            {
                if (effectiveOn && switchOnSprite != null) switchRenderer.sprite = switchOnSprite;
                else if (!effectiveOn && switchOffSprite != null) switchRenderer.sprite = switchOffSprite;
            }

            if (indicatorLight != null)
            {
                if (!hasPower)
                {
                    // Completely dead switch when main power is cut!
                    indicatorLight.intensity = 0f;
                    indicatorLight.enabled = false;
                }
                else
                {
                    indicatorLight.enabled = true;
                    indicatorLight.color = effectiveOn ? LedOnColor : LedOffColor;
                    indicatorLight.intensity = effectiveOn ? 0.22f : 0.28f;
                }
            }
        }

        private void TrySubscribeManager()
        {
            if (subscribedToManager) return;
            if (HospitalLightingManager.Instance != null)
            {
                HospitalLightingManager.Instance.OnLightingEventTriggered += HandleExternalLightingEvent;
                HospitalLightingManager.Instance.OnMainPowerChanged += HandleMainPowerChanged;
                subscribedToManager = true;
                UpdateVisuals();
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

            if (promptTransform == null) promptTransform = transform.Find("PromptKeyE");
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
            SpriteRenderer promptSr,
            Sprite keyESprite = null,
            Sprite noPowerSprite = null)
        {
            switchId = id;
            targetZoneName = string.IsNullOrEmpty(zone) ? "MainEntrance" : zone;
            isSwitchOn = initialOn;
            switchRenderer = GetComponent<SpriteRenderer>();
            switchOnSprite = onSp;
            switchOffSprite = offSp;
            if (keyESprite != null) promptKeyESprite = keyESprite;
            if (noPowerSprite != null) promptNoPowerSprite = noPowerSprite;
            indicatorLight = ledLight;
            promptTransform = promptTf;
            promptRenderer = promptSr;
            UpdateVisuals();
        }
    }
}
