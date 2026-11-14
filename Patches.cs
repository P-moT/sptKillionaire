// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System.Reflection;
using EFT;
using EFT.Ballistics;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace Killionaire;

// Every death that has a killer, bot-on-bot included, which Killjoy and Extermination need
public class KillPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(Player), nameof(Player.OnBeenKilledByAggressor));
    }

    [PatchPostfix]
    public static void Postfix(Player __instance, IPlayer aggressor, DamageInfo damageInfo, EDamageType lethalDamageType)
    {
        try
        {
            KillTracker.OnKill(__instance, aggressor, damageInfo, lethalDamageType);
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogError($"Kill handling failed: {e}");
        }
    }
}

public class RaidStartPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(GameWorld), nameof(GameWorld.OnGameStarted));
    }

    [PatchPostfix]
    public static void Postfix(GameWorld __instance)
    {
        KillTracker.BeginRaid(__instance);
        _ = MedalHud.Instance; // Built now rather than on the first kill, and after the game's startup cleanup
        Plugin.Instance.StartCoroutine(MedalLibrary.LoadAudio(Plugin.VoiceFolder, Plugin.SfxFolder));
    }
}

// Extract, death, disconnect or transit: the game stops the raid through here for all of them
public class RaidEndPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(LocalGame), nameof(LocalGame.Stop));
    }

    [PatchPrefix]
    public static void Prefix(string profileId, ExitStatus exitStatus)
    {
        if (profileId == Comfort.Common.Singleton<GameWorld>.Instance?.MainPlayer?.ProfileId)
        {
            KillTracker.FinishRaid(exitStatus);
        }
    }
}
