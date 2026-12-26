using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

// Builds the game's UI elements from code so every screen shares one look.
public static class UIFactory
{
    public static readonly Color Gold = new Color(1f, 0.72f, 0.3f);
    public static readonly Color Ember = new Color(0.91f, 0.45f, 0.16f);
    public static readonly Color Blood = new Color(0.78f, 0.12f, 0.09f);
    public static readonly Color Stone = new Color(0.35f, 0.3f, 0.28f);
    public static readonly Color PanelColour = new Color(0.09f, 0.06f, 0.05f, 0.94f);
    public static readonly Color TintColour = new Color(0.04f, 0.03f, 0.03f, 0.8f);
    public static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
    public static readonly Vector2 ButtonSize = new Vector2(260f, 74f);

    private static Font font;

    private static Font DefaultFont
    {
        get
        {
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder)
    {
        GameObject canvasObject = new GameObject(name);
        canvasObject.transform.SetParent(parent, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();
        EnsureEventSystem();
        return canvas;
    }

    public static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<StandaloneInputModule>();
    }

    public static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return child.GetComponent<RectTransform>();
    }

    public static RectTransform CreateFullScreenRect(string name, Transform parent)
    {
        RectTransform rect = CreateRect(name, parent);
        StretchToParent(rect);
        return rect;
    }

    public static void StretchToParent(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // A centred, framed box like the pause and end screens.
    public static RectTransform CreatePanelBox(Transform parent, Vector2 size, Color frameColour)
    {
        RectTransform box = CreateRect("Box", parent);
        box.anchorMin = box.anchorMax = Centre;
        box.sizeDelta = size;
        box.gameObject.AddComponent<Image>().color = PanelColour;

        Outline frame = box.gameObject.AddComponent<Outline>();
        frame.effectColor = frameColour;
        frame.effectDistance = new Vector2(4f, -4f);
        return box;
    }

    public static Text MakeText(Transform parent, string content, int size, Color colour, TextAnchor alignment,
                                Vector2 anchor, Vector2 position, Vector2 boxSize, FontStyle style)
    {
        RectTransform rect = CreateRect("Text", parent);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = Centre;
        rect.anchoredPosition = position;
        rect.sizeDelta = boxSize;

        Text text = rect.gameObject.AddComponent<Text>();
        text.font = DefaultFont;
        text.fontSize = size;
        text.color = colour;
        text.alignment = alignment;
        text.fontStyle = style;
        text.text = content;
        text.supportRichText = true;
        text.lineSpacing = 1.25f;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(2f, -2f);

        return text;
    }

    public static Image MakeButton(Transform parent, string label, Vector2 position, Color colour, UnityAction onClick)
    {
        RectTransform rect = CreateRect(label + "Button", parent);
        rect.anchorMin = rect.anchorMax = Centre;
        rect.anchoredPosition = position;
        rect.sizeDelta = ButtonSize;

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = colour;

        Button button = rect.gameObject.AddComponent<Button>();
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        colours.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        button.colors = colours;
        button.onClick.AddListener(onClick);

        Text text = MakeText(rect, label, 32, new Color(0.1f, 0.06f, 0.04f), TextAnchor.MiddleCenter, Centre, Vector2.zero, ButtonSize, FontStyle.Bold);
        text.GetComponent<Outline>().enabled = false;

        return image;
    }

    public static Slider MakeSlider(Transform parent, string label, Vector2 position, float min, float max, float value,
                                    UnityAction<float> onChanged, System.Func<float, string> format)
    {
        Vector2 size = new Vector2(440f, 22f);

        MakeText(parent, label, 24, Color.white, TextAnchor.MiddleLeft, Centre,
            position + new Vector2(-60f, 34f), new Vector2(size.x - 120f, 34f), FontStyle.Normal);
        Text valueText = MakeText(parent, format(value), 24, Gold, TextAnchor.MiddleRight, Centre,
            position + new Vector2(170f, 34f), new Vector2(100f, 34f), FontStyle.Bold);

        RectTransform root = CreateRect(label + "Slider", parent);
        root.anchorMin = root.anchorMax = Centre;
        root.anchoredPosition = position;
        root.sizeDelta = size;

        Image background = CreateRect("Background", root).gameObject.AddComponent<Image>();
        StretchToParent(background.rectTransform);
        background.color = new Color(0.2f, 0.15f, 0.12f);

        RectTransform fillArea = CreateRect("Fill Area", root);
        StretchToParent(fillArea);
        Image fill = CreateRect("Fill", fillArea).gameObject.AddComponent<Image>();
        fill.color = Ember;
        fill.rectTransform.sizeDelta = Vector2.zero;

        RectTransform handleArea = CreateRect("Handle Area", root);
        StretchToParent(handleArea);
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);
        Image handle = CreateRect("Handle", handleArea).gameObject.AddComponent<Image>();
        handle.color = Gold;
        handle.rectTransform.sizeDelta = new Vector2(24f, 38f);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(onChanged);
        slider.onValueChanged.AddListener(v => valueText.text = format(v));
        return slider;
    }

    // Full-screen settings overlay shared by the main menu and the pause menu.
    public static GameObject BuildSettingsPanel(Transform parent, UnityAction onBack)
    {
        RectTransform panel = CreateFullScreenRect("SettingsPanel", parent);
        panel.gameObject.AddComponent<Image>().color = TintColour;

        RectTransform box = CreatePanelBox(panel, new Vector2(600f, 560f), Gold);
        MakeText(box, "SETTINGS", 60, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 210f), new Vector2(560f, 80f), FontStyle.Bold);

        MakeSlider(box, "Master volume", new Vector2(0f, 100f), 0f, 1f, GameSettings.MasterVolume,
            GameSettings.SetMasterVolume, v => $"{Mathf.RoundToInt(v * 100f)}%");
        MakeSlider(box, "Music and ambience", new Vector2(0f, 0f), 0f, 1f, GameSettings.MusicVolume,
            GameSettings.SetMusicVolume, v => $"{Mathf.RoundToInt(v * 100f)}%");
        MakeSlider(box, "Mouse sensitivity", new Vector2(0f, -100f), GameSettings.MinSensitivity, GameSettings.MaxSensitivity,
            GameSettings.MouseSensitivity, GameSettings.SetMouseSensitivity, v => $"{v:0.0}x");

        MakeButton(box, "BACK", new Vector2(0f, -205f), Stone, onBack);

        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }
}
