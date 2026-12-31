# Classes

Character classes with 20 tiers, from level 5. Works with the original client: everything is told in chat and in the game's own Yes/No popup.

- `/class`, `/class list`, `/class info <name>`, `/class choose <name>`, `/class buy`. Class Trainers do the same when used.
- Warlocks: `/class fae <name> [second name]`, `/class summon`, `/class dismiss`. The Fae come by themselves when the Warlock fights, and again 10 seconds or more after they were last called if they died or ran out. `/class dismiss` keeps them away until `/class summon` or the next login. `ComeByThemselves` in the settings turns this off. Fae look like Zefirs, which every client can show.
- Classes: Elementalist, Warlock, Summoner, Ranger, Blood Lord, Rogue, Guardian, Treasure Hunter. `Disabled` in the settings takes any of them away.
- All pets take less damage, whoever owns them (`Pets` in the settings).
- Admins: `/classset <class> [tier]` tries any tier on your own character, `/classset off` goes back. `/classtrainer here <name>` puts a trainer where you stand. `/classtrainer` alone tells where each trainer came, or why not. By default they are in Holtburg (beside the gem seller, by the inn), Shoushi, Yaraq and Sanamar.
- `Settings.json` appears beside the mod on its first start. Lists of five numbers are for tiers 1, 5, 10, 15 and 20.
- Class, bought tiers and test tier are properties 39901 to 39904 (39903: chosen Fae) on the character. Trainers and Fae exist only in memory.

Build: `dotnet build Source/Mods/Classes/Classes.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>`

Check: build `Source/Mods/Classes.Tests` and run it with the folder that holds the built `Classes` folder; add `loader` to try the server's own mod loader. It needs no game files or database.
