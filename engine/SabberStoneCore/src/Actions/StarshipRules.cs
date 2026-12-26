using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// What one Starship Piece contributes to the Starship when it is launched or after it has been launched.
    /// Printed stats and printed keywords are read straight from the piece's <see cref="Card"/>; scripts that are not
    /// plain keywords are registered from the owning Wild card module through <see cref="StarshipRules.RegisterPiece"/>.
    /// </summary>
    public sealed class StarshipPieceEffect
    {
        /// <summary>"Battlecry: ... Also triggers on launch" / "When this is launched, ..." (resolves when the Starship launches).</summary>
        public Action<Game, Controller, Minion, TaskStack> OnLaunch;
        /// <summary>Deathrattle text the Starship inherits (resolves when the launched Starship dies).</summary>
        public Action<Game, Controller, Minion, TaskStack> OnDeathrattle;
        /// <summary>Spellburst effect: one shared Spellburst trigger fires once per copy of the piece.</summary>
        public Action<Game, Controller, Minion, TaskStack> OnSpellburst;
        /// <summary>"After this attacks, ..." effect the Starship inherits (fires once per copy of the piece per attack).</summary>
        public Action<Game, Controller, Minion, TaskStack> OnAfterAttack;
        /// <summary>
        /// Persistent "original effect" that is neither a printed keyword nor one of the launch/deathrattle/spellburst/
        /// after-attack triggers: a resting aura (GDB_103 first spell each turn costs (1) less) or a listening trigger
        /// (GDB_107 after the opponent plays a minion, attack it) is re-attached to the launched Starship once per copy
        /// of the piece in its ledger.
        /// </summary>
        public Action<Game, Controller, Minion, TaskStack> OnInherit;
    }

    /// <summary>
    /// Starship (THE_GREAT_DARK_BEYOND / Heroes of StarCraft, printed Starship Piece tag 3568).
    /// Official rules (Hearthstone Wiki "Starship" oldid 859774 and "Ability"/"Permanent"; 37.x):
    ///  - The first friendly Starship Piece that dies summons a Permanent Starship for its owner. It occupies a board
    ///    slot and counts toward the 7-minion limit, is untouchable/immune to normal effects and cannot attack.
    ///  - "Each Starship Piece that dies adds its original stats and effects to a Permanent Starship on the board."
    ///    Original = the piece's printed stats/keywords/effects, not buffs, damage or granted keywords on the body
    ///    that died. A buffed Ultra-Capacitor therefore contributes a 1/1 body; its Battlecry runs again on launch.
    ///  - The Starship is launched for 5 mana from the owner's following turns: the Permanent is replaced by a
    ///    minion with the combined stats and effects of the pieces that formed it. Launch is a mana payment and
    ///    counts as summoning the launched minion once (Patch 31.4.0 bug fixes).
    ///  - "When launched" effects trigger when the launch resolves; since Patch 32.2.0 they trigger in a random order.
    ///  - After a launch the next Starship Piece that dies summons a fresh Permanent Starship with an empty ledger.
    ///  - "If you're building a Starship..." is active while a waiting Permanent Starship is on the board.
    ///
    /// Per-match state lives in private GameTags on Controller and the Permanent entity (no new fields or discovered
    /// snapshot-schema types): every ledger entry stores the dead piece's printed card asset id. Stats are recomputed
    /// from the printed cards, so the state survives CloneExact / SaveSnapshot / Rewind without extra bookkeeping.
    /// The Permanent's own card is the class Starship token (SC_999t Battlecruiser for Paladin/Shaman/Warrior; the
    /// class variants GDB_100t4/t5/t6/t7/t8/t9 and neutral GDB_100t2 otherwise).
    /// </summary>
    public static class StarshipRules
    {
        /// <summary>Mana cost to launch a waiting Starship.</summary>
        public const int LaunchManaCost = 5;

        /// <summary>Printed Starship Piece keyword tag carried by pieces (facts tag 3568).</summary>
        public const int StarshipPieceTag = 3568;

        // Private rules-state tags. They ride in the entities' native tags; transport filters use IsInternalTag.
        internal const GameTag Launches = (GameTag)36000;      // Controller: number of Starships launched this game.
        internal const GameTag Permanent = (GameTag)36001;     // Entity: 1 while this minion is a waiting Permanent Starship.
        internal const GameTag PieceCount = (GameTag)36002;    // Entity: number of dead pieces recorded in the ledger.
        internal const GameTag LaunchForm = (GameTag)36003;    // Entity: 1 once the same entity has become the launched minion.
        internal const GameTag LaunchDiscount = (GameTag)36004; // Controller: mana discount pending on the next launch.
        internal const GameTag LaunchHistShips = (GameTag)36005; // Controller: number of launches recorded for SC_400.
        internal const GameTag LaunchHistCars = (GameTag)36006;  // Controller: number of ledger entries used so far.
        internal const int LaunchHistEndsBase = 36100;          // Controller: (base + k) = end cursor of launched ship k.
        internal const int LaunchHistPiecesBase = 36400;        // Controller: (base + i) = printed asset id of entry i.
        internal const int LaunchHistMaxShips = 200;
        internal const int LaunchHistMaxPieces = 600;
        internal const int PieceTagBase = 36010;               // Entity: (36010 + i) = printed asset id of ledger piece i.

        /// <summary>True for the private Starship ledger/state tags; these never belong on the wire or in presentation.</summary>
        public static bool IsInternalTag(GameTag tag) => (int)tag >= 36000 && (int)tag < 37000;

        private static readonly Dictionary<string, StarshipPieceEffect> PieceEffects =
            new Dictionary<string, StarshipPieceEffect>(StringComparer.Ordinal);

        /// <summary>Register (or replace) the scripted Starship contributions of one Starship Piece card.</summary>
        public static void RegisterPiece(string cardId, StarshipPieceEffect effect)
        {
            if (string.IsNullOrEmpty(cardId)) throw new ArgumentException(nameof(cardId));
            PieceEffects[cardId] = effect ?? new StarshipPieceEffect();
        }

        internal static StarshipPieceEffect EffectOf(Card card) =>
            card != null && PieceEffects.TryGetValue(card.Id, out var effect) ? effect : null;

        /// <summary>Printed Starship Piece keyword (tag 3568) on a minion card. Tokens of the Starship itself do not carry it.</summary>
        public static bool IsStarshipPiece(Card card) =>
            card != null && card.Type == CardType.MINION && card[(GameTag)StarshipPieceTag] == 1;

        /// <summary>True while this entity is the waiting (not yet launched) Permanent Starship.</summary>
        public static bool IsPermanent(Minion minion) => minion != null && minion[Permanent] != 0;

        /// <summary>
        /// Cards whose printed text explicitly names an enemy <b>Starship</b> may target the otherwise untouchable waiting
        /// Permanent: GDB_340 Star Vulpera "Destroy an enemy Starship or Starship Piece." No other card gains access.
        /// </summary>
        public static bool TargetsWaitingStarship(Card card) => card != null && card.Id == "GDB_340";

        /// <summary>Remove a waiting Permanent Starship through GDB_340 Star Vulpera's explicit "Destroy an enemy Starship".</summary>
        public static void DestroyWaitingStarship(Minion permanent)
        {
            if (permanent == null || !IsPermanent(permanent)) return;
            permanent.DestroyWaitingStarship();
        }

        /// <summary>True once the entity has been launched and is a regular board minion.</summary>
        public static bool IsLaunchedStarship(Minion minion) => minion != null && minion[LaunchForm] != 0;

        /// <summary>How many Starships this player has launched this game ("if you launched a Starship this game").</summary>
        public static int LaunchCount(Controller owner) => owner?[Launches] ?? 0;

        public static bool LaunchedThisGame(Controller owner) => LaunchCount(owner) > 0;

        /// <summary>The waiting Permanent Starship on this player's board, or null. Occupancy includes the permanent's slot.</summary>
        public static Minion WaitingStarship(Controller owner)
        {
            if (owner == null || owner.Game == null) return null;
            var slots = owner.BoardZone.Slots;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] is Minion m && IsPermanent(m) && m.Controller == owner) return m;
            return null;
        }

        /// <summary>"If you're building a Starship...": a waiting Permanent Starship is on the board.</summary>
        public static bool IsBuilding(Controller owner) => WaitingStarship(owner) != null;

        // ------------------------------------------------------------------ "next launch costs (2) less"

        /// <summary>Total unspent mana discount on this player's next Starship launch ("Next launch costs (2) less").</summary>
        public static int PendingLaunchDiscount(Controller owner) => Math.Max(0, owner?[LaunchDiscount] ?? 0);

        /// <summary>Current mana cost of launching: base 5 minus the pending discount, floored at 0.</summary>
        public static int LaunchCost(Controller owner) => Math.Max(0, LaunchManaCost - PendingLaunchDiscount(owner));

        /// <summary>
        /// Add a one-use discount to the controller's next Starship launch (SC_401 / SC_404 / SC_407 / SC_411).
        /// Multiple sources stack additively; the discount persists across turns until a launch consumes the whole
        /// pending amount, and never makes the launch cost less than (0).
        /// </summary>
        public static void ReduceNextLaunch(Controller owner, int amount)
        {
            if (owner == null || owner.Game == null || amount <= 0) return;
            owner[LaunchDiscount] = PendingLaunchDiscount(owner) + amount;
        }

        /// <summary>The class Starship token that a waiting Starship is built on. Cosmetic variants follow the wiki matrix.</summary>
        public static string TokenId(Controller owner) => TokenForClass(owner?.HeroClass ?? CardClass.INVALID);

        /// <summary>Class -> Starship token: Battlecruiser for Paladin/Shaman/Warrior, class variants for the six themed classes, neutral for Mage/Priest.</summary>
        public static string TokenForClass(CardClass heroClass) => heroClass switch
        {
            CardClass.PALADIN or CardClass.SHAMAN or CardClass.WARRIOR => WildCardIds.StarshipBattlecruiser,
            CardClass.DEATHKNIGHT => WildCardIds.StarshipDeathKnight,
            CardClass.DEMONHUNTER => WildCardIds.StarshipDemonHunter,
            CardClass.DRUID => WildCardIds.StarshipDruid,
            CardClass.HUNTER => WildCardIds.StarshipHunter,
            CardClass.ROGUE => WildCardIds.StarshipRogue,
            CardClass.WARLOCK => WildCardIds.StarshipWarlock,
            _ => WildCardIds.StarshipNeutral, // Mage and Priest use the neutral Starship.
        };

        /// <summary>The printed cards recorded in a Starship's ledger, in death order.</summary>
        public static Card[] Pieces(Minion starship)
        {
            if (starship == null) return Array.Empty<Card>();
            int count = starship[PieceCount];
            if (count <= 0) return Array.Empty<Card>();
            var cards = new Card[count];
            for (int i = 0; i < count; i++)
                cards[i] = Cards.FromAssetId(starship[(GameTag)(PieceTagBase + i)]);
            return cards;
        }

        /// <summary>Sum of the original printed Attack values of the ledger pieces.</summary>
        public static int CombinedAttack(Minion starship) => Pieces(starship).Sum(piece => piece?.ATK ?? 0);

        /// <summary>Sum of the original printed Health values of the ledger pieces.</summary>
        public static int CombinedHealth(Minion starship) => Pieces(starship).Sum(piece => piece?.Health ?? 0);

        // ------------------------------------------------------------------ death hook

        /// <summary>
        /// Called by <see cref="Game.GraveYard"/> for every board minion that actually died (after it has left its board
        /// slot and before its Deathrattle is queued). Only a friendly Starship Piece contributes; discard, burn, mill,
        /// bounce, transform and Silence do not change original stats/effects. The first piece (or the first after a
        /// launch) summons the waiting Permanent; later pieces are added to the same ledger.
        /// </summary>
        public static void OnMinionDied(Minion minion)
        {
            if (minion == null || minion.Game == null || minion.Controller == null) return;
            Card card = minion.Card;
            if (!IsStarshipPiece(card)) return;
            Controller owner = minion.Controller;
            if (owner.BoardZone == null) return;

            Minion waiting = WaitingStarship(owner);
            if (waiting == null)
            {
                // A dying board minion has just freed its own slot, so a Permanent always fits; stay defensive anyway.
                if (owner.BoardZone.IsFull) return;
                waiting = CreatePermanent(owner, minion);
                if (waiting == null) return;
            }
            AddPiece(waiting, card);
        }

        private static Minion CreatePermanent(Controller owner, Minion dyingPiece)
        {
            Game game = owner.Game;
            string tokenId = TokenId(owner);
            Card token = Cards.FromId(tokenId);
            if (token == null || token.Type != CardType.MINION)
                throw new InvalidOperationException("Missing Starship token definition: " + tokenId);

            var tags = new EntityData
            {
                [GameTag.ZONE] = (int)Zone.PLAY,
                [GameTag.UNTOUCHABLE] = 1,
                [Permanent] = 1,
                [PieceCount] = 0,
            };
            var permanent = (Minion)Entity.FromCard(owner, token, tags);
            // The permanent takes the slot the dying piece just freed (clamped for location boards).
            int position = Math.Min(Math.Max(0, dyingPiece.LastBoardPosition), owner.BoardZone.SlotCount);
            owner.BoardZone.Add(permanent, position);
            return permanent;
        }

        private static void AddPiece(Minion permanent, Card piece)
        {
            int count = permanent[PieceCount];
            int tag = PieceTagBase + count;
            if (tag >= 37000)
                throw new InvalidOperationException("Starship ledger is full.");
            permanent[(GameTag)tag] = piece.AssetId;
            permanent[PieceCount] = count + 1;
            // Original printed stats, not the stats the piece had when it died (buffs, damage and auras are ignored).
            permanent.AttackDamage = CombinedAttack(permanent);
            permanent.BaseHealth = CombinedHealth(permanent);
            permanent.Damage = 0;
        }

        // ------------------------------------------------------------------ launch action

        /// <summary>
        /// Legal launch: the owner's main action with no pending choice or suspended effect, the waiting Permanent still
        /// on that board, and enough mana for the current launch cost (5 minus pending "next launch costs (2) less"
        /// discounts, floored at 0). Launch cannot be paid with Health (Patch 31.4.0).
        /// </summary>
        public static bool CanLaunch(Controller owner, Minion permanent)
        {
            if (owner == null || permanent == null) return false;
            Game game = owner.Game;
            if (game == null || permanent.Game != game) return false;
            if (game.CurrentPlayer != owner || game.State != State.RUNNING || game.Step != Step.MAIN_ACTION) return false;
            if (game.Player1.Choice != null || game.Player2.Choice != null || game.Resolution.HasSuspendedEffect) return false;
            if (PlayLockRules.BlocksTurnActions(owner)) return false;
            if (!IsPermanent(permanent) || permanent.Controller != owner || permanent.Zone != owner.BoardZone) return false;
            if (!game.IdEntityDic.TryGetValue(permanent.Id, out var registered) || !ReferenceEquals(registered, permanent)) return false;
            if (permanent.IsDead || permanent.ToBeDestroyed) return false;
            return owner.RemainingMana >= LaunchCost(owner);
        }

        /// <summary>
        /// Pay the current launch cost and turn the waiting Permanent into the launched Starship minion. The same entity stays in its
        /// board slot (so a full board does not block a launch) and becomes an ordinary, targetable minion with the
        /// combined original stats, printed keywords and scripted effects. Summon triggers fire once for the launch;
        /// "when launched" effects then resolve in random order. Returns false without changing state when illegal.
        /// </summary>
        public static bool Launch(Controller owner, Minion permanent)
        {
            if (!CanLaunch(owner, permanent)) return false;
            Game game = owner.Game;
            int cost = LaunchCost(owner);
            game.Facts.AcceptPlayerAction(permanent);
            Generic.SpendMana(owner, permanent, cost);
            owner[LaunchDiscount] = 0; // the pending "next launch" discounts are consumed by this launch
            owner[Launches] = owner[Launches] + 1;
            owner.NumOptionsPlayedThisTurn++;

            bool block = game.History;
            if (block) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, permanent.Id, "", 0, 0));
            try
            {
                ConvertToLaunchedMinion(permanent);
                RecordLaunchHistory(owner, permanent);
                RunLaunchEffects(permanent);
                Generic.NotifyLaunchedSummon(game, permanent, owner);
            }
            finally
            {
                if (block) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }

            // Drain the launch's summon event and any deaths caused by "when launched" effects before the next decision.
            do { game.DeathProcessingAndAuraUpdate(); }
            while (game.SummonedMinions.Count != 0 || game.DeadMinions.Count != 0 || game.DeadBoardObjects.Count != 0);
            return true;
        }

        private static void ConvertToLaunchedMinion(Minion starship)
        {
            Game game = starship.Game;
            starship[Permanent] = 0;
            starship[LaunchForm] = 1;
            starship[GameTag.UNTOUCHABLE] = 0;
            starship.Damage = 0;
            ApplyCombinedKeywordsAndEffects(starship);
            ApplyInheritedEffects(game, starship);

            // The launched minion enters play now: it is summoning sick unless it has Charge or Rush. BoardZone.Add
            // already set EXHAUSTED while this entity was a 0-attack permanent, so re-run the entry readiness.
            starship.IsExhausted = false;
            starship.NumAttacksThisTurn = 0;
            starship.AttackableByRush = false;
            BoardZone.InitialiseMinion(starship);
        }

        private static void ApplyCombinedKeywordsAndEffects(Minion starship)
        {
            bool taunt = false, divineShield = false, rush = false, windfury = false, megaWindfury = false,
                charge = false, lifesteal = false, poisonous = false, stealth = false, reborn = false,
                spellburst = false, deathrattle = false, elusive = false;
            foreach (Card piece in Pieces(starship))
            {
                if (piece == null) continue;
                taunt |= piece[GameTag.TAUNT] != 0;
                divineShield |= piece[GameTag.DIVINE_SHIELD] != 0;
                rush |= piece[GameTag.RUSH] != 0;
                windfury |= piece[GameTag.WINDFURY] != 0;
                megaWindfury |= piece[GameTag.MEGA_WINDFURY] != 0;
                charge |= piece[GameTag.CHARGE] != 0;
                lifesteal |= piece[GameTag.LIFESTEAL] != 0;
                poisonous |= piece[GameTag.POISONOUS] != 0;
                stealth |= piece[GameTag.STEALTH] != 0;
                reborn |= piece[GameTag.REBORN] != 0;
                elusive |= piece.CantBeTargetedBySpells;
                // Spellburst and Deathrattle are driven by the scripted contributions (and on-launch Battlecries by the
                // launch pass); a printed effect without a registered script is not advertised as a working keyword.
                StarshipPieceEffect effect = EffectOf(piece);
                if (effect == null) continue;
                if (effect.OnSpellburst != null) spellburst = true;
                if (effect.OnDeathrattle != null) deathrattle = true;
            }

            if (taunt) starship.HasTaunt = true;
            if (divineShield) starship.HasDivineShield = true;
            if (rush) starship.IsRush = true;
            if (windfury) starship.HasWindfury = true;
            if (megaWindfury) starship[GameTag.MEGA_WINDFURY] = 1;
            if (charge) starship.HasCharge = true;
            if (lifesteal) starship.HasLifeSteal = true;
            if (poisonous) starship.Poisonous = true;
            if (stealth) starship.HasStealth = true;
            if (reborn) starship[GameTag.REBORN] = 1;
            // GDB_103 Sha'tari Cloakfield prints Elusive; the token Starship card itself is not Elusive, so the keyword
            // has to be realized on the launched entity (CantBeTargetedBySpells covers spells and hero powers).
            if (elusive) starship.CantBeTargetedBySpells = true;
            if (spellburst) starship[GameTag.SPELLBURST] = 1;
            if (deathrattle) starship.HasDeathrattle = true;
        }

        private static void ApplyInheritedEffects(Game game, Minion starship)
        {
            foreach (Card piece in Pieces(starship))
            {
                StarshipPieceEffect effect = EffectOf(piece);
                effect?.OnInherit?.Invoke(game, starship.Controller, starship, new TaskStack());
            }
        }

        // ------------------------------------------------------------------ launch history / SC_400 relaunch

        /// <summary>
        /// Record the printed ledger of the Starship that has just been launched, so Jim Raynor can relaunch every
        /// Starship its controller launched this game even after it died. Stored in private Controller tags (asset ids
        /// only, like the Permanent's own ledger), so CloneExact / SaveSnapshot / Rewind keep it. Beyond the tag budget
        /// (200 launches / 600 pieces) further launches are simply not recorded as relaunch candidates.
        /// </summary>
        private static void RecordLaunchHistory(Controller owner, Minion launched)
        {
            int ships = owner[LaunchHistShips];
            int cursor = owner[LaunchHistCars];
            int count = launched[PieceCount];
            if (ships >= LaunchHistMaxShips || count <= 0 || cursor + count > LaunchHistMaxPieces) return;
            for (int i = 0; i < count; i++)
                owner[(GameTag)(LaunchHistPiecesBase + cursor + i)] = launched[(GameTag)(PieceTagBase + i)];
            cursor += count;
            owner[LaunchHistCars] = cursor;
            owner[(GameTag)(LaunchHistEndsBase + ships)] = cursor;
            owner[LaunchHistShips] = ships + 1;
        }

        /// <summary>How many launches are recorded for SC_400 ("every Starship that you launched this game").</summary>
        public static int RecordedLaunches(Controller owner) => Math.Max(0, owner?[LaunchHistShips] ?? 0);

        /// <summary>
        /// SC_400 Jim Raynor: "Relaunch every Starship that you launched this game." Each recorded launch is rebuilt
        /// from its original pieces as a fresh launched Starship minion (combined printed stats, merged keywords,
        /// inherited persistent effects) and its "when launched" effects trigger again. Relaunching is not a new
        /// launch: it does not raise the launch count, is free and is not blocked by the "building" state. Stops when
        /// the board is full. Returns the number of Starships summoned by this relaunch.
        /// </summary>
        public static int RelaunchRecorded(Controller owner, IPlayable source = null)
        {
            if (owner == null || owner.Game == null) return 0;
            Game game = owner.Game;
            int ships = Math.Min(owner[LaunchHistShips], LaunchHistMaxShips);
            int start = 0, summoned = 0;
            string tokenId = TokenId(owner);
            Card token = Cards.FromId(tokenId);
            if (token == null || token.Type != CardType.MINION) return 0;
            for (int k = 0; k < ships; k++)
            {
                int end = owner[(GameTag)(LaunchHistEndsBase + k)];
                if (end <= start || end > LaunchHistMaxPieces) { start = Math.Max(start, end); continue; }
                if (owner.BoardZone.IsFull) break;
                int count = end - start;
                var tags = new EntityData
                {
                    [GameTag.ZONE] = (int)Zone.PLAY,
                    [Permanent] = 0,
                    [LaunchForm] = 1,
                    [PieceCount] = count,
                };
                for (int i = 0; i < count; i++)
                    tags[(GameTag)(PieceTagBase + i)] = owner[(GameTag)(LaunchHistPiecesBase + start + i)];
                var starship = (Minion)Entity.FromCard(owner, token, tags);
                starship.AttackDamage = CombinedAttack(starship);
                starship.BaseHealth = CombinedHealth(starship);
                starship.Damage = 0;
                ApplyCombinedKeywordsAndEffects(starship);
                Generic.SummonBlock.Invoke(game, starship, -1, source ?? starship);
                start = end;
                if (starship.Zone != owner.BoardZone) continue;
                ApplyInheritedEffects(game, starship);
                RunLaunchEffects(starship);
                Generic.NotifyLaunchedSummon(game, starship, owner);
                summoned++;
            }
            return summoned;
        }

        private static void RunLaunchEffects(Minion starship)
        {
            Game game = starship.Game;
            int[] order = Enumerable.Range(0, starship[PieceCount])
                .Where(i => EffectOf(Cards.FromAssetId(starship[(GameTag)(PieceTagBase + i)]))?.OnLaunch != null)
                .ToArray();
            if (order.Length == 0) return;
            if (order.Length > 1)
            {
                // Patch 32.2.0: Starship Piece "when launched" effects trigger in a random order.
                for (int i = order.Length - 1; i > 0; i--)
                {
                    int j = game.Random.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
                game.OnRandomHappened(true);
            }
            foreach (int i in order)
            {
                if (starship.Zone != starship.Controller.BoardZone || starship.IsDead || starship.ToBeDestroyed) break;
                Card piece = Cards.FromAssetId(starship[(GameTag)(PieceTagBase + i)]);
                StarshipPieceEffect effect = EffectOf(piece);
                effect?.OnLaunch?.Invoke(game, starship.Controller, starship, new TaskStack());
            }
        }

        // ------------------------------------------------------------------ inherited scripted effects

        /// <summary>
        /// Deathrattle task for a launched Starship whose pieces contributed Deathrattle text; null for every other
        /// entity. <see cref="Playable.ActivateTask"/> falls back to this when the card definition itself has no
        /// DeathrattleTask. Pieces resolve in death order, each reading the Starship's current Attack where its text says
        /// "this minion's Attack".
        /// </summary>
        public static ISimpleTask DeathrattleTask(IPlayable entity)
        {
            if (!(entity is Minion starship) || starship[LaunchForm] == 0 || starship.IsSilenced || !starship.HasDeathrattle)
                return null;
            foreach (Card piece in Pieces(starship))
            {
                if (EffectOf(piece)?.OnDeathrattle != null) return new CustomTask(RunDeathrattle);
            }
            return null;
        }

        private static void RunDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion starship) || starship[LaunchForm] == 0) return;
            foreach (Card piece in Pieces(starship))
            {
                StarshipPieceEffect effect = EffectOf(piece);
                if (effect?.OnDeathrattle == null) continue;
                effect.OnDeathrattle(game, controller ?? starship.Controller, starship, new TaskStack());
            }
        }

        /// <summary>Spellburst task (the shared Spellburst trigger spends the keyword and removes itself).</summary>
        public static void AfterSpell(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion starship) || starship.Zone != starship.Controller.BoardZone) return;
            foreach (Card piece in Pieces(starship))
            {
                StarshipPieceEffect effect = EffectOf(piece);
                if (effect?.OnSpellburst == null) continue;
                effect.OnSpellburst(game, controller ?? starship.Controller, starship, new TaskStack());
            }
        }

        /// <summary>"After this attacks" task inherited from pieces such as Felfused Battery.</summary>
        public static void AfterAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion starship) || starship.Zone != starship.Controller.BoardZone) return;
            foreach (Card piece in Pieces(starship))
            {
                StarshipPieceEffect effect = EffectOf(piece);
                if (effect?.OnAfterAttack == null) continue;
                effect.OnAfterAttack(game, controller ?? starship.Controller, starship, new TaskStack());
            }
        }

        /// <summary>Text for a Starship's "Made of {0} pieces" display; also useful to future Starship cards.</summary>
        public static int PieceCountOf(Minion starship) => starship?[PieceCount] ?? 0;
    }
}
