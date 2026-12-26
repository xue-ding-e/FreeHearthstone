using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using L = LocationProofs;

// REVENDRETH (Murder at Castle Nathria, set 1691) non-Infuse batch: deterministic runtime proof for every card
// registered by WildRevendrethBatch that does not wait on the Infuse transformation.
internal static class RevendrethBatchProof
{
    private const string SilverHandRecruit = "CS2_101t";
    private const string Muckmare = "REV_012t";
    private const string Gravewing = "REV_375t";
    private const string VolatileSkeleton = "REV_845";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "revendreth: " + message);

    private static Game NewGame(string[] p1Hand = null, string[] p1Deck = null, string[] p2Hand = null,
        string[] p2Deck = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.MAGE, CardClass p2Class = CardClass.WARRIOR, int seed = 31)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1Class, Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            Player1StartingHand = p1Hand, Player2StartingHand = p2Hand,
            Player1StartingBoard = p1Board, Player2StartingBoard = p2Board
        });
        game.StartGame();
        game.Player1.BaseMana = 10; game.Player2.BaseMana = 10;
        // StartingHand is staged in addition to the normal opening draw. Keep exactly the requested hand cards
        // (or none when no array was supplied) so hand/deck assertions are exact.
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            var explicitHand = owner == game.Player1 ? p1Hand : p2Hand;
            var remaining = explicitHand == null
                ? new Dictionary<string, int>()
                : explicitHand.GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
            foreach (var opening in owner.HandZone.ToArray())
            {
                if (remaining.TryGetValue(opening.Card.Id, out int count) && count > 0)
                {
                    remaining[opening.Card.Id] = count - 1;
                    continue;
                }
                owner.HandZone.Remove(opening); owner.SetasideZone.Add(opening);
            }
        }
        return game;
    }

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static IPlayable PutInHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        Generic.AddHandPhase(c, entity);
        return entity;
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void PlayHand(Game g, Controller p, string id, ICharacter target = null)
    {
        var card = InHand(p, id);
        Core2026Proof.PlayEntity(g, p, card, target);
    }

    // Plays a hand card without Core2026Proof.PlayEntity's BaseMana = 10 reset (needed for mana-crystal and
    // remaining-mana affordability assertions).
    private static void PlayAtMana(Game g, Controller p, string id, int mana, ICharacter target = null)
    {
        var card = InHand(p, id);
        p.BaseMana = mana; p.UsedMana = 0; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play at custom mana missing: " + id);
        Check(g.Process(task), "legal play at custom mana rejected: " + id);
    }

    // A used location skips the next owner turn: reopen through two full rounds (p2, p1, p2, p1).
    private static void Reopen(Game g) { for (int i = 0; i < 4; i++) L.End(g); }

    private static Minion Only(Controller c, string id)
    {
        var matches = c.BoardZone.GetAll().Where(m => m.Card.Id == id).ToArray();
        Check(matches.Length == 1, $"{c.Name} has exactly one {id} (found {matches.Length})");
        return matches[0];
    }

    internal static void Run()
    {
        ReusedCoreModules();
        Locations();
        SimpleSpellsAndMinions();
        DeathrattleTokens();
        EndTurnHandAndSecret();
        CopyRecruitOrderAndImps();
        InfuseCards();
        RoundFourCards();
        RoundFourDormant();
        RoundSixCards();
        RoundSixPartTwo();
        RoundEightCards();
        RoundEightPartTwo();
        RoundTenCards();
        RoundTenPartTwo();
        RoundElevenCards();
        RoundElevenPartTwo();
        RoundTwelveCards();
        RoundTwelvePartTwo();
        RoundThirteenCards();
        RoundFourteenCards();
        RoundSixteenCards();
        RoundSeventeenCards();
        RoundSeventeenPartTwo();
        RoundNineteenCards();
        RoundNineteenPartTwo();
        RoundTwentyCards();
        WeaponAndCostAuras();
        Console.WriteLine("PASS revendreth-batch: 144 REVENDRETH cards registered (+ inherited REV_946) verified");
    }

    // ---------------------------------------------------------------- reused CORE modules

    private static void ReusedCoreModules()
    {
        // REV_023 Demolition Renovator: destroys an enemy location; tradeable stays functional.
        {
            var g = NewGame(p1Hand: new[] { "REV_023" }, p2Class: CardClass.MAGE);
            var p = g.Player1;
            var enemy = L.Location(p.Opponent);
            var card = InHand(p, "REV_023");
            var plays = p.Options().OfType<PlayCardTask>().Where(t => t.Source == card).ToArray();
            Check(plays.Any(t => t.ActionTarget == enemy), "REV_023 can target enemy location");
            Check(g.Process(plays.First(t => t.ActionTarget == enemy)), "REV_023 played");
            Check(enemy.Zone == p.Opponent.GraveyardZone, "REV_023 destroys enemy location");
            Check(p.BoardZone.Any(m => m.Card.Id == "REV_023" && m.AttackDamage == 3 && m.Health == 3), "REV_023 body 3/3");
            var trade = NewGame(p1Hand: new[] { "REV_023" });
            var trader = trade.Player1;
            var tradeCard = InHand(trader, "REV_023");
            var tradeTask = trader.Options().OfType<TradeCardTask>().Single(t => t.Source == tradeCard);
            Check(trade.Process(tradeTask) && tradeCard.Zone == trader.DeckZone && trader.UsedMana == 1, "REV_023 Tradeable works");
        }

        // REV_308 Maze Guide: summons a random 2-cost minion.
        for (int seed = 1; seed <= 3; seed++)
        {
            var g = NewGame(p1Hand: new[] { "REV_308" }, seed: seed);
            var p = g.Player1;
            int before = p.BoardZone.Count;
            PlayHand(g, p, "REV_308");
            Check(p.BoardZone.Count == before + 2, "REV_308 summons itself and one 2-cost minion");
            var summoned = p.BoardZone.GetAll().Single(m => m.Card.Id != "REV_308");
            Check(summoned.Card.Cost == 2 && summoned.Card.Collectible && summoned.Card.Implemented,
                "REV_308 summons a real implemented 2-cost collectible minion: " + summoned.Card.Id);
        }

        // REV_946 Steamcleaner: destroys only deck cards that did not start in the deck.
        {
            var g = NewGame(p1Hand: new[] { "REV_946" });
            var p = g.Player1;
            var source = (IEntity)p.Hero;
            var originalP1 = p.DeckZone.ToArray();
            var originalP2 = p.Opponent.DeckZone.ToArray();
            var createdP1 = p.DeckZone.AddGenerated(Cards.FromId("CS2_172"), source);
            var createdP2 = p.Opponent.DeckZone.AddGenerated(Cards.FromId("CS2_172"), source);
            Check(createdP1 != null && createdP2 != null, "Steamcleaner fixture generated cards");
            int p1Count = p.DeckZone.Count, p2Count = p.Opponent.DeckZone.Count;
            PlayHand(g, p, "REV_946");
            Check(originalP1.All(c => c.Zone == p.DeckZone) && originalP2.All(c => c.Zone == p.Opponent.DeckZone),
                "Steamcleaner keeps starting deck cards");
            Check(createdP1.Zone == p.GraveyardZone && createdP2.Zone == p.Opponent.GraveyardZone,
                "Steamcleaner destroys generated deck cards on both sides");
            Check(p.DeckZone.Count == p1Count - 1 && p.Opponent.DeckZone.Count == p2Count - 1,
                "Steamcleaner removes exactly one generated card per deck");
        }

        // REV_990 Sanguine Depths: deals 1 to target minion and gives +2 Attack.
        {
            var g = NewGame();
            var p = g.Player1;
            var victim = L.Minion(p.Opponent, "CS2_182");
            var loc = L.Play(p, "REV_990");
            Check(loc.Card.Id == "REV_990" && loc.Durability == 3, "REV_990 location 3 durability");
            L.Use(loc, victim);
            Check(victim.Damage == 1 && victim.AttackDamage == 6, "REV_990 deals 1 and gives +2 Attack (4/5 -> 6/4)");
            Check(loc.Durability == 2 && loc.IsExhausted, "REV_990 consumed one durability and closed");
        }
        Console.WriteLine("PASS REV_023 REV_308 REV_946 REV_990 (reused CORE modules)");
    }

    // ---------------------------------------------------------------- locations

    private static void Locations()
    {
        // REV_983 Great Hall: set target minion's Attack and Health to 3.
        {
            var g = NewGame();
            var p = g.Player1;
            var loc = L.Play(p, "REV_983");
            var victim = L.Minion(p.Opponent, "CS2_182");
            victim.TakeDamage(victim, 2);
            var buffed = L.Minion(p, "CS2_172");
            buffed.AttackDamage = 7;
            g.DeathProcessingAndAuraUpdate();
            Check(victim.Damage == 2 && victim.AttackDamage == 4, "Great Hall fixture damaged 4/3");
            L.Use(loc, victim);
            Check(victim.AttackDamage == 3 && victim.Health == 3 && victim.Damage == 0,
                "REV_983 sets a damaged 4/3 to a clean 3/3");
            Check(loc.Durability == 2 && loc.IsExhausted, "REV_983 consumed one durability");
            Reopen(g);
            Check(!loc.IsExhausted, "REV_983 reopened on the next owner turn");
            L.Use(loc, buffed);
            Check(buffed.AttackDamage == 3 && buffed.Health == 3, "REV_983 resets a buffed minion to 3/3");
        }

        // REV_602 Nightcloak Sanctum: Freeze a minion, summon a 2/2 Volatile Skeleton.
        {
            var g = NewGame();
            var p = g.Player1;
            var loc = L.Play(p, "REV_602");
            var victim = L.Minion(p.Opponent, "CS2_182");
            var other = L.Minion(p.Opponent, "CS2_172");
            L.Use(loc, victim);
            Check(victim.IsFrozen && !other.IsFrozen, "REV_602 freezes only the target minion");
            var skeleton = Only(p, VolatileSkeleton);
            Check(skeleton.AttackDamage == 2 && skeleton.Health == 2 && skeleton.IsRace(Race.UNDEAD), "REV_602 summons a 2/2 Volatile Skeleton");
            Check(loc.Durability == 2, "REV_602 consumed one durability");
        }

        // REV_750 Sinstone Graveyard: Ghost is 1/1 plus +1/+1 for each other card played this turn.
        {
            var g = NewGame(p1Hand: new[] { "REV_750", "GAME_005", "GAME_005", "GAME_005" });
            var p = g.Player1;
            var loc = (BoardObject)Entity.FromCard(p, Cards.FromId("REV_750"), zone: p.HandZone);
            Check(g.Process(PlayCardTask.Any(p, loc)), "REV_750 played");
            Check(p.NumCardsPlayedThisTurn == 1, "REV_750 play counts as one card played");
            L.Use(loc);
            var first = p.BoardZone.GetAll().Single(m => m.Card.Id == "REV_750t2");
            Check(first.AttackDamage == 1 && first.Health == 1, "REV_750 alone summons a 1/1 Ghost (itself is not an 'other' card)");
            Reopen(g);
            Check(!loc.IsExhausted, "REV_750 reopened on next owner turn");
            // Two other cards played this turn (the Graveyard was played on an earlier turn): 1/1 + 2/2.
            PlayHand(g, p, "GAME_005");
            PlayHand(g, p, "GAME_005");
            Check(p.NumCardsPlayedThisTurn == 2, "REV_750 fixture played two other cards this turn");
            L.Use(loc);
            var ghosts = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_750t2").ToArray();
            Check(ghosts.Length == 2, "REV_750 summoned a second Ghost");
            var second = ghosts.First(m => m.Id != first.Id);
            Check(second.AttackDamage == 3 && second.Health == 3, "REV_750 Ghost is 3/3 after two other cards played");
            Check(loc.Zone == p.GraveyardZone && p.BoardZone.LocationCount == 0, "REV_750 retired after final charge");
        }

        // REV_371 Vile Library: +1/+1 once, repeated for each Imp you control.
        {
            var g = NewGame();
            var p = g.Player1;
            var loc = L.Play(p, "REV_371");
            var victim = L.Minion(p, "CS2_182");
            var enemy = L.Minion(p.Opponent, "CS2_182");
            Check(!g.Process(new ActivateLocationTask(p, loc, enemy)), "REV_371 rejects an enemy minion target");
            L.Use(loc, victim);
            Check(victim.AttackDamage == 5 && victim.Health == 6, "REV_371 with no Imps gives +1/+1");
            // Next owner turn: two friendly Imps -> +1/+1 three times total.
            Reopen(g);
            L.Minion(p, "EX1_319");
            L.Minion(p, "EX1_319");
            L.Minion(p.Opponent, "EX1_319");
            var before = victim.Health;
            L.Use(loc, victim);
            Check(victim.AttackDamage == 8 && victim.Health == before + 3, "REV_371 with two friendly Imps gives +3/+3 (enemy Imp excluded)");
            Check(loc.Zone == p.GraveyardZone, "REV_371 retired after final charge");
        }

        // REV_923 Muck Pools: transforms a friendly minion into one that costs (1) more.
        {
            var g = NewGame();
            var p = g.Player1;
            var loc = L.Play(p, "REV_923");
            var friend = L.Minion(p, "EX1_319"); // 1-cost 3/2
            var enemy = L.Minion(p.Opponent, "EX1_319");
            Check(!g.Process(new ActivateLocationTask(p, loc, enemy)), "REV_923 rejects an enemy minion target");
            L.Use(loc, friend);
            Check(friend.Card.Id != "EX1_319" && friend.Card.Cost == 2 && friend.Zone == p.BoardZone,
                "REV_923 transforms the friendly 1-cost minion into a 2-cost minion: " + friend.Card.Id);
            Check(enemy.Card.Id == "EX1_319" && enemy.Card.Cost == 1, "REV_923 leaves enemy minions alone");
            Check(loc.Durability == 2 && loc.IsExhausted, "REV_923 consumed one durability");
        }
        Console.WriteLine("PASS REV_983 REV_602 REV_750 REV_371 REV_923 (REVENDRETH locations)");
    }

    // ---------------------------------------------------------------- simple spells & minions

    private static void SimpleSpellsAndMinions()
    {
        // REV_307 Natural Causes: deal 2 damage, summon a 2/2 Treant.
        {
            var g = NewGame(p1Hand: new[] { "REV_307" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var victim = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_307", victim);
            Check(victim.Damage == 2, "REV_307 deals 2 to a minion");
            var treant = Only(p, "REV_336t2");
            Check(treant.AttackDamage == 2 && treant.Health == 2 && treant.Card.Name == "Treant", "REV_307 summons the official 2/2 Treant token");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_307" }, p1Board: new[] { "CS2_142" });
            var p = g.Player1;
            PlayHand(g, p, "REV_307", p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 3, "REV_307 $2 damage scales with Spell Damage +1");
            Check(p.BoardZone.Count(m => m.Card.Id == "REV_336t2") == 1, "REV_307 still summons Treant when hitting a hero");
        }

        // REV_351 Roosting Gargoyle: Battlecry: Give a friendly Beast +2 Attack (optional target).
        {
            var g = NewGame(p1Hand: new[] { "REV_351" });
            var p = g.Player1;
            var beast = L.Minion(p, "CS2_172");
            var nonBeast = L.Minion(p, "CS2_182");
            var enemyBeast = L.Minion(p.Opponent, "CS2_172");
            var card = InHand(p, "REV_351");
            var targets = p.Options().OfType<PlayCardTask>().Where(t => t.Source == card)
                .Select(t => t.ActionTarget).ToArray();
            Check(targets.Contains(beast) && !targets.Contains(nonBeast) && !targets.Contains(enemyBeast),
                "REV_351 only offers friendly Beasts as targets");
            Core2026Proof.PlayEntity(g, p, card, beast);
            Check(beast.AttackDamage == 5 && nonBeast.AttackDamage == 4 && enemyBeast.AttackDamage == 3,
                "REV_351 gives the chosen friendly Beast +2 Attack only");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_351" });
            var p = g.Player1;
            var nonBeast = L.Minion(p, "CS2_182");
            var card = InHand(p, "REV_351");
            Check(p.Options().OfType<PlayCardTask>().Any(t => t.Source == card && t.ActionTarget == null),
                "REV_351 is playable without a friendly Beast");
            Core2026Proof.PlayEntity(g, p, card);
            Check(nonBeast.AttackDamage == 4 && p.BoardZone.Count(m => m.Card.Id == "REV_351") == 1,
                "REV_351 without a Beast resolves as a vanilla 2/3");
        }

        // REV_936 Crud Caretaker: Battlecry: Summon a 3/5 Elemental with Taunt.
        {
            var g = NewGame(p1Hand: new[] { "REV_936" });
            var p = g.Player1;
            PlayHand(g, p, "REV_936");
            var filth = Only(p, "REV_936t");
            Check(filth.AttackDamage == 3 && filth.Health == 5 && filth.HasTaunt && filth.IsRace(Race.ELEMENTAL),
                "REV_936 summons a 3/5 Taunt Elemental");
        }

        // REV_505 Cold Case: Summon two 2/2 Volatile Skeletons. Gain 4 Armor.
        {
            var g = NewGame(p1Hand: new[] { "REV_505" });
            var p = g.Player1;
            PlayHand(g, p, "REV_505");
            Check(p.BoardZone.Count == 2 && p.BoardZone.GetAll().All(m => m.Card.Id == VolatileSkeleton && m.AttackDamage == 2 && m.Health == 2),
                "REV_505 summons two 2/2 Volatile Skeletons");
            Check(p.Hero.Armor == 4, "REV_505 gains 4 Armor");
        }

        // REV_249 The Light! It Burns!: damage equal to target's Attack, spell-damage scaled.
        {
            var g = NewGame(p1Hand: new[] { "REV_249" }, p1Board: new[] { "CS2_142" }, p2Board: new[] { "CS2_182", "REV_839" });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            var totem = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "REV_839");
            PlayHand(g, p, "REV_249", yeti);
            Check(yeti.Damage == 5, "REV_249 deals Attack (4) + Spell Damage (1) = 5");
            Check(totem.Damage == 0 && totem.Health == 3, "REV_249 leaves untargeted minions alone");
            // A zero-Attack minion takes no damage.
            var g2 = NewGame(p1Hand: new[] { "REV_249" }, p2Board: new[] { "REV_839" });
            var p2 = g2.Player1;
            var zero = Only(p2.Opponent, "REV_839");
            PlayHand(g2, p2, "REV_249", zero);
            Check(zero.Damage == 0 && zero.Health == 3, "REV_249 deals 0 to a 0-Attack minion");
        }

        // REV_840 Deathborne: deal 2 to all minions, summon a 2/2 Volatile Skeleton for each killed.
        {
            // Both 3/2 Raptors die; the 4/5 Yetis on both sides survive at 3 Health. No deathrattle interferes.
            var g = NewGame(p1Hand: new[] { "REV_840" }, p1Board: new[] { "CS2_182", "CS2_172" }, p2Board: new[] { "CS2_172", "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_840");
            Check(p.BoardZone.Count(m => m.Card.Id == VolatileSkeleton) == 2, "REV_840 summons one skeleton for each of the two minions killed");
            Check(p.BoardZone.Any(m => m.Card.Id == "CS2_182" && m.Health == 3), "REV_840 leaves the friendly Yeti at 3 Health");
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone[0].Card.Id == "CS2_182" && p.Opponent.BoardZone[0].Health == 3,
                "REV_840 kills the 3/2 enemy and leaves the enemy Yeti at 3 Health");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_840" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_840");
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "CS2_182", "REV_840 with no kills summons no skeleton");
        }

        // REV_372 Shadow Waltz: one Twirling Shadow, plus a second if any minion died this turn.
        {
            var g = NewGame(p1Hand: new[] { "REV_372" });
            var p = g.Player1;
            PlayHand(g, p, "REV_372");
            var shadow = Only(p, "REV_372t");
            Check(shadow.AttackDamage == 3 && shadow.Health == 5 && shadow.HasTaunt, "REV_372 summons a 3/5 Taunt Shadow");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_372" }, p2Board: new[] { "CS2_172" });
            var p = g.Player1;
            Core2026Proof.Kill(g, Only(p.Opponent, "CS2_172"));
            PlayHand(g, p, "REV_372");
            Check(p.BoardZone.Count(m => m.Card.Id == "REV_372t") == 2, "REV_372 summons two Shadows after a minion died this turn");
        }
        Console.WriteLine("PASS REV_307 REV_351 REV_936 REV_505 REV_249 REV_840 REV_372");
    }

    // ---------------------------------------------------------------- deathrattle tokens

    private static void DeathrattleTokens()
    {
        foreach (var (card, token, atk, health, taunt, rush) in new[]
        {
            ("REV_356", "REV_350t", 2, 1, false, false),
            ("REV_012", Muckmare, 2, 4, true, false),
            ("REV_375", Gravewing, 8, 8, false, true)
        })
        {
            var g = NewGame(p1Hand: new[] { card });
            var p = g.Player1;
            PlayHand(g, p, card);
            var host = Only(p, card);
            Core2026Proof.Kill(g, host);
            Check(!p.BoardZone.Any(m => m.Card.Id == card), $"{card} died");
            var summoned = Only(p, token);
            Check(summoned.AttackDamage == atk && summoned.Health == health && summoned.HasTaunt == taunt && summoned.IsRush == rush,
                $"{card} Deathrattle summons {token} {atk}/{health} taunt={taunt} rush={rush}");
        }

        // REV_845 Volatile Skeleton: Deathrattle: Deal 2 damage to a random enemy.
        for (int seed = 1; seed <= 4; seed++)
        {
            var g = NewGame(p2Board: new[] { "CS2_182", "CS2_182" }, seed: seed);
            var p = g.Player1;
            var skeleton = L.Minion(p, VolatileSkeleton);
            Core2026Proof.Kill(g, skeleton);
            int total = p.Opponent.Hero.Damage + p.Opponent.BoardZone.GetAll().Sum(m => m.Damage);
            Check(total == 2, "REV_845 deals exactly 2 total damage to one random enemy (seed " + seed + ")");
            Check(p.Opponent.BoardZone.GetAll().Count(m => m.Damage == 2) <= 1, "REV_845 hits a single random enemy");
        }

        // REV_251 Sinrunner: Deathrattle: Destroy a random enemy minion.
        for (int seed = 1; seed <= 4; seed++)
        {
            var g = NewGame(p2Board: new[] { "CS2_182", "CS2_172" }, seed: seed);
            var p = g.Player1;
            Core2026Proof.Kill(g, L.Minion(p, "REV_251"));
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.GraveyardZone.Any(m => m.Card.Id is "CS2_182" or "CS2_172"),
                "REV_251 destroys exactly one random enemy minion (seed " + seed + ")");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            Core2026Proof.Kill(g, L.Minion(p, "REV_251"));
            Check(p.Opponent.BoardZone.Count == 0, "REV_251 with no enemy minions resolves harmlessly");
        }
        Console.WriteLine("PASS REV_356 REV_012 REV_375 REV_845 REV_251 (deathrattle tokens)");
    }

    // ---------------------------------------------------------------- end of turn, hand buff, secret, branching

    private static void EndTurnHandAndSecret()
    {
        // REV_839 Sinstone Totem: At the end of your turn, gain +1 Health.
        {
            var g = NewGame(p1Hand: new[] { "REV_839" });
            var p = g.Player1;
            PlayHand(g, p, "REV_839");
            var totem = Only(p, "REV_839");
            Check(totem.AttackDamage == 0 && totem.Health == 3 && totem.IsRace(Race.TOTEM), "REV_839 enters as a 0/3 Totem");
            Core2026Proof.End(g);
            Check(totem.Health == 4, "REV_839 gains +1 Health at end of owner's turn");
            Check(totem.Zone == p.BoardZone, "REV_839 stays in play after end of turn");
            Core2026Proof.End(g);
            Check(totem.Health == 4, "REV_839 does not grow at the opponent's turn end");
            Core2026Proof.End(g); // back to owner's turn
            Core2026Proof.End(g); // owner's second turn end
            Check(totem.Health == 5, "REV_839 gains +1 Health again on the next own turn end");
        }

        // REV_338 Dredger Staff: Battlecry: Give minions in your hand +1 Health.
        {
            var g = NewGame(p1Hand: new[] { "REV_338", "CS2_182", "CS2_029" });
            var p = g.Player1;
            var yeti = (Minion)InHand(p, "CS2_182");
            var fireball = InHand(p, "CS2_029");
            Check(yeti.Health == 5 && yeti.AttackDamage == 4, "Dredger Staff fixture Yeti is 4/5 in hand");
            PlayHand(g, p, "REV_338");
            Check(yeti.Health == 6, "REV_338 gives minions in hand +1 Health");
            Check(fireball.Zone == p.HandZone && fireball.AppliedEnchantments?.Any() != true, "REV_338 does not enchant spells in hand");
            Core2026Proof.PlayEntity(g, p, yeti);
            var playedYeti = Only(p, "CS2_182");
            Check(playedYeti.AttackDamage == 4 && playedYeti.Health == 6 && playedYeti.BaseHealth == 6,
                "REV_338 hand-buffed Yeti enters play as 4/6");
        }

        // REV_900 Scuttlebutt Ghoul: Taunt; Battlecry: If you control a Secret, summon a copy of this.
        {
            var g = NewGame(p1Hand: new[] { "REV_900" });
            var p = g.Player1;
            PlayHand(g, p, "REV_900");
            Check(p.BoardZone.Count == 1, "REV_900 without a Secret summons no copy");
            var g2 = NewGame(p1Hand: new[] { "REV_827", "REV_900" });
            var p2 = g2.Player1;
            PlayHand(g2, p2, "REV_827");
            Check(p2.SecretZone.Count == 1, "Scuttlebutt fixture has an armed Secret");
            PlayHand(g2, p2, "REV_900");
            var ghouls = p2.BoardZone.GetAll().Where(m => m.Card.Id == "REV_900").ToArray();
            Check(ghouls.Length == 2 && ghouls.All(m => m.AttackDamage == 2 && m.Health == 5 && m.HasTaunt),
                "REV_900 with a Secret summons a 2/5 Taunt copy of itself");
            Check(ghouls[0].Id != ghouls[1].Id, "REV_900 copy is a separate entity");
        }

        // MAW_028 Mawsworn Bailiff: Taunt; Battlecry: If you have 4 or more Armor, gain +4/+4.
        foreach (var (armor, expected) in new[] { (0, 4), (3, 4), (4, 8), (7, 8) })
        {
            var g = NewGame(p1Hand: new[] { "MAW_028" });
            var p = g.Player1;
            if (armor > 0) p.Hero.GainArmor(p.Hero, armor);
            PlayHand(g, p, "MAW_028");
            var bailiff = Only(p, "MAW_028");
            Check(bailiff.AttackDamage == expected && bailiff.Health == expected && bailiff.HasTaunt,
                $"MAW_028 with {armor} Armor becomes {expected}/{expected} Taunt");
        }

        // MAW_008 Sightless Magistrate: Both players draw until they have 5 cards.
        {
            var g = NewGame(p1Hand: new[] { "MAW_008" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_182", 10).ToArray());
            for (int i = 0; i < 2; i++) PutInHand(p.Opponent, "CS2_172");
            PlayHand(g, p, "MAW_008");
            Check(p.HandZone.Count == 5 && p.Opponent.HandZone.Count == 5,
                "MAW_008 fills both players to 5 cards");
            Check(p.DeckZone.Count == 5 && p.Opponent.DeckZone.Count == 7,
                $"MAW_008 draws exactly the missing cards for each player (p deck={p.DeckZone.Count}, opp deck={p.Opponent.DeckZone.Count}, p hand={p.HandZone.Count}, opp hand={p.Opponent.HandZone.Count})");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_008" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_182", 10).ToArray());
            for (int i = 0; i < 7; i++) PutInHand(p, "CS2_172");
            for (int i = 0; i < 7; i++) PutInHand(p.Opponent, "CS2_172");
            Check(p.HandZone.Count == 8 && p.Opponent.HandZone.Count == 7, "MAW_008 fixture has 8 (7 after play) and 7 cards");
            PlayHand(g, p, "MAW_008");
            Check(p.HandZone.Count == 7 && p.Opponent.HandZone.Count == 7,
                "MAW_008 does not overdraw players already at or above 5 cards");
            Check(p.DeckZone.Count == 10 && p.Opponent.DeckZone.Count == 10, "MAW_008 draws nothing when both hands are large enough");
        }

        // MAW_027 Call to the Stand: Your opponent summons a random minion from their hand.
        {
            var g = NewGame(p1Hand: new[] { "MAW_027" });
            var p = g.Player1;
            PutInHand(p.Opponent, "CS2_182");
            PutInHand(p.Opponent, "CS2_029");
            PlayHand(g, p, "MAW_027");
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone[0].Card.Id == "CS2_182",
                "MAW_027 makes the opponent summon their only minion from hand");
            Check(p.Opponent.HandZone.Count == 1 && p.Opponent.HandZone[0].Card.Id == "CS2_029",
                "MAW_027 leaves the opponent's spell in hand");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_027" });
            var p = g.Player1;
            PutInHand(p.Opponent, "CS2_029");
            PlayHand(g, p, "MAW_027");
            Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.HandZone.Count == 1,
                "MAW_027 with no minion in opponent's hand resolves harmlessly");
        }

        // REV_827 Sticky Situation: Secret: After your opponent casts a spell, summon a 3/4 Spider with Stealth.
        {
            var g = NewGame(p1Hand: new[] { "REV_827" });
            var p = g.Player1;
            PlayHand(g, p, "REV_827");
            var secret = p.SecretZone.Single();
            Check(secret.Card.Id == "REV_827", "REV_827 is armed as a Secret");
            Core2026Proof.End(g);
            // Opponent plays a minion: the Secret must stay armed.
            PutInHand(p.Opponent, "CS2_182");
            Core2026Proof.PlayEntity(g, p.Opponent, InHand(p.Opponent, "CS2_182"));
            Check(secret.Zone == p.SecretZone && p.BoardZone.Count == 0, "REV_827 does not trigger on a minion");
            // Opponent casts a spell: reveal, move to graveyard, summon the Spider.
            PutInHand(p.Opponent, "CS2_008");
            var spell = InHand(p.Opponent, "CS2_008");
            p.Opponent.BaseMana = 10; p.Opponent.UsedMana = 0;
            var task = p.Opponent.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source.Id == spell.Id && t.Target?.Id == p.Hero.Id);
            Check(g.Process(task), "opponent spell accepted");
            Check(secret.Zone == p.GraveyardZone && secret[GameTag.REVEALED] == 1, "REV_827 revealed by opponent's spell");
            var spider = Only(p, "REV_827t");
            Check(spider.AttackDamage == 3 && spider.Health == 4 && spider.HasStealth && spider.IsRace(Race.BEAST),
                "REV_827 summons a 3/4 Stealth Spider");
        }
        Console.WriteLine("PASS REV_839 REV_338 REV_900 MAW_028 MAW_008 MAW_027 REV_827");
    }

    // ---------------------------------------------------------------- copies, recruits, order, Imp synergy

    private static void CopyRecruitOrderAndImps()
    {
        // REV_517 Criminal Lineup: summon 3 copies of a friendly minion; Overload (2).
        {
            var g = NewGame(p1Hand: new[] { "REV_517" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var target = Only(p, "CS2_182");
            PlayHand(g, p, "REV_517", target);
            Check(p.BoardZone.Count == 4 && p.BoardZone.GetAll().All(m => m.Card.Id == "CS2_182" && m.AttackDamage == 4 && m.Health == 5),
                "REV_517 summons three copies of the chosen 4/5");
            Check(p.OverloadOwed == 2, "REV_517 overloads for 2 (Card.Overload corrected from export tag 2731)");
            Check(p.BoardZone.GetAll().Select(m => m.Id).Distinct().Count() == 4, "REV_517 copies are distinct entities");
        }

        // REV_334 Burden of Pride: three 1/3 Taunt Jailers, +1/+1 at 20 or less Health.
        foreach (var (damage, atk, health) in new[] { (0, 1, 3), (9, 1, 3), (10, 2, 4), (15, 2, 4) })
        {
            var g = NewGame(p1Hand: new[] { "REV_334" });
            var p = g.Player1;
            if (damage > 0) p.Hero.TakeDamage(p.Hero, damage);
            PlayHand(g, p, "REV_334");
            var jailers = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_334t").ToArray();
            Check(jailers.Length == 3 && jailers.All(m => m.HasTaunt && m.AttackDamage == atk && m.Health == health),
                $"REV_334 at {p.Hero.Health} Health summons three {atk}/{health} Taunt Jailers");
        }

        // MAW_015 Jury Duty: summon two Silver Hand Recruits; give all your Silver Hand Recruits +1/+1.
        {
            var g = NewGame(p1Hand: new[] { "MAW_015" }, p1Board: new[] { SilverHandRecruit, "CS2_182" });
            var p = g.Player1;
            var yeti = p.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            PlayHand(g, p, "MAW_015");
            var recruits = p.BoardZone.GetAll().Where(m => m.Card.Id == SilverHandRecruit).ToArray();
            Check(recruits.Length == 3 && recruits.All(m => m.AttackDamage == 2 && m.Health == 2),
                "MAW_015 summons two Recruits and buffs all three friendly Recruits to 2/2");
            Check(yeti.AttackDamage == 4 && yeti.Health == 5, "MAW_015 does not buff non-Recruit minions");
        }

        // REV_842 Promotion: Give a Silver Hand Recruit +3/+3 and Taunt (only Recruits are legal targets).
        {
            var g = NewGame(p1Hand: new[] { "REV_842" }, p1Board: new[] { SilverHandRecruit, "CS2_182" }, p2Board: new[] { SilverHandRecruit });
            var p = g.Player1;
            var recruit = p.BoardZone.GetAll().Single(m => m.Card.Id == SilverHandRecruit);
            var yeti = p.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            var enemyRecruit = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == SilverHandRecruit);
            var card = InHand(p, "REV_842");
            var targets = p.Options().OfType<PlayCardTask>().Where(t => t.Source == card).Select(t => t.ActionTarget).ToArray();
            Check(targets.Contains(recruit) && !targets.Contains(yeti) && !targets.Contains(enemyRecruit),
                "REV_842 only offers friendly Silver Hand Recruits as targets");
            Core2026Proof.PlayEntity(g, p, card, recruit);
            Check(recruit.AttackDamage == 4 && recruit.Health == 4 && recruit.HasTaunt, "REV_842 makes the Recruit a 4/4 with Taunt");
            Check(yeti.AttackDamage == 4 && yeti.Health == 5 && !yeti.HasTaunt, "REV_842 leaves other friendly minions unchanged");
            var g2 = NewGame(p1Hand: new[] { "REV_842" }, p1Board: new[] { "CS2_182" });
            var p2 = g2.Player1;
            Check(!p2.Options().OfType<PlayCardTask>().Any(t => t.Source == InHand(p2, "REV_842")),
                "REV_842 cannot be played without a friendly Silver Hand Recruit");
        }

        // REV_952 Sinful Sous Chef: Deathrattle: Add 2 Silver Hand Recruits to your hand.
        {
            var g = NewGame(p1Hand: new[] { "REV_952" });
            var p = g.Player1;
            PlayHand(g, p, "REV_952");
            Core2026Proof.Kill(g, Only(p, "REV_952"));
            Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == SilverHandRecruit),
                "REV_952 Deathrattle adds two Silver Hand Recruits to hand");
        }

        // MAW_016 Order in the Court: reorder deck highest -> lowest, then draw a card.
        {
            var g = NewGame(p1Hand: new[] { "MAW_016" });
            var p = g.Player1;
            // Bottom-to-top as listed; deliberately scrambled.
            SetDeck(p, "CS2_231", "CS2_032", "CS2_172", "CS2_182"); // costs 0,7,2,4
            PlayHand(g, p, "MAW_016");
            Check(p.HandZone.Any(c => c.Card.Id == "CS2_032"), "MAW_016 draws the highest-Cost card (Flamestrike, 7)");
            Check(p.DeckZone.TopCard.Card.Id == "CS2_182", "MAW_016 leaves 4-cost Yeti on top after the draw");
            Check(p.DeckZone[0].Card.Id == "CS2_231" && p.DeckZone[1].Card.Id == "CS2_172",
                "MAW_016 orders remaining deck from highest to lowest Cost");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_016" });
            var p = g.Player1;
            SetDeck(p);
            PlayHand(g, p, "MAW_016");
            Check(p.Hero.Damage == 1, "MAW_016 on an empty deck still attempts the draw and takes fatigue");
        }

        // REV_242 Flustered Librarian: +1 Attack for each Imp you control.
        {
            var g = NewGame(p1Hand: new[] { "REV_242" });
            var p = g.Player1;
            PlayHand(g, p, "REV_242");
            var librarian = Only(p, "REV_242");
            Check(librarian.AttackDamage == 1, "REV_242 starts at 1 Attack with no Imps");
            var imp1 = L.Minion(p, "EX1_319");
            var imp2 = L.Minion(p, "EX1_319");
            L.Minion(p.Opponent, "EX1_319");
            g.DeathProcessingAndAuraUpdate();
            Check(librarian.AttackDamage == 3, "REV_242 gains +1 Attack per friendly Imp (2 Imps -> 3 Attack)");
            Core2026Proof.Kill(g, imp1);
            Check(librarian.AttackDamage == 2, "REV_242 loses Attack when a friendly Imp dies");
            Core2026Proof.Kill(g, imp2);
            Check(librarian.AttackDamage == 1, "REV_242 returns to 1 Attack with no friendly Imps");
        }

        // REV_245 Impending Catastrophe: draw a card, repeat for each Imp you control.
        {
            var g = NewGame(p1Hand: new[] { "REV_245" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            PlayHand(g, p, "REV_245");
            Check(p.HandZone.Count == 1 && p.DeckZone.Count == 9, "REV_245 with no Imps draws one card");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_245" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            L.Minion(p, "EX1_319");
            L.Minion(p, "MAW_000");
            L.Minion(p, "CS2_182");
            L.Minion(p.Opponent, "EX1_319");
            g.DeathProcessingAndAuraUpdate();
            PlayHand(g, p, "REV_245");
            Check(p.HandZone.Count == 3 && p.DeckZone.Count == 7,
                "REV_245 draws 1 + two friendly Imps = three cards (enemy Imp and non-Imp excluded)");
        }
        Console.WriteLine("PASS REV_517 REV_334 MAW_015 REV_842 REV_952 MAW_016 REV_242 REV_245");
    }

    // ---------------------------------------------------------------- weapons, enrage, cost auras

    // ---------------------------------------------------------------- round 4: transform, secret/aura/weapon/simple cards

    private static void RoundFourCards()
    {
        // REV_924 Primordial Wave: enemy minions -1 Cost, friendly minions +1 Cost.
        {
            var g = NewGame(p1Hand: new[] { "REV_924" }, p1Board: new[] { "CS2_172", "CS2_231" }, p2Board: new[] { "CS2_172", "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_924");
            var friendlyCosts = p.BoardZone.GetAll().Select(m => m.Card.Cost).OrderBy(c => c).ToArray();
            var enemyCosts = p.Opponent.BoardZone.GetAll().Select(m => m.Card.Cost).OrderBy(c => c).ToArray();
            Check(friendlyCosts.SequenceEqual(new[] { 1, 3 }), "REV_924 transforms friendly 2-Cost and 0-Cost minions into 3-Cost and 1-Cost minions");
            Check(enemyCosts.SequenceEqual(new[] { 1, 3 }), "REV_924 transforms enemy 2-Cost and 4-Cost minions into 1-Cost and 3-Cost minions");
            Check(p.BoardZone.GetAll().All(m => m.Card.Id != "CS2_172" && m.Card.Id != "CS2_231")
                && p.Opponent.BoardZone.GetAll().All(m => m.Card.Id != "CS2_172" && m.Card.Id != "CS2_182"),
                "REV_924 replaces every minion with a different card");
        }

        // REV_362 Castle Kennels: +2 Attack to a friendly minion; a Beast also gains Rush usable this turn.
        {
            var g = NewGame(p1Hand: new[] { "REV_362" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var loc = L.Play(p, "REV_362");
            var enemy = Only(p.Opponent, "CS2_182");
            Check(!g.Process(new ActivateLocationTask(p, loc, enemy)), "REV_362 rejects an enemy minion target");
            var beast = Core2026Proof.Summon(p, "CS2_172");
            Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == beast.Id),
                "fresh Beast cannot attack before Castle Kennels");
            L.Use(loc, beast);
            Check(beast.AttackDamage == 5 && beast.IsRush, "REV_362 gives a friendly Beast +2 Attack and Rush");
            Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == beast.Id
                && t.Target?.Id == enemy.Id), "REV_362 Rush lets the fresh Beast attack an enemy minion this turn");
            Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == beast.Id
                && t.Target?.Id == p.Opponent.Hero.Id), "REV_362 Rush does not let the fresh Beast attack the enemy hero");
            Check(loc.Durability == 2 && loc.IsExhausted, "REV_362 consumed one durability");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var loc = L.Play(p, "REV_362");
            var yeti = L.Minion(p, "CS2_182");
            L.Use(loc, yeti);
            Check(yeti.AttackDamage == 6 && !yeti.IsRush, "REV_362 gives a non-Beast +2 Attack only");
        }

        // REV_333 Hedge Maze: trigger a friendly minion's Deathrattle without killing it.
        {
            var g = NewGame(p1Hand: new[] { "REV_333" }, p1Board: new[] { "REV_012", "CS2_182" });
            var p = g.Player1;
            var loc = L.Play(p, "REV_333");
            var bog = Only(p, "REV_012");
            var yeti = Only(p, "CS2_182");
            var enemyBog = L.Minion(p.Opponent, "REV_012");
            Check(!g.Process(new ActivateLocationTask(p, loc, yeti)), "REV_333 rejects a friendly minion without Deathrattle");
            Check(!g.Process(new ActivateLocationTask(p, loc, enemyBog)), "REV_333 rejects an enemy Deathrattle minion");
            L.Use(loc, bog);
            Check(bog.Zone == p.BoardZone && bog.Health == 6, "REV_333 triggering Deathrattle does not destroy the source");
            Check(Only(p, "REV_012t").AttackDamage == 2, "REV_333 triggers Bog Beast's Deathrattle (2/4 Muckmare summoned)");
            Check(loc.Durability == 1 && loc.IsExhausted, "REV_333 consumed one durability");
        }

        // MAW_101 Contract Conjurer: costs (3) less for each Secret you control.
        {
            var g = NewGame(p1Hand: new[] { "MAW_101", "EX1_289", "EX1_594" });
            var p = g.Player1;
            var conjurer = InHand(p, "MAW_101");
            Check(conjurer.Cost == 6, "MAW_101 starts at 6 Cost with no Secrets");
            PlayHand(g, p, "EX1_289");
            Check(p.SecretZone.Count == 1 && conjurer.Cost == 3, "MAW_101 costs 3 with one Secret");
            PlayHand(g, p, "EX1_594");
            Check(p.SecretZone.Count == 2 && conjurer.Cost == 0, "MAW_101 costs 0 with two Secrets");
            Core2026Proof.PlayEntity(g, p, conjurer);
            Check(p.UsedMana == 0 && Only(p, "MAW_101").AttackDamage == 6 && Only(p, "MAW_101").Health == 6,
                "MAW_101 is played for 0 mana as a 6/6");
        }

        // REV_841 Anonymous Informant: the next Secret costs (0); non-Secrets do not consume the aura.
        {
            var g = NewGame(p1Hand: new[] { "REV_841", "EX1_289", "EX1_594", "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_841");
            Check(InHand(p, "EX1_289").Cost == 0 && InHand(p, "EX1_594").Cost == 0 && InHand(p, "CS2_182").Cost == 4,
                "REV_841 makes Secrets in hand cost 0 and leaves the minion at 4");
            Core2026Proof.End(g); Core2026Proof.End(g);
            Check(InHand(p, "EX1_289").Cost == 0 && InHand(p, "EX1_594").Cost == 0 && InHand(p, "CS2_182").Cost == 4,
                "REV_841's next-Secret discount persists across turns until a Secret is played");
            PlayHand(g, p, "CS2_182");
            Check(InHand(p, "EX1_289").Cost == 0 && InHand(p, "EX1_594").Cost == 0,
                "playing a non-Secret does not consume REV_841's discount");
            PlayHand(g, p, "EX1_289");
            Check(p.UsedMana == 0 && p.SecretZone.Count == 1, "REV_841 lets the next Secret be played for 0 mana");
            Check(InHand(p, "EX1_594").Cost == 3, "after one Secret is played, the next Secret returns to its printed Cost");
        }

        // REV_513 Chatty Bartender: end of your turn, if you control a Secret, deal 2 to all enemies.
        {
            var g = NewGame(p1Hand: new[] { "REV_513", "EX1_289" }, p2Board: new[] { "CS2_182", "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "EX1_289");
            PlayHand(g, p, "REV_513");
            Check(p.Opponent.Hero.Damage == 0 && p.Opponent.BoardZone.GetAll().All(m => m.Damage == 0), "REV_513 deals nothing before end of turn");
            Core2026Proof.End(g);
            Check(p.Opponent.Hero.Damage == 2 && p.Opponent.BoardZone.GetAll().All(m => m.Damage == 2),
                "REV_513 deals 2 damage to the enemy hero and all enemy minions with a Secret");
            Core2026Proof.End(g);
            Check(p.Opponent.Hero.Damage == 2 && p.Opponent.BoardZone.GetAll().All(m => m.Damage == 2),
                "REV_513 does not trigger at the opponent's turn end");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_513" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_513");
            Core2026Proof.End(g);
            Check(p.Opponent.Hero.Damage == 0 && Only(p.Opponent, "CS2_182").Damage == 0,
                "REV_513 without a Secret deals no damage");
        }

        // REV_374 Shadowborn: Deathrattle reduces the highest-Cost Shadow spell in hand by (3).
        {
            var g = NewGame(p1Hand: new[] { "REV_374", "REV_372", "REV_245", "CS2_029" });
            var p = g.Player1;
            Check(InHand(p, "REV_372").Cost == 5 && InHand(p, "REV_245").Cost == 2 && InHand(p, "CS2_029").Cost == 4,
                "Shadowborn fixture costs 5 Shadow, 2 Shadow, 4 Fireball");
            PlayHand(g, p, "REV_374");
            Core2026Proof.Kill(g, Only(p, "REV_374"));
            Check(InHand(p, "REV_372").Cost == 2, "REV_374 reduces the highest-Cost Shadow spell (Shadow Waltz 5 -> 2)");
            Check(InHand(p, "REV_245").Cost == 2 && InHand(p, "CS2_029").Cost == 4,
                "REV_374 leaves lower-Cost Shadow spells and non-Shadow spells unchanged");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_374", "CS2_029" });
            var p = g.Player1;
            PlayHand(g, p, "REV_374");
            Core2026Proof.Kill(g, Only(p, "REV_374"));
            Check(InHand(p, "CS2_029").Cost == 4, "REV_374 with no Shadow spell in hand resolves harmlessly");
        }

        // REV_921 The Stonewright: for the rest of the game, your Totems have +2 Attack.
        {
            var g = NewGame(p1Hand: new[] { "REV_921" }, p1Board: new[] { "REV_839", "CS2_182" }, p2Board: new[] { "REV_839" });
            var p = g.Player1;
            var totem = Only(p, "REV_839");
            var yeti = Only(p, "CS2_182");
            var enemyTotem = Only(p.Opponent, "REV_839");
            Check(totem.AttackDamage == 0, "Stonewright fixture friendly Totem starts at 0 Attack");
            PlayHand(g, p, "REV_921");
            Check(totem.AttackDamage == 2 && yeti.AttackDamage == 4 && enemyTotem.AttackDamage == 0,
                "REV_921 gives existing friendly Totems +2 Attack only");
            var newTotem = Core2026Proof.Summon(p, "REV_839");
            Check(newTotem.AttackDamage == 2, "REV_921 buffs a Totem summoned later");
            Core2026Proof.Kill(g, Only(p, "REV_921"));
            Check(totem.AttackDamage == 2 && newTotem.AttackDamage == 2,
                "REV_921's playerbound Totem aura persists after The Stonewright leaves play");
        }

        // REV_319 Sesselie of the Fae Court: Deathrattle draws a minion and reduces its Cost by (8).
        {
            var g = NewGame(p1Hand: new[] { "REV_319" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029", "CS2_008");
            PlayHand(g, p, "REV_319");
            Core2026Proof.Kill(g, Only(p, "REV_319"));
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_182", "REV_319 draws the only minion in the deck");
            Check(InHand(p, "CS2_182").Cost == 0 && p.DeckZone.Count == 2, "REV_319 reduces the drawn minion's Cost by (8), floored at 0");
            Core2026Proof.PlayEntity(g, p, InHand(p, "CS2_182"));
            Check(p.UsedMana == 0 && p.BoardZone.Any(m => m.Card.Id == "CS2_182"), "REV_319's discounted minion can be played for 0 mana");
        }

        // REV_020 Dinner Performer: summons a random minion from deck whose Cost fits the remaining Mana.
        {
            var g = NewGame(p1Hand: new[] { "REV_020" });
            var p = g.Player1;
            SetDeck(p, "CS2_231", "CS2_172", "CS2_182"); // costs 0, 2, 4
            PlayAtMana(g, p, "REV_020", 4); // pays 3, leaving 1 mana
            Check(p.BoardZone.Count == 2, "REV_020 summons one affordable minion (Wisp)");
            Check(p.BoardZone.Any(m => m.Card.Id == "CS2_231"), "REV_020 with 1 mana left summons the 0-Cost Wisp");
            Check(p.DeckZone.Count == 2 && p.DeckZone.Any(c => c.Card.Id == "CS2_172") && p.DeckZone.Any(c => c.Card.Id == "CS2_182"),
                "REV_020 leaves the 2-Cost Raptor and 4-Cost Yeti in the deck");
        }
        for (int seed = 1; seed <= 4; seed++)
        {
            var g = NewGame(p1Hand: new[] { "REV_020" }, seed: seed);
            var p = g.Player1;
            SetDeck(p, "CS2_231", "CS2_172", "CS2_182"); // costs 0, 2, 4
            PlayAtMana(g, p, "REV_020", 5); // pays 3, leaving 2 mana: Wisp and Raptor are both affordable
            var summoned = p.BoardZone.GetAll().Single(m => m.Card.Id != "REV_020");
            Check(summoned.Card.Id is "CS2_231" or "CS2_172", "REV_020 with 2 mana left summons one of the affordable minions: " + summoned.Card.Id);
            Check(p.DeckZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Count == 2,
                "REV_020 never summons the unaffordable 4-Cost Yeti");
        }

        // REV_940 Necrolord Draka: equips a 1/3 Dagger with +1 Attack per other card played this turn, capped at +10.
        {
            var g = NewGame(p1Hand: new[] { "REV_940" });
            var p = g.Player1;
            PlayHand(g, p, "REV_940");
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "REV_940t" && p.Hero.Weapon.AttackDamage == 1
                && p.Hero.Weapon.Durability == 3, "REV_940 alone equips a 1/3 Maldraxxus Dagger");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_940" });
            var p = g.Player1;
            for (int i = 0; i < 2; i++) Core2026Proof.PlayEntity(g, p, PutInHand(p, "GAME_005"));
            PlayHand(g, p, "REV_940");
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "REV_940t" && p.Hero.Weapon.AttackDamage == 3
                && p.Hero.Weapon.Durability == 3, "REV_940 equips a 3/3 Dagger after two other cards played");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_940" });
            var p = g.Player1;
            for (int i = 0; i < 12; i++) Core2026Proof.PlayEntity(g, p, PutInHand(p, "GAME_005"));
            PlayHand(g, p, "REV_940");
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "REV_940t" && p.Hero.Weapon.AttackDamage == 11
                && p.Hero.Weapon.Durability == 3, "REV_940 caps the bonus at +10 Attack (1 + 10 = 11 Attack) after twelve other cards");
        }

        // REV_838 Gigantotem: costs (1) less for each Totem you've summoned this game.
        {
            var g = NewGame();
            var p = g.Player1;
            var gigantotem = PutInHand(p, "REV_838");
            Check(gigantotem.Cost == 10 && gigantotem is Minion gig && gig.AttackDamage == 8 && gig.Health == 8,
                "REV_838 starts as a 10-Cost 8/8");
            Core2026Proof.Summon(p, "REV_839");
            Core2026Proof.Summon(p, "REV_839");
            Core2026Proof.Summon(p, "REV_839");
            Check(p.NumTotemSummonedThisGame == 3 && gigantotem.Cost == 7, "REV_838 costs 7 after three friendly Totems were summoned");
            Core2026Proof.Summon(p, "CS2_182");
            Core2026Proof.Summon(p.Opponent, "REV_839");
            Check(gigantotem.Cost == 7, "REV_838 ignores non-Totems and enemy Totems");
        }

        // REV_509 Magnifying Glaive: after your hero attacks, draw until you have 3 cards.
        {
            var g = NewGame(p1Hand: new[] { "REV_509" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 6).ToArray());
            PlayHand(g, p, "REV_509");
            var weapon = p.Hero.Weapon;
            Check(weapon != null && weapon.Card.Id == "REV_509" && weapon.AttackDamage == 3 && weapon.Durability == 2,
                "REV_509 equips a 3/2 weapon");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with REV_509 accepted");
            Check(p.HandZone.Count == 3 && p.DeckZone.Count == 3, "REV_509 draws three cards from an empty hand");
            Check(weapon.Durability == 1, "REV_509 lost one durability");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_509", "CS2_182" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 6).ToArray());
            PlayHand(g, p, "REV_509");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with REV_509 accepted from one-card hand");
            Check(p.HandZone.Count == 3 && p.DeckZone.Count == 4, "REV_509 draws only the two cards needed to reach three");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_509", "CS2_182", "CS2_172", "CS2_029" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 6).ToArray());
            PlayHand(g, p, "REV_509");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with REV_509 accepted from a full hand");
            Check(p.HandZone.Count == 3 && p.DeckZone.Count == 6, "REV_509 draws nothing when already holding three cards");
        }

        // REV_510 Kryxis the Voracious: Battlecry discards your hand; Deathrattle draws 3.
        {
            var g = NewGame(p1Hand: new[] { "REV_510", "CS2_182", "CS2_029" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            PlayHand(g, p, "REV_510");
            var kryxis = Only(p, "REV_510");
            Check(kryxis.AttackDamage == 7 && kryxis.Health == 7, "REV_510 enters as a 7/7");
            Check(p.HandZone.Count == 0 && p.NumDiscardedThisGame == 2, "REV_510 Battlecry discards both other cards in hand");
            Core2026Proof.Kill(g, kryxis);
            Check(p.HandZone.Count == 3 && p.DeckZone.Count == 7, "REV_510 Deathrattle draws three cards");
        }

        // REV_318 Widowbloom Seedsman: draws a Nature spell and gains an empty Mana Crystal.
        {
            var g = NewGame(p1Hand: new[] { "REV_318" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "REV_245", "CS2_029", "REV_307", "REV_336"); // Yeti, Shadow spell, Fireball, two Nature spells
            PlayAtMana(g, p, "REV_318", 5); // pays 4, then gains an empty crystal
            Check(p.BaseMana == 6 && p.UsedMana == 5 && p.RemainingMana == 1,
                "REV_318 gains an empty Mana Crystal (5 -> 6 max, 5 spent, 1 remaining)");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id is "REV_307" or "REV_336",
                "REV_318 draws a Nature spell only: " + (p.HandZone.Count > 0 ? p.HandZone[0].Card.Id : "<none>"));
            Check(p.DeckZone.Count == 4, "REV_318 draws exactly one card");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_318" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "REV_245");
            PlayAtMana(g, p, "REV_318", 5);
            Check(p.BaseMana == 6 && p.HandZone.Count == 0 && p.DeckZone.Count == 2,
                "REV_318 still gains the empty Mana Crystal when no Nature spell is in the deck");
        }

        // REV_016 Crooked Cook: end of turn, draw a card if you dealt 3+ damage to the enemy hero this turn.
        {
            var g = NewGame(p1Hand: new[] { "REV_016" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 6).ToArray());
            PlayHand(g, p, "REV_016");
            Core2026Proof.Play(g, p, "CS2_008", p.Opponent.Hero);
            Core2026Proof.Play(g, p, "CS2_008", p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 2, "Crooked Cook fixture dealt 2 damage to the enemy hero");
            Core2026Proof.End(g);
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 6, "REV_016 does not draw after only 2 damage to the enemy hero");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_016", "REV_917" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 6).ToArray());
            PlayHand(g, p, "REV_016");
            PlayHand(g, p, "REV_917");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with REV_917 accepted");
            Core2026Proof.Play(g, p, "CS2_008", p.Opponent.Hero);
            Core2026Proof.Play(g, p, "CS2_008", p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 3, "Crooked Cook fixture dealt 3 damage to the enemy hero (hero attack + two spells)");
            Core2026Proof.End(g);
            Check(p.HandZone.Count == 1 && p.DeckZone.Count == 5, "REV_016 draws a card after 3 damage dealt to the enemy hero");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_016" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 6).ToArray());
            PlayHand(g, p, "REV_016");
            var yeti = Only(p.Opponent, "CS2_182");
            Core2026Proof.Play(g, p, "CS2_008", yeti);
            Core2026Proof.Play(g, p, "CS2_008", yeti);
            Core2026Proof.Play(g, p, "CS2_008", yeti);
            Core2026Proof.End(g);
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 6, "REV_016 ignores damage dealt to enemy minions");
        }
        Console.WriteLine("PASS REV_924 REV_362 REV_333 MAW_101 REV_841 REV_513 REV_374 REV_921 REV_319 REV_020 REV_940 REV_838 REV_509 REV_510 REV_318 REV_016");
    }

    // ---------------------------------------------------------------- round 4: Dormant (Incarceration + Wildseeds)

    private static string WildseedIdAt(int seed) => seed switch { 1 => "REV_360t", 2 => "REV_360t1", _ => "REV_360t2" };
    private static int WildseedTurns(string id) => id is "REV_360t" ? 1 : id is "REV_360t1" ? 2 : 3;

    private static void RoundFourDormant()
    {
        // MAW_026 Incarceration: target minion goes Dormant for 3 of its controller's turn starts.
        {
            var g = NewGame(p1Hand: new[] { "MAW_026" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var target = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "MAW_026", target);
            Check(target.IsDormant && target.Untouchable && DormantRules.TurnsRemaining(target) == 3,
                "MAW_026 puts the target minion Dormant for 3 turns");
            Core2026Proof.End(g);
            Check(target.IsDormant && DormantRules.TurnsRemaining(target) == 2, "MAW_026 ticks on the first opponent turn start (3 -> 2)");
            Core2026Proof.End(g);
            Check(target.IsDormant && DormantRules.TurnsRemaining(target) == 2, "MAW_026 does not tick on the caster's turn start");
            Core2026Proof.End(g);
            Check(target.IsDormant && DormantRules.TurnsRemaining(target) == 1, "MAW_026 ticks on the second opponent turn start (2 -> 1)");
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(!target.IsDormant && DormantRules.TurnsRemaining(target) == 0 && target.Zone == p.Opponent.BoardZone,
                "MAW_026 awakens after the third opponent turn start");
            Check(!target.Untouchable && target.Health == 5, "MAW_026 target returns as a normal 4/5 minion");
        }

        // Wildseed tokens: each is Dormant with its printed timer and awakens on its controller's turn starts.
        foreach (string id in new[] { "REV_360t", "REV_360t1", "REV_360t2" })
        {
            var g = NewGame();
            var p = g.Player1;
            var seed = (Minion)Core2026Proof.Summon(p, id);
            int turns = WildseedTurns(id);
            Check(seed.IsDormant && DormantRules.TurnsRemaining(seed) == turns, $"{id} enters Dormant for {turns} turns");
            for (int i = 0; i < turns; i++)
            {
                Core2026Proof.End(g);
                Core2026Proof.End(g);
                if (i < turns - 1)
                    Check(seed.IsDormant && DormantRules.TurnsRemaining(seed) == turns - 1 - i, $"{id} remains Dormant after {i + 1} owner turn start(s)");
            }
            Check(!seed.IsDormant && DormantRules.TurnsRemaining(seed) == 0, $"{id} awakens on its {turns}th owner turn start");
            if (id == "REV_360t2")
            {
                Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "REV_360t4" && p.Hero.Weapon.AttackDamage == 4
                    && p.Hero.Weapon.Durability == 2, "Stag Spirit Wildseed awakens and equips the 4/2 Stagpoint Wildbow");
            }
        }

        // REV_360 Spirit Poacher: Battlecry summons a random Dormant Wildseed.
        for (int seed = 1; seed <= 6; seed++)
        {
            var g = NewGame(p1Hand: new[] { "REV_360" }, seed: seed);
            var p = g.Player1;
            PlayHand(g, p, "REV_360");
            var token = p.BoardZone.Slots.OfType<Minion>().Single(m => m.Card.Id != "REV_360");
            Check(token.Card.Id is "REV_360t" or "REV_360t1" or "REV_360t2", "REV_360 summons a Wildseed token: " + token.Card.Id);
            Check(token.IsDormant && DormantRules.TurnsRemaining(token) == WildseedTurns(token.Card.Id),
                "REV_360's Wildseed starts Dormant with its printed timer");
            int turns = WildseedTurns(token.Card.Id);
            for (int i = 0; i < turns; i++) { Core2026Proof.End(g); Core2026Proof.End(g); }
            Check(!token.IsDormant && DormantRules.TurnsRemaining(token) == 0, "REV_360's Wildseed awakens after its printed number of turns");
        }

        // REV_363 Ara'lon: Battlecry summons one of each Dormant Wildseed.
        {
            var g = NewGame(p1Hand: new[] { "REV_363" });
            var p = g.Player1;
            PlayHand(g, p, "REV_363");
            Check(p.BoardZone.Slots.OfType<Minion>().Count() == 4, "REV_363 enters with three Wildseeds");
            foreach (string id in new[] { "REV_360t", "REV_360t1", "REV_360t2" })
            {
                var token = p.BoardZone.Slots.OfType<Minion>().Single(m => m.Card.Id == id);
                Check(token.IsDormant && DormantRules.TurnsRemaining(token) == WildseedTurns(id), "REV_363 summons a Dormant " + id);
            }
        }

        // REV_364 Stag Charge: deals $3 damage (spell-damage scaled) then summons a random Dormant Wildseed.
        {
            var g = NewGame(p1Hand: new[] { "REV_364" }, p1Board: new[] { "CS2_142" });
            var p = g.Player1;
            PlayHand(g, p, "REV_364", p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 4, "REV_364 deals $3 + Spell Damage 1 = 4 damage to the enemy hero");
            var token = p.BoardZone.Slots.OfType<Minion>().Single(m => m.Card.Id != "CS2_142");
            Check(token.Card.Id is "REV_360t" or "REV_360t1" or "REV_360t2", "REV_364 summons a Wildseed token: " + token.Card.Id);
            Check(token.IsDormant && DormantRules.TurnsRemaining(token) == WildseedTurns(token.Card.Id),
                "REV_364's Wildseed starts Dormant with its printed timer");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_364" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_364", yeti);
            Check(yeti.Damage == 3, "REV_364 deals 3 damage to a minion target");
            Check(p.BoardZone.Slots.OfType<Minion>().Count(m => m.Card.Id is "REV_360t" or "REV_360t1" or "REV_360t2") == 1,
                "REV_364 summons its Wildseed when targeting a minion");
        }

        // REV_361 Wild Spirits: summons two different Dormant Wildseeds and accelerates all your Wildseeds by one turn.
        for (int seed = 1; seed <= 5; seed++)
        {
            var g = NewGame(p1Hand: new[] { "REV_361" }, seed: seed);
            var p = g.Player1;
            var existing = (Minion)Core2026Proof.Summon(p, "REV_360t1"); // Bear Spirit: 2 turns
            Check(existing.IsDormant && DormantRules.TurnsRemaining(existing) == 2, "Wild Spirits fixture has an existing 2-turn Bear Spirit Wildseed");
            PlayHand(g, p, "REV_361");
            var seeds = p.BoardZone.Slots.OfType<Minion>().Where(m => m.Card.Id is "REV_360t" or "REV_360t1" or "REV_360t2").ToArray();
            Check(seeds.Length == 3, "REV_361 summons two additional Wildseeds");
            Check(existing.IsDormant && DormantRules.TurnsRemaining(existing) == 1,
                "REV_361 accelerates the existing Bear Spirit Wildseed (2 -> 1 turn)");
            var added = seeds.Where(m => m.Id != existing.Id).ToArray();
            Check(added.Length == 2 && added[0].Card.Id != added[1].Card.Id, "REV_361 summons two different Wildseeds");
            foreach (var token in added)
            {
                int before = WildseedTurns(token.Card.Id);
                if (before == 1)
                    Check(!token.IsDormant, "REV_361's 1-turn Wildseed awakens immediately after acceleration");
                else
                    Check(token.IsDormant && DormantRules.TurnsRemaining(token) == before - 1,
                        $"REV_361 accelerates its {before}-turn Wildseed to {before - 1} turns");
            }
        }
        Console.WriteLine("PASS MAW_026 REV_360 REV_361 REV_363 REV_364 (Dormant Wildseeds)");
    }

    // ---------------------------------------------------------------- weapons, enrage, cost auras

    // ---------------------------------------------------------------- Infuse (shared HandProgressRules)

    // Adds the base Infuse card to hand and kills friendly Wisps one at a time. Checks the exported counter drops
    // after every death, the card stays the base printing until the last point, and the last death swaps it to the
    // official infused token.
    private static IPlayable InfuseInHand(Game g, Controller c, string baseId, string tokenId, int initial)
    {
        var card = PutInHand(c, baseId);
        var held = (IPlayable)g.IdEntityDic[card.Id];
        Check(held.Zone == c.HandZone && held.Card.Id == baseId && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == initial,
            $"{baseId} enters hand at its printed Infuse counter {initial}");
        for (int i = 0; i < initial - 1; i++)
        {
            Core2026Proof.Kill(g, L.Minion(c, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[card.Id];
            Check(held.Zone == c.HandZone && held.Card.Id == baseId && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == initial - 1 - i,
                $"{baseId} Infuse counter is {initial - 1 - i} after {i + 1} friendly death(s)");
        }
        Core2026Proof.Kill(g, L.Minion(c, "CS2_231"));
        held = (IPlayable)g.IdEntityDic[card.Id];
        Check(held.Zone == c.HandZone && held.Card.Id == tokenId && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0,
            $"{baseId} transforms into {tokenId} when the Infuse counter reaches 0");
        return held;
    }

    private static void InfuseCards()
    {
        // Shared Infuse rules: only friendly minion deaths in hand advance the counter.
        {
            var g = NewGame();
            var p = g.Player1;
            var before = L.Minion(p, "CS2_231");
            Core2026Proof.Kill(g, before);
            var held = PutInHand(p, "REV_019");
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "REV_019 enters hand at counter 4; earlier deaths do not count");
            Core2026Proof.Kill(g, L.Minion(p.Opponent, "CS2_231"));
            Check(((IPlayable)g.IdEntityDic[held.Id])[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "enemy minion deaths do not Infuse");
            Core2026Proof.Play(g, p, "GAME_005");
            Check(((IPlayable)g.IdEntityDic[held.Id])[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "spell casts do not Infuse");
        }

        // REV_013 Stoneborn Accuser: base 5/5; infused Battlecry deals 5 damage.
        {
            var g = NewGame(p1Hand: new[] { "REV_013" });
            var p = g.Player1;
            PlayHand(g, p, "REV_013");
            var baseBody = Only(p, "REV_013");
            Check(baseBody.AttackDamage == 5 && baseBody.Health == 5 && p.Opponent.Hero.Damage == 0,
                "REV_013 base is a vanilla 5/5 without the infused Battlecry");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_013", "REV_013t", 5);
            Core2026Proof.PlayEntity(g, p, infused, p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 5, "REV_013t Battlecry deals 5 damage to the chosen hero");
            Check(Only(p, "REV_013t").AttackDamage == 5, "REV_013t is a 5/5");
        }

        // REV_019 Famished Fool: base draws 1; infused draws 3.
        {
            var g = NewGame(p1Hand: new[] { "REV_019" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            PlayHand(g, p, "REV_019");
            Check(p.HandZone.Count == 1 && p.DeckZone.Count == 9, "REV_019 base Battlecry draws one card");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            var infused = InfuseInHand(g, p, "REV_019", "REV_019t", 4);
            Core2026Proof.PlayEntity(g, p, infused);
            Check(p.HandZone.Count == 3 && p.DeckZone.Count == 7, "REV_019t Battlecry draws three cards");
        }

        // REV_244 Mischievous Imp: base summons one copy; infused summons two.
        {
            var g = NewGame(p1Hand: new[] { "REV_244" });
            var p = g.Player1;
            PlayHand(g, p, "REV_244");
            Check(p.BoardZone.Count == 2 && p.BoardZone.GetAll().All(m => m.Card.Id == "REV_244" && m.AttackDamage == 3 && m.Health == 3),
                "REV_244 base Battlecry summons one 3/3 copy of itself");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_244", "REV_244t", 3);
            Core2026Proof.PlayEntity(g, p, infused);
            Check(p.BoardZone.Count == 3 && p.BoardZone.GetAll().All(m => m.Card.Id == "REV_244t" && m.AttackDamage == 3 && m.Health == 3),
                "REV_244t Battlecry summons two 3/3 copies of itself");
        }

        // REV_252 Clean the Scene: base kills <=3 Attack; infused kills <=6 Attack.
        {
            var g = NewGame(p1Hand: new[] { "REV_252" }, p1Board: new[] { "CS2_182", "CS2_231" }, p2Board: new[] { "CS2_172", "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_252");
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "CS2_182", "REV_252 base keeps the 4-Attack Yeti and kills the 1-Attack Wisp");
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone[0].Card.Id == "CS2_182", "REV_252 base keeps the enemy 4-Attack Yeti and kills the 3-Attack Raptor");
        }
        {
            var g = NewGame(p1Board: new[] { "CS2_182", "CS2_231" }, p2Board: new[] { "CS2_172", "CS2_182" });
            var p = g.Player1;
            var big = L.Minion(p.Opponent, "CS2_182");
            big.AttackDamage = 7;
            g.DeathProcessingAndAuraUpdate();
            var infused = InfuseInHand(g, p, "REV_252", "REV_252t", 3);
            Core2026Proof.PlayEntity(g, p, infused);
            Check(p.BoardZone.Count == 0, "REV_252t destroys both friendly minions (4 and 1 Attack)");
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone[0].Id == big.Id && big.AttackDamage == 7,
                "REV_252t destroys enemy minions with 6 or less Attack and leaves the 7-Attack minion");
        }

        // REV_336 Plot of Sin: base two 2/2 Treants; infused two 5/5 Ancients.
        {
            var g = NewGame(p1Hand: new[] { "REV_336" });
            var p = g.Player1;
            PlayHand(g, p, "REV_336");
            Check(p.BoardZone.Count == 2 && p.BoardZone.GetAll().All(m => m.Card.Id == "REV_336t2" && m.AttackDamage == 2 && m.Health == 2),
                "REV_336 base summons two 2/2 Treants");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_336", "REV_336t4", 5);
            Core2026Proof.PlayEntity(g, p, infused);
            Check(p.BoardZone.Count == 2 && p.BoardZone.GetAll().All(m => m.Card.Id == "REV_336t3" && m.AttackDamage == 5 && m.Health == 5),
                "REV_336t4 summons two 5/5 Ancients");
        }

        // REV_350 Frenzied Fangs: base two 2/1 Bats; infused two 3/3 Bats.
        {
            var g = NewGame(p1Hand: new[] { "REV_350" });
            var p = g.Player1;
            PlayHand(g, p, "REV_350");
            Check(p.BoardZone.Count == 2 && p.BoardZone.GetAll().All(m => m.Card.Id == "REV_350t" && m.AttackDamage == 2 && m.Health == 1),
                "REV_350 base summons two 2/1 Bats");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_350", "REV_350t2", 3);
            Core2026Proof.PlayEntity(g, p, infused);
            Check(p.BoardZone.Count == 2 && p.BoardZone.GetAll().All(m => m.Card.Id == "REV_350t" && m.AttackDamage == 3 && m.Health == 3),
                "REV_350t2 summons two 2/1 Bats and gives them +1/+2 (3/3)");
        }

        // REV_352 Stonebound Gargon: base Rush; infused also damages the target's neighbours.
        {
            var g = NewGame(p1Hand: new[] { "REV_352" });
            var p = g.Player1;
            PlayHand(g, p, "REV_352");
            var gargon = Only(p, "REV_352");
            Check(gargon.AttackDamage == 3 && gargon.Health == 5 && gargon.IsRush && gargon[CombatRules.Cleave] == 0,
                "REV_352 base is a 3/5 Rush minion without cleave");
        }
        {
            var g = NewGame(p2Board: new[] { "CS2_182", "CS2_172", "CS2_182" });
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_352", "REV_352t", 3);
            Core2026Proof.PlayEntity(g, p, infused);
            var gargon = Only(p, "REV_352t");
            Check(gargon.AttackDamage == 3 && gargon.Health == 5 && gargon.IsRush && gargon[CombatRules.Cleave] == 1,
                "REV_352t keeps Rush and gains the shared cleave flag");
            var middle = Only(p.Opponent, "CS2_172");
            Core2026Proof.Attack(g, gargon, middle);
            Check(p.Opponent.BoardZone.Count == 2, "REV_352t kills the 3/2 middle target");
            Check(p.Opponent.BoardZone.GetAll().All(m => m.Card.Id == "CS2_182" && m.Damage == 3),
                "REV_352t also deals 3 damage to both neighbours of the target");
        }

        // REV_601 Frozen Touch: base deals 3; infused deals 3 and adds a fresh Frozen Touch to hand.
        {
            var g = NewGame(p1Hand: new[] { "REV_601" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_601", yeti);
            Check(yeti.Damage == 3, "REV_601 base deals 3 damage");
            Check(p.HandZone.Count == 0, "REV_601 base does not add Frozen Touch");
        }
        {
            var g = NewGame(p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_601", "REV_601t", 3);
            var yeti = Only(p.Opponent, "CS2_182");
            Core2026Proof.PlayEntity(g, p, infused, yeti);
            Check(yeti.Damage == 3, "REV_601t deals 3 damage");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "REV_601" && p.HandZone[0][GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
                "REV_601t adds a fresh base Frozen Touch (counter reset to 3) to hand");
        }

        // REV_920 Convincing Disguise: base transforms one friendly minion +2 Cost; infused transforms all friendly minions.
        {
            var g = NewGame(p1Hand: new[] { "REV_920" }, p1Board: new[] { "CS2_172", "CS2_172" });
            var p = g.Player1;
            var target = p.BoardZone[0];
            PlayHand(g, p, "REV_920", target);
            var board = p.BoardZone.GetAll();
            Check(board.Length == 2 && board.Count(m => m.Card.Cost == 2 && m.Card.Id == "CS2_172") == 1,
                "REV_920 base leaves one Raptor untransformed");
            var changed = board.Single(m => m.Card.Id != "CS2_172");
            Check(changed.Card.Cost == 4, "REV_920 base transforms the chosen 2-Cost minion into a 4-Cost minion: " + changed.Card.Id);
        }
        {
            var g = NewGame(p1Board: new[] { "CS2_172", "CS2_172" });
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_920", "REV_920t", 4);
            Core2026Proof.PlayEntity(g, p, infused);
            var board = p.BoardZone.GetAll();
            Check(board.Length == 2 && board.All(m => m.Card.Id != "CS2_172" && m.Card.Cost == 4),
                "REV_920t transforms both friendly 2-Cost minions into 4-Cost minions");
        }

        // REV_933 Imbued Axe: base gives damaged friendly minions +1/+2 after the hero attacks; infused gives +2/+2.
        {
            var g = NewGame(p1Hand: new[] { "REV_933" }, p1Board: new[] { "CS2_182", "CS2_172" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var damagedFriend = Only(p, "CS2_182");
            damagedFriend.TakeDamage(damagedFriend, 2);
            var enemyDamaged = Only(p.Opponent, "CS2_182");
            enemyDamaged.TakeDamage(enemyDamaged, 2);
            g.DeathProcessingAndAuraUpdate();
            PlayHand(g, p, "REV_933");
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "REV_933" && p.Hero.Weapon.AttackDamage == 2 && p.Hero.Weapon.Durability == 3,
                "REV_933 equips a 2/3 weapon");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with REV_933 accepted");
            Check(damagedFriend.AttackDamage == 5 && damagedFriend.BaseHealth == 7 && damagedFriend.Health == 5,
                "REV_933 gives the damaged friendly Yeti +1/+2 (4/5 damaged 2 -> 5/7 with 5 Health)");
            Check(p.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_172").AttackDamage == 3,
                "REV_933 does not buff undamaged friendly minions");
            Check(enemyDamaged.AttackDamage == 4, "REV_933 does not buff enemy damaged minions");
        }
        {
            var g = NewGame(p1Board: new[] { "CS2_182", "CS2_172" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var damagedFriend = Only(p, "CS2_182");
            damagedFriend.TakeDamage(damagedFriend, 2);
            var enemyDamaged = Only(p.Opponent, "CS2_182");
            enemyDamaged.TakeDamage(enemyDamaged, 2);
            g.DeathProcessingAndAuraUpdate();
            var infused = InfuseInHand(g, p, "REV_933", "REV_933t", 2);
            Core2026Proof.PlayEntity(g, p, infused);
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "REV_933t" && p.Hero.Weapon.AttackDamage == 2 && p.Hero.Weapon.Durability == 3,
                "REV_933t is equipped as the 2/3 infused weapon");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with REV_933t accepted");
            Check(damagedFriend.AttackDamage == 6 && damagedFriend.BaseHealth == 7 && damagedFriend.Health == 5,
                "REV_933t gives the damaged friendly Yeti +2/+2 (4/5 damaged 2 -> 6/7 with 5 Health)");
            Check(p.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_172").AttackDamage == 3,
                "REV_933t does not buff undamaged friendly minions");
            Check(enemyDamaged.AttackDamage == 4, "REV_933t does not buff enemy damaged minions");
        }

        // REV_935 Party Favor Totem: base end of turn summons one basic Totem; infused summons two.
        {
            var g = NewGame(p1Hand: new[] { "REV_935" });
            var p = g.Player1;
            PlayHand(g, p, "REV_935");
            Check(p.BoardZone.Count == 1, "REV_935 base starts alone on board");
            Core2026Proof.End(g);
            Check(p.BoardZone.Count == 2 && p.BoardZone.GetAll().Count(m => Cards.BasicTotems.Any(t => t.Id == m.Card.Id)) == 1,
                "REV_935 summons one random basic Totem at end of turn");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_935", "REV_935t", 2);
            Core2026Proof.PlayEntity(g, p, infused);
            Core2026Proof.End(g);
            Check(p.BoardZone.Count == 3 && p.BoardZone.GetAll().Count(m => Cards.BasicTotems.Any(t => t.Id == m.Card.Id)) == 2,
                "REV_935t summons two random basic Totems at end of turn");
        }

        // REV_956 Priest of the Deceased: base 2/3 Taunt; infused 4/5 Taunt.
        {
            var g = NewGame(p1Hand: new[] { "REV_956" });
            var p = g.Player1;
            PlayHand(g, p, "REV_956");
            var baseBody = Only(p, "REV_956");
            Check(baseBody.AttackDamage == 2 && baseBody.Health == 3 && baseBody.HasTaunt, "REV_956 base is a 2/3 Taunt");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_956", "REV_956t", 3);
            Core2026Proof.PlayEntity(g, p, infused);
            var body = Only(p, "REV_956t");
            Check(body.AttackDamage == 4 && body.Health == 5 && body.HasTaunt, "REV_956t is a 4/5 Taunt");
        }

        // REV_957 Murlocula: base costs 4; infused costs 0; both keep Lifesteal.
        {
            var g = NewGame(p1Hand: new[] { "REV_957" });
            var p = g.Player1;
            var baseCard = InHand(p, "REV_957");
            Check(baseCard.Cost == 4 && baseCard.Card[GameTag.LIFESTEAL] == 1 && baseCard.Card.IsRace(Race.MURLOC),
                "REV_957 base is a 4-Cost 3/4 Lifesteal Murloc");
            Core2026Proof.PlayEntity(g, p, baseCard);
            Check(p.UsedMana == 4 && Only(p, "REV_957").AttackDamage == 3 && Only(p, "REV_957").Health == 4,
                "REV_957 plays for 4 mana as a 3/4");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_957", "REV_957t", 4);
            Check(infused.Cost == 0, "REV_957t costs (0) after Infuse");
            Core2026Proof.PlayEntity(g, p, infused);
            var body = Only(p, "REV_957t");
            Check(p.UsedMana == 0 && body.AttackDamage == 3 && body.Health == 4 && body.Card[GameTag.LIFESTEAL] == 1,
                "REV_957t plays for 0 mana as a 3/4 with Lifesteal");
        }

        // REV_958 Buffet Biggun: base summons two 1/1 Recruits; infused gives them +2 Attack and Divine Shield.
        {
            var g = NewGame(p1Hand: new[] { "REV_958" });
            var p = g.Player1;
            PlayHand(g, p, "REV_958");
            var recruits = p.BoardZone.GetAll().Where(m => m.Card.Id == SilverHandRecruit).ToArray();
            Check(recruits.Length == 2 && recruits.All(m => m.AttackDamage == 1 && m.Health == 1 && !m.HasDivineShield),
                "REV_958 base summons two plain 1/1 Silver Hand Recruits");
        }
        {
            var g = NewGame();
            var p = g.Player1;
            var infused = InfuseInHand(g, p, "REV_958", "REV_958t", 3);
            Core2026Proof.PlayEntity(g, p, infused);
            var recruits = p.BoardZone.GetAll().Where(m => m.Card.Id == SilverHandRecruit).ToArray();
            Check(recruits.Length == 2 && recruits.All(m => m.AttackDamage == 3 && m.Health == 1 && m.HasDivineShield),
                "REV_958t summons two Silver Hand Recruits with +2 Attack and Divine Shield (3/1 with Divine Shield)");
            Check(p.BoardZone.GetAll().Any(m => m.Card.Id == "REV_958t" && m.AttackDamage == 2 && m.Health == 4),
                "REV_958t itself enters as a 2/4");
        }
        Console.WriteLine("PASS REV_013 REV_019 REV_244 REV_252 REV_336 REV_350 REV_352 REV_601 REV_920 REV_933 REV_935 REV_956 REV_957 REV_958 (Infuse)");
    }

    // ---------------------------------------------------------------- weapons, enrage, cost auras

    // ---------------------------------------------------------------- round 6: first increment

    private static void RoundSixCards()
    {
        // REV_248 Boon of the Ascended: +2 Health, then summon a Taunt Kyrian with the target's stats.
        {
            var g = NewGame(p1Hand: new[] { "REV_248" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var target = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_248", target);
            Check(target.AttackDamage == 4 && target.BaseHealth == 7 && target.Health == 7,
                "REV_248 gives the chosen minion +2 Health");
            var kyrian = Only(p, "REV_248t");
            Check(kyrian.AttackDamage == 4 && kyrian.Health == 7 && kyrian.HasTaunt,
                "REV_248 summons a 4/7 Taunt Ascended Kyrian with the target's stats");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_248" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var target = Only(p, "CS2_182");
            target.TakeDamage(target, 2);
            g.DeathProcessingAndAuraUpdate();
            PlayHand(g, p, "REV_248", target);
            Check(target.BaseHealth == 7 && target.Health == 5, "REV_248 heals none of the damage, only adds +2 max Health");
            var kyrian = Only(p, "REV_248t");
            Check(kyrian.AttackDamage == 4 && kyrian.Health == 5, "REV_248's Kyrian copies the target's current 4/5 stats");
        }

        // MAW_017 Class Action Lawyer: only with a Neutral-free deck does the battlecry target a minion and set it to 1/1.
        {
            var g = NewGame(p1Hand: new[] { "MAW_017" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            SetDeck(p, "CS2_029", "CS2_008");
            var yeti = Only(p.Opponent, "CS2_182");
            var card = InHand(p, "MAW_017");
            var tasks = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id).ToArray();
            Check(tasks.Length > 0 && tasks.All(t => t.ActionTarget == yeti),
                "MAW_017 with a Neutral-free deck offers only the minion target");
            Core2026Proof.PlayEntity(g, p, card, yeti);
            Check(yeti.AttackDamage == 1 && yeti.Health == 1 && yeti.BaseHealth == 1,
                "MAW_017 sets the target minion's stats to 1/1");
            Check(Only(p, "MAW_017").AttackDamage == 2 && Only(p, "MAW_017").Health == 3, "MAW_017 body stays 2/3");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_017" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029"); // Yeti is Neutral
            var yeti = Only(p, "CS2_182");
            var card = InHand(p, "MAW_017");
            var tasks = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id).ToArray();
            Check(tasks.Length > 0 && tasks.All(t => t.ActionTarget == null),
                "MAW_017 with a Neutral card in deck is a targetless battlecry");
            Core2026Proof.PlayEntity(g, p, card);
            Check(yeti.AttackDamage == 4 && yeti.Health == 5, "MAW_017 does nothing when the deck contains a Neutral card");
        }

        // MAW_025 Attorney-at-Maw: Choose One - Guilty! silences a minion; Innocent! gives Immune this turn.
        {
            var g = NewGame(p1Hand: new[] { "MAW_025" }, p2Board: new[] { "REV_012" });
            var p = g.Player1;
            var bog = Only(p.Opponent, "REV_012");
            var card = InHand(p, "MAW_025");
            Check(bog.HasTaunt, "Attorney fixture Bog Beast has Taunt");
            var option = p.Options().OfType<PlayCardTask>().FirstOrDefault(t => t.Source?.Id == card.Id
                && t.ChooseOne == 1 && t.Target?.Id == bog.Id);
            Check(option != null && g.Process(option), "MAW_025 Guilty! branch plays against the chosen minion");
            Check(!bog.HasTaunt, "MAW_025 Guilty! silences the target minion");
            Check(Only(p, "MAW_025").AttackDamage == 1 && Only(p, "MAW_025").Health == 3, "Attorney-at-Maw enters as a 1/3");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_025" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p, "CS2_182");
            var card = InHand(p, "MAW_025");
            var option = p.Options().OfType<PlayCardTask>().FirstOrDefault(t => t.Source?.Id == card.Id
                && t.ChooseOne == 2 && t.Target?.Id == yeti.Id);
            Check(option != null && g.Process(option), "MAW_025 Innocent! branch plays against the chosen minion");
            Check(yeti.IsImmune, "MAW_025 Innocent! gives the target Immune this turn");
            Core2026Proof.End(g);
            Check(!yeti.IsImmune, "MAW_025 Innocent!'s Immune expires at end of turn");
        }

        // MAW_000 Imp-oster: transforms into a copy of a chosen friendly Imp; targetless when no friendly Imp exists.
        {
            var g = NewGame(p1Hand: new[] { "MAW_000" }, p1Board: new[] { "EX1_319", "CS2_182" });
            var p = g.Player1;
            var flameImp = Only(p, "EX1_319");
            var yeti = Only(p, "CS2_182");
            var card = InHand(p, "MAW_000");
            var tasks = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id).ToArray();
            Check(tasks.Length > 0 && tasks.All(t => t.ActionTarget == flameImp),
                "MAW_000 only offers the friendly Imp (legacy EX1_319 via Imp identity), not the Yeti");
            Core2026Proof.PlayEntity(g, p, card, flameImp);
            Check(p.BoardZone.GetAll().Count(m => m.Card.Id == "EX1_319" && m.AttackDamage == 3 && m.Health == 2) == 2
                && !p.BoardZone.Any(m => m.Card.Id == "MAW_000"),
                "MAW_000 transforms into a copy of the chosen Flame Imp (two 3/2s)");
            Check(yeti.Card.Id == "CS2_182" && yeti.Health == 5, "MAW_000 leaves the non-Imp untouched");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_000" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var card = InHand(p, "MAW_000");
            var tasks = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id).ToArray();
            Check(tasks.Length > 0 && tasks.All(t => t.ActionTarget == null), "MAW_000 is targetless with no friendly Imp on board");
            Core2026Proof.PlayEntity(g, p, card);
            Check(Only(p, "MAW_000").AttackDamage == 1 && Only(p, "MAW_000").Health == 1, "MAW_000 stays a 1/1 without a friendly Imp");
        }

        // REV_314 Topior the Shrubbagazzor: playerbound Nature-spell trigger summons a 3/3 Rush Whelp after each Nature spell.
        {
            var g = NewGame(p1Hand: new[] { "REV_314", "CS2_029", "REV_307", "REV_307" });
            var p = g.Player1;
            PlayHand(g, p, "REV_314");
            var topior = Only(p, "REV_314");
            Check(topior.AttackDamage == 5 && topior.Health == 5 && topior.IsRace(Race.DRAGON), "REV_314 enters as a 5/5 Dragon");
            PlayHand(g, p, "CS2_029", p.Opponent.Hero);
            Check(p.BoardZone.Count == 1, "REV_314 does not summon a Whelp for a non-Nature spell (Fireball)");
            PlayHand(g, p, "REV_307", p.Opponent.Hero);
            var whelp = Only(p, "REV_314t");
            Check(whelp.AttackDamage == 3 && whelp.Health == 3 && whelp.IsRush && whelp.IsRace(Race.DRAGON),
                "REV_314 summons a 3/3 Rush Whelp after a Nature spell");
            PlayHand(g, p, "REV_307", p.Opponent.Hero);
            Check(p.BoardZone.Count(m => m.Card.Id == "REV_314t") == 2, "REV_314 triggers for each Nature spell cast");
            Core2026Proof.Kill(g, topior);
            var nature = PutInHand(p, "REV_307");
            Core2026Proof.PlayEntity(g, p, nature, p.Opponent.Hero);
            Check(p.BoardZone.Count(m => m.Card.Id == "REV_314t") == 3,
                "REV_314's Nature-spell trigger persists after Topior leaves play");
        }

        // REV_332 Anima Extractor: friendly minion damage gives a random minion in hand +1/+1.
        {
            var g = NewGame(p1Hand: new[] { "REV_332", "CS2_182", "CS2_172", "CS2_029" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_332");
            var anima = Only(p, "REV_332");
            var yeti = (Minion)InHand(p, "CS2_182");
            var raptor = (Minion)InHand(p, "CS2_172");
            var fireball = InHand(p, "CS2_029");
            int AttackGain() => (yeti.AttackDamage - 4) + (raptor.AttackDamage - 3);
            int HealthGain() => (yeti.Health - 5) + (raptor.Health - 2);
            Core2026Proof.Play(g, p, "CS2_008", anima);
            Check(anima.Damage == 1 && AttackGain() == 1 && HealthGain() == 1,
                "REV_332 buffs one random hand minion +1/+1 when a friendly minion takes damage");
            Check((yeti.AttackDamage - 4 == yeti.Health - 5) && (raptor.AttackDamage - 3 == raptor.Health - 2)
                && (fireball.Card.Id == "CS2_029"),
                "REV_332's buff is paired +1/+1 on exactly one hand minion, not the spell");
            Core2026Proof.Play(g, p, "CS2_008", Only(p.Opponent, "CS2_182"));
            Check(AttackGain() == 1 && HealthGain() == 1, "REV_332 does not trigger when an enemy minion takes damage");
            Core2026Proof.Play(g, p, "CS2_008", anima);
            Check(anima.Damage == 2 && AttackGain() == 2 && HealthGain() == 2,
                "REV_332 triggers again on a second friendly damage event");
        }

        // MAW_010 Motion Denied: Secret triggers after the opponent's third card in a turn and deals $6 (Spell Damage scaled).
        {
            var g = NewGame(p1Hand: new[] { "MAW_010" }, p1Board: new[] { "CS2_142" });
            var p = g.Player1;
            PlayHand(g, p, "MAW_010");
            var secret = p.SecretZone.Single();
            Core2026Proof.End(g);
            for (int i = 0; i < 2; i++) Core2026Proof.PlayEntity(g, p.Opponent, PutInHand(p.Opponent, "CS2_231"));
            Check(secret.Zone == p.SecretZone && p.Opponent.Hero.Damage == 0,
                "MAW_010 stays armed after the opponent's first two cards");
            Core2026Proof.PlayEntity(g, p.Opponent, PutInHand(p.Opponent, "CS2_231"));
            Check(secret.Zone == p.GraveyardZone && secret[GameTag.REVEALED] == 1,
                "MAW_010 reveals after the opponent's third card in the turn");
            Check(p.Opponent.Hero.Damage == 7, "MAW_010 deals $6 + Spell Damage 1 = 7 damage to the enemy hero");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_010" });
            var p = g.Player1;
            PlayHand(g, p, "MAW_010");
            var secret = p.SecretZone.Single();
            Core2026Proof.End(g);
            for (int i = 0; i < 2; i++) { Core2026Proof.PlayEntity(g, p.Opponent, PutInHand(p.Opponent, "CS2_231")); Core2026Proof.End(g); Core2026Proof.End(g); }
            Check(secret.Zone == p.SecretZone, "MAW_010 counts three cards only within one turn");
        }

        // REV_826 Private Eye: casts one Secret from deck; Combo casts two.
        {
            var g = NewGame(p1Hand: new[] { "REV_826" });
            var p = g.Player1;
            SetDeck(p, "REV_827", "LOOT_204", "CS2_182");
            PlayHand(g, p, "REV_826");
            Check(p.SecretZone.Count == 1 && p.DeckZone.Count == 2, "REV_826 without Combo casts one Secret from the deck");
            var castId = p.SecretZone[0].Card.Id;
            Check(castId is "REV_827" or "LOOT_204" && p.DeckZone.Any(c => c.Card.Id == "CS2_182"),
                "REV_826 casts a real Secret from the deck and leaves the non-Secret");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_826" });
            var p = g.Player1;
            SetDeck(p, "REV_827", "LOOT_204", "CS2_182");
            Core2026Proof.PlayEntity(g, p, PutInHand(p, "GAME_005")); // Combo activator
            PlayHand(g, p, "REV_826");
            Check(p.SecretZone.Count == 2 && p.SecretZone.Any(s => s.Card.Id == "REV_827") && p.SecretZone.Any(s => s.Card.Id == "LOOT_204"),
                "REV_826 with Combo casts two different Secrets from the deck");
            Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_182", "REV_826 Combo leaves only the non-Secret in deck");
        }

        // REV_378 Forensic Duster: opponent's minions cost (1) more during the opponent's next turn, then revert.
        {
            var g = NewGame(p1Hand: new[] { "REV_378", "CS2_182" }, p2Hand: new[] { "CS2_172", "CS2_008" });
            var p = g.Player1;
            var ownYeti = InHand(p, "CS2_182");
            var raptor = InHand(p.Opponent, "CS2_172");
            var moonfire = InHand(p.Opponent, "CS2_008");
            Check(raptor.Cost == 2 && moonfire.Cost == 0 && ownYeti.Cost == 4, "Forensic Duster fixture base costs");
            PlayHand(g, p, "REV_378");
            Check(raptor.Cost == 3 && moonfire.Cost == 0, "REV_378 raises opponent's hand minion Cost by 1, not spells");
            Check(ownYeti.Cost == 4, "REV_378 does not raise the caster's own minions");
            Core2026Proof.End(g);
            Check(raptor.Cost == 3, "REV_378 surcharge is active during the opponent's next turn");
            Core2026Proof.End(g);
            Check(raptor.Cost == 2, "REV_378 surcharge ends after that opponent turn");
        }

        // REV_239 Suffocating Shadows: destroys a random enemy minion when played or when discarded.
        {
            var g = NewGame(p1Hand: new[] { "REV_239" }, p2Board: new[] { "CS2_182", "CS2_172" });
            var p = g.Player1;
            PlayHand(g, p, "REV_239");
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.GraveyardZone.Count(m => m.Card.Id is "CS2_182" or "CS2_172") == 1,
                "REV_239 on play destroys one random enemy minion");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_510", "REV_239" }, p2Board: new[] { "CS2_182", "CS2_172" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 6).ToArray());
            PlayHand(g, p, "REV_510"); // Kryxis discards the hand, including REV_239
            Check(p.HandZone.Count == 0, "Kryxis discarded REV_239 from hand");
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.GraveyardZone.Count(m => m.Card.Id is "CS2_182" or "CS2_172") == 1,
                "REV_239 triggers from discard and destroys one random enemy minion");
        }
        Console.WriteLine("PASS REV_248 MAW_017 MAW_025 MAW_000 REV_314 REV_332 MAW_010 REV_826 REV_378 REV_239");
    }

    // ---------------------------------------------------------------- round 6: second increment

    private static void RoundSixPartTwo()
    {
        // MAW_021 Clear Conscience: +2/+3 and Elusive only on the opponent's turn.
        {
            var g = NewGame(p1Hand: new[] { "MAW_021" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            PutInHand(p.Opponent, "CS2_008");
            var yeti = Only(p, "CS2_182");
            PlayHand(g, p, "MAW_021", yeti);
            Check(yeti.AttackDamage == 6 && yeti.Health == 8 && yeti.BaseHealth == 8, "MAW_021 gives the friendly minion +2/+3");
            Check(!yeti.CantBeTargetedBySpells, "MAW_021 does not grant Elusive on the caster's own turn");
            Core2026Proof.End(g);
            Check(yeti.CantBeTargetedBySpells && yeti.CantBeTargetedByHeroPowers,
                "MAW_021 grants Elusive on the opponent's turn");
            var moonfire = InHand(p.Opponent, "CS2_008");
            Check(!p.Opponent.Options().OfType<PlayCardTask>().Any(t => t.Source?.Id == moonfire.Id && t.ActionTarget == yeti),
                "MAW_021's Elusive removes the minion from the opponent's spell targets");
            Core2026Proof.End(g);
            Check(!yeti.CantBeTargetedBySpells, "MAW_021's Elusive ends when the caster's turn returns");
        }

        // MAW_024 Dew Process: both players draw an extra card at the start of each of their turns for the rest of the game.
        {
            var g = NewGame(p1Hand: new[] { "MAW_024" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_182", 10).ToArray());
            PlayHand(g, p, "MAW_024");
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 10 && p.Opponent.HandZone.Count == 0,
                "Dew Process fixture starts with empty hands and ten-card decks");
            Core2026Proof.End(g);
            Check(p.Opponent.HandZone.Count == 2 && p.Opponent.DeckZone.Count == 8 && p.HandZone.Count == 0,
                "Dew Process: the opponent draws two cards (normal + extra) at the start of their turn");
            Core2026Proof.End(g);
            Check(p.HandZone.Count == 2 && p.DeckZone.Count == 8,
                "Dew Process: the caster draws two cards at the start of their turn");
            Core2026Proof.End(g);
            Check(p.Opponent.HandZone.Count == 4 && p.Opponent.DeckZone.Count == 6,
                "Dew Process continues to grant the extra draw on later turns");
        }

        // REV_313 Planted Evidence: Discover a spell; the chosen spell costs (2) less this turn.
        {
            bool verified = false;
            for (int seed = 1; seed <= 25 && !verified; seed++)
            {
                var g = NewGame(p1Hand: new[] { "REV_313" }, seed: seed);
                var p = g.Player1;
                PlayHand(g, p, "REV_313");
                Check(p.Choice != null && p.Choice.Choices.Count == 3, "REV_313 offers three Discover choices");
                var offers = p.Choice.Choices.Select(id => (Id: id, Card: g.IdEntityDic[id].Card)).ToArray();
                Check(offers.All(o => o.Card.Type == CardType.SPELL && o.Card.Collectible && o.Card.Implemented),
                    "REV_313 offers implemented collectible spells");
                var pick = offers.OrderByDescending(o => o.Card.Cost).First();
                if (pick.Card.Cost < 3) continue;
                PlayerDecisionProof.Answer(g, pick.Id);
                Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.IsSameCardAs(pick.Card),
                    "REV_313 moves the chosen spell into hand");
                var chosen = p.HandZone[0];
                Check(chosen.Cost == pick.Card.Cost - 2, "REV_313 reduces the chosen spell's Cost by (2) this turn");
                Core2026Proof.End(g);
                Core2026Proof.End(g);
                Check(chosen.Cost == pick.Card.Cost, "REV_313's discount expires at the end of the turn");
                verified = true;
            }
            Check(verified, "REV_313 proof found an offer with Cost >= 3 within 25 seeds");
        }

        // REV_947 Muckborn Servant: Taunt; Battlecry: Discover a Paladin card.
        {
            var g = NewGame(p1Hand: new[] { "REV_947" });
            var p = g.Player1;
            PlayHand(g, p, "REV_947");
            Check(p.Choice != null && p.Choice.Choices.Count == 3, "REV_947 offers three Discover choices");
            var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offers.All(c => c.Class == CardClass.PALADIN && c.Collectible && c.Implemented),
                "REV_947 offers implemented Paladin class cards only");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Class == CardClass.PALADIN,
                "REV_947 adds the chosen Paladin card to hand");
            var servant = Only(p, "REV_947");
            Check(servant.AttackDamage == 2 && servant.Health == 4 && servant.HasTaunt,
                "REV_947 enters as a 2/4 Taunt");
        }

        // REV_504 Solid Alibi: hero can only take 1 damage at a time until the start of the caster's next turn.
        {
            var g = NewGame(p1Hand: new[] { "REV_504" });
            var p = g.Player1;
            PlayHand(g, p, "REV_504");
            Check(p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "REV_504e") == true,
                "REV_504 attaches Solid Alibi to the hero");
            new DamageTask(5, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.Damage == 1, "REV_504 caps a 5-damage hit to the hero at 1");
            new DamageTask(5, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.Damage == 2, "REV_504 caps each further hit at 1 damage");
            new DamageTask(5, EntityType.OP_HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(p.Opponent.Hero.Damage == 5, "REV_504 only caps the caster's hero, not the enemy hero");
            Core2026Proof.End(g);
            Check(p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "REV_504e") == true,
                "REV_504 stays active during the opponent's turn");
            new DamageTask(5, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.Damage == 3, "REV_504 still caps damage during the opponent's turn");
            Core2026Proof.End(g);
            Check(p.Hero.AppliedEnchantments?.All(e => e.Card.Id != "REV_504e") ?? true,
                "REV_504 expires at the start of the caster's next turn");
            new DamageTask(5, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.Damage == 8, "after REV_504 expires the hero takes full damage again");
        }

        // REV_943 / REV_834 / REV_508 Relics: each Relic raises the improvement value for itself and future Relics.
        {
            var g = NewGame(p1Hand: new[] { "REV_943", "REV_943", "REV_834", "REV_834", "REV_508" },
                p2Board: new[] { "CS2_182", "CS2_182" });
            var p = g.Player1;
            foreach (var enemy in p.Opponent.BoardZone.GetAll()) enemy.BaseHealth = 100;
            SetDeck(p, "CS2_008", "CS2_032", "CS2_029"); // bottom Moonfire(0), Flamestrike(7), top Fireball(4)
            g.DeathProcessingAndAuraUpdate();
            Check(p.Opponent.BoardZone.GetAll().Sum(m => m.Health) == 200, "Relic fixture has two 100-Health enemy minions");
            // A non-Relic spell must not improve the Relic counter.
            Core2026Proof.Play(g, p, "CS2_008", p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 1, "Relic fixture cast a non-Relic spell");

            PlayHand(g, p, "REV_943"); // Relic #1 -> value 1
            var firstSpirits = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_943t").ToArray();
            Check(firstSpirits.Length == 2 && firstSpirits.All(m => m.AttackDamage == 1 && m.Health == 1),
                "REV_943 as the first Relic summons two 1/1 Fleeting Spirits");

            PlayHand(g, p, "REV_943"); // Relic #2 -> value 2
            var newSpirits = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_943t" && !firstSpirits.Any(f => f.Id == m.Id)).ToArray();
            Check(newSpirits.Length == 2 && newSpirits.All(m => m.AttackDamage == 2 && m.Health == 2),
                "REV_943 as the second Relic summons two 2/2 Spirits (improvement 2)");
            Check(firstSpirits.All(m => m.AttackDamage == 1 && m.Health == 1), "earlier Spirits keep their summoned stats");

            int DamageSum() => p.Opponent.BoardZone.GetAll().Sum(m => m.Damage);
            PlayHand(g, p, "REV_834"); // Relic #3 -> value 3: 3 damage twice = 6
            Check(DamageSum() == 6 && p.Opponent.Hero.Damage == 1,
                "REV_834 as the third Relic deals 3 damage twice (6 total) to random enemy minions only");

            PlayHand(g, p, "REV_834"); // Relic #4 -> value 4: 4 damage twice = 8 more
            Check(DamageSum() == 14, "REV_834 as the fourth Relic deals 4 damage twice (8 more, 14 total)");

            PlayHand(g, p, "REV_508"); // Relic #5 -> value 5: draw Fireball(4) and Flamestrike(7), reduce by 5
            Check(p.HandZone.Count == 2 && p.DeckZone.Count == 1, "REV_508 draws two cards from the three-card deck");
            var fireball = InHand(p, "CS2_029");
            var flamestrike = InHand(p, "CS2_032");
            Check(fireball.Cost == 0 && flamestrike.Cost == 2,
                "REV_508 as the fifth Relic reduces drawn Fireball (4 -> 0) and Flamestrike (7 -> 2) by 5");
        }
        Console.WriteLine("PASS MAW_021 MAW_024 REV_313 REV_947 REV_504 REV_943 REV_834 REV_508");
    }

    // ---------------------------------------------------------------- round 8: first increment

    private static void RoundEightCards()
    {
        // REV_014 Red Herring: Taunt; your other minions have Stealth from a board aura.
        {
            var g = NewGame(p1Hand: new[] { "REV_014" }, p1Board: new[] { "CS2_182" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p, "CS2_182");
            var enemy = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_014");
            var herring = Only(p, "REV_014");
            Check(herring.AttackDamage == 3 && herring.Health == 12 && herring.HasTaunt && !herring.HasStealth,
                "REV_014 enters as a 3/12 Taunt and does not grant itself Stealth");
            Check(yeti.HasStealth, "REV_014 gives other friendly minions Stealth");
            Check(!enemy.HasStealth, "REV_014 does not give enemy minions Stealth");
            var later = Core2026Proof.Summon(p, "CS2_172");
            Check(later.HasStealth, "REV_014's aura gives Stealth to friendly minions summoned later");
            Core2026Proof.Kill(g, herring);
            Check(!yeti.HasStealth && !later.HasStealth, "REV_014's Stealth aura ends when Red Herring leaves play");
        }

        // REV_247 Partner in Crime: Battlecry schedules one copy at the end of this turn only.
        {
            var g = NewGame(p1Hand: new[] { "REV_247" });
            var p = g.Player1;
            PlayHand(g, p, "REV_247");
            Check(p.BoardZone.Count == 1, "REV_247 enters alone");
            Core2026Proof.End(g);
            var pair = p.BoardZone.GetAll();
            Check(pair.Length == 2 && pair.All(m => m.Card.Id == "REV_247" && m.AttackDamage == 2 && m.Health == 5),
                "REV_247 summons one 2/5 copy at the end of the turn");
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(p.BoardZone.Count == 2, "REV_247's delayed copy is one-shot and does not repeat on later turns");
        }

        // MAW_022 Incriminating Psychic: Taunt; Deathrattle copies two random cards from the opponent's hand.
        {
            var g = NewGame(p1Hand: new[] { "MAW_022" });
            var p = g.Player1;
            PutInHand(p.Opponent, "CS2_182");
            PutInHand(p.Opponent, "CS2_029");
            PlayHand(g, p, "MAW_022");
            var psychic = Only(p, "MAW_022");
            Check(psychic.AttackDamage == 2 && psychic.Health == 6 && psychic.HasTaunt && psychic.IsRace(Race.DRAGON),
                "MAW_022 enters as a 2/6 Taunt Dragon");
            Core2026Proof.Kill(g, psychic);
            Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id is "CS2_182" or "CS2_029"),
                "MAW_022 Deathrattle copies two random cards from the opponent's two-card hand");
            Check(p.Opponent.HandZone.Count == 2, "MAW_022 leaves the opponent's original hand cards in hand");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_022" });
            var p = g.Player1;
            PlayHand(g, p, "MAW_022");
            Core2026Proof.Kill(g, Only(p, "MAW_022"));
            Check(p.HandZone.Count == 0, "MAW_022 with an empty opponent hand copies nothing");
        }

        // REV_506 Sinful Brand: brand an enemy minion; each damage event on it deals 1 to the enemy hero.
        {
            var g = NewGame(p1Hand: new[] { "REV_506" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_506", yeti);
            Check(yeti.AppliedEnchantments?.Any(e => e.Card.Id == "REV_506e") == true, "REV_506 attaches Branded to the enemy minion");
            Core2026Proof.Play(g, p, "CS2_008", yeti);
            Check(yeti.Damage == 1 && p.Opponent.Hero.Damage == 1,
                "Sinful Brand deals 1 to the enemy hero when the branded minion takes damage");
            Core2026Proof.Play(g, p, "CS2_008", yeti);
            Check(yeti.Damage == 2 && p.Opponent.Hero.Damage == 2,
                "Sinful Brand triggers again on a second damage event");
            var other = Core2026Proof.Summon(p.Opponent, "CS2_172");
            Core2026Proof.Play(g, p, "CS2_008", other);
            Check(other.Damage == 1 && p.Opponent.Hero.Damage == 2, "Sinful Brand only triggers for the branded minion");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_506" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var card = InHand(p, "REV_506");
            Check(!p.Options().OfType<PlayCardTask>().Any(t => t.Source?.Id == card.Id),
                "REV_506 cannot target a friendly minion (enemy minion only)");
        }

        // MAW_001 Arson Accusation: destroy the accused only after the caster's hero takes damage.
        {
            var g = NewGame(p1Hand: new[] { "MAW_001" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "MAW_001", yeti);
            Check(yeti.AppliedEnchantments?.Any(e => e.Card.Id == "MAW_001e") == true, "MAW_001 attaches Arson Trial to the accused");
            new DamageTask(1, EntityType.OP_HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(yeti.Zone == p.Opponent.BoardZone, "MAW_001 does not trigger when the enemy hero takes damage");
            var friendly = Core2026Proof.Summon(p, "CS2_172");
            friendly.TakeDamage(friendly, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(yeti.Zone == p.Opponent.BoardZone, "MAW_001 does not trigger when a minion takes damage");
            new DamageTask(1, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(yeti.Zone == p.Opponent.GraveyardZone, "MAW_001 destroys the accused after the caster's hero takes damage");
        }

        // MAW_019 Murder Accusation: destroy the accused after another enemy minion dies.
        {
            var g = NewGame(p1Hand: new[] { "MAW_019" }, p2Board: new[] { "CS2_182", "CS2_172" });
            var p = g.Player1;
            var accused = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            var other = Only(p.Opponent, "CS2_172");
            var friendly = Core2026Proof.Summon(p, "CS2_231");
            PlayHand(g, p, "MAW_019", accused);
            Core2026Proof.Kill(g, friendly);
            Check(accused.Zone == p.Opponent.BoardZone, "MAW_019 does not trigger when a friendly minion dies");
            Core2026Proof.Kill(g, other);
            Check(accused.Zone == p.Opponent.GraveyardZone, "MAW_019 destroys the accused after another enemy minion dies");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_019" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var accused = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "MAW_019", accused);
            Core2026Proof.Kill(g, accused);
            Check(p.Opponent.BoardZone.Count == 0, "MAW_019 resolves safely when the accused itself dies");
        }
        Console.WriteLine("PASS REV_014 REV_247 MAW_022 REV_506 MAW_001 MAW_019");
    }

    // ---------------------------------------------------------------- round 8: second increment

    private static void RoundEightPartTwo()
    {
        // REV_511 Bibliomite: choose a card in hand and shuffle it into your deck.
        {
            var g = NewGame(p1Hand: new[] { "REV_511", "CS2_182", "CS2_029" });
            var p = g.Player1;
            SetDeck(p, "CS2_008", "CS2_032");
            var yeti = InHand(p, "CS2_182");
            var fireball = InHand(p, "CS2_029");
            PlayHand(g, p, "REV_511");
            Check(p.Choice != null && p.Choice.Choices.Count == 2
                && p.Choice.Choices.Contains(yeti.Id) && p.Choice.Choices.Contains(fireball.Id),
                "REV_511 offers exactly the other cards in hand (Yeti and Fireball)");
            PlayerDecisionProof.Answer(g, yeti.Id);
            Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_029",
                "REV_511 shuffles the chosen Yeti out of hand, leaving the Fireball");
            Check(p.DeckZone.Count == 3 && p.DeckZone.Any(c => c.Card.Id == "CS2_182"),
                "REV_511 moves the chosen card into the deck");
            var body = Only(p, "REV_511");
            Check(body.AttackDamage == 5 && body.Health == 4, "Bibliomite enters as a 5/4");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_511" });
            var p = g.Player1;
            PlayHand(g, p, "REV_511");
            Check(p.Choice == null && p.BoardZone.Count == 1 && p.HandZone.Count == 0,
                "REV_511 with no other card in hand resolves without a prompt");
        }

        // REV_253 Identity Theft: Discover a copy of a card from the opponent's hand and deck.
        {
            var g = NewGame(p1Hand: new[] { "REV_253" });
            var p = g.Player1;
            PutInHand(p.Opponent, "CS2_182");
            PutInHand(p.Opponent, "CS2_029");
            SetDeck(p.Opponent, "CS2_172", "CS2_032");
            PlayHand(g, p, "REV_253");
            Check(p.Choice != null && p.Choice.Choices.Count == 3, "REV_253 offers three Discover choices");
            var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToArray();
            var allowed = new[] { "CS2_182", "CS2_029", "CS2_172", "CS2_032" };
            Check(offers.Distinct().Count() == 3 && offers.All(allowed.Contains),
                "REV_253 offers three distinct cards drawn only from the opponent's hand and deck");
            Check(p.Choice.Choices.Count == 3 && p.HandZone.Count == 0, "REV_253 does not reveal or move cards before the choice");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_253" });
            var p = g.Player1;
            var oppHandCard = PutInHand(p.Opponent, "CS2_182");
            SetDeck(p.Opponent, "CS2_029");
            var deckCopy = p.Opponent.DeckZone[0];
            PlayHand(g, p, "REV_253");
            var offeredIds = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).OrderBy(x => x).ToArray();
            Check(offeredIds.SequenceEqual(new[] { "CS2_029", "CS2_182" }),
                "REV_253 offers both the opponent's hand card and deck card when only two identities exist");
            var pick = p.Choice.Choices.Single(id => g.IdEntityDic[id].Card.Id == "CS2_029");
            PlayerDecisionProof.Answer(g, pick);
            Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_029"
                && p.HandZone[0].Id != deckCopy.Id,
                "REV_253 adds a new copy of the chosen deck card to hand");
            Check(p.Opponent.HandZone.Count == 1 && p.Opponent.HandZone[0].Id == oppHandCard.Id
                && p.Opponent.DeckZone.Count == 1 && p.Opponent.DeckZone[0].Id == deckCopy.Id,
                "REV_253 leaves the opponent's original hand and deck cards untouched");
        }

        // REV_951 The Countess + REV_951t Legendary Invitation: Neutral-free deck adds 3 Discover spells that make a legendary cost (0).
        {
            var g = NewGame(p1Hand: new[] { "REV_951" }, p1Class: CardClass.PALADIN);
            var p = g.Player1;
            SetDeck(p, "CS2_029", "CS2_008");
            PlayHand(g, p, "REV_951");
            Check(p.BoardZone.Any(m => m.Card.Id == "REV_951" && m.AttackDamage == 7 && m.Health == 7),
                "The Countess enters as a 7/7");
            Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "REV_951t"),
                "REV_951 adds three Legendary Invitations with a Neutral-free deck");
            var token = p.HandZone[0];
            Core2026Proof.PlayEntity(g, p, token);
            Check(p.Choice != null && p.Choice.Choices.Count == 3, "REV_951t offers three Discover choices");
            var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offers.All(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY && c.Collectible
                && c.Implemented && CardClassRules.IsFromAnotherClass(c, p.HeroClass)),
                "REV_951t offers only implemented collectible Legendary minions from another class");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            var chosen = p.HandZone.Single(c => c.Card.Id == offers[0].Id);
            Check(chosen.Cost == 0 && chosen.AppliedEnchantments?.Any(e => e.Card.Id == "REV_951e") == true,
                "REV_951t adds the chosen Legendary minion to hand with Guest of Honor making its Cost (0)");
            Check(p.HandZone.Count(c => c.Card.Id == "REV_951t") == 2, "The Countess's other two invitations remain in hand");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_951" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029"); // Yeti is Neutral
            PlayHand(g, p, "REV_951");
            Check(p.HandZone.Count == 0 && p.BoardZone.Any(m => m.Card.Id == "REV_951"),
                "REV_951 adds no invitations when the deck contains a Neutral card");
        }

        // REV_945 Sketchy Stranger: Discover a Secret from another class (Neutral source => any class's Secret).
        {
            var g = NewGame(p1Hand: new[] { "REV_945" });
            var p = g.Player1;
            PlayHand(g, p, "REV_945");
            Check(p.Choice != null && p.Choice.Choices.Count == 3, "REV_945 offers three Discover choices");
            var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offers.Select(c => c.Id).Distinct().Count() == 3
                && offers.All(c => c[GameTag.SECRET] == 1 && c.Type == CardType.SPELL && c.Collectible
                    && c.Implemented && c.Class != CardClass.NEUTRAL),
                "REV_945 offers three distinct implemented class Secrets");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == offers[0].Id,
                "REV_945 adds the chosen Secret to hand");
            var body = Only(p, "REV_945");
            Check(body.AttackDamage == 2 && body.Health == 2, "Sketchy Stranger enters as a 2/2");
        }
        Console.WriteLine("PASS REV_511 REV_253 REV_951 REV_951t REV_945");
    }

    // ---------------------------------------------------------------- round 10: first increment

    private static void RoundTenCards()
    {
        // REV_960 Ashen Elemental: while active next turn, each opponent draw deals 2 to the opponent hero.
        {
            var g = NewGame(p1Hand: new[] { "REV_960" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_182", 10).ToArray());
            PlayHand(g, p, "REV_960");
            var elemental = Only(p, "REV_960");
            Check(elemental.AttackDamage == 2 && elemental.Health == 4 && elemental.IsRace(Race.ELEMENTAL),
                "REV_960 enters as a 2/4 Elemental");
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "REV_960e") == true, "REV_960 attaches Ashy to the caster");
            Check(p.Opponent.Hero.Damage == 0, "Ashen Elemental does not damage before the opponent draws");
            Core2026Proof.End(g);
            Check(p.Opponent.Hero.Damage == 2 && p.Opponent.HandZone.Count == 1,
                "Ashy deals 2 when the opponent draws at the start of their next turn");
            PutInHand(p.Opponent, "CS2_023"); // Arcane Intellect: draw 2
            PlayAtMana(g, p.Opponent, "CS2_023", 3);
            Check(p.Opponent.Hero.Damage == 6, "Ashy deals 2 for each additional card drawn that turn (two draws => 4 more)");
            Check(p.Hero.Damage == 0 && p.Opponent.HandZone.Count == 3, "Ashy never hurts the caster and the opponent still drew normally");
            Core2026Proof.End(g);
            Check(p.AppliedEnchantments?.All(e => e.Card.Id != "REV_960e") ?? true,
                "Ashy expires at the start of the caster's next turn");
            int handBefore = p.Opponent.HandZone.Count;
            Core2026Proof.End(g);
            Check(p.Opponent.Hero.Damage == 6 && p.Opponent.HandZone.Count == handBefore + 1,
                "Ashy no longer triggers on a later opponent turn");
        }

        // REV_825 Double Cross: Secret draws two cards when the opponent spends all their Mana.
        {
            var g = NewGame(p1Hand: new[] { "REV_825" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_182", 10).ToArray());
            PlayHand(g, p, "REV_825");
            var secret = p.SecretZone.Single();
            Core2026Proof.End(g);
            PutInHand(p.Opponent, "CS2_172"); // Raptor costs 2
            PlayAtMana(g, p.Opponent, "CS2_172", 2); // spends all 2 Mana
            Check(secret.Zone == p.GraveyardZone && secret[GameTag.REVEALED] == 1,
                "REV_825 reveals when the opponent spends all their Mana");
            Check(p.HandZone.Count == 2 && p.DeckZone.Count == 8, "REV_825 draws two cards for the Secret's owner");
            Check(p.Opponent.Hero.Damage == 0, "Double Cross does not damage either hero");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_825" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 10).ToArray());
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_182", 10).ToArray());
            PlayHand(g, p, "REV_825");
            var secret = p.SecretZone.Single();
            Core2026Proof.End(g);
            PutInHand(p.Opponent, "CS2_172"); // Raptor costs 2
            PlayAtMana(g, p.Opponent, "CS2_172", 3); // leaves 1 Mana unspent
            Check(secret.Zone == p.SecretZone && p.HandZone.Count == 0,
                "REV_825 stays armed when the opponent does not spend all their Mana");
        }

        // MAW_013 Life Sentence: removes a minion from the game without a death event.
        {
            var g = NewGame(p1Hand: new[] { "MAW_013" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "MAW_013", yeti);
            Check(yeti.Zone == p.Opponent.SetasideZone && yeti[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
                "MAW_013 moves the target minion to the removed-from-game zone");
            Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.GraveyardZone.Count == 0,
                "Life Sentence leaves no board presence and no corpse in the graveyard");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_013" }, p2Board: new[] { "MAW_022" });
            var p = g.Player1;
            PutInHand(p, "CS2_182");
            var psychic = Only(p.Opponent, "MAW_022");
            PlayHand(g, p, "MAW_013", psychic);
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_182",
                "MAW_013 removes a Deathrattle minion without triggering its Deathrattle");
            Check(p.Opponent.GraveyardZone.Count == 0, "Life Sentence does not count as a minion death");
        }

        // REV_250 Pelagos: after a spell is cast on a friendly minion, set its Attack and Health to the higher value.
        {
            var g = NewGame(p1Hand: new[] { "REV_250", "CS2_004" }, p1Board: new[] { "CS2_182" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p, "CS2_182");
            PlayHand(g, p, "REV_250");
            var pelagos = Only(p, "REV_250");
            Check(pelagos.AttackDamage == 1 && pelagos.Health == 6, "Pelagos enters as a 1/6");
            PlayHand(g, p, "CS2_004", yeti); // Power Word: Shield -> Yeti becomes 4/7
            Check(yeti.AttackDamage == 7 && yeti.Health == 7,
                "Pelagos sets a 4/7 spell-buffed Yeti to 7/7 (both stats to the higher value)");
            Core2026Proof.PlayEntity(g, p, PutInHand(p, "CS2_004"), yeti); // Yeti becomes 7/9 -> 9/9
            Check(yeti.AttackDamage == 9 && yeti.Health == 9,
                "Pelagos sets a 7/9 Yeti to 9/9 on the next friendly-target spell");
            var enemy = Only(p.Opponent, "CS2_182");
            Core2026Proof.Play(g, p, "CS2_008", enemy);
            Check(enemy.Health == 4 && pelagos.AttackDamage == 1 && pelagos.Health == 6,
                "Pelagos does not trigger for a spell cast on an enemy minion");
        }

        // REV_240 Tome Tampering: shuffle 1-Cost copies of hand cards into deck, then discard the hand.
        {
            var g = NewGame(p1Hand: new[] { "REV_240", "CS2_182", "CS2_032" });
            var p = g.Player1;
            SetDeck(p, "CS2_008");
            PlayHand(g, p, "REV_240");
            Check(p.HandZone.Count == 0, "Tome Tampering discards the hand after making copies");
            Check(p.DeckZone.Count == 3, "Tome Tampering shuffles a copy of each of the two hand cards into the deck");
            var yetiCopy = p.DeckZone.Single(c => c.Card.Id == "CS2_182");
            var flamestrikeCopy = p.DeckZone.Single(c => c.Card.Id == "CS2_032");
            var original = p.DeckZone.Single(c => c.Card.Id == "CS2_008");
            Check(yetiCopy.Cost == 1 && flamestrikeCopy.Cost == 1,
                "Tome Tampering copies cost (1) despite printed costs 4 (Yeti) and 7 (Flamestrike)");
            Check(yetiCopy.AppliedEnchantments?.Any(e => e.Card.Id == "REV_240e") == true
                && flamestrikeCopy.AppliedEnchantments?.Any(e => e.Card.Id == "REV_240e") == true,
                "Tome Tampering copies carry the official Cost Curse enchantment");
            Check(original.Cost == 0 && original.AppliedEnchantments?.All(e => e.Card.Id != "REV_240e") != false,
                "Tome Tampering leaves cards already in the deck unchanged");
            Check(p.GraveyardZone.Count(c => c.Card.Id is "CS2_182" or "CS2_032") == 2,
                "Tome Tampering discards the original Yeti and Flamestrike to the graveyard");
        }

        // REV_948 Service Bell: Discover a Class card from the deck and draw all copies of it.
        {
            var g = NewGame(p1Hand: new[] { "REV_948" });
            var p = g.Player1;
            SetDeck(p, "CS2_029", "CS2_182", "CS2_029", "CS2_032"); // 2 Fireballs, Neutral Yeti, Flamestrike
            PlayHand(g, p, "REV_948");
            Check(p.Choice != null && p.Choice.Choices.Count == 2, "REV_948 offers two distinct Discover choices");
            var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offers.All(c => c.Class != CardClass.NEUTRAL)
                && offers.Select(c => c.Id).OrderBy(x => x).SequenceEqual(new[] { "CS2_029", "CS2_032" }),
                "REV_948 offers only the deck's Class cards (Fireball x2 collapsed to one identity; Neutral Yeti excluded)");
            var fireballPick = p.Choice.Choices.Single(id => g.IdEntityDic[id].Card.Id == "CS2_029");
            PlayerDecisionProof.Answer(g, fireballPick);
            Check(p.Choice == null && p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == "CS2_029"),
                "REV_948 draws all copies of the chosen Fireball (two cards) into hand");
            Check(p.DeckZone.Count == 2 && p.DeckZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Any(c => c.Card.Id == "CS2_032"),
                "REV_948 leaves the unchosen deck cards in the deck");
        }

        // REV_901 Dispossessed Soul: only with a controlled location, Discover a copy of a card in your deck.
        {
            var g = NewGame(p1Hand: new[] { "REV_983", "REV_901" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029", "CS2_032");
            PlayHand(g, p, "REV_983");
            Check(p.BoardZone.HasLocations, "REV_901 fixture controls Great Hall");
            PlayHand(g, p, "REV_901");
            Check(p.Choice != null && p.Choice.Choices.Count == 3,
                "REV_901 offers three Discover choices while controlling a location");
            var offeredIds = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToArray();
            Check(offeredIds.Distinct().Count() == 3 && offeredIds.All(id => id is "CS2_182" or "CS2_029" or "CS2_032"),
                "REV_901 offers distinct cards from the controller's deck");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == offeredIds[0],
                "REV_901 adds a copy of the chosen deck card to hand");
            Check(p.DeckZone.Count == 3, "REV_901 copies the card without removing it from the deck");
            var soul = Only(p, "REV_901");
            Check(soul.AttackDamage == 4 && soul.Health == 5 && soul.IsRace(Race.UNDEAD),
                "Dispossessed Soul enters as a 4/5 Undead");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_901" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029", "CS2_032");
            PlayHand(g, p, "REV_901");
            Check(p.Choice == null && p.HandZone.Count == 0 && p.DeckZone.Count == 3,
                "REV_901 without a controlled location does not Discover or copy anything");
            Check(p.BoardZone.Any(m => m.Card.Id == "REV_901"), "Dispossessed Soul still enters the board without a location");
        }

        // REV_955 Stewart the Steward: recursive Silver Hand Recruit buff/deathrattle legacy.
        {
            var g = NewGame(p1Hand: new[] { "REV_955" });
            var p = g.Player1;
            PlayHand(g, p, "REV_955");
            var steward = Only(p, "REV_955");
            Check(steward.AttackDamage == 3 && steward.Health == 3, "Stewart enters as a 3/3");
            Core2026Proof.Kill(g, steward);
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "REV_955e") == true,
                "Stewart's Deathrattle attaches Open Position to its controller");
            var first = Core2026Proof.Summon(p, "CS2_101t");
            Check(first.Card.Id == "CS2_101t" && first.AttackDamage == 4 && first.Health == 4
                && first.AppliedEnchantments?.Any(e => e.Card.Id == "REV_955e2") == true,
                "the next Silver Hand Recruit gets +3/+3 and Stewart's Legacy");
            Check(p.AppliedEnchantments?.All(e => e.Card.Id != "REV_955e") ?? true,
                "Open Position is consumed by the next Recruit");
            var second = Core2026Proof.Summon(p, "CS2_101t");
            Check(second.AttackDamage == 1 && second.Health == 1
                && (second.AppliedEnchantments?.All(e => e.Card.Id != "REV_955e2") ?? true),
                "a subsequent Recruit while no Open Position is pending stays a plain 1/1");
            Core2026Proof.Kill(g, first);
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "REV_955e") == true,
                "the buffed Recruit's granted Deathrattle returns Open Position to the controller");
            var third = Core2026Proof.Summon(p, "CS2_101t");
            Check(third.AttackDamage == 4 && third.Health == 4
                && third.AppliedEnchantments?.Any(e => e.Card.Id == "REV_955e2") == true,
                "the next Recruit after the legacy-holder dies inherits +3/+3 and the Deathrattle again");
        }
        Console.WriteLine("PASS REV_960 REV_825 MAW_013 REV_250 REV_240 REV_948 REV_901 REV_955");
    }

    // ---------------------------------------------------------------- round 10: second increment

    private static void RoundTenPartTwo()
    {
        // REV_916 Creepy Painting: after another minion dies, become a living copy of it.
        {
            var g = NewGame(p1Hand: new[] { "REV_916" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_916");
            var painting = Only(p, "REV_916");
            Check(painting.AttackDamage == 0 && painting.Health == 6, "REV_916 enters as a 0/6");
            Core2026Proof.Kill(g, Only(p.Opponent, "CS2_182"));
            Check(painting.Card.Id == "CS2_182" && painting.Zone == p.BoardZone && painting.AttackDamage == 4 && painting.Health == 5,
                "REV_916 becomes a living 4/5 copy of the enemy Yeti that died");
            Check(p.BoardZone.Count == 1, "Creepy Painting transforms in place rather than summoning a second body");
            var friendly = Core2026Proof.Summon(p, "CS2_172");
            Core2026Proof.Kill(g, friendly);
            Check(painting.Card.Id == "CS2_182" && painting.AttackDamage == 4 && painting.Health == 5
                && painting.Zone == p.BoardZone,
                "the transformed Yeti copy no longer has Creepy Painting's trigger and does not transform again");
            Check(p.Opponent.BoardZone.Count == 0, "the copied minion is not also added to its original owner's board");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_916" }, p1Board: new[] { "CS2_172" });
            var p = g.Player1;
            PlayHand(g, p, "REV_916");
            var painting = Only(p, "REV_916");
            Core2026Proof.Kill(g, Only(p, "CS2_172"));
            Check(painting.Card.Id == "CS2_172" && painting.AttackDamage == 3 && painting.Health == 2
                && painting.Zone == p.BoardZone && p.BoardZone.Count == 1,
                "REV_916 also becomes a living copy of a friendly minion that dies");
        }

        // MAW_030 Torghast Custodian: for each enemy minion, randomly gain Rush, Divine Shield, or Windfury.
        {
            var seen = new HashSet<string>();
            int seeds = 0;
            for (int seed = 1; seed <= 40 && seen.Count < 3; seed++)
            {
                seeds = seed;
                var g = NewGame(p1Hand: new[] { "MAW_030" }, p2Board: new[] { "CS2_182" }, seed: seed);
                var p = g.Player1;
                PlayHand(g, p, "MAW_030");
                var custodian = Only(p, "MAW_030");
                int gained = (custodian.IsRush ? 1 : 0) + (custodian.HasDivineShield ? 1 : 0) + (custodian.HasWindfury ? 1 : 0);
                Check(custodian.AttackDamage == 6 && custodian.Health == 10 && gained == 1,
                    $"MAW_030 gains exactly one keyword for one enemy minion (seed {seed})");
                if (custodian.IsRush) seen.Add("Rush");
                if (custodian.HasDivineShield) seen.Add("Divine Shield");
                if (custodian.HasWindfury) seen.Add("Windfury");
            }
            Check(seen.SetEquals(new[] { "Rush", "Divine Shield", "Windfury" }),
                $"MAW_030's random choice reaches Rush, Divine Shield and Windfury across {seeds} seeds");
            var g3 = NewGame(p1Hand: new[] { "MAW_030" }, p2Board: new[] { "CS2_182", "CS2_172", "CS2_231" }, seed: 3);
            var p3 = g3.Player1;
            PlayHand(g3, p3, "MAW_030");
            var big = Only(p3, "MAW_030");
            int gained3 = (big.IsRush ? 1 : 0) + (big.HasDivineShield ? 1 : 0) + (big.HasWindfury ? 1 : 0);
            Check(gained3 >= 1 && gained3 <= 3 && !big.HasTaunt && !big.HasStealth && p3.Opponent.BoardZone.Count == 3,
                "MAW_030 with three enemy minions rolls up to three keywords from the allowed set and leaves enemies intact");
        }

        // REV_961 Elitist Snob: for each Paladin card in hand, randomly gain Divine Shield, Lifesteal, Rush, or Taunt.
        {
            int gained(Minion m) => (m.HasDivineShield ? 1 : 0) + (m[GameTag.LIFESTEAL] == 1 ? 1 : 0)
                + (m.IsRush ? 1 : 0) + (m.HasTaunt ? 1 : 0);
            var seen = new HashSet<string>();
            int seeds = 0;
            for (int seed = 1; seed <= 60 && seen.Count < 4; seed++)
            {
                seeds = seed;
                var g = NewGame(p1Hand: new[] { "REV_961", "REV_947" }, seed: seed);
                var p = g.Player1;
                PlayHand(g, p, "REV_961");
                var snob = Only(p, "REV_961");
                int count = gained(snob);
                Check(snob.AttackDamage == 3 && snob.Health == 4 && count == 1,
                    $"REV_961 gains exactly one keyword for one Paladin card remaining in hand (seed {seed})");
                if (snob.HasDivineShield) seen.Add("Divine Shield");
                if (snob[GameTag.LIFESTEAL] == 1) seen.Add("Lifesteal");
                if (snob.IsRush) seen.Add("Rush");
                if (snob.HasTaunt) seen.Add("Taunt");
            }
            Check(seen.SetEquals(new[] { "Divine Shield", "Lifesteal", "Rush", "Taunt" }),
                $"REV_961's random choice reaches all four keywords across {seeds} seeds");
            var g0 = NewGame(p1Hand: new[] { "REV_961" });
            var p0 = g0.Player1;
            PlayHand(g0, p0, "REV_961");
            Check(gained(Only(p0, "REV_961")) == 0 && !Only(p0, "REV_961").HasTaunt,
                "REV_961 gains no keyword when no Paladin card remains in hand");
            int max = 0;
            for (int seed = 1; seed <= 25; seed++)
            {
                var g = NewGame(p1Hand: new[] { "REV_961", "REV_947", "REV_955", "REV_983" }, seed: seed);
                var p = g.Player1;
                PlayHand(g, p, "REV_961");
                max = Math.Max(max, gained(Only(p, "REV_961")));
            }
            Check(max >= 2, "REV_961 rolls once per Paladin card in hand (three Paladin cards can yield multiple keywords)");
        }

        // MAW_002 Habeas Corpses: Discover a friendly dead minion, resurrect it with Rush, and destroy it at end of turn.
        {
            var g = NewGame(p1Hand: new[] { "MAW_002", "CS2_182" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_008", 5).ToArray());
            PlayHand(g, p, "CS2_182");
            var yeti = Only(p, "CS2_182");
            Core2026Proof.Kill(g, yeti);
            Check(p.BoardZone.Count == 0 && p.GraveyardZone.Any(m => m.Card.Id == "CS2_182"),
                "MAW_002 fixture has a friendly Yeti in the graveyard");
            PlayHand(g, p, "MAW_002");
            Check(p.Choice != null && p.Choice.Choices.Count == 1
                && g.IdEntityDic[p.Choice.Choices[0]].Card.Id == "CS2_182",
                "MAW_002 offers the friendly dead Yeti as its only resurrect candidate");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(p.Choice == null && p.BoardZone.Count == 1, "MAW_002 resurrects the chosen friendly minion");
            var revived = p.BoardZone.GetAll().Single();
            Check(revived.Card.Id == "CS2_182" && revived.AttackDamage == 4 && revived.Health == 5 && revived.IsRush,
                "MAW_002 resurrects a fresh 4/5 Yeti with Rush");
            Check(revived.AppliedEnchantments?.Any(e => e.Card.Id == "MAW_002e") == true,
                "MAW_002 attaches Habeas Corpse to the revived minion");
            Check(p.GraveyardZone.Any(m => m.Card.Id == "CS2_182" && m.Id == yeti.Id),
                "the original dead Yeti stays in the graveyard while the resurrected copy is on board");
            Core2026Proof.End(g);
            Check(p.BoardZone.Count == 0 && revived.Zone == p.GraveyardZone,
                "MAW_002's resurrected minion dies at the end of the turn");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_002" });
            var p = g.Player1;
            PlayHand(g, p, "MAW_002");
            Check(p.Choice == null && p.BoardZone.Count == 0 && p.HandZone.Count == 0,
                "MAW_002 with no friendly minion deaths does nothing");
        }
        Console.WriteLine("PASS REV_916 MAW_030 REV_961 MAW_002");
    }

    // ---------------------------------------------------------------- round 11: first increment

    private static void RoundElevenCards()
    {
        // REV_310 Death Blossom Whomper: draws a Deathrattle minion and gains its Deathrattle.
        {
            var g = NewGame(p1Hand: new[] { "REV_310" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "MAW_022", "CS2_029"); // Yeti (no DR), Psychic (DR), Fireball (spell)
            PlayHand(g, p, "REV_310");
            var whomper = Only(p, "REV_310");
            Check(whomper.AttackDamage == 6 && whomper.Health == 5, "REV_310 enters as a 6/5");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "MAW_022",
                "REV_310 draws the only Deathrattle minion from the deck");
            Check(p.DeckZone.Count == 2 && p.DeckZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Any(c => c.Card.Id == "CS2_029"),
                "REV_310 leaves non-Deathrattle cards in the deck");
            Check(whomper.HasDeathrattle, "REV_310 gains the drawn minion's Deathrattle");
            PutInHand(p.Opponent, "CS2_182");
            PutInHand(p.Opponent, "CS2_029");
            Core2026Proof.Kill(g, whomper);
            Check(p.HandZone.Count == 3 && p.HandZone.Count(c => c.Card.Id is "CS2_182" or "CS2_029") == 2,
                "REV_310's gained Deathrattle copies two random opponent-hand cards when Whomper dies");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_310" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029");
            PlayHand(g, p, "REV_310");
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 2 && !Only(p, "REV_310").HasDeathrattle,
                "REV_310 with no Deathrattle minion in deck draws nothing and gains no Deathrattle");
        }

        // MAW_011 Defense Attorney: Discover a friendly dead Deathrattle minion, gain and immediately trigger its Deathrattle.
        {
            var g = NewGame(p1Hand: new[] { "MAW_011" });
            var p = g.Player1;
            PutInHand(p.Opponent, "CS2_182");
            PutInHand(p.Opponent, "CS2_029");
            var psychic = Core2026Proof.Summon(p, "MAW_022");
            Core2026Proof.Kill(g, psychic);
            Check(p.BoardZone.Count == 0 && p.GraveyardZone.Any(m => m.Card.Id == "MAW_022"),
                "MAW_011 fixture has a friendly Incriminating Psychic in the graveyard");
            PlayHand(g, p, "MAW_011");
            Check(p.Choice != null && p.Choice.Choices.Count == 1
                && g.IdEntityDic[p.Choice.Choices[0]].Card.Id == "MAW_022",
                "MAW_011 offers the friendly dead Deathrattle minion (Psychic) as its only candidate");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            var attorney = Only(p, "MAW_011");
            Check(attorney.AttackDamage == 4 && attorney.Health == 4 && attorney.IsRace(Race.UNDEAD),
                "Defense Attorney enters as a 4/4 Undead");
            Check(attorney.HasDeathrattle, "MAW_011 gained the chosen minion's Deathrattle");
            Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id is "CS2_182" or "CS2_029"),
                "MAW_011 immediately triggers the gained Deathrattle (copies two random opponent-hand cards)");
            Core2026Proof.Kill(g, attorney);
            Check(p.HandZone.Count == 4, "the gained Deathrattle triggers again when Defense Attorney later dies");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_011" });
            var p = g.Player1;
            PlayHand(g, p, "MAW_011");
            Check(p.Choice == null && p.HandZone.Count == 0 && p.BoardZone.Any(m => m.Card.Id == "MAW_011"),
                "MAW_011 with no friendly Deathrattle minion deaths resolves without a Discover prompt");
        }

        // REV_950 Divine Toll: five rays; friendly targets get +2/+2, enemy targets take $2 damage.
        {
            var g = NewGame(p1Hand: new[] { "REV_950" }, p1Board: new[] { "CS2_231" });
            var p = g.Player1;
            var wisp = Only(p, "CS2_231");
            PlayHand(g, p, "REV_950");
            Check(wisp.AttackDamage == 11 && wisp.Health == 11,
                "Divine Toll's five rays hit the only minion (a friendly Wisp) for +10/+10 total");
            Check(p.Opponent.Hero.Damage == 0, "Divine Toll does not damage heroes");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_950" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            yeti.BaseHealth = 50;
            g.DeathProcessingAndAuraUpdate();
            Check(yeti.Health == 50, "Divine Toll fixture has a 50-Health enemy Yeti");
            PlayHand(g, p, "REV_950");
            Check(yeti.Damage == 10 && yeti.Zone == p.Opponent.BoardZone,
                "Divine Toll's five rays hit the only enemy minion for 2 damage each (10 total)");
            Check(p.BoardZone.Count == 0 && p.Opponent.Hero.Damage == 0,
                "Divine Toll casts no minion and does not hit the enemy hero");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_950" }, p2Board: new[] { "CS2_172" });
            var p = g.Player1;
            PlayHand(g, p, "REV_950");
            Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.GraveyardZone.Count (m => m.Card.Id == "CS2_172") == 1
                && p.Opponent.Hero.Damage == 0,
                "Divine Toll kills a 3/2 with two rays and the remaining rays fizzle without a minion target");
        }

        // REV_931 Conqueror's Banner: reveal a card from each deck three times and draw your revealed cards that cost more.
        {
            var g = NewGame(p1Hand: new[] { "REV_931" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_032", 5).ToArray()); // Flamestrike, cost 7
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_008", 5).ToArray()); // Moonfire, cost 0
            PlayHand(g, p, "REV_931");
            Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "CS2_032"),
                "Conqueror's Banner draws three cards when your revealed cards cost more");
            Check(p.DeckZone.Count == 2 && p.Opponent.DeckZone.Count == 5 && p.Opponent.HandZone.Count == 0,
                "drawing removes only your cards; the opponent's deck and hand keep all five revealed cards");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_931" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_008", 5).ToArray()); // cost 0
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_032", 5).ToArray()); // cost 7
            PlayHand(g, p, "REV_931");
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 5 && p.Opponent.DeckZone.Count == 5,
                "Conqueror's Banner draws nothing when your revealed cards cost less");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_931" });
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 5).ToArray()); // both cost 4
            SetDeck(p.Opponent, Enumerable.Repeat("CS2_182", 5).ToArray());
            PlayHand(g, p, "REV_931");
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 5,
                "Conqueror's Banner does not draw when the revealed cards have equal Cost");
        }
        Console.WriteLine("PASS REV_310 MAW_011 REV_950 REV_931");
    }

    // ---------------------------------------------------------------- round 11: second increment

    private static void RoundElevenPartTwo()
    {
        // MAW_009 Shadehound: attack trigger buffs other friendly Beasts; Infuse (3 Beasts) grants Rush.
        {
            var g = NewGame(p1Hand: new[] { "MAW_009" }, p1Board: new[] { "CS2_172", "CS2_182" }, p2Board: new[] { "CS2_172" });
            var p = g.Player1;
            var raptor = Only(p, "CS2_172");
            var yeti = Only(p, "CS2_182");
            var enemyRaptor = Only(p.Opponent, "CS2_172");
            PlayHand(g, p, "MAW_009");
            var shadehound = Only(p, "MAW_009");
            Check(shadehound.AttackDamage == 6 && shadehound.Health == 5 && shadehound.IsRace(Race.BEAST),
                "Shadehound enters as a 6/5 Beast");
            Core2026Proof.Attack(g, shadehound, p.Opponent.Hero);
            Check(raptor.AttackDamage == 5 && raptor.Health == 4,
                "Shadehound's attack gives the other friendly Beast +2/+2");
            Check(yeti.AttackDamage == 4 && yeti.Health == 5, "Shadehound does not buff friendly non-Beasts");
            Check(shadehound.AttackDamage == 6 && shadehound.Health == 5, "Shadehound does not buff itself");
            Check(enemyRaptor.AttackDamage == 3 && enemyRaptor.Health == 2, "Shadehound does not buff enemy Beasts");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_009" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "MAW_009").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "MAW_009 starts at printed Infuse (3 Beasts)");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_172"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_009" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
                "first friendly Beast death advances Shadehound's Infuse counter from 3 to 2");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_172"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_009" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "second friendly Beast death advances Shadehound's Infuse counter to 1");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_009" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "a non-Beast friendly minion death does not advance Shadehound's Infuse counter");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_172"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_009t", "third friendly Beast death infuses Shadehound into its Rush token");
            PlayHand(g, p, "MAW_009t");
            var infused = Only(p, "MAW_009t");
            Check(infused.AttackDamage == 6 && infused.Health == 5 && infused.IsRush && infused.IsRace(Race.BEAST),
                "infused Shadehound enters as a 6/5 Beast with Rush");
            var friendlyBeast = Core2026Proof.Summon(p, "CS2_172");
            Core2026Proof.Attack(g, infused, Only(p.Opponent, "CS2_182"));
            Check(friendlyBeast.AttackDamage == 5 && friendlyBeast.Health == 4,
                "infused Shadehound keeps its attack trigger and buffs other friendly Beasts");
        }

        // MAW_012 All Fel Breaks Loose: summon a friendly Demon that died; Infuse (3 Demons) summons three instead.
        {
            var g = NewGame(p1Hand: new[] { "MAW_012" });
            var p = g.Player1;
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "MAW_000"));
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "MAW_000"));
            PlayHand(g, p, "MAW_012");
            Check(p.BoardZone.Count == 1 && Only(p, "MAW_000").AttackDamage == 1 && Only(p, "MAW_000").Health == 1,
                "MAW_012 base summons one friendly Demon that died this game (a 1/1 Imp)");
            Check(p.GraveyardZone.Count(m => m.Card.Id == "MAW_000") == 2,
                "the two dead Imps remain in the graveyard after one is resummoned");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_012" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "MAW_012").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "MAW_012 starts at printed Infuse (3 Demons)");
            for (int i = 0; i < 3; i++) Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_012" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
                "three friendly non-Demon deaths do not advance MAW_012's Infuse counter");
            for (int i = 0; i < 2; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "MAW_000"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "MAW_012" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "two friendly Demon deaths advance MAW_012's Infuse counter from 3 to 1");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "MAW_000"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_012t", "third friendly Demon death infuses All Fel Breaks Loose");
            PlayHand(g, p, "MAW_012t");
            var revived = p.BoardZone.GetAll();
            Check(revived.Length == 3 && revived.All(m => m.Card.Id == "MAW_000" && m.AttackDamage == 1 && m.Health == 1),
                "infused MAW_012t summons three friendly Demons that died this game");
            Check(p.GraveyardZone.Count(m => m.Card.Id == "MAW_000") == 3,
                "the three dead Demons stay in the graveyard after being resummoned");
        }

        // MAW_003 Totemic Evidence: choose one of four basic Totems; Infuse (3 Totems) summons all four.
        {
            var g = NewGame(p1Hand: new[] { "MAW_003" });
            var p = g.Player1;
            PlayHand(g, p, "MAW_003");
            Check(p.Choice != null && p.Choice.Choices.Count == 4, "MAW_003 offers four basic Totem choices");
            var offered = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).OrderBy(x => x).ToArray();
            Check(offered.SequenceEqual(new[] { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" }.OrderBy(x => x)),
                "MAW_003 offers Searing, Stoneclaw, Wrath of Air and Healing Totems");
            var pick = p.Choice.Choices.Single(id => g.IdEntityDic[id].Card.Id == "CS2_051");
            PlayerDecisionProof.Answer(g, pick);
            Check(p.Choice == null && p.BoardZone.Count == 1, "MAW_003 summons the chosen basic Totem");
            var totem = p.BoardZone.GetAll().Single();
            Check(totem.Card.Id == "CS2_051" && totem.HasTaunt && totem.AttackDamage == 0 && totem.Health == 2,
                "the chosen Stoneclaw Totem enters as a 0/2 with Taunt");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_003" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "MAW_003").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "MAW_003 starts at printed Infuse (3 Totems)");
            for (int i = 0; i < 3; i++) Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_003" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
                "three non-Totem friendly deaths do not advance MAW_003's Infuse counter");
            for (int i = 0; i < 2; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_050"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "MAW_003" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "two friendly Totem deaths advance MAW_003's Infuse counter from 3 to 1");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_050"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_003t", "third friendly Totem death infuses Totemic Evidence");
            PlayHand(g, p, "MAW_003t");
            Check(p.Choice == null && p.BoardZone.Count == 4, "infused MAW_003t summons all four basic Totems");
            var ids = p.BoardZone.GetAll().Select(m => m.Card.Id).OrderBy(x => x).ToArray();
            Check(ids.SequenceEqual(new[] { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" }.OrderBy(x => x)),
                "the infused spell summons Searing, Stoneclaw, Wrath of Air and Healing Totems");
        }

        // REV_835 Imp King Rafaam: resurrect four friendly Imps; Infuse (5) gives your Imps +2/+2.
        {
            var g = NewGame(p1Hand: new[] { "REV_835" });
            var p = g.Player1;
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "MAW_000"));
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "MAW_000"));
            PlayHand(g, p, "REV_835");
            var imps = p.BoardZone.GetAll().Where(m => m.Card.Id == "MAW_000").ToArray();
            Check(p.BoardZone.Any(m => m.Card.Id == "REV_835") && imps.Length == 2,
                "REV_835 base resurrects the two friendly Imps that died this game");
            Check(imps.All(m => m.AttackDamage == 1 && m.Health == 1
                && (m.AppliedEnchantments?.All(e => e.Card.Id != "REV_835e") ?? true)),
                "base REV_835 does not give the resurrected Imps +2/+2");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_835" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p, "CS2_182");
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_835").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 5, "REV_835 starts at printed Infuse (5)");
            for (int i = 0; i < 4; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "MAW_000"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "REV_835" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "four friendly minion deaths advance REV_835's Infuse counter from 5 to 1");
            for (int i = 0; i < 5; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "REV_835t", "fifth friendly minion death infuses Imp King Rafaam");
            PlayHand(g, p, "REV_835t");
            var imps = p.BoardZone.GetAll().Where(m => m.Card.Id == "MAW_000").ToArray();
            Check(imps.Length == 4, "infused REV_835t summons four friendly Imps that died this game");
            Check(imps.All(m => m.AttackDamage == 3 && m.Health == 3
                && m.AppliedEnchantments?.Any(e => e.Card.Id == "REV_835e") == true),
                "infused REV_835t gives your Imps +2/+2 (four 1/1 Imps become 3/3 with Impfused Anima)");
            Check(yeti.AttackDamage == 4 && yeti.Health == 5, "REV_835t does not buff non-Imp friendly minions");
            var rafaam = Only(p, "REV_835t");
            Check(rafaam.AttackDamage == 6 && rafaam.Health == 6, "infused Imp King Rafaam enters as a 6/6");
        }
        Console.WriteLine("PASS MAW_009 MAW_012 MAW_003 REV_835");
    }

    // ---------------------------------------------------------------- round 12: first increment (Relic Vault, Artificer Xy'mox, Kael'thas Sinstrider)

    private static void RoundTwelveCards()
    {
        // REV_942 Relic Vault: the next Relic this turn casts twice; non-Relic spells do not consume the charge.
        {
            var g = NewGame(p1Hand: new[] { "REV_942", "CS2_008", "REV_943", "REV_943" });
            var p = g.Player1;
            PlayHand(g, p, "REV_942");
            var vault = p.BoardZone.GetLocations().Single();
            Check(vault.Card.Id == "REV_942", "REV_942 enters as a location");
            Check(g.Process(new ActivateLocationTask(p, vault)), "Relic Vault's location ability activates");
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "REV_942e2") == true,
                "Relic Vault grants the Relics of Old repeat charge");
            PlayHand(g, p, "CS2_008", p.Opponent.Hero); // non-Relic spell
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "REV_942e2") == true,
                "a non-Relic spell neither consumes nor is doubled by the Relic Vault charge");
            PlayHand(g, p, "REV_943"); // first Relic cast twice
            var spirits = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_943t").ToArray();
            Check(spirits.Length == 4, "Relic Vault double-casts the next Relic (REV_943 summons four Fleeting Spirits)");
            Check(spirits.All(m => m.AttackDamage == 1 && m.Health == 1),
                "both casts of the first Relic use improvement value 1 (four 1/1 Spirits)");
            Check(p.AppliedEnchantments?.All(e => e.Card.Id != "REV_942e2") ?? true,
                "the Relic Vault charge is consumed by the Relic spell");
            PlayHand(g, p, "REV_943"); // second Relic, no vault
            var allSpirits = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_943t").ToArray();
            Check(allSpirits.Length == 6, "the following Relic is not doubled (two more Spirits, six total)");
            Check(allSpirits.Count(m => m.AttackDamage == 2 && m.Health == 2) == 2,
                "the second Relic's own Spirits are 2/2 from Relic improvement");
        }

        // REV_937 Artificer Xy'mox: Discover and cast a Relic; infused token casts all three Relics.
        {
            var g = NewGame(p1Hand: new[] { "REV_937" });
            var p = g.Player1;
            PlayHand(g, p, "REV_937");
            var xymox = Only(p, "REV_937");
            Check(xymox.AttackDamage == 8 && xymox.Health == 8, "Artificer Xy'mox enters as an 8/8");
            Check(p.Choice != null && p.Choice.Choices.Count == 3, "REV_937 offers three Relic Discover choices");
            var offeredIds = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).OrderBy(x => x).ToArray();
            Check(offeredIds.SequenceEqual(new[] { "REV_508", "REV_834", "REV_943" }),
                "REV_937's Discover pool is the three Relic spells (Dimensions, Extinction, Phantasms)");
            var pick = p.Choice.Choices.Single(id => g.IdEntityDic[id].Card.Id == "REV_943");
            PlayerDecisionProof.Answer(g, pick);
            Check(p.Choice == null && p.HandZone.Count == 0, "the chosen Relic is cast rather than added to hand");
            var spirits = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_943t").ToArray();
            Check(spirits.Length == 2, "Artificer Xy'mox casts the chosen Relic of Phantasms (two Fleeting Spirits)");
            Check(spirits.All(m => m.AttackDamage == 1 && m.Health == 1),
                "the Relic cast by Xy'mox counts as the first Relic (1/1 Spirits)");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_937" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            SetDeck(p, "CS2_008", "CS2_032", "CS2_029"); // bottom Moonfire(0), Flamestrike(7), top Fireball(4)
            var enemy = Only(p.Opponent, "CS2_182");
            enemy.BaseHealth = 50;
            g.DeathProcessingAndAuraUpdate();
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_937").Id];
            for (int i = 0; i < 5; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "REV_937t", "five friendly minion deaths infuse Artificer Xy'mox");
            PlayHand(g, p, "REV_937t");
            Check(p.Choice == null, "infused Xy'mox casts all three Relics without opening a Discover prompt");
            var spirits = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_943t").ToArray();
            Check(spirits.Length == 2 && spirits.All(m => m.AttackDamage == 1 && m.Health == 1),
                "infused Xy'mox first casts Relic of Phantasms as Relic #1 (two 1/1 Spirits)");
            Check(enemy.Damage == 4, "infused Xy'mox next casts Relic of Extinction as Relic #2 (2 damage twice = 4)");
            Check(p.HandZone.Count == 2 && InHand(p, "CS2_029").Cost == 1 && InHand(p, "CS2_032").Cost == 4,
                "infused Xy'mox finally casts Relic of Dimensions as Relic #3 (draws Fireball and Flamestrike, reduces Costs by 3)");
            Check(Only(p, "REV_937t").AttackDamage == 8 && Only(p, "REV_937t").Health == 8,
                "infused Artificer Xy'mox is an 8/8 body on board");
        }

        // REV_021 Kael'thas Sinstrider: every third minion played each turn costs (0).
        {
            var g = NewGame(p1Hand: new[] { "REV_021", "CS2_172", "CS2_172", "CS2_172", "CS2_172", "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_021"); // minion #1
            var kael = Only(p, "REV_021");
            Check(kael.AttackDamage == 4 && kael.Health == 7, "Kael'thas Sinstrider enters as a 4/7");
            var yeti = InHand(p, "CS2_182");
            Check(InHand(p, "CS2_172").Cost == 2 && yeti.Cost == 4,
                "after the first minion, hand minions keep their printed Costs");
            PlayHand(g, p, "CS2_172"); // minion #2
            var remaining = p.HandZone.Where(c => c.Card.Id == "CS2_172").ToArray();
            Check(remaining.Length == 3 && remaining.All(c => c.Cost == 0) && yeti.Cost == 0,
                "after two minions, the third minion (and other hand minions) cost (0)");
            PlayAtMana(g, p, "CS2_172", 0); // minion #3 costs (0)
            Check(p.BoardZone.Count == 3 && p.UsedMana == 0,
                "the third minion is played for (0) with zero mana available");
            var afterThird = p.HandZone.Where(c => c.Card.Id == "CS2_172").ToArray();
            Check(afterThird.Length == 2 && afterThird.All(c => c.Cost == 2) && yeti.Cost == 4,
                "after the third minion, hand minion Costs restore to printed values");
            PlayHand(g, p, "CS2_172"); // minion #4
            Check(InHand(p, "CS2_172").Cost == 2 && yeti.Cost == 4,
                "the fourth minion is not discounted");
            PlayHand(g, p, "CS2_182"); // minion #5
            Check(InHand(p, "CS2_172").Cost == 0,
                "after five minions, the sixth minion costs (0) again");
            PlayAtMana(g, p, "CS2_172", 0);
            Check(p.BoardZone.Count == 6 && p.UsedMana == 0,
                "the sixth minion also costs (0) with zero mana available");
        }
        Console.WriteLine("PASS REV_942 REV_937 REV_937t REV_021");
    }

    // ---------------------------------------------------------------- round 12: second increment (Soul Seeker, Nightshade Bud, Framester)

    private static void RoundTwelvePartTwo()
    {
        // MAW_004 Soul Seeker: swap itself with a random minion from the opponent's deck.
        {
            var g = NewGame(p1Hand: new[] { "MAW_004" });
            var p = g.Player1;
            SetDeck(p, "CS2_008", "CS2_008");
            SetDeck(p.Opponent, "CS2_182", "CS2_029", "CS2_172");
            PlayHand(g, p, "MAW_004");
            var board = p.BoardZone.GetAll();
            Check(board.Length == 1, "MAW_004 swaps itself off the board for one opponent-deck minion");
            var incoming = board.Single();
            Check(incoming.Card.Id is "CS2_182" or "CS2_172" && incoming.Controller == p && incoming.Zone == p.BoardZone,
                "the opponent's minion is summoned under the caster's control");
            Check(incoming.Card.Id == "CS2_182"
                ? incoming.AttackDamage == 4 && incoming.Health == 5
                : incoming.AttackDamage == 3 && incoming.Health == 2,
                "the swapped minion enters with its printed stats");
            Check(p.Opponent.DeckZone.Count == 3, "the opponent's deck still has three cards after the swap");
            Check(p.Opponent.DeckZone.Any(c => c.Card.Id == "MAW_004"), "Soul Seeker is shuffled into the opponent's deck");
            Check(p.Opponent.DeckZone.Any(c => c.Card.Id == "CS2_029"), "the non-minion spell remains in the opponent's deck");
            Check(p.Opponent.DeckZone.Count(c => c.Card.Id is "CS2_182" or "CS2_172") == 1,
                "the other minion from the opponent's deck remains in the deck");
            Check(!p.BoardZone.Any(m => m.Card.Id == "MAW_004"), "Soul Seeker is no longer on the caster's board");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_004" });
            var p = g.Player1;
            SetDeck(p.Opponent, "CS2_029", "CS2_008");
            PlayHand(g, p, "MAW_004");
            var seeker = p.BoardZone.GetAll().Single();
            Check(seeker.Card.Id == "MAW_004" && seeker.AttackDamage == 3 && seeker.Health == 3,
                "Soul Seeker stays on board as a 3/3 when the opponent's deck has no minions");
            Check(p.Opponent.DeckZone.Count == 2 && p.Opponent.DeckZone.All(c => c.Card.Id is "CS2_029" or "CS2_008"),
                "a spell-only opponent deck is unchanged when no minion can be swapped");
        }

        // REV_311 Nightshade Bud: Choose One - Discover a minion from deck to summon; or a spell to cast.
        {
            var g = NewGame(p1Hand: new[] { "REV_311" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029", "CS2_172", "CS2_032");
            var source = InHand(p, "REV_311");
            Check(source.ChooseOnePlayables.Select(x => x.Card.Id).SequenceEqual(new[] { "REV_311t2", "REV_311t" }),
                "REV_311's options are Moonlight Blossom (minion) then Sunlight Blossom (spell)");
            ChooseOneProof.PlayOption(g, p, source, 1);
            Check(p.Choice != null && p.Choice.Choices.Count == 2,
                "Nightshade Bud's minion branch opens a Discover over the two deck minion identities");
            var offered = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).OrderBy(x => x).ToArray();
            Check(offered.SequenceEqual(new[] { "CS2_172", "CS2_182" }),
                "the minion branch offers only the deck's minion cards (Raptor and Yeti)");
            var pick = p.Choice.Choices.Single(id => g.IdEntityDic[id].Card.Id == "CS2_182");
            PlayerDecisionProof.Answer(g, pick);
            var summoned = p.BoardZone.GetAll().Single();
            Check(p.Choice == null && summoned.Card.Id == "CS2_182" && summoned.AttackDamage == 4 && summoned.Health == 5,
                "the chosen deck minion is summoned as a 4/5 Yeti");
            Check(p.DeckZone.Count == 3 && !p.DeckZone.Any(c => c.Card.Id == "CS2_182"),
                "the summoned minion is removed from the deck");
            Check(p.DeckZone.Any(c => c.Card.Id == "CS2_172") && p.DeckZone.Any(c => c.Card.Id == "CS2_029")
                && p.DeckZone.Any(c => c.Card.Id == "CS2_032"), "unchosen minion and spells remain in the deck");
            Check(p.HandZone.Count == 0, "no Discover offer is added to hand");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_311" });
            var p = g.Player1;
            SetDeck(p, "CS2_023", "CS2_182", "CS2_172");
            var source = InHand(p, "REV_311");
            ChooseOneProof.PlayOption(g, p, source, 2);
            Check(p.Choice != null && p.Choice.Choices.Count == 1
                && g.IdEntityDic[p.Choice.Choices[0]].Card.Id == "CS2_023",
                "Nightshade Bud's spell branch offers only the deck's spell (Arcane Intellect)");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(p.Choice == null, "choosing the spell completes the Discover");
            Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "CS2_182")
                && p.HandZone.Any(c => c.Card.Id == "CS2_172"),
                "the chosen spell is cast: Arcane Intellect draws the two remaining deck cards");
            Check(p.DeckZone.Count == 0, "the chosen spell was removed from the deck and cast");
        }

        // MAW_005 Framester: shuffle three Framed cards into the opponent's deck; drawing one Overloads the drawer for (2).
        {
            var g = NewGame(p1Hand: new[] { "MAW_005" });
            var p = g.Player1;
            SetDeck(p.Opponent); // empty opponent deck for a deterministic first draw
            PlayHand(g, p, "MAW_005");
            var framester = Only(p, "MAW_005");
            Check(framester.AttackDamage == 3 && framester.Health == 3, "Framester enters as a 3/3");
            Check(p.Opponent.DeckZone.Count == 3 && p.Opponent.DeckZone.All(c => c.Card.Id == "MAW_005t"),
                "Framester shuffles three Framed cards into the opponent's deck");
            Core2026Proof.End(g); // opponent's turn starts and draws the first card
            Check(p.Opponent.DeckZone.Count == 2, "the opponent draws one Framed card at the start of their turn");
            Check(p.Opponent.OverloadOwed == 2 && p.OverloadOwed == 0,
                "drawing Framed gives the drawing player Overload (2), not Framester's controller");
            Check(p.Opponent.HandZone.Count == 0, "Framed casts when drawn and does not stay in the opponent's hand");
            Core2026Proof.End(g); // opponent ends turn
            Core2026Proof.End(g); // caster ends turn -> opponent's next turn starts
            Check(p.Opponent.OverloadLocked == 2,
                "the Overload (2) from Framed locks two of the opponent's mana crystals on their next turn");
        }
        Console.WriteLine("PASS MAW_004 REV_311 MAW_005");
    }

    // ---------------------------------------------------------------- round 13 (Sylvanas, the Accused / Insatiable Devourer / Party Crasher / Riot!)

    private static void RoundThirteenCards()
    {
        // MAW_033 Sylvanas, the Accused: destroy an enemy minion; Infuse (7) takes control of it instead.
        {
            var g = NewGame(p1Hand: new[] { "MAW_033" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "MAW_033", yeti);
            var sylvanas = Only(p, "MAW_033");
            Check(sylvanas.AttackDamage == 5 && sylvanas.Health == 5 && sylvanas.IsRace(Race.UNDEAD),
                "Sylvanas, the Accused enters as a 5/5 Undead");
            Check(yeti.Zone == p.Opponent.GraveyardZone && p.Opponent.BoardZone.Count == 0,
                "base Sylvanas destroys the chosen enemy minion");
            Check(p.BoardZone.Count == 1 && !p.GraveyardZone.Any(m => m.Card.Id == "CS2_182"),
                "base Sylvanas does not take control of the destroyed minion");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_033" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            var held = (IPlayable)g.IdEntityDic[InHand(p, "MAW_033").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 7, "MAW_033 starts at printed Infuse (7)");
            for (int i = 0; i < 6; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "MAW_033" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "six friendly minion deaths leave Sylvanas at Infuse (1)");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "MAW_033t", "seventh friendly minion death infuses Sylvanas, the Accused");
            PlayHand(g, p, "MAW_033t", yeti);
            Check(yeti.Zone == p.BoardZone && yeti.Controller == p,
                "infused Sylvanas takes control of the chosen enemy Yeti");
            Check(p.BoardZone.Count == 2 && p.Opponent.BoardZone.Count == 0 && p.Opponent.GraveyardZone.Count == 0,
                "infused Sylvanas steals the minion instead of destroying it");
            var accused = Only(p, "MAW_033t");
            Check(accused.AttackDamage == 5 && accused.Health == 5 && accused.IsRace(Race.UNDEAD),
                "infused Sylvanas is still a 5/5 Undead body");
        }

        // REV_017 Insatiable Devourer: devour an enemy minion and gain its stats; Infuse (5) devours its neighbors too.
        {
            var g = NewGame(p1Hand: new[] { "REV_017" }, p2Board: new[] { "CS2_182", "CS2_172", "CS2_231" });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            var raptor = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_172");
            var wisp = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_231");
            PlayHand(g, p, "REV_017", raptor);
            var devourer = Only(p, "REV_017");
            Check(devourer.AttackDamage == 7 && devourer.Health == 6,
                "base Devourer gains the devoured Raptor's 3 Attack and 2 Health (4/4 -> 7/6)");
            Check(raptor.Zone == p.Opponent.GraveyardZone && p.Opponent.BoardZone.Count == 2,
                "base Devourer destroys only the chosen enemy minion");
            Check(yeti.Zone == p.Opponent.BoardZone && wisp.Zone == p.Opponent.BoardZone,
                "the chosen minion's neighbors survive when Devourer is not infused");
            Check(devourer.AppliedEnchantments?.Any(e => e.Card.Id == "REV_017e") == true,
                "Devourer carries the official Satiated stat enchant");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_017" }, p2Board: new[] { "CS2_182", "CS2_172", "CS2_231" });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            var raptor = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_172");
            var wisp = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_231");
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_017").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 5, "REV_017 starts at printed Infuse (5)");
            for (int i = 0; i < 5; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "REV_017t", "five friendly minion deaths infuse Insatiable Devourer");
            PlayHand(g, p, "REV_017t", raptor);
            var devourer = Only(p, "REV_017t");
            Check(p.Opponent.BoardZone.Count == 0 && yeti.Zone == p.Opponent.GraveyardZone
                && raptor.Zone == p.Opponent.GraveyardZone && wisp.Zone == p.Opponent.GraveyardZone,
                "infused Devourer devours the chosen enemy minion and both neighbors");
            Check(devourer.AttackDamage == 12 && devourer.Health == 12,
                "infused Devourer gains the combined stats of all three devoured minions (4/4 + 4/5 + 3/2 + 1/1 -> 12/12)");
            Check(devourer.AppliedEnchantments?.Any(e => e.Card.Id == "REV_017e") == true,
                "infused Devourer also carries the Satiated stat enchant");
        }

        // REV_370 Party Crasher: choose an enemy minion; throw a random minion from hand at it (summon + forced attack).
        {
            var g = NewGame(p1Hand: new[] { "REV_370", "CS2_172", "CS2_029" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var enemy = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_370", enemy);
            var crasher = Only(p, "REV_370");
            Check(crasher.AttackDamage == 7 && crasher.Health == 9, "Party Crasher enters as a 7/9");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_029",
                "only the Raptor minion was thrown from hand; the Fireball spell stays in hand");
            Check(enemy.Zone == p.Opponent.BoardZone && enemy.Damage == 3 && enemy.Health == 2,
                "the thrown Raptor (3 Attack) dealt 3 damage to the chosen enemy Yeti");
            Check(!p.BoardZone.Any(m => m.Card.Id == "CS2_172"),
                "the 2-Health Raptor died to the Yeti's 4 counter-damage");
            Check(p.BoardZone.Count == 1 && Only(p, "REV_370").Id == crasher.Id,
                "Party Crasher remains the only friendly minion on the board");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_370", "CS2_029" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var enemy = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_370", enemy);
            Check(p.BoardZone.Count == 1 && enemy.Damage == 0 && enemy.Zone == p.Opponent.BoardZone,
                "with no minion in hand, nothing is thrown and the chosen enemy is untouched");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_029",
                "a spell in hand is not thrown by Party Crasher");
        }

        // REV_337 Riot!: friendly minions can't drop below 1 Health this turn and each attacks a random enemy minion.
        {
            var g = NewGame(p1Hand: new[] { "REV_337" }, p1Board: new[] { "CS2_182", "CS2_172" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var friendlyYeti = p.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            var raptor = p.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_172");
            var enemyYeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_337");
            Check(friendlyYeti.AppliedEnchantments?.Any(e => e.Card.Id == "REV_337e") == true
                && raptor.AppliedEnchantments?.Any(e => e.Card.Id == "REV_337e") == true,
                "Riot! attaches the one-turn health-floor enchant to both friendly minions");
            Check(enemyYeti.Zone == p.Opponent.GraveyardZone,
                "both friendly minions attack the only enemy minion, which dies");
            Check(friendlyYeti.Zone == p.BoardZone && friendlyYeti.Health == 1,
                "the friendly 4/5 Yeti survives its attack at 1 Health");
            Check(raptor.Zone == p.BoardZone && raptor.Health == 1,
                "the friendly 3/2 Raptor survives taking 4 damage at 1 Health instead of dying");
            Check(p.BoardZone.Count == 2, "both friendly minions remain on the battlefield");
            Core2026Proof.End(g);
            Check(p.BoardZone.GetAll().All(m => m.AppliedEnchantments?.All(e => e.Card.Id != "REV_337e") ?? true),
                "Riot!'s health-floor enchant expires at the end of the turn");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_337" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p, "CS2_182");
            PlayHand(g, p, "REV_337");
            Check(yeti.Zone == p.BoardZone && yeti.Health == 5 && yeti.AppliedEnchantments?.Any(e => e.Card.Id == "REV_337e") == true,
                "with no enemy minions, Riot! still grants the health floor but no attacks occur");
        }
        Console.WriteLine("PASS MAW_033 REV_017 REV_370 REV_337");
    }

    // ---------------------------------------------------------------- round 14 (Orion, Mansion Manager / Sire Denathrius)

    private static void RoundFourteenCards()
    {
        // REV_515 Orion, Mansion Manager: after a friendly Secret is revealed, cast a different Mage Secret and gain +2/+2.
        {
            var g = NewGame(p1Hand: new[] { "REV_515", "EX1_287" }); // Orion + Counterspell
            var p = g.Player1;
            SetDeck(p, "EX1_289", "CS2_182"); // Ice Barrier (different Mage Secret) + Yeti
            PlayHand(g, p, "REV_515");
            var orion = Only(p, "REV_515");
            Check(orion.AttackDamage == 3 && orion.Health == 5, "Orion, Mansion Manager enters as a 3/5");
            PlayHand(g, p, "EX1_287");
            Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == "EX1_287", "Counterspell is armed as the friendly Secret");
            Core2026Proof.End(g);
            PutInHand(p.Opponent, "CS2_008");
            Core2026Proof.Play(g, p.Opponent, "CS2_008", p.Hero); // enemy casts Moonfire; Counterspell reveals and counters it
            Check(p.Hero.Damage == 0, "Counterspell revealed and prevented the opponent's Moonfire damage");
            Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == "EX1_289",
                "Orion casts a different Mage Secret from the deck (Ice Barrier) after the reveal");
            Check(!p.DeckZone.Any(c => c.Card.Id == "EX1_289") && p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_182",
                "the cast Ice Barrier leaves the deck; the non-Secret Yeti stays in the deck");
            Check(orion.AttackDamage == 5 && orion.Health == 7,
                "Orion gains +2/+2 after a friendly Secret is revealed (3/5 -> 5/7)");
            Check(orion.AppliedEnchantments?.Any(e => e.Card.Id == "REV_515e") == true,
                "Orion carries the official Cosmic Power +2/+2 enchant");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_515", "EX1_287" });
            var p = g.Player1;
            SetDeck(p, "CS2_182"); // no second Mage Secret available
            PlayHand(g, p, "REV_515");
            var orion = Only(p, "REV_515");
            PlayHand(g, p, "EX1_287");
            Core2026Proof.End(g);
            PutInHand(p.Opponent, "CS2_008");
            Core2026Proof.Play(g, p.Opponent, "CS2_008", p.Hero);
            Check(p.SecretZone.Count == 0 && p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_182",
                "with no different Mage Secret in the deck, Orion casts nothing and leaves the deck unchanged");
            Check(orion.AttackDamage == 5 && orion.Health == 7,
                "Orion still gains +2/+2 when no different Mage Secret can be cast");
        }

        // REV_906 Sire Denathrius: Lifesteal; Endlessly Infuse (2) raises the Battlecry's amongst-enemies damage by 1 per pair of deaths.
        {
            var g = NewGame(p1Hand: new[] { "REV_906" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_906").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && held[GameTag.TAG_SCRIPT_DATA_NUM_2] == 5,
                "Sire Denathrius enters hand with Endlessly Infuse (2) and 5 damage");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && held[GameTag.TAG_SCRIPT_DATA_NUM_2] == 5,
                "first friendly minion death reduces the Endlessly Infuse counter to 1 without raising damage yet");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "REV_906" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && held[GameTag.TAG_SCRIPT_DATA_NUM_2] == 6,
                "second friendly minion death resets the counter to 2 and raises Denathrius's damage from 5 to 6");
            for (int i = 0; i < 2; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && held[GameTag.TAG_SCRIPT_DATA_NUM_2] == 7,
                "after four friendly deaths Denathrius remains in hand at 7 damage and is ready for another pair");
            new DamageTask(4, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.Damage == 4, "Denathrius fixture starts with the caster's hero at 4 damage");
            PlayHand(g, p, "REV_906");
            var denathrius = Only(p, "REV_906");
            Check(denathrius.AttackDamage == 10 && denathrius.Health == 10, "Sire Denathrius enters as a 10/10");
            Check(p.Opponent.Hero.Damage == 7 && p.Opponent.BoardZone.Count == 0,
                "Battlecry deals 7 damage (5 + 2 Endlessly Infuse improvements) amongst the only enemy, the enemy hero");
            Check(p.Hero.Damage == 0, "Lifesteal from Denathrius's Battlecry damage heals the caster's hero by the 4 damage taken");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_906" });
            var p = g.Player1;
            PlayHand(g, p, "REV_906");
            Check(p.Opponent.Hero.Damage == 5, "without any friendly deaths, Sire Denathrius deals the printed 5 damage");
        }
        Console.WriteLine("PASS REV_515 REV_906");
    }

    // ---------------------------------------------------------------- round 16 (Collateral Damage / The Inevitable)

    private static void RoundSixteenCards()
    {
        // REV_369 Collateral Damage: three 6-damage rays at random enemy minions; excess damage hits the enemy hero.
        {
            var g = NewGame(p1Hand: new[] { "REV_369" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_369");
            Check(yeti.Zone == p.Opponent.GraveyardZone,
                "Collateral Damage's first 6-damage ray kills a 4/5 Yeti");
            Check(p.Opponent.Hero.Damage == 1,
                "1 excess damage from that ray hits the enemy hero; the remaining rays fizzle with no enemy minion left");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_369" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            yeti.BaseHealth = 10;
            g.DeathProcessingAndAuraUpdate();
            PlayHand(g, p, "REV_369");
            Check(yeti.Zone == p.Opponent.GraveyardZone,
                "two rays kill a 10-Health Yeti (6 damage, then 6 damage)");
            Check(p.Opponent.Hero.Damage == 2,
                "the first ray has no excess on a 10-Health Yeti; the second ray overkills by 2 and hits the enemy hero");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_369" }, p1Board: new[] { "CS2_142" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var yeti = Only(p.Opponent, "CS2_182");
            PlayHand(g, p, "REV_369");
            Check(yeti.Zone == p.Opponent.GraveyardZone,
                "with Spell Damage +1 the first ray deals 7 damage to a 4/5 Yeti and kills it");
            Check(p.Opponent.Hero.Damage == 2,
                "the 7-damage ray has 2 excess damage over the 5-Health Yeti, which hits the enemy hero");
        }

        // REV_514 Kel'Thuzad, the Inevitable: resurrect every friendly dead Volatile Skeleton; overflow explodes.
        {
            var g = NewGame(p1Hand: new[] { "REV_514" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var enemy = Only(p.Opponent, "CS2_182");
            enemy.BaseHealth = 50;
            g.DeathProcessingAndAuraUpdate();
            for (int i = 0; i < 2; i++) Core2026Proof.Kill(g, Core2026Proof.Summon(p, "REV_845"));
            Check(p.BoardZone.Count == 0 && p.GraveyardZone.Count(m => m.Card.Id == "REV_845") == 2,
                "two friendly Volatile Skeletons died this game");
            int before = enemy.Damage + p.Opponent.Hero.Damage;
            Check(before == 4, "the two dead Volatile Skeletons' Deathrattles dealt 4 total damage to random enemies");
            PlayHand(g, p, "REV_514");
            var inevitable = Only(p, "REV_514");
            Check(inevitable.AttackDamage == 6 && inevitable.Health == 8 && inevitable.IsRace(Race.UNDEAD),
                "The Inevitable enters as a 6/8 Undead");
            var skeletons = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_845").ToArray();
            Check(skeletons.Length == 2 && skeletons.All(m => m.AttackDamage == 2 && m.Health == 2),
                "Battlecry resurrects both friendly Volatile Skeletons as 2/2 minions");
            Check(p.BoardZone.Count == 3, "the board holds The Inevitable plus two resurrected Volatile Skeletons");
            Check(enemy.Damage + p.Opponent.Hero.Damage == 4,
                "no skeleton exploded because both fit on the battlefield");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_514" },
                p1Board: new[] { "CS2_231", "CS2_231", "CS2_231", "CS2_231", "CS2_231", "CS2_231" },
                p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            var enemy = Only(p.Opponent, "CS2_182");
            enemy.BaseHealth = 50;
            g.DeathProcessingAndAuraUpdate();
            for (int i = 0; i < 2; i++) Core2026Proof.Kill(g, Core2026Proof.Summon(p, "REV_845"));
            int before = enemy.Damage + p.Opponent.Hero.Damage;
            Check(before == 4, "two dead Volatile Skeletons have dealt 4 total damage to random enemies");
            PlayHand(g, p, "REV_514");
            Check(p.BoardZone.Count == 7 && p.BoardZone.GetAll().Any(m => m.Card.Id == "REV_514"),
                "The Inevitable takes the seventh board slot, leaving no room for the resurrected Skeletons");
            Check(!p.BoardZone.Any(m => m.Card.Id == "REV_845"),
                "neither dead Volatile Skeleton can fit, so both explode instead of being summoned");
            Check(enemy.Damage + p.Opponent.Hero.Damage == 8,
                "each exploding Volatile Skeleton deals its Deathrattle damage of 2 to a random enemy (4 more total)");
        }
        Console.WriteLine("PASS REV_369 REV_514");
    }

    // ---------------------------------------------------------------- round 17 (Lady Darkvein / Kidnap)

    private static void RoundSeventeenCards()
    {
        // REV_373 Lady Darkvein: summon two 2/1 Shades that each gain a Deathrattle to cast your last Shadow spell.
        {
            var g = NewGame(p1Hand:new[] { "REV_239", "REV_373" }, p2Board:new[] { "CS2_182", "CS2_172" });
            var p = g.Player1;
            PlayHand(g, p, "REV_239");
            Check(p.Opponent.BoardZone.Count == 1, "REV_239 destroys one random enemy minion as the last Shadow spell cast");
            PlayHand(g, p, "REV_373");
            var lady = Only(p, "REV_373");
            Check(lady.AttackDamage == 3 && lady.Health == 6, "Lady Darkvein enters as a 3/6");
            var shades = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_373t").ToArray();
            Check(shades.Length == 2 && shades.All(m => m.AttackDamage == 2 && m.Health == 1 && m.IsRace(Race.UNDEAD)),
                "Battlecry summons two 2/1 Undead Shades");
            Check(shades.All(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "REV_373e") == true),
                "each Shade gains Dark Bidding carrying the captured Shadow spell");
            Check(p.BoardZone.Count == 3 && p.Opponent.BoardZone.Count == 1,
                "fixture board: Lady Darkvein plus two Shades against one living enemy minion");
            Core2026Proof.Kill(g, shades[0]);
            Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.GraveyardZone.Count == 2,
                "the first Shade's Deathrattle casts the last Shadow spell (REV_239), destroying the remaining enemy minion");
            Core2026Proof.Kill(g, shades[1]);
            Check(p.BoardZone.Count == 1 && Only(p, "REV_373").Zone == p.BoardZone,
                "the second Shade also casts the Shadow spell harmlessly when no enemies remain; Lady Darkvein survives");
        }
        {
            var g = NewGame(p1Hand:new[] { "REV_373" });
            var p = g.Player1;
            PlayHand(g, p, "REV_373");
            var shades = p.BoardZone.GetAll().Where(m => m.Card.Id == "REV_373t").ToArray();
            Check(shades.Length == 2 && shades.All(m => m.AppliedEnchantments?.All(e => e.Card.Id != "REV_373e") ?? true),
                "with no Shadow spell cast this game, the Shades gain no Dark Bidding Deathrattle");
            Core2026Proof.Kill(g, shades[0]);
            Check(shades[0].Zone == p.GraveyardZone && p.BoardZone.Count == 2,
                "Shades without a captured Shadow spell die normally without casting anything");
        }

        // REV_828 Kidnap: after the opponent plays a minion, stuff it in a 0/4 Sack; the Sack's Deathrattle returns it to its owner's hand.
        {
            var g = NewGame(p1Hand:new[] { "REV_828" });
            var p = g.Player1;
            SetDeck(p.Opponent, "CS2_008");
            PlayHand(g, p, "REV_828");
            Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == "REV_828", "Kidnap is armed as a Secret");
            Core2026Proof.End(g);
            PutInHand(p.Opponent, "CS2_182");
            Core2026Proof.PlayEntity(g, p.Opponent, InHand(p.Opponent, "CS2_182"));
            var sack = Only(p, "REV_828t");
            Check(sack.AttackDamage == 0 && sack.Health == 4,
                "Kidnap stuffs the played Yeti into a 0/4 Kidnapper's Sack on the Secret owner's board");
            Check(p.BoardZone.Count == 1 && p.Opponent.BoardZone.Count == 0,
                "the played Yeti leaves the battlefield while the Sack occupies the Rogue's board");
            Check(p.Opponent.GraveyardZone.Count == 0 && p.Opponent.HandZone.All(c => c.Card.Id != "CS2_182"),
                "the kidnapped Yeti did not die and is not in hand while the Sack holds it");
            Check(p.SecretZone.Count == 0, "Kidnap reveals and leaves the Secret zone");
            Check(sack.AppliedEnchantments?.Any(e => e.Card.Id == "REV_828e") == true,
                "the Sack carries REV_828e with the captured minion");
            Core2026Proof.Kill(g, sack);
            Check(p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 0, "the Sack dies and the battlefield is empty");
            Check(p.Opponent.HandZone.Count(c => c.Card.Id == "CS2_182") == 1,
                "the kidnapped Yeti returns to its owner's hand when the Sack dies");
            Check(p.HandZone.Count == 0, "the Rogue does not keep the kidnapped minion in hand");
        }
        Console.WriteLine("PASS REV_373 REV_828");
    }

    // ---------------------------------------------------------------- round 17: second increment (Huntsman Altimor)

    private static void RoundSeventeenPartTwo()
    {
        // REV_353 Huntsman Altimor: two-stage Infuse (4 then 8 total deaths) summons 1, 2 or all 3 Gargon Companions.
        string[] companionIds = { "REV_353t3", "REV_353t4", "REV_353t5" };
        {
            var g = NewGame(p1Hand: new[] { "REV_353" });
            var p = g.Player1;
            PlayHand(g, p, "REV_353");
            var altimor = Only(p, "REV_353");
            var companions = p.BoardZone.GetAll().Where(m => companionIds.Contains(m.Card.Id)).ToArray();
            Check(altimor.Health == 4 && altimor.AttackDamage == (companions.Length == 1 && companions[0].Card.Id == "REV_353t4" ? 6 : 5),
                "Huntsman Altimor enters as a 5/4 (6 Attack while Barghast's aura applies)");
            Check(companions.Length == 1 && p.BoardZone.Count == 2,
                "base Altimor summons a single Gargon Companion");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_353" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_353").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "REV_353 starts at printed first Infuse (4)");
            for (int i = 0; i < 4; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "REV_353t" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4,
                "four friendly deaths infuse Altimor into the two-Companion token, which begins its own Infuse (4)");
            PlayHand(g, p, "REV_353t");
            var companions = p.BoardZone.GetAll().Where(m => companionIds.Contains(m.Card.Id)).ToArray();
            Check(companions.Length == 2 && companions.Select(m => m.Card.Id).Distinct().Count() == 2,
                "first infusion summons two distinct Gargon Companions");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_353" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_353").Id];
            for (int i = 0; i < 4; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "REV_353t", "four deaths produce the first infused token");
            for (int i = 0; i < 3; i++)
            {
                Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
                held = (IPlayable)g.IdEntityDic[held.Id];
            }
            Check(held.Card.Id == "REV_353t" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
                "the second-stage token counts down to Infuse (1) after seven total friendly deaths");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231"));
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "REV_353t2", "eighth total friendly death completes the second Infuse into REV_353t2");
            PlayHand(g, p, "REV_353t2");
            var companions = p.BoardZone.GetAll().Where(m => companionIds.Contains(m.Card.Id)).ToArray();
            Check(companions.Length == 3 && companions.Select(m => m.Card.Id).OrderBy(x => x)
                .SequenceEqual(new[] { "REV_353t3", "REV_353t4", "REV_353t5" }),
                "second infusion summons all three Gargon Companions: Hecutis, Barghast and Margore");
            var hecutis = Only(p, "REV_353t3");
            var barghast = Only(p, "REV_353t4");
            var margore = Only(p, "REV_353t5");
            var altimor = Only(p, "REV_353t2");
            Check(barghast.AttackDamage == 2 && barghast.Health == 4 && barghast.IsRace(Race.BEAST),
                "Barghast is a 2/4 Beast");
            Check(margore.Health == 2 && margore.IsRace(Race.BEAST) && margore.HasCharge && !margore.IsExhausted,
                "Margore is a 4/2 Beast with Charge and can attack immediately");
            Check(hecutis.Health == 4 && hecutis.IsRace(Race.BEAST) && hecutis.HasTaunt,
                "Hecutis is a 4/4 Taunt Beast");
            Check(hecutis.AttackDamage == 5 && margore.AttackDamage == 5 && altimor.AttackDamage == 6,
                "Barghast's aura gives other friendly minions +1 Attack (Hecutis 4->5, Margore 4->5, Altimor 5->6)");
            Check(barghast.AttackDamage == 2, "Barghast does not buff itself");
        }
        Console.WriteLine("PASS REV_353 REV_353t REV_353t2 REV_353t3 REV_353t4 REV_353t5");
    }

    // ---------------------------------------------------------------- round 19 (Sinfueled Golem)

    private static void RoundNineteenCards()
    {
        // REV_843 Sinfueled Golem: Infuse (3) gains +X/+X where X is the summed Attack of the three infusing friendly minions.
        {
            var g = NewGame(p1Hand: new[] { "REV_843" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_843").Id];
            Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "REV_843 starts at printed Infuse (3)");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_172")); // 3-Attack Raptor
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "REV_843" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && held[GameTag.TAG_SCRIPT_DATA_NUM_2] == 3,
                "first infusing minion (3-Attack Raptor) advances the counter to 2 and records 3 Attack");
            PlayHand(g, p, "REV_843");
            var partial = Only(p, "REV_843");
            Check(partial.AttackDamage == 2 && partial.Health == 2,
                "a partially infused Golem played before the third death remains a plain 2/2 (no stats gained yet)");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_843" });
            var p = g.Player1;
            var held = (IPlayable)g.IdEntityDic[InHand(p, "REV_843").Id];
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_172")); // 3-Attack Raptor
            held = (IPlayable)g.IdEntityDic[held.Id];
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_182")); // 4-Attack Yeti
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "REV_843" && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && held[GameTag.TAG_SCRIPT_DATA_NUM_2] == 7,
                "two infusing minions (3 + 4 Attack) leave the counter at 1 with 7 Attack recorded");
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_231")); // 1-Attack Wisp
            held = (IPlayable)g.IdEntityDic[held.Id];
            Check(held.Card.Id == "REV_843t", "third friendly minion death infuses the Golem into REV_843t");
            PlayHand(g, p, "REV_843t");
            var golem = Only(p, "REV_843t");
            Check(golem.AttackDamage == 10 && golem.Health == 10,
                "infused Golem gains +8/+8 equal to the summed Attack of the infusing minions (3 + 4 + 1; 2/2 -> 10/10)");
            Check(golem.AppliedEnchantments?.Any(e => e.Card.Id == "REV_843e") == true,
                "the infused Golem carries the official REV_843e Animated stat enchant");
        }
        Console.WriteLine("PASS REV_843 REV_843t");
    }

    // ---------------------------------------------------------------- round 19: second increment (Decimator Olgra)

    private static void RoundNineteenPartTwo()
    {
        // REV_934 Decimator Olgra: gain +1/+1 per damaged minion (both boards), then attack every enemy in random order.
        {
            var g = NewGame(p1Hand: new[] { "REV_934" }, p1Board: new[] { "CS2_182" });
            var p = g.Player1;
            var friendly = Only(p, "CS2_182");
            friendly.TakeDamage(friendly, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(friendly.Damage == 1, "fixture: one damaged friendly minion (1-damage Yeti) and no enemy minions");
            PlayHand(g, p, "REV_934");
            var olgra = Only(p, "REV_934");
            Check(olgra.AttackDamage == 4 && olgra.Health == 8,
                "Olgra gains +1/+1 for the one damaged minion (3/7 -> 4/8)");
            Check(p.Opponent.Hero.Damage == 4, "Olgra then attacks the only enemy, the enemy hero, for 4 damage");
            Check(olgra.Zone == p.BoardZone && friendly.Damage == 1,
                "Olgra survives the hero attack and the damaged friendly minion is not attacked");
        }
        {
            var g = NewGame(p1Hand: new[] { "REV_934" }, p1Board: new[] { "CS2_182" }, p2Board: new[] { "CS2_182", "CS2_231" });
            var p = g.Player1;
            var own = Only(p, "CS2_182");
            var enemyYeti = p.Opponent.BoardZone.GetAll().Single(m => m.Card.Id == "CS2_182");
            var wisp = Only(p.Opponent, "CS2_231");
            own.TakeDamage(own, 1);
            enemyYeti.TakeDamage(enemyYeti, 2);
            g.DeathProcessingAndAuraUpdate();
            Check(own.Damage == 1 && enemyYeti.Damage == 2 && wisp.Damage == 0,
                "fixture: two damaged minions (friendly Yeti and enemy Yeti) plus an undamaged enemy Wisp");
            PlayHand(g, p, "REV_934");
            var olgra = Only(p, "REV_934");
            Check(p.Opponent.BoardZone.Count == 0 && enemyYeti.Zone == p.Opponent.GraveyardZone && wisp.Zone == p.Opponent.GraveyardZone,
                "Olgra attacks and kills both enemy minions (5 Attack versus a damaged 3-Health Yeti and a 1/1 Wisp)");
            Check(p.Opponent.Hero.Damage == 5, "Olgra also attacks the enemy hero for her 5 Attack");
            Check(olgra.Zone == p.BoardZone && olgra.AttackDamage == 5 && olgra.Health == 4,
                "Olgra gained +2/+2 (3/7 -> 5/9), took 4 + 1 retaliation from the two minions, and survives as a 5/4");
            Check(p.BoardZone.Count == 2 && own.Damage == 1 && own.Health == 4,
                "the damaged friendly Yeti remains untouched by Olgra's attacks");
        }
        Console.WriteLine("PASS REV_934");
    }

    // ---------------------------------------------------------------- round 20 (Vengeful Visage / Perjury)

    private static void RoundTwentyCards()
    {
        // REV_516 Vengeful Visage: after an enemy minion attacks your hero, summon a copy of it to attack the enemy hero.
        {
            var g = NewGame(p1Hand: new[] { "REV_516" }, p2Board: new[] { "CS2_182" });
            var p = g.Player1;
            PlayHand(g, p, "REV_516");
            Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == "REV_516", "Vengeful Visage is armed as a Secret");
            Core2026Proof.End(g);
            var attacker = Only(p.Opponent, "CS2_182");
            Core2026Proof.Attack(g, attacker, p.Hero);
            Check(p.Hero.Damage == 4, "the enemy Yeti attacked the Secret owner's hero for 4 damage");
            Check(p.SecretZone.Count == 0 && p.GraveyardZone.Any(c => c.Card.Id == "REV_516"),
                "Vengeful Visage reveals and moves to the graveyard after the hero is attacked");
            var copy = p.BoardZone.GetAll().SingleOrDefault(m => m.Card.Id == "CS2_182");
            Check(copy != null && copy.Controller == p && copy.AttackDamage == 4 && copy.Health == 5 && copy.Damage == 0,
                "Vengeful Visage summons a fresh 4/5 copy of the attacking Yeti on the Secret owner's board");
            Check(p.Opponent.Hero.Damage == 4, "the summoned copy attacks the enemy hero for 4 damage");
            Check(p.Opponent.BoardZone.Count == 1 && Only(p.Opponent, "CS2_182").Damage == 0,
                "the original attacker remains on the opponent's board, unharmed by the hero counterattack");
        }

        // MAW_018 Perjury: at the start of its owner's turn, Discover and cast a Secret from another class.
        {
            var g = NewGame(p1Hand: new[] { "MAW_018" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029");
            PlayHand(g, p, "MAW_018");
            Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == "MAW_018", "Perjury is armed as a Secret");
            Core2026Proof.End(g); // opponent's turn
            Check(p.Choice == null && p.SecretZone.Count == 1, "Perjury does not trigger during the opponent's turn");
            Core2026Proof.End(g); // owner's turn starts
            Check(p.Choice != null && p.Choice.Choices.Count == 3,
                "Perjury triggers at the start of its owner's turn and offers three Discover choices");
            var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offers.Select(c => c.Id).Distinct().Count() == 3
                && offers.All(c => c[GameTag.SECRET] == 1 && c.Type == CardType.SPELL && c.Collectible && c.Implemented
                    && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL),
                "Perjury offers three distinct implemented collectible Secrets from another class (not Rogue or Neutral)");
            Check(p.SecretZone.All(s => s.Card.Id != "MAW_018") && p.GraveyardZone.Any(c => c.Card.Id == "MAW_018"),
                "Perjury reveals itself as its Discover opens");
            var chosen = offers[0];
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(p.Choice == null, "choosing a Secret completes Perjury's Discover");
            Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == chosen.Id,
                "Perjury casts the chosen other-class Secret into its owner's Secret zone");
            Check(p.SecretZone[0].Card.Class == chosen.Class && chosen.Class != CardClass.ROGUE,
                "the cast Secret belongs to another class and stays armed for later");
            Check(p.GraveyardZone.Any(c => c.Card.Id == "MAW_018"), "Perjury remains consumed in the graveyard");
        }
        Console.WriteLine("PASS REV_516 MAW_018");
    }

    private static void WeaponAndCostAuras()
    {
        // REV_917 Carving Chisel: After your hero attacks, summon a random basic Totem.
        {
            var g = NewGame(p1Hand: new[] { "REV_917" });
            var p = g.Player1;
            PlayHand(g, p, "REV_917");
            var weapon = p.Hero.Weapon;
            Check(weapon != null && weapon.Card.Id == "REV_917" && weapon.AttackDamage == 1 && weapon.Durability == 3,
                "REV_917 equips a 1/3 weapon");
            // A minion attack must not trigger the weapon.
            var friendly = L.Minion(p, "CS2_182");
            var enemy = L.Minion(p.Opponent, "CS2_182");
            Core2026Proof.Attack(g, friendly, p.Opponent.Hero);
            Check(p.BoardZone.Count == 1, "REV_917 does not trigger from a minion attack");
            // Hero attack triggers one random basic Totem.
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with REV_917 accepted");
            Check(p.BoardZone.Count == 2, "REV_917 summons one basic Totem after the hero attacks");
            var totem = p.BoardZone.GetAll().Single(m => m.Id != friendly.Id);
            Check(Cards.BasicTotems.Any(t => t.Id == totem.Card.Id), "REV_917 summons a basic Totem: " + totem.Card.Id);
            Check(weapon.Durability == 2, "REV_917 lost one durability from the hero attack");
        }

        // MAW_029 Weapons Expert: buff equipped weapon +1/+1, otherwise draw a weapon.
        {
            var g = NewGame(p1Hand: new[] { "MAW_029", "REV_917" });
            var p = g.Player1;
            PlayHand(g, p, "REV_917");
            PlayHand(g, p, "MAW_029");
            var weapon = p.Hero.Weapon;
            Check(weapon != null && weapon.Card.Id == "REV_917" && weapon.AttackDamage == 2 && weapon.Durability == 4,
                "MAW_029 with a weapon gives it +1/+1 (1/3 -> 2/4)");
            Check(p.HandZone.All(c => c.Card.Id != "MAW_029") && p.BoardZone.Any(m => m.Card.Id == "MAW_029"), "MAW_029 buff branch resolves");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_029" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "REV_917", "CS2_172");
            PlayHand(g, p, "MAW_029");
            Check(p.Hero.Weapon == null, "MAW_029 without a weapon does not equip anything");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "REV_917",
                "MAW_029 without a weapon draws the only weapon in the deck");
        }
        {
            var g = NewGame(p1Hand: new[] { "MAW_029" });
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_172");
            PlayHand(g, p, "MAW_029");
            Check(p.Hero.Weapon == null && p.HandZone.Count == 0 && p.DeckZone.Count == 2,
                "MAW_029 with no weapon in the deck draws nothing and does not disturb the deck");
        }

        // REV_837 Muck Plumber: ALL minions cost (2) more.
        {
            var g = NewGame(p1Hand: new[] { "REV_837" }, p2Hand: new[] { "CS2_172", "CS2_008" });
            var p = g.Player1;
            PutInHand(p, "CS2_182");
            PutInHand(p, "CS2_029");
            var yeti = (Minion)InHand(p, "CS2_182");
            var fireball = InHand(p, "CS2_029");
            var raptor = InHand(p.Opponent, "CS2_172");
            var moonfire = InHand(p.Opponent, "CS2_008");
            Check(yeti.Cost == 4 && fireball.Cost == 4 && raptor.Cost == 2 && moonfire.Cost == 0, "Muck Plumber fixture base costs");
            PlayHand(g, p, "REV_837");
            Check(yeti.Cost == 6 && fireball.Cost == 4, "REV_837 raises friendly hand minion cost by 2, not spells");
            Check(raptor.Cost == 4 && moonfire.Cost == 0, "REV_837 raises opponent's hand minion cost by 2, not spells");
            Core2026Proof.Kill(g, Only(p, "REV_837"));
            Check(yeti.Cost == 4 && raptor.Cost == 2, "Muck Plumber's surcharge ends when it leaves play");
        }

        // REV_930 Crazed Wretch: Has +2 Attack and Charge while damaged.
        {
            var g = NewGame(p1Hand: new[] { "REV_930" });
            var p = g.Player1;
            PlayHand(g, p, "REV_930");
            var wretch = Only(p, "REV_930");
            Check(wretch.AttackDamage == 1 && !wretch.HasCharge, "REV_930 is a 1/4 without Charge while undamaged");
            Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == wretch.Id),
                "REV_930 cannot attack on the turn it was played while undamaged");
            wretch.TakeDamage(wretch, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(wretch.AttackDamage == 3 && wretch.HasCharge, "REV_930 gains +2 Attack and Charge while damaged");
            Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == wretch.Id),
                "REV_930 can attack immediately once damaged");
            wretch.TakeHeal(wretch, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(wretch.AttackDamage == 1 && !wretch.HasCharge, "REV_930 loses the bonus and Charge when healed to full");
        }

        // MAW_020 Scribbling Stenographer: Rush; costs (1) less for each card you played this turn.
        {
            var g = NewGame();
            var p = g.Player1;
            var stenographer = PutInHand(p, "MAW_020");
            Check(stenographer.Cost == 6 && stenographer is Minion m && m.IsRush, "MAW_020 starts at 6 mana with Rush");
            for (int i = 0; i < 2; i++)
            {
                var wisp = PutInHand(p, "CS2_231");
                Core2026Proof.PlayEntity(g, p, wisp);
            }
            Check(p.NumCardsPlayedThisTurn == 2 && stenographer.Cost == 4, "MAW_020 costs 4 after two cards played this turn");
            for (int i = 0; i < 4; i++)
            {
                var coin = PutInHand(p, "GAME_005");
                Core2026Proof.PlayEntity(g, p, coin);
            }
            Check(p.NumCardsPlayedThisTurn == 6 && stenographer.Cost == 0, "MAW_020 costs 0 after six cards played this turn");
        }
        Console.WriteLine("PASS REV_917 MAW_029 REV_837 REV_930 MAW_020");
    }
}
