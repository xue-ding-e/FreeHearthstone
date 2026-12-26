using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

/// <summary>
/// Runtime proofs for WildWestTailBatch (Showdown in the Badlands tail): the last seven non-Excavate collectible
/// gaps — Prosthetic Hand, Deputization Aura, Howdyfin, Spirit of the Badlands + permanent Mirage, Mes'Adune the
/// Fractured + Fractured split actors, Shadestone Skulker + "Borrowed", Mismatched Fossils + "A 'New' Species!".
/// Every test drives the real engine on deterministic games; clone/snapshot continuation is exercised for each.
/// </summary>
internal static class WildWestTailProof
{
    private const int WildWest = 1892;
    private const string Yeti = "CS2_182";     // Chillwind Yeti 4/5
    private const string Boar = "CS2_171";     // Stonetusk Boar 1/1 Charge Beast
    private const string Croc = "CS2_120";     // River Crocolisk 2/3 Beast
    private const string Golem = "EX1_556";    // Harvest Golem 2/3 Mechanical (Deathrattle: 2/1 Damaged Golem)
    private const string UndeadHost = "REV_901"; // Dispossessed Soul 4/5 Undead (implemented by WildRevendrethBatch)
    private const string WaterElemental = "CS2_033"; // 4-mana 3/6 Elemental (no Battlecry, no target)
    private const string Axe = "CS2_106";      // Fiery War Axe 3/2 weapon
    private const string Reaper = "CS2_112";   // Arcanite Reaper 5/2 weapon

    // A Highlander (no duplicates) deck: the named starting cards plus distinct filler cards.
    private static readonly string[] Filler =
    {
        "CS2_023", "CS2_024", "CS2_025", "CS2_029", "CS2_032", "CS2_033", "CS2_037", "CS2_038", "CS2_039",
        "CS2_041", "CS2_042", "CS2_127", "CS2_142", "CS2_200", "CS2_171", "CS2_120", "EX1_556", "BOT_906"
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "wildwest-tail: " + message);

    private static Game NewGame(CardClass p1Class, CardClass p2Class = CardClass.MAGE, int seed = 37,
        string[] p1Deck = null, string[] p2Deck = null, bool clearHands = true)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat(Yeti, 30).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat(Yeti, 30).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            if (clearHands)
                foreach (var card in player.HandZone.ToArray())
                    player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        return game;
    }

    private static Game Highlander(CardClass p1Class, int seed = 37, params string[] extraDeck)
    {
        var deck = extraDeck.Concat(Filler).Distinct().ToArray();
        return NewGame(p1Class, seed: seed, p1Deck: deck);
    }

    private static bool IsDead(Minion m) => m == null || m.IsDead || m.ToBeDestroyed || m.Zone?.Type == Zone.GRAVEYARD;
    private static bool HasEnchant(IPlayable p, string id) => p?.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;
    private static int EnchantCount(IPlayable p, string id) => p?.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    private static PlayCardTask MagneticDropOption(Controller player, IPlayable token, Minion host) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == token.Id && t.Target == null
            && t.ZonePosition == host.ZonePosition);

    private static PlayCardTask Option(Controller player, IPlayable card, ICharacter target = null) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && (t.Target?.Id ?? 0) == (target?.Id ?? 0));

    private static void PlayCard(Game g, Controller p, IPlayable card, ICharacter target = null, int? mana = null)
    {
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        int cost = card.Cost;
        var task = Option(p, card, target);
        Check(task != null, "legal play option for " + card.Card.Id + " (cost=" + cost + ", hand=" + p.HandZone.Count
            + ", zone=" + card.Zone?.Type + ", opts=" + p.Options().Count + ", mana=" + p.BaseMana + "/" + p.RemainingMana + "/" + p.UsedMana
            + ", same=" + p.HandZone.Any(x => x.Id == card.Id) + ", tags=" + string.Join(",", card.AppliedEnchantments?.Select(e => e.Card.Id) ?? Enumerable.Empty<string>())
            + ", all=" + string.Join(";", p.Options().Select(t => t.PlayerTaskType + ":" + t.Source?.Card.Id + "#" + t.Source?.Id + "->" + (t.Target?.Card.Id ?? "-")))
            + ", cardId=" + card.Id + ", canPay=" + (p.RemainingMana >= card.Cost) + ", handIds=" + string.Join(",", p.HandZone.Select(x => x.Card.Id + "#" + x.Id)) + ")");
        Check(g.Process(task), "play accepted: " + card.Card.Id);
        if (mana.HasValue) Check(p.UsedMana == mana.Value, card.Card.Id + " paid " + mana.Value + " (used " + p.UsedMana + ")");
        Check(cost == mana.GetValueOrDefault(cost), card.Card.Id + " quoted cost equals paid cost");
    }

    private static IPlayable Play(Game g, Controller p, string id, ICharacter target = null)
    {
        var card = Add(p, id);
        PlayCard(g, p, card, target);
        return card;
    }

    private static void Pick(Game g, Controller c, int index)
    {
        Check(c.Choice != null && index >= 0 && index < c.Choice.Choices.Count, "choice with option " + index + " available");
        Check(g.Process(ChooseTask.Pick(c, c.Choice.Choices[index])), "choice pick accepted");
    }

    private static void End(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "end turn accepted");

    private static IPlayable HandCard(Controller c, string id) => c.HandZone.FirstOrDefault(p => p.Card.Id == id);
    private static Minion DeckMinion(Controller c, string id) => c.DeckZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == id);

    // Replace the deck contents deterministically: ids[0] is the top card (Generic.Draw draws the top).
    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var d in c.DeckZone.ToArray()) c.SetasideZone.Add(c.DeckZone.Remove(d));
        for (int i = 0; i < ids.Length; i++) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    internal static void Run()
    {
        RunCase(Registration, "registration, official data, Wild admission and out-of-Standard");
        RunCase(ProstheticHand, "DEEP_015 义肢假手 Magnetic+Reborn merge, Mech/Undead hosts, Beast rejection, Reborn, clone/snapshot");
        RunCase(DeputizationAura, "WW_341 警务光环 left-most +2 Attack/Lifesteal, switching, three-turn expiry, clone/snapshot");
        RunCase(Howdyfin, "WW_333 交际鱼人 hand below 3 fills random Murlocs, draws/discards/plays, clone/snapshot");
        RunCase(SpiritOfTheBadlands, "WW_337 荒芜之地的精魂 highlander permanent Mirage, recurring start-of-turn transform, clone/snapshot");
        RunCase(MesAdune, "WW_429 碎裂巨岩迈沙顿 draws an Elemental and splits Cost/Attack/Health into halves, clone/snapshot");
        RunCase(ShadestoneSkulker, "DEEP_012 影石潜伏者 takes weapon/stats, no destruction, returns exact weapon once, clone/snapshot");
        RunCase(MismatchedFossils, "DEEP_001 错位化石 two Discoveries, stat swap in hand, play swapped stats, pool and clone/snapshot");
        Console.WriteLine("PASS wildwest-tail: 7 WILD_WEST collectibles + 8 tokens/actors registered and behaviour proven (DEEP_015 DEEP_015e "
            + "WW_341 WW_341e WW_333 WW_337 WW_337t WW_337e WW_429 DEEP_012 DEEP_012e DEEP_001 DEEP_001e; WW_422e/WW_422e2 Fractured split actors)");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception e) { throw new Exception("FAIL wildwest-tail [" + name + "]: " + e.Message, e); }
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf)[]
        {
            ("DEEP_015", 104524), ("WW_341", 100195), ("WW_333", 100113), ("WW_337", 100124), ("WW_429", 101879),
            ("DEEP_012", 102250), ("DEEP_001", 102151)
        };
        foreach (var (id, dbf) in collectibles)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools
                && card.Collectible && (int)card.Set == WildWest, "registered collectible WILD_WEST card: " + id);
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                id + " is Wild-legal and Standard-illegal at 37.2");
        }
        var actors = new (string Id, int Dbf)[]
        {
            ("DEEP_015e", 104525), ("WW_341e", 101931), ("WW_337t", 101422), ("WW_337e", 101444), ("DEEP_012e", 102251),
            ("DEEP_001e", 104522), ("WW_422e", 101851), ("WW_422e2", 101852)
        };
        foreach (var (id, dbf) in actors)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools
                && !card.Collectible && (int)card.Set == WildWest, "non-collectible WILD_WEST token/actor available: " + id);
        }
        var hand = Cards.FromId("DEEP_015");
        Check(hand.Power?.PowerTask is MagneticTask && hand.Modular && hand[GameTag.MODULAR] == 1 && hand[GameTag.REBORN] == 1
            && hand[(GameTag)2859] == (int)Race.UNDEAD && hand[(GameTag)2787] == 104525 && hand[GameTag.MULTIPLE_CLASSES] == 17,
            "DEEP_015: MagneticTask, Reborn, tag 2859 Undead host race, actor dbf and dual-class mask");
        Check(Cards.FromId("DEEP_015e").Power.Enchant.Effects.Any(e => e.Tag == GameTag.REBORN && e.Value == 1),
            "DEEP_015e merge actor grants Reborn alongside script stats");
        Check(Cards.FromId("WW_341").Power.Aura != null && Cards.FromId("WW_341").Power.Trigger != null
            && Cards.FromId("WW_341e").Power.Enchant.Effects.Any(e => e.Tag == GameTag.ATK && e.Value == 2)
            && Cards.FromId("WW_341e").Power.Enchant.Effects.Any(e => e.Tag == GameTag.LIFESTEAL && e.Value == 1),
            "WW_341 timed Aura + Restless board Aura installed; WW_341e grants +2 Attack and Lifesteal");
        Check(Cards.FromId("WW_337t").Power.Trigger?.Type == TriggerType.TURN_START
            && Cards.FromId("WW_337e").Power?.RetainInHeldForm == true && Cards.FromId("WW_337e").CopyHandTrigger,
            "WW_337t hand trigger and WW_337e recurring held-form actor installed");
        Check(Cards.FromId("DEEP_001e").Power.Enchant != null && Cards.FromId("DEEP_001e").Power.Enchant.UseScriptTag,
            "DEEP_001e stat-swap actor uses script Attack/Health values");
        var fractured = Cards.FromId("WW_422e2");
        Check(Cards.FromId("WW_422e").ExpiresOnHandExit && Cards.FromId("WW_422e").Power != null
            && fractured.Power.Enchant != null && fractured.Power.Enchant.UseScriptTag,
            "WW_422e/WW_422e2 Fractured split actors configured for the WW_429 split");
    }

    // ---------------------------------------------------------------- DEEP_015 Prosthetic Hand

    private static void ProstheticHand()
    {
        // Standalone: 3-mana 3/1 with Reborn. Dies and returns as a 3/1 with Reborn spent.
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var p = g.Player1;
            var hand = Add(p, "DEEP_015");
            PlayCard(g, p, hand, mana: 3);
            var me = p.BoardZone.Single();
            Check(me.Card.Id == "DEEP_015" && me.AttackDamage == 3 && me.Health == 1 && me[GameTag.REBORN] == 1
                && p.UsedMana == 3 && hand == me && hand.Zone == p.BoardZone, "standalone DEEP_015 is a 3/1 with Reborn for 3 Mana (id="
                + me.Card.Id + " " + me.AttackDamage + "/" + me.Health + " reborn=" + me[GameTag.REBORN] + " used=" + p.UsedMana
                + " hand=" + hand.Zone?.Type + " board=" + p.BoardZone.Count + " enchant=" + string.Join(",", me.AppliedEnchantments?.Select(e => e.Card.Id) ?? Enumerable.Empty<string>()) + ")");
            Kill(g, me);
            var reborn = p.BoardZone.SingleOrDefault();
            Check(reborn != null && reborn.Card.Id == "DEEP_015" && reborn.AttackDamage == 3 && reborn.Health == 1
                && reborn[GameTag.HAS_BEEN_REBORN] == 1 && reborn[GameTag.REBORN] == 0,
                "standalone DEEP_015 Reborn returns a fresh 3/1 with Reborn spent");
            Kill(g, reborn);
            Check(p.BoardZone.Count == 0, "Reborn copy is not reborn a second time");
        }

        // Mech host: attach allowed, +3/+1 and Reborn carried; merged host really is reborn as a 1-Health copy.
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var p = g.Player1;
            var host = Summon(p, Golem); // 2/3 Mech
            var token = Add(p, "DEEP_015");
            var drop = MagneticDropOption(p, token, host);
            Check(drop != null && g.Process(drop), "DEEP_015 can be magnetized onto a Mech");
            Check(token.Zone == p.SetasideZone && host.AttackDamage == 5 && host.Health == 4 && HasEnchant(host, "DEEP_015e")
                && host[GameTag.REBORN] == 1 && EnchantCount(host, "DEEP_015e") == 1,
                "Mech host gets +3/+1, the DEEP_015e actor and Reborn (2/3 -> 5/4)");
            var branches = new List<(string Label, Game Copy)>
            {
                ("original", g), ("CloneExact", g.CloneExact(true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
            };
            foreach (var (label, copy) in branches)
            {
                var cp = copy.Player1;
                var chost = cp.BoardZone.Single(m => m.Card.Id == Golem);
                Check(chost.AttackDamage == 5 && chost.Health == 4 && chost[GameTag.REBORN] == 1 && HasEnchant(chost, "DEEP_015e"),
                    label + ": merged host keeps stats, actor and Reborn");
                Kill(copy, chost);
                var back = cp.BoardZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == Golem && m[GameTag.HAS_BEEN_REBORN] == 1);
                Check(back != null && back.AttackDamage == 2 && back.Health == 1 && !HasEnchant(back, "DEEP_015e")
                    && cp.BoardZone.Any(m => m.Card.Id == "skele21"), label + ": merged Reborn host returns as a fresh 1-Health Harvest Golem (plus its Damaged Golem); board="
                    + string.Join(",", cp.BoardZone.Select(m => m.Card.Id + ":" + m.AttackDamage + "/" + m.Health + ":reborn" + m[GameTag.HAS_BEEN_REBORN])));
            }
        }

        // Undead host: allowed by tag 2859 = 11; +3/+1 and Reborn carried.
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var p = g.Player1;
            var undead = Summon(p, UndeadHost); // 4/5 Undead
            Check(undead.Card.IsRace(Race.UNDEAD) && !undead.Card.IsRace(Race.MECHANICAL), "fixture: REV_901 is an Undead");
            var token = Add(p, "DEEP_015");
            var drop = MagneticDropOption(p, token, undead);
            Check(drop != null && g.Process(drop), "DEEP_015 can be magnetized onto an Undead");
            Check(token.Zone == p.SetasideZone && undead.AttackDamage == 7 && undead.Health == 6 && HasEnchant(undead, "DEEP_015e")
                && undead[GameTag.REBORN] == 1, "Undead host gets +3/+1, the DEEP_015e actor and Reborn (4/5 -> 7/6)");
            Kill(g, undead);
            var back = p.BoardZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == UndeadHost && m[GameTag.HAS_BEEN_REBORN] == 1);
            Check(back != null && back.AttackDamage == 4 && back.Health == 1, "merged Undead host is reborn as a fresh 1-Health copy");
        }

        // Beast and plain hosts are rejected. On a non-full board dropping the Hand in front of a Beast plays it
        // standalone without touching the Beast; on a full board only true Mech/Undead host slots offer a drop.
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var p = g.Player1;
            var beast = Summon(p, Croc); // 2/3 Beast at slot 0
            var yeti = Summon(p, Yeti);  // plain 4/5 at slot 1
            var token = Add(p, "DEEP_015");
            var drop = p.Options().OfType<PlayCardTask>().FirstOrDefault(t => t.Source?.Id == token.Id && t.ZonePosition == 0);
            Check(drop != null && g.Process(drop), "DEEP_015 can still be played standalone in front of a Beast");
            Check(token.Zone == p.BoardZone && token.Card.Id == "DEEP_015" && ((Minion)token).AttackDamage == 3 && ((Minion)token).Health == 1
                && beast.ZonePosition == 1 && beast.AttackDamage == 2 && beast.Health == 3 && !HasEnchant(beast, "DEEP_015e")
                && yeti.AttackDamage == 4 && !HasEnchant(yeti, "DEEP_015e"),
                "dropping DEEP_015 in front of a Beast or a race-less minion does not magnetize: it is a standalone 3/1 and hosts are unchanged");

            var g2 = NewGame(CardClass.DEATHKNIGHT);
            var p2 = g2.Player1;
            Summon(p2, Croc); Summon(p2, Yeti);
            for (int i = 0; i < 5; i++) Summon(p2, Boar);
            var token2 = Add(p2, "DEEP_015");
            Check(p2.BoardZone.IsFull, "fixture: full board of Beast/plain minions");
            Check(!p2.Options().OfType<PlayCardTask>().Any(t => t.Source?.Id == token2.Id),
                "on a full board with no Mech/Undead host DEEP_015 has no play option at all");

            var g3 = NewGame(CardClass.DEATHKNIGHT);
            var p3 = g3.Player1;
            var mech3 = Summon(p3, Golem);
            for (int i = 0; i < 6; i++) Summon(p3, Boar);
            var token3 = Add(p3, "DEEP_015");
            var mechDrops = p3.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == token3.Id).ToArray();
            Check(mechDrops.Length == 1 && mechDrops[0].ZonePosition == mech3.ZonePosition && g3.Process(mechDrops[0])
                && token3.Zone == p3.SetasideZone && mech3.AttackDamage == 5 && mech3.Health == 4 && mech3[GameTag.REBORN] == 1,
                "full board with one Mech: the only drop is onto that Mech, which merges and gains Reborn");

            var g4 = NewGame(CardClass.DEATHKNIGHT);
            var p4 = g4.Player1;
            var undead4 = Summon(p4, UndeadHost);
            for (int i = 0; i < 6; i++) Summon(p4, Boar);
            var token4 = Add(p4, "DEEP_015");
            var undeadDrops = p4.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == token4.Id).ToArray();
            Check(undeadDrops.Length == 1 && undeadDrops[0].ZonePosition == undead4.ZonePosition && g4.Process(undeadDrops[0])
                && token4.Zone == p4.SetasideZone && undead4.AttackDamage == 7 && undead4.Health == 6 && undead4[GameTag.REBORN] == 1,
                "full board with one Undead: the only drop is onto that Undead, which merges and gains Reborn");

            var g5 = NewGame(CardClass.DEATHKNIGHT);
            var p5 = g5.Player1;
            var mech5 = Summon(p5, Golem);
            Summon(p5, UndeadHost);
            for (int i = 0; i < 5; i++) Summon(p5, Boar);
            var control = Add(p5, "TTN_700"); // Containment Unit: Magnetic Mech without tag 2859
            var controlDrops = p5.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == control.Id).ToArray();
            Check(controlDrops.Length == 1 && controlDrops[0].ZonePosition == mech5.ZonePosition,
                "control: a Magnetic minion without tag 2859 on a full board with a Mech and an Undead only offers the Mech slot");
        }
    }

    // ---------------------------------------------------------------- WW_341 Deputization Aura

    private static void DeputizationAura()
    {
        var g = Highlander(CardClass.PALADIN);
        var p = g.Player1;
        var croc = Summon(p, Croc);   // 2/3 left-most
        var boar = Summon(p, Boar);   // 1/1 second
        var spell = Add(p, "WW_341");
        PlayCard(g, p, spell, mana: 3);
        var actor = p.SecretZone.Auras.SingleOrDefault();
        Check(actor != null && actor.Card.Id == "WW_341" && AuraSpellRules.IsActive(actor) && spell.Zone == p.SecretZone,
            "WW_341 installs as an active timed Aura in the shared slot area");
        Check(actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3 && AuraSpellRules.Remaining(actor) == 3, "the displayed duration starts at 3");
        Check(croc.AttackDamage == 4 && croc.Health == 3 && croc.HasLifeSteal && HasEnchant(croc, "WW_341e"),
            "left-most minion gets +2 Attack and Lifesteal from WW_341e (2/3 -> 4/3)");
        Check(boar.AttackDamage == 1 && !boar.HasLifeSteal && !HasEnchant(boar, "WW_341e"),
            "non-left-most minion is untouched");

        // The Aura follows the left-most position: killing the left-most minion moves it to the next one.
        Kill(g, croc);
        Check(boar.AttackDamage == 3 && boar.HasLifeSteal && HasEnchant(boar, "WW_341e") && EnchantCount(boar, "WW_341e") == 1,
            "when the left-most minion dies the Aura moves to the new left-most minion (1/1 -> 3/1 + Lifesteal)");
        Check(p.SecretZone.Auras.Count == 1, "the Aura itself stays active");

        // A minion summoned at the right stays untouched; a new minion placed at the left edge takes the Aura.
        var yeti = Summon(p, Yeti);
        Check(yeti.AttackDamage == 4 && !yeti.HasLifeSteal, "new right-side minion does not receive the Aura");
        var boar2 = (Minion)Entity.FromCard(p, Cards.FromId(Boar));
        Generic.SummonBlock(g, boar2, 0, null);
        g.DeathProcessingAndAuraUpdate();
        Check(boar2.AttackDamage == 3 && boar2.HasLifeSteal && HasEnchant(boar2, "WW_341e")
            && boar.AttackDamage == 1 && !boar.HasLifeSteal && !HasEnchant(boar, "WW_341e"),
            "a minion summoned to the left edge takes the Aura; the old left-most loses it");

        // Three owner turns: the first two end-of-turn ticks keep it, the third expires it.
        End(g); // p1 end: tick 1
        Check(AuraSpellRules.IsActive(actor) && AuraSpellRules.Remaining(actor) == 2 && actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2
            && boar2.AttackDamage == 3 && boar2.HasLifeSteal, "after the first owner turn end the Aura lasts 2 more turns");
        End(g); // p2 end: no tick
        Check(AuraSpellRules.Remaining(actor) == 2 && boar2.AttackDamage == 3, "enemy turn end does not consume the clock");
        End(g); // p1 end: tick 2
        Check(AuraSpellRules.IsActive(actor) && AuraSpellRules.Remaining(actor) == 1 && boar2.AttackDamage == 3, "after two owner turns the Aura still applies");
        End(g); // p2 end
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            var cactor = cp.SecretZone.Auras.SingleOrDefault(a => a.Card.Id == "WW_341");
            Check(cactor != null && AuraSpellRules.Remaining(cactor) == 1, label + ": clone/snapshot keeps the timed Aura at 1 remaining");
            var left = cp.BoardZone.FirstInteractable;
            Check(left != null && left.AttackDamage == 3 && left.HasLifeSteal && HasEnchant(left, "WW_341e"),
                label + ": cloned Aura still buffs the left-most minion");
            End(copy); // p1 third end: expires
            copy.AuraUpdate();
            Check(!cp.SecretZone.Auras.Any() && cactor.Zone == cp.GraveyardZone, label + ": the Aura expires at the third owner turn end");
            Check(left.AttackDamage == 1 && !left.HasLifeSteal && !HasEnchant(left, "WW_341e"),
                label + ": expiry removes +2 Attack and Lifesteal from the minion");
            End(copy); End(copy);
            Check(!cp.SecretZone.Auras.Any(), label + ": no Aura returns on later turns");
        }
    }

    // ---------------------------------------------------------------- WW_333 Howdyfin

    private static void CheckMurloc(IPlayable p, string context)
    {
        var c = p.Card;
        Check(c.Type == CardType.MINION && c.IsRace(Race.MURLOC) && c.Collectible && c.Implemented
            && Cards.IsFormatLegal(c, FormatType.FT_WILD) && c.Id != "WW_333",
            context + ": generated card is a Wild-legal implemented collectible Murloc other than Howdyfin (" + c.Id + ")");
        Check(p[GameTag.DISPLAYED_CREATOR] != 0, context + ": generated Murloc names Howdyfin as its creator");
    }

    private static void Howdyfin()
    {
        // Play Howdyfin as the third card: the hand drops to 2 and Howdyfin fills it back to 3 with one random Murloc.
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var yeti1 = Add(p, Yeti);
        var yeti2 = Add(p, Yeti);
        var fin = Add(p, "WW_333");
        Check(p.HandZone.Count == 3, "fixture: three cards in hand");
        PlayCard(g, p, fin, mana: 2);
        var me = p.BoardZone.Single();
        Check(me.Card.Id == "WW_333" && me.AttackDamage == 2 && me.Health == 3, "Howdyfin is a 2/3 for 2 Mana");
        Check(p.HandZone.Count == 3 && p.HandZone.Contains(yeti1) && p.HandZone.Contains(yeti2),
            "after playing Howdyfin the hand is back at 3 cards (hand=" + p.HandZone.Count + ": "
            + string.Join(",", p.HandZone.Select(x => x.Card.Id)) + ", board=" + string.Join(",", p.BoardZone.Select(x => x.Card.Id + ":" + x.Id + ":tag" + x[GameTag.TAG_SCRIPT_DATA_NUM_1])) + ")");
        var first = p.HandZone.First(c => c.Card.Id != Yeti);
        CheckMurloc(first, "play trigger");
        Check(first[GameTag.DISPLAYED_CREATOR] == me.Id, "the generated Murloc was created by this Howdyfin");

        // Playing another card from a 3-card hand triggers again and fills to 3.
        PlayCard(g, p, yeti1, mana: 4);
        Check(p.HandZone.Count == 3 && p.HandZone.Count(c => c.Card.IsRace(Race.MURLOC)) == 2,
            "playing another card with Howdyfin in play generates another Murloc back to 3 cards");
        CheckMurloc(p.HandZone.First(c => c.Card.IsRace(Race.MURLOC) && c.Id != first.Id), "second play trigger");

        // Drawing while the hand still has fewer than 3 cards also fills it back to 3 (1 -> 2 -> 3).
        while (p.HandZone.Count > 1) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
        Check(p.HandZone.Count == 1, "fixture: one card in hand");
        var drawn = Generic.Draw(p);
        Check(drawn != null && drawn.Zone == p.HandZone, "fixture: drew a card");
        Check(p.HandZone.Count == 3 && p.HandZone.Count(c => c.Card.IsRace(Race.MURLOC)) == 2,
            "a draw that leaves the hand below 3 triggers Howdyfin to fill it to 3 (1 -> 2 -> 3)");
        CheckMurloc(p.HandZone.Last(c => c.Card.IsRace(Race.MURLOC)), "draw trigger");

        // Dropping to an empty hand fills all the way to three Murlocs.
        while (p.HandZone.Count > 1) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
        Check(p.HandZone.Count == 1 && !p.DeckZone.IsEmpty, "fixture: hand holds one Murloc and the deck is non-empty");
        var only = p.HandZone[0];
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        Generic.DiscardBlock.Invoke(p, only);
        Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.IsRace(Race.MURLOC)), "discarding the only card fills the empty hand with three Murlocs");
        foreach (var m in p.HandZone) CheckMurloc(m, "discard fill");
        Check(g.Process(EndTurnTask.Any(p)) && p.HandZone.Count == 3, "no extra Murlocs at end of turn when the hand already holds 3");

        // Hand at 3 or more: no trigger (a draw to 4 leaves the hand at 4).
        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        var f2 = Add(p2, "WW_333");
        Add(p2, Yeti); Add(p2, Yeti);
        PlayCard(g2, p2, f2, mana: 2);
        Check(p2.HandZone.Count == 3 && p2.HandZone.Count(c => c.Card.IsRace(Race.MURLOC)) == 1,
            "Howdyfin played as the third card fills its own entry back to 3 with one Murloc");
        foreach (var m in p2.HandZone.ToArray()) p2.SetasideZone.Add(p2.HandZone.Remove(m));
        // Put four cards into hand directly through the normal hand phase (no trigger fires on mere hand entry).
        for (int i = 0; i < 4; i++) Generic.AddHandPhase.Invoke(p2, Entity.FromCard(p2, Cards.FromId(Yeti)));
        Check(p2.HandZone.Count == 4, "fixture: four cards in hand without any hand-count change below 3");
        var before = p2.HandZone.Count;
        var got = Generic.Draw(p2); // 4 -> 5
        Check(got != null && p2.HandZone.Count == before + 1 && p2.HandZone.All(c => c.Card.Id != "WW_333" && !c.Card.IsRace(Race.MURLOC)),
            "a draw while holding 4 cards does not trigger Howdyfin");

        // Clone/snapshot: a Howdyfin in play with 2 cards in hand survives exact clone and snapshot and still fills to 3.
        var g3 = NewGame(CardClass.MAGE);
        var p3 = g3.Player1;
        var f3 = Add(p3, "WW_333");
        Add(p3, Yeti);
        var probe = Add(p3, Yeti);
        PlayCard(g3, p3, f3, mana: 2);   // Howdyfin on board; hand [Yeti, Yeti] -> fills to 3
        PlayCard(g3, p3, probe, mana: 4); // hand: Howdyfin + Yeti -> plays Yeti, hand = 1 -> fills to 3
        Check(p3.HandZone.Count == 3 && p3.BoardZone.Any(m => m.Card.Id == "WW_333"), "fixture: Howdyfin on board and a filled hand");
        foreach (var m in p3.HandZone.Where(c => c.Card.IsRace(Race.MURLOC)).ToArray()) p3.SetasideZone.Add(p3.HandZone.Remove(m));
        while (p3.HandZone.Count > 1) p3.SetasideZone.Add(p3.HandZone.Remove(p3.HandZone[0]));
        Check(p3.HandZone.Count == 1 && p3.HandZone.All(c => !c.Card.IsRace(Race.MURLOC)), "fixture: one non-Murloc card in hand");
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g3), ("CloneExact", g3.CloneExact(true)), ("snapshot", Game.LoadSnapshot(g3.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            var finCopy = cp.BoardZone.FirstOrDefault(m => m.Card.Id == "WW_333");
            Check(finCopy != null && cp.HandZone.Count == 1, label + ": clone/snapshot keeps Howdyfin and the 1-card hand");
            var drawn2 = Generic.Draw(cp);
            Check(drawn2 != null && cp.HandZone.Count == 3 && cp.HandZone.Count(c => c.Card.IsRace(Race.MURLOC)) == 1,
                label + ": Howdyfin still fills the hand to 3 after clone/snapshot");
            CheckMurloc(cp.HandZone.First(c => c.Card.IsRace(Race.MURLOC)), label + " clone trigger");
        }
    }

    // ---------------------------------------------------------------- WW_337 Spirit of the Badlands

    private static void SpiritOfTheBadlands()
    {
        var g = Highlander(CardClass.PALADIN, 37, "WW_337", Yeti, Croc);
        var p = g.Player1;
        var spirit = Add(p, "WW_337");
        Check(p.StartedWithoutDuplicates, "fixture: Highlander deck flag set");
        PlayCard(g, p, spirit, mana: 3);
        var me = p.BoardZone.Single();
        Check(me.Card.Id == "WW_337" && me.Card.IsRace(Race.UNDEAD) && me.Card.IsRace(Race.BEAST) && me.AttackDamage == 3 && me.Health == 4,
            "Spirit of the Badlands is a 3/4 Undead Beast for 3 Mana");
        Check(p.HandZone.Count == 1, "Highlander Battlecry gets exactly one card");
        var mirageId = p.HandZone[0].Id;
        var mirage = p.HandZone[0];
        Check(mirage.Card.Id == "WW_337t" && mirage.Card.Type == CardType.SPELL && mirage.Cost == 0 && !mirage.Card.Collectible,
            "the permanent Mirage is the 0-cost non-collectible WW_337t token");
        Check(HasEnchant(mirage, "WW_337e") && EnchantCount(mirage, "WW_337e") == 1, "the Mirage carries the WW_337e recurring actor");

        // Start of the controller's next turn: transform in hand into a copy of a minion in the deck.
        End(g); End(g);
        var shifted = g.IdEntityDic[mirageId];
        Check(shifted.Zone == p.HandZone && shifted.Card.Type == CardType.MINION && shifted.Card.Id != "WW_337t",
            "at the start of the next turn the Mirage becomes a minion card and stays in hand");
        Check(p.DeckZone.Any(d => d.Card.Id == shifted.Card.Id), "the transformed card is a copy of a minion in the deck (" + shifted.Card.Id + ")");
        Check(HasEnchant(shifted, "WW_337e") && EnchantCount(shifted, "WW_337e") == 1, "the recurring actor survives the first transformation");
        var firstForm = shifted.Card.Id;

        // Next turn: shifts again, still in hand, same entity, still recurring, same actor count (no duplicate actors).
        End(g); End(g);
        var shiftedAgain = g.IdEntityDic[mirageId];
        Check(shiftedAgain.Zone == p.HandZone && shiftedAgain.Card.Type == CardType.MINION && shiftedAgain.Card.Id != "WW_337t"
            && p.DeckZone.Any(d => d.Card.Id == shiftedAgain.Card.Id) && HasEnchant(shiftedAgain, "WW_337e")
            && EnchantCount(shiftedAgain, "WW_337e") == 1,
            "the next turn transforms it again into a deck minion copy, still in hand with a single recurring actor (was " + firstForm + ", now " + shiftedAgain.Card.Id + ")");
        Check(p.HandZone.Count(c => HasEnchant(c, "WW_337e")) == 1 && p.HandZone.Any(c => c.Id == mirageId),
            "the Mirage never duplicates itself and stays a single held card (one recurring actor in hand)");

        // Clone/snapshot continuation: both keep one Mirage and shift it next turn.
        var branches = new List<(string Label, Game Copy)>
        {
            ("CloneExact", g.CloneExact(true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            var held = copy.IdEntityDic[mirageId];
            Check(held != null && held.Card.Type == CardType.MINION && HasEnchant(held, "WW_337e"), label + ": continues with the transformed Mirage in hand");
            int id = held.Id;
            End(copy); End(copy);
            var next = copy.IdEntityDic[id];
            Check(next.Zone == cp.HandZone && next.Card.Type == CardType.MINION && cp.DeckZone.Any(d => d.Card.Id == next.Card.Id)
                && HasEnchant(next, "WW_337e"), label + ": the Mirage shifts again after clone/snapshot");
        }
        // Playing the transformed copy removes the recurring actor with the card leaving hand; no Mirage remains behind.
        var gPlay = g.CloneExact(true);
        var pp = gPlay.Player1;
        var heldPlay = gPlay.IdEntityDic[mirageId];
        pp.BaseMana = 10; pp.UsedMana = 0; pp.TemporaryMana = 0;
        var playTask = pp.Options().OfType<PlayCardTask>().FirstOrDefault(t => t.Source?.Id == heldPlay.Id);
        Check(playTask != null && gPlay.Process(playTask), "the transformed minion copy can be played from hand");
        Check(pp.HandZone.All(c => c.Id != mirageId) && pp.BoardZone.Any(m => m.Card.Id == heldPlay.Card.Id && m.Id == mirageId),
            "playing the transformed copy puts it on the board");
        End(gPlay); End(gPlay);
        Check(!gPlay.IdEntityDic.Values.Any(p => p.Card?.Id == "WW_337t"), "after the copy is played no Mirage reappears");

        // Non-Highlander deck: no Mirage.
        var g2 = NewGame(CardClass.PALADIN, p1Deck: Enumerable.Repeat(Yeti, 30).ToArray());
        var p2 = g2.Player1;
        var s2 = Add(p2, "WW_337");
        Check(!p2.StartedWithoutDuplicates, "fixture: duplicate deck is not Highlander");
        PlayCard(g2, p2, s2, mana: 3);
        Check(p2.HandZone.Count == 0 && !g2.IdEntityDic.Values.Any(p => p.Card?.Id == "WW_337t"),
            "with duplicates in the starting deck the Battlecry gets no Mirage");
    }

    // ---------------------------------------------------------------- WW_429 Mes'Adune the Fractured

    private static void MesAdune()
    {
        // Draws a random Elemental from the deck (Water Elemental 4-mana 3/6) and splits Cost, Attack and Health.
        var g = NewGame(CardClass.MAGE, seed: 37);
        var p = g.Player1;
        SetDeck(p, Yeti, WaterElemental, Croc, Yeti, Yeti);
        var mes = Add(p, "WW_429");
        Check(p.DeckZone.Count == 5 && p.DeckZone.OfType<Minion>().Count(m => m.Card.IsRace(Race.ELEMENTAL)) == 1,
            "fixture: five-card deck with exactly one Elemental");
        PlayCard(g, p, mes, mana: 5);
        Check(p.BoardZone.Single().Card.Id == "WW_429" && p.BoardZone.Single().AttackDamage == 6 && p.BoardZone.Single().Health == 5,
            "Mes'Adune is a 6/5 Elemental for 5 Mana");
        Check(p.DeckZone.Count == 4 && !p.DeckZone.Any(d => d.Card.Id == WaterElemental), "the Elemental is drawn out of the deck");
        var halves = p.HandZone.ToArray();
        Check(halves.Length == 2 && halves.All(h => h.Card.Id == WaterElemental), "the drawn Elemental is split into exactly two Water Elemental halves in hand");
        Check(halves[0] != halves[1] && halves[0].Id != halves[1].Id, "the two halves are distinct card entities");
        int sumCost = halves.Sum(h => h.Cost), sumAtk = halves.Sum(h => h[GameTag.ATK]), sumHealth = halves.Sum(h => h[GameTag.HEALTH]);
        Check(sumCost == 4 && sumAtk == 3 && sumHealth == 6, "halves preserve the original totals: Cost " + sumCost + "/4, Attack " + sumAtk + "/3, Health " + sumHealth + "/6");
        foreach (var h in halves)
        {
            Check(h.Cost < 4 && h.Cost >= 1 && h[GameTag.ATK] < 3 && h[GameTag.ATK] >= 1 && h[GameTag.HEALTH] < 6 && h[GameTag.HEALTH] >= 1,
                "every half is strictly smaller than the original (Cost " + h.Cost + ", " + h[GameTag.ATK] + "/" + h[GameTag.HEALTH] + ")");
            Check(HasEnchant(h, "WW_422e") && HasEnchant(h, "WW_422e2"), "each half carries WW_422e (cost) and WW_422e2 (stats)");
            Check(((Minion)h).Damage == 0, "a half starts undamaged");
        }
        // Playing each half pays its halved Cost and puts its halved stats on the board.
        var firstHalf = halves[0];
        int halfCost = firstHalf.Cost, halfAtk = firstHalf[GameTag.ATK], halfHealth = firstHalf[GameTag.HEALTH];
        PlayCard(g, p, firstHalf, mana: halfCost);
        var onBoard = p.BoardZone.First(m => m.Id == firstHalf.Id);
        Check(onBoard.Card.Id == WaterElemental && onBoard.AttackDamage == halfAtk && onBoard.Health == halfHealth && onBoard.Damage == 0,
            "the played half enters the board with exactly its halved stats (" + halfAtk + "/" + halfHealth + "); board=" + onBoard.Card.Id + " "
            + onBoard.AttackDamage + "/" + onBoard.Health + " dmg=" + onBoard.Damage + " ench=" + string.Join(",", onBoard.AppliedEnchantments?.Select(e => e.Card.Id) ?? Enumerable.Empty<string>())
            + " nativeATK=" + onBoard[GameTag.ATK] + " nativeHP=" + onBoard[GameTag.HEALTH] + " cost=" + onBoard.Cost + " boardIds=" + string.Join(",", p.BoardZone.Select(m => m.Card.Id + "#" + m.Id)));
        var secondHalf = halves[1];
        int secondCost = secondHalf.Cost, secondAtk = secondHalf[GameTag.ATK], secondHealth = secondHalf[GameTag.HEALTH];
        PlayCard(g, p, secondHalf, mana: secondCost);
        var secondOnBoard = p.BoardZone.FirstOrDefault(m => m.Id == secondHalf.Id);
        Check(p.BoardZone.Count == 3 && secondOnBoard != null && secondOnBoard.Card.Id == WaterElemental && secondOnBoard.AttackDamage == secondAtk
            && secondOnBoard.Health == secondHealth, "the second half is playable for its halved Cost with its own halved stats");
        Check(halfAtk + secondAtk == 3 && halfHealth + secondHealth == 6 && halfCost + secondCost == 4,
            "the two played halves add up to the original 3/6 for 4 Mana");

        // Odd splits across seeds stay additive, non-negative and keep health >= 1 (and both halves get proper Cost).
        for (int seed = 1; seed <= 12; seed++)
        {
            var gs = NewGame(CardClass.MAGE, seed: seed);
            var ps = gs.Player1;
            SetDeck(ps, WaterElemental, Yeti, Yeti, Yeti);
            PlayCard(gs, ps, Add(ps, "WW_429"), mana: 5);
            var hs = ps.HandZone.ToArray();
            Check(hs.Length == 2 && hs.All(h => h.Card.Id == WaterElemental), "seed " + seed + ": split produces two halves");
            int c = hs.Sum(h => h.Cost), a = hs.Sum(h => h[GameTag.ATK]), hp = hs.Sum(h => h[GameTag.HEALTH]);
            Check(c == 4 && a == 3 && hp == 6 && hs.All(h => h.Cost >= 1 && h[GameTag.ATK] >= 1 && h[GameTag.HEALTH] >= 1),
                "seed " + seed + ": split totals preserved (" + c + "/" + a + "/" + hp + ")");
            Check(hs[0].Cost == 4 - hs[1].Cost, "seed " + seed + ": the two Cost halves are complementary");
        }

        // No Elemental in the deck: nothing is drawn or split.
        {
            var g2 = NewGame(CardClass.MAGE);
            var p2 = g2.Player1;
            SetDeck(p2, Enumerable.Repeat(Yeti, 10).ToArray());
            PlayCard(g2, p2, Add(p2, "WW_429"), mana: 5);
            Check(p2.HandZone.Count == 0 && p2.DeckZone.Count == 10 && p2.BoardZone.Count == 1,
                "with no Elemental in the deck the Battlecry draws and splits nothing");
        }

        // Clone/snapshot before the split: each continuation draws and splits the same Elemental.
        {
            var gc = NewGame(CardClass.MAGE, seed: 11);
            var pc = gc.Player1;
            SetDeck(pc, Yeti, WaterElemental, Yeti, Yeti);
            var ccard = Add(pc, "WW_429");
            foreach (var (label, copy) in new[] { ("CloneExact", gc.CloneExact(true)), ("snapshot", Game.LoadSnapshot(gc.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                var cardCopy = cp.HandZone.Single(x => x.Card.Id == "WW_429");
                Check(cardCopy.Id == ccard.Id, label + ": Mes'Adune is still in hand");
                PlayCard(copy, cp, cardCopy, mana: 5);
                var hs = cp.HandZone.ToArray();
                Check(hs.Length == 2 && hs.All(h => h.Card.Id == WaterElemental) && hs.Sum(h => h[GameTag.ATK]) == 3
                    && hs.Sum(h => h[GameTag.HEALTH]) == 6 && hs.Sum(h => h.Cost) == 4 && hs.All(h => HasEnchant(h, "WW_422e2")),
                    label + ": the Elemental is drawn and split after clone/snapshot");
            }
        }
    }

    // ---------------------------------------------------------------- DEEP_012 Shadestone Skulker

    private static void ShadestoneSkulker()
    {
        // Battlecry takes the equipped weapon (3/2 Axe, used once: 3/1 remaining): no destruction, gains 3 Attack/1 Health.
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var axe = Play(g, p, Axe) as Weapon;
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == Axe && p.Hero.Weapon.AttackDamage == 3 && p.Hero.Weapon.Durability == 2,
            "fixture: Fiery War Axe equipped as 3/2");
        // Swing once into the enemy hero: weapon drops to 1 Durability (Damage 1).
        var swing = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == p.Opponent.Hero.Id);
        Check(swing != null && g.Process(swing), "fixture: hero attacks with the Axe");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Damage == 1 && p.Hero.Weapon.Durability == 1, "fixture: weapon used once has 1 Durability left");
        var skulker = Add(p, "DEEP_012");
        int weaponId = p.Hero.Weapon.Id;
        PlayCard(g, p, skulker, mana: 1);
        var me = p.BoardZone.Single();
        Check(me.Card.Id == "DEEP_012" && me.Card.IsRace(Race.ELEMENTAL) && me[GameTag.RUSH] == 1, "Shadestone Skulker is a 1/1 Rush Elemental for 1 Mana");
        Check(p.Hero.Weapon == null && p.Hero.EquippedWeapon == 0, "Battlecry takes the weapon off the hero");
        Check(me.AttackDamage == 1 + 3 && me.Health == 1 + 1 && HasEnchant(me, "DEEP_012e"),
            "Skulker gains the weapon's current stats (+3/+1) through the Borrowed actor (1/1 -> 4/2)");
        var held = g.IdEntityDic[weaponId] as Weapon;
        Check(held != null && held.Card.Id == Axe && held.AttackDamage == 3 && held.Durability == 1 && held.Damage == 1,
            "the weapon still exists with its Attack, remaining Durability and damage intact");
        Check(p.GraveyardZone.All(x => x.Id != weaponId) && p.SetasideZone.All(x => x.Id != weaponId),
            "the taken weapon was not destroyed and is not loose in graveyard/setaside");
        Check(p.BoardZone.Count == 1, "the Skulker is on the board while holding the weapon");

        // Clone/snapshot while holding: each Deathrattle returns the same weapon with its stats and damage.
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            var cm = cp.BoardZone.Single(m => m.Card.Id == "DEEP_012");
            Check(cp.Hero.Weapon == null && cm.AttackDamage == 4 && cm.Health == 2 && HasEnchant(cm, "DEEP_012e"),
                label + ": clone/snapshot keeps the borrowed state (+3/+1, no weapon on hero)");
            Kill(copy, cm);
            var returned = cp.Hero.Weapon;
            Check(returned != null && returned.Id == weaponId && returned.Card.Id == Axe && returned.AttackDamage == 3
                && returned.Damage == 1 && returned.Durability == 1, label + ": Deathrattle re-equips the exact retained weapon (3/1 with 1 damage)");
            Check(cp.BoardZone.Count == 0 && cp.GraveyardZone.Any(x => x.Card.Id == "DEEP_012"), label + ": Skulker died giving the weapon back");
        }

        // The official 28.4.1 fix: a second Deathrattle activation on the same Skulker returns nothing (payload consumed).
        {
            var g2 = NewGame(CardClass.DEMONHUNTER);
            var p2 = g2.Player1;
            Play(g2, p2, Axe);
            var s2 = Add(p2, "DEEP_012");
            int wid = p2.Hero.Weapon.Id;
            PlayCard(g2, p2, s2, mana: 1);
            var m2 = p2.BoardZone.Single();
            Kill(g2, m2);
            Check(p2.Hero.Weapon != null && p2.Hero.Weapon.Id == wid, "the first Deathrattle gives the weapon back");
            // Equip a different weapon and re-run the dead Skulker's Deathrattle: it must not touch the new weapon.
            var reaper = Play(g2, p2, Reaper);
            Check(p2.Hero.Weapon != null && p2.Hero.Weapon.Card.Id == Reaper, "fixture: a second weapon is equipped after the return");
            m2.ActivateTask(PowerActivation.DEATHRATTLE);
            g2.ProcessTasks();
            Check(p2.Hero.Weapon != null && p2.Hero.Weapon.Card.Id == Reaper, "a repeated Deathrattle activation on the same Skulker returns no second weapon");
        }

        // No weapon: plain 1/1; dies without equipping anything. Returned weapon replaces a newly equipped one.
        {
            var g3 = NewGame(CardClass.DEMONHUNTER);
            var p3 = g3.Player1;
            var s3 = Add(p3, "DEEP_012");
            PlayCard(g3, p3, s3, mana: 1);
            var m3 = p3.BoardZone.Single();
            Check(m3.AttackDamage == 1 && m3.Health == 1 && !HasEnchant(m3, "DEEP_012e") && p3.Hero.Weapon == null,
                "with no weapon Shadestone Skulker is a plain 1/1 and gains nothing");
            Kill(g3, m3);
            Check(p3.Hero.Weapon == null && p3.BoardZone.Count == 0, "dying without a borrowed weapon equips nothing");
        }
        {
            var g4 = NewGame(CardClass.DEMONHUNTER);
            var p4 = g4.Player1;
            Play(g4, p4, Axe);
            int wid = p4.Hero.Weapon.Id;
            var s4 = Add(p4, "DEEP_012");
            PlayCard(g4, p4, s4, mana: 1);
            var m4 = p4.BoardZone.Single();
            Play(g4, p4, Reaper);
            Check(p4.Hero.Weapon != null && p4.Hero.Weapon.Card.Id == Reaper, "fixture: a new weapon is equipped while the old one is borrowed");
            Kill(g4, m4);
            Check(p4.Hero.Weapon != null && p4.Hero.Weapon.Id == wid && p4.Hero.Weapon.Card.Id == Axe && p4.Hero.Weapon.AttackDamage == 3,
                "the Deathrattle re-equips the borrowed weapon back over the newer weapon");
        }
    }

    // ---------------------------------------------------------------- DEEP_001 Mismatched Fossils

    private static bool AllowedDiscoverClass(Card c) =>
        c.Class == CardClass.NEUTRAL || CardClassRules.IsClassCard(c, CardClass.DEATHKNIGHT) || CardClassRules.IsClassCard(c, CardClass.HUNTER);

    private static void CheckOffers(Game g, Controller c, Race race, out Card[] offers)
    {
        Check(c.Choice != null && c.Choice.Choices.Count == 3, "Discover offers exactly three cards");
        offers = c.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        foreach (var card in offers)
            Check(card.Type == CardType.MINION && card.IsRace(race) && card.Collectible && card.Implemented
                && AllowedDiscoverClass(card) && Cards.IsFormatLegal(card, FormatType.FT_WILD),
                "Discover offer is a Wild-legal Neutral/DeathKnight/Hunter " + race + " minion (" + card.Id + ")");
        Check(offers.Select(x => x.Id).Distinct().Count() == offers.Length, "Discover offers are distinct");
    }

    private static void MismatchedFossils()
    {
        // Two sequential Discoveries (Beast, then Undead) and a stat swap on the two chosen hand cards.
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var spell = Add(p, "DEEP_001");
        Check(p.HandZone.Count == 1, "fixture: one spell in hand");
        PlayCard(g, p, spell, mana: 3);
        Check(p.UsedMana == 3, "Mismatched Fossils is a 3-mana spell");
        CheckOffers(g, p, Race.BEAST, out var beastOffers);
        int beastIndex = 0;
        for (int i = 0; i < beastOffers.Length; i++)
            if (beastOffers[i].ATK != beastOffers[(i + 1) % beastOffers.Length].ATK || beastOffers[i].Health != beastOffers[(i + 1) % beastOffers.Length].Health) { beastIndex = i; break; }
        int beastId = p.Choice.Choices[beastIndex];
        var beastCard = beastOffers[beastIndex];
        Pick(g, p, beastIndex);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == beastId && p.HandZone[0].Card.Id == beastCard.Id && p.HandZone[0].Zone == p.HandZone,
            "the chosen Beast enters the hand");
        Check(p.Choice != null, "the second Discover opens after the Beast is chosen");
        CheckOffers(g, p, Race.UNDEAD, out var undeadOffers);
        int undeadIndex = 0;
        for (int i = 0; i < undeadOffers.Length; i++)
        {
            var card = undeadOffers[i];
            if (card.ATK != beastCard.ATK || card.Health != beastCard.Health) { undeadIndex = i; break; }
        }
        int undeadId = p.Choice.Choices[undeadIndex];
        var undeadCard = undeadOffers[undeadIndex];
        int beastAtk = beastCard.ATK, beastHealth = beastCard.Health;
        int undeadAtk = undeadCard.ATK, undeadHealth = undeadCard.Health;
        Pick(g, p, undeadIndex);
        Check(p.HandZone.Count == 2 && p.Choice == null, "the chosen Undead enters the hand and no further Discover remains");
        var beast = p.HandZone.First(x => x.Id == beastId);
        var undead = p.HandZone.First(x => x.Id == undeadId);
        Check(beast.Card.ATK == beastAtk && beast.Card.Health == beastHealth && undead.Card.ATK == undeadAtk && undead.Card.Health == undeadHealth,
            "the printed definitions are untouched; only the hand instances change");
        Check(beast[GameTag.ATK] == undeadAtk && beast[GameTag.HEALTH] == undeadHealth,
            "the chosen Beast now has the Undead's stats (" + beast[GameTag.ATK] + "/" + beast[GameTag.HEALTH] + " expected " + undeadAtk + "/" + undeadHealth + ")");
        Check(undead[GameTag.ATK] == beastAtk && undead[GameTag.HEALTH] == beastHealth,
            "the chosen Undead now has the Beast's stats (" + undead[GameTag.ATK] + "/" + undead[GameTag.HEALTH] + " expected " + beastAtk + "/" + beastHealth + ")");
        Check(HasEnchant(beast, "DEEP_001e") && HasEnchant(undead, "DEEP_001e") && EnchantCount(beast, "DEEP_001e") == 1 && EnchantCount(undead, "DEEP_001e") == 1,
            "both hand cards carry the DEEP_001e stat-swap actor");

        // The swapped stats stick when the cards are played onto the board.
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var playBeast = Option(p, beast);
        Check(playBeast != null && g.Process(playBeast), "the swapped Beast can be played from hand");
        var beastOnBoard = p.BoardZone.FirstOrDefault(m => m.Id == beast.Id);
        Check(beastOnBoard.Card.Id == beastCard.Id && beastOnBoard.AttackDamage == undeadAtk && beastOnBoard.Health == undeadHealth,
            "the played Beast keeps the swapped stats on the board (" + beastOnBoard.AttackDamage + "/" + beastOnBoard.Health + ")");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var playUndead = Option(p, undead);
        Check(playUndead != null && g.Process(playUndead), "the swapped Undead can be played from hand");
        var undeadOnBoard = p.BoardZone.FirstOrDefault(m => m.Id == undead.Id);
        Check(undeadOnBoard != null && undeadOnBoard.Card.Id == undeadCard.Id && undeadOnBoard.AttackDamage == beastAtk && undeadOnBoard.Health == beastHealth,
            "the played Undead keeps the swapped stats on the board (" + undeadOnBoard.AttackDamage + "/" + undeadOnBoard.Health + ")");

        // Pool filter over many seeds: every offer is a Neutral/DK/Hunter Beast or Undead; other-class minions never appear.
        var seenBeast = new HashSet<string>();
        var seenUndead = new HashSet<string>();
        for (int seed = 1; seed <= 25; seed++)
        {
            var gs = NewGame(CardClass.HUNTER, seed: seed);
            var ps = gs.Player1;
            PlayCard(gs, ps, Add(ps, "DEEP_001"), mana: 3);
            CheckOffers(gs, ps, Race.BEAST, out var bo);
            foreach (var b in bo) seenBeast.Add(b.Id);
            int pickBeast = seed % bo.Length;
            Pick(gs, ps, pickBeast);
            CheckOffers(gs, ps, Race.UNDEAD, out var uo);
            foreach (var u in uo) seenUndead.Add(u.Id);
            Pick(gs, ps, seed % uo.Length);
            var chosenBeast = ps.HandZone.FirstOrDefault(x => x.Card.IsRace(Race.BEAST));
            var chosenUndead = ps.HandZone.FirstOrDefault(x => x.Card.IsRace(Race.UNDEAD));
            if (chosenBeast != null && chosenUndead != null && chosenBeast != chosenUndead)
            {
                Check(chosenBeast[GameTag.ATK] == chosenUndead.Card.ATK && chosenBeast[GameTag.HEALTH] == chosenUndead.Card.Health
                    && chosenUndead[GameTag.ATK] == chosenBeast.Card.ATK && chosenUndead[GameTag.HEALTH] == chosenBeast.Card.Health,
                    "seed " + seed + ": swap applies to the two chosen cards across random offers");
            }
        }
        Check(seenBeast.Count >= 4 && seenUndead.Count >= 4, "seeded Discoveries draw from a varied pool (Beasts " + seenBeast.Count + ", Undead " + seenUndead.Count + ")");
        Check(seenBeast.All(id => { var c = Cards.FromId(id); return c.Type == CardType.MINION && c.IsRace(Race.BEAST) && AllowedDiscoverClass(c); }),
            "every seen Beast offer is a Neutral/DeathKnight/Hunter Beast minion");
        Check(seenUndead.All(id => { var c = Cards.FromId(id); return c.IsRace(Race.UNDEAD) && AllowedDiscoverClass(c); }),
            "every seen Undead offer is an allowed Neutral/DeathKnight/Hunter Undead card");

        // Clone/snapshot between the two Discoveries: the pending first choice and its Beast survive and the swap still happens.
        {
            var gc = NewGame(CardClass.HUNTER, seed: 5);
            var pc = gc.Player1;
            PlayCard(gc, pc, Add(pc, "DEEP_001"), mana: 3);
            CheckOffers(gc, pc, Race.BEAST, out var bo);
            int bi = 0;
            Pick(gc, pc, bi);
            int firstId = pc.HandZone.Single().Id;
            var firstCard = pc.HandZone.Single().Card;
            Check(pc.Choice != null, "fixture: second Discover pending");
            foreach (var (label, copy) in new[] { ("CloneExact", gc.CloneExact(true)), ("snapshot", Game.LoadSnapshot(gc.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                Check(cp.Choice != null && cp.HandZone.Any(x => x.Id == firstId && x.Card.Id == firstCard.Id), label + ": pending second Discover and the chosen Beast are retained");
                CheckOffers(copy, cp, Race.UNDEAD, out var uo);
                int ui = 0;
                for (int i = 0; i < uo.Length; i++) if (uo[i].ATK != firstCard.ATK || uo[i].Health != firstCard.Health) { ui = i; break; }
                int uid = cp.Choice.Choices[ui];
                var uc = uo[ui];
                Pick(copy, cp, ui);
                var b = cp.HandZone.First(x => x.Id == firstId);
                var u = cp.HandZone.First(x => x.Id == uid);
                Check(b[GameTag.ATK] == uc.ATK && b[GameTag.HEALTH] == uc.Health && u[GameTag.ATK] == firstCard.ATK && u[GameTag.HEALTH] == firstCard.Health
                    && HasEnchant(b, "DEEP_001e") && HasEnchant(u, "DEEP_001e"), label + ": the pending Discover chain completes and swaps stats after clone/snapshot");
            }
        }

        // Edge: a full hand when the second Discover resolves: the second card cannot enter hand, so nothing is swapped.
        {
            var gf = NewGame(CardClass.HUNTER, seed: 9);
            var pf = gf.Player1;
            for (int i = 0; i < 9; i++) Add(pf, Yeti);
            var sf = Add(pf, "DEEP_001");
            Check(pf.HandZone.Count == 10, "fixture: full ten-card hand");
            PlayCard(gf, pf, sf, mana: 3);
            Check(pf.HandZone.Count == 9, "fixture: playing the spell leaves nine cards");
            CheckOffers(gf, pf, Race.BEAST, out var bo);
            int bi = 0;
            Pick(gf, pf, bi);
            var pickedBeast = pf.HandZone.Single(x => x.Card.IsRace(Race.BEAST) && !x.Card.IsRace(Race.UNDEAD) || x.Card.Id == bo[bi].Id);
            Check(pf.HandZone.Count == 10 && pf.Choice != null, "the first chosen Beast fills the hand to ten; the second Discover still opens");
            int atkBefore = pickedBeast[GameTag.ATK], hpBefore = pickedBeast[GameTag.HEALTH];
            CheckOffers(gf, pf, Race.UNDEAD, out var uo);
            Pick(gf, pf, 0);
            Check(pf.HandZone.Count == 10 && pickedBeast[GameTag.ATK] == atkBefore && pickedBeast[GameTag.HEALTH] == hpBefore
                && !HasEnchant(pickedBeast, "DEEP_001e"),
                "with a full hand the second chosen card is not added, so the first card keeps its stats and no swap is recorded");
        }
    }
}
