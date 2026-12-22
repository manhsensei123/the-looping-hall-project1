#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class Week34TestSetupTool
{
    [MenuItem("Tools/The Looping Hall/Setup Week 3-4 Test Scene")]
    public static void SetupWeek34TestScene()
    {
        // 1. ClueManager & LoopController
        ClueManager clueManager = Object.FindFirstObjectByType<ClueManager>();
        if (clueManager == null)
        {
            GameObject go = new GameObject("ClueManager");
            clueManager = go.AddComponent<ClueManager>();
            Undo.RegisterCreatedObjectUndo(go, "Create ClueManager");
        }

        LoopController loopController = Object.FindFirstObjectByType<LoopController>();
        if (loopController == null)
        {
            GameObject go = new GameObject("LoopController");
            loopController = go.AddComponent<LoopController>();
            Undo.RegisterCreatedObjectUndo(go, "Create LoopController");
        }

        // 2. Canvas & SanityBarUI
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Canvas");
        }

        SetupSanityHUD(canvas);
        SetupLoopTestButtons(canvas, loopController);

        // 3. Test 2D Objects (TestPlayer, TestDoor, TestClue)
        Sprite squareSprite = GetOrCreateTestSquareSprite();

        CreateTestPlayer(squareSprite);
        CreateTestDoor(squareSprite);
        CreateTestClue(squareSprite);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Week34TestSetupTool] Đã tạo xong toàn bộ đối tượng test Tuần 3-4 (ClueManager, LoopController, SanityHUD, TestButtons, TestPlayer, TestDoor, TestClue).");
    }

    private static void SetupSanityHUD(Canvas canvas)
    {
        Transform existingHud = canvas.transform.Find("SanityHUD");
        if (existingHud != null)
        {
            Undo.DestroyObjectImmediate(existingHud.gameObject);
        }

        GameObject hudGo = new GameObject("SanityHUD", typeof(RectTransform));
        hudGo.transform.SetParent(canvas.transform, false);
        Undo.RegisterCreatedObjectUndo(hudGo, "Create SanityHUD");

        RectTransform hudRect = hudGo.GetComponent<RectTransform>();
        hudRect.anchorMin = new Vector2(0f, 1f);
        hudRect.anchorMax = new Vector2(0f, 1f);
        hudRect.pivot = new Vector2(0f, 1f);
        hudRect.anchoredPosition = new Vector2(20f, -20f);
        hudRect.sizeDelta = new Vector2(300f, 110f);

        // Slider
        GameObject sliderGo = new GameObject("SanitySlider", typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(hudGo.transform, false);
        RectTransform sliderRect = sliderGo.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0f, 1f);
        sliderRect.anchorMax = new Vector2(1f, 1f);
        sliderRect.pivot = new Vector2(0.5f, 1f);
        sliderRect.anchoredPosition = new Vector2(0f, 0f);
        sliderRect.sizeDelta = new Vector2(0f, 24f);

        GameObject bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(sliderGo.transform, false);
        RectTransform bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;
        bgGo.GetComponent<Image>().color = new Color(0.15f, 0.15f, 0.15f, 0.9f);

        GameObject fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaGo.transform.SetParent(sliderGo.transform, false);
        RectTransform fillAreaRect = fillAreaGo.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = Vector2.zero;
        fillAreaRect.anchorMax = Vector2.one;
        fillAreaRect.sizeDelta = new Vector2(-8f, -8f);

        GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(fillAreaGo.transform, false);
        RectTransform fillRect = fillGo.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.sizeDelta = Vector2.zero;
        Image fillImg = fillGo.GetComponent<Image>();
        fillImg.color = new Color(0.28f, 0.82f, 0.65f, 1f);

        Slider slider = sliderGo.GetComponent<Slider>();
        slider.fillRect = fillRect;
        slider.targetGraphic = fillImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.value = 100f;

        // Texts
        TMP_Text valueText = CreateHUDText("SanityValueText", hudGo.transform, new Vector2(0f, -28f), "100%", 20);
        TMP_Text stateText = CreateHUDText("MilestoneStateText", hudGo.transform, new Vector2(0f, -54f), "Bình tĩnh", 18);
        TMP_Text clueText = CreateHUDText("ClueCountText", hudGo.transform, new Vector2(0f, -80f), "Manh mối: 0", 18);

        SanityBarUI sanityUI = hudGo.AddComponent<SanityBarUI>();
        sanityUI.sanitySlider = slider;
        sanityUI.sanityFillImage = fillImg;
        sanityUI.sanityValueText = valueText;
        sanityUI.milestoneStateText = stateText;
        sanityUI.clueCountText = clueText;
    }

    private static TMP_Text CreateHUDText(string name, Transform parent, Vector2 pos, string defaultText, float fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(0f, 26f);

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = defaultText;
        tmp.fontSize = fontSize;
        tmp.color = Color.white;
        return tmp;
    }

    private static void SetupLoopTestButtons(Canvas canvas, LoopController loopController)
    {
        Transform existingPanel = canvas.transform.Find("LoopTestButtons");
        if (existingPanel != null)
        {
            Undo.DestroyObjectImmediate(existingPanel.gameObject);
        }

        GameObject panelGo = new GameObject("LoopTestButtons", typeof(RectTransform));
        panelGo.transform.SetParent(canvas.transform, false);
        Undo.RegisterCreatedObjectUndo(panelGo, "Create LoopTestButtons");

        RectTransform panelRect = panelGo.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(1f, 1f);
        panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-20f, -20f);
        panelRect.sizeDelta = new Vector2(220f, 90f);

        Button anomalyBtn = CreateActionButton("Btn_ReportAnomaly", panelGo.transform, new Vector2(0f, 0f), "Báo Bất Thường");
        UnityEventTools.AddBoolPersistentListener(anomalyBtn.onClick, loopController.SubmitLoopDecision, true);

        Button normalBtn = CreateActionButton("Btn_ContinueNormal", panelGo.transform, new Vector2(0f, -45f), "Đi Tiếp Bình Thường");
        UnityEventTools.AddBoolPersistentListener(normalBtn.onClick, loopController.SubmitLoopDecision, false);
    }

    private static Button CreateActionButton(string name, Transform parent, Vector2 pos, string label)
    {
        GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);
        RectTransform rect = btnGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(0f, 36f);

        btnGo.GetComponent<Image>().color = new Color(0.22f, 0.24f, 0.30f, 0.95f);

        GameObject txtGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRect = txtGo.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.sizeDelta = Vector2.zero;

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 16;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;

        return btnGo.GetComponent<Button>();
    }

    private static Sprite GetOrCreateTestSquareSprite()
    {
        const string assetPath = "Assets/_Project/Resources/TestSquare.png";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (existing != null) return existing;

        string dir = Path.GetDirectoryName(assetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[16 * 16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();

        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 16f;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static void CreateTestPlayer(Sprite sprite)
    {
        GameObject existing = GameObject.Find("TestPlayer");
        if (existing != null)
        {
            SpriteRenderer existingSr = existing.GetComponent<SpriteRenderer>();
            if (existingSr != null)
            {
                existingSr.sprite = sprite;
                existingSr.color = new Color(0.3f, 0.8f, 1f, 1f);
                existingSr.sortingOrder = 10;
            }
            existing.transform.localScale = Vector3.one;
            if (existing.GetComponent<SimpleTestPlayerMover>() == null)
            {
                Undo.AddComponent<SimpleTestPlayerMover>(existing);
            }
            return;
        }

        GameObject go = new GameObject("TestPlayer");
        go.tag = "Player";
        go.transform.position = new Vector3(-3f, -1.5f, 0f);
        go.transform.localScale = Vector3.one;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(0.3f, 0.8f, 1f, 1f);
        sr.sortingOrder = 10;

        go.AddComponent<CircleCollider2D>();
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        go.AddComponent<SimpleTestPlayerMover>();

        Undo.RegisterCreatedObjectUndo(go, "Create TestPlayer");
    }

    private static void CreateTestDoor(Sprite sprite)
    {
        GameObject existing = GameObject.Find("TestDoor");
        if (existing != null)
        {
            SpriteRenderer existingSr = existing.GetComponent<SpriteRenderer>();
            if (existingSr != null)
            {
                existingSr.sprite = sprite;
                existingSr.color = new Color(0.9f, 0.65f, 0.25f, 1f);
                existingSr.sortingOrder = 5;
            }
            existing.transform.localScale = Vector3.one;
            return;
        }

        GameObject go = new GameObject("TestDoor");
        go.transform.position = new Vector3(0f, -1.5f, 0f);
        go.transform.localScale = Vector3.one;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(0.9f, 0.65f, 0.25f, 1f);
        sr.sortingOrder = 5;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;

        DialogueInteractable interactable = go.AddComponent<DialogueInteractable>();
        interactable.chapterId = "ch01";

        Undo.RegisterCreatedObjectUndo(go, "Create TestDoor");
    }

    private static void CreateTestClue(Sprite sprite)
    {
        GameObject existing = GameObject.Find("TestClue");
        if (existing != null)
        {
            SpriteRenderer existingSr = existing.GetComponent<SpriteRenderer>();
            if (existingSr != null)
            {
                existingSr.sprite = sprite;
                existingSr.color = new Color(0.95f, 0.3f, 0.45f, 1f);
                existingSr.sortingOrder = 5;
            }
            existing.transform.localScale = Vector3.one;
            return;
        }

        GameObject go = new GameObject("TestClue");
        go.transform.position = new Vector3(3f, -1.5f, 0f);
        go.transform.localScale = Vector3.one;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(0.95f, 0.3f, 0.45f, 1f);
        sr.sortingOrder = 5;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;

        CluePickup pickup = go.AddComponent<CluePickup>();
        pickup.clue = new ClueEntry
        {
            clueId = "clue_01",
            title = "Mảnh nhật ký ca trực",
            description = "Trang giấy ghi ngày trực bị xé lặp lại đúng 5 lần.",
            truthDelta = 1,
            trustDelta = 0,
            sanityDelta = -5f
        };

        Undo.RegisterCreatedObjectUndo(go, "Create TestClue");
    }
}
#endif
