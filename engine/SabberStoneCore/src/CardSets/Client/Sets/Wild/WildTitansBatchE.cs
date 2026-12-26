using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    /// TITANS (set 1858) fifth collectible batch: next-turn / timed hand cost auras, Hodir's next-three-minions rule,
    /// Forge payoff, 8/8 transform copy, random split damage, Astral Automaton scaling,
    /// random Magnetic Mechs, Chill-o-matic's damage freeze and two Yogg-Saron mini-set cards (Void Scripture,
    /// Shadowtouched Kvaldir). Uses only existing shared primitives plus the CardForged notification and the
    /// HealingRules grant entry for YOG_300e.
    /// </summary>
    internal static class WildTitansBatchE
    {
        internal const int Titans = 1858;
        internal static readonly OfflinePoolFilter MageSpell = new OfflinePoolFilter(
            scope: PoolScope.Standard, classMode: PoolClassMode.ControllerAndNeutral, type: CardType.SPELL);

        [OfflinePool("YOG_507", 100995)]
        internal static PoolRequirement[] Pools507() => new[]
        {
            new PoolRequirement("mage-spell", MageSpell, new[] { "MAGE" })
        };

        private const GameTag HodirStacks = (GameTag)32452;
        private const GameTag AstralSummons = (GameTag)32454;
        private const GameTag TurnCounter = (GameTag)32451;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                try
                {
                    register(dbf, id, card =>
                    {
                        card.Implemented = true;
                        card.ExcludeFromLegacyRandomPools = true;
                        configure?.Invoke(card);
                    });
                }
                catch (Exception e)
                {
                    Console.WriteLine("TITANS_E_REGISTER_FAIL " + id + ": " + e);
                    throw;
                }
            }

            void Require(Card card, string name, CardType type, CardClass cls, Rarity rarity, int cost,
                int attack, int health, bool collectible = true)
            {
                if (card == null || card.AssetId <= 0 || card.Name != name || card.Type != type || card.Class != cls
                    || card.Rarity != rarity || card.Cost != cost || card.ATK != attack || card.Health != health
                    || card.Collectible != collectible || (int)card.Set != Titans)
                    throw new InvalidOperationException("Unexpected printed card: " + (card?.Id ?? "<null>") + " got "
                        + card?.AssetId + "/" + card?.Name + "/" + card?.Type + "/" + card?.Class + "/" + card?.Rarity
                        + "/" + card?.Cost + "/" + card?.ATK + "/" + card?.Health + "/" + card?.Collectible + "/" + (int?)card?.Set
                        + " expected " + name + "/" + type + "/" + cls + "/" + rarity + "/" + cost + "/" + attack
                        + "/" + health + "/" + collectible + "/" + Titans);
            }

            void Enchant(int dbf, string id, string name, string text, params IEffect[] effects) => Add(dbf, id, card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != name || card.Text != text)
                    throw new InvalidOperationException("Unexpected printed enchantment: " + name + " got " + card.Name + "/" + card.Type + "/" + card.Class + "/'" + card.Text + "'");
                card.Power = new Power { Enchant = new Enchant(effects) };
            });

            // ============================================================ SHAMAN

            // [TTN_830] Flash of Lightning — dbf 97354, 2-mana Shaman Epic Nature spell.
            // Draw a card. Next turn, your Nature spells cost (1) less.
            Add(97354, "TTN_830", card =>
            {
                Require(card, "Flash of Lightning", CardType.SPELL, CardClass.SHAMAN, Rarity.EPIC, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card.Text != "Draw a card.\nNext turn, your Nature spells cost (1) less.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_830");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DrawTask(1),
                        new AddEnchantmentTask("TTN_830e", EntityType.CONTROLLER))
                };
            });
            // [TTN_830e] Flash of Lightning — dbf 97356: waits for the controller's next turn, arms TTN_830e2 and is consumed.
            Add(97356, "TTN_830e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Flash of Lightning" || card.Text != "")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_830e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentPlayer != c) return;
                            new AddEnchantmentTask("TTN_830e2", EntityType.CONTROLLER).Process(g, c, s, t, stack);
                            RemoveEnchantmentTask.Task.Process(g, c, s, t);
                        })
                    }
                };
            });
            // [TTN_830e2] Flash of Lightning Discount — dbf 97357: for that next turn only, Nature spells in hand/deck cost (1) less.
            Add(97357, "TTN_830e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Flash of Lightning Discount" || card.Text != "")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_830e2");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND_AND_DECK, Effects.ReduceCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 4)
                    },
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentPlayer == c) RemoveEnchantmentTask.Task.Process(g, c, s, t);
                        })
                    }
                };
            });

            // ============================================================ PALADIN

            // [TTN_854] Inventor's Aura — dbf 98056, 2-mana Paladin Common Holy spell.
            // Your Mechs cost (1) less. Lasts 2 turns.
            Add(98056, "TTN_854", card =>
            {
                Require(card, "Inventor's Aura", CardType.SPELL, CardClass.PALADIN, Rarity.COMMON, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 5 || card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 2
                    || card.Text != "Your Mechs cost (1) less. Lasts @ turns.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_854");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TTN_854e", EntityType.CONTROLLER) };
            });
            // [TTN_854e] Empowered Workshop — dbf 100983: Mechs in hand/deck cost (1) less; removed at the end of the
            // controller's second turn (lasts 2 turns: the turn it is cast and the following one).
            Add(100983, "TTN_854e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Empowered Workshop" || card.Text != "Your Mechs cost (1) less.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_854e");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND_AND_DECK, Effects.ReduceCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card.IsRace(Race.MECHANICAL))
                    },
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentPlayer != c || !(s is Enchantment actor)) return;
                            int ends = actor[TurnCounter] + 1;
                            actor[TurnCounter] = ends;
                            if (ends >= 2) RemoveEnchantmentTask.Task.Process(g, c, s, t);
                        })
                    }
                };
            });

            // ============================================================ NEUTRAL

            // [TTN_752] Hodir, Father of Giants — dbf 98560, 8-mana Neutral Legendary 8/8.
            // Battlecry: Set the stats of the next three minions you play to 8/8. The play-side consumption runs in
            // OnMinionPlayed through the existing chained WildEffectHooks.MinigameMinionPlayed notification.
            Add(98560, "TTN_752", card =>
            {
                Require(card, "Hodir, Father of Giants", CardType.MINION, CardClass.HUNTER, Rarity.LEGENDARY, 8, 8, 8);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Set the stats\nof the next three minions you play to 8/8.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_752");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => { c[HodirStacks] = c[HodirStacks] + 3; })
                };
            });
            Enchant(98562, "TTN_752e1", "Gigantic!", "8/8.", Effects.SetAttack(8), Effects.SetMaxHealth(8));

            // [TTN_729] Melted Maker — dbf 97853, 3-mana Neutral Common 3/3 Elemental.
            // After you Forge a card, get a copy of it. ForgeRules.Forge raises WildEffectHooks.CardForged.
            Add(97853, "TTN_729", card =>
            {
                Require(card, "Melted Maker", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 3, 3);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "After you <b>Forge</b> a card,\nget a copy of it.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_729");
                card.Power = new Power();
            });

            // [TTN_716] Flame Behemoth — dbf 97593, 6-mana Neutral Legendary 4/5 Mechanical.
            // Battlecry: Get two random Magnetic Mechs. They cost (2) less.
            Add(97593, "TTN_716", card =>
            {
                Require(card, "Flame Behemoth", CardType.MINION, CardClass.NEUTRAL, Rarity.LEGENDARY, 6, 4, 5);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Get two\nrandom <b>Magnetic</b> Mechs. They cost (2) less.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_716");
                card.Power = new Power { PowerTask = new CustomTask(FlameBehemoth) };
            });
            Enchant(101107, "TTN_716e", "110% Efficiency", "Costs (2) less.", Effects.ReduceCost(2));

            // ============================================================ PRIEST

            // [TTN_441] Shapeless Constellation — dbf 97207, 8-mana Priest Epic 8/8.
            // Battlecry: Transform into an 8/8 copy of a random minion in your hand.
            Add(97207, "TTN_441", card =>
            {
                Require(card, "Shapeless Constellation", CardType.MINION, CardClass.PRIEST, Rarity.EPIC, 8, 8, 8);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Transform into\nan 8/8 copy of a random\nminion in your hand.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_441");
                card.Power = new Power { PowerTask = new CustomTask(ShapelessConstellation) };
            });
            Enchant(98239, "TTN_441e2", "Shapeless", "8/8.", Effects.SetAttack(8), Effects.SetMaxHealth(8));

            // [TTN_401] Astral Automaton — dbf 96422, 1-mana Priest Rare 1/2 Mechanical.
            // Has +1/+1 for each other Astral Automaton you've summoned this game. Every summon of an Astral Automaton
            // fires its own SELF AFTER_SUMMON (adds one TTN_401e per previous Automaton and bumps the controller count)
            // while every existing friendly Astral Automaton's MINIONS AFTER_SUMMON gives itself +1/+1 for the newcomer.
            Add(96422, "TTN_401", card =>
            {
                Require(card, "Astral Automaton", CardType.MINION, CardClass.PRIEST, Rarity.RARE, 1, 1, 2);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.AURA] != 1
                    || card.Text != "[x]Has +1/+1 for each other\nAstral Automaton you've\nsummoned this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_401");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_SUMMON)
                        {
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask(AstralSelfSummoned)
                        },
                        new Trigger(TriggerType.AFTER_SUMMON)
                        {
                            TriggerSource = TriggerSource.MINIONS,
                            Condition = new SelfCondition(p => p.Card.Id == "TTN_401"),
                            SingleTask = new CustomTask(AstralOtherSummoned)
                        })
                };
            });
            Enchant(97212, "TTN_401e", "Defense Matrix Online", "Increased Stats.", Effects.AttackHealth_N(1));

            // ============================================================ WARLOCK

            // [TTN_460] Mortal Eradication — dbf 97530, 3-mana Warlock Rare Shadow spell.
            // Deal $5 damage randomly split among all enemy minions. Restore 2 Health to your hero for each killed.
            Add(97530, "TTN_460", card =>
            {
                Require(card, "Mortal Eradication", CardType.SPELL, CardClass.WARLOCK, Rarity.RARE, 3, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6
                    || card.Text != "[x]Deal $5 damage randomly\nsplit among all enemy\nminions. Restore #2 Health\nto your hero for each killed.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_460");
                card.Power = new Power { PowerTask = new CustomTask(MortalEradication) };
            });

            // ============================================================ MAGE

            // [TTN_077] Chill-o-matic — dbf 97005, 2-mana Mage Common 2/3 Mechanical, Magnetic.
            // Freeze any character damaged by this minion. Card trigger is aggregated onto a magnetized host; TTN_077e
            // is the official merge actor.
            Add(97005, "TTN_077", card =>
            {
                Require(card, "Chill-o-matic", CardType.MINION, CardClass.MAGE, Rarity.COMMON, 2, 2, 3);
                if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                    || card[(GameTag)2787] != 105478 || card[GameTag.FREEZE] != 1
                    || card.Text != "<b>Magnetic</b>\n<b>Freeze</b> any character damaged by this minion.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_077");
                card.Power = new Power
                {
                    PowerTask = new MagneticTask(),
                    Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(FreezeDamagedTarget)
                    }
                };
            });
            Add(105478, "TTN_077e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Chill-o-matic" || card.Text != "<b>Freezes</b> any character damaged by this minion.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_077e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)).WithScriptStats() };
            });

            // ============================================================ YOGG-SARON MINI-SET

            // [YOG_507] Void Scripture — dbf 100995, 2-mana Mage Epic Shadow spell.
            // Discover a spell. If you have enough Mana to play it, cast a copy of it at a random enemy.
            Add(100995, "YOG_507", card =>
            {
                Require(card, "Void Scripture", CardType.SPELL, CardClass.MAGE, Rarity.RARE, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6 || card[GameTag.DISCOVER] != 1
                    || card.Text != "<b>Discover</b> a spell.\nIf you have enough Mana to play it, cast a copy of it at a random enemy.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_507");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/YOG_507/v1",
                        new DiscoverThenContinueTask(MageSpell, recipeDbfId: 100995),
                        new CustomTask(CastDiscoveredCopyIfAffordable))
                };
            });

            // [YOG_300] Shadowtouched Kvaldir — dbf 101493, 1-mana Priest Rare 1/3 Undead.
            // Battlecry: Your next healing effect deals damage instead. YOG_300e is consumed by HealingRules.Heal as a
            // one-shot conversion grant (the same snapshot/remove path as CATA_301e).
            Add(101493, "YOG_300", card =>
            {
                Require(card, "Shadowtouched Kvaldir", CardType.MINION, CardClass.PRIEST, Rarity.RARE, 1, 1, 3);
                if (!card.IsRace(Race.UNDEAD) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Your next healing effect deals damage instead.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_300");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("YOG_300e", EntityType.CONTROLLER) };
            });
            Add(101496, "YOG_300e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Twisted to the Core" || card.Text != "Your healing effects are dealing damage.")
                    throw new InvalidOperationException("Unexpected printed enchantment: YOG_300e");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.HEALING_DOES_DAMAGE, EffectOperator.ADD, 1))
                };
            });
        }

        // ================================================================ hooks

        // TTN_752 Hodir: invoked from FinishMinionPlay (via WildEffectHooks.MinigameMinionPlayed) after the played
        // minion's Battlecry. Skipping Hodir itself keeps its own Battlecry from consuming one of its three charges.
        internal static void OnMinionPlayed(Minion minion)
        {
            if (minion == null || minion.Card.Id == "TTN_752") return;
            var controller = minion.Controller;
            int stacks = controller[HodirStacks];
            if (stacks <= 0) return;
            controller[HodirStacks] = stacks - 1;
            Generic.AddEnchantmentBlock(minion.Game, Cards.FromId("TTN_752e1"), minion, minion);
        }

        // TTN_729 Melted Maker: invoked from ForgeRules.Forge after the forgeable card has become its forged
        // definition in hand. Each live Melted Maker gives its controller a copy of the forged card (in hand).
        internal static void OnCardForged(IPlayable forged)
        {
            if (forged == null) return;
            var controller = forged.Controller;
            if (controller == null || forged.Zone != controller.HandZone || forged.ToBeDestroyed) return;
            foreach (var maker in controller.BoardZone.Interactable
                .Where(m => m.Card.Id == "TTN_729" && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed).ToArray())
            {
                if (controller.HandZone.IsFull) break;
                Generic.Copy(controller, maker, forged, Zone.HAND);
            }
        }

        // ================================================================ card tasks

        // TTN_716 Flame Behemoth: two random Magnetic Mechs from the implemented TITANS collectible Magnetic pool;
        // each copy enters hand with TTN_716e (Costs (2) less).
        private static void FlameBehemoth(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.All.Where(card => card.Collectible && card.Implemented && card.Type == CardType.MINION
                && card.IsRace(Race.MECHANICAL) && (card.Modular || card[GameTag.MODULAR] != 0)
                && (card[(GameTag)2787] != 0) && (int)card.Set == Titans).ToArray();
            for (int i = 0; i < 2 && pool.Length > 0; i++)
            {
                var chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                if (pool.Length > 1) g.OnRandomHappened(true);
                var entity = Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddHandPhase(c, entity);
                if (entity.Zone == c.HandZone && !entity.ToBeDestroyed)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_716e"), (IPlayable)s, entity);
            }
        }

        // TTN_441 Shapeless Constellation: transform this minion into a plain copy of a uniformly random minion in hand,
        // then apply the official TTN_441e2 8/8 actor.
        private static void ShapelessConstellation(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion self) || self.Zone != c.BoardZone) return;
            var candidates = c.HandZone.OfType<Minion>().Where(m => m.Card.Type == CardType.MINION && !m.ToBeDestroyed).ToArray();
            if (candidates.Length == 0) return;
            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            int selfId = self.Id;
            Card wanted = pick.Card;
            new TransformCopyTask().Process(g, c, self, pick, stack);
            if (!g.IdEntityDic.TryGetValue(selfId, out var entity) || !(entity is Minion body)) return;
            if (body.Zone != c.BoardZone || !body.Card.IsSameCardAs(wanted) || body.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_441e2"), body, body);
        }

        // TTN_401 Astral Automaton: the newly summoned Automaton gains one TTN_401e per Automaton already summoned this
        // game, then registers itself in the controller's count.
        private static void AstralSelfSummoned(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion self)) return;
            int others = self.Controller[AstralSummons];
            for (int i = 0; i < others; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_401e"), self, self);
            self.Controller[AstralSummons] = others + 1;
        }

        // TTN_401 Astral Automaton: each existing friendly Automaton gains +1/+1 when another one is summoned.
        private static void AstralOtherSummoned(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is Minion self && self.Zone == self.Controller.BoardZone && !self.IsDead && !self.ToBeDestroyed)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_401e"), self, self);
        }

        // TTN_460 Mortal Eradication: total damage = Spell Damage-adjusted 5; each point is one random 1-damage packet
        // on a living enemy minion. After deaths resolve the hero is healed 2 per enemy minion killed.
        private static void MortalEradication(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int total = SpellDamageRules.Amount((IPlayable)s, 5);
            var initial = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed && m.Health > 0).ToArray();
            for (int i = 0; i < total; i++)
            {
                var alive = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed && m.Health > 0).ToArray();
                if (alive.Length == 0) break;
                var pick = alive.Length == 1 ? alive[0] : alive[g.Random.Next(alive.Length)];
                if (alive.Length > 1) g.OnRandomHappened(true);
                new DamageTask(1, EntityType.TARGET).Process(g, c, s, pick, stack);
            }
            g.DeathProcessingAndAuraUpdate();
            int killed = initial.Count(m => m.IsDead || m.ToBeDestroyed || m.Zone != c.Opponent.BoardZone);
            if (killed > 0)
                new HealTask(2 * killed, EntityType.HERO).Process(g, c, s, t, stack);
        }

        // TTN_077 Chill-o-matic: any character actually damaged by this minion is Frozen.
        private static void FreezeDamagedTarget(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ev = g.CurrentEventData;
            if (ev == null || ev.EventNumber <= 0 || !(ev.EventTarget is ICharacter victim)) return;
            g.Facts.Freeze(victim, s);
        }

        // YOG_507 Void Scripture: put the discovered spell into hand, then if its current Cost is payable with the
        // remaining Mana cast a fresh copy automatically, preferring a random legal enemy target (AutoPlayRules).
        private static void CastDiscoveredCopyIfAffordable(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            if (chosen.Zone == c.SetasideZone)
            {
                if (Generic.RemoveFromZone(c, chosen)) Generic.AddHandPhase(c, chosen);
            }
            if (chosen.Zone != c.HandZone || chosen.ToBeDestroyed || chosen.Card.Type != CardType.SPELL) return;
            if (chosen.Cost > c.RemainingMana) return;
            var copy = Entity.FromCard(c, chosen.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            AutoPlayRules.Play(copy, s, preferEnemies: true);
        }
    }
}
