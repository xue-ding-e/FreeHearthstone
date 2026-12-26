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
    /// Fractured in Alterac Valley + Onyxia's Lair batch, second slice. Adds cost manipulation, deathrattle/trigger
    /// engines, dynamic stat transfer, Echo, Sigil, timed-objective triggers, and the Honorable Kill cards whose
    /// exact-lethal check can be evaluated directly (attack triggers and damage-dealing spells/battlecries), with
    /// runtime proofs in AlteracBatchProof.More.cs. Cards still needing a global hook (Ice Trap, Iceblood Tower,
    /// Korrak's "wasn't honorably killed" etc.) stay unregistered.
    /// </summary>
    internal static class WildAlteracBatch2
    {
        private const int Alterac = 1626;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
        }

        /// <summary>
        /// Official Honorable Kill: exact lethal damage to a minion on your turn. After a damage packet resolves the
        /// victim is dead and its remaining Health is exactly 0 (overkill leaves negative Health, Divine Shield leaves
        /// positive Health). Used only from attack triggers on the attacker's own turn.
        /// </summary>
        private static readonly SelfCondition HonorableKill = new SelfCondition(p =>
            p.Game.CurrentEventData?.EventTarget is Minion victim
            && (victim.IsDead || victim.ToBeDestroyed) && victim.Health == 0);

        /// <summary>Exact-lethal test for a damage packet that was just processed by the card's own task.</summary>
        private static bool HonorablyKilled(IPlayable target) =>
            target is Minion m && (m.IsDead || m.ToBeDestroyed) && m.Health == 0;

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

            Trigger AfterAttackKill(ISimpleTask task) => new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                Condition = HonorableKill,
                SingleTask = task
            };

            void WeaponAfterAttackKill(Card card, ISimpleTask task)
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        Condition = HonorableKill,
                        SingleTask = task
                    }
                };
            }

            // ============================================================ COST / DECK / HAND

            // [AV_114] Shivering Sorceress — 1-mana 2/2 Mage Common: Battlecry: Reduce the Cost of the highest Cost
            // spell in your hand by (1). Ties for highest Cost pick one uniformly at random.
            Add(67871, "AV_114", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.MAGE && card.Cost == 1
                    && card.ATK == 2 && card.Health == 2 && (int)card.Set == Alterac, "AV_114", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var spells = c.HandZone.Where(h => h.Card.Type == CardType.SPELL).ToArray();
                        if (spells.Length == 0) return;
                        int highest = spells.Max(h => h.Cost);
                        var tied = spells.Where(h => h.Cost == highest).ToArray();
                        var pick = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
                        if (tied.Length > 1) g.OnRandomHappened(true);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_114e"), (IPlayable)s, pick);
                    })
                };
            });
            Enchant(67872, "AV_114e", Effects.ReduceCost(1));

            // [AV_116] Arcane Brilliance — 4-mana Mage Rare Arcane spell: Add a copy of a 7, 8, 9, and 10-Cost spell
            // in your deck to your hand. Each cost is sampled independently; a missing Cost contributes nothing.
            Add(67874, "AV_116", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 4
                    && card[GameTag.SPELL_SCHOOL] == 1 && (int)card.Set == Alterac, "AV_116", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int cost = 7; cost <= 10; cost++)
                        {
                            var matches = c.DeckZone.GetAll()
                                .Where(p => p.Card.Type == CardType.SPELL && p.Cost == cost).ToArray();
                            if (matches.Length == 0) continue;
                            var pick = matches.Length == 1 ? matches[0] : matches[g.Random.Next(matches.Length)];
                            if (matches.Length > 1) g.OnRandomHappened(true);
                            Generic.Copy(c, (IPlayable)s, pick, Zone.HAND);
                        }
                    })
                };
            });

            // [AV_141t] Lokholar the Ice Lord — 10-mana 8/8 Neutral Legendary with Rush, Windfury (printed):
            // Costs (5) less if you have 15 Health or less.
            Add(70255, "AV_141t", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 10 && card.ATK == 8 && card.Health == 8
                    && card[GameTag.RUSH] == 1 && card[GameTag.WINDFURY] == 1 && (int)card.Set == Alterac,
                    "AV_141t", "card data");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Health <= 15 ? 5 : 0)
                };
            });

            // [AV_142t] Ivus, the Forest Lord — 1-mana 1/1 Neutral Legendary: Battlecry: Spend the rest of your Mana
            // and gain +2/+2, Rush, Divine Shield, or Taunt at random for each. Each Mana buys one uniform pick;
            // repeated +2/+2 stacks, repeated keywords are redundant. The remaining Mana is consumed.
            Add(70257, "AV_142t", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 1 && card.ATK == 1 && card.Health == 1
                    && (int)card.Set == Alterac, "AV_142t", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int mana = c.RemainingMana;
                        if (mana <= 0) return;
                        c.UsedMana += mana;
                        string[] gifts = { "AV_142e", "AV_142e2", "AV_142e3", "AV_142e4" };
                        for (int i = 0; i < mana; i++)
                        {
                            g.OnRandomHappened(true);
                            Generic.AddEnchantmentBlock(g, Cards.FromId(gifts[g.Random.Next(gifts.Length)]), (IPlayable)s, s);
                        }
                    })
                };
            });
            Enchant(71427, "AV_142e", Effects.AttackHealth_N(2));
            Add(71428, "AV_142e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Rush) });
            Add(71429, "AV_142e3", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1))
            });
            Add(71430, "AV_142e4", card => card.Power = new Power { Enchant = new Enchant(Effects.TauntEff) });

            // [AV_223] Vanndar Stormpike — 4-mana 4/4 Neutral Legendary: Battlecry: If this costs less than every
            // minion in your deck, reduce their Cost by (3). Current Costs are compared; an empty deck or any
            // minion that does not cost more than Vanndar leaves the deck untouched.
            Add(67239, "AV_223", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_223", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int selfCost = s is Playable selfPlayable ? selfPlayable.Cost : 0;
                        var deckMinions = c.DeckZone.GetAll().Where(p => p.Card.Type == CardType.MINION).ToArray();
                        if (deckMinions.Length == 0 || deckMinions.Any(m => m.Cost <= selfCost)) return;
                        foreach (var m in deckMinions)
                            if (m is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 3);
                    })
                };
            });

            // [ONY_002] Gear Grubber — 4-mana 4/5 Neutral Rare with Taunt (printed): If you end your turn with any
            // unspent Mana, reduce this card's Cost by (1). The hand listener checks RemainingMana at the owner's
            // turn end; only the card in hand receives the printed Cost reduction.
            Add(71227, "ONY_002", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 4 && card.Health == 5
                    && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac, "ONY_002", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is not Playable playable || playable.Zone != c.HandZone) return;
                            if (c.RemainingMana <= 0) return;
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_002e"), playable, playable);
                        })
                    }
                };
            });
            Enchant(74940, "ONY_002e", Effects.ReduceCost(1));

            // ============================================================ SPELLS

            // [AV_285] Full-Blown Evil — 3-mana Warlock Rare Fel spell, immune to Spell Damage, Repeatable this turn:
            // Deal $5 damage randomly split among all enemy minions. Five 1-damage hits re-rolled over living enemy
            // minions with deaths settling between hits; the printed NON_KEYWORD_ECHO tag makes the engine add the
            // temporary repeat copy and expire it at end of turn.
            Add(70107, "AV_285", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK && card.Cost == 3
                    && card[GameTag.SPELL_SCHOOL] == 7 && card[GameTag.NON_KEYWORD_ECHO] == 1 && (int)card.Set == Alterac,
                    "AV_285", "card data");
                card.Power = new Power
                {
                    PowerTask = SplitHits.Inline(5, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1),
                        deathProcessing: true)
                };
            });

            // [AV_286] Felwalker — 6-mana 3/7 Warlock Common Demon with Taunt (printed):
            // Battlecry: Cast the highest Cost Fel spell from your hand. Ties are broken uniformly at random; the
            // cast uses the automatic-cast pipeline with a random legal target and no Mana payment.
            Add(70118, "AV_286", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARLOCK && card.Cost == 6
                    && card.ATK == 3 && card.Health == 7 && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac,
                    "AV_286", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var felSpells = c.HandZone.Where(h => h is Spell && h.Card[GameTag.SPELL_SCHOOL] == 7).ToArray();
                        if (felSpells.Length == 0) return;
                        int highest = felSpells.Max(h => h.Cost);
                        var tied = felSpells.Where(h => h.Cost == highest).ToArray();
                        var spell = (Spell)(tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)]);
                        if (tied.Length > 1) g.OnRandomHappened(true);
                        var target = spell.GetRandomValidTarget();
                        new EffectContext(g, c.Id, s.Id, stack: stack).CastSpell(spell.Id, HistoryCastKind.Effect, target?.Id);
                    })
                };
            });

            // [AV_329] Bless — 2-mana Priest Rare Holy spell: Give a minion +2 Health, then set its Attack to be equal
            // to its Health. AV_329e2 raises Health by 2; AV_329e is the printed script-tag enchant that sets Attack
            // to the Health value read after the +2 Health has been applied.
            Add(70025, "AV_329", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 2
                    && card[GameTag.SPELL_SCHOOL] == 5 && (int)card.Set == Alterac, "AV_329", "card data");
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_329e2"), (IPlayable)s, target);
                        int health = target.Health;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_329e"), (IPlayable)s, target,
                            num1: health, num2: health);
                    })
                };
            });
            Enchant(79572, "AV_329e2", Effects.Health_N(2));
            Add(70029, "AV_329e", card => card.Power = new Power
            {
                Enchant = SabberStoneCore.Enchants.Enchants.SetAttackScriptTag
            });

            // [AV_338] Hold the Bridge — 3-mana Paladin Common Holy spell: Give a minion +2/+1 and Divine Shield.
            // It gains Lifesteal until end of turn. The Lifesteal rides a one-turn enchantment.
            Add(70260, "AV_338", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PALADIN && card.Cost == 3
                    && card[GameTag.SPELL_SCHOOL] == 5 && (int)card.Set == Alterac, "AV_338", "card data");
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("AV_338e", EntityType.TARGET),
                        ComplexTask.DivineShield(EntityType.TARGET),
                        new AddEnchantmentTask("AV_338e2", EntityType.TARGET))
                };
            });
            Enchant(74887, "AV_338e", Effects.Attack_N(2), Effects.Health_N(1));
            Add(74888, "AV_338e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Lifesteal) { IsOneTurnEffect = true }
            });

            // [ONY_014] Keen Reflex — 2-mana Demon Hunter Common spell: Deal $1 damage to all minions. Honorable Kill:
            // Gain +1 Attack this turn. Any enemy minion killed with exactly 1 damage (Health 0, not overkill) turns
            // on the one-turn hero Attack buff.
            Add(71237, "ONY_014", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER && card.Cost == 2
                    && (int)card.Set == Alterac, "ONY_014", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = c.Opponent.BoardZone.Interactable
                            .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                        new DamageTask(1, EntityType.ALLMINIONS, spellDmg: true).Process(g, c, s, t, stack);
                        if (enemies.Any(HonorablyKilled))
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_014e"), (IPlayable)s, c.Hero);
                    })
                };
            });
            Add(71260, "ONY_014e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true }
            });

            // [ONY_027] Ring of Courage — 2-mana Paladin Common Tradeable spell (printed): Give a minion +1/+1.
            // Repeat for each enemy minion. One base application plus one per enemy minion at resolution.
            Add(71253, "ONY_027", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PALADIN && card.Cost == 2
                    && card[GameTag.TRADEABLE] == 1 && (int)card.Set == Alterac, "ONY_027", "card data");
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        int enemyMinions = c.Opponent.BoardZone.Interactable.Count(m => !m.IsDead && !m.Untouchable);
                        for (int i = 0; i <= enemyMinions; i++)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_027e"), (IPlayable)s, target);
                    })
                };
            });
            Enchant(71663, "ONY_027e", Effects.AttackHealth_N(1));

            // ============================================================ MINIONS / BATTLECRIES

            // [AV_139] Abominable Lieutenant — 8-mana 3/5 Neutral Epic Undead: At the end of your turn, eat a random
            // enemy minion and gain its stats. The victim's current Attack/Health are transferred through the printed
            // script-tag enchantment AV_139e before the victim is destroyed.
            Add(70244, "AV_139", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 8 && card.ATK == 3 && card.Health == 5
                    && (int)card.Set == Alterac, "AV_139", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is not Minion self || self.Zone != c.BoardZone || self.IsDead) return;
                            var enemies = c.Opponent.BoardZone.Interactable
                                .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                            if (enemies.Length == 0) return;
                            var victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                            if (enemies.Length > 1) g.OnRandomHappened(true);
                            int attack = victim.AttackDamage, health = victim.Health;
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_139e"), (IPlayable)s, self,
                                num1: attack, num2: health);
                            victim.Destroy();
                            g.DeathProcessingAndAuraUpdate();
                        })
                    }
                };
            });
            Add(70251, "AV_139e", card => card.Power = new Power
            {
                Enchant = SabberStoneCore.Enchants.Enchants.AddAttackHealthScriptTag
            });

            // [AV_222] Spammy Arcanist — 5-mana 3/4 Neutral Epic: Battlecry: Deal 1 damage to all other minions.
            // If any die, repeat this. Waves continue while each 1-damage wave kills at least one other minion.
            Add(67237, "AV_222", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 3 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_222", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int wave = 0; wave < 20 && g.State == State.RUNNING; wave++)
                        {
                            var before = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                                .Where(m => m.Id != s.Id && !m.IsDead && !m.Untouchable).ToArray();
                            if (before.Length == 0) break;
                            new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE).Process(g, c, s, t, stack);
                            g.DeathProcessingAndAuraUpdate();
                            if (g.State != State.RUNNING) break;
                            if (!before.Any(m => m.IsDead || m.Zone != m.Controller.BoardZone)) break;
                        }
                    })
                };
            });

            // [AV_238] Gankster — 2-mana 4/2 Neutral Common with Stealth (printed): After your opponent plays a minion,
            // attack it. The forced attack runs through AttackTask (combat, retaliation, stealth break, deaths);
            // Gankster keeps the normal exhaustion marker at the attack limit but every new trigger attacks again.
            Add(67375, "AV_238", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 4 && card.Health == 2
                    && card[GameTag.STEALTH] == 1 && (int)card.Set == Alterac, "AV_238", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is not Minion gank || gank.Zone != c.BoardZone || gank.IsDead || gank.Untouchable) return;
                            if (t is not Minion played || played.IsDead || played.Zone != c.Opponent.BoardZone || played.Untouchable) return;
                            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, s, played, stack);
                            if (gank.Zone == c.BoardZone && gank.NumAttacksThisTurn >= CombatRules.AttackLimit(gank))
                                gank.IsExhausted = true;
                        })
                    }
                };
            });

            // [AV_264] Sigil of Reckoning — 5-mana Demon Hunter Epic Fel Sigil (printed tag 1749):
            // At the start of your next turn, summon a random Demon from your hand. SigilRules installs the waiting
            // spell in SECRET and retires it after its one-shot TURN_START trigger fires.
            Add(67892, "AV_264", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER && card.Cost == 5
                    && card[GameTag.SPELL_SCHOOL] == 7 && card[SigilRules.Sigil] == 1 && (int)card.Set == Alterac,
                    "AV_264", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var demons = c.HandZone.Where(h => h.Card.Type == CardType.MINION && h.Card.IsRace(Race.DEMON)).ToArray();
                            if (demons.Length == 0) return;
                            var pick = demons.Length == 1 ? demons[0] : demons[g.Random.Next(demons.Length)];
                            if (demons.Length > 1) g.OnRandomHappened(true);
                            if (pick is not Minion minion || !Generic.RemoveFromZone(c, minion)) return;
                            Generic.SummonBlock(g, minion, c.BoardZone.SlotCount, (IPlayable)s);
                        })
                    }
                };
            });

            // [AV_401] Stormpike Quartermaster — 2-mana 2/2 Neutral Common: After you cast a spell, give a random
            // minion in your hand +1/+1. The buff is the printed AV_401e (+1/+1); a hand without minions is a no-op.
            Add(70400, "AV_401", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && (int)card.Set == Alterac, "AV_401", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var minions = c.HandZone.Where(h => h.Card.Type == CardType.MINION).ToArray();
                            if (minions.Length == 0) return;
                            var pick = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                            if (minions.Length > 1) g.OnRandomHappened(true);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_401e"), (IPlayable)s, pick);
                        })
                    }
                };
            });
            Enchant(70403, "AV_401e", Effects.AttackHealth_N(1));

            // [AV_711] Double Agent — 3-mana 3/3 Rogue Common: Battlecry: If you're holding a card from another class,
            // summon a copy of this. A class card whose class is neither Rogue nor Neutral counts as another class.
            Add(70203, "AV_711", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.ROGUE && card.Cost == 3
                    && card.ATK == 3 && card.Health == 3 && (int)card.Set == Alterac, "AV_711", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.HandZone.Any(h => h.Card.Class != CardClass.NEUTRAL
                            && h.Card.Class != CardClass.INVALID && h.Card.Class != CardClass.ROGUE)),
                        new SummonCopyTask(EntityType.SOURCE))
                };
            });

            // [AV_138] Grimtotem Bounty Hunter — 3-mana 4/2 Neutral Epic: Battlecry: Destroy an enemy Legendary minion.
            // Legal targets are enemy Legendary minions; the target is mandatory.
            Add(70243, "AV_138", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 4 && card.Health == 2
                    && (int)card.Set == Alterac, "AV_138", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_LEGENDARY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.TARGET) };
            });

            // [AV_344] Dun Baldar Bridge — 4-mana Paladin Rare Objective: After you summon a minion, give it +2/+2.
            // Lasts 3 turns. ObjectiveRules owns installation and the three-turn clock; the AFTER_SUMMON listener is
            // attached to the active objective actor and gated on ObjectiveRules.IsActive so it stops after expiry.
            Add(72807, "AV_344", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PALADIN && card.Cost == 4
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_344", "objective data");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) => { }), ownerEnd: true);
                card.Power.Trigger = new MultiTrigger(card.Power.Trigger, new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    OwnerCondition = new SelfCondition(p => p is Spell spell && ObjectiveRules.IsActive(spell)),
                    SingleTask = new AddEnchantmentTask("AV_344e", EntityType.TARGET)
                });
            });
            Enchant(72819, "AV_344e", Effects.AttackHealth_N(2));

            // ============================================================ ONYXIA'S LAIR

            // [ONY_001] Onyxian Warder — 5-mana 3/6 Neutral Common Dragon: Battlecry: If you're holding a Dragon,
            // summon two 2/1 Whelps with Rush (ONY_001t).
            Add(71226, "ONY_001", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 3 && card.Health == 6
                    && card.IsRace(Race.DRAGON) && (int)card.Set == Alterac, "ONY_001", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.HandZone.Any(h => h.Card.IsRace(Race.DRAGON))),
                        new SummonTask("ONY_001t", 2))
                };
            });
            // ONY_001t (Onyxian Whelp) is already registered by the Core/ALTERAC Scale of Onyxia module.

            // [ONY_009] Pet Collector — 5-mana 4/4 Hunter Common: Battlecry: Summon a Beast from your deck that costs
            // (5) or less. RecruitTask samples a matching Beast from the deck (not from hand).
            Add(71232, "ONY_009", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.HUNTER && card.Cost == 5
                    && card.ATK == 4 && card.Health == 4 && (int)card.Set == Alterac, "ONY_009", "card data");
                card.Power = new Power
                {
                    PowerTask = new RecruitTask(1, new SelfCondition(p => p.Card.IsRace(Race.BEAST) && p.Cost <= 5))
                };
            });

            // [ONY_017] Horn of Wrathion — 3-mana Priest Common spell: Draw a minion. If it's a Dragon, summon two
            // 2/1 Whelps with Rush. The drawn card is inspected after the draw resolves.
            Add(71240, "ONY_017", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 3
                    && (int)card.Set == Alterac, "ONY_017", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.MINION);
                        if (drawn == null || !drawn.Card.IsRace(Race.DRAGON)) return;
                        ctx.Summon("ONY_001t");
                        ctx.Summon("ONY_001t");
                    })
                };
            });

            // [ONY_020] Stormwind Avenger — 3-mana 1/5 Paladin Common: After you cast a spell on this minion, it gains
            // +2 Attack. FRIENDLY_SPELL_CASTED_ON_THE_OWNER matches a friendly spell whose event target is this minion.
            Add(71244, "ONY_020", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PALADIN && card.Cost == 3
                    && card.ATK == 1 && card.Health == 5 && (int)card.Set == Alterac, "ONY_020", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY_SPELL_CASTED_ON_THE_OWNER,
                        SingleTask = new AddEnchantmentTask("ONY_020e", EntityType.SOURCE)
                    }
                };
            });
            Enchant(71256, "ONY_020e", Effects.Attack_N(2));

            // [ONY_026] Lightmaw Netherdrake — 4-mana 4/4 Priest Rare Dragon: Battlecry: If you're holding a Holy and a
            // Shadow spell, deal 3 damage to all other minions.
            Add(71252, "ONY_026", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PRIEST && card.Cost == 4
                    && card.ATK == 4 && card.Health == 4 && card.IsRace(Race.DRAGON) && (int)card.Set == Alterac,
                    "ONY_026", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.HandZone.Any(h => h.Card.Type == CardType.SPELL
                                && h.Card[GameTag.SPELL_SCHOOL] == 5)
                            && p.Controller.HandZone.Any(h => h.Card.Type == CardType.SPELL
                                && h.Card[GameTag.SPELL_SCHOOL] == 6)),
                        new DamageTask(3, EntityType.ALLMINIONS_NOSOURCE))
                };
            });

            // [ONY_035] Spawn of Deathwing — 5-mana 6/6 Warlock Common Dragon: Battlecry: Destroy a random enemy
            // minion. Discard a random card. Both picks are independent uniform picks; either half is skipped when
            // there is no legal target.
            Add(71295, "ONY_035", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARLOCK && card.Cost == 5
                    && card.ATK == 6 && card.Health == 6 && (int)card.Set == Alterac, "ONY_035", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = c.Opponent.BoardZone.Interactable
                            .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                        if (enemies.Length > 0)
                        {
                            var victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                            if (enemies.Length > 1) g.OnRandomHappened(true);
                            victim.Destroy();
                            g.DeathProcessingAndAuraUpdate();
                        }
                        if (g.State != State.RUNNING) return;
                        var hand = c.HandZone.ToArray();
                        if (hand.Length == 0) return;
                        var discarded = hand.Length == 1 ? hand[0] : hand[g.Random.Next(hand.Length)];
                        if (hand.Length > 1) g.OnRandomHappened(true);
                        Generic.DiscardBlock(c, discarded);
                    })
                };
            });

            // ============================================================ HONORABLE KILL

            // [AV_121] Gnome Private — 1-mana 1/3 Neutral Common: Honorable Kill: Gain +2 Attack.
            Add(70219, "AV_121", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 1 && card.ATK == 1 && card.Health == 3
                    && (int)card.Set == Alterac, "AV_121", "card data");
                card.Power = new Power { Trigger = AfterAttackKill(new AddEnchantmentTask("AV_121e", EntityType.SOURCE)) };
            });
            Enchant(71423, "AV_121e", Effects.Attack_N(2));

            // [AV_122] Corporal — 2-mana 2/3 Neutral Common: Honorable Kill: Give your other minions Divine Shield.
            Add(70220, "AV_122", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 3
                    && (int)card.Set == Alterac, "AV_122", "card data");
                card.Power = new Power { Trigger = AfterAttackKill(ComplexTask.DivineShield(EntityType.MINIONS_NOSOURCE)) };
            });

            // [AV_123] Sneaky Scout — 2-mana 3/2 Neutral Common with Stealth (printed): Honorable Kill: Your next Hero
            // Power costs (0). A one-use controller-scoped Hero Power rule (no expiry until consumed).
            Add(70221, "AV_123", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 3 && card.Health == 2
                    && card[GameTag.STEALTH] == 1 && (int)card.Set == Alterac, "AV_123", "card data");
                card.Power = new Power
                {
                    Trigger = AfterAttackKill(new CustomTask((g, c, s, t, stack) =>
                        CostRules.AddNextHeroPowerRule(c, setCost: 0, enchantmentId: 70222)))
                };
            });

            // [AV_124] Direwolf Commander — 3-mana 2/5 Neutral Common: Honorable Kill: Summon a 2/2 Wolf with Stealth.
            Add(70223, "AV_124", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2 && card.Health == 5
                    && (int)card.Set == Alterac, "AV_124", "card data");
                card.Power = new Power { Trigger = AfterAttackKill(new SummonTask("AV_211t", SummonSide.RIGHT)) };
            });

            // [AV_132] Troll Centurion — 8-mana 8/8 Neutral Common with Rush (printed): Honorable Kill: Deal 8 damage
            // to the enemy hero.
            Add(70235, "AV_132", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 8 && card.ATK == 8 && card.Health == 8
                    && card[GameTag.RUSH] == 1 && (int)card.Set == Alterac, "AV_132", "card data");
                card.Power = new Power { Trigger = AfterAttackKill(new DamageTask(8, EntityType.OP_HERO)) };
            });

            // [AV_215] Frantic Hippogryph — 5-mana 3/7 Neutral Common Beast with Rush (printed):
            // Honorable Kill: Gain Windfury.
            Add(67217, "AV_215", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 3 && card.Health == 7
                    && card[GameTag.RUSH] == 1 && (int)card.Set == Alterac, "AV_215", "card data");
                card.Power = new Power
                {
                    Trigger = AfterAttackKill(new ApplyEffectTask(EntityType.SOURCE, Effects.Windfury))
                };
            });

            // [AV_565] Axe Berserker — 4-mana 3/5 Warrior Common with Rush (printed): Honorable Kill: Draw a weapon.
            Add(73459, "AV_565", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARRIOR && card.Cost == 4
                    && card.ATK == 3 && card.Health == 5 && card[GameTag.RUSH] == 1 && (int)card.Set == Alterac,
                    "AV_565", "card data");
                card.Power = new Power
                {
                    Trigger = AfterAttackKill(new CustomTask((g, c, s, t, stack) =>
                        new EffectContext(g, c.Id, s.Id, stack: stack).DrawWhere(p => p.Card.Type == CardType.WEAPON)))
                };
            });

            // [AV_340] Brasswing — 8-mana 9/7 Paladin Epic Dragon: At the end of your turn, deal 2 damage to all
            // enemies. Honorable Kill: Restore #4 Health to your hero. Any enemy minion killed with exactly 2 damage
            // restores 4 Health once per end-of-turn wave.
            Add(70261, "AV_340", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PALADIN && card.Cost == 8
                    && card.ATK == 9 && card.Health == 7 && (int)card.Set == Alterac, "AV_340", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var enemies = c.Opponent.BoardZone.Interactable
                                .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                            new DamageTask(2, EntityType.ENEMIES).Process(g, c, s, t, stack);
                            if (enemies.Any(HonorablyKilled))
                                new HealTask(4, EntityType.HERO).Process(g, c, s, t, stack);
                        })
                    }
                };
            });

            // [AV_131] Knight-Captain — 5-mana 3/3 Neutral Common: Battlecry: Deal 3 damage. Honorable Kill: Gain
            // +3/+3. The target may be any character; only an exact-lethal kill of a minion grants the buff.
            Add(70234, "AV_131", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 3 && card.Health == 3
                    && (int)card.Set == Alterac, "AV_131", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t == null) return;
                        new DamageTask(3, EntityType.TARGET).Process(g, c, s, t, stack);
                        if (HonorablyKilled(t) && s is Minion self)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_131e"), (IPlayable)s, self);
                    })
                };
            });
            Enchant(74919, "AV_131e", Effects.AttackHealth_N(3));

            // [AV_212] Siphon Mana — 2-mana Mage Common Arcane spell: Deal $2 damage. Honorable Kill: Reduce the Cost
            // of spells in your hand by (1). Spell-damage aware damage; only exact lethal on a minion triggers.
            Add(67210, "AV_212", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 2
                    && card[GameTag.SPELL_SCHOOL] == 1 && (int)card.Set == Alterac, "AV_212", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t == null) return;
                        new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (!HonorablyKilled(t)) return;
                        foreach (var spell in c.HandZone.Where(h => h.Card.Type == CardType.SPELL).ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_212e"), (IPlayable)s, spell);
                    })
                };
            });
            Enchant(67285, "AV_212e", Effects.ReduceCost(1));

            // [AV_315] Deliverance — 3-mana Priest Common Holy spell: Deal $3 damage to a minion. Honorable Kill:
            // Summon a new 3/3 copy of it. The fresh copy carries the victim's card body, resized by printed AV_315e2.
            Add(67759, "AV_315", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 3
                    && card[GameTag.SPELL_SCHOOL] == 5 && (int)card.Set == Alterac, "AV_315", "card data");
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        var cardBody = target.Card;
                        new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (!HonorablyKilled(target) || c.BoardZone.IsFull) return;
                        var copy = (Minion)Entity.FromCard(c, cardBody);
                        Generic.SummonBlock(g, copy, c.BoardZone.SlotCount, (IPlayable)s);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_315e2"), (IPlayable)s, copy);
                    })
                };
            });
            Enchant(67869, "AV_315e2", Effects.SetAttackHealth(3));

            // [ONY_010] Dragonbane Shot — 2-mana Hunter Rare spell: Deal $2 damage. Honorable Kill: Add a Dragonbane
            // Shot to your hand. Spell-damage aware; an exact-lethal minion kill adds one fresh copy.
            Add(71233, "ONY_010", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.HUNTER && card.Cost == 2
                    && (int)card.Set == Alterac, "ONY_010", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t == null) return;
                        new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (HonorablyKilled(t))
                            new AddCardTo("ONY_010", EntityType.HAND).Process(g, c, s, t, stack);
                    })
                };
            });

            // [AV_209] Dreadprison Glaive — 1-mana 1/3 Demon Hunter Common weapon: Honorable Kill: Deal damage equal to
            // your hero's Attack to the enemy hero. The hero's Attack is read from the equipped weapon at trigger time.
            Add(67204, "AV_209", card =>
            {
                Require(card.Type == CardType.WEAPON && card.Class == CardClass.DEMONHUNTER && card.Cost == 1
                    && card.ATK == 1 && card.Health == 3 && (int)card.Set == Alterac, "AV_209", "card data");
                WeaponAfterAttackKill(card, new CustomTask((g, c, s, t, stack) =>
                {
                    int attack = s is Weapon weapon ? weapon.AttackDamage : c.Hero.AttackDamage;
                    if (attack > 0) new DamageTask(attack, EntityType.OP_HERO).Process(g, c, s, t, stack);
                }));
            });

            // [AV_244] Bloodseeker — 2-mana 2/2 Hunter Common weapon: Honorable Kill: Gain +1/+1. The buff is the
            // printed AV_244e (+1 Attack, +1 durability) applied to the weapon itself.
            Add(67574, "AV_244", card =>
            {
                Require(card.Type == CardType.WEAPON && card.Class == CardClass.HUNTER && card.Cost == 2
                    && card.ATK == 2 && card.Health == 2 && (int)card.Set == Alterac, "AV_244", "card data");
                WeaponAfterAttackKill(card, new AddEnchantmentTask("AV_244e", EntityType.SOURCE));
            });
            // Weapons track durability in DURABILITY, so +1/+1 is +1 Attack and +1 DURABILITY.
            Enchant(67814, "AV_244e", Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1));

            // [AV_402] The Lobotomizer — 2-mana 2/2 Rogue Epic weapon: Honorable Kill: Get a copy of the top card of
            // your opponent's deck. The opponent keeps the original; the copy goes to your hand.
            Add(70488, "AV_402", card =>
            {
                Require(card.Type == CardType.WEAPON && card.Class == CardClass.ROGUE && card.Cost == 2
                    && card.ATK == 2 && card.Health == 2 && (int)card.Set == Alterac, "AV_402", "card data");
                WeaponAfterAttackKill(card, new CustomTask((g, c, s, t, stack) =>
                {
                    var top = c.Opponent.DeckZone.TopCard;
                    if (top != null) Generic.Copy(c, (IPlayable)s, top, Zone.HAND);
                }));
            });
        }
    }
}
