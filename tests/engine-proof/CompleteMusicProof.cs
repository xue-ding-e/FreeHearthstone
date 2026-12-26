using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class CompleteMusicProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, message);

    private const string Yeti = "CS2_182", Wisp = "CS2_231", Ogre = "CS2_200";
    private static Game Start(CardClass hero = CardClass.MAGE)
    {
        var g = new Game(new GameConfig
        {
            RandomSeed = 41, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = true, Logging = false, EnableCorpses = true, FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild, Player1HeroClass = hero, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        g.StartGame();
        foreach (var p in new[] { g.Player1, g.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
            p.BaseMana = 10;
        }
        return g;
    }

    private static Game Load(Game g) => Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
    private static void Next(Game g) { End(g); End(g); }
    private static PlayerTask[] Plays(IPlayable card) => card.Controller.Options()
        .Where(o => o.PlayerTaskType == PlayerTaskType.PLAY_CARD && o.Source?.Id == card.Id).ToArray();

    private static IPlayable Spend(Game g, string id, int mana)
    {
        var c = g.CurrentPlayer;
        var card = Add(c, id);
        c.BaseMana = mana;
        c.UsedMana = 0;
        Check(g.Process(Plays(card).First()), "spend " + id);
        return card;
    }

    [GroupProof("complete-music")]
    internal static void Run()
    {
        var tests = new (string Id, int Dbf, Action Test)[]
        {
            ("ETC_316", 90687, Fight), ("ETC_085", 91001, Symphony), ("ETC_113", 92332, Photograph),
            ("ETC_387", 94251, Rhythm), ("ETC_206", 97361, Infinitize), ("ETC_207", 97362, Barrel),
            ("ETC_210", 97532, Explosion), ("JAM_029", 98382, Doomkin), ("JAM_037", 96621, Rock),
            ("JAM_000", 94727, Bot), ("JAM_012", 95454, Totems), ("JAM_015", 95408, Fork),
            ("JAM_018", 95856, Rhapsody), ("JAM_033", 95464, Musician)
        };
        var failures = new List<string>();
        foreach (var test in tests)
        {
            try
            {
                var card = Cards.FromId(test.Id);
                Check(card.AssetId == test.Dbf && card.Implemented && WildCatalog.IsConstructed(test.Id), test.Id);
                if (card[(GameTag)1719] == 3) Remix(test.Id);
                test.Test();
                Console.WriteLine("PASS complete-music " + test.Id);
            }
            catch (Exception ex) { failures.Add(test.Id + " " + ex); }
        }
        if (failures.Count > 0) throw new Exception(string.Join(Environment.NewLine, failures));
    }

    private static void Fight()
    {
        var g = Start(CardClass.PRIEST);
        var c = g.Player1;
        var spell = Add(c, "ETC_316");
        var a = Summon(c.Opponent, Wisp);
        Summon(c.Opponent, "NEW1_023");
        Check(Plays(spell).Length == 0, "need two legal enemies");
        var b = Summon(c.Opponent, Wisp);
        var big = Summon(c.Opponent, Ogre);
        PlayEntity(g, c, spell, a);
        Check(c.Choice.ChoiceType == ChoiceType.TARGET && c.Choice.Choices.OrderBy(i => i).SequenceEqual(new[] { b.Id, big.Id }),
            "second target excludes first and elusive");
        var copy = Load(g);
        PlayerDecisionProof.Answer(copy, b.Id);
        Check(copy.Player1.HandZone.Count == 2 && copy.Player1.HandZone.All(x => x.Card.Id == Wisp), "mutual death");
        PlayerDecisionProof.Answer(g, big.Id);
        Check(c.HandZone.Single().Card.Id == Wisp && big.Health == 6 && b.Health == 1, "one death, unchosen untouched");
    }

    private static void Symphony()
    {
        var g = Start(CardClass.WARLOCK);
        var c = g.Player1;
        Play(g, c, "ETC_085");
        var ids = c.Choice.Choices.ToArray();
        Check(ids.Length == 3 && ids.Select(i => g.IdEntityDic[i].Card.Id).Distinct().Count() == 3, "three movements");
        var all = new[] { 91963, 91964, 91965, 94743, 92042, 94744, 94745 };
        foreach (int id in ids)
        {
            var resumed = Load(g);
            int dbf = resumed.IdEntityDic[id].Card.AssetId;
            PlayerDecisionProof.Answer(resumed, id);
            var p = resumed.Player1;
            Check(p.GraveyardZone.Any(x => x.Card.AssetId == dbf) && p.UsedMana == 5, "free cast " + dbf);
            Check(p.DeckZone.Where(x => all.Contains(x.Card.AssetId)).Select(x => x.Card.AssetId).OrderBy(i => i)
                .SequenceEqual(all.Except(new[] { dbf }).OrderBy(i => i)), "exact six " + dbf);
        }
        g = Start(CardClass.WARLOCK);
        c = g.Player1;
        int before = c.Opponent.DeckZone.Count;
        var top = c.Opponent.DeckZone.Reverse().Take(6).ToArray();
        Play(g, c, "ETC_085t");
        Check(c.Opponent.DeckZone.Count == before - 6 && top.All(x => x.Zone == c.Opponent.GraveyardZone), "Envy");
        c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(Ogre)));
        Play(g, c, "ETC_085t2");
        Check(c.HandZone.Single().Card.Id == Ogre && c.HandZone.Single().Cost == 0, "Pride");
        var big = Summon(c, Ogre);
        var enemy = Summon(c.Opponent, Yeti);
        Play(g, c, "ETC_085t3");
        Check(c.Hero.Health == 24 && c.Opponent.Hero.Health == 24 && big.Health == 1 && enemy.IsDead, "Wrath");
        Play(g, c, "ETC_085t4");
        Check(big.AttackDamage == 12 && big.Health == 7 && ((Minion)c.HandZone.Single()).AttackDamage == 12
            && c.DeckZone.OfType<Minion>().Count(m => m.AttackDamage == 10) == 1, "Gluttony");
        Play(g, c, "ETC_085t6");
        Check(c.Hero.Health == 30 && c.Opponent.Hero.Health == 18, "Desire");
        Play(g, c, "ETC_085t7");
        Check(c.HandZone.Count == 7, "Greed");
        Play(g, c, "ETC_085t8");
        var demon = c.BoardZone.Interactable.Single(x => x.Card.Id == "ETC_t8t");
        Check(demon.HasTaunt && demon.Health == 6, "Sloth");
        Kill(g, demon);
        Check(c.BoardZone.Interactable.Single(x => x.Card.Id == "ETC_t8t").Health == 1, "reborn");
    }

    private static void Photograph()
    {
        var g = Start();
        var c = g.Player1;
        var held = Add(c, Yeti);
        Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_085e2"), held, held);
        Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_206e2"), held, held);
        Add(c, Wisp);
        Play(g, c, "ETC_113");
        PlayEntity(g, c, held);
        Play(g, c, "ETC_113");
        var snap = c.DeckZone.Single(x => x.Card.Id == "ETC_113t");
        Generic.Draw(c, snap);
        var duplicate = Generic.Copy(c, snap, snap, Zone.HAND);
        g = Load(g);
        c = g.Player1;
        PlayEntity(g, c, g.IdEntityDic[duplicate.Id]);
        var result = c.HandZone.Skip(2).ToArray();
        Check(result.Length == 2 && result[0] is Minion m && m.AttackDamage == 10 && m.Health == 11
            && m.Cost == 3 && result[1].Card.Id == Wisp, "copied snapshot retains hand order, stats and discount");
        g = Load(g);
        c = g.Player1;
        PlayEntity(g, c, g.IdEntityDic[snap.Id]);
        Check(c.HandZone.Count == 3, "second snapshot spent but inert");
        Play(g, c, "ETC_113");
        Check(!c.DeckZone.Any(x => x.Card.Id == "ETC_113t"), "battlecry once after reload");

        g = Start();
        c = g.Player1;
        Add(c, Ogre);
        c.HandZone.Add(Entity.FromCard(c, Cards.FromId(Wisp)), 0); // Newer entity in the leftmost slot.
        Play(g, c, "ETC_113");
        snap = c.DeckZone.Single(x => x.Card.Id == "ETC_113t");
        var stolen = Generic.Copy(c.Opponent, c.Opponent.Hero, snap, Zone.HAND);
        Generic.Draw(c, snap);
        while (!c.HandZone.IsFull) Add(c, Yeti);
        PlayEntity(g, c, snap);
        Check(c.HandZone.IsFull && c.HandZone.Last().Card.Id == Wisp, "only first captured card fits");
        End(g);
        PlayEntity(g, g.CurrentPlayer, stolen);
        Check(g.CurrentPlayer.HandZone.TakeLast(2).Select(x => x.Card.Id).SequenceEqual(new[] { Wisp, Ogre }),
            "other player can develop stolen snapshot independently");
    }

    private static void Rhythm()
    {
        foreach (int choice in new[] { 1, 2, -1 })
        {
            var g = Start(CardClass.DRUID);
            var c = g.Player1;
            if (choice == -1) c.ChooseBoth = true;
            var spell = Add(c, "ETC_387");
            Check(g.Process(Plays(spell).Single(x => x.ChooseOne == choice)), "choose " + choice);
            Check(c.SecretZone.Single().Card.Id == "ETC_387t", "shared objective");
            var blocks = g.PowerHistory.Full.OfType<PowerHistoryBlockStart>().Where(x => x.Source == spell.Id).ToArray();
            Check(blocks.Any(x => x.BlockType == BlockType.PLAY && x.Index == 0)
                && blocks.Where(x => x.BlockType == BlockType.POWER).All(x => x.Index == -1), "conceal option in public history");
            Next(g);
            Check(c.BoardZone.Count == 0, "not early");
            g = Load(g);
            c = g.Player1;
            Next(g);
            int trees = choice == 2 ? 0 : 3;
            Check(c.BoardZone.Interactable.Count(m => m.Card.Id == "ETC_387bt") == trees, "turn two " + choice);
            Next(g);
            Check(c.BoardZone.Count == trees, "turn three");
            Next(g);
            Check(c.BoardZone.Interactable.Count(m => m.Card.Id == "ETC_387ct") == (choice == 1 ? 0 : 3)
                && !c.SecretZone.Any(), "turn four and expiry " + choice);
            Next(g);
            Check(c.BoardZone.Count == (choice == -1 ? 6 : 3), "no repeated summons");
        }
    }

    private static void Infinitize()
    {
        foreach (int mana in new[] { 2, 3 })
        {
            var g = Start();
            Spend(g, "ETC_206", mana);
            g = Load(g);
            var c = g.Player1;
            var choices = c.Choice.Choices.Select(i => g.IdEntityDic[i]).ToArray();
            Check(choices.Length == 3 && choices.All(x => x.Card.Type == CardType.SPELL), "real spell Discover");
            var chosen = choices.OrderByDescending(x => x.Cost).First();
            int cost = chosen.Cost;
            PlayerDecisionProof.Answer(g, chosen.Id);
            Check(c.HandZone.Single().Card.Id == chosen.Card.Id && c.HandZone.Single().Cost == Math.Max(0, cost - 1),
                "discount chosen spell");
            End(g);
            Check(c.HandZone.Count == (mana == 2 ? 2 : 1) && (mana != 2 || c.HandZone.Last().Card.Id == "ETC_206"),
                "Finale at owner end");
            Next(g);
            Check(c.HandZone.Count == (mana == 2 ? 3 : 2), "Finale expires");
        }
    }

    private static void Barrel()
    {
        var g = Start(CardClass.HUNTER);
        var c = g.Player1;
        Add(c, "ETC_207");
        foreach (string id in new[] { "ETC_207", "ETC_207t", "ETC_207t2" })
        {
            var held = c.HandZone.Single();
            Check(held.Card.Id == id && held.Cost == 2, id);
            PlayEntity(g, c, held);
        }
        Check(!c.HandZone.Any() && c.BoardZone.Count == 3 && c.BoardZone.Interactable.All(m =>
            m.Card.Id == "CS2_127" && m.HasTaunt && m.AttackDamage == 1 && m.Health == 4), "three Monkeys");
        for (int i = 0; i < 4; i++) Summon(c, Wisp);
        Check(Plays(Add(c, "ETC_207")).Length == 0, "full board");
    }

    private static void Explosion()
    {
        var g = Start(CardClass.DEATHKNIGHT);
        var c = g.Player1;
        c.Hero.Damage = 10;
        for (int i = 0; i < 5; i++) Summon(c, Wisp);
        var enemy = Summon(c.Opponent, Ogre);
        Play(g, c, "ETC_210", enemy);
        Check(enemy.Health == 1 && c.Hero.Health == 26 && c.BoardZone.Count == 7
            && c.BoardZone.Interactable.Count(m => m.Card.AssetId == 90483 && m.AttackDamage == 2 && m.Health == 2) == 2,
            "zero spend, minion target, two free slots");

        g = Start(CardClass.DEATHKNIGHT);
        c = g.Player1;
        CorpseRules.Gain(c, 60);
        Check(CorpseRules.TrySpend(c, 6), "pre-draw spend");
        var spell = Add(c, "ETC_210");
        int[] Stats(IPlayable x) => new[] { x[GameTag.TAG_SCRIPT_DATA_NUM_1], x[GameTag.TAG_SCRIPT_DATA_NUM_2],
            x[GameTag.TAG_SCRIPT_DATA_NUM_3], x[GameTag.TAG_SCRIPT_DATA_NUM_4] };
        var early = Stats(spell);
        Check(early.Sum() == 19 && !CorpseRules.TrySpend(c, 55) && Stats(spell).SequenceEqual(early), "no unpaid upgrades");
        g = Load(g);
        c = g.Player1;
        spell = c.HandZone.Single();
        Check(CorpseRules.TrySpend(c, 54), "spend after reload");
        var rolled = Stats(spell);
        Check(rolled.Sum() == 73 && rolled[1] == 7 && rolled.Zip(early).All(x => x.First >= x.Second),
            "one upgrade per corpse, count capped");
        var copy = Generic.Copy(c, spell, spell, Zone.HAND);
        Check(Stats(copy).SequenceEqual(rolled), "copy retains upgrades");
        c.Hero.Damage = 25;
        c.Opponent.Hero.Armor = 50;
        PlayEntity(g, c, spell, c.Opponent.Hero);
        Check(c.Hero.Health == Math.Min(30, 5 + rolled[0]) && c.Opponent.Hero.Armor == 50 - rolled[0], "target and Lifesteal");
        Check(c.BoardZone.Count == 7 && c.BoardZone.Interactable.All(x =>
            x.Card.AssetId == 90483 && x.AttackDamage == rolled[2] && x.Health == rolled[3]), "Soul stats");
    }

    private static void Doomkin()
    {
        foreach (int used in new[] { 0, 2 })
        {
            var g = Start(CardClass.DRUID);
            var c = g.Player1;
            c.Opponent.BaseMana = 5;
            c.Opponent.UsedMana = used;
            Spend(g, "JAM_029", 6);
            int amount = used == 0 ? 0 : 1;
            Check(c.BaseMana == 6 + amount && c.RemainingMana == 0 && c.Opponent.BaseMana == 5 - amount
                && c.Opponent.RemainingMana == 5 - used, "take only an empty crystal");
        }
    }

    private static void Rock()
    {
        var g = Start();
        Spend(g, "JAM_037", 6);
        Check(!g.Player2.HandZone.Any(), "requires Finale");
        Spend(g, "JAM_037", 5);
        End(g);
        g = Load(g);
        var p = g.CurrentPlayer;
        var pick = p.HandZone.Single(x => x.Card.Id == "JAM_037t");
        Check(pick[GameTag.TAG_SCRIPT_DATA_NUM_1] == 8 && !Plays(pick).Any(), "unplayable Pick");
        p.UsedMana = p.BaseMana;
        End(g);
        var c = g.CurrentPlayer;
        Check(c.HandZone.Single(x => x.Card.Id == "JAM_037t") == pick && pick[GameTag.TAG_SCRIPT_DATA_NUM_1] == 10
            && !p.HandZone.Any(x => x.Card.Id == "JAM_037t"), "pass same Pick +2");
        g = Load(g);
        c = g.CurrentPlayer;
        c.UsedMana = c.BaseMana;
        End(g);
        p = g.CurrentPlayer;
        Check(p.HandZone.Single(x => x.Id == pick.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 12, "pass back after reload");
        End(g);
        Check(p.Hero.Health == 18 && !p.HandZone.Any(x => x.Card.Id == "JAM_037t"), "explodes once");
        Next(g);
        Check(p.Hero.Health == 18, "duel ended");

        g = Start();
        c = g.Player1;
        while (!c.Opponent.HandZone.IsFull) Add(c.Opponent, Yeti);
        Spend(g, "JAM_037", 5);
        Check(c.Opponent.HandZone.All(x => x.Card.Id == Yeti), "full hand burns the Pick");
        Next(g);
        Check(c.Hero.Health == 30 && c.Opponent.Hero.Health == 30, "burned Pick never triggers");
    }

    private static void Remix(string root)
    {
        var g = Start();
        var c = g.Player1;
        var card = Add(c, root);
        Check(card.Card.Id.StartsWith(root + "t") && card.Card.Implemented, root + " enters transformed");
        var old = card.Card.Id;
        Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_206e2"), card, card);
        var saved = Load(g);
        End(g);
        End(saved);
        Check(card.Card.Id != old && card.Card.Id == saved.IdEntityDic[card.Id].Card.Id
            && card.Cost == card.Card.Cost - 1, "new form with discount after reload");
        old = card.Card.Id;
        End(g);
        Check(card.Card.Id == old, "opponent turn unchanged");
        End(g);
        Check(card.Card.Id != old, "second remix");
        var clone = saved.CloneExact(history: true);
        End(clone);
        var original = clone.IdEntityDic[card.Id];
        var duplicate = Generic.Copy(clone.CurrentPlayer, original, original, Zone.HAND);
        string form = original.Card.Id;
        Check(duplicate.Card.Id == form && duplicate.Cost == original.Cost, "copy inherits form and discount");
        End(clone);
        Check(duplicate.Card.Id != form && original.Card.Id != form, "copy and original both change");
    }

    private static void Bot()
    {
        foreach (string id in new[] { "JAM_000t", "JAM_000t2", "JAM_000t3", "JAM_000t4" })
        {
            var g = Start();
            var c = g.Player1;
            Play(g, c, id);
            Check(c.HandZone.Count == 2 && c.HandZone.All(x => x.Card.Implemented && (id switch
            {
                "JAM_000t" => x.Card.Type == CardType.SPELL && x.Card[GameTag.SPELL_SCHOOL] == 3,
                "JAM_000t2" => x.Card.IsRace(Race.MECHANICAL),
                "JAM_000t3" => x.Card.Id == "GAME_005",
                _ => x.Card.Class == CardClass.MAGE && x.Card.IsSecret
            })), "two generated cards " + id);
        }
    }

    private static void Totems()
    {
        foreach (var (id, totem) in new[] { ("JAM_012t", "ETC_105"), ("JAM_012t2", "EX1_575"),
            ("JAM_012t3", "EX1_565"), ("JAM_012t4", "JAM_010") })
        {
            var g = Start(CardClass.SHAMAN);
            var c = g.Player1;
            var body = (Minion)Play(g, c, id);
            var token = c.BoardZone.Interactable.Single(x => x.Card.Id == totem);
            Check(token.Card.Implemented && token.Health == (totem == "JAM_010" ? 4 : 3), id + " totem");
            var held = (Minion)Add(c, Yeti);
            End(g);
            Check(totem switch
            {
                "ETC_105" => held.AttackDamage == 6 && held.Health == 7,
                "EX1_575" => c.HandZone.Count == 2,
                "EX1_565" => body.AttackDamage == 5,
                _ => c.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_101t")
            }, "totem effect " + id);
        }
    }

    private static void Fork()
    {
        var g = Start(CardClass.WARRIOR);
        var c = g.Player1;
        Play(g, c, "JAM_015t");
        Check(c.Hero.Weapon.AttackDamage == 4, "Sharpened");
        Play(g, c, "JAM_015t2");
        Check(c.Hero.Armor == 5, "Reinforced");
        Play(g, c, "JAM_015t3");
        var foes = Enumerable.Range(0, 3).Select(i => Summon(c.Opponent, Yeti)).ToArray();
        var attack = c.Options().Single(x => x.PlayerTaskType == PlayerTaskType.HERO_ATTACK && x.Target?.Id == foes[1].Id);
        Check(g.Process(attack) && foes.All(x => x.Health == 3), "Curved cleave");
        Play(g, c, "JAM_015t4");
        var picks = c.Choice.Choices.Select(i => g.IdEntityDic[i]).ToArray();
        Check(picks.Length == 3 && picks.All(x => x.Card.Type == CardType.MINION && x.Card[GameTag.TAUNT] != 0),
            "Backup Taunt Discover");
        PlayerDecisionProof.Answer(g, picks[1].Id);
        Check(c.HandZone.Single().Card.Id == picks[1].Card.Id, "chosen Taunt");
    }

    private static void Rhapsody()
    {
        foreach (string id in new[] { "JAM_018t", "JAM_018t2", "JAM_018t3", "JAM_018t4" })
        {
            var g = Start(CardClass.DEMONHUNTER);
            var c = g.Player1;
            var friendly = Summon(c, Ogre);
            var enemy = Summon(c.Opponent, Ogre);
            if (id == "JAM_018t2") Summon(c.Opponent, "EX1_556");
            Play(g, c, id);
            if (id == "JAM_018t2") Check(c.Opponent.BoardZone.Count == 1, "second wave hits Deathrattle summon");
            Check(friendly.Health == (id == "JAM_018t2" ? 1 : 4) && enemy.Health == friendly.Health, id + " waves");
            if (id == "JAM_018t") Check(c.HandZone.Count == 3, "draw");
            if (id == "JAM_018t3")
            {
                Check(c.Hero.AttackDamage == 5, "attack");
                End(g);
                Check(c.Hero.AttackDamage == 0, "attack expires");
            }
            if (id == "JAM_018t4") Check(c.BoardZone.Interactable.Any(m => m.Card.Id == "JAM_018t5" && m.Health == 5),
                "Demon after damage");
        }
    }

    private static void Musician()
    {
        foreach (string id in new[] { "JAM_033t", "JAM_033t2", "JAM_033t3", "JAM_033t4" })
        {
            var g = Start();
            var c = g.Player1;
            c.Hero.Damage = 6;
            var foe = Summon(c.Opponent, id == "JAM_033t2" ? Wisp : Ogre);
            if (id == "JAM_033t2") Summon(c.Opponent, Ogre);
            var body = (Minion)Play(g, c, id);
            Check(body.IsRush, "Rush");
            var attack = c.Options().Single(x => x.PlayerTaskType == PlayerTaskType.MINION_ATTACK && x.Target?.Id == foe.Id);
            Check(g.Process(attack), "Rush attack");
            Check(id switch
            {
                "JAM_033t" => body.Health == 3 && !body.HasDivineShield,
                "JAM_033t2" => body.HasWindfury && c.Options().Any(x => x.PlayerTaskType == PlayerTaskType.MINION_ATTACK
                    && x.Source?.Id == body.Id && x.Target is Minion),
                "JAM_033t3" => c.Hero.Health == 27,
                _ => foe.Zone == c.Opponent.GraveyardZone
            }, "combat keyword " + id);
        }
    }
}
