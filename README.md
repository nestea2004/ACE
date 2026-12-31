# ACEmulator Core Server

ACEmulator is an open-source C# server for Asheron's Call. It uses MySQL or
MariaDB. This repository also contains the shared Unreal client source.

- [AC:Unreal desktop](Unreal/README.md)
- [AC:VR for PC VR and Quest](Quest/README.md)
- [AC:Mobile for Android](Mobile/README.md)

## About this fork

This is the server behind **Tethana**, an Asheron's Call world. It is
[ACEmulator](https://github.com/ACEmulator/ACE), by way of
[Thwargle's fork](https://github.com/Thwargle/ACE) with its Unreal, VR and mobile
clients, plus the additions below. They work with the original game client: players
use chat commands, NPCs and the game's own Yes/No popups, with nothing to install.

- [Character classes](#character-classes): eight classes with 20 tiers, from level 5
- [Bank](#bank): pyreals, luminance, keys and tokens, spent straight from the bank
- [Fellowship commands](#fellowship-commands): create, find and join from chat
- [Level 9 and Fellowship spells](#level-9-and-fellowship-spells)
- [Allegiance XP past 4.29 billion](#allegiance-xp-past-429-billion)
- [Server fixes](#server-fixes)
- [Installing the mods](#installing-the-mods)
- [What has been tested](#what-has-been-tested)

Related projects:

- [Virindi](https://github.com/nestea2004/Virindi), a new Asheron's Call client for
  ACE servers, built on Godot.
- [NinthCircle](https://github.com/nestea2004/NinthCircle), a server mod with level 9
  spells, Fellowship spells and the trainers who teach them. The original client needs its
  patch to show the level 9 ones. Virindi shows them on Tethana without it.

### Character classes

`/class list` shows the classes and `/class choose <name>` takes one, from anywhere.
The Class Trainer in Adventurer's Haven lists them too, and sells the next tier. Portals to the
Haven stand in Holtburg, Shoushi, Yaraq and Sanamar.

| Class | What it does | At tier 1 | At tier 20 |
| --- | --- | --- | --- |
| **Elementalist** | Fire, blade and bludgeon war bolts and arcs burst onto nearby monsters | 2 more monsters, 50% damage | 6 more, 100% damage |
| **Warlock** | Health drains leap to nearby monsters, and Fae fight beside you | 1 more monster at 20%, one Fae | 5 more at 40%, two Fae, the Fae Queen |
| **Summoner** | Pets hit harder and resist more; with Life Magic specialized, their hits can leave a vulnerability | 10% more pet damage | 50% more pet damage |
| **Ranger** | Arrows, bolts and thrown weapons split onto nearby monsters | 2 more monsters, 50% damage | 6 more, 100% damage |
| **Blood Lord** | One-handed swings sweep through nearby monsters, and melee damage heals you | 1 more monster at 50%, 2% healed | 3 more at 100%, 10% healed |
| **Rogue** | Faster attacks with finesse weapons, and critical hits count as sneak attacks | 10% faster, criticals 10% harder | 50% faster, criticals 30% harder |
| **Guardian** | Takes less damage from monsters, holds their attention and strikes back | 4% less damage, 10% of melee damage returned | 20% less, 30% returned |
| **Treasure Hunter** | More luminance, and a chance of an extra item from each kill | 10% more luminance, 2% chance | 50% more, 10% chance |

- **Tiers.** Tiers 1 to 10 are free and come by themselves between levels 5 and 125.
  Tiers 11 to 15 cost pyreals, from level 150 to 250. Tiers 16 to 20 cost luminance, at
  level 275. `/class buy` buys the next one, and banked money counts.
- **Skills.** Every class but the Treasure Hunter adds 5 points to its two skills at every
  second tier, up to 50, if you have them trained.
- **Changing class** is free below level 50. From then on it costs 100,000 pyreals and
  the tiers you bought.
- **Fae.** A Warlock picks from Ember (war magic), Leech (drains that heal you), Hex
  (vulnerabilities and imperil), Warden (draws attackers) and Gloom (nether magic). They come
  when a fight starts. `/class fae <name>` chooses, `/class dismiss` sends them away.
- **Pets.** Every combat pet, whoever owns it, takes 25% less damage, and up to 50% less when
  several monsters are on it.

`/class info <name>` shows a class tier by tier.
[More about the classes](Source/Mods/Classes/README.md)

### Bank

| Command | Does |
| --- | --- |
| `/b list` | What you have banked |
| `/b d` | Deposits everything the bank takes |
| `/b d <item> [amount]` | Deposits all of one item, or some; also `cash`, `peas` and `lum` |
| `/b w <item or note> [amount]` | Withdraws; also `lum` |
| `/ddt` | Turns direct deposit of vendor sales on or off |

- Holds pyreals and trade notes, luminance, MMDs, Durable and Aged Legendary Keys, and tokens
  such as A'nekshay Tokens, Colosseum Coins and Ancient Mhoire Coins.
- Vendors take what is banked first, and what you sell is paid into the bank.
- Pyreals are kept as MMDs and broken again to pay. Keys are counted by the uses they have left.
- Pyreal, Gold and Silver Peas are turned into pyreals at the server's own value. This is one-way.

`/bank`, `/cash` and `/lum` are the longer forms. The mod is adapted from the Bank sample in
[aquafir/ACE.BaseMod](https://github.com/aquafir/ACE.BaseMod).
[More about the bank](Source/Mods/Bank/README.md)

### Fellowship commands

| Command | Does |
| --- | --- |
| `/fship` | Your fellowship's details |
| `/fship create [name]` | Starts one, open to anyone |
| `/fship list` | Fellowships you can join |
| `/fship join <player> [password]` | Joins that player's fellowship |
| `/fship joinlandblock [password]` | Joins the largest one on your landblock, open or closed |
| `/fship add <player>`, `/fship addlandblock` | Invites one player, or everyone on your landblock |
| `/fship password [word\|off]` | Leader: shows, sets or clears the join password |
| `/fship open`, `/fship close` | Leader: lets anyone join, or only invited and nearby players |
| `/fship quit`, `/fship disband` | Leaves, or breaks it up |

The game's own rules stay, such as nine members and locked quest fellowships.
[More about the fellowship commands](Source/Mods/FellowshipCommands/README.md)

### Level 9 and Fellowship spells

These come from the separate [NinthCircle](https://github.com/nestea2004/NinthCircle) mod.

- **Level 9** versions of attribute, skill, protection, vital and item buffs, and of war bolts,
  streaks and arcs. The Archmage of the Ninth Circle teaches them, wherever an admin places her.
- **Fellowship spells** reach every member of the caster's fellowship. Their buffs add to normal
  buffs instead of replacing them. Two Fellowship casters don't add to each other: the highest
  level counts.

The Professor of Fellowship Magic, in Adventurer's Haven, sells them a level at a time. Banked
pyreals count. The Archmage, who teaches the level 9 spells, stands beside her.

| Level | Attributes and skills | Less damage taken | Armor | Faster recovery | Price in pyreals |
| --- | --- | --- | --- | --- | --- |
| 4 | +10 | 5% | | 10% | 10,000 |
| 5 | +15 | 7% | | 15% | 25,000 |
| 6 | +20 | 10% | | 20% | 50,000 |
| 7 | +25 | 12% | | 25% | 100,000 |
| 8 | +30 | 15% | | 30% | 250,000 |
| 9 | +40 | 20% | +200 | 40% | 500,000 |

Protection works on what gets past the normal protection. Level 9 also brings fellowship-wide
heals, weapon masteries and a cleanse of negative enchantments.
Levels 4 to 8 work in every client.

### Town hunts

A hunter in each of 18 towns gives a repeatable kill quest, for levels 5 to 50. They pay 50,000 to
250,000 pyreals and a good share of a level. The first time, each also gives a piece of enchanted
Amuli, Celdon or Koujia armor, and the first level 5 hunt gives a weapon of your choice with a Rend
and Biting Strike. `/hunt` shows what you can take.

[The whole list](Source/Mods/TownHunts/README.md)

### Allegiance XP past 4.29 billion

The allegiance panel's message has room for 32 bits, so the XP a character has passed up
seems to stop at 4,294,967,295. This server sends the full 64-bit total, a player's own and each
vassal's, to a client that asks for it, as Virindi does. The original client is sent exactly what
it always was. Stored totals stop at the 64-bit maximum instead of wrapping around.

For server owners: ACE's `offline_xp_passup_limit` setting is on by default, and caps the XP waiting
for an offline patron at the 32-bit limit. Turn it off to lift that.

### Server fixes

- A vendor keeps only one closing timer, where closing and reopening it used to stack them.
- Fired projectiles that stall in flight time out again instead of staying in the world.
- Items dropped in VR fall all the way instead of freezing in the air.
- VR and desktop attacks share one recovery time, so neither can skip the other's.
- The [sky preview mod](Source/Mods/LocalSkyPreview/README.md) loads again.

### Installing the mods

Classes, Bank, FellowshipCommands and TownHunts are separate mods, so take only the ones you want. They need
the .NET 10 SDK. Stop the server, then from the repository's root:

```
dotnet build Source/Mods/Classes/Classes.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>
dotnet build Source/Mods/Bank/Bank.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>
dotnet build Source/Mods/FellowshipCommands/FellowshipCommands.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>
dotnet build Source/Mods/TownHunts/TownHunts.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>
```

`<server folder>` holds the built `ACE.Server.dll`, and `<mods folder>` is `ModsDirectory` in the
server's `Config.js`. Classes, Bank and TownHunts write a `Settings.json` beside themselves on their first start.
Prices, tiers, class numbers, trainer spots and banked items are all set there, and any class can
be turned off.

Admins can try any class with `/classset <class> [tier]` and place a trainer with
`/classtrainer here <name>`. `/havenportal` does the same for portals to Adventurer's Haven.

### What has been tested

All of this is new as of December 2026. Each mod has a test program that runs without a database.
In live play:

- **Seen working:** the fellowship commands, listing the bank and depositing pyreals and luminance,
  a low-level Warlock's Fae, vassal totals past 4.29 billion in Virindi, casting a level 9 spell,
  and a Fellowship buff adding to normal ones.
- **Little or no live play yet:** the other seven classes, the higher tiers, the Class Trainers, the
  other Fellowship spells and the spots where their trainers stand, and the bank's withdrawals, keys, MMD conversion and peas. The town hunts have run on a test server, not with a real client.

Back up your databases before you add the mods, and expect the numbers to change.

## Getting started

- [Server releases](https://github.com/ACEmulator/ACE/releases/latest)
- [World database releases](https://github.com/ACEmulator/ACE-World-16PY-Patches/releases/latest)
- [Docker images](https://hub.docker.com/r/acemulator/ace)
- [Hosting guide](https://github.com/ACEmulator/ACE/wiki/ACE-Hosting)
- [Development guide](https://github.com/ACEmulator/ACE/wiki/ACE-Development)
- [Content creation guide](https://github.com/ACEmulator/ACE/wiki/Content-Creation)

## Contributions

Fork the repository and submit a pull request. Follow the
[code style guide](https://github.com/ACEmulator/ACE/wiki/Code-Style) and the
[Contributor Code of Conduct](CODE_OF_CONDUCT.md). Use the
[issue tracker](https://github.com/ACEmulator/ACE/issues) for bug reports or
join the [Discord community](https://discord.gg/C2WzhP9) for discussion.

## Disclaimer

This project is for educational and non-commercial use. Use of the game client
is for interoperability with the emulated server. ACEmulator is independent of
Turbine, Inc. and WB Games Inc.

See the [license](LICENSE).
