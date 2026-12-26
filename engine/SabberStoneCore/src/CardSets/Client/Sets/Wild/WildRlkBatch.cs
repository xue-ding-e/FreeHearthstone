using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// March of the Lich King (RETURN_OF_THE_LICH_KING, set 1776) batch: the remaining collectible RLK / NX2
    /// cards whose printed text fits the existing engine primitives (Undead, Reborn, Manathirst, corpses,
    /// Deathrattle grants, damage, healing and adaptive cost). Each registration asserts the official printed
    /// data carried by the pinned facts export before attaching its script; every registered card has a
    /// deterministic runtime proof in RlkBatchProof (tests/engine-proof/RlkBatchProof.cs).
    ///
    /// Manathirst uses the shared <see cref="ManathirstRules"/> check on permanent mana crystals (BaseMana,
    /// tag 2498). A standalone "Manathirst (...)" minion effect is declared once through ManathirstRules.Declare;
    /// an "instead" / replacement spell effect reads ManathirstRules.Active at resolution.
    /// "If a friendly Undead died after your last turn" uses the history window shared with Necrotic Mortician
    /// (CORE_RLK_116): deaths recorded since the controller's previous turn ended.
    /// </summary>
    internal static class WildRlkBatch
    {
        internal const GameTag ManathirstThresholdTag = (GameTag)2498;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null)
            {
                register(dbf, id, card =>
                {
                    configure?.Invoke(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }

            WildRlkCompletion.Apply(Add);

            // ============================================================ NEUTRAL

            // [RLK_029] Shatterskin Gargoyle — 6-mana 4/6 Neutral Common Undead: Taunt. Deathrattle: Deal 4 damage
            // to a random enemy.
            Add(78329, "RLK_029", card =>
            {
                Require(card.Name == "Shatterskin Gargoyle" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 4 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1
                    && card[GameTag.DEATHRATTLE] == 1, "RLK_029");
                card.Power = new Power { DeathrattleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 4) };
            });

            // [RLK_070] Infected Peasant — 2-mana 2/1 Neutral Common: Deathrattle: Summon a 2/2 Undead Peasant (RLK_070t,
            // registered with WildDeathKnightCards).
            Add(78607, "RLK_070", card =>
            {
                Require(card.Name == "Infected Peasant" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 1
                    && card.Collectible && card[GameTag.DEATHRATTLE] == 1, "RLK_070");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_070t") };
            });

            // [RLK_104] Street Sweeper — 4-mana 2/2 Neutral Common: Battlecry: Deal 2 damage to all other minions.
            Add(79790, "RLK_104", card =>
            {
                Require(card.Name == "Street Sweeper" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 2 && card.Health == 2
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_104");
                card.Power = new Power { PowerTask = new DamageTask(2, EntityType.ALLMINIONS_NOSOURCE) };
            });

            // [RLK_113] Brittleskin Zombie — 3-mana 4/3 Neutral Common Undead: Deathrattle: If it's your opponent's turn,
            // deal 3 damage to them.
            Add(80019, "RLK_113", card =>
            {
                Require(card.Name == "Brittleskin Zombie" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 4 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_113");
                card.Power = new Power { DeathrattleTask = new CustomTask(OpponentTurnDamage) };
            });

            // [RLK_119] Drakkari Embalmer — 3-mana 3/4 Neutral Common Undead: Battlecry: Give a friendly Undead Reborn.
            Add(80087, "RLK_119", card =>
            {
                Require(card.Name == "Drakkari Embalmer" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_119");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.UNDEAD }
                });
                card.Power = new Power { PowerTask = new CustomTask(GiveReborn) };
            });

            // [RLK_123] Bone Flinger — 2-mana 2/3 Neutral Common Undead: Battlecry: If a friendly Undead died after
            // your last turn, deal 2 damage.
            Add(80091, "RLK_123", card =>
            {
                Require(card.Name == "Bone Flinger" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_123");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t == null || g.State != State.RUNNING) return;
                    if (UndeadDiedSinceLastTurn((IPlayable)s))
                        new DamageTask(2, EntityType.TARGET).Process(g, c, s, t, stack);
                }) };
            });

            // [RLK_518] Silvermoon Sentinel — 3-mana 2/5 Neutral Common: Taunt. Manathirst (8): Gain +2/+2 and Divine Shield.
            Add(82689, "RLK_518", card =>
            {
                Require(card.Name == "Silvermoon Sentinel" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 5
                    && card.Collectible && card[GameTag.TAUNT] == 1 && card[ManathirstThresholdTag] == 8, "RLK_518");
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card, ComplexTask.Create(
                    new AddEnchantmentTask("RLK_518e", EntityType.SOURCE),
                    ComplexTask.DivineShield(EntityType.SOURCE)));
            });
            // [RLK_518e] Silvermoon's Might — +2/+2.
            Add(86556, "RLK_518e", card =>
            {
                Require(card.Name == "Silvermoon's Might" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1776
                    && !card.Collectible && card.Text == "+2/+2.", "RLK_518e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [RLK_539] Dar'Khan Drathir — 7-mana 6/6 Warlock Legendary Undead: Lifesteal. At the end of your turn, deal
            // 6 damage to the enemy hero. The Lifesteal keyword is printed; the triggered damage is dealt by this minion,
            // so the shared DamageTask lifesteal pipeline heals its controller for the damage actually dealt.
            Add(84302, "RLK_539", card =>
            {
                Require(card.Name == "Dar'Khan Drathir" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 7 && card.ATK == 6 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.LIFESTEAL] == 1, "RLK_539");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new DamageTask(6, EntityType.OP_HERO) }
                };
            });

            // [RLK_602] Silverfury Stalwart — 6-mana 4/8 Warrior Common: Rush, Elusive, Taunt. All three are shared
            // printed keyword rules; the card needs no script beyond registration.
            Add(84293, "RLK_602", card =>
            {
                Require(card.Name == "Silverfury Stalwart" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 4 && card.Health == 8
                    && card.Collectible && card[GameTag.TAUNT] == 1 && card[GameTag.RUSH] == 1
                    && card[BonusEffects.Elusive] == 1, "RLK_602");
            });

            // [RLK_650] Lingering Zombie — 1-mana 1/1 Druid Common Undead: Deathrattle: Summon a 1/1 Disarmed Zombie with
            // "Deathrattle: Summon a 1/1 Zombie."
            Add(85041, "RLK_650", card =>
            {
                Require(card.Name == "Lingering Zombie" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 1
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_650");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_650t") };
            });
            // [RLK_650t] Disarmed Zombie — 1-mana 1/1 Druid token: Deathrattle: Summon a 1/1 Zombie.
            Add(85043, "RLK_650t", card =>
            {
                Require(card.Name == "Disarmed Zombie" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_650t");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_650t2") };
            });
            // [RLK_650t2] Unarmed Zombie — 1-mana 1/1 Druid token with no effect.
            Add(85045, "RLK_650t2", card =>
            {
                Require(card.Name == "Unarmed Zombie" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && !card.Collectible
                    && card.IsRace(Race.UNDEAD), "RLK_650t2");
            });

            // [RLK_651] Crypt Keeper — 8-mana 4/6 Druid Common Undead with Taunt: Costs (1) less for each Armor you have.
            Add(85046, "RLK_651", card =>
            {
                Require(card.Name == "Crypt Keeper" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 8 && card.ATK == 4 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1, "RLK_651");
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor) };
            });

            // [RLK_833] Foul Egg — 1-mana 0/2 Neutral Common Undead: Deathrattle: Summon a 3/3 Undead Chicken.
            Add(85152, "RLK_833", card =>
            {
                Require(card.Name == "Foul Egg" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 0 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_833");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_833t") };
            });
            // [RLK_833t] Foul Fowl — 3/3 Undead Chicken token.
            Add(85153, "RLK_833t", card =>
            {
                Require(card.Name == "Foul Fowl" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 3 && !card.Collectible
                    && card.IsRace(Race.UNDEAD), "RLK_833t");
            });

            // [RLK_843] Arcane Bolt — 1-mana Mage Common spell: Deal $2 damage. Manathirst (8): Deal $3 damage instead.
            Add(86274, "RLK_843", card =>
            {
                Require(card.Name == "Arcane Bolt" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible
                    && card[ManathirstThresholdTag] == 8, "RLK_843");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t == null || g.State != State.RUNNING) return;
                    int amount = ManathirstRules.Active((IPlayable)s) ? 3 : 2;
                    new DamageTask(amount, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                }) };
            });

            // [RLK_915] Amber Whelp — 3-mana 3/3 Neutral Common Dragon: Battlecry: If you're holding a Dragon, deal 3 damage.
            Add(84387, "RLK_915", card =>
            {
                Require(card.Name == "Amber Whelp" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.DRAGON) && card[GameTag.BATTLECRY] == 1, "RLK_915");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t == null || g.State != State.RUNNING) return;
                    if (HoldingDragon((IPlayable)s))
                        new DamageTask(3, EntityType.TARGET).Process(g, c, s, t, stack);
                }) };
            });

            // [RLK_926] Bloodied Knight — 3-mana 4/5 Neutral Common: At the end of your turn, deal 2 damage to your hero.
            Add(84765, "RLK_926", card =>
            {
                Require(card.Name == "Bloodied Knight" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 4 && card.Health == 5
                    && card.Collectible, "RLK_926");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new DamageTask(2, EntityType.HERO) }
                };
            });

            // [RLK_955] Silvermoon Armorer — 4-mana 4/4 Neutral Common: Rush. Manathirst (7): Gain +2/+2.
            Add(85640, "RLK_955", card =>
            {
                Require(card.Name == "Silvermoon Armorer" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && card.Collectible && card[GameTag.RUSH] == 1 && card[ManathirstThresholdTag] == 7, "RLK_955");
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card, new AddEnchantmentTask("RLK_955e", EntityType.SOURCE));
            });
            // [RLK_955e] Supplied — +2/+2.
            Add(85642, "RLK_955e", card =>
            {
                Require(card.Name == "Supplied" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1776
                    && !card.Collectible && card.Text == "+2/+2.", "RLK_955e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [RLK_957] Wailing Banshee — 1-mana 2/1 Neutral Rare Undead: Deathrattle: Give a random friendly Undead +2/+1.
            Add(85651, "RLK_957", card =>
            {
                Require(card.Name == "Wailing Banshee" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 2 && card.Health == 1
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_957");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var undead = c.BoardZone.Interactable.Where(m => !m.IsDead && m.IsRace(Race.UNDEAD)).ToArray();
                    if (undead.Length == 0) return;
                    var chosen = undead.Length == 1 ? undead[0] : undead[g.Random.Next(undead.Length)];
                    if (undead.Length > 1) g.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_957e"), (IPlayable)s, chosen);
                }) };
            });
            // [RLK_957e] Banshee's Wail — +2/+1.
            Add(86558, "RLK_957e", card =>
            {
                Require(card.Name == "Banshee's Wail" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1776
                    && !card.Collectible && card.Text == "+2/+1.", "RLK_957e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });

            // [RLK_592] Invincible — 8-mana 5/5 Neutral Legendary Undead: Reborn. Battlecry and Deathrattle: Give another
            // random friendly Undead +5/+5 and Taunt.
            Add(86367, "RLK_592", card =>
            {
                Require(card.Name == "Invincible" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 8 && card.ATK == 5 && card.Health == 5
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.REBORN] == 1
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1, "RLK_592");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(GiveInvincibleReins),
                    DeathrattleTask = new CustomTask(GiveInvincibleReins)
                };
            });
            // [RLK_592e] Invincible's Reins — +5/+5.
            Add(86369, "RLK_592e", card =>
            {
                Require(card.Name == "Invincible's Reins" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1776
                    && !card.Collectible && card.Text == "+5/+5.", "RLK_592e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(5)) };
            });

            // ============================================================ PALADIN

            // [RLK_916] Daring Drake — 4-mana 4/4 Paladin Common Dragon: Rush. Battlecry: If you're holding a Dragon,
            // gain +1/+1.
            Add(84388, "RLK_916", card =>
            {
                Require(card.Name == "Daring Drake" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.DRAGON) && card[GameTag.RUSH] == 1
                    && card[GameTag.BATTLECRY] == 1, "RLK_916");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (HoldingDragon((IPlayable)s))
                        Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_916e"), (IPlayable)s, (IPlayable)s);
                }) };
            });
            // [RLK_916e] Bravery — +1/+1.
            Add(95027, "RLK_916e", card =>
            {
                Require(card.Name == "Bravery" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+1/+1", "RLK_916e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [RLK_918] For Quel'Thalas! — 2-mana Paladin Rare spell: Give a friendly minion +3 Attack. Give your hero
            // +2 Attack this turn.
            Add(84395, "RLK_918", card =>
            {
                Require(card.Name == "For Quel'Thalas!" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "RLK_918");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("RLK_918e", EntityType.TARGET),
                        new AddEnchantmentTask("RLK_918e2", EntityType.HERO))
                };
            });
            // [RLK_918e] For Quel'Thalas! — +3 Attack.
            Add(84397, "RLK_918e", card =>
            {
                Require(card.Name == "For Quel'Thalas!" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+3 Attack", "RLK_918e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) };
            });
            // [RLK_918e2] For Quel'Thalas! — +2 Attack this turn (printed TAG_ONE_TURN_EFFECT).
            Add(84996, "RLK_918e2", card =>
            {
                Require(card.Name == "For Quel'Thalas!" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+2 Attack."
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "RLK_918e2");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
            });

            // [RLK_921] Sanguine Soldier — 1-mana 2/1 Paladin Rare: Divine Shield. Battlecry: Deal 2 damage to your hero.
            Add(84737, "RLK_921", card =>
            {
                Require(card.Name == "Sanguine Soldier" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 2 && card.Health == 1
                    && card.Collectible && card[GameTag.DIVINE_SHIELD] == 1 && card[GameTag.BATTLECRY] == 1, "RLK_921");
                card.Power = new Power { PowerTask = new DamageTask(2, EntityType.HERO) };
            });

            // [RLK_922] Seal of Blood — 3-mana Paladin Common spell: Give a minion +3/+3 and Divine Shield. Deal $3 damage
            // to your hero. The printed "$3" is affected by Spell Damage.
            Add(84739, "RLK_922", card =>
            {
                Require(card.Name == "Seal of Blood" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.Collectible, "RLK_922");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("RLK_922e", EntityType.TARGET),
                        ComplexTask.DivineShield(EntityType.TARGET),
                        new DamageTask(3, EntityType.HERO, spellDmg: true))
                };
            });
            // [RLK_922e] Blood Seal — +3/+3.
            Add(95028, "RLK_922e", card =>
            {
                Require(card.Name == "Blood Seal" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+3/+3.", "RLK_922e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });

            // [RLK_923] Feast and Famine — 1-mana Paladin Common spell: Give your hero +3 Attack this turn. Manathirst (4):
            // And Lifesteal.
            Add(84749, "RLK_923", card =>
            {
                Require(card.Name == "Feast and Famine" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible
                    && card[ManathirstThresholdTag] == 4, "RLK_923");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_923e1"), (IPlayable)s, c.Hero);
                    if (ManathirstRules.Active((IPlayable)s))
                        Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_923e3"), (IPlayable)s, c.Hero);
                }) };
            });
            // [RLK_923e1] Feast — +3 Attack this turn (printed TAG_ONE_TURN_EFFECT).
            Add(87293, "RLK_923e1", card =>
            {
                Require(card.Name == "Feast" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+3 Attack this turn."
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "RLK_923e1");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } };
            });
            // [RLK_923e3] Famine — Lifesteal this turn (printed TAG_ONE_TURN_EFFECT).
            Add(87294, "RLK_923e3", card =>
            {
                Require(card.Name == "Famine" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "<b>Lifesteal</b> this turn."
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "RLK_923e3");
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1)) { IsOneTurnEffect = true }
                };
            });

            // ============================================================ HUNTER

            // [RLK_804] Conjured Arrow — 2-mana Hunter Rare spell: Deal $2 damage to a minion. Manathirst (6): Draw that
            // many cards. Spell Damage applies to the damage only; the draw is the printed two cards.
            Add(84007, "RLK_804", card =>
            {
                Require(card.Name == "Conjured Arrow" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible
                    && card[ManathirstThresholdTag] == 6, "RLK_804");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t == null || g.State != State.RUNNING) return;
                    new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                    if (g.State == State.RUNNING && ManathirstRules.Active((IPlayable)s))
                        new DrawTask(2).Process(g, c, s, t, stack);
                }) };
            });

            // ============================================================ PRIEST

            // [RLK_813] Bonecaller — 4-mana 2/5 Priest Rare with Taunt: Deathrattle: Resurrect a friendly Undead that died
            // this game. The shared SummonRandomMinionThatDied(Race.UNDEAD) helper reads the recorded friendly deaths.
            Add(84133, "RLK_813", card =>
            {
                Require(card.Name == "Bonecaller" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 2 && card.Health == 5
                    && card.Collectible && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1, "RLK_813");
                card.ConsumesHistory = true;
                card.Power = new Power { DeathrattleTask = ComplexTask.SummonRandomMinionThatDied(Race.UNDEAD) };
            });

            // [RLK_815] Shadow Word: Undeath — 5-mana Priest Rare spell: Deal $2 damage to all enemies. If a friendly
            // Undead died after your last turn, deal $2 more.
            Add(84206, "RLK_815", card =>
            {
                Require(card.Name == "Shadow Word: Undeath" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 5 && card.Collectible, "RLK_815");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    int amount = UndeadDiedSinceLastTurn((IPlayable)s) ? 4 : 2;
                    new DamageTask(amount, EntityType.ENEMIES, spellDmg: true).Process(g, c, s, t, stack);
                }) };
            });

            // ============================================================ MAGE

            // [RLK_542] Arcsplitter — 3-mana 3/2 Mage Rare: Deathrattle: Add 2 Arcane Bolts (RLK_843) to your hand.
            Add(84421, "RLK_542", card =>
            {
                Require(card.Name == "Arcsplitter" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 2
                    && card.Collectible && card[GameTag.DEATHRATTLE] == 1, "RLK_542");
                card.Power = new Power { DeathrattleTask = new AddCardTo("RLK_843", EntityType.HAND, 2) };
            });

            // [RLK_548] Arcane Wyrm — 1-mana 1/2 Mage Common: Battlecry: Add an Arcane Bolt to your hand.
            Add(85035, "RLK_548", card =>
            {
                Require(card.Name == "Arcane Wyrm" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 2
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_548");
                card.Power = new Power { PowerTask = new AddCardTo("RLK_843", EntityType.HAND) };
            });

            // ============================================================ SHAMAN

            // [RLK_550] Rotgill — 5-mana 3/6 Shaman Legendary Undead: Battlecry: Give your other minions "Deathrattle:
            // Give your minions +1/+1."
            Add(86132, "RLK_550", card =>
            {
                Require(card.Name == "Rotgill" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 3 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_550");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("RLK_550e", EntityType.MINIONS_NOSOURCE) };
            });
            // [RLK_550e] Deathwatch — Deathrattle: Give your minions +1/+1.
            Add(86133, "RLK_550e", card =>
            {
                Require(card.Name == "Deathwatch" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "<b>Deathrattle:</b> Give your minions +1/+1.", "RLK_550e");
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("RLK_550e2", EntityType.MINIONS) };
            });
            // [RLK_550e2] Deathsight — +1/+1.
            Add(98783, "RLK_550e2", card =>
            {
                Require(card.Name == "Deathsight" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+1/+1.", "RLK_550e2");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [RLK_551] Blightblood Berserker — 7-mana 3/8 Shaman Epic Undead: Taunt, Lifesteal, Reborn. Deathrattle: Deal
            // 3 damage to a random enemy. The three keywords are printed and handled by the shared rules.
            Add(86136, "RLK_551", card =>
            {
                Require(card.Name == "Blightblood Berserker" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 7 && card.ATK == 3 && card.Health == 8
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.LIFESTEAL] == 1
                    && card[GameTag.REBORN] == 1 && card[GameTag.DEATHRATTLE] == 1, "RLK_551");
                card.Power = new Power { DeathrattleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 3) };
            });

            // [RLK_552] Unliving Champion — 3-mana 3/2 Shaman Common Undead: Battlecry: If a friendly Undead died after your
            // last turn, summon two 3/2 Zombies (RLK_909t).
            Add(86147, "RLK_552", card =>
            {
                Require(card.Name == "Unliving Champion" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_552");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State == State.RUNNING && UndeadDiedSinceLastTurn((IPlayable)s))
                        new SummonTask("RLK_909t", 2).Process(g, c, s, t, stack);
                }) };
            });

            // [RLK_554] Harkener of Dread — 5-mana 2/2 Shaman Common Undead: Taunt, Reborn. Deathrattle: Summon a 4/4
            // Undead with Taunt (RLK_554t).
            Add(86186, "RLK_554", card =>
            {
                Require(card.Name == "Harkener of Dread" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 2 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.REBORN] == 1
                    && card[GameTag.DEATHRATTLE] == 1, "RLK_554");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_554t") };
            });
            // [RLK_554t] Drakkari Specter — 4-mana 4/4 Shaman token with Taunt.
            Add(90202, "RLK_554t", card =>
            {
                Require(card.Name == "Drakkari Specter" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 4 && card.Health == 4 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1, "RLK_554t");
            });

            // [RLK_909] Deathweaver Aura — 2-mana Shaman Common spell with Overload (1): Give a minion "Deathrattle:
            // Summon two 3/2 Zombies." Overload is the shared printed keyword (OVERLOAD=1).
            Add(84209, "RLK_909", card =>
            {
                Require(card.Name == "Deathweaver Aura" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible
                    && card[GameTag.OVERLOAD] == 1, "RLK_909");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("RLK_909e", EntityType.TARGET) };
            });
            // [RLK_909e] Voodoo Be With You — Deathrattle: Summon two 3/2 Zombies.
            Add(84210, "RLK_909e", card =>
            {
                Require(card.Name == "Voodoo Be With You" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "<b>Deathrattle:</b> Summon two 3/2 Zombies.", "RLK_909e");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_909t", 2) };
            });
            // [RLK_909t] Drakkari Zombie — 3/2 Shaman token; also summoned by RLK_552.
            Add(84211, "RLK_909t", card =>
            {
                Require(card.Name == "Drakkari Zombie" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 3 && card.Health == 2 && !card.Collectible
                    && card.IsRace(Race.UNDEAD), "RLK_909t");
            });

            // [RLK_910] Shadow Suffusion — 3-mana Shaman Rare spell: Give your minions "Deathrattle: Deal 3 damage to a
            // random enemy."
            Add(84212, "RLK_910", card =>
            {
                Require(card.Name == "Shadow Suffusion" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 3 && card.Collectible, "RLK_910");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("RLK_910e", EntityType.MINIONS) };
            });
            // [RLK_910e] Mojo Missile — Deathrattle: Deal 3 damage to a random enemy.
            Add(84218, "RLK_910e", card =>
            {
                Require(card.Name == "Mojo Missile" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "<b>Deathrattle:</b> Deal 3 damage to a random enemy.", "RLK_910e");
                card.Power = new Power { DeathrattleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 3) };
            });

            // [RLK_956] Nerubian Flyer — 2-mana 2/3 Druid Common Undead: Battlecry: If a friendly Undead died after your
            // last turn, summon a 2/2 Nerubian (RLK_956t).
            Add(85649, "RLK_956", card =>
            {
                Require(card.Name == "Nerubian Flyer" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_956");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State == State.RUNNING && UndeadDiedSinceLastTurn((IPlayable)s))
                        new SummonTask("RLK_956t").Process(g, c, s, t, stack);
                }) };
            });
            // [RLK_956t] Nerubian Skitterer — 2/2 Druid token.
            Add(85650, "RLK_956t", card =>
            {
                Require(card.Name == "Nerubian Skitterer" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 2 && !card.Collectible
                    && card.IsRace(Race.UNDEAD), "RLK_956t");
            });

            // ============================================================ ROGUE

            // [RLK_529] Noxious Infiltrator — 4-mana 2/5 Rogue Rare with Poisonous: Battlecry: If a friendly Undead died
            // after your last turn, deal 1 damage to a minion.
            Add(83942, "RLK_529", card =>
            {
                Require(card.Name == "Noxious Infiltrator" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 2 && card.Health == 5
                    && card.Collectible && card[GameTag.POISONOUS] == 1 && card[GameTag.BATTLECRY] == 1, "RLK_529");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t == null || g.State != State.RUNNING) return;
                    if (UndeadDiedSinceLastTurn((IPlayable)s))
                        new DamageTask(1, EntityType.TARGET).Process(g, c, s, t, stack);
                }) };
            });

            // ============================================================ NX2 (March of the Lich King mini-set)

            // [NX2_021] Knight of the Dead — 3-mana 5/5 Paladin Common Undead: Battlecry: Deal 5 damage to your hero.
            // Manathirst (7): Restore 5 Health to your hero instead.
            Add(86655, "NX2_021", card =>
            {
                Require(card.Name == "Knight of the Dead" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 5 && card.Health == 5
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1
                    && card[ManathirstThresholdTag] == 7, "NX2_021");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    if (ManathirstRules.Active((IPlayable)s))
                        new HealTask(5, EntityType.HERO).Process(g, c, s, t, stack);
                    else
                        new DamageTask(5, EntityType.HERO).Process(g, c, s, t, stack);
                }) };
            });

            // [NX2_024] Shambling Chow — 1-mana 2/3 Demon Hunter Common Undead: Rush. Deathrattle: Deal 4 damage to your
            // hero.
            Add(86669, "NX2_024", card =>
            {
                Require(card.Name == "Shambling Chow" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 2 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1
                    && card[GameTag.DEATHRATTLE] == 1, "NX2_024");
                card.Power = new Power { DeathrattleTask = new DamageTask(4, EntityType.HERO) };
            });

            // ============================================================ WAVE 2 — DEMON HUNTER

            // [RLK_206] Mark of Scorn — 2-mana Demon Hunter Common spell: Draw a card. If it's not a minion, deal $4 damage
            // to the lowest Health enemy.
            Add(84230, "RLK_206", card =>
            {
                Require(card.Name == "Mark of Scorn" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "RLK_206");
                card.Power = new Power { PowerTask = new CustomTask(MarkOfScorn) };
            });

            // [RLK_208] Fel'dorei Warband — 4-mana Demon Hunter Common spell: Deal $4 damage. If your deck has no minions,
            // summon four 1/1 Illidari with Rush (BT_036t, Illidari Initiate).
            Add(84233, "RLK_208", card =>
            {
                Require(card.Name == "Fel'dorei Warband" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_208");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(FeldoreiWarband) };
            });

            // [RLK_209] Unleash Fel — 1-mana Demon Hunter Rare spell: Deal $1 damage to all enemies. Manathirst (6): With
            // Lifesteal. The spell temporarily carries the LIFESTEAL tag while the shared DamageTask resolves, so the
            // ordinary lifesteal pipeline heals the hero for the damage actually dealt.
            Add(84235, "RLK_209", card =>
            {
                Require(card.Name == "Unleash Fel" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible
                    && card[ManathirstThresholdTag] == 6, "RLK_209");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    bool lifesteal = ManathirstRules.Active((IPlayable)s);
                    if (lifesteal) s[GameTag.LIFESTEAL] = 1;
                    try { new DamageTask(1, EntityType.ENEMIES, spellDmg: true).Process(g, c, s, t, stack); }
                    finally { if (lifesteal) s[GameTag.LIFESTEAL] = 0; }
                }) };
            });

            // [RLK_211] Deal with a Devil — 5-mana Demon Hunter Rare spell: Summon two 3/3 Felfiends with Lifesteal. If
            // your deck has no minions, summon two more.
            Add(84240, "RLK_211", card =>
            {
                Require(card.Name == "Deal with a Devil" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 5 && card.Collectible, "RLK_211");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    new SummonTask("RLK_211t", 2).Process(g, c, s, t, stack);
                    if (g.State == State.RUNNING && c.DeckZone.All(p => p.Card.Type != CardType.MINION))
                        new SummonTask("RLK_211t", 2).Process(g, c, s, t, stack);
                }) };
            });
            // [RLK_211t] Felfiend — 3-mana 3/3 Demon Hunter Demon token with Lifesteal.
            Add(86611, "RLK_211t", card =>
            {
                Require(card.Name == "Felfiend" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 3 && !card.Collectible
                    && card.IsRace(Race.DEMON) && card[GameTag.LIFESTEAL] == 1, "RLK_211t");
            });

            // ============================================================ WAVE 2 — HUNTER

            // [RLK_819] Eversong Portal — 4-mana Hunter Rare spell: Summon $1 4/4 Lynx with Rush (improved by Spell Damage).
            Add(84266, "RLK_819", card =>
            {
                Require(card.Name == "Eversong Portal" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_819");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    int count = 1 + Math.Max(0, SpellDamageRules.Bonus((IPlayable)s));
                    new SummonTask("RLK_819t", count).Process(g, c, s, t, stack);
                }) };
            });
            // [RLK_819t] Eversong Lynx — 4-mana 4/4 Hunter Beast token with Rush.
            Add(84730, "RLK_819t", card =>
            {
                Require(card.Name == "Eversong Lynx" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 4 && card.Health == 4 && !card.Collectible
                    && card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1, "RLK_819t");
            });

            // [RLK_826] Silvermoon Farstrider — 2-mana 2/3 Hunter Rare: Battlecry: Give all Arcane spells in your hand
            // Spell Damage +1.
            Add(84393, "RLK_826", card =>
            {
                Require(card.Name == "Silvermoon Farstrider" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 3
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_826");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var spell in c.HandZone.Where(p => p.Card.Type == CardType.SPELL
                        && p.Card[GameTag.SPELL_SCHOOL] == 1).ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_826e"), (IPlayable)s, spell);
                }) };
            });
            // [RLK_826e] Silvermoon Farstrider Spellpower — Spell Damage +1.
            Add(98633, "RLK_826e", card =>
            {
                Require(card.Name == "Silvermoon Farstrider Spellpower" && card.Type == CardType.ENCHANTMENT
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "<b>Spell Damage +1</b>.", "RLK_826e");
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) };
            });

            // ============================================================ WAVE 2 — MAGE

            // [RLK_543] Magister's Apprentice — 2-mana 3/2 Mage Common: Your Arcane spells cost (1) less.
            Add(84426, "RLK_543", card =>
            {
                Require(card.Name == "Magister's Apprentice" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 3 && card.Health == 2
                    && card.Collectible, "RLK_543");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL
                            && p.Card[GameTag.SPELL_SCHOOL] == 1)
                    }
                };
            });

            // [RLK_544] Arcane Defenders — 8-mana Mage Rare spell: Summon two 5/6 Golems with Taunt and Elusive.
            Add(84428, "RLK_544", card =>
            {
                Require(card.Name == "Arcane Defenders" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 8 && card.Collectible, "RLK_544");
                card.Power = new Power { PowerTask = new SummonTask("RLK_544t", 2) };
            });
            // [RLK_544t] Golem Guardian — 5-mana 5/6 Mage token with Taunt and Elusive.
            Add(84427, "RLK_544t", card =>
            {
                Require(card.Name == "Golem Guardian" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 5 && card.Health == 6 && !card.Collectible
                    && card[GameTag.TAUNT] == 1 && card[BonusEffects.Elusive] == 1, "RLK_544t");
            });

            // ============================================================ WAVE 2 — PRIEST

            // [RLK_812] Animate Dead — 1-mana Priest Rare spell: Resurrect a friendly minion that costs (3) or less.
            Add(84132, "RLK_812", card =>
            {
                Require(card.Name == "Animate Dead" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible, "RLK_812");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(AnimateDead) };
            });

            // ============================================================ WAVE 2 — SHAMAN

            // [RLK_960] Embers of Strength — 2-mana Warrior Rare spell: Summon two 1/2 Guards with Taunt. Manathirst (6):
            // Give them +1/+2.
            Add(86417, "RLK_960", card =>
            {
                Require(card.Name == "Embers of Strength" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible
                    && card[ManathirstThresholdTag] == 6, "RLK_960");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask(EmbersOfStrength) };
            });
            // [RLK_960t] Emberbound Guard — 1-mana 1/2 Warrior token with Taunt.
            Add(90849, "RLK_960t", card =>
            {
                Require(card.Name == "Emberbound Guard" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 2 && !card.Collectible
                    && card[GameTag.TAUNT] == 1, "RLK_960t");
            });
            // [RLK_960e] Empowered Embers — +1/+2.
            Add(86500, "RLK_960e", card =>
            {
                Require(card.Name == "Empowered Embers" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARRIOR
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+1/+2.", "RLK_960e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // ============================================================ WAVE 2 — NEUTRAL

            // [RLK_216] Rotten Rodent — 2-mana 2/1 Rogue Common Undead: Battlecry: Reduce the Cost of all Deathrattle cards
            // in your deck by (1).
            Add(84383, "RLK_216", card =>
            {
                Require(card.Name == "Rotten Rodent" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 1
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_216");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var card in c.DeckZone.Where(p => p.Card[GameTag.DEATHRATTLE] == 1).ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_216e"), (IPlayable)s, card);
                }) };
            });
            // [RLK_216e] Rotten — Costs (1) less.
            Add(84384, "RLK_216e", card =>
            {
                Require(card.Name == "Rotten" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.ROGUE
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Costs (1) less.", "RLK_216e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // [RLK_531] Infantry Reanimator — 5-mana 4/4 Warlock Common: Battlecry: Resurrect a friendly Undead. Give it
            // Reborn.
            Add(84238, "RLK_531", card =>
            {
                Require(card.Name == "Infantry Reanimator" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 4 && card.Health == 4
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_531");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(ResurrectUndeadWithReborn) };
            });

            // [RLK_535] Savage Ymirjar — 5-mana 7/7 Warlock Rare Undead: Rush. Battlecry: Discard 2 cards.
            Add(84273, "RLK_535", card =>
            {
                Require(card.Name == "Savage Ymirjar" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 7 && card.Health == 7
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1
                    && card[GameTag.BATTLECRY] == 1, "RLK_535");
                card.Power = new Power { PowerTask = ComplexTask.DiscardRandomCard(2) };
            });

            // [RLK_536] Shallow Grave — 2-mana Warlock Epic spell: Trigger a friendly minion's Deathrattle, then destroy it.
            Add(84288, "RLK_536", card =>
            {
                Require(card.Name == "Shallow Grave" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "RLK_536");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_DEATHRATTLE, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(ShallowGrave) };
            });

            // [RLK_537] Twisted Tether — 4-mana Warlock Rare spell: Destroy a minion. Give its stats to a random Undead in
            // your hand.
            Add(84289, "RLK_537", card =>
            {
                Require(card.Name == "Twisted Tether" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_537");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(TwistedTether) };
            });
            // [RLK_537e] Twisted Tether — Increased stats (script-tag values from the destroyed minion).
            Add(86738, "RLK_537e", card =>
            {
                Require(card.Name == "Twisted Tether" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARLOCK
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Increased stats.", "RLK_537e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } };
            });

            // [RLK_600] Sunfire Smithing — 4-mana Warrior Rare spell: Equip a 4/2 Sword. Give a random minion in your hand
            // +4/+2.
            Add(84291, "RLK_600", card =>
            {
                Require(card.Name == "Sunfire Smithing" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_600");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    new WeaponTask("RLK_600t").Process(g, c, s, t, stack);
                    var minions = c.HandZone.OfType<Minion>().ToArray();
                    if (minions.Length == 0) return;
                    var chosen = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                    if (minions.Length > 1) g.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_600e"), (IPlayable)s, chosen);
                }) };
            });
            // [RLK_600t] Flamberge — 4-mana 4/2 Warrior weapon token.
            Add(86415, "RLK_600t", card =>
            {
                Require(card.Name == "Flamberge" && card.Type == CardType.WEAPON && card.Class == CardClass.WARRIOR
                    && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 4 && card.Health == 2 && !card.Collectible, "RLK_600t");
            });
            // [RLK_600e] Overheated — +4/+2.
            Add(86414, "RLK_600e", card =>
            {
                Require(card.Name == "Overheated" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARRIOR
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+4/+2.", "RLK_600e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(2)) };
            });

            // [RLK_601] Last Stand — 1-mana Warrior Rare spell: Draw a Taunt minion. Manathirst (7): Double its stats.
            Add(84292, "RLK_601", card =>
            {
                Require(card.Name == "Last Stand" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible
                    && card[ManathirstThresholdTag] == 7, "RLK_601");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask(DrawTauntMinion) };
            });
            // [RLK_601e] Stalwart Stand — Stats Doubled (script-tag values equal to the drawn minion's own stats).
            Add(84327, "RLK_601e", card =>
            {
                Require(card.Name == "Stalwart Stand" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARRIOR
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Stats Doubled.", "RLK_601e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } };
            });

            // [RLK_653] Infectious Ghoul — 5-mana 5/4 Neutral Rare Undead: Deathrattle: Give a random friendly minion
            // "Deathrattle: Summon an Infectious Ghoul."
            Add(85048, "RLK_653", card =>
            {
                Require(card.Name == "Infectious Ghoul" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 5 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_653");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var minions = c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                    if (minions.Length == 0) return;
                    var chosen = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                    if (minions.Length > 1) g.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_653e"), (IPlayable)s, chosen);
                }) };
            });
            // [RLK_653e] Infected — Deathrattle: Summon an Infectious Ghoul.
            Add(86167, "RLK_653e", card =>
            {
                Require(card.Name == "Infected" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "<b>Deathrattle:</b> Summon an Infectious Ghoul.", "RLK_653e");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_653") };
            });

            // [RLK_656] Chitinous Plating — 2-mana Druid Rare spell: Gain 4 Armor. At the start of your next turn, gain 4 more.
            Add(85051, "RLK_656", card =>
            {
                Require(card.Name == "Chitinous Plating" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "RLK_656");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new ArmorTask(4), new AddEnchantmentTask("RLK_656e", EntityType.HERO))
                };
            });
            // [RLK_656e] Molting — Gain 4 Armor next turn. One delayed start-of-turn trigger on the hero, then removed.
            Add(86212, "RLK_656e", card =>
            {
                Require(card.Name == "Molting" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Gain 4 Armor next turn.", "RLK_656e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new ArmorTask(4), RemoveAfterTriggered = true }
                };
            });

            // [RLK_824] Arms Dealer — 1-mana 1/2 Neutral Common Undead: After you summon an Undead, give it +1 Attack.
            Add(84370, "RLK_824", card =>
            {
                Require(card.Name == "Arms Dealer" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD), "RLK_824");
                // Established "after you summon" shape (Security Automaton TSC_928 / Darkshire Councilman OG_113):
                // AFTER_SUMMON fires for every other friendly minion entering play; MINIONS_EXCEPT_SELF keeps the
                // trigger from buffing the Arms Dealer's own body, so playing it alone leaves it a 1/2.
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.UNDEAD)),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion summoned && !summoned.IsDead && summoned.IsRace(Race.UNDEAD))
                                Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_824e"), (IPlayable)s, summoned);
                        })
                    }
                };
            });
            // [RLK_824e] Undead Fortitude — +1 Attack.
            Add(84371, "RLK_824e", card =>
            {
                Require(card.Name == "Undead Fortitude" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+1 Attack.", "RLK_824e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [RLK_867] Vrykul Necrolyte — 2-mana 2/2 Neutral Common Undead: Battlecry: Give a friendly minion "Deathrattle:
            // Summon a 2/2 Zombie with Rush."
            Add(90850, "RLK_867", card =>
            {
                Require(card.Name == "Vrykul Necrolyte" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_867");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("RLK_867e", EntityType.TARGET) };
            });
            // [RLK_867e] It's Necro-Lit — Deathrattle: Summon a 2/2 Zombie with Rush (RLK_018t, Rampaging Zombie).
            Add(96192, "RLK_867e", card =>
            {
                Require(card.Name == "It's Necro-Lit" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "<b>Deathrattle:</b> Summon a 2/2 Zombie with <b>Rush</b>.", "RLK_867e");
                card.Power = new Power { DeathrattleTask = new SummonTask("RLK_018t") };
            });

            // [RLK_652] Unending Swarm — 6-mana Druid Common spell: Resurrect all friendly minions that cost (2) or less.
            Add(85047, "RLK_652", card =>
            {
                Require(card.Name == "Unending Swarm" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 6 && card.Collectible, "RLK_652");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(UnendingSwarm) };
            });

            // ============================================================ WAVE 2 — NX2 MINI-SET

            // [NX2_002] Spectral Trainee — 3-mana 1/4 Mage Rare Undead: After you cast a spell, deal 1 damage to all enemy
            // minions.
            Add(86439, "NX2_002", card =>
            {
                Require(card.Name == "Spectral Trainee" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 1 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD), "NX2_002");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new DamageTask(1, EntityType.OP_MINIONS)
                    }
                };
            });

            // [NX2_006] Jolly Roger — 1-mana 1/3 Rogue Common Pirate: After your hero attacks, summon a 1/1 Undead
            // Pirate.
            Add(86487, "NX2_006", card =>
            {
                Require(card.Name == "Jolly Roger" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 3
                    && card.Collectible, "NX2_006");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new SummonTask("NX2_006t")
                    }
                };
            });
            // [NX2_006t] Zombie Pirate — 1-mana 1/1 Rogue Undead Pirate token.
            Add(86488, "NX2_006t", card =>
            {
                Require(card.Name == "Zombie Pirate" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card.IsRace(Race.PIRATE), "NX2_006t");
            });

            // [NX2_007] Frostfin Chomper — 3-mana 2/3 Shaman Rare Elemental: Battlecry: If you played an Elemental last turn,
            // summon three 1/1 Murlocs.
            Add(86502, "NX2_007", card =>
            {
                Require(card.Name == "Frostfin Chomper" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "NX2_007");
                card.PoweredUpWhen(LegacyPoweredUpRules.PlayedElementalLastTurn);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State == State.RUNNING && LegacyPoweredUpRules.PlayedElementalLastTurn((IPlayable)s))
                        new SummonTask("NX2_007t", 3).Process(g, c, s, t, stack);
                }) };
            });
            // [NX2_007t] Chillgill — 1-mana 1/1 Shaman Murloc token.
            Add(86503, "NX2_007t", card =>
            {
                Require(card.Name == "Chillgill" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && !card.Collectible
                    && card.IsRace(Race.MURLOC), "NX2_007t");
            });

            // [NX2_012] Rake — 2-mana Druid Rare spell: Give your hero +2 Attack this turn. Deal damage equal to your hero's
            // Attack to a minion.
            Add(86510, "NX2_012", card =>
            {
                Require(card.Name == "Rake" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "NX2_012");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Rake) };
            });
            // [NX2_012e] Rake — +2 Attack this turn (printed TAG_ONE_TURN_EFFECT).
            Add(86511, "NX2_012e", card =>
            {
                Require(card.Name == "Rake" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+2 Attack this turn."
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "NX2_012e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
            });

            // [NX2_016] Nofin's Imp-ossible — 2-mana Warlock Rare spell: Give all friendly Demons and Murlocs "Deathrattle:
            // Summon a 2/2 Imploc."
            Add(86595, "NX2_016", card =>
            {
                Require(card.Name == "Nofin's Imp-ossible" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "NX2_016");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var minion in c.BoardZone.Interactable.Where(m => !m.IsDead
                        && (m.IsRace(Race.DEMON) || m.IsRace(Race.MURLOC))).ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("NX2_016e"), (IPlayable)s, minion);
                }) };
            });
            // [NX2_016e] Nofin's Imp-ossible — Deathrattle: Summon a 2/2 Imploc.
            Add(94791, "NX2_016e", card =>
            {
                Require(card.Name == "Nofin's Imp-ossible" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARLOCK
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "<b>Deathrattle:</b> Summon a 2/2 Imploc.", "NX2_016e");
                card.Power = new Power { DeathrattleTask = new SummonTask("NX2_016t") };
            });
            // [NX2_016t] Imploc — 2-mana 2/2 Warlock Murloc token.
            Add(86596, "NX2_016t", card =>
            {
                Require(card.Name == "Imploc" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 2 && !card.Collectible
                    && card.IsRace(Race.MURLOC), "NX2_016t");
            });

            // [NX2_017] Plague Eruption — 3-mana Warlock Common spell: Deal $2 damage to all minions. If you've discarded
            // a card this game, deal $1 more.
            Add(86597, "NX2_017", card =>
            {
                Require(card.Name == "Plague Eruption" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.Collectible, "NX2_017");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    int amount = c.NumDiscardedThisGame > 0 ? 3 : 2;
                    new DamageTask(amount, EntityType.ALLMINIONS, spellDmg: true).Process(g, c, s, t, stack);
                }) };
            });

            // [NX2_027] Fleshshaper — 6-mana 3/8 Warrior Common Undead with Taunt: Battlecry: If you have 5 or more Armor,
            // summon a copy of this.
            Add(86691, "NX2_027", card =>
            {
                Require(card.Name == "Fleshshaper" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 3 && card.Health == 8
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1
                    && card[GameTag.BATTLECRY] == 1, "NX2_027");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State == State.RUNNING && c.Hero.Armor >= 5)
                        new SummonCopyTask(EntityType.SOURCE).Process(g, c, s, t, stack);
                }) };
            });

            // [NX2_051] Darkfallen Shadow — 3-mana 3/3 Neutral Common Undead: Rush. Manathirst (6): Gain Reborn.
            Add(94889, "NX2_051", card =>
            {
                Require(card.Name == "Darkfallen Shadow" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1
                    && card[ManathirstThresholdTag] == 6, "NX2_051");
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card, ComplexTask.Create(
                    new SetGameTagTask(GameTag.REBORN, 1, EntityType.SOURCE),
                    new SetGameTagTask(GameTag.HAS_BEEN_REBORN, 0, EntityType.SOURCE)));
            });

            // ============================================================ ROUND 5 — NEUTRAL

            // [RLK_219] Sunfury Clergy — 3-mana 2/4 Neutral Common: Battlecry: Restore #3 Health to all friendly characters.
            // Manathirst (6): Restore #6 Health instead.
            Add(86559, "RLK_219", card =>
            {
                Require(card.Name == "Sunfury Clergy" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && card.Collectible && card[GameTag.BATTLECRY] == 1 && card[ManathirstThresholdTag] == 6, "RLK_219");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    int amount = ManathirstRules.Active((IPlayable)s) ? 6 : 3;
                    new HealTask(amount, EntityType.FRIENDS).Process(g, c, s, t, stack);
                }) };
            });

            // [RLK_220] Tenacious San'layn — 5-mana 4/6 Neutral Rare Undead: Lifesteal. Whenever this attacks, deal 2 damage to
            // the enemy hero. The attack trigger deals its damage through this minion, so the shared lifesteal pipeline
            // heals its controller for the attack and the trigger together.
            Add(86572, "RLK_220", card =>
            {
                Require(card.Name == "Tenacious San'layn" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 4 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.LIFESTEAL] == 1, "RLK_220");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new DamageTask(2, EntityType.OP_HERO)
                    }
                };
            });

            // [RLK_593] Lor'themar Theron — 7-mana 7/7 Neutral Legendary: Battlecry: Double the stats of all minions in your
            // deck. The official RLK_593e enchant adds the minion's current Attack and Health again through script tags.
            Add(86383, "RLK_593", card =>
            {
                Require(card.Name == "Lor'themar Theron" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 7 && card.ATK == 7 && card.Health == 7
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_593");
                card.Power = new Power { PowerTask = new CustomTask(DoubleDeckMinions) };
            });
            // [RLK_593e] Superior Strategy — Doubled Attack and Health (script-tag values equal to the minion's stats).
            Add(86384, "RLK_593e", card =>
            {
                Require(card.Name == "Superior Strategy" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1776
                    && !card.Collectible && card.Text == "Doubled Attack and Health.", "RLK_593e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } };
            });

            // [RLK_607] Disruptive Spellbreaker — 5-mana 4/6 Warrior Epic: At the end of your turn, your opponent discards a
            // spell.
            Add(84299, "RLK_607", card =>
            {
                Require(card.Name == "Disruptive Spellbreaker" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 4 && card.Health == 6
                    && card.Collectible, "RLK_607");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask(OpponentDiscardsSpell)
                    }
                };
            });

            // [RLK_830] Flesh Behemoth — 9-mana 4/8 Neutral Rare Undead with Taunt: Deathrattle: Draw another Undead and summon
            // a copy of it.
            Add(84692, "RLK_830", card =>
            {
                Require(card.Name == "Flesh Behemoth" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 9 && card.ATK == 4 && card.Health == 8
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1
                    && card[GameTag.DEATHRATTLE] == 1, "RLK_830");
                card.Power = new Power { DeathrattleTask = new CustomTask(DrawUndeadAndSummonCopy) };
            });

            // [RLK_845] Mind Eater — 2-mana 3/2 Priest Common Undead: Deathrattle: Add a copy of a card in your opponent's deck
            // to your hand.
            Add(90644, "RLK_845", card =>
            {
                Require(card.Name == "Mind Eater" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 3 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_845");
                card.Power = new Power { DeathrattleTask = new CustomTask(CopyOpponentDeckCard) };
            });

            // [RLK_970] Hawkstrider Rancher — 3-mana 2/5 Neutral Epic: Whenever you play a minion, give it +1/+1 and
            // "Deathrattle: Summon a 1/1 Hawkstrider."
            Add(87301, "RLK_970", card =>
            {
                Require(card.Name == "Hawkstrider Rancher" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 5
                    && card.Collectible, "RLK_970");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(GiveHawkriding)
                    }
                };
            });
            // [RLK_970e] Hawkriding — +1/+1. Deathrattle: Summon a 1/1 Hawkstrider.
            Add(87302, "RLK_970e", card =>
            {
                Require(card.Name == "Hawkriding" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "+1/+1. <b>Deathrattle:</b> Summon a 1/1 Hawkstrider.", "RLK_970e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.AttackHealth_N(1)),
                    DeathrattleTask = new SummonTask("RLK_970t")
                };
            });
            // [RLK_970t] Hawkstrider — 1-mana 1/1 Neutral Beast token.
            Add(87303, "RLK_970t", card =>
            {
                Require(card.Name == "Hawkstrider" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && !card.Collectible
                    && card.IsRace(Race.BEAST), "RLK_970t");
            });

            // [RLK_951] Coroner — 2-mana 2/2 Neutral Rare: Battlecry: Freeze an enemy minion. Manathirst (6): Silence it first.
            Add(85604, "RLK_951", card =>
            {
                Require(card.Name == "Coroner" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && card.Collectible && card[GameTag.BATTLECRY] == 1 && card[ManathirstThresholdTag] == 6, "RLK_951");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Coroner) };
            });

            // ============================================================ ROUND 5 — DEATH KNIGHT

            // [RLK_120] Meat Grinder — 3-mana 3/4 Death Knight Epic Mechanical: Battlecry: Shred a random minion in your deck
            // to gain 4 Corpses. "Shred" removes the chosen deck minion from the game without a board death; the 4 Corpses
            // come from the shared CorpseRules counter (only in a Corpses-enabled game).
            Add(80088, "RLK_120", card =>
            {
                Require(card.Name == "Meat Grinder" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "RLK_120");
                card.Power = new Power { PowerTask = new CustomTask(MeatGrinder) };
            });

            // ============================================================ ROUND 5 — WARRIOR

            // [RLK_603] Light of the Phoenix — 4-mana Warrior Common spell: Draw 2 cards. Costs (1) less for each damaged
            // friendly character.
            Add(84623, "RLK_603", card =>
            {
                Require(card.Name == "Light of the Phoenix" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_603");
                card.PoweredUpWhen(HasDamagedFriendlyCharacter);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => DamagedFriendlyCharacters(p.Controller)),
                    PowerTask = new DrawTask(2)
                };
            });

            // [RLK_605] Blazing Power — 2-mana Warrior Common spell: Give a minion +1/+1. Repeat for each damaged friendly
            // character.
            Add(84296, "RLK_605", card =>
            {
                Require(card.Name == "Blazing Power" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "RLK_605");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(BlazingPower) };
            });
            // [RLK_605e] On Fire! — +1/+1.
            Add(84329, "RLK_605e", card =>
            {
                Require(card.Name == "On Fire!" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARRIOR
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+1/+1.", "RLK_605e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [RLK_609] Sunfury Champion — 1-mana 1/3 Warrior Epic: After you cast a Fire spell, deal 1 damage to all minions.
            Add(84301, "RLK_609", card =>
            {
                Require(card.Name == "Sunfury Champion" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 3
                    && card.Collectible, "RLK_609");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => ScorchingWinds.IsFireSpell(p)),
                        SingleTask = new DamageTask(1, EntityType.ALLMINIONS)
                    }
                };
            });

            // ============================================================ ROUND 5 — PRIEST

            // [RLK_829] Grave Digging — 4-mana Priest Epic spell: Draw 2 cards. Costs (1) if a friendly Undead died after your
            // last turn.
            Add(84586, "RLK_829", card =>
            {
                Require(card.Name == "Grave Digging" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_829");
                card.ConsumesHistory = true;
                card.PoweredUpWhen(UndeadDiedSinceLastTurn);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET, new SelfCondition(p => UndeadDiedSinceLastTurn(p))),
                    PowerTask = new DrawTask(2)
                };
            });

            // [RLK_832] High Cultist Basaleph — 4-mana 3/5 Priest Legendary: Battlecry: Resurrect all friendly Undead that died
            // after your last turn.
            Add(84857, "RLK_832", card =>
            {
                Require(card.Name == "High Cultist Basaleph" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 3 && card.Health == 5
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_832");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(ResurrectRecentUndead) };
            });

            // ============================================================ ROUND 5 — DRUID

            // [RLK_654] Beetlemancy — 5-mana Druid Rare spell: Choose One - Gain 12 Armor; or Summon two 3/3 Beetles with Taunt.
            ChooseOneOptions.Overrides["RLK_654"] = new[] { "RLK_654a", "RLK_654b" };
            Add(85049, "RLK_654", card =>
            {
                Require(card.Name == "Beetlemancy" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 5 && card.Collectible
                    && card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1, "RLK_654");
            });
            // [RLK_654a] Beetle Juice — Gain 12 Armor.
            Add(86224, "RLK_654a", card =>
            {
                Require(card.Name == "Beetle Juice" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && card.Cost == 5 && !card.Collectible
                    && card.Text == "Gain 12 Armor." && !card.ChooseOne, "RLK_654a");
                card.Power = new Power { PowerTask = new ArmorTask(12) };
            });
            // [RLK_654b] Bug Snacks — Summon two 3/3 Beetles with Taunt.
            Add(86225, "RLK_654b", card =>
            {
                Require(card.Name == "Bug Snacks" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && card.Cost == 5 && !card.Collectible
                    && card.Text == "Summon two 3/3 Beetles with <b>Taunt</b>." && !card.ChooseOne, "RLK_654b");
                card.Power = new Power { PowerTask = new SummonTask("RLK_654t", 2) };
            });
            // [RLK_654t] Beetle — 3-mana 3/3 Druid Beast token with Taunt.
            Add(86175, "RLK_654t", card =>
            {
                Require(card.Name == "Beetle" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 3 && !card.Collectible
                    && card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1, "RLK_654t");
            });

            // ============================================================ ROUND 5 — SHAMAN

            // [RLK_553] Prescience — 4-mana Shaman Rare spell: Draw 2 minions. For each that costs (5) or more, summon a 2/3
            // Spirit with Taunt.
            Add(86150, "RLK_553", card =>
            {
                Require(card.Name == "Prescience" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_553");
                card.Power = new Power { PowerTask = new CustomTask(Prescience) };
            });
            // [RLK_553t] Ghastly Apparition — 2-mana 2/3 Shaman Undead token with Taunt.
            Add(86140, "RLK_553t", card =>
            {
                Require(card.Name == "Ghastly Apparition" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 3 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1, "RLK_553t");
            });

            // [NX2_009] Cold Storage — 1-mana Shaman Rare spell: Freeze a minion. Add a copy of it to your hand.
            Add(86505, "NX2_009", card =>
            {
                Require(card.Name == "Cold Storage" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible, "NX2_009");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.Freeze(EntityType.TARGET),
                        new CopyTask(EntityType.TARGET, Zone.HAND))
                };
            });

            // [NX2_020] Cannibalize — 4-mana Priest Rare spell: Destroy a minion. Restore its Health to all friendly characters.
            Add(86624, "NX2_020", card =>
            {
                Require(card.Name == "Cannibalize" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "NX2_020");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Cannibalize) };
            });

            // ============================================================ ROUND 5 — WARLOCK

            // [RLK_532] Walking Dead — 3-mana 2/5 Warlock Common Undead with Taunt: If you discard this minion, summon it.
            // The HAND-activated DISCARD trigger follows Silverware Golem (KAR_205) and WON_098.
            Add(84248, "RLK_532", card =>
            {
                Require(card.Name == "Walking Dead" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 5
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1, "RLK_532");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DISCARD)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new SummonTask("RLK_532")
                    }
                };
            });

            // [RLK_534] Soul Barrage — 4-mana Warlock Rare spell: When you play or discard this, deal $5 damage randomly split
            // among all enemies. The play task and the HAND-activated DISCARD trigger share the same five 1-damage hits;
            // Spell Damage raises the number of hits from the printed $5.
            Add(84267, "RLK_534", card =>
            {
                Require(card.Name == "Soul Barrage" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "RLK_534");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(SoulBarrage),
                    Trigger = new Trigger(TriggerType.DISCARD)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(SoulBarrage)
                    }
                };
            });

            // ============================================================ ROUND 5 — DISCOVER / RANDOM POOLS

            // [RLK_116] Necrotic Mortician — 2-mana 2/3 Death Knight Common: Battlecry: If a friendly Undead died after your
            // last turn, Discover an Unholy Rune card. Same history window and unholy-rune pool as the CORE_RLK_116
            // reprint (NecroticMortician), with RLK_116's own recipe DBF.
            Add(80083, "RLK_116", card =>
            {
                Require(card.Name == "Necrotic Mortician" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 3
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_116");
                card.ConsumesHistory = true;
                card.PoweredUpWhen(UndeadDiedSinceLastTurn);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    if (!UndeadDiedSinceLastTurn((IPlayable)s)) return;
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                    ctx.Discover(CoreHistoryExtPools.Unholy(), recipeDbfId: 80083);
                }) };
            });

            // [RLK_547] Prismatic Elemental — 2-mana 1/3 Mage Epic Elemental: Battlecry: Discover a spell from any class.
            // It costs (1) less.
            Add(85034, "RLK_547", card =>
            {
                Require(card.Name == "Prismatic Elemental" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 1 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "RLK_547");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                    ctx.Discover(AnyClassSpellPool(), afterChoose: new AddEnchantmentTask("RLK_547e", EntityType.TARGET),
                        recipeDbfId: 85034);
                }) };
            });
            // [RLK_547e] Strange Energy — Costs (1) less.
            Add(93962, "RLK_547e", card =>
            {
                Require(card.Name == "Strange Energy" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.MAGE
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Costs (1) less.", "RLK_547e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // [RLK_590] The Sunwell — 9-mana Neutral Legendary spell: Fill your hand with random spells. Costs (1) less for
            // each other card in your hand.
            Add(86228, "RLK_590", card =>
            {
                Require(card.Name == "The Sunwell" && card.Type == CardType.SPELL && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 9 && card.Collectible, "RLK_590");
                card.PoweredUpWhen(HasOtherHandCard);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => Math.Max(0, CostRules.HandCountForCost(p) - 1)),
                    PowerTask = new CustomTask(TheSunwell)
                };
            });

            // [RLK_831] Plaguespreader — 4-mana 4/4 Neutral Epic Undead: Deathrattle: Transform a random minion in your
            // opponent's hand into a Plaguespreader.
            Add(84856, "RLK_831", card =>
            {
                Require(card.Name == "Plaguespreader" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_831");
                card.Power = new Power { DeathrattleTask = new CustomTask(Plaguespreader) };
            });

            // [RLK_834] Nerubian Vizier — 3-mana 2/4 Neutral Common Undead: Battlecry: Discover a spell. If a friendly Undead
            // died after your last turn, it costs (2) less.
            Add(85154, "RLK_834", card =>
            {
                Require(card.Name == "Nerubian Vizier" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_834");
                card.ConsumesHistory = true;
                card.PoweredUpWhen(UndeadDiedSinceLastTurn);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    bool discount = UndeadDiedSinceLastTurn((IPlayable)s);
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                    ctx.Discover(OfflinePoolFilter.Discover(type: CardType.SPELL),
                        afterChoose: discount ? new AddEnchantmentTask("RLK_834e", EntityType.TARGET) : null,
                        recipeDbfId: 85154);
                }) };
            });
            // [RLK_834e] Nerubian Vision — Costs (2) less.
            Add(85155, "RLK_834e", card =>
            {
                Require(card.Name == "Nerubian Vision" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Costs (2) less.", "RLK_834e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
            });

            // [RLK_914] Umbral Geist — 2-mana 3/1 Neutral Common Undead: Deathrattle: Add a random Shadow spell to your hand.
            Add(84243, "RLK_914", card =>
            {
                Require(card.Name == "Umbral Geist" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 3 && card.Health == 1
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_914");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                    var chosen = ctx.PickRandomCard(OfflinePoolDeclarations.ShadowSpell(), recipeDbfId: 84243);
                    if (chosen != null) new AddCardTo(chosen, EntityType.HAND).Process(g, c, s, t, stack);
                }) };
            });

            // [RLK_917] Flight of the Bronze — 1-mana Paladin Rare spell: Discover a Dragon. Manathirst (7): Summon a 5/5
            // Drake with Taunt (RLK_917t, Bronze Defender).
            Add(84391, "RLK_917", card =>
            {
                Require(card.Name == "Flight of the Bronze" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible
                    && card[ManathirstThresholdTag] == 7, "RLK_917");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    if (ManathirstRules.Active((IPlayable)s))
                        new SummonTask("RLK_917t").Process(g, c, s, t, stack);
                    new DiscoverTask(DiscoverType.DRAGON).Process(g, c, s, t, stack);
                }) };
            });
            // [RLK_917t] Bronze Defender — 5-mana 5/5 Paladin Dragon token with Taunt.
            Add(87295, "RLK_917t", card =>
            {
                Require(card.Name == "Bronze Defender" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 5 && card.Health == 5 && !card.Collectible
                    && card.IsRace(Race.DRAGON) && card[GameTag.TAUNT] == 1, "RLK_917t");
            });

            // [NX2_001] Tear Reality — 4-mana Mage Common spell: Add 2 random Mage spells from the past to your hand. They
            // cost (2) less.
            Add(86438, "NX2_001", card =>
            {
                Require(card.Name == "Tear Reality" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.Collectible, "NX2_001");
                card.Power = new Power { PowerTask = new CustomTask(TearReality) };
            });
            // [NX2_001e] Torn — Costs (2) less.
            Add(92175, "NX2_001e", card =>
            {
                Require(card.Name == "Torn" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.MAGE
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Costs (2) less.", "NX2_001e");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
            });

            // [NX2_032] Lost Exarch — 4-mana 5/4 Neutral Rare Undead: Deathrattle: Spend all your Mana. Summon that many 2/2
            // Zombies with Rush (RLK_018t, Rampaging Zombie, registered with WildDeathKnightCards).
            Add(90325, "NX2_032", card =>
            {
                Require(card.Name == "Lost Exarch" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 5 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "NX2_032");
                card.Power = new Power { DeathrattleTask = new CustomTask(LostExarch) };
            });

            // ============================================================ ROUND 6 — COMBAT / TRIGGER CARDS

            // [RLK_207] Fierce Outsider — 1-mana 2/1 Demon Hunter Common with Rush: Outcast: Your next Outcast card costs
            // (1) less. The Outcast gate reads OutcastRules.PlayedFromEdge inside the primary power; the discount lives on
            // the official Introverted enchantment (controller aura + consume on the next Outcast card played).
            Add(84232, "RLK_207", card =>
            {
                Require(card.Name == "Fierce Outsider" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 2 && card.Health == 1
                    && card.Collectible && card[GameTag.RUSH] == 1 && card[GameTag.OUTCAST] == 1, "RLK_207");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING || !OutcastRules.PlayedFromEdge((IPlayable)s)) return;
                    new AddEnchantmentTask("RLK_207e", EntityType.CONTROLLER).Process(g, c, s, t, stack);
                }) };
            });
            // [RLK_207e] Introverted — Your next Outcast card costs (1) less.
            Add(86408, "RLK_207e", card =>
            {
                Require(card.Name == "Introverted" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DEMONHUNTER
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "Your next <b>Outcast</b> card costs (1) less.", "RLK_207e");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card[GameTag.OUTCAST] == 1)
                    },
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card[GameTag.OUTCAST] == 1),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [RLK_212] Brutal Annihilan — 9-mana 9/9 Demon Hunter Epic Demon with Taunt and Rush: After this minion
            // survives damage, deal that amount to the enemy hero. The TAKE_DAMAGE event's EventNumber is the damage
            // actually dealt; the IsNotDead trigger condition and the guard keep lethal damage from firing.
            Add(84242, "RLK_212", card =>
            {
                Require(card.Name == "Brutal Annihilan" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 9 && card.ATK == 9 && card.Health == 9
                    && card.Collectible && card.IsRace(Race.DEMON) && card[GameTag.TAUNT] == 1 && card[GameTag.RUSH] == 1, "RLK_212");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = SelfCondition.IsNotDead,
                        SingleTask = new CustomTask(BrutalAnnihilan)
                    }
                };
            });

            // [RLK_655] Wither — 1-mana Druid Epic spell: Choose a minion. Each friendly Undead steals 1 Attack and Health
            // from it. "Reduced stats." (RLK_655e) and "Increased stats." (RLK_655e2) are the official -1/-1 and +1/+1
            // enchantments applied once per friendly Undead that is still on the battlefield.
            Add(85050, "RLK_655", card =>
            {
                Require(card.Name == "Wither" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible, "RLK_655");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Wither) };
            });
            // [RLK_655e] Withered — Reduced stats (-1/-1).
            Add(85098, "RLK_655e", card =>
            {
                Require(card.Name == "Withered" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Reduced stats.", "RLK_655e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(-1)) };
            });
            // [RLK_655e2] Life Siphon — Increased stats (+1/+1).
            Add(96181, "RLK_655e2", card =>
            {
                Require(card.Name == "Life Siphon" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Increased stats.", "RLK_655e2");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [RLK_658] Elder Nadox — 5-mana 5/4 Druid Legendary Undead: Battlecry: Destroy a friendly Undead. Your minions
            // gain its Attack. The official RLK_658e enchantment adds the destroyed minion's Attack through script tags.
            Add(85053, "RLK_658", card =>
            {
                Require(card.Name == "Elder Nadox" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 5 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_658");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.UNDEAD }
                });
                card.Power = new Power { PowerTask = new CustomTask(ElderNadox) };
            });
            // [RLK_658e] Might of Nadox — Increased stats (Attack only, script-tag value from the destroyed Undead).
            Add(86184, "RLK_658e", card =>
            {
                Require(card.Name == "Might of Nadox" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Increased stats.", "RLK_658e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true } };
            });

            // [RLK_827] Keeneye Spotter — 3-mana 3/4 Hunter Common: Whenever your hero attacks a minion, set its Health to 1.
            Add(84398, "RLK_827", card =>
            {
                Require(card.Name == "Keeneye Spotter" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                    && card.Collectible, "RLK_827");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(KeeneyeSpotter)
                    }
                };
            });

            // [RLK_828] Hope of Quel'Thalas — 6-mana 4/2 Hunter Legendary weapon: After your hero attacks, give your minions
            // +1/+1 (wherever they are). The official RLK_828e enchantment is applied to minions on the battlefield, in
            // hand and in the deck.
            Add(84400, "RLK_828", card =>
            {
                Require(card.Name == "Hope of Quel'Thalas" && card.Type == CardType.WEAPON && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 4 && card.Health == 2
                    && card.Collectible, "RLK_828");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(HopeOfQuelThalas)
                    }
                };
            });
            // [RLK_828e] Light of the Sunwell — +1/+1.
            Add(84401, "RLK_828e", card =>
            {
                Require(card.Name == "Light of the Sunwell" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.HUNTER
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+1/+1", "RLK_828e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [RLK_913] Overlord Drakuru — 9-mana 6/8 Shaman Legendary with Rush and Windfury: After this attacks and kills
            // a minion, resurrect it on your side.
            Add(84234, "RLK_913", card =>
            {
                Require(card.Name == "Overlord Drakuru" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 9 && card.ATK == 6 && card.Health == 8
                    && card.Collectible && card[GameTag.RUSH] == 1 && card[GameTag.WINDFURY] == 1, "RLK_913");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion
                            && SelfCondition.IsDefenderDead.Eval(p)),
                        SingleTask = new CustomTask(Drakuru)
                    }
                };
            });

            // [RLK_924] Blood Matriarch Liadrin — 2-mana 3/2 Paladin Legendary: After you summon a minion with less Attack
            // than this, give it Divine Shield and Rush. RLK_924e is the official enchantment carrying both keywords.
            Add(84740, "RLK_924", card =>
            {
                Require(card.Name == "Blood Matriarch Liadrin" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 3 && card.Health == 2
                    && card.Collectible, "RLK_924");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        SingleTask = new CustomTask(Liadrin)
                    }
                };
            });
            // [RLK_924e] Annointed in Blood — Gains Rush and Divine Shield.
            Add(84927, "RLK_924e", card =>
            {
                Require(card.Name == "Annointed in Blood" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "Gains <b>Rush</b> and <b>Divine Shield</b>.", "RLK_924e");
                card.Power = new Power
                {
                    Enchant = new Enchant(
                        new Effect(GameTag.RUSH, EffectOperator.SET, 1),
                        new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1))
                };
            });

            // [RLK_221] Crystal Broker — 3-mana 3/2 Neutral Epic: Manathirst (5): Summon a random 3-Cost minion. Manathirst
            // (10): Summon an 8-Cost minion instead. The printed threshold tag is 5; the same standalone task upgrades to
            // the 8-Cost pool when the controller has 10 permanent mana crystals.
            Add(86573, "RLK_221", card =>
            {
                Require(card.Name == "Crystal Broker" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 2
                    && card.Collectible && card[ManathirstThresholdTag] == 5, "RLK_221");
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card, new CustomTask(CrystalBroker));
            });

            // [NX2_003] Whirlweaver — 3-mana 4/3 Mage Rare Elemental: Battlecry: If you've cast a spell last turn, Discover
            // an Elemental.
            Add(86440, "NX2_003", card =>
            {
                Require(card.Name == "Whirlweaver" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 4 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "NX2_003");
                card.PoweredUpWhen(LegacyPoweredUpRules.CastSpellLastTurn);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING || !LegacyPoweredUpRules.CastSpellLastTurn((IPlayable)s)) return;
                    new DiscoverTask(DiscoverType.ELEMENTAL).Process(g, c, s, t, stack);
                }) };
            });

            // [NX2_018] Rotting Necromancer — 4-mana 5/4 Priest Common Undead: Battlecry: Dredge. If it's an Undead, deal 5
            // damage to the enemy hero. The shared DredgeRules.Choose keeps the chosen offer proxy in stack.Playables so
            // the middle step can read its printed Undead race before DredgeRules.PutOnTop moves the real card on top.
            Add(86619, "NX2_018", card =>
            {
                Require(card.Name == "Rotting Necromancer" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 5 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "NX2_018");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/86619/dredge-undead/v1",
                        DredgeRules.Choose(), new CustomTask(DredgedUndeadDamage), DredgeRules.PutOnTop())
                };
            });

            // [NX2_034] Rivendare, Warrider — 6-mana 6/6 Neutral Legendary Undead: Deathrattle: Shuffle the other 3 Horsemen
            // into your deck. The three Horsemen tokens carry their own "all four Horsemen died this game" instant win.
            Add(86725, "NX2_034", card =>
            {
                Require(card.Name == "Rivendare, Warrider" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 6 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "NX2_034");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.Create(
                        new AddCardTo("NX2_034t", EntityType.DECK),
                        new AddCardTo("NX2_034t1", EntityType.DECK),
                        new AddCardTo("NX2_034t2", EntityType.DECK))
                };
            });
            // [NX2_034t] Blaumeux, Faminerider — 6-mana 6/6 Neutral Undead token with Lifesteal and the Horsemen Deathrattle.
            Add(86727, "NX2_034t", card =>
            {
                Require(card.Name == "Blaumeux, Faminerider" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 6 && card.Health == 6 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.LIFESTEAL] == 1 && card[GameTag.DEATHRATTLE] == 1, "NX2_034t");
                card.Power = new Power { DeathrattleTask = new CustomTask(HorsemenDeathrattle) };
            });
            // [NX2_034t1] Korth'azz, Deathrider — 6-mana 6/6 Neutral Undead token with Rush and the Horsemen Deathrattle.
            Add(86728, "NX2_034t1", card =>
            {
                Require(card.Name == "Korth'azz, Deathrider" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 6 && card.Health == 6 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1 && card[GameTag.DEATHRATTLE] == 1, "NX2_034t1");
                card.Power = new Power { DeathrattleTask = new CustomTask(HorsemenDeathrattle) };
            });
            // [NX2_034t2] Zeliek, Conquestrider — 6-mana 6/6 Neutral Undead token with Taunt and the Horsemen Deathrattle.
            Add(86729, "NX2_034t2", card =>
            {
                Require(card.Name == "Zeliek, Conquestrider" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 6 && card.Health == 6 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1, "NX2_034t2");
                card.Power = new Power { DeathrattleTask = new CustomTask(HorsemenDeathrattle) };
            });

            // ============================================================ ROUND 6 — INFUSE / DISCOVER / RANDOM OUTCAST

            // [RLK_816] Sister Svalna — 6-mana 6/6 Priest Legendary Undead: Battlecry: Permanently add a Vision of Darkness
            // to your hand.
            Add(84207, "RLK_816", card =>
            {
                Require(card.Name == "Sister Svalna" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 6 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_816");
                card.Power = new Power { PowerTask = new AddCardTo("RLK_816t3", EntityType.HAND) };
            });
            // [RLK_816t3] Vision of Darkness — 3-mana Priest Legendary Shadow spell token: Discover a Shadow spell. (This stays
            // in your hand.) The shared Discover flow offers Shadow spells; the after-choose step returns a fresh Vision of
            // Darkness to hand so the token is not consumed by being played.
            Add(85059, "RLK_816t3", card =>
            {
                Require(card.Name == "Vision of Darkness" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && (int)card.Set == 1776 && card.Cost == 3 && !card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 6, "RLK_816t3");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.State != State.RUNNING) return;
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                    ctx.Discover(ShadowDiscoverPool(), afterChoose: new AddCardTo("RLK_816t3", EntityType.HAND),
                        recipeDbfId: 85059);
                }) };
            });

            // [NX2_025] Calamity's Grasp — 1-mana 1/2 Demon Hunter Rare weapon: Deathrattle: Add a random Outcast card to
            // your hand.
            Add(86671, "NX2_025", card =>
            {
                Require(card.Name == "Calamity's Grasp" && card.Type == CardType.WEAPON && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 2
                    && card.Collectible && card[GameTag.DEATHRATTLE] == 1, "NX2_025");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                    var chosen = ctx.PickRandomCard(OutcastCardPool(), recipeDbfId: 86671);
                    if (chosen != null) new AddCardTo(chosen, EntityType.HAND).Process(g, c, s, t, stack);
                }) };
            });

            // [NX2_005] Stitched Creation — 3-mana 1/1 Rogue Rare Undead: Combo: Gain +2/+2. Infuse (2): Gain +3/+3.
            // Manathirst (8): Gain +4/+4. The shared HandProgress rule swaps the in-hand card to the official infused
            // token NX2_005t (4/4, i.e. +3/+3) after two friendly minion deaths while held; Combo (+2/+2, NX2_005e) and
            // Manathirst (+4/+4, NX2_005e2) resolve as independent grants on both the base and infused printings.
            Add(86483, "NX2_005", card =>
            {
                Require(card.Name == "Stitched Creation" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 1 && card.Health == 1
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.COMBO] == 1
                    && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && card[ManathirstThresholdTag] == 8, "NX2_005");
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card, new AddEnchantmentTask("NX2_005e2", EntityType.SOURCE));
                card.Power = new Power { ComboTask = new AddEnchantmentTask("NX2_005e", EntityType.SOURCE) };
                card.HandProgress = new HandProgressDefinition("NX2_005t", 2, HandProgressMode.FriendlyMinionDeaths);
            });
            // [NX2_005t] Stitched Creation (Infused) — 3-mana 4/4 Rogue Rare Undead token: Combo: Gain +2/+2. Manathirst (8):
            // Gain +4/+4.
            Add(86486, "NX2_005t", card =>
            {
                Require(card.Name == "Stitched Creation" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 4 && card.Health == 4 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.COMBO] == 1 && card[ManathirstThresholdTag] == 8, "NX2_005t");
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card, new AddEnchantmentTask("NX2_005e2", EntityType.SOURCE));
                card.Power = new Power { ComboTask = new AddEnchantmentTask("NX2_005e", EntityType.SOURCE) };
            });
            // [NX2_005e] Stitched Power — +2/+2.
            Add(86484, "NX2_005e", card =>
            {
                Require(card.Name == "Stitched Power" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.ROGUE
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+2/+2.", "NX2_005e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });
            // [NX2_005e2] Stitched Strength — +4/+4.
            Add(86485, "NX2_005e2", card =>
            {
                Require(card.Name == "Stitched Strength" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.ROGUE
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "+4/+4.", "NX2_005e2");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) };
            });

            // [NX2_011] Life from Death — 6-mana Druid Rare Nature spell: Draw 3 cards. Infuse (6): This costs (1). The shared
            // HandProgress rule swaps the in-hand card to the official infused token NX2_011t (Cost 1, Draw 3 cards) after
            // six friendly minion deaths while held.
            Add(86508, "NX2_011", card =>
            {
                Require(card.Name == "Life from Death" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 6 && card.Collectible
                    && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 6 && card[GameTag.SPELL_SCHOOL] == 4, "NX2_011");
                card.Power = new Power { PowerTask = new DrawTask(3) };
                card.HandProgress = new HandProgressDefinition("NX2_011t", 6, HandProgressMode.FriendlyMinionDeaths);
            });
            // [NX2_011t] Life from Death (Infused) — 1-mana Druid Rare Nature spell token: Infused. Draw 3 cards.
            Add(86509, "NX2_011t", card =>
            {
                Require(card.Name == "Life from Death" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && card.Cost == 1 && !card.Collectible && card[GameTag.SPELL_SCHOOL] == 4, "NX2_011t");
                card.Power = new Power { PowerTask = new DrawTask(3) };
            });

            // ============================================================ ROUND 9 — TRACTABLE TAILS

            // [RLK_215] Felerin, the Forgotten — 4-mana 3/3 Demon Hunter Legendary: Battlecry: Add a random Outcast card to
            // the left and right sides of your hand. They cost (2) less.
            Add(84260, "RLK_215", card =>
            {
                Require(card.Name == "Felerin, the Forgotten" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 3 && card.Health == 3
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_215");
                card.Power = new Power { PowerTask = new CustomTask(Felerin) };
            });

            // [RLK_533] Scourge Supplies — 3-mana Warlock Common spell: Draw 3 cards. Choose one to discard. The shared
            // DiscoverThenContinueTask(Hand) lists the real hand entities; the chosen one is discarded (WON_103 pattern).
            Add(84261, "RLK_533", card =>
            {
                Require(card.Name == "Scourge Supplies" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.Collectible, "RLK_533");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/84261/scourge-supplies/v1",
                        new DrawTask(3),
                        new DiscoverThenContinueTask(DiscoverEntitySource.Hand),
                        new CustomTask(DiscardChosenFromHand))
                };
            });

            // [RLK_540] Amorphous Slime — 5-mana 5/3 Warlock Epic: Battlecry: Discard a random Undead. Deathrattle: Summon a
            // copy of it. The official Morphing enchantment RLK_540e stores the discarded card's asset id in its script tag.
            Add(84357, "RLK_540", card =>
            {
                Require(card.Name == "Amorphous Slime" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 5 && card.Health == 3
                    && card.Collectible && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1, "RLK_540");
                card.Power = new Power { PowerTask = new CustomTask(AmorphousSlimeBattlecry) };
            });
            // [RLK_540e] Morphing — Discarded {0}. The enchantment attached by the Battlecry stores the discarded card's asset
            // id in its first script tag and carries the summon-a-copy Deathrattle (the standard enchantment-Deathrattle
            // shape, as in ULDA_402e / BT_487e: source is the bearer minion, target is this enchantment).
            Add(97829, "RLK_540e", card =>
            {
                Require(card.Name == "Morphing" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARLOCK
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Discarded {0}.", "RLK_540e");
                card.Power = new Power { DeathrattleTask = new CustomTask(AmorphousSlimeDeathrattle) };
            });

            // [RLK_820] Halduron Brightwing — 3-mana 3/4 Hunter Legendary: Battlecry: Give all Arcane spells in your hand and
            // deck Spell Damage +1. The pinned facts export holds one set-1776 Spell Damage +1 enchantment (RLK_826e
            // Silvermoon Farstrider Spellpower); the same official +1 Spell Damage enchantment is applied in both zones.
            Add(84272, "RLK_820", card =>
            {
                Require(card.Name == "Halduron Brightwing" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_820");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var buff = Cards.FromId("RLK_826e");
                    foreach (var spell in c.HandZone.Where(p => p.Card.Type == CardType.SPELL
                        && p.Card[GameTag.SPELL_SCHOOL] == 1).ToArray())
                        Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, spell);
                    foreach (var spell in c.DeckZone.Where(p => p.Card.Type == CardType.SPELL
                        && p.Card[GameTag.SPELL_SCHOOL] == 1).ToArray())
                        Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, spell);
                }) };
            });

            // [RLK_823] Undying Allies — 0-mana Priest Common Shadow spell: After you play an Undead this turn, give it Reborn.
            // The official RLK_823e Grave Calling enchantment is applied to the controller and expired at end of turn; its
            // AFTER_PLAY_MINION trigger grants Reborn to each friendly Undead played while it is active.
            Add(84361, "RLK_823", card =>
            {
                Require(card.Name == "Undying Allies" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 0 && card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 6, "RLK_823");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_823e"), (IPlayable)s, c);
                    c.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "RLK_823e")?.ExpireAtEndOfTurn();
                }) };
            });
            // [RLK_823e] Grave Calling — After you play an Undead this turn, give it Reborn.
            Add(84369, "RLK_823e", card =>
            {
                Require(card.Name == "Grave Calling" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PRIEST
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "After you play an Undead this turn, give it <b>Reborn</b>.", "RLK_823e");
                // Controller-owned enchantments receive TriggerType.PLAY_CARD during the OnPlay phase, when the played
                // minion is already on the battlefield (PlayCard OnPlay phase, same shape as SCH_233e). The played Undead
                // is marked Reborn there; the enchantment is removed by ExpireAtEndOfTurn at the end of the turn.
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.UNDEAD)),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion played && !played.IsDead && played.Zone == c.BoardZone && played.IsRace(Race.UNDEAD))
                            {
                                played[GameTag.HAS_BEEN_REBORN] = 0;
                                played[GameTag.REBORN] = 1;
                            }
                        })
                    }
                };
            });

            // [RLK_210] Wretched Exile — 2-mana 2/3 Demon Hunter Epic: After you play an Outcast card, add a random Outcast
            // card to your hand. The PLAY_CARD trigger fires in the OnPlay phase while OutcastRules.PlayedFromEdge is still
            // live on the played card, so the Outcast gate is readable; the generated card uses the declared Outcast pool.
            Add(84239, "RLK_210", card =>
            {
                Require(card.Name == "Wretched Exile" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 2 && card.Health == 3
                    && card.Collectible, "RLK_210");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card[GameTag.OUTCAST] == 1 && OutcastRules.PlayedFromEdge(p)),
                        SingleTask = new CustomTask(WretchedExile)
                    }
                };
            });

            // [RLK_538] Devourer of Souls — 1-mana 1/3 Warlock Legendary Undead: After a friendly minion dies, gain its
            // Deathrattle. Each gained Deathrattle is stored as an official RLK_538e Devoured Soul enchantment on the
            // Devourer (script tag 1 = the source card's asset id); deathrattle-bearing enchantments are copied too, and
            // the recorded definition's DeathrattleTask is replayed with the Devourer as its source when the Devourer dies.
            Add(84290, "RLK_538", card =>
            {
                Require(card.Name == "Devourer of Souls" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD), "RLK_538");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        // Death-trigger listeners normally run after the corpse entered the graveyard and its enchantments
                        // were detached. FastExecution runs the capture synchronously at event dispatch (while the dead
                        // minion still carries any granted Deathrattle enchantments); same flag used by Broodwatcher etc.
                        FastExecution = true,
                        SingleTask = new CustomTask(DevourerGainDeathrattle)
                    }
                };
            });
            // [RLK_538e] Devoured Soul — Copied Deathrattle from {0}. Carries the stored source card's DeathrattleTask.
            Add(97827, "RLK_538e", card =>
            {
                Require(card.Name == "Devoured Soul" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARLOCK
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "Copied <b>Deathrattle</b> from {0}.", "RLK_538e");
                card.Power = new Power { DeathrattleTask = new CustomTask(DevourerCopiedDeathrattle) };
            });

            // [RLK_822] Haunting Nightmare — 3-mana 4/3 Priest Epic Undead: Deathrattle: Haunt a card in your hand. When you
            // play it, summon a 4/3 Soldier. The official RLK_822e Cold Sweat enchantment is attached to the controller with
            // script tag 1 = the haunted hand card's entity id; its AFTER_PLAY_CARD trigger watches for that exact card.
            Add(84358, "RLK_822", card =>
            {
                Require(card.Name == "Haunting Nightmare" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 4 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "RLK_822");
                card.Power = new Power { DeathrattleTask = new CustomTask(HauntingNightmare) };
            });
            // [RLK_822e] Cold Sweat — controller attachment: when the haunted card is played, summon the Haunted Soldier.
            Add(86739, "RLK_822e", card =>
            {
                Require(card.Name == "Cold Sweat" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PRIEST
                    && (int)card.Set == 1776 && !card.Collectible && string.IsNullOrEmpty(card.Text), "RLK_822e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(HauntedCardPlayed)
                    }
                };
            });
            // [RLK_822t] Haunted Soldier — 3-mana 4/3 Priest token.
            Add(93125, "RLK_822t", card =>
            {
                Require(card.Name == "Haunted Soldier" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 4 && card.Health == 3 && !card.Collectible, "RLK_822t");
            });

            // ============================================================ ROUND 12 — REPEAT / DEATHRATTLE

            // [RLK_541] Vexallus — 5-mana 3/5 Mage Legendary Elemental: Your Arcane spells cast twice. Declared as an Arcane
            // repeat source for the shared RepeatRules qualifier; the repeat follows the normal RepeatRules cast-again flow
            // (target witnessed by the primary cast).
            Add(84390, "RLK_541", card =>
            {
                Require(card.Name == "Vexallus" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 3 && card.Health == 5
                    && card.Collectible && card.IsRace(Race.ELEMENTAL), "RLK_541");
                RepeatRules.Declare(card, RepeatRules.Arcane);
                card.Power = new Power();
            });

            // [RLK_912] Scourge Troll — 1-mana 1/3 Shaman Epic Undead: Deathrattles given to this minion trigger twice. The
            // card prints no Deathrattle of its own, so the per-minion extra trigger in DeathrattleRules.Repeats (keyed to
            // this unsilenced minion) doubles every Deathrattle given to it; ordinary minions still trigger theirs once.
            Add(84229, "RLK_912", card =>
            {
                Require(card.Name == "Scourge Troll" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD), "RLK_912");
                card.Power = new Power();
            });

            // ============================================================ ROUND 12 — CONCOCTION PACKAGE
            // Five basic Concoctions (RLK_570t1..t5, tag 2500 = Concoction) each resolve their printed effect and then add
            // a random basic Concoction to hand ("Add another Concoction to your hand to mix together!"). Whenever a basic
            // Concoction is added while another basic Concoction is already in hand, the two are combined into the official
            // Mixed Concoction token of that pair (all 15 official pairs below). RLK_568 / RLK_571 / RLK_572 add random
            // basics through the same helper; RLK_570's Doctored enchantment (RLK_570e4) makes the next Concoction cost (0).
            // RLK_569 Potion Belt ("Discover 2 Concoctions") is deliberately not part of this increment.
            void AddConcoctionToken(int dbf, string id, string name, bool targeted = false)
            {
                Add(dbf, id, card =>
                {
                    Require(card.Name == name && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE
                        && (int)card.Set == 1776 && card.Cost == 3 && !card.Collectible && card[(GameTag)2500] == 1, id);
                    if (targeted)
                        card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                    card.Power = new Power { PowerTask = new CustomTask(ConcoctionEffect) };
                });
            }

            // Official basic Concoctions.
            AddConcoctionToken(86115, "RLK_570t1", "Slimy Concoction");           // Summon a random 3-Cost minion.
            AddConcoctionToken(86117, "RLK_570t2", "Dreadful Concoction");        // Destroy a random enemy minion.
            AddConcoctionToken(86156, "RLK_570t3", "Bubbling Concoction", true);  // Deal $3 damage.
            AddConcoctionToken(86157, "RLK_570t4", "Hazy Concoction");            // Add a card from another class; it costs (3) less.
            AddConcoctionToken(86162, "RLK_570t5", "Gleaming Concoction");        // Draw 2 cards.

            // Official Mixed Concoctions: every unordered pair of basics (same-pair doubles included), effects in card text order.
            AddConcoctionToken(86172, "RLK_570t1t1", "Mixed Concoction");                  // Slimy + Hazy
            AddConcoctionToken(86173, "RLK_570t1t2", "Mixed Concoction");          // Slimy + Dreadful
            AddConcoctionToken(86174, "RLK_570t1t3", "Mixed Concoction", true);            // Bubbling + Slimy
            AddConcoctionToken(88178, "RLK_570t1t4", "Mixed Concoction");                  // Slimy + Slimy
            AddConcoctionToken(86182, "RLK_570t2t1", "Mixed Concoction", true);            // Bubbling + Dreadful
            AddConcoctionToken(88179, "RLK_570t2t2", "Mixed Concoction");                  // Dreadful + Dreadful
            AddConcoctionToken(88177, "RLK_570t3t", "Mixed Concoction", true);             // Bubbling + Bubbling ("Deal $3 damage, twice.")
            AddConcoctionToken(86179, "RLK_570t4t1", "Mixed Concoction");                  // Hazy + Dreadful
            AddConcoctionToken(86180, "RLK_570t4t2", "Mixed Concoction", true);            // Bubbling + Hazy
            AddConcoctionToken(88180, "RLK_570t4t3", "Mixed Concoction");                  // Hazy + Hazy
            AddConcoctionToken(86158, "RLK_570tt1", "Mixed Concoction");                   // Gleaming + Slimy
            AddConcoctionToken(86159, "RLK_570tt2", "Mixed Concoction", true);             // Bubbling + Gleaming
            AddConcoctionToken(86160, "RLK_570tt3", "Mixed Concoction");                   // Gleaming + Hazy
            AddConcoctionToken(86161, "RLK_570tt4", "Mixed Concoction");                   // Gleaming + Dreadful
            AddConcoctionToken(88181, "RLK_570tt5", "Mixed Concoction");                   // Gleaming + Gleaming ("Draw 4 cards.")

            // [RLK_568] Concoctor — 1-mana 1/2 Rogue Common: Battlecry: Add a random Concoction to your hand.
            Add(86112, "RLK_568", card =>
            {
                Require(card.Name == "Concoctor" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 2
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_568");
                card.Power = new Power { PowerTask = new CustomTask(AddRandomConcoctionTask) };
            });

            // [RLK_570] Ghoulish Alchemist — 2-mana 3/2 Rogue Rare Undead: Battlecry: Your next Concoction costs (0).
            Add(86109, "RLK_570", card =>
            {
                Require(card.Name == "Ghoulish Alchemist" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 3 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_570");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("RLK_570e4", EntityType.CONTROLLER) };
            });
            // [RLK_570e4] Doctored — Your next Concoction costs (0). Hand aura reduces the cost of every Concoction in hand by (3)
            // (all official Concoctions cost 3); playing any Concoction consumes the enchantment so later ones cost normal.
            Add(90529, "RLK_570e4", card =>
            {
                Require(card.Name == "Doctored" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.ROGUE
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Your next Concoction costs (0).", "RLK_570e4");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
                    {
                        Condition = new SelfCondition(p => p.Card[(GameTag)2500] == 1)
                    },
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card[(GameTag)2500] == 1),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [RLK_571] Vile Apothecary — 3-mana 2/4 Rogue Epic Undead: At the end of your turn, add a random Concoction to your hand.
            Add(86119, "RLK_571", card =>
            {
                Require(card.Name == "Vile Apothecary" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD), "RLK_571");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(AddRandomConcoctionTask) }
                };
            });

            // [RLK_572] Potionmaster Putricide — 2-mana 1/4 Rogue Legendary Undead: After a minion dies, add a Concoction to your hand.
            Add(86120, "RLK_572", card =>
            {
                Require(card.Name == "Potionmaster Putricide" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 2 && card.ATK == 1 && card.Health == 4
                    && card.Collectible && card.IsRace(Race.UNDEAD), "RLK_572");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.ALL_MINIONS,
                        SingleTask = new CustomTask(AddRandomConcoctionTask)
                    }
                };
            });

            // [RLK_569] Potion Belt — 2-mana Rogue Rare spell: Discover 2 Concoctions. Implemented as two sequential Discover
            // prompts, each offering three distinct random basic Concoctions sampled from the five official basics; each
            // chosen card enters the hand through the normal Discover flow, and after the second pick any basic pair in hand
            // is mixed into its official Mixed Concoction (so a pre-existing basic also combines with the discoveries).
            Add(86111, "RLK_569", card =>
            {
                Require(card.Name == "Potion Belt" && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "RLK_569");
                card.Power = new Power { PowerTask = new CustomTask(PotionBelt) };
            });

            // ============================================================ ROUND 14 — DISCOVER / WHILE-HOLDING / TAILS

            // [RLK_817] Arcane Quiver — 2-mana Hunter Epic Arcane spell: Discover a spell from your deck. If it's Arcane,
            // give it Spell Damage +1. The chosen physical spell is drawn into hand by the shared DeckSpells Discover
            // (DiscoverEntityAction.Draw, same precedent as CS3_028 Thrive in the Shadows). Script tag 2 on the resolving
            // spell records the hand size before the Discover, so only the freshly drawn card (hand count grew by one and
            // it is the appended last card) can receive the official +1 Spell Damage enchantment RLK_826e when it is Arcane.
            Add(84237, "RLK_817", card =>
            {
                Require(card.Name == "Arcane Quiver" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 1, "RLK_817");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/84237/arcane-quiver/v1",
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is IPlayable spell) spell[GameTag.TAG_SCRIPT_DATA_NUM_2] = c.HandZone.Count;
                        }),
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Draw),
                        new CustomTask(BuffDrawnArcaneQuiver))
                };
            });

            // [NX2_026] Felscale Evoker — 6-mana 5/7 Demon Hunter Rare Demon: Battlecry: If you've cast three spells while
            // holding this, summon a different Demon from your deck. History-backed progress ("cast while holding" window
            // from HistoryFacts.Residence(HAND)); ready state and remaining count shown through the printed threshold tags.
            Add(86672, "NX2_026", card =>
            {
                Require(card.Name == "Felscale Evoker" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 5 && card.Health == 7
                    && card.Collectible && card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "NX2_026");
                card.ConsumesHistory = true;
                card.PoweredUpWhen(ThreeSpellsReady);
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, ThreeSpellsRemaining);
                card.Power = new Power { PowerTask = new CustomTask(FelscaleEvoker) };
            });

            // [NX2_035] Rimescale Siren — 3-mana 2/3 Death Knight Common Undead: Battlecry: If you've cast three spells while
            // holding this, Freeze 3 random enemy minions. Same history-backed cast-while-holding counter as NX2_026.
            Add(87325, "NX2_035", card =>
            {
                Require(card.Name == "Rimescale Siren" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 2 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "NX2_035");
                card.ConsumesHistory = true;
                card.PoweredUpWhen(ThreeSpellsReady);
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, ThreeSpellsRemaining);
                card.Power = new Power { PowerTask = new CustomTask(RimescaleSiren) };
            });

            // [RLK_225] Blightfang — 3-mana 3/3 Death Knight Legendary Beast: Battlecry: Infect all enemy minions. When they
            // die, you summon a 2/2 Zombie with Taunt. Applies the official RLK_225e Plagued enchantment to each enemy minion;
            // its Deathrattle ("... for your opponent") summons the official Menacing Zombie RLK_118t3 for the other player.
            Add(86733, "RLK_225", card =>
            {
                Require(card.Name == "Blightfang" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "RLK_225");
                card.Power = new Power { PowerTask = new CustomTask(Blightfang) };
            });
            // [RLK_225e] Plagued — Deathrattle: Summon a 2/2 Zombie with Taunt for your opponent.
            Add(86734, "RLK_225e", card =>
            {
                Require(card.Name == "Plagued" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DEATHKNIGHT
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "<b>Deathrattle:</b> Summon a 2/2 Zombie with <b>Taunt</b> for your opponent.", "RLK_225e");
                card.Power = new Power { DeathrattleTask = new CustomTask(PlaguedDeathrattle) };
            });

            // [RLK_821] Scourge Tamer — 1-mana 1/2 Hunter Epic Undead: Battlecry: Craft a custom Zombeast. Reuses the shared
            // Build-A-Beast machinery (SpecificTask.BuildABeast): two chained three-offer Build-A-Beast picks, then the
            // composed ICC_828t Zombeast with both modular parts and summed Cost/Attack/Health enters the hand.
            Add(84274, "RLK_821", card =>
            {
                Require(card.Name == "Scourge Tamer" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 2
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_821");
                card.Power = new Power { PowerTask = SpecificTask.BuildABeast };
            });

            // ============================================================ ROUND 15 — DECK TYPING / REPEAT / OUTCAST HISTORY

            // [RLK_213] Vengeful Walloper — 7-mana 5/5 Demon Hunter Rare Demon with Rush: Costs (1) less for each Outcast
            // card you've played this game. History-backed AdaptiveCostEffect: counts this controller's recorded card plays
            // whose printed definition carries the OUTCAST keyword (whether or not the edge bonus was active; opponent plays
            // excluded), floored at 0. Rush is the printed keyword handled by the engine.
            Add(84244, "RLK_213", card =>
            {
                Require(card.Name == "Vengeful Walloper" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 7 && card.ATK == 5 && card.Health == 5
                    && card.Collectible && card.IsRace(Race.DEMON) && card[GameTag.RUSH] == 1, "RLK_213");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    // AdaptiveCostEffect's default operator is SUB: the function returns how much the printed Cost is reduced.
                    Aura = new AdaptiveCostEffect(p => OutcastCardsPlayed(p.Controller))
                };
            });

            // [NX2_023] The Purator — 5-mana 4/6 Paladin Legendary Mechanical minion with Taunt: Battlecry: If your deck has no
            // Neutral cards, draw a minion of each minion type. Checks the controller's deck for any Neutral-class card, then
            // draws one random minion per minion type represented in the deck (canonical type order; each drawn card leaves
            // the deck before the next type is considered).
            Add(86661, "NX2_023", card =>
            {
                Require(card.Name == "The Purator" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 4 && card.Health == 6
                    && card.Collectible && card.IsRace(Race.MECHANICAL) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
                    "NX2_023");
                card.Power = new Power { PowerTask = new CustomTask(ThePurator) };
            });

            // [NX2_029] Training Session — 1-mana Warrior Rare spell: Discover a Taunt minion. If you play it this turn,
            // repeat this. The discovered card is marked through the official NX2_029e one-turn enchantment on the controller
            // (creator = discovering hero, script tag 1 = picked entity id, script tag 2 = turn), following the SCH_507e
            // Hot Streak shape: its AFTER_PLAY_CARD trigger compares the played card and turn, removes itself and repeats the
            // Discover. The pool offers collectible Taunt minions (Warrior + Neutral) via OfflinePoolFilter.Discover.
            Add(86693, "NX2_029", card =>
            {
                Require(card.Name == "Training Session" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible, "NX2_029");
                card.Power = new Power { PowerTask = new CustomTask(TrainingSession) };
            });
            // [NX2_029e] Training Session — If played this turn, Discover another Taunt minion.
            Add(86694, "NX2_029e", card =>
            {
                Require(card.Name == "Training Session" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.WARRIOR
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text?.Trim() == "If played this turn, <b>Discover</b> another <b>Taunt</b> minion.", "NX2_029e");
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(TrainingSessionRepeat)
                    }
                };
            });

            // [RLK_950] Translocation Instructor — 5-mana 4/4 Neutral Rare: Battlecry: Choose an enemy minion. Swap it with a
            // random one in their deck. The chosen enemy minion is removed from the board, reset and shuffled into the
            // opponent's deck (Generic.ShuffleIntoDeck, Glide/Entomb move shape); the random minion from the deck is removed
            // and summoned at the chosen minion's board position. With no minion in the opponent's deck nothing is swapped.
            Add(85597, "RLK_950", card =>
            {
                Require(card.Name == "Translocation Instructor" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 5 && card.ATK == 4 && card.Health == 4
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_950");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(TranslocationInstructor) };
            });

            // ============================================================ ROUND 18 — DISCOVER / COST-SWAP / TRANSMUTATION

            // [RLK_546] Vast Wisdom — 2-mana Mage Rare spell: Discover two spells that cost (3) or less. Swap their Costs.
            // Two sequential Discover prompts over the declared cost-(3)-or-less spell pool; each chosen spell enters the hand.
            // After the second pick the first picked entity id is read back from the spell's script tag, both spells receive
            // the official RLK_546e Infinite Wisdom enchantment ("This card's cost is swapped.") and permanent SET cost
            // modifiers exchange their Costs.
            Add(84752, "RLK_546", card =>
            {
                Require(card.Name == "Vast Wisdom" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible, "RLK_546");
                card.Power = new Power { PowerTask = new CustomTask(VastWisdom) };
            });
            // [RLK_546e] Infinite Wisdom — This card's cost is swapped. Official swap marker enchantment.
            Add(89807, "RLK_546e", card =>
            {
                Require(card.Name == "Infinite Wisdom" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.MAGE
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "This card's cost is swapped.", "RLK_546e");
                card.Power = new Power();
            });

            // [NX2_008] Blazing Transmutation — 1-mana Shaman Common Nature spell: Choose a minion. Discover one that costs
            // (1) more to transform it into. The target's entity id is kept on the spell's script tag; the legacy Discover
            // flow offers random minions whose printed Cost equals target.Card.Cost + 1 with ChoiceAction.STACK (the offered
            // minion is not added to hand), and the after-choose task transforms the chosen minion in place into the pick
            // (Generic.ChangeEntityBlock with removeEnchantments).
            Add(86504, "NX2_008", card =>
            {
                Require(card.Name == "Blazing Transmutation" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 1 && card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 2, "NX2_008");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(BlazingTransmutation) };
            });

            // [NX2_015] Faithful Companions — 7-mana Hunter Rare spell: Discover a Beast from your deck and summon it.
            // Manathirst (10): Also summon a copy of it. Offers are the distinct Beast cards actually in the controller's
            // deck (up to three, sampled by the shared RNG); the chosen identity is then summoned as a physical deck minion,
            // removed from the deck, and when Manathirst is active (ManathirstRules.Active, BaseMana >= 10) a fresh copy is
            // summoned as well. No offline pool declaration is needed: offers come from the real deck.
            Add(86574, "NX2_015", card =>
            {
                Require(card.Name == "Faithful Companions" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 7 && card.Collectible
                    && card[(GameTag)2498] == 10, "NX2_015");
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power = new Power { PowerTask = new CustomTask(FaithfulCompanions) };
            });

            // [RLK_952] Enchanter — 3-mana 3/3 Neutral Epic: Enemy minions take double damage during your turn. Passive
            // implemented through the minimal shared hook in Character.ApplyDamage: while the current player controls one or
            // more live, unsilenced, non-Dormant Enchanters, damage dealt to the opponent's minions is doubled per Enchanter.
            Add(85621, "RLK_952", card =>
            {
                Require(card.Name == "Enchanter" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 3
                    && card.Collectible, "RLK_952");
                card.Power = new Power();
            });

            // ============================================================ ROUND 20 — SHADOW SUMMONS / SPELL TRANSFORMS

            // [RLK_911] From De Other Side — 9-mana Shaman Rare Shadow spell: Summon a copy of each minion in your hand. They
            // attack random enemy minions, then die. Copies are fresh base-stat minions summoned from the hand cards (the
            // originals stay in hand); up to board space, each surviving copy attacks a random living enemy minion via the
            // forced AttackTask, and every copy still alive afterwards is marked for death and destroyed through normal
            // death processing. With no enemy minions the copies simply die without attacking.
            Add(84219, "RLK_911", card =>
            {
                Require(card.Name == "From De Other Side" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.RARE && (int)card.Set == 1776 && card.Cost == 9 && card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 6, "RLK_911");
                card.Power = new Power { PowerTask = new CustomTask(FromDeOtherSide) };
            });

            // [RLK_545] Energy Shaper — 3-mana 3/4 Mage Epic: Battlecry: Transform all spells in your hand into ones that
            // cost (3) more. (They keep their original Cost.) For each spell in hand, a random generatable spell whose printed
            // Cost is original printed Cost + 3 is picked from the shared hand generation pool; the hand card is transformed
            // in place (Generic.ChangeEntityBlock clears its enchantments) and then receives a permanent SET cost modifier
            // equal to the Cost it had before the transform (its original current Cost). Spells with no spell at +3 stay as-is.
            Add(84736, "RLK_545", card =>
            {
                Require(card.Name == "Energy Shaper" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_545");
                card.Power = new Power { PowerTask = new CustomTask(EnergyShaper) };
            });

            // [RLK_927] Blood Crusader — 6-mana 5/5 Paladin Epic: Battlecry: Your next Paladin minion this turn costs
            // Health instead of Mana. Extends CostRules.AddNextCardRule with an optional printed-class predicate and a
            // count: a one-use Health-payment rule restricted to PALADIN minions, expiring this turn, bound to the
            // official RLK_927e Crusade controller enchantment (creator = Blood Crusader, target = controller) which is
            // expired at end of turn and retired when the single use is consumed.
            Add(84923, "RLK_927", card =>
            {
                Require(card.Name == "Blood Crusader" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1776 && card.Cost == 6 && card.ATK == 5 && card.Health == 5
                    && card.Collectible && card[GameTag.BATTLECRY] == 1, "RLK_927");
                card.Power = new Power { PowerTask = new CustomTask(BloodCrusader) };
            });
            // [RLK_927e] Crusade — Costs Health instead of Mana.
            Add(90846, "RLK_927e", card =>
            {
                Require(card.Name == "Crusade" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.PALADIN
                    && (int)card.Set == 1776 && !card.Collectible && card.Text == "Costs Health instead of Mana.", "RLK_927e");
                card.Power = new Power();
            });

            // [RLK_659] Anub'Rekhan — 8-mana 7/7 Druid Legendary Undead: Battlecry: Gain 5 Armor. Your next 3 minions this
            // turn cost Armor instead of Mana. ArmorTask(5) plus a three-use Armor-payment rule for MINION plays this turn
            // (Count = 3; ConsumeRules decrements one use per matching payment), bound to the official RLK_659e Hardened
            // Carapace controller enchantment and expired at end of turn.
            Add(85054, "RLK_659", card =>
            {
                Require(card.Name == "Anub'Rekhan" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.LEGENDARY && (int)card.Set == 1776 && card.Cost == 8 && card.ATK == 7 && card.Health == 7
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_659");
                card.Power = new Power { PowerTask = new CustomTask(AnubRekhan) };
            });
            // [RLK_659e] Hardened Carapace — Your next 3 minions this turn cost Armor instead of Mana.
            Add(86185, "RLK_659e", card =>
            {
                Require(card.Name == "Hardened Carapace" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "Your next 3 minions this turn cost Armor instead of Mana.", "RLK_659e");
                card.Power = new Power();
            });

            // [RLK_825] Shockspitter — 4-mana 3/3 Hunter Common Beast: Battlecry: Deal @ damage. (Improved by your hero attacks
            // this game!) The printed script data (TAG_SCRIPT_DATA_NUM_1 = 1) is the base damage; each finished hero attack
            // that reached combat this game adds 1 (AttackFinishedFact.AttackerType == CardType.HERO).
            Add(84392, "RLK_825", card =>
            {
                Require(card.Name == "Shockspitter" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 4 && card.ATK == 3 && card.Health == 3
                    && card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "RLK_825");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(Shockspitter) };
            });

            // [NX2_004] Ransack — 0-mana Rogue Common spell: Deal $1 damage to a minion. If you've played a card from another
            // class this turn, deal $4 instead.
            Add(86481, "NX2_004", card =>
            {
                Require(card.Name == "Ransack" && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 0 && card.Collectible, "NX2_004");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Ransack) };
            });

            // [NX2_013] ZOMBEEEES!!! — 2-mana Hunter Common Secret: After your opponent plays a minion, summon four 1/1 Zombees
            // to attack it.
            Add(86567, "NX2_013", card =>
            {
                Require(card.Name == "ZOMBEEEES!!!" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1776 && card.Cost == 2 && card.Collectible
                    && card[GameTag.SECRET] == 1, "NX2_013");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is Minion),
                        SingleTask = ComplexTask.Secret(new CustomTask(ZombeesAttack))
                    }
                };
            });
            // [NX2_013t] Zombee — 1-mana 1/1 Hunter Undead Beast token.
            Add(87277, "NX2_013t", card =>
            {
                Require(card.Name == "Zombee" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && (int)card.Set == 1776 && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && !card.Collectible
                    && card.IsRace(Race.BEAST) && card.IsRace(Race.UNDEAD), "NX2_013t");
            });
        }

        // ---------------------------------------------------------------- declared offline pools (round 5)

        internal static OfflinePoolFilter AnyClassSpellPool() =>
            new OfflinePoolFilter(PoolScope.Standard, PoolClassMode.Any, type: CardType.SPELL);

        internal static OfflinePoolFilter PastMageSpellPool() =>
            new OfflinePoolFilter(PoolScope.Past, PoolClassMode.Exact, exactClass: CardClass.MAGE, type: CardType.SPELL);

        internal static OfflinePoolFilter ThreeCostMinionPool() =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 3, maxCost: 3);

        // "Add a card to your hand from another class": any collectible card whose printed class is neither Rogue nor Neutral.
        internal static OfflinePoolFilter OtherClassCardPool() =>
            new OfflinePoolFilter(classMode: PoolClassMode.OtherClass);

        // "Discover a Taunt minion": collectible Taunt minions from the controller's class and Neutral.
        internal static OfflinePoolFilter TrainingSessionPool() =>
            OfflinePoolFilter.Discover(type: CardType.MINION, keyword: GameTag.TAUNT);

        // RLK_546 Vast Wisdom: "Discover two spells that cost (3) or less."
        internal static OfflinePoolFilter VastWisdomPool() =>
            OfflinePoolFilter.Discover(type: CardType.SPELL, maxCost: 3);

        internal static OfflinePoolFilter EightCostMinionPool() =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8, maxCost: 8);

        internal static OfflinePoolFilter OutcastCardPool() =>
            OfflinePoolFilter.Random(keyword: GameTag.OUTCAST);

        internal static OfflinePoolFilter ShadowDiscoverPool() =>
            OfflinePoolFilter.Discover(type: CardType.SPELL, spellSchool: 6);

        [OfflinePool("RLK_816t3", 85059)]
        internal static PoolRequirement[] Rlk816Pools() => new[]
        {
            new PoolRequirement("discover-shadow-spell", ShadowDiscoverPool(), new[] { "PRIEST" })
        };

        [OfflinePool("NX2_025", 86671)]
        internal static PoolRequirement[] Nx2025Pools() => new[]
        {
            new PoolRequirement("random-outcast-card", OutcastCardPool(), new[] { "DEMONHUNTER" })
        };

        [OfflinePool("RLK_215", 84260)]
        internal static PoolRequirement[] Rlk215Pools() => new[]
        {
            new PoolRequirement("random-outcast-card", OutcastCardPool(), new[] { "DEMONHUNTER" })
        };

        [OfflinePool("RLK_210", 84239)]
        internal static PoolRequirement[] Rlk210Pools() => new[]
        {
            new PoolRequirement("random-outcast-card", OutcastCardPool(), new[] { "DEMONHUNTER" })
        };

        [OfflinePool("RLK_221", 86573)]
        internal static PoolRequirement[] Rlk221Pools() => new[]
        {
            new PoolRequirement("3-cost-minion", ThreeCostMinionPool(), new[] { "NEUTRAL" }, destination: PoolDestination.Summon),
            new PoolRequirement("8-cost-minion", EightCostMinionPool(), new[] { "NEUTRAL" }, destination: PoolDestination.Summon)
        };

        // Concoction tokens: Slimy effects summon a random 3-Cost minion; Hazy effects add a random card from another class.
        [OfflinePool("RLK_570t1", 86115)]
        internal static PoolRequirement[] Rlk570t1Pools() => new[]
        {
            new PoolRequirement("3-cost-minion", ThreeCostMinionPool(), new[] { "ROGUE" }, destination: PoolDestination.Summon)
        };

        [OfflinePool("RLK_570t1t1", 86172)]
        internal static PoolRequirement[] Rlk570t1t1Pools() => new[]
        {
            new PoolRequirement("3-cost-minion", ThreeCostMinionPool(), new[] { "ROGUE" }, destination: PoolDestination.Summon),
            new PoolRequirement("other-class-card", OtherClassCardPool(), new[] { "ROGUE" })
        };

        [OfflinePool("RLK_570t1t2", 86173)]
        internal static PoolRequirement[] Rlk570SlimyDreadfulPools() => new[]
        {
            new PoolRequirement("3-cost-minion", ThreeCostMinionPool(), new[] { "ROGUE" }, destination: PoolDestination.Summon)
        };

        [OfflinePool("RLK_570t1t3", 86174)]
        internal static PoolRequirement[] Rlk570t1t3Pools() => new[]
        {
            new PoolRequirement("3-cost-minion", ThreeCostMinionPool(), new[] { "ROGUE" }, destination: PoolDestination.Summon)
        };

        [OfflinePool("RLK_570t1t4", 88178)]
        internal static PoolRequirement[] Rlk570t1t4Pools() => new[]
        {
            new PoolRequirement("3-cost-minion", ThreeCostMinionPool(), new[] { "ROGUE" }, destination: PoolDestination.Summon)
        };

        [OfflinePool("RLK_570tt1", 86158)]
        internal static PoolRequirement[] Rlk570tt1Pools() => new[]
        {
            new PoolRequirement("3-cost-minion", ThreeCostMinionPool(), new[] { "ROGUE" }, destination: PoolDestination.Summon)
        };

        [OfflinePool("RLK_570t4", 86157)]
        internal static PoolRequirement[] Rlk570t4Pools() => new[]
        {
            new PoolRequirement("other-class-card", OtherClassCardPool(), new[] { "ROGUE" })
        };

        [OfflinePool("RLK_570t4t1", 86179)]
        internal static PoolRequirement[] Rlk570t4t1Pools() => new[]
        {
            new PoolRequirement("other-class-card", OtherClassCardPool(), new[] { "ROGUE" })
        };

        [OfflinePool("RLK_570t4t2", 86180)]
        internal static PoolRequirement[] Rlk570t4t2Pools() => new[]
        {
            new PoolRequirement("other-class-card", OtherClassCardPool(), new[] { "ROGUE" })
        };

        [OfflinePool("RLK_570t4t3", 88180)]
        internal static PoolRequirement[] Rlk570t4t3Pools() => new[]
        {
            new PoolRequirement("other-class-card", OtherClassCardPool(), new[] { "ROGUE" })
        };

        [OfflinePool("RLK_570tt3", 86160)]
        internal static PoolRequirement[] Rlk570tt3Pools() => new[]
        {
            new PoolRequirement("other-class-card", OtherClassCardPool(), new[] { "ROGUE" })
        };

        [OfflinePool("NX2_029", 86693)]
        internal static PoolRequirement[] Nx2029Pools() => new[]
        {
            new PoolRequirement("discover-taunt-minion", TrainingSessionPool(), new[] { "WARRIOR" })
        };

        [OfflinePool("RLK_546", 84752)]
        internal static PoolRequirement[] Rlk546Pools() => new[]
        {
            new PoolRequirement("discover-spell-cost-3-or-less", VastWisdomPool(), new[] { "MAGE" })
        };

        [OfflinePool("RLK_116", 80083)]
        internal static PoolRequirement[] Rlk116Pools() => new[]
        {
            new PoolRequirement("unholy-rune", CoreHistoryExtPools.Unholy(), new[] { "DEATHKNIGHT" })
        };

        [OfflinePool("RLK_547", 85034)]
        internal static PoolRequirement[] Rlk547Pools() => new[]
        {
            new PoolRequirement("any-class-spell", AnyClassSpellPool(), new[] { "MAGE" })
        };

        [OfflinePool("RLK_590", 86228)]
        internal static PoolRequirement[] Rlk590Pools() => new[]
        {
            new PoolRequirement("random-spell", AnyClassSpellPool(), new[] { "NEUTRAL" })
        };

        [OfflinePool("RLK_834", 85154)]
        internal static PoolRequirement[] Rlk834Pools() => new[]
        {
            new PoolRequirement("discover-spell", OfflinePoolFilter.Discover(type: CardType.SPELL), new[] { "NEUTRAL" })
        };

        [OfflinePool("RLK_914", 84243)]
        internal static PoolRequirement[] Rlk914Pools() => new[]
        {
            new PoolRequirement("random-shadow-spell", OfflinePoolDeclarations.ShadowSpell(), new[] { "NEUTRAL" })
        };

        [OfflinePool("NX2_001", 86438)]
        internal static PoolRequirement[] Nx2001Pools() => new[]
        {
            new PoolRequirement("past-mage-spell", PastMageSpellPool(), new[] { "MAGE" })
        };

        private static void Require(bool condition, string id)
        {
            if (!condition)
                throw new InvalidOperationException("Unexpected printed data: " + id);
        }

        // ---------------------------------------------------------------- shared conditions

        /// <summary>True when a friendly Undead (or an all-type minion) died after the controller's previous turn ended.</summary>
        private static bool UndeadDiedSinceLastTurn(IPlayable source)
        {
            var query = source.Game.HistoryFacts.Query;
            return query.Deaths(query.SincePreviousTurnEnded(source.Controller.Id))
                .Any(f => f.ControllerId == source.Controller.Id
                    && (f.Races.Contains(Race.UNDEAD) || f.Races.Contains(Race.ALL)));
        }

        private static bool HoldingDragon(IPlayable source) =>
            source.Controller.HandZone.Any(p => p != source && p.Card.IsRace(Race.DRAGON));

        // ---------------------------------------------------------------- card scripts

        // RLK_113 Brittleskin Zombie: only when the opponent is the current player, deal 3 damage to the enemy hero
        // (the controller's opponent). A plain 3, not Spell Damage.
        private static void OpponentTurnDamage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State == State.RUNNING && g.CurrentPlayer == c.Opponent)
                new DamageTask(3, EntityType.OP_HERO).Process(g, c, s, t, stack);
        }

        // RLK_119 Drakkari Embalmer: give the friendly Undead target Reborn for its next death.
        private static void GiveReborn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion minion && minion.Zone == minion.Controller.BoardZone && !minion.IsDead && !minion.Untouchable)
            {
                minion[GameTag.HAS_BEEN_REBORN] = 0;
                minion[GameTag.REBORN] = 1;
            }
        }

        // RLK_592 Invincible: give another random friendly Undead +5/+5 and Taunt.
        private static void GiveInvincibleReins(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var undead = c.BoardZone.Interactable.Where(m => !m.IsDead && m != s && m.IsRace(Race.UNDEAD)).ToArray();
            if (undead.Length == 0) return;
            var chosen = undead.Length == 1 ? undead[0] : undead[g.Random.Next(undead.Length)];
            if (undead.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_592e"), (IPlayable)s, chosen);
            ComplexTask.Taunt(EntityType.TARGET).Process(g, c, s, chosen, stack);
        }

        // RLK_206 Mark of Scorn: draw; if the drawn card is not a minion, deal $4 damage to the lowest Health enemy.
        // Ties keep hero-first / board order, the shared deterministic ordering used by single-target "lowest" picks.
        private static void MarkOfScorn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = new EffectContext(g, c.Id, s.Id, stack: stack).DrawEntity();
            if (g.State != State.RUNNING || drawn == null || drawn.Card.Type == CardType.MINION) return;
            var enemies = new List<ICharacter> { c.Opponent.Hero };
            enemies.AddRange(c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead));
            if (enemies.Count == 0) return;
            var lowest = enemies.OrderBy(e => e.Health).First();
            new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(g, c, s, lowest, stack);
        }

        // RLK_208 Fel'dorei Warband: deal $4 damage; if the deck has no minions, summon four 1/1 Illidari with Rush.
        private static void FeldoreiWarband(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t == null || g.State != State.RUNNING) return;
            new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
            if (g.State == State.RUNNING && c.DeckZone.All(p => p.Card.Type != CardType.MINION))
                new SummonTask("BT_036t", 4).Process(g, c, s, t, stack);
        }

        // RLK_960 Embers of Strength: summon two 1/2 Guards with Taunt; Manathirst (6) gives each summoned Guard +1/+2.
        private static void EmbersOfStrength(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            bool manathirst = ManathirstRules.Active((IPlayable)s);
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var guards = new List<Minion>();
            for (int i = 0; i < 2; i++)
            {
                int id = ctx.Summon("RLK_960t");
                if (id != 0 && g.IdEntityDic.TryGetValue(id, out var entity) && entity is Minion guard)
                    guards.Add(guard);
            }
            if (!manathirst) return;
            foreach (var guard in guards)
                if (guard.Zone == c.BoardZone && !guard.IsDead)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_960e"), (IPlayable)s, guard);
        }

        // RLK_812 Animate Dead: resurrect a random friendly minion that costs (3) or less.
        private static void AnimateDead(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                .Where(f => f.Definition.ReadDefinition().Cost <= 3).ToArray();
            if (deaths.Length == 0) return;
            var chosen = deaths.Length == 1 ? deaths[0] : deaths[g.Random.Next(deaths.Length)];
            if (deaths.Length > 1) g.OnRandomHappened(true);
            ComplexTask.SummonRecordedDeath(c, s, chosen);
        }

        // RLK_652 Unending Swarm: resurrect all friendly minions that cost (2) or less, in death order.
        private static void UnendingSwarm(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                .Where(f => f.Definition.ReadDefinition().Cost <= 2).ToArray();
            foreach (var death in deaths)
            {
                if (c.BoardZone.IsFull) break;
                ComplexTask.SummonRecordedDeath(c, s, death);
            }
        }

        // RLK_531 Infantry Reanimator: resurrect a random friendly Undead that died this game and grant it Reborn.
        private static void ResurrectUndeadWithReborn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id, race: Race.UNDEAD).ToArray();
            if (deaths.Length == 0) return;
            var chosen = deaths.Length == 1 ? deaths[0] : deaths[g.Random.Next(deaths.Length)];
            if (deaths.Length > 1) g.OnRandomHappened(true);
            var revived = ComplexTask.SummonRecordedDeath(c, s, chosen);
            if (revived != null && revived.Zone == c.BoardZone && !revived.IsDead)
            {
                revived[GameTag.HAS_BEEN_REBORN] = 0;
                revived[GameTag.REBORN] = 1;
            }
        }

        // RLK_536 Shallow Grave: trigger the target friendly minion's Deathrattle once, then destroy it.
        private static void ShallowGrave(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || target.Zone != target.Controller.BoardZone || target.IsDead) return;
            var activate = new ActivateDeathrattleTask(EntityType.TARGET);
            g.TaskQueue.StartEvent();
            try
            {
                activate.Process(g, c, s, target, stack);
                g.ProcessTasks();
            }
            finally { g.TaskQueue.EndEvent(); }
            if (target.Zone == target.Controller.BoardZone && !target.IsDead)
                new DestroyTask(EntityType.TARGET).Process(g, c, s, target, stack);
        }

        // RLK_537 Twisted Tether: destroy the target minion, then give its Attack and Health to a random Undead in hand.
        private static void TwistedTether(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || target.Zone != target.Controller.BoardZone || target.IsDead) return;
            int attack = target.AttackDamage, health = target.Health;
            new DestroyTask(EntityType.TARGET).Process(g, c, s, target, stack);
            var undead = c.HandZone.OfType<Minion>().Where(m => m.IsRace(Race.UNDEAD)).ToArray();
            if (undead.Length == 0) return;
            var chosen = undead.Length == 1 ? undead[0] : undead[g.Random.Next(undead.Length)];
            if (undead.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_537e"), (IPlayable)s, chosen, attack, health);
        }

        // RLK_601 Last Stand: draw a random Taunt minion; Manathirst (7) doubles its Attack and Health in hand.
        private static void DrawTauntMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var taunts = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card[GameTag.TAUNT] == 1).ToArray();
            if (taunts.Length == 0) return;
            var chosen = taunts.Length == 1 ? taunts[0] : taunts[g.Random.Next(taunts.Length)];
            if (taunts.Length > 1) g.OnRandomHappened(true);
            var drawn = Generic.Draw(c, chosen);
            if (drawn is not Minion minion || drawn.Zone != c.HandZone) return;
            if (!ManathirstRules.Active((IPlayable)s)) return;
            int attack = minion.AttackDamage, health = minion.Health;
            if (attack <= 0 && health <= 0) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_601e"), (IPlayable)s, minion, attack, health);
        }

        // NX2_012 Rake: give the hero +2 Attack this turn, then deal damage equal to the hero's Attack to the target minion.
        private static void Rake(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("NX2_012e"), (IPlayable)s, c.Hero);
            if (t == null || g.State != State.RUNNING) return;
            int attack = c.Hero.AttackDamage;
            if (attack > 0) new DamageTask(attack, EntityType.TARGET).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- round 5 helpers

        // Damaged friendly characters: the friendly hero (when damaged) plus friendly minions that have taken damage.
        private static int DamagedFriendlyCharacters(Controller c) =>
            (c.Hero.Damage > 0 ? 1 : 0) + c.BoardZone.Interactable.Count(m => !m.IsDead && m.Damage > 0);

        // Pure static glow predicate for RLK_603 (PoweredUpWhen requires a static method recipe).
        private static bool HasDamagedFriendlyCharacter(IPlayable source) =>
            DamagedFriendlyCharacters(source.Controller) > 0;

        // RLK_593 Lor'themar Theron: double the Attack and Health of every minion in the controller's deck.
        private static void DoubleDeckMinions(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var enchant = Cards.FromId("RLK_593e");
            foreach (var playable in c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray())
            {
                if (playable is not Minion minion) continue;
                int attack = minion.AttackDamage, health = minion.Health;
                if (attack <= 0 && health <= 0) continue;
                Generic.AddEnchantmentBlock(g, enchant, (IPlayable)s, minion, attack, health);
            }
        }

        // RLK_607 Disruptive Spellbreaker: the opponent discards a random spell from their hand.
        private static void OpponentDiscardsSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var spells = c.Opponent.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToArray();
            if (spells.Length == 0) return;
            var chosen = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
            if (spells.Length > 1) g.OnRandomHappened(true);
            Generic.DiscardBlock.Invoke(c.Opponent, chosen);
        }

        // RLK_830 Flesh Behemoth: draw a random Undead minion from the deck and summon a copy of it.
        private static void DrawUndeadAndSummonCopy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var undead = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.UNDEAD)).ToArray();
            if (undead.Length == 0) return;
            var chosen = undead.Length == 1 ? undead[0] : undead[g.Random.Next(undead.Length)];
            if (undead.Length > 1) g.OnRandomHappened(true);
            var drawn = Generic.Draw(c, chosen);
            if (drawn == null) return;
            new SummonCopyTask(EntityType.TARGET).Process(g, c, s, drawn, stack);
        }

        // RLK_845 Mind Eater: add a copy of a random card in the opponent's deck to hand.
        private static void CopyOpponentDeckCard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var deck = c.Opponent.DeckZone.ToArray();
            if (deck.Length == 0) return;
            var chosen = deck.Length == 1 ? deck[0] : deck[g.Random.Next(deck.Length)];
            if (deck.Length > 1) g.OnRandomHappened(true);
            new AddCardTo(chosen.Card, EntityType.HAND).Process(g, c, s, t, stack);
        }

        // RLK_970 Hawkstrider Rancher: give the just-played friendly minion the official Hawkriding enchantment (+1/+1
        // and Deathrattle: Summon a 1/1 Hawkstrider).
        private static void GiveHawkriding(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion played && played.Zone == c.BoardZone && !played.IsDead)
                Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_970e"), (IPlayable)s, played);
        }

        // RLK_951 Coroner: Freeze the enemy minion; at Manathirst (6) Silence it first.
        private static void Coroner(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || target.Zone != target.Controller.BoardZone || target.IsDead) return;
            if (ManathirstRules.Active((IPlayable)s))
                new SilenceTask(EntityType.TARGET).Process(g, c, s, target, stack);
            if (target.Zone == target.Controller.BoardZone && !target.IsDead)
                ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, target, stack);
        }

        // RLK_120 Meat Grinder: shred a random minion in the deck (remove it from the game without a board death) and
        // gain 4 Corpses through the shared counter.
        private static void MeatGrinder(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minions = c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
            if (minions.Length == 0) return;
            var chosen = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
            if (minions.Length > 1) g.OnRandomHappened(true);
            new MoveToGraveYard(EntityType.TARGET, destroy: true).Process(g, c, s, chosen, stack);
            CorpseRules.Gain(c, 4);
        }

        // RLK_605 Blazing Power: give the target minion +1/+1 once, plus once more for each damaged friendly character.
        private static void BlazingPower(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || g.State != State.RUNNING) return;
            var enchant = Cards.FromId("RLK_605e");
            int times = 1 + DamagedFriendlyCharacters(c);
            for (int i = 0; i < times && target.Zone == target.Controller.BoardZone && !target.IsDead; i++)
                Generic.AddEnchantmentBlock(g, enchant, (IPlayable)s, target);
        }

        // RLK_553 Prescience: draw two random minions from the deck; summon a 2/3 Ghastly Apparition with Taunt for each
        // drawn minion that costs (5) or more.
        private static void Prescience(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int spirits = 0;
            for (int i = 0; i < 2; i++)
            {
                var minions = c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                if (minions.Length == 0) break;
                var chosen = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                if (minions.Length > 1) g.OnRandomHappened(true);
                var drawn = Generic.Draw(c, chosen);
                if (drawn != null && drawn.Card.Cost >= 5) spirits++;
            }
            if (spirits > 0 && g.State == State.RUNNING)
                new SummonTask("RLK_553t", spirits).Process(g, c, s, t, stack);
        }

        // RLK_832 High Cultist Basaleph: resurrect every friendly Undead recorded after the controller's previous turn
        // ended, in death order.
        private static void ResurrectRecentUndead(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var query = g.HistoryFacts.Query;
            var deaths = query.FriendlyDeaths(c.Id, query.SincePreviousTurnEnded(c.Id), Race.UNDEAD).ToArray();
            foreach (var death in deaths)
            {
                if (c.BoardZone.IsFull) break;
                ComplexTask.SummonRecordedDeath(c, s, death);
            }
        }

        // NX2_020 Cannibalize: destroy the target minion, then restore its current Health to all friendly characters.
        private static void Cannibalize(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || target.Zone != target.Controller.BoardZone || target.IsDead) return;
            int health = target.Health;
            new DestroyTask(EntityType.TARGET).Process(g, c, s, target, stack);
            if (g.State == State.RUNNING && health > 0)
                new HealTask(health, EntityType.FRIENDS).Process(g, c, s, t, stack);
        }

        // RLK_534 Soul Barrage: $5 damage randomly split among all enemies as five 1-damage hits; Spell Damage adds
        // further hits. Used for the play task and the HAND-activated discard trigger alike.
        private static void SoulBarrage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            int hits = 5 + Math.Max(0, SpellDamageRules.Bonus((IPlayable)s));
            for (int i = 0; i < hits && g.State == State.RUNNING; i++)
                ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1).Process(g, c, s, t, stack);
        }

        // Pure static glow predicate for RLK_590 (at least one other card in hand).
        private static bool HasOtherHandCard(IPlayable source) => CostRules.HandCountForCost(source) > 1;

        // RLK_590 The Sunwell: fill the hand with random spells (any class) until it is full.
        private static void TheSunwell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            for (int i = 0; i < 12 && !c.HandZone.IsFull; i++)
            {
                var chosen = ctx.PickRandomCard(AnyClassSpellPool(), recipeDbfId: 86228);
                if (chosen == null) break;
                new AddCardTo(chosen, EntityType.HAND).Process(g, c, s, t, stack);
            }
        }

        // RLK_831 Plaguespreader: transform a random minion in the opponent's hand into a Plaguespreader.
        private static void Plaguespreader(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minions = c.Opponent.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
            if (minions.Length == 0) return;
            var chosen = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
            if (minions.Length > 1) g.OnRandomHappened(true);
            new TransformTask("RLK_831", EntityType.TARGET).Process(g, c, s, chosen, stack);
        }

        // NX2_001 Tear Reality: add two random Mage spells from the past to hand and give each Torn (Costs (2) less).
        private static void TearReality(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var torn = Cards.FromId("NX2_001e");
            for (int i = 0; i < 2; i++)
            {
                var chosen = ctx.PickRandomCard(PastMageSpellPool(), recipeDbfId: 86438);
                if (chosen == null) break;
                var before = c.HandZone.ToArray();
                new AddCardTo(chosen, EntityType.HAND).Process(g, c, s, t, stack);
                var added = c.HandZone.FirstOrDefault(h => !before.Contains(h));
                if (added != null)
                    Generic.AddEnchantmentBlock(g, torn, (IPlayable)s, added);
            }
        }

        // NX2_032 Lost Exarch: spend all remaining Mana, then summon that many 2/2 Rampaging Zombies with Rush (RLK_018t).
        private static void LostExarch(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            int mana = Math.Max(0, c.RemainingMana);
            if (mana <= 0) return;
            c.UsedMana = c.BaseMana + c.TemporaryMana - c.OverloadLocked;
            new SummonTask("RLK_018t", mana).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- round 6 helpers

        // RLK_212 Brutal Annihilan: after surviving damage, deal the amount actually taken to the enemy hero.
        private static void BrutalAnnihilan(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not Minion self || self.IsDead) return;
            int amount = g.CurrentEventData?.EventNumber ?? 0;
            if (amount > 0) new DamageTask(amount, EntityType.OP_HERO).Process(g, c, s, t, stack);
        }

        // RLK_655 Wither: each friendly Undead steals 1 Attack and 1 Health from the chosen minion until it dies.
        private static void Wither(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || target.Zone != target.Controller.BoardZone || target.IsDead) return;
            var stealers = c.BoardZone.Interactable.Where(m => !m.IsDead && m.IsRace(Race.UNDEAD)).ToArray();
            foreach (var stealer in stealers)
            {
                if (target.Zone != target.Controller.BoardZone || target.IsDead) break;
                Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_655e"), (IPlayable)s, target);
                Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_655e2"), (IPlayable)s, stealer);
            }
        }

        // RLK_658 Elder Nadox: destroy the friendly Undead target, then give every surviving friendly minion its Attack.
        private static void ElderNadox(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion victim || victim.Zone != victim.Controller.BoardZone || victim.IsDead
                || victim.Controller != c || !victim.IsRace(Race.UNDEAD)) return;
            int attack = victim.AttackDamage;
            new DestroyTask(EntityType.TARGET).Process(g, c, s, victim, stack);
            g.DeathProcessingAndAuraUpdate();
            if (attack <= 0 || g.State != State.RUNNING) return;
            var might = Cards.FromId("RLK_658e");
            foreach (var minion in c.BoardZone.Interactable.Where(m => !m.IsDead && m.Zone == c.BoardZone).ToArray())
                Generic.AddEnchantmentBlock(g, might, (IPlayable)s, minion, attack);
        }

        // RLK_827 Keeneye Spotter: when the hero attacks a minion, set that minion's Health to 1.
        private static void KeeneyeSpotter(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.CurrentEventData?.EventTarget is not Minion defender) return;
            if (defender.Controller == c || defender.Zone != defender.Controller.BoardZone || defender.IsDead) return;
            int reduction = defender.Health - 1;
            if (reduction > 0) defender.Damage += reduction;
        }

        // RLK_828 Hope of Quel'Thalas: after the hero attacks, give friendly minions +1/+1 on the board, in hand and in
        // the deck (the official RLK_828e enchantment).
        private static void HopeOfQuelThalas(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var buff = Cards.FromId("RLK_828e");
            foreach (var minion in c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray())
                Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, minion);
            foreach (var minion in c.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray())
                Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, minion);
            foreach (var minion in c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray())
                Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, minion);
        }

        // RLK_913 Overlord Drakuru: after this attacks and kills an enemy minion, resurrect that minion on your side.
        private static void Drakuru(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || c.BoardZone.IsFull) return;
            if (g.CurrentEventData?.EventTarget is not Minion defender || defender.Controller == c) return;
            new SummonTask(SummonSide.DEFAULT, defender.Card).Process(g, c, s, t, stack);
        }

        // RLK_924 Blood Matriarch Liadrin: a friendly minion summoned with less Attack than Liadrin gains Rush and
        // Divine Shield through the official RLK_924e enchantment.
        private static void Liadrin(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion summoned || summoned.IsDead || summoned.Zone != c.BoardZone) return;
            if (s is not Minion self || summoned.AttackDamage >= self.AttackDamage) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_924e"), (IPlayable)s, summoned);
        }

        // RLK_221 Crystal Broker: Manathirst (5) summons a random 3-Cost minion; at 10 permanent mana crystals it summons
        // a random 8-Cost minion instead.
        private static void CrystalBroker(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            bool eight = c.BaseMana >= 10;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var chosen = ctx.PickRandomCard(eight ? EightCostMinionPool() : ThreeCostMinionPool(), recipeDbfId: 86573);
            if (chosen != null) new SummonTask(SummonSide.DEFAULT, chosen).Process(g, c, s, t, stack);
        }

        // NX2_018 Rotting Necromancer: the chosen Dredge offer proxy is still in stack.Playables; if its printed card is
        // an Undead, deal 5 damage to the enemy hero before the real card is put on top.
        private static void DredgedUndeadDamage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null || g.State != State.RUNNING || !offer.Card.IsRace(Race.UNDEAD)) return;
            new DamageTask(5, EntityType.OP_HERO).Process(g, c, s, offer, stack);
        }

        // NX2_034t/t1/t2 Horsemen: if all four Horsemen died this game for the controller, destroy the enemy hero.
        private static void HorsemenDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var required = new HashSet<string> { "NX2_034", "NX2_034t", "NX2_034t1", "NX2_034t2" };
            var died = new HashSet<string>();
            // Include the dying Horseman itself in case death processing calls the Deathrattle before recording it.
            if (s is IPlayable dying && required.FirstOrDefault(id => dying.Card.IsSameCardAs(Cards.FromId(id))) is string dyingKey)
                died.Add(dyingKey);
            foreach (var death in g.HistoryFacts.Query.FriendlyDeaths(c.Id))
            {
                string id = death.Definition.ReadDefinition().Id;
                if (required.Contains(id)) died.Add(id);
            }
            if (died.Count == required.Count)
                new DestroyTask(EntityType.OP_HERO).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- round 9 helpers

        // RLK_215 Felerin: add one random Outcast card to the left (hand position 0) and one to the right (append), each
        // with a permanent (2) Cost reduction.
        private static void Felerin(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            for (int side = 0; side < 2; side++)
            {
                var chosen = ctx.PickRandomCard(OutcastCardPool(), recipeDbfId: 84260);
                if (chosen == null) break;
                var entity = (Playable)Entity.FromCard(c, chosen, new EntityData
                {
                    [GameTag.ZONE] = (int)Zone.HAND,
                    [GameTag.CREATOR] = s.Id,
                    [GameTag.DISPLAYED_CREATOR] = s.Id
                });
                CostRules.AddModifier(entity, EffectOperator.SUB, 2);
                if (side == 0) Generic.AddHandPhaseAt(c, entity, 0);
                else Generic.AddHandPhase(c, entity);
            }
        }

        // RLK_210 Wretched Exile: after a friendly Outcast card is played from an edge, add a random Outcast card to hand.
        private static void WretchedExile(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var chosen = ctx.PickRandomCard(OutcastCardPool(), recipeDbfId: 84239);
            if (chosen != null) new AddCardTo(chosen, EntityType.HAND).Process(g, c, s, t, stack);
        }

        // RLK_533 Scourge Supplies: discard the hand entity chosen through DiscoverThenContinueTask(Hand).
        private static void DiscardChosenFromHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen != null && chosen.Zone == c.HandZone) Generic.DiscardBlock.Invoke(c, chosen);
        }

        // RLK_540 Amorphous Slime Battlecry: discard a random friendly-hand Undead and remember its card asset id on the
        // self-attached official Morphing enchantment (RLK_540e script tag).
        private static void AmorphousSlimeBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var undead = c.HandZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.UNDEAD)).ToArray();
            if (undead.Length == 0) return;
            var chosen = undead.Length == 1 ? undead[0] : undead[g.Random.Next(undead.Length)];
            if (undead.Length > 1) g.OnRandomHappened(true);
            int asset = chosen.Card.AssetId;
            Generic.DiscardBlock.Invoke(c, chosen);
            if (s is IPlayable self && self.Zone == c.BoardZone)
            {
                var marker = Enchantment.GetInstance(c, self, self, Cards.FromId("RLK_540e"));
                marker[GameTag.TAG_SCRIPT_DATA_NUM_1] = asset;
            }
        }

        // RLK_540 Amorphous Slime Deathrattle: summon a copy of the remembered discarded card.
        private static void AmorphousSlimeDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var marker = t as Enchantment ?? s as Enchantment;
            if (marker == null) return;
            int asset = marker[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var card = asset > 0 ? Cards.FromAssetId(asset) : null;
            if (card == null) return;
            new SummonTask(SummonSide.DEFAULT, card).Process(g, c, s, t, stack);
        }

        // RLK_825 Shockspitter: base damage from the printed script tag plus one for each finished hero attack this game.
        private static void Shockspitter(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t == null || g.State != State.RUNNING) return;
            int baseDamage = ((IPlayable)s).Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int heroAttacks = g.HistoryFacts.Query.AttacksFinished()
                .Count(f => f.ControllerId == c.Id && f.ReachedCombat && f.AttackerType == CardType.HERO);
            new DamageTask(baseDamage + heroAttacks, EntityType.TARGET).Process(g, c, s, t, stack);
        }

        // NX2_004 Ransack: $1 to the target minion, or $4 if a card from another class was played this turn.
        private static void Ransack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t == null || g.State != State.RUNNING) return;
            bool otherClass = c.CardsPlayedThisTurn.Any(card => CardClassRules.IsFromAnotherClass(card, c.HeroClass));
            new DamageTask(otherClass ? 4 : 1, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
        }

        // NX2_013 ZOMBEEEES!!!: summon up to four 1/1 Zombees and have each attack the minion the opponent just played.
        private static void ZombeesAttack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            if (g.CurrentEventData?.EventSource is not Minion played || played.Controller == c) return;
            if (played.Zone != played.Controller.BoardZone || played.IsDead) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var zombees = new List<Minion>();
            for (int i = 0; i < 4 && !c.BoardZone.IsFull; i++)
            {
                int id = ctx.Summon("NX2_013t");
                if (id != 0 && g.IdEntityDic.TryGetValue(id, out var entity) && entity is Minion zombee) zombees.Add(zombee);
            }
            var attack = new AttackTask(EntityType.SOURCE, EntityType.TARGET);
            foreach (var zombee in zombees)
            {
                if (zombee.Zone != c.BoardZone || zombee.IsDead) continue;
                if (played.Zone != played.Controller.BoardZone || played.IsDead) break;
                attack.Process(g, c, zombee, played, stack);
            }
        }

        // RLK_538 Devourer of Souls: when a friendly minion dies, record each of its Deathrattle sources (the printed
        // Deathrattle card plus any deathrattle-bearing enchantments) as a Devoured Soul enchantment on the Devourer.
        private static void DevourerGainDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            if (s is not Minion devourer || devourer.Zone != c.BoardZone || devourer.IsDead) return;
            var dead = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
            if (dead == null || dead == devourer || dead.Controller != c) return;
            var assets = new List<int>();
            if (dead.Card.Power?.DeathrattleTask != null) assets.Add(dead.Card.AssetId);
            if (dead.AppliedEnchantments != null)
                foreach (var enchant in dead.AppliedEnchantments.ToArray())
                    if (enchant.Card.Id != "RLK_538e" && enchant.Card.Power?.DeathrattleTask != null)
                        assets.Add(enchant.Card.AssetId);
            if (assets.Count == 0) return;
            var marker = Cards.FromId("RLK_538e");
            foreach (int asset in assets)
                Generic.AddEnchantmentBlock(g, marker, (IPlayable)s, devourer, num1: asset);
        }

        // RLK_538e Devoured Soul: replay the stored card definition's Deathrattle with the Devourer as its source.
        private static void DevourerCopiedDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var marker = t as Enchantment ?? s as Enchantment;
            if (marker == null) return;
            int asset = marker[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var card = asset > 0 ? Cards.FromAssetId(asset) : null;
            var task = card?.Power?.DeathrattleTask;
            if (task == null) return;
            task.Process(g, c, s, t, stack);
        }

        // RLK_822 Haunting Nightmare: attach Cold Sweat to the controller, remembering one random card currently in hand.
        private static void HauntingNightmare(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var hand = c.HandZone.ToArray();
            if (hand.Length == 0) return;
            var chosen = hand.Length == 1 ? hand[0] : hand[g.Random.Next(hand.Length)];
            if (hand.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_822e"), (IPlayable)s, c, num1: chosen.Id);
        }

        // RLK_822e Cold Sweat: when the haunted card (script tag 1 = its entity id) is played, consume the haunt and
        // summon the 4/3 Haunted Soldier.
        private static void HauntedCardPlayed(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || t == null || s == null || t.Id != s[GameTag.TAG_SCRIPT_DATA_NUM_1]) return;
            ((Enchantment)s).Remove();
            new SummonTask("RLK_822t").Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- round 12 — Concoction helpers

        // Official basic Concoctions in printed effect order: 1 Slimy, 2 Dreadful, 3 Bubbling, 4 Hazy, 5 Gleaming.
        private static readonly string[] ConcoctionBasics =
        {
            "RLK_570t1", "RLK_570t2", "RLK_570t3", "RLK_570t4", "RLK_570t5"
        };

        // Token id -> sequence of basic effect codes. Basic Concoctions are their own single effect; Mixed Concoctions combine
        // both printed effects in the order the official text lists them (same-pair doubles repeat the basic effect twice).
        private static readonly Dictionary<string, string> ConcoctionRecipes = new Dictionary<string, string>
        {
            { "RLK_570t1", "1" }, { "RLK_570t2", "2" }, { "RLK_570t3", "3" }, { "RLK_570t4", "4" }, { "RLK_570t5", "5" },
            { "RLK_570t1t1", "14" }, { "RLK_570t1t2", "12" }, { "RLK_570t1t3", "31" }, { "RLK_570t1t4", "11" },
            { "RLK_570t2t1", "32" }, { "RLK_570t2t2", "22" }, { "RLK_570t3t", "33" },
            { "RLK_570t4t1", "42" }, { "RLK_570t4t2", "34" }, { "RLK_570t4t3", "44" },
            { "RLK_570tt1", "51" }, { "RLK_570tt2", "35" }, { "RLK_570tt3", "54" }, { "RLK_570tt4", "52" }, { "RLK_570tt5", "55" }
        };

        private static int ConcoctionBasicIndex(string id) => Array.IndexOf(ConcoctionBasics, id) + 1;

        // The official Mixed Concoction token for an unordered pair of basic Concoctions (1..5).
        private static string MixedConcoctionToken(int a, int b)
        {
            int lo = Math.Min(a, b), hi = Math.Max(a, b);
            switch (lo * 10 + hi)
            {
                case 11: return "RLK_570t1t4";             // Slimy + Slimy: Summon two random 3-Cost minions.
                case 12: return "RLK_570t1t2";     // Slimy + Dreadful
                case 13: return "RLK_570t1t3";             // Bubbling + Slimy
                case 14: return "RLK_570t1t1";             // Slimy + Hazy
                case 15: return "RLK_570tt1";              // Gleaming + Slimy
                case 22: return "RLK_570t2t2";             // Dreadful + Dreadful: Destroy two random enemy minions.
                case 23: return "RLK_570t2t1";             // Bubbling + Dreadful
                case 24: return "RLK_570t4t1";             // Hazy + Dreadful
                case 25: return "RLK_570tt4";              // Gleaming + Dreadful
                case 33: return "RLK_570t3t";              // Bubbling + Bubbling: Deal $3 damage, twice.
                case 34: return "RLK_570t4t2";             // Bubbling + Hazy
                case 35: return "RLK_570tt2";              // Bubbling + Gleaming
                case 44: return "RLK_570t4t3";             // Hazy + Hazy: Add two cards from other classes; they cost (3) less.
                case 45: return "RLK_570tt3";              // Gleaming + Hazy
                case 55: return "RLK_570tt5";              // Gleaming + Gleaming: Draw 4 cards.
                default: return null;
            }
        }

        // Resolve a Concoction token: run its printed effect(s) in order; a basic Concoction then adds a random basic
        // Concoction to the hand (mixing with an existing basic), while Mixed Concoctions add nothing.
        private static void ConcoctionEffect(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell) return;
            string id = spell.Card.Id;
            if (!ConcoctionRecipes.TryGetValue(id, out string recipe)) return;
            int recipeDbf = spell.Card.AssetId;
            foreach (char step in recipe)
            {
                if (g.State != State.RUNNING) break;
                switch (step)
                {
                    case '1': ConcoctionSummonThreeCost(g, c, s, t, stack, recipeDbf); break;
                    case '2': ConcoctionDestroyRandomEnemy(g, c, s, t, stack); break;
                    case '3': if (t != null) new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack); break;
                    case '4': ConcoctionAddOtherClass(g, c, s, t, stack, recipeDbf); break;
                    case '5': new DrawTask(2).Process(g, c, s, t, stack); break;
                }
            }
            if (g.State == State.RUNNING && ConcoctionBasicIndex(id) > 0) AddRandomConcoction(g, c, s, stack);
        }

        // Effect 1 (Slimy): Summon a random 3-Cost minion.
        private static void ConcoctionSummonThreeCost(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack, int recipeDbf)
        {
            if (c.BoardZone.IsFull) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var chosen = ctx.PickRandomCard(ThreeCostMinionPool(), recipeDbfId: recipeDbf);
            if (chosen != null) new SummonTask(SummonSide.DEFAULT, chosen).Process(g, c, s, t, stack);
        }

        // Effect 2 (Dreadful): Destroy a random enemy minion. Dying minions are skipped so "Destroy two random enemy
        // minions" picks two distinct enemies while both are still marked for death.
        private static void ConcoctionDestroyRandomEnemy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (enemies.Length == 0) return;
            var victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
            if (enemies.Length > 1) g.OnRandomHappened(true);
            new DestroyTask(EntityType.TARGET).Process(g, c, s, victim, stack);
        }

        // Effect 4 (Hazy): Add a random card from another class (not Rogue, not Neutral) to hand; it costs (3) less.
        private static void ConcoctionAddOtherClass(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack, int recipeDbf)
        {
            if (c.HandZone.IsFull) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var chosen = ctx.PickRandomCard(OtherClassCardPool(), recipeDbfId: recipeDbf);
            if (chosen == null) return;
            var entity = (Playable)Entity.FromCard(c, chosen, new EntityData
            {
                [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = s.Id,
                [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            CostRules.AddModifier(entity, EffectOperator.SUB, 3);
            Generic.AddHandPhase(c, entity);
        }

        // Add one random basic Concoction (RLK_568 / RLK_571 / RLK_572 and the reminder on each basic Concoction).
        private static IPlayable AddRandomConcoction(Game g, Controller c, IEntity s, TaskStack stack = null)
        {
            int pick = 1 + g.Random.Next(ConcoctionBasics.Length);
            g.OnRandomHappened(true);
            return AddConcoction(g, c, s, pick);
        }

        // Add the chosen basic Concoction to hand. If another basic Concoction is already in hand, the two are consumed and
        // replaced by the official Mixed Concoction token for that pair (automatic in-hand mixing); a Mixed Concoction does
        // not mix again, so the invariant is at most one basic Concoction in hand.
        private static IPlayable AddConcoction(Game g, Controller c, IEntity s, int basicIndex)
        {
            if (basicIndex < 1 || basicIndex > ConcoctionBasics.Length || c.HandZone.IsFull) return null;
            int creator = s?.Id ?? 0;
            var fresh = (IPlayable)Entity.FromCard(c, Cards.FromId(ConcoctionBasics[basicIndex - 1]), new EntityData
            {
                [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = creator,
                [GameTag.DISPLAYED_CREATOR] = creator
            });
            Generic.AddHandPhase(c, fresh);
            var existing = c.HandZone.FirstOrDefault(p => p != fresh && ConcoctionBasicIndex(p.Card.Id) > 0);
            if (existing == null) return fresh;
            string mixedId = MixedConcoctionToken(ConcoctionBasicIndex(existing.Card.Id), basicIndex);
            if (mixedId == null) return fresh;
            c.HandZone.Remove(existing);
            c.SetasideZone.Add(existing);
            c.HandZone.Remove(fresh);
            c.SetasideZone.Add(fresh);
            var mixed = (IPlayable)Entity.FromCard(c, Cards.FromId(mixedId), new EntityData
            {
                [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = creator,
                [GameTag.DISPLAYED_CREATOR] = creator
            });
            Generic.AddHandPhase(c, mixed);
            return mixed;
        }

        // RLK_568 Battlecry / RLK_571 end-of-turn trigger / RLK_572 after-a-minion-dies trigger.
        private static void AddRandomConcoctionTask(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            if (s is Minion source && (source.IsDead || source.Zone != c.BoardZone)) return;
            AddRandomConcoction(g, c, s, stack);
        }

        // RLK_569 Potion Belt: sample three distinct basic Concoctions as the offers for one Discover prompt (order is the
        // shared game RNG; three draws without replacement from the five basics).
        private static Card[] SampleConcoctionOffers(Game g)
        {
            var pool = ConcoctionBasics.Select(id => Cards.FromId(id)).ToList();
            var offers = new List<Card>(3);
            for (int i = 0; i < 3; i++)
            {
                int index = g.Random.Next(pool.Count);
                offers.Add(pool[index]);
                pool.RemoveAt(index);
            }
            g.OnRandomHappened(true);
            return offers.ToArray();
        }

        private static void PotionBelt(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            OpenPotionBeltDiscover(g, c, s, t, stack, first: true);
        }

        // Chain the two Discover prompts: the first chosen Concoction enters the hand normally; its continuation opens the
        // second Discover, whose continuation mixes any basic pair now held.
        private static void OpenPotionBeltDiscover(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack, bool first)
        {
            if (g.State != State.RUNNING) return;
            // The after-choose continuation runs while the first choice is still installed; EffectContext.Discover appends
            // the second prompt to that choice chain, and the engine exposes it once the first answer has been completed.
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            ISimpleTask continuation = first
                ? (ISimpleTask)new CustomTask(PotionBeltFirstChosen)
                : new CustomTask(PotionBeltSecondChosen);
            ctx.Discover(SampleConcoctionOffers(g), ChoiceAction.HAND, afterChoose: continuation);
        }

        private static void PotionBeltFirstChosen(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            OpenPotionBeltDiscover(g, c, s, t, stack, first: false);
        }

        private static void PotionBeltSecondChosen(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            MixBasicConcoctionsInHand(c, s);
        }

        // Combine basic Concoction pairs already in hand (after Discover additions): each pair is consumed and replaced by
        // its official Mixed Concoction token. Mixed Concoctions never mix again, so one basic may remain.
        private static void MixBasicConcoctionsInHand(Controller c, IEntity s)
        {
            while (true)
            {
                var basics = c.HandZone.Where(p => ConcoctionBasicIndex(p.Card.Id) > 0).ToArray();
                if (basics.Length < 2) return;
                var a = basics[0];
                var b = basics[1];
                string mixedId = MixedConcoctionToken(ConcoctionBasicIndex(a.Card.Id), ConcoctionBasicIndex(b.Card.Id));
                if (mixedId == null) return;
                int creator = s?.Id ?? 0;
                c.HandZone.Remove(a);
                c.SetasideZone.Add(a);
                c.HandZone.Remove(b);
                c.SetasideZone.Add(b);
                var mixed = (IPlayable)Entity.FromCard(c, Cards.FromId(mixedId), new EntityData
                {
                    [GameTag.ZONE] = (int)Zone.HAND,
                    [GameTag.CREATOR] = creator,
                    [GameTag.DISPLAYED_CREATOR] = creator
                });
                Generic.AddHandPhase(c, mixed);
            }
        }

        // ---------------------------------------------------------------- round 14 helpers

        // RLK_817 Arcane Quiver: after the DeckSpells Discover draws the chosen physical spell, buff it with the official
        // +1 Spell Damage enchantment RLK_826e when it is an Arcane spell. Script tag 2 on the resolving spell holds the
        // hand size before the Discover, so a burned card (full hand) or any older hand card is never touched.
        private static void BuffDrawnArcaneQuiver(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell) return;
            int before = spell[GameTag.TAG_SCRIPT_DATA_NUM_2];
            if (c.HandZone.Count != before + 1) return;
            var drawn = c.HandZone.Last();
            if (drawn.Card.Type != CardType.SPELL || drawn.Card[GameTag.SPELL_SCHOOL] != 1) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_826e"), spell, drawn);
        }

        // NX2_026 / NX2_035: completed player casts of spells that happened while the source card was held in hand.
        private static int SpellsCastWhileHolding(IPlayable source)
        {
            var history = source.Game.HistoryFacts.Query;
            return history.Casts(history.Residence(source.Id, Zone.HAND)).Count(f =>
                f.ControllerId == source.Controller.Id && f.CasterKind == HistoryCastKind.Player
                && f.Outcome == HistoryCastOutcome.Completed);
        }

        private static int ThreeSpellsRemaining(IPlayable source) => Math.Max(0, 3 - SpellsCastWhileHolding(source));

        private static bool ThreeSpellsReady(IPlayable source) => ThreeSpellsRemaining(source) == 0;

        // NX2_026 Felscale Evoker: once three spells were cast while holding this, recruit one random Demon from the deck
        // whose card is different from Felscale Evoker itself ("a different Demon").
        private static void FelscaleEvoker(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable self || !ThreeSpellsReady(self)) return;
            new RecruitTask(1, new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.DEMON)
                && p.Card.Id != "NX2_026")).Process(g, c, s, t, stack);
        }

        // NX2_035 Rimescale Siren: once three spells were cast while holding this, Freeze 3 random enemy minions (up to
        // the number available, distinct picks without replacement).
        private static void RimescaleSiren(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable self || !ThreeSpellsReady(self)) return;
            var pool = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
            int count = Math.Min(3, pool.Count);
            if (count == 0) return;
            if (pool.Count > count) g.OnRandomHappened(true);
            for (int i = 0; i < count; i++)
            {
                int index = g.Random.Next(pool.Count);
                var victim = pool[index];
                pool.RemoveAt(index);
                ComplexTask.Freeze(EntityType.TARGET).Process(g, c, self, victim, stack);
            }
        }

        // RLK_225 Blightfang: infect every enemy minion with the official Plagued enchantment RLK_225e.
        private static void Blightfang(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable self) return;
            var plagued = Cards.FromId("RLK_225e");
            foreach (var enemy in c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray())
                Generic.AddEnchantmentBlock(g, plagued, self, enemy);
        }

        // RLK_225e Plagued: the infected enemy minion dies under its own controller, so "for your opponent" summons the
        // official 2/2 Menacing Zombie with Taunt (RLK_118t3) for the other player (Blightfang's controller).
        private static void PlaguedDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var owner = c.Opponent;
            new SummonTask(SummonSide.DEFAULT, Cards.FromId("RLK_118t3")).Process(g, owner, s, owner.Hero, stack);
        }

        // ---------------------------------------------------------------- round 15 helpers

        // RLK_213 Vengeful Walloper: this controller's recorded card plays whose printed definition carries the OUTCAST
        // keyword. Counts every play of an Outcast card (even if it was not at a hand edge), excludes the opponent's plays,
        // and persists for the whole game through HistoryFacts.
        private static int OutcastCardsPlayed(Controller c)
        {
            var query = c.Game.HistoryFacts.Query;
            return query.Plays().Count(f => f.ControllerId == c.Id && f.DefinitionKnown
                && f.Definition.ReadDefinition()[GameTag.OUTCAST] == 1);
        }

        // Canonical Hearthstone minion types (used by NX2_023 The Purator's "a minion of each minion type").
        private static readonly Race[] MinionTypes =
        {
            Race.BEAST, Race.DEMON, Race.DRAGON, Race.ELEMENTAL, Race.MECHANICAL, Race.MURLOC, Race.NAGA,
            Race.PIRATE, Race.QUILBOAR, Race.TOTEM, Race.UNDEAD
        };

        // NX2_023 The Purator: only when the deck contains no Neutral-class card, draw one random minion of each minion type
        // present among the deck's minions (canonical type order; each drawn card leaves the deck before the next type).
        private static void ThePurator(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            if (c.DeckZone.Any(p => p.Card.Class == CardClass.NEUTRAL)) return;
            foreach (var race in MinionTypes)
            {
                if (c.DeckZone.IsEmpty) break;
                var candidates = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(race)).ToArray();
                if (candidates.Length == 0) continue;
                var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                if (candidates.Length > 1) g.OnRandomHappened(true);
                Generic.Draw(c, pick);
            }
        }

        // NX2_029 Training Session: Discover a Taunt minion, then mark the picked card through the official NX2_029e
        // controller enchantment (script tag 1 = picked entity id, script tag 2 = current turn).
        private static void TrainingSession(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            ctx.Discover(TrainingSessionPool(), ChoiceAction.HAND, afterChoose: new CustomTask(TrainingSessionMark),
                recipeDbfId: 86693);
        }

        private static void TrainingSessionMark(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || t is not IPlayable picked) return;
            // Mark belongs to the Discovering controller (target c); creator is the discovering hero, matching SCH_507e.
            Generic.AddEnchantmentBlock(g, Cards.FromId("NX2_029e"), c.Hero, c, picked.Id, g.Turn);
        }

        private static void TrainingSessionRepeat(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not Enchantment mark || t == null) return;
            if (mark.ScriptTag1 != t.Id || mark.ScriptTag2 != g.Turn) return;
            mark.Remove();
            TrainingSession(g, c, c.Hero, null, stack);
        }

        // RLK_950 Translocation Instructor: choose an enemy minion; swap it with a random minion from the opponent's deck.
        private static void TranslocationInstructor(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable self) return;
            if (t is not Minion chosen || chosen.Controller == c || chosen.Zone != c.Opponent.BoardZone) return;
            var opponent = chosen.Controller;
            var candidates = opponent.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
            if (candidates.Length == 0) return;
            var incoming = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            int position = chosen.ZonePosition;
            // Move the chosen enemy minion into its owner's deck as a fresh card (board damage/state washed off; shuffled in).
            var moved = opponent.BoardZone.Remove(chosen);
            moved.Reset();
            if (!Generic.ShuffleIntoDeck(opponent, self, moved))
            {
                opponent.GraveyardZone.Add(moved);
                return;
            }
            // Bring the randomly selected minion from that deck onto the battlefield in the chosen minion's place.
            Generic.RemoveFromZone.Invoke(opponent, incoming);
            Generic.SummonBlock.Invoke(g, (Minion)incoming, position, self);
            g.DeathProcessingAndAuraUpdate();
        }

        // ---------------------------------------------------------------- round 18 helpers

        // RLK_546 Vast Wisdom: first Discover of a spell costing (3) or less; the pick stays in hand and its entity id is
        // kept on the resolving spell so the second after-choose can swap the two Costs.
        private static void VastWisdom(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            ctx.Discover(VastWisdomPool(), ChoiceAction.HAND, afterChoose: new CustomTask(VastWisdomFirst), recipeDbfId: 84752);
        }

        private static void VastWisdomFirst(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell || t is not IPlayable first) return;
            spell[GameTag.TAG_SCRIPT_DATA_NUM_1] = first.Id;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            ctx.Discover(VastWisdomPool(), ChoiceAction.HAND, afterChoose: new CustomTask(VastWisdomSecond), recipeDbfId: 84752);
        }

        private static void VastWisdomSecond(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell || t is not IPlayable second) return;
            int firstId = spell[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (!g.IdEntityDic.TryGetValue(firstId, out var firstEntity) || firstEntity is not Playable first || first.Zone != c.HandZone)
                return;
            if (second is not Playable secondCard || secondCard.Zone != c.HandZone || ReferenceEquals(first, secondCard)) return;
            int firstCost = first.Cost;
            int secondCost = secondCard.Cost;
            var marker = Cards.FromId("RLK_546e");
            Generic.AddEnchantmentBlock(g, marker, spell, first);
            Generic.AddEnchantmentBlock(g, marker, spell, secondCard);
            CostRules.AddModifier(first, EffectOperator.SET, secondCost);
            CostRules.AddModifier(secondCard, EffectOperator.SET, firstCost);
        }

        // NX2_008 Blazing Transmutation: remember the chosen minion, then Discover a minion whose printed Cost is one more.
        private static void BlazingTransmutation(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable self || t is not Minion target) return;
            if (target.Zone != target.Controller.BoardZone) return;
            self[GameTag.TAG_SCRIPT_DATA_NUM_1] = target.Id;
            new DiscoverTask(CardType.MINION, CardClass.INVALID, (GameTag.COST, RelaSign.EQ, target.Card.Cost + 1),
                ChoiceAction.STACK, new CustomTask(BlazingTransmutationChosen)).Process(g, c, s, null, stack);
        }

        private static void BlazingTransmutationChosen(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell) return;
            var picked = t ?? stack?.Playables?.LastOrDefault();
            if (picked == null) return;
            int targetId = spell[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (!g.IdEntityDic.TryGetValue(targetId, out var entity) || entity is not Minion victim
                || victim.Zone != victim.Controller.BoardZone) return;
            Generic.ChangeEntityBlock(victim.Controller, victim, picked.Card, true);
            g.DeathProcessingAndAuraUpdate();
        }

        // NX2_015 Faithful Companions: sample up to three distinct Beast cards from the actual deck as Discover offers.
        private static void FaithfulCompanions(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var pool = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.BEAST))
                .Select(p => p.Card).GroupBy(card => card.Id).Select(group => group.First()).ToList();
            if (pool.Count == 0) return;
            var offers = new List<Card>(3);
            while (offers.Count < 3 && pool.Count > 0)
            {
                int index = g.Random.Next(pool.Count);
                offers.Add(pool[index]);
                pool.RemoveAt(index);
            }
            g.OnRandomHappened(true);
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            ctx.Discover(offers.ToArray(), ChoiceAction.STACK, afterChoose: new CustomTask(FaithfulCompanionsChosen));
        }

        private static void FaithfulCompanionsChosen(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell) return;
            var chosen = t ?? stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            var candidates = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsSameCardAs(chosen.Card)).ToArray();
            if (candidates.Length == 0) return;
            var real = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Card beastCard = real.Card;
            Generic.RemoveFromZone.Invoke(c, real);
            Generic.SummonBlock.Invoke(g, (Minion)real, -1, spell);
            if (ManathirstRules.Active(spell))
            {
                var copy = (Minion)Entity.FromCard(c, beastCard);
                Generic.SummonBlock.Invoke(g, copy, -1, spell);
            }
            g.DeathProcessingAndAuraUpdate();
        }

        // ---------------------------------------------------------------- round 20 helpers

        // RLK_911 From De Other Side: summon copies of all minion cards in hand, each attacks a random enemy minion, then dies.
        private static void FromDeOtherSide(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell) return;
            var cards = c.HandZone.Where(p => p.Card.Type == CardType.MINION).Select(p => p.Card).ToArray();
            if (cards.Length == 0) return;
            var copies = new List<Minion>();
            foreach (var card in cards)
            {
                if (g.State != State.RUNNING || c.BoardZone.IsFull) break;
                var copy = (Minion)Entity.FromCard(c, card, new EntityData
                {
                    [GameTag.ZONE] = (int)Zone.PLAY,
                    [GameTag.CREATOR] = spell.Id,
                    [GameTag.DISPLAYED_CREATOR] = spell.Id
                });
                Generic.SummonBlock.Invoke(g, copy, -1, spell);
                copies.Add(copy);
            }
            g.DeathProcessingAndAuraUpdate();
            foreach (var copy in copies)
            {
                if (g.State != State.RUNNING) break;
                if (copy.Zone != c.BoardZone || copy.IsDead || copy.ToBeDestroyed) continue;
                var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                if (enemies.Length == 0) break;
                var victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                if (enemies.Length > 1) g.OnRandomHappened(true);
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, copy, victim, stack);
                g.DeathProcessingAndAuraUpdate();
            }
            if (g.State == State.RUNNING)
            {
                foreach (var copy in copies)
                    if (copy.Zone == c.BoardZone && !copy.IsDead && !copy.ToBeDestroyed)
                        copy.ToBeDestroyed = true;
                g.DeathProcessingAndAuraUpdate();
            }
        }

        // RLK_545 Energy Shaper: transform every spell in hand into a random spell costing (3) more, keeping its old Cost.
        private static void EnergyShaper(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable spell) return;
            var handSpells = c.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToArray();
            if (handSpells.Length == 0) return;
            var pool = Cards.RandomPool(g, PoolDestination.Hand, spell);
            foreach (var original in handSpells)
            {
                if (g.State != State.RUNNING) break;
                if (original.Zone != c.HandZone) continue;
                int keptCost = original.Cost;
                int targetPrintedCost = original.Card.Cost + 3;
                var candidates = pool.All.Where(card => card.Type == CardType.SPELL && card.Cost == targetPrintedCost).ToArray();
                if (candidates.Length == 0) continue;
                var picked = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                if (candidates.Length > 1) g.OnRandomHappened(true);
                var transformed = Generic.ChangeEntityBlock(c, original, picked, true);
                if (transformed is Playable playable && playable.Zone == c.HandZone)
                    CostRules.AddModifier(playable, EffectOperator.SET, keptCost);
            }
        }

        // RLK_927 Blood Crusader: the next Paladin minion played this turn costs Health instead of Mana.
        private static void BloodCrusader(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable self) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_927e"), self, c);
            var actor = c.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "RLK_927e");
            actor?.ExpireAtEndOfTurn();
            CostRules.AddNextCardRule(c, CostPaymentKind.Health, CardType.MINION, cardClass: CardClass.PALADIN,
                expiryTurn: g.Turn, enchantmentId: actor?.Id ?? 0);
        }

        // RLK_659 Anub'Rekhan: gain 5 Armor; the next three minions played this turn cost Armor instead of Mana.
        private static void AnubRekhan(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING || s is not IPlayable self) return;
            new ArmorTask(5).Process(g, c, s, t, stack);
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_659e"), self, c);
            var actor = c.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "RLK_659e");
            actor?.ExpireAtEndOfTurn();
            CostRules.AddNextCardRule(c, CostPaymentKind.Armor, CardType.MINION, expiryTurn: g.Turn,
                enchantmentId: actor?.Id ?? 0, count: 3);
        }
    }
}
