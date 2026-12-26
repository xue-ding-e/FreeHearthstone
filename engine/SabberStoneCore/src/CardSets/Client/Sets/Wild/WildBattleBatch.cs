using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Festival of Legends / Battle of the Bands (set 1809, ETC_/JAM_ ids) batch: Battlecry / Deathrattle / spell /
    /// trigger / aura cards built on the shared engine primitives. Every registered card asserts the pinned facts
    /// row (ID, DBF, name, body, class, stats/tags) before attaching its script, and is kept out of the legacy
    /// generated random pools. Each card has a runtime proof in BattleBatchProof (tests/engine-proof/BattleBatchProof.cs).
    ///
    /// Finale is checked as RemainingMana == 0 when the effect resolves, after the card's cost has been paid
    /// (same rule as ETC_075/ETC_376). Overload amounts come from the printed tag 2731 because the export stores
    /// tag 215 as a boolean marker; the engine reads Card.Overload.
    /// </summary>
    internal static class WildBattleBatch
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            CompleteMusic.Apply(register);

            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            void Require(bool condition, string id, Card card = null)
            {
                if (!condition)
                    throw new InvalidOperationException("Unexpected printed card: " + id + (card == null ? "" :
                        " [" + card.Id + " dbf=" + card.AssetId + " name=" + card.Name + " type=" + card.Type + " class=" + card.Class +
                        " cost=" + card.Cost + " atk=" + card.ATK + " health=" + card.Health + " set=" + (int)card.Set +
                        " collectible=" + card.Collectible + " tags=" + string.Join(",", card.Tags.Keys.Select(k => (int)k + ":" + card.Tags[k])) + "]"));
            }

            // "If you control no other minions" evaluated when the Battlecry resolves: the source is already on
            // the board, so every other interactable friendly minion fails the test.
            SelfCondition NoOtherMinions() => new SelfCondition(p =>
                p.Controller.BoardZone.CountInteractable(m => m != p) == 0);

            // ============================================================ NEUTRAL

            // ETC_026 Guitar Soloist — 5-mana 4/3 Neutral Common:
            // Battlecry: If you control no other minions, draw a spell, a minion, and a weapon.
            // The shared DrawOneFromEachCategory helper samples one matching physical deck card per category and
            // draws it through the ordinary draw pipeline; a missing category draws fewer, never fatigues.
            Add(87639, "ETC_026", card =>
            {
                Require(card.Name == "Guitar Soloist" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 5 && card.ATK == 4 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_026", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(NoOtherMinions(), ComplexTask.DrawOneFromEachCategory(
                        SelfCondition.IsSpell, SelfCondition.IsMinion, SelfCondition.IsWeapon))
                };
            });

            // ETC_029 Keyboard Soloist — 4-mana 2/4 Mage Common:
            // Battlecry: If you control no other minions, summon two 1/2 Amps with Spell Damage +1.
            // ETC_029t Keyboard Amplifier is the printed 1-cost 1/2 token with SPELLPOWER +1.
            Add(87648, "ETC_029", card =>
            {
                Require(card.Name == "Keyboard Soloist" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Cost == 4 && card.ATK == 2 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_029", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(NoOtherMinions(), new SummonTask("ETC_029t", 2))
                };
            });
            Add(87653, "ETC_029t", card =>
            {
                Require(card.Name == "Keyboard Amplifier" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 2 && (int)card.Set == 1809 && !card.Collectible
                    && card[GameTag.SPELLPOWER] == 1, "ETC_029t", card);
            });

            // ETC_034 Opera Soloist — 5-mana 4/6 Warlock Common:
            // Battlecry: If you control no other minions, deal 3 damage to all enemy minions.
            Add(87681, "ETC_034", card =>
            {
                Require(card.Name == "Opera Soloist" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Cost == 5 && card.ATK == 4 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_034", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(NoOtherMinions(), new DamageTask(3, EntityType.OP_MINIONS))
                };
            });

            // ETC_035 Drum Soloist — 5-mana 5/5 Warrior Common with Taunt (printed):
            // Battlecry: If you control no other minions, gain +2/+2 and Rush. The printed ETC_035e "Drum Solo"
            // enchantment carries +2/+2; Rush is granted with the shared RUSH tag task (First Blade of Wrynn shape).
            Add(87682, "ETC_035", card =>
            {
                Require(card.Name == "Drum Soloist" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Cost == 5 && card.ATK == 5 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1, "ETC_035", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(NoOtherMinions(), ComplexTask.Create(
                        new AddEnchantmentTask("ETC_035e", EntityType.SOURCE),
                        new SetGameTagTask(GameTag.RUSH, 1, EntityType.SOURCE)))
                };
            });
            Add(87683, "ETC_035e", card =>
            {
                Require(card.Name == "Drum Solo" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2/+2.", "ETC_035e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // ETC_086 Amplified Elekk — 10-mana 6/12 Neutral Common with Taunt (printed):
            // Deathrattle: Deal 3 damage to all enemy minions.
            Add(91076, "ETC_086", card =>
            {
                Require(card.Name == "Amplified Elekk" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 10 && card.ATK == 6 && card.Health == 12 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1, "ETC_086", card);
                card.Power = new Power { DeathrattleTask = new DamageTask(3, EntityType.OP_MINIONS) };
            });

            // ETC_098 Worgen Roadie — 3-mana 3/4 Neutral Rare:
            // Battlecry: Summon a 0/3 Instrument Case for your opponent. (Break it for a random weapon!)
            // The printed ETC_098t Instrument Case is a 2-cost 0/3 with Deathrattle: Add a random weapon to your
            // opponent's hand. SummonOpTask puts the token on the opponent's board; the token's controller is the
            // opponent, so its "your opponent" is the Roadie's controller.
            Add(91511, "ETC_098", card =>
            {
                Require(card.Name == "Worgen Roadie" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_098", card);
                card.Power = new Power { PowerTask = new SummonOpTask("ETC_098t") };
            });
            Add(94860, "ETC_098t", card =>
            {
                Require(card.Name == "Instrument Case" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 2 && card.ATK == 0 && card.Health == 3 && (int)card.Set == 1809 && !card.Collectible
                    && card[GameTag.DEATHRATTLE] == 1, "ETC_098t", card);
                card.Power = new Power { DeathrattleTask = new CustomTask(AddRandomWeaponToOpponentHand) };
            });

            // ETC_101 Cowbell Soloist — 3-mana 4/2 Neutral Common:
            // Battlecry: If you control no other minions, deal 2 damage (to any character).
            // Conditional targeted Battlecry: the target arrow only exists while alone (South Coast Chieftain shape),
            // so the minion can always be played untargeted when another friendly minion is present.
            Add(91885, "ETC_101", card =>
            {
                Require(card.Name == "Cowbell Soloist" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 4 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_101", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.TargetingAvailabilityPredicate = (c, _) => NoOtherFriendlyMinions(c);
                card.SourceTargetingPredicate = (source, _) => NoOtherFriendlyMinions(source);
                card.PoweredUpWhen(NoOtherFriendlyMinions);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t != null && NoOtherFriendlyMinions((IPlayable)s))
                            new DamageTask(2, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // ETC_325 Audio Medic — 2-mana 2/3 Neutral Common with Rush (printed):
            // Finale: Gain Lifesteal. RemainingMana is read after the cost has been paid.
            Add(90699, "ETC_325", card =>
            {
                Require(card.Name == "Audio Medic" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card[GameTag.LIFESTEAL] == 0 && card[(GameTag)2820] == 1, "ETC_325", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.RemainingMana == 0),
                        ComplexTask.LifeSteal(EntityType.SOURCE))
                };
            });

            // ETC_326 Paparazzi — 3-mana 3/4 Neutral Common:
            // Battlecry: Discover a Legendary minion. A generic hand Discover filtered to Legendary minions from the
            // controller's class-and-neutral pool (DiscoverType.LEGENDARY_MINIONS is the old summon-pick recipe).
            Add(90700, "ETC_326", card =>
            {
                Require(card.Name == "Paparazzi" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_326", card);
                card.Power = new Power
                {
                    PowerTask = new DiscoverTask(CardType.MINION, CardClass.INVALID,
                        (GameTag.RARITY, RelaSign.EQ, (int)Rarity.LEGENDARY))
                };
            });

            // ETC_358 Saxophone Soloist — 1-mana 1/2 Shaman Rare:
            // Battlecry: If you control no other minions, add a Saxophone Soloist to your hand.
            Add(92227, "ETC_358", card =>
            {
                Require(card.Name == "Saxophone Soloist" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_358", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(NoOtherMinions(), new AddCardTo("ETC_358", EntityType.HAND))
                };
            });

            // ETC_543 Candleraiser — 4-mana 3/3 Neutral Common with Divine Shield (printed):
            // Finale: Give adjacent minions Divine Shield. IncludeAdjacentTask resolves the living neighbours left
            // and right of the source; SetGameTagTask(STACK) turns their Divine Shield on.
            Add(92242, "ETC_543", card =>
            {
                Require(card.Name == "Candleraiser" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 4 && card.ATK == 3 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.DIVINE_SHIELD] == 1 && card[(GameTag)2820] == 1, "ETC_543", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.RemainingMana != 0) return;
                        var adjacent = new TaskStack();
                        new IncludeAdjacentTask(EntityType.SOURCE).Process(g, c, s, t, adjacent);
                        if (adjacent.Playables.Count > 0)
                            new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.STACK).Process(g, c, s, t, adjacent);
                    })
                };
            });

            // ETC_742 Rolling Stone — 2-mana 2/2 Neutral Common with Rush (printed):
            // Battlecry: If the last card you played costs (1), gain +1/+1. The committed play ledger already holds
            // this card's own play fact, so the previous friendly play is the newest one from another entity. Its
            // PaidCost is the cost actually paid for that card. ETC_742e is the printed +1/+1 enchantment.
            Add(88982, "ETC_742", card =>
            {
                Require(card.Name == "Rolling Stone" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card[GameTag.BATTLECRY] == 1, "ETC_742", card);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(RollingStone) };
            });
            Add(88983, "ETC_742e", card =>
            {
                Require(card.Name == "Rockin' and Rollin'" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_742e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ============================================================ DEMON HUNTER

            // JAM_004 Hollow Hound — 6-mana 3/4 Death Knight/Hunter Beast with Lifesteal and Rush (printed):
            // Also damages minions next to whomever this attacks. The shared CombatRules.Cleave flag handles the
            // splash and its Lifesteal healing (Flamereaper / CS3_021 shape).
            Add(94735, "JAM_004", card =>
            {
                Require(card.Name == "Hollow Hound" && card.Type == CardType.MINION && card.Cost == 6
                    && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.BEAST) && card.Rush && card.LifeSteal
                    && card[CombatRules.Cleave] == 0, "JAM_004", card);
                card.Power = new Power();
                card.Tags[CombatRules.Cleave] = 1;
            });

            // JAM_017 Through Fel and Flames — 0-mana Demon Hunter/Warrior Fel spell:
            // Give a minion Rush. Finale: And +1/+1. Rush is granted with the shared RUSH tag task; the printed
            // JAM_017e "Glaivetar Hero" enchantment carries the Finale +1/+1.
            Add(94820, "JAM_017", card =>
            {
                Require(card.Name == "Through Fel and Flames" && card.Type == CardType.SPELL && card.Cost == 0
                    && (int)card.Set == 1809 && card.Collectible && card[GameTag.MULTIPLE_CLASSES] != 0
                    && card[GameTag.SPELL_SCHOOL] == 7 && card[(GameTag)2820] == 1, "JAM_017", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new SetGameTagTask(GameTag.RUSH, 1, EntityType.TARGET),
                        ComplexTask.Conditional(
                            new SelfCondition(p => p.Controller.RemainingMana == 0),
                            new AddEnchantmentTask("JAM_017e", EntityType.TARGET)))
                };
            });
            Add(98426, "JAM_017e", card =>
            {
                Require(card.Name == "Glaivetar Hero" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "JAM_017e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ============================================================ MAGE / WARLOCK

            // JAM_030 Fanottem, Lord of the Opera — Warlock Legendary with Taunt and Lifesteal (printed):
            // This card's Cost is equal to the amount of cards in your deck. AdaptiveCostEffect(SET) reads the live
            // deck count whenever the hand card's cost is computed, so draws and deck removal move the cost with it.
            Add(95404, "JAM_030", card =>
            {
                Require(card.Name == "Fanottem, Lord of the Opera" && card.Type == CardType.MINION
                    && card.Class == CardClass.WARLOCK && card.Cost == 30 && card.ATK == 15 && card.Health == 15
                    && (int)card.Set == 1809 && card.Collectible && card[GameTag.TAUNT] == 1 && card.LifeSteal,
                    "JAM_030");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.DeckZone.Count, EffectOperator.SET)
                };
            });

            // JAM_032 Fiddlefire Imp — 3-mana 3/3 Warlock Common:
            // Battlecry: Add a random Fire Mage and Fire Warlock spell to your hand. The match generation pool is
            // filtered to spells of the Fire school (2) listing the class (ClassOnly counts multi-class listings).
            Add(94852, "JAM_032", card =>
            {
                Require(card.Name == "Fiddlefire Imp" && card.Type == CardType.MINION
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_032", card);
                card.Power = new Power { PowerTask = new CustomTask(FiddlefireImp) };
            });

            // ============================================================ PRIEST

            // ETC_305 Shadow Chord: Distort — 3-mana Priest Rare Shadow spell:
            // Give a minion -5/-5. If it has 0 Attack, destroy it. The official ETC_305e "Distorted" enchantment
            // applies -5/-5; AttackDamage caps at 0, so any surviving target left at 0 Attack is destroyed.
            Add(90366, "ETC_305", card =>
            {
                Require(card.Name == "Shadow Chord: Distort" && card.Type == CardType.SPELL
                    && card.Class == CardClass.PRIEST && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 6, "ETC_305", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(ShadowChordDistort) };
            });
            Add(94198, "ETC_305e", card =>
            {
                Require(card.Name == "Distorted" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "-5/-5.", "ETC_305e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(-5)) };
            });

            // ============================================================ ROGUE

            // JAM_021 One Hit Wonder — 2-mana 2/1 Rogue Common with Rush (printed), Combo:
            // Gain Poisonous. ComboTask only runs when another card was played this turn.
            Add(95377, "JAM_021", card =>
            {
                Require(card.Name == "One Hit Wonder" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card.Combo && card[GameTag.POISONOUS] == 0, "JAM_021", card);
                card.Power = new Power { ComboTask = ComplexTask.Poisonous(EntityType.SOURCE) };
            });

            // JAM_023 Plagiarizarrr — 3-mana 4/3 Rogue Rare Pirate:
            // Battlecry: Get a copy of the top card of your opponent's deck. Generic.Copy duplicates the physical top
            // deck card into the controller's hand and leaves the opponent's deck untouched; an empty deck copies nothing.
            Add(95825, "JAM_023", card =>
            {
                Require(card.Name == "Plagiarizarrr" && card.Type == CardType.MINION
                    && card.Cost == 3 && card.ATK == 4 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1 && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_023", card);
                card.Power = new Power { PowerTask = new CustomTask(Plagiarizarrr) };
            });

            // ============================================================ MAGE

            // JAM_002 Star Power — 5-mana Hunter/Mage Rare Arcane spell:
            // Deal $5 damage to a random enemy minion. Repeat this with 1 less damage. One independent random hit
            // per damage step (5,4,3,2,1) against the living enemy minions; each step re-evaluates the board and
            // stops when no enemy minion remains. Spell Damage is applied to every hit ($ marker).
            Add(96627, "JAM_002", card =>
            {
                Require(card.Name == "Star Power" && card.Type == CardType.SPELL && card.Cost == 5
                    && (int)card.Set == 1809 && card.Collectible && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_002", card);
                card.Power = new Power { PowerTask = new CustomTask(StarPower) };
            });

            // ============================================================ SHAMAN / WARRIOR

            // JAM_013 Jam Session — 2-mana Shaman/Warrior Rare Fire spell with Overload (1) printed:
            // Give a friendly minion +3/+3. Deal $1 damage to all other minions. JAM_013e "Jamming Out" carries the
            // +3/+3; the area hit uses the spell-damage pipeline and excludes the buffed target (DED_518 shape).
            Add(96628, "JAM_013", card =>
            {
                Require(card.Name == "Jam Session" && card.Type == CardType.SPELL && card.Cost == 2
                    && (int)card.Set == 1809 && card.Collectible && card[GameTag.MULTIPLE_CLASSES] != 0
                    && card[GameTag.SPELL_SCHOOL] == 2 && card[GameTag.OVERLOAD] == 1 && card[(GameTag)2731] == 1,
                    "JAM_013");
                card.Overload = 1;
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion) return;
                        new AddEnchantmentTask("JAM_013e", EntityType.TARGET).Process(g, c, s, t, stack);
                        var others = new TaskStack();
                        new IncludeTask(EntityType.ALLMINIONS, new[] { EntityType.TARGET }).Process(g, c, s, t, others);
                        if (others.Playables.Count > 0)
                            new DamageTask(1, EntityType.STACK, spellDmg: true).Process(g, c, s, t, others);
                    })
                };
            });
            Add(102169, "JAM_013e", card =>
            {
                Require(card.Name == "Jamming Out" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+3/+3.", "JAM_013e");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });

            // ============================================================ SECOND WAVE

            // ETC_200 Rush the Stage — 3-mana Demon Hunter Rare spell:
            // Draw two Rush minions. They cost (1) less. The shared DrawFromDeck helper samples up to two physical deck
            // minions with the printed Rush keyword and draws them; each drawn card still in hand gets ETC_200e.
            Add(97003, "ETC_200", card =>
            {
                Require(card.Name == "Rush the Stage" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible, "ETC_200", card);
                card.Power = new Power { PowerTask = new CustomTask(RushTheStage) };
            });
            Add(97004, "ETC_200e", card =>
            {
                Require(card.Name == "Rush the Stage" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Costs (1) less.", "ETC_200e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // ETC_208 Stranglethorn Heart — 8-mana Hunter Epic spell with Tradeable (printed):
            // Resurrect all friendly Beasts that cost (5) or more. Friendly death facts preserve the printed card; every
            // friendly Beast death with printed cost >= 5 is summoned back through SummonRecordedDeath until the board
            // is full (Unending Swarm shape). The Deathrattle-generated Hyenas (cost 2) are not eligible.
            Add(97363, "ETC_208", card =>
            {
                Require(card.Name == "Stranglethorn Heart" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Cost == 8 && (int)card.Set == 1809 && card.Collectible && card[GameTag.TRADEABLE] == 1,
                    "ETC_208", card);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(StranglethornHeart) };
            });

            // ETC_318 Boogie Down — 3-mana Paladin Common Holy spell:
            // Summon two 1-Cost minions from your deck. Finale: Summon another. RecruitTask pulls random matching minions
            // out of the physical deck and summons them; the Finale extra recruit runs when RemainingMana is 0.
            Add(90689, "ETC_318", card =>
            {
                Require(card.Name == "Boogie Down" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 5 && card[(GameTag)2820] == 1, "ETC_318", card);
                card.Power = new Power { PowerTask = new CustomTask(BoogieDown) };
            });

            // ETC_321 Annoy-o-Troupe — 9-mana 3/6 Paladin Epic Mech with Taunt and Divine Shield (printed):
            // Deathrattle: Summon three 1/2 Mechs with Taunt and Divine Shield. The printed token is CORE_GVG_085
            // Annoy-o-Tron (the pinned 1452 reference), already owned by the CORE module.
            Add(90695, "ETC_321", card =>
            {
                Require(card.Name == "Annoy-o-Troupe" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Cost == 9 && card.ATK == 3 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.MECHANICAL) && card[GameTag.TAUNT] == 1 && card[GameTag.DIVINE_SHIELD] == 1
                    && card[GameTag.DEATHRATTLE] == 1, "ETC_321", card);
                card.Power = new Power
                {
                    DeathrattleTask = new SummonTask("CORE_GVG_085", 3, SummonSide.DEATHRATTLE)
                };
            });

            // ETC_356 Altered Chord — 5-mana Shaman Rare Nature spell with Lifesteal (printed):
            // Deal $6 damage to a minion. Costs (3) less if you're Overloaded. The cost aura reads the controller's
            // outstanding Overload (OverloadOwed or OverloadLocked) live; the damage uses the spell-damage pipeline,
            // and the printed Lifesteal heals the caster's hero through Character.Damage.
            Add(92222, "ETC_356", card =>
            {
                Require(card.Name == "Altered Chord" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Cost == 5 && (int)card.Set == 1809 && card.Collectible && card.LifeSteal
                    && card[GameTag.SPELL_SCHOOL] == 4, "ETC_356", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 3, EffectOperator.SUB,
                        new SelfCondition(p => p.Controller.OverloadLocked > 0 || p.Controller.OverloadOwed > 0)),
                    PowerTask = new DamageTask(6, EntityType.TARGET, spellDmg: true)
                };
            });

            // ETC_362 JIVE, INSECT! — 5-mana Shaman Epic Fire spell with Overload (2):
            // Transform a minion into Ragnaros the Firelord (EX1_298). TransformTask replaces the target in place.
            Add(92232, "ETC_362", card =>
            {
                Require(card.Name == "JIVE, INSECT!" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Cost == 5 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 2
                    && card[GameTag.OVERLOAD] == 1, "ETC_362", card);
                card.Overload = 2;
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new TransformTask("EX1_298", EntityType.TARGET) };
            });

            // ETC_369 Chill Vibes — 3-mana Shaman Common Frost spell:
            // Restore #8 Health. Finale: Summon a 3/3 Elemental with Taunt (printed ETC_369t Chill Elemental).
            // The heal targets any character; the Finale token is summoned when RemainingMana is 0.
            Add(92325, "ETC_369", card =>
            {
                Require(card.Name == "Chill Vibes" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 3
                    && card[(GameTag)2820] == 1, "ETC_369", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        new HealTask(8, EntityType.TARGET).Process(g, c, s, t, stack);
                        if (c.RemainingMana == 0)
                            new SummonTask("ETC_369t").Process(g, c, s, t, stack);
                    })
                };
            });
            Add(97075, "ETC_369t", card =>
            {
                Require(card.Name == "Chill Elemental" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 3 && (int)card.Set == 1809 && !card.Collectible
                    && card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1, "ETC_369t", card);
            });

            // ETC_370 Pack the House — 7-mana Shaman Common spell with Overload (2):
            // Summon a random 6, 5, 4, and 3-Cost minion. Four independent cost-bucket summons from the match summon pool.
            Add(92335, "ETC_370", card =>
            {
                Require(card.Name == "Pack the House" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Cost == 7 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.OVERLOAD] == 1 && card[(GameTag)2731] == 2, "ETC_370", card);
                card.Overload = 2;
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.SummonRandomMinion(GameTag.COST, 6),
                        ComplexTask.SummonRandomMinion(GameTag.COST, 5),
                        ComplexTask.SummonRandomMinion(GameTag.COST, 4),
                        ComplexTask.SummonRandomMinion(GameTag.COST, 3))
                };
            });

            // ETC_375 Peaceful Piper — 1-mana 1/1 Druid Common minion, Choose One:
            // Draw a Beast; or Discover one. ETC_375a Friendly Face draws a Beast from the deck; ETC_375b Happy Hippie
            // runs the shared Beast Discover (controller class + neutral Beasts).
            Add(94204, "ETC_375", card =>
            {
                Require(card.Name == "Peaceful Piper" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1, "ETC_375", card);
            });
            Add(97387, "ETC_375a", card =>
            {
                Require(card.Name == "Friendly Face" && card.Type == CardType.SPELL && card.Cost == 1 && !card.Collectible
                    && (int)card.Set == 1809 && card.Text == "Draw a Beast.", "ETC_375a", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.DrawFromDeck(1, new SelfCondition(p => p.Card.IsRace(Race.BEAST)))
                };
            });
            Add(97388, "ETC_375b", card =>
            {
                Require(card.Name == "Happy Hippie" && card.Type == CardType.SPELL && card.Cost == 1 && !card.Collectible
                    && (int)card.Set == 1809 && card.Text == "<b>Discover</b> a Beast.", "ETC_375b", card);
                card.Power = new Power { PowerTask = new DiscoverTask(DiscoverType.BEAST) };
            });

            // ETC_535 Synthesize — 1-mana Mage Common spell:
            // Add a random 1, 2, and 3-Cost Elemental to your hand. One independent random Elemental minion from each cost.
            Add(90738, "ETC_535", card =>
            {
                Require(card.Name == "Synthesize" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Cost == 1 && (int)card.Set == 1809 && card.Collectible, "ETC_535", card);
                card.Power = new Power { PowerTask = new CustomTask(Synthesize) };
            });

            // ETC_836 Mister Mukla — 6-mana 10/10 Hunter Legendary Beast with Rush (printed):
            // Battlecry: Fill your opponent's hand with Bananas. The pinned 1452 reference is EX1_014t Bananas, the
            // 1-cost "Give a minion +1/+1." spell; Bananas are added one at a time until the opponent's hand is full.
            Add(91498, "ETC_836", card =>
            {
                Require(card.Name == "Mister Mukla" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Cost == 6 && card.ATK == 10 && card.Health == 10 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.BEAST) && card.Rush && card[GameTag.BATTLECRY] == 1, "ETC_836", card);
                card.Power = new Power { PowerTask = new CustomTask(FillOpponentHandWithBananas) };
            });

            // ============================================================ JAM_027 FANBOY

            // JAM_027 Fanboy — 2-mana 2/2 Druid/Priest Common minion, Choose One:
            // Give a friendly minion +2 Attack and Rush; or +2 Health and Lifesteal. The printed option spells carry
            // the target requirement and apply the official JAM_027ae / JAM_027be enchantments.
            Add(98413, "JAM_027", card =>
            {
                Require(card.Name == "Fanboy" && card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2
                    && card.Health == 2 && (int)card.Set == 1809 && card.Collectible && card.ChooseOne
                    && card[GameTag.CHOOSE_ONE] == 1 && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_027", card);
            });
            Add(98414, "JAM_027a", card =>
            {
                Require(card.Name == "Zok Rocks!" && card.Type == CardType.SPELL && card.Cost == 2 && !card.Collectible
                    && (int)card.Set == 1809 && card.Text == "Give a friendly minion +2 Attack and <b>Rush</b>.",
                    "JAM_027a", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("JAM_027ae", EntityType.TARGET) };
            });
            Add(98628, "JAM_027ae", card =>
            {
                Require(card.Name == "Zok's Biggest Fan" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2 Attack and <b>Rush</b>.", "JAM_027ae", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Rush) };
            });
            Add(98415, "JAM_027b", card =>
            {
                Require(card.Name == "Poison Bloom!" && card.Type == CardType.SPELL && card.Cost == 2 && !card.Collectible
                    && (int)card.Set == 1809 && card.Text == "[x]Give a friendly minion\n+2 Health and <b>Lifesteal</b>.",
                    "JAM_027b", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("JAM_027be", EntityType.TARGET) };
            });
            Add(98629, "JAM_027be", card =>
            {
                Require(card.Name == "Hedanis's Biggest Fan" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2 Health and <b>Lifesteal</b>.", "JAM_027be", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2), Effects.Lifesteal) };
            });

            // ============================================================ THIRD WAVE

            // ETC_324 Jitterbug — 4-mana 4/3 Paladin Rare with Divine Shield (printed):
            // After a friendly character loses Divine Shield, draw a card. The LOSE_DIVINE_SHIELD event carries the
            // character that lost the shield; TriggerSource.FRIENDLY accepts any friendly character (minions and hero),
            // while an enemy losing Divine Shield never satisfies the controller check.
            Add(90698, "ETC_324", card =>
            {
                Require(card.Name == "Jitterbug" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Cost == 4 && card.ATK == 4 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.DIVINE_SHIELD] == 1, "ETC_324", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.LOSE_DIVINE_SHIELD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new DrawTask(1)
                    }
                };
            });

            // ETC_410 Snakebite — 2-mana 1/1 Demon Hunter Common with Rush (printed):
            // Battlecry: Gain +1/+1 for each minion that died this turn. The append-only death ledger records every
            // minion death of the current turn (both sides); each death applies one official ETC_410e +1/+1 enchantment.
            Add(90608, "ETC_410", card =>
            {
                Require(card.Name == "Snakebite" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 2 && card.ATK == 1 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card[GameTag.BATTLECRY] == 1, "ETC_410", card);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(Snakebite) };
            });
            Add(90609, "ETC_410e", card =>
            {
                Require(card.Name == "Piercing" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_410e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ============================================================ FOURTH WAVE

            // ETC_081 Void Virtuoso — 1-mana 1/3 Warlock Common:
            // During your turn, your hero is Immune. The shared hero aura pattern (Violet Illusionist KAR_712):
            // a restless HERO aura conditioned on it being the controller's turn.
            Add(90854, "ETC_081", card =>
            {
                Require(card.Name == "Void Virtuoso" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_081", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HERO, Effects.Immune)
                    {
                        Condition = SelfCondition.IsMyTurn,
                        Restless = true
                    }
                };
            });

            // ETC_398 Eye of Shadow — 2-mana 2/3 Demon Hunter Rare:
            // Your hero has Lifesteal. A HERO aura attaches the printed LIFESTEAL tag to the controller's hero while
            // this minion is alive; Hero.HasLifeSteal then heals the hero for damage the hero deals.
            Add(96997, "ETC_398", card =>
            {
                Require(card.Name == "Eye of Shadow" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_398", card);
                card.Power = new Power { Aura = new Aura(AuraType.HERO, Effects.Lifesteal) };
            });

            // ETC_337 Funkfin — 3-mana 2/2 Paladin Common Murloc with Divine Shield (printed):
            // Your minions with Divine Shield have +2 Attack. A BOARD aura whose Condition runs on each friendly
            // minion gives the Attack bonus only to shielded minions (Funkfin itself included) and ends with it.
            Add(91066, "ETC_337", card =>
            {
                Require(card.Name == "Funkfin" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Cost == 3 && card.ATK == 2 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card.DivineShield && card[GameTag.AURA] == 1, "ETC_337", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2))
                    {
                        // Divine Shield can be gained or lost while Funkfin stays put, so re-evaluate the per-minion
                        // condition on every aura refresh rather than only when the aura first activates.
                        Restless = true,
                        Condition = new SelfCondition(p => p is Character ch && ch.HasDivineShield)
                    }
                };
            });

            // ETC_536 Audio Splitter — 2-mana 3/2 Mage Common:
            // Deathrattle: Copy the highest Cost spell in your hand. Ties at the highest Cost pick one uniformly at
            // random (OnRandomHappened when there is more than one candidate); the copy uses Generic.Copy so the hand
            // entity keeps its printed cost and enchantments.
            Add(90856, "ETC_536", card =>
            {
                Require(card.Name == "Audio Splitter" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Cost == 2 && card.ATK == 3 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.DEATHRATTLE] == 1, "ETC_536", card);
                card.Power = new Power { DeathrattleTask = new CustomTask(CopyHighestCostSpell) };
            });

            // ETC_328 Lead Dancer — 6-mana 4/2 Paladin Rare:
            // Deathrattle: Summon a minion from your deck with less Attack than this minion. A random physical deck
            // minion whose current Attack is below the dying Lead Dancer's Attack is removed from the deck and summoned.
            Add(90941, "ETC_328", card =>
            {
                Require(card.Name == "Lead Dancer" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Cost == 6 && card.ATK == 4 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.DEATHRATTLE] == 1, "ETC_328", card);
                card.Power = new Power { DeathrattleTask = new CustomTask(LeadDancer) };
            });

            // ETC_072 Beatboxer — 3-mana 4/3 Rogue Rare with Combo (printed):
            // Combo: Deal 4 damage randomly split among all enemies. Four independent spell-damage-free 1-damage hits
            // on random enemy characters (heroes and minions), deaths settling between hits (SplitHits.Inline shape).
            Add(90561, "ETC_072", card =>
            {
                Require(card.Name == "Beatboxer" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Cost == 3 && card.ATK == 4 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.Combo && card[GameTag.BATTLECRY] == 0, "ETC_072", card);
                card.Power = new Power
                {
                    ComboTask = SplitHits.Inline(4, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1),
                        deathProcessing: true, spellDmg: false)
                };
            });

            // ETC_077 Disc Jockey — 2-mana 4/1 Rogue Common with Combo (printed):
            // Combo: Add a random Combo card to your hand. The shared generation pool is filtered to collectible cards
            // carrying the printed COMBO tag, excluding this source (modern generation rule).
            Add(90600, "ETC_077", card =>
            {
                Require(card.Name == "Disc Jockey" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Cost == 2 && card.ATK == 4 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.Combo && card[GameTag.BATTLECRY] == 0, "ETC_077", card);
                card.Power = new Power { ComboTask = new CustomTask(AddRandomComboCard) };
            });

            // ETC_338 Power Chord: Synchronize — 2-mana Priest Common Holy spell:
            // Choose a minion. Add a copy of it to your hand. Finale: Give both +1/+2. The printed ETC_338e
            // "Synchronized" enchantment is applied to the original minion and to the copy when RemainingMana is 0.
            Add(91067, "ETC_338", card =>
            {
                Require(card.Name == "Power Chord: Synchronize" && card.Type == CardType.SPELL
                    && card.Class == CardClass.PRIEST && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.SPELL_SCHOOL] == 5, "ETC_338", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(PowerChordSynchronize) };
            });
            Add(91505, "ETC_338e", card =>
            {
                Require(card.Name == "Synchronized" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+2.", "ETC_338e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // ETC_394 Taste of Chaos — 1-mana Demon Hunter Common Fel spell:
            // Deal $2 damage to a minion. Finale: Discover a Fel spell. The damage uses spell damage; when the spell
            // resolves with RemainingMana == 0, a generic hand Discover is filtered to Fel-school spells (7) of the
            // controller's class and neutral.
            Add(96946, "ETC_394", card =>
            {
                Require(card.Name == "Taste of Chaos" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 1 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 7,
                    "ETC_394", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (c.RemainingMana == 0)
                            new DiscoverTask(CardType.SPELL, CardClass.INVALID,
                                (GameTag.SPELL_SCHOOL, RelaSign.EQ, 7)).Process(g, c, s, t, stack);
                    })
                };
            });

            // ETC_540 Pyrotechnician — 4-mana 2/5 Neutral Common:
            // After you cast a spell, add a random Fire spell to your hand. AFTER_CAST with TriggerSource.FRIENDLY
            // fires once for each friendly spell; the random Fire spell comes from the shared hand generation pool.
            Add(92235, "ETC_540", card =>
            {
                Require(card.Name == "Pyrotechnician" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 4 && card.ATK == 2 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_540", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(AddRandomFireSpell)
                    }
                };
            });

            // ETC_833 Arrow Smith — 2-mana 2/3 Hunter Common:
            // After you cast a spell, deal 1 damage to the lowest Health enemy. Enemy characters are the enemy hero
            // and all living enemy minions; the lowest current Health wins, with a uniform random tie-break.
            Add(91496, "ETC_833", card =>
            {
                Require(card.Name == "Arrow Smith" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_833", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ArrowSmithShot)
                    }
                };
            });

            // ETC_105 Stereo Totem — 2-mana 0/3 Neutral Common Totem:
            // At the end of your turn, give a random minion in your hand +2/+2. TURN_END fires only at the end of the
            // owner's turn unless EitherTurn is set; ETC_105e is the printed Bass Boost +2/+2.
            Add(92246, "ETC_105", card =>
            {
                Require(card.Name == "Stereo Totem" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 2 && card.ATK == 0 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.TOTEM), "ETC_105", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask(BuffRandomHandMinion)
                    }
                };
            });
            Add(92247, "ETC_105e", card =>
            {
                Require(card.Name == "Bass Boost" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2/+2.", "ETC_105e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // ETC_111 Merch Seller — 4-mana 3/5 Neutral Common:
            // At the end of your turn, put a random spell on the top of your opponent's deck. DeckZone.PutOnTop adds
            // to the draw end (DeckZone.TopCard); the spell is generated from the match hand pool as any collectible spell.
            Add(92258, "ETC_111", card =>
            {
                Require(card.Name == "Merch Seller" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 4 && card.ATK == 3 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_111", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask(PutRandomSpellOnOpponentDeckTop)
                    }
                };
            });

            // ETC_336 Freebird — 4-mana 2/2 Neutral Epic with Charge (printed):
            // Battlecry: Gain +1/+1 for each other Freebird you've played this game. The play ledger holds every
            // committed friendly play including this one, so other plays are the same-card facts from other entities;
            // each applies one ETC_336e +1/+1.
            Add(90972, "ETC_336", card =>
            {
                Require(card.Name == "Freebird" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 4 && card.ATK == 2 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.CHARGE] == 1 && card[GameTag.BATTLECRY] == 1, "ETC_336", card);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(Freebird) };
            });
            Add(98085, "ETC_336e", card =>
            {
                Require(card.Name == "Avian Freedom" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_336e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ETC_073 Rhyme Spinner — 3-mana 1/3 Rogue Rare with Rush (printed), Combo:
            // Gain +1/+1 for each other Combo card you've played this game. ComboTask runs only when Combo is active;
            // prior committed plays whose printed card carries COMBO count (excluding this entity), one ETC_073e each.
            Add(90572, "ETC_073", card =>
            {
                Require(card.Name == "Rhyme Spinner" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Cost == 3 && card.ATK == 1 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card.Combo, "ETC_073", card);
                card.ConsumesHistory = true;
                card.Power = new Power { ComboTask = new CustomTask(RhymeSpinner) };
            });
            Add(90576, "ETC_073e", card =>
            {
                Require(card.Name == "Turn It Up!" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_073e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ETC_408 Power Slider — 3-mana 2/3 Warrior Rare with Rush (printed):
            // Battlecry: Gain +1/+1 for each minion of a different type you've played this game. The play ledger stores
            // each played card's races; distinct minion types across earlier friendly minion plays (this entity
            // excluded) each add one ETC_408e +1/+1.
            Add(90541, "ETC_408", card =>
            {
                Require(card.Name == "Power Slider" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Cost == 3 && card.ATK == 2 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card[GameTag.BATTLECRY] == 1, "ETC_408", card);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(PowerSlider) };
            });
            Add(98435, "ETC_408e", card =>
            {
                Require(card.Name == "Sliding" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_408e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ETC_420 Outfit Tailor — 3-mana 2/2 Neutral Common:
            // Battlecry: Give a friendly minion Attack and Health equal to this minion's. The printed ETC_420e
            // "Snazzy" (Increased stats.) uses the engine's script-tag Attack/Health enchant: the Battlecry passes the
            // Tailor's current Attack as ScriptTag1 and its current Health as ScriptTag2 to AddEnchantmentBlock.
            Add(90968, "ETC_420", card =>
            {
                Require(card.Name == "Outfit Tailor" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 2 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_420", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(OutfitTailor) };
            });
            Add(92341, "ETC_420e", card =>
            {
                Require(card.Name == "Snazzy" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Increased stats.", "ETC_420e", card);
                card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddAttackHealthScriptTag };
            });

            // ETC_371 Inzah — 5-mana 5/5 Shaman Legendary:
            // Battlecry: For the rest of the game, your Overload cards cost (1) less. The printed ETC_371e1
            // "Super Cool" is a player-bound HAND aura that reduces the Cost of cards carrying the Overload keyword;
            // it stays attached to the controller after Inzah leaves play.
            Add(92338, "ETC_371", card =>
            {
                Require(card.Name == "Inzah" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Cost == 5 && card.ATK == 5 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_371", card);
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("ETC_371e1", EntityType.CONTROLLER)
                };
            });
            Add(102180, "ETC_371e1", card =>
            {
                Require(card.Name == "Super Cool" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "For the rest of the game, your <b>Overload<b> cards cost (1) less.",
                    "ETC_371e1", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsOverloadCard }
                };
            });

            // ============================================================ FIFTH WAVE — OVERHEAL / ARMOR / RIFFS / HARMONIC

            // ETC_334 Heartbreaker Hedanis — 4-mana 4/8 Priest Legendary:
            // Battlecry: Deal 4 damage to this minion. Overheal: Deal 5 damage to a random enemy. The Battlecry is a
            // self-damage DamageTask; the Overheal ability lives in WildBattleBatch.OnOverheal (shared hook dispatch).
            Add(90956, "ETC_334", card =>
            {
                Require(card.Name == "Heartbreaker Hedanis" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Cost == 4 && card.ATK == 4 && card.Health == 8 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1 && card[(GameTag)2821] == 1, "ETC_334", card);
                card.Power = new Power { PowerTask = new DamageTask(4, EntityType.SOURCE) };
            });

            // ETC_339 Heartthrob — 3-mana 2/5 Priest Epic:
            // Overheal: Summon a random minion with Cost equal to the amount Overhealed. No Battlecry; the shared
            // Overheal hook reads the overheal amount (heal - missing) and summons from the match summon pool.
            Add(91079, "ETC_339", card =>
            {
                Require(card.Name == "Heartthrob" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Cost == 3 && card.ATK == 2 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 0 && card[(GameTag)2821] == 1, "ETC_339", card);
            });

            // JAM_024 Ambient Lightspawn — 4-mana 3/4 Priest Common:
            // Finale and Overheal: Give another random friendly minion +2/+2. The Finale half runs as a Battlecry when
            // RemainingMana is 0; the Overheal half runs through WildBattleBatch.OnOverheal. JAM_024e is the printed +2/+2.
            Add(97579, "JAM_024", card =>
            {
                Require(card.Name == "Ambient Lightspawn" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Cost == 4 && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2820] == 1 && card[(GameTag)2821] == 1, "JAM_024", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.RemainingMana == 0) GiveOtherFriendlyMinionAmbience(g, c, (IPlayable)s);
                    })
                };
            });
            Add(98445, "JAM_024e", card =>
            {
                Require(card.Name == "Ambience" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2/+2.", "JAM_024e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // ETC_332 Dreamboat — 2-mana 1/2 Priest Rare:
            // Battlecry: Restore #3 Health to all other friendly minions. Gain +1/+1 for each one Overhealed. The
            // Battlecry heals each other friendly minion through HealTask and counts those whose missing Health was
            // below 3 before the heal; each Overhealed minion applies one printed ETC_332e +1/+1 to Dreamboat.
            Add(90952, "ETC_332", card =>
            {
                Require(card.Name == "Dreamboat" && card.Type == CardType.MINION && card.Class == CardClass.PRIEST
                    && card.Cost == 2 && card.ATK == 1 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_332", card);
                card.Power = new Power { PowerTask = new CustomTask(Dreamboat) };
            });
            Add(102181, "ETC_332e", card =>
            {
                Require(card.Name == "So Dreamy!" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_332e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // JAM_025 Funnel Cake — 2-mana Druid/Priest Rare spell:
            // Restore #3 Health to a minion and its neighbors. For each one Overhealed, refresh a Mana Crystal.
            // IncludeAdjacentTask(TARGET, includeCentre: true) collects the target and its living neighbours; each is
            // healed by HealTask and counted as Overhealed when it was missing fewer than 3 Health before the heal.
            Add(95394, "JAM_025", card =>
            {
                Require(card.Name == "Funnel Cake" && card.Type == CardType.SPELL && card.Cost == 2
                    && (int)card.Set == 1809 && card.Collectible && card[GameTag.MULTIPLE_CLASSES] != 0
                    && card[(GameTag)2821] == 0, "JAM_025", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(FunnelCake) };
            });

            // ETC_355 Razorfen Rockstar — 1-mana 1/3 Warrior Common:
            // After you gain Armor, gain 2 more. The ARMOR trigger watches the controller's hero (FastExecution keeps
            // the gained amount live). A per-controller guard tag stops the bonus ArmorTask's own ARMOR event from
            // re-triggering the same ability, so each real Armor gain adds exactly 2 extra Armor.
            Add(91888, "ETC_355", card =>
            {
                Require(card.Name == "Razorfen Rockstar" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TRIGGER_VISUAL] == 1, "ETC_355", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ARMOR)
                    {
                        TriggerSource = TriggerSource.HERO,
                        FastExecution = true,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventNumber > 0
                            && p.Controller[RazorfenArmorGuardTag] == 0),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            c[RazorfenArmorGuardTag] = 1;
                            try
                            {
                                new ArmorTask(2).Process(g, c, s, t, stack);
                            }
                            finally
                            {
                                c[RazorfenArmorGuardTag] = 0;
                            }
                        })
                    }
                };
            });

            // ETC_363 Verse Riff — 1-mana Warrior Common Riff spell:
            // Give your hero +2 Attack this turn. Gain 2 Armor. Finale: Play your last Riff. The printed ETC_363e
            // "Verse" one-turn Attack enchantment is attached to the hero; the controller's last-Riff tag records
            // which Riff was played; with RemainingMana == 0 the previous Riff's base effect is replayed (Riff
            // abilities do not chain their own Finale when replayed by this effect).
            Add(92266, "ETC_363", card =>
            {
                Require(card.Name == "Verse Riff" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Cost == 1 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2820] == 1, "ETC_363", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => PlayRiff(g, c, s, stack, 1))
                };
            });
            Add(92269, "ETC_363e", card =>
            {
                Require(card.Name == "Verse" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2 Attack this turn.", "ETC_363e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
            });

            // ETC_364 Chorus Riff — 3-mana Warrior Rare Riff spell:
            // Draw a minion. Give it +3/+3. Finale: Play your last Riff. DrawFromDeck pulls a physical deck minion; each
            // drawn card still in hand receives the printed ETC_364e "Chorus" +3/+3.
            Add(92267, "ETC_364", card =>
            {
                Require(card.Name == "Chorus Riff" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2820] == 1, "ETC_364", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => PlayRiff(g, c, s, stack, 2))
                };
            });
            Add(97347, "ETC_364e", card =>
            {
                Require(card.Name == "Chorus" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+3/+3.", "ETC_364e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });

            // ETC_365 Bridge Riff — 5-mana Warrior Epic Riff spell:
            // Summon a 3/4 Rocker with Taunt and a 4/3 with Rush. Finale: Play your last Riff. The printed tokens are
            // ETC_365t Tough Rocker (3/4 Taunt) and ETC_365t2 Hyped Rocker (4/3 Rush).
            Add(92268, "ETC_365", card =>
            {
                Require(card.Name == "Bridge Riff" && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR
                    && card.Cost == 5 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2820] == 1, "ETC_365", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => PlayRiff(g, c, s, stack, 3))
                };
            });
            Add(92271, "ETC_365t", card =>
            {
                Require(card.Name == "Tough Rocker" && card.Type == CardType.MINION && card.Cost == 3
                    && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && !card.Collectible
                    && card[GameTag.TAUNT] == 1, "ETC_365t", card);
            });
            Add(92270, "ETC_365t2", card =>
            {
                Require(card.Name == "Hyped Rocker" && card.Type == CardType.MINION && card.Cost == 3
                    && card.ATK == 4 && card.Health == 3 && (int)card.Set == 1809 && !card.Collectible
                    && card.Rush, "ETC_365t2", card);
            });

            // ETC_379 Harmonic Mood — 2-mana Druid Common Harmonic spell:
            // Give your hero +2 Attack this turn. Gain 4 Armor. (Swaps each turn.) The Hearthstone hand-cycle pattern
            // (ETC_717): a TURN_END HAND trigger swaps the card in hand to ETC_379t Dissonant Mood at the end of its
            // owner's turn, and Dissonant Mood swaps back on the next own turn end. ETC_379e / ETC_379e2 are the printed
            // one-turn Hero Attack enchantments; Armor is gained through ArmorTask.
            Add(94210, "ETC_379", card =>
            {
                Require(card.Name == "Harmonic Mood" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible, "ETC_379", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("ETC_379e", EntityType.HERO),
                        new ArmorTask(4)),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_379")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_379t"), false);
                        })
                    }
                };
            });
            Add(94211, "ETC_379t", card =>
            {
                Require(card.Name == "Dissonant Mood" && card.Type == CardType.SPELL && card.Class == CardClass.DRUID
                    && card.Cost == 2 && (int)card.Set == 1809 && !card.Collectible, "ETC_379t", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("ETC_379e2", EntityType.HERO),
                        new ArmorTask(2)),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_379t")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_379"), false);
                        })
                    }
                };
            });
            Add(94779, "ETC_379e", card =>
            {
                Require(card.Name == "Harmonic Drums" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2 Attack this turn.", "ETC_379e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
            });
            Add(94780, "ETC_379e2", card =>
            {
                Require(card.Name == "Dissonant Drums" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+4 Attack this turn.", "ETC_379e2", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true } };
            });

            // ============================================================ SIXTH WAVE

            // ETC_068 Baritone Imp — 2-mana 2/2 Warlock Common Demon:
            // Battlecry: Take Fatigue damage. Gain that much Attack and Health. The shared Draw.ApplyFatigue advances
            // the hero's Fatigue counter and deals the new counter value as fatigue damage; the counter delta is the
            // amount gained through the printed ETC_068e "Do Re Mi" script-tag Attack/Health enchantment.
            Add(90439, "ETC_068", card =>
            {
                Require(card.Name == "Baritone Imp" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "ETC_068", card);
                card.Power = new Power { PowerTask = new CustomTask(BaritoneImp) };
            });
            Add(90986, "ETC_068e", card =>
            {
                Require(card.Name == "Do Re Mi" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Increased stats.", "ETC_068e", card);
                card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddAttackHealthScriptTag };
            });

            // ETC_069 Crescendo — 2-mana Warlock Rare Fel spell:
            // Take Fatigue damage. Deal that much damage to all enemies. The fatigue counter delta (1, 2, ...) is dealt
            // to the enemy hero and every living enemy minion through one DamageTask(ENEMIES); no spell-damage scaling
            // because the text has no $ marker and the amount is fixed by the Fatigue counter.
            Add(90440, "ETC_069", card =>
            {
                Require(card.Name == "Crescendo" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 7,
                    "ETC_069", card);
                card.Power = new Power { PowerTask = new CustomTask(Crescendo) };
            });

            // ETC_070 Crazed Conductor — 4-mana 3/4 Warlock Epic:
            // Battlecry: Take Fatigue damage. Summon that many 3/3 Imps. The printed ETC_070t Orchestral Imp is the
            // 3-cost 3/3 Demon token; SummonTask creates the fatigue-delta count of them.
            Add(90461, "ETC_070", card =>
            {
                Require(card.Name == "Crazed Conductor" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Cost == 4 && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_070", card);
                card.Power = new Power { PowerTask = new CustomTask(CrazedConductor) };
            });
            Add(90988, "ETC_070t", card =>
            {
                Require(card.Name == "Orchestral Imp" && card.Type == CardType.MINION && card.Cost == 3
                    && card.ATK == 3 && card.Health == 3 && (int)card.Set == 1809 && !card.Collectible
                    && card.IsRace(Race.DEMON), "ETC_070t", card);
            });

            // ETC_071 Rin, Orchestrator of Doom — 5-mana 3/6 Warlock Legendary with Taunt (printed):
            // Deathrattle: Both players draw 2 cards, discard 2 cards, and destroy the top 2 cards of their deck.
            // The controller's block runs draw/discard/destroy through DrawTask, RandomTask+DiscardTask and
            // MoveToGraveYard(TOPCARDFROMDECK, destroy); the opponent's block uses DrawOpTask x2, a random two-card
            // discard from the opponent's hand via DiscardBlock(opponent, ...) and MoveToGraveYard(OP_TOPDECK, destroy).
            Add(90463, "ETC_071", card =>
            {
                Require(card.Name == "Rin, Orchestrator of Doom" && card.Type == CardType.MINION && card.Class == CardClass.WARLOCK
                    && card.Cost == 5 && card.ATK == 3 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1, "ETC_071", card);
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.Create(
                        new DrawTask(2),
                        new RandomTask(2, EntityType.HAND),
                        new DiscardTask(EntityType.STACK),
                        new MoveToGraveYard(EntityType.TOPCARDFROMDECK, destroy: true),
                        new MoveToGraveYard(EntityType.TOPCARDFROMDECK, destroy: true),
                        new DrawOpTask(),
                        new DrawOpTask(),
                        new CustomTask(DiscardTwoOpponentCards),
                        new MoveToGraveYard(EntityType.OP_TOPDECK, destroy: true),
                        new MoveToGraveYard(EntityType.OP_TOPDECK, destroy: true))
                };
            });

            // ETC_082 Dirge of Despair — 6-mana Warlock Rare Shadow spell:
            // Deal $3 damage to a character. If it dies, summon a Demon from your deck. The damage uses the spell-damage
            // pipeline on any character target; when the target minion ends up dead, a random Demon-race minion is
            // pulled from the physical deck and summoned for the caster.
            Add(90993, "ETC_082", card =>
            {
                Require(card.Name == "Dirge of Despair" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Cost == 6 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 6,
                    "ETC_082", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(DirgeOfDespair) };
            });

            // ETC_083 Demonic Dynamics — 2-mana Warlock Rare Fel spell:
            // Discover 2 Demons. Finale: Give them +1/+2. Two consecutive Demon Discover offers (repeat: 2, STACK action)
            // deliver both picks to hand; the after task gives each still in hand the official ETC_083e +1/+2 when
            // RemainingMana is 0. The Discover filter is the Demon race value (15) on the printed CARDRACE tag.
            Add(90994, "ETC_083", card =>
            {
                Require(card.Name == "Demonic Dynamics" && card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK
                    && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 7
                    && card[(GameTag)2820] == 1, "ETC_083", card);
                card.Power = new Power
                {
                    PowerTask = new DiscoverTask(CardType.MINION, CardClass.INVALID,
                        (GameTag.CARDRACE, RelaSign.EQ, (int)Race.DEMON), ChoiceAction.STACK,
                        afterDiscoverTask: new CustomTask(FinishDemonicDynamics), repeat: 2)
                };
            });
            Add(90995, "ETC_083e", card =>
            {
                Require(card.Name == "Demonic Dynamics" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+2.", "ETC_083e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // ETC_088 Ghost Writer — 5-mana 4/4 Neutral Common:
            // Battlecry: Discover a spell. Finale: Discover another. The first generic spell Discover runs through the
            // normal choice; its after-task enqueues a second spell Discover on the task queue only when RemainingMana
            // is 0, so the second choice opens after the first Choice closes instead of being overwritten by it.
            Add(91080, "ETC_088", card =>
            {
                Require(card.Name == "Ghost Writer" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 5 && card.ATK == 4 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1 && card[(GameTag)2820] == 1, "ETC_088", card);
                card.Power = new Power
                {
                    PowerTask = new DiscoverTask(CardType.SPELL, afterDiscoverTask: new CustomTask(GhostWriterFinale))
                };
            });

            // ETC_089 Static Waveform — 3-mana 5/6 Neutral Rare Elemental (printed TRIGGER_VISUAL):
            // At the start of EACH turn, lose 1 Attack or Health (chosen randomly). TURN_START either turn; the task
            // flips a fair random bit (OnRandomHappened) and applies the printed ETC_089e (-1 Attack) or ETC_089e2
            // (-1 Health) enchantment to itself. A 0-Health result resolves through the death phase.
            Add(91175, "ETC_089", card =>
            {
                Require(card.Name == "Static Waveform" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 5 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.ELEMENTAL) && card[GameTag.TRIGGER_VISUAL] == 1, "ETC_089", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask(StaticWaveformTick)
                    }
                };
            });
            Add(91176, "ETC_089e", card =>
            {
                Require(card.Name == "FFFTTTTTT" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "-1 Attack.", "ETC_089e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(-1)) };
            });
            Add(95220, "ETC_089e2", card =>
            {
                Require(card.Name == "KSSSHHH" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "-1 Health.", "ETC_089e2", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(-1)) };
            });

            // ETC_330 Starlight Groove — 3-mana Paladin Legendary Holy spell:
            // Give your hero Divine Shield. For the rest of the game, playing a Holy spell refreshes it. The Battlecry
            // gives the hero Divine Shield and attaches the printed ETC_330e1 "Feeling the Groove" player-bound
            // enchantment whose AFTER_CAST trigger (friendly Holy spell, school 5) re-applies Divine Shield to the hero.
            Add(90945, "ETC_330", card =>
            {
                Require(card.Name == "Starlight Groove" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 5,
                    "ETC_330", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.DivineShield(EntityType.HERO),
                        new AddEnchantmentTask("ETC_330e1", EntityType.CONTROLLER))
                };
            });
            Add(94755, "ETC_330e1", card =>
            {
                Require(card.Name == "Feeling the Groove" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Gain <b>Divine Shield</b> after you cast a Holy spell.",
                    "ETC_330e1", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Spell spell && spell.Card[GameTag.SPELL_SCHOOL] == 5),
                        SingleTask = ComplexTask.DivineShield(EntityType.HERO)
                    }
                };
            });

            // ETC_399 Halveria Darkraven — 4-mana 4/3 Demon Hunter Legendary with Rush (printed):
            // After a friendly Rush minion attacks, give your minions +1 Attack. AFTER_ATTACK's event source is the
            // attacker; TriggerSource.FRIENDLY plus the attacker being a Rush minion gates the trigger (non-Rush
            // minions and hero attacks do not fire it). ETC_399e "Sorrowchord" is the printed permanent +1 Attack
            // enchantment applied to every friendly minion through AddEnchantmentTask(MINIONS).
            Add(96999, "ETC_399", card =>
            {
                Require(card.Name == "Halveria Darkraven" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 4 && card.ATK == 4 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card[GameTag.TRIGGER_VISUAL] == 1, "ETC_399", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.IsRush),
                        SingleTask = new AddEnchantmentTask("ETC_399e", EntityType.MINIONS)
                    }
                };
            });
            Add(97001, "ETC_399e", card =>
            {
                Require(card.Name == "Sorrowchord" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1 Attack.", "ETC_399e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // ETC_427 Harmonic Metal — 3-mana Death Knight Common spell, Harmonic (swaps each turn):
            // Give 4 random minions in your hand +2/+2; ETC_427t Dissonant Metal gives 2 random minions +4/+4. The
            // shared Harmonic hand-cycle (ETC_379/ETC_717): TURN_END HAND trigger swaps forms at the end of each own
            // turn. Random picks are distinct hand minions chosen by a Fisher-Yates partial shuffle with OnRandomHappened
            // when more minions are eligible than the spell affects. ETC_427e / ETC_427e2 are the printed buffs.
            Add(91412, "ETC_427", card =>
            {
                Require(card.Name == "Harmonic Metal" && card.Type == CardType.SPELL && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible, "ETC_427", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        BuffRandomHandMinions(g, c, (IPlayable)s, 4, "ETC_427e")),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_427")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_427t"), false);
                        })
                    }
                };
            });
            Add(91415, "ETC_427t", card =>
            {
                Require(card.Name == "Dissonant Metal" && card.Type == CardType.SPELL && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 3 && (int)card.Set == 1809 && !card.Collectible, "ETC_427t", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        BuffRandomHandMinions(g, c, (IPlayable)s, 2, "ETC_427e2")),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_427t")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_427"), false);
                        })
                    }
                };
            });
            Add(91413, "ETC_427e", card =>
            {
                Require(card.Name == "Harmonic Presence" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2/+2.", "ETC_427e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });
            Add(91416, "ETC_427e2", card =>
            {
                Require(card.Name == "Dissonant Presence" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+4/+4.", "ETC_427e2", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) };
            });

            // ETC_506 Harmonic Disco — 5-mana Paladin Rare Holy spell, Harmonic (swaps each turn):
            // Discover a 5-Cost minion. Summon it with +1/+1. ETC_506t Dissonant Disco discovers a 1-Cost minion and
            // summons it with +5/+5. The generic minion Discover uses ChoiceAction.SUMMON so the picked minion enters
            // play; the after task then applies the printed ETC_506e / ETC_506te buff to the summoned minion.
            Add(88580, "ETC_506", card =>
            {
                Require(card.Name == "Harmonic Disco" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Cost == 5 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 5,
                    "ETC_506", card);
                card.Power = new Power
                {
                    PowerTask = new DiscoverTask(CardType.MINION, CardClass.INVALID, (GameTag.COST, RelaSign.EQ, 5),
                        ChoiceAction.SUMMON, new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion m && m.Zone == c.BoardZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_506e"), (IPlayable)s, m);
                        })),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_506")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_506t"), false);
                        })
                    }
                };
            });
            Add(88555, "ETC_506t", card =>
            {
                Require(card.Name == "Dissonant Disco" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Cost == 5 && (int)card.Set == 1809 && !card.Collectible && card[GameTag.SPELL_SCHOOL] == 5,
                    "ETC_506t", card);
                card.Power = new Power
                {
                    PowerTask = new DiscoverTask(CardType.MINION, CardClass.INVALID, (GameTag.COST, RelaSign.EQ, 1),
                        ChoiceAction.SUMMON, new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion m && m.Zone == c.BoardZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_506te"), (IPlayable)s, m);
                        })),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_506t")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_506"), false);
                        })
                    }
                };
            });
            Add(88557, "ETC_506e", card =>
            {
                Require(card.Name == "Harmonic Groove" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_506e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });
            Add(88581, "ETC_506te", card =>
            {
                Require(card.Name == "Dissonant Groove" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+5/+5.", "ETC_506te", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(5)) };
            });

            // ETC_534 Holotechnician — 3-mana 3/4 Mage Epic:
            // After ANY minion takes exactly 1 damage, destroy it. A TAKE_DAMAGE listener on every minion (TriggerSource
            // ALL) whose CurrentEventData.EventNumber is exactly 1; the damaged minion (EventTarget) is destroyed if it
            // survived the 1 damage. Zero damage (Divine Shield), lethal damage (already dying) and 2+ damage do not
            // trigger the destruction.
            Add(90671, "ETC_534", card =>
            {
                Require(card.Name == "Holotechnician" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TRIGGER_VISUAL] == 1, "ETC_534", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.ALL,
                        Condition = new SelfCondition(p => p is Minion && p.Game.CurrentEventData?.EventNumber == 1),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is Minion victim && victim.Zone == victim.Controller.BoardZone
                                && !victim.IsDead && !victim.ToBeDestroyed)
                                new DestroyTask(EntityType.TARGET).Process(g, c, s, victim, stack);
                        })
                    }
                };
            });

            // ETC_840 Banjosaur — 10-mana 5/6 Hunter Rare Beast with Rush (printed):
            // Whenever this attacks, draw a Beast and gain its stats. AFTER_ATTACK on itself draws one Beast from the
            // physical deck (DrawFromDeck with the Beast race condition); each drawn Beast still in hand contributes its
            // current Attack and Health through the printed ETC_840e "Dino-star" script-tag Attack/Health enchantment.
            Add(92328, "ETC_840", card =>
            {
                Require(card.Name == "Banjosaur" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Cost == 10 && card.ATK == 5 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.BEAST) && card.Rush && card[GameTag.TRIGGER_VISUAL] == 1, "ETC_840", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(BanjosaurDrawAndGain)
                    }
                };
            });
            Add(94027, "ETC_840e", card =>
            {
                Require(card.Name == "Dino-star" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Increased stats.", "ETC_840e", card);
                card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddAttackHealthScriptTag };
            });

            // ETC_523 Death Metal Knight — 3-mana 3/4 Death Knight Rare with Taunt (printed):
            // Costs Health instead of Mana if your hero was healed this turn. Uses the engine's intrinsic
            // Card.HealthCostCondition (exactly like CORE_ETC_523 DeathMetalKnight): the shared history-ledger query
            // finds a friendly Heal health change with NewHealth > OldHealth in the current turn, and CostRules then
            // quotes the Health payment kind for the printed (3) Cost.
            Add(90484, "ETC_523", card =>
            {
                Require(card.Name == "Death Metal Knight" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TAUNT] == 1, "ETC_523", card);
                card.ConsumesHistory = true;
                card.HealthCostCondition = HealedThisTurn;
            });

            // JAM_010 Jukebox Totem — 2-mana 0/4 Paladin/Shaman Common Totem:
            // At the end of your turn, summon a 1/1 Silver Hand Recruit. The pinned token reference is CS2_101t, the
            // 1-cost 1/1 Silver Hand Recruit; TURN_END fires only at the end of its owner's turn.
            Add(95345, "JAM_010", card =>
            {
                Require(card.Name == "Jukebox Totem" && card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 0
                    && card.Health == 4 && (int)card.Set == 1809 && card.Collectible && card.IsRace(Race.TOTEM)
                    && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_010", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new SummonTask("CS2_101t") }
                };
            });

            // JAM_011 Horn of the Windlord — 6-mana 3/4 Paladin/Shaman Rare weapon with Windfury (printed):
            // Whenever your hero attacks a minion, set its stats to 3/3. AFTER_ATTACK on the hero with EventTarget a
            // Minion applies the printed JAM_011e "Jazzed" (3/3) enchantment to the defender; a hero target does not
            // trigger it. SetAttackHealth(3) also clears the defender's damage (Great Hall REV_983 precedent).
            Add(95350, "JAM_011", card =>
            {
                Require(card.Name == "Horn of the Windlord" && card.Type == CardType.WEAPON && card.Cost == 6
                    && card.ATK == 3 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.WINDFURY] == 1 && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_011", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is Minion defender && defender.Zone == defender.Controller.BoardZone
                                && !defender.IsDead)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("JAM_011e"), (IPlayable)s, defender);
                        })
                    }
                };
            });
            Add(96980, "JAM_011e", card =>
            {
                Require(card.Name == "Jazzed" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "3/3.", "JAM_011e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(3)) };
            });

            // JAM_014 Backstage Bouncer — 4-mana 4/5 Paladin/Shaman Rare with Taunt (printed):
            // Battlecry: Transform a friendly minion into a copy of this. TransformCopyTask.ProcessBoardState with the
            // chosen friendly minion as the transformed entity and this Bouncer as the copied card (MindrotSubjugator /
            // DrgNeutralCardsB shape) turns the friendly minion into a fresh 4/5 Taunt Backstage Bouncer.
            Add(94821, "JAM_014", card =>
            {
                Require(card.Name == "Backstage Bouncer" && card.Type == CardType.MINION && card.Cost == 4
                    && card.ATK == 4 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1 && card[GameTag.MULTIPLE_CLASSES] != 0,
                    "JAM_014", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion friendly && s is Minion self && friendly.Id != self.Id)
                            new TransformCopyTask().ProcessBoardState(g, c, friendly, self, preserveBoardState: true);
                    })
                };
            });

            // JAM_016 Abyssal Bassist — 7-mana 4/7 Demon Hunter/Warrior Common Demon with Taunt and Lifesteal (printed):
            // Costs (2) less for each weapon you've equipped this game. AdaptiveCostEffect(SUB) reads the controller's
            // live NumWeaponsPlayedThisGame counter (incremented by PlayCard for each weapon played/equipped).
            Add(94819, "JAM_016", card =>
            {
                Require(card.Name == "Abyssal Bassist" && card.Type == CardType.MINION && card.Cost == 7
                    && card.ATK == 4 && card.Health == 7 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TAUNT] == 1 && card.LifeSteal && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_016", card);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 2 * p.Controller.NumWeaponsPlayedThisGame)
                };
            });

            // JAM_019 Rhythmdancer Risa — 4-mana 3/5 Demon Hunter/Rogue Legendary with Rush (printed):
            // After your hero attacks, return this to your hand and set its Cost to (1). AFTER_ATTACK on the hero
            // returns the minion with ReturnHandTask(SOURCE) and then applies the printed JAM_019e "In the Rhythm"
            // SetCost(1) enchantment while it sits in its controller's hand.
            Add(94802, "JAM_019", card =>
            {
                Require(card.Name == "Rhythmdancer Risa" && card.Type == CardType.MINION && card.Cost == 4
                    && card.ATK == 3 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.MULTIPLE_CLASSES] != 0,
                    "JAM_019", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is not Minion risa || risa.Zone != c.BoardZone) return;
                            new ReturnHandTask(EntityType.SOURCE).Process(g, c, s, t, stack);
                            if (s.Zone == c.HandZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("JAM_019e"), (IPlayable)s, (IPlayable)s);
                        })
                    }
                };
            });
            Add(94807, "JAM_019e", card =>
            {
                Require(card.Name == "In the Rhythm" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Costs (1).", "JAM_019e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) };
            });

            // JAM_028 Blood Treant — 5-mana 2/2 Druid/Warlock Common:
            // Costs Health instead of Mana. The intrinsic HealthCostCondition always returns true, so CostRules quotes
            // the printed (5) Cost as a Health payment for any controller that can pay it.
            Add(94798, "JAM_028", card =>
            {
                Require(card.Name == "Blood Treant" && card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 2
                    && card.Health == 2 && (int)card.Set == 1809 && card.Collectible && card[GameTag.MULTIPLE_CLASSES] != 0,
                    "JAM_028", card);
                card.HealthCostCondition = _ => true;
            });

            // ETC_110 Cover Artist — 4-mana 3/3 Neutral Epic:
            // Battlecry: Transform into a 3/3 copy of a minion. TransformCopyTask turns this minion into a copy of the
            // chosen target (any minion) in place, then the printed ETC_110e "Acoustic Cover" 3/3 (SetAttackHealth(3))
            // enchantment makes the copied body a clean 3/3. The target's card identity, text and keywords are copied.
            Add(92256, "ETC_110", card =>
            {
                Require(card.Name == "Cover Artist" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 4 && card.ATK == 3 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_110", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target || s is not Minion self) return;
                        new TransformCopyTask().Process(g, c, self, target, stack);
                        if (self.Zone == c.BoardZone && !self.IsDead)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_110e"), self, self);
                    })
                };
            });
            Add(92257, "ETC_110e", card =>
            {
                Require(card.Name == "Acoustic Cover" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "3/3.", "ETC_110e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(3)) };
            });

            // ============================================================ SEVENTH WAVE

            // ETC_028 Harmonica Soloist — 3-mana 4/2 Hunter Epic:
            // Battlecry: If you control no other minions, Discover and cast a Secret. Conditional(NoOtherMinions())
            // gates the printed Battlecry; DiscoverType.SECRET_CAST offers three Secrets of the controller's class and
            // its CAST choice action casts the chosen Secret (placing it in the SecretZone without paying its Cost).
            Add(87642, "ETC_028", card =>
            {
                Require(card.Name == "Harmonica Soloist" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Cost == 3 && card.ATK == 4 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_028", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(NoOtherMinions(), new DiscoverTask(DiscoverType.SECRET_CAST))
                };
            });

            // ETC_074 Mixtape — 1-mana Rogue Common Fire spell:
            // Discover a copy of a card your opponent played this game. The history ledger's Play facts for the opponent
            // are mapped to their installed card definitions (distinct by identity) and offered through EffectContext's
            // fixed-definition Discover; ChoiceAction.HAND creates a fresh copy in hand.
            Add(90583, "ETC_074", card =>
            {
                Require(card.Name == "Mixtape" && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE
                    && card.Cost == 1 && (int)card.Set == 1809 && card.Collectible, "ETC_074", card);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(Mixtape) };
            });

            // ETC_079 Bounce Around (ft. Garona) — 3-mana Rogue Legendary spell:
            // Return all friendly minions to your hand. They cost (1) this turn. ReturnHandTask(MINIONS) bounces every
            // friendly minion; the task records the hand ids before the bounce and applies the printed one-turn
            // ETC_079e "Bouncing Around" SetCost(1) enchantment to each minion that arrived in hand from the board.
            Add(90606, "ETC_079", card =>
            {
                Require(card.Name == "Bounce Around (ft. Garona)" && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible, "ETC_079", card);
                card.Power = new Power { PowerTask = new CustomTask(BounceAround) };
            });
            Add(90983, "ETC_079e", card =>
            {
                Require(card.Name == "Bouncing Around" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Costs (1) this turn.", "ETC_079e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) { IsOneTurnEffect = true } };
            });

            // ETC_104 Crowd Surfer — 1-mana 1/1 Neutral Epic Murloc:
            // Deathrattle: Give ANY other minion +1/+1 and this Deathrattle. The shared deathrattle task picks one
            // random living minion on either side other than the dying host and applies the printed ETC_104e
            // "Crowd Surfing" enchantment, whose own Power carries the +1/+1 stats and the same DeathrattleTask, so the
            // gift repeats when that minion later dies.
            Add(92243, "ETC_104", card =>
            {
                Require(card.Name == "Crowd Surfer" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.MURLOC) && card[GameTag.DEATHRATTLE] == 1, "ETC_104", card);
                card.Power = new Power { DeathrattleTask = new CustomTask(CrowdSurferDeathrattle) };
            });
            Add(92244, "ETC_104e", card =>
            {
                Require(card.Name == "Crowd Surfing" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible
                    && card.Text == "+1/+1. <b>Deathrattle:</b> Give ANY other minion +1/+1 and this <b>Deathrattle</b>.",
                    "ETC_104e", card);
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.AttackHealth_N(1)),
                    DeathrattleTask = new CustomTask(CrowdSurferDeathrattle)
                };
            });

            // ETC_205 Volume Up — 4-mana Mage Epic Arcane spell:
            // Draw 3 spells. Finale: Discover a copy of one. ComplexTask.DrawFromDeck(3, IsSpell) draws three spells
            // into a local stack; when RemainingMana is 0 the task offers the distinct drawn spells still in hand via
            // EffectContext.Discover(HAND), which adds a fresh copy of the chosen one.
            Add(97360, "ETC_205", card =>
            {
                Require(card.Name == "Volume Up" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Cost == 4 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 1
                    && card[(GameTag)2820] == 1, "ETC_205", card);
                card.Power = new Power { PowerTask = new CustomTask(VolumeUp) };
            });

            // ETC_312 Idol's Adoration — 1-mana 0/2 Priest Common weapon (printed TRIGGER_VISUAL + AURA):
            // Your hero power costs (0). After you use it, lose 1 Durability. The weapon's Power.Aura is activated by
            // PlayCard's weapon equip path (PlayCard.cs: weapon.Card.Power?.Aura?.Activate(weapon)), applying the
            // HEROPOWER SetCost(0) aura to the owner's hero powers while equipped; an INSPIRE trigger (own hero power
            // only by default) runs DamageWeaponTask(opponent:false) to remove one Durability from the equipped weapon.
            Add(90681, "ETC_312", card =>
            {
                Require(card.Name == "Idol's Adoration" && card.Type == CardType.WEAPON && card.Class == CardClass.PRIEST
                    && card.Cost == 1 && card.ATK == 0 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_312", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)),
                    Trigger = new Trigger(TriggerType.INSPIRE) { SingleTask = new DamageWeaponTask(false) }
                };
            });

            // ETC_320 Spotlight — 2-mana Paladin Epic Holy spell with Tradeable (printed):
            // Convert a friendly Divine Shield into a 5/5 Elemental (ETC_320t Living Spotlight). Target requirements are
            // target-to-play + minion + friendly, filtered by SourceTargetingPredicate to minions that currently have
            // Divine Shield; TargetingAvailabilityPredicate hides the card when no friendly Divine Shield is in play.
            // The task strips Divine Shield from the target (SetGameTagTask DIVINE_SHIELD 0 on TARGET) and summons the
            // printed 5/5 Elemental token, leaving the shielded minion itself alive and shieldless.
            Add(90694, "ETC_320", card =>
            {
                Require(card.Name == "Spotlight" && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN
                    && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 5
                    && card[GameTag.TRADEABLE] == 1, "ETC_320", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.TargetingAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable(m => m.HasDivineShield);
                // TargetingAvailabilityPredicate returning false makes the play untargeted rather than unplayable, so
                // PlayAvailabilityPredicate additionally forbids casting Spotlight when no friendly Divine Shield exists.
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable(m => m.HasDivineShield);
                card.SourceTargetingPredicate = (source, target) => target is Minion m
                    && m.Controller == source.Controller && m.HasDivineShield;
                card.Power = new Power { PowerTask = new CustomTask(Spotlight) };
            });
            Add(94029, "ETC_320t", card =>
            {
                Require(card.Name == "Living Spotlight" && card.Type == CardType.MINION && card.Cost == 5
                    && card.ATK == 5 && card.Health == 5 && (int)card.Set == 1809 && !card.Collectible
                    && card.IsRace(Race.ELEMENTAL), "ETC_320t", card);
            });

            // ETC_350 Party Animal — 2-mana 2/3 Neutral Common Beast:
            // Battlecry: Give +1/+1 to each minion of a different type in your hand (official zhCN: 每个不同类型的各一张
            // = one minion of each distinct minion type). Minions in hand are grouped by their printed race set; one
            // random minion from each non-empty type group receives the printed ETC_350e "Party Hard" +1/+1.
            Add(91874, "ETC_350", card =>
            {
                Require(card.Name == "Party Animal" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "ETC_350", card);
                card.Power = new Power { PowerTask = new CustomTask(PartyAnimal) };
            });
            Add(95147, "ETC_350e", card =>
            {
                Require(card.Name == "Party Hard" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_350e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ETC_413 Going Down Swinging — 4-mana Demon Hunter Legendary spell:
            // Give your hero +2 Attack and Immune this turn, then attack each enemy minion. The printed one-turn
            // ETC_413e (+2 Attack) and ETC_413e2 (Immune) enchantments are applied to the hero; the task snapshots the
            // opponent's living minions and performs one forced hero attack on each through Generic.AttackBlock with the
            // shared skipPrePhase/skipDeathPhase flags (PastColossalCombat.Force pattern), preserving CurrentEventData.
            Add(90615, "ETC_413", card =>
            {
                Require(card.Name == "Going Down Swinging" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 4 && (int)card.Set == 1809 && card.Collectible, "ETC_413", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("ETC_413e", EntityType.HERO),
                        new AddEnchantmentTask("ETC_413e2", EntityType.HERO),
                        new CustomTask(GoingDownSwinging))
                };
            });
            Add(90623, "ETC_413e", card =>
            {
                Require(card.Name == "Swinging" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+2 Attack this turn.", "ETC_413e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
            });
            Add(100924, "ETC_413e2", card =>
            {
                Require(card.Name == "Going Down" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "<b>Immune</b> this turn.", "ETC_413e2", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });

            // ETC_419 Mish-Mash Mosher — 8-mana 3/10 Neutral Rare Undead with Rush (printed):
            // After this attacks, gain +1 Attack and attack a random enemy minion. AFTER_ATTACK on itself applies the
            // printed ETC_419e "+1 Attack" permanent enchantment and then forces an attack on one random living enemy
            // minion via Generic.AttackBlock (skipPrePhase). Because the forced attack is itself an attack, the trigger
            // repeats after each forced attack (the card's intended chain) until no enemy minion remains or it dies.
            Add(90966, "ETC_419", card =>
            {
                Require(card.Name == "Mish-Mash Mosher" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 8 && card.ATK == 3 && card.Health == 10 && (int)card.Set == 1809 && card.Collectible
                    && card.Rush && card.IsRace(Race.UNDEAD) && card[GameTag.TRIGGER_VISUAL] == 1, "ETC_419", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(MishMashMosher)
                    }
                };
            });
            Add(92245, "ETC_419e", card =>
            {
                Require(card.Name == "Moshing" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1 Attack.", "ETC_419e", card);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // ETC_528 Lightshow — 3-mana Mage Rare Arcane spell:
            // Shoot @ beams at enemies that each deal $2 damage. Your future Lightshows shoot one more beam. The printed
            // script tag TAG_SCRIPT_DATA_NUM_1 (GameTag 2) is 2, the initial beam count; a per-controller hidden counter
            // ((GameTag)35912, private to this batch like RazorfenArmorGuardTag/LastRiffTag) increments on every cast so
            // later Lightshows fire 2 + prior casts beams. Each beam independently picks a random living enemy character
            // (enemy hero or enemy minion), notifies OnRandomHappened(true) when more than one candidate exists, and
            // runs DamageTask(2, TARGET, spellDmg:true) so spell damage adds to each $2 beam.
            Add(90534, "ETC_528", card =>
            {
                Require(card.Name == "Lightshow" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Cost == 3 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 1
                    && card[(GameTag)2] == 2, "ETC_528", card);
                card.Power = new Power { PowerTask = new CustomTask(Lightshow) };
            });

            // ETC_532 Rewind — 2-mana Mage Rare Arcane spell:
            // Discover a copy of another spell you've cast this game. The controller's SpellCast facts from the history
            // ledger (excluding Rewind itself) are mapped to their distinct installed spell definitions and offered via
            // EffectContext.Discover(HAND). No prior spell means no Discover is created.
            Add(90592, "ETC_532", card =>
            {
                Require(card.Name == "Rewind" && card.Type == CardType.SPELL && card.Class == CardClass.MAGE
                    && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 1,
                    "ETC_532", card);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(Rewind) };
            });

            // ETC_831 Thornmantle Musician — 1-mana 1/3 Hunter Common Quilboar:
            // Finale: The next Beast you summon gets +1/+1. When RemainingMana is 0 the Battlecry attaches the printed
            // ETC_831e "Thornmantle's Muse" player-bound enchantment. ETC_831e's AFTER_SUMMON trigger on friendly minions
            // whose race is Beast applies the printed ETC_831e1 +1/+1 to the summoned Beast (TARGET = event source) and
            // then removes itself via RemoveEnchantmentTask.Task, so only the next Beast is buffed (stacked copies each
            // fire once). The task chain is the CS3_029e player-bound pattern plus self-removal.
            Add(91494, "ETC_831", card =>
            {
                Require(card.Name == "Thornmantle Musician" && card.Type == CardType.MINION && card.Class == CardClass.HUNTER
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.QUILBOAR) && card[(GameTag)2820] == 1, "ETC_831", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.RemainingMana == 0)
                            new AddEnchantmentTask("ETC_831e", EntityType.CONTROLLER).Process(g, c, s, t, stack);
                    })
                };
            });
            Add(91501, "ETC_831e", card =>
            {
                Require(card.Name == "Thornmantle's Muse" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "The next Beast you summon gets +1/+1.", "ETC_831e", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.BEAST)),
                        SingleTask = ComplexTask.Create(
                            new AddEnchantmentTask("ETC_831e1", EntityType.TARGET),
                            RemoveEnchantmentTask.Task)
                    }
                };
            });
            Add(93891, "ETC_831e1", card =>
            {
                Require(card.Name == "Thornmantle's Muse" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "+1/+1.", "ETC_831e1", card);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ETC_838 Big Dreams — 5-mana Hunter Rare spell:
            // Summon the highest Cost Beast from your hand. It goes Dormant for 2 turns. The task selects the highest
            // printed-Cost (ties random) Beast-race minion in hand, removes it from hand and summons it through
            // SummonBlock, then calls the shared DormantRules.Make(minion, turns:2, conditionId:null, source) which is
            // the same turn-timer Dormant engine used by printed Dormant cards (TSC_007 etc.), waking after two of the
            // controller's turn starts.
            Add(92296, "ETC_838", card =>
            {
                Require(card.Name == "Big Dreams" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Cost == 5 && (int)card.Set == 1809 && card.Collectible, "ETC_838", card);
                card.Power = new Power { PowerTask = new CustomTask(BigDreams) };
            });

            // JAM_003 Hidden Meaning — 2-mana Hunter Rare Secret:
            // Secret: When your opponent ends their turn with no Mana, summon a random 3-Cost minion. TURN_END fires for
            // either player's turn (EitherTurn); the Condition evaluates against the trigger owner (the Secret, since
            // the end-turn sender is a Controller, not an IPlayable): Game.CurrentPlayer is still the ending player in
            // MainEnd, so it must be the owner's opponent and that opponent's RemainingMana must be 0. The SingleTask
            // wraps ComplexTask.SummonRandomMinion(GameTag.COST, 3) in ComplexTask.Secret(...) so the Secret is
            // revealed and moved to the graveyard when it resolves (Trigger.cs additionally wraps secret SingleTasks in
            // ComplexTask.SecretResolution for the reveal/graveyard bookkeeping).
            Add(96618, "JAM_003", card =>
            {
                Require(card.Name == "Hidden Meaning" && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER
                    && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SECRET] == 1,
                    "JAM_003", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller.Opponent
                            && p.Controller.Opponent.RemainingMana == 0),
                        SingleTask = ComplexTask.Secret(ComplexTask.SummonRandomMinion(GameTag.COST, 3))
                    }
                };
            });

            // JAM_026 Popular Pixie — 2-mana 2/3 Druid Common Choose One minion:
            // Choose One - Refresh your hero power; or Your next one costs (0). The printed option spells JAM_026a
            // "Soothing Melody" (refresh) and JAM_026b "Inspirational Lyrics" (attach JAM_026e) resolve through the
            // shared ChooseOne proof path. Soothing Melody resets the hero power's exhaustion and the per-turn
            // activation counter (DrinkBlood refresh pattern). Inspirational Lyrics adds the printed JAM_026e
            // "Glade's Guidance" player-bound enchantment: a HEROPOWER SetCost(0) aura with an INSPIRE trigger
            // (TriggerSource.FRIENDLY) that removes itself after the next hero power use — exactly the SCH_312e
            // "your next hero power costs (0)" pattern.
            Add(95395, "JAM_026", card =>
            {
                Require(card.Name == "Popular Pixie" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1, "JAM_026", card);
            });
            Add(95400, "JAM_026a", card =>
            {
                Require(card.Name == "Soothing Melody" && card.Type == CardType.SPELL && card.Cost == 2
                    && !card.Collectible && (int)card.Set == 1809
                    && card.Text == "[x]Refresh your Hero Power.", "JAM_026a", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        c.Hero.HeroPower.IsExhausted = false;
                        c.HeroPowerActivationsThisTurn = 0;
                    })
                };
            });
            Add(95403, "JAM_026b", card =>
            {
                Require(card.Name == "Inspirational Lyrics" && card.Type == CardType.SPELL && card.Cost == 2
                    && !card.Collectible && (int)card.Set == 1809
                    && card.Text == "Your next Hero Power costs (0).", "JAM_026b", card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("JAM_026e", EntityType.CONTROLLER) };
            });
            Add(95399, "JAM_026e", card =>
            {
                Require(card.Name == "Glade's Guidance" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Your next Hero Power costs (0).", "JAM_026e", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)),
                    Trigger = new Trigger(TriggerType.INSPIRE)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // JAM_031 Reverberations — 3-mana Mage/Warlock Rare Shadow spell:
            // Summon a copy of a minion. Each one dies after taking damage. SummonCopyTask(TARGET, addToStack:true)
            // summons the copy for the caster and returns it on a local stack, so both the original target and the new
            // copy receive the official "Reverberations" enchantment (JAM_031e: "Dies after taking damage.").
            // The enchantment's TAKE_DAMAGE trigger with TriggerSource.ENCHANTMENT_TARGET registers on the global damage
            // event and Trigger validation keeps only damage whose source is its target (same DALA_BOSS_58e Blast
            // Powder pattern); the task destroys the target if it survived (not IsDead / not ToBeDestroyed).
            Add(98417, "JAM_031", card =>
            {
                Require(card.Name == "Reverberations" && card.Type == CardType.SPELL && card.Cost == 3
                    && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 6
                    && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_031", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Reverberations) };
            });
            Add(98418, "JAM_031e", card =>
            {
                Require(card.Name == "Reverberations" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Dies after taking damage.", "JAM_031e", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                        EitherTurn = true,
                        SingleTask = new CustomTask(ReverberationDeath)
                    }
                };
            });

            // JAM_036 Magatha, Bane of Music — 5-mana 5/5 Neutral Legendary:
            // Battlecry: Draw 5 cards. Give any spells drawn to your opponent. The task draws one card at a time via
            // Generic.Draw(controller) (full draw pipeline: fatigue, overdraw, cast-on-draw hooks). A drawn Spell that
            // reached the controller's hand is moved out of that hand, its controller is switched to the opponent, and
            // it is added to the opponent's hand via Generic.AddHandPhase; non-spell draws stay in the controller's
            // hand. Cards that were burned on overdraw are already in the graveyard and not transferred.
            Add(94822, "JAM_036", card =>
            {
                Require(card.Name == "Magatha, Bane of Music" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 5 && card.ATK == 5 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "JAM_036", card);
                card.Power = new Power { PowerTask = new CustomTask(Magatha) };
            });

            // ============================================================ NINTH WAVE

            // ETC_409 The One-Amalgam Band — 7-mana 6/6 Neutral Legendary All-type minion:
            // Battlecry: Gain a random Bonus Effect for each minion of a different type you've played this game. The
            // count is the number of distinct printed minion races across the controller's Play facts (All/Invalid/Blank
            // are not a "different type", so the Amalgam itself contributes nothing). Bonus effects use the shared
            // BonusEffects engine pool (TTN_719 actor enchantments, the same GiveRandom API as Frontline Ironborn /
            // Dreambound Raptor / Story of Galvadon): each granted keyword is a random eligible member of the 8-effect
            // pool (Taunt, Windfury, Divine Shield, Poisonous, Elusive, Rush, Lifesteal, Reborn).
            Add(90543, "ETC_409", card =>
            {
                Require(card.Name == "The One-Amalgam Band" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 7 && card.ATK == 6 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.CARDRACE] == (int)Race.ALL && card[GameTag.BATTLECRY] == 1, "ETC_409", card);
                card.Power = new Power { PowerTask = new CustomTask(OneAmalgamBand) };
            });

            // ETC_411 SECURITY!! — 2-mana Demon Hunter Common spell with Outcast:
            // Summon two 1/1 Illidari with Rush. Outcast: Summon one more. The token is the printed BT_036t Illidari
            // Initiate (1-cost 1/1 Rush). OutcastRules.PlayedFromEdge(source) reads the engine's edge-play marker captured
            // by PlayCard when the spell is played from the left or right edge of the hand: two copies normally, three
            // when Outcast is active.
            Add(90612, "ETC_411", card =>
            {
                Require(card.Name == "SECURITY!!" && card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 2 && (int)card.Set == 1809 && card.Collectible && card[GameTag.OUTCAST] == 1,
                    "ETC_411", card);
                card.Power = new Power { PowerTask = new CustomTask(SecurityOutcast) };
            });

            // ETC_121 Rock Master Voone — 3-mana 4/3 Warrior Legendary:
            // Battlecry: Copy each minion of a different type in your hand (official zhCN: 复制你手牌中每个不同类型的随从牌
            // 各一张 = copy one minion of each different type). Hand minions are grouped by their printed race set; one
            // random member of each non-empty group is copied into hand with Generic.Copy(..., Zone.HAND) (the same
            // hand-copy primitive as Power Chord: Synchronize), preserving any hand enchantments.
            Add(94248, "ETC_121", card =>
            {
                Require(card.Name == "Rock Master Voone" && card.Type == CardType.MINION && card.Class == CardClass.WARRIOR
                    && card.Cost == 3 && card.ATK == 4 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_121", card);
                card.Power = new Power { PowerTask = new CustomTask(RockMasterVoone) };
            });

            // ETC_425 Pozzik, Audio Engineer — 4-mana 5/4 Neutral Legendary:
            // Battlecry: Add two 3/3 Bots to your opponent's hand. Deathrattle: Summon them for yourself. The printed
            // ETC_425t Audio Bot is the 3-cost 3/3 Mech token; the Battlecry creates two Audio Bot entities in the
            // opponent's hand through Entity.FromCard + Generic.AddHandPhase, and the Deathrattle uses SummonTask to
            // summon two Audio Bots for Pozzik's controller.
            Add(91252, "ETC_425", card =>
            {
                Require(card.Name == "Pozzik, Audio Engineer" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 4 && card.ATK == 5 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1, "ETC_425", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask(PozzikBattlecry),
                    DeathrattleTask = new SummonTask("ETC_425t", 2)
                };
            });
            Add(92238, "ETC_425t", card =>
            {
                Require(card.Name == "Audio Bot" && card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 3
                    && card.Health == 3 && (int)card.Set == 1809 && !card.Collectible && card.IsRace(Race.MECHANICAL),
                    "ETC_425t", card);
            });

            // ETC_542 Festival Security — 3-mana 2/5 Neutral Rare minion with Taunt (printed):
            // Finale: Force all enemy minions to attack this. When RemainingMana is 0 the task snapshots the opponent's
            // living minions and forces each still-alive one to attack Festival Security through Generic.AttackBlock with
            // skipPrePhase=true / skipDeathPhase=false (the shared forced-attack path; CurrentEventData is preserved
            // around each attack, as in PastColossalCombat.Force). Attacking minions that die to the 2-Attack retaliation
            // are removed; if Festival Security dies the remaining attackers are skipped. Without Finale the card is
            // simply a 2/5 Taunt.
            Add(92240, "ETC_542", card =>
            {
                Require(card.Name == "Festival Security" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 2 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.TAUNT] == 1 && card[(GameTag)2820] == 1, "ETC_542", card);
                card.Power = new Power { PowerTask = new CustomTask(FestivalSecurity) };
            });

            // ETC_078 MC Blingtron — 5-mana 5/5 Rogue Legendary Mech:
            // Battlecry: Both players equip 1/2 Microphones. Your opponent's increases all damage they take by 1! The two
            // printed tokens are ETC_078t2 Golden Microphone (controller) and ETC_078t Broken Microphone (opponent),
            // equipped with WeaponTask(cardId, opponent:true). Broken Microphone carries the shared CombatRules internal
            // tag HeroExtraDamage (internal 31376, snapshot-excluded) read by CombatRules.CapHeroDamage: while that weapon is equipped and
            // unsilenced, every hit on its hero is increased by its flat value (1). The ExtraDamage tag is added beside
            // the existing weapon tags Double/Halve/ReplaceHeroDamage in the same hero-damage capping path.
            Add(90603, "ETC_078", card =>
            {
                Require(card.Name == "MC Blingtron" && card.Type == CardType.MINION && card.Class == CardClass.ROGUE
                    && card.Cost == 5 && card.ATK == 5 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "ETC_078", card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new WeaponTask("ETC_078t2"),
                        new WeaponTask("ETC_078t", opponent: true))
                };
            });
            Add(94858, "ETC_078t", card =>
            {
                Require(card.Name == "Broken Microphone" && card.Type == CardType.WEAPON && card.Class == CardClass.ROGUE
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 2 && (int)card.Set == 1809 && !card.Collectible
                    && card.Text == "Your hero takes 1 additional damage from all sources.", "ETC_078t", card);
                card.Tags[CombatRules.HeroExtraDamage] = 1;
            });
            Add(96957, "ETC_078t2", card =>
            {
                Require(card.Name == "Golden Microphone" && card.Type == CardType.WEAPON && card.Class == CardClass.ROGUE
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 2 && (int)card.Set == 1809 && !card.Collectible,
                    "ETC_078t2", card);
            });

            // ETC_317 Disco Maul — 3-mana 3/2 Paladin Common weapon (printed TRIGGER_VISUAL, script tag 2:1 = base @ 1):
            // Deathrattle: Give a random friendly minion +@/+@. (Play minions while equipped to improve!) An
            // AFTER_PLAY_CARD friendly-minion trigger on the equipped weapon increments its private improvement counter
            // ((GameTag)35913, per-entity so each copy tracks its own plays); the Deathrattle reads 1 + counter and applies
            // the printed ETC_317e "Power of Disco" script-tag Attack/Health enchantment to a random living friendly minion.
            Add(90688, "ETC_317", card =>
            {
                Require(card.Name == "Disco Maul" && card.Type == CardType.WEAPON && card.Class == CardClass.PALADIN
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_317", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION),
                        SingleTask = new CustomTask(IncrementImprovement)
                    },
                    DeathrattleTask = new CustomTask(DiscoMaulDeathrattle)
                };
            });
            Add(97303, "ETC_317e", card =>
            {
                Require(card.Name == "Power of Disco" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible && card.Text == "Increased stats.", "ETC_317e", card);
                card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddAttackHealthScriptTag };
            });

            // ETC_388 Timber Tambourine — 4-mana 2/3 Druid Rare weapon (script tag 2:1 = base @ 1):
            // Deathrattle: Summon @ 5/5 Ancients. (Play cards that cost (5) or more while equipped to improve!) An
            // AFTER_PLAY_CARD friendly trigger whose Condition is the played card's Cost >= 5 increments the weapon's
            // improvement counter; the Deathrattle summons 1 + counter copies of the printed ETC_387bt Ancient (5-cost
            // 5/5 token) via SummonTask.
            Add(94381, "ETC_388", card =>
            {
                Require(card.Name == "Timber Tambourine" && card.Type == CardType.WEAPON && card.Class == CardClass.DRUID
                    && card.Cost == 4 && card.ATK == 2 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_388", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Cost >= 5),
                        SingleTask = new CustomTask(IncrementImprovement)
                    },
                    DeathrattleTask = new CustomTask(TimberTambourineDeathrattle)
                };
            });
            Add(97612, "ETC_387bt", card =>
            {
                Require(card.Name == "Ancient" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 5 && card.ATK == 5 && card.Health == 5 && (int)card.Set == 1809 && !card.Collectible,
                    "ETC_387bt", card);
            });

            // ETC_405 Glaivetar — 4-mana 4/2 Demon Hunter Rare weapon (script tag 2:1 = base @ 1):
            // Deathrattle: Draw @ cards. (Play Outcast cards while equipped to improve!) An AFTER_PLAY_CARD friendly
            // trigger whose Condition checks the played card's printed Outcast keyword (GameTag.OUTCAST = 1333) increments
            // the weapon's improvement counter; the Deathrattle draws 1 + counter cards through DrawTask.
            Add(90532, "ETC_405", card =>
            {
                Require(card.Name == "Glaivetar" && card.Type == CardType.WEAPON && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 4 && card.ATK == 4 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_405", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card[GameTag.OUTCAST] == 1),
                        SingleTask = new CustomTask(IncrementImprovement)
                    },
                    DeathrattleTask = new CustomTask(GlaivetarDeathrattle)
                };
            });

            // ETC_518 Record Scratcher — 3-mana 3/2 Rogue Rare weapon (script tag 2:1 = base @ 1):
            // Deathrattle: Refresh @ Mana Crystals. (Play Combo cards while equipped to improve!) An AFTER_PLAY_CARD
            // friendly trigger whose Condition checks the played card's printed Combo keyword (Card.Combo) increments the
            // weapon's improvement counter; the Deathrattle refreshes 1 + counter Mana Crystals through the shared
            // EffectContext.RefreshMana path (reduces UsedMana by the amount, clamped at zero).
            Add(90356, "ETC_518", card =>
            {
                Require(card.Name == "Record Scratcher" && card.Type == CardType.WEAPON && card.Class == CardClass.ROGUE
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_518", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Combo),
                        SingleTask = new CustomTask(IncrementImprovement)
                    },
                    DeathrattleTask = new CustomTask(RecordScratcherDeathrattle)
                };
            });

            // ETC_832 Jungle Jammer — 4-mana 4/2 Hunter Rare weapon (script tag 2:1 = base @ 1):
            // Deathrattle: Summon a random @-Cost Beast. (Cast spells while equipped to improve!) An AFTER_CAST friendly
            // trigger (TriggerSource.FRIENDLY, the ETC_330e1 pattern) increments the weapon's improvement counter; the
            // Deathrattle picks a random Beast from the match's Summon card pool whose Cost is 1 + counter (excluding the
            // weapon source via pool.WithoutSource, with OnRandomHappened when more than one candidate exists) and summons
            // it for the controller through Entity.FromCard + Generic.SummonBlock.
            Add(91495, "ETC_832", card =>
            {
                Require(card.Name == "Jungle Jammer" && card.Type == CardType.WEAPON && card.Class == CardClass.HUNTER
                    && card.Cost == 4 && card.ATK == 4 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_832", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(IncrementImprovement)
                    },
                    DeathrattleTask = new CustomTask(JungleJammerDeathrattle)
                };
            });

            // ETC_367 Melomania — Shaman Shaman-only Epic spell (printed cost omitted = 0 in the catalog):
            // Each time you play a minion this turn, add a random Shaman spell to your hand. The spell attaches the printed
            // ETC_367e "Melomania" player-bound enchantment (its card data carries TAG_ONE_TURN_EFFECT 338, so
            // Enchantment.GetInstance marks it one-turn and Game.MainCleanup removes the actor at end of turn). Its
            // AFTER_PLAY_MINION trigger restricted to friendly minions (TriggerSource.FRIENDLY) picks a random Shaman-class
            // spell from the Hand generation pool (Cards.RandomPool, PoolDestination.Hand) and adds a fresh copy to hand via
            // the batch's AddRandomSpell helper (the same helper as ETC_540 Pyrotechnician's random Fire spell).
            Add(92276, "ETC_367", card =>
            {
                Require(card.Name == "Melomania" && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN
                    && card.Cost == 0 && (int)card.Set == 1809 && card.Collectible, "ETC_367", card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("ETC_367e", EntityType.CONTROLLER) };
            });
            Add(94806, "ETC_367e", card =>
            {
                Require(card.Name == "Melomania" && card.Type == CardType.ENCHANTMENT && (int)card.Set == 1809
                    && !card.Collectible
                    && card.Text == "This turn, when you play a minion add a random Shaman spell to your hand.",
                    "ETC_367e", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(AddRandomShamanSpell)
                    }
                };
            });

            // ETC_541 Tony, King of Piracy — 7-mana 4/6 Neutral Legendary Pirate:
            // Battlecry: Replace your deck with a copy of your opponent's. Finale: Draw a card. The task snapshots the
            // opponent's deck, removes every card currently in the controller's deck, and adds a fresh copy of each
            // opponent card via DeckZone.AddGenerated(opponentCard.Card, source, shuffle:true) (a full copy of the
            // opponent's deck contents, shuffled into the controller's deck). When RemainingMana is 0 the Finale then
            // draws one card from the new deck through DrawTask.
            Add(92237, "ETC_541", card =>
            {
                Require(card.Name == "Tony, King of Piracy" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 7 && card.ATK == 4 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "ETC_541", card);
                card.Power = new Power { PowerTask = new CustomTask(TonyKingOfPiracy) };
            });

            // ============================================================ ELEVENTH WAVE

            // ETC_314 Harmonic Pop — 6-mana Priest Rare Holy spell, Harmonic (swaps each turn):
            // Deal $3 damage to all minions. Summon a 6/6 Popstar. ETC_314t Dissonant Pop deals $6 to all minions and
            // summons a 3/3 Popstar. Both forms share HarmonicPop: DamageTask(amount, ALLMINIONS, spellDmg:true) uses the
            // spell-damage pipeline on every minion on both sides, then the printed Popstar token (ETC_314t2,
            // base 1/1) is summoned through Entity.FromCard + EntityData ATK/HEALTH overrides with AttackDamage/BaseHealth
            // set to the required 6/6 or 3/3 (the same custom-stat token pattern as CorpseBride / WildDeathKnightCards).
            // The TURN_END HAND trigger swaps forms at the end of each own turn (ETC_379/ETC_427/ETC_506 pattern).
            Add(90683, "ETC_314", card =>
            {
                Require(card.Name == "Harmonic Pop" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card.Cost == 6 && (int)card.Set == 1809 && card.Collectible && card[GameTag.SPELL_SCHOOL] == 5,
                    "ETC_314", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask(HarmonicPop),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_314")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_314t"), false);
                        })
                    }
                };
            });
            Add(97461, "ETC_314t", card =>
            {
                Require(card.Name == "Dissonant Pop" && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card.Cost == 6 && (int)card.Set == 1809 && !card.Collectible && card[GameTag.SPELL_SCHOOL] == 5,
                    "ETC_314t", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask(HarmonicPop),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && s.Card.Id == "ETC_314t")
                                Generic.ChangeEntityBlock(c, (IPlayable)s, Cards.FromId("ETC_314"), false);
                        })
                    }
                };
            });
            Add(97459, "ETC_314t2", card =>
            {
                Require(card.Name == "Popstar" && card.Type == CardType.MINION && card.Cost == 1 && card.ATK == 1
                    && card.Health == 1 && (int)card.Set == 1809 && !card.Collectible, "ETC_314t2", card);
            });

            // ETC_522 Screaming Banshee — 5-mana 3/6 Death Knight Epic Undead with Lifesteal (printed TRIGGER_VISUAL):
            // After your hero gains Health, summon a Soul with that much Attack and Health. A TriggerType.HEAL listener
            // with TriggerSource.HERO receives the healed character as its event sender (the Hero) and the amount healed as
            // CurrentEventData.EventNumber (HealingRules sets EventMetaData(source, target, heal)); Condition requires
            // EventNumber > 0 so zero-health "heals" at full Health do not trigger. The task summons the printed ETC_522t
            // Die-Hard Fan (base 1/1 Undead) with custom Attack/Health equal to the healed amount via the shared
            // SummonCustomStatMinion helper (Entity.FromCard EntityData ATK/HEALTH + AttackDamage/BaseHealth setters).
            Add(90481, "ETC_522", card =>
            {
                Require(card.Name == "Screaming Banshee" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 5 && card.ATK == 3 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card.LifeSteal && card.IsRace(Race.UNDEAD), "ETC_522", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.HEAL)
                    {
                        TriggerSource = TriggerSource.HERO,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventNumber > 0),
                        SingleTask = new CustomTask(ScreamingBansheeHeal)
                    }
                };
            });
            Add(90483, "ETC_522t", card =>
            {
                Require(card.Name == "Die-Hard Fan" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && (int)card.Set == 1809 && !card.Collectible
                    && card.IsRace(Race.UNDEAD), "ETC_522t", card);
            });

            // ETC_521 Cosmic Keyboard — 2-mana 0/3 Mage Rare weapon (printed TRIGGER_VISUAL):
            // After you cast a spell, summon an Elemental with stats equal to its Cost. Lose 1 Durability. An AFTER_CAST
            // friendly trigger on the equipped weapon reads the cast spell (CurrentEventData.EventSource / task target),
            // summons the printed Cosmic Creation token (ETC_521t, base 1/1 Elemental) with custom Attack and
            // Health equal to the spell's Cost, then runs DamageWeaponTask(false) to remove one Durability from the
            // equipped weapon (same task as ETC_312). The weapon breaks when its 3rd spell is cast.
            Add(90368, "ETC_521", card =>
            {
                Require(card.Name == "Cosmic Keyboard" && card.Type == CardType.WEAPON && card.Class == CardClass.MAGE
                    && card.Cost == 2 && card.ATK == 0 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_521", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(CosmicKeyboardCast)
                    }
                };
            });
            Add(90542, "ETC_521t", card =>
            {
                Require(card.Name == "Cosmic Creation" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && (int)card.Set == 1809 && !card.Collectible
                    && card.IsRace(Race.ELEMENTAL), "ETC_521t", card);
            });

            // ETC_386 Zok Fogsnout — 6-mana 6/6 Druid Legendary Quilboar (printed script tags 2:1 and 3:1 = base 1/1):
            // Battlecry: Summon two {0}/{1} Quilboar with Taunt. (Improved by your hero Attack & Armor gained this turn!)
            // {0} Attack = 1 + hero Attack gained this turn: hero attack is temporary and resets each turn, so the current
            // Hero.AttackWithoutWeapon (internal, excludes Weapon Attack) is the Attack gained this turn. {1} Health =
            // 1 + Armor gained this turn from the shared history ledger: HistoryFacts.Query.ArmorGainedAmount(controller,
            // ThisTurn) sums ArmorGainedFact events for the controller. Two printed ETC_386t Fogsnout Fan tokens (base 1/1
            // Taunt Quilboar) are summoned with those computed custom stats through SummonCustomStatMinion.
            Add(94250, "ETC_386", card =>
            {
                Require(card.Name == "Zok Fogsnout" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 6 && card.ATK == 6 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.QUILBOAR) && card[GameTag.BATTLECRY] == 1 && card[(GameTag)2] == 1 && card[(GameTag)3] == 1,
                    "ETC_386", card);
                card.Power = new Power { PowerTask = new CustomTask(ZokFogsnoutBattlecry) };
            });
            Add(97100, "ETC_386t", card =>
            {
                Require(card.Name == "Fogsnout Fan" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && (int)card.Set == 1809 && !card.Collectible
                    && card.IsRace(Race.QUILBOAR) && card[GameTag.TAUNT] == 1, "ETC_386t", card);
            });

            // ETC_424 Death Growl — 1-mana Death Knight Rare Shadow spell:
            // Choose a minion. Spread its Deathrattle to adjacent minions. The task checks the chosen Minion has a printed
            // Deathrattle task on its Card.Power, snapshots its two adjacent minions via the shared GetAdjacentMinions()
            // helper, and attaches the printed ETC_424e "Wall of Death" enchantment ("Copied Deathrattle from {0}.") to each
            // with Generic.AddEnchantmentBlock(..., entityId: target.Id) so the enchantment's CapturedCard is the chosen
            // card. ETC_424e's DeathrattleTask is the engine's ActivateCapturedDeathrattleTask.Task: when an adjacent
            // minion dies, the minion-deathrattle loop enqueues it with target = the enchantment (Enchantment.cs), which
            // runs the captured card's DeathrattleTask for the dying minion's controller (same mechanism as LOE_019
            // Unearthed Raptor). The original minion keeps its own Deathrattle.
            Add(91251, "ETC_424", card =>
            {
                Require(card.Name == "Death Growl" && card.Type == CardType.SPELL && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 1 && (int)card.Set == 1809 && card.Collectible, "ETC_424", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(DeathGrowl) };
            });
            Add(102959, "ETC_424e", card =>
            {
                Require(card.Name == "Wall of Death" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DEATHKNIGHT
                    && (int)card.Set == 1809 && !card.Collectible
                    && card.Text == "Copied <b>Deathrattle</b> from {0}.", "ETC_424e", card);
                card.Power = new Power { DeathrattleTask = ActivateCapturedDeathrattleTask.Task };
            });

            // ETC_400 Instrument Smasher — 4-mana 3/6 Demon Hunter Epic (printed TRIGGER_VISUAL):
            // Whenever your weapon is destroyed, equip a random Demon Hunter weapon. Hero.RemoveWeapon raises
            // TriggerManager.OnDeathTrigger(Weapon) for the destroyed/removed weapon before clearing it, so a DEATH trigger
            // on Instrument Smasher with TriggerSource.FRIENDLY and Condition "event source is a Weapon" fires once per
            // weapon destruction. The task filters the controller's Hand random pool to collectible Demon Hunter weapons,
            // picks one uniformly (OnRandomHappened when >1) and equips it with WeaponTask(card.Id), the same engine equip
            // path as ETC_078 / printed weapon cards.
            Add(90441, "ETC_400", card =>
            {
                Require(card.Name == "Instrument Smasher" && card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER
                    && card.Cost == 4 && card.ATK == 3 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_400", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Weapon),
                        SingleTask = new CustomTask(InstrumentSmasherWeaponDeath)
                    }
                };
            });

            // ETC_359 Flowrider — 1-mana 2/1 Shaman Common Naga with Battlecry (printed DISCOVER):
            // If you're Overloaded, Discover a spell from your deck. Overloaded is the engine's live Overload state:
            // Controller.OverloadLocked > 0 || Controller.OverloadOwed > 0 (OverloadBlock accumulates OverloadOwed
            // during the cast turn and Game.MainStart locks it as OverloadLocked for the next turn). The task collects the
            // distinct spell definitions in the controller's physical deck and offers up to three through
            // EffectContext.Discover(HAND), which adds a copy of the chosen spell to hand without touching the deck.
            Add(92228, "ETC_359", card =>
            {
                Require(card.Name == "Flowrider" && card.Type == CardType.MINION && card.Class == CardClass.SHAMAN
                    && card.Cost == 1 && card.ATK == 2 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "ETC_359", card);
                card.Power = new Power { PowerTask = new CustomTask(FlowriderBattlecry) };
            });

            // ETC_422 Metrognome — 3-mana 2/4 Neutral Rare Mech (printed script tags 2:1 and 3:2 = {0}=1, {1}=2):
            // After you play a {0}-Cost card, draw a {1}-Cost card. (Then increase!) Each Metrognome stores its current
            // required play Cost in its own private tag (GameTag)35914, starting at 1; the draw Cost is always current+1
            // (1->2, then 2->3, 3->4, ...). An AFTER_PLAY_CARD friendly trigger checks the played card's Cost
            // (CurrentEventData.EventSource) against that value; on a match it draws one card of Cost current+1 from the
            // deck through ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(...)) and increments the stored value. Cards of
            // other Costs are ignored and do not advance the ladder.
            Add(91215, "ETC_422", card =>
            {
                Require(card.Name == "Metrognome" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 2 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.MECHANICAL) && card[(GameTag)2] == 1 && card[(GameTag)3] == 2, "ETC_422", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(MetrognomeAfterPlay)
                    }
                };
            });

            // ETC_533 Mosh Pit — 2-mana 2-Durability Death Knight Common Location with printed CORPSE_SPENDER (tag 4058):
            // Spend 3 Corpses to give a friendly minion Reborn. LocationActivation targets a Minion; its TargetCondition
            // gates activation on the corpse subsystem being enabled, CorpseRules.Available(controller) >= 3 and the target
            // being a friendly minion (LocationRules.CanActivate calls TargetCondition for every candidate, so the
            // location simply has no ActivateLocationTask with fewer than 3 Corpses). The task re-checks and spends 3
            // Corpses through CorpseRules.TrySpend(controller, 3, source), then grants Reborn by attaching the printed
            // Reborn bonus actor TTN_719e6 (Enchant REBORN SET 1) and resetting HAS_BEEN_REBORN to 0, which is exactly the
            // state Game.DeathProcessing checks (`minion[REBORN] == 1 && minion[HAS_BEEN_REBORN] == 0`). LocationRules
            // handles Durability loss and the next-turn cooldown automatically after the task returns.
            Add(90648, "ETC_533", card =>
            {
                Require(card.Name == "Mosh Pit" && card.Type == CardType.LOCATION && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 2 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)4058] == 1, "ETC_533", card);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.Minion,
                        TargetCondition = (controller, target) => controller.Game.EnableCorpses
                            && CorpseRules.Available(controller) >= 3 && target is Minion m && m.Controller == controller,
                        Task = new CustomTask(MoshPitActivate)
                    }
                };
            });

            // ============================================================ THIRTEENTH WAVE

            // ETC_099 Concert Promo-Drake — 8-mana 8/8 Neutral Common Dragon with Tradeable and Finale (printed 1720/2820):
            // Finale: Destroy an enemy minion. The target is only required when Finale is active: Controller.GetPlayCardTasks
            // evaluates TargetingAvailabilityPredicate(c, printedCard) while building hand options; returning true makes
            // the normal REQ_TARGET_TO_PLAY + REQ_ENEMY_TARGET + REQ_MINION_TARGET target selection run (and the card is
            // unplayable if no enemy minion exists), returning false makes GetTargets return null so the card is played
            // untargeted as a vanilla 8/8. The predicate compares the pre-payment RemainingMana with the printed Cost:
            // Finale means the payment leaves exactly zero. The PowerTask destroys the targeted enemy minion only when
            // RemainingMana is 0 after payment.
            Add(91659, "ETC_099", card =>
            {
                Require(card.Name == "Concert Promo-Drake" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 8 && card.ATK == 8 && card.Health == 8 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.DRAGON) && card[GameTag.TRADEABLE] == 1 && card[(GameTag)2820] == 1, "ETC_099", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.TargetingAvailabilityPredicate = (c, definition) => c.RemainingMana == definition.Cost;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.RemainingMana == 0 && t is Minion enemy && enemy.Controller == c.Opponent
                            && enemy.Zone == c.Opponent.BoardZone && !enemy.IsDead)
                            new DestroyTask(EntityType.TARGET).Process(g, c, s, enemy, stack);
                    })
                };
            });

            // ETC_209 Hardcore Cultist — 3-mana 2/1 Death Knight Common Undead:
            // Battlecry: Deal 2 damage. Finale: To all enemies. Here the target is required only when Finale is NOT
            // active: TargetingAvailabilityPredicate returns RemainingMana > printed Cost (play would leave mana), so
            // normal REQ_TARGET_TO_PLAY selection applies to any character (hero or minion, either side). When
            // RemainingMana == Cost the predicate returns false, GetTargets returns null and the card is played
            // untargeted; the PowerTask then sees RemainingMana == 0 after paying and runs DamageTask(2, ENEMIES) against
            // the enemy hero and every living enemy minion. In non-Finale play the targeted character takes 2 damage only.
            Add(97528, "ETC_209", card =>
            {
                Require(card.Name == "Hardcore Cultist" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 3 && card.ATK == 2 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1 && card[(GameTag)2820] == 1, "ETC_209", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.TargetingAvailabilityPredicate = (c, definition) => c.RemainingMana > definition.Cost;
                card.Power = new Power { PowerTask = new CustomTask(HardcoreCultist) };
            });

            // JAM_020 Tough Crowd — 3-mana 2/1 Rogue/Demon Hunter Common Demon with Outcast (printed 476/1333):
            // Outcast: Return a minion to its owner's hand. Like the Finale cards above, target availability is dynamic:
            // TargetingAvailabilityPredicate returns true only when this card is currently at either end of the
            // controller's hand (OutcastRules.AtEdge), found by matching the hand playable's Card reference. At the edge
            // the normal REQ_TARGET_TO_PLAY + REQ_MINION_TARGET selection runs for any minion; otherwise the card is
            // played untargeted. The PowerTask returns the target to its owner's hand with ReturnToHandFromEffect only
            // when OutcastRules.PlayedFromEdge(source) is true (the engine's edge-play marker captured by PlayCard).
            Add(95374, "JAM_020", card =>
            {
                Require(card.Name == "Tough Crowd" && card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2
                    && card.Health == 1 && (int)card.Set == 1809 && card.Collectible && card[GameTag.OUTCAST] == 1
                    && card[GameTag.MULTIPLE_CLASSES] != 0 && card.IsRace(Race.DEMON), "JAM_020", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.TargetingAvailabilityPredicate = (c, definition) =>
                    c.HandZone.Any(p => p.Card == definition && OutcastRules.AtEdge(p));
                card.Power = new Power { PowerTask = new CustomTask(ToughCrowd) };
            });

            // ETC_428 Boneshredder — 5-mana 5/4 Death Knight Epic Undead with printed CORPSE_SPENDER (4058):
            // Battlecry: Spend 5 Corpses to trigger and gain the Deathrattle of a random friendly minion that died this
            // game. Candidates come from the history ledger's friendly deathrattle facts: Query.FriendlyDeathrattles(c)
            // (MinionDiedFact with DefinitionKnown & HadDeathrattle). If none exist nothing is spent. Otherwise
            // CorpseRules.TrySpend(c, 5, source) pays the cost (fails when corpses are disabled or fewer than 5 are
            // available); one candidate is chosen uniformly (OnRandomHappened when >1); its printed DeathrattleTask is
            // triggered immediately by enqueuing it for the controller with Boneshredder as source; and the printed
            // ETC_428e "Shredding" enchantment ("Copied Deathrattle from {0}.") is attached to Boneshredder with
            // capturedCard = the chosen definition. ETC_428e's DeathrattleTask is ActivateCapturedDeathrattleTask.Task, so
            // Boneshredder's own death later runs that copied Deathrattle again (same captured-card mechanism as ETC_424e).
            Add(91493, "ETC_428", card =>
            {
                Require(card.Name == "Boneshredder" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 5 && card.ATK == 5 && card.Health == 4 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1 && card[(GameTag)4058] == 1, "ETC_428", card);
                card.Power = new Power { PowerTask = new CustomTask(BoneshredderBattlecry) };
            });
            Add(91979, "ETC_428e", card =>
            {
                Require(card.Name == "Shredding" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DEATHKNIGHT
                    && (int)card.Set == 1809 && !card.Collectible
                    && card.Text == "Copied <b>Deathrattle</b> from {0}.", "ETC_428e", card);
                card.Power = new Power { DeathrattleTask = ActivateCapturedDeathrattleTask.Task };
            });

            // ETC_329 Kangor, Dancing King — 5-mana 3/3 Paladin Legendary with Lifesteal (printed LIFESTEAL + DEATHRATTLE):
            // Deathrattle: Swap this with a minion from your hand and give it Lifesteal. The task picks a random minion in
            // hand (uniform, OnRandomHappened when >1); if there is none the Deathrattle does nothing. The chosen minion
            // is moved from hand to the board with Generic.RemoveFromZone + Generic.SummonBlock for Kangor's controller;
            // the printed Lifesteal bonus actor TTN_719e7 (the same Lifesteal keyword actor used by BonusEffects) is
            // attached to the summoned minion; and a fresh ETC_329 card is added to the controller's hand by
            // Entity.FromCard + Generic.AddHandPhase, completing the swap (board Kangor <-> hand minion).
            Add(90944, "ETC_329", card =>
            {
                Require(card.Name == "Kangor, Dancing King" && card.Type == CardType.MINION && card.Class == CardClass.PALADIN
                    && card.Cost == 5 && card.ATK == 3 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card.LifeSteal && card[GameTag.DEATHRATTLE] == 1, "ETC_329", card);
                card.Power = new Power { DeathrattleTask = new CustomTask(KangorDeathrattle) };
            });

            // ============================================================ FIFTEENTH WAVE

            // ETC_382 Free Spirit — 1-mana 1/2 Druid Epic Beast (printed BATTLECRY + DEATHRATTLE):
            // Battlecry and Deathrattle: Your hero power gains 1 more Armor this game. Both tasks increment a private
            // controller tag (HeroPowerArmorBonusTag = 35915). The shared hero-power pipeline (BasicHeroPowerRules.
            // ActivateEffect -> ApplyDeclaredPowerBonuses) reads that tag on each hero-power activation and runs an extra
            // ArmorTask(bonus) for the controller; the tag is 0 in every other game, so other behavior is unchanged.
            Add(94218, "ETC_382", card =>
            {
                Require(card.Name == "Free Spirit" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1,
                    "ETC_382", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask(AddFreeSpiritBonus),
                    DeathrattleTask = new CustomTask(AddFreeSpiritBonus)
                };
            });

            // ETC_385 Groovy Cat — 2-mana 2/1 Druid Rare Beast (printed BATTLECRY + DEATHRATTLE):
            // Battlecry and Deathrattle: Your hero power gives your hero 1 more Attack this game. Both tasks increment a
            // private controller tag (HeroPowerAttackBonusTag = 35916); ApplyDeclaredPowerBonuses reads it on each
            // hero-power activation and attaches that many copies of the official CS2_017o "Claws" one-turn +1 Attack
            // enchantment (the exact Shapeshift buff, TAG_ONE_TURN_EFFECT so it expires at end of turn) to the hero.
            Add(94249, "ETC_385", card =>
            {
                Require(card.Name == "Groovy Cat" && card.Type == CardType.MINION && card.Class == CardClass.DRUID
                    && card.Cost == 2 && card.ATK == 2 && card.Health == 1 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1,
                    "ETC_385", card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask(AddGroovyCatBonus),
                    DeathrattleTask = new CustomTask(AddGroovyCatBonus)
                };
            });

            // ETC_084 Felstring Harp — 1-mana 0/3 Warlock Epic weapon (printed TRIGGER_VISUAL):
            // Whenever your hero would take damage on your turn, restore 2 Health instead. Lose 1 Durability. A
            // PREDAMAGE trigger on the equipped weapon with TriggerSource.HERO and FastExecution=true fires inside
            // Character.TakeDamage after the incoming amount is placed in CurrentEventData.EventNumber and before damage
            // is applied (the PreDamageEvent pattern used by Steelskin/Animated Armor). Condition requires it to be the
            // controller's turn and EventNumber > 0. The task sets EventNumber = 0 (Character.TakeDamage then aborts
            // with zero damage), heals the hero for 2 with HealTask(2, HERO) ("restore 2 Health instead") and removes one
            // Durability from the equipped weapon with DamageWeaponTask(false).
            Add(90996, "ETC_084", card =>
            {
                Require(card.Name == "Felstring Harp" && card.Type == CardType.WEAPON && card.Class == CardClass.WARLOCK
                    && card.Cost == 1 && card.ATK == 0 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible,
                    "ETC_084", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PREDAMAGE)
                    {
                        TriggerSource = TriggerSource.HERO,
                        FastExecution = true,
                        Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller
                            && p.Game.CurrentEventData?.EventNumber > 0),
                        SingleTask = new CustomTask(FelstringHarpPreDamage)
                    }
                };
            });

            // ETC_103 Hipster — 2-mana 1/3 Neutral Common (printed BATTLECRY + DISCOVER):
            // Battlecry: Discover a spell from your opponent's class that isn't in their deck. Candidates come from the
            // match's Hand generation pool restricted with MatchRandomPool.ClassOnly(opponent's hero class) (the pool
            // accessor used for class-only random generation), filtered to spells and excluding any card that shares
            // identity (Card.IsSameCardAs) with a card in the opponent's deck. Up to three distinct offers are presented
            // through EffectContext.Discover(HAND), which adds a fresh copy of the chosen spell to hand.
            Add(91989, "ETC_103", card =>
            {
                Require(card.Name == "Hipster" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 2 && card.ATK == 1 && card.Health == 3 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_103", card);
                card.Power = new Power { PowerTask = new CustomTask(HipsterBattlecry) };
            });

            // ============================================================ SEVENTEENTH WAVE

            // ETC_349 Unpopular Has-Been — 6-mana 5/5 Neutral Rare Undead (printed DEATHRATTLE):
            // Deathrattle: Summon a random 5-Cost minion from the past. The Past pool is the engine's offline-pool scope
            // PoolScope.Past; the batch declares its own pool via [OfflinePool("ETC_349", 91872)] (collected assembly-wide
            // by OfflinePoolAttribute.Collect) reusing the shared PastFiveCostMinion filter with destination Summon. The
            // Deathrattle picks one random card through EffectContext.PickRandomCard(recipeDbfId: 91872) and summons it
            // into the dying minion's slot with EffectContext.Summon + EffectContext.DeathrattlePosition (AmberWarden /
            // FadingMemory pattern).
            Add(91872, "ETC_349", card =>
            {
                Require(card.Name == "Unpopular Has-Been" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 6 && card.ATK == 5 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1, "ETC_349", card);
                card.Power = new Power { DeathrattleTask = new CustomTask(UnpopularHasBeenDeathrattle) };
            });

            // ETC_520 Kodohide Drumkit — 4-mana 3/2 Warrior Rare weapon (printed TRIGGER_VISUAL, script tag 2:1 = base @ 1):
            // Deathrattle: Deal @ damage to all minions. (Gain Armor while equipped to improve!) This continues the
            // batch's improve-while-equipped family (ETC_317/388/405/518/832): a TriggerType.ARMOR friendly trigger on
            // the equipped weapon increments its per-entity ImprovementCountTag once for every Armor gain event by its
            // controller (TriggerSource.FRIENDLY rejects the opponent's Armor gains), and the Deathrattle reads
            // 1 + counter and runs DamageTask(amount, EntityType.ALLMINIONS).
            Add(90359, "ETC_520", card =>
            {
                Require(card.Name == "Kodohide Drumkit" && card.Type == CardType.WEAPON && card.Class == CardClass.WARRIOR
                    && card.Cost == 4 && card.ATK == 3 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_520", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ARMOR)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(IncrementImprovement)
                    },
                    DeathrattleTask = new CustomTask(KodohideDrumkitDeathrattle)
                };
            });

            // ETC_395 DJ Manastorm — 9-mana 8/8 Mage Legendary:
            // Battlecry: Set the Cost of spells in your hand to (0). After you cast one, the others cost (1) more. The
            // Battlecry attaches the printed ETC_395e "Millhouse in the House!" enchantment to every Spell in hand.
            // ETC_395e's Enchant is SetCost(0), setting each discounted spell's Cost to 0; it also carries an AFTER_CAST
            // friendly trigger (actor owned by the hand spell). When a friendly spell finishes casting, every OTHER still-
            // in-hand discounted spell's trigger adds a permanent AddCost(1) aura to its host through AddAuraEffect, so
            // after one discounted spell is cast the rest cost 1, after a second they cost 2, and so on. Non-spell cards
            // and spells drawn later are not affected.
            Add(96992, "ETC_395", card =>
            {
                Require(card.Name == "DJ Manastorm" && card.Type == CardType.MINION && card.Class == CardClass.MAGE
                    && card.Cost == 9 && card.ATK == 8 && card.Health == 8 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_395", card);
                card.Power = new Power { PowerTask = new CustomTask(ManastormBattlecry) };
            });
            Add(96993, "ETC_395e", card =>
            {
                Require(card.Name == "Millhouse in the House!" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.MAGE
                    && (int)card.Set == 1809 && !card.Collectible
                    && card.Text == "After you cast one of the other discounted spells, this one costs (1) more.",
                    "ETC_395e", card);
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetCost(0)),
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ManastormDiscountedSpellCast)
                    }
                };
            });

            // ============================================================ NINETEENTH WAVE

            // ETC_423 Arcanite Ripper — 3-mana 3/2 Death Knight Rare weapon (printed TRIGGER_VISUAL, script tag 2:1 = base @ 1):
            // Deathrattle: Summon a @/@ Lifesteal Undead. (Change your Health on your turn while equipped to improve!)
            // Continues the batch's improve-while-equipped family with MultiTrigger(params Trigger[]): two triggers on the
            // equipped weapon share the same per-entity ImprovementCountTag (35913):
            //   * HEAL with TriggerSource.HERO  -> fires when the controller's hero gains Health (EventNumber > 0);
            //   * TAKE_DAMAGE with TriggerSource.HERO -> fires when the controller's hero takes damage after the hit
            //     (EventNumber = damage taken, > 0).
            // Both Conditions require CurrentPlayer == the hero's controller, so only health changes on the owner's own
            // turn count. The Deathrattle summons the printed ETC_423t Blighthead (1/1 Undead with printed Lifesteal) with
            // Attack/Health both equal to 1 + counter through the shared SummonCustomStatMinion helper.
            Add(91232, "ETC_423", card =>
            {
                Require(card.Name == "Arcanite Ripper" && card.Type == CardType.WEAPON && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_423", card);
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.HEAL)
                        {
                            TriggerSource = TriggerSource.HERO,
                            Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller
                                && p.Game.CurrentEventData?.EventNumber > 0),
                            SingleTask = new CustomTask(IncrementImprovement)
                        },
                        new Trigger(TriggerType.TAKE_DAMAGE)
                        {
                            TriggerSource = TriggerSource.HERO,
                            Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller
                                && p.Game.CurrentEventData?.EventNumber > 0),
                            SingleTask = new CustomTask(IncrementImprovement)
                        }),
                    DeathrattleTask = new CustomTask(ArcaniteRipperDeathrattle)
                };
            });
            Add(91233, "ETC_423t", card =>
            {
                Require(card.Name == "Blighthead" && card.Type == CardType.MINION && card.Class == CardClass.DEATHKNIGHT
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 1 && (int)card.Set == 1809 && !card.Collectible
                    && card.IsRace(Race.UNDEAD) && card.LifeSteal, "ETC_423t", card);
            });

            // ETC_813 Jazz Bass — 3-mana 3/2 Shaman Rare weapon (printed TRIGGER_VISUAL, script tag 2:1 = base @ 1):
            // Deathrattle: Your next spell costs (@) less. (Overload while equipped to improve!) A TriggerType.OVERLOAD
            // friendly trigger on the equipped weapon (OverloadBlock raises OverloadEvent with the overloaded card as
            // sender; TriggerSource.FRIENDLY restricts it to the weapon owner's Overloads; FastExecution=true because the
            // Overload is raised inside the overloaded card's own resolution — the ULDA_BOSS_29p pattern) increments the per-weapon
            // ImprovementCountTag once per Overload event. The Deathrattle reads 1 + counter and attaches that many copies
            // of the printed ETC_813e "Electric Slide" enchantment to the controller. ETC_813e is the standard SCH_312e /
            // CS3_012e hand aura: Aura(AuraType.HAND, Effects.ReduceCost(1)) with Condition IsSpell and RemoveTrigger
            // (CAST_SPELL, null) — every spell in hand costs (1) less per copy and all copies expire when the next spell
            // is cast, so the discount applies to the next spell only.
            Add(90781, "ETC_813", card =>
            {
                Require(card.Name == "Jazz Bass" && card.Type == CardType.WEAPON && card.Class == CardClass.SHAMAN
                    && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card[(GameTag)2] == 1, "ETC_813", card);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.OVERLOAD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        FastExecution = true, // Overload is raised inside the card's own resolution
                        SingleTask = new CustomTask(IncrementImprovement)
                    },
                    DeathrattleTask = new CustomTask(JazzBassDeathrattle)
                };
            });
            Add(90791, "ETC_813e", card =>
            {
                Require(card.Name == "Electric Slide" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.SHAMAN
                    && (int)card.Set == 1809 && !card.Collectible && card.Text == "Your next spell costs less.",
                    "ETC_813e", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = SelfCondition.IsSpell,
                        RemoveTrigger = (TriggerType.CAST_SPELL, null)
                    }
                };
            });

            // ============================================================ TWENTIETH WAVE

            // ETC_107 Rowdy Fan / ETC_108 Obsessive Fan / ETC_109 Annoying Fan — Neutral Quilboar/Mech "Fan" trio:
            // Battlecry: Choose a minion. It has +4 Attack / Stealth / can't attack while this is alive. Each Battlecry
            // attaches its printed "while this is alive" enchantment (ETC_107e Rowdy / ETC_108e Obsessive / ETC_109e
            // Annoying) to the chosen minion with the Fan as Creator. The enchantments carry a Restless ATTACHED aura
            // (AuraType.ATTACHED applies to ((Enchantment)Owner).Target; Aura.cs now supports ATTACHED in Restless
            // RenewAll) whose Condition re-checks, on every AuraUpdate, that the target still has an enchantment of this
            // id whose Creator is an unsilenced Fan on its controller's board. When the Fan dies, is bounced/silenced or
            // otherwise leaves play the aura de-applies on the next AuraUpdate. Effects: ETC_107e Effects.Attack_N(4);
            // ETC_108e Effects.StealthAuraEff (AuraEffects external Stealth counter, Character.HasStealth reads it);
            // ETC_109e new Effect(GameTag.CANT_ATTACK, ADD, 1) (AuraEffects.CantAttack slot 9, wired into AuraEffects
            // indexer and Character.CantAttack getter).
            Add(92250, "ETC_107", card =>
            {
                Require(card.Name == "Rowdy Fan" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 3 && card.ATK == 1 && card.Health == 5 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.QUILBOAR) && card[GameTag.BATTLECRY] == 1, "ETC_107", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion target)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_107e"), (IPlayable)s, target);
                    })
                };
            });
            Add(92251, "ETC_107e", card =>
            {
                Require(card.Name == "Rowdy" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1809 && !card.Collectible && card.Text == "While this is alive, {0} has +4 Attack.",
                    "ETC_107e", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.ATTACHED, Effects.Attack_N(4))
                    {
                        Restless = true,
                        Condition = WhileAliveCondition("ETC_107e")
                    }
                };
            });
            Add(92252, "ETC_108", card =>
            {
                Require(card.Name == "Obsessive Fan" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 4 && card.ATK == 2 && card.Health == 6 && (int)card.Set == 1809 && card.Collectible
                    && card[GameTag.BATTLECRY] == 1, "ETC_108", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion target)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_108e"), (IPlayable)s, target);
                    })
                };
            });
            Add(92253, "ETC_108e", card =>
            {
                Require(card.Name == "Obsessive" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1809 && !card.Collectible
                    && card.Text == "While this is alive, {0} has <b>Stealth</b>.", "ETC_108e", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.ATTACHED, Effects.StealthAuraEff)
                    {
                        Restless = true,
                        Condition = WhileAliveCondition("ETC_108e")
                    }
                };
            });
            Add(92254, "ETC_109", card =>
            {
                Require(card.Name == "Annoying Fan" && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL
                    && card.Cost == 1 && card.ATK == 1 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
                    && card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "ETC_109", card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion target)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_109e"), (IPlayable)s, target);
                    })
                };
            });
            Add(92255, "ETC_109e", card =>
            {
                Require(card.Name == "Annoying" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && (int)card.Set == 1809 && !card.Collectible
                    && card.Text == "While this is alive, {0} can't attack.", "ETC_109e", card);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.ATTACHED, new Effect(GameTag.CANT_ATTACK, EffectOperator.ADD, 1))
                    {
                        Restless = true,
                        Condition = WhileAliveCondition("ETC_109e")
                    }
                };
            });
        }

        // ---------------------------------------------------------------- helpers

        private static bool NoOtherFriendlyMinions(Controller c) =>
            c.BoardZone.CountInteractable() == 0;

        private static bool NoOtherFriendlyMinions(IPlayable source) =>
            source.Controller.BoardZone.CountInteractable(m => m != source) == 0;

        // ETC_098t Instrument Case: Deathrattle: Add a random weapon to your opponent's hand.
        private static void AddRandomWeaponToOpponentHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All
                .Where(card => card.Type == CardType.WEAPON).ToArray();
            if (pool.Length == 0) return;
            Card chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
            if (pool.Length > 1) g.OnRandomHappened(true);
            var receiver = c.Opponent;
            var entity = Entity.FromCard(receiver, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.AddHandPhase(receiver, entity);
        }

        // ETC_742 Rolling Stone: Battlecry: If the last card you played costs (1), gain +1/+1.
        private static void RollingStone(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var history = g.HistoryFacts.Query;
            var self = (IPlayable)s;
            CardPlayedFact prior = history.Plays()
                .Where(f => f.ControllerId == c.Id && f.EntityId != self.Id)
                .LastOrDefault();
            if (prior != null && prior.PaidCost == 1)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_742e"), self, self);
        }

        // JAM_023 Plagiarizarrr: Battlecry: Get a copy of the top card of your opponent's deck.
        // DeckZone's top card is the last element (the next card Draw removes); index 0 is the bottom.
        private static void Plagiarizarrr(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var opponentDeck = c.Opponent.DeckZone;
            IPlayable top = opponentDeck.TopCard;
            if (top == null) return;
            Generic.Copy(c, (IPlayable)s, top, Zone.HAND);
        }

        // ETC_305 Shadow Chord: Distort: Give a minion -5/-5. If it has 0 Attack, destroy it.
        private static void ShadowChordDistort(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_305e"), (IPlayable)s, target);
            // AttackDamage caps at 0: a target whose printed/current Attack was at most 5 now has 0 Attack and is
            // destroyed even if its remaining Health is positive. A destroyed or dead target resolves through the
            // normal death phase below (AddEnchantmentBlock alone does not clear a 0-Health minion).
            if (target.Zone == target.Controller.BoardZone && target.AttackDamage == 0)
                new DestroyTask(EntityType.TARGET).Process(g, c, s, t, stack);
            if (target.Zone == target.Controller.BoardZone || target.ToBeDestroyed)
                g.DeathProcessingAndAuraUpdate();
        }

        // JAM_002 Star Power: Deal $5 damage to a random enemy minion. Repeat this with 1 less damage.
        private static void StarPower(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int damage = 5; damage >= 1; damage--)
            {
                var candidates = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                if (candidates.Length == 0) break;
                var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                if (candidates.Length > 1) g.OnRandomHappened(true);
                new DamageTask(damage, EntityType.TARGET, spellDmg: true).Process(g, c, s, pick, stack);
            }
        }

        // JAM_032 Fiddlefire Imp: Battlecry: Add a random Fire Mage and Fire Warlock spell to your hand.
        private static void FiddlefireImp(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c);
            AddRandomSpell(g, c, s, pool.ClassOnly(CardClass.MAGE)
                .Where(card => card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == 2).ToArray());
            AddRandomSpell(g, c, s, pool.ClassOnly(CardClass.WARLOCK)
                .Where(card => card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == 2).ToArray());
        }

        private static void AddRandomSpell(Game g, Controller c, IEntity s, Card[] pool)
        {
            if (pool.Length == 0) return;
            Card chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
            if (pool.Length > 1) g.OnRandomHappened(true);
            var entity = Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.AddHandPhase(c, entity);
        }

        // ETC_200 Rush the Stage: Draw two Rush minions. They cost (1) less.
        private static void RushTheStage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = new TaskStack();
            ComplexTask.DrawFromDeck(2, new SelfCondition(p => p is Minion && p.Card.Rush)).Process(g, c, s, null, drawn);
            if (drawn.Playables == null) return;
            Card discount = Cards.FromId("ETC_200e");
            foreach (IPlayable card in drawn.Playables)
                if (card.Zone == c.HandZone)
                    Generic.AddEnchantmentBlock(g, discount, (IPlayable)s, card);
        }

        // ETC_208 Stranglethorn Heart: Resurrect all friendly Beasts that cost (5) or more.
        private static void StranglethornHeart(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                .Where(f =>
                {
                    Card card = f.Definition.ReadDefinition();
                    return card.Type == CardType.MINION && card.IsRace(Race.BEAST) && card.Cost >= 5;
                }).ToArray();
            foreach (var death in deaths)
            {
                if (c.BoardZone.IsFull) break;
                ComplexTask.SummonRecordedDeath(c, s, death);
            }
        }

        // ETC_318 Boogie Down: Summon two 1-Cost minions from your deck. Finale: Summon another.
        private static void BoogieDown(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new RecruitTask(2, SelfCondition.IsCost(1)).Process(g, c, s, t, stack);
            if (c.RemainingMana == 0)
                new RecruitTask(1, SelfCondition.IsCost(1)).Process(g, c, s, t, stack);
        }

        // ETC_535 Synthesize: Add a random 1, 2, and 3-Cost Elemental to your hand.
        private static void Synthesize(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c);
            for (int cost = 1; cost <= 3; cost++)
            {
                var candidates = pool.All
                    .Where(card => card.Type == CardType.MINION && card.IsRace(Race.ELEMENTAL) && card.Cost == cost)
                    .ToArray();
                AddRandomSpell(g, c, s, candidates);
            }
        }

        // ETC_836 Mister Mukla: Battlecry: Fill your opponent's hand with Bananas.
        private static void FillOpponentHandWithBananas(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Controller opponent = c.Opponent;
            Card banana = Cards.FromId("EX1_014t");
            while (!opponent.HandZone.IsFull)
            {
                var entity = Entity.FromCard(opponent, banana, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                if (!Generic.AddHandPhase(opponent, entity)) break;
            }
        }

        // ETC_410 Snakebite: Battlecry: Gain +1/+1 for each minion that died this turn.
        private static void Snakebite(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var history = g.HistoryFacts.Query;
            int deaths = history.Deaths(history.ThisTurn).Count();
            for (int i = 0; i < deaths; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_410e"), (IPlayable)s, (IPlayable)s);
        }

        // ============================================================ FOURTH WAVE HELPERS

        // ETC_536 Audio Splitter: Deathrattle: Copy the highest Cost spell in your hand.
        private static void CopyHighestCostSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var spells = c.HandZone.Where(p => p is Spell).ToArray();
            if (spells.Length == 0) return;
            int max = spells.Max(p => p.Cost);
            var tied = spells.Where(p => p.Cost == max).ToArray();
            var pick = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
            if (tied.Length > 1) g.OnRandomHappened(true);
            Generic.Copy(c, (IPlayable)s, pick, Zone.HAND);
        }

        // ETC_328 Lead Dancer: Deathrattle: Summon a minion from your deck with less Attack than this minion.
        private static void LeadDancer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull || s is not Minion dancer) return;
            int attack = dancer.AttackDamage;
            var candidates = c.DeckZone.OfType<Minion>().Where(m => m.AttackDamage < attack).ToArray();
            if (candidates.Length == 0) return;
            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Generic.RemoveFromZone.Invoke(c, pick);
            Generic.SummonBlock.Invoke(g, pick, -1, (IPlayable)s);
        }

        // ETC_077 Disc Jockey: Combo: Add a random Combo card to your hand.
        private static void AddRandomComboCard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c);
            var candidates = pool.WithoutSource(
                pool.All.Where(card => card.Collectible && card.Combo).ToArray(), (IPlayable)s).ToArray();
            AddRandomSpell(g, c, s, candidates);
        }

        // ETC_338 Power Chord: Synchronize: Choose a minion. Add a copy of it to your hand. Finale: Give both +1/+2.
        private static void PowerChordSynchronize(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target) return;
            IPlayable copy = Generic.Copy(c, (IPlayable)s, target, Zone.HAND);
            if (c.RemainingMana != 0) return;
            Card sync = Cards.FromId("ETC_338e");
            Generic.AddEnchantmentBlock(g, sync, (IPlayable)s, target);
            if (copy != null && copy.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, sync, (IPlayable)s, copy);
        }

        // ETC_540 Pyrotechnician / ETC_074: random Fire spell from the hand generation pool.
        private static void AddRandomFireSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All
                .Where(card => card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == 2).ToArray();
            AddRandomSpell(g, c, s, pool);
        }

        // ETC_833 Arrow Smith: deal 1 damage to the lowest Health enemy (enemy hero or living enemy minion).
        private static void ArrowSmithShot(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var enemies = new List<ICharacter>();
            if (!c.Opponent.Hero.IsDead) enemies.Add(c.Opponent.Hero);
            enemies.AddRange(c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead));
            if (enemies.Count == 0) return;
            int lowest = enemies.Min(e => e.Health);
            var tied = enemies.Where(e => e.Health == lowest).ToArray();
            var pick = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
            if (tied.Length > 1) g.OnRandomHappened(true);
            new DamageTask(1, EntityType.TARGET).Process(g, c, s, pick, stack);
        }

        // ETC_105 Stereo Totem: At the end of your turn, give a random minion in your hand +2/+2.
        private static void BuffRandomHandMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minions = c.HandZone.Where(p => p is Minion).ToArray();
            if (minions.Length == 0) return;
            var pick = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
            if (minions.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_105e"), (IPlayable)s, pick);
        }

        // ETC_111 Merch Seller: At the end of your turn, put a random spell on top of your opponent's deck.
        private static void PutRandomSpellOnOpponentDeckTop(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var candidates = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All
                .Where(card => card.Type == CardType.SPELL && card.Collectible).ToArray();
            if (candidates.Length == 0) return;
            Card chosen = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Controller opponent = c.Opponent;
            var entity = Entity.FromCard(opponent, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            opponent.DeckZone.PutOnTop(entity);
        }

        // ETC_336 Freebird: Battlecry: Gain +1/+1 for each other Freebird you've played this game.
        private static void Freebird(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var self = (IPlayable)s;
            int others = g.HistoryFacts.Query.Plays()
                .Count(f => f.ControllerId == c.Id && f.EntityId != self.Id && f.DefinitionKnown
                    && f.Definition.ReadDefinition().Id == "ETC_336");
            for (int i = 0; i < others; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_336e"), self, self);
        }

        // ETC_073 Rhyme Spinner: Combo: Gain +1/+1 for each other Combo card you've played this game.
        private static void RhymeSpinner(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var self = (IPlayable)s;
            int others = g.HistoryFacts.Query.Plays()
                .Count(f => f.ControllerId == c.Id && f.EntityId != self.Id && f.DefinitionKnown
                    && f.Definition.ReadDefinition().Combo);
            for (int i = 0; i < others; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_073e"), self, self);
        }

        // ETC_408 Power Slider: Battlecry: Gain +1/+1 for each minion of a different type you've played this game.
        private static void PowerSlider(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var self = (IPlayable)s;
            var types = new HashSet<Race>();
            foreach (var play in g.HistoryFacts.Query.Plays())
            {
                if (play.ControllerId != c.Id || play.EntityId == self.Id || play.CardType != CardType.MINION) continue;
                foreach (Race race in play.Races)
                    if (race != Race.INVALID) types.Add(race);
            }
            for (int i = 0; i < types.Count; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_408e"), self, self);
        }

        // ETC_420 Outfit Tailor: Give a friendly minion Attack and Health equal to this minion's.
        private static void OutfitTailor(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || s is not Minion tailor) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_420e"), tailor, target, tailor.AttackDamage, tailor.Health);
        }

        // ============================================================ FIFTH WAVE HELPERS

        // Controller tags for the two stateful fifth-wave abilities (values well outside the printed tag space).
        private const GameTag RazorfenArmorGuardTag = (GameTag)35910;
        private const GameTag LastRiffTag = (GameTag)35911;

        /// <summary>
        /// Shared HealingRules notification (wired after WildLegacyBatch.OnOverheal in WildModules): heal was applied
        /// to target, which was missing Health before the heal; heal &gt; missing means Overheal amount = heal - missing.
        /// Handles ETC_334 Heartbreaker Hedanis, ETC_339 Heartthrob and JAM_024 Ambient Lightspawn while they are
        /// alive, unsilenced and on their controller's board. Each triggered ability runs as a real triggered effect.
        /// </summary>
        internal static void OnOverheal(IPlayable source, ICharacter target, int heal, int missing)
        {
            if (target is not Minion minion || minion.IsDead || minion.IsSilenced
                || minion.Zone != minion.Controller.BoardZone) return;
            Game game = minion.Game;
            if (game.State != State.RUNNING) return;
            int amount = heal - missing;
            if (amount <= 0) return;
            if (minion.Card.Id == "ETC_334")
            {
                RunTriggered(game, minion,
                    ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 5));
            }
            else if (minion.Card.Id == "ETC_339")
            {
                RunTriggered(game, minion, ComplexTask.SummonRandomMinion(GameTag.COST, amount));
            }
            else if (minion.Card.Id == "JAM_024")
            {
                RunTriggered(game, minion, new CustomTask((g, c, s, t, stack) =>
                    GiveOtherFriendlyMinionAmbience(g, c, (IPlayable)s)));
            }
        }

        private static void RunTriggered(Game game, Minion owner, ISimpleTask task)
        {
            game.TaskQueue.StartEvent();
            try
            {
                game.TaskQueue.Execute(task, owner.Controller, owner, null, historyTrigger: true);
                game.ProcessTasks();
            }
            finally { game.TaskQueue.EndEvent(); }
        }

        // JAM_024 Ambient Lightspawn (Finale and Overheal): Give another random friendly minion +2/+2.
        private static void GiveOtherFriendlyMinionAmbience(Game g, Controller c, IPlayable source)
        {
            var candidates = c.BoardZone.Interactable.Where(m => m.Id != source.Id).ToArray();
            if (candidates.Length == 0) return;
            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("JAM_024e"), source, pick);
        }

        // ETC_332 Dreamboat: Restore 3 Health to all other friendly minions. Gain +1/+1 for each one Overhealed.
        private static void Dreamboat(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var others = c.BoardZone.Interactable.Where(m => m.Id != s.Id && !m.IsDead).ToArray();
            int overhealed = 0;
            foreach (var m in others)
            {
                // Overheal means the 3-Health heal exceeds the Health the minion was missing (missing = Damage).
                bool over = m.Damage < 3;
                new HealTask(3, EntityType.TARGET).Process(g, c, s, m, stack);
                if (over) overhealed++;
            }
            for (int i = 0; i < overhealed; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_332e"), (IPlayable)s, (IPlayable)s);
        }

        // JAM_025 Funnel Cake: Restore 3 Health to a minion and its neighbors. For each one Overhealed, refresh a
        // Mana Crystal. The target and its living neighbours are collected with IncludeAdjacentTask(includeCentre).
        private static void FunnelCake(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion) return;
            var group = new TaskStack();
            new IncludeAdjacentTask(EntityType.TARGET, includeCentre: true).Process(g, c, s, t, group);
            var affected = group.Playables?.OfType<Minion>().Where(m => !m.IsDead).ToArray() ?? Array.Empty<Minion>();
            int overhealed = 0;
            foreach (var m in affected)
            {
                bool over = m.Damage < 3;
                new HealTask(3, EntityType.TARGET).Process(g, c, s, m, stack);
                if (over) overhealed++;
            }
            if (overhealed > 0)
                new EffectContext(g, c.Id, s.Id, t?.Id, stack: stack).RefreshMana(overhealed);
        }

        // Riffs: the controller's LastRiffTag records the last Riff played (1 Verse, 2 Chorus, 3 Bridge). Playing a
        // Riff updates the tag, resolves its own base effect, and when Finale is active (RemainingMana == 0) replays
        // the previously recorded Riff's base effect once. Replays do not themselves trigger Finale, so chains never
        // recurse (the printed Riff Stopper token documents this rule) and "last Riff" always means the Riff played
        // before the current one.
        private static void PlayRiff(Game g, Controller c, IEntity s, TaskStack stack, int index)
        {
            int previous = c[LastRiffTag];
            c[LastRiffTag] = index;
            PlayRiffEffect(g, c, s, stack, index);
            if (c.RemainingMana == 0 && previous != 0)
                PlayRiffEffect(g, c, s, stack, previous);
        }

        private static void PlayRiffEffect(Game g, Controller c, IEntity s, TaskStack stack, int index)
        {
            switch (index)
            {
                case 1: // Verse Riff: +2 Attack this turn, gain 2 Armor.
                    new AddEnchantmentTask("ETC_363e", EntityType.HERO).Process(g, c, s, null, stack);
                    new ArmorTask(2).Process(g, c, s, null, stack);
                    break;
                case 2: // Chorus Riff: Draw a minion. Give it +3/+3.
                    var drawn = new TaskStack();
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsMinion).Process(g, c, s, null, drawn);
                    if (drawn.Playables != null)
                        foreach (IPlayable card in drawn.Playables)
                            if (card.Zone == c.HandZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_364e"), (IPlayable)s, card);
                    break;
                case 3: // Bridge Riff: Summon a 3/4 Rocker with Taunt and a 4/3 with Rush.
                    new SummonTask("ETC_365t").Process(g, c, s, null, stack);
                    new SummonTask("ETC_365t2").Process(g, c, s, null, stack);
                    break;
            }
        }

        // ============================================================ SIXTH WAVE HELPERS

        // Shared Fatigue damage: Draw.ApplyFatigue advances the hero's Fatigue counter and damages the hero by the
        // new counter value. Returns that Fatigue damage amount (the new counter value: 1 on the first fatigue taken
        // in a game, 2 on the second, and so on) so "that much Fatigue damage" scales with each fatigue event.
        // When fatigue is prevented (immune) the counter does not advance and 0 is returned.
        private static int TakeFatigue(Controller c)
        {
            int before = c.Hero.Fatigue;
            Generic.ApplyFatigue(c.Hero);
            return c.Hero.Fatigue > before ? c.Hero.Fatigue : 0;
        }

        // ETC_068 Baritone Imp: Battlecry: Take Fatigue damage. Gain that much Attack and Health.
        private static void BaritoneImp(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int amount = TakeFatigue(c);
            if (amount > 0)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_068e"), (IPlayable)s, (IPlayable)s, amount, amount);
        }

        // ETC_069 Crescendo: Take Fatigue damage. Deal that much damage to all enemies.
        private static void Crescendo(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int amount = TakeFatigue(c);
            if (amount > 0)
                new DamageTask(amount, EntityType.ENEMIES).Process(g, c, s, t, stack);
        }

        // ETC_070 Crazed Conductor: Battlecry: Take Fatigue damage. Summon that many 3/3 Imps.
        private static void CrazedConductor(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int amount = TakeFatigue(c);
            if (amount > 0)
                new SummonTask("ETC_070t", amount).Process(g, c, s, t, stack);
        }

        // ETC_071 Rin, Orchestrator of Doom: opponent discards 2 random cards from their own hand.
        private static void DiscardTwoOpponentCards(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var hand = c.Opponent.HandZone.ToArray();
            int n = Math.Min(2, hand.Length);
            if (n == 0) return;
            if (hand.Length > n) g.OnRandomHappened(true);
            for (int i = 0; i < n; i++)
            {
                int j = i + g.Random.Next(hand.Length - i);
                (hand[i], hand[j]) = (hand[j], hand[i]);
            }
            for (int i = 0; i < n; i++)
                Generic.DiscardBlock.Invoke(c.Opponent, hand[i]);
        }

        // ETC_082 Dirge of Despair: Deal $3 damage to a character. If it dies, summon a Demon from your deck.
        private static void DirgeOfDespair(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not ICharacter target) return;
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
            bool died = t is Minion m
                ? m.Zone == m.Controller.GraveyardZone || m.IsDead || m.ToBeDestroyed
                : target.IsDead;
            if (!died || g.State != State.RUNNING) return;
            var candidates = c.DeckZone.OfType<Minion>().Where(d => d.Card.IsRace(Race.DEMON) && !d.IsDead).ToArray();
            if (candidates.Length == 0) return;
            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Generic.RemoveFromZone.Invoke(c, pick);
            Generic.SummonBlock.Invoke(g, pick, -1, (IPlayable)s);
        }

        // ETC_083 Demonic Dynamics: after the two Demon Discover picks, deliver both to hand; Finale gives +1/+2.
        private static void FinishDemonicDynamics(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picks = stack?.Playables?.ToArray() ?? Array.Empty<IPlayable>();
            bool finale = c.RemainingMana == 0;
            Card buff = Cards.FromId("ETC_083e");
            foreach (IPlayable pick in picks)
            {
                if (pick.Zone == c.SetasideZone)
                {
                    c.SetasideZone.Remove(pick);
                    Generic.AddHandPhase(c, pick);
                }
                if (finale && pick.Zone == c.HandZone)
                    Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, pick);
            }
        }

        // ETC_088 Ghost Writer: Finale: Discover another. Enqueued after the first Choice has closed (setting a new
        // controller.Choice synchronously inside AfterChooseTask would be nulled by Choose.cs's cleanup).
        private static void GhostWriterFinale(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.RemainingMana != 0) return;
            g.TaskQueue.Enqueue(new DiscoverTask(CardType.SPELL), c, s, null);
        }

        // ETC_089 Static Waveform: at the start of EACH turn, lose 1 Attack or Health chosen randomly.
        private static void StaticWaveformTick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            bool loseAttack = g.Random.Next(2) == 0;
            g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId(loseAttack ? "ETC_089e" : "ETC_089e2"), (IPlayable)s, (IPlayable)s);
            if (s is Minion m && (m.IsDead || m.Health <= 0)) g.DeathProcessingAndAuraUpdate();
        }

        // ETC_427 Harmonic Metal / ETC_427t Dissonant Metal: give `count` random distinct hand minions the buff.
        private static void BuffRandomHandMinions(Game g, Controller c, IPlayable source, int count, string enchantId)
        {
            var minions = c.HandZone.OfType<Minion>().ToArray();
            int n = Math.Min(count, minions.Length);
            if (n <= 0) return;
            if (minions.Length > n) g.OnRandomHappened(true);
            for (int i = 0; i < n; i++)
            {
                int j = i + g.Random.Next(minions.Length - i);
                (minions[i], minions[j]) = (minions[j], minions[i]);
            }
            Card enchant = Cards.FromId(enchantId);
            for (int i = 0; i < n; i++)
                Generic.AddEnchantmentBlock(g, enchant, source, minions[i]);
        }

        // ETC_840 Banjosaur: Whenever this attacks, draw a Beast and gain its stats.
        private static void BanjosaurDrawAndGain(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = new TaskStack();
            ComplexTask.DrawFromDeck(1, new SelfCondition(p => p.Card.IsRace(Race.BEAST))).Process(g, c, s, null, drawn);
            if (drawn.Playables == null || s is not Minion me || me.IsDead || me.Zone != c.BoardZone) return;
            Card dino = Cards.FromId("ETC_840e");
            foreach (IPlayable card in drawn.Playables)
                if (card is Minion beast && card.Zone == c.HandZone)
                    Generic.AddEnchantmentBlock(g, dino, me, me, beast.AttackDamage, beast.Health);
        }

        // ETC_523 Death Metal Knight: "if your hero was healed this turn" (same ledger query as CORE_ETC_523).
        private static bool HealedThisTurn(IPlayable source) =>
            source.Game.HistoryFacts.Query.HealthChanges(source.Game.HistoryFacts.Query.ThisTurn)
                .Any(f => f.ControllerId == source.Controller.Id
                    && f.Reason == HistoryHealthChangeReason.Heal && f.NewHealth > f.OldHealth);

        // ============================================================ SEVENTH WAVE HELPERS

        // ETC_074 Mixtape: Discover a copy of a card your opponent played this game.
        // The history ledger's completed Play facts for the opponent map to installed definitions; offers are distinct by
        // card identity (SampleDistinct) and HAND adds a fresh copy to the caster's hand.
        private static void Mixtape(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] played = g.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == c.Opponent.Id && f.DefinitionKnown)
                .Select(f => f.Definition.ReadDefinition())
                .Where(card => card != null)
                .ToArray();
            if (played.Length == 0) return;
            var ctx = new EffectContext(g, c.Id, s.Id);
            Card[] offers = ctx.SampleDistinct(played, 3);
            if (offers.Length > 0) ctx.Discover(offers, ChoiceAction.HAND);
        }

        // ETC_079 Bounce Around: Return all friendly minions to your hand. They cost (1) this turn.
        // Snapshot hand ids before ReturnHandTask(MINIONS); every minion that arrived from the board gets ETC_079e, the
        // official one-turn "Costs (1) this turn." enchantment.
        private static void BounceAround(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var before = new HashSet<int>(c.HandZone.Select(h => h.Id));
            new ReturnHandTask(EntityType.MINIONS).Process(g, c, s, t, stack);
            Card cost = Cards.FromId("ETC_079e");
            foreach (IPlayable card in c.HandZone.ToArray())
                if (!before.Contains(card.Id) && card is Minion)
                    Generic.AddEnchantmentBlock(g, cost, (IPlayable)s, card);
        }

        // ETC_104 Crowd Surfer / ETC_104e Crowd Surfing: Give ANY other minion +1/+1 and this Deathrattle.
        // Pick one random living minion on either side of the board other than the dying host (a Crowd Surfer or the
        // minion carrying the ETC_104e enchantment) and apply ETC_104e; its Power repeats the Deathrattle and stats.
        private static void CrowdSurferDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int selfId = s is Enchantment e && e.Target != null ? e.Target.Id : s.Id;
            var others = new List<Minion>();
            foreach (Minion m in c.BoardZone.Interactable)
                if (m.Id != selfId && !m.IsDead && !m.ToBeDestroyed) others.Add(m);
            foreach (Minion m in c.Opponent.BoardZone.Interactable)
                if (m.Id != selfId && !m.IsDead && !m.ToBeDestroyed) others.Add(m);
            if (others.Count == 0) return;
            Minion pick = others.Count == 1 ? others[0] : others[g.Random.Next(others.Count)];
            if (others.Count > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_104e"), s as IPlayable ?? pick, pick);
        }

        // ETC_205 Volume Up: Draw 3 spells. Finale: Discover a copy of one.
        // Draw three spells with DrawFromDeck into a local stack; when RemainingMana is 0, offer the distinct drawn
        // spells that are still in hand via EffectContext.Discover(HAND), which creates a fresh copy of the chosen spell.
        private static void VolumeUp(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = new TaskStack();
            ComplexTask.DrawFromDeck(3, SelfCondition.IsSpell).Process(g, c, s, null, drawn);
            if (c.RemainingMana != 0 || drawn.Playables == null) return;
            Card[] spells = drawn.Playables
                .Where(p => p.Card.Type == CardType.SPELL && p.Zone == c.HandZone)
                .Select(p => p.Card).ToArray();
            if (spells.Length == 0) return;
            var ctx = new EffectContext(g, c.Id, s.Id);
            Card[] offers = ctx.SampleDistinct(spells, 3);
            if (offers.Length > 0) ctx.Discover(offers, ChoiceAction.HAND);
        }

        // ETC_320 Spotlight: Convert a friendly Divine Shield into a 5/5 Elemental.
        // Strip Divine Shield from the chosen friendly shielded minion and summon the printed ETC_320t Living Spotlight.
        private static void Spotlight(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || target.Controller != c || !target.HasDivineShield) return;
            new SetGameTagTask(GameTag.DIVINE_SHIELD, 0, EntityType.TARGET).Process(g, c, s, target, stack);
            new SummonTask("ETC_320t").Process(g, c, s, target, stack);
        }

        // ETC_350 Party Animal: Give +1/+1 to one random minion of each distinct minion type in your hand.
        // Minions with no printed race are not "of a type"; each non-empty race-set group picks one random member and
        // receives ETC_350e "Party Hard" (+1/+1).
        private static void PartyAnimal(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var groups = c.HandZone.OfType<Minion>().Where(m => m.Card.Races.Count > 0)
                .GroupBy(m => string.Join("/", m.Card.Races.OrderBy(r => (int)r))).ToArray();
            Card buff = Cards.FromId("ETC_350e");
            foreach (var group in groups)
            {
                Minion[] arr = group.ToArray();
                Minion pick = arr.Length == 1 ? arr[0] : arr[g.Random.Next(arr.Length)];
                if (arr.Length > 1) g.OnRandomHappened(true);
                Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, pick);
            }
        }

        // ETC_413 Going Down Swinging: ... then attack each enemy minion.
        // Snapshot the opponent's living minions at resolution; each still alive is attacked once by the hero via a forced
        // attack (Generic.AttackBlock with skipPrePhase, CurrentEventData preserved like PastColossalCombat.Force). The
        // hero's +2 Attack and Immune this turn come from ETC_413e / ETC_413e2 applied just before this task.
        private static void GoingDownSwinging(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Minion[] targets = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            foreach (Minion target in targets)
            {
                if (g.State != State.RUNNING || c.Hero.IsDead || target.IsDead || target.Zone != c.Opponent.BoardZone) continue;
                var previous = g.CurrentEventData;
                try { Generic.AttackBlock.Invoke(c, c.Hero, target, true, false); }
                finally { g.CurrentEventData = previous; }
            }
        }

        // ETC_419 Mish-Mash Mosher: After this attacks, gain +1 Attack and attack a random enemy minion.
        // Applies the permanent ETC_419e +1 Attack to itself, then forces one attack on a random living enemy minion.
        // The forced attack raises AFTER_ATTACK again, so the chain repeats (as printed) until no enemy minion remains or
        // Mosher dies. OnRandomHappened(true) is reported when more than one enemy minion is eligible.
        private static void MishMashMosher(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion mosher || mosher.Zone != c.BoardZone || mosher.IsDead || g.State != State.RUNNING) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_419e"), mosher, mosher);
            Minion[] candidates = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (candidates.Length == 0) return;
            Minion pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            var previous = g.CurrentEventData;
            try { Generic.AttackBlock.Invoke(c, mosher, pick, true, false); }
            finally { g.CurrentEventData = previous; }
        }

        // ETC_528 Lightshow: Shoot @ beams at enemies that each deal $2 damage. Future Lightshows shoot one more beam.
        private const GameTag LightshowCountTag = (GameTag)35912;

        // ETC_382 Free Spirit / ETC_385 Groovy Cat permanent hero-power bonuses, stored on the Controller and consumed
        // by BasicHeroPowerRules.ApplyDeclaredPowerBonuses on each hero-power activation. Default 0 -> no change elsewhere.
        internal const GameTag HeroPowerArmorBonusTag = WildCardIds.HeroPowerArmorBonusTag;
        internal const GameTag HeroPowerAttackBonusTag = WildCardIds.HeroPowerAttackBonusTag;

        private static void Lightshow(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int priorCasts = c[LightshowCountTag];
            int beams = 2 + priorCasts; // printed TAG_SCRIPT_DATA_NUM_1 = 2 initial beams
            c[LightshowCountTag] = priorCasts + 1;
            for (int i = 0; i < beams && g.State == State.RUNNING; i++)
            {
                var candidates = new List<ICharacter>();
                if (!c.Opponent.Hero.IsDead) candidates.Add(c.Opponent.Hero);
                foreach (Minion m in c.Opponent.BoardZone.Interactable)
                    if (!m.IsDead && !m.ToBeDestroyed) candidates.Add(m);
                if (candidates.Count == 0) break;
                ICharacter pick = candidates.Count == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Count)];
                if (candidates.Count > 1) g.OnRandomHappened(true);
                new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, pick, stack);
            }
        }

        // ETC_532 Rewind: Discover a copy of another spell you've cast this game.
        // The controller's cast facts from the history ledger (excluding Rewind itself) map to installed definitions;
        // EffectContext.Discover(HAND) offers up to three distinct spells and adds a fresh copy of the picked one.
        private static void Rewind(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] spells = g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id && f.DefinitionKnown)
                .Select(f => f.Definition.ReadDefinition())
                .Where(card => card != null && card.Id != "ETC_532" && card.Type == CardType.SPELL)
                .ToArray();
            if (spells.Length == 0) return;
            var ctx = new EffectContext(g, c.Id, s.Id);
            Card[] offers = ctx.SampleDistinct(spells, 3);
            if (offers.Length > 0) ctx.Discover(offers, ChoiceAction.HAND);
        }

        // ETC_838 Big Dreams: Summon the highest Cost Beast from your hand. It goes Dormant for 2 turns.
        // Pick the highest current-Cost Beast in hand (ties random), move it from hand to the board with SummonBlock,
        // then start the shared Dormant turn timer with DormantRules.Make(minion, turns:2, conditionId:null, source).
        private static void BigDreams(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            Minion[] beasts = c.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST)).ToArray();
            if (beasts.Length == 0) return;
            int best = beasts.Max(m => m.Cost);
            Minion[] top = beasts.Where(m => m.Cost == best).ToArray();
            Minion pick = top.Length == 1 ? top[0] : top[g.Random.Next(top.Length)];
            if (top.Length > 1) g.OnRandomHappened(true);
            Generic.RemoveFromZone.Invoke(c, pick);
            Generic.SummonBlock.Invoke(g, pick, -1, (IPlayable)s);
            if (pick.Zone == c.BoardZone && !pick.IsDead)
                DormantRules.Make(pick, 2, null, (IPlayable)s);
        }

        // JAM_031 Reverberations: Summon a copy of a minion. Each one dies after taking damage.
        // SummonCopyTask(TARGET, addToStack:true) summons the copy for the caster and returns it on a local stack; the
        // official Reverberations enchantment ("Dies after taking damage.") is then attached to both the original and
        // the new copy.
        private static void Reverberations(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target) return;
            var copyStack = new TaskStack();
            new SummonCopyTask(EntityType.TARGET, false, true).Process(g, c, s, target, copyStack);
            Card mark = Cards.FromId("JAM_031e");
            Generic.AddEnchantmentBlock(g, mark, (IPlayable)s, target);
            Minion copy = copyStack.Playables?.OfType<Minion>().FirstOrDefault();
            if (copy != null && copy.Zone == c.BoardZone && !copy.IsDead)
                Generic.AddEnchantmentBlock(g, mark, (IPlayable)s, copy);
        }

        // Reverberations enchantment: if the enchanted minion takes damage and survives it, destroy it.
        private static void ReverberationDeath(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is Enchantment e && e.Target is Minion m && m.Zone == m.Controller.BoardZone
                && !m.IsDead && !m.ToBeDestroyed)
                new DestroyTask(EntityType.TARGET).Process(g, c, s, m, stack);
        }

        // JAM_036 Magatha, Bane of Music: Draw 5 cards. Give any spells drawn to your opponent.
        // Each draw goes through Generic.Draw(controller) (fatigue/overdraw pipeline); a drawn spell that reached the
        // controller's hand is removed from it, its controller switched to the opponent, and added to the opponent's hand.
        private static void Magatha(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int i = 0; i < 5; i++)
            {
                if (g.State != State.RUNNING) break;
                IPlayable drawn = Generic.Draw(c);
                if (drawn == null || drawn.Card.Type != CardType.SPELL || drawn.Zone != c.HandZone) continue;
                c.HandZone.Remove(drawn);
                drawn.Controller = c.Opponent;
                drawn[GameTag.CONTROLLER] = c.Opponent.PlayerId;
                Generic.AddHandPhase(c.Opponent, drawn);
            }
        }

        // ============================================================ NINTH WAVE HELPERS

        // Per-weapon "improve while equipped" counter: stored on the weapon entity itself (each copy tracks its own
        // triggers) and read by that weapon's Deathrattle as 1 + count (the printed TAG_SCRIPT_DATA_NUM_1 base @ = 1).
        private const GameTag ImprovementCountTag = (GameTag)35913;

        private static void IncrementImprovement(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            s[ImprovementCountTag] = s[ImprovementCountTag] + 1;
        }

        // ETC_409 The One-Amalgam Band: gain one random Bonus Effect per distinct minion type played this game.
        private static void OneAmalgamBand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion self) return;
            var types = new HashSet<Race>();
            foreach (var fact in g.HistoryFacts.Query.Plays())
            {
                if (fact.ControllerId != c.Id || fact.CardType != CardType.MINION || !fact.DefinitionKnown) continue;
                Card card = fact.Definition.ReadDefinition();
                if (card == null) continue;
                foreach (Race race in card.Races)
                    if (race != Race.ALL && race != Race.INVALID && race != Race.BLANK) types.Add(race);
            }
            int count = types.Count;
            if (count > 0) BonusEffects.GiveRandom(self, (IPlayable)s, count);
        }

        // ETC_411 SECURITY!!: Summon two 1/1 Illidari with Rush; Outcast summons one more (BT_036t Illidari Initiate).
        private static void SecurityOutcast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int count = OutcastRules.PlayedFromEdge((IPlayable)s) ? 3 : 2;
            new SummonTask("BT_036t", count).Process(g, c, s, t, stack);
        }

        // ETC_121 Rock Master Voone: copy one random minion of each distinct minion type in hand.
        private static void RockMasterVoone(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var groups = c.HandZone.OfType<Minion>().Where(m => m.Card.Races.Count > 0)
                .GroupBy(m => string.Join("/", m.Card.Races.OrderBy(r => (int)r))).ToArray();
            foreach (var group in groups)
            {
                Minion[] arr = group.ToArray();
                Minion pick = arr.Length == 1 ? arr[0] : arr[g.Random.Next(arr.Length)];
                if (arr.Length > 1) g.OnRandomHappened(true);
                Generic.Copy(c, (IPlayable)s, pick, Zone.HAND);
            }
        }

        // ETC_425 Pozzik: Battlecry adds two 3/3 Audio Bots to the opponent's hand.
        private static void PozzikBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card botCard = Cards.FromId("ETC_425t");
            for (int i = 0; i < 2; i++)
            {
                IPlayable bot = Entity.FromCard(c.Opponent, botCard,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddHandPhase(c.Opponent, bot);
            }
        }

        // ETC_542 Festival Security: Finale forces every living enemy minion to attack Festival Security.
        private static void FestivalSecurity(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.RemainingMana != 0) return;
            if (s is not Minion self || self.Zone != c.BoardZone || self.IsDead) return;
            Minion[] attackers = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            foreach (Minion attacker in attackers)
            {
                if (g.State != State.RUNNING || self.IsDead || self.Zone != c.BoardZone
                    || attacker.IsDead || attacker.Zone != c.Opponent.BoardZone) continue;
                var previous = g.CurrentEventData;
                try { Generic.AttackBlock.Invoke(c.Opponent, attacker, self, true, false); }
                finally { g.CurrentEventData = previous; }
            }
        }

        // ETC_317 Disco Maul: Deathrattle gives a random friendly minion +@/+@ (1 + minions played while equipped).
        private static void DiscoMaulDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int bonus = 1 + s[ImprovementCountTag];
            Minion[] candidates = c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (candidates.Length == 0) return;
            Minion pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_317e"), (IPlayable)s, pick, bonus, bonus);
        }

        // ETC_388 Timber Tambourine: Deathrattle summons 1 + count 5/5 Ancients (ETC_387bt).
        private static void TimberTambourineDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int count = 1 + s[ImprovementCountTag];
            new SummonTask("ETC_387bt", count).Process(g, c, s, t, stack);
        }

        // ETC_405 Glaivetar: Deathrattle draws 1 + count cards (Outcast cards played while equipped).
        private static void GlaivetarDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int count = 1 + s[ImprovementCountTag];
            new DrawTask(count).Process(g, c, s, t, stack);
        }

        // ETC_518 Record Scratcher: Deathrattle refreshes 1 + count Mana Crystals (Combo cards played while equipped).
        private static void RecordScratcherDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int count = 1 + s[ImprovementCountTag];
            new EffectContext(g, c.Id, s.Id, t?.Id, stack: stack).RefreshMana(count);
        }

        // ETC_832 Jungle Jammer: Deathrattle summons a random Beast of Cost 1 + count (spells cast while equipped).
        private static void JungleJammerDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int cost = 1 + s[ImprovementCountTag];
            var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c);
            Card[] all = pool.All.Where(card => card.Type == CardType.MINION && card.IsRace(Race.BEAST) && card.Cost == cost).ToArray();
            var candidates = pool.WithoutSource(all, s);
            if (candidates.Count == 0) return;
            Card chosen = candidates.Count == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Count)];
            if (candidates.Count > 1) g.OnRandomHappened(true);
            Minion beast = (Minion)Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.SummonBlock.Invoke(g, beast, -1, (IPlayable)s);
        }

        // ETC_367e Melomania: each friendly minion played this turn adds a random Shaman spell to hand.
        private static void AddRandomShamanSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All
                .Where(card => card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN).ToArray();
            AddRandomSpell(g, c, s, pool);
        }

        // ETC_541 Tony, King of Piracy: replace the controller's deck with copies of the opponent's deck; Finale draws.
        private static void TonyKingOfPiracy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable[] opponentDeck = c.Opponent.DeckZone.ToArray();
            foreach (IPlayable old in c.DeckZone.ToArray())
                c.DeckZone.Remove(old);
            foreach (IPlayable card in opponentDeck)
                c.DeckZone.AddGenerated(card.Card, (IPlayable)s, shuffle: true);
            if (c.RemainingMana == 0)
                new DrawTask().Process(g, c, s, t, stack);
        }

        // ============================================================ ELEVENTH WAVE HELPERS

        // Shared custom-stat token summon: creates a fresh entity of `cardId` for the controller with EntityData
        // ATK/HEALTH overrides (plus AttackDamage/BaseHealth setters, matching CorpseBride / WildDeathKnightCards) and
        // summons it through Generic.SummonBlock. Used for "a X/X token" whose stats are computed at resolution time.
        internal static Minion SummonCustomStatMinion(Game g, Controller c, IEntity source, string cardId, int attack, int health)
        {
            Minion minion = (Minion)Entity.FromCard(c, Cards.FromId(cardId), new EntityData
            {
                [GameTag.ATK] = attack, [GameTag.HEALTH] = health, [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            minion.AttackDamage = attack;
            minion.BaseHealth = health;
            Generic.SummonBlock.Invoke(g, minion, -1, (IPlayable)source);
            return minion;
        }

        // ETC_314 Harmonic Pop / ETC_314t Dissonant Pop: deal 3 (or 6) damage to all minions; summon a 6/6 (or 3/3) Popstar.
        private static void HarmonicPop(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            bool dissonant = s is IPlayable spell && spell.Card.Id == "ETC_314t";
            int damage = dissonant ? 6 : 3;
            int stat = dissonant ? 3 : 6;
            new DamageTask(damage, EntityType.ALLMINIONS, spellDmg: true).Process(g, c, s, t, stack);
            if (g.State == State.RUNNING)
                SummonCustomStatMinion(g, c, s, "ETC_314t2", stat, stat);
        }

        // ETC_522 Screaming Banshee: after the controller's hero gains Health, summon a Die-Hard Fan with that much Attack/Health.
        private static void ScreamingBansheeHeal(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int amount = g.CurrentEventData?.EventNumber ?? 0;
            if (amount <= 0 || c.BoardZone.IsFull) return;
            SummonCustomStatMinion(g, c, s, "ETC_522t", amount, amount);
        }

        // ETC_521 Cosmic Keyboard: after a friendly spell is cast, summon a Cosmic Creation with Attack/Health equal to its Cost.
        private static void CosmicKeyboardCast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable spell = g.CurrentEventData?.EventSource as IPlayable ?? t;
            int cost = spell?.Card.Cost ?? 1;
            if (cost < 0) cost = 0;
            if (!c.BoardZone.IsFull)
                SummonCustomStatMinion(g, c, s, "ETC_521t", cost, cost);
            new DamageWeaponTask(false).Process(g, c, s, t, stack);
        }

        // ETC_386 Zok Fogsnout: summon two 1+AttackGained / 1+ArmorGained Taunt Quilboar.
        private static void ZokFogsnoutBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int attack = 1 + Math.Max(0, c.Hero.AttackWithoutWeapon);
            int armor = g.HistoryFacts.Query.ArmorGainedAmount(c.Id, g.HistoryFacts.Query.ThisTurn);
            int health = 1 + Math.Max(0, armor);
            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                SummonCustomStatMinion(g, c, s, "ETC_386t", attack, health);
        }

        // ETC_424 Death Growl: attach the captured-deathrattle enchantment ETC_424e to both adjacent minions of the target.
        private static void DeathGrowl(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target) return;
            if (target.Card.Power?.DeathrattleTask == null) return;
            Minion[] adjacent = target.GetAdjacentMinions();
            Card mark = Cards.FromId("ETC_424e");
            foreach (Minion neighbor in adjacent)
                if (!neighbor.IsDead && !neighbor.ToBeDestroyed && !neighbor.Untouchable)
                    Generic.AddEnchantmentBlock(g, mark, (IPlayable)s, neighbor, entityId: target.Id);
        }

        // ETC_400 Instrument Smasher: when a friendly weapon is destroyed, equip a random collectible Demon Hunter weapon.
        private static void InstrumentSmasherWeaponDeath(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] weapons = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All
                .Where(card => card.Type == CardType.WEAPON && card.Class == CardClass.DEMONHUNTER && card.Collectible).ToArray();
            if (weapons.Length == 0) return;
            Card chosen = weapons.Length == 1 ? weapons[0] : weapons[g.Random.Next(weapons.Length)];
            if (weapons.Length > 1) g.OnRandomHappened(true);
            new WeaponTask(chosen.Id).Process(g, c, s, null, stack);
        }

        // ETC_359 Flowrider: if Overloaded, Discover a copy of a spell from the controller's deck.
        private static void FlowriderBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(c.OverloadLocked > 0 || c.OverloadOwed > 0)) return;
            Card[] spells = c.DeckZone.Where(card => card.Card.Type == CardType.SPELL).Select(card => card.Card).ToArray();
            if (spells.Length == 0) return;
            var ctx = new EffectContext(g, c.Id, s.Id);
            Card[] offers = ctx.SampleDistinct(spells, 3);
            if (offers.Length > 0) ctx.Discover(offers, ChoiceAction.HAND);
        }

        // ETC_422 Metrognome: per-instance current play Cost; when a card of that Cost is played, draw a card of Cost+1
        // from the deck and increment the stored requirement.
        private const GameTag MetrognomeCostTag = (GameTag)35914;

        private static void MetrognomeAfterPlay(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion gnome || gnome.Zone != c.BoardZone || gnome.IsDead) return;
            int required = gnome[MetrognomeCostTag] == 0 ? 1 : gnome[MetrognomeCostTag];
            IPlayable played = g.CurrentEventData?.EventSource as IPlayable ?? t;
            if (played == null || played.Cost != required) return;
            ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(required + 1)).Process(g, c, s, null, new TaskStack());
            gnome[MetrognomeCostTag] = required + 1;
        }

        // ETC_533 Mosh Pit: spend 3 Corpses and give the friendly minion Reborn.
        private static void MoshPitActivate(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target || target.Controller != c) return;
            if (!CorpseRules.TrySpend(c, 3, (IPlayable)s)) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_719e6"), (IPlayable)s, target);
            target[GameTag.HAS_BEEN_REBORN] = 0;
        }

        // ============================================================ THIRTEENTH WAVE HELPERS

        // ETC_209 Hardcore Cultist: Deal 2 damage to the chosen character, or to all enemies when Finale is active.
        private static void HardcoreCultist(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.RemainingMana == 0)
                new DamageTask(2, EntityType.ENEMIES).Process(g, c, s, t, stack);
            else if (t is ICharacter)
                new DamageTask(2, EntityType.TARGET).Process(g, c, s, t, stack);
        }

        // JAM_020 Tough Crowd: Outcast returns the targeted minion to its owner's hand.
        private static void ToughCrowd(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion target) return;
            if (!OutcastRules.PlayedFromEdge((IPlayable)s)) return;
            Generic.ReturnToHandFromEffect((IPlayable)s, target);
        }

        // ETC_428 Boneshredder: spend 5 Corpses to trigger and gain the Deathrattle of a random friendly minion that
        // died this game.
        private static void BoneshredderBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var deaths = g.HistoryFacts.Query.FriendlyDeathrattles(c.Id).ToArray();
            if (deaths.Length == 0) return;
            if (!CorpseRules.TrySpend(c, 5, (IPlayable)s)) return;
            var fact = deaths.Length == 1 ? deaths[0] : deaths[g.Random.Next(deaths.Length)];
            if (deaths.Length > 1) g.OnRandomHappened(true);
            Card definition = fact.Definition.ReadDefinition();
            if (definition == null) return;
            if (definition.Power?.DeathrattleTask is ISimpleTask triggered)
                g.TaskQueue.Enqueue(triggered, c, (IPlayable)s, null);
            Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_428e"), (IPlayable)s, (IPlayable)s, capturedCard: definition);
        }

        // ETC_329 Kangor, Dancing King: Deathrattle swaps Kangor with a minion from hand and gives that minion Lifesteal.
        private static void KangorDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Minion[] options = c.HandZone.OfType<Minion>().Where(m => !m.IsDead).ToArray();
            if (options.Length == 0) return;
            Minion pick = options.Length == 1 ? options[0] : options[g.Random.Next(options.Length)];
            if (options.Length > 1) g.OnRandomHappened(true);
            Generic.RemoveFromZone.Invoke(c, pick);
            Generic.SummonBlock.Invoke(g, pick, -1, (IPlayable)s);
            if (pick.Zone == c.BoardZone && !pick.IsDead)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_719e7"), (IPlayable)s, pick);
            IPlayable back = Entity.FromCard(c, Cards.FromId("ETC_329"), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.AddHandPhase(c, back);
        }

        // ============================================================ FIFTEENTH WAVE HELPERS

        private static void AddFreeSpiritBonus(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            c[HeroPowerArmorBonusTag] = c[HeroPowerArmorBonusTag] + 1;
        }

        private static void AddGroovyCatBonus(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            c[HeroPowerAttackBonusTag] = c[HeroPowerAttackBonusTag] + 1;
        }

        // ETC_084 Felstring Harp: replace incoming hero damage on the controller's turn with restoring 2 Health and lose
        // 1 Durability from the equipped weapon.
        private static void FelstringHarpPreDamage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var data = g.CurrentEventData;
            if (data == null || data.EventNumber <= 0) return;
            data.EventNumber = 0;
            new HealTask(2, EntityType.HERO).Process(g, c, s, null, stack);
            new DamageWeaponTask(false).Process(g, c, s, null, stack);
        }

        // ETC_103 Hipster: Discover a spell from the opponent's class that isn't in the opponent's deck.
        private static void HipsterBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c);
            Card[] candidates = pool.ClassOnly(c.Opponent.HeroClass)
                .Where(card => card.Type == CardType.SPELL
                    && !c.Opponent.DeckZone.Any(p => p.Card.IsSameCardAs(card))).ToArray();
            if (candidates.Length == 0) return;
            var ctx = new EffectContext(g, c.Id, s.Id);
            Card[] offers = ctx.SampleDistinct(candidates, 3);
            if (offers.Length > 0) ctx.Discover(offers, ChoiceAction.HAND);
        }

        // ============================================================ SEVENTEENTH WAVE HELPERS

        // ETC_349 Unpopular Has-Been: [OfflinePool] declaration for the shared Past 5-Cost minion pool, destination Summon.
        [OfflinePool("ETC_349", 91872)]
        internal static PoolRequirement[] DeclareUnpopularHasBeenPools() => new[]
        {
            new PoolRequirement("past-5-cost-minion", OfflinePoolDeclarations.PastFiveCostMinion(), new[] { "NEUTRAL" },
                destination: PoolDestination.Summon)
        };

        private static void UnpopularHasBeenDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            Card chosen = ctx.PickRandomCard(OfflinePoolDeclarations.PastFiveCostMinion(), recipeDbfId: 91872);
            if (chosen != null)
                ctx.Summon(chosen.Id, EffectContext.DeathrattlePosition(c, s));
        }

        // ETC_520 Kodohide Drumkit: Deathrattle deals 1 + Armor gains while equipped damage to all minions.
        private static void KodohideDrumkitDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int damage = 1 + s[ImprovementCountTag];
            new DamageTask(damage, EntityType.ALLMINIONS).Process(g, c, s, t, stack);
        }

        // ETC_395 DJ Manastorm: Battlecry sets every spell in hand to Cost (0) via the ETC_395e actor.
        private static void ManastormBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card mark = Cards.FromId("ETC_395e");
            foreach (Spell spell in c.HandZone.OfType<Spell>().ToArray())
                Generic.AddEnchantmentBlock(g, mark, (IPlayable)s, spell);
        }

        // ETC_395e trigger: after another discounted spell is cast, this in-hand spell costs (1) more.
        private static void ManastormDiscountedSpellCast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Enchantment mark || mark.Target is not IPlayable host) return;
            if (host.Zone != c.HandZone) return;
            IPlayable cast = g.CurrentEventData?.EventSource as IPlayable ?? t;
            if (cast == null || cast.Id == host.Id) return;
            new AddAuraEffect(Effects.AddCost(1), EntityType.TARGET).Process(g, c, s, host, stack);
        }

        // ============================================================ NINETEENTH WAVE HELPERS

        // ETC_423 Arcanite Ripper: Deathrattle summons a 1+counter / 1+counter Lifesteal Undead (ETC_423t Blighthead).
        private static void ArcaniteRipperDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            int stat = 1 + s[ImprovementCountTag];
            SummonCustomStatMinion(g, c, s, "ETC_423t", stat, stat);
        }

        // ETC_813 Jazz Bass: Deathrattle attaches 1+counter copies of the next-spell discount aura ETC_813e to the controller.
        private static void JazzBassDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int amount = 1 + s[ImprovementCountTag];
            Card slide = Cards.FromId("ETC_813e");
            for (int i = 0; i < amount; i++)
                Generic.AddEnchantmentBlock(g, slide, (IPlayable)s, c);
        }

        // ============================================================ TWENTIETH WAVE HELPERS

        // Restless "while this is alive" aura condition for the Fan enchantments ETC_107e/108e/109e: the enchanted
        // minion keeps the effect while it carries an enchantment of that id whose Creator is an unsilenced Fan still on
        // its controller's board. Once the Fan dies, is bounced to hand or silenced, AuraUpdate de-applies the effect.
        private static SelfCondition WhileAliveCondition(string enchantId)
        {
            Card expected = Cards.FromId(enchantId);
            return new SelfCondition(p => p is Minion target && target.AppliedEnchantments != null
                && target.AppliedEnchantments.Any(e => e.Card.IsSameCardAs(expected)
                    && e.Creator is Minion fan && fan.Zone == fan.Controller.BoardZone && !fan.IsSilenced));
        }
    }
}
