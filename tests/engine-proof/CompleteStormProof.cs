using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CompleteStormProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, "complete-storm " + message);

    [GroupProof("complete-storm")]
    internal static void Run()
    {
        int errors = 0;
        foreach (Action proof in new Action[] { Registration, Overload, Attack, DemonSeed, Dwarven, Occasion, Gambit,
            Pirates, Imposter, Gizmos, Trade, Sheldras, Disguise, RatKing, Swarm, Squawker, PlayBoundaries })
        {
            try { proof(); Console.WriteLine("PASS " + proof.Method.Name); }
            catch (Exception e) { errors++; Console.WriteLine("FAIL " + proof.Method.Name + " " + e); }
        }
        Check(errors == 0, errors + " failures");
    }

    private static void Registration()
    {
        foreach (var (id, dbf) in new (string, int)[]
        {
            ("SW_028", 64280), ("SW_428", 64291), ("SW_313", 64308), ("SW_031", 64322),
            ("SW_436", 64384), ("SW_447", 64439), ("SW_045", 64487), ("SW_450", 64488),
            ("SW_322", 64637), ("SW_050", 64673), ("SW_052", 64678), ("SW_091", 64900),
            ("SW_323", 64970), ("SW_460", 65044), ("DED_501", 65590), ("DED_504", 65605)
        })
        {
            var card = Cards.FromId(id);
            Check(card.AssetId == dbf && card.Implemented && card.Collectible && WildCatalog.IsConstructed(id), id);
        }
    }

    private static Controller New(CardClass hero, bool maestra = false, bool mulligan = false)
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList();
        if (maestra) deck[8] = Cards.FromId("SW_050");
        var g = new Game(new GameConfig
        {
            RandomSeed = 31, StartPlayer = 1, Shuffle = false, SkipMulligan = !mulligan, SkipCoin = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = hero, Player2HeroClass = CardClass.MAGE, Player1Deck = deck,
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList()
        });
        g.StartGame();
        if (!mulligan)
            foreach (var c in new[] { g.Player1, g.Player2 })
            {
                foreach (var p in c.HandZone.ToArray()) c.SetasideZone.Add(c.HandZone.Remove(p));
                c.BaseMana = 10;
            }
        return g.Player1;
    }

    private static Controller[] Fork(Controller c) => new[]
    {
        c, c.Game.CloneExact(history: true).Player1,
        Game.LoadSnapshotWithPools(c.Game.SaveSnapshot(), c.Game.OfflinePools).Player1
    };

    private static void Deck(Controller c, params string[] ids)
    {
        foreach (var p in c.DeckZone.ToArray()) c.SetasideZone.Add(c.DeckZone.Remove(p));
        foreach (string id in ids) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(id)), c.DeckZone.Count);
    }

    private static IPlayable Hand(Controller c, string id)
    {
        var p = Entity.FromCard(c, Cards.FromId(id));
        Check(Generic.AddHandPhase(c, p), "hand " + id);
        return p;
    }

    private static IPlayable Play(Controller c, string id, ICharacter target = null) => Play(c, Hand(c, id), target);

    private static IPlayable Play(Controller c, IPlayable p, ICharacter target = null)
    {
        c.UsedMana = 0;
        var option = c.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == p.Id && t.Target?.Id == target?.Id);
        Check(option != null && c.Game.Process(option), "legal play " + p.Card.Id);
        return p;
    }

    private static void Reward(Controller c, string id) =>
        Play(c, c.HandZone.Single(p => p.Card.Id == id));

    private static Minion Summon(Controller c, string id)
    {
        var m = (Minion)Entity.FromCard(c, Cards.FromId(id));
        Generic.SummonBlock(c.Game, m, -1, c.Hero);
        Settle(c);
        return m;
    }

    private static void Settle(Controller c)
    {
        c.Game.ProcessTasks();
        c.Game.DeathProcessingAndAuraUpdate();
        c.Game.ProcessTasks();
    }

    private static void Kill(Minion m)
    {
        m.ToBeDestroyed = true;
        Settle(m.Controller);
    }

    private static void End(Controller c) =>
        Check(c.Game.Process(EndTurnTask.Any(c)), "end turn " + c.Game.Turn);

    private static void Stage(Controller c, string id, int progress, int total)
    {
        var q = c.SecretZone.ModernQuests.SingleOrDefault();
        Check(q?.Card.Id == id && q.QuestProgress == progress && q.QuestTotalProgress == total,
            $"expected {id} {progress}/{total}, got {q?.Card.Id} {q?.QuestProgress}/{q?.QuestTotalProgress}");
    }

    private static void PlayBoundaries()
    {
        var owner = New(CardClass.SHAMAN);
        Play(owner, "SW_031");
        Play(owner, "EX1_247");
        Play(owner, "EX1_250");
        Stage(owner, "SW_031", 2, 3);
        End(owner);
        Play(owner.Opponent, "EX1_287");
        End(owner.Opponent);
        Play(owner, "EX1_238", owner.Opponent.Hero);
        Stage(owner, "SW_031", 2, 3);
        Play(owner, "EX1_238", owner.Opponent.Hero);
        Stage(owner, "SW_031t", 0, 3);
        Check(owner.OverloadLocked == 0 && owner.OverloadOwed == 0, "weapon, minion and spell unlock");

        var p = New(CardClass.PALADIN);
        Play(p, "SW_313");
        var reduced = Hand(p, "CS2_182");
        ((Playable)reduced).SetCostValue(1, persistent: false);
        Play(p, reduced);
        Play(p, "DS1_185", p.Opponent.Hero);
        Play(p, "CORE_DS1_185", p.Opponent.Hero);
        Stage(p, "SW_313", 2, 3);

        var druid = New(CardClass.DRUID);
        var claw = (Minion)Play(druid, "SW_436");
        claw.Silence();
        Play(druid, "CS2_005");
        Check(claw.AttackDamage == claw.Card.ATK, "silenced Wickerclaw");
    }

    private static void Overload()
    {
        var c = New(CardClass.SHAMAN);
        Play(c, "SW_031");
        Play(c, "DS1_185", c.Opponent.Hero);
        Stage(c, "SW_031", 0, 3);
        Play(c, "EX1_241", c.Opponent.Hero);
        Play(c, "EX1_238", c.Opponent.Hero);
        Stage(c, "SW_031", 2, 3);
        End(c);
        End(c.Opponent);
        Check(c.OverloadLocked == 3, "overload from two cards");
        foreach (var p in Fork(c))
        {
            Play(p, "EX1_238", p.Opponent.Hero);
            Stage(p, "SW_031t", 0, 3);
            Check(p.OverloadLocked == 0 && p.OverloadOwed == 0, "unlock including completing spell");
            p.Opponent.Hero.Armor = 50;
            for (int i = 0; i < 3; i++) Play(p, "EX1_238", p.Opponent.Hero);
            Stage(p, "SW_031t2", 0, 2);
            var earth = p.BoardZone.Interactable.Single();
            Check(earth.Card.Id == "SW_031t8" && earth[GameTag.TAUNT] == 1 && earth.AttackDamage == 3 && earth.Health == 3, "Living Earth");
            Play(p, "EX1_238", p.Opponent.Hero);
            Stage(p, "SW_031t2", 1, 2);
            Play(p, "EX1_238", p.Opponent.Hero);
            Reward(p, "SW_031t7");
            Kill(p.BoardZone.Interactable.Single(m => m.Card.Id == "SW_031t7"));
            foreach (var after in Fork(p))
            {
                int before = after.Opponent.Hero.Armor;
                Play(after, "DS1_185", after.Opponent.Hero);
                Check(before - after.Opponent.Hero.Armor == 4 && !after.SecretZone.ModernQuests.Any(), "permanent double cast");
            }
        }
    }

    private static void Attack()
    {
        var c = New(CardClass.DRUID);
        Play(c, "SW_428");
        var claw = (Minion)Play(c, "SW_436");
        Play(c, "CS2_005");
        Check(claw.AttackDamage == 3, "Wickerclaw per gain");
        Stage(c, "SW_428", 2, 4);
        Play(c, "CS2_005");
        Stage(c, "SW_428t", 0, 5);
        Check(c.Hero.Armor == 9 && claw.AttackDamage == 5, "first armor");
        for (int i = 0; i < 3; i++) Play(c, "CS2_005");
        Stage(c, "SW_428t2", 0, 6);
        Check(c.Hero.Armor == 20 && c.HandZone.Count == 1, "armor plus draw");
        for (int i = 0; i < 3; i++) Play(c, "CS2_005");
        int attack = c.Hero.AttackDamage;
        Reward(c, "SW_428t4");
        Check(c.Hero.AttackDamage == attack + 8 && c.Hero.Armor == 34 && claw.AttackDamage == 19, "Guff");
        End(c);
        Check(c.Hero.AttackDamage == 0 && claw.AttackDamage == 19, "temporary hero attack only");
    }

    private static void DemonSeed()
    {
        var c = New(CardClass.WARLOCK);
        c.Hero.Armor = 20;
        Play(c, "SW_091");
        c.Hero.TakeDamage(c.Opponent.Hero, 5);
        Stage(c, "SW_091", 5, 12);
        End(c);
        c.Hero.TakeDamage(c.Opponent.Hero, 1);
        End(c.Opponent);
        Stage(c, "SW_091", 5, 12);
        c.Hero.TakeDamage(c.Hero, 16);
        Stage(c, "SW_091t", 0, 12);
        Check(c.Opponent.Hero.Health == 27 && c.Hero.Health == 30, "first lifesteal and no carry");
        c.Hero.TakeDamage(c.Hero, 12);
        Stage(c, "SW_091t3", 0, 12);
        Check(c.Opponent.Hero.Health == 24 && c.Hero.Health == 21, "second lifesteal");
        c.Hero.TakeDamage(c.Hero, 12);
        Reward(c, "SW_091t4");
        foreach (var p in Fork(c))
        {
            Deck(p);
            Generic.Draw(p);
            p.Hero.TakeDamage(p.Opponent.Hero, 4);
            Check(p.Hero.Health == 9 && p.Hero.Fatigue == 1 && p.Opponent.Hero.Health == 19, "Tamsin redirects fatigue and damage");
            End(p);
            p.Hero.TakeDamage(p.Opponent.Hero, 2);
            Check(p.Hero.Health == 7, "opposing turn not redirected");
        }
    }

    private static void Dwarven()
    {
        var c = New(CardClass.HUNTER);
        Play(c, "SW_322");
        Play(c, "CS2_025");
        Stage(c, "SW_322", 0, 3);
        var victim = Summon(c.Opponent, "CS2_182");
        Summon(c.Opponent, "CS2_182");
        Play(c, "CS2_025");
        Stage(c, "SW_322", 1, 3);
        Play(c, "DS1_185", c.Opponent.Hero);
        Play(c, "CS2_025");
        Stage(c, "SW_322t", 0, 2);
        Check(c.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == victim.Id), "target minions");
        for (int i = 0; i < 2; i++) Play(c, "DS1_185", c.Opponent.Hero);
        Stage(c, "SW_322t2", 0, 2);
        Check(c.Hero.HeroPower.Cost == 0, "free power");
        for (int i = 0; i < 2; i++) Play(c, "DS1_185", c.Opponent.Hero);
        Reward(c, "SW_322t4");
        foreach (var p in Fork(c))
        {
            var minion = (Minion)p.Game.IdEntityDic[victim.Id];
            Check(p.Game.Process(HeroPowerTask.Any(p, minion)) && minion.Health == 1 && p.Hero.HeroPower.IsExhausted, "shoot minion");
            Play(p, "CS2_023");
            Check(!p.Hero.HeroPower.IsExhausted && p.Game.Process(HeroPowerTask.Any(p, p.Opponent.Hero)), "Tavish refresh");
        }
    }

    private static void Occasion()
    {
        var c = New(CardClass.PALADIN);
        var recruit = Summon(c, "CS2_101t");
        Play(c, "SW_313");
        Play(c, "CS2_087", recruit);
        Play(c, "CS2_087", recruit);
        Stage(c, "SW_313", 1, 3);
        foreach (var p in Fork(c))
        {
            Play(p, "CS2_087", p.BoardZone.Interactable.First());
            Stage(p, "SW_313", 1, 3);
            p.Opponent.Hero.Armor = 50;
            for (int stage = 0; stage < 3; stage++)
            {
                if (stage != 0) Play(p, "CS2_087", p.BoardZone.Interactable.First());
                Play(p, "DS1_185", p.Opponent.Hero);
                Play(p, "CS2_005");
                if (stage == 0)
                {
                    Stage(p, "SW_313t", 0, 3);
                    Check(p.Hero.Weapon?.AttackDamage == 1 && p.Hero.Weapon.Durability == 4, "Light's Justice");
                }
                if (stage == 1)
                {
                    Stage(p, "SW_313t2", 0, 3);
                    Check(p.Hero.HeroPower.Card.Id == "AT_132_PALADIN", "upgrade " + p.Hero.HeroPower.Card.Id);
                }
            }
            Reward(p, "SW_313t4");
            Check(p.Game.Process(HeroPowerTask.Any(p)), "upgraded summon");
            var recruits = p.BoardZone.Interactable.Where(m => m.Card.Id == "CS2_101t").ToArray();
            Check(recruits.Length == 3 && recruits.All(m => m.Health == 3 && m.AttackDamage >= 3), "existing and new Recruits");
        }
    }

    private static void Gambit()
    {
        var c = New(CardClass.MAGE);
        c.Opponent.Hero.Armor = 100;
        Deck(c, "CS2_182", "CS2_025");
        Play(c, "SW_450");
        Play(c, "CS2_029", c.Opponent.Hero);
        Play(c, "CS2_029", c.Opponent.Hero);
        Stage(c, "SW_450", 1, 3);
        Play(c, "CS2_024", c.Opponent.Hero);
        Play(c, "DS1_185", c.Opponent.Hero);
        Stage(c, "SW_450t", 0, 3);
        Check(c.HandZone.Single().Card.Id == "CS2_025", "draw a spell");
        Play(c, "CS2_029", c.Opponent.Hero);
        Play(c, "CS2_024", c.Opponent.Hero);
        Play(c, "DS1_185", c.Opponent.Hero);
        Stage(c, "SW_450t2", 0, 3);
        foreach (var p in Fork(c))
        {
            Check(p.Choice?.Choices.Count == 3 && p.Choice.Choices.All(id =>
                p.Game.IdEntityDic[id].Card[GameTag.SPELL_SCHOOL] is 1 or 2 or 3), "discover schools");
            int picked = p.Choice.Choices.Last();
            PlayerDecisionProof.Answer(p.Game, picked);
            Check(p.HandZone.Any(x => x.Id == picked), "selected spell");
            Play(p, "CS2_029", p.Opponent.Hero);
            Play(p, "CS2_024", p.Opponent.Hero);
            Play(p, "DS1_185", p.Opponent.Hero);
            Reward(p, "SW_450t4");
            Kill(p.BoardZone.Interactable.Single());
            int before = p.Opponent.Hero.Armor;
            Play(p, "DS1_185", p.Opponent.Hero);
            Check(before - p.Opponent.Hero.Armor == 5, "permanent +3");
        }
    }

    private static void Pirates()
    {
        var c = New(CardClass.WARRIOR);
        Deck(c, "CS2_182", "CS2_091", "CS2_182");
        Play(c, "SW_028");
        Summon(c, "NEW1_018");
        Stage(c, "SW_028", 0, 3);
        for (int i = 1; i <= 9; i++)
        {
            var pirate = (Minion)Play(c, "NEW1_018");
            Kill(pirate);
            if (i == 3)
            {
                Stage(c, "SW_028t", 0, 3);
                Check(c.HandZone.Single().Card.Id == "CS2_091", "draw weapon");
            }
            if (i == 6)
            {
                Stage(c, "SW_028t2", 0, 3);
                Check(c.Opponent.Hero.Health == 26, "two shots");
            }
        }
        Reward(c, "SW_028t5");
        // untouchable-ok: explicitly verify the permanent's presence.
        Check(c.BoardZone.Any(m => m.Card.Id == "SW_028t6" && m.Untouchable), "Juggernaut");
        foreach (var p in Fork(c))
        {
            End(p);
            Check(p.Hero.Weapon == null, "not opponent start");
            End(p.Opponent);
            Check(p.BoardZone.Interactable.Count(m => m.IsRace(Race.PIRATE)) >= 3 &&
                p.Hero.Weapon?.Card.Class == CardClass.WARRIOR && p.Opponent.Hero.Health == 22, "Juggernaut start");
        }
    }

    private static void Imposter()
    {
        var c = New(CardClass.ROGUE);
        Play(c, "SW_052");
        Play(c, "CS2_182");
        Stage(c, "SW_052", 0, 2);
        var legacy = New(CardClass.ROGUE);
        Play(legacy, "SW_052");
        Play(legacy, "EX1_134", legacy.Opponent.Hero);
        Stage(legacy, "SW_052", 1, 2);
        Play(legacy, "SW_412", legacy.Hero);
        Stage(legacy, "SW_052t", 0, 2);
        string[] gizmos = { "SW_052t4", "SW_052t5", "SW_052t6", "SW_052t7", "SW_052t8_t" };
        for (int i = 0; i < 3; ++i)
        {
            Kill((Minion)Play(c, "SW_418"));
            Stage(c, new[] { "SW_052", "SW_052t", "SW_052t2" }[i], 1, 2);
            Kill((Minion)Play(c, "SW_413"));
            if (i < 2) Check(c.HandZone.Count == i + 1 && c.HandZone.All(p => gizmos.Contains(p.Card.Id)), "one Gizmo");
        }
        Reward(c, "SW_052t3");
        Check(c.HandZone.Count == 7 && c.HandZone.Skip(2).Select(p => p.Card.Id).OrderBy(id => id)
            .SequenceEqual(gizmos.OrderBy(id => id)), "all five Gizmos");
    }

    private static void Gizmos()
    {
        var c = New(CardClass.ROGUE);
        var target = Summon(c.Opponent, "CS2_182");
        Play(c, "SW_052t4", target);
        Check(target.Zone == c.Opponent.HandZone && PlayLockRules.BlocksPlay(target), "return and lock");
        var copy = Generic.Copy(c.Opponent, c.Opponent.Hero, target, Zone.HAND);
        Check(PlayLockRules.BlocksPlay(copy), "hand copy preserves the play lock");
        End(c);
        Check(!c.Opponent.Options().Any(t => t.Source?.Id == target.Id), "locked for owner's turn");
        End(c.Opponent);
        Check(!PlayLockRules.BlocksPlay(target) && !PlayLockRules.BlocksPlay(copy), "unlock both at owner end");

        Deck(c.Opponent, "CS2_182", "CS2_168", "CS2_172");
        Play(c, "SW_052t5");
        foreach (var p in Fork(c))
        {
            Check(p.Choice?.Choices.Count == 3 && p.Choice.HistoryDiscoverId == 0, "Spy-o-matic look, not Discover");
            var real = p.Opponent.DeckZone.First(x => x != p.Opponent.DeckZone.TopCard);
            int choice = p.Choice.Choices.Single(id => p.Game.IdEntityDic[id].Card.IsSameCardAs(real.Card));
            PlayerDecisionProof.Answer(p.Game, choice);
            Check(p.Opponent.DeckZone.TopCard == real && p.Opponent.DeckZone.Count == 3, "put picked entity on top");
        }

        var spy = c.BoardZone.Interactable.Single();
        Play(c, "SW_052t6", spy);
        Check(spy.AttackDamage == 5 && spy[GameTag.STEALTH] != 0, "+2 stealth");
        var victim = Summon(c.Opponent, "CS2_182");
        Play(c, "SW_052t7");
        Play(c, "CS2_091");
        Check(victim.Health == 2, "weapon throws for 3");
        var mole = (Minion)Play(c, "SW_052t8_t");
        End(c);
        End(c.Opponent);
        int before = c.HandZone.Count;
        Check(c.Game.Process(MinionAttackTask.Any(c, mole, c.Opponent.Hero)), "Mole attack");
        Check(c.HandZone.Count == before + 1 && CardClassRules.IsClassCard(c.HandZone.Last().Card, CardClass.MAGE), "Mole class");
    }

    private static void Trade()
    {
        var c = New(CardClass.WARLOCK);
        Play(c, "SW_045");
        Deck(c, "CS2_182", "CS2_168", "CS2_172");
        var shipment = Hand(c, "DED_504");
        Check(c.Game.Process(TradeCardTask.Any(c, shipment)), "trade");
        Check(c.Choice?.Choices.Count == 3 && c.Choice.HistoryDiscoverId != 0 && c.HandZone.Count == 0 && shipment.Zone == c.DeckZone, "replacement deferred");
        foreach (var p in Fork(c))
        {
            var card = p.DeckZone.Single(x => x.Card.Id == "CS2_168");
            int choice = p.Choice.Choices.Single(id => p.Game.IdEntityDic[id].Card.IsSameCardAs(card.Card));
            PlayerDecisionProof.Answer(p.Game, choice);
            Check(p.HandZone.Single() == card, "Jaxon draws chosen physical card");
            var upgraded = p.Game.IdEntityDic[shipment.Id];
            Check(upgraded[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "upgrade after chosen draw");
            Kill(p.BoardZone.Interactable.Single());
            var copied = Generic.Copy(p, p.Hero, upgraded, Zone.HAND);
            Check(copied[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "deck to hand copy preserves trade count");
            Generic.Draw(p, upgraded);
            Check(p.Game.Process(TradeCardTask.Any(p, upgraded)) && p.Choice == null, "ordinary trade");
            Generic.Draw(p, upgraded);
            Check(copied[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "copy independent of further trades");
            Play(p, upgraded);
            Check(p.BoardZone.Interactable.Count(m => m.Health == 1 && m.AttackDamage == 1 && m.IsRace(Race.DEMON)) == 6,
                "twice upgraded Imps");
        }
        var baseGame = New(CardClass.WARLOCK);
        Play(baseGame, "DED_504");
        Check(baseGame.BoardZone.CountInteractable() == 2 &&
            baseGame.BoardZone.Interactable.All(m => m.Card.AssetId == 71812), "base Imps keep the current DBF");
    }

    private static void Sheldras()
    {
        var c = New(CardClass.DRUID);
        Play(c, "SW_447");
        Deck(c, "CS2_005", "CS2_005", "CS2_005", "CS2_005", "CS2_182");
        Generic.Draw(c);
        Check(c.HandZone.Single().Card.Id == "CS2_182", "non-spell draw");
        foreach (var p in Fork(c))
        {
            Generic.Draw(p);
            Check(p.HandZone.Count == 2 && p.HandZone.Last().Card.Id == "CS2_005" && p.Hero.Armor == 6 &&
                p.Hero.AttackDamage == 6 && p.DeckZone.Count == 0, "three casts, replacement draws, fourth held");
        }
    }

    private static void Disguise()
    {
        var opening = New(CardClass.ROGUE, maestra: true, mulligan: true);
        Check(opening.HeroClass != CardClass.ROGUE && opening.Choice != null, "before mulligan");
        var c = New(CardClass.ROGUE, maestra: true);
        var other = c.HeroClass;
        Check(other != CardClass.ROGUE && c.Hero.Card.Class == other && c.Hero.HeroPower.Card.Class == other, "hero identity");
        c.Hero.Armor = 4;
        c.Hero.Damage = 5;
        c.Hero.HeroPower.IsExhausted = true;
        Play(c, "SW_418");
        Check(c.HeroClass == other, "neutral SI:7 keeps disguise");
        var trade = Hand(c, "SW_412");
        Check(c.Game.Process(TradeCardTask.Any(c, trade)) && c.HeroClass == other, "trading is not playing a Rogue card");
        foreach (var p in Fork(c))
        {
            Play(p, "SW_413");
            Check(p.HeroClass == CardClass.ROGUE && p.Hero.HeroPower.Card.Class == CardClass.ROGUE &&
                p.Hero.Damage == 5 && p.Hero.Armor == 4 && p.Hero.HeroPower.IsExhausted, "restore identity and keep state");
        }
    }

    private static void RatKing()
    {
        var c = New(CardClass.HUNTER);
        Kill((Minion)Play(c, "SW_323"));
        // untouchable-ok: inspect the dormant body itself.
        var king = c.BoardZone.Single();
        Check(king.IsDormant && c.BoardZone.CountInteractable() == 0, "sleep");
        Kill(Summon(c.Opponent, "CS2_168"));
        for (int i = 0; i < 4; i++) Kill(Summon(c, "CS2_168"));
        Check(king.IsDormant, "four friendly deaths");
        foreach (var p in Fork(c))
        {
            Kill(Summon(p, "CS2_168"));
            var awake = p.BoardZone.Interactable.Single();
            Check(awake.Id == king.Id && awake.Health == 5 && awake.AttackDamage == 5 && awake.HasDeathrattle, "revive after five");
            Kill(awake);
            // untouchable-ok: verify a second sleep cycle.
            Check(p.BoardZone.Single().IsDormant, "repeats");
        }
    }

    private static void Swarm()
    {
        var c = New(CardClass.HUNTER);
        Summon(c, "CS2_168");
        Summon(c, "CS2_172");
        // Put the last summon on the left. The attacks must still follow summon order.
        var safe = (Minion)Entity.FromCard(c, Cards.FromId("CS2_182"));
        Generic.SummonBlock(c.Game, safe, 0, c.Hero);
        Settle(c);
        var victim = Summon(c.Opponent, "CS2_182");
        var swarm = Hand(c, "SW_460");
        Check(c.Options().Where(t => t.Source?.Id == swarm.Id).All(t => t.Target == victim), "only enemy minion");
        Play(c, swarm, victim);
        Check(victim.Zone == c.Opponent.GraveyardZone && safe.Health == 5 && c.BoardZone.CountInteractable() == 1, "stop when dead");
        Check(c.HandZone.Select(p => p.Card.Id).SequenceEqual(new[] { "CS2_168", "CS2_172" }), "return both dead attackers");
    }

    private static void Squawker()
    {
        var c = New(CardClass.PALADIN);
        var ally = Summon(c, "CS2_182");
        Play(c, "CS2_087", ally);
        Kill(ally);
        Play(c, "DS1_185", c.Opponent.Hero);
        foreach (var p in Fork(c))
        {
            var bird = (Minion)Play(p, "DED_501");
            Check(bird.AttackDamage == bird.Card.ATK + 3, "last friendly spell on self despite later enemy spell and dead target");
        }
    }
}
