using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SanityBarUI : MonoBehaviour
{
    [Header("Sanity Bar UI")]
    public Slider sanitySlider;
    public Image sanityFillImage;
    public TMP_Text sanityValueText;
    public TMP_Text milestoneStateText;

    [Header("Optional Extra HUD")]
    public TMP_Text hpText;
    public TMP_Text batteryText;
    public TMP_Text staminaText;
    public TMP_Text clueCountText;

    [Header("Milestone Colors (100% / 70% / 40% / 15%)")]
    public Color calmColor = new Color(0.28f, 0.82f, 0.65f, 1f);
    public Color uneasyColor = new Color(0.95f, 0.80f, 0.25f, 1f);
    public Color anxiousColor = new Color(0.95f, 0.48f, 0.18f, 1f);
    public Color panicColor = new Color(0.86f, 0.15f, 0.18f, 1f);

    private bool isGameSubscribed;
    private bool isClueSubscribed;

    private void OnEnable()
    {
        TrySubscribe();
        RefreshAll();
    }

    private void Start()
    {
        TrySubscribe();
        RefreshAll();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void TrySubscribe()
    {
        if (!isGameSubscribed && GameManager.Instance != null)
        {
            GameManager.Instance.OnStatsChanged += HandleStatsChanged;
            GameManager.Instance.OnSanityMilestoneChanged += HandleMilestoneChanged;
            isGameSubscribed = true;
        }

        if (!isClueSubscribed && ClueManager.Instance != null)
        {
            ClueManager.Instance.OnClueCollected += HandleClueCollected;
            isClueSubscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (isGameSubscribed && GameManager.Instance != null)
        {
            GameManager.Instance.OnStatsChanged -= HandleStatsChanged;
            GameManager.Instance.OnSanityMilestoneChanged -= HandleMilestoneChanged;
        }
        isGameSubscribed = false;

        if (isClueSubscribed && ClueManager.Instance != null)
        {
            ClueManager.Instance.OnClueCollected -= HandleClueCollected;
        }
        isClueSubscribed = false;
    }

    private void HandleStatsChanged()
    {
        RefreshAll();
    }

    private void HandleMilestoneChanged(SanityMilestone previous, SanityMilestone current)
    {
        RefreshMilestoneVisual(current);
    }

    private void HandleClueCollected(ClueEntry clue)
    {
        RefreshClueCount();
    }

    public void RefreshAll()
    {
        if (GameManager.Instance == null) return;

        float sanity = GameManager.Instance.sanity;
        float normalized = Mathf.Clamp01(sanity / 100f);

        if (sanitySlider != null)
        {
            sanitySlider.minValue = 0f;
            sanitySlider.maxValue = 100f;
            sanitySlider.value = sanity;
        }

        if (sanityFillImage != null)
        {
            sanityFillImage.fillAmount = normalized;
        }

        if (sanityValueText != null)
        {
            sanityValueText.text = $"{Mathf.CeilToInt(sanity)}%";
        }

        if (hpText != null) hpText.text = $"HP: {Mathf.CeilToInt(GameManager.Instance.hp)}";
        if (batteryText != null) batteryText.text = $"Pin: {Mathf.CeilToInt(GameManager.Instance.battery)}%";
        if (staminaText != null) staminaText.text = $"Thể lực: {Mathf.CeilToInt(GameManager.Instance.stamina)}";

        RefreshMilestoneVisual(GameManager.Instance.CurrentSanityMilestone);
        RefreshClueCount();
    }

    private void RefreshMilestoneVisual(SanityMilestone milestone)
    {
        Color targetColor = calmColor;
        string label = "Bình tĩnh";

        switch (milestone)
        {
            case SanityMilestone.Calm:
                targetColor = calmColor;
                label = "Bình tĩnh";
                break;
            case SanityMilestone.Uneasy:
                targetColor = uneasyColor;
                label = "Bất an (< 70%)";
                break;
            case SanityMilestone.Anxious:
                targetColor = anxiousColor;
                label = "Lo âu (< 40%)";
                break;
            case SanityMilestone.Panic:
                targetColor = panicColor;
                label = "Hoảng loạn (< 15%)";
                break;
        }

        if (sanityFillImage != null)
        {
            sanityFillImage.color = targetColor;
        }

        if (milestoneStateText != null)
        {
            milestoneStateText.text = label;
            milestoneStateText.color = targetColor;
        }
    }

    private void RefreshClueCount()
    {
        if (clueCountText == null) return;
        int count = ClueManager.Instance != null ? ClueManager.Instance.CollectedCount : 0;
        clueCountText.text = $"Manh mối: {count}";
    }
}
