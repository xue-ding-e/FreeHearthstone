using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Objectives;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Miracle-Druid sample-deck completion batch:
    ///   生命缚誓者的礼物 (TTN_955, Lifebinder's Gift; options TTN_955A 生命缚誓者的绽放 / TTN_955B 生命缚誓者的生长;
    ///   cost enchantment TTN_955Be 生命缚誓者的生长),
    ///   米斯塔·维斯塔 (VAC_519, Mistah Vistah; objective token VAC_519t3 美丽远景),
    ///   光子炮台 (SC_753, Photon Cannon; permanent controller enchantment SC_755e 灵能之力) and
    ///   建造水晶塔 (SC_755, Construct Pylons; one-turn controller enchantment SC_755e2 灵能矩阵).
    /// Each registration pins the official 37.2.0.258741 definition before attaching its script.
    ///
    /// The Protoss faction is the printed tag 3469 on the card definition. The permanent "your Protoss minions cost
    /// (1) less this game" reduction is carried by the official controller-attached enchantment SC_755e and read in
    /// CostRules.AfterExternalCostAuras; the "next Protoss card this turn costs (2) less" reduction is carried by the
    /// official one-turn controller enchantment SC_755e2 and read/consumed at cost and payment time. Both use the
    /// engine's existing player-enchantment state, so no private counter has to enter snapshots or canonical state.
    /// </summary>
    internal static class WildDruidGiftBatch
    {
        internal const int LifebindersGiftDbf = 100093;
        internal const string LifebindersGiftId = "TTN_955";
        internal const int LifebindersBloomDbf = 100094;
        internal const string LifebindersBloomId = "TTN_955A";
        internal const int LifebindersGrowthDbf = 100095;
        internal const string LifebindersGrowthId = "TTN_955B";
        internal const int LifebindersGrowthEnchantDbf = 101995;
        internal const string LifebindersGrowthEnchantId = "TTN_955Be";
        internal const int MistahVistahDbf = 105893;
        internal const string MistahVistahId = "VAC_519";
        internal const int ScenicVistaDbf = 107900;
        internal const string ScenicVistaId = "VAC_519t3";
        internal const int PhotonCannonDbf = 113168;
        internal const string PhotonCannonId = "SC_753";
        internal const int ConstructPylonsDbf = 113173;
        internal const string ConstructPylonsId = "SC_755";
        internal const int PsionicPowerDbf = 113235;
        internal const string PsionicPowerId = "SC_755e";
        internal const int PsionicMatrixDbf = 118197;
        internal const string PsionicMatrixId = "SC_755e2";

        // Printed Heroes of StarCraft faction tag on Protoss cards (SC_753/SC_755/SC_755e* and every Protoss minion).
        internal const GameTag ProtossTag = (GameTag)3469;

        // Engine-private window marker on the Scenic Vista objective: HistoryFacts.Count when Mistah Vistah resolved.
        // Tags above 1000 are never published to PowerHistory; HsSim.Canonical ignores this bookkeeping tag like the
        // GDB_142/TID_077 counters because the replay window's observable effect is already in the HistoryFacts ledger.
        internal const GameTag VistahWindowStart = (GameTag)34843;

        private const string NatureSpellPoolName = "nature-spell";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }

            // The official option IDs use an upper-case A/B suffix, so the loader's lower-case <id>a / <id>b default
            // cannot resolve them. Map the parent explicitly, like the other upper-case Choose One prints.
            ChooseOneOptions.Overrides[LifebindersGiftId] = new[] { LifebindersBloomId, LifebindersGrowthId };

            // [TTN_955] 生命缚誓者的礼物 (Lifebinder's Gift) — 2-mana Druid Common Nature spell, TITANS (1858).
            // Choose One - Get 2 random Nature spells; or Reduce the Cost of spells in your hand by (1).
            // The parent only offers the branches; TTN_955A / TTN_955B carry the two effects.
            Add(LifebindersGiftDbf, LifebindersGiftId, card =>
            {
                Require(card.AssetId == LifebindersGiftDbf && card.Id == LifebindersGiftId && card.Name == "Lifebinder's Gift"
                    && card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1858 && card.Collectible
                    && card.Text == "<b>Choose One -</b> Get 2 random Nature spells; or Reduce the Cost of spells in your hand by (1)."
                    && card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1 && card[GameTag.SPELL_SCHOOL] == 4
                    && card[GameTag.MULTIPLE_CLASSES] == 0 && card[GameTag.BATTLECRY] == 0,
                    LifebindersGiftId, "spell data");
            });

            // [TTN_955A] 生命缚誓者的绽放 (Lifebinder's Bloom) — 2-mana Druid Nature spell option: Get 2 random Nature spells.
            Add(LifebindersBloomDbf, LifebindersBloomId, card =>
            {
                Require(card.AssetId == LifebindersBloomDbf && card.Id == LifebindersBloomId && card.Name == "Lifebinder's Bloom"
                    && card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1858 && !card.Collectible
                    && card.Text == "Get 2 random\nNature spells." && !card.ChooseOne
                    && card[GameTag.SPELL_SCHOOL] == 4 && card[GameTag.MULTIPLE_CLASSES] == 0,
                    LifebindersBloomId, "spell option data");
                card.Power = new Power { PowerTask = new CustomTask(LifebindersBloom) };
            });

            // [TTN_955B] 生命缚誓者的生长 (Lifebinder's Growth) — 2-mana Druid Nature spell option:
            // Reduce the Cost of spells in your hand by (1).
            Add(LifebindersGrowthDbf, LifebindersGrowthId, card =>
            {
                Require(card.AssetId == LifebindersGrowthDbf && card.Id == LifebindersGrowthId && card.Name == "Lifebinder's Growth"
                    && card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1858 && !card.Collectible
                    && card.Text == "Reduce the Cost\nof spells in your\nhand by (1)." && !card.ChooseOne
                    && card[GameTag.SPELL_SCHOOL] == 4 && card[GameTag.MULTIPLE_CLASSES] == 0,
                    LifebindersGrowthId, "spell option data");
                card.Power = new Power { PowerTask = new CustomTask(LifebindersGrowth) };
            });

            // [TTN_955Be] 生命缚誓者的生长 (Lifebinder's Growth) — official cost enchantment: Costs (1) less.
            Add(LifebindersGrowthEnchantDbf, LifebindersGrowthEnchantId, card =>
            {
                Require(card.AssetId == LifebindersGrowthEnchantDbf && card.Id == LifebindersGrowthEnchantId
                    && card.Name == "Lifebinder's Growth" && card.Type == CardType.ENCHANTMENT
                    && card.Class == CardClass.DRUID && card.Rarity == Rarity.INVALID && (int)card.Set == 1858
                    && !card.Collectible && card.Text == "Costs (1) less" && card[GameTag.SPELL_SCHOOL] == 0
                    && card[GameTag.MULTIPLE_CLASSES] == 0,
                    LifebindersGrowthEnchantId, "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // [VAC_519] 米斯塔·维斯塔 (Mistah Vistah) — 5-mana 5/5 Druid Legendary minion, Perils in Paradise (1905).
            // Mage Tourist. Battlecry: In 3 turns, replay every spell you've cast between now and then.
            Add(MistahVistahDbf, MistahVistahId, card =>
            {
                Require(card.AssetId == MistahVistahDbf && card.Id == MistahVistahId && card.Name == "Mistah Vistah"
                    && card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 5 && card.Health == 5
                    && card.Class == CardClass.DRUID && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1905
                    && card.Collectible && card.Races.Count == 0 && card[GameTag.ELITE] == 1
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.SPELL_SCHOOL] == 0
                    && card[GameTag.MULTIPLE_CLASSES] == 0 && card[(GameTag)3228] == 4 // TOURIST: Mage
                    && card[(GameTag)3606] == 1 && card[(GameTag)2589] == 1 && card[(GameTag)2936] == 1
                    && card[(GameTag)4357] == 1 && card[(GameTag)1724] == 1
                    && card.Text == "[x]<b>Mage Tourist</b>\n<b>Battlecry:</b> In 3 turns, replay\nevery spell you've cast\n__between now and then.",
                    MistahVistahId, "minion data");
                // HistoryFacts records the player's paid casts that Scenic Vista replays; enroll the card as a consumer.
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(VistahBattlecry) };
            });

            // [VAC_519t3] 美丽远景 (Scenic Vista) — 0-mana Druid Objective spell token, Perils in Paradise (1905):
            // In 3 turns, recast every spell you played while this was in play.
            // ObjectiveRules owns installation, the three owner-turn countdown and the due effect.
            Add(ScenicVistaDbf, ScenicVistaId, card =>
            {
                Require(card.AssetId == ScenicVistaDbf && card.Id == ScenicVistaId && card.Name == "Scenic Vista"
                    && card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1905 && !card.Collectible
                    && card.Text == "In 3 turns, recast every spell you played while this was in play."
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[GameTag.HIDE_STATS] == 1
                    && card[(GameTag)2311] == 1 && card[GameTag.TAG_SCRIPT_DATA_NUM_2] == 9239875,
                    ScenicVistaId, "objective token data");
                card.ConsumesHistory = true;
                ObjectiveRules.Declare(card, 3, new CustomTask(ReplayScenicVista));
            });

            // [SC_753] 光子炮台 (Photon Cannon) — 2-mana Protoss Druid/Mage/Priest/Rogue Common spell, Heroes of
            // StarCraft / The Great Dark Beyond (1935): Deal $3 damage. If this kills a minion, your Protoss minions
            // cost (1) less this game.
            // Multi-class prints without a single class carry MULTIPLE_CLASSES=106 (Druid/Mage/Priest/Rogue) and no
            // CLASS/SCHOOL tag; CardClassRules admits them for exactly those four classes. "Deal $3 damage." targets
            // any character (like Fireball/Hammer of Wrath), so only REQ_TARGET_TO_PLAY is set; $3 scales with Spell Damage.
            Add(PhotonCannonDbf, PhotonCannonId, card =>
            {
                Require(card.AssetId == PhotonCannonDbf && card.Id == PhotonCannonId && card.Name == "Photon Cannon"
                    && card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.INVALID
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1935 && card.Collectible
                    && card.Text == "Deal $3 damage.\nIf this kills a minion, your Protoss minions cost (1) less this game."
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 106
                    && !card.ChooseOne && card[GameTag.BATTLECRY] == 0
                    && card[ProtossTag] == 1 && card[(GameTag)1824] == 1 && card[(GameTag)1724] == 1,
                    PhotonCannonId, "spell data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(PhotonCannon) };
            });

            // [SC_755] 建造水晶塔 (Construct Pylons) — 0-mana Druid Common Protoss spell, The Great Dark Beyond (1935):
            // Your next Protoss card this turn costs (2) less.
            Add(ConstructPylonsDbf, ConstructPylonsId, card =>
            {
                Require(card.AssetId == ConstructPylonsDbf && card.Id == ConstructPylonsId && card.Name == "Construct Pylons"
                    && card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1935 && card.Collectible
                    && card.Text == "Your next Protoss card this turn costs (2) less."
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && !card.ChooseOne && card[GameTag.BATTLECRY] == 0
                    && card[ProtossTag] == 1 && card[(GameTag)1824] == 1 && card[(GameTag)1724] == 1,
                    ConstructPylonsId, "spell data");
                card.Power = new Power { PowerTask = new CustomTask(ConstructPylons) };
            });

            // [SC_755e] 灵能之力 (Psionic Power) — official Protoss Druid enchantment carried by Artanis/Sentry/
            // Photon Cannon: Your Protoss minions cost (1) less this game. One controller attachment per reduction;
            // CostRules reads them for every friendly Protoss minion card (hand, deck and future cards alike).
            Add(PsionicPowerDbf, PsionicPowerId, card =>
            {
                Require(card.AssetId == PsionicPowerDbf && card.Id == PsionicPowerId && card.Name == "Psionic Power"
                    && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1935 && !card.Collectible
                    && card.Text == "Your Protoss minions cost (1) less this game."
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 0,
                    PsionicPowerId, "enchantment data");
                card.Power = new Power();
            });

            // [SC_755e2] 灵能矩阵 (Psionic Matrix) — official one-turn Protoss Druid enchantment:
            // Your next Protoss card this turn costs (2) less. TAG_ONE_TURN_EFFECT makes Enchantment.GetInstance
            // schedule it for end-of-turn removal; CostRules reads one pending copy per discount and consumes them
            // when the controller pays for a Protoss card from hand.
            Add(PsionicMatrixDbf, PsionicMatrixId, card =>
            {
                Require(card.AssetId == PsionicMatrixDbf && card.Id == PsionicMatrixId && card.Name == "Psionic Matrix"
                    && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1935 && !card.Collectible
                    && card.Text == "Your next Protoss card this turn costs (2) less."
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1,
                    PsionicMatrixId, "enchantment data");
                card.Power = new Power();
            });
        }

        // TTN_955A declares one random Nature-spell pool for its own recipe. Like the other "get a random Nature
        // spell" cards (EDR_530 Daydreaming Pixie, TIME_033 Druid of Regrowth), the pinned offline pool supplies the
        // candidates: every collectible Nature spell in the match's generation format, any class, independent draws
        // (two draws may return the same card). The source option itself is excluded by the pool's source rule.
        [OfflinePool(LifebindersBloomId, LifebindersBloomDbf)]
        internal static PoolRequirement[] LifebindersBloomPools() => new[]
        {
            new PoolRequirement(NatureSpellPoolName, OfflinePoolDeclarations.NatureSpell(), new[] { "DRUID" })
        };

        private static void Require(bool condition, string id, string what)
        {
            if (!condition)
                throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        // ---------------------------------------------------------------- TTN_955A 生命缚誓者的绽放

        // "Get 2 random Nature spells." Two independent uniform draws from the declared Nature-spell pool, added to
        // hand one at a time through the normal AddCardTo hand path, so a full hand burns an overflow card.
        private static void LifebindersBloom(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, stack: stack);
            for (int i = 0; i < 2; i++)
            {
                Card chosen = ctx.PickRandomCard(OfflinePoolDeclarations.NatureSpell(), recipeDbfId: LifebindersBloomDbf);
                if (chosen != null) ctx.AddToHand(chosen.Id);
            }
        }

        // ---------------------------------------------------------------- TTN_955B 生命缚誓者的生长

        // "Reduce the Cost of spells in your hand by (1)." Applies the official TTN_955Be "Costs (1) less"
        // enchantment to every spell in hand when the branch resolves. Non-spells are untouched, repeated casts stack
        // another -1, and cards that enter the hand later are not affected. The cost floor at zero is CostManager's.
        private static void LifebindersGrowth(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spells = controller.HandZone.OfType<Spell>().ToArray();
            Card enchantment = Cards.FromId(LifebindersGrowthEnchantId);
            foreach (Spell spell in spells)
                Generic.AddEnchantmentBlock(game, enchantment, (IPlayable)source, spell);
        }

        // ---------------------------------------------------------------- VAC_519 米斯塔·维斯塔

        // Battlecry: install the official Scenic Vista objective in the controller's Secret zone and remember where
        // in the HistoryFacts ledger the window starts. ObjectiveRules ticks it at the start of each of the
        // controller's next three turns and runs ReplayScenicVista when the third tick completes (the start of the
        // turn three turns later: play on turn T -> due at the start of turn T+3). A full Secret zone leaves the
        // Battlecry without an objective, matching the shared ObjectiveRules installation rule.
        private static void VistahBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // Objectives share the Secret zone slots; a full zone leaves nothing to install and no dangling entity.
            if (controller.SecretZone.IsFull) return;
            var vista = (Spell)Entity.FromCard(controller, Cards.FromId(ScenicVistaId), new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id,
                [VistahWindowStart] = game.HistoryFacts.Count,
            });
            ObjectiveRules.Install(vista);
        }

        // "In 3 turns, recast every spell you played while this was in play." Replays the controller's own completed
        // paid spell casts recorded after the Battlecry window marker, in cast order. Each is a fresh automatic cast
        // with targets chosen at random (rules for a replayed spell) and a random Choose One branch; replayed casts
        // are recorded as Repeat, never as Player, so they never re-enter the Scenic Vista window. A spell with no
        // legal target at replay time fizzles through the normal automatic-cast path; the loop stops with the game.
        private static void ReplayScenicVista(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            long from = source[VistahWindowStart];
            SpellCastFact[] window = game.HistoryFacts.Query.Casts()
                .Where(f => f.Sequence > from && f.ControllerId == controller.Id
                    && f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed
                    && f.DefinitionKnown)
                .OrderBy(f => f.Sequence)
                .ToArray();
            if (window.Length == 0) return;
            var recast = new PlayTask(PlayType.SPELL, randTarget: true);
            foreach (SpellCastFact cast in window)
            {
                if (game.State == State.COMPLETE) break;
                Card definition = cast.Definition.ReadDefinition();
                Spell spell = RepeatRules.SpellFromPlay(controller, definition, cast.EntityId, new EntityData
                {
                    [GameTag.CREATOR] = source.Id,
                    [GameTag.DISPLAYED_CREATOR] = source.Id,
                });
                if (spell == null) continue;
                using (var historyCast = game.Facts.Cast(spell, HistoryCastKind.Repeat))
                {
                    historyCast.AllowBodyClaim = true;
                    recast.Process(game, controller, source, null, new TaskStack { Playables = new[] { (IPlayable)spell } });
                    historyCast.Complete();
                }
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // ---------------------------------------------------------------- SC_753 光子炮台

        // "Deal $3 damage. If this kills a minion, your Protoss minions cost (1) less this game."
        // DamageTask with spellDmg: true scales the printed $3 with Spell Damage. The death check is taken right
        // after the damage resolves, before death processing: only a minion that was alive and is now dead (Health<=0
        // or marked destroyed) counts, so a surviving minion, a prevented hit or a popped Divine Shield does not.
        // The reward is one official SC_755e controller attachment per kill (stacks; floor 0; persists all game).
        private static void PhotonCannon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Minion victim = target as Minion;
            bool wasAlive = victim != null && !victim.IsDead;
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (victim != null && wasAlive && victim.IsDead)
                CostRules.GrantProtossMinionDiscount((IPlayable)source);
        }

        // ---------------------------------------------------------------- SC_755 建造水晶塔

        // "Your next Protoss card this turn costs (2) less." Attaches one official one-turn SC_755e2 controller
        // enchantment. CostRules applies its -2 to the next Protoss card in hand (any card type) and consumes every
        // pending copy when the controller pays for that card; the one-turn actor expires at end of turn.
        private static void ConstructPylons(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            CostRules.GrantProtossNextCardDiscount((IPlayable)source);
        }
    }
}
