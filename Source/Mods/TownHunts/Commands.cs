namespace TownHunts;

public static class Commands
{
    private static Settings S => Mod.Settings;

    [CommandHandler("hunt", AccessLevel.Player, CommandHandlerFlag.RequiresWorld, "The town hunts.", "list | weapon [kind] [element]")]
    public static void Handle(Session session, params string[] parameters)
    {
        if (session.Player is not { } player) return;
        Mod.Safely("/hunt", () => player.SendMessage((parameters.Length == 0 ? "" : parameters[0].ToLowerInvariant()) switch
        {
            "" => Mine(player),
            "list" => List(player),
            "weapon" => Weapon(player, parameters.Skip(1).ToArray()),
            _ => Usage,
        }));
    }

    private const string Usage = "/hunt: the hunts you are on, and those you can take now.\n/hunt list: every hunt, by level.\n/hunt weapon: pick the weapon from your first hunt.";

    public static string Span(TimeSpan time) => time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{Math.Max(1, (int)Math.Ceiling(time.TotalMinutes))} min";

    private static string Where(Hunt hunt) => $"{hunt.Town} ({new Position(hunt.At.Cell, hunt.At.X, hunt.At.Y, hunt.At.Z, 0, 0, 0, 1).GetMapCoordStr()})";

    public static string Reward(Player player, Hunt hunt)
    {
        bool first = Progress.TimesDone(player, hunt) == 0;
        var parts = new List<string> { $"{hunt.Pyreals:N0} pyreals", $"{Rewards.Xp(player, hunt, first):N0} experience" };
        if (first) parts.AddRange(hunt.Armor.Select(x => $"{hunt.ArmorPrefix} {DatabaseManager.World.GetCachedWeenie(x)?.GetName()}"));
        if (hunt.Weapon && Progress.Weapon(player) == Progress.WeaponChoice.NotYet) parts.Add("a weapon of your choice");
        return parts.Count == 2 ? string.Join(" and ", parts) : string.Join(", ", parts.SkipLast(1)) + " and " + parts[^1];
    }

    private static string State(Player player, Hunt hunt) => Progress.Kills(player, hunt) is { } kills
            ? kills < hunt.Kills ? $"{kills} of {hunt.Kills}" : "done, go back for your reward"
        : (player.Level ?? 1) < hunt.Level ? $"from level {hunt.Level}"
        : Progress.Outgrown(player, hunt) ? "outgrown"
        : Progress.Wait(player, hunt) is { Ticks: > 0 } wait ? $"again in {Span(wait)}" : "ready to take";

    private static string Line(Player player, Hunt hunt) => $"Level {hunt.Level}, {Where(hunt)}: {hunt.Kills} {hunt.Monsters}, {State(player, hunt)}.";

    private static string Mine(Player player)
    {
        var on = S.Hunts.Where(x => Progress.Kills(player, x) is not null).ToList();
        int level = player.Level ?? 1;
        // The nearest in level first: the ones worth doing.
        var open = S.Hunts.Except(on).Where(x => level >= x.Level && !Progress.Outgrown(player, x) && Progress.Wait(player, x).Ticks <= 0).OrderByDescending(x => x.Level).Take(6).ToList();
        var lines = new List<string>();
        if (on.Count > 0) lines.AddRange(on.Select(x => Line(player, x)).Prepend("Your hunts:"));
        if (open.Count > 0) lines.AddRange(open.Select(x => Line(player, x)).Prepend("You can take these, from the hunter in the town:"));
        if (lines.Count == 0) lines.Add(level < S.Hunts.Min(x => x.Level) ? $"The town hunts begin at level {S.Hunts.Min(x => x.Level)}." : "No hunt is open to you now.");
        if (Progress.Weapon(player) == Progress.WeaponChoice.Open) lines.Add("You have a weapon to pick: /hunt weapon.");
        lines.Add("/hunt list shows every hunt.");
        return string.Join("\n", lines);
    }

    private static string List(Player player) => "Town hunts:\n" + string.Join("\n", S.Hunts.OrderBy(x => x.Level).Select(x => Line(player, x)));

    private static string ElementName(DamageType element) => element switch { DamageType.Cold => "frost", DamageType.Electric => "lightning", DamageType.Bludgeon => "blunt", _ => element.ToString().ToLowerInvariant() };

    private static string Kinds() => "Pick with /hunt weapon <kind> <element>, such as /hunt weapon sword fire. You get one for this character.\n"
        + string.Join("\n", S.Weapon.Kinds.GroupBy(x => string.Join(", ", x.Elements.Keys.Select(ElementName))).Select(x => $"{string.Join(", ", x.Select(y => y.Name))}: {x.Key}"))
        + "\nA bow, crossbow or atlatl is strongest with ammunition of its own element. Ordinary arrows pierce.";

    public static string Weapon(Player player, string[] words)
    {
        switch (Progress.Weapon(player))
        {
            case Progress.WeaponChoice.NotYet: return "You earn a weapon with your first level 5 hunt. /hunt shows where.";
            case Progress.WeaponChoice.Taken: return "You have had your weapon.";
        }
        if (words.Length == 0) return Kinds();
        string Plain(string text) => text.Replace("-", "").Replace(" ", "").ToLowerInvariant();
        var kind = S.Weapon.Kinds.Find(x => Plain(x.Name) == Plain(words[0]));
        if (kind is null) return Kinds();
        var element = kind.Elements.Count == 1 ? kind.Elements.Keys.First() : words.Length < 2 ? DamageType.Undef : kind.Elements.Keys.FirstOrDefault(x => ElementName(x) == Plain(words[1]));
        if (element == DamageType.Undef) return $"Which element? {kind.Name}: {string.Join(", ", kind.Elements.Keys.Select(ElementName))}.";
        var melee = Rewards.BestMelee(player);
        if (Rewards.Weapon(kind, element, melee) is not { } weapon) return "That weapon can't be made. Pick another, and tell an admin.";
        string name = weapon.Name, uses = kind.Skill == Skill.None ? $" It uses {melee.ToSentence()}, your best." : "";
        weapon.Destroy();
        bool asked = player.ConfirmationManager.EnqueueSend(new Confirmation_Custom(player.Guid, () => Mod.Safely("weapon", () => Take(player, kind, element, melee))), $"Take the {name}?{uses} You can pick only once.");
        return asked ? $"The {name}.{uses}" : "Answer the question you have open first.";
    }

    private static void Take(Player player, WeaponKind kind, DamageType element, Skill melee)
    {
        // Time has passed since the question.
        if (Progress.Weapon(player) != Progress.WeaponChoice.Open || Rewards.Weapon(kind, element, melee) is not { } weapon || !Rewards.Give(player, new() { weapon })) return;
        Progress.SetWeapon(player, Progress.WeaponChoice.Taken);
        player.SavePlayerToDatabase();
    }

    [CommandHandler("hunter", AccessLevel.Developer, CommandHandlerFlag.RequiresWorld, "Town hunts, for admins.", "here <hunt> | kills <hunt> <number> | reset <hunt> | weapon")]
    public static void HandleHunter(Session session, params string[] parameters)
    {
        var player = session.Player;
        string verb = parameters.Length == 0 ? "" : parameters[0].ToLowerInvariant();
        if (verb == "weapon")
        {
            Progress.SetWeapon(player, Progress.WeaponChoice.Open);
            player.SendMessage("You can pick a weapon again: /hunt weapon.");
            return;
        }
        var hunt = parameters.Length < 2 ? null : S.Hunts.Find(x => x.Id.Equals(parameters[1], StringComparison.OrdinalIgnoreCase));
        int kills = 0;
        if (hunt is null || verb is not ("here" or "kills" or "reset") || verb == "kills" && (parameters.Length < 3 || !int.TryParse(parameters[2], out kills)))
        {
            player.SendMessage("/hunter here <hunt>: moves a hunter to where you stand.\n/hunter kills <hunt> <number>: puts you on a hunt with that many kills.\n/hunter reset <hunt>: as if you had never done it.\n/hunter weapon: pick a weapon again.\n"
                + string.Join("\n", S.Hunts.Select(x => $"{x.Id}: {Hunters.Outcome.GetValueOrDefault(x.Id, "not yet, hunters come when someone first goes near")}")));
            return;
        }
        switch (verb)
        {
            case "kills": Progress.SetKills(player, hunt, Math.Clamp(kills, 0, hunt.Kills)); player.SendMessage(Line(player, hunt)); break;
            case "reset": Progress.Forget(player, hunt); player.SendMessage(Line(player, hunt)); break;
            case "here":
                var p = player.Location;
                hunt.At = new Place(p.Cell, p.PositionX, p.PositionY, p.PositionZ, p.RotationW, p.RotationZ);
                Mod.Save();
                player.SendMessage((Hunters.Stand(Hunters.NumberOf(hunt), hunt) ? $"The hunter for {hunt.Town} is here now." : "Saved, but the hunter didn't fit here just now.")
                    + " One that stood elsewhere stays until the next start; /delete removes it.");
                break;
        }
    }
}
