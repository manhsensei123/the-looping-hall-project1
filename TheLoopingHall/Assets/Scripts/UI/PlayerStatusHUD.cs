using UnityEngine;
using UnityEngine.UI;

namespace TheLoopingHall.UI
{
    /// <summary>
    /// Top-left pixel-art HUD displaying Player HP (green, longer) and Sanity (blue, shorter & thinner)
    /// bound live to GameManager.Instance.hp and GameManager.Instance.sanity with percentage readouts.
    /// </summary>
    public class PlayerStatusHUD : MonoBehaviour
    {
        [Header("HP Bar (Top - Green, Longer)")]
        [SerializeField] private Image hpFillImage;
        [SerializeField] private Text hpPercentText;

        [Header("Sanity Bar (Bottom - Blue, Shorter & Thinner)")]
        [SerializeField] private Image sanityFillImage;
        [SerializeField] private Text sanityPercentText;

        [Header("Animation & Warning Settings")]
        [SerializeField] private float fillSmoothSpeed = 10f;
        [SerializeField] private Color normalHpTextColor = new Color(0.84f, 0.98f, 0.88f, 1f);
        [SerializeField] private Color lowHpTextColor = new Color(0.98f, 0.42f, 0.38f, 1f);
        [SerializeField] private Color normalSanityTextColor = new Color(0.80f, 0.91f, 1.0f, 1f);
        [SerializeField] private Color lowSanityTextColor = new Color(0.56f, 0.72f, 1.0f, 1f);

        private float displayedHp = 100f;
        private float displayedSanity = 100f;
        private int lastShownHpInt = -1;
        private int lastShownSanityInt = -1;

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                displayedHp = Mathf.Clamp(GameManager.Instance.hp, 0f, 100f);
                displayedSanity = Mathf.Clamp(GameManager.Instance.sanity, 0f, 100f);
            }
            ApplyUI(forceText: true);
        }

        private void Update()
        {
            float targetHp = GameManager.Instance != null ? Mathf.Clamp(GameManager.Instance.hp, 0f, 100f) : displayedHp;
            float targetSanity = GameManager.Instance != null ? Mathf.Clamp(GameManager.Instance.sanity, 0f, 100f) : displayedSanity;

            displayedHp = Mathf.Lerp(displayedHp, targetHp, Time.unscaledDeltaTime * fillSmoothSpeed);
            displayedSanity = Mathf.Lerp(displayedSanity, targetSanity, Time.unscaledDeltaTime * fillSmoothSpeed);

            if (Mathf.Abs(displayedHp - targetHp) < 0.05f) displayedHp = targetHp;
            if (Mathf.Abs(displayedSanity - targetSanity) < 0.05f) displayedSanity = targetSanity;

            ApplyUI(forceText: false);
        }

        private void ApplyUI(bool forceText)
        {
            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = displayedHp / 100f;
            }

            if (sanityFillImage != null)
            {
                sanityFillImage.fillAmount = displayedSanity / 100f;
            }

            int hpInt = Mathf.RoundToInt(displayedHp);
            int sanInt = Mathf.RoundToInt(displayedSanity);

            if (hpPercentText != null)
            {
                if (forceText || hpInt != lastShownHpInt)
                {
                    lastShownHpInt = hpInt;
                    hpPercentText.text = $"{hpInt}%";
                }

                if (displayedHp <= 25f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                    hpPercentText.color = Color.Lerp(normalHpTextColor, lowHpTextColor, pulse);
                }
                else
                {
                    hpPercentText.color = normalHpTextColor;
                }
            }

            if (sanityPercentText != null)
            {
                if (forceText || sanInt != lastShownSanityInt)
                {
                    lastShownSanityInt = sanInt;
                    sanityPercentText.text = $"{sanInt}%";
                }

                if (displayedSanity <= 25f)
                {
                    float flicker = Mathf.PerlinNoise(Time.unscaledTime * 14f, 1.3f) > 0.25f ? 1f : 0.45f;
                    Color c = lowSanityTextColor;
                    c.a = flicker;
                    sanityPercentText.color = c;
                }
                else
                {
                    sanityPercentText.color = normalSanityTextColor;
                }
            }
        }

        public void ConfigureReferences(Image hpFill, Text hpTxt, Image sanFill, Text sanTxt)
        {
            hpFillImage = hpFill;
            hpPercentText = hpTxt;
            sanityFillImage = sanFill;
            sanityPercentText = sanTxt;
            ApplyUI(forceText: true);
        }
    }
}
