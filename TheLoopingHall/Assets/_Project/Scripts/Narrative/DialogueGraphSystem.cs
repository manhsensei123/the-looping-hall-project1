using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class DialogueChoiceData
{
    public string text;
    public string nextNodeId;
    public float dHp;
    public float dSanity;
    public float dBattery;
    public float dStamina;
    public int dTrust;
    public int dTruth;
}

[Serializable]
public class DialogueNodeData
{
    public string id;
    public string speaker;
    public string text;
    public float minSanity = 0f;
    public float maxSanity = 100f;
    public List<DialogueChoiceData> choices = new List<DialogueChoiceData>();
}

[Serializable]
public class DialogueChapterData
{
    public string chapterId;
    public string startNodeId;
    public List<DialogueNodeData> nodes = new List<DialogueNodeData>();
}

public class DialogueGraphSystem : MonoBehaviour
{
    public static DialogueGraphSystem Instance { get; private set; }

    [Header("Test Settings")]
    public string defaultChapter = "ch01";
    public bool autoStartOnPlay = true;

    private Dictionary<string, DialogueNodeData> nodeLookup = new Dictionary<string, DialogueNodeData>();
    private DialogueNodeData currentNode;

    public event Action<DialogueNodeData> OnNodeDisplayed;
    public event Action OnDialogueEnded;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (autoStartOnPlay)
        {
            StartChapter(defaultChapter);
        }
    }

    public void StartChapter(string chapterId)
    {
        TextAsset jsonFile = Resources.Load<TextAsset>($"Dialogues/{chapterId}");
        if (jsonFile == null)
        {
            Debug.LogError($"[DialogueGraphSystem] Không tìm thấy file Resources/Dialogues/{chapterId}.json");
            return;
        }

        DialogueChapterData chapter = JsonUtility.FromJson<DialogueChapterData>(jsonFile.text);
        if (chapter == null || chapter.nodes == null || chapter.nodes.Count == 0)
        {
            Debug.LogError($"[DialogueGraphSystem] File {chapterId}.json rỗng hoặc sai định dạng.");
            return;
        }

        nodeLookup.Clear();
        foreach (var node in chapter.nodes)
        {
            if (!nodeLookup.ContainsKey(node.id))
            {
                nodeLookup.Add(node.id, node);
            }
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.isDialogueActive = true;
        }

        GoToNode(chapter.startNodeId);
    }

    public void GoToNode(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId) || !nodeLookup.TryGetValue(nodeId, out DialogueNodeData targetNode))
        {
            EndDialogue();
            return;
        }

        float currentSanity = GameManager.Instance != null ? GameManager.Instance.sanity : 100f;

        // Nếu node hiện tại không khớp khoảng Sanity, thử tìm node thay thế phù hợp nhất
        if (currentSanity < targetNode.minSanity || currentSanity > targetNode.maxSanity)
        {
            DialogueNodeData fallbackNode = FindMatchingSanityNode(targetNode.id, currentSanity);
            if (fallbackNode != null)
            {
                targetNode = fallbackNode;
            }
        }

        currentNode = targetNode;
        Debug.Log($"[Dialogue] {currentNode.speaker}: {currentNode.text} (Sanity: {currentSanity:F1})");

        if (currentNode.choices != null && currentNode.choices.Count > 0)
        {
            for (int i = 0; i < currentNode.choices.Count; i++)
            {
                Debug.Log($"   [{i}] {currentNode.choices[i].text} -> {currentNode.choices[i].nextNodeId}");
            }
        }
        else
        {
            Debug.Log("   (Hết nhánh hội thoại tại node này)");
        }

        OnNodeDisplayed?.Invoke(currentNode);
    }

    private DialogueNodeData FindMatchingSanityNode(string baseId, float sanity)
    {
        // Ví dụ: nếu đang đi tới nhánh panic/calm nhưng Sanity lại khác mức yêu cầu
        foreach (var kvp in nodeLookup)
        {
            var candidate = kvp.Value;
            if (sanity >= candidate.minSanity && sanity <= candidate.maxSanity && candidate.id != "n1")
            {
                if ((sanity < 40f && candidate.id.Contains("panic")) ||
                    (sanity >= 40f && candidate.id.Contains("calm")))
                {
                    return candidate;
                }
            }
        }
        return null;
    }

    public void SelectChoice(int choiceIndex)
    {
        if (currentNode == null || currentNode.choices == null || choiceIndex < 0 || choiceIndex >= currentNode.choices.Count)
        {
            Debug.LogWarning("[DialogueGraphSystem] Lựa chọn không hợp lệ.");
            return;
        }

        DialogueChoiceData choice = currentNode.choices[choiceIndex];

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ModifyStats(
                choice.dHp,
                choice.dSanity,
                choice.dBattery,
                choice.dStamina,
                choice.dTrust,
                choice.dTruth
            );
        }

        GoToNode(choice.nextNodeId);
    }

    public void EndDialogue()
    {
        currentNode = null;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.isDialogueActive = false;
        }
        Debug.Log("[DialogueGraphSystem] Kết thúc hội thoại.");
        OnDialogueEnded?.Invoke();
    }
}