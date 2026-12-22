// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.UI;
using EFT.UI.SessionEnd;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Killionaire;

// An extra step in the post-raid screens, between the kill list and the statistics: the medals the raid earned. The game's
// screen manager only knows its own screens, so the report is shown on the kill list screen itself: its list panel and
// subcaption are swapped for copies holding the report, and the screen's own NEXT and BACK carry on to the statistics or
// back to the list. Raids without a medal skip it
internal static class AfterActionReport
{
    private const string Caption = "AFTER-ACTION REPORT";
    private const float Padding = 28f;
    private const float CellWidth = 150f;
    private const float CellHeight = 196f;
    private const float BadgeSize = 104f;
    private const float PopStagger = 0.07f;

    private static ReportView _view;
    private static bool _dumped;
    private static bool _deferLogged;

    internal static bool Showing => _view != null && _view.gameObject.activeSelf;

    // Called as the kill list's NEXT goes to the next screen. True when the report showed instead; NEXT on the report
    // itself carries on
    internal static bool Intercept(SessionResultShowOperation operation)
    {
        if (Showing)
        {
            Hide();
            return false;
        }
        if (!Plugin.ReportEnabled.Value)
        {
            return false;
        }
        RaidReport report = MedalStats.LastReport;
        if (report == null || report.Medals.Count == 0 || report.ProfileId != operation._matchProfileId)
        {
            return false;
        }
        SessionResultKillList screen = MonoBehaviourSingleton<SessionEndUI>.Instance?.SessionResultKillList;
        if (screen == null)
        {
            return false;
        }
        // A mod with a screen of its own before this one hands back from there, with the kill list no longer showing.
        // The report lives on the kill list, so it's skipped rather than left waiting out of sight
        if (!screen.gameObject.activeInHierarchy)
        {
            Plugin.Log.LogInfo("The kill list isn't on screen, so the after-action report is skipped this time");
            return false;
        }

        try
        {
            Show(screen, report);
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"Could not show the after-action report, going straight on: {e}");
            Hide();
            return false;
        }
    }

    // Another mod took the kill list's NEXT first; the report waits its turn
    internal static void Deferred()
    {
        if (!_deferLogged)
        {
            _deferLogged = true;
            Plugin.Log.LogInfo("Another mod showed its own step after the kill list first. The after-action report comes after it");
        }
    }

    // Back to the kill list as it was
    internal static void Hide()
    {
        if (_view != null)
        {
            _view.Restore();
        }
    }

    private static void Show(SessionResultKillList screen, RaidReport report)
    {
        if (!_dumped)
        {
            _dumped = true;
            UiKit.Dump(screen.transform, "kill list screen");
        }

        if (_view == null || _view.Screen != screen)
        {
            if (_view != null)
            {
                UnityEngine.Object.Destroy(_view.gameObject);
            }
            _view = Build(screen);
        }
        _view.Fill(report);
        _view.Swap();
        Singleton<GUISounds>.Instance?.PlayUISound(EUISoundType.MenuInspectorWindowOpen);
    }

    private static ReportView Build(SessionResultKillList screen)
    {
        // The panel holding the list is the screen's child that the victims' container sits in
        Transform listPanel = screen._container;
        while (listPanel != null && listPanel.parent != screen.transform)
        {
            listPanel = listPanel.parent;
        }
        if (listPanel == null)
        {
            throw new InvalidOperationException("the kill list's panel wasn't found");
        }

        // An empty copy of it, so the report sits in the same frame
        GameObject panel = CopyEmpty(listPanel.gameObject, "Killionaire Report");
        panel.transform.SetParent(screen.transform, false);
        panel.transform.SetSiblingIndex(listPanel.GetSiblingIndex() + 1);
        panel.SetActive(false);
        var view = panel.AddComponent<ReportView>();
        view.Screen = screen;
        view.ListPanel = listPanel.gameObject;

        Transform subcaption = screen.transform.Find("Subcaption");
        if (subcaption != null && subcaption.GetComponent<TMP_Text>() != null)
        {
            GameObject caption = CopyText(subcaption.gameObject, Caption);
            caption.transform.SetParent(screen.transform, false);
            caption.transform.SetSiblingIndex(subcaption.GetSiblingIndex() + 1);
            caption.SetActive(false);
            view.Subcaption = subcaption.gameObject;
            view.Caption = caption;
        }
        else
        {
            Plugin.Log.LogWarning("The kill list's subcaption wasn't found, so it keeps its title on the report");
        }
        return view;
    }

    // A copy with nothing inside it and nothing laying it out, made while inactive so nothing on it wakes up first
    private static GameObject CopyEmpty(GameObject original, string name)
    {
        var holder = new GameObject("Killionaire holder");
        holder.SetActive(false);
        try
        {
            GameObject copy = UnityEngine.Object.Instantiate(original, holder.transform, false);
            copy.name = name;
            for (int i = copy.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);
            }
            foreach (Component component in copy.GetComponents<Component>())
            {
                if (component is LayoutGroup || component is ContentSizeFitter || component is LayoutElement)
                {
                    UnityEngine.Object.DestroyImmediate(component);
                }
            }
            copy.transform.SetParent(null, false);
            return copy;
        }
        finally
        {
            UnityEngine.Object.Destroy(holder);
        }
    }

    // A copy of a line of the game's text saying something else, without the localisation that would put it back
    private static GameObject CopyText(GameObject original, string text)
    {
        var holder = new GameObject("Killionaire holder");
        holder.SetActive(false);
        try
        {
            GameObject copy = UnityEngine.Object.Instantiate(original, holder.transform, false);
            copy.name = "Killionaire " + original.name;
            foreach (LocalizedText localized in copy.GetComponentsInChildren<LocalizedText>(true))
            {
                UnityEngine.Object.DestroyImmediate(localized);
            }
            copy.GetComponent<TMP_Text>().text = text;
            copy.transform.SetParent(null, false);
            return copy;
        }
        finally
        {
            UnityEngine.Object.Destroy(holder);
        }
    }

    internal class ReportView : MonoBehaviour
    {
        internal SessionResultKillList Screen;
        internal GameObject ListPanel;
        internal GameObject Subcaption;
        internal GameObject Caption;
        private RectTransform _body;
        private TextMeshProUGUI _detail;

        public ReportView(IntPtr pointer) : base(pointer)
        {
        }

        internal void Swap()
        {
            ListPanel.SetActive(false);
            gameObject.SetActive(true);
            if (Caption != null)
            {
                Subcaption.SetActive(false);
                Caption.SetActive(true);
            }
        }

        internal void Restore()
        {
            if (this == null)
            {
                return;
            }
            gameObject.SetActive(false);
            if (ListPanel != null)
            {
                ListPanel.SetActive(true);
            }
            if (Caption != null)
            {
                Caption.SetActive(false);
                Subcaption.SetActive(true);
            }
        }

        private void OnDestroy()
        {
            if (Caption != null)
            {
                Destroy(Caption);
            }
        }

        internal void Fill(RaidReport report)
        {
            if (_body != null)
            {
                Destroy(_body.gameObject);
            }
            _body = UiKit.Rect("Body", transform).Stretch(Padding, 20f, Padding, 16f);
            AddHeading(report);
            AddStats(report);
            AddMedals(report);
        }

        private void AddHeading(RaidReport report)
        {
            (string result, Color color) = UiKit.Result(report.Status);
            string side = report.Scav ? "Scav" : "PMC";
            string line = $"{UiKit.MapName(report.Location).ToUpperInvariant()}   ·   <color=#{ColorUtility.ToHtmlStringRGB(color)}>{result.ToUpperInvariant()}</color>   ·   "
                          + $"{side.ToUpperInvariant()}   ·   {UiKit.Duration(report.Seconds)}";
            TextMeshProUGUI subtitle = UiKit.Label(_body, line, 20f, UiKit.Dim, TextAlignmentOptions.Center);
            subtitle.rectTransform.Top(0f, 28f);
            subtitle.richText = true;
        }

        private void AddStats(RaidReport report)
        {
            RectTransform strip = UiKit.Rect("Stats", _body).Top(40f, 86f);
            HorizontalLayoutGroup row = strip.Row(12f, TextAnchor.MiddleCenter);
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;

            Medal best = Medals.ForChain(report.BestChain);
            Stat(strip, report.Kills.ToString("N0"), report.NewBestKills ? "Kills  ·  personal best" : "Kills", report.NewBestKills);
            Stat(strip, best?.Name ?? "-", report.NewBestChain ? "Best multi-kill  ·  personal best" : "Best multi-kill", report.NewBestChain);
            int firsts = report.Medals.Count(entry => entry.FirstEver);
            Stat(strip, report.MedalCount.ToString("N0"), firsts > 0 ? $"Medals  ·  {firsts} new" : "Medals", firsts > 0);
            Stat(strip, $"{report.LifetimeKinds} / {Medals.All.Length}", $"Collected over {UiKit.Plural(report.LifetimeRaids, "raid", "raids")}", false);
        }

        private static void Stat(RectTransform strip, string value, string caption, bool highlight)
        {
            RectTransform box = UiKit.Rect("Stat", strip);
            box.Fill(UiKit.Panel);
            if (highlight)
            {
                RectTransform edge = UiKit.Rect("Edge", box);
                edge.anchorMin = Vector2.zero;
                edge.anchorMax = new Vector2(0f, 1f);
                edge.pivot = new Vector2(0f, 0.5f);
                edge.offsetMin = Vector2.zero;
                edge.offsetMax = new Vector2(3f, 0f);
                edge.Fill(UiKit.Accent);
            }
            TextMeshProUGUI number = UiKit.Label(box, value, 32f, highlight ? UiKit.Accent : UiKit.Text, TextAlignmentOptions.Center, bold: true);
            number.rectTransform.Top(10f, 40f, 10f, 10f);
            number.enableAutoSizing = true;
            number.fontSizeMin = 18f;
            number.fontSizeMax = 32f;
            TextMeshProUGUI label = UiKit.Label(box, UiKit.Heading(caption), 14f, highlight ? UiKit.Accent : UiKit.Dim, TextAlignmentOptions.Center);
            label.rectTransform.Top(54f, 22f, 8f, 8f);
        }

        private void AddMedals(RaidReport report)
        {
            TextMeshProUGUI heading = UiKit.Label(_body, UiKit.Heading("Medals earned"), 16f, UiKit.Dim);
            heading.rectTransform.Top(144f, 26f);
            heading.rectTransform.Underline(UiKit.Line);

            RectTransform area = UiKit.Rect("Medals", _body).Stretch(0f, 174f, 0f, 34f);
            RectTransform content = UiKit.Scroll(area, 0f);
            ((VerticalLayoutGroup)content.GetComponent<HorizontalOrVerticalLayoutGroup>()).padding = new RectOffset(0, 0, 12, 12);

            RectTransform gridRect = UiKit.Rect("Grid", content);
            var grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellWidth, CellHeight);
            grid.spacing = new Vector2(16f, 10f);
            grid.childAlignment = TextAnchor.UpperCenter;

            _detail = UiKit.Label(_body, "", 17f, UiKit.Dim, TextAlignmentOptions.Center);
            _detail.rectTransform.anchorMin = Vector2.zero;
            _detail.rectTransform.anchorMax = new Vector2(1f, 0f);
            _detail.rectTransform.pivot = new Vector2(0.5f, 0f);
            _detail.rectTransform.offsetMin = Vector2.zero;
            _detail.rectTransform.offsetMax = new Vector2(0f, 28f);
            _detail.richText = true;

            int index = 0;
            foreach (RaidReport.Entry entry in report.Medals)
            {
                Cell(gridRect, entry, index++);
            }
        }

        private void Cell(RectTransform grid, RaidReport.Entry entry, int index)
        {
            RectTransform cell = UiKit.Rect(entry.Medal.Name, grid);
            cell.Fill(new Color(0f, 0f, 0f, 0f), blocksClicks: true); // Catches the hover
            cell.gameObject.AddComponent<PopIn>().Delay = 0.15f + index * PopStagger;

            Image glow = UiKit.Fill(cell, "Hover", UiKit.Hover);
            glow.rectTransform.Stretch();
            glow.enabled = false;

            Graphic badge = UiKit.Badge(cell, entry.Medal, BadgeSize);
            RectTransform badgeRect = badge.rectTransform;
            badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0.5f, 1f);
            badgeRect.anchoredPosition = new Vector2(0f, -8f);

            if (entry.Count > 1)
            {
                TextMeshProUGUI count = UiKit.Label(cell, $"×{entry.Count}", 24f, UiKit.Text, TextAlignmentOptions.BottomRight, bold: true);
                RectTransform countRect = count.rectTransform;
                countRect.anchorMin = countRect.anchorMax = countRect.pivot = new Vector2(1f, 1f);
                countRect.anchoredPosition = new Vector2(-16f, -84f); // Over the badge's bottom-right corner
                countRect.sizeDelta = new Vector2(70f, 32f);
            }

            TextMeshProUGUI name = UiKit.Label(cell, entry.Medal.Name, 17f, UiKit.Text, TextAlignmentOptions.Top, bold: true);
            name.rectTransform.Top(BadgeSize + 16f, 44f, 4f, 4f);
            name.textWrappingMode = TextWrappingModes.Normal;

            if (entry.FirstEver)
            {
                TextMeshProUGUI first = UiKit.Label(cell, UiKit.Heading("First earned"), 13f, UiKit.Accent, TextAlignmentOptions.Top, bold: true);
                first.rectTransform.Top(BadgeSize + 62f, 20f);
            }

            string detail = $"<color=#{ColorUtility.ToHtmlStringRGB(UiKit.Text)}>{entry.Medal.Name}</color>   {entry.Medal.Description}";
            cell.gameObject.AddComponent<HoverRelay>().Hovered = hovered =>
            {
                glow.enabled = hovered;
                if (_detail != null)
                {
                    _detail.text = hovered ? detail : "";
                }
            };
        }
    }
}
