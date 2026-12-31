namespace TownHunts;

public static class Rewards
{
    private static readonly (int Value, uint Weenie)[] notes =
        { (250_000, 20630), (200_000, 20629), (150_000, 20628), (100_000, 2627), (50_000, 2626), (10_000, 2625), (5_000, 2624), (1_000, 2623), (500, 2622), (100, 2621) };

    public static List<WorldObject> Notes(int pyreals)
    {
        var given = new List<WorldObject>();
        foreach (var (value, weenie) in notes)
        {
            int count = pyreals / value;
            if (count == 0) continue;
            pyreals -= count * value;
            while (count > 0 && WorldObjectFactory.CreateNewWorldObject(weenie) is { } note)
            {
                int stack = Math.Min(count, note.MaxStackSize ?? 1);
                if (stack > 1) note.SetStackSize(stack);
                given.Add(note);
                count -= stack;
            }
        }
        return given;
    }

    /// <summary>Bound to the character: it can't be sold, traded, dropped, salvaged or lost on death.</summary>
    private static void Bind(WorldObject item)
    {
        item.Value = 0;
        item.IsSellable = false;
        item.Attuned = AttunedStatus.Attuned;
        item.Bonded = BondedStatus.Bonded;
        item.ItemWorkmanship = null;
        item.MaterialType = null;
    }

    private static void Require(WorldObject item, int level)
    {
        item.WieldRequirements = level > 1 ? WieldRequirement.Level : WieldRequirement.Invalid;
        item.WieldSkillType = level > 1 ? 1 : null;
        item.WieldDifficulty = level > 1 ? level : null;
        item.ItemDifficulty = null;
    }

    private static void Enchant(WorldObject item, int level, IEnumerable<SpellId> spells, IEnumerable<SpellId> extra = null)
    {
        foreach (var spell in spells.Select(x => SpellLevelProgression.GetSpellLevels(x) is { } levels ? levels[Math.Clamp(level, 1, levels.Count) - 1] : x).Concat(extra ?? []))
            item.Biota.GetOrAddKnownSpell((int)spell, item.BiotaDatabaseLock, out _);
        item.UiEffects = (item.UiEffects ?? UiEffects.Undef) | UiEffects.Magical;
        item.ItemSpellcraft = 50 * level;
        item.ItemMaxMana = item.ItemCurMana = Mod.Settings.Armor.Mana;
        item.ManaRate = -Mod.Settings.Armor.ManaPerSecond;
    }

    public static WorldObject Armor(Hunt hunt, uint weenie)
    {
        if (WorldObjectFactory.CreateNewWorldObject(weenie) is not { } piece) return null;
        var settings = Mod.Settings.Armor;
        piece.Name = $"{hunt.ArmorPrefix} {piece.Name}".Trim();
        piece.LongDesc = $"Earned on the {hunt.Town} hunt.";
        piece.ArmorLevel = hunt.ArmorLevel;
        piece.EncumbranceVal = (int)((piece.EncumbranceVal ?? 0) * settings.Burden);
        Require(piece, hunt.Level);
        var spells = settings.Spells.GetValueOrDefault(weenie) ?? new();
        Enchant(piece, hunt.SpellLevel, spells.Prepend(SpellId.Impenetrability1), hunt.Cantrips ? spells.Where(settings.Cantrips.ContainsKey).Select(x => settings.Cantrips[x]) : null);
        Bind(piece);
        return piece;
    }

    /// <summary>The melee skill the character has put the most into.</summary>
    public static Skill BestMelee(Player player) => new[] { Skill.HeavyWeapons, Skill.LightWeapons, Skill.FinesseWeapons }
        .MaxBy(x => player.GetCreatureSkill(x) is { } skill ? ((int)skill.AdvancementClass, (int)skill.Base) : default);

    public static WorldObject Weapon(WeaponKind kind, DamageType element, Skill melee)
    {
        if (!kind.Elements.TryGetValue(element, out uint weenie) || WorldObjectFactory.CreateNewWorldObject(weenie) is not { } weapon) return null;
        var settings = Mod.Settings.Weapon;
        bool caster = kind.Skill is Skill.WarMagic or Skill.VoidMagic or Skill.LifeMagic, launcher = kind.Skill == Skill.MissileWeapons;
        weapon.Name = $"Hunter's {weapon.Name}";
        weapon.LongDesc = "Given to those who finish their first hunt.";
        weapon.W_DamageType = element;
        if (caster) weapon.ElementalDamageMod = kind.Multiplier;
        else
        {
            var skill = kind.Skill == Skill.None ? melee : kind.Skill;
            weapon.SetProperty(PropertyInt.WeaponSkill, (int)skill);
            weapon.WeaponOffense = settings.Offense;
            if (launcher) weapon.DamageMod = kind.Multiplier;
            else weapon.Damage = skill is Skill.LightWeapons or Skill.FinesseWeapons ? kind.LessDamage : kind.Damage;
        }
        weapon.WeaponDefense = settings.Defense;
        weapon.CriticalFrequency = caster ? settings.CasterBitingStrike : settings.BitingStrike;

        var rend = WorldObject.GetRendDamageType(element);
        weapon.SetProperty(PropertyInt.ImbuedEffect, (int)rend);
        if (RecipeManager.IconUnderlay.TryGetValue(rend, out uint underlay)) weapon.IconUnderlayId = underlay;
        weapon.ResistanceModifierType = element;
        weapon.ResistanceModifier = settings.Rend;

        Require(weapon, settings.Level);
        Enchant(weapon, settings.SpellLevel, caster ? [SpellId.SpiritDrinkerSelf1, SpellId.HermeticLinkSelf1, SpellId.DefenderSelf1]
            : launcher ? [SpellId.BloodDrinkerSelf1, SpellId.SwiftKillerSelf1, SpellId.DefenderSelf1]
            : [SpellId.BloodDrinkerSelf1, SpellId.HeartSeekerSelf1, SpellId.SwiftKillerSelf1, SpellId.DefenderSelf1]);
        Bind(weapon);
        return weapon;
    }

    /// <summary>A share of what the character's level takes, no more than for a level a little above the hunt's.</summary>
    public static long Xp(Player player, Hunt hunt, bool first)
    {
        int level = Math.Min(player.Level ?? 1, hunt.Level + Mod.Settings.XpLevelsAbove);
        return (long)(player.GetXPBetweenLevels(level, level + 1) * (first ? Mod.Settings.FirstXp : Mod.Settings.RepeatXp));
    }

    /// <summary>All of it or nothing: with no room, nothing is given and the character is told why.</summary>
    public static bool Give(Player player, List<WorldObject> items)
    {
        if (!player.CanAddToInventory(items, out bool heavy, out bool full))
        {
            foreach (var item in items) item.Destroy();
            player.SendMessage(heavy && !full ? "You carry too much for the reward. Put something down and come back."
                : $"You need {items.Count} free place{(items.Count == 1 ? "" : "s")} in your packs for the reward. Make room and come back.");
            return false;
        }
        foreach (var item in items)
        {
            if (player.TryCreateInInventoryWithNetworking(item)) player.SendMessage($"You receive {(item.StackSize > 1 ? $"{item.StackSize} {item.GetPluralName()}" : item.Name)}.");
            else ModManager.Log($"TownHunts: {player.Name} couldn't be given {item.Name}", ModManager.LogLevel.Error);
        }
        return true;
    }
}
