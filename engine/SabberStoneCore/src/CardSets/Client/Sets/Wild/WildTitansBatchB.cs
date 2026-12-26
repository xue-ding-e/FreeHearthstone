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
    /// TITANS (set 1858) second collectible batch: draw/attack/summon/turn triggers, cost rules, hand/deck
    /// manipulation, random Overload generation, Discover recipes, a Summoned-When-Drawn token and the remaining
    /// non-Forge Yogg-Saron mini-set cards. Built on existing shared primitives; registered by <see cref="WildModules"/>
    /// and kept out of legacy random pools.
    /// </summary>
    internal static class WildTitansBatchB
    {
        internal const int Titans = 1858;

        // --------------------------------------------------------------- discover pools (declared recipes)

        /// <summary>TTN_925 Kaja'mite Creation: a spell from another class costing (3) or less.</summary>
        internal static readonly OfflinePoolFilter OtherClassSpellMax3 = new OfflinePoolFilter(scope: PoolScope.Standard,
            classMode: PoolClassMode.OtherClass, type: CardType.SPELL, maxCost: 3);

        [OfflinePool("TTN_925", 97640)]
        internal static PoolRequirement[] Pools925() => new[]
        {
            new PoolRequirement("other-class-spell-max-3", OtherClassSpellMax3, new[] { "ROGUE" })
        };

        /// <summary>YOG_410 Assembly Line: a Mechanical minion from another class.</summary>
        internal static readonly OfflinePoolFilter OtherClassMech = new OfflinePoolFilter(scope: PoolScope.Standard,
            classMode: PoolClassMode.OtherClass, type: CardType.MINION, race: Race.MECHANICAL);

        [OfflinePool("YOG_410", 101696)]
        internal static PoolRequirement[] Pools410() => new[]
        {
            new PoolRequirement("other-class-mech", OtherClassMech, new[] { "ROGUE" })
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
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

            void Target(Card card, params PlayReq[] reqs) =>
                card.SetPlayRequirements(reqs.ToDictionary(r => r, r => 0));

            void Buff(int dbf, string name, params IEffect[] effects) => Add(dbf, name, card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans)
                    throw new InvalidOperationException("Unexpected printed enchantment: " + name);
                card.Power = new Power { Enchant = new Enchant(effects) };
            });

            // ============================================================ HUNTER

            // [TTN_479] Flame Revenant — dbf 98143, 2-mana Neutral Common 2/3 Elemental.
            // After you summon an Elemental, give it +1/+1.
            Add(98143, "TTN_479", card =>
            {
                Require(card, "Flame Revenant", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 2, 2, 3);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]After you summon an\n Elemental, give it +1/+1.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_479");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = new SelfCondition(p => p.Card.IsRace(Race.ELEMENTAL)),
                        SingleTask = new AddEnchantmentTask("TTN_479e", EntityType.TARGET)
                    }
                };
            });
            Buff(104890, "TTN_479e", Effects.AttackHealth_N(1));

            // [TTN_080] Fable Stablehand — dbf 97051, 3-mana Hunter Common 3/3 with Rush.
            // Battlecry: If you control a minion with 4 or more Attack, gain +2/+2.
            Add(97051, "TTN_080", card =>
            {
                Require(card, "Fable Stablehand", CardType.MINION, CardClass.HUNTER, Rarity.COMMON, 3, 3, 3);
                if (card[GameTag.RUSH] != 1 || card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Rush</b>\n<b>Battlecry:</b> If you control\na minion with 4 or more\nAttack, gain +2/+2.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_080");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BoardZone.Interactable.Any(m => !m.IsDead && !m.ToBeDestroyed && m.AttackDamage >= 4))
                            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_080e1"), (IPlayable)s, (IPlayable)s);
                    })
                };
            });
            Buff(98305, "TTN_080e1", Effects.AttackHealth_N(2));

            // [TTN_078] Observer of Myths — dbf 97047, 2-mana Hunter Rare 1/4.
            // After you summon a minion with more Attack than this, give all friendly minions +1 Attack.
            Add(97047, "TTN_078", card =>
            {
                Require(card, "Observer of Myths", CardType.MINION, CardClass.HUNTER, Rarity.RARE, 2, 1, 4);
                if (card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]After you summon a\nminion with more Attack\nthan this, give all friendly\nminions +1 Attack.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_078");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Minion self) || !(t is Minion summoned) || summoned == self) return;
                            if (summoned.AttackDamage <= self.AttackDamage) return;
                            foreach (var ally in c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray())
                                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_078e"), (IPlayable)s, ally);
                        })
                    }
                };
            });
            Buff(97048, "TTN_078e", Effects.Attack_N(1));

            // [TTN_081] Awakening Tremors — dbf 97096, 1-mana Hunter Common spell.
            // Get three 4/1 Worms. They cost (1).
            Add(97096, "TTN_081", card =>
            {
                Require(card, "Awakening Tremors", CardType.SPELL, CardClass.HUNTER, Rarity.COMMON, 1, 0, 0);
                if (card.Text != "Get three 4/1 Worms. They cost (1).")
                    throw new InvalidOperationException("Unexpected printed card: TTN_081");
                card.Power = new Power { PowerTask = new AddCardTo("TTN_081t", EntityType.HAND, 3) };
            });
            // [TTN_081t] Bursting Jormungar — dbf 97097, 1-mana Hunter noncollectible 4/1 Beast Worm token.
            Add(97097, "TTN_081t", card =>
            {
                Require(card, "Bursting Jormungar", CardType.MINION, CardClass.HUNTER, Rarity.INVALID, 1, 4, 1, false);
                if (!card.IsRace(Race.BEAST) || card.Text != "")
                    throw new InvalidOperationException("Unexpected printed token: TTN_081t");
                card.Power = new Power();
            });

            // [TTN_083] Son of Hodir — dbf 97099, 8-mana Neutral Epic 8/8.
            // Battlecry: Shuffle four 8/8 Giants into your deck that are summoned when drawn (Frost Tyrant).
            Add(97099, "TTN_083", card =>
            {
                Require(card, "Son of Hodir", CardType.MINION, CardClass.NEUTRAL, Rarity.EPIC, 8, 8, 8);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Shuffle four\n8/8 Giants into your deck that are summoned when drawn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_083");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 4; i++)
                            c.DeckZone.AddGenerated(Cards.FromId("TTN_083t"), s, shuffle: true);
                    })
                };
            });
            // [TTN_083t] Frost Tyrant — dbf 97529, 8-mana Neutral noncollectible 8/8 with Summoned When Drawn.
            Add(97529, "TTN_083t", card =>
            {
                Require(card, "Frost Tyrant", CardType.MINION, CardClass.NEUTRAL, Rarity.INVALID, 8, 8, 8, false);
                if (card[GameTag.CASTSWHENDRAWN] != 1 || card[(GameTag)3128] != 0 && card[(GameTag)3128] != 1
                    || card[(GameTag)3128] == 0 && card.RefTags == null)
                    throw new InvalidOperationException("Unexpected printed token: TTN_083t");
                // The pinned row carries 3128 in its referenced tags; the draw pipeline reads the tag directly.
                card.Tags[(GameTag)3128] = 1;
                card.Power = new Power
                {
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion body)) return;
                        if (body.Zone != c.HandZone)
                        {
                            c.SetasideZone.Remove(body);
                            Generic.SummonBlock(g, body, c.BoardZone.SlotCount, s);
                        }
                        Generic.Draw(c);
                    })
                };
            });

            // ============================================================ MAGE

            // [TTN_095] Aqua Archivist — dbf 102040, 2-mana Mage Common 2/2 Elemental.
            // Battlecry: The next Elemental you play costs (2) less.
            Add(102040, "TTN_095", card =>
            {
                Require(card, "Aqua Archivist", CardType.MINION, CardClass.MAGE, Rarity.COMMON, 2, 2, 2);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Battlecry:</b> The next\n Elemental you play\ncosts (2) less.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_095");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        CostRules.AddNextCardRule(c, race: Race.ELEMENTAL, reduction: 2))
                };
            });

            // ============================================================ WARRIOR

            // [TTN_468] Steam Guardian — dbf 97687, 3-mana Warrior Common 3/3 Elemental.
            // Battlecry: Draw a spell. Reduce the Cost of a random Fire spell in your hand by (1).
            Add(97687, "TTN_468", card =>
            {
                Require(card, "Steam Guardian", CardType.MINION, CardClass.WARRIOR, Rarity.COMMON, 3, 3, 3);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Draw a spell. Reduce the Cost of a random Fire spell in your hand by (1).")
                    throw new InvalidOperationException("Unexpected printed card: TTN_468");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        new EffectContext(g, c.Id, s.Id, stack: stack).DrawWhere(p => p.Card.Type == CardType.SPELL);
                        var fires = c.HandZone.Where(h => h.Card.Type == CardType.SPELL
                            && h.Card[GameTag.SPELL_SCHOOL] == 2).ToArray();
                        if (fires.Length == 0) return;
                        var pick = fires.Length == 1 ? fires[0] : fires[g.Random.Next(fires.Length)];
                        if (fires.Length > 1) g.OnRandomHappened(true);
                        if (pick is Playable playable)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_468e"), (IPlayable)s, playable);
                    })
                };
            });
            Buff(105240, "TTN_468e", Effects.ReduceCost(1));

            // [TTN_469] Stoneskin Armorer — dbf 97697, 2-mana Warrior Rare 2/2.
            // Battlecry: If your Armor changed this turn, draw 2 cards.
            Add(97697, "TTN_469", card =>
            {
                Require(card, "Stoneskin Armorer", CardType.MINION, CardClass.WARRIOR, Rarity.RARE, 2, 2, 2);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> If your Armor changed this turn,\ndraw 2 cards.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_469");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (ArmorChangedThisTurn(c)) new DrawTask(2).Process(g, c, s, t, stack);
                    })
                };
            });

            // [TTN_470] Trial by Fire — dbf 97700, 7-mana Warrior Epic Fire spell.
            // Summon five 1/1 Val'kyr with Rush. When one dies, give the others +1/+1.
            Add(97700, "TTN_470", card =>
            {
                Require(card, "Trial by Fire", CardType.SPELL, CardClass.WARRIOR, Rarity.EPIC, 7, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 2
                    || card.Text != "[x]Summon five 1/1\nVal'kyr with <b>Rush</b>.\nWhen one dies, give\nthe others +1/+1.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_470");
                card.Power = new Power { PowerTask = new SummonTask("TTN_470t", 5) };
            });
            // [TTN_470t] Val'kyr Champion — dbf 97069, 1-mana Warrior noncollectible 1/1 Undead with Rush.
            // Deathrattle: Give your other Val'kyr Champions +1/+1 (official TTN_470e Burning Loyalty).
            Add(97069, "TTN_470t", card =>
            {
                Require(card, "Val'kyr Champion", CardType.MINION, CardClass.WARRIOR, Rarity.INVALID, 1, 1, 1, false);
                if (!card.IsRace(Race.UNDEAD) || card[GameTag.RUSH] != 1 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Rush</b>\n<b>Deathrattle:</b> Give your other\nVal'kyr Champions +1/+1.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_470t");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion self)) return;
                        foreach (var other in c.BoardZone.Interactable
                            .Where(m => m != self && m.Card.AssetId == 97069 && !m.IsDead && !m.ToBeDestroyed).ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_470e"), (IPlayable)s, other);
                    })
                };
            });
            Buff(102007, "TTN_470e", Effects.AttackHealth_N(1));

            // ============================================================ SHAMAN

            // [TTN_833] Disciple of Golganneth — dbf 97473, 2-mana Shaman Common 2/3.
            // At the end of your turn, reduce the Cost of a random Overload card in your hand by (1).
            Add(97473, "TTN_833", card =>
            {
                Require(card, "Disciple of Golganneth", CardType.MINION, CardClass.SHAMAN, Rarity.COMMON, 2, 2, 3);
                if (card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]At the end of your turn,\nreduce the Cost of a\nrandom <b>Overload</b> card\nin your hand by (1).")
                    throw new InvalidOperationException("Unexpected printed card: TTN_833");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var overloads = c.HandZone.Where(h => h.Card.HasOverload || h.Card.Overload > 0
                                || h.Card[GameTag.OVERLOAD] != 0).ToArray();
                            if (overloads.Length == 0) return;
                            var pick = overloads.Length == 1 ? overloads[0] : overloads[g.Random.Next(overloads.Length)];
                            if (overloads.Length > 1) g.OnRandomHappened(true);
                            if (pick is Playable playable)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_833e"), (IPlayable)s, playable);
                        })
                    }
                };
            });
            Buff(97480, "TTN_833e", Effects.ReduceCost(1));

            // [TTN_835] Thorim, Stormlord — dbf 97474, 3-mana Shaman Legendary 3/4.
            // Battlecry: Unlock your Overloaded Mana Crystals. Draw that many cards.
            Add(97474, "TTN_835", card =>
            {
                Require(card, "Thorim, Stormlord", CardType.MINION, CardClass.SHAMAN, Rarity.LEGENDARY, 3, 3, 4);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Battlecry:</b> Unlock your\n<b>Overloaded</b> Mana Crystals.\nDraw that many cards.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_835");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int locked = c.OverloadLocked;
                        if (locked <= 0) return;
                        c[GameTag.OVERLOAD_LOCKED] = 0;
                        new DrawTask(locked).Process(g, c, s, t, stack);
                    })
                };
            });

            // [YOG_524] Shock Hopper — dbf 101100, 1-mana Shaman Common 1/2 Beast.
            // Battlecry: Get a random Overload card.
            Add(101100, "YOG_524", card =>
            {
                Require(card, "Shock Hopper", CardType.MINION, CardClass.SHAMAN, Rarity.COMMON, 1, 1, 2);
                if (!card.IsRace(Race.BEAST) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Battlecry:</b> Get a random\n<b>Overload</b> card.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_524");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All
                            .Where(poolCard => poolCard.HasOverload || poolCard.Overload > 0 || poolCard[GameTag.OVERLOAD] != 0)
                            .ToArray();
                        if (pool.Length == 0) return;
                        var chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                        if (pool.Length > 1) g.OnRandomHappened(true);
                        var entity = Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.AddHandPhase(c, entity);
                    })
                };
            });

            // ============================================================ NEUTRAL

            // [TTN_711] Saronite Tol'vir — dbf 97571, 4-mana Neutral Common 3/5 with Taunt.
            // Whenever this is attacked, draw a card.
            Add(97571, "TTN_711", card =>
            {
                Require(card, "Saronite Tol'vir", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 4, 3, 5);
                if (card[GameTag.TAUNT] != 1 || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]<b>Taunt</b>\nWhenever this is attacked,\ndraw a card.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_711");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF_AS_TARGET,
                        SingleTask = new DrawTask(1)
                    }
                };
            });

            // [TTN_715] Time-Lost Protodrake — dbf 97575, 4-mana Neutral Common 4/5 Dragon with Taunt.
            // When you draw this, add a random Dragon to your hand.
            Add(97575, "TTN_715", card =>
            {
                Require(card, "Time-Lost Protodrake", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 4, 4, 5);
                if (!card.IsRace(Race.DRAGON) || card[GameTag.TAUNT] != 1
                    || card.Text != "[x]<b>Taunt</b>\nWhen you draw this,\nadd a random Dragon\nto your hand.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_715");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            IPlayable drawn = t as IPlayable ?? s as IPlayable;
                            if (drawn == null || drawn.Card.Id != "TTN_715" || drawn.Zone != c.HandZone) return;
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, drawn, c).All
                                .Where(poolCard => poolCard.Collectible && poolCard.IsRace(Race.DRAGON)).ToArray();
                            if (pool.Length == 0) return;
                            var chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                            if (pool.Length > 1) g.OnRandomHappened(true);
                            var entity = Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = drawn.Id });
                            Generic.AddHandPhase(c, entity);
                        })
                    }
                };
            });

            // [TTN_723] Tram Operator — dbf 97682, 5-mana Neutral Common 4/4 Mechanical.
            // Battlecry: Draw a Mech. The next Mech you play costs (2) less.
            Add(97682, "TTN_723", card =>
            {
                Require(card, "Tram Operator", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 5, 4, 4);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Draw a Mech. The next Mech you play costs (2) less.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_723");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        new EffectContext(g, c.Id, s.Id, stack: stack).DrawWhere(p => p.Card.IsRace(Race.MECHANICAL));
                        CostRules.AddNextCardRule(c, race: Race.MECHANICAL, reduction: 2);
                    })
                };
            });

            // [TTN_731] Careless Mechanist — dbf 98019, 3-mana Neutral Common 4/5.
            // After you draw your second card in a turn, destroy this.
            Add(98019, "TTN_731", card =>
            {
                Require(card, "Careless Mechanist", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 4, 5);
                if (card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "After you draw your second card in a turn, destroy this.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_731");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (c.NumCardsDrawnThisTurn != 2) return;
                            if (s is Minion self && self.Zone == c.BoardZone && !self.IsDead && !self.ToBeDestroyed)
                                new DestroyTask(EntityType.SOURCE).Process(g, c, s, t, stack);
                        })
                    }
                };
            });

            // [TTN_859] Fate Splitter — dbf 98104, 3-mana Neutral Epic 3/3.
            // Deathrattle: Get a copy of the last card your opponent played.
            Add(98104, "TTN_859", card =>
            {
                Require(card, "Fate Splitter", CardType.MINION, CardClass.NEUTRAL, Rarity.EPIC, 3, 3, 3);
                if (card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "<b>Deathrattle:</b> Get a copy\nof the last card your opponent played.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_859");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var last = c.Opponent.PlayHistory.LastOrDefault(e => e.SourceController == c.Opponent.PlayerId);
                        if (last.SourceCard == null) return;
                        Generic.AddHandPhase(c, Entity.FromCard(c, last.SourceCard,
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                    })
                };
            });

            // [TTN_925] Kaja'mite Creation — dbf 97640, 2-mana Rogue Rare 3/2.
            // Battlecry: Discover a spell from another class that costs (3) or less.
            Add(97640, "TTN_925", card =>
            {
                Require(card, "Kaja'mite Creation", CardType.MINION, CardClass.ROGUE, Rarity.RARE, 2, 3, 2);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1
                    || card.Text != "<b>Battlecry:</b> <b>Discover</b> a spell from another class that costs (3) or less.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_925");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TTN_925/v1",
                        new DiscoverThenContinueTask(OtherClassSpellMax3, recipeDbfId: 97640),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables.SingleOrDefault();
                            if (chosen != null && Generic.RemoveFromZone(c, chosen))
                                Generic.AddHandPhase(c, chosen);
                        }))
                };
            });

            // [YOG_410] Assembly Line — dbf 101696, 1-mana Rogue Rare spell.
            // Discover a Mech from another class.
            Add(101696, "YOG_410", card =>
            {
                Require(card, "Assembly Line", CardType.SPELL, CardClass.ROGUE, Rarity.RARE, 1, 0, 0);
                if (card[GameTag.DISCOVER] != 1 || card.Text != "<b>Discover</b> a Mech from another class.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_410");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/YOG_410/v1",
                        new DiscoverThenContinueTask(OtherClassMech, recipeDbfId: 101696),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables.SingleOrDefault();
                            if (chosen != null && Generic.RemoveFromZone(c, chosen))
                                Generic.AddHandPhase(c, chosen);
                        }))
                };
            });

            // [YOG_501] Battleworn Faceless — dbf 100874, 2-mana Warrior Rare 2/2.
            // Battlecry: Transform into a copy of a damaged minion.
            Add(100874, "YOG_501", card =>
            {
                Require(card, "Battleworn Faceless", CardType.MINION, CardClass.WARRIOR, Rarity.RARE, 2, 2, 2);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Transform into a\ncopy of a damaged minion.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_501");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_DAMAGED_TARGET);
                card.Power = new Power { PowerTask = new TransformCopyTask() };
            });

            // [YOG_506] Twisted Frostwing — dbf 100992, 4-mana Hunter Rare 3/3 Beast with Rush.
            // Deathrattle: Summon a Chimaera with stats equal to this minion's Attack.
            Add(100992, "YOG_506", card =>
            {
                Require(card, "Twisted Frostwing", CardType.MINION, CardClass.HUNTER, Rarity.RARE, 4, 3, 3);
                if (!card.IsRace(Race.BEAST) || card[GameTag.RUSH] != 1 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Rush</b>\n<b>Deathrattle:</b> Summon a\nChimaera with stats equal to\nthis minion's Attack.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_506");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion source) || c.BoardZone.IsFull) return;
                        int size = source.AttackDamage;
                        var token = (Minion)Entity.FromCard(c, Cards.FromId("YOG_506t"));
                        token.AttackDamage = size;
                        token.BaseHealth = size;
                        Generic.SummonBlock(g, token, EffectContext.DeathrattlePosition(c, s), s);
                        if (token.Health <= 0) token.ToBeDestroyed = true;
                    })
                };
            });
            // [YOG_506t] Chimaera Matriarch — dbf 100994, 1-mana Hunter noncollectible 1/1 Beast token.
            Add(100994, "YOG_506t", card =>
            {
                Require(card, "Chimaera Matriarch", CardType.MINION, CardClass.HUNTER, Rarity.INVALID, 1, 1, 1, false);
                if (!card.IsRace(Race.BEAST) || card.Text != "")
                    throw new InvalidOperationException("Unexpected printed token: YOG_506t");
                card.Power = new Power();
            });

            // ============================================================ PALADIN

            // [YOG_509] Keeper's Strength — dbf 101006, 4-mana Paladin Rare Holy spell.
            // Give a friendly minion +2/+2. Deal its Attack damage to all other minions.
            Add(101006, "YOG_509", card =>
            {
                Require(card, "Keeper's Strength", CardType.SPELL, CardClass.PALADIN, Rarity.RARE, 4, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 5
                    || card.Text != "Give a friendly minion +2/+2. Deal\nits Attack damage to\nall other minions.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_509");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
                card.Power = new Power { PowerTask = new CustomTask(KeepersStrength) };
            });
            Buff(101007, "YOG_509e", Effects.AttackHealth_N(2));

            // [YOG_510] Alarmed Securitybot — dbf 101009, 4-mana Paladin Rare 4/3 Mechanical.
            // Deathrattle: Draw another minion. Set its Attack, Health, and Cost to 5.
            Add(101009, "YOG_510", card =>
            {
                Require(card, "Alarmed Securitybot", CardType.MINION, CardClass.PALADIN, Rarity.RARE, 4, 4, 3);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Deathrattle:</b> Draw another\nminion. Set its Attack,\nHealth, and Cost to 5.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_510");
                card.Power = new Power { DeathrattleTask = new CustomTask(AlarmedSecuritybot) };
            });
            // [YOG_510e] Ordered — dbf 101010, Attack and Health set to 5.
            Buff(101010, "YOG_510e", Effects.SetAttack(5), Effects.SetMaxHealth(5));
            // [YOG_510e2] Enforced — dbf 101011, Costs (5).
            Buff(101011, "YOG_510e2", Effects.SetCost(5));

            // ============================================================ DEATH KNIGHT

            // [YOG_513] Sinister Soulcage — dbf 101016, 4-mana Death Knight Rare Shadow spell.
            // Give a friendly Undead +2/+2. Spend 5 Corpses to summon a copy of it.
            Add(101016, "YOG_513", card =>
            {
                Require(card, "Sinister Soulcage", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.RARE, 4, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6
                    || card.Text != "[x]Give a friendly Undead\n+2/+2. Spend 5 <b>Corpses</b>\nto summon a copy of it.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_513");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.UNDEAD }
                });
                card.Power = new Power { PowerTask = new CustomTask(SinisterSoulcage) };
            });
            Buff(101017, "YOG_513e", Effects.AttackHealth_N(2));

            // ============================================================ MAGE (YOG)

            // [YOG_519] Tainted Remnant — dbf 101076, 5-mana Mage Common 7/4 Elemental.
            // Battlecry: If you played an Elemental last turn, deal 7 damage randomly split between all enemies.
            Add(101076, "YOG_519", card =>
            {
                Require(card, "Tainted Remnant", CardType.MINION, CardClass.MAGE, Rarity.COMMON, 5, 7, 4);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Battlecry:</b> If you played an\nElemental last turn, deal\n7 damage randomly split\nbetween all enemies.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_519");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.NumElementalsPlayedLastTurn <= 0) return;
                        ComplexTask.Repeat(ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), 7)
                            .Process(g, c, s, t, stack);
                    })
                };
            });
        }

        // ================================================================ helpers

        // "If your Armor changed this turn": any positive own Armor gain recorded this turn, or any damage this
        // turn that was absorbed by the controller's hero Armor.
        private static bool ArmorChangedThisTurn(Controller controller)
        {
            var history = controller.Game.HistoryFacts.Query;
            if (history.ArmorGains(history.ThisTurn).Any(f => f.ControllerId == controller.Id)) return true;
            return history.Damage(history.ThisTurn).Any(f => f.VictimType == CardType.HERO
                && f.VictimControllerId == controller.Id && f.ArmorDamage > 0);
        }

        // YOG_509 Keeper's Strength: +2/+2 to the friendly target, then its (new) Attack as damage to every other
        // minion on both boards.
        private static void KeepersStrength(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion target) || target.Zone != c.BoardZone || target.IsDead || target.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("YOG_509e"), (IPlayable)s, target);
            g.AuraUpdate();
            int attack = target.AttackDamage;
            if (attack <= 0) return;
            var others = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll())
                .Where(m => m != target && !m.IsDead && !m.ToBeDestroyed).Cast<IPlayable>().ToList();
            if (others.Count > 0)
                new DamageTask(attack, EntityType.STACK).Process(g, c, s, null, new TaskStack { Playables = others });
        }

        // YOG_510 Alarmed Securitybot: draw a minion, then the official Ordered (+5/5 set) and Enforced (Cost 5)
        // actors fix its Attack, Health and Cost to 5 while it sits in hand.
        private static void AlarmedSecuritybot(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var drawn = ctx.DrawWhere(p => p is Minion);
            if (drawn == null || drawn.Zone != c.HandZone) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("YOG_510e"), (IPlayable)s, drawn);
            Generic.AddEnchantmentBlock(g, Cards.FromId("YOG_510e2"), (IPlayable)s, drawn);
        }

        // YOG_513 Sinister Soulcage: +2/+2 to the friendly Undead target; with room on the board and 5 available
        // Corpses, spend 5 and summon a full board-state copy (including the buff).
        private static void SinisterSoulcage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion target) || target.Zone != c.BoardZone || target.IsDead || target.ToBeDestroyed
                || !target.Card.IsRace(Race.UNDEAD)) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("YOG_513e"), (IPlayable)s, target);
            if (c.BoardZone.IsFull) return;
            if (CorpseRules.TrySpend(c, 5, s))
                Generic.Copy(c, s, target, Zone.PLAY, preserveBoardMinionState: true);
        }
    }
}
