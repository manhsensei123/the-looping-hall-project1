using System;
using UnityEngine;

public class LoopController : MonoBehaviour
{
    public static LoopController Instance { get; private set; }

    [Header("Loop Settings")]
    [Min(1)] public int maxLoops = 5;
    public int currentLoop = 0;
    public bool hasAnomalyInCurrentLoop = false;

    [Header("Sanity Penalties & Rewards")]
    [Tooltip("Sanity bị trừ khi chọn sai hướng / bỏ sót bất thường")]
    public float wrongDecisionSanityPenalty = -15f;
    [Tooltip("Sanity hồi nhẹ khi vượt qua vòng lặp đúng")]
    public float correctDecisionSanityBonus = 2f;

    [Header("Anomaly Spawn Rules")]
    [Range(0f, 1f)] public float baseAnomalyChance = 0.45f;
    [Range(0f, 1f)] public float lowSanityAnomalyChance = 0.75f;

    public event Action<int, int, bool> OnLoopChanged;
    public event Action<bool> OnLoopDecisionEvaluated;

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
        SetupNextLoopAnomaly();
        OnLoopChanged?.Invoke(currentLoop, maxLoops, hasAnomalyInCurrentLoop);
    }

    /// <summary>
    /// Gọi khi người chơi tương tác cửa cuối hành lang hoặc báo cáo bất thường.
    /// </summary>
    /// <param name="playerReportedAnomaly">True nếu người chơi chọn quay lại/báo có bất thường; False nếu đi tiếp bình thường.</param>
    public void SubmitLoopDecision(bool playerReportedAnomaly)
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameEnded) return;

        bool isCorrect = playerReportedAnomaly == hasAnomalyInCurrentLoop;
        OnLoopDecisionEvaluated?.Invoke(isCorrect);

        if (isCorrect)
        {
            currentLoop++;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.ModifyStats(0f, correctDecisionSanityBonus, 0f, 0f, 0, 0);
            }
            Debug.Log($"[LoopController] Chính xác! Chuyển sang vòng lặp {currentLoop}/{maxLoops}");
        }
        else
        {
            currentLoop = 0;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.ModifyStats(0f, wrongDecisionSanityPenalty, 0f, 0f, 0, 0);
            }
            Debug.LogWarning("[LoopController] Sai điều kiện bất thường! Quay lại vòng lặp 0.");
        }

        if (CheckEndingCondition())
        {
            return;
        }

        SetupNextLoopAnomaly();
        OnLoopChanged?.Invoke(currentLoop, maxLoops, hasAnomalyInCurrentLoop);
    }

    /// <summary>
    /// Dùng khi Người A hoặc Event chủ động ép chuyển vòng lặp và chỉ định có bất thường hay không.
    /// </summary>
    public void ForceSetLoop(int loopIndex, bool hasAnomaly)
    {
        currentLoop = Mathf.Max(0, loopIndex);
        hasAnomalyInCurrentLoop = hasAnomaly;

        if (!CheckEndingCondition())
        {
            OnLoopChanged?.Invoke(currentLoop, maxLoops, hasAnomalyInCurrentLoop);
        }
    }

    private void SetupNextLoopAnomaly()
    {
        if (currentLoop == 0)
        {
            hasAnomalyInCurrentLoop = false;
            return;
        }

        float sanity = GameManager.Instance != null ? GameManager.Instance.sanity : 100f;
        float chance = sanity < 40f ? lowSanityAnomalyChance : baseAnomalyChance;
        hasAnomalyInCurrentLoop = UnityEngine.Random.value < chance;
    }

    private bool CheckEndingCondition()
    {
        if (GameManager.Instance == null) return false;
        if (GameManager.Instance.IsGameEnded) return true;

        if (currentLoop >= maxLoops)
        {
            string endingId = GameManager.Instance.EvaluateFinalEnding();
            GameManager.Instance.TriggerEnding(endingId);
            return true;
        }

        return false;
    }
}
