// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Utils;
using UnityEngine;

namespace Killionaire;

// Everything here is per raid: it is reset when a raid starts. Lifetime totals are MedalStats' job
internal static class KillTracker
{
    private const int SpreeStep = 5;
    private const int WeaponSpreeStep = 5;
    private const int ExterminationMinimum = 3; // PMC squad members the player must have killed for a wipe to count
    private const int KilljoyMinimum = 3; // Kills the victim must have made this raid
    private const int PerfectionKills = 15;
    private const float SniperKillDistance = 100f; // Metres from the player to the victim for a Sniper Kill
    private const float BehindDot = -0.3f; // How far behind the victim the killer must be for Assassin
    private const float FifteenMinutes = 15f * 60f;
    private const float FiveMinutes = 5f * 60f;

    private static readonly HashSet<WildSpawnType> Juggernauts = new()
    {
        WildSpawnType.bossKilla,
        WildSpawnType.bossKillaAgro,
        WildSpawnType.bossTagilla,
        WildSpawnType.bossTagillaAgro,
        WildSpawnType.infectedTagilla,
    };

    private static readonly HashSet<string> Counted = new(); // Victims already handled; the game can report a death twice
    private static readonly Dictionary<string, int> KillsByAnyone = new();
    private static readonly Dictionary<BotsGroup, GroupTally> Groups = new();

    private static bool _active;
    private static Player _player;
    private static IHealthController _health;
    private static int _kills;
    private static int _chain;
    private static float _lastKillTime;
    private static int _sniperKills;
    private static int _shotgunKills;
    private static int _meleeKills;
    private static int _zombieKills;
    private static bool _tookDamage;
    private static float _timeLeft;
    private static float _nextTimerCheck;

    private class GroupTally
    {
        internal int Deaths;
        internal int PlayerKills;
    }

    internal static void BeginRaid(GameWorld world)
    {
        EndRaid();
        _player = world.MainPlayer;
        if (_player == null)
        {
            return;
        }

        Counted.Clear();
        KillsByAnyone.Clear();
        Groups.Clear();
        _kills = 0;
        _chain = 0;
        _lastKillTime = float.NegativeInfinity;
        _sniperKills = 0;
        _shotgunKills = 0;
        _meleeKills = 0;
        _zombieKills = 0;
        _tookDamage = false;
        _timeLeft = float.PositiveInfinity;
        _nextTimerCheck = 0f;

        _health = _player.HealthController;
        _health.HealthChangedEvent += OnHealthChanged;
        _player.OnPlayerDead += OnPlayerDead;
        _active = true;
        MedalStats.BeginRaid(_player.ProfileId, _player.Profile.Nickname, world.LocationId, _player.Side == EPlayerSide.Savage, LinkedProfileIds());
        Plugin.Log.LogInfo($"Raid started on {world.LocationId}");
    }

    // The player's PMC and scav profiles, so a medal first earned on one isn't new again on the other
    private static IEnumerable<string> LinkedProfileIds()
    {
        try
        {
            var session = ClientAppUtils.GetMainApp()?.GetClientBackEndSession();
            return session == null ? new string[0] : new[] { session.Profile?.Id, session.ProfileOfPet?.Id };
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogWarning($"Could not look up the player's other profile: {e.Message}");
            return new string[0];
        }
    }

    // ExitStatus is the game's: Survived, Killed, Left, Runner, MissingInAction or Transit
    internal static void FinishRaid(ExitStatus status)
    {
        if (!_active)
        {
            return;
        }
        Plugin.Log.LogInfo($"Raid ended: {status}, {_kills} kill(s), {(_tookDamage ? "took damage" : "no damage taken")}");
        if ((status == ExitStatus.Survived || status == ExitStatus.Runner) && !_tookDamage && _kills >= PerfectionKills)
        {
            Award(Medals.Perfection);
        }
        Award(Medals.GameOver);
        MedalStats.FinishRaid(status);
        EndRaid();
    }

    private static void EndRaid()
    {
        if (_health != null)
        {
            _health.HealthChangedEvent -= OnHealthChanged;
        }
        if (_player != null)
        {
            _player.OnPlayerDead -= OnPlayerDead;
        }
        _health = null;
        _player = null;
        _active = false;
        Groups.Clear();
    }

    // Any HP lost counts, whatever the cause, and healing it back doesn't undo it
    private static void OnHealthChanged(EBodyPart bodyPart, float diff, DamageInfo damageInfo)
    {
        if (diff < 0f && !_tookDamage)
        {
            _tookDamage = true;
            Plugin.Log.LogInfo($"First damage taken this raid: {-diff:F1} to {bodyPart} from {damageInfo?.DamageType}. No Perfection this raid");
        }
    }

    private static void OnPlayerDead(Player player, IPlayer lastAggressor, DamageInfo damageInfo, EBodyPart part)
    {
        bool ownFault = player.LastDamageType == EDamageType.Fall
            || (lastAggressor != null && lastAggressor.ProfileId == player.ProfileId);
        if (ownFault)
        {
            Award(Medals.Suicide);
        }
    }

    internal static void OnKill(Player victim, IPlayer aggressor, DamageInfo damageInfo, EDamageType lethalDamageType)
    {
        if (!_active || victim == null || aggressor == null || _player == null || aggressor.ProfileId == victim.ProfileId)
        {
            return;
        }
        if (!Counted.Add(victim.ProfileId))
        {
            return;
        }

        KillsByAnyone.TryGetValue(victim.ProfileId, out int victimKills);
        KillsByAnyone.TryGetValue(aggressor.ProfileId, out int aggressorKills);
        KillsByAnyone[aggressor.ProfileId] = aggressorKills + 1;

        bool byPlayer = aggressor.ProfileId == _player.ProfileId;
        GroupTally squad = TallySquad(victim, byPlayer);
        if (!byPlayer)
        {
            return;
        }

        WildSpawnType role = victim.Profile.Info.Settings.Role;
        _kills++;

        // Multi-kill: each kill restarts the window
        float now = Time.time;
        float gap = now - _lastKillTime;
        _chain = gap <= Plugin.MultiKillWindow.Value ? _chain + 1 : 1;
        _lastKillTime = now;
        MedalStats.Kill(_chain);
        string since = float.IsInfinity(gap) ? "first kill" : $"{gap:F1}s after the last, chain {_chain}";
        float distance = Vector3.Distance(_player.Position, victim.Position);
        Plugin.Log.LogInfo($"Kill #{_kills}: {role} {victim.Profile.Nickname}, {lethalDamageType}, weapon class {(damageInfo?.Weapon as Weapon)?.WeapClass ?? "none"}, {distance:F0} m, {since}");
        if (_chain >= 2)
        {
            Award(Medals.MultiKills[Mathf.Min(_chain - 2, Medals.MultiKills.Length - 1)]);
        }

        // Spree
        if (_kills % SpreeStep == 0 && _kills / SpreeStep <= Medals.Sprees.Length)
        {
            Award(Medals.Sprees[_kills / SpreeStep - 1]);
        }

        // How it was done
        string weaponClass = (damageInfo?.Weapon as Weapon)?.WeapClass;
        if (lethalDamageType == EDamageType.Melee)
        {
            Award(IsBehind(victim) ? Medals.Assassin : Medals.BeatDown);
            WeaponSpree(ref _meleeKills, Medals.MeleeSprees);
        }
        else if (lethalDamageType == EDamageType.Flame)
        {
            Award(Medals.Incineration); // Burning to death; the game reports no weapon for it
        }
        else if (weaponClass == "sniperRifle" || weaponClass == "marksmanRifle")
        {
            if (distance >= SniperKillDistance)
            {
                Award(Medals.SniperKill);
            }
            WeaponSpree(ref _sniperKills, Medals.SniperSprees);
        }
        else if (weaponClass == "shotgun")
        {
            WeaponSpree(ref _shotgunKills, Medals.ShotgunSprees);
        }

        // Who it was
        if (role.IsInfected())
        {
            WeaponSpree(ref _zombieKills, Medals.ZombieSprees);
        }
        if (IsVip(role))
        {
            Award(Medals.KilledVip);
        }
        if (Juggernauts.Contains(role))
        {
            Award(Medals.KilledJuggernaut);
        }
        if (victimKills >= KilljoyMinimum)
        {
            Award(Medals.Killjoy);
        }
        // A whole PMC squad, every member killed by the player and none left alive
        if (squad != null && squad.PlayerKills >= ExterminationMinimum && squad.PlayerKills == squad.Deaths && !AnyAlive(victim, other => other.AIData?.BotOwner?.BotsGroup == victim.AIData?.BotOwner?.BotsGroup))
        {
            Award(Medals.Extermination);
        }
    }

    // Called every frame by the HUD
    internal static void Tick()
    {
        if (!_active || Time.time < _nextTimerCheck || !Singleton<AbstractGame>.Instantiated)
        {
            return;
        }
        _nextTimerCheck = Time.time + 1f;

        GameTimer timer = Singleton<AbstractGame>.Instance.GameTimer;
        if (timer == null || !timer.Started())
        {
            return;
        }
        float left = timer.EscapeTimeSeconds();
        // Only on crossing, so loading into a raid with less than 15 minutes on the clock says nothing
        if (_timeLeft > FifteenMinutes && left <= FifteenMinutes && left > FiveMinutes)
        {
            Award(Medals.FifteenMinutes);
        }
        if (_timeLeft > FiveMinutes && left <= FiveMinutes && left > 0f)
        {
            Award(Medals.FiveMinutes);
        }
        _timeLeft = left;
    }

    // Only PMCs that spawned together as a squad. The game can also lump solo PMCs of one side into a shared group,
    // which isn't a real team, so the spawn's own group size decides
    private static GroupTally TallySquad(Player victim, bool byPlayer)
    {
        BotOwner bot = victim.AIData?.BotOwner;
        BotsGroup botsGroup = bot?.BotsGroup;
        if (botsGroup == null || !victim.Profile.Info.Settings.Role.IsPmcBot() || (bot.SpawnProfileData?.SpawnParams?.ShallBeGroup?.StartCount ?? 0) < 2)
        {
            return null;
        }
        if (!Groups.TryGetValue(botsGroup, out GroupTally tally))
        {
            tally = new GroupTally();
            Groups[botsGroup] = tally;
        }
        tally.Deaths++;
        if (byPlayer)
        {
            tally.PlayerKills++;
        }
        return tally;
    }

    private static void WeaponSpree(ref int count, Medal[] medals)
    {
        count++;
        if (count % WeaponSpreeStep == 0 && count / WeaponSpreeStep <= medals.Length)
        {
            Award(medals[count / WeaponSpreeStep - 1]);
        }
    }

    // Bosses as the game counts them for its own statistics, which includes the Goons and excludes PMCs, raiders and rogues
    private static bool IsVip(WildSpawnType role)
    {
        if (role.IsPureBoss())
        {
            return true;
        }
        if (!WildSpawnTypeExtension._spawnTypeSettings.TryGetValue(role, out WildSpawnTypeSettings settings))
        {
            return false;
        }
        Il2CppSystem.Nullable<bool> counts = settings.CountAsBossForStatistics;
        return counts != null && counts.HasValue && counts.Value;
    }

    private static bool IsBehind(Player victim)
    {
        Vector3 forward = victim.Transform.Original.forward;
        Vector3 toKiller = _player.Position - victim.Position;
        forward.y = 0f;
        toKiller.y = 0f;
        return toKiller.sqrMagnitude > 0.0001f && Vector3.Dot(forward.normalized, toKiller.normalized) < BehindDot;
    }

    private static bool AnyAlive(Player except, System.Func<Player, bool> match)
    {
        if (!Singleton<GameWorld>.Instantiated)
        {
            return true;
        }
        foreach (Player other in Singleton<GameWorld>.Instance.AllAlivePlayersList)
        {
            if (other != null && other != except && other.HealthController.IsAlive && match(other))
            {
                return true;
            }
        }
        return false;
    }

    private static void Award(Medal medal)
    {
        MedalStats.Medal(medal); // Counted even while the HUD is switched off: it was still earned
        MedalHud.Instance.Award(medal);
    }
}
