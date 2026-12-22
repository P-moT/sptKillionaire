// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using KeyboardShortcut = BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut;

namespace Killionaire;

[BepInPlugin("com.pmot.killionaire", "Killionaire", "1.0.0")]
[BepInDependency("com.sptushonka.core", "5.0.0")]
public class Plugin : BasePlugin
{
    internal static PluginRunner Runner;
    internal static new ManualLogSource Log;
    internal static string BadgeFolder;
    internal static string VoiceFolder;
    internal static string SfxFolder;

    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<float> MultiKillWindow;
    internal static ConfigEntry<float> BadgeSize;
    internal static ConfigEntry<float> DisplaySeconds;
    internal static ConfigEntry<float> VerticalPosition;
    internal static ConfigEntry<float> HorizontalOffset;
    internal static ConfigEntry<bool> TextEnabled;
    internal static ConfigEntry<float> TextSize;
    internal static ConfigEntry<bool> VoiceEnabled;
    internal static ConfigEntry<float> VoiceVolume;
    internal static ConfigEntry<VoicePack> AnnouncerPack;
    internal static ConfigEntry<bool> SfxEnabled;
    internal static ConfigEntry<float> SfxVolume;
    internal static ConfigEntry<KeyboardShortcut> PreviewKey;
    internal static ConfigEntry<bool> ReportEnabled;
    internal static ConfigEntry<bool> CareerTabEnabled;
    internal static ConfigEntry<bool> LogUiLayout;

    public override void Load()
    {
        Log = base.Log;
        string folder = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
        BadgeFolder = Path.Combine(folder, "badges");
        VoiceFolder = Path.Combine(folder, "voice");
        SfxFolder = Path.Combine(folder, "sfx");

        Enabled = Config.Bind("1. General", "Enabled", true, "Show medals and play the announcer. Applies immediately");
        MultiKillWindow = Config.Bind("1. General", "MultiKillWindow", 8f,
            new ConfigDescription("Seconds allowed between kills for them to chain into a multi-kill", new AcceptableValueRange<float>(2f, 20f)));
        BadgeSize = Config.Bind("2. Badges", "Size", 96f,
            new ConfigDescription("Size of each medal on screen, in pixels at 1080p. Applies immediately", new AcceptableValueRange<float>(32f, 256f)));
        DisplaySeconds = Config.Bind("2. Badges", "DisplaySeconds", 3f,
            new ConfigDescription("How long each medal stays before fading. Applies immediately", new AcceptableValueRange<float>(1f, 10f)));
        VerticalPosition = Config.Bind("2. Badges", "VerticalPosition", 20f,
            new ConfigDescription("Height of the medal row, as a percentage of the screen down from the top. Applies immediately", new AcceptableValueRange<float>(0f, 100f)));
        HorizontalOffset = Config.Bind("2. Badges", "HorizontalOffset", 0f,
            new ConfigDescription("Moves the medal row left (negative) or right (positive) of centre, in pixels at 1080p. Applies immediately", new AcceptableValueRange<float>(-900f, 900f)));
        TextEnabled = Config.Bind("3. Text", "Enabled", true, "Show each medal's name under the badges. Applies to the next medal");
        TextSize = Config.Bind("3. Text", "Size", 40f,
            new ConfigDescription("Size of the medal names, in pixels at 1080p. Applies to the next medal", new AcceptableValueRange<float>(16f, 120f)));
        VoiceEnabled = Config.Bind("4. Announcer", "Enabled", true, "Read medals out loud. Applies immediately");
        VoiceVolume = Config.Bind("4. Announcer", "Volume", 0.5f,
            new ConfigDescription("Announcer volume. Applies immediately", new AcceptableValueRange<float>(0f, 1f)));
        AnnouncerPack = Config.Bind("4. Announcer", "VoicePack", VoicePack.Halo,
            "Which announcer reads the medals. Medals the Unreal pack has no line for are silent with it. Applies immediately");
        SfxEnabled = Config.Bind("4. Announcer", "SoundEnabled", true, "Play the medal sound effect with every medal, voiced or not. Applies immediately");
        SfxVolume = Config.Bind("4. Announcer", "SoundVolume", 0.5f,
            new ConfigDescription("Medal sound effect volume. Applies immediately", new AcceptableValueRange<float>(0f, 1f)));
        PreviewKey = Config.Bind("5. Testing", "PreviewKey", KeyboardShortcut.Empty,
            "Shows the next multi-kill medal, for placing the row without killing anything. Voice lines play once a raid has loaded");
        LogUiLayout = Config.Bind("5. Testing", "LogUiLayout", false,
            "Writes the layout of the game screens Killionaire adds to into the BepInEx log, once per session. For lining things up when the game's UI changes");
        ReportEnabled = Config.Bind("6. Career", "AfterActionReport", true,
            "After a raid that earned medals, show them on a screen of their own between the kill list and the statistics. Applies to the next raid");
        CareerTabEnabled = Config.Bind("6. Career", "MedalsTab", true,
            "Add a MEDALS tab below the character screen's Overall tab, with every medal you've earned and a log of past raids. Applies the next time the character screen opens");

        Runner = AddComponent<PluginRunner>();
        Runner.StartCoroutine(MedalLibrary.LoadBadges(BadgeFolder));

        Enable(new KillPatch(), "no medals will be awarded");
        Enable(new RaidStartPatch(), "no medals will be awarded");
        Enable(new RaidEndPatch(), "raids won't be recorded");
        Enable(new AfterActionReportPatch(), "there's no after-action report");
        Enable(new KillListShowPatch(), "the after-action report may stay up when going back to the kill list");
        Enable(new KillListEscapePatch(), "Escape on the after-action report leaves the kill list");
        Enable(new KillListBackPatch(), "BACK on the after-action report goes to the previous screen");
        Enable(new CharacterScreenShowPatch(), "there's no MEDALS tab");
        Enable(new CharacterScreenClosePatch(), "the character screen may reopen on the wrong tab");
    }

    // One at a time, so a method a game update moved costs its own feature and not the rest
    private static void Enable(ModulePatch patch, string otherwise)
    {
        try
        {
            patch.Enable();
        }
        catch (Exception e)
        {
            Log.LogError($"{patch.GetType().Name} failed, so {otherwise}: {e}");
        }
    }
}

// The plugin itself isn't a Unity component on BepInEx 6, so its per-frame work and coroutines run here
public class PluginRunner : MonoBehaviour
{
    private int _previewIndex;

    public PluginRunner(IntPtr pointer) : base(pointer)
    {
    }

    private void Update()
    {
        KillTracker.Tick();
        if (Plugin.PreviewKey.Value.IsDown())
        {
            MedalHud.Instance.Award(Medals.MultiKills[_previewIndex]);
            _previewIndex = (_previewIndex + 1) % Medals.MultiKills.Length;
        }
    }
}
