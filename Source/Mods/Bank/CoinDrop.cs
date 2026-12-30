namespace Bank;

/// <summary>Pyreals lost on death: capped, only ever from those held, and (if turned on) thrown from the corpse in piles.</summary>
[HarmonyPatch]
internal class CoinDrop
{
    private static readonly PropertyBool Explodes = (PropertyBool)39998;

    [CommandHandler("gottagofast", AccessLevel.Player, CommandHandlerFlag.RequiresWorld)]
    public static void HandleToggle(Session session, params string[] parameters)
    {
        if (session.Player is not { } player) return;
        bool on = !(player.GetProperty(Explodes) ?? true);
        player.SetProperty(Explodes, on);
        player.SendMessage($"Your pyreals {(on ? "explode" : "don't explode")} on death.{(PatchClass.Settings.CoinExplosion ? "" : " (Turned off on this server.)")}");
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Player), nameof(Player.GetNumCoinsDropped))]
    public static void PostGetNumCoinsDropped(Player __instance, ref int __result)
    {
        if (PatchClass.Settings is not { } settings || __result <= 0) return;
        // The server halves CoinValue, which counts the bank when vendors use it: go by what is held.
        __result = (int)Math.Min(int.MaxValue, __instance.HeldPyreals() / 2);
        if (settings.MaxCoinsDropped >= 0) __result = Math.Min(__result, settings.MaxCoinsDropped);
        if (__result == 0 || !settings.CoinExplosion || __instance.GetProperty(Explodes) == false) return;

        var taken = __instance.SpendCurrency(Player.coinStackWcid, (uint)__result);
        if (taken is null) return;
        int coins = taken.Sum(x => x.Value ?? 0);
        foreach (var stack in taken) stack.Destroy();
        Explode(__instance, coins, settings);
        __result = 0;
    }

    /// <summary>Throws exactly <paramref name="coins"/> pyreals about; what the last pile can't hold goes in more piles.</summary>
    private static void Explode(Player player, int coins, Settings settings)
    {
        var at = player.PhysicsObj.Position.ACEPosition();
        var moving = player.PhysicsObj.Velocity;
        int size = Math.Max(settings.PileValue, (int)Math.Ceiling(coins / (double)Math.Max(1, settings.MaxPiles)));
        for (int i = 1; coins > 0; i++)
        {
            if (WorldObjectFactory.CreateNewWorldObject(Player.coinStackWcid) is not { } pile) return;
            int amount = Math.Clamp(Math.Min(coins, size), 1, pile.MaxStackSize ?? 1);
            coins -= amount;
            pile.SetStackSize(amount);
            pile.Location = new Position(at);
            pile.InitPhysicsObj();
            double radius = Math.Sqrt(i) * settings.ExplosionVelocity, angle = i * Math.PI / 6;
            pile.PhysicsObj.Velocity = moving + new Vector3((float)(radius * Math.Cos(angle)), (float)(radius * Math.Sin(angle)), (float)ThreadSafeRandom.Next(0f, settings.ExplosionVelocity));
            pile.EnterWorld();
        }
    }
}
