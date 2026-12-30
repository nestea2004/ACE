namespace Classes;

public sealed class RangerSettings
{
    public float Range { get; set; } = 6;
    public int[] Extra { get; set; } = { 2, 3, 4, 5, 6 };
    public float[] Damage { get; set; } = { 0.5f, 0.6f, 0.7f, 0.8f, 1f };
}

public sealed class BloodLordSettings
{
    public float Range { get; set; } = 4;
    public int[] Extra { get; set; } = { 1, 2, 2, 3, 3 };
    public float[] Damage { get; set; } = { 0.5f, 0.6f, 0.7f, 0.8f, 1f };
    /// <summary>Of the damage dealt, how much comes back as health.</summary>
    public float[] Heal { get; set; } = { 0.02f, 0.04f, 0.06f, 0.08f, 0.1f };
}

public sealed class RogueSettings
{
    public float[] AttackSpeed { get; set; } = { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f };
    /// <summary>The server's own limit is 2.</summary>
    public float MaxAnimationSpeed { get; set; } = 3;
    /// <summary>A critical hit from the front counts as a sneak attack for this much more damage.</summary>
    public float[] SneakOnCritical { get; set; } = { 0.1f, 0.15f, 0.2f, 0.25f, 0.3f };
}

public sealed class GuardianSettings
{
    public float[] Resist { get; set; } = { 0.04f, 0.08f, 0.12f, 0.16f, 0.2f };
    /// <summary>Of the damage taken in melee, how much the attacker takes back.</summary>
    public float[] Thorns { get; set; } = { 0.1f, 0.15f, 0.2f, 0.25f, 0.3f };
    /// <summary>The chance, at each hit given or taken, that a monster fights only the Guardian for HoldSeconds.</summary>
    public float[] HoldChance { get; set; } = { 0.5f, 0.6f, 0.7f, 0.85f, 1f };
    public float HoldSeconds { get; set; } = 10;
    public float HoldRange { get; set; } = 6;
    /// <summary>Monsters nearby that are held along with the one that was hit.</summary>
    public int[] HoldExtra { get; set; } = { 1, 2, 3, 4, 6 };
}

public sealed class TreasureHunterSettings
{
    public float[] Luminance { get; set; } = { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f };
    public float[] ExtraItemChance { get; set; } = { 0.02f, 0.04f, 0.06f, 0.08f, 0.1f };
}

[HarmonyPatch]
public static class Rogue
{
    private static bool Fights(Player player, out int tier)
    {
        tier = 0;
        return Tiers.Of(player) == ClassId.Rogue && player.GetEquippedMeleeWeapon() is { WeaponSkill: Skill.FinesseWeapons } && Tiers.Is(player, ClassId.Rogue, out tier);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Creature), nameof(Creature.GetAnimSpeed))]
    private static void Faster(Creature __instance, ref float __result)
    {
        if (__instance is not Player player) return;
        float speed = __result;
        Mod.Safely("attack speed", () =>
        {
            if (Fights(player, out int tier))
                speed = Math.Max(speed, Math.Min(speed * (1 + Tiers.Climb(Mod.Settings.Rogue.AttackSpeed, tier)), Mod.Settings.Rogue.MaxAnimationSpeed));
        });
        __result = speed;
    }

    public static void Critical(DamageEvent hit, Player player)
    {
        // A real sneak attack has its bonus already.
        if (!hit.IsCritical || hit.CombatType != CombatType.Melee || hit.SneakAttackMod > 1 || !Fights(player, out int tier)) return;
        float more = 1 + Tiers.Climb(Mod.Settings.Rogue.SneakOnCritical, tier);
        hit.Damage *= more;
        // The server tells the player "Sneak Attack!" by this.
        hit.SneakAttackMod = more;
    }
}

[HarmonyPatch]
public static class Guardian
{
    private static GuardianSettings G => Mod.Settings.Guardian;

    public static float TakenMod(Player player) => Tiers.Is(player, ClassId.Guardian, out int tier) ? 1 - Tiers.Climb(G.Resist, tier) : 1;

    public static void Hold(Player player, Creature monster)
    {
        if (!Tiers.Is(player, ClassId.Guardian, out int tier)) return;
        float chance = Tiers.Climb(G.HoldChance, tier);
        foreach (var one in Splash.Nearby(player, monster, G.HoldRange, Tiers.Step(G.HoldExtra, tier), x => x.IsAwake && x.AttackTarget is not null).Prepend(monster))
            if (one.AttackTarget != player && ThreadSafeRandom.Next(0f, 1f) < chance || one.AttackTarget == player) Classes.Hold.Take(one, player, G.HoldSeconds);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Player), nameof(Player.TakeDamage), typeof(WorldObject), typeof(DamageType), typeof(float), typeof(BodyPart), typeof(bool), typeof(AttackConditions))]
    private static void Thorns(Player __instance, WorldObject source, DamageType damageType, int __result) => Mod.Safely("thorns", () =>
    {
        if (__result <= 0 || source is not Creature monster || !Tiers.Is(__instance, ClassId.Guardian, out int tier) || !Splash.CanHit(__instance, monster)) return;
        if (monster.PhysicsObj.get_distance_to_object(__instance.PhysicsObj, true) > 4) return;
        float back = __result * Tiers.Climb(G.Thorns, tier);
        if (back < 1) return;
        // After the monster's own attack is over, as this may kill it.
        monster.EnqueueAction(new ActionEventDelegate(() => Mod.Safely("thorns", () =>
        {
            if (!Splash.CanHit(__instance, monster)) return;
            uint taken = monster.TakeDamage(__instance, damageType, back);
            if (taken > 0) __instance.SendMessage($"Your thorns strike {monster.Name} for {taken} points.", ChatMessageType.CombatSelf);
        })));
    });
}

[HarmonyPatch]
public static class TreasureHunter
{
    [HarmonyPrefix, HarmonyPatch(typeof(Player), "AddLuminance")]
    private static void More(Player __instance, ref long amount, XpType xpType)
    {
        long more = amount;
        Mod.Safely("luminance", () =>
        {
            // Admin is also how the Bank mod hands back what was banked.
            if (more > 0 && xpType != XpType.Admin && Tiers.Is(__instance, ClassId.TreasureHunter, out int tier))
                more += (long)Math.Round(more * (double)Tiers.Climb(Mod.Settings.TreasureHunter.Luminance, tier));
        });
        amount = more;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Creature), "GenerateTreasure")]
    private static void Extra(Creature __instance, DamageHistoryInfo killer, Corpse corpse, List<WorldObject> __result) => Mod.Safely("extra item", () =>
    {
        if (__instance is Player || __instance.DeathTreasure is not { } treasure || killer?.TryGetPetOwnerOrAttacker() is not Player player || !Tiers.Is(player, ClassId.TreasureHunter, out int tier)
            || ThreadSafeRandom.Next(0f, 1f) >= Tiers.Climb(Mod.Settings.TreasureHunter.ExtraItemChance, tier)) return;
        if (LootGenerationFactory.CreateRandomLootObjects(treasure, TreasureItemCategory.MagicItem) is not { } item) return;
        if (corpse is null) __result.Add(item);
        else if (!corpse.TryAddToInventory(item)) { item.Destroy(); return; }
        player.SendMessage($"You find something extra: {item.Name}.", ChatMessageType.Broadcast);
    });
}
