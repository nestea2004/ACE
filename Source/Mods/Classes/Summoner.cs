namespace Classes;

/// <summary>For every pet on the server, whoever owns it. A Summoner adds to it.</summary>
public sealed class PetSettings
{
    /// <summary>Off the damage any pet takes, and more for each monster on it after the first.</summary>
    public float Resist { get; set; } = 0.25f;
    public float ResistPerExtraAttacker { get; set; } = 0.05f;
    public float ResistMax { get; set; } = 0.5f;
}

public sealed class SummonerSettings
{
    public float[] PetDamage { get; set; } = { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f };
    /// <summary>Added after ResistMax.</summary>
    public float[] PetResist { get; set; } = { 0.02f, 0.04f, 0.06f, 0.08f, 0.1f };
    /// <summary>With Life Magic specialized: the chance that a pet's hit leaves its target vulnerable to that kind of damage.</summary>
    public float[] VulnerabilityChance { get; set; } = { 0.1f, 0.15f, 0.2f, 0.25f, 0.3f };
}

public static class Summoner
{
    private static Settings S => Mod.Settings;

    public static float Resist(int attackers, float summoner) =>
        Math.Clamp(Math.Min(S.Pets.Resist + S.Pets.ResistPerExtraAttacker * Math.Max(0, attackers - 1), S.Pets.ResistMax) + summoner, 0, 0.95f);

    public static float TakenMod(CombatPet pet)
    {
        int on = pet.PhysicsObj?.ObjMaint.GetVisibleTargetsValuesOfTypeCreature().Count(x => x.AttackTarget == pet && x.IsAlive) ?? 1;
        return 1 - Resist(on, Tiers.Is(pet.P_PetOwner, ClassId.Summoner, out int tier) ? Tiers.Climb(S.Summoner.PetResist, tier) : 0);
    }

    /// <summary>What a pet's hit is multiplied by. May leave the target vulnerable as well.</summary>
    public static float HitMod(CombatPet pet, Creature target, DamageType type)
    {
        if (target is Player || !Tiers.Is(pet.P_PetOwner, ClassId.Summoner, out int tier)) return 1;
        var life = pet.P_PetOwner.GetCreatureSkill(Skill.LifeMagic, false);
        if (life?.AdvancementClass == SkillAdvancementClass.Specialized && ThreadSafeRandom.Next(0f, 1f) < Tiers.Climb(S.Summoner.VulnerabilityChance, tier)
            && Fae.Elements.FirstOrDefault(x => type.HasFlag(x.Key)).Value.Vulnerability is { } levels)
        {
            var spell = new Spell(levels[Math.Min(Fae.LevelFor((int)life.Current), levels.Count) - 1]);
            // Never in place of one as strong.
            if (!spell.NotFound && !Fae.Has(target, spell)) pet.HandleCastSpell(spell, target);
        }
        return 1 + Tiers.Climb(S.Summoner.PetDamage, tier);
    }
}
