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
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Small, self-contained tail cards across sets not covered by a themed batch. Every effect uses
    /// an existing shared engine primitive; each registered card has a runtime proof in
    /// ShortTailBatchProof (ShortTailBatchProof.cs).
    /// </summary>
    internal static class WildShortTailBatch
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Ready(Card card)
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            }
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card => { Ready(card); configure?.Invoke(card); });
            }

            // [SW_094] Heavy Plate — 3-mana Warrior spell, Tradeable. Gain 8 Armor.
            Add(65656, "SW_094", card =>
            {
                if (card.Name != "Heavy Plate" || card.Type != CardType.SPELL || card.Class != CardClass.WARRIOR ||
                    card.Cost != 3 || (int)card.Set != 1578 || card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_094");
                card.Power = new Power { PowerTask = new ArmorTask(8) };
            });

            // [SW_030] Cargo Guard — 3-mana 2/4 Warrior. At the end of your turn, gain 3 Armor.
            Add(64278, "SW_030", card =>
            {
                if (card.Name != "Cargo Guard" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 4 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_030");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new ArmorTask(3) }
                };
            });

            // [SW_319] Peasant — 1-mana 2/1 Neutral. At the start of your turn, draw a card.
            Add(64372, "SW_319", card =>
            {
                if (card.Name != "Peasant" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 1 || card.ATK != 2 || card.Health != 1 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_319");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new DrawTask(1) }
                };
            });

            // [SW_029] Harbor Scamp — 2-mana 2/2 Warrior. Battlecry: Draw a Pirate.
            Add(64277, "SW_029", card =>
            {
                if (card.Name != "Harbor Scamp" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 2 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_029");
                card.Power = new Power { PowerTask = ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.PIRATE)) };
            });

            // [AV_101] Herald of Lokholar — 4-mana 3/5 Neutral. Battlecry: Draw a Frost spell.
            Add(66880, "AV_101", card =>
            {
                if (card.Name != "Herald of Lokholar" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 5 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_101");
                card.Power = new Power { PowerTask = ComplexTask.DrawFromDeck(1, HarbingerOfWinter.IsFrostSpell) };
            });

            // [AV_266] Windchill — 1-mana Shaman spell. Freeze a minion. Draw a card.
            Add(67932, "AV_266", card =>
            {
                if (card.Name != "Windchill" || card.Type != CardType.SPELL || card.Class != CardClass.SHAMAN ||
                    card.Cost != 1 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_266");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(ComplexTask.Freeze(EntityType.TARGET), new DrawTask(1))
                };
            });

            // [YOP_032] Armor Vendor — 1-mana 1/3 Neutral. Battlecry: Give 4 Armor to each hero.
            // Registered and owned by WildDarkmoonBatch (the YOP mini-set wave); kept out of this module so the
            // DBF/id has a single EffectModules registration. ShortTailBatchProof still exercises its behaviour.

            // [RLK_818] Ricochet Shot — 1-mana Hunter spell. Deal $1 damage to three random enemies.
            Add(84250, "RLK_818", card =>
            {
                if (card.Name != "Ricochet Shot" || card.Type != CardType.SPELL || card.Class != CardClass.HUNTER ||
                    card.Cost != 1)
                    throw new InvalidOperationException("Unexpected printed card: RLK_818");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Repeat(ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1, spellDmg: true), 3)
                };
            });

            // [NX2_014] Trinket Tracker — 1-mana 1/1 Hunter. Battlecry: Draw a 1-Cost spell.
            Add(86570, "NX2_014", card =>
            {
                if (card.Name != "Trinket Tracker" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 1)
                    throw new InvalidOperationException("Unexpected printed card: NX2_014");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        new EffectContext(g, c.Id, s.Id, stack: stack).DrawWhere(p => p.Card.Type == CardType.SPELL && p.Cost == 1))
                };
            });

            // [AV_309] Piggyback Imp — 3-mana 4/1 Neutral. Deathrattle: Summon a 4/1 Imp. Token AV_309t.
            Add(67753, "AV_309", card =>
            {
                if (card.Name != "Piggyback Imp" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 4 || card.Health != 1 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_309");
                card.Power = new Power { DeathrattleTask = new SummonTask("AV_309t") };
            });
            Add(70303, "AV_309t", card =>
            {
                if (card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL || card.ATK != 4 || card.Health != 1 ||
                    card.Cost != 3)
                    throw new InvalidOperationException("Unexpected token card: AV_309t");
            });

            // [AV_201] Coldtooth Yeti — 3-mana 1/5 Rogue. Combo: Gain +3 Attack.
            Add(66874, "AV_201", card =>
            {
                if (card.Name != "Coldtooth Yeti" || card.Type != CardType.MINION || card.Class != CardClass.ROGUE ||
                    card.Cost != 3 || card.ATK != 1 || card.Health != 5 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_201");
                card.Power = new Power { ComboTask = new AddEnchantmentTask("AV_201e", EntityType.SOURCE) };
            });
            Add(67215, "AV_201e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT) throw new InvalidOperationException("Unexpected enchantment: AV_201e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) };
            });

            // [SW_055] Impatient Shopkeep — 3-mana 3/3 Neutral. Tradeable, Rush. Both are shared printed keyword rules.
            Add(64703, "SW_055", card =>
            {
                if (card.Name != "Impatient Shopkeep" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1578 ||
                    card[GameTag.RUSH] != 1 || card[GameTag.TRADEABLE] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_055");
            });

            // [SW_314] Lightbringer's Hammer — 3-mana 3/2 Paladin weapon. Lifesteal. Can't attack heroes.
            Add(64367, "SW_314", card =>
            {
                if (card.Name != "Lightbringer's Hammer" || card.Type != CardType.WEAPON || card.Class != CardClass.PALADIN ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 2 || (int)card.Set != 1578 ||
                    card[GameTag.LIFESTEAL] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_314");
                // The pinned facts encode "Can't attack heroes." in the printed text, not as a tag. Like
                // END_012 (Hand of Infinity), an equipped weapon applies the restriction as a hero aura.
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HERO, new Effect(GameTag.CANNOT_ATTACK_HEROES, EffectOperator.SET, 1))
                };
            });

            // [AV_260] Sleetbreaker — 2-mana 3/2 Shaman. Battlecry: Add a Windchill to your hand.
            Add(67861, "AV_260", card =>
            {
                if (card.Name != "Sleetbreaker" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 2 || card.ATK != 3 || card.Health != 2 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_260");
                card.Power = new Power { PowerTask = new AddCardTo("AV_266", EntityType.HAND) };
            });

            // [AV_255] Snowfall Guardian — 6-mana 5/5 Shaman. Battlecry: Freeze all other minions.
            Add(67769, "AV_255", card =>
            {
                if (card.Name != "Snowfall Guardian" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 6 || card.ATK != 5 || card.Health != 5 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_255");
                card.Power = new Power { PowerTask = ComplexTask.Freeze(EntityType.ALLMINIONS_NOSOURCE) };
            });

            // [AV_704] Humongous Owl — 7-mana 8/4 Neutral. Deathrattle: Deal 8 damage to a random enemy.
            Add(67927, "AV_704", card =>
            {
                if (card.Name != "Humongous Owl" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 7 || card.ATK != 8 || card.Health != 4 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_704");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 8)
                };
            });

            // [JAM_001] Costumed Singer — 1-mana 1/1 Mage. At the end of your turn, draw a Secret.
            Add(95336, "JAM_001", card =>
            {
                if (card.Name != "Costumed Singer" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 1)
                    throw new InvalidOperationException("Unexpected printed card: JAM_001");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = ComplexTask.DrawFromDeck(1, SelfCondition.IsSecret)
                    }
                };
            });

            // [WORK_018] Workhorse — 3-mana 4/2 Hunter. Deathrattle: Summon two 2/1 Ponies (WORK_018t).
            Add(110772, "WORK_018", card =>
            {
                if (card.Name != "Workhorse" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 3 || card.ATK != 4 || card.Health != 2)
                    throw new InvalidOperationException("Unexpected printed card: WORK_018");
                card.Power = new Power { DeathrattleTask = new SummonTask("WORK_018t", 2) };
            });
            Add(112395, "WORK_018t", card =>
            {
                if (card.Type != CardType.MINION || card.Class != CardClass.HUNTER || card.ATK != 2 || card.Health != 1 || card.Cost != 1)
                    throw new InvalidOperationException("Unexpected token card: WORK_018t");
            });

            // [VAC_330] Metal Detector — 3-mana 3/2 Rogue weapon. Deathrattle: Get a Coin.
            Add(107753, "VAC_330", card =>
            {
                if (card.Name != "Metal Detector" || card.Type != CardType.WEAPON || card.Class != CardClass.ROGUE ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 2)
                    throw new InvalidOperationException("Unexpected printed card: VAC_330");
                card.Power = new Power { DeathrattleTask = new AddCardTo("GAME_005", EntityType.HAND) };
            });

            // [RLK_117] Incorporeal Corporal — 2-mana 5/5 Neutral. After this minion attacks, destroy it.
            Add(80084, "RLK_117", card =>
            {
                if (card.Name != "Incorporeal Corporal" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 5 || card.Health != 5)
                    throw new InvalidOperationException("Unexpected printed card: RLK_117");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new DestroyTask(EntityType.SOURCE)
                    }
                };
            });

            // [RLK_900] Scourge Rager — 3-mana 5/4 Neutral. Reborn. Battlecry: Die.
            Add(80537, "RLK_900", card =>
            {
                if (card.Name != "Scourge Rager" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 5 || card.Health != 4 || card[GameTag.REBORN] != 1)
                    throw new InvalidOperationException("Unexpected printed card: RLK_900");
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.SOURCE) };
            });

            // [ETC_102] Air Guitarist — 1-mana 1/1 Neutral. Battlecry: Give your weapon +1 Durability.
            Add(91986, "ETC_102", card =>
            {
                if (card.Name != "Air Guitarist" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 1)
                    throw new InvalidOperationException("Unexpected printed card: ETC_102");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("ETC_102e", EntityType.WEAPON) };
            });
            Add(95146, "ETC_102e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT) throw new InvalidOperationException("Unexpected enchantment: ETC_102e");
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) };
            });

            // [ETC_449] Fan Club — 1-mana 2-durability Priest location. Restore 3 Health to all friendly characters.
            Add(97403, "ETC_449", card =>
            {
                if (card.Name != "Fan Club" || card.Type != CardType.LOCATION || card.Class != CardClass.PRIEST || card.Cost != 1)
                    throw new InvalidOperationException("Unexpected printed card: ETC_449");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Task = StateTaskList.Suspendable("client/ETC_449/v1",
                            new HealTask(3, EntityType.FRIENDS),
                            new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                    }
                };
            });

            // [JAM_009] Dance Floor — 2-mana 2-durability Paladin location. Give your minions Rush.
            Add(98411, "JAM_009", card =>
            {
                if (card.Name != "Dance Floor" || card.Type != CardType.LOCATION || card.Class != CardClass.PALADIN || card.Cost != 2)
                    throw new InvalidOperationException("Unexpected printed card: JAM_009");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Task = StateTaskList.Suspendable("client/JAM_009/v1",
                            new AddEnchantmentTask("JAM_009e", EntityType.MINIONS),
                            new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                    }
                };
            });
            Add(101583, "JAM_009e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT) throw new InvalidOperationException("Unexpected enchantment: JAM_009e");
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.RUSH, EffectOperator.SET, 1)) };
            });

            // [ONY_008] Furious Howl — 2-mana Hunter spell: Draw a card. Repeat until you have at least 3 cards.
            Add(71231, "ONY_008", card =>
            {
                if (card.Name != "Furious Howl" || card.Type != CardType.SPELL || card.Class != CardClass.HUNTER ||
                    card.Cost != 2 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: ONY_008");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        for (int i = 0; i < 8 && c.HandZone.Count < 3; i++)
                            if (ctx.DrawEntity() == null) break;
                    })
                };
            });

            // [ETC_201] Bunch of Bananas — 1-mana Hunter spell: Give a minion +1/+1. Three bananas share one card.
            void Banana(int dbf, string id, string next)
            {
                Add(dbf, id, card =>
                {
                    if (card.Type != CardType.SPELL || card.Class != CardClass.HUNTER || card.Cost != 1)
                        throw new InvalidOperationException("Unexpected printed card: " + id);
                    card.SetPlayRequirements(new Dictionary<PlayReq, int>
                    {
                        { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                    });
                    card.Power = new Power
                    {
                        PowerTask = next == null
                            ? (ISimpleTask)new AddEnchantmentTask("ETC_201e", EntityType.TARGET)
                            : ComplexTask.Create(new AddEnchantmentTask("ETC_201e", EntityType.TARGET),
                                new AddCardTo(next, EntityType.HAND))
                    };
                });
            }
            Banana(96996, "ETC_201", "ETC_201t");
            Banana(97434, "ETC_201t", "ETC_201t2");
            Banana(97435, "ETC_201t2", null);
            Add(97433, "ETC_201e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT) throw new InvalidOperationException("Unexpected enchantment: ETC_201e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [AV_127] Ice Revenant — 4-mana 4/5 Neutral. Whenever you cast a Frost spell, gain +2/+2.
            Add(70227, "AV_127", card =>
            {
                if (card.Name != "Ice Revenant" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 5 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_127");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Spell && HarbingerOfWinter.FrostSpell(p)),
                        SingleTask = new AddEnchantmentTask("AV_127e", EntityType.SOURCE)
                    }
                };
            });
            Add(70229, "AV_127e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT) throw new InvalidOperationException("Unexpected enchantment: AV_127e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [WORK_016] Infernal Stapler — 3-mana 3/3 Demon Hunter weapon. After your hero attacks, deal 3 damage to your hero.
            Add(110769, "WORK_016", card =>
            {
                if (card.Name != "Infernal Stapler" || card.Type != CardType.WEAPON || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 3)
                    throw new InvalidOperationException("Unexpected printed card: WORK_016");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new DamageTask(3, EntityType.HERO)
                    }
                };
            });

            // [WORK_023] Alloy Advisor — 4-mana 2/6 Warrior with Taunt. Whenever this takes damage, gain 3 Armor.
            Add(110785, "WORK_023", card =>
            {
                if (card.Name != "Alloy Advisor" || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 4 || card.ATK != 2 || card.Health != 6 || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WORK_023");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new ArmorTask(3)
                    }
                };
            });

            // [WORK_019] Cash Cow — 5-mana 3/7 Hunter with Taunt. Whenever this takes damage, get a Coin.
            Add(110775, "WORK_019", card =>
            {
                if (card.Name != "Cash Cow" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 5 || card.ATK != 3 || card.Health != 7 || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WORK_019");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddCardTo("GAME_005", EntityType.HAND)
                    }
                };
            });

            // [VAC_939] Eat! The! Imp! — 2-mana Warlock spell: Destroy a friendly minion to draw 3 cards.
            Add(107796, "VAC_939", card =>
            {
                if (card.Name != "Eat! The! Imp!" || card.Type != CardType.SPELL || card.Class != CardClass.WARLOCK ||
                    card.Cost != 2)
                    throw new InvalidOperationException("Unexpected printed card: VAC_939");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new DestroyTask(EntityType.TARGET), new DrawTask(3))
                };
            });

            // [VAC_327] Cryopractor — 3-mana 3/3 Neutral. Battlecry: Give a minion +3/+3 and Freeze it.
            Add(106529, "VAC_327", card =>
            {
                if (card.Name != "Cryopractor" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 3)
                    throw new InvalidOperationException("Unexpected printed card: VAC_327");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("VAC_327e", EntityType.TARGET),
                        ComplexTask.Freeze(EntityType.TARGET))
                };
            });
            Add(108339, "VAC_327e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT) throw new InvalidOperationException("Unexpected enchantment: VAC_327e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });

            // [WORK_009] Imployee of the Month — 2-mana 3/2 Warlock. Battlecry: Give a friendly minion Lifesteal.
            Add(110761, "WORK_009", card =>
            {
                if (card.Name != "Imployee of the Month" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 2 || card.ATK != 3 || card.Health != 2)
                    throw new InvalidOperationException("Unexpected printed card: WORK_009");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("Work_009e", EntityType.TARGET) };
            });
            Add(117639, "Work_009e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT) throw new InvalidOperationException("Unexpected enchantment: Work_009e");
                card.Power = new Power { Enchant = new Enchant(Effects.Lifesteal) };
            });

            // [VAC_937] Sailboat Captain — 3-mana 2/4 Neutral. Battlecry: Give a friendly Pirate Windfury.
            Add(107114, "VAC_937", card =>
            {
                if (card.Name != "Sailboat Captain" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 4)
                    throw new InvalidOperationException("Unexpected printed card: VAC_937");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.PIRATE }
                });
                card.Power = new Power { PowerTask = ComplexTask.WindFury(EntityType.TARGET) };
            });

            // [ETC_384] Spread the Word — 4-mana Druid spell. Draw 2 cards. Costs (1) less for each Attack your hero has.
            Add(94225, "ETC_384", card =>
            {
                if (card.Name != "Spread the Word" || card.Type != CardType.SPELL || card.Class != CardClass.DRUID || card.Cost != 4)
                    throw new InvalidOperationException("Unexpected printed card: ETC_384");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.Hero.AttackDamage),
                    PowerTask = new DrawTask(2)
                };
            });

            // [GDB_331] Splitting Spacerock — 8-mana 8/8. Deathrattle: summon two 4/4 Splitting Boulders.
            Add(112029, "GDB_331", card =>
            {
                if (card.Name != "Splitting Spacerock" || card.Type != CardType.MINION || card.Cost != 8 || card.ATK != 8 || card.Health != 8)
                    throw new InvalidOperationException("Unexpected printed card: GDB_331");
                card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t1", 2) };
            });
            Add(112375, "GDB_331t1", card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 4 || card.ATK != 4 || card.Health != 4)
                    throw new InvalidOperationException("Unexpected token card: GDB_331t1");
                card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t2", 2) };
            });
            Add(112376, "GDB_331t2", card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 2 || card.ATK != 2 || card.Health != 2)
                    throw new InvalidOperationException("Unexpected token card: GDB_331t2");
                card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t3", 2) };
            });
            Add(112377, "GDB_331t3", card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 1 || card.ATK != 1 || card.Health != 1)
                    throw new InvalidOperationException("Unexpected token card: GDB_331t3");
            });

            // [GDB_864] First Contact — 1-mana Shaman spell. Summon two random 1-Cost minions. Overload: (1).
            Add(111185, "GDB_864", card =>
            {
                if (card.Name != "First Contact" || card.Type != CardType.SPELL || card.Class != CardClass.SHAMAN || card.Cost != 1)
                    throw new InvalidOperationException("Unexpected printed card: GDB_864");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Repeat(ComplexTask.SummonRandomMinion(GameTag.COST, 1), 2)
                };
            });

            // [GDB_126] Black Hole — 8-mana Warlock spell. Destroy all minions except Demons.
            Add(111178, "GDB_126", card =>
            {
                if (card.Name != "Black Hole" || card.Type != CardType.SPELL || card.Class != CardClass.WARLOCK || card.Cost != 8)
                    throw new InvalidOperationException("Unexpected printed card: GDB_126");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new IncludeTask(EntityType.ALLMINIONS),
                        new FilterStackTask(new SelfCondition(p => !p.Card.IsRace(Race.DEMON))),
                        new DestroyTask(EntityType.STACK))
                };
            });

            // [JAM_035] Grimtotem Buzzkill — 4-mana 5/4 Neutral. Battlecry: Discard a weapon to draw 3 cards.
            Add(95630, "JAM_035", card =>
            {
                if (card.Name != "Grimtotem Buzzkill" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 5 || card.Health != 4)
                    throw new InvalidOperationException("Unexpected printed card: JAM_035");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var weapon = c.HandZone.GetAll().FirstOrDefault(p => p.Card.Type == CardType.WEAPON);
                        if (weapon == null) return;
                        Generic.DiscardBlock(c, weapon);
                        new DrawTask(3).Process(g, c, s, t, stack);
                    })
                };
            });

            // [VAC_328] Meltemental — 3-mana 3/8 Shaman with Taunt. This is permanently Frozen.
            Add(106534, "VAC_328", card =>
            {
                if (card.Name != "Meltemental" || card.Type != CardType.MINION || card.Class != CardClass.SHAMAN ||
                    card.Cost != 3 || card.ATK != 3 || card.Health != 8 || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: VAC_328");
                card.Power = new Power
                {
                    PowerTask = new SetGameTagTask(GameTag.FROZEN, 1, EntityType.SOURCE),
                    // The normal thaw happens at the end of its controller's turn; re-freeze at every turn start
                    // (including the opponent's) and on entry so it never becomes able to attack.
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.ALL,
                        EitherTurn = true,
                        SingleTask = new SetGameTagTask(GameTag.FROZEN, 1, EntityType.SOURCE)
                    }
                };
            });

            // [SW_067] Stockades Guard — 1-mana 1/3 Neutral. Battlecry: Give a friendly minion Taunt.
            Add(64715, "SW_067", card =>
            {
                if (card.Name != "Stockades Guard" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 3)
                    throw new InvalidOperationException("Unexpected printed card: SW_067");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = ComplexTask.Taunt(EntityType.TARGET) };
            });

            // [TSC_034] Gorloc Ravager — 5-mana 4/3 Neutral. Battlecry: Draw 3 Murlocs.
            Add(72021, "TSC_034", card =>
            {
                if (card.Name != "Gorloc Ravager" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 5 || card.ATK != 4 || card.Health != 3)
                    throw new InvalidOperationException("Unexpected printed card: TSC_034");
                card.Power = new Power { PowerTask = ComplexTask.DrawFromDeck(3, SelfCondition.IsRace(Race.MURLOC)) };
            });

            // [TSC_938] Treasure Guard — 3-mana 1/5 Neutral Taunt Naga. Deathrattle: Draw a card.
            // Registered and owned by WildSunkenBatch (the TSC set wave); kept out of this module so DBF 72583 has a
            // single EffectModules registration. ShortTailBatchProof still exercises its behaviour.

            // [AV_134] Frostwolf Warmaster — 4-mana 3/3 Neutral. Costs (1) less for each card played this turn.
            Add(70238, "AV_134", card =>
            {
                if (card.Name != "Frostwolf Warmaster" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 4 || card.ATK != 3 || card.Health != 3 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_134");
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsPlayedThisTurn) };
            });

            // [AV_321] Honor Chaser — 3-mana 4/3 Warrior. After you play a Taunt minion, draw a card.
            Add(68244, "AV_321", card =>
            {
                if (card.Type != CardType.MINION || card.Class != CardClass.WARRIOR ||
                    card.Cost != 3 || card.ATK != 4 || card.Health != 3 || (int)card.Set != 1626 || card.AssetId != 68244)
                    throw new InvalidOperationException("Unexpected printed card: AV_321");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(played => played.Card[GameTag.TAUNT] != 0),
                        SingleTask = new DrawTask(1)
                    }
                };
            });

            // [WC_806] Floecaster — 6-mana 5/5 Mage. Costs (2) less for each Frozen enemy.
            Add(63520, "WC_806", card =>
            {
                if (card.Name != "Floecaster" || card.Type != CardType.MINION || card.Class != CardClass.MAGE ||
                    card.Cost != 6 || card.ATK != 5 || card.Health != 5)
                    throw new InvalidOperationException("Unexpected printed card: WC_806");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p =>
                        2 * (p.Controller.Opponent.BoardZone.CountInteractable(m => m.IsFrozen) + (p.Controller.Opponent.Hero.IsFrozen ? 1 : 0)))
                };
            });

            // [BAR_082] Barrens Trapper — 3-mana 2/4 Neutral. Your Deathrattle cards cost (1) less.
            Add(63381, "BAR_082", card =>
            {
                if (card.Name != "Barrens Trapper" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 3 || card.ATK != 2 || card.Health != 4 || (int)card.Set != 1525)
                    throw new InvalidOperationException("Unexpected printed card: BAR_082");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card.Deathrattle)
                    }
                };
            });

            // [WC_029] Selfless Sidekick — 7-mana 6/6 Neutral. Battlecry: Equip a random weapon from your deck.
            Add(63397, "WC_029", card =>
            {
                if (card.Name != "Selfless Sidekick" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 7 || card.ATK != 6 || card.Health != 6 || (int)card.Set != 1525)
                    throw new InvalidOperationException("Unexpected printed card: WC_029");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var weapons = c.DeckZone.Where(p => p.Card.Type == CardType.WEAPON).ToArray();
                        if (weapons.Length == 0) return;
                        var pick = weapons.Length == 1 ? weapons[0] : weapons[g.Random.Next(weapons.Length)];
                        if (weapons.Length > 1) g.OnRandomHappened(true);
                        c.DeckZone.Remove(pick);
                        new WeaponTask(pick.Card.Id).Process(g, c, s, t, stack);
                    })
                };
            });

            // [SW_043] Felgorger — 4-mana 4/3 Demon Hunter. Battlecry: Draw a Fel spell. Reduce its Cost by (2).
            Add(64396, "SW_043", card =>
            {
                if (card.Name != "Felgorger" || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER ||
                    card.Cost != 4 || card.ATK != 4 || card.Health != 3 || (int)card.Set != 1578)
                    throw new InvalidOperationException("Unexpected printed card: SW_043");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = new EffectContext(g, c.Id, s.Id, stack: stack)
                            .DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 7);
                        if (drawn != null && drawn.Zone == c.HandZone)
                            new Enchant(Effects.ReduceCost(2)).ActivateTo(drawn);
                    })
                };
            });

            // [AV_109] Frozen Buckler — 2-mana Warrior spell. Gain 10 Armor. At the start of your next turn, lose 5 Armor.
            Add(67194, "AV_109", card =>
            {
                if (card.Name != "Frozen Buckler" || card.Type != CardType.SPELL || card.Class != CardClass.WARRIOR ||
                    card.Cost != 2 || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_109");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new ArmorTask(10), new AddEnchantmentTask("AV_109e", EntityType.HERO))
                };
            });
            // [AV_109e] Chilly — lose 5 Armor at the start of your next turn, then remove this enchantment.
            Add(71035, "AV_109e", card =>
            {
                if (card.Name != "Chilly" || card.Type != CardType.ENCHANTMENT || (int)card.Set != 1626)
                    throw new InvalidOperationException("Unexpected printed card: AV_109e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            c.Hero.Armor = Math.Max(0, c.Hero.Armor - 5);
                        }),
                        RemoveAfterTriggered = true
                    }
                };
            });

            // [VAC_953] Rising Waves — 3-mana Mage spell. Deal 2 damage to all minions. If none die, deal 2 more.
            Add(108337, "VAC_953", card =>
            {
                if (card.Name != "Rising Waves" || card.Type != CardType.SPELL || card.Class != CardClass.MAGE ||
                    card.Cost != 3 || (int)card.Set != 1905)
                    throw new InvalidOperationException("Unexpected printed card: VAC_953");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var before = c.BoardZone.Interactable.Where(m => !m.IsDead).Concat(c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead))
                            .Select(m => m.Id).ToArray();
                        new DamageTask(2, EntityType.ALLMINIONS, spellDmg: true).Process(g, c, s, t, stack);
                        g.DeathProcessingAndAuraUpdate();
                        bool anyDied = before.Any(id => !g.IdEntityDic.TryGetValue(id, out var e) || e.Zone.Type != Zone.PLAY);
                        if (!anyDied)
                        {
                            new DamageTask(2, EntityType.ALLMINIONS, spellDmg: true).Process(g, c, s, t, stack);
                            g.DeathProcessingAndAuraUpdate();
                        }
                    })
                };
            });

            // [GDB_852] Arkonite Revelation — 1-mana Druid spell. Draw a card. If it's a spell, it costs (1) less.
            Add(110893, "GDB_852", card =>
            {
                if (card.Name != "Arkonite Revelation" || card.Type != CardType.SPELL || card.Class != CardClass.DRUID ||
                    card.Cost != 1 || (int)card.Set != 1935)
                    throw new InvalidOperationException("Unexpected printed card: GDB_852");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = Generic.Draw(c);
                        if (drawn != null && drawn.Zone == c.HandZone && drawn.Card.Type == CardType.SPELL)
                            new Enchant(Effects.ReduceCost(1)).ActivateTo(drawn);
                    })
                };
            });

            // [TOY_526] Malefic Rook — 3-mana 5/6 Warlock minion. Battlecry: Attack YOUR hero.
            Add(104860, "TOY_526", card =>
            {
                if (card.Name != "Malefic Rook" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 3 || card.ATK != 5 || card.Health != 6 || (int)card.Set != 1897)
                    throw new InvalidOperationException("Unexpected printed card: TOY_526");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int attack = s is Minion minion ? minion.AttackDamage : card.ATK;
                        new DamageTask(attack, EntityType.HERO).Process(g, c, s, t, stack);
                    })
                };
            });

            // [ETC_087] Audio Amplifier — 2-mana 2/3 Neutral. Battlecry: Set your maximum Mana and hand size to 11.
            Add(91078, "ETC_087", card =>
            {
                if (card.Name != "Audio Amplifier" || card.Type != CardType.MINION || card.Class != CardClass.NEUTRAL ||
                    card.Cost != 2 || card.ATK != 2 || card.Health != 3 || (int)card.Set != 1809)
                    throw new InvalidOperationException("Unexpected printed card: ETC_087");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        c[GameTag.MAXRESOURCES] = 11;
                        c[GameTag.MAXHANDSIZE] = 11;
                    })
                };
            });

            // [BAR_871] Soldier's Caravan — 2-mana 1/3 Paladin minion. At the start of your turn, summon two 1/1 Silver Hand Recruits.
            Add(63690, "BAR_871", card =>
            {
                if (card.Name != "Soldier's Caravan" || card.Type != CardType.MINION || card.Class != CardClass.PALADIN ||
                    card.Cost != 2 || card.ATK != 1 || card.Health != 3 || (int)card.Set != 1525)
                    throw new InvalidOperationException("Unexpected printed card: BAR_871");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = new SummonTask("CS2_101t", 2)
                    }
                };
            });

            // [WC_025] Whetstone Hatchet — 1-mana 1/4 Warrior weapon. After your hero attacks, give a minion in your hand +1 Attack.
            Add(63374, "WC_025", card =>
            {
                if (card.Name != "Whetstone Hatchet" || card.Type != CardType.WEAPON || card.Class != CardClass.WARRIOR ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 4 || (int)card.Set != 1525)
                    throw new InvalidOperationException("Unexpected printed card: WC_025");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var targets = c.HandZone.OfType<Minion>().ToArray();
                            if (targets.Length == 0) return;
                            var pick = targets.Length == 1 ? targets[0] : targets[g.Random.Next(targets.Length)];
                            if (targets.Length > 1) g.OnRandomHappened(true);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("WC_025e"), (IPlayable)s, pick);
                        })
                    }
                };
            });
            // [WC_025e] Armed — +1 Attack on a Whetstone Hatchet-boosted hand minion.
            Add(63378, "WC_025e", card =>
            {
                if (card.Name != "Armed" || card.Type != CardType.ENCHANTMENT || (int)card.Set != 1525)
                    throw new InvalidOperationException("Unexpected printed card: WC_025e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [WORK_007] Deadline — 2-mana Warlock spell with Tradeable and Temporary. Destroy a minion.
            Add(110759, "WORK_007", card =>
            {
                if (card.Name != "Deadline" || card.Type != CardType.SPELL || card.Class != CardClass.WARLOCK ||
                    card.Cost != 2 || (int)card.Set != 1905 || card[GameTag.TRADEABLE] != 1 || card[(GameTag)1743] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WORK_007");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.TARGET) };
            });

            // [DMF_122] Mystery Winner — 1-mana 1/1 Hunter minion. Battlecry: Discover a Secret.
            Add(61682, "DMF_122", card =>
            {
                if (card.Name != "Mystery Winner" || card.Type != CardType.MINION || card.Class != CardClass.HUNTER ||
                    card.Cost != 1 || card.ATK != 1 || card.Health != 1 || (int)card.Set != 1466)
                    throw new InvalidOperationException("Unexpected printed card: DMF_122");
                card.Power = new Power { PowerTask = new DiscoverTask(DiscoverType.SECRET) };
            });

            // [WC_036] Deviate Dreadfang — 8-mana 4/9 Druid minion. After you cast a Nature spell, summon a 4/2 Viper with Rush.
            Add(63502, "WC_036", card =>
            {
                if (card.Name != "Deviate Dreadfang" || card.Type != CardType.MINION || card.Class != CardClass.DRUID ||
                    card.Cost != 8 || card.ATK != 4 || card.Health != 9 || (int)card.Set != 1525)
                    throw new InvalidOperationException("Unexpected printed card: WC_036");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 4),
                        SingleTask = new SummonTask("WC_036t1", 1)
                    }
                };
            });

            // [BAR_912] Apothecary's Caravan — 2-mana 1/3 Warlock minion. At the start of your turn, summon a 1-Cost minion from your deck.
            Add(63193, "BAR_912", card =>
            {
                if (card.Name != "Apothecary's Caravan" || card.Type != CardType.MINION || card.Class != CardClass.WARLOCK ||
                    card.Cost != 2 || card.ATK != 1 || card.Health != 3 || (int)card.Set != 1525)
                    throw new InvalidOperationException("Unexpected printed card: BAR_912");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = new RecruitTask(1, SelfCondition.IsCost(1))
                    }
                };
            });

            // [DMF_056] G'huun the Blood God — 8-mana 8/8 Priest minion. Battlecry: Draw 2 cards. They cost Health instead of Mana.
            Add(61437, "DMF_056", card =>
            {
                if (card.Name != "G'huun the Blood God" || card.Type != CardType.MINION || card.Class != CardClass.PRIEST ||
                    card.Cost != 8 || card.ATK != 8 || card.Health != 8 || (int)card.Set != 1466)
                    throw new InvalidOperationException("Unexpected printed card: DMF_056");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            var drawn = Generic.Draw(c);
                            if (drawn is Playable playable && playable.Zone == c.HandZone)
                                CostRules.AddPaymentOverride(playable, CostPaymentKind.Health);
                        }
                    })
                };
            });

        }
    }
}
