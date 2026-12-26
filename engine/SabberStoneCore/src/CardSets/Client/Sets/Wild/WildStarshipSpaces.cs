using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// THE_GREAT_DARK_BEYOND (set 1935, SPACE) Starship expansion: the remaining collectible Starship / launch
    /// support cards, their upgraded forms, tokens and printed support enchantments.
    ///
    /// Launch cost discounts ("Your next Starship launch costs (2) less"):
    ///  - SC_401 SCV (1-mana 1/3 multi-class Mech Terran): Battlecry: next launch costs (2) less.
    ///  - SC_404 Salvage the Bunker (3-mana Paladin Terran spell): summon two 2/2 Taunt Marines (SC_403t); next launch
    ///    costs (2) less.
    ///  - SC_407 Lock On (1-mana Shaman Terran spell): set a minion's Health to 1; next launch costs (2) less.
    ///  - SC_411 Concussive Shells (1-mana Warrior Terran spell): deal 2 damage, gain 2 Armor; next launch costs (2) less.
    ///    All four feed StarshipRules.ReduceNextLaunch: controller-scoped, additive, persists across turns, floored at 0
    ///    and consumed as a whole by the next launch (StarshipRules.LaunchCost / CanLaunch / Launch).
    ///
    /// Launch-trigger Starship Pieces:
    ///  - SC_406 Yamato Cannon (4-mana 3/3 Warrior Mech): Battlecry: Destroy a random enemy minion. Also triggers on launch.
    ///  - SC_409 Missile Pod (2-mana 1/3 Shaman Mech): Battlecry: Deal 1 damage to all enemies. Also triggers on launch.
    ///  - GDB_466 The Gravitational Displacer (5-mana 5/4 Rogue Legendary): When this is launched, summon a copy of the
    ///    Starship. The copy is a fresh launched Starship entity built from the same ledger (a full board blocks it).
    ///    The on-launch effects of a multi-piece Starship resolve in a random order (Patch 32.2.0), so the copy sees
    ///    whatever launch effects have already resolved on the original.
    ///
    /// Launch-effect tokens (SC_403 Starport / SC_410 Lift Off):
    ///  - SC_403 Starport (2-mana 2-Durability multi-class Terran Location): summon a random 2/1 Starship Piece with a
    ///    launch effect (Viking SC_403a, Liberator SC_403b, Raven SC_403c, Banshee SC_403d, Medivac SC_403f).
    ///  - SC_410 Lift Off (3-mana multi-class Terran spell): draw 2 Terran cards (printed tag 3458), then summon the same
    ///    random 2/1 Starship Piece.
    ///  - SC_403a Viking: on launch gain 5 Armor. SC_403b Liberator: on launch deal 2 damage to all enemy minions.
    ///    SC_403c Raven: on launch gain 2 random Bonus Effects (shared BonusEffects.GiveRandom). SC_403d Banshee: on launch
    ///    deal 3 damage to a random enemy. SC_403f Medivac: on launch summon two 2/2 Taunt Marines (SC_403t).
    ///
    /// Transform in hand ("Transforms if you launched a Starship this game", wiki mechanic tag "Transform in hand"):
    ///  - SC_413 Siege Tank -> SC_413t Siege Tank, Deployed; SC_414 Thor -> SC_414t Thor, Explosive Payload. The hand
    ///    refresh lives in WildStarshipPaladin.RefreshHand next to Hellion -> Hellbat.
    ///  - SC_413: Battlecry: Deal 10 damage to a random enemy minion. SC_413t: same, excess damage hits the enemy hero.
    ///  - SC_414: Battlecry: Deal 5 damage (targeted character). SC_414t: Deal 5 damage, then repeat at a random enemy
    ///    for each Starship its controller launched this game (launch count; relaunch by SC_400 does not count).
    ///
    /// Other Starship-condition cards:
    ///  - SC_408 Ghost (4-mana 6/2 multi-class Terran with Stealth): Battlecry: If you're building a Starship, destroy
    ///    the lowest-Cost card in your opponent's hand (random among tied cheapest).
    ///  - GDB_856 Exarch Othaar (3-mana 3/3 Druid Legendary Draenei): Battlecry: If you're building a Starship, get 3
    ///    different Arcane spells and reduce their Costs by (2) (collectible implemented Arcane spells across classes).
    ///  - GDB_102 Starship Schematic (1-mana Rogue Rare spell): Discover a Starship Piece from another class. It costs
    ///    (1) less. Offers are implemented collectible Starship Pieces whose class is neither Rogue nor Neutral.
    ///  - GDB_340 Star Vulpera (5-mana 4/5 Neutral Epic Vulpera with Tradeable): Battlecry: Destroy an enemy Starship or
    ///    Starship Piece. Targeted: an enemy waiting Permanent Starship, a launched Starship minion, or an enemy
    ///    Starship Piece minion. The waiting Permanent is specifically targetable by this card (see Card.TargetingRequirements).
    ///  - GDB_103 Sha'tari Cloakfield (2-mana 1/4 Druid Starship Piece): Elusive. Your first spell each turn costs
    ///    (1) less. The aura is a Restless HAND ReduceCost(1) gated on no spell played this turn (VAC_435 precedent);
    ///    as a launched Starship the piece re-attaches its printed GDB_103e2 "Cloaked" aura via OnInherit.
    ///  - GDB_107 Specimen Claw (3-mana 2/6 Hunter Starship Piece): After your opponent plays a minion, attack it
    ///    (forced AttackTask; AV_238 Gankster precedent). Inherited by a launched Starship through GDB_107e.
    ///
    /// Hero card:
    ///  - SC_400 Jim Raynor (7-mana 30-Health Paladin/Shaman/Warrior Legendary Terran hero, 5 Armor):
    ///    Battlecry: Relaunch every Starship that you launched this game. StarshipRules records each launched ship's
    ///    printed piece ledger in private controller tags (independent of the entity, so it survives the ship's death);
    ///    the Battlecry rebuilds each recorded ship as a fresh launched Starship (combined stats, keywords, inherited
    ///    effects and "when launched" triggers again) while the board has room. Relaunching is free and does not raise
    ///    the launch count (wiki: relaunch does not upgrade Thor, only launches by the player or The Exodar do).
    ///  - SC_400p Stimpack (2-mana hero power): Summon a 2/2 Marine with Taunt. Give your Terran minions +2 Attack
    ///    permanently (printed SC_400e +2 Attack enchantment; the freshly summoned Marine is Terran and is included).
    ///  - SC_400e Stimpack Boost: printed +2 Attack enchantment.
    ///
    /// Runtime proofs: tests/engine-proof/StarshipExpansionProof.cs (`--starship-expansion-only`). Existing Starship
    /// behaviour stays in StarshipRules / WildStarshipPaladin and tests/engine-proof/StarshipBatchProof.cs.
    /// </summary>
    internal static class WildStarshipSpaces
    {
        private const int Space = 1935;
        private const int TerranMultiClass = 656;
        private const GameTag TerranTag = (GameTag)3458;
        private const GameTag ElusiveTag = (GameTag)1211;

        // SC_403/SC_410: the five printed 2/1 Starship Piece tokens with a "when launched" effect.
        private static readonly string[] StarportPieces = { "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f" };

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

            // ================================================================ Launch discounts

            // [SC_401] SCV - 1-mana 1/3 multi-class Mech Terran Rare:
            // Battlecry: Your next Starship launch costs (2) less.
            Add(112820, "SC_401", card =>
            {
                RequireBody(card, "SC_401", "SCV", CardType.MINION, 1, 1, 3, CardClass.INVALID, Rarity.RARE, collectible: true);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "SC_401", "Mech Battlecry body");
                RequireTerranMultiClass(card, "SC_401");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => StarshipRules.ReduceNextLaunch(c, 2))
                };
            });

            // [SC_404] Salvage the Bunker - 3-mana Paladin Common Terran spell:
            // Summon two 2/2 Marines with Taunt. Your next Starship launch costs (2) less.
            Add(112858, "SC_404", card =>
            {
                RequireBody(card, "SC_404", "Salvage the Bunker", CardType.SPELL, 3, 0, 0, CardClass.PALADIN, Rarity.COMMON, collectible: true);
                Require(card[TerranTag] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "SC_404", "Terran spell");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(SalvageTheBunker)
                };
            });

            // [SC_407] Lock On - 1-mana Shaman Common Terran spell:
            // Set a minion's Health to 1. Your next Starship launch costs (2) less.
            // "Set Health to 1" changes the current Health only (Keeneye Spotter / Hunter's Mark rule): the minion keeps
            // its maximum Health and can be healed back up. A minion already at 1 Health takes no change; the launch
            // discount still applies. Untouchable Permanents are not valid minion targets.
            Add(112876, "SC_407", card =>
            {
                RequireBody(card, "SC_407", "Lock On", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.COMMON, collectible: true);
                Require(card[TerranTag] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "SC_407", "Terran spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(LockOn) };
            });

            // [SC_411] Concussive Shells - 1-mana Warrior Common Terran spell:
            // Deal $2 damage and gain 2 Armor. Your next Starship launch costs (2) less.
            Add(113212, "SC_411", card =>
            {
                RequireBody(card, "SC_411", "Concussive Shells", CardType.SPELL, 1, 0, 0, CardClass.WARRIOR, Rarity.COMMON, collectible: true);
                Require(card[TerranTag] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "SC_411", "Terran spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(ConcussiveShells) };
            });

            // ================================================================ Launch-trigger Starship Pieces

            // [SC_406] Yamato Cannon - 4-mana 3/3 Warrior Mech Rare Starship Piece:
            // Battlecry: Destroy a random enemy minion. Also triggers on launch.
            Add(112873, "SC_406", card =>
            {
                RequireBody(card, "SC_406", "Yamato Cannon", CardType.MINION, 4, 3, 3, CardClass.WARRIOR, Rarity.RARE, collectible: true);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card[TerranTag] == 1 && StarshipRules.IsStarshipPiece(card), "SC_406", "Yamato Cannon Starship Piece body");
                card.Power = new Power { PowerTask = new CustomTask(YamatoCannon) };
            });

            // [SC_409] Missile Pod - 2-mana 1/3 Shaman Mech Common Starship Piece:
            // Battlecry: Deal 1 damage to all enemies. Also triggers on launch.
            Add(113209, "SC_409", card =>
            {
                RequireBody(card, "SC_409", "Missile Pod", CardType.MINION, 2, 1, 3, CardClass.SHAMAN, Rarity.COMMON, collectible: true);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card[TerranTag] == 1 && StarshipRules.IsStarshipPiece(card), "SC_409", "Missile Pod Starship Piece body");
                card.Power = new Power { PowerTask = new CustomTask(MissilePod) };
            });

            // [GDB_466] The Gravitational Displacer - 5-mana 5/4 Rogue Legendary Starship Piece:
            // When this is launched, summon a copy of the Starship.
            Add(111597, "GDB_466", card =>
            {
                RequireBody(card, "GDB_466", "The Gravitational Displacer", CardType.MINION, 5, 5, 4, CardClass.ROGUE, Rarity.LEGENDARY, collectible: true);
                Require(card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0 && StarshipRules.IsStarshipPiece(card),
                    "GDB_466", "launch-trigger Starship Piece body");
                card.Power = new Power();
            });

            // ================================================================ Starport / Lift Off pieces and tokens

            // [SC_403] Starport - 2-mana multi-class Terran Location (2 Durability):
            // Summon a 2/1 Starship Piece with an effect when launched.
            Add(112856, "SC_403", card =>
            {
                RequireBody(card, "SC_403", "Starport", CardType.LOCATION, 2, 0, 2, CardClass.INVALID, Rarity.COMMON, collectible: true);
                RequireTerranMultiClass(card, "SC_403");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.None,
                        Task = ComplexTask.Create(
                            new CustomTask(SummonStarportPiece),
                            new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                    }
                };
            });

            // [SC_403a] Viking - 1-mana 2/1 multi-class Terran Starship Piece token:
            // When this is launched, gain 5 Armor.
            AddStarportPiece(Add, 113237, "SC_403a", "Viking");

            // [SC_403b] Liberator - 1-mana 2/1 multi-class Terran Starship Piece token:
            // When this is launched, deal 2 damage to all enemy minions.
            AddStarportPiece(Add, 113240, "SC_403b", "Liberator");

            // [SC_403c] Raven - 1-mana 2/1 multi-class Terran Starship Piece token:
            // When this is launched, gain 2 random Bonus Effects.
            AddStarportPiece(Add, 113242, "SC_403c", "Raven");

            // [SC_403d] Banshee - 1-mana 2/1 multi-class Terran Starship Piece token:
            // When this is launched, deal 3 damage to a random enemy.
            AddStarportPiece(Add, 113244, "SC_403d", "Banshee");

            // [SC_403f] Medivac - 1-mana 2/1 multi-class Terran Starship Piece token:
            // When this is launched, summon two 2/2 Marines with Taunt.
            AddStarportPiece(Add, 113247, "SC_403f", "Medivac");

            // [SC_403t] Marine - 2-mana 2/2 multi-class Terran token with Taunt (Marine art; not a Starship Piece).
            Add(112861, "SC_403t", card =>
            {
                RequireBody(card, "SC_403t", "Marine", CardType.MINION, 2, 2, 2, CardClass.INVALID, Rarity.INVALID, collectible: false);
                Require(card.Taunt && card[TerranTag] == 1 && !StarshipRules.IsStarshipPiece(card) && card[GameTag.BATTLECRY] == 0,
                    "SC_403t", "Terran Taunt Marine token");
                RequireTerranMultiClass(card, "SC_403t");
                card.Power = new Power();
            });

            // [SC_410] Lift Off - 3-mana multi-class Terran Common spell:
            // Draw 2 Terran cards. Summon a 2/1 Starship Piece with an effect when launched.
            Add(113211, "SC_410", card =>
            {
                RequireBody(card, "SC_410", "Lift Off", CardType.SPELL, 3, 0, 0, CardClass.INVALID, Rarity.COMMON, collectible: true);
                RequireTerranMultiClass(card, "SC_410");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.DrawFromDeck(2, new SelfCondition(p => p.Card[TerranTag] == 1)),
                        new CustomTask(SummonStarportPiece))
                };
            });

            // ================================================================ Transform-in-hand cards: Siege Tank / Thor

            // [SC_413] Siege Tank - 5-mana 5/5 Shaman Mech Rare Terran:
            // Battlecry: Deal 10 damage to a random enemy minion. (Transforms if you launched a Starship this game.)
            Add(113864, "SC_413", card =>
            {
                RequireBody(card, "SC_413", "Siege Tank", CardType.MINION, 5, 5, 5, CardClass.SHAMAN, Rarity.RARE, collectible: true);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[TerranTag] == 1,
                    "SC_413", "Mech Battlecry Siege Tank body");
                card.Power = new Power { PowerTask = new CustomTask(SiegeTank) };
            });
            // [SC_413t] Siege Tank, Deployed - 5-mana 5/5 Shaman Mech Rare token:
            // Battlecry: Deal 10 damage to a random enemy minion. Excess damage hits the enemy hero.
            Add(113865, "SC_413t", card =>
            {
                RequireBody(card, "SC_413t", "Siege Tank, Deployed", CardType.MINION, 5, 5, 5, CardClass.SHAMAN, Rarity.RARE, collectible: false);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[TerranTag] == 1
                    && !StarshipRules.IsStarshipPiece(card), "SC_413t", "deployed Siege Tank token");
                card.Power = new Power { PowerTask = new CustomTask(SiegeTankDeployed) };
            });

            // [SC_414] Thor - 8-mana 8/8 Warrior Mech Rare Terran:
            // Battlecry: Deal 5 damage. (Transforms if you launched a Starship this game.)
            Add(113869, "SC_414", card =>
            {
                RequireBody(card, "SC_414", "Thor", CardType.MINION, 8, 8, 8, CardClass.WARRIOR, Rarity.RARE, collectible: true);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[TerranTag] == 1,
                    "SC_414", "Mech Battlecry Thor body");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(Thor) };
            });
            // [SC_414t] Thor, Explosive Payload - 8-mana 8/8 Warrior Mech Rare token:
            // Battlecry: Deal 5 damage. Repeat at a random enemy for each Starship you've launched this game.
            Add(113871, "SC_414t", card =>
            {
                RequireBody(card, "SC_414t", "Thor, Explosive Payload", CardType.MINION, 8, 8, 8, CardClass.WARRIOR, Rarity.RARE, collectible: false);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[TerranTag] == 1
                    && !StarshipRules.IsStarshipPiece(card), "SC_414t", "explosive-payload Thor token");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(ThorExplosivePayload) };
            });

            // ================================================================ Starship-condition cards

            // [SC_400] Jim Raynor - 7-mana 30-Health multi-class Terran Legendary hero, 5 Armor:
            // Battlecry: Relaunch every Starship that you launched this game.
            Add(112815, "SC_400", card =>
            {
                RequireHero(card, "SC_400", 7, 30, 5);
                Require(card[GameTag.BATTLECRY] == 1 && card[TerranTag] == 1 && card[GameTag.HERO_POWER] == 112818,
                    "SC_400", "Terran Battlecry hero with the Stimpack hero power");
                card.Power = new Power { PowerTask = new CustomTask(JimRaynor) };
            });
            // [SC_400p] Stimpack - 2-mana multi-class hero power:
            // Summon a 2/2 Marine with Taunt. Give your Terran minions +2 Attack.
            Add(112818, "SC_400p", card =>
            {
                Require(card.Id == "SC_400p" && card.Type == CardType.HERO_POWER && card.Cost == 2 && card.Rarity == Rarity.INVALID &&
                    (int)card.Set == Space && card.Class == CardClass.INVALID && card[(GameTag)476] == TerranMultiClass && !card.Collectible,
                    "SC_400p", "hero power card");
                card.Power = new Power { PowerTask = new CustomTask(Stimpack) };
            });
            // [SC_400e] Stimpack Boost - +2 Attack.
            Add(112816, "SC_400e", card =>
            {
                RequireEnchant(card, "SC_400e", CardClass.NEUTRAL, "Stimpack Boost", "+2 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });

            // [SC_408] Ghost - 4-mana 6/2 multi-class Terran Common with Stealth:
            // Battlecry: If you're building a Starship, destroy the lowest-Cost card in your opponent's hand.
            Add(112912, "SC_408", card =>
            {
                RequireBody(card, "SC_408", "Ghost", CardType.MINION, 4, 6, 2, CardClass.INVALID, Rarity.COMMON, collectible: true);
                Require(card[GameTag.STEALTH] == 1 && card[GameTag.BATTLECRY] == 1 && card[TerranTag] == 1,
                    "SC_408", "Stealth Battlecry Terran Ghost");
                RequireTerranMultiClass(card, "SC_408");
                card.Power = new Power { PowerTask = new CustomTask(Ghost) };
            });

            // [GDB_856] Exarch Othaar - 3-mana 3/3 Druid Legendary Draenei:
            // Battlecry: If you're building a Starship, get 3 different Arcane spells and reduce their Costs by (2).
            Add(111009, "GDB_856", card =>
            {
                RequireBody(card, "GDB_856", "Exarch Othaar", CardType.MINION, 3, 3, 3, CardClass.DRUID, Rarity.LEGENDARY, collectible: true);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_856", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(ExarchOthaar) };
            });

            // [GDB_102] Starship Schematic - 1-mana Rogue Rare spell:
            // Discover a Starship Piece from another class. It costs (1) less.
            // Same suspendable Discover recipe shape as TSC_772 (offers + continuation); the offers are real Discover
            // choices (MarkDiscover) drawn from the implemented collectible Starship Pieces of classes other than Rogue,
            // excluding Neutral (the GDB_876 Scrounging Shipwright "another class" pool rule). The chosen physical offer
            // leaves SETASIDE into the hand and receives a permanent -1 cost modifier.
            Add(110110, "GDB_102", card =>
            {
                RequireBody(card, "GDB_102", "Starship Schematic", CardType.SPELL, 1, 0, 0, CardClass.ROGUE, Rarity.RARE, collectible: true);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "GDB_102", "Discover spell");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/GDB_102/v1",
                        new DiscoverThenContinueTask(SchematicOffers, MarkDiscover),
                        new CustomTask(PutSchematicInHand))
                };
            });

            // [GDB_340] Star Vulpera - 5-mana 4/5 Neutral Epic Vulpera with Tradeable:
            // Battlecry: Destroy an enemy Starship or Starship Piece. Tradeable is the generic TRADEABLE tag rule.
            // Targeted enemy minion restricted to: a waiting Permanent Starship (the only card allowed to target one,
            // see Card.TargetingRequirements), a launched Starship minion (LaunchForm) or an enemy Starship Piece.
            Add(112060, "GDB_340", card =>
            {
                RequireBody(card, "GDB_340", "Star Vulpera", CardType.MINION, 5, 4, 5, CardClass.NEUTRAL, Rarity.EPIC, collectible: true);
                Require(card[GameTag.TRADEABLE] == 1 && card[GameTag.BATTLECRY] == 1 && card.Races.Count == 0
                    && card[(GameTag)StarshipRules.StarshipPieceTag] == 0, "GDB_340", "Tradeable Vulpera Battlecry body");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                // untouchable-ok: GDB_340's printed text explicitly names an enemy Starship, including the waiting Permanent.
                card.TargetingAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.Any(m => IsStarVulperaTarget(m, c.Opponent));
                // untouchable-ok: same GDB_340 availability check; the waiting Permanent is a legal target for this card only.
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.Any(m => IsStarVulperaTarget(m, c.Opponent));
                card.SourceTargetingPredicate = (source, target) => target is Minion m && m.Controller == source.Controller.Opponent
                    && IsStarVulperaTarget(m, source.Controller.Opponent);
                card.Power = new Power { PowerTask = new CustomTask(StarVulpera) };
            });

            // ================================================================ Persistent-effect Starship Pieces

            // [GDB_103] Sha'tari Cloakfield - 2-mana 1/4 Druid Common Starship Piece:
            // Elusive. Your first spell each turn costs (1) less. (Elusive is the printed tag 1211 -> CantBeTargetedBySpells.)
            Add(110111, "GDB_103", card =>
            {
                RequireBody(card, "GDB_103", "Sha'tari Cloakfield", CardType.MINION, 2, 1, 4, CardClass.DRUID, Rarity.COMMON, collectible: true);
                Require(card[ElusiveTag] == 1 && card.CantBeTargetedBySpells && card[GameTag.AURA] == 1
                    && card[GameTag.BATTLECRY] == 0 && card[TerranTag] == 0 && StarshipRules.IsStarshipPiece(card),
                    "GDB_103", "Elusive first-spell Starship Piece body");
                card.Power = new Power { Aura = FirstSpellAura() };
            });
            // [GDB_103e2] Cloaked - Druid noncollectible enchantment: "Your first spell each turn costs (1) less."
            // Re-attached to a launched Starship once per GDB_103 copy in its ledger (the piece's inherited "original
            // effect"); the Restless HAND aura is the VAC_435 first-spell pattern.
            Add(117863, "GDB_103e2", card =>
            {
                RequireEnchant(card, "GDB_103e2", CardClass.DRUID, "Cloaked", "Your first spell each turn costs (1) less.");
                card.Power = new Power { Aura = FirstSpellAura() };
            });

            // [GDB_107] Specimen Claw - 3-mana 2/6 Hunter Epic Starship Piece:
            // After your opponent plays a minion, attack it.
            Add(110119, "GDB_107", card =>
            {
                RequireBody(card, "GDB_107", "Specimen Claw", CardType.MINION, 3, 2, 6, CardClass.HUNTER, Rarity.EPIC, collectible: true);
                Require(card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0 && card[TerranTag] == 0
                    && StarshipRules.IsStarshipPiece(card), "GDB_107", "retaliate Starship Piece body");
                card.Power = new Power { Trigger = SpecimenClawTrigger() };
            });
            // [GDB_107e] Specimen Claw - Hunter noncollectible enchantment: "After your opponent plays a minion, attack it."
            // Re-attached to a launched Starship once per GDB_107 copy in its ledger; the forced attack uses the
            // enchantment's target (the Starship) as the attacker.
            Add(110120, "GDB_107e", card =>
            {
                RequireEnchant(card, "GDB_107e", CardClass.HUNTER, "Specimen Claw", "After your opponent plays a minion, attack it.");
                card.Power = new Power { Trigger = SpecimenClawTrigger() };
            });

            // Starship Piece assembly scripts for the pieces registered in this module (launch triggers and inherited
            // persistent effects; printed stats and printed keywords are read from the cards by StarshipRules).
            StarshipRules.RegisterPiece("SC_406", new StarshipPieceEffect
            {
                OnLaunch = (g, c, ship, stack) => YamatoCannon(g, c, ship, ship, stack)
            });
            StarshipRules.RegisterPiece("SC_409", new StarshipPieceEffect
            {
                OnLaunch = (g, c, ship, stack) => MissilePod(g, c, ship, ship, stack)
            });
            StarshipRules.RegisterPiece("GDB_466", new StarshipPieceEffect { OnLaunch = GravitationalDisplacer });
            foreach (string id in StarportPieces)
            {
                string token = id;
                StarshipRules.RegisterPiece(id, new StarshipPieceEffect { OnLaunch = (g, c, ship, stack) => StarportLaunch(token, g, c, ship) });
            }
            StarshipRules.RegisterPiece("GDB_103", new StarshipPieceEffect
            {
                OnInherit = (g, c, ship, stack) => Generic.AddEnchantmentBlock(g, Cards.FromId("GDB_103e2"), ship, ship)
            });
            StarshipRules.RegisterPiece("GDB_107", new StarshipPieceEffect
            {
                OnInherit = (g, c, ship, stack) => Generic.AddEnchantmentBlock(g, Cards.FromId("GDB_107e"), ship, ship)
            });
        }

        // ================================================================ registration helpers

        private static void AddStarportPiece(Action<int, string, Action<Card>> add, int dbf, string id, string name)
        {
            add(dbf, id, card =>
            {
                RequireBody(card, id, name, CardType.MINION, 1, 2, 1, CardClass.INVALID, Rarity.INVALID, collectible: false);
                Require(card[TerranTag] == 1 && card[(GameTag)4013] == 1 && card[GameTag.BATTLECRY] == 0
                    && StarshipRules.IsStarshipPiece(card), id, "2/1 Terran launch-effect Starship Piece token");
                RequireTerranMultiClass(card, id);
                card.Power = new Power();
            });
        }

        private static void StarportLaunch(string tokenId, Game game, Controller controller, Minion starship)
        {
            if (starship == null || starship.Controller != controller) return;
            Action<Game, Controller, Minion> effect = tokenId switch
            {
                "SC_403a" => (g, c, m) => new ArmorTask(5).Process(g, c, m, null, new TaskStack()),
                "SC_403b" => (g, c, m) => new DamageTask(2, EntityType.OP_MINIONS).Process(g, c, m, null, new TaskStack()),
                "SC_403c" => (g, c, m) => BonusEffects.GiveRandom(m, m, 2),
                "SC_403d" => (g, c, m) => ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 3).Process(g, c, m, null, new TaskStack()),
                "SC_403f" => (g, c, m) => new SummonTask("SC_403t", 2).Process(g, c, m, null, new TaskStack()),
                _ => null,
            };
            effect?.Invoke(game, controller, starship);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireTerranMultiClass(Card card, string id)
        {
            if (card.Class != CardClass.INVALID || card[(GameTag)476] != TerranMultiClass || card[TerranTag] != 1)
                throw new InvalidOperationException("Unexpected printed Terran multi-class identity: " + id);
        }

        private static void RequireBody(Card card, string id, string name, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity, bool collectible)
        {
            if (card.Id != id || card.Type != type || card.Name != name || card.Cost != cost || card.ATK != atk ||
                card.Health != health || card.Class != cardClass || card.Rarity != rarity || (int)card.Set != Space ||
                card.Collectible != collectible)
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name, string text)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != Space || card.Collectible || card.Text != text)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }

        private static void RequireHero(Card card, string id, int cost, int health, int armor)
        {
            if (card.Id != id || card.Type != CardType.HERO || card.Cost != cost || card.Health != health ||
                card[GameTag.ARMOR] != armor || card.Class != CardClass.INVALID || card.Rarity != Rarity.LEGENDARY ||
                (int)card.Set != Space || !card.Collectible || card[(GameTag)476] != TerranMultiClass)
                throw new InvalidOperationException("Unexpected printed hero card: " + id);
        }

        // ================================================================ launch-trigger scripts

        // SC_406 Yamato Cannon (Battlecry and on launch): destroy one random enemy minion. DestroyRandomTargets uses
        // IncludeTask(OP_MINIONS) + live filter + RandomTask + DestroyTask; no enemy minions means no effect.
        private static void YamatoCannon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS).Process(game, controller, source, target ?? source as IPlayable, stack ?? new TaskStack());
        }

        // SC_409 Missile Pod (Battlecry and on launch): deal 1 damage to all enemies. ENEMIES is the shared enemy
        // character selector (enemy hero plus enemy minions); Spell Damage does not apply to minion Battlecries.
        private static void MissilePod(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(1, EntityType.ENEMIES).Process(game, controller, source, target ?? source as IPlayable, stack ?? new TaskStack());
        }

        // GDB_466 The Gravitational Displacer: "When this is launched, summon a copy of the Starship." The launched
        // Starship entity (source) is copied to the board through the shared SummonCopyTask: a fresh launched Starship
        // with the same ledger, combined stats/keywords and copied enchantments. A full board summons nothing.
        private static void GravitationalDisplacer(Game game, Controller controller, Minion starship, TaskStack stack)
        {
            if (starship == null || starship.Controller != controller || starship.IsDead ||
                starship.Zone != controller.BoardZone) return;
            new SummonCopyTask(EntityType.SOURCE).Process(game, controller, starship, null, new TaskStack());
        }

        // SC_403 Starport / SC_410 Lift Off: summon one uniformly random 2/1 Starship Piece with a launch effect.
        private static void SummonStarportPiece(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = StarportPieces.Where(id => Cards.FromId(id)?.Implemented == true).ToArray();
            if (pool.Length == 0) return;
            string tokenId = pool.Length == 1 ? pool[0] : pool[game.Random.Next(pool.Length)];
            if (pool.Length > 1) game.OnRandomHappened(true);
            new SummonTask(tokenId).Process(game, controller, source, target, stack ?? new TaskStack());
        }

        // ================================================================ launch-discount scripts

        // SC_404 Salvage the Bunker: the launch discount is part of the spell's text and applies even when the board is
        // too full for both Marines (SummonTask stops on a full board), so the discount is granted first and the two
        // 2/2 Taunt Marines are summoned as space allows.
        private static void SalvageTheBunker(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            StarshipRules.ReduceNextLaunch(controller, 2);
            new SummonTask("SC_403t", 2).Process(game, controller, source, target ?? source as IPlayable, stack ?? new TaskStack());
        }

        // SC_407 Lock On: "Set a minion's Health to 1." Only current Health changes: Damage += Health - 1 (same
        // realization as RLK_827 Keeneye Spotter); the printed maximum Health stays untouched.
        private static void LockOn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Minion minion && minion.IsDead == false && minion.Zone == minion.Controller.BoardZone &&
                !minion.Untouchable)
            {
                int reduction = minion.Health - 1;
                if (reduction > 0) minion.Damage += reduction;
            }
            StarshipRules.ReduceNextLaunch(controller, 2);
        }

        // SC_411 Concussive Shells: 2 (spell-damage scaled) damage to the chosen character, 2 Armor for the caster's
        // hero, then the (2) next-launch discount. One custom task so the Armor and discount still resolve even if the
        // damage task itself cannot continue (for example an immune target).
        private static void ConcussiveShells(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var s = stack ?? new TaskStack();
            new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, s);
            new ArmorTask(2).Process(game, controller, source, target, s);
            StarshipRules.ReduceNextLaunch(controller, 2);
        }

        // ================================================================ transform-in-hand Battlecries

        // SC_413 Siege Tank: deal 10 damage to a random enemy minion.
        private static void SiegeTank(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 10).Process(game, controller, source, target, stack ?? new TaskStack());
        }

        // SC_413t Siege Tank, Deployed: deal 10 damage to a random enemy minion; excess damage hits the enemy hero.
        // Excess is the part of the 10 damage beyond the victim's current Health; a Divine Shield absorbs the whole hit
        // (no excess), and a surviving minion produces none. Same damage-then-excess order as BAR_032 Piercing Shot.
        private static void SiegeTankDeployed(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var picks = new TaskStack();
            new IncludeTask(EntityType.OP_MINIONS).Process(game, controller, source, target, picks);
            new FilterStackTask(SelfCondition.IsNotDead).Process(game, controller, source, target, picks);
            new RandomTask(1, EntityType.STACK).Process(game, controller, source, target, picks);
            var victim = picks.Playables?.OfType<Minion>().FirstOrDefault(m => m.IsDead == false);
            if (victim == null) return;
            int before = victim.Health;
            bool shielded = victim.HasDivineShield;
            int excess = shielded ? 0 : Math.Max(0, 10 - before);
            new DamageTask(10, EntityType.STACK).Process(game, controller, source, target, picks);
            if (excess > 0)
                new DamageTask(excess, EntityType.OP_HERO).Process(game, controller, source, target, new TaskStack());
        }

        // SC_414 Thor: Battlecry deals 5 damage to the chosen character (targeted; friendly or enemy hero/minion).
        private static void Thor(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(5, EntityType.TARGET).Process(game, controller, source, target, stack ?? new TaskStack());
        }

        // SC_414t Thor, Explosive Payload: deal 5 damage to the chosen target, then repeat at a random enemy (enemy
        // hero or an enemy minion) once for each Starship its controller launched this game. Relaunching by
        // SC_400 never increments the launch count, matching the wiki note (only player / Exodar launches upgrade Thor).
        private static void ThorExplosivePayload(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target != null)
                new DamageTask(5, EntityType.TARGET).Process(game, controller, source, target, stack ?? new TaskStack());
            int repeats = StarshipRules.LaunchCount(controller);
            var hit = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 5);
            for (int i = 0; i < repeats; i++)
            {
                if (game.State != State.RUNNING) break;
                hit.Process(game, controller, source, target, new TaskStack());
            }
        }

        // ================================================================ Starship-condition scripts

        // SC_400 Jim Raynor: "Battlecry: Relaunch every Starship that you launched this game." Each recorded launch is
        // replayed by StarshipRules.RelaunchRecorded as a fresh launched Starship; relaunching never counts as a new launch.
        private static void JimRaynor(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (StarshipRules.RecordedLaunches(controller) <= 0) return;
            StarshipRules.RelaunchRecorded(controller, source as IPlayable);
        }

        // SC_400p Stimpack: summon a 2/2 Taunt Marine, then give every friendly Terran minion on the board +2 Attack
        // permanently (the printed SC_400e enchantment). The freshly summoned Marine carries the Terran tag and is
        // included; the waiting Starship Permanent (not a Terran card) and non-Terran minions are not.
        private static void Stimpack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var creator = source as IPlayable;
            if (creator == null) return;
            new SummonTask("SC_403t").Process(game, controller, source, target, stack ?? new TaskStack());
            foreach (var minion in controller.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed && m.Card[TerranTag] == 1).ToArray())
                Generic.AddEnchantmentBlock(game, Cards.FromId("SC_400e"), creator, minion);
        }

        // SC_408 Ghost: "If you're building a Starship, destroy the lowest-Cost card in your opponent's hand."
        // "Building" is StarshipRules.IsBuilding (a waiting Permanent Starship is on the controller's board). The
        // cheapest Cost is read from the live hand; ties are broken uniformly at random. Destroying a hand card moves
        // it straight to its owner's graveyard (the TID_718 hand-destruction rule; not a discard, so discard synergies
        // do not trigger).
        private static void Ghost(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!StarshipRules.IsBuilding(controller)) return;
            var hand = controller.Opponent.HandZone;
            if (hand.Count == 0) return;
            int lowest = hand.Min(card => card.Cost);
            var tied = hand.Where(card => card.Cost == lowest).ToArray();
            var pick = tied.Length == 1 ? tied[0] : tied[game.Random.Next(tied.Length)];
            if (tied.Length > 1) game.OnRandomHappened(true);
            controller.Opponent.GraveyardZone.Add(hand.Remove(pick));
        }

        // GDB_856 Exarch Othaar: "If you're building a Starship, get 3 different Arcane spells and reduce their Costs
        // by (2)." Candidates are every collectible implemented Arcane (SPELL_SCHOOL 1) spell; "different" compares card
        // identity (CardIdentity.Distinct, so reprints count once) and each pick is removed before the next draw. Each
        // spell that actually arrives in hand gets a permanent -2 Cost modifier (hand cards only; overflow is burned at
        // its printed cost). Nothing happens while no waiting Starship is on the board.
        private static void ExarchOthaar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!StarshipRules.IsBuilding(controller)) return;
            var candidates = CardIdentity.Distinct(Cards.All
                .Where(c => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == 1 && c.Collectible && c.Implemented)
                .ToArray());
            if (candidates.Length == 0) return;
            for (int i = candidates.Length - 1; i > 0; i--)
            {
                int j = game.Random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
            game.OnRandomHappened(true);
            for (int i = 0; i < 3 && i < candidates.Length && !controller.HandZone.IsFull; i++)
            {
                var before = new HashSet<int>(controller.HandZone.Select(p => p.Id));
                var entity = Entity.FromCard(controller, candidates[i], new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
                foreach (var added in controller.HandZone.ToArray())
                    if (!before.Contains(added.Id) && added is Playable playable)
                        CostRules.AddModifier(playable, EffectOperator.SUB, 2);
            }
        }

        // ================================================================ Discover / targeting scripts

        // GDB_102 Starship Schematic offers: up to three distinct implemented collectible Starship Pieces from another
        // class (class neither Rogue nor Neutral, the same "another class" pool rule as GDB_876 Scrounging Shipwright).
        private static Card[] SchematicOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var candidates = Cards.All
                .Where(c => StarshipRules.IsStarshipPiece(c) && c.Collectible && c.Implemented
                    && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL)
                .ToArray();
            if (candidates.Length == 0) return Array.Empty<Card>();
            return DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        private static void MarkDiscover(IEntity source, IPlayable offer)
        {
            if (source.Controller.Choice?.HistoryDiscoverId == 0) source.Game.Facts.MarkDiscover(source.Controller);
        }

        // Chosen Schematic offer: leave SETASIDE into the controller's hand, then give that hand card a permanent
        // -1 Cost modifier. A full hand burns the chosen card and discounts nothing.
        private static void PutSchematicInHand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var before = new HashSet<int>(controller.HandZone.Select(p => p.Id));
            Generic.AddHandPhase(controller, controller.SetasideZone.Remove(chosen));
            foreach (var added in controller.HandZone.ToArray())
                if (!before.Contains(added.Id) && added is Playable playable)
                    CostRules.AddModifier(playable, EffectOperator.SUB, 1);
            stack.Playables.Clear();
        }

        // GDB_340 Star Vulpera: a waiting Permanent Starship is untouchable in general, but this card's printed text
        // names it ("Destroy an enemy Starship or Starship Piece"), so the targeting gate lets the waiting Permanent
        // through while SourceTargetingPredicate keeps every other target out. Launched Starships (including copies from
        // GDB_466) and enemy Starship Piece minions are ordinary board targets.
        private static bool IsStarVulperaTarget(Minion minion, Controller owner)
        {
            if (minion == null || minion.Controller != owner || minion.IsDead || minion.ToBeDestroyed) return false;
            return StarshipRules.IsPermanent(minion) || StarshipRules.IsLaunchedStarship(minion) ||
                StarshipRules.IsStarshipPiece(minion.Card);
        }

        private static void StarVulpera(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim) || victim.Controller != controller.Opponent || !IsStarVulperaTarget(victim, controller.Opponent))
                return;
            if (StarshipRules.IsPermanent(victim)) StarshipRules.DestroyWaitingStarship(victim);
            else victim.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }

        // ================================================================ persistent effects (GDB_103 / GDB_107)

        // "Your first spell each turn costs (1) less." A Restless HAND aura applies -1 to every spell in the
        // controller's hand while no spell has been played this turn (the VAC_435 Marooned Archmage condition).
        // PlayCard records the spell in CardsPlayedThisTurn before the cast resolves, so the first spell's payment
        // consumes the window; the next turn starts with an empty list and the discount returns. Multiple copies
        // (several Cloakfields on the board, or several copies inside one launched Starship) each contribute their aura.
        private static Aura FirstSpellAura() => new Aura(AuraType.HAND, Effects.ReduceCost(1))
        {
            Restless = true,
            Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL &&
                p.Controller.CardsPlayedThisTurn.All(card => card.Type != CardType.SPELL))
        };

        // GDB_107 Specimen Claw: "After your opponent plays a minion, attack it." The same forced attack as AV_238
        // Gankster: AttackTask runs the full combat (retaliation, stealth break, deaths); the attacker is the Claw
        // itself, or for the inherited GDB_107e enchantment its target (the launched Starship). The trigger only fires
        // for minions played by the opponent (TriggerSource.ENEMY); a minion that already left play or the attacker
        // leaving play before the trigger resolves does nothing.
        private static Trigger SpecimenClawTrigger() => new Trigger(TriggerType.AFTER_PLAY_MINION)
        {
            TriggerSource = TriggerSource.ENEMY,
            SingleTask = new CustomTask(SpecimenClawRetaliate)
        };

        private static void SpecimenClawRetaliate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Minion attacker = source as Minion ?? (source as Enchantment)?.Target as Minion;
            if (attacker == null || attacker.IsDead || attacker.ToBeDestroyed || attacker.Untouchable ||
                attacker.Zone != attacker.Controller.BoardZone) return;
            if (!(target is Minion played) || played.IsDead || played.ToBeDestroyed || played.Untouchable ||
                played.Controller == attacker.Controller || played.Zone != attacker.Controller.Opponent.BoardZone) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, attacker.Controller, attacker, played, stack ?? new TaskStack());
            if (attacker.Zone == attacker.Controller.BoardZone && attacker.NumAttacksThisTurn >= CombatRules.AttackLimit(attacker))
                attacker.IsExhausted = true;
        }
    }
}
