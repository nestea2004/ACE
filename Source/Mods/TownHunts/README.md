# TownHunts

Kill quests for levels 5 to 50, given by a hunter in each of 18 towns. Works with the original client: everything is told in chat and in the game's own Yes/No popup.

| Level | Town | Kill | Pyreals | Armor, the first time |
| --- | --- | --- | --- | --- |
| 5 | Yaraq | 10 skeletons, level 4 or more | 50,000 | Amuli Coat, armor level 200 |
| 5 | Holtburg | 10 drudges, level 4 or more | 50,000 | Celdon Breastplate, armor level 200 |
| 5 | Shoushi | 10 mosswarts, level 4 or more | 50,000 | Koujia Breastplate, armor level 200 |
| 12 | Tufa | 15 skeletons or undead, level 8 or more | 100,000 | Amuli Leggings, armor level 215 |
| 12 | Rithwic | 15 golems, banderlings or shreths, level 8 or more | 100,000 | Celdon Girth and Celdon Leggings, armor level 215 |
| 12 | Hebian-to | 15 mattekars or shreths, level 8 or more | 100,000 | Koujia Leggings, armor level 215 |
| 20 | Samsur | 15 armoredillos or golems, level 8 or more | 150,000 | Amuli Coat, armor level 230 |
| 20 | Lytelthorpe | 15 reedsharks or gromnies, level 15 or more | 150,000 | Celdon Sleeves, armor level 230 |
| 20 | Yanshi | 15 ursuins or reedsharks, level 8 or more | 150,000 | Koujia Sleeves, armor level 230 |
| 30 | Zaikhal | 20 monougas, level 20 or more | 150,000 | Amuli Leggings, armor level 250 |
| 30 | Eastham | 20 skeletons, level 20 or more | 150,000 | Celdon Breastplate, armor level 250 |
| 30 | Baishi | 20 tuskers or monougas, level 20 or more | 150,000 | Koujia Breastplate, armor level 250 |
| 40 | Xarabydun | 20 reedsharks or burun, level 30 or more | 200,000 | Amuli Coat, armor level 270 |
| 40 | Cragstone | 20 drudges, level 40 or more | 200,000 | Celdon Girth and Celdon Leggings, armor level 270 |
| 40 | Mayoi | 20 lugians, level 20 or more | 200,000 | Koujia Leggings, armor level 270 |
| 50 | Khayyaban | 25 undead, level 30 or more | 250,000 | Amuli Leggings, armor level 290 |
| 50 | Glenden Wood | 25 olthoi or grievvers, level 30 or more | 250,000 | Celdon Sleeves, armor level 290 |
| 50 | Sawato | 25 burun, level 40 or more | 250,000 | Koujia Sleeves, armor level 290 |

- Use the hunter, a few steps from where the town's portal lets you out, to take the hunt. Any monster of the right kind and level counts, wherever it is. Use the hunter again for the reward.
- A kill counts for everyone who hurt the monster, themselves or with a pet, and for the fellows near them who are on the hunt. Several hunts can run at once. Progress is kept through logins and restarts.
- Experience is one whole level the first time and half a level on a repeat, counted at most 10 levels above the hunt's. Hunts can be repeated after 20 hours, up to level 80. Above that each can still be done once.
- The armor has Impenetrability and attribute spells, level III to VI, and minor cantrips from level 30. It weighs half as much as the ordinary pieces.
- The first level 5 hunt also gives one weapon per character: `/hunt weapon <kind> <element>`. It has a Rend, half as much damage again of its element at any skill, and a 25% chance of a critical hit (15% for casters). A launcher needs ammunition of its own element for the first two.
- Armor and weapon are bound to the character and can't be sold.
- `/hunt` shows your hunts and those you can take. `/hunt list` shows them all.
- Admins: `/hunter` tells where each hunter came, or why not. `/hunter here <hunt>` moves one to where you stand, `/hunter kills <hunt> <number>` sets your kills, `/hunter reset <hunt>` forgets that you did it, `/hunter weapon` lets you pick a weapon again.
- `Settings.json` appears beside the mod on its first start and holds all of this: towns, monsters, counts, rewards, spells, waiting time and places. Add a hunt by adding an entry to `Hunts` with an `Id` of its own, at the end so the others keep their numbers. Restart the server after a change. Once the file exists, new built-in hunts don't reach it: delete it to start again from the built-in ones.
- Progress is in the character's quest list as `TownHunt.<Id>`, `TownHunt.<Id>.Done` and `TownHunt.Weapon`. Hunters exist only in memory, as weenies 901000 and on.

Build: `dotnet build Source/Mods/TownHunts/TownHunts.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>`

Check: build `Source/Mods/TownHunts.Tests` and run it with the folder that holds the built `TownHunts` folder; add `loader` to try the server's own mod loader. It needs no game files or database.
