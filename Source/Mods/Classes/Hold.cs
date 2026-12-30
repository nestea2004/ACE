namespace Classes;

/// <summary>Monsters told whom to fight. It lasts a few seconds, and only while they can see them.</summary>
[HarmonyPatch]
public static class Hold
{
    private sealed record Order(Creature Who, double Until);

    private static readonly ConditionalWeakTable<Creature, Order> held = new();

    public static bool Obeys(Creature monster) => monster is not (Player or Pet) && !monster.Tolerance.HasFlag(Tolerance.Monster) && !monster.Tolerance.HasFlag(Tolerance.Target);

    public static void Take(Creature monster, Creature who, double seconds)
    {
        if (!Obeys(monster) || !Splash.SameGroup(monster, who)) return;
        held.AddOrUpdate(monster, new Order(who, Time.GetUnixTime() + seconds));
        if (monster.IsAwake && monster.AttackTarget is not null && Valid(monster, who)) monster.AttackTarget = who;
    }

    public static bool IsHeld(Creature monster) => held.TryGetValue(monster, out var order) && order.Until > Time.GetUnixTime() && Valid(monster, order.Who);

    private static bool Valid(Creature monster, Creature who) => !who.IsDestroyed && who.IsAlive && !who.Teleporting && who.PhysicsObj is not null && Splash.SameGroup(monster, who) && monster.IsVisibleTarget(who);

    [HarmonyPostfix, HarmonyPatch(typeof(Creature), nameof(Creature.FindNextTarget))]
    private static void Choose(Creature __instance, ref bool __result)
    {
        bool kept = false;
        Mod.Safely("hold", () =>
        {
            if (!held.TryGetValue(__instance, out var order)) return;
            if (order.Until <= Time.GetUnixTime()) { held.Remove(__instance); return; }
            if (__instance.MonsterState == Creature.State.Return || !Valid(__instance, order.Who)) return;
            __instance.AttackTarget = order.Who;
            kept = true;
        });
        __result |= kept;
    }
}
