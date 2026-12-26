using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

internal static class CompleteBarrensProof
{
    private const string Yeti = "CS2_182", Croc = "CS2_120", Wisp = "CS2_231", Fireball = "CS2_029";

    [GroupProof("complete-barrens")]
    internal static void Run()
    {
        var failures = new List<Exception>();
        void Prove(string id, int dbf, Action proof)
        {
            try
            {
                var card = Cards.FromId(id);
                Check(card.AssetId == dbf && card.Implemented && card.Collectible && card.ExcludeFromLegacyRandomPools &&
                    EffectModules.ByDbfId.GetValueOrDefault(dbf) == id && WildCatalog.IsConstructed(id), id + " registration");
                proof();
                Console.WriteLine("PASS " + id + " / " + dbf);
            }
            catch (Exception ex) { failures.Add(new Exception(id, ex)); }
        }
        Prove("BAR_080", 62176, Swap);
        Prove("BAR_031", 62811, Raptor);
        Prove("BAR_315", 62879, Serena);
        Prove("BAR_042", 63070, Protector);
        Prove("BAR_334", 63274, Saurfang);
        Prove("BAR_721", 63591, Mankrik);
        Prove("BAR_919", 63219, Portal);
        Prove("BAR_879", 62976, Soldiers);
        Prove("BAR_081", 63380, Scoundrel);
        Prove("BAR_552", 63517, Combo);
        Prove("WC_016", 63358, Shroud);
        Prove("BAR_323", 62894, Yoink);
        Prove("WC_035", 63432, Dreams);
        Prove("BAR_079", 62588, Golems);
        if (failures.Count != 0) throw new AggregateException(failures);
        Console.WriteLine("PASS complete-barrens 14/14");
    }

    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, message);

    private static Game Start(int seed = 31)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = true, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.ROGUE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        game.StartGame();
        foreach (var c in new[] { game.CurrentPlayer, game.CurrentPlayer.Opponent })
        {
            foreach (var p in c.HandZone.ToArray()) c.SetasideZone.Add(c.HandZone.Remove(p));
            c.BaseMana = 10;
        }
        return game;
    }

    private static void Deck(Controller c, params string[] cards)
    {
        foreach (var p in c.DeckZone.ToArray()) c.SetasideZone.Add(c.DeckZone.Remove(p));
        foreach (string id in cards) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(id)));
    }

    private static void Ping(Game game, Minion m)
    {
        new DamageTask(1, EntityType.TARGET).Process(game, m.Controller, m.Controller.Hero, m, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    private static IPlayable[] Offers(Game g) => g.GetPendingDecisions().Single().Options
        .Select(o => g.IdEntityDic[o.EntityId]).ToArray();

    private static void Answer(Game g, string id)
    {
        var decision = g.GetPendingDecisions().Single();
        var option = decision.Options.Single(o => g.IdEntityDic[o.EntityId].Card.Id == id);
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { option.OptionId }), out var error),
            "select " + id + " " + error);
    }

    private static void Swap()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        var enemy = c.Opponent;
        Summon(enemy, Wisp);
        var target = Summon(enemy, Yeti);
        var replacement = Add(enemy, "BAR_721");
        for (int i = 0; i < 9; i++) Add(enemy, Fireball);
        Play(g, c, "BAR_080", target);
        Check(target.Zone == enemy.HandZone && replacement.Zone == enemy.BoardZone && replacement.ZonePosition == 1
            && !enemy.DeckZone.Any(x => x.Card.Id == "BAR_721t"), "reserve full-hand slot and summon without battlecry");
        var own = Summon(c, Croc);
        Play(g, c, "BAR_080", own);
        Check(own.Zone == c.HandZone, "no incoming minion still bounces");
    }

    private static void Raptor()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        Deck(c);
        var first = (Minion)Play(g, c, "BAR_031");
        Ping(g, first);
        Ping(g, first);
        Check(c.DeckZone.Single().Card.ATK == 3 && c.DeckZone.Single().Card.Health == 4, "first generation once");
        BlackTempleProof.VerifyCloneAndSnapshot(g, "permanent raptor", branch =>
        {
            var owner = branch.CurrentPlayer;
            var next = (Minion)Generic.Draw(owner);
            PlayEntity(branch, owner, next);
            Ping(branch, next);
            next.Silence();
            Check(next.AttackDamage == 3 && next.Health == 3 && owner.DeckZone.Single().Card.ATK == 5
                && owner.DeckZone.Single().Card.Health == 5, "inherited base survives silence and grows again");
        });
    }

    private static void Serena()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        var enemy = Summon(c.Opponent, Yeti);
        var self = (Minion)Play(g, c, "BAR_315", enemy);
        Check(self.AttackDamage == 3 && self.Health == 4 && enemy.AttackDamage == 2 && enemy.Health == 2,
            "independent strict attack and health transfer");
        BlackTempleProof.VerifyCloneAndSnapshot(g, "stolen attributes");
        enemy.Silence();
        Check(enemy.AttackDamage == 4 && enemy.Health == 5 && self.Health == 4, "separate enchantments");
        var damaged = Summon(c.Opponent, Yeti);
        Ping(g, damaged);
        var third = (Minion)Play(g, c, "BAR_315", damaged);
        Check(third.Health == 3 && damaged.Health == 2 && damaged.Damage == 1, "current health including damage");
        var tiny = Summon(c.Opponent, Wisp);
        var second = (Minion)Play(g, c, "BAR_315", tiny);
        Check(tiny.Zone == c.Opponent.GraveyardZone && second.Health == 2 && second.AttackDamage == 2, "ties can kill");
    }

    private static void Protector()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        Deck(c, "CS2_024", Yeti, Fireball);
        var high = c.DeckZone.Single(p => p.Card.Id == Fireball);
        var source = Play(g, c, "BAR_042");
        var summoned = c.BoardZone.Interactable.Single(m => m != source);
        Check(high.Zone == c.HandZone && summoned.Card.Cost == 4 && summoned.Card.Implemented,
            "highest spell drawn, exact cost minion");
        Deck(c, Yeti);
        Play(g, c, "BAR_042");
        Check(c.DeckZone.Count == 1 && c.BoardZone.CountInteractable() == 3, "no spell, no summon");
    }

    private static void Saurfang()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        foreach (var id in new[] { "BAR_024", "BAR_031", Wisp }) Kill(g, Summon(c, id));
        Kill(g, Summon(c.Opponent, "BAR_021"));
        var enemy = Summon(c.Opponent, Yeti);
        var other = Summon(c, Croc);
        var self = (Minion)Play(g, c, "BAR_334");
        Check(self.Damage == 0 && other.Damage == 1 && enemy.Damage == 1 &&
            c.BoardZone.Interactable.Count(m => m.Card[GameTag.FRENZY] > 0 && m.Damage == 1) == 2 &&
            c.Opponent.Hero.Damage == 3 && c.DeckZone.Any(p => p.Card.Id == "BAR_031"),
            "both friendly Frenzy deaths revive before the ping and trigger");
    }

    private static void Mankrik()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        Play(g, c, "BAR_721");
        var wife = c.DeckZone.Single(p => p.Card.AssetId == 63593);
        Summon(c.Opponent, "CS2_179");
        Generic.Draw(c, wife);
        var attacker = c.BoardZone.Interactable.Single(m => m.Card.AssetId == 63594);
        Check(wife.Zone == c.GraveyardZone && attacker.Health == 7 && attacker.AttackDamage == 3 &&
            c.Opponent.Hero.Damage == 3 && c.HandZone.Single().Card.Id == Croc,
            "auto cast, attack hero through taunt, draw replacement");
        while (!c.BoardZone.IsFull) Summon(c, Wisp);
        Deck(c, Croc, "BAR_721t");
        Generic.Draw(c, c.DeckZone.Single(p => p.Card.AssetId == 63593));
        Check(c.DeckZone.Count == 0 && c.HandZone.Count == 2 && c.Opponent.Hero.Damage == 3,
            "full board still replaces draw");
    }

    private static void Portal()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        Play(g, c, "BAR_919");
        Check(c.BoardZone.FreeSpace == 6, "nonempty deck");
        Deck(c);
        Play(g, c, "BAR_919");
        Check(c.BoardZone.FreeSpace == 4 && c.BoardZone.Interactable.Length == 2, "untouchable portal");
        End(g);
        var imps = c.BoardZone.Interactable.Where(p => p.Card.AssetId == 63194).ToArray();
        Check(imps.Length == 4 && imps.All(m => m.AttackDamage == 3 && m.Health == 2), "only fills free slots");
        Kill(g, imps[0]);
        End(g);
        Check(c.BoardZone.FreeSpace == 1, "not opponent end");
        End(g);
        Check(c.BoardZone.IsFull, "permanent refill");
        BlackTempleProof.VerifyCloneAndSnapshot(g, "portal persists", branch =>
        {
            var owner = branch.CurrentPlayer.Opponent;
            Kill(branch, owner.BoardZone.Interactable.First(m => m.Card.AssetId == 63194));
            End(branch);
            End(branch);
            Check(owner.BoardZone.IsFull, "portal trigger after restore");
        });
    }

    private static void Soldiers()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        Play(g, c, "BAR_550");
        Play(g, c, "BAR_812");
        Play(g, c, "BAR_879");
        Check(c.SecretZone.Count == 0 && c.BoardZone.Interactable.Count(m => m.Card.AssetId == 63327) == 2, "two soldiers");
        foreach (var soldier in c.BoardZone.Interactable.Where(m => m.Card.AssetId == 63327))
        {
            var stored = PayloadRules.Entries(soldier, 1).Single();
            Check(PayloadRules.SharedWith(stored, c.PlayerId) && !PayloadRules.SharedWith(stored, c.Opponent.PlayerId),
                "only the owner knows the secret behind a soldier");
        }
        BlackTempleProof.VerifyCloneAndSnapshot(g, "soldier secrets", branch =>
        {
            var owner = branch.CurrentPlayer;
            var soldiers = owner.BoardZone.Interactable.Where(m => m.Card.AssetId == 63327).ToArray();
            var copy = (Minion)Generic.Copy(owner, soldiers[0], soldiers[0], Zone.PLAY, preserveBoardMinionState: true);
            Kill(branch, copy);
            Check(owner.SecretZone.Count == 1, "copy retains its secret");
            Kill(branch, soldiers[0]);
            Kill(branch, soldiers[1]);
            Check(owner.SecretZone.Count == 2 && owner.SecretZone.All(x => x.ActivatedTrigger != null)
                && owner.SecretZone.Select(x => x.Card.Id).Order().SequenceEqual(new[] { "BAR_550", "BAR_812" }),
                "distinct secrets restored and rearmed, duplicates rejected");
        });
    }

    private static void Scoundrel()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        Deck(c.Opponent);
        Play(g, c, "BAR_081");
        Check(c.Choice == null && c.HandZone.Count == 0 && c.Opponent.Hero.Damage == 0,
            "empty opponent deck cannot offer, copy or draw");
        Deck(c.Opponent, Wisp, Yeti, Fireball);
        int selected = c.Opponent.DeckZone.Single(p => p.Card.Id == Yeti).Id;
        Play(g, c, "BAR_081");
        Check(Offers(g).Length == 3, "discover three real cards");
        BlackTempleProof.VerifyCloneAndSnapshot(g, "opponent deck discovery", branch =>
        {
            Answer(branch, Yeti);
            var owner = branch.CurrentPlayer;
            var copy = owner.HandZone.Single();
            Check(copy.Card.Id == Yeti && copy.Id != selected && owner.Opponent.HandZone.Single().Id == selected
                && owner.Opponent.DeckZone.Count == 2, "copy for me, original drawn by opponent");
        });
    }

    private static void Combo()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        Play(g, c, "BAR_552");
        var first = Add(c, Yeti);
        Check(first.Cost == 4, "no opening discount");
        Play(g, c, "BAR_552");
        Check(first.Cost == 2, "combo existing card");
        PlayEntity(g, c, first);
        BlackTempleProof.VerifyCloneAndSnapshot(g, "second discount", branch =>
        {
            var owner = branch.CurrentPlayer;
            var spell = Add(owner, Fireball);
            Check(spell.Cost == 2, "new card still discounted");
            PlayEntity(branch, owner, spell, owner.Opponent.Hero);
            Check(Add(owner, Yeti).Cost == 4, "third costs full");
        });
        Play(g, c, "BAR_552");
        var later = Add(c, Yeti);
        Check(later.Cost == 2, "new combo");
        End(g);
        Check(later.Cost == 4, "unused discount expires");
    }

    private static void Shroud()
    {
        var summonedGame = Start();
        var summoner = summonedGame.CurrentPlayer;
        Deck(summoner, Yeti, Fireball);
        Play(summonedGame, summoner, "WC_016");
        var summoned = (Minion)summoner.HandZone.Single();
        Play(summonedGame, summoner, "BAR_080", Summon(summoner, Wisp));
        Check(summoned.Zone == summoner.BoardZone && !summoned.HasStealth, "summon from hand is not a play");

        var g = Start();
        var c = g.CurrentPlayer;
        Deck(c, Wisp, Croc, Fireball);
        Play(g, c, "WC_016");
        Check(c.DeckZone.Single().Card.Id == Fireball && c.HandZone.Count == 2, "draw both minions");
        BlackTempleProof.VerifyCloneAndSnapshot(g, "pending shroud", branch =>
        {
            var owner = branch.CurrentPlayer;
            var first = (Minion)owner.HandZone.First();
            var later = (Minion)owner.HandZone.Last();
            PlayEntity(branch, owner, first);
            Check(first.HasStealth, "played this turn");
            End(branch);
            Check(first.HasStealth, "stealth through opponent turn");
            End(branch);
            Check(!first.HasStealth, "temporary stealth ends");
            PlayEntity(branch, owner, later);
            Check(!later.HasStealth, "unplayed draw loses marker");
        });
    }

    private static void UsePower(Game g)
    {
        var c = g.CurrentPlayer;
        var task = c.Options().First(x => x.PlayerTaskType == PlayerTaskType.HERO_POWER &&
            (x.Target == null || x.Target == c.Opponent.Hero));
        int used = c.UsedMana;
        Check(g.Process(task) && used == c.UsedMana, "zero cost power activation");
    }

    private static void Yoink()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        BorrowTwice();
        int original = c.Hero.HeroPower.Id;
        Play(g, c, "BAR_323");
        var offers = Offers(g);
        Check(offers.Length == 3 && offers.All(p => p.Card.Type == CardType.HERO_POWER &&
            !p.Card.IsSameCardAs(c.Hero.HeroPower.Card)), "three other powers");
        var chosen = offers[1].Card;
        BlackTempleProof.VerifyCloneAndSnapshot(g, "borrowed power choice", branch =>
        {
            Answer(branch, chosen.Id);
            var owner = branch.CurrentPlayer;
            Check(owner.Hero.HeroPower.Card.IsSameCardAs(chosen) && owner.Hero.HeroPower.Cost == 0, "install choice");
            UsePower(branch);
            Check(owner.Hero.HeroPower.Id != original && owner.Hero.HeroPower.IsExhausted, "one charge remains");
        });
        BlackTempleProof.VerifyCloneAndSnapshot(g, "one use left", branch =>
        {
            End(branch);
            End(branch);
            UsePower(branch);
            var restored = branch.CurrentPlayer.Hero.HeroPower;
            Check(restored.Id == original && restored.Cost == 2 && !restored.IsExhausted,
                "second use restores the original ready entity");
        });
    }

    private static void BorrowTwice()
    {
        var g = Start();
        var c = g.CurrentPlayer;
        var original = c.Hero.HeroPower;
        Play(g, c, "BAR_323");
        Answer(g, Offers(g)[0].Card.Id);
        var first = c.Hero.HeroPower;
        UsePower(g);
        Play(g, c, "BAR_323");
        Answer(g, Offers(g)[0].Card.Id);
        UsePower(g);
        End(g);
        End(g);
        UsePower(g);
        Check(c.Hero.HeroPower == first && first.Cost == 0, "nested borrow restores the previous power");
        UsePower(g);
        Check(c.Hero.HeroPower == original, "first power retains its original remaining use");
    }

    private static void Dreams()
    {
        var found = new HashSet<string>();
        for (int seed = 1; seed <= 40 && found.Count < 5; seed++)
        {
            var g = Start(seed);
            var c = g.CurrentPlayer;
            var sleeper = (Minion)Play(g, c, "WC_035");
            Check(sleeper.IsDormant && sleeper.Untouchable, "dormant on entry");
            End(g);
            var dream = c.HandZone.Single();
            Check(dream.Card.Id.StartsWith("DREAM_"), "first dream");
            if (seed == 1) BlackTempleProof.VerifyCloneAndSnapshot(g, "sleeping dream source");
            End(g);
            Check(sleeper.IsDormant && c.HandZone.Count == 2, "only owner end triggers");
            if (found.Add(dream.Card.Id))
            {
                var target = Summon(c.Opponent, Yeti);
                PlayEntity(g, c, dream, dream.Card.Id is "DREAM_04" or "DREAM_05" ? target : null);
                Check(dream.Card.Id switch
                {
                    "DREAM_01" => dream.Card.AssetId == 340 && dream.Card.Cost == 2 && dream.Zone == c.BoardZone,
                    "DREAM_02" => target.IsDead && c.Hero.Damage == 5 && c.Opponent.Hero.Damage == 5 && sleeper.IsDormant,
                    "DREAM_03" => dream is Minion m && m.AttackDamage == 7 && m.Health == 6,
                    "DREAM_04" => target.Zone == c.Opponent.HandZone,
                    "DREAM_05" => target.AttackDamage == 9 && target.Health == 10,
                    _ => false
                }, "resolve " + dream.Card.Id);
                End(g);
                Check(c.HandZone.Count(x => x.Card.Id.StartsWith("DREAM_")) == 1, "second dream");
                End(g);
                Check(!sleeper.IsDormant && !sleeper.Untouchable, "awake after two owner starts");
                if (dream.Card.Id == "DREAM_05") Check(target.IsDead, "nightmare delayed destruction");
                End(g);
                Check(c.HandZone.Count(x => x.Card.Id.StartsWith("DREAM_")) == 1, "no third dream");
            }
        }
        Check(found.Count == 5, "all five live dreams");
    }

    private static void Golems()
    {
        var blocked = Start();
        Deck(blocked.CurrentPlayer, Fireball);
        Play(blocked, blocked.CurrentPlayer, "BAR_079");
        Check(blocked.CurrentPlayer.Choice == null && !blocked.Resolution.HasSuspendedEffect && blocked.CurrentPlayer.HandZone.Count == 0, "four-cost gate");

        var repeated = Start();
        Summon(repeated.CurrentPlayer, "LOE_077");
        Play(repeated, repeated.CurrentPlayer, "BAR_079");
        for (int i = 0; i < 2; i++)
        {
            Answer(repeated, "BAR_079_m" + (i + 1));
            Answer(repeated, Offers(repeated)[1].Card.Id);
            Answer(repeated, Offers(repeated)[2].Card.Id);
        }
        Check(repeated.CurrentPlayer.HandZone.Select(x => x.Cost).SequenceEqual(new[] { 1, 5 }),
            "repeated battlecry builds two independent golems");

        int[][] rows =
        {
            new[] { 63650, 63651, 63652, 63653, 63657, 63660 },
            new[] { 68234, 63651, 71655, 63654, 63658, 63661 },
            new[] { 68235, 63651, 71659, 63656, 63659, 63662 }
        };
        for (int tier = 0; tier < 3; tier++)
        {
            var effects = new HashSet<int>();
            var keywords = new HashSet<int>();
            // Deterministic offer fixtures. Always answer through the public decision API.
            for (int seed = 1; seed <= 48 && (effects.Count < 6 || keywords.Count < 6); seed++)
            {
                var g = Start(seed);
                var c = g.CurrentPlayer;
                var maker = (Minion)Play(g, c, "BAR_079");
                Check(Offers(g).Select(p => p.Card.AssetId).Order().SequenceEqual(new[] { 63666, 63667, 63668 }), "sizes");
                if (seed == 1) BlackTempleProof.VerifyCloneAndSnapshot(g, "golem size");
                Answer(g, "BAR_079_m" + (tier + 1));
                var herbs = Offers(g);
                Check(herbs.Select(x => x.Card.AssetId).Distinct().Count() == 3, "three herbs");
                var herb = herbs.OrderBy(p => keywords.Contains(p.Card.AssetId)).First().Card;
                if (seed == 1) BlackTempleProof.VerifyCloneAndSnapshot(g, "golem keyword");
                Answer(g, herb.Id);
                var finishes = Offers(g);
                Check(finishes.Select(p => p.Card.AssetId).Distinct().Count() == 3 &&
                    finishes.All(p => rows[tier].Contains(p.Card.AssetId)), "tier-specific final options");
                var finish = finishes.OrderBy(p => effects.Contains(p.Card.AssetId)).First().Card;
                if (seed == 1) BlackTempleProof.VerifyCloneAndSnapshot(g, "golem final", b => Answer(b, finish.Id));
                else Answer(g, finish.Id);
                int index = Array.IndexOf(rows[tier], finish.AssetId);
                keywords.Add(herb.AssetId);
                effects.Add(finish.AssetId);
                int size = new[] { 1, 5, 10 }[tier], amount = 1 << tier;
                for (int i = 0; i < 3; i++) Summon(c.Opponent, Yeti);
                void Resolve(Game branch)
                {
                    var owner = branch.CurrentPlayer;
                    var body = (Minion)owner.HandZone.Single();
                    Check(body.Card.AssetId == 63666 + tier && body.Cost == size && body.AttackDamage == size &&
                        body.Health == size && body.Card[GameTag.MODULAR_ENTITY_PART_1] == herb.AssetId &&
                        body.Card[GameTag.MODULAR_ENTITY_PART_2] == finish.AssetId, "crafted body and recipe");
                    var shown = PowerHistoryBuilder.FullEntity(body).Entity.Tags;
                    Check(shown[GameTag.MODULAR_ENTITY_PART_1] == herb.AssetId &&
                        shown[GameTag.MODULAR_ENTITY_PART_2] == finish.AssetId &&
                        shown[GeneratedDefinitionRules.TextBuilder] == 14, "history preserves both ingredients");
                    PlayEntity(branch, owner, body);
                    bool Keyword(Minion m) => herb.AssetId switch
                    {
                        63644 => m.IsRush, 63645 => m.HasTaunt, 63646 => m.HasDivineShield,
                        63647 => m.HasLifeSteal, 63648 => m.HasStealth, 63649 => m.Poisonous, _ => false
                    };
                    Check(Keyword(body), "keyword " + herb.Id);
                    if (index == 1)
                    {
                        var duplicate = owner.BoardZone.Interactable.Single(m => m.Id != maker.Id && m != body);
                        var copyTags = PowerHistoryBuilder.FullEntity(duplicate).Entity.Tags;
                        Check(copyTags[GeneratedDefinitionRules.TextBuilder] == 14 &&
                            copyTags[GameTag.MODULAR_ENTITY_PART_1] == herb.AssetId, "copied recipe visible");
                    }
                    var enemies = owner.Opponent.BoardZone.Interactable;
                    var friend = (Minion)branch.IdEntityDic[maker.Id];
                    Check(index switch
                    {
                        0 => friend.Health == 3 + amount && friend.AttackDamage == 3 + amount && body.Health == size,
                        1 => owner.BoardZone.Interactable.Count(m => m.Card.AssetId == body.Card.AssetId && Keyword(m)) == 2,
                        2 => enemies.Count(m => m.IsFrozen) == tier + 1,
                        3 => body.Poisonous ? enemies.Length == 2 - tier : enemies.Count(m => m.Damage == 3) == tier + 1,
                        4 => owner.CurrentSpellPower == amount,
                        5 => owner.HandZone.Count == amount,
                        _ => false
                    }, "golem effect " + finish.Id + " with " + herb.Id);
                }
                BlackTempleProof.VerifyCloneAndSnapshot(g, "crafted " + finish.Id, Resolve);
            }
            Check(effects.Count == 6 && keywords.Count == 6, "all ingredients at tier " + tier);
        }
    }
}
