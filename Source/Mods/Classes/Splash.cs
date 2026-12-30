namespace Classes;

/// <summary>Hits that reach monsters near the one that was struck.</summary>
public static class Splash
{
    /// <summary>What a weapon hit on this thread is multiplied by; null outside a splash.</summary>
    [ThreadStatic] public static float? Share;

    /// <summary>A hit of our own is being dealt on this thread, and must not spread again.</summary>
    [ThreadStatic] public static bool Spreading;

    /// <summary>Landblock groups can run at the same time. Something in another group isn't ours to touch.</summary>
    public static bool SameGroup(WorldObject a, WorldObject b) => a?.CurrentLandblock is { } x && b?.CurrentLandblock is { } y
        && (!LandblockManager.CurrentlyTickingLandblockGroupsMultiThreaded || x.CurrentLandblockGroup == y.CurrentLandblockGroup);

    public static bool CanHit(Creature attacker, Creature target) =>
        target is not (null or Player or Pet) && target != attacker && target.IsAlive && target.Attackable && !target.Invincible && !target.Teleporting && !target.Visibility
        && attacker.CanDamage(target) && (attacker is not Player player || player.CheckPKStatusVsTarget(target, null) is null) && SameGroup(attacker, target);

    /// <summary>The closest monsters to <paramref name="center"/> that the attacker could hit, leaving out those behind a wall.</summary>
    public static List<Creature> Nearby(Creature attacker, WorldObject center, float range, int count, Func<Creature, bool> also = null)
    {
        var found = new List<Creature>();
        if (count <= 0 || attacker.PhysicsObj is null || center.PhysicsObj is null) return found;
        // Monsters and pets only keep track of what they could fight.
        var seen = attacker is Player ? attacker.PhysicsObj.ObjMaint.GetVisibleObjectsValuesOfTypeCreature() : attacker.PhysicsObj.ObjMaint.GetVisibleTargetsValuesOfTypeCreature();
        foreach (var (monster, distance) in seen.Where(x => x != center && x.PhysicsObj is not null && CanHit(attacker, x) && (also is null || also(x)))
            .Select(x => (x, (float)center.PhysicsObj.get_distance_to_object(x.PhysicsObj, true))).Where(x => x.Item2 <= range).OrderBy(x => x.Item2))
        {
            // The sight test starts outside the first body, so it can't judge those that touch.
            if (distance > 1 && !center.IsDirectVisible(monster)) continue;
            found.Add(monster);
            if (found.Count == count) break;
        }
        return found;
    }

    /// <summary>The same spell, worked out against each monster by the server's own rules: resisting, criticals, resistances and ratings.</summary>
    public static void Magic(SpellProjectile spell, Creature struck, int count, float share, float range)
    {
        if (Spreading || spell.ProjectileSource is not Creature caster) return;
        Spreading = true;
        try
        {
            foreach (var monster in Nearby(caster, struck, range, count))
            {
                bool critical = false, defended = false, overpower = false;
                if (spell.CalculateDamage(caster, monster, ref critical, ref defended, ref overpower) is { } damage)
                {
                    if (spell.Spell.TargetEffect != 0)
                        monster.EnqueueBroadcast(new GameMessageScript(monster.Guid, spell.Spell.TargetEffect, spell.Spell.Formula.Scale));
                    spell.DamageTarget(monster, damage * share, critical, defended, overpower);
                }
                // As for the first target, resisted or not.
                (caster as Player)?.OnAttackMonster(monster);
            }
        }
        finally { Spreading = false; }
    }

    /// <summary>The same blow or arrow, rolled against each monster by the server's own rules.</summary>
    public static void Weapon(Player player, Creature struck, WorldObject damageSource, int count, float share, float range)
    {
        if (Spreading) return;
        Spreading = true;
        Share = share;
        try
        {
            foreach (var monster in Nearby(player, struck, range, count)) player.DamageTarget(monster, damageSource);
        }
        finally { Spreading = false; Share = null; }
    }
}
