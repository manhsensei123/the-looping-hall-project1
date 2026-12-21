using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Controls the physical handheld flashlight object and directional URP 2D cone beam
    /// attached to the existing Player. Reads facing direction from existing Animator parameters
    /// (inputX/inputY, lastInputX/lastInputY) without modifying player_movement.
    /// Press F to toggle ON/OFF.
    /// </summary>
    public class PlayerFlashlight2D : MonoBehaviour
    {
        [Header("Hierarchy References")]
        [SerializeField] private Transform flashlightPivot;
        [SerializeField] private SpriteRenderer flashlightRenderer;
        [SerializeField] private Sprite flashlightOnSprite;
        [SerializeField] private Sprite flashlightOffSprite;
        [SerializeField] private Light2D beamLight;
        [SerializeField] private Light2D spillLight;

        [Header("Handheld Positioning")]
        [SerializeField] private bool startTurnedOn = true;
        [SerializeField] private float rotationSpeed = 720f;
        [SerializeField] private Vector2 defaultFacingDirection = Vector2.down;
        [SerializeField] private float handOrbitRadius = 0.42f;
        [SerializeField] private float rightHandLateralOffset = 0.10f;
        [SerializeField] private float lensTipOffset = 0.34f;

        [Header("Beam Parameters")]
        [SerializeField] [Range(20f, 120f)] private float outerBeamAngle = 55f;
        [SerializeField] [Range(10f, 90f)] private float innerBeamAngle = 28f;
        [SerializeField] [Range(4f, 12f)] private float beamDistance = 7.5f;
        [SerializeField] private float beamIntensity = 1.75f;
        [SerializeField] [Range(0f, 1f)] private float beamFalloff = 0.55f;

        private Animator playerAnimator;
        private Rigidbody2D playerRigidbody;
        private SpriteRenderer playerSpriteRenderer;
        private Vector2 currentFacing;
        private float currentAngleZ;
        private bool isOn;

        public bool IsFlashlightOn => isOn;
        public Vector2 FacingDirection => currentFacing;

        private void Awake()
        {
            ResolveReferences();

            if (transform.parent != null)
            {
                playerAnimator = transform.parent.GetComponent<Animator>();
                playerRigidbody = transform.parent.GetComponent<Rigidbody2D>();
                playerSpriteRenderer = transform.parent.GetComponent<SpriteRenderer>();
            }

            currentFacing = defaultFacingDirection.sqrMagnitude > 0.001f
                ? defaultFacingDirection.normalized
                : Vector2.down;
            currentAngleZ = DirectionToAngleZ(currentFacing);

            ApplyBeamParameters();
            SetFlashlightState(startTurnedOn);
            ApplyTransform(immediate: true);
        }

        private void ResolveReferences()
        {
            if (flashlightPivot == null)
            {
                flashlightPivot = transform.Find("FlashlightPivot");
                if (flashlightPivot == null) flashlightPivot = transform;
            }

            if (flashlightRenderer == null)
            {
                Transform vis = flashlightPivot.Find("FlashlightSprite");
                if (vis != null) flashlightRenderer = vis.GetComponent<SpriteRenderer>();
            }

            if (beamLight == null)
            {
                Transform beamTf = flashlightPivot.Find("FlashlightBeam");
                if (beamTf != null) beamLight = beamTf.GetComponent<Light2D>();
            }

            if (spillLight == null)
            {
                Transform spillTf = flashlightPivot.Find("FlashlightSpill");
                if (spillTf != null) spillLight = spillTf.GetComponent<Light2D>();
            }
        }

        private void Update()
        {
            HandleToggleInput();
            UpdateFacingDirection();
            ApplyTransform(immediate: false);
        }

        private void HandleToggleInput()
        {
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                SetFlashlightState(!isOn);
            }
        }

        public void SetFlashlightState(bool enabledState)
        {
            isOn = enabledState;

            if (beamLight != null) beamLight.enabled = isOn;
            if (spillLight != null) spillLight.enabled = isOn;

            if (flashlightRenderer != null)
            {
                if (isOn && flashlightOnSprite != null)
                {
                    flashlightRenderer.sprite = flashlightOnSprite;
                }
                else if (!isOn && flashlightOffSprite != null)
                {
                    flashlightRenderer.sprite = flashlightOffSprite;
                }
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.isFlashlightOn = isOn;
            }
        }

        private void UpdateFacingDirection()
        {
            Vector2 dir = Vector2.zero;

            if (playerAnimator != null && playerAnimator.runtimeAnimatorController != null)
            {
                bool isWalking = playerAnimator.GetBool("isWalking");
                if (isWalking)
                {
                    dir = new Vector2(
                        playerAnimator.GetFloat("inputX"),
                        playerAnimator.GetFloat("inputY")
                    );
                }

                if (dir.sqrMagnitude < 0.01f)
                {
                    dir = new Vector2(
                        playerAnimator.GetFloat("lastInputX"),
                        playerAnimator.GetFloat("lastInputY")
                    );
                }
            }

            if (dir.sqrMagnitude < 0.01f && playerRigidbody != null)
            {
                Vector2 vel = playerRigidbody.linearVelocity;
                if (vel.sqrMagnitude > 0.01f)
                {
                    dir = vel;
                }
            }

            if (dir.sqrMagnitude >= 0.01f)
            {
                currentFacing = dir.normalized;
            }
        }

        private void ApplyTransform(bool immediate)
        {
            if (flashlightPivot == null) return;

            float targetAngleZ = DirectionToAngleZ(currentFacing);
            currentAngleZ = immediate
                ? targetAngleZ
                : Mathf.MoveTowardsAngle(currentAngleZ, targetAngleZ, rotationSpeed * Time.deltaTime);

            flashlightPivot.localRotation = Quaternion.Euler(0f, 0f, currentAngleZ);

            // Position the handheld flashlight object around the player's hand in the aimed direction
            Vector3 forward = flashlightPivot.up;
            Vector3 right = flashlightPivot.right;
            flashlightPivot.localPosition = forward * handOrbitRadius + right * rightHandLateralOffset;

            // Keep beam light anchored directly at the flashlight lens tip
            if (beamLight != null && beamLight.transform.parent == flashlightPivot)
            {
                beamLight.transform.localPosition = new Vector3(0f, lensTipOffset, 0f);
                beamLight.transform.localRotation = Quaternion.identity;
            }

            // Render flashlight right relative to the player's dynamic Y-sorted sortingOrder
            if (flashlightRenderer != null)
            {
                int baseOrder = playerSpriteRenderer != null ? playerSpriteRenderer.sortingOrder : 0;
                flashlightRenderer.sortingOrder = baseOrder + (forward.y > 0.45f ? -1 : 1);
            }
        }

        private static float DirectionToAngleZ(Vector2 dir)
        {
            // Both the handheld flashlight sprite and URP 2D Point Light cone point along local +Y
            return Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        }

        public void ApplyBeamParameters()
        {
            if (beamLight == null) return;

            beamLight.lightType = Light2D.LightType.Point;
            beamLight.pointLightOuterAngle = outerBeamAngle;
            beamLight.pointLightInnerAngle = Mathf.Min(innerBeamAngle, outerBeamAngle - 5f);
            beamLight.pointLightInnerRadius = 0.35f;
            beamLight.pointLightOuterRadius = beamDistance;
            beamLight.intensity = beamIntensity;
            beamLight.falloffIntensity = beamFalloff;
        }

        public void ConfigureReferences(
            Transform pivot,
            SpriteRenderer renderer,
            Sprite onSprite,
            Sprite offSprite,
            Light2D beam,
            Light2D spill)
        {
            flashlightPivot = pivot;
            flashlightRenderer = renderer;
            flashlightOnSprite = onSprite;
            flashlightOffSprite = offSprite;
            beamLight = beam;
            spillLight = spill;
            ApplyBeamParameters();
            SetFlashlightState(startTurnedOn);
        }
    }
}
