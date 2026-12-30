
namespace Bank;

[HarmonyPatch]
public class PatchClass(BasicMod mod, string settingsName = "Settings.json") : BasicPatch<Settings>(mod, settingsName)
{
    private static readonly System.Text.Json.JsonSerializerOptions Readable = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public override void Init()
    {
        // ACE.Shared 1.0.9 takes creating the file for a failure, and leaves the mod off until the next start.
        if (!File.Exists(SettingsPath))
            File.WriteAllText(SettingsPath, System.Text.Json.JsonSerializer.Serialize(new Settings(), Readable));
        base.Init();
    }

    public override async Task OnWorldOpen()
    {
        // Nothing awaits this: an exception here would end the server, so the mod turns itself off instead.
        try
        {
            Settings = SettingsContainer.Settings;

            if (Settings.VendorsUseBank)
                ModC.Harmony.PatchCategory(typeof(PatchClass).Assembly, nameof(Vendors));

            if (Settings.DirectDeposit)
                ModC.Harmony.PatchCategory(typeof(PatchClass).Assembly, nameof(DirectDeposit));

            ModManager.Log($"Bank is open. Vendors use it: {Settings.VendorsUseBank}. Direct deposit: {Settings.DirectDeposit}.");
        }
        catch (Exception ex)
        {
            ModManager.Log($"Bank could not start, so it is turned off: {ex}", ModManager.LogLevel.Error);
            ModManager.DisableModByPath(ModC.ModPath);
        }
    }

    public override void Stop()
    {
        base.Stop();

        ModC.Harmony.UnpatchCategory(typeof(PatchClass).Assembly, nameof(Vendors));
        ModC.Harmony.UnpatchCategory(typeof(PatchClass).Assembly, nameof(DirectDeposit));
    }

    static string Currencies => string.Join(", ", Settings.Currencies.Select(x => x.Name));
    static string Commands => string.Join(", ", Enum.GetNames<Transaction>());

    [CommandHandler("bank", AccessLevel.Player, CommandHandlerFlag.RequiresWorld)]
    public static void HandleBank(Session session, params string[] parameters)
    {
        var player = session.Player;

        //Try to parse a valid command
        if (!parameters.TryParseCommand(out var verb, out var name, out var amount, out var wildcardAmount))
        {
            player.SendMessage($"Usage: <command> [name|id [amount=1]]\nAvailable commands: {Commands}");
            return;
        }

        //Parse weenie / amount if relevant to command
        if (verb == Transaction.Give || verb == Transaction.Take)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                player.SendMessage($"Specify the name or WCID of the item to transact with.");
                return;
            }


            //Try to parse weenie
            var query = int.TryParse(name, out var wcid) ?
                Settings.Items.Concat(Settings.Keys).Where(x => x.Id == wcid) :
                Settings.Items.Concat(Settings.Keys).Where(x => x.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase));

            var item = query.FirstOrDefault();
            if (item is null)
            {
                player.SendMessage($"Unable to find matching item: {name}");
                return;
            }

            if (Settings.Keys.Contains(item))
            {
                if (verb == Transaction.Take) Keys.Withdraw(player, item, amount);
                else Keys.Deposit(player, item, amount);
                return;
            }

            //Take the cap if it's smaller
            if (wildcardAmount || Settings.ExcessSetToMax)
            {
                var held = verb == Transaction.Give ? player.GetNumInventoryItemsOfWCID(item.Id) : (int)Math.Min(int.MaxValue, player.GetBanked(item.Prop));
                amount = Math.Min(amount, held);
            }

            if (verb == Transaction.Take)
                HandleWithdraw(player, item, amount);
            else
                HandleDeposit(player, item, amount);

            return;
        }

        //Handle other commands
        switch (verb)
        {
            case Transaction.List:
                var sb = new StringBuilder("\nBanked items:");
                foreach (var item in Settings.Items)
                    sb.Append($"\n{item.Name} (WCID={item.Id}):\n  {player.GetBanked(item.Prop)} banked, {player.GetNumInventoryItemsOfWCID(item.Id)} held");
                foreach (var key in Settings.Keys)
                    sb.Append($"\n{key.Name} (WCID={key.Id}):\n  {Keys.Describe(player, key)}");

                player.SendMessage($"{sb}");
                break;
        }
    }

    private const string ShortUsage = "/b list: what you have banked.\n/b d: deposit everything the bank takes: pyreals, trade notes, peas, items, keys and luminance.\n"
        + "/b d <item> [amount]: deposit all of one item, or some. Also /b d cash, /b d peas and /b d lum.\n/b w <item or note> [amount]: withdraw. Also /b w lum.";

    /// <summary>Short forms over the other commands: /b list, /b d and /b w.</summary>
    [CommandHandler("b", AccessLevel.Player, CommandHandlerFlag.RequiresWorld, "Your bank, for short.", "list | d [item [amount]] | w <item> [amount]")]
    public static void HandleShort(Session session, params string[] parameters)
    {
        var player = session.Player;
        if (player is null) return;

        var verb = parameters.Length == 0 ? "list" : parameters[0].ToLowerInvariant();
        var words = parameters.Skip(1).ToList();
        string amount = null;
        if (words.Count > 1 && (words[^1] == "*" || int.TryParse(words[^1], out _)))
        {
            amount = words[^1];
            words.RemoveAt(words.Count - 1);
        }
        var name = string.Join(" ", words);
        bool lum = name.ToLowerInvariant() is "lum" or "luminance";

        switch (verb)
        {
            case "list" or "l":
                player.IncCash(0); // what was banked before notes were made of it
                var sb = new StringBuilder($"\nBanked: {player.GetCash():N0} pyreals in all, {player.GetBanked(Settings.LuminanceProperty):N0} luminance");
                foreach (var item in Settings.Items)
                {
                    long banked = player.GetBanked(item.Prop);
                    int held = player.GetNumInventoryItemsOfWCID(item.Id);
                    // The pyreals left over go beside the notes the rest is in.
                    long loose = player.IsCashNote(item) ? player.GetBanked(Settings.CashProperty) : 0;
                    if (banked != 0 || held != 0 || loose != 0)
                        sb.Append($"\n{item.Name}: {banked:N0} banked{(loose == 0 ? "" : $" ({loose:N0}P)")}, {held:N0} held");
                }
                foreach (var key in Settings.Keys)
                    if (player.GetBanked(key.Prop) != 0 || player.GetNumInventoryItemsOfWCID(key.Id) != 0)
                        sb.Append($"\n{key.Name}: {Keys.Describe(player, key)}");
                player.SendMessage($"{sb}");
                return;

            case "d" or "dep" or "deposit" when name == "":
                HandleCash(session, "give");
                Melt(player, Settings.Melts, int.MaxValue);
                foreach (var item in Settings.Items)
                    if (player.GetNumInventoryItemsOfWCID(item.Id) is > 0 and var held)
                        HandleDeposit(player, item, held);
                foreach (var key in Settings.Keys)
                    if (player.GetNumInventoryItemsOfWCID(key.Id) > 0)
                        Keys.Deposit(player, key, int.MaxValue);
                if (player.AvailableLuminance > 0) HandleLum(session, "give");
                return;

            case "d" or "dep" or "deposit":
                bool cash = name.ToLowerInvariant() is "cash" or "pyreal" or "pyreals";
                if ((lum || cash) && amount is not null)
                    player.SendMessage($"/b d {name} deposits all of it, so leave out the amount.");
                else if (lum) HandleLum(session, "give");
                else if (cash) HandleCash(session, "give");
                else if (Melts(name) is { Count: > 0 } melts)
                {
                    if (!Melt(player, melts, amount is null or "*" ? int.MaxValue : int.Parse(amount)))
                        player.SendMessage($"You have no {(melts.Count == 1 ? melts[0].Name : "peas")} to deposit.");
                }
                else HandleBank(session, "give", name, amount ?? "*");
                return;

            case "w" or "with" or "withdraw" when name != "":
                // An MMD can be banked as itself or as pyreals: its own count goes first.
                bool banks = Settings.Items.Any(x => (x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || $"{x.Id}" == name) && player.GetBanked(x.Prop) > 0);
                if (lum) HandleLum(session, "take");
                else if (!banks && Settings.Currencies.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    if (amount == "*") player.SendMessage("Say how many.");
                    else HandleCash(session, "take", name, amount ?? "1");
                }
                else HandleBank(session, "take", name, amount ?? "1");
                return;

            default:
                player.SendMessage(ShortUsage);
                return;
        }
    }

    /// <summary>What a typed name means among the items turned into pyreals: "peas" is all of the peas.</summary>
    private static List<MeltItem> Melts(string name) => name.ToLowerInvariant() is "pea" or "peas"
        ? Settings.Melts.Where(x => x.Name.EndsWith("Pea")).ToList()
        : Settings.Melts.Where(x => $"{x.Id}" == name || x.Name.StartsWith(name.EndsWith("peas", StringComparison.OrdinalIgnoreCase) ? name[..^1] : name, StringComparison.OrdinalIgnoreCase)).Take(1).ToList();

    /// <summary>Turns up to <paramref name="amount"/> of each into banked pyreals. False when there were none.</summary>
    private static bool Melt(Player player, List<MeltItem> items, int amount)
    {
        long total = 0;
        var what = new List<string>();
        foreach (var item in items)
        {
            int held = player.GetNumInventoryItemsOfWCID(item.Id);
            if (!(Math.Min(held, amount) is > 0 and var wanted)) continue;
            int value = ACE.Database.DatabaseManager.World.GetCachedWeenie(item.Id)?.GetProperty(PropertyInt.StackUnitValue) ?? 0;
            if (value <= 0) continue;
            player.TryTakeItems(item.Id, wanted);
            // Only what is really gone counts.
            int taken = held - player.GetNumInventoryItemsOfWCID(item.Id);
            if (taken <= 0) continue;
            total += (long)taken * value;
            what.Add($"{taken:N0} {item.Name}{(taken == 1 ? "" : "s")}");
        }
        if (what.Count == 0) return false;
        player.IncCash(total);
        player.SendMessage($"Turned {string.Join(", ", what)} into {total:N0} pyreals.  You have {player.CashText()}.");
        return true;
    }

    [CommandHandler("lum", AccessLevel.Player, CommandHandlerFlag.RequiresWorld)]
    public static void HandleLum(Session session, params string[] parameters)
    {
        var player = session.Player;
        if (player is null) return;

        //Try to parse a valid command
        if (parameters.Length == 0 || !Enum.TryParse<Transaction>(parameters[0], true, out var verb))
        {
            player.SendMessage($"Usage: <command>: {Commands}");
            return;
        }


        switch (verb)
        {
            case Transaction.List:
                player.SendMessage($"You have {player.GetBanked(Settings.LuminanceProperty):N0} luminance.");
                break;
            case Transaction.Give:
                var available = player.AvailableLuminance ?? 0;

                if (player.SpendLuminance(available))
                {
                    player.IncBanked(Settings.LuminanceProperty, available);
                    player.SendMessage($"Stored {available} luminance.  You now have {player.GetBanked(Settings.LuminanceProperty):N0}.");
                    return;
                }
                break;
            case Transaction.Take:
                var stored = player.GetBanked(Settings.LuminanceProperty);
                var max = player.MaximumLuminance ?? 0;
                var missing = max - (player.AvailableLuminance ?? 0);
                var withdraw = (int)Math.Min(missing, stored);

                if (withdraw <= 0)
                {
                    player.SendMessage(stored <= 0 ? "You have no luminance banked." : "You can't hold any more luminance.");
                    return;
                }

                player.GrantLuminance(withdraw, XpType.Admin, ShareType.None);
                player.IncBanked(Settings.LuminanceProperty, -withdraw);
                player.SendMessage($"You've withdrawn {withdraw} luminance.  You now have {player.GetBanked(Settings.LuminanceProperty):N0}.");
                break;
        }
    }

    [CommandHandler("cash", AccessLevel.Player, CommandHandlerFlag.RequiresWorld)]
    public static void HandleCash(Session session, params string[] parameters)
    {
        var player = session.Player;
        if (player is null) return;


        if (!parameters.TryParseCommand(out var verb, out var name, out var amount, out var wildcardAmount))
        {
            player.SendMessage($"Usage: <command> [name|id [amount=1]]\nAvailable commands: {Commands}");
            return;
        }

        switch (verb)
        {
            case Transaction.List:
                player.SendMessage($"You have {player.CashText()}.\nCurrencies: {Currencies}");
                return;
            //Deposit everything
            case Transaction.Give:
                //Get coins and tradenotes
                var cashItems = player.AllItems().Where(x => x.WeenieClassId == Player.coinStackWcid || x.WeenieClassName?.StartsWith("tradenote") == true).ToList();
                long total = 0;
                int itemCount = 0;
                foreach (var item in cashItems)
                {
                    // Only what was really taken counts.
                    long value = item.Value ?? 0;
                    if (!player.TryRemoveFromInventoryWithNetworking(item.Guid, out _, Player.RemoveFromInventoryAction.ConsumeItem)) continue;
                    item.Destroy();
                    total += value;
                    itemCount++;
                }

                player.IncCash(total);
                player.SendMessage($"Deposited {itemCount} currency items for {total:N0}.  You have {player.CashText()}.");
                return;

            case Transaction.Take:
                if (string.IsNullOrWhiteSpace(name))
                {
                    player.SendMessage($"Specify currency.");
                    return;
                }

                //Parse currency
                var currency = Settings.Currencies.Where(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
                if (currency is null || name == "")
                {
                    player.SendMessage($"Unable to find currency: {name}");
                    return;
                }

                //Withdraw amount
                long cost = (long)amount * currency.Value;

                //Check for overflow?

                long stored = player.GetCash();
                if (stored < cost)
                {
                    //Todo: decide on withdrawing cap?
                    //if(wildcardAmount || Settings.ExcessSetToMax)

                    player.SendMessage($"That takes {cost:N0} pyreals, and you have {stored:N0} banked.");
                    return;
                }

                if (player.TryCreateItems($"{currency.Id} {amount}"))
                {
                    player.IncCash(-cost);
                    player.SendMessage($"Withdrew {amount} {currency.Name} for {cost:N0}.  You now have {player.CashText()}.");
                }
                else
                    player.SendMessage($"Failed to withdraw {amount} {currency.Name} for {cost:N0}.  You still have {player.CashText()}.");

                //player.UpdateCoinValue();
                return;
        }
    }


    //Take items from the vault
    public static void HandleWithdraw(Player player, BankItem item, int amount)
    {
        var banked = player.GetBanked(item.Prop);

        if (banked < amount)
        {
            player.SendMessage($"Unable to withdraw {amount}.  You have {banked} {item.Name}");
            return;
        }

        //See if you can create items using the /ci approach
        if (player.TryCreateItems($"{item.Id} {amount}"))
        {
            player.IncItem(item, -amount);
            player.SendMessage($"Withdrew {amount} {item.Name}. {player.GetBanked(item.Prop)} banked, {player.GetNumInventoryItemsOfWCID(item.Id)} held");
        }
    }

    public static void HandleDeposit(Player player, BankItem item, int amount)
    {
        if (player.TryTakeItems(item.Id, amount))
        {
            player.IncItem(item, amount);
            player.SendMessage($"Deposited {amount:N0} {item.Name}. {player.GetBanked(item.Prop)} banked, {player.GetNumInventoryItemsOfWCID(item.Id):N0} held");
            return;
        }

        player.SendMessage($"Unable to deposit {amount:N0}.  You have {player.GetNumInventoryItemsOfWCID(item.Id):N0} {item.Name}");
    }
}

public static class BankExtensions
{
    /// <summary>The note banked pyreals are kept in, and what one is worth; null when they aren't.</summary>
    private static (BankItem Item, long Value)? CashNote
    {
        get
        {
            uint wcid = PatchClass.Settings.CashNote;
            var item = wcid == 0 ? null : PatchClass.Settings.Items.FirstOrDefault(x => x.Id == wcid);
            int value = item is null ? 0 : PatchClass.Settings.Currencies.FirstOrDefault(x => x.Id == wcid)?.Value ?? 0;
            return value > 0 ? (item, value) : null;
        }
    }

    /// <summary>All banked pyreals, counting those kept as notes.</summary>
    public static long GetCash(this Player player) => player.GetBanked(PatchClass.Settings.CashProperty)
        + (CashNote is { } note ? player.GetBanked(note.Item.Prop) * note.Value : 0);

    public static bool IsCashNote(this Player player, BankItem item) => CashNote?.Item == item;

    /// <summary>"250 MMD (106,939P), 62,606,939 pyreals in all".</summary>
    public static string CashText(this Player player)
    {
        long loose = player.GetBanked(PatchClass.Settings.CashProperty);
        return CashNote is { } note && player.GetBanked(note.Item.Prop) is not 0 and var notes
            ? $"{notes:N0} {note.Item.Name} ({loose:N0}P), {player.GetCash():N0} pyreals in all" : $"{loose:N0} pyreals";
    }

    /// <summary>Adds to an item's count. Notes that count as pyreals change what vendors see.</summary>
    public static void IncItem(this Player player, BankItem item, long amount)
    {
        player.IncBanked(item.Prop, amount);
        if (player.IsCashNote(item)) player.UpdateCoinValue();
    }

    public static void IncCash(this Player player, long amount)
    {
        // From the total, so making notes and breaking them never changes what it is worth.
        if (CashNote is { } note && player.GetCash() + amount is >= 0 and var total)
        {
            player.SetProperty((PropertyInt64)note.Item.Prop, total / note.Value);
            player.SetProperty((PropertyInt64)PatchClass.Settings.CashProperty, total % note.Value);
        }
        else player.IncBanked(PatchClass.Settings.CashProperty, amount);
        player.UpdateCoinValue();
    }

    public static long GetBanked(this Player player, int prop) =>
        player.GetProperty((PropertyInt64)prop) ?? 0;
    public static void IncBanked(this Player player, int prop, long amount) =>
        player.SetProperty((PropertyInt64)prop, player.GetBanked(prop) + amount);




    /// <summary>The value of the pyreals carried, leaving out the bank.</summary>
    public static long HeldPyreals(this Player player) =>
        player.GetInventoryItemsOfTypeWeenieType(WeenieType.Coin).Sum(x => (long)(x.Value ?? 0));

    //Parsing
    static readonly string[] USAGES = new string[] {
        $@"(?<verb>{Transaction.List})$",
        //First check amount first cause I suck with regex
        $@"(?<verb>{Transaction.Give}|{Transaction.Take}) (?<name>.+)\s+(?<amount>(\*|\d+))$",
        $@"(?<verb>{Transaction.Give}|{Transaction.Take}) (?<name>.+)$",
        // /cash doesn't have named item
        $@"(?<verb>{Transaction.Give})$",
    };
    //Join usages in a regex pattern
    static string Pattern => string.Join("|", USAGES.Select(x => $"({x})"));
    static Regex CommandRegex = new(Pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool TryParseCommand(this string[] parameters, out Transaction verb, out string name, out int amount, out bool wildcardAmount)
    {
        //Set defaults
        amount = 1;
        verb = 0;
        name = null;
        wildcardAmount = false;

        //Debugger.Break();
        //Check for valid command
        var match = CommandRegex.Match(string.Join(" ", parameters));
        if (!match.Success)
            return false;

        //Parse verb
        if (!Enum.TryParse(match.Groups["verb"].Value, true, out verb))
            return false;

        //Set name
        name = match.Groups["name"].Value;

        //Parse amount if available
        if (int.TryParse(match.Groups["amount"].Value, out var parsedAmount))
            amount = parsedAmount;
        else if (match.Groups["amount"].Value == "*")
        {
            amount = int.MaxValue;
            wildcardAmount = true;
        }

        return true;
    }

    //Support for spaces in names
    public static string ParseName(this string[] param, int skip = 1, int atEnd = 0) => param.Length - skip - atEnd > 0 ?
        string.Join(" ", param.Skip(skip).Take(param.Length - atEnd - skip)) : "";

    //Parse quantity from last parameter supporting wildcards
    public static bool TryParseAmount(this string[] param, out int amount, int max = int.MaxValue)
    {
        var last = param.LastOrDefault() ?? "";

        //Default to 1
        amount = 1;

        bool success = true;

        //Check for wildcards/other handling
        if (last == "*")
            amount = int.MaxValue;
        else if (int.TryParse(last, out var parsedAmount))
            amount = parsedAmount;
        //Amount was not parsed
        else
            success = false;

        //Wildcards will always use the max value, parsed ints will use the setting
        if (PatchClass.Settings.ExcessSetToMax || last == "*")
            amount = Math.Min(max, amount);

        return success;
    }
}

public enum Transaction
{
    List,
    Give,
    Take,
    //Send,
}
