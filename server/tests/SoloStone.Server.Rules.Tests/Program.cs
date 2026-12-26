using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var catalog = new RulesetCatalog();
if (args is ["--card-support-deck"]) { CardSupportDeckProof.Run(catalog); return; }
if (args is ["--single-card-decks"]) { SingleCardRulesProof.Run(catalog); return; }
if (args is ["--card-coverage"]) { CardSupportCoverageProof.Run(catalog); return; }
if (args is ["--card-coverage-strict"]) { CardSupportCoverageProof.Run(catalog, strict: true); return; }
if (args is ["--card-coverage-audit"]) { CardSupportCoverageProof.Run(catalog, audit: true); return; }
if (args is ["--card-coverage-report", var coverageReport]) { CardSupportCoverageProof.WriteReport(catalog, coverageReport); return; }
if (args is ["--card-coverage-index", var coverageIndex]) { CardSupportCoverageProof.VerifyIndex(catalog, coverageIndex); return; }
if (args is ["--write-card-coverage-baseline", var coverageBaseline]) { CardSupportCoverageProof.WriteBaseline(catalog, coverageBaseline); return; }
if (args is ["--constructed-identities"]) { ConstructedIdentityProof.Run(catalog); return; }
if (args is ["--etc-band"]) { EtcBandRulesProof.Run(catalog); return; }
if (args is ["--starship-rules"]) { StarshipRulesProof.Run(catalog); return; }
if (args is ["--zilliax-rules"]) { ZilliaxRulesProof.Run(catalog); return; }
if (args is ["--forge-rules"]) { ForgeRulesProof.Run(catalog); return; }
if (args is ["--tourist-rules"]) { TouristRulesProof.Run(catalog); return; }
CardSupportCoverageProof.Run(catalog, audit: true);
CardSupportDeckProof.Run(catalog);
ConstructedIdentityProof.Run(catalog);
SingleCardRulesProof.Run(catalog);
EtcBandRulesProof.Run(catalog);
PersonalRulesProof.Run(catalog);
TouristRulesProof.Run(catalog);
ZilliaxRulesProof.Run(catalog);
if (args is ["--weapon-decks", var file]) { WeaponMatchProof.Run(catalog,file); return; }
WeaponMatchProof.Run(catalog);
if (args is ["--tuning"]) return;
if (args is ["--deck-vectors", var path]) { DeckCompatibility.Write(path, catalog); return; }
var modern = new[] { "HERO_10", "HERO_11" };
Check(RulesetCatalog.Heroes(MatchMode.ClassicCasual).Count() == 9 &&
    !RulesetCatalog.Heroes(MatchMode.ClassicCasual).Intersect(modern).Any(), "Classic must preserve nine classes");
foreach (var id in modern)
{
    try { RulesetCatalog.Hero(MatchMode.ClassicCasual, id); throw new Exception("modern hero in Classic"); }
    catch (MatchException e) when (e.Code == "hero_not_in_format") { }
}
foreach (var mode in Enum.GetValues<MatchMode>())
{
    if (!catalog.Supported.Contains(RulesetIdentity.IdFor(mode))) continue;
    var decks = catalog.Presets(mode).ToArray();
    Console.WriteLine($"{mode}: {decks.Length} playable presets, {string.Join(", ", decks.Select(d => d.Id).Take(7))}");
    Check(decks.Length >= 4, "ban/pick needs at least four legal decks");
    if (mode != MatchMode.ClassicCasual)
    {
        var selectable = RulesetCatalog.Heroes(mode).ToArray();
        Check(selectable.Length == 11 && modern.All(selectable.Contains), "modern classes missing from hero draft");
        if (mode != MatchMode.WildRanked)
            Check(decks.Any(d => d.Id == "npc-recipe-egg-death-knight"), "first unlocked collection deck must work online");
        foreach (string hero in modern)
        {
            var current = decks.First(d => d.HeroId == hero);
            var decoded = DeckCodes.Decode(mode, DeckCodes.Encode(mode, current));
            Check(decoded.HeroId == hero && RulesetCatalog.CardPool(mode, hero, new()).Any(), "missing modern card pool");
            var policy = RoomPolicy.Normalize(new RoomRulesDto(BannedHeroes: [hero]));
            catalog.ValidateBans(mode, policy);
            Check(catalog.Eligible(mode, policy).All(d => d.HeroId != hero), "banned modern preset");
            try { catalog.CheckBans(mode, policy, DeckDraftEditor.Player(decoded)); throw new Exception("modern hero ban ignored"); }
            catch (MatchException e) when (e.Code == "banned_hero") { }
        }
    }
    foreach (var deck in decks)
    {
        var code = DeckCodes.Encode(mode, deck);
        var shared = DeckCodes.Share(mode, deck with { Name = "Round trip" });
        Check(DeckCodes.CodeLine("\uFEFF" + shared) == code && DeckCodes.CodeLine(code) == code
            && shared.Contains("# 职业：") && shared.Contains("# 模式：") && shared.Contains("x ("),
            "clipboard and raw code must agree");
        var decoded = DeckCodes.Decode(mode, shared);
        Check(deck.HeroId == decoded.HeroId && decoded.Name == "Round trip"
            && deck.Cards.Order().SequenceEqual(decoded.Cards.Order())
            && (deck.Sideboards ?? new Dictionary<string, string[]>()).All(e =>
                decoded.Sideboards!.TryGetValue(e.Key, out var ids) && ids.Order().SequenceEqual(e.Value.Order())),
            "deck code round-trip: " + deck.Id);
    }
    var first = decks.FirstOrDefault(d => d.Id == "npc-recipe-burn-mage") ?? decks[0];
    var second = decks.FirstOrDefault(d => d.Id == "npc-casual-beast-stampede") ?? decks[1];
    var a = new PlayerSeatSetup("a", "A", first.HeroId, first.Cards, first.Sideboards);
    var b = new PlayerSeatSetup("b", "B", second.HeroId, second.Cards, second.Sideboards);
    var observed = SabberStoneRuleEngine.Start(RulesetCatalog.Format(mode), 71, a, b);
    Check(observed.Game.BeforeOpeningDraw == null && observed.Game.GetType() == typeof(SabberStoneCore.Model.Game),
        "opening observer must not persist in gameplay");
    var openingBytes = observed.Game.SaveSnapshot();
    var restored = SabberStoneCore.Model.Game.LoadSnapshot(openingBytes);
    Check(EngineDeckOrder.Read(restored).SameAs(EngineDeckOrder.Read(observed.Game)) &&
        restored.SaveSnapshot().SequenceEqual(openingBytes), "snapshot after opening observation");
    var id = Guid.NewGuid();
    var session = new GameSession(id, mode, RulesetIdentity.IdFor(mode), 71, a, catalog);
    Check(session.BuildSnapshot(1).PlayerView == null, "lobby leaked a mock hand");
    session.Join(b);
    var opening = session.BuildSnapshot(1);
    Check(opening.Phase == "mulligan" && opening.PlayerView!.MulliganOffer.Count is 3 or 4, "missing mulligan");
    var hands = new[] { opening.PlayerView!, session.BuildSnapshot(2).PlayerView! };
    var secondHand = hands.Single(hand => hand.Hand.Any(card => card.CardId == "GAME_005"));
    var coinId = secondHand.Hand.Single(card => card.CardId == "GAME_005").EntityId;
    Check(!secondHand.MulliganOffer.Contains(coinId) && secondHand.MulliganOffer.Count == 4 &&
        hands.Single(hand => hand != secondHand).MulliganOffer.Count == 3, "Coin cannot be marked for exchange");
    Check(opening.OpeningProofs?.Count == 3, "missing setup receipts");
    Check(opening.PublicHash == session.BuildSnapshot(2).PublicHash, "public hashes diverged");
    var result = session.ApplyAction(2, "m", 0, new() { Kind = ClientActionKind.Mulligan });
    Check(result.Accepted && session.Version == 0 && !session.BuildSnapshot(2).LegalActions.Any(a => a.Kind == ClientActionKind.Mulligan),
        "first submission must wait");
    var offered = opening.PlayerView!.MulliganOffer;
    var rejected = session.ApplyAction(1, "double", 0, new() { Kind = ClientActionKind.Mulligan,
        MulliganEntityIds = [offered[0], offered[0]] });
    Check(!rejected.Accepted && session.Version == 0, "duplicate mulligan");
    result = session.ApplyAction(1, "m", 0, new() { Kind = ClientActionKind.Mulligan, MulliganEntityIds = [offered[0]] });
    Check(result.Accepted && session.Version == 1 && session.Phase == MatchPhase.MainTurn, "mulligan " + result.RejectionCode);
    Check(!result.Snapshot!.PlayerView!.Hand.Any(e => e.EntityId == offered[0]), "returned card still in opening hand");
    Check(result.Snapshot.PlayerView.Hand.Any(e => e.EntityId == offered[1]), "kept card disappeared");
    Check(session.BuildSnapshot(secondHand.Seat).PlayerView!.Hand.Any(e => e.EntityId == coinId), "Coin left hand during mulligan");
    var turn = result.Snapshot;
    var end = new ClientActionDto { Kind = ClientActionKind.EndTurn };
    Check(!session.ApplyAction(3 - turn.ActiveSeat, "not-me", 1, end).Accepted, "wrong seat ended a turn");
    Check(!session.ApplyAction(turn.ActiveSeat, "forged", 1, end with { TargetEntityId = 123 }).Accepted, "forged input");
    var pass = session.ApplyAction(turn.ActiveSeat, "pass", 1, end);
    Check(pass.Accepted && pass.Snapshot!.Version == 2 && pass.Snapshot.ActiveSeat == 3 - turn.ActiveSeat, "end turn");
    Check(session.ApplyAction(turn.ActiveSeat, "pass", 1, end).Duplicate, "duplicate turn");
    Check(session.ApplyAction(turn.ActiveSeat, "pass", 2, end).RejectionCode == "request_id_reused", "changed version");
    var used = new HashSet<ClientActionKind>();
    for (int i = 0; i < 320 && session.Phase != MatchPhase.Finished; i++)
    {
        int seat = session.BuildSnapshot(1).ActiveSeat;
        var snapshot = session.BuildSnapshot(seat);
        var side = snapshot.PlayerView!;
        var options = snapshot.LegalActions.Where(o => o.Kind != ClientActionKind.Concede).ToArray();
        Check(options.Length > 0, "no options");
        var pick = options.OrderBy(o => o.Kind switch
        {
            ClientActionKind.Choose => 0,
            ClientActionKind.Attack => 1,
            ClientActionKind.PlayCard => 2,
            ClientActionKind.HeroPower => 3,
            ClientActionKind.EndTurn => 8,
            _ => 5
        }).ThenBy(o => o.TargetEntityId == side.Opponent.Hero.EntityId ? 0 : o.TargetEntityId == side.Own.Hero.EntityId ? 2 : 1).First();
        if (pick.TargetEntityId != 0)
        {
            var illegal = session.ApplyAction(seat, "bad", snapshot.Version, pick.Intent() with { TargetEntityId = int.MaxValue });
            Check(!illegal.Accepted && illegal.Snapshot!.PublicHash == snapshot.PublicHash, "invalid target mutated the game");
        }
        var step = session.ApplyAction(seat, "step-" + i, snapshot.Version, pick.Intent());
        Check(step.Accepted, $"step {i} {pick.Kind} {step.RejectionCode}");
        used.Add(pick.Kind);
        Check(session.BuildSnapshot(1).PublicHash == session.BuildSnapshot(2).PublicHash, "hash mismatch at " + i);
    }
    Check(session.Phase == MatchPhase.Finished && used.Contains(ClientActionKind.PlayCard), "game did not end normally");
    var openings = session.CompletedOpenings();
    Check(openings[1].Order.A.Count == 30 && openings[1].Order.B.Count == 30, "shuffle must precede draws");
    Check(openings.All(o => DeckCommitments.Verify(id, session.Ruleset.RulesetId, o)), "proof mismatch");
    Console.WriteLine($"PASS {mode} v{session.Version} {string.Join(",", used)} receipts={openings.Count}");
}
var emptyDraft = new PresetDto("", "custom", "HERO_08", []);
using (var editor = new DeckDraftEditor(catalog, MatchMode.StandardCasual, new(), emptyDraft))
{
    var pool = editor.Pool().Where(c => c.MaxAllowedInDeck == 2 && !SabberStoneCore.Actions.DeckbuildingRules.HasSideboard(c.Id)
        && !SabberStoneCore.Actions.FabledRules.IsFabled(c.Id) && c[(SabberStoneCore.Enums.GameTag)997] == 0)
        .DistinctBy(c => c.Identity).Take(15).ToArray();
    foreach (var card in pool) { editor.Add(card.Id); editor.Add(card.Id); }
    editor.ValidateForPlay();
    var digest = editor.Preview;
    editor.Move(0, 3);
    Check(editor.Revision == 32 && editor.Preview != digest && editor.Deck.Cards[3] == pool[0].Id, "ordered draft preview");
    editor.Remove(3);
    try { editor.ValidateForPlay(); throw new InvalidOperationException("incomplete playable"); }
    catch (MatchException e) when (e.Code == "deck_must_have_30_cards") { }
    editor.Add(pool[0].Id);
    Check(!catalog.Presets(MatchMode.StandardCasual).Any(d => d.Cards.Order().SequenceEqual(editor.Deck.Cards.Order())),
        "expected custom list");
    var custom = DeckCodes.Decode(MatchMode.StandardCasual, DeckCodes.Encode(MatchMode.StandardCasual, editor.Deck));
    catalog.ValidateDeck(MatchMode.StandardCasual, DeckDraftEditor.Player(custom));
    Console.WriteLine("CUSTOM BUILD PASS");
}

// Regression from the rotating deck run. A nested Adapt choice is a legal, suspended battlecry.
var standard = catalog.Presets(MatchMode.StandardRanked);
PlayerSeatSetup Seat(string id)
{
    var item = standard.Single(d => d.Id == id);
    return new(id, id, item.HeroId, item.Cards, item.Sideboards);
}
// Generation candidates differ between the two versioned pools. Both seeds are required
// to reach the real nested Adapt decision and play through to completion.
long adaptSeed = SabberStoneCore.Model.OfflinePoolPolicy.Load().ActiveMetaId == "black-empire" ? 2737L : -7337584010599297840L;
var nested = new GameSession(Guid.NewGuid(), MatchMode.StandardRanked, RulesetIdentity.Standard,
    adaptSeed, Seat("npc-zee-shaman"), catalog);
nested.Join(Seat("npc-hunter-quest"));
foreach (int n in new[] { 1, 2 })
    Check(nested.ApplyAction(n, "start", 0, new() { Kind = ClientActionKind.Mulligan,
        MulliganEntityIds = [nested.BuildSnapshot(n).PlayerView!.MulliganOffer[0]] }).Accepted, "nested mulligan");
bool sawAdapt = false;
for (int n = 0; n < 400 && nested.Phase != MatchPhase.Finished; n++)
{
    int actor = nested.BuildSnapshot(1).ActiveSeat;
    var snapshot = nested.BuildSnapshot(actor);
    var view = snapshot.PlayerView!;
    if (view.Choices.Any(c => c.CardId.StartsWith("UNG_999t", StringComparison.Ordinal))) sawAdapt = true;
    var pick = snapshot.LegalActions.Where(o => o.Kind != ClientActionKind.Concede)
        .OrderBy(o => o.Kind switch
        {
            ClientActionKind.Choose => 0, ClientActionKind.Attack => 1, ClientActionKind.PlayCard => 2,
            ClientActionKind.HeroPower => 3, ClientActionKind.EndTurn => 9, _ => 5
        }).ThenBy(o => o.TargetEntityId == view.Opponent.Hero.EntityId ? 0 : o.TargetEntityId == view.Own.Hero.EntityId ? 2 : 1).First();
    var reply = nested.ApplyAction(actor, "nested-" + n, snapshot.Version, pick.Intent());
    Check(reply.Accepted, $"nested choice turn {snapshot.Turn} {pick.Kind} {reply.RejectionCode}");
}
Check(sawAdapt && nested.Phase == MatchPhase.Finished, "Adapt regression must reach and complete the nested choice");
// These Wild games reached an end-turn repeat of a generated trial. Exercise the real
// session's clone-on-action boundary, not only the isolated card effect.
var wild = catalog.Presets(MatchMode.WildRanked);
PlayerSeatSetup WildSeat(string deckId, string name)
{
    var deck = wild.Single(d => d.Id == deckId);
    return new(name, name, deck.HeroId, deck.Cards, deck.Sideboards);
}
var archivedTrials = new ArchivedTrialRules(catalog);
foreach (var (seed, boundary) in new[] { (614, 63), (415, 68), (816, 58), (649, 49) })
foreach (var trial in new IRuleFactory[] { archivedTrials, catalog })
{
    var game = new GameSession(Guid.NewGuid(), MatchMode.WildRanked, RulesetIdentity.Wild, seed,
        WildSeat("npc-wild-jade-druid", "A"), trial);
    game.Join(WildSeat("npc-wild-xl-reno-tamsin-warlock", "B"));
    foreach (int player in new[] { 1, 2 })
    {
        var swaps = game.BuildSnapshot(player).PlayerView.MulliganOffer.Take(2).ToArray();
        Check(game.ApplyAction(player, "opening", 0, new() { Kind = ClientActionKind.Mulligan,
            MulliganEntityIds = swaps }).Accepted, "Wild trial opening");
    }
    bool reached = false;
    int trialTurn = -1;
    for (int n = 0; n < 450 && game.Phase != MatchPhase.Finished; n++)
    {
        int actor = game.BuildSnapshot(1).ActiveSeat;
        var state = game.BuildSnapshot(actor);
        var action = SoloStone.Practice.PracticePilot.Choose(state)!.Intent();
        if (action.Kind == ClientActionKind.PlayCard &&
            state.PlayerView.Hand.Any(c => c.EntityId == action.SourceEntityId && c.CardId == "CAP_405tb1"))
            trialTurn = state.Turn;
        // The old trace pins the exact action number. New printing costs can
        // change an earlier transform, so assert the actual trial's end turn.
        if (action.Kind == ClientActionKind.EndTurn && state.Turn == trialTurn &&
            (trial != archivedTrials || state.Version == boundary)) reached = true;
        var result = game.ApplyAction(actor, "step-" + n, state.Version, action);
        Check(result.Accepted, $"Wild trial {seed} v{state.Version} {action.Kind} {result.RejectionCode}");
    }
    Check(reached && game.Phase == MatchPhase.Finished && game.BuildSnapshot(1).EndReason == "game_over",
        $"Wild trial {seed} {trial.Identity(MatchMode.WildRanked).CardDataVersion} must pass its end-turn boundary and finish naturally");
}
Console.WriteLine("PASS four pinned Wild trial repeats and four current deals through the authoritative session");
Console.WriteLine("SERVER_RULES_TESTS PASS");

// Never move a historical end-turn boundary to make a new printing fit.
// Use the same rule engine, policy and seats with the version of the original trace.
sealed class ArchivedTrialRules(RulesetCatalog catalog) : IRuleFactory
{
    private static string Version => SabberStoneCore.Model.OfflinePoolPolicy.Load().ActiveMetaId == "black-empire"
        ? "black-empire-37.2-wild-v4" : "violet-hold-2026-09-wild-v4";
    public RulesetIdentity Identity(MatchMode mode) => catalog.Identity(mode) with { CardDataVersion = Version };
    public void ValidateDeck(MatchMode mode, PlayerSeatSetup player) => catalog.ValidateDeck(mode, player);
    public void CheckBans(MatchMode mode, RoomRulesDto rules, PlayerSeatSetup player) => catalog.CheckBans(mode, rules, player);
    public IRuleEngine Create(MatchMode mode, long seed, PlayerSeatSetup first, PlayerSeatSetup second) =>
        new SabberStoneRuleEngine(RulesetCatalog.Format(mode) with { DataVersion = Version }, seed, first, second);
}
