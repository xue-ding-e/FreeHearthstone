using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Wild Warrior armor spells from the 37.2 sample decks: Shield Shatter (AV_108), Aftershocks (DEEP_010)
    /// and Safety Goggles (TOY_907), plus Sanitize (YOG_502) and its forged token (YOG_502t).
    ///
    /// Sanitize is the first admitted Forge card. The shared Forge mechanic lives in <see cref="Actions.ForgeRules"/>
    /// and <see cref="PlayerTasks.ForgeCardTask"/>: Forge (2785) and ForgesInto (3074) drive the in-hand transform,
    /// and both halves below only script the two spell effects. The un-forged spell deals damage equal to current
    /// Armor to all minions; the forged spell gains 3 Armor first and then deals damage equal to the new Armor.
    /// Neither damage amount has a "$" in the printed text, so Spell Damage does not scale it.
    /// </summary>
    internal static class WildWarriorArmorSpells
    {
        internal const int ShieldShatterDbf = 67193;
        internal const string ShieldShatterId = "AV_108";
        internal const int AftershocksDbf = 102175;
        internal const string AftershocksId = "DEEP_010";
        internal const int SafetyGogglesDbf = 102407;
        internal const string SafetyGogglesId = "TOY_907";
        internal const int SanitizeDbf = 100875;
        internal const string SanitizeId = "YOG_502";
        internal const int ForgedSanitizeDbf = 100876;
        internal const string ForgedSanitizeId = "YOG_502t";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [AV_108] Shield Shatter - 10 Mana Warrior Rare Frost spell, Alterac Valley (1626):
            // "Deal $5 damage to all minions. Costs (1) less for each Armor you have."
            register(ShieldShatterDbf, ShieldShatterId, ConfigureShieldShatter);

            // [DEEP_010] Aftershocks - 4 Mana Shaman/Warrior Rare Nature spell, Wild West (1892):
            // "Deal $1 damage to all minions, three times. Costs (2) less if you cast a spell last turn."
            register(AftershocksDbf, AftershocksId, ConfigureAftershocks);

            // [TOY_907] Safety Goggles - 2 Mana Warrior Common spell, Whizbang's Workshop (1897):
            // "Gain 6 Armor. Costs (0) if you don't have any Armor."
            register(SafetyGogglesDbf, SafetyGogglesId, ConfigureSafetyGoggles);

            // [YOG_502] Sanitize - 4 Mana Warrior Common spell, TITANS (1858):
            // "[x]Deal damage equal to your Armor to all minions. Forge: Gain 3 Armor first."
            register(SanitizeDbf, SanitizeId, ConfigureSanitize);

            // [YOG_502t] Sanitize (Forged) - non-collectible token of YOG_502 (100876):
            // "Forged. Gain 3 Armor, then deal damage equal to your Armor to all minions."
            register(ForgedSanitizeDbf, ForgedSanitizeId, ConfigureForgedSanitize);
        }

        private static void ConfigureShieldShatter(Card card)
        {
            ValidateSpell(card, ShieldShatterId, ShieldShatterDbf, "Shield Shatter", 10, 1626, Rarity.RARE,
                spellSchool: 3, multipleClasses: 0,
                text: "[x]Deal $5 damage to all\nminions. Costs (1) less\nfor each Armor you have.");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                // $5 scales with Spell Damage for each target hit by the single AoE wave.
                PowerTask = new DamageTask(5, EntityType.ALLMINIONS, spellDmg: true),
                // Every Armor point reduces the Cost by (1), including Armor gained or lost while held.
                // AdaptiveCostEffect runs after external cost auras and CostManager floors the result at 0.
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor)
            };
        }

        private static void ConfigureAftershocks(Card card)
        {
            ValidateSpell(card, AftershocksId, AftershocksDbf, "Aftershocks", 4, 1892, Rarity.RARE,
                spellSchool: 4, multipleClasses: 640,
                text: "Deal $1 damage to all minions, three times. Costs (2) less if you cast a spell last turn.");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // The cost aura and the powered-up glow read the history ledger; enroll the card as a consumer.
            card.ConsumesHistory = true;
            card.PoweredUpWhen(CastSpellLastTurn);
            card.Power = new Power
            {
                PowerTask = new CustomTask(Aftershocks),
                Aura = new AdaptiveCostEffect(p => CastSpellLastTurn(p) ? 2 : 0)
            };
        }

        private static void ConfigureSafetyGoggles(Card card)
        {
            ValidateSpell(card, SafetyGogglesId, SafetyGogglesDbf, "Safety Goggles", 2, 1897, Rarity.COMMON,
                spellSchool: 0, multipleClasses: 0,
                text: "Gain 6 Armor.\nCosts (0) if you don't\nhave any Armor.");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                PowerTask = new ArmorTask(6),
                // "Costs (0)" is a self cost-setting effect: no Armor sets the Cost to 0; with Armor the
                // printed Cost and any other cost modifiers remain. Adaptive text is applied last by CostManager.
                Aura = new AdaptiveCostEffect(p => 0, EffectOperator.SET,
                    new SelfCondition(p => p.Controller.Hero.Armor == 0))
            };
        }

        private static void ConfigureSanitize(Card card)
        {
            ValidateSpell(card, SanitizeId, SanitizeDbf, "Sanitize", 4, 1858, Rarity.COMMON,
                spellSchool: 0, multipleClasses: 0,
                text: "[x]Deal damage equal to\nyour Armor to all minions.\n<b>Forge:</b> Gain 3 Armor first.");
            if (card[GameTag.FORGE] != 1 || card[GameTag.FORGED] != 0 || card[GameTag.FORGES_INTO] != ForgedSanitizeDbf
                || card[GameTag.DECK_ACTION_COST] != 2
                || card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] != ForgedSanitizeDbf
                || card[(GameTag)1824] != 1) // MINI_SET: YOG_502 ships in the TITANS mini-set
                throw new InvalidOperationException("Unexpected Forge printed data for YOG_502 (DBF 100875).");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // No "$" in the printed damage: the amount is read from the hero's Armor when the spell resolves, and
            // Spell Damage must not change it. DamageTask(spellDmg: false) keeps Mo'arg Artificer's spell doubling.
            card.Power = new Power { PowerTask = new CustomTask(DealArmorDamage) };
        }

        private static void ConfigureForgedSanitize(Card card)
        {
            ValidateSpell(card, ForgedSanitizeId, ForgedSanitizeDbf, "Sanitize", 4, 1858, Rarity.COMMON,
                spellSchool: 0, multipleClasses: 0,
                text: "<b>Forged</b>\nGain 3 Armor, then deal damage equal to your Armor to all minions.",
                collectible: false);
            if (card[GameTag.FORGE] != 0 || card[GameTag.FORGED] != 1 || card[GameTag.FORGES_INTO] != 0)
                throw new InvalidOperationException("Unexpected Forged printed data for YOG_502t (DBF 100876).");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // Gain 3 Armor first; the following damage task reads the updated Armor (no Spell Damage scaling).
            card.Power = new Power { PowerTask = ComplexTask.Create(new ArmorTask(3), new CustomTask(DealArmorDamage)) };
        }

        private static void DealArmorDamage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int armor = controller.Hero.Armor;
            if (armor > 0)
                new DamageTask(armor, EntityType.ALLMINIONS, spellDmg: false).Process(game, controller, source, target, stack);
        }

        // Three separate damage waves over both boards. Each wave reprocesses ALLMINIONS and Spell Damage,
        // and a cleanup boundary resolves deaths, Deathrattles and summons before the next wave (the
        // Shellnado / Defile shape). Stopping on COMPLETE avoids firing later waves after a lethal reaction.
        private static void Aftershocks(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int wave = 0; wave < 3 && game.State == State.RUNNING; wave++)
            {
                new DamageTask(1, EntityType.ALLMINIONS, spellDmg: true).Process(game, controller, source, target, stack);
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // The same previous-own-turn spell predicate used by Torrent (BT_110) and the other Black Temple
        // spell-last-turn cards: player-cast, completed, and in the controller's own previous turn window.
        private static bool CastSpellLastTurn(IPlayable source) => LegacyPoweredUpRules.CastSpellLastTurn(source);

        private static void ValidateSpell(Card card, string id, int dbf, string name, int cost, int set, Rarity rarity,
            int spellSchool, int multipleClasses, string text, bool collectible = true)
        {
            if (card.AssetId != dbf || card.Type != CardType.SPELL || card.Cost != cost
                || card.Class != CardClass.WARRIOR || card.Rarity != rarity || (int)card.Set != set
                || card.Collectible != collectible || card.Name != name || card.Text != text
                || card[GameTag.SPELL_SCHOOL] != spellSchool || card[GameTag.MULTIPLE_CLASSES] != multipleClasses)
                throw new InvalidOperationException("Unexpected printed data for " + id + " (DBF " + dbf + ").");
        }
    }
}
