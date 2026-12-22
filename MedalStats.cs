// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using EFT;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnityEngine;

namespace Killionaire;

// Lifetime medal counts per SPT profile, kept in BepInEx\config so updating or reinstalling the plugin folder never
// touches them. Medals are tallied in memory during a raid and written once when it ends; a raid the game crashes out of
// isn't recorded.
// Schema 1 throughout: 0.2 only added fields (the raid log), which 0.1 keeps untouched through its extension data
internal static class MedalStats
{
    private const int Schema = 1;
    private const int RaidLogLimit = 500; // Oldest raids drop off the log; the totals still count them

    private static readonly string FilePath = Path.Combine(BepInEx.Paths.ConfigPath, "Killionaire.stats.json");

    // As forgiving about hand edits as the Newtonsoft reader 0.1 and 0.2 used, whose files this reads
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Nicknames stay readable
    };

    private static StatsFile _file;
    private static string _profileId;
    private static string[] _linkedProfileIds = Array.Empty<string>(); // The player's PMC and scav, whichever this raid is
    private static string _nickname;
    private static string _location;
    private static bool _scav;
    private static float _raidStartedAt;
    private static readonly Dictionary<string, int> RaidMedals = new();
    private static int _raidKills;
    private static int _raidBestChain;

    // The raid that just ended, for the after-action report. Cleared when the next raid starts
    internal static RaidReport LastReport { get; private set; }

    internal static void BeginRaid(string profileId, string nickname, string location, bool scav, IEnumerable<string> linkedProfileIds)
    {
        Load();
        _profileId = profileId;
        _linkedProfileIds = linkedProfileIds.Where(id => id != null).Append(profileId).Distinct().ToArray();
        _nickname = nickname;
        _location = location;
        _scav = scav;
        _raidStartedAt = Time.realtimeSinceStartup;
        RaidMedals.Clear();
        _raidKills = 0;
        _raidBestChain = 0;
        LastReport = null;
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

    internal static void FinishRaid(ExitStatus status)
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

        // Judged against the PMC and scav together, as the career page shows them, and before this raid is added
        CareerSummary before = Career(_linkedProfileIds);
        int seconds = Mathf.RoundToInt(Time.realtimeSinceStartup - _raidStartedAt);
        var report = new RaidReport
        {
            ProfileId = _profileId,
            Location = _location,
            Scav = _scav,
            Status = status,
            Seconds = seconds,
            Kills = _raidKills,
            BestChain = _raidBestChain,
            NewBestKills = before.Raids > 0 && _raidKills > before.BestRaidKills,
            NewBestChain = before.Raids > 0 && _raidBestChain >= 2 && _raidBestChain > before.BestMultiKill,
        };
        foreach (Medal medal in Medals.All)
        {
            if (RaidMedals.TryGetValue(medal.Badge, out int count))
            {
                report.Medals.Add(new RaidReport.Entry(medal, count, !before.Medals.ContainsKey(medal.Badge)));
            }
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
        stats.RaidLog.Add(new RaidRecord
        {
            Time = DateTime.UtcNow,
            Location = _location,
            Side = _scav ? "scav" : "pmc",
            Result = status.ToString(),
            Seconds = seconds,
            Kills = _raidKills,
            BestMultiKill = _raidBestChain,
            Medals = new Dictionary<string, int>(RaidMedals),
        });
        if (stats.RaidLog.Count > RaidLogLimit)
        {
            stats.RaidLog.RemoveRange(0, stats.RaidLog.Count - RaidLogLimit);
        }

        Save();
        CareerSummary after = Career(_linkedProfileIds);
        report.LifetimeRaids = after.Raids;
        report.LifetimeMedals = after.MedalCount;
        report.LifetimeKinds = after.Medals.Count;
        LastReport = report;
        _profileId = null;
    }

    // Everything recorded for these profiles added together, which is how the PMC and its scav are shown
    internal static CareerSummary Career(IEnumerable<string> profileIds)
    {
        Load();
        var career = new CareerSummary();
        foreach (string id in profileIds.Where(id => id != null).Distinct())
        {
            if (!_file.Profiles.TryGetValue(id, out ProfileStats stats))
            {
                continue;
            }
            career.Raids += stats.Raids;
            career.Kills += stats.Kills;
            career.BestRaidKills = Math.Max(career.BestRaidKills, stats.BestRaidKills);
            career.BestMultiKill = Math.Max(career.BestMultiKill, stats.BestMultiKill);
            if (stats.Raids > 0 && (career.FirstRaid == null || stats.FirstRaid < career.FirstRaid))
            {
                career.FirstRaid = stats.FirstRaid;
            }
            foreach (KeyValuePair<string, int> medal in stats.Medals.Where(medal => medal.Value > 0))
            {
                career.Medals.TryGetValue(medal.Key, out int total);
                career.Medals[medal.Key] = total + medal.Value;
            }
            career.RaidLog.AddRange(stats.RaidLog);
        }
        career.RaidLog.Sort((a, b) => b.Time.CompareTo(a.Time));
        return career;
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
                _file = JsonSerializer.Deserialize<StatsFile>(File.ReadAllText(FilePath), JsonOptions);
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
            stats.RaidLog ??= new List<RaidRecord>();
            stats.RaidLog.RemoveAll(record => record == null);
            foreach (RaidRecord record in stats.RaidLog)
            {
                record.Medals ??= new Dictionary<string, int>();
            }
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
            File.WriteAllText(temp, JsonSerializer.Serialize(_file, JsonOptions));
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
        [JsonPropertyName("schema")] public int Schema { get; set; } = 1;
        [JsonPropertyName("profiles")] public Dictionary<string, ProfileStats> Profiles { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement> Unknown { get; set; } // Kept so fields from other versions survive a save
        [JsonIgnore] public bool ReadOnly { get; set; }
    }

    internal class ProfileStats
    {
        [JsonPropertyName("nickname")] public string Nickname { get; set; }
        [JsonPropertyName("raids")] public int Raids { get; set; }
        [JsonPropertyName("kills")] public int Kills { get; set; }
        [JsonPropertyName("bestRaidKills")] public int BestRaidKills { get; set; }
        [JsonPropertyName("bestMultiKill")] public int BestMultiKill { get; set; } // Longest chain of kills, 2 = Double Kill
        [JsonPropertyName("firstRaid")] public DateTime FirstRaid { get; set; }
        [JsonPropertyName("lastRaid")] public DateTime LastRaid { get; set; }
        // Keyed by the medal's badge name (Medals.cs), which must therefore never be renamed
        [JsonPropertyName("medals")] public Dictionary<string, int> Medals { get; set; } = new();
        // Added in 0.2, oldest first; raids before that are only in the totals above
        [JsonPropertyName("raidLog")] public List<RaidRecord> RaidLog { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement> Unknown { get; set; }
    }

    internal class RaidRecord
    {
        [JsonPropertyName("time")] public DateTime Time { get; set; } // UTC, when the raid ended
        [JsonPropertyName("location")] public string Location { get; set; } // The game's location id, such as bigmap
        [JsonPropertyName("side")] public string Side { get; set; } // pmc or scav
        [JsonPropertyName("result")] public string Result { get; set; } // The game's ExitStatus name
        [JsonPropertyName("seconds")] public int Seconds { get; set; }
        [JsonPropertyName("kills")] public int Kills { get; set; }
        [JsonPropertyName("bestMultiKill")] public int BestMultiKill { get; set; }
        [JsonPropertyName("medals")] public Dictionary<string, int> Medals { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement> Unknown { get; set; }
    }
}

internal sealed class CareerSummary
{
    internal int Raids;
    internal int Kills;
    internal int BestRaidKills;
    internal int BestMultiKill;
    internal DateTime? FirstRaid;
    internal readonly Dictionary<string, int> Medals = new(); // Only medals earned at least once
    internal readonly List<MedalStats.RaidRecord> RaidLog = new(); // Newest first

    internal int MedalCount => Medals.Values.Sum();
}

// One raid's medals and how they compare with everything before it
internal sealed class RaidReport
{
    internal string ProfileId;
    internal string Location;
    internal bool Scav;
    internal ExitStatus Status;
    internal int Seconds;
    internal int Kills;
    internal int BestChain;
    internal bool NewBestKills;
    internal bool NewBestChain;
    internal int LifetimeRaids;
    internal int LifetimeMedals;
    internal int LifetimeKinds; // Different medals earned at least once
    internal readonly List<Entry> Medals = new(); // In Medals.All order

    internal int MedalCount => Medals.Sum(entry => entry.Count);

    internal sealed class Entry
    {
        internal readonly Medal Medal;
        internal readonly int Count;
        internal readonly bool FirstEver;

        internal Entry(Medal medal, int count, bool firstEver)
        {
            Medal = medal;
            Count = count;
            FirstEver = firstEver;
        }
    }
}
