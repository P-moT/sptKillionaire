// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System.Collections.Generic;
using System.Linq;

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

// Which announcer reads the medals. An Unreal line is named after the Halo one with unreal_ in front
internal enum VoicePack
{
    Halo,
    Unreal,
}

internal sealed class Medal
{
    internal readonly string Name;
    internal readonly string Badge; // File name in badges\ without extension, or null for a voice-only callout
    internal readonly string Voice; // File name in voice\ without extension, or null for a silent medal
    internal readonly VoiceGroup Group;
    private readonly string _description; // {window} stands for the multi-kill window setting
    private readonly string _unrealVoice; // Only where the Unreal line isn't simply unreal_ plus the Halo name

    internal Medal(string name, string badge, string voice, VoiceGroup group = VoiceGroup.None, string description = null, string unrealVoice = null)
    {
        Name = name;
        Badge = badge;
        Voice = voice;
        Group = group;
        _description = description;
        _unrealVoice = unrealVoice;
    }

    // The line this medal has in a pack. Null for a silent medal, which stays silent in every pack
    internal string VoiceIn(VoicePack pack)
    {
        if (Voice == null || pack == VoicePack.Halo)
        {
            return Voice;
        }
        return _unrealVoice ?? "unreal_" + Voice;
    }

    internal string Description => _description?.Replace("{window}", Plugin.MultiKillWindow.Value.ToString("0.#"));
}

internal static class Medals
{
    // Kills each within the multi-kill window of the one before. The Unreal pack has seven of these, so its Killionaire
    // line covers Killtastrophe and Killpocalypse too
    internal static readonly Medal[] MultiKills =
    {
        new("Double Kill", "Double_Kill", "double_kill", VoiceGroup.MultiKill, "2 kills, each within {window} s of the last"),
        new("Triple Kill", "Triple_Kill", "triple_kill", VoiceGroup.MultiKill, "3 kills, each within {window} s of the last"),
        new("Overkill", "Overkill", "overkill", VoiceGroup.MultiKill, "4 kills, each within {window} s of the last"),
        new("Killtacular", "Killtacular", "killtacular", VoiceGroup.MultiKill, "5 kills, each within {window} s of the last"),
        new("Killtrocity", "Killtrocity", "killtrocity", VoiceGroup.MultiKill, "6 kills, each within {window} s of the last"),
        new("Killimanjaro", "Killimanjaro", "killimanjaro", VoiceGroup.MultiKill, "7 kills, each within {window} s of the last"),
        new("Killtastrophe", "Killtastrophe", "killtastrophe", VoiceGroup.MultiKill, "8 kills, each within {window} s of the last", "unreal_killionaire"),
        new("Killpocalypse", "Killpocalypse", "killpocalypse", VoiceGroup.MultiKill, "9 kills, each within {window} s of the last", "unreal_killionaire"),
        new("Killionaire", "Killionaire", "killionaire", VoiceGroup.MultiKill, "10 or more kills, each within {window} s of the last"),
    };

    // Kills this raid, awarded at 5, 10, 15...
    internal static readonly Medal[] Sprees =
    {
        new("Killing Spree", "Killing_Spree", "killing_spree", VoiceGroup.Spree, "5 kills in one raid"),
        new("Killing Frenzy", "Killing_Frenzy", "killing_frenzy", VoiceGroup.Spree, "10 kills in one raid"),
        new("Running Riot", "Running_Riot", "running_riot", VoiceGroup.Spree, "15 kills in one raid"),
        new("Rampage", "Rampage", "rampage", VoiceGroup.Spree, "20 kills in one raid"),
        new("Untouchable", "Untouchable", "untouchable", VoiceGroup.Spree, "25 kills in one raid"),
        new("Invincible", "Invincible", "invincible", VoiceGroup.Spree, "30 kills in one raid"),
    };

    // Kills this raid with one kind of weapon, awarded at 5 and 10
    internal static readonly Medal[] SniperSprees =
    {
        new("Sniper Spree", "Sniper_Spree", "sniper_spree", VoiceGroup.WeaponSpree, "5 sniper or marksman rifle kills in one raid"),
        new("Sharpshooter", "Sharpshooter", "sharpshooter", VoiceGroup.WeaponSpree, "10 sniper or marksman rifle kills in one raid"),
    };

    internal static readonly Medal[] ShotgunSprees =
    {
        new("Shotgun Spree", "Shotgun_Spree", "shotgun_spree", VoiceGroup.WeaponSpree, "5 shotgun kills in one raid"),
        new("Open Season", "Open_Season", "open_season", VoiceGroup.WeaponSpree, "10 shotgun kills in one raid"),
    };

    internal static readonly Medal[] MeleeSprees =
    {
        new("Sword Spree", "Sword_Spree", "sword_spree", VoiceGroup.WeaponSpree, "5 melee kills in one raid"),
        new("Slice 'n Dice", "Slice_n_Dice", "slice_n_dice", VoiceGroup.WeaponSpree, "10 melee kills in one raid"),
    };

    internal static readonly Medal[] ZombieSprees =
    {
        new("Zombie Killing Spree", "Zombie_Killing_Spree", "zombie_killing_spree", VoiceGroup.WeaponSpree, "5 infected killed in one raid"),
        new("Hell's Janitor", "Hells_Janitor", "hells_janitor", VoiceGroup.WeaponSpree, "10 infected killed in one raid"),
    };

    // Single-kill medals, silent as in Halo 3
    internal static readonly Medal SniperKill = new("Sniper Kill", "Sniper_Kill", null, description: "A sniper or marksman rifle kill from 100 m or more");
    internal static readonly Medal BeatDown = new("Beat Down", "Beat_Down", null, description: "A melee kill from the front");
    internal static readonly Medal Assassin = new("Assassin", "Assassin", null, description: "A melee kill from behind");
    internal static readonly Medal Incineration = new("Incineration", "Incineration", null, description: "A kill by fire");

    // Who was killed
    internal static readonly Medal KilledVip = new("Killed VIP", "Killed_VIP", "vip_killed", description: "Killing a boss, the Goons included");
    internal static readonly Medal KilledJuggernaut = new("Killed Juggernaut", "Killed_Juggernaut", null, description: "Killing Killa or Tagilla");
    internal static readonly Medal Killjoy = new("Killjoy", "Killjoy", "killjoy", description: "Killing someone who had already made 3 or more kills this raid");
    internal static readonly Medal Extermination = new("Extermination", "Extermination", "extermination",
        description: "Wiping out a PMC squad of 3 or more that spawned together, killing every one yourself");

    // Raid events
    internal static readonly Medal Perfection = new("Perfection", "Perfection", "perfection", VoiceGroup.Raid,
        "Extracting with 15 or more kills without losing any HP all raid");
    internal static readonly Medal FifteenMinutes = new("Fifteen minutes remaining", null, "fifteen_mins_remaining", VoiceGroup.Raid);
    internal static readonly Medal FiveMinutes = new("Five minutes remaining", null, "five_mins_remaining", VoiceGroup.Raid);
    internal static readonly Medal Suicide = new("Suicide", null, "suicide");
    internal static readonly Medal GameOver = new("Game Over", null, "game_over");

    // Every medal that can be earned, grouped and ordered for the report and the career page. Declared last: static
    // fields are initialised in the order they're written
    internal static readonly (string Title, Medal[] Medals)[] Case =
    {
        ("Multi-kills", MultiKills),
        ("Sprees", Sprees.Concat(ZombieSprees).ToArray()),
        ("Weapon sprees", SniperSprees.Concat(ShotgunSprees).Concat(MeleeSprees).ToArray()),
        ("Style", new[] { SniperKill, BeatDown, Assassin, Incineration }),
        ("Targets", new[] { KilledVip, KilledJuggernaut, Killjoy, Extermination }),
        ("Raid", new[] { Perfection }),
    };

    internal static readonly Medal[] All = Case.SelectMany(group => group.Medals).ToArray();

    private static readonly Dictionary<string, Medal> ByBadgeName = All.ToDictionary(medal => medal.Badge);

    // Lifetime stats and the raid log store medals by badge name
    internal static Medal ByBadge(string badge)
    {
        return badge != null && ByBadgeName.TryGetValue(badge, out Medal medal) ? medal : null;
    }

    // The multi-kill medal for a chain of this many kills, or null below a Double Kill
    internal static Medal ForChain(int chain)
    {
        return chain < 2 ? null : MultiKills[System.Math.Min(chain - 2, MultiKills.Length - 1)];
    }
}
