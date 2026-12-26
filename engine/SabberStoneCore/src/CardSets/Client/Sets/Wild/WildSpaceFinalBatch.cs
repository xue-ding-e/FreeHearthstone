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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// THE_GREAT_DARK_BEYOND (set 1935, SPACE) final batch: the remaining collectible GDB/SC cards that still had no
    /// executable script after WildSpaceBatch, WildStarshipSpaces, WildSpacePackage and WildSpaceTailBatch. Registered
    /// by <see cref="WildModules"/> as Wild effect modules; every collectible is marked implemented and kept out of the
    /// frozen legacy random pools, and every printed token/enchantment is registered as non-collectible.
    ///
    ///  - GDB_108 Starlight Reactor (3-mana 3/3 Druid Starship Piece): after the controller casts an Arcane spell, recast
    ///    it with random targets through a fresh automatic PlayTask (HistoryCastKind.Repeat); the printed GDB_108e actor
    ///    is attached to a launched Starship through StarshipRules.OnInherit once per copy in the ledger.
    ///  - GDB_140 Celestial Aura (6-mana Paladin spell, lasts 3 turns): shared AuraSpellRules timed Aura whose
    ///    Restless BOARD Aura carries the printed GDB_140e "Celestial" (Attack and Health are 10) on the controller's
    ///    only minion. It is applied/detached as the board goes 1 <-> 2+ minions, so the adjustment is set once and
    ///    re-set only after the controller drops back to exactly one minion (official ruling in the card notes); damage
    ///    is preserved by the Health SET effect.
    ///  - GDB_234 Spore Empress Moldara (6-mana 6/7 Warrior Legendary): Start of Game shuffles seven printed GDB_234t
    ///    "Replicating Spore" tokens (5-mana Warrior spells) into the deck; Battlecry casts a fresh copy of the Spore.
    ///    Each Spore cast summons every 5-Cost minion stored by earlier Spore casts in cast order and then one new random
    ///    5-Cost minion (Wild Summon pool, same recipe as the other "summon a random N-Cost minion" cards), storing the
    ///    new one for later Spores. Stored printed card ids live in private Controller tags (SpaceFinalRules).
    ///  - GDB_118 Xor'toth, Breaker of Stars (5-mana 5/5 DH Demon Legendary): Battlecry adds the printed unplayable
    ///    GDB_118t "Star of Origination" at the left end and GDB_118t2 "Star of Conclusion" at the right end of the hand
    ///    (through the normal hand-add pipeline, so a full hand burns). The shared HandChanged hook watches hand adds and
    ///    removes: the first time the two Stars are adjacent in hand they collide once, are consumed, and deal 5 damage
    ///    to all enemies; if one is discarded the other stays stuck in hand.
    ///  - GDB_133 Pocket Dimension (4-mana Mage Arcane spell): Discover a spell; after each picked spell the offers are
    ///    sampled again from the full Wild spell pool. The first offer round containing any spell identity already seen
    ///    in an earlier option list of this cast ends the effect without offering that round; the offers seen so far are
    ///    kept on the source spell in private tags, so the pending suspension survives clone/snapshot.
    ///  - GDB_136 Exarch Hataaru (5-mana 5/5 Mage Legendary Draenei): Battlecry is a suspendable Discover a spell whose
    ///    pick adds the spell to hand, reduces its Cost by (1) through CostRules and attaches the printed one-turn
    ///    GDB_136e actor. GDB_136e is a FollowRules after-play grant: when the discounted spell is played this turn, the
    ///    same recipe runs again (Discover another spell, reduce by 1, attach a fresh actor). Not playing it lets the
    ///    one-turn actor expire at end of turn; discarding/bouncing it removes the actor with the hand exit.
    ///  - GDB_120 The Exodar (7-mana 6/8 Neutral Legendary): Battlecry, if building a Starship (waiting Permanent on the
    ///    board), launches it immediately (StarshipRules.CanLaunch/Launch, with pending launch discounts applied so the
    ///    Battlecry launch itself is free) and opens the three printed Protocol choice cards GDB_100a Emergency Repairs
    ///    (gain Armor equal to the Starship's Health, twice), GDB_100b Offensive Formation (deal damage equal to the
    ///    Starship's Attack randomly split among all enemies, 1-damage missiles) and GDB_100c Crew Transport (get copies
    ///    of all the Starship's Pieces with their Costs set to (1) in hand). The protocols are registered as
    ///    non-collectible spells and executed by the Exodar continuation (or standalone through the same recipe when a
    ///    launched Starship is available).
    ///
    /// Runtime proofs: tests/engine-proof/SpaceFinalProof.cs (`--space-final-only`).
    /// </summary>
    internal static class WildSpaceFinalBatch
    {
        private const int Space = 1935;
        private const int ArcaneSchool = 1;
        private const int HolySchool = 5;

        internal const string ReactorId = "GDB_108";
        internal const string ReactorActorId = "GDB_108e";
        internal const string CelestialAuraId = "GDB_140";
        internal const string CelestialId = "GDB_140e";
        internal const string MoldaraId = "GDB_234";
        internal const string SporeId = "GDB_234t";
        internal const string XorTothId = "GDB_118";
        internal const string StarLeftId = "GDB_118t";
        internal const string StarRightId = "GDB_118t2";
        internal const string PocketId = "GDB_133";
        internal const string HataaruId = "GDB_136";
        internal const string HataaruActorId = "GDB_136e";
        internal const string ExodarId = "GDB_120";
        internal const string ProtocolArmorId = "GDB_100a";
        internal const string ProtocolDamageId = "GDB_100b";
        internal const string ProtocolPiecesId = "GDB_100c";

        private const int PocketMaxRounds = 40;

        private static readonly OfflinePoolFilter SpellDiscover =
            OfflinePoolFilter.Discover(type: CardType.SPELL, scope: PoolScope.Wild);

        // GDB_136: Discover a spell, reduce its Cost by (1), attach GDB_136e; the grant's after-play trigger runs the
        // same recipe again while the actor is still alive this turn.
        private static readonly SuspendableTask HataaruRecipe = StateTaskList.Suspendable("wild/GDB_136/v1",
            new DiscoverThenContinueTask(HataaruOffers, DiscoverRealRules.PrepareDiscover),
            new CustomTask(HataaruPick));

        // GDB_133: one Discover + take step per round; the offers callback returns an empty list (no choice) once a
        // repeated offer is seen and marks the cast stopped, so the remaining steps are no-ops.
        private static readonly SuspendableTask PocketRecipe = BuildPocketRecipe();

        private static SuspendableTask BuildPocketRecipe()
        {
            var steps = new List<ISimpleTask>(PocketMaxRounds * 2);
            for (int i = 0; i < PocketMaxRounds; i++)
            {
                steps.Add(new DiscoverThenContinueTask(PocketOffers, DiscoverRealRules.PrepareDiscover));
                steps.Add(new CustomTask(PocketTake));
            }
            return StateTaskList.Suspendable("wild/GDB_133/v1", steps.ToArray());
        }

        // GDB_120: launch first (stores the launched ship id in stack.Number), then offer the three printed Protocols,
        // then run the chosen Protocol against the launched Starship.
        private static readonly SuspendableTask ExodarRecipe = StateTaskList.Suspendable("wild/GDB_120/v1",
            new CustomTask(ExodarLaunch),
            new DiscoverThenContinueTask(ExodarProtocolOffers),
            new CustomTask(ExodarProtocolPick));

        [ThreadStatic] private static bool _resolvingStarCollision;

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

            // ================================================================ GDB_108 Starlight Reactor

            // [GDB_108] 星光反应堆 (Starlight Reactor) - 3-mana 3/3 Druid Rare Starship Piece:
            // After you cast an Arcane spell, recast it (targets chosen randomly). Starship Piece.
            Add(110233, ReactorId, card =>
            {
                Require(card, ReactorId, CardType.MINION, 3, 3, 3, CardClass.DRUID, Rarity.RARE);
                Require(card.Name == "Starlight Reactor" && StarshipRules.IsStarshipPiece(card)
                    && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
                    ReactorId, "Arcane recast Starship Piece body");
                card.Power = new Power { Trigger = ArcaneRecastTrigger() };
            });
            // [GDB_108e] Starlight Reactor - printed actor: "After you cast an Arcane spell, recast it (targets chosen
            // randomly)." Re-attached to a launched Starship once per GDB_108 copy in its ledger.
            Add(110234, ReactorActorId, card =>
            {
                RequireEnchant(card, ReactorActorId, CardClass.DRUID, "Starlight Reactor",
                    "After you cast an Arcane spell, recast it <i>(targets chosen randomly)</i>.");
                card.Power = new Power { Trigger = ArcaneRecastTrigger() };
            });
            StarshipRules.RegisterPiece(ReactorId, new StarshipPieceEffect
            {
                OnInherit = (g, c, ship, stack) => Generic.AddEnchantmentBlock(g, Cards.FromId(ReactorActorId), ship, ship)
            });

            // ================================================================ GDB_140 Celestial Aura

            // [GDB_140] 星空光环 (Celestial Aura) - 6-mana Paladin Epic Holy spell, lasts 3 turns:
            // While you have exactly 1 minion in play, its Attack and Health are 10. Lasts 3 turns.
            Add(111651, CelestialAuraId, card =>
            {
                Require(card, CelestialAuraId, CardType.SPELL, 6, 0, 0, CardClass.PALADIN, Rarity.EPIC);
                Require(card.Name == "Celestial Aura" && card[GameTag.SPELL_SCHOOL] == HolySchool
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1
                    && card[(GameTag)3429] == 1 && card[GameTag.DISCOVER] == 0,
                    CelestialAuraId, "three-turn Holy Paladin Aura spell");
                AuraSpellRules.Declare(card, 3, AuraSpellClock.OwnerEnd, aura: new Aura(AuraType.BOARD, CelestialId)
                {
                    Restless = true,
                    // untouchable-ok: official "exactly 1 minion in play" counts every friendly minion, including Dormant and Untouchable ones.
                    Condition = new SelfCondition(p => p is Minion m && m.Controller.BoardZone.Count == 1)
                });
            });
            // [GDB_140e] 直抵星空 (Celestial) - "Celestial Aura is making this a 10/10."
            // SET Attack and Health to 10: the Damage already on the minion is preserved (10 max Health minus damage),
            // and de-applying the attachment restores the minion's previous stats when a second minion is present.
            Add(117898, CelestialId, card =>
            {
                RequireEnchant(card, CelestialId, CardClass.NEUTRAL, "Celestial", "Celestial Aura is making this a 10/10.");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(10)) };
            });

            // ================================================================ GDB_234 Spore Empress Moldara

            // [GDB_234] 孢子女皇摩尔达拉 (Spore Empress Moldara) - 6-mana 6/7 Warrior Legendary:
            // Start of Game: Shuffle 7 Replicating Spores into your deck. Battlecry: Cast one.
            Add(110921, MoldaraId, card =>
            {
                Require(card, MoldaraId, CardType.MINION, 6, 6, 7, CardClass.WARRIOR, Rarity.LEGENDARY);
                Require(card.Name == "Spore Empress Moldara" && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.ELITE] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    MoldaraId, "Moldara Start of Game / Battlecry body");
                StartOfGameRules.Declare(card, ShuffleSpores);
                card.Power = new Power { PowerTask = new CustomTask(CastOneSpore) };
            });
            // [GDB_234t] 复制孢子 (Replicating Spore) - 5-mana Warrior spell token:
            // Summon a random 5-Cost minion. Your future Replicating Spores summon it as well.
            Add(111919, SporeId, card =>
            {
                Require(card.Id == SporeId && card.Name == "Replicating Spore" && card.Type == CardType.SPELL
                    && card.Cost == 5 && card.Class == CardClass.WARRIOR && !card.Collectible && (int)card.Set == Space
                    && card[GameTag.BATTLECRY] == 0,
                    SporeId, "non-collectible 5-mana Warrior Replicating Spore token");
                card.Power = new Power { PowerTask = new CustomTask(CastSpore) };
            });

            // ================================================================ GDB_118 Xor'toth, Breaker of Stars

            // [GDB_118] 佐托斯，星辰毁灭者 (Xor'toth, Breaker of Stars) - 5-mana 5/5 DH Demon Legendary:
            // Battlecry: Add two Stars to both sides of your hand. When they collide, deal 5 damage to all enemies.
            Add(110923, XorTothId, card =>
            {
                Require(card, XorTothId, CardType.MINION, 5, 5, 5, CardClass.DEMONHUNTER, Rarity.LEGENDARY);
                Require(card.Name == "Xor'toth, Breaker of Stars" && card.IsRace(Race.DEMON)
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    XorTothId, "Demon Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(XorTothBattlecry) };
            });
            // [GDB_118t] 创生之星 (Star of Origination) - 0-mana DH spell token, hide cost, unplayable in hand:
            // Once this is next to Star of Conclusion, deal $5 damage to all enemies.
            Add(110924, StarLeftId, card =>
            {
                RequireStar(card, StarLeftId, "Star of Origination", "Star of Conclusion");
                card.Power = new Power();
            });
            // [GDB_118t2] 终结之星 (Star of Conclusion) - 0-mana DH spell token, hide cost, unplayable in hand:
            // Once this is next to Star of Origination, deal $5 damage to all enemies.
            Add(114260, StarRightId, card =>
            {
                RequireStar(card, StarRightId, "Star of Conclusion", "Star of Origination");
                card.Power = new Power();
            });

            // ================================================================ GDB_133 Pocket Dimension

            // [GDB_133] 袖珍次元 (Pocket Dimension) - 4-mana Mage Epic Arcane spell:
            // Discover a spell. Repeat until you see one for the second time.
            Add(111344, PocketId, card =>
            {
                Require(card, PocketId, CardType.SPELL, 4, 0, 0, CardClass.MAGE, Rarity.EPIC);
                Require(card.Name == "Pocket Dimension" && card[GameTag.SPELL_SCHOOL] == ArcaneSchool
                    && card[GameTag.DISCOVER] == 1 && card[GameTag.BATTLECRY] == 0,
                    PocketId, "Arcane Discover spell");
                card.Power = new Power { PowerTask = PocketRecipe };
            });

            // ================================================================ GDB_136 Exarch Hataaru

            // [GDB_136] 大主教哈塔鲁 (Exarch Hataaru) - 5-mana 5/5 Mage Legendary Draenei:
            // Battlecry: Discover a spell and reduce its Cost by (1). If you play it this turn, repeat this effect.
            Add(111893, HataaruId, card =>
            {
                Require(card, HataaruId, CardType.MINION, 5, 5, 5, CardClass.MAGE, Rarity.LEGENDARY);
                Require(card.Name == "Exarch Hataaru" && card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.DISCOVER] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    HataaruId, "Draenei Discover Battlecry body");
                card.Power = new Power { PowerTask = HataaruRecipe };
            });
            // [GDB_136e] 大主教哈塔鲁 (Exarch Hataaru) - printed one-turn actor: "If played this turn, Discover another
            // spell." Attached to the discovered spell; FollowRules grant: the AFTER_PLAY_CARD trigger runs the shared
            // Discover recipe again, removes itself once triggered, or expires with the one-turn clock at end of turn.
            Add(114355, HataaruActorId, card =>
            {
                Require(card.Id == HataaruActorId && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.MAGE
                    && card.Name == "Exarch Hataaru" && !card.Collectible && (int)card.Set == Space
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1
                    && (card.Text ?? "").Trim() == "If played this turn, <b>Discover</b> another spell.",
                    HataaruActorId, "one-turn repeat Discover actor");
                FollowRules.ConfigureGrant(card, HataaruRecipe);
            });

            // ================================================================ GDB_120 The Exodar + Protocols

            // [GDB_120] 埃索达 (The Exodar) - 7-mana 6/8 Neutral Legendary:
            // Battlecry: If you're building a Starship, launch it and choose a Protocol!
            Add(110326, ExodarId, card =>
            {
                Require(card, ExodarId, CardType.MINION, 7, 6, 8, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.Name == "The Exodar" && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1
                    && card[GameTag.TRIGGER_VISUAL] == 0 && !StarshipRules.IsStarshipPiece(card),
                    ExodarId, "Exodar launch Battlecry body");
                card.Power = new Power { PowerTask = ExodarRecipe };
            });
            // [GDB_100a] 紧急修复 (Emergency Repairs) - printed Protocol choice card (0-mana neutral spell, hide cost):
            // Gain Armor equal to the Starship's Health, twice.
            Add(110105, ProtocolArmorId, card =>
            {
                RequireProtocol(card, ProtocolArmorId, "Emergency Repairs");
                card.Power = new Power { PowerTask = new CustomTask(ProtocolCast) };
            });
            // [GDB_100b] 攻击队形 (Offensive Formation) - printed Protocol choice card:
            // Deal damage equal to the Starship's Attack randomly split between all enemies.
            Add(110106, ProtocolDamageId, card =>
            {
                RequireProtocol(card, ProtocolDamageId, "Offensive Formation");
                card.Power = new Power { PowerTask = new CustomTask(ProtocolCast) };
            });
            // [GDB_100c] 乘务转运 (Crew Transport) - printed Protocol choice card:
            // Get copies of all of the Starship's Pieces. Set their Costs to (1).
            Add(110107, ProtocolPiecesId, card =>
            {
                RequireProtocol(card, ProtocolPiecesId, "Crew Transport");
                card.Power = new Power { PowerTask = new CustomTask(ProtocolCast) };
            });
        }

        // ================================================================ registration helpers

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity, bool collectible = true)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost || card.Class != cardClass || card.Rarity != rarity ||
                (int)card.Set != Space || card.Collectible != collectible ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)) ||
                (type != CardType.MINION && (atk != 0 || health != 0)))
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name, string text)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != Space || card.Collectible || card.Text != text)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }

        // GDB_118t / GDB_118t2: printed 0-Cost Demon Hunter spell tokens with hidden cost that cannot be played by
        // themselves (official ruling). PlayAvailabilityPredicate false keeps them out of every PlayCard option.
        private static void RequireStar(Card card, string id, string name, string other)
        {
            Require(card.Id == id && card.Name == name && card.Type == CardType.SPELL && card.Cost == 0
                && card.Class == CardClass.DEMONHUNTER && !card.Collectible && (int)card.Set == Space
                && card[GameTag.HIDE_COST] == 1 && card[GameTag.BATTLECRY] == 0
                && card.Text == "Once this is next to " + other + ", deal $5 damage to all enemies.",
                id, "unplayable hand Star token");
            card.PlayAvailabilityPredicate = (c, _) => false;
        }

        // GDB_100a/b/c: printed 0-Cost neutral Protocol choice cards with hidden cost (never deck-admitted).
        private static void RequireProtocol(Card card, string id, string name)
        {
            Require(card.Id == id && card.Name == name && card.Type == CardType.SPELL && card.Cost == 0
                && card.Class == CardClass.NEUTRAL && !card.Collectible && (int)card.Set == Space
                && card[GameTag.HIDE_COST] == 1 && card[GameTag.BATTLECRY] == 0 && card[GameTag.DISCOVER] == 0,
                id, "Exodar Protocol choice card");
        }

        // ================================================================ GDB_108 Starlight Reactor scripts

        private static Trigger ArcaneRecastTrigger() => new Trigger(TriggerType.AFTER_CAST)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            Condition = new SelfCondition(me => me is Spell cast && cast.Card[GameTag.SPELL_SCHOOL] == ArcaneSchool),
            SingleTask = new CustomTask(RecastArcane)
        };

        // "After you cast an Arcane spell, recast it (targets chosen randomly)." Hand casts only: AFTER_CAST is the
        // player-cast event (automatic/repeat casts do not raise it), so the recast cannot trigger itself. The recast is
        // a fresh automatic Spell of the same definition credited to the piece/actor and recorded as HistoryCastKind.Repeat;
        // PlayTask picks a random legal target for targeted spells and a random Choose One branch where applicable.
        private static void RecastArcane(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Spell cast = game.CurrentEventData?.EventSource as Spell ?? target as Spell;
            if (cast == null || cast.Card[GameTag.SPELL_SCHOOL] != ArcaneSchool) return;
            if (source is Minion piece)
            {
                // untouchable-ok: own trigger-owner state check, not a board candidate read; a Dormant/Untouchable Reactor does not cast.
                if (piece.Controller != controller || piece.Zone != controller.BoardZone || piece.IsDead
                    || piece.ToBeDestroyed || piece.IsSilenced || piece.IsDormant) return; // untouchable-ok: own trigger-owner state check, not a board candidate read
            }
            else if (source is Enchantment actor)
            {
                // untouchable-ok: own inherited-actor host state check; a Dormant/Untouchable launched Starship does not recast.
                if (!(actor.Target is Minion ship) || ship.Controller != controller || ship.Zone != controller.BoardZone
                    || ship.IsDead || ship.ToBeDestroyed || ship.IsSilenced || ship.IsDormant || actor.Controller != controller) return; // untouchable-ok: own inherited-actor host state check
            }
            else return;
            Spell recast = (Spell)Entity.FromCard(controller, cast.Card, new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            var recastTask = new PlayTask(PlayType.SPELL, randTarget: true);
            using (var historyCast = game.Facts.Cast(recast, HistoryCastKind.Repeat))
            {
                historyCast.AllowBodyClaim = true;
                recastTask.Process(game, controller, source, null, new TaskStack { Playables = new[] { (IPlayable)recast } });
                historyCast.Complete();
            }
            game.DeathProcessingAndAuraUpdate();
        }

        // ================================================================ GDB_234 Spore Empress Moldara scripts

        // Start of Game: shuffle seven fresh printed Replicating Spores into the controller's deck. Each copy is a new
        // entity credited to Moldara; a full deck (60 cards) receives as many as fit.
        private static void ShuffleSpores(IPlayable source)
        {
            Controller owner = source?.Controller;
            if (owner == null || owner.DeckZone == null) return;
            Game game = owner.Game;
            Card spore = Cards.FromId(SporeId);
            for (int i = 0; i < 7 && !owner.DeckZone.IsFull; i++)
            {
                var copy = Entity.FromCard(owner, spore, new EntityData
                {
                    [GameTag.CREATOR] = source.Id,
                    [GameTag.DISPLAYED_CREATOR] = source.Id
                });
                Generic.ShuffleIntoDeck(owner, source, copy, revealGenerated: true);
            }
        }

        // Battlecry: Cast one. A Replicating Spore is a normal 5-mana spell; the Battlecry casts a fresh copy of it
        // (the shuffled deck copies stay in the deck). The cast goes through the standard automatic PlayTask so the
        // token's own PowerTask runs, history records an effect cast, and an empty pool simply does nothing.
        private static void CastOneSpore(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Spell spore = (Spell)Entity.FromCard(controller, Cards.FromId(SporeId), new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            new PlayTask(PlayType.SPELL, randTarget: true).Process(game, controller, source, null,
                new TaskStack { Playables = new[] { (IPlayable)spore } });
            game.DeathProcessingAndAuraUpdate();
        }

        // Replicating Spore: summon every 5-Cost minion stored by earlier Spores in cast order, then summon one new
        // random 5-Cost minion and store it for future Spores. Board space is checked before each summon; a new minion
        // that could not be summoned is not stored. The random minion uses the shared Wild Summon random pool for the
        // game's format ("random 5-Cost minion" pool), excluding the spell itself.
        private static void CastSpore(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] stored = SpaceFinalRules.MoldaraStored(controller);
            foreach (Card card in stored)
            {
                if (controller.BoardZone.IsFull) return;
                if (card == null || card.Type != CardType.MINION) continue;
                new SummonTask(card: card).Process(game, controller, source, null, new TaskStack());
            }
            if (controller.BoardZone.IsFull) return;
            Card pick = PickRandomFiveCostMinion(game, controller, source);
            if (pick == null) return;
            // untouchable-ok: board occupancy count for summon-space detection only; no board candidates are selected or targeted.
            int before = controller.BoardZone.Count;
            new SummonTask(card: pick).Process(game, controller, source, null, new TaskStack());
            // untouchable-ok: board occupancy count after the summon; detects whether the new minion actually entered play.
            if (controller.BoardZone.Count > before) SpaceFinalRules.AddMoldaraStored(controller, pick);
        }

        private static Card PickRandomFiveCostMinion(Game game, Controller controller, IEntity source)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source);
            if (!pool.TryMinionsOfCost(5, out List<Card> bucket)) return null;
            IReadOnlyList<Card> candidates = pool.WithoutSource(bucket, source);
            if (candidates.Count == 0) return null;
            game.OnRandomHappened(true);
            return candidates[game.Random.Next(candidates.Count)];
        }

        // ================================================================ GDB_118 Xor'toth scripts

        // Battlecry: Star of Origination goes to the left end of the hand, Star of Conclusion to the right end. Both go
        // through the shared hand-entry phase, so a full hand burns the overflow Star instead of bypassing the limit.
        private static void XorTothBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            AddStarToHand(controller, source, StarLeftId, 0);
            AddStarToHand(controller, source, StarRightId, -1);
        }

        private static void AddStarToHand(Controller controller, IEntity source, string id, int position)
        {
            IPlayable star = Entity.FromCard(controller, Cards.FromId(id), new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            Generic.AddHandPhaseAt(controller, star, position);
        }

        /// <summary>
        /// WildEffectHooks.HandChanged: called whenever a card enters or leaves a hand. When the two Stars are adjacent
        /// in their owner's hand they collide (and are consumed) once, dealing 5 damage to all enemies of that player.
        /// Guarded against the re-entrant hand removals it performs itself. A Star whose partner was discarded stays
        /// alone and unplayable in hand; no collision can happen without both Stars.
        /// </summary>
        internal static void OnHandChanged(Controller owner)
        {
            if (_resolvingStarCollision || owner == null) return;
            Game game = owner.Game;
            if (game == null || game.State != State.RUNNING || owner.HandZone == null) return;
            var hand = owner.HandZone;
            for (int i = 0; i + 1 < hand.Count; i++)
            {
                IPlayable first = hand[i], second = hand[i + 1];
                bool pair = first.Card.IsSameCardAs(Cards.FromId(StarLeftId)) && second.Card.IsSameCardAs(Cards.FromId(StarRightId))
                    || first.Card.IsSameCardAs(Cards.FromId(StarRightId)) && second.Card.IsSameCardAs(Cards.FromId(StarLeftId));
                if (!pair) continue;
                _resolvingStarCollision = true;
                IPlayable source;
                try
                {
                    IPlayable removedFirst = hand.Remove(first);
                    IPlayable removedSecond = hand.Remove(second);
                    if (removedFirst != null) owner.GraveyardZone.Add(removedFirst);
                    if (removedSecond != null) owner.GraveyardZone.Add(removedSecond);
                    source = removedFirst ?? removedSecond ?? first;
                    if (game.State == State.RUNNING)
                    {
                        new DamageTask(5, EntityType.ENEMIES).Process(game, owner, source, null, new TaskStack());
                        game.DeathProcessingAndAuraUpdate();
                    }
                }
                finally
                {
                    _resolvingStarCollision = false;
                }
                break;
            }
        }

        // ================================================================ GDB_133 Pocket Dimension scripts

        // Each round samples a fresh three-spell Discover from the full Wild spell pool for the caster (Mage + Neutral,
        // implemented and constructible; the source spell itself is excluded by the shared pool). The round is shown
        // only if none of its offers is a spell identity already offered in this cast; the first round containing a
        // repeated identity ends the effect without offering it. Every accepted round's offers are recorded on the
        // source spell before the choice opens, so a clone/snapshot keeps the seen set and the stop state.
        private static Card[] PocketOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var actor = source as IPlayable;
            if (actor == null || SpaceFinalRules.PocketStopped(actor)) return Array.Empty<Card>();
            Card[] offers = OfflineCardPools.SampleDistinct(game, SpellDiscover, controller.HeroClass,
                actor.Card.AssetId, PoolDestination.Hand, controller: controller);
            if (offers.Length == 0)
            {
                SpaceFinalRules.StopPocket(actor);
                return Array.Empty<Card>();
            }
            var seen = new HashSet<int>(SpaceFinalRules.PocketSeen(actor));
            if (offers.Any(card => seen.Contains(card.Identity)) || seen.Count + offers.Length > SpaceFinalRules.PocketMaxSeen)
            {
                SpaceFinalRules.StopPocket(actor);
                return Array.Empty<Card>();
            }
            SpaceFinalRules.AddPocketSeen(actor, offers);
            return offers;
        }

        // The picked spell is moved from the private offer zone into the hand through the normal add-hand phase (a full
        // hand burns it). The next round's offers callback then decides whether the effect continues.
        private static void PocketTake(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            IPlayable chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Controller != controller) return;
            if (chosen.Zone == controller.HandZone) return;
            if (!Generic.RemoveFromZone(controller, chosen)) return;
            Generic.AddHandPhase(controller, chosen);
        }

        // ================================================================ GDB_136 Exarch Hataaru scripts

        private static Card[] HataaruOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var actor = source as IPlayable;
            int sourceDbf = actor?.Card.AssetId ?? 0;
            return OfflineCardPools.SampleDistinct(game, SpellDiscover, controller.HeroClass, sourceDbf,
                PoolDestination.Hand, controller: controller);
        }

        // The chosen spell enters the hand, costs (1) less through the shared cost overlay (permanent while in hand), and
        // carries the printed one-turn GDB_136e actor. That actor's after-play grant runs HataaruRecipe again only when
        // this spell is actually played this turn.
        private static void HataaruPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            IPlayable chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Controller != controller) return;
            if (chosen.Zone != controller.HandZone)
            {
                if (!Generic.RemoveFromZone(controller, chosen)) return;
                Generic.AddHandPhase(controller, chosen);
            }
            if (chosen.Zone != controller.HandZone) return;
            if (chosen is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 1);
            IPlayable creator = source is Minion minion && minion.Controller == controller ? minion : controller.Hero;
            Generic.AddEnchantmentBlock(game, Cards.FromId(HataaruActorId), creator, chosen);
        }

        // ================================================================ GDB_120 The Exodar scripts

        // "If you're building a Starship, launch it ...": the waiting Permanent is launched through StarshipRules with
        // the pending "next launch costs (2) less" discount applied, so the Battlecry launch itself costs no mana. The
        // launched entity's id rides in stack.Number to the Protocol choice and pick.
        private static void ExodarLaunch(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack != null) stack.Number = 0;
            Minion ship = StarshipRules.WaitingStarship(controller);
            if (ship == null) return;
            // The Exodar's Battlecry launch is free: cover the current launch cost (5 minus any pending "next launch
            // costs (2) less" discounts) with a one-shot launch discount before the shared legality check, so the launch
            // is legal even when fewer than 5 mana remain after paying for The Exodar.
            int cost = StarshipRules.LaunchCost(controller);
            if (cost > 0) StarshipRules.ReduceNextLaunch(controller, cost);
            if (!StarshipRules.CanLaunch(controller, ship)) return;
            if (!StarshipRules.Launch(controller, ship)) return;
            if (stack != null) stack.Number = ship.Id;
        }

        private static Card[] ExodarProtocolOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            Minion ship = LaunchedShip(game, controller, stack);
            if (ship == null) return Array.Empty<Card>();
            return new[] { Cards.FromId(ProtocolArmorId), Cards.FromId(ProtocolDamageId), Cards.FromId(ProtocolPiecesId) };
        }

        private static void ExodarProtocolPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            IPlayable chosen = stack?.Playables?.LastOrDefault();
            Minion ship = LaunchedShip(game, controller, stack);
            if (chosen == null || ship == null) return;
            ApplyProtocol(game, controller, source, chosen.Card.Id, ship);
        }

        private static Minion LaunchedShip(Game game, Controller controller, TaskStack stack)
        {
            if (stack == null || stack.Number <= 0) return null;
            if (!game.IdEntityDic.TryGetValue(stack.Number, out IPlayable entity)) return null;
            var ship = entity as Minion;
            if (ship == null || ship.Controller != controller || ship.Zone != controller.BoardZone || ship.IsDead || ship.ToBeDestroyed)
                return null;
            return ship;
        }

        // Standalone Protocol spell body (the choice cards are normally executed by ExodarProtocolPick with the launched
        // Starship in context): resolve the recorded launched Starship while it is still on the controller's board.
        private static void ProtocolCast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable protocol)) return;
            int shipId = controller[SpaceFinalRules.ProtocolShip];
            if (shipId == 0 || !game.IdEntityDic.TryGetValue(shipId, out IPlayable entity)) return;
            var ship = entity as Minion;
            if (ship == null || ship.Controller != controller || ship.Zone != controller.BoardZone || ship.IsDead || ship.ToBeDestroyed)
                return;
            ApplyProtocol(game, controller, protocol, protocol.Card.Id, ship);
        }

        // GDB_100a Emergency Repairs: gain Armor equal to the Starship's Health, twice (two separate gain events).
        // GDB_100b Offensive Formation: Starship Attack many 1-damage missiles, each at a random enemy (heroes and
        //   minions; not Spell Damage, Erupting Volcano / Ravage recipe).
        // GDB_100c Crew Transport: one fresh copy of every printed piece in the Starship's ledger, added to hand through
        //   the normal hand-add phase (a full hand burns the copy) and set to Cost (1) through the shared cost overlay.
        private static void ApplyProtocol(Game game, Controller controller, IEntity source, string protocolId, Minion ship)
        {
            if (ship == null || ship.Controller != controller || ship.Zone != controller.BoardZone || ship.IsDead || ship.ToBeDestroyed)
                return;
            switch (protocolId)
            {
                case ProtocolArmorId:
                {
                    int health = Math.Max(0, ship.Health);
                    if (health <= 0) break;
                    Hero hero = controller.Hero;
                    if (hero == null || hero.IsDead || hero.ToBeDestroyed) break;
                    for (int i = 0; i < 2; i++) hero.GainArmor(source as IPlayable ?? ship, health);
                    break;
                }
                case ProtocolDamageId:
                {
                    int attack = Math.Max(0, ship.AttackDamage);
                    var shot = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1);
                    for (int i = 0; i < attack && game.State == State.RUNNING; i++)
                        shot.Process(game, controller, ship, null, new TaskStack());
                    game.DeathProcessingAndAuraUpdate();
                    break;
                }
                case ProtocolPiecesId:
                {
                    foreach (Card piece in StarshipRules.Pieces(ship))
                    {
                        if (piece == null || piece.Type != CardType.MINION) continue;
                        IPlayable copy = Entity.FromCard(controller, piece, new EntityData
                        {
                            [GameTag.CREATOR] = source?.Id ?? ship.Id,
                            [GameTag.DISPLAYED_CREATOR] = source?.Id ?? ship.Id
                        });
                        if (!Generic.AddHandPhase(controller, copy)) continue;
                        if (copy is Playable playable) CostRules.AddModifier(playable, EffectOperator.SET, 1);
                    }
                    break;
                }
            }
        }
    }
}
