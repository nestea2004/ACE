using System.Runtime.CompilerServices;
using ACE.Entity.Enum;
using ACE.Server.Command;
using ACE.Server.Entity;
using ACE.Server.Managers;
using ACE.Server.Mods;
using ACE.Server.Network;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace FellowshipCommands;

public sealed class Mod : IHarmonyMod
{
    private const string Id = "nestea2004.fellowship-commands";
    private const int MaxName = 40, MaxPassword = 32;
    private static readonly TimeSpan InviteAllEvery = TimeSpan.FromSeconds(10);

    private const string Usage = "/fship: your fellowship's details.\n/fship create [name]: start one. It starts open.\n/fship add <player>: invite.\n"
        + "/fship addlandblock: invite everyone nearby.\n/fship join <player> [password]: join their fellowship.\n"
        + "/fship joinlandblock [password]: join the largest one nearby, open or closed.\n/fship list: fellowships you can join.\n"
        + "/fship password [word|off]: leader sets a join password. Never use your account password.\n"
        + "/fship open, /fship close: leader lets anyone join from anywhere, or only invited and nearby players.\n/fship quit, /fship disband: leave or break up.";

    // Gone with the fellowship or the player they belong to.
    private static readonly ConditionalWeakTable<Fellowship, string> passwords = new();
    private static readonly ConditionalWeakTable<Player, StrongBox<DateTime>> invitedAll = new();

    private readonly Harmony patches = new(Id);

    public void Initialize() => patches.PatchAll(typeof(Mod).Assembly);

    public void Dispose()
    {
        patches.UnpatchAll(Id);
        passwords.Clear();
        invitedAll.Clear();
    }

    /// <summary>An invitation answered after joining elsewhere would list the player in both fellowships.</summary>
    [HarmonyPatch(typeof(Fellowship), nameof(Fellowship.AddConfirmedMember))]
    private static class OneFellowshipEach
    {
        static bool Prefix(Fellowship __instance, Player inviter, Player player, bool response)
        {
            if (!response || player?.Fellowship is null || player.Fellowship == __instance) return true;
            inviter?.SendMessage($"{player.Name} is already a member of a Fellowship.");
            player.SendMessage("You are already in a fellowship.");
            return false;
        }
    }

    [CommandHandler("fship", AccessLevel.Player, CommandHandlerFlag.RequiresWorld, "Your fellowship.",
        "create [name] | add <player> | addlandblock | join <player> [password] | joinlandblock [password] | list | password [word|off] | open | close | quit | disband")]
    public static void Handle(Session session, params string[] parameters)
    {
        if (session.Player is not { } player) return;
        string verb = parameters.Length == 0 ? "" : parameters[0].ToLowerInvariant();
        string rest = string.Join(" ", parameters.Skip(1)).Trim();

        switch (verb)
        {
            case "": Details(player); break;
            case "create": Create(player, rest); break;
            case "add": Add(player, rest); break;
            case "addlandblock": AddLandblock(player); break;
            case "join": Join(player, rest); break;
            case "joinlandblock": JoinLandblock(player, rest); break;
            case "list": List(player); break;
            case "password": Password(player, rest); break;
            case "open": Openness(player, true); break;
            case "close": Openness(player, false); break;
            case "quit":
                if (InOne(player)) player.FellowshipQuit(false);
                break;
            case "disband":
                if (Leads(player)) player.FellowshipQuit(true);
                break;
            default: player.SendMessage(Usage); break;
        }
    }

    private static bool InOne(Player player)
    {
        if (player.Fellowship is not null) return true;
        player.SendMessage("You are not in a fellowship.");
        return false;
    }

    private static bool Leads(Player player)
    {
        if (!InOne(player)) return false;
        if (player.Fellowship.FellowshipLeaderGuid == player.Guid.Full) return true;
        player.SendMessage("Only the fellowship's leader can do that.");
        return false;
    }

    private static bool CanStartOrJoin(Player player)
    {
        if (player.IsOlthoiPlayer) player.SendMessage("Olthoi cannot join fellowships.");
        else if (player.Fellowship is not null) player.SendMessage("You are already in a fellowship.");
        else return true;
        return false;
    }

    private static bool MayInvite(Player player)
    {
        if (!InOne(player)) return false;
        if (player.Fellowship.Open || player.Fellowship.FellowshipLeaderGuid == player.Guid.Full) return true;
        player.SendMessage("The fellowship is closed: only its leader can invite.");
        return false;
    }

    private static string? PasswordOf(Fellowship f) => passwords.TryGetValue(f, out var word) ? word : null;

    private static string LeaderOf(Fellowship f, Dictionary<uint, Player> members) =>
        members.TryGetValue(f.FellowshipLeaderGuid, out var leader) ? leader.Name : "no one";

    private static void Details(Player player)
    {
        if (player.Fellowship is not { } f)
        {
            player.SendMessage($"You are not in a fellowship.\n{Usage}");
            return;
        }
        var members = f.GetFellowshipMembers();
        string joining = f.IsLocked ? "locked" : (f.Open ? "open" : "closed") + (PasswordOf(f) is null ? "" : ", with a password");
        string xp = !f.ShareXP ? "not shared" : f.EvenShare ? "shared evenly" : "shared by level";
        player.SendMessage($"{f.FellowshipName}: {members.Count} of {Fellowship.MaxFellows}, {joining}. Experience is {xp}.\n"
            + string.Join("\n", members.Values.OrderByDescending(m => m.Guid.Full == f.FellowshipLeaderGuid).ThenBy(m => m.Name)
                .Select(m => $"  {m.Name}, level {m.Level ?? 1}{(m.Guid.Full == f.FellowshipLeaderGuid ? " (leader)" : "")}")));
    }

    private static void Create(Player player, string name)
    {
        if (!CanStartOrJoin(player)) return;
        name = new string(name.Where(c => !char.IsControl(c)).ToArray());
        if (name == "") name = $"{player.Name}'s Fellowship";
        else if (name.Length > MaxName)
        {
            player.SendMessage($"That name is too long: {MaxName} letters at most.");
            return;
        }
        player.FellowshipCreate(name, player.GetCharacterOption(CharacterOption.ShareFellowshipExpAndLuminance));
        player.HandleActionFellowshipChangeOpenness(true);
    }

    private static void Openness(Player player, bool open)
    {
        if (Leads(player)) player.HandleActionFellowshipChangeOpenness(open);
    }

    /// <summary>The server's own invitation. True if it joined them or asked them.</summary>
    private static bool Invite(Player player, Player other)
    {
        player.FellowshipRecruit(other);
        return other.Fellowship == player.Fellowship
            || (other.ConfirmationManager.confirmations.TryGetValue(ConfirmationType.Fellowship, out var c)
                && c is Confirmation_Fellowship invitation && invitation.InviterGuid == player.Guid);
    }

    private static void Add(Player player, string name)
    {
        if (name == "") { player.SendMessage("Usage: /fship add <player>"); return; }
        if (!MayInvite(player)) return;
        if (PlayerManager.GetOnlinePlayer(name) is not { } other) player.SendMessage($"{name} is not online.");
        else if (other == player) player.SendMessage("You are already in your fellowship.");
        else if (Invite(player, other) && other.Fellowship != player.Fellowship) player.SendMessage($"You invite {other.Name}.");
    }

    private static List<Player> Nearby(Player player) => player.CurrentLandblock is not { } here ? [] :
        PlayerManager.GetAllOnline().Where(p => p != player && p.CurrentLandblock == here && p.Session?.Player is not null && p.CloakStatus != CloakStatus.On).ToList();

    private static void AddLandblock(Player player)
    {
        if (!MayInvite(player)) return;
        var f = player.Fellowship;
        if (f.IsLocked) { player.SendMessage("Your fellowship is locked."); return; }
        if (f.GetFellowshipMembers().Count >= Fellowship.MaxFellows) { player.SendMessage("Your fellowship is full."); return; }

        // Each invitation is a window on someone's screen.
        var last = invitedAll.GetOrCreateValue(player);
        if (DateTime.UtcNow - last.Value < InviteAllEvery) { player.SendMessage("You just invited everyone nearby. Wait a few seconds."); return; }

        int invited = 0;
        foreach (var other in Nearby(player))
        {
            // Those who can't or don't want to be asked are passed over without a word for each.
            if (other.Fellowship is not null || other.IsOlthoiPlayer || other.GetCharacterOption(CharacterOption.IgnoreFellowshipRequests)
                || other.SquelchManager.Squelches.Contains(player) || other.ConfirmationManager.confirmations.ContainsKey(ConfirmationType.Fellowship)) continue;
            if (f.GetFellowshipMembers().Count >= Fellowship.MaxFellows) break;
            if (Invite(player, other)) invited++;
        }
        if (invited > 0) last.Value = DateTime.UtcNow;
        player.SendMessage(invited == 0 ? "There is no one nearby to invite." : $"You invite {invited} nearby.");
    }

    private static void Join(Player player, string rest)
    {
        if (rest == "") { player.SendMessage("Usage: /fship join <player> [password]"); return; }
        if (!CanStartOrJoin(player)) return;

        // Names have spaces, so the last word is a password only when the whole isn't someone's name.
        string? word = null;
        var other = PlayerManager.GetOnlinePlayer(rest);
        if (other is null && rest.LastIndexOf(' ') is > 0 and var space)
        {
            other = PlayerManager.GetOnlinePlayer(rest[..space].TrimEnd());
            word = rest[(space + 1)..];
        }
        if (other is null) player.SendMessage("That player is not online.");
        else if (other.Fellowship is not { } f) player.SendMessage($"{other.Name} is not in a fellowship.");
        else TryJoin(player, f, word);
    }

    private static void TryJoin(Player player, Fellowship f, string? word, bool nearby = false)
    {
        var members = f.GetFellowshipMembers();
        if (f.IsLocked) player.SendMessage($"{f.FellowshipName} is locked.");
        else if (!f.Open && !nearby) player.SendMessage($"{f.FellowshipName} is closed: {LeaderOf(f, members)} has to invite you, or use /fship joinlandblock near them.");
        else if (members.Count >= Fellowship.MaxFellows) player.SendMessage($"{f.FellowshipName} is full.");
        else if (PasswordOf(f) is { } password && password != word) player.SendMessage(word is null ? $"{f.FellowshipName} needs a password." : "That is not the password.");
        else if (player.IsBusy && PropertyManager.GetBool("fellow_busy_no_recruit").Item) player.SendMessage("You are busy.");
        else
        {
            // Joining as one's own inviter: the bow is the joiner's, not that of a leader in the middle of something.
            player.Fellowship = f;
            f.AddConfirmedMember(player, player, true);
            player.SendMessage($"You join {f.FellowshipName}.");
        }
    }

    private static List<(Fellowship F, Dictionary<uint, Player> Members)> Joinable(IEnumerable<Player> players, bool closedToo = false) =>
        players.Select(p => p.Fellowship).Where(f => f is { IsLocked: false } && (f.Open || closedToo)).Distinct()
            .Select(f => (F: f, Members: f.GetFellowshipMembers())).Where(x => x.Members.Count is > 0 && x.Members.Count < Fellowship.MaxFellows)
            .OrderByDescending(x => x.Members.Count).ToList();

    private static void JoinLandblock(Player player, string word)
    {
        if (!CanStartOrJoin(player)) return;
        var all = Joinable(Nearby(player), closedToo: true);
        // With a password, the ones it opens come first.
        var f = (word == "" ? null : all.FirstOrDefault(x => PasswordOf(x.F) == word).F) ?? all.FirstOrDefault(x => PasswordOf(x.F) is null).F;
        if (f is not null) TryJoin(player, f, word, nearby: true);
        else player.SendMessage(all.Count == 0 ? "There is no fellowship nearby to join." : word == "" ? "The fellowships nearby need a password." : "That is not the password.");
    }

    private static void List(Player player)
    {
        var all = Joinable(PlayerManager.GetAllOnline());
        player.SendMessage(all.Count == 0 ? "There are no open fellowships." : "Open fellowships:\n" + string.Join("\n", all.Select(x =>
            $"  {x.F.FellowshipName}, led by {LeaderOf(x.F, x.Members)}: {x.Members.Count} of {Fellowship.MaxFellows}{(PasswordOf(x.F) is null ? "" : ", password")}")));
    }

    private static void Password(Player player, string word)
    {
        if (!Leads(player)) return;
        var f = player.Fellowship;
        if (word == "")
            player.SendMessage(PasswordOf(f) is { } now ? $"The join password is \"{now}\"." : "There is no join password. /fship password <word> sets one.");
        else if (word.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            passwords.Remove(f);
            player.SendMessage("Joining needs no password now.");
        }
        else if (word.Contains(' ') || word.Length > MaxPassword)
            player.SendMessage($"The password must be one word, {MaxPassword} letters at most.");
        else
        {
            passwords.AddOrUpdate(f, word);
            player.SendMessage($"The join password is \"{word}\". Never use your account password." + (f.Open ? "" : " The fellowship is closed, so it only works for /fship joinlandblock until you use /fship open."));
        }
    }
}
