using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// GIFT_09 瓦莉拉的礼物 (Valeera's Gift): Discover a Temporary Backstab, Deadly Poison, or Fan of Knives.
// The pinned 258741 catalog and the CORE reprint definitions expose the offers as CORE_CS2_072 背刺,
// CORE_CS2_074 致命药膏 and CORE_EX1_129 刀扇 (dbf 69521/69522/102745, printed cost 0/1/2).
internal static class ValeeraGiftProof
{
    private const string GiftId = "GIFT_09";
    private const int GiftDbf = 103662;
    private const int TemporaryHelperDbf = 115623;
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);
    private static readonly (string Id, int Dbf, int Cost, string Name)[] Expected =
    {
        ("CORE_CS2_072", 69521, 0, "Backstab"),
        ("CORE_CS2_074", 69522, 1, "Deadly Poison"),
        ("CORE_EX1_129", 102745, 2, "Fan of Knives"),
    };

    private static Game NewGame(bool history = true, int seed = 13)
    {
        var game = new Game(new GameConfig { RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            History = history, Logging = false, FormatType = FormatType.FT_WILD,
            Player1HeroClass = CardClass.ROGUE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList() });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in owner.HandZone.ToArray()) owner.SetasideZone.Add(owner.HandZone.Remove(card));
            owner.BaseMana = 10;
        }
        return game;
    }

    [GroupProof("valeera-gift")]
    internal static void Run()
    {
        Catalog();
        foreach (int branch in Enumerable.Range(0, Expected.Length)) ChosenBranch(branch);
        foreach (bool history in new[] { false, true }) TemporaryExpiry(history);
        OpponentTurnReceipt();
        HandCapacity();
        Console.WriteLine("PASS Valeera's Gift: fixed CORE Discover, Temporary hand grant and expiry, playable Backstab/Deadly Poison/Fan of Knives, full hand, opponent-turn receipt");
    }

    // Registration, identity and Wild admission: GIFT_09 is implemented, collectible and usable in Wild,
    // and every offered printing is the implemented CORE reprint with the printed cost from the 258741 catalog.
    private static void Catalog()
    {
        var gift = Cards.FromId(GiftId);
        Check(gift != null && gift.Id == GiftId && gift.AssetId == GiftDbf, "GIFT_09 / dbf 103662 loaded");
        Check(gift.Implemented && gift.Collectible && gift.Cost == 1 && gift.Type == CardType.SPELL
            && gift.Class == CardClass.ROGUE && gift.Rarity == Rarity.RARE && gift.Set == CardSet.LEGACY,
            "Valeera's Gift is the implemented collectible Legacy Rogue spell (cost 1, rare)");
        Check(gift.Name == "Valeera's Gift", "Valeera's Gift official enUS name");
        Check(gift[GameTag.DISCOVER] == 1 && gift[GameTag.USE_DISCOVER_VISUALS] == 1, "Discover presentation tags survive the overlay");
        Check(gift.Text.Contains("Discover") && gift.Text.Contains("Temporary") && gift.Text.Contains("Backstab")
            && gift.Text.Contains("Deadly Poison") && gift.Text.Contains("Fan of Knives"),
            "printed text names the Discover and Temporary mechanics and all three offers");
        Check(gift.Power?.PowerTask is DecisionSpellTask, "GIFT_09 carries the registered DecisionSpellTask recipe");
        Check(EffectModules.ByDbfId.TryGetValue(GiftDbf, out string module) && module == GiftId, "GIFT_09 is registered as an effect module");
        Check(WildCatalog.IsPrinting(gift) && WildCatalog.IsConstructed(GiftId), "GIFT_09 is a Wild collection printing and constructed-admitted");
        Check(Cards.IsFormatLegal(gift, FormatType.FT_WILD) && !Cards.IsFormatLegal(gift, FormatType.FT_STANDARD),
            "GIFT_09 is deck-legal in Wild only");
        foreach (var expected in Expected)
        {
            var card = Cards.FromId(expected.Id);
            Check(card != null && card.Implemented && card.Collectible && card.AssetId == expected.Dbf && card.Name == expected.Name
                && card.Cost == expected.Cost && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Set == CardSet.CORE_MODERN,
                "pinned CORE printing " + expected.Id + " (dbf " + expected.Dbf + ", cost " + expected.Cost + ")");
            Check(WildCatalog.IsConstructed(expected.Id) && Cards.IsFormatLegal(card, FormatType.FT_WILD),
                "offer printing is playable in Wild: " + expected.Id);
        }
    }

    private static int[] CheckPrompt(Game game, Controller owner, IPlayable gift)
    {
        Check(owner.Choice != null && owner.Opponent.Choice == null, "exactly one controller holds the pending Discover");
        var pending = game.GetPendingDecisions().Single();
        Check(pending.Kind == DecisionKind.SuspendedEffect && pending.ControllerId == owner.Id && pending.SourceId == gift.Id
            && pending.MinSelections == 1 && pending.MaxSelections == 1 && pending.Options.Count == 3,
            "GIFT_09 opens one three-option SuspendedEffect decision");
        var choice = owner.Choice;
        Check(choice.ChoiceType == ChoiceType.GENERAL && choice.ChoiceAction == ChoiceAction.STACK && choice.SourceId == gift.Id,
            "GENERAL/STACK choice anchored to the GIFT_09 spell");
        int[] ids = choice.Choices.ToArray();
        Check(ids.SequenceEqual(pending.Options.Select(option => option.OptionId))
            && pending.Options.All(option => option.EntityId == option.OptionId),
            "decision options are the offered entities in printed order");
        Check(ids.Select(id => game.IdEntityDic[id].Card.Id).SequenceEqual(Expected.Select(entry => entry.Id)),
            "offers are exactly Backstab, Deadly Poison and Fan of Knives in printed order");
        Check(ids.Select(id => game.IdEntityDic[id].Card.AssetId).SequenceEqual(Expected.Select(entry => entry.Dbf)),
            "offers are the pinned CORE printings (69521/69522/102745)");
        foreach (int id in ids)
        {
            var offer = game.IdEntityDic[id];
            var expected = Expected.Single(entry => entry.Id == offer.Card.Id);
            Check(offer.Zone == owner.SetasideZone && offer.Card.Implemented && offer.Card.Type == CardType.SPELL
                && offer.Card.Class == CardClass.ROGUE && offer.Card.Name == expected.Name
                && offer.Cost == expected.Cost && offer.Card.Cost == expected.Cost,
                "fresh set-aside offer " + expected.Id + " keeps its printed identity and cost");
            Check(offer[GameTag.CREATOR] == gift.Id && offer[GameTag.DISPLAYED_CREATOR] == gift.Id,
                "offer " + expected.Id + " was generated by GIFT_09, not taken from a deck or hand");
            Check(!TemporaryRules.IsTemporary(offer) && (offer.AppliedEnchantments?.Count ?? 0) == 0,
                "offer " + expected.Id + " is not Temporary before it is chosen");
            Check(offer[Generic.PrivateDecisionOfferTag] == owner.PlayerId, "offer " + expected.Id + " carries the private decision marker");
        }
        Check(owner.HandZone.All(card => card.Card.Id != GiftId && ids.All(id => id != card.Id))
            && owner.HandZone.All(card => !TemporaryRules.IsTemporary(card)),
            "no offer has entered hand or become Temporary while choosing");
        return ids;
    }

    private static void Balanced(Game game)
    {
        int depth = 0;
        foreach (var entry in game.PowerHistory.Full)
        {
            if (entry is PowerHistoryBlockStart) depth++;
            if (entry is PowerHistoryBlockEnd) depth--;
            Check(depth >= 0, "history has no unmatched block end");
        }
        Check(depth == (game.SpellCompletion == null ? 0 : 2) && game.Resolution.Depth == 0 && game.TaskQueue.IsQuiescent,
            "only the resolving spell PLAY/POWER blocks remain open at the decision boundary");
    }

    // Play GIFT_09 and answer the same offer on the original game, an exact clone and a restored snapshot.
    private static void AnswerEverywhere(Game game, int pick, int[] offerIds, IPlayable gift,
        Action<Game, Controller, IPlayable, IPlayable> verify)
    {
        if (game.History) Balanced(game);
        byte[] snapshot = game.SaveSnapshot();
        var clone = game.CloneExact(history: true);
        var restored = Game.LoadSnapshot(snapshot);
        Check(snapshot.SequenceEqual(restored.SaveSnapshot()), "snapshot byte roundtrip while the GIFT_09 choice is pending");
        var pending = game.GetPendingDecisions().Single();
        byte[] before = game.SaveSnapshot();
        Check(!game.TryAnswer(new DecisionAnswer(pending.Id + 1, pending.ControllerId, new[] { pick }), out _)
            && before.SequenceEqual(game.SaveSnapshot()), "stale decision id rejected without state/history/RNG mutation");
        Check(!game.TryAnswer(new DecisionAnswer(pending.Id, game.Player2.Id, new[] { pick }), out _)
            && before.SequenceEqual(game.SaveSnapshot()), "wrong controller rejected without state/history/RNG mutation");
        Check(!game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { game.Player1.Hero.Id }), out _)
            && before.SequenceEqual(game.SaveSnapshot()), "unoffered entity rejected without state/history/RNG mutation");
        foreach (var candidate in new[] { game, clone, restored })
        {
            PlayerDecisionProof.Answer(candidate, pick);
            var owner = candidate.Player1;
            var chosen = candidate.IdEntityDic[pick];
            verify(candidate, owner, candidate.IdEntityDic[gift.Id], chosen);
            Check(offerIds.All(id => id == pick || candidate.IdEntityDic[id].Zone == owner.SetasideZone)
                && chosen.Zone == owner.HandZone,
                "only the chosen offer left the set-aside zone");
            Check(owner.Choice == null && owner.Opponent.Choice == null && candidate.SpellCompletion == null
                && !candidate.Resolution.HasSuspendedEffect && candidate.State == State.RUNNING,
                "the choice completes and the Gift spell finishes");
        }
        Check(Canonical.State(game) == Canonical.State(clone) && Canonical.State(game) == Canonical.State(restored)
            && Canonical.Value(game.PowerHistory.Last) == Canonical.Value(clone.PowerHistory.Last)
            && Canonical.History(game) == Canonical.History(restored)
            && game.Random.CaptureState().Equals(clone.Random.CaptureState())
            && game.Random.CaptureState().Equals(restored.Random.CaptureState()),
            "original, exact clone and restored snapshot answer identically");
        before = game.SaveSnapshot();
        Check(!game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out _)
            && before.SequenceEqual(game.SaveSnapshot()), "replayed answer rejected without mutation");
    }

    private static void ChosenBranch(int branch)
    {
        var expected = Expected[branch];
        var game = NewGame(history: true, seed: 13 + branch);
        var owner = game.Player1;
        int deck = owner.DeckZone.Count, graveyard = owner.GraveyardZone.Count, opponentHand = owner.Opponent.HandZone.Count;
        var gift = Add(owner, GiftId);
        PlayEntity(game, owner, gift);
        Check(owner.UsedMana == 1 && gift.Zone != owner.BoardZone && owner.Choice != null, "GIFT_09 costs 1 and suspends for its Discover");
        int[] offers = CheckPrompt(game, owner, gift);
        int pick = offers.Single(id => game.IdEntityDic[id].Card.Id == expected.Id);
        AnswerEverywhere(game, pick, offers, gift, (candidate, player, spell, chosen) =>
        {
            Check(chosen.Card.Id == expected.Id && chosen.Card.AssetId == expected.Dbf && chosen.Card.Name == expected.Name,
                "chosen card " + expected.Id + " is in hand with the right identity");
            Check(chosen.Zone == player.HandZone && TemporaryRules.IsTemporary(chosen) && chosen[TemporaryRules.Temporary] == 1,
                "chosen " + expected.Id + " enters hand marked Temporary");
            Check(chosen.AppliedEnchantments != null && chosen.AppliedEnchantments.Count == 1
                && chosen.AppliedEnchantments.Single().Card.AssetId == TemporaryHelperDbf,
                "Temporary helper enchantment attached exactly once");
            Check(chosen.Cost == expected.Cost && chosen.Card.Cost == expected.Cost, "chosen card keeps printed cost " + expected.Cost);
            Check(chosen[GameTag.CREATOR] == spell.Id && chosen[GameTag.DISPLAYED_CREATOR] == spell.Id,
                "chosen card is a fresh entity generated by GIFT_09");
            Check(player.HandZone.Count == 1 && player.HandZone.Single() == chosen, "hand holds exactly the chosen card");
            Check(player.DeckZone.Count == deck && player.BoardZone.Count == 0 && player.GraveyardZone.Count == graveyard + 1
                && spell.Zone == player.GraveyardZone, "Gift retired to graveyard; deck and board untouched");
            Check(player.Opponent.HandZone.Count == opponentHand && player.Opponent.BoardZone.Count == 0
                && player.Opponent.GraveyardZone.Count == 0, "opponent zones untouched by the Discover");
            Check(!player.DeckZone.Any(card => card.Id == pick) && player.HandZone.All(card => card.Id == pick || card.Card.Id == GiftId),
                "chosen entity is not a deck card and no wrong choice entered hand");
            foreach (int id in offers.Where(id => id != pick))
            {
                var rejected = candidate.IdEntityDic[id];
                Check(rejected.Zone == player.SetasideZone && !TemporaryRules.IsTemporary(rejected)
                    && (rejected.AppliedEnchantments?.Count ?? 0) == 0 && rejected.Zone != player.HandZone,
                    "unchosen offer stays set aside and unmarked");
            }
            var fact = candidate.HistoryFacts.Query.Discoveries().Single();
            Check(fact.ControllerId == player.Id && fact.DefinitionsKnown && fact.SelectedEntityIds.Single() == pick
                && fact.SelectedDefinitions.Single().DbfId == expected.Dbf,
                "discover history records exactly the chosen definition " + expected.Dbf + " once");
            var handEntry = candidate.PowerHistory.Full.OfType<PowerHistoryShowEntity>().Last(entry => entry.Entity.Id == pick);
            Check(handEntry.Entity.Tags[TemporaryRules.Temporary] == 1, "hand-entry SHOW already carries the Temporary tag");
            Check(candidate.PowerHistory.Full.OfType<PowerHistoryTagChange>().Any(change => change.EntityId == pick
                && change.Tag == GameTag.COST && change.Value == expected.Cost), "hand entry publishes the chosen card's cost");
        });
        var chosen = game.IdEntityDic[pick];
        switch (branch)
        {
            case 0: BackstabEffect(game, chosen); break;
            case 1: DeadlyPoisonEffect(game, chosen); break;
            default: FanOfKnivesEffect(game, chosen); break;
        }
    }

    private static void BackstabEffect(Game game, IPlayable chosen)
    {
        var owner = game.Player1;
        var target = Summon(owner.Opponent, "CS2_182");
        PlayChosen(game, owner, chosen, target);
        Check(target.Damage == 2 && target.Health == 3, "Backstab deals 2 damage to the undamaged enemy minion");
        Check(chosen.Zone == owner.GraveyardZone && !TemporaryRules.IsTemporary(chosen)
            && owner.DiscardedEntities.All(id => id != chosen.Id), "played Temporary Backstab leaves hand without a discard");
        Check(owner.HandZone.Count == 0 && owner.UsedMana == 1, "zero-cost Backstab leaves hand empty and adds no mana cost");
    }

    private static void DeadlyPoisonEffect(Game game, IPlayable chosen)
    {
        var owner = game.Player1;
        Play(game, owner, "CS2_082");
        var weapon = owner.Hero.Weapon;
        Check(weapon != null, "Rogue weapon equipped");
        int attack = weapon.AttackDamage, durability = weapon.Durability;
        PlayChosen(game, owner, chosen);
        Check(owner.Hero.Weapon == weapon && weapon.AttackDamage == attack + 2 && weapon.Durability == durability,
            "Deadly Poison gives the equipped weapon +2 Attack without changing durability");
        Check(weapon.AppliedEnchantments != null && weapon.AppliedEnchantments.Any(effect => effect.Card.Id == "CS2_074e"),
            "Deadly Poison attaches its +2 Attack enchantment");
        Check(chosen.Zone == owner.GraveyardZone && !TemporaryRules.IsTemporary(chosen) && owner.HandZone.Count == 0,
            "played Temporary Deadly Poison retires to the graveyard");
        Check(owner.UsedMana == 2, "weapon and Deadly Poison each paid their 1 mana");
    }

    private static void FanOfKnivesEffect(Game game, IPlayable chosen)
    {
        var owner = game.Player1;
        var first = Summon(owner.Opponent, "CS2_182");
        var second = Summon(owner.Opponent, "CS2_200");
        var friendly = Summon(owner, "CS2_182");
        int deck = owner.DeckZone.Count;
        PlayChosen(game, owner, chosen);
        Check(first.Damage == 1 && second.Damage == 1 && friendly.Damage == 0
            && owner.Opponent.Hero.Damage == 0 && owner.Hero.Damage == 0,
            "Fan of Knives deals 1 damage to every enemy minion and nothing else");
        Check(owner.DeckZone.Count == deck - 1 && owner.HandZone.Count == 1,
            "Fan of Knives draws exactly one card, leaving the drawn card as the only hand card");
        Check(chosen.Zone == owner.GraveyardZone && !TemporaryRules.IsTemporary(chosen),
            "played Temporary Fan of Knives retires to the graveyard");
        Check(owner.UsedMana == 3, "Gift and Fan of Knives cost 1 + 2 mana from the same turn");
    }

    // Cast the chosen spell in the same turn from the mana left after GIFT_09, through the real play options.
    private static void PlayChosen(Game game, Controller owner, IPlayable source, ICharacter target = null)
    {
        int cost = source.Cost;
        Check(owner.BaseMana == 10 && owner.UsedMana == 1 && cost <= owner.RemainingMana,
            "chosen " + source.Card.Id + " is affordable with the mana left after GIFT_09");
        var task = owner.Options().OfType<PlayCardTask>().FirstOrDefault(option => option.Source?.Id == source.Id
            && (target == null ? option.Target == null : option.Target?.Id == target.Id));
        Check(task != null, "legal play option exists for the chosen " + source.Card.Id);
        Check(game.Process(task), "chosen " + source.Card.Id + " is accepted by the play block");
        Check(owner.UsedMana == 1 + cost, "chosen " + source.Card.Id + " paid its printed cost " + cost + " from remaining mana");
    }

    private static void TemporaryExpiry(bool history)
    {
        foreach (int branch in Enumerable.Range(0, Expected.Length))
        {
            var expected = Expected[branch];
            var game = NewGame(history, seed: 31 + branch);
            var owner = game.Player1;
            int deck = owner.DeckZone.Count, opponentHand = owner.Opponent.HandZone.Count;
            var gift = Add(owner, GiftId);
            PlayEntity(game, owner, gift);
            int[] offers = CheckPrompt(game, owner, gift);
            int pick = offers.Single(id => game.IdEntityDic[id].Card.Id == expected.Id);
            PlayerDecisionProof.Answer(game, pick);
            var chosen = game.IdEntityDic[pick];
            Check(chosen.Zone == owner.HandZone && TemporaryRules.IsTemporary(chosen), "unplayed " + expected.Id + " waits in hand marked Temporary");
            int discardEvents = 0;
            TriggerManager.TriggerHandler onDiscard = discarded => { if (discarded.Id == pick) discardEvents++; };
            game.TriggerManager.DiscardTrigger += onDiscard;
            End(game);
            game.TriggerManager.DiscardTrigger -= onDiscard;
            Check(chosen.Zone == owner.GraveyardZone && !TemporaryRules.IsTemporary(chosen),
                "owner end discards the unplayed Temporary " + expected.Id + " (history=" + history + ")");
            Check(discardEvents == 1 && owner.DiscardedEntities.Count(id => id == pick) == 1 && owner.LastCardDiscarded == pick,
                "exactly one real discard event and graveyard record");
            Check(owner.HandZone.Count == 0 && owner.DeckZone.Count == deck && owner.HandZone.All(card => !TemporaryRules.IsTemporary(card)),
                "hand is empty and the controller's deck is untouched");
            Check(owner.Opponent.GraveyardZone.Count == 0 && owner.Opponent.HandZone.Count == opponentHand + 1
                && owner.Opponent.HandZone.All(card => !TemporaryRules.IsTemporary(card)),
                "opponent only drew a turn card; no discard leaked to the opponent");
            Check(game.State == State.RUNNING && game.CurrentPlayer == owner.Opponent, "the game advances to the opponent's turn");
        }
    }

    // GIFT_09 cast automatically during the opponent's turn still uses the same recipe: its Discover resolves
    // without a prompt, grants one Temporary offer, survives the opponent's end and expires at the owner's next end.
    private static void OpponentTurnReceipt()
    {
        var game = NewGame(history: true, seed: 41);
        var owner = game.Player1;
        End(game);
        Check(game.CurrentPlayer == game.Player2 && owner.HandZone.Count == 0, "now the opponent's turn and the owner's hand is empty");
        var spell = (Spell)Entity.FromCard(owner, Cards.FromId(GiftId), zone: owner.SetasideZone);
        Check(!owner.HandZone.Any(card => card.Card.Id == GiftId), "owner holds no GIFT_09 before the automatic cast");
        Generic.CastSpell(owner, game, spell, null, 0);
        game.DeathProcessingAndAuraUpdate();
        Check(owner.Choice == null && game.Player2.Choice == null && !game.Resolution.HasSuspendedEffect,
            "automatic cast resolves its Discover without a human prompt");
        Check(owner.HandZone.Count == 1, "automatic cast grants exactly one card");
        var chosen = owner.HandZone.Single();
        var expected = Expected.Single(entry => entry.Id == chosen.Card.Id);
        Check(TemporaryRules.IsTemporary(chosen) && chosen.Card.AssetId == expected.Dbf && chosen.Cost == expected.Cost
            && chosen[GameTag.CREATOR] == spell.Id, "the offered CORE card arrives Temporary during the opponent's turn");
        Check(chosen.AppliedEnchantments != null && chosen.AppliedEnchantments.Count == 1
            && chosen.AppliedEnchantments.Single().Card.AssetId == TemporaryHelperDbf, "automatic grant attaches the Temporary helper once");
        Check(game.HistoryFacts.Query.Discoveries().Count() == 1
            && game.HistoryFacts.Query.Discoveries().Single().SelectedDefinitions.Single().DbfId == expected.Dbf,
            "automatic Discover still records its chosen definition");
        Check(spell.Zone == owner.GraveyardZone, "automatically cast Gift retires to the graveyard");
        End(game);
        Check(game.CurrentPlayer == owner, "owner's turn begins");
        Check(chosen.Zone == owner.HandZone && TemporaryRules.IsTemporary(chosen)
            && owner.DiscardedEntities.All(id => id != chosen.Id),
            "opponent's end does not discard a Temporary card received during the opponent's turn");
        End(game);
        Check(chosen.Zone == owner.GraveyardZone && !TemporaryRules.IsTemporary(chosen)
            && owner.DiscardedEntities.Count(id => id == chosen.Id) == 1 && owner.LastCardDiscarded == chosen.Id,
            "the next owner end discards the opponent-turn receipt exactly once");
    }

    private static void HandCapacity()
    {
        // Playing GIFT_09 from a ten-card hand frees one slot; the chosen card enters hand normally.
        {
            var game = NewGame(history: true, seed: 53);
            var owner = game.Player1;
            while (owner.HandZone.Count < 9) Add(owner, "GAME_005");
            var gift = Add(owner, GiftId);
            Check(owner.HandZone.Count == 10, "hand is full before playing Gift");
            PlayEntity(game, owner, gift);
            Check(owner.HandZone.Count == 9, "playing Gift leaves nine cards in hand");
            int[] offers = CheckPrompt(game, owner, gift);
            int pick = offers.Single(id => game.IdEntityDic[id].Card.Id == "CORE_CS2_074");
            PlayerDecisionProof.Answer(game, pick);
            var chosen = game.IdEntityDic[pick];
            Check(owner.HandZone.Count == 10 && chosen.Zone == owner.HandZone && TemporaryRules.IsTemporary(chosen),
                "playing from a full hand opens the slot the chosen card fills as Temporary");
            Check(owner.HandZone.Count(card => TemporaryRules.IsTemporary(card)) == 1, "only the chosen card is Temporary");
            End(game);
            Check(chosen.Zone == owner.GraveyardZone && owner.DiscardedEntities.Count(id => id == pick) == 1,
                "the chosen card filling the last slot still expires at owner end");
        }

        // Hand full again at resolution: the chosen card burns to the graveyard without a discard event or stale mark.
        {
            var game = NewGame(history: true, seed: 59);
            var owner = game.Player1;
            while (owner.HandZone.Count < 9) Add(owner, "GAME_005");
            var gift = Add(owner, GiftId);
            PlayEntity(game, owner, gift);
            int[] offers = CheckPrompt(game, owner, gift);
            int pick = offers.Single(id => game.IdEntityDic[id].Card.Id == "CORE_CS2_072");
            Add(owner, "GAME_005");
            Check(owner.HandZone.Count == 10, "hand is full again before the choice is answered");
            int discards = owner.DiscardedEntities.Count, last = owner.LastCardDiscarded;
            PlayerDecisionProof.Answer(game, pick);
            var chosen = game.IdEntityDic[pick];
            Check(owner.HandZone.Count == 10 && chosen.Zone == owner.GraveyardZone && !TemporaryRules.IsTemporary(chosen),
                "full-hand chosen card burns to the graveyard without a stale Temporary mark");
            Check((chosen.AppliedEnchantments?.Count ?? 0) == 0, "burned chosen card keeps no Temporary helper");
            Check(owner.DiscardedEntities.Count == discards && owner.LastCardDiscarded == last,
                "burned Discover choice raises no discard event");
            Check(owner.Choice == null && game.SpellCompletion == null && !game.Resolution.HasSuspendedEffect
                && gift.Zone == owner.GraveyardZone, "the full-hand choice still completes and Gift retires");
            Check(game.HistoryFacts.Query.Discoveries().Single().SelectedEntityIds.Single() == pick,
                "the burned Discover selection still completes history");
            Check(owner.HandZone.All(card => !TemporaryRules.IsTemporary(card)), "no remaining hand card carries the Temporary mark");
            foreach (int id in offers.Where(id => id != pick))
                Check(game.IdEntityDic[id].Zone == owner.SetasideZone && !TemporaryRules.IsTemporary(game.IdEntityDic[id]),
                    "unchosen offers stay set aside after the burn");
            End(game);
            Check(chosen.Zone == owner.GraveyardZone && owner.DiscardedEntities.Count == discards
                && owner.GraveyardZone.Count(card => card.Id == pick) == 1 && owner.LastCardDiscarded == last,
                "the burned card never expires through discard later");
        }
    }
}
