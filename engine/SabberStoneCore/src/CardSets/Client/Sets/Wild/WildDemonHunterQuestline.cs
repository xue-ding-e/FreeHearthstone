using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// 一决胜负 (SW_039, Final Showdown) Questline — Demon Hunter, United in Stormwind.
    /// Three stages (SW_039, SW_039t, SW_039t3) each require drawing cards in one turn and reward a
    /// discount (permanent only in historical games); the final reward is 屠魔者库尔特鲁斯 (Demonslayer Kurtrus).
    ///
    /// Official 37.2.0.258741 behavior is implemented: the stages require 5, 6 and 6 cards drawn in one turn.
    /// The frozen 37.0 facts file still prints 4, 5 and 5 (and carries quest-progress-total 4/5/5); those tags are
    /// overridden at installation by QuestDefinition.RequiredProgress, and ConstructedPrintings updates the stage texts
    /// and scopes the first two discounts to the cards drawn for each stage in current games.
    ///
    /// Progress is driven by the actual successful-draw hook: every successful draw into the owner's hand counts,
    /// including Casts-When-Drawn cards and draws during the opponent's turn; overdraw, empty-deck fatigue and draws
    /// before the Questline was played in that turn do not. The TURN_END trigger resets the stage's progress at the
    /// end of every turn, so "in one turn" is enforced for both players' turns.
    /// </summary>
    internal static class WildDemonHunterQuestline
    {
        internal const string FinalShowdownId = "SW_039";
        internal const string GainMomentumId = "SW_039t";
        internal const string CloseThePortalId = "SW_039t3";
        internal const string DemonslayerKurtrusId = "SW_039t3_t";
        internal const string FastMovesId = "SW_039te";
        internal const string FasterMovesId = "SW_039t2e";
        internal const string LudicrousSpeedId = "SW_039t3_te";

        // Official 37.2 stage requirements (facts violet-hold-2026-09 still has the pre-37.0.2 values 4/5/5).
        internal const int FinalShowdownRequired = 5;
        internal const int GainMomentumRequired = 6;
        internal const int CloseThePortalRequired = 6;

        // Player-scoped reward state and per-spell bookkeeping tags. All are > 1000 so they never enter tag-change history.
        internal const GameTag FastMovesActive = (GameTag)33130;
        internal const GameTag FasterMovesActive = (GameTag)33131;
        internal const GameTag LudicrousSpeedStacks = (GameTag)33132;
        internal const GameTag QuestDrawTurn = (GameTag)33133;
        internal const GameTag FastMovesDrawnTurn = (GameTag)33134;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [SW_039] 一决胜负 (Final Showdown) — 1-mana Demon Hunter Legendary spell, STORMWIND, Questline stage 1.
            // Questline: Draw 5 cards in one turn. Reward: Reduce the Cost of the cards drawn by (1).
            register(64375, FinalShowdownId, card =>
            {
                ValidateStage(card, 64375, FinalShowdownId, "Final Showdown",
                    "<b>Questline:</b> Draw 4 cards in one turn. <b>Reward:</b> Reduce the Cost of the cards drawn by (1).",
                    4, 1, 64376);
                Ready(card);
                QuestDefinition.Register(new QuestDefinition(64375, FinalShowdownRequired,
                    QuestRewardKind.PlayerEffect, FastMovesId));
                QuestRules.RegisterCustomReward(64375, GrantFastMoves);
                card.Power = new Power { Trigger = StageResetTrigger() };
            });

            // [SW_039t] 汲取动力 (Gain Momentum) — 1-mana Demon Hunter Legendary spell, STORMWIND, Questline stage 2.
            // Questline: Draw 6 cards in one turn. Reward: Reduce the Cost of the cards drawn by (1).
            register(64376, GainMomentumId, card =>
            {
                ValidateStage(card, 64376, GainMomentumId, "Gain Momentum",
                    "<b>Questline:</b> Draw 5 cards in one turn. <b>Reward:</b> Reduce the Cost of the cards drawn by (1).",
                    5, 2, 65243);
                Ready(card);
                QuestDefinition.Register(new QuestDefinition(64376, GainMomentumRequired,
                    QuestRewardKind.PlayerEffect, FasterMovesId));
                QuestRules.RegisterCustomReward(64376, GrantFasterMoves);
                card.Power = new Power { Trigger = StageResetTrigger() };
            });

            // [SW_039t3] 关闭传送门 (Close the Portal) — 1-mana Demon Hunter Legendary spell, STORMWIND, Questline stage 3.
            // Questline: Draw 6 cards in one turn. Reward: Demonslayer Kurtrus.
            register(65243, CloseThePortalId, card =>
            {
                ValidateStage(card, 65243, CloseThePortalId, "Close the Portal",
                    "<b>Questline:</b> Draw 5 cards in one turn.\n<b>Reward:</b> Demonslayer Kurtrus.",
                    5, 3, 67541);
                Ready(card);
                QuestDefinition.Register(new QuestDefinition(65243, CloseThePortalRequired,
                    QuestRewardKind.CardToHand, DemonslayerKurtrusId));
                card.Power = new Power { Trigger = StageResetTrigger() };
            });

            // [SW_039t3_t] 屠魔者库尔特鲁斯 (Demonslayer Kurtrus) — 5-mana 7/7 Demon Hunter minion; the final reward.
            // Battlecry: For the rest of the game, cards you draw cost (2) less.
            register(67541, DemonslayerKurtrusId, card =>
            {
                if (card.AssetId != 67541 || card.Id != DemonslayerKurtrusId || card.Name != "Demonslayer Kurtrus"
                    || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.INVALID
                    || card.Cost != 5 || card.ATK != 7 || card.Health != 7 || (int)card.Set != 1578 || card.Collectible
                    || card[GameTag.ELITE] != 1 || card[GameTag.BATTLECRY] != 1 || card.Races.Count != 0
                    || card.Text != "<b>Battlecry:</b> For the rest of the game, cards you draw cost (2) less.")
                    throw new InvalidOperationException("Unexpected printed data for " + DemonslayerKurtrusId + " (DBF 67541).");
                Ready(card);
                card.Power = new Power { PowerTask = new CustomTask(PlayDemonslayerKurtrus) };
            });

            // [SW_039te] 快速移动 (Fast Moves) — "Costs (1) less." — attached to each card drawn while Final Showdown's
            // reward is active (stage 1 reward, active until Gain Momentum's reward replaces it).
            register(65244, FastMovesId, card =>
            {
                if (card.AssetId != 65244 || card.Id != FastMovesId || card.Name != "Fast Moves"
                    || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.NEUTRAL
                    || card.Rarity != Rarity.INVALID || (int)card.Set != 1578 || card.Collectible
                    || card.Races.Count != 0 || card[GameTag.TAG_ONE_TURN_EFFECT] != 0
                    || card.Text != "Costs (1) less.")
                    throw new InvalidOperationException("Unexpected printed data for " + FastMovesId + " (DBF 65244).");
                Ready(card);
                // Keep the enchantment actor even in history-free games: Gain Momentum's reward must find and
                // upgrade this turn's Fast Moves cost effect to Faster Moves (-1 -> -2).
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)), RetainEnchantmentActor = true };
            });

            // [SW_039t2e] 更快移动 (Faster Moves) — "Costs (2) less." — attached to each card drawn once Gain Momentum's
            // reward is active, and upgrades this turn's Fast Moves cards when that reward completes.
            register(64796, FasterMovesId, card =>
            {
                if (card.AssetId != 64796 || card.Id != FasterMovesId || card.Name != "Faster Moves"
                    || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.DEMONHUNTER
                    || card.Rarity != Rarity.INVALID || (int)card.Set != 1578 || card.Collectible
                    || card.Races.Count != 0 || card[GameTag.ENCHANTMENT_INVISIBLE] != 1
                    || card.Text != "Costs (2) less.")
                    throw new InvalidOperationException("Unexpected printed data for " + FasterMovesId + " (DBF 64796).");
                Ready(card);
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)), RetainEnchantmentActor = true };
            });

            // [SW_039t3_te] 极限速度 (Ludicrous Speed) — "Costs (2) less." — one extra stacking -2 attached to each card
            // drawn after 屠魔者库尔特鲁斯's Battlecry (so with Faster Moves, drawn cards cost (4) less).
            register(67557, LudicrousSpeedId, card =>
            {
                if (card.AssetId != 67557 || card.Id != LudicrousSpeedId || card.Name != "Ludicrous Speed"
                    || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.NEUTRAL
                    || card.Rarity != Rarity.INVALID || (int)card.Set != 1578 || card.Collectible
                    || card.Races.Count != 0 || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "Costs (2) less.")
                    throw new InvalidOperationException("Unexpected printed data for " + LudicrousSpeedId + " (DBF 67557).");
                Ready(card);
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)), RetainEnchantmentActor = true };
            });
        }

        private static void ValidateStage(Card card, int dbf, string id, string name, string factsText,
            int factsProgressTotal, int part, int nextDbf)
        {
            if (card.AssetId != dbf || card.Id != id || card.Name != name
                || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.LEGENDARY
                || card.Cost != 1 || (int)card.Set != 1578 || card.Collectible != (part == 1) || card[GameTag.ELITE] != 1
                || card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0 || card.Races.Count != 0
                || card[GameTag.QUEST_PROGRESS_TOTAL] != factsProgressTotal
                || card[QuestRules.QuestlineTag] != 1 || card[(GameTag)1993] != part
                || card[GameTag.QUEST_REWARD_DATABASE_ID] != nextDbf
                || card.Text != factsText)
                throw new InvalidOperationException("Unexpected printed data for " + id + " (DBF " + dbf + ").");
            // SW_039 is the one collectible stage; the others are generated. All three are quests under the shared rules.
            if (!card.IsQuest)
                throw new InvalidOperationException("Questline stage is not recognized as a quest: " + id + ".");
        }

        private static Trigger StageResetTrigger() => new Trigger(TriggerType.TURN_END)
        {
            EitherTurn = true,
            SingleTask = new CustomTask((g, c, s, t, stack) =>
            {
                // "In one turn": progress resets at the end of every turn (our own and the opponent's).
                if (s is Spell quest && quest.Zone == quest.Controller.SecretZone)
                    quest.QuestProgress = 0;
            })
        };

        private static void Ready(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // ---------------------------------------------------------------- rewards

        private static void GrantFastMoves(Spell quest)
        {
            if (ConstructedPrintings.DiscountShowdownDraws(quest)) return;
            // Final Showdown's reward: cards drawn from now on cost (1) less. Gain Momentum's reward replaces it.
            quest.Controller[FastMovesActive] = 1;
        }

        private static void GrantFasterMoves(Spell quest)
        {
            if (ConstructedPrintings.DiscountShowdownDraws(quest)) return;
            Controller controller = quest.Controller;
            Game game = quest.Game;
            controller[FastMovesActive] = 0;
            controller[FasterMovesActive] = 1;
            // Gain Momentum also reduces the cards drawn during Final Showdown's phase this turn: any hand or deck
            // card still carrying this turn's Fast Moves is upgraded to Faster Moves (-1 becomes -2 total).
            foreach (IPlayable card in controller.HandZone.Concat(controller.DeckZone).ToArray())
            {
                if (card.AppliedEnchantments == null) continue;
                Enchantment[] actors = card.AppliedEnchantments
                    .Where(e => e.Card.Id == FastMovesId && e[FastMovesDrawnTurn] == game.Turn).ToArray();
                if (actors.Length == 0) continue;
                foreach (Enchantment actor in actors)
                {
                    // Remove the applied cost reduction before dropping the actor: permanent cost enchantments are
                    // numeric cost modifiers, so Enchantment.Remove alone would leave the -1 behind.
                    actor.Power?.Enchant?.RemoveEffect(card);
                    actor.Remove();
                }
                Generic.AddEnchantmentBlock(game, Cards.FromId(FasterMovesId), (IPlayable)quest, card);
            }
        }

        private static void PlayDemonslayerKurtrus(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            // "For the rest of the game, cards you draw cost (2) less": every Battlecry adds another -2 effect.
            controller[LudicrousSpeedStacks] = controller[LudicrousSpeedStacks] + 1;
        }

        // ---------------------------------------------------------------- draw hook and stage chaining

        /// <summary>Called by the engine after every successful draw into <paramref name="controller"/>'s hand.</summary>
        internal static void OnCardDrawn(Controller controller)
        {
            if (controller == null) return;
            Game game = controller.Game;
            if (game.State != State.RUNNING) return;

            // The hook runs right after the drawn card was appended to the right of the hand, before any draw
            // triggers or when-drawn casts. Apply the rewards that were already active before this draw updates
            // progress; the completing draw itself does not receive the reward it is completing (the following
            // draws in the same effect do).
            IPlayable drawn = controller.HandZone.LastOrDefault();
            if (drawn != null && drawn.Zone == controller.HandZone)
                ApplyRewards(controller, game, drawn);

            foreach (Spell quest in controller.SecretZone.ModernQuests.ToArray())
            {
                string next = NextStage(quest.Card.Id);
                if (quest.Card.Id != FinalShowdownId && quest.Card.Id != GainMomentumId
                    && quest.Card.Id != CloseThePortalId) continue;
                if (quest[QuestDrawTurn] != game.Turn)
                {
                    quest.QuestProgress = 0;
                    quest[QuestDrawTurn] = game.Turn;
                }
                bool advanced = QuestRules.Advance(quest);
                // Stage completion moved the spell from SECRET to the graveyard; install the next stage only
                // afterwards, and start it at 0/6 so over-achieved draws are never carried over.
                if (next != null && advanced && quest.Zone == controller.GraveyardZone)
                    InstallStage(controller, quest, next);
            }
        }

        private static string NextStage(string id) => id == FinalShowdownId ? GainMomentumId
            : id == GainMomentumId ? CloseThePortalId : null;

        private static void ApplyRewards(Controller controller, Game game, IPlayable drawn)
        {
            if (controller[FasterMovesActive] != 0)
                Generic.AddEnchantmentBlock(game, Cards.FromId(FasterMovesId), drawn, drawn);
            else if (controller[FastMovesActive] != 0)
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId(FastMovesId), drawn, drawn);
                Enchantment actor = drawn.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == FastMovesId);
                if (actor != null) actor[FastMovesDrawnTurn] = game.Turn;
            }
            int stacks = controller[LudicrousSpeedStacks];
            for (int i = 0; i < stacks; i++)
                Generic.AddEnchantmentBlock(game, Cards.FromId(LudicrousSpeedId), drawn, drawn);
        }

        private static void InstallStage(Controller controller, Spell completed, string stageId)
        {
            var next = (Spell)Entity.FromCard(controller, Cards.FromId(stageId), new EntityData
            {
                [GameTag.ZONE] = (int)Zone.SECRET,
                [GameTag.DISPLAYED_CREATOR] = completed.Id
            });
            if (!QuestRules.Install(next))
                controller.GraveyardZone.Add(next);
        }
    }
}
