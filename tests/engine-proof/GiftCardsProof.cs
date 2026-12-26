using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks.PlayerTasks;

/// <summary>
/// Gift cards (GIFT_02..GIFT_12): data-driven proof over every registered Gift and both DBF identities
/// (the LEGACY GIFT_* definition and the CORE_GIFT_* ConstructedIds print alias that resolves to it).
/// </summary>
internal static class GiftCardsProof
{
    private const string TemporaryHelperId = "GBL_999e";

    private sealed class Offer
    {
        internal string Id { get; }
        internal string Name { get; }
        internal int Cost { get; }

        internal Offer(string id, string name, int cost) { Id = id; Name = name; Cost = cost; }
    }

    private sealed class GiftCase
    {
        internal string Id { get; }
        internal int DbfId { get; }
        internal string CoreId { get; }
        internal int CoreDbfId { get; }
        internal CardClass Class { get; }
        internal string Name { get; }
        internal Offer[] Offers { get; }

        internal GiftCase(string id, int dbfId, string coreId, int coreDbfId, CardClass cardClass, string name, params Offer[] offers)
        {
            Id = id; DbfId = dbfId; CoreId = coreId; CoreDbfId = coreDbfId; Class = cardClass; Name = name; Offers = offers;
        }
    }

    // Official zhCN 37.2.0.258741 names and classes; costs are the baseline engine's printed costs for the
    // chosen playable printing. CS2_013 (3) and CS1_113 (10) keep Classic-reachable legacy costs in this
    // facts build; their official 37.2 costs (2 and 9) live on CORE_HIDDEN printings not loaded here.
    private static readonly GiftCase[] Expected =
    {
        new GiftCase("GIFT_02", 103655, "CORE_GIFT_02", 110082, CardClass.MAGE, "Jaina's Gift",
            new Offer("CORE_CS2_024", "Frostbolt", 2),
            new Offer("CORE_CS2_023", "Arcane Intellect", 3),
            new Offer("CORE_CS2_029", "Fireball", 4)),
        new GiftCase("GIFT_03", 103656, "CORE_GIFT_03", 110084, CardClass.HUNTER, "Rexxar's Gift",
            new Offer("CORE_BRM_013", "Quick Shot", 2),
            new Offer("EX1_617", "Deadly Shot", 3),
            new Offer("EX1_537", "Explosive Shot", 5)),
        new GiftCase("GIFT_04", 103657, "CORE_GIFT_04", 110077, CardClass.DEATHKNIGHT, "Arthas's Gift",
            new Offer("RLK_057", "Dark Transformation", 2),
            new Offer("RLK_015", "Howling Blast", 3),
            new Offer("RLK_024", "Death Strike", 4)),
        new GiftCase("GIFT_05", 103658, "CORE_GIFT_05", 110086, CardClass.PALADIN, "Uther's Gift",
            new Offer("CORE_EX1_619", "Equality", 2),
            new Offer("CORE_CS2_093", "Consecration", 3),
            new Offer("CS2_092", "Blessing of Kings", 4)),
        new GiftCase("GIFT_06", 103659, "CORE_GIFT_06", 110085, CardClass.SHAMAN, "Thrall's Gift",
            new Offer("CORE_EX1_259", "Lightning Storm", 3),
            new Offer("CORE_EX1_246", "Hex", 3),
            new Offer("CS2_046", "Bloodlust", 5)),
        new GiftCase("GIFT_07", 103660, "CORE_GIFT_07", 110078, CardClass.WARRIOR, "Garrosh's Gift",
            new Offer("CORE_CS2_108", "Execute", 1),
            new Offer("CORE_EX1_606", "Shield Block", 2),
            new Offer("EX1_407", "Brawl", 5)),
        new GiftCase("GIFT_10", 103663, "CORE_GIFT_10", 110083, CardClass.DRUID, "Malfurion's Gift",
            new Offer("CORE_OG_047", "Feral Rage", 3),
            new Offer("CS2_013", "Wild Growth", 3),
            new Offer("CS2_012", "Swipe", 3)),
        new GiftCase("GIFT_11", 103664, "CORE_GIFT_11", 110079, CardClass.WARLOCK, "Gul'dan's Gift",
            new Offer("CORE_EX1_302", "Mortal Coil", 1),
            new Offer("CORE_EX1_309", "Siphon Soul", 4),
            new Offer("CORE_EX1_312", "Twisting Nether", 8)),
        new GiftCase("GIFT_12", 103665, "CORE_GIFT_12", 110076, CardClass.PRIEST, "Anduin's Gift",
            new Offer("CORE_CS2_004", "Power Word: Shield", 1),
            new Offer("CS2_234", "Shadow Word: Pain", 2),
            new Offer("CS1_113", "Mind Control", 10)),
        new GiftCase("GIFT_08", 103661, "CORE_GIFT_08", 110081, CardClass.DEMONHUNTER, "Illidan's Gift",
            new Offer("SW_040", "Fel Barrage", 2),
            new Offer("CORE_BT_035", "Chaos Strike", 2),
            new Offer("BT_235", Cards.FromId("BT_235").Name, 5)),
    };

    // Illidan's Gift is deliberately unregistered. Fel Barrage (SW_040) is not implemented, so the discover pool
    // cannot be completed yet. Chaos Nova (BT_235, with CORE_BT_235 absent from the loaded facts) is now
    // implemented by the LEGACY batch and Chaos Strike is CORE_BT_035.
    private static readonly GiftCase[] BlockedExpected = new GiftCase[0];

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "gift cards: " + message);

    private sealed class PickResult
    {
        internal Game Game;
        internal Controller Player;
        internal IPlayable Gift;
        internal IPlayable Chosen;
        internal string[] Offered;
    }

    internal static void Run()
    {
        ValidateRegistrationAndAliases();
        foreach (GiftCase gift in Expected)
        {
            ValidateOfferLegality(gift);
            string[] legacy = new string[3];
            string[] core = new string[3];
            for (int i = 0; i < 3; i++)
            {
                legacy[i] = DiscoverAndExpire(gift, gift.DbfId, i);
                core[i] = DiscoverAndExpire(gift, gift.CoreDbfId, i);
            }
            Check(legacy.SequenceEqual(core), gift.Id + ": GIFT_* and CORE_GIFT_* DBF identities behave identically");
        }
        ValidateBlocked();
        foreach (GiftCase gift in Expected)
            foreach (Offer offer in gift.Offers)
                ExerciseOffer(gift, offer);
        Console.WriteLine($"PASS gift cards: {Expected.Length} GIFT_* modules (GIFT_02..GIFT_08, GIFT_10..GIFT_12), " +
            "fixed 3-way Discover of 30 implemented playable Wild spells, Temporary hand grants/expiry, " +
            "CORE_GIFT_* DBF aliases, representative effects for every offer including Illidan's Gift");
    }

    private static void ValidateRegistrationAndAliases()
    {
        Check(GiftCards.Registered.Length == Expected.Length, "registered Gift count");
        Check(GiftCards.Blocked.Length == BlockedExpected.Length, "documented blocked Gift count");
        Check(GiftCards.Registered.All(g => g.Offers.Length == 3 && g.Offers.Distinct().Count() == 3),
            "each registered Gift has three distinct offers");
        foreach (GiftCase expected in Expected)
        {
            GiftCards.Gift registered = GiftCards.Registered.SingleOrDefault(g => g.Id == expected.Id);
            Check(registered != null, expected.Id + " is registered");
            Check(registered.DbfId == expected.DbfId && registered.CoreId == expected.CoreId && registered.CoreDbfId == expected.CoreDbfId
                && registered.Class == expected.Class && registered.Offers.SequenceEqual(expected.Offers.Select(o => o.Id)),
                expected.Id + " registration matches official identity and offers");
            Check(!GiftCards.Registered.Any(g => g.Id == "GIFT_09"),
                "separately-owned GIFT_09 stays out of this module");

            Card card = Cards.FromId(expected.Id);
            Check(card.Implemented && card.Power?.PowerTask != null, expected.Id + " implemented with a spell power");
            Check(card.Cost == 1 && card.Type == CardType.SPELL && card.Class == expected.Class && card.Name == expected.Name,
                expected.Id + " is the official 1-Cost class spell");
            Check(card.Set == CardSet.LEGACY && card.Collectible, expected.Id + " is the LEGACY collectible printing");
            Check(card.ExcludeFromLegacyRandomPools, expected.Id + " stays out of legacy random pools");
            Check(card.PlayRequirements.Count == 0 && !card.MustHaveTargetToPlay, expected.Id + " requires no target");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && WildCatalog.IsConstructed(expected.Id),
                expected.Id + " is Wild deck legal");
            Check(!GenerationBans.Banned(card), expected.Id + " is not generation-banned");

            Check(Cards.TryFromId(expected.CoreId, out var reserve) && reserve.AssetId == expected.CoreDbfId &&
                reserve.IsSameCardAs(card) && ReferenceEquals(reserve.Power, card.Power) && !Cards.All.Contains(reserve),
                expected.CoreId + " preserves its printing and shares the verified rule without a second pool entry");
            ConstructedIds.Entry row = ConstructedIds.Lookup(expected.CoreDbfId);
            Check(row != null && row.Equivalent && row.Id == expected.CoreId && row.Target == expected.Id && row.TargetDbf == expected.DbfId,
                expected.CoreId + " is an equivalent CORE_HIDDEN print row of " + expected.Id);
            Check(ConstructedIds.Lookup(expected.CoreId)?.Equivalent == true, expected.CoreId + " lookup by id");
            Check(ReferenceEquals(ConstructedIds.DeckCard(expected.CoreDbfId), card),
                expected.CoreId + " DBF resolves to the identical " + expected.Id + " card");
            Check(ReferenceEquals(ConstructedIds.DeckCard(expected.DbfId), card), expected.Id + " DBF resolves to itself");
        }
    }

    private static void ValidateOfferLegality(GiftCase gift)
    {
        Game game = NewGame(gift.Class);
        Controller player = game.Player1;
        MatchRandomPool pool = Cards.RandomPool(game, PoolDestination.Hand, null, player);
        IReadOnlyList<Card> liveClassPool = pool.ClassOnly(gift.Class);
        Cards.Wild.TryGetValue(gift.Class, out IReadOnlyList<Card> frozenPool);
        foreach (Offer offer in gift.Offers)
        {
            Check(Cards.TryFromId(offer.Id, out Card card), gift.Id + " offer exists: " + offer.Id);
            Check(card.Implemented, gift.Id + " offer implemented: " + offer.Id);
            Check(card.Collectible && card.Type == CardType.SPELL && card.Class == gift.Class && card.Name == offer.Name && card.Cost == offer.Cost,
                $"{gift.Id} offer identity/cost/class: {offer.Id} ({offer.Name} {offer.Cost})");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && WildCatalog.IsConstructed(offer.Id),
                $"{gift.Id} offer is Wild deck legal: {offer.Id}");
            Check(CardClassRules.IsAllowedInDeck(card, gift.Class), $"{gift.Id} offer belongs to {gift.Class}: {offer.Id}");
            Check(!GenerationBans.Banned(card), $"{gift.Id} offer is generatable: {offer.Id}");
            bool inFrozen = frozenPool != null && frozenPool.Any(c => c.Id == offer.Id);
            bool inLive = liveClassPool.Any(c => c.Id == offer.Id);
            // CS2_092, CS2_046, CS2_013, CS2_012, CS2_234 and CS1_113 only exist in the legacy class pool in this
            // baseline; their current CORE_ printings are CORE_HIDDEN and absent from the pinned facts/catalog.
            // Illidan's Gift is a fixed three-way Discover. Fel Barrage (SW_040) is a modern Stormwind card kept
            // outside the frozen 110-card legacy DH generation pool (Black Temple replay membership), and Chaos
            // Nova (BT_235) is opted out of legacy random pools. Both are offered by this fixed Gift without being
            // random-generation pool members. Every other Gift offer is in a pool.
            bool fixedGiftOffer = gift.Id == "GIFT_08";
            Check(inFrozen || inLive || fixedGiftOffer, $"{gift.Id} offer is a generatable {gift.Class} Wild card: {offer.Id}");
        }
    }

    private static void ValidateBlocked()
    {
        Check(GiftCards.Blocked.Length == 0 && BlockedExpected.Length == 0, "no Gift remains blocked");
        Card felBarrage = Cards.FromId("SW_040");
        Card chaosStrike = Cards.FromId("CORE_BT_035");
        Card chaosNova = Cards.FromId("BT_235");
        Check(felBarrage.Implemented && felBarrage.Power?.PowerTask != null && WildCatalog.IsConstructed("SW_040"),
            "SW_040 Fel Barrage is implemented and Wild-legal");
        Check(chaosStrike.Implemented && Cards.IsFormatLegal(chaosStrike, FormatType.FT_WILD) && WildCatalog.IsConstructed("CORE_BT_035"),
            "CORE_BT_035 Chaos Strike is playable");
        Check(chaosNova.Implemented && chaosNova.Power?.PowerTask != null && WildCatalog.IsConstructed("BT_235")
            && Cards.FromId("CORE_BT_235").IsSameCardAs(chaosNova),
            "BT_235 and CORE_BT_235 share an executable rule");
    }

    private static Game NewGame(CardClass heroClass, string[] player1Deck = null)
    {
        string[] first = player1Deck ?? Enumerable.Repeat("CS2_182", 30).ToArray();
        var game = new Game(new GameConfig
        {
            RandomSeed = 31, StartPlayer = 1, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            EnableCorpses = heroClass == CardClass.DEATHKNIGHT,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = first.Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
        });
        game.StartGame();
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        game.Player1.BaseMana = 10;
        game.Player1.UsedMana = 0;
        return game;
    }

    private static void ClearHand(Controller player)
    {
        foreach (IPlayable card in player.HandZone.ToArray())
        {
            player.HandZone.Remove(card);
            player.SetasideZone.Add(card);
        }
    }

    private static PickResult Discover(GiftCase expected, int variantDbf, int offerIndex)
    {
        Card giftDefinition = Cards.FromId(expected.Id);
        Card resolved = ConstructedIds.DeckPrinting(variantDbf);
        Check(resolved.AssetId == variantDbf && resolved.IsSameCardAs(giftDefinition), $"{variantDbf} resolves to {expected.Id}");

        Game game = NewGame(expected.Class);
        Controller player = game.Player1;
        IPlayable gift = Generic.DrawCard(player, resolved);
        Check(gift != null && gift.Zone == player.HandZone && gift.Card.AssetId == variantDbf && gift.Cost == 1,
            expected.Id + " enters hand as a 1-Cost spell");
        Core2026Proof.PlayEntity(game, player, gift);

        Choice choice = player.Choice;
        Check(choice != null && choice.ChoiceType == ChoiceType.GENERAL && choice.Choices.Count == 3,
            expected.Id + " opens a three-way GENERAL Discover");
        Check(choice.SourceId == gift.Id, expected.Id + " Discover source is the Gift");
        IPlayable[] offers = choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        string[] offeredIds = offers.Select(c => c.Card.Id).ToArray();
        Check(offeredIds.SequenceEqual(expected.Offers.Select(o => o.Id)),
            expected.Id + " offers exactly " + string.Join(", ", expected.Offers.Select(o => o.Id)));
        foreach (IPlayable offer in offers)
        {
            Check(offer.Controller == player && offer.Zone == player.SetasideZone, expected.Id + " offer parked in set-aside");
            Check(offer[GameTag.CREATOR] == gift.Id, expected.Id + " offer records the Gift as creator");
            Check(offer.Card.Type == CardType.SPELL && offer.Card.Class == expected.Class, expected.Id + " offer is a class spell");
        }
        Check(player.HandZone.Count == 0, expected.Id + " is no longer in hand while the Discover is open");
        Check(gift.Zone != player.GraveyardZone && game.Resolution.HasSuspendedEffect,
            expected.Id + " spell resolution waits on the Discover");
        Check(game.GetPendingDecisions().Count == 1, expected.Id + " leaves one pending Discover decision");

        int pick = choice.Choices[offerIndex];
        PlayerDecisionProof.Answer(game, pick);
        IPlayable chosen = game.IdEntityDic[pick];
        Offer expectedOffer = expected.Offers[offerIndex];
        Check(player.Choice == null && !game.Resolution.HasSuspendedEffect, expected.Id + " Discover completes after choosing");
        Check(gift.Zone == player.GraveyardZone && player.NumSpellsPlayedThisGame == 1, expected.Id + " spell finishes once");
        Check(player.HandZone.Count == 1 && player.HandZone.Single().Id == chosen.Id,
            expected.Id + " chosen card is the only hand card");
        Check(chosen.Controller == player && chosen.Zone == player.HandZone && chosen.Card.Id == expectedOffer.Id,
            expected.Id + " chosen card is " + expectedOffer.Id);
        Check(chosen.Card.Name == expectedOffer.Name && chosen.Card.Cost == expectedOffer.Cost && chosen.Cost == expectedOffer.Cost,
            $"{expected.Id} chosen card keeps {expectedOffer.Name} cost {expectedOffer.Cost}");
        Check(chosen.Card.Type == CardType.SPELL && chosen.Card.Class == expected.Class && chosen.Card.Implemented,
            $"{expected.Id} chosen card is an implemented {expected.Class} spell");
        Check(TemporaryRules.IsTemporary(chosen) && chosen[TemporaryRules.Temporary] == 1,
            $"{expected.Id} chosen card is marked Temporary");
        Check(chosen.AppliedEnchantments.Count == 1 && chosen.AppliedEnchantments.Single().Card.Id == TemporaryHelperId,
            $"{expected.Id} chosen card carries exactly the Temporary helper");
        Check(!player.DiscardedEntities.Contains(chosen.Id), $"{expected.Id} chosen card is not discarded on grant");

        return new PickResult { Game = game, Player = player, Gift = gift, Chosen = chosen, Offered = offeredIds };
    }

    private static string DiscoverAndExpire(GiftCase expected, int variantDbf, int offerIndex)
    {
        PickResult result = Discover(expected, variantDbf, offerIndex);
        Game game = result.Game;
        Controller player = result.Player;
        IPlayable chosen = result.Chosen;
        int chosenId = chosen.Id;
        string signature = $"{expected.Id}: offers={string.Join(",", result.Offered)}; " +
            $"chosen={chosen.Card.Id}; cost={chosen.Cost}; temporary={TemporaryRules.IsTemporary(chosen)}";

        Core2026Proof.End(game);
        IPlayable expired = game.IdEntityDic[chosenId];
        Check(expired.Zone == player.GraveyardZone, $"{expected.Id} unplayed Temporary is discarded at end of controller turn");
        Check(player.DiscardedEntities.Count(id => id == chosenId) == 1 && player.LastCardDiscarded == chosenId,
            $"{expected.Id} end-of-turn discard recorded exactly once");
        Check(!TemporaryRules.IsTemporary(expired) && expired.AppliedEnchantments.Count == 0,
            $"{expected.Id} discarded Temporary clears its mark/helper");
        Check(player.HandZone.Count == 0, $"{expected.Id} hand is empty after the Temporary expires");
        return signature + "; discarded=true";
    }

    private static PickResult DiscoverForEffect(GiftCase gift, string offerId)
    {
        int index = Array.FindIndex(gift.Offers, o => o.Id == offerId);
        Check(index >= 0, gift.Id + " offers " + offerId);
        return Discover(gift, gift.DbfId, index);
    }

    private static void CastChosen(PickResult result, ICharacter target = null, int? chooseOne = null, int baseMana = 10, int extraUsed = 0)
    {
        Game game = result.Game;
        Controller player = result.Player;
        IPlayable card = result.Chosen;
        int cost = card.Cost;
        player.BaseMana = baseMana;
        player.UsedMana = 0;
        player.TemporaryMana = 0;
        PlayerTask task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id
            && (!chooseOne.HasValue || t.ChooseOne == chooseOne.Value));
        Check(task != null, "legal cast of discovered Temporary " + card.Card.Id);
        Check(game.Process(task), "cast accepted: " + card.Card.Id);
        game.DeathProcessingAndAuraUpdate();
        Check(player.UsedMana == cost + extraUsed, $"{card.Card.Id} paid its printed cost {cost}");
        Check(card.Zone == player.GraveyardZone, $"{card.Card.Id} spell reaches graveyard");
        Check(!TemporaryRules.IsTemporary(card) && card.AppliedEnchantments.Count == 0, $"{card.Card.Id} cast clears Temporary mark");
        Check(!player.DiscardedEntities.Contains(card.Id), $"{card.Card.Id} cast is not discarded as an unplayed Temporary");
    }

    private static void ExerciseOffer(GiftCase gift, Offer offer)
    {
        switch (offer.Id)
        {
            case "CORE_CS2_024": Frostbolt(gift); break;
            case "CORE_CS2_023": ArcaneIntellect(gift); break;
            case "CORE_CS2_029": Fireball(gift); break;
            case "CORE_BRM_013": QuickShot(gift); break;
            case "EX1_617": DeadlyShot(gift); break;
            case "EX1_537": ExplosiveShot(gift); break;
            case "RLK_057": DarkTransformation(gift); break;
            case "RLK_015": HowlingBlast(gift); break;
            case "RLK_024": DeathStrike(gift); break;
            case "CORE_EX1_619": Equality(gift); break;
            case "CORE_CS2_093": Consecration(gift); break;
            case "CS2_092": BlessingOfKings(gift); break;
            case "CORE_EX1_259": LightningStorm(gift); break;
            case "CORE_EX1_246": Hex(gift); break;
            case "CS2_046": Bloodlust(gift); break;
            case "CORE_CS2_108": Execute(gift); break;
            case "CORE_EX1_606": ShieldBlock(gift); break;
            case "EX1_407": Brawl(gift); break;
            case "CORE_OG_047": FeralRage(gift); break;
            case "CS2_013": WildGrowth(gift); break;
            case "CS2_012": Swipe(gift); break;
            case "CORE_EX1_302": MortalCoil(gift); break;
            case "CORE_EX1_309": SiphonSoul(gift); break;
            case "CORE_EX1_312": TwistingNether(gift); break;
            case "CORE_CS2_004": PowerWordShield(gift); break;
            case "CS2_234": ShadowWordPain(gift); break;
            case "CS1_113": MindControl(gift); break;
            case "SW_040": FelBarrage(gift); break;
            case "CORE_BT_035": ChaosStrike(gift); break;
            case "BT_235": ChaosNova(gift); break;
            default: throw new Exception("gift cards: no effect proof for " + offer.Id);
        }
    }

    private static void Frostbolt(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_CS2_024");
        CastChosen(r, r.Player.Opponent.Hero);
        Check(r.Player.Opponent.Hero.Damage == 3 && r.Player.Opponent.Hero.IsFrozen, "Frostbolt deals 3 and Freezes its target");
    }

    private static void ArcaneIntellect(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_CS2_023");
        int deck = r.Player.DeckZone.Count, hand = r.Player.HandZone.Count;
        CastChosen(r);
        Check(r.Player.DeckZone.Count == deck - 2 && r.Player.HandZone.Count == hand - 1 + 2
            && r.Player.HandZone.All(c => c.Card.Id == "CS2_182"), "Arcane Intellect draws two cards");
    }

    private static void Fireball(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_CS2_029");
        CastChosen(r, r.Player.Opponent.Hero);
        Check(r.Player.Opponent.Hero.Damage == 6, "Fireball deals 6 damage");
    }

    private static void QuickShot(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_BRM_013");
        int deck = r.Player.DeckZone.Count;
        Check(r.Player.HandZone.Count == 1, "Quick Shot is the only hand card");
        CastChosen(r, r.Player.Opponent.Hero);
        Check(r.Player.Opponent.Hero.Damage == 3, "Quick Shot deals 3 damage");
        Check(r.Player.DeckZone.Count == deck - 1 && r.Player.HandZone.Count == 1 && r.Player.HandZone.Single().Card.Id == "CS2_182",
            "Quick Shot draws one card when the hand is otherwise empty");
    }

    private static void DeadlyShot(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "EX1_617");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r);
        Check(enemy.Zone == r.Player.Opponent.GraveyardZone && r.Player.Opponent.BoardZone.Count == 0,
            "Deadly Shot destroys the enemy minion");
    }

    private static void ExplosiveShot(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "EX1_537");
        Minion left = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        Minion center = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        Minion right = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r, center);
        Check(center.Zone == r.Player.Opponent.GraveyardZone, "Explosive Shot deals 5 to the target");
        Check(left.Zone == r.Player.Opponent.BoardZone && right.Zone == r.Player.Opponent.BoardZone
            && left.Damage == 2 && right.Damage == 2, "Explosive Shot deals 2 to both adjacent minions");
    }

    private static void DarkTransformation(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "RLK_057");
        Minion undead = Core2026Proof.Summon(r.Player, "CS2_231");
        Check(undead.IsRace(Race.UNDEAD), "Dark Transformation target is Undead");
        CastChosen(r, undead);
        Check(undead.Zone == r.Player.BoardZone && undead.Card.Id == "RLK_057t" && undead.AttackDamage == 4 && undead.Health == 5
            && undead.IsRush && undead.IsRace(Race.UNDEAD), "Dark Transformation becomes a 4/5 Undead with Rush");
    }

    private static void HowlingBlast(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "RLK_015");
        Minion target = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        Minion other = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r, target);
        Check(target.Zone == r.Player.Opponent.BoardZone && target.Damage == 3 && target.IsFrozen,
            "Howling Blast deals 3 to the target and Freezes it");
        Check(other.Damage == 1 && r.Player.Opponent.Hero.Damage == 1, "Howling Blast deals 1 to every other enemy");
    }

    private static void DeathStrike(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "RLK_024");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        r.Player.Hero.Damage = 10;
        CastChosen(r, enemy);
        Check(enemy.Zone == r.Player.Opponent.GraveyardZone, "Death Strike deals 6 to a minion");
        Check(r.Player.Hero.Damage == 4, "Death Strike Lifesteal heals the hero for 6");
    }

    private static void Equality(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_EX1_619");
        Minion friend = Core2026Proof.Summon(r.Player, "CS2_182");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r);
        Check(friend.Health == 1 && enemy.Health == 1 && friend.AttackDamage == 4 && enemy.AttackDamage == 4,
            "Equality changes every minion's Health to 1");
    }

    private static void Consecration(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_CS2_093");
        Minion friend = Core2026Proof.Summon(r.Player, "CS2_182");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r);
        Check(r.Player.Opponent.Hero.Damage == 2 && enemy.Damage == 2 && enemy.Health == 3,
            "Consecration deals 2 to all enemies");
        Check(friend.Damage == 0 && friend.Health == 5, "Consecration leaves friendly minions untouched");
    }

    private static void BlessingOfKings(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CS2_092");
        Minion friend = Core2026Proof.Summon(r.Player, "CS2_231");
        CastChosen(r, friend);
        Check(friend.AttackDamage == 5 && friend.Health == 5, "Blessing of Kings gives +4/+4");
    }

    private static void LightningStorm(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_EX1_259");
        Minion friend = Core2026Proof.Summon(r.Player, "CS2_182");
        Minion enemy1 = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        Minion enemy2 = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r);
        Check(enemy1.Damage == 3 && enemy1.Health == 2 && enemy2.Damage == 3 && enemy2.Health == 2,
            "Lightning Storm deals fixed 3 to all enemy minions");
        Check(friend.Damage == 0 && r.Player.OverloadOwed == 1, "Lightning Storm spares friendly minions and Overloads (1)");
    }

    private static void Hex(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_EX1_246");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r, enemy);
        Check(enemy.Zone == r.Player.Opponent.BoardZone && enemy.Card.Id == "hexfrog" && enemy.AttackDamage == 0
            && enemy.Health == 1 && enemy.HasTaunt, "Hex becomes a 0/1 Frog with Taunt");
    }

    private static void Bloodlust(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CS2_046");
        Minion wisp = Core2026Proof.Summon(r.Player, "CS2_231");
        Minion yeti = Core2026Proof.Summon(r.Player, "CS2_182");
        CastChosen(r);
        Check(wisp.AttackDamage == 4 && yeti.AttackDamage == 7, "Bloodlust gives friendly minions +3 Attack this turn");
        Core2026Proof.End(r.Game);
        Check(wisp.AttackDamage == 1 && yeti.AttackDamage == 4, "Bloodlust's Attack bonus expires at end of turn");
    }

    private static void Execute(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_CS2_108");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        enemy.Damage = 2;
        CastChosen(r, enemy);
        Check(enemy.Zone == r.Player.Opponent.GraveyardZone, "Execute destroys a damaged enemy minion");
    }

    private static void ShieldBlock(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_EX1_606");
        int deck = r.Player.DeckZone.Count;
        CastChosen(r);
        Check(r.Player.Hero.Armor == 5, "Shield Block gains 5 Armor");
        Check(r.Player.DeckZone.Count == deck - 1 && r.Player.HandZone.Count == 1 && r.Player.HandZone.Single().Card.Id == "CS2_182",
            "Shield Block draws one card");
    }

    private static void Brawl(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "EX1_407");
        Core2026Proof.Summon(r.Player, "CS2_231");
        Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        Core2026Proof.Summon(r.Player.Opponent, "CS2_231");
        CastChosen(r);
        Check(r.Player.BoardZone.Count + r.Player.Opponent.BoardZone.Count == 1,
            "Brawl destroys all minions except exactly one");
    }

    private static void FeralRage(GiftCase gift)
    {
        PickResult attack = DiscoverForEffect(gift, "CORE_OG_047");
        CastChosen(attack, chooseOne: 1);
        Check(attack.Player.Hero.AttackDamage == 4, "Feral Rage's Spines branch gives the hero +4 Attack this turn");
        PickResult armor = DiscoverForEffect(gift, "CORE_OG_047");
        CastChosen(armor, chooseOne: 2);
        Check(armor.Player.Hero.Armor == 8, "Feral Rage's Scales branch gives the hero 8 Armor");
    }

    private static void WildGrowth(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CS2_013");
        CastChosen(r, baseMana: 5, extraUsed: 1);
        Check(r.Player.BaseMana == 6 && r.Player.UsedMana == 4,
            "Wild Growth gains one empty Mana Crystal (5 -> 6 maximum, 4 spent after the 3-Cost cast)");
    }

    private static void Swipe(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CS2_012");
        Minion yeti = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        Minion wisp = Core2026Proof.Summon(r.Player.Opponent, "CS2_231");
        CastChosen(r, r.Player.Opponent.Hero);
        Check(r.Player.Opponent.Hero.Damage == 4, "Swipe deals 4 to the target enemy hero");
        Check(yeti.Damage == 1 && yeti.Health == 4, "Swipe deals 1 to another enemy minion");
        Check(wisp.Zone == r.Player.Opponent.GraveyardZone, "Swipe's 1 damage kills another 1-Health enemy");
    }

    private static void MortalCoil(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_EX1_302");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_231");
        int deck = r.Player.DeckZone.Count;
        CastChosen(r, enemy);
        Check(enemy.Zone == r.Player.Opponent.GraveyardZone, "Mortal Coil deals 1 damage to a minion");
        Check(r.Player.DeckZone.Count == deck - 1 && r.Player.HandZone.Count == 1 && r.Player.HandZone.Single().Card.Id == "CS2_182",
            "Mortal Coil draws a card when the damage kills the minion");
    }

    private static void SiphonSoul(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_EX1_309");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        r.Player.Hero.Damage = 5;
        CastChosen(r, enemy);
        Check(enemy.Zone == r.Player.Opponent.GraveyardZone, "Siphon Soul destroys a minion");
        Check(r.Player.Hero.Damage == 2, "Siphon Soul restores 3 Health to the hero");
    }

    private static void TwistingNether(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_EX1_312");
        Core2026Proof.Summon(r.Player, "CS2_231");
        Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        BoardObject location = LocationProofs.Location(r.Player.Opponent);
        CastChosen(r);
        Check(r.Player.BoardZone.SlotCount == 0 && r.Player.Opponent.BoardZone.SlotCount == 0 && location.Zone != r.Player.Opponent.BoardZone,
            "Twisting Nether destroys all minions and locations on both boards");
    }

    private static void PowerWordShield(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_CS2_004");
        Minion friend = Core2026Proof.Summon(r.Player, "CS2_231");
        int deck = r.Player.DeckZone.Count;
        CastChosen(r, friend);
        Check(friend.AttackDamage == 1 && friend.Health == 3, "Power Word: Shield gives +2 Health");
        Check(r.Player.DeckZone.Count == deck - 1 && r.Player.HandZone.Count == 1 && r.Player.HandZone.Single().Card.Id == "CS2_182",
            "Power Word: Shield draws one card");
    }

    private static void ShadowWordPain(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CS2_234");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_120");
        Check(enemy.AttackDamage == 2 && enemy.Health == 3, "Shadow Word: Pain target has at most 3 Attack");
        CastChosen(r, enemy);
        Check(enemy.Zone == r.Player.Opponent.GraveyardZone, "Shadow Word: Pain destroys a minion with 3 or less Attack");
    }

    private static void MindControl(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CS1_113");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r, enemy);
        Check(enemy.Controller == r.Player && enemy.Zone == r.Player.BoardZone && r.Player.BoardZone.Contains(enemy)
            && !r.Player.Opponent.BoardZone.Contains(enemy), "Mind Control takes control of the enemy minion");
    }

    private static void FelBarrage(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "SW_040");
        Minion wisp = Core2026Proof.Summon(r.Player.Opponent, "CS2_231");
        Minion yeti = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        CastChosen(r);
        Check(wisp.Zone == r.Player.Opponent.GraveyardZone, "Fel Barrage's first 2 damage kills the lowest-Health 1/1");
        Check(yeti.Zone == r.Player.Opponent.BoardZone && yeti.Damage == 2,
            "Fel Barrage's second 2 damage goes to the next lowest-Health enemy");
        Check(r.Player.Opponent.Hero.Damage == 0, "Fel Barrage leaves the enemy hero alone while minions are lower");

        PickResult open = DiscoverForEffect(gift, "SW_040");
        CastChosen(open);
        Check(open.Player.Opponent.Hero.Damage == 4, "Fel Barrage hits the enemy hero twice when no minion is present");
    }

    private static void ChaosStrike(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "CORE_BT_035");
        int deck = r.Player.DeckZone.Count;
        CastChosen(r);
        Check(r.Player.Hero.AttackDamage == 2, "Chaos Strike gives the hero +2 Attack this turn");
        Check(r.Player.DeckZone.Count == deck - 1 && r.Player.HandZone.Count == 1 && r.Player.HandZone.Single().Card.Id == "CS2_182",
            "Chaos Strike draws one card");
    }

    private static void ChaosNova(GiftCase gift)
    {
        PickResult r = DiscoverForEffect(gift, "BT_235");
        Minion friend = Core2026Proof.Summon(r.Player, "CS2_182");
        Minion enemy = Core2026Proof.Summon(r.Player.Opponent, "CS2_182");
        Minion wisp = Core2026Proof.Summon(r.Player.Opponent, "CS2_231");
        CastChosen(r);
        Check(friend.Zone == r.Player.BoardZone && friend.Damage == 4 && enemy.Zone == r.Player.Opponent.BoardZone && enemy.Damage == 4,
            "Chaos Nova deals 4 damage to every surviving minion");
        Check(wisp.Zone == r.Player.Opponent.GraveyardZone, "Chaos Nova destroys a 1-Health minion");
        Check(r.Player.Opponent.Hero.Damage == 0 && r.Player.Hero.Damage == 0, "Chaos Nova leaves both heroes untouched");
    }
}
