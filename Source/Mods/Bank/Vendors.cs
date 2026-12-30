namespace Bank;

/// <summary>
/// Vendors take banked money and items first. The server's own checks and purchase stay in charge:
/// these patches only make banked amounts count there, and take them when a purchase is paid for.
/// </summary>
[HarmonyPatchCategory(nameof(Vendors))]
public class Vendors
{
    // The alternate currency a vendor is checking a purchase in, on this thread; 0: none.
    [ThreadStatic] private static uint _checking;

    private static BankItem Banked(uint wcid) => PatchClass.Settings.Items.FirstOrDefault(x => x.Id == wcid);

    /// <summary>What the client and vendors take a player's pyreals to be: held and banked.</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Player), nameof(Player.UpdateCoinValue), new Type[] { typeof(bool) })]
    public static bool PreUpdateCoinValue(bool sendUpdateMessageIfChanged, Player __instance)
    {
        int coins = (int)Math.Min(int.MaxValue, __instance.GetCash() + __instance.HeldPyreals());
        bool changed = __instance.CoinValue != coins;
        __instance.CoinValue = coins;
        if (sendUpdateMessageIfChanged && changed)
            __instance.Session.Network.EnqueueSend(new GameMessagePrivateUpdatePropertyInt(__instance, PropertyInt.CoinValue, coins));
        return false;
    }

    /// <summary>The alternate currency shown in the vendor's window includes what is banked.</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameEventApproachVendor), MethodType.Constructor, new Type[] { typeof(Session), typeof(Vendor), typeof(uint) })]
    public static void PreApproachVendor(Session session, Vendor vendor, ref uint altCurrencySpent)
    {
        if (vendor.AlternateCurrency is { } wcid && Banked(wcid) is { } item)
            altCurrencySpent += (uint)Math.Clamp(session.Player.GetBanked(item.Prop), 0, int.MaxValue);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(Vendor), nameof(Vendor.BuyItems_ValidateTransaction))]
    public static void PreValidate(Vendor __instance) => _checking = __instance.AlternateCurrency ?? 0;

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(Vendor), nameof(Vendor.BuyItems_ValidateTransaction))]
    public static void EndValidate() => _checking = 0;

    /// <summary>The purchase was accepted: from here counts are of what is held again.</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Player), nameof(Player.FinalizeBuyTransaction))]
    public static void PreFinalize() => _checking = 0;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Container), nameof(Container.GetNumInventoryItemsOfWCID))]
    public static void PostCount(Container __instance, uint weenieClassId, ref int __result)
    {
        if (_checking != 0 && weenieClassId == _checking && __instance is Player player && Banked(weenieClassId) is { } item)
            __result = (int)Math.Min(int.MaxValue, __result + Math.Max(0, player.GetBanked(item.Prop)));
    }

    /// <summary>
    /// Pays from the bank first and leaves the rest to the server. Only a purchase destroys what it takes;
    /// pyreals dropped on death (destroy is false) come from those held, never from the bank.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Player), nameof(Player.SpendCurrency), new Type[] { typeof(uint), typeof(uint), typeof(bool) })]
    public static bool PreSpendCurrency(uint currentWcid, ref uint amount, bool destroy, Player __instance, ref List<WorldObject> __result)
    {
        if (!destroy || currentWcid == 0 || amount == 0) return true;
        bool pyreals = currentWcid == Player.coinStackWcid;
        var item = pyreals ? null : Banked(currentWcid);
        if (!pyreals && item is null) return true;

        long banked = pyreals ? __instance.GetCash() : __instance.GetBanked(item.Prop);
        uint used = (uint)Math.Clamp(banked, 0, amount);
        if (used == 0) return true;
        if (pyreals) __instance.IncCash(-(long)used);
        else __instance.IncBanked(item.Prop, -(long)used);
        __instance.SendMessage($"Used {used:N0} {(pyreals ? "pyreals" : item.Name)} from bank of the {amount:N0} needed. {banked - used:N0} remaining.");
        amount -= used;
        if (amount > 0) return true;
        __result = new();
        return false;
    }
}
