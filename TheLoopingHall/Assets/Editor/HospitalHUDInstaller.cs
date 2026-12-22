using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TheLoopingHall.UI;

namespace TheLoopingHall.Editor
{
    /// <summary>
    /// Creates the crisp pixel-style bitmap Font asset, pixel-art HP (green, longer) &
    /// Sanity (blue, shorter & thinner) top-left HUD prefab, and installs it + GameManager
    /// into AbandonedHospital.unity automatically on script reload.
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalHUDInstaller
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string UiArtRoot = "Assets/Art/UI";
        private const string FontAtlasPath = "Assets/Art/UI/pixel_font_atlas.png";
        private const string FontMatPath = "Assets/Art/UI/M_PixelHUDFont.mat";
        private const string FontAssetPath = "Assets/Art/UI/PixelHUDFont.fontsettings";
        private const string HudPrefabPath = "Assets/Prefabs/UI/PF_PlayerStatusHUD.prefab";
        private const string GameManagerPrefabPath = "Assets/_Project/Prefabs/GameManager.prefab";
        private const string InstalledPrefKey = "TheLoopingHall_PixelStatusHUD_v1";

        static HospitalHUDInstaller()
        {
            EditorApplication.delayCall += AutoInstallOnce;
        }

        private static void AutoInstallOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(InstalledPrefKey, false)) return;

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == ScenePath)
            {
                InstallIntoScene(active, saveScene: true);
                EditorPrefs.SetBool(InstalledPrefKey, true);
            }
        }

        [MenuItem("Tools/The Looping Hall/Install Pixel HP & Sanity HUD")]
        public static void InstallPixelHUD()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene target = (active.IsValid() && active.path == ScenePath)
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!target.IsValid())
            {
                Debug.LogError("[HUDInstaller] Failed to open scene: " + ScenePath);
                return;
            }

            InstallIntoScene(target, saveScene: true);
            EditorPrefs.SetBool(InstalledPrefKey, true);
        }

        private static void InstallIntoScene(Scene scene, bool saveScene)
        {
            EnsureFolders();
            ConfigureUITextures();
            Font pixelFont = CreateOrUpdatePixelBitmapFont();
            GameObject hudPrefab = CreateOrUpdateHudPrefab(pixelFont);

            // 1. Ensure existing GameManager.prefab is present in AbandonedHospital.unity so hp & sanity are live
            if (Object.FindFirstObjectByType<GameManager>() == null)
            {
                GameObject gmPf = AssetDatabase.LoadAssetAtPath<GameObject>(GameManagerPrefabPath);
                if (gmPf != null)
                {
                    GameObject gmInst = (GameObject)PrefabUtility.InstantiatePrefab(gmPf);
                    gmInst.name = "GameManager";
                    Debug.Log("[HUDInstaller] Added existing GameManager.prefab to AbandonedHospital.unity.");
                }
            }

            // 2. Place / update PlayerStatusHUD_Canvas in scene
            GameObject oldHud = GameObject.Find("PlayerStatusHUD_Canvas");
            if (oldHud != null) Object.DestroyImmediate(oldHud);

            GameObject hudInst = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);
            hudInst.name = "PlayerStatusHUD_Canvas";
            EditorUtility.SetDirty(hudInst);

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[HUDInstaller] Installed top-left Pixel HP (green, longer) & Sanity (blue, thinner/shorter) HUD!");
        }

        private static void EnsureFolders()
        {
            string pfDir = Path.Combine(Application.dataPath, "Prefabs/UI");
            if (!Directory.Exists(pfDir)) Directory.CreateDirectory(pfDir);
        }

        private static void ConfigureUITextures()
        {
            // Font atlas: Default Texture2D, Point, Uncompressed
            var atlasImp = AssetImporter.GetAtPath(FontAtlasPath) as TextureImporter;
            if (atlasImp != null)
            {
                atlasImp.textureType = TextureImporterType.Default;
                atlasImp.alphaIsTransparency = true;
                atlasImp.filterMode = FilterMode.Point;
                atlasImp.textureCompression = TextureImporterCompression.Uncompressed;
                atlasImp.mipmapEnabled = false;
                atlasImp.npotScale = TextureImporterNPOTScale.None;
                atlasImp.SaveAndReimport();
            }

            // UI Sprites (with 9-slice borders on frames)
            var spriteSpecs = new (string file, Vector4 border)[]
            {
                ("hud_bar_frame.png",   new Vector4(4, 4, 4, 4)),
                ("hud_panel_bg.png",    new Vector4(4, 4, 4, 4)),
                ("hud_fill_hp.png",     Vector4.zero),
                ("hud_fill_sanity.png", Vector4.zero),
                ("hud_icon_hp.png",     Vector4.zero),
                ("hud_icon_sanity.png", Vector4.zero),
            };

            foreach (var s in spriteSpecs)
            {
                string path = $"{UiArtRoot}/{s.file}";
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 16f;
                imp.filterMode = FilterMode.Point;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
                imp.spriteBorder = s.border;
                imp.SaveAndReimport();
            }
        }

        private static Font CreateOrUpdatePixelBitmapFont()
        {
            Texture2D atlasTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FontAtlasPath);
            Shader uiShader = Shader.Find("UI/Default");

            Material fontMat = AssetDatabase.LoadAssetAtPath<Material>(FontMatPath);
            if (fontMat == null)
            {
                fontMat = new Material(uiShader);
                AssetDatabase.CreateAsset(fontMat, FontMatPath);
            }
            else if (uiShader != null)
            {
                fontMat.shader = uiShader;
            }
            fontMat.mainTexture = atlasTex;
            EditorUtility.SetDirty(fontMat);

            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontAssetPath);
            if (font == null)
            {
                font = new Font();
                AssetDatabase.CreateAsset(font, FontAssetPath);
            }

            font.material = fontMat;

            // Build exact CharacterInfo array for ASCII 32..126 packed in 16x6 grid of 16x24 cells (256x144 atlas)
            const int cols = 16;
            const int cellW = 16;
            const int cellH = 24;
            const float texW = 256f;
            const float texH = 144f;

            var charInfos = new CharacterInfo[95];
            for (int code = 32; code <= 126; code++)
            {
                int idx = code - 32;
                int col = idx % cols;
                int row = idx / cols;

                float uMin = (col * cellW) / texW;
                float uMax = ((col + 1) * cellW) / texW;
                float vTop = 1f - (row * cellH) / texH;
                float vBot = 1f - ((row + 1) * cellH) / texH;

                CharacterInfo ci = new CharacterInfo
                {
                    index = code,
                    uvBottomLeft = new Vector2(uMin, vBot),
                    uvBottomRight = new Vector2(uMax, vBot),
                    uvTopLeft = new Vector2(uMin, vTop),
                    uvTopRight = new Vector2(uMax, vTop),
                    minX = 0,
                    maxX = cellW,
                    minY = -4,
                    maxY = 20,
                    advance = (code == 32) ? 9 : 13
                };
                charInfos[idx] = ci;
            }

            font.characterInfo = charInfos;

            var so = new SerializedObject(font);
            var lineSpaceProp = so.FindProperty("m_LineSpacing");
            if (lineSpaceProp != null) lineSpaceProp.floatValue = 24f;
            var ascentProp = so.FindProperty("m_Ascent");
            if (ascentProp != null) ascentProp.floatValue = 18f;
            var fontSizeProp = so.FindProperty("m_FontSize");
            if (fontSizeProp != null) fontSizeProp.floatValue = 24f;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(font);
            return font;
        }

        private static GameObject CreateOrUpdateHudPrefab(Font pixelFont)
        {
            Sprite panelBgSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtRoot}/hud_panel_bg.png");
            Sprite frameSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtRoot}/hud_bar_frame.png");
            Sprite hpFillSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtRoot}/hud_fill_hp.png");
            Sprite sanFillSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtRoot}/hud_fill_sanity.png");
            Sprite hpIconSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtRoot}/hud_icon_hp.png");
            Sprite sanIconSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtRoot}/hud_icon_sanity.png");

            // Root ScreenSpaceOverlay Canvas
            GameObject canvasObj = new GameObject("PF_PlayerStatusHUD");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvas.pixelPerfect = true;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            var hudCtrl = canvasObj.AddComponent<PlayerStatusHUD>();

            // Top-Left Status Panel Container
            GameObject panelObj = CreateUIObject("StatusHUD_Panel", canvasObj.transform);
            RectTransform panelRt = panelObj.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 1f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.anchoredPosition = new Vector2(24f, -24f);
            panelRt.sizeDelta = new Vector2(455f, 104f);

            var panelImg = panelObj.AddComponent<Image>();
            panelImg.sprite = panelBgSp;
            panelImg.type = Image.Type.Sliced;
            panelImg.pixelsPerUnitMultiplier = 0.35f;
            panelImg.raycastTarget = false;

            // =================================================================
            // ROW 1: HP BAR (TOP — GREEN, LONGER & THICKER: 290 x 28)
            // =================================================================
            GameObject hpIconObj = CreateUIObject("HP_Icon", panelObj.transform);
            RectTransform hpIconRt = hpIconObj.GetComponent<RectTransform>();
            SetTopLeft(hpIconRt, new Vector2(16f, -15f), new Vector2(32f, 32f));
            var hpIconImg = hpIconObj.AddComponent<Image>();
            hpIconImg.sprite = hpIconSp;
            hpIconImg.raycastTarget = false;

            // HP Label ("HP")
            Text hpLabel = CreatePixelText("HP_Label", panelObj.transform, pixelFont, "HP",
                new Vector2(56f, -20f), new Vector2(44f, 24f), new Vector3(0.95f, 0.95f, 1f),
                new Color(0.76f, 0.96f, 0.82f, 1f), TextAnchor.MiddleLeft);

            // HP Bar Frame (Longer: 266 x 28)
            GameObject hpFrameObj = CreateUIObject("HP_BarFrame", panelObj.transform);
            RectTransform hpFrameRt = hpFrameObj.GetComponent<RectTransform>();
            SetTopLeft(hpFrameRt, new Vector2(96f, -17f), new Vector2(266f, 28f));
            var hpFrameImg = hpFrameObj.AddComponent<Image>();
            hpFrameImg.sprite = frameSp;
            hpFrameImg.type = Image.Type.Sliced;
            hpFrameImg.pixelsPerUnitMultiplier = 0.35f;
            hpFrameImg.raycastTarget = false;

            // HP Green Fill inside frame
            GameObject hpFillObj = CreateUIObject("HP_Fill", hpFrameObj.transform);
            RectTransform hpFillRt = hpFillObj.GetComponent<RectTransform>();
            hpFillRt.anchorMin = Vector2.zero;
            hpFillRt.anchorMax = Vector2.one;
            hpFillRt.offsetMin = new Vector2(5f, 5f);
            hpFillRt.offsetMax = new Vector2(-5f, -5f);
            var hpFillImg = hpFillObj.AddComponent<Image>();
            hpFillImg.sprite = hpFillSp;
            hpFillImg.type = Image.Type.Filled;
            hpFillImg.fillMethod = Image.FillMethod.Horizontal;
            hpFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            hpFillImg.fillAmount = 1f;
            hpFillImg.raycastTarget = false;

            // HP Percentage Text ("100%")
            Text hpPctText = CreatePixelText("HP_PercentText", panelObj.transform, pixelFont, "100%",
                new Vector2(372f, -19f), new Vector2(76f, 24f), new Vector3(1.0f, 1.0f, 1f),
                new Color(0.84f, 0.98f, 0.88f, 1f), TextAnchor.MiddleLeft);

            // =================================================================
            // ROW 2: SANITY BAR (BELOW — BLUE, SHORTER & THINNER: 192 x 18)
            // =================================================================
            GameObject sanIconObj = CreateUIObject("Sanity_Icon", panelObj.transform);
            RectTransform sanIconRt = sanIconObj.GetComponent<RectTransform>();
            SetTopLeft(sanIconRt, new Vector2(20f, -60f), new Vector2(24f, 24f));
            var sanIconImg = sanIconObj.AddComponent<Image>();
            sanIconImg.sprite = sanIconSp;
            sanIconImg.raycastTarget = false;

            // Sanity Label ("SAN")
            Text sanLabel = CreatePixelText("Sanity_Label", panelObj.transform, pixelFont, "SAN",
                new Vector2(56f, -62f), new Vector2(44f, 20f), new Vector3(0.75f, 0.75f, 1f),
                new Color(0.74f, 0.88f, 1.0f, 1f), TextAnchor.MiddleLeft);

            // Sanity Bar Frame (Shorter & Thinner: 192 x 18)
            GameObject sanFrameObj = CreateUIObject("Sanity_BarFrame", panelObj.transform);
            RectTransform sanFrameRt = sanFrameObj.GetComponent<RectTransform>();
            SetTopLeft(sanFrameRt, new Vector2(96f, -63f), new Vector2(192f, 18f));
            var sanFrameImg = sanFrameObj.AddComponent<Image>();
            sanFrameImg.sprite = frameSp;
            sanFrameImg.type = Image.Type.Sliced;
            sanFrameImg.pixelsPerUnitMultiplier = 0.45f;
            sanFrameImg.raycastTarget = false;

            // Sanity Blue Fill inside frame
            GameObject sanFillObj = CreateUIObject("Sanity_Fill", sanFrameObj.transform);
            RectTransform sanFillRt = sanFillObj.GetComponent<RectTransform>();
            sanFillRt.anchorMin = Vector2.zero;
            sanFillRt.anchorMax = Vector2.one;
            sanFillRt.offsetMin = new Vector2(4f, 4f);
            sanFillRt.offsetMax = new Vector2(-4f, -4f);
            var sanFillImg = sanFillObj.AddComponent<Image>();
            sanFillImg.sprite = sanFillSp;
            sanFillImg.type = Image.Type.Filled;
            sanFillImg.fillMethod = Image.FillMethod.Horizontal;
            sanFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            sanFillImg.fillAmount = 1f;
            sanFillImg.raycastTarget = false;

            // Sanity Percentage Text ("100%")
            Text sanPctText = CreatePixelText("Sanity_PercentText", panelObj.transform, pixelFont, "100%",
                new Vector2(298f, -61f), new Vector2(76f, 22f), new Vector3(0.85f, 0.85f, 1f),
                new Color(0.80f, 0.91f, 1.0f, 1f), TextAnchor.MiddleLeft);

            hudCtrl.ConfigureReferences(hpFillImg, hpPctText, sanFillImg, sanPctText);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(canvasObj, HudPrefabPath);
            Object.DestroyImmediate(canvasObj);
            return saved;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void SetTopLeft(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        private static Text CreatePixelText(
            string name,
            Transform parent,
            Font font,
            string content,
            Vector2 pos,
            Vector2 size,
            Vector3 scale,
            Color color,
            TextAnchor align)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetTopLeft(rt, pos, size);
            rt.localScale = scale;

            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.06f, 0.08f, 0.10f, 0.95f);
            shadow.effectDistance = new Vector2(2f, -2f);

            return txt;
        }
    }
}
