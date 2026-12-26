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
        private const int BoxContents = 108611, NemsyDraw = 104852;

        private static void RegisterWorkshopPayloads(Action<int, string, Action<Card>> add)
        {
            add(103124, "TOY_504", card => card.Power = new Power { PowerTask = new CustomTask(Hagatha) });
            add(103125, "TOY_504t", card =>
            {
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, PayloadRules.FirstReference);
                TaughtSpellRules.ConfigureBattlecry(card, chooseMode: true);
            });
            add(104852, "TOY_524", card => card.Power = new Power
            {
                PowerTask = new CustomTask(DrawForNemsy), DeathrattleTask = new CustomTask(SwapNemsy)
            });
            add(105472, "TOY_879", card => card.Power = new Power { PowerTask = new CustomTask(Repackage) });
            add(108611, "TOY_879t", card =>
            {
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, BoxCount);
                card.Power = new Power { PowerTask = new CustomTask(Unpack) };
            });
            add(112874, "TOY_879e", card => card.Power = new Power { RetainEnchantmentActor = true });
        }

        private static int BoxCount(IPlayable box) => PayloadRules.Entries(box, BoxContents).Length;

        private static void Hagatha(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            for (int i = 0; i < 2; i++)
            {
                var drawn = ctx.DrawWhere(p => p is Spell && p.Cost >= 5);
                if (drawn?.Zone != c.HandZone || !(drawn is Spell)) continue;
                var spell = drawn.Card;
                int size = drawn.Cost;
                var slime = (Minion)Generic.ChangeEntityBlock(c, drawn, Cards.FromId("TOY_504t"), true);
                slime.AttackDamage = size;
                slime.BaseHealth = size;
                CostRules.AddModifier(slime, EffectOperator.SET, size);
                var taught = PayloadRules.StoreCard(slime, 1, spell, PayloadPolicy.Copy | PayloadPolicy.Silence | PayloadPolicy.ShowOwner);
                slime[GameTag.TAG_SCRIPT_DATA_NUM_1] = taught.Id;
            }
        }

        private static void DrawForNemsy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = new EffectContext(g, c.Id, s.Id, stack: stack).DrawWhere(p => p is Minion m && m.IsRace(Race.DEMON));
            if (drawn?.Zone == c.HandZone)
                PayloadRules.StoreValue(s, NemsyDraw, drawn.Id);
        }

        private static void SwapNemsy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion host)) return;
            var link = PayloadRules.Entries(host, NemsyDraw).LastOrDefault();
            if (link == null || !g.IdEntityDic.TryGetValue(link[PayloadRules.Value], out var linked) ||
                !(linked is Minion incoming) || incoming.Zone != c.HandZone) return;
            bool live = host.Zone == c.BoardZone;
            if (!live && c.BoardZone.IsFull) return;
            int slot = live ? host.ZonePosition : host.LastBoardPosition;
            c.HandZone.Remove(incoming);
            if (live) Generic.ReturnToHandBlock(c, host);
            else Generic.AddHandPhase(c, WorkshopCard(c, host, host.Card));
            Generic.SummonBlock(g, incoming, slot, host);
        }

        private static void Repackage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var box = WorkshopCard(c.Opponent, s, Cards.FromId("TOY_879t"));
            foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                .Where(m => !m.IsDead && !CoopRules.LockedOnBoard(g, m)).ToArray())
            {
                PayloadRules.StoreCard(box, BoxContents, m.Card, PayloadPolicy.Copy);
                Generic.RemoveMinionFromGame(m);
            }
            int count = PayloadRules.Entries(box, BoxContents).Length;
            box[GameTag.TAG_SCRIPT_DATA_NUM_1] = count;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_879e"), (IPlayable)s, box, count);
            Generic.ShuffleIntoDeck(c.Opponent, s, box, revealGenerated: true);
        }

        private static void Unpack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var stored in PayloadRules.Entries(s, BoxContents))
                Generic.AddHandPhase(c, WorkshopCard(c, s, stored.Card));
        }
    }
}
