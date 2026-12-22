using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Collider2D))]
public class CluePickup : MonoBehaviour
{
    [Header("Clue Info")]
    public ClueEntry clue = new ClueEntry();

    [Header("Pickup Settings")]
    public string playerTag = "Player";
    public bool autoPickupOnTrigger = false;
#if ENABLE_INPUT_SYSTEM
    public Key interactKey = Key.E;
#else
    public KeyCode interactKey = KeyCode.E;
#endif
    public bool disableObjectAfterPickup = true;

    private bool isPlayerInRange;
    private bool isCollected;

    private void Reset()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Update()
    {
        if (isCollected || !isPlayerInRange || autoPickupOnTrigger) return;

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
        if (isCollected || !other.CompareTag(playerTag)) return;

        if (!isPlayerInRange && !autoPickupOnTrigger)
        {
            Debug.Log($"[CluePickup] Đang ở gần manh mối '{clue.title}' — bấm [{interactKey}] để nhặt.");
        }
        isPlayerInRange = true;
        if (autoPickupOnTrigger)
        {
            Interact();
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isCollected || isPlayerInRange || !other.CompareTag(playerTag)) return;

        isPlayerInRange = true;
        if (autoPickupOnTrigger)
        {
            Interact();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag)) return;
        isPlayerInRange = false;
    }

    public void Interact()
    {
        if (isCollected) return;

        if (ClueManager.Instance == null)
        {
            Debug.LogWarning("[CluePickup] Không tìm thấy ClueManager trong scene.");
            return;
        }

        if (ClueManager.Instance.CollectClue(clue))
        {
            isCollected = true;
            if (disableObjectAfterPickup)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
