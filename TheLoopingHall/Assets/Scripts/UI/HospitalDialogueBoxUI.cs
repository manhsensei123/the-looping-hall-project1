using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheLoopingHall.UI
{
    /// <summary>
    /// Bottom-screen pixel-art Dialogue Box bound to the existing DialogueGraphSystem.
    /// Displays speaker badge (Patient 01 / John Doe), typewriter dialogue text, and
    /// 2 reply buttons (Option A & Option B) selectable via mouse click or A/B / 1/2 keys.
    /// Safely pauses player movement while open so pressing A/B never walks the player away.
    /// </summary>
    public class HospitalDialogueBoxUI : MonoBehaviour
    {
        public static HospitalDialogueBoxUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private Text speakerText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Button optionAButton;
        [SerializeField] private Text optionAText;
        [SerializeField] private Button optionBButton;
        [SerializeField] private Text optionBText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeButtonText;

        [Header("Typewriter & Styling")]
        [SerializeField] private float charsPerSecond = 48f;
        [SerializeField] private Color patientSpeakerColor = new Color(0.56f, 0.90f, 0.72f, 1f);
        [SerializeField] private Color johnSpeakerColor = new Color(0.76f, 0.88f, 1.0f, 1f);

        private bool subscribed;
        private bool isOpen;
        private bool isTyping;
        private string fullLineText = "";
        private float typeProgress;
        private DialogueNodeData activeNode;
        private float inputLockTimer;

        private player_movement cachedMovement;
        private Rigidbody2D cachedPlayerRb;
        private Animator cachedPlayerAnim;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (optionAButton != null) optionAButton.onClick.AddListener(() => SelectOption(0));
            if (optionBButton != null) optionBButton.onClick.AddListener(() => SelectOption(1));
            if (closeButton != null) closeButton.onClick.AddListener(CloseDialogue);

            if (dialoguePanel != null) dialoguePanel.SetActive(false);
            isOpen = false;
        }

        private void Start()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            if (subscribed && DialogueGraphSystem.Instance != null)
            {
                DialogueGraphSystem.Instance.OnNodeDisplayed -= HandleNodeDisplayed;
                DialogueGraphSystem.Instance.OnDialogueEnded -= HandleDialogueEnded;
                subscribed = false;
            }
            SetPlayerMovementLocked(false);
        }

        private void Update()
        {
            if (!subscribed) TrySubscribe();
            if (!isOpen) return;

            if (inputLockTimer > 0f)
            {
                inputLockTimer -= Time.unscaledDeltaTime;
            }

            if (isTyping)
            {
                typeProgress += Time.unscaledDeltaTime * charsPerSecond;
                int visibleChars = Mathf.Min(fullLineText.Length, Mathf.FloorToInt(typeProgress));
                if (bodyText != null)
                {
                    bodyText.text = fullLineText.Substring(0, visibleChars);
                }

                if (visibleChars >= fullLineText.Length)
                {
                    FinishTyping();
                }
                else if (inputLockTimer <= 0f && Keyboard.current != null &&
                         (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
                {
                    FinishTyping();
                    inputLockTimer = 0.12f;
                }
                return;
            }

            // Keyboard shortcuts once line is fully displayed
            if (inputLockTimer > 0f || Keyboard.current == null) return;

            int choiceCount = (activeNode != null && activeNode.choices != null) ? activeNode.choices.Count : 0;
            if (choiceCount > 0)
            {
                if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.digit1Key.wasPressedThisFrame)
                {
                    SelectOption(0);
                }
                else if (choiceCount > 1 && (Keyboard.current.bKey.wasPressedThisFrame || Keyboard.current.digit2Key.wasPressedThisFrame))
                {
                    SelectOption(1);
                }
            }
            else
            {
                if (Keyboard.current.eKey.wasPressedThisFrame ||
                    Keyboard.current.spaceKey.wasPressedThisFrame ||
                    Keyboard.current.enterKey.wasPressedThisFrame ||
                    Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    CloseDialogue();
                }
            }
        }

        private void TrySubscribe()
        {
            if (subscribed) return;
            DialogueGraphSystem graph = DialogueGraphSystem.Instance != null
                ? DialogueGraphSystem.Instance
                : FindFirstObjectByType<DialogueGraphSystem>();

            if (graph != null)
            {
                graph.OnNodeDisplayed += HandleNodeDisplayed;
                graph.OnDialogueEnded += HandleDialogueEnded;
                subscribed = true;
            }
        }

        private void HandleNodeDisplayed(DialogueNodeData node)
        {
            if (node == null) return;

            activeNode = node;
            isOpen = true;
            inputLockTimer = 0.15f;

            SetPlayerMovementLocked(true);
            if (dialoguePanel != null) dialoguePanel.SetActive(true);

            if (speakerText != null)
            {
                string spk = string.IsNullOrEmpty(node.speaker) ? "UNKNOWN" : node.speaker.ToUpperInvariant();
                speakerText.text = spk;
                speakerText.color = spk.Contains("JOHN") ? johnSpeakerColor : patientSpeakerColor;
            }

            fullLineText = string.IsNullOrEmpty(node.text) ? "" : node.text.ToUpperInvariant();
            typeProgress = 0f;
            isTyping = true;
            if (bodyText != null) bodyText.text = "";

            // Hide choices until typing completes (or immediately if short)
            SetButtonsVisible(false, false, false);
        }

        private void FinishTyping()
        {
            isTyping = false;
            if (bodyText != null) bodyText.text = fullLineText;

            int count = (activeNode != null && activeNode.choices != null) ? activeNode.choices.Count : 0;
            if (count > 0)
            {
                if (optionAText != null) optionAText.text = FormatChoice(activeNode.choices[0].text, "A");
                if (count > 1 && optionBText != null) optionBText.text = FormatChoice(activeNode.choices[1].text, "B");
                SetButtonsVisible(true, count > 1, false);
            }
            else
            {
                if (closeButtonText != null) closeButtonText.text = "[E / SPACE] CLOSE";
                SetButtonsVisible(false, false, true);
            }
        }

        private static string FormatChoice(string raw, string letter)
        {
            if (string.IsNullOrWhiteSpace(raw)) return $"[{letter}] ...";
            string upper = raw.Trim().ToUpperInvariant();
            if (upper.StartsWith($"{letter}:") || upper.StartsWith($"[{letter}]"))
            {
                return upper;
            }
            return $"[{letter}] {upper}";
        }

        private void SetButtonsVisible(bool showA, bool showB, bool showClose)
        {
            if (optionAButton != null) optionAButton.gameObject.SetActive(showA);
            if (optionBButton != null) optionBButton.gameObject.SetActive(showB);
            if (closeButton != null) closeButton.gameObject.SetActive(showClose);
        }

        public void SelectOption(int index)
        {
            if (!isOpen || isTyping) return;
            if (DialogueGraphSystem.Instance != null)
            {
                DialogueGraphSystem.Instance.SelectChoice(index);
            }
        }

        public void CloseDialogue()
        {
            if (DialogueGraphSystem.Instance != null)
            {
                DialogueGraphSystem.Instance.EndDialogue();
            }
            else
            {
                HandleDialogueEnded();
            }
        }

        private void HandleDialogueEnded()
        {
            isOpen = false;
            isTyping = false;
            activeNode = null;
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
            SetPlayerMovementLocked(false);
        }

        private void SetPlayerMovementLocked(bool locked)
        {
            if (cachedMovement == null)
            {
                GameObject p = GameObject.Find("Player");
                if (p != null)
                {
                    cachedMovement = p.GetComponent<player_movement>();
                    cachedPlayerRb = p.GetComponent<Rigidbody2D>();
                    cachedPlayerAnim = p.GetComponent<Animator>();
                }
            }

            if (cachedMovement != null)
            {
                cachedMovement.enabled = !locked;
            }

            if (locked)
            {
                if (cachedPlayerRb != null) cachedPlayerRb.linearVelocity = Vector2.zero;
                if (cachedPlayerAnim != null) cachedPlayerAnim.SetBool("isWalking", false);
            }
        }

        public void ConfigureReferences(
            GameObject panel,
            Text speaker,
            Text body,
            Button btnA,
            Text txtA,
            Button btnB,
            Text txtB,
            Button btnClose,
            Text txtClose)
        {
            dialoguePanel = panel;
            speakerText = speaker;
            bodyText = body;
            optionAButton = btnA;
            optionAText = txtA;
            optionBButton = btnB;
            optionBText = txtB;
            closeButton = btnClose;
            closeButtonText = txtClose;
        }
    }
}
