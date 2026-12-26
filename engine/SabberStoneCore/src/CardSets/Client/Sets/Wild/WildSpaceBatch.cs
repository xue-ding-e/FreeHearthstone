using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Sets.Wild.BlackTemple;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// THE_GREAT_DARK_BEYOND (set 1935, SPACE) batch: collectible cards that still lacked executable scripts,
    /// together with the tokens and enchantments they create. Every effect is built on an existing shared engine
    /// (Round-8 batch totals: 65 collectible SPACE cards + non-collectible GDB_430 Asteroid token, which is listed
    /// with the 65 in older proof labels; the 66 count was the collectible+token total, not 66 collectibles.)
    /// primitive (Battlecry / Deathrattle / Spellburst tasks, AFTER_ATTACK and TURN_END triggers, adaptive cost,
    /// Discover / random-minion generation and the printed keyword tags). The Starship Piece tag (printed facts
    /// tag 3568 + 3684, referenced starship marker 3555) is carried by the facts rows and validated here. The shared
    /// Starship build/launch rules live in Actions.StarshipRules; WildStarshipPaladin registers the class Starship
    /// tokens and the assembly recipes for the pieces scripted here (GDB_100/101/104/105/109/110/111/112), so killing
    /// one of these pieces also starts/extends its controller's waiting Starship. Only pieces whose standalone effect
    /// can be scripted and proven are registered here. Registered by <see cref="WildModules"/> as Wild effect modules
    /// and kept out of the frozen legacy random pools. Runtime proofs: tests/engine-proof/SpaceBatchProof.cs and
    /// tests/engine-proof/StarshipBatchProof.cs.
    /// </summary>
    internal static class WildSpaceBatch
    {
        private const int Space = 1935;

        /// <summary>Printed ZERG faction tag (3457); Zerg is a faction, not a minion type.</summary>
        internal const GameTag ZergTag = (GameTag)3457;

        /// <summary>Printed PROTOSS faction tag (3469).</summary>
        internal const GameTag ProtossTag = (GameTag)3469;

        /// <summary>Printed Starship Piece marker on the definition (facts tag 3568).</summary>
        internal const GameTag StarshipPieceTag = (GameTag)3568;

        // The four pre-SPACE Librams (Madness at the Darkmoon Faire, Forged in the Barrens, Darkmoon Races):
        // Libram of Justice, Libram of Hope, Libram of Wisdom and Libram of Judgment. GDB_137/138/139 are the
        // "new timeline" SPACE Librams and are deliberately not in this pool.
        private static readonly string[] OlderTimelineLibrams = { "BT_011", "BT_024", "BT_025", "YOP_011" };

        // GDB_443 Cosmonaut: real Discover of the actual spells in the deck; the chosen physical spell is drawn, and
        // the continuation discounts the delivered card by (5) if it reached the hand.
        private static readonly SuspendableTask CosmonautRecipe = StateTaskList.Suspendable("wild/GDB_443/v1",
            new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Draw),
            new CustomTask(DiscountCosmonautSpell));

        // Private controller tags (34820+) for the "next Draenei you play" pending effects and their per-play
        // snapshots. They stay on the controller across turns until consumed by a Draenei minion played from hand.
        private const GameTag AsteroidBonus = (GameTag)34820;   // GDB_434: Asteroids deal +1 damage each this game
        private const GameTag PendWanderer = (GameTag)34821;    // GDB_720: next Draenei gains +2/+1
        private const GameTag PendSpaceman = (GameTag)34822;    // GDB_861: next Draenei gains +2 Health and Rush
        private const GameTag PendOverload = (GameTag)34823;    // GDB_444: next Draenei has Overload (2)
        private const GameTag PendRefresh = (GameTag)34824;     // GDB_135: next Draenei refreshes Mana equal to its Attack
        private const GameTag PendHeroAttack = (GameTag)34825;  // GDB_232: next Draenei gives the hero its Attack this turn
        private const GameTag PendAttackNow = (GameTag)34826;   // GDB_229: next Draenei immediately attacks a random enemy
        private const GameTag PendCopyFresh = (GameTag)34827;   // GDB_455: Askara effects waiting for their first Draenei
        private const GameTag PendCopyWaiting = (GameTag)34828; // GDB_455: Askara effects waiting for their second Draenei
        private const GameTag SnapWanderer = (GameTag)34830;
        private const GameTag SnapSpaceman = (GameTag)34831;
        private const GameTag SnapOverload = (GameTag)34832;
        private const GameTag SnapRefresh = (GameTag)34833;
        private const GameTag SnapHeroAttack = (GameTag)34834;
        private const GameTag SnapAttackNow = (GameTag)34835;
        private const GameTag SnapCopyFresh = (GameTag)34836;
        private const GameTag SnapCopyWaiting = (GameTag)34837;
        // Round 10: Protoss spell count, Ace Wayfinder bonus-effect handoff, Bad Omen timer.
        private const GameTag ProtossSpellCount = (GameTag)34840; // Protoss spells cast by this controller this game
        private const GameTag PendAce1 = (GameTag)34841;         // GDB_450: first Bonus Effect keyword for next Draenei
        private const GameTag PendAce2 = (GameTag)34842;         // GDB_450: second Bonus Effect keyword for next Draenei
        private const GameTag SnapAce1 = (GameTag)34843;
        private const GameTag SnapAce2 = (GameTag)34844;
        private const GameTag BadOmenTimer = (GameTag)34845;     // GDB_124t: per-timer turns remaining
        private const GameTag MutaliskMark = (GameTag)34846;     // SC_022: hero-splash damage recorded at ATTACK
        // Round 11: hand adjacency and Crewmate adjoining state.
        private const GameTag PendCrewLeft = (GameTag)34847;       // Crewmate token being played: left adjoining Crewmate id
        private const GameTag PendCrewRight = (GameTag)34848;      // Crewmate token being played: right adjoining Crewmate id
        private const GameTag AdjacentPlayedTurn = (GameTag)34849; // last turn number on which an adjacent hand card was played
        private const GameTag AdjacentPlayedCount = (GameTag)34850;// number of adjacent hand cards played while in hand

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

            // Chain the existing committed-play hooks instead of replacing them:
            // - CardPlayed runs before the played card enters the board / resolves its Battlecry, so it snapshots
            //   the pending next-Draenei state that existed before this play.
            // - MinigameMinionPlayed runs in FinishMinionPlay for played minions after their Battlecry resolved and
            //   the body is on the board; that is where the snapshot is consumed and applied to a Draenei.
            var previousCardPlayed = WildEffectHooks.CardPlayed;
            WildEffectHooks.CardPlayed = controller =>
            {
                previousCardPlayed?.Invoke(controller);
                SnapshotPendingForPlay(controller);
                TrackProtossSpell(controller);
                CaptureHandPlay(controller);
            };
            var previousMinionPlayed = WildEffectHooks.MinigameMinionPlayed;
            WildEffectHooks.MinigameMinionPlayed = minion =>
            {
                previousMinionPlayed?.Invoke(minion);
                ApplyPendingToPlayedMinion(minion);
            };
            // Round 15: GDB_441 Anchorite listens to Overheal events. WildModules installs WildLegacyBatch.OnOverheal
            // before this batch is applied, so chain it (CS3_014 and other Overheal consumers keep firing).
            var previousOverheal = WildEffectHooks.Overheal;
            WildEffectHooks.Overheal = (overhealSource, overhealTarget, heal, missing) =>
            {
                previousOverheal?.Invoke(overhealSource, overhealTarget, heal, missing);
                AnchoriteOverheal(overhealSource, overhealTarget, heal, missing);
            };

            // ================================================================ Starship Pieces (standalone effects)

            // [GDB_100] Arkonite Defense Crystal - 4-mana 3/4 Neutral Rare: Taunt. Deathrattle: Gain 4 Armor.
            // Starship Piece. The standalone Taunt/Deathrattle body is fully scripted; launch assembly is not modelled.
            Add(110091, "GDB_100", card =>
            {
                Require(card, "GDB_100", CardType.MINION, 4, 3, 4, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.Taunt && card.Deathrattle && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_100", "Taunt Deathrattle Starship Piece");
                card.Power = new Power { DeathrattleTask = new ArmorTask(4) };
            });

            // [GDB_101] Dimensional Core - 2-mana 2/2 Neutral Common: Divine Shield. Starship Piece.
            // Printed keywords only: Divine Shield is the engine-native tag 194.
            Add(110108, "GDB_101", card =>
            {
                Require(card, "GDB_101", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.DivineShield && !card.Taunt && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_101", "Divine Shield Starship Piece");
                card.Power = new Power();
            });

            // [GDB_104] Felfire Thrusters - 3-mana 2/4 Warlock Rare: Spellburst: Deal this minion's Attack damage
            // to 2 random enemy minions. Starship Piece. The shared SpellburstRules.AfterSpell spends the keyword
            // and removes the listener; the damage is read from this minion's Attack when the trigger resolves.
            Add(110113, "GDB_104", card =>
            {
                Require(card, "GDB_104", CardType.MINION, 3, 2, 4, CardClass.WARLOCK, Rarity.RARE);
                Require(card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_104", "Spellburst Starship Piece");
                card.Power = new Power { Trigger = SpellburstRules.AfterSpell(new CustomTask(FelfireThrusters)) };
            });

            // [GDB_105] Shattershard Turret - 3-mana 2/4 Demon Hunter Common: Rush, Windfury. Starship Piece.
            // Printed keywords only: Rush (791) and Windfury (189).
            Add(110115, "GDB_105", card =>
            {
                Require(card, "GDB_105", CardType.MINION, 3, 2, 4, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card.Rush && card[GameTag.WINDFURY] == 1 && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_105", "Rush Windfury Starship Piece");
                card.Power = new Power();
            });

            // [GDB_109] Heart of the Legion - 2-mana 3/2 Warlock Common: Lifesteal. Starship Piece.
            // Printed keyword only: Lifesteal (685) is applied by the engine's combat damage rules.
            Add(110235, "GDB_109", card =>
            {
                Require(card, "GDB_109", CardType.MINION, 2, 3, 2, CardClass.WARLOCK, Rarity.COMMON);
                Require(card[GameTag.LIFESTEAL] == 1 && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_109", "Lifesteal Starship Piece");
                card.Power = new Power();
            });

            // [GDB_110] Felfused Battery - 2-mana 2/3 Demon Hunter Rare: After this attacks, give your other
            // minions +1 Attack. Starship Piece. AFTER_ATTACK with TriggerSource.SELF fires once per attack;
            // MINIONS_NOSOURCE hands every other friendly minion to the official GDB_110e2 +1 Attack enchantment.
            Add(110237, "GDB_110", card =>
            {
                Require(card, "GDB_110", CardType.MINION, 2, 2, 3, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_110", "attack trigger Starship Piece");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddEnchantmentTask("GDB_110e2", EntityType.MINIONS_NOSOURCE)
                    }
                };
            });
            // [GDB_110e2] Felfused - +1 Attack.
            Add(111087, "GDB_110e2", card =>
            {
                RequireEnchant(card, "GDB_110e2", CardClass.DEMONHUNTER, "Felfused", "+1 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [GDB_111] Biopod - 2-mana 2/2 Hunter Rare: Deathrattle: Deal damage equal to this minion's Attack
            // to a random enemy. Starship Piece. The dying minion's Attack is read at resolution and one random
            // enemy character (enemy hero or an enemy minion, via the shared ENEMIES selector) takes all of it.
            Add(110239, "GDB_111", card =>
            {
                Require(card, "GDB_111", CardType.MINION, 2, 2, 2, CardClass.HUNTER, Rarity.RARE);
                Require(card.Deathrattle && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_111", "Deathrattle Starship Piece");
                card.Power = new Power { DeathrattleTask = new CustomTask(Biopod) };
            });

            // [GDB_112] Soulbound Spire - 3-mana 2/2 Death Knight Rare: Deathrattle: Summon a minion with Cost
            // equal to this minion's Attack (up to 10). Starship Piece. The shared RandomMinionTask(GameTag.COST)
            // + SummonTask pick from the summon pool at the clamped Attack value.
            Add(110878, "GDB_112", card =>
            {
                Require(card, "GDB_112", CardType.MINION, 3, 2, 2, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card.Deathrattle && card[GameTag.BATTLECRY] == 0 && IsStarshipPiece(card),
                    "GDB_112", "Deathrattle Starship Piece");
                card.Power = new Power { DeathrattleTask = new CustomTask(SoulboundSpire) };
            });

            // ================================================================ Battlecry / Spellburst / Deathrattle bodies

            // [GDB_226] Hostile Invader - 5-mana 3/5 Warrior Common:
            // Battlecry, Spellburst, and Deathrattle: Deal 2 damage to all other minions.
            // ALLMINIONS_NOSOURCE covers both boards except this minion; the Spellburst copy uses the shared rule.
            Add(110896, "GDB_226", card =>
            {
                Require(card, "GDB_226", CardType.MINION, 5, 3, 5, CardClass.WARRIOR, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1 && card.Deathrattle && card[GameTag.SPELLBURST] == 1,
                    "GDB_226", "Battlecry Spellburst Deathrattle");
                card.Power = new Power
                {
                    PowerTask = new DamageTask(2, EntityType.ALLMINIONS_NOSOURCE),
                    DeathrattleTask = new DamageTask(2, EntityType.ALLMINIONS_NOSOURCE),
                    Trigger = SpellburstRules.AfterSpell(new DamageTask(2, EntityType.ALLMINIONS_NOSOURCE))
                };
            });

            // [GDB_322] Lightfused Manasaber - 6-mana 6/6 Neutral Common: Rush. Spellburst: Gain Divine Shield.
            // ComplexTask.DivineShield sets the native DIVINE_SHIELD tag on the listener; the shared Spellburst
            // rule spends the keyword first.
            Add(111991, "GDB_322", card =>
            {
                Require(card, "GDB_322", CardType.MINION, 6, 6, 6, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Rush && card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_322", "Rush Spellburst body");
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(ComplexTask.DivineShield(EntityType.SOURCE))
                };
            });

            // [GDB_454] Overzealous Healer - 1-mana 3/3 Priest Rare:
            // Deathrattle: Restore 6 Health to the enemy hero. Spellburst: Silence this minion.
            // HealTask(OP_HERO) restores the enemy hero up to 30; the Spellburst silence removes this minion's
            // Deathrattle through the ordinary Silence path, so the died body no longer heals.
            Add(111010, "GDB_454", card =>
            {
                Require(card, "GDB_454", CardType.MINION, 1, 3, 3, CardClass.PRIEST, Rarity.RARE);
                Require(card.Deathrattle && card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_454", "Deathrattle Spellburst body");
                card.Power = new Power
                {
                    DeathrattleTask = new HealTask(6, EntityType.OP_HERO),
                    Trigger = SpellburstRules.AfterSpell(new SilenceTask(EntityType.SOURCE))
                };
            });

            // [GDB_463] Troubled Mechanic - 2-mana 2/1 Neutral Common: Divine Shield. Spellburst: Draw a Draenei.
            // DrawFromDeck filters the actual deck by the printed minion type (Race.DRAENEI); non-Draenei stay.
            Add(111313, "GDB_463", card =>
            {
                Require(card, "GDB_463", CardType.MINION, 2, 2, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.DivineShield && card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_463", "Divine Shield Spellburst body");
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.DRAENEI)))
                };
            });

            // [GDB_721] Interstellar Wayfarer - 4-mana 4/2 Paladin Common Draenei with Divine Shield:
            // Battlecry and Deathrattle: Reduce the Cost of your Librams by (1) this game.
            // Both triggers feed the shared controller LibramDiscount counter (BtPaladinCards.LibramDiscount),
            // the same counter GDB_726 uses; it survives the minion and feeds every Libram's adaptive cost aura.
            Add(110562, "GDB_721", card =>
            {
                Require(card, "GDB_721", CardType.MINION, 4, 4, 2, CardClass.PALADIN, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card.DivineShield && card.Deathrattle &&
                    card[GameTag.BATTLECRY] == 1, "GDB_721", "Draenei Divine Shield Battlecry Deathrattle");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(GrantLibramDiscount),
                    DeathrattleTask = new CustomTask(GrantLibramDiscount)
                };
            });

            // [GDB_722] Crimson Commander - 3-mana 4/3 Neutral Common Draenei:
            // Battlecry and Deathrattle: Give all Draenei in your hand +2/+1.
            // Only Draenei minions physically in hand receive the official GDB_722e +2/+1 enchantment.
            Add(110564, "GDB_722", card =>
            {
                Require(card, "GDB_722", CardType.MINION, 3, 4, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card.Deathrattle && card[GameTag.BATTLECRY] == 1,
                    "GDB_722", "Draenei Battlecry Deathrattle");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(BuffHandDraenei),
                    DeathrattleTask = new CustomTask(BuffHandDraenei)
                };
            });
            // [GDB_722e] Red Shirt - +2/+1.
            Add(110565, "GDB_722e", card =>
            {
                RequireEnchant(card, "GDB_722e", CardClass.NEUTRAL, "Red Shirt", "+2/+1.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });

            // [GDB_855] Star Grazer - 8-mana 8/8 Druid Rare with Elusive and Taunt:
            // Spellburst: Give your hero +8 Attack this turn and gain 8 Armor.
            // GDB_855e is the printed one-turn +8 Attack enchantment (IsOneTurnEffect), applied to the hero before
            // the ArmorTask; the shared Spellburst rule spends the keyword.
            Add(111005, "GDB_855", card =>
            {
                Require(card, "GDB_855", CardType.MINION, 8, 8, 8, CardClass.DRUID, Rarity.RARE);
                Require(card.Taunt && card[(GameTag)1211] == 1 && card[GameTag.SPELLBURST] == 1 &&
                    card[GameTag.BATTLECRY] == 0, "GDB_855", "Elusive Taunt Spellburst body");
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(ComplexTask.Create(
                        new AddEnchantmentTask("GDB_855e", EntityType.HERO),
                        new ArmorTask(8)))
                };
            });
            // [GDB_855e] Whale Strike - +8 Attack this turn.
            Add(111007, "GDB_855e", card =>
            {
                RequireEnchant(card, "GDB_855e", CardClass.DRUID, "Whale Strike", "+8 Attack this turn.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(8)) { IsOneTurnEffect = true } };
            });

            // [GDB_860] Starscale Constellar - 5-mana 4/7 Neutral Common: Spellburst: Double this minion's Attack.
            // The +Attack enchantment GDB_860e carries the current Attack as script value (UseScriptTag), so the
            // bonus equals whatever Attack the minion has when the Spellburst resolves.
            Add(111180, "GDB_860", card =>
            {
                Require(card, "GDB_860", CardType.MINION, 5, 4, 7, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_860", "Spellburst body");
                card.Power = new Power { Trigger = SpellburstRules.AfterSpell(new CustomTask(StarscaleConstellar)) };
            });
            // [GDB_860e] Starscales - Multiplying Attack (script value = Attack gained).
            Add(114071, "GDB_860e", card =>
            {
                RequireEnchant(card, "GDB_860e", CardClass.NEUTRAL, "Starscales", "Multiplying Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true } };
            });

            // ================================================================ Spells

            // [GDB_457] Lightspeed - 2-mana Priest Common Holy spell, Echo: Give a minion +1/+2 and Rush.
            // Echo is the printed keyword tag 846 (PlayCard/FinishCardPlay adds the repeatable copy); the effect
            // applies the official GDB_457e1 +1/+2 enchantment and sets the native RUSH tag on the target.
            Add(111076, "GDB_457", card =>
            {
                Require(card, "GDB_457", CardType.SPELL, 2, 0, 0, CardClass.PRIEST, Rarity.COMMON);
                Require(card[GameTag.ECHO] == 1 && card[GameTag.SPELL_SCHOOL] == 5, "GDB_457", "Echo Holy spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("GDB_457e1", EntityType.TARGET),
                        new CustomTask(GrantRush))
                };
            });
            // [GDB_457e1] Speed of Light - +1/+2.
            Add(112445, "GDB_457e1", card =>
            {
                RequireEnchant(card, "GDB_457e1", CardClass.PRIEST, "Speed of Light", "+1/+2.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // [GDB_460] Divine Star - 2-mana Priest Common Holy spell:
            // Deal $3 damage to a minion. Give a random minion in your hand +3 Health.
            // DamageTask(spellDmg) follows Spell Damage; BuffRandomMinion picks a minion card in hand (non-minions
            // are filtered out by the shared helper) and applies the official GDB_460e2 +3 Health enchantment.
            Add(111300, "GDB_460", card =>
            {
                Require(card, "GDB_460", CardType.SPELL, 2, 0, 0, CardClass.PRIEST, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 5, "GDB_460", "Holy spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, spellDmg: true),
                        ComplexTask.BuffRandomMinion(EntityType.HAND, "GDB_460e2"))
                };
            });
            // [GDB_460e2] Moral Compass - +3 Health.
            Add(111656, "GDB_460e2", card =>
            {
                RequireEnchant(card, "GDB_460e2", CardClass.PRIEST, "Moral Compass", "+3 Health.");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(3)) };
            });

            // ================================================================ Starship-building conditions
            // "If you're building a Starship" is read as controlling at least one Starship Piece on your own board
            // (the printed tag 3568). Launch assembly itself is not modelled, so only these condition checks are used.

            // [GDB_130] Crystal Welder - 2-mana 2/3 Neutral Common with Taunt:
            // Battlecry: If you're building a Starship, gain +2/+2. GDB_130e is the printed +2/+2 enchantment.
            Add(111304, "GDB_130", card =>
            {
                Require(card, "GDB_130", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Taunt && card[GameTag.BATTLECRY] == 1 && card[StarshipPieceTag] == 0,
                    "GDB_130", "Taunt Battlecry starship-condition body");
                card.Power = new Power { PowerTask = new CustomTask(CrystalWelder) };
            });
            // [GDB_130e] Welding Complete - +2/+2.
            Add(117826, "GDB_130e", card =>
            {
                RequireEnchant(card, "GDB_130e", CardClass.NEUTRAL, "Welding Complete", "+2/+2.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
            });

            // [GDB_465] Barrel Roll - 3-mana Rogue Common spell:
            // Deal $5 damage to an undamaged character. Costs (1) if you're building a Starship.
            // REQ_UNDAMAGED_TARGET restricts legal targets to undamaged characters (heroes and minions); the adaptive
            // cost subtracts 2 (3 -> 1) while the controller has a Starship Piece on board, floored at 0.
            Add(111596, "GDB_465", card =>
            {
                Require(card, "GDB_465", CardType.SPELL, 3, 0, 0, CardClass.ROGUE, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.BATTLECRY] == 0, "GDB_465", "starship-condition spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_UNDAMAGED_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new DamageTask(5, EntityType.TARGET, spellDmg: true),
                    Aura = new AdaptiveCostEffect(p => IsBuildingStarship(p.Controller) ? 2 : 0)
                };
            });

            // [GDB_474] Warp Drive - 3-mana Demon Hunter Rare Fel spell:
            // Draw 2 cards. If you're building a Starship, they cost (2) less.
            // Each drawn card still in hand after the draws receives a permanent -2 cost modifier; cards burned by a
            // full hand never receive it.
            Add(111937, "GDB_474", card =>
            {
                Require(card, "GDB_474", CardType.SPELL, 3, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 7, "GDB_474", "Fel starship-condition spell");
                card.Power = new Power { PowerTask = new CustomTask(WarpDrive) };
            });

            // [GDB_845] Laser Barrage - 2-mana Hunter Rare spell:
            // Deal $3 damage to a minion. If you're building a Starship, also damage its neighbors.
            // The target's immediate board neighbors are snapshotted with IncludeAdjacentTask before the centre takes
            // spell-damage-scaled $3; the same $3 then hits each captured neighbor.
            Add(111073, "GDB_845", card =>
            {
                Require(card, "GDB_845", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.BATTLECRY] == 0, "GDB_845", "starship-condition spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(LaserBarrage) };
            });

            // ================================================================ Adaptive cost cards

            // [GDB_228] Captain's Log - 4-mana Warrior Common spell: Draw 2 cards.
            // Costs (1) less for each Draenei you control. Friendly board Draenei count at the cost read; capped at 0.
            Add(110902, "GDB_228", card =>
            {
                Require(card, "GDB_228", CardType.SPELL, 4, 0, 0, CardClass.WARRIOR, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new DrawTask(2),
                    Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.Interactable.Count(m => m.IsRace(Race.DRAENEI)))
                };
            });

            // [GDB_305] Solar Flare - 5-mana Mage Common Fire spell:
            // Deal $2 damage to all enemies. Costs (1) less for each Elemental you control.
            // ENEMIES covers the enemy hero and every enemy minion; Spell Damage scales the $2 once for all targets.
            Add(111967, "GDB_305", card =>
            {
                Require(card, "GDB_305", CardType.SPELL, 5, 0, 0, CardClass.MAGE, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "GDB_305", "Fire spell");
                card.Power = new Power
                {
                    PowerTask = new DamageTask(2, EntityType.ENEMIES, spellDmg: true),
                    Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.Interactable.Count(m => m.IsRace(Race.ELEMENTAL)))
                };
            });

            // [GDB_320] Eredar Brute - 7-mana 5/6 Neutral Common Demon with Taunt and Lifesteal:
            // Costs (1) less for each enemy minion (interactable enemies on the opponent's board; floored at 0).
            Add(111981, "GDB_320", card =>
            {
                Require(card, "GDB_320", CardType.MINION, 7, 5, 6, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Taunt && card[GameTag.LIFESTEAL] == 1 && card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 0,
                    "GDB_320", "Taunt Lifesteal Demon body");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.BoardZone.Interactable.Count(m => !m.ToBeDestroyed))
                };
            });

            // [GDB_333] Space Pirate - 1-mana 2/1 Neutral Common Pirate:
            // Deathrattle: Your next weapon costs (1) less. A persistent controller-scoped one-use CostRules rule
            // (no expiry turn) only matches Weapon cards played from hand; non-weapons never consume it.
            Add(112049, "GDB_333", card =>
            {
                Require(card, "GDB_333", CardType.MINION, 1, 2, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Deathrattle && card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 0, "GDB_333", "Pirate Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(SpacePirate) };
            });

            // [GDB_881] Pressure Points - 3-mana Rogue Rare Shadow spell:
            // Deal $3 damage to a minion. Reduce the Cost of Combo cards in your hand by (1).
            // Damage follows Spell Damage; every card in hand carrying the printed Combo tag (220) gets a permanent -1.
            Add(111475, "GDB_881", card =>
            {
                Require(card, "GDB_881", CardType.SPELL, 3, 0, 0, CardClass.ROGUE, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "GDB_881", "Shadow spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, spellDmg: true),
                        new CustomTask(ReduceComboCosts))
                };
            });

            // [GDB_883] Distress Signal - 4-mana Druid Common Arcane spell:
            // Summon two random 2-Cost minions. Refresh 2 Mana Crystals.
            // Two independent RandomMinionTask(GameTag.COST, 2) + SummonTask picks from the match summon pool;
            // EffectContext.RefreshMana(2) refreshes up to 2 empty Mana Crystals.
            Add(114584, "GDB_883", card =>
            {
                Require(card, "GDB_883", CardType.SPELL, 4, 0, 0, CardClass.DRUID, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 1, "GDB_883", "Arcane spell");
                card.Power = new Power { PowerTask = new CustomTask(DistressSignal) };
            });

            // [GDB_902] Infiltrate - 3-mana Demon Hunter Common spell:
            // Choose a minion. Deal $3 damage to all other minions. The chosen minion is excluded from the
            // ALLMINIONS stack before the spell-damage-scaled damage task resolves on every remaining minion.
            Add(114513, "GDB_902", card =>
            {
                Require(card, "GDB_902", CardType.SPELL, 3, 0, 0, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 0, "GDB_902", "spell data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Infiltrate) };
            });

            // ================================================================ Librams, Draenei and cost-setting bodies

            // [GDB_139] Libram of Faith - 6-mana Paladin Rare Holy Libram spell:
            // Summon three 3/3 Draenei with Divine Shield. If this costs (0), give them Rush.
            // Feeds the same LibramDiscount adaptive cost aura as GDB_137/GDB_138 and reads the committed zero-cost
            // payment (WasCastAtZeroCost); each Lightforged Draenei token (GDB_139t) gets native Rush when zero.
            Add(111650, "GDB_139", card =>
            {
                Require(card, "GDB_139", CardType.SPELL, 6, 0, 0, CardClass.PALADIN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 5 && card[WildPaladinLibramBatch.LibramTag] == 1,
                    "GDB_139", "Holy Libram spell");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask(LibramOfFaith),
                    Aura = new AdaptiveCostEffect(p => p.Controller[BtPaladinCards.LibramDiscount])
                };
            });
            // [GDB_139t] Lightforged Draenei - 3-mana 3/3 Paladin Draenei token with Divine Shield.
            Add(114045, "GDB_139t", card =>
            {
                Require(card, "GDB_139t", CardType.MINION, 3, 3, 3, CardClass.PALADIN, Rarity.INVALID, collectible: false);
                Require(card.IsRace(Race.DRAENEI) && card.DivineShield && card[GameTag.BATTLECRY] == 0,
                    "GDB_139t", "non-collectible Divine Shield Draenei token");
                card.Power = new Power();
            });

            // [GDB_141] Yrel, Beacon of Hope - 3-mana 3/3 Paladin Legendary Draenei with Rush:
            // Deathrattle: Get three different Librams from an older timeline! Three distinct picks from the four
            // pre-SPACE Librams (OlderTimelineLibrams); the SPACE Librams GDB_137/138/139 are excluded.
            Add(111653, "GDB_141", card =>
            {
                Require(card, "GDB_141", CardType.MINION, 3, 3, 3, CardClass.PALADIN, Rarity.LEGENDARY);
                Require(card.Rush && card.Deathrattle && card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 0,
                    "GDB_141", "Rush Draenei Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(Yrel) };
            });

            // [GDB_863] Lunar Trailblazer - 5-mana 6/4 Neutral Common Draenei:
            // Battlecry: Set the Cost of a random spell in your hand to this minion's Cost.
            // The official GDB_863e Trail Blazed enchantment carries the minion's current Cost as script value.
            Add(111183, "GDB_863", card =>
            {
                Require(card, "GDB_863", CardType.MINION, 5, 6, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_863", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(LunarTrailblazer) };
            });
            // [GDB_863e] Trail Blazed - Adjusted Cost (script value sets the spell's Cost).
            Add(117948, "GDB_863e", card =>
            {
                RequireEnchant(card, "GDB_863e", CardClass.NEUTRAL, "Trail Blazed", "Adjusted Cost.");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };
            });

            // [GDB_461] Astral Vigilant - 1-mana 1/2 Neutral Common:
            // Battlecry: Get a copy of the last Draenei you played. Reads the committed play history for the last
            // Draenei minion played by this controller (excluding this card) and adds a fresh base copy to hand.
            Add(111305, "GDB_461", card =>
            {
                Require(card, "GDB_461", CardType.MINION, 1, 1, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1 && !card.IsRace(Race.DRAENEI), "GDB_461", "Battlecry body");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(AstralVigilant) };
            });

            // [GDB_723] Hologram Operator - 2-mana 3/2 Neutral Common Draenei:
            // Battlecry: Get 3 random Temporary Draenei. Three independent picks from the match hand pool's
            // collectible Draenei minions (source excluded), each added to hand and marked with TemporaryRules.Make.
            Add(110566, "GDB_723", card =>
            {
                Require(card, "GDB_723", CardType.MINION, 2, 3, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 0,
                    "GDB_723", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(HologramOperator) };
            });

            // [GDB_467] Quasar - 8-mana Rogue Epic spell:
            // Shuffle your hand into your deck. Reduce the Cost of cards in your deck by (3).
            // Every other hand card is removed, reset (shuffle strips enchantments), shuffled into the deck and then
            // every card in the deck receives a permanent -3 cost modifier (floored at 0).
            Add(111602, "GDB_467", card =>
            {
                Require(card, "GDB_467", CardType.SPELL, 8, 0, 0, CardClass.ROGUE, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(Quasar) };
            });

            // ================================================================ StarCraft mini-set (Zerg / Protoss)

            // [SC_001] Baneling Barrage - 1-mana Death Knight Common Zerg spell:
            // Get a 1/1 Baneling that explodes. If you control a Zerg minion, get another Baneling.
            // The Baneling is the printed SC_019t token; the second copy is added only when a friendly Zerg minion
            // (printed tag 3457) is on the board at resolution.
            Add(112812, "SC_001", card =>
            {
                Require(card, "SC_001", CardType.SPELL, 1, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card[ZergTag] == 1 && card[(GameTag)1724] == 1, "SC_001", "Zerg spell");
                card.Power = new Power { PowerTask = new CustomTask(BanelingBarrage) };
            });
            // [SC_019t] Baneling - 1-mana 1/1 Death Knight Zerg token:
            // Deathrattle: Deal damage equal to this minion's Attack to all enemy minions.
            Add(113666, "SC_019t", card =>
            {
                Require(card, "SC_019t", CardType.MINION, 1, 1, 1, CardClass.DEATHKNIGHT, Rarity.INVALID, collectible: false);
                Require(card.Deathrattle && card[ZergTag] == 1 && card.Races.Count == 0 && card[GameTag.BATTLECRY] == 0,
                    "SC_019t", "non-collectible Zerg Deathrattle token");
                card.Power = new Power { DeathrattleTask = new CustomTask(Baneling) };
            });

            // [SC_019] Ultralisk Cavern - 3-mana Warlock Common Location (3 Durability), Zerg:
            // Deal 1 damage to all enemies. Deathrattle: Summon an 8/8 Ultralisk with Rush.
            // Uses the shared LocationActivation (no target, cooldown tag) and ENEMIES damage; the Deathrattle summons
            // the printed SC_006 Ultralisk token through SummonTask.
            Add(113664, "SC_019", card =>
            {
                Require(card, "SC_019", CardType.LOCATION, 3, 0, 3, CardClass.WARLOCK, Rarity.COMMON);
                Require(card.Health == 3 && card.Deathrattle && card[ZergTag] == 1 && card[GameTag.BATTLECRY] == 0,
                    "SC_019", "Zerg Location with Deathrattle");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.None,
                        Task = ComplexTask.Create(
                            new DamageTask(1, EntityType.ENEMIES),
                            new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                    },
                    DeathrattleTask = new SummonTask("SC_006")
                };
            });
            // [SC_006] Ultralisk - 8-mana 8/8 Warlock Zerg token with Rush (printed keyword).
            Add(112854, "SC_006", card =>
            {
                Require(card, "SC_006", CardType.MINION, 8, 8, 8, CardClass.WARLOCK, Rarity.INVALID, collectible: false);
                Require(card.Rush && card[ZergTag] == 1 && card.Races.Count == 0 && card[GameTag.BATTLECRY] == 0,
                    "SC_006", "non-collectible Zerg Rush token");
                card.Power = new Power();
            });

            // [SC_021] Evolution Chamber - 2-mana Hunter Common Zerg spell:
            // Give your minions +1 Attack. Give your Zerg an extra +1/+1.
            // Non-Zerg friendly minions get the printed SC_021e2 Primal Evolution (+1 Attack); friendly Zerg minions
            // (tag 3457) get the printed SC_021e Perfect Evolution (+2/+1), i.e. the base +1 Attack plus +1/+1.
            Add(113671, "SC_021", card =>
            {
                Require(card, "SC_021", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.COMMON);
                Require(card[ZergTag] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "SC_021", "Zerg spell");
                card.Power = new Power { PowerTask = new CustomTask(EvolutionChamber) };
            });
            // [SC_021e] Perfect Evolution - +2/+1 (Zerg minions).
            Add(113705, "SC_021e", card =>
            {
                RequireEnchant(card, "SC_021e", CardClass.HUNTER, "Perfect Evolution", "+2/+1.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });
            // [SC_021e2] Primal Evolution - +1 Attack (non-Zerg minions and the base bonus).
            Add(114028, "SC_021e2", card =>
            {
                RequireEnchant(card, "SC_021e2", CardClass.HUNTER, "Primal Evolution", "+1 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [SC_750] Chrono Boost - 4-mana multi-class (Druid/Mage/Priest/Rogue) Common Protoss spell:
            // Draw 2 Protoss cards. Summon a 3/4 Zealot with Charge.
            // DrawFromDeck filters the actual deck by the printed Protoss tag 3469; the summon is the printed SC_751t.
            Add(113163, "SC_750", card =>
            {
                Require(card, "SC_750", CardType.SPELL, 4, 0, 0, CardClass.INVALID, Rarity.COMMON);
                Require(card[ProtossTag] == 1 && card[(GameTag)476] == 106, "SC_750", "Protoss multi-class spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.DrawFromDeck(2, new SelfCondition(p => p.Card[ProtossTag] == 1)),
                        new SummonTask("SC_751t"))
                };
            });
            // [SC_751t] Zealot - 3-mana 3/4 multi-class Protoss token with Charge (printed keyword).
            Add(113732, "SC_751t", card =>
            {
                Require(card, "SC_751t", CardType.MINION, 3, 3, 4, CardClass.INVALID, Rarity.INVALID, collectible: false);
                Require(card[GameTag.CHARGE] == 1 && card[ProtossTag] == 1 && card.Races.Count == 0 && card[GameTag.BATTLECRY] == 0,
                    "SC_751t", "non-collectible Charge Protoss token");
                card.Power = new Power();
            });

            // [SC_764] Sentry - 2-mana 2/2 Priest Common Protoss Mechanical minion with Lifesteal:
            // Deathrattle: Your Protoss minions cost (1) less this game. Feeds the existing SC_753/SC_755 cost rule
            // (CostRules.GrantProtossMinionDiscount, official SC_755e controller attachment); only Protoss minion cards
            // are discounted, Protoss spells and non-Protoss minions are untouched.
            Add(113738, "SC_764", card =>
            {
                Require(card, "SC_764", CardType.MINION, 2, 2, 2, CardClass.PRIEST, Rarity.COMMON);
                Require(card[GameTag.LIFESTEAL] == 1 && card.Deathrattle && card[ProtossTag] == 1 && card[GameTag.BATTLECRY] == 0,
                    "SC_764", "Lifesteal Deathrattle Protoss minion");
                card.Power = new Power { DeathrattleTask = new CustomTask(Sentry) };
            });

            // ================================================================ "The next Draenei you play" family
            // Every source is itself a Draenei minion, so its own Battlecry runs after the pre-play snapshot: the
            // source never receives its own pending effect, while any effect that was pending before it was played
            // still applies to it. Pending effects are consumed only by a Draenei minion that is actually played
            // (never by summons/copies) and persist across turns.

            // [GDB_720] Starlight Wanderer - 1-mana 2/1 Neutral Common Draenei:
            // Battlecry: The next Draenei you play gains +2/+1.
            Add(110559, "GDB_720", card =>
            {
                Require(card, "GDB_720", CardType.MINION, 1, 2, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_720", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => c[PendWanderer] += 1) };
            });
            // [GDB_720e1] Sparkling Starlight - +2/+1.
            Add(110561, "GDB_720e1", card =>
            {
                RequireEnchant(card, "GDB_720e1", CardClass.NEUTRAL, "Sparkling Starlight", "+2/+1.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });

            // [GDB_861] Stranded Spaceman - 2-mana 2/3 Neutral Common Draenei:
            // Battlecry: The next Draenei you play gains +2 Health and Rush.
            Add(111181, "GDB_861", card =>
            {
                Require(card, "GDB_861", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_861", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => c[PendSpaceman] += 1) };
            });
            // [GDB_861e2] To the Rescue! - +2 Health and Rush.
            Add(114242, "GDB_861e2", card =>
            {
                RequireEnchant(card, "GDB_861e2", CardClass.NEUTRAL, "To the Rescue!", "+2 Health and <b>Rush</b>.");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2), Effects.Rush) };
            });

            // [GDB_232] Unyielding Vindicator - 4-mana 5/4 Warrior Common Draenei:
            // Battlecry: The next Draenei you play gives your hero its Attack for that turn.
            Add(110914, "GDB_232", card =>
            {
                Require(card, "GDB_232", CardType.MINION, 4, 5, 4, CardClass.WARRIOR, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_232", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => c[PendHeroAttack] += 1) };
            });
            // [GDB_232e2] Vindicator's Power - Increased Attack this turn (script value = the minion's Attack).
            Add(110916, "GDB_232e2", card =>
            {
                RequireEnchant(card, "GDB_232e2", CardClass.WARRIOR, "Vindicator's Power", "Increased Attack this turn.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true } };
            });

            // [GDB_229] Expedition Sergeant - 3-mana 3/4 Warrior Rare Draenei:
            // Battlecry: The next Draenei you play immediately attacks a random enemy.
            Add(110904, "GDB_229", card =>
            {
                Require(card, "GDB_229", CardType.MINION, 3, 3, 4, CardClass.WARRIOR, Rarity.RARE);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_229", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => c[PendAttackNow] += 1) };
            });

            // [GDB_135] Ingenious Artificer - 4-mana 4/5 Mage Rare Draenei:
            // Battlecry: The next Draenei you play refreshes Mana Crystals equal to its Attack.
            Add(111346, "GDB_135", card =>
            {
                Require(card, "GDB_135", CardType.MINION, 4, 4, 5, CardClass.MAGE, Rarity.RARE);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_135", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => c[PendRefresh] += 1) };
            });

            // [GDB_444] Planetary Navigator - 2-mana 3/2 Shaman Rare Draenei:
            // Battlecry: The next Draenei you play costs (2) less, but has Overload: (2).
            // The discount is a race-filtered one-use CostRules rule consumed at payment; the Overload is booked on
            // that same Draenei when it is played (OnMinionPlayed) through the shared Overload counters/triggers.
            Add(110865, "GDB_444", card =>
            {
                Require(card, "GDB_444", CardType.MINION, 2, 3, 2, CardClass.SHAMAN, Rarity.RARE);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_444", "Draenei Battlecry body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        CostRules.AddNextCardRule(c, race: Race.DRAENEI, reduction: 2);
                        c[PendOverload] += 2;
                    })
                };
            });

            // [GDB_455] Askara - 4-mana 4/4 Priest Legendary Draenei:
            // Battlecry: The next two Draenei you play summon a copy of themselves.
            // A new Askara effect enters the "fresh" state; when a Draenei is played, fresh + waiting effects each
            // summon a copy, old waiting effects expire and old fresh effects move to waiting (new Askara effects
            // added by that play's own Battlecry stay fresh for later Draenei).
            Add(111020, "GDB_455", card =>
            {
                Require(card, "GDB_455", CardType.MINION, 4, 4, 4, CardClass.PRIEST, Rarity.LEGENDARY);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1,
                    "GDB_455", "Legendary Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => c[PendCopyFresh] += 1) };
            });

            // ================================================================ Asteroid package
            // GDB_430 Asteroid is a Casts When Drawn spell: its TopdeckTask (and PowerTask) is cast by the shared
            // draw pipeline for a real draw. Its damage is 2 plus the controller's permanent GDB_434 upgrade count
            // and, because the printed text is "Deal $@ damage", scales with Spell Damage at resolution.

            // [GDB_430] Asteroid - 1-mana Neutral non-collectible spell: Casts When Drawn. Deal $@ damage to a random enemy.
            Add(110737, "GDB_430", card =>
            {
                Require(card, "GDB_430", CardType.SPELL, 1, 0, 0, CardClass.NEUTRAL, Rarity.INVALID, collectible: false);
                Require(card[GameTag.CASTSWHENDRAWN] == 1, "GDB_430", "Casts When Drawn token");
                var cast = new CustomTask(AsteroidCast);
                card.Power = new Power { PowerTask = cast, TopdeckTask = cast };
            });

            // [GDB_434] Bolide Behemoth - 4-mana 3/6 Shaman Epic Elemental:
            // Battlecry: Your Asteroids deal 1 more damage this game. Spellburst: Shuffle 3 of them into your deck.
            Add(110743, "GDB_434", card =>
            {
                Require(card, "GDB_434", CardType.MINION, 4, 3, 6, CardClass.SHAMAN, Rarity.EPIC);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.SPELLBURST] == 1,
                    "GDB_434", "Elemental Battlecry Spellburst body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, k) => c[AsteroidBonus] += 1),
                    Trigger = SpellburstRules.AfterSpell(new AddCardTo("GDB_430", EntityType.DECK, 3))
                };
            });

            // [GDB_435] Moonstone Mauler - 2-mana 2/2 Neutral Common Elemental:
            // Battlecry: Shuffle 3 Asteroids into your deck that deal @ damage to a random enemy when drawn.
            Add(110744, "GDB_435", card =>
            {
                Require(card, "GDB_435", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_435", "Elemental Battlecry body");
                card.Power = new Power { PowerTask = new AddCardTo("GDB_430", EntityType.DECK, 3) };
            });

            // [GDB_445] Meteor Storm - 6-mana Shaman Rare Nature spell:
            // Deal $5 damage to all minions. Shuffle 5 Asteroids into your deck.
            Add(110872, "GDB_445", card =>
            {
                Require(card, "GDB_445", CardType.SPELL, 6, 0, 0, CardClass.SHAMAN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 4, "GDB_445", "Nature spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(5, EntityType.ALLMINIONS, spellDmg: true),
                        new AddCardTo("GDB_430", EntityType.DECK, 5))
                };
            });

            // [GDB_901] Ultraviolet Breaker - 3-mana 3/2 Shaman Common Elemental:
            // Battlecry: Deal 3 damage to an enemy minion. Shuffle 3 Asteroids into your deck.
            Add(113677, "GDB_901", card =>
            {
                Require(card, "GDB_901", CardType.MINION, 3, 3, 2, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_901", "Elemental Battlecry body");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET),
                        new AddCardTo("GDB_430", EntityType.DECK, 3))
                };
            });

            // ================================================================ Triggers, buffs and conditional bodies

            // [GDB_134] Arkwing Pilot - 6-mana 4/3 Mage Rare Draenei:
            // At the end of your turn, deal 3 damage to a random enemy.
            // Spellburst: Summon an Arkwing Pilot. A MultiTrigger carries both the TURN_END trigger and the shared
            // Spellburst listener; the summoned copy enters with a fresh Spellburst for later spells.
            Add(111345, "GDB_134", card =>
            {
                Require(card, "GDB_134", CardType.MINION, 6, 4, 3, CardClass.MAGE, Rarity.RARE);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.SPELLBURST] == 1,
                    "GDB_134", "Draenei end-of-turn Spellburst body");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TURN_END)
                        {
                            SingleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 3)
                        },
                        SpellburstRules.AfterSpell(new SummonTask("GDB_134")))
                };
            });

            // [GDB_877] Escape Pod - 3-mana 2/1 Neutral Common with Rush:
            // Deathrattle: Give adjacent minions +1/+1 and Rush. IncludeAdjacentTask(SOURCE) snapshots the immediate
            // neighbors before death processing and hands them to the printed GDB_877e enchantment.
            Add(111410, "GDB_877", card =>
            {
                Require(card, "GDB_877", CardType.MINION, 3, 2, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Rush && card.Deathrattle && card[GameTag.BATTLECRY] == 0, "GDB_877", "Rush Deathrattle body");
                // Deathrattle adjacency: record the dying minion's position gap through the shared DeathContextRules
                // anchor (the same mechanism Vaultkeeper BE_151 uses for its battlecry/deathrattle neighbour buff).
                card.Tags[DeathContextRules.PositionAnchor] = 1;
                card.Power = new Power { DeathrattleTask = new CustomTask(EscapePod) };
            });
            // [GDB_877e] Escaping - +1/+1 and Rush.
            Add(111411, "GDB_877e", card =>
            {
                RequireEnchant(card, "GDB_877e", CardClass.NEUTRAL, "Escaping", "+1/+1 and <b>Rush</b>.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1), Effects.Rush) };
            });

            // [GDB_440] Mystified To'cha - 4-mana 4/2 Priest Epic:
            // Battlecry: If the combined Health of both heroes is exactly 42, set your hero's Health to 42.
            Add(110839, "GDB_440", card =>
            {
                Require(card, "GDB_440", CardType.MINION, 4, 4, 2, CardClass.PRIEST, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 1 && card.Races.Count == 0, "GDB_440", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(MystifiedTocha) };
            });

            // [GDB_231] Crystalline Greatmace - 2-mana 2/2 Warrior Rare weapon:
            // After your hero attacks, give all Draenei in your hand +2 Attack.
            Add(110911, "GDB_231", card =>
            {
                Require(card, "GDB_231", CardType.WEAPON, 2, 2, 2, CardClass.WARRIOR, Rarity.RARE);
                Require(card[GameTag.TRIGGER_VISUAL] == 1, "GDB_231", "weapon trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new CustomTask(BuffHandDraeneiGreatmace)
                    }
                };
            });
            // [GDB_231e] Vindication - +2 Attack.
            Add(110913, "GDB_231e", card =>
            {
                RequireEnchant(card, "GDB_231e", CardClass.WARRIOR, "Vindication", "+2 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });

            // [GDB_122] Infernal Stratagem - 3-mana Warlock Rare Fel spell:
            // Give a minion +3/+3. If it's a Demon, your next one costs (2) less.
            // The buff uses GDB_122e; a Demon target schedules a persistent race-filtered CostRules one-use rule for
            // the next Demon card played from hand.
            Add(111139, "GDB_122", card =>
            {
                Require(card, "GDB_122", CardType.SPELL, 3, 0, 0, CardClass.WARLOCK, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 7, "GDB_122", "Fel spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(InfernalStratagem) };
            });
            // [GDB_122e] Infernal Strategy - +3/+3.
            Add(111274, "GDB_122e", card =>
            {
                RequireEnchant(card, "GDB_122e", CardClass.WARLOCK, "Infernal Strategy", "+3/+3.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) };
            });

            // [GDB_870] Eredar Skulker - 2-mana 1/3 Rogue Rare Demon:
            // Combo and Spellburst: Gain +2 Attack and Stealth. The Combo branch is Power.ComboTask; the Spellburst
            // branch is the shared AfterSpell listener; both run the same GDB_870e2 +2 Attack and Stealth grant.
            Add(111263, "GDB_870", card =>
            {
                Require(card, "GDB_870", CardType.MINION, 2, 1, 3, CardClass.ROGUE, Rarity.RARE);
                Require(card[GameTag.COMBO] == 1 && card[GameTag.SPELLBURST] == 1 && card.IsRace(Race.DEMON),
                    "GDB_870", "Combo Spellburst Demon body");
                card.Power = new Power
                {
                    ComboTask = new CustomTask(GrantSkulker),
                    Trigger = SpellburstRules.AfterSpell(new CustomTask(GrantSkulker))
                };
            });
            // [GDB_870e2] Skulking - +2 Attack.
            Add(115185, "GDB_870e2", card =>
            {
                RequireEnchant(card, "GDB_870e2", CardClass.NEUTRAL, "Skulking", "+2 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });

            // [GDB_476] Suffocate - 4-mana Death Knight Common Shadow spell:
            // Destroy a minion. If you're building a Starship, also destroy a random neighbor.
            // The adjacent neighbors are snapshotted before the centre is destroyed; when building, one still-alive
            // neighbor is chosen at random and destroyed as well.
            Add(111979, "GDB_476", card =>
            {
                Require(card, "GDB_476", CardType.SPELL, 4, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "GDB_476", "Shadow spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Suffocate) };
            });

            // [GDB_237] Alien Encounters - 5-mana Hunter Rare spell:
            // Summon two 2/5 Beasts with Taunt. Costs (1) less for each card you Discovered this game.
            // The adaptive cost counts the controller's completed Discover facts (each selected card, including
            // keep-all Discoveries); the summons are the printed GDB_237t Snacking Scrunguk tokens.
            Add(112045, "GDB_237", card =>
            {
                Require(card, "GDB_237", CardType.SPELL, 5, 0, 0, CardClass.HUNTER, Rarity.RARE);
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new SummonTask("GDB_237t", 2),
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Discoveries()
                        .Where(f => f.ControllerId == p.Controller.Id)
                        .Sum(f => f.DefinitionsKnown ? f.SelectedDefinitions.Count : f.SelectionIds.Count))
                };
            });
            // [GDB_237t] Snacking Scrunguk - 3-mana 2/5 Hunter Beast token with Taunt.
            Add(112046, "GDB_237t", card =>
            {
                Require(card, "GDB_237t", CardType.MINION, 3, 2, 5, CardClass.HUNTER, Rarity.INVALID, collectible: false);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card.Taunt && card[GameTag.BATTLECRY] == 0,
                    "GDB_237t", "non-collectible Taunt Beast token");
                card.Power = new Power();
            });

            // [GDB_301] Supernova - 8-mana Mage Epic Fire spell: Fill your hand with random Fire spells. They cost (1).
            Add(111896, "GDB_301", card =>
            {
                Require(card, "GDB_301", CardType.SPELL, 8, 0, 0, CardClass.MAGE, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "GDB_301", "Fire spell");
                card.Power = new Power { PowerTask = new CustomTask(Supernova) };
            });

            // ================================================================ Protoss / Zerg remaining spells and bodies

            // [SC_783] Void Ray - 3-mana 3/2 multi-class (Druid/Mage/Priest/Rogue) Rare Protoss Mechanical minion:
            // Rush, Divine Shield. Battlecry: If this costs (0), gain +2/+2.
            // The committed payment tag TAG_LAST_KNOWN_COST_IN_HAND holds the paid cost during resolution, so a
            // Void Ray paid at (0) receives the printed SC_783e Prismatic Alignment +2/+2.
            Add(113733, "SC_783", card =>
            {
                Require(card, "SC_783", CardType.MINION, 3, 3, 2, CardClass.INVALID, Rarity.RARE);
                Require(card.Rush && card.DivineShield && card[ProtossTag] == 1 && card[GameTag.BATTLECRY] == 1,
                    "SC_783", "Protoss Rush Divine Shield Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(VoidRay) };
            });
            // [SC_783e] Prismatic Alignment - +2/+2.
            Add(118198, "SC_783e", card =>
            {
                RequireEnchant(card, "SC_783e", CardClass.PALADIN, "Prismatic Alignment", "+2/+2.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
            });

            // [SC_760] Resonance Coil - 3-mana Mage Common Protoss spell:
            // Deal $5 damage to a minion. Get a random Protoss spell.
            Add(113181, "SC_760", card =>
            {
                Require(card, "SC_760", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.COMMON);
                Require(card[ProtossTag] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "SC_760", "Protoss spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(ResonanceCoil) };
            });

            // [SC_761] Blink - 2-mana Rogue Common Protoss spell:
            // Draw a Protoss minion. Combo: It costs (2) less. Draws the actual random Protoss minion from the deck;
            // when the Rogue already played a card this turn, the drawn card gets a permanent -2 cost modifier.
            Add(113192, "SC_761", card =>
            {
                Require(card, "SC_761", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.COMMON);
                Require(card[ProtossTag] == 1 && card[GameTag.COMBO] == 1 && card[GameTag.SPELL_SCHOOL] == 0,
                    "SC_761", "Protoss Combo spell");
                // Combo spells activate ComboTask instead of PowerTask when Combo is active; the base draw always
                // happens, so both branches run the same task (the task applies the discount only when Combo is active).
                card.Power = new Power { PowerTask = new CustomTask(Blink), ComboTask = new CustomTask(Blink) };
            });

            // [SC_015] Nydus Worm - 3-mana multi-class (DK/DH/Hunter/Warlock) Common Zerg spell:
            // Draw two Zerg cards. They cost (1) less. DrawFromDeck filters the actual deck by the printed Zerg tag
            // 3457; each drawn card still in hand receives a permanent -1 cost modifier.
            Add(113576, "SC_015", card =>
            {
                Require(card, "SC_015", CardType.SPELL, 3, 0, 0, CardClass.INVALID, Rarity.COMMON);
                Require(card[ZergTag] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "SC_015", "Zerg multi-class spell");
                card.Power = new Power { PowerTask = new CustomTask(NydusWorm) };
            });

            // [SC_008] Hydralisk - 3-mana 4/2 Hunter Rare Zerg:
            // Battlecry: Deal 2 damage to a random enemy. Repeat for each other Zerg minion you control.
            Add(112859, "SC_008", card =>
            {
                Require(card, "SC_008", CardType.MINION, 3, 4, 2, CardClass.HUNTER, Rarity.RARE);
                Require(card[ZergTag] == 1 && card[GameTag.BATTLECRY] == 1, "SC_008", "Zerg Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Hydralisk) };
            });

            // ================================================================ Triggers, equipment and Mage draw/destroy

            // [GDB_330] Ur'zul Rager - 3-mana 5/1 Neutral Common Demon with Lifesteal:
            // Spellburst: Attack a random enemy minion. One enemy minion is attacked immediately through AttackTask;
            // the attack is a real combat exchange (retaliation, Lifesteal and deaths all resolve normally).
            Add(112028, "GDB_330", card =>
            {
                Require(card, "GDB_330", CardType.MINION, 3, 5, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DEMON) && card[GameTag.LIFESTEAL] == 1 && card[GameTag.SPELLBURST] == 1
                    && card[GameTag.BATTLECRY] == 0, "GDB_330", "Lifesteal Spellburst Demon body");
                card.Power = new Power { Trigger = SpellburstRules.AfterSpell(new CustomTask(UrzulRager)) };
            });

            // [GDB_230] Stalwart Avenger - 4-mana 7/2 Warrior Epic: Immune while attacking (printed tag 373).
            // At the end of EACH turn, swap this minion's Attack and Health. A triggered EitherTurn TURN_END swap uses
            // the shared SwapAttackHealthTask with the printed GDB_230e Stance Swap enchantment actor.
            Add(110910, "GDB_230", card =>
            {
                Require(card, "GDB_230", CardType.MINION, 4, 7, 2, CardClass.WARRIOR, Rarity.EPIC);
                Require(card[GameTag.IMMUNE_WHILE_ATTACKING] == 1 && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.BATTLECRY] == 0, "GDB_230", "Immune-while-attacking swap-trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = new SwapAttackHealthTask(EntityType.SOURCE, "GDB_230e")
                    }
                };
            });
            // [GDB_230e] Stance Swap - Attack and Health swapped (visual/copy actor for SwapAttackHealthTask).
            Add(110936, "GDB_230e", card =>
            {
                RequireEnchant(card, "GDB_230e", CardClass.WARRIOR, "Stance Swap", "Attack and Health swapped.");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(0)) { UseScriptTag = true } };
            });

            // [GDB_878] Braingill - 2-mana 2/1 Neutral Common Murloc:
            // Battlecry: Give your other Murlocs "Deathrattle: Draw a card."
            // The official GDB_878e enchantment carries a DeathrattleTask; the shared death processing runs it when the
            // enchanted Murloc dies.
            Add(111415, "GDB_878", card =>
            {
                Require(card, "GDB_878", CardType.MINION, 2, 2, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "GDB_878", "Murloc Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Braingill) };
            });
            // [GDB_878e] MRGLGIGA BRAIN - Deathrattle: Draw a card.
            Add(111416, "GDB_878e", card =>
            {
                RequireEnchant(card, "GDB_878e", CardClass.NEUTRAL, "MRGLGIGA BRAIN", "<b>Deathrattle:</b> Draw a card.");
                card.Power = new Power { DeathrattleTask = new DrawTask(1) };
            });

            // [GDB_123] Abduction Ray - 1-mana Warlock Common Shadow spell with the printed NON_KEYWORD_ECHO tag:
            // Get a random Demon. Reduce its Cost by (2). Repeatable this turn. The shared Echo repeat-copy path adds a
            // temporary repeatable copy after each cast; the random Demon comes from the match hand pool.
            Add(111169, "GDB_123", card =>
            {
                Require(card, "GDB_123", CardType.SPELL, 1, 0, 0, CardClass.WARLOCK, Rarity.COMMON);
                Require(card[GameTag.NON_KEYWORD_ECHO] == 1 && card[GameTag.SPELL_SCHOOL] == 6, "GDB_123", "Repeatable Shadow spell");
                card.Power = new Power { PowerTask = new CustomTask(AbductionRay) };
            });

            // [GDB_132] Relentless Wrathguard - 3-mana 4/2 Neutral Rare Demon:
            // Battlecry: Deal 2 damage to an enemy minion. If it dies, Discover a Demon.
            Add(111330, "GDB_132", card =>
            {
                Require(card, "GDB_132", CardType.MINION, 3, 4, 2, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "GDB_132", "Demon Battlecry body");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(RelentlessWrathguard) };
            });

            // [GDB_303] Blasteroid - 3-mana 3/4 Mage Common Elemental:
            // Battlecry: Shuffle 5 random Fire spells into your deck. They cost (2) less.
            Add(111899, "GDB_303", card =>
            {
                Require(card, "GDB_303", CardType.MINION, 3, 3, 4, CardClass.MAGE, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_303", "Elemental Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Blasteroid) };
            });

            // [GDB_302] Blazing Accretion - 3-mana 3/1 Mage Rare Elemental:
            // Battlecry: Destroy the top 3 cards of your deck. Any Fire spells or Elementals are drawn instead.
            Add(111897, "GDB_302", card =>
            {
                Require(card, "GDB_302", CardType.MINION, 3, 3, 1, CardClass.MAGE, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_302", "Elemental Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(BlazingAccretion) };
            });

            // ================================================================ Remaining Zerg bodies and Protoss Mothership

            // [SC_002] Infestor - 3-mana 4/2 Death Knight Rare Zerg:
            // Deathrattle: Your Zerg minions have +1 Attack for the rest of the game. The Deathrattle attaches the
            // printed SC_002e controller aura ("For the Swarm"), which grants SC_002e2 +1 Attack to every friendly Zerg
            // minion on the board and to Zerg minions summoned later; it persists across turns (not a one-turn effect).
            Add(112830, "SC_002", card =>
            {
                Require(card, "SC_002", CardType.MINION, 3, 4, 2, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card.Deathrattle && card[ZergTag] == 1 && card[GameTag.BATTLECRY] == 0, "SC_002", "Zerg Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(Infestor) };
            });
            // [SC_002e] For the Swarm - controller-scoped permanent Zerg +1 Attack aura.
            Add(112832, "SC_002e", card =>
            {
                RequireEnchant(card, "SC_002e", CardClass.DEATHKNIGHT, "For the Swarm", "For the rest of the game, your Zerg have +1 Attack.");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.BOARD, "SC_002e2")
                    {
                        Restless = true,
                        Condition = new SelfCondition(p => p is Minion && p.Card[ZergTag] != 0)
                    }
                };
            });
            // [SC_002e2] For the Swarm! - +1 Attack granted to each friendly Zerg minion.
            Add(113566, "SC_002e2", card =>
            {
                RequireEnchant(card, "SC_002e2", CardClass.DEATHKNIGHT, "For the Swarm!", "+1 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [SC_009] Lurker - 4-mana 2/6 Demon Hunter Rare Zerg:
            // After a friendly minion attacks, deal 1 damage to a random enemy (or 2 if your minion is a Zerg).
            // AFTER_ATTACK with TriggerSource.MINIONS fires for friendly attackers; the event source identifies the
            // attacker so a Zerg attacker deals 2 and any other friendly attacker deals 1.
            Add(112862, "SC_009", card =>
            {
                Require(card, "SC_009", CardType.MINION, 4, 2, 6, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[ZergTag] == 1 && card[GameTag.TRIGGER_VISUAL] == 1, "SC_009", "Zerg attack trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask(LurkerStrike)
                    }
                };
            });

            // [SC_012] Roach - 2-mana 2/2 Hunter Rare Zerg:
            // When you draw this, get a copy of it. Battlecry: If you control another Zerg minion, gain +1/+2.
            // The DRAW trigger is armed by TriggerActivation.HAND when the drawn card enters the hand, then fires on
            // the draw event for this card (SELF); opening-hand deals are excluded by the engine's DRAW step guard.
            Add(112872, "SC_012", card =>
            {
                Require(card, "SC_012", CardType.MINION, 2, 2, 2, CardClass.HUNTER, Rarity.RARE);
                Require(card[ZergTag] == 1 && card[GameTag.BATTLECRY] == 1 && !card.Deathrattle, "SC_012", "Zerg Battlecry body with draw trigger");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(RoachBattlecry),
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(RoachDrawn)
                    }
                };
            });
            // [SC_012e] Adaptive Plating - +1/+2.
            Add(118189, "SC_012e", card =>
            {
                RequireEnchant(card, "SC_012e", CardClass.HUNTER, "Adaptive Plating", "+1/+2.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // [SC_762] Mothership - 12-mana 10/10 Priest Epic Protoss with Taunt:
            // Battlecry and Deathrattle: Get two random Protoss minions. Two independent picks from the collectible
            // implemented Protoss minions (source excluded), added to hand while there is room.
            Add(113203, "SC_762", card =>
            {
                Require(card, "SC_762", CardType.MINION, 12, 10, 10, CardClass.PRIEST, Rarity.EPIC);
                Require(card.Taunt && card.Deathrattle && card[GameTag.BATTLECRY] == 1 && card[ProtossTag] == 1,
                    "SC_762", "Taunt Protoss Battlecry/Deathrattle body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(MothershipGift),
                    DeathrattleTask = new CustomTask(MothershipGift)
                };
            });

            // ================================================================ Increment 6: Spellburst, Discover, swap and deck trim

            // [GDB_106] Guiding Figure - 2-mana 3/2 Death Knight Epic Starship Piece:
            // Spellburst: Trigger a random friendly minion's Deathrattle. One friendly minion with a printed or granted
            // Deathrattle is chosen at random and its Deathrattle is activated without killing it (the Deathrattle
            // listener on this minion is spent by the shared Spellburst rule).
            Add(110117, "GDB_106", card =>
            {
                Require(card, "GDB_106", CardType.MINION, 2, 3, 2, CardClass.DEATHKNIGHT, Rarity.EPIC);
                Require(card[GameTag.SPELLBURST] == 1 && IsStarshipPiece(card) && card[GameTag.BATTLECRY] == 0,
                    "GDB_106", "Spellburst Starship Piece body");
                card.Power = new Power { Trigger = SpellburstRules.AfterSpell(new CustomTask(GuidingFigure)) };
            });

            // [GDB_443] Cosmonaut - 7-mana 5/5 Shaman Common Draenei:
            // Battlecry: Discover a spell from your deck. Reduce its Cost by (5).
            Add(110852, "GDB_443", card =>
            {
                Require(card, "GDB_443", CardType.MINION, 7, 5, 5, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_443", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = CosmonautRecipe };
            });

            // [GDB_874] Astrobiologist - 2-mana 2/2 Neutral Common Draenei:
            // Battlecry: At the start of your next turn, Discover a spell. The Battlecry attaches the printed GDB_874e
            // timer to the controller; its TURN_START trigger fires at the controller's next turn start, opens a
            // normal Discover-a-spell choice and removes itself after firing.
            Add(111412, "GDB_874", card =>
            {
                Require(card, "GDB_874", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_874", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Astrobiologist) };
            });
            // [GDB_874e] Astrobiologist - Discover a spell next turn (one-shot controller-attached TURN_START timer).
            Add(111413, "GDB_874e", card =>
            {
                RequireEnchant(card, "GDB_874e", CardClass.NEUTRAL, "Astrobiologist", "<b>Discover</b> a spell next turn.");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        RemoveAfterTriggered = true,
                        SingleTask = new DiscoverTask(CardType.SPELL)
                    }
                };
            });

            // [GDB_456] Spontaneous Combustion - 2-mana Mage Common Fire spell:
            // Deal $4 damage to a random enemy. If you played an Elemental last turn, choose the target.
            // The printed conditional target requirement (REQ_TARGET_IF_AVAILABE_AND_ELEMENTAL_PLAYED_LAST_TURN)
            // combined with REQ_ENEMY_TARGET offers an enemy-character target only in that case; otherwise the spell
            // resolves on a random enemy. Spell Damage scales the $4 either way.
            Add(111067, "GDB_456", card =>
            {
                Require(card, "GDB_456", CardType.SPELL, 2, 0, 0, CardClass.MAGE, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "GDB_456", "Fire spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABE_AND_ELEMENTAL_PLAYED_LAST_TURN, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SpontaneousCombustion) };
            });

            // [GDB_882] Cosmic Phenomenon - 5-mana Druid Epic Arcane spell:
            // Summon three 2/3 Elementals with Taunt. If your board is full, give your minions +1/+1.
            // Up to three GDB_882t Living Pulsars are summoned; when the friendly board is full after the summons
            // (including when it was already full), every friendly minion receives the printed GDB_882e +1/+1.
            Add(114581, "GDB_882", card =>
            {
                Require(card, "GDB_882", CardType.SPELL, 5, 0, 0, CardClass.DRUID, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 1, "GDB_882", "Arcane spell");
                card.Power = new Power { PowerTask = new CustomTask(CosmicPhenomenon) };
            });
            // [GDB_882t] Living Pulsar - 2-mana 2/3 Druid Elemental token with Taunt.
            Add(114583, "GDB_882t", card =>
            {
                Require(card, "GDB_882t", CardType.MINION, 2, 2, 3, CardClass.DRUID, Rarity.INVALID, collectible: false);
                Require(!card.Collectible && card.IsRace(Race.ELEMENTAL) && card.Taunt && card[GameTag.BATTLECRY] == 0,
                    "GDB_882t", "non-collectible Taunt Elemental token");
                card.Power = new Power();
            });
            // [GDB_882e] Phenomenal - +1/+1.
            Add(114640, "GDB_882e", card =>
            {
                RequireEnchant(card, "GDB_882e", CardClass.DRUID, "Phenomenal", "+1/+1.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // [SC_023] Spine Crawler - 2-mana 1/6 Warlock Common Zerg: Taunt. Can't attack.
            // Has +3 Attack if you control a location. The printed Can't attack restriction is set through the shared
            // Card.SetPrintedCantAttack helper; a restless BOARD aura adds Effects.Attack_N(3) only to this minion
            // while its controller controls at least one location.
            Add(113673, "SC_023", card =>
            {
                Require(card, "SC_023", CardType.MINION, 2, 1, 6, CardClass.WARLOCK, Rarity.COMMON);
                Require(card.Taunt && card[ZergTag] == 1 && card[GameTag.CANT_ATTACK] == 0 && card[GameTag.AURA] == 0,
                    "SC_023", "Zerg Taunt body");
                card.SetPrintedCantAttack();
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.BOARD, Effects.Attack_N(3))
                    {
                        Restless = true,
                        Condition = new SelfCondition(p => p is Minion m && m.Card.Id == "SC_023"
                            && m.Controller.BoardZone.GetLocations().Length > 0)
                    }
                };
            });

            // [GDB_477] The 8 Hands From Beyond - 8-mana 8/8 Death Knight Legendary:
            // Battlecry: Destroy both players' decks EXCEPT the 8 highest Cost cards in each.
            Add(112048, "GDB_477", card =>
            {
                Require(card, "GDB_477", CardType.MINION, 8, 8, 8, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1, "GDB_477", "Legendary Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(EightHands) };
            });

            // ================================================================ Increment 7: Holy gifts, Bonus Effects, Bad Omen and Protoss Templars

            // [GDB_862] Galactic Crusader - 7-mana 3/9 Neutral Rare Draenei with Taunt:
            // Deathrattle: Get two random Holy spells. They cost (3) less. Two independent picks from the collectible
            // implemented Holy spells (spell school 5), each added to hand with a permanent -3 cost while there is room.
            Add(111182, "GDB_862", card =>
            {
                Require(card, "GDB_862", CardType.MINION, 7, 3, 9, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.Taunt && card.Deathrattle && card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 0,
                    "GDB_862", "Taunt Draenei Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(GalacticCrusader) };
            });

            // [GDB_876] Scrounging Shipwright - 2-mana 3/2 Rogue Common Draenei:
            // Battlecry: Get a random Starship Piece from another class. Only collectible implemented Starship Pieces
            // whose printed class is neither Rogue nor Neutral are eligible.
            Add(111386, "GDB_876", card =>
            {
                Require(card, "GDB_876", CardType.MINION, 2, 3, 2, CardClass.ROGUE, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_876", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(ScroungingShipwright) };
            });

            // [GDB_875] Spacerock Collector - 1-mana 2/1 Rogue Common Draenei:
            // Battlecry: Your next Combo card costs (1) less. Attaches the printed GDB_875e Rock Collection enchantment
            // to the controller; its HAND aura reduces Combo cards by (1) until a friendly Combo card is played.
            Add(111338, "GDB_875", card =>
            {
                Require(card, "GDB_875", CardType.MINION, 1, 2, 1, CardClass.ROGUE, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_875", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("GDB_875e", EntityType.CONTROLLER) };
            });
            // [GDB_875e] Rock Collection - Your next Combo card costs (1) less.
            Add(111339, "GDB_875e", card =>
            {
                RequireEnchant(card, "GDB_875e", CardClass.ROGUE, "Rock Collection", "Your next Combo card costs (1) less.");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsComboCard },
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = SelfCondition.IsComboCard,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [GDB_321] Mutating Lifeform - 5-mana 3/8 Neutral Epic:
            // After this survives damage, gain a random Bonus Effect. The shared TAKE_DAMAGE self trigger checks that
            // the minion is still on the board alive; BonusEffects.GiveRandom grants one eligible keyword from the
            // official 8-keyword pool using its TTN_719e* actors.
            Add(111982, "GDB_321", card =>
            {
                Require(card, "GDB_321", CardType.MINION, 5, 3, 8, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0 && card[GameTag.AURA] == 0,
                    "GDB_321", "survives-damage trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(MutatingLifeform)
                    }
                };
            });

            // [GDB_450] Ace Wayfinder - 4-mana 4/4 Neutral Epic Draenei:
            // Battlecry: Gain two random Bonus Effects. The next Draenei you play gains them as well.
            // Ace receives two random keywords from BonusEffects.GiveRandom; the exact keywords are remembered on the
            // controller and handed to the next Draenei played through the existing pending/snapshot hooks.
            Add(110947, "GDB_450", card =>
            {
                Require(card, "GDB_450", CardType.MINION, 4, 4, 4, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_450", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(AceWayfinder) };
            });

            // [GDB_124] Bad Omen - 6-mana Warlock Rare Fel spell:
            // In 2 turns, summon two 6/6 Demons with Taunt. If you're building a Starship, summon them now.
            Add(111176, "GDB_124", card =>
            {
                Require(card, "GDB_124", CardType.SPELL, 6, 0, 0, CardClass.WARLOCK, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 7 && card[GameTag.BATTLECRY] == 0, "GDB_124", "Fel spell");
                card.Power = new Power { PowerTask = new CustomTask(BadOmen) };
            });
            // [GDB_124t] Bad Omen timer - controller-attached delayed trigger; counts two own turn starts before summoning.
            Add(111927, "GDB_124t", card =>
            {
                Require(card, "GDB_124t", CardType.SPELL, 6, 0, 0, CardClass.WARLOCK, Rarity.RARE, collectible: false);
                Require(!card.Collectible && card[GameTag.SPELL_SCHOOL] == 7 && card[GameTag.TRIGGER_VISUAL] == 1,
                    "GDB_124t", "non-collectible Bad Omen delayed trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new CustomTask(BadOmenCountdown) }
                };
            });
            // [GDB_124t2] Felborne Overfiend - 6-mana 6/6 Warlock Demon token with Taunt.
            Add(111928, "GDB_124t2", card =>
            {
                Require(card, "GDB_124t2", CardType.MINION, 6, 6, 6, CardClass.WARLOCK, Rarity.INVALID, collectible: false);
                Require(!card.Collectible && card.Taunt && card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 0,
                    "GDB_124t2", "non-collectible Taunt Demon token");
                card.Power = new Power();
            });

            // [SC_020] Consume - 1-mana Warlock Rare Zerg spell:
            // Remove 1 Durability from a friendly location to restore 8 Health to your hero.
            // One friendly location with durability is chosen automatically; removing its last durability destroys it
            // through the normal location death path (Deathrattle and aura updates run), then the hero is healed by 8.
            Add(113667, "SC_020", card =>
            {
                Require(card, "SC_020", CardType.SPELL, 1, 0, 0, CardClass.WARLOCK, Rarity.RARE);
                Require(card[ZergTag] == 1 && card[GameTag.BATTLECRY] == 0, "SC_020", "Zerg spell");
                card.Power = new Power { PowerTask = new CustomTask(Consume) };
            });

            // [SC_763] Immortal - 7-mana 5/8 Druid Rare Protoss Mechanical minion with Taunt and Divine Shield:
            // Battlecry: Spend 4 Mana to double this minion's stats. If at least 4 Mana remains after paying its cost,
            // 4 Mana is spent and the printed SC_763e Plasma Shields enchantment adds this minion's current Attack and
            // Health again (script values), so 5/8 becomes 10/16.
            Add(113735, "SC_763", card =>
            {
                Require(card, "SC_763", CardType.MINION, 7, 5, 8, CardClass.DRUID, Rarity.RARE);
                Require(card.Taunt && card[GameTag.DIVINE_SHIELD] == 1 && card.IsRace(Race.MECHANICAL) && card[ProtossTag] == 1
                    && card[GameTag.BATTLECRY] == 1, "SC_763", "Taunt Divine Shield Protoss Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Immortal) };
            });
            // [SC_763e] Plasma Shields - Stats doubled (script values = Attack and Health gained).
            Add(118196, "SC_763e", card =>
            {
                RequireEnchant(card, "SC_763e", CardClass.DRUID, "Plasma Shields", "Stats doubled.");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } };
            });

            // [SC_758] Colossus - 12-mana 9/4 Mage Rare Protoss Mechanical minion:
            // Battlecry: Deal @ damage to all enemies, twice. (@ starts at 1; +1 for each Protoss spell its controller
            // cast this game, tracked from committed plays.) Each wave is a separate ENEMIES damage wave, so deaths
            // from the first wave are processed before the second.
            Add(113177, "SC_758", card =>
            {
                Require(card, "SC_758", CardType.MINION, 12, 9, 4, CardClass.MAGE, Rarity.RARE);
                Require(card.IsRace(Race.MECHANICAL) && card[ProtossTag] == 1 && card[GameTag.BATTLECRY] == 1,
                    "SC_758", "Protoss Mechanical Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Colossus) };
            });

            // [SC_671t1] Archon - 8-mana 8/8 Rogue Protoss token: At the end of your turn, deal 8 damage to the enemy
            // hero and 2 damage to their minions.
            Add(113202, "SC_671t1", card =>
            {
                Require(card, "SC_671t1", CardType.MINION, 8, 8, 8, CardClass.ROGUE, Rarity.INVALID, collectible: false);
                Require(!card.Collectible && card[ProtossTag] == 1 && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
                    "SC_671t1", "non-collectible Protoss Archon token");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(ArchonEndTurn) }
                };
            });
            // [SC_752] Dark Templar - 6-mana 5/3 Rogue Rare Protoss with Stealth:
            // Battlecry: Destroy an enemy minion. Play another Templar to merge into an Archon!
            Add(113165, "SC_752", card =>
            {
                Require(card, "SC_752", CardType.MINION, 6, 5, 3, CardClass.ROGUE, Rarity.RARE);
                Require(card[GameTag.STEALTH] == 1 && card[GameTag.BATTLECRY] == 1 && card[ProtossTag] == 1, "SC_752", "Stealth Protoss Battlecry body");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(DarkTemplar) };
            });
            // [SC_765] High Templar - 6-mana 3/5 Rogue Rare Protoss:
            // Battlecry: Deal 2 damage to all enemies. Play another Templar to merge into an Archon!
            Add(113739, "SC_765", card =>
            {
                Require(card, "SC_765", CardType.MINION, 6, 3, 5, CardClass.ROGUE, Rarity.RARE);
                Require(card[GameTag.BATTLECRY] == 1 && card[ProtossTag] == 1 && card[GameTag.TRIGGER_VISUAL] == 1, "SC_765", "Protoss Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(HighTemplar) };
            });

            // ================================================================ Increment 8: Mutalisk, Carrier and Deep Space Curator

            // [SC_022] Mutalisk - 4-mana 5/2 Demon Hunter Rare Zerg:
            // Also damages minions next to whomever this attacks (and the enemy hero if a neighbor is missing).
            // The shared CombatRules.Cleave tag makes the combat splash hit the defender's adjacent minions with the
            // attacker's outgoing Attack. An ATTACK trigger snapshots whether the defender lacks a neighbor (edge or
            // lone minion) and the outgoing damage; an AFTER_ATTACK trigger then deals that damage to the enemy hero.
            Add(113672, "SC_022", card =>
            {
                Require(card, "SC_022", CardType.MINION, 4, 5, 2, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[ZergTag] == 1 && card[GameTag.TRIGGER_VISUAL] == 1 && card[CombatRules.Cleave] == 0,
                    "SC_022", "Zerg cleave trigger body");
                card.Tags[CombatRules.Cleave] = 1;
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.ATTACK)
                        {
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask(MutaliskAttack)
                        },
                        new Trigger(TriggerType.AFTER_ATTACK)
                        {
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask(MutaliskAfterAttack)
                        })
                };
            });

            // [SC_756] Carrier - 12-mana 2/14 Druid Common Protoss Mechanical minion:
            // At the end of your turn, summon four 4/1 Interceptors that attack random enemies.
            Add(113174, "SC_756", card =>
            {
                Require(card, "SC_756", CardType.MINION, 12, 2, 14, CardClass.DRUID, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card[ProtossTag] == 1 && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.BATTLECRY] == 0, "SC_756", "Protoss Mechanical end-of-turn trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(CarrierStrike) }
                };
            });
            // [SC_756t] Interceptor - 2-mana 4/1 Druid Protoss Mechanical token.
            Add(113175, "SC_756t", card =>
            {
                Require(card, "SC_756t", CardType.MINION, 2, 4, 1, CardClass.DRUID, Rarity.INVALID, collectible: false);
                Require(!card.Collectible && card.IsRace(Race.MECHANICAL) && card[ProtossTag] == 1 && card[GameTag.BATTLECRY] == 0
                    && card[GameTag.TRIGGER_VISUAL] == 0, "SC_756t", "non-collectible Interceptor token");
                card.Power = new Power();
            });

            // [GDB_311] Deep Space Curator - 3-mana 2/4 Neutral Common:
            // Spellburst: Get a random minion of the spell's Cost. Set its Cost to (0).
            // The shared Spellburst trigger passes the triggering spell as the task target (or event source); the gift
            // is a random collectible implemented minion whose Cost equals that spell's Cost, added with Cost set to 0.
            Add(111973, "GDB_311", card =>
            {
                Require(card, "GDB_311", CardType.MINION, 3, 2, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_311", "Spellburst body");
                card.Power = new Power { Trigger = SpellburstRules.AfterSpell(new CustomTask(DeepSpaceCurator)) };
            });

            // ================================================================ Increment 9: Crewmates and hand adjacency

            // The eight 4/4 Crewmate tokens (GDB_471t..GDB_471t8): each is a non-collectible Demon Hunter Draenei minion
            // with one Bonus Effect keyword (Divine Shield, Taunt, Rush, Windfury, Elusive, Poisonous, Lifesteal, Reborn)
            // and "Battlecry: Summon every adjoining Crewmate." Adjoining Crewmates are captured from the played card's
            // vacated hand slot in CaptureHandPlay; the Battlecry summons those still in hand without triggering Battlecries.
            void Crewmate(int dbf, string id, string label, GameTag keyword)
            {
                Add(dbf, id, card =>
                {
                    Require(card, id, CardType.MINION, 4, 4, 4, CardClass.DEMONHUNTER, Rarity.INVALID, collectible: false);
                    Require(!card.Collectible && card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1 && card[keyword] == 1
                        && card[(GameTag)3631] == 1, id, "non-collectible 4/4 Crewmate token with " + label);
                    card.Power = new Power { PowerTask = new CustomTask(CrewmateAdjoining) };
                });
            }
            Crewmate(110883, "GDB_471t", "Divine Shield", GameTag.DIVINE_SHIELD);
            Crewmate(111907, "GDB_471t2", "Taunt", GameTag.TAUNT);
            Crewmate(111908, "GDB_471t3", "Rush", GameTag.RUSH);
            Crewmate(111909, "GDB_471t4", "Windfury", GameTag.WINDFURY);
            Crewmate(111910, "GDB_471t5", "Elusive", BonusEffects.Elusive);
            Crewmate(111911, "GDB_471t6", "Poisonous", GameTag.POISONOUS);
            Crewmate(111912, "GDB_471t7", "Lifesteal", GameTag.LIFESTEAL);
            Crewmate(111913, "GDB_471t8", "Reborn", GameTag.REBORN);

            // [GDB_117] Dirdra, Rebel Captain - 4-mana 5/4 Demon Hunter Legendary Draenei with Rush:
            // Battlecry: Shuffle all 8 Crewmates into your deck. Deathrattle: Draw two Crewmates.
            Add(110908, "GDB_117", card =>
            {
                Require(card, "GDB_117", CardType.MINION, 4, 5, 4, CardClass.DEMONHUNTER, Rarity.LEGENDARY);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.RUSH] == 1 && card[GameTag.ELITE] == 1
                    && card[GameTag.BATTLECRY] == 1 && card.Deathrattle, "GDB_117", "Rush Draenei Battlecry/Deathrattle body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(DirdraBattlecry),
                    DeathrattleTask = new CustomTask(DirdraDeathrattle)
                };
            });

            // [GDB_119] Emergency Meeting - 1-mana Demon Hunter Epic spell:
            // Get two 4/4 Crewmates. Put a random Demon that costs (3) or less between them.
            Add(111075, "GDB_119", card =>
            {
                Require(card, "GDB_119", CardType.SPELL, 1, 0, 0, CardClass.DEMONHUNTER, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 0, "GDB_119", "spell");
                card.Power = new Power { PowerTask = new CustomTask(EmergencyMeeting) };
            });

            // [GDB_471] Voronei Recruiter - 2-mana 2/3 Demon Hunter Common Draenei:
            // At the end of your turn, get a 4/4 Crewmate with a random Bonus Effect.
            Add(111906, "GDB_471", card =>
            {
                Require(card, "GDB_471", CardType.MINION, 2, 2, 3, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_471", "Draenei end-of-turn trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(VoroneiRecruiter) }
                };
            });

            // [GDB_473] Headhunt - 1-mana Demon Hunter Rare spell:
            // Deal $2 damage. Get a 4/4 Crewmate with a random Bonus Effect.
            Add(111934, "GDB_473", card =>
            {
                Require(card, "GDB_473", CardType.SPELL, 1, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.BATTLECRY] == 0, "GDB_473", "spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(Headhunt) };
            });

            // [GDB_439] Orbital Halo - 2-mana Priest Rare Holy spell:
            // Give a minion +1/+1 and Divine Shield. Costs (0) if you played an adjacent card this turn.
            // AdaptiveCostEffect subtracts the whole 2 Cost when this card carries the current turn's adjacent-play mark.
            Add(110835, "GDB_439", card =>
            {
                Require(card, "GDB_439", CardType.SPELL, 2, 0, 0, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 5, "GDB_439", "Holy spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p[AdjacentPlayedTurn] == p.Game.Turn ? 2 : 0),
                    PowerTask = new CustomTask(OrbitalHalo)
                };
            });
            // [GDB_439e] Orbiting Halo - +1/+1.
            Add(110836, "GDB_439e", card =>
            {
                RequireEnchant(card, "GDB_439e", CardClass.PRIEST, "Orbiting Halo", "+1/+1.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // [GDB_475] Orbital Moon - 1-mana Death Knight Common spell:
            // Give a minion Taunt and Lifesteal. If you played an adjacent card this turn, also give it Reborn.
            // Keywords are granted through the official TTN_719e* keyword actors (Taunt e1, Lifesteal e7, Reborn e6).
            Add(111969, "GDB_475", card =>
            {
                Require(card, "GDB_475", CardType.SPELL, 1, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 0, "GDB_475", "spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(OrbitalMoon) };
            });

            // [GDB_341] Red Giant - 8-mana 8/8 Neutral Epic Elemental:
            // Costs (1) less for each adjacent card played while in hand. CaptureHandPlay increments AdjacentPlayedCount
            // on each remaining hand neighbor when a card is played; the AdaptiveCostEffect subtracts that stored count.
            Add(112062, "GDB_341", card =>
            {
                Require(card, "GDB_341", CardType.MINION, 8, 8, 8, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 0, "GDB_341", "Elemental giant body");
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p[AdjacentPlayedCount]) };
            });

            // ================================================================ Increment 10: Viper, K'ure, Orbital Satellite, Discover spells and Dwarf Planet

            // [SC_018] Viper - 4-mana 5/3 Death Knight Rare Zerg:
            // Battlecry: Summon a minion from your opponent's hand. Your other Zerg minions gain Reborn and attack it.
            // One random minion is summoned for the opponent through the shared SummonFromHand path; every other friendly
            // Zerg minion receives the official Reborn actor (TTN_719e6) and then attacks the summoned minion in order.
            Add(113663, "SC_018", card =>
            {
                Require(card, "SC_018", CardType.MINION, 4, 5, 3, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card[ZergTag] == 1 && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "SC_018", "Zerg Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Viper) };
            });

            // [GDB_442] K'ure, the Light Beyond - 3-mana 3/3 Priest Legendary:
            // Spellburst: Summon a random 3-Cost minion. (Holy spells don't remove this Spellburst.)
            // A persistent SpellburstTrigger (the same per-cast pinned trigger used by SpellburstRules) fires on every
            // friendly spell; the task spends the keyword and removes the trigger only when the triggering spell is not Holy.
            Add(110842, "GDB_442", card =>
            {
                Require(card, "GDB_442", CardType.MINION, 3, 3, 3, CardClass.PRIEST, Rarity.LEGENDARY);
                Require(card[GameTag.SPELLBURST] == 1 && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_442", "Spellburst Legendary body");
                card.Power = new Power
                {
                    Trigger = new SpellburstRules.SpellburstTrigger
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(KureSpellburst)
                    }
                };
            });

            // [GDB_462] Orbital Satellite - 1-mana Paladin Rare spell:
            // Discover a Draenei. If you played an adjacent card this turn, Discover another.
            // Uses the shared criteria Discover (minion, printed Draenei race tag 200 = 2); repeat 2 queues the second
            // Discover choice when the spell carries the current turn's adjacent-play mark.
            Add(111310, "GDB_462", card =>
            {
                Require(card, "GDB_462", CardType.SPELL, 1, 0, 0, CardClass.PALADIN, Rarity.RARE);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_462", "Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(OrbitalSatellite) };
            });

            // [GDB_844] Detailed Notes - 2-mana Hunter Common spell:
            // Discover a Beast that costs (5) or more. Reduce its Cost by (2).
            // Offers three distinct collectible implemented Beasts with Cost >= 5; the chosen card is added to hand by the
            // shared HAND choice path and discounted by (2) in the after-choose task.
            Add(111071, "GDB_844", card =>
            {
                Require(card, "GDB_844", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.COMMON);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_844", "Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(DetailedNotes) };
            });

            // [GDB_468] Wakener of Souls - 10-mana 8/7 Death Knight Rare with Taunt and Reborn:
            // Deathrattle: Resurrect a different friendly Deathrattle minion. Printed Taunt/Reborn are native keyword tags;
            // the Deathrattle uses the history death records of friendly minions whose definition had Deathrattle, excluding
            // Wakener's own card, and re-summons the chosen recorded death at the Deathrattle position.
            Add(111678, "GDB_468", card =>
            {
                Require(card, "GDB_468", CardType.MINION, 10, 8, 7, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card.Taunt && card[GameTag.REBORN] == 1 && card.Deathrattle && card[GameTag.BATTLECRY] == 0,
                    "GDB_468", "Taunt Reborn Deathrattle body");
                card.ConsumesHistory = true;
                card.Power = new Power { DeathrattleTask = new CustomTask(WakenerOfSouls) };
            });

            // [GDB_478] Assimilating Blight - 3-mana Death Knight Common spell:
            // Discover a 3-Cost Deathrattle minion. Summon it with Reborn.
            // Offers three distinct collectible implemented 3-Cost minions with the printed Deathrattle tag; the shared
            // SUMMON choice path summons the picked offer, then the after-choose task grants Reborn via TTN_719e6.
            Add(112093, "GDB_478", card =>
            {
                Require(card, "GDB_478", CardType.SPELL, 3, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_478", "Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(AssimilatingBlight) };
            });

            // [GDB_233] Dwarf Planet - 10-mana Warrior Epic spell:
            // Fill your board with random 2-Cost minions that attack random enemies.
            // Up to seven collectible implemented 2-Cost minions are summoned into free board slots; each newly summoned
            // minion that is still alive then attacks a random enemy (Taunt minions first when any exist).
            Add(110917, "GDB_233", card =>
            {
                Require(card, "GDB_233", CardType.SPELL, 10, 0, 0, CardClass.WARRIOR, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 0 && card[GameTag.DISCOVER] == 0, "GDB_233", "spell");
                card.Power = new Power { PowerTask = new CustomTask(DwarfPlanet) };
            });

            // ================================================================ Round 15: Egg, Akama, Jettison, Anchorite and Maladaar

            // [GDB_840] Extraterrestrial Egg - 2-mana 0/2 Hunter Common with Deathrattle:
            // Deathrattle: Summon a 3/5 Beast that attacks the lowest Health enemy.
            // Summons the printed GDB_840t Eggburster (3/5 Beast), then immediately attacks the enemy character with the
            // lowest current Health (enemy minions and the enemy hero are candidates; ties choose randomly).
            Add(110867, "GDB_840", card =>
            {
                Require(card, "GDB_840", CardType.MINION, 2, 0, 2, CardClass.HUNTER, Rarity.COMMON);
                Require(card.Deathrattle && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_840", "Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(ExtraterrestrialEgg) };
            });
            // [GDB_840t] Eggburster - 4-mana 3/5 Hunter Beast token.
            Add(112024, "GDB_840t", card =>
            {
                Require(card, "GDB_840t", CardType.MINION, 4, 3, 5, CardClass.HUNTER, Rarity.INVALID, collectible: false);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 0 && !card.Deathrattle
                    && card[GameTag.TRIGGER_VISUAL] == 0, "GDB_840t", "non-collectible 3/5 Beast token");
                card.Power = new Power();
            });

            // [GDB_235] Exarch Akama - 5-mana 3/6 Warrior Legendary Draenei:
            // After this attacks, all other friendly minions can attack again (except Exarch Akama).
            // AFTER_ATTACK self trigger resets NumAttacksThisTurn / exhaustion on every other friendly minion; Akama keeps
            // its own exhausted state and cannot attack again through its own trigger.
            Add(110922, "GDB_235", card =>
            {
                Require(card, "GDB_235", CardType.MINION, 5, 3, 6, CardClass.WARRIOR, Rarity.LEGENDARY);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.ELITE] == 1 && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.BATTLECRY] == 0, "GDB_235", "Legendary Draenei attack trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(Akama)
                    }
                };
            });

            // [GDB_227] Jettison - 2-mana Warrior Rare spell:
            // Discover a spell. Spend 2 Armor to Discover another.
            // If the hero has at least 2 Armor at resolution it is reduced by 2 and the criteria spell Discover repeats
            // twice (two queued choices); otherwise only one Discover is offered and Armor is untouched.
            Add(110899, "GDB_227", card =>
            {
                Require(card, "GDB_227", CardType.SPELL, 2, 0, 0, CardClass.WARRIOR, Rarity.RARE);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_227", "Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(Jettison) };
            });

            // [GDB_441] Anchorite - 3-mana 2/4 Priest Rare Draenei:
            // Whenever another minion is Overhealed, give it that much extra Health.
            // Passive listener installed on WildEffectHooks.Overheal: for every non-silenced Anchorite in play other than
            // the healed minion itself, the overhealed minion receives the printed GDB_441e +Health enchantment with the
            // overheal amount (heal - missing Health) as script value.
            Add(110840, "GDB_441", card =>
            {
                Require(card, "GDB_441", CardType.MINION, 3, 2, 4, CardClass.PRIEST, Rarity.RARE);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_441", "Draenei Overheal listener body");
                card.Power = new Power();
            });
            // [GDB_441e] Devotion - Increased Health (script value = overheal amount).
            Add(114564, "GDB_441e", card =>
            {
                RequireEnchant(card, "GDB_441e", CardClass.NEUTRAL, "Devotion", "Increased Health.");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(0)) { UseScriptTag = true } };
            });

            // [GDB_470] Exarch Maladaar - 6-mana 5/5 Death Knight Legendary Draenei:
            // Battlecry: The next card you play this turn costs Corpses instead of Mana.
            // Registers the shared one-use Corpses payment rule (CostRules.AddNextCardRule) expiring at the end of this
            // turn; payment of the next hand card spends its Cost in Corpses through CorpseRules instead of Mana.
            Add(111682, "GDB_470", card =>
            {
                Require(card, "GDB_470", CardType.MINION, 6, 5, 5, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 1,
                    "GDB_470", "Legendary Draenei Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Maladaar) };
            });
        }

        // ---------------------------------------------------------------- Starship Piece helpers

        private static bool IsStarshipPiece(Card card) =>
            card[StarshipPieceTag] == 1 && card[(GameTag)3684] == 1;

        // GDB_104 Felfire Thrusters: Spellburst deals the minion's current Attack to 2 random enemy minions.
        // ComplexTask.DamageRandomTargets is the shared random-enemy-minion selector; it deals nothing when the
        // minion has 0 Attack or the opponent has no minions.
        private static void FelfireThrusters(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int damage = Math.Max(0, me.AttackDamage);
            if (damage <= 0) return;
            ComplexTask.DamageRandomTargets(2, EntityType.OP_MINIONS, damage)
                .Process(game, controller, source, target, new TaskStack());
        }

        // GDB_111 Biopod: one random enemy character takes damage equal to the dying minion's Attack.
        // ENEMIES is the shared enemy-character set (enemy hero + interactable enemy minions); dead minions are
        // filtered out before the single random pick.
        private static void Biopod(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int damage = Math.Max(0, me.AttackDamage);
            if (damage <= 0) return;
            var picks = new TaskStack();
            new IncludeTask(EntityType.ENEMIES).Process(game, controller, source, target, picks);
            new FilterStackTask(SelfCondition.IsNotDead).Process(game, controller, source, target, picks);
            new RandomTask(1, EntityType.STACK).Process(game, controller, source, target, picks);
            if (picks.Playables == null || picks.Playables.Count == 0) return;
            new DamageTask(damage, EntityType.STACK).Process(game, controller, source, target, picks);
        }

        // GDB_112 Soulbound Spire: summon a random minion whose Cost equals this minion's Attack, clamped to 0..10.
        // RandomMinionTask(GameTag.COST) selects from the match summon pool; SummonTask places the picked entity.
        private static void SoulboundSpire(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int cost = Math.Max(0, Math.Min(10, me.AttackDamage));
            var pick = new TaskStack();
            new RandomMinionTask(GameTag.COST, cost).Process(game, controller, source, target, pick);
            if (pick.Playables == null || pick.Playables.Count == 0) return;
            new SummonTask().Process(game, controller, source, target, pick);
        }

        // ---------------------------------------------------------------- Hand-buff and Libram helpers

        // GDB_721 Interstellar Wayfarer: both Battlecry and Deathrattle feed the shared controller LibramDiscount.
        private static void GrantLibramDiscount(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            controller[BtPaladinCards.LibramDiscount] += 1;
        }

        // GDB_722 Crimson Commander: every Draenei minion in the controller's hand receives GDB_722e +2/+1.
        private static void BuffHandDraenei(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("GDB_722e");
            foreach (var m in controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DRAENEI)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
        }

        // GDB_457 Lightspeed: set the native RUSH keyword through Minion.IsRush so a minion that entered this turn
        // becomes attack-ready against minions (UpdateAttackReadinessAfterKeywordGain, the same path as Rush auras).
        private static void GrantRush(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Minion m && m.Zone == controller.BoardZone)
                m.IsRush = true;
        }

        // GDB_860 Starscale Constellar: add an Attack bonus equal to the minion's current Attack.
        private static void StarscaleConstellar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            int bonus = Math.Max(0, me.AttackDamage);
            if (bonus <= 0) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_860e"), me, me, bonus);
        }

        // ---------------------------------------------------------------- Starship-building and adaptive-cost helpers

        // "You're building a Starship" while the controller owns at least one printed Starship Piece on the board.
        private static bool IsBuildingStarship(Controller controller) =>
            controller.BoardZone.AnyInteractable(m => m.Card[StarshipPieceTag] == 1 && !m.ToBeDestroyed);

        // GDB_130 Crystal Welder: gain GDB_130e +2/+2 only while a friendly Starship Piece is on the board.
        private static void CrystalWelder(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || !IsBuildingStarship(controller)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_130e"), me, me);
        }

        // GDB_474 Warp Drive: draw two cards; while building a Starship each drawn card still in hand gets -2 cost.
        private static void WarpDrive(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var drawn = new List<IPlayable>();
            for (int i = 0; i < 2; i++)
            {
                var card = Generic.Draw(controller);
                if (card != null) drawn.Add(card);
            }
            if (!IsBuildingStarship(controller)) return;
            foreach (var card in drawn)
            {
                if (card is Playable playable && card.Zone == controller.HandZone)
                    CostRules.AddModifier(playable, EffectOperator.SUB, 2);
            }
        }

        // GDB_845 Laser Barrage: when building a Starship, snapshot the target's adjacent minions and hit them with
        // the same spell-damage-scaled $3 as the centre.
        private static void LaserBarrage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion centre) || centre.IsDead || centre.Zone?.Type != Zone.PLAY) return;
            TaskStack neighbors = null;
            if (IsBuildingStarship(controller))
            {
                neighbors = new TaskStack();
                new IncludeAdjacentTask(EntityType.TARGET).Process(game, controller, source, target, neighbors);
            }
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (neighbors?.Playables != null && neighbors.Playables.Count > 0)
                new DamageTask(3, EntityType.STACK, spellDmg: true).Process(game, controller, source, target, neighbors);
        }

        // GDB_333 Space Pirate: the next Weapon played from hand costs (1) less (persistent one-use rule).
        private static void SpacePirate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            CostRules.AddNextCardRule(controller, cardType: CardType.WEAPON, reduction: 1);
        }

        // GDB_881 Pressure Points: every card in hand carrying the printed Combo tag (220) gets a permanent -1 cost.
        private static void ReduceComboCosts(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var card in controller.HandZone.OfType<Playable>().Where(c => c.Card[GameTag.COMBO] == 1).ToArray())
                CostRules.AddModifier(card, EffectOperator.SUB, 1);
        }

        // GDB_883 Distress Signal: summon two independent random 2-Cost minions, then refresh 2 Mana Crystals.
        private static void DistressSignal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
            {
                var pick = new TaskStack();
                new RandomMinionTask(GameTag.COST, 2).Process(game, controller, source, target, pick);
                if (pick.Playables == null || pick.Playables.Count == 0) break;
                new SummonTask().Process(game, controller, source, target, pick);
            }
            new EffectContext(game, controller.Id, source.Id, target?.Id, stack: stack).RefreshMana(2);
        }

        // GDB_902 Infiltrate: deal spell-damage-scaled 3 to every minion except the chosen target.
        private static void Infiltrate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var victims = new TaskStack();
            new IncludeTask(EntityType.ALLMINIONS).Process(game, controller, source, target, victims);
            if (victims.Playables == null) return;
            victims.Playables = victims.Playables.Where(p => !ReferenceEquals(p, target)).ToList();
            if (victims.Playables.Count == 0) return;
            new DamageTask(3, EntityType.STACK, spellDmg: true).Process(game, controller, source, target, victims);
        }

        // ---------------------------------------------------------------- Libram, Draenei and cost-setting helpers

        // GDB_139 Libram of Faith: summon three 3/3 Divine Shield Draenei; when cast for (0) they also gain Rush.
        private static void LibramOfFaith(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable spell)) return;
            bool zeroCost = WildPaladinLibramBatch.WasCastAtZeroCost(spell);
            for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
            {
                var token = (Minion)Entity.FromCard(controller, Cards.FromId("GDB_139t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, token, -1, source);
                if (zeroCost && token.Zone == controller.BoardZone)
                {
                    // Minion.IsRush sets the printed RUSH tag through the shared readiness path, so a token that
                    // entered this turn can immediately attack minions.
                    token.IsRush = true;
                }
            }
            game.DeathProcessingAndAuraUpdate();
        }

        // GDB_141 Yrel: get three different pre-SPACE Librams from the older timeline, added to hand in random order.
        private static void Yrel(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = OlderTimelineLibrams.ToArray();
            for (int i = pool.Length - 1; i > 0; i--)
            {
                int j = game.Random.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            game.OnRandomHappened(true);
            for (int i = 0; i < 3 && !controller.HandZone.IsFull; i++)
            {
                var copy = Entity.FromCard(controller, Cards.FromId(pool[i]),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, copy);
            }
        }

        // GDB_863 Lunar Trailblazer: set a random spell in hand to this minion's current Cost via GDB_863e.
        private static void LunarTrailblazer(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var spells = controller.HandZone.OfType<Spell>().ToArray();
            if (spells.Length == 0) return;
            var pick = spells.Length == 1 ? spells[0] : spells[game.Random.Next(spells.Length)];
            if (spells.Length > 1) game.OnRandomHappened(true);
            int cost = Math.Max(0, me.Cost);
            Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_863e"), me, pick, cost);
        }

        // GDB_461 Astral Vigilant: add a fresh base copy of the last Draenei minion this controller played.
        private static void AstralVigilant(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // A fair reply still masks this controller's earlier face-down Secrets.
            var last = game.HistoryFacts.Query.Plays()
                .LastOrDefault(f => f.ControllerId == controller.Id && f.EntityId != source.Id
                    && f.CardType == CardType.MINION && f.DefinitionKnown
                    && f.Definition.ReadDefinition().IsRace(Race.DRAENEI));
            if (last == null || controller.HandZone.IsFull) return;
            var copy = Entity.FromCard(controller, last.Definition.ReadDefinition(),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, copy);
        }

        // GDB_723 Hologram Operator: get three random Temporary Draenei minions from the match hand pool.
        private static void HologramOperator(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DRAENEI) && c.Collectible).ToArray(), source);
            if (candidates.Count == 0) return;
            for (int i = 0; i < 3 && !controller.HandZone.IsFull; i++)
            {
                var card = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
                if (entity.Zone == controller.HandZone) TemporaryRules.Make(entity);
            }
        }

        // GDB_467 Quasar: shuffle the rest of the hand into the deck (stripping enchantments), then give every card
        // in the deck a permanent -3 cost.
        private static void Quasar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var card in controller.HandZone.ToArray())
            {
                if (controller.DeckZone.IsFull) break;
                controller.HandZone.Remove(card);
                foreach (var enchantment in card.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>()) enchantment.Remove();
                card.Reset();
                if (!Generic.ShuffleIntoDeck(controller, source, card)) controller.GraveyardZone.Add(card);
            }
            if (controller.DeckZone.Count > 0) controller.DeckZone.Shuffle();
            foreach (var card in controller.DeckZone.OfType<Playable>().ToArray())
                CostRules.AddModifier(card, EffectOperator.SUB, 3);
        }

        // ---------------------------------------------------------------- Zerg and Protoss mini-set helpers

        // SC_001 Baneling Barrage: add one SC_019t Baneling; add a second when controlling a friendly Zerg minion.
        private static void BanelingBarrage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new AddCardTo("SC_019t", EntityType.HAND).Process(game, controller, source, target, stack);
            if (controller.BoardZone.AnyInteractable(m => m.Card[ZergTag] == 1 && !m.ToBeDestroyed))
                new AddCardTo("SC_019t", EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // SC_019t Baneling: deal its Attack damage to all enemy minions.
        private static void Baneling(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int damage = Math.Max(0, me.AttackDamage);
            if (damage <= 0) return;
            new DamageTask(damage, EntityType.OP_MINIONS).Process(game, controller, source, target, new TaskStack());
        }

        // SC_021 Evolution Chamber: +2/+1 (Zerg) to Zerg minions, +1 Attack to every other friendly minion.
        private static void EvolutionChamber(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var m in controller.BoardZone.Interactable.ToArray())
            {
                if (m.ToBeDestroyed) continue;
                string enchantId = m.Card[ZergTag] == 1 ? "SC_021e" : "SC_021e2";
                Generic.AddEnchantmentBlock(game, Cards.FromId(enchantId), (IPlayable)source, m);
            }
        }

        // SC_764 Sentry: grant one permanent Protoss-minion cost reduction through the shared SC_753/SC_755 rule.
        private static void Sentry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is IPlayable playable) CostRules.GrantProtossMinionDiscount(playable);
        }

        // ---------------------------------------------------------------- "Next Draenei" pending-effect hooks

        // Runs from the chained CardPlayed hook, before the played card enters the board or resolves its Battlecry.
        // Copies the pending next-Draenei counters into snapshot tags; only the snapshot is consumed by this play,
        // so a Draenei whose own Battlecry sets up a new pending effect never consumes that new effect itself.
        private static void SnapshotPendingForPlay(Controller c)
        {
            if (c == null) return;
            // A play with no pending buffs must not create ten zero tags on the
            // controller. Remove a previous play's snapshot when its grant expires.
            void Capture(GameTag pending, GameTag snapshot)
            {
                int value = c[pending];
                if (value == 0) c.NativeTags.Remove(snapshot);
                else c[snapshot] = value;
            }
            Capture(PendWanderer, SnapWanderer);
            Capture(PendSpaceman, SnapSpaceman);
            Capture(PendOverload, SnapOverload);
            Capture(PendRefresh, SnapRefresh);
            Capture(PendHeroAttack, SnapHeroAttack);
            Capture(PendAttackNow, SnapAttackNow);
            Capture(PendCopyFresh, SnapCopyFresh);
            Capture(PendCopyWaiting, SnapCopyWaiting);
            Capture(PendAce1, SnapAce1);
            Capture(PendAce2, SnapAce2);
        }

        // Runs from the chained MinigameMinionPlayed hook in FinishMinionPlay: the minion was played (not summoned),
        // its Battlecry has resolved and its body is on the board. Only friendly Draenei minions consume pending
        // effects; snapshot tags are always cleared so a failed play cannot leak them into a later minion.
        private static void ApplyPendingToPlayedMinion(Minion minion)
        {
            if (minion == null || minion.Controller == null) return;
            Controller c = minion.Controller;
            Game game = minion.Game;
            int snapWanderer = c[SnapWanderer], snapSpaceman = c[SnapSpaceman], snapOverload = c[SnapOverload];
            int snapRefresh = c[SnapRefresh], snapHeroAttack = c[SnapHeroAttack], snapAttackNow = c[SnapAttackNow];
            int snapCopyFresh = c[SnapCopyFresh], snapCopyWaiting = c[SnapCopyWaiting];
            int snapAce1 = c[SnapAce1], snapAce2 = c[SnapAce2];
            if ((snapWanderer | snapSpaceman | snapOverload | snapRefresh | snapHeroAttack | snapAttackNow |
                snapCopyFresh | snapCopyWaiting | snapAce1 | snapAce2) == 0) return;
            c.NativeTags.Remove(SnapWanderer); c.NativeTags.Remove(SnapSpaceman);
            c.NativeTags.Remove(SnapOverload); c.NativeTags.Remove(SnapRefresh);
            c.NativeTags.Remove(SnapHeroAttack); c.NativeTags.Remove(SnapAttackNow);
            c.NativeTags.Remove(SnapCopyFresh); c.NativeTags.Remove(SnapCopyWaiting);
            c.NativeTags.Remove(SnapAce1); c.NativeTags.Remove(SnapAce2);
            if (minion.Zone != c.BoardZone || minion.IsDead || !minion.Card.IsRace(Race.DRAENEI)) return;

            // GDB_450 Ace Wayfinder: the next Draenei played after Ace gains the same two Bonus Effects Ace gained.
            if (snapAce1 != 0 || snapAce2 != 0)
            {
                c[PendAce1] = 0; c[PendAce2] = 0;
                if (snapAce1 != 0) ApplyBonusEffect(game, minion, (GameTag)snapAce1);
                if (snapAce2 != 0) ApplyBonusEffect(game, minion, (GameTag)snapAce2);
            }

            // Consume the pre-play pending amounts (effects added by this play's own Battlecry stay pending).
            c[PendWanderer] -= snapWanderer;
            c[PendSpaceman] -= snapSpaceman;
            c[PendOverload] -= snapOverload;
            c[PendRefresh] -= snapRefresh;
            c[PendHeroAttack] -= snapHeroAttack;
            c[PendAttackNow] -= snapAttackNow;

            for (int i = 0; i < snapWanderer; i++)
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_720e1"), minion, minion);
            for (int i = 0; i < snapSpaceman; i++)
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_861e2"), minion, minion);
            if (snapOverload > 0) BookOverload(game, c, minion, snapOverload);
            if (snapRefresh > 0)
            {
                int attack = Math.Max(0, minion.AttackDamage);
                for (int i = 0; i < snapRefresh && attack > 0; i++)
                    new EffectContext(game, c.Id, minion.Id, null).RefreshMana(attack);
            }
            if (snapHeroAttack > 0)
            {
                int attack = Math.Max(0, minion.AttackDamage);
                if (attack > 0)
                    Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_232e2"), minion, c.Hero, attack);
            }
            for (int i = 0; i < snapAttackNow && minion.Zone == c.BoardZone && !minion.IsDead; i++)
                AttackRandomEnemy(game, c, minion);

            // GDB_455 Askara: each fresh or waiting effect summons one copy of this Draenei. Old waiting effects
            // expire; old fresh effects move to waiting; fresh effects added by this play stay fresh for later.
            int copies = snapCopyFresh + snapCopyWaiting;
            if (copies > 0)
            {
                c[PendCopyWaiting] = snapCopyFresh;
                c[PendCopyFresh] -= snapCopyFresh;
                for (int i = 0; i < copies && !c.BoardZone.IsFull; i++)
                    new SummonCopyTask(EntityType.SOURCE).Process(game, c, minion, null, new TaskStack());
            }
        }

        // GDB_444: book Overload on the next Draenei after it was played (its card definition has no Overload tag,
        // so Generic.OverloadBlock could not see it). Uses the same counters and trigger that Generic.OverloadBlock
        // updates, which the next turn's Mana crystal lock reads.
        private static void BookOverload(Game game, Controller controller, IPlayable source, int amount)
        {
            if (amount <= 0) return;
            controller.OverloadOwed += amount;
            controller.OverloadThisGame += amount;
            game.TriggerManager.OnOverloadTrigger(source, amount);
        }

        // GDB_229: make the just-played Draenei attack one random enemy (hero or interactable minion) through the
        // shared AttackTask, which resolves a forced attack immediately.
        private static void AttackRandomEnemy(Game game, Controller controller, Minion attacker)
        {
            var enemies = new List<ICharacter> { controller.Opponent.Hero };
            enemies.AddRange(controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && !m.IsDead));
            if (enemies.Count == 0) return;
            var victim = enemies.Count == 1 ? enemies[0] : enemies[game.Random.Next(enemies.Count)];
            if (enemies.Count > 1) game.OnRandomHappened(true);
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, attacker, victim, new TaskStack());
        }

        // ---------------------------------------------------------------- Asteroid package helpers

        // GDB_430 Asteroid: 2 damage plus GDB_434's permanent upgrade count, scaled by Spell Damage (the printed
        // "$@"), dealt in one hit to a random enemy character. Cast by the draw pipeline's TopdeckTask.
        private static void AsteroidCast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int damage = 2 + Math.Max(0, controller[AsteroidBonus]);
            if (damage <= 0) return;
            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, damage, spellDmg: true)
                .Process(game, controller, source, target, new TaskStack());
        }

        // ---------------------------------------------------------------- Trigger, buff and conditional helpers

        // GDB_877 Escape Pod: give the adjacent minions GDB_877e +1/+1 and Rush. While the Pod is still on the board
        // (or for a non-death activation) GetAdjacentMinions is used; for a real Deathrattle the shared
        // DeathContextRules.DeathNeighbours reconstructs the neighbours from the captured PositionAnchor gap.
        private static void EscapePod(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var neighbors = me.Zone == controller.BoardZone ? me.GetAdjacentMinions() : DeathContextRules.DeathNeighbours(me);
            foreach (var neighbor in neighbors)
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_877e"), me, neighbor);
        }

        // GDB_440 Mystified To'cha: only when the two heroes' current Health sums to exactly 42, set the controller's
        // hero Health to 42 (Character.Health setter sets the hero's maximum/current Health and clears damage).
        private static void MystifiedTocha(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.Hero.Health + controller.Opponent.Hero.Health != 42) return;
            controller.Hero.Health = 42;
        }

        // GDB_231 Crystalline Greatmace: after the hero attacks with this weapon, every Draenei in hand gets +2 Attack.
        private static void BuffHandDraeneiGreatmace(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("GDB_231e");
            foreach (var m in controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DRAENEI)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, source as IPlayable ?? (IPlayable)controller.Hero, m);
        }

        // GDB_122 Infernal Stratagem: +3/+3 to the target; a Demon target schedules the next-Demon -2 cost rule.
        private static void InfernalStratagem(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target == null) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_122e"), (IPlayable)source, target);
            if (target is Minion m && m.Card.IsRace(Race.DEMON))
                CostRules.AddNextCardRule(controller, race: Race.DEMON, reduction: 2);
        }

        // GDB_870 Eredar Skulker: gain GDB_870e2 +2 Attack and Stealth (shared by the Combo and Spellburst branches).
        private static void GrantSkulker(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_870e2"), me, me);
            new SetGameTagTask(GameTag.STEALTH, 1, EntityType.SOURCE).Process(game, controller, me, null, new TaskStack());
        }

        // GDB_476 Suffocate: destroy the chosen minion; while building a Starship, also destroy one random adjacent
        // minion that was next to it when the spell resolved and is still alive after the first destruction.
        private static void Suffocate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion centre) || centre.IsDead || centre.Zone?.Type != Zone.PLAY) return;
            var neighbors = new TaskStack();
            if (IsBuildingStarship(controller))
                new IncludeAdjacentTask(EntityType.TARGET).Process(game, controller, source, target, neighbors);
            new DestroyTask(EntityType.TARGET).Process(game, controller, source, target, stack);
            if (neighbors.Playables == null || neighbors.Playables.Count == 0) return;
            var alive = neighbors.Playables.OfType<Minion>()
                .Where(m => !m.IsDead && !m.ToBeDestroyed && m.Zone == m.Controller.BoardZone).ToArray();
            if (alive.Length == 0) return;
            var pick = alive.Length == 1 ? alive[0] : alive[game.Random.Next(alive.Length)];
            if (alive.Length > 1) game.OnRandomHappened(true);
            new DestroyTask(EntityType.TARGET).Process(game, controller, source, pick, stack);
        }

        // SC_783 Void Ray: gain SC_783e +2/+2 when the committed payment for this play was (0).
        private static void VoidRay(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            if (me[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] != 0) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("SC_783e"), me, me);
        }

        // SC_760 Resonance Coil: deal spell-damage-scaled 5 to the target minion, then add a random collectible Protoss
        // spell from the match hand pool (source excluded) to hand if there is room.
        private static void ResonanceCoil(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(5, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (controller.HandZone.IsFull) return;
            // Random Protoss spell: collectible, implemented Protoss spells (the source itself is excluded).
            var candidates = Cards.All
                .Where(c => c.Type == CardType.SPELL && c[ProtossTag] == 1 && c.Collectible && c.Implemented && c.Id != "SC_760")
                .ToArray();
            if (candidates.Length == 0) return;
            var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, entity);
        }

        // SC_761 Blink: draw a random Protoss minion from the actual deck; with Combo active the drawn card costs (2) less.
        private static void Blink(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = controller.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card[ProtossTag] == 1).ToArray();
            if (candidates.Length == 0) return;
            var chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            var drawn = Generic.Draw(controller, chosen);
            if (drawn is Playable playable && drawn.Zone == controller.HandZone && controller.IsComboActive)
                CostRules.AddModifier(playable, EffectOperator.SUB, 2);
        }

        // SC_015 Nydus Worm: draw up to two Zerg cards from the actual deck; each drawn card still in hand gets -1 cost.
        private static void NydusWorm(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var drawn = new TaskStack();
            ComplexTask.DrawFromDeck(2, new SelfCondition(p => p.Card[ZergTag] == 1)).Process(game, controller, source, null, drawn);
            if (drawn.Playables == null) return;
            foreach (var card in drawn.Playables.Where(p => p.Zone == controller.HandZone).ToArray())
                if (card is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 1);
        }

        // SC_008 Hydralisk: one random-enemy hit of 2, repeated once for each other friendly Zerg minion.
        private static void Hydralisk(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int repeats = 1 + controller.BoardZone.Interactable.Count(m =>
                !ReferenceEquals(m, me) && !m.ToBeDestroyed && m.Card[ZergTag] == 1);
            for (int i = 0; i < repeats; i++)
                ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2).Process(game, controller, source, target, new TaskStack());
        }

        // GDB_301 Supernova: fill the hand with random collectible Fire spells from the match hand pool (source
        // excluded); each added card's Cost is set to (1).
        private static void Supernova(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(c => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == 2 && c.Collectible).ToArray(), source);
            if (candidates.Count == 0) return;
            for (int guard = 0; guard < 20 && !controller.HandZone.IsFull; guard++)
            {
                var card = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
                if (entity.Zone == controller.HandZone && entity is Playable playable)
                    CostRules.AddModifier(playable, EffectOperator.SET, 1);
            }
        }

        // ---------------------------------------------------------------- Increment 5 helpers

        // GDB_330 Ur'zul Rager: Spellburst attacks one random enemy minion through the shared AttackTask.
        private static void UrzulRager(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead) return;
            var enemies = controller.Opponent.BoardZone.Interactable
                .Where(m => !m.ToBeDestroyed && !m.IsDead).ToArray();
            if (enemies.Length == 0) return;
            var victim = enemies.Length == 1 ? enemies[0] : enemies[game.Random.Next(enemies.Length)];
            if (enemies.Length > 1) game.OnRandomHappened(true);
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, me, victim, new TaskStack());
        }

        // GDB_878 Braingill: every other friendly Murloc receives the printed GDB_878e Deathrattle enchantment.
        private static void Braingill(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var enchant = Cards.FromId("GDB_878e");
            foreach (var m in controller.BoardZone.Interactable
                .Where(m => !ReferenceEquals(m, me) && !m.ToBeDestroyed && m.Card.IsRace(Race.MURLOC)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, me, m);
        }

        // GDB_123 Abduction Ray: add one random Demon from the match hand pool and give it a permanent -2 cost.
        private static void AbductionRay(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.HandZone.IsFull) return;
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Collectible).ToArray(), source);
            if (candidates.Count == 0) return;
            var card = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            if (candidates.Count > 1) game.OnRandomHappened(true);
            var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, entity);
            if (entity.Zone == controller.HandZone && entity is Playable playable)
                CostRules.AddModifier(playable, EffectOperator.SUB, 2);
        }

        // GDB_132 Relentless Wrathguard: deal 2 to the targeted enemy minion; if it died, Discover a Demon.
        private static void RelentlessWrathguard(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim) || victim.Zone != controller.Opponent.BoardZone || victim.IsDead) return;
            bool wasAlive = !victim.ToBeDestroyed;
            new DamageTask(2, EntityType.TARGET).Process(game, controller, source, target, stack);
            if (!wasAlive) return;
            bool died = victim.IsDead || victim.ToBeDestroyed || victim.Zone != controller.Opponent.BoardZone;
            if (died) new DiscoverTask(DiscoverType.DEMON).Process(game, controller, source, target, stack);
        }

        // GDB_303 Blasteroid: shuffle 5 random implemented Fire spells into the deck, each with a permanent -2 cost.
        private static void Blasteroid(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = Cards.All
                .Where(c => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == 2 && c.Collectible && c.Implemented)
                .ToArray();
            if (candidates.Length == 0) return;
            int added = 0;
            for (int guard = 0; guard < 30 && added < 5 && !controller.DeckZone.IsFull; guard++)
            {
                var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                if (entity is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 2);
                if (Generic.ShuffleIntoDeck(controller, source, entity, revealGenerated: true)) added++;
            }
        }

        // GDB_302 Blazing Accretion: look at the top 3 cards of the deck one at a time. Fire spells and Elemental
        // minions are drawn through the normal draw pipeline; every other card is destroyed (off-board destruction
        // rules first, then deck -> graveyard and the shared CardDestroyed hook).
        private static void BlazingAccretion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 3; i++)
            {
                if (controller.DeckZone.IsEmpty) break;
                var top = controller.DeckZone.TopCard;
                if (top == null) break;
                bool fireSpell = top.Card.Type == CardType.SPELL && top.Card[GameTag.SPELL_SCHOOL] == 2;
                bool elemental = top.Card.Type == CardType.MINION && top.Card.IsRace(Race.ELEMENTAL);
                if (fireSpell || elemental)
                {
                    Generic.Draw(controller, top);
                }
                else if (!DrawReplacementRules.DestroyOffboard(top))
                {
                    controller.GraveyardZone.Add(controller.DeckZone.Remove(top));
                    WildEffectHooks.CardDestroyed?.Invoke(top);
                }
            }
        }

        // SC_002 Infestor: attach the printed controller Zerg +1 Attack aura (SC_002e) to the controller.
        private static void Infestor(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is IPlayable me) Generic.AddEnchantmentBlock(game, Cards.FromId("SC_002e"), me, controller);
        }

        // SC_009 Lurker: after any friendly attacker's attack, deal 2 to a random enemy if the attacker is a Zerg,
        // otherwise 1. The event source is the attacking minion.
        private static void LurkerStrike(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var attacker = game.CurrentEventData?.EventSource as Minion;
            int damage = attacker != null && attacker.Card[ZergTag] == 1 ? 2 : 1;
            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, damage)
                .Process(game, controller, source, target, new TaskStack());
        }

        // SC_012 Roach: when drawn, add a fresh copy of the drawn Roach to hand (if there is room).
        private static void RoachDrawn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var drawn = game.CurrentEventData?.EventSource as IPlayable ?? target ?? source as IPlayable;
            if (drawn == null || drawn.Card.Id != "SC_012" || drawn.Controller != controller) return;
            if (controller.HandZone.IsFull) return;
            var copy = Entity.FromCard(controller, drawn.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = drawn.Id });
            Generic.AddHandPhase(controller, copy);
        }

        // SC_012 Roach: Battlecry gains SC_012e +1/+2 when another friendly Zerg minion is on the board.
        private static void RoachBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            if (controller.BoardZone.AnyInteractable(m => !ReferenceEquals(m, me) && !m.ToBeDestroyed && m.Card[ZergTag] == 1))
                Generic.AddEnchantmentBlock(game, Cards.FromId("SC_012e"), me, me);
        }

        // SC_762 Mothership: add two random collectible implemented Protoss minions (source excluded) to hand.
        private static void MothershipGift(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = Cards.All
                .Where(c => c.Type == CardType.MINION && c[ProtossTag] == 1 && c.Collectible && c.Implemented && c.Id != "SC_762")
                .ToArray();
            if (candidates.Length == 0) return;
            for (int i = 0; i < 2 && !controller.HandZone.IsFull; i++)
            {
                var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
            }
        }

        // ---------------------------------------------------------------- Increment 6 helpers

        // GDB_443 Cosmonaut continuation: discount every delivered deck spell that reached the hand by (5).
        private static void DiscountCosmonautSpell(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack?.Playables == null) return;
            foreach (var card in stack.Playables.Where(p => p != null && p.Zone == controller.HandZone).ToArray())
                if (card is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 5);
        }

        // GDB_106 Guiding Figure: activate one random friendly minion's Deathrattle without killing it. Candidates
        // are interactable friendly minions with a printed Deathrattle or a granted DeathrattleTask enchantment.
        private static void GuidingFigure(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = controller.BoardZone.Interactable
                .Where(m => !m.ToBeDestroyed && !m.IsSilenced
                    && (m.HasDeathrattle || m.AppliedEnchantments?.Any(e => e.Power.DeathrattleTask != null) == true))
                .ToArray();
            if (candidates.Length == 0) return;
            var pick = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            var chosen = new TaskStack { Playables = new List<IPlayable> { pick } };
            new ActivateDeathrattleTask(EntityType.STACK).Process(game, controller, source, pick, chosen);
        }

        // GDB_874 Astrobiologist: attach the printed GDB_874e next-turn Discover timer to the controller.
        private static void Astrobiologist(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is IPlayable me) Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_874e"), me, controller);
        }

        // GDB_456 Spontaneous Combustion: when an Elemental was played last turn the spell has a chosen target;
        // otherwise it hits one random enemy. Spell Damage scales both paths.
        private static void SpontaneousCombustion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is IPlayable spell && target != null && LegacyPoweredUpRules.PlayedElementalLastTurn(spell))
                new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            else
                ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 4, spellDmg: true)
                    .Process(game, controller, source, target, new TaskStack());
        }

        // GDB_882 Cosmic Phenomenon: summon up to three Living Pulsars; if the friendly board is full afterwards,
        // every friendly minion receives GDB_882e +1/+1.
        private static void CosmicPhenomenon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
            {
                var token = (Minion)Entity.FromCard(controller, Cards.FromId("GDB_882t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, token, -1, source);
            }
            game.DeathProcessingAndAuraUpdate();
            if (!controller.BoardZone.IsFull) return;
            foreach (var m in controller.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && !m.IsDead).ToArray())
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_882e"), (IPlayable)source, m);
        }

        // GDB_477 The 8 Hands From Beyond: keep only the 8 highest-Cost cards in each deck and destroy the rest.
        // Off-board destruction rules run first; otherwise deck -> graveyard with the shared CardDestroyed hook.
        private static void EightHands(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            TrimDeckToHighestCost(game, controller, 8);
            TrimDeckToHighestCost(game, controller.Opponent, 8);
        }

        private static void TrimDeckToHighestCost(Game game, Controller owner, int keep)
        {
            var cards = owner.DeckZone.ToArray();
            if (cards.Length <= keep) return;
            // OrderByDescending is stable: among equal-Cost cards the original deck order decides.
            // Entity ids (not Card definitions) identify the specific deck entities that stay.
            var keepIds = new HashSet<int>(cards.OrderByDescending(c => c.Cost).Take(keep).Select(c => c.Id));
            foreach (var card in cards)
            {
                if (keepIds.Contains(card.Id) || card.Zone != owner.DeckZone) continue;
                if (!DrawReplacementRules.DestroyOffboard(card))
                {
                    owner.GraveyardZone.Add(owner.DeckZone.Remove(card));
                    WildEffectHooks.CardDestroyed?.Invoke(card);
                }
            }
        }

        // ---------------------------------------------------------------- Increment 7 helpers

        // Official TTN_719e* Bonus Effect actor for each keyword in BonusEffects.Pool order.
        private static readonly string[] BonusEffectActors =
        {
            "TTN_719e1", "TTN_719e3", "TTN_719e", "TTN_719e4", "TTN_719e5", "TTN_719e2", "TTN_719e7", "TTN_719e6"
        };

        // Counts committed friendly Protoss spells for SC_758 Colossus. CardPlayed fires after the played card left its
        // zone, with LastCardPlayed already naming it; only spells carrying the printed Protoss tag 3469 count.
        private static void TrackProtossSpell(Controller controller)
        {
            if (controller == null || controller.Game == null) return;
            if (!controller.Game.IdEntityDic.TryGetValue(controller.LastCardPlayed, out var played) || played?.Card == null) return;
            if (played.Card.Type == CardType.SPELL && played.Card[ProtossTag] == 1)
                controller[ProtossSpellCount] += 1;
        }

        // Mirrors BonusEffects.Give for an exact keyword chosen earlier (used by GDB_450 to hand Ace's keywords on).
        private static void ApplyBonusEffect(Game game, Minion target, GameTag keyword)
        {
            if (target == null || game == null) return;
            int index = -1;
            for (int i = 0; i < BonusEffects.Pool.Count; i++)
                if (BonusEffects.Pool[i] == keyword) { index = i; break; }
            if (index < 0 || BonusEffects.Active(target, keyword)) return;
            target[BonusEffects.State] = 1;
            Generic.AddEnchantmentBlock(game, Cards.FromId(BonusEffectActors[index]), target, target);
            target.AppliedEnchantments.Last()[BonusEffects.State] = 1;
            if (keyword == GameTag.REBORN) target[GameTag.HAS_BEEN_REBORN] = 0;
        }

        // GDB_450 Ace Wayfinder: gain two random Bonus Effects and remember the exact keywords for the next Draenei.
        private static void AceWayfinder(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead) return;
            BonusEffects.GiveRandom(me, me, 2);
            var gained = BonusEffects.Pool.Where(k => BonusEffects.Active(me, k)).ToArray();
            controller[PendAce1] = gained.Length > 0 ? (int)gained[0] : 0;
            controller[PendAce2] = gained.Length > 1 ? (int)gained[1] : 0;
        }

        // GDB_321 Mutating Lifeform: after surviving damage, gain one random Bonus Effect.
        private static void MutatingLifeform(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed || me.Health <= 0) return;
            BonusEffects.GiveRandom(me, me, 1);
        }

        // GDB_862 Galactic Crusader: get two random collectible implemented Holy spells; each costs (3) less.
        private static void GalacticCrusader(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = Cards.All
                .Where(c => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == 5 && c.Collectible && c.Implemented)
                .ToArray();
            if (candidates.Length == 0) return;
            for (int i = 0; i < 2 && !controller.HandZone.IsFull; i++)
            {
                var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                var before = new HashSet<int>(controller.HandZone.Select(p => p.Id));
                var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
                // Apply the gift discount to every hand card that actually arrived: a Shatter Holy spell (CATA_479)
                // may split into its halves and recombine into a fresh parent inside AddHandPhase, so the originally
                // created entity is no longer the card now sitting in hand.
                foreach (var added in controller.HandZone.ToArray())
                    if (!before.Contains(added.Id) && added is Playable playable)
                        CostRules.AddModifier(playable, EffectOperator.SUB, 3);
            }
        }

        // GDB_876 Scrounging Shipwright: a random collectible implemented Starship Piece from a class other than Rogue.
        private static void ScroungingShipwright(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.HandZone.IsFull) return;
            var candidates = Cards.All
                .Where(c => c.Type == CardType.MINION && c[StarshipPieceTag] == 1 && c.Collectible && c.Implemented
                    && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL)
                .ToArray();
            if (candidates.Length == 0) return;
            var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, entity);
        }

        // GDB_124 Bad Omen: summon two Felborne Overfiends now while building a Starship, otherwise attach the
        // printed GDB_124t timer to the controller with two own-turn starts remaining.
        private static void BadOmen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (IsBuildingStarship(controller))
            {
                SummonBadOmenDemons(game, controller, source);
                return;
            }
            Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_124t"), (IPlayable)source, controller);
            var timer = controller.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "GDB_124t");
            if (timer != null) timer[BadOmenTimer] = 2;
        }

        // GDB_124t trigger: on each own turn start decrement; on the second, remove the timer and summon the Demons.
        private static void BadOmenCountdown(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment timer)) return;
            int remaining = timer[BadOmenTimer] - 1;
            timer[BadOmenTimer] = remaining;
            if (remaining > 0) return;
            timer.Remove();
            SummonBadOmenDemons(game, controller, timer);
        }

        private static void SummonBadOmenDemons(Game game, Controller controller, IEntity source)
        {
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
            {
                var token = (Minion)Entity.FromCard(controller, Cards.FromId("GDB_124t2"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, token, -1, source);
            }
            game.DeathProcessingAndAuraUpdate();
        }

        // SC_020 Consume: remove 1 durability from one friendly location (destroying it at 0 through the normal location
        // death path), then restore 8 Health to the controller's hero.
        private static void Consume(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var locations = controller.BoardZone.GetLocations()
                .Where(l => !l.ToBeDestroyed && l.Durability > 0).ToArray();
            if (locations.Length == 0) return;
            var loc = locations.Length == 1 ? locations[0] : locations[game.Random.Next(locations.Length)];
            if (locations.Length > 1) game.OnRandomHappened(true);
            loc[GameTag.DAMAGE] += 1;
            if (loc.Durability <= 0) loc.Destroy();
            new HealTask(8, EntityType.HERO).Process(game, controller, source, null, stack);
            game.DeathProcessingAndAuraUpdate();
        }

        // SC_763 Immortal: if 4 Mana remains after paying its cost, spend it and re-add the minion's current Attack
        // and Health via the printed SC_763e Plasma Shields enchantment (script values).
        private static void Immortal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead) return;
            if (controller.RemainingMana < 4) return;
            controller.UsedMana += 4;
            int atk = me.AttackDamage, hp = me.Health;
            if (atk <= 0 && hp <= 0) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("SC_763e"), me, me, atk, hp);
        }

        // SC_758 Colossus: 1 damage plus one per Protoss spell cast this game, dealt to all enemies in two waves.
        private static void Colossus(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int damage = 1 + Math.Max(0, controller[ProtossSpellCount]);
            for (int wave = 0; wave < 2; wave++)
            {
                new DamageTask(damage, EntityType.ENEMIES).Process(game, controller, source, target, new TaskStack());
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // SC_671t1 Archon: at the end of your turn, deal 8 damage to the enemy hero and 2 damage to their minions.
        private static void ArchonEndTurn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            var enemyHero = controller.Opponent.Hero;
            if (!enemyHero.ToBeDestroyed) enemyHero.TakeDamage(me, 8);
            new DamageTask(2, EntityType.OP_MINIONS).Process(game, controller, me, null, new TaskStack());
            game.DeathProcessingAndAuraUpdate();
        }

        // SC_752 Dark Templar: Battlecry destroys the targeted enemy minion, then merges with another friendly Templar.
        private static void DarkTemplar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is Minion && target is Minion victim && victim.Zone == controller.Opponent.BoardZone
                && !victim.IsDead && !victim.ToBeDestroyed)
                new DestroyTask(EntityType.TARGET).Process(game, controller, source, target, stack);
            MergeTemplars(game, controller, source as Minion);
        }

        // SC_765 High Templar: Battlecry deals 2 damage to all enemies, then merges with another friendly Templar.
        private static void HighTemplar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(2, EntityType.ENEMIES).Process(game, controller, source, target, new TaskStack());
            MergeTemplars(game, controller, source as Minion);
        }

        // "Play another Templar to merge into an Archon!": when the played Templar (SC_752 or SC_765) is on the board
        // together with another friendly Templar, both are consumed (not deaths) and a single SC_671t1 Archon takes
        // their place at the leftmost of the two positions. Archon's stats are the sum of the merged Templars' Attack
        // and Health; the 8/8 printed body is adjusted by an AttackHealth script-value enchantment when the sum differs.
        private static void MergeTemplars(Game game, Controller controller, Minion me)
        {
            if (me == null || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            var other = controller.BoardZone.Interactable.FirstOrDefault(m => !ReferenceEquals(m, me) && !m.IsDead && !m.ToBeDestroyed
                && (m.Card.Id == "SC_752" || m.Card.Id == "SC_765"));
            if (other == null) return;
            int totalAtk = me.AttackDamage + other.AttackDamage;
            int totalHp = me.Health + other.Health;
            int insertPos = Math.Min(me.ZonePosition, other.ZonePosition);
            controller.BoardZone.Remove(me);
            controller.BoardZone.Remove(other);
            // untouchable-ok: clamping a positional insert index to the full board-zone bound (untouchables occupy slots too).
            if (insertPos > controller.BoardZone.Count) insertPos = controller.BoardZone.Count;
            var archon = (Minion)Entity.FromCard(controller, Cards.FromId("SC_671t1"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = me.Id });
            Generic.SummonBlock(game, archon, insertPos, me);
            // The printed 8/8 Archon body is adjusted to the sum of the merged Templars' Attack and Health. The deltas
            // can be negative for same-type pairs (two Dark Templars: +2/-2; two High Templars: -2/+2), so they are
            // applied as direct ATK/Health effects rather than script-value enchantments (which ignore a negative num2).
            int deltaAtk = totalAtk - archon.AttackDamage;
            int deltaHp = totalHp - archon.Health;
            if (deltaAtk != 0) Effects.Attack_N(deltaAtk).ApplyTo(archon);
            if (deltaHp != 0) Effects.Health_N(deltaHp).ApplyTo(archon);
        }

        // ---------------------------------------------------------------- Increment 8 helpers

        // SC_022 Mutalisk: fires before combat damage. If the attacked enemy minion has fewer than two neighbors (it is
        // at a board edge or alone), record the outgoing Attack for the hero splash; otherwise clear the mark.
        private static void MutaliskAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            me[MutaliskMark] = 0;
            if (!(game.CurrentEventData?.EventTarget is Minion defender)) return;
            if (defender.Zone != controller.Opponent.BoardZone || defender.ToBeDestroyed) return;
            if (defender.GetAdjacentMinions().Length < 2)
                me[MutaliskMark] = Math.Max(0, CombatRules.OutgoingAttackDamage(me));
        }

        // SC_022 Mutalisk: after the attack (whether or not Mutalisk survived), a marked edge/lone-defender attack deals
        // the recorded Attack damage to the enemy hero. Adjacent-minion splash was already handled by CombatRules cleave.
        private static void MutaliskAfterAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int splash = me[MutaliskMark];
            me[MutaliskMark] = 0;
            if (splash <= 0) return;
            var enemyHero = controller.Opponent.Hero;
            if (enemyHero != null && !enemyHero.ToBeDestroyed) enemyHero.TakeDamage(me, splash);
            game.DeathProcessingAndAuraUpdate();
        }

        // SC_756 Carrier: at the end of the controller's turn summon up to four 4/1 Interceptors and make each attack a
        // random enemy immediately (respecting Taunt minions when present; otherwise any enemy minion or the enemy hero).
        private static void CarrierStrike(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            var opponent = controller.Opponent;
            for (int i = 0; i < 4 && !controller.BoardZone.IsFull; i++)
            {
                var victims = new List<ICharacter>();
                var taunts = opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && !m.IsDead && m[GameTag.TAUNT] == 1).ToArray();
                if (taunts.Length > 0)
                    victims.AddRange(taunts);
                else
                {
                    victims.AddRange(opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && !m.IsDead));
                    if (opponent.Hero != null && !opponent.Hero.ToBeDestroyed && !opponent.Hero.IsImmune)
                        victims.Add(opponent.Hero);
                }
                if (victims.Count == 0) break;
                var token = (Minion)Entity.FromCard(controller, Cards.FromId("SC_756t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = me.Id });
                Generic.SummonBlock(game, token, -1, me);
                game.DeathProcessingAndAuraUpdate();
                if (token.Zone != controller.BoardZone || token.IsDead || token.ToBeDestroyed) continue;
                var victim = victims.Count == 1 ? victims[0] : victims[game.Random.Next(victims.Count)];
                if (victims.Count > 1) game.OnRandomHappened(true);
                if (victim.Zone == opponent.GraveyardZone || victim.IsDead || victim.ToBeDestroyed) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, token, victim, new TaskStack());
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // GDB_311 Deep Space Curator: Spellburst gift of a random collectible implemented minion whose Cost equals the
        // triggering spell's Cost (falling back to the printed Cost if the played spell already released its cost), set to 0.
        private static void DeepSpaceCurator(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            var spell = target as Spell ?? game.CurrentEventData?.EventSource as Spell;
            if (spell == null) return;
            int cost = spell.Cost > 0 ? spell.Cost : spell.Card.Cost;
            if (cost < 0) return;
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(c => c.Type == CardType.MINION && c.Cost == cost && c.Collectible).ToArray(), source);
            if (candidates.Count == 0) return;
            var card = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            if (candidates.Count > 1) game.OnRandomHappened(true);
            var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, entity);
            if (entity.Zone == controller.HandZone && entity is Playable playable)
                CostRules.AddModifier(playable, EffectOperator.SET, 0);
        }

        // ---------------------------------------------------------------- Increment 9 helpers

        private static readonly string[] CrewmateIds =
        {
            "GDB_471t", "GDB_471t2", "GDB_471t3", "GDB_471t4", "GDB_471t5", "GDB_471t6", "GDB_471t7", "GDB_471t8"
        };

        private static bool IsCrewmateCard(Card card) => card != null && Array.IndexOf(CrewmateIds, card.Id) >= 0;

        private static Card RandomCrewmateCard(Game game)
        {
            var id = CrewmateIds[game.Random.Next(CrewmateIds.Length)];
            game.OnRandomHappened(true);
            return Cards.FromId(id);
        }

        // CardPlayed runs after the played card left its zone. A card played from hand retains its vacated hand slot
        // index (HandZone.Remove closes the gap without rewriting the removed entity's ZonePosition), so its former
        // left neighbor is hand[slot - 1] and its former right neighbor has shifted into hand[slot].
        //  * Crewmate tokens record those two Crewmate neighbors for their Battlecry.
        //  * Every remaining neighbor is marked with the current turn (Orbital Halo/Moon condition) and its counter of
        //    adjacent cards played while in hand is incremented (Red Giant).
        private static void CaptureHandPlay(Controller controller)
        {
            if (controller == null || controller.Game == null) return;
            var game = controller.Game;
            if (!game.IdEntityDic.TryGetValue(controller.LastCardPlayed, out var played) || played?.Card == null) return;
            var hand = controller.HandZone;
            int slot = played.ZonePosition;
            IPlayable left = null, right = null;
            if (played[GameTag.ZONE] == (int)Zone.HAND && slot >= 0 && slot <= hand.Count)
            {
                left = slot > 0 ? hand[slot - 1] : null;
                right = slot < hand.Count ? hand[slot] : null;
            }
            // Only Crewmates capture adjoining Crewmates (and only then touch the controller's pending tags).
            if (IsCrewmateCard(played.Card))
            {
                controller[PendCrewLeft] = left != null && IsCrewmateCard(left.Card) ? left.Id : 0;
                controller[PendCrewRight] = right != null && IsCrewmateCard(right.Card) ? right.Id : 0;
            }
            foreach (var neighbor in new[] { left, right })
            {
                // Only the four hand-adjacency payoff cards read these private tags. Writing them onto every
                // unrelated hand card polluted the canonical state of all games (including classic goldens), so
                // mark only the neighbours that actually consume them.
                if (neighbor == null || !TracksAdjacentPlay(neighbor.Card)) continue;
                neighbor[AdjacentPlayedTurn] = game.Turn;
                neighbor[AdjacentPlayedCount] += 1;
            }
        }

        private static bool TracksAdjacentPlay(Card card) => card != null
            && (card.Id == "GDB_439" || card.Id == "GDB_475" || card.Id == "GDB_462" || card.Id == "GDB_341");

        // All Crewmate tokens: Battlecry: Summon every adjoining Crewmate. The two captured neighbors are removed from
        // hand and summoned as the same entities (no Battlecries); non-Crewmate neighbors and missing slots do nothing.
        private static void CrewmateAdjoining(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            int leftId = controller[PendCrewLeft], rightId = controller[PendCrewRight];
            controller[PendCrewLeft] = 0;
            controller[PendCrewRight] = 0;
            foreach (int id in new[] { leftId, rightId })
            {
                if (id <= 0) continue;
                if (!game.IdEntityDic.TryGetValue(id, out var entity) || !(entity is Minion other)) continue;
                if (other.Zone != controller.HandZone || other.IsDead || other.ToBeDestroyed || !IsCrewmateCard(other.Card)) continue;
                if (controller.BoardZone.IsFull) break;
                SabberStoneCore.CardSets.Client.Adventures.SharedAdventure.AdventureEffects.SummonFromHand(controller, other, me);
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // GDB_117 Dirdra: Battlecry shuffles one copy of each of the eight Crewmates into the controller's deck.
        private static void DirdraBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable me)) return;
            foreach (var id in CrewmateIds)
            {
                var token = Entity.FromCard(controller, Cards.FromId(id), new EntityData { [GameTag.DISPLAYED_CREATOR] = me.Id });
                Generic.ShuffleIntoDeck(controller, me, token, revealGenerated: true);
            }
        }

        // GDB_117 Dirdra: Deathrattle draws two random Crewmates from the controller's deck.
        private static void DirdraDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 2; i++)
            {
                var picks = controller.DeckZone.Where(p => p is Minion && IsCrewmateCard(p.Card)).ToArray();
                if (picks.Length == 0) break;
                var victim = picks.Length == 1 ? picks[0] : picks[game.Random.Next(picks.Length)];
                if (picks.Length > 1) game.OnRandomHappened(true);
                Generic.Draw(controller, victim);
            }
        }

        // GDB_119 Emergency Meeting: append two random Crewmates, then insert one random Demon costing (3) or less
        // between them (at the index of the second Crewmate).
        private static void EmergencyMeeting(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var hand = controller.HandZone;
            if (hand.IsFull) return;
            var crew1 = Entity.FromCard(controller, RandomCrewmateCard(game), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, crew1);
            if (hand.IsFull) return;
            var crew2 = Entity.FromCard(controller, RandomCrewmateCard(game), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, crew2);
            var demons = Cards.All
                .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Collectible && c.Implemented && c.Cost <= 3)
                .ToArray();
            if (demons.Length == 0 || hand.IsFull) return;
            var demonCard = demons.Length == 1 ? demons[0] : demons[game.Random.Next(demons.Length)];
            if (demons.Length > 1) game.OnRandomHappened(true);
            var demon = Entity.FromCard(controller, demonCard, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhaseAt(controller, demon, Math.Max(0, hand.Count - 1));
        }

        // GDB_471 Voronei Recruiter: end-of-turn gift of one random 4/4 Crewmate with a random Bonus Effect.
        private static void VoroneiRecruiter(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.HandZone.IsFull) return;
            var crew = Entity.FromCard(controller, RandomCrewmateCard(game), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, crew);
        }

        // GDB_473 Headhunt: deal $2 damage to the target (Spell Damage applies), then add one random 4/4 Crewmate.
        private static void Headhunt(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is ICharacter && !target.ToBeDestroyed)
                new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            game.DeathProcessingAndAuraUpdate();
            if (controller.HandZone.IsFull) return;
            var crew = Entity.FromCard(controller, RandomCrewmateCard(game), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, crew);
        }

        // GDB_439 Orbital Halo: +1/+1 via the printed GDB_439e enchantment and Divine Shield via the official TTN_719e
        // Bonus Effect keyword actor.
        private static void OrbitalHalo(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion m) || m.IsDead || m.ToBeDestroyed) return;
            var src = (IPlayable)source;
            Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_439e"), src, m);
            Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_719e"), src, m);
        }

        // GDB_475 Orbital Moon: Taunt + Lifesteal through official TTN_719e1 / TTN_719e7 actors; when the spell carries
        // the current turn's adjacent-play mark it also grants Reborn via TTN_719e6 (and clears HAS_BEEN_REBORN).
        private static void OrbitalMoon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion m) || m.IsDead || m.ToBeDestroyed) return;
            var src = (IPlayable)source;
            Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_719e1"), src, m);
            Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_719e7"), src, m);
            if (src[AdjacentPlayedTurn] == game.Turn)
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_719e6"), src, m);
                m[GameTag.HAS_BEEN_REBORN] = 0;
            }
        }

        // ---------------------------------------------------------------- Increment 10 helpers

        // SC_018 Viper: summon one random minion from the opponent's hand for them, give every other friendly Zerg
        // Reborn (TTN_719e6 actor) and let each of those Zerg minions attack the summoned minion while it is alive.
        private static void Viper(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var opponent = controller.Opponent;
            Minion summoned = null;
            var handMinions = opponent.HandZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
            if (handMinions.Length > 0)
            {
                var picked = handMinions.Length == 1 ? handMinions[0] : handMinions[game.Random.Next(handMinions.Length)];
                if (handMinions.Length > 1) game.OnRandomHappened(true);
                if (SabberStoneCore.CardSets.Client.Adventures.SharedAdventure.AdventureEffects.SummonFromHand(opponent, picked, me))
                {
                    game.DeathProcessingAndAuraUpdate();
                    if (picked.Zone == opponent.BoardZone && !picked.IsDead && !picked.ToBeDestroyed)
                        summoned = picked;
                }
            }
            var zergs = controller.BoardZone.Interactable
                .Where(m => !ReferenceEquals(m, me) && !m.IsDead && !m.ToBeDestroyed && m.Card[ZergTag] == 1).ToArray();
            foreach (var z in zergs)
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_719e6"), me, z);
                z[GameTag.HAS_BEEN_REBORN] = 0;
            }
            if (summoned == null) return;
            foreach (var z in zergs)
            {
                if (summoned.Zone != opponent.BoardZone || summoned.IsDead || summoned.ToBeDestroyed) break;
                if (z.Zone != controller.BoardZone || z.IsDead || z.ToBeDestroyed) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, z, summoned, new TaskStack());
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // GDB_442 K'ure, the Light Beyond: persistent Spellburst. Fires on every friendly spell, summons one random
        // collectible implemented 3-Cost minion, and removes the Spellburst trigger unless the spell is Holy (school 5).
        private static void KureSpellburst(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed || me.IsSilenced
                || me[GameTag.SPELLBURST] <= 0) return;
            var spell = target as Spell ?? game.CurrentEventData?.EventSource as Spell;
            if (spell == null) return;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(c => c.Type == CardType.MINION && c.Cost == 3 && c.Collectible).ToArray(), source);
            if (candidates.Count > 0 && !controller.BoardZone.IsFull)
            {
                var card = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var token = (Minion)Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = me.Id });
                Generic.SummonBlock(game, token, -1, me);
                game.DeathProcessingAndAuraUpdate();
            }
            if (spell.Card[GameTag.SPELL_SCHOOL] != 5)
            {
                me[GameTag.SPELLBURST] = 0;
                me.ActivatedTrigger?.Remove();
            }
        }

        // GDB_462 Orbital Satellite: criteria Discover of a Draenei minion (race tag 200 = 2). Repeat 2 queues a second
        // Discover-a-Draenei choice when the spell carried the current turn's adjacent-play mark.
        private static void OrbitalSatellite(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            bool twice = source is IPlayable spell && spell[AdjacentPlayedTurn] == game.Turn;
            new DiscoverTask(CardType.MINION, CardClass.INVALID, ((GameTag)200, RelaSign.EQ, 2), ChoiceAction.HAND, null, twice ? 2 : 1)
                .Process(game, controller, source, target, stack);
        }

        // Picks up to count distinct cards from a pool in random order, announcing the random event once.
        private static List<Card> PickDistinctOffers(Game game, Card[] pool, int count)
        {
            var remaining = pool.ToList();
            var chosen = new List<Card>();
            while (chosen.Count < count && remaining.Count > 0)
            {
                int index = game.Random.Next(remaining.Count);
                chosen.Add(remaining[index]);
                remaining.RemoveAt(index);
            }
            if (chosen.Count > 0) game.OnRandomHappened(true);
            return chosen;
        }

        // GDB_844 Detailed Notes: Discover a Beast costing (5) or more; the chosen card is discounted by (2) in hand.
        private static void DetailedNotes(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.All
                .Where(c => c.Type == CardType.MINION && c.IsRace(Race.BEAST) && c.Collectible && c.Implemented && c.Cost >= 5)
                .ToArray();
            if (pool.Length == 0) return;
            var offers = PickDistinctOffers(game, pool, 3);
            if (offers.Count == 0) return;
            Generic.CreateChoiceCards(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers.ToArray(),
                new CustomTask(DiscountDetailedNotes));
            if (controller.Choice != null) game.Facts.MarkDiscover(controller.Choice);
        }

        private static void DiscountDetailedNotes(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Playable p && target.Zone == controller.HandZone)
                CostRules.AddModifier(p, EffectOperator.SUB, 2);
        }

        // GDB_468 Wakener of Souls: resurrect a different friendly minion that had Deathrattle, using the recorded death
        // records (Wakener's own card is excluded) at the Deathrattle position.
        private static void WakenerOfSouls(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var deaths = game.HistoryFacts.Query.FriendlyDeaths(controller.Id).Where(death =>
            {
                var definition = death.Definition.ReadDefinition();
                return definition.Deathrattle && !definition.IsSameCardAs(source.Card);
            }).ToArray();
            if (deaths.Length == 0) return;
            var chosen = deaths.Length == 1 ? deaths[0] : deaths[game.Random.Next(deaths.Length)];
            if (deaths.Length > 1) game.OnRandomHappened(true);
            int position = EffectContext.DeathrattlePosition(controller, source);
            ComplexTask.SummonRecordedDeath(controller, source, chosen, position);
        }

        // GDB_478 Assimilating Blight: Discover a 3-Cost Deathrattle minion; the SUMMON choice path summons the picked
        // offer, then the after-choose task grants Reborn through TTN_719e6.
        private static void AssimilatingBlight(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.All
                .Where(c => c.Type == CardType.MINION && c.Cost == 3 && c.Collectible && c.Implemented && c[GameTag.DEATHRATTLE] == 1)
                .ToArray();
            if (pool.Length == 0) return;
            var offers = PickDistinctOffers(game, pool, 3);
            if (offers.Count == 0) return;
            Generic.CreateChoiceCards(controller, source, null, ChoiceType.GENERAL, ChoiceAction.SUMMON, offers.ToArray(),
                new CustomTask(GiveSummonedReborn));
            if (controller.Choice != null) game.Facts.MarkDiscover(controller.Choice);
        }

        private static void GiveSummonedReborn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Minion m && m.Zone == controller.BoardZone && !m.IsDead && !m.ToBeDestroyed)
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_719e6"), (IPlayable)source, m);
                m[GameTag.HAS_BEEN_REBORN] = 0;
            }
        }

        // Chooses one random enemy character for an attacking minion: Taunt minions when any exist, otherwise any enemy
        // minion or the enemy hero. Announces the random event when more than one candidate exists.
        private static ICharacter PickRandomAttackVictim(Game game, Controller opponent)
        {
            var victims = new List<ICharacter>();
            var taunts = opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && !m.IsDead && m[GameTag.TAUNT] == 1).ToArray();
            if (taunts.Length > 0)
                victims.AddRange(taunts);
            else
            {
                victims.AddRange(opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && !m.IsDead));
                if (opponent.Hero != null && !opponent.Hero.ToBeDestroyed && !opponent.Hero.IsImmune)
                    victims.Add(opponent.Hero);
            }
            if (victims.Count == 0) return null;
            var victim = victims.Count == 1 ? victims[0] : victims[game.Random.Next(victims.Count)];
            if (victims.Count > 1) game.OnRandomHappened(true);
            return victim;
        }

        // GDB_233 Dwarf Planet: fill free friendly board slots with random collectible implemented 2-Cost minions; each
        // newly summoned minion that is still alive then attacks a random enemy.
        private static void DwarfPlanet(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.All.Where(c => c.Type == CardType.MINION && c.Cost == 2 && c.Collectible && c.Implemented).ToArray();
            if (pool.Length == 0) return;
            // TITANS final batch: newly implemented 2-Cost collectibles (TTN_484/840) changed the seeded picks, which can
            // now include Khadgar (CORE_DAL_575): the spell's summons then double, and the doubled bodies are just
            // as much "minions summoned by Dwarf Planet that attack" as the primary tokens. Track every body that
            // appeared on the controller's board during the fill, not only the token returned by each SummonBlock.
            var before = new HashSet<int>(controller.BoardZone.GetAll().Select(m => m.Id));
            for (int i = 0; i < 7 && !controller.BoardZone.IsFull; i++)
            {
                var card = pool.Length == 1 ? pool[0] : pool[game.Random.Next(pool.Length)];
                if (pool.Length > 1) game.OnRandomHappened(true);
                var token = (Minion)Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, token, -1, source);
                game.DeathProcessingAndAuraUpdate();
            }
            var summoned = controller.BoardZone.GetAll()
                .Where(m => !before.Contains(m.Id) && !m.IsDead && !m.ToBeDestroyed).ToList();
            foreach (var attacker in summoned)
            {
                if (attacker.Zone != controller.BoardZone || attacker.IsDead || attacker.ToBeDestroyed) continue;
                var victim = PickRandomAttackVictim(game, controller.Opponent);
                if (victim == null) break;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, attacker, victim, new TaskStack());
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // ---------------------------------------------------------------- Round 15 helpers

        // GDB_840 Extraterrestrial Egg: summon the printed GDB_840t Eggburster (3/5 Beast) and make it attack the enemy
        // character with the lowest current Health (enemy minions and the enemy hero are candidates; ties are random).
        private static void ExtraterrestrialEgg(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var token = (Minion)Entity.FromCard(controller, Cards.FromId("GDB_840t"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, token, -1, source);
            game.DeathProcessingAndAuraUpdate();
            if (token.Zone != controller.BoardZone || token.IsDead || token.ToBeDestroyed) return;
            var opponent = controller.Opponent;
            var enemies = new List<ICharacter>();
            enemies.AddRange(opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed && m.Health > 0));
            if (opponent.Hero != null && !opponent.Hero.ToBeDestroyed) enemies.Add(opponent.Hero);
            if (enemies.Count == 0) return;
            int lowest = enemies.Min(e => e.Health);
            var candidates = enemies.Where(e => e.Health == lowest).ToArray();
            var victim = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, token, victim, new TaskStack());
            game.DeathProcessingAndAuraUpdate();
        }

        // GDB_235 Exarch Akama: after Akama attacks, every other friendly minion has its attack count and exhaustion
        // reset so it can attack again; Akama itself is excluded and stays exhausted after its attack.
        private static void Akama(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            foreach (var m in controller.BoardZone.Interactable
                .Where(m => !ReferenceEquals(m, me) && !m.IsDead && !m.ToBeDestroyed).ToArray())
            {
                m.NumAttacksThisTurn = 0;
                if (!m.IsFrozen) m.IsExhausted = false;
            }
        }

        // GDB_227 Jettison: spend 2 Armor when available to queue a second Discover-a-spell; otherwise one Discover.
        private static void Jettison(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int repeat = 1;
            var hero = controller.Hero;
            if (hero != null && hero.Armor >= 2)
            {
                hero.Armor -= 2;
                repeat = 2;
            }
            new DiscoverTask(CardType.SPELL, CardClass.INVALID, default, ChoiceAction.HAND, null, repeat)
                .Process(game, controller, source, target, stack);
        }

        // GDB_441 Anchorite: every non-silenced Anchorite in play sees a minion other than itself being Overhealed and
        // grants it extra Health equal to the overheal amount (heal - missing Health) via GDB_441e Devotion.
        private static void AnchoriteOverheal(IPlayable source, ICharacter target, int heal, int missing)
        {
            if (!(target is Minion healed) || heal <= missing) return;
            int overheal = heal - missing;
            var game = healed.Game;
            if (game == null) return;
            var listeners = new[] { game.Player1, game.Player2 }
                .SelectMany(pl => pl.BoardZone.Interactable)
                .Where(m => m.Card.Id == "GDB_441" && !m.IsDead && !m.ToBeDestroyed && !m.IsSilenced && !ReferenceEquals(m, healed))
                .ToArray();
            foreach (var anchorite in listeners)
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_441e"), anchorite, healed, overheal);
        }

        // GDB_470 Exarch Maladaar: the next card played from hand this turn costs Corpses instead of Mana.
        private static void Maladaar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            CostRules.AddNextCardRule(controller, kind: SabberStoneCore.Model.Costs.CostPaymentKind.Corpses, expiryTurn: game.Turn);
        }

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity, bool collectible = true)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost ||
                card.Class != cardClass || card.Rarity != rarity || (int)card.Set != Space || card.Collectible != collectible ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)))
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name, string text)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != Space || card.Collectible || card.Text != text)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
