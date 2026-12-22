using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ClueEntry
{
    public string clueId;
    public string title;
    [TextArea(2, 4)] public string description;

    [Header("Stat Impact")]
    public int truthDelta = 1;
    public int trustDelta = 0;
    public float sanityDelta = -5f;

    [Header("Optional Dialogue On Pickup")]
    public string dialogueChapterId;
}

public class ClueManager : MonoBehaviour
{
    public static ClueManager Instance { get; private set; }

    private readonly List<ClueEntry> collectedClues = new List<ClueEntry>();
    private readonly HashSet<string> collectedIds = new HashSet<string>();

    public IReadOnlyList<ClueEntry> CollectedClues => collectedClues;
    public int CollectedCount => collectedClues.Count;

    public event Action<ClueEntry> OnClueCollected;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public bool HasClue(string clueId)
    {
        return !string.IsNullOrEmpty(clueId) && collectedIds.Contains(clueId);
    }

    public bool CollectClue(ClueEntry clue)
    {
        if (clue == null || string.IsNullOrEmpty(clue.clueId))
        {
            Debug.LogWarning("[ClueManager] Clue không hợp lệ hoặc thiếu clueId.");
            return false;
        }

        if (collectedIds.Contains(clue.clueId))
        {
            return false;
        }

        collectedIds.Add(clue.clueId);
        collectedClues.Add(clue);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ModifyStats(
                0f,
                clue.sanityDelta,
                0f,
                0f,
                clue.trustDelta,
                clue.truthDelta
            );
        }

        Debug.Log($"[ClueManager] Đã nhặt manh mối: {clue.title} ({clue.clueId}) | Tổng: {collectedClues.Count}");
        OnClueCollected?.Invoke(clue);

        if (!string.IsNullOrEmpty(clue.dialogueChapterId) && DialogueGraphSystem.Instance != null)
        {
            DialogueGraphSystem.Instance.StartChapter(clue.dialogueChapterId);
        }

        return true;
    }
}
