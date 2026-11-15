// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.InputSystem;
using EFT.UI;
using EFT.UI.SessionEnd;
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

// The kill list's NEXT: the after-action report goes in between when the raid earned medals. Runs after any other
// mod's step here, and when one of them has already taken this NEXT, the report waits for a later one, so it comes
// after however many screens other mods put first
public class AfterActionReportPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(SessionResultShowOperation), nameof(SessionResultShowOperation.ProceedFromKillList));
    }

    [PatchPrefix]
    [HarmonyPriority(Priority.Last)]
    public static bool Prefix(SessionResultShowOperation __instance, bool __runOriginal)
    {
        if (!__runOriginal)
        {
            AfterActionReport.Deferred();
            return false;
        }
        return !AfterActionReport.Intercept(__instance);
    }
}

// Coming back to the kill list, from the statistics or the exit screen, shows the list rather than the report
public class KillListShowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(SessionResultKillList), nameof(SessionResultKillList.Show), new[] { typeof(SessionResultKillList.KillListScreenController) });
    }

    [PatchPostfix]
    public static void Postfix()
    {
        AfterActionReport.Hide();
    }
}

// Escape on the report goes back to the kill list, as its BACK button does, rather than leaving the kill list
public class KillListEscapePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(SessionResultKillList), nameof(SessionResultKillList.TranslateCommand));
    }

    [PatchPrefix]
    public static bool Prefix(ECommand command, ref InputNode.ETranslateResult __result)
    {
        if (!AfterActionReport.Showing || !command.IsCommand(ECommand.Escape))
        {
            return true;
        }
        Singleton<GUISounds>.Instance?.PlayUISound(EUISoundType.MenuEscape);
        AfterActionReport.Hide();
        __result = InputNode.ETranslateResult.BlockAll;
        return false;
    }
}

// The character screen builds its tabs here each time it opens; the MEDALS tab joins them
public class CharacterScreenShowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.FirstMethod(typeof(InventoryScreen), method => method.Name == nameof(InventoryScreen.Show) && method.GetParameters().Length == 10);
    }

    [PatchPostfix]
    public static void Postfix(InventoryScreen __instance, IEftSession session)
    {
        try
        {
            // The screen's controller is a protected field; in a raid it says so
            var controller = Traverse.Create(__instance).Field("ScreenController").GetValue<InventoryScreen.InventoryScreenController>();
            if (controller == null)
            {
                Plugin.Log.LogWarning("Could not tell whether the character screen is in a raid, assuming not");
            }
            CareerTab.Attach(__instance, session, controller?.InRaid ?? false);
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogError($"Could not add the MEDALS tab: {e}");
        }
    }
}

public class CharacterScreenClosePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(InventoryScreen.InventoryScreenController), nameof(InventoryScreen.InventoryScreenController.CloseAction));
    }

    [PatchPrefix]
    public static void Prefix(InventoryScreen.InventoryScreenController __instance)
    {
        try
        {
            CareerTab.BeforeClose(__instance.Screen);
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogError($"Could not take the MEDALS tab out before closing: {e}");
        }
    }
}

// The kill list's BACK, which on the report goes back to the list rather than leaving it. The handler is the game's own
// click lambda, named by SPT's remap
public class KillListBackPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        MethodBase method = AccessTools.Method(typeof(SessionResultKillList), "CG_Awake1");
        if (method == null)
        {
            Plugin.Log.LogWarning("The kill list's BACK handler wasn't found, so BACK on the after-action report goes to the previous screen");
        }
        return method;
    }

    [PatchPrefix]
    public static bool Prefix()
    {
        if (!AfterActionReport.Showing)
        {
            return true;
        }
        AfterActionReport.Hide();
        return false;
    }
}
