using UnityEngine;
using System;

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
    }

    private void Update()
    {
        if (isGameEnded || isDialogueActive) return;

        UpdateBattery();
        UpdateSanity();
        UpdatePsychologicalEffects();
        CheckFailureConditions();
    }

    private void UpdateBattery()
    {
        if (isFlashlightOn)
        {
            battery -= batteryDrainRate * Time.deltaTime;
            if (battery <= 0f)
            {
                battery = 0f;
                isFlashlightOn = false;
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

    public void ModifyStats(float dHp, float dSanity, float dBattery, float dStamina, int dTrust, int dTruth)
    {
        hp = Mathf.Clamp(hp + dHp, 0f, 100f);
        sanity = Mathf.Clamp(sanity + dSanity, 0f, 100f);
        battery = Mathf.Clamp(battery + dBattery, 0f, 100f);
        stamina = Mathf.Clamp(stamina + dStamina, 0f, 100f);
        trust += dTrust;
        truth += dTruth;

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
        Debug.Log($"[GameManager] Kích hoạt kết thúc: {endingId}");
        OnGameOver?.Invoke(endingId);
    }
}