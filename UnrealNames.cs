// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System.Collections.Generic;

namespace Killionaire;

// What the Unreal announcer calls the medals it names differently, shown under the badges in raid while it's the chosen
// pack. Only the in-raid text changes: medals keep their names everywhere else, stats included.
// Kept out of Medals.cs, which the Release build reads for asset names: a quoted "Unstoppable" there would package the
// unused Halo Unstoppable badge and voice line
internal static class UnrealNames
{
    private static readonly Dictionary<Medal, string> Names = new()
    {
        [Medals.ByBadge("Triple_Kill")] = "Multi Kill",
        [Medals.ByBadge("Overkill")] = "Mega Kill",
        [Medals.ByBadge("Killtacular")] = "Ultra Kill",
        [Medals.ByBadge("Killtrocity")] = "Monster Kill",
        [Medals.ByBadge("Killimanjaro")] = "Ludicrous Kill",
        // Unreal's multi-kills stop at its seventh, which covers the three after Killimanjaro
        [Medals.ByBadge("Killtastrophe")] = "Holy Shit",
        [Medals.ByBadge("Killpocalypse")] = "Holy Shit",
        [Medals.ByBadge("Killionaire")] = "Holy Shit",
        // Unreal's sprees go up in the same steps of 5 kills under its own names
        [Medals.ByBadge("Killing_Frenzy")] = "Rampage",
        [Medals.ByBadge("Running_Riot")] = "Dominating",
        [Medals.ByBadge("Rampage")] = "Unstoppable",
        [Medals.ByBadge("Untouchable")] = "Godlike",
        [Medals.ByBadge("Invincible")] = "Wicked Sick",
    };

    // The name to show for a medal with this announcer
    internal static string Shown(Medal medal, VoicePack pack)
    {
        return pack == VoicePack.Unreal && Names.TryGetValue(medal, out string name) ? name : medal.Name;
    }
}
