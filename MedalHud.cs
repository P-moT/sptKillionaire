// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Killionaire;

// A row of medals centred near the top of the screen, newest on the right, a line of text under it for each one, and
// the announcer reading them out one at a time. Lives for the whole game session so a callout at the end of a raid
// finishes over the menu
internal class MedalHud : MonoBehaviour
{
    private const float PopSeconds = 0.18f;
    private const float FadeSeconds = 0.45f;
    private const float PopScale = 1.8f;
    private const float SlideSharpness = 14f;
    private const int MaxShown = 8;
    private const float BadgeSpacing = 1.1f; // Distance between badge centres, as a multiple of their size

    // Text slams in from large, undershoots, settles and shakes, then swells slightly as it fades
    private const float SlamSeconds = 0.16f;
    private const float SettleSeconds = 0.08f;
    private const float SlamFromScale = 2.8f;
    private const float SlamUndershoot = 0.9f;
    private const float ShakeSeconds = 0.22f;
    private const float ShakePixels = 7f;
    private const float FadeSwell = 0.1f;
    private const int MaxTextLines = 4;
    private const float TextGap = 0.15f; // Space between the badges and the first line, as a multiple of the badge size
    private const float LineSpacing = 1.15f;

    private const float GapBetweenLines = 0.12f;
    private const int MaxQueuedLines = 4;
    private const float StingCooldown = 0.25f; // Several medals from one kill play the sound once

    private static MedalHud _instance;

    // The game destroys stray root objects (it's why SPT hides BepInEx's own manager), so this is hidden the same way
    // and rebuilt if it goes anyway
    internal static MedalHud Instance
    {
        get
        {
            if (_instance == null)
            {
                var host = new GameObject("KillionaireHud") { hideFlags = HideFlags.HideAndDontSave };
                DontDestroyOnLoad(host);
                _instance = host.AddComponent<MedalHud>();
            }
            return _instance;
        }
    }

    private readonly List<Shown> _badges = new();
    private readonly List<Shown> _texts = new();
    private readonly List<Medal> _lines = new();
    private RectTransform _root;
    private AudioSource _voice;
    private AudioSource _sfx;
    private float _lastStingAt = float.NegativeInfinity;
    private float _nextLineAt;
    private TMP_FontAsset _font;
    private bool _fontSearched;

    private class Shown
    {
        internal RectTransform Rect;
        internal Graphic Graphic;
        internal float Born;
        internal float X = float.NaN;
        internal float Y = float.NaN;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            Plugin.Log.LogWarning("Medal HUD was destroyed by the game, it will be rebuilt on the next medal");
        }
    }

    private void Awake()
    {
        Plugin.Log.LogInfo("Medal HUD created");
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000; // Above the game's HUD and its end-of-raid fade
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        _root = new GameObject("Medals", typeof(RectTransform)).GetComponent<RectTransform>();
        _root.SetParent(transform, false);
        _root.pivot = new Vector2(0.5f, 0.5f);
        _root.sizeDelta = Vector2.zero;

        _voice = gameObject.AddComponent<AudioSource>();
        _voice.playOnAwake = false;
        _voice.spatialBlend = 0f;
        _voice.priority = 0;
        _voice.ignoreListenerPause = true;

        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.spatialBlend = 0f;
        _sfx.priority = 0;
        _sfx.ignoreListenerPause = true;
    }

    internal void Award(Medal medal)
    {
        if (!Plugin.Enabled.Value)
        {
            return;
        }
        Plugin.Log.LogInfo($"Medal: {medal.Name}");
        if (ShowBadge(medal))
        {
            ShowText(medal);
        }
        if (medal.Badge != null)
        {
            PlaySting(); // Voice-only callouts (time remaining, suicide, game over) aren't medals, so no medal sound
        }
        Announce(medal);
    }

    private void PlaySting()
    {
        if (!Plugin.SfxEnabled.Value || Time.unscaledTime - _lastStingAt < StingCooldown)
        {
            return;
        }
        AudioClip clip = MedalLibrary.Sting();
        if (clip == null)
        {
            return;
        }
        _lastStingAt = Time.unscaledTime;
        _sfx.PlayOneShot(clip, Plugin.SfxVolume.Value);
    }

    private bool ShowBadge(Medal medal)
    {
        Texture2D texture = MedalLibrary.Badge(medal.Badge);
        if (texture == null)
        {
            return false;
        }

        var rect = NewChild(medal.Name);
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        Add(_badges, new Shown { Rect = rect, Graphic = image, Born = Time.unscaledTime }, MaxShown);
        return true;
    }

    private void ShowText(Medal medal)
    {
        if (!Plugin.TextEnabled.Value || FindFont() == null)
        {
            return;
        }

        var rect = NewChild(medal.Name + " text");
        rect.sizeDelta = new Vector2(1600f, Plugin.TextSize.Value * 1.5f);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = _font;
        text.text = medal.Name + "!";
        text.fontSize = Plugin.TextSize.Value;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.color = Color.white;
        // Newest line goes on top, just under the badges
        _texts.Insert(0, new Shown { Rect = rect, Graphic = text, Born = Time.unscaledTime });
        Trim(_texts, MaxTextLines, fromEnd: true);
    }

    private RectTransform NewChild(string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(_root, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        return rect;
    }

    private static void Add(List<Shown> list, Shown shown, int max)
    {
        list.Add(shown);
        Trim(list, max, fromEnd: false);
    }

    // Too many on screen: send the oldest still holding straight into its fade
    private static void Trim(List<Shown> list, int max, bool fromEnd)
    {
        float hold = Plugin.DisplaySeconds.Value;
        int holding = 0;
        for (int n = 0; n < list.Count; n++)
        {
            Shown shown = list[fromEnd ? n : list.Count - 1 - n];
            if (Time.unscaledTime - shown.Born < PopSeconds + hold && ++holding > max)
            {
                shown.Born = Time.unscaledTime - PopSeconds - hold;
            }
        }
    }

    // The game's own font if it can be found, so the text looks like part of the HUD
    private TMP_FontAsset FindFont()
    {
        if (_font != null || _fontSearched)
        {
            return _font;
        }
        _fontSearched = true;

        TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        _font = fonts.Where(font => font.name.IndexOf("bender", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(font => font.name.IndexOf("bold", StringComparison.OrdinalIgnoreCase) >= 0)
                    .FirstOrDefault()
                ?? DefaultFont()
                ?? fonts.FirstOrDefault();

        if (_font == null)
        {
            Plugin.Log.LogWarning("No font found for the medal text, only badges will show");
        }
        else
        {
            Plugin.Log.LogInfo($"Medal text font: {_font.name} (available: {string.Join(", ", fonts.Select(font => font.name).Distinct())})");
        }
        return _font;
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

    private void Announce(Medal medal)
    {
        if (medal.Voice == null || !Plugin.VoiceEnabled.Value)
        {
            return;
        }
        if (medal.Group != VoiceGroup.None)
        {
            int pending = _lines.FindIndex(line => line.Group == medal.Group);
            if (pending >= 0)
            {
                _lines[pending] = medal;
                return;
            }
        }
        if (_lines.Count >= MaxQueuedLines)
        {
            _lines.RemoveAt(0);
        }
        _lines.Add(medal);
    }

    private void Update()
    {
        _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 1f - Plugin.VerticalPosition.Value / 100f);
        _root.anchoredPosition = new Vector2(Plugin.HorizontalOffset.Value, 0f);
        float size = Plugin.BadgeSize.Value;
        float sharpness = 1f - Mathf.Exp(-SlideSharpness * Time.unscaledDeltaTime);

        Expire(_badges);
        for (int i = 0; i < _badges.Count; i++)
        {
            Shown badge = _badges[i];
            float x = (i - (_badges.Count - 1) * 0.5f) * size * BadgeSpacing;
            badge.X = float.IsNaN(badge.X) ? x : Mathf.Lerp(badge.X, x, sharpness);
            LayoutBadge(badge, size);
        }

        Expire(_texts);
        float lineHeight = Plugin.TextSize.Value * LineSpacing;
        float top = -size * (0.5f + TextGap) - lineHeight * 0.5f;
        for (int i = 0; i < _texts.Count; i++)
        {
            Shown text = _texts[i];
            float y = top - i * lineHeight;
            text.Y = float.IsNaN(text.Y) ? y : Mathf.Lerp(text.Y, y, sharpness);
            LayoutText(text);
        }

        UpdateVoice();
    }

    private static void Expire(List<Shown> list)
    {
        float lifetime = PopSeconds + Plugin.DisplaySeconds.Value + FadeSeconds;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (Time.unscaledTime - list[i].Born > lifetime)
            {
                Destroy(list[i].Rect.gameObject);
                list.RemoveAt(i);
            }
        }
    }

    private static void LayoutBadge(Shown badge, float size)
    {
        float age = Time.unscaledTime - badge.Born;
        float scale = 1f;
        float alpha = FadeAlpha(age);
        if (age < PopSeconds)
        {
            float t = age / PopSeconds;
            scale = Mathf.Lerp(PopScale, 1f, 1f - (1f - t) * (1f - t));
            alpha = t;
        }

        badge.Rect.sizeDelta = new Vector2(size, size);
        badge.Rect.anchoredPosition = new Vector2(badge.X, 0f);
        badge.Rect.localScale = new Vector3(scale, scale, 1f);
        badge.Graphic.color = new Color(1f, 1f, 1f, alpha);
    }

    private static void LayoutText(Shown text)
    {
        float age = Time.unscaledTime - text.Born;
        float scale;
        float alpha = FadeAlpha(age);
        Vector2 shake = Vector2.zero;

        if (age < SlamSeconds)
        {
            float t = age / SlamSeconds;
            scale = Mathf.Lerp(SlamFromScale, SlamUndershoot, t * t); // Accelerating, so it hits rather than drifts
            alpha = Mathf.Clamp01(t * 2.5f);
        }
        else if (age < SlamSeconds + SettleSeconds)
        {
            scale = Mathf.Lerp(SlamUndershoot, 1f, (age - SlamSeconds) / SettleSeconds);
        }
        else
        {
            float hold = Plugin.DisplaySeconds.Value;
            float fading = Mathf.Clamp01((age - PopSeconds - hold) / FadeSeconds);
            scale = 1f + fading * FadeSwell;
        }

        float shakeAge = age - SlamSeconds;
        if (shakeAge >= 0f && shakeAge < ShakeSeconds)
        {
            shake = UnityEngine.Random.insideUnitCircle * ShakePixels * (1f - shakeAge / ShakeSeconds);
        }

        text.Rect.anchoredPosition = new Vector2(0f, text.Y) + shake;
        text.Rect.localScale = new Vector3(scale, scale, 1f);
        Color color = text.Graphic.color;
        color.a = alpha;
        text.Graphic.color = color;
    }

    private static float FadeAlpha(float age)
    {
        float hold = Plugin.DisplaySeconds.Value;
        return 1f - Mathf.Clamp01((age - PopSeconds - hold) / FadeSeconds);
    }

    private void UpdateVoice()
    {
        _voice.volume = Plugin.VoiceVolume.Value;
        if (_voice.isPlaying || _lines.Count == 0 || Time.unscaledTime < _nextLineAt)
        {
            return;
        }

        Medal medal = _lines[0];
        _lines.RemoveAt(0);
        AudioClip clip = MedalLibrary.Voice(medal.Voice);
        if (clip == null)
        {
            return;
        }
        _voice.clip = clip;
        _voice.Play();
        _nextLineAt = Time.unscaledTime + clip.length + GapBetweenLines;
    }
}
