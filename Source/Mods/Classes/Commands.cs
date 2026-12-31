using System.Text;

namespace Classes;

public static class Commands
{
    private static Settings S => Mod.Settings;

    private const string Usage = "/class: your class and next tier.\n/class list: the classes.\n/class info <name>: what a class gets, tier by tier.\n"
        + "/class choose <name>: take a class, or change it.\n/class buy: buy your next tier.\n/class fae <name>, /class summon, /class dismiss: a Warlock's Fae.";

    [CommandHandler("class", AccessLevel.Player, CommandHandlerFlag.RequiresWorld, "Your character class.", "list | info <name> | choose <name> | buy | fae <name> | summon | dismiss")]
    public static void Handle(Session session, params string[] parameters)
    {
        if (session.Player is not { } player) return;
        string verb = parameters.Length == 0 ? "" : parameters[0].ToLowerInvariant();
        string rest = string.Join(" ", parameters.Skip(1)).Trim();
        switch (verb)
        {
            case "": Mine(player); break;
            case "list": player.SendMessage(List()); break;
            case "info": Info(player, rest); break;
            case "choose" or "switch": Choose(player, rest); break;
            case "buy" or "up": Buy(player); break;
            case "fae": player.SendMessage(Companions.Choose(player, rest)); break;
            case "summon" or "call": player.SendMessage(Companions.Of(player).SummonAsked(player), ChatMessageType.Magic); break;
            case "dismiss": player.SendMessage(!Tiers.Is(player, ClassId.Warlock, out _) ? "Only Warlocks have Fae." : (Companions.Of(player).SendAway() > 0 ? "Your Fae leave" : "Your Fae stay away") + " until you use /class summon."); break;
            default: player.SendMessage(Usage); break;
        }
    }

    public static string List() => "Classes:\n" + string.Join("\n", Tiers.Offered.Select(x => $"{x.Name}: {x.Summary}")) + "\n/class info <name> tells more, and /class choose <name> takes one.";

    public static void Mine(Player player)
    {
        if (Tiers.Info(Tiers.Of(player)) is not { } info)
        {
            player.SendMessage((player.Level ?? 1) < S.Tiers[0].Level ? $"Classes open at level {S.Tiers[0].Level}. /class list shows them." : "You have no class yet.\n" + Usage);
            return;
        }
        int tier = Tiers.Tier(player);
        var text = new StringBuilder($"{info.Name}, tier {tier} of {S.Tiers.Count}\n{Gains(info, tier)}");
        if (tier < S.Tiers.Count) text.Append($"\nNext, {Cost(tier)}: {Gains(info, tier + 1)}");
        text.Append(Extra(player));
        player.SendMessage($"{text}");
    }

    private static string Extra(Player player) => !Tiers.Is(player, ClassId.Warlock, out int tier) ? ""
        : $"\nYour Fae: {string.Join(" and ", Companions.Chosen(player, tier))}. {Companions.When} /class fae picks others.";

    private static string Gains(ClassInfo info, int tier) =>
        (info.Skills.Length > 0 && Tiers.BonusAt(tier) > 0 ? $"+{Tiers.BonusAt(tier)} {string.Join(" and ", info.Skills.Select(x => x.ToSentence()))}; " : "") + info.Signature(tier);

    /// <summary>"tier 11 at level 150 for 100,000 pyreals". The tier is the one after <paramref name="tier"/>.</summary>
    private static string Cost(int tier)
    {
        var next = S.Tiers[tier];
        return $"tier {tier + 1} at level {next.Level}" + (next.Pay == Pay.Free ? "" : $" for {Price(next)}");
    }

    private static string Price(TierCost tier) => $"{tier.Price:N0} {tier.Pay.ToString().ToLowerInvariant()}";

    private static void Info(Player player, string name)
    {
        var info = name == "" ? Tiers.Info(Tiers.Of(player)) : Tiers.Find(name);
        if (info is null) { player.SendMessage("Which class? /class list shows them."); return; }
        var text = new StringBuilder($"{info.Name}: {info.Summary}");
        foreach (int tier in new[] { 1, 5, 10, 15, 20 }.Where(x => x <= S.Tiers.Count))
            text.Append($"\n{char.ToUpper(Cost(tier - 1)[0])}{Cost(tier - 1)[1..]}: {Gains(info, tier)}");
        player.SendMessage($"{text}");
    }

    public static void Choose(Player player, string name)
    {
        if (Tiers.Find(name) is not { } info) { player.SendMessage("Which class? /class list shows them."); return; }
        int level = player.Level ?? 1;
        if (level < S.Tiers[0].Level) { player.SendMessage($"Classes open at level {S.Tiers[0].Level}."); return; }
        var old = Tiers.Info(Tiers.Of(player));
        if (old == info) { player.SendMessage($"You are a {info.Name} already."); return; }
        if (old is null || level < S.FreeSwitchBelowLevel) { Become(player, info); return; }

        int bought = Tiers.Bought(player);
        string cost = S.SwitchPrice > 0 ? $" for {S.SwitchPrice:N0} pyreals" : "";
        Ask(player, $"Change from {old.Name} to {info.Name}{cost}?" + (bought > 0 ? $" You lose the {bought} tier{(bought == 1 ? "" : "s")} you bought." : ""), () =>
        {
            // Time has passed since the question.
            if (Tiers.Info(Tiers.Of(player)) != old || Tiers.Bought(player) != bought) return;
            if (S.SwitchPrice > 0 && !Take(player, Pay.Pyreals, S.SwitchPrice)) return;
            Become(player, info);
        });
    }

    private static void Become(Player player, ClassInfo info)
    {
        Tiers.Set(player, info.Id);
        int tier = Tiers.Tier(player);
        player.SendMessage($"You are now a tier {tier} {info.Name}. {Gains(info, tier)}.{Extra(player)}", ChatMessageType.Advancement);
    }

    public static void Buy(Player player)
    {
        if (Tiers.Info(Tiers.Of(player)) is not { } info) { player.SendMessage("Choose a class first. /class list shows them."); return; }
        int tier = Tiers.Tier(player);
        if (tier >= S.Tiers.Count) { player.SendMessage($"You have every tier of {info.Name}."); return; }
        var next = S.Tiers[tier];
        if ((player.Level ?? 1) < next.Level) { player.SendMessage($"Next is {Cost(tier)}."); return; }
        if (next.Pay == Pay.Free) return;
        if (!Has(player, next.Pay, next.Price)) return;
        Ask(player, $"Buy {info.Name} tier {tier + 1} for {Price(next)}?", () =>
        {
            if (Tiers.Info(Tiers.Of(player)) != info || Tiers.Tier(player) != tier || !Take(player, next.Pay, next.Price)) return;
            Tiers.AddBought(player);
            player.SendMessage($"You are now a tier {Tiers.Tier(player)} {info.Name}. {Gains(info, Tiers.Tier(player))}.", ChatMessageType.Advancement);
        });
    }

    private static void Ask(Player player, string question, Action yes)
    {
        if (!player.ConfirmationManager.EnqueueSend(new Confirmation_Custom(player.Guid, yes), question))
            player.SendMessage("Answer the question you have open first.");
    }

    private static long BankedLuminance(Player player) => S.BankLuminanceProperty == 0 ? 0 : Math.Max(0, player.GetProperty((PropertyInt64)S.BankLuminanceProperty) ?? 0);

    private static bool Has(Player player, Pay pay, long price)
    {
        long has;
        if (pay == Pay.Luminance) has = (player.AvailableLuminance ?? 0) + BankedLuminance(player);
        else
        {
            // With the Bank mod this counts banked pyreals too.
            player.UpdateCoinValue();
            has = player.CoinValue ?? 0;
        }
        if (has >= price) return true;
        player.SendMessage($"That takes {price:N0} {pay.ToString().ToLowerInvariant()}, and you have {has:N0} counting the bank.");
        return false;
    }

    /// <summary>Takes the whole price or nothing.</summary>
    public static bool Take(Player player, Pay pay, long price)
    {
        if (!Has(player, pay, price)) return false;
        if (pay == Pay.Pyreals) return player.SpendCurrency(Player.coinStackWcid, (uint)price, true) is not null;
        long carried = Math.Min(price, player.AvailableLuminance ?? 0);
        if (carried > 0 && !player.SpendLuminance(carried)) return false;
        if (price > carried)
        {
            long left = BankedLuminance(player) - (price - carried);
            player.SetProperty((PropertyInt64)S.BankLuminanceProperty, left);
            player.SendMessage($"Used {price - carried:N0} luminance from the bank. {left:N0} is left there.");
        }
        return true;
    }

    [CommandHandler("classset", AccessLevel.Developer, CommandHandlerFlag.RequiresWorld, "Gives your own character a class and tier to test, free.", "<class> [tier] | off")]
    public static void HandleSet(Session session, params string[] parameters)
    {
        var player = session.Player;
        if (parameters.Length > 0 && parameters[0].Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            Tiers.SetTest(player, 0);
            player.SendMessage($"Back to your real tier, {Tiers.Tier(player)}.");
            return;
        }
        int tier = 0;
        bool numbered = parameters.Length > 1 && int.TryParse(parameters[^1], out tier);
        var info = Tiers.Find(string.Join(" ", numbered ? parameters.SkipLast(1) : parameters));
        if (info is null) { player.SendMessage("/classset <class> [tier], or /classset off"); return; }
        if (Tiers.Of(player) != info.Id) Become(player, info);
        if (numbered) Tiers.SetTest(player, Math.Clamp(tier, 0, S.Tiers.Count));
        Mine(player);
    }
}
