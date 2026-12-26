using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class WildWhizbangBatch
    {
        private static void ApplyCompletion(Action<int, string, Action<Card>> add)
        {
            add(102381, "TOY_028", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HERO, Effects.Attack_N(2))
                {
                    Restless = true, Condition = SelfCondition.IsMyTurn
                },
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY, RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Minion m && m.Zone == c.BoardZone) m.HasStealth = false;
                    })
                }
            });
            add(103183, "TOY_028e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            add(103156, "TOY_355", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.BEAST)),
                    SingleTask = new CustomTask(FoamMarksman)
                }
            });
            add(106704, "TOY_355e2", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            add(103444, "TOY_604", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => AddTokenToHand((IPlayable)s, MiniTokenId(s.Card))),
                DeathrattleTask = new CustomTask(BoomWrench)
            });
            add(105916, "TOY_604t", card => card.Power = new Power { DeathrattleTask = new CustomTask(BoomWrench) });

            add(105516, "MIS_706", card => card.Power = new Power
            {
                PowerTask = new CustomTask(Junk), DeathrattleTask = new CustomTask(Junk)
            });
            add(105499, "MIS_700", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("client/MIS_700/v1",
                    new DiscoverThenContinueTask(PastWeapons, MarkDiscover), new CustomTask(Whack))
            });
            add(114209, "MIS_700e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1))
            });

            add(105514, "MIS_102", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/MIS_102/v1",
                        new DiscoverThenContinueTask(PlayedRattles, MarkDiscover), new CustomTask(ReturnPolicy))
                };
            });
            add(105260, "MIS_914", card => card.Power = new Power { PowerTask = new CustomTask(ProductNine) });
            RegisterWorkshopPayloads(add);
            RegisterWorkshopMagic(add);
            RegisterWorkshopBattlecries(add);
        }

        private static readonly string[] JunkCards = { "GAME_005", "WW_001t", "EX1_014t", "CS2_082" };

        private static void Junk(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) =>
            Generic.AddHandPhase(c, WorkshopCard(c, s, Cards.FromId(WorkshopPick(g, JunkCards))));

        private static IPlayable WorkshopCard(Controller c, IEntity s, Card card) =>
            Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });

        private static T WorkshopPick<T>(Game g, IReadOnlyList<T> list)
        {
            if (list.Count == 1) return list[0];
            g.OnRandomHappened(true);
            return list[g.Random.Next(list.Count)];
        }

        // The legacy Past manifest is a curated subset (it has no Paladin weapons).
        // Use the match's Wild generation and bans, excluding all current Standard identities.
        private static Card[] WorkshopPast(Game g, Controller c, IEntity s, OfflinePoolFilter filter)
        {
            var standard = new HashSet<int>(g.OfflinePools.Standard.Select(m => Cards.FromAssetId(m.DbfId).Identity));
            return OfflineCardPools.Candidates(g, c.HeroClass, filter, s.Card.AssetId, PoolDestination.Hand, controller: c)
                .Where(card => card.Implemented && card.Collectible && !standard.Contains(card.Identity))
                .GroupBy(card => card.Identity).Select(group => group.First()).ToArray();
        }

        private static void FoamMarksman(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var filter = new OfflinePoolFilter(PoolScope.Wild, type: CardType.MINION, race: Race.BEAST, rarity: Rarity.LEGENDARY);
            var pool = WorkshopPast(g, c, s, filter);
            if (pool.Length == 0) return;
            var beast = WorkshopCard(c, s, WorkshopPick(g, pool));
            Generic.AddHandPhase(c, beast);
            if (beast.Zone == c.HandZone) Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_355e2"), (IPlayable)s, beast);
        }

        private static Card[] PastWeapons(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var filter = new OfflinePoolFilter(PoolScope.Wild, PoolClassMode.Exact, CardClass.PALADIN, CardType.WEAPON);
            return SampleOffers(g, WorkshopPast(g, c, s, filter));
        }

        private static void Whack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var weapon = stack.Playables?.LastOrDefault();
            PutDiscoveredCardInHand(g, c, s, t, stack);
            if (weapon?.Zone == c.HandZone) Generic.AddEnchantmentBlock(g, Cards.FromId("MIS_700e"), (IPlayable)s, weapon);
        }

        private static void BoomWrench(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var mechs = c.BoardZone.Interactable.Where(m => !m.IsDead && m.IsRace(Race.MECHANICAL) && m.HasDeathrattle).ToArray();
            if (mechs.Length > 0) new ActivateDeathrattleTask(EntityType.TARGET).Process(g, c, s, WorkshopPick(g, mechs), stack);
        }

        private static Card[] PlayedRattles(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var distinct = new List<Card>();
            foreach (var play in g.HistoryFacts.Query.Plays().Where(f => f.ControllerId == c.Id && f.DefinitionKnown))
            {
                var card = play.Definition.ReadDefinition();
                if (card[GameTag.DEATHRATTLE] != 0 && !distinct.Any(x => x.IsSameCardAs(card))) distinct.Add(card);
            }
            return SampleOffers(g, distinct.ToArray());
        }

        private static void ReturnPolicy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            PutDiscoveredCardInHand(g, c, s, t, stack);
            new ActivateDeathrattleTask(EntityType.TARGET).Process(g, c, s, chosen, stack);
        }

        private static void ProductNine(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // Destroyed or discarded Secrets never acquire REVEALED. Snapshot before recasting.
            var triggered = c.GraveyardZone.Where(p => p.Card.IsSecret && p[GameTag.REVEALED] == 1)
                .Select(p => p.Card).ToList();
            while (triggered.Count > 0 && !c.SecretZone.IsFull && g.State == State.RUNNING)
            {
                var card = WorkshopPick(g, triggered);
                triggered.Remove(card);
                if (!c.SecretZone.HasSameCard(card)) AutoPlayRules.Play(WorkshopCard(c, s, card), s);
            }
        }
    }
}
