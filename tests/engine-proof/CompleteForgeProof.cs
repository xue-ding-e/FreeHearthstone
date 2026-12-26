using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

internal static class CompleteForgeProof
{
    private const string Yeti = "CS2_182";
    private const string Ogre = "CS2_200";
    private const string Ignis = "TTN_751";
    private const string Chogall = "YOG_530";
    private const string Coin = "GAME_005";

    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, message);

    [GroupProof("complete-forge")]
    internal static void Run()
    {
        foreach (var (id, dbf) in new[] { (Ignis, 98520), (Chogall, 101841) })
        {
            var card = Cards.FromId(id);
            Check(card.AssetId == dbf && card.Implemented && card.Collectible &&
                Cards.IsFormatLegal(card, FormatType.FT_WILD), id + " identity and Wild availability");
        }
        var failed = new List<string>();
        void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("PASS complete-forge " + name); }
            catch (Exception error) { failed.Add(name); Console.WriteLine("FAIL " + name + " " + error); }
        }
        Test("Ignis gate and repeated crafting", Gate);
        Test("Ignis choices, copies and saves", Saves);
        Test("Ignis 75 combinations", Combinations);
        Test("Cho'gall opening", Opening);
        foreach (var dbf in new[] { 95096, 95098, 95085, 95106, 95226, 98543, 105444, 95225, 98140, 98134,
                     95108, 95087, 95222, 98122, 95224, 101720, 101723, 101799, 101740 })
            Test(Cards.FromAssetId(dbf).Id, () => Anomaly(dbf));
        Check(failed.Count == 0, "complete-forge failures " + string.Join(", ", failed));
    }

    private static Game Start(int seed = 1, int rule = 0, int decks = 0, bool skip = true, bool history = true,
        CardClass hero = CardClass.MAGE)
    {
        List<Card> Deck(string id, bool include)
        {
            var cards = Enumerable.Repeat(Cards.FromId(id), 30).ToList();
            if (include) cards[0] = Cards.FromId(Chogall);
            if (rule == 101740) cards[15] = Cards.FromId("CS2_231");
            return cards;
        }
        var g = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, SkipMulligan = skip, Shuffle = false, History = history,
            FormatType = FormatType.FT_WILD, Player1HeroClass = hero, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Deck(Yeti, decks >= 1), Player2Deck = Deck(Ogre, decks >= 2),
            Player1Loadout = rule == 0 ? null : new[] { Cards.FromAssetId(rule).Id }
        });
        g.StartGame();
        return g;
    }

    private static Game Reload(Game g) => Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
    private static IPlayable[] Offers(Game g)
    {
        var ids = g.CurrentPlayer.Choice?.Choices;
        Check(ids?.Count == 3, "three choices pending");
        var options = ids.Select(i => g.IdEntityDic[i]).ToArray();
        Check(options.Select(o => o.Card.AssetId).Distinct().Count() == 3 &&
            options.All(o => o.Card.Implemented && !o.Card.Collectible), "distinct implemented tokens");
        return options;
    }
    private static void Answer(Game g, int dbf) =>
        PlayerDecisionProof.Answer(g, Offers(g).Single(o => o.Card.AssetId == dbf).Id);

    private static Game Forged(int seed)
    {
        var g = Start(seed);
        var p = g.CurrentPlayer;
        p.BaseMana = 10;
        var forge = Add(p, "TTN_724");
        Check(g.Process(p.Options().OfType<ForgeCardTask>().Single(t => t.Source == forge)), "legal Forge");
        return g;
    }

    private static void Gate()
    {
        var g = Start();
        Play(g, g.CurrentPlayer, Ignis);
        Check(g.CurrentPlayer.Choice == null && !g.CurrentPlayer.HandZone.OfType<Weapon>().Any(), "no Forge");
        g = Forged(4);
        End(g);
        Play(g, g.CurrentPlayer, Ignis);
        Check(g.CurrentPlayer.Choice == null, "opposing Forge does not count");
        End(g);
        g = Reload(g);
        var p = g.CurrentPlayer;
        Summon(p, "LOE_077");
        Play(g, p, Ignis);
        for (int i = 0; i < 6; i++) PlayerDecisionProof.Answer(g, Offers(g)[0].Id);
        Check(p.HandZone.OfType<Weapon>().Count() == 2 && p.Choice == null, "two separate crafts");
    }

    private static void Saves()
    {
        var g = Forged(7);
        Play(g, g.CurrentPlayer, Ignis);
        for (int stage = 0; stage < 3; stage++)
        {
            var offers = Offers(g).Select(p => p.Card.AssetId).ToArray();
            var clone = g.CloneExact(history: true);
            g = Reload(g);
            Check(offers.SequenceEqual(Offers(g).Select(p => p.Card.AssetId)) &&
                offers.SequenceEqual(Offers(clone).Select(p => p.Card.AssetId)), "pending offers persist");
            Answer(g, offers[1]);
            Answer(clone, offers[1]);
            if (stage < 2) Check(Offers(g).Select(p => p.Card.AssetId).SequenceEqual(
                Offers(clone).Select(p => p.Card.AssetId)), "next offers deterministic");
        }
        var owner = g.CurrentPlayer;
        var original = owner.HandZone.OfType<Weapon>().Single();
        Generic.Copy(owner, owner.Hero, original, Zone.HAND);
        g = Reload(g);
        var p = g.CurrentPlayer;
        var copies = p.HandZone.OfType<Weapon>().ToArray();
        Check(copies.Length == 2 && copies.All(copy => copy.Card.Text == original.Card.Text &&
            copy[GameTag.MODULAR_ENTITY_PART_1] == original[GameTag.MODULAR_ENTITY_PART_1] &&
            copy[GameTag.MODULAR_ENTITY_PART_2] == original[GameTag.MODULAR_ENTITY_PART_2]), "composed copies");
        PlayEntity(g, p, copies[1], copies[1].Card.MustHaveTargetToPlay ? p.Opponent.Hero : null);
        g = Reload(g);
        Check(g.CurrentPlayer.Hero.Weapon.Card.Text == original.Card.Text, "equipped weapon persists");
        Strike(g, g.CurrentOpponent.Hero);
        p = g.CurrentPlayer;
        var stack = new TaskStack();
        new CopyTask(EntityType.WEAPON, Zone.HAND, addToStack: true).Process(g, p, p.Hero, null, stack);
        var returned = (Weapon)stack.Playables.Single();
        Check(returned.Zone == p.HandZone && returned.Durability == original.Durability &&
            returned.Card.Text == original.Card.Text && returned.Card.Power.Trigger == p.Hero.Weapon.Card.Power.Trigger,
            "equipped copy has full durability and the same recipe");
        PlayEntity(g, p, returned, returned.Card.MustHaveTargetToPlay ? p.Opponent.Hero : null);
        Check(p.Hero.Weapon == returned, "equipped copy playable");
    }

    private static void Strike(Game g, ICharacter target)
    {
        var attack = g.CurrentPlayer.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target == target);
        Check(attack != null && g.Process(attack), "hero attack accepted");
    }

    private static void Combinations()
    {
        int[] traits = { 96486, 96488, 96489, 96490, 100075 };
        int[][] rows = { new[] { 96491, 96492, 100079, 100085, 100090 },
            new[] { 100088, 100077, 100080, 100086, 100091 }, new[] { 100089, 100078, 100081, 100087, 100092 } };
        var seen = new HashSet<(int, int, int)>();
        // Branch only at actual offered choices. Each distinct combination is equipped and exercised once.
        for (int seed = 1; seed <= 32 && seen.Count < 75; seed++)
        {
            var start = Forged(seed);
            Play(start, start.CurrentPlayer, Ignis);
            Check(Offers(start).Select(o => o.Card.AssetId).SequenceEqual(new[] { 96479, 96480, 96481 }), "tiers");
            for (int tier = 0; tier < 3; tier++)
            {
                var blank = start.CloneExact(history: true);
                Answer(blank, 96479 + tier);
                foreach (var trait in Offers(blank).Select(p => p.Card.AssetId))
                {
                    Check(traits.Contains(trait), "trait belongs to first pool");
                    var chosen = blank.CloneExact(history: true);
                    Answer(chosen, trait);
                    foreach (var effect in Offers(chosen).Select(p => p.Card.AssetId))
                    {
                        int column = Array.IndexOf(rows[tier], effect);
                        Check(column >= 0, "effect matches tier");
                        if (!seen.Add((tier, trait, effect))) continue;
                        var g = chosen.CloneExact(history: true);
                        Answer(g, effect);
                        try { Exercise(tier == 0 ? Reload(g) : g, tier, trait, column); }
                        catch (Exception ex) { throw new Exception($"tier {tier}, {trait}, {effect}", ex); }
                    }
                }
            }
        }
        Check(seen.Count == 75, "all combinations covered " + seen.Count);
    }

    private static void Exercise(Game g, int tier, int trait, int column)
    {
        var p = g.CurrentPlayer;
        var foe = g.CurrentOpponent;
        var w = p.HandZone.OfType<Weapon>().Single();
        int attack = new[] { 2, 3, 5 }[tier];
        int amount = 2 << tier;
        Check(w.Cost == new[] { 1, 5, 10 }[tier] && w.Durability == 2 * (tier + 1) &&
            w.AttackDamage == attack && g.CurrentPlayer.Choice == null, "printed weapon stats");
        p.Hero.Damage = 16;
        var left = Summon(foe, Ogre);
        var middle = Summon(foe, Ogre);
        var right = Summon(foe, Ogre);
        Check(w.Card.MustHaveTargetToPlay == (column == 3), "targeting specific to Jotun");
        PlayEntity(g, p, w, column == 3 ? foe.Hero : null);
        Check(foe.Hero.Damage == (column == 3 ? 2 * (tier + 1) : 0), "targeted Battlecry");
        int health = p.Hero.Health, hand = p.HandZone.Count, deck = p.DeckZone.Count;
        Strike(g, middle);
        Check(w.Durability == 2 * tier + 1, "one durability spent");
        Check((middle.Zone == foe.GraveyardZone) == (trait == 96486), "poison");
        Check(left.Damage == (trait == 96490 ? attack : 0) && left.Damage == right.Damage, "cleave");
        Check(p.Hero.Health == health - (trait == 100075 ? 0 : 6) + (trait == 96488 ? attack : 0),
            "attack immunity / Lifesteal");
        Check(p.Hero.Armor == (column == 1 ? amount : 0), "armor");
        Check(p.HandZone.Count == hand + (column == 4 ? tier + 1 : 0), "draw count");
        if (column == 2) Check(p.BoardZone.LastInteractable.Card.Cost == amount, "Mimiron summon");
        if (trait == 96489)
        {
            Strike(g, foe.Hero);
            Check(p.Hero.Armor == (column == 1 ? amount * 2 : 0), "armor after second swing");
            int draws = column == 4 ? 2 * (tier + 1) : 0;
            Check(p.HandZone.Count == Math.Min(hand + draws, p.HandZone.Capacity) &&
                p.DeckZone.Count == deck - draws, "second draw including overdraw and last charge");
            if (column == 2) Check(p.BoardZone.CountInteractable() == 3, "summon after second swing");
        }
        else Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK), "no second swing");
        if (p.Hero.Weapon != null) { p.Hero.Weapon.ToBeDestroyed = true; g.DeathProcessingAndAuraUpdate(); }
        Check(p.Hero.Weapon == null && !p.Hero.HasWindfury && p.Hero[GameTag.IMMUNE_WHILE_ATTACKING] == 0,
            "no equipped bonuses after destruction");
        Check(foe.Hero.Damage == (column == 3 ? 2 * (tier + 1) : 0) + (trait == 96489 ? attack : 0)
            + (column == 0 ? amount / 2 : 0), "deathrattle damage");
        if (trait == 96488 && column == 0) Check(p.Hero.Health == health - 6 + attack + 3 * (amount / 2) + amount / 2,
            "Lifesteal deathrattle heals per enemy");
        if (trait == 96486 && column == 0) Check(left.IsDead && right.IsDead, "poisonous deathrattle");
    }

    private static void Opening()
    {
        static int Reveals(Game g) => g.FirstPlayer.SetasideZone.Count(p => p.Card[(GameTag)2895] != 0);
        Check(Reveals(Start(skip: false)) == 0, "no source");
        var results = new HashSet<int>();
        for (int seed = 1; seed <= 8; seed++)
        {
            var both = Start(seed, decks: 2, skip: false);
            Check(Reveals(both) == 1 && both.FirstPlayer.Choice != null &&
                both.FirstPlayer.SetasideZone.Single(p => p.Card[(GameTag)2895] != 0)[StartOfGameRules.Pending] == 1,
                "one public rule pending before mulligan");
            results.Add(Reveals(Start(seed, decks: 1, skip: false)));
        }
        Check(results.SetEquals(new[] { 0, 1 }), "single-source hit and miss");
        var pending = Reload(Start(decks: 2, skip: false));
        var rule = pending.FirstPlayer.SetasideZone.Single(card => card.Card[(GameTag)2895] != 0);
        foreach (var player in new[] { pending.FirstPlayer, pending.FirstPlayer.Opponent })
            Check(pending.Process(ChooseTask.Mulligan(player, player.Choice.Choices.ToList())), "keep opening");
        pending.MainBegin();
        Check(Reveals(pending) == 1 && rule.NativeTags[StartOfGameRules.Pending] == -1,
            "same saved rule resolved after mulligan");
        var game = Start(decks: 2);
        var c = game.FirstPlayer;
        Check(Reveals(game) == 1 && !c.SetasideZone.Any(p => p[StartOfGameRules.Pending] == 1), "resolved once");
        game = Start();
        c = game.CurrentPlayer;
        c.Hero.Damage = 8;
        var body = (Minion)Play(game, c, Chogall);
        Check(body.HasTaunt && Reveals(game) == 0, "generated body has Taunt, no late anomaly");
        Attack(game, body, c.Opponent.Hero);
        Check(c.Hero.Damage == 2, "Lifesteal body");
    }

    private static void Anomaly(int dbf)
    {
        var rule = Cards.FromAssetId(dbf);
        Check(rule.Implemented && rule[(GameTag)2895] == 1 && StartOfGameRules.HasEffect(rule), "installed anomaly");
        var g = Reload(Start(rule: dbf));
        var p = g.CurrentPlayer;
        var q = g.CurrentOpponent;
        static int Count(Controller c, string id) => c.HandZone.Count(card => card.Card.IsSameCardAs(Cards.FromId(id)));
        switch (dbf)
        {
            case 95096:
                Check(p.Hero.HeroPower.Card.AssetId == 2739 && q.Hero.HeroPower.Card.AssetId == 2745, "upgrade both");
                foreach (var (hero, upgrade) in new[]
                {
                    (CardClass.DRUID, 2737), (CardClass.HUNTER, 2738), (CardClass.PALADIN, 2740),
                    (CardClass.PRIEST, 2741), (CardClass.ROGUE, 2743), (CardClass.SHAMAN, 2742),
                    (CardClass.WARLOCK, 2744), (CardClass.DEMONHUNTER, 60483), (CardClass.DEATHKNIGHT, 79943)
                })
                {
                    var power = Start(rule: dbf, hero: hero).FirstPlayer.Hero.HeroPower;
                    Check(power.Card.AssetId == upgrade && power.Power.PowerTask != null, "upgraded " + hero);
                }
                break;
            case 95098:
                Check(p.BaseMana == 2 && q.BaseMana == 1, "extra crystal");
                break;
            case 95085:
                Check(Count(p, "OG_134") == 1 && Count(q, "OG_134") == 1 &&
                    Cards.FromId("OG_134").Power.PowerTask != null, "both receive Yogg-Saron");
                break;
            case 95106:
                Check(p.DeckZone.Count == 24 && q.DeckZone.Count == 24, "two extra actual draws");
                break;
            case 95226:
                Check(p.Hero.Health == 35 && q.Hero.Health == 35, "health increase");
                break;
            case 98543:
                Check(Count(q, "OG_123") == 2 && p.HandZone.Count == 6, "two Shifters each");
                End(g);
                Check(Count(q, "OG_123") == 0 && q.HandZone.Count == 8, "Shifters transform on owner turn");
                break;
            case 105444:
                Check(Count(p, "TTN_922") == 1 && Count(q, "TTN_922") == 1, "Gear Shift both");
                PlayEntity(g, p, p.HandZone.Single(card => card.Card.AssetId == 97215));
                Check(p.HandZone.Count == 5 && p.DeckZone.Count == 25, "Gear Shift shuffles two and draws three");
                break;
            case 95225:
                Check(Count(q, Yeti) == 2 && Count(p, Ogre) + Count(p, Coin) == 2, "simultaneous opposing copies");
                break;
            case 98140:
                Check(p.DeckZone.Concat(q.HandZone).All(card => card[GameTag.PREMIUM] == 1)
                    && Add(Reload(g).CurrentPlayer, Ogre)[GameTag.PREMIUM] == 1, "existing and future golden");
                break;
            case 98134:
                Check(p.HandZone.Count(card => card.Cost == 3) == 3 && p.HandZone.Last().Cost == 4 &&
                    q.HandZone.Count(card => card.Cost == 5) == 4, "opening discount excludes first draw");
                break;
            case 95108:
                Check(p.Hero.HeroPower.Cost == 1 && q.Hero.HeroPower.Cost == 1, "power discount");
                Play(g, p, "TTN_717");
                Check(p.Hero.HeroPower.Cost == 0, "replacement power discounted");
                break;
            case 95087:
            case 95222:
                int before = p.HandZone.Count;
                End(g);
                Check(p.HandZone.Count == before + 1 && Count(p, Coin) == (dbf == 95222 ? 1 : 0), "unspent mana");
                q.UsedMana = q.BaseMana;
                before = q.HandZone.Count;
                End(g);
                Check(q.HandZone.Count == before, "nothing at zero mana");
                break;
            case 98122:
                var a = Summon(p, Yeti);
                var b = Summon(q, Yeti);
                End(g);
                Check(a.Health == 6 && b.Health == 5, "active side only");
                End(g);
                Check(a.Health == 6 && b.Health == 6, "persistent and symmetric");
                break;
            case 95224:
                int n = p.DeckZone.Count;
                Play(g, p, Coin);
                Play(g, p, "CS2_231");
                Check(p.DeckZone.Count == n + 1 && p.DeckZone.Count(x => x.Card.IsSameCardAs(Cards.FromId(Coin))) == 1,
                    "first card only");
                End(g);
                End(g);
                n = p.DeckZone.Count;
                Play(g, p, Yeti);
                Check(p.DeckZone.Count == n + 1, "first play resets");
                var noHistory = Start(rule: dbf, history: false);
                n = noHistory.CurrentPlayer.DeckZone.Count;
                Play(noHistory, noHistory.CurrentPlayer, Coin);
                Check(noHistory.CurrentPlayer.DeckZone.Count == n + 1, "rule without presentation history");
                break;
            case 101720:
                Check(p.Hero.AttackDamage == 1 && q.Hero.AttackDamage == 0, "active attack bonus");
                Strike(g, q.Hero);
                End(g);
                Check(p.Hero.AttackDamage == 0 && q.Hero.AttackDamage == 1, "attack passes");
                break;
            case 101723:
            case 101799:
                string id = dbf == 101723 ? Yeti : "CS2_029";
                var one = Add(p, id);
                var two = Add(p, id);
                g.AuraUpdate();
                Check(one.Cost == 3 && two.Cost == 3, "first cost reduced");
                PlayEntity(g, p, one, dbf == 101723 ? null : q.Hero);
                Check(two.Cost == 4, "first discount consumed");
                g = Reload(g);
                End(g);
                End(g);
                Check(g.IdEntityDic[two.Id].Cost == 3, "discount restored once next turn");
                break;
            case 101740:
                Check(p.HandZone.Last().Card.Cost == 0 && Generic.Draw(p).Card.Cost == 4, "first affordable draw only");
                End(g);
                Check(q.HandZone.Last().Card.Cost == 0, "other player");
                End(g);
                Check(p.HandZone.Last().Card.Cost == 4, "fallback if none affordable");
                var top = p.DeckZone.AddGenerated(Cards.FromId(Coin), p.Hero);
                p.DeckZone.AddGenerated(Cards.FromId("CS2_231"), p.Hero, 0);
                End(g);
                End(g);
                Check(p.HandZone.Last() == top, "affordable top card takes priority");
                break;
        }
    }
}
