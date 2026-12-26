using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Fractured in Alterac Valley batch, eighth slice: Amplified Snowflurry's free next Hero Power that Freezes its
    /// target, Tamsin's Phylactery's Discover of a dead friendly Deathrattle minion copied onto every friendly minion
    /// through the printed AV_317e Lich Perfume enchantment, and Najak Hexxen's temporary control steal with the
    /// printed AV_331e2 Dark Concoction marker. Proofs live in AlteracBatchProof.More7.cs.
    /// </summary>
    internal static class WildAlteracBatch8
    {
        private const int Alterac = 1626;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
        }

        // AV_317 Tamsin's Phylactery afterChoose: the chosen dead friendly Deathrattle minion is represented by its
        // offer playable; every friendly minion on the current board gets AV_317e carrying the copied card's DbfId
        // as ScriptTag1. AV_317e's DeathrattleTask executes that card's printed Deathrattle with the dying minion as
        // the source (the engine enqueues granted Deathrattles with source = Target, target = Enchantment).
        private static void GrantCopiedDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t == null) return;
            int dbf = t.Card.AssetId;
            Card copied;
            try { copied = Cards.FromAssetId(dbf); } catch (Exception) { return; }
            if (copied?.Power?.DeathrattleTask == null) return;
            IPlayable creator = s as IPlayable ?? c.Hero;
            foreach (var ally in c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray())
                Generic.AddEnchantmentBlock(g, Cards.FromId("AV_317e"), creator, ally, num1: dbf);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            AlteracCompletion.Apply(register);
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            // ============================================================ ALTERAC VALLEY

            // [AV_115] Amplified Snowflurry — 2-mana 2/3 Mage Common Elemental: Battlecry: Your next Hero Power costs
            // (0) and Freezes the target. A one-use controller-scoped Hero Power rule sets the next cost to 0; the
            // printed AV_115e5 Icy controller enchantment listens for the owner's INSPIRE event (fired before
            // CurrentEventData is cleared), freezes the Hero Power's target when it has one, then removes itself.
            Add(67873, "AV_115", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.MAGE && card.Cost == 2
                    && card.ATK == 2 && card.Health == 3 && (int)card.Set == Alterac, "AV_115", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        CostRules.AddNextHeroPowerRule(c, setCost: 0);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_115e5"), (IPlayable)s, c);
                    })
                };
            });
            Add(75840, "AV_115e5", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_115e5", "enchantment data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.INSPIRE)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is ICharacter target)
                                target.IsFrozen = true;
                            if (s is Enchantment enchantment && enchantment.Controller != null)
                                RemoveEnchantmentTask.Task.Process(g, enchantment.Controller, enchantment, null, new TaskStack());
                        })
                    }
                };
            });

            // [AV_317] Tamsin's Phylactery — 4-mana Warlock Legendary Shadow spell: Discover a friendly Deathrattle
            // minion that died this game. Give your minions its Deathrattle. Offers come from recorded friendly deaths
            // whose HadDeathrattle is true (distinct card identities, up to 3); the chosen card's printed Deathrattle
            // is copied onto each friendly minion through AV_317e.
            Add(67825, "AV_317", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK && card.Cost == 4
                    && (int)card.Set == Alterac, "AV_317", "card data");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var dead = ctx.History.Deaths()
                            .Where(f => f.ControllerId == c.Id && f.HadDeathrattle).ToArray();
                        var cards = dead.GroupBy(f => CardIdentity.OfDbf(f.DbfId))
                            .Select(group => group.First().Definition.Materialize()).ToArray();
                        if (cards.Length == 0) return;
                        if (!ctx.Discover(ctx.SampleDistinct(cards, 3),
                            ChoiceAction.STACK, new CustomTask(GrantCopiedDeathrattle))) return;
                        var tail = c.Choice;
                        while (tail.NextChoice != null) tail = tail.NextChoice;
                        foreach (int offer in tail.Choices)
                            g.IdEntityDic[offer][Generic.PrivateDecisionOfferTag] = c.PlayerId;
                    })
                };
            });
            Add(70000, "AV_317e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_317e", "enchantment data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        // Granted Deathrattle: source is the dying minion, target is this enchantment.
                        if (t is not Enchantment enchantment || s is not Minion) return;
                        int dbf = enchantment.ScriptTag1;
                        if (dbf <= 0) return;
                        Card copied;
                        try { copied = Cards.FromAssetId(dbf); } catch (Exception) { return; }
                        copied?.Power?.DeathrattleTask?.Process(g, c, s, null, stack);
                    })
                };
            });

            // [AV_331] Najak Hexxen — 4-mana 1/4 Priest Legendary: Battlecry: Take control of an enemy minion.
            // Deathrattle: Give it back. ControlTask performs the live board transfer. The stolen entity id is stored
            // on Najak (TAG_SCRIPT_DATA_NUM_1) and the printed AV_331e2 Dark Concoction marker is attached; when
            // Najak dies, its Deathrattle returns the still-controlled minion via ControlTask(opposite: true).
            Add(70027, "AV_331", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PRIEST && card.Cost == 4
                    && card.ATK == 1 && card.Health == 4 && card[GameTag.ELITE] == 1 && (int)card.Set == Alterac,
                    "AV_331", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion stolen || stolen.Controller != c.Opponent
                            || stolen.Zone != c.Opponent.BoardZone) return;
                        new ControlTask(EntityType.TARGET).Process(g, c, s, stolen, stack);
                        if (stolen.Controller != c || stolen.Zone != c.BoardZone) return;
                        s[GameTag.TAG_SCRIPT_DATA_NUM_1] = stolen.Id;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_331e2"), (IPlayable)s, (IPlayable)s, num1: stolen.Id);
                    }),
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is not Minion najak) return;
                        int id = najak[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (id <= 0)
                        {
                            var mark = najak.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "AV_331e2");
                            if (mark != null) id = mark.ScriptTag1;
                        }
                        if (id <= 0 || !g.IdEntityDic.TryGetValue(id, out var entity) || entity is not Minion stolen)
                            return;
                        if (stolen.Controller != c || stolen.Zone != c.BoardZone) return;
                        new ControlTask(EntityType.TARGET, opposite: true).Process(g, c, s, stolen, stack);
                    })
                };
            });
            Add(82325, "AV_331e2", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_331e2", "enchantment data");
                // Retains the printed Dark Concoction actor and its recorded entity id; the stat effect is +0 Attack.
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) };
            });
        }
    }
}
