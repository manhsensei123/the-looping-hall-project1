using UnityEngine;
using System;

public enum SanityMilestone
{
    Calm,       // 70% - 100%
    Uneasy,     // 40% - 69.9% (Vượt mốc 70%)
    Anxious,    // 15% - 39.9% (Vượt mốc 40%)
    Panic       // 0%  - 14.9% (Vượt mốc 15%)
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Visible Stats (0 - 100)")]
    [Range(0f, 100f)] public float hp = 100f;
    [Range(0f, 100f)] public float sanity = 100f;
    [Range(0f, 100f)] public float battery = 100f;
    [Range(0f, 100f)] public float stamina = 100f;

    [Header("Hidden Narrative Stats")]
    public int trust = 0;
    public int truth = 0;

    [Header("Shared Flags (For Person A)")]
    public bool isFlashlightOn = false;
    public bool isInDarkness = true;
    public bool isControlsInverted = false;
    public bool isDialogueActive = false;

    [Header("Decay Rates (Per Second)")]
    public float batteryDrainRate = 2.5f;
    public float sanityDrainInDark = 1.8f;
    public float sanityDrainNormal = 0.3f;

    public event Action<string> OnGameOver;
    public event Action OnStatsChanged;
    public event Action<SanityMilestone, SanityMilestone> OnSanityMilestoneChanged;
    public event Action<bool> OnFlashlightToggled;

    public SanityMilestone CurrentSanityMilestone { get; private set; } = SanityMilestone.Calm;
    public bool IsGameEnded => isGameEnded;
    public float SanityNormalized => sanity / 100f;

    private bool isGameEnded = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        CurrentSanityMilestone = GetSanityMilestone(sanity);
        UpdatePsychologicalEffects();
    }

    private void Update()
    {
        if (isGameEnded || isDialogueActive) return;

        float prevHp = hp;
        float prevSanity = sanity;
        float prevBattery = battery;
        float prevStamina = stamina;

        UpdateBattery();
        UpdateSanity();
        UpdatePsychologicalEffects();
        CheckSanityMilestone();

        if (!Mathf.Approximately(prevHp, hp) ||
            !Mathf.Approximately(prevSanity, sanity) ||
            !Mathf.Approximately(prevBattery, battery) ||
            !Mathf.Approximately(prevStamina, stamina))
        {
            OnStatsChanged?.Invoke();
        }

        CheckFailureConditions();
    }

    private void UpdateBattery()
    {
        if (isFlashlightOn)
        {
            battery = Mathf.Max(0f, battery - batteryDrainRate * Time.deltaTime);
            if (battery <= 0f)
            {
                SetFlashlight(false);
            }
        }
    }

    private void UpdateSanity()
    {
        bool effectivelyInDark = isInDarkness && !isFlashlightOn;
        float drain = effectivelyInDark ? sanityDrainInDark : sanityDrainNormal;
        sanity = Mathf.Clamp(sanity - drain * Time.deltaTime, 0f, 100f);
    }

    private void UpdatePsychologicalEffects()
    {
        isControlsInverted = sanity < 20f;
    }

    private void CheckSanityMilestone()
    {
        SanityMilestone next = GetSanityMilestone(sanity);
        if (next != CurrentSanityMilestone)
        {
            SanityMilestone prev = CurrentSanityMilestone;
            CurrentSanityMilestone = next;
            Debug.Log($"[GameManager] Sanity đổi mốc: {prev} -> {next} ({sanity:F1}%)");
            OnSanityMilestoneChanged?.Invoke(prev, next);
        }
    }

    public static SanityMilestone GetSanityMilestone(float sanityValue)
    {
        if (sanityValue >= 70f) return SanityMilestone.Calm;
        if (sanityValue >= 40f) return SanityMilestone.Uneasy;
        if (sanityValue >= 15f) return SanityMilestone.Anxious;
        return SanityMilestone.Panic;
    }

    private void CheckFailureConditions()
    {
        if (hp <= 0f)
        {
            TriggerEnding("ENDING_DEAD");
        }
        else if (sanity <= 0f)
        {
            TriggerEnding("ENDING_CONSUMED");
        }
    }

    public void SetFlashlight(bool on)
    {
        bool targetState = on && battery > 0f;
        if (isFlashlightOn == targetState) return;

        isFlashlightOn = targetState;
        OnFlashlightToggled?.Invoke(isFlashlightOn);
        OnStatsChanged?.Invoke();
    }

    public void ToggleFlashlight()
    {
        SetFlashlight(!isFlashlightOn);
    }

    public void SetInDarkness(bool inDark)
    {
        isInDarkness = inDark;
    }

    public void ModifyStats(float dHp, float dSanity, float dBattery, float dStamina, int dTrust, int dTruth)
    {
        if (isGameEnded) return;

        hp = Mathf.Clamp(hp + dHp, 0f, 100f);
        sanity = Mathf.Clamp(sanity + dSanity, 0f, 100f);
        battery = Mathf.Clamp(battery + dBattery, 0f, 100f);
        if (battery <= 0f && isFlashlightOn)
        {
            SetFlashlight(false);
        }
        stamina = Mathf.Clamp(stamina + dStamina, 0f, 100f);
        trust += dTrust;
        truth += dTruth;

        UpdatePsychologicalEffects();
        CheckSanityMilestone();
        OnStatsChanged?.Invoke();
        CheckFailureConditions();
    }

    public string EvaluateFinalEnding()
    {
        if (sanity <= 0f || hp <= 0f) return "ENDING_CONSUMED";
        if (truth >= 5 && sanity >= 40f) return "ENDING_ESCAPE";
        return "ENDING_TRAPPED";
    }

    public void TriggerEnding(string endingId)
    {
        if (isGameEnded) return;
        isGameEnded = true;
        isDialogueActive = false;
        Debug.Log($"[GameManager] Kích hoạt kết thúc: {endingId}");
        OnGameOver?.Invoke(endingId);
    }
}