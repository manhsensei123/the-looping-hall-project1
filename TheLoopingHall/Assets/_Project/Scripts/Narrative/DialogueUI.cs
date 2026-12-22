using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DialogueUI : MonoBehaviour
{
    [Header("UI References")]
    public GameObject panel;
    public TMP_Text speakerText;
    public TMP_Text bodyText;
    public List<Button> choiceButtons = new List<Button>();

    [Header("Week 3-4 Psychological Effects")]
    [Tooltip("Biên độ rung lắc tối đa (pixel) khi Sanity ở mức Hoảng loạn (< 15%)")]
    public float maxShakeAmplitude = 8f;
    public float shakeSpeed = 45f;
    public Color normalChoiceColor = Color.white;
    public Color distortedChoiceColor = new Color(0.95f, 0.28f, 0.28f, 1f);

    private static readonly string[] FallbackPanicTexts =
    {
        "Đừng nhìn lại...",
        "Không có lối ra đâu.",
        "Nó đang ở ngay sau lưng bạn."
    };

    private readonly List<TMP_Text> choiceLabels = new List<TMP_Text>();
    private readonly List<RectTransform> choiceRects = new List<RectTransform>();
    private readonly List<Vector2> originalChoicePositions = new List<Vector2>();
    private readonly List<DialogueChoiceData> activeChoices = new List<DialogueChoiceData>();

    private RectTransform bodyRect;
    private Vector2 originalBodyPosition;
    private bool isSubscribed;
    private bool isContinueMode;
    private bool isShowingDialogue;

    private void Awake()
    {
        if (bodyText != null)
        {
            bodyRect = bodyText.rectTransform;
            originalBodyPosition = bodyRect.anchoredPosition;
        }

        for (int i = 0; i < choiceButtons.Count; i++)
        {
            Button btn = choiceButtons[i];
            if (btn == null)
            {
                choiceLabels.Add(null);
                choiceRects.Add(null);
                originalChoicePositions.Add(Vector2.zero);
                continue;
            }

            int index = i;
            btn.onClick.AddListener(() => OnChoiceClicked(index));
            choiceLabels.Add(btn.GetComponentInChildren<TMP_Text>());

            RectTransform rect = btn.GetComponent<RectTransform>();
            choiceRects.Add(rect);
            originalChoicePositions.Add(rect != null ? rect.anchoredPosition : Vector2.zero);
        }
    }

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void Start()
    {
        TrySubscribe();

        // Đồng bộ nếu DialogueGraphSystem đã StartChapter trước khi DialogueUI kịp subscribe
        if (DialogueGraphSystem.Instance != null && DialogueGraphSystem.Instance.CurrentNode != null)
        {
            HandleNodeDisplayed(DialogueGraphSystem.Instance.CurrentNode);
        }
    }

    private void OnDisable()
    {
        Unsubscribe();
        ResetVisualDistortions();
    }

    private void Update()
    {
        if (!isShowingDialogue) return;

        float sanity = GameManager.Instance != null ? GameManager.Instance.sanity : 100f;
        UpdateChoiceShake(sanity);
        UpdateChoiceTextDistortion(sanity);
    }

    private void TrySubscribe()
    {
        if (isSubscribed || DialogueGraphSystem.Instance == null) return;

        DialogueGraphSystem.Instance.OnNodeDisplayed += HandleNodeDisplayed;
        DialogueGraphSystem.Instance.OnDialogueEnded += HandleDialogueEnded;
        isSubscribed = true;
    }

    private void Unsubscribe()
    {
        if (!isSubscribed || DialogueGraphSystem.Instance == null) return;

        DialogueGraphSystem.Instance.OnNodeDisplayed -= HandleNodeDisplayed;
        DialogueGraphSystem.Instance.OnDialogueEnded -= HandleDialogueEnded;
        isSubscribed = false;
    }

    private void HandleNodeDisplayed(DialogueNodeData node)
    {
        if (node == null) return;

        isShowingDialogue = true;
        if (panel != null) panel.SetActive(true);
        if (speakerText != null) speakerText.text = node.speaker;
        if (bodyText != null) bodyText.text = node.text;

        activeChoices.Clear();
        int choiceCount = node.choices != null ? node.choices.Count : 0;
        isContinueMode = choiceCount == 0;

        if (isContinueMode)
        {
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                if (choiceButtons[i] == null) continue;

                bool showContinue = i == 0;
                choiceButtons[i].gameObject.SetActive(showContinue);
                if (showContinue && i < choiceLabels.Count && choiceLabels[i] != null)
                {
                    choiceLabels[i].text = "Tiếp tục...";
                    choiceLabels[i].color = normalChoiceColor;
                }
            }
        }
        else
        {
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                if (choiceButtons[i] == null) continue;

                if (i < choiceCount)
                {
                    DialogueChoiceData choice = node.choices[i];
                    activeChoices.Add(choice);
                    choiceButtons[i].gameObject.SetActive(true);

                    if (i < choiceLabels.Count && choiceLabels[i] != null)
                    {
                        choiceLabels[i].text = choice.text;
                        choiceLabels[i].color = normalChoiceColor;
                    }
                }
                else
                {
                    choiceButtons[i].gameObject.SetActive(false);
                }
            }
        }

        ResetPositions();
    }

    private void UpdateChoiceShake(float sanity)
    {
        float intensity = 0f;
        if (sanity < 15f)
        {
            intensity = 1f;
        }
        else if (sanity < 40f)
        {
            intensity = 0.6f;
        }
        else if (sanity < 70f)
        {
            intensity = 0.2f;
        }

        if (intensity <= 0f)
        {
            ResetPositions();
            return;
        }

        float amp = maxShakeAmplitude * intensity;
        float t = Time.unscaledTime * shakeSpeed;

        for (int i = 0; i < choiceRects.Count; i++)
        {
            if (choiceRects[i] == null || choiceButtons[i] == null || !choiceButtons[i].gameObject.activeSelf)
                continue;

            float ox = (Mathf.PerlinNoise(t, i * 13.7f) - 0.5f) * 2f * amp;
            float oy = (Mathf.PerlinNoise(i * 7.3f, t) - 0.5f) * 2f * amp;
            choiceRects[i].anchoredPosition = originalChoicePositions[i] + new Vector2(ox, oy);
        }

        if (bodyRect != null && sanity < 15f)
        {
            float bx = (Mathf.PerlinNoise(t * 0.8f, 31.1f) - 0.5f) * amp;
            float by = (Mathf.PerlinNoise(19.4f, t * 0.8f) - 0.5f) * amp;
            bodyRect.anchoredPosition = originalBodyPosition + new Vector2(bx, by);
        }
        else if (bodyRect != null)
        {
            bodyRect.anchoredPosition = originalBodyPosition;
        }
    }

    private void UpdateChoiceTextDistortion(float sanity)
    {
        if (isContinueMode) return;

        for (int i = 0; i < activeChoices.Count && i < choiceLabels.Count; i++)
        {
            TMP_Text label = choiceLabels[i];
            if (label == null) continue;

            DialogueChoiceData choice = activeChoices[i];
            float threshold = choice.distortBelowSanity > 0f ? choice.distortBelowSanity : 40f;
            string eerieText = !string.IsNullOrEmpty(choice.distortedText)
                ? choice.distortedText
                : FallbackPanicTexts[i % FallbackPanicTexts.Length];

            if (sanity < 15f)
            {
                label.text = eerieText;
                label.color = distortedChoiceColor;
            }
            else if (sanity < threshold)
            {
                // Nhấp nháy đổi chữ theo nhịp khi Sanity ở mức Lo âu (< 40%)
                float pulse = Mathf.PerlinNoise(Time.unscaledTime * 2.2f, i * 5.5f);
                bool showDistorted = pulse > 0.55f;
                label.text = showDistorted ? eerieText : choice.text;
                label.color = showDistorted ? distortedChoiceColor : normalChoiceColor;
            }
            else
            {
                label.text = choice.text;
                label.color = normalChoiceColor;
            }
        }
    }

    private void ResetPositions()
    {
        for (int i = 0; i < choiceRects.Count; i++)
        {
            if (choiceRects[i] != null)
            {
                choiceRects[i].anchoredPosition = originalChoicePositions[i];
            }
        }

        if (bodyRect != null)
        {
            bodyRect.anchoredPosition = originalBodyPosition;
        }
    }

    private void ResetVisualDistortions()
    {
        ResetPositions();
        for (int i = 0; i < choiceLabels.Count; i++)
        {
            if (choiceLabels[i] != null)
            {
                choiceLabels[i].color = normalChoiceColor;
            }
        }
    }

    private void OnChoiceClicked(int choiceIndex)
    {
        if (DialogueGraphSystem.Instance == null) return;

        if (isContinueMode)
        {
            DialogueGraphSystem.Instance.EndDialogue();
            return;
        }

        DialogueGraphSystem.Instance.SelectChoice(choiceIndex);
    }

    private void HandleDialogueEnded()
    {
        isShowingDialogue = false;
        isContinueMode = false;
        activeChoices.Clear();
        ResetVisualDistortions();
        if (panel != null) panel.SetActive(false);
    }
}