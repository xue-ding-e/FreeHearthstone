using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Adventures.DalaranHeist;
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
    /// Madness at the Darkmoon Faire (set 1466) batch: Neutral, Druid, Hunter, Mage, Paladin, Priest, Rogue,
    /// Shaman, Warlock, Warrior, Demon Hunter and the Darkmoon Races mini-set (YOP_*) printings whose effects map
    /// onto existing engine rules. Every registration asserts the pinned 37.2 catalog identity before installing
    /// its script and keeps the card out of the frozen legacy random pools (generation goes through the match pool
    /// of implemented cards). Corrupt, Dormant/Spellburst-only and deck-transformation cards are not part of this
    /// batch; only cards with complete executable effects are marked implemented.
    /// </summary>
    internal static class WildDarkmoonBatch
    {
        private const int DarkmoonFaire = 1466;
        // Printed Corrupt tags: CORRUPT (1524) marks a card that can still be upgraded in hand; CORRUPTED (1551)
        // marks the corrupted token. Only cards linked through CorruptNext take part in the batch's hand rule.
        private const GameTag CorruptTag = (GameTag)1524;
        private const GameTag CorruptedTag = (GameTag)1551;
        // Private per-entity tags (above the published range) for the round-12 trackers and Game Master's turn stamp.
        private const GameTag TrackerDrawn1 = (GameTag)34850;
        private const GameTag TrackerDrawn2 = (GameTag)34851;
        private const GameTag TrackerPlayed1 = (GameTag)34852;
        private const GameTag TrackerPlayed2 = (GameTag)34853;
        private const GameTag TrackerTurn = (GameTag)34854;
        private const GameTag SecretPlayedTurnTag = (GameTag)34855;
        private const GameTag SecretTriggeredCountTag = (GameTag)34856;
        private const GameTag ExpendableTurnTag = (GameTag)34880;
        private const GameTag ExpendableCountTag = (GameTag)34881;
        private const int ExpendableFirstIdBase = 34882;
        private const int ExpendableFirstDeadBase = 34889;
        private static readonly Dictionary<string, string> CorruptNext = new Dictionary<string, string>(StringComparer.Ordinal);

        // ---------------------------------------------------------------- Corrupt hand rule

        private static void LinkCorrupt(string baseId, string corruptedId) => CorruptNext[baseId] = corruptedId;

        /// <summary>
        /// The shared Darkmoon Faire Corrupt rule. Runs once for every committed play, after the played card left its
        /// controller's hand and with the cost captured before payment. Every card still in hand that is linked to a
        /// Corrupted token and costs strictly less than the played card upgrades in place through the shared
        /// ChangeEntity pipeline (same-type cards keep hand buffs; Felsteel Executioner crosses from Minion to the
        /// printed Weapon token). The hand is snapshotted, so each card upgrades at most once per play: Cascading
        /// Disaster advances one link per higher-cost play, and Horrendous Growth's corrupted token (endless) stays
        /// corrupted and gains +1/+1 instead of changing identity.
        /// </summary>
        internal static void OnCardPlayedWithCost(Controller controller, IPlayable played, int cost)
        {
            if (controller == null || played == null) return;
            Game game = controller.Game;
            if (game == null || game.State != State.RUNNING) return;
            // Special tail: BE_EVENT_104 records a strictly higher-Cost play committed while it was held in hand
            // (same pre-payment cost and hand snapshot as the Corrupt rule below).
            WildSpecialTailBatch.OnCardPlayedWithCost(controller, played, cost);
            if (CorruptNext.Count == 0) return;
            // Historical rules predate the DMF_102 and DMF_109 counters. In current games a consumer
            // can be generated after a Secret was played or revealed, so track even without one in hand.
            if (played.Card.IsSecret && played.Controller == controller && game.TracksBranchAndSecretHistory)
                controller.NativeTags[SecretPlayedTurnTag] = game.Turn;
            foreach (var card in controller.HandZone.GetAll().ToArray())
            {
                if (!CorruptNext.TryGetValue(card.Card.Id, out string nextId)) continue;
                if (cost <= card.Cost) continue;
                if (card.Card.Id == "DMF_124t")
                {
                    // Horrendous Growth, endlessly corrupted: each further higher-cost play adds +1/+1.
                    if (card is Minion growth)
                    {
                        growth.AttackDamage += 1;
                        growth.BaseHealth += 1;
                    }
                    continue;
                }
                Card next = Cards.FromId(nextId);
                if (next == null) continue;
                // Same-type hand transforms keep the cached printed stats of the old body; the corrupted token's
                // printed Attack/Health difference is applied on top so the upgraded card shows its own stats while
                // any hand buffs/enchantments stay intact. Cross-type upgrades (Minion -> Weapon) build a fresh entity.
                Card oldCard = card.Card;
                bool sameMinion = oldCard.Type == CardType.MINION && next.Type == CardType.MINION && card is Minion;
                int atk = sameMinion ? ((Minion)card).AttackDamage : 0;
                int hp = sameMinion ? ((Minion)card).BaseHealth : 0;
                IPlayable upgraded = Generic.ChangeEntityBlock(controller, card, next, false);
                if (sameMinion && upgraded is Minion minion)
                {
                    minion.AttackDamage = atk + (next.ATK - oldCard.ATK);
                    minion.BaseHealth = hp + (next.Health - oldCard.Health);
                }
            }
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            CorruptNext.Clear();
            void Add(int dbf, string id, Action<Card> configure = null)
            {
                register(dbf, id, card =>
                {
                    if (card.Id != id || card.AssetId != dbf || (int)card.Set != DarkmoonFaire)
                        throw new InvalidOperationException("Unexpected printed identity: " + id);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            CompleteMoon.Apply(Add, LinkCorrupt);

            // ============================================================ DRUID

            // DMF_057 Lunar Eclipse - 2-mana Druid Common spell:
            // Deal $3 damage to a minion. Your next spell this turn costs (2) less.
            // The printed one-turn enchantment DMF_057o carries a HAND aura that discounts spells by (2) and is
            // consumed by the next spell cast (RemoveTrigger) or at turn end (TAG_ONE_TURN_EFFECT on the card).
            Add(61449, "DMF_057", card =>
            {
                if (card.Name != "Lunar Eclipse" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.DRUID || card.Rarity != Rarity.COMMON || !card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_057");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, spellDmg: true),
                        new AddEnchantmentTask("DMF_057o", EntityType.CONTROLLER))
                };
            });
            Add(61457, "DMF_057o", card =>
            {
                if (card.Name != "Lunar Empowerment" || card.Type != CardType.ENCHANTMENT ||
                    card.Class != CardClass.DRUID || card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_057o");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        Condition = SelfCondition.IsSpell,
                        RemoveTrigger = (TriggerType.CAST_SPELL, null)
                    }
                };
            });

            // DMF_065 Banana Vendor - 3-mana 2/4 Neutral: Battlecry: Add 2 Bananas to each player's hand.
            Add(61616, "DMF_065", card =>
            {
                if (card.Name != "Banana Vendor" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 4 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_065");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddCardTo("DMF_065t", EntityType.HAND, 2),
                        new AddCardTo("DMF_065t", EntityType.OP_HAND, 2))
                };
            });
            // DMF_065t Bananas - 1-mana Neutral spell token: Give a minion +1/+1.
            Add(61617, "DMF_065t", card =>
            {
                if (card.Name != "Bananas" || card.Type != CardType.SPELL || card.Cost != 1 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_065t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DMF_065e", EntityType.TARGET) };
            });
            Add(61618, "DMF_065e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // DMF_066 Knife Vendor - 4-mana 3/4 Neutral: Battlecry: Deal 4 damage to each hero.
            Add(61620, "DMF_066", card =>
            {
                if (card.Name != "Knife Vendor" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 3 || card.Health != 4 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_066");
                card.Power = new Power { PowerTask = new DamageTask(4, EntityType.HEROES) };
            });

            // DMF_070 Darkmoon Rabbit - 10-mana 1/1 Beast, Rush, Poisonous:
            // Also damages the minions next to whomever this attacks. The printed Rush/Poisonous keywords are native;
            // the cleave is the shared CombatRules.Cleave tag used by Flamereaper-style attacks.
            Add(61629, "DMF_070", card =>
            {
                if (card.Name != "Darkmoon Rabbit" || card.Type != CardType.MINION || card.Cost != 10 ||
                    card.ATK != 1 || card.Health != 1 || card.Rarity != Rarity.EPIC || !card.Collectible ||
                    !card.Rush || !card.Poisonous || !card.IsRace(Race.BEAST))
                    throw new InvalidOperationException("Unexpected printed card: DMF_070");
                card.Tags[CombatRules.Cleave] = 1;
            });

            // DMF_071 Tenwu of the Red Smoke - 2-mana 3/2 Rogue Legendary:
            // Battlecry: Return a friendly minion to your hand. It costs (1) this turn.
            Add(61635, "DMF_071", card =>
            {
                if (card.Name != "Tenwu of the Red Smoke" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || card.Class != CardClass.ROGUE || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_071");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion minion) || minion.IsDead || minion.Zone != c.BoardZone) return;
                        if (!Generic.ReturnToHandFromEffect((IPlayable)s, minion)) return;
                        // The returned entity is now a hand card: attach the printed one-turn "(1)" cost enchantment.
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_071e"), (IPlayable)s, minion);
                    })
                };
            });
            Add(61634, "DMF_071e", card =>
            {
                if (card.Name != "Fired Up" || card.Type != CardType.ENCHANTMENT || card[GameTag.TAG_ONE_TURN_EFFECT] != 0)
                    throw new InvalidOperationException("Unexpected printed card: DMF_071e");
                // The printed enchantment has no TAG_ONE_TURN_EFFECT, but the text is "Costs (1) this turn": the
                // one-turn flag on the enchant makes the cost binding expire at end of turn.
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) { IsOneTurnEffect = true } };
            });

            // DMF_079 Inconspicuous Rider - 3-mana 2/2 Neutral: Battlecry: Cast a Secret from your deck.
            // The shared PutSecretFromDeck moves one random unique Secret from the deck into the Secret zone and
            // activates its trigger, the same pipeline the engine uses for "put a Secret from your deck into play".
            Add(61672, "DMF_079", card =>
            {
                if (card.Name != "Inconspicuous Rider" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 2 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_079");
                card.Power = new Power { PowerTask = ComplexTask.PutSecretFromDeck };
            });

            // DMF_084 Jewel of N'Zoth - 8-mana Hunter Epic spell:
            // Summon three friendly Deathrattle minions that died this game.
            // The shared death history picks up to three distinct recorded friendly Deathrattle deaths at random and
            // resummons each through the recorded-death pipeline (buffs/Deathrattle state preserved like N'Zoth).
            Add(61690, "DMF_084", card =>
            {
                if (card.Name != "Jewel of N'Zoth" || card.Type != CardType.SPELL || card.Cost != 8 ||
                    card.Class != CardClass.HUNTER || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_084");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var deaths = ComplexTask.PickDeathrattles(c, 3);
                        foreach (var death in deaths)
                        {
                            if (c.BoardZone.IsFull) break;
                            ComplexTask.SummonRecordedDeath(c, s, death);
                        }
                    })
                };
            });

            // DMF_085 Darkmoon Tonk - 7-mana 8/5 Hunter Rare Beast, Deathrattle:
            // Fire four missiles at random enemies that deal 2 damage each.
            // Each missile is an independent random enemy hit (hero or minion) queued through the same EnqueueTask
            // pipeline as other "fire N missiles" deathrattles.
            Add(61699, "DMF_085", card =>
            {
                if (card.Name != "Darkmoon Tonk" || card.Type != CardType.MINION || card.Cost != 7 ||
                    card.ATK != 8 || card.Health != 5 || card.Class != CardClass.HUNTER || !card.IsRace(Race.MECHANICAL))
                    throw new InvalidOperationException("Unexpected printed card: DMF_085");
                card.Power = new Power
                {
                    DeathrattleTask = new EnqueueTask(4, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2))
                };
            });

            // DMF_086 Petting Zoo - 3-mana Hunter Rare spell:
            // Summon a 3/3 Strider. Repeat for each Secret you control.
            Add(61700, "DMF_086", card =>
            {
                if (card.Name != "Petting Zoo" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.HUNTER || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_086");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = 1 + c.SecretZone.Count;
                        new SummonTask("DMF_086e", count).Process(g, c, s, t, stack);
                    })
                };
            });
            Add(61701, "DMF_086e", card =>
            {
                if (card.Name != "Darkmoon Strider" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 3 || !card.IsRace(Race.BEAST) || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_086e");
            });

            // ============================================================ NEUTRAL

            // DMF_091 Wriggling Horror - 2-mana 2/1 Neutral: Battlecry: Give adjacent minions +1/+1.
            Add(61898, "DMF_091", card =>
            {
                if (card.Name != "Wriggling Horror" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 1 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_091");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var neighbors = new TaskStack();
                        new IncludeAdjacentTask(EntityType.SOURCE).Process(g, c, s, t, neighbors);
                        new AddEnchantmentTask("DMF_091e2", EntityType.STACK).Process(g, c, s, t, neighbors);
                    })
                };
            });
            Add(62046, "DMF_091e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // DMF_100 Confection Cyclone - 2-mana 3/2 Mage Elemental:
            // Battlecry: Add two 1/2 Sugar Elementals to your hand.
            Add(61176, "DMF_100", card =>
            {
                if (card.Name != "Confection Cyclone" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || card.Class != CardClass.MAGE || !card.IsRace(Race.ELEMENTAL))
                    throw new InvalidOperationException("Unexpected printed card: DMF_100");
                card.Power = new Power { PowerTask = new AddCardTo("DMF_100t", EntityType.HAND, 2) };
            });
            Add(61583, "DMF_100t", card =>
            {
                if (card.Name != "Sugar Elemental" || card.Type != CardType.MINION || card.Cost != 1 ||
                    card.ATK != 1 || card.Health != 2 || !card.IsRace(Race.ELEMENTAL) || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_100t");
            });

            // DMF_103 Mask of C'Thun - 7-mana Mage Rare spell:
            // Deal $10 damage randomly split among all enemies.
            // Same split-damage recipe as Timepiece of Horror / Volcano: ten 1-damage hits on random enemies, each
            // enemy hit resolving before the next; Spell Damage adds one extra 1-damage hit.
            Add(61179, "DMF_103", card =>
            {
                if (card.Name != "Mask of C'Thun" || card.Type != CardType.SPELL || card.Cost != 7 ||
                    card.Class != CardClass.MAGE || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_103");
                card.Power = new Power
                {
                    PowerTask = SplitHits.Inline(10, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1),
                        deathProcessing: false, spellDmg: true)
                };
            });

            // DMF_104 Grand Finale - 8-mana Mage Epic spell:
            // Summon an 8/8 Elemental. Repeat for each Elemental you played last turn.
            Add(61180, "DMF_104", card =>
            {
                if (card.Name != "Grand Finale" || card.Type != CardType.SPELL || card.Cost != 8 ||
                    card.Class != CardClass.MAGE || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_104");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = 1 + c.NumElementalsPlayedLastTurn;
                        new SummonTask("DMF_104t", count).Process(g, c, s, t, stack);
                    })
                };
            });
            Add(61695, "DMF_104t", card =>
            {
                if (card.Name != "Exploding Sparkler" || card.Type != CardType.MINION || card.Cost != 8 ||
                    card.ATK != 8 || card.Health != 8 || !card.IsRace(Race.ELEMENTAL) || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_104t");
            });

            // DMF_110 Fire Breather - 4-mana 4/3 Warlock Demon:
            // Battlecry: Deal 2 damage to all minions except Demons.
            // Fixed damage (plain "2", no Spell Damage); Demons (including all-type minions) are filtered out.
            Add(61202, "DMF_110", card =>
            {
                if (card.Name != "Fire Breather" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 4 || card.Health != 3 || card.Class != CardClass.WARLOCK || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed card: DMF_110");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new IncludeTask(EntityType.ALLMINIONS),
                        new FilterStackTask(SelfCondition.IsNotRace(Race.DEMON)),
                        new DamageTask(2, EntityType.STACK))
                };
            });

            // DMF_115 Revenant Rascal - 3-mana 3/3 Warlock Rare:
            // Battlecry: Destroy a Mana Crystal for each player.
            // ManaCrystalEmptyTask passes its amount straight to ChangeManaCrystal(c, amount, fill:false): a negative
            // amount destroys crystals, a positive one gains an empty crystal.
            Add(61207, "DMF_115", card =>
            {
                if (card.Name != "Revenant Rascal" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 3 || card.Class != CardClass.WARLOCK || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_115");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new ManaCrystalEmptyTask(-1),
                        new ManaCrystalEmptyTask(-1, opponent: true))
                };
            });

            // DMF_119 Wicked Whispers - 1-mana Warlock Rare spell:
            // Discard your lowest Cost card. Give your minions +1/+1.
            Add(61648, "DMF_119", card =>
            {
                if (card.Name != "Wicked Whispers" || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.WARLOCK || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_119");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.DiscardLowestCostCard,
                        new AddEnchantmentTask("DMF_119e", EntityType.MINIONS))
                };
            });
            Add(61883, "DMF_119e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // DMF_120 Nazmani Bloodweaver - 3-mana 2/5 Priest Rare:
            // After you cast a spell, reduce the Cost of a random card in your hand by (1).
            // AFTER_CAST with TriggerSource.FRIENDLY fires once per friendly spell after the spell left hand; a random
            // card still in hand receives the permanent printed DMF_120e2 "-1 Cost" enchantment.
            Add(61642, "DMF_120", card =>
            {
                if (card.Name != "Nazmani Bloodweaver" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 5 || card.Class != CardClass.PRIEST || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_120");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var hand = c.HandZone.GetAll().ToArray();
                            if (hand.Length == 0) return;
                            int pick = hand.Length == 1 ? 0 : g.Random.Next(hand.Length);
                            if (hand.Length > 1) g.OnRandomHappened(true);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_120e2"), (IPlayable)s, hand[pick]);
                        })
                    }
                };
            });
            Add(63483, "DMF_120e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // DMF_121 Fortune Teller - 5-mana 3/3 Priest Common with Taunt:
            // Battlecry: Gain +1/+1 for each spell in your hand.
            // The Taunt is printed; the Battlecry counts the spells still in hand when it resolves and applies the
            // printed +1/+1 enchantment once per spell.
            Add(61643, "DMF_121", card =>
            {
                if (card.Name != "Fortune Teller" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 3 || card.Health != 3 || card.Class != CardClass.PRIEST || !card.Taunt)
                    throw new InvalidOperationException("Unexpected printed card: DMF_121");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int spells = c.HandZone.GetAll().Count(p => p.Card.Type == CardType.SPELL);
                        for (int i = 0; i < spells; i++)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_121e2"), (IPlayable)s, (IPlayable)s);
                    })
                };
            });
            Add(62100, "DMF_121e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // DMF_189 Costumed Entertainer - 2-mana 1/2 Neutral:
            // Battlecry: Give a random minion in your hand +2/+2.
            Add(61297, "DMF_189", card =>
            {
                if (card.Name != "Costumed Entertainer" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 1 || card.Health != 2 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_189");
                card.Power = new Power { PowerTask = ComplexTask.BuffRandomMinion(EntityType.HAND, "DMF_189e") };
            });
            Add(62110, "DMF_189e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });

            // DMF_191 Showstopper - 2-mana 3/2 Neutral: Deathrattle: Silence all minions.
            Add(61299, "DMF_191", card =>
            {
                if (card.Name != "Showstopper" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_191");
                card.Power = new Power { DeathrattleTask = new SilenceTask(EntityType.ALLMINIONS) };
            });

            // DMF_194 Redscale Dragontamer - 2-mana 2/3 Paladin Common:
            // Deathrattle: Draw a Dragon. A random Dragon is drawn from the actual deck; an empty or Dragon-less
            // deck draws nothing (the deck is not searched beyond the matching cards).
            Add(61305, "DMF_194", card =>
            {
                if (card.Name != "Redscale Dragontamer" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 3 || card.Class != CardClass.PALADIN)
                    throw new InvalidOperationException("Unexpected printed card: DMF_194");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.DrawFromDeck(1, new SelfCondition(p => p.Card.IsRace(Race.DRAGON)))
                };
            });

            // DMF_202 Derailed Coaster - 5-mana 3/2 Neutral Rare:
            // Battlecry: Summon a 1/1 Rider with Rush for each minion in your hand.
            // The count is read after the Coaster left hand; SummonTask stops naturally at a full board.
            Add(60892, "DMF_202", card =>
            {
                if (card.Name != "Derailed Coaster" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 3 || card.Health != 2 || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_202");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = c.HandZone.GetAll().Count(p => p.Card.Type == CardType.MINION);
                        if (count > 0) new SummonTask("DMF_523t", count).Process(g, c, s, t, stack);
                    })
                };
            });

            // DMF_219 Relentless Pursuit - 3-mana Demon Hunter Common spell:
            // Give your hero +4 Attack and Immune this turn.
            Add(61125, "DMF_219", card =>
            {
                if (card.Name != "Relentless Pursuit" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_219");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DMF_219e", EntityType.HERO) };
            });
            Add(62073, "DMF_219e", card =>
            {
                if (card.Name != "Out for Blood" || card.Type != CardType.ENCHANTMENT ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_219e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(4), Effects.Immune) { IsOneTurnEffect = true }
                };
            });

            // DMF_221 Felscream Blast - 1-mana Demon Hunter Common spell with Lifesteal:
            // Deal $1 damage to a minion and its neighbors. The neighbors are snapshotted before damage, then the
            // target and each captured neighbor take spell-damage-scaled 1; the printed Lifesteal heals for it all.
            Add(61127, "DMF_221", card =>
            {
                if (card.Name != "Felscream Blast" || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON || !card.LifeSteal)
                    throw new InvalidOperationException("Unexpected printed card: DMF_221");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion centre) || centre.IsDead || centre.Zone?.Type != Zone.PLAY) return;
                        var neighbors = new TaskStack();
                        new IncludeAdjacentTask(EntityType.TARGET).Process(g, c, s, t, neighbors);
                        new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        new DamageTask(1, EntityType.STACK, spellDmg: true).Process(g, c, s, t, neighbors);
                    })
                };
            });

            // DMF_226 Bladed Lady - 6-mana 6/6 Demon Hunter Rare with Rush: Costs (1) if your hero has 6 or more
            // Attack. An adaptive SET cost aura applies (1) while the controller's hero has 6+ Attack and otherwise
            // leaves the printed (6).
            Add(61132, "DMF_226", card =>
            {
                if (card.Name != "Bladed Lady" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 6 || card.Health != 6 || card.Class != CardClass.DEMONHUNTER || !card.Rush)
                    throw new InvalidOperationException("Unexpected printed card: DMF_226");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                        new SelfCondition(p => p.Controller.Hero.AttackDamage >= 6))
                };
            });

            // DMF_231 Zai, the Incredible - 5-mana 6/4 Demon Hunter Legendary:
            // Battlecry: Copy the left- and right-most cards in your hand.
            // The hand is snapshotted after Zai left it; the left-most and right-most cards are each copied (with
            // their enchantments and buffs) into the hand. With a single card it is both ends and is copied twice.
            Add(61137, "DMF_231", card =>
            {
                if (card.Name != "Zai, the Incredible" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 6 || card.Health != 4 || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_231");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var hand = c.HandZone.GetAll().ToArray();
                        if (hand.Length == 0) return;
                        var left = hand[0];
                        var right = hand[hand.Length - 1];
                        Generic.Copy(c, (IPlayable)s, left, Zone.HAND);
                        Generic.Copy(c, (IPlayable)s, right, Zone.HAND);
                    })
                };
            });

            // DMF_235 Balloon Merchant - 4-mana 3/5 Paladin Rare:
            // Battlecry: Give your Silver Hand Recruits +1 Attack and Divine Shield.
            Add(61186, "DMF_235", card =>
            {
                if (card.Name != "Balloon Merchant" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 3 || card.Health != 5 || card.Class != CardClass.PALADIN || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_235");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new IncludeTask(EntityType.MINIONS),
                        new FilterStackTask(SelfCondition.IsSilverHandRecruit),
                        new AddEnchantmentTask("DMF_235e", EntityType.STACK),
                        new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.STACK))
                };
            });
            Add(61194, "DMF_235e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // DMF_237 Carnival Barker - 3-mana 3/2 Paladin Rare:
            // Whenever you summon a 1-Health minion, give it +1/+2.
            // AFTER_SUMMON sees every friendly minion entering play (except the Barker itself, only after it is in
            // play); the event source is the summoned minion, whose Health on entry must be exactly 1.
            Add(61188, "DMF_237", card =>
            {
                if (card.Name != "Carnival Barker" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 2 || card.Class != CardClass.PALADIN || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_237");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = new SelfCondition(p => p is Minion m && m.Health == 1),
                        SingleTask = new AddEnchantmentTask("DMF_237e", EntityType.TARGET)
                    }
                };
            });
            Add(61704, "DMF_237e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });

            // DMF_238 Hammer of the Naaru - 6-mana 3/3 Paladin Rare weapon:
            // Battlecry: Summon a 6/6 Holy Elemental with Taunt. The token's Taunt is printed.
            Add(61189, "DMF_238", card =>
            {
                if (card.Name != "Hammer of the Naaru" || card.Type != CardType.WEAPON || card.Cost != 6 ||
                    card.ATK != 3 || card.Health != 3 || card.Class != CardClass.PALADIN || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_238");
                card.Power = new Power { PowerTask = new SummonTask("DMF_238t") };
            });
            Add(62190, "DMF_238t", card =>
            {
                if (card.Name != "Holy Elemental" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 6 || card.Health != 6 || !card.Taunt || !card.IsRace(Race.ELEMENTAL) || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_238t");
            });

            // DMF_240 Lothraxion the Redeemed - 5-mana 5/5 Paladin Legendary:
            // Battlecry: For the rest of the game, after you summon a Silver Hand Recruit, give it Divine Shield.
            // Same player-bound perpetual trigger as Pursuit of Justice (CS3_029): the printed DMF_240e player
            // enchantment listens to friendly AFTER_SUMMON events and grants Divine Shield to each new Recruit.
            Add(61191, "DMF_240", card =>
            {
                if (card.Name != "Lothraxion the Redeemed" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 5 || card.Health != 5 || card.Class != CardClass.PALADIN ||
                    card.Rarity != Rarity.LEGENDARY || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed card: DMF_240");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DMF_240e", EntityType.CONTROLLER) };
            });
            Add(61200, "DMF_240e", card =>
            {
                if (card.Name != "Lothraxion's Power" || card.Type != CardType.ENCHANTMENT || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_240e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = SelfCondition.IsSilverHandRecruit,
                        SingleTask = ComplexTask.DivineShield(EntityType.TARGET)
                    }
                };
            });

            // ============================================================ WARRIOR

            // DMF_520 Parade Leader - 2-mana 2/3 Neutral:
            // After you summon a Rush minion, give it +2 Attack.
            Add(61235, "DMF_520", card =>
            {
                if (card.Name != "Parade Leader" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 3 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_520");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = SelfCondition.HasRush,
                        SingleTask = new AddEnchantmentTask("DMF_520e", EntityType.TARGET)
                    }
                };
            });
            Add(61236, "DMF_520e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // DMF_521 Sword Eater - 4-mana 2/5 Warrior Common Pirate with Taunt:
            // Battlecry: Equip a 3/2 Sword. The token DMF_521t is the printed 3/2 weapon.
            Add(61237, "DMF_521", card =>
            {
                if (card.Name != "Sword Eater" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 2 || card.Health != 5 || card.Class != CardClass.WARRIOR || !card.Taunt)
                    throw new InvalidOperationException("Unexpected printed card: DMF_521");
                card.Power = new Power { PowerTask = new WeaponTask("DMF_521t") };
            });
            Add(62240, "DMF_521t", card =>
            {
                if (card.Name != "Jawbreaker" || card.Type != CardType.WEAPON || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 2 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_521t");
            });

            // DMF_522 Minefield - 2-mana Warrior Common spell:
            // Deal $5 damage randomly split among all minions.
            // Same split-damage recipe as Volcano: five 1-damage hits on random minions; Spell Damage adds hits.
            Add(61238, "DMF_522", card =>
            {
                if (card.Name != "Minefield" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.WARRIOR || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_522");
                card.Power = new Power
                {
                    PowerTask = SplitHits.Inline(5, ComplexTask.DamageRandomTargets(1, EntityType.ALLMINIONS, 1),
                        deathProcessing: false, spellDmg: true)
                };
            });

            // DMF_523 Bumper Car - 2-mana 1/3 Warrior Rare Mech with Rush:
            // Deathrattle: Add two 1/1 Riders with Rush to your hand.
            Add(61242, "DMF_523", card =>
            {
                if (card.Name != "Bumper Car" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 1 || card.Health != 3 || card.Class != CardClass.WARRIOR || !card.Rush)
                    throw new InvalidOperationException("Unexpected printed card: DMF_523");
                card.Power = new Power { DeathrattleTask = new AddCardTo("DMF_523t", EntityType.HAND, 2) };
            });
            // DMF_523t Darkmoon Rider - 1-mana 1/1 Neutral token with Rush (Rush is printed). Shared by Bumper Car
            // and Derailed Coaster (DMF_202).
            Add(61243, "DMF_523t", card =>
            {
                if (card.Name != "Darkmoon Rider" || card.Type != CardType.MINION || card.Cost != 1 ||
                    card.ATK != 1 || card.Health != 1 || !card.Rush || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_523t");
            });

            // DMF_525 Ringmaster Whatley - 5-mana 3/5 Warrior Legendary:
            // Battlecry: Draw a Mech, Dragon, and Pirate.
            // The shared DrawOneFromEachCategory picks at most one card per type, preferring choices that still leave
            // later types fillable; each category draws from the actual deck.
            Add(61248, "DMF_525", card =>
            {
                if (card.Name != "Ringmaster Whatley" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 3 || card.Health != 5 || card.Class != CardClass.WARRIOR || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_525");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.DrawOneFromEachCategory(
                        new SelfCondition(p => p.Card.IsRace(Race.MECHANICAL)),
                        new SelfCondition(p => p.Card.IsRace(Race.DRAGON)),
                        new SelfCondition(p => p.Card.IsRace(Race.PIRATE)))
                };
            });

            // DMF_528 Tent Trasher - 5-mana 5/5 Warrior Rare Dragon with Rush:
            // Costs (1) less for each friendly minion with a unique minion type.
            // The shared Menagerie count gives the number of distinct minion types represented on the friendly board
            // (multi-type minions fill one type each); the adaptive cost subtracts that count, floored at 0.
            Add(61252, "DMF_528", card =>
            {
                if (card.Name != "Tent Trasher" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 5 || card.Health != 5 || card.Class != CardClass.WARRIOR || !card.Rush)
                    throw new InvalidOperationException("Unexpected printed card: DMF_528");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => MenagerieMug.DifferentTypes(p.Controller))
                };
            });

            // DMF_529 E.T.C., God of Metal - 2-mana 1/4 Warrior Legendary:
            // After a friendly Rush minion attacks, deal 2 damage to the enemy hero.
            // AFTER_ATTACK with TriggerSource.MINIONS fires for friendly attackers; the event source keeps its Rush
            // keyword at trigger time, and the fixed 2 damage goes to the opponent's hero.
            Add(61262, "DMF_529", card =>
            {
                if (card.Name != "E.T.C., God of Metal" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 1 || card.Health != 4 || card.Class != CardClass.WARRIOR || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_529");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = SelfCondition.HasRush,
                        SingleTask = new DamageTask(2, EntityType.OP_HERO)
                    }
                };
            });

            // DMF_530 Feat of Strength - 3-mana Warrior Rare spell:
            // Give a random Taunt minion in your hand +5/+5.
            Add(61263, "DMF_530", card =>
            {
                if (card.Name != "Feat of Strength" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.WARRIOR || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_530");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.BuffRandomMinion(EntityType.HAND, "DMF_530e", SelfCondition.HasTaunt)
                };
            });
            Add(63566, "DMF_530e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(5), Effects.Health_N(5)) });

            // DMF_531 Stage Hand - 2-mana 3/2 Warrior Common Mech:
            // Battlecry: Give a random minion in your hand +1/+1.
            Add(61426, "DMF_531", card =>
            {
                if (card.Name != "Stage Hand" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || card.Class != CardClass.WARRIOR || !card.IsRace(Race.MECHANICAL))
                    throw new InvalidOperationException("Unexpected printed card: DMF_531");
                card.Power = new Power { PowerTask = ComplexTask.BuffRandomMinion(EntityType.HAND, "DMF_531e") };
            });
            Add(63160, "DMF_531e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // DMF_532 Circus Amalgam - 4-mana 4/5 Neutral Common with Taunt and all minion types.
            // Both Taunt and the printed CARDRACE=ALL (26) are native: no script is needed beyond the keyword check.
            Add(61428, "DMF_532", card =>
            {
                if (card.Name != "Circus Amalgam" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 4 || card.Health != 5 || card.Rarity != Rarity.COMMON ||
                    !card.Taunt || !card.IsRace(Race.ALL))
                    throw new InvalidOperationException("Unexpected printed card: DMF_532");
            });

            // DMF_533 Ring Matron - 6-mana 6/4 Warlock Common Demon with Taunt:
            // Deathrattle: Summon two 3/2 Imps.
            Add(61884, "DMF_533", card =>
            {
                if (card.Name != "Ring Matron" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 6 || card.Health != 4 || card.Class != CardClass.WARLOCK || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed card: DMF_533");
                card.Power = new Power { DeathrattleTask = new SummonTask("DMF_533t", 2) };
            });
            Add(63273, "DMF_533t", card =>
            {
                if (card.Name != "Fiery Imp" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || !card.IsRace(Race.DEMON) || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_533t");
            });

            // ============================================================ SHAMAN

            // DMF_702 Stormstrike - 3-mana Shaman Common spell:
            // Deal $3 damage to a minion. Give your hero +3 Attack this turn.
            Add(61224, "DMF_702", card =>
            {
                if (card.Name != "Stormstrike" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.SHAMAN || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_702");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, spellDmg: true),
                        new AddEnchantmentTask("DMF_702e", EntityType.HERO))
                };
            });
            Add(61232, "DMF_702e", card =>
            {
                if (card.Name != "Stormstrike" || card.Type != CardType.ENCHANTMENT ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_702e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true }
                };
            });

            // DMF_704 Cagematch Custodian - 2-mana 2/2 Shaman Common Elemental:
            // Battlecry: Draw a weapon. A random weapon is drawn from the actual deck; no weapon means no draw.
            Add(61226, "DMF_704", card =>
            {
                if (card.Name != "Cagematch Custodian" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 2 || card.Class != CardClass.SHAMAN || !card.IsRace(Race.ELEMENTAL))
                    throw new InvalidOperationException("Unexpected printed card: DMF_704");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.DrawFromDeck(1, new SelfCondition(p => p.Card.Type == CardType.WEAPON))
                };
            });

            // DMF_705 Whack-A-Gnoll Hammer - 3-mana 3/2 Shaman Rare weapon:
            // After your hero attacks, give a random friendly minion +1/+1.
            Add(61227, "DMF_705", card =>
            {
                if (card.Name != "Whack-A-Gnoll Hammer" || card.Type != CardType.WEAPON || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 2 || card.Class != CardClass.SHAMAN || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_705");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = ComplexTask.BuffRandomMinion(EntityType.MINIONS, "DMF_705e")
                    }
                };
            });
            Add(63225, "DMF_705e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // DMF_706 Deathmatch Pavilion - 2-mana Shaman Epic spell:
            // Summon a 3/2 Duelist. If your hero attacked this turn, summon another.
            Add(61228, "DMF_706", card =>
            {
                if (card.Name != "Deathmatch Pavilion" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.SHAMAN || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_706");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        new SummonTask("DMF_706t").Process(g, c, s, t, stack);
                        if (SelfCondition.HasMyHeroAttackedThisTurn.Eval((IPlayable)s))
                            new SummonTask("DMF_706t").Process(g, c, s, t, stack);
                    })
                };
            });
            Add(63226, "DMF_706t", card =>
            {
                if (card.Name != "Pavilion Duelist" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_706t");
            });

            // DMF_709 Grand Totem Eys'or - 3-mana 0/4 Shaman Legendary Totem:
            // At the end of your turn, give +1/+1 to all other Totems in your hand, deck and battlefield.
            // The trigger runs at the controller's turn end; self is excluded, every other Totem (including all-type
            // minions) in all three zones receives the printed +1/+1 enchantment.
            Add(61663, "DMF_709", card =>
            {
                if (card.Name != "Grand Totem Eys'or" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 0 || card.Health != 4 || card.Class != CardClass.SHAMAN || !card.IsRace(Race.TOTEM))
                    throw new InvalidOperationException("Unexpected printed card: DMF_709");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var targets = new List<IPlayable>();
                            targets.AddRange(c.BoardZone.Interactable.Where(m => m.Id != s.Id && m.Card.IsRace(Race.TOTEM)));
                            targets.AddRange(c.HandZone.GetAll().Where(p => p.Card.IsRace(Race.TOTEM)));
                            targets.AddRange(c.DeckZone.GetAll().Where(p => p.Card.IsRace(Race.TOTEM)));
                            var enchant = Cards.FromId("DMF_709e");
                            foreach (var p in targets) Generic.AddEnchantmentBlock(g, enchant, (IPlayable)s, p);
                        })
                    }
                };
            });
            Add(61664, "DMF_709e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // ============================================================ DRUID SPELLS

            // DMF_732 Cenarion Ward - 8-mana Druid Rare spell:
            // Gain 8 Armor. Summon a random 8-Cost minion.
            Add(61604, "DMF_732", card =>
            {
                if (card.Name != "Cenarion Ward" || card.Type != CardType.SPELL || card.Cost != 8 ||
                    card.Class != CardClass.DRUID || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_732");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new ArmorTask(8),
                        ComplexTask.SummonRandomMinion(GameTag.COST, 8))
                };
            });

            // DMF_733 Kiri, Chosen of Elune - 3-mana 2/2 Druid Legendary:
            // Battlecry: Add a Solar Eclipse and Lunar Eclipse to your hand.
            // The two printed spell cards are generated as real hand cards (DMF_058 is scripted by the existing
            // Solar Eclipse module; DMF_057 is scripted above), each usable independently.
            Add(61605, "DMF_733", card =>
            {
                if (card.Name != "Kiri, Chosen of Elune" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 2 || card.Class != CardClass.DRUID || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_733");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddCardTo("DMF_058", EntityType.HAND),
                        new AddCardTo("DMF_057", EntityType.HAND))
                };
            });

            // ============================================================ PRIEST

            // DMF_053 Blood of G'huun - 9-mana 8/8 Priest Epic Elemental with Taunt:
            // At the end of your turn, summon a 5/5 copy of a minion in your deck.
            // The end-step trigger copies one random minion from the actual deck through the shared Copy pipeline
            // (deck enchantments included) and sets the copy's Attack and Health to 5/5 before it enters play.
            Add(61434, "DMF_053", card =>
            {
                if (card.Name != "Blood of G'huun" || card.Type != CardType.MINION || card.Cost != 9 ||
                    card.ATK != 8 || card.Health != 8 || card.Class != CardClass.PRIEST ||
                    card.Rarity != Rarity.EPIC || !card.Taunt || !card.IsRace(Race.ELEMENTAL))
                    throw new InvalidOperationException("Unexpected printed card: DMF_053");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) => SummonDeckCopy(g, c, s, 5))
                    }
                };
            });
            Add(62043, "DMF_053e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(5), Effects.SetMaxHealth(5)) });

            // DMF_055 Idol of Y'Shaarj - 8-mana Priest Epic spell:
            // Summon a 10/10 copy of a minion in your deck.
            Add(61436, "DMF_055", card =>
            {
                if (card.Name != "Idol of Y'Shaarj" || card.Type != CardType.SPELL || card.Cost != 8 ||
                    card.Class != CardClass.PRIEST || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_055");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => SummonDeckCopy(g, c, s, 10))
                };
            });
            Add(62044, "DMF_055e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(10), Effects.SetMaxHealth(10)) });

            // DMF_060 Umbral Owl - 7-mana 4/4 Druid Rare Beast with Rush:
            // Costs (1) less for each spell you've cast this game. Completed own Player/Repeat casts count (the same
            // history rule as Ravenous Felfisher); countered or opponent casts do not.
            Add(61461, "DMF_060", card =>
            {
                if (card.Name != "Umbral Owl" || card.Type != CardType.MINION || card.Cost != 7 ||
                    card.ATK != 4 || card.Health != 4 || card.Class != CardClass.DRUID ||
                    card.Rarity != Rarity.RARE || !card.Rush || !card.IsRace(Race.BEAST))
                    throw new InvalidOperationException("Unexpected printed card: DMF_060");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Casts()
                        .Count(f => f.ControllerId == p.Controller.Id && f.Outcome == HistoryCastOutcome.Completed
                            && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat)))
                };
            });

            // ============================================================ NEUTRAL / MAGE / WARLOCK / DH / PALADIN

            // DMF_081 K'thir Ritualist - 3-mana 4/4 Neutral Rare with Taunt:
            // Battlecry: Add a random 4-Cost minion to your opponent's hand.
            Add(61676, "DMF_081", card =>
            {
                if (card.Name != "K'thir Ritualist" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 4 || card.Rarity != Rarity.RARE || !card.Taunt)
                    throw new InvalidOperationException("Unexpected printed card: DMF_081");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new RandomMinionTask(GameTag.COST, 4, opponent: true),
                        new AddStackTo(EntityType.OP_HAND))
                };
            });

            // DMF_106 Occult Conjurer - 4-mana 4/4 Mage Epic:
            // Battlecry: If you control a Secret, summon a copy of this.
            Add(61584, "DMF_106", card =>
            {
                if (card.Name != "Occult Conjurer" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 4 || card.Health != 4 || card.Class != CardClass.MAGE || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_106");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, SelfCondition.IsControllingSecret),
                        new FlagTask(true, new SummonCopyTask(EntityType.SOURCE)))
                };
            });

            // DMF_111 Man'ari Mosher - 3-mana 3/4 Warlock Common Demon:
            // Battlecry: Give a friendly Demon +3 Attack and Lifesteal this turn.
            Add(61203, "DMF_111", card =>
            {
                if (card.Name != "Man'ari Mosher" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 4 || card.Class != CardClass.WARLOCK || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed card: DMF_111");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.DEMON }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DMF_111e", EntityType.TARGET) };
            });
            Add(61881, "DMF_111e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(3), Effects.Lifesteal) { IsOneTurnEffect = true }
                });

            // DMF_125 Safety Inspector - 1-mana 1/3 Neutral Rare:
            // Battlecry: Shuffle the lowest-Cost card from your hand into your deck. Draw a card.
            Add(62049, "DMF_125", card =>
            {
                if (card.Name != "Safety Inspector" || card.Type != CardType.MINION || card.Cost != 1 ||
                    card.ATK != 1 || card.Health != 3 || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_125");
                card.Power = new Power { PowerTask = new CustomTask(ShuffleLowestAndDraw) };
            });

            // DMF_217 Line Hopper - 3-mana 3/4 Demon Hunter Common: Your Outcast cards cost (1) less.
            // The same board-wide HAND aura as YOP_030: only hand cards carrying the printed OUTCAST keyword get
            // the (1) discount; the aura ends when the minion leaves play.
            Add(61123, "DMF_217", card =>
            {
                if (card.Name != "Line Hopper" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 4 || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_217");
                ConfigureOutcastDiscount(card);
            });

            // DMF_225 Throw Glaive - 1-mana Demon Hunter Rare spell:
            // Deal $2 damage to a minion. If it dies, add a Temporary copy of this to your hand.
            Add(61131, "DMF_225", card =>
            {
                if (card.Name != "Throw Glaive" || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_225");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(ThrowGlaive) };
            });

            // DMF_227 Dreadlord's Bite - 3-mana 3/2 Demon Hunter Common weapon:
            // Outcast: Deal 1 damage to all enemies. Outcast eligibility is the shared OutcastRules edge marker,
            // captured by the normal play pipeline; a middle-of-hand play equips the weapon without the effect.
            Add(61133, "DMF_227", card =>
            {
                if (card.Name != "Dreadlord's Bite" || card.Type != CardType.WEAPON || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 2 || card.Class != CardClass.DEMONHUNTER ||
                    card[GameTag.OUTCAST] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_227");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!OutcastRules.PlayedFromEdge((IPlayable)s)) return;
                        new DamageTask(1, EntityType.ENEMIES).Process(g, c, s, t, stack);
                    })
                };
            });

            // DMF_241 High Exarch Yrel - 8-mana 7/5 Paladin Legendary Draenei:
            // Battlecry: If your deck has no Neutral cards, gain Rush, Lifesteal, Taunt, and Divine Shield.
            Add(61192, "DMF_241", card =>
            {
                if (card.Name != "High Exarch Yrel" || card.Type != CardType.MINION || card.Cost != 8 ||
                    card.ATK != 7 || card.Health != 5 || card.Class != CardClass.PALADIN ||
                    card.Rarity != Rarity.LEGENDARY || !card.IsRace(Race.DRAENEI))
                    throw new InvalidOperationException("Unexpected printed card: DMF_241");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.DeckZone.All(d => d.Card.Class != CardClass.NEUTRAL)),
                        ComplexTask.Create(
                            new SetGameTagTask(GameTag.RUSH, 1, EntityType.SOURCE),
                            new SetGameTagTask(GameTag.LIFESTEAL, 1, EntityType.SOURCE),
                            new SetGameTagTask(GameTag.TAUNT, 1, EntityType.SOURCE),
                            new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.SOURCE)))
                };
            });

            // ============================================================ DARKMOON RACES MINI-SET (YOP_*)

            // YOP_002 Felsaber - 4-mana 5/6 Demon Hunter Common Demon:
            // Can only attack if your hero attacked this turn. The shared AdaptiveEffect gates CANT_ATTACK while
            // the controller's hero has not finished an attack this turn (the Silithid Swarmer rule).
            Add(61940, "YOP_002", card =>
            {
                if (card.Name != "Felsaber" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 5 || card.Health != 6 || card.Class != CardClass.DEMONHUNTER || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed card: YOP_002");
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(SelfCondition.HasMyHeroNotAttackedThisTurn, GameTag.CANT_ATTACK)
                };
            });

            // YOP_013 Spiked Wheel - 1-mana 0/2 Warrior Common weapon:
            // Has +3 Attack while your hero has Armor. The adaptive weapon Attack aura adds +3 exactly while the
            // controller's hero has Armor and removes it again when the Armor is gone.
            Add(61951, "YOP_013", card =>
            {
                if (card.Name != "Spiked Wheel" || card.Type != CardType.WEAPON || card.Cost != 1 ||
                    card.ATK != 0 || card.Health != 2 || card.Class != CardClass.WARRIOR || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: YOP_013");
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                        p => p.Controller.Hero.Armor > 0 ? 3 : 0, applyAttackToWeapon: true)
                };
            });

            // YOP_014 Ironclad - 3-mana 2/4 Warrior Common Mech:
            // Battlecry: If your hero has Armor, gain +2/+2.
            Add(61952, "YOP_014", card =>
            {
                if (card.Name != "Ironclad" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 4 || card.Class != CardClass.WARRIOR || !card.IsRace(Race.MECHANICAL))
                    throw new InvalidOperationException("Unexpected printed card: YOP_014");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.Hero.Armor > 0)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("YOP_014e"), (IPlayable)s, (IPlayable)s);
                    })
                };
            });
            Add(62003, "YOP_014e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });

            // YOP_019 Conjure Mana Biscuit - 2-mana Mage Common spell:
            // Add a Biscuit to your hand that refreshes 2 Mana Crystals.
            Add(61957, "YOP_019", card =>
            {
                if (card.Name != "Conjure Mana Biscuit" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.MAGE || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: YOP_019");
                card.Power = new Power { PowerTask = new AddCardTo("YOP_019t", EntityType.HAND) };
            });
            // YOP_019t Mana Biscuit - 0-mana Mage spell token: Refresh 2 Mana Crystals.
            Add(61980, "YOP_019t", card =>
            {
                if (card.Name != "Mana Biscuit" || card.Type != CardType.SPELL || card.Cost != 0 ||
                    card.Class != CardClass.MAGE || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: YOP_019t");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        new EffectContext(g, c.Id, s.Id, t?.Id, stack: stack).RefreshMana(2))
                };
            });

            // YOP_020 Glacier Racer - 1-mana 1/3 Mage Rare with Spellburst:
            // Deal 3 damage to all Frozen enemies. The shared SpellburstRules.AfterSpell grants the one-shot
            // trigger; the effect filters the enemy characters (hero included) that are Frozen when it fires.
            Add(61958, "YOP_020", card =>
            {
                if (card.Name != "Glacier Racer" || card.Type != CardType.MINION || card.Cost != 1 ||
                    card.ATK != 1 || card.Health != 3 || card.Class != CardClass.MAGE ||
                    card.Rarity != Rarity.RARE || card[GameTag.SPELLBURST] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_020");
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(ComplexTask.Create(
                        new IncludeTask(EntityType.ENEMIES),
                        new FilterStackTask(SelfCondition.IsFrozen),
                        new DamageTask(3, EntityType.STACK)))
                };
            });

            // YOP_022 Mistrunner - 5-mana 4/4 Shaman Common with Overload (1):
            // Battlecry: Give a friendly minion +3/+3. The Overload is the printed tag; the target must be a
            // friendly minion and receives the printed +3/+3 enchantment.
            Add(61960, "YOP_022", card =>
            {
                if (card.Name != "Mistrunner" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 4 || card.Health != 4 || card.Class != CardClass.SHAMAN ||
                    card.Rarity != Rarity.COMMON || card[GameTag.OVERLOAD] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_022");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("YOP_022e", EntityType.TARGET) };
            });
            Add(62958, "YOP_022e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) });

            // YOP_023 Landslide - 2-mana Shaman Rare spell:
            // Deal $1 damage to all enemy minions. If you're Overloaded, deal $1 damage again.
            Add(61961, "YOP_023", card =>
            {
                if (card.Name != "Landslide" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.SHAMAN || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_023");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        bool overloaded = c.OverloadLocked > 0 || c.OverloadOwed > 0;
                        new DamageTask(1, EntityType.OP_MINIONS, spellDmg: true).Process(g, c, s, t, stack);
                        if (overloaded)
                            new DamageTask(1, EntityType.OP_MINIONS, spellDmg: true).Process(g, c, s, t, stack);
                    })
                };
            });

            // YOP_026 Arbor Up - 5-mana Druid Rare spell:
            // Summon two 2/2 Treants. Give your minions +2/+1.
            Add(61964, "YOP_026", card =>
            {
                if (card.Name != "Arbor Up" || card.Type != CardType.SPELL || card.Cost != 5 ||
                    card.Class != CardClass.DRUID || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_026");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new SummonTask("DMF_061t2", 2),
                        new AddEnchantmentTask("YOP_026e", EntityType.MINIONS))
                };
            });
            Add(63818, "YOP_026e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });
            // DMF_061t2 Treant - 1-mana 2/2 Druid minion token.
            Add(61465, "DMF_061t2", card =>
            {
                if (card.Name != "Treant" || card.Type != CardType.MINION || card.Cost != 1 ||
                    card.ATK != 2 || card.Health != 2 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_061t2");
            });

            // YOP_027 Bola Shot - 2-mana Hunter Common spell:
            // Deal $1 damage to a minion and $2 damage to its neighbors. The neighbors are snapshotted first, then
            // the chosen minion takes spell-damage-scaled 1 and each captured neighbor takes spell-damage-scaled 2.
            Add(61965, "YOP_027", card =>
            {
                if (card.Name != "Bola Shot" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.HUNTER || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: YOP_027");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion centre) || centre.IsDead || centre.Zone?.Type != Zone.PLAY) return;
                        var neighbors = new TaskStack();
                        new IncludeAdjacentTask(EntityType.TARGET).Process(g, c, s, t, neighbors);
                        new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        new DamageTask(2, EntityType.STACK, spellDmg: true).Process(g, c, s, t, neighbors);
                    })
                };
            });

            // YOP_028 Saddlemaster - 3-mana 3/4 Hunter Rare:
            // After you play a Beast, add a random Beast to your hand. AFTER_PLAY_CARD with a friendly source sees
            // the played card as the event source; a Beast minion (not the Saddlemaster itself) adds one random
            // Beast minion from the match's implemented generation pool to the hand.
            Add(61966, "YOP_028", card =>
            {
                if (card.Name != "Saddlemaster" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 4 || card.Class != CardClass.HUNTER || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_028");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is IPlayable played
                            && played.Card.Type == CardType.MINION && played.Card.IsRace(Race.BEAST)),
                        SingleTask = ComplexTask.Create(
                            new RandomCardTask(CardType.MINION, CardClass.INVALID, Race.BEAST),
                            new AddStackTo(EntityType.HAND))
                    }
                };
            });

            // YOP_030 Felfire Deadeye - 2-mana 2/3 Neutral Common: Your Outcast cards cost (1) less.
            Add(61968, "YOP_030", card =>
            {
                if (card.Name != "Felfire Deadeye" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 3 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: YOP_030");
                ConfigureOutcastDiscount(card);
            });

            // YOP_032 Armor Vendor - 1-mana 1/3 Neutral Rare:
            // Battlecry: Give 4 Armor to each hero.
            Add(61970, "YOP_032", card =>
            {
                if (card.Name != "Armor Vendor" || card.Type != CardType.MINION || card.Cost != 1 ||
                    card.ATK != 1 || card.Health != 3 || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_032");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new ArmorTask(4), new ArmorTask(4, opponent: true))
                };
            });

            // YOP_033 Backfire - 3-mana Warlock Common spell:
            // Draw 3 cards. Deal $3 damage to your hero. Spell Damage increases the self-damage.
            Add(61971, "YOP_033", card =>
            {
                if (card.Name != "Backfire" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.WARLOCK || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: YOP_033");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DrawTask(3),
                        new DamageTask(3, EntityType.HERO, spellDmg: true))
                };
            });

            // ============================================================ REMAINING SIMPLE PATTERNS

            // DMF_700 Revolve - 1-mana Shaman Common spell:
            // Transform all minions into random ones with the same Cost. The shared TransformMinionTask with a
            // cost change of 0 samples a random minion of the same printed Cost for every minion on both boards.
            Add(61222, "DMF_700", card =>
            {
                if (card.Name != "Revolve" || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.SHAMAN || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_700");
                card.Power = new Power { PowerTask = new TransformMinionTask(EntityType.ALLMINIONS, 0) };
            });

            // DMF_734 Greybough - 5-mana 4/6 Druid Legendary with Taunt:
            // Deathrattle: Give a random friendly minion "Deathrattle: Summon Greybough."
            // The printed DMF_734e enchantment carries the granted summon Deathrattle; BuffRandomMinion attaches it to
            // one random friendly minion still in play when Greybough's Deathrattle resolves.
            Add(61606, "DMF_734", card =>
            {
                if (card.Name != "Greybough" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 4 || card.Health != 6 || card.Class != CardClass.DRUID ||
                    card.Rarity != Rarity.LEGENDARY || !card.Taunt)
                    throw new InvalidOperationException("Unexpected printed card: DMF_734");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.BuffRandomMinion(EntityType.MINIONS, "DMF_734e")
                };
            });
            Add(67283, "DMF_734e", card =>
            {
                if (card.Name != "Greybud" || card.Type != CardType.ENCHANTMENT || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_734e");
                card.Power = new Power { DeathrattleTask = new SummonTask("DMF_734", SummonSide.DEATHRATTLE) };
            });

            // YOP_005 Barricade - 4-mana Neutral Common spell:
            // Summon a 2/4 Guard with Taunt. If it's your only minion, summon another.
            Add(61943, "YOP_005", card =>
            {
                if (card.Name != "Barricade" || card.Type != CardType.SPELL || card.Cost != 4 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: YOP_005");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        new SummonTask("YOP_005t").Process(g, c, s, t, stack);
                        // The Guard is the controller's only minion when nothing else was in play: summon a second.
                        if (c.BoardZone.CountExceptUntouchables == 1)
                            new SummonTask("YOP_005t").Process(g, c, s, t, stack);
                    })
                };
            });
            Add(62031, "YOP_005t", card =>
            {
                if (card.Name != "Race Guard" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 4 || !card.Taunt || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: YOP_005t");
            });

            // YOP_009 Rally! - 4-mana Neutral Rare spell:
            // Resurrect a friendly 1-Cost, 2-Cost, and 3-Cost minion. One recorded friendly death per printed Cost
            // (1, 2, 3) is chosen at random when several died and resummoned through the recorded-death pipeline;
            // other Costs are ignored and a missing Cost simply summons nothing for that slot.
            Add(61947, "YOP_009", card =>
            {
                if (card.Name != "Rally!" || card.Type != CardType.SPELL || card.Cost != 4 || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_009");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(Rally) };
            });

            // DMF_514 Ticket Master - 3-mana 4/3 Rogue Rare:
            // Deathrattle: Shuffle 3 Tickets into your deck. When drawn, summon a 3/3 Plush Bear.
            // AddCardTo(DECK, 3) shuffles three printed DMF_514t "Tickets" into the deck. The Ticket carries the
            // printed CASTSWHENDRAWN tag and the shared draw pipeline casts its TopdeckTask when it is drawn, summoning
            // the printed 3/3 Plush Bear (DMF_514t2) and removing the Ticket from the hand.
            Add(61157, "DMF_514", card =>
            {
                if (card.Name != "Ticket Master" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 3 || card.Class != CardClass.ROGUE || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_514");
                card.Power = new Power { DeathrattleTask = new AddCardTo("DMF_514t", EntityType.DECK, 3) };
            });
            Add(61591, "DMF_514t", card =>
            {
                if (card.Name != "Tickets" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.ROGUE || card.Collectible || card[GameTag.CASTSWHENDRAWN] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_514t");
                var summon = new SummonTask("DMF_514t2");
                card.Power = new Power { PowerTask = summon, TopdeckTask = summon };
            });
            Add(61592, "DMF_514t2", card =>
            {
                if (card.Name != "Plush Bear" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 3 || !card.IsRace(Race.BEAST) || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_514t2");
            });

            // YOP_016 Sparkjoy Cheat - 3-mana 3/3 Rogue Rare:
            // Battlecry: If you're holding a Secret, cast it and draw a card. One Secret in hand is moved to the
            // Secret zone through the shared PlaceSecret routine (trigger armed, left the hand) and then a card is
            // drawn; with no Secret in hand (or a full Secret zone) the Battlecry does nothing.
            Add(61954, "YOP_016", card =>
            {
                if (card.Name != "Sparkjoy Cheat" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 3 || card.Class != CardClass.ROGUE || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_016");
                card.Power = new Power { PowerTask = new CustomTask(SparkjoyCheat) };
            });

            // YOP_035 Moonfang - 5-mana 6/3 Neutral Legendary Beast:
            // Can only take 1 damage at a time. A fast PREDAMAGE trigger on the minion caps every incoming hit's
            // EventNumber at 1 before the damage is applied.
            Add(61973, "YOP_035", card =>
            {
                if (card.Name != "Moonfang" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 6 || card.Health != 3 || card.Class != CardClass.NEUTRAL ||
                    card.Rarity != Rarity.LEGENDARY || !card.IsRace(Race.BEAST))
                    throw new InvalidOperationException("Unexpected printed card: YOP_035");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PREDAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        FastExecution = true,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventNumber > 1),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData != null && g.CurrentEventData.EventNumber > 1)
                                g.CurrentEventData.EventNumber = 1;
                        })
                    }
                };
            });

            // ============================================================ CORRUPT

            // Shared Corrupt hand rule: playing a card whose cost is strictly higher than a Corrupt card still in
            // hand upgrades that card in place to its printed Corrupted token. Every pair is linked explicitly; the
            // rule is OnCardPlayedWithCost (invoked beside WildEffectHooks.CardPlayed after the played card left
            // hand, with the cost captured before payment). A single play upgrades each hand card at most once:
            // DMF_117 chains base -> 117t -> 117t2 on successive higher-cost plays ("Corrupt Again"), DMF_124t is
            // the endless special case (stays corrupted and gains +1/+1 per trigger), and DMF_248 uses the shared
            // cross-type hand transform path to become the printed 4/3 weapon.
            LinkCorrupt("DMF_054", "DMF_054t");
            Add(61435, "DMF_054", card =>
            {
                if (card.Name != "Insight" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.PRIEST || card.Rarity != Rarity.COMMON || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_054");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var minion = PickRandomDeckMinion(g, c);
                        if (minion != null) Generic.Draw(c, minion);
                    })
                };
            });
            Add(62151, "DMF_054t", card =>
            {
                if (card.Name != "Insight" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.PRIEST || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_054t");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var minion = PickRandomDeckMinion(g, c);
                        if (minion == null) return;
                        Generic.Draw(c, minion);
                        if (minion.Zone == c.HandZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_054e"), (IPlayable)s, minion);
                    })
                };
            });
            Add(66622, "DMF_054e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            LinkCorrupt("DMF_061", "DMF_061t");
            Add(61462, "DMF_061", card =>
            {
                if (card.Name != "Faire Arborist" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 2 || card.Class != CardClass.DRUID ||
                    card.Rarity != Rarity.COMMON || !card.ChooseOne || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_061");
                // The two Choose One branches are the printed option cards DMF_061a ("Prune the Fruit": draw a card)
                // and DMF_061b ("Dig It Up": summon a 2/2 Treant); the loader resolves DMF_061a/b by default.
            });
            Add(61463, "DMF_061a", card =>
            {
                if (card.Name != "Prune the Fruit" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.DRUID || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_061a");
                card.Power = new Power { PowerTask = new DrawTask(1) };
            });
            Add(61464, "DMF_061b", card =>
            {
                if (card.Name != "Dig It Up" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.DRUID || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_061b");
                card.Power = new Power { PowerTask = new SummonTask("DMF_061t2") };
            });
            Add(61466, "DMF_061t", card =>
            {
                if (card.Name != "Faire Arborist" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 2 || card.Class != CardClass.DRUID || card.Collectible ||
                    card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_061t");
                // Corrupted Battlecry: Summon a 2/2 Treant. Draw a card.
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new SummonTask("DMF_061t2"), new DrawTask(1))
                };
            });

            LinkCorrupt("DMF_064", "DMF_064t");
            Add(61581, "DMF_064", card =>
            {
                if (card.Name != "Carousel Gryphon" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 5 || card.Health != 5 || card.Class != CardClass.PALADIN ||
                    card.Rarity != Rarity.COMMON || !card.DivineShield || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_064");
            });
            Add(62076, "DMF_064t", card =>
            {
                if (card.Name != "Carousel Gryphon" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 8 || card.Health != 8 || card.Class != CardClass.PALADIN || card.Collectible ||
                    !card.DivineShield || !card.Taunt || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_064t");
            });

            LinkCorrupt("DMF_073", "DMF_073t");
            Add(61639, "DMF_073", card =>
            {
                if (card.Name != "Darkmoon Dirigible" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 2 || card.Rarity != Rarity.COMMON ||
                    !card.DivineShield || card.Rush || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_073");
            });
            Add(61638, "DMF_073t", card =>
            {
                if (card.Name != "Darkmoon Dirigible" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 2 || card.Collectible ||
                    !card.DivineShield || !card.Rush || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_073t");
            });

            LinkCorrupt("DMF_078", "DMF_078t");
            Add(61670, "DMF_078", card =>
            {
                if (card.Name != "Strongman" || card.Type != CardType.MINION || card.Cost != 7 ||
                    card.ATK != 6 || card.Health != 6 || card.Rarity != Rarity.COMMON ||
                    !card.Taunt || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_078");
            });
            Add(61671, "DMF_078t", card =>
            {
                if (card.Name != "Strongman" || card.Type != CardType.MINION || card.Cost != 0 ||
                    card.ATK != 6 || card.Health != 6 || card.Collectible ||
                    !card.Taunt || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_078t");
            });

            LinkCorrupt("DMF_080", "DMF_080t");
            Add(61674, "DMF_080", card =>
            {
                if (card.Name != "Fleethoof Pearltusk" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 4 || card.Health != 4 || card.Rarity != Rarity.COMMON ||
                    !card.Rush || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_080");
            });
            Add(61675, "DMF_080t", card =>
            {
                if (card.Name != "Fleethoof Pearltusk" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 8 || card.Health != 8 || card.Collectible ||
                    !card.Rush || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_080t");
            });

            LinkCorrupt("DMF_082", "DMF_082t");
            Add(61677, "DMF_082", card =>
            {
                if (card.Name != "Darkmoon Statue" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 0 || card.Health != 5 || card.Rarity != Rarity.COMMON || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_082");
                card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "DMF_082e") };
            });
            Add(61678, "DMF_082t", card =>
            {
                if (card.Name != "Darkmoon Statue" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 5 || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_082t");
                card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "DMF_082e") };
            });
            Add(63484, "DMF_082e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            LinkCorrupt("DMF_083", "DMF_083t");
            Add(61679, "DMF_083", card =>
            {
                if (card.Name != "Dancing Cobra" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 1 || card.Health != 5 || card.Class != CardClass.HUNTER || card.Poisonous || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_083");
            });
            Add(61688, "DMF_083t", card =>
            {
                if (card.Name != "Dancing Cobra" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 1 || card.Health != 5 || card.Class != CardClass.HUNTER || card.Collectible ||
                    !card.Poisonous || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_083t");
            });

            LinkCorrupt("DMF_090", "DMF_090t");
            Add(61846, "DMF_090", card =>
            {
                if (card.Name != "Don't Feed the Animals" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.HUNTER || card.Rarity != Rarity.EPIC || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_090");
                card.Power = new Power { PowerTask = BeastHandBuff("DMF_090e2") };
            });
            Add(61848, "DMF_090t", card =>
            {
                if (card.Name != "Don't Feed the Animals" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.HUNTER || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_090t");
                card.Power = new Power { PowerTask = BeastHandBuff("DMF_090e") };
            });
            Add(64463, "DMF_090e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });
            Add(61938, "DMF_090e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });

            LinkCorrupt("DMF_101", "DMF_101t");
            Add(61177, "DMF_101", card =>
            {
                if (card.Name != "Firework Elemental" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 3 || card.Health != 5 || card.Class != CardClass.MAGE || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_101");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new DamageTask(3, EntityType.TARGET) };
            });
            Add(61290, "DMF_101t", card =>
            {
                if (card.Name != "Firework Elemental" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 3 || card.Health != 5 || card.Class != CardClass.MAGE || card.Collectible ||
                    card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_101t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new DamageTask(12, EntityType.TARGET) };
            });

            LinkCorrupt("DMF_117", "DMF_117t");
            LinkCorrupt("DMF_117t", "DMF_117t2");
            Add(61254, "DMF_117", card =>
            {
                if (card.Name != "Cascading Disaster" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.WARLOCK || card.Rarity != Rarity.EPIC || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_117");
                card.Power = new Power { PowerTask = ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS) };
            });
            Add(61666, "DMF_117t", card =>
            {
                if (card.Name != "Cascading Disaster" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.WARLOCK || card.Collectible ||
                    card[CorruptTag] != 1 || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_117t");
                card.Power = new Power { PowerTask = ComplexTask.DestroyRandomTargets(2, EntityType.OP_MINIONS) };
            });
            Add(61667, "DMF_117t2", card =>
            {
                if (card.Name != "Cascading Disaster" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.WARLOCK || card.Collectible ||
                    card[CorruptTag] != 0 || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_117t2");
                card.Power = new Power { PowerTask = ComplexTask.DestroyRandomTargets(3, EntityType.OP_MINIONS) };
            });

            LinkCorrupt("DMF_118", "DMF_118t");
            Add(61646, "DMF_118", card =>
            {
                if (card.Name != "Tickatus" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 8 || card.Health != 8 || card.Class != CardClass.WARLOCK ||
                    card.Rarity != Rarity.LEGENDARY || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_118");
                // Battlecry: Remove the top 5 cards from your deck (no draw or Deathrattle; they go to the graveyard).
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Repeat(new MoveToGraveYard(EntityType.TOPCARDFROMDECK), 5)
                };
            });
            Add(62039, "DMF_118t", card =>
            {
                if (card.Name != "Tickatus" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 8 || card.Health != 8 || card.Class != CardClass.WARLOCK || card.Collectible ||
                    card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_118t");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Repeat(new MoveToGraveYard(EntityType.OP_TOPDECK), 5)
                };
            });

            LinkCorrupt("DMF_124", "DMF_124t");
            LinkCorrupt("DMF_124t", "DMF_124t");
            Add(61685, "DMF_124", card =>
            {
                if (card.Name != "Horrendous Growth" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 2 || card.Rarity != Rarity.EPIC || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_124");
                // First corruption becomes the printed 3/3 DMF_124t; later corruptions are handled by the endless rule.
            });
            Add(62074, "DMF_124t", card =>
            {
                if (card.Name != "Horrendous Growth" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 3 || card.Collectible ||
                    card[CorruptTag] != 1 || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_124t");
            });

            LinkCorrupt("DMF_163", "DMF_163t");
            Add(60926, "DMF_163", card =>
            {
                if (card.Name != "Carnival Clown" || card.Type != CardType.MINION || card.Cost != 9 ||
                    card.ATK != 4 || card.Health != 4 || card.Rarity != Rarity.EPIC ||
                    !card.Taunt || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_163");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Repeat(new SummonCopyTask(EntityType.SOURCE), 2)
                };
            });
            Add(61624, "DMF_163t", card =>
            {
                if (card.Name != "Carnival Clown" || card.Type != CardType.MINION || card.Cost != 9 ||
                    card.ATK != 4 || card.Health != 4 || card.Collectible || !card.Taunt || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_163t");
                card.Power = new Power { PowerTask = new CustomTask(FillBoardWithCopies) };
            });

            LinkCorrupt("DMF_174", "DMF_174t");
            Add(60979, "DMF_174", card =>
            {
                if (card.Name != "Circus Medic" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 3 || card.Health != 4 || card.Rarity != Rarity.COMMON || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_174");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new HealTask(4, EntityType.TARGET) };
            });
            Add(61623, "DMF_174t", card =>
            {
                if (card.Name != "Circus Medic" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 3 || card.Health != 4 || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_174t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(4, EntityType.TARGET) };
            });

            LinkCorrupt("DMF_184", "DMF_184t");
            Add(61268, "DMF_184", card =>
            {
                if (card.Name != "Fairground Fool" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 3 || card.Class != CardClass.PRIEST ||
                    card.Rarity != Rarity.COMMON || !card.Taunt || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_184");
            });
            Add(61277, "DMF_184t", card =>
            {
                if (card.Name != "Fairground Fool" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 7 || card.Class != CardClass.PRIEST || card.Collectible ||
                    !card.Taunt || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_184t");
            });

            LinkCorrupt("DMF_186", "DMF_186a");
            Add(61283, "DMF_186", card =>
            {
                if (card.Name != "Auspicious Spirits" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.PRIEST || card.Rarity != Rarity.RARE || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_186");
                card.Power = new Power { PowerTask = ComplexTask.SummonRandomMinion(GameTag.COST, 4) };
            });
            Add(61668, "DMF_186a", card =>
            {
                if (card.Name != "Auspicious Spirits" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.PRIEST || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_186a");
                card.Power = new Power { PowerTask = ComplexTask.SummonRandomMinion(GameTag.COST, 7) };
            });

            LinkCorrupt("DMF_244", "DMF_244t");
            Add(61218, "DMF_244", card =>
            {
                if (card.Name != "Day at the Faire" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.PALADIN || card.Rarity != Rarity.COMMON || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_244");
                card.Power = new Power { PowerTask = new SummonTask("CS2_101t", 3) };
            });
            Add(61219, "DMF_244t", card =>
            {
                if (card.Name != "Day at the Faire" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.PALADIN || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_244t");
                card.Power = new Power { PowerTask = new SummonTask("CS2_101t", 5) };
            });

            LinkCorrupt("DMF_247", "DMF_247t");
            Add(61269, "DMF_247", card =>
            {
                if (card.Name != "Insatiable Felhound" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 5 || card.Class != CardClass.DEMONHUNTER ||
                    !card.Taunt || card.LifeSteal || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_247");
            });
            Add(61270, "DMF_247t", card =>
            {
                if (card.Name != "Insatiable Felhound" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 6 || card.Class != CardClass.DEMONHUNTER || card.Collectible ||
                    !card.Taunt || !card.LifeSteal || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_247t");
            });

            LinkCorrupt("DMF_248", "DMF_248t");
            Add(61271, "DMF_248", card =>
            {
                if (card.Name != "Felsteel Executioner" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 3 || card.Class != CardClass.DEMONHUNTER ||
                    card.Rarity != Rarity.EPIC || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_248");
            });
            Add(61272, "DMF_248t", card =>
            {
                if (card.Name != "Felsteel Executioner" || card.Type != CardType.WEAPON || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 3 || card.Class != CardClass.DEMONHUNTER || card.Collectible ||
                    card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_248t");
            });

            LinkCorrupt("DMF_517", "DMF_517a");
            Add(61168, "DMF_517", card =>
            {
                if (card.Name != "Sweet Tooth" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || card.Class != CardClass.ROGUE ||
                    card.Rarity != Rarity.COMMON || card[GameTag.STEALTH] != 0 || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_517");
            });
            Add(61630, "DMF_517a", card =>
            {
                if (card.Name != "Sweet Tooth" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 5 || card.Health != 2 || card.Class != CardClass.ROGUE || card.Collectible ||
                    card[GameTag.STEALTH] != 1 || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_517a");
            });

            LinkCorrupt("DMF_526", "DMF_526a");
            Add(61249, "DMF_526", card =>
            {
                if (card.Name != "Stage Dive" || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.WARRIOR || card.Rarity != Rarity.RARE || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_526");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => DrawRushMinion(g, c, s, buff: false))
                };
            });
            Add(61427, "DMF_526a", card =>
            {
                if (card.Name != "Stage Dive" || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.WARRIOR || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_526a");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => DrawRushMinion(g, c, s, buff: true))
                };
            });
            Add(61250, "DMF_526e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });

            LinkCorrupt("DMF_701", "DMF_701t");
            Add(61223, "DMF_701", card =>
            {
                if (card.Name != "Dunk Tank" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.SHAMAN || card.Rarity != Rarity.RARE || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_701");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(4, EntityType.TARGET, spellDmg: true) };
            });
            Add(61655, "DMF_701t", card =>
            {
                if (card.Name != "Dunk Tank" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.SHAMAN || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_701t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(4, EntityType.TARGET, spellDmg: true),
                        new DamageTask(2, EntityType.OP_MINIONS, spellDmg: true))
                };
            });

            LinkCorrupt("DMF_703", "DMF_703t");
            Add(61225, "DMF_703", card =>
            {
                if (card.Name != "Pit Master" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 1 || card.Health != 2 || card.Class != CardClass.SHAMAN ||
                    card.Rarity != Rarity.RARE || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_703");
                card.Power = new Power { PowerTask = new SummonTask("DMF_703t2") };
            });
            Add(63268, "DMF_703t", card =>
            {
                if (card.Name != "Pit Master" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 1 || card.Health != 2 || card.Class != CardClass.SHAMAN || card.Collectible ||
                    card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_703t");
                card.Power = new Power { PowerTask = new SummonTask("DMF_703t2", 2) };
            });
            Add(63269, "DMF_703t2", card =>
            {
                if (card.Name != "Duelist" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 3 || card.Health != 2 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_703t2");
            });

            LinkCorrupt("DMF_730", "DMF_730t");
            Add(61602, "DMF_730", card =>
            {
                if (card.Name != "Moontouched Amulet" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.DRUID || card.Rarity != Rarity.RARE || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_730");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DMF_730e", EntityType.HERO) };
            });
            Add(61608, "DMF_730t", card =>
            {
                if (card.Name != "Moontouched Amulet" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.DRUID || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_730t");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("DMF_730e", EntityType.HERO),
                        new ArmorTask(6))
                };
            });
            Add(61607, "DMF_730e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true }
                });

            LinkCorrupt("YOP_003", "YOP_003t");
            Add(61941, "YOP_003", card =>
            {
                if (card.Name != "Luckysoul Hoarder" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 4 || card.Rarity != Rarity.RARE || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_003");
                card.Power = new Power { PowerTask = new AddCardTo("SCH_307t", EntityType.DECK, 2) };
            });
            Add(61976, "YOP_003t", card =>
            {
                if (card.Name != "Luckysoul Hoarder" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 4 || card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_003t");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddCardTo("SCH_307t", EntityType.DECK, 2),
                        new DrawTask(1))
                };
            });

            Add(61945, "YOP_007", card =>
            {
                if (card.Name != "Dark Inquisitor Xanesh" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 3 || card.Health != 5 || card.Class != CardClass.PRIEST ||
                    card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: YOP_007");
                card.Power = new Power { PowerTask = new CustomTask(DiscountCorruptCards) };
            });
            Add(67372, "YOP_007e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            LinkCorrupt("YOP_011", "YOP_011t");
            Add(61949, "YOP_011", card =>
            {
                if (card.Name != "Libram of Judgment" || card.Type != CardType.WEAPON || card.Cost != 7 ||
                    card.ATK != 5 || card.Health != 3 || card.Class != CardClass.PALADIN ||
                    card.Rarity != Rarity.COMMON || card.LifeSteal || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_011");
            });
            Add(61981, "YOP_011t", card =>
            {
                if (card.Name != "Libram of Judgment" || card.Type != CardType.WEAPON || card.Cost != 7 ||
                    card.ATK != 5 || card.Health != 3 || card.Class != CardClass.PALADIN || card.Collectible ||
                    !card.LifeSteal || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_011t");
            });

            LinkCorrupt("YOP_015", "YOP_015t");
            Add(61953, "YOP_015", card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 2 || card.Class != CardClass.NEUTRAL ||
                    card.Rarity != Rarity.COMMON || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_015");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("YOP_015e", EntityType.TARGET) };
            });
            Add(62001, "YOP_015t", card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 2 || card.Class != CardClass.NEUTRAL ||
                    card.Collectible || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_015t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("YOP_015e", EntityType.TARGET),
                        new AddEnchantmentTask("YOP_015e", EntityType.WEAPON))
                };
            });
            Add(62002, "YOP_015e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            LinkCorrupt("YOP_025", "YOP_025t");
            Add(61963, "YOP_025", card =>
            {
                if (card.Name != "Dreaming Drake" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 4 || card.Class != CardClass.DRUID ||
                    card.Rarity != Rarity.COMMON || !card.Taunt || card[CorruptTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_025");
            });
            Add(63080, "YOP_025t", card =>
            {
                if (card.Name != "Dreaming Drake" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 5 || card.Health != 6 || card.Class != CardClass.DRUID || card.Collectible ||
                    !card.Taunt || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_025t");
            });

            // ============================================================ REMAINING EASY CARDS

            // DMF_062 Gyreworm - 3-mana 3/2 Neutral Common:
            // Battlecry: If you played an Elemental last turn, deal 3 damage. Conditional target (only offered when
            // an Elemental was played last turn); the fixed 3 damage goes to the chosen character.
            Add(61580, "DMF_062", card =>
            {
                if (card.Name != "Gyreworm" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 2 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_062");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.TargetingAvailabilityPredicate = (c, _) => c.NumElementalsPlayedLastTurn > 0;
                card.SourceTargetingPredicate = (source, _) => source.Controller.NumElementalsPlayedLastTurn > 0;
                card.PoweredUpWhen(ElementalPlayedLastTurn);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t != null && c.NumElementalsPlayedLastTurn > 0)
                            new DamageTask(3, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // DMF_068 Optimistic Ogre - 5-mana 6/7 Neutral Common:
            // "50% chance to attack the correct enemy." The joke wording describes the same shared Forgetful rule
            // as other ogres: when another enemy character exists, half the attacks are redirected to one of them.
            Add(61625, "DMF_068", card =>
            {
                if (card.Name != "Optimistic Ogre" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 6 || card.Health != 7 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_068");
                card.Power = new Power { Trigger = ForgetfulRules.Trigger(TriggerSource.SELF) };
            });

            // DMF_069 Claw Machine - 6-mana 6/3 Neutral Common with Rush:
            // Deathrattle: Draw a minion and give it +3/+3. The drawn minion receives the printed AHHHHH! +3/+3
            // enchantment while it is in hand; an empty deck or a burned overdraw adds nothing.
            Add(61626, "DMF_069", card =>
            {
                if (card.Name != "Claw Machine" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 6 || card.Health != 3 || card.Rarity != Rarity.COMMON || !card.Rush)
                    throw new InvalidOperationException("Unexpected printed card: DMF_069");
                card.Power = new Power { DeathrattleTask = new CustomTask(DrawMinionAndGrow) };
            });
            Add(62045, "DMF_069e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) });

            // DMF_113 Free Admission - 3-mana Warlock Rare spell:
            // Draw 2 minions. If they're both Demons, reduce their Costs by (2). Two random distinct deck minions are
            // drawn; only when both drawn cards are Demons still in hand do both receive the Skipped Line -2 Cost
            // enchantment. Fewer than two drawn minions, or any non-Demon, leaves costs unchanged.
            Add(61205, "DMF_113", card =>
            {
                if (card.Name != "Free Admission" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.WARLOCK || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: DMF_113");
                card.Power = new Power { PowerTask = new CustomTask(DrawTwoMinionsAndDiscountDemons) };
            });
            Add(61209, "DMF_113e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            // DMF_188 Y'Shaarj, the Defiler - 10-mana 10/10 Neutral Legendary:
            // Battlecry: Add a copy of each Corrupted card you've played this game to your hand. They cost (0) this
            // turn. Completed plays recorded by history whose definition carries the CORRUPTED (1551) tag are copied
            // into hand (one copy per play) and receive the printed DMF_188e2 "Costs (0) this turn" enchantment.
            Add(61308, "DMF_188", card =>
            {
                if (card.Name != "Y'Shaarj, the Defiler" || card.Type != CardType.MINION || card.Cost != 10 ||
                    card.ATK != 10 || card.Health != 10 || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_188");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(YShaarjDefiler) };
            });
            Add(62047, "DMF_188e2", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetCost(0)) { IsOneTurnEffect = true }
                });

            // DMF_222 Redeemed Pariah - 2-mana 2/3 Demon Hunter Common:
            // After you play an Outcast card, gain +1/+1. AFTER_PLAY_CARD sees the played card as the event source;
            // any friendly card carrying the printed OUTCAST keyword (including DMF_227) adds the +1/+1 enchantment
            // to the Pariah.
            Add(61128, "DMF_222", card =>
            {
                if (card.Name != "Redeemed Pariah" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 3 || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_222");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is IPlayable played
                            && played.Card[GameTag.OUTCAST] == 1),
                        SingleTask = new AddEnchantmentTask("DMF_222e", EntityType.SOURCE)
                    }
                };
            });
            Add(61142, "DMF_222e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // DMF_223 Renowned Performer - 4-mana 3/3 Demon Hunter Common with Rush:
            // Deathrattle: Summon two 1/1 Assistants with Taunt (the printed DMF_223t token, Taunt printed).
            Add(61129, "DMF_223", card =>
            {
                if (card.Name != "Renowned Performer" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 3 || card.Health != 3 || card.Class != CardClass.DEMONHUNTER ||
                    card.Rarity != Rarity.COMMON || !card.Rush)
                    throw new InvalidOperationException("Unexpected printed card: DMF_223");
                card.Power = new Power { DeathrattleTask = new SummonTask("DMF_223t", 2) };
            });
            Add(61150, "DMF_223t", card =>
            {
                if (card.Name != "Performer's Assistant" || card.Type != CardType.MINION || card.Cost != 1 ||
                    card.ATK != 1 || card.Health != 1 || !card.Taunt || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_223t");
            });

            // DMF_707 Magicfin - 3-mana 3/4 Shaman Epic:
            // After a friendly Murloc dies, add a random Legendary minion to your hand. The DEATH trigger fires for
            // friendly minion deaths; a all-type minion counts as a Murloc. The random Legendary is drawn from the
            // match's implemented Legendary minion pool into the hand.
            Add(61229, "DMF_707", card =>
            {
                if (card.Name != "Magicfin" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 3 || card.Health != 4 || card.Class != CardClass.SHAMAN || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_707");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MURLOC)),
                        SingleTask = ComplexTask.Create(
                            new RandomCardTask(CardType.MINION, CardClass.INVALID, rarity: Rarity.LEGENDARY),
                            new AddStackTo(EntityType.HAND))
                    }
                };
            });

            // DMF_708 Inara Stormcrash - 5-mana 4/5 Shaman Legendary:
            // On your turn, your hero has +2 Attack and Windfury. A restless HERO aura applies the Attack and
            // Windfury effects exactly while it is the controller's turn; they disappear at turn end and return on
            // the controller's next turn.
            Add(61230, "DMF_708", card =>
            {
                if (card.Name != "Inara Stormcrash" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 4 || card.Health != 5 || card.Class != CardClass.SHAMAN || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_708");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HERO, Effects.Attack_N(2), Effects.Windfury)
                    {
                        Condition = SelfCondition.IsMyTurn,
                        Restless = true
                    }
                };
            });

            // ============================================================ ROUND 12

            // YOP_021 Imprisoned Phoenix - 2-mana 2/3 Elemental Common (Mage/Shaman):
            // Dormant for 2 turns. Spell Damage +2. The printed text is +2 while the data tag carries 1, so the
            // printed SpellPower is corrected to 2. The apparent bonus while asleep was a visual bug
            // fixed in patch 20.0 (Blizzard article 23642550).
            Add(61959, "YOP_021", card =>
            {
                if (card.Name != "Imprisoned Phoenix" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 3 || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: YOP_021");
                card.SetPrintedSpellPower(2);
                card.Dormant = new DormantDefinition(2, null);
            });

            // YOP_010 Imprisoned Celestial - 3-mana 4/5 Paladin Epic:
            // Dormant for 2 turns. Spellburst: Give your minions Divine Shield. The shared SpellburstRules.AfterSpell
            // attaches the one-shot trigger; sleeping retires triggers and the Awaken path re-activates them, so no
            // Spellburst charge is available until the Celestial wakes, then the next spell shields every friendly minion.
            Add(61948, "YOP_010", card =>
            {
                if (card.Name != "Imprisoned Celestial" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 5 || card.Class != CardClass.PALADIN ||
                    card.Rarity != Rarity.RARE || card[GameTag.SPELLBURST] != 1)
                    throw new InvalidOperationException("Unexpected printed card: YOP_010");
                card.Dormant = new DormantDefinition(2, null);
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.MINIONS))
                };
            });

            // DMF_102 Game Master - 2-mana 2/3 Mage Common:
            // The first Secret you play each turn costs (1). A restless HAND aura sets the Cost of Secret cards still
            // in hand to 1 while this player has not committed a Secret this turn; the played-card hook stamps the
            // turn on a Secret play, so the remaining Secrets return to their normal Cost until the next turn.
            Add(61178, "DMF_102", card =>
            {
                if (card.Name != "Game Master" || card.Type != CardType.MINION || card.Cost != 2 ||
                    card.ATK != 2 || card.Health != 3 || card.Class != CardClass.MAGE || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_102");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card.IsSecret && !SecretPlayedThisTurn(p.Controller)),
                        Restless = true
                    }
                };
            });

            // DMF_116 The Nameless One - 4-mana 4/4 Priest Legendary:
            // Battlecry: Choose a minion. Become a 4/4 copy of it, then Silence it. The shared TransformCopyTask
            // copies the chosen minion's card, keywords and buffs onto the source; the new body is shaped to 4/4 and
            // the original is silenced after the copy is taken (so the copy keeps the copied abilities).
            Add(61208, "DMF_116", card =>
            {
                if (card.Name != "The Nameless One" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 4 || card.Health != 4 || card.Class != CardClass.PRIEST || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_116");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(NamelessOneBattlecry) };
            });

            // DMF_229 Stiltstepper - 3-mana 4/1 Demon Hunter Epic:
            // Battlecry: Draw a card. If you play it this turn, give your hero +4 Attack this turn. The printed
            // Stepping controller enchantment remembers the drawn entity and turn; playing that exact entity while
            // the turn is current spends the tracker and applies the printed Stilts +4 Attack this turn enchantment.
            Add(61135, "DMF_229", card =>
            {
                if (card.Name != "Stiltstepper" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 4 || card.Health != 1 || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_229");
                card.Power = new Power { PowerTask = new CustomTask(StiltstepperBattlecry) };
            });
            Add(61148, "DMF_229e", card =>
            {
                if (card.Name != "Stilts" || card.Type != CardType.ENCHANTMENT || card.Collectible ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_229e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true } };
            });
            Add(63540, "DMF_229e2", card =>
            {
                if (card.Name != "Stepping" || card.Type != CardType.ENCHANTMENT || card.Collectible ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_229e2");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(StiltstepperPlayed)
                    }
                };
            });

            // DMF_249 Acrobatics - 3-mana Demon Hunter Common spell:
            // Draw 2 cards. If you play both this turn, draw 2 more. The two drawn entities are remembered by the
            // printed Acrobatics controller enchantment; when both distinct entities have been played on the same
            // turn, the tracker is spent and two more cards are drawn.
            Add(61273, "DMF_249", card =>
            {
                if (card.Name != "Acrobatics" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON)
                    throw new InvalidOperationException("Unexpected printed card: DMF_249");
                card.Power = new Power { PowerTask = new CustomTask(AcrobaticsCast) };
            });
            Add(63537, "DMF_249e", card =>
            {
                if (card.Name != "Acrobatics" || card.Type != CardType.ENCHANTMENT || card.Collectible ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_249e");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(AcrobaticsPlayed)
                    }
                };
            });

            // DMF_534 Deck of Chaos - 5-mana Warlock Legendary spell:
            // Swap the Cost and Attack of all minions in your deck. Each minion's current Cost and Attack are
            // snapshotted first, then its Cost is set to the old Attack (permanent cost modifier) and its Attack to
            // the old Cost; Health and all other properties are untouched.
            Add(61885, "DMF_534", card =>
            {
                if (card.Name != "Deck of Chaos" || card.Type != CardType.SPELL || card.Cost != 5 ||
                    card.Class != CardClass.WARLOCK || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_534");
                card.Power = new Power { PowerTask = new CustomTask(DeckOfChaos) };
            });

            // DMF_518 Malevolent Strike - 5-mana Rogue Rare spell:
            // Destroy a minion. Costs (1) less for each card in your deck that didn't start there. Uses the shared
            // IsNotStartInDeck origin rule to count generated/re-shuffled cards still in the deck; cost floors at 0.
            Add(61169, "DMF_518", card =>
            {
                if (card.Name != "Malevolent Strike" || card.Type != CardType.SPELL || card.Cost != 5 ||
                    card.Class != CardClass.ROGUE || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_518");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new DestroyTask(EntityType.TARGET),
                    Aura = new AdaptiveCostEffect(p => p.Controller.DeckZone.Count(m => SelfCondition.IsNotStartInDeck.Eval(m)))
                };
            });

            // ============================================================ ROUND 14

            // YOP_008 Lightsteed - 4-mana 3/6 Priest Rare:
            // Your healing effects also give affected minions +2 Health. The shared HealingRules hook invokes
            // OnHealed after each resolved non-converted heal; every active Lightsteed on the healer's board gives
            // the affected minion the printed YOP_008e +2 Health enchantment.
            Add(61946, "YOP_008", card =>
            {
                if (card.Name != "Lightsteed" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 3 || card.Health != 6 || card.Class != CardClass.PRIEST || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_008");
            });
            Add(62794, "YOP_008e", card =>
            {
                if (card.Name != "Lightsteed" || card.Type != CardType.ENCHANTMENT || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: YOP_008e");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) };
            });

            // DMF_230 Il'gynoth - 4-mana 2/6 Demon Hunter Legendary with Lifesteal:
            // Your Lifesteal damages the enemy hero instead of healing you. The printed LIFESTEAL tag gives the body
            // its keyword; the shared HealingRules.Lifesteal path redirects every friendly Lifesteal amount to the
            // enemy hero as damage while an unsilenced, awake, living Il'gynoth is on the Lifesteal source's board.
            Add(61136, "DMF_230", card =>
            {
                if (card.Name != "Il'gynoth" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 2 || card.Health != 6 || card.Class != CardClass.DEMONHUNTER ||
                    card.Rarity != Rarity.LEGENDARY || !card.LifeSteal)
                    throw new InvalidOperationException("Unexpected printed card: DMF_230");
            });

            // DMF_107 Rigged Faire Game - 3-mana Mage Epic Secret:
            // If you didn't take any damage during your opponent's turn, draw 3 cards. The TURN_START trigger fires
            // on this player's turn start; OwnerCondition keeps the Secret armed only while it is still in the
            // SecretZone and the owner's Hero took no damage during the opponent's turn (DamageTakenThisTurn is reset
            // at the end of the owner's own turn, so it still carries the opponent's-turn damage here). ComplexTask.Secret
            // spends/reveals the Secret and draws 3 on a successful check; a failed check leaves it armed.
            Add(61585, "DMF_107", card =>
            {
                if (card.Name != "Rigged Faire Game" || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.MAGE || card.Rarity != Rarity.EPIC || !card.IsSecret)
                    throw new InvalidOperationException("Unexpected printed card: DMF_107");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        OwnerCondition = new SelfCondition(p => p is Spell secret && secret.Zone == secret.Controller.SecretZone
                            && secret.Controller.Hero.DamageTakenThisTurn == 0),
                        SingleTask = ComplexTask.Secret(new DrawTask(3))
                    }
                };
            });

            // YOP_006 Hysteria - 4-mana Priest/Warlock Rare spell:
            // Choose an enemy minion. It attacks random minions until it dies. The chosen enemy minion is forced to
            // attack random other minions (both boards, excluding itself and Untouchable bodies) one at a time with
            // the shared forced-attack path; the loop stops as soon as the chosen minion leaves play or has no
            // other minion to attack. Each exchange resolves through normal combat and death processing.
            Add(61944, "YOP_006", card =>
            {
                if (card.Name != "Hysteria" || card.Type != CardType.SPELL || card.Cost != 4 || card.Rarity != Rarity.RARE)
                    throw new InvalidOperationException("Unexpected printed card: YOP_006");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(HysteriaCast) };
            });

            // ============================================================ ROUND 16

            // DMF_108 Deck of Lunacy - 2-mana Mage Legendary spell:
            // Transform spells in your deck into ones that cost (3) more. (They keep their original Cost.)
            // Each Spell in the deck is replaced in place through the shared ChangeEntity pipeline by a random
            // collectible spell whose printed Cost is the original spell's current Cost + 3; the transformed spell's
            // Cost is then set back to the original Cost. Minions, weapons and other card types are untouched.
            Add(61587, "DMF_108", card =>
            {
                if (card.Name != "Deck of Lunacy" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.MAGE || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_108");
                card.Power = new Power { PowerTask = new CustomTask(DeckOfLunacy) };
            });

            // DMF_123 Open the Cages - 2-mana Hunter Common Secret:
            // When your turn starts, if you control two minions, summon an Animal Companion. The TURN_START trigger
            // fires on the owner's turn start; OwnerCondition requires the Secret still in the SecretZone and at
            // least two friendly minions; ComplexTask.Secret reveals it and the shared Heist helper summons one
            // random Animal Companion (Huffer, Leokk or Misha). With fewer than two minions the Secret stays armed.
            Add(61683, "DMF_123", card =>
            {
                if (card.Name != "Open the Cages" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.HUNTER || card.Rarity != Rarity.COMMON || !card.IsSecret)
                    throw new InvalidOperationException("Unexpected printed card: DMF_123");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        OwnerCondition = new SelfCondition(p => p is Spell secret && secret.Zone == secret.Controller.SecretZone
                            && secret.Controller.BoardZone.Interactable.Length >= 2),
                        SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                            HeistCardScripts.SummonCompanions(c, s, 1)))
                    }
                };
            });

            // YOP_004 Envoy Rustwix - 5-mana 5/4 Warlock Legendary:
            // Deathrattle: Shuffle 3 random Prime Legendary minions into your deck. The Prime pool is the nine printed
            // Prime minions (Ashes of Outland) that Envoy Rustwix generates; each roll shuffles a fresh copy into the
            // controller's deck via the shared ShuffleIntoDeck pipeline.
            Add(61942, "YOP_004", card =>
            {
                if (card.Name != "Envoy Rustwix" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 5 || card.Health != 4 || card.Class != CardClass.WARLOCK || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: YOP_004");
                card.Power = new Power { DeathrattleTask = new CustomTask(ShufflePrimeMinions) };
            });

            // YOP_012 Deathwarden - 3-mana 2/5 Neutral Epic:
            // Deathrattles can't trigger. The shared DeathrattlesBlocked hook is consulted by Playable.ActivateTask
            // (printed minion/weapon/location Deathrattles) and by Enchantment.Remove (granted Deathrattles): while
            // any unsilenced, living, awake Deathwarden is on either board every Deathrattle activation is suppressed.
            Add(61950, "YOP_012", card =>
            {
                if (card.Name != "Deathwarden" || card.Type != CardType.MINION || card.Cost != 3 ||
                    card.ATK != 2 || card.Health != 5 || card.Class != CardClass.NEUTRAL || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: YOP_012");
            });

            // ============================================================ ROUND 17

            // DMF_089 Maxima Blastenheimer - 6-mana 4/4 Hunter Legendary:
            // Battlecry: Summon a minion from your deck. It attacks the enemy hero, then dies. A random deck minion
            // is moved from the deck to the board through the shared recruit path (RemoveFromZone + SummonBlock), then
            // forced to attack the enemy hero through the shared AttackBlock path and destroyed; normal death
            // processing (including its Deathrattle) runs. With no minion in the deck nothing is summoned.
            Add(61842, "DMF_089", card =>
            {
                if (card.Name != "Maxima Blastenheimer" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 4 || card.Health != 4 || card.Class != CardClass.HUNTER || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_089");
                card.Power = new Power { PowerTask = new CustomTask(MaximaBattlecry) };
            });

            // DMF_109 Sayge, Seer of Darkmoon - 6-mana 5/5 Mage Legendary:
            // Battlecry: Draw @ |4(card, cards). (Upgraded for each friendly Secret that has triggered this game!)
            // The shared secret-resolution hook counts each friendly Secret that reveals; Sayge draws 1 card, plus 1
            // for each triggered Secret, capped at 4.
            Add(61589, "DMF_109", card =>
            {
                if (card.Name != "Sayge, Seer of Darkmoon" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 5 || card.Health != 5 || card.Class != CardClass.MAGE || card.Rarity != Rarity.LEGENDARY)
                    throw new InvalidOperationException("Unexpected printed card: DMF_109");
                card.Power = new Power { PowerTask = new CustomTask(SaygeBattlecry) };
            });

            // DMF_513 Shadow Clone - 2-mana Rogue Rare Secret:
            // After a minion attacks your hero, summon a copy of it with Stealth. AFTER_ATTACK on enemy minions fires
            // after combat; the condition checks that the attacked character was the Secret owner's hero. The Secret
            // task copies the attacking minion onto the owner's board and marks the copy with Stealth.
            Add(61156, "DMF_513", card =>
            {
                if (card.Name != "Shadow Clone" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.ROGUE || card.Rarity != Rarity.RARE || !card.IsSecret)
                    throw new InvalidOperationException("Unexpected printed card: DMF_513");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.OP_MINIONS,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget == p.Controller.Opponent.Hero),
                        SingleTask = ComplexTask.Secret(new CustomTask(ShadowCloneSummon))
                    }
                };
            });

            // ============================================================ ROUND 20

            // DMF_224 Expendable Performers - 7-mana Demon Hunter Epic spell:
            // Summon seven 1/1 Illidari with Rush. If they all die this turn, summon seven more. Each summoned
            // Illidari Initiate (BT_036t, 1/1 Rush) is recorded on the controller together with the current turn; the
            // shared MinionDied hook marks each tracked Illidari as dead. When every Illidari actually summoned this
            // way has died in the same turn, the state is cleared and one second wave of seven (or as many as fit)
            // is summoned. The second wave is not tracked, so it never summons a third wave; with fewer than seven
            // board slots, the first wave's partial set is what must die.
            Add(61130, "DMF_224", card =>
            {
                if (card.Name != "Expendable Performers" || card.Type != CardType.SPELL || card.Cost != 7 ||
                    card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_224");
                card.Power = new Power { PowerTask = new CustomTask(ExpendablePerformers) };
            });

            // DMF_524 Ringmaster's Baton - 2-mana 1/3 Warrior Epic weapon:
            // After your hero attacks, give a(random) Mech, Dragon and Pirate in your hand +1/+1. The weapon's
            // AFTER_ATTACK hero trigger runs once per hero attack; for each of the three races present in the hand,
            // one random matching minion receives the printed DMF_524e Big-Top Special +1/+1 enchantment.
            Add(61246, "DMF_524", card =>
            {
                if (card.Name != "Ringmaster's Baton" || card.Type != CardType.WEAPON || card.Cost != 2 ||
                    card.ATK != 1 || card.Health != 3 || card.Class != CardClass.WARRIOR || card.Rarity != Rarity.EPIC)
                    throw new InvalidOperationException("Unexpected printed card: DMF_524");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(BatonAfterAttack)
                    }
                };
            });
            Add(61247, "DMF_524e", card =>
            {
                if (card.Name != "Big-Top Special" || card.Type != CardType.ENCHANTMENT || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: DMF_524e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // DMF_087 Trampling Rhino - 5-mana 5/5 Hunter Rare with Rush:
            // After this attacks and kills a minion, excess damage hits the enemy hero. The shared combat engine
            // already computes and applies trample excess (DeathContextRules.ExcessCombat): when an attacker carrying
            // that marker deals combat damage to a minion, max(0, outgoing attack - defender Health) is dealt to the
            // opponent's hero by ApplyExcess. The ATTACK trigger marks the Rhino only when its chosen defender is a
            // living, damageable minion without Divine Shield/Immune (so a shield absorbing the hit or a surviving
            // defender cannot leak excess); every other attack clears the marker.
            Add(61702, "DMF_087", card =>
            {
                if (card.Name != "Trampling Rhino" || card.Type != CardType.MINION || card.Cost != 5 ||
                    card.ATK != 5 || card.Health != 5 || card.Class != CardClass.HUNTER || card.Rarity != Rarity.RARE || !card.Rush)
                    throw new InvalidOperationException("Unexpected printed card: DMF_087");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(TramplingRhinoPrepare)
                    }
                };
            });
        }

        // ---------------------------------------------------------------- shared scripts

        // "Summon an N/N copy of a minion in your deck": one random deck minion is copied through the shared
        // Copy pipeline (its deck enchantments travel with the copy) and its Attack/Health are set before entry.
        private static void SummonDeckCopy(Game game, Controller controller, IEntity source, int stats)
        {
            var candidates = controller.DeckZone.OfType<Minion>().ToArray();
            if (candidates.Length == 0) return;
            Minion chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }
            Generic.Copy(controller, source, chosen, Zone.PLAY, initialize: copy =>
            {
                if (copy is Minion m)
                {
                    m.AttackDamage = stats;
                    m.BaseHealth = stats;
                }
            });
        }

        // "Your Outcast cards cost (1) less": a board-wide HAND aura that discounts only cards carrying the printed
        // OUTCAST keyword by (1). The aura ends when the minion leaves play.
        private static void ConfigureOutcastDiscount(Card card)
        {
            card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p.Card[GameTag.OUTCAST] > 0)
                }
            };
        }

        // DMF_125: shuffle the lowest-Cost card in hand (a random one among tied cheapest cards) into the deck,
        // then draw one card through the normal draw pipeline.
        private static void ShuffleLowestAndDraw(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var hand = controller.HandZone.GetAll().ToArray();
            if (hand.Length > 0)
            {
                int min = hand.Min(p => p.Cost);
                var picks = hand.Where(p => p.Cost == min).ToArray();
                IPlayable chosen;
                if (picks.Length == 1) chosen = picks[0];
                else
                {
                    game.OnRandomHappened(true);
                    chosen = picks[game.Random.Next(picks.Length)];
                }
                // Moving an existing hand card into the deck: leave the hand zone first (resetting its hand state),
                // then shuffle the physical card in so the deck gains the card rather than a duplicate.
                using (controller.HandZone.BeginCardStateMutation())
                {
                    controller.HandZone.Remove(chosen);
                    chosen.Reset();
                    Generic.ShuffleIntoDeck(controller, source, chosen);
                }
            }
            new DrawTask().Process(game, controller, source, target, stack);
        }

        // DMF_225: deal spell-damage-scaled 2 to the minion; when it is mortally wounded by that hit, add a fresh
        // Temporary copy of the spell to the hand (burned normally if the hand is full).
        private static void ThrowGlaive(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim) || victim.Zone?.Type != Zone.PLAY) return;
            new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (!(victim.IsDead || victim.ToBeDestroyed)) return;
            var copy = Entity.FromCard(controller, Cards.FromId("DMF_225"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase.Invoke(controller, copy);
            if (copy.Zone != controller.HandZone) return;
            TemporaryRules.Make(copy);
        }

        // YOP_009: resurrect one recorded friendly death at each printed Cost 1, 2 and 3 (random among ties).
        private static void Rally(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var deaths = game.HistoryFacts.Query.FriendlyDeaths(controller.Id).ToArray();
            if (deaths.Length == 0) return;
            for (int cost = 1; cost <= 3; cost++)
            {
                if (controller.BoardZone.IsFull) break;
                var candidates = deaths.Where(d => d.Definition.ReadDefinition().Cost == cost).ToArray();
                if (candidates.Length == 0) continue;
                var chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                ComplexTask.SummonRecordedDeath(controller, source, chosen);
            }
        }

        // YOP_016: cast one Secret held in hand (moving it to the Secret zone and activating its trigger), then draw.
        private static void SparkjoyCheat(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var secrets = controller.HandZone.GetAll().Where(p => p.Card.IsSecret && p is Spell).ToArray();
            if (secrets.Length == 0 || controller.SecretZone.IsFull) return;
            var chosen = secrets.Length == 1 ? secrets[0] : secrets[game.Random.Next(secrets.Length)];
            if (secrets.Length > 1) game.OnRandomHappened(true);
            using (controller.HandZone.BeginCardStateMutation())
            {
                controller.HandZone.Remove(chosen);
                chosen.Reset();
                ComplexTask.PlaceSecret((Spell)chosen);
            }
            new DrawTask().Process(game, controller, source, target, stack);
        }

        // DMF_054 / DMF_069: pick one random minion from the deck (null when no minion remains).
        private static Minion PickRandomDeckMinion(Game game, Controller controller)
        {
            var candidates = controller.DeckZone.OfType<Minion>().ToArray();
            if (candidates.Length == 0) return null;
            if (candidates.Length == 1) return candidates[0];
            game.OnRandomHappened(true);
            return candidates[game.Random.Next(candidates.Length)];
        }

        // DMF_090: "Give all Beasts in your hand +X/+X": only hand cards carrying the Beast minion type are buffed.
        private static ISimpleTask BeastHandBuff(string enchantId) => ComplexTask.Create(
            new IncludeTask(EntityType.HAND),
            new FilterStackTask(new SelfCondition(p => p.Card.IsRace(Race.BEAST))),
            new AddEnchantmentTask(enchantId, EntityType.STACK));

        // DMF_163t: fill the controller's remaining board slots with copies of the played Carnival Clown.
        private static void FillBoardWithCopies(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int space = controller.BoardZone.FreeSpace;
            for (int i = 0; i < space && !controller.BoardZone.IsFull; i++)
                new SummonCopyTask(EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // DMF_526: draw a Rush minion; the corrupted version then gives it +2/+1 while it is in hand.
        private static void DrawRushMinion(Game game, Controller controller, IEntity source, bool buff)
        {
            var candidates = controller.DeckZone.OfType<Minion>().Where(m => m.IsRush).ToArray();
            if (candidates.Length == 0) return;
            Minion chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }
            Generic.Draw(controller, chosen);
            if (!buff || chosen.Zone != controller.HandZone) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_526e"), (IPlayable)source, chosen);
        }

        // YOP_007: reduce the Cost of every Corrupt (1524) and Corrupted (1551) card in hand and deck by (2).
        private static void DiscountCorruptCards(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var cards = controller.HandZone.GetAll().Concat(controller.DeckZone.GetAll()).ToArray();
            var enchant = Cards.FromId("YOP_007e");
            foreach (var p in cards)
            {
                if (p.Card[CorruptTag] == 1 || p.Card[CorruptedTag] == 1)
                    Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, p);
            }
        }

        // DMF_062: the controller played an Elemental last turn (shared history counter).
        private static bool ElementalPlayedLastTurn(IPlayable source) => source.Controller.NumElementalsPlayedLastTurn > 0;

        // DMF_069: draw a random minion and give it +3/+3 while it is in hand.
        private static void DrawMinionAndGrow(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var minion = PickRandomDeckMinion(game, controller);
            if (minion == null) return;
            Generic.Draw(controller, minion);
            if (minion.Zone == controller.HandZone)
                Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_069e"), (IPlayable)source, minion);
        }

        // DMF_113: draw two random distinct minions; only when both are Demons still in hand, reduce both costs by (2).
        private static void DrawTwoMinionsAndDiscountDemons(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = controller.DeckZone.OfType<Minion>().ToList();
            var drawn = new List<Minion>();
            for (int i = 0; i < 2 && pool.Count > 0; i++)
            {
                int index = pool.Count == 1 ? 0 : game.Random.Next(pool.Count);
                if (pool.Count > 1) game.OnRandomHappened(true);
                var pick = pool[index];
                pool.RemoveAt(index);
                Generic.Draw(controller, pick);
                drawn.Add(pick);
            }
            if (drawn.Count != 2 || !drawn.All(m => m.Card.IsRace(Race.DEMON))) return;
            foreach (var m in drawn)
                if (m.Zone == controller.HandZone)
                    Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_113e"), (IPlayable)source, m);
        }

        // DMF_188: add a copy of every Corrupted card this player has played (history CORRUPTED-tagged definitions),
        // each costing (0) this turn through the printed DMF_188e2 enchantment.
        private static void YShaarjDefiler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var plays = game.HistoryFacts.Query.Plays().Where(f => f.ControllerId == controller.Id && f.DefinitionKnown).ToArray();
            var corrupted = new List<Card>();
            foreach (var play in plays)
            {
                Card definition = play.Definition.Materialize();
                if (definition != null && definition[CorruptedTag] == 1) corrupted.Add(definition);
            }
            if (corrupted.Count == 0) return;
            var enchant = Cards.FromId("DMF_188e2");
            foreach (var definition in corrupted)
            {
                var copy = Entity.FromCard(controller, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase.Invoke(controller, copy);
                if (copy.Zone == controller.HandZone)
                    Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, copy);
            }
        }

        // ---------------------------------------------------------------- round 12 shared scripts

        private static int TrackerTag(IEntity entity, GameTag tag) =>
            entity.NativeTags != null && entity.NativeTags.TryGetValue(tag, out int value) ? value : 0;

        private static void SetTrackerTag(IEntity entity, GameTag tag, int value) => entity.NativeTags[tag] = value;

        private static void RemoveTracker(Controller controller, string cardId)
        {
            if (controller.AppliedEnchantments == null) return;
            foreach (var tracker in controller.AppliedEnchantments.Where(e => e.Card.IsSameCardAs(Cards.FromId(cardId))).ToArray())
                tracker.Remove();
        }

        private static bool SecretPlayedThisTurn(Controller controller) =>
            controller.NativeTags != null && controller.NativeTags.TryGetValue(SecretPlayedTurnTag, out int turn)
            && turn == controller.Game.Turn;

        // DMF_116: become a 4/4 copy of the chosen minion (card, keywords and buffs), then silence the original.
        private static void NamelessOneBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion self) || !(target is Minion chosen)) return;
            if (self.Zone?.Type != Zone.PLAY || chosen.Zone?.Type != Zone.PLAY || chosen.IsDead) return;
            new TransformCopyTask().Process(game, controller, self, chosen, stack);
            if (game.IdEntityDic[self.Id] is Minion copy)
            {
                copy.Damage = 0;
                copy.AttackDamage = 4;
                copy.BaseHealth = 4;
            }
            // Copy first, silence second: the new body keeps the copied text/keywords, the original loses them.
            chosen.Silence();
        }

        // DMF_229: draw a card, remember the exact drawn entity on the printed Stepping tracker for this turn, and
        // when that entity is played this turn give the hero +4 Attack this turn through the printed Stilts enchantment.
        private static void StiltstepperBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            RemoveTracker(controller, "DMF_229e2");
            IPlayable drawn = Generic.Draw(controller);
            if (drawn == null) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_229e2"), (IPlayable)source, controller);
            var tracker = controller.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "DMF_229e2");
            if (tracker == null) return;
            SetTrackerTag(tracker, TrackerDrawn1, drawn.Id);
            SetTrackerTag(tracker, TrackerTurn, game.Turn);
        }

        private static void StiltstepperPlayed(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var played = game.CurrentEventData?.EventSource as IPlayable;
            var tracker = controller.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "DMF_229e2");
            if (played == null || tracker == null) return;
            if (TrackerTag(tracker, TrackerTurn) != game.Turn)
            {
                tracker.Remove();
                return;
            }
            if (played.Id != TrackerTag(tracker, TrackerDrawn1)) return;
            tracker.Remove();
            new AddEnchantmentTask("DMF_229e", EntityType.HERO).Process(game, controller, source, target, stack);
        }

        // DMF_249: draw two cards and remember both drawn entities on the printed Acrobatics tracker for this turn.
        private static void AcrobaticsCast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            RemoveTracker(controller, "DMF_249e");
            IPlayable first = Generic.Draw(controller);
            IPlayable second = Generic.Draw(controller);
            if (first == null && second == null) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_249e"), (IPlayable)source, controller);
            var tracker = controller.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "DMF_249e");
            if (tracker == null) return;
            SetTrackerTag(tracker, TrackerDrawn1, first?.Id ?? 0);
            SetTrackerTag(tracker, TrackerDrawn2, second?.Id ?? 0);
            SetTrackerTag(tracker, TrackerTurn, game.Turn);
        }

        private static void AcrobaticsPlayed(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var played = game.CurrentEventData?.EventSource as IPlayable;
            var tracker = controller.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "DMF_249e");
            if (played == null || tracker == null) return;
            if (TrackerTag(tracker, TrackerTurn) != game.Turn)
            {
                tracker.Remove();
                return;
            }
            int firstId = TrackerTag(tracker, TrackerDrawn1);
            int secondId = TrackerTag(tracker, TrackerDrawn2);
            if (played.Id != firstId && played.Id != secondId) return;
            if (played.Id == firstId) SetTrackerTag(tracker, TrackerPlayed1, 1);
            if (played.Id == secondId) SetTrackerTag(tracker, TrackerPlayed2, 1);
            if (TrackerTag(tracker, TrackerPlayed1) == 1 && TrackerTag(tracker, TrackerPlayed2) == 1)
            {
                tracker.Remove();
                new DrawTask(2).Process(game, controller, source, target, stack);
            }
        }

        // DMF_534: snapshot every deck minion's current Cost and Attack, then swap them (Health is untouched).
        private static void DeckOfChaos(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var swapped = controller.DeckZone.OfType<Minion>()
                .Select(m => (Minion: m, Cost: m.Cost, Attack: m.AttackDamage)).ToArray();
            foreach (var item in swapped)
            {
                CostRules.AddModifier(item.Minion, EffectOperator.SET, item.Attack);
                item.Minion.AttackDamage = item.Cost;
            }
            game.DeathProcessingAndAuraUpdate();
        }

        // YOP_008: after a resolved heal, each active Lightsteed on the healer's board gives the affected minion +2 Health.
        internal static void OnHealed(IPlayable source, ICharacter target)
        {
            if (source == null || !(target is Minion minion) || minion.Zone?.Type != Zone.PLAY || minion.IsDead) return;
            var owner = source.Controller;
            if (owner?.BoardZone == null) return;
            int steeds = owner.BoardZone.Interactable.Count(m => m.Card.Id == "YOP_008" && !m.IsSilenced
                && !m.ToBeDestroyed && m.Health > 0);
            if (steeds == 0) return;
            var enchant = Cards.FromId("YOP_008e");
            for (int i = 0; i < steeds; i++)
                Generic.AddEnchantmentBlock(source.Game, enchant, source, minion);
        }

        // YOP_006: the chosen enemy minion attacks random other minions until it dies.
        private static void HysteriaCast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion chosen)) return;
            var previous = game.CurrentEventData;
            try
            {
                while (!chosen.IsDead && chosen.Zone == chosen.Controller.BoardZone && chosen.Health > 0)
                {
                    var defenders = controller.BoardZone.Interactable.Concat(chosen.Controller.BoardZone.Interactable)
                        .Where(m => m.Id != chosen.Id && !m.Untouchable && !m.IsDead && m.Health > 0).ToArray();
                    if (defenders.Length == 0) break;
                    var defender = defenders.Length == 1 ? defenders[0] : defenders[game.Random.Next(defenders.Length)];
                    if (defenders.Length > 1) game.OnRandomHappened(true);
                    if (!Generic.AttackBlock(chosen.Controller, chosen, defender, true, true)) break;
                    game.CurrentEventData = previous;
                }
            }
            finally { game.CurrentEventData = previous; }
        }

        // DMF_108: transform every spell in the controller's deck into a random collectible spell costing (3) more,
        // keeping the original Cost.
        private static void DeckOfLunacy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spells = controller.DeckZone.OfType<Spell>().ToArray();
            foreach (var spell in spells)
            {
                int keptCost = spell.Cost;
                int targetCost = keptCost + 3;
                var pool = Cards.All.Where(c => c.Collectible && c.Type == CardType.SPELL && c.AssetId > 0 && c.Cost == targetCost).ToArray();
                if (pool.Length == 0) continue;
                game.OnRandomHappened(true);
                Card replacement = pool[game.Random.Next(pool.Length)];
                IPlayable transformed = Generic.ChangeEntityBlock(controller, spell, replacement, false);
                if (transformed is Playable playable)
                    CostRules.AddModifier(playable, EffectOperator.SET, keptCost);
            }
            game.DeathProcessingAndAuraUpdate();
        }

        // YOP_004: the nine Prime Legendary minions generated by Envoy Rustwix (Ashes of Outland).
        private static readonly string[] PrimeLegendaryMinions =
        {
            "BT_713t", "BT_197t", "BT_109t", "BT_309t", "BT_123t", "BT_019t", "BT_210t", "BT_028t", "BT_136t"
        };

        private static void ShufflePrimeMinions(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = PrimeLegendaryMinions.Select(Cards.FromId).Where(c => c != null).ToArray();
            if (pool.Length == 0) return;
            IPlayable sender = source as IPlayable ?? controller.Hero;
            for (int i = 0; i < 3; i++)
            {
                game.OnRandomHappened(true);
                Card prime = pool[game.Random.Next(pool.Length)];
                Generic.ShuffleIntoDeck(controller, sender, Entity.FromCard(controller, prime));
            }
        }

        // YOP_012: an active Deathwarden on either board suppresses every Deathrattle activation.
        internal static bool DeathrattlesBlocked(Game game)
        {
            if (game == null) return false;
            return game.Player1.BoardZone.AnyInteractable(ActiveDeathwarden) || game.Player2.BoardZone.AnyInteractable(ActiveDeathwarden);
        }

        private static bool ActiveDeathwarden(Minion m) =>
            m.Card.Id == "YOP_012" && !m.IsSilenced && !m.ToBeDestroyed && m.Health > 0;

        // DMF_089: summon a random minion from the deck, force it to attack the enemy hero, then destroy it.
        private static void MaximaBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = controller.DeckZone.OfType<Minion>().ToArray();
            if (candidates.Length == 0) return;
            Minion chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }
            Generic.RemoveFromZone.Invoke(controller, chosen);
            Generic.SummonBlock.Invoke(game, chosen, -1, source);
            if (chosen.Zone?.Type != Zone.PLAY || chosen.IsDead) return;
            var previous = game.CurrentEventData;
            try { Generic.AttackBlock(controller, chosen, controller.Opponent.Hero, true, true); }
            finally { game.CurrentEventData = previous; }
            if (chosen.Zone == controller.BoardZone && !chosen.IsDead && chosen.Health > 0)
                chosen.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }

        // DMF_109: draw 1 card, +1 for each friendly Secret that has triggered this game, capped at 4.
        private static void SaygeBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int triggered = controller.NativeTags != null
                && controller.NativeTags.TryGetValue(SecretTriggeredCountTag, out int count) ? count : 0;
            int draw = Math.Min(4, 1 + triggered);
            new DrawTask(draw).Process(game, controller, source, target, stack);
        }

        internal static void OnSecretRevealed(Controller controller)
        {
            if (controller == null || !controller.Game.TracksBranchAndSecretHistory) return;
            int triggered = controller.NativeTags != null
                && controller.NativeTags.TryGetValue(SecretTriggeredCountTag, out int count) ? count : 0;
            controller.NativeTags[SecretTriggeredCountTag] = triggered + 1;
        }

        // DMF_513: summon a copy of the enemy minion that just attacked the Secret owner's hero, with Stealth.
        private static void ShadowCloneSummon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(game.CurrentEventData?.EventSource is Minion attacker) || attacker.Controller != controller.Opponent) return;
            if (controller.BoardZone.IsFull) return;
            Generic.Copy(controller, (IPlayable)source, attacker, Zone.PLAY, initialize: copy =>
            {
                if (copy is Minion m) m.HasStealth = true;
            });
        }

        // DMF_224: summon up to seven 1/1 Rush Illidari Initiates and record the ones that actually entered play.
        private static void ExpendablePerformers(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            ClearExpendableState(controller);
            int expected = 0;
            for (int i = 0; i < 7 && !controller.BoardZone.IsFull; i++)
            {
                var token = (Minion)Entity.FromCard(controller, Cards.FromId("BT_036t"));
                Generic.SummonBlock.Invoke(game, token, -1, source);
                if (token.Zone?.Type != Zone.PLAY) continue;
                controller.NativeTags[(GameTag)(ExpendableFirstIdBase + expected)] = token.Id;
                controller.NativeTags[(GameTag)(ExpendableFirstDeadBase + expected)] = 0;
                expected++;
            }
            if (expected == 0) return;
            controller.NativeTags[ExpendableCountTag] = expected;
            controller.NativeTags[ExpendableTurnTag] = game.Turn;
        }

        private static void ClearExpendableState(Controller controller)
        {
            if (controller?.NativeTags == null) return;
            controller.NativeTags[ExpendableCountTag] = 0;
            controller.NativeTags[ExpendableTurnTag] = 0;
        }

        // DMF_224: track deaths of the recorded first-wave Illidari; when all of them die this turn, summon one
        // untracked second wave of seven (filling available board slots).
        internal static void OnMinionDied(Minion dead)
        {
            if (dead == null) return;
            var controller = dead.Controller;
            if (controller?.Game == null || controller.NativeTags == null) return;
            if (!controller.NativeTags.TryGetValue(ExpendableCountTag, out int count) || count <= 0) return;
            var game = controller.Game;
            if (!controller.NativeTags.TryGetValue(ExpendableTurnTag, out int turn) || turn != game.Turn)
            {
                ClearExpendableState(controller);
                return;
            }
            int matched = -1;
            for (int i = 0; i < count; i++)
                if (controller.NativeTags.TryGetValue((GameTag)(ExpendableFirstIdBase + i), out int id) && id == dead.Id)
                {
                    matched = i;
                    break;
                }
            if (matched < 0) return;
            controller.NativeTags[(GameTag)(ExpendableFirstDeadBase + matched)] = 1;
            for (int i = 0; i < count; i++)
                if (!controller.NativeTags.TryGetValue((GameTag)(ExpendableFirstDeadBase + i), out int deadFlag) || deadFlag == 0)
                    return;
            ClearExpendableState(controller);
            for (int i = 0; i < 7 && !controller.BoardZone.IsFull; i++)
            {
                var token = (Minion)Entity.FromCard(controller, Cards.FromId("BT_036t"));
                Generic.SummonBlock.Invoke(game, token, -1, dead);
            }
        }

        // DMF_524: give one random Mech, one random Dragon and one random Pirate in hand +1/+1.
        private static void BatonAfterAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var race in new[] { Race.MECHANICAL, Race.DRAGON, Race.PIRATE })
            {
                var candidates = controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(race)).ToArray();
                if (candidates.Length == 0) continue;
                Minion chosen;
                if (candidates.Length == 1) chosen = candidates[0];
                else
                {
                    game.OnRandomHappened(true);
                    chosen = candidates[game.Random.Next(candidates.Length)];
                }
                Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_524e"), (IPlayable)source, chosen);
            }
        }

        // DMF_087: enable the shared combat-excess calculation only for an attack on a living minion that can take
        // the lethal damage (no Divine Shield/Immune); clear it for hero attacks and shielded targets.
        private static void TramplingRhinoPrepare(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion self)) return;
            var victim = game.CurrentEventData?.EventTarget as Minion;
            bool trample = victim != null && victim.Health > 0 && !victim.ToBeDestroyed && !victim.Untouchable
                && !victim.HasDivineShield && !victim.IsImmune;
            if (trample) self.NativeTags[DeathContextRules.ExcessCombat] = 1;
            else self.NativeTags.Remove(DeathContextRules.ExcessCombat);
        }
    }
}
