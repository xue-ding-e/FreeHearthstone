using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using L = LocationProofs;

// VAC_334 Knickknack Shack: Draw a card. If you play it this turn, reopen this.
internal static class KnickknackShackProof
{
    private const string Shack = "VAC_334";

    internal static void Run()
    {
        var failures = new List<string>();
        void Case(string name, Action proof)
        {
            try { proof(); }
            catch (Exception e) { failures.Add(name + ": " + e.GetType().Name + ": " + e.Message); }
        }
        Case("metadata", Metadata);
        Case("initial activation", InitialActivation);
        Case("other card vs drawn card", OtherCardVersusDrawnCard);
        Case("repeated activations", RepeatedActivations);
        Case("not played this turn", NotPlayedThisTurn);
        Case("empty deck fatigue", EmptyDeckFatigue);
        Case("hand overflow burn", HandOverflowBurn);
        Case("copy", CopyOfDrawnCard);
        Case("decision card", DrawnDecisionCard);
        Case("transformed away", TransformedAway);
        Case("given to opponent", GivenToOpponent);
        Case("destroyed before play", DestroyedBeforePlay);
        Case("final charge", FinalCharge);
        Case("two locations", TwoLocationsStayIndependent);
        Case("multiple pending draws", MultiplePendingDraws);
        Case("clone and snapshot", CloneAndSnapshot);
        L.Check(failures.Count == 0, string.Join("\n", failures));
        Console.WriteLine("PASS Knickknack Shack (VAC_334): draw/cooldown/reopen on drawn card only, other card/copy/transformed/gifted/opponent ignored, Discover choice then reopen, later-turn and fatigue/burn no reopen, no-op after destroy/final charge, repeated + pending activations, two locations, clone/snapshot");
    }

    private static void Metadata()
    {
        var card = Cards.FromId(Shack);
        L.Check(card != null && card.AssetId == 107762 && card.Id == Shack, "VAC_334 dbf 107762");
        L.Check(card.Type == CardType.LOCATION && card.Class == CardClass.ROGUE && card.Set == (CardSet)1905, "Rogue Perils in Paradise location");
        L.Check(card.Cost == 3 && card.Health == 4 && card.Collectible, "cost 3, 4 durability, collectible");
        L.Check(card.Implemented && card.ExcludeFromLegacyRandomPools, "implemented and out of legacy random pools");
        L.Check(card.Power?.LocationActivation?.Task != null && card.Power.Trigger?.Type == TriggerType.AFTER_PLAY_CARD &&
            card.Power.Trigger.TriggerSource == TriggerSource.FRIENDLY, "activation and friendly after-play trigger registered");
        L.Check(EffectModules.ByDbfId.TryGetValue(107762, out var module) && module == Shack, "effect module registered by DBF");
        L.Check(WildCatalog.IsConstructed(Shack) && !OfflinePoolPolicy.Load().IsStandard(card), "Wild-constructed, not Standard");
    }

    private static void InitialActivation()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        L.Check(location.Zone == p.BoardZone && p.BoardZone.GetLocations().Length == 1 && location.Card.Type == CardType.LOCATION, "location on board, not a minion");
        L.Check(location[GameTag.HEALTH] == 4 && location[GameTag.DAMAGE] == 0 && location.Durability == 4, "enters with 4 durability");
        L.Check(!location.IsExhausted && location[GameTag.EXHAUSTED] == 0 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0, "ready on play");
        L.Check(location.ActivatedTrigger?.Type == TriggerType.AFTER_PLAY_CARD && location.ActivatedTrigger.IsActive, "trigger activated when location enters play");
        L.Check(LocationRules.CanActivate(p, location, null) && HasActivationOption(p, location), "can activate on controller's turn with cooldown 0");
        var drawn = Top(p, "CS2_231");
        int hand = p.HandZone.Count;
        Activate(game, location);
        L.Check(p.HandZone.Contains(drawn) && p.HandZone.Count == hand + 1 && p.DeckZone.Count == 0, "drew the known top card");
        L.Check(location[GameTag.DAMAGE] == 1 && location.Durability == 3 && location.IsExhausted && location[GameTag.EXHAUSTED] == 1 &&
            location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "exhausted and on normal cooldown after activation");
        L.Check(!LocationRules.CanActivate(p, location, null) && !HasActivationOption(p, location), "closed location is not offered");
        L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { drawn.Id }) && location.Location.ReopenTurns.SequenceEqual(new[] { game.Turn }) &&
            location.Location.ReopenAssets.SequenceEqual(new[] { drawn.Card.AssetId }), "watch records the drawn entity, turn and printed card");
    }

    private static void OtherCardVersusDrawnCard()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "CS2_231");
        Activate(game, location);
        var other = Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.HandZone);
        L.Check(game.Process(PlayCardTask.Any(p, other)), "play another card");
        L.Check(other.Zone == p.GraveyardZone && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 &&
            !LocationRules.CanActivate(p, location, null), "playing another card does not reopen");
        L.Check(TriggerBlocks(game, location) == 0, "other card raises no trigger block for the location");
        L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { drawn.Id }), "other card leaves the watch pending");
        L.Check(game.Process(PlayCardTask.Any(p, drawn)), "play the drawn card this turn");
        L.Check(drawn.Zone == p.BoardZone, "drawn minion was played");
        L.Check(!location.IsExhausted && location[GameTag.EXHAUSTED] == 0 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            location.Durability == 3 && location.Zone == p.BoardZone, "drawn card reopens without restoring durability");
        L.Check(LocationRules.CanActivate(p, location, null) && HasActivationOption(p, location), "reopened location can be activated again this turn");
        L.Check(TriggerBlocks(game, location) == 1, "exactly one trigger block reopens");
        var changes = game.PowerHistory.Last.OfType<PowerHistoryTagChange>().Where(t => t.EntityId == location.Id).ToArray();
        L.Check(changes.Any(t => t.Tag == GameTag.EXHAUSTED && t.Value == 0) &&
            changes.Any(t => t.Tag == GameTag.LOCATION_ACTION_COOLDOWN && t.Value == 0), "reopen publishes EXHAUSTED=0 and LOCATION_ACTION_COOLDOWN=0");
        L.Check(location.Location.ReopenCardIds.Count == 0, "watch is consumed by the reopen");
    }

    private static void RepeatedActivations()
    {
        var game = L.Game(); var p = game.Player1; p.BaseMana = 20; p.UsedMana = 0;
        var location = L.Play(p, Shack);
        var wisp = Top(p, "CS2_231");
        Activate(game, location);
        L.Check(p.HandZone.Contains(wisp) && location.IsExhausted, "first draw closes the location");
        L.Check(game.Process(PlayCardTask.Any(p, wisp)), "play first drawn card");
        L.Check(wisp.Zone == p.BoardZone && !location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0, "first drawn card reopens");
        var yeti = Top(p, "CS2_182");
        Activate(game, location);
        L.Check(p.HandZone.Contains(yeti) && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 && location.Durability == 2, "second activation closes again with normal cooldown");
        L.Check(Generic.ReturnToHandBlock(p, (Minion)wisp) && wisp.Zone == p.HandZone, "bounce the already-used drawn card");
        L.Check(game.Process(PlayCardTask.Any(p, wisp)), "replay the already-used card");
        L.Check(wisp.Zone == p.BoardZone && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 &&
            !LocationRules.CanActivate(p, location, null), "a card reopens only once; replaying it does not reopen again");
        L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { yeti.Id }), "only the second activation's drawn card remains watched");
        L.Check(game.Process(PlayCardTask.Any(p, yeti)), "play second drawn card");
        L.Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && location.Durability == 2, "second drawn card reopens");
        var axe = Top(p, "CS2_106");
        Activate(game, location);
        L.Check(p.HandZone.Contains(axe) && location.IsExhausted && location.Durability == 1, "third activation spends another charge and does not retire yet");
        L.Check(game.Process(PlayCardTask.Any(p, axe)), "play third drawn weapon");
        L.Check(p.Hero.Weapon == axe && !location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && location.Durability == 1, "third drawn card reopens the last-charge location");
        L.Check(location.Location.ReopenCardIds.Count == 0 && location.Location.ReopenTurns.Count == 0 && location.Location.ReopenAssets.Count == 0, "all watches consumed");
    }

    private static void NotPlayedThisTurn()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "CS2_231");
        Activate(game, location);
        L.Check(p.HandZone.Contains(drawn) && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "drawn card kept in hand; location closed");
        L.End(game);
        L.Check(game.CurrentPlayer == p.Opponent && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "opponent turn keeps cooldown");
        var opponentCard = Entity.FromCard(p.Opponent, Cards.FromId("CS2_231"), zone: p.Opponent.HandZone);
        p.Opponent.BaseMana = 10; p.Opponent.UsedMana = 0;
        L.Check(game.Process(PlayCardTask.Any(p.Opponent, opponentCard)), "opponent plays a same-named card");
        L.Check(opponentCard.Zone == p.Opponent.BoardZone && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 &&
            location.Location.ReopenCardIds.SequenceEqual(new[] { drawn.Id }), "opponent's same-named card neither reopens nor consumes the watch");
        L.End(game);
        L.Check(game.CurrentPlayer == p && location.IsExhausted && location[GameTag.EXHAUSTED] == 1 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            !LocationRules.CanActivate(p, location, null) && !HasActivationOption(p, location), "next owner turn is ajar (cooldown cleared, still exhausted) as normal");
        L.Check(game.Process(PlayCardTask.Any(p, drawn)), "play the old drawn card on a later turn");
        L.Check(drawn.Zone == p.BoardZone && location.IsExhausted && location[GameTag.EXHAUSTED] == 1 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            !LocationRules.CanActivate(p, location, null), "later-turn play does not reopen");
        L.Check(TriggerBlocks(game, location) == 0, "later-turn play raises no trigger block");
        L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { drawn.Id }), "expired watch does not reopen or get consumed as a current-turn match");
        L.End(game); L.End(game);
        L.Check(game.CurrentPlayer == p && !location.IsExhausted && location[GameTag.EXHAUSTED] == 0 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            LocationRules.CanActivate(p, location, null) && HasActivationOption(p, location), "location opens on the normal schedule after the skipped turn");
    }

    private static void EmptyDeckFatigue()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        int health = p.Hero.Health, fatigue = p.Hero.Fatigue, hand = p.HandZone.Count;
        Activate(game, location);
        L.Check(p.DeckZone.Count == 0 && p.HandZone.Count == hand, "no card drawn from the empty deck");
        L.Check(p.Hero.Health == health - 1 && p.Hero.Fatigue == fatigue + 1, "empty deck draw deals fatigue damage");
        L.Check(location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 && location.Location.ReopenCardIds.Count == 0, "fatigue draw watches nothing and leaves normal cooldown");
        L.Check(!LocationRules.CanActivate(p, location, null), "empty-deck activation does not reopen");
        var other = Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.HandZone);
        L.Check(game.Process(PlayCardTask.Any(p, other)), "play a card after the fatigue activation");
        L.Check(location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "no reopen without a drawn card");
        L.End(game); L.End(game);
        L.Check(game.CurrentPlayer == p && location.IsExhausted && location[GameTag.EXHAUSTED] == 1 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            !LocationRules.CanActivate(p, location, null), "ajar as normal on the next owner turn");
        L.End(game); L.End(game);
        L.Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(p, location, null), "normal recovery unaffected");
    }

    private static void HandOverflowBurn()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var burned = Top(p, "CS2_182");
        while (!p.HandZone.IsFull) Entity.FromCard(p, Cards.FromId("CS2_231"), zone: p.HandZone);
        int hand = p.HandZone.Count;
        Activate(game, location);
        L.Check(p.HandZone.Count == hand && !p.HandZone.Contains(burned) && burned.Zone.Type == Zone.GRAVEYARD, "full hand burns the top card");
        L.Check(location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 && location.Location.ReopenCardIds.Count == 0, "burned card is not watched; no reopen on overflow");
        var playable = p.HandZone.First(c => c.Card.Id == "CS2_231");
        L.Check(game.Process(PlayCardTask.Any(p, playable)), "play a hand card after overflow");
        L.Check(playable.Zone == p.BoardZone && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "burn does not reopen on another card");
    }

    private static void CopyOfDrawnCard()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "CS2_231");
        Activate(game, location);
        var copy = Generic.Copy(p, location, drawn, Zone.HAND);
        L.Check(copy != null && copy.Id != drawn.Id && p.HandZone.Contains(copy) && p.HandZone.Contains(drawn), "copy of the drawn card in hand");
        L.Check(game.Process(PlayCardTask.Any(p, copy)), "play the copy");
        L.Check(copy.Zone == p.BoardZone && location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 &&
            !LocationRules.CanActivate(p, location, null), "copy does not reopen");
        L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { drawn.Id }), "copy does not consume the watch or become it");
        L.Check(game.Process(PlayCardTask.Any(p, drawn)), "play the actual drawn card");
        L.Check(drawn.Zone == p.BoardZone && !location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            LocationRules.CanActivate(p, location, null), "actual drawn card still reopens");
    }

    private static void DrawnDecisionCard()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "LOE_029");
        Activate(game, location);
        L.Check(p.HandZone.Contains(drawn) && location.IsExhausted, "Discover minion drawn; location closed");
        L.Check(game.Process(PlayCardTask.Any(p, drawn)), "play drawn Discover minion");
        for (int guard = 0; p.Choice != null && guard < 10; guard++) B16AutoplayProof.Answer(game);
        L.Check(drawn.Zone == p.BoardZone && p.Choice == null, "Discover battlecry choice resolved");
        L.Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(p, location, null),
            "drawn decision card reopens the location once its choice resolves");
    }

    private static void TransformedAway()
    {
        foreach (var (replacement, label) in new[] { ("CS2_182", "same-type"), ("GAME_005", "cross-type") })
        {
            var game = L.Game(); var p = game.Player1;
            var location = L.Play(p, Shack);
            var drawn = Top(p, "CS2_231");
            Activate(game, location);
            var changed = Generic.ChangeEntityBlock(p, drawn, Cards.FromId(replacement), true);
            L.Check(changed.Card.Id == replacement && p.HandZone.Contains(changed), label + " transform in hand");
            L.Check(game.Process(PlayCardTask.Any(p, changed)), label + " play transformed card");
            L.Check(changed.Zone == p.BoardZone || changed.Zone == p.GraveyardZone, label + " transformed card resolved");
            L.Check(location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 && !LocationRules.CanActivate(p, location, null),
                label + " transformed card does not reopen");
            L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { drawn.Id }), label + " watch is not consumed by the transformed card");
        }
    }

    private static void GivenToOpponent()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "CS2_231");
        Activate(game, location);
        SwapRules.TransferHandCard(drawn, p.Opponent, location);
        L.Check(drawn.Controller == p.Opponent && drawn.Zone == p.Opponent.HandZone && !p.HandZone.Contains(drawn), "drawn card given to the opponent");
        var other = Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.HandZone);
        L.Check(game.Process(PlayCardTask.Any(p, other)), "owner plays another card");
        L.Check(location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "gifted card cannot be played by its old owner; no reopen");
        L.End(game);
        L.Check(game.CurrentPlayer == p.Opponent, "opponent's turn");
        p.Opponent.BaseMana = 10; p.Opponent.UsedMana = 0;
        L.Check(game.Process(PlayCardTask.Any(p.Opponent, drawn)), "opponent plays the gifted drawn card");
        L.Check(drawn.Zone == p.Opponent.BoardZone && location.Zone == p.BoardZone && location.IsExhausted &&
            location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 && !LocationRules.CanActivate(p, location, null), "opponent playing it on their turn does not reopen");
        L.End(game);
        L.Check(game.CurrentPlayer == p && location.IsExhausted && location[GameTag.EXHAUSTED] == 1 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            !LocationRules.CanActivate(p, location, null), "owner's next turn is ajar as normal");
    }

    private static void DestroyedBeforePlay()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "CS2_231");
        Activate(game, location);
        L.Check(location.ActivatedTrigger != null, "trigger active while the drawn card is pending");
        location.Destroy(); game.DeathProcessingAndAuraUpdate();
        L.Check(location.Zone == p.GraveyardZone && location.ActivatedTrigger == null && p.BoardZone.GetLocations().Length == 0, "destroyed location unsubscribes and leaves play");
        L.Check(game.Process(PlayCardTask.Any(p, drawn)), "play the drawn card after the location is destroyed");
        L.Check(drawn.Zone == p.BoardZone && p.BoardZone.GetLocations().Length == 0 && location.Zone == p.GraveyardZone &&
            location.ActivatedTrigger == null, "destroyed location stays gone: no reopen, no crash, no resurrection");
        L.Check(TriggerBlocks(game, location) == 0, "removed location raises no trigger block");
        L.End(game); L.End(game);
        L.Check(p.BoardZone.GetLocations().Length == 0 && location.Zone == p.GraveyardZone, "no location returns on later turns");
    }

    private static void FinalCharge()
    {
        var game = L.Game(); var p = game.Player1;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "CS2_231");
        location[GameTag.DAMAGE] = location[GameTag.HEALTH] - 1;
        L.Check(location.Durability == 1, "one durability left");
        Activate(game, location);
        L.Check(p.HandZone.Contains(drawn), "final charge still draws the card");
        L.Check(location.Zone == p.GraveyardZone && p.BoardZone.GetLocations().Length == 0 && location.ActivatedTrigger == null, "final charge retires the location");
        L.Check(!LocationRules.CanActivate(p, location, null), "retired location cannot be activated");
        L.Check(game.Process(PlayCardTask.Any(p, drawn)), "play the card drawn on the final charge");
        L.Check(drawn.Zone == p.BoardZone && p.BoardZone.GetLocations().Length == 0 && location.Zone == p.GraveyardZone, "playing it does not resurrect or reopen the retired location");
        L.End(game); L.End(game);
        L.Check(p.BoardZone.GetLocations().Length == 0, "still no location on later turns");
    }

    private static void TwoLocationsStayIndependent()
    {
        var game = L.Game(); var p = game.Player1; p.BaseMana = 20; p.UsedMana = 0;
        var first = L.Play(p, Shack, 0);
        var second = L.Play(p, Shack, 1);
        L.Check(p.BoardZone.GetLocations().Length == 2 && first.ActivatedTrigger != null && second.ActivatedTrigger != null, "two Shacks on board with active triggers");
        var wisp = Top(p, "CS2_231");
        Activate(game, first);
        L.Check(p.HandZone.Contains(wisp) && first.IsExhausted && !second.IsExhausted && second[GameTag.LOCATION_ACTION_COOLDOWN] == 0, "first draws; second untouched");
        var yeti = Top(p, "CS2_182");
        Activate(game, second);
        L.Check(p.HandZone.Contains(yeti) && first.IsExhausted && second.IsExhausted, "second draws; first remains closed");
        L.Check(game.Process(PlayCardTask.Any(p, wisp)), "play the first location's drawn card");
        L.Check(!first.IsExhausted && first[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && second.IsExhausted &&
            second[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "only the location that drew the played card reopens");
        L.Check(TriggerBlocks(game, first) == 1 && TriggerBlocks(game, second) == 0, "only the matching location raises a trigger block");
        L.Check(game.Process(PlayCardTask.Any(p, yeti)), "play the second location's drawn card");
        L.Check(!second.IsExhausted && second[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && first.Location.ReopenCardIds.Count == 0 &&
            second.Location.ReopenCardIds.Count == 0, "second location reopens for its own drawn card; watches independent");
    }

    private static void MultiplePendingDraws()
    {
        var game = L.Game(); var p = game.Player1; p.BaseMana = 20; p.UsedMana = 0;
        var location = L.Play(p, Shack);
        var first = Top(p, "CS2_231");
        Activate(game, location);
        LocationRules.Reopen(location);
        L.Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(p, location, null), "external reopen makes the location available again");
        var second = Top(p, "CS2_182");
        Activate(game, location);
        L.Check(p.HandZone.Contains(first) && p.HandZone.Contains(second) && location.IsExhausted && location.Durability == 2, "both drawn cards pending while the location is closed");
        L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { first.Id, second.Id }), "both activations' draws are watched");
        L.Check(game.Process(PlayCardTask.Any(p, first)), "play the first activation's drawn card");
        L.Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            location.Location.ReopenCardIds.SequenceEqual(new[] { second.Id }), "first watch reopens and is consumed; second stays watched");
        var third = Top(p, "CS2_106");
        Activate(game, location);
        L.Check(p.HandZone.Contains(third) && location.IsExhausted && location.Durability == 1, "third activation closes the location again");
        L.Check(location.Location.ReopenCardIds.SequenceEqual(new[] { second.Id, third.Id }), "second and third draws are watched");
        L.Check(game.Process(PlayCardTask.Any(p, second)), "play the second activation's drawn card");
        L.Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 &&
            location.Location.ReopenCardIds.SequenceEqual(new[] { third.Id }), "second watch reopens and leaves the third pending");
        L.Check(game.Process(PlayCardTask.Any(p, third)), "play the third activation's drawn card");
        L.Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && location.Location.ReopenCardIds.Count == 0,
            "third watch reopens and all watches are consumed");
    }

    private static void CloneAndSnapshot()
    {
        var game = L.Game(); var p = game.Player1; p.BaseMana = 20; p.UsedMana = 0;
        var location = L.Play(p, Shack);
        var drawn = Top(p, "CS2_231");
        Activate(game, location);
        byte[] bytes = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(bytes);
        var clone = game.CloneExact(history: true);
        L.Check(bytes.SequenceEqual(restored.SaveSnapshot()), "snapshot round-trip is stable with a pending watch");
        L.Check(!ReferenceEquals(((BoardObject)restored.IdEntityDic[location.Id]).Location, location.Location) &&
            !ReferenceEquals(((BoardObject)clone.IdEntityDic[location.Id]).Location, location.Location), "clone/restore keep independent location state");
        foreach (var fork in new[] { game, restored, clone })
        {
            var fp = fork.Player1;
            var fl = (BoardObject)fork.IdEntityDic[location.Id];
            var fd = (IPlayable)fork.IdEntityDic[drawn.Id];
            L.Check(fl.Location.ReopenCardIds.SequenceEqual(new[] { drawn.Id }) && fl.Location.ReopenTurns.SequenceEqual(new[] { game.Turn }) &&
                fl.Location.ReopenAssets.SequenceEqual(new[] { drawn.Card.AssetId }), "watch survives clone/snapshot");
            L.Check(fork.Process(PlayCardTask.Any(fp, fd)), "play drawn card in fork");
            L.Check(fd.Zone == fp.BoardZone && !fl.IsExhausted && fl[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(fp, fl, null),
                "drawn card reopens in clone/restored/source fork");
        }
    }

    private static bool HasActivationOption(Controller controller, BoardObject location) =>
        controller.Options().OfType<ActivateLocationTask>().Any(t => t.Source == location);

    private static void Activate(Game game, BoardObject location)
    {
        var option = location.Controller.Options().OfType<ActivateLocationTask>().FirstOrDefault(t => t.Source == location);
        L.Check(option != null, "location activation option offered");
        L.Check(game.Process(option), "location activation resolves");
    }

    private static IPlayable Top(Controller controller, string id)
    {
        foreach (var old in controller.DeckZone.ToArray()) controller.DeckZone.Remove(old);
        return Entity.FromCard(controller, Cards.FromId(id), zone: controller.DeckZone);
    }

    private static int TriggerBlocks(Game game, BoardObject location) =>
        game.PowerHistory.Last.OfType<PowerHistoryBlockStart>().Count(b => b.BlockType == BlockType.TRIGGER && b.Source == location.Id);
}
