using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// TITANS Titan batch: TTN_429 阿曼苏尔 (Priest) and TTN_903 生命的缚誓者艾欧娜尔 (Druid), with their
    /// ability tokens and the 永恒古树 token. Official data: facts/violet-hold-2026-09.json (English names/text/DBF) and
    /// zhCN 37.2.0.258741 (names/text). The shared Titan action rules live in <see cref="TitanRules"/>.
    /// </summary>
    internal static class WildTitanBatch
    {
        internal const string AmanThul = "TTN_429";
        internal const string Eonar = "TTN_903";
        internal const string TimelessAncient = "TTN_903t4";
        private const string ShapeBuff = "TTN_429e";
        private const string StrikeGroup = "titan-aman-strike";

        /// <summary>Vision of Heroes: a random 6-Cost minion, summoned so Colossal bodies are excluded by the pool policy.</summary>
        internal static readonly OfflinePoolFilter SixCostMinion = OfflinePoolFilter.Random(type: CardType.MINION, minCost: 6, maxCost: 6);

        /// <summary>阿曼苏尔 after-ability: Discover any Legendary minion from any class (all classes plus Neutral).</summary>
        internal static readonly OfflinePoolFilter LegendaryMinionAnyClass = new OfflinePoolFilter(scope: PoolScope.Standard,
            classMode: PoolClassMode.Any, type: CardType.MINION, rarity: Rarity.LEGENDARY);

        [OfflinePool("TTN_429", 97103)]
        internal static PoolRequirement[] Pools() => new[]
        {
            new PoolRequirement("six-cost-minion", SixCostMinion, new[] { "PRIEST" }, destination: PoolDestination.Summon, allowThinExactCost: true),
            new PoolRequirement("legendary-minion-any-class", LegendaryMinionAnyClass, new[] { "PRIEST" })
        };

        // ------------------------------------------------------------------ after-ability triggers

        // "在本随从使用一个技能后，发现任意职业的传说随从牌。" The chosen offer moves from SETASIDE to hand; a full hand burns it.
        private static readonly ISimpleTask[] AmanThulAfterAbility =
        {
            new DiscoverThenContinueTask(LegendaryMinionAnyClass, recipeDbfId: 97103),
            new CustomTask((g, c, s, t, stack) =>
            {
                var chosen = stack.Playables.LastOrDefault();
                if (chosen != null && chosen.Zone == c.SetasideZone)
                    Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            })
        };

        // "在本随从使用一个技能后，召唤一棵5/5并具有嘲讽的古树。" A full board spends the ability and the trigger without a summon.
        private static readonly ISimpleTask[] EonarAfterAbility =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (c.BoardZone.IsFull) return;
                new EffectContext(g, c.Id, stack.Number2).Summon(TimelessAncient);
            })
        };

        // ------------------------------------------------------------------ TTN_429 阿曼苏尔 abilities

        // TTN_429t 塑造星辰: Choose a non-Titan minion. Summon a copy of it with +2/+2.
        // CapturedBoard freezes the legal non-Titan targets so the selector offers exactly them; the copy keeps the
        // source's board state and receives TTN_429e (众神之父的威能, +2/+2). A full board still spends the ability.
        private static readonly ISimpleTask[] ShapeTasks =
        {
            new CustomTask((g, c, s, t, stack) => g.Resolution.CurrentEffect.CapturedCandidateIds =
                TitanRules.ShapeTheStarsTargets(c).Select(m => m.Id).ToArray()),
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.CapturedBoard, SelectorSide.Both, cardType: CardType.MINION)),
            TitanRules.Power((g, c, s, t, stack) =>
            {
                int id = g.Resolution.CurrentEffect?.LastSelectionEntityId ?? 0;
                if (id == 0 || !g.IdEntityDic.TryGetValue(id, out var entity) || !(entity is Minion original)) return;
                if (original[(GameTag)2772] != 0 || original.Zone != original.Controller.BoardZone
                    || original.IsDead || original.ToBeDestroyed || original.Untouchable || c.BoardZone.IsFull) return;
                Generic.Copy(c, s, original, Zone.PLAY, preserveBoardMinionState: true,
                    initialize: copy => Generic.AddEnchantmentBlock(g, Cards.FromId(ShapeBuff), (IPlayable)s, copy));
            }, targeted: true)
        };

        // TTN_429t2 扫出历史: Choose two enemy minions. Remove them from the game.
        // Two sequential target choices: the first from all legal enemies, the second excluding the first pick. The
        // removed minions do not die (no Deathrattles, no graveyard). Fewer than two legal enemies makes the ability unusable.
        private static readonly ISimpleTask[] StrikeTasks =
        {
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy,
                cardType: CardType.MINION, groupKey: StrikeGroup)),
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy,
                cardType: CardType.MINION, groupKey: StrikeGroup, excludeEarlierPicks: true)),
            TitanRules.Power((g, c, s, t, stack) =>
            {
                var frame = g.Resolution.CurrentEffect;
                if (frame == null) return;
                foreach (int id in frame.SelectedInGroup.ToArray())
                {
                    if (!g.IdEntityDic.TryGetValue(id, out var entity) || !(entity is Minion minion)) continue;
                    if (minion.Controller != c.Opponent || minion.Zone != c.Opponent.BoardZone
                        || minion.IsDead || minion.ToBeDestroyed || minion.Untouchable) continue;
                    Generic.RemoveMinionFromGame(minion);
                }
                g.AuraUpdate();
            })
        };

        // TTN_429t3 英雄视界: Summon a random 6-Cost minion. Give it Taunt and Lifesteal.
        private static readonly ISimpleTask[] VisionTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (c.BoardZone.IsFull) return;
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                var pick = ctx.PickRandomCard(SixCostMinion, recipeDbfId: 97103);
                if (pick == null) return;
                var minion = (Minion)Entity.FromCard(c, pick);
                new Effect(GameTag.TAUNT, EffectOperator.SET, 1).ApplyTo(minion);
                new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1).ApplyTo(minion);
                Generic.SummonBlock(g, minion, -1, s);
            })
        };

        internal static readonly SuspendableTask AmanThulAbilities = TitanRules.Recipe("engine/titan/amanthul/v1", AmanThul, AmanThulAfterAbility,
            TitanRules.Branch("engine/titan/amanthul/shape/v1", 0, ShapeTasks),
            TitanRules.Branch("engine/titan/amanthul/strike/v1", 1, StrikeTasks),
            TitanRules.Branch("engine/titan/amanthul/vision/v1", 2, VisionTasks));

        // ------------------------------------------------------------------ TTN_903 生命的缚誓者艾欧娜尔 abilities

        // TTN_903t 自行生长: Draw cards until your hand is full. Shared engine helper stops at a full hand or an empty deck.
        private static readonly ISimpleTask[] GrowthTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                new EffectContext(g, c.Id, s.Id, stack: stack).DrawUntilHandFull();
            })
        };

        // TTN_903t2 丰饶收获: Restore your hero to full Health.
        private static readonly ISimpleTask[] HarvestTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (c.Hero == null || c.Hero.Damage <= 0) return;
                new EffectContext(g, c.Id, s.Id, stack: stack).Heal(c.Hero.Id, c.Hero.Damage);
            })
        };

        // TTN_903t3 繁茂似锦: Refresh your Mana Crystals.
        private static readonly ISimpleTask[] FlourishTasks =
        {
            TitanRules.Power((g, c, s, t, stack) => { c.UsedMana = 0; })
        };

        internal static readonly SuspendableTask EonarAbilities = TitanRules.Recipe("engine/titan/eonar/v1", Eonar, EonarAfterAbility,
            TitanRules.Branch("engine/titan/eonar/growth/v1", 0, GrowthTasks),
            TitanRules.Branch("engine/titan/eonar/harvest/v1", 1, HarvestTasks),
            TitanRules.Branch("engine/titan/eonar/flourish/v1", 2, FlourishTasks));

        // ------------------------------------------------------------------ registration

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Titan(int dbf, string id)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Power = new Power();
                });
            }

            void Token(int dbf, string id)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Power = new Power();
                });
            }

            // Collectible Titans (TITANS set): the TITAN marker (tag 2772) and ACTIVATABLE_MINION (tag 4786) come from facts.
            Titan(97103, AmanThul);     // 阿曼苏尔 (Aman'Thul), 7-mana Priest Legendary 3/10
            Titan(96671, Eonar);       // 生命的缚誓者艾欧娜尔 (Eonar, the Life-Binder), 10-mana Druid Legendary 5/7

            // Ability tokens (0-Cost hidden-stat spells; presented by the ability choice and consumed by the recipe).
            Token(97105, "TTN_429t");   // 塑造星辰 (Shape the Stars)
            Token(97106, "TTN_429t2");  // 扫出历史 (Strike from History)
            Token(97107, "TTN_429t3");  // 英雄视界 (Vision of Heroes)
            Token(96707, "TTN_903t");   // 自行生长 (Spontaneous Growth)
            Token(96708, "TTN_903t2");  // 丰饶收获 (Bountiful Harvest)
            Token(96709, "TTN_903t3");  // 繁茂似锦 (Flourish)

            // TTN_903t4 永恒古树 (Timeless Ancient): 5-mana 5/5 Druid Taunt minion token summoned after Eonar's abilities.
            Token(97457, TimelessAncient);
            // TTN_429e 众神之父的威能 (+2/+2) is already registered by TitanographerOsk; Shape the Stars reuses it.
        }
    }
}
