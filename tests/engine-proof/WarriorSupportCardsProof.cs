using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Warrior sample-deck support batch:
//   无界空宇 (GDB_142, The Ceaseless Expanse) — dynamic cost from cards drawn/played/destroyed, Battlecry destroy all other minions.
//   自助大餐 (VAC_528, All You Can Eat) — draw three minions of different minion types from the actual deck.
//   无语的证人 (MAW_032, Tight-Lipped Witness) — the controller's Secrets can't be revealed (triggered).
internal static class WarriorSupportCardsProof
{
    private const string Expanse = "GDB_142";
    private const string AllYouCanEat = "VAC_528";
    private const string Witness = "MAW_032";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    private static Game NewGame(string[] p1Deck = null, string[] p2Deck = null, string[] p1Hand = null,
        string[] p2Hand = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.WARRIOR, CardClass p2Class = CardClass.MAGE, int seed = 29)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_120", 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = p1Hand,
            Player2StartingHand = p2Hand,
            Player1StartingBoard = p1Board,
            Player2StartingBoard = p2Board
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static int Events(Game game) => WildWarriorSupport.CeaselessExpanseEvents(game);
    private static int Cost(IPlayable card) => card.Cost;
    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);
    private static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
    }

    private static IPlayable PlayToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static Minion PutOnBoard(Controller c, string id)
    {
        var minion = (Minion)Entity.FromCard(c, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        c.BoardZone.Add(minion);
        return minion;
    }

    private static BoardObject PutLocation(Controller c, string id)
    {
        var location = (BoardObject)Entity.FromCard(c, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        c.BoardZone.Add(location);
        return location;
    }

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray())
            c.SetasideZone.Add(c.HandZone.Remove(card));
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10)
    {
        GiveMana(c, mana);
        var task = c.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null || t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "play card accepted: " + card.Card.Id);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static void Attack(Game game, Controller c, Minion attacker, ICharacter target) =>
        Check(game.Process(MinionAttackTask.Any(c, attacker, target)), "attack accepted: " + attacker.Card.Id);

    [GroupProof("warrior-support-cards")]
    internal static void Run()
    {
        RunCase(Registration, "registration");
        RunCase(CeaselessCostEvents, "GDB_142 draw/play/destroy cost");
        RunCase(CeaselessBattlecry, "GDB_142 battlecry");
        RunCase(CeaselessReducedPlayAndState, "GDB_142 reduced cost, snapshot and clone");
        RunCase(CeaselessDestroyScope, "GDB_142 burn, weapon, location and secret scope");
        RunCase(CeaselessOffboardDestroy, "GDB_142 Flik hand/deck destruction");
        RunCase(CeaselessCounteredSpell, "GDB_142 countered spell");
        RunCase(AllYouCanEatDifferentTypes, "VAC_528 distinct types");
        RunCase(AllYouCanEatEdgeCases, "VAC_528 multi-type, few types, empty deck, burn");
        RunCase(WitnessLocksOwnSecrets, "MAW_032 lock, silence and release");
        RunCase(WitnessScope, "MAW_032 ownership, death and secret destruction");
        Console.WriteLine("PASS warrior-support-cards: GDB_142 VAC_528 MAW_032 registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("warrior-support-cards/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        Card gdb = Cards.FromId(Expanse);
        Check(gdb != null && gdb.AssetId == 111914 && gdb.Id == Expanse, "GDB_142 dbf 111914 id match");
        Check(gdb.Implemented && gdb.ExcludeFromLegacyRandomPools && gdb.Collectible,
            "GDB_142 registered implemented, collectible and out of legacy random pools");
        Check(gdb.Type == CardType.MINION && gdb.Class == CardClass.NEUTRAL && gdb.Cost == 100
            && gdb.ATK == 10 && gdb.Health == 10 && gdb.Rarity == Rarity.LEGENDARY && gdb.Races.Count == 0,
            "GDB_142 neutral legendary 100-mana 10/10 minion with no minion type");
        Check(gdb.Power?.PowerTask is DestroyTask && gdb.Power?.Aura != null,
            "GDB_142 has the dynamic cost aura and the destroy-others battlecry");
        Check(WildCatalog.IsConstructed(Expanse), "GDB_142 admitted to Wild constructed");

        Card vac = Cards.FromId(AllYouCanEat);
        Check(vac != null && vac.AssetId == 106382 && vac.Id == AllYouCanEat, "VAC_528 dbf 106382 id match");
        Check(vac.Implemented && vac.ExcludeFromLegacyRandomPools && vac.Collectible,
            "VAC_528 registered implemented, collectible and out of legacy random pools");
        Check(vac.Type == CardType.SPELL && vac.Class == CardClass.WARRIOR && vac.Cost == 3 && vac.Rarity == Rarity.RARE,
            "VAC_528 3-mana Warrior rare spell");
        Check(vac.Power?.PowerTask != null && vac.Power.Aura == null && vac.Power.Trigger == null,
            "VAC_528 has its own untargeted spell task");
        Check(WildCatalog.IsConstructed(AllYouCanEat), "VAC_528 admitted to Wild constructed");

        Card witness = Cards.FromId(Witness);
        Check(witness != null && witness.AssetId == 79779 && witness.Id == Witness, "MAW_032 dbf 79779 id match");
        Check(witness.Implemented && witness.ExcludeFromLegacyRandomPools && witness.Collectible,
            "MAW_032 registered implemented, collectible and out of legacy random pools");
        Check(witness.Type == CardType.MINION && witness.Class == CardClass.NEUTRAL && witness.Cost == 3
            && witness.ATK == 2 && witness.Health == 5 && witness.Rarity == Rarity.EPIC && witness.IsRace(Race.UNDEAD),
            "MAW_032 neutral epic 3-mana 2/5 Undead minion");
        Check(WildCatalog.IsConstructed(Witness), "MAW_032 admitted to Wild constructed");
    }

    // ------------------------------------------------------------------ GDB_142

    private static void CeaselessCostEvents()
    {
        var game = NewGame(p1Hand: new[] { Expanse, "CS2_120", "CS2_029" }, p2Hand: new[] { "CS2_120", "CS2_182" },
            p1Deck: Repeat("CS2_182", 30), p2Deck: Repeat("CS2_120", 30));
        var p1 = game.Player1;
        var p2 = game.Player2;
        var expanse = InHand(p1, Expanse);

        // Opening hands are dealt, not drawn; only P1's first turn draw is an event so far.
        Check(Events(game) == 1, "opening hand is not a draw; first turn draw is one event: " + Events(game));
        Check(Cost(expanse) == 99, "GDB_142 starts at 100 minus the first turn draw: " + Cost(expanse));

        Generic.Draw(p1);
        Check(Events(game) == 2 && Cost(expanse) == 98, "own draw counts once: " + Events(game) + "/" + Cost(expanse));
        Generic.Draw(p2);
        Check(Events(game) == 3 && Cost(expanse) == 97, "opponent draw counts too: " + Events(game) + "/" + Cost(expanse));

        int before = Events(game);
        PlayCard(game, p1, InHand(p1, "CS2_120"));
        Check(Events(game) == before + 1 && Cost(expanse) == 100 - Events(game),
            "own played card counts once: " + (Events(game) - before));

        before = Events(game);
        EndTurn(game, p1);
        Check(Events(game) == before + 1, "opponent turn-start draw counts: " + (Events(game) - before));
        before = Events(game);
        PlayCard(game, p2, InHand(p2, "CS2_120"));
        Check(Events(game) == before + 1 && Cost(expanse) == 100 - Events(game),
            "opponent played card counts once: " + (Events(game) - before));

        before = Events(game);
        var ownMinion = p1.BoardZone.Single();
        ownMinion.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(Events(game) == before + 1 && !p1.BoardZone.Any() && ownMinion.Zone == p1.GraveyardZone,
            "a minion destroyed by an effect counts once: " + (Events(game) - before));

        before = Events(game);
        EndTurn(game, p2);
        Check(Events(game) == before + 1, "back to P1: another turn-start draw counts: " + (Events(game) - before));
        before = Events(game);
        var enemyMinion = p2.BoardZone.Single();
        PlayCard(game, p1, InHand(p1, "CS2_029"), enemyMinion);
        // The Fireball is one played card, the Yeti (4/5) dies to 6 damage: two events.
        Check(enemyMinion.Zone == p2.GraveyardZone && Events(game) == before + 2,
            "lethal spell damage: play + minion destroyed count twice total: " + (Events(game) - before));
        Check(Cost(InHand(p1, Expanse)) == 100 - Events(game), "cost stays 100 minus the live event count");
        Check(Events(game) == 10 && Cost(InHand(p1, Expanse)) == 90,
            "expected 10 events and cost 90: " + Events(game) + "/" + Cost(InHand(p1, Expanse)));
    }

    private static void CeaselessBattlecry()
    {
        var game = NewGame(p1Hand: new[] { Expanse, Expanse, "CS2_120" },
            p1Board: new[] { "CS2_120", "EX1_020" }, p2Board: new[] { "CS2_182", "CS2_231", "EX1_096" },
            p1Deck: Repeat("CS2_182", 20), p2Deck: Repeat("CS2_120", 20));
        var p1 = game.Player1;
        var p2 = game.Player2;
        var played = InHand(p1, Expanse);
        var copy = p1.HandZone.Last(c => c.Card.Id == Expanse && c.Id != played.Id);
        int before = Events(game);
        int cost = Cost(played);
        Check(cost == 99, "GDB_142 in hand costs 99 before playing: " + cost);

        PlayCard(game, p1, played, mana: 100);
        var onBoard = p1.BoardZone.Single();
        Check(onBoard.Card.Id == Expanse && onBoard.AttackDamage == 10 && onBoard.Health == 10 && onBoard.Damage == 0,
            "GDB_142 enters as an undamaged 10/10 and survives its own battlecry");
        Check(p1.UsedMana == cost, $"charges the reduced cost {cost}, not 100 (spent {p1.UsedMana})");
        Check(!p2.BoardZone.Any(), "all enemy minions destroyed");
        Check(p1.BoardZone.Count == 1, "own other minions destroyed, GDB_142 kept");
        Check(p1.GraveyardZone.Count(m => m.Card.Id == "CS2_120") == 1
            && p1.GraveyardZone.Any(m => m.Card.Id == "EX1_020" && m is Minion { HasDivineShield: true }),
            "friendly minions are destroyed; Divine Shield does not stop destroy");
        Check(p2.GraveyardZone.Any(m => m.Card.Id == "CS2_182") && p2.GraveyardZone.Any(m => m.Card.Id == "CS2_231")
            && p2.GraveyardZone.Any(m => m.Card.Id == "EX1_096") && p2.BoardZone.IsEmpty,
            "enemy Yeti, Wisp and Loot Hoarder are in the graveyard");
        // Event math: play (1) + five destroyed minions (5) + Loot Hoarder's deathrattle draw (1).
        Check(Events(game) == before + 7, "battlecry counts its play, five destroyed minions and the deathrattle draw: " + (Events(game) - before));
        Check(p2.HandZone.Count(c => c.Card.Id == "CS2_120") >= 1, "Loot Hoarder deathrattle drew a card");
        Check(copy.Zone == p1.HandZone && Cost(copy) == 100 - Events(game) && Cost(copy) == 92,
            "a surviving copy in hand tracks the post-battlecry count: " + Cost(copy));

        // No other minions: the battlecry is a no-op, GDB_142 stays and only its play counts.
        var empty = NewGame(p1Hand: new[] { Expanse });
        var e1 = empty.Player1;
        var lone = InHand(e1, Expanse);
        int loneBefore = Events(empty);
        PlayCard(empty, e1, lone, mana: 100);
        Check(e1.BoardZone.Single().Card.Id == Expanse && Events(empty) == loneBefore + 1,
            "empty board battlecry destroys nothing and counts only the play");
    }

    private static void CeaselessReducedPlayAndState()
    {
        // Reduced cost is charged exactly and the state survives snapshot/load and CloneExact, independently.
        var game = NewGame(p1Hand: new[] { Expanse, "CS2_120", "CS2_029", "CS2_120" }, p1Board: new[] { "CS2_120" },
            p2Board: new[] { "CS2_182", "CS2_120" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var expanse = InHand(p1, Expanse);

        Generic.Draw(p1);
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_120"));
        p2.BoardZone.First().Destroy();
        game.DeathProcessingAndAuraUpdate();
        int baseline = Events(game);
        Check(baseline == 4 && Cost(expanse) == 96, "draw, play and destroy combine: " + baseline + "/" + Cost(expanse));

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        Check(Events(restored) == baseline && Cost(InHand(restored.Player1, Expanse)) == 96,
            "snapshot restores counters and the discounted hand cost");
        Generic.Draw(restored.Player1);
        Check(Events(restored) == baseline + 1 && Cost(InHand(restored.Player1, Expanse)) == 95 && Events(game) == baseline,
            "restored game keeps counting after load without touching the original");

        var clone = game.CloneExact();
        Check(Events(clone) == baseline && Cost(InHand(clone.Player1, Expanse)) == 96,
            "CloneExact copies counters and hand cost");
        PlayCard(clone, clone.Player1, InHand(clone.Player1, "CS2_029"), clone.Player2.BoardZone.Single());
        Check(Events(clone) == baseline + 2 && Cost(InHand(clone.Player1, Expanse)) == 94,
            "clone advances independently: " + Events(clone) + "/" + Cost(InHand(clone.Player1, Expanse)));
        Check(Events(game) == baseline && Cost(expanse) == 96, "original is unchanged by the clone's play");

        // At one hundred events the cost floors at zero and playing it costs nothing.
        var floor = NewGame(p1Hand: new[] { Expanse }, p1Deck: Repeat("CS2_182", 60), p2Deck: Repeat("CS2_120", 60));
        var f1 = floor.Player1;
        var f2 = floor.Player2;
        var free = InHand(f1, Expanse);
        int target = 100 - Events(floor);
        for (int i = 0; i < target; i++) Generic.Draw(i % 2 == 0 ? f1 : f2);
        Check(Events(floor) == 100 && Cost(free) == 0, "100 events floor the cost at zero: " + Events(floor) + "/" + Cost(free));
        Generic.Draw(f1);
        Check(Events(floor) == 101 && Cost(free) == 0, "more events never push the cost below zero: " + Cost(free));
        PlayCard(floor, f1, free, mana: 0);
        Check(f1.UsedMana == 0 && f1.BoardZone.Single().Card.Id == Expanse, "a zero-cost GDB_142 charges zero mana");
    }

    private static void CeaselessDestroyScope()
    {
        // Weapon replacement destroys the old weapon; a destroyed location counts; a destroyed secret counts but a
        // revealed (triggered) secret does not; an overdrawn card is destroyed, not drawn.
        var game = NewGame(p1Hand: new[] { Expanse, "CS2_106", "CS2_106" }, p1Board: new[] { "CS2_120" },
            p2Hand: new[] { "CS2_120" }, p2Board: new[] { "CS2_182" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var expanse = InHand(p1, Expanse);
        int before = Events(game);

        PlayCard(game, p1, InHand(p1, "CS2_106"));
        Check(Events(game) == before + 1 && p1.Hero.Weapon?.Card.Id == "CS2_106", "first weapon: only the play counts");
        before = Events(game);
        PlayCard(game, p1, InHand(p1, "CS2_106"));
        Check(Events(game) == before + 2, "equipping over a weapon: play + destroyed old weapon: " + (Events(game) - before));
        Check(p1.GraveyardZone.Count(m => m.Card.Id == "CS2_106") == 1, "old weapon went to the graveyard");

        before = Events(game);
        var location = PutLocation(p1, "VAC_334");
        location.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(location.Zone == p1.GraveyardZone && Events(game) == before + 1, "a destroyed location counts once: " + (Events(game) - before));

        // Overdraw: a full hand burns the drawn card. Burn = destroyed only, never draw + destroy.
        while (p1.HandZone.Count < 10) PlayToHand(p1, "CS2_106");
        before = Events(game);
        int deckBefore = p1.DeckZone.Count;
        Generic.Draw(p1);
        Check(p1.DeckZone.Count == deckBefore - 1 && p1.GraveyardZone.Any(c => c.Card.Id == "CS2_182")
            && Events(game) == before + 1, "overdrawn card is destroyed once (not drawn): " + (Events(game) - before));
        Check(Cost(expanse) == 100 - Events(game), "burn counts toward GDB_142 exactly once");

        // Triggered secret: revealed, not destroyed -> no event, no discount change.
        var trap = NewGame(p1Hand: new[] { Expanse, "EX1_610" }, p2Board: new[] { "CS2_182" });
        var h = trap.Player1;
        var m = trap.Player2;
        var gdb = InHand(h, Expanse);
        PlayCard(trap, h, InHand(h, "EX1_610"));
        EndTurn(trap, h);
        int attackBefore = Events(trap);
        int hp = h.Hero.Health;
        Attack(trap, m, m.BoardZone.Single(), h.Hero);
        var revealed = h.GraveyardZone.Single(c => c.Card.Id == "EX1_610");
        Check(revealed[GameTag.REVEALED] == 1 && h.SecretZone.IsEmpty, "Explosive Trap revealed and left the secret zone");
        Check(h.Hero.Health == hp - 4 && m.BoardZone.Single().Damage == 2 && m.Hero.Damage == 2,
            "Explosive Trap resolved normally");
        Check(Events(trap) == attackBefore && Cost(gdb) == 100 - Events(trap),
            "a revealed Secret is not a destroyed card: " + (Events(trap) - attackBefore));

        // Destroyed Secret by Flare: the Secret never reveals, so it is a destroyed card.
        var flare = NewGame(p1Hand: new[] { Expanse, "EX1_610" }, p2Hand: new[] { "EX1_544" },
            p1Class: CardClass.HUNTER, p2Class: CardClass.HUNTER);
        var owner = flare.Player1;
        var enemy = flare.Player2;
        var ownerGdb = InHand(owner, Expanse);
        PlayCard(flare, owner, InHand(owner, "EX1_610"));
        EndTurn(flare, owner);
        int flareBefore = Events(flare);
        PlayCard(flare, enemy, InHand(enemy, "EX1_544"));
        Check(owner.SecretZone.IsEmpty && owner.GraveyardZone.Any(c => c.Card.Id == "EX1_610" && c[GameTag.REVEALED] == 0),
            "Flare destroyed the enemy Secret without revealing it");
        Check(Events(flare) == flareBefore + 3, "Flare play + destroyed enemy Secret + Flare's draw: " + (Events(flare) - flareBefore));
        Check(Cost(ownerGdb) == 100 - Events(flare), "destroyed Secret discounts GDB_142");
    }

    private static void CeaselessOffboardDestroy()
    {
        // Official note: cards destroyed in hand or deck (Flik Skyshiv) count for GDB_142. Flik also destroys the
        // targeted minion and its board copies through the normal death pipeline; all six events are counted once.
        var game = NewGame(p1Board: new[] { "CS2_182", "CS2_182" }, p2Hand: new[] { "DRG_037" }, p2Class: CardClass.ROGUE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        SetDeck(p1, "CS2_182", "CS2_182", "CS2_029", "CS2_120");
        PlayToHand(p1, "CS2_182");
        EndTurn(game, p1);
        int before = Events(game);
        PlayCard(game, p2, InHand(p2, "DRG_037"), p1.BoardZone.First());
        Check(p1.BoardZone.IsEmpty && p1.HandZone.All(c => c.Card.Id != "CS2_182")
            && p1.DeckZone.All(c => c.Card.Id != "CS2_182"), "Flik removed the Yeti, its board copies, hand copy and deck copies");
        Check(p1.GraveyardZone.Count(c => c.Card.Id == "CS2_182") == 5, "five Yeti cards are in the graveyard: "
            + p1.GraveyardZone.Count(c => c.Card.Id == "CS2_182"));
        Check(p2.BoardZone.Single().Card.Id == "DRG_037" && Events(game) == before + 6,
            "Flik play + five destroyed Yetis (two board, one hand, two deck): " + (Events(game) - before));
        var gdb = PlayToHand(p1, Expanse);
        Check(Cost(gdb) == 100 - Events(game), "off-board destruction is reflected on a freshly held GDB_142");
    }

    private static void CeaselessCounteredSpell()
    {
        var game = NewGame(p1Hand: new[] { Expanse, "CS2_029" }, p2Hand: new[] { "EX1_287" },
            p1Class: CardClass.WARRIOR, p2Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var gdb = InHand(p1, Expanse);
        EndTurn(game, p1);
        PlayCard(game, p2, InHand(p2, "EX1_287"));
        EndTurn(game, p2);
        int before = Events(game);
        int hp = p2.Hero.Health;
        PlayCard(game, p1, InHand(p1, "CS2_029"), p2.Hero);
        Check(p2.SecretZone.IsEmpty && p2.Hero.Health == hp, "Counterspell countered the Fireball");
        Check(Events(game) == before && Cost(gdb) == 100 - Events(game),
            "a Counterspelled spell is not counted as played (and is not destroyed): " + (Events(game) - before));
    }

    // ------------------------------------------------------------------ VAC_528

    private static void AllYouCanEatDifferentTypes()
    {
        var game = NewGame();
        var p1 = game.Player1;
        ClearHand(p1);
        SetDeck(p1, "CS2_120", "CS2_172", "CS2_120", "EX1_284", "EX1_284", "CS2_168",
            "CS2_029", "CS2_106", "CS2_182", "VAC_334");
        var spell = PlayToHand(p1, AllYouCanEat);
        int hp = p1.Hero.Health;
        int deckBefore = p1.DeckZone.Count;

        PlayCard(game, p1, spell);
        Check(spell.Zone == p1.GraveyardZone, "spell resolves to the graveyard");
        var drawn = p1.HandZone.ToArray();
        Check(drawn.Length == 3, "draws exactly three cards: " + drawn.Length);
        Check(drawn.All(c => c.Card.Type == CardType.MINION), "only minions are drawn");
        Check(p1.DeckZone.Count == deckBefore - 3, "three cards left the deck");
        string drawnIds = string.Join(",", drawn.Select(c => c.Card.Id));
        Check(drawn.Count(c => c.Card.Id is "CS2_120" or "CS2_172") == 1 && drawn.Count(c => c.Card.Id == "EX1_284") == 1
            && drawn.Count(c => c.Card.Id == "CS2_168") == 1, "one Beast, one Dragon and one Murloc: " + drawnIds);
        Check(drawn.All(c => c.Card.Id != "CS2_182" && c.Card.Id != "CS2_029" && c.Card.Id != "CS2_106" && c.Card.Id != "VAC_334"),
            "typeless minion, spell, weapon and location are never drawn: " + drawnIds);
        Check(p1.DeckZone.Count(c => c.Card.Id is "CS2_120" or "CS2_172") == 2 && p1.DeckZone.Count(c => c.Card.Id == "EX1_284") == 1
            && p1.DeckZone.Count(c => c.Card.Id == "CS2_168") == 0 && p1.DeckZone.Count(c => c.Card.Id == "CS2_029") == 1
            && p1.DeckZone.Count(c => c.Card.Id == "CS2_106") == 1 && p1.DeckZone.Count(c => c.Card.Id == "CS2_182") == 1
            && p1.DeckZone.Count(c => c.Card.Id == "VAC_334") == 1,
            "only one card of each type was taken; duplicates and non-minions remain in the deck: " + drawnIds);
        Check(p1.Hero.Health == hp && p1.HandZone.Count == 3, "no damage and no extra cards");
    }

    private static void AllYouCanEatEdgeCases()
    {
        // Multi-type: all-type minions can fill different types; three distinct entities are still drawn.
        var multi = NewGame();
        var m1 = multi.Player1;
        ClearHand(m1);
        SetDeck(m1, "NX2_050", "NX2_050", "CS2_120", "CS2_168");
        PlayCard(multi, m1, PlayToHand(m1, AllYouCanEat));
        var mDrawn = m1.HandZone.ToArray();
        Check(mDrawn.Length == 3 && mDrawn.Count(c => c.Card.Id == "NX2_050") == 2
            && mDrawn.Count(c => c.Card.Id is "CS2_120" or "CS2_168") == 1,
            "two all-type minions and one typed minion are drawn as three distinct cards: " + string.Join(",", mDrawn.Select(c => c.Card.Id)));

        // Fewer than three distinct types: draw what exists, no fatigue.
        var few = NewGame();
        var f1 = few.Player1;
        ClearHand(f1);
        SetDeck(f1, "CS2_120", "CS2_172", "CS2_168", "CS2_168", "CS2_168", "CS2_182", "CS2_029");
        int hp = f1.Hero.Health;
        PlayCard(few, f1, PlayToHand(f1, AllYouCanEat));
        var fDrawn = f1.HandZone.ToArray();
        Check(fDrawn.Length == 2 && fDrawn.Any(c => c.Card.Id is "CS2_120" or "CS2_172")
            && fDrawn.Any(c => c.Card.Id == "CS2_168") && f1.DeckZone.Count == 5 && f1.Hero.Health == hp,
            "two types draw exactly two (one Beast, one Murloc) without fatigue: " + string.Join(",", fDrawn.Select(c => c.Card.Id)));

        // One type only: one card.
        var one = NewGame();
        var o1 = one.Player1;
        ClearHand(o1);
        SetDeck(o1, "CS2_120", "CS2_172", "CS2_029");
        int oHp = o1.Hero.Health;
        PlayCard(one, o1, PlayToHand(o1, AllYouCanEat));
        Check(o1.HandZone.Count == 1 && o1.HandZone.Single().Card.Id is "CS2_120" or "CS2_172"
            && o1.DeckZone.Count == 2 && o1.Hero.Health == oHp, "one type draws exactly one without fatigue");

        // No eligible minions: nothing is drawn and no fatigue is taken.
        var none = NewGame();
        var n1 = none.Player1;
        ClearHand(n1);
        SetDeck(n1, "CS2_029", "CS2_106", "CS2_182", "VAC_334");
        int nHp = n1.Hero.Health;
        PlayCard(none, n1, PlayToHand(n1, AllYouCanEat));
        Check(n1.HandZone.IsEmpty && n1.DeckZone.Count == 4 && n1.Hero.Health == nHp,
            "typeless minions and non-minions are ignored: no draw and no fatigue");

        // Empty deck: nothing drawn, no fatigue.
        var empty = NewGame();
        var e1 = empty.Player1;
        ClearHand(e1);
        SetDeck(e1);
        int eHp = e1.Hero.Health;
        PlayCard(empty, e1, PlayToHand(e1, AllYouCanEat));
        Check(e1.HandZone.IsEmpty && e1.Hero.Health == eHp, "empty deck draws nothing and takes no fatigue");

        // Full hand: the first drawn card fills the last slot; the other two are burned by normal draw rules.
        var burn = NewGame();
        var b1 = burn.Player1;
        ClearHand(b1);
        SetDeck(b1, "CS2_120", "EX1_284", "CS2_168");
        for (int i = 0; i < 9; i++) PlayToHand(b1, "CS2_106");
        var burnSpell = PlayToHand(b1, AllYouCanEat);
        Check(b1.HandZone.Count == 10, "fixture hand starts full with the spell");
        PlayCard(burn, b1, burnSpell);
        var kept = b1.HandZone.Where(c => c.Card.Type == CardType.MINION).ToArray();
        var burned = b1.GraveyardZone.Where(c => c.Card.Type == CardType.MINION).ToArray();
        Check(b1.HandZone.IsFull && kept.Length == 1 && burned.Length == 2 && b1.DeckZone.IsEmpty,
            "one minion enters the last hand slot; the other two are burned: hand=" + kept.Length + " burned=" + burned.Length);
        Check(new[] { kept[0].Card.Id, burned[0].Card.Id, burned[1].Card.Id }.OrderBy(x => x)
            .SequenceEqual(new[] { "CS2_120", "CS2_168", "EX1_284" }.OrderBy(x => x)),
            "the three selected cards are still one Beast, one Dragon and one Murloc");

        // Summoned When Drawn: Illusory Greenwing (EDR_260t) leaves the hand to summon itself and draws a card.
        // It is still one of the three selected draws; the other two selected minions are drawn regardless.
        var topdeck = NewGame();
        var t1 = topdeck.Player1;
        ClearHand(t1);
        SetDeck(t1, "EDR_260t", "CS2_120", "CS2_168", "CS2_182", "CS2_029");
        PlayCard(topdeck, t1, PlayToHand(t1, AllYouCanEat));
        Check(t1.BoardZone.SingleOrDefault()?.Card.Id == "EDR_260t"
            && t1.BoardZone.Single().HasTaunt && t1.BoardZone.Single().Health == 5,
            "drawn Illusory Greenwing was summoned to the board as a 4/5 Taunt");
        Check(t1.HandZone.Any(c => c.Card.Id == "CS2_120") && t1.HandZone.Any(c => c.Card.Id == "CS2_168"),
            "the other two different-type minions were still drawn: " + string.Join(",", t1.HandZone.Select(c => c.Card.Id)));
        int drawnFromDeck = 5 - t1.DeckZone.Count;
        Check(drawnFromDeck >= 3 && t1.HandZone.Count + t1.BoardZone.Count == drawnFromDeck,
            "three selected draws (plus Illusory Greenwing's own draw) left the deck and reached hand or board: " + drawnFromDeck);
    }

    // ------------------------------------------------------------------ MAW_032

    private static void WitnessLocksOwnSecrets()
    {
        var game = NewGame(p1Hand: new[] { Witness, "EX1_610", "EX1_289" }, p2Board: new[] { "CS2_182", "CS2_120" },
            p1Class: CardClass.HUNTER, p2Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        var p2 = game.Player2;

        PlayCard(game, p1, InHand(p1, Witness));
        var witness = p1.BoardZone.Single(m => m.Card.Id == Witness);
        Check(witness.AttackDamage == 2 && witness.Health == 5 && !witness.IsSilenced, "witness enters as a 2/5");
        PlayCard(game, p1, InHand(p1, "EX1_610"));
        PlayCard(game, p1, InHand(p1, "EX1_289"));
        Check(p1.SecretZone.Count == 2, "Explosive Trap and Ice Barrier are armed");
        EndTurn(game, p1);

        var attacker = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var second = p2.BoardZone.Single(m => m.Card.Id == "CS2_120");
        int hp = p1.Hero.Health;
        int before = Events(game);
        Attack(game, p2, attacker, p1.Hero);
        Check(p1.Hero.Armor == 0 && p1.Hero.Health == hp - 4 && attacker.Damage == 0 && p2.Hero.Damage == 0,
            "while the witness lives both Secrets stay hidden: no trap damage and no Ice Barrier armor");
        Check(p1.SecretZone.Count == 2 && p1.SecretZone.All(s => s[GameTag.REVEALED] == 0),
            "locked Secrets remain armed and unrevealed");
        Check(Events(game) == before, "blocked Secrets do not trigger a destroyed-card event");
        Check(p1.SecretZone.All(s => s.IsExhausted == false), "locked Secrets are still armed for the opponent's turn");

        // Silencing the witness removes the lock; the next attacker reveals both Secrets.
        witness.Silence();
        game.AuraUpdate();
        int hp2 = p1.Hero.Health;
        int eventsBeforeRelease = Events(game);
        Attack(game, p2, second, p1.Hero);
        Check(p1.SecretZone.IsEmpty && p1.GraveyardZone.Count(c => c.Card.Id is "EX1_610" or "EX1_289" && c[GameTag.REVEALED] == 1) == 2,
            "after silence, the next attack reveals both Secrets");
        Check(p1.Hero.Armor == 6 && p2.Hero.Damage == 2 && second.Damage == 2 && attacker.Damage == 2 && p1.Hero.Health == hp2,
            "released Explosive Trap and Ice Barrier resolve: armor 8 then 2 combat damage, enemies take 2");
        Check(Events(game) == eventsBeforeRelease,
            "releasing Secrets is a reveal, not a destroyed-card event: " + (Events(game) - eventsBeforeRelease));

        // A silenced witness on board from the start does not lock.
        var silencedStart = NewGame(p1Hand: new[] { "EX1_610" }, p1Board: new[] { Witness }, p2Board: new[] { "CS2_182" },
            p1Class: CardClass.HUNTER, p2Class: CardClass.WARRIOR);
        var s1 = silencedStart.Player1;
        var s2 = silencedStart.Player2;
        s1.BoardZone.Single().Silence();
        silencedStart.AuraUpdate();
        PlayCard(silencedStart, s1, InHand(s1, "EX1_610"));
        EndTurn(silencedStart, s1);
        Attack(silencedStart, s2, s2.BoardZone.Single(), s1.Hero);
        Check(s1.SecretZone.IsEmpty && s2.Hero.Damage == 2 && s1.GraveyardZone.Single().Card.Id == "EX1_610",
            "a pre-silenced witness does not lock the Secret");
    }

    private static void WitnessScope()
    {
        // Death releases the lock, and the witness's own death is a destroyed-card event for GDB_142.
        var game = NewGame(p1Hand: new[] { "EX1_610" }, p1Board: new[] { Witness, Expanse }, p2Board: new[] { "CS2_182", "CS2_120" },
            p1Class: CardClass.HUNTER, p2Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var witness = p1.BoardZone.Single(m => m.Card.Id == Witness);
        var gdb = p1.BoardZone.Single(m => m.Card.Id == Expanse);
        PlayCard(game, p1, InHand(p1, "EX1_610"));
        EndTurn(game, p1);
        var first = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Attack(game, p2, first, p1.Hero);
        Check(p1.SecretZone.Count == 1 && first.Damage == 0 && p2.Hero.Damage == 0, "witness locks the first attack");
        int before = Events(game);
        witness.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(witness.Zone == p1.GraveyardZone && Events(game) == before + 1, "witness death is one destroyed-card event");
        Check(p1.BoardZone.Single().Card.Id == Expanse, "GDB_142 is still on the board");
        var second = p2.BoardZone.Single(m => m.Card.Id == "CS2_120");
        Attack(game, p2, second, p1.Hero);
        Check(p1.SecretZone.IsEmpty && p2.Hero.Damage == 2 && second.Damage == 2 && first.Damage == 2,
            "after the witness dies, Explosive Trap reveals and resolves");
        Check(Events(game) == before + 1, "the revealed Trap is not destroyed (the witness death is the only event)");

        // Ownership: an opponent's witness doesn't lock your Secrets; your witness doesn't protect the opponent's.
        var ownership = NewGame(p1Hand: new[] { "EX1_610" }, p1Board: new[] { "CS2_182" }, p2Board: new[] { Witness, "CS2_182" },
            p1Class: CardClass.HUNTER, p2Class: CardClass.WARRIOR);
        var o1 = ownership.Player1;
        var o2 = ownership.Player2;
        PlayCard(ownership, o1, InHand(o1, "EX1_610"));
        EndTurn(ownership, o1);
        var o2Attacker = o2.BoardZone.First(m => m.Card.Id == "CS2_182");
        Attack(ownership, o2, o2Attacker, o1.Hero);
        Check(o1.SecretZone.IsEmpty && o2.Hero.Damage == 2 && o2Attacker.Damage == 2 && o1.Hero.Health == 26,
            "the opponent's witness does not lock the attacker's own Secret");
        Check(o2.BoardZone.Any(m => m.Card.Id == Witness), "opponent's witness is still in play");

        var counter = NewGame(p1Hand: new[] { "CS2_029", Expanse }, p2Hand: new[] { "EX1_287" }, p1Board: new[] { Witness },
            p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE);
        var c1 = counter.Player1;
        var c2 = counter.Player2;
        EndTurn(counter, c1);
        PlayCard(counter, c2, InHand(c2, "EX1_287"));
        EndTurn(counter, c2);
        int beforeCounter = Events(counter);
        PlayCard(counter, c1, InHand(c1, "CS2_029"), c2.Hero);
        Check(c2.SecretZone.IsEmpty && c2.Hero.Health == 30, "the opponent's Counterspell still counters through our witness");
        Check(Events(counter) == beforeCounter, "the countered spell adds no event");

        // Destroying a Secret is not revealing it: Flare still destroys a locked Secret, and that destruction counts.
        var flare = NewGame(p1Hand: new[] { "EX1_610", Expanse }, p1Board: new[] { Witness }, p2Hand: new[] { "EX1_544" },
            p1Class: CardClass.HUNTER, p2Class: CardClass.HUNTER);
        var f1 = flare.Player1;
        var f2 = flare.Player2;
        PlayCard(flare, f1, InHand(f1, "EX1_610"));
        Check(f1.SecretZone.Count == 1, "secret armed while witness is in play");
        EndTurn(flare, f1);
        int beforeFlare = Events(flare);
        PlayCard(flare, f2, InHand(f2, "EX1_544"));
        Check(f1.SecretZone.IsEmpty && f1.GraveyardZone.Any(c => c.Card.Id == "EX1_610" && c[GameTag.REVEALED] == 0),
            "Flare destroys the locked Secret without revealing it");
        Check(Events(flare) == beforeFlare + 3, "Flare play + destroyed locked Secret + Flare's draw: " + (Events(flare) - beforeFlare));

        // Multiple witnesses do not stack into a lingering lock once all are gone.
        var stack = NewGame(p1Hand: new[] { "EX1_610" }, p1Board: new[] { Witness, Witness }, p2Board: new[] { "CS2_182", "CS2_120" },
            p1Class: CardClass.HUNTER, p2Class: CardClass.WARRIOR);
        var t1 = stack.Player1;
        var t2 = stack.Player2;
        PlayCard(stack, t1, InHand(t1, "EX1_610"));
        EndTurn(stack, t1);
        Attack(stack, t2, t2.BoardZone.First(m => m.Card.Id == "CS2_182"), t1.Hero);
        Check(t1.SecretZone.Count == 1, "two witnesses lock the first attack");
        foreach (var w in t1.BoardZone.Where(m => m.Card.Id == Witness).ToArray()) w.Destroy();
        stack.DeathProcessingAndAuraUpdate();
        Attack(stack, t2, t2.BoardZone.First(m => m.Card.Id == "CS2_120"), t1.Hero);
        Check(t1.SecretZone.IsEmpty && t2.Hero.Damage == 2, "removing all witnesses releases the Secret");
    }
}
