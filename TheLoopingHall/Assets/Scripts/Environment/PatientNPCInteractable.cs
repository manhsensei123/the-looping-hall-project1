using UnityEngine;
using UnityEngine.InputSystem;
using TheLoopingHall.UI;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Interactable hospital NPC (e.g. "Patient 01" lying on a hospital bed).
    /// Displays floating [E] prompt when John Doe approaches and opens the bottom Dialogue Box.
    /// </summary>
    public class PatientNPCInteractable : MonoBehaviour
    {
        [Header("NPC Identity")]
        [SerializeField] private string npcDisplayName = "Patient 01";
        [SerializeField] private string dialogueChapterId = "patient_01";

        [Header("Interaction")]
        [SerializeField] private float interactionRadius = 2.65f;
        [SerializeField] private Transform promptTransform;
        [SerializeField] private SpriteRenderer promptRenderer;

        private Transform playerTransform;
        private Vector3 promptBaseLocalPos = new Vector3(0f, 2.45f, 0f);
        private float interactCooldown;

        public string NpcDisplayName => npcDisplayName;

        private void Awake()
        {
            ResolveReferences();
            if (promptRenderer != null) promptRenderer.enabled = false;
        }

        private void Update()
        {
            if (interactCooldown > 0f)
            {
                interactCooldown -= Time.unscaledDeltaTime;
            }

            bool dialogueOpen = IsDialogueCurrentlyOpen();
            if (dialogueOpen)
            {
                interactCooldown = 0.25f;
                if (promptRenderer != null && promptRenderer.enabled) promptRenderer.enabled = false;
                return;
            }

            if (playerTransform == null)
            {
                GameObject p = GameObject.Find("Player");
                if (p != null) playerTransform = p.transform;
                if (playerTransform == null) return;
            }

            // Compare distance from player to the bed's center
            Vector2 npcCenter = (Vector2)transform.position + new Vector2(0f, 0.75f);
            float distSq = ((Vector2)playerTransform.position - npcCenter).sqrMagnitude;
            bool inRange = distSq <= interactionRadius * interactionRadius;

            if (promptRenderer != null)
            {
                promptRenderer.enabled = inRange;
                if (inRange && promptTransform != null)
                {
                    float bob = Mathf.Sin(Time.time * 4.5f) * 0.06f;
                    promptTransform.localPosition = promptBaseLocalPos + new Vector3(0f, bob, 0f);
                }
            }

            if (inRange && interactCooldown <= 0f && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                StartConversation();
            }
        }

        public void StartConversation()
        {
            if (string.IsNullOrWhiteSpace(dialogueChapterId)) return;

            DialogueGraphSystem graph = DialogueGraphSystem.Instance != null
                ? DialogueGraphSystem.Instance
                : FindFirstObjectByType<DialogueGraphSystem>();

            if (graph == null)
            {
                Debug.LogWarning("[PatientNPCInteractable] DialogueGraphSystem not found in scene!");
                return;
            }

            graph.StartChapter(dialogueChapterId);
        }

        private static bool IsDialogueCurrentlyOpen()
        {
            if (GameManager.Instance != null && GameManager.Instance.isDialogueActive) return true;
            if (HospitalDialogueBoxUI.Instance != null && HospitalDialogueBoxUI.Instance.IsOpen) return true;
            return false;
        }

        private void ResolveReferences()
        {
            if (promptTransform == null) promptTransform = transform.Find("PromptKeyE");
            if (promptRenderer == null && promptTransform != null)
            {
                promptRenderer = promptTransform.GetComponent<SpriteRenderer>();
            }
        }

        public void Configure(string displayName, string chapterId, Transform promptTf, SpriteRenderer promptSr)
        {
            npcDisplayName = displayName;
            dialogueChapterId = chapterId;
            promptTransform = promptTf;
            promptRenderer = promptSr;
        }
    }
}
