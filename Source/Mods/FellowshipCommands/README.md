# FellowshipCommands

Fellowships from the chat line, for any client. Everything a client is sent is a message the retail client already knows.

| Command | Does |
| --- | --- |
| `/fship` | Your fellowship's details |
| `/fship create [name]` | Start one. It starts open |
| `/fship add <player>` | Invite |
| `/fship addlandblock` | Invite everyone on your landblock (in a dungeon, the whole dungeon) |
| `/fship join <player> [password]` | Join their fellowship |
| `/fship joinlandblock [password]` | Join the largest one on your landblock, open or closed |
| `/fship list` | Fellowships you can join |
| `/fship password [word\|off]` | Leader: set, clear or show the join password |
| `/fship open`, `/fship close` | Leader: let anyone join from anywhere, or only invited and nearby players |
| `/fship quit`, `/fship disband` | Leave or break up |

- "Open" is the same switch as in the fellowship panel. There it lets any member invite; with this mod it also lets
  anyone join by command. Fellowships made in the panel still start closed.
- A closed fellowship can still be joined with `/fship joinlandblock`. To keep strangers nearby out, set a password.
- The password is only for joining by command: an invited player doesn't need it. It lasts as long as the fellowship.
- The server's own rules stay: nine members, locked quest fellowships, busy players, players who ignore requests, Olthoi.
- Accepting an old invitation after joining another fellowship is refused. The server alone would list the player in both.

Build: `dotnet build FellowshipCommands.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>`.
Test: `dotnet run --project ../FellowshipCommands.Tests -- <mods folder>`.
