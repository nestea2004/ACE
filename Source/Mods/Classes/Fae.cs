namespace Classes;

public enum FaeKind { None, Leech, Hex, Warden, Ember, Gloom, Queen }

public sealed class WarlockSettings
{
    // Drains that chain.
    public float Range { get; set; } = 8;
    public int[] Extra { get; set; } = { 1, 2, 3, 4, 5 };
    public float[] Damage { get; set; } = { 0.2f, 0.25f, 0.3f, 0.35f, 0.4f };

    // The Fae.
    /// <summary>The Fae are always there, fight or no fight. Off: only for a drain or /class summon.</summary>
    public bool ComeByThemselves { get; set; } = true;
    public int SecondFaeAtTier { get; set; } = 15;
    public int QueenAtTier { get; set; } = 20;
    /// <summary>The Fae's spells hit one more monster from this tier.</summary>
    public int ExtraMonsterAtTier { get; set; } = 10;
    public float SummonCooldown { get; set; } = 10;
    public int[] Lifespan { get; set; } = { 180, 180, 300, 300, 300 };
    /// <summary>Added to a Fae's damage rating: 15 is 15% more damage.</summary>
    public int[] DamageRating { get; set; } = { 0, 15, 25, 35, 45 };
    /// <summary>Health is this share of 40 + 2 for each point of the owner's best magic skill.</summary>
    public float[] Health { get; set; } = { 1, 1.1f, 1.5f, 1.6f, 1.8f };
    /// <summary>What a Leech passes on of the health it drains.</summary>
    public float[] LeechShare { get; set; } = { 0.25f, 0.35f, 0.4f, 0.45f, 0.5f };
    /// <summary>How far from its owner a Fae fights.</summary>
    public float FightRange { get; set; } = 30;
}

/// <summary>
/// A Warlock's companion. The game files have no Fae, so it is a Zefir: a small winged caster that every client can show.
/// It fights only what its owner fights, and is separate from the pet that an essence calls.
/// </summary>
public sealed class Fae : CombatPet
{
    private static WarlockSettings W => Mod.Settings.Warlock;

    public readonly FaeKind Kind;
    public readonly int Tier;
    private readonly int spellLevel;
    private readonly double ends;
    private double strayedSince;

    public static readonly Dictionary<DamageType, (List<SpellId> Bolt, List<SpellId> Arc, List<SpellId> Vulnerability)> Elements = new()
    {
        [DamageType.Fire] = (SpellLevelProgression.FlameBolt, SpellLevelProgression.FlameArc, SpellLevelProgression.FireVulnerabilityOther),
        [DamageType.Cold] = (SpellLevelProgression.FrostBolt, SpellLevelProgression.FrostArc, SpellLevelProgression.ColdVulnerabilityOther),
        [DamageType.Acid] = (SpellLevelProgression.AcidStream, SpellLevelProgression.AcidArc, SpellLevelProgression.AcidVulnerabilityOther),
        [DamageType.Electric] = (SpellLevelProgression.LightningBolt, SpellLevelProgression.LightningArc, SpellLevelProgression.LightningVulnerabilityOther),
        [DamageType.Slash] = (SpellLevelProgression.WhirlingBlade, SpellLevelProgression.BladeArc, SpellLevelProgression.BladeVulnerabilityOther),
        [DamageType.Pierce] = (SpellLevelProgression.ForceBolt, SpellLevelProgression.ForceArc, SpellLevelProgression.PiercingVulnerabilityOther),
        [DamageType.Bludgeon] = (SpellLevelProgression.ShockWave, SpellLevelProgression.ShockArc, SpellLevelProgression.BludgeonVulnerabilityOther),
    };

    public Fae(Player owner, FaeKind kind, int tier, int power, int seconds) : base(Looks(kind, tier, power), GuidManager.NewDynamicGuid())
    {
        Kind = kind;
        Tier = tier;
        spellLevel = LevelFor(power);
        ends = Time.GetUnixTime() + seconds;
        Lifespan = seconds;
        P_PetOwner = owner;
        PetOwner = owner.Guid.Full;
        Name = $"{owner.Name}'s {(kind == FaeKind.Queen ? "Fae Queen" : kind)}";
        NoCorpse = true;
        Faction1Bits = owner.Faction1Bits;
        DamageRating = Tiers.Step(W.DamageRating, tier);
    }

    public int SecondsLeft => (int)(ends - Time.GetUnixTime());

    /// <summary>The spell level that someone with this skill would cast comfortably.</summary>
    public static int LevelFor(int power) => power switch { < 75 => 1, < 125 => 2, < 175 => 3, < 225 => 4, < 275 => 5, < 325 => 6, < 400 => 7, _ => 8 };

    public static int Power(Player owner) => (int)new[] { Skill.LifeMagic, Skill.WarMagic, Skill.VoidMagic }.Max(x => owner.GetCreatureSkill(x).Current);

    public static uint WeenieOf(FaeKind kind) => Mod.Settings.Trainers.WeenieClassId + (uint)kind;

    /// <summary>A fresh description each time, as a Fae is as strong as its owner's magic.</summary>
    public static Weenie Looks(FaeKind kind, int tier, int power)
    {
        // Palettes and clothing that the stock Zefirs and the Shadow Sprite wear.
        var (palette, clothing, scale) = kind switch
        {
            FaeKind.Leech => (14, 0x10000163u, 0.8),
            FaeKind.Hex => (8, 0x100004F9u, 0.8),
            FaeKind.Warden => (19, 0x100004F9u, 1.2),
            FaeKind.Ember => (76, 0x100004F9u, 0.8),
            FaeKind.Gloom => (39, 0x10000163u, 0.8),
            _ => (2, 0x100004F9u, 1.3),
        };
        float tough = Tiers.Climb(W.Health, tier) * (kind == FaeKind.Warden ? 2 : kind == FaeKind.Queen ? 1.4f : 1);
        const uint attribute = 100;
        // Attributes of 100 give 50 of a magic skill, and 50 health.
        PropertiesSkill skill(double share) => new() { SAC = SkillAdvancementClass.Specialized, InitLevel = (uint)Math.Max(5, power * share - 50) };
        int armor = (int)(power * (kind == FaeKind.Warden ? 1.2 : 1));
        PropertiesBodyPart part(int height, float share, int damage) => new()
        {
            DType = DamageType.Slash, DVal = damage, DVar = 0.5f, BaseArmor = armor, BH = height,
            ArmorVsSlash = armor, ArmorVsPierce = armor, ArmorVsBludgeon = armor, ArmorVsCold = armor, ArmorVsFire = armor, ArmorVsAcid = armor, ArmorVsElectric = armor, ArmorVsNether = armor,
            HLF = share, MLF = share, LLF = share, HRF = share, MRF = share, LRF = share, HLB = share, MLB = share, LLB = share, HRB = share, MRB = share, LRB = share,
        };
        int claws = 5 + power / 5;
        var looks = new Weenie
        {
            WeenieClassId = WeenieOf(kind),
            ClassName = $"classfae{kind}".ToLowerInvariant(),
            WeenieType = WeenieType.CombatPet,
            PropertiesInt = new Dictionary<PropertyInt, int>
            {
                [PropertyInt.ItemType] = (int)ItemType.Creature,
                [PropertyInt.CreatureType] = (int)ACE.Entity.Enum.CreatureType.Zefir,
                [PropertyInt.PaletteTemplate] = palette,
                [PropertyInt.ItemsCapacity] = -1,
                [PropertyInt.ContainersCapacity] = -1,
                [PropertyInt.ItemUseable] = (int)Usable.No,
                [PropertyInt.Level] = Math.Clamp(power / 2, 1, 275),
                [PropertyInt.CombatMode] = (int)CombatMode.Melee,
                [PropertyInt.TargetingTactic] = (int)TargetingTactic.Nearest,
                [PropertyInt.PhysicsState] = (int)(PhysicsState.ReportCollisions | PhysicsState.Gravity),
                [PropertyInt.PlayerKillerStatus] = (int)PlayerKillerStatus.NPK,
            },
            PropertiesBool = new Dictionary<PropertyBool, bool>
            {
                [PropertyBool.Stuck] = true,
                [PropertyBool.AiUsesMana] = false,
                [PropertyBool.ReportCollisions] = true,
                [PropertyBool.GravityStatus] = true,
                [PropertyBool.Attackable] = true,
            },
            PropertiesFloat = new Dictionary<PropertyFloat, double>
            {
                [PropertyFloat.HeartbeatInterval] = 5,
                [PropertyFloat.HeartbeatTimestamp] = 0,
                [PropertyFloat.HealthRate] = 1,
                [PropertyFloat.StaminaRate] = 5,
                [PropertyFloat.ManaRate] = 5,
                [PropertyFloat.VisualAwarenessRange] = W.FightRange,
                [PropertyFloat.HomeRadius] = 1_000_000, // home is where the owner is
                [PropertyFloat.PowerupTime] = 0.5,
                [PropertyFloat.AiUseMagicDelay] = 2.5,
                [PropertyFloat.DefaultScale] = scale,
                [PropertyFloat.ObviousRadarRange] = 10,
                [PropertyFloat.TimeToRot] = -1,
            },
            PropertiesString = new Dictionary<PropertyString, string> { [PropertyString.Name] = $"{kind}" },
            PropertiesDID = new Dictionary<PropertyDataId, uint>
            {
                [PropertyDataId.Setup] = 0x0200049A,
                [PropertyDataId.MotionTable] = 0x09000069,
                [PropertyDataId.SoundTable] = 0x2000003F,
                [PropertyDataId.CombatTable] = 0x3000001C,
                [PropertyDataId.PaletteBase] = 0x040001B9,
                [PropertyDataId.ClothingBase] = clothing,
                [PropertyDataId.Icon] = 0x060016C3,
                [PropertyDataId.PhysicsEffectTable] = kind == FaeKind.Gloom ? 0x34000077u : 0x3400002Fu,
            },
            PropertiesAttribute = Enum.GetValues<PropertyAttribute>().Where(x => x != PropertyAttribute.Undef).ToDictionary(x => x, _ => new PropertiesAttribute { InitLevel = attribute }),
            PropertiesAttribute2nd = new Dictionary<PropertyAttribute2nd, PropertiesAttribute2nd>
            {
                [PropertyAttribute2nd.MaxHealth] = new() { InitLevel = (uint)Math.Max(1, (40 + 2 * power) * tough - attribute / 2), CurrentLevel = 1_000_000 },
                [PropertyAttribute2nd.MaxStamina] = new() { InitLevel = 1000, CurrentLevel = 1100 },
                [PropertyAttribute2nd.MaxMana] = new() { InitLevel = 1000, CurrentLevel = 1100 },
            },
            PropertiesSkill = new Dictionary<Skill, PropertiesSkill>
            {
                [Skill.LifeMagic] = skill(1), [Skill.WarMagic] = skill(1), [Skill.VoidMagic] = skill(1), [Skill.CreatureEnchantment] = skill(1),
                [Skill.LightWeapons] = skill(1), [Skill.HeavyWeapons] = skill(1), [Skill.FinesseWeapons] = skill(1),
                [Skill.MeleeDefense] = skill(0.9), [Skill.MissileDefense] = skill(0.9), [Skill.MagicDefense] = skill(0.8),
                [Skill.Run] = new() { SAC = SkillAdvancementClass.Trained, InitLevel = 300 },
            },
            PropertiesBodyPart = new Dictionary<CombatBodyPart, PropertiesBodyPart>
            {
                [CombatBodyPart.Head] = part(1, 0.2f, claws),
                [(CombatBodyPart)16] = part(2, 0.4f, 0), // torso
                [(CombatBodyPart)17] = part(2, 0.2f, claws), // tail
                [(CombatBodyPart)21] = part(2, 0.2f, 0), // wings
            },
        };
        if (kind == FaeKind.Gloom) looks.PropertiesFloat[PropertyFloat.Translucency] = 0.3;
        // Having a spell at all is what makes a creature a caster. Which one it casts is worked out in Roll.
        if (kind != FaeKind.Warden) looks.PropertiesSpellBook = new Dictionary<int, float> { [(int)SpellId.FlameBolt1] = 2.01f };
        return looks;
    }

    /// <summary>Puts it in the world next to its owner.</summary>
    public bool Appear(float ahead)
    {
        Location = P_PetOwner.Location.InFrontOf(ahead, false);
        Location.LandblockId = new LandblockId(Location.GetCell());
        if (!EnterWorld())
        {
            // A wall in front; the owner's own spot is always free.
            Location = new Position(P_PetOwner.Location);
            if (!EnterWorld()) return false;
        }
        SetCombatMode(CombatMode.Melee);
        MonsterState = State.Awake;
        IsAwake = true;
        return true;
    }

    // Fae never harm players or their pets.
    public override bool CanDamage(Creature target) => target is not (Player or Pet) && target.Attackable && !target.Teleporting;

    // The server's monster loop has no net of its own, so a fault here must not reach it.
    public override void HandleFindTarget() => Mod.Safely("Fae", Think);

    public override bool FindNextTarget()
    {
        bool found = false;
        Mod.Safely("Fae target", () => found = Pick());
        return found;
    }

    private void Think()
    {
        var owner = P_PetOwner;
        if (owner is null || owner.IsDestroyed || owner.IsLoggingOut || owner.Session?.Player != owner) { AttackTarget = null; Destroy(); return; }

        if (AttackTarget is Creature now && !(Splash.CanHit(this, now) && IsVisibleTarget(now) && Location.DistanceTo(owner.Location) <= W.FightRange * 1.5f)) AttackTarget = null;
        if (AttackTarget is not null) return;
        if (!Splash.SameGroup(this, owner)) { Rejoin(); return; }
        if (Pick())
        {
            if (IsMoving) PhysicsObj.MovementManager?.MoveToManager?.CancelMoveTo(WeenieError.ActionCancelled);
            IsMoving = false;
            return;
        }
        Follow(owner);
    }

    /// <summary>What the owner fights, before whatever is fighting the owner or the owner's pets.</summary>
    private bool Pick()
    {
        AttackTarget = null;
        var owner = P_PetOwner;
        if (owner is null || PhysicsObj is null || !Splash.SameGroup(this, owner)) return false;
        var with = Companions.Of(owner);
        AttackTarget = PhysicsObj.ObjMaint.GetVisibleTargetsValuesOfTypeCreature()
            .Where(x => x.PhysicsObj is not null && Splash.CanHit(this, x) && x.Location.DistanceTo(owner.Location) <= W.FightRange
                && (x == with.Target || x.IsAwake && (x.AttackTarget == owner || x.AttackTarget is Pet { P_PetOwner: { } whose } && whose == owner)))
            .OrderByDescending(x => x == with.Target).ThenBy(x => PhysicsObj.get_distance_sq_to_object(x.PhysicsObj, true)).FirstOrDefault();
        return AttackTarget is not null;
    }

    private void Follow(Player owner)
    {
        if (IsMoving)
        {
            PhysicsObj.update_object();
            UpdatePosition_SyncLocation();
            SendUpdatePosition();
            if (PhysicsObj.MovementManager.MoveToManager.PendingActions.Count == 0) IsMoving = false;
        }
        double distance = GetCylinderDistance(owner), now = Time.GetUnixTime();
        if (distance < 10) strayedSince = now;
        // Too far, or something is in the way.
        if (distance > 40 || now - strayedSince > 6) { Rejoin(); return; }
        if (!IsMoving && distance > 4) StartFollow();
    }

    /// <summary>As the server's passive pets walk after their owners.</summary>
    public override void MoveTo(WorldObject target, float runRate = 1)
    {
        if (target != P_PetOwner) { base.MoveTo(target, runRate); return; }
        if (MoveSpeed == 0) GetMovementSpeed();
        var motion = new ACE.Server.Entity.Motion(this, target, MovementType.MoveToObject);
        motion.MoveToParameters.MovementParameters |= MovementParams.CanCharge;
        motion.MoveToParameters.DistanceToObject = 2;
        motion.MoveToParameters.WalkRunThreshold = 0;
        motion.RunRate = RunRate;
        CurrentMotionState = motion;
        EnqueueBroadcastMotion(motion);
    }

    /// <summary>Leaves here, and comes back beside the owner. The owner may be in a part of the world that another thread runs.</summary>
    private void Rejoin()
    {
        var (owner, share, left) = (P_PetOwner, (float)Health.Current / Health.MaxValue, SecondsLeft);
        AttackTarget = null;
        Destroy();
        Companions.Return(owner, Kind, share, left, 10);
    }

    private Spell Best(List<SpellId> levels) => new(levels[Math.Min(spellLevel, levels.Count) - 1]);

    private Spell Bolt()
    {
        var element = Elements[Companions.Of(P_PetOwner).Element];
        return Best(ThreadSafeRandom.Next(0, 1) == 0 ? element.Bolt : element.Arc);
    }

    private Spell Curse(Creature target)
    {
        foreach (var levels in new[] { SpellLevelProgression.CurseDestructionOther, SpellLevelProgression.Corrosion, SpellLevelProgression.Corruption })
            if (Best(levels) is { NotFound: false } curse && !Has(target, curse)) return curse;
        return null;
    }

    private Spell Hex(Creature target)
    {
        var last = Elements[Companions.Of(P_PetOwner).Element].Vulnerability;
        return new[] { last, SpellLevelProgression.ImperilOther }.Concat(Elements.Values.Select(x => x.Vulnerability)).Select(Best).FirstOrDefault(x => !x.NotFound && !Has(target, x));
    }

    /// <summary>It has this, or something at least as strong of its kind.</summary>
    public static bool Has(Creature target, Spell spell) => target.EnchantmentManager.GetEnchantments(spell.Category).Any(x => x.PowerLevel >= spell.Power);

    /// <summary>Picks what to cast at <see cref="Creature.AttackTarget"/>; null to use claws.</summary>
    public Spell Roll()
    {
        if (AttackTarget is not Creature target) return null;
        var act = Kind == FaeKind.Queen ? (FaeKind)new[] { FaeKind.Leech, FaeKind.Hex, FaeKind.Ember, FaeKind.Ember, FaeKind.Gloom, FaeKind.Gloom }[ThreadSafeRandom.Next(0, 5)] : Kind;
        return act switch
        {
            FaeKind.Leech => Best(SpellLevelProgression.DrainHealth),
            FaeKind.Hex => Hex(target) ?? (Kind == FaeKind.Queen ? Bolt() : Best(SpellLevelProgression.HarmOther)),
            FaeKind.Ember => Bolt(),
            FaeKind.Gloom => (ThreadSafeRandom.Next(0, 1) == 0 ? Curse(target) : null) ?? Best(ThreadSafeRandom.Next(0, 1) == 0 ? SpellLevelProgression.NetherBolt : SpellLevelProgression.NetherArc),
            _ => null,
        };
    }

    /// <summary>Spells that work differently from a monster's. False leaves the spell to the server.</summary>
    public bool Cast(Spell spell)
    {
        if (AttackTarget is not Creature target || !Splash.CanHit(this, target)) return true;
        if (IsDrain(spell))
        {
            if (TryResistSpell(target, spell)) return true;
            uint taken = Drain(this, target, spell, 1);
            if (taken > 0 && P_PetOwner is { IsDead: false } owner && Splash.SameGroup(this, owner))
                Heal(owner, taken * Tiers.Climb(W.LeechShare, Tier));
            return true;
        }
        if (spell.IsProjectile || !spell.IsHarmful || spell.MetaSpellType is not (SpellType.Enchantment or SpellType.EnchantmentProjectile)) return false;
        // Vulnerabilities reach a whole group, and curses one more from tier 10.
        int more = spell.School == MagicSchool.LifeMagic ? 5 : Tier >= W.ExtraMonsterAtTier ? 1 : 0;
        foreach (var monster in Splash.Nearby(this, target, W.Range, more, x => !Has(x, spell)).Prepend(target))
            if (!TryResistSpell(monster, spell)) HandleCastSpell(spell, monster);
        PetOnAttackMonster(target);
        return true;
    }

    public static bool IsDrain(Spell spell) => spell.MetaSpellType == SpellType.Transfer && spell.Source == PropertyAttribute2nd.Health
        && spell.TransferFlags.HasFlag(TransferFlags.TargetSource | TransferFlags.CasterDestination);

    public static void Heal(Creature who, float amount)
    {
        int healed = who.UpdateVitalDelta(who.Health, (int)Math.Round(amount));
        if (healed > 0) who.DamageHistory.OnHeal((uint)healed);
    }

    /// <summary>A drain that works at full health too, where the game's own takes only as much as the caster is missing.</summary>
    public static uint Drain(Creature caster, Creature target, Spell spell, float share)
    {
        float amount = target.Health.Current * spell.Proportion * (float)target.GetResistanceMod(ResistanceType.HealthDrain);
        amount = Math.Min(amount, spell.TransferCap > 0 ? spell.TransferCap : 100) * share * Creature.GetPositiveRatingMod(caster is Fae ? caster.GetDamageRating() : 0);
        if (amount < 1) return 0;
        if (spell.TargetEffect != 0) target.EnqueueBroadcast(new GameMessageScript(target.Guid, spell.TargetEffect, spell.Formula.Scale));
        uint taken = target.TakeDamage(caster, DamageType.Health, amount);
        Heal(caster, taken * (1 - spell.LossPercent));
        if (caster is Player player)
        {
            player.SendMessage($"Your drain reaches {target.Name} for {taken} points of health.", ChatMessageType.Magic);
            player.OnAttackMonster(target);
        }
        else if (caster is CombatPet pet) pet.PetOnAttackMonster(target);
        return taken;
    }
}

/// <summary>What a player's companions need to know of the player. Gone when the character logs out.</summary>
public sealed class Companions
{
    private static readonly ConditionalWeakTable<Player, Companions> all = new();

    public static Companions Of(Player player) => all.GetOrCreateValue(player);

    private readonly List<Fae> fae = new();
    private double nextSummon;

    /// <summary>Told to stay away, until /class summon or the next login.</summary>
    private bool sentAway;
    private bool coming;

    /// <summary>What the player last attacked, and with which element.</summary>
    public Creature Target;
    public DamageType Element = DamageType.Fire;

    public List<Fae> Out()
    {
        lock (fae)
        {
            fae.RemoveAll(x => x.IsDestroyed || x.IsDead);
            return fae.ToList();
        }
    }

    private const PropertyInt ChosenProperty = (PropertyInt)39903;

    private static WarlockSettings W => Mod.Settings.Warlock;

    private static int Room(int tier) => tier >= W.SecondFaeAtTier ? 2 : 1;

    /// <summary>The Fae this Warlock calls: an Ember, and later a Leech, until told otherwise.</summary>
    public static List<FaeKind> Chosen(Player player, int tier)
    {
        int saved = player.GetProperty(ChosenProperty) ?? 0;
        return new[] { (FaeKind)(saved % 10), (FaeKind)(saved / 10), FaeKind.Ember, FaeKind.Leech }
            .Where(x => x != FaeKind.None && Enum.IsDefined(x) && (x != FaeKind.Queen || tier >= W.QueenAtTier)).Distinct().Take(Room(tier)).ToList();
    }

    public static string Choose(Player player, string names)
    {
        if (!Tiers.Is(player, ClassId.Warlock, out int tier)) return "Only Warlocks have Fae.";
        int room = Room(tier);
        var kinds = new List<FaeKind>();
        foreach (string name in names.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Where(x => !x.Equals("fae", StringComparison.OrdinalIgnoreCase) && !x.Equals("and", StringComparison.OrdinalIgnoreCase)))
        {
            var kind = Enum.GetValues<FaeKind>().FirstOrDefault(x => x != FaeKind.None && $"{x}".StartsWith(name, StringComparison.OrdinalIgnoreCase));
            if (kind == FaeKind.None) return List(tier);
            if (kind == FaeKind.Queen && tier < W.QueenAtTier) return $"The Fae Queen answers at tier {W.QueenAtTier}.";
            if (!kinds.Contains(kind)) kinds.Add(kind);
        }
        if (kinds.Count == 0) return List(tier) + $"\nYours: {string.Join(" and ", Chosen(player, tier))}.";
        if (kinds.Count > room) return room == 1 ? $"One Fae until tier {W.SecondFaeAtTier}, then two." : "Two Fae at most.";
        player.SetProperty(ChosenProperty, (int)kinds[0] + (kinds.Count > 1 ? 10 * (int)kinds[1] : 0));
        // Those no longer wanted make room.
        foreach (var gone in Of(player).Out().Where(x => !Chosen(player, tier).Contains(x.Kind))) Dismiss(gone);
        return $"You will call: {string.Join(" and ", Chosen(player, tier))}. {When}";
    }

    /// <summary>For the player: when the Fae come.</summary>
    public static string When => W.ComeByThemselves ? "They stay with you by themselves. /class dismiss sends them away until /class summon." : "Cast a drain, or use /class summon.";

    private static string List(int tier) => "/class fae <name>" + (Room(tier) > 1 ? " [second name]" : "") + @"
Leech: drains health and passes part of it to you.
Hex: puts vulnerabilities and imperil on your target and the monsters around it.
Warden: tough, and draws the monsters' attention.
Ember: war bolts and arcs in the element you last used.
Gloom: nether bolts, arcs and curses." + $"\nQueen: all of these but the Warden's, from tier {W.QueenAtTier}.";

    /// <summary>Calls what is missing of the chosen Fae. Returns what to tell the player.</summary>
    public string Summon(Player player)
    {
        if (!Tiers.Is(player, ClassId.Warlock, out int tier)) return "Only Warlocks have Fae.";
        if (player.IsDead || player.Teleporting || player.CurrentLandblock is null || player.IsLoggingOut) return "You can't do that now.";
        var here = Out();
        // One left behind where nobody is any more can't come by itself.
        foreach (var lost in here.Where(x => !Splash.SameGroup(x, player) || x.Location.DistanceTo(player.Location) > 60).ToList()) { Dismiss(lost); here.Remove(lost); }
        var missing = Chosen(player, tier).Where(x => here.All(f => f.Kind != x)).ToList();
        if (missing.Count == 0) return "Your Fae are here already.";
        double wait = nextSummon - Time.GetUnixTime();
        if (wait > 0) return $"Your Fae will answer in {Math.Ceiling(wait)} seconds.";
        nextSummon = Time.GetUnixTime() + W.SummonCooldown;
        var came = missing.Where(x => Call(player, x, tier, 1, Tiers.Step(W.Lifespan, tier))).ToList();
        return came.Count == 0 ? "There is no room for your Fae here." : $"{string.Join(" and ", came.Select(x => x == FaeKind.Queen ? "The Fae Queen" : $"Your {x}"))} answer{(came.Count == 1 ? "s" : "")} your call.";
    }

    /// <summary>Summons for a player who asked, which also ends a dismissal.</summary>
    public string SummonAsked(Player player)
    {
        sentAway = false;
        return Summon(player);
    }

    /// <summary>One left far behind counts as missing.</summary>
    private bool Missing(Player player, int tier) => !sentAway && Time.GetUnixTime() >= nextSummon
        && Chosen(player, tier).Except(Out().Where(x => Splash.SameGroup(x, player) && x.Location.DistanceTo(player.Location) <= 60).Select(x => x.Kind)).Any();

    /// <summary>Whichever Fae isn't here comes, once what is being worked out now is over. Without a word, unless for a drain.</summary>
    public static void Gather(Player player, bool drain = false)
    {
        if (!(drain || W.ComeByThemselves) || !Tiers.Is(player, ClassId.Warlock, out int tier)) return;
        var with = Of(player);
        if (with.coming || !with.Missing(player, tier)) return;
        with.coming = true;
        player.EnqueueAction(new ActionEventDelegate(() =>
        {
            with.coming = false;
            Mod.Safely("Fae coming", () =>
            {
                if (player.IsDead || player.Teleporting || player.CurrentLandblock is null || player.IsLoggingOut || !Tiers.Is(player, ClassId.Warlock, out int now) || !with.Missing(player, now)) return;
                string news = with.Summon(player);
                if (drain) player.SendMessage(news, ChatMessageType.Magic);
            });
        }));
    }

    private bool Call(Player player, FaeKind kind, int tier, float health, int seconds)
    {
        var one = new Fae(player, kind, tier, Fae.Power(player), seconds);
        if (!one.Appear(2 + 1.5f * Out().Count)) { one.Destroy(); return false; }
        one.UpdateVital(one.Health, (uint)Math.Max(1, one.Health.MaxValue * health));
        lock (fae) fae.Add(one);
        return true;
    }

    /// <summary>Brings back one that lost its owner, once the owner stands somewhere.</summary>
    public static void Return(Player player, FaeKind kind, float health, int seconds, int tries)
    {
        if (tries <= 0 || seconds <= 0) return;
        var chain = new ActionChain();
        chain.AddDelaySeconds(2);
        chain.AddAction(player, () => Mod.Safely("Fae returning", () =>
        {
            if (Of(player).sentAway || player.IsLoggingOut || player.IsDead || !Tiers.Is(player, ClassId.Warlock, out int tier)) return;
            if (player.Teleporting || player.CurrentLandblock is null) { Return(player, kind, health, seconds - 2, tries - 1); return; }
            if (Chosen(player, tier).Contains(kind) && Of(player).Out().All(x => x.Kind != kind)) Of(player).Call(player, kind, tier, health, seconds - 2);
        }));
        chain.EnqueueChain();
    }

    private static void Dismiss(Fae one) => one.EnqueueAction(new ActionEventDelegate(() => one.Destroy()));

    public int SendAway()
    {
        sentAway = true;
        return DismissAll();
    }

    public int DismissAll()
    {
        var here = Out();
        here.ForEach(Dismiss);
        return here.Count;
    }
}

[HarmonyPatch]
public static class FaePatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(Creature), "TryRollSpell")]
    private static bool Roll(Creature __instance, ref bool __result)
    {
        if (__instance is not Fae fae) return true;
        Spell spell = null;
        Mod.Safely("Fae spell", () => spell = fae.Roll());
        fae.CurrentSpell = spell is { NotFound: false } ? spell : null;
        __result = fae.CurrentSpell is not null;
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Creature), nameof(Creature.CastSpell), typeof(Spell))]
    private static bool Cast(Creature __instance, Spell spell)
    {
        if (__instance is not Fae fae) return true;
        bool done = true;
        Mod.Safely("Fae casting", () => done = fae.Cast(spell));
        return !done;
    }

    // Other pets wake whatever they pass. Fae leave that to their owner.
    [HarmonyPrefix, HarmonyPatch(typeof(CombatPet), nameof(CombatPet.PetCheckMonsters))]
    private static bool Wake(CombatPet __instance) => __instance is not Fae;

    // Every five seconds or so, from login on.
    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.Heartbeat))]
    private static void Beat(Player __instance) => Mod.Safely("Fae staying", () => Companions.Gather(__instance));

    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.OnAttackMonster))]
    private static void Attacked(Player __instance, Creature monster) => Mod.Safely("target", () =>
    {
        if (monster is null) return;
        Companions.Of(__instance).Target = monster;
        Companions.Gather(__instance);
    });

    [HarmonyPrefix, HarmonyPatch(typeof(WorldObject), "HandleCastSpell_Transfer")]
    private static void Draining(Creature targetCreature, out bool __state) => __state = targetCreature is { IsDead: false };

    /// <summary>A Warlock's drains reach monsters nearby, and call the Fae.</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldObject), "HandleCastSpell_Transfer")]
    private static void Drained(WorldObject __instance, Spell spell, Creature targetCreature, bool __state) => Mod.Safely("drain", () =>
    {
        if (!__state || __instance is not Player player || targetCreature is null or Player || !Fae.IsDrain(spell) || !Tiers.Is(player, ClassId.Warlock, out int tier)) return;
        var w = Mod.Settings.Warlock;
        var with = Companions.Of(player);
        with.Target = targetCreature;
        foreach (var monster in Splash.Nearby(player, targetCreature, w.Range, Tiers.Step(w.Extra, tier)))
            if (!player.TryResistSpell(monster, spell)) Fae.Drain(player, monster, spell, Tiers.Climb(w.Damage, tier));
        Companions.Gather(player, true);
    });
}
