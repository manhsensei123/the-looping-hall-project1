using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Collider2D))]
public class DialogueInteractable : MonoBehaviour
{
    [Header("Dialogue Target")]
    [Tooltip("Tên file chapter trong Resources/Dialogues/ (vd: ch01)")]
    public string chapterId = "ch01";
    [Tooltip("Để trống để chạy từ startNodeId của chapter, hoặc nhập nodeId cụ thể")]
    public string startNodeIdOverride;

    [Header("Interaction Settings")]
    public string playerTag = "Player";
#if ENABLE_INPUT_SYSTEM
    public Key interactKey = Key.E;
#else
    public KeyCode interactKey = KeyCode.E;
#endif
    public bool triggerOnce = false;
    [Tooltip("Tùy chọn: hiện icon/gợi ý bấm phím [E] khi nhân vật lại gần")]
    public GameObject interactPrompt;

    [Header("Optional Events")]
    public UnityEvent onInteracted;

    private bool isPlayerInRange;
    private bool hasTriggered;

    private void Reset()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Start()
    {
        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }
    }

    private void Update()
    {
        if (!isPlayerInRange) return;
        if (triggerOnce && hasTriggered) return;
        if (GameManager.Instance != null && GameManager.Instance.isDialogueActive) return;

        if (IsInteractPressed())
        {
            Interact();
        }
    }

    private bool IsInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current[interactKey].wasPressedThisFrame;
#else
        return Input.GetKeyDown(interactKey);
#endif
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag)) return;
        if (triggerOnce && hasTriggered) return;

        if (!isPlayerInRange)
        {
            Debug.Log($"[DialogueInteractable] Đang ở gần '{gameObject.name}' — bấm [{interactKey}] để mở thoại.");
        }
        isPlayerInRange = true;
        if (interactPrompt != null)
        {
            interactPrompt.SetActive(true);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isPlayerInRange || !other.CompareTag(playerTag)) return;
        if (triggerOnce && hasTriggered) return;

        isPlayerInRange = true;
        if (interactPrompt != null)
        {
            interactPrompt.SetActive(true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag)) return;

        isPlayerInRange = false;
        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }
    }

    public void Interact()
    {
        if (triggerOnce && hasTriggered) return;

        if (DialogueGraphSystem.Instance == null)
        {
            Debug.LogWarning("[DialogueInteractable] Không tìm thấy DialogueGraphSystem trong scene.");
            return;
        }

        hasTriggered = true;
        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }

        if (!string.IsNullOrEmpty(startNodeIdOverride))
        {
            DialogueGraphSystem.Instance.StartChapter(chapterId);
            DialogueGraphSystem.Instance.GoToNode(startNodeIdOverride);
        }
        else
        {
            DialogueGraphSystem.Instance.StartChapter(chapterId);
        }

        onInteracted?.Invoke();
    }
}
