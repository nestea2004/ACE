using System.Collections.Concurrent;

namespace Classes;

public enum ClassId { None, Elementalist, Warlock, Summoner, Ranger, BloodLord, Rogue, Guardian, TreasureHunter }

public sealed record ClassInfo(ClassId Id, string Summary, Skill[] Skills, Func<int, string> Signature)
{
    public string Name => Tiers.NameOf(Id);
}

/// <summary>What a player is, and how far along. All of it is kept on the character.</summary>
public static class Tiers
{
    // The shard database takes any number here, and none of these is sent to clients.
    private const PropertyInt ClassProperty = (PropertyInt)39901, BoughtProperty = (PropertyInt)39902, TestProperty = (PropertyInt)39904;

    private static Settings S => Mod.Settings;

    public static string NameOf(ClassId id) => string.Concat(id.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? $" {c}" : $"{c}"));

    public static string Percent(float share) => $"{share * 100:0.#}%";

    public static readonly ClassInfo[] All =
    {
        new(ClassId.Elementalist, "Fire, blade and bludgeon war bolts and arcs burst onto nearby monsters.", new[] { Skill.WarMagic, Skill.MagicDefense },
            t => $"bolts and arcs hit {Step(S.Elementalist.Extra, t)} more monsters for {Percent(Climb(S.Elementalist.Damage, t))} damage"),
        new(ClassId.Warlock, "Life drains leap to nearby monsters, and Fae fight for you.", new[] { Skill.LifeMagic, Skill.MagicDefense },
            t => $"health drains reach {Step(S.Warlock.Extra, t)} more monster{(Step(S.Warlock.Extra, t) == 1 ? "" : "s")} for {Percent(Climb(S.Warlock.Damage, t))}, "
                + (t < S.Warlock.SecondFaeAtTier ? "one Fae" : "two Fae") + (t >= S.Warlock.QueenAtTier ? ", the Fae Queen" : "") + (t >= S.Warlock.ExtraMonsterAtTier ? ", Fae spells hit one more monster" : "")),
        new(ClassId.Summoner, "Your pets hit harder, last longer and leave monsters vulnerable.", new[] { Skill.Summoning, Skill.LifeMagic },
            t => $"pets deal {Percent(Climb(S.Summoner.PetDamage, t))} more damage and resist {Percent(Climb(S.Summoner.PetResist, t))} more, "
                + $"and with Life Magic specialized {Percent(Climb(S.Summoner.VulnerabilityChance, t))} of their hits leave a vulnerability"),
        new(ClassId.Ranger, "Arrows, bolts and thrown weapons split onto nearby monsters.", new[] { Skill.MissileWeapons, Skill.MissileDefense },
            t => $"missiles hit {Step(S.Ranger.Extra, t)} more monsters for {Percent(Climb(S.Ranger.Damage, t))} damage"),
        new(ClassId.BloodLord, "One-handed swings sweep through nearby monsters, and all melee damage heals you.", new[] { Skill.HeavyWeapons, Skill.MagicDefense },
            t => $"swings hit {Step(S.BloodLord.Extra, t)} more monster{(Step(S.BloodLord.Extra, t) == 1 ? "" : "s")} for {Percent(Climb(S.BloodLord.Damage, t))}, and heal {Percent(Climb(S.BloodLord.Heal, t))} of melee damage"),
        new(ClassId.Rogue, "Faster attacks with finesse weapons, and every critical hit is a sneak attack.", new[] { Skill.FinesseWeapons, Skill.DualWield },
            t => $"{Percent(Climb(S.Rogue.AttackSpeed, t))} faster attacks, and critical hits deal {Percent(Climb(S.Rogue.SneakOnCritical, t))} more"),
        new(ClassId.Guardian, "Takes less damage, holds monsters' attention, and strikes back.", new[] { Skill.Shield, Skill.MeleeDefense },
            t => $"{Percent(Climb(S.Guardian.Resist, t))} less damage from monsters, {Percent(Climb(S.Guardian.HoldChance, t))} chance to hold them, and {Percent(Climb(S.Guardian.Thorns, t))} of melee damage returned"),
        new(ClassId.TreasureHunter, "More luminance, and extra loot.", Array.Empty<Skill>(),
            t => $"{Percent(Climb(S.TreasureHunter.Luminance, t))} more luminance, and a {Percent(Climb(S.TreasureHunter.ExtraItemChance, t))} chance of an extra item from each kill"),
    };

    public static ClassInfo Info(ClassId id) => All.FirstOrDefault(x => x.Id == id);

    public static ClassInfo Find(string name)
    {
        name = name.Replace(" ", "");
        return name == "" ? null : Offered.FirstOrDefault(x => x.Id.ToString().StartsWith(name, StringComparison.OrdinalIgnoreCase));
    }

    public static IEnumerable<ClassInfo> Offered => All.Where(x => !S.Disabled.Contains(x.Id));

    public static ClassId Of(Player player)
    {
        var id = (ClassId)(player?.GetProperty(ClassProperty) ?? 0);
        return Info(id) is not null && !S.Disabled.Contains(id) ? id : ClassId.None;
    }

    public static bool Is(Player player, ClassId id, out int tier)
    {
        tier = Of(player) == id ? Tier(player) : 0;
        return tier > 0;
    }

    public static int Bought(Player player) => player.GetProperty(BoughtProperty) ?? 0;

    public static int Tier(Player player)
    {
        if (player.GetProperty(TestProperty) is > 0 and var test) return Math.Min(test, S.Tiers.Count);
        int level = player.Level ?? 1, bought = Bought(player), tier = 0;
        foreach (var next in S.Tiers)
        {
            if (level < next.Level || next.Pay != Pay.Free && --bought < 0) break;
            tier++;
        }
        return tier;
    }

    public static void Set(Player player, ClassId id)
    {
        var old = Info(Of(player));
        player.SetProperty(ClassProperty, (int)id);
        player.RemoveProperty(BoughtProperty);
        player.RemoveProperty(TestProperty);
        Companions.Of(player).DismissAll();
        ShowSkills(player, old);
        ShowSkills(player, Info(id));
        player.RushNextPlayerSave(5);
    }

    public static void AddBought(Player player)
    {
        player.SetProperty(BoughtProperty, Bought(player) + 1);
        ShowSkills(player, Info(Of(player)));
        player.RushNextPlayerSave(5);
    }

    /// <summary>An admin's stand-in for the tier; 0 goes back to the real one.</summary>
    public static void SetTest(Player player, int tier)
    {
        if (tier > 0) player.SetProperty(TestProperty, tier); else player.RemoveProperty(TestProperty);
        ShowSkills(player, Info(Of(player)));
    }

    // Steps are at tiers 1, 5, 10, 15 and 20.
    private static int At(int tier) => Math.Clamp(tier / 5, 0, 4);
    private static int StepTier(int step) => step == 0 ? 1 : step * 5;

    public static int Step(int[] steps, int tier) => steps.Length == 0 ? 0 : steps[Math.Min(At(tier), steps.Length - 1)];

    public static float Climb(float[] steps, int tier)
    {
        if (steps.Length == 0) return 0;
        int at = Math.Min(At(tier), steps.Length - 1);
        if (at + 1 >= steps.Length) return steps[at];
        float along = (float)(tier - StepTier(at)) / (StepTier(at + 1) - StepTier(at));
        return steps[at] + (steps[at + 1] - steps[at]) * Math.Clamp(along, 0, 1);
    }

    /// <summary>What the player's class adds to a skill. Untrained skills get nothing.</summary>
    public static uint SkillBonus(CreatureSkill skill)
    {
        if (skill.creature is not Player player || skill.AdvancementClass < SkillAdvancementClass.Trained) return 0;
        return Info(Of(player)) is { } info && info.Skills.Contains(skill.Skill) ? (uint)BonusAt(Tier(player)) : 0;
    }

    public static int BonusAt(int tier) => tier / 2 * S.SkillPerTwoTiers;

    public static void ShowSkills(Player player, ClassInfo info)
    {
        if (info is null || player.Session is null) return;
        foreach (var id in info.Skills)
            if (player.GetCreatureSkill(id, false) is { AdvancementClass: >= SkillAdvancementClass.Trained } skill)
                player.Session.Network.EnqueueSend(new GameMessagePrivateUpdateSkill(player, skill));
    }
}

/// <summary>
/// The skill bonus counts wherever the server uses the skill. The client works skills out by itself, so it is told of the
/// bonus as part of the starting points that every skill already carries.
/// </summary>
[HarmonyPatch]
public static class SkillPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(CreatureSkill), nameof(CreatureSkill.GetAugBonus_Base))]
    private static void Add(CreatureSkill __instance, ref uint __result)
    {
        uint bonus = 0;
        Mod.Safely("skill bonus", () => bonus = Tiers.SkillBonus(__instance));
        __result += bonus;
    }

    public static uint Shown(CreatureSkill skill)
    {
        uint bonus = 0;
        Mod.Safely("skill shown", () => bonus = Tiers.SkillBonus(skill));
        return skill.InitLevel + bonus;
    }
}

/// <summary>Every place that tells the client of a skill's starting points, or follows the client's own sum.</summary>
[HarmonyPatch]
public static class ShownSkillPatches
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods() => new System.Reflection.MethodBase[]
    {
        AccessTools.Constructor(typeof(GameMessagePrivateUpdateSkill), new[] { typeof(WorldObject), typeof(CreatureSkill) }),
        AccessTools.Method(typeof(ACE.Server.Network.GameEvent.Events.GameEventPlayerDescription), "WriteEventBody"),
        // The client measures a spell's range from the same number.
        AccessTools.Method(typeof(Player), nameof(Player.VerifySpellRange)),
        AccessTools.Method(typeof(WorldObject), "HandleCastSpell_FellowPortalSending"),
    };

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> UseShown(IEnumerable<CodeInstruction> code)
    {
        var from = AccessTools.PropertyGetter(typeof(CreatureSkill), nameof(CreatureSkill.InitLevel));
        var to = AccessTools.Method(typeof(SkillPatches), nameof(SkillPatches.Shown));
        foreach (var line in code)
        {
            if (line.Calls(from)) { line.opcode = System.Reflection.Emit.OpCodes.Call; line.operand = to; }
            yield return line;
        }
    }
}

/// <summary>News on reaching a level, and a word at login to those who haven't chosen.</summary>
[HarmonyPatch]
public static class LevelPatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(Player), "CheckForLevelup")]
    private static void Before(Player __instance, out (int Level, int Tier) __state) => __state = (__instance.Level ?? 1, Tiers.Tier(__instance));

    [HarmonyPostfix, HarmonyPatch(typeof(Player), "CheckForLevelup")]
    private static void After(Player __instance, (int Level, int Tier) __state) => Mod.Safely("level up", () =>
    {
        int level = __instance.Level ?? 1;
        if (level <= __state.Level) return;
        var tiers = Mod.Settings.Tiers;
        var info = Tiers.Info(Tiers.Of(__instance));
        if (info is null)
        {
            if (__state.Level < tiers[0].Level && level >= tiers[0].Level) Invite(__instance);
            return;
        }
        int tier = Tiers.Tier(__instance);
        if (tier > __state.Tier)
        {
            Tiers.ShowSkills(__instance, info);
            __instance.SendMessage($"You are now a tier {tier} {info.Name}: {info.Signature(tier)}.", ChatMessageType.Advancement);
        }
        if (tier < tiers.Count && tiers[tier] is { Pay: not Pay.Free } next && next.Level <= level && next.Level > __state.Level)
            __instance.SendMessage($"You can now buy tier {tier + 1} for {next.Price:N0} {next.Pay.ToString().ToLowerInvariant()}: /class buy", ChatMessageType.Advancement);
    });

    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.PlayerEnterWorld))]
    private static void Entered(Player __instance) => Mod.Safely("login", () =>
    {
        if (Tiers.Of(__instance) != ClassId.None || (__instance.Level ?? 1) < Mod.Settings.Tiers[0].Level) return;
        var chain = new ActionChain();
        chain.AddDelaySeconds(8);
        chain.AddAction(__instance, () => Mod.Safely("invitation", () => Invite(__instance)));
        chain.EnqueueChain();
    });

    private static void Invite(Player player)
    {
        if (!Tiers.Offered.Any()) return;
        string places = string.Join(", ", Mod.Settings.Trainers.Places.Select(x => x.Name)), portals = Npcs.PortalsTo();
        player.SendMessage($"You can choose a class. /class list shows them, and /class choose <name> picks one from anywhere."
            + (places == "" ? "" : $" Class Trainers are in {places}." + (portals == "" ? "" : $" {portals}")), ChatMessageType.Advancement);
    }
}
