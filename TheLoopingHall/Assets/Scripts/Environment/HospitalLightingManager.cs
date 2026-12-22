using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Central Hospital Lighting & Main Power System.
    ///
    /// Standardized Trigger IDs (pass to HospitalLightingManager.TriggerEvent("...")):
    ///   - "LIGHT_FLICKER"          : Flicker all hospital lights continuously
    ///   - "LIGHT_BLACKOUT"         : Cut MAIN POWER to entire hospital (locks all room switches until MainPowerBreakerPanel is restored!)
    ///   - "LIGHT_FLICKER_THEN_OFF" : Flicker violently (2.0s) then cut MAIN POWER to entire hospital
    ///   - "LIGHT_RESTORE" / "POWER_ON" : Restore MAIN POWER & normal hospital lighting
    ///   - Zone-scoped variants     : "LIGHT_FLICKER:<ZoneName>", "LIGHT_BLACKOUT:<ZoneName>", "LIGHT_RESTORE:<ZoneName>"
    /// </summary>
    public class HospitalLightingManager : MonoBehaviour
    {
        public const string TRIGGER_FLICKER = "LIGHT_FLICKER";
        public const string TRIGGER_BLACKOUT = "LIGHT_BLACKOUT";
        public const string TRIGGER_FLICKER_THEN_OFF = "LIGHT_FLICKER_THEN_OFF";
        public const string TRIGGER_RESTORE = "LIGHT_RESTORE";
        public const string TRIGGER_POWER_OFF = "POWER_OFF";
        public const string TRIGGER_POWER_ON = "POWER_ON";

        public static HospitalLightingManager Instance { get; private set; }

        [Header("Scene Light References")]
        [SerializeField] private Light2D globalAmbientLight;
        [SerializeField] private List<FluorescentLightController> hospitalLights = new List<FluorescentLightController>();

        [Header("Main Power & Ambient Darkness")]
        [SerializeField] private bool isMainPowerOn = true;
        [SerializeField] private float normalAmbientIntensity = 0.045f;
        [SerializeField] private float blackoutAmbientIntensity = 0.008f;
        [SerializeField] private float defaultFlickerBeforeOffSeconds = 2.0f;

        [Header("Events (Optional Hooks for Audio / Sanity / Monster AI)")]
        public UnityEvent onLightsFlickerStarted;
        public UnityEvent onLightsBlackout;
        public UnityEvent onLightsRestored;

        public event Action<string> OnLightingEventTriggered;
        public event Action<bool> OnMainPowerChanged;

        private HospitalLightState globalState = HospitalLightState.Normal;
        private float pendingAmbientBlackoutTimer;
        private bool waitingForAmbientBlackout;

        public HospitalLightState CurrentGlobalState => globalState;
        public bool IsMainPowerOn => isMainPowerOn;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (hospitalLights == null || hospitalLights.Count == 0)
            {
                RefreshLightRegistry();
            }

            if (globalAmbientLight != null && normalAmbientIntensity <= 0f)
            {
                normalAmbientIntensity = globalAmbientLight.intensity;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.isInDarkness = !isMainPowerOn;
            }
        }

        private void Update()
        {
            if (waitingForAmbientBlackout)
            {
                pendingAmbientBlackoutTimer -= Time.deltaTime;
                if (pendingAmbientBlackoutTimer <= 0f)
                {
                    waitingForAmbientBlackout = false;
                    SetMainPowerInternal(false);
                    ApplyAmbientBlackout(true);
                    globalState = HospitalLightState.Blackout;
                    onLightsBlackout?.Invoke();
                    OnLightingEventTriggered?.Invoke(TRIGGER_BLACKOUT);
                }
            }
        }

        public static void TriggerEvent(string triggerName)
        {
            if (Instance == null)
            {
                Instance = FindFirstObjectByType<HospitalLightingManager>();
            }
            if (Instance == null)
            {
                Debug.LogWarning($"[HospitalLightingManager] Cannot execute '{triggerName}': no manager in scene.");
                return;
            }
            Instance.TriggerByName(triggerName);
        }

        public void TriggerByName(string triggerName)
        {
            if (string.IsNullOrWhiteSpace(triggerName)) return;

            string trimmed = triggerName.Trim();
            string command = trimmed;
            string targetZone = null;

            int colonIdx = trimmed.IndexOf(':');
            if (colonIdx > 0)
            {
                command = trimmed.Substring(0, colonIdx).Trim();
                targetZone = trimmed.Substring(colonIdx + 1).Trim();
            }

            command = command.ToUpperInvariant();
            bool hasZone = !string.IsNullOrEmpty(targetZone) && !string.Equals(targetZone, "ALL", StringComparison.OrdinalIgnoreCase);

            switch (command)
            {
                case TRIGGER_FLICKER:
                case "FLICKER":
                    if (!isMainPowerOn) return;
                    if (hasZone) TriggerZoneFlicker(targetZone, 0f);
                    else TriggerFlickerAll(0f);
                    break;

                case TRIGGER_BLACKOUT:
                case TRIGGER_POWER_OFF:
                case "LIGHT_OFF":
                case "BLACKOUT":
                case "OFF":
                    if (hasZone) TriggerZoneBlackout(targetZone, sputterBeforeOff: true);
                    else TriggerBlackoutAll(sputterBeforeOff: true);
                    break;

                case TRIGGER_FLICKER_THEN_OFF:
                case "FLICKER_THEN_BLACKOUT":
                    if (hasZone) TriggerZoneFlickerThenBlackout(targetZone, defaultFlickerBeforeOffSeconds);
                    else TriggerFlickerThenBlackoutAll(defaultFlickerBeforeOffSeconds);
                    break;

                case TRIGGER_RESTORE:
                case TRIGGER_POWER_ON:
                case "LIGHT_ON":
                case "LIGHT_NORMAL":
                case "RESTORE":
                    if (hasZone) RestoreZoneLighting(targetZone);
                    else RestoreAllLighting();
                    break;

                default:
                    Debug.LogWarning($"[HospitalLightingManager] Unknown lighting trigger: '{triggerName}'");
                    return;
            }

            Debug.Log($"[HospitalLightingManager] Executed trigger: {trimmed} (MainPower={isMainPowerOn})");
            OnLightingEventTriggered?.Invoke(trimmed);
        }

        // =====================================================================
        // MAIN POWER BREAKER CONTROL
        // =====================================================================

        /// <summary>
        /// Called by the MainPowerBreakerPanel (or scripts) to restore or cut entire hospital main power.
        /// </summary>
        public void SetMainPower(bool powerOn, bool sputterOnOff = false)
        {
            if (powerOn)
            {
                RestoreAllLighting();
                OnLightingEventTriggered?.Invoke(TRIGGER_POWER_ON);
            }
            else
            {
                TriggerBlackoutAll(sputterBeforeOff: sputterOnOff);
                OnLightingEventTriggered?.Invoke(TRIGGER_POWER_OFF);
            }
        }

        private void SetMainPowerInternal(bool powerOn)
        {
            if (isMainPowerOn == powerOn) return;
            isMainPowerOn = powerOn;
            OnMainPowerChanged?.Invoke(isMainPowerOn);
        }

        // =====================================================================
        // HOSPITAL-WIDE LIGHTING CONTROLS
        // =====================================================================

        public void TriggerFlickerAll(float durationSeconds = 0f)
        {
            if (!isMainPowerOn) return;
            EnsureRegistry();
            waitingForAmbientBlackout = false;
            globalState = HospitalLightState.EventFlicker;

            for (int i = 0; i < hospitalLights.Count; i++)
            {
                if (hospitalLights[i] != null)
                {
                    hospitalLights[i].TriggerEventFlicker(durationSeconds, endInBlackout: false, strength: 0.90f);
                }
            }

            onLightsFlickerStarted?.Invoke();
        }

        public void TriggerBlackoutAll(bool sputterBeforeOff = true)
        {
            EnsureRegistry();
            waitingForAmbientBlackout = false;
            globalState = HospitalLightState.Blackout;
            SetMainPowerInternal(false);

            for (int i = 0; i < hospitalLights.Count; i++)
            {
                if (hospitalLights[i] != null)
                {
                    hospitalLights[i].TriggerBlackout(sputterBeforeOff, sputterDuration: 0.30f);
                }
            }

            ApplyAmbientBlackout(true);
            onLightsBlackout?.Invoke();
        }

        public void TriggerFlickerThenBlackoutAll(float flickerSeconds = 2.0f)
        {
            EnsureRegistry();
            float dur = Mathf.Max(0.2f, flickerSeconds);
            globalState = HospitalLightState.EventFlicker;

            for (int i = 0; i < hospitalLights.Count; i++)
            {
                if (hospitalLights[i] != null)
                {
                    hospitalLights[i].TriggerEventFlicker(dur, endInBlackout: true, strength: 0.95f);
                }
            }

            waitingForAmbientBlackout = true;
            pendingAmbientBlackoutTimer = dur;
            onLightsFlickerStarted?.Invoke();
        }

        public void RestoreAllLighting()
        {
            EnsureRegistry();
            waitingForAmbientBlackout = false;
            globalState = HospitalLightState.Normal;
            SetMainPowerInternal(true);

            for (int i = 0; i < hospitalLights.Count; i++)
            {
                if (hospitalLights[i] != null)
                {
                    hospitalLights[i].RestoreNormal();
                }
            }

            ApplyAmbientBlackout(false);
            onLightsRestored?.Invoke();
        }

        // =====================================================================
        // ZONE-SPECIFIC LIGHTING CONTROLS
        // =====================================================================

        public void TriggerZoneFlicker(string zoneName, float durationSeconds = 0f)
        {
            if (!isMainPowerOn) return;
            EnsureRegistry();
            int matched = 0;
            for (int i = 0; i < hospitalLights.Count; i++)
            {
                var l = hospitalLights[i];
                if (l != null && string.Equals(l.ZoneName, zoneName, StringComparison.OrdinalIgnoreCase))
                {
                    l.TriggerEventFlicker(durationSeconds, endInBlackout: false, strength: 0.90f);
                    matched++;
                }
            }
            if (matched > 0) onLightsFlickerStarted?.Invoke();
        }

        public void TriggerZoneBlackout(string zoneName, bool sputterBeforeOff = true)
        {
            EnsureRegistry();
            int matched = 0;
            for (int i = 0; i < hospitalLights.Count; i++)
            {
                var l = hospitalLights[i];
                if (l != null && string.Equals(l.ZoneName, zoneName, StringComparison.OrdinalIgnoreCase))
                {
                    l.TriggerBlackout(sputterBeforeOff, sputterDuration: 0.28f);
                    matched++;
                }
            }
            if (matched > 0) onLightsBlackout?.Invoke();
        }

        public void TriggerZoneFlickerThenBlackout(string zoneName, float flickerSeconds = 2.0f)
        {
            EnsureRegistry();
            float dur = Mathf.Max(0.2f, flickerSeconds);
            int matched = 0;
            for (int i = 0; i < hospitalLights.Count; i++)
            {
                var l = hospitalLights[i];
                if (l != null && string.Equals(l.ZoneName, zoneName, StringComparison.OrdinalIgnoreCase))
                {
                    l.TriggerEventFlicker(dur, endInBlackout: true, strength: 0.95f);
                    matched++;
                }
            }
            if (matched > 0) onLightsFlickerStarted?.Invoke();
        }

        /// <summary>
        /// Attempts to restore lights in a specific room/zone.
        /// Returns false and does nothing if Hospital Main Power is currently OFF!
        /// </summary>
        public bool RestoreZoneLighting(string zoneName)
        {
            if (!isMainPowerOn)
            {
                Debug.Log($"[HospitalLightingManager] Cannot turn on '{zoneName}': Main Power is OFF! Restore MainPowerBreakerPanel first.");
                return false;
            }

            EnsureRegistry();
            for (int i = 0; i < hospitalLights.Count; i++)
            {
                var l = hospitalLights[i];
                if (l != null && string.Equals(l.ZoneName, zoneName, StringComparison.OrdinalIgnoreCase))
                {
                    l.RestoreNormal();
                }
            }
            return true;
        }

        private void ApplyAmbientBlackout(bool isBlackout)
        {
            if (globalAmbientLight != null)
            {
                globalAmbientLight.intensity = isBlackout ? blackoutAmbientIntensity : normalAmbientIntensity;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.isInDarkness = isBlackout;
            }
        }

        private void EnsureRegistry()
        {
            if (hospitalLights == null || hospitalLights.Count == 0)
            {
                RefreshLightRegistry();
            }
        }

        public void RefreshLightRegistry()
        {
            hospitalLights.Clear();
            var found = FindObjectsByType<FluorescentLightController>(FindObjectsSortMode.None);
            hospitalLights.AddRange(found);

            if (globalAmbientLight == null)
            {
                GameObject globalObj = GameObject.Find("GlobalLight_2D");
                if (globalObj != null) globalAmbientLight = globalObj.GetComponent<Light2D>();
            }
        }

        public void ConfigureReferences(Light2D ambient, List<FluorescentLightController> fixtures)
        {
            globalAmbientLight = ambient;
            if (ambient != null) normalAmbientIntensity = ambient.intensity;
            hospitalLights = new List<FluorescentLightController>(fixtures);
        }

        [ContextMenu("Test Event: LIGHT_FLICKER")]
        private void ContextTestFlicker() => TriggerByName(TRIGGER_FLICKER);

        [ContextMenu("Test Event: LIGHT_BLACKOUT (Cut Main Power)")]
        private void ContextTestBlackout() => TriggerByName(TRIGGER_BLACKOUT);

        [ContextMenu("Test Event: LIGHT_FLICKER_THEN_OFF (Cut Main Power)")]
        private void ContextTestFlickerThenOff() => TriggerByName(TRIGGER_FLICKER_THEN_OFF);

        [ContextMenu("Test Event: LIGHT_RESTORE (Restore Main Power)")]
        private void ContextTestRestore() => TriggerByName(TRIGGER_RESTORE);
    }
}
