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

    private List<TMP_Text> choiceLabels = new List<TMP_Text>();

    private void Awake()
    {
        for (int i = 0; i < choiceButtons.Count; i++)
        {
            int index = i;
            choiceButtons[i].onClick.AddListener(() => OnChoiceClicked(index));
            choiceLabels.Add(choiceButtons[i].GetComponentInChildren<TMP_Text>());
        }
    }

    private void OnEnable()
    {
        if (DialogueGraphSystem.Instance != null)
        {
            DialogueGraphSystem.Instance.OnNodeDisplayed += HandleNodeDisplayed;
            DialogueGraphSystem.Instance.OnDialogueEnded += HandleDialogueEnded;
        }
    }

    private void OnDisable()
    {
        if (DialogueGraphSystem.Instance != null)
        {
            DialogueGraphSystem.Instance.OnNodeDisplayed -= HandleNodeDisplayed;
            DialogueGraphSystem.Instance.OnDialogueEnded -= HandleDialogueEnded;
        }
    }

    private void HandleNodeDisplayed(DialogueNodeData node)
    {
        if (panel != null) panel.SetActive(true);
        if (speakerText != null) speakerText.text = node.speaker;
        if (bodyText != null) bodyText.text = node.text;

        for (int i = 0; i < choiceButtons.Count; i++)
        {
            if (node.choices != null && i < node.choices.Count)
            {
                choiceButtons[i].gameObject.SetActive(true);
                if (i < choiceLabels.Count && choiceLabels[i] != null)
                {
                    choiceLabels[i].text = node.choices[i].text;
                }
            }
            else
            {
                choiceButtons[i].gameObject.SetActive(false);
            }
        }
    }

    private void OnChoiceClicked(int choiceIndex)
    {
        if (DialogueGraphSystem.Instance != null)
        {
            DialogueGraphSystem.Instance.SelectChoice(choiceIndex);
        }
    }

    private void HandleDialogueEnded()
    {
        if (panel != null) panel.SetActive(false);
    }
}