using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

// Starship through the authoritative server rules (SabberStoneRuleEngine): the new ClientActionKind.LaunchStarship
// legal action, the decision-boundary launch paying 5 mana, the public "starship_launch" event, SC_405's launch
// trigger, SC_412 -> SC_412t transform in hand, and rejection of a 4-mana, forged, opponent or replayed launch.
// Engine-level runtime behaviour lives in tests/engine-proof/StarshipBatchProof.cs.
internal static class StarshipRulesProof
{
    private const string Paladin = "HERO_04", Mage = "HERO_08";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Reject(Action action, string code, string message)
    {
        try { action(); }
        catch (MatchException error) when (error.Code == code) { return; }
        catch (MatchException error) { throw new InvalidOperationException(message + ": got " + error.Code); }
        throw new InvalidOperationException(message + ": accepted");
    }

    // A Wild game at Player1's first MainAction turn with a waiting 1/1 Starship (from SC_405), one other friendly
    // Yeti on board, a base SC_412 Hellion in hand and the requested mana. Everything is set up through ordinary engine
    // actions (mulligan, play SC_405, destroy it) so the state is a real decision boundary for the server rule engine.
    private static (Game Game, PlayerSeatSetup[] Seats) Fixture(int mana)
    {
        var seats = new[]
        {
            new PlayerSeatSetup("a", "A", Paladin, Enumerable.Repeat("CS2_182", 30).ToArray(), null),
            new PlayerSeatSetup("b", "B", Mage, Enumerable.Repeat("CS2_120", 30).ToArray(), null),
        };
        var (game, _) = SabberStoneRuleEngine.Start(RulesetCatalog.Format(MatchMode.WildRanked), 4242, seats[0], seats[1]);
        if (game.Player1.Choice != null || game.Player2.Choice != null)
        {
            if (game.Player1.Choice != null) game.Process(ChooseTask.Mulligan(game.Player1, new List<int>()));
            if (game.Player2.Choice != null) game.Process(ChooseTask.Mulligan(game.Player2, new List<int>()));
            game.MainBegin();
        }
        foreach (var p in new[] { game.Player1, game.Player2 })
            foreach (var c in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(c));

        Controller p1 = game.Player1;
        p1.BaseMana = 10; p1.UsedMana = 0; p1.TemporaryMana = 0;
        var capacitor = Entity.FromCard(p1, Cards.FromId("SC_405"));
        p1.HandZone.Add(capacitor);
        var play = p1.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, capacitor) && t.ActionTarget == null);
        Check(play != null && game.Process(play), "fixture: SC_405 played");
        capacitor.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(StarshipRules.IsBuilding(p1), "fixture: SC_405 death left a waiting Starship");
        var ally = (Minion)Entity.FromCard(p1, Cards.FromId("CS2_182"), new Dictionary<GameTag, int> { [GameTag.ZONE] = (int)Zone.PLAY });
        p1.BoardZone.Add(ally);
        game.DeathProcessingAndAuraUpdate();
        p1.HandZone.Add(Entity.FromCard(p1, Cards.FromId("SC_412")));
        p1.BaseMana = mana; p1.UsedMana = 0; p1.TemporaryMana = 0;
        Check(game.Player1.HandZone.Any(c => c.Card.Id == "SC_412"), "fixture: base SC_412 in hand before the launch");
        return (game, seats);
    }

    internal static void Run(RulesetCatalog catalog)
    {
        // ---- 8 mana: the launch is offered as a first-class legal action and resolves at the decision boundary.
        var (game, seats) = Fixture(8);
        Controller p1 = game.Player1;
        var perm = StarshipRules.WaitingStarship(p1);
        Check(perm != null && perm.Card.Id == "SC_999t" && StarshipRules.IsPermanent(perm) && perm.AttackDamage == 1, "fixture: waiting 1/1 Battlecruiser");
        var engine = new SabberStoneRuleEngine(game, seats);
        Check(engine.Phase == MatchPhase.MainTurn && engine.ActiveSeat == 1, "server engine is at Player1's MainTurn");
        var view = engine.View(1);
        var launch = view.Actions.SingleOrDefault(a => a.Kind == ClientActionKind.LaunchStarship);
        Check(launch != null && launch.SourceEntityId == perm.Id && launch.TargetEntityId == 0 && launch.Position == 0,
            "View(1) exposes exactly one LaunchStarship action bound to the waiting Permanent");
        Check(view.Actions.Count(a => a.Kind == ClientActionKind.LaunchStarship) == 1, "one atomic launch action");
        Check(!engine.View(2).Actions.Any(a => a.Kind == ClientActionKind.LaunchStarship), "the opponent is not offered our launch");
        Reject(() => engine.Advance(2, launch.Intent()), "illegal_action", "opponent launch rejected");
        Reject(() => engine.Advance(1, launch.Intent() with { SourceEntityId = 999999 }), "illegal_action", "forged launch source rejected");
        Reject(() => engine.Advance(1, launch.Intent() with { Position = 1 }), "illegal_action", "forged launch position rejected");
        Check(game.Player1.UsedMana == 0 && StarshipRules.LaunchCount(p1) == 0 && StarshipRules.IsBuilding(p1),
            "rejected launch attempts leave the authoritative game untouched");

        var step = engine.Advance(1, launch.Intent());
        Check(step.Events.Any(e => e.Kind == "starship_launch" && e.Seat == 1 && e.SourceEntityId == perm.Id),
            "public event 'starship_launch' names the acting seat and the waiting Permanent");
        var next = (SabberStoneRuleEngine)step.Next;
        var after = next.PuzzleState;
        var ap1 = after.Player1;
        Check(ap1.UsedMana == 5 && ap1.RemainingMana == 3, "launch paid exactly 5 mana (8 -> 3)");
        Check(StarshipRules.LaunchCount(ap1) == 1 && StarshipRules.LaunchedThisGame(ap1) && !StarshipRules.IsBuilding(ap1) &&
            StarshipRules.WaitingStarship(ap1) == null, "launch history recorded and the waiting Starship consumed");
        var starship = after.IdEntityDic[perm.Id] as Minion;
        Check(starship != null && ReferenceEquals(starship, after.IdEntityDic[perm.Id]) && starship.Card.Id == "SC_999t" &&
            StarshipRules.IsLaunchedStarship(starship) && !StarshipRules.IsPermanent(starship) && !starship.Untouchable &&
            starship.Zone == ap1.BoardZone, "the Permanent became the launched Battlecruiser minion in place");
        Check(starship.AttackDamage == 2 && starship.BaseHealth == 2, "SC_405 launch trigger adds +1/+1 for the one other friendly Yeti (1/1 -> 2/2)");
        Check(ap1.HandZone.Any(c => c.Card.Id == "SC_412t") && ap1.HandZone.All(c => c.Card.Id != "SC_412"),
            "SC_412 transformed into SC_412t in hand once the controller launched a Starship this game");
        Check(after.Player2.HandZone.All(c => c.Card.Id != "SC_412t"), "the enemy hand is not touched by our Hellion transform");

        // The served view after the launch no longer offers a launch, and replaying the old action is rejected.
        Check(next.View(1).Actions.All(a => a.Kind != ClientActionKind.LaunchStarship), "no launch action after the launch");
        Check(next.View(1).Actions.Any(a => a.Kind == ClientActionKind.EndTurn), "EndTurn remains available after the launch");
        // 3 mana is left and Hellbat costs 4: the transformed card is not yet playable, so the hand is not offered as a play.
        Check(next.View(1).Actions.All(a => a.Kind != ClientActionKind.PlayCard), "3 mana left: the 4-mana Hellbat is not playable yet");
        Reject(() => next.Advance(1, launch.Intent()), "illegal_action", "replayed launch rejected");
        Check(ap1.UsedMana == 5 && StarshipRules.LaunchCount(ap1) == 1, "replayed launch spent no extra mana or launch count");

        // ---- 4 mana: the launch is not a legal action and cannot be forced.
        var (shortGame, shortSeats) = Fixture(4);
        var shortEngine = new SabberStoneRuleEngine(shortGame, shortSeats);
        var shortPerm = StarshipRules.WaitingStarship(shortGame.Player1);
        Check(shortPerm != null && StarshipRules.IsBuilding(shortGame.Player1), "fixture: waiting Starship at 4 mana");
        Check(shortEngine.View(1).Actions.All(a => a.Kind != ClientActionKind.LaunchStarship), "4 mana: LaunchStarship is not a legal action");
        Reject(() => shortEngine.Advance(1, new ClientActionDto { Kind = ClientActionKind.LaunchStarship, SourceEntityId = shortPerm.Id }),
            "illegal_action", "4-mana launch rejected");
        Check(shortGame.Player1.UsedMana == 0 && StarshipRules.LaunchCount(shortGame.Player1) == 0 &&
            StarshipRules.IsBuilding(shortGame.Player1) && shortGame.Player1.HandZone.Any(c => c.Card.Id == "SC_412"),
            "rejected 4-mana launch left the game, hand and launch history unchanged");

        Console.WriteLine("PASS starship-rules: server legal action + public 'starship_launch' event, decision-boundary launch paying 5 mana, SC_405 launch trigger, SC_412 transform in hand, stale/forged/opponent/4-mana rejections");
    }
}
