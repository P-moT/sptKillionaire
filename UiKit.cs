// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EFT;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Killionaire;

// Building blocks for the report and career page, in the game's own font and the muted palette its menus use
internal static class UiKit
{
    internal static readonly Color Text = new(0.773f, 0.765f, 0.698f);
    internal static readonly Color Dim = new(0.55f, 0.55f, 0.52f);
    internal static readonly Color Faint = new(0.34f, 0.34f, 0.32f);
    internal static readonly Color Accent = new(0.894f, 0.765f, 0.427f); // New medals and personal bests
    internal static readonly Color Good = new(0.55f, 0.72f, 0.34f);
    internal static readonly Color Bad = new(0.80f, 0.27f, 0.22f);
    internal static readonly Color Neutral = new(0.85f, 0.60f, 0.25f);
    internal static readonly Color Backdrop = new(0.031f, 0.035f, 0.035f, 0.97f);
    internal static readonly Color Panel = new(0f, 0f, 0f, 0.45f);
    internal static readonly Color Header = new(0.11f, 0.115f, 0.11f, 0.92f);
    internal static readonly Color Line = new(1f, 1f, 1f, 0.07f);
    internal static readonly Color Hover = new(1f, 1f, 1f, 0.05f);
    internal static readonly Color Locked = new(0.22f, 0.22f, 0.21f, 0.55f); // Tint for a medal never earned

    private static TMP_FontAsset _font;
    private static TMP_FontAsset _boldFont;
    private static bool _fontSearched;
    private static bool _warnedNoFont;

    // The game's own font if it can be found, so the text looks like part of the game
    internal static TMP_FontAsset Font
    {
        get
        {
            FindFonts();
            return _font;
        }
    }

    internal static TMP_FontAsset BoldFont
    {
        get
        {
            FindFonts();
            return _boldFont ?? _font;
        }
    }

    private static void FindFonts()
    {
        if (_fontSearched && _font != null)
        {
            return;
        }
        _fontSearched = true;

        TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        // The game names several fonts "DON'T USE!", so its own picks come first, and plain before italic or outlined
        TMP_FontAsset[] bender = fonts.Where(font => Has(font, "bender"))
            .OrderBy(font => Has(font, "don't use"))
            .ThenByDescending(font => Has(font, "normal"))
            .ThenBy(font => Has(font, "italic") || Has(font, "outline") || Has(font, "overlay") || Has(font, "shadow"))
            .ToArray();
        _boldFont = bender.FirstOrDefault(font => Has(font, "bold") && !Has(font, "italic"));
        _font = bender.FirstOrDefault(font => !Has(font, "bold"))
                ?? _boldFont
                ?? DefaultFont()
                ?? fonts.FirstOrDefault();

        if (_font == null)
        {
            if (!_warnedNoFont)
            {
                Plugin.Log.LogWarning("No font found for Killionaire's text yet");
                _warnedNoFont = true;
            }
        }
        else
        {
            Plugin.Log.LogInfo($"Font: {_font.name}, bold: {_boldFont?.name ?? "none"} (available: {string.Join(", ", fonts.Select(font => font.name).Distinct())})");
        }
    }

    private static bool Has(TMP_FontAsset font, string part)
    {
        return font.name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static TMP_FontAsset DefaultFont()
    {
        try
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            return font != null ? font : null;
        }
        catch (Exception)
        {
            return null; // The game may not ship TextMeshPro's settings asset
        }
    }

    internal static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name).AddComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return rect;
    }

    // Fills the parent, inset by the given margins
    internal static RectTransform Stretch(this RectTransform rect, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
        return rect;
    }

    // Pinned to the top of the parent at full width, height tall and top down from its top edge
    internal static RectTransform Top(this RectTransform rect, float top, float height, float left = 0f, float right = 0f)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
        return rect;
    }

    internal static Image Fill(Transform parent, string name, Color color, bool blocksClicks = false)
    {
        var image = Rect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = blocksClicks;
        return image;
    }

    internal static Image Fill(this RectTransform rect, Color color, bool blocksClicks = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = blocksClicks;
        return image;
    }

    // A one pixel rule along the bottom of a rect
    internal static void Underline(this RectTransform rect, Color color)
    {
        RectTransform line = Fill(rect, "Rule", color).rectTransform;
        line.anchorMin = Vector2.zero;
        line.anchorMax = new Vector2(1f, 0f);
        line.pivot = new Vector2(0.5f, 0f);
        line.offsetMin = Vector2.zero;
        line.offsetMax = new Vector2(0f, 1f);
        line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; // Not a row of its own when the rect lays out children
    }

    internal static TextMeshProUGUI Label(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left,
        bool bold = false)
    {
        var label = Rect("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = bold ? BoldFont : Font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    internal static LayoutElement Size(this Component component, float width = -1f, float height = -1f, float flexibleWidth = -1f, float flexibleHeight = -1f)
    {
        LayoutElement layout = component.gameObject.GetComponent<LayoutElement>() ?? component.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = width;
        layout.minWidth = width;
        layout.preferredHeight = height;
        layout.minHeight = height;
        layout.flexibleWidth = flexibleWidth;
        layout.flexibleHeight = flexibleHeight;
        return layout;
    }

    internal static HorizontalLayoutGroup Row(this RectTransform rect, float spacing, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = spacing;
        row.childAlignment = align;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;
        return row;
    }

    internal static VerticalLayoutGroup Column(this RectTransform rect, float spacing, TextAnchor align = TextAnchor.UpperLeft)
    {
        var column = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = spacing;
        column.childAlignment = align;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        return column;
    }

    // A vertical scroll area filling the parent; add rows to the returned content, which stacks them top down
    internal static RectTransform Scroll(Transform parent, float spacing)
    {
        RectTransform viewport = Rect("Scroll", parent).Stretch();
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.Fill(new Color(0f, 0f, 0f, 0f), blocksClicks: true); // So the wheel scrolls between rows too

        RectTransform content = Rect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        content.Column(spacing);
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        scroll.inertia = false;
        return content;
    }

    // The medal's badge, or a dim placeholder when its image wasn't installed
    internal static Graphic Badge(Transform parent, Medal medal, float size, bool earned = true)
    {
        Texture2D texture = MedalLibrary.Badge(medal.Badge);
        Graphic graphic;
        if (texture != null)
        {
            var image = Rect(medal.Name, parent).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            graphic = image;
            graphic.color = earned ? Color.white : Locked;
        }
        else
        {
            graphic = Rect(medal.Name, parent).gameObject.AddComponent<Image>();
            graphic.color = earned ? Faint : new Color(Faint.r, Faint.g, Faint.b, 0.3f);
        }
        graphic.raycastTarget = false;
        graphic.rectTransform.sizeDelta = new Vector2(size, size);
        graphic.Size(size, size);
        return graphic;
    }

    internal static string Duration(int seconds)
    {
        return seconds >= 3600 ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}" : $"{seconds / 60}:{seconds % 60:00}";
    }

    internal static string Plural(int count, string one, string many)
    {
        return $"{count:N0} {(count == 1 ? one : many)}";
    }

    // Upper-case with a little tracking, the way the game sets its headings
    internal static string Heading(string text)
    {
        return $"<cspace=0.06em>{text.ToUpperInvariant()}</cspace>";
    }

    private static readonly Dictionary<string, string> MapNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bigmap"] = "Customs",
        ["factory4_day"] = "Factory",
        ["factory4_night"] = "Night Factory",
        ["Woods"] = "Woods",
        ["Shoreline"] = "Shoreline",
        ["Interchange"] = "Interchange",
        ["RezervBase"] = "Reserve",
        ["laboratory"] = "The Lab",
        ["laboratory_dark"] = "The Lab",
        ["laboratory_event"] = "Infected Lab",
        ["factory_event"] = "Infected Factory",
        ["Lighthouse"] = "Lighthouse",
        ["TarkovStreets"] = "Streets of Tarkov",
        ["Sandbox"] = "Ground Zero",
        ["Sandbox_high"] = "Ground Zero",
        ["Sandbox_start"] = "Ground Zero",
        ["Icebreaker"] = "Icebreaker",
        ["Terminal"] = "Terminal",
        ["Terminal_ui"] = "Terminal",
        ["Lighthouse2"] = "Lighthouse",
        ["Labyrinth"] = "The Labyrinth",
    };

    internal static string MapName(string locationId)
    {
        if (string.IsNullOrEmpty(locationId))
        {
            return "Unknown";
        }
        return MapNames.TryGetValue(locationId, out string name) ? name : locationId;
    }

    internal static (string Text, Color Color) Result(ExitStatus status)
    {
        return status switch
        {
            ExitStatus.Survived => ("Survived", Good),
            ExitStatus.Runner => ("Run through", Neutral),
            ExitStatus.Killed => ("Killed in action", Bad),
            ExitStatus.MissingInAction => ("Missing in action", Bad),
            ExitStatus.Left => ("Left the action", Bad),
            ExitStatus.Transit => ("Transit", Neutral),
            _ => (status.ToString(), Dim),
        };
    }

    internal static (string Text, Color Color) Result(string status)
    {
        return Enum.TryParse(status, out ExitStatus parsed) ? Result(parsed) : (status ?? "Unknown", Dim);
    }

    // Logs a UI hierarchy once, for lining Killionaire's screens up with the game's
    internal static void Dump(Transform root, string why)
    {
        if (!Plugin.LogUiLayout.Value || root == null)
        {
            return;
        }
        var text = new StringBuilder($"UI layout ({why}):\n");
        DumpInto(text, root, 0);
        Plugin.Log.LogInfo(text.ToString());
    }

    private static void DumpInto(StringBuilder text, Transform node, int depth)
    {
        if (depth > 12)
        {
            return;
        }
        var rect = node as RectTransform;
        text.Append(' ', depth * 2).Append(node.name).Append(node.gameObject.activeSelf ? "" : " (off)");
        if (rect != null)
        {
            Rect r = rect.rect;
            text.Append($" [{r.width:0}x{r.height:0} at {rect.anchoredPosition.x:0},{rect.anchoredPosition.y:0}, anchors {rect.anchorMin}-{rect.anchorMax}]");
        }
        foreach (Component component in node.GetComponents<Component>())
        {
            if (component is Transform)
            {
                continue;
            }
            text.Append(' ').Append(component?.GetType().Name ?? "missing");
            if (component is TMP_Text label)
            {
                text.Append($"=\"{label.text}\"");
            }
        }
        text.Append('\n');
        for (int i = 0; i < node.childCount; i++)
        {
            DumpInto(text, node.GetChild(i), depth + 1);
        }
    }
}

// Sends hover in and out to a callback, for the career page's detail line
internal class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    internal Action<bool> Hovered;

    public HoverRelay(IntPtr pointer) : base(pointer)
    {
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Hovered?.Invoke(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Hovered?.Invoke(false);
    }
}

// Badges drop in one after another, slightly oversized and settling, on unscaled time so a paused menu still plays it
internal class PopIn : MonoBehaviour
{
    private const float Seconds = 0.22f;
    private const float FromScale = 1.35f;

    internal float Delay;
    private CanvasGroup _group;
    private float _start;

    public PopIn(IntPtr pointer) : base(pointer)
    {
    }

    private void OnEnable()
    {
        _group = gameObject.GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
        _start = Time.unscaledTime + Delay;
        Apply(0f);
    }

    private void Update()
    {
        float t = Mathf.Clamp01((Time.unscaledTime - _start) / Seconds);
        Apply(t);
        if (t >= 1f)
        {
            enabled = false;
        }
    }

    private void Apply(float t)
    {
        float eased = 1f - (1f - t) * (1f - t);
        float scale = Mathf.Lerp(FromScale, 1f, eased);
        transform.localScale = new Vector3(scale, scale, 1f);
        _group.alpha = Mathf.Clamp01(t * 1.6f);
    }
}
