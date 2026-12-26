using System.Reflection;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

internal static class CompleteDependencyAuditProof
{
    // Identity census only. SHA-256 of ordinal "id\tdbfId\n" rows in 258741.cards.json:
    // collectible deck types, excluding HERO_SKINS, VANILLA and ConstructedIds equivalent aliases.
    private const string Census = "7262932026bcd94af8498cbd2d9b5dc7f0488539c213cd1e55dcc884038d765c";

    [GroupProof("complete-dependency-audit")]
    internal static void Run()
    {
        var roots = Cards.All.Where(WildCatalog.IsPrinting)
            .Where(c => ConstructedIds.Lookup(c.AssetId)?.Equivalent != true)
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
        var keys = string.Concat(roots.Select(c => FormattableString.Invariant($"{c.Id}\t{c.AssetId}\n")));
        var digest = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(keys));
        Require(Convert.ToHexStringLower(digest) == Census, $"258741 independent printing census changed ({roots.Length})");
        foreach (var alias in ConstructedIds.All.Where(a => a.Equivalent))
            Require(alias.TargetCard() is { } target && roots.Contains(target), $"Alias {alias.Id}/{alias.Dbf} lost its target");
        NegativeControls();
        InspectDefinitions(roots, current: false);
        InspectDefinitions(roots.Select(ConstructedPrintings.Current).ToArray(), current: true);
    }

    private static void InspectDefinitions(Card[] roots, bool current)
    {
        var audit = new Audit(current: current);
        foreach (var card in roots)
        {
            audit.Identity(card, Label(card));
            if (!card.Implemented) audit.Errors.Add(Label(card) + " missing root implementation");
            else audit.Visit(card, Label(card));
        }
        // Run dependency resolution with the physical ID too. An effect can share
        // its task instance but still construct an invalid token name at play time.
        int reprints = 0;
        foreach (var row in ConstructedIds.All.Where(r => r.Equivalent))
        {
            var card = audit.Resolve(ConstructedIds.DeckPrinting(row.Dbf));
            audit.Identity(card, Label(card));
            if (card.Id != row.Id || !card.Implemented) audit.Errors.Add(Label(card) + " invalid physical reprint");
            audit.Visit(card, Label(card));
            reprints++;
        }
        // A task with a custom callback may resolve a token by name at runtime.
        // Traverse each versioned token too, even when it has no typed incoming edge.
        if (current)
            foreach (var card in ConstructedPrintings.Definitions.Where(c => !c.Collectible))
            {
                audit.Identity(card, Label(card));
                audit.Visit(card, Label(card));
            }

        // Positive obligations missing from legacy metadata. A scan of the engine's BATTLECRY
        // flag alone cannot discover these 258741 mechanics, even with a non-null Trigger.
        foreach (var (id, dbf) in new[] { ("AT_012", 2551), ("AT_018", 2556), ("AT_049", 2615),
                     ("GVG_123", 2249), ("ULD_309", 53343), ("UNG_846", 41927) })
        {
            var card = audit.Resolve(Fixture(id, dbf));
            if (card.Implemented && card[GameTag.BATTLECRY] == 0)
                audit.Errors.Add($"{Label(card)} missing printed BATTLECRY (258741)");
        }

        Console.WriteLine($"complete-dependency-audit: build={(current ? ConstructedPrintings.Build : 0)} prints={roots.Length} implemented={roots.Count(c => c.Implemented)} " +
            $"pending={roots.Count(c => !c.Implemented)} reprints={reprints} visited={audit.Visited.Count} references={audit.Links} " +
            $"errors={audit.Errors.Count}");
        Require(audit.Errors.Count == 0, string.Join(Environment.NewLine, audit.Errors));
    }

    private static string Label(Card card) => $"{card.Id}/{card.AssetId}";

    private static Card Fixture(string id, int dbf)
    {
        var card = Cards.FromId(id);
        Require(card.AssetId == dbf, $"Fixture changed: {id}/{dbf}");
        return card;
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("complete-dependency-audit: " + message);
    }

    // Bind the actual internal resolvers once. Do not guess option suffixes, inspect
    // delegate closures, invoke effects, or treat every collection preview as a summon.
    private static T Resolver<T>(string type) where T : Delegate =>
        typeof(Card).Assembly.GetType("SabberStoneCore." + type, throwOnError: true)
            .GetMethod("Resolve", BindingFlags.Static | BindingFlags.NonPublic).CreateDelegate<T>();

    private static readonly Func<Card, Card[]> Options = Resolver<Func<Card, Card[]>>("Loader.ChooseOneOptions");
    private static readonly Func<string, ISimpleTask[]> Recipe = Resolver<Func<string, ISimpleTask[]>>("Model.Effects.EffectFrameRecipes");

    private static readonly IReadOnlyDictionary<int, string[]> QuestGroups =
        (IReadOnlyDictionary<int, string[]>)typeof(QuestRules)
            .GetField("Groups", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

    private enum Use { Definition, Playable, Option, Attachment }

    private sealed class Audit(Card replacement = null, bool current = false)
    {
        internal Card Resolve(Card card) => replacement?.AssetId == card.AssetId ? replacement :
            current ? ConstructedPrintings.Current(card) : card;
        internal readonly List<string> Errors = new();
        internal readonly HashSet<int> Visited = new();
        internal int Links;

        internal void Identity(Card card, string path)
        {
            if (!Cards.TryFromId(card.Id, out var byId) || byId.AssetId != card.AssetId ||
                Cards.FromAssetId(card.AssetId)?.Id != card.Id ||
                EffectModules.ByDbfId.TryGetValue(card.AssetId, out string module) && module != card.Id)
                Errors.Add(path + " inconsistent ID/DBF/module");
        }

        // Validate the incoming role on EVERY edge, even when its destination was
        // already visited (a spell summoning itself, or a shared choice token).
        private void Link(string path, string role, Card target, CardType? expected = null, Use use = Use.Definition)
        {
            Links++;
            path += " -> " + role;
            if (target == null) { Errors.Add(path + " missing definition"); return; }
            target = Resolve(target);
            path += " " + Label(target);
            Identity(target, path);
            if (expected.HasValue && target.Type != expected)
                Errors.Add($"{path} expected {expected}, got {target.Type}");
            if (use == Use.Playable)
            {
                if (target.Type is not (CardType.MINION or CardType.WEAPON or CardType.HERO or CardType.SPELL or CardType.LOCATION))
                    Errors.Add(path + " invalid playable type");
                if (!target.Collectible) CheckSpell(target, path);
            }
            if (use == Use.Option && target.Power?.PowerTask == null)
                Errors.Add(path + " missing branch task");
            if (use == Use.Attachment && (target.Power == null ||
                target.Power.Enchant == null && target.Power.Trigger == null && target.Power.Aura == null &&
                target.Power.DeathrattleTask == null && target.Power.PowerTask == null && !ExternalActor(target)))
                Errors.Add(path + " missing attachment power");
            // A vanilla token is valid without a script. An active definition or
            // collectible cannot silently degrade to a vanilla body.
            if (!target.Implemented && (target.Collectible || target.Type != CardType.MINION ||
                target[GameTag.BATTLECRY] != 0 || target.Deathrattle || target.ChooseOne || target.Combo ||
                target[GameTag.TRIGGER_VISUAL] != 0 || target.Health <= 0 ||
                target.Power?.PowerTask != null || target.Power?.Trigger != null))
                Errors.Add(path + " unimplemented dependency");
            Visit(target, path);
        }

        // Retained actors, stat entry setters and damage prevention are consumed
        // outside Enchant. The Curse marker is visual, its tick checks the giver's board.
        private static readonly PropertyInfo Retained = typeof(Power)
            .GetProperty("RetainEnchantmentActor", BindingFlags.NonPublic | BindingFlags.Instance);
        private static Func<Card, bool> Retainer(System.Type rules) =>
            rules.GetMethod("RetainActor", BindingFlags.NonPublic | BindingFlags.Static).CreateDelegate<Func<Card, bool>>();
        private static readonly Func<Card, bool> EntrySetter = Retainer(typeof(StatGainRules));
        private static readonly Func<Card, bool> DamagePrevention = Retainer(typeof(CombatRules));
        private static bool ExternalActor(Card card) => (bool)Retained.GetValue(card.Power) || EntrySetter(card) ||
            DamagePrevention(card) || card == Fixture("TSC_959e", 89022);

        private void CheckSpell(Card c, string path)
        {
            if (c.Type != CardType.SPELL || c.ChooseOne || QuestDefinition.TryGet(c.AssetId, out _)) return;
            var p = c.Power;
            // Start-of-game split cards and unplayable hand markers resolve outside casting.
            if (c[GameTag.START_OF_GAME] != 0 ||
                !c.Collectible && c[GameTag.HIDE_STATS] != 0 && c.PlayAvailabilityPredicate != null) return;
            if (p?.PowerTask == null && p?.Trigger == null && p?.HandEntryTask == null &&
                p?.ComboTask == null && p?.TopdeckTask == null)
                Errors.Add(path + " empty spell");
        }

        internal void Visit(Card c, string path)
        {
            if (!Visited.Add(c.AssetId)) return;
            var p = c.Power;
            bool quest = QuestDefinition.TryGet(c.AssetId, out var definition);
            bool module = EffectModules.ByDbfId.ContainsKey(c.AssetId);

            void Named(string role, string id, CardType? expected = null, Use use = Use.Definition) =>
                Link(path, $"{role}({id})", Cards.TryFromId(id, out var card) ? card : null, expected, use);
            void Tagged(GameTag tag, CardType? expected = null, Use use = Use.Definition) =>
                Link(path, $"{tag}({c[tag]})", Cards.FromAssetId(c[tag]), expected, use);

            if (c[GameTag.BATTLECRY] != 0 && p?.PowerTask == null &&
                // Minecart Cruiser's Battlecry runs in the shared OverloadBlocked hook.
                !(c == Fixture("WW_326", 100016) && module && c.HasOverload && c.Overload == 2))
                Errors.Add(path + " missing Battlecry task");
            if (c.Combo && p?.ComboTask == null && p?.PowerTask == null)
                Errors.Add(path + " missing Combo task");
            if (c.Deathrattle && p?.DeathrattleTask == null && p?.Trigger == null &&
                !(c[GameTag.BATTLECRY] != 0 && p?.PowerTask != null) && c[DeathContextRules.TrackCombatKills] == 0)
            {
                // PlayCard attaches the captured spell to the subject, which has no intrinsic task.
                if (c == Fixture("BOT_558", 49265))
                {
                    var actor = Resolve(Fixture("BOT_558e", 49546));
                    Link(path, "captured spell", actor, CardType.ENCHANTMENT);
                    if (actor.Power?.DeathrattleTask == null) Errors.Add(path + " missing capture Deathrattle");
                }
                else Errors.Add(path + " missing Deathrattle");
            }
            if (c.Type == CardType.LOCATION && p?.LocationActivation?.Task == null)
                Errors.Add(path + " missing location activation");
            if (c.IsQuest && !quest && p?.Trigger == null)
                Errors.Add(path + " missing quest handler");
            if (c.Collectible) CheckSpell(c, path);
            // AV_258pt7 is the transient hero power replaced by the two invocation choices.
            if (c.Type == CardType.HERO_POWER && !c.ChooseOne && p?.PowerTask == null &&
                p?.Trigger == null && p?.Aura == null && !(c == Fixture("AV_258pt7", 82021) && module))
                Errors.Add(path + " empty hero power");

            if (c.ChooseOne)
            {
                try
                {
                    var options = Options(c);
                    if (options.Length < 2 || options.Distinct().Count() != options.Length)
                        Errors.Add(path + " missing or duplicate options");
                    foreach (var branch in options) Link(path, "ChooseOne", branch, use: Use.Option);
                }
                catch (KeyNotFoundException ex) { Errors.Add(path + " unresolved option " + ex.Message); }
            }
            if (QuestGroups.TryGetValue(c.AssetId, out var components))
                foreach (var id in components) Named("component quest", id, CardType.SPELL, Use.Playable);
            if (quest)
            {
                CardType? kind = definition.RewardKind switch
                {
                    QuestRewardKind.HeroPower => CardType.HERO_POWER,
                    QuestRewardKind.PlayerEffect => CardType.ENCHANTMENT,
                    _ => null
                };
                Named("quest reward", definition.RewardCardId, kind,
                    definition.RewardKind == QuestRewardKind.CardToHand ? Use.Playable : Use.Definition);
            }
            // The printed next stage and the granted effect can be different.
            if (c.IsQuest && !quest && c[GameTag.QUEST_REWARD_DATABASE_ID] == 0)
                Errors.Add(path + " missing fixed quest reward");
            if (c[GameTag.QUEST_REWARD_DATABASE_ID] != 0) Tagged(GameTag.QUEST_REWARD_DATABASE_ID);
            if ((c.Type == CardType.HERO && c.Collectible) || c[GameTag.HERO_POWER] != 0)
                Tagged(GameTag.HERO_POWER, CardType.HERO_POWER);
            if (c.TwinSpell) Tagged(GameTag.TWINSPELL_COPY, CardType.SPELL, Use.Playable);
            const GameTag finalQuestlineReward = (GameTag)1992;
            if (c[QuestRules.QuestlineTag] != 0 && c.Collectible) Tagged(finalQuestlineReward, CardType.MINION);
            if (c[GameTag.FORGE] != 0) Tagged(GameTag.FORGES_INTO, c.Type, Use.Playable);
            if (c.HandProgress != null)
            {
                // Upgrade may turn a spell into a minion. OnHandEntry requires the initial counter.
                if (c.HandProgress.Initial != c[GameTag.TAG_SCRIPT_DATA_NUM_1]) Errors.Add(path + " invalid hand counter");
                Named("hand", c.HandProgress.TargetId, use: Use.Playable);
            }
            if (c.Shatter != null)
            {
                Named("first half", c.Shatter.FirstHalfId, CardType.SPELL);
                Named("second half", c.Shatter.SecondHalfId, CardType.SPELL);
            }
            if (c.Dormant?.ConditionId != null) Named("dormant", c.Dormant.ConditionId, CardType.ENCHANTMENT);
            if (c.Dormant?.WhileDormantId != null) Named("asleep", c.Dormant.WhileDormantId, CardType.ENCHANTMENT);
            if (c.Type == CardType.MINION && c.Modular)
            {
                Link(path, "magnetic", MagneticTask.MagneticEnchantment(c), CardType.ENCHANTMENT);
            }
            const GameTag colossal = (GameTag)2247, titan = (GameTag)2772, fabled = (GameTag)4085;
            if (c[colossal] != 0 && !(c.ColossalAppendageIds?.Count > 0)) Errors.Add(path + " missing appendages");
            foreach (var id in c.ColossalAppendageIds ?? Array.Empty<string>()) Named("appendage", id, CardType.MINION);
            if (c[titan] != 0)
            {
                var abilities = TitanRules.Catalog(c.Id);
                if (abilities.Distinct().Count() != 3) Errors.Add(path + " missing Titan abilities");
                foreach (var id in abilities) Named("Titan", id, CardType.SPELL);
            }
            if (c[fabled] != 0 && !FabledRules.IsFabled(c.Id)) Errors.Add(path + " missing fabled bundle");
            foreach (var id in FabledRules.Bundle(c.Id)) Named("fabled", id, use: Use.Playable);
            foreach (var id in c.Entourage ?? Array.Empty<string>()) Named("entourage", id);
            var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
            Inspect(p, path, seen);
            Inspect(c.Dormant?.OnAwaken, path, seen);
        }

        // Follow only typed recipe components. Null Card fields may mean a stack operand.
        // No arbitrary object graph traversal or execution of custom tasks.
        private void Inspect(object node, string path, HashSet<object> seen)
        {
            if (node == null || !seen.Add(node)) return;
            if (node is Trigger { SingleTask: null } && node.GetType() == typeof(Trigger))
                Errors.Add(path + " empty trigger");
            if (node is SuspendableTask recipe)
            {
                Steps(Recipe(recipe.RecipeKey));
                return;
            }
            void Steps(ISimpleTask[] steps)
            {
                if (steps.Length == 0 || steps.Any(s => s == null)) Errors.Add(path + " empty task sequence");
                foreach (var step in steps) Inspect(step, path, seen);
            }

            foreach (var field in node.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                var value = field.GetValue(node);
                if (value == null && field.FieldType == typeof(Card) &&
                    node is AddEnchantmentTask or TransformTask or QuestProgressTask or AddCardTo)
                    Errors.Add($"{path} missing {node.GetType().Name} target");
                switch (value)
                {
                    case Card target:
                        CardType? expected = node switch
                        {
                            SummonTask or SummonOpTask or SummonNumberTask or TransformTask => CardType.MINION,
                            WeaponTask or ReplaceWeaponTask => CardType.WEAPON,
                            ReplaceHeroPower => CardType.HERO_POWER,
                            ReplaceHeroTask => field.Name switch
                            {
                                "_heroCard" => CardType.HERO, "_powerCard" => CardType.HERO_POWER,
                                "_weaponCard" => CardType.WEAPON, _ => null
                            },
                            AddEnchantmentTask or SwapAttackHealthTask or IAura => CardType.ENCHANTMENT,
                            _ => null
                        };
                        var use = node switch
                        {
                            AddEnchantmentTask => Use.Attachment,
                            AddCardTo or ChangeEntityTask or QuestProgressTask => Use.Playable,
                            _ => Use.Definition
                        };
                        Link(path, node.GetType().Name, target, expected, use);
                        break;
                    case ISimpleTask[] steps: Steps(steps); break;
                    case IEnumerable<Trigger> triggers:
                        foreach (var trigger in triggers) Inspect(trigger, path, seen);
                        break;
                    case IEnumerable<IAura> auras:
                        foreach (var aura in auras) Inspect(aura, path, seen);
                        break;
                    case ISimpleTask or Trigger or IAura or LocationActivation:
                        Inspect(value, path, seen);
                        break;
                }
            }
        }
    }

    private static void NegativeControls()
    {
        // Only cloned definitions are changed. Card.Clone copies tags but shares Power.
        void Reject(Card root, string reason, Card replacement = null, bool current = false)
        {
            var audit = new Audit(replacement, current);
            audit.Visit(audit.Resolve(root), Label(root));
            Require(audit.Errors.Any(e => e.Contains(reason, StringComparison.Ordinal)),
                $"{Label(root)} negative control missed {reason}");
        }
        var spell = Fixture("CS2_029", 315).Clone();
        spell.Power = new Power();
        Reject(spell, "empty spell");
        var option = Fixture("EX1_154a", 253).Clone();
        option.Power = null;
        Reject(Fixture("EX1_154", 836), "missing branch task", option);
        var reward = Fixture("SW_028t5", 67551).Clone();
        reward.Power = new Power();
        Reject(Fixture("SW_028", 64280), "missing Battlecry task", reward);
        var forged = Fixture("TTN_724", 97726).Clone();
        forged.Tags[GameTag.FORGES_INTO] = int.MaxValue;
        Reject(forged, "missing definition");
        var nested = Fixture("EX1_383", 890).Clone();
        nested.Power = new Power { DeathrattleTask = StateTaskList.Chain(new WeaponTask(spell.Id)) };
        Reject(nested, "expected WEAPON");
        var summon = Fixture("EX1_154a", 253).Clone();
        summon.Power = new Power { PowerTask = new SummonTask(summon.Id) };
        Reject(summon, "expected MINION");
        var held = Fixture("MAW_003t", 79545).Clone();
        held.Implemented = false;
        Reject(Fixture("MAW_003", 79542), "unimplemented dependency", held);
        var attachment = Fixture("CS2_092e", 803).Clone();
        attachment.Power = new Power();
        Reject(Fixture("CS2_092", 943), "missing attachment power", attachment);
        var upgrade = Fixture("MAW_003t", 79545).Clone();
        upgrade.Power = new Power();
        Reject(Fixture("MAW_003", 79542), "empty spell", upgrade);
        var transform = Fixture("EX1_246", 766).Clone();
        transform.Power = new Power { PowerTask = new TransformTask(spell, EntityType.TARGET) };
        Reject(transform, "expected MINION");
        var location = Fixture("BE_251", 129787).Clone();
        location.Power = new Power();
        Reject(location, "missing location activation");
        var power = ConstructedPrintings.Current(Cards.FromId("EX1_tk33")).Clone();
        power.Power = new Power();
        Reject(Fixture("EX1_323", 777), "empty hero power", power, current: true);
        var capture = ConstructedPrintings.Current(Fixture("BOT_558e", 49546)).Clone();
        capture.Power = new Power();
        Reject(Fixture("BOT_558", 49265), "missing capture Deathrattle", capture, current: true);
        var passive = new Audit();
        foreach (var card in new[] { Fixture("CS2_106", 401), Fixture("BOT_218", 48100),
                     Fixture("TTN_724", 97726), Fixture("JAIL_801", 126407), Fixture("TRL_541", 50454),
                     Fixture("AT_098", 2573), Fixture("AT_132", 2736) })
            passive.Visit(card, Label(card));
        Require(passive.Errors.Count == 0, string.Join(", ", passive.Errors));
    }
}
