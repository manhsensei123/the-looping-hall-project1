using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Distinct heavy industrial Main Power Breaker Panel (Bảng Công Tắc Nguồn).
    /// Used by the player to restore electricity across the entire hospital after a blackout event,
    /// or to manually cut/restore the hospital's main power supply.
    /// While this breaker is OFF, all normal room light switches are locked and cannot turn lights on.
    /// </summary>
    public class MainPowerBreakerPanel : MonoBehaviour
    {
        private static readonly Color BeaconOnColor = new Color(0.32f, 0.94f, 0.58f, 1f);
        private static readonly Color BeaconOffColor = new Color(0.96f, 0.28f, 0.24f, 1f);

        [Header("Breaker Identity")]
        [SerializeField] private string breakerId = "MainPowerBreakerPanel";
        [SerializeField] private float interactionRadius = 2.4f;

        [Header("Visual References")]
        [SerializeField] private SpriteRenderer panelRenderer;
        [SerializeField] private Sprite panelOnSprite;
        [SerializeField] private Sprite panelOffSprite;
        [SerializeField] private Light2D beaconLight;
        [SerializeField] private Transform promptTransform;
        [SerializeField] private SpriteRenderer promptRenderer;

        [Header("Events")]
        public UnityEvent onMainPowerRestored;
        public UnityEvent onMainPowerCut;

        private Transform playerTransform;
        private Vector3 promptBaseLocalPos = new Vector3(0f, 1.25f, 0f);
        private bool subscribed;

        public string BreakerId => breakerId;
        public float InteractionRadius => interactionRadius;

        private void Awake()
        {
            ResolveReferences();
            if (promptRenderer != null) promptRenderer.enabled = false;
            UpdateVisuals();
        }

        private void Start()
        {
            ResolveReferences();
            TrySubscribe();
            UpdateVisuals();
        }

        private void OnDisable()
        {
            if (subscribed && HospitalLightingManager.Instance != null)
            {
                HospitalLightingManager.Instance.OnMainPowerChanged -= HandleMainPowerChanged;
                subscribed = false;
            }
        }

        private void Update()
        {
            if (!subscribed) TrySubscribe();

            bool powerOn = IsPowerOn();

            // Emergency red pulse in the dark when Main Power is tripped OFF so player can locate the panel
            if (beaconLight != null && !powerOn)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.8f);
                beaconLight.color = BeaconOffColor;
                beaconLight.intensity = Mathf.Lerp(0.30f, 0.85f, pulse);
            }

            if (playerTransform == null)
            {
                GameObject p = GameObject.Find("Player");
                if (p != null) playerTransform = p.transform;
                if (playerTransform == null) return;
            }

            float distSq = ((Vector2)playerTransform.position - (Vector2)transform.position).sqrMagnitude;
            bool inRange = distSq <= interactionRadius * interactionRadius;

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
                ToggleMainPower();
            }
        }

        [ContextMenu("Toggle Main Power Breaker")]
        public void ToggleMainPower()
        {
            HospitalLightingManager mgr = HospitalLightingManager.Instance != null
                ? HospitalLightingManager.Instance
                : FindFirstObjectByType<HospitalLightingManager>();

            if (mgr == null) return;

            bool newPowerState = !mgr.IsMainPowerOn;
            mgr.SetMainPower(newPowerState, sputterOnOff: false);
            UpdateVisuals();

            if (newPowerState)
            {
                Debug.Log("[MainPowerBreakerPanel] Main hospital power RESTORED!");
                onMainPowerRestored?.Invoke();
            }
            else
            {
                Debug.Log("[MainPowerBreakerPanel] Main hospital power CUT OFF!");
                onMainPowerCut?.Invoke();
            }
        }

        private bool IsPowerOn()
        {
            return HospitalLightingManager.Instance == null || HospitalLightingManager.Instance.IsMainPowerOn;
        }

        private void HandleMainPowerChanged(bool powerOn)
        {
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            bool powerOn = IsPowerOn();

            if (panelRenderer != null)
            {
                if (powerOn && panelOnSprite != null) panelRenderer.sprite = panelOnSprite;
                else if (!powerOn && panelOffSprite != null) panelRenderer.sprite = panelOffSprite;
            }

            if (beaconLight != null)
            {
                beaconLight.enabled = true;
                beaconLight.color = powerOn ? BeaconOnColor : BeaconOffColor;
                beaconLight.intensity = powerOn ? 0.35f : 0.65f;
                beaconLight.pointLightOuterRadius = powerOn ? 1.5f : 2.6f;
            }
        }

        private void TrySubscribe()
        {
            if (subscribed) return;
            if (HospitalLightingManager.Instance != null)
            {
                HospitalLightingManager.Instance.OnMainPowerChanged += HandleMainPowerChanged;
                subscribed = true;
                UpdateVisuals();
            }
        }

        private void ResolveReferences()
        {
            if (panelRenderer == null) panelRenderer = GetComponent<SpriteRenderer>();
            if (beaconLight == null)
            {
                Transform b = transform.Find("BreakerBeaconLED");
                if (b != null) beaconLight = b.GetComponent<Light2D>();
            }
            if (promptTransform == null) promptTransform = transform.Find("PromptKeyE");
            if (promptRenderer == null && promptTransform != null)
            {
                promptRenderer = promptTransform.GetComponent<SpriteRenderer>();
            }
        }

        public void Configure(
            string id,
            Sprite onSp,
            Sprite offSp,
            Light2D beacon,
            Transform promptTf,
            SpriteRenderer promptSr)
        {
            breakerId = id;
            panelRenderer = GetComponent<SpriteRenderer>();
            panelOnSprite = onSp;
            panelOffSprite = offSp;
            beaconLight = beacon;
            promptTransform = promptTf;
            promptRenderer = promptSr;
            UpdateVisuals();
        }
    }
}
