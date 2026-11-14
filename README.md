# Killionaire

An SPT client mod that pops up arena-shooter style badges, with voiceovers, as you kill NPCs.

Client only: a BepInEx plugin with no SPT server component.

## Medals

Every NPC kill counts. Sprees and counts reset each raid.

| Medal | Earned by |
|---|---|
| Double Kill → … → Killionaire | Chaining 2 to 10+ kills, each within 8 s of the last (`MultiKillWindow`) |
| Killing Spree, Killing Frenzy, Running Riot, Rampage, Untouchable, Invincible | 5, 10, 15, 20, 25, 30 kills in a raid |
| Sniper Kill | A kill with a sniper or marksman rifle |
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

`PreviewKey` in F12 shows medals on demand, so you can place the row without killing anything.

## Medal stats

Every medal you earn is tallied per SPT profile in `BepInEx/config/Killionaire.stats.json`, written when each raid ends. It lives outside the plugin folder, so updating or reinstalling Killionaire keeps it. Voice-only callouts (time remaining, suicide, game over) aren't counted, and a raid the game crashes out of isn't recorded.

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

Only the badges and voiceovers that a medal in `Medals.cs` names are packaged; the build lists the files it skipped. Everything in `assets/sfx` is packaged: it plays with every medal, and with several files each medal picks one at random. `-p:IncludeAssets=false` builds a package without any of them.
The game install it compiles against defaults to `C:\SPT\SPT 4.1.6`. Override it with `-p:SptClientPath=...`.

## Assets

Badge icons and voiceovers go in `assets/`. That folder is git-ignored, so they are packaged but never committed. See [assets/README.md](assets/README.md).

## License + Attribution

GPL-3.0-only. See [LICENSE](LICENSE).

Halo 3 © Microsoft Corporation. The Killionaire Mod was created under Microsoft's "Game Content Usage Rules" using assets from Halo 3, and it is not endorsed by or affiliated with Microsoft.  

[Game Content Usage Rules](https://www.xbox.com/en-GB/developers/rules)