# Classes

Character classes with 20 tiers, from level 5. Works with the original client: everything is told in chat and in the game's own Yes/No popup.

- `/class`, `/class list`, `/class info <name>`, `/class choose <name>`, `/class buy`. Class Trainers do the same when used.
- Admins: `/classset <class> [tier]` tries any tier on your own character, `/classset off` goes back. `/classtrainer here <name>` puts a trainer where you stand.
- `Settings.json` appears beside the mod on its first start. Lists of five numbers are for tiers 1, 5, 10, 15 and 20.
- Class, bought tiers and test tier are properties 39901, 39902 and 39904 on the character. Trainers and Fae exist only in memory.

Build: `dotnet build Source/Mods/Classes/Classes.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>`
