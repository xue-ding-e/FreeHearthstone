using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class CompleteReprintTestsProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, message);

    [GroupProof("complete-reprint-tests")]
    internal static void Run()
    {
        CheckPairs(0);
        CheckPairs(ConstructedPrintings.Build);
        foreach (var check in new Action[] { Opening, SecretsAndCombat, HandAndBoard, Infuse, CombinedDiscover, Relics })
        {
            check();
            Console.WriteLine("PASS " + check.Method.Name);
        }
    }

    private static void CheckPairs(int build)
    {
        Card Resolve(Card card) => build == 0 ? card : ConstructedPrintings.Current(card);
        var rows = ConstructedIds.All.Where(r => r.Equivalent).ToArray();
        Check(rows.Length == 617, "258741 equivalent historical printings");
        var failures = new List<string>();
        var blocked = new List<string>();
        int plays = 0;

        foreach (var row in rows)
        {
            try
            {
                var card = Resolve(ConstructedIds.DeckPrinting(row.Dbf));
                var original = Resolve(row.TargetCard());
                Check(card != null && original != null, "missing definition");
                var expectedRarity = build == 0 ? original.Rarity : row.PrintingRarity ?? original.Rarity;
                Check(card.Rarity == expectedRarity && card.MaxAllowedInDeck == original.MaxAllowedInDeck,
                    "physical rarity and copy cap");
                bool admitted = WildCatalog.IsConstructed(row.Target);
                Check(WildCatalog.IsConstructed(row.Id) == admitted && card.Implemented == original.Implemented,
                    "historical admission must follow the effect definition");
                if (!admitted)
                {
                    Check(!Cards.IsFormatLegal(card, FormatType.FT_WILD), "missing effect accepted for a Wild match");
                    blocked.Add(row.Id);
                    continue;
                }

                Check(ReferenceEquals(card.Power, original.Power)
                    && card.PlayRequirements.OrderBy(x => x.Key).SequenceEqual(original.PlayRequirements.OrderBy(x => x.Key))
                    && card.SourceTargetingPredicate == original.SourceTargetingPredicate
                    && card.TargetingPredicate == original.TargetingPredicate
                    && card.TargetingAvailabilityPredicate == original.TargetingAvailabilityPredicate
                    && card.PlayAvailabilityPredicate == original.PlayAvailabilityPredicate
                    && card.ChooseOne == original.ChooseOne && card.CopyHandTrigger == original.CopyHandTrigger
                    && ReferenceEquals(card.Dormant, original.Dormant) && ReferenceEquals(card.HandProgress, original.HandProgress)
                    && card.Entourage.SequenceEqual(original.Entourage), "power, targets and dependencies");
                Check(LegacyGenerationV1.Entourage(card).SequenceEqual(LegacyGenerationV1.Entourage(original)),
                    "pinned entourage lookup");
                if (card.HandProgress != null)
                    Check(Cards.FromId(card.HandProgress.TargetId).Implemented, "missing in-hand upgrade");
                if (PoweredUp.HasCondition(card) != PoweredUp.HasCondition(original)) failures.Add(row.Id + " powered-up");
                if (StartOfGameRules.HasEffect(card) != StartOfGameRules.HasEffect(original)) failures.Add(row.Id + " start");
                // Zero plays the combined form on Choose One cards. Every separate option is also played.
                int branches = original.ChooseOne ? ChooseOneOptions.Resolve(original).Length : 0;
                if (original.ChooseOne)
                    Check(branches >= 2 && ChooseOneOptions.Resolve(card).SequenceEqual(ChooseOneOptions.Resolve(original)),
                        "option bodies and order");
                for (int mode = 0; mode <= branches; mode++)
                {
                    var expected = Exercise(original, original, mode, build);
                    var actual = Exercise(card, original, mode, build);
                    if (!expected.SequenceEqual(actual))
                    {
                        int i = Enumerable.Range(0, Math.Max(expected.Length, actual.Length))
                            .First(n => expected.ElementAtOrDefault(n) != actual.ElementAtOrDefault(n));
                        failures.Add($"{row.Id} mode {mode} expected {expected.ElementAtOrDefault(i)} actual {actual.ElementAtOrDefault(i)}");
                    }
                    plays++;
                }
            }
            catch (Exception error) { failures.Add(row.Id + " " + error); }
        }
        Console.WriteLine($"build={build} historical printings={rows.Length} admitted={rows.Length - blocked.Count} paired plays={plays} blocked={blocked.Count} {string.Join(" ", blocked)}");
        foreach (var failure in failures) Console.WriteLine(failure);
        Check(failures.Count == 0 && blocked.Count == 0, $"build={build} historical printings failed={failures.Count} blocked={blocked.Count}");
    }

    private static Game Start(CardClass hero = CardClass.MAGE, IEnumerable<string> deck = null, int build = 0)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 31, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            ConstructedBuild = build,
            Logging = false, History = true, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = hero, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = (deck ?? Enumerable.Repeat("CS2_182", 16)).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 16).ToList()
        });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    private static string[] Exercise(Card definition, Card original, int mode, int build)
    {
        var game = Start(deck: Enumerable.Repeat("CS2_182", 16).Append("CS2_023"), build: build);
        var p = game.Player1;
        p.Hero.Damage = 10;
        switch (original.Id)
        {
            case "EX1_622": Summon(p.Opponent, "CS2_200"); break;
            case "ICC_233": case "ICC_221": Play(game, p, "CS2_106"); break;
            case "ICC_213": Kill(game, Summon(p, "CS2_231")); break;
            case "ICC_052": Summon(p, "FP1_007"); break;
            case "ICC_090": Play(game, p, "EX1_241", p.Opponent.Hero); break;
            case "REV_842": Summon(p, "CS2_101t"); break;
        }
        p.UsedMana = 0;
        Summon(p, "CS2_120").Damage = 1;
        Summon(p.Opponent, "CS2_182").Damage = 1;
        var source = Add(p, definition.Id);
        Check(ReferenceEquals(source.Card, definition), "wrong printing bound at draw for " + definition.Id);
        var copy = Generic.Copy(p, p.Hero, source, Zone.HAND);
        Check(copy.Id != source.Id && copy.Card.AssetId == definition.AssetId && copy.Card.Id == definition.Id
            && copy.Card.Rarity == definition.Rarity && copy.Zone == p.HandZone, "physical hand copy");
        if (original.ChooseOne)
        {
            var branches = copy.ChooseOnePlayables;
            Check(branches.Length >= 2 && branches.All(b => b[GameTag.PARENT_CARD] == copy.Id && b[GameTag.CREATOR] == copy.Id)
                && branches.Select(b => b.Card.Id).SequenceEqual(source.ChooseOnePlayables.Select(b => b.Card.Id)),
                "independent branches");
            if (mode == 0) copy[GameTag.CHOOSE_BOTH] = 1;
        }
        var options = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == copy.Id)
            .OrderByDescending(t => t.Target?.Controller == p.Opponent).ThenBy(t => t.Target?.Id ?? 0).ToArray();
        bool powered = PoweredUp.IsMet(copy);
        var task = options.FirstOrDefault(t => mode == 0 ? t.ChooseOne <= 0 : t.ChooseOne == mode);
        Check(task != null && game.Process(task), "no legal play mode=" + mode + " cost=" + copy.Cost);
        var result = new List<string> { powered.ToString(), string.Join(",", options.Select(t => (t.ChooseOne, t.Target?.Id))) };
        ResolveOffers(game, result);
        result.Add($"trigger={copy.ActivatedTrigger != null} aura={copy.OngoingEffect != null}");
        if (copy is Minion dying && dying.Zone == p.BoardZone && dying.HasDeathrattle && game.State == State.RUNNING)
        {
            Kill(game, dying);
            ResolveOffers(game, result);
        }

        if (game.State == State.RUNNING && game.CurrentPlayer == p && p.Choice == null)
            End(game);

        result.Add($"state={game.State} turn={game.Turn} current={game.CurrentPlayer.Id}");
        // Ignore only static print metadata on the tested pair. Do not normalize
        // other cards, effect payloads or references to a different entity.
        foreach (var e in new IEntity[] { p, p.Opponent }.Concat(game.IdEntityDic.Values.OrderBy(e => e.Id)))
        {
            var name = e.Card.Id == definition.Id ? original.Id : e.Card.Id;
            if (e.Card.Id == definition.Id)
                Check(e.Card.Rarity == definition.Rarity, "definition lost its physical rarity");
            // Compare the tested alias to the original's printed rarity only
            // after checking its own value. Preserve runtime overrides and any
            // unrelated original copies used as board or deck fixtures.
            int Value(GameTag k) => k == GameTag.RARITY && e.Card.Id == definition.Id &&
                !e.NativeTags.ContainsKey(k) ? (int)original.Rarity : e[k];
            var tags = e.Card.Tags.Keys.Concat(e.NativeTags.Keys).Distinct().OrderBy(k => k)
                .Where(k => Value(k) != 0 && (name != original.Id || k != GameTag.CARD_SET && (int)k != 1413));
            result.Add($"{e.Id} {name} " + string.Join(",", tags.Select(k => $"{(int)k}={Value(k)}")));
        }
        return result.ToArray();
    }

    private static void ResolveOffers(Game game, List<string> result)
    {
        for (int i = 0; game.CurrentPlayer.Choice is { } choice && game.State == State.RUNNING; i++)
        {
            Check(i < 12, "choice did not finish");
            result.Add("offer " + string.Join(",", choice.Choices));
            PlayerDecisionProof.Answer(game, choice.Choices.First());
        }
    }

    private static IEnumerable<Game> Fork(Game game) =>
        new[] { game, game.CloneExact(history: true), Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools) };

    private static void Opening()
    {
        foreach (bool eligible in new[] { true, false })
        {
            var even = new[] { "CORE_GIL_692", eligible ? "CS2_182" : "CS2_189" }.Concat(Enumerable.Repeat("CS2_182", 12));
            var odd = new[] { "CORE_GIL_826", eligible ? "CS2_189" : "CS2_182" }.Concat(Enumerable.Repeat("CS2_189", 12));
            var opening = B15GameSetupProof.Opening(even.ToArray(), odd.ToArray());
            foreach (var game in Fork(opening))
            {
                B15GameSetupProof.Kept(game);
                var first = game.Player1;
                Check(first.Hero.HeroPower.Cost == (eligible ? 1 : 2)
                    && game.Player2.Hero.HeroPower.Card.Id == (eligible ? "AT_132_MAGE" : "CS2_034"),
                    "CORE_GIL_692 / CORE_GIL_826 parity captured before the deal");
            }

            var deck = new[] { "CORE_SW_448", "CORE_EX1_622", eligible ? "CORE_CS2_234" : "CS1_130" }
                .Concat(Enumerable.Repeat("CS2_182", 12));
            var priest = Start(CardClass.PRIEST, deck);
            var p = priest.CurrentPlayer;
            Check((p.Hero.HeroPower.Card.Id != "CS1h_001") == eligible, "CORE_SW_448 checks spell schools");
            if (eligible)
                Check(priest.Process(HeroPowerTask.Any(p, p.Opponent.Hero)) && p.Opponent.Hero.Damage == 2,
                    "CORE_SW_448 replacement deals two damage");
        }
    }

    private static void SecretsAndCombat()
    {
        var game = Start();
        var owner = game.Player1;
        var secret = Play(game, owner, "CORE_EX1_130");
        End(game);
        foreach (var g in Fork(game))
        {
            var p = g.CurrentPlayer;
            var attacker = Summon(p, "CS2_182");
            Attack(g, attacker, p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 0 && attacker.Damage == 2 && p.Opponent.SecretZone.Count == 0
                && g.IdEntityDic[secret.Id].Zone == p.Opponent.GraveyardZone, "CORE_EX1_130 intercepts once");
            Check(g.PowerHistory.Last.OfType<SabberStoneCore.Kettle.PowerHistoryBlockStart>().Any(b =>
                b.Source == secret.Id && b.BlockType == BlockType.TRIGGER && b.TriggerKeyword == (int)GameTag.SECRET),
                "CORE_EX1_130 reports the secret trigger on its physical source");
        }

        game = Start();
        owner = game.Player1;
        Play(game, owner, "CORE_ICC_236");
        var victim = Summon(owner.Opponent, "CS2_182");
        victim.IsFrozen = true;
        Check(game.Process(HeroAttackTask.Any(owner, victim)) && victim.Zone == owner.Opponent.GraveyardZone,
            "CORE_ICC_236 destroys a frozen minion after dealing damage");
    }

    private static void HandAndBoard()
    {
        var game = Start();
        var p = game.Player1;
        var clergy = (Minion)Play(game, p, "CORE_CS3_014");
        Play(game, p, "CORE_CS2_092", clergy);
        Check(clergy.AttackDamage == 5 && clergy.Health == 7, "CORE_CS2_092 enchantment");
        foreach (var g in Fork(game))
        {
            var owner = g.CurrentPlayer;
            var body = (Minion)g.IdEntityDic[clergy.Id];
            Check(body.Card.Id == "CORE_CS3_014" && body.Health == 7, "restored enchanted printing");
            int drawn = owner.NumCardsDrawnThisTurn;
            body.Damage = 3;
            Play(g, owner, "CORE_CS2_117", body);
            Check(body.Health == 7 && owner.NumCardsDrawnThisTurn == drawn, "exact heal is not Overheal");
            Play(g, owner, "CORE_CS2_117", body);
            Check(owner.NumCardsDrawnThisTurn == drawn + 1, "CORE_CS3_014 draws on overhealing battlecry");
        }

        game = Start();
        p = game.Player1;
        var egg = (Minion)Play(game, p, "CORE_FP1_007");
        var biscuit = Add(p, "CORE_DED_009");
        Check(game.Process(TradeCardTask.Any(p, biscuit)) && egg.IsRush && biscuit.Zone == p.DeckZone,
            "CORE_DED_009 trade grants Rush");
        Kill(game, egg);
        var token = p.BoardZone.Interactable.Single();
        Check(token.AttackDamage == 4 && token.Health == 4, "CORE_FP1_007 deathrattle");
        var first = Summon(p, "REV_014");
        var second = Summon(p, "CORE_REV_014");
        Check(!first.HasStealth && !second.HasStealth && token.HasStealth, "REV_014 excludes both printings");

        game = Start(deck: new[] { "CS2_182", "CS2_120", "CS2_189", "CS2_231", "CS2_106", "CS2_117" });
        p = game.Player1;
        p.Hero.Damage = 10;
        var reno = Add(p, "CORE_LOE_011");
        Check(PoweredUp.IsMet(reno), "CORE_LOE_011 hand predicate");
        PlayEntity(game, p, reno);
        Check(p.Hero.Damage == 0, "CORE_LOE_011 battlecry");
    }

    private static void Infuse()
    {
        var game = Start();
        var p = game.Player1;
        var held = Add(p, "CORE_REV_013");
        for (int i = 0; i < 4; i++) Kill(game, Summon(p, "CS2_231"));
        foreach (var g in Fork(game))
        {
            var owner = g.CurrentPlayer;
            var before = g.IdEntityDic[held.Id];
            Check(before.Card.AssetId == 118051 && before[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "CORE_REV_013 keeps its physical printing and remaining counter");
            Kill(g, Summon(owner, "CS2_231"));
            var upgraded = g.IdEntityDic[held.Id];
            Check(upgraded.Card.Id == "REV_013t" && upgraded.Card.AssetId == 79561, "Infuse uses the official token");
            PlayEntity(g, owner, upgraded, owner.Opponent.Hero);
            Check(owner.Opponent.Hero.Damage == 5, "infused battlecry");
        }
    }

    private static void CombinedDiscover()
    {
        var deck = Enumerable.Repeat("CS2_182", 16).Append("CS2_023");
        var game = Start(CardClass.DRUID, deck);
        var source = Add(game.CurrentPlayer, "CORE_REV_311");
        source[GameTag.CHOOSE_BOTH] = 1;
        PlayEntity(game, game.CurrentPlayer, source);
        foreach (var g in Fork(game))
        {
            var p = g.CurrentPlayer;
            var minion = p.Choice.Choices.Single();
            Check(g.IdEntityDic[minion].Card.Id == "CS2_182", "CORE_REV_311 first Discover");
            PlayerDecisionProof.Answer(g, minion);
            foreach (var resumed in Fork(g))
            {
                var owner = resumed.CurrentPlayer;
                int before = owner.HandZone.Count;
                var spell = owner.Choice.Choices.Single();
                Check(resumed.IdEntityDic[spell].Card.Id == "CS2_023", "CORE_REV_311 second Discover");
                PlayerDecisionProof.Answer(resumed, spell);
                Check(owner.Choice == null && owner.BoardZone.Interactable.Single().Card.Id == "CS2_182"
                    && owner.HandZone.Count == before + 2 && resumed.IdEntityDic[source.Id].Zone == owner.GraveyardZone,
                    "CORE_REV_311 sequential decisions summon and cast exactly once");
            }
        }
    }

    private static void Relics()
    {
        var game = Start(CardClass.DEMONHUNTER);
        var vault = LocationProofs.Play(game.CurrentPlayer, "CORE_REV_942");
        LocationProofs.Use(vault);
        foreach (var g in Fork(game))
        {
            var p = g.CurrentPlayer;
            Play(g, p, "CORE_REV_943");
            var spirits = p.BoardZone.Interactable;
            Check(spirits.Length == 4 && spirits.All(m => m.Health == 1 && m.AttackDamage == 1),
                "CORE_REV_942 doubles CORE_REV_943 without double-counting improvement");
            var victim = Summon(p.Opponent, "CS2_182");
            Play(g, p, "REV_834");
            Check(victim.Damage == 4, "original Relic sees the previous historical play");
            int before = p.HandZone.Count;
            Play(g, p, "CORE_REV_508");
            Check(p.HandZone.Count == before + 2 && p.HandZone.Skip(before).All(x => x.Cost == 1),
                "CORE_REV_508 third Relic draws and discounts by three");
        }
    }
}
