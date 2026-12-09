using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class DialogueCanvasBuilder
{
    private static Sprite LoadNamedSprite(string sheetPath, string spriteName)
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath(sheetPath);
        foreach (var o in objs)
        {
            if (o is Sprite s && s.name == spriteName)
                return s;
        }
        return null;
    }

    public static void Build()
    {
        string mainTilesPath = "Assets/craftpixNetFreeUIRPG/PNG/Main_tiles.png";
        string buttonsPath = "Assets/craftpixNetFreeUIRPG/PNG/Buttons.png";
        string iconsPath = "Assets/craftpixNetFreeUIRPG/PNG/Icons.png";

        Sprite parchmentFrame = LoadNamedSprite(mainTilesPath, "main_panel_parchment_wide");
        Sprite woodFrame = LoadNamedSprite(mainTilesPath, "main_panel_wood_wide");
        Sprite btnNormal = LoadNamedSprite(buttonsPath, "btn_green_wide_normal");
        Sprite btnHover = LoadNamedSprite(buttonsPath, "btn_green_wide_hover");
        Sprite btnPressed = LoadNamedSprite(buttonsPath, "btn_green_wide_pressed");
        Sprite btnDisabled = LoadNamedSprite(buttonsPath, "btn_green_wide_highlight");

        Sprite heartSprite = LoadNamedSprite(iconsPath, "icon_r0_c5");
        Sprite reactionSprite = LoadNamedSprite(iconsPath, "icon_r1_c3");
        Sprite arrowSprite = LoadNamedSprite(iconsPath, "icon_r2_c1");

        TMP_FontAsset bitmapFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Fredoka_TMP.asset");
        if (bitmapFont == null)
            bitmapFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/CraftpixBitmap_TMP.asset");
        if (bitmapFont == null)
            bitmapFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

        // Root canvas
        var canvasGo = new GameObject("DialogueCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // DialogueRoot
        var rootGo = new GameObject("DialogueRoot");
        rootGo.transform.SetParent(canvasGo.transform, false);
        var rootRt = rootGo.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0, 0);
        rootRt.anchorMax = new Vector2(1, 0);
        rootRt.pivot = new Vector2(0.5f, 0);
        rootRt.sizeDelta = new Vector2(0, 340);
        rootRt.anchoredPosition = new Vector2(0, 40);
        var rootCg = rootGo.AddComponent<CanvasGroup>();
        rootCg.alpha = 0f;
        rootCg.blocksRaycasts = false;

        // PortraitImage
        var portraitGo = new GameObject("PortraitImage");
        portraitGo.transform.SetParent(rootGo.transform, false);
        var portraitRt = portraitGo.AddComponent<RectTransform>();
        portraitRt.anchorMin = new Vector2(0, 0);
        portraitRt.anchorMax = new Vector2(0, 0);
        portraitRt.pivot = new Vector2(0.5f, 0);
        portraitRt.anchoredPosition = new Vector2(260, 0);
        portraitRt.sizeDelta = new Vector2(360, 460);
        var portraitImg = portraitGo.AddComponent<Image>();
        portraitImg.preserveAspect = true;
        portraitImg.enabled = false;

        // ReactionIcon (over portrait, top-right)
        var reactionGo = new GameObject("ReactionIcon");
        reactionGo.transform.SetParent(portraitGo.transform, false);
        var reactionRt = reactionGo.AddComponent<RectTransform>();
        reactionRt.anchorMin = new Vector2(1, 1);
        reactionRt.anchorMax = new Vector2(1, 1);
        reactionRt.pivot = new Vector2(1, 1);
        reactionRt.anchoredPosition = new Vector2(0, 0);
        reactionRt.sizeDelta = new Vector2(48, 48);
        var reactionImg = reactionGo.AddComponent<Image>();
        if (reactionSprite != null) { reactionImg.sprite = reactionSprite; reactionImg.preserveAspect = true; reactionImg.color = Color.white; }
        reactionGo.SetActive(false);

        // TextboxFrame (9-sliced parchment frame)
        var frameGo = new GameObject("TextboxFrame");
        frameGo.transform.SetParent(rootGo.transform, false);
        var frameRt = frameGo.AddComponent<RectTransform>();
        frameRt.anchorMin = new Vector2(0, 0);
        frameRt.anchorMax = new Vector2(1, 0);
        frameRt.pivot = new Vector2(0.5f, 0);
        frameRt.offsetMin = new Vector2(440, 0);
        frameRt.offsetMax = new Vector2(-120, 260);
        var frameImg = frameGo.AddComponent<Image>();
        if (parchmentFrame != null) { frameImg.sprite = parchmentFrame; frameImg.type = Image.Type.Sliced; frameImg.pixelsPerUnitMultiplier = 2.0f; frameImg.color = Color.white; }
        else { frameImg.color = new Color(0.08f, 0.08f, 0.12f, 0.92f); }

        // NamePlate (9-sliced wood bar)
        var namePlateGo = new GameObject("NamePlate");
        namePlateGo.transform.SetParent(frameGo.transform, false);
        var namePlateRt = namePlateGo.AddComponent<RectTransform>();
        namePlateRt.anchorMin = new Vector2(0, 1);
        namePlateRt.anchorMax = new Vector2(0, 1);
        namePlateRt.pivot = new Vector2(0, 0.5f);
        namePlateRt.anchoredPosition = new Vector2(30, 4);
        namePlateRt.sizeDelta = new Vector2(380, 62);
        var namePlateImg = namePlateGo.AddComponent<Image>();
        if (woodFrame != null) { namePlateImg.sprite = woodFrame; namePlateImg.type = Image.Type.Sliced; namePlateImg.pixelsPerUnitMultiplier = 2.0f; namePlateImg.color = Color.white; }
        else { namePlateImg.color = new Color(0.15f, 0.15f, 0.2f, 0.95f); }
        var hlg = namePlateGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(18, 18, 8, 8);
        hlg.spacing = 10;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        // HeartIcon
        var heartGo = new GameObject("HeartIcon");
        heartGo.transform.SetParent(namePlateGo.transform, false);
        var heartRt = heartGo.AddComponent<RectTransform>();
        heartRt.sizeDelta = new Vector2(32, 32);
        var heartImg = heartGo.AddComponent<Image>();
        if (heartSprite != null) { heartImg.sprite = heartSprite; heartImg.preserveAspect = true; heartImg.color = new Color(0.95f, 0.35f, 0.42f, 1f); }

        // NameText
        var nameTextGo = new GameObject("NameText");
        nameTextGo.transform.SetParent(namePlateGo.transform, false);
        var nameTextRt = nameTextGo.AddComponent<RectTransform>();
        nameTextRt.sizeDelta = new Vector2(210, 44);
        var nameTmp = nameTextGo.AddComponent<TextMeshProUGUI>();
        nameTmp.font = bitmapFont;
        nameTmp.fontSize = 24;
        nameTmp.color = new Color(0.99f, 0.95f, 0.84f, 1f);
        nameTmp.alignment = TextAlignmentOptions.Left;
        nameTmp.text = "NAME";

        // HeartMeterText
        var heartMeterGo = new GameObject("HeartMeterText");
        heartMeterGo.transform.SetParent(namePlateGo.transform, false);
        var heartMeterRt = heartMeterGo.AddComponent<RectTransform>();
        heartMeterRt.sizeDelta = new Vector2(96, 44);
        var heartMeterTmp = heartMeterGo.AddComponent<TextMeshProUGUI>();
        heartMeterTmp.font = bitmapFont;
        heartMeterTmp.fontSize = 20;
        heartMeterTmp.color = new Color(1f, 0.85f, 0.42f, 1f);
        heartMeterTmp.alignment = TextAlignmentOptions.Right;
        heartMeterTmp.text = "0/6";

        // BodyText
        var bodyGo = new GameObject("BodyText");
        bodyGo.transform.SetParent(frameGo.transform, false);
        var bodyRt = bodyGo.AddComponent<RectTransform>();
        bodyRt.anchorMin = new Vector2(0, 0);
        bodyRt.anchorMax = new Vector2(1, 1);
        bodyRt.offsetMin = new Vector2(46, 36);
        bodyRt.offsetMax = new Vector2(-72, -52);
        var bodyTmp = bodyGo.AddComponent<TextMeshProUGUI>();
        bodyTmp.font = bitmapFont;
        bodyTmp.fontSize = 26;
        bodyTmp.lineSpacing = 12f;
        bodyTmp.color = new Color(0.18f, 0.11f, 0.05f, 1f);
        bodyTmp.enableWordWrapping = true;
        bodyTmp.richText = true;
        bodyTmp.alignment = TextAlignmentOptions.TopLeft;
        bodyTmp.text = "";

        // ContinueArrow
        var arrowGo = new GameObject("ContinueArrow");
        arrowGo.transform.SetParent(frameGo.transform, false);
        var arrowRt = arrowGo.AddComponent<RectTransform>();
        arrowRt.anchorMin = new Vector2(1, 0);
        arrowRt.anchorMax = new Vector2(1, 0);
        arrowRt.pivot = new Vector2(0.5f, 0.5f);
        arrowRt.anchoredPosition = new Vector2(-44, 38);
        arrowRt.sizeDelta = new Vector2(28, 28);
        var arrowImg = arrowGo.AddComponent<Image>();
        if (arrowSprite != null) { arrowImg.sprite = arrowSprite; arrowImg.type = Image.Type.Simple; arrowImg.preserveAspect = true; arrowImg.color = Color.white; }
        arrowGo.SetActive(false);

        // ChoicePanel (right side above textbox, 9-sliced wood panel)
        var choicePanelGo = new GameObject("ChoicePanel");
        choicePanelGo.transform.SetParent(rootGo.transform, false);
        var choicePanelRt = choicePanelGo.AddComponent<RectTransform>();
        choicePanelRt.anchorMin = new Vector2(1, 0);
        choicePanelRt.anchorMax = new Vector2(1, 0);
        choicePanelRt.pivot = new Vector2(1, 0);
        choicePanelRt.anchoredPosition = new Vector2(-120, 280);
        choicePanelRt.sizeDelta = new Vector2(360, 0);
        var choiceVlg = choicePanelGo.AddComponent<VerticalLayoutGroup>();
        choiceVlg.padding = new RectOffset(14, 14, 14, 14);
        choiceVlg.spacing = 10;
        choiceVlg.childControlHeight = false;
        choiceVlg.childControlWidth = true;
        choiceVlg.childForceExpandHeight = false;
        var choiceCsf = choicePanelGo.AddComponent<ContentSizeFitter>();
        choiceCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var choicePanelImg = choicePanelGo.AddComponent<Image>();
        if (woodFrame != null) { choicePanelImg.sprite = woodFrame; choicePanelImg.type = Image.Type.Sliced; choicePanelImg.pixelsPerUnitMultiplier = 2.0f; choicePanelImg.color = Color.white; }
        else { choicePanelImg.color = new Color(0.15f, 0.15f, 0.2f, 0.95f); }
        choicePanelImg.raycastTarget = false;
        choicePanelGo.SetActive(false);

        // ChoiceButtonPrefab (9-sliced craftpix green button with SpriteSwap)
        var btnGo = new GameObject("ChoiceButton");
        var btnRt = btnGo.AddComponent<RectTransform>();
        btnRt.sizeDelta = new Vector2(332, 54);
        var btnImg = btnGo.AddComponent<Image>();
        btnImg.type = Image.Type.Sliced;
        btnImg.pixelsPerUnitMultiplier = 2.0f;
        if (btnNormal != null) { btnImg.sprite = btnNormal; btnImg.color = Color.white; }
        var btn = btnGo.AddComponent<Button>();
        if (btnNormal != null)
        {
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = btnHover != null ? btnHover : btnNormal,
                pressedSprite = btnPressed != null ? btnPressed : btnNormal,
                selectedSprite = btnHover != null ? btnHover : btnNormal,
                disabledSprite = btnDisabled != null ? btnDisabled : btnNormal
            };
        }
        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(btnGo.transform, false);
        var labelRt = labelGo.AddComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = new Vector2(12, 4);
        labelRt.offsetMax = new Vector2(-12, -4);
        var labelTmp = labelGo.AddComponent<TextMeshProUGUI>();
        labelTmp.font = bitmapFont;
        labelTmp.fontSize = 20;
        labelTmp.color = Color.white;
        labelTmp.alignment = TextAlignmentOptions.Center;
        labelTmp.text = "Choice";
        System.IO.Directory.CreateDirectory("Assets/Prefabs");
        var choiceButtonPrefabGo = PrefabUtility.SaveAsPrefabAsset(btnGo, "Assets/Prefabs/ChoiceButton.prefab");
        var choiceButtonPrefab = choiceButtonPrefabGo.GetComponent<Button>();
        UnityEngine.Object.DestroyImmediate(btnGo);

        // DialogueUIController
        var ctrl = canvasGo.AddComponent<CozyValley.Dialogue.DialogueUIController>();
        var so = new SerializedObject(ctrl);
        so.FindProperty("rootGroup").objectReferenceValue = rootCg;
        so.FindProperty("portraitImage").objectReferenceValue = portraitImg;
        so.FindProperty("nameText").objectReferenceValue = nameTmp;
        so.FindProperty("heartIcon").objectReferenceValue = heartImg;
        so.FindProperty("heartMeterText").objectReferenceValue = heartMeterTmp;
        so.FindProperty("bodyText").objectReferenceValue = bodyTmp;
        so.FindProperty("continueArrow").objectReferenceValue = arrowRt;
        so.FindProperty("choicePanel").objectReferenceValue = choicePanelRt;
        so.FindProperty("choiceButtonPrefab").objectReferenceValue = choiceButtonPrefab;
        so.FindProperty("reactionIcon").objectReferenceValue = reactionImg;
        so.ApplyModifiedProperties();

        // Save as prefab
        string path = "Assets/Prefabs/DialogueCanvas.prefab";
        PrefabUtility.SaveAsPrefabAsset(canvasGo, path);
        UnityEngine.Object.DestroyImmediate(canvasGo);
        Debug.Log("Saved prefab: " + path);
    }
}
