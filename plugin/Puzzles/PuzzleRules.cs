#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
// The client assembly exposes a top-level `Game` namespace; keep the engine's Game type unambiguous here.
using EngineGame = SabberStoneCore.Model.Game;
// The game assembly also defines global Card/Spell/Entity types; these aliases keep the engine's own types explicit.
using EngineCard = SabberStoneCore.Model.Card;
using EngineSpell = SabberStoneCore.Model.Entities.Spell;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;

// The rules half of the in-game puzzle mode. It opens the same position as server/src/SoloStone.Server.Rules/Community/
// PuzzleRun.cs (StartAtDecision, no mulligan, no Coin, no shuffle, exact decks/hands/boards/health/mana then controlled
// rolls) and evaluates the same five goals. The native match itself is the engine: the solver is always engine Player 1,
// so a puzzle written for seat 2 is reseated by PuzzleSpec.ForLocalSolver before it reaches this file.

internal delegate bool PuzzleCardKnown(string cardId);

internal sealed class PuzzleVerdict
{
    internal readonly string Status;
    internal readonly string Reason;
    internal PuzzleVerdict(string status, string reason) { Status = status; Reason = reason; }
    internal bool Stopped => Status != "playing";
}

// One legal action, stable across a restart of the same puzzle: the task's type, source, target, Choose One branch,
// board position and choice list. Undo replays the kept prefix of these on a fresh match.
internal sealed class PuzzleActionKey : IEquatable<PuzzleActionKey>
{
    internal readonly PlayerTaskType Type;
    internal readonly int Source, Target, ChooseOne, Position;
    internal readonly string Choices;

    private PuzzleActionKey(PlayerTask task)
    {
        Type = task.PlayerTaskType;
        Source = task.Source != null ? task.Source.Id : Type == PlayerTaskType.HERO_POWER ? task.Controller.Hero.HeroPower.Id
            : Type == PlayerTaskType.HERO_ATTACK ? task.Controller.Hero.Id : 0;
        Target = task.ActionTarget != null ? task.ActionTarget.Id : 0;
        ChooseOne = task.ChooseOne;
        Position = task is PlayCardTask play ? play.ZonePosition : -1;
        Choices = task is ChooseTask choose ? string.Join(",", choose.Choices.Select(id => id.ToString()).ToArray()) : "";
    }

    internal static PuzzleActionKey Of(PlayerTask task) => task == null ? null : new PuzzleActionKey(task);

    public bool Equals(PuzzleActionKey other) => other != null && Type == other.Type && Source == other.Source && Target == other.Target
        && ChooseOne == other.ChooseOne && Position == other.Position && Choices == other.Choices;
    public override bool Equals(object obj) => Equals(obj as PuzzleActionKey);
    public override int GetHashCode() { unchecked { int h = (int)Type; h = h * 31 + Source; h = h * 31 + Target; h = h * 31 + ChooseOne; h = h * 31 + Position; h = h * 31 + (Choices != null ? Choices.GetHashCode() : 0); return h; } }
    public override string ToString() => Type + ":" + Source + ":" + Target + ":" + ChooseOne + ":" + Position + ":" + Choices;
}

internal static class PuzzleRules
{
    internal const int MaxAutomaticActions = 192;

    // ---- admission ------------------------------------------------------------------------------------------------

    private static bool IsCardId(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
        foreach (char c in id) if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_')) return false;
        return true;
    }

    private static EngineCard RequireHero(string id)
    {
        if (!IsCardId(id) || !Cards.TryFromId(id, out EngineCard card) || card.Type != CardType.HERO)
            throw new PuzzleException("invalid_hero");
        // Base heroes only, as the server's RulesetCatalog.Hero: a cosmetic portrait is not a puzzle seat.
        EngineCard baseHero = Cards.HeroCard(card.Class);
        if (baseHero == null || baseHero.Id != card.Id) throw new PuzzleException("invalid_hero");
        return card;
    }

    // Mirrors PuzzleRun.Definition and RulesetCatalog.Admitted for Wild: implemented, collectible, in the admitted Wild
    // constructed catalog, never a hero (skin) or a Vanilla reprint.
    private static EngineCard RequireCard(string id, CardType? type)
    {
        string shown = IsCardId(id) ? id : "unknown";
        if (!IsCardId(id) || !Cards.TryFromId(id, out EngineCard card)) throw new PuzzleException("unsupported_card:" + shown);
        if (!card.Implemented || !card.Collectible || (type.HasValue && card.Type != type.Value) || !IsWildAllowed(card))
            throw new PuzzleException("unsupported_card:" + shown);
        return card;
    }

    private static bool IsWildAllowed(EngineCard card)
    {
        if (card.Id.StartsWith("HERO_", StringComparison.Ordinal) || card.Set == CardSet.HERO_SKINS
            || card.Id.StartsWith("VAN_", StringComparison.Ordinal)) return false;
        if (card[(GameTag)2931] > 0 && !DeckbuildingRules.HasSideboard(card.Id)) return false;
        return WildCatalog.IsConstructed(card.Id);
    }

    internal static void ValidateCards(PuzzleSpec spec)
    {
        PuzzleDocument.ValidateShape(spec);
        RequireHero(spec.One.Hero);
        RequireHero(spec.Two.Hero);
        foreach (PuzzleSide side in new[] { spec.One, spec.Two }) {
            foreach (string id in side.Hand) RequireCard(id, null);
            foreach (string id in side.Deck) RequireCard(id, null);
            foreach (PuzzleUnit unit in side.Board) RequireCard(unit.Card, CardType.MINION);
            foreach (string id in side.Secrets) {
                EngineCard card = RequireCard(id, CardType.SPELL);
                if (!card.IsSecret) throw new PuzzleException("not_secret");
            }
            if (side.Quest != null) {
                EngineCard card = RequireCard(side.Quest.Card, CardType.SPELL);
                if (!card.IsQuest || side.Quest.Progress < 0 || side.Quest.Progress > 999) throw new PuzzleException("not_quest");
            }
            if (side.Weapon != null) RequireCard(side.Weapon, CardType.WEAPON);
        }
    }

    // Every card the native client must know, including the base hero powers, in a stable order.
    internal static IEnumerable<string> ClientCardIds(PuzzleSpec spec)
    {
        var ids = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string id) { if (id != null && seen.Add(id)) ids.Add(id); }
        foreach (PuzzleSide side in new[] { spec.One, spec.Two }) {
            Add(side.Hero);
            // The hero power is resolved by the engine from the hero's HERO_POWER asset (CS2_034, CS1h_001, ...), not
            // from a "<hero>bp" naming convention. The client needs that card definition too.
            try {
                if (Cards.TryFromId(side.Hero, out EngineCard hero)) {
                    EngineCard power = Cards.FromAssetId(hero[GameTag.HERO_POWER]);
                    if (power != null) Add(power.Id);
                }
            }
            catch (Exception) { /* missing power is reported by ValidateCards / the missing-card check on the hero itself */ }
            foreach (string id in side.Hand) Add(id);
            foreach (string id in side.Deck) Add(id);
            foreach (PuzzleUnit unit in side.Board) Add(unit.Card);
            foreach (string id in side.Secrets) Add(id);
            if (side.Quest != null) Add(side.Quest.Card);
            Add(side.Weapon);
        }
        return ids;
    }

    internal static string MissingClientCard(PuzzleSpec spec, PuzzleCardKnown known)
    {
        if (known == null) return null;
        foreach (string id in ClientCardIds(spec)) {
            bool ok;
            try { ok = known(id); } catch (Exception) { ok = false; }
            if (!ok) return id;
        }
        return null;
    }

    // ---- opening --------------------------------------------------------------------------------------------------

    internal static GameConfig BuildConfig(PuzzleSpec spec)
    {
        PuzzleSide a = spec.One, b = spec.Two;
        EngineCard first = Cards.FromId(a.Hero);
        EngineCard second = Cards.FromId(b.Hero);
        return new GameConfig {
            ConstructedBuild = SabberStoneCore.CardSets.Client.ConstructedPrintings.Build,
            Player1Name = "Puzzle", Player2Name = "Opponent",
            Player1HeroClass = first.Class, Player2HeroClass = second.Class,
            Player1HeroCard = first, Player2HeroCard = second,
            Player1Deck = a.Deck.Select(Cards.FromId).ToList(), Player2Deck = b.Deck.Select(Cards.FromId).ToList(),
            Player1StartingBoard = a.Board.Select(unit => unit.Card).ToArray(), Player2StartingBoard = b.Board.Select(unit => unit.Card).ToArray(),
            Player1StartingHand = a.Hand, Player2StartingHand = b.Hand,
            Player1StartingWeapon = a.Weapon, Player2StartingWeapon = b.Weapon,
            Player1StartingHealth = a.MaxHealth, Player2StartingHealth = b.MaxHealth,
            Player1SkipOpeningDraws = true, Player2SkipOpeningDraws = true, SkipCoin = true, StartAtDecision = true,
            SkipMulligan = true, Shuffle = false, ForceFirstPlayer = true, StartPlayer = spec.First, RandomSeed = spec.Seed,
            PoolFormat = GenerationFormat.Wild, FormatType = FormatType.FT_WILD, History = true, EnableCorpses = true, Logging = false,
        };
    }

    private static void Require(bool ok, string problem)
    {
        if (!ok) throw new PuzzleException(problem);
    }

    private static void SetupSide(Controller player, PuzzleSide s)
    {
        player.Hero.BaseHealth = s.MaxHealth;
        player.Hero.Damage = s.MaxHealth - s.Health;
        player.Hero.Armor = s.Armor;
        player.Hero.IsFrozen = s.Frozen;
        player.BaseMana = s.MaxMana ?? s.Mana;
        player.UsedMana = player.BaseMana - s.Mana;
        player.TemporaryMana = 0;
        Require(player.RemainingMana == s.Mana && player.Hero.Health == s.Health
            && player.HandZone.Select(p => p.Card.Id).SequenceEqual(s.Hand)
            && player.DeckZone.Reverse().Select(p => p.Card.Id).SequenceEqual(s.Deck)
            && player.BoardZone.Select(p => p.Card.Id).SequenceEqual(s.Board.Select(b => b.Card))
            && player.Hero.Weapon?.Card.Id == s.Weapon, "opening_changed_by_card");
        for (int i = 0; i < s.Board.Length; i++) {
            PuzzleUnit state = s.Board[i];
            Minion minion = player.BoardZone.ElementAt(i);
            Require(state.Damage < minion.Health, "invalid_unit_health");
            minion.Damage = state.Damage;
            minion.IsExhausted = !state.Ready;
            minion.IsFrozen = state.Frozen;
            if (state.Taunt.HasValue) minion.HasTaunt = state.Taunt.Value;
            if (state.Shield.HasValue) minion.HasDivineShield = state.Shield.Value;
        }
        foreach (string id in s.Secrets) {
            var secret = (EngineSpell)EngineEntity.FromCard(player, Cards.FromId(id));
            Require(secret.Power?.Trigger != null, "unsupported_secret");
            player.SecretZone.Add(secret);
            secret.Power.Trigger.Activate(secret);
        }
        if (s.Quest != null) {
            var quest = (EngineSpell)EngineEntity.FromCard(player, Cards.FromId(s.Quest.Card));
            player.SecretZone.Add(quest);
            Require(quest.QuestTotalProgress > s.Quest.Progress, "invalid_quest_progress");
            quest.QuestProgress = s.Quest.Progress;
            if (quest.Power?.Trigger != null) quest.Power.Trigger.Activate(quest);
            else Require(player.SecretZone.ModernQuests.Contains(quest), "unsupported_quest");
        }
    }

    // Applies the puzzle's exact resources and unit states after StartGame, as PuzzleRun does. The engine records the
    // tag changes (and the secrets' / quest's entity snapshots) in PowerHistory.Last, which the native opening sends.
    internal static void ApplyOpening(EngineGame game, PuzzleSpec spec)
    {
        Require(game != null && game.State != State.COMPLETE && game.Turn == 1, "unsupported_opening");
        SetupSide(game.Player1, spec.One);
        SetupSide(game.Player2, spec.Two);
        game.SetPuzzleRolls(spec.Rolls.Select(roll => roll.Bound).ToArray(), spec.Rolls.Select(roll => roll.Index).ToArray());
    }

    // ---- goals ----------------------------------------------------------------------------------------------------

    private static bool Mirror(Controller a, Controller b)
    {
        Minion[] left = a.BoardZone.ToArray();
        Minion[] right = b.BoardZone.ToArray();
        if (left.Length == 0 || left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++) {
            Minion one = left[i], two = right[i];
            if (one.Card.Id != two.Card.Id || one.Health != two.Health || one.AttackDamage != two.AttackDamage
                || one.HasDivineShield != two.HasDivineShield || one.HasTaunt != two.HasTaunt || one.IsFrozen != two.IsFrozen)
                return false;
        }
        return true;
    }

    // Same order as PuzzleRun.Settle: a solved state wins over a simultaneous limit; a finished game is failed before
    // an expired turn or the action cap. Player 1 is the solver.
    internal static PuzzleVerdict Evaluate(EngineGame game, PuzzleSpec spec, int steps)
    {
        Controller me = game.Player1, other = game.Player2;
        PuzzleGoal goal = spec.Goal;
        Func<Controller, int> hp = player => player.Hero.Health + (goal.IncludeArmor ? player.Hero.Armor : 0);
        bool finished = game.State == State.COMPLETE;
        bool expired = game.Turn > goal.Turns;
        bool alive = me.Hero.Health > 0 && (!finished || me.PlayState == PlayState.WON);
        bool solved = false;
        if (alive) {
            switch (goal.Type) {
                case "lethal": solved = finished && me.PlayState == PlayState.WON; break;
                case "clear": solved = me.BoardZone.Slots.Count() == 0 && other.BoardZone.Slots.Count() == 0; break;
                case "mirror": solved = Mirror(me, other); break;
                case "survive": solved = (expired || finished) && hp(me) >= goal.MinHealth; break;
                case "position":
                    solved = hp(me) >= goal.MinHealth
                        && (!goal.EnemyHealthAtMost.HasValue || hp(other) <= goal.EnemyHealthAtMost.Value)
                        && (!goal.FriendlyMinions.HasValue || me.BoardZone.Count == goal.FriendlyMinions.Value)
                        && (!goal.EnemyMinions.HasValue || other.BoardZone.Count == goal.EnemyMinions.Value)
                        && (!goal.HandCount.HasValue || me.HandZone.Count == goal.HandCount.Value);
                    break;
            }
        }
        if (solved) return new PuzzleVerdict("solved", goal.Type);
        if (finished) return new PuzzleVerdict("failed", "game_over");
        if (expired) return new PuzzleVerdict("failed", "turn_limit");
        if (steps >= spec.Limit) return new PuzzleVerdict("failed", "step_limit");
        return new PuzzleVerdict("playing", "");
    }

    // ---- opponent -------------------------------------------------------------------------------------------------

    private static int OpponentRank(PlayerTaskType type)
    {
        switch (type) {
            case PlayerTaskType.CHOOSE: return 0;
            case PlayerTaskType.MINION_ATTACK:
            case PlayerTaskType.HERO_ATTACK: return 1;
            case PlayerTaskType.PLAY_CARD: return 2;
            case PlayerTaskType.HERO_POWER: return 3;
            case PlayerTaskType.END_TURN: return 9;
            default: return 5;
        }
    }

    // The puzzle opponent follows the same deterministic ordering as shared/MatchPractice/PracticePilot.cs: choose
    // first, then attacks (enemy hero first), plays, hero power, other actions, end turn last. Options() order breaks
    // ties. It only receives the opponent's own legal tasks.
    internal static PlayerTask ChooseOpponentTask(EngineGame game)
    {
        if (game == null || game.Player2 == null) return null;
        List<PlayerTask> tasks = game.Player2.Options();
        if (tasks == null || tasks.Count == 0) return null;
        int enemyHero = game.Player1.Hero.Id, ownHero = game.Player2.Hero.Id;
        return tasks.Where(task => task.PlayerTaskType != PlayerTaskType.CONCEDE)
            .OrderBy(task => OpponentRank(task.PlayerTaskType))
            .ThenBy(task => task.ActionTarget == null ? 1 : task.ActionTarget.Id == enemyHero ? 0 : task.ActionTarget.Id == ownHero ? 2 : 1)
            .FirstOrDefault();
    }

    internal static string DescribeOpponentTask(PlayerTask task) => task == null ? "none" : PuzzleActionKey.Of(task).ToString();
}

// The live verdict and action record of one puzzle match. NativeMatch feeds it after each solver option, solver choice
// and automatic opponent action; the tests feed it the same way with engine tasks directly.
internal sealed class PuzzleSession
{
    internal readonly PuzzleSpec Spec;
    internal string Status = "playing";
    internal string Reason = "";
    internal int Steps;
    internal int AutomaticActions;
    internal readonly List<PuzzleActionKey> HumanActions = new List<PuzzleActionKey>();
    internal bool ChoiceSeen;
    internal bool OpeningEvaluated;

    internal PuzzleSession(PuzzleSpec spec) { Spec = spec; }

    internal bool Stopped => Status != "playing";
    internal bool CanUndo => Steps > 0 && !ChoiceSeen && HumanActions.Count == Steps;

    internal List<PuzzleActionKey> UndoPrefix()
    {
        var prefix = new List<PuzzleActionKey>();
        if (!CanUndo) return prefix;
        for (int i = 0; i < Steps - 1; i++) prefix.Add(HumanActions[i]);
        return prefix;
    }

    private PuzzleVerdict Current => new PuzzleVerdict(Status, Reason);
    private PuzzleVerdict Apply(PuzzleVerdict verdict) { Status = verdict.Status; Reason = verdict.Reason; return verdict; }
    private PuzzleVerdict Compute(EngineGame game) => Apply(PuzzleRules.Evaluate(game, Spec, Steps));

    internal PuzzleVerdict EvaluateOpening(EngineGame game)
    {
        OpeningEvaluated = true;
        AutomaticActions = 0;
        return Compute(game);
    }

    // Re-evaluates without counting an action (the native Concede menu ends the game outside the puzzle's options).
    internal PuzzleVerdict EvaluateNow(EngineGame game) => Stopped ? Current : Compute(game);

    internal PuzzleVerdict AfterSolverAction(EngineGame game, PuzzleActionKey key)
    {
        if (Stopped) return Current;
        if (key != null) HumanActions.Add(key);
        Steps++;
        AutomaticActions = 0;
        return Compute(game);
    }

    internal PuzzleVerdict AfterSolverChoice(EngineGame game)
    {
        if (Stopped) return Current;
        ChoiceSeen = true;
        Steps++;
        AutomaticActions = 0;
        return Compute(game);
    }

    internal PuzzleVerdict AfterOpponentAction(EngineGame game)
    {
        if (Stopped) return Current;
        AutomaticActions++;
        if (AutomaticActions > PuzzleRules.MaxAutomaticActions) {
            Status = "failed";
            Reason = "opponent_limit";
            return Current;
        }
        return Compute(game);
    }
}

// Everything the native match needs before Start: the validated, solver-on-Player-1 opening and the optional undo
// prefix to replay. No Unity or client types, so the tests construct and drive it directly.
internal sealed class NativePuzzleSetup
{
    internal readonly string EntryId;
    internal readonly PuzzleSpec Spec;
    internal readonly PuzzleSpec Opening;
    internal readonly List<PuzzleActionKey> ReplayKeys;

    internal NativePuzzleSetup(string entryId, PuzzleSpec spec, IEnumerable<PuzzleActionKey> replayKeys = null)
    {
        if (spec == null) throw new PuzzleException("puzzle_required");
        PuzzleDocument.ValidateShape(spec);
        EntryId = entryId ?? "";
        Spec = spec;
        Opening = spec.ForLocalSolver();
        ReplayKeys = replayKeys == null ? new List<PuzzleActionKey>() : new List<PuzzleActionKey>(replayKeys);
    }

    internal int Seed => Opening.Seed;
    internal string Title => Spec.Title;
    internal string OpponentName => "Puzzle";

    internal PuzzleSession NewSession() => new PuzzleSession(Opening);

    // Admission and a dry-run of the opening on a throwaway engine game. A puzzle whose opening cannot be built exactly
    // is refused before anything is staged in the client.
    internal void Validate()
    {
        try {
            PuzzleRules.ValidateCards(Opening);
        EngineGame game = new EngineGame(BuildConfig());
            game.StartGame();
            PuzzleRules.ApplyOpening(game, Opening);
            if (game.State == State.COMPLETE || game.Turn != 1) throw new PuzzleException("unsupported_opening");
        }
        catch (PuzzleException) { throw; }
        catch (Exception error) when (!(error is OutOfMemoryException)) {
            throw new PuzzleException("unsupported_opening", error.GetType().Name + ": " + error.Message);
        }
    }

    internal string MissingClientCard(PuzzleCardKnown known) => PuzzleRules.MissingClientCard(Opening, known);

    internal GameConfig BuildConfig() => PuzzleRules.BuildConfig(Opening);

    internal void Attach(EngineGame game) => PuzzleRules.ApplyOpening(game, Opening);
}
#endif
