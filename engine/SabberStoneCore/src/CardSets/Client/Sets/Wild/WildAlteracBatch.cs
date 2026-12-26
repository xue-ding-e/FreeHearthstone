using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Fractured in Alterac Valley (set 1626) and its Onyxia's Lair mini-set batch. Every registered card has a
    /// runtime proof in AlteracBatchProof (tests/engine-proof/AlteracBatchProof.cs). Cards are registered as Wild
    /// effect modules and excluded from the legacy random pools. Cards whose printed mechanic requires a hook that
    /// does not exist yet (Honorable Kill, for example) are deliberately not registered here.
    /// </summary>
    internal static class WildAlteracBatch
    {
        private const int Alterac = 1626;

        // Elemental that Freezes: shared by Bearon Gla'shear (AV_257) and Wildpaw Cavern (AV_268).
        internal const string FrozenStagguardId = "AV_257t";
        internal const int FrozenStagguardDbf = 72818;
        // 2/2 Wolf with Stealth: shared by Dire Frostwolf (AV_211) and Frostwolf Kennels (AV_360).
        internal const string FrostwolfCubId = "AV_211t";
        internal const int FrostwolfCubDbf = 72718;
        // 5/5 Defender with Taunt: shared by Templar Captain (AV_339) and Protect the Innocent (AV_342).
        internal const string StormpikeDefenderId = "AV_342t";
        internal const int StormpikeDefenderDbf = 71151;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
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

            // ============================================================ SPELLS / REPRINTS

            // [AV_107] Glaciate — 6-mana Shaman Rare Frost spell: Discover an 8-Cost minion. Summon and Freeze it.
            // Same Discover -> summon -> Freeze recipe as CORE_AV_107 (whose declared eight-cost-minion pool is reused
            // through its DBF id); the Alterac print registers its own recipe key because recipe keys are unique.
            Add(67192, "AV_107", card =>
            {
                Require(card.Name == "Glaciate" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Cost == 6 && (int)card.Set == Alterac && card[GameTag.SPELL_SCHOOL] == 3,
                    "AV_107", "card data");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/AV_107/v1",
                        new DiscoverThenContinueTask(CoreCostPools.EightCostMinion(), recipeDbfId: 127473),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables.SingleOrDefault() as Minion;
                            if (chosen != null && !c.BoardZone.IsFull)
                            {
                                Generic.RemoveFromZone(c, chosen);
                                Generic.SummonBlock(g, chosen, c.BoardZone.SlotCount, s);
                                g.Facts.Freeze(chosen, s);
                            }
                            stack.Playables.Clear();
                        }))
                };
            });

            // [AV_213] Vitality Surge — 2-mana Paladin Common Holy spell: Draw a minion. Restore Health to your hero
            // equal to its Cost. The drawn card's current Cost is read after the draw resolves.
            Add(67211, "AV_213", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PALADIN && card.Cost == 2
                    && card[GameTag.SPELL_SCHOOL] == 5 && (int)card.Set == Alterac, "AV_213", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.MINION);
                        if (drawn != null) ctx.Heal(c.Hero.Id, drawn.Cost);
                    })
                };
            });

            // [AV_218] Mass Polymorph — 7-mana Mage Epic Arcane spell: Transform all minions into 1/1 Sheep (AV_218t).
            Add(67224, "AV_218", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 7
                    && card[GameTag.SPELL_SCHOOL] == 1 && (int)card.Set == Alterac, "AV_218", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var targets = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => !m.IsDead && !m.Untouchable).Select(m => m.Id).ToArray();
                        foreach (int id in targets)
                        {
                            if (g.State != State.RUNNING) break;
                            if (g.IdEntityDic.TryGetValue(id, out var entity) && entity is Minion m
                                && m.Zone == m.Controller.BoardZone && !m.IsDead && !m.Untouchable)
                                ctx.Transform(id, "AV_218t");
                        }
                    })
                };
            });
            Add(72677, "AV_218t", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 1 && card.ATK == 1 && card.Health == 1
                    && card.IsRace(Race.BEAST) && !card.Collectible, "AV_218t", "token data");
            });

            // [AV_250] Snowball Fight! — 3-mana Shaman Epic Frost spell: Deal $1 damage to a minion and Freeze it.
            // If it survives, repeat this on another minion! A random other minion is hit each time the previous
            // target survives; a lethal (or Divine Shield absorbed?) hit ends the chain. Freeze applies to every
            // minion hit (even one the damage kills, since Freeze and damage are one clause).
            Add(67751, "AV_250", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN && card.Cost == 3
                    && card[GameTag.SPELL_SCHOOL] == 3 && (int)card.Set == Alterac, "AV_250", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion first) return;
                        var hit = new HashSet<int>();
                        Minion current = first;
                        while (current != null)
                        {
                            hit.Add(current.Id);
                            new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(g, c, s, current, stack);
                            g.Facts.Freeze(current, (IPlayable)s);
                            g.DeathProcessingAndAuraUpdate();
                            if (g.State != State.RUNNING) return;
                            if (current.IsDead || current.Zone != current.Controller.BoardZone) return;
                            var candidates = g.Characters.OfType<Minion>()
                                .Where(m => !hit.Contains(m.Id) && !m.IsDead && !m.Untouchable && m.Zone == m.Controller.BoardZone)
                                .ToArray();
                            if (candidates.Length == 0) return;
                            current = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                            if (candidates.Length > 1) g.OnRandomHappened(true);
                        }
                    })
                };
            });

            // [AV_281] Felfire in the Hole! — 5-mana Warlock Epic Fel spell: Draw a spell and deal $2 damage to all
            // enemies. If it's a Fel spell, deal $1 more. The drawn card is inspected before the damage resolves.
            Add(70003, "AV_281", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK && card.Cost == 5
                    && card[GameTag.SPELL_SCHOOL] == 7 && (int)card.Set == Alterac, "AV_281", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.SPELL);
                        int amount = drawn != null && drawn.Card[GameTag.SPELL_SCHOOL] == 7 ? 3 : 2;
                        new DamageTask(amount, EntityType.ENEMIES, spellDmg: true).Process(g, c, s, t, stack);
                    })
                };
            });

            // [AV_282] Build a Snowman — 3-mana Mage Rare Frost spell: Summon a 3/3 Snowman that Freezes.
            // Add "Build a Snowbrute" to your hand. The three linked spells upgrade 3/3 -> 6/6 -> 9/9.
            Add(70005, "AV_282", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 3
                    && card[GameTag.SPELL_SCHOOL] == 3 && (int)card.Set == Alterac, "AV_282", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new CustomTask((g, c, s, t, stack) =>
                            new EffectContext(g, c.Id, s.Id, stack: stack).Summon("AV_282t")),
                        new AddCardTo("AV_282t2", EntityType.HAND))
                };
            });
            Add(70007, "AV_282t2", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 6
                    && card[GameTag.SPELL_SCHOOL] == 3 && !card.Collectible, "AV_282t2", "token data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new CustomTask((g, c, s, t, stack) =>
                            new EffectContext(g, c.Id, s.Id, stack: stack).Summon("AV_282t3")),
                        new AddCardTo("AV_282t4", EntityType.HAND))
                };
            });
            Add(70009, "AV_282t4", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 9
                    && !card.Collectible, "AV_282t4", "token data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        new EffectContext(g, c.Id, s.Id, stack: stack).Summon("AV_282t5"))
                };
            });
            Add(70006, "AV_282t", card =>
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 3 && card.Health == 3
                    && card[GameTag.FREEZE] == 1 && !card.Collectible, "AV_282t", "token data"));
            Add(70008, "AV_282t3", card =>
                Require(card.Type == CardType.MINION && card.Cost == 6 && card.ATK == 6 && card.Health == 6
                    && card[GameTag.FREEZE] == 1 && !card.Collectible, "AV_282t3", "token data"));
            Add(70010, "AV_282t5", card =>
                Require(card.Type == CardType.MINION && card.Cost == 9 && card.ATK == 9 && card.Health == 9
                    && card[GameTag.FREEZE] == 1 && !card.Collectible, "AV_282t5", "token data"));

            // [AV_292] Heart of the Wild — 3-mana Druid Common spell: Give a minion +2/+2, then give your Beasts
            // +1/+1. The chosen minion receives both buffs when it is one of your Beasts.
            Add(70249, "AV_292", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DRUID && card.Cost == 3
                    && (int)card.Set == Alterac, "AV_292", "card data");
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_292e"), (IPlayable)s, target);
                        foreach (var beast in c.BoardZone.Interactable
                            .Where(m => !m.IsDead && !m.Untouchable && m.Card.IsRace(Race.BEAST)).ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_292e2"), (IPlayable)s, beast);
                    })
                };
            });
            Enchant(70250, "AV_292e", Effects.AttackHealth_N(2));
            Enchant(74750, "AV_292e2", Effects.AttackHealth_N(1));

            // [AV_322] Snowed In — 3-mana Warrior Epic Frost spell: Destroy a damaged minion. Freeze all other minions.
            Add(68246, "AV_322", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR && card.Cost == 3
                    && card[GameTag.SPELL_SCHOOL] == 3 && (int)card.Set == Alterac, "AV_322", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_DAMAGED_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        int targetId = target.Id;
                        target.Destroy();
                        g.DeathProcessingAndAuraUpdate();
                        if (g.State != State.RUNNING) return;
                        foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToArray())
                        {
                            if (m.Id == targetId || m.IsDead || m.Untouchable) continue;
                            g.Facts.Freeze(m, (IPlayable)s);
                        }
                    })
                };
            });

            // [AV_330] Gift of the Naaru — 1-mana Priest Epic Holy spell: Restore #3 Health to all characters.
            // If any are still damaged, draw a card. "Still damaged" is any surviving character with Damage > 0.
            Add(70026, "AV_330", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 1
                    && card[GameTag.SPELL_SCHOOL] == 5 && (int)card.Set == Alterac, "AV_330", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new HealTask(3, EntityType.ALL),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.State != State.RUNNING) return;
                            bool stillDamaged = c.Hero.Damage > 0 || c.Opponent.Hero.Damage > 0
                                || c.BoardZone.GetAll().Any(m => m.Damage > 0 && !m.IsDead)
                                || c.Opponent.BoardZone.GetAll().Any(m => m.Damage > 0 && !m.IsDead);
                            if (stillDamaged) new DrawTask(1).Process(g, c, s, t, stack);
                        }))
                };
            });

            // [AV_324] Shadow Word: Devour — 1-mana Priest Epic Shadow spell: Choose a minion. It steals 1 Health
            // from ALL other minions. A Health steal is a stat transfer, not damage: each other minion gets -1
            // Health ("Inferior", AV_324e3) and the chosen minion gets +1 Health ("Superior", AV_324e2) for each
            // other minion. Minions whose Health reaches 0 die in the following death processing.
            Add(70020, "AV_324", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 1
                    && card[GameTag.SPELL_SCHOOL] == 6 && (int)card.Set == Alterac, "AV_324", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion chosen || chosen.IsDead || chosen.Zone != chosen.Controller.BoardZone) return;
                        var others = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => m.Id != chosen.Id && !m.IsDead && !m.Untouchable && m.Zone == m.Controller.BoardZone)
                            .ToArray();
                        foreach (var m in others)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_324e3"), (IPlayable)s, m);
                        for (int i = 0; i < others.Length; i++)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_324e2"), (IPlayable)s, chosen);
                        foreach (var m in others)
                            if (m.Health <= 0) m.ToBeDestroyed = true;
                        g.DeathProcessingAndAuraUpdate();
                    })
                };
            });
            Enchant(76050, "AV_324e2", Effects.Health_N(1));
            Enchant(76057, "AV_324e3", Effects.Health_N(-1));

            // [ONY_006] Deep Breath — 5-mana Mage Rare Fire spell: Deal $2 damage to a minion and its neighbors.
            // (Improved by number of other spells in your hand.) The base damage is 2; each other spell in hand
            // adds 1. Damage is spell-damage aware and hits the target plus its immediate board neighbours.
            Add(71229, "ONY_006", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 5
                    && card[GameTag.SPELL_SCHOOL] == 2 && (int)card.Set == Alterac, "ONY_006", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        int otherSpells = c.HandZone.Count(h => h.Card.Type == CardType.SPELL && h.Id != s.Id);
                        int damage = 2 + otherSpells;
                        var victims = new List<ICharacter> { target };
                        var board = target.Controller.BoardZone.GetAll();
                        int index = Array.IndexOf(board, target);
                        if (index >= 0)
                        {
                            if (index - 1 >= 0) victims.Add(board[index - 1]);
                            if (index + 1 < board.Length) victims.Add(board[index + 1]);
                        }
                        new EffectContext(g, c.Id, s.Id, stack: stack)
                            .DamageBatch(victims.Select(v => v.Id), damage, spellDamage: true);
                    })
                };
            });

            // [ONY_011] Don't Stand in the Fire! — 5-mana Shaman Rare Fire spell, Overload (1) printed:
            // Deal $10 damage randomly split among all enemy minions. Ten spell-damage-aware 1-damage hits, each
            // re-rolled over the living enemy minions with deaths settling between hits.
            Add(71234, "ONY_011", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN && card.Cost == 5
                    && card[GameTag.SPELL_SCHOOL] == 2 && card[GameTag.OVERLOAD] == 1 && (int)card.Set == Alterac,
                    "ONY_011", "card data");
                card.Power = new Power
                {
                    PowerTask = SplitHits.Inline(10, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1),
                        deathProcessing: true, spellDmg: true)
                };
            });

            // [ONY_013] Bracing Cold — 2-mana Shaman Rare Frost spell: Restore #5 Health to your hero.
            // Reduce the Cost of a random spell in your hand by (2).
            Add(71236, "ONY_013", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN && card.Cost == 2
                    && card[GameTag.SPELL_SCHOOL] == 3 && (int)card.Set == Alterac, "ONY_013", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new HealTask(5, EntityType.HERO),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var spells = c.HandZone.Where(h => h.Card.Type == CardType.SPELL).ToArray();
                            if (spells.Length == 0) return;
                            var pick = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                            if (spells.Length > 1) g.OnRandomHappened(true);
                            if (pick is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 2);
                        }))
                };
            });

            // [ONY_023] Hit It Very Hard — 1-mana Warrior Common spell: Gain +10 Attack and "Can't attack heroes"
            // this turn. Both riders live on the one-turn hero enchantment (ONY_023e).
            Add(71249, "ONY_023", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR && card.Cost == 1
                    && (int)card.Set == Alterac, "ONY_023", "card data");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("ONY_023e", EntityType.HERO) };
            });
            Add(71262, "ONY_023e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "ONY_023e", "enchantment data");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(10),
                        new Effect(GameTag.CANNOT_ATTACK_HEROES, EffectOperator.SET, 1))
                    {
                        IsOneTurnEffect = true
                    }
                };
            });

            // [ONY_025] Shoulder Check — 1-mana Warrior Rare Tradeable spell: Give a minion +2/+1 and Rush.
            Add(71251, "ONY_025", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR && card.Cost == 1
                    && card[GameTag.TRADEABLE] == 1 && (int)card.Set == Alterac, "ONY_025", "card data");
                TargetMinion(card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("ONY_025e", EntityType.TARGET) };
            });
            Add(80068, "ONY_025e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "ONY_025e", "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1), Effects.Rush) };
            });

            // [ONY_024] Onyxian Drake — 4-mana Warrior Common Dragon with Taunt:
            // Battlecry: Deal damage equal to your Armor to an enemy minion.
            Add(71250, "ONY_024", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARRIOR && card.Cost == 4
                    && card.ATK == 4 && card.Health == 5 && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac,
                    "ONY_024", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int armor = c.Hero.Armor;
                        if (armor > 0 && t is Minion enemy && enemy.Zone == c.Opponent.BoardZone)
                            new DamageTask(armor, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // [ONY_007] Haleh, Matron Protectorate — 8-mana Mage Legendary Dragon: After you cast a spell, deal 4
            // damage randomly split among all enemies. Four independent 1-damage hits re-rolled over enemy characters.
            Add(71230, "ONY_007", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.MAGE && card.Cost == 8
                    && card.ATK == 4 && card.Health == 12 && (int)card.Set == Alterac, "ONY_007", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = SplitHits.Inline(4, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1),
                            deathProcessing: true)
                    }
                };
            });

            // ============================================================ MINIONS

            // [AV_102] Popsicooler — 3-mana 3/3 Neutral Epic Elemental: Deathrattle: Freeze two random enemy minions.
            Add(66887, "AV_102", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 3 && card.Health == 3
                    && (int)card.Set == Alterac, "AV_102", "card data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var candidates = c.Opponent.BoardZone.Interactable
                            .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                        if (candidates.Length == 0) return;
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        foreach (var m in ctx.SampleDistinct(candidates, 2))
                            if (!m.IsDead && m.Zone == m.Controller.BoardZone) g.Facts.Freeze(m, (IPlayable)s);
                    })
                };
            });

            // [AV_112] Snowblind Harpy — 3-mana 3/4 Neutral Rare: Battlecry: If you're holding a Frost spell, gain 5 Armor.
            Add(67352, "AV_112", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_112", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.HandZone.Any(h => h is Spell && HarbingerOfWinter.FrostSpell(h))),
                        new ArmorTask(5))
                };
            });

            // [AV_125] Tower Sergeant — 4-mana 4/4 Neutral Common: Battlecry: If you control at least 2 other minions,
            // gain +2/+2.
            Add(70225, "AV_125", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_125", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.BoardZone.Interactable.Count(m => m.Id != p.Id) >= 2),
                        new AddEnchantmentTask("AV_125e", EntityType.SOURCE))
                };
            });
            Enchant(80081, "AV_125e", Effects.AttackHealth_N(2));

            // [AV_126] Bunker Sergeant — 3-mana 2/4 Neutral Common: Battlecry: If your opponent has 2 or more minions,
            // deal 1 damage to all enemy minions.
            Add(70226, "AV_126", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_126", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.Opponent.BoardZone.Interactable.Count() >= 2),
                        new DamageTask(1, EntityType.OP_MINIONS))
                };
            });

            // [AV_129] Blood Guard — 5-mana 4/7 Neutral Common: Whenever this minion takes damage, give your minions
            // +1 Attack. Every resolution of damage on this minion (it may survive several separate hits) buffs all
            // currently friendly minions, itself included.
            Add(70231, "AV_129", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 4 && card.Health == 7
                    && (int)card.Set == Alterac, "AV_129", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddEnchantmentTask("AV_129e", EntityType.MINIONS)
                    }
                };
            });
            Enchant(74939, "AV_129e", Effects.Attack_N(1));

            // [AV_130] Legionnaire — 6-mana 9/3 Neutral Common: Deathrattle: Give all minions in your hand +2/+2.
            Add(70232, "AV_130", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 6 && card.ATK == 9 && card.Health == 3
                    && (int)card.Set == Alterac, "AV_130", "card data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var hand in c.HandZone.Where(h => h.Card.Type == CardType.MINION).ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_130e"), (IPlayable)s, hand);
                    })
                };
            });
            Enchant(70233, "AV_130e", Effects.AttackHealth_N(2));

            // [AV_136] Kobold Taskmaster — 3-mana 2/4 Neutral Rare: Battlecry: Add 2 Armor Scraps (AV_136t) to your
            // hand that give +2 Health to a minion.
            Add(70240, "AV_136", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_136", "card data");
                card.Power = new Power { PowerTask = new AddCardTo("AV_136t", EntityType.HAND, 2) };
            });
            Add(71424, "AV_136t", card =>
            {
                Require(card.Type == CardType.SPELL && card.Cost == 1 && !card.Collectible, "AV_136t", "token data");
                TargetMinion(card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("AV_136e", EntityType.TARGET) };
            });
            Enchant(73746, "AV_136e", Effects.Health_N(2));

            // [AV_211] Dire Frostwolf — 4-mana 4/4 Druid Common Beast with Stealth (printed):
            // Deathrattle: Summon a 2/2 Wolf with Stealth (AV_211t).
            Add(67209, "AV_211", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 4
                    && card.ATK == 4 && card.Health == 4 && card[GameTag.STEALTH] == 1 && (int)card.Set == Alterac,
                    "AV_211", "card data");
                card.Power = new Power { DeathrattleTask = new SummonTask(FrostwolfCubId, SummonSide.DEATHRATTLE) };
            });
            Add(FrostwolfCubDbf, FrostwolfCubId, card =>
                Require(card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && card[GameTag.STEALTH] == 1 && card.IsRace(Race.BEAST) && !card.Collectible,
                    FrostwolfCubId, "token data"));

            // [AV_219] Ram Commander — 2-mana 2/2 Neutral Common: Battlecry: Add two 1/1 Rams with Rush (AV_219t)
            // to your hand.
            Add(67233, "AV_219", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && (int)card.Set == Alterac, "AV_219", "card data");
                card.Power = new Power { PowerTask = new AddCardTo("AV_219t", EntityType.HAND, 2) };
            });
            Add(67247, "AV_219t", card =>
                Require(card.Type == CardType.MINION && card.Cost == 1 && card.ATK == 1 && card.Health == 1
                    && card[GameTag.RUSH] == 1 && !card.Collectible, "AV_219t", "token data"));

            // [AV_262] Warden of Chains — 4-mana 2/6 Demon Hunter Rare with Taunt (printed):
            // Battlecry: If you're holding a Demon that costs (5) or more, gain +1/+2.
            Add(67887, "AV_262", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER && card.Cost == 4
                    && card.ATK == 2 && card.Health == 6 && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac,
                    "AV_262", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.HandZone.Any(h => h.Card.Type == CardType.MINION
                            && h.Card.IsRace(Race.DEMON) && h.Cost >= 5)),
                        new AddEnchantmentTask("AV_262e2", EntityType.SOURCE))
                };
            });
            Enchant(71376, "AV_262e2", Effects.Attack_N(1), Effects.Health_N(2));

            // [AV_294] Clawfury Adept — 2-mana 2/3 Druid Common: Battlecry: Give all other friendly characters
            // +1 Attack this turn. Covers the hero and every other friendly minion; the Adept itself is excluded.
            Add(70295, "AV_294", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 2
                    && card.ATK == 2 && card.Health == 3 && (int)card.Set == Alterac, "AV_294", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("AV_294e", EntityType.HERO),
                        new AddEnchantmentTask("AV_294e", EntityType.MINIONS_NOSOURCE))
                };
            });
            Add(70296, "AV_294e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_294e", "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } };
            });

            // [AV_323] Scrapsmith — 3-mana 2/4 Warrior Common with Taunt (printed):
            // Battlecry: Add two 2/4 Grunts with Taunt (AV_323t) to your hand.
            Add(68255, "AV_323", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARRIOR && card.Cost == 3
                    && card.ATK == 2 && card.Health == 4 && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac,
                    "AV_323", "card data");
                card.Power = new Power { PowerTask = new AddCardTo("AV_323t", EntityType.HAND, 2) };
            });
            Add(71040, "AV_323t", card =>
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && card[GameTag.TAUNT] == 1 && !card.Collectible, "AV_323t", "token data"));

            // [AV_335] Hunter 3-mana 4/3 Common: Battlecry: If you control a Secret, gain +1/+1 and Stealth.
            Add(70105, "AV_335", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.HUNTER && card.Cost == 3
                    && card.ATK == 4 && card.Health == 3 && (int)card.Set == Alterac, "AV_335", "card data");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.SecretZone.Count > 0),
                        new AddEnchantmentTask("AV_335e", EntityType.SOURCE))
                };
            });
            Add(70111, "AV_335e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_335e", "enchantment data");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1), Effects.StealthEff)
                };
            });

            // [AV_251] Cheaty Snobold — 3-mana 3/4 Shaman Epic: After an enemy is Frozen, deal 3 damage to it.
            // TriggerType.FROZEN passes the frozen minion as the trigger sender; OP_MINIONS limits it to enemies.
            Add(67761, "AV_251", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.SHAMAN && card.Cost == 3
                    && card.ATK == 3 && card.Health == 4 && (int)card.Set == Alterac, "AV_251", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.FROZEN)
                    {
                        TriggerSource = TriggerSource.OP_MINIONS,
                        SingleTask = new DamageTask(3, EntityType.TARGET)
                    }
                };
            });

            // [AV_326] Luminous Geode — 2-mana 1/4 Priest Common Elemental: After a friendly minion is healed,
            // give it +2 Attack. TriggerType.HEAL's sender is the healed character.
            Add(70022, "AV_326", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PRIEST && card.Cost == 2
                    && card.ATK == 1 && card.Health == 4 && (int)card.Set == Alterac, "AV_326", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.HEAL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion),
                        SingleTask = new AddEnchantmentTask("AV_326e", EntityType.TARGET)
                    }
                };
            });
            Enchant(71092, "AV_326e", Effects.Attack_N(2));

            // [AV_325] Undying Disciple — 6-mana 3/7 Priest Rare Undead with Taunt (printed):
            // Deathrattle: Deal damage equal to this minion's Attack to all enemy minions.
            Add(70021, "AV_325", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PRIEST && card.Cost == 6
                    && card.ATK == 3 && card.Health == 7 && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac,
                    "AV_325", "card data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int attack = s is Minion m ? m.AttackDamage : s[GameTag.ATK];
                        if (attack <= 0) return;
                        new DamageTask(attack, EntityType.OP_MINIONS).Process(g, c, s, t, stack);
                    })
                };
            });

            // [AV_328] Spirit Guide — 5-mana 5/5 Priest Common Undead with Taunt (printed):
            // Deathrattle: Draw a Holy spell and a Shadow spell. Two filtered draws; a missing school draws nothing.
            Add(70024, "AV_328", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PRIEST && card.Cost == 5
                    && card.ATK == 5 && card.Health == 5 && card[GameTag.TAUNT] == 1 && (int)card.Set == Alterac,
                    "AV_328", "card data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        ctx.DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 5);
                        ctx.DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 6);
                    })
                };
            });

            // [AV_334] Stormpike Battle Ram — 4-mana 4/3 Hunter Rare Beast with Rush (printed):
            // Deathrattle: Your next Beast costs (2) less. A one-use controller-scoped cost rule limited to Beasts.
            Add(70104, "AV_334", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.HUNTER && card.Cost == 4
                    && card.ATK == 4 && card.Health == 3 && card[GameTag.RUSH] == 1 && (int)card.Set == Alterac,
                    "AV_334", "card data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                        CostRules.AddNextCardRule(c, race: Race.BEAST, reduction: 2, enchantmentId: 70110))
                };
            });

            // [AV_137] Irondeep Trogg — 1-mana 1/2 Neutral Rare: After your opponent casts a spell, summon another
            // Irondeep Trogg. AFTER_CAST fires once the enemy spell has resolved, so the fresh Trogg is not hit by
            // the spell that summoned it.
            Add(70241, "AV_137", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 1 && card.ATK == 1 && card.Health == 2
                    && (int)card.Set == Alterac, "AV_137", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new SummonTask("AV_137", SummonSide.RIGHT)
                    }
                };
            });

            // [AV_339] Templar Captain — 8-mana 8/8 Paladin Rare with Rush (printed):
            // After this attacks a minion, summon a 5/5 Defender with Taunt (AV_342t). CurrentEventData.EventTarget
            // is still the defender during AFTER_ATTACK; attacking the enemy hero does not summon.
            Add(70262, "AV_339", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PALADIN && card.Cost == 8
                    && card.ATK == 8 && card.Health == 8 && card[GameTag.RUSH] == 1 && (int)card.Set == Alterac,
                    "AV_339", "card data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion),
                        SingleTask = new SummonTask(StormpikeDefenderId, SummonSide.RIGHT)
                    }
                };
            });
            Add(StormpikeDefenderDbf, StormpikeDefenderId, card =>
                Require(card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 5 && card.Health == 5
                    && card[GameTag.TAUNT] == 1 && !card.Collectible, StormpikeDefenderId, "token data"));

            // [AV_341] Cavalry Horn — 5-mana 3/2 Paladin Common weapon: Deathrattle: Summon the lowest Cost minion
            // in your hand. Ties are broken uniformly at random; only minion cards in hand are candidates.
            Add(70264, "AV_341", card =>
            {
                Require(card.Type == CardType.WEAPON && card.Class == CardClass.PALADIN && card.Cost == 5
                    && card.ATK == 3 && card.Health == 2 && (int)card.Set == Alterac, "AV_341", "card data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var candidates = c.HandZone.Where(h => h.Card.Type == CardType.MINION).ToArray();
                        if (candidates.Length == 0) return;
                        int lowestCost = candidates.Min(h => h.Cost);
                        var tied = candidates.Where(h => h.Cost == lowestCost).ToArray();
                        var pick = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
                        if (tied.Length > 1) g.OnRandomHappened(true);
                        if (pick is not Minion minion) return;
                        if (!Generic.RemoveFromZone(c, minion)) return;
                        int position = EffectContext.DeathrattlePosition(c, s);
                        Generic.SummonBlock(g, minion, position, (IPlayable)s);
                    })
                };
            });

            // [AV_342] Protect the Innocent — 5-mana Paladin Rare spell: Summon a 5/5 Defender with Taunt.
            // If your hero was healed this turn, summon another. AmountHeroHealedThisTurn is the engine's per-turn
            // accumulator of actual Health restored to the controller's hero.
            Add(70263, "AV_342", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PALADIN && card.Cost == 5
                    && (int)card.Set == Alterac, "AV_342", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        ctx.Summon(StormpikeDefenderId);
                        if (c.AmountHeroHealedThisTurn > 0) ctx.Summon(StormpikeDefenderId);
                    })
                };
            });

            // ============================================================ OBJECTIVES ("Lasts 3 turns")

            // [AV_147] Dun Baldar Bunker — 2-mana Hunter Rare: At the end of your turn, draw a Secret and set its
            // Cost to (1). Lasts 3 turns.
            Add(71321, "AV_147", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.HUNTER && card.Cost == 2
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_147", "objective data");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) =>
                {
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                    var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SECRET] == 1);
                    if (drawn is Playable playable) CostRules.AddModifier(playable, EffectOperator.SET, 1);
                }), ownerEnd: true, everyTick: true);
            });

            // [AV_268] Wildpaw Cavern — 4-mana Shaman Rare: At the end of your turn, summon a 3/4 Elemental that
            // Freezes (AV_257t). Lasts 3 turns.
            Add(FrozenStagguardDbf, FrozenStagguardId, card =>
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                    && card[GameTag.FREEZE] == 1 && card.IsRace(Race.ELEMENTAL) && !card.Collectible,
                    FrozenStagguardId, "token data"));
            Add(68187, "AV_268", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN && card.Cost == 4
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_268", "objective data");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State == State.RUNNING)
                        new EffectContext(g, c.Id, s.Id, stack: stack).Summon(FrozenStagguardId);
                }), ownerEnd: true, everyTick: true);
            });

            // [AV_360] Frostwolf Kennels — 3-mana Druid Rare: At the end of your turn, summon a 2/2 Wolf with
            // Stealth (AV_211t). Lasts 3 turns.
            Add(73528, "AV_360", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DRUID && card.Cost == 3
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_360", "objective data");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State == State.RUNNING)
                        new EffectContext(g, c.Id, s.Id, stack: stack).Summon(FrostwolfCubId);
                }), ownerEnd: true, everyTick: true);
            });

            // [AV_657] Desecrated Graveyard — 3-mana Warlock Rare: At the end of your turn, destroy your lowest
            // Attack minion to summon a 4/4 Shade (AV_657t). Lasts 3 turns.
            Add(72440, "AV_657", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK && card.Cost == 3
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_657", "objective data");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    var candidates = c.BoardZone.Interactable
                        .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                    if (candidates.Length == 0) return;
                    int lowestAttack = candidates.Min(m => m.AttackDamage);
                    var tied = candidates.Where(m => m.AttackDamage == lowestAttack).ToArray();
                    var pick = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
                    if (tied.Length > 1) g.OnRandomHappened(true);
                    pick.Destroy();
                    g.DeathProcessingAndAuraUpdate();
                    if (g.State != State.RUNNING) return;
                    if (pick.Zone != c.BoardZone)
                        new EffectContext(g, c.Id, s.Id, stack: stack).Summon("AV_657t");
                }), ownerEnd: true, everyTick: true);
            });
            Add(72441, "AV_657t", card =>
                Require(card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && !card.Collectible, "AV_657t", "token data"));

            // [AV_660] Iceblood Garrison — 2-mana Warrior Rare: At the end of your turn, deal $1 damage to all
            // minions. Lasts 3 turns.
            Add(72460, "AV_660", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR && card.Cost == 2
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_660", "objective data");
                ObjectiveRules.Declare(card, 3, new DamageTask(1, EntityType.ALLMINIONS), ownerEnd: true, everyTick: true);
            });

            // [AV_664] Stormpike Aid Station — 3-mana Priest Rare: At the end of your turn, give your minions +2
            // Health. Lasts 3 turns.
            Add(72563, "AV_664", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 3
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1 && (int)card.Set == Alterac,
                    "AV_664", "objective data");
                ObjectiveRules.Declare(card, 3, new AddEnchantmentTask("AV_664e2", EntityType.MINIONS),
                    ownerEnd: true, everyTick: true);
            });
            Enchant(73454, "AV_664e2", Effects.Health_N(2));

            // ============================================================ REPRINTS OWNED BY CORE

            // [ONY_018] Boomkin — 5-mana 4/5 Druid Rare with Choose One: Restore #8 Health to your hero; or Deal 4
            // damage. The CORE print already owns the two branch scripts and shared Choose One plumbing; the
            // Alterac print reuses that configure and is mapped to the same ONY_018t/ONY_018t2 branches.
            Add(71241, "ONY_018", card =>
            {
                Require(card.Name == "Boomkin" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 5 && card.ATK == 4 && card.Health == 5 && (int)card.Set == Alterac,
                    "ONY_018", "card data");
                CoreBoomkin.Configure(card);
                ChooseOneOptions.Overrides["ONY_018"] = new[] { "ONY_018t", "ONY_018t2" };
            });

            // [ONY_022] Battle Vicar — 2-mana 1/3 Paladin Rare: Battlecry: Discover a Holy spell. Same Discover ->
            // hand recipe and declared Holy-spell pool as CORE_ONY_022 (reused through its DBF id), with its own key.
            Add(71248, "ONY_022", card =>
            {
                Require(card.Name == "Battle Vicar" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Cost == 2 && card.ATK == 1 && card.Health == 3 && (int)card.Set == Alterac,
                    "ONY_022", "card data");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/ONY_022/v1",
                        new DiscoverThenContinueTask(CoreCostPools.HolySpell(), recipeDbfId: 128336),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables.SingleOrDefault();
                            if (chosen != null && Generic.RemoveFromZone(c, chosen))
                                Generic.AddHandPhase(c, chosen);
                        }))
                };
            });
        }
    }
}
