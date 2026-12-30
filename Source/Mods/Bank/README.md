# Bank

Players keep pyreals, luminance and chosen items on the character: `/cash`, `/lum`, `/bank` and `/ddt` (direct deposit),
or for short `/b list`, `/b d [item [amount]]` and `/b w <item> [amount]`.
Banked pyreals are kept as MMDs as far as they go, and broken again to pay (`CashNote` in the settings).
Pyreal, Gold and Silver Peas are turned into pyreals at the server's own value for them (`Melts` in the settings).
Keys with a number of uses (`Keys` in the settings) are banked by the uses they have left.
Vendors take what is banked first. Settings are in `Settings.json`, made on the first start.

Adapted from the Bank sample in [aquafir/ACE.BaseMod](https://github.com/aquafir/ACE.BaseMod) (AGPL-3.0, as this repository).
Changes from it:

- Vendors keep the server's own checks. The sample's copies of them counted banked pyreals twice, so a player could buy for more
  than they had, and missed later fixes for duplicate items.
- Death only takes from the pyreals carried, never the bank, and a coin explosion drops exactly what was lost (off by default).
- If the mod can't start it turns itself off instead of ending the server.

Build it against the installed server, from the repository's root:

    dotnet build Source/Mods/Bank/Bank.csproj -c Release -p:ServerBin=<server folder> -p:ModsPath=<mods folder>

`Bank.Tests` loads a built Bank through the server's mod loader and buys and dies with it, without a database.
