using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// United in Stormwind (set 1578) batch: Battlecry / Deathrattle / spell / trigger / aura cards built on the
    /// shared engine primitives. Every registered card asserts the pinned facts row (ID, DBF, name, body, class)
    /// before attaching its script, and is kept out of the legacy generated random pools. Each card has a runtime
    /// proof in StormwindBatchProof (tests/engine-proof/StormwindBatchProof.cs).
    /// </summary>
    internal static class WildStormwindBatch
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            WildStormwindCompletion.Apply(register);

            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            // ============================================================ NEUTRAL

            // SW_006 Stubborn Suspect — 4-mana 3/3 Neutral: Deathrattle: Summon a random 3-Cost minion.
            // Uses the shared summon-random-minion recipe (random minion of cost 3 from the match summon pool,
            // excluding the source), the same shape as Diseased Vulture.
            Add(63712, "SW_006", card =>
            {
                if (card.Name != "Stubborn Suspect" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_006");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.SummonRandomMinion(GameTag.COST, 3)
                };
            });

            // SW_305 First Blade of Wrynn — 4-mana 3/5 Paladin Epic with Divine Shield (printed tag):
            // Battlecry: Gain Rush if this has at least 4 Attack. The check reads the minion's current Attack when
            // the Battlecry resolves, so a hand/board buff that raises the printed 3 Attack to 4+ turns Rush on.
            Add(64007, "SW_305", card =>
            {
                if (card.Name != "First Blade of Wrynn" || card.Type != CardType.MINION || card.Class != CardClass.PALADIN ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 5 || (int)card.Set != 1578 ||
                    card[GameTag.DIVINE_SHIELD] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_305");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p is Minion m && m.AttackDamage >= 4),
                        new SetGameTagTask(GameTag.RUSH, 1, EntityType.SOURCE))
                };
            });

            // SW_307 Traveling Merchant — 3-mana 2/3 Neutral with Tradeable (printed tag):
            // Battlecry: Gain +1/+1 for each other friendly minion you control. Each other friendly minion adds one
            // official SW_307e +1/+1 enchantment; the merchant itself is on the battlefield by then and excluded.
            Add(64010, "SW_307", card =>
            {
                if (card.Name != "Traveling Merchant" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_307");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int others = c.BoardZone.CountInteractable(m => m != s);
                        for (int i = 0; i < others; i++)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_307e"), (IPlayable)s, (IPlayable)s);
                    })
                };
            });
            Add(65484, "SW_307e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Booming Business")
                    throw new InvalidOperationException("Unexpected enchantment: SW_307e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // SW_400 Entrapped Sorceress — 3-mana 3/4 Neutral Rare:
            // Battlecry: If you control a Quest, Discover a spell. The shared Quest check recognizes both classic
            // quests and installed Questline stages; Discover uses the ordinary class-and-neutral spell pool.
            Add(63821, "SW_400", card =>
            {
                if (card.Name != "Entrapped Sorceress" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_400");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => QuestRules.ControlsQuest(p.Controller)),
                        new DiscoverTask(CardType.SPELL))
                };
            });

            // SW_054 Stormwind Guard — 5-mana 4/5 Neutral with Taunt (printed tag):
            // Battlecry: Give adjacent minions +1/+1. IncludeAdjacentTask resolves the neighbours to the left and
            // right of the guard after it entered play, skipping Untouchable minions.
            Add(64702, "SW_054", card =>
            {
                if (card.Name != "Stormwind Guard" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 5 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1578 ||
                    card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_054");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var neighbours = new TaskStack();
                        new IncludeAdjacentTask(EntityType.SOURCE).Process(g, c, s, t, neighbours);
                        new AddEnchantmentTask("SW_054e", EntityType.STACK).Process(g, c, s, t, neighbours);
                    })
                };
            });
            Add(64735, "SW_054e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "For the Alliance!")
                    throw new InvalidOperationException("Unexpected enchantment: SW_054e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // SW_056 Spice Bread Baker — 4-mana 3/2 Neutral: Battlecry: Restore Health to your hero equal to your
            // hand size. The Baker has already left the hand when its Battlecry resolves, so only the remaining hand
            // cards count; the heal goes through the normal HealTask pipeline (capped at missing Health).
            Add(64704, "SW_056", card =>
            {
                if (card.Name != "Spice Bread Baker" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_056");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int hand = c.HandZone.Count;
                        if (hand > 0)
                            new HealTask(hand, EntityType.HERO).Process(g, c, s, t, stack);
                    })
                };
            });

            // SW_070 Mailbox Dancer — 2-mana 3/2 Neutral: Battlecry: Add a Coin to your hand.
            // Deathrattle: Give your opponent one. Both use the ordinary The Coin token and hand delivery.
            Add(64718, "SW_070", card =>
            {
                if (card.Name != "Mailbox Dancer" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 3 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_070");
                card.Power = new Power
                {
                    PowerTask = new AddCardTo("GAME_005", EntityType.HAND),
                    DeathrattleTask = new AddCardTo("GAME_005", EntityType.OP_HAND)
                };
            });

            // SW_071 Lion's Guard — 5-mana 4/6 Neutral: Battlecry: If you have 15 or less Health, gain +2/+4 and
            // Taunt. One official SW_071e enchantment carries both stat gains and Taunt; the condition is evaluated
            // against current Health when the Battlecry resolves.
            Add(64719, "SW_071", card =>
            {
                if (card.Name != "Lion's Guard" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 5 || card.ATK != 4 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_071");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.Hero.Health <= 15),
                        new AddEnchantmentTask("SW_071e", EntityType.SOURCE))
                };
            });
            Add(64771, "SW_071e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Defend the King!")
                    throw new InvalidOperationException("Unexpected enchantment: SW_071e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(4), Effects.TauntEff)
                };
            });

            // SW_072 Rustrot Viper — 3-mana 3/4 Neutral with Tradeable (printed tag):
            // Battlecry: Destroy your opponent's weapon. No enemy weapon is a clean no-op; the controller's own
            // weapon is never touched because only OP_WEAPON is included.
            Add(64720, "SW_072", card =>
            {
                if (card.Name != "Rustrot Viper" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_072");
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.OP_WEAPON) };
            });

            // SW_076 City Architect — 6-mana 4/4 Neutral: Battlecry: Summon two 0/5 Castle Walls with Taunt.
            // SW_076t is the printed 2-cost 0/5 Castle Wall token; SummonTask stops cleanly when the board fills.
            Add(64724, "SW_076", card =>
            {
                if (card.Name != "City Architect" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 6 || card.ATK != 4 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_076");
                card.Power = new Power { PowerTask = new SummonTask("SW_076t", 2) };
            });
            Add(65549, "SW_076t", card =>
            {
                if (card.Name != "Castle Wall" || card.Type != CardType.MINION || card.Cost != 2 || card.ATK != 0 ||
                    card.Health != 5 || card[GameTag.TAUNT] != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_076t");
            });

            // SW_061 Guild Trader — 4-mana 3/4 Neutral with Tradeable: Spell Damage +2.
            // Engine spell damage reads GameTag.SPELLPOWER on the minion; the pinned facts row carries the stale
            // value 1 while the official printed text (and every other Spell Damage +2 minion in the same facts set,
            // e.g. DRG_102 / GIL_121 / BOT_604 / OG_082) is +2. Correct the numeric tag to the printed amount so the
            // card actually grants Spell Damage +2.
            Add(64709, "SW_061", card =>
            {
                if (card.Name != "Guild Trader" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.TRADEABLE] != 1 || card.Text != "<b>Tradeable</b>\n<b>Spell Damage +2</b>" ||
                    card[GameTag.SPELLPOWER] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_061");
                // SetPrintedSpellPower updates both the printed tag and Card.SpellPower, so entities and the
                // controller's spell-damage total read +2 (and silencing the minion removes the whole bonus).
                card.SetPrintedSpellPower(2);
            });

            // SW_063 Battleground Battlemaster — 6-mana 5/5 Neutral: Adjacent minions have Windfury.
            // AdjacentAura attaches the printed SW_063e "Ready for Battle!" Windfury enchantment to the immediate
            // neighbours only, follows the Battlemaster while it stays in play and drops off when it leaves.
            Add(64711, "SW_063", card =>
            {
                if (card.Name != "Battleground Battlemaster" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 6 || card.ATK != 5 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_063");
                card.Power = new Power { Aura = new AdjacentAura("SW_063e") };
            });
            Add(64742, "SW_063e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Ready for Battle!")
                    throw new InvalidOperationException("Unexpected enchantment: SW_063e");
                card.Power = new Power { Enchant = new Enchant(Effects.Windfury) };
            });

            // SW_084 Bloodbound Imp — 2-mana 2/5 Warlock Demon: Whenever this attacks, deal 2 damage to your hero.
            // "Whenever this attacks" is the ATTACK trigger on the attacker itself (fires when the attack is
            // declared, even if the demon dies in the exchange); the hero damage is fixed (not Spell Damage).
            Add(64893, "SW_084", card =>
            {
                if (card.Name != "Bloodbound Imp" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_084");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new DamageTask(2, EntityType.HERO)
                    }
                };
            });

            // SW_431 Park Panther — 4-mana 4/4 Druid Beast with Rush (printed tag):
            // Whenever this attacks, give your hero +3 Attack this turn. The ATTACK trigger attaches the printed
            // SW_431e one-turn hero enchantment (+3 Attack), which expires at the end of the turn.
            Add(64337, "SW_431", card =>
            {
                if (card.Name != "Park Panther" || card.Type != CardType.MINION || card.Class != CardClass.DRUID ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.RUSH] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_431");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddEnchantmentTask("SW_431e", EntityType.HERO)
                    }
                };
            });
            Add(65505, "SW_431e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Rawr!" || card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected enchantment: SW_431e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } };
            });

            // SW_107 Fire Sale — 4-mana Mage Common spell with Tradeable: Deal $3 damage to all minions.
            // Spell Damage applies to the spell's damage via the shared DamageTask(spellDmg: true) pipeline.
            Add(64423, "SW_107", card =>
            {
                if (card.Name != "Fire Sale" || card.Type != CardType.SPELL || card.Class != CardClass.MAGE ||
                    card.Cost != 4 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_107");
                card.Power = new Power { PowerTask = new DamageTask(3, EntityType.ALLMINIONS, spellDmg: true) };
            });

            // SW_446? none. SW_462 Hot Streak is handled later.

            // ============================================================ DRUID

            // SW_422 Sow the Soil — 1-mana Druid Common Choose One spell. The parent offers SW_422a New Growth
            // (Summon a 2/2 Treant) and SW_422b Fertilizer (Give your minions +1 Attack); ChooseOneOptions resolves
            // SW_422 -> SW_422a / SW_422b by the default id rule. Option cards carry the effect scripts.
            Add(64236, "SW_422", card =>
            {
                if (card.Name != "Sow the Soil" || card.Type != CardType.SPELL || card.Class != CardClass.DRUID ||
                    card.Cost != 1 || (int)card.Set != 1578 || !card.ChooseOne || card[GameTag.CHOOSE_ONE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_422");
            });
            Add(65545, "SW_422a", card =>
            {
                if (card.Name != "New Growth" || card.Type != CardType.SPELL || card.Cost != 1 || card.Collectible ||
                    card.Text != "Summon a 2/2 Treant.")
                    throw new InvalidOperationException("Unexpected option card: SW_422a");
                card.Power = new Power { PowerTask = new SummonTask("SW_422t", 1) };
            });
            Add(65546, "SW_422b", card =>
            {
                if (card.Name != "Fertilizer" || card.Type != CardType.SPELL || card.Cost != 1 || card.Collectible ||
                    card.Text != "Give your minions\n+1 Attack.")
                    throw new InvalidOperationException("Unexpected option card: SW_422b");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_422e", EntityType.MINIONS) };
            });
            Add(64237, "SW_422e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Replanted")
                    throw new InvalidOperationException("Unexpected enchantment: SW_422e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });
            Add(68188, "SW_422t", card =>
            {
                if (card.Name != "Treant" || card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 2 ||
                    card.Health != 2 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_422t");
            });

            // SW_429 Best in Shell — 6-mana Druid Common spell with Tradeable: Summon two 2/7 Turtles with Taunt.
            // SW_429t Goldshell Turtle is the printed 4-cost 2/7 Taunt token.
            Add(64292, "SW_429", card =>
            {
                if (card.Name != "Best in Shell" || card.Type != CardType.SPELL || card.Class != CardClass.DRUID ||
                    card.Cost != 6 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_429");
                card.Power = new Power { PowerTask = new SummonTask("SW_429t", 2) };
            });
            // SW_429t Goldshell Turtle 4-cost 2/7 Taunt is already the printed token owned by the CORE_SW_429 module.

            // SW_432 Kodo Mount — 4-mana Druid Rare spell: Give a minion +4/+2 and Rush. When it dies, summon a
            // Kodo. SW_432e is the official "On a Kodo" enchantment: +4/+2, Rush and the Deathrattle that summons
            // the printed SW_432t Guff's Kodo (4/2 Rush). The enchantment Deathrattle runs when the host dies.
            Add(64346, "SW_432", card =>
            {
                if (card.Name != "Kodo Mount" || card.Type != CardType.SPELL || card.Class != CardClass.DRUID ||
                    card.Cost != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_432");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_432e", EntityType.TARGET) };
            });
            Add(64345, "SW_432e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "On a Kodo")
                    throw new InvalidOperationException("Unexpected enchantment: SW_432e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(2), Effects.Rush),
                    DeathrattleTask = new SummonTask("SW_432t", SummonSide.DEATHRATTLE)
                };
            });
            Add(64347, "SW_432t", card =>
            {
                if (card.Name != "Guff's Kodo" || card.Type != CardType.MINION || card.Cost != 3 || card.ATK != 4 ||
                    card.Health != 2 || card[GameTag.RUSH] != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_432t");
            });

            // SW_437 Composting — 2-mana Druid Epic spell: Give your minions "Deathrattle: Draw a card."
            // SW_437e carries the DeathrattleTask; AddEnchantmentTask(MINIONS) attaches it to each friendly minion
            // on the battlefield when the spell resolves. Minions summoned later are not affected.
            Add(64385, "SW_437", card =>
            {
                if (card.Name != "Composting" || card.Type != CardType.SPELL || card.Class != CardClass.DRUID ||
                    card.Cost != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_437");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_437e", EntityType.MINIONS) };
            });
            Add(65544, "SW_437e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Fertilizer")
                    throw new InvalidOperationException("Unexpected enchantment: SW_437e");
                card.Power = new Power { DeathrattleTask = new DrawTask(1) };
            });

            // SW_316 Noble Mount — 2-mana Paladin Rare spell: Give a minion +1/+1 and Divine Shield. When it dies,
            // summon a Warhorse. SW_316e is the official "On a Horse" enchantment (stats, Divine Shield and the
            // Deathrattle that summons the printed SW_316t Cariel's Warhorse 1/1 Divine Shield token).
            Add(64525, "SW_316", card =>
            {
                if (card.Name != "Noble Mount" || card.Type != CardType.SPELL || card.Class != CardClass.PALADIN ||
                    card.Cost != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_316");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_316e", EntityType.TARGET) };
            });
            Add(64526, "SW_316e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "On a Horse")
                    throw new InvalidOperationException("Unexpected enchantment: SW_316e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1),
                        new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)),
                    DeathrattleTask = new SummonTask("SW_316t", SummonSide.DEATHRATTLE)
                };
            });
            Add(64370, "SW_316t", card =>
            {
                if (card.Name != "Cariel's Warhorse" || card.Type != CardType.MINION || card.ATK != 1 || card.Health != 1 ||
                    card[GameTag.DIVINE_SHIELD] != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_316t");
            });

            // SW_443 Elekk Mount — 7-mana Priest Rare spell: Give a minion +4/+7 and Taunt. When it dies, summon
            // an Elekk. SW_443e is the official "On an Elekk" enchantment (+4/+7, Taunt and the Deathrattle that
            // summons the printed SW_443t Xyrella's Elekk 4/7 Taunt token).
            Add(64416, "SW_443", card =>
            {
                if (card.Name != "Elekk Mount" || card.Type != CardType.SPELL || card.Class != CardClass.PRIEST ||
                    card.Cost != 7 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_443");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_443e", EntityType.TARGET) };
            });
            Add(64417, "SW_443e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "On an Elekk")
                    throw new InvalidOperationException("Unexpected enchantment: SW_443e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(7), Effects.TauntEff),
                    DeathrattleTask = new SummonTask("SW_443t", SummonSide.DEATHRATTLE)
                };
            });
            Add(64418, "SW_443t", card =>
            {
                if (card.Name != "Xyrella's Elekk" || card.Type != CardType.MINION || card.Cost != 6 || card.ATK != 4 ||
                    card.Health != 7 || card[GameTag.TAUNT] != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_443t");
            });

            // SW_458 Ramming Mount — 3-mana Hunter Rare spell: Give a minion +2/+2 and Immune while attacking.
            // When it dies, summon a Ram. SW_458e is the official "On a Ram" enchantment (+2/+2, the printed
            // IMMUNE_WHILE_ATTACKING tag and the Deathrattle that summons the printed SW_458t Tavish's Ram 2/2
            // with Immune while attacking).
            Add(64965, "SW_458", card =>
            {
                if (card.Name != "Ramming Mount" || card.Type != CardType.SPELL || card.Class != CardClass.HUNTER ||
                    card.Cost != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_458");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_458e", EntityType.TARGET) };
            });
            Add(64967, "SW_458e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "On a Ram")
                    throw new InvalidOperationException("Unexpected enchantment: SW_458e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2),
                        new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.SET, 1)),
                    DeathrattleTask = new SummonTask("SW_458t", SummonSide.DEATHRATTLE)
                };
            });
            Add(64966, "SW_458t", card =>
            {
                if (card.Name != "Tavish's Ram" || card.Type != CardType.MINION || card.Cost != 2 || card.ATK != 2 ||
                    card.Health != 2 || card[GameTag.IMMUNE_WHILE_ATTACKING] != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_458t");
            });

            // ============================================================ HUNTER

            // SW_455 Rodent Nest — 4-mana 2/2 Hunter Common: Deathrattle: Summon five 1/1 Rats.
            // SW_455t is the printed 1-cost 1/1 Rat token; SummonTask fills the available board slots in order.
            Add(64960, "SW_455", card =>
            {
                if (card.Name != "Rodent Nest" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 4 || card.ATK != 2 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_455");
                card.Power = new Power { DeathrattleTask = new SummonTask("SW_455t", 5) };
            });
            Add(64961, "SW_455t", card =>
            {
                if (card.Name != "Rat" || card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 1 ||
                    card.Health != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_455t");
            });

            // SW_463 Imported Tarantula — 5-mana 4/5 Hunter Rare with Tradeable (printed tag):
            // Deathrattle: Summon two 1/1 Spiders with Poisonous and Rush. SW_463t Invasive Spiderling is the
            // printed 2-cost 1/1 Poisonous Rush token.
            Add(65159, "SW_463", card =>
            {
                if (card.Name != "Imported Tarantula" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 5 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1578 ||
                    card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_463");
                card.Power = new Power { DeathrattleTask = new SummonTask("SW_463t", 2) };
            });
            Add(66667, "SW_463t", card =>
            {
                if (card.Name != "Invasive Spiderling" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 1 || card.Health != 1 || card[GameTag.POISONOUS] != 1 || card[GameTag.RUSH] != 1 ||
                    card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_463t");
            });

            // ============================================================ WARRIOR

            // SW_021 Cowardly Grunt — 6-mana 6/2 Warrior Rare: Deathrattle: Summon a minion from your deck.
            // RecruitTask(1) pulls and summons one random deck minion; an empty board or minion-less deck is a
            // clean no-op, and the full board case stops before removing a card from the deck.
            Add(64196, "SW_021", card =>
            {
                if (card.Name != "Cowardly Grunt" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 6 || card.ATK != 6 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_021");
                card.Power = new Power { DeathrattleTask = new RecruitTask(1) };
            });

            // SW_027 Shiver Their Timbers! — 1-mana Warrior Rare spell: Deal $2 damage to a minion. If you control
            // a Pirate, deal $5 instead. Spell Damage applies to either amount through the shared DamageTask.
            Add(64279, "SW_027", card =>
            {
                if (card.Name != "Shiver Their Timbers!" || card.Type != CardType.SPELL || card.Class != CardClass.WARRIOR ||
                    card.Cost != 1 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_027");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        bool pirate = c.BoardZone.AnyInteractable(m => m.Card.IsRace(Race.PIRATE));
                        new DamageTask(pirate ? 5 : 2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                    })
                };
            });

            // SW_093 Stormwind Freebooter — 3-mana 3/4 Warrior Common Pirate:
            // Battlecry: Give your hero +2 Attack this turn. The printed SW_093e "Paid to Loot" enchantment is a
            // one-turn hero attack buff; it expires at the end of the turn.
            Add(64975, "SW_093", card =>
            {
                if (card.Name != "Stormwind Freebooter" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_093");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_093e", EntityType.HERO) };
            });
            Add(64976, "SW_093e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Paid to Loot" || card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected enchantment: SW_093e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
            });

            // SW_033 Canal Slogger — 4-mana 6/4 Shaman Common Elemental with printed Rush, Lifesteal and
            // Overload (1). All three are shared keyword/tag rules: the engine applies OVERLOAD from the card data
            // when the minion is played (owed and locked next turn), and the keywords ride the printed tags.
            Add(64321, "SW_033", card =>
            {
                if (card.Name != "Canal Slogger" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 4 || card.ATK != 6 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.RUSH] != 1 || card[GameTag.LIFESTEAL] != 1 || card[GameTag.OVERLOAD] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_033");
            });

            // ============================================================ PALADIN

            // SW_046 City Tax — 2-mana Paladin Common spell with Tradeable and Lifesteal (printed tags):
            // Deal $1 damage to all enemy minions. Spell Damage applies; the printed Lifesteal heals the hero for
            // the damage actually dealt to the enemy minions.
            Add(64523, "SW_046", card =>
            {
                if (card.Name != "City Tax" || card.Type != CardType.SPELL || card.Class != CardClass.PALADIN ||
                    card.Cost != 2 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1 || card[GameTag.LIFESTEAL] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_046");
                card.Power = new Power { PowerTask = new DamageTask(1, EntityType.OP_MINIONS, spellDmg: true) };
            });

            // ============================================================ PRIEST

            // SW_445 Psyfiend — 3-mana 3/4 Priest Rare: After you cast a Shadow spell, deal 2 damage to each hero.
            // CAST_SPELL on the friendly side sees the spell's identity; only spell-school Shadow (6) matches. The
            // fixed 2 damage hits both heroes, so it is applied without Spell Damage.
            Add(64425, "SW_445", card =>
            {
                if (card.Name != "Psyfiend" || card.Type != CardType.MINION || card.Class != CardClass.PRIEST ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_445");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 6),
                        SingleTask = new DamageTask(2, EntityType.HEROES)
                    }
                };
            });

            // ============================================================ MAGE

            // SW_111 Sanctum Chandler — 5-mana 4/5 Mage Rare Elemental: After you cast a Fire spell, draw a spell.
            // CAST_SPELL sees the spell's school; Fire (2) draws one spell from the deck through the shared
            // DrawFromDeck recipe (minions/weapons/locations are skipped, no spell means no draw).
            Add(64435, "SW_111", card =>
            {
                if (card.Name != "Sanctum Chandler" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 5 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_111");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 2),
                        SingleTask = ComplexTask.DrawFromDeck(1, SelfCondition.IsSpell)
                    }
                };
            });

            // ============================================================ ROGUE

            // SW_066 Royal Librarian — 4-mana 4/4 Neutral with Tradeable (printed tag): Battlecry: Silence a minion.
            // A required minion target (any side) is silenced through the shared SilenceTask, removing printed
            // keywords, buffs and Deathrattles.
            Add(64714, "SW_066", card =>
            {
                if (card.Name != "Royal Librarian" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_066");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new SilenceTask(EntityType.TARGET) };
            });

            // ============================================================ DEMON HUNTER

            // DED_522 Cookie the Cook — 3-mana 2/3 Shaman Legendary Murloc with Lifesteal (printed tag):
            // Deathrattle: Equip a 2/3 Stirring Rod with Lifesteal. DED_522t is the printed 3-cost 2/3 Lifesteal
            // weapon token; WeaponTask equips it for the controller when Cookie dies.
            Add(65700, "DED_522", card =>
            {
                if (card.Name != "Cookie the Cook" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[GameTag.LIFESTEAL] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DED_522");
                card.Power = new Power { DeathrattleTask = new WeaponTask("DED_522t") };
            });
            Add(66679, "DED_522t", card =>
            {
                if (card.Name != "Cookie's Stirring Rod" || card.Type != CardType.WEAPON || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 3 || card[GameTag.LIFESTEAL] != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: DED_522t");
            });

            // DED_519 Defias Cannoneer — 3-mana 3/3 Warrior Common Pirate:
            // After your hero attacks, deal 2 damage to a random enemy twice. The shared AFTER_ATTACK hero trigger
            // fires after the attack resolves; two separate random-enemy hits can land on the hero or minions and
            // each hit re-evaluates the living enemies.
            Add(65692, "DED_519", card =>
            {
                if (card.Name != "Defias Cannoneer" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_519");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = ComplexTask.Repeat(
                            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2), 2)
                    }
                };
            });

            // ============================================================ SECOND SLICE (NEUTRAL / CLASS)

            // SW_434 Loan Shark — 3-mana 3/4 Rogue Pirate: Battlecry: Give your opponent a Coin.
            // Deathrattle: You get two. The controller's Deathrattle adds two The Coin tokens to the controller's
            // hand (not the opponent's), matching the printed "you get two".
            Add(64363, "SW_434", card =>
            {
                if (card.Name != "Loan Shark" || card.Type != CardType.MINION || card.Class != CardClass.ROGUE ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_434");
                card.Power = new Power
                {
                    PowerTask = new AddCardTo("GAME_005", EntityType.OP_HAND),
                    DeathrattleTask = new AddCardTo("GAME_005", EntityType.HAND, 2)
                };
            });

            // SW_086 Shady Bartender — 5-mana 4/4 Warlock with Tradeable (printed tag):
            // Battlecry: Give your Demons +2/+2. Every friendly Demon on the battlefield (the Bartender is not a
            // Demon) receives one official SW_086e +2/+2 enchantment.
            Add(64895, "SW_086", card =>
            {
                if (card.Name != "Shady Bartender" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 5 || card.ATK != 4 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_086");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var demon in c.BoardZone.Interactable.Where(m => m.Card.IsRace(Race.DEMON)).ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_086e"), (IPlayable)s, demon);
                    })
                };
            });
            Add(64907, "SW_086e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Souls on Tap")
                    throw new InvalidOperationException("Unexpected enchantment: SW_086e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // SW_089 Entitled Customer — 6-mana 3/2 Warlock: Battlecry: Deal damage equal to your hand size to all
            // other minions. The Customer is already on the battlefield and excluded; the remaining hand size is
            // locked when the Battlecry resolves. Fixed damage (not Spell Damage).
            Add(64898, "SW_089", card =>
            {
                if (card.Name != "Entitled Customer" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 6 || card.ATK != 3 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_089");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int hand = c.HandZone.Count;
                        if (hand > 0)
                            new DamageTask(hand, EntityType.ALLMINIONS_NOSOURCE).Process(g, c, s, t, stack);
                    })
                };
            });

            // SW_090 Touch of the Nathrezim — 1-mana Warlock Rare Shadow spell: Deal $2 damage to a minion. If it
            // dies, restore #3 Health to your hero. Lethal damage marks the target dead before the follow-up heal,
            // so only actual kills (not Divine Shield or surviving hits) restore Health.
            Add(64899, "SW_090", card =>
            {
                if (card.Name != "Touch of the Nathrezim" || card.Type != CardType.SPELL || card.Class != CardClass.WARLOCK ||
                    card.Cost != 1 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_090");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not ICharacter target) return;
                        new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (target.ToBeDestroyed || target.Health <= 0)
                            new HealTask(3, EntityType.HERO).Process(g, c, s, t, stack);
                    })
                };
            });

            // SW_092 Anetheron — 6-mana 8/6 Warlock Legendary Demon: Costs (1) if your hand is full.
            // AdaptiveCostEffect sets the cost to 1 while HandZone.IsFull; otherwise the printed 6 applies.
            Add(64903, "SW_092", card =>
            {
                if (card.Name != "Anetheron" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 6 || card.ATK != 8 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_092");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                        new SelfCondition(p => p.Controller.HandZone.IsFull))
                };
            });

            // SW_062 Goldshire Gnoll — 10-mana 5/4 Neutral with Rush (printed tag):
            // Costs (1) less for each other card in your hand. The hand always contains the Gnoll itself while in
            // hand, so the count subtracts one.
            Add(64710, "SW_062", card =>
            {
                if (card.Name != "Goldshire Gnoll" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 10 || card.ATK != 5 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.RUSH] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_062");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.HandZone.Count - 1)
                };
            });

            // SW_057 Package Runner — 3-mana 5/6 Neutral Beast: Can only attack if you have at least 8 cards in
            // hand. The shared switching AdaptiveEffect sets CANT_ATTACK while the hand holds fewer than 8 cards.
            Add(64705, "SW_057", card =>
            {
                if (card.Name != "Package Runner" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 5 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_057");
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(new SelfCondition(p => p.Controller.HandZone.Count < 8), GameTag.CANT_ATTACK)
                };
            });

            // SW_032 Granite Forgeborn — 4-mana 4/5 Shaman Rare Elemental:
            // Battlecry: Reduce the Cost of Elementals in your hand and deck by (1). One printed SW_032e "Forged"
            // cost-reduction enchantment is attached to every Elemental minion in both zones; non-Elementals and the
            // Forgeborn itself (already in play) are untouched.
            Add(64320, "SW_032", card =>
            {
                if (card.Name != "Granite Forgeborn" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_032");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var elemental in c.HandZone.Concat(c.DeckZone).OfType<Minion>()
                                     .Where(m => m.Card.IsRace(Race.ELEMENTAL)).ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_032e"), (IPlayable)s, elemental);
                    })
                };
            });
            Add(75699, "SW_032e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Forged")
                    throw new InvalidOperationException("Unexpected enchantment: SW_032e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // SW_060 Florist — 2-mana 2/3 Neutral: At the end of your turn, reduce the Cost of a Nature spell in
            // your hand by (1). One random Nature spell (school 4) in hand receives the printed SW_060t -1 cost
            // enchantment; other schools and non-spells are untouched.
            Add(64708, "SW_060", card =>
            {
                if (card.Name != "Florist" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_060");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var natures = c.HandZone.Where(p => p.Card.Type == CardType.SPELL
                                && p.Card[GameTag.SPELL_SCHOOL] == 4).ToArray();
                            if (natures.Length == 0) return;
                            var pick = natures.Length == 1 ? natures[0] : natures[g.Random.Next(natures.Length)];
                            if (natures.Length > 1) g.OnRandomHappened(true);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_060t"), (IPlayable)s, pick);
                        })
                    }
                };
            });
            Add(64741, "SW_060t", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Pretty Flowers")
                    throw new InvalidOperationException("Unexpected enchantment: SW_060t");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // SW_036 Two-Faced Investor — 3-mana 2/4 Neutral: At the end of your turn, reduce the Cost of a card in
            // your hand by (1). (50% chance to increase.) A random hand card receives either the printed SW_036e
            // "-1" or SW_036e2 "+1" cost enchantment. The coin flip is a single game-RNG roll; an empty hand does
            // nothing and consumes no random value.
            Add(64357, "SW_036", card =>
            {
                if (card.Name != "Two-Faced Investor" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_036");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var hand = c.HandZone.ToArray();
                            if (hand.Length == 0) return;
                            var pick = hand.Length == 1 ? hand[0] : hand[g.Random.Next(hand.Length)];
                            if (hand.Length > 1) g.OnRandomHappened(true);
                            bool increase = g.Random.Next(2) == 0;
                            g.OnRandomHappened(true);
                            Generic.AddEnchantmentBlock(g,
                                Cards.FromId(increase ? "SW_036e2" : "SW_036e"), (IPlayable)s, pick);
                        })
                    }
                };
            });
            Add(76127, "SW_036e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Good Investment")
                    throw new InvalidOperationException("Unexpected enchantment: SW_036e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });
            Add(76128, "SW_036e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Bad Investment")
                    throw new InvalidOperationException("Unexpected enchantment: SW_036e2");
                card.Power = new Power { Enchant = new Enchant(Effects.AddCost(1)) };
            });

            // SW_315 Alliance Bannerman — 3-mana 2/2 Paladin: Battlecry: Draw a minion. Give minions in your hand
            // +1/+1. The minion is drawn first (DrawFromDeck filtered to minions), so the newly drawn minion is among
            // the hand minions that receive the printed SW_315e +1/+1 enchantment; spells/weapons are untouched.
            Add(64368, "SW_315", card =>
            {
                if (card.Name != "Alliance Bannerman" || card.Type != CardType.MINION || card.Class != CardClass.PALADIN ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_315");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        ComplexTask.DrawFromDeck(1, SelfCondition.IsMinion).Process(g, c, s, t, stack);
                        foreach (var minion in c.HandZone.OfType<Minion>().ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_315e"), (IPlayable)s, minion);
                    })
                };
            });
            Add(64369, "SW_315e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Stormwind Pride")
                    throw new InvalidOperationException("Unexpected enchantment: SW_315e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // SW_317 Catacomb Guard — 3-mana 1/4 Paladin Rare with Lifesteal (printed tag):
            // Battlecry: Deal damage equal to this minion's Attack to an enemy minion. The damage is dealt by the
            // Lifestealing guard, so the hero heals for the damage actually dealt.
            Add(64371, "SW_317", card =>
            {
                if (card.Name != "Catacomb Guard" || card.Type != CardType.MINION || card.Class != CardClass.PALADIN ||
                    card.Cost != 3 || card.ATK != 1 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.LIFESTEAL] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_317");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is not Minion guard || t == null) return;
                        int damage = guard.AttackDamage;
                        if (damage > 0)
                            new DamageTask(damage, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // SW_320 Rats of Extraordinary Size — 6-mana Hunter Epic spell: Summon seven 1/1 Rats. Any that can't fit
            // on the battlefield go to your hand with +4/+4. As many as possible (up to 7 and the free board slots)
            // are summoned from the printed SW_455t Rat token; the remainder are created in hand and receive the
            // printed SW_320e +4/+4 enchantment.
            Add(64627, "SW_320", card =>
            {
                if (card.Name != "Rats of Extraordinary Size" || card.Type != CardType.SPELL || card.Class != CardClass.HUNTER ||
                    card.Cost != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_320");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int summon = Math.Min(7, c.BoardZone.FreeSpace);
                        int toHand = 7 - summon;
                        if (summon > 0)
                            new SummonTask("SW_455t", summon).Process(g, c, s, t, stack);
                        if (toHand > 0)
                        {
                            int before = c.HandZone.Count;
                            new AddCardTo("SW_455t", EntityType.HAND, toHand).Process(g, c, s, t, stack);
                            foreach (var rat in c.HandZone.Skip(before).OfType<Minion>().ToArray())
                                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_320e"), (IPlayable)s, rat);
                        }
                    })
                };
            });
            Add(64628, "SW_320e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Extraordinarily Sized")
                    throw new InvalidOperationException("Unexpected enchantment: SW_320e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4)) };
            });

            // SW_034 Tiny Toys — 6-mana Shaman Epic spell: Summon four random 5-Cost minions. Make them 2/2.
            // Four independent random 5-Cost summons; each summoned body immediately receives the printed SW_034e
            // "2/2" stat-set enchantment, so later summons and other minions stay untouched.
            Add(64355, "SW_034", card =>
            {
                if (card.Name != "Tiny Toys" || card.Type != CardType.SPELL || card.Class != CardClass.SHAMAN ||
                    card.Cost != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_034");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Repeat(ComplexTask.Create(
                        new RandomMinionTask(GameTag.COST, 5),
                        new SummonTask(),
                        new AddEnchantmentTask("SW_034e", EntityType.STACK)), 4)
                };
            });
            Add(64358, "SW_034e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Tiny Toy")
                    throw new InvalidOperationException("Unexpected enchantment: SW_034e");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(2)) };
            });

            // SW_413 SI:7 Operative — 3-mana 2/4 Rogue with Rush (printed tag): After this attacks a minion, gain
            // Stealth. AFTER_ATTACK fires after combat; the condition reads the event target and only a minion
            // defender (not a hero) grants Stealth.
            Add(64034, "SW_413", card =>
            {
                if (card.Name != "SI:7 Operative" || card.Type != CardType.MINION || card.Class != CardClass.ROGUE ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[GameTag.RUSH] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_413");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion),
                        SingleTask = ComplexTask.Stealth(EntityType.SOURCE)
                    }
                };
            });

            // SW_411 SI:7 Informant — 4-mana 3/3 Rogue: Battlecry: Gain +1/+1 for each other SI:7 card you've
            // played this game. SI:7 cards share the printed SI:7 identity tag (1678); PlayHistory counts the
            // controller's earlier SI:7 plays (the Informant itself is excluded as "other").
            Add(64031, "SW_411", card =>
            {
                if (card.Name != "SI:7 Informant" || card.Type != CardType.MINION || card.Class != CardClass.ROGUE ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[(GameTag)1678] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_411");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = c.PlayHistory.Count(e => e.SourceController == c.PlayerId
                            && e.SourceCard != null && e.SourceCard.Id != "SW_411"
                            && e.SourceCard[(GameTag)1678] != 0);
                        for (int i = 0; i < count; i++)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_411e"), (IPlayable)s, (IPlayable)s);
                    })
                };
            });
            Add(64032, "SW_411e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Well Informed")
                    throw new InvalidOperationException("Unexpected enchantment: SW_411e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // SW_459 Stormwind Piper — 3-mana 1/6 Hunter: After this minion attacks, give your Beasts +1/+1.
            // AFTER_ATTACK on the Piper itself; every friendly Beast on the board receives the printed SW_459e
            // +1/+1 enchantment. Non-Beasts (including the Pirate Piper) are untouched.
            Add(64968, "SW_459", card =>
            {
                if (card.Name != "Stormwind Piper" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 3 || card.ATK != 1 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_459");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            foreach (var beast in c.BoardZone.Interactable.Where(m => m.Card.IsRace(Race.BEAST)).ToArray())
                                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_459e"), (IPlayable)s, beast);
                        })
                    }
                };
            });
            Add(64969, "SW_459e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Entranced")
                    throw new InvalidOperationException("Unexpected enchantment: SW_459e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // DED_007 Defias Blastfisher — 5-mana 3/2 Hunter Common Pirate:
            // Battlecry: Deal 2 damage to a random enemy. Repeat for each of your Beasts. The base hit plus one
            // repeat per friendly Beast present when the Battlecry resolves; each hit is a separate random-enemy
            // roll, so deaths between hits are re-evaluated by the shared DamageRandomTargets recipe.
            Add(65601, "DED_007", card =>
            {
                if (card.Name != "Defias Blastfisher" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 5 || card.ATK != 3 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_007");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int hits = 1 + c.BoardZone.CountInteractable(m => m.Card.IsRace(Race.BEAST));
                        for (int i = 0; i < hits; i++)
                            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2).Process(g, c, s, t, stack);
                    })
                };
            });

            // DED_518 Man the Cannons — 2-mana Warrior Common spell: Deal $3 damage to a minion and $1 damage to
            // all other minions. Spell Damage applies to both the 3-damage target hit and the 1-damage area hit;
            // the chosen target is excluded from the area damage.
            Add(65691, "DED_518", card =>
            {
                if (card.Name != "Man the Cannons" || card.Type != CardType.SPELL || card.Class != CardClass.WARRIOR ||
                    card.Cost != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_518");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not IPlayable target) return;
                        new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        var others = new TaskStack();
                        new IncludeTask(EntityType.ALLMINIONS, new[] { EntityType.TARGET }).Process(g, c, s, t, others);
                        if (others.Playables.Count > 0)
                            new DamageTask(1, EntityType.STACK, spellDmg: true).Process(g, c, s, t, others);
                    })
                };
            });

            // DED_521 Maddest Bomber — 8-mana 9/8 Neutral Epic: Battlecry: Deal 12 damage randomly split among all
            // other characters. Twelve separate 1-damage hits on random living characters other than the Bomber
            // (ALL_NOSOURCE covers both heroes and every other minion); each hit re-evaluates the surviving targets.
            Add(65699, "DED_521", card =>
            {
                if (card.Name != "Maddest Bomber" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 8 || card.ATK != 9 || card.Health != 8 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_521");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Repeat(
                        ComplexTask.DamageRandomTargets(1, EntityType.ALL_NOSOURCE, 1), 12)
                };
            });

            // DED_507 Crow's Nest Lookout — 3-mana 2/2 Demon Hunter Common:
            // Battlecry: Deal 2 damage to the left and right-most enemy minions. The outer two living enemy minions
            // each take 2 fixed damage; with a single enemy minion it is both outer minions and takes a second hit
            // only if it survived the first. The middle of three or more enemies is untouched.
            Add(65609, "DED_507", card =>
            {
                if (card.Name != "Crow's Nest Lookout" || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_507");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = c.Opponent.BoardZone.Interactable;
                        if (enemies.Length == 0) return;
                        var left = enemies[0];
                        var right = enemies[enemies.Length - 1];
                        var victims = new TaskStack { Playables = new List<IPlayable> { left } };
                        new DamageTask(2, EntityType.STACK).Process(g, c, s, t, victims);
                        if (right != left || (!left.ToBeDestroyed && left.Health > 0))
                        {
                            victims = new TaskStack { Playables = new List<IPlayable> { right } };
                            new DamageTask(2, EntityType.STACK).Process(g, c, s, t, victims);
                        }
                    })
                };
            });

            // DED_524 Multicaster — 4-mana 3/4 Neutral Rare: Battlecry: Draw a card for each different spell school
            // you've cast this game. PlayHistory records the controller's played spells; distinct non-zero schools
            // across Fire/Frost/Arcane/Holy/Shadow/Nature/Fel each add one card draw.
            Add(65704, "DED_524", card =>
            {
                if (card.Name != "Multicaster" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_524");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int schools = c.PlayHistory
                            .Where(e => e.SourceController == c.PlayerId && e.SourceCard != null
                                && e.SourceCard.Type == CardType.SPELL)
                            .Select(e => e.SourceCard[GameTag.SPELL_SCHOOL])
                            .Where(school => school != 0)
                            .Distinct()
                            .Count();
                        if (schools > 0)
                            new DrawTask(schools).Process(g, c, s, t, stack);
                    })
                };
            });

            // ============================================================ THIRD SLICE (ROUND 6)

            // SW_042 Persistent Peddler — 4-mana 4/3 Demon Hunter with Tradeable (printed tag):
            // Deathrattle: Summon a Persistent Peddler from your deck. RecruitTask filtered to the Peddler's own
            // card pulls and summons one copy from the deck; an empty/full board or no Peddler left in the deck is
            // a clean no-op.
            Add(64395, "SW_042", card =>
            {
                if (card.Name != "Persistent Peddler" || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_042");
                card.Power = new Power
                {
                    DeathrattleTask = new RecruitTask(1, new SelfCondition(p => p.Card.Id == "SW_042"))
                };
            });

            // SW_451 Metamorfin — 1-mana 1/2 Demon Hunter Murloc with Taunt (printed tag):
            // Battlecry: If you've cast a Fel spell this turn, gain +2/+2. CardsPlayedThisTurn records the actual
            // committed plays of this turn; a spell with spell-school Fel (7) satisfies the condition.
            Add(64629, "SW_451", card =>
            {
                if (card.Name != "Metamorfin" || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 2 || (int)card.Set != 1578 ||
                    card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_451");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.CardsPlayedThisTurn.Any(played =>
                            played.Type == CardType.SPELL && played[GameTag.SPELL_SCHOOL] == 7)),
                        new AddEnchantmentTask("SW_451e", EntityType.SOURCE))
                };
            });
            Add(64664, "SW_451e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Mighty Morphing")
                    throw new InvalidOperationException("Unexpected enchantment: SW_451e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // SW_452 Chaos Leech — 3-mana Demon Hunter Rare Fel spell with Lifesteal (printed tag):
            // Deal $3 damage to a minion. Outcast: Deal $5 instead. OutcastRules.PlayedFromEdge records whether
            // this activation was played from the left or right edge of the hand; Spell Damage applies to either
            // amount and the printed Lifesteal heals the hero for the damage dealt.
            Add(64665, "SW_452", card =>
            {
                if (card.Name != "Chaos Leech" || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 3 || (int)card.Set != 1578 || card[GameTag.LIFESTEAL] != 1 ||
                    card[GameTag.SPELL_SCHOOL] != 7)
                    throw new InvalidOperationException("Unexpected printed card: SW_452");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is not IPlayable source) return;
                        int amount = OutcastRules.PlayedFromEdge(source) ? 5 : 3;
                        new DamageTask(amount, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                    })
                };
            });

            // SW_024 Lothar — 7-mana 7/7 Warrior Legendary: At the end of your turn, attack a random enemy minion.
            // If it dies, gain +3/+3. The ATTACK uses the normal AttackTask combat pipeline (damage, retaliation
            // and keywords); when the defender is killed the printed SW_024e +3/+3 enchantment is attached to Lothar.
            Add(64199, "SW_024", card =>
            {
                if (card.Name != "Lothar" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 7 || card.ATK != 7 || card.Health != 7 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_024");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is not Minion lothar || lothar.Zone != c.BoardZone || lothar.IsDead) return;
                            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                            if (enemies.Length == 0) return;
                            var defender = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                            if (enemies.Length > 1) g.OnRandomHappened(true);
                            var victims = new TaskStack { Playables = new List<IPlayable> { defender } };
                            new AttackTask(EntityType.SOURCE, EntityType.STACK).Process(g, c, s, defender, victims);
                            if (defender.ToBeDestroyed || defender.Health <= 0
                                || defender.Zone != c.Opponent.BoardZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_024e"), (IPlayable)s, lothar);
                        })
                    }
                };
            });
            Add(64360, "SW_024e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "FOR STORMWIND!")
                    throw new InvalidOperationException("Unexpected enchantment: SW_024e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });

            // SW_025 Auctionhouse Gavel — 2-mana 2/2 Shaman weapon:
            // After your hero attacks, reduce the Cost of a Battlecry minion in your hand by (1). The weapon's
            // AFTER_ATTACK hero trigger picks one random Battlecry minion in hand and attaches the printed SW_025e
            // "Costs (1) less." enchantment; non-Battlecry cards and minions already on board are untouched.
            Add(64214, "SW_025", card =>
            {
                if (card.Name != "Auctionhouse Gavel" || card.Type != CardType.WEAPON || card.Class != CardClass.SHAMAN ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_025");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var candidates = c.HandZone.OfType<Minion>()
                                .Where(m => m.Card[GameTag.BATTLECRY] != 0).ToArray();
                            if (candidates.Length == 0) return;
                            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                            if (candidates.Length > 1) g.OnRandomHappened(true);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_025e"), (IPlayable)s, pick);
                        })
                    }
                };
            });
            Add(65725, "SW_025e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Sold!")
                    throw new InvalidOperationException("Unexpected enchantment: SW_025e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // SW_026 Spirit Alpha — 4-mana 2/5 Shaman: After you play a card with Overload, summon a 2/3 Spirit
            // Wolf with Taunt. AFTER_PLAY_CARD sees the committed card; the printed Overload keyword tag drives the
            // condition. EX1_tk11 is the existing 2/3 Taunt Spirit Wolf token from Feral Spirit.
            Add(64215, "SW_026", card =>
            {
                if (card.Name != "Spirit Alpha" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 4 || card.ATK != 2 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_026");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.HasOverload),
                        SingleTask = new SummonTask("EX1_tk11")
                    }
                };
            });

            // SW_080 Cornelius Roame — 6-mana 4/5 Neutral Legendary:
            // At the start and end of each player's turn, draw a card. MultiTrigger registers both EitherTurn
            // listeners; each fires for the owner at every turn boundary (two draws per turn boundary pair).
            Add(64728, "SW_080", card =>
            {
                if (card.Name != "Cornelius Roame" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 6 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_080");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TURN_START) { EitherTurn = true, SingleTask = new DrawTask(1) },
                        new Trigger(TriggerType.TURN_END) { EitherTurn = true, SingleTask = new DrawTask(1) })
                };
            });

            // SW_310 Counterfeit Blade — 4-mana 4/2 Rogue weapon:
            // Battlecry: Get a copy of a random friendly Deathrattle minion that died this game. The shared
            // HistoryFacts FriendlyDeathrattles pool records actual friendly Deathrattle minion deaths; a random
            // record's printed card is copied into hand.
            Add(64013, "SW_310", card =>
            {
                if (card.Name != "Counterfeit Blade" || card.Type != CardType.WEAPON || card.Class != CardClass.ROGUE ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_310");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var deaths = g.HistoryFacts.Query.FriendlyDeathrattles(c.Id).ToArray();
                        if (deaths.Length == 0) return;
                        var death = deaths.Length == 1 ? deaths[0] : deaths[g.Random.Next(deaths.Length)];
                        if (deaths.Length > 1) g.OnRandomHappened(true);
                        var copy = Entity.FromCard(c, death.Definition.ReadDefinition(),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.AddHandPhase(c, copy);
                    })
                };
            });

            // DED_008 Monstrous Parrot — 4-mana 3/4 Hunter Beast:
            // Battlecry: Get a copy of the last friendly Deathrattle minion that died. FriendlyDeathrattles is in
            // death order; the final record is that last deathrattle minion, copied into hand.
            Add(65602, "DED_008", card =>
            {
                if (card.Name != "Monstrous Parrot" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_008");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var death = g.HistoryFacts.Query.FriendlyDeathrattles(c.Id).LastOrDefault();
                        if (death == null) return;
                        var copy = Entity.FromCard(c, death.Definition.ReadDefinition(),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.AddHandPhase(c, copy);
                    })
                };
            });

            // DED_505 Hullbreaker — 4-mana 4/3 Warlock Demon:
            // Battlecry and Deathrattle: Draw a spell. Your hero takes damage equal to its Cost. Both triggers run
            // the same draw-spell recipe; the drawn spell's Cost (after any discounts) is the fixed hero damage.
            Add(65606, "DED_505", card =>
            {
                if (card.Name != "Hullbreaker" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_505");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(DrawSpellHeroDamage),
                    DeathrattleTask = new CustomTask(DrawSpellHeroDamage)
                };
            });

            // DED_516 Deepwater Evoker — 4-mana 3/4 Mage:
            // Battlecry: Draw a spell. Gain Armor equal to its Cost. The armor gain reads the Cost of the spell
            // actually drawn by the shared filtered draw; no spell in the deck means no draw and no Armor.
            Add(65683, "DED_516", card =>
            {
                if (card.Name != "Deepwater Evoker" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_516");
                card.Power = new Power { PowerTask = new CustomTask(DrawSpellGainArmor) };
            });

            // DED_523 Golakka Glutton — 3-mana 2/3 Neutral Pirate:
            // Battlecry: Destroy a Beast and gain +1/+1. Same shape as Hungry Crab: an optional target restricted
            // to Beasts (race 20); the target is destroyed and the printed DED_523e +1/+1 enchantment lands only
            // when a Beast was actually targeted.
            Add(65702, "DED_523", card =>
            {
                if (card.Name != "Golakka Glutton" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_523");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new ConditionTask(EntityType.TARGET, SelfCondition.IsRace(Race.BEAST)),
                        new FlagTask(true, new DestroyTask(EntityType.TARGET)),
                        new FlagTask(true, new AddEnchantmentTask("DED_523e", EntityType.SOURCE)))
                };
            });
            Add(65703, "DED_523e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Stuffed Belly")
                    throw new InvalidOperationException("Unexpected enchantment: DED_523e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // SW_417 SI:7 Assassin — 7-mana 4/4 Rogue Rare:
            // Costs (1) less for each SI:7 card you've played this game. Combo: Destroy an enemy minion. The cost
            // reads PlayHistory for cards carrying the printed SI:7 tag (1678); the Combo battlecry is a targeted
            // DestroyTask gated by REQ_TARGET_FOR_COMBO + enemy-minion target requirements (DMF_519 pattern).
            Add(64163, "SW_417", card =>
            {
                if (card.Name != "SI:7 Assassin" || card.Type != CardType.MINION || card.Class != CardClass.ROGUE ||
                    card.Cost != 7 || card.ATK != 4 || card.Health != 4 || (int)card.Set != 1578 ||
                    card[(GameTag)1678] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_417");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_FOR_COMBO, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    ComboTask = new DestroyTask(EntityType.TARGET),
                    Aura = new AdaptiveCostEffect(p => p.Controller.PlayHistory.Count(e =>
                        e.SourceController == p.Controller.PlayerId && e.SourceCard != null
                        && e.SourceCard[(GameTag)1678] != 0))
                };
            });

            // SW_048 Prismatic Jewel Kit — 1-mana 0/3 Paladin weapon:
            // After a friendly minion loses Divine Shield, give minions in your hand +1/+1. Lose 1 Durability.
            // The weapon listens for LOSE_DIVINE_SHIELD on friendly minions, buffs every minion in hand with the
            // printed SW_048e +1/+1 and loses one Durability (weapon.Damage is the engine's durability-loss counter,
            // as in Fist of Ra-den). A spent/removed weapon does nothing.
            Add(64554, "SW_048", card =>
            {
                if (card.Name != "Prismatic Jewel Kit" || card.Type != CardType.WEAPON || card.Class != CardClass.PALADIN ||
                    card.Cost != 1 || card.ATK != 0 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_048");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.LOSE_DIVINE_SHIELD)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (c.Hero.Weapon is not Weapon weapon || weapon.Card.Id != "SW_048" || weapon.Durability <= 0) return;
                            foreach (var minion in c.HandZone.OfType<Minion>().ToArray())
                                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_048e"), weapon, minion);
                            weapon.Damage++;
                        })
                    }
                };
            });
            Add(64561, "SW_048e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Faceted Dawnstone")
                    throw new InvalidOperationException("Unexpected enchantment: SW_048e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // SW_419 Oracle of Elune — 3-mana 2/4 Druid Epic:
            // After you play a minion that costs (2) or less, summon a copy of it. AFTER_PLAY_MINION validates the
            // played minion's current Cost; SummonCopyTask copies the event source (not the Oracle) to the right.
            Add(64201, "SW_419", card =>
            {
                if (card.Name != "Oracle of Elune" || card.Type != CardType.MINION || card.Class != CardClass.DRUID ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_419");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.Cost <= 2),
                        SingleTask = new SummonCopyTask(EntityType.EVENT_SOURCE, side: SummonSide.RIGHT)
                    }
                };
            });

            // SW_462 Hot Streak — 0-mana Mage Common spell: Your next Fire spell this turn costs (2) less.
            // The printed SW_462e one-turn controller enchantment carries a HAND aura that discounts Fire spells
            // (school 2) by (2); it is consumed only by the next Fire spell cast (RemoveTrigger condition) or at
            // turn end (printed TAG_ONE_TURN_EFFECT), leaving non-Fire spells and their costs untouched.
            Add(65140, "SW_462", card =>
            {
                if (card.Name != "Hot Streak" || card.Type != CardType.SPELL || card.Class != CardClass.MAGE ||
                    card.Cost != 0 || (int)card.Set != 1578 || card[GameTag.SPELL_SCHOOL] != 2)
                    throw new InvalidOperationException("Unexpected printed card: SW_462");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_462e", EntityType.CONTROLLER) };
            });
            Add(65141, "SW_462e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Hot Streak" ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected enchantment: SW_462e");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        Condition = FireSpell,
                        RemoveTrigger = (TriggerType.CAST_SPELL, FireSpell)
                    }
                };
            });

            // SW_306 Encumbered Pack Mule — 2-mana 2/3 Neutral Beast with Taunt (printed tag):
            // When you draw this, add a copy of it to your hand. The shared draw pipeline invokes TopdeckTask while
            // the drawn minion is held in hand; the copy is created into hand through the normal hand-entry phase.
            Add(64008, "SW_306", card =>
            {
                if (card.Name != "Encumbered Pack Mule" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_306");
                card.Power = new Power
                {
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is not IPlayable drawn || drawn.Zone != c.HandZone) return;
                        var copy = Entity.FromCard(c, drawn.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = drawn.Id });
                        Generic.AddHandPhase(c, copy);
                    })
                };
            });

            // SW_454 Lion's Frenzy — 3-mana Demon Hunter Epic weapon:
            // Has Attack equal to the number of cards you've drawn this turn. The switching adaptive weapon-attack
            // aura tracks NumCardsDrawnThisTurn (the YOP_013 applyAttackToWeapon pattern), updating the equipped
            // weapon's Attack as cards are drawn and resetting as the turn rolls over.
            Add(64688, "SW_454", card =>
            {
                if (card.Name != "Lion's Frenzy" || card.Type != CardType.WEAPON || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 3 || card.ATK != 0 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_454");
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.SET,
                        p => p.Controller.NumCardsDrawnThisTurn, applyAttackToWeapon: true)
                };
            });

            // SW_097 Remote-Controlled Golem — 4-mana 3/6 Warrior Epic Mech:
            // After this takes damage, shuffle two Golem Parts into your deck. When drawn, summon a 2/1 Mech.
            // Every positive damage event shuffles two printed SW_097t "Golem Parts" (Casts When Drawn) into the
            // controller's deck; the token's TopdeckTask summons the existing 2/1 Damaged Golem token skele21.
            Add(65693, "SW_097", card =>
            {
                if (card.Name != "Remote-Controlled Golem" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_097");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData != null
                            && p.Game.CurrentEventData.EventNumber > 0),
                        SingleTask = new AddCardTo("SW_097t", EntityType.DECK, 2)
                    }
                };
            });
            Add(65694, "SW_097t", card =>
            {
                if (card.Name != "Golem Parts" || card.Type != CardType.SPELL || card.Collectible ||
                    card[GameTag.CASTSWHENDRAWN] != 1)
                    throw new InvalidOperationException("Unexpected token card: SW_097t");
                var summon = new SummonTask("skele21");
                card.Power = new Power { PowerTask = summon, TopdeckTask = summon };
            });

            // DED_006 Mr. Smite — 7-mana 6/5 Neutral Legendary Pirate: Your Pirates have Charge.
            // A BOARD aura grants Charge to friendly minions satisfying the Pirate race condition (the Ebyssian
            // race-conditioned board aura pattern); non-Pirates and enemy Pirates are untouched, and the aura
            // ends when Mr. Smite leaves play or is silenced.
            Add(65599, "DED_006", card =>
            {
                if (card.Name != "Mr. Smite" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 7 || card.ATK != 6 || card.Health != 5 || (int)card.Set != 1578 ||
                    !card.IsRace(Race.PIRATE))
                    throw new InvalidOperationException("Unexpected printed card: DED_006");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.BOARD, new Effect(GameTag.CHARGE, EffectOperator.ADD, 1))
                    {
                        Condition = new SelfCondition(p => p.Card.IsRace(Race.PIRATE))
                    }
                };
            });

            // ============================================================ FOURTH SLICE (ROUND 6)

            // SW_110 Ignite — 2-mana Mage Rare Fire spell: Deal $@ damage. Shuffle an Ignite into your deck that
            // deals one more damage. The pinned facts print script-data number 1 = 2 on the base card; each cast
            // reads that damage from the cast entity, deals it (Spell Damage applies) and shuffles a fresh Ignite
            // whose script-data damage is one higher, so the next drawn Ignite deals 3, then 4, and so on.
            Add(64434, "SW_110", card =>
            {
                if (card.Name != "Ignite" || card.Type != CardType.SPELL || card.Class != CardClass.MAGE ||
                    card.Cost != 2 || (int)card.Set != 1578 || card[GameTag.SPELL_SCHOOL] != 2 ||
                    card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 2)
                    throw new InvalidOperationException("Unexpected printed card: SW_110");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is not IPlayable source) return;
                        int damage = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (damage <= 0) damage = 2;
                        new DamageTask(damage, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        var next = Entity.FromCard(c, Cards.FromId("SW_110"), new EntityData
                        {
                            [GameTag.TAG_SCRIPT_DATA_NUM_1] = damage + 1,
                            [GameTag.DISPLAYED_CREATOR] = source.Id
                        });
                        Generic.ShuffleIntoDeck(c, source, next, revealGenerated: true);
                    })
                };
            });

            // SW_064 Northshire Farmer — 3-mana 3/3 Neutral: Battlecry: Choose a friendly Beast. Shuffle three 3/3
            // copies into your deck. Optional friendly Beast target (Hungry Crab / REV_351 requirement shape); each
            // copy is the chosen Beast's printed card carrying the official SW_064e "3/3" stat-set enchantment,
            // shuffled into the deck through the normal shuffle block.
            Add(64712, "SW_064", card =>
            {
                if (card.Name != "Northshire Farmer" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_064");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion beast || beast.Zone != c.BoardZone || !beast.Card.IsRace(Race.BEAST)) return;
                        for (int i = 0; i < 3; i++)
                        {
                            var copy = Entity.FromCard(c, beast.Card, new EntityData
                            {
                                [GameTag.DISPLAYED_CREATOR] = s.Id
                            });
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_064e"), (IPlayable)s, copy);
                            Generic.ShuffleIntoDeck(c, (IPlayable)s, copy, revealGenerated: true);
                        }
                    })
                };
            });
            Add(66378, "SW_064e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Raised in a Barn")
                    throw new InvalidOperationException("Unexpected enchantment: SW_064e");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(3)) };
            });

            // SW_073 Cheesemonger — 4-mana 3/6 Neutral Rare: Whenever your opponent casts a spell, add a random
            // spell with the same Cost to your hand. The ENEMY CAST_SPELL trigger reads the cast spell's current
            // Cost, samples the random-card Hand pool for spells of that exact Cost, and delivers one to hand.
            Add(64721, "SW_073", card =>
            {
                if (card.Name != "Cheesemonger" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_073");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        Condition = new SelfCondition(p => p is Spell),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is not Spell cast) return;
                            int cost = cast.Cost;
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                                .Where(spell => spell.Type == CardType.SPELL && spell.Cost == cost).ToArray();
                            if (pool.Length == 0) return;
                            var pick = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                            if (pool.Length > 1) g.OnRandomHappened(true);
                            var added = Entity.FromCard(c, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                            Generic.AddHandPhase(c, added);
                        })
                    }
                };
            });

            // SW_003 Runed Mithril Rod — 5-mana 0/2 Warlock weapon: After you draw 4 cards, reduce the Cost of
            // cards in your hand by (1). Lose 1 Durability. The weapon's friendly DRAW trigger counts actual draws
            // on the weapon entity; every fourth draw attaches the printed SW_003e cost enchantment to every card
            // in hand, resets the counter and spends one Durability (weapon.Damage is the durability-loss counter).
            Add(63677, "SW_003", card =>
            {
                if (card.Name != "Runed Mithril Rod" || card.Type != CardType.WEAPON || card.Class != CardClass.WARLOCK ||
                    card.Cost != 5 || card.ATK != 0 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_003");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (c.Hero.Weapon is not Weapon weapon || weapon.Card.Id != "SW_003"
                                || weapon.Durability <= 0) return;
                            int drawn = weapon[RodDrawCounter] + 1;
                            if (drawn < 4)
                            {
                                weapon[RodDrawCounter] = drawn;
                                return;
                            }
                            weapon[RodDrawCounter] = 0;
                            foreach (var card in c.HandZone.ToArray())
                                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_003e"), weapon, card);
                            weapon.Damage++;
                        })
                    }
                };
            });
            Add(63678, "SW_003e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Enchanting Dust")
                    throw new InvalidOperationException("Unexpected enchantment: SW_003e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

        // SW_418 SI:7 Skulker 鈥?2-mana 2/2 Neutral with printed Stealth:
            // Battlecry: The next card you draw costs (1) less. The controller enchantment SW_418e2 carries a
            // one-shot friendly DRAW trigger that attaches the printed SW_418e "Secret Intel" cost reduction to the
            // first card drawn after the Battlecry.
            Add(64166, "SW_418", card =>
            {
                if (card.Name != "SI:7 Skulker" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 2 || (int)card.Set != 1578 ||
                    card[GameTag.STEALTH] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_418");
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("SW_418e2", EntityType.CONTROLLER)
                };
            });
            Add(65548, "SW_418e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Spy Stuff")
                    throw new InvalidOperationException("Unexpected enchantment: SW_418e2");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is IPlayable drawn)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_418e"), (IPlayable)s, drawn);
                        })
                    }
                };
            });
            Add(64684, "SW_418e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Secret Intel")
                    throw new InvalidOperationException("Unexpected enchantment: SW_418e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // SW_457 Leatherworking Kit 鈥?1-mana 0/3 Hunter weapon:
            // After three friendly Beasts die, draw a Beast and give it +1/+1. Lose 1 Durability. The weapon's
            // friendly-minion DEATH trigger counts Beast deaths on the weapon entity; every third Beast death draws
            // one Beast from the deck (attaching the printed SW_457e +1/+1) and spends one Durability.
            Add(64964, "SW_457", card =>
            {
                if (card.Name != "Leatherworking Kit" || card.Type != CardType.WEAPON || card.Class != CardClass.HUNTER ||
                    card.Cost != 1 || card.ATK != 0 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_457");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        Condition = new SelfCondition(p => p is Minion m && m.Card.IsRace(Race.BEAST)),
                        SingleTask = new CustomTask(LeatherworkingKit)
                    }
                };
            });
            Add(71220, "SW_457e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Reinforced Hide")
                    throw new InvalidOperationException("Unexpected enchantment: SW_457e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // DED_508 Proving Grounds 鈥?6-mana Demon Hunter Rare spell: Summon two minions from your deck. They
            // fight! RecruitTask pulls two random deck minions and puts the summoned bodies on the stack; each then
            // deals its Attack damage to the other through the shared damage pipeline before deaths settle.
            Add(65610, "DED_508", card =>
            {
                if (card.Name != "Proving Grounds" || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_508");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new RecruitTask(2, addToStack: true),
                        new CustomTask(ProvingGroundsFight))
                };
            });

            // DED_500 Wealth Redistributor 鈥?5-mana 2/8 Paladin Pirate with Taunt (printed tag):
            // Battlecry: Swap the Attack of the highest and lowest Attack minion. Both sides' living minions are
            // considered; the highest-Attack minion receives the lowest Attack and vice versa through the printed
            // DED_500e "Redistributed" SET-Attack enchantment. Equal extreme values are a no-op.
            Add(65579, "DED_500", card =>
            {
                if (card.Name != "Wealth Redistributor" || card.Type != CardType.MINION || card.Class != CardClass.PALADIN ||
                    card.Cost != 5 || card.ATK != 2 || card.Health != 8 || (int)card.Set != 1578 ||
                    card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DED_500");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var minions = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => !m.IsDead).ToArray();
                        if (minions.Length < 2) return;
                        int highest = minions.Max(m => m.AttackDamage);
                        int lowest = minions.Min(m => m.AttackDamage);
                        if (highest == lowest) return;
                        var high = minions.First(m => m.AttackDamage == highest);
                        var low = minions.First(m => m.AttackDamage == lowest);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DED_500e"), (IPlayable)s, high, lowest);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DED_500e"), (IPlayable)s, low, highest);
                    })
                };
            });
            Add(71178, "DED_500e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Redistributed")
                    throw new InvalidOperationException("Unexpected enchantment: DED_500e");
                // ATK SET through the typed ATK attr (script-tag value), like RLK_711e / ULDA_009e.
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } };
            });

            // DED_514 Copycat 鈥?3-mana 3/4 Priest Beast:
            // Battlecry: Add a copy of the next card your opponent plays to your hand. The controller enchantment
            // DED_514e carries a one-shot ENEMY PLAY_CARD trigger that copies the played card into the controller's
            // hand through the shared Copy routine.
            Add(65678, "DED_514", card =>
            {
                if (card.Name != "Copycat" || card.Type != CardType.MINION || card.Class != CardClass.PRIEST ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_514");
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("DED_514e", EntityType.CONTROLLER)
                };
            });
            Add(66341, "DED_514e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Copycat")
                    throw new InvalidOperationException("Unexpected enchantment: DED_514e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is IPlayable played)
                                Generic.Copy(c, s, played, Zone.HAND);
                        })
                    }
                };
            });

            // DED_001 Druid of the Reef 鈥?1-mana 1/1 Druid Common Choose One minion. The two option minions carry
            // the transform scripts (EX1_165 pattern): Shark Form becomes the printed DED_001at 3/1 Rush, Sea Turtle
            // Form becomes DED_001bt 1/3 Taunt, and the parent's own script (Choose Both) becomes DED_001c 3/3 with
            // both keywords. All five printed cards are registered so the option definitions load.
            Add(65580, "DED_001", card =>
            {
                if (card.Name != "Druid of the Reef" || card.Type != CardType.MINION || card.Class != CardClass.DRUID ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 1 || (int)card.Set != 1578 ||
                    !card.ChooseOne || card[GameTag.CHOOSE_ONE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DED_001");
                card.Power = new Power { PowerTask = new TransformTask("DED_001c", EntityType.SOURCE) };
            });
            Add(65581, "DED_001a", card =>
            {
                if (card.Name != "Shark Form" || card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 3 ||
                    card.Health != 1 || card.Collectible || card[GameTag.RUSH] != 1)
                    throw new InvalidOperationException("Unexpected option card: DED_001a");
                card.Power = new Power { PowerTask = new TransformTask("DED_001at", EntityType.SOURCE) };
            });
            Add(65582, "DED_001b", card =>
            {
                if (card.Name != "Sea Turtle Form" || card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 1 ||
                    card.Health != 3 || card.Collectible || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected option card: DED_001b");
                card.Power = new Power { PowerTask = new TransformTask("DED_001bt", EntityType.SOURCE) };
            });
            Add(65586, "DED_001at", card =>
            {
                if (card.Name != "Druid of the Reef" || card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 3 ||
                    card.Health != 1 || card.Collectible || card[GameTag.RUSH] != 1)
                    throw new InvalidOperationException("Unexpected form card: DED_001at");
            });
            Add(65587, "DED_001bt", card =>
            {
                if (card.Name != "Druid of the Reef" || card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 1 ||
                    card.Health != 3 || card.Collectible || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected form card: DED_001bt");
            });
            Add(65588, "DED_001c", card =>
            {
                if (card.Name != "Druid of the Reef" || card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 3 ||
                    card.Health != 3 || card.Collectible || card[GameTag.RUSH] != 1 || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected form card: DED_001c");
            });

            // DED_511 Suckerhook 鈥?4-mana 3/6 Shaman Pirate:
            // At the end of your turn, transform your weapon into one that costs (1) more. The end-of-turn trigger
            // samples the controller's random-weapon pool for weapons costing exactly one more than the equipped
            // weapon and transforms that weapon entity in place (Generic.ChangeEntityBlock, the TinyPal pattern).
            Add(65655, "DED_511", card =>
            {
                if (card.Name != "Suckerhook" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_511");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (c.Hero.Weapon is not Weapon weapon || weapon.Card.Cost >= 9) return;
                            int targetCost = weapon.Cost + 1;
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                                .Where(card => card.Type == CardType.WEAPON && card.Cost == targetCost).ToArray();
                            if (pool.Length == 0) return;
                            var pick = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                            if (pool.Length > 1) g.OnRandomHappened(true);
                            Generic.ChangeEntityBlock(c, weapon, pick, false);
                        })
                    }
                };
            });

            // DED_503 Shadowblade Slinger 鈥?1-mana 2/1 Warlock Common Pirate:
            // Battlecry: If you've taken damage this turn, deal that much to an enemy minion. Hero.DamageTakenThisTurn
            // records the actual damage the hero took this turn; the target requirement is only offered while the
            // condition holds (BAR_040 targeting-availability pattern), so without damage the Slinger plays untargeted.
            Add(65604, "DED_503", card =>
            {
                if (card.Name != "Shadowblade Slinger" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 1 || card.ATK != 2 || card.Health != 1 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_503");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.TargetingAvailabilityPredicate = (c, _) => c.Hero.DamageTakenThisTurn > 0;
                card.SourceTargetingPredicate = (source, _) => source.Controller.Hero.DamageTakenThisTurn > 0;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int damage = c.Hero.DamageTakenThisTurn;
                        if (damage <= 0 || t is not Minion victim || victim.Controller != c.Opponent) return;
                        new DamageTask(damage, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // DED_506 Need for Greed 鈥?5-mana Demon Hunter Common spell with Tradeable (printed tag):
            // Draw 3 cards. If drawn this turn, this costs (3). The hand-entry history tells whether this very entity
            // was drawn during the current turn (the Keli'dan pattern); AdaptiveCostEffect SETs the cost to 3 then.
            Add(65608, "DED_506", card =>
            {
                if (card.Name != "Need for Greed" || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 5 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DED_506");
                card.Power = new Power
                {
                    PowerTask = new DrawTask(3),
                    Aura = new AdaptiveCostEffect(p => 3, EffectOperator.SET, new SelfCondition(DrawnThisTurn))
                };
            });

            // DED_517 Arcane Overflow 鈥?5-mana Mage Rare spell:
            // Deal $8 damage to an enemy minion. Summon a Remnant with stats equal to the excess damage. Excess is
            // the resolved spell damage minus the target's Health before the hit, only when the target actually dies
            // (a shielded/immune/surviving target produces no excess and no Remnant). The printed DED_517t Arcane
            // Remnant token is summoned with both stats set to the excess through EntityData.
            Add(65684, "DED_517", card =>
            {
                if (card.Name != "Arcane Overflow" || card.Type != CardType.SPELL || card.Class != CardClass.MAGE ||
                    card.Cost != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_517");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        int amount = SpellDamageRules.Amount((IPlayable)s, 8);
                        int healthBefore = target.Health;
                        bool prevented = target.HasDivineShield || target.IsImmune;
                        new DamageTask(8, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        bool died = target.ToBeDestroyed || target.Health <= 0
                            || target.Zone != target.Controller.BoardZone;
                        int excess = !prevented && died ? Math.Max(0, amount - healthBefore) : 0;
                        if (excess <= 0 || c.BoardZone.IsFull) return;
                        var remnant = (Minion)Entity.FromCard(c, Cards.FromId("DED_517t"), new EntityData
                        {
                            [GameTag.ATK] = excess, [GameTag.HEALTH] = excess, [GameTag.DISPLAYED_CREATOR] = s.Id
                        });
                        remnant.AttackDamage = excess;
                        remnant.BaseHealth = excess;
                        Generic.SummonBlock(g, remnant, -1, (IPlayable)s);
                    })
                };
            });
            Add(69499, "DED_517t", card =>
            {
                if (card.Name != "Arcane Remnant" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 1 || card.Collectible ||
                    !card.IsRace(Race.ELEMENTAL))
                    throw new InvalidOperationException("Unexpected token card: DED_517t");
            });

            // SW_081 Varian, King of Stormwind 鈥?8-mana 7/7 Neutral Legendary:
            // Battlecry: Draw a Rush minion to gain Rush. Repeat for Taunt and Divine Shield. Each keyword looks for
            // a matching minion in the deck (shared filtered DrawFromDeck); when one is drawn Varian gains that
            // keyword through SetGameTagTask, and a missing category simply draws nothing.
            Add(64729, "SW_081", card =>
            {
                if (card.Name != "Varian, King of Stormwind" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 8 || card.ATK != 7 || card.Health != 7 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_081");
                card.Power = new Power { PowerTask = new CustomTask(VarianBattlecry) };
            });

            // SW_085 Dark Alley Pact 鈥?4-mana Warlock Rare Shadow spell:
            // Summon a Fiend with Taunt and stats equal to your hand size. The printed SW_085t Fiend token is
            // summoned with Attack and Health both set to the number of cards in hand when the spell resolves
            // (the spell itself has already left the hand). The token is registered here as a Warlock Demon.
            Add(64894, "SW_085", card =>
            {
                if (card.Name != "Dark Alley Pact" || card.Type != CardType.SPELL || card.Class != CardClass.WARLOCK ||
                    card.Cost != 4 || (int)card.Set != 1578 || card[GameTag.SPELL_SCHOOL] != 6)
                    throw new InvalidOperationException("Unexpected printed card: SW_085");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BoardZone.IsFull) return;
                        int n = c.HandZone.Count;
                        var fiend = (Minion)Entity.FromCard(c, Cards.FromId("SW_085t"), new EntityData
                        {
                            [GameTag.ATK] = n, [GameTag.HEALTH] = n, [GameTag.DISPLAYED_CREATOR] = s.Id
                        });
                        fiend.AttackDamage = n;
                        fiend.BaseHealth = n;
                        Generic.SummonBlock(g, fiend, -1, (IPlayable)s);
                    })
                };
            });
            Add(67810, "SW_085t", card =>
            {
                if (card.Name != "Fiend" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 1 || card.Collectible || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected token card: SW_085t");
            });

            // DED_009 Doggie Biscuit 鈥?2-mana Hunter Rare spell with Tradeable (printed tag):
            // Give a minion +2/+3. After you Trade this, give a friendly minion Rush. The printed DED_009e
            // "Good Doggie!" enchantment handles the stat buff; the registered trade effect gives one random
            // friendly minion Rush after the trade completes.
            Add(65603, "DED_009", card =>
            {
                if (card.Name != "Doggie Biscuit" || card.Type != CardType.SPELL || card.Class != CardClass.HUNTER ||
                    card.Cost != 2 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DED_009");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DED_009e", EntityType.TARGET) };
                TradeCardTask.RegisterTradeEffect(card, GiveFriendlyMinionRush);
            });
            Add(66653, "DED_009e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Good Doggie!")
                    throw new InvalidOperationException("Unexpected enchantment: DED_009e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)) };
            });

            // DED_512 Amulet of Undying 鈥?3-mana Priest Common Shadow spell with Tradeable (printed tag):
            // Resurrect @ friendly Deathrattle minions. (Upgrades when Traded!) The base count is one and each
            // completed trade increments the printed @ count on the same card entity (the registered trade effect);
            // playing it resurrects that many random friendly Deathrattle minions through the shared recorded-death
            // resurrection helpers (PickDeathrattles / SummonRecordedDeath).
            Add(65676, "DED_512", card =>
            {
                if (card.Name != "Amulet of Undying" || card.Type != CardType.SPELL || card.Class != CardClass.PRIEST ||
                    card.Cost != 3 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1 ||
                    card[GameTag.SPELL_SCHOOL] != 6)
                    throw new InvalidOperationException("Unexpected printed card: DED_512");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = 1 + ((IPlayable)s)[AmuletTradeCounter];
                        var deaths = ComplexTask.PickDeathrattles(c, count);
                        foreach (var death in deaths)
                        {
                            if (c.BoardZone.IsFull) break;
                            ComplexTask.SummonRecordedDeath(c, s, death);
                        }
                    })
                };
                TradeCardTask.RegisterTradeEffect(card, (c, source) =>
                    source[AmuletTradeCounter] = source[AmuletTradeCounter] + 1);
            });

            // DED_502 Righteous Defense 鈥?3-mana Paladin Rare spell:
            // Set a minion's stats to 1/1. Give the stats it lost to a random minion in your hand. The printed
            // DED_502e "Justified" enchantment SETs Attack and maximum Health to 1; the positive Attack/Health the
            // target lost are transferred as +X/+Y (script-tag DED_502e2 "Light's Favored", RLK_711e pattern) to
            // one random minion in the controller's hand.
            Add(65591, "DED_502", card =>
            {
                if (card.Name != "Righteous Defense" || card.Type != CardType.SPELL || card.Class != CardClass.PALADIN ||
                    card.Cost != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_502");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        int attackBefore = target.AttackDamage;
                        int healthBefore = target.Health;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DED_502e"), (IPlayable)s, target);
                        int lostAttack = Math.Max(0, attackBefore - 1);
                        int lostHealth = Math.Max(0, healthBefore - 1);
                        if (lostAttack == 0 && lostHealth == 0) return;
                        var handMinions = c.HandZone.OfType<Minion>().ToArray();
                        if (handMinions.Length == 0) return;
                        var pick = handMinions.Length == 1 ? handMinions[0] : handMinions[g.Random.Next(handMinions.Length)];
                        if (handMinions.Length > 1) g.OnRandomHappened(true);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DED_502e2"), (IPlayable)s, pick,
                            lostAttack, lostHealth);
                    })
                };
            });
            Add(65592, "DED_502e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Justified")
                    throw new InvalidOperationException("Unexpected enchantment: DED_502e");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) };
            });
            Add(65595, "DED_502e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Light's Favored")
                    throw new InvalidOperationException("Unexpected enchantment: DED_502e2");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true }
                };
            });

            // SW_074 Nobleman 鈥?3-mana 2/3 Neutral Rare: Battlecry: Create a Golden copy of a random card in your
            // hand. One random card still in hand is copied into the same hand through the shared Copy routine;
            // the copy carries the PREMIUM (golden) tag and the original stays in hand.
            Add(64722, "SW_074", card =>
            {
                if (card.Name != "Nobleman" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_074");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var hand = c.HandZone.ToArray();
                        if (hand.Length == 0) return;
                        var pick = hand.Length == 1 ? hand[0] : hand[g.Random.Next(hand.Length)];
                        if (hand.Length > 1) g.OnRandomHappened(true);
                        var copy = Generic.Copy(c, s, pick, Zone.HAND);
                        if (copy != null) copy[GameTag.PREMIUM] = 1;
                    })
                };
            });

            // ============================================================ SEVENTH SLICE (ROUND 11)

            // DED_005 Parrrley — 1-mana Rogue Rare spell: Swap this for a card in your opponent's deck.
            // One random card is removed from the opponent's deck and a copy enters the controller's hand; a fresh
            // Parrrley is shuffled into the opponent's deck. An empty opponent deck leaves the spell with no swap.
            Add(65598, "DED_005", card =>
            {
                if (card.Name != "Parrrley" || card.Type != CardType.SPELL || card.Class != CardClass.ROGUE ||
                    card.Cost != 1 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_005");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var deck = c.Opponent.DeckZone.ToArray();
                        if (deck.Length == 0) return;
                        var stolen = deck.Length == 1 ? deck[0] : deck[g.Random.Next(deck.Length)];
                        if (deck.Length > 1) g.OnRandomHappened(true);
                        c.Opponent.DeckZone.Remove(stolen);
                        var taken = Entity.FromCard(c, stolen.Card,
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.AddHandPhase(c, taken);
                        var swappedIn = Entity.FromCard(c.Opponent, Cards.FromId("DED_005"),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.ShuffleIntoDeck(c.Opponent, s, swappedIn, revealGenerated: true);
                    })
                };
            });

            // SW_321 Aimed Shot — 3-mana Hunter Common spell: Deal $3 damage. Your next Hero Power deals
            // 2 more damage. The printed SW_321e "Aiming" enchantment is the same HEROPOWER_DAMAGE +2 rider used by
            // Daring Fire-Eater (TRL_390e2), consumed by the next hero power use (INSPIRE RemoveAfterTriggered); the
            // printed card carries no TAG_ONE_TURN_EFFECT so the rider persists until that next hero power.
            Add(64631, "SW_321", card =>
            {
                if (card.Name != "Aimed Shot" || card.Type != CardType.SPELL || card.Class != CardClass.HUNTER ||
                    card.Cost != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_321");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, spellDmg: true),
                        new AddEnchantmentTask("SW_321e", EntityType.HERO))
                };
            });
            Add(64632, "SW_321e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Aiming")
                    throw new InvalidOperationException("Unexpected enchantment: SW_321e");
                card.Power = new Power
                {
                    Enchant = new Enchant(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 2),
                    Trigger = new Trigger(TriggerType.INSPIRE)
                    {
                        SingleTask = RemoveEnchantmentTask.Task,
                        RemoveAfterTriggered = true
                    }
                };
            });

            // SW_112 Prestor's Pyromancer — 2-mana 2/3 Mage Common: Battlecry: Your next Fire spell has Spell
            // Damage +2. The printed SW_112e controller enchantment listens for the next friendly Fire spell
            // (school 2) with a one-shot CAST_SPELL trigger (fires before the spell body) and attaches the printed
            // SW_112e2 SPELLPOWER +2 enchantment to that spell; non-Fire spells neither benefit nor consume it.
            Add(64436, "SW_112", card =>
            {
                if (card.Name != "Prestor's Pyromancer" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_112");
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("SW_112e", EntityType.CONTROLLER)
                };
            });
            Add(64437, "SW_112e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Burning Hot!")
                    throw new InvalidOperationException("Unexpected enchantment: SW_112e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 2),
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Spell spell)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_112e2"), (IPlayable)s, spell);
                        })
                    }
                };
            });
            Add(66298, "SW_112e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Burning Hot!" ||
                    card[GameTag.CANT_BE_SILENCED] != 1)
                    throw new InvalidOperationException("Unexpected enchantment: SW_112e2");
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2))
                };
            });

            // SW_114 Overdraft — 1-mana Shaman Epic spell with Tradeable (printed tag):
            // Unlock your Overloaded Mana Crystals to deal that much damage. Both locked and still-owed overloaded
            // crystals count; unlocking clears both controller tags (the Lava Shock rule) before the spell damage is
            // dealt to any target (Spell Damage applies, matching the printed AFFECTED_BY_SPELL_POWER tag).
            Add(64773, "SW_114", card =>
            {
                if (card.Name != "Overdraft" || card.Type != CardType.SPELL || card.Class != CardClass.SHAMAN ||
                    card.Cost != 1 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_114");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int amount = c.OverloadLocked + c.OverloadOwed;
                        c.OverloadLocked = 0;
                        c.OverloadOwed = 0;
                        if (amount > 0)
                            new DamageTask(amount, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                    })
                };
            });

            // DED_513 Defias Leper — 2-mana 3/2 Priest Common: Battlecry: If you're holding a Shadow spell, deal 2
            // damage. The optional target arrow only appears while a Shadow spell (school 6) is in hand (the BAR_040
            // targeting-availability pattern); with the condition met, 2 fixed damage is dealt to the chosen target.
            Add(65677, "DED_513", card =>
            {
                if (card.Name != "Defias Leper" || card.Type != CardType.MINION || card.Class != CardClass.PRIEST ||
                    card.Cost != 2 || card.ATK != 3 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_513");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.TargetingAvailabilityPredicate = (c, _) => HoldingShadowSpell(c);
                card.SourceTargetingPredicate = (source, _) => HoldingShadowSpell(source.Controller);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t == null || !HoldingShadowSpell(c)) return;
                        new DamageTask(2, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // DED_515 Grey Sage Parrot — 6-mana 4/5 Mage Common:
            // Battlecry: Repeat the last spell you've cast that costs (6) or more. Completed player spell casts are
            // read from HistoryFacts; the most recent one whose printed Cost is at least 6 is re-cast through the
            // shared automatic spell-cast PlayTask (random legal targets when the spell needs one).
            Add(65682, "DED_515", card =>
            {
                if (card.Name != "Grey Sage Parrot" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 6 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_515");
                card.Power = new Power { PowerTask = new CustomTask(RepeatLastBigSpell) };
            });

            // DED_509 Brilliant Macaw — 3-mana 3/3 Shaman Common:
            // Battlecry: Repeat the last Battlecry you played. Completed plays are read from HistoryFacts; the most
            // recent earlier friendly Battlecry minion's PowerTask is executed again with the Macaw as its source.
            Add(65619, "DED_509", card =>
            {
                if (card.Name != "Brilliant Macaw" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_509");
                card.Power = new Power { PowerTask = new CustomTask(RepeatLastBattlecry) };
            });

            // SW_115 Bolner Hammerbeak — 2-mana 1/4 Shaman Legendary:
            // After you play a Battlecry minion, repeat the first Battlecry played this turn. AFTER_PLAY_CARD sees
            // every committed friendly card; a Battlecry minion (printed BATTLECRY tag; Bolner lacks it) triggers the
            // replay of the earliest Battlecry minion play recorded this turn, using Bolner as the replay source.
            Add(64774, "SW_115", card =>
            {
                if (card.Name != "Bolner Hammerbeak" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 2 || card.ATK != 1 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_115");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.Card[GameTag.BATTLECRY] != 0),
                        SingleTask = new CustomTask(RepeatFirstBattlecryThisTurn)
                    }
                };
            });

            // SW_059 Deeprun Engineer — 2-mana 1/2 Neutral Common:
            // Battlecry: Discover a Mech. It costs (1) less. Three distinct Mech offers come from the random Hand
            // pool; the chosen offer is moved from the Discover set-aside into hand and receives the printed SW_059e
            // "Engineered" cost reduction.
            Add(64707, "SW_059", card =>
            {
                if (card.Name != "Deeprun Engineer" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 1 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_059");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/SW_059/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                        {
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                                .Where(offer => offer.Type == CardType.MINION && offer.IsRace(Race.MECHANICAL)).ToArray();
                            if (pool.Length == 0) return Array.Empty<Card>();
                            var offers = pool.Length <= 3 ? pool : pool.ChooseNElements(3, g.Random);
                            if (pool.Length > 3) g.OnRandomHappened(true);
                            return offers;
                        }),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            var card = c.SetasideZone.Remove(chosen);
                            if (card == null) return;
                            Generic.AddHandPhase(c, card);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_059e"), (IPlayable)s, card);
                        }))
                };
            });
            Add(71168, "SW_059e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Engineered")
                    throw new InvalidOperationException("Unexpected enchantment: SW_059e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // SW_049 Blessed Goods — 1-mana Paladin Common Holy spell:
            // Discover a Secret, weapon, or Divine Shield minion. Three distinct offers are drawn from the union of
            // Secret spells, weapons and Divine-Shield minions in the random Hand pool; the chosen card enters hand.
            Add(64661, "SW_049", card =>
            {
                if (card.Name != "Blessed Goods" || card.Type != CardType.SPELL || card.Class != CardClass.PALADIN ||
                    card.Cost != 1 || (int)card.Set != 1578 || card[GameTag.SPELL_SCHOOL] != 5)
                    throw new InvalidOperationException("Unexpected printed card: SW_049");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/SW_049/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                        {
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                                .Where(offer => offer.Type == CardType.WEAPON
                                    || offer.Type == CardType.SPELL && offer.IsSecret
                                    || offer.Type == CardType.MINION && offer.DivineShield).ToArray();
                            if (pool.Length == 0) return Array.Empty<Card>();
                            var offers = pool.Length <= 3 ? pool : pool.ChooseNElements(3, g.Random);
                            if (pool.Length > 3) g.OnRandomHappened(true);
                            return offers;
                        }),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            var card = c.SetasideZone.Remove(chosen);
                            if (card != null) Generic.AddHandPhase(c, card);
                        }))
                };
            });

            // SW_077 Stockades Prisoner — 2-mana 5/4 Neutral Epic: Starts Dormant. After you play 3 cards, this
            // awakens. The printed SW_077e "Locked Up" condition helper is the Dormant condition enchantment; its
            // friendly AFTER_PLAY_CARD trigger counts subsequent friendly card plays on the helper entity (ignoring
            // the Prisoner's own play) and awakens the parent through DormantRules.Awaken on the third.
            Add(64725, "SW_077", card =>
            {
                if (card.Name != "Stockades Prisoner" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 5 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_077");
                card.Dormant = new DormantDefinition(null, "SW_077e");
            });
            Add(71353, "SW_077e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Locked Up")
                    throw new InvalidOperationException("Unexpected enchantment: SW_077e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(StockadesPrisonerCount)
                    }
                };
            });

            // ============================================================ NINTH SLICE (ROUND 13)

            // SW_109 Clumsy Courier — 7-mana 4/5 Mage Epic: Battlecry: Cast the highest Cost spell from your hand.
            // The highest current-Cost spell in hand (random among ties) is cast through the shared automatic spell
            // PlayTask (random legal target when the spell needs one); the spell leaves the hand as part of the cast.
            Add(64433, "SW_109", card =>
            {
                if (card.Name != "Clumsy Courier" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 7 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_109");
                card.Power = new Power { PowerTask = new CustomTask(ClumsyCourierBattlecry) };
            });

            // DED_003 Jerry Rig Carpenter — 2-mana 2/1 Druid Rare: Battlecry: Draw a Choose One spell and split it.
            // The drawn Choose One spell is replaced in hand by its two printed option cards (ChooseOneOptions.Resolve,
            // then each option enters hand through the normal hand-entry phase); no Choose One spell in the deck is a
            // clean no-op.
            Add(65584, "DED_003", card =>
            {
                if (card.Name != "Jerry Rig Carpenter" || card.Type != CardType.MINION || card.Class != CardClass.DRUID ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 1 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_003");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int before = c.HandZone.Count;
                        ComplexTask.DrawFromDeck(1, new SelfCondition(p =>
                            p.Card.Type == CardType.SPELL && p.Card.ChooseOne)).Process(g, c, s, t, stack);
                        if (c.HandZone.Count <= before) return;
                        var drawn = c.HandZone[c.HandZone.Count - 1];
                        if (drawn.Card.Type != CardType.SPELL || !drawn.Card.ChooseOne) return;
                        var options = ChooseOneOptions.Resolve(drawn.Card);
                        if (options == null || options.Length == 0) return;
                        c.HandZone.Remove(drawn);
                        c.GraveyardZone.Add(drawn);
                        foreach (var option in options)
                        {
                            var copy = Entity.FromCard(c, option, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                            Generic.AddHandPhase(c, copy);
                        }
                    })
                };
            });

            // SW_113 Grand Magus Antonidas — 8-mana 6/6 Mage Legendary:
            // Battlecry: If you've cast a Fire spell on each of your last three turns, cast 3 Fireballs at random
            // enemies. Completed player Fire-spell casts (school 2) and the controller's own turn-start facts drive
            // the three-turn condition; each Fireball copy is automatic-cast at a random living enemy character.
            Add(64438, "SW_113", card =>
            {
                if (card.Name != "Grand Magus Antonidas" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 8 || card.ATK != 6 || card.Health != 6 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_113");
                card.Power = new Power { PowerTask = new CustomTask(AntonidasBattlecry) };
            });

            // SW_044 Jace Darkweaver — 8-mana 7/5 Demon Hunter Legendary:
            // Battlecry: Cast all Fel spells you've played this game (targets enemies if possible). Every completed
            // player Fel-spell cast (school 7) is replayed in original cast order through automatic spell casts;
            // targeted spells choose a random legal enemy first, falling back to any legal target only when no
            // enemy target is available.
            Add(64397, "SW_044", card =>
            {
                if (card.Name != "Jace Darkweaver" || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 8 || card.ATK != 7 || card.Health != 5 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_044");
                card.Power = new Power { PowerTask = new CustomTask(JaceDarkweaverBattlecry) };
            });

            // SW_087 Dreaded Mount — 3-mana Warlock Rare spell: Give a minion +1/+1. When it dies, summon an endless
            // Dreadsteed. The printed SW_087e "On a Dreadsteed" enchantment carries +1/+1 and a Deathrattle that
            // summons the printed SW_087t Tamsin's Dreadsteed (1/1). SW_087t's own Deathrattle attaches the printed
            // SW_087e2 "Tamsin's Dreadsteed" one-shot controller enchantment, whose EitherTurn TURN_END trigger
            // summons a fresh SW_087t at the end of that turn, making the Dreadsteed endless.
            Add(64896, "SW_087", card =>
            {
                if (card.Name != "Dreaded Mount" || card.Type != CardType.SPELL || card.Class != CardClass.WARLOCK ||
                    card.Cost != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_087");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_087e", EntityType.TARGET) };
            });
            Add(64908, "SW_087e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "On a Dreadsteed")
                    throw new InvalidOperationException("Unexpected enchantment: SW_087e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.AttackHealth_N(1)),
                    DeathrattleTask = new SummonTask("SW_087t", SummonSide.DEATHRATTLE)
                };
            });
            Add(71221, "SW_087t", card =>
            {
                if (card.Name != "Tamsin's Dreadsteed" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 4 || card.ATK != 1 || card.Health != 1 || card.Collectible || card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected token card: SW_087t");
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("SW_087e2", EntityType.CONTROLLER) };
            });
            Add(71222, "SW_087e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Tamsin's Dreadsteed")
                    throw new InvalidOperationException("Unexpected enchantment: SW_087e2");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        RemoveAfterTriggered = true,
                        SingleTask = new SummonTask("SW_087t")
                    }
                };
            });

            // SW_065 Pandaren Importer — 2-mana 1/3 Neutral Common:
            // Battlecry: Discover a spell that didn't start in your deck. Three distinct spell offers come from the
            // random Hand pool, excluding every card identity present in the controller's initial deck (DeckCards);
            // the chosen spell enters hand through the normal Discover continuation.
            Add(64713, "SW_065", card =>
            {
                if (card.Name != "Pandaren Importer" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 1 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_065");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/SW_065/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                        {
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                                .Where(offer => offer.Type == CardType.SPELL
                                    && !c.DeckCards.Any(start => start.IsSameCardAs(offer))).ToArray();
                            if (pool.Length == 0) return Array.Empty<Card>();
                            var offers = pool.Length <= 3 ? pool : pool.ChooseNElements(3, g.Random);
                            if (pool.Length > 3) g.OnRandomHappened(true);
                            return offers;
                        }),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            var card = c.SetasideZone.Remove(chosen);
                            if (card != null) Generic.AddHandPhase(c, card);
                        }))
                };
            });

            // SW_001 Celestial Ink Set — 2-mana 0/2 Mage Rare weapon:
            // After you spend 5 Mana on spells, reduce the Cost of a spell in your hand by (5). Lose 1 Durability.
            // The weapon's friendly AFTER_PLAY_CARD spell listener accumulates the paid mana of each cast spell
            // (TAG_LAST_KNOWN_COST_IN_HAND, the Fist of Ra-den cost read); when the running total reaches 5 it
            // resets, attaches the printed SW_001e2 "Inscription Discount" (-5 Cost) to one random spell in hand and
            // spends one Durability (weapon.Damage).
            Add(63673, "SW_001", card =>
            {
                if (card.Name != "Celestial Ink Set" || card.Type != CardType.WEAPON || card.Class != CardClass.MAGE ||
                    card.Cost != 2 || card.ATK != 0 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_001");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = SelfCondition.IsSpell,
                        SingleTask = new CustomTask(CelestialInkSetSpellCast)
                    }
                };
            });
            Add(63675, "SW_001e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Inscription Discount")
                    throw new InvalidOperationException("Unexpected enchantment: SW_001e2");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(5)) };
            });

            // ============================================================ TENTH SLICE (ROUND 15)

            // SW_035 Charged Call — 3-mana Shaman Rare Nature spell:
            // Discover a @-Cost minion and summon it. (Upgraded for each Overload card you played this game!)
            // The printed TAG_SCRIPT_DATA_NUM_1 is the base @ = 1; every friendly card played this game whose
            // definition carries printed Overload adds 1. Three distinct minions of exactly that Cost are offered
            // from the random Hand pool; the chosen set-aside minion is summoned directly for the controller.
            Add(64356, "SW_035", card =>
            {
                if (card.Name != "Charged Call" || card.Type != CardType.SPELL || card.Class != CardClass.SHAMAN ||
                    card.Cost != 3 || (int)card.Set != 1578 || card[GameTag.SPELL_SCHOOL] != 4 ||
                    card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_035");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/SW_035/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                        {
                            int overloadCards = g.HistoryFacts.Query.Plays().Count(f => f.ControllerId == c.Id
                                && f.DefinitionKnown && f.Definition.ReadDefinition().HasOverload);
                            int targetCost = 1 + overloadCards;
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                                .Where(offer => offer.Type == CardType.MINION && offer.Cost == targetCost).ToArray();
                            if (pool.Length == 0) return Array.Empty<Card>();
                            var offers = pool.Length <= 3 ? pool : pool.ChooseNElements(3, g.Random);
                            if (pool.Length > 3) g.OnRandomHappened(true);
                            return offers;
                        }),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            var removed = c.SetasideZone.Remove(chosen);
                            if (removed is Minion minion && !c.BoardZone.IsFull)
                                Generic.SummonBlock(g, minion, -1, s);
                            else if (removed != null)
                                removed[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                        }))
                };
            });

            // SW_440 Call of the Grave — 1-mana Priest Epic Shadow spell:
            // Discover a Deathrattle minion. If you have enough Mana to play it, trigger its Deathrattle.
            // Three distinct Deathrattle minions (printed DEATHRATTLE tag) come from the random Hand pool; the
            // chosen card enters hand, and when the controller's remaining Mana still covers its Cost the chosen
            // hand card's Deathrattle is triggered without a death (ActivateTask DEATHRATTLE fromDeath:false plus
            // any attached DeathrattleTask enchantments, the Sketchy Information rule).
            Add(64390, "SW_440", card =>
            {
                if (card.Name != "Call of the Grave" || card.Type != CardType.SPELL || card.Class != CardClass.PRIEST ||
                    card.Cost != 1 || (int)card.Set != 1578 || card[GameTag.SPELL_SCHOOL] != 6)
                    throw new InvalidOperationException("Unexpected printed card: SW_440");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/SW_440/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                        {
                            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                                .Where(offer => offer.Type == CardType.MINION && offer[GameTag.DEATHRATTLE] != 0).ToArray();
                            if (pool.Length == 0) return Array.Empty<Card>();
                            var offers = pool.Length <= 3 ? pool : pool.ChooseNElements(3, g.Random);
                            if (pool.Length > 3) g.OnRandomHappened(true);
                            return offers;
                        }),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            var card = c.SetasideZone.Remove(chosen);
                            if (card == null) return;
                            Generic.AddHandPhase(c, card);
                            if (c.RemainingMana < card.Cost || !card.HasDeathrattle) return;
                            card.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
                            if (card.AppliedEnchantments == null) return;
                            foreach (var enchantment in card.AppliedEnchantments.ToArray())
                                if (enchantment.Power?.DeathrattleTask != null)
                                    g.TaskQueue.Enqueue(enchantment.Power.DeathrattleTask, enchantment.Target.Controller,
                                        enchantment.Target, enchantment, triggerKeyword: (int)GameTag.DEATHRATTLE);
                        }))
                };
            });

            // SW_078 Lady Prestor — 6-mana 6/7 Neutral Legendary: Battlecry: Transform minions in your deck into
            // random Dragons. (They keep their original stats and Cost.) Each deck Minion is transformed in place
            // with the shared ChangeEntityBlock (same-type Minion -> Minion, so the deck entity id and position are
            // kept) into a random Dragon from the random Hand pool; the printed SW_078e "Dragon Form" enchantment
            // SETs Attack and maximum Health back to the pre-transform values via script tags and SW_078e2
            // "Dragon Cost" SETs the Cost back. Non-minion deck cards are untouched.
            Add(64726, "SW_078", card =>
            {
                if (card.Name != "Lady Prestor" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 6 || card.ATK != 6 || card.Health != 7 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_078");
                card.Power = new Power { PowerTask = new CustomTask(LadyPrestorBattlecry) };
            });
            Add(64776, "SW_078e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Dragon Form")
                    throw new InvalidOperationException("Unexpected enchantment: SW_078e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
                };
            });
            Add(66540, "SW_078e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Dragon Cost")
                    throw new InvalidOperationException("Unexpected enchantment: SW_078e2");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true }
                };
            });

            // ============================================================ TWELFTH SLICE (ROUND 17)

            // SW_311 Garrote — 2-mana Rogue Epic spell: Deal $2 damage to the enemy hero. Shuffle 3 Bleeds into your
            // deck that deal $2 more when drawn. The spell damage-deals 2 (Spell Damage applies) and shuffles three
            // printed SW_311t "Bleed" tokens (Casts When Drawn) into the controller's deck through the shared
            // AddCardTo(DECK) shuffle. Each Bleed cast when drawn reads the controller's draw counter: it deals
            // 2 + 2 * (previous Bleeds drawn this game) to the enemy hero and then increments the counter, so the
            // first three Bleeds deal 2, 4 and 6 and later Garrotes continue the same escalating sequence.
            Add(64014, "SW_311", card =>
            {
                if (card.Name != "Garrote" || card.Type != CardType.SPELL || card.Class != CardClass.ROGUE ||
                    card.Cost != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_311");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.OP_HERO, spellDmg: true),
                        new AddCardTo("SW_311t", EntityType.DECK, 3))
                };
            });
            Add(64015, "SW_311t", card =>
            {
                if (card.Name != "Bleed" || card.Type != CardType.SPELL || card.Collectible ||
                    card.Cost != 1 || card[GameTag.CASTSWHENDRAWN] != 1)
                    throw new InvalidOperationException("Unexpected token card: SW_311t");
                var bleed = new CustomTask(BleedDamage);
                card.Power = new Power { PowerTask = bleed, TopdeckTask = bleed };
            });

            // SW_069 Enthusiastic Banker — 3-mana 2/3 Neutral Rare Draenei minion:
            // At the end of your turn, store a card from your deck. Deathrattle: Add the stored cards to your hand.
            // At the controller's TURN_END one random card is removed from the deck into the controller's set-aside
            // zone and recorded on the Banker through one printed SW_069e "Safety Deposit" enchantment carrying the
            // stored entity id in TAG_SCRIPT_DATA_NUM_1 (one enchantment per stored card, so stores from several
            // turns accumulate). The Banker's Deathrattle walks those SW_069e records in order, moves each still
            // set-aside card back and adds it to the controller's hand through the normal hand-entry phase; a card
            // that already left the set-aside zone is skipped, and an empty deck stores nothing.
            Add(64717, "SW_069", card =>
            {
                if (card.Name != "Enthusiastic Banker" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_069");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask(BankerStoreCard)
                    },
                    DeathrattleTask = new CustomTask(BankerReturnStored)
                };
            });
            Add(64767, "SW_069e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Safety Deposit")
                    throw new InvalidOperationException("Unexpected enchantment: SW_069e");
                card.Power = new Power();
            });

            // DED_510 Edwin, Defias Kingpin — 4-mana 4/4 Rogue Legendary Pirate:
            // Battlecry: Draw a card. If you play it this turn, gain +2/+2 and repeat this effect.
            // The Battlecry draws one card and attaches the printed SW_069-style one-turn listener DED_510e
            // "Defias Supplies" (printed TAG_ONE_TURN_EFFECT, so the engine expires it at the end of this turn) to the
            // controller: TAG_SCRIPT_DATA_NUM_1 records the drawn card's entity id and TAG_SCRIPT_DATA_NUM_2 records
            // this Edwin's entity id. Its AFTER_PLAY_CARD trigger fires only when that exact card is played, removes
            // itself (RemoveAfterTriggered), gives Edwin +2/+2 through the printed DED_510e2 "King of the Brotherhood"
            // enchantment, draws the next card and attaches a fresh DED_510e keyed to the new card and the same Edwin.
            Add(65645, "DED_510", card =>
            {
                if (card.Name != "Edwin, Defias Kingpin" || card.Type != CardType.MINION || card.Class != CardClass.ROGUE ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_510");
                card.Power = new Power { PowerTask = new CustomTask(EdwinBattlecry) };
            });
            Add(66684, "DED_510e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Defias Supplies" ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected enchantment: DED_510e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask(EdwinSuppliesPlayed)
                    }
                };
            });
            Add(66685, "DED_510e2", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "King of the Brotherhood")
                    throw new InvalidOperationException("Unexpected enchantment: DED_510e2");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // DED_525 Goliath, Sneed's Masterpiece — 8-mana 8/8 Neutral Legendary Mech:
            // Battlecry: Fire five rockets at enemy minions that deal 2 damage each. (You pick the targets!)
            // The Battlecry is a five-step DecisionBattlecryTask recipe: each rocket is one
            // SelectEntityThenContinueTask over the enemy board's minions followed by a 2-damage hit on the selected
            // minion with death processing between rockets (the Fetid Devourer / Dread Leviathan repeated-pick
            // pattern). A dead minion leaves the selector for later rockets; each rocket is a separate choice so the
            // player may pile several rockets onto the same surviving minion.
            Add(65705, "DED_525", card =>
            {
                if (card.Name != "Goliath, Sneed's Masterpiece" || card.Type != CardType.MINION ||
                    card.Class != CardClass.NEUTRAL || card.Cost != 8 || card.ATK != 8 || card.Health != 8 ||
                    (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: DED_525");
                var steps = new List<ISimpleTask>();
                for (int i = 0; i < 5; i++)
                {
                    steps.Add(new SelectEntityThenContinueTask(
                        new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, cardType: CardType.MINION)));
                    steps.Add(RocketHit());
                }
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/DED_525/v1", steps.ToArray())
                };
            });

            // SW_079 Flightmaster Dungar — 3-mana 3/3 Neutral Legendary:
            // Battlecry: Choose a flightpath and go Dormant. Awaken with a bonus when you complete it!
            // The printed SW_079t "Westfall" (1 turn), SW_079t2 "Ironforge" (3 turns) and SW_079t3 "Eastern
            // Plaguelands" (5 turns) are the three flightpath choices; the printed SW_079e4/e5/e6 "… Flight"
            // enchantments (DORMANT_AWAKEN_CONDITION_ENCHANT, printed turn counts 1/3/5) are the matching Dormant
            // condition helpers. Dungar enters play through a default Westfall DormantDefinition and its Battlecry
            // presents the three flightpaths as a suspendable choice; the chosen path is recorded in a private tag
            // and DormantRules.Make re-arms the sleep with that path's turn count and helper. The single onAwaken
            // task reads the recorded path: Westfall summons one random 2/2 Adventurer from the eight official
            // WC_034t–WC_034t8 bonus-keyword tokens, Ironforge restores 10 Health to the hero, and Eastern
            // Plaguelands deals 12 damage randomly split among enemies (twelve 1-damage SplitHits).
            Add(64727, "SW_079", card =>
            {
                if (card.Name != "Flightmaster Dungar" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_079");
                card.Dormant = new DormantDefinition(1, "SW_079e4", onAwaken: new CustomTask(DungarAwaken));
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/SW_079/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) => new[]
                        {
                            Cards.FromId("SW_079t"), Cards.FromId("SW_079t2"), Cards.FromId("SW_079t3")
                        }),
                        new CustomTask(DungarChooseFlight))
                };
            });
            Add(64917, "SW_079t", card =>
            {
                if (card.Name != "Westfall" || card.Type != CardType.SPELL || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_079t");
                card.Power = new Power();
            });
            Add(64918, "SW_079t2", card =>
            {
                if (card.Name != "Ironforge" || card.Type != CardType.SPELL || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_079t2");
                card.Power = new Power();
            });
            Add(64919, "SW_079t3", card =>
            {
                if (card.Name != "Eastern Plaguelands" || card.Type != CardType.SPELL || card.Collectible)
                    throw new InvalidOperationException("Unexpected token card: SW_079t3");
                card.Power = new Power();
            });
            Add(70194, "SW_079e4", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Westfall Flight" ||
                    card[(GameTag)451] != 1 || card[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] != 1)
                    throw new InvalidOperationException("Unexpected Dormant condition: SW_079e4");
                card.Power = new Power();
            });
            Add(70195, "SW_079e5", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Ironforge Flight" ||
                    card[(GameTag)451] != 3 || card[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] != 1)
                    throw new InvalidOperationException("Unexpected Dormant condition: SW_079e5");
                card.Power = new Power();
            });
            Add(70196, "SW_079e6", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Name != "Plaguelands Flight" ||
                    card[(GameTag)451] != 5 || card[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] != 1)
                    throw new InvalidOperationException("Unexpected Dormant condition: SW_079e6");
                card.Power = new Power();
            });
        }

        // DED_525 Goliath rocket step: deal 2 damage to the enemy minion chosen by this selection, then resolve deaths
        // so the next rocket's selector no longer offers dead minions.
        private static ISimpleTask RocketHit() => EffectContext.Task(ctx =>
        {
            if (ctx.LastChosenEntityId == 0) return TaskState.COMPLETE;
            return ctx.RunLegacy(new CustomTask((g, c, s, t, stack) =>
            {
                if (!g.IdEntityDic.TryGetValue(ctx.LastChosenEntityId, out var entity) || entity is not Minion target
                    || target.IsDead || target.Zone != target.Controller.BoardZone) return;
                new DamageTask(2, EntityType.TARGET, spellDmg: false).Process(g, c, s, target, stack ?? new TaskStack());
                g.DeathProcessingAndAuraUpdate();
            }), ctx.LastChosenEntityId);
        });

        // SW_079 Flightmaster Dungar: resolve the chosen flightpath token, record the path on Dungar and re-arm the
        // timed Dormant definition with that flight's turns and SW_079e4/e5/e6 condition helper.
        private static void DungarChooseFlight(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null || s is not Minion dungar || dungar.Card.Id != "SW_079"
                || dungar.Zone != c.BoardZone || dungar.IsDead) return;
            string chosenId = chosen.Card.Id;
            var token = c.SetasideZone.Remove(chosen);
            if (token != null) token[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
            int path;
            int turns;
            string conditionId;
            switch (chosenId)
            {
                case "SW_079t": path = 1; turns = 1; conditionId = "SW_079e4"; break;
                case "SW_079t2": path = 2; turns = 3; conditionId = "SW_079e5"; break;
                case "SW_079t3": path = 3; turns = 5; conditionId = "SW_079e6"; break;
                default: return;
            }
            dungar[DungarFlightTag] = path;
            DormantRules.Make(dungar, turns, conditionId, (IPlayable)s);
        }

        // SW_079 Flightmaster Dungar awaken bonus, selected by the flightpath recorded at Battlecry resolution.
        private static void DungarAwaken(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion dungar || dungar.Card.Id != "SW_079") return;
            var tasks = stack ?? new TaskStack();
            switch (dungar[DungarFlightTag])
            {
                case 1: // Westfall: summon a 2/2 Adventurer with a random bonus effect
                    if (c.BoardZone.IsFull) return;
                    string adventurer = AdventurerTokens[g.Random.Next(AdventurerTokens.Length)];
                    g.OnRandomHappened(true);
                    new SummonTask(adventurer).Process(g, c, s, t, tasks);
                    break;
                case 2: // Ironforge: restore 10 Health to your hero
                    new HealTask(10, EntityType.HERO).Process(g, c, s, t, tasks);
                    break;
                case 3: // Eastern Plaguelands: deal 12 damage randomly split among enemies
                    SplitHits.Inline(g, c, s, 12, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1),
                        deathProcessing: true);
                    break;
            }
        }

        // DED_510 Edwin, Defias Kingpin: draw a card and arm the one-turn DED_510e listener keyed to that card and
        // to this Edwin.
        private static void EdwinBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion edwin) return;
            var drawn = Generic.Draw(c);
            if (drawn == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("DED_510e"), edwin, c, drawn.Id, edwin.Id);
        }

        // DED_510e Defias Supplies: when the recorded drawn card is played this turn, buff this Edwin +2/+2, draw the
        // next card and arm a fresh DED_510e for it. The one-turn enchantment expires at the end of the turn.
        private static void EdwinSuppliesPlayed(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Enchantment supplies || t is not IPlayable played) return;
            if (played.Id != supplies[GameTag.TAG_SCRIPT_DATA_NUM_1]) return;
            int edwinId = supplies[GameTag.TAG_SCRIPT_DATA_NUM_2];
            supplies.Remove();
            if (!g.IdEntityDic.TryGetValue(edwinId, out var entity) || entity is not Minion edwin
                || edwin.Zone != c.BoardZone || edwin.IsDead || edwin.Controller != c) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("DED_510e2"), edwin, edwin);
            var drawn = Generic.Draw(c);
            if (drawn == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("DED_510e"), edwin, c, drawn.Id, edwin.Id);
        }

        // SW_069 Enthusiastic Banker: at the controller's end of turn store one random deck card in set-aside and
        // record its entity id on the Banker through the printed SW_069e enchantment.
        private static void BankerStoreCard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion banker || banker.Card.Id != "SW_069" || banker.Zone != c.BoardZone || banker.IsDead) return;
            var deck = c.DeckZone.ToArray();
            if (deck.Length == 0) return;
            var stored = deck.Length == 1 ? deck[0] : deck[g.Random.Next(deck.Length)];
            if (deck.Length > 1) g.OnRandomHappened(true);
            c.DeckZone.Remove(stored);
            c.SetasideZone.Add(stored);
            // The record lives on the controller (not the Banker body) so it survives the Banker's death: the
            // printed SW_069e enchantment stores the Banker entity id in TAG_SCRIPT_DATA_NUM_1 and the stored
            // card entity id in TAG_SCRIPT_DATA_NUM_2.
            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_069e"), banker, c, banker.Id, stored.Id);
        }

        // SW_069 Enthusiastic Banker Deathrattle: return every card recorded for this Banker by a controller-side
        // SW_069e "Safety Deposit" enchantment that is still held in the controller's set-aside zone to hand.
        private static void BankerReturnStored(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion banker) return;
            var records = c.AppliedEnchantments?.Where(e => e.Card.Id == "SW_069e"
                && e[GameTag.TAG_SCRIPT_DATA_NUM_1] == banker.Id).ToArray();
            if (records == null || records.Length == 0) return;
            foreach (var record in records)
            {
                int storedId = record[GameTag.TAG_SCRIPT_DATA_NUM_2];
                record.Remove();
                if (!g.IdEntityDic.TryGetValue(storedId, out var entity) || entity is not IPlayable stored) continue;
                if (stored.Zone != c.SetasideZone) continue;
                c.SetasideZone.Remove(stored);
                Generic.AddHandPhase(c, stored);
            }
        }

        // SW_311t Bleed: when cast (including when drawn, via TopdeckTask), deal 2 + 2 per previously drawn Bleed to
        // the enemy hero, then advance the controller's Bleed draw counter.
        private static void BleedDamage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int previouslyDrawn = c[BleedDrawCounter];
            c[BleedDrawCounter] = previouslyDrawn + 1;
            new DamageTask(2 + 2 * previouslyDrawn, EntityType.OP_HERO, spellDmg: true)
                .Process(g, c, s, t, stack ?? new TaskStack());
        }

        // SW_078 Lady Prestor: transform every Minion in the controller's deck into a random Dragon, restoring its
        // original Attack, maximum Health and Cost through the printed SW_078e / SW_078e2 script-tag enchantments.
        private static void LadyPrestorBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var dragons = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                .Where(offer => offer.Type == CardType.MINION && offer.IsRace(Race.DRAGON)).ToArray();
            if (dragons.Length == 0) return;
            foreach (var minion in c.DeckZone.OfType<Minion>().ToArray())
            {
                int attack = minion.AttackDamage;
                int health = minion.Health;
                int cost = minion.Cost;
                var pick = dragons.Length == 1 ? dragons[0] : dragons[g.Random.Next(dragons.Length)];
                if (dragons.Length > 1) g.OnRandomHappened(true);
                if (Generic.ChangeEntityBlock(c, minion, pick, true) is not Minion dragon) continue;
                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_078e"), (IPlayable)s, dragon, attack, health);
                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_078e2"), (IPlayable)s, dragon, cost);
            }
        }

        // SW_109 Clumsy Courier: cast the highest current-Cost spell in hand (random among ties) automatically.
        private static void ClumsyCourierBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var spells = c.HandZone.OfType<Spell>().ToArray();
            if (spells.Length == 0) return;
            int highest = spells.Max(spell => spell.Cost);
            var candidates = spells.Where(spell => spell.Cost == highest).ToArray();
            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, s, null,
                new TaskStack { Playables = new[] { pick } });
        }

        // SW_113 Grand Magus Antonidas: check the controller's last three own turns each contain a completed player
        // Fire-spell cast (school 2); then auto-cast three Fireballs at random living enemy characters.
        private static void AntonidasBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var fireTurns = new HashSet<int>(g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown)
                .Where(f =>
                {
                    var definition = f.Definition.ReadDefinition();
                    return definition.Type == CardType.SPELL && definition[GameTag.SPELL_SCHOOL] == 2;
                })
                .Select(f => f.Turn));
            var ownTurns = g.HistoryFacts.Query.Events<TurnStartedFact>()
                .Where(f => f.ControllerId == c.Id).OrderBy(f => f.Sequence).Select(f => f.Turn).ToArray();
            if (ownTurns.Length < 3) return;
            for (int i = ownTurns.Length - 3; i < ownTurns.Length; i++)
                if (!fireTurns.Contains(ownTurns[i])) return;

            for (int i = 0; i < 3; i++)
            {
                if (g.State != State.RUNNING) break;
                var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead)
                    .Cast<ICharacter>().Append(c.Opponent.Hero).Where(e => !e.IsDead && e.Health > 0).ToArray();
                if (enemies.Length == 0) break;
                var target = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                if (enemies.Length > 1) g.OnRandomHappened(true);
                if (Entity.FromCard(c, Cards.FromId("CS2_029"), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id })
                    is not Spell fireball) continue;
                new PlayTask(PlayType.SPELL, EntityType.TARGET).Process(g, c, s, target,
                    new TaskStack { Playables = new[] { fireball } });
            }
        }

        // SW_044 Jace Darkweaver: replay every completed player Fel-spell cast (school 7) in order. Targeted spells
        // prefer a random legal enemy target; only when no enemy target exists do they fall back to another legal
        // target (when the spell requires one).
        private static void JaceDarkweaverBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var felCasts = g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown)
                .Where(f =>
                {
                    var definition = f.Definition.ReadDefinition();
                    return definition.Type == CardType.SPELL && definition[GameTag.SPELL_SCHOOL] == 7;
                })
                .OrderBy(f => f.Sequence)
                .ToArray();
            foreach (var cast in felCasts)
            {
                if (g.State != State.RUNNING) break;
                var definition = cast.Definition.ReadDefinition();
                if (Entity.FromCard(c, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id })
                    is not Spell spell) continue;
                var profile = Generic.SpellTargetingProfile(spell, 0);
                var legal = profile.ValidPlayTargets.Where(profile.IsValidPlayTarget).ToArray();
                var enemies = legal.Where(ch => ch.Controller == c.Opponent).ToArray();
                ICharacter target = null;
                if (enemies.Length > 0)
                {
                    target = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                    if (enemies.Length > 1) g.OnRandomHappened(true);
                }
                else if (legal.Length > 0 && spell.Card.RequiresTarget)
                {
                    target = legal.Length == 1 ? legal[0] : legal[g.Random.Next(legal.Length)];
                    if (legal.Length > 1) g.OnRandomHappened(true);
                }
                if (target != null)
                    new PlayTask(PlayType.SPELL, EntityType.TARGET).Process(g, c, s, target,
                        new TaskStack { Playables = new[] { spell } });
                else
                    new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, s, null,
                        new TaskStack { Playables = new[] { spell } });
            }
        }

        // SW_001 Celestial Ink Set: accumulate Mana spent on friendly spells; every 5 Mana discounts one random spell
        // in hand by (5) (SW_001e2) and spends one weapon Durability.
        private static void CelestialInkSetSpellCast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.Hero.Weapon is not Weapon weapon || weapon.Card.Id != "SW_001" || weapon.Durability <= 0) return;
            var spell = t as Spell ?? g.CurrentEventData?.EventSource as Spell;
            if (spell == null) return;
            int paid = spell[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];
            if (paid <= 0) paid = spell.Card.Cost;
            if (paid <= 0) return;
            int spent = weapon[MithrilInkCounter] + paid;
            if (spent < 5)
            {
                weapon[MithrilInkCounter] = spent;
                return;
            }
            weapon[MithrilInkCounter] = 0;
            var spells = c.HandZone.OfType<Spell>().ToArray();
            if (spells.Length > 0)
            {
                var pick = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                if (spells.Length > 1) g.OnRandomHappened(true);
                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_001e2"), weapon, pick);
            }
            weapon.Damage++;
        }

        // SW_077 Stockades Prisoner: count subsequent friendly card plays on the SW_077e Dormant helper and awaken
        // the parent Dormant minion on the third.
        private static void StockadesPrisonerCount(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Enchantment helper || helper.Target is not Minion parent
                || parent.Controller != c || !parent.IsDormant) return; // untouchable-ok: helper validation checks its bound Dormant parent in play.
            if (t is IPlayable played && played.Id == parent.Id) return; // the Prisoner's own play is not counted
            int count = helper[PrisonerPlayCounter] + 1;
            if (count < 3)
            {
                helper[PrisonerPlayCounter] = count;
                return;
            }
            DormantRules.Awaken(parent);
        }

        // DED_513 Defias Leper: is a Shadow spell (school 6) currently held in the controller's hand?
        private static bool HoldingShadowSpell(Controller controller) =>
            controller.HandZone.Any(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 6);

        // DED_515 Grey Sage Parrot: re-cast the most recent completed player spell cast whose printed Cost is >= 6.
        private static void RepeatLastBigSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var last = g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown)
                .Where(f =>
                {
                    var definition = f.Definition.ReadDefinition();
                    return definition.Type == CardType.SPELL && definition.Cost >= 6;
                })
                .OrderBy(f => f.Sequence)
                .LastOrDefault();
            if (last == null) return;
            var card = last.Definition.ReadDefinition();
            if (Entity.FromCard(c, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }) is not Spell spell) return;
            new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, s, null,
                new TaskStack { Playables = new[] { spell } });
        }

        // DED_509 Brilliant Macaw: repeat the most recent earlier friendly Battlecry minion's PowerTask.
        private static void RepeatLastBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var plays = g.HistoryFacts.Query.Plays()
                .Where(f => f.DefinitionKnown && f.ControllerId == c.Id)
                .OrderBy(f => f.Sequence)
                .ToArray();
            for (int i = plays.Length - 1; i >= 0; i--)
            {
                var card = plays[i].Definition.ReadDefinition();
                if (card.Type != CardType.MINION || card[GameTag.BATTLECRY] == 0 || card.Id == "DED_509") continue;
                var task = card.Power?.PowerTask;
                if (task == null) return;
                task.Process(g, c, (IPlayable)s, null, stack ?? new TaskStack());
                return;
            }
        }

        // SW_115 Bolner Hammerbeak: repeat the earliest friendly Battlecry minion play of the current turn.
        private static void RepeatFirstBattlecryThisTurn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var first = g.HistoryFacts.Query.Plays()
                .Where(f => f.DefinitionKnown && f.ControllerId == c.Id && f.Turn == g.Turn)
                .OrderBy(f => f.Sequence)
                .Select(f => f.Definition.ReadDefinition())
                .FirstOrDefault(card => card.Type == CardType.MINION && card[GameTag.BATTLECRY] != 0);
            if (first == null) return;
            var task = first.Power?.PowerTask;
            if (task == null) return;
            task.Process(g, c, (IPlayable)s, null, stack ?? new TaskStack());
        }

        // Private durable counters (outside the tag-history range): friendly Beast deaths counted by Leatherworking
        // Kit, and completed trades stored on an Amulet of Undying entity.
        private const GameTag LeatherworkingBeastCounter = (GameTag)33151;
        private const GameTag AmuletTradeCounter = (GameTag)33152;
        private const GameTag RodDrawCounter = (GameTag)33150;
        private const GameTag PrisonerPlayCounter = (GameTag)33153;
        private const GameTag MithrilInkCounter = (GameTag)33154;
        private const GameTag BleedDrawCounter = (GameTag)33155;
        private const GameTag DungarFlightTag = (GameTag)33156;

        // The eight official 2/2 Adventurer tokens (WC_034t–WC_034t8, implemented with WC_034 Party Up! in the
        // Barrens batch): Deadly (Poisonous), Burly (Taunt), Devout (Divine Shield), Relentless (Windfury),
        // Arcane (Spell Damage +1), Sneaky (Stealth), Vital (Lifesteal), Swift (Rush).
        private static readonly string[] AdventurerTokens =
        {
            "WC_034t", "WC_034t2", "WC_034t3", "WC_034t4", "WC_034t5", "WC_034t6", "WC_034t7", "WC_034t8"
        };

        // DED_506 Need for Greed: was this entity drawn into hand during the current turn?
        private static bool DrawnThisTurn(IPlayable playable)
        {
            var entry = playable.Game.HistoryFacts.Query.LatestHandEntry(playable.Id);
            return entry != null && entry.Turn == playable.Game.Turn
                && (entry.EntryKind == HistoryHandEntryKind.Draw
                    || entry.EntryKind == HistoryHandEntryKind.TurnStartDraw);
        }

        // DED_009 Doggie Biscuit trade effect: give one random friendly minion Rush.
        private static void GiveFriendlyMinionRush(Controller c, IPlayable source)
        {
            var friends = c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
            if (friends.Length == 0) return;
            var pick = friends.Length == 1 ? friends[0] : friends[c.Game.Random.Next(friends.Length)];
            if (friends.Length > 1) c.Game.OnRandomHappened(true);
            new SetGameTagTask(GameTag.RUSH, 1, EntityType.TARGET).Process(c.Game, c, source, pick, new TaskStack());
        }

        // SW_457 Leatherworking Kit: count friendly Beast deaths; every third draws a Beast and gives it +1/+1.
        private static void LeatherworkingKit(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.Hero.Weapon is not Weapon weapon || weapon.Card.Id != "SW_457" || weapon.Durability <= 0) return;
            int count = weapon[LeatherworkingBeastCounter] + 1;
            if (count < 3)
            {
                weapon[LeatherworkingBeastCounter] = count;
                return;
            }
            weapon[LeatherworkingBeastCounter] = 0;
            int before = c.HandZone.Count;
            ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.BEAST)).Process(g, c, s, t, stack);
            if (c.HandZone.Count > before)
            {
                var drawn = c.HandZone[c.HandZone.Count - 1];
                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_457e"), weapon, drawn);
            }
            weapon.Damage++;
        }

        // DED_508 Proving Grounds: the two minions recruited onto the stack deal their Attack damage to each other.
        private static void ProvingGroundsFight(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (stack?.Playables == null || stack.Playables.Count < 2) return;
            if (stack.Playables[0] is not Minion first || stack.Playables[1] is not Minion second) return;
            if (first.IsDead || second.IsDead) return;
            int firstAttack = first.AttackDamage;
            int secondAttack = second.AttackDamage;
            if (firstAttack > 0) Generic.DamageCharacter(first, second, firstAttack, false, null);
            if (secondAttack > 0) Generic.DamageCharacter(second, first, secondAttack, false, null);
            g.DeathProcessingAndAuraUpdate();
        }

        // SW_081 Varian, King of Stormwind: draw one minion of each keyword category to gain that keyword.
        private static void VarianBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var keyword in new[] { GameTag.RUSH, GameTag.TAUNT, GameTag.DIVINE_SHIELD })
            {
                int before = c.HandZone.Count;
                ComplexTask.DrawFromDeck(1, new SelfCondition(p =>
                    p.Card.Type == CardType.MINION && p.Card[keyword] == 1)).Process(g, c, s, t, stack);
                if (c.HandZone.Count > before)
                    new SetGameTagTask(keyword, 1, EntityType.SOURCE).Process(g, c, s, t, stack);
            }
        }

        // SW_462 Hot Streak: a Fire spell (school 2) for both the hand-aura discount and its consumption test.
        private static readonly SelfCondition FireSpell =
            new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 2);

        // DED_505 Hullbreaker: draw one spell from the deck, then the controller's hero takes damage equal to the
        // drawn card's current Cost. Shared by the Battlecry and the Deathrattle.
        private static void DrawSpellHeroDamage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int before = c.HandZone.Count;
            ComplexTask.DrawFromDeck(1, SelfCondition.IsSpell).Process(g, c, s, t, stack);
            if (c.HandZone.Count <= before) return;
            var drawn = c.HandZone[c.HandZone.Count - 1];
            if (drawn.Card.Type != CardType.SPELL) return;
            int cost = Math.Max(0, drawn.Cost);
            if (cost > 0)
                new DamageTask(cost, EntityType.HERO).Process(g, c, s, t, stack);
        }

        // DED_516 Deepwater Evoker: draw one spell from the deck, then gain Armor equal to the drawn card's Cost.
        private static void DrawSpellGainArmor(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int before = c.HandZone.Count;
            ComplexTask.DrawFromDeck(1, SelfCondition.IsSpell).Process(g, c, s, t, stack);
            if (c.HandZone.Count <= before) return;
            var drawn = c.HandZone[c.HandZone.Count - 1];
            if (drawn.Card.Type != CardType.SPELL) return;
            int cost = Math.Max(0, drawn.Cost);
            if (cost > 0)
                new ArmorTask(cost).Process(g, c, s, t, stack);
        }
    }
}
