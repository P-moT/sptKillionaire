# Killionaire

An SPT client mod that pops up arena-shooter style badges, with voiceovers, as you kill NPCs.

Client only: a BepInEx plugin with no SPT server component. This branch is for SPT 5.0; the SPT 4.1 version is on `main`.

## Medals

Every NPC kill counts. Sprees and counts reset each raid.

| Medal | Earned by |
|---|---|
| Double Kill → … → Killionaire | Chaining 2 to 10+ kills, each within 8 s of the last (`MultiKillWindow`) |
| Killing Spree, Killing Frenzy, Running Riot, Rampage, Untouchable, Invincible | 5, 10, 15, 20, 25, 30 kills in a raid |
| Sniper Kill | A sniper or marksman rifle kill from 100 m or more |
| Sniper Spree, Sharpshooter | 5, 10 sniper or marksman rifle kills |
| Shotgun Spree, Open Season | 5, 10 shotgun kills |
| Beat Down / Assassin | A melee kill, from the front / from behind |
| Incineration | A kill by fire, such as incendiary rounds burning a target to death |
| Sword Spree, Slice 'n Dice | 5, 10 melee kills |
| Zombie Killing Spree, Hell's Janitor | 5, 10 infected kills |
| Killed VIP | Killing a boss, including the Goons |
| Killed Juggernaut | Killing Killa or Tagilla |
| Killjoy | Killing a bot that had already made 3 or more kills this raid |
| Extermination | Wiping out a PMC squad of 3 or more that spawned together, killing every one yourself |
| Perfection | Extracting with 15+ kills without losing any HP all raid. Healing it back doesn't count |

The announcer also calls out 15 and 5 minutes remaining, suicides (your own grenade or a fall), and game over at the end of every raid.

`VoicePack` in F12 switches the announcer between Halo and Unreal. The Unreal pack covers the multi-kills, the sprees, Killjoy, Perfection, suicides and game over; its Killionaire line also plays for Killtastrophe and Killpocalypse. Everything else is silent with it. With it, the text under the badges in raid uses the Unreal names (Multi Kill, Mega Kill, Dominating, Godlike…); the report and the MEDALS tab keep the medals' own names.

`PreviewKey` in F12 shows medals on demand, so you can place the row without killing anything.

## Medal stats

Every medal you earn is tallied per SPT profile in `BepInEx/config/Killionaire.stats.json`, written when each raid ends. It lives outside the plugin folder, so updating or reinstalling Killionaire keeps it. Voice-only callouts (time remaining, suicide, game over) aren't counted, and a raid the game crashes out of isn't recorded.

## After-action report

After a raid that earned medals, an extra screen appears between the kill list and the statistics: every medal from that raid with how many times you earned it, the ones you earned for the first time, your kills and best multi-kill (marked when they beat your personal best), and how much of the medal case you've collected. BACK returns to the kill list and NEXT carries on as normal. Raids without a medal skip it. If another mod adds its own step after the kill list, the report waits and comes after it. Mods that skip the post-raid screens skip the report too, though its medals are still saved. Turn it off with `AfterActionReport` in F12.

## MEDALS tab

Outside of raids, open the character screen's Overall tab and a MEDALS tab appears below it. It shows your career totals, every medal in the game with how many times you've earned it (ones you haven't are shown dimmed), and a log of past raids with the medals each one earned. Point at a medal to see how it's earned. Your PMC and scav are counted together. The raid log starts with 0.2 and keeps the last 500 raids per profile (the tab shows the latest 10); raids from 0.1 are in the totals but not the log. Turn it off with `MedalsTab` in F12.

If a game update moves things around, `LogUiLayout` in F12 writes the layout of the screens Killionaire adds to into the BepInEx log.

## Building

```
dotnet build -c Release
```

The Release build writes `dist/Killionaire-<version>.zip`. Extract it straight into the game folder:

```
BepInEx/plugins/Killionaire/
  Killionaire.dll
  LICENSE
  badges/   (badge icons, from assets/badges)
  voice/    (voiceovers, from assets/voice)
  sfx/      (medal sound effect, from assets/sfx)
```

Only the badges and voiceovers that a medal in `Medals.cs` names are packaged, along with each one's Unreal line (`unreal_` plus the Halo file name, in any case); the build lists the files it skipped. Everything in `assets/sfx` is packaged: it plays with every medal, and with several files each medal picks one at random. Sounds have to be `.wav`. `-p:IncludeAssets=false` builds a package without any of them.

It needs the .NET 10 SDK. The game assemblies it compiles against come from SPT's NuGet feed (see `nuget.config`), so no game install is needed.

## Assets

Badge icons and voiceovers go in `assets/`. That folder is git-ignored, so they are packaged but never committed. See [assets/README.md](assets/README.md).

## License + Attribution

GPL-3.0-only. See [LICENSE](LICENSE).

Halo 3 © Microsoft Corporation. The Killionaire Mod was created under Microsoft's "Game Content Usage Rules" using assets from Halo 3, and it is not endorsed by or affiliated with Microsoft.  

[Game Content Usage Rules](https://www.xbox.com/en-GB/developers/rules)

Portions of the materials used are trademarks and/or copyrighted works of Epic Games, Inc. All rights reserved by Epic. This material is not official and is not endorsed by Epic.