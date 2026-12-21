using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheLoopingHall.Environment
{
    public enum HospitalLightState
    {
        Normal = 0,
        EventFlicker = 1,
        Blackout = 2
    }

    /// <summary>
    /// Controls an individual hospital fluorescent light fixture.
    /// Supports normal subtle ballast hum/flicker, dramatic event-triggered horror flickering,
    /// and complete blackout (off completely), syncing nearby lamp sprites.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public class FluorescentLightController : MonoBehaviour
    {
        [Header("Zone & State")]
        [SerializeField] private string zoneName = "General";
        [SerializeField] private HospitalLightState currentState = HospitalLightState.Normal;

        [Header("Base Lighting")]
        [SerializeField] private float baseIntensity = 0.35f;

        [Header("Normal Subtle Flicker")]
        [SerializeField] private bool enableSubtleFlicker = false;
        [SerializeField] [Range(0f, 0.5f)] private float flickerStrength = 0.16f;
        [SerializeField] private float minIntervalSeconds = 2.8f;
        [SerializeField] private float maxIntervalSeconds = 7.5f;
        [SerializeField] private float dipDurationSeconds = 0.14f;

        [Header("Event Flicker Settings")]
        [SerializeField] [Range(0.2f, 1f)] private float eventFlickerIntensity = 0.88f;
        [SerializeField] private float eventFlickerSpeed = 24f;

        [Header("Progression Hook")]
        [SerializeField] [Range(0f, 1f)] private float deteriorationLevel = 0f;

        [Header("Optional Visual Lamp Sprite")]
        [SerializeField] private SpriteRenderer linkedLampSprite;

        private static readonly Color LampLitTint = Color.white;
        private static readonly Color LampOffTint = new Color(0.28f, 0.32f, 0.34f, 1f);

        private Light2D light2D;
        private float nextFlickerTime;
        private float flickerEndTime;
        private float seed;

        private float stateTimer;
        private bool hasTimedState;
        private HospitalLightState stateAfterTimer = HospitalLightState.Normal;

        public string ZoneName => zoneName;
        public HospitalLightState CurrentState => currentState;
        public float BaseIntensity => baseIntensity;

        private void Awake()
        {
            light2D = GetComponent<Light2D>();
            seed = Random.Range(0f, 100f);
            if (light2D != null && baseIntensity <= 0f)
            {
                baseIntensity = light2D.intensity;
            }

            if (linkedLampSprite == null)
            {
                FindNearestLampSprite();
            }

            ScheduleNextFlicker();
        }

        private void Update()
        {
            if (light2D == null) return;

            if (hasTimedState)
            {
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    hasTimedState = false;
                    if (stateAfterTimer == HospitalLightState.Blackout)
                    {
                        ApplyImmediateBlackout();
                    }
                    else
                    {
                        RestoreNormal();
                    }
                    return;
                }
            }

            switch (currentState)
            {
                case HospitalLightState.Blackout:
                    if (light2D.enabled)
                    {
                        light2D.intensity = 0f;
                        light2D.enabled = false;
                    }
                    break;

                case HospitalLightState.EventFlicker:
                    UpdateEventFlicker();
                    break;

                case HospitalLightState.Normal:
                default:
                    UpdateNormalState();
                    break;
            }
        }

        private void UpdateNormalState()
        {
            if (!light2D.enabled) light2D.enabled = true;

            if (!enableSubtleFlicker && deteriorationLevel <= 0.01f)
            {
                light2D.intensity = baseIntensity;
                return;
            }

            float hum = 1f + (Mathf.PerlinNoise(Time.time * 4.5f + seed, seed) - 0.5f) * 0.04f;
            float factor = hum;

            if (Time.time >= nextFlickerTime)
            {
                flickerEndTime = Time.time + dipDurationSeconds * Random.Range(0.75f, 1.35f);
                ScheduleNextFlicker();
            }

            if (Time.time < flickerEndTime)
            {
                float effectiveStrength = Mathf.Clamp(flickerStrength + deteriorationLevel * 0.25f, 0.05f, 0.55f);
                float subPulse = Mathf.PerlinNoise(Time.time * 45f + seed, 0f);
                factor = 1f - effectiveStrength * (0.65f + 0.35f * subPulse);
            }

            light2D.intensity = Mathf.Max(0.05f, baseIntensity * factor);
            if (linkedLampSprite != null)
            {
                linkedLampSprite.color = Color.Lerp(LampOffTint, LampLitTint, Mathf.Clamp01(factor));
            }
        }

        private void UpdateEventFlicker()
        {
            if (!light2D.enabled) light2D.enabled = true;

            float t = Time.time * eventFlickerSpeed + seed;
            float n1 = Mathf.PerlinNoise(t, seed * 0.37f);
            float n2 = Mathf.PerlinNoise(seed * 0.71f, t * 1.9f);
            float combined = n1 * 0.65f + n2 * 0.35f;

            float factor;
            if (combined < 0.34f * eventFlickerIntensity)
            {
                // Sharp fluorescent dropout
                factor = 0.02f;
            }
            else if (combined > 0.78f)
            {
                // Brief electrical surge
                factor = 1.15f;
            }
            else
            {
                factor = Mathf.Lerp(1f - eventFlickerIntensity * 0.75f, 0.95f, combined);
            }

            light2D.intensity = baseIntensity * factor;
            if (linkedLampSprite != null)
            {
                linkedLampSprite.color = factor < 0.15f ? LampOffTint : Color.Lerp(LampOffTint, LampLitTint, Mathf.Clamp01(factor));
            }
        }

        /// <summary>
        /// Triggers dramatic horror flickering on this fixture.
        /// If durationSeconds > 0, automatically transitions to Normal (or Blackout if endInBlackout is true).
        /// </summary>
        public void TriggerEventFlicker(float durationSeconds = 0f, bool endInBlackout = false, float strength = 0.88f)
        {
            if (light2D == null) light2D = GetComponent<Light2D>();
            currentState = HospitalLightState.EventFlicker;
            eventFlickerIntensity = Mathf.Clamp(strength, 0.2f, 1f);
            if (light2D != null) light2D.enabled = true;

            if (durationSeconds > 0f)
            {
                hasTimedState = true;
                stateTimer = durationSeconds;
                stateAfterTimer = endInBlackout ? HospitalLightState.Blackout : HospitalLightState.Normal;
            }
            else
            {
                hasTimedState = false;
            }
        }

        /// <summary>
        /// Turns the fixture completely OFF (with an optional brief 0.28s dying sputter).
        /// </summary>
        public void TriggerBlackout(bool sputterBeforeOff = false, float sputterDuration = 0.28f)
        {
            if (sputterBeforeOff && sputterDuration > 0.02f && gameObject.activeInHierarchy)
            {
                TriggerEventFlicker(sputterDuration, endInBlackout: true, strength: 0.96f);
            }
            else
            {
                ApplyImmediateBlackout();
            }
        }

        private void ApplyImmediateBlackout()
        {
            if (light2D == null) light2D = GetComponent<Light2D>();
            hasTimedState = false;
            currentState = HospitalLightState.Blackout;
            if (light2D != null)
            {
                light2D.intensity = 0f;
                light2D.enabled = false;
            }
            if (linkedLampSprite != null)
            {
                linkedLampSprite.color = LampOffTint;
            }
        }

        /// <summary>
        /// Restores the fixture back to its normal baseline state.
        /// </summary>
        public void RestoreNormal()
        {
            if (light2D == null) light2D = GetComponent<Light2D>();
            hasTimedState = false;
            currentState = HospitalLightState.Normal;
            if (light2D != null)
            {
                light2D.enabled = true;
                light2D.intensity = baseIntensity;
            }
            if (linkedLampSprite != null)
            {
                linkedLampSprite.color = LampLitTint;
            }
            ScheduleNextFlicker();
        }

        private void ScheduleNextFlicker()
        {
            float speedScale = Mathf.Lerp(1f, 0.45f, deteriorationLevel);
            float wait = Random.Range(minIntervalSeconds, maxIntervalSeconds) * speedScale;
            nextFlickerTime = Time.time + Mathf.Max(0.4f, wait);
        }

        private void FindNearestLampSprite()
        {
            GameObject decorRoot = GameObject.Find("Decorations");
            if (decorRoot == null) return;

            float bestDistSq = 4.0f * 4.0f;
            SpriteRenderer bestSr = null;
            Vector3 myPos = transform.position;

            var renderers = decorRoot.GetComponentsInChildren<SpriteRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                var sr = renderers[i];
                if (sr == null) continue;
                string n = sr.gameObject.name;
                if (!n.Contains("Lamp") && !n.Contains("Light")) continue;

                float dSq = (sr.transform.position - myPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestSr = sr;
                }
            }
            linkedLampSprite = bestSr;
        }

        public void Configure(float intensity, bool subtleFlicker, float strength = 0.16f)
        {
            baseIntensity = intensity;
            enableSubtleFlicker = subtleFlicker;
            flickerStrength = strength;
            if (light2D == null) light2D = GetComponent<Light2D>();
            if (light2D != null) light2D.intensity = intensity;
        }

        public void SetZoneInfo(string assignedZone, SpriteRenderer lampSprite = null)
        {
            if (!string.IsNullOrEmpty(assignedZone)) zoneName = assignedZone;
            if (lampSprite != null) linkedLampSprite = lampSprite;
        }
    }
}
