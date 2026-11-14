// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

namespace Killionaire;

// Lines in the same group replace each other while waiting to be spoken, so a fast chain of kills skips straight to the
// newest multi-kill call instead of reading out every step
internal enum VoiceGroup
{
    None,
    MultiKill,
    Spree,
    WeaponSpree,
    Raid,
}

internal sealed class Medal
{
    internal readonly string Name;
    internal readonly string Badge; // File name in badges\ without extension, or null for a voice-only callout
    internal readonly string Voice; // File name in voice\ without extension, or null for a silent medal
    internal readonly VoiceGroup Group;

    internal Medal(string name, string badge, string voice, VoiceGroup group = VoiceGroup.None)
    {
        Name = name;
        Badge = badge;
        Voice = voice;
        Group = group;
    }
}

internal static class Medals
{
    // Kills each within the multi-kill window of the one before
    internal static readonly Medal[] MultiKills =
    {
        new("Double Kill", "Double_Kill", "double_kill", VoiceGroup.MultiKill),
        new("Triple Kill", "Triple_Kill", "triple_kill", VoiceGroup.MultiKill),
        new("Overkill", "Overkill", "overkill", VoiceGroup.MultiKill),
        new("Killtacular", "Killtacular", "killtacular", VoiceGroup.MultiKill),
        new("Killtrocity", "Killtrocity", "killtrocity", VoiceGroup.MultiKill),
        new("Killimanjaro", "Killimanjaro", "killimanjaro", VoiceGroup.MultiKill),
        new("Killtastrophe", "Killtastrophe", "killtastrophe", VoiceGroup.MultiKill),
        new("Killpocalypse", "Killpocalypse", "killpocalypse", VoiceGroup.MultiKill),
        new("Killionaire", "Killionaire", "killionaire", VoiceGroup.MultiKill),
    };

    // Kills this raid, awarded at 5, 10, 15...
    internal static readonly Medal[] Sprees =
    {
        new("Killing Spree", "Killing_Spree", "killing_spree", VoiceGroup.Spree),
        new("Killing Frenzy", "Killing_Frenzy", "killing_frenzy", VoiceGroup.Spree),
        new("Running Riot", "Running_Riot", "running_riot", VoiceGroup.Spree),
        new("Rampage", "Rampage", "rampage", VoiceGroup.Spree),
        new("Untouchable", "Untouchable", "untouchable", VoiceGroup.Spree),
        new("Invincible", "Invincible", "invincible", VoiceGroup.Spree),
    };

    // Kills this raid with one kind of weapon, awarded at 5 and 10
    internal static readonly Medal[] SniperSprees =
    {
        new("Sniper Spree", "Sniper_Spree", "sniper_spree", VoiceGroup.WeaponSpree),
        new("Sharpshooter", "Sharpshooter", "sharpshooter", VoiceGroup.WeaponSpree),
    };

    internal static readonly Medal[] ShotgunSprees =
    {
        new("Shotgun Spree", "Shotgun_Spree", "shotgun_spree", VoiceGroup.WeaponSpree),
        new("Open Season", "Open_Season", "open_season", VoiceGroup.WeaponSpree),
    };

    internal static readonly Medal[] MeleeSprees =
    {
        new("Sword Spree", "Sword_Spree", "sword_spree", VoiceGroup.WeaponSpree),
        new("Slice 'n Dice", "Slice_n_Dice", "slice_n_dice", VoiceGroup.WeaponSpree),
    };

    internal static readonly Medal[] ZombieSprees =
    {
        new("Zombie Killing Spree", "Zombie_Killing_Spree", "zombie_killing_spree", VoiceGroup.WeaponSpree),
        new("Hell's Janitor", "Hells_Janitor", "hells_janitor", VoiceGroup.WeaponSpree),
    };

    // Single-kill medals, silent as in Halo 3
    internal static readonly Medal SniperKill = new("Sniper Kill", "Sniper_Kill", null);
    internal static readonly Medal BeatDown = new("Beat Down", "Beat_Down", null);
    internal static readonly Medal Assassin = new("Assassin", "Assassin", null);
    internal static readonly Medal Incineration = new("Incineration", "Incineration", null);

    // Who was killed
    internal static readonly Medal KilledVip = new("Killed VIP", "Killed_VIP", "vip_killed");
    internal static readonly Medal KilledJuggernaut = new("Killed Juggernaut", "Killed_Juggernaut", null);
    internal static readonly Medal Killjoy = new("Killjoy", "Killjoy", "killjoy");
    internal static readonly Medal Extermination = new("Extermination", "Extermination", "extermination");

    // Raid events
    internal static readonly Medal Perfection = new("Perfection", "Perfection", "perfection", VoiceGroup.Raid);
    internal static readonly Medal FifteenMinutes = new("Fifteen minutes remaining", null, "fifteen_mins_remaining", VoiceGroup.Raid);
    internal static readonly Medal FiveMinutes = new("Five minutes remaining", null, "five_mins_remaining", VoiceGroup.Raid);
    internal static readonly Medal Suicide = new("Suicide", null, "suicide");
    internal static readonly Medal GameOver = new("Game Over", null, "game_over");
}
