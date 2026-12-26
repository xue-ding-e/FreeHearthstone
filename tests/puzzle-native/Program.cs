using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// No-client checks for the in-game puzzle mode: the bundled documents load from the same embedded resources the plugin
// ships, the opening is built on the real engine exactly as the server's PuzzleRun builds it, all eight examples solve
// through the same goal evaluator and deterministic opponent the native match uses, and undo prefixes replay to the
// same position. Live client drag verification is a separate manual layer (docs/free/PUZZLES.md).

int checks = 0;
if (args is ["--workshop-documents", var documents])
{
    int openings = 0;
    foreach (var document in Directory.EnumerateFiles(documents, "*.json").OrderBy(f => f, StringComparer.Ordinal))
    {
        var bytes = File.ReadAllBytes(document);
        PuzzleCatalog.Offer(bytes);
        var entry = PuzzleCatalog.All[0];
        var setup = new NativePuzzleSetup(entry.Id, entry.Spec);
        var game = new Game(setup.BuildConfig());
        game.StartGame();
        setup.Attach(game);
        var state = setup.NewSession().EvaluateOpening(game);
        Check(state.Status == "playing", "transferred opening " + openings + " must be playable");
        openings++;
    }
    Console.WriteLine("PASS workshop native openings " + openings);
    return;
}
void Check(bool ok, string label) { checks++; if (!ok) throw new Exception("FAILED: " + label); }
{
    var scroll = new PanelScroll();
    scroll.Reset(0);
    scroll.Layout(1000, 100, 18, 25);
    scroll.Wheel(120);
    scroll.Layout(1000, 100, 18, 25);
    Check(scroll.Position == 120 && scroll.Thumb == 18 && scroll.Overflow, "wheel can browse beyond the selected row after repaint");
    scroll.Reveal(25);
    scroll.Layout(1000, 100, 18, 25);
    Check(scroll.Position == 550, "keyboard reveal scrolls just far enough");
    scroll.Press(scroll.Offset + 5);
    Check(Math.Abs(scroll.Position - 550) < .001f, "thumb grab keeps the pointer offset");
    scroll.Drag(500);
    Check(scroll.Position == 900 && scroll.Offset == 82, "long puzzle scroll reaches the last line");
    scroll.Release();
    scroll.Drag(0);
    Check(!scroll.Dragging && scroll.Position == 900, "release outside the rail ends the drag");
    scroll.Press(0);
    Check(scroll.Position == 0, "track click can return to the top");
    scroll.Layout(52, 100, 18);
    Check(!scroll.Dragging && !scroll.Overflow && scroll.Position == 0, "small puzzle after a long one");
    scroll.Reveal(5, atTop: true);
    scroll.Layout(260, 100, 20, 20);
    Check(scroll.Position == 100, "the next lobby page advances five complete rows");
    scroll.Reveal(10, atTop: true);
    scroll.Layout(260, 100, 20, 20);
    Check(scroll.Position == 160, "the incomplete last page still shows five reachable rows");
}
void Throws(Action action, string label)
{
    try { action(); }
    catch (PuzzleException) { checks++; return; }
    throw new Exception("FAILED (expected PuzzleException): " + label);
}
string Fingerprint(Game game)
{
    var text = new StringBuilder();
    void Side(Controller player)
    {
        text.Append(player.Hero.Card.Id).Append('|').Append(player.Hero.Health).Append('|').Append(player.Hero.Armor).Append('|')
            .Append(player.Hero.IsFrozen ? 1 : 0).Append('|').Append(player.RemainingMana).Append('|').Append(player.BaseMana).Append('|')
            .Append(player.Hero.IsExhausted ? 1 : 0).Append('|');
        foreach (Minion minion in player.BoardZone)
            text.Append(minion.Card.Id).Append(',').Append(minion.Health).Append(',').Append(minion.AttackDamage).Append(',')
                .Append(minion.IsExhausted ? 1 : 0).Append(',').Append(minion.HasTaunt ? 1 : 0).Append(',')
                .Append(minion.HasDivineShield ? 1 : 0).Append(',').Append(minion.IsFrozen ? 1 : 0).Append(';');
        text.Append('|');
        foreach (IPlayable card in player.HandZone) text.Append(card.Card.Id).Append(',');
        text.Append('|');
        foreach (IPlayable card in player.DeckZone.Reverse()) text.Append(card.Card.Id).Append(',');
        text.Append('|');
        foreach (IPlayable card in player.SecretZone) text.Append(card.Card.Id).Append(',');
        text.Append('|');
        foreach (IPlayable card in player.GraveyardZone) text.Append(card.Card.Id).Append(',');
    }
    Side(game.Player1); text.Append(" ## "); Side(game.Player2);
    text.Append(" turn=").Append(game.Turn).Append(" current=").Append(game.CurrentPlayer.PlayerId)
        .Append(" state=").Append(game.State).Append(" rolls=").Append(game.PuzzleRollsUsed);
    return text.ToString();
}

PuzzleSpec Example(string id)
{
    using Stream stream = typeof(PuzzleCatalog).Assembly.GetManifestResourceStream("SoloStone.Puzzles." + id + ".json");
    if (stream == null) throw new Exception("missing embedded example " + id);
    return PuzzleDocument.Read(stream);
}

var autoTrace = new List<string>();
void RunOpponent(Game game, PuzzleSession session)
{
    int guard = 0;
    while (!session.Stopped && (game.CurrentPlayer == game.Player2 || game.Player2.Choice != null))
    {
        PlayerTask task = PuzzleRules.ChooseOpponentTask(game);
        if (autoTrace.Count == 0 || session.AutomaticActions == 0) autoTrace.Clear();
        autoTrace.Add(task == null ? "none" : task.PlayerTaskType + ":" + (task.Source?.Card.Id ?? "?") + "->" + (task.ActionTarget?.Card.Id ?? "-"));
        Check(task != null, "opponent has a legal task");
        Check(game.Process(task), "engine accepted opponent " + PuzzleRules.DescribeOpponentTask(task));
        session.AfterOpponentAction(game);
        if (++guard > 300) throw new Exception("opponent guard");
    }
}

PlayerTask PlayCard(Game game, string cardId, int targetId = 0)
{
    PlayerTask[] matches = game.Player1.Options().Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
        && task.Source != null && task.Source.Card.Id == cardId
        && (task.ActionTarget != null ? task.ActionTarget.Id : 0) == targetId).ToArray();
    Check(matches.Length > 0, "legal play of " + cardId + " target=" + targetId);
    return matches[0];
}
PlayerTask EndTurn(Game game) => game.Player1.Options().Single(task => task.PlayerTaskType == PlayerTaskType.END_TURN);
PlayerTask HeroPower(Game game, int targetId) => game.Player1.Options().First(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER
    && (task.ActionTarget != null ? task.ActionTarget.Id : 0) == targetId);

(Game game, PuzzleSession session) Replay(NativePuzzleSetup setup, IReadOnlyList<PuzzleActionKey> prefix)
{
    var game = new Game(setup.BuildConfig());
    game.StartGame();
    setup.Attach(game);
    var session = setup.NewSession();
    session.EvaluateOpening(game);
    RunOpponent(game, session);
    foreach (PuzzleActionKey key in prefix)
    {
        PlayerTask task = game.Player1.Options().FirstOrDefault(candidate => PuzzleActionKey.Of(candidate).Equals(key));
        Check(task != null, "replay finds " + key);
        Check(game.Process(task), "replay accepts " + key);
        session.AfterSolverAction(game, key);
        RunOpponent(game, session);
    }
    return (game, session);
}

void VerifyOpening(string id, PuzzleSpec expected, Game game)
{
    Check(game.Player1.Hero.Card.Id == expected.One.Hero, id + " Player1 hero");
    Check(game.Player2.Hero.Card.Id == expected.Two.Hero, id + " Player2 hero");
    Check(game.Player1.Hero.Health == expected.One.Health && game.Player1.Hero.Armor == expected.One.Armor, id + " Player1 health/armor");
    Check(game.Player2.Hero.Health == expected.Two.Health && game.Player2.Hero.Armor == expected.Two.Armor, id + " Player2 health/armor");
    Check(game.Player1.RemainingMana == expected.One.Mana && game.Player2.RemainingMana == expected.Two.Mana, id + " exact mana " + game.Player1.RemainingMana + "/" + game.Player2.RemainingMana);
    Check(game.Player1.HandZone.Select(card => card.Card.Id).SequenceEqual(expected.One.Hand), id + " Player1 hand " + string.Join(",", game.Player1.HandZone.Select(card => card.Card.Id)));
    Check(game.Player2.HandZone.Select(card => card.Card.Id).SequenceEqual(expected.Two.Hand), id + " Player2 hand");
    Check(game.Player1.DeckZone.Reverse().Select(card => card.Card.Id).SequenceEqual(expected.One.Deck), id + " Player1 deck order");
    Check(game.Player2.DeckZone.Reverse().Select(card => card.Card.Id).SequenceEqual(expected.Two.Deck), id + " Player2 deck order");
    Check(game.Player1.BoardZone.Select(m => m.Card.Id).SequenceEqual(expected.One.Board.Select(u => u.Card)), id + " Player1 board");
    Check(game.Player2.BoardZone.Select(m => m.Card.Id).SequenceEqual(expected.Two.Board.Select(u => u.Card)), id + " Player2 board");
    Check(game.Player1.SecretZone.Count == expected.One.Secrets.Length + (expected.One.Quest == null ? 0 : 1), id + " Player1 secrets");
    Check(game.Player2.SecretZone.Count == expected.Two.Secrets.Length + (expected.Two.Quest == null ? 0 : 1), id + " Player2 secrets");
    Check((game.Player1.Hero.Weapon?.Card.Id) == expected.One.Weapon && (game.Player2.Hero.Weapon?.Card.Id) == expected.Two.Weapon, id + " weapons");
}

var solvedIds = new List<string>();
void SolveExample(string id, int expectedSteps, Action<Game, PuzzleSession, Action<PlayerTask>> verify)
{
    PuzzleSpec spec = Example(id);
    var setup = new NativePuzzleSetup(id, spec);
    setup.Validate();
    Check(setup.MissingClientCard(_ => true) == null, id + " has every client card");
    Check(setup.Opening.Solver == 1, id + " opening puts the solver on Player 1");
    var game = new Game(setup.BuildConfig());
    game.StartGame();
    setup.Attach(game);
    var session = setup.NewSession();
    PuzzleVerdict opening = session.EvaluateOpening(game);
    Check(opening.Status == "playing", id + " opening is playing, got " + opening.Status + "/" + opening.Reason);
    Check(game.Turn == 1 && game.CurrentPlayer.PlayerId == 1, id + " human starts on turn 1");
    Check(game.State == State.RUNNING && game.Step == Step.MAIN_ACTION, id + " engine parked at the first decision");
    VerifyOpening(id, setup.Opening, game);
    string[] beforeLast = { Fingerprint(game) };
    void Act(PlayerTask task)
    {
        beforeLast[0] = Fingerprint(game);
        Check(game.Process(task), "engine accepted " + task.PlayerTaskType + " in " + id);
        session.AfterSolverAction(game, PuzzleActionKey.Of(task));
        RunOpponent(game, session);
    }
    verify(game, session, Act);
    Check(session.Status == "solved", id + " solved, got " + session.Status + "/" + session.Reason);
    Check(session.Reason == setup.Opening.Goal.Type, id + " solved for its goal");
    Check(session.Steps == expectedSteps, id + " counted " + expectedSteps + " human steps, got " + session.Steps);
    Check(session.HumanActions.Count == session.Steps, id + " recorded every human action");
    Check(session.CanUndo, id + " undo is available");
    List<PuzzleActionKey> prefix = session.UndoPrefix();
    Check(prefix.Count == expectedSteps - 1, id + " undo prefix length");
    var replayed = Replay(setup, prefix);
    Check(!replayed.session.Stopped && replayed.session.Steps == prefix.Count, id + " undo prefix is still playing at step " + prefix.Count);
    Check(Fingerprint(replayed.game) == beforeLast[0], id + " undo prefix reproduces the exact position before the final step");
    solvedIds.Add(id);
}

// ---- 1. catalog and parser ---------------------------------------------------------------------------------------
PuzzleCatalog.Refresh(null);
Check(PuzzleCatalog.All.Count == 14, "fourteen bundled puzzles, got " + PuzzleCatalog.All.Count + " errors=" + string.Join(" | ", PuzzleCatalog.Errors));
Check(PuzzleCatalog.Errors.Count == 0, "bundled puzzles parse without errors: " + string.Join(" | ", PuzzleCatalog.Errors));
string[] titles = { "日出之前", "最后的余烬", "一样的足迹", "灯火未熄", "书架上的顺序", "星火落点", "先试探，再行动", "换座开局", "守到天亮", "最后一道防线", "再守一轮", "一线生机", "两阵回声", "左侧的空位" };
for (int i = 0; i < titles.Length; i++)
    Check(PuzzleCatalog.All[i].Id.StartsWith((i + 1).ToString("00") + "-", StringComparison.Ordinal) && PuzzleCatalog.All[i].Title == titles[i],
        "bundled title " + titles[i] + " got " + PuzzleCatalog.All[i].Id + "/" + PuzzleCatalog.All[i].Title);
Check(PuzzleCatalog.Next("14-sign").Id == "01-sunrise", "next wraps to first");
Check(PuzzleCatalog.Next("missing").Id == "01-sunrise", "next from unknown starts at first");

// Local design files: a valid JSON joins the library, an invalid one is reported, a built-in id is not shadowed.
string localDirectory = Path.Combine(Path.GetTempPath(), "fh-puzzle-native-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(localDirectory);
try
{
    File.WriteAllText(Path.Combine(localDirectory, "design.json"),
        "{\"schema\":\"fh.puzzle/1\",\"title\":\"Designer test\",\"goal\":{\"type\":\"lethal\"},\"one\":{\"hero\":\"HERO_08\",\"mana\":4,\"hand\":[\"CS2_029\"]},\"two\":{\"hero\":\"HERO_01\",\"health\":6}}",
        Encoding.UTF8);
    File.WriteAllText(Path.Combine(localDirectory, "broken.json"), "{ not json", Encoding.UTF8);
    File.WriteAllText(Path.Combine(localDirectory, "01-sunrise.json"), "{}", Encoding.UTF8);
    PuzzleCatalog.Refresh(localDirectory);
    Check(PuzzleCatalog.All.Count == 15, "local design joins the library");
    Check(PuzzleCatalog.Find("local:design")?.Title == "Designer test", "local design parsed");
    Check(PuzzleCatalog.Errors.Any(error => error.StartsWith("local:broken:", StringComparison.Ordinal)), "broken local file reported");
    Check(PuzzleCatalog.Errors.Any(error => error.StartsWith("local:01-sunrise:", StringComparison.Ordinal)), "local file cannot shadow a built-in");
    var localSetup = new NativePuzzleSetup("local:design", PuzzleCatalog.Find("local:design").Spec);
    localSetup.Validate();
    var localGame = new Game(localSetup.BuildConfig());
    localGame.StartGame();
    localSetup.Attach(localGame);
    var localSession = localSetup.NewSession();
    Check(localSession.EvaluateOpening(localGame).Status == "playing", "local design opens");
    var run = Guid.NewGuid();
    var last = Guid.Empty;
    var now = DateTime.UtcNow;
    byte[] original = File.ReadAllBytes(Path.Combine(localDirectory, "design.json"));
    var nonce = SoloStone.MatchLink.PuzzleTransfer.Send(localDirectory, run, original, now);
    Check(SoloStone.MatchLink.PuzzleTransfer.Read(localDirectory, Guid.NewGuid(), now, ref last) == null, "wrong game instance");
    Check(SoloStone.MatchLink.PuzzleTransfer.Read(localDirectory, run, now.AddSeconds(61), ref last) == null, "expired transfer");
    var documentBytes = SoloStone.MatchLink.PuzzleTransfer.Read(localDirectory, run, now, ref last);
    Check(last == nonce && original.SequenceEqual(documentBytes), "selected workshop document arrives byte for byte");
    Check(SoloStone.MatchLink.PuzzleTransfer.Read(localDirectory, run, now, ref last) == null, "one-time delivery");
    PuzzleCatalog.Offer(documentBytes);
    PuzzleCatalog.Offer(documentBytes);
    Check(PuzzleCatalog.All[0].Title == "Designer test" && PuzzleCatalog.All.Count(x => x.Source == "workshop") == 1,
        "workshop selects exactly one ephemeral document without changing the built-in library");
    Throws(() => PuzzleCatalog.Offer(new byte[]{0xff}), "damaged transfer");
    Check(PuzzleCatalog.All[0].Title == "Designer test", "invalid offer cannot replace the previous puzzle");
    SoloStone.MatchLink.PuzzleTransfer.Acknowledge(localDirectory, run, nonce, SoloStone.MatchLink.PuzzleTransfer.Result.Opened);
    Check(SoloStone.MatchLink.PuzzleTransfer.Status(localDirectory, run, Guid.NewGuid()) == SoloStone.MatchLink.PuzzleTransfer.Result.Waiting &&
        SoloStone.MatchLink.PuzzleTransfer.Status(localDirectory, run, nonce) == SoloStone.MatchLink.PuzzleTransfer.Result.Opened, "receipt tied to request");
    SoloStone.MatchLink.PuzzleTransfer.Finish(localDirectory, run, nonce);
    Guid control = SoloStone.MatchLink.PuzzleTransfer.Submit(localDirectory, run, "status", now);
    var previous = Guid.Empty;
    Check(SoloStone.MatchLink.PuzzleTransfer.Take(localDirectory, Guid.NewGuid(), now, ref previous) == null,
        "puzzle command cannot reach another running instance");
    Check(SoloStone.MatchLink.PuzzleTransfer.Take(localDirectory, run, now.AddSeconds(5), ref previous) == null &&
        SoloStone.MatchLink.PuzzleTransfer.Take(localDirectory, run, now.AddSeconds(-2), ref previous) == null,
        "expired and future puzzle commands rejected");
    Check(SoloStone.MatchLink.PuzzleTransfer.Take(localDirectory, run, now, ref previous) == "status" && previous == control &&
        SoloStone.MatchLink.PuzzleTransfer.Take(localDirectory, run, now, ref previous) == null,
        "one action per puzzle command");
    SoloStone.MatchLink.PuzzleTransfer.Respond(localDirectory, run, control, "{\"status\":\"home\"}");
    SoloStone.MatchLink.PuzzleTransfer.ClearCommand(localDirectory, run, Guid.NewGuid(), now);
    Check(SoloStone.MatchLink.PuzzleTransfer.ReadAnswer(localDirectory, run, Guid.NewGuid()) == null &&
        SoloStone.MatchLink.PuzzleTransfer.ReadAnswer(localDirectory, run, control) == "{\"status\":\"home\"}",
        "no stale response and unrelated cleanup cannot consume a live response");
    SoloStone.MatchLink.PuzzleTransfer.ClearCommand(localDirectory, run, control, now);
    Check(!Directory.EnumerateFiles(localDirectory, "puzzle-*").Any(), "transfer files reclaimed");
    PlayerTask localFireball = PlayCard(localGame, "CS2_029", localGame.Player2.Hero.Id);
    Check(localGame.Process(localFireball), "local design Fireball accepted");
    Check(localSession.AfterSolverAction(localGame, PuzzleActionKey.Of(localFireball)).Status == "solved", "local design solved");
}
finally
{
    try { Directory.Delete(localDirectory, true); } catch (IOException) { }
    PuzzleCatalog.Refresh(null);
}

// Deterministic parser strictness.
Throws(() => PuzzleDocument.Read(new string('x', 32769)), "size cap");
Throws(() => PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"schema\":\"x\"}"), "duplicate key");
Throws(() => PuzzleDocument.Read("{} trailing"), "trailing text");
Throws(() => PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"title\":\"\",\"goal\":{\"type\":\"lethal\"},\"one\":{\"hero\":\"HERO_06\"},\"two\":{\"hero\":\"HERO_01\"}}"), "empty title");
Throws(() => PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"title\":\"T\",\"goal\":{\"type\":\"lethal\",\"bogus\":1},\"one\":{\"hero\":\"HERO_06\"},\"two\":{\"hero\":\"HERO_01\"}}"), "unknown goal field");
Throws(() => PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"title\":\"T\",\"bogus\":1,\"goal\":{\"type\":\"lethal\"},\"one\":{\"hero\":\"HERO_06\"},\"two\":{\"hero\":\"HERO_01\"}}"), "unknown top field");
Throws(() => PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"title\":\"T\",\"goal\":{\"type\":\"lethal\"},\"one\":{\"hero\":\"HERO_06\"},\"two\":{\"hero\":\"HERO_01\"}} trailing"), "trailing valid document");
Throws(() => PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"title\":\"T\",\"seed\":1.5,\"goal\":{\"type\":\"lethal\"},\"one\":{\"hero\":\"HERO_06\"},\"two\":{\"hero\":\"HERO_01\"}}"), "non-integer number");
Throws(() => PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"title\":\"T\",\"goal\":{\"type\":\"lethal\"},\"one\":{\"hero\":\"HERO_06\",\"mana\":\"two\"},\"two\":{\"hero\":\"HERO_01\"}}"), "non-integer mana");
PuzzleSpec minimal = PuzzleDocument.Read("{\"schema\":\"fh.puzzle/1\",\"title\":\"T\",\"goal\":{\"type\":\"lethal\"},\"one\":{\"hero\":\"HERO_06\"},\"two\":{\"hero\":\"HERO_01\"}}");
Check(minimal.Limit == 24 && minimal.First == 1 && minimal.Solver == 1 && minimal.Seed == 1 && minimal.Goal.Turns == 1
    && minimal.One.Health == 30 && minimal.One.MaxHealth == 30 && minimal.One.Mana == 10 && minimal.One.MaxMana == null
    && minimal.One.Board.Length == 0 && minimal.Two.Health == 30, "document defaults match fh.puzzle/1");

// ---- 2. admission and shape mirrors PuzzleRun --------------------------------------------------------------------
PuzzleSpec bad = Example("01-sunrise"); bad.First = 3;
Throws(() => new NativePuzzleSetup("bad", bad), "invalid turn");
bad = Example("01-sunrise"); bad.Limit = 97;
Throws(() => new NativePuzzleSetup("bad", bad), "invalid limit");
bad = Example("01-sunrise"); bad.Effects = new[] { "code" };
Throws(() => new NativePuzzleSetup("bad", bad), "unsupported effect");
bad = Example("01-sunrise"); bad.Rolls = new[] { new PuzzleRoll { Bound = 2, Index = 2 } };
Throws(() => new NativePuzzleSetup("bad", bad), "invalid roll");
bad = Example("01-sunrise"); bad.Goal = new PuzzleGoal { Type = "position" };
Throws(() => new NativePuzzleSetup("bad", bad), "empty position goal");
bad = Example("01-sunrise"); bad.Goal = new PuzzleGoal { Type = "lethal", EnemyMinions = 0 };
Throws(() => new NativePuzzleSetup("bad", bad), "incompatible goal field");
bad = Example("01-sunrise"); bad.One.Health = 31;
Throws(() => new NativePuzzleSetup("bad", bad), "health above max");
bad = Example("01-sunrise"); bad.One.Mana = 11;
Throws(() => new NativePuzzleSetup("bad", bad), "mana above 10");
bad = Example("01-sunrise"); bad.One.MaxMana = 1; bad.One.Mana = 2;
Throws(() => new NativePuzzleSetup("bad", bad), "max mana below mana");
bad = Example("01-sunrise"); bad.One.Hand = Enumerable.Repeat("CS2_008", 11).ToArray();
Throws(() => new NativePuzzleSetup("bad", bad), "hand above 10");
bad = Example("01-sunrise"); bad.One.Secrets = new[] { "CS2_008" };
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "non-secret in secrets");
bad = Example("01-sunrise"); bad.One.Secrets = new[] { "EX1_287", "EX1_287" };
Throws(() => new NativePuzzleSetup("bad", bad), "duplicate secret");
bad = Example("01-sunrise"); bad.One.Secrets = new[] { "EX1_287", "EX1_287", "EX1_287", "EX1_287", "EX1_287", "EX1_287" };
Throws(() => new NativePuzzleSetup("bad", bad), "more than five secrets");
bad = Example("01-sunrise"); bad.One.Quest = new PuzzleQuest { Card = "CS2_008", Progress = 1 };
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "non-quest in quest slot");
bad = Example("01-sunrise"); bad.One.Hand = new[] { "Fake" };
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "unknown card");
bad = Example("01-sunrise"); bad.One.Hero = "HERO_08c";
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "cosmetic hero is not a base hero");
bad = Example("01-sunrise"); bad.One.Hand = new[] { "HERO_08" };
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "hero card cannot be in hand");
bad = Example("02-empty"); bad.Two.Board = new[] { new PuzzleUnit { Card = "CS2_029" } };
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "spell cannot be on the board");
bad = Example("03-twins"); bad.Two.Board = new[] { new PuzzleUnit { Card = "CS2_120", Damage = 3 } };
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "unit damage must be below health");
bad = Example("03-twins"); bad.Two.Board = new[] { new PuzzleUnit { Card = "CS2_120", Damage = 4 } };
Throws(() => { var s = new NativePuzzleSetup("bad", bad); s.Validate(); }, "lethal unit damage rejected");
bad = Example("01-sunrise"); bad.Goal = new PuzzleGoal { Type = "survive", Turns = 0 };
Throws(() => new NativePuzzleSetup("bad", bad), "zero turns");
bad = Example("01-sunrise"); bad.Goal = new PuzzleGoal { Type = "survive", MinHealth = 1, IncludeArmor = true };
Check(new NativePuzzleSetup("ok", bad).Opening.Goal.IncludeArmor, "survive accepts include_armor");
bad = Example("01-sunrise"); bad.Goal = new PuzzleGoal { Type = "lethal", MinHealth = 2 };
Throws(() => new NativePuzzleSetup("bad", bad), "lethal cannot carry min_health");

// ---- 3. solver reseating -----------------------------------------------------------------------------------------
PuzzleSpec second = Example("08-second");
Check(second.Solver == 2 && second.First == 2, "08-second is written for seat 2");
PuzzleSpec first = second.ForLocalSolver();
Check(first.Solver == 1 && first.First == 1 && ReferenceEquals(first.One, second.Two) && ReferenceEquals(first.Two, second.One), "seat 2 solver is reseated as Player 1 when it starts");
PuzzleSpec secondLater = Example("08-second"); secondLater.First = 1;
PuzzleSpec mapped = secondLater.ForLocalSolver();
Check(mapped.Solver == 1 && mapped.First == 2 && ReferenceEquals(mapped.One, secondLater.Two), "seat 2 solver going second maps to opponent first");
PuzzleSpec unchanged = Example("03-twins");
Check(ReferenceEquals(unchanged, unchanged.ForLocalSolver()), "seat 1 solver keeps its document");

// ---- 4. the eight bundled puzzles --------------------------------------------------------------------------------
bool empire = OfflinePoolPolicy.Load().ActiveMetaId == "black-empire";
if (!empire)
{
    Console.WriteLine("NOTE: engine built without ArenaCardPool=black-empire (" + OfflinePoolPolicy.Load().ActiveMetaId + "); DMF_058 puzzles are refused like the server's legacy build.");
    PuzzleSpec legacy = Example("01-sunrise");
    try { new NativePuzzleSetup("legacy", legacy).Validate(); throw new Exception("legacy build admitted DMF_058"); }
    catch (PuzzleException error) { Check(error.Code == "unsupported_card:DMF_058", "legacy build refuses DMF_058 like PuzzleRun"); }
}

if (empire)
{
    // 01 sunrise: Solar Eclipse doubles Moonfire into the 2-Health enemy hero.
    SolveExample("01-sunrise", 2, (game, session, act) =>
    {
        act(PlayCard(game, "DMF_058"));
        Check(session.Status == "playing" && session.Steps == 1, "01 Solar Eclipse alone does not solve");
        Check(game.Player1.HandZone.Any(card => card.Card.Id == "CS2_008"), "01 Moonfire still in hand");
        Check(game.Player2.Hero.Health == 2, "01 enemy still at 2 Health");
        act(PlayCard(game, "CS2_008", game.Player2.Hero.Id));
    });
    // 02 empty: Flamestrike (5 in this engine) clears the 4/5 and 2/3.
    SolveExample("02-empty", 1, (game, session, act) =>
    {
        act(PlayCard(game, "CS2_032"));
        Check(game.Player2.BoardZone.Count == 0 && game.Player1.BoardZone.Count == 0, "02 both boards empty");
    });
    // 03 twins: play the second River Crocolisk onto the empty friendly board.
    SolveExample("03-twins", 1, (game, session, act) =>
    {
        act(PlayCard(game, "CS2_120"));
        Check(game.Player1.BoardZone.Count == 1 && game.Player2.BoardZone.Count == 1, "03 one minion each");
        Minion mine = game.Player1.BoardZone.Single(), theirs = game.Player2.BoardZone.Single();
        Check(mine.Card.Id == theirs.Card.Id && mine.Health == theirs.Health && mine.AttackDamage == theirs.AttackDamage, "03 boards mirror");
    });
    // 04 lantern: Lesser Heal brings the hero 2 -> 4; wait for the enemy attack before deciding the outcome.
    SolveExample("04-lantern", 2, (game, session, act) =>
    {
        act(HeroPower(game, game.Player1.Hero.Id));
        Check(game.Player1.Hero.Health == 4 && session.Status == "playing", "04 heal to 4, still playing");
        act(EndTurn(game));
        Check(game.Turn == 3 && game.Player1.Hero.Health == 2 && session.AutomaticActions >= 2, "04 survives the actual enemy attack");
    });
    // 05 order: Arcane Intellect draws the two cards in deck order and the hand-count position is reached.
    SolveExample("05-order", 1, (game, session, act) =>
    {
        act(PlayCard(game, "CS2_023"));
        string[] hand = game.Player1.HandZone.Select(card => card.Card.Id).ToArray();
        Check(hand.SequenceEqual(new[] { "CS2_029", "CS2_120" }), "05 draw order, got " + string.Join(",", hand));
    });
    // 06 sparks: Arcane Missiles consumes the three controlled rolls (2,0) and all three hit the enemy hero.
    SolveExample("06-sparks", 1, (game, session, act) =>
    {
        act(PlayCard(game, "EX1_277"));
        Check(game.PuzzleRollsUsed == 3, "06 controlled rolls used, got " + game.PuzzleRollsUsed);
        Check(game.Player2.Hero.Health == 0, "06 enemy hero took three missiles");
    });
    // 07 counter: Arcane Intellect springs Counterspell first; Fireball then deals 6 to the 6-Health hero.
    SolveExample("07-counter", 2, (game, session, act) =>
    {
        Check(game.Player2.SecretZone.Count == 1 && game.Player2.SecretZone.Single().Card.Id == "EX1_287", "07 opponent has Counterspell");
        act(PlayCard(game, "CS2_023"));
        Check(session.Status == "playing" && session.Steps == 1, "07 countered spell does not solve");
        Check(game.Player2.SecretZone.Count == 0, "07 Counterspell consumed");
        Check(game.Player1.HandZone.Select(card => card.Card.Id).SequenceEqual(new[] { "CS2_029" }), "07 Arcane Intellect was countered (no draw)");
        act(PlayCard(game, "CS2_029", game.Player2.Hero.Id));
        Check(game.Player2.Hero.Health <= 0, "07 Fireball lethal");
    });
}

// 08-second is written for seat 2 and always supported (no DMF cards).
{
    PuzzleSpec spec = Example("08-second");
    var setup = new NativePuzzleSetup("08-second", spec);
    setup.Validate();
    Check(setup.MissingClientCard(_ => true) == null, "08 has every client card");
    var game = new Game(setup.BuildConfig());
    game.StartGame();
    setup.Attach(game);
    var session = setup.NewSession();
    Check(session.EvaluateOpening(game).Status == "playing", "08 opening playing");
    Check(setup.Opening.First == 1 && setup.Opening.One.Hero == "HERO_08" && setup.Opening.Two.Hero == "HERO_01", "08 opening maps the second-seat solver onto Player 1");
    VerifyOpening("08-second", setup.Opening, game);
    Check(game.Player1.RemainingMana == 4 && game.Player2.Hero.Health == 6, "08 solver has 4 mana against a 6-Health enemy");
    string before = Fingerprint(game);
    PlayerTask fireball = PlayCard(game, "CS2_029", game.Player2.Hero.Id);
    Check(game.Process(fireball), "08 Fireball accepted");
    session.AfterSolverAction(game, PuzzleActionKey.Of(fireball));
    Check(session.Status == "solved" && session.Reason == "lethal" && session.Steps == 1, "08 solved lethal, got " + session.Status + "/" + session.Reason);
    Check(session.CanUndo && session.UndoPrefix().Count == 0, "08 undo returns to the opening");
    var replayed = Replay(setup, session.UndoPrefix());
    Check(Fingerprint(replayed.game) == before && !replayed.session.Stopped, "08 undo replays the opening exactly");
    solvedIds.Add("08-second");
}

// A survival challenge must include enemy actions. The v1 turn budget counts both
// sides. Two turns include one enemy push when the solver starts, four include two.
foreach (string key in new[] { "04-lantern", "09-watch", "10-armor", "11-frost", "12-brink" })
{
    var spec = Example(key);
    Check(spec.Goal.Type == "survive" && spec.Two.Board.Length > 0 && spec.Goal.Turns >= 2, "real attack preview " + key);
    var (game, session) = Replay(new NativePuzzleSetup(key, spec), Array.Empty<PuzzleActionKey>());
    var pass = EndTurn(game);
    Check(game.Process(pass), "pass for negative test " + key);
    session.AfterSolverAction(game, PuzzleActionKey.Of(pass));
    RunOpponent(game, session);
    Check(session.Status == "failed" && session.AutomaticActions > 0, "passing loses to the attack " + key);
}
SolveExample("09-watch", 2, (g, session, act) =>
{
    act(PlayCard(g, "CS2_089"));
    act(EndTurn(g));
    Check(g.CurrentPlayer.Hero.Health == 4 && session.AutomaticActions >= 3, "two attackers must deal six");
});
SolveExample("10-armor", 3, (g, session, act) =>
{
    act(PlayCard(g, "EX1_606"));
    act(HeroPower(g, 0));
    act(EndTurn(g));
    Check(g.CurrentPlayer.Hero.Health == 2 && g.CurrentPlayer.Hero.Armor == 0, "seven armor absorbs all but one");
});
SolveExample("11-frost", 4, (g, session, act) =>
{
    act(PlayCard(g, "CS2_026"));
    act(EndTurn(g));
    Check(!session.Stopped && g.Turn == 3 && g.CurrentPlayer.Hero.Health == 3, "first wave is not enough");
    act(PlayCard(g, "CS2_029", g.Player2.BoardZone.Single().Id));
    act(EndTurn(g));
    Check(g.Turn == 5 && g.Player2.BoardZone.Count == 0, "second opposing turn finished");
});
SolveExample("12-brink", 2, (g, session, act) =>
{
    act(PlayCard(g, "CS2_089"));
    Check(g.CurrentPlayer.Hero.Health == 30 && !session.Stopped, "healing alone cannot finish the puzzle");
    act(EndTurn(g));
    Check(g.CurrentPlayer.Hero.Health == 1 && session.AutomaticActions >= 6, "survive 29 damage with one Health");
});
SolveExample("13-echo", 2, (g, session, act) =>
{
    act(PlayCard(g, "CS2_025")); act(PlayCard(g, "CS2_025"));
});
SolveExample("14-sign", 1, (g, session, act) => act(PlayCard(g, "CS2_120")));
Check(solvedIds.Count == 14, "all bundled goals have a verified solution");

// ---- 5. failures, opponent pilot and undo availability -----------------------------------------------------------
if (empire)
{
    // Failing an example by ending the turn: turn_limit, and undo returns to the opening.
    PuzzleSpec spec = Example("01-sunrise");
    var setup = new NativePuzzleSetup("fail-turn", spec);
    setup.Validate();
    var game = new Game(setup.BuildConfig());
    game.StartGame();
    setup.Attach(game);
    var session = setup.NewSession();
    session.EvaluateOpening(game);
    string beforeEnd = Fingerprint(game);
    PlayerTask end = EndTurn(game);
    Check(game.Process(end), "end turn accepted");
    session.AfterSolverAction(game, PuzzleActionKey.Of(end));
    RunOpponent(game, session);
    Check(session.Status == "failed" && session.Reason == "turn_limit" && session.Steps == 1, "ending turn fails by turn_limit, got " + session.Status + "/" + session.Reason);
    Check(session.CanUndo && session.UndoPrefix().Count == 0, "turn_limit can undo the end turn");
    var undone = Replay(setup, session.UndoPrefix());
    Check(Fingerprint(undone.game) == beforeEnd && !undone.session.Stopped, "undo after turn_limit is the opening again");

    // Step limit: Solar Eclipse alone with limit 1.
    PuzzleSpec limited = Example("01-sunrise"); limited.Limit = 1;
    var limitedSetup = new NativePuzzleSetup("fail-step", limited);
    limitedSetup.Validate();
    var limitedGame = new Game(limitedSetup.BuildConfig());
    limitedGame.StartGame();
    limitedSetup.Attach(limitedGame);
    var limitedSession = limitedSetup.NewSession();
    limitedSession.EvaluateOpening(limitedGame);
    PlayerTask solar = PlayCard(limitedGame, "DMF_058");
    Check(limitedGame.Process(solar), "limited Solar Eclipse accepted");
    limitedSession.AfterSolverAction(limitedGame, PuzzleActionKey.Of(solar));
    Check(limitedSession.Status == "failed" && limitedSession.Reason == "step_limit" && limitedSession.Steps == 1, "step_limit after limit actions, got " + limitedSession.Status + "/" + limitedSession.Reason);
    Check(limitedSession.CanUndo && limitedSession.UndoPrefix().Count == 0, "step_limit can undo the final action");

    // Armed opening: every custom field reaches the native engine position.
    PuzzleSpec armed = Example("01-sunrise");
    armed.Effects = new[] { "lasting-poison" };
    armed.One.Armor = 9;
    armed.One.Weapon = "CS2_106";
    armed.One.Mana = 2;
    armed.One.MaxMana = 5;
    armed.One.Frozen = true;
    armed.One.Board = new[] { new PuzzleUnit { Card = "CS2_182", Damage = 2, Shield = true, Taunt = true, Ready = false } };
    armed.One.Quest = new PuzzleQuest { Card = "UNG_942", Progress = 1 };
    armed.Two.Board = new[] { new PuzzleUnit { Card = "CS2_120", Damage = 1, Frozen = true, Taunt = false, Shield = false, Ready = false } };
    var armedSetup = new NativePuzzleSetup("armed", armed);
    armedSetup.Validate();
    var armedGame = new Game(armedSetup.BuildConfig());
    armedGame.StartGame();
    armedSetup.Attach(armedGame);
    var armedSession = armedSetup.NewSession();
    Check(armedSession.EvaluateOpening(armedGame).Status == "playing", "armed opening is playing");
    Check(armedGame.Player1.Hero.Armor == 9 && armedGame.Player1.Hero.Weapon?.Card.Id == "CS2_106", "armed armor and weapon");
    Check(armedGame.Player1.Hero.IsFrozen, "armed frozen hero");
    Check(armedGame.Player1.RemainingMana == 2 && armedGame.Player1.BaseMana == 5, "armed max_mana and remaining mana");
    Minion armedMinion = armedGame.Player1.BoardZone.Single();
    Check(armedMinion.Health == 3 && armedMinion.HasDivineShield && armedMinion.HasTaunt && armedMinion.IsExhausted && !armedMinion.IsFrozen, "armed friendly unit overrides");
    Minion enemyMinion = armedGame.Player2.BoardZone.Single();
    Check(enemyMinion.Health == 2 && enemyMinion.IsFrozen && enemyMinion.IsExhausted && !enemyMinion.HasTaunt && !enemyMinion.HasDivineShield, "armed enemy unit overrides");
    Spell armedQuest = armedGame.Player1.SecretZone.Quest ?? armedGame.Player1.SecretZone.ModernQuests.FirstOrDefault();
    Check(armedQuest != null && armedQuest.QuestProgress == 1 && armedQuest.Card.Id == "UNG_942", "armed quest progress");
    // A secret created in the opening is live: the opponent's Counterspell answers the first spell.
    PuzzleSpec secret = Example("07-counter");
    var secretSetup = new NativePuzzleSetup("secret", secret);
    secretSetup.Validate();
    var secretGame = new Game(secretSetup.BuildConfig());
    secretGame.StartGame();
    secretSetup.Attach(secretGame);
    Check(secretGame.Player2.SecretZone.Count == 1 && secretGame.Player2.SecretZone.Single().Card.Id == "EX1_287", "07 opening secret entity is live");
    Check(secretGame.Player1.SecretZone.Count == 0, "07 solver has no secret");
}

// An opponent-first puzzle whose only opponent action kills the solver: game_over, not solved.
{
    var lethalAgainst = new PuzzleSpec {
        Title = "Lethal against you", First = 2, Solver = 1, Limit = 8, Goal = new PuzzleGoal { Type = "lethal" },
        One = new PuzzleSide { Hero = "HERO_06", Health = 1, Mana = 0 },
        Two = new PuzzleSide { Hero = "HERO_01", Hand = new[] { "CS2_008" }, Mana = 1 },
    };
    var setup = new NativePuzzleSetup("opponent-kills", lethalAgainst);
    setup.Validate();
    var game = new Game(setup.BuildConfig());
    game.StartGame();
    setup.Attach(game);
    var session = setup.NewSession();
    Check(session.EvaluateOpening(game).Status == "playing", "opponent-first opening is playing");
    Check(game.CurrentPlayer == game.Player2 && game.Player1.RemainingMana == 0 && game.Player2.RemainingMana == 1, "opponent starts with its exact mana");
    RunOpponent(game, session);
    Check(session.Status == "failed" && session.Reason == "game_over" && session.AutomaticActions == 1, "opponent Moonfire kills the solver: game_over, got " + session.Status + "/" + session.Reason + " auto=" + session.AutomaticActions);
    Check(game.Player1.Hero.Health == 0 && game.State == State.COMPLETE, "lethal opponent damage");
}

// The opponent attacks the enemy hero before ending its turn; surviving the expired turn solves the survive goal.
{
    var survive = new PuzzleSpec {
        Title = "Survive the attack", First = 2, Solver = 1, Limit = 8,
        Goal = new PuzzleGoal { Type = "survive", Turns = 1, MinHealth = 8 },
        One = new PuzzleSide { Hero = "HERO_01", Health = 10, Mana = 0, Deck = new[] { "CS2_182" } },
        Two = new PuzzleSide { Hero = "HERO_01", Board = new[] { new PuzzleUnit { Card = "CS2_120" } }, Mana = 0 },
    };
    var setup = new NativePuzzleSetup("opponent-attacks", survive);
    setup.Validate();
    var game = new Game(setup.BuildConfig());
    game.StartGame();
    setup.Attach(game);
    var session = setup.NewSession();
    Check(session.EvaluateOpening(game).Status == "playing", "opponent-attack opening is playing");
    RunOpponent(game, session);
    Check(session.Status == "solved" && session.Reason == "survive" && session.AutomaticActions == 2, "opponent attacks then ends turn; survive solved, got " + session.Status + "/" + session.Reason + " auto=" + session.AutomaticActions + " hp=" + game.Player1.Hero.Health + " turn=" + game.Turn + " state=" + game.State + " current=" + game.CurrentPlayer.PlayerId + " goal=" + setup.Opening.Goal.Type + "/" + setup.Opening.Goal.MinHealth + "/" + setup.Opening.Goal.Turns + " actions=" + string.Join(" | ", autoTrace) + " atk=" + game.Player2.BoardZone.Single().AttackDamage);
    Check(game.Player1.Hero.Health == 8 && game.Turn == 2, "hero took 2 from River Crocolisk, turn is 2");
    Check(game.Player2.BoardZone.Single().IsExhausted, "attacking minion is exhausted");
}

// An opening that already satisfies its goal is solved before any action.
{
    var mirror = new PuzzleSpec {
        Title = "Already mirrored", Goal = new PuzzleGoal { Type = "mirror" },
        One = new PuzzleSide { Hero = "HERO_01", Board = new[] { new PuzzleUnit { Card = "CS2_120", Damage = 1 } } },
        Two = new PuzzleSide { Hero = "HERO_01", Board = new[] { new PuzzleUnit { Card = "CS2_120", Damage = 1 } } },
    };
    var setup = new NativePuzzleSetup("opening-solved", mirror);
    setup.Validate();
    var game = new Game(setup.BuildConfig());
    game.StartGame();
    setup.Attach(game);
    var session = setup.NewSession();
    var verdict = session.EvaluateOpening(game);
    Check(verdict.Status == "solved" && verdict.Reason == "mirror" && session.Steps == 0 && session.Stopped, "opening mirror is solved at step 0");
    Check(!session.CanUndo, "nothing to undo at step 0");

    // The automatic opponent bound is per solver action: 192 actions is fine, the 193rd fails.
    var bound = new PuzzleSpec {
        Title = "Bound", First = 2, Goal = new PuzzleGoal { Type = "lethal" },
        One = new PuzzleSide { Hero = "HERO_01", Health = 30 }, Two = new PuzzleSide { Hero = "HERO_01" },
    };
    var boundSetup = new NativePuzzleSetup("bound", bound);
    boundSetup.Validate();
    var boundGame = new Game(boundSetup.BuildConfig()); boundGame.StartGame(); boundSetup.Attach(boundGame);
    var boundSession = boundSetup.NewSession(); boundSession.EvaluateOpening(boundGame);
    for (int i = 0; i < 192; i++) boundSession.AfterOpponentAction(boundGame);
    Check(boundSession.Status == "playing" && boundSession.AutomaticActions == 192, "192 automatic actions stay inside the bound");
    boundSession.AfterSolverAction(boundGame, null);
    Check(boundSession.Status == "playing" && boundSession.AutomaticActions == 0 && boundSession.Steps == 1, "the bound resets at the next solver action");
    for (int i = 0; i < 192; i++) boundSession.AfterOpponentAction(boundGame);
    Check(boundSession.Status == "playing" && boundSession.AutomaticActions == 192, "another 192 automatic actions stay inside the bound");
    boundSession.AfterOpponentAction(boundGame);
    Check(boundSession.Status == "failed" && boundSession.Reason == "opponent_limit", "the 193rd automatic action fails opponent_limit");
    boundSession.AfterSolverAction(boundGame, null);
    Check(boundSession.Status == "failed" && boundSession.Reason == "opponent_limit" && boundSession.Steps == 1, "a stopped puzzle ignores later actions");
}

// Choice-taking human actions are counted and disable undo (the native replay cannot answer a choice).
{
    PuzzleSpec choice = Example("03-twins");
    var setup = new NativePuzzleSetup("choice", choice);
    setup.Validate();
    var game = new Game(setup.BuildConfig()); game.StartGame(); setup.Attach(game);
    var session = setup.NewSession(); session.EvaluateOpening(game);
    session.AfterSolverChoice(game);
    Check(session.Steps == 1 && session.ChoiceSeen && !session.CanUndo, "a solver choice counts as a step and disables undo");
}

// ---- 6. client card coverage and wording -------------------------------------------------------------------------
if (empire)
{
    var setup = new NativePuzzleSetup("01-sunrise", Example("01-sunrise"));
    Check(setup.MissingClientCard(id => id != "CS2_008") == "CS2_008", "missing client card names the first unknown card");
    var mage = new NativePuzzleSetup("08-second", Example("08-second"));
    Check(PuzzleRules.ClientCardIds(mage.Opening).Contains("CS2_034"), "hero power card CS2_034 is part of client coverage");
    Check(mage.MissingClientCard(id => id != "CS2_034") == "CS2_034", "missing hero power is reported");
    string ids = string.Join(",", PuzzleRules.ClientCardIds(mage.Opening));
    Check(ids.Contains("HERO_08") && ids.Contains("HERO_01") && ids.Contains("CS2_029"), "client ids include heroes and hand: " + ids);
}

Check(PuzzleText.Goal(new PuzzleGoal { Type = "lethal" }, false).Contains("lethal"), "English lethal wording");
Check(PuzzleText.Goal(new PuzzleGoal { Type = "clear" }, true).Contains("随从"), "Chinese clear wording");
Check(PuzzleText.Goal(new PuzzleGoal { Type = "survive", Turns = 2, MinHealth = 4, IncludeArmor = true }, false).Contains("including Armor"), "survive armor wording");
Check(PuzzleText.Goal(new PuzzleGoal { Type = "position", MinHealth = 2, EnemyHealthAtMost = 10, FriendlyMinions = 1, EnemyMinions = 0, HandCount = 2 }, false).Contains("exactly 2 card(s) in hand"), "position wording");
Check(PuzzleText.Reason("step_limit", false).Contains("action limit"), "step_limit wording");
Check(PuzzleText.Status("solved", true) == "解谜成功！", "Chinese solved wording");

Console.WriteLine("PASS " + checks + " in-game puzzle checks (" + solvedIds.Count + " bundled puzzles solved; " + (empire ? "black-empire" : "legacy pool") + ")");
