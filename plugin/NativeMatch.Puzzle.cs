#if ENGINE_SOURCE && SOLOSTONE_PUZZLES
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineGame = SabberStoneCore.Model.Game;

// In-game puzzles on the native match (plugin/Puzzles). The solver is always engine Player 1 (PuzzleSpec.ForLocalSolver);
// the opening is the exact PuzzleRun position and the native board is the ordinary NativeMatch projection, so the player
// clicks and drags cards as in any match. The hooks are called from NativeMatch.cs after each solver option, solver
// choice and automatic opponent action. Undo replays the kept prefix of solver actions on a fresh match (restart and
// replay, never a live engine rewind); a human Discover-style choice disables undo because it is not in the action key.
public sealed partial class NativeMatch
{
    private NativePuzzleSetup puzzleSetup;
    private PuzzleSession puzzleSession;
    private int puzzleReplayIndex;
    private bool puzzleReplayActive;

    internal NativePuzzleSetup Puzzle
    {
        get { return puzzleSetup; }
        set
        {
            puzzleSetup = value;
            puzzleSession = value == null ? null : value.NewSession();
            puzzleReplayIndex = 0;
            puzzleReplayActive = value != null && value.ReplayKeys.Count > 0;
        }
    }

    internal PuzzleSession PuzzleSession => puzzleSession;
    internal bool PuzzleRunning => puzzleSetup != null && puzzleSession != null;
    internal bool PuzzleStopped => puzzleSession != null && puzzleSession.Stopped;

    // Called from PrepareStart before any ordinary match setup: a puzzle never touches the NPC runner, cosmetics,
    // ladder pending records, deck proofs or premium tables.
    private void PreparePuzzleStart()
    {
        NativePuzzleSetup setup = puzzleSetup ?? throw new InvalidOperationException("The puzzle setup is missing.");
        var game = new EngineGame(setup.BuildConfig());
        game.StartGame();
        setup.Attach(game);
        Game = game;
        puzzleSession = setup.NewSession();
        puzzleReplayIndex = 0;
        puzzleReplayActive = setup.ReplayKeys.Count > 0;
        activeEncounter = null;
        hotSeat = false;
        localSeat = 1;
        cosmeticPet = null;
        OpponentPetCard = null;
        petLikes = null;
        npcPilot = null;
        npcProfile = null;
        npcTurn = -1;
        npcStopped = false;
        OpponentName = setup.OpponentName;
        OpponentPlateName = OpponentName;
        IdentifyStartingCoin();
        CaptureCosmeticPowerCards();
        EngineStartHero = game.Player1.Hero.Card.Id;
        EngineStartOpponentHero = game.Player2.Hero.Card.Id;
        string[] initialCards = game.Player1.DeckZone.Concat(game.Player1.HandZone)
            .Where(card => card.Card.Id != "GAME_005").Select(card => card.Card.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        EngineStartCards = string.Join(",", initialCards);
        EngineStartCount = initialCards.Length;
        statsStartingCards = game.Player1.DeckZone.Concat(game.Player1.HandZone).Where(card => card.Card.Id != "GAME_005")
            .ToDictionary(card => card.Id, card => card.Card.Id);
        opponentStartingIds = new HashSet<int>(game.Player2.DeckZone.Concat(game.Player2.HandZone).Where(card => card.Card.Id != "GAME_005").Select(card => card.Id));
        opponentDealtIds = new HashSet<int>(game.Player2.HandZone.Select(card => card.Id));
        opponentCoinId = 0;
        // Puzzle turns are untimed and the opponent is the deterministic puzzle pilot, never the NPC runner or its
        // opening-synchronisation probes (they wait for a native mulligan that a puzzle never shows).
        NativeNpcTurnSynchronized = null;
        NativeNpcIdle = null;
        NativeNpcBusyReason = null;
        NativePresentationInputReady = null;
        NativeHumanInputReady = null;
        NativeHumanTimerReady = null;
    }

    // Evaluates an opening that is already solved or failed (e.g. a mirrored position) before any human options are sent.
    private void PuzzleEnsureOpening()
    {
        if (puzzleSession == null || puzzleSession.OpeningEvaluated) return;
        puzzleSession.EvaluateOpening(Game);
    }

    // Called by DriveUntilHumanInput for a replayed solver action: resolve the recorded action from the current legal
    // options, process it, send its history and continue (the auto-opponent runs in the ordinary loop). Returns false
    // when the replayed prefix ended the puzzle, which can only be an illegal undo (the recorded path never stopped).
    private bool PuzzleReplaySolverAction()
    {
        PuzzleActionKey key = puzzleSetup.ReplayKeys[puzzleReplayIndex];
        PlayerTask task = HumanSeat.Options().FirstOrDefault(candidate => PuzzleActionKey.Of(candidate).Equals(key));
        if (task == null) throw new InvalidOperationException("puzzle_replay_desync");
        puzzleReplayIndex++;
        Process(task);
        SendHistory(Game.PowerHistory.Last);
        puzzleSession.AfterSolverAction(Game, key);
        return !puzzleSession.Stopped;
    }

    private void PuzzleAfterSolverOption(PlayerTask task)
    {
        if (puzzleSession == null) return;
        puzzleSession.AfterSolverAction(Game, PuzzleActionKey.Of(task));
    }

    private void PuzzleAfterSolverChoice()
    {
        if (puzzleSession == null) return;
        puzzleSession.AfterSolverChoice(Game);
    }

    private void PuzzleAfterOpponentAction()
    {
        if (puzzleSession == null) return;
        puzzleSession.AfterOpponentAction(Game);
    }

    // Native Concede (Game Menu) ends the engine game outside the puzzle's options; record the verdict without counting it.
    private void PuzzleOnConcede()
    {
        if (puzzleSession == null || puzzleSession.Stopped) return;
        puzzleSession.EvaluateNow(Game);
    }
}
#endif
