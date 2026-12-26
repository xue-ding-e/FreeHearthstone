using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Sample-tail batch B proof:
//   NX2_010  死亡甲虫    — 6-mana 6/6 Druid Undead/Beast Taunt, Manathirst (11): gain +4/+4 and Charge (NX2_010e Deathly).
//   ETC_376  盛夏花童    — 5-mana 4/5 Druid: Battlecry draw two cards costing (6)+; Finale: they cost (1) less (ETC_376e Sunny).
//   JAM_034  音箱践踏者  — 4-mana 4/4 Neutral Tradeable; Battlecry: enemy spells cost (2) more next turn (JAM_034e Too Loud).
//   TTN_924  锋鳞        — 3-mana 2/4 Neutral Dragon Aura: cards can't cost less than (2).
//   LEG_TTN_908 十字军光环 — 4-mana Paladin Aura spell: friendly minions get +2/+1 when they attack; lasts 3 turns. Already
//                            registered at base 448cd87c by WildLegacyBatch (Twin with TTN_908); re-verified here.
// Every registered card asserts its official 37.2.0.258741 definition (from the pinned facts) before the script attaches;
// all scenarios use real games, real payments and real attack/end-turn processing.
internal static class SampleTailBProof
{
    private const string Beetle = "NX2_010";
    private const string BeetleEnchant = "NX2_010e";
    private const string Flower = "ETC_376";
    private const string FlowerEnchant = "ETC_376e";
    private const string Stomper = "JAM_034";
    private const string StomperTax = "JAM_034e";
    private const string Razorscale = "TTN_924";
    private const string Crusader = "LEG_TTN_908";
    private const string CrusaderCore = "TTN_908";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "tail-b-batch: " + message);

    internal static void Run()
    {
        RunCase(Registration, "registration, official data and Wild/Standard admission");
        RunCase(DeathBeetle, "NX2_010 死亡甲虫 Manathirst (11)");
        RunCase(SummerFlowerchild, "ETC_376 盛夏花童 draw and Finale");
        RunCase(SpeakerStomper, "JAM_034 音箱践踏者 Tradeable and next-turn spell tax");
        RunCase(RazorscaleCard, "TTN_924 锋鳞 global cost floor");
        RunCase(CrusaderAura, "LEG_TTN_908 十字军光环 timed attack aura");
        Console.WriteLine("PASS tail-b-batch: NX2_010 死亡甲虫 (NX2_010e 致命死亡), ETC_376 盛夏花童 (ETC_376e 阳光), " +
            "JAM_034 音箱践踏者 (JAM_034e 太吵了), TTN_924 锋鳞 and LEG_TTN_908 十字军光环 registered, Wild-admitted, " +
            "not Standard-legal and proved (Manathirst 11, Finale draw/discount, next-turn spell tax + Tradeable, " +
            "global cost floor 2, 3-turn attack aura)");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("tail-b-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ fixture helpers

    private static Game NewGame(CardClass p1 = CardClass.DRUID, CardClass p2 = CardClass.MAGE, int seed = 37,
        bool history = true, string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = history,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = new[] { "CS2_182" },
            Player2StartingHand = new[] { "CS2_120" }
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddToHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddToHand(game.Player2, id);
        foreach (string id in p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()) AddToDeck(game.Player1, id);
        foreach (string id in p2Deck ?? Enumerable.Repeat("CS2_120", 20).ToArray()) AddToDeck(game.Player2, id);
        return game;
    }

    private static IPlayable AddToHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable AddToDeck(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(entity);
        return entity;
    }

    private static IPlayable Hand(Controller player, string id) =>
        player.HandZone.FirstOrDefault(c => c.Card.Id == id) ?? throw new Exception("missing hand card " + id);

    private static void GiveMana(Controller player, int baseMana, int used = 0, int temp = 0)
    {
        player[GameTag.MAXRESOURCES] = Math.Max(10, baseMana);
        player.BaseMana = baseMana;
        player.UsedMana = used;
        player.TemporaryMana = temp;
    }

    private static bool CanPlay(Controller player, IPlayable card, ICharacter target = null) =>
        player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));

    private static void PlayCard(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null, "legal play option for " + card.Card.Id + " (mana " + player.RemainingMana + "/" + player.BaseMana + ")");
        Check(game.Process(task), "play accepted for " + card.Card.Id);
    }

    private static void EndTurn(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted");

    // Readies a minion first (summoning sickness / already used for the turn) and attacks through the public options.
    private static void Attack(Game game, Minion minion, ICharacter target)
    {
        minion.IsExhausted = false;
        var task = minion.Controller.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == minion.Id && t.Target?.Id == target.Id);
        Check(task != null, "attack option for " + minion.Card.Id + " -> " + target.Card.Id);
        Check(game.Process(task), "attack accepted for " + minion.Card.Id);
    }

    // Attacks without touching IsExhausted: proves Charge itself readied the minion.
    private static void AttackImmediately(Game game, Minion minion, ICharacter target)
    {
        var task = minion.Controller.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == minion.Id && t.Target?.Id == target.Id);
        Check(task != null, "immediate attack option for " + minion.Card.Id + " -> " + target.Card.Id);
        Check(game.Process(task), "immediate attack accepted for " + minion.Card.Id);
    }

    private static bool CanAttack(Controller player, Minion minion, ICharacter target) =>
        player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == minion.Id
            && t.Target?.Id == target.Id);

    private static void HeroAttack(Game game, Controller player, ICharacter target)
    {
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == target.Id);
        Check(task != null, "hero attack option on " + target.Card.Id);
        Check(game.Process(task), "hero attack accepted");
    }

    private static bool HasBuff(IPlayable card, string enchantmentId) =>
        card.AppliedEnchantments != null && card.AppliedEnchantments.Any(e => e.Card.Id == enchantmentId);

    private static int BuffCount(IPlayable card, string enchantmentId) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == enchantmentId) ?? 0;

    private static bool HasApplied(Controller player, string enchantmentId) =>
        player.AppliedEnchantments != null && player.AppliedEnchantments.Any(e => e.Card.Id == enchantmentId);

    private static int AppliedCount(Controller player, string enchantmentId) =>
        player.AppliedEnchantments?.Count(e => e.Card.Id == enchantmentId) ?? 0;

    // ------------------------------------------------------------------ registration, official data and admission

    private static void Registration()
    {
        // [NX2_010] 死亡甲虫 — 6-mana 6/6 Druid Common Undead/Beast minion, RETURN_OF_THE_LICH_KING (1776), Taunt,
        // Manathirst (11); official +4/+4 enchantment NX2_010e Deathly.
        var beetle = Cards.FromId(Beetle);
        Check(beetle != null && beetle.AssetId == 86507 && beetle.Id == Beetle && beetle.Name == "Death Beetle"
            && beetle.Type == CardType.MINION && beetle.Cost == 6 && beetle.ATK == 6 && beetle.Health == 6
            && beetle.Class == CardClass.DRUID && beetle.Rarity == Rarity.COMMON && (int)beetle.Set == 1776
            && beetle.Collectible && beetle.IsRace(Race.UNDEAD) && beetle.IsRace(Race.BEAST)
            && beetle[GameTag.TAUNT] == 1 && beetle[GameTag.BATTLECRY] == 0 && beetle[GameTag.CHARGE] == 0
            && beetle[(GameTag)2498] == 11 && beetle[(GameTag)2820] == 0 && beetle[(GameTag)2542] == 1
            && beetle.Text == "<b>Taunt</b>\n<b>Manathirst (@):</b> Gain +4/+4 and <b>Charge</b>.",
            "NX2_010 死亡甲虫 official DBF 86507 stats/tags/Manathirst(11) data");
        var beetleEnchant = Cards.FromId(BeetleEnchant);
        Check(beetleEnchant != null && beetleEnchant.AssetId == 93126 && beetleEnchant.Id == BeetleEnchant
            && beetleEnchant.Name == "Deathly" && beetleEnchant.Type == CardType.ENCHANTMENT
            && beetleEnchant.Class == CardClass.DRUID && beetleEnchant.Rarity == Rarity.INVALID
            && (int)beetleEnchant.Set == 1776 && !beetleEnchant.Collectible && beetleEnchant.Text == "+4/+4.",
            "NX2_010e 致命死亡 official DBF 93126 +4/+4 enchantment data");

        // [ETC_376] 盛夏花童 — 5-mana 4/5 Druid Rare minion, BATTLE_OF_THE_BANDS (1809), Battlecry + Finale (2820);
        // official cost enchantment ETC_376e Sunny.
        var flower = Cards.FromId(Flower);
        Check(flower != null && flower.AssetId == 94205 && flower.Id == Flower && flower.Name == "Summer Flowerchild"
            && flower.Type == CardType.MINION && flower.Cost == 5 && flower.ATK == 4 && flower.Health == 5
            && flower.Class == CardClass.DRUID && flower.Rarity == Rarity.RARE && (int)flower.Set == 1809
            && flower.Collectible && flower.Races.Count == 0 && flower[GameTag.BATTLECRY] == 1
            && flower[(GameTag)2820] == 1 && flower[(GameTag)2498] == 0
            && flower.Text == "[x]__<b>Battlecry:</b> Draw two cards__\nthat cost (6) or more.\n<b>Finale:</b> They cost (1) less.",
            "ETC_376 盛夏花童 official DBF 94205 stats/tags/Battlecry/Finale data");
        var flowerEnchant = Cards.FromId(FlowerEnchant);
        Check(flowerEnchant != null && flowerEnchant.AssetId == 98433 && flowerEnchant.Id == FlowerEnchant
            && flowerEnchant.Name == "Sunny" && flowerEnchant.Type == CardType.ENCHANTMENT
            && flowerEnchant.Class == CardClass.DRUID && flowerEnchant.Rarity == Rarity.INVALID
            && (int)flowerEnchant.Set == 1809 && !flowerEnchant.Collectible && flowerEnchant.Text == "Costs (1) less.",
            "ETC_376e 阳光 official DBF 98433 cost enchantment data");

        // [JAM_034] 音箱践踏者 — 4-mana 4/4 Neutral Rare minion, BATTLE_OF_THE_BANDS (1809), Tradeable + Battlecry;
        // official tax enchantment JAM_034e Too Loud (AURA, not TAG_ONE_TURN_EFFECT).
        var stomper = Cards.FromId(Stomper);
        Check(stomper != null && stomper.AssetId == 95405 && stomper.Id == Stomper && stomper.Name == "Speaker Stomper"
            && stomper.Type == CardType.MINION && stomper.Cost == 4 && stomper.ATK == 4 && stomper.Health == 4
            && stomper.Class == CardClass.NEUTRAL && stomper.Rarity == Rarity.RARE && (int)stomper.Set == 1809
            && stomper.Collectible && stomper.Races.Count == 0 && stomper[GameTag.BATTLECRY] == 1
            && stomper[GameTag.TRADEABLE] == 1 && stomper[GameTag.DECK_ACTION_COST] == 1
            && stomper.Text == "[x]<b>Tradeable</b>\n<b>Battlecry:</b> Enemy spells\ncost (2) more next turn.",
            "JAM_034 音箱践踏者 official DBF 95405 stats/tags/Tradeable/Battlecry data");
        var stomperTax = Cards.FromId(StomperTax);
        Check(stomperTax != null && stomperTax.AssetId == 95406 && stomperTax.Id == StomperTax
            && stomperTax.Name == "Too Loud" && stomperTax.Type == CardType.ENCHANTMENT
            && stomperTax.Class == CardClass.NEUTRAL && stomperTax.Rarity == Rarity.INVALID
            && (int)stomperTax.Set == 1809 && !stomperTax.Collectible
            && stomperTax[GameTag.AURA] == 1 && stomperTax[GameTag.TAG_ONE_TURN_EFFECT] == 0
            && stomperTax.Text == "Your spells cost (2) more this turn.",
            "JAM_034e 太吵了 official DBF 95406 Aura enchantment data");

        // [TTN_924] 锋鳞 — 3-mana 2/4 Neutral Epic Dragon minion, TITANS (1858), Aura: Cards can't cost less than (2).
        var razor = Cards.FromId(Razorscale);
        Check(razor != null && razor.AssetId == 97352 && razor.Id == Razorscale && razor.Name == "Razorscale"
            && razor.Type == CardType.MINION && razor.Cost == 3 && razor.ATK == 2 && razor.Health == 4
            && razor.Class == CardClass.NEUTRAL && razor.Rarity == Rarity.EPIC && (int)razor.Set == 1858
            && razor.Collectible && razor.IsRace(Race.DRAGON) && razor.Races.Count == 1
            && razor[GameTag.AURA] == 1 && razor[GameTag.BATTLECRY] == 0
            && razor.Text == "Cards can't cost\nless than (2).",
            "TTN_924 锋鳞 official DBF 97352 stats/tags/Aura data");

        // [TTN_908] / [LEG_TTN_908] 十字军光环 — 4-mana Paladin Epic Holy Aura spell, 3-turn duration; LEGACY twin of the
        // CORE_HIDDEN TTN_908 printing. Both were already registered by WildLegacyBatch at base 448cd87c.
        foreach (var (id, dbf, set) in new[] { (CrusaderCore, 96917, 1810), (Crusader, 130586, 1635) })
        {
            var aura = Cards.FromId(id);
            Check(aura != null && aura.AssetId == dbf && aura.Id == id && aura.Name == "Crusader Aura"
                && aura.Type == CardType.SPELL && aura.Cost == 4 && aura.Class == CardClass.PALADIN
                && aura.Rarity == Rarity.EPIC && (int)aura.Set == set && aura.Collectible
                && aura[GameTag.SPELL_SCHOOL] == 5 && aura[GameTag.QUEST_PROGRESS_TOTAL] == 3
                && aura[(GameTag)3429] == 1 && aura[(GameTag)1724] == 1 && aura[(GameTag)2311] == 1
                && aura.Text == "Whenever a friendly minion attacks, give it +2/+1. Lasts @ turns.",
                id + " 十字军光环 official DBF " + dbf + " spell/tags/3-turn data");
        }
        Check(Cards.FromId(Crusader)[(GameTag)1413] == 96917 && Cards.FromId(Crusader)[(GameTag)858] == 96917,
            "LEG_TTN_908 is the LEGACY reprint of TTN_908 (copy identity tags 1413/858 = 96917)");

        foreach (string id in new[] { Beetle, Flower, Stomper, Razorscale, CrusaderCore, Crusader })
        {
            var card = Cards.FromId(id);
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools, id + " marked Implemented and ExcludeFromLegacyRandomPools");
            Check(EffectModules.ByDbfId.TryGetValue(card.AssetId, out string module) && module == id, id + " registered effect module");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD), id + " is Wild deck-legal");
            Check(!Cards.IsFormatLegal(card, FormatType.FT_STANDARD), id + " is not Standard deck-legal in 37.2");
            Check(!StandardSets.CollectibleIds.Contains(id) && !Cards.StandardSets.Contains(card.Set),
                id + " stays outside the current Standard collectible set");
        }
        foreach (string id in new[] { BeetleEnchant, FlowerEnchant, StomperTax })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.ENCHANTMENT && !card.Collectible && card.Implemented
                && card.ExcludeFromLegacyRandomPools, id + " registered as an uncollectible implementable enchantment");
            Check(EffectModules.ByDbfId.TryGetValue(card.AssetId, out string module) && module == id, id + " registered effect module");
            Check(!WildCatalog.IsPrinting(card) && !WildCatalog.IsConstructed(id), id + " is not a collectible/admitted card");
        }

        // The four new cards are excluded from Standard, while the two old Wild decks' classes stay playable only for
        // their printed class; LEG_TTN_908 is a Paladin card.
        Check(CardClassRules.IsAllowedInDeck(Cards.FromId(Beetle), CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(Cards.FromId(Beetle), CardClass.MAGE),
            "NX2_010 is Druid-only");
        Check(CardClassRules.IsAllowedInDeck(Cards.FromId(Flower), CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(Cards.FromId(Flower), CardClass.MAGE),
            "ETC_376 is Druid-only");
        Check(CardClassRules.IsAllowedInDeck(Cards.FromId(Stomper), CardClass.MAGE) && CardClassRules.IsAllowedInDeck(Cards.FromId(Stomper), CardClass.PALADIN),
            "JAM_034 is Neutral");
        Check(CardClassRules.IsAllowedInDeck(Cards.FromId(Razorscale), CardClass.MAGE) && CardClassRules.IsAllowedInDeck(Cards.FromId(Razorscale), CardClass.WARRIOR),
            "TTN_924 is Neutral");
        Check(CardClassRules.IsAllowedInDeck(Cards.FromId(Crusader), CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(Cards.FromId(Crusader), CardClass.MAGE),
            "LEG_TTN_908 is Paladin-only");
    }

    // ------------------------------------------------------------------ NX2_010 死亡甲虫

    private static void DeathBeetle()
    {
        // At 10 permanent Mana Crystals Manathirst (11) is inactive: plain 6/6 Taunt, no buff, no Charge, exhausted.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Beetle });
            var p = g.Player1;
            GiveMana(p, 10);
            var beetle = Hand(p, Beetle);
            Check(beetle.Cost == 6, "NX2_010 display cost is 6");
            PlayCard(g, p, beetle);
            var body = p.BoardZone.Single(m => m.Card.Id == Beetle);
            Check(p.UsedMana == 6 && p.RemainingMana == 4, "NX2_010 paid 6 from 10 mana");
            Check(body.HasTaunt && body.AttackDamage == 6 && body.Health == 6 && !body.HasCharge,
                "at 10 permanent Mana Crystals NX2_010 is a plain 6/6 Taunt without Charge");
            Check(!HasBuff(body, BeetleEnchant) && BuffCount(body, BeetleEnchant) == 0,
                "Manathirst inactive at 10 crystals: no NX2_010e Deathly +4/+4");
            Check(body.IsExhausted && !CanAttack(p, body, p.Opponent.Hero),
                "without Charge the freshly played beetle is exhausted and cannot attack");
        }
        // Temporary Mana Crystals do not count: 10 permanent + 5 temporary = 15 available, still inactive.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Beetle });
            var p = g.Player1;
            GiveMana(p, 10, temp: 5);
            Check(p.RemainingMana == 15, "fixture has 10 permanent + 5 temporary Mana Crystals available");
            PlayCard(g, p, Hand(p, Beetle));
            var body = p.BoardZone.Single(m => m.Card.Id == Beetle);
            Check(body.AttackDamage == 6 && body.Health == 6 && !body.HasCharge && !HasBuff(body, BeetleEnchant),
                "temporary Mana Crystals do not activate Manathirst (still 6/6 Taunt, no Charge)");
        }
        // At 11 permanent Mana Crystals the bonus applies: +4/+4 permanently and Charge; it can attack the hero right away.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Beetle });
            var p = g.Player1;
            var enemy = g.Player2;
            GiveMana(p, 11);
            var beetle = Hand(p, Beetle);
            Check(beetle.Cost == 6, "NX2_010 display cost remains 6 with 11 Mana Crystals");
            PlayCard(g, p, beetle);
            var body = p.BoardZone.Single(m => m.Card.Id == Beetle);
            Check(p.UsedMana == 6 && p.RemainingMana == 5, "NX2_010 paid 6 from 11 mana");
            Check(body.HasTaunt && body.AttackDamage == 10 && body.Health == 10 && body.HasCharge,
                "at 11 permanent Mana Crystals NX2_010 becomes a 10/10 Taunt with Charge");
            Check(BuffCount(body, BeetleEnchant) == 1, "the official NX2_010e Deathly +4/+4 is attached exactly once");
            Check(!body.IsExhausted && CanAttack(p, body, enemy.Hero),
                "Charge readies the beetle immediately and it has a hero attack option");
            int enemyHealth = enemy.Hero.Health;
            AttackImmediately(g, body, enemy.Hero);
            Check(enemyHealth - enemy.Hero.Health == 10, "with Charge the beetle attacks the enemy hero for 10 immediately");
            Check(body.AttackDamage == 10 && body.Health == 10 && body.HasCharge && BuffCount(body, BeetleEnchant) == 1,
                "the +4/+4 and Charge persist after attacking");
            EndTurn(g);
            EndTurn(g);
            Check(body.AttackDamage == 10 && body.Health == 10 && body.HasCharge && BuffCount(body, BeetleEnchant) == 1,
                "the Manathirst bonus is permanent across turn boundaries");
        }
        // Manathirst checks permanent Mana Crystals, not remaining mana: 5 of 11 already used leaves 6, enough to pay 6.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Beetle });
            var p = g.Player1;
            GiveMana(p, 11, used: 5);
            Check(p.RemainingMana == 6, "fixture has 6 of 11 mana remaining");
            PlayCard(g, p, Hand(p, Beetle));
            var body = p.BoardZone.Single(m => m.Card.Id == Beetle);
            Check(p.RemainingMana == 0 && body.AttackDamage == 10 && body.Health == 10 && body.HasCharge,
                "Manathirst checks the 11 permanent crystals even when only 6 mana was available before paying");
        }
        // Charge also allows attacking minions: the 10/10 attacks an enemy 4/5 Yeti immediately and survives.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Beetle });
            var p = g.Player1;
            var enemy = g.Player2;
            var yeti = Core2026Proof.Summon(enemy, "CS2_182");
            GiveMana(p, 11);
            PlayCard(g, p, Hand(p, Beetle));
            var body = p.BoardZone.Single(m => m.Card.Id == Beetle);
            AttackImmediately(g, body, yeti);
            Check(yeti.Zone != enemy.BoardZone && body.Zone == p.BoardZone && body.AttackDamage == 10,
                "Charge lets the buffed beetle attack and kill an enemy minion this turn");
        }
        // Manathirst only activates when the minion is played from hand: a summoned NX2_010 has no bonus even at 11.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            var p = g.Player1;
            GiveMana(p, 11);
            var summoned = Core2026Proof.Summon(p, Beetle);
            Check(summoned.AttackDamage == 6 && summoned.Health == 6 && !summoned.HasCharge && !HasBuff(summoned, BeetleEnchant),
                "a summoned (not played-from-hand) NX2_010 does not trigger Manathirst");
        }
        // The standalone Manathirst effect is not a Battlecry: Brann does not repeat the +4/+4 or Charge.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Beetle });
            var p = g.Player1;
            Core2026Proof.Summon(p, "LOE_077"); // Brann Bronzebeard
            GiveMana(p, 11);
            PlayCard(g, p, Hand(p, Beetle));
            var body = p.BoardZone.Single(m => m.Card.Id == Beetle);
            Check(body.AttackDamage == 10 && body.Health == 10 && BuffCount(body, BeetleEnchant) == 1 && body.HasCharge,
                "Brann does not repeat the standalone Manathirst effect (still one +4/+4, 10/10)");
        }
    }

    // ------------------------------------------------------------------ ETC_376 盛夏花童

    private static void SummerFlowerchild()
    {
        // Finale inactive at 6 mana (1 left after paying 5): draws the two expensive cards at full cost, no Sunny.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower },
                p1Deck: new[] { "CS2_029", "CS2_023", "CS2_182", "CS2_120", "CS2_106", "CS2_200", "CS2_032" });
            var p = g.Player1;
            GiveMana(p, 6);
            PlayCard(g, p, Hand(p, Flower));
            Check(p.UsedMana == 5 && p.RemainingMana == 1, "ETC_376 paid 5 from 6 mana, 1 remains");
            Check(p.BoardZone.Any(m => m.Card.Id == Flower && m.AttackDamage == 4 && m.Health == 5),
                "ETC_376 enters play as a 4/5");
            var drawn = p.HandZone.ToArray();
            Check(drawn.Length == 2, "ETC_376 draws exactly two cards (got " + drawn.Length + ")");
            Check(drawn.All(c => c.Card.Cost >= 6), "both drawn cards cost (6) or more: "
                + string.Join(",", drawn.Select(c => c.Card.Id + ":" + c.Card.Cost)));
            Check(drawn.Any(c => c.Card.Id == "CS2_200") && drawn.Any(c => c.Card.Id == "CS2_032"),
                "the 6-cost minion and 7-cost spell are the two expensive cards drawn");
            Check(drawn.All(c => c.Cost == c.Card.Cost && !HasBuff(c, FlowerEnchant)),
                "without Finale the drawn cards keep printed costs and get no ETC_376e");
            Check(p.DeckZone.Count == 5 && p.DeckZone.All(c => c.Card.Cost < 6), "all lower-cost cards stay in the deck");
        }
        // Finale active at exactly 5 mana: spends all Mana, so both drawn cards get ETC_376e and cost (1) less.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower },
                p1Deck: new[] { "CS2_029", "CS2_023", "CS2_182", "CS2_120", "CS2_106", "CS2_200", "CS2_032" });
            var p = g.Player1;
            GiveMana(p, 5);
            PlayCard(g, p, Hand(p, Flower));
            Check(p.UsedMana == 5 && p.RemainingMana == 0, "ETC_376 spent all 5 mana");
            var ogre = Hand(p, "CS2_200");
            var flame = Hand(p, "CS2_032");
            Check(ogre.Cost == 5 && flame.Cost == 6, "Finale: the drawn 6-cost minion costs 5 and the 7-cost spell costs 6");
            Check(BuffCount(ogre, FlowerEnchant) == 1 && BuffCount(flame, FlowerEnchant) == 1,
                "each drawn card carries one official ETC_376e Sunny enchantment");
            Check(p.HandZone.Count == 2 && p.DeckZone.Count == 5 && p.DeckZone.All(c => c.Card.Cost < 6),
                "only the two expensive cards are drawn");
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            var clone = g.CloneExact(history: true);
            foreach (var (copy, label) in new[] { (restored, "snapshot"), (clone, "clone") })
            {
                var owner = copy.Player1;
                var ro = owner.HandZone.Single(c => c.Card.Id == "CS2_200");
                var rf = owner.HandZone.Single(c => c.Card.Id == "CS2_032");
                Check(ro.Cost == 5 && rf.Cost == 6 && BuffCount(ro, FlowerEnchant) == 1 && BuffCount(rf, FlowerEnchant) == 1,
                    "Finale cost reduction and ETC_376e survive " + label);
            }
        }
        // Finale inactive at 10 mana (5 remains after paying 5): no discount.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }, p1Deck: new[] { "CS2_200", "CS2_032" });
            var p = g.Player1;
            GiveMana(p, 10);
            PlayCard(g, p, Hand(p, Flower));
            Check(p.RemainingMana == 5 && Hand(p, "CS2_200").Cost == 6 && Hand(p, "CS2_032").Cost == 7
                && !HasBuff(Hand(p, "CS2_200"), FlowerEnchant) && !HasBuff(Hand(p, "CS2_032"), FlowerEnchant),
                "Finale does not trigger when 5 mana remains after playing ETC_376");
        }
        // Finale uses the card's current cost: ETC_376 discounted to 2, played with exactly 2 mana, triggers.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }, p1Deck: new[] { "CS2_200", "CS2_032" });
            var p = g.Player1;
            var flower = Hand(p, Flower);
            CostRules.AddModifier((Playable)flower, EffectOperator.SUB, 3);
            Check(flower.Cost == 2, "discounted ETC_376 costs 2");
            GiveMana(p, 2);
            PlayCard(g, p, flower);
            Check(p.UsedMana == 2 && p.RemainingMana == 0, "ETC_376 paid its current cost of 2");
            Check(Hand(p, "CS2_200").Cost == 5 && Hand(p, "CS2_032").Cost == 6,
                "Finale follows the current cost: paying 2 with 2 left triggers the discount");
        }
        // A 0-cost ETC_376 played with 0 mana remaining still triggers Finale.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }, p1Deck: new[] { "CS2_200", "CS2_032" });
            var p = g.Player1;
            var flower = Hand(p, Flower);
            CostRules.AddModifier((Playable)flower, EffectOperator.SUB, 5);
            Check(flower.Cost == 0, "fully discounted ETC_376 costs 0");
            GiveMana(p, 2, used: 2);
            Check(p.RemainingMana == 0, "fixture has 0 mana remaining");
            PlayCard(g, p, flower);
            Check(Hand(p, "CS2_200").Cost == 5 && Hand(p, "CS2_032").Cost == 6,
                "a 0-cost Finale card played at 0 remaining mana triggers the discount");
        }
        // Temporary mana counts towards spending all Mana: 4 permanent + 1 temporary = 5 available.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }, p1Deck: new[] { "CS2_200", "CS2_032" });
            var p = g.Player1;
            GiveMana(p, 4, temp: 1);
            Check(p.RemainingMana == 5, "fixture has 5 available mana (4 permanent + 1 temporary)");
            PlayCard(g, p, Hand(p, Flower));
            Check(p.RemainingMana == 0 && Hand(p, "CS2_200").Cost == 5 && Hand(p, "CS2_032").Cost == 6,
                "spending permanent + temporary mana down to 0 activates Finale");
        }
        // Any card type qualifies: a 7-cost weapon and a 6-cost minion are both drawn and discounted.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }, p1Deck: new[] { "EX1_411", "CS2_200" });
            var p = g.Player1;
            GiveMana(p, 5);
            PlayCard(g, p, Hand(p, Flower));
            var weapon = Hand(p, "EX1_411");
            var ogre = Hand(p, "CS2_200");
            Check(weapon.Card.Type == CardType.WEAPON && ogre.Card.Type == CardType.MINION,
                "drawn cards include a weapon and a minion");
            Check(weapon.Cost == 6 && ogre.Cost == 5 && BuffCount(weapon, FlowerEnchant) == 1 && BuffCount(ogre, FlowerEnchant) == 1,
                "a 7-cost weapon and 6-cost minion are drawn and reduced to 6 and 5 by Finale");
        }
        // Fewer than two matches: one expensive card drawn and discounted; no fatigue.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }, p1Deck: new[] { "CS2_029", "CS2_032", "CS2_182" });
            var p = g.Player1;
            GiveMana(p, 5);
            PlayCard(g, p, Hand(p, Flower));
            Check(p.HandZone.Count == 1 && Hand(p, "CS2_032").Cost == 6 && BuffCount(Hand(p, "CS2_032"), FlowerEnchant) == 1,
                "with one expensive card it draws and discounts that card");
            Check(p.Hero.Health == 30 && p.DeckZone.Count == 2,
                "drawing fewer than two expensive cards causes no fatigue and leaves the lower-cost cards in the deck");
        }
        // No match: draws nothing, no fatigue.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }, p1Deck: new[] { "CS2_029", "CS2_023", "CS2_182", "CS2_120" });
            var p = g.Player1;
            GiveMana(p, 5);
            PlayCard(g, p, Hand(p, Flower));
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 4 && p.Hero.Health == 30,
                "with no card costing (6)+ it draws nothing and causes no fatigue");
        }
        // Full hand: the first expensive card enters hand, the second is burned; only the kept card gets ETC_376e.
        {
            var junk = Enumerable.Repeat("CS2_231", 9).ToArray();
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { Flower }.Concat(junk).ToArray(), p1Deck: new[] { "CS2_200", "CS2_032" });
            var p = g.Player1;
            GiveMana(p, 5);
            PlayCard(g, p, Hand(p, Flower));
            Check(p.HandZone.Count == 10 && p.HandZone.Count(c => c.Card.Id == "CS2_231") == 9,
                "full hand: 9 other cards + 1 drawn card = 10 after the burn (got " + p.HandZone.Count + ")");
            var kept = p.HandZone.SingleOrDefault(c => c.Card.Id == "CS2_200" || c.Card.Id == "CS2_032");
            var burned = p.GraveyardZone.SingleOrDefault(c => c.Card.Id == "CS2_200" || c.Card.Id == "CS2_032");
            Check(kept != null && burned != null, "one expensive card is drawn into hand and the other is burned");
            Check(kept.Cost == kept.Card.Cost - 1 && BuffCount(kept, FlowerEnchant) == 1,
                "the expensive card kept in hand gets Finale's ETC_376e discount");
            Check(!HasBuff(burned, FlowerEnchant) && burned.Cost == burned.Card.Cost,
                "the burned expensive card gets no discount");
            Check(p.DeckZone.Count == 0, "both expensive cards left the deck");
        }
    }

    // ------------------------------------------------------------------ JAM_034 音箱践踏者

    private static void SpeakerStomper()
    {
        // Normal play: Battlecry makes enemy spells cost (2) more during the opponent's next turn only.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { Stomper, "CS2_029" },
                p2Hand: new[] { "CS2_029", "CS2_024", "CS2_182" }, p2Deck: new[] { "CS2_182", "CS2_023" });
            var p = g.Player1;
            var enemy = g.Player2;
            GiveMana(p, 10);
            Check(Hand(p, "CS2_029").Cost == 4 && Hand(enemy, "CS2_029").Cost == 4 && Hand(enemy, "CS2_024").Cost == 2 && Hand(enemy, "CS2_182").Cost == 4,
                "baseline before JAM_034: Fireball 4, Frostbolt 2, Yeti 4");
            PlayCard(g, p, Hand(p, Stomper));
            Check(p.UsedMana == 4 && p.BoardZone.Any(m => m.Card.Id == Stomper && m.AttackDamage == 4 && m.Health == 4),
                "JAM_034 paid 4 and entered play as a 4/4");
            Check(AppliedCount(enemy, StomperTax) == 1, "Battlecry attaches one official JAM_034e Too Loud enchantment to the opponent");
            EndTurn(g);
            Check(g.CurrentPlayer == enemy, "opponent's turn began");
            Check(Hand(enemy, "CS2_029").Cost == 6 && Hand(enemy, "CS2_024").Cost == 4,
                "during the opponent's next turn their spells cost (2) more: Fireball 6, Frostbolt 4");
            Check(Hand(enemy, "CS2_182").Cost == 4, "opponent minions are not taxed (Yeti stays 4)");
            Check(Hand(enemy, "CS2_023").Cost == 5,
                "a spell drawn at the start of the opponent's turn is taxed too (Arcane Intellect 3 -> 5)");
            Check(Hand(p, "CS2_029").Cost == 4, "the caster's own spells are unaffected (Fireball stays 4)");
            GiveMana(enemy, 10);
            var enemyFireball = Hand(enemy, "CS2_029");
            int heroBefore = p.Hero.Health;
            Check(enemyFireball.Cost == 6, "enemy Fireball displays cost 6");
            PlayCard(g, enemy, enemyFireball, p.Hero);
            Check(enemy.UsedMana == 6, "the taxed Fireball charges 6 mana");
            Check(heroBefore - p.Hero.Health == 6, "the taxed Fireball still deals 6 damage");
            EndTurn(g);
            Check(g.CurrentPlayer == p, "back to the caster's turn");
            Check(Hand(enemy, "CS2_024").Cost == 2 && Hand(enemy, "CS2_023").Cost == 3 && Hand(enemy, "CS2_182").Cost == 4,
                "after the opponent's turn ends the spell tax expires: Frostbolt 2, Arcane Intellect 3, Yeti 4");
            Check(!HasApplied(enemy, StomperTax), "JAM_034e is removed at the end of the opponent's next turn");
            EndTurn(g);
            Check(g.CurrentPlayer == enemy && Hand(enemy, "CS2_024").Cost == 2 && Hand(enemy, "CS2_023").Cost == 3,
                "the opponent's following turn is not taxed");
        }
        // Two Battlecries stack: two copies of JAM_034 tax spells by +4; both expire at the end of the opponent's turn.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { Stomper, Stomper }, p2Hand: new[] { "CS2_029" });
            var p = g.Player1;
            var enemy = g.Player2;
            GiveMana(p, 10);
            PlayCard(g, p, p.HandZone.First(c => c.Card.Id == Stomper));
            PlayCard(g, p, p.HandZone.First(c => c.Card.Id == Stomper));
            Check(p.UsedMana == 8 && AppliedCount(enemy, StomperTax) == 2, "two JAM_034 plays paid 8 and attached two JAM_034e enchantments");
            EndTurn(g);
            Check(Hand(enemy, "CS2_029").Cost == 8, "two Battlecries stack: enemy Fireball costs 8 (+4)");
            EndTurn(g);
            Check(Hand(enemy, "CS2_029").Cost == 4 && AppliedCount(enemy, StomperTax) == 0,
                "both stacked taxes expire at the end of the opponent's next turn");
        }
        // Brann repeats the Battlecry: one JAM_034 with Brann is two taxes (+4) and both expire together.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { Stomper }, p2Hand: new[] { "CS2_029" });
            var p = g.Player1;
            var enemy = g.Player2;
            Core2026Proof.Summon(p, "LOE_077"); // Brann Bronzebeard
            GiveMana(p, 10);
            PlayCard(g, p, Hand(p, Stomper));
            Check(AppliedCount(enemy, StomperTax) == 2, "Brann repeats the Battlecry and attaches two JAM_034e enchantments");
            EndTurn(g);
            Check(Hand(enemy, "CS2_029").Cost == 8, "Brann-doubled Battlecry taxes enemy spells by +4");
            EndTurn(g);
            Check(Hand(enemy, "CS2_029").Cost == 4 && AppliedCount(enemy, StomperTax) == 0,
                "the Brann-doubled tax expires at the end of the opponent's next turn");
        }
        // Tradeable: costs 1 Mana (DECK_ACTION_COST), shuffles this card into the deck, draws the top card, no Battlecry.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { Stomper }, p1Deck: new[] { "CS2_182", "CS2_023" },
                p2Hand: new[] { "CS2_029" });
            var p = g.Player1;
            var enemy = g.Player2;
            GiveMana(p, 1);
            var jam = Hand(p, Stomper);
            Check(TradeCardTask.IsValid(p, jam), "JAM_034 can be traded with 1 mana");
            var trade = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.TRADE_CARD && t.Source?.Id == jam.Id);
            Check(trade != null, "Trade card option is offered for JAM_034");
            Check(g.Process(trade), "trade accepted");
            Check(p.UsedMana == 1 && p.RemainingMana == 0, "trading costs 1 Mana");
            Check(jam.Zone == p.DeckZone, "the traded JAM_034 is shuffled into the deck");
            Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_023", "the top card is drawn as the replacement");
            Check(!HasApplied(enemy, StomperTax) && Hand(enemy, "CS2_029").Cost == 4, "trading does not trigger the Battlecry");
            EndTurn(g);
            Check(g.CurrentPlayer == enemy && Hand(enemy, "CS2_029").Cost == 4, "the traded card imposes no next-turn spell tax");
        }
        // Snapshot and exact clone preserve the pending opponent tax and its expiry at the end of the opponent's turn.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { Stomper }, p2Hand: new[] { "CS2_029" });
            var p = g.Player1;
            GiveMana(p, 4);
            PlayCard(g, p, Hand(p, Stomper));
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            var clone = g.CloneExact(history: true);
            foreach (var (copy, label) in new[] { (restored, "snapshot"), (clone, "clone") })
            {
                var owner = copy.Player1;
                var opp = copy.Player2;
                Check(AppliedCount(opp, StomperTax) == 1, "JAM_034e survives " + label);
                EndTurn(copy);
                Check(copy.CurrentPlayer == opp && Hand(opp, "CS2_029").Cost == 6,
                    "restored " + label + " taxes the opponent's next-turn spells (Fireball 6)");
                EndTurn(copy);
                Check(copy.CurrentPlayer == owner && Hand(opp, "CS2_029").Cost == 4 && AppliedCount(opp, StomperTax) == 0,
                    "restored " + label + " expires the tax at the end of the opponent's turn");
            }
        }
    }

    // ------------------------------------------------------------------ TTN_924 锋鳞

    private static void RazorscaleCard()
    {
        // Baseline without TTN_924: natural 0/1-cost cards cost 0/1.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE,
                p1Hand: new[] { "CS2_231", "EX1_277", "CS2_024", "CS2_029", "CS2_182", "CS2_106", "GAME_005" },
                p2Hand: new[] { "CS2_231", "EX1_277" });
            var p = g.Player1;
            var enemy = g.Player2;
            Check(Cards.FromId("CS2_231").Cost == 0 && Cards.FromId("EX1_277").Cost == 1, "baseline printed costs: Wisp 0, Arcane Missiles 1");
            Check(Hand(p, "CS2_231").Cost == 0 && Hand(p, "GAME_005").Cost == 0 && Hand(p, "EX1_277").Cost == 1
                && Hand(p, "CS2_024").Cost == 2 && Hand(p, "CS2_106").Cost == 3 && Hand(p, "CS2_029").Cost == 4 && Hand(p, "CS2_182").Cost == 4,
                "without TTN_924 hand cards keep their normal costs (0,0,1,2,3,4,4)");
            Check(Hand(enemy, "CS2_231").Cost == 0 && Hand(enemy, "EX1_277").Cost == 1,
                "without TTN_924 the opponent's cards are untouched too");
        }
        // TTN_924 on our board: every card below 2 is raised to 2 for both players; cards already costing 2+ are unchanged.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE,
                p1Hand: new[] { "CS2_231", "EX1_277", "CS2_024", "CS2_029", "CS2_182", "CS2_106", "GAME_005" },
                p2Hand: new[] { "CS2_231", "EX1_277", "CS2_029", "CS2_182" });
            var p = g.Player1;
            var enemy = g.Player2;
            var razor = Core2026Proof.Summon(p, Razorscale);
            Check(razor.Zone == p.BoardZone && razor.AttackDamage == 2 && razor.Health == 4, "TTN_924 is a 2/4 on the board");
            Check(Hand(p, "CS2_231").Cost == 2 && Hand(p, "GAME_005").Cost == 2 && Hand(p, "EX1_277").Cost == 2,
                "our natural 0- and 1-cost cards now cost 2 (Wisp, The Coin, Arcane Missiles)");
            Check(Hand(p, "CS2_024").Cost == 2 && Hand(p, "CS2_106").Cost == 3 && Hand(p, "CS2_029").Cost == 4 && Hand(p, "CS2_182").Cost == 4,
                "our cards already costing 2+ keep their cost (Frostbolt 2, War Axe 3, Fireball 4, Yeti 4)");
            Check(Hand(enemy, "CS2_231").Cost == 2 && Hand(enemy, "EX1_277").Cost == 2 && Hand(enemy, "CS2_029").Cost == 4 && Hand(enemy, "CS2_182").Cost == 4,
                "the opponent's cards are floored at 2 too, and 4-cost cards stay 4");
            var deckWisp = AddToDeck(enemy, "CS2_231");
            Check(deckWisp.Cost == 2, "a 0-cost card in the deck reads cost 2 while TTN_924 is in play");
            var second = Core2026Proof.Summon(enemy, Razorscale);
            Check(Hand(p, "CS2_231").Cost == 2 && Hand(enemy, "CS2_231").Cost == 2, "two TTN_924 copies (one per side) still floor at 2, not 4");
            Core2026Proof.Kill(g, second);
            Check(Hand(p, "CS2_231").Cost == 2, "one remaining TTN_924 keeps the floor active");
        }
        // Payment: a Wisp displays and charges 2; with only 1 mana it cannot be played; without TTN_924 it is free.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS2_231" });
            var p = g.Player1;
            Core2026Proof.Summon(p, Razorscale);
            var wisp = Hand(p, "CS2_231");
            GiveMana(p, 1);
            Check(wisp.Cost == 2 && p.RemainingMana == 1, "Wisp displays cost 2 with 1 mana available");
            Check(!CanPlay(p, wisp) && !p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == wisp.Id),
                "with 1 mana a Wisp floored to 2 is not playable");
            GiveMana(p, 2);
            Check(CanPlay(p, wisp), "with 2 mana the floored Wisp is playable");
            PlayCard(g, p, wisp);
            Check(p.UsedMana == 2 && p.RemainingMana == 0 && wisp.Zone == p.BoardZone,
                "playing the Wisp charges its floored cost of 2");
        }
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS2_231" });
            var p = g.Player1;
            var wisp = Hand(p, "CS2_231");
            GiveMana(p, 0);
            Check(wisp.Cost == 0 && CanPlay(p, wisp), "control without TTN_924: a Wisp costs 0 and is playable with 0 mana");
            PlayCard(g, p, wisp);
            Check(p.UsedMana == 0 && wisp.Zone == p.BoardZone, "a free Wisp charges 0 without TTN_924");
        }
        // Reductions and SET effects cannot go below 2 while TTN_924 is alive; the same modifiers go lower without it.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS2_231", "EX1_277", "CS2_024", "CS2_029", "CS2_182" });
            var p = g.Player1;
            Core2026Proof.Summon(p, Razorscale);
            var wisp = Hand(p, "CS2_231");
            var missiles = Hand(p, "EX1_277");
            var bolt = Hand(p, "CS2_024");
            var fireball = Hand(p, "CS2_029");
            var yeti = Hand(p, "CS2_182");
            Effects.ReduceCost(1).ApplyTo(missiles);                              // 1 -> 0 normally
            CostRules.AddModifier((Playable)bolt, EffectOperator.SET, 1);          // set to 1
            CostRules.AddModifier((Playable)fireball, EffectOperator.SUB, 10);     // over-reduced to 0
            CostRules.AddModifier((Playable)wisp, EffectOperator.ADD, -5);         // negative -> 0
            Check(wisp.Cost == 2 && missiles.Cost == 2 && bolt.Cost == 2 && fireball.Cost == 2 && yeti.Cost == 4,
                "after every reduction/SET the final cost is clamped to at least 2 (Wisp 2, Missiles 2, Bolt 2, Fireball 2; Yeti 4)");
            GiveMana(p, 2);
            PlayCard(g, p, bolt, p.Opponent.Hero);
            Check(p.UsedMana == 2, "a card reduced to 1 charges 2 while TTN_924 is in play");
        }
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS2_231", "EX1_277", "CS2_024", "CS2_029", "CS2_182" });
            var p = g.Player1;
            var wisp = Hand(p, "CS2_231");
            var missiles = Hand(p, "EX1_277");
            var bolt = Hand(p, "CS2_024");
            var fireball = Hand(p, "CS2_029");
            var yeti = Hand(p, "CS2_182");
            Effects.ReduceCost(1).ApplyTo(missiles);
            CostRules.AddModifier((Playable)bolt, EffectOperator.SET, 1);
            CostRules.AddModifier((Playable)fireball, EffectOperator.SUB, 10);
            CostRules.AddModifier((Playable)wisp, EffectOperator.ADD, -5);
            Check(wisp.Cost == 0 && missiles.Cost == 0 && bolt.Cost == 1 && fireball.Cost == 0 && yeti.Cost == 4,
                "control without TTN_924: the same modifiers produce Wisp 0, Missiles 0, Bolt 1, Fireball 0, Yeti 4");
        }
        // Real-card reduction: CS3_012 Nordrassil Druid makes the next spell this turn cost (3) less.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { "CS3_012", "CS2_024", "CS2_029" });
            var p = g.Player1;
            Core2026Proof.Summon(p, Razorscale);
            GiveMana(p, 10);
            PlayCard(g, p, Hand(p, "CS3_012"));
            Check(Hand(p, "CS2_024").Cost == 2 && Hand(p, "CS2_029").Cost == 2,
                "CS3_012's -3 cannot take a 2-cost Frostbolt or 4-cost Fireball below 2 under TTN_924");
            var g2 = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { "CS3_012", "CS2_024", "CS2_029" });
            var p2 = g2.Player1;
            GiveMana(p2, 10);
            PlayCard(g2, p2, Hand(p2, "CS3_012"));
            Check(Hand(p2, "CS2_024").Cost == 0 && Hand(p2, "CS2_029").Cost == 1,
                "control without TTN_924: CS3_012 reduces Frostbolt to 0 and Fireball to 1");
        }
        // Death ends the floor immediately.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS2_231", "EX1_277" }, p2Hand: new[] { "CS2_231" });
            var p = g.Player1;
            var enemy = g.Player2;
            var razor = Core2026Proof.Summon(p, Razorscale);
            Check(Hand(p, "CS2_231").Cost == 2 && Hand(p, "EX1_277").Cost == 2 && Hand(enemy, "CS2_231").Cost == 2,
                "floor active on both players before TTN_924 dies");
            Core2026Proof.Kill(g, razor);
            Check(razor.Zone != p.BoardZone, "TTN_924 is dead and left the board");
            Check(Hand(p, "CS2_231").Cost == 0 && Hand(enemy, "CS2_231").Cost == 0 && Hand(p, "EX1_277").Cost == 1,
                "after TTN_924 dies the floor ends: Wisp 0 and Arcane Missiles 1 on both sides");
        }
        // Silence ends the floor immediately while the body remains.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS2_231", "EX1_277" });
            var p = g.Player1;
            var razor = Core2026Proof.Summon(p, Razorscale);
            Check(Hand(p, "CS2_231").Cost == 2 && Hand(p, "EX1_277").Cost == 2, "floor active before Silence");
            razor.Silence();
            g.DeathProcessingAndAuraUpdate();
            Check(razor.Zone == p.BoardZone && razor.IsSilenced, "TTN_924 is still on the board but silenced");
            Check(Hand(p, "CS2_231").Cost == 0 && Hand(p, "EX1_277").Cost == 1, "after Silence the floor ends");
        }
        // TTN_924 on the opponent's board also floors our cards; Hero Powers are not cards and keep their cost.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "CS2_231", "EX1_277" }, p2Hand: new[] { "CS2_231" });
            var p = g.Player1;
            var enemy = g.Player2;
            Check(p.Hero.HeroPower.Cost == 1 && enemy.Hero.HeroPower.Cost == 2, "baseline Hero Powers: Demon Claws 1, Fireblast 2");
            Core2026Proof.Summon(enemy, Razorscale);
            Check(Hand(p, "CS2_231").Cost == 2 && Hand(p, "EX1_277").Cost == 2 && Hand(enemy, "CS2_231").Cost == 2,
                "TTN_924 controlled by the opponent still floors both players' cards");
            Check(p.Hero.HeroPower.Cost == 1 && enemy.Hero.HeroPower.Cost == 2,
                "Hero Powers are not cards: Demon Claws stays 1 and Fireblast stays 2 under TTN_924");
        }
        // Trade costs use DECK_ACTION_COST, not a card's Cost, and are not raised by TTN_924.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { Stomper, "CS2_231" }, p1Deck: new[] { "CS2_023", "CS2_182" });
            var p = g.Player1;
            Core2026Proof.Summon(p, Razorscale);
            GiveMana(p, 1);
            var jam = Hand(p, Stomper);
            Check(Hand(p, "CS2_231").Cost == 2 && jam.Cost == 4, "floor is active; JAM_034 costs 4 and the Wisp 2");
            Check(TradeCardTask.IsValid(p, jam), "Tradeable JAM_034 can still be traded with 1 mana under TTN_924");
            var trade = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.TRADE_CARD && t.Source?.Id == jam.Id);
            Check(trade != null && g.Process(trade) && p.UsedMana == 1 && jam.Zone == p.DeckZone,
                "trading under TTN_924 charges its fixed 1-Mana trade cost (DECK_ACTION_COST is not a card Cost)");
        }
        // Snapshot and exact clone reproduce the board-sourced floor plus modified hand costs; killing TTN_924 in each lifts it.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS2_231", "EX1_277", "CS2_024" });
            var p = g.Player1;
            Core2026Proof.Summon(p, Razorscale);
            CostRules.AddModifier((Playable)Hand(p, "CS2_024"), EffectOperator.SET, 1);
            Check(Hand(p, "CS2_231").Cost == 2 && Hand(p, "EX1_277").Cost == 2 && Hand(p, "CS2_024").Cost == 2,
                "fixture: TTN_924 floors Wisp, Arcane Missiles and a set-to-1 Frostbolt at 2");
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            var clone = g.CloneExact(history: true);
            foreach (var (copy, label) in new[] { (restored, "snapshot"), (clone, "clone") })
            {
                var owner = copy.Player1;
                Check(owner.BoardZone.Any(m => m.Card.Id == Razorscale), "TTN_924 survives " + label);
                Check(owner.HandZone.Single(c => c.Card.Id == "CS2_231").Cost == 2
                    && owner.HandZone.Single(c => c.Card.Id == "EX1_277").Cost == 2
                    && owner.HandZone.Single(c => c.Card.Id == "CS2_024").Cost == 2,
                    "restored " + label + " keeps the cost floor and the set-to-1 modifier");
                var copyRazor = owner.BoardZone.Single(m => m.Card.Id == Razorscale);
                Core2026Proof.Kill(copy, copyRazor);
                Check(owner.HandZone.Single(c => c.Card.Id == "CS2_231").Cost == 0
                    && owner.HandZone.Single(c => c.Card.Id == "EX1_277").Cost == 1
                    && owner.HandZone.Single(c => c.Card.Id == "CS2_024").Cost == 1,
                    "after killing TTN_924 in the " + label + " the floor lifts and the set-to-1 Frostbolt returns to 1");
            }
        }
    }

    // ------------------------------------------------------------------ LEG_TTN_908 十字军光环 (already registered)

    private static void CrusaderAura()
    {
        foreach (string auraId in new[] { Crusader, CrusaderCore })
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Hand: new[] { auraId },
                p2Deck: Enumerable.Repeat("CS2_182", 10).ToArray());
            var p = g.Player1;
            var enemy = g.Player2;
            var croc = Core2026Proof.Summon(p, "CS2_120");       // 2/3
            var yeti = Core2026Proof.Summon(p, "CS2_182");       // 4/5
            var enemyCroc = Core2026Proof.Summon(enemy, "CS2_120"); // 2/3
            GiveMana(p, 10);
            var aura = (Spell)Hand(p, auraId);
            PlayCard(g, p, aura);
            Check(p.UsedMana == 4, auraId + " costs 4");
            Check(AuraSpellRules.IsActive(aura) && AuraSpellRules.Remaining(aura) == 3 && p.SecretZone.Auras.Count == 1,
                auraId + " is installed as an active Aura spell with 3 turns remaining");
            // Friendly attack: +2/+1 applies before combat damage, so a 2/3 Croc attacks as 4/4 and deals 4 to the hero.
            int enemyHeroBefore = enemy.Hero.Health;
            Attack(g, croc, enemy.Hero);
            Check(croc.AttackDamage == 4 && croc.Health == 4 && HasBuff(croc, "TTN_908e2"),
                auraId + " gives the friendly attacker +2/+1 before combat damage (Croc 2/3 -> 4/4)");
            Check(enemyHeroBefore - enemy.Hero.Health == 4, auraId + " the +2 Attack is included in the attack damage");
            var enemyYeti = Core2026Proof.Summon(enemy, "CS2_182");
            Attack(g, yeti, enemyYeti);
            Check(yeti.AttackDamage == 6 && yeti.Health == 2 && HasBuff(yeti, "TTN_908e2"),
                auraId + " a second friendly attacker also gets +2/+1 (4/5 Yeti attacks as 6/6 and takes 4)");
            Check(enemyYeti.Zone != enemy.BoardZone, auraId + " the buffed Yeti kills the 4/5 enemy Yeti");
            // Enemy attackers are not buffed.
            int ourHeroBefore = p.Hero.Health;
            EndTurn(g); // owner turn 1 ends: progress 1, 2 turns left; opponent's turn
            Check(g.CurrentPlayer == enemy && AuraSpellRules.IsActive(aura) && AuraSpellRules.Remaining(aura) == 2,
                auraId + " after owner turn 1 ends: active with 2 turns left");
            Attack(g, enemyCroc, p.Hero);
            Check(enemyCroc.AttackDamage == 2 && enemyCroc.Health == 3 && !HasBuff(enemyCroc, "TTN_908e2"),
                auraId + " does not buff enemy attackers (enemy Croc stays 2/3)");
            Check(ourHeroBefore - p.Hero.Health == 2, auraId + " an enemy attacker deals its normal 2 damage");
            EndTurn(g); // opponent turn 1 ends -> owner turn 2
            Check(g.CurrentPlayer == p && AuraSpellRules.IsActive(aura) && AuraSpellRules.Remaining(aura) == 2,
                auraId + " stays active with 2 turns left on the owner's second turn");
            // A friendly minion summoned after the cast still triggers the aura.
            var lateCroc = Core2026Proof.Summon(p, "CS2_120");
            int turn2Hero = enemy.Hero.Health;
            Attack(g, lateCroc, enemy.Hero);
            Check(lateCroc.AttackDamage == 4 && HasBuff(lateCroc, "TTN_908e2") && turn2Hero - enemy.Hero.Health == 4,
                auraId + " a friendly minion summoned after the cast also gets +2/+1 when it attacks");
            // Hero attacks are not friendly minion attacks: the Paladin hero gets no buff and deals its weapon's normal damage.
            new WeaponTask("CS2_106").Process(g, p, p.Hero, null);
            int heroAttackBefore = enemy.Hero.Health;
            HeroAttack(g, p, enemy.Hero);
            Check(heroAttackBefore - enemy.Hero.Health == 3 && !HasBuff(p.Hero, "TTN_908e2"),
                auraId + " a friendly hero attack does not trigger the minion-only aura (no +2 Attack; weapon deals 3)");
            EndTurn(g); // owner turn 2 ends: progress 2, 1 turn left
            Check(AuraSpellRules.IsActive(aura) && AuraSpellRules.Remaining(aura) == 1,
                auraId + " after owner turn 2 ends: active with 1 turn left");
            EndTurn(g); // opponent turn 2 ends -> owner turn 3
            Check(g.CurrentPlayer == p && AuraSpellRules.IsActive(aura) && AuraSpellRules.Remaining(aura) == 1,
                auraId + " stays active with 1 turn left on the owner's third turn");
            var lastCroc = Core2026Proof.Summon(p, "CS2_120");
            int turn3Hero = enemy.Hero.Health;
            Attack(g, lastCroc, enemy.Hero);
            Check(lastCroc.AttackDamage == 4 && HasBuff(lastCroc, "TTN_908e2") && turn3Hero - enemy.Hero.Health == 4,
                auraId + " still buffs and adds damage on the owner's third turn");
            EndTurn(g); // owner turn 3 ends: progress 3, expires
            Check(!AuraSpellRules.IsActive(aura) && p.SecretZone.Auras.Count == 0 && AuraSpellRules.Remaining(aura) == 0,
                auraId + " expires after the owner's third turn ends");
            EndTurn(g); // opponent turn 3 ends -> owner turn 4
            var afterCroc = Core2026Proof.Summon(p, "CS2_120");
            int heroBefore4 = enemy.Hero.Health;
            Attack(g, afterCroc, enemy.Hero);
            Check(afterCroc.AttackDamage == 2 && afterCroc.Health == 3 && !HasBuff(afterCroc, "TTN_908e2")
                && heroBefore4 - enemy.Hero.Health == 2,
                auraId + " no longer buffs friendly attackers after the third owner turn");
        }
        // Two casts are independent Aura spells: both attack triggers fire (+4/+2 total) and each has its own clock.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Hand: new[] { Crusader, Crusader });
            var p = g.Player1;
            var enemy = g.Player2;
            var croc = Core2026Proof.Summon(p, "CS2_120"); // 2/3
            GiveMana(p, 10);
            PlayCard(g, p, p.HandZone.First(c => c.Card.Id == Crusader));
            PlayCard(g, p, p.HandZone.First(c => c.Card.Id == Crusader));
            Check(p.UsedMana == 8 && p.SecretZone.Auras.Count == 2, "two LEG_TTN_908 casts install two independent Aura spells");
            int heroBefore = enemy.Hero.Health;
            Attack(g, croc, enemy.Hero);
            Check(croc.AttackDamage == 6 && croc.Health == 5 && BuffCount(croc, "TTN_908e2") == 2 && heroBefore - enemy.Hero.Health == 6,
                "each Aura triggers on the same attack: +2/+1 twice = +4/+2 (Croc 2/3 -> 6/5, deals 6)");
        }
    }
}
