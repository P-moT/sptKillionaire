// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using EFT;
using EFT.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Killionaire;

// A MEDALS tab in the character screen, second from the left: every medal ever earned, and a log of past raids.
// The tab is a copy of the Achievements tab so it looks and behaves like the game's own. The game keys its tabs by an
// enum this can't extend, so the copy is spliced into the screen's tab group each time the screen opens, and taken back
// out before the game works out which tab to reopen on
internal static class CareerTab
{
    private const string Label = "MEDALS";

    private static readonly AccessTools.FieldRef<InventoryScreen, TabGroup> TabsOf = AccessTools.FieldRefAccess<InventoryScreen, TabGroup>("_tabs");
    private static bool _dumped;

    // After the character screen has built its tab group for this opening
    internal static void Attach(InventoryScreen screen, IEftSession session, bool inRaid)
    {
        CareerTabState state = screen.GetComponent<CareerTabState>();
        state?.Detach();

        // Hidden in raid: the page shows what was saved, which doesn't include the raid being played
        if (!Plugin.CareerTabEnabled.Value || inRaid)
        {
            if (state != null)
            {
                state.Tab.gameObject.SetActive(false);
            }
            return;
        }

        TabGroup group = TabsOf(screen);
        if (group?._tabs == null || session == null)
        {
            return;
        }
        state ??= Create(screen);
        if (state == null)
        {
            return;
        }

        state.Tab.gameObject.SetActive(true);
        state.Tab.Init(new CareerController(state.Page, () => ProfileIds(session)));
        state.Tab.UpdateVisual(false);
        // Right after the leftmost tab, matching where it's drawn: the group stacks its tabs in this order, so each one
        // sits behind the one to its left
        List<Tab> tabs = group._tabs.ToList();
        Tab leftmost = tabs.Where(other => other != null)
            .OrderBy(other => ((RectTransform)other.transform).anchoredPosition.x)
            .FirstOrDefault();
        tabs.Insert(leftmost != null ? tabs.IndexOf(leftmost) + 1 : 0, state.Tab);
        group._tabs = tabs.ToArray();
        state.Tab.OnSelectionChanged += group.SelectionChangedHandler;
        state.Group = group;
    }

    // Before the character screen closes. The game remembers the open tab by its position among its own tabs, which
    // this one would throw off, so it's taken out of the group first; if it was the open tab, the screen reopens on Gear
    internal static void BeforeClose(InventoryScreen screen)
    {
        CareerTabState state = screen != null ? screen.GetComponent<CareerTabState>() : null;
        TabGroup group = state?.Group;
        if (group == null)
        {
            return;
        }
        bool selected = group._selectedTab == state.Tab;
        state.Detach();
        if (selected)
        {
            state.Page.Hide();
            state.Tab.UpdateVisual(false);
            group._selectedTab = group._initialTab;
        }
    }

    private static IEnumerable<string> ProfileIds(IEftSession session)
    {
        try
        {
            if (session.AllProfiles != null)
            {
                return session.AllProfiles.Where(profile => profile != null).Select(profile => profile.Id).ToArray();
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Could not list the player's profiles: {e.Message}");
        }
        return new[] { session.Profile?.Id, session.ProfileOfPet?.Id };
    }

    private static CareerTabState Create(InventoryScreen screen)
    {
        if (screen._tabDictionary == null || !screen._tabDictionary.TryGetValue(EInventoryTab.Achievements, out Tab achievements) || achievements == null
            || screen._achievementsScreen == null)
        {
            Plugin.Log.LogWarning("The character screen has no Achievements tab to copy, so there's no MEDALS tab");
            return null;
        }

        if (!_dumped)
        {
            _dumped = true;
            UiKit.Dump(achievements.transform.parent, "character screen tabs");
        }

        Tab tab = CopyTab(achievements);
        PlaceTab(tab);

        // The page takes the same place as the Achievements page and is drawn right after it
        RectTransform reference = screen._achievementsScreen.RectTransform;
        RectTransform pageRect = UiKit.Rect("Killionaire Career", reference.parent);
        pageRect.anchorMin = reference.anchorMin;
        pageRect.anchorMax = reference.anchorMax;
        pageRect.pivot = reference.pivot;
        pageRect.offsetMin = reference.offsetMin;
        pageRect.offsetMax = reference.offsetMax;
        pageRect.SetSiblingIndex(reference.GetSiblingIndex() + 1);
        var page = pageRect.gameObject.AddComponent<CareerPage>();
        page.Tab = tab;
        pageRect.gameObject.SetActive(false);

        var state = screen.gameObject.AddComponent<CareerTabState>();
        state.Tab = tab;
        state.Achievements = achievements;
        state.Page = page;
        return state;
    }

    // Copied while inactive, so nothing on it wakes up before its text has been changed
    private static Tab CopyTab(Tab original)
    {
        var holder = new GameObject("Killionaire tab holder");
        holder.SetActive(false);
        try
        {
            Tab tab = UnityEngine.Object.Instantiate(original, holder.transform, false);
            tab.name = "Killionaire Medals Tab";
            foreach (LocalizedText localized in tab.GetComponentsInChildren<LocalizedText>(true))
            {
                UnityEngine.Object.DestroyImmediate(localized);
            }
            foreach (TMP_Text text in tab.GetComponentsInChildren<TMP_Text>(true))
            {
                text.text = Label;
            }
            tab.transform.SetParent(original.transform.parent, false);
            tab.transform.SetSiblingIndex(original.transform.GetSiblingIndex() + 1);
            return tab;
        }
        finally
        {
            UnityEngine.Object.Destroy(holder);
        }
    }

    // Second from the left, whatever else is in the row: one step right of the leftmost tab, with every tab right of
    // it, the game's and other mods', moved one step further along. Done once, when the copy is made. Hidden tabs move
    // too: Prestige is switched on and off after this runs
    private static void PlaceTab(Tab tab)
    {
        Transform parent = tab.transform.parent;
        List<RectTransform> others = RowTabs(parent, tab).Select(other => (RectTransform)other.transform).ToList();
        if (others.Count == 0)
        {
            return;
        }
        var rect = (RectTransform)tab.transform;
        RectTransform first = others[0];
        float step = others.Zip(others.Skip(1), (a, b) => b.anchoredPosition.x - a.anchoredPosition.x)
            .Where(gap => gap > 1f)
            .DefaultIfEmpty(first.rect.width)
            .Min();
        foreach (RectTransform other in others.Skip(1))
        {
            other.anchoredPosition += new Vector2(step, 0f);
        }
        rect.anchoredPosition = first.anchoredPosition + new Vector2(step, 0f);
        Plugin.Log.LogInfo($"MEDALS tab placed second of {others.Count + 1}, after {first.name}, {step:0} px along");
    }

    // Every tab in the row apart from this one, left to right
    private static IEnumerable<Tab> RowTabs(Transform parent, Tab except)
    {
        return parent.Cast<Transform>()
            .Select(child => child.GetComponent<Tab>())
            .Where(other => other != null && other != except)
            .OrderBy(other => ((RectTransform)other.transform).anchoredPosition.x);
    }

    private sealed class CareerController : ITabController
    {
        private readonly CareerPage _page;
        private readonly Func<IEnumerable<string>> _profileIds;

        internal CareerController(CareerPage page, Func<IEnumerable<string>> profileIds)
        {
            _page = page;
            _profileIds = profileIds;
        }

        public void Show()
        {
            try
            {
                _page.Show(MedalStats.Career(_profileIds()));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Could not show the career page: {e}");
            }
        }

        public Task<bool> TryHide()
        {
            _page.Hide();
            return Task.FromResult(true);
        }
    }
}

internal class CareerTabState : MonoBehaviour
{
    internal Tab Tab;
    internal Tab Achievements;
    internal CareerPage Page;
    internal TabGroup Group; // The group it's currently spliced into, if any

    internal void Detach()
    {
        if (Group == null)
        {
            return;
        }
        if (Group._tabs != null)
        {
            Group._tabs = Group._tabs.Where(tab => tab != Tab).ToArray();
        }
        if (Tab != null)
        {
            Tab.OnSelectionChanged -= Group.SelectionChangedHandler;
        }
        Group = null;
    }
}

internal class CareerPage : MonoBehaviour
{
    private const float CellWidth = 132f;
    private const float CellHeight = 168f;
    private const float BadgeSize = 92f;
    private const int LogIcons = 9;
    private const int LogRows = 10;

    internal Tab Tab;
    private RectTransform _body;
    private TextMeshProUGUI _detail;
    private string _detailIdle;

    internal void Hide()
    {
        if (this != null)
        {
            gameObject.SetActive(false);
        }
    }

    internal void Show(CareerSummary career)
    {
        gameObject.SetActive(true);
        if (_body != null)
        {
            Destroy(_body.gameObject);
        }
        Canvas.ForceUpdateCanvases();
        (float top, float bottom) = Insets();
        _body = UiKit.Rect("Body", transform).Stretch(40f, top, 40f, bottom);

        RectTransform left = UiKit.Rect("Summary", _body);
        left.anchorMin = Vector2.zero;
        left.anchorMax = new Vector2(0.34f, 1f);
        left.offsetMin = Vector2.zero;
        left.offsetMax = new Vector2(-12f, 0f);

        RectTransform right = UiKit.Rect("Case", _body);
        right.anchorMin = new Vector2(0.34f, 0f);
        right.anchorMax = Vector2.one;
        right.offsetMin = new Vector2(12f, 0f);
        right.offsetMax = Vector2.zero;

        BuildSummary(left, career);
        BuildCase(right, career);
    }

    // Keeps the page clear of the tab row above it when the page's area reaches under the tabs
    private (float Top, float Bottom) Insets()
    {
        var rect = (RectTransform)transform;
        float top = 20f;
        if (Tab != null)
        {
            var corners = new Vector3[4];
            ((RectTransform)Tab.transform).GetWorldCorners(corners);
            float tabBottom = rect.InverseTransformPoint(corners[0]).y;
            float pageTop = rect.rect.yMax;
            if (tabBottom < pageTop)
            {
                top = Mathf.Max(top, pageTop - tabBottom + 20f);
            }
        }
        return (top, 70f);
    }

    private void BuildSummary(RectTransform column, CareerSummary career)
    {
        Bar(column, 0f, "Career", career.FirstRaid.HasValue ? "Since " + Date(career.FirstRaid.Value, withTime: false) : "");

        RectTransform panel = UiKit.Rect("Totals", column).Top(44f, 310f);
        panel.Fill(UiKit.Panel);
        RectTransform rows = UiKit.Rect("Rows", panel).Stretch(18f, 12f, 18f, 12f);
        rows.Column(2f);

        int perfections = career.Medals.TryGetValue(Medals.Perfection.Badge, out int perfect) ? perfect : 0;
        Medal best = Medals.ForChain(career.BestMultiKill);
        Line(rows, "Raids", career.Raids.ToString("N0"));
        Line(rows, "Kills", career.Kills.ToString("N0"));
        Line(rows, "Medals earned", career.MedalCount.ToString("N0"));
        Line(rows, "Medals collected", $"{career.Medals.Keys.Count(badge => Medals.ByBadge(badge) != null)} / {Medals.All.Length}");
        Line(rows, "Most kills in a raid", career.BestRaidKills.ToString("N0"));
        Line(rows, "Best multi-kill", best != null ? $"{best.Name} ({career.BestMultiKill})" : "-");
        Line(rows, "Perfections", perfections.ToString("N0"));

        Bar(column, 366f, "Raid log", career.RaidLog.Count > 0 ? UiKit.Plural(career.RaidLog.Count, "raid", "raids") : "");
        RectTransform logArea = UiKit.Rect("Log", column).Stretch(0f, 410f, 0f, 0f);
        logArea.Fill(UiKit.Panel);
        if (career.RaidLog.Count == 0)
        {
            string empty = career.Raids == 0
                ? "No raids recorded yet.\nMedals you earn will be kept here."
                : "The raid log starts with Killionaire 0.2.\nEarlier raids are counted in the totals above.";
            TextMeshProUGUI note = UiKit.Label(logArea, empty, 17f, UiKit.Dim, TextAlignmentOptions.Center);
            note.rectTransform.Stretch(20f, 20f, 20f, 20f);
            note.enableWordWrapping = true;
            return;
        }

        // Built each time the tab opens, so only the latest are drawn
        RectTransform list = UiKit.Scroll(logArea, 0f);
        foreach (MedalStats.RaidRecord record in career.RaidLog.Take(LogRows))
        {
            LogRow(list, record);
        }
        if (career.RaidLog.Count > LogRows)
        {
            TextMeshProUGUI more = UiKit.Label(list, $"Showing the latest {LogRows} of {career.RaidLog.Count:N0} raids", 15f, UiKit.Faint, TextAlignmentOptions.Center);
            more.Size(height: 40f);
        }
    }

    private void BuildCase(RectTransform column, CareerSummary career)
    {
        int collected = Medals.All.Count(medal => career.Medals.ContainsKey(medal.Badge));
        Bar(column, 0f, "Medal case", $"{collected} / {Medals.All.Length} collected");

        RectTransform area = UiKit.Rect("Medals", column).Stretch(0f, 44f, 0f, 52f);
        area.Fill(UiKit.Panel);
        RectTransform content = UiKit.Scroll(area, 6f);
        ((VerticalLayoutGroup)content.GetComponent<HorizontalOrVerticalLayoutGroup>()).padding = new RectOffset(20, 20, 12, 20);

        foreach ((string title, Medal[] medals) in Medals.Case)
        {
            int earned = medals.Count(medal => career.Medals.ContainsKey(medal.Badge));
            TextMeshProUGUI heading = UiKit.Label(content, $"{UiKit.Heading(title)}  <color=#{ColorUtility.ToHtmlStringRGB(UiKit.Faint)}>{earned}/{medals.Length}</color>",
                16f, UiKit.Dim);
            heading.richText = true;
            heading.Size(height: 34f);
            heading.alignment = TextAlignmentOptions.BottomLeft;
            heading.rectTransform.Underline(UiKit.Line);

            RectTransform gridRect = UiKit.Rect("Grid", content);
            var grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellWidth, CellHeight);
            grid.spacing = new Vector2(10f, 6f);
            grid.padding = new RectOffset(0, 0, 8, 4);
            grid.childAlignment = TextAnchor.UpperLeft;
            foreach (Medal medal in medals)
            {
                career.Medals.TryGetValue(medal.Badge, out int count);
                Cell(gridRect, medal, count);
            }
        }

        RectTransform detailBar = UiKit.Rect("Detail", column);
        detailBar.anchorMin = Vector2.zero;
        detailBar.anchorMax = new Vector2(1f, 0f);
        detailBar.pivot = new Vector2(0.5f, 0f);
        detailBar.offsetMin = Vector2.zero;
        detailBar.offsetMax = new Vector2(0f, 44f);
        detailBar.Fill(UiKit.Header);
        _detailIdle = "Point at a medal to see how it's earned";
        _detail = UiKit.Label(detailBar, _detailIdle, 17f, UiKit.Dim);
        _detail.rectTransform.Stretch(16f, 0f, 16f, 0f);
        _detail.richText = true;
    }

    private void Cell(RectTransform grid, Medal medal, int count)
    {
        bool earned = count > 0;
        RectTransform cell = UiKit.Rect(medal.Name, grid);
        cell.Fill(new Color(0f, 0f, 0f, 0f), blocksClicks: true);
        Image glow = UiKit.Fill(cell, "Hover", UiKit.Hover);
        glow.rectTransform.Stretch();
        glow.enabled = false;

        Graphic badge = UiKit.Badge(cell, medal, BadgeSize, earned);
        RectTransform badgeRect = badge.rectTransform;
        badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0.5f, 1f);
        badgeRect.anchoredPosition = new Vector2(0f, -6f);

        if (earned)
        {
            TextMeshProUGUI tally = UiKit.Label(cell, $"×{count:N0}", 20f, UiKit.Text, TextAlignmentOptions.BottomRight, bold: true);
            RectTransform tallyRect = tally.rectTransform;
            tallyRect.anchorMin = tallyRect.anchorMax = tallyRect.pivot = new Vector2(1f, 1f);
            tallyRect.anchoredPosition = new Vector2(-8f, -74f);
            tallyRect.sizeDelta = new Vector2(70f, 26f);
        }

        TextMeshProUGUI name = UiKit.Label(cell, medal.Name, 15f, earned ? UiKit.Text : UiKit.Faint, TextAlignmentOptions.Top, bold: earned);
        name.rectTransform.Top(BadgeSize + 12f, 44f, 2f, 2f);
        name.enableWordWrapping = true;

        string text = $"<color=#{ColorUtility.ToHtmlStringRGB(UiKit.Text)}>{medal.Name}</color>   {medal.Description}   "
                      + $"<color=#{ColorUtility.ToHtmlStringRGB(earned ? UiKit.Accent : UiKit.Faint)}>{(earned ? "Earned " + Times(count) : "Not earned yet")}</color>";
        cell.gameObject.AddComponent<HoverRelay>().Hovered = hovered =>
        {
            glow.enabled = hovered;
            if (_detail != null)
            {
                _detail.text = hovered ? text : _detailIdle;
            }
        };
    }

    private static void LogRow(RectTransform list, MedalStats.RaidRecord record)
    {
        RectTransform row = UiKit.Rect("Raid", list);
        VerticalLayoutGroup column = row.Column(3f);
        column.padding = new RectOffset(16, 16, 10, 10);
        row.Underline(UiKit.Line);

        (string result, Color color) = UiKit.Result(record.Result);
        RectTransform top = UiKit.Rect("Top", row);
        top.Row(8f);
        TextMeshProUGUI map = UiKit.Label(top, UiKit.Heading(UiKit.MapName(record.Location)), 18f, UiKit.Text, bold: true);
        map.Size(flexibleWidth: 1f, height: 24f);
        TextMeshProUGUI outcome = UiKit.Label(top, UiKit.Heading(result), 15f, color, TextAlignmentOptions.Right, bold: true);
        outcome.Size(180f, 24f);

        string side = record.Side == "scav" ? "Scav" : "PMC";
        string details = $"{Date(record.Time, withTime: true)}   ·   {side}   ·   {UiKit.Duration(record.Seconds)}   ·   {UiKit.Plural(record.Kills, "kill", "kills")}";
        Medal best = Medals.ForChain(record.BestMultiKill);
        if (best != null)
        {
            details += $"   ·   {best.Name}";
        }
        TextMeshProUGUI info = UiKit.Label(row, details, 15f, UiKit.Dim);
        info.Size(height: 20f);

        var earned = Medals.All.Where(medal => record.Medals.TryGetValue(medal.Badge, out int count) && count > 0).ToList();
        if (earned.Count == 0)
        {
            return;
        }
        RectTransform icons = UiKit.Rect("Medals", row);
        icons.Row(4f);
        icons.Size(height: 30f);
        foreach (Medal medal in earned.Take(LogIcons))
        {
            UiKit.Badge(icons, medal, 28f);
        }
        int total = record.Medals.Values.Sum();
        int shown = earned.Take(LogIcons).Sum(medal => record.Medals[medal.Badge]);
        if (total > shown)
        {
            TextMeshProUGUI more = UiKit.Label(icons, $"+{total - shown}", 15f, UiKit.Dim);
            more.Size(40f, 28f);
            more.alignment = TextAlignmentOptions.Left;
        }
    }

    private static void Bar(RectTransform column, float top, string title, string aside)
    {
        RectTransform bar = UiKit.Rect(title, column).Top(top, 38f);
        bar.Fill(UiKit.Header);
        TextMeshProUGUI heading = UiKit.Label(bar, UiKit.Heading(title), 20f, UiKit.Text, bold: true);
        heading.rectTransform.Stretch(14f, 0f, 14f, 0f);
        if (!string.IsNullOrEmpty(aside))
        {
            TextMeshProUGUI side = UiKit.Label(bar, aside, 15f, UiKit.Dim, TextAlignmentOptions.Right);
            side.rectTransform.Stretch(14f, 0f, 14f, 0f);
        }
    }

    private static void Line(RectTransform rows, string label, string value)
    {
        RectTransform line = UiKit.Rect(label, rows);
        line.Size(height: 38f);
        line.Underline(UiKit.Line);
        TextMeshProUGUI name = UiKit.Label(line, label, 17f, UiKit.Dim);
        name.rectTransform.Stretch();
        TextMeshProUGUI number = UiKit.Label(line, value, 19f, UiKit.Text, TextAlignmentOptions.Right, bold: true);
        number.rectTransform.Stretch(160f, 0f, 0f, 0f);
    }

    private static string Times(int count)
    {
        return count == 1 ? "once" : $"{count:N0} times";
    }

    private static string Date(DateTime time, bool withTime)
    {
        DateTime local = (time.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : time).ToLocalTime(); // Saved as UTC
        string format = local.Year == DateTime.Now.Year ? "d MMM" : "d MMM yyyy";
        return local.ToString(withTime ? format + "  HH:mm" : format, CultureInfo.InvariantCulture);
    }
}
