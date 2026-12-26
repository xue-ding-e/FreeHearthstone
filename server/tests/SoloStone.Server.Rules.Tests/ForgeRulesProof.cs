using SabberStoneCore.Enums;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

// Authoritative-server proof for Forge and YOG_502 清理污染: a real validated Wild Warrior deck whose
// opening hand holds Sanitize, driven only through public legal actions and snapshots. Checks the Forge
// option is offered only with >=2 Mana, the action pays 2 Mana and transforms the same hand entity in
// place, keeps the opponent's view hidden (public 'forge' event with no source/card id), rejects stale,
// wrong-target and repeat submissions and lets the forged YOG_502t be cast from hand for its Armor effect.
internal static class ForgeRulesProof
{
    private const string Sanitize = "YOG_502";
    private const string ForgedSanitize = "YOG_502t";

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("forge-rules: " + message);
    }

    public static void Run(RulesetCatalog catalog)
    {
        const MatchMode mode = MatchMode.WildRanked;
        var bodies = RulesetCatalog.CardPool(mode, "HERO_01", new())
            .Where(c => c.Class == CardClass.NEUTRAL && c.Type == CardType.MINION
                && c.Id.StartsWith("CS2_", StringComparison.Ordinal) && c.MaxAllowedInDeck >= 2 && c.Cost <= 4)
            .OrderBy(c => c.Cost).ThenBy(c => c.Id, StringComparer.Ordinal).Take(14).ToArray();
        Check(bodies.Length == 14, "fixture needs 14 distinct Wild-legal neutral CS2 minions, found " + bodies.Length);
        var deck = bodies.SelectMany(c => new[] { c.Id, c.Id }).Concat(new[] { Sanitize, Sanitize }).ToArray();
        Check(deck.Length == 30 && deck.Count(id => id == Sanitize) == 2, "30-card Wild Warrior deck with two YOG_502");
        var warriorA = new PlayerSeatSetup("forge-a", "Forge A", "HERO_01", deck);
        var warriorB = new PlayerSeatSetup("forge-b", "Forge B", "HERO_01", deck);
        catalog.ValidateDeck(mode, warriorA);
        catalog.ValidateDeck(mode, warriorB);

        // Find a deterministic seed whose first active seat keeps a YOG_502 in its opening hand.
        long foundSeed = 0;
        int seat = 0, handIndex = -1, sanitizeId = 0;
        for (long seed = 1; seed <= 300 && foundSeed == 0; seed++)
        {
            var probe = new GameSession(Guid.NewGuid(), mode, RulesetIdentity.Wild, seed, warriorA, catalog);
            probe.Join(warriorB);
            var m1 = probe.ApplyAction(1, "m", 0, new ClientActionDto { Kind = ClientActionKind.Mulligan });
            var m2 = probe.ApplyAction(2, "m", 0, new ClientActionDto { Kind = ClientActionKind.Mulligan });
            if (!m1.Accepted || !m2.Accepted) continue;
            int active = probe.BuildSnapshot(1).ActiveSeat;
            var hand = probe.BuildSnapshot(active).PlayerView.Hand;
            int index = hand.ToList().FindIndex(c => c.CardId == Sanitize);
            if (index < 0) continue;
            foundSeed = seed; seat = active; handIndex = index; sanitizeId = hand[index].EntityId;
        }
        Check(foundSeed != 0, "found a Wild seed with YOG_502 in the first active hand");

        var dir = Directory.CreateTempSubdirectory("forge-rules-");
        try
        {
            var record = new MatchJournal(dir.FullName);
            var session = new GameSession(Guid.NewGuid(), mode, RulesetIdentity.Wild, foundSeed, warriorA, catalog, record);
            session.Join(warriorB);
            int other = 3 - seat;
            int request = 0;
            StateSnapshotDto Snap(int who) => session.BuildSnapshot(who);
            ActionResult Submit(int who, ClientActionDto action)
            {
                var view = Snap(who);
                return session.ApplyAction(who, "forge-" + (++request), view.Version, action);
            }
            ActionResult Act(int who, ClientActionKind kind, int source = 0, int target = 0)
            {
                var view = Snap(who);
                var allowed = view.LegalActions.FirstOrDefault(a => a.Kind == kind
                    && (source == 0 || a.SourceEntityId == source) && (target == 0 || a.TargetEntityId == target));
                Check(allowed != null, $"missing legal {kind} for seat {who} at v{view.Version} phase={view.Phase} mana={view.PlayerView?.Own.Mana} actions={string.Join(",", view.LegalActions.Select(a => a.Kind + ":" + a.SourceEntityId))}");
                var reply = session.ApplyAction(who, "forge-" + (++request), view.Version, allowed.Intent());
                Check(reply.Accepted && !reply.Duplicate, $"action {kind} rejected: {reply.RejectionCode}");
                return reply;
            }
            void Pass(int who) => Act(who, ClientActionKind.EndTurn);

            var mg1 = session.ApplyAction(1, "keep-1", 0, new ClientActionDto { Kind = ClientActionKind.Mulligan });
            var mg2 = session.ApplyAction(2, "keep-2", 0, new ClientActionDto { Kind = ClientActionKind.Mulligan });
            Check(mg1.Accepted && mg2.Accepted && Snap(1).Phase == "main_turn" && Snap(1).ActiveSeat == seat
                && Snap(seat).PlayerView.Hand[handIndex].CardId == Sanitize
                && Snap(seat).PlayerView.Hand[handIndex].EntityId == sanitizeId,
                $"mulligan done; YOG_502 stays at hand index {handIndex} of the first active seat");

            // Turn 1: 1 Mana. The server offers no Forge option and rejects a direct Forge submission.
            var turn1 = Snap(seat);
            Check(turn1.Turn == 1 && turn1.PlayerView.Own.Mana == 1, "first turn has exactly 1 Mana");
            Check(turn1.LegalActions.All(a => a.Kind != ClientActionKind.Forge && !(a.Kind == ClientActionKind.Forge && a.SourceEntityId == sanitizeId)),
                "1 Mana: no Forge legal action for YOG_502");
            var early = session.ApplyAction(seat, "forge-early", turn1.Version, new ClientActionDto { Kind = ClientActionKind.Forge, SourceEntityId = sanitizeId });
            Check(!early.Accepted && early.RejectionCode == "illegal_action" && Snap(seat).Version == turn1.Version
                && Snap(seat).PlayerView.Hand[handIndex].CardId == Sanitize,
                "1 Mana: direct Forge submission is rejected as illegal_action without mutation");
            var otherCard = turn1.PlayerView.Hand.First(c => c.EntityId != sanitizeId);
            var wrongSource = session.ApplyAction(seat, "forge-wrong-card", turn1.Version, new ClientActionDto { Kind = ClientActionKind.Forge, SourceEntityId = otherCard.EntityId });
            Check(!wrongSource.Accepted && wrongSource.RejectionCode == "illegal_action" && Snap(seat).PlayerView.Hand[handIndex].CardId == Sanitize,
                "a non-Forge hand card cannot be forged");

            // Pass both first turns: the active seat's second turn has 2 Mana.
            Pass(seat);
            Pass(other);
            var pre = Snap(seat);
            Check(pre.ActiveSeat == seat && pre.Turn == 3 && pre.PlayerView.Own.Mana == 2, "second own turn has 2 Mana");
            var held = pre.PlayerView.Hand[handIndex];
            Check(held.EntityId == sanitizeId && held.CardId == Sanitize && held.Cost == 4,
                "YOG_502 still at the same hand slot at Cost 4 before forging");
            var forge = pre.LegalActions.FirstOrDefault(a => a.Kind == ClientActionKind.Forge && a.SourceEntityId == sanitizeId);
            Check(forge != null && forge.TargetEntityId == 0 && forge.Position == 0 && forge.ChoiceEntityId == 0,
                "2 Mana: legal Forge action offered for YOG_502 with no target/position/choice");
            Check(pre.LegalActions.Where(a => a.Kind == ClientActionKind.Forge)
                    .All(a => pre.PlayerView.Hand.Any(c => c.EntityId == a.SourceEntityId && c.CardId == Sanitize)),
                "only forgeable Sanitize cards have Forge legal actions");
            Check(Snap(1).PublicHash == Snap(2).PublicHash, "both seats share the public hash before Forge");
            Check(Snap(other).PlayerView.Hand.All(c => c.EntityId != sanitizeId)
                && Snap(other).PlayerView.Opponent.HandCount == pre.PlayerView.Hand.Count,
                "the opponent's view does not name the controller's hand card");

            // Forged target input is rejected before the real Forge.
            var bogus = session.ApplyAction(seat, "forge-bogus-target", pre.Version, forge.Intent() with { TargetEntityId = 999999 });
            Check(!bogus.Accepted && bogus.RejectionCode == "illegal_action"
                && Snap(seat).Version == pre.Version && Snap(seat).PlayerView.Hand[handIndex].CardId == Sanitize,
                "Forge with an unexpected target is rejected as illegal_action");

            var forged = session.ApplyAction(seat, "forge-yog", pre.Version, forge.Intent());
            Check(forged.Accepted && !forged.Duplicate, "authoritative server accepts Forge on YOG_502: " + forged.RejectionCode);
            var post = forged.Snapshot;
            var forgeEvent = forged.Events.FirstOrDefault(e => e.Kind == "forge");
            Check(forgeEvent != null && forgeEvent.Seat == seat && forgeEvent.SourceEntityId == 0
                && forgeEvent.TargetEntityId == 0 && forgeEvent.CardId == null,
                "public event is 'forge' without source entity or card id (the forged identity stays hidden)");
            Check(post.Version == pre.Version + 1 && post.Phase == "main_turn" && post.ActiveSeat == seat
                && post.Turn == pre.Turn, "Forge consumes one server version and does not end the turn");
            Check(post.PlayerView.Hand.Count == pre.PlayerView.Hand.Count
                && post.PlayerView.Hand[handIndex].EntityId == sanitizeId
                && post.PlayerView.Hand[handIndex].CardId == ForgedSanitize
                && post.PlayerView.Hand[handIndex].Name == "Sanitize"
                && post.PlayerView.Hand[handIndex].Cost == 4
                && post.PlayerView.Hand[handIndex].Zone == "hand",
                "forged card keeps the same EntityId and hand index, now CardId YOG_502t at Cost 4");
            Check(pre.PlayerView.Hand.Where((c, i) => i != handIndex)
                    .Select(c => (c.EntityId, c.CardId)).SequenceEqual(post.PlayerView.Hand.Where((c, i) => i != handIndex).Select(c => (c.EntityId, c.CardId))),
                "other hand cards keep their entities and order around the forged card");
            Check(post.PlayerView.Own.Mana == 0 && post.PlayerView.Own.Hero.Armor == 0
                && post.PlayerView.Own.HandCount == pre.PlayerView.Own.HandCount
                && post.PlayerView.Own.DeckCount == pre.PlayerView.Own.DeckCount,
                "Forge charges both Mana, gains no Armor and does not change hand/deck counts");
            Check(Snap(1).PublicHash == Snap(2).PublicHash && Snap(other).PlayerView.Opponent.HandCount == post.PlayerView.Own.HandCount
                && Snap(other).PlayerView.Hand.All(c => c.EntityId != sanitizeId),
                "both seats' snapshots agree on the public state; the opponent still cannot name the card");
            Check(post.LegalActions.All(a => !(a.Kind == ClientActionKind.Forge && a.SourceEntityId == sanitizeId)),
                "forged YOG_502t no longer has a Forge legal action");

            var again = session.ApplyAction(seat, "forge-again", post.Version, new ClientActionDto { Kind = ClientActionKind.Forge, SourceEntityId = sanitizeId });
            Check(!again.Accepted && again.RejectionCode == "illegal_action" && Snap(seat).Version == post.Version,
                "forging the already forged card again is rejected without mutation");
            var stale = session.ApplyAction(seat, "forge-stale", post.Version - 1, new ClientActionDto { Kind = ClientActionKind.Forge, SourceEntityId = sanitizeId });
            Check(!stale.Accepted && stale.RejectionCode == "stale_version", "stale-version Forge submission is rejected");
            var otherSeat = session.ApplyAction(other, "forge-other-seat", post.Version, new ClientActionDto { Kind = ClientActionKind.Forge, SourceEntityId = sanitizeId });
            Check(!otherSeat.Accepted && otherSeat.RejectionCode == "illegal_action", "the other seat cannot forge the first seat's card");
            Check(Snap(seat).PlayerView.Hand[handIndex].CardId == ForgedSanitize && Snap(seat).PlayerView.Own.Mana == 0,
                "rejected submissions leave the forged card and Mana untouched");

            // Advance to a turn with 4 Mana, playing a cheap minion on earlier turns when one is legal.
            int playedMinion = 0;
            string playedCard = null;
            for (int guard = 0; guard < 24 && Snap(1).Phase != "finished"; guard++)
            {
                var view = Snap(seat);
                if (view.ActiveSeat == seat && view.PlayerView.Own.Mana >= 4) break;
                if (view.ActiveSeat != seat)
                {
                    Pass(other);
                    continue;
                }
                var playable = view.LegalActions.FirstOrDefault(a => a.Kind == ClientActionKind.PlayCard && a.TargetEntityId == 0
                    && view.PlayerView.Hand.Any(c => c.EntityId == a.SourceEntityId && c.CardId != Sanitize && c.CardId != ForgedSanitize));
                if (playable != null)
                {
                    var handCard = view.PlayerView.Hand.Single(c => c.EntityId == playable.SourceEntityId);
                    var played = session.ApplyAction(seat, "forge-minion-" + (++request), view.Version, playable.Intent());
                    Check(played.Accepted, "play minion before casting forged Sanitize: " + played.RejectionCode);
                    if (playedMinion == 0 && handCard.Cost >= 1 && played.Snapshot.PlayerView.Own.Board.Any(b => b.EntityId == handCard.EntityId))
                    {
                        playedMinion = handCard.EntityId;
                        playedCard = handCard.CardId;
                    }
                    continue;
                }
                Pass(seat);
            }
            var castTurn = Snap(seat);
            Check(Snap(1).Phase == "main_turn" && castTurn.ActiveSeat == seat && castTurn.PlayerView.Own.Mana >= 4,
                $"reached a turn with at least 4 Mana to cast YOG_502t (phase={Snap(1).Phase}, mana={castTurn.PlayerView?.Own.Mana})");
            Check(castTurn.PlayerView.Own.Hero.Armor == 0, "no Armor gained before casting the forged spell");
            var play = castTurn.LegalActions.FirstOrDefault(a => a.Kind == ClientActionKind.PlayCard
                && a.SourceEntityId == sanitizeId && a.TargetEntityId == 0);
            Check(play != null, "forged YOG_502t is offered as a PlayCard legal action for 4 Mana");
            var boardBefore = castTurn.PlayerView.Own.Board.ToArray();
            int manaBefore = castTurn.PlayerView.Own.Mana;
            var cast = session.ApplyAction(seat, "forge-cast", castTurn.Version, play.Intent());
            Check(cast.Accepted && !cast.Duplicate, "server accepts casting forged YOG_502t: " + cast.RejectionCode);
            var afterCast = cast.Snapshot;
            Check(cast.Events.Any(e => e.Kind == "card_play" && e.Seat == seat && e.SourceEntityId == sanitizeId && e.CardId == ForgedSanitize),
                "public card_play event names the forged card YOG_502t when it is cast");
            Check(afterCast.PlayerView.Own.Hero.Armor == 3,
                "forged YOG_502t gains 3 Armor on the authoritative snapshot");
            Check(afterCast.PlayerView.Hand.All(c => c.EntityId != sanitizeId)
                && afterCast.PlayerView.Own.Board.All(b => b.EntityId != sanitizeId)
                && afterCast.PlayerView.Own.HandCount == castTurn.PlayerView.Own.HandCount - 1
                && afterCast.PlayerView.Own.Mana == manaBefore - 4,
                "casting the forged spell removes it from hand, leaves it off the board and charges 4 Mana");
            Check(Snap(1).PublicHash == Snap(2).PublicHash && Snap(other).PlayerView.Opponent.Hero.Armor == 3,
                "both seats observe the 3 Armor gained by the forged spell");
            if (playedMinion != 0 && boardBefore.Any(b => b.EntityId == playedMinion))
            {
                var beforeMinion = boardBefore.Single(b => b.EntityId == playedMinion);
                var afterMinion = afterCast.PlayerView.Own.Board.FirstOrDefault(b => b.EntityId == playedMinion);
                if (afterMinion != null)
                    Check(afterMinion.Health == beforeMinion.Health - 3
                        && cast.Events.Any(e => e.Kind == "damage" && e.TargetEntityId == playedMinion && e.Amount == 3),
                        $"friendly minion {playedCard} took exactly 3 damage from the forged spell (Health {beforeMinion.Health} -> {afterMinion.Health})");
                else
                    Check(cast.Events.Any(e => e.Kind == "card_death" && e.SourceEntityId == playedMinion),
                        $"friendly minion {playedCard} died to the 3 damage from the forged spell");
            }
            else
                Console.WriteLine("forge-rules: no friendly minion was on board before the forged cast; effect damage is covered by --forge-yog-only");
            Check(Snap(1).Phase == "main_turn" || Snap(1).Phase == "finished", "the match continues normally after the forged cast");

            var replay = MatchJournal.Verify(record.PathFor(session.MatchId), catalog, requireResult: false);
            Check(replay.Version == session.Version
                && replay.BuildSnapshot(1).PublicHash == Snap(1).PublicHash
                && replay.BuildSnapshot(2).PublicHash == Snap(2).PublicHash,
                "journal replay reaches the identical forged-card state");
            Console.WriteLine($"PASS forge-rules: seed={foundSeed} seat={seat} turn3 forge accepted (2 Mana, same EntityId/hand slot, YOG_502t Cost 4, public 'forge' event hides identity); "
                + "1-Mana/wrong-card/bogus-target/repeat/stale/wrong-seat rejected; forged cast on turn " + castTurn.Turn + " gains 3 Armor; journal replay matches");
        }
        finally
        {
            dir.Delete(true);
        }
    }
}
