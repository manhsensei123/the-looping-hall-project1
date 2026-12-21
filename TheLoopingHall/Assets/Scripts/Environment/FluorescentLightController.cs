using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Controls subtle, realistic fluorescent hospital lighting with configurable
    /// occasional ballast flicker and a deterioration parameter for future horror progression.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public class FluorescentLightController : MonoBehaviour
    {
        [Header("Base Lighting")]
        [SerializeField] private float baseIntensity = 0.55f;

        [Header("Subtle Flicker Settings")]
        [SerializeField] private bool enableSubtleFlicker = false;
        [SerializeField] [Range(0f, 0.5f)] private float flickerStrength = 0.16f;
        [SerializeField] private float minIntervalSeconds = 2.8f;
        [SerializeField] private float maxIntervalSeconds = 7.5f;
        [SerializeField] private float dipDurationSeconds = 0.14f;

        [Header("Progression Hook")]
        [SerializeField] [Range(0f, 1f)] private float deteriorationLevel = 0f;

        private Light2D light2D;
        private float nextFlickerTime;
        private float flickerEndTime;
        private float seed;

        private void Awake()
        {
            light2D = GetComponent<Light2D>();
            seed = Random.Range(0f, 100f);
            if (light2D != null && baseIntensity <= 0f)
            {
                baseIntensity = light2D.intensity;
            }
            ScheduleNextFlicker();
        }

        private void Update()
        {
            if (light2D == null) return;

            if (!enableSubtleFlicker && deteriorationLevel <= 0.01f)
            {
                return;
            }

            // Very slight continuous fluorescent hum (+/- 2%)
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

            light2D.intensity = Mathf.Max(0.06f, baseIntensity * factor);
        }

        private void ScheduleNextFlicker()
        {
            float speedScale = Mathf.Lerp(1f, 0.45f, deteriorationLevel);
            float wait = Random.Range(minIntervalSeconds, maxIntervalSeconds) * speedScale;
            nextFlickerTime = Time.time + Mathf.Max(0.4f, wait);
        }

        public void Configure(float intensity, bool subtleFlicker, float strength = 0.16f)
        {
            baseIntensity = intensity;
            enableSubtleFlicker = subtleFlicker;
            flickerStrength = strength;
            if (light2D == null) light2D = GetComponent<Light2D>();
            if (light2D != null) light2D.intensity = intensity;
        }
    }
}
