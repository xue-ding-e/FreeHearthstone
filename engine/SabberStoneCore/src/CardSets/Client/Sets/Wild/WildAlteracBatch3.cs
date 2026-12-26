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
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Fractured in Alterac Valley + Onyxia's Lair batch, third slice: history-backed cost/count cards (armor
    /// gained, Frost spells cast, Beasts summoned), Caria Felsoul transformation, Sacrificial Summoner, Hollow
    /// Abomination's Honorable Kill Attack gain, Wing Commander's granted Honorable Kill, frozen Buckler delayed
    /// Armor loss, Icehoof Protector's RefTag Freeze-on-damage, Spirited Mount granted Deathrattle, Mi'da's
    /// Casts-When-Drawn Fragment, Curse of Agony's Fatigue Agonies, and two timed objectives with install/expire
    /// support (Snowfall Graveyard, Field of Strife). Proofs live in AlteracBatchProof.More2.cs.
    /// </summary>
    internal static class WildAlteracBatch3
    {
        private const int Alterac = 1626;
        private const int AgonyDbf = 71291;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
        }

        private static readonly SelfCondition HonorableKill = new SelfCondition(p =>
            p.Game.CurrentEventData?.EventTarget is Minion victim
            && (victim.IsDead || victim.ToBeDestroyed) && victim.Health == 0);

        private static bool HonorablyKilled(IPlayable target) =>
            target is Minion m && (m.IsDead || m.ToBeDestroyed) && m.Health == 0;

        private static void RemoveControllerEnchantment(Controller c, string enchantId)
        {
            if (c?.AppliedEnchantments == null) return;
            foreach (var e in c.AppliedEnchantments.Where(e => e.Card.IsSameCardAs(Cards.FromId(enchantId))).ToArray())
                RemoveEnchantmentTask.Task.Process(c.Game, c, e, null, new TaskStack());
        }

        private static void AttachBunkered(Spell spell) =>
            Generic.AddEnchantmentBlock(spell.Game, Cards.FromId("AV_400e"), spell, spell.Controller);

        private static void DetachBunkered(Spell spell) => RemoveControllerEnchantment(spell.Controller, "AV_400e");

        private static void AttachFieldOfStrife(Spell spell)
        {
            foreach (var m in spell.Controller.BoardZone.Interactable.Where(m => !m.IsDead && !m.Untouchable).ToArray())
                Generic.AddEnchantmentBlock(spell.Game, Cards.FromId("AV_661e2"), spell, m);
        }

        private static void DetachFieldOfStrife(Spell spell)
        {
            foreach (var m in spell.Controller.BoardZone.Interactable.ToArray())
            {
                if (m.AppliedEnchantments == null) continue;
                foreach (var e in m.AppliedEnchantments.Where(e => e.Card.Id == "AV_661e2").ToArray())
                    RemoveEnchantmentTask.Task.Process(spell.Game, spell.Controller, e, null, new TaskStack());
            }
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            void TargetMinion(Card card) => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });

            void Enchant(int dbf, string id, params IEffect[] effects) =>
                Add(dbf, id, card => card.Power = new Power { Enchant = new Enchant(effects) });

            // ============================================================ HISTORY-BACKED CARDS

            // [AV_100] Drek'Thar — 4-mana 4/4 Neutral Legendary: Battlecry: If this costs more than every minion in
            // your deck, summon one of those minions. Spells in the deck are ignored; equal or higher Cost disables it.
            Add(66875, "AV_100", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_100", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int selfCost = s is Playable selfPlayable ? selfPlayable.Cost : 0;
                        var deckMinions = c.DeckZone.GetAll().Where(p => p.Card.Type == CardType.MINION).ToArray();
                        if (deckMinions.Length == 0 || deckMinions.Any(m => m.Cost >= selfCost)) return;
                        new RecruitTask(1).Process(g, c, s, t, stack);
                    })
                };
            });

            // [AV_133] Icehoof Protector — 6-mana 2/10 Neutral Common with Taunt (printed):
            // Freeze any character damaged by this minion. The exported card carries FREEZE only in RefTags, so the
            // printed flag is applied explicitly and the existing combat freeze rule (Minion.Freeze) handles damage.
            Add(70236, "AV_133", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 6 && card.ATK == 2 && card.Health == 10
                    && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac, "AV_133", "card data");
                card.SetPrintedFreeze();
            });

            // [AV_145] Captain Galvangar — 6-mana 6/6 Warrior Legendary: Battlecry: If you have gained 15 or more
            // Armor this game, gain +3/+3 and Charge. Armor gained this game is the sum of recorded ArmorGainedFact
            // amounts for this controller (the exported PLAYER_TAG_THRESHOLD_TAG_ID 1828 has no engine accumulator).
            Add(70282, "AV_145", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARRIOR && card.Cost == 6
                    && card.ATK == 6 && card.Health == 6 && (int)card.Set == Alterac, "AV_145", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Game.HistoryFacts.Query.ArmorGains()
                            .Where(f => f.ControllerId == p.Controller.Id).Sum(f => f.Amount) >= 15),
                        new AddEnchantmentTask("AV_145e", EntityType.SOURCE))
                };
            });
            Add(71041, "AV_145e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_145e", "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3), Effects.Charge) };
            });

            // [AV_257] Bearon Gla'shear — 7-mana 6/6 Shaman Legendary: Battlecry: For each Frost spell you've cast
            // this game, summon a 3/4 Elemental that Freezes (AV_257t). Counted from completed SpellCastFact records
            // for this controller with Frost school (3); no board slot means no summon for that count.
            Add(67778, "AV_257", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.SHAMAN && card.Cost == 7
                    && card.ATK == 6 && card.Health == 6 && (int)card.Set == Alterac, "AV_257", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == c.Id
                            && f.Outcome == HistoryCastOutcome.Completed && f.SpellSchool == 3);
                        if (count > 0) new SummonTask("AV_257t", count).Process(g, c, s, t, stack);
                    })
                };
            });

            // [AV_267] Caria Felsoul — 6-mana 6/6 Demon Hunter Legendary: Battlecry: Transform into a 6/6 copy of a
            // Demon in your deck. A Demon is chosen uniformly at random from the deck (the original stays in deck),
            // the minion is transformed into that card body, and the printed AV_267e2 sets its Attack and Health to 6.
            Add(68061, "AV_267", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER && card.Cost == 6
                    && card.ATK == 6 && card.Health == 6 && (int)card.Set == Alterac, "AV_267", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var demons = c.DeckZone.GetAll()
                            .Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.DEMON)).ToArray();
                        if (demons.Length == 0) return;
                        var pick = demons.Length == 1 ? demons[0] : demons[g.Random.Next(demons.Length)];
                        if (demons.Length > 1) g.OnRandomHappened(true);
                        var transformed = Generic.ChangeEntityBlock(c, (IPlayable)s, pick.Card, true);
                        if (transformed != null)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_267e2"), transformed, transformed);
                    })
                };
            });
            Enchant(71364, "AV_267e2", Effects.SetAttackHealth(6));

            // [AV_277] Seeds of Destruction — 2-mana Warlock Rare Fel spell: Shuffle four Rifts into your deck. They
            // summon a 3/3 Dread Imp when drawn. The printed Fel Rift token is AV_316t4 (registered by the Bru'kan
            // module): Casts When Drawn -> Summon AV_316t Dread Imp. AddCardTo DECK shuffles each copy in.
            Add(69986, "AV_277", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK && card.Cost == 2
                    && card[GameTag.SPELL_SCHOOL] == 7 && (int)card.Set == Alterac, "AV_277", "card data");
                card.Power = new Power { PowerTask = new AddCardTo("AV_316t4", EntityType.DECK, 4) };
            });

            // [AV_291] Frostsaber Matriarch — 7-mana 4/5 Druid Epic Beast with Taunt (printed): Costs (1) less for
            // each Beast you've summoned this game. MinionSummonedFact records the controller and races of each
            // summon; the adaptive cost reads that count live.
            Add(70247, "AV_291", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 7
                    && card.ATK == 4 && card.Health == 5 && card[GameTag.TAUNT] == 1 && card.IsRace(Race.BEAST)
                    && (int)card.Set == Alterac, "AV_291", "card data");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Summons()
                        .Count(f => f.ControllerId == p.Controller.Id && f.Races.Contains(Race.BEAST)))
                };
            });

            // [AV_293] Wing Commander — 4-mana 2/5 Druid Legendary with Rush (printed): Your minions have
            // "Honorable Kill: Summon a 2/2 Wyvern with Rush." The listener sees every friendly AFTER_ATTACK while
            // this minion is in play, and its exact-lethal condition reads CurrentEventData.EventTarget.
            Add(70292, "AV_293", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 4
                    && card.ATK == 2 && card.Health == 5 && card[GameTag.RUSH] == 1 && card[GameTag.ELITE] == 1
                    && (int)card.Set == Alterac, "AV_293", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = HonorableKill,
                        SingleTask = new SummonTask("AV_293t", SummonSide.RIGHT)
                    }
                };
            });
            Add(71263, "AV_293t", card =>
                Require(card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && card[GameTag.RUSH] == 1 && card.IsRace(Race.BEAST) && !card.Collectible, "AV_293t", "token data"));

            // [AV_312] Sacrificial Summoner — 3-mana 3/3 Warlock Epic: Battlecry: Destroy a friendly minion. Summon a
            // minion from your deck that costs (1) more. The destroyed minion's current Cost selects the deck cost.
            Add(67756, "AV_312", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARLOCK && card.Cost == 3
                    && card.ATK == 3 && card.Health == 3 && (int)card.Set == Alterac, "AV_312", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion victim || victim.Controller != c) return;
                        int cost = victim.Cost;
                        victim.Destroy();
                        g.DeathProcessingAndAuraUpdate();
                        if (g.State != State.RUNNING) return;
                        var candidates = c.DeckZone.GetAll()
                            .Where(p => p.Card.Type == CardType.MINION && p.Cost == cost + 1).ToArray();
                        if (candidates.Length == 0) return;
                        var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                        if (candidates.Length > 1) g.OnRandomHappened(true);
                        if (pick is not Minion minion || !Generic.RemoveFromZone(c, minion)) return;
                        Generic.SummonBlock(g, minion, c.BoardZone.SlotCount, (IPlayable)s);
                    })
                };
            });

            // [AV_313] Hollow Abomination — 5-mana 2/8 Warlock Common: Battlecry: Deal 1 damage to all enemy minions.
            // Honorable Kill: Gain the minion's Attack. Each enemy minion killed with exactly 1 damage (Health 0)
            // contributes its current Attack; the printed AV_313e script-tag enchantment adds the total to this minion.
            Add(67757, "AV_313", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARLOCK && card.Cost == 5
                    && card.ATK == 2 && card.Health == 8 && (int)card.Set == Alterac, "AV_313", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = c.Opponent.BoardZone.Interactable
                            .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                        new DamageTask(1, EntityType.OP_MINIONS).Process(g, c, s, t, stack);
                        int gain = enemies.Where(HonorablyKilled).Sum(m => m.AttackDamage);
                        if (gain > 0 && s is Minion self)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_313e"), (IPlayable)s, self, num1: gain, num2: gain);
                    })
                };
            });
            Add(73425, "AV_313e", card => card.Power = new Power
            {
                Enchant = SabberStoneCore.Enchants.Enchants.AddAttackScriptTag
            });

            // ============================================================ TIMED OBJECTIVES WITH INSTALL/EXPIRE ACTORS

            // [AV_400] Snowfall Graveyard — 5-mana Rogue Rare: Your Deathrattles trigger twice. Lasts 3 turns.
            // The objective attaches the printed controller enchantment AV_400e (EXTRA_DEATHRATTLES_BASE +1) on
            // install and removes it on expiry.
            Add(70396, "AV_400", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Cost == 5
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_400", "objective data");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) => { }), ownerEnd: true,
                    onInstall: AttachBunkered, onExpire: DetachBunkered);
            });
            Add(70398, "AV_400e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_400e", "enchantment data");
                card.Power = new Power
                {
                    Enchant = new Enchant(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.ADD, 1)
                };
            });

            // [AV_661] Field of Strife — 2-mana Demon Hunter Rare: Your minions have +1 Attack. Lasts 3 turns.
            // Existing friendly minions are buffed on install, later friendly summons are buffed by the objective's
            // AFTER_SUMMON listener (gated on ObjectiveRules.IsActive), and all printed AV_661e2 buffs are removed
            // when the objective expires.
            Add(72549, "AV_661", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER && card.Cost == 2
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_661", "objective data");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) => { }), ownerEnd: true,
                    onInstall: AttachFieldOfStrife, onExpire: DetachFieldOfStrife);
                card.Power.Trigger = new MultiTrigger(card.Power.Trigger, new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    OwnerCondition = new SelfCondition(p => p is Spell spell && ObjectiveRules.IsActive(spell)),
                    SingleTask = new AddEnchantmentTask("AV_661e2", EntityType.TARGET)
                });
            });
            Enchant(72551, "AV_661e2", Effects.Attack_N(1));

            // ============================================================ ONYXIA'S LAIR

            // [ONY_012] Spirit Mount — 2-mana Shaman Common spell: Give a minion +1/+2 and Spell Damage +1. When it
            // dies, summon a Spirit Raptor (the linked token ONY_012t, Bru'kan's Raptor 1/2 Spell Damage +1). The
            // printed AV_012e enchantment carries the stats, Spell Damage and a granted Deathrattle task.
            Add(71235, "ONY_012", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN && card.Cost == 2
                    && (int)card.Set == Alterac, "ONY_012", "card data");
                TargetMinion(card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("ONY_012e", EntityType.TARGET) };
            });
            Add(71524, "ONY_012e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "ONY_012e", "enchantment data");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2),
                        new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                    DeathrattleTask = new SummonTask("ONY_012t", SummonSide.DEATHRATTLE)
                };
            });
            Add(71525, "ONY_012t", card =>
                Require(card.Type == CardType.MINION && card.Class == CardClass.SHAMAN && card.Cost == 2
                    && card.ATK == 1 && card.Health == 2 && card[GameTag.SPELLPOWER] == 1 && !card.Collectible,
                    "ONY_012t", "token data"));

            // [ONY_028] Mi'da, Pure Light — 6-mana 4/6 Priest Legendary with Divine Shield and Lifesteal (printed):
            // Deathrattle: Shuffle a Fragment (ONY_028t) into your deck that resummons Mi'da when drawn. The Fragment
            // is a Casts-When-Drawn spell: its TopdeckTask summons Mi'da and draws the replacement card.
            Add(71254, "ONY_028", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PRIEST && card.Cost == 6
                    && card.ATK == 4 && card.Health == 6 && card[GameTag.DIVINE_SHIELD] == 1
                    && card[GameTag.LIFESTEAL] == 1 && (int)card.Set == Alterac, "ONY_028", "card data");
                card.Power = new Power { DeathrattleTask = new AddCardTo("ONY_028t", EntityType.DECK) };
            });
            Add(71255, "ONY_028t", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 6
                    && card[GameTag.CASTSWHENDRAWN] == 1 && !card.Collectible, "ONY_028t", "token data");
                card.Power = new Power
                {
                    PowerTask = new SummonTask("ONY_028"),
                    TopdeckTask = ComplexTask.DrawAfter(new SummonTask("ONY_028"))
                };
            });

            // [ONY_034] Curse of Agony — 1-mana Warlock Rare Shadow spell: Shuffle three Agonies into the opponent's
            // deck. They deal Fatigue damage when drawn. The linked Agony token (DBF 71291) is Casts-When-Drawn:
            // it applies one Fatigue hit through the engine's shared ApplyFatigue rule and draws the replacement card.
            Add(71292, "ONY_034", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK && card.Cost == 1
                    && card[GameTag.SPELL_SCHOOL] == 6 && (int)card.Set == Alterac, "ONY_034", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        new AddCardTo(Cards.FromAssetId(AgonyDbf), EntityType.OP_DECK, 3).Process(g, c, s, t, stack))
                };
            });
            Add(AgonyDbf, "ONY_034t", card =>
            {
                Require(card.Type == CardType.SPELL && card.Cost == 1 && card[GameTag.CASTSWHENDRAWN] == 1
                    && !card.Collectible, "Agony", "token data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => Generic.ApplyFatigue(c.Hero)),
                    TopdeckTask = ComplexTask.DrawAfter(
                        new CustomTask((g, c, s, t, stack) => Generic.ApplyFatigue(c.Hero)))
                };
            });
        }
    }
}
