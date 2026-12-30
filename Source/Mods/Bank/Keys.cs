using ACE.Database;
using ACE.Server.Factories;

namespace Bank;

/// <summary>
/// Banks keys by the uses they have left. Uses never appear or vanish: keys come back out full,
/// and the last one holds what remains.
/// </summary>
public static class Keys
{
    private static int FullUses(BankItem key) =>
        Math.Max(1, DatabaseManager.World.GetCachedWeenie(key.Id)?.GetProperty(PropertyInt.MaxStructure) ?? 1);

    private static string Uses(long uses) => $"{uses:N0} use{(uses == 1 ? "" : "s")}";

    public static string Describe(Player player, BankItem key)
    {
        long uses = player.GetBanked(key.Prop);
        int full = FullUses(key);
        string banked = $"{(uses + full - 1) / full:N0} banked";
        if (full > 1 && uses > 0) banked += $" ({Uses(uses)})";
        return $"{banked}, {player.GetNumInventoryItemsOfWCID(key.Id):N0} held";
    }

    public static void Deposit(Player player, BankItem key, int amount)
    {
        long uses = 0;
        int taken = 0;
        foreach (var item in player.GetInventoryItemsOfWCID(key.Id))
        {
            if (taken >= amount) break;
            // No count means it never runs out, which the bank can't hold.
            int left = item.Structure ?? 0;
            if (left <= 0 || item.GetProperty(PropertyBool.UnlimitedUse) == true) continue;
            if (!player.TryConsumeFromInventoryWithNetworking(item)) continue;
            player.IncBanked(key.Prop, left);
            uses += left;
            taken++;
        }
        player.SendMessage(taken == 0
            ? $"You have no {key.Name} to deposit."
            : $"Deposited {taken:N0} {key.Name} with {Uses(uses)}. {Describe(player, key)}");
    }

    public static void Withdraw(Player player, BankItem key, int amount)
    {
        int full = FullUses(key), given = 0;
        long uses = 0;
        bool noRoom = false;
        while (given < amount && player.GetBanked(key.Prop) > 0)
        {
            int left = (int)Math.Min(full, player.GetBanked(key.Prop));
            var item = WorldObjectFactory.CreateNewWorldObject(key.Id);
            if (item is null) break;
            item.Structure = (ushort)left;
            if (!player.TryCreateInInventoryWithNetworking(item))
            {
                item.Destroy();
                noRoom = true;
                break;
            }
            player.IncBanked(key.Prop, -left);
            uses += left;
            given++;
        }
        string result = given == 0 ? "" : $"Withdrew {given:N0} {key.Name} with {Uses(uses)}. {Describe(player, key)}";
        if (noRoom) result += $"{(given == 0 ? "" : "\n")}You have no room for {(given == 0 ? "that" : "more")}.";
        player.SendMessage(result != "" ? result : $"You have no {key.Name} banked.");
    }
}
