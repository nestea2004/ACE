namespace Classes;

/// <summary>The places all damage passes through. Each class's part is in its own method.</summary>
[HarmonyPatch]
public static class Damage
{
    private static Settings S => Mod.Settings;

    [HarmonyPostfix, HarmonyPatch(typeof(SpellProjectile), nameof(SpellProjectile.DamageTarget))]
    private static void SpellHit(SpellProjectile __instance, Creature target) => Mod.Safely("spell hit", () =>
    {
        if (target is Player) return;
        if (__instance.ProjectileSource is Fae fae)
        {
            if (fae.Tier >= S.Warlock.ExtraMonsterAtTier) Splash.Magic(__instance, target, 1, 1, S.Warlock.Range);
            if (!Splash.Spreading) fae.PetOnAttackMonster(target);
        }
        if (__instance.ProjectileSource is not Player player) return;
        if (Fae.Elements.ContainsKey(__instance.Spell.DamageType)) Companions.Of(player).Element = __instance.Spell.DamageType;
        Elementalist(__instance, player, target);
    });

    private static void Elementalist(SpellProjectile hit, Player player, Creature target)
    {
        if (Splash.Spreading || hit.FromProc || hit.Spell.School != MagicSchool.WarMagic || hit.SpellType is not (ProjectileSpellType.Bolt or ProjectileSpellType.Arc)
            || !S.Elementalist.Elements.Contains(hit.Spell.DamageType) || !Tiers.Is(player, ClassId.Elementalist, out int tier)) return;
        Splash.Magic(hit, target, Tiers.Step(S.Elementalist.Extra, tier), Tiers.Climb(S.Elementalist.Damage, tier), S.Elementalist.Range);
    }
}
