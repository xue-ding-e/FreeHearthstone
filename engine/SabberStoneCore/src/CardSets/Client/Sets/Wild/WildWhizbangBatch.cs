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
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Whizbang's Workshop (TOY_/*, MIS_* mini-set) batch from the pinned 37.2 catalog. Official DBF/name/text only;
    /// every script is registered as an effect module and excluded from the legacy random pools.
    ///
    /// Shared keyword rules added by this batch:
    ///  - Miniaturize (client tag 3318): after this minion is played, get its printed "Mini" token (1/1, Cost 1) in hand.
    ///  - Gigantify (client tag 3399): after this minion is played, get its printed "Gigantic" token (8/8, Cost 8) in hand.
    /// The tokens are real official cards in the pinned facts (TOY_307t, MIS_300t, ...); playing the token is an ordinary
    /// play of that token and does not generate a second copy (the tokens carry no Miniaturize/Gigantify tag).
    /// </summary>
    internal static partial class WildWhizbangBatch
    {
        private const int Whizbang = 1897;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            WildEffectHooks.MinigameMinionPlayed = OnMinionPlayed;
            WildEffectHooks.CardTraded = OnCardTraded;
            WildEffectHooks.DoubleSpellDamageBonus = OwloniusActive;
            WildEffectHooks.CorpsesGained = OnCorpsesGained;
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            RegisterFirstEditions(Add);
            ApplyCompletion(Add);

            // ============================================================ NEUTRAL

            // [TOY_000] Tar Slime — 1-mana 0/3 Neutral Common minion, Taunt.
            // Taunt. Has +2 Attack during your opponent's turn.
            Add(102337, "TOY_000", card =>
            {
                Expect(card, "TOY_000", "Tar Slime", CardType.MINION, 1, CardClass.NEUTRAL, Rarity.COMMON);
                if (card.ATK != 0 || card.Health != 3 || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: TOY_000");
                // A restless self-aura re-evaluates each turn: +2 Attack only while the opponent is the current player.
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.SELF, Effects.Attack_N(2))
                    {
                        Condition = SelfCondition.IsOpTurn,
                        Restless = true
                    }
                };
            });

            // [TOY_006] Scarab Keychain — 1-mana 1/1 Neutral Common minion.
            // Battlecry: Discover a 2-Cost card.
            Add(102347, "TOY_006", card =>
            {
                Expect(card, "TOY_006", "Scarab Keychain", CardType.MINION, 1, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TOY_006/v1",
                        new DiscoverThenContinueTask(TwoCostOffers, MarkDiscover),
                        new CustomTask(PutDiscoveredCardInHand))
                };
            });

            // [TOY_350] Painted Canvasaur — 2-mana 3/2 Hunter Rare Beast, Battlecry.
            // Battlecry: Give each other friendly Beast a random Bonus Effect.
            Add(103143, "TOY_350", card =>
            {
                Expect(card, "TOY_350", "Painted Canvasaur", CardType.MINION, 2, CardClass.HUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        // BonusEffects owns the 8-keyword pool and its official actor enchantments (TTN_719e*).
                        foreach (var beast in c.BoardZone.Interactable
                                     .Where(m => m.Id != s.Id && !m.IsDead && m.IsRace(Race.BEAST)).ToArray())
                            BonusEffects.GiveRandom(beast, (IPlayable)s, 1);
                    })
                };
            });

            // [TOY_352] Fetch! — 1-mana Hunter Common spell.
            // Draw a minion. If it's a Beast, draw a spell.
            Add(103146, "TOY_352", card =>
            {
                Expect(card, "TOY_352", "Fetch!", CardType.SPELL, 1, CardClass.HUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var minion = ctx.DrawWhere(p => p is Minion);
                        if (minion != null && minion.Card.IsRace(Race.BEAST))
                            ctx.DrawWhere(p => p.Card.Type == CardType.SPELL);
                    })
                };
            });

            // [TOY_353] Patchwork Pals — 2-mana Hunter Rare spell.
            // Get all 3 Animal Companions. They cost (1) less.
            Add(103153, "TOY_353", card =>
            {
                Expect(card, "TOY_353", "Patchwork Pals", CardType.SPELL, 2, CardClass.HUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (string id in new[] { "NEW1_032", "NEW1_033", "NEW1_034" })
                        {
                            var companion = Entity.FromCard(c, Cards.FromId(id),
                                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                            CostRules.AddModifier((Playable)companion, EffectOperator.SUB, 1);
                            Generic.AddHandPhase(c, companion);
                        }
                    })
                };
            });

            // [TOY_354] R.C. Rampage — 4-mana Hunter Rare spell.
            // Summon six 1/1 Hounds. Any that can't fit give the others +1/+1.
            Add(103154, "TOY_354", card =>
            {
                Expect(card, "TOY_354", "R.C. Rampage", CardType.SPELL, 4, CardClass.HUNTER, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(RCRampage) };
            });
            Add(113215, "TOY_354e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
                });

            // [TOY_356] Toyrannosaurus — 7-mana 7/7 Hunter Common Beast, Rush.
            // Rush. Deathrattle: Deal 7 damage to a random enemy.
            Add(103162, "TOY_356", card =>
            {
                Expect(card, "TOY_356", "Toyrannosaurus", CardType.MINION, 7, CardClass.HUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 7)
                };
            });

            // [TOY_358] Remote Control — 2-mana 1/3 Hunter Common weapon.
            // After your hero attacks, summon a 1/1 Hound.
            Add(103167, "TOY_358", card =>
            {
                Expect(card, "TOY_358", "Remote Control", CardType.WEAPON, 2, CardClass.HUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new SummonTask("TOY_358t")
                    }
                };
            });
            Add(103168, "TOY_358t");

            // [TOY_370] Triplewick Trickster — 4-mana 2/3 Mage Common minion.
            // Battlecry: Deal 2 damage to a random enemy, three times.
            Add(103266, "TOY_370", card =>
            {
                Expect(card, "TOY_370", "Triplewick Trickster", CardType.MINION, 4, CardClass.MAGE, Rarity.COMMON);
                card.Power = new Power
                {
                    // Three independent 2-damage hits; each re-rolls over the living enemy characters (hero included).
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        SplitHits.Inline(g, c, s, 3,
                            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2), deathProcessing: true))
                };
            });

            // [TOY_382] Careless Crafter — 3-mana 3/3 Priest Common minion, Deathrattle.
            // Deathrattle: Get two 0-Cost Bandages that restore #3 Health.
            Add(103493, "TOY_382", card =>
            {
                Expect(card, "TOY_382", "Careless Crafter", CardType.MINION, 3, CardClass.PRIEST, Rarity.COMMON);
                // The printed Bandage token TOY_382t already has Cost 0 in the pinned facts.
                card.Power = new Power { DeathrattleTask = new AddCardTo("TOY_382t", EntityType.HAND, 2) };
            });
            Add(104566, "TOY_382t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new HealTask(3, EntityType.TARGET) };
            });

            // [TOY_384] Purifying Power — 2-mana Priest Common Holy spell.
            // Silence all friendly minions, then give them +1/+2.
            Add(108518, "TOY_384", card =>
            {
                Expect(card, "TOY_384", "Purifying Power", CardType.SPELL, 2, CardClass.PRIEST, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new SilenceTask(EntityType.MINIONS),
                        new AddEnchantmentTask("TOY_384e", EntityType.MINIONS))
                };
            });
            Add(113216, "TOY_384e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });

            // [TOY_390] Clearance Promoter — 3-mana 3/2 Neutral Common minion, Deathrattle.
            // Deathrattle: Reduce the Cost of two spells in your hand by (1).
            Add(103509, "TOY_390", card =>
            {
                Expect(card, "TOY_390", "Clearance Promoter", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power { DeathrattleTask = new CustomTask(ClearancePromoter) };
            });
            Add(103510, "TOY_390e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // [TOY_516] Bargain Bin Buccaneer — 3-mana 3/2 Rogue Common Pirate, Rush, Combo.
            // Rush. Combo: Summon a copy of this.
            Add(103488, "TOY_516", card =>
            {
                Expect(card, "TOY_516", "Bargain Bin Buccaneer", CardType.MINION, 3, CardClass.ROGUE, Rarity.COMMON);
                // ComboTask runs only when the Combo keyword was activated by another card played this turn.
                card.Power = new Power { ComboTask = new SummonCopyTask(EntityType.SOURCE) };
            });

            // ============================================================ WARRIOR

            // [TOY_606] Testing Dummy — 6-mana 4/8 Warrior Common Mech, Taunt, Deathrattle.
            // Taunt. Deathrattle: Deal 8 damage randomly split among all enemy minions.
            Add(103442, "TOY_606", card =>
            {
                Expect(card, "TOY_606", "Testing Dummy", CardType.MINION, 6, CardClass.WARRIOR, Rarity.COMMON);
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                        SplitHits.Inline(g, c, s, 8,
                            ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1), deathProcessing: true))
                };
            });

            // [TOY_641] Umpire's Grasp — 4-mana 3/2 Demon Hunter Common weapon, Deathrattle.
            // Deathrattle: Draw a Demon and reduce its Cost by (2).
            Add(104510, "TOY_641", card =>
            {
                Expect(card, "TOY_641", "Umpire's Grasp", CardType.WEAPON, 4, CardClass.DEMONHUNTER, Rarity.COMMON);
                card.Power = new Power { DeathrattleTask = new CustomTask(DrawDemonAndDiscount) };
            });

            // [TOY_642] Ball Hog — 4-mana 3/3 Demon Hunter Common minion, Lifesteal.
            // Lifesteal. Battlecry and Deathrattle: Deal 3 damage to the lowest Health enemy.
            Add(104511, "TOY_642", card =>
            {
                Expect(card, "TOY_642", "Ball Hog", CardType.MINION, 4, CardClass.DEMONHUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new CustomTask(DamageLowestHealthEnemy),
                    DeathrattleTask = new CustomTask(DamageLowestHealthEnemy)
                };
            });

            // [TOY_646] Messmaker — 3-mana 1/3 Neutral Common minion, Lifesteal, Taunt, Deathrattle.
            // Lifesteal, Taunt. Deathrattle: Deal 1 damage to all enemies.
            Add(104519, "TOY_646", card =>
            {
                Expect(card, "TOY_646", "Messmaker", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power { DeathrattleTask = new DamageTask(1, EntityType.ENEMIES) };
            });

            // [TOY_811] Tigress Plushy — 3-mana 3/2 Paladin Common Beast, Miniaturize.
            // Miniaturize. Rush, Lifesteal, Divine Shield.
            Add(103633, "TOY_811", card =>
            {
                Expect(card, "TOY_811", "Tigress Plushy", CardType.MINION, 3, CardClass.PALADIN, Rarity.COMMON);
                AddMiniaturize(card, "TOY_811t");
            });
            Add(103637, "TOY_811t");

            // [TOY_814] Bucket of Soldiers — 3-mana 0/2 Neutral Common minion, Deathrattle.
            // Deathrattle: Summon five 1/1 Soldiers with random Bonus Effects.
            Add(103631, "TOY_814", card =>
            {
                Expect(card, "TOY_814", "Bucket of Soldiers", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power { DeathrattleTask = new CustomTask(BucketOfSoldiers) };
            });
            // The eight printed Toy Soldier tokens are exactly the eight Bonus Effect keywords.
            for (int i = 0; i < ToySoldiers.Length; i++)
                Add(ToySoldierDbf[i], ToySoldiers[i]);

            // [TOY_824] Darkthorn Quilter — 4-mana 2/4 Death Knight Common minion.
            // At the end of your turn, deal this minion's Attack damage randomly split among enemies.
            Add(104634, "TOY_824", card =>
            {
                Expect(card, "TOY_824", "Darkthorn Quilter", CardType.MINION, 4, CardClass.DEATHKNIGHT, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(DarkthornQuilter) }
                };
            });

            // [TOY_881] Fancy Packaging — 1-mana Paladin Common spell.
            // Give a minion with Divine Shield +2/+3.
            Add(104869, "TOY_881", card =>
            {
                Expect(card, "TOY_881", "Fancy Packaging", CardType.SPELL, 1, CardClass.PALADIN, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, target) => target is Minion minion && minion.HasDivineShield;
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TOY_881e", EntityType.TARGET) };
            });
            Add(112466, "TOY_881e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)) });

            // [TOY_891] Workshop Janitor — 5-mana 5/5 Neutral Common minion.
            // Battlecry: If you control a location, draw 2 cards.
            Add(105489, "TOY_891", card =>
            {
                Expect(card, "TOY_891", "Workshop Janitor", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BoardZone.GetLocations().Any()) new DrawTask(2).Process(g, c, s, t, stack);
                    })
                };
            });

            // [TOY_908] Fireworker — 5-mana 5/5 Warrior Rare minion, Deathrattle.
            // Deathrattle: Summon two 1/1 Boom Bots. WARNING: Bots may explode.
            Add(102408, "TOY_908", card =>
            {
                Expect(card, "TOY_908", "Fireworker", CardType.MINION, 5, CardClass.WARRIOR, Rarity.RARE);
                // GVG_110t Boom Bot is the existing legacy token (1/1, Deathrattle: Deal 1-4 damage to a random enemy).
                card.Power = new Power { DeathrattleTask = new SummonTask("GVG_110t", 2, SummonSide.DEATHRATTLE) };
            });

            // [TOY_914] Wretched Queen — 8-mana 4/4 Warlock Common minion, Taunt, Deathrattle.
            // Taunt. Deathrattle: Summon two 4/6 Knights with Taunt.
            Add(104854, "TOY_914", card =>
            {
                Expect(card, "TOY_914", "Wretched Queen", CardType.MINION, 8, CardClass.WARLOCK, Rarity.COMMON);
                card.Power = new Power { DeathrattleTask = new SummonTask("TOY_914t", 2, SummonSide.DEATHRATTLE) };
            });
            Add(106281, "TOY_914t");

            // ============================================================ SHAMAN

            // [TOY_500] Baking Soda Volcano — 4-mana Shaman Rare Fire spell, Lifesteal, Overload (1).
            // Lifesteal. Deal $10 damage randomly split among all minions. Overload: (1).
            Add(103079, "TOY_500", card =>
            {
                Expect(card, "TOY_500", "Baking Soda Volcano", CardType.SPELL, 4, CardClass.SHAMAN, Rarity.RARE);
                // The client OVERLOAD tag is a boolean marker in the pinned export; the engine reads this amount.
                card.Overload = 1;
                card.Power = new Power
                {
                    // Ten 1-damage hits: spell damage adds to the count, each hit re-rolls over living minions and
                    // death processing clears dead ones before the next hit. DamageTask reports Lifesteal per hit.
                    PowerTask = SplitHits.Inline(10,
                        ComplexTask.DamageRandomTargets(1, EntityType.ALLMINIONS, 1), true, true)
                };
            });

            // [TOY_503] Shining Sentinel — 7-mana 3/7 Shaman Epic minion, Taunt, Elusive.
            // Taunt, Elusive. Battlecry: Summon a copy of this.
            Add(103119, "TOY_503", card =>
            {
                Expect(card, "TOY_503", "Shining Sentinel", CardType.MINION, 7, CardClass.SHAMAN, Rarity.EPIC);
                card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE) };
            });

            // [TOY_513] Sand Art Elemental — 4-mana 4/4 Shaman Common Elemental, Miniaturize.
            // Miniaturize. Battlecry: Give your hero +1 Attack and Windfury this turn.
            Add(103379, "TOY_513", card =>
            {
                Expect(card, "TOY_513", "Sand Art Elemental", CardType.MINION, 4, CardClass.SHAMAN, Rarity.COMMON);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TOY_513e", EntityType.HERO) };
                AddMiniaturize(card, "TOY_513t");
            });
            Add(103380, "TOY_513t", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TOY_513e", EntityType.HERO) });
            Add(105506, "TOY_513e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Windfury) { IsOneTurnEffect = true } });

            // ============================================================ ROGUE

            // [TOY_505] Toy Boat — 2-mana 2/3 Rogue Common Pirate.
            // After you summon a Pirate, draw a card.
            Add(103164, "TOY_505", card =>
            {
                Expect(card, "TOY_505", "Toy Boat", CardType.MINION, 2, CardClass.ROGUE, Rarity.COMMON);
                card.Power = new Power
                {
                    // AFTER_SUMMON on MINIONS never fires for Toy Boat's own summon; later friendly Pirates (played or
                    // summoned) draw one card. MINIONS restricts the predicate's event source to the summoned Pirate.
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = SelfCondition.IsRace(Race.PIRATE),
                        SingleTask = new DrawTask(1)
                    }
                };
            });

            // [TOY_520] not in this batch.

            // ============================================================ HUNTER (continued)

            // [TOY_351]/[TOY_355]/[TOY_357]/[TOY_359] are not in this batch.

            // ============================================================ MINIATURIZE / GIGANTIFY / SPECIAL

            // [MIS_300] Snuggle Teddy — 3-mana 2/4 Druid Common minion, Gigantify.
            // Gigantify. Elusive, Lifesteal, Taunt.
            Add(108615, "MIS_300", card =>
            {
                Expect(card, "MIS_300", "Snuggle Teddy", CardType.MINION, 3, CardClass.DRUID, Rarity.COMMON);
                AddGigantify(card, "MIS_300t");
            });
            Add(108616, "MIS_300t");

            // [MIS_306] Rocket Hopper — 5-mana 10/10 Shaman Common Elemental.
            // Rush. Overload: (4).
            Add(108624, "MIS_306", card =>
            {
                Expect(card, "MIS_306", "Rocket Hopper", CardType.MINION, 5, CardClass.SHAMAN, Rarity.COMMON);
                if (!card.Rush || card[GameTag.OVERLOAD] != 1)
                    throw new InvalidOperationException("Unexpected printed card: MIS_306");
                card.Overload = 4;
            });

            // [MIS_712] Toyrantus — 6-mana 7/7 Druid Legendary Beast, Taunt, Elusive.
            // Taunt, Elusive. Battlecry: If you have 10 Mana Crystals, gain +7/+7.
            Add(105582, "MIS_712", card =>
            {
                Expect(card, "MIS_712", "Toyrantus", CardType.MINION, 6, CardClass.DRUID, Rarity.LEGENDARY);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BaseMana >= 10 && s is Minion body && body.Zone == c.BoardZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("MIS_712e"), (IPlayable)s, body);
                    })
                };
            });
            Add(114221, "MIS_712e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(7), Effects.Health_N(7)) });

            // [TOY_380] Clay Matriarch — 6-mana 3/7 Priest Rare minion, Miniaturize, Taunt, Deathrattle.
            // Miniaturize. Taunt. Deathrattle: Summon a 4/4 Whelp with Elusive.
            Add(103491, "TOY_380", card =>
            {
                Expect(card, "TOY_380", "Clay Matriarch", CardType.MINION, 6, CardClass.PRIEST, Rarity.RARE);
                card.Power = new Power { DeathrattleTask = new SummonTask("TOY_380t2", SummonSide.DEATHRATTLE) };
                AddMiniaturize(card, "TOY_380t");
            });
            Add(104572, "TOY_380t", card =>
                card.Power = new Power { DeathrattleTask = new SummonTask("TOY_380t2", SummonSide.DEATHRATTLE) });
            Add(107774, "TOY_380t2");

            // ============================================================ ORIGAMI, GOLEM, HYDRA (NEUTRAL)

            // [TOY_893] Nesting Golem — 4-mana 4/3 Neutral Common Undead, Deathrattle.
            // Deathrattle: Resummon this with -1/-1.
            Add(105490, "TOY_893", card =>
            {
                Expect(card, "TOY_893", "Nesting Golem", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.COMMON);
                if (card.ATK != 4 || card.Health != 3 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed card: TOY_893");
                card.Power = new Power { DeathrattleTask = new CustomTask(NestingGolem) };
            });

            // [TOY_894] Origami Frog — 5-mana 1/4 Neutral Common Beast, Rush, Battlecry.
            // Rush. Battlecry: Swap Attack with another minion.
            Add(105491, "TOY_894", card =>
            {
                Expect(card, "TOY_894", "Origami Frog", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(OrigamiSwapAttack) };
            });
            Add(105492, "TOY_894e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } });

            // [TOY_895] Origami Crane — 4-mana 4/1 Neutral Rare Beast, Taunt, Battlecry.
            // Taunt. Battlecry: Swap Health with another minion.
            Add(105493, "TOY_895", card =>
            {
                Expect(card, "TOY_895", "Origami Crane", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(OrigamiSwapHealth) };
            });
            Add(106491, "TOY_895e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(0)) { UseScriptTag = true } });

            // [TOY_896] Origami Dragon — 6-mana 1/1 Neutral Epic Dragon, Divine Shield, Lifesteal, Battlecry.
            // Divine Shield, Lifesteal. Battlecry: Swap stats with another minion.
            Add(105494, "TOY_896", card =>
            {
                Expect(card, "TOY_896", "Origami Dragon", CardType.MINION, 6, CardClass.NEUTRAL, Rarity.EPIC);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(OrigamiSwapStats) };
            });
            Add(106492, "TOY_896e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
                });

            // [TOY_897] Floppy Hydra — 3-mana 2/4 Neutral Rare Beast, Deathrattle.
            // Deathrattle: Shuffle a copy of this into your deck with permanently doubled Attack and Health.
            Add(105495, "TOY_897", card =>
            {
                Expect(card, "TOY_897", "Floppy Hydra", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.RARE);
                card.Power = new Power { DeathrattleTask = new CustomTask(FloppyHydra) };
            });

            // ============================================================ DEATH KNIGHT / WARLOCK

            // [TOY_826] Threads of Despair — 2-mana Death Knight Rare Shadow spell.
            // Give all minions "Deathrattle: Deal 1 damage to all minions."
            Add(104635, "TOY_826", card =>
            {
                Expect(card, "TOY_826", "Threads of Despair", CardType.SPELL, 2, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(ThreadsOfDespair) };
            });
            Add(104644, "TOY_826e", card =>
                card.Power = new Power { DeathrattleTask = new DamageTask(1, EntityType.ALLMINIONS) });

            // [TOY_828] Amateur Puppeteer — 5-mana 2/6 Death Knight Rare Undead, Miniaturize, Taunt, Deathrattle.
            // Miniaturize, Taunt. Deathrattle: Give Undead in your hand +2/+2.
            Add(104694, "TOY_828", card =>
            {
                Expect(card, "TOY_828", "Amateur Puppeteer", CardType.MINION, 5, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.Power = new Power { DeathrattleTask = new CustomTask(AmateurPuppeteer) };
                AddMiniaturize(card, "TOY_828t");
            });
            Add(105360, "TOY_828t", card =>
                card.Power = new Power { DeathrattleTask = new CustomTask(AmateurPuppeteer) });
            Add(106221, "TOY_828e4", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });

            // [TOY_916] Sketch Artist — 3-mana 3/3 Warlock Rare minion, Battlecry.
            // Battlecry: Draw a Shadow spell. Get a Temporary copy of it.
            Add(104858, "TOY_916", card =>
            {
                Expect(card, "TOY_916", "Sketch Artist", CardType.MINION, 3, CardClass.WARLOCK, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(SketchArtist) };
            });

            // [MIS_703] INFERNAL! — 4-mana 6/6 Warlock Rare Demon, Taunt, Battlecry.
            // Taunt. Battlecry: Set your hero's remaining Health to 15.
            Add(105502, "MIS_703", card =>
            {
                Expect(card, "MIS_703", "INFERNAL!", CardType.MINION, 4, CardClass.WARLOCK, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(Infernal) };
            });

            // [MIS_707] Mass Production — 1-mana Warlock Common spell.
            // Draw 2 cards. Deal $3 damage to your hero. Shuffle 2 copies of this into your deck.
            Add(105539, "MIS_707", card =>
            {
                Expect(card, "MIS_707", "Mass Production", CardType.SPELL, 1, CardClass.WARLOCK, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DrawTask(2),
                        new DamageTask(3, EntityType.HERO),
                        new AddCardTo("MIS_707", EntityType.DECK, 2))
                };
            });

            // ============================================================ PALADIN

            // [TOY_670] Giggling Toymaker — 4-mana 2/1 Neutral Common minion, Deathrattle.
            // Deathrattle: Summon two 1/2 Mechs with Taunt and Divine Shield.
            Add(105112, "TOY_670", card =>
            {
                Expect(card, "TOY_670", "Giggling Toymaker", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.COMMON);
                // CORE_GVG_085 Annoy-o-Tron is the official 1/2 Mech with Taunt and Divine Shield token.
                card.Power = new Power { DeathrattleTask = new SummonTask("CORE_GVG_085", 2, SummonSide.DEATHRATTLE) };
            });

            // [TOY_716] Flash Sale — 4-mana Paladin Epic spell.
            // Summon a 1/2 Mech with Divine Shield and Taunt. Give your minions +1/+2.
            Add(105822, "TOY_716", card =>
            {
                Expect(card, "TOY_716", "Flash Sale", CardType.SPELL, 4, CardClass.PALADIN, Rarity.EPIC);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new SummonTask("CORE_GVG_085"),
                        new AddEnchantmentTask("TOY_716e", EntityType.MINIONS))
                };
            });
            Add(105824, "TOY_716e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });

            // [TOY_810] Painter's Virtue — 4-mana 2/3 Paladin Common weapon, Lifesteal.
            // Lifesteal. After your hero attacks, give minions in your hand +1/+1.
            Add(103632, "TOY_810", card =>
            {
                Expect(card, "TOY_810", "Painter's Virtue", CardType.WEAPON, 4, CardClass.PALADIN, Rarity.COMMON);
                if (card[GameTag.LIFESTEAL] != 1)
                    throw new InvalidOperationException("Unexpected printed card: TOY_810");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(PaintersVirtue)
                    }
                };
            });
            Add(105096, "TOY_810e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // ============================================================ MAGE / SHAMAN / DRUID / NEUTRAL

            // [TOY_375] Sleet Skater — 5-mana 3/4 Mage Rare Elemental, Miniaturize, Battlecry.
            // Miniaturize. Battlecry: Freeze an enemy minion. Gain Armor equal to its Attack.
            Add(103348, "TOY_375", card =>
            {
                Expect(card, "TOY_375", "Sleet Skater", CardType.MINION, 5, CardClass.MAGE, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SleetSkater) };
                AddMiniaturize(card, "TOY_375t");
            });
            Add(103349, "TOY_375t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SleetSkater) };
            });

            // [TOY_307] Sweetened Snowflurry — 3-mana 3/3 Neutral Common Elemental, Miniaturize, Battlecry.
            // Miniaturize. Battlecry: Get 2 random Temporary Frost spells.
            Add(102784, "TOY_307", card =>
            {
                Expect(card, "TOY_307", "Sweetened Snowflurry", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(SweetenedSnowflurry) };
                AddMiniaturize(card, "TOY_307t");
            });
            Add(102785, "TOY_307t", card =>
                card.Power = new Power { PowerTask = new CustomTask(SweetenedSnowflurry) });

            // [TOY_340] Nostalgic Initiate — 3-mana 2/3 Neutral Common minion, Miniaturize.
            // Miniaturize. The first time you cast a spell, gain +2/+2.
            Add(103327, "TOY_340", card =>
            {
                Expect(card, "TOY_340", "Nostalgic Initiate", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                InitiatePower(card);
                AddMiniaturize(card, "TOY_340t1");
            });
            Add(103329, "TOY_340t1", InitiatePower);
            Add(103328, "TOY_340t", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });

            // [TOY_386] Giftwrapped Whelp — 1-mana 2/1 Neutral Common Dragon, Battlecry.
            // Battlecry: If you're holding a Dragon, give it and this minion +1/+1.
            Add(103530, "TOY_386", card =>
            {
                Expect(card, "TOY_386", "Giftwrapped Whelp", CardType.MINION, 1, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(GiftwrappedWhelp) };
            });
            Add(107717, "TOY_386e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // [MIS_301] Overgrown Beanstalk — 3-mana Druid Rare Nature spell.
            // Summon a 2/2 Treant. Draw a card for each Treant you control.
            Add(108617, "MIS_301", card =>
            {
                Expect(card, "MIS_301", "Overgrown Beanstalk", CardType.SPELL, 3, CardClass.DRUID, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(OvergrownBeanstalk) };
            });
            Add(108618, "MIS_301t");

            // [MIS_107] Malfunction — 2-mana Mage Rare Arcane spell.
            // Deal $3 damage split among all enemy minions. If your deck has no minions, deal $3 more.
            Add(105573, "MIS_107", card =>
            {
                Expect(card, "MIS_107", "Malfunction", CardType.SPELL, 2, CardClass.MAGE, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(Malfunction) };
            });

            // [MIS_307] Murloc Growfin — 1-mana 1/1 Shaman Rare Murloc, Gigantify, Battlecry.
            // Gigantify. Battlecry: Summon a Tinyfin with Rush and stats equal to this minion's.
            Add(108625, "MIS_307", card =>
            {
                Expect(card, "MIS_307", "Murloc Growfin", CardType.MINION, 1, CardClass.SHAMAN, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(MurlocGrowfin) };
                AddGigantify(card, "MIS_307t1");
            });
            Add(108626, "MIS_307t");
            Add(108627, "MIS_307t1", card =>
                card.Power = new Power { PowerTask = new CustomTask(MurlocGrowfin) });

            // [TOY_521] Sandbox Scoundrel — 5-mana 4/3 Rogue Rare Pirate, Miniaturize, Battlecry.
            // Miniaturize. Battlecry: Your next card this turn costs (2) less.
            Add(103603, "TOY_521", card =>
            {
                Expect(card, "TOY_521", "Sandbox Scoundrel", CardType.MINION, 5, CardClass.ROGUE, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(SandboxScoundrel) };
                AddMiniaturize(card, "TOY_521t1");
            });
            Add(104975, "TOY_521t1", card =>
                card.Power = new Power { PowerTask = new CustomTask(SandboxScoundrel) });

            // [TOY_915] Tabletop Roleplayer — 4-mana 4/3 Warlock Common minion, Miniaturize, Battlecry.
            // Miniaturize. Battlecry: Give a friendly Demon +2 Attack and Immune this turn.
            Add(104855, "TOY_915", card =>
            {
                Expect(card, "TOY_915", "Tabletop Roleplayer", CardType.MINION, 4, CardClass.WARLOCK, Rarity.COMMON);
                TabletopRoleplayerSetup(card);
                AddMiniaturize(card, "TOY_915t");
            });
            Add(104857, "TOY_915t", TabletopRoleplayerSetup);
            Add(104856, "TOY_915e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Immune) { IsOneTurnEffect = true } });

            // [TOY_877] Wish Upon a Star — 7-mana Shaman Rare Holy spell.
            // Give +2/+3 to all minions in your hand, deck, and battlefield.
            Add(105473, "TOY_877", card =>
            {
                Expect(card, "TOY_877", "Wish Upon a Star", CardType.SPELL, 7, CardClass.SHAMAN, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(WishUponAStar) };
            });
            Add(106703, "TOY_877e1", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)) });

            // ============================================================ DISCOVER / HAND / DECK BATCH

            // [TOY_037] Hidden Objects — 2-mana Mage Common spell, Discover.
            // Discover a Secret. Set its Cost to (1).
            Add(102449, "TOY_037", card =>
            {
                Expect(card, "TOY_037", "Hidden Objects", CardType.SPELL, 2, CardClass.MAGE, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("client/TOY_037/v1",
                        new DiscoverThenContinueTask(SecretOffers, MarkDiscover),
                        new CustomTask(HiddenObjectsFinish))
                };
            });
            Add(109226, "TOY_037e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) });

            // [TOY_046] Incredible Value — 3-mana Shaman Common spell, Discover.
            // Discover a 4-Cost minion. Set its Attack and Health to 7.
            Add(102463, "TOY_046", card =>
            {
                Expect(card, "TOY_046", "Incredible Value", CardType.SPELL, 3, CardClass.SHAMAN, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("client/TOY_046/v1",
                        new DiscoverThenContinueTask(FourCostMinionOffers, MarkDiscover),
                        new CustomTask(IncredibleValueFinish))
                };
            });
            Add(111669, "TOY_046e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(7), Effects.SetMaxHealth(7)) });

            // [TOY_514] Thistle Tea Set — 2-mana Rogue Common spell, Discover.
            // Discover a spell from another class. Get a copy of it.
            Add(103433, "TOY_514", card =>
            {
                Expect(card, "TOY_514", "Thistle Tea Set", CardType.SPELL, 2, CardClass.ROGUE, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("client/TOY_514/v1",
                        new DiscoverThenContinueTask(OtherClassSpellOffers, MarkDiscover),
                        new CustomTask(ThistleTeaSetFinish))
                };
            });

            // [MIS_006] Toysnatching Geist — 3-mana 2/1 Death Knight Common Undead, Gigantify, Discover.
            // Gigantify. Battlecry: Discover an Undead. Reduce its Cost by this minion's Attack.
            Add(106063, "MIS_006", card =>
            {
                Expect(card, "MIS_006", "Toysnatching Geist", CardType.MINION, 3, CardClass.DEATHKNIGHT, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/MIS_006/v1",
                        new DiscoverThenContinueTask(UndeadOffers, MarkDiscover),
                        new CustomTask(ToysnatchingGeistFinish))
                };
                AddGigantify(card, "MIS_006t");
            });
            Add(108614, "MIS_006t", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/MIS_006t/v1",
                        new DiscoverThenContinueTask(UndeadOffers, MarkDiscover),
                        new CustomTask(ToysnatchingGeistFinish))
                };
            });

            // [MIS_705] Standardized Pack — 1-mana Warrior Rare spell.
            // Add 5 random Taunt minions to your hand. They are Temporary.
            Add(105505, "MIS_705", card =>
            {
                Expect(card, "MIS_705", "Standardized Pack", CardType.SPELL, 1, CardClass.WARRIOR, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
                        var taunts = pool.ClassAndNeutral(c.HeroClass)
                            .Where(card => card.Type == CardType.MINION && card.Taunt).ToArray();
                        AddTemporaryRandom(g, c, s, taunts, 5);
                    })
                };
            });

            // [MIS_104] Wilderness Pack — 1-mana Hunter Rare spell.
            // Add 5 random Beasts to your hand. They are Temporary.
            Add(105521, "MIS_104", card =>
            {
                Expect(card, "MIS_104", "Wilderness Pack", CardType.SPELL, 1, CardClass.HUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
                        var beasts = pool.ClassAndNeutral(c.HeroClass)
                            .Where(card => card.Type == CardType.MINION && card.IsRace(Race.BEAST)).ToArray();
                        AddTemporaryRandom(g, c, s, beasts, 5);
                    })
                };
            });

            // [MIS_708] Twisted Pack — 1-mana Rogue Rare spell.
            // Add 5 random cards from other classes to your hand. They are Temporary.
            Add(105552, "MIS_708", card =>
            {
                Expect(card, "MIS_708", "Twisted Pack", CardType.SPELL, 1, CardClass.ROGUE, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        AddTemporaryRandom(g, c, s, OtherClassPool(g, c, s), 5))
                };
            });

            // [TOY_387] Scale Replica — 2-mana Priest Rare spell.
            // Draw your lowest and highest Cost Dragon.
            Add(103531, "TOY_387", card =>
            {
                Expect(card, "TOY_387", "Scale Replica", CardType.SPELL, 2, CardClass.PRIEST, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(ScaleReplica) };
            });

            // [TOY_517] Plucky Paintfin — 3-mana 2/3 Neutral Common Murloc, Poisonous, Battlecry.
            // Poisonous. Battlecry: Draw a Rush minion.
            Add(103547, "TOY_517", card =>
            {
                Expect(card, "TOY_517", "Plucky Paintfin", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        ctx.DrawWhere(p => p is Minion minion && minion.Card.Rush);
                    })
                };
            });

            // [TOY_391] Caricature Artist — 4-mana 3/4 Neutral Common minion, Battlecry.
            // Battlecry: Draw a minion that costs (5) or more. Give it a funny mustache!
            Add(103520, "TOY_391", card =>
            {
                Expect(card, "TOY_391", "Caricature Artist", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var drawn = ctx.DrawWhere(p => p is Minion minion && minion.Card.Cost >= 5);
                        if (drawn != null && drawn.Zone == c.HandZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_391e"), (IPlayable)s, drawn);
                    })
                };
            });
            Add(108379, "TOY_391e", card => card.Power = new Power { Enchant = new Enchant() });

            // [TOY_530] Playhouse Giant — 25-mana 8/8 Neutral Epic minion.
            // Costs (1) less for each card you've drawn this game.
            Add(104976, "TOY_530", card =>
            {
                Expect(card, "TOY_530", "Playhouse Giant", CardType.MINION, 25, CardClass.NEUTRAL, Rarity.EPIC);
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.HandEntries()
                        .Count(f => f.ControllerId == p.Controller.Id &&
                            (f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw)))
                };
            });

            // [TOY_883] Table Flip — 10-mana Death Knight Common Shadow spell.
            // Deal $3 damage to all enemy minions. Costs (1) less for each other card in your hand.
            Add(105097, "TOY_883", card =>
            {
                Expect(card, "TOY_883", "Table Flip", CardType.SPELL, 10, CardClass.WARLOCK, Rarity.COMMON);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => Math.Max(0, p.Controller.HandZone.Count - 1)),
                    PowerTask = new DamageTask(3, EntityType.OP_MINIONS, spellDmg: true)
                };
            });

            // [MIS_918] Flickering Lightbot — 5-mana 3/3 Paladin Rare Mech, Gigantify.
            // Gigantify. Costs (1) less for each Holy spell you've cast this game.
            Add(105281, "MIS_918", card =>
            {
                Expect(card, "MIS_918", "Flickering Lightbot", CardType.MINION, 5, CardClass.PALADIN, Rarity.RARE);
                LightbotCost(card);
                AddGigantify(card, "MIS_918t");
            });
            Add(106663, "MIS_918t", LightbotCost);

            // [MIS_911] Gibbering Reject — 4-mana 3/3 Demon Hunter Rare Demon.
            // After your hero attacks, summon another Gibbering Reject.
            Add(105257, "MIS_911", card =>
            {
                Expect(card, "MIS_911", "Gibbering Reject", CardType.MINION, 4, CardClass.DEMONHUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new SummonTask("MIS_911")
                    }
                };
            });

            // [MIS_308] Explodineer — 3-mana 2/4 Neutral Common minion.
            // At the end of your turn, shuffle a Bomb into your opponent's deck. When drawn, it explodes for 5 damage.
            Add(108980, "MIS_308", card =>
            {
                Expect(card, "MIS_308", "Explodineer", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new AddCardTo("BOT_511t", EntityType.OP_DECK)
                    }
                };
            });

            // [MIS_711] Safety Expert — 10-mana 8/8 Warrior Rare minion, Rush, Deathrattle.
            // Rush. Deathrattle: Shuffle three Bombs into your opponent's deck.
            Add(105570, "MIS_711", card =>
            {
                Expect(card, "MIS_711", "Safety Expert", CardType.MINION, 10, CardClass.WARRIOR, Rarity.RARE);
                card.Power = new Power
                {
                    DeathrattleTask = new AddCardTo("BOT_511t", EntityType.OP_DECK, 3)
                };
            });

            // [MIS_100] Helm of Humiliation — 4-mana Death Knight Rare Shadow spell.
            // Give a minion -5/-5. Give a random minion in your hand +5/+5.
            Add(105511, "MIS_100", card =>
            {
                Expect(card, "MIS_100", "Helm of Humiliation", CardType.SPELL, 4, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(HelmOfHumiliation) };
            });
            Add(106659, "MIS_100e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(-5), Effects.Health_N(-5)) });
            Add(106660, "MIS_100e1", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(5), Effects.Health_N(5)) });

            // [TOY_821] Rambunctious Stuffy — 3-mana 4/2 Death Knight Common Undead, Rush.
            // Rush. After you cast a Frost spell, gain Reborn.
            Add(104987, "TOY_821", card =>
            {
                Expect(card, "TOY_821", "Rambunctious Stuffy", CardType.MINION, 3, CardClass.DEATHKNIGHT, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Spell spell && spell.Card[GameTag.SPELL_SCHOOL] == 3),
                        SingleTask = ComplexTask.Create(
                            new SetGameTagTask(GameTag.REBORN, 1, EntityType.SOURCE),
                            new SetGameTagTask(GameTag.HAS_BEEN_REBORN, 0, EntityType.SOURCE))
                    }
                };
            });

            // [TOY_886] Endgame — 2-mana Warlock Rare Shadow spell.
            // Resurrect your last Demon that died.
            Add(106652, "TOY_886", card =>
            {
                Expect(card, "TOY_886", "Endgame", CardType.SPELL, 2, CardClass.WARLOCK, Rarity.RARE);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(Endgame) };
            });

            // [TOY_804] Woodland Wonders — 5-mana Druid Common Nature spell.
            // Summon two 2/5 Beetles with Taunt. Costs (3) less if you have Spell Damage.
            Add(104615, "TOY_804", card =>
            {
                Expect(card, "TOY_804", "Woodland Wonders", CardType.SPELL, 5, CardClass.DRUID, Rarity.COMMON);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 3, EffectOperator.SUB,
                        new SelfCondition(p => p.Controller.CurrentSpellPower > 0)),
                    PowerTask = new SummonTask("TOY_804t", 2)
                };
            });
            Add(104616, "TOY_804t");

            // [TOY_805] Ensmallen — 3-mana Druid Epic Nature spell.
            // Reduce the Cost and Attack of minions in your deck by (1).
            Add(104617, "TOY_805", card =>
            {
                Expect(card, "TOY_805", "Ensmallen", CardType.SPELL, 3, CardClass.DRUID, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(Ensmallen) };
            });
            Add(107081, "TOY_805e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(-1)) });

            // [TOY_813] Toy Captain Tarim — 5-mana 3/7 Paladin Legendary minion, Miniaturize, Taunt, Battlecry.
            // Miniaturize. Taunt. Battlecry: Set a minion's Attack and Health to this minion's.
            Add(103635, "TOY_813", card =>
            {
                Expect(card, "TOY_813", "Toy Captain Tarim", CardType.MINION, 5, CardClass.PALADIN, Rarity.LEGENDARY);
                ToyCaptainTarimSetup(card);
                AddMiniaturize(card, "TOY_813t");
            });
            Add(104642, "TOY_813t", ToyCaptainTarimSetup);
            Add(104643, "TOY_813e3", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
                });

            // [TOY_508] Pop-Up Book — 1-mana Shaman Common Nature spell.
            // Deal $2 damage. Summon two 0/1 Frogs with Taunt.
            Add(103336, "TOY_508", card =>
            {
                Expect(card, "TOY_508", "Pop-Up Book", CardType.SPELL, 1, CardClass.SHAMAN, Rarity.COMMON);
                // "Deal $2 damage." with no restriction targets any character, like Fireball.
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.TARGET, spellDmg: true),
                        new SummonTask("hexfrog", 2))
                };
            });

            // [MIS_709] Holy Glowsticks — 4-mana Paladin Common Holy spell, Lifesteal.
            // Lifesteal. Deal $4 damage to a minion. Costs (1) if you've cast a Holy spell this turn.
            Add(105556, "MIS_709", card =>
            {
                Expect(card, "MIS_709", "Holy Glowsticks", CardType.SPELL, 4, CardClass.PALADIN, Rarity.COMMON);
                if (card[GameTag.LIFESTEAL] != 1)
                    throw new InvalidOperationException("Unexpected printed card: MIS_709");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                        new SelfCondition(p => p.Game.HistoryFacts.Query.PlayerCastsThisTurn(p.Controller.Id)
                            .Any(f => f.SpellSchool == 5))),
                    PowerTask = new DamageTask(4, EntityType.TARGET, spellDmg: true)
                };
            });

            // ============================================================ ROUND 3 WAVE

            // [TOY_906] Botface — 7-mana 4/12 Warrior Legendary Mech, Taunt.
            // Taunt. After this takes damage, get two random Minis.
            Add(102405, "TOY_906", card =>
            {
                Expect(card, "TOY_906", "Botface", CardType.MINION, 7, CardClass.WARRIOR, Rarity.LEGENDARY);
                if (card[GameTag.TAUNT] != 1 || card.ATK != 4 || card.Health != 12)
                    throw new InvalidOperationException("Unexpected printed card: TOY_906");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(Botface)
                    }
                };
            });

            // [TOY_371] Manufacturing Error — 5-mana Mage Rare spell.
            // Draw 3 cards. If your deck has no minions, they cost (3) less.
            Add(103269, "TOY_371", card =>
            {
                Expect(card, "TOY_371", "Manufacturing Error", CardType.SPELL, 5, CardClass.MAGE, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(ManufacturingError) };
            });
            Add(109527, "TOY_371e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });

            // [TOY_377] Frost Lich Cross-Stitch — 4-mana Mage Rare Frost spell.
            // Deal $3 damage to a character. If it dies, summon a 3/6 Water Elemental that Freezes.
            Add(103352, "TOY_377", card =>
            {
                Expect(card, "TOY_377", "Frost Lich Cross-Stitch", CardType.SPELL, 4, CardClass.MAGE, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(FrostLichCrossStitch) };
            });

            // [TOY_602] Chemical Spill — 6-mana Warrior Epic spell.
            // Summon the highest Cost minion from your hand, then deal $5 damage to it.
            Add(103439, "TOY_602", card =>
            {
                Expect(card, "TOY_602", "Chemical Spill", CardType.SPELL, 6, CardClass.WARRIOR, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(ChemicalSpill) };
            });

            // [TOY_506] Once Upon a Time... — 6-mana Shaman Epic Nature spell.
            // Summon a random 3-Cost Beast, Dragon, Elemental, and Murloc.
            Add(103330, "TOY_506", card =>
            {
                Expect(card, "TOY_506", "Once Upon a Time...", CardType.SPELL, 6, CardClass.SHAMAN, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(OnceUponATime) };
            });

            // [TOY_714] Fly Off the Shelves — 3-mana Priest Rare spell.
            // Deal $1 damage to all enemy minions. Repeat for each Dragon you're holding.
            Add(109662, "TOY_714", card =>
            {
                Expect(card, "TOY_714", "Fly Off the Shelves", CardType.SPELL, 3, CardClass.PRIEST, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(FlyOffTheShelves) };
            });

            // [MIS_903] Dubious Purchase — 4-mana Rogue Common spell, Combo.
            // Draw 3 cards. Combo: Destroy a random enemy minion.
            Add(105142, "MIS_903", card =>
            {
                Expect(card, "MIS_903", "Dubious Purchase", CardType.SPELL, 4, CardClass.ROGUE, Rarity.COMMON);
                if (card[GameTag.COMBO] != 1)
                    throw new InvalidOperationException("Unexpected printed card: MIS_903");
                card.Power = new Power
                {
                    PowerTask = new DrawTask(3),
                    ComboTask = ComplexTask.Create(new DrawTask(3), new CustomTask(DestroyRandomEnemyMinion))
                };
            });

            // [MIS_302] Buy One, Get One Freeze — 3-mana Mage Common Frost spell.
            // Freeze a minion. Summon a Frozen copy of it.
            Add(108619, "MIS_302", card =>
            {
                Expect(card, "MIS_302", "Buy One, Get One Freeze", CardType.SPELL, 3, CardClass.MAGE, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(BuyOneGetOneFreeze) };
            });

            // [TOY_827] Shambling Zombietank — 2-mana 3/2 Death Knight Common Undead, Taunt, Battlecry.
            // Taunt. Battlecry: Spend 5 Corpses to summon a copy of this.
            Add(104636, "TOY_827", card =>
            {
                Expect(card, "TOY_827", "Shambling Zombietank", CardType.MINION, 2, CardClass.DEATHKNIGHT, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(ShamblingZombietank) };
            });

            // [MIS_101] Foamrender — 5-mana 5/1 Death Knight Rare weapon.
            // Whenever your hero attacks, spend 3 Corpses to gain +1 Durability.
            Add(105512, "MIS_101", card =>
            {
                Expect(card, "MIS_101", "Foamrender", CardType.WEAPON, 5, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(Foamrender)
                    }
                };
            });

            // [MIS_314] Building-Block Golem — 5-mana 6/3 Neutral Rare minion, Rush, Deathrattle.
            // Rush. Deathrattle: Summon three random 1-Cost minions.
            Add(109150, "MIS_314", card =>
            {
                Expect(card, "MIS_314", "Building-Block Golem", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.RARE);
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.Repeat(ComplexTask.SummonRandomMinion(GameTag.COST, 1), 3)
                };
            });

            // [TOY_850] Magical Dollhouse — 2-mana Druid Common location (0/3).
            // Gain Spell Damage +1 this turn only.
            Add(104596, "TOY_850", card =>
            {
                Expect(card, "TOY_850", "Magical Dollhouse", CardType.LOCATION, 2, CardClass.DRUID, Rarity.COMMON);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Task = new CustomTask((g, c, s, t, stack) =>
                            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_850e"), (IPlayable)s, c.Hero))
                    }
                };
            });
            Add(105197, "TOY_850e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) { IsOneTurnEffect = true }
                });

            // [TOY_359] Jungle Gym — 2-mana Hunter Rare location (0/3).
            // Deal 1 damage to a random enemy. Repeat for each friendly Beast.
            Add(103186, "TOY_359", card =>
            {
                Expect(card, "TOY_359", "Jungle Gym", CardType.LOCATION, 2, CardClass.HUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation { Task = new CustomTask(JungleGym) }
                };
            });

            // [MIS_919] Puppet Theatre — 4-mana Priest Common location (0/2).
            // Choose an enemy minion. Get a 1/1 copy of it that costs (1).
            Add(105282, "MIS_919", card =>
            {
                Expect(card, "MIS_919", "Puppet Theatre", CardType.LOCATION, 4, CardClass.PRIEST, Rarity.COMMON);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.Minion,
                        TargetCondition = (c, target) => target is Minion minion && minion.Controller == c.Opponent
                            && minion.Zone == c.Opponent.BoardZone && !minion.IsDead && !minion.ToBeDestroyed,
                        Task = new CustomTask(PuppetTheatre)
                    }
                };
            });
            Add(114210, "MIS_919e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) });

            // [TOY_644] Red Card — 1-mana Demon Hunter Epic spell.
            // Make a minion go Dormant for 2 turns.
            Add(104515, "TOY_644", card =>
            {
                Expect(card, "TOY_644", "Red Card", CardType.SPELL, 1, CardClass.DEMONHUNTER, Rarity.EPIC);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(RedCard) };
            });
            Add(112878, "Toy_644e1", card => card.Power = new Power());

            // [MIS_026] Puppetmaster Dorian — 5-mana 2/6 Neutral Legendary minion.
            // After you draw a minion, get a 1/1 copy of it that costs (1).
            Add(106673, "MIS_026", card =>
            {
                Expect(card, "MIS_026", "Puppetmaster Dorian", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.LEGENDARY);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(PuppetmasterDorian)
                    }
                };
            });
            Add(106674, "MIS_026e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) });

            // [TOY_808] Crafter's Aura — 7-mana Paladin Rare Holy Aura spell.
            // At the end of your turn, summon a random 6-Cost minion. Lasts 3 turns.
            Add(103629, "TOY_808", card =>
            {
                Expect(card, "TOY_808", "Crafter's Aura", CardType.SPELL, 7, CardClass.PALADIN, Rarity.RARE);
                AuraSpellRules.Declare(card, 3, AuraSpellClock.OwnerEnd,
                    effect: ComplexTask.SummonRandomMinion(GameTag.COST, 6));
            });

            // ============================================================ ROUND 6 WAVE A (8 cards)

            // [TOY_351] Mystery Egg — 4-mana 0/3 Hunter Epic Beast, Miniaturize.
            // Miniaturize. Deathrattle: Get a copy of a random Beast in your deck. It costs (3) less.
            Add(103144, "TOY_351", card =>
            {
                Expect(card, "TOY_351", "Mystery Egg", CardType.MINION, 4, CardClass.HUNTER, Rarity.EPIC);
                card.Power = new Power { DeathrattleTask = new CustomTask(MysteryEgg) };
                AddMiniaturize(card, "TOY_351t");
            });
            Add(103163, "TOY_351t", card => card.Power = new Power { DeathrattleTask = new CustomTask(MysteryEgg) });
            Add(109160, "TOY_351e1", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });

            // [TOY_357] King Plush — 9-mana 6/6 Hunter Legendary Beast, Charge.
            // Charge. Battlecry: Return all minions with less Attack than this to their owner's decks.
            Add(103166, "TOY_357", card =>
            {
                Expect(card, "TOY_357", "King Plush", CardType.MINION, 9, CardClass.HUNTER, Rarity.LEGENDARY);
                card.Power = new Power { PowerTask = new CustomTask(KingPlush) };
            });

            // [TOY_507] Fairy Tale Forest — 3-mana Shaman Rare location (0/2).
            // Draw a Battlecry minion. It costs (1) less.
            Add(103332, "TOY_507", card =>
            {
                Expect(card, "TOY_507", "Fairy Tale Forest", CardType.LOCATION, 3, CardClass.SHAMAN, Rarity.RARE);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation { Task = new CustomTask(FairyTaleForest) }
                };
            });
            Add(113291, "TOY_507e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // [TOY_515] Sonya Waterdancer — 4-mana 3/3 Rogue Legendary minion.
            // After you play a 1-Cost minion, get a copy of it that costs (0).
            Add(103434, "TOY_515", card =>
            {
                Expect(card, "TOY_515", "Sonya Waterdancer", CardType.MINION, 4, CardClass.ROGUE, Rarity.LEGENDARY);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.Card.Cost == 1),
                        SingleTask = new CustomTask(SonyaWaterdancer)
                    }
                };
            });
            Add(106260, "TOY_515e3", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) });

            // [TOY_651] Lab Patron — 4-mana 3/3 Warrior Rare minion.
            // Whenever you gain Armor, summon another Lab Patron (once per turn).
            Add(103448, "TOY_651", card =>
            {
                Expect(card, "TOY_651", "Lab Patron", CardType.MINION, 4, CardClass.WARRIOR, Rarity.RARE);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ARMOR)
                    {
                        TriggerSource = TriggerSource.HERO,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
                        SingleTask = new CustomTask(LabPatron)
                    }
                };
            });

            // [TOY_806] Sky Mother Aviana — 5-mana 5/5 Druid Legendary minion.
            // Battlecry: Shuffle 10 random Legendary minions into your deck. They cost (1).
            Add(104618, "TOY_806", card =>
            {
                Expect(card, "TOY_806", "Sky Mother Aviana", CardType.MINION, 5, CardClass.DRUID, Rarity.LEGENDARY);
                card.Power = new Power { PowerTask = new CustomTask(SkyMotherAviana) };
            });
            Add(112849, "TOY_806e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) });

            // [TOY_812] Pipsi Painthoof — 7-mana 4/4 Paladin Legendary minion.
            // Deathrattle: Summon a random Divine Shield, Rush, and Taunt minion from your deck.
            Add(103634, "TOY_812", card =>
            {
                Expect(card, "TOY_812", "Pipsi Painthoof", CardType.MINION, 7, CardClass.PALADIN, Rarity.LEGENDARY);
                card.Power = new Power { DeathrattleTask = new CustomTask(PipsiPainthoof) };
            });

            // [TOY_882] Trinket Artist — 3-mana 2/3 Paladin Rare minion.
            // Battlecry: Draw a Divine Shield minion and an Aura.
            Add(104870, "TOY_882", card =>
            {
                Expect(card, "TOY_882", "Trinket Artist", CardType.MINION, 3, CardClass.PALADIN, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(TrinketArtist) };
            });

            // ============================================================ ROUND 6 WAVE B (9 cards)

            // [MIS_902] Part Scrapper — 2-mana Warrior Common spell.
            // Lose up to 5 Armor. Your next Mech costs that much less.
            Add(102376, "MIS_902", card =>
            {
                Expect(card, "MIS_902", "Part Scrapper", CardType.SPELL, 2, CardClass.WARRIOR, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(PartScrapper) };
            });

            // [TOY_054] Card Grader — 3-mana 2/4 Neutral Common minion.
            // Battlecry: If you've cast a spell while holding this, Discover a card from your deck.
            Add(102472, "TOY_054", card =>
            {
                Expect(card, "TOY_054", "Card Grader", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    HandEntryTask = new CustomTask((g, c, s, t, stack) => s[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0),
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s.Zone == c.HandZone && t is Spell) s[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                        })
                    },
                    PowerTask = new DecisionBattlecryTask("client/TOY_054/v1",
                        new CustomTask((g, c, s, t, stack) => stack.Flag = s[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0),
                        new FlagTask(false, EffectContext.Task(ctx => TaskState.STOP)),
                        new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.CopyToHand))
                };
            });

            // [TOY_376] Watercolor Artist — 3-mana 3/3 Mage Epic minion.
            // Battlecry: Draw a Frost spell. At the start of your turns, reduce its Cost by (1).
            Add(103350, "TOY_376", card =>
            {
                Expect(card, "TOY_376", "Watercolor Artist", CardType.MINION, 3, CardClass.MAGE, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(WatercolorArtist) };
            });
            Add(106075, "TOY_376e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            Add(106076, "TOY_376e1", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerActivation = TriggerActivation.HAND_OR_PLAY,
                        SingleTask = new CustomTask(WatercolorTick)
                    }
                });

            // [TOY_388] Chalk Artist — 4-mana 4/3 Priest Epic minion.
            // Battlecry: Draw a minion. Transform it into a random Legendary one (keeping its original stats and Cost).
            Add(103566, "TOY_388", card =>
            {
                Expect(card, "TOY_388", "Chalk Artist", CardType.MINION, 4, CardClass.PRIEST, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(ChalkArtist) };
            });

            // [TOY_884] Crane Game — 8-mana Warlock Rare spell.
            // Summon copies of two Demons in your deck.
            Add(105098, "TOY_884", card =>
            {
                Expect(card, "TOY_884", "Crane Game", CardType.SPELL, 8, CardClass.WARLOCK, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(CraneGame) };
            });

            // [MIS_710] Sock Puppet Slitherspear — 1-mana 1/2 Demon Hunter Common minion.
            // This minion's Attack is improved by your hero's.
            Add(105559, "MIS_710", card =>
            {
                Expect(card, "MIS_710", "Sock Puppet Slitherspear", CardType.MINION, 1, CardClass.DEMONHUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, p => p.Controller.Hero.AttackDamage)
                };
            });

            // [MIS_305] Delayed Product — 4-mana Priest Rare spell, Discover.
            // Discover and summon a minion that costs (8) or more. It goes Dormant for 2 turns.
            Add(108622, "MIS_305", card =>
            {
                Expect(card, "MIS_305", "Delayed Product", CardType.SPELL, 4, CardClass.PRIEST, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("client/MIS_305/v1",
                        new DiscoverThenContinueTask(DelayedProductOffers, MarkDiscover),
                        new CustomTask(DelayedProductFinish))
                };
            });
            Add(114211, "MIS_305e2", card => card.Power = new Power());

            // [TOY_823] Rainbow Seamstress — 3-mana 3/3 Death Knight Rare minion.
            // Battlecry: If your deck started with a Blood, Frost, or Unholy card, gain Lifesteal, Reborn, or Rush respectively.
            Add(104633, "TOY_823", card =>
            {
                Expect(card, "TOY_823", "Rainbow Seamstress", CardType.MINION, 3, CardClass.DEATHKNIGHT, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(RainbowSeamstress) };
            });

            // ============================================================ ROUND 8 WAVE A (7 cards)

            // [TOY_809] Cardboard Golem — 3-mana 3/3 Paladin Epic minion.
            // Battlecry: Increase the duration of Auras in your hand, deck, and battlefield by 1.
            Add(103630, "TOY_809", card =>
            {
                Expect(card, "TOY_809", "Cardboard Golem", CardType.MINION, 3, CardClass.PALADIN, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(CardboardGolem) };
            });

            // [TOY_878] Cosplay Contestant — 3-mana 3/4 Neutral Common minion.
            // After your opponent plays a minion, transform into a 3/4 copy of it.
            Add(105481, "TOY_878", card =>
            {
                Expect(card, "TOY_878", "Cosplay Contestant", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask(CosplayContestant)
                    }
                };
            });
            Add(105482, "TOY_878e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(4)) });

            // [TOY_374] Spot the Difference — 4-mana Mage Common spell, Discover.
            // Discover a 3-Cost minion to summon. If your deck has no minions, repeat this.
            Add(103347, "TOY_374", card =>
            {
                Expect(card, "TOY_374", "Spot the Difference", CardType.SPELL, 4, CardClass.MAGE, Rarity.COMMON);
                card.Power = new Power { PowerTask = StateTaskList.Suspendable("client/TOY_374/v1", SpotTheDifferenceSteps()) };
            });

            // [TOY_647] Magtheridon, Unreleased — 8-mana 12/12 Demon Hunter Legendary Demon.
            // Dormant for 2 turns. While Dormant, deal 3 damage to all enemies at the end of your turn.
            Add(104521, "TOY_647", card =>
            {
                Expect(card, "TOY_647", "Magtheridon, Unreleased", CardType.MINION, 8, CardClass.DEMONHUNTER, Rarity.LEGENDARY);
                card.Dormant = new DormantDefinition(2, "TOY_647e2", "TOY_647e3");
                card.Power = new Power();
            });
            Add(104968, "TOY_647e2", card => card.Power = new Power());
            Add(104969, "TOY_647e3", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(MagtheridonListener)
                    }
                });

            // [TOY_383] Raza the Resealed — 5-mana 5/5 Priest Legendary minion.
            // Battlecry: Shuffle copies of 5 random friendly minions that died this game into your deck. They cost (0).
            Add(103494, "TOY_383", card =>
            {
                Expect(card, "TOY_383", "Raza the Resealed", CardType.MINION, 5, CardClass.PRIEST, Rarity.LEGENDARY);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(RazaTheResealed) };
            });
            Add(117387, "TOY_383e2", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) });

            // [TOY_851] Bottomless Toy Chest — 2-mana Druid Common spell, Discover.
            // Discover a card from your deck. If you have Spell Damage, copy it.
            Add(104665, "TOY_851", card =>
            {
                Expect(card, "TOY_851", "Bottomless Toy Chest", CardType.SPELL, 2, CardClass.DRUID, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TOY_851/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.CopyToHand),
                        new CustomTask(BottomlessToyChestFinish))
                };
            });

            // [TOY_652] Window Shopper — 5-mana 6/5 Demon Hunter Epic minion, Miniaturize, Discover.
            // Miniaturize. Battlecry: Discover a Demon. Set its stats and Cost to this minion's.
            Add(104652, "TOY_652", card =>
            {
                Expect(card, "TOY_652", "Window Shopper", CardType.MINION, 5, CardClass.DEMONHUNTER, Rarity.EPIC);
                card.Power = WindowShopperPower("client/TOY_652/v1");
                AddMiniaturize(card, "TOY_652t");
            });
            Add(104654, "TOY_652t", card => card.Power = WindowShopperPower("client/TOY_652t/v1"));

            // ============================================================ ROUND 8 WAVE B (5 cards)

            // [TOY_801] Chia Drake — 4-mana 3/5 Druid Rare Dragon, Miniaturize, Choose One.
            // Miniaturize. Choose One - Gain Spell Damage +1; or Draw a spell.
            SabberStoneCore.Loader.ChooseOneOptions.Overrides["TOY_801"] = new[] { "TOY_801a", "TOY_801b" };
            SabberStoneCore.Loader.ChooseOneOptions.Overrides["TOY_801t"] = new[] { "TOY_801a", "TOY_801b" };
            Add(104583, "TOY_801", card =>
            {
                Expect(card, "TOY_801", "Chia Drake", CardType.MINION, 4, CardClass.DRUID, Rarity.RARE);
                card.Power = new Power();
                AddMiniaturize(card, "TOY_801t");
            });
            Add(104590, "TOY_801t", card => card.Power = new Power());
            Add(104585, "TOY_801a", card => card.Power = new Power { PowerTask = new CustomTask(Cultivate) });
            Add(104586, "TOY_801b", card => card.Power = new Power { PowerTask = new CustomTask(SeedlingGrowth) });
            Add(105312, "TOY_801e", card =>
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) });

            // [TOY_527] Cursed Campaign — 3-mana Warlock Epic spell.
            // Give a friendly minion "Deathrattle: Summon two copies of this minion that are Dormant for 2 turns."
            Add(104862, "TOY_527", card =>
            {
                Expect(card, "TOY_527", "Cursed Campaign", CardType.SPELL, 3, CardClass.WARLOCK, Rarity.EPIC);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(CursedCampaign) };
            });
            Add(109227, "TOY_527e", card =>
                card.Power = new Power { DeathrattleTask = new CustomTask(CursedCampaignDeathrattle) });
            Add(109228, "TOY_527e1", card => card.Power = new Power());

            // [MIS_701] Wave of Nostalgia — 5-mana Shaman Common spell.
            // Transform ALL minions into random Legendary ones from the past.
            Add(105500, "MIS_701", card =>
            {
                Expect(card, "MIS_701", "Wave of Nostalgia", CardType.SPELL, 5, CardClass.SHAMAN, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(WaveOfNostalgia) };
            });

            // [TOY_703] Colifero the Artist — 8-mana 6/5 Neutral Legendary Beast.
            // Battlecry: Draw a minion. Transform all other friendly minions into copies of it.
            Add(105522, "TOY_703", card =>
            {
                Expect(card, "TOY_703", "Colifero the Artist", CardType.MINION, 8, CardClass.NEUTRAL, Rarity.LEGENDARY);
                card.Power = new Power { PowerTask = new CustomTask(Colifero) };
            });

            // [MIS_105] Bargain Bin — 2-mana Hunter Common Secret.
            // Secret: After your opponent plays a minion, spell, or weapon, draw a card of the other 2 types.
            Add(105564, "MIS_105", card =>
            {
                Expect(card, "MIS_105", "Bargain Bin", CardType.SPELL, 2, CardClass.HUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask(BargainBin)
                    }
                };
            });

            // ============================================================ ROUND 10 WAVE A (7 cards)

            // [TOY_509] Wind-Up Musician — 6-mana 5/5 Neutral Rare minion, Tradeable.
            // Tradeable. Battlecry: Deal @ damage to all enemy minions. (Trade to upgrade!)
            Add(103340, "TOY_509", card =>
            {
                Expect(card, "TOY_509", "Wind-Up Musician", CardType.MINION, 6, CardClass.NEUTRAL, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(WindUpMusician) };
            });

            // [TOY_802] Wind-Up Sapling — 2-mana 2/1 Druid Rare minion, Tradeable.
            // Tradeable. Battlecry: Refresh @ Mana Crystals. (Trade to upgrade!)
            Add(104594, "TOY_802", card =>
            {
                Expect(card, "TOY_802", "Wind-Up Sapling", CardType.MINION, 2, CardClass.DRUID, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(WindUpSapling) };
            });

            // [TOY_880] Wind-Up Enforcer — 6-mana 3/5 Paladin Rare minion, Tradeable.
            // Tradeable. Battlecry: Summon @ copies of this minion. (Trade to upgrade!)
            Add(104796, "TOY_880", card =>
            {
                Expect(card, "TOY_880", "Wind-Up Enforcer", CardType.MINION, 6, CardClass.PALADIN, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(WindUpEnforcer) };
            });

            // [TOY_531] Li'Na, Shop Manager — 6-mana 3/3 Neutral Legendary minion.
            // Whenever you cast a spell, fill your board with random minions of that Cost.
            Add(104977, "TOY_531", card =>
            {
                Expect(card, "TOY_531", "Li'Na, Shop Manager", CardType.MINION, 6, CardClass.NEUTRAL, Rarity.LEGENDARY);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ShopManager)
                    }
                };
            });

            // [TOY_800] Sparkling Phial — 4-mana Druid Rare spell.
            // Deal $2 damage. Your next card this turn costs that much less.
            Add(104575, "TOY_800", card =>
            {
                Expect(card, "TOY_800", "Sparkling Phial", CardType.SPELL, 4, CardClass.DRUID, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(SparklingPhial) };
            });

            // [TOY_830] Dr. Stitchensew — 5-mana 5/4 Death Knight Legendary Undead.
            // Battlecry: Discover a 5, 3, and 1-Cost minion to stitch to this. Deathrattle: Summon the 5-Cost minion.
            Add(104641, "TOY_830", card =>
            {
                Expect(card, "TOY_830", "Dr. Stitchensew", CardType.MINION, 5, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("client/TOY_830/v1", DoctorStitchensewSteps()),
                    DeathrattleTask = new CustomTask(DrStitchensewDeathrattle)
                };
            });

            // [TOY_820] Forgotten Animatronic — 5-mana 4/6 Neutral Common minion.
            // At the end of your turn, destroy a minion with less Attack than this.
            Add(103628, "TOY_820", card =>
            {
                Expect(card, "TOY_820", "Forgotten Animatronic", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ForgottenAnimatronic)
                    }
                };
            });

            // ============================================================ ROUND 10 WAVE B (5 cards)

            // [TOY_807] Owlonius — 7-mana 6/6 Druid Legendary minion.
            // Spell Damage +1. Your spells get double bonus from Spell Damage.
            Add(104619, "TOY_807", card =>
            {
                Expect(card, "TOY_807", "Owlonius", CardType.MINION, 7, CardClass.DRUID, Rarity.LEGENDARY);
                card.Power = new Power();
            });

            // [TOY_512] The Crystal Cove — 3-mana Rogue Rare location (0/3).
            // The next minion you summon this turn has its stats set to 4/4.
            Add(103346, "TOY_512", card =>
            {
                Expect(card, "TOY_512", "The Crystal Cove", CardType.LOCATION, 3, CardClass.ROGUE, Rarity.RARE);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation { Task = new CustomTask(CrystalCoveActivate) }
                };
            });
            Add(103626, "TOY_512e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(4), Effects.SetMaxHealth(4)) });
            Add(106547, "TOY_512e1", card =>
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_SUMMON)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(CrystalCoveNextSummon)
                        },
                        new Trigger(TriggerType.TURN_END)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(CrystalCoveExpire)
                        })
                });

            // [TOY_866] Corridor Sleeper — 1-mana 3/5 Neutral Epic Beast.
            // Starts Dormant. After 7 minions die, awaken.
            Add(105100, "TOY_866", card =>
            {
                Expect(card, "TOY_866", "Corridor Sleeper", CardType.MINION, 1, CardClass.NEUTRAL, Rarity.EPIC);
                card.Dormant = new DormantDefinition(null, "TOY_866e", "TOY_866e", awakenCondition: new SelfCondition(p => false));
                card.Power = new Power();
            });
            Add(105101, "TOY_866e", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask(CorridorSleeperListener)
                    }
                });

            // [TOY_960] Joymancer Jepetto — 8-mana 6/6 Neutral Legendary minion.
            // Battlecry: Get copies of every 1-Attack or 1-Health minion you've played this game.
            Add(106697, "TOY_960", card =>
            {
                Expect(card, "TOY_960", "Joymancer Jepetto", CardType.MINION, 8, CardClass.NEUTRAL, Rarity.LEGENDARY);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(JoymancerJepetto) };
            });

            // [TOY_372] Yogg in the Box — 7-mana Mage Epic spell.
            // Cast 5 random spells. If your deck has no minions, the spells cast cost (5) or more.
            Add(103270, "TOY_372", card =>
            {
                Expect(card, "TOY_372", "Yogg in the Box", CardType.SPELL, 7, CardClass.MAGE, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(YoggInTheBox) };
            });

            // ============================================================ ROUND 12 WAVE A (4 cards)

            // [TOY_528] Sing-Along Buddy — 3-mana 2/4 Neutral Common minion.
            // Your Hero Power triggers twice. (RepeatRules.DoublesHeroPower recognises this minion.)
            Add(104866, "TOY_528", card =>
            {
                Expect(card, "TOY_528", "Sing-Along Buddy", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power();
            });

            // [MIS_303] Darkmoon Magician — 3-mana 2/4 Mage Rare minion, Elusive.
            // After you cast a spell, cast a random spell that costs (1) more.
            Add(108620, "MIS_303", card =>
            {
                Expect(card, "MIS_303", "Darkmoon Magician", CardType.MINION, 3, CardClass.MAGE, Rarity.RARE);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(DarkmoonMagicianCast)
                    }
                };
            });

            // [MIS_714] Funhouse Mirror — 3-mana Priest Common Shadow spell.
            // Summon a copy of an enemy minion. It attacks the original.
            Add(105587, "MIS_714", card =>
            {
                Expect(card, "MIS_714", "Funhouse Mirror", CardType.SPELL, 3, CardClass.PRIEST, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(FunhouseMirror) };
            });

            // [TOY_529] Wheel of DEATH!!! — 8-mana Warlock Legendary Shadow spell.
            // Destroy your deck. In 5 turns, destroy the enemy hero.
            Add(104938, "TOY_529", card =>
            {
                Expect(card, "TOY_529", "Wheel of DEATH!!!", CardType.SPELL, 8, CardClass.WARLOCK, Rarity.LEGENDARY);
                card.Power = new Power { PowerTask = new CustomTask(WheelOfDeath) };
            });
            Add(109229, "TOY_529e1", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.ALL,
                        EitherTurn = true,
                        SingleTask = new CustomTask(WheelOfDeathTick)
                    }
                });

            // ============================================================ ROUND 12 WAVE B (3 cards)

            // [TOY_385] Timewinder Zarimi — 5-mana 4/6 Priest Legendary Dragon.
            // Battlecry: Once per game, if you've played 8 other Dragons, take an extra turn.
            Add(103529, "TOY_385", card =>
            {
                Expect(card, "TOY_385", "Timewinder Zarimi", CardType.MINION, 5, CardClass.PRIEST, Rarity.LEGENDARY);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(TimewinderZarimi) };
            });

            // [TOY_645] Lesser Opal Spellstone — 2-mana Demon Hunter Rare spell.
            // Draw 1 card. (Attack with your hero 3 times to upgrade.)
            Add(104518, "TOY_645", card =>
            {
                Expect(card, "TOY_645", "Lesser Opal Spellstone", CardType.SPELL, 2, CardClass.DEMONHUNTER, Rarity.RARE);
                card.Power = OpalSpellstonePower(1, true);
            });
            Add(104966, "TOY_645t", card => card.Power = OpalSpellstonePower(2, true));
            Add(104967, "TOY_645t1", card => card.Power = OpalSpellstonePower(3, false));

            // [TOY_825] Lesser Spinel Spellstone — 1-mana Death Knight Rare spell.
            // Give Undead in your hand +1/+1. (Gain 5 Corpses to upgrade.)
            Add(105355, "TOY_825", card =>
            {
                Expect(card, "TOY_825", "Lesser Spinel Spellstone", CardType.SPELL, 1, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.Power = SpinelSpellstonePower(1);
            });
            Add(105356, "TOY_825t", card => card.Power = SpinelSpellstonePower(2));
            Add(105357, "TOY_825t2", card => card.Power = SpinelSpellstonePower(3));
            Add(104695, "TOY_825e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });
            Add(105358, "TOY_825e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });
            Add(105359, "TOY_825e3", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) });

            // ============================================================ ROUND 14 (5 cards)

            // [TOY_943] Rumble Enthusiast — 3-mana 2/5 Neutral Common minion.
            // After you play the left- or right-most card in your hand, deal 1 damage to a random enemy.
            Add(106092, "TOY_943", card =>
            {
                Expect(card, "TOY_943", "Rumble Enthusiast", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(RumbleEnthusiast)
                    }
                };
            });

            // [TOY_511] Shoplifter Goldbeard — 5-mana 5/5 Rogue Legendary Pirate.
            // After you summon a Pirate, summon a copy of it that attacks a random enemy, then dies.
            Add(103343, "TOY_511", card =>
            {
                Expect(card, "TOY_511", "Shoplifter Goldbeard", CardType.MINION, 5, CardClass.ROGUE, Rarity.LEGENDARY);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ShoplifterGoldbeard)
                    }
                };
            });

            // [TOY_601] Factory Assemblybot — 10-mana 6/7 Neutral Epic Mech, Miniaturize.
            // Miniaturize. At the end of your turn, summon a 6/7 Bot that attacks a random enemy.
            Add(103431, "TOY_601", card =>
            {
                Expect(card, "TOY_601", "Factory Assemblybot", CardType.MINION, 10, CardClass.NEUTRAL, Rarity.EPIC);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(FactoryAssemblybot)
                    }
                };
                AddMiniaturize(card, "TOY_601t");
            });
            Add(103432, "TOY_601t", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(FactoryAssemblybot)
                    }
                });
            Add(105497, "TOY_601t2");

            // [TOY_522] Watercannon — 4-mana 3/3 Rogue Epic weapon.
            // After your hero attacks, summon a 1/1 Pirate that attacks a random enemy.
            Add(103627, "TOY_522", card =>
            {
                Expect(card, "TOY_522", "Watercannon", CardType.WEAPON, 4, CardClass.ROGUE, Rarity.EPIC);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(Watercannon)
                    }
                };
            });
            Add(107773, "TOY_522t");

            // [TOY_603] Wreck'em and Deck'em — 3-mana Warrior Epic spell.
            // Choose a friendly Mech. Summon a copy of it that attacks a random enemy, then dies.
            Add(103440, "TOY_603", card =>
            {
                Expect(card, "TOY_603", "Wreck'em and Deck'em", CardType.SPELL, 3, CardClass.WARRIOR, Rarity.EPIC);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.MECHANICAL }
                });
                card.Power = new Power { PowerTask = new CustomTask(WreckEmAndDeckEm) };
            });

            // ============================================================ ROUND 16 (3 cards)

            // [TOY_640] Workshop Mishap — 4-mana Demon Hunter Rare Shadow spell, Outcast.
            // Deal $5 damage to a minion. Excess damages both neighbors. Outcast: Gain Lifesteal.
            Add(104507, "TOY_640", card =>
            {
                Expect(card, "TOY_640", "Workshop Mishap", CardType.SPELL, 4, CardClass.DEMONHUNTER, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(WorkshopMishap) };
            });

            // [TOY_643] Blind Box — 2-mana Demon Hunter Common spell, Outcast, Discover.
            // Get 2 random Demons. Outcast: Discover them instead.
            Add(104514, "TOY_643", card =>
            {
                Expect(card, "TOY_643", "Blind Box", CardType.SPELL, 2, CardClass.DEMONHUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TOY_643/v1",
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            bool outcast = OutcastRules.PlayedFromEdge((IPlayable)s);
                            stack.Flag = outcast;
                            if (!outcast) BlindBoxRandomDemons(g, c, s);
                        }),
                        new FlagTask(false, EffectContext.Task(ctx => TaskState.STOP)),
                        new DiscoverThenContinueTask(BlindBoxDemonOffers, MarkDiscover),
                        new CustomTask(BlindBoxDeliver),
                        new DiscoverThenContinueTask(BlindBoxDemonOffers, MarkDiscover),
                        new CustomTask(BlindBoxDeliver))
                };
            });

            // [TOY_312] Nostalgic Gnome — 4-mana 4/4 Neutral Rare minion, Miniaturize, Rush.
            // Miniaturize. Rush. After this minion deals exact lethal damage on your turn, draw a card.
            Add(102799, "TOY_312", card =>
            {
                Expect(card, "TOY_312", "Nostalgic Gnome", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.RARE);
                card.Power = new Power { Trigger = NostalgicGnomeTrigger() };
                AddMiniaturize(card, "TOY_312t");
            });
            Add(102800, "TOY_312t", card => card.Power = new Power { Trigger = NostalgicGnomeTrigger() });

            // ============================================================ ROUND 17 (3 cards)

            // [MIS_025] The Replicator-inator — 5-mana 5/5 Neutral Legendary Mech, Miniaturize + Gigantify.
            // After you play a minion with the same Attack as this, summon a copy of it.
            Add(106232, "MIS_025", card =>
            {
                Expect(card, "MIS_025", "The Replicator-inator", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.LEGENDARY);
                card.Power = new Power { Trigger = ReplicatorInatorTrigger() };
                AddMiniaturize(card, "MIS_025t");
                AddGigantify(card, "MIS_025t1");
            });
            Add(108628, "MIS_025t", card => card.Power = new Power { Trigger = ReplicatorInatorTrigger() });
            Add(108629, "MIS_025t1", card => card.Power = new Power { Trigger = ReplicatorInatorTrigger() });

            // [TOY_607] Inventor Boom — 8-mana 7/7 Warrior Legendary minion.
            // Battlecry: Resurrect two different friendly Mechs that cost (5) or more. They attack random enemies.
            Add(103443, "TOY_607", card =>
            {
                Expect(card, "TOY_607", "Inventor Boom", CardType.MINION, 8, CardClass.WARRIOR, Rarity.LEGENDARY);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(InventorBoom) };
            });

            // [TOY_520] Observer of Mysteries — 3-mana 2/2 Neutral Rare minion.
            // Battlecry: Cast 2 random Secrets. At the start of your turn, destroy them.
            Add(103549, "TOY_520", card =>
            {
                Expect(card, "TOY_520", "Observer of Mysteries", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(ObserverOfMysteries) };
            });
            // [TOY_520e] Pondering Wisdom — "At the start of your turn, destroy this Secret."
            Add(108790, "TOY_520e", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(DestroyPonderedSecret)
                    }
                });

            // ============================================================ ROUND 19 (3 cards)

            // [TOY_341] Nostalgic Clown — 5-mana 6/5 Neutral Epic minion, Miniaturize.
            // Miniaturize. Battlecry: If you've played a higher Cost card while holding this, deal 4 damage.
            Add(103333, "TOY_341", card =>
            {
                Expect(card, "TOY_341", "Nostalgic Clown", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.EPIC);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.Power = new Power
                {
                    Trigger = NostalgicClownHoldTrigger(),
                    PowerTask = new CustomTask(NostalgicClownBattlecry)
                };
                AddMiniaturize(card, "TOY_341t");
            });
            Add(103334, "TOY_341t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.Power = new Power
                {
                    Trigger = NostalgicClownHoldTrigger(),
                    PowerTask = new CustomTask(NostalgicClownBattlecry)
                };
            });

            // [TOY_803] Jade Display — 1-mana 1/1 Druid Epic minion.
            // Deathrattle: Your Jade Displays have +1/+1 this game. Shuffle 2 of them into your deck.
            Add(104598, "TOY_803", card =>
            {
                Expect(card, "TOY_803", "Jade Display", CardType.MINION, 1, CardClass.DRUID, Rarity.EPIC);
                card.Power = new Power { DeathrattleTask = new CustomTask(JadeDisplayDeathrattle) };
            });
            // Official actors: TOY_803e 'Jade Sales' ("Your Jade Displays this game have +1/+1.") as the controller's
            // per-death tracker, and TOY_803e2 'Jade Profits' ("+1/+1.") as the stat buff on each Jade Display.
            Add(111518, "TOY_803e", card => card.Power = new Power());
            Add(111519, "TOY_803e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) });

            // [TOY_822] Silk Stitching — 2-mana Death Knight Epic spell, Discover.
            // Choose a friendly minion. Discover a spell that costs (4) or less for it to cast when it dies.
            Add(104632, "TOY_822", card =>
            {
                Expect(card, "TOY_822", "Silk Stitching", CardType.SPELL, 2, CardClass.DEATHKNIGHT, Rarity.EPIC);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TOY_822/v1",
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion m && m.Controller == c && m.Zone == c.BoardZone)
                                s[GameTag.TAG_SCRIPT_DATA_NUM_1] = m.Id;
                        }),
                        new DiscoverThenContinueTask(SilkStitchingSpellOffers, MarkDiscover),
                        new CustomTask(SilkStitchingChoose))
                };
            });
            // [TOY_822e] Darkness Within — "Cast {0} when the minion dies." The chosen spell's asset id is stored in
            // TAG_SCRIPT_DATA_NUM_1 on this actor; its DeathrattleTask runs with source = the dying minion.
            Add(106495, "TOY_822e", card =>
                card.Power = new Power { DeathrattleTask = new CustomTask(SilkStitchingDeathrattle) });

            // [TOY_382e]/[TOY_403] not in this batch.
        }

        // ---------------------------------------------------------------- shared helpers

        private static void Expect(Card card, string id, string name, CardType type, int cost, CardClass cls, Rarity rarity)
        {
            if (card.Name != name || card.Type != type || card.Cost != cost || card.Class != cls || card.Rarity != rarity ||
                (int)card.Set != Whizbang || !card.Collectible || card.AssetId <= 0)
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        // Miniaturize (tag 3318) / Gigantify (tag 3399) resolve from the played-minion hook in PlayCard.FinishMinionPlay.
        // The printed token is the related card (tag 1452): the Mini token carries client tag 3319, the Gigantic token
        // carries client tag 3400. Cards without a linked token use the printed naming convention (id + "t" / "t1").
        private static readonly GameTag MiniaturizeTag = (GameTag)3318;
        private static readonly GameTag GigantifyTag = (GameTag)3399;
        private static readonly GameTag MiniTokenTag = (GameTag)3319;
        private static readonly GameTag GiganticTokenTag = (GameTag)3400;
        private static readonly GameTag RelatedCardTag = (GameTag)1452;

        private static void AddMiniaturize(Card card, string tokenId)
        {
            if (card[MiniaturizeTag] != 1 || string.IsNullOrEmpty(tokenId))
                throw new InvalidOperationException("Printed card is not Miniaturize: " + card.Id);
        }

        private static void AddGigantify(Card card, string tokenId)
        {
            if (card[GigantifyTag] != 1 || string.IsNullOrEmpty(tokenId))
                throw new InvalidOperationException("Printed card is not Gigantify: " + card.Id);
        }

        private static string RelatedTokenId(Card card)
        {
            int related = card[RelatedCardTag];
            if (related <= 0) return null;
            return Cards.FromAssetId(related)?.Id;
        }

        private static string MiniTokenId(Card card)
        {
            string related = RelatedTokenId(card);
            if (related != null && Cards.FromId(related)[MiniTokenTag] == 1) return related;
            return card.Id + "t";
        }

        private static string GiganticTokenId(Card card)
        {
            string related = RelatedTokenId(card);
            if (related != null && Cards.FromId(related)[GiganticTokenTag] == 1) return related;
            return card[MiniaturizeTag] == 1 ? card.Id + "t1" : related ?? card.Id + "t";
        }

        internal static void OnMinionPlayed(Minion minion)
        {
            if (minion == null || minion.Game.State != State.RUNNING) return;
            Card card = minion.Card;
            if (!card.Collectible) return;
            if (card[MiniaturizeTag] == 1) AddTokenToHand(minion, MiniTokenId(card));
            if (card[GigantifyTag] == 1) AddTokenToHand(minion, GiganticTokenId(card));
        }

        private static void AddTokenToHand(IPlayable played, string tokenId)
        {
            Card token = Cards.FromId(tokenId);
            if (token == null || token.AssetId <= 0) throw new InvalidOperationException("Missing printed page token: " + tokenId);
            var entity = Entity.FromCard(played.Controller, token,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = played.Id });
            Generic.AddHandPhase(played.Controller, entity);
        }
        private static readonly string[] ToySoldiers =
        {
            "TOY_814t", "TOY_814t2", "TOY_814t3", "TOY_814t4", "TOY_814t5", "TOY_814t6", "TOY_814t7", "TOY_814t8"
        };

        private static readonly int[] ToySoldierDbf =
        {
            103641, 105465, 105466, 105467, 105468, 105469, 105470, 105471
        };

        // ---------------------------------------------------------------- TOY_354 R.C. Rampage

        // Six 1/1 R.C. Hounds (TOY_358t) fill the available board slots. Every Hound that could not fit gives the
        // Hounds that did +1/+1 (TOY_354e, script-sized); with an empty board all six arrive as 1/1.
        private static void RCRampage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var hounds = new List<Minion>();
            for (int i = 0; i < 6; i++)
            {
                if (c.BoardZone.IsFull) break;
                var hound = (Minion)Entity.FromCard(c, Cards.FromId("TOY_358t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id, [GameTag.CREATOR] = s.Id });
                Generic.SummonBlock(g, hound, -1, s);
                if (hound.Zone == c.BoardZone) hounds.Add(hound);
            }
            int missed = 6 - hounds.Count;
            if (missed <= 0) return;
            foreach (var hound in hounds)
                if (hound.Zone == c.BoardZone && !hound.IsDead && !hound.ToBeDestroyed)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_354e"), (IPlayable)s, hound, missed, missed);
        }

        // ---------------------------------------------------------------- TOY_382 / TOY_381 helpers

        // ---------------------------------------------------------------- TOY_390 Clearance Promoter

        // "Deathrattle: Reduce the Cost of two spells in your hand by (1)." Two distinct spells are chosen at random
        // (up to the number available) and each gets a persistent -1 Cost modifier via the official TOY_390e actor.
        private static void ClearancePromoter(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var spells = c.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToArray();
            if (spells.Length == 0) return;
            if (spells.Length > 1) g.OnRandomHappened(true);
            var chosen = spells.Length <= 2 ? spells : spells.ChooseNElements(2, g.Random).ToArray();
            foreach (var spell in chosen)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_390e"), (IPlayable)s, spell);
        }

        // ---------------------------------------------------------------- TOY_641 Umpire's Grasp

        // "Deathrattle: Draw a Demon and reduce its Cost by (2)." A random Demon minion in the deck is drawn through
        // the normal draw pipeline; only a Demon that actually reached the hand gets the persistent -2 modifier.
        private static void DrawDemonAndDiscount(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var demons = c.DeckZone.Where(p => p is Minion && p.Card.IsRace(Race.DEMON)).ToArray();
            if (demons.Length == 0) return;
            var chosen = demons.Length == 1 ? demons[0] : demons[g.Random.Next(demons.Length)];
            if (demons.Length > 1) g.OnRandomHappened(true);
            var drawn = Generic.Draw(c, chosen);
            if (drawn != null && drawn.Zone == c.HandZone)
                CostRules.AddModifier((Playable)drawn, EffectOperator.SUB, 2);
        }

        // ---------------------------------------------------------------- TOY_642 Ball Hog

        // "Deal 3 damage to the lowest Health enemy." Enemies are the enemy hero and their living minions; ties for the
        // lowest current Health are broken at random. DamageTask uses the Ball Hog as source, so Lifesteal heals.
        private static void DamageLowestHealthEnemy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var enemies = new List<ICharacter> { c.Opponent.Hero };
            enemies.AddRange(c.Opponent.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable && m.Health > 0));
            var alive = enemies.Where(e => !e.IsDead && e.Health > 0).ToArray();
            if (alive.Length == 0) return;
            int lowest = alive.Min(e => e.Health);
            var tied = alive.Where(e => e.Health == lowest).ToArray();
            var chosen = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
            if (tied.Length > 1) g.OnRandomHappened(true);
            new DamageTask(3, EntityType.TARGET).Process(g, c, s, chosen, stack);
        }

        // ---------------------------------------------------------------- TOY_824 Darkthorn Quilter

        // "At the end of your turn, deal this minion's Attack damage randomly split among enemies." Each point is a
        // separate 1-damage hit re-rolled over the living enemy characters (hero included); Attack is read at trigger
        // time, so buffs and damage-based Attack changes are honoured.
        private static void DarkthornQuilter(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion quilter) || quilter.Zone != c.BoardZone || quilter.IsDead || quilter.ToBeDestroyed) return;
            int damage = quilter.AttackDamage;
            if (damage <= 0) return;
            SplitHits.Inline(g, c, s, damage, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1),
                deathProcessing: true);
        }

        // ---------------------------------------------------------------- TOY_814 Bucket of Soldiers

        // "Deathrattle: Summon five 1/1 Soldiers with random Bonus Effects." The printed Toy Soldier tokens each carry
        // one of the eight Bonus Effect keywords; five independent uniform picks are summoned in the dying slot.
        private static void BucketOfSoldiers(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int i = 0; i < 5 && !c.BoardZone.IsFull; i++)
            {
                string id = ToySoldiers[g.Random.Next(ToySoldiers.Length)];
                g.OnRandomHappened(true);
                new SummonTask(id, SummonSide.DEATHRATTLE).Process(g, c, s, null, stack);
            }
        }

        // ---------------------------------------------------------------- Discover helpers (TOY_006 and friends)

        // ---------------------------------------------------------------- TOY_893 Nesting Golem

        // "Deathrattle: Resummon this with -1/-1." Mirrors Rattlegore's stage chain: each resummoned body is a cloned
        // Card definition with its base stats one lower, so Silence keeps the reduced stage and buffs never carry over.
        // The chain stops when the next body would have 0 Health (4/3 -> 3/2 -> 2/1).
        private static void NestingGolem(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || c.BoardZone.IsFull) return;
            int nextAttack = me.Card.ATK - 1;
            int nextHealth = me.Card.Health - 1;
            if (nextAttack < 0 || nextHealth <= 0) return;
            int stage = me[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var stageCard = me.Card.WithBaseStats(nextAttack, nextHealth, GameTag.TAG_SCRIPT_DATA_NUM_1, stage + 1);
            var back = (Minion)Entity.FromCard(c, stageCard, new EntityData
            {
                [GameTag.DISPLAYED_CREATOR] = me.Id,
                [GameTag.TAG_SCRIPT_DATA_NUM_1] = stage + 1
            });
            Generic.SummonBlock(g, back, EffectContext.DeathrattlePosition(c, s), s);
        }

        // ---------------------------------------------------------------- TOY_894/TOY_895/TOY_896 Origami

        private static bool OtherBoardMinion(IEntity s, IPlayable t, out Minion me, out Minion other)
        {
            me = s as Minion;
            other = t as Minion;
            return me != null && other != null && other.Id != me.Id && other.Zone == other.Controller.BoardZone
                && !other.IsDead && !other.ToBeDestroyed && me.Zone == me.Controller.BoardZone;
        }

        // "Battlecry: Swap Attack with another minion." Both Attack values are read before either SET enchantment is
        // attached, so the exchange is symmetric; the official TOY_894e actor keeps the swapped Attack after buffs
        // and is removed by Silence (restoring the printed Attack).
        private static void OrigamiSwapAttack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!OtherBoardMinion(s, t, out Minion me, out Minion other)) return;
            int mine = me.AttackDamage, theirs = other.AttackDamage;
            if (mine == theirs) return;
            var actor = Cards.FromId("TOY_894e");
            Generic.AddEnchantmentBlock(g, actor, me, me, theirs);
            Generic.AddEnchantmentBlock(g, actor, me, other, mine);
        }

        // "Battlecry: Swap Health with another minion." Current Health is exchanged; SET Max Health clears damage on
        // both bodies, so a damaged minion contributes its remaining Health.
        private static void OrigamiSwapHealth(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!OtherBoardMinion(s, t, out Minion me, out Minion other)) return;
            int mine = me.Health, theirs = other.Health;
            if (mine == theirs) return;
            var actor = Cards.FromId("TOY_895e");
            Generic.AddEnchantmentBlock(g, actor, me, me, theirs);
            Generic.AddEnchantmentBlock(g, actor, me, other, mine);
        }

        // "Battlecry: Swap stats with another minion." Attack and Health are both exchanged through the official
        // TOY_896e actor (script values: Attack, Health).
        private static void OrigamiSwapStats(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!OtherBoardMinion(s, t, out Minion me, out Minion other)) return;
            int myAttack = me.AttackDamage, myHealth = me.Health;
            int theirAttack = other.AttackDamage, theirHealth = other.Health;
            if (myAttack == theirAttack && myHealth == theirHealth) return;
            var actor = Cards.FromId("TOY_896e");
            Generic.AddEnchantmentBlock(g, actor, me, me, theirAttack, theirHealth);
            Generic.AddEnchantmentBlock(g, actor, me, other, myAttack, myHealth);
        }

        // ---------------------------------------------------------------- TOY_897 Floppy Hydra

        // "Deathrattle: Shuffle a copy of this into your deck with permanently doubled Attack and Health." The copy is
        // a fresh card of the same definition whose deck-side stats are fixed at twice the dying body's current Attack
        // and maximum Health; those stats persist when it is drawn and played, and its own Deathrattle doubles again.
        private static void FloppyHydra(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion hydra)) return;
            int attack = hydra.AttackDamage * 2;
            int health = hydra.BaseHealth * 2;
            Generic.Copy(c, s, hydra, Zone.DECK, initialize: copy =>
            {
                if (copy is Minion minion)
                {
                    minion.AttackDamage = attack;
                    minion.BaseHealth = health;
                }
            });
        }

        // ---------------------------------------------------------------- TOY_826 Threads of Despair

        // "Give all minions 'Deathrattle: Deal 1 damage to all minions.'" Every living minion on both battlefields
        // receives the official TOY_826e deathrattle actor; Deathrattle processing resolves each attached task when
        // that minion dies (Silence removes it with the other enchantments).
        private static void ThreadsOfDespair(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Cards.FromId("TOY_826e");
            var minions = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            foreach (var minion in minions)
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, minion);
        }

        // ---------------------------------------------------------------- TOY_828 Amateur Puppeteer

        // "Deathrattle: Give Undead in your hand +2/+2." Every Undead card currently in the controller's hand receives
        // the official TOY_828e4 hand-buff actor (+2/+2); non-Undead hand cards are untouched.
        private static void AmateurPuppeteer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Cards.FromId("TOY_828e4");
            var undead = c.HandZone.Where(p => p.Card.IsRace(Race.UNDEAD)).ToArray();
            foreach (var card in undead)
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, card);
        }

        // ---------------------------------------------------------------- TOY_916 Sketch Artist

        // "Battlecry: Draw a Shadow spell. Get a Temporary copy of it." A random Shadow spell (school 6) is drawn
        // through the normal draw pipeline; only a spell that actually reached hand gets the Temporary copy.
        private static void SketchArtist(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 6);
            if (drawn == null || drawn.Zone != c.HandZone) return;
            Generic.Copy(c, s, drawn, Zone.HAND, initialize: card => TemporaryRules.Make(card));
        }

        // ---------------------------------------------------------------- MIS_703 INFERNAL!

        // "Battlecry: Set your hero's remaining Health to 15." Health is moved to exactly 15 in either direction; Armor
        // is not touched, a reduction is ordinary damage (so it records damage facts) and a raise is an ordinary heal.
        private static void Infernal(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var hero = c.Hero;
            int current = hero.Health;
            if (current > 15) hero.Damage += current - 15;
            else if (current < 15) new HealTask(15 - current, EntityType.HERO).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- TOY_810 Painter's Virtue

        // "After your hero attacks, give minions in your hand +1/+1." Every minion in hand receives the official
        // TOY_810e actor; non-minion hand cards are untouched.
        private static void PaintersVirtue(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Cards.FromId("TOY_810e");
            foreach (var minion in c.HandZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, minion);
        }

        // ---------------------------------------------------------------- TOY_375 Sleet Skater

        // "Battlecry: Freeze an enemy minion. Gain Armor equal to its Attack." Attack is read before the freeze, then
        // the target is frozen through the shared Freeze task and its controller's opponent gains that much Armor.
        private static void SleetSkater(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.Zone != c.Opponent.BoardZone || victim.IsDead || victim.ToBeDestroyed) return;
            int attack = Math.Max(0, victim.AttackDamage);
            ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, t, stack);
            if (attack > 0) new ArmorTask(attack).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- TOY_307 Sweetened Snowflurry

        // "Battlecry: Get 2 random Temporary Frost spells." Two distinct implemented Frost spells from the controller's
        // class-and-neutral match pool are created into hand and marked Temporary (discarded at end of turn).
        private static void SweetenedSnowflurry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
            var frost = pool.WithoutSource(pool.ClassAndNeutral(c.HeroClass), s)
                .Where(card => card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == 3).ToArray();
            if (frost.Length == 0) return;
            Card[] chosen = frost.Length <= 2 ? frost : frost.ChooseNElements(2, g.Random).ToArray();
            if (frost.Length > 2) g.OnRandomHappened(true);
            foreach (var card in chosen)
            {
                var entity = Entity.FromCard(c, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                TemporaryRules.Make(entity);
                Generic.AddHandPhase(c, entity);
            }
        }

        // ---------------------------------------------------------------- TOY_340 Nostalgic Initiate

        // "The first time you cast a spell, gain +2/+2." A friendly-spell AFTER_CAST trigger adds the official
        // TOY_340t actor to this minion and removes itself after the first spell, so later spells do nothing.
        private static void InitiatePower(Card card)
        {
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("TOY_340t", EntityType.SOURCE),
                    RemoveAfterTriggered = true
                }
            };
        }

        // ---------------------------------------------------------------- TOY_386 Giftwrapped Whelp

        // "Battlecry: If you're holding a Dragon, give it and this minion +1/+1." One held Dragon (random when several)
        // and the Whelp each receive the official TOY_386e actor; with no Dragon in hand nothing happens.
        private static void GiftwrappedWhelp(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone) return;
            var dragons = c.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DRAGON)).ToArray();
            if (dragons.Length == 0) return;
            var actor = Cards.FromId("TOY_386e");
            Minion dragon = dragons.Length == 1 ? dragons[0] : dragons[g.Random.Next(dragons.Length)];
            if (dragons.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, actor, me, dragon);
            Generic.AddEnchantmentBlock(g, actor, me, me);
        }

        // ---------------------------------------------------------------- MIS_301 Overgrown Beanstalk

        // "Summon a 2/2 Treant. Draw a card for each Treant you control." The Treant is summoned first, then every
        // friendly Treant (including the new one and any earlier Treant, e.g. from other cards) draws one card.
        private static void OvergrownBeanstalk(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new SummonTask("MIS_301t").Process(g, c, s, t, stack);
            int treants = c.BoardZone.Interactable.Count(m => !m.IsDead && !m.ToBeDestroyed && Dragons.DragonsModules.IsTreant(m));
            if (treants > 0) new DrawTask(treants).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- MIS_107 Malfunction

        // "Deal $3 damage split among all enemy minions. If your deck has no minions, deal $3 more." One separate
        // 1-damage hit per point is rolled over the living enemy minions (Spell Damage adds to the total hits).
        private static void Malfunction(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int amount = c.DeckZone.Any(p => p.Card.Type == CardType.MINION) ? 3 : 6;
            int hits = amount + SpellDamageRules.Bonus(s as IPlayable);
            if (hits <= 0) return;
            SplitHits.Inline(g, c, s, hits, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1), true);
        }

        // ---------------------------------------------------------------- MIS_307 Murloc Growfin

        // "Battlecry: Summon a Tinyfin with Rush and stats equal to this minion's." The printed Molded Tinyfin token
        // (MIS_307t) is summoned with its Attack and Health set to this minion's current values.
        private static void MurlocGrowfin(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || c.BoardZone.IsFull) return;
            var tiny = (Minion)Entity.FromCard(c, Cards.FromId("MIS_307t"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id, [GameTag.CREATOR] = s.Id });
            tiny.AttackDamage = me.AttackDamage;
            tiny.BaseHealth = me.Health;
            Generic.SummonBlock(g, tiny, -1, s);
        }

        // ---------------------------------------------------------------- TOY_521 Sandbox Scoundrel

        // "Battlecry: Your next card this turn costs (2) less." A one-use controller cost rule for the next card paid
        // this turn; it expires with the turn and is not consumed by non-card actions.
        private static void SandboxScoundrel(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            CostRules.AddNextCardRule(c, reduction: 2, expiryTurn: g.Turn);
        }

        // ---------------------------------------------------------------- TOY_915 Tabletop Roleplayer

        private static void TabletopRoleplayerSetup(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.DEMON }
            });
            card.Power = new Power { PowerTask = new AddEnchantmentTask("TOY_915e", EntityType.TARGET) };
        }

        // ---------------------------------------------------------------- TOY_877 Wish Upon a Star

        // "Give +2/+3 to all minions in your hand, deck, and battlefield." Every friendly board minion and every minion
        // card in the controller's hand and deck receives the official TOY_877e1 actor; spells and the enemy board are
        // untouched.
        private static void WishUponAStar(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Cards.FromId("TOY_877e1");
            foreach (var minion in c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray())
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, minion);
            foreach (var minion in c.HandZone.Concat(c.DeckZone).OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, minion);
        }

        // ---------------------------------------------------------------- ROUND 3 WAVE HELPERS

        // ---------------------------------------------------------------- TOY_906 Botface

        // "After this takes damage, get two random Minis." Minis are the implemented printed Mini-token cards (client
        // tag 3319); two independent uniform picks enter the controller's hand.
        private static void Botface(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var minis = Cards.All.Where(card => card[(GameTag)3319] == 1 && card.Implemented && card.AssetId > 0)
                .OrderBy(card => card.AssetId).ToArray();
            if (minis.Length == 0) return;
            for (int i = 0; i < 2; i++)
            {
                var pick = minis.Length == 1 ? minis[0] : minis[g.Random.Next(minis.Length)];
                if (minis.Length > 1) g.OnRandomHappened(true);
                var entity = Entity.FromCard(c, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddHandPhase(c, entity);
            }
        }

        // ---------------------------------------------------------------- TOY_371 Manufacturing Error

        // "Draw 3 cards. If your deck has no minions, they cost (3) less." Three cards are drawn through the normal
        // draw pipeline (burns and fatigue included); after the draws, if no minion card remains in the deck, each
        // drawn card that reached hand gets the official TOY_371e cost-reduction actor (-3).
        private static void ManufacturingError(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = new List<IPlayable>();
            for (int i = 0; i < 3; i++)
            {
                var card = Generic.Draw(c);
                if (card != null && card.Zone == c.HandZone) drawn.Add(card);
            }
            if (c.DeckZone.Any(p => p.Card.Type == CardType.MINION)) return;
            var actor = Cards.FromId("TOY_371e");
            foreach (var card in drawn)
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, card);
        }

        // ---------------------------------------------------------------- TOY_377 Frost Lich Cross-Stitch

        // "Deal $3 damage to a character. If it dies, summon a 3/6 Water Elemental that Freezes." Damage uses the
        // spell-damage-scaled DamageTask. A minion target left dead/destroyed by that damage causes the printed
        // Water Elemental (CS2_033, FREEZE tag) to be summoned onto the caster's board if there is room.
        private static void FrostLichCrossStitch(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is ICharacter target)) return;
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
            if (target is Minion victim && (victim.IsDead || victim.ToBeDestroyed) && !c.BoardZone.IsFull)
                new SummonTask("CS2_033").Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- TOY_602 Chemical Spill

        // "Summon the highest Cost minion from your hand, then deal $5 damage to it." The highest current-Cost minion
        // in hand (ties broken at random) is removed from hand and summoned without triggering its Battlecry; it then
        // takes spell-damage-scaled 5 damage from the spell.
        private static void ChemicalSpill(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minions = c.HandZone.OfType<Minion>().ToArray();
            if (minions.Length == 0 || c.BoardZone.IsFull) return;
            int highest = minions.Max(m => m.Cost);
            var top = minions.Where(m => m.Cost == highest).ToArray();
            var chosen = top.Length == 1 ? top[0] : top[g.Random.Next(top.Length)];
            if (top.Length > 1) g.OnRandomHappened(true);
            c.HandZone.Remove(chosen);
            Generic.SummonBlock(g, chosen, -1, s);
            if (chosen.Zone == c.BoardZone && !chosen.IsDead && !chosen.ToBeDestroyed)
                new DamageTask(5, EntityType.TARGET, spellDmg: true).Process(g, c, s, chosen, stack);
        }

        // ---------------------------------------------------------------- TOY_506 Once Upon a Time...

        // "Summon a random 3-Cost Beast, Dragon, Elemental, and Murloc." One random implemented 3-Cost minion of each
        // race is picked from the match's summon pool and summoned in that order; summons stop at the board cap.
        private static void OnceUponATime(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c);
            if (!pool.TryMinionsOfCost(3, out var bucket)) return;
            var candidates = pool.WithoutSource(bucket, s);
            foreach (var race in new[] { Race.BEAST, Race.DRAGON, Race.ELEMENTAL, Race.MURLOC })
            {
                if (c.BoardZone.IsFull) break;
                var matching = candidates.Where(card => card.Type == CardType.MINION && card.IsRace(race)).ToArray();
                if (matching.Length == 0) continue;
                var pick = matching.Length == 1 ? matching[0] : matching[g.Random.Next(matching.Length)];
                if (matching.Length > 1) g.OnRandomHappened(true);
                var minion = (Minion)Entity.FromCard(c, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.SummonBlock(g, minion, -1, s);
            }
        }

        // ---------------------------------------------------------------- TOY_714 Fly Off the Shelves

        // "Deal $1 damage to all enemy minions. Repeat for each Dragon you're holding." Once, plus once per Dragon in the
        // caster's hand; each repeat is a spell-damage-scaled 1 damage to every living enemy minion, with death
        // processing between repeats so dead minions are not hit again.
        private static void FlyOffTheShelves(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int repeats = 1 + c.HandZone.OfType<Minion>().Count(m => m.Card.IsRace(Race.DRAGON));
            for (int i = 0; i < repeats; i++)
            {
                new DamageTask(1, EntityType.OP_MINIONS, spellDmg: true).Process(g, c, s, t, stack);
                g.DeathProcessingAndAuraUpdate();
            }
        }

        // ---------------------------------------------------------------- MIS_903 Dubious Purchase

        // Combo destroy half: one uniformly random living, targetable enemy minion is destroyed.
        private static void DestroyRandomEnemyMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var targets = c.Opponent.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable).ToArray();
            if (targets.Length == 0) return;
            var victim = targets.Length == 1 ? targets[0] : targets[g.Random.Next(targets.Length)];
            if (targets.Length > 1) g.OnRandomHappened(true);
            new DestroyTask(EntityType.TARGET).Process(g, c, s, victim, stack);
        }

        // ---------------------------------------------------------------- MIS_302 Buy One, Get One Freeze

        // "Freeze a minion. Summon a Frozen copy of it." The chosen minion (either side) is frozen; if the caster's
        // board has room, a copy of that minion is summoned for the caster and is itself frozen. Copying carries the
        // target's current stats/enchantments; the copy is not another Battlecry trigger.
        private static void BuyOneGetOneFreeze(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.IsDead || victim.ToBeDestroyed) return;
            ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, t, stack);
            if (c.BoardZone.IsFull) return;
            var copy = Generic.Copy(c, s, victim, Zone.PLAY);
            if (copy is Minion frozen && frozen.Zone == c.BoardZone) g.Facts.Freeze(frozen, s);
        }

        // ---------------------------------------------------------------- TOY_827 Shambling Zombietank

        // "Battlecry: Spend 5 Corpses to summon a copy of this." Only when at least 5 Corpses are available (and there
        // is board room for the copy) are the Corpses spent; SummonCopyTask adds a fresh 3/2 Taunt copy.
        private static void ShamblingZombietank(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || c.BoardZone.IsFull) return;
            if (CorpseRules.TrySpend(c, 5, s))
                new SummonCopyTask(EntityType.SOURCE).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- MIS_101 Foamrender

        // "Whenever your hero attacks, spend 3 Corpses to gain +1 Durability." The ATTACK declaration trigger runs
        // before the attack's own durability loss; when 3 Corpses are spent, the weapon's maximum Durability tag is
        // raised by one, so the upcoming loss leaves it still equipped with its previous remaining Durability.
        private static void Foamrender(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Weapon weapon) || c.Hero.Weapon != weapon || weapon.Durability <= 0) return;
            if (!CorpseRules.TrySpend(c, 3, s)) return;
            weapon[GameTag.DURABILITY] = weapon[GameTag.DURABILITY] + 1;
        }

        // ---------------------------------------------------------------- TOY_850 Magical Dollhouse

        // (Activation task inline in Apply: adds the one-turn Spell Damage +1 hero actor TOY_850e.)

        // ---------------------------------------------------------------- TOY_359 Jungle Gym

        // "Deal 1 damage to a random enemy. Repeat for each friendly Beast." One hit plus one per friendly Beast; each
        // hit re-rolls over the living enemy characters (hero included) with death processing in between.
        private static void JungleGym(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int repeats = 1 + c.BoardZone.Interactable
                .Count(m => !m.IsDead && !m.ToBeDestroyed && m.Card.IsRace(Race.BEAST));
            SplitHits.Inline(g, c, s, repeats, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1),
                deathProcessing: true);
        }

        // ---------------------------------------------------------------- MIS_919 Puppet Theatre

        // "Choose an enemy minion. Get a 1/1 copy of it that costs (1)." A copy of the chosen enemy minion is created
        // into the controller's hand; the copy carries the official MIS_919e 1/1 stat actor and a persistent SET-1
        // Cost modifier. The original enemy minion is untouched.
        private static void PuppetTheatre(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.Controller != c.Opponent || victim.Zone != c.Opponent.BoardZone
                || victim.IsDead || victim.ToBeDestroyed) return;
            var copy = Generic.Copy(c, s, victim, Zone.HAND);
            if (copy == null || copy.Zone != c.HandZone) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("MIS_919e"), (IPlayable)s, copy);
            CostRules.AddModifier((Playable)copy, EffectOperator.SET, 1);
        }

        // ---------------------------------------------------------------- TOY_644 Red Card

        // "Make a minion go Dormant for 2 turns." Uses the shared DormantRules timed sleeper (same path as Warden
        // Maiev) with the official Toy_644e1 'Red Carded' clock actor; the minion wakes at its controller's second
        // turn start after becoming Dormant.
        private static void RedCard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.Zone != victim.Controller.BoardZone || victim.IsDead || victim.ToBeDestroyed)
                return;
            DormantRules.Make(victim, 2, "Toy_644e1", s);
        }

        // ---------------------------------------------------------------- MIS_026 Puppetmaster Dorian

        // "After you draw a minion, get a 1/1 copy of it that costs (1)." Friendly DRAW trigger: only a drawn Minion
        // that reached the controller's hand is copied; the copy enters hand with the official MIS_026e 1/1 actor and
        // a persistent SET-1 Cost modifier. Non-minion draws do nothing.
        private static void PuppetmasterDorian(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
            if (drawn == null || drawn.Zone != c.HandZone || drawn.Controller != c) return;
            var copy = Generic.Copy(c, s, drawn, Zone.HAND);
            if (copy == null || copy.Zone != c.HandZone) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("MIS_026e"), (IPlayable)s, copy);
            CostRules.AddModifier((Playable)copy, EffectOperator.SET, 1);
        }

        // ---------------------------------------------------------------- ROUND 6 WAVE A HELPERS

        // ---------------------------------------------------------------- TOY_351 Mystery Egg

        // "Deathrattle: Get a copy of a random Beast in your deck. It costs (3) less." A uniformly random Beast card
        // entity in the controller's deck is copied into hand (the original stays in the deck); the copy carries the
        // official TOY_351e1 'Hatched!' -3 Cost actor. The Mini token (TOY_351t) shares this Deathrattle.
        private static void MysteryEgg(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var beasts = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST) && !m.IsDead).ToArray();
            if (beasts.Length == 0) return;
            var chosen = beasts.Length == 1 ? beasts[0] : beasts[g.Random.Next(beasts.Length)];
            if (beasts.Length > 1) g.OnRandomHappened(true);
            var copy = Generic.Copy(c, s, chosen, Zone.HAND);
            if (copy != null && copy.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_351e1"), (IPlayable)s, copy);
        }

        // ---------------------------------------------------------------- TOY_357 King Plush

        // "Battlecry: Return all minions with less Attack than this to their owner's decks." Every other living
        // board minion on either side whose current Attack is strictly below King Plush's Attack is shuffled into its
        // owner's deck through the shared ShuffleFromBoardIntoDeck path. Minions with equal or greater Attack stay.
        private static void KingPlush(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone) return;
            int attack = me.AttackDamage;
            var targets = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                .Where(m => m.Id != me.Id && !m.IsDead && !m.ToBeDestroyed && m.Zone == m.Controller.BoardZone
                    && m.AttackDamage < attack)
                .ToArray();
            foreach (var minion in targets)
            {
                if (minion.ToBeDestroyed || minion.IsDead || minion.Zone != minion.Controller.BoardZone) continue;
                var owner = minion.Controller;
                minion.Zone.Remove(minion);
                if (minion.AppliedEnchantments != null)
                    foreach (var enchantment in minion.AppliedEnchantments.ToArray()) enchantment.Remove();
                minion.Reset();
                if (!Generic.ShuffleFromBoardIntoDeck(owner, s, minion)) owner.GraveyardZone.Add(minion);
            }
        }

        // ---------------------------------------------------------------- TOY_507 Fairy Tale Forest

        // "Draw a Battlecry minion. It costs (1) less." Draws the first matching minion in deck order through the
        // shared DrawWhere pipeline; the drawn card receives the official TOY_507e 'Enchanted' -1 Cost actor.
        private static void FairyTaleForest(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var drawn = ctx.DrawWhere(p => p is Minion m && m.Card[GameTag.BATTLECRY] == 1);
            if (drawn != null && drawn.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_507e"), (IPlayable)s, drawn);
        }

        // ---------------------------------------------------------------- TOY_515 Sonya Waterdancer

        // "After you play a 1-Cost minion, get a copy of it that costs (0)." Friendly AFTER_PLAY_MINION trigger gated
        // on the played minion's printed Cost of 1; a fresh copy enters hand with the official TOY_515e3 'Fancy
        // Footwork' SET-0 Cost actor.
        private static void SonyaWaterdancer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion played) || played.Zone != c.BoardZone || played.Controller != c) return;
            var copy = Generic.Copy(c, s, played, Zone.HAND);
            if (copy != null && copy.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_515e3"), (IPlayable)s, copy);
        }

        // ---------------------------------------------------------------- TOY_651 Lab Patron

        // "Whenever you gain Armor, summon another Lab Patron (once per turn)." Hero ARMOR trigger with a positive
        // gain (armor loss does not qualify). Each Lab Patron tracks the turn on which it last triggered in
        // TAG_SCRIPT_DATA_NUM_1, so it summons at most once per turn and a newly summoned copy gets its own trigger.
        private static void LabPatron(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (me[GameTag.TAG_SCRIPT_DATA_NUM_1] == g.Turn || c.BoardZone.IsFull) return;
            me[GameTag.TAG_SCRIPT_DATA_NUM_1] = g.Turn;
            var before = c.BoardZone.GetAll().OfType<Minion>().Where(m => m.Card.IsSameCardAs(me.Card)).Select(m => m.Id).ToHashSet();
            new SummonCopyTask(EntityType.SOURCE).Process(g, c, s, t, stack);
            // The copy inherits the runtime turn marker; a freshly summoned Patron has not used its own trigger yet.
            foreach (var copy in c.BoardZone.GetAll().OfType<Minion>().Where(m => m.Card.IsSameCardAs(me.Card) && !before.Contains(m.Id)))
                copy[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
        }

        // ---------------------------------------------------------------- TOY_806 Sky Mother Aviana

        // "Battlecry: Shuffle 10 random Legendary minions into your deck. They cost (1)." Ten independent uniform
        // picks from the controller's class-and-neutral Legendary minion pool; each new entity enters the deck with
        // the official TOY_806e "Harpy's Blessing" SET-1 Cost actor.
        private static void SkyMotherAviana(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
            var legends = pool.WithoutSource(pool.ClassAndNeutral(c.HeroClass), s)
                .Where(card => card.Type == CardType.MINION && card.Rarity == Rarity.LEGENDARY).ToArray();
            if (legends.Length == 0) return;
            var actor = Cards.FromId("TOY_806e");
            for (int i = 0; i < 10; i++)
            {
                var pick = legends.Length == 1 ? legends[0] : legends[g.Random.Next(legends.Length)];
                if (legends.Length > 1) g.OnRandomHappened(true);
                var entity = Entity.FromCard(c, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, entity);
                Generic.ShuffleIntoDeck(c, s, entity, revealGenerated: true);
            }
        }

        // ---------------------------------------------------------------- TOY_812 Pipsi Painthoof

        // "Deathrattle: Summon a random Divine Shield, Rush, and Taunt minion from your deck." For each keyword in
        // that order, one uniformly random still-unpicked deck minion printed with the keyword is chosen; the picks
        // are removed from the deck and summoned onto the controller's board while there is room.
        private static void PipsiPainthoof(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var deckMinions = c.DeckZone.OfType<Minion>().Where(m => !m.IsDead).ToArray();
            var chosen = new List<Minion>();
            foreach (var keyword in new[] { GameTag.DIVINE_SHIELD, GameTag.RUSH, GameTag.TAUNT })
            {
                var matching = deckMinions.Where(m => !chosen.Contains(m) && m.Card[keyword] == 1).ToArray();
                if (matching.Length == 0) continue;
                var pick = matching.Length == 1 ? matching[0] : matching[g.Random.Next(matching.Length)];
                if (matching.Length > 1) g.OnRandomHappened(true);
                chosen.Add(pick);
            }
            foreach (var minion in chosen)
            {
                if (c.BoardZone.IsFull) break;
                if (minion.Zone != c.DeckZone || minion.IsDead) continue;
                c.DeckZone.Remove(minion);
                Generic.SummonBlock(g, minion, -1, s);
            }
        }

        // ---------------------------------------------------------------- TOY_882 Trinket Artist

        // "Battlecry: Draw a Divine Shield minion and an Aura." Two DrawWhere passes: a minion printed with Divine
        // Shield, then an Aura spell (the exported timed-Aura identity tag 3429). Each pass leaves non-matching cards
        // in the deck and draws the first match in deck order.
        private static void TrinketArtist(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            ctx.DrawWhere(p => p is Minion m && m.Card[GameTag.DIVINE_SHIELD] == 1);
            ctx.DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[(GameTag)3429] == 1);
        }

        // ---------------------------------------------------------------- ROUND 6 WAVE B HELPERS

        // ---------------------------------------------------------------- MIS_902 Part Scrapper

        // "Lose up to 5 Armor. Your next Mech costs that much less." Loses min(5, current Armor) directly (an Armor
        // loss is not an Armor gain) and installs a one-use next-card discount rule limited to Mech minions.
        private static void PartScrapper(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int lost = Math.Min(5, Math.Max(0, c.Hero.Armor));
            if (lost <= 0) return;
            c.Hero.Armor -= lost;
            CostRules.AddNextCardRule(c, cardType: CardType.MINION, race: Race.MECHANICAL, reduction: lost);
        }

        // ---------------------------------------------------------------- TOY_376 Watercolor Artist

        // "Battlecry: Draw a Frost spell. At the start of your turns, reduce its Cost by (1)." Draws the first Frost
        // spell (school 3) in deck order and attaches the official TOY_376e1 'Drying' clock actor to it. On each of
        // the holder's turn starts while the spell is still in hand, the actor adds one TOY_376e 'Washed Out' -1 Cost.
        private static void WatercolorArtist(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 3);
            if (drawn != null && drawn.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_376e1"), (IPlayable)s, drawn);
        }

        private static void WatercolorTick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment actor) || !(actor.Target is IPlayable spell) || spell.Zone != c.HandZone) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_376e"), (IPlayable)s, spell);
        }

        // ---------------------------------------------------------------- TOY_388 Chalk Artist

        // "Battlecry: Draw a minion. Transform it into a random Legendary one (keeping its original stats and Cost)."
        // The drawn minion's current Attack/Health/Cost are captured; its definition is replaced in place by a random
        // class-or-neutral Legendary minion (shared ChangeEntityBlock), then the original stats and a SET Cost
        // modifier are re-applied so the transformed card keeps them.
        private static void ChalkArtist(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            if (!(ctx.DrawWhere(p => p is Minion) is Minion drawn) || drawn.Zone != c.HandZone || drawn.Controller != c) return;
            int attack = drawn.AttackDamage, health = drawn.BaseHealth, cost = drawn.Cost;
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
            var legends = pool.WithoutSource(pool.ClassAndNeutral(c.HeroClass), s)
                .Where(card => card.Type == CardType.MINION && card.Rarity == Rarity.LEGENDARY).ToArray();
            if (legends.Length == 0) return;
            var pick = legends.Length == 1 ? legends[0] : legends[g.Random.Next(legends.Length)];
            if (legends.Length > 1) g.OnRandomHappened(true);
            var result = Generic.ChangeEntityBlock(c, drawn, pick, true);
            if (!(result is Minion m) || m.Zone != c.HandZone) return;
            m.AttackDamage = attack;
            m.BaseHealth = health;
            CostRules.AddModifier((Playable)m, EffectOperator.SET, cost);
        }

        // ---------------------------------------------------------------- TOY_884 Crane Game

        // "Summon copies of two Demons in your deck." Up to two distinct Demon cards in the deck are picked uniformly
        // at random; a copy of each is summoned for the caster while there is board room. The originals stay in deck.
        private static void CraneGame(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var remaining = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DEMON) && !m.IsDead).ToList();
            if (remaining.Count == 0) return;
            int picks = Math.Min(2, remaining.Count);
            for (int i = 0; i < picks && remaining.Count > 0 && !c.BoardZone.IsFull; i++)
            {
                var pick = remaining.Count == 1 ? remaining[0] : remaining[g.Random.Next(remaining.Count)];
                if (remaining.Count > 1) g.OnRandomHappened(true);
                remaining.Remove(pick);
                if (pick.Zone != c.DeckZone) continue;
                Generic.Copy(c, s, pick, Zone.PLAY);
            }
        }

        // ---------------------------------------------------------------- MIS_305 Delayed Product

        // Discover offers: class-and-neutral minions that cost (8) or more, up to three distinct cards.
        private static Card[] DelayedProductOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.Cost >= 8).ToArray());

        // The chosen minion enters the board without a Battlecry and is put to sleep for 2 turns with the official
        // 'Delayed' clock actor (DormantRules timed sleeper, same path as Red Card / Warden Maiev).
        private static void DelayedProductFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            stack.Playables.Clear();
            if (!(chosen is Minion minion)) return;
            if (minion.Zone == c.SetasideZone) c.SetasideZone.Remove(minion);
            else if (minion.Zone != null && minion.Zone != c.BoardZone) minion.Zone.Remove(minion);
            if (c.BoardZone.IsFull) return;
            Generic.SummonBlock(g, minion, -1, s);
            if (minion.Zone == c.BoardZone)
                DormantRules.Make(minion, 2, Cards.FromAssetId(114211)?.Id, s);
        }

        // ---------------------------------------------------------------- TOY_823 Rainbow Seamstress

        // "Battlecry: If your deck started with a Blood, Frost, or Unholy card, gain Lifesteal, Reborn, or Rush
        // respectively." Reads the original deck list (DeckCards) for rune-cost tags COST_BLOOD/COST_FROST/COST_UNHOLY
        // and grants each matching keyword to the Seamstress.
        private static void RainbowSeamstress(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone) return;
            bool blood = false, frost = false, unholy = false;
            foreach (var card in c.DeckCards)
            {
                if (card[GameTag.COST_BLOOD] > 0) blood = true;
                if (card[GameTag.COST_FROST] > 0) frost = true;
                if (card[GameTag.COST_UNHOLY] > 0) unholy = true;
            }
            if (blood) me.HasLifeSteal = true;
            if (frost)
            {
                me[GameTag.REBORN] = 1;
                me[GameTag.HAS_BEEN_REBORN] = 0;
            }
            if (unholy) me.IsRush = true;
        }

        // ---------------------------------------------------------------- ROUND 8 WAVE A HELPERS

        // ---------------------------------------------------------------- TOY_809 Cardboard Golem

        // "Battlecry: Increase the duration of Auras in your hand, deck, and battlefield by 1." Every Aura spell
        // (exported timed-Aura identity tag 3429) owned by the controller in hand, deck, or an active battlefield Aura
        // slot gets one extra tick through the shared AuraSpellRules.Extend path (hand/deck store a Bonus that
        // Install adds to the printed duration; active Auras gain one remaining tick).
        private static void CardboardGolem(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var spell in c.HandZone.OfType<Spell>().Concat(c.DeckZone.OfType<Spell>())
                .Where(p => p.Card[(GameTag)3429] == 1).ToArray())
                AuraSpellRules.Extend(spell, 1);
            foreach (var aura in c.SecretZone.Auras.OfType<Spell>()
                .Where(p => p.Card[(GameTag)3429] == 1 && AuraSpellRules.IsActive(p)).ToArray())
                AuraSpellRules.Extend(aura, 1);
        }

        // ---------------------------------------------------------------- TOY_878 Cosplay Contestant

        // "After your opponent plays a minion, transform into a 3/4 copy of it." Enemy AFTER_PLAY_MINION trigger: the
        // Contestant's definition is replaced in place by the played minion's card (shared ChangeEntityBlock, which
        // also retires the old trigger) and receives the official TOY_878e 'Cool Costume' 3/4 stat actor.
        private static void CosplayContestant(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (!(t is Minion played) || played.Controller == c || played.Zone != played.Controller.BoardZone) return;
            var result = Generic.ChangeEntityBlock(c, me, played.Card, true);
            if (result is Minion copy && copy.Zone == c.BoardZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_878e"), (IPlayable)s, copy);
        }

        // ---------------------------------------------------------------- TOY_374 Spot the Difference

        // Up to seven Discover-and-summon rounds (the board cap allows at most seven 3-Cost minions). Each round offers
        // up to three distinct class-or-neutral 3-Cost minions; the chosen one is summoned for the caster. Once the
        // deck still holds a minion after a summon, or the board is full, the spell stops repeating.
        private static ISimpleTask[] SpotTheDifferenceSteps()
        {
            var steps = new List<ISimpleTask>(14);
            for (int i = 0; i < 7; i++)
            {
                steps.Add(new DiscoverThenContinueTask(SpotTheDifferenceOffers, MarkDiscover));
                steps.Add(new CustomTask(SpotTheDifferenceFinish));
            }
            return steps.ToArray();
        }

        private static Card[] SpotTheDifferenceOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            if (s[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0) return Array.Empty<Card>();
            return SampleOffers(g, ClassPool(g, c, s)
                .Where(card => card.Type == CardType.MINION && card.Cost == 3).ToArray());
        }

        private static void SpotTheDifferenceFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            stack.Playables.Clear();
            if (!(chosen is Minion minion)) return;
            if (minion.Zone == c.SetasideZone) c.SetasideZone.Remove(minion);
            else if (minion.Zone != null && minion.Zone != c.BoardZone) minion.Zone.Remove(minion);
            if (c.BoardZone.IsFull)
            {
                s[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                return;
            }
            Generic.SummonBlock(g, minion, -1, s);
            if (c.DeckZone.OfType<Minion>().Any(m => !m.IsDead) || c.BoardZone.IsFull)
                s[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
        }

        // ---------------------------------------------------------------- TOY_647 Magtheridon, Unreleased

        // While-Dormant listener: at the end of the controller's turn, if the attached Magtheridon is still asleep,
        // deal 3 damage to all enemies (enemy hero and enemy minions) through the standard DamageTask.
        private static void MagtheridonListener(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment helper) || !(helper.Target is Minion parent) || parent.Controller != c
                || g.CurrentPlayer != c || parent.Zone != c.BoardZone || !parent.IsDormant || parent.IsSilenced // untouchable-ok: checks the attached parent's own Dormant state for the while-Dormant Magtheridon listener
                || parent.AppliedEnchantments == null || !parent.AppliedEnchantments.Contains(helper)
                || helper[GameTag.ATTACHED] != parent.Id) return;
            new DamageTask(3, EntityType.ENEMIES).Process(g, c, parent, null, stack);
        }

        // ---------------------------------------------------------------- TOY_383 Raza the Resealed

        // "Battlecry: Shuffle copies of 5 random friendly minions that died this game into your deck. They cost (0)."
        // Reads the recorded friendly death history; when more than five died, five death records are chosen at
        // random. Each copy is a fresh entity of the dead minion's printed card with the official TOY_383e2
        // 'Resealed' SET-0 Cost actor and is shuffled into the controller's deck.
        private static void RazaTheResealed(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id).ToArray();
            if (deaths.Length == 0) return;
            var picks = deaths.Length <= 5 ? deaths : deaths.ChooseNElements(5, g.Random).ToArray();
            if (deaths.Length > 5) g.OnRandomHappened(true);
            var actor = Cards.FromId("TOY_383e2");
            foreach (var death in picks)
            {
                if (c.DeckZone.IsFull) break;
                var def = death.Definition.ReadDefinition();
                if (def == null || def.Type != CardType.MINION) continue;
                var copy = Entity.FromCard(c, def, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, copy);
                Generic.ShuffleIntoDeck(c, s, copy, revealGenerated: true);
            }
        }

        // ---------------------------------------------------------------- TOY_851 Bottomless Toy Chest

        // The Discover copies the chosen card from the deck into hand (original stays in deck). If the controller has
        // Spell Damage at resolution, the delivered copy is copied once more into hand, yielding two copies.
        private static void BottomlessToyChestFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null || c.CurrentSpellPower <= 0 || c.HandZone.IsFull) return;
            Generic.Copy(c, s, chosen, Zone.HAND);
        }

        // ---------------------------------------------------------------- TOY_652 Window Shopper

        private static Power WindowShopperPower(string recipeKey) => new Power
        {
            PowerTask = StateTaskList.Suspendable(recipeKey,
                new DiscoverThenContinueTask(WindowShopperOffers, MarkDiscover),
                new CustomTask(WindowShopperFinish))
        };

        // Discover offers: class-or-neutral Demon minions, up to three distinct cards.
        private static Card[] WindowShopperOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s)
                .Where(card => card.Type == CardType.MINION && card.IsRace(Race.DEMON)).ToArray());

        // The chosen Demon enters hand; its Attack, Health and Cost are then set to the Window Shopper's current
        // values (persistent SET Cost modifier). The Mini token (TOY_652t) runs the same effect with its own stats.
        private static void WindowShopperFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            stack.Playables.Clear();
            if (!(chosen is Minion offer) || chosen.Zone != c.SetasideZone) return;
            c.SetasideZone.Remove(offer);
            if (c.HandZone.IsFull || !(s is Minion shopper)) return;
            Generic.AddHandPhase(c, offer);
            if (offer.Zone != c.HandZone) return;
            offer.AttackDamage = shopper.AttackDamage;
            offer.BaseHealth = shopper.Health;
            CostRules.AddModifier((Playable)offer, EffectOperator.SET, shopper.Cost);
        }

        // ---------------------------------------------------------------- ROUND 8 WAVE B HELPERS

        // ---------------------------------------------------------------- TOY_801 Chia Drake

        // Choose One branch "Cultivate": draw a spell (first spell in deck order through the shared DrawWhere path).
        private static void Cultivate(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new EffectContext(g, c.Id, s.Id, stack: stack).DrawWhere(p => p.Card.Type == CardType.SPELL);
        }

        // Choose One branch "Seedling Growth": give the source minion Spell Damage +1 through the official
        // TOY_801e 'Ch-Ch-Ch-Chia' actor.
        private static void SeedlingGrowth(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is Minion me && me.Zone == c.BoardZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_801e"), (IPlayable)s, me);
        }

        // ---------------------------------------------------------------- TOY_527 Cursed Campaign

        // "Give a friendly minion 'Deathrattle: Summon two copies of this minion that are Dormant for 2 turns.'"
        // Attaches the official Final Session enchantment actor, whose DeathrattleTask is handled below.
        private static void CursedCampaign(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.Controller != c || victim.Zone != c.BoardZone || victim.IsDead || victim.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_527e"), (IPlayable)s, victim);
        }

        // The Final Session Deathrattle runs with source = the dying minion. Two copies are summoned through the
        // shared SummonCopyTask (which copies the dead minion's state), then each is put to sleep for 2 turns with
        // the official Awakened Evil 'Dormant' actor (DormantRules timed sleeper). Stops early if the board fills.
        private static void CursedCampaignDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion original) || c.BoardZone.IsFull) return;
            var inner = new TaskStack { Playables = new List<IPlayable>() };
            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
            {
                inner.Playables.Clear();
                new SummonCopyTask(EntityType.SOURCE, addToStack: true).Process(g, c, s, t, inner);
                foreach (var copy in inner.Playables.OfType<Minion>().ToArray())
                {
                    if (copy.Zone == c.BoardZone && !copy.IsDormant) // untouchable-ok: checks this freshly summoned copy's own Dormant state before sleeping it
                        DormantRules.Make(copy, 2, "TOY_527e1", s);
                }
            }
        }

        // ---------------------------------------------------------------- MIS_701 Wave of Nostalgia

        private static readonly OfflinePoolFilter PastLegendaryMinions = new OfflinePoolFilter(
            scope: PoolScope.Past, type: CardType.MINION, rarity: Rarity.LEGENDARY);

        // "Transform ALL minions into random Legendary ones from the past." Every living minion on both boards is
        // replaced in place (shared ChangeEntityBlock, preserving controller and slot) by an independent uniform pick
        // from the offline manifest's Past Legendary-minion pool.
        private static void WaveOfNostalgia(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var candidates = OfflineCardPools.Candidates(g, c.HeroClass, PastLegendaryMinions, s.Card.AssetId,
                PoolDestination.Transform, controller: c);
            if (candidates.Count == 0) return;
            var minions = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll()).ToArray();
            foreach (var minion in minions)
            {
                if (minion.IsDead || minion.ToBeDestroyed || CoopRules.LockedOnBoard(g, minion))
                    continue;
                var pick = candidates.Count == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Count)];
                if (candidates.Count > 1) g.OnRandomHappened(true);
                Generic.ChangeEntityBlock(minion.Controller, minion, pick, true);
            }
        }

        // ---------------------------------------------------------------- TOY_703 Colifero the Artist

        // "Battlecry: Draw a minion. Transform all other friendly minions into copies of it." Draws the first minion
        // in deck order; every other friendly board minion is transformed in place into the drawn card (shared
        // ChangeEntityBlock) and receives the drawn minion's current Attack and Health. Colifero itself is excluded.
        private static void Colifero(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion colifero) || colifero.Zone != c.BoardZone) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            if (!(ctx.DrawWhere(p => p is Minion) is Minion drawn) || drawn.Zone != c.HandZone) return;
            foreach (var other in c.BoardZone.GetAll()
                .Where(m => m.Id != colifero.Id && !m.IsDead && !m.ToBeDestroyed).ToArray())
            {
                var result = Generic.ChangeEntityBlock(other.Controller, other, drawn.Card, true);
                if (result is Minion copy && copy.Zone == c.BoardZone)
                {
                    copy.AttackDamage = drawn.AttackDamage;
                    copy.BaseHealth = drawn.BaseHealth;
                    copy.Health = drawn.BaseHealth;
                }
            }
        }

        // ---------------------------------------------------------------- MIS_105 Bargain Bin

        // Secret AFTER_PLAY_CARD trigger. Only a card just played by the opponent with type Minion, Spell or Weapon
        // qualifies: one card of each of the other two types is drawn from the secret owner's deck in the fixed order
        // Minion, Spell, Weapon (skipping the played type). The Secret is revealed and moved to the graveyard.
        private static void BargainBin(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Spell secret) || secret.Zone != c.SecretZone) return;
            if (!(t is IPlayable played) || played.Controller == c) return;
            var type = played.Card.Type;
            if (type != CardType.MINION && type != CardType.SPELL && type != CardType.WEAPON) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            foreach (var other in new[] { CardType.MINION, CardType.SPELL, CardType.WEAPON }.Where(x => x != type))
                ctx.DrawWhere(p => p.Card.Type == other);
            new SetGameTagTask(GameTag.REVEALED, 1, EntityType.SOURCE).Process(g, c, s, t, stack);
            new MoveToGraveYard(EntityType.SOURCE).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- ROUND 10 WAVE A HELPERS

        // ---------------------------------------------------------------- Wind-Up (TOY_509 / TOY_802 / TOY_880)

        private static readonly string[] WindUpCardIds =
        {
            "TOY_509", "TOY_802", "TOY_880"
        };

        // Trade hook: a traded Wind-Up card is now in its owner's deck. Its printed upgrade counter
        // (TAG_SCRIPT_DATA_NUM_1, base 1 = "@") grows by one per Trade; the Battlecry reads it on play.
        internal static void OnCardTraded(IPlayable card)
        {
            if (card == null || !WindUpCardIds.Any(id => card.Card.IsSameCardAs(Cards.FromId(id)))) return;
            int value = Math.Max(1, card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            card[GameTag.TAG_SCRIPT_DATA_NUM_1] = Math.Min(9, value + 1);
        }

        private static int WindUpAmount(IEntity source) => Math.Max(1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]);

        // "Battlecry: Deal @ damage to all enemy minions."
        private static void WindUpMusician(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new DamageTask(WindUpAmount(s), EntityType.OP_MINIONS).Process(g, c, s, t, stack);
        }

        // "Battlecry: Refresh @ Mana Crystals." Refreshing restores spent crystals only (UsedMana reduced, floor 0).
        private static void WindUpSapling(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            c.UsedMana = Math.Max(0, c.UsedMana - WindUpAmount(s));
        }

        // "Battlecry: Summon @ copies of this minion." One copy per point of @ while board space remains.
        private static void WindUpEnforcer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone) return;
            int copies = WindUpAmount(s);
            for (int i = 0; i < copies && !c.BoardZone.IsFull; i++)
                new SummonCopyTask(EntityType.SOURCE).Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- TOY_531 Li'Na, Shop Manager

        // "Whenever you cast a spell, fill your board with random minions of that Cost." The spell's current Cost is
        // read at cast; each empty friendly board slot gets an independent uniform class-or-neutral minion of that
        // Cost, summoned without triggering Battlecries, until the board is full.
        private static void ShopManager(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (!(t is Spell spell)) return;
            int cost = spell.Cost;
            var candidates = ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.Cost == cost).ToArray();
            if (candidates.Length == 0) return;
            while (!c.BoardZone.IsFull)
            {
                var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                if (candidates.Length > 1) g.OnRandomHappened(true);
                var minion = (Minion)Entity.FromCard(c, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.SummonBlock(g, minion, -1, s);
            }
        }

        // ---------------------------------------------------------------- TOY_800 Sparkling Phial

        // "Deal $2 damage. Your next card this turn costs that much less." The spell-damage-scaled hit is resolved
        // through Generic.DamageCharFunc (the same helper Molten Blast uses); armor removed from a hero target is
        // added back to the resolved damage, while a hit fully absorbed by Divine Shield resolves to 0. The resolved
        // amount becomes a one-use next-card discount expiring at the end of this turn.
        private static void SparklingPhial(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is ICharacter target)) return;
            int armorBefore = target is Hero heroTarget ? heroTarget.Armor : 0;
            int dealt = Generic.DamageCharFunc((IPlayable)s, target, 2, true);
            if (target is Hero heroAfter) dealt += Math.Max(0, armorBefore - heroAfter.Armor);
            if (dealt > 0)
                CostRules.AddNextCardRule(c, reduction: dealt, expiryTurn: g.Turn);
        }

        // ---------------------------------------------------------------- TOY_830 Dr. Stitchensew

        // Three sequential Discovers: a 5-Cost, a 3-Cost and a 1-Cost minion. Each chosen offer's definition is
        // stored on Dr. Stitchensew (TAG_SCRIPT_DATA_NUM_1/2/3); the stitched cards themselves are not added to hand.
        private static ISimpleTask[] DoctorStitchensewSteps() => new ISimpleTask[]
        {
            new DiscoverThenContinueTask(FiveCostMinionOffers, MarkDiscover), new CustomTask(StitchFive),
            new DiscoverThenContinueTask(ThreeCostMinionOffers, MarkDiscover), new CustomTask(StitchThree),
            new DiscoverThenContinueTask(OneCostMinionOffers, MarkDiscover), new CustomTask(StitchOne)
        };

        private static Card[] FiveCostMinionOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.Cost == 5).ToArray());

        private static Card[] ThreeCostMinionOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.Cost == 3).ToArray());

        private static Card[] OneCostMinionOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.Cost == 1).ToArray());

        private static void StitchFive(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) =>
            StoreStitched(g, c, s, stack, GameTag.TAG_SCRIPT_DATA_NUM_1);

        private static void StitchThree(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) =>
            StoreStitched(g, c, s, stack, GameTag.TAG_SCRIPT_DATA_NUM_2);

        private static void StitchOne(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) =>
            StoreStitched(g, c, s, stack, GameTag.TAG_SCRIPT_DATA_NUM_3);

        private static void StoreStitched(Game g, Controller c, IEntity s, TaskStack stack, GameTag slot)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            stack.Playables.Clear();
            if (chosen.Zone == c.SetasideZone) c.SetasideZone.Remove(chosen);
            if (s is Minion stitcher) stitcher[slot] = chosen.Card.AssetId;
        }

        // Deathrattle: summon a fresh copy of the stored 5-Cost minion (the first stitch) when there is board room.
        private static void DrStitchensewDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || c.BoardZone.IsFull) return;
            int asset = me[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (asset <= 0) return;
            var card = Cards.FromAssetId(asset);
            if (card == null) return;
            var minion = (Minion)Entity.FromCard(c, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.SummonBlock(g, minion, -1, s);
        }

        // ---------------------------------------------------------------- TOY_820 Forgotten Animatronic

        // "At the end of your turn, destroy a minion with less Attack than this." One uniformly random living visible
        // minion (either side, excluding the Animatronic itself — its own Attack is not less than itself) whose current
        // Attack is strictly below the Animatronic's is destroyed. Nothing happens if no minion qualifies.
        private static void ForgottenAnimatronic(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            int attack = me.AttackDamage;
            var candidates = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll())
                .Where(m => m.Id != me.Id && !m.IsDead && !m.ToBeDestroyed && !m.Untouchable && m.AttackDamage < attack)
                .ToArray();
            if (candidates.Length == 0) return;
            var victim = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            new DestroyTask(EntityType.TARGET).Process(g, c, s, victim, stack);
        }

        // ---------------------------------------------------------------- ROUND 10 WAVE B HELPERS

        // ---------------------------------------------------------------- TOY_807 Owlonius

        // True while the controller has a living, unsilenced Owlonius on the board. SpellDamageRules.Bonus doubles
        // the Spell Damage bonus of that controller's spells while this is true.
        private static bool OwloniusActive(Controller c) =>
            c.BoardZone.Interactable.Any(m => m.Card.Id == "TOY_807" && !m.IsSilenced && !m.IsDead);

        // ---------------------------------------------------------------- TOY_512 The Crystal Cove

        // Activation attaches the official TOY_512e1 'Treasures Below' tracker actor to the controller. The actor
        // listens for the next friendly minion summon and expires at the end of the turn.
        private static void CrystalCoveActivate(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_512e1"), (IPlayable)s, c);
        }

        private static void CrystalCoveNextSummon(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment helper) || !ReferenceEquals(helper.Target, c) || helper[GameTag.TAG_SCRIPT_DATA_NUM_3] != 0) return;
            if (!(t is Minion summoned) || summoned.Controller != c || summoned.Zone != c.BoardZone || summoned.IsDead || summoned.ToBeDestroyed) return;
            helper[GameTag.TAG_SCRIPT_DATA_NUM_3] = 1;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_512e"), (IPlayable)helper, summoned);
            helper.Remove();
        }

        private static void CrystalCoveExpire(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment helper) || !ReferenceEquals(helper.Target, c) || g.CurrentPlayer != c
                || helper[GameTag.TAG_SCRIPT_DATA_NUM_3] != 0) return;
            helper[GameTag.TAG_SCRIPT_DATA_NUM_3] = 1;
            helper.Remove();
        }

        // ---------------------------------------------------------------- TOY_866 Corridor Sleeper

        // While-Dormant listener attached through the official TOY_866e 'Creeping the Corridors' actor. Each minion
        // death (either side) increments the actor's private count; on the seventh death the parent awakens.
        private static void CorridorSleeperListener(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment helper) || !(helper.Target is Minion parent) || parent.Controller != c
                || parent.Zone != c.BoardZone || !parent.IsDormant || parent.IsSilenced // untouchable-ok: bound actor validation checks the specific dormant parent in play.
                || parent.AppliedEnchantments == null || !parent.AppliedEnchantments.Contains(helper)) return;
            int count = helper[GameTag.TAG_SCRIPT_DATA_NUM_3] + 1;
            helper[GameTag.TAG_SCRIPT_DATA_NUM_3] = count;
            if (count >= 7) DormantRules.Awaken(parent);
        }

        // ---------------------------------------------------------------- TOY_960 Joymancer Jepetto

        // "Battlecry: Get copies of every 1-Attack or 1-Health minion you've played this game." Reads the recorded
        // play history of the controller, keeps played minion cards with printed 1 Attack or 1 Health, one copy per
        // distinct card identity, and adds a fresh copy of each to hand through the shared AddHandPhase path.
        private static void JoymancerJepetto(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var played = g.HistoryFacts.Query.Plays()
                .Where(p => p.ControllerId == c.Id && p.CardType == CardType.MINION && p.DefinitionKnown)
                .Select(p => p.Definition.ReadDefinition())
                .Where(card => card != null && card.Type == CardType.MINION && (card.ATK == 1 || card.Health == 1))
                .GroupBy(card => card.Identity).Select(group => group.First()).ToArray();
            foreach (var card in played)
            {
                if (c.HandZone.IsFull) break;
                var copy = Entity.FromCard(c, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddHandPhase(c, copy);
            }
        }

        // ---------------------------------------------------------------- TOY_372 Yogg in the Box

        // "Cast 5 random spells. If your deck has no minions, the spells cast cost (5) or more." Deck composition is
        // checked once when the Battlecry resolves; each of the five casts uses the shared CastRandomSpellTask (which
        // picks implemented spells from the match pool and resolves random targets/choices).
        private static void YoggInTheBox(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            bool highOnly = !c.DeckZone.OfType<Minion>().Any(m => !m.IsDead);
            Func<Card, bool> condition = highOnly ? (Func<Card, bool>)(card => card.Cost >= 5) : null;
            for (int i = 0; i < 5 && g.State == State.RUNNING; i++)
                new CastRandomSpellTask(condition).Process(g, c, s, null, stack);
        }

        // ---------------------------------------------------------------- ROUND 12 WAVE A HELPERS

        // ---------------------------------------------------------------- MIS_303 Darkmoon Magician

        // "After you cast a spell, cast a random spell that costs (1) more." Friendly AFTER_CAST trigger: the spell's
        // Cost + 1 is the exact Cost filter for the shared CastRandomSpellTask. A re-entrancy tag on the Magician
        // prevents the random spell's own cast event from triggering another random cast.
        private static void DarkmoonMagicianCast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (me[GameTag.TAG_SCRIPT_DATA_NUM_3] != 0) return;
            if (!(t is Spell spell)) return;
            int cost = spell.Cost + 1;
            me[GameTag.TAG_SCRIPT_DATA_NUM_3] = 1;
            try { new CastRandomSpellTask(card => card.Cost == cost).Process(g, c, s, null, stack); }
            finally { me[GameTag.TAG_SCRIPT_DATA_NUM_3] = 0; }
        }

        // ---------------------------------------------------------------- MIS_714 Funhouse Mirror

        // "Summon a copy of an enemy minion. It attacks the original." A copy of the targeted enemy minion is summoned
        // for the caster (shared Generic.Copy from board to board); the summoned copy is then forced to attack the
        // original through the shared AttackTask, which resolves a normal combat exchange.
        private static void FunhouseMirror(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion original) || original.Controller == c || original.Zone != original.Controller.BoardZone
                || original.IsDead || original.ToBeDestroyed) return;
            if (c.BoardZone.IsFull) return;
            var copy = Generic.Copy(c, s, original, Zone.PLAY) as Minion;
            if (copy == null || copy.Zone != c.BoardZone || copy.IsDead || copy.ToBeDestroyed) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, copy, original, stack);
        }

        // ---------------------------------------------------------------- TOY_529 Wheel of DEATH!!!

        // "Destroy your deck. In 5 turns, destroy the enemy hero." Every card left in the caster's deck is removed and
        // put into the graveyard, then the official TOY_529e1 'Wheel of Death Counter' actor is attached to the enemy
        // hero. Its printed count starts at 5 and is decremented at the start of that enemy hero's controller's turns.
        private static void WheelOfDeath(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var card in c.DeckZone.ToArray())
                c.GraveyardZone.Add(c.DeckZone.Remove(card));
            var doomedHero = c.Opponent.Hero;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_529e1"), (IPlayable)s, doomedHero);
            var helper = doomedHero.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "TOY_529e1");
            if (helper != null) helper[GameTag.TAG_SCRIPT_DATA_NUM_1] = Cards.FromId("TOY_529e1")[GameTag.TAG_SCRIPT_DATA_NUM_1];
        }

        // Countdown tick: at the start of the doomed hero's controller's turn, reduce the counter; on reaching zero the
        // enemy hero is marked destroyed and the regular death/hero-check pipeline settles the winner.
        private static void WheelOfDeathTick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment helper) || !(helper.Target is Hero doomed)) return;
            if (doomed.Game != g || doomed.Controller != g.CurrentPlayer) return;
            int remaining = Math.Max(0, helper[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1);
            helper[GameTag.TAG_SCRIPT_DATA_NUM_1] = remaining;
            if (remaining > 0) return;
            helper.Remove();
            doomed.ToBeDestroyed = true;
            g.DeathProcessingAndAuraUpdate();
            g.CheckDeadHeroes();
        }

        // ---------------------------------------------------------------- ROUND 12 WAVE B HELPERS

        // ---------------------------------------------------------------- TOY_385 Timewinder Zarimi

        // "Battlecry: Once per game, if you've played 8 other Dragons, take an extra turn." Counts recorded plays of
        // Dragon minions other than Timewinder Zarimi itself (TOY_385). If at least 8 were played and this controller
        // has not yet used the once-per-game extra turn, mark the controller and run ExtraTurnEffectTask.
        private static void TimewinderZarimi(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c[GameTag.TAG_SCRIPT_DATA_NUM_4] != 0) return;
            int dragons = g.HistoryFacts.Query.Plays()
                .Where(p => p.ControllerId == c.Id && p.CardType == CardType.MINION && p.DefinitionKnown)
                .Select(p => p.Definition.ReadDefinition())
                .Count(card => card != null && card.Type == CardType.MINION && card.IsRace(Race.DRAGON) && card.Id != "TOY_385");
            if (dragons < 8) return;
            c[GameTag.TAG_SCRIPT_DATA_NUM_4] = 1;
            new ExtraTurnEffectTask().Process(g, c, s, t, stack);
        }

        // ---------------------------------------------------------------- TOY_645 Lesser Opal Spellstone

        // Draw spellstone stages: base/upgraded draw 1/2 cards and listen to the controller's hero attacks while held
        // in hand; 3 hero attacks transform the card into the next stage (TOY_645t then TOY_645t1). The Greater stage
        // only draws 3. A private counter (TAG_SCRIPT_DATA_NUM_2) tracks attacks and resets on hand entry/upgrade.
        private static Power OpalSpellstonePower(int draw, bool upgrade)
        {
            var power = new Power
            {
                HandEntryTask = new CustomTask((g, c, s, t, stack) => s[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0),
                PowerTask = new DrawTask(draw)
            };
            if (upgrade)
                power.Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask(OpalUpgrade)
                };
            return power;
        }

        private static void OpalUpgrade(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Spell stone) || stone.Zone != c.HandZone) return;
            if (!(t is Hero hero) || hero.Controller != c || hero.AttackDamage <= 0) return;
            int count = stone[GameTag.TAG_SCRIPT_DATA_NUM_2] + 1;
            if (count < 3)
            {
                stone[GameTag.TAG_SCRIPT_DATA_NUM_2] = count;
                return;
            }
            string next = stone.Card.Id == "TOY_645" ? "TOY_645t" : "TOY_645t1";
            var result = Generic.ChangeEntityBlock(c, stone, Cards.FromId(next), false);
            if (result is Spell upgraded && upgraded.Zone == c.HandZone)
                upgraded[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
        }

        // ---------------------------------------------------------------- TOY_825 Lesser Spinel Spellstone

        // Spellstone stages: base/upgraded/greater give Undead in hand +1/+1, +2/+2, +3/+3 through the official
        // TOY_825e/e2/e3 actors. A private counter (TAG_SCRIPT_DATA_NUM_2) accumulates actual Corpses gained through
        // the WildEffectHooks.CorpsesGained hook (invoked by CorpseRules.Gain); reaching 5 transforms the in-hand card
        // into the next stage and carries any remainder.
        private static Power SpinelSpellstonePower(int stage) => new Power
        {
            HandEntryTask = new CustomTask((g, c, s, t, stack) => s[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0),
            PowerTask = new CustomTask((g, c, s, t, stack) => SpinelBuff(g, c, s, stage))
        };

        private static void SpinelBuff(Game g, Controller c, IEntity s, int stage)
        {
            string actorId = stage == 1 ? "TOY_825e" : stage == 2 ? "TOY_825e2" : "TOY_825e3";
            var actor = Cards.FromId(actorId);
            foreach (var minion in c.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.UNDEAD)).ToArray())
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, minion);
        }

        private static void OnCorpsesGained(Controller c, int amount)
        {
            if (amount <= 0 || c.HandZone == null) return;
            foreach (var stone in c.HandZone.OfType<Spell>()
                .Where(s => s.Card.Id == "TOY_825" || s.Card.Id == "TOY_825t").ToArray())
            {
                int count = stone[GameTag.TAG_SCRIPT_DATA_NUM_2] + amount;
                if (count < 5)
                {
                    stone[GameTag.TAG_SCRIPT_DATA_NUM_2] = count;
                    continue;
                }
                string next = stone.Card.Id == "TOY_825" ? "TOY_825t" : "TOY_825t2";
                var result = Generic.ChangeEntityBlock(c, stone, Cards.FromId(next), false);
                if (result is Spell upgraded && upgraded.Zone == c.HandZone)
                    upgraded[GameTag.TAG_SCRIPT_DATA_NUM_2] = count - 5;
            }
        }

        // ---------------------------------------------------------------- ROUND 14 HELPERS

        // A uniformly random enemy character: the enemy hero plus every living, visible (interactable) enemy minion.
        private static ICharacter PickRandomEnemy(Game g, Controller c)
        {
            var pool = new List<ICharacter> { c.Opponent.Hero };
            pool.AddRange(c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable));
            var pick = pool.Count == 1 ? pool[0] : pool[g.Random.Next(pool.Count)];
            if (pool.Count > 1) g.OnRandomHappened(true);
            return pick;
        }

        // Forced combat: a freshly summoned token/copy attacks a random enemy; when dieAfter is set, it is destroyed
        // afterwards if it survived the exchange. Shared by Shoplifter Goldbeard, Factory Assemblybot, Watercannon and
        // Wreck'em and Deck'em.
        private static void AttackRandomEnemyThenDie(Game g, Controller c, IEntity source, Minion token, TaskStack stack, bool dieAfter)
        {
            var target = PickRandomEnemy(g, c);
            if (target != null)
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, token, target, stack);
            if (dieAfter && token.Zone == c.BoardZone && !token.IsDead && !token.ToBeDestroyed)
                new DestroyTask(EntityType.TARGET).Process(g, c, source, token, stack);
        }

        // ---------------------------------------------------------------- TOY_943 Rumble Enthusiast

        // "After you play the left- or right-most card in your hand, deal 1 damage to a random enemy." The played
        // card's recorded play fact (HistoryFacts.Query.LatestPlay) carries its HandPosition and HandCount at play
        // time; position 0 or HandCount-1 means it was at an edge. Then 1 damage is dealt to a random enemy character.
        private static void RumbleEnthusiast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (!(t is IPlayable played) || played.Controller != c) return;
            var play = g.HistoryFacts.Query.LatestPlay(played.Id);
            if (play == null || play.HandPosition < 0) return;
            if (play.HandPosition != 0 && play.HandPosition != play.HandCount - 1) return;
            var target = PickRandomEnemy(g, c);
            if (target != null)
                new DamageTask(1, EntityType.TARGET).Process(g, c, s, target, stack);
        }

        // ---------------------------------------------------------------- TOY_511 Shoplifter Goldbeard

        // "After you summon a Pirate, summon a copy of it that attacks a random enemy, then dies." Friendly
        // AFTER_SUMMON trigger: only a Pirate summoned for Goldbeard's controller qualifies. The copy is created with
        // a private marker tag (TAG_SCRIPT_DATA_NUM_4) set in Copy's initialize callback before it enters the board,
        // so its own AFTER_SUMMON event is ignored and the effect never chains. The copy attacks a random enemy and
        // is then destroyed if it survived.
        private static void ShoplifterGoldbeard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (!(t is Minion summoned) || summoned.Controller != c || summoned.Zone != c.BoardZone
                || summoned.IsDead || summoned.ToBeDestroyed) return;
            if (!summoned.Card.IsRace(Race.PIRATE)) return;
            if (summoned[GameTag.TAG_SCRIPT_DATA_NUM_4] != 0) return;
            if (c.BoardZone.IsFull) return;
            var copy = Generic.Copy(c, s, summoned, Zone.PLAY,
                initialize: x => x[GameTag.TAG_SCRIPT_DATA_NUM_4] = 1) as Minion;
            if (copy == null || copy.Zone != c.BoardZone || copy.IsDead || copy.ToBeDestroyed) return;
            AttackRandomEnemyThenDie(g, c, s, copy, stack, true);
        }

        // ---------------------------------------------------------------- TOY_601 Factory Assemblybot

        // "At the end of your turn, summon a 6/7 Bot that attacks a random enemy." The official Copybot token
        // (TOY_601t2) is summoned and forced to attack a random enemy character; the Bot remains on the board after
        // the attack unless it dies in combat. The Mini token (TOY_601t) runs the identical end-of-turn listener.
        private static void FactoryAssemblybot(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (c.BoardZone.IsFull) return;
            var bot = (Minion)Entity.FromCard(c, Cards.FromId("TOY_601t2"), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.SummonBlock(g, bot, -1, s);
            if (bot.Zone != c.BoardZone || bot.IsDead || bot.ToBeDestroyed) return;
            AttackRandomEnemyThenDie(g, c, s, bot, stack, false);
        }

        // ---------------------------------------------------------------- TOY_522 Watercannon

        // "After your hero attacks, summon a 1/1 Pirate that attacks a random enemy." Weapon AFTER_ATTACK (hero)
        // trigger: the official Waterslider token (TOY_522t) is summoned and forced to attack a random enemy; the
        // Pirate stays on the board after attacking.
        private static void Watercannon(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Weapon weapon) || c.BoardZone.IsFull) return;
            var pirate = (Minion)Entity.FromCard(c, Cards.FromId("TOY_522t"), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.SummonBlock(g, pirate, -1, s);
            if (pirate.Zone != c.BoardZone || pirate.IsDead || pirate.ToBeDestroyed) return;
            AttackRandomEnemyThenDie(g, c, s, pirate, stack, false);
        }

        // ---------------------------------------------------------------- TOY_603 Wreck'em and Deck'em

        // "Choose a friendly Mech. Summon a copy of it that attacks a random enemy, then dies." The targeted friendly
        // Mech is copied onto the board for the caster; the copy attacks a random enemy character through AttackTask
        // and is then destroyed if it survived.
        private static void WreckEmAndDeckEm(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion mech) || mech.Controller != c || mech.Zone != c.BoardZone
                || !mech.Card.IsRace(Race.MECHANICAL) || mech.IsDead || mech.ToBeDestroyed) return;
            if (c.BoardZone.IsFull) return;
            var copy = Generic.Copy(c, s, mech, Zone.PLAY) as Minion;
            if (copy == null || copy.Zone != c.BoardZone || copy.IsDead || copy.ToBeDestroyed) return;
            AttackRandomEnemyThenDie(g, c, s, copy, stack, true);
        }

        // ---------------------------------------------------------------- ROUND 16 HELPERS

        // ---------------------------------------------------------------- TOY_640 Workshop Mishap

        // "Deal $5 damage to a minion. Excess damages both neighbors. Outcast: Gain Lifesteal." The spell-damage-scaled
        // hit is resolved through Generic.DamageCharFunc; excess = resolved hit beyond the target's Health before the
        // hit (zero against Divine Shield / non-lethal). Adjacent board minions (snapshot before the hit) each take
        // that excess. When Outcast was active at play time (OutcastRules.PlayedFromEdge), the spell gains Lifesteal
        // for this cast, so all resolved damage from it heals the caster.
        private static void WorkshopMishap(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.IsDead || victim.ToBeDestroyed) return;
            var spell = (Spell)s;
            if (OutcastRules.PlayedFromEdge((IPlayable)s)) spell.HasLifeSteal = true;
            // Only interactable minions can be damaged by the excess; untouchable/dormant minions are skipped.
            var order = victim.Controller.BoardZone.Interactable.OrderBy(m => m.ZonePosition).ToArray();
            var adjacent = new List<Minion>(2);
            int idx = Array.IndexOf(order, victim);
            if (idx >= 0)
            {
                if (idx > 0) adjacent.Add(order[idx - 1]);
                if (idx < order.Length - 1) adjacent.Add(order[idx + 1]);
            }
            int healthBefore = victim.Health;
            int dealt = Generic.DamageCharFunc((IPlayable)s, victim, 5, true);
            int excess = Math.Max(0, dealt - Math.Max(0, healthBefore));
            if (excess <= 0) return;
            foreach (var neighbor in adjacent)
            {
                if (neighbor.Zone?.Type == Zone.PLAY && !neighbor.IsDead && !neighbor.ToBeDestroyed)
                    new DamageTask(excess, EntityType.TARGET).Process(g, c, s, neighbor, stack);
            }
        }

        // ---------------------------------------------------------------- TOY_643 Blind Box

        private static Card[] BlindBoxDemonOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.IsRace(Race.DEMON)).ToArray());

        // Non-Outcast branch: two independent random class-or-neutral Demon minions are added to hand.
        private static void BlindBoxRandomDemons(Game g, Controller c, IEntity s)
        {
            var demons = ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.IsRace(Race.DEMON)).ToArray();
            if (demons.Length == 0) return;
            for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
            {
                var pick = demons.Length == 1 ? demons[0] : demons[g.Random.Next(demons.Length)];
                if (demons.Length > 1) g.OnRandomHappened(true);
                Generic.AddHandPhase(c, Entity.FromCard(c, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
            }
        }

        // Deliver one Discovered Demon offer from the set-aside zone into the caster's hand.
        private static void BlindBoxDeliver(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            stack.Playables.Clear();
            if (chosen.Zone == c.SetasideZone) c.SetasideZone.Remove(chosen);
            if (c.HandZone.IsFull) return;
            Generic.AddHandPhase(c, chosen);
        }

        // ---------------------------------------------------------------- TOY_312 Nostalgic Gnome

        // "After this minion deals exact lethal damage on your turn, draw a card." DEAL_DAMAGE fires with the dealer as
        // EventSource and the resolved damage as EventNumber; EventTarget is the damaged character, whose Health has
        // already been reduced. Exact lethal means the target's remaining Health before the hit equalled the damage, so
        // its Health is now exactly 0 (overkill leaves it negative, non-lethal positive). Only the Gnome's controller's
        // own turn qualifies.
        private static Trigger NostalgicGnomeTrigger() => new Trigger(TriggerType.DEAL_DAMAGE)
        {
            TriggerSource = TriggerSource.SELF,
            Condition = new SelfCondition(p =>
                p.Game.CurrentPlayer == p.Controller
                && p.Game.CurrentEventData is { EventSource: Minion dealer, EventNumber: int dealt } data
                && dealer.Id == p.Id && dealt > 0
                && data.EventTarget is Character victim && victim.Health == 0),
            SingleTask = new DrawTask(1)
        };

        // ---------------------------------------------------------------- ROUND 17 HELPERS

        // ---------------------------------------------------------------- MIS_025 The Replicator-inator

        // "After you play a minion with the same Attack as this, summon a copy of it." Friendly AFTER_PLAY_MINION
        // trigger on the Replicator-inator (or its Mini 1-Attack / Gigantic 8-Attack tokens). The played minion's current
        // Attack must equal this minion's current Attack; the played card itself and dead minions are ignored. A full
        // board prevents the summon. The summoned copy is placed through Generic.Copy and never fires AFTER_PLAY events.
        private static Trigger ReplicatorInatorTrigger() => new Trigger(TriggerType.AFTER_PLAY_MINION)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = new CustomTask(ReplicatorInator)
        };

        private static void ReplicatorInator(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsSilenced || me.IsDead || me.ToBeDestroyed) return;
            if (!(t is Minion played) || played.Controller != c || played.Zone != c.BoardZone || played.Id == me.Id) return;
            if (played.IsDead || played.ToBeDestroyed) return;
            if (played.AttackDamage != me.AttackDamage) return;
            if (c.BoardZone.IsFull) return;
            Generic.Copy(c, s, played, Zone.PLAY);
        }

        // ---------------------------------------------------------------- TOY_607 Inventor Boom

        // "Battlecry: Resurrect two different friendly Mechs that cost (5) or more. They attack random enemies."
        // Reads recorded friendly deaths in this game, keeps the first death of each distinct Mech definition whose
        // printed Cost is 5 or more, picks at most two different definitions (random two if more qualify), resurrects
        // them with ComplexTask.SummonRecordedDeath and forces each surviving Mech to attack a random enemy.
        private static void InventorBoom(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var candidates = new List<MinionDiedFact>();
            var seen = new HashSet<string>();
            foreach (var death in g.HistoryFacts.Query.FriendlyDeaths(c.Id))
            {
                var def = death.Definition.ReadDefinition();
                if (def == null || def.Type != CardType.MINION || !def.IsRace(Race.MECHANICAL) || def.Cost < 5) continue;
                if (!seen.Add(def.Id)) continue;
                candidates.Add(death);
            }
            if (candidates.Count == 0) return;
            if (candidates.Count > 2)
            {
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = g.Random.Next(i + 1);
                    (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                }
                g.OnRandomHappened(true);
                candidates.RemoveRange(2, candidates.Count - 2);
            }
            var revived = new List<Minion>(2);
            foreach (var death in candidates)
            {
                if (c.BoardZone.IsFull) break;
                var mech = ComplexTask.SummonRecordedDeath(c, s, death);
                if (mech != null && mech.Zone == c.BoardZone && !mech.IsDead && !mech.ToBeDestroyed)
                    revived.Add(mech);
            }
            foreach (var mech in revived)
            {
                if (mech.Zone == c.BoardZone && !mech.IsDead && !mech.ToBeDestroyed)
                    AttackRandomEnemyThenDie(g, c, s, mech, stack, false);
            }
        }

        // ---------------------------------------------------------------- TOY_520 Observer of Mysteries

        // "Battlecry: Cast 2 random Secrets. At the start of your turn, destroy them." Casts two random implemented
        // Secret spells through the shared CastRandomSpellTask; every Secret that appeared in the caster's SecretZone
        // during each cast receives the official TOY_520e "Pondering Wisdom" actor, whose friendly TURN_START trigger
        // destroys its Secret at the start of the caster's next turn.
        private static void ObserverOfMysteries(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Cards.FromId("TOY_520e");
            for (int i = 0; i < 2 && g.State == State.RUNNING; i++)
            {
                var before = new HashSet<int>(c.SecretZone.Select(secret => secret.Id));
                new CastRandomSpellTask(card => card.IsSecret).Process(g, c, s, null, stack);
                foreach (var secret in c.SecretZone.Where(secret => !before.Contains(secret.Id)).ToArray())
                    Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, secret);
            }
        }

        private static void DestroyPonderedSecret(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment helper) || !(helper.Target is Spell secret)) return;
            var owner = secret.Controller;
            if (secret.Zone != owner.SecretZone) return;
            owner.GraveyardZone.Add(owner.SecretZone.Remove(secret));
            helper.Remove();
        }

        // ---------------------------------------------------------------- ROUND 19 HELPERS

        // ---------------------------------------------------------------- TOY_341 Nostalgic Clown

        // "If you've played a higher Cost card while holding this" — a HAND-activated AFTER_PLAY_CARD listener while the
        // Clown (or its Mini token) is held in hand. Every other card played by its controller is compared by the mana
        // Cost actually paid for it (HistoryFacts CardPlayedFact.PaidCost, falling back to the played card's Cost); when
        // strictly greater than this card's current Cost, a private flag (TAG_SCRIPT_DATA_NUM_4) is set on the held card.
        private static Trigger NostalgicClownHoldTrigger() => new Trigger(TriggerType.AFTER_PLAY_CARD)
        {
            TriggerActivation = TriggerActivation.HAND,
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = new CustomTask(NostalgicClownTrack)
        };

        private static void NostalgicClownTrack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion clown) || clown.Zone != c.HandZone || clown.Controller != c) return;
            if (!(t is IPlayable played) || played.Controller != c || played.Id == clown.Id) return;
            int cost = played.Cost;
            var play = g.HistoryFacts.Query.LatestPlay(played.Id);
            if (play != null) cost = play.PaidCost;
            if (cost > clown.Cost) clown[GameTag.TAG_SCRIPT_DATA_NUM_4] = 1;
        }

        // Battlecry: only when the held-card flag is set, deal 4 damage to the chosen character (non-spell damage).
        private static void NostalgicClownBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || me[GameTag.TAG_SCRIPT_DATA_NUM_4] != 1) return;
            if (!(t is ICharacter target)) return;
            new DamageTask(4, EntityType.TARGET).Process(g, c, s, target, stack);
        }

        // ---------------------------------------------------------------- TOY_803 Jade Display

        // "Deathrattle: Your Jade Displays have +1/+1 this game. Shuffle 2 of them into your deck."
        // Each death stacks the official TOY_803e 'Jade Sales' tracker on the controller (a private controller counter
        // mirrors the stack count). Every other Jade Display in hand, deck or board receives one official TOY_803e2
        // 'Jade Profits' (+1/+1) for this death. Two fresh Jade Display copies are then created, each carrying one Jade
        // Profits per Jade Sales stack (so they include all prior deaths plus this one), and shuffled into the deck.
        private static void JadeDisplayDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var tracker = Cards.FromId("TOY_803e");
            var buff = Cards.FromId("TOY_803e2");
            Generic.AddEnchantmentBlock(g, tracker, (IPlayable)s, c);
            int stacks = c[GameTag.TAG_SCRIPT_DATA_NUM_3] + 1;
            c[GameTag.TAG_SCRIPT_DATA_NUM_3] = stacks;
            var others = c.HandZone.OfType<Minion>()
                .Concat(c.DeckZone.OfType<Minion>())
                .Concat(c.BoardZone.GetAll().OfType<Minion>())
                .Where(m => m.Card.Id == "TOY_803" && m.Id != s.Id)
                .Distinct()
                .ToArray();
            foreach (var other in others)
                Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, other);
            for (int i = 0; i < 2; i++)
            {
                var copy = Entity.FromCard(c, Cards.FromId("TOY_803"), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                for (int j = 0; j < stacks; j++)
                    Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, copy);
                Generic.ShuffleIntoDeck(c, s, copy, revealGenerated: true);
            }
        }

        // ---------------------------------------------------------------- TOY_822 Silk Stitching

        // Discover pool: implemented spells costing (4) or less from the Death Knight class pool (excluding Silk
        // Stitching itself).
        private static Card[] SilkStitchingSpellOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s)
                .Where(card => card.Type == CardType.SPELL && card.Cost <= 4 && card.Implemented && card.Id != "TOY_822")
                .ToArray());

        // After the Discover answer: attach the official TOY_822e 'Darkness Within' actor to the chosen friendly
        // minion (target id recorded on the spell by the first recipe step) and store the chosen spell's asset id on
        // the actor for its deathrattle to read.
        private static void SilkStitchingChoose(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            stack.Playables?.Clear();
            if (chosen == null || chosen.Card.Type != CardType.SPELL || chosen.Card.Cost > 4) return;
            int targetId = s[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (!g.IdEntityDic.TryGetValue(targetId, out var targetEntity) || !(targetEntity is Minion target)
                || target.Controller != c || target.Zone != c.BoardZone || target.IsDead || target.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_822e"), (IPlayable)s, target);
            var actor = target.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "TOY_822e");
            if (actor != null) actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = chosen.Card.AssetId;
        }

        // Darkness Within's DeathrattleTask runs with source = the dying minion. Read the chosen spell's asset id from
        // the actor, create a fresh Spell entity for it and cast it for the dying minion's controller with a random
        // legal target (or a random Choose One branch when applicable), matching the shared random-cast targeting.
        private static void SilkStitchingDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion dying) || !(t is Enchantment actor) || actor.Card.Id != "TOY_822e") return;
            int assetId = actor[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var definition = assetId > 0 ? Cards.FromAssetId(assetId) : null;
            if (definition == null || definition.Type != CardType.SPELL) return;
            var spell = (Spell)Entity.FromCard(c, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = actor.Id });
            ICharacter target = null;
            int chooseOne = 1;
            if (spell.ChooseOne)
            {
                chooseOne = g.Random.Next(1, spell.ChooseOnePlayables.Length + 1);
                var profile = Generic.SpellTargetingProfile(spell, chooseOne);
                var legal = profile.ValidPlayTargets.Where(profile.IsValidPlayTarget).ToArray();
                target = legal.Length == 0 ? null : legal[g.Random.Next(legal.Length)];
                if (target != null) spell.CardTarget = target.Id;
            }
            else
            {
                target = spell.GetRandomValidTarget();
                chooseOne = g.Random.Next(1, 3);
            }
            Generic.CastSpell.Invoke(c, g, spell, target, chooseOne);
        }

        // ---------------------------------------------------------------- Discover / pack / history cards

        private static Card[] SecretOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
            return SampleOffers(g, pool.WithoutSource(pool.Secrets(c.HeroClass), s).ToArray());
        }

        private static Card[] FourCostMinionOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.Cost == 4).ToArray());

        private static Card[] OtherClassSpellOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, OtherClassPool(g, c, s, CardType.SPELL));

        private static Card[] UndeadOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Type == CardType.MINION && card.IsRace(Race.UNDEAD)).ToArray());

        // Every generatable card that lists neither the controller's class nor Neutral ("from another class").
        private static Card[] OtherClassPool(Game g, Controller c, IEntity s, CardType? type = null)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
            string own = OfflineCardPools.ClassName(c.HeroClass);
            var all = pool.All;
            var members = pool.Members;
            var list = new List<Card>();
            for (int i = 0; i < all.Count; i++)
            {
                Card card = all[i];
                if (type.HasValue && card.Type != type.Value) continue;
                var member = members[i];
                if (member.Classes.Contains("NEUTRAL") || member.Classes.Contains(own)) continue;
                if (s != null && card.IsSameCardAs(s.Card)) continue;
                list.Add(card);
            }
            return list.ToArray();
        }

        private static void AddTemporaryRandom(Game g, Controller c, IEntity s, Card[] pool, int count)
        {
            if (pool == null || pool.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                Card card = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                if (pool.Length > 1) g.OnRandomHappened(true);
                var entity = Entity.FromCard(c, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                TemporaryRules.Make(entity);
                Generic.AddHandPhase(c, entity);
            }
        }

        // "Discover a Secret. Set its Cost to (1)." The chosen Secret enters hand carrying the official TOY_037e
        // cost-set actor (Costs (1)).
        private static void HiddenObjectsFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_037e"), (IPlayable)s, chosen);
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            stack.Playables.Clear();
        }

        // "Discover a 4-Cost minion. Set its Attack and Health to 7." The chosen minion enters hand as a 7/7 body
        // through the official TOY_046e actor; its Cost is unchanged.
        private static void IncredibleValueFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_046e"), (IPlayable)s, chosen);
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            stack.Playables.Clear();
        }

        // "Discover a spell from another class. Get a copy of it." The chosen spell enters hand, then a full copy of
        // that same card is created into hand (two copies total).
        private static void ThistleTeaSetFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            Generic.Copy(c, s, chosen, Zone.HAND);
            stack.Playables.Clear();
        }

        // "Discover an Undead. Reduce its Cost by this minion's Attack." The chosen Undead gets a persistent Cost
        // reduction equal to the Geist's current Attack (the Gigantic 8/8 token reduces by 8).
        private static void ToysnatchingGeistFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            int attack = s is Minion me ? Math.Max(0, me.AttackDamage) : 0;
            if (attack > 0) CostRules.AddModifier((Playable)chosen, EffectOperator.SUB, attack);
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            stack.Playables.Clear();
        }

        // ---------------------------------------------------------------- TOY_387 Scale Replica

        // "Draw your lowest and highest Cost Dragon." The lowest-Cost Dragon is drawn first; the highest-Cost Dragon
        // is then drawn from what remains (so a lone Dragon is drawn once, and two equal-Cost Dragons are both drawn).
        private static void ScaleReplica(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var dragons = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DRAGON)).ToList();
            if (dragons.Count == 0) return;
            var lowest = PickExtremeDragon(g, dragons, lowest: true);
            dragons.Remove(lowest);
            Generic.Draw(c, lowest);
            if (dragons.Count == 0) return;
            var highest = PickExtremeDragon(g, dragons, lowest: false);
            Generic.Draw(c, highest);
        }

        private static Minion PickExtremeDragon(Game g, List<Minion> dragons, bool lowest)
        {
            int cost = lowest ? dragons.Min(m => m.Cost) : dragons.Max(m => m.Cost);
            var tied = dragons.Where(m => m.Cost == cost).ToArray();
            if (tied.Length == 1) return tied[0];
            g.OnRandomHappened(true);
            return tied[g.Random.Next(tied.Length)];
        }

        // ---------------------------------------------------------------- MIS_918 Flickering Lightbot

        private static void LightbotCost(Card card)
        {
            card.ConsumesHistory = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(HolySpellsCastThisGame) };
        }

        // Completed player (or Repeat) casts of Holy (school 5) spells by this controller; a countered cast, or a
        // minion's own cast, does not qualify.
        private static int HolySpellsCastThisGame(IPlayable source) => source.Game.HistoryFacts.Query.Casts()
            .Count(f => f.ControllerId == source.Controller.Id && f.SpellSchool == 5
                && f.Outcome == HistoryCastOutcome.Completed
                && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat));

        // ---------------------------------------------------------------- MIS_100 Helm of Humiliation

        // "Give a minion -5/-5. Give a random minion in your hand +5/+5." The target receives the official MIS_100e
        // actor (-5/-5; a minion at 0 or less Health dies in the following death processing) and one uniformly random
        // minion in the controller's hand receives the official MIS_100e1 actor (+5/+5).
        private static void HelmOfHumiliation(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion victim && victim.Zone == victim.Controller.BoardZone && !victim.ToBeDestroyed)
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId("MIS_100e"), (IPlayable)s, victim);
                // A stat buff that leaves a minion at 0 or less Health kills it (same rule as Glade Ecologist).
                if (victim.IsDead) new DestroyTask(EntityType.TARGET).Process(g, c, s, victim, stack);
            }
            var handMinions = c.HandZone.OfType<Minion>().ToArray();
            if (handMinions.Length == 0) return;
            var chosen = handMinions.Length == 1 ? handMinions[0] : handMinions[g.Random.Next(handMinions.Length)];
            if (handMinions.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("MIS_100e1"), (IPlayable)s, chosen);
        }

        // ---------------------------------------------------------------- TOY_886 Endgame

        // "Resurrect your last Demon that died." The most recent friendly Demon death recorded in the match history is
        // summoned through the shared recorded-death helper; with no Demon death nothing happens.
        private static void Endgame(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id, race: Race.DEMON).ToArray();
            if (deaths.Length == 0) return;
            ComplexTask.SummonRecordedDeath(c, s, deaths[deaths.Length - 1]);
        }

        // ---------------------------------------------------------------- TOY_805 Ensmallen

        // "Reduce the Cost and Attack of minions in your deck by (1)." Every minion card in the controller's deck gets
        // a persistent -1 Cost modifier and the official TOY_805e2 attack actor (-1 Attack); Health is unchanged and
        // spells/hand/board are untouched.
        private static void Ensmallen(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Cards.FromId("TOY_805e2");
            foreach (var minion in c.DeckZone.OfType<Minion>().ToArray())
            {
                CostRules.AddModifier((Playable)minion, EffectOperator.SUB, 1);
                Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, minion);
            }
        }

        // ---------------------------------------------------------------- TOY_813 Toy Captain Tarim

        private static void ToyCaptainTarimSetup(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask(ToyCaptainTarim) };
        }

        // "Battlecry: Set a minion's Attack and Health to this minion's." Any other minion may be chosen; the official
        // TOY_813e3 actor writes this minion's current Attack and Health as the target's SET stats.
        private static void ToyCaptainTarim(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion me) || !(t is Minion victim) || victim.Id == me.Id
                || victim.Zone != victim.Controller.BoardZone || victim.IsDead || victim.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TOY_813e3"), me, victim, me.AttackDamage, me.Health);
        }

        private static void MarkDiscover(IEntity source, IPlayable offer)
        {
            if (source.Controller.Choice?.HistoryDiscoverId == 0) source.Game.Facts.MarkDiscover(source.Controller);
        }

        private static Card[] SampleOffers(Game g, Card[] pool, int count = 3)
        {
            if (pool == null || pool.Length == 0) return Array.Empty<Card>();
            return DiscoverTask.GetChoices(new[] { pool }, count, g.Random);
        }

        // The match's generated-card pool for this controller: class cards plus neutrals of the current format, minus
        // the source itself and its reprints.
        private static Card[] ClassPool(Game g, Controller c, IEntity s)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
            return pool.WithoutSource(pool.ClassAndNeutral(c.HeroClass), s).ToArray();
        }

        private static Card[] TwoCostOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            SampleOffers(g, ClassPool(g, c, s).Where(card => card.Cost == 2).ToArray());

        private static void PutDiscoveredCardInHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            stack.Playables.Clear();
        }
    }
}
