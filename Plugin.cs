// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace Killionaire;

[BepInPlugin("com.pmot.killionaire", "Killionaire", "0.1.0")]
[BepInDependency("com.SPT.core", "4.1.0")]
public class Plugin : BaseUnityPlugin
{
    internal static Plugin Instance;
    internal static ManualLogSource Log;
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
    internal static ConfigEntry<bool> SfxEnabled;
    internal static ConfigEntry<float> SfxVolume;
    internal static ConfigEntry<KeyboardShortcut> PreviewKey;

    private int _previewIndex;

    private void Awake()
    {
        Instance = this;
        Log = Logger;
        string folder = Path.GetDirectoryName(Info.Location);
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
        VoiceVolume = Config.Bind("4. Announcer", "Volume", 0.8f,
            new ConfigDescription("Announcer volume. Applies immediately", new AcceptableValueRange<float>(0f, 1f)));
        SfxEnabled = Config.Bind("4. Announcer", "SoundEnabled", true, "Play the medal sound effect with every medal, voiced or not. Applies immediately");
        SfxVolume = Config.Bind("4. Announcer", "SoundVolume", 0.6f,
            new ConfigDescription("Medal sound effect volume. Applies immediately", new AcceptableValueRange<float>(0f, 1f)));
        PreviewKey = Config.Bind("5. Testing", "PreviewKey", KeyboardShortcut.Empty,
            "Shows the next multi-kill medal, for placing the row without killing anything. Voice lines play once a raid has loaded");

        StartCoroutine(MedalLibrary.LoadBadges(BadgeFolder));

        new KillPatch().Enable();
        new RaidStartPatch().Enable();
        new RaidEndPatch().Enable();
    }

    private void Update()
    {
        KillTracker.Tick();
        if (PreviewKey.Value.IsDown())
        {
            MedalHud.Instance.Award(Medals.MultiKills[_previewIndex]);
            _previewIndex = (_previewIndex + 1) % Medals.MultiKills.Length;
        }
    }
}
