// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Killionaire;

// Lifetime medal counts per SPT profile, kept in BepInEx\config so updating or reinstalling the plugin folder never
// touches them. Medals are tallied in memory during a raid and written once when it ends; a raid the game crashes out of
// isn't recorded
internal static class MedalStats
{
    private const int Schema = 1;

    private static readonly string FilePath = Path.Combine(BepInEx.Paths.ConfigPath, "Killionaire.stats.json");

    private static StatsFile _file;
    private static string _profileId;
    private static string _nickname;
    private static readonly Dictionary<string, int> RaidMedals = new();
    private static int _raidKills;
    private static int _raidBestChain;

    // Whatever this raid earned, for the end-of-raid summary
    internal static IReadOnlyDictionary<string, int> ThisRaid => RaidMedals;

    internal static ProfileStats Lifetime(string profileId)
    {
        Load();
        return profileId != null && _file.Profiles.TryGetValue(profileId, out ProfileStats stats) ? stats : null;
    }

    internal static void BeginRaid(string profileId, string nickname)
    {
        Load();
        _profileId = profileId;
        _nickname = nickname;
        RaidMedals.Clear();
        _raidKills = 0;
        _raidBestChain = 0;
    }

    internal static void Kill(int chain)
    {
        _raidKills++;
        _raidBestChain = Math.Max(_raidBestChain, chain);
    }

    // Only medals with a badge count; voice-only callouts like Game Over aren't earned
    internal static void Medal(Medal medal)
    {
        if (_profileId == null || medal.Badge == null)
        {
            return;
        }
        RaidMedals.TryGetValue(medal.Badge, out int count);
        RaidMedals[medal.Badge] = count + 1;
    }

    internal static void FinishRaid()
    {
        if (_profileId == null)
        {
            return;
        }

        if (!_file.Profiles.TryGetValue(_profileId, out ProfileStats stats))
        {
            stats = new ProfileStats { FirstRaid = DateTime.UtcNow };
            _file.Profiles[_profileId] = stats;
        }
        stats.Nickname = _nickname;
        stats.Raids++;
        stats.Kills += _raidKills;
        stats.BestRaidKills = Math.Max(stats.BestRaidKills, _raidKills);
        stats.BestMultiKill = Math.Max(stats.BestMultiKill, _raidBestChain);
        stats.LastRaid = DateTime.UtcNow;
        foreach (KeyValuePair<string, int> earned in RaidMedals)
        {
            stats.Medals.TryGetValue(earned.Key, out int total);
            stats.Medals[earned.Key] = total + earned.Value;
        }

        Save();
        _profileId = null;
    }

    private static void Load()
    {
        if (_file != null)
        {
            return;
        }
        if (File.Exists(FilePath))
        {
            try
            {
                _file = JsonConvert.DeserializeObject<StatsFile>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                // Set aside rather than overwritten, so a bad edit can be fixed by hand instead of losing everything
                string aside = FilePath + $".unreadable-{DateTime.Now:yyyyMMdd-HHmmss}";
                Plugin.Log.LogError($"Could not read medal stats ({e.Message}). Moved to {aside} and starting fresh");
                try
                {
                    File.Move(FilePath, aside);
                }
                catch (Exception moveError)
                {
                    Plugin.Log.LogError($"Could not move it aside either ({moveError.Message}). Stats won't be saved this session");
                    _file = new StatsFile { ReadOnly = true };
                    return;
                }
            }
        }
        _file ??= new StatsFile();
        _file.Profiles ??= new Dictionary<string, ProfileStats>();
        foreach (ProfileStats stats in _file.Profiles.Values)
        {
            stats.Medals ??= new Dictionary<string, int>();
        }
        if (_file.Schema > Schema)
        {
            // Written by a newer Killionaire; saving with this older one could drop what it added
            Plugin.Log.LogWarning($"Medal stats were saved by a newer version (schema {_file.Schema}). They will be read but not updated");
            _file.ReadOnly = true;
        }
    }

    // Written to a temporary file and swapped in, so a crash mid-write leaves the previous file intact
    private static void Save()
    {
        if (_file.ReadOnly)
        {
            return;
        }
        try
        {
            _file.Schema = Schema;
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(_file, Formatting.Indented));
            if (File.Exists(FilePath))
            {
                File.Replace(temp, FilePath, null);
            }
            else
            {
                File.Move(temp, FilePath);
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"Could not save medal stats: {e.Message}");
        }
    }

    internal class StatsFile
    {
        [JsonProperty("schema")] public int Schema = 1;
        [JsonProperty("profiles")] public Dictionary<string, ProfileStats> Profiles = new();
        [JsonExtensionData] public IDictionary<string, JToken> Unknown; // Kept so fields from other versions survive a save
        [JsonIgnore] public bool ReadOnly;
    }

    internal class ProfileStats
    {
        [JsonProperty("nickname")] public string Nickname;
        [JsonProperty("raids")] public int Raids;
        [JsonProperty("kills")] public int Kills;
        [JsonProperty("bestRaidKills")] public int BestRaidKills;
        [JsonProperty("bestMultiKill")] public int BestMultiKill; // Longest chain of kills, 2 = Double Kill
        [JsonProperty("firstRaid")] public DateTime FirstRaid;
        [JsonProperty("lastRaid")] public DateTime LastRaid;
        // Keyed by the medal's badge name (Medals.cs), which must therefore never be renamed
        [JsonProperty("medals")] public Dictionary<string, int> Medals = new();
        [JsonExtensionData] public IDictionary<string, JToken> Unknown;
    }
}
