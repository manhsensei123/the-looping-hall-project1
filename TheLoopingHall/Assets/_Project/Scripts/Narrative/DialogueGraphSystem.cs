using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class DialogueChoiceData
{
    public string text;
    public string distortedText;
    public float distortBelowSanity = 40f;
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

    public DialogueNodeData CurrentNode => currentNode;
    public bool IsDialogueActive => currentNode != null;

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
        TextAsset dialogueAsset = Resources.Load<TextAsset>($"Dialogues/{chapterId}");
        if (dialogueAsset == null)
        {
            Debug.LogError($"[DialogueGraphSystem] Không tìm thấy file Resources/Dialogues/{chapterId} (.json hoặc .txt)");
            return;
        }

        DialogueChapterData chapter = ParseDialogueAsset(dialogueAsset.text, chapterId);
        if (chapter == null || chapter.nodes == null || chapter.nodes.Count == 0)
        {
            Debug.LogError($"[DialogueGraphSystem] File {chapterId} rỗng hoặc sai định dạng.");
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

    private DialogueChapterData ParseDialogueAsset(string rawText, string chapterId)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return null;

        string trimmed = rawText.TrimStart();
        if (trimmed.StartsWith("{"))
        {
            return JsonUtility.FromJson<DialogueChapterData>(rawText);
        }

        // Hỗ trợ fallback định dạng .txt đơn giản:
        // NODE|id|speaker|text|minSanity|maxSanity
        // CHOICE|text|nextNodeId|dHp|dSanity|dBattery|dStamina|dTrust|dTruth|distortedText
        DialogueChapterData chapter = new DialogueChapterData { chapterId = chapterId };
        DialogueNodeData activeNode = null;
        string[] lines = rawText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

            string[] parts = line.Split('|');
            if (parts[0] == "NODE" && parts.Length >= 4)
            {
                activeNode = new DialogueNodeData
                {
                    id = parts[1].Trim(),
                    speaker = parts[2].Trim(),
                    text = parts[3].Trim(),
                    minSanity = parts.Length > 4 && float.TryParse(parts[4], out float minS) ? minS : 0f,
                    maxSanity = parts.Length > 5 && float.TryParse(parts[5], out float maxS) ? maxS : 100f
                };
                if (string.IsNullOrEmpty(chapter.startNodeId))
                {
                    chapter.startNodeId = activeNode.id;
                }
                chapter.nodes.Add(activeNode);
            }
            else if (parts[0] == "CHOICE" && activeNode != null && parts.Length >= 3)
            {
                DialogueChoiceData choice = new DialogueChoiceData
                {
                    text = parts[1].Trim(),
                    nextNodeId = parts[2].Trim(),
                    dHp = parts.Length > 3 && float.TryParse(parts[3], out float dHp) ? dHp : 0f,
                    dSanity = parts.Length > 4 && float.TryParse(parts[4], out float dSan) ? dSan : 0f,
                    dBattery = parts.Length > 5 && float.TryParse(parts[5], out float dBat) ? dBat : 0f,
                    dStamina = parts.Length > 6 && float.TryParse(parts[6], out float dSta) ? dSta : 0f,
                    dTrust = parts.Length > 7 && int.TryParse(parts[7], out int dTr) ? dTr : 0,
                    dTruth = parts.Length > 8 && int.TryParse(parts[8], out int dTru) ? dTru : 0,
                    distortedText = parts.Length > 9 ? parts[9].Trim() : string.Empty
                };
                activeNode.choices.Add(choice);
            }
        }

        return chapter;
    }

    private DialogueNodeData FindMatchingSanityNode(string baseId, float sanity)
    {
        if (string.IsNullOrEmpty(baseId)) return null;

        int underscoreIdx = baseId.IndexOf('_');
        string prefix = underscoreIdx > 0 ? baseId.Substring(0, underscoreIdx) : baseId;

        foreach (var kvp in nodeLookup)
        {
            var candidate = kvp.Value;
            if (candidate.id == baseId) continue;

            bool sameGroup = candidate.id.StartsWith(prefix + "_", StringComparison.Ordinal);
            if (sameGroup && sanity >= candidate.minSanity && sanity <= candidate.maxSanity)
            {
                return candidate;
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