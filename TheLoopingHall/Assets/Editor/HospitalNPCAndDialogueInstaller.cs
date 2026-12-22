using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TheLoopingHall.Environment;
using TheLoopingHall.UI;

namespace TheLoopingHall.Editor
{
    /// <summary>
    /// Installs NPC "Patient 01" lying on the bed in Patient Room 101,
    /// sets up the bottom pixel-art Dialogue Box with Option A & Option B reply buttons,
    /// connects DialogueGraphSystem (autoStartOnPlay = false) and EventSystem (New Input System),
    /// and saves AbandonedHospital.unity automatically on script reload.
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalNPCAndDialogueInstaller
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string PatientSpritePath = "Assets/Art/Characters/patient_01_bed.png";
        private const string ChoiceBtnSpritePath = "Assets/Art/UI/hud_choice_btn.png";
        private const string PanelBgSpritePath = "Assets/Art/UI/hud_panel_bg.png";
        private const string PromptESpritePath = "Assets/Art/Decorations/prompt_key_e.png";
        private const string PixelFontPath = "Assets/Art/UI/PixelHUDFont.fontsettings";
        private const string PatientPrefabPath = "Assets/Prefabs/Environment/PF_Patient01_OnBed.prefab";
        private const string DialogueHudPrefabPath = "Assets/Prefabs/UI/PF_DialogueBoxHUD.prefab";
        private const string InstalledPrefKey = "TheLoopingHall_Patient01AndDialogue_v1";

        static HospitalNPCAndDialogueInstaller()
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

        [MenuItem("Tools/The Looping Hall/Install Patient 01 NPC & Dialogue Box")]
        public static void InstallPatient01AndDialogue()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene target = (active.IsValid() && active.path == ScenePath)
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!target.IsValid())
            {
                Debug.LogError("[NPCInstaller] Failed to open scene: " + ScenePath);
                return;
            }

            InstallIntoScene(target, saveScene: true);
            EditorPrefs.SetBool(InstalledPrefKey, true);
        }

        private static void InstallIntoScene(Scene scene, bool saveScene)
        {
            ConfigureSprites();

            Font pixelFont = AssetDatabase.LoadAssetAtPath<Font>(PixelFontPath);
            if (pixelFont == null)
            {
                // Ensure HUD installer generated PixelHUDFont first
                HospitalHUDInstaller.InstallPixelHUD();
                pixelFont = AssetDatabase.LoadAssetAtPath<Font>(PixelFontPath);
            }

            GameObject patientPrefab = CreateOrUpdatePatientPrefab();
            GameObject dialogueHudPrefab = CreateOrUpdateDialogueHudPrefab(pixelFont);

            // 1. Place Patient 01 on the hospital bed in Patient Room 101 (29.5, 41.5)
            Vector3 bedPos = new Vector3(29.5f, 41.5f, 0f);
            GameObject oldEmptyBed = GameObject.Find("Room101_Bed");
            Transform bedParent = null;
            if (oldEmptyBed != null)
            {
                bedPos = oldEmptyBed.transform.position;
                bedParent = oldEmptyBed.transform.parent;
                UnityEngine.Object.DestroyImmediate(oldEmptyBed);
            }

            GameObject oldNpc = GameObject.Find("Patient 01");
            if (oldNpc != null) UnityEngine.Object.DestroyImmediate(oldNpc);

            if (bedParent == null)
            {
                GameObject furn = GameObject.Find("Furniture");
                bedParent = furn != null ? furn.transform : null;
            }

            GameObject npcInst = (GameObject)PrefabUtility.InstantiatePrefab(patientPrefab, bedParent);
            npcInst.name = "Patient 01";
            npcInst.transform.position = bedPos;
            var ys = npcInst.GetComponent<YSortByFeet>();
            if (ys != null) ys.UpdateSortingOrder();
            EditorUtility.SetDirty(npcInst);

            // 2. Ensure DialogueGraphSystem is in scene with autoStartOnPlay = false
            DialogueGraphSystem graph = UnityEngine.Object.FindFirstObjectByType<DialogueGraphSystem>();
            if (graph == null)
            {
                GameObject dsObj = new GameObject("DialogueSystem");
                graph = dsObj.AddComponent<DialogueGraphSystem>();
            }
            graph.defaultChapter = "patient_01";
            graph.autoStartOnPlay = false;
            EditorUtility.SetDirty(graph);

            // 3. Ensure EventSystem with InputSystemUIInputModule exists so Option A / B buttons are mouse-clickable
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }

            // 4. Place bottom DialogueBoxHUD_Canvas
            GameObject oldHud = GameObject.Find("DialogueBoxHUD_Canvas");
            if (oldHud != null) UnityEngine.Object.DestroyImmediate(oldHud);

            GameObject hudInst = (GameObject)PrefabUtility.InstantiatePrefab(dialogueHudPrefab);
            hudInst.name = "DialogueBoxHUD_Canvas";
            EditorUtility.SetDirty(hudInst);

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[NPCInstaller] Installed 'Patient 01' on bed at {bedPos} + bottom pixel Dialogue Box (Option A & B)!");
        }

        private static void ConfigureSprites()
        {
            var patImp = AssetImporter.GetAtPath(PatientSpritePath) as TextureImporter;
            if (patImp != null)
            {
                patImp.textureType = TextureImporterType.Sprite;
                patImp.spriteImportMode = SpriteImportMode.Single;
                patImp.spritePixelsPerUnit = 16f;
                patImp.filterMode = FilterMode.Point;
                patImp.textureCompression = TextureImporterCompression.Uncompressed;
                patImp.mipmapEnabled = false;

                var settings = new TextureImporterSettings();
                patImp.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(0.5f, 0.18f);
                patImp.SetTextureSettings(settings);
                patImp.SaveAndReimport();
            }

            var btnImp = AssetImporter.GetAtPath(ChoiceBtnSpritePath) as TextureImporter;
            if (btnImp != null)
            {
                btnImp.textureType = TextureImporterType.Sprite;
                btnImp.spriteImportMode = SpriteImportMode.Single;
                btnImp.spritePixelsPerUnit = 16f;
                btnImp.filterMode = FilterMode.Point;
                btnImp.textureCompression = TextureImporterCompression.Uncompressed;
                btnImp.mipmapEnabled = false;
                btnImp.spriteBorder = new Vector4(4, 4, 4, 4);
                btnImp.SaveAndReimport();
            }
        }

        private static void ConfigureColliderShadowCaster(ShadowCaster2D caster, Collider2D sourceCollider)
        {
            int[] allIds = SortingLayer.layers.Select(l => l.id).ToArray();
            Type providerType = typeof(ShadowCaster2D).Assembly.GetType(
                "UnityEngine.Rendering.Universal.ShadowShape2DProvider_Collider2D");

            caster.castsShadows = true;
            caster.selfShadows = false;
            caster.castingOption = ShadowCaster2D.ShadowCastingOptions.CastShadow;

            var so = new SerializedObject(caster);
            var srcProp = so.FindProperty("m_ShadowCastingSource");
            if (srcProp != null) srcProp.intValue = 2;
            var compProp = so.FindProperty("m_ShadowShape2DComponent");
            if (compProp != null) compProp.objectReferenceValue = sourceCollider;
            var provProp = so.FindProperty("m_ShadowShape2DProvider");
            if (provProp != null && providerType != null)
            {
                provProp.managedReferenceValue = Activator.CreateInstance(providerType);
            }
            var layersProp = so.FindProperty("m_ApplyToSortingLayers");
            if (layersProp != null)
            {
                layersProp.arraySize = allIds.Length;
                for (int i = 0; i < allIds.Length; i++)
                    layersProp.GetArrayElementAtIndex(i).intValue = allIds[i];
            }
            var selfProp = so.FindProperty("m_SelfShadows");
            if (selfProp != null) selfProp.boolValue = false;
            var castsProp = so.FindProperty("m_CastsShadows");
            if (castsProp != null) castsProp.boolValue = true;
            var optProp = so.FindProperty("m_CastingOption");
            if (optProp != null) optProp.intValue = (int)ShadowCaster2D.ShadowCastingOptions.CastShadow;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(caster);
        }

        private static GameObject CreateOrUpdatePatientPrefab()
        {
            Sprite patSp = AssetDatabase.LoadAssetAtPath<Sprite>(PatientSpritePath);
            Sprite promptSp = AssetDatabase.LoadAssetAtPath<Sprite>(PromptESpritePath);
            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
            Material unlitMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

            GameObject root = new GameObject("PF_Patient01_OnBed");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = patSp;
            sr.sortingLayerName = "Player";
            sr.sortingOrder = 0;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            if (litMat != null) sr.sharedMaterial = litMat;

            // Exact same base-aligned BoxCollider2D as PF_HospitalBed_V_Clean
            var box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1.54f, 1.98f);
            box.offset = new Vector2(0f, 0.51f);

            var ysort = root.AddComponent<YSortByFeet>();
            ysort.Configure(-0.48f, dynamicObject: false);

            var caster = root.AddComponent<ShadowCaster2D>();
            ConfigureColliderShadowCaster(caster, box);

            // Floating unlit [E] prompt above Patient 01
            GameObject promptObj = new GameObject("PromptKeyE");
            promptObj.transform.SetParent(root.transform, false);
            promptObj.transform.localPosition = new Vector3(0f, 2.45f, 0f);
            var promptSr = promptObj.AddComponent<SpriteRenderer>();
            promptSr.sprite = promptSp;
            promptSr.sortingLayerName = "Decor";
            promptSr.sortingOrder = 9500;
            if (unlitMat != null) promptSr.sharedMaterial = unlitMat;
            promptSr.enabled = false;

            var npc = root.AddComponent<PatientNPCInteractable>();
            npc.Configure("Patient 01", "patient_01", promptObj.transform, promptSr);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PatientPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject CreateOrUpdateDialogueHudPrefab(Font pixelFont)
        {
            string uiPfDir = Path.Combine(Application.dataPath, "Prefabs/UI");
            if (!Directory.Exists(uiPfDir)) Directory.CreateDirectory(uiPfDir);

            Sprite panelBgSp = AssetDatabase.LoadAssetAtPath<Sprite>(PanelBgSpritePath);
            Sprite choiceBtnSp = AssetDatabase.LoadAssetAtPath<Sprite>(ChoiceBtnSpritePath);

            GameObject canvasObj = new GameObject("PF_DialogueBoxHUD");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            canvas.pixelPerfect = true;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            var uiCtrl = canvasObj.AddComponent<HospitalDialogueBoxUI>();

            // Bottom-Centered Dialogue Box Panel (1260 x 284)
            GameObject panelObj = CreateUIObject("DialoguePanel", canvasObj.transform);
            RectTransform panelRt = panelObj.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0f);
            panelRt.anchorMax = new Vector2(0.5f, 0f);
            panelRt.pivot = new Vector2(0.5f, 0f);
            panelRt.anchoredPosition = new Vector2(0f, 24f);
            panelRt.sizeDelta = new Vector2(1260f, 284f);

            var panelImg = panelObj.AddComponent<Image>();
            panelImg.sprite = panelBgSp;
            panelImg.type = Image.Type.Sliced;
            panelImg.pixelsPerUnitMultiplier = 0.35f;

            // Speaker Name Badge at top-left of Dialogue Panel
            GameObject badgeObj = CreateUIObject("SpeakerBadge", panelObj.transform);
            RectTransform badgeRt = badgeObj.GetComponent<RectTransform>();
            SetTopLeft(badgeRt, new Vector2(24f, 18f), new Vector2(260f, 40f));
            var badgeImg = badgeObj.AddComponent<Image>();
            badgeImg.sprite = choiceBtnSp;
            badgeImg.type = Image.Type.Sliced;
            badgeImg.pixelsPerUnitMultiplier = 0.35f;

            Text speakerTxt = CreatePixelText("SpeakerText", badgeObj.transform, pixelFont, "PATIENT 01",
                new Vector2(16f, -8f), new Vector2(230f, 24f), new Vector3(1.0f, 1.0f, 1f),
                new Color(0.56f, 0.90f, 0.72f, 1f), TextAnchor.MiddleLeft, wrap: false);

            // Body Dialogue Text (word-wrapped pixel font)
            Text bodyTxt = CreatePixelText("BodyText", panelObj.transform, pixelFont, "",
                new Vector2(36f, -38f), new Vector2(1340f, 94f), new Vector3(0.88f, 0.88f, 1f),
                new Color(0.92f, 0.96f, 0.95f, 1f), TextAnchor.UpperLeft, wrap: true);
            bodyTxt.lineSpacing = 1.25f;

            // Option A Button
            var (btnA, txtA) = CreateChoiceButton(
                "OptionA_Button", panelObj.transform, choiceBtnSp, pixelFont,
                new Vector2(36f, -156f), new Vector2(1188f, 46f), "A: OPTION A");

            // Option B Button
            var (btnB, txtB) = CreateChoiceButton(
                "OptionB_Button", panelObj.transform, choiceBtnSp, pixelFont,
                new Vector2(36f, -214f), new Vector2(1188f, 46f), "B: OPTION B");

            // Close Button (shown on final dialogue line)
            var (btnClose, txtClose) = CreateChoiceButton(
                "Close_Button", panelObj.transform, choiceBtnSp, pixelFont,
                new Vector2(884f, -214f), new Vector2(340f, 46f), "[E / SPACE] CLOSE");

            panelObj.SetActive(false);

            uiCtrl.ConfigureReferences(panelObj, speakerTxt, bodyTxt, btnA, txtA, btnB, txtB, btnClose, txtClose);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(canvasObj, DialogueHudPrefabPath);
            UnityEngine.Object.DestroyImmediate(canvasObj);
            return saved;
        }

        private static (Button, Text) CreateChoiceButton(
            string name,
            Transform parent,
            Sprite btnSp,
            Font pixelFont,
            Vector2 pos,
            Vector2 size,
            string label)
        {
            GameObject btnObj = CreateUIObject(name, parent);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            SetTopLeft(rt, pos, size);

            var img = btnObj.AddComponent<Image>();
            img.sprite = btnSp;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 0.35f;

            var btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.86f, 0.92f, 0.92f, 1f);
            cb.highlightedColor = new Color(0.65f, 1.0f, 0.88f, 1f);
            cb.pressedColor = new Color(0.45f, 0.85f, 0.72f, 1f);
            cb.selectedColor = cb.highlightedColor;
            btn.colors = cb;

            Text txt = CreatePixelText("Label", btnObj.transform, pixelFont, label,
                new Vector2(20f, -10f), new Vector2((size.x - 40f) / 0.82f, 28f), new Vector3(0.82f, 0.82f, 1f),
                new Color(0.92f, 0.98f, 0.96f, 1f), TextAnchor.MiddleLeft, wrap: false);

            return (btn, txt);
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
            TextAnchor align,
            bool wrap)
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
            txt.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.05f, 0.07f, 0.09f, 0.95f);
            shadow.effectDistance = new Vector2(2f, -2f);

            return txt;
        }
    }
}
