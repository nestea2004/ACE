namespace Classes;

/// <summary>
/// The places all damage passes through: weapon hits are worked out in DamageEvent and dealt to monsters by Player.DamageTarget,
/// spell projectiles in SpellProjectile.DamageTarget. Each class's part is in its own method, and none of it touches player against player.
/// </summary>
[HarmonyPatch]
public static class Damage
{
    private static Settings S => Mod.Settings;

    // ---- Any weapon, claw or arrow: monsters', pets' and players' alike.

    [HarmonyPostfix, HarmonyPatch(typeof(DamageEvent), nameof(DamageEvent.CalculateDamage))]
    private static void Weapon(DamageEvent __result, Creature attacker, Creature defender) => Mod.Safely("weapon damage", () =>
    {
        if (__result is null || attacker is null || defender is null || attacker is Player && defender is Player) return;
        if (attacker is Player player)
        {
            if (Splash.Share is { } share) __result.Damage *= share;
            if (__result.HasDamage) Rogue.Critical(__result, player);
            return;
        }
        if (attacker is Fae { Kind: FaeKind.Warden } warden) Draw(warden);
        if (attacker is CombatPet pet)
        {
            if (__result.HasDamage) __result.Damage *= Summoner.HitMod(pet, defender, __result.DamageType);
            return;
        }
        if (__result.HasDamage) __result.Damage *= TakenMod(defender);
        if (defender is Player struck)
        {
            Guardian.Hold(struck, attacker);
            Companions.Fighting(struck);
        }
    });

    /// <summary>What a monster's hit is multiplied by because of who it lands on.</summary>
    private static float TakenMod(Creature defender) => defender switch { CombatPet pet => Summoner.TakenMod(pet), Player player => Guardian.TakenMod(player), _ => 1 };

    private static void Draw(Fae warden)
    {
        foreach (var monster in Splash.Nearby(warden, warden, S.Warlock.Range, 10).Where(x => !Hold.IsHeld(x))) Hold.Take(monster, warden, 10);
    }

    // ---- A player's weapon hit on a target.

    [HarmonyPrefix, HarmonyPatch(typeof(Player), nameof(Player.DamageTarget))]
    private static void Before(Creature target, out uint __state) => __state = target.Health.Current;

    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.DamageTarget))]
    private static void WeaponHit(Player __instance, Creature target, WorldObject damageSource, DamageEvent __result, uint __state) => Mod.Safely("weapon hit", () =>
    {
        if (__result is null || !__result.HasDamage || target is Player) return;
        var id = Tiers.Of(__instance);
        if (id == ClassId.None) return;
        int tier = Tiers.Tier(__instance);
        if (tier == 0) return;
        if (Fae.Elements.ContainsKey(__result.DamageType)) Companions.Of(__instance).Element = __result.DamageType;
        bool missile = damageSource?.ProjectileSource is not null;
        switch (id)
        {
            case ClassId.Ranger when missile:
                Splash.Weapon(__instance, target, damageSource, Tiers.Step(S.Ranger.Extra, tier), Tiers.Climb(S.Ranger.Damage, tier), S.Ranger.Range);
                break;
            case ClassId.BloodLord when !missile:
                // No more than the monster had left.
                Fae.Heal(__instance, Math.Min(__result.Damage, __state) * Tiers.Climb(S.BloodLord.Heal, tier));
                // Two-handed weapons have a sweep of their own.
                if (!__instance.TwoHandedCombat)
                    Splash.Weapon(__instance, target, damageSource, Tiers.Step(S.BloodLord.Extra, tier), Tiers.Climb(S.BloodLord.Damage, tier), S.BloodLord.Range);
                break;
            case ClassId.Guardian:
                Guardian.Hold(__instance, target);
                break;
        }
    });

    // ---- Spell projectiles.

    [HarmonyPrefix, HarmonyPatch(typeof(SpellProjectile), nameof(SpellProjectile.DamageTarget))]
    private static void SpellLanding(SpellProjectile __instance, Creature target, ref float damage)
    {
        float mod = 1;
        Mod.Safely("spell damage", () =>
        {
            if (__instance.ProjectileSource is not Creature source || source is Player || target is null) return;
            mod = source is CombatPet pet ? Summoner.HitMod(pet, target, __instance.Spell.DamageType) : TakenMod(target);
        });
        damage *= mod;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SpellProjectile), nameof(SpellProjectile.DamageTarget))]
    private static void SpellHit(SpellProjectile __instance, Creature target) => Mod.Safely("spell hit", () =>
    {
        if (target is Player)
        {
            if (__instance.ProjectileSource is not Creature caster || caster is Player or Pet) return;
            Guardian.Hold((Player)target, caster);
            Companions.Fighting((Player)target);
            return;
        }
        if (__instance.ProjectileSource is Fae fae)
        {
            fae.PetOnAttackMonster(target);
            if (fae.Tier >= S.Warlock.ExtraMonsterAtTier) Splash.Magic(__instance, target, 1, 1, S.Warlock.Range);
            return;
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
