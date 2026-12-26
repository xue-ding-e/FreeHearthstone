using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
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
    /// Final Forge batch: the last two collectible Forge cards, with their printed forged tokens and printed support
    /// enchantments. Official DBF ids, English names/texts, stats, classes, rarities and tags come from
    /// facts/violet-hold-2026-09.json; names and texts were cross-checked against the pinned 37.2.0.258741 zhCN
    /// catalog (健身肌器人 / 练无止境 / 自然之拥 and their printed tokens). Both use the shared tag-driven
    /// <see cref="Actions.ForgeRules"/> / <see cref="PlayerTasks.ForgeCardTask"/> transform: a FORGE=1 card with
    /// FORGES_INTO spends its printed DECK_ACTION_COST (2 Mana) and becomes its forged definition in the same hand
    /// slot, keeping entity id and enchantments. The ordinary forged tokens lose FORGE/FORGES_INTO and cannot be
    /// forged again.
    ///
    ///   YOG_525 健身肌器人 (Muscle-o-Tron) -3-mana Paladin Common 2/4 Mech, mini-set, Battlecry: Give all minions in
    ///     your hand +1/+1. Forge: +2/+2 instead. The base Battlecry snapshots the controller's actual hand minions at
    ///     resolution and attaches the printed YOG_525e "Grind Never Stops" +1/+1 enchantment to each; the forged
    ///     token YOG_525t attaches the printed YOG_525e1 "Grind NEVER Stops" +2/+2 enchantment instead. Spells,
    ///     weapons, locations, hero cards, the battlefield and the opponent's hand are untouched, cards that enter
    ///     hand later are not included, and every Battlecry repetition (Brann, etc.) applies the attachment again.
    ///
    ///   TTN_951 自然之拥 (Embrace of Nature) -2-mana Druid Rare Nature spell: Draw a Choose One card. Forge: It has
    ///     both effects combined. Both sides select one physical card in the controller's deck that actually carries
    ///     the printed CHOOSE_ONE (443) tag itself (any class/type; Choose One option cards and cards that merely
    ///     reference the mechanic in RefTags, such as TTN_951 itself, are not eligible). The draw runs through the
    ///     ordinary draw pipeline: hand limit overdraw burns the chosen card, draw triggers fire, and no eligible
    ///     card means no draw and no fatigue. The forged token TTN_951t additionally grants that drawn card the
    ///     official per-entity CHOOSE_BOTH (419) tag: the same marker Fandral's controller aura and Noxious Bribe's
    ///     official JAIL_861e enchantment install, read by <see cref="Generic.UsesChooseBoth"/> when the card is
    ///     played, so both printed option cards activate together. The marker only exists on the card that actually
    ///     reached hand (not on a burned card, not on other Choose One cards, not on the controller) and lives on
    ///     the entity as a native tag, so it survives turns, cloning, snapshots and play. The official catalog has
    ///     no printed TTN_951e enchantment (only TTN_951 and TTN_951t exist), so no synthetic card is invented: the
    ///     native CHOOSE_BOTH tag is published as an ordinary TAG_CHANGE and consumed by the existing Choose One
    ///     resolution.
    ///
    /// Registered by <see cref="WildModules"/> beside the other Wild modules and excluded from the frozen legacy
    /// random pools. Neither card picks from a random generation pool: TTN_951/TTN_951t draw from the actual deck,
    /// so no <c>[OfflinePool]</c> is declared for this batch.
    /// </summary>
    internal static class WildForgeLastBatch
    {
        internal const int Titans = 1858;
        private const int MiniSetTag = 1824;

        // ---- YOG_525 / YOG_525t and the printed hand-buff enchantments YOG_525e / YOG_525e1 ----
        internal const string MuscleOTronId = "YOG_525";
        internal const int MuscleOTronDbf = 101112;
        internal const string ForgedMuscleOTronId = "YOG_525t";
        internal const int ForgedMuscleOTronDbf = 101113;
        internal const string GrindNeverStopsId = "YOG_525e";
        internal const int GrindNeverStopsDbf = 101864;
        internal const string GrindNeverStopsBigId = "YOG_525e1";
        internal const int GrindNeverStopsBigDbf = 108375;

        // ---- TTN_951 / TTN_951t ----
        internal const string EmbraceOfNatureId = "TTN_951";
        internal const int EmbraceOfNatureDbf = 97649;
        internal const string ForgedEmbraceOfNatureId = "TTN_951t";
        internal const int ForgedEmbraceOfNatureDbf = 98335;

        // ---- official printed texts (English facts rows; zhCN rows cross-checked in the proof) ----
        private const string MuscleText = "[x]<b>Battlecry:</b> Give all minions\nin your hand +1/+1.\n<b>Forge:</b> +2/+2 instead.";
        private const string ForgedMuscleText = "[x]<b>Forged</b>\n<b>Battlecry:</b> Give all minions\nin your hand +2/+2.";
        private const string GrindText = "+1/+1.";
        private const string GrindBigText = "+2/+2.";
        private const string EmbraceText = "Draw a <b>Choose_One</b>\ncard. <b>Forge:</b> It has both effects combined.";
        private const string ForgedEmbraceText = "[x]<b>Forged</b>\n Draw a <b>Choose One</b>\ncard. It has both\n effects combined. ";

        // A Choose One card carries CHOOSE_ONE (443) in its own printed native tags; the option cards and cards that
        // merely reference the mechanic (e.g. TTN_951's RefTags) are not Choose One cards.
        private static readonly SelfCondition ChooseOneCard =
            new SelfCondition(p => p.Card.ChooseOne && p.Card[GameTag.CHOOSE_ONE] == 1);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // ================================================================ YOG_525 / YOG_525t / YOG_525e / YOG_525e1
            // [YOG_525] 健身肌器人 (Muscle-o-Tron) -3-mana Paladin Common 2/4 Mechanical, TITANS mini-set:
            // Battlecry: Give all minions in your hand +1/+1. Forge: +2/+2 instead.
            register(MuscleOTronDbf, MuscleOTronId, card =>
            {
                RequireMinion(card, MuscleOTronId, "Muscle-o-Tron", CardClass.PALADIN, Rarity.COMMON, 3, 2, 4, Titans, true, MuscleText);
                Require(card.IsRace(Race.MECHANICAL) && card.Races.Count == 1
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card[GameTag.TAUNT] == 0 && card[GameTag.DIVINE_SHIELD] == 0 && card[GameTag.RUSH] == 0
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card[(GameTag)MiniSetTag] == 1
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedMuscleOTronDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedMuscleOTronDbf,
                    MuscleOTronId, "Battlecry Mechanical Paladin mini-set + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = BuffHandMinions(GrindNeverStopsId) };
            });
            // [YOG_525t] 健身肌器人 (Muscle-o-Tron) -the printed forged token: 3-mana Paladin 2/4 Mechanical with
            // Battlecry: Give all minions in your hand +2/+2. Ordinary forged token: no FORGE/FORGES_INTO.
            register(ForgedMuscleOTronDbf, ForgedMuscleOTronId, card =>
            {
                RequireMinion(card, ForgedMuscleOTronId, "Muscle-o-Tron", CardClass.PALADIN, Rarity.COMMON, 3, 2, 4, Titans, false, ForgedMuscleText);
                Require(card.IsRace(Race.MECHANICAL) && card.Races.Count == 1
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card[(GameTag)MiniSetTag] == 0
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == 0,
                    ForgedMuscleOTronId, "Forged Mechanical Battlecry token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = BuffHandMinions(GrindNeverStopsBigId) };
            });
            // [YOG_525e] 练无止境 (Grind Never Stops) -TITANS Neutral noncollectible enchantment: "+1/+1."
            // The printed hand-buff actor of the base Battlecry; a normal permanent stat enchantment.
            register(GrindNeverStopsDbf, GrindNeverStopsId, card =>
            {
                RequireEnchant(card, GrindNeverStopsId, "Grind Never Stops", CardClass.NEUTRAL, GrindText);
                Require(card[GameTag.HEALTH] == 0 && card[GameTag.ATK] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0,
                    GrindNeverStopsId, "Neutral noncollectible +1/+1 hand-buff actor");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });
            // [YOG_525e1] 练无止境 (Grind NEVER Stops) -TITANS Neutral noncollectible enchantment: "+2/+2."
            // The printed hand-buff actor of the forged Battlecry.
            register(GrindNeverStopsBigDbf, GrindNeverStopsBigId, card =>
            {
                RequireEnchant(card, GrindNeverStopsBigId, "Grind NEVER Stops", CardClass.NEUTRAL, GrindBigText);
                Require(card[GameTag.HEALTH] == 0 && card[GameTag.ATK] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0,
                    GrindNeverStopsBigId, "Neutral noncollectible +2/+2 hand-buff actor");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // ================================================================ TTN_951 / TTN_951t
            // [TTN_951] 自然之拥 (Embrace of Nature) -2-mana Druid Rare Nature spell:
            // Draw a Choose One card. Forge: It has both effects combined.
            register(EmbraceOfNatureDbf, EmbraceOfNatureId, card =>
            {
                RequireSpell(card, EmbraceOfNatureId, "Embrace of Nature", CardClass.DRUID, Rarity.RARE, 2, Titans, 4, true, EmbraceText);
                Require(card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedEmbraceOfNatureDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedEmbraceOfNatureDbf
                    && !card.ChooseOne && card[GameTag.CHOOSE_ONE] == 0
                    && card.RefTags.Count == 1 && card.RefTags.TryGetValue(GameTag.CHOOSE_ONE, out int refChooseOne) && refChooseOne == 1
                    && card[GameTag.MULTIPLE_CLASSES] == 0 && card[GameTag.DISCOVER] == 0,
                    EmbraceOfNatureId, "Nature spell referencing Choose One + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = DrawChooseOneTask(forged: false) };
            });
            // [TTN_951t] 自然之拥 (Embrace of Nature) -the printed forged token: 2-mana Druid Rare Nature spell:
            // Draw a Choose One card. It has both effects combined. The token is 2 Mana exactly like the base and
            // carries no Forge tags. There is no printed enchantment for it in the official catalog: the combined
            // effect is the official CHOOSE_BOTH (419) entity tag on the card that entered hand, the same per-card
            // marker Fandral's controller aura and Noxious Bribe's JAIL_861e install for Generic.UsesChooseBoth.
            register(ForgedEmbraceOfNatureDbf, ForgedEmbraceOfNatureId, card =>
            {
                RequireSpell(card, ForgedEmbraceOfNatureId, "Embrace of Nature", CardClass.DRUID, Rarity.RARE, 2, Titans, 4, false, ForgedEmbraceText);
                Require(card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == 0
                    && !card.ChooseOne && card[GameTag.CHOOSE_ONE] == 0 && card.RefTags.Count == 0
                    && card[GameTag.MULTIPLE_CLASSES] == 0 && card[GameTag.DISCOVER] == 0,
                    ForgedEmbraceOfNatureId, "Forged Nature spell token without Forge tags or Choose One reference");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = DrawChooseOneTask(forged: true) };
            });
        }

        // ---------------------------------------------------------------- scripts

        // YOG_525 / YOG_525t: "Give all minions in your hand +1/+1" / forged "+2/+2 instead". Snapshot the controller's
        // hand minions at resolution; only actual Minion cards (not spells, weapons, locations or hero cards) get the
        // printed persistent stat enchantment, added through the ordinary hand-buff path. The played Muscle-o-Tron is
        // already on the board, and the opponent's hand and the board are never part of controller.HandZone.
        private static CustomTask BuffHandMinions(string enchantId) => new CustomTask((game, controller, source, target, stack) =>
        {
            Card enchantment = Cards.FromId(enchantId);
            if (enchantment == null) return;
            foreach (var minion in controller.HandZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(game, enchantment, (IPlayable)source, minion);
        });

        // TTN_951 / TTN_951t: one physical card in the controller's deck that is itself a Choose One card. The chain
        // is the shared DrawFromDeck recipe (IncludeTask DECK -> FilterStackTask -> RandomTask(1, STACK)) with the
        // final draw step replaced for the forged side so the actually-drawn entity can be marked.
        private static ISimpleTask DrawChooseOneTask(bool forged)
        {
            var steps = new List<ISimpleTask>
            {
                new IncludeTask(EntityType.DECK),
                new FilterStackTask(ChooseOneCard),
                new RandomTask(1, EntityType.STACK)
            };
            // Base: the stock DrawStackTask (ordinary Generic.Draw: hand entry, overdraw burn, draw triggers).
            // Forged: the same draw plus the per-card combined marker on the card that reached hand.
            steps.Add(forged ? (ISimpleTask)new CustomTask(DrawChosenChooseOneCombined) : new DrawStackTask());
            return ComplexTask.Create(steps.ToArray());
        }

        // TTN_951t: draw the selected physical deck card through Generic.Draw, then give the drawn card itself the
        // official CHOOSE_BOTH (419) tag only when it actually entered the controller's hand. A full hand burns the
        // card to the graveyard before this point, so nothing is marked; a card removed from hand by a draw trigger is
        // likewise not marked. The tag setter publishes the ordinary TAG_CHANGE history row, is stored in the
        // entity's native tags and is read by Generic.UsesChooseBoth while the card is played (and by Copy).
        private static void DrawChosenChooseOneCombined(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack?.Playables == null) return;
            foreach (var selected in stack.Playables.ToArray())
            {
                if (selected?.Zone?.Type != Zone.DECK) continue;
                IPlayable drawn = Generic.Draw(controller, selected);
                if (drawn != null && drawn.Zone == controller.HandZone)
                    drawn[GameTag.CHOOSE_BOTH] = 1;
            }
        }

        // ---------------------------------------------------------------- printed-data validation

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireMinion(Card card, string id, string name, CardClass cls, Rarity rarity, int cost,
            int attack, int health, int set, bool collectible, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.MINION
                && card.Class == cls && card.Rarity == rarity && card.Cost == cost && card.ATK == attack && card.Health == health
                && (int)card.Set == set && card.Collectible == collectible && card.Text == text,
                id, "minion data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }

        private static void RequireSpell(Card card, string id, string name, CardClass cls, Rarity rarity, int cost,
            int set, int spellSchool, bool collectible, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.SPELL
                && card.Class == cls && card.Rarity == rarity && card.Cost == cost && card.ATK == 0 && card.Health == 0
                && (int)card.Set == set && card.Collectible == collectible && card[GameTag.SPELL_SCHOOL] == spellSchool
                && card.Text == text,
                id, "spell data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }

        private static void RequireEnchant(Card card, string id, string name, CardClass cls, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.ENCHANTMENT
                && card.Class == cls && card.Rarity == Rarity.INVALID && (int)card.Set == Titans && !card.Collectible
                && card[GameTag.SPELL_SCHOOL] == 0 && card.Text == text,
                id, "enchantment data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }
    }
}
