using CozyValley.Player;
using CozyValley.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.Editor
{
    public static class TitleScreenBuilder
    {
        private const string MainTilesPath = "Assets/craftpixNetFreeUIRPG/PNG/Main_tiles.png";
        private const string ButtonsPath = "Assets/craftpixNetFreeUIRPG/PNG/Buttons.png";
        private const string IconsPath = "Assets/craftpixNetFreeUIRPG/PNG/Icons.png";
        private const string FredokaPath = "Assets/UI/Fonts/Fredoka-VariableFont_wdth,wght.ttf";

        [MenuItem("CozyValley/UI/Build Title Screen")]
        public static string Build()
        {
            Sprite woodWide = LoadSprite(MainTilesPath, "main_panel_wood_wide");
            Sprite parchmentWide = LoadSprite(MainTilesPath, "main_panel_parchment_wide");
            Sprite btnNorm = LoadSprite(ButtonsPath, "btn_green_wide_normal");
            Sprite btnHover = LoadSprite(ButtonsPath, "btn_green_wide_hover");
            Sprite btnPress = LoadSprite(ButtonsPath, "btn_green_wide_pressed");
            Sprite btnDis = LoadSprite(ButtonsPath, "btn_green_wide_highlight");
            Sprite heartIcon = LoadSprite(IconsPath, "icon_r0_c5");
            Font fredoka = AssetDatabase.LoadAssetAtPath<Font>(FredokaPath);

            // Remove existing TitleScreenCanvas to avoid duplicates
            var existing = GameObject.Find("TitleScreenCanvas");
            if (existing != null)
                Object.DestroyImmediate(existing);

            var canvasGo = new GameObject("TitleScreenCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(TitleScreenController));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            canvas.pixelPerfect = true;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var canvasGroup = canvasGo.GetComponent<CanvasGroup>();

            // Subtle dark backdrop tint so title pops over bright sky/terrain
            var scrimGo = CreateUiObject("BackdropScrim", canvasGo.transform);
            StretchFull(scrimGo.GetComponent<RectTransform>());
            var scrimImg = scrimGo.AddComponent<Image>();
            scrimImg.color = new Color(0.05f, 0.06f, 0.09f, 0.20f);
            scrimImg.raycastTarget = false;

            // Title Banner Card (top-center)
            var titleCard = CreatePanel("TitleBanner", canvasGo.transform, woodWide, 2.0f, new Vector2(720f, 165f), new Vector2(0f, 220f), Color.white);
            var titleTxt = CreateText("TitleText", titleCard.transform, fredoka, 44, FontStyle.Bold, new Color(1f, 0.96f, 0.82f, 1f), "my day in the homestead", TextAnchor.MiddleCenter);
            titleTxt.resizeTextForBestFit = true;
            titleTxt.resizeTextMinSize = 24;
            titleTxt.resizeTextMaxSize = 44;
            var titleRt = titleTxt.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 0.34f);
            titleRt.anchorMax = new Vector2(1f, 0.95f);
            titleRt.offsetMin = new Vector2(88f, 0f);
            titleRt.offsetMax = new Vector2(-88f, 0f);
            AddOutline(titleTxt, new Color(0.14f, 0.07f, 0.03f, 0.95f), 2.0f);

            var subTxt = CreateText("SubtitleText", titleCard.transform, fredoka, 22, FontStyle.Normal, new Color(0.95f, 0.87f, 0.68f, 1f), "Farming  •  Townsfolk  •  Valley Life", TextAnchor.MiddleCenter);
            var subRt = subTxt.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 0.08f);
            subRt.anchorMax = new Vector2(1f, 0.38f);
            subRt.offsetMin = new Vector2(20f, 0f);
            subRt.offsetMax = new Vector2(-20f, 0f);
            AddOutline(subTxt, new Color(0.14f, 0.07f, 0.03f, 0.90f), 1.3f);

            if (heartIcon != null)
            {
                var decoL = CreateUiObject("HeartLeft", titleCard.transform);
                var dlRt = decoL.GetComponent<RectTransform>();
                dlRt.anchorMin = dlRt.anchorMax = new Vector2(0f, 0.65f);
                dlRt.anchoredPosition = new Vector2(56f, 0f);
                dlRt.sizeDelta = new Vector2(36f, 36f);
                var dlImg = decoL.AddComponent<Image>();
                dlImg.sprite = heartIcon;
                dlImg.preserveAspect = true;

                var decoR = CreateUiObject("HeartRight", titleCard.transform);
                var drRt = decoR.GetComponent<RectTransform>();
                drRt.anchorMin = drRt.anchorMax = new Vector2(1f, 0.65f);
                drRt.anchoredPosition = new Vector2(-56f, 0f);
                drRt.sizeDelta = new Vector2(36f, 36f);
                var drImg = decoR.AddComponent<Image>();
                drImg.sprite = heartIcon;
                drImg.preserveAspect = true;
            }

            // Menu Buttons Card (center)
            var menuCard = CreatePanel("MenuCard", canvasGo.transform, parchmentWide, 2.0f, new Vector2(390f, 290f), new Vector2(0f, -45f), Color.white);

            Button playBtn = CreateMenuButton("PlayButton", menuCard.transform, "Play", new Vector2(0f, 76f), btnNorm, btnHover, btnPress, btnDis, fredoka);
            Button controlsBtn = CreateMenuButton("ControlsButton", menuCard.transform, "Controls", new Vector2(0f, 0f), btnNorm, btnHover, btnPress, btnDis, fredoka);
            Button quitBtn = CreateMenuButton("QuitButton", menuCard.transform, "Quit", new Vector2(0f, -76f), btnNorm, btnHover, btnPress, btnDis, fredoka);

            // Controls Card (hidden until toggled)
            var controlsCard = CreatePanel("ControlsCard", canvasGo.transform, parchmentWide, 2.0f, new Vector2(460f, 280f), new Vector2(460f, -45f), Color.white);
            var ctrlHeader = CreateText("Header", controlsCard.transform, fredoka, 24, FontStyle.Bold, new Color(0.24f, 0.13f, 0.06f, 1f), "Controls", TextAnchor.MiddleCenter);
            var chRt = ctrlHeader.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0f, 0.78f);
            chRt.anchorMax = new Vector2(1f, 0.96f);
            chRt.offsetMin = Vector2.zero;
            chRt.offsetMax = Vector2.zero;

            var ctrlBody = CreateText(
                "Body",
                controlsCard.transform,
                fredoka,
                19,
                FontStyle.Normal,
                new Color(0.26f, 0.15f, 0.08f, 1f),
                "WASD — Move   |   Shift — Sprint\nE — Forage, Farm & Talk\n1-9 — Hotbar   |   I / Tab — Bag\nG — Call Momoka   |   Esc — Cursor",
                TextAnchor.MiddleCenter
            );
            var cbRt = ctrlBody.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.06f, 0.08f);
            cbRt.anchorMax = new Vector2(0.94f, 0.76f);
            cbRt.offsetMin = Vector2.zero;
            cbRt.offsetMax = Vector2.zero;
            controlsCard.SetActive(false);

            // Wire TitleScreenController serialized references
            var ctrl = canvasGo.GetComponent<TitleScreenController>();
            var so = new SerializedObject(ctrl);
            so.FindProperty("titleCanvasGroup").objectReferenceValue = canvasGroup;
            so.FindProperty("playButton").objectReferenceValue = playBtn;
            so.FindProperty("controlsButton").objectReferenceValue = controlsBtn;
            so.FindProperty("quitButton").objectReferenceValue = quitBtn;
            so.FindProperty("controlsCard").objectReferenceValue = controlsCard;
            so.FindProperty("gameHudCanvas").objectReferenceValue = GameObject.Find("GameHudCanvas");
            so.FindProperty("playerController").objectReferenceValue = Object.FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include);
            so.FindProperty("heldItem").objectReferenceValue = Object.FindFirstObjectByType<FirstPersonHeldItem>(FindObjectsInactive.Include);
            so.ApplyModifiedPropertiesWithoutUndo();

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();
            return $"Built TitleScreenCanvas cleanly! SceneDirty={scene.isDirty}";
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static GameObject CreatePanel(string name, Transform parent, Sprite sprite, float ppuMult, Vector2 size, Vector2 pos, Color tint)
        {
            var go = CreateUiObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMult;
            img.color = tint;
            return go;
        }

        private static Button CreateMenuButton(string name, Transform parent, string label, Vector2 pos, Sprite norm, Sprite hover, Sprite press, Sprite dis, Font font)
        {
            var go = CreateUiObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(280f, 60f);
            rt.anchoredPosition = pos;

            var img = go.AddComponent<Image>();
            img.sprite = norm;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.2f;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = hover != null ? hover : norm,
                pressedSprite = press != null ? press : norm,
                selectedSprite = hover != null ? hover : norm,
                disabledSprite = dis != null ? dis : norm
            };

            var txt = CreateText("Label", go.transform, font, 24, FontStyle.Bold, Color.white, label, TextAnchor.MiddleCenter);
            StretchFull(txt.GetComponent<RectTransform>());
            AddOutline(txt, new Color(0.08f, 0.18f, 0.09f, 0.92f), 1.3f);
            return btn;
        }

        private static Text CreateText(string name, Transform parent, Font font, int size, FontStyle style, Color color, string content, TextAnchor align)
        {
            var go = CreateUiObject(name, parent);
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.text = content;
            return txt;
        }

        private static void AddOutline(Text txt, Color col, float dist)
        {
            var ol = txt.gameObject.AddComponent<Outline>();
            ol.effectColor = col;
            ol.effectDistance = new Vector2(dist, -dist);
        }

        private static Sprite LoadSprite(string assetPath, string spriteName)
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                if (obj is Sprite s && s.name == spriteName) return s;
            return null;
        }
    }
}
