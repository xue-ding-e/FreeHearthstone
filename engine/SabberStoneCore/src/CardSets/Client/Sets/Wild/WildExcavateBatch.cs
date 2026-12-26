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
    /// SHOWDOWN IN THE BADLANDS (WILD_WEST, set 1892) Excavate batch: the shared Excavate rule in
    /// <see cref="ExcavateRules"/>, the remaining collectible Excavate cards and payoffs that were still gaps
    /// (WW_001/WW_002/WW_009/WW_322/WW_324/WW_334/WW_349/WW_352/WW_356/WW_375/WW_378/WW_380/WW_412/WW_413/WW_417/
    /// WW_426/WW_432/WW_437/WW_442 and DEEP_007/DEEP_009/DEEP_018/DEEP_033) and all 25 non-collectible Excavation
    /// Treasure definitions with their 15 official enchantment tokens. WW_003 (Bounty Board) is already implemented
    /// by <see cref="WildWestBatch"/> and its printed Excavate tag (3114) aura covers these cards automatically.
    /// WW_437t (Tram Car) is already registered by <see cref="WildWestBatch"/> and is reused, not duplicated.
    ///
    /// Official rule (hearthstone.wiki.gg/wiki/Excavate; in-game tooltip "Dig for increasingly rarer treasures.
    /// Resets after the highest Rarity."): each Excavate adds a random treasure to the controller's hand; Common,
    /// Rare and Epic in order, then the class's unique Legendary on the fourth for Death Knight, Mage, Paladin,
    /// Rogue, Shaman, Warlock and Warrior (other classes restart at Common after the Epic), then the cycle restarts
    /// at Common. Excavate is not a Discover. The 28.4 mini-set added DEEP_999t1..t5 to the pool.
    ///
    /// Registered by <see cref="WildModules"/> as Wild effect modules and kept out of the frozen legacy random pools.
    /// Runtime proofs: tests/engine-proof/ExcavateProof.cs (--excavate-only).
    /// </summary>
    internal static class WildExcavateBatch
    {
        private const int WildWest = 1892;
        private const int TitanTag = 2772;
        // The official 37.2 catalog points DEEP_007 at 1/1 Murloc 鱼人宝宝 CORE_LOEA10_3 (dbf 69723), the CORE reprint
        // of Murloc Tinyfin. The engine's loaded facts only carry the original LOEA10_3 (dbf 13879, same 1/1 Murloc),
        // so that printing is the transform token.
        private const string MurlocTinyfinId = "LOEA10_3";
        private const string PileOfBonesPendingId = "WW_324e";
        private const string SlagmawId = "WW_375";
        private const string AzeriteGlowId = "WW_001t14e";
        private const string ScorpionStingId = "WW_001t23e";
        private const string AzeriteDeficiencyId = "WW_001t25e";
        private const string AzeriteStrengthId = "WW_001t25e2";
        private const string AzeriteSoulId = "WW_001t26e";
        private const string OxChillId = "WW_356e";
        private const string TramCarId = "WW_437t";
        private const string HeartblossomBuffId = "DEEP_999t1e";
        private const string GlowingGlyphBuffId = "WW_001t8e";
        private const string GoodStatsId = "WW_001t11e";
        private const string AzeriteSheenId = "DEEP_999t4e";
        private const string AzeriteShimmerId = "DEEP_999t5e";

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

            // Post-Excavate listeners: Pile of Bones' delayed respawn and Slagmaw's Dormant acceleration.
            WildEffectHooks.Excavated = OnExcavated;

            // ================================================================ Collectible cards that Excavate

            // [WW_001] 狗头人矿工 (Kobold Miner) — 2-mana 1/1 Neutral Common:
            // Battlecry: Excavate a treasure. (The official 37.2 catalog prints 1/1.)
            Add(98762, "WW_001", card =>
            {
                Expect(card, "WW_001", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON, 1, 1);
                Require(card[GameTag.BATTLECRY] == 1, "WW_001", "Battlecry");
                Require(card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_001", "printed EXCAVATE tag");
                card.Power = new Power { PowerTask = new CustomTask(ExcavateOnce) };
            });

            // [WW_002] 破地钻机 (Burrow Buster) — 5-mana 6/5 Neutral Rare Mechanical:
            // Rush. Battlecry: Excavate a treasure.
            Add(98768, "WW_002", card =>
            {
                Expect(card, "WW_002", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.RARE, 6, 5);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.RUSH] == 1, "WW_002", "Mech Rush Battlecry");
                Require(card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_002", "printed EXCAVATE tag");
                card.Power = new Power { PowerTask = new CustomTask(ExcavateOnce) };
            });

            // [WW_009] 低温贮藏 (Cryopreservation) — 2-mana Mage Common Frost spell:
            // Freeze an enemy. Excavate a treasure. ("an enemy" = any enemy character, hero or minion.)
            Add(99221, "WW_009", card =>
            {
                Expect(card, "WW_009", CardType.SPELL, 2, CardClass.MAGE, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 3 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_009", "Frost Excavate spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Cryopreservation) };
            });

            // [WW_322] 骷髅矿工 (Skeleton Crew) — 4-mana 3/3 Death Knight Rare Undead (Frost rune):
            // Battlecry: Excavate a treasure. It costs (0).
            Add(99957, "WW_322", card =>
            {
                Expect(card, "WW_322", CardType.MINION, 4, CardClass.DEATHKNIGHT, Rarity.RARE, 3, 3);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1 && card[GameTag.COST_FROST] == 1,
                    "WW_322", "Undead Frost-rune Battlecry");
                Require(card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_322", "printed EXCAVATE tag");
                card.Power = new Power { PowerTask = new CustomTask(SkeletonCrew) };
            });

            // [WW_324] 白骨堆 (Pile of Bones) — 2-mana 2/1 Death Knight Rare Undead (Frost + Unholy runes):
            // Deathrattle: When you next Excavate, summon this minion again. Each death arms one delayed
            // WW_324e "after you Excavate, summon a Pile of Bones again" actor on the controller; the next
            // Excavate consumes each actor and summons a fresh 2/1 Pile of Bones (rightmost free slot).
            Add(99959, "WW_324", card =>
            {
                Expect(card, "WW_324", CardType.MINION, 2, CardClass.DEATHKNIGHT, Rarity.RARE, 2, 1);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.COST_FROST] == 1 && card[GameTag.COST_UNHOLY] == 1,
                    "WW_324", "Undead Frost+Unholy Deathrattle");
                Require(card[(GameTag)ExcavateRules.ExcavateTagId] == 0, "WW_324", "no printed EXCAVATE keyword");
                card.Power = new Power { DeathrattleTask = new CustomTask(PileOfBonesDeathrattle) };
            });

            // [WW_334] 加固护板 (Reinforced Plating) — 3-mana Warrior Common spell:
            // Gain 6 Armor. Excavate a treasure. There are two clauses: the Armor gain is not tied to Excavate.
            Add(100114, "WW_334", card =>
            {
                Expect(card, "WW_334", CardType.SPELL, 3, CardClass.WARRIOR, Rarity.COMMON);
                Require(card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_334", "printed EXCAVATE tag");
                card.Power = new Power { PowerTask = new CustomTask(ReinforcedPlating) };
            });

            // [WW_349] 荒芜之地乱斗打手 (Badlands Brawler) — 7-mana 4/4 Warrior Epic:
            // Battlecry: Start a Brawl! If you've Excavated twice, this always wins. The Brawler is already on the
            // board when its Battlecry resolves; the brawl destroys every other living interactive minion, leaving
            // the Brawler when the condition holds and otherwise a uniformly random survivor (CombatRules.BrawlSurvivor).
            Add(100546, "WW_349", card =>
            {
                Expect(card, "WW_349", CardType.MINION, 7, CardClass.WARRIOR, Rarity.EPIC, 4, 4);
                Require(card[GameTag.BATTLECRY] == 1, "WW_349", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BadlandsBrawler) };
            });

            // [WW_352] 自埋自收 (Reap What You Sow) — 3-mana Death Knight Common Frost spell (Frost rune):
            // Deal $3 damage. Excavate a treasure. The damage may target any character and scales with Spell Damage.
            Add(100595, "WW_352", card =>
            {
                Expect(card, "WW_352", CardType.SPELL, 3, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card[GameTag.COST_FROST] == 1 && card[GameTag.SPELL_SCHOOL] == 0 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1,
                    "WW_352", "Frost-rune damage+Excavate spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(ReapWhatYouSow) };
            });

            // [WW_356] 泥犁耕牛 (Harrowing Ox) — 7-mana 7/7 Death Knight Epic Undead/Beast (Frost rune):
            // Taunt. Battlecry: If you've Excavated twice, your next card this turn costs (7) less. The discount is a
            // one-use controller cost rule expiring at end of turn, anchored to the official one-turn WW_356e actor.
            Add(100616, "WW_356", card =>
            {
                Expect(card, "WW_356", CardType.MINION, 7, CardClass.DEATHKNIGHT, Rarity.EPIC, 7, 7);
                Require(card.IsRace(Race.UNDEAD) && card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.COST_FROST] == 1, "WW_356", "Undead Beast Taunt Frost-rune Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(HarrowingOx) };
            });

            // [WW_375] 偃息的焰喉 (Slagmaw the Slumbering) — 4-mana 16/16 Warrior Legendary Elemental/Beast:
            // Rush. Taunt. Dormant 6 turns. (Excavating awakens it 2 turns sooner!) WW_375e is the printed 6-turn
            // Dormant timer (tag 451 = 6), WW_375e2 the hidden while-dormant listener. ExcavateRules' after-Excavate
            // hook calls DormantRules.Accelerate(2) on each dormant Slagmaw of the excavating controller.
            Add(101454, "WW_375", card =>
            {
                Expect(card, "WW_375", CardType.MINION, 4, CardClass.WARRIOR, Rarity.LEGENDARY, 16, 16);
                Require(card.IsRace(Race.BEAST) && card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 1 && card[GameTag.TAUNT] == 1,
                    "WW_375", "Elemental Beast Rush Taunt");
                card.Dormant = new DormantDefinition(6, "WW_375e", "WW_375e2");
                card.Power = new Power();
            });

            // [WW_378] 列车烟囱 (Smokestack) — 1-mana Warlock Epic Fel spell:
            // Deal $1 damage to a minion. If it dies, Excavate a treasure. Spell Damage applies to the damage; the
            // target may be any minion, and the lethal flag is read before the death phase (Divine Shield prevents it).
            Add(101464, "WW_378", card =>
            {
                Expect(card, "WW_378", CardType.SPELL, 1, CardClass.WARLOCK, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 7 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_378", "Fel Excavate spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Smokestack) };
            });

            // [WW_380] 起爆炸药 (Blast Charge) — 2-mana Warrior Rare spell:
            // Destroy a damaged enemy minion. Excavate a treasure. The damaged+enemy restriction is enforced on legal
            // targets, so the spell can only be played on a damaged enemy minion on the board.
            Add(101480, "WW_380", card =>
            {
                Expect(card, "WW_380", CardType.SPELL, 2, CardClass.WARRIOR, Rarity.RARE);
                Require(card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_380", "printed EXCAVATE tag");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_DAMAGED_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(BlastCharge) };
            });

            // [WW_412] 血石牌铁铲 (Bloodrock Co. Shovel) — 1-mana 1/3 Rogue Common weapon:
            // Deathrattle: Excavate a treasure. (Official 37.2 data: cost 1, attack 1, Health/durability 3.)
            Add(100937, "WW_412", card =>
            {
                Expect(card, "WW_412", CardType.WEAPON, 1, CardClass.ROGUE, Rarity.COMMON);
                Require(card.ATK == 1 && card.Health == 3 && card[GameTag.DEATHRATTLE] == 1 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1,
                    "WW_412", "1/3 Rogue Deathrattle Excavate weapon");
                card.Power = new Power { DeathrattleTask = new CustomTask(ExcavateOnce) };
            });

            // [WW_413] 古董投手 (Antique Flinger) — 3-mana 4/3 Rogue Rare:
            // Battlecry: If you've Excavated twice, destroy an enemy minion. The target is only offered while the
            // condition holds (SourceTargetingPredicate); with the condition unmet the minion is played untargeted.
            Add(100938, "WW_413", card =>
            {
                Expect(card, "WW_413", CardType.MINION, 3, CardClass.ROGUE, Rarity.RARE, 4, 3);
                Require(card[GameTag.BATTLECRY] == 1, "WW_413", "Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, target) => ExcavateRules.HasExcavatedTwice(source.Controller);
                card.Power = new Power { PowerTask = new CustomTask(AntiqueFlinger) };
            });

            // [WW_417] 钻头小子 (Drilly the Kid) — 4-mana 4/3 Rogue Legendary Mechanical:
            // Battlecry, Quickdraw, Deathrattle: Excavate a treasure. Battlecry always Excavates; Quickdraw adds one
            // more Excavate when the card is played on the turn it entered hand; Deathrattle Excavates on death.
            // Brann repeats only the Battlecry: the Quickdraw marker is spent after its single extra Excavate.
            Add(100944, "WW_417", card =>
            {
                Expect(card, "WW_417", CardType.MINION, 4, CardClass.ROGUE, Rarity.LEGENDARY, 4, 3);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1
                    && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1,
                    "WW_417", "Mech Battlecry Quickdraw Deathrattle Excavate");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(DrillyBattlecry),
                    DeathrattleTask = new CustomTask(ExcavateOnce)
                };
            });

            // [WW_426] 矿工炎术师 (Blastmage Miner) — 6-mana 4/4 Mage Rare:
            // Battlecry: Excavate a treasure. Deal 1 damage to a random enemy for each card in your hand. Excavate
            // resolves first, so the newly Excavated treasure counts toward the hand size when it entered hand.
            Add(101875, "WW_426", card =>
            {
                Expect(card, "WW_426", CardType.MINION, 6, CardClass.MAGE, Rarity.RARE, 4, 4);
                Require(card[GameTag.BATTLECRY] == 1 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_426", "Battlecry Excavate");
                card.Power = new Power { PowerTask = new CustomTask(BlastmageMiner) };
            });

            // [WW_432] 神圣遗物学会研究员 (Reliquary Researcher) — 4-mana 3/5 Mage Epic:
            // Battlecry: If you've Excavated twice, cast two random Mage Secrets. Each cast picks uniformly among
            // implemented Mage Secrets that are neither already active nor already picked by this Battlecry (the
            // established retail ruling for "cast two random Mage Secrets", JAIL_321), then casts it through PlayTask.
            Add(101939, "WW_432", card =>
            {
                Expect(card, "WW_432", CardType.MINION, 4, CardClass.MAGE, Rarity.EPIC, 3, 5);
                Require(card[GameTag.BATTLECRY] == 1, "WW_432", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(ReliquaryResearcher) };
            });

            // [WW_437] 列车司机杰里 (Tram Conductor Gerry) — 7-mana 4/4 Warlock Legendary:
            // Battlecry: If you've Excavated twice, summon six 3/3 Tram Cars with Rush (WW_437t, registered by
            // WildWestBatch). Board space caps the number that can enter play.
            Add(103463, "WW_437", card =>
            {
                Expect(card, "WW_437", CardType.MINION, 7, CardClass.WARLOCK, Rarity.LEGENDARY, 4, 4);
                Require(card[GameTag.BATTLECRY] == 1 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_437", "Battlecry Excavate-related");
                card.Power = new Power { PowerTask = new CustomTask(TramConductorGerry) };
            });

            // [WW_442] 钻拳莫尔葛 (Mo'arg Drillfist) — 4-mana 4/5 Warlock Rare Demon/Mechanical:
            // Taunt. Deathrattle: Excavate a treasure.
            Add(102904, "WW_442", card =>
            {
                Expect(card, "WW_442", CardType.MINION, 4, CardClass.WARLOCK, Rarity.RARE, 4, 5);
                Require(card.IsRace(Race.DEMON) && card.IsRace(Race.MECHANICAL) && card[GameTag.TAUNT] == 1
                    && card[GameTag.DEATHRATTLE] == 1 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "WW_442", "Demon Mech Taunt Deathrattle Excavate");
                card.Power = new Power { DeathrattleTask = new CustomTask(ExcavateOnce) };
            });

            // ================================================================ Mini-set (DEEP_*) cards that Excavate

            // [DEEP_007] 无畏爵士芬利 (Sir Finley, the Intrepid) — 3-mana 2/3 Paladin/Shaman Legendary Murloc:
            // Battlecry: If you've Excavated twice, transform all enemy minions into 1/1 Murlocs (Murloc Tinyfin,
            // the engine's loaded LOEA10_3 printing of the official CORE_LOEA10_3 reference).
            Add(102163, "DEEP_007", card =>
            {
                Expect(card, "DEEP_007", CardType.MINION, 3, CardClass.PALADIN, Rarity.LEGENDARY, 2, 3);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1 && card[GameTag.MULTIPLE_CLASSES] == 144,
                    "DEEP_007", "Paladin/Shaman Murloc Battlecry");
                Require(card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "DEEP_007", "printed Exacavate-related tag");
                card.Power = new Power { PowerTask = new CustomTask(SirFinleyTheIntrepid) };
            });

            // [DEEP_009] 向下深挖 (Digging Straight Down) — 4-mana Shaman Common Nature spell:
            // Deal $8 damage to a minion. Excavate a treasure. Spell Damage applies; the target may be any minion.
            Add(102173, "DEEP_009", card =>
            {
                Expect(card, "DEEP_009", CardType.SPELL, 4, CardClass.SHAMAN, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 4 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "DEEP_009", "Nature Excavate spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(DiggingStraightDown) };
            });

            // [DEEP_018] 魔菇采掘 (Shroomscavate) — 2-mana Paladin/Shaman Common spell:
            // Give a minion Divine Shield. Excavate a treasure. Any minion may be the target.
            Add(104526, "DEEP_018", card =>
            {
                Expect(card, "DEEP_018", CardType.SPELL, 2, CardClass.PALADIN, Rarity.COMMON);
                Require(card[GameTag.MULTIPLE_CLASSES] == 144 && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "DEEP_018", "Paladin/Shaman Excavate spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Shroomscavate) };
            });

            // [DEEP_033] 化石水晶龙 (Fossilized Kaleidosaur) — 4-mini-set 4-mana 3/4 Paladin Rare Beast/Undead:
            // Battlecry: Randomly gain two Bonus Effects. Excavate a treasure. BonusEffects.GiveRandom grants two
            // of the eight official Bonus Effects; Excavate then yields the current tier's treasure.
            Add(102728, "DEEP_033", card =>
            {
                Expect(card, "DEEP_033", CardType.MINION, 4, CardClass.PALADIN, Rarity.RARE, 3, 4);
                Require(card.IsRace(Race.BEAST) && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1
                    && card[(GameTag)ExcavateRules.ExcavateTagId] == 1, "DEEP_033", "Beast Undead Battlecry Excavate");
                card.Power = new Power { PowerTask = new CustomTask(FossilizedKaleidosaur) };
            });

            // ================================================================ Treasure pool: Common (6)

            // [WW_001t] 石头 (Rock) — 1-mana Neutral Common treasure spell: Deal $3 damage. (Any character; Spell
            // Damage.) Already implemented by Rockskipper.ConfigureRock (THE_LOST_CITY, dbf 98738): reused, not
            // re-registered here. The Common pool holds WW_001t and it is verified at runtime below through the
            // existing script (target any character, 3 damage, Spell Damage applies, no Excavate count).

            // [WW_001t2] 喷涌水源 (Water Source) — 1-mana Neutral Common spell: Restore #3 Health. Draw a card.
            // Any character may be healed (the "#" value scales with Spell Damage through HealingRules).
            Add(98739, "WW_001t2", card =>
            {
                Treasure(card, "WW_001t2", CardType.SPELL, 1, CardClass.NEUTRAL, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(WaterSource) };
            });

            // [WW_001t3] 愚人艾泽里特 (Fool's Azerite) — 1-mana Neutral Common spell:
            // Discover a 2-Cost card. It costs (0). Discover over the implemented match pool's exact-Cost cards;
            // the official WW_001t14e "Azerite Glow" (Cost becomes (0)) is attached to the chosen card.
            Add(98740, "WW_001t3", card =>
            {
                Treasure(card, "WW_001t3", CardType.SPELL, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.DISCOVER] == 1, "WW_001t3", "printed Discover");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DiscoverCostCardZero(g, c, s, stack, 2)) };
            });

            // [WW_001t4] 脱逃的穴居人 (Escaping Trogg) — 1-mana 2/3 Neutral Common minion with Rush. Printed only.
            Add(98741, "WW_001t4", card =>
            {
                Treasure(card, "WW_001t4", CardType.MINION, 1, CardClass.NEUTRAL, Rarity.COMMON, 2, 3);
                Require(card[GameTag.RUSH] == 1, "WW_001t4", "printed Rush");
            });

            // [WW_001t18] 钱袋 (Pouch of Coins) — 1-mana Neutral Common spell: Get two Coins (GAME_005).
            Add(98859, "WW_001t18", card =>
            {
                Treasure(card, "WW_001t18", CardType.SPELL, 1, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power { PowerTask = new AddCardTo("GAME_005", EntityType.HAND, 2) };
            });

            // [DEEP_999t1] 心灵之花 (Heartblossom) — 1-mana Neutral Common spell (28.4):
            // Give a friendly minion +2/+2. Deal $2 damage to a random enemy minion. Spell Damage applies to the 2.
            Add(104576, "DEEP_999t1", card =>
            {
                Treasure(card, "DEEP_999t1", CardType.SPELL, 1, CardClass.NEUTRAL, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Heartblossom) };
            });

            // ================================================================ Treasure pool: Rare (6)

            // [WW_001t5] 钟乳落石 (Falling Stalactite) — 2-mana Neutral Rare spell:
            // Deal $3 damage to a minion and the enemy hero. Any minion; Spell Damage applies to both hits.
            Add(98742, "WW_001t5", card =>
            {
                Treasure(card, "WW_001t5", CardType.SPELL, 2, CardClass.NEUTRAL, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(FallingStalactite) };
            });

            // [WW_001t7] 金丝雀 (Canary) — 2-mana 2/2 Neutral Rare Beast:
            // Battlecry: Return an enemy minion to its owner's hand. (Bounce; a full hand destroys it.)
            Add(98747, "WW_001t7", card =>
            {
                Treasure(card, "WW_001t7", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.RARE, 2, 2);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "WW_001t7", "Beast Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Canary) };
            });

            // [WW_001t8] 辐光雕文 (Glowing Glyph) — 2-mana Neutral Rare spell:
            // Give a minion and its neighbors +1/+2 (WW_001t8e). Any minion; its physical living neighbours are included.
            Add(98748, "WW_001t8", card =>
            {
                Treasure(card, "WW_001t8", CardType.SPELL, 2, CardClass.NEUTRAL, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(GlowingGlyph) };
            });

            // [WW_001t9] 大块艾泽里特 (Azerite Chunk) — 2-mana Neutral Rare spell:
            // Discover a 3-Cost card. It costs (0).
            Add(98749, "WW_001t9", card =>
            {
                Treasure(card, "WW_001t9", CardType.SPELL, 2, CardClass.NEUTRAL, Rarity.RARE);
                Require(card[GameTag.DISCOVER] == 1, "WW_001t9", "printed Discover");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DiscoverCostCardZero(g, c, s, stack, 3)) };
            });

            // [WW_001t16] 活体石头 (Living Stone) — 2-mana 2/4 Neutral Rare Elemental:
            // Taunt. Deathrattle: Summon a random 2-Cost minion (from the shared match pool).
            Add(98744, "WW_001t16", card =>
            {
                Treasure(card, "WW_001t16", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.RARE, 2, 4);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1, "WW_001t16", "Elemental Taunt Deathrattle");
                card.Power = new Power { DeathrattleTask = ComplexTask.SummonRandomMinion(GameTag.COST, 2) };
            });

            // [DEEP_999t2] 深岩之洲晶簇 (Deepholm Geode) — 2-mana 1/2 Neutral Rare Elemental (28.4):
            // At the end of your turn, deal 2 damage to all enemies. (Fixed minion damage; no Spell Damage.)
            Add(104578, "DEEP_999t2", card =>
            {
                Treasure(card, "DEEP_999t2", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.RARE, 1, 2);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TRIGGER_VISUAL] == 1, "DEEP_999t2", "Elemental end-of-turn trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new DamageTask(2, EntityType.ENEMIES)
                    }
                };
            });

            // ================================================================ Treasure pool: Epic (6)

            // [WW_001t11] 魔拳岩 (Ogrefist Boulder) — 3-mana Neutral Epic Location (2 Durability):
            // Change a minion's stats to 6/7 (WW_001t11e Good Stats). Location activation: any living, awake,
            // targetable minion on either side; the enchantment sets Attack to 6 and Health to 7.
            Add(98755, "WW_001t11", card =>
            {
                Treasure(card, "WW_001t11", CardType.LOCATION, 3, CardClass.NEUTRAL, Rarity.EPIC);
                Require(!card.Collectible && card.Health == 2, "WW_001t11", "non-collectible 2-Durability treasure location");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.Minion,
                        TargetCondition = (c, t) => t is Minion m && !m.IsDead && !m.ToBeDestroyed && m.Zone == m.Controller.BoardZone,
                        Task = new CustomTask(OgrefistBoulder)
                    }
                };
            });

            // [WW_001t12] 塌陷 (Collapse!) — 3-mana Neutral Epic spell: Deal $3 damage to all enemies. Spell Damage applies.
            Add(98759, "WW_001t12", card =>
            {
                Treasure(card, "WW_001t12", CardType.SPELL, 3, CardClass.NEUTRAL, Rarity.EPIC);
                card.Power = new Power { PowerTask = new DamageTask(3, EntityType.ENEMIES, spellDmg: true) };
            });

            // [WW_001t13] 铁皮鼹鼠 (Steelhide Mole) — 3-mana 3/7 Neutral Epic Beast: Taunt. Reborn. Elusive. Printed only.
            Add(98760, "WW_001t13", card =>
            {
                Treasure(card, "WW_001t13", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.EPIC, 3, 7);
                Require(card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1 && card[GameTag.REBORN] == 1
                    && card[(GameTag)1211] == 1, "WW_001t13", "Beast Taunt Reborn Elusive (1211)");
            });

            // [WW_001t14] 艾泽里特晶石 (Azerite Gem) — 3-mana Neutral Epic spell: Discover a 5-Cost card. It costs (0).
            Add(98761, "WW_001t14", card =>
            {
                Treasure(card, "WW_001t14", CardType.SPELL, 3, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.DISCOVER] == 1, "WW_001t14", "printed Discover");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DiscoverCostCardZero(g, c, s, stack, 5)) };
            });

            // [WW_001t17] 主矿区幼龙 (Motherlode Drake) — 3-mana 4/3 Neutral Epic Dragon: Rush. Divine Shield. Lifesteal.
            Add(98857, "WW_001t17", card =>
            {
                Treasure(card, "WW_001t17", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.EPIC, 4, 3);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.RUSH] == 1 && card[GameTag.DIVINE_SHIELD] == 1
                    && card[GameTag.LIFESTEAL] == 1, "WW_001t17", "Dragon Rush Divine Shield Lifesteal");
            });

            // [DEEP_999t3] 世界之柱碎片 (World Pillar Fragment) — 3-mana Neutral Epic spell (28.4):
            // Discover an Elemental and summon it. Add the others to your hand. Same shape as Maruut Stonebinder
            // (DEEP_037): a suspendable Discover over three implemented Elemental minions; the chosen offer is
            // summoned and the rejected two are moved from the setaside zone to the caster's hand.
            Add(104579, "DEEP_999t3", card =>
            {
                Treasure(card, "DEEP_999t3", CardType.SPELL, 3, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.DISCOVER] == 1, "DEEP_999t3", "printed Discover");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/DEEP_999t3/v1",
                        new DiscoverThenContinueTask(WorldPillarOffers), new CustomTask(WorldPillarPick))
                };
            });

            // ================================================================ Treasure pool: Legendary (7, class-unique)

            // [WW_001t23] 艾泽里特蝎 (The Azerite Scorpion) — 4-mana 5/5 Rogue Legendary Elemental/Beast:
            // Battlecry: Get 4 random spells. They cost (1) less for each time you've Excavated this game (but not
            // less than 1). Each spell receives the official WW_001t23e "Scorpion's Sting" actor with a script-tag
            // reduction equal to min(Excavates this game, printed Cost - 1), floored at 1 mana.
            Add(102067, "WW_001t23", card =>
            {
                Treasure(card, "WW_001t23", CardType.MINION, 4, CardClass.ROGUE, Rarity.LEGENDARY, 5, 5);
                Require(card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "WW_001t23", "Rogue Elemental Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteScorpion) };
            });

            // [WW_001t24] 艾泽里特鹰 (The Azerite Hawk) — 4-mana 5/5 Mage Legendary Elemental/Beast:
            // Battlecry: Get a random Titan. It costs (1). Titans are excluded from the generic match pool
            // (GenerationBans), so the Hawk rolls explicitly over the implemented, Wild-admitted collectible Titan
    // definitions (tag 2772): all twelve are implemented (TTN_429/TTN_903 plus the ten from WildTitanAbilitiesBatch).
            Add(102027, "WW_001t24", card =>
            {
                Treasure(card, "WW_001t24", CardType.MINION, 4, CardClass.MAGE, Rarity.LEGENDARY, 5, 5);
                Require(card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "WW_001t24", "Mage Elemental Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteHawk) };
            });

            // [WW_001t25] 艾泽里特蛇 (The Azerite Snake) — 4-mana 5/5 Warlock Legendary Elemental/Beast:
            // Battlecry: Your hero steals 10 Health from the enemy hero. Health is decremented/incremented directly
            // (the wiki's mechanic tags; the same Health-transfer shape as BE_287 Ghuun): the official
            // WW_001t25e Azerite Deficiency (-10 Health) is attached to the enemy hero and WW_001t25e2
            // Azerite Strength (+10 Health) to the caster's hero; HealthLossRules handles a hero depleted to 0.
            Add(102068, "WW_001t25", card =>
            {
                Treasure(card, "WW_001t25", CardType.MINION, 4, CardClass.WARLOCK, Rarity.LEGENDARY, 5, 5);
                Require(card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "WW_001t25", "Warlock Elemental Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteSnake) };
            });

            // [WW_001t26] 艾泽里特鼠 (The Azerite Rat) — 4-mana 5/5 Death Knight Legendary Elemental/Beast:
            // Battlecry: Resurrect your highest-Cost minion. Give it +2/+2, Reborn and Lifesteal (WW_001t26e
            // Azerite Soul). Friendly deaths are ranked by printed Cost (the Calia Menethil CORE_CATA_002 rule);
            // ties are broken uniformly at random and the resurrected minion is summoned rightmost.
            Add(102069, "WW_001t26", card =>
            {
                Treasure(card, "WW_001t26", CardType.MINION, 4, CardClass.DEATHKNIGHT, Rarity.LEGENDARY, 5, 5);
                Require(card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "WW_001t26", "Death Knight Elemental Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteRat) };
            });

            // [WW_001t27] 艾泽里特牛 (The Azerite Ox) — 4-mana 5/5 Warrior Legendary Elemental/Beast:
            // Battlecry: Discover two 8-Cost minions. Summon them. Two sequential three-offer Discovers over the
            // implemented match pool's 8-Cost minions; each chosen card is summoned through ChoiceAction.SUMMON.
            Add(102039, "WW_001t27", card =>
            {
                Treasure(card, "WW_001t27", CardType.MINION, 4, CardClass.WARRIOR, Rarity.LEGENDARY, 5, 5);
                Require(card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.DISCOVER] == 1, "WW_001t27", "Warrior Elemental Beast Battlecry Discover");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteOx) };
            });

            // [DEEP_999t4] 艾泽里特龙 (The Azerite Dragon) — 4-mana 5/5 Paladin Legendary Elemental/Dragon (28.4):
            // Battlecry: Give all other minions in your hand, deck and battlefield +3/+3 (DEEP_999t4e Azerite Sheen).
            Add(104581, "DEEP_999t4", card =>
            {
                Treasure(card, "DEEP_999t4", CardType.MINION, 4, CardClass.PALADIN, Rarity.LEGENDARY, 5, 5);
                Require(card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.DRAGON) && card[GameTag.BATTLECRY] == 1, "DEEP_999t4", "Paladin Elemental Dragon Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteDragon) };
            });

            // [DEEP_999t5] 艾泽里特鱼人 (The Azerite Murloc) — 4-mana 5/5 Shaman Legendary Elemental/Murloc (28.4):
            // Battlecry: Transform all your other minions into ones that cost (3) more. (Preserving their original
            // Costs.) Per the wiki notes the effect covers the player's hand, deck and battlefield; cards in hand and
            // deck keep their original Cost (DEEP_999t5e Azerite Shimmer) while the new body is a random implemented
            // minion whose printed Cost is exactly 3 more. Minions with no 3-more match stay unchanged.
            Add(104584, "DEEP_999t5", card =>
            {
                Treasure(card, "DEEP_999t5", CardType.MINION, 4, CardClass.SHAMAN, Rarity.LEGENDARY, 5, 5);
                Require(card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "DEEP_999t5", "Shaman Elemental Murloc Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteMurloc) };
            });

            // ================================================================ Official enchantment / helper actors

            // [DEEP_999t1e] 心灵之花 — +2/+2.
            Add(104577, "DEEP_999t1e", card =>
            {
                RequireEnchant(card, "DEEP_999t1e", CardClass.NEUTRAL, "Heartblossom");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });
            // [WW_001t8e] 辐光雕文 — +1/+2.
            Add(98860, "WW_001t8e", card =>
            {
                RequireEnchant(card, "WW_001t8e", CardClass.NEUTRAL, "Glowing Glyph");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });
            // [WW_001t11e] 大好身材 — Stats become 6/7.
            Add(98758, "WW_001t11e", card =>
            {
                RequireEnchant(card, "WW_001t11e", CardClass.NEUTRAL, "Good Stats");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(6), Effects.SetMaxHealth(7)) };
            });
            // [WW_001t14e] 艾泽里特光芒 — Mana cost becomes (0). Used by all three "Discover an N-Cost card. It costs (0)."
            Add(99205, "WW_001t14e", card =>
            {
                RequireEnchant(card, "WW_001t14e", CardClass.NEUTRAL, "Azerite Glow");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) };
            });
            // [WW_001t23e] 蝎刺 (Scorpion's Sting) — costs (1) less per Excavate this game, not below 1. Script-tag value
            // is the pre-clamped reduction; the caller passes min(Excavates, printed Cost - 1).
            Add(109378, "WW_001t23e", card =>
            {
                RequireEnchant(card, "WW_001t23e", CardClass.ROGUE, "Scorpion's Sting");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(0)) { UseScriptTag = true } };
            });
            // [WW_001t25e] 艾泽里特弱势 (Azerite Deficiency) — Health lowered (enemy hero -10).
            Add(104995, AzeriteDeficiencyId, card =>
            {
                RequireEnchant(card, AzeriteDeficiencyId, CardClass.WARLOCK, "Azerite Deficiency");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(-10)) };
            });
            // [WW_001t25e2] 艾泽里特强势 (Azerite Strength) — Health increased (caster's hero +10).
            Add(105093, AzeriteStrengthId, card =>
            {
                RequireEnchant(card, AzeriteStrengthId, CardClass.WARLOCK, "Azerite Strength");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(10)) };
            });
            // [WW_001t26e] 艾泽里特之魂 (Azerite Soul) — +2/+2, Reborn and Lifesteal.
            Add(109436, AzeriteSoulId, card =>
            {
                RequireEnchant(card, AzeriteSoulId, CardClass.DEATHKNIGHT, "Azerite Soul");
                card.Power = new Power
                {
                    Enchant = new Enchant(new IEffect[]
                    {
                        Effects.Attack_N(2), Effects.Health_N(2), Effects.Lifesteal,
                        new Effect(GameTag.REBORN, EffectOperator.SET, 1)
                    })
                };
            });
            // [WW_324e] 白骨堆 — "After you Excavate, summon a Pile of Bones again." Player-scoped pending actor:
            // retained even without presentation history (RetainEnchantmentActor) so ExcavateRules' hook can consume it.
            Add(99960, PileOfBonesPendingId, card =>
            {
                RequireEnchant(card, PileOfBonesPendingId, CardClass.DEATHKNIGHT, "Pile of Bones");
                card.Power = new Power { RetainEnchantmentActor = true };
            });
            // [WW_356e] 魔牛苦寒 (Ox Chill) — one-turn actor for "your next card this turn costs (7) less"; the live
            // discount lives on the controller's one-use CostRules rule, this actor is attached for display/retirement.
            Add(104459, OxChillId, card =>
            {
                RequireEnchant(card, OxChillId, CardClass.DEATHKNIGHT, "Ox Chill");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "WW_356e", "printed one-turn effect tag");
                card.Power = new Power();
            });
            // [WW_375e] 偃息 (Slumbering) — the printed 6-turn Dormant timer enchantment (tag 451 = 6).
            Add(103568, "WW_375e", card =>
            {
                RequireEnchant(card, "WW_375e", CardClass.WARRIOR, "Slumbering");
                Require(card[(GameTag)451] == 6 && card[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] == 1,
                    "WW_375e", "6-turn Dormant condition enchantment");
                card.Power = new Power();
            });
            // [WW_375e2] Slagging — hidden while-dormant listener attached by DormantRules.Make; the Excavate wake-up
            // acceleration (2 turns) is applied by OnExcavated through DormantRules.Accelerate.
            Add(103569, "WW_375e2", card =>
            {
                RequireEnchant(card, "WW_375e2", CardClass.WARRIOR, "Slagging");
                Require(card[GameTag.ENCHANTMENT_INVISIBLE] == 1, "WW_375e2", "hidden while-dormant listener");
                card.Power = new Power();
            });
            // [DEEP_999t4e] 艾泽里特耀光 (Azerite Sheen) — +3/+3.
            Add(104582, "DEEP_999t4e", card =>
            {
                RequireEnchant(card, "DEEP_999t4e", CardClass.PALADIN, "Azerite Sheen");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });
            // [DEEP_999t5e] 艾泽里特幽光 (Azerite Shimmer) — "Mana cost adjusted." Script-tag value is the preserved
            // original Cost assigned to a transformed hand/deck minion.
            Add(109427, AzeriteShimmerId, card =>
            {
                RequireEnchant(card, AzeriteShimmerId, CardClass.NEUTRAL, "Azerite Shimmer");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };
            });
        }

        // ================================================================ Excavate handlers

        private static void ExcavateOnce(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
            => ExcavateRules.Excavate(g, c, s);

        private static void SkeletonCrew(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
            => ExcavateRules.Excavate(g, c, s, costsZero: true);

        // WW_417: Battlecry always Excavates; while Quickdraw is active (entered hand this turn) the Quickdraw
        // keyword adds one more Excavate. Brann repeats the printed Battlecry, not the Quickdraw keyword, so the
        // private hand-entry marker is spent after the first extra Excavate and the repeat only pays the Battlecry.
        private static void DrillyBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            ExcavateRules.Excavate(g, c, s);
            if (g.State != State.RUNNING || !(s is IPlayable self) || !QuickdrawRules.IsActive(self)) return;
            ExcavateRules.Excavate(g, c, s);
            self.NativeTags.Remove(QuickdrawRules.EnteredHandTurn);
        }

        // WW_324: each death arms one pending "after you Excavate, summon a Pile of Bones again" respawn. The count
        // lives on the controller (ExcavateRules.PendingPileOfBones) so it persists through cloning/canonical state and
        // does not depend on presentation history; the official WW_324e actor is attached for display/cleanup.
        private static void PileOfBonesDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is IPlayable source)) return;
            c[ExcavateRules.PendingPileOfBones] = checked(c[ExcavateRules.PendingPileOfBones] + 1);
            Enchantment.GetInstance(c, source, c, Cards.FromId(PileOfBonesPendingId));
        }

        // Runs after every Excavate (ExcavateRules.Excavate -> WildEffectHooks.Excavated).
        private static void OnExcavated(Game game, Controller controller, IEntity source, int tier, IPlayable treasure)
        {
            // Pile of Bones: consume every pending respawn and summon one fresh 2/1 Pile of Bones per death.
            // A full board consumes the pending triggers without a summon (the summon simply fails).
            int pending = ExcavateRules.PendingPileOfBonesCount(controller);
            if (pending > 0)
            {
                controller[ExcavateRules.PendingPileOfBones] = 0;
                Card pendingActor = Cards.FromId(PileOfBonesPendingId);
                if (controller.AppliedEnchantments != null)
                {
                    foreach (Enchantment actor in controller.AppliedEnchantments.Where(e => e != null && e.Card != null
                        && e.Card.IsSameCardAs(pendingActor)).ToArray())
                        actor.Remove();
                }
                for (int i = 0; i < pending; i++)
                {
                    if (controller.BoardZone.IsFull) continue;
                    var bones = (Minion)Entity.FromCard(controller, Cards.FromId("WW_324"),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0 });
                    Generic.SummonBlock(game, bones, -1, source);
                }
            }

            // WW_375 Slagmaw the Slumbering: "Excavating awakens it 2 turns sooner." Each dormant Slagmaw of the
            // excavating controller loses 2 remaining turns; reaching 0 awakens it immediately through DormantRules.
            Card slagmaw = Cards.FromId(SlagmawId);
            // untouchable-ok: Slagmaw is itself an Untouchable Dormant sleeper; the awaken acceleration must reach it.
            foreach (Minion sleeper in controller.BoardZone.Slots.OfType<Minion>().ToArray())
                // untouchable-ok: Slagmaw is itself an Untouchable Dormant sleeper; the awaken acceleration must reach it.
                if (sleeper.Card.IsSameCardAs(slagmaw) && sleeper.IsDormant)
                    DormantRules.Accelerate(sleeper, 2);
        }

        // ================================================================ Collectible handlers

        // WW_009: Freeze the chosen enemy (hero or minion), then Excavate.
        private static void Cryopreservation(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is ICharacter) ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, t, stack);
            ExcavateRules.Excavate(g, c, s);
        }

        // WW_334: Gain 6 Armor, then Excavate.
        private static void ReinforcedPlating(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new ArmorTask(6).Process(g, c, s, t, stack);
            ExcavateRules.Excavate(g, c, s);
        }

        // WW_349: Brawl over all living interactive minions on both sides. With two Excavates completed this game the
        // Brawler itself is the survivor; otherwise a random survivor is chosen (CombatRules.BrawlSurvivor).
        private static void BadlandsBrawler(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Minion[] minions = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (minions.Length == 0) return;
            if (g.History) g.PowerHistory.TargetRange(minions.Select(m => m.Id));
            Minion survivor = ExcavateRules.HasExcavatedTwice(c) && s is Minion brawler && minions.Contains(brawler)
                ? brawler
                : CombatRules.BrawlSurvivor(g, minions);
            foreach (Minion minion in minions)
            {
                if (minion == survivor || minion.IsDead || minion.ToBeDestroyed) continue;
                DeathContextRules.RecordDestroy(minion, (IPlayable)s);
                minion.Destroy();
            }
        }

        // WW_352: Deal $3 damage to the chosen character (Spell Damage applies), then Excavate unconditionally.
        private static void ReapWhatYouSow(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is ICharacter) new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
            ExcavateRules.Excavate(g, c, s);
        }

        // WW_356: with two Excavates completed, the next card this turn costs (7) less: a one-use controller cost
        // rule expiring at the end of the turn, anchored to the official one-turn WW_356e actor.
        private static void HarrowingOx(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!ExcavateRules.HasExcavatedTwice(c) || !(s is IPlayable source)) return;
            var actor = Enchantment.GetInstance(c, source, c, Cards.FromId(OxChillId));
            CostRules.AddNextCardRule(c, reduction: 7, expiryTurn: g.Turn, enchantmentId: actor.Id);
        }

        // WW_378: Deal $1 damage to the chosen minion; only a lethal hit (marked before the death phase; a Divine
        // Shield or surviving target is not lethal) Excavates.
        private static void Smokestack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.IsDead || victim.ToBeDestroyed) return;
            new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(g, c, s, victim, stack);
            if (victim.IsDead || victim.ToBeDestroyed)
                ExcavateRules.Excavate(g, c, s);
        }

        // WW_380: Destroy the damaged enemy minion, then Excavate.
        private static void BlastCharge(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion victim && !victim.IsDead && !victim.ToBeDestroyed)
                new DestroyTask(EntityType.TARGET).Process(g, c, s, t, stack);
            ExcavateRules.Excavate(g, c, s);
        }

        // WW_413: with two Excavates completed, destroy the chosen enemy minion; otherwise no effect.
        private static void AntiqueFlinger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!ExcavateRules.HasExcavatedTwice(c)) return;
            if (t is Minion victim && !victim.IsDead && !victim.ToBeDestroyed)
                new DestroyTask(EntityType.TARGET).Process(g, c, s, t, stack);
        }

        // WW_426: Excavate, then 1 damage to a random enemy (hero or minion) for each card in hand at that point.
        private static void BlastmageMiner(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            ExcavateRules.Excavate(g, c, s);
            int hits = c.HandZone.Count;
            for (int i = 0; i < hits && g.State == State.RUNNING; i++)
            {
                var enemies = new List<ICharacter>();
                Hero hero = c.Opponent.Hero;
                if (hero != null && !hero.IsDead && !hero.ToBeDestroyed) enemies.Add(hero);
                foreach (Minion m in c.Opponent.BoardZone.Interactable)
                    if (!m.IsDead && !m.ToBeDestroyed) enemies.Add(m);
                if (enemies.Count == 0) break;
                ICharacter victim = enemies.Count == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Count)];
                if (enemies.Count > 1) g.OnRandomHappened(true);
                new DamageTask(1, EntityType.TARGET).Process(g, c, s, victim, stack);
                g.DeathProcessingAndAuraUpdate();
            }
        }

        // WW_432: with two Excavates completed, cast two random Mage Secrets (not already active for this player and
        // not already picked by this Battlecry), one at a time through PlayTask.
        private static void ReliquaryResearcher(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!ExcavateRules.HasExcavatedTwice(c)) return;
            IReadOnlyList<Card> pool = RandomCardTask.GetCardList(s, CardType.SPELL, CardClass.MAGE,
                gameTagFilter: new[] { GameTag.SECRET }, controller: c);
            var picked = new List<int>();
            for (int i = 0; i < 2 && g.State == State.RUNNING; i++)
            {
                Card[] eligible = pool.Where(card => !picked.Contains(card.Identity) && !c.SecretZone.HasSameCard(card)).ToArray();
                if (eligible.Length == 0) break;
                Card chosen = eligible.Length == 1 ? eligible[0] : eligible[g.Random.Next(eligible.Length)];
                if (eligible.Length > 1) g.OnRandomHappened(true);
                picked.Add(chosen.Identity);
                var secret = Entity.FromCard(c, chosen, new EntityData
                {
                    [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id
                });
                new PlayTask(PlayType.SPELL, true).Process(g, c, s, null, new TaskStack { Playables = new[] { secret } });
            }
        }

        // WW_437: with two Excavates completed, summon six 3/3 Rush Tram Cars (WW_437t); board space caps the summons.
        private static void TramConductorGerry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (ExcavateRules.HasExcavatedTwice(c))
                new SummonTask(TramCarId, 6).Process(g, c, s, t, stack);
        }

        // DEEP_007: with two Excavates completed, transform every living enemy minion into a 1/1 Murloc
        // (鱼人宝宝 Murloc Tinyfin, engine printing LOEA10_3; the official 37.2 catalog references CORE_LOEA10_3 dbf 69723).
        private static void SirFinleyTheIntrepid(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!ExcavateRules.HasExcavatedTwice(c)) return;
            foreach (Minion enemy in c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray())
                new TransformTask(MurlocTinyfinId, EntityType.TARGET, clearNativeKeywords: true).Process(g, c, s, enemy, stack);
        }

        // DEEP_009: Deal $8 damage (Spell Damage applies) to the chosen minion, then Excavate unconditionally.
        private static void DiggingStraightDown(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is ICharacter) new DamageTask(8, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
            ExcavateRules.Excavate(g, c, s);
        }

        // DEEP_018: Give the chosen minion Divine Shield, then Excavate.
        private static void Shroomscavate(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion) ComplexTask.DivineShield(EntityType.TARGET).Process(g, c, s, t, stack);
            ExcavateRules.Excavate(g, c, s);
        }

        // DEEP_033: Randomly gain two Bonus Effects, then Excavate. The Battlecry repeats both clauses under Brann.
        private static void FossilizedKaleidosaur(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is Minion me) BonusEffects.GiveRandom(me, (IPlayable)s, 2);
            ExcavateRules.Excavate(g, c, s);
        }

        // ================================================================ Treasure handlers

        // WW_001t3 / WW_001t9 / WW_001t14: Discover a card of exactly <cost> from the implemented match pool; the
        // chosen card enters hand and receives WW_001t14e (its Cost becomes (0)). Three distinct offers.
        private static void DiscoverCostCardZero(Game g, Controller c, IEntity s, TaskStack stack, int cost)
        {
            Card[] pool = RandomCardTask.GetCardList(s, CardType.INVALID, controller: c).Where(card => card.Cost == cost).ToArray();
            if (pool.Length == 0) return;
            Card[] offers = pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
            if (offers.Length == 0) return;
            new EffectContext(g, c.Id, s.Id, stack: stack).Discover(offers, ChoiceAction.HAND,
                afterChoose: new AddEnchantmentTask(AzeriteGlowId, EntityType.TARGET));
        }

        // DEEP_999t1: Give the friendly minion +2/+2 (DEEP_999t1e), then deal $2 damage to a random enemy minion.
        // WW_001t2: Restore #3 Health (the "#" value scales with Spell Damage through SpellDamageRules.Amount), then
        // draw a card. Any character may be the healing target.
        private static void WaterSource(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int heal = SpellDamageRules.Amount((IPlayable)s, 3);
            new HealTask(Math.Max(1, heal), EntityType.TARGET).Process(g, c, s, t, stack);
            new DrawTask(1).Process(g, c, s, t, stack);
        }

        private static void Heartblossom(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion ally) || ally.IsDead || ally.ToBeDestroyed || ally.Controller != c || ally.Zone != c.BoardZone) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId(HeartblossomBuffId), (IPlayable)s, ally);
            Minion[] enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (enemies.Length == 0) return;
            Minion victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
            if (enemies.Length > 1) g.OnRandomHappened(true);
            new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, victim, stack);
        }

        // WW_001t5: Deal $3 damage to the chosen minion and to the enemy hero; Spell Damage applies to both.
        private static void FallingStalactite(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is ICharacter) new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
            if (g.State != State.RUNNING) return;
            new DamageTask(3, EntityType.OP_HERO, spellDmg: true).Process(g, c, s, t, stack);
        }

        // WW_001t7: Return the chosen enemy minion to its controller's hand (a full hand destroys it).
        private static void Canary(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion enemy && enemy.Zone == c.Opponent.BoardZone && !enemy.IsDead && !enemy.ToBeDestroyed)
                Generic.ReturnToHandFromEffect((IPlayable)s, enemy);
        }

        // WW_001t8: Give the chosen minion and its adjacent minions +1/+2 (WW_001t8e). IncludeAdjacentTask with
        // includeCentre skips untouchable neighbours, matching the engine's adjacency helper.
        private static void GlowingGlyph(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion centre) || centre.IsDead || centre.ToBeDestroyed || centre.Zone != centre.Controller.BoardZone) return;
            var adjacent = new TaskStack();
            new IncludeAdjacentTask(EntityType.TARGET, includeCentre: true).Process(g, c, s, centre, adjacent);
            foreach (Minion minion in (adjacent.Playables ?? new List<IPlayable>()).OfType<Minion>()
                .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray())
                Generic.AddEnchantmentBlock(g, Cards.FromId(GlowingGlyphBuffId), (IPlayable)s, minion);
        }

        // WW_001t11: Change the chosen minion's stats to 6/7 (WW_001t11e Good Stats).
        private static void OgrefistBoulder(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion minion && !minion.IsDead && !minion.ToBeDestroyed && minion.Zone == minion.Controller.BoardZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId(GoodStatsId), (IPlayable)s, minion);
        }

        // WW_001t23: Get 4 random spells; each receives WW_001t23e reducing its Cost by 1 per Excavate this game,
        // floored at (1): the script-tag reduction is min(Excavates, current Cost - 1).
        private static void AzeriteScorpion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] pool = RandomCardTask.GetCardList(s, CardType.SPELL, controller: c).ToArray();
            if (pool.Length == 0) return;
            int excavated = ExcavateRules.Count(c);
            for (int i = 0; i < 4; i++)
            {
                Card chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                if (pool.Length > 1) g.OnRandomHappened(true);
                var spell = Entity.FromCard(c, chosen, new EntityData
                {
                    [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id
                });
                Generic.AddHandPhase.Invoke(c, spell);
                if (spell.Zone != c.HandZone) continue;
                int reduction = Math.Max(0, Math.Min(excavated, spell.Cost - 1));
                Generic.AddEnchantmentBlock(g, Cards.FromId(ScorpionStingId), (IPlayable)s, spell, reduction);
            }
        }

        // WW_001t24: Get a random Titan, its Cost becomes (1). Titans are always excluded from generic random pools,
        // so this explicit "random Titan" rolls over the implemented, Wild-admitted collectible Titan definitions.
        private static void AzeriteHawk(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] pool = Cards.All
                .Where(card => card != null && card.Collectible && card.Implemented && card[(GameTag)TitanTag] == 1
                    && WildCatalog.IsConstructed(card.Id))
                .GroupBy(card => card.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(card => card.AssetId).ToArray();
            if (pool.Length == 0) return;
            Card chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
            if (pool.Length > 1) g.OnRandomHappened(true);
            var titan = Entity.FromCard(c, chosen, new EntityData
            {
                [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            Generic.AddHandPhase.Invoke(c, titan);
            if (titan.Zone == c.HandZone) titan.Cost = 1;
        }

        // WW_001t25: Your hero steals 10 Health from the enemy hero: decrement the enemy hero's Health by 10
        // (WW_001t25e Azerite Deficiency; a hero depleted to 0 dies through HealthLossRules) and increment
        // the caster's hero's Health by 10 (WW_001t25e2 Azerite Strength).
        private static void AzeriteSnake(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var source = (IPlayable)s;
            Hero enemyHero = c.Opponent.Hero;
            if (enemyHero != null && !enemyHero.IsDead && !enemyHero.ToBeDestroyed)
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId(AzeriteDeficiencyId), source, enemyHero);
                HealthLossRules.MarkIfDepleted(enemyHero);
            }
            if (g.State != State.RUNNING) return;
            Hero ownHero = c.Hero;
            if (ownHero != null && !ownHero.IsDead && !ownHero.ToBeDestroyed)
                Generic.AddEnchantmentBlock(g, Cards.FromId(AzeriteStrengthId), source, ownHero);
        }

        // WW_001t26: Resurrect the friendly minion with the highest printed Cost that died this game (uniform random
        // among ties), then give it +2/+2, Reborn and Lifesteal (WW_001t26e Azerite Soul). Mirrors CORE_CATA_002.
        private static void AzeriteRat(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var deaths = g.HistoryFacts.Query.Deaths().Where(f => f.ControllerId == c.Id).ToArray();
            if (deaths.Length == 0) return;
            int cost = deaths.Max(f => f.Definition.ReadDefinition().Cost);
            var tied = deaths.Where(f => f.Definition.ReadDefinition().Cost == cost).ToArray();
            var death = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
            if (tied.Length > 1) g.OnRandomHappened(true);
            var definition = death.Definition.Materialize();
            var minion = (Minion)Entity.FromCard(c, definition);
            HeraldRules.PreserveTier(death, minion);
            Generic.SummonBlock(g, minion, -1, s);
            if (minion.Zone == c.BoardZone)
            {
                minion[GameTag.HAS_BEEN_REBORN] = 0;
                Generic.AddEnchantmentBlock(g, Cards.FromId(AzeriteSoulId), (IPlayable)s, minion);
            }
        }

        // WW_001t27: Discover two 8-Cost minions and summon them. Two sequential three-offer Discovers over the
        // implemented match pool's exact-Cost minions; each pick is summoned by ChoiceAction.SUMMON.
        private static void AzeriteOx(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] pool = RandomCardTask.GetCardList(s, CardType.MINION, controller: c).Where(card => card.Cost == 8).ToArray();
            if (pool.Length == 0) return;
            for (int i = 0; i < 2; i++)
            {
                Card[] offers = pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
                if (offers.Length == 0) break;
                if (!new EffectContext(g, c.Id, s.Id, stack: stack).Discover(offers, ChoiceAction.SUMMON)) break;
            }
        }

        // DEEP_999t4: Give all other friendly minions in hand, deck and battlefield +3/+3 (DEEP_999t4e Azerite Sheen).
        // The Dragon itself is excluded; same zone traversal as SCH_609 Survival of the Fittest.
        private static void AzeriteDragon(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (Minion minion in c.HandZone.Concat(c.DeckZone).Concat(c.BoardZone.GetAll()).OfType<Minion>()
                .Where(m => m.Id != s.Id).ToArray())
                Generic.AddEnchantmentBlock(g, Cards.FromId(AzeriteSheenId), (IPlayable)s, minion);
        }

        // DEEP_999t5: Transform all your other minions in hand, deck and battlefield into random minions that cost
        // (3) more than their current Cost. Hand and deck cards keep their original Cost through DEEP_999t5e.
        private static void AzeriteMurloc(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] pool = RandomCardTask.GetCardList(s, CardType.MINION, controller: c).ToArray();
            if (pool.Length == 0) return;
            var source = (IPlayable)s;
            var enchant = Cards.FromId(AzeriteShimmerId);
            Minion[] board = c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed && m.Id != s.Id).ToArray();
            Minion[] hand = c.HandZone.OfType<Minion>().ToArray();
            Minion[] deck = c.DeckZone.OfType<Minion>().ToArray();
            foreach (Minion minion in board)
            {
                int originalCost = minion.Cost;
                Card[] eligible = pool.Where(card => card.Cost == originalCost + 3 && !GenerationBans.IsColossal(card)).ToArray();
                if (eligible.Length == 0) continue;
                Card chosen = eligible.Length == 1 ? eligible[0] : eligible[g.Random.Next(eligible.Length)];
                if (eligible.Length > 1) g.OnRandomHappened(true);
                new TransformTask(chosen.Id, EntityType.TARGET, clearNativeKeywords: true).Process(g, c, s, minion, stack);
            }
            foreach (Minion card in hand.Concat(deck))
            {
                int originalCost = card.Cost;
                Card[] eligible = pool.Where(candidate => candidate.Cost == originalCost + 3).ToArray();
                if (eligible.Length == 0) continue;
                Card chosen = eligible.Length == 1 ? eligible[0] : eligible[g.Random.Next(eligible.Length)];
                if (eligible.Length > 1) g.OnRandomHappened(true);
                IPlayable transformed = Generic.ChangeEntityBlock(c, card, chosen, true);
                Generic.AddEnchantmentBlock(g, enchant, source, transformed, originalCost);
            }
        }

        // ================================================================ DEEP_999t3 World Pillar Fragment
        // Same Discover-and-summon shape as Maruut Stonebinder (DEEP_037): three random implemented Elemental minions;
        // the chosen offer is summoned and the two rejected offers are added from setaside to the caster's hand.

        private static Card[] WorldPillarOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            Card[] pool = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.ELEMENTAL, controller: controller).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        private static void WorldPillarPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var rejected = controller.SetasideZone.Where(p => !ReferenceEquals(p, chosen) && p.Card.Type == CardType.MINION &&
                p.Card.IsRace(Race.ELEMENTAL) && p[GameTag.CREATOR] == source.Id).ToArray();
            if (rejected.Length == 0)
                rejected = controller.SetasideZone.Where(p => !ReferenceEquals(p, chosen) && p.Card.Type == CardType.MINION &&
                    p.Card.IsRace(Race.ELEMENTAL)).ToArray();
            controller.SetasideZone.Remove(chosen);
            if (chosen is Minion summon && !controller.BoardZone.IsFull)
                Generic.SummonBlock(game, summon, -1, source);
            foreach (var other in rejected)
            {
                controller.SetasideZone.Remove(other);
                Generic.AddHandPhase.Invoke(controller, other);
            }
        }

        // ================================================================ printed data assertions

        private static void Expect(Card card, string id, CardType type, int cost, CardClass cardClass, Rarity rarity,
            int attack = -1, int health = -1)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost || card.Class != cardClass ||
                card.Rarity != rarity || (int)card.Set != WildWest ||
                (attack >= 0 && card.ATK != attack) || (health >= 0 && card.Health != health))
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void Treasure(Card card, string id, CardType type, int cost, CardClass cardClass, Rarity rarity,
            int attack = -1, int health = -1)
        {
            Expect(card, id, type, cost, cardClass, rarity, attack, health);
            Require(!card.Collectible && card[(GameTag)ExcavateRules.TreasureTagId] == 1, id, "non-collectible Excavation Treasure (tag 2823 = 1)");
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != WildWest || card.Collectible)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
