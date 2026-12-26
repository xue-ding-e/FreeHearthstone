using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Hundred-Armor / Odyn Warrior batch:
//   DED_527 铁匠锤            — Tradeable weapon; after trading it, the same card gains +2 Durability.
//   SW_023  挑衅              — Tradeable spell; choose a friendly minion, every enemy minion attacks it.
//   ETC_417 黑石摇滚          — Give all minions in your deck Attack and Health equal to their Cost.
//   TID_714 火成熔岩吞食者    — Taunt Battlecry: Dredge, then gain Armor equal to the chosen card's Cost.
internal static class WarriorWeaponsProof
{
    private const string Hammer = "DED_527";
    private const string HammerBuff = "DED_527e";
    private const string Provoke = "SW_023";
    private const string Blackrock = "ETC_417";
    private const string BlackrockBuff = "ETC_417e";
    private const string Lavagorger = "TID_714";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "warrior weapons: " + message);

    [GroupProof("warrior-weapons")]
    internal static void Run()
    {
        Registration();
        BlacksmithingHammer();
        ProvokeCard();
        BlackrockNRollCard();
        IgneousLavagorgerCard();
        Console.WriteLine("PASS warrior-weapons: DED_527 铁匠锤, SW_023 挑衅, ETC_417 黑石摇滚, TID_714 火成熔岩吞食者");
    }

    // ---- fixture helpers ----------------------------------------------------------------

    private static Game Fight(bool history = true, int seed = 37)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = history, Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        }
        game.DeathProcessingAndAuraUpdate();
        return game;
    }

    private static IPlayable ToHand(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(card);
        return card;
    }

    private static Minion OnBoard(Controller player, string id, int position = -1)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        player.BoardZone.Add(minion, position);
        return minion;
    }

    private static IPlayable ToDeck(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(card);
        return card;
    }

    private static void ClearDeck(Controller player)
    {
        foreach (var card in player.DeckZone.ToArray()) player.SetasideZone.Add(player.DeckZone.Remove(card));
    }

    private static void Mana(Controller player, int remaining = 10)
    {
        player.BaseMana = 10;
        player.UsedMana = 10 - remaining;
        player.TemporaryMana = 0;
    }

    private static void EndRound(Game game)
    {
        Core2026Proof.End(game);
        Core2026Proof.End(game);
    }

    private static void HeroAttack(Game game, Controller player, ICharacter target)
    {
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == target.Id);
        Check(task != null && game.Process(task), "hero attack accepted");
    }

    private static void AnswerChoice(Game game, int optionIndex, string what)
    {
        var decision = game.GetPendingDecisions().Single();
        Check(optionIndex < decision.Options.Count, what + ": option index in range");
        Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { decision.Options[optionIndex].OptionId }), out var why),
            what + ": choice accepted " + why);
    }

    private static bool HasBuff(IPlayable card, string buffId) =>
        card.AppliedEnchantments != null && card.AppliedEnchantments.Any(e => e.Card.Id == buffId);

    private static int BuffCount(IPlayable card, string buffId) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == buffId) ?? 0;

    // ---- registration, official pinned definitions and Wild admission --------------------

    private static void Registration()
    {
        var hammer = Cards.FromId(Hammer);
        Check(hammer != null && hammer.AssetId == 64197 && hammer.Implemented && hammer.ExcludeFromLegacyRandomPools && hammer.Collectible,
            "DED_527 registered implemented and not routed into legacy generation pools");
        Check(hammer.Type == CardType.WEAPON && hammer.Cost == 4 && hammer.ATK == 5 && hammer[GameTag.HEALTH] == 1 &&
            hammer[GameTag.DURABILITY] == 1 && hammer.Class == CardClass.WARRIOR && (int)hammer.Set == 1578 &&
            hammer.Rarity == Rarity.RARE && hammer[GameTag.TRADEABLE] == 1 && hammer[GameTag.DECK_ACTION_COST] == 1,
            "DED_527 printed 4-mana 5/1 Warrior rare weapon, Tradeable for 1 (Stormwind)");
        var hammerBuff = Cards.FromId(HammerBuff);
        Check(hammerBuff != null && hammerBuff.AssetId == 80585 && hammerBuff.Implemented && hammerBuff.Type == CardType.ENCHANTMENT,
            "DED_527e registered as its +2 Durability enchantment");

        var provoke = Cards.FromId(Provoke);
        Check(provoke != null && provoke.AssetId == 64198 && provoke.Implemented && provoke.ExcludeFromLegacyRandomPools && provoke.Collectible,
            "SW_023 registered implemented and not routed into legacy generation pools");
        Check(provoke.Type == CardType.SPELL && provoke.Cost == 0 && provoke.Class == CardClass.WARRIOR && (int)provoke.Set == 1578 &&
            provoke.Rarity == Rarity.EPIC && provoke[GameTag.TRADEABLE] == 1 && provoke[GameTag.DECK_ACTION_COST] == 1,
            "SW_023 printed 0-mana Warrior epic spell, Tradeable for 1 (Stormwind)");
        Check(provoke.PlayRequirements.Count == 3 &&
            provoke.PlayRequirements.TryGetValue(PlayReq.REQ_TARGET_TO_PLAY, out int needTarget) && needTarget == 0 &&
            provoke.PlayRequirements.TryGetValue(PlayReq.REQ_MINION_TARGET, out int minionTarget) && minionTarget == 0 &&
            provoke.PlayRequirements.TryGetValue(PlayReq.REQ_FRIENDLY_TARGET, out int friendlyTarget) && friendlyTarget == 0,
            "SW_023 requires a friendly minion target to play");

        var blackrock = Cards.FromId(Blackrock);
        Check(blackrock != null && blackrock.AssetId == 90678 && blackrock.Implemented && blackrock.ExcludeFromLegacyRandomPools && blackrock.Collectible,
            "ETC_417 registered implemented and not routed into legacy generation pools");
        Check(blackrock.Type == CardType.SPELL && blackrock.Cost == 5 && blackrock.Class == CardClass.WARRIOR && (int)blackrock.Set == 1809 &&
            blackrock.Rarity == Rarity.LEGENDARY && blackrock[GameTag.ELITE] == 1 && blackrock[GameTag.SPELL_SCHOOL] == 2,
            "ETC_417 printed 5-mana Warrior legendary Fire spell (Festival of Legends)");
        var blackrockBuff = Cards.FromId(BlackrockBuff);
        Check(blackrockBuff != null && blackrockBuff.AssetId == 94247 && blackrockBuff.Implemented && blackrockBuff.Type == CardType.ENCHANTMENT &&
            blackrockBuff.Power?.Enchant != null && blackrockBuff.Power.Enchant.UseScriptTag,
            "ETC_417e registered as a script-sized Attack/Health enchantment");

        var lava = Cards.FromId(Lavagorger);
        Check(lava != null && lava.AssetId == 75631 && lava.Implemented && lava.ExcludeFromLegacyRandomPools && lava.Collectible,
            "TID_714 registered implemented and not routed into legacy generation pools");
        Check(lava.Type == CardType.MINION && lava.Cost == 4 && lava.ATK == 3 && lava.Health == 5 && lava.Class == CardClass.WARRIOR &&
            (int)lava.Set == 1658 && lava.Rarity == Rarity.COMMON && lava.Taunt && lava[GameTag.BATTLECRY] == 1 &&
            lava.IsRace(Race.ELEMENTAL) && lava.IsRace(Race.BEAST) && lava.Races.Count == 2 && lava[(GameTag)2332] == 1,
            "TID_714 printed 4-mana 3/5 Elemental/Beast Taunt Battlecry Warrior common with the Dredge keyword (Sunken City)");

        foreach (var id in new[] { Hammer, Provoke, Blackrock, Lavagorger })
        {
            var card = Cards.FromId(id);
            Check(WildCatalog.IsConstructed(id) && WildCatalog.IsPrinting(card) && !WildCatalog.IsAdmitted(id),
                id + " is Wild-constructed admitted without joining the old admitted pool");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                id + " is Wild-only deck legal in the installed 37.2 meta");
            Check(CardClassRules.IsAllowedInDeck(card, CardClass.WARRIOR) && !CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE),
                id + " belongs to Warrior only");
        }
        Check(!Cards.FormatTypeCards(FormatType.FT_WILD).Contains(hammer) && !Cards.FormatTypeCards(FormatType.FT_STANDARD).Contains(hammer),
            "new printing stays out of the frozen legacy generation pools");
    }

    // ---- DED_527 铁匠锤 ----------------------------------------------------------------

    private static void BlacksmithingHammer()
    {
        // Base card drawn and played before any trade: 5/1 with no enchantment.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            for (int i = 0; i < 4; i++) ToDeck(p, "CS2_120");
            var hammer = (Weapon)ToHand(p, Hammer);
            Check(hammer.AttackDamage == 5 && hammer.Durability == 1 && hammer.AppliedEnchantments == null,
                "untraded hammer in hand is 5/1 with no buff");
            Core2026Proof.PlayEntity(g, p, hammer);
            Check(p.Hero.Weapon == hammer && hammer.AttackDamage == 5 && hammer.Durability == 1 && hammer.Damage == 0 &&
                !HasBuff(hammer, HammerBuff), "base hammer enters play 5/1");
            HeroAttack(g, p, p.Opponent.Hero);
            Check(p.Opponent.Hero.Health == 25 && p.Hero.Weapon == null && hammer.Zone == p.GraveyardZone,
                "base 1-durability hammer deals 5 and is destroyed after one attack");
        }

        // Trade once: the same physical copy is shuffled into the deck and gains +2 Durability (5/3).
        foreach (bool history in new[] { true, false })
        {
            var g = Fight(history: history);
            var p = g.Player1;
            var o = p.Opponent;
            ClearDeck(p);
            var stays = ToDeck(p, "CS2_120");         // bottom card, stays in deck
            for (int i = 0; i < 6; i++) ToDeck(p, "CS2_182"); // turn-start draw stock
            var top = ToDeck(p, "CS2_120");           // actual top card, drawn by the trade
            var hammer = (Weapon)ToHand(p, Hammer);
            Check(hammer.Durability == 1 && hammer.AppliedEnchantments == null, "trade fixture starts unbuffed");
            Mana(p, 1);
            Check(TradeCardTask.IsValid(p, hammer) && p.Options().Any(t => t is TradeCardTask && t.Source == hammer),
                "trade option offered with exactly one mana and a non-empty deck");
            var clone = g.CloneExact(history: true);
            Check(g.Process(TradeCardTask.Any(p, hammer)), "trade accepted");
            Check(p.UsedMana == 10 && p.RemainingMana == 0 && p.TotalManaSpentThisGame == 1, "trade costs the card's 1 trade mana");
            Check(hammer.Zone == p.DeckZone && p.HandZone.Contains(top) && top.Zone == p.HandZone && stays.Zone == p.DeckZone,
                "trade shuffles the same hammer into the deck and draws the old top card");
            Check(hammer.AttackDamage == 5 && hammer[GameTag.DURABILITY] == 3 && hammer.Durability == 3,
                "traded hammer keeps 5 Attack and has 3 Durability in deck");
            Check(history == HasBuff(hammer, HammerBuff), "traded hammer carries DED_527e (+2 Durability)");
            if (history)
            {
                var buff = hammer.AppliedEnchantments.Single(e => e.Card.Id == HammerBuff);
                Check(buff.Target == hammer && buff.Creator == hammer, "the +2 Durability attachment belongs to the traded copy itself");
                var copy = clone.Player1.HandZone.Single(c => c.Card.Id == Hammer);
                Check(clone.Process(TradeCardTask.Any(clone.Player1, copy)), "exact clone trade accepted");
                Check(Canonical.State(g) == Canonical.State(clone), "trade with the durability buff is clone-exact");

                var bytes = g.SaveSnapshot();
                var restored = Game.LoadSnapshot(bytes);
                Check(bytes.SequenceEqual(restored.SaveSnapshot()), "snapshot round-trips the traded hammer state");
                var restoredHammer = (Weapon)restored.IdEntityDic[hammer.Id];
                Check(restoredHammer.Zone == restored.Player1.DeckZone && restoredHammer.Durability == 3 &&
                    HasBuff(restoredHammer, HammerBuff), "snapshot keeps the buffed card in deck with 3 Durability");
            }

            // Draw and play the traded copy: it enters as 5/3 and survives two attacks.
            Generic.Draw(p, hammer);
            Check(hammer.Zone == p.HandZone && hammer.Durability == 3, "drawn hammer keeps its buff in hand");
            Core2026Proof.PlayEntity(g, p, hammer);
            Check(p.Hero.Weapon == hammer && hammer.AttackDamage == 5 && hammer.Durability == 3, "once-traded hammer enters play 5/3");
            HeroAttack(g, p, o.Hero);
            Check(o.Hero.Health == 25 && p.Hero.Weapon == hammer && hammer.Durability == 2, "first attack: 5 damage and 1 durability spent");
            EndRound(g);
            HeroAttack(g, p, o.Hero);
            Check(o.Hero.Health == 20 && p.Hero.Weapon == hammer && hammer.Durability == 1, "second attack: 5/3 still equipped with 1 charge");
            EndRound(g);
            HeroAttack(g, p, o.Hero);
            Check(o.Hero.Health == 15 && p.Hero.Weapon == null && hammer.Zone == p.GraveyardZone,
                "third attack: 5 damage and the buffed hammer is spent");
            Check(o.Hero.Armor == 0 && p.Hero.Armor == 0 && p.Hero.Health == 30, "trading and attacking cause no Armor or hero damage on the owner");
        }

        // Two copies are independent: only the traded entity is buffed. Trading twice stacks to 5/5.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            ClearDeck(p);
            ToDeck(p, "CS2_120");
            for (int i = 0; i < 6; i++) ToDeck(p, "CS2_182");
            var traded = (Weapon)ToHand(p, Hammer);
            var untouched = (Weapon)ToHand(p, Hammer);
            Mana(p, 1);
            Check(g.Process(TradeCardTask.Any(p, traded)), "first copy traded once");
            Check(traded.Zone == p.DeckZone && traded.Durability == 3 && HasBuff(traded, HammerBuff),
                "only the traded copy gains +2 Durability");
            Check(untouched.Zone == p.HandZone && untouched.Durability == 1 && untouched.AppliedEnchantments == null,
                "the other copy in hand stays 5/1 unbuffed");

            // Trade the same copy a second time: another +2 Durability, stacking to 5.
            Generic.Draw(p, traded);
            Mana(p, 1);
            Check(TradeCardTask.IsValid(p, traded) && g.Process(TradeCardTask.Any(p, traded)), "second trade accepted");
            Check(traded.Zone == p.DeckZone && traded.Durability == 5 && traded.AttackDamage == 5 &&
                BuffCount(traded, HammerBuff) == 2, "trading twice stacks +2/+2 Durability on the same copy (5/5)");
            Check(untouched.Durability == 1 && untouched.AppliedEnchantments == null, "untraded copy is still 5/1 after the second trade");

            Generic.Draw(p, traded);
            Core2026Proof.PlayEntity(g, p, untouched);
            Check(p.Hero.Weapon == untouched && untouched.Durability == 1, "unbuffed copy plays as 5/1");
            HeroAttack(g, p, o.Hero);
            Check(o.Hero.Health == 25 && p.Hero.Weapon == null, "unbuffed copy breaks after one attack");
            EndRound(g);

            Core2026Proof.PlayEntity(g, p, traded);
            Check(p.Hero.Weapon == traded && traded.Durability == 5, "twice-traded copy enters play 5/5");
            for (int attack = 0; attack < 3; attack++)
            {
                HeroAttack(g, p, o.Hero);
                Check(p.Hero.Weapon == traded && traded.Durability == 4 - attack && o.Hero.Health == 25 - 5 * (attack + 1),
                    "twice-traded hammer keeps attacking past the base durability");
                if (attack < 2) EndRound(g);
            }
        }

        // Invalid trades never attach the buff.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var hammer = (Weapon)ToHand(p, Hammer);
            Mana(p, 0);
            Check(!TradeCardTask.IsValid(p, hammer) && !g.Process(TradeCardTask.Any(p, hammer)), "trade without mana rejected");
            Check(hammer.Zone == p.HandZone && hammer.Durability == 1 && !HasBuff(hammer, HammerBuff),
                "rejected trade leaves the hammer unbuffed in hand");
            ToDeck(p, "CS2_120");
            Mana(p, 1);
            Check(g.Process(TradeCardTask.Any(p, hammer)) && hammer.Zone == p.DeckZone && hammer.Durability == 3,
                "same copy trades once mana is available");
            Generic.Draw(p, hammer);
            ClearDeck(p);
            Mana(p, 10);
            Check(!TradeCardTask.IsValid(p, hammer) && !g.Process(TradeCardTask.Any(p, hammer)) &&
                hammer.Zone == p.HandZone && hammer.Durability == 3, "empty deck rejects the trade without extra buff");
        }
    }

    // ---- SW_023 挑衅 -------------------------------------------------------------------

    private static void ProvokeCard()
    {
        // Targeting: requires a friendly minion, never an enemy minion or a hero; trade still works without one.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            ClearDeck(p);
            ToDeck(p, "CS2_120");
            var enemyA = OnBoard(o, "CS2_182");
            var spell = ToHand(p, Provoke);
            Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source == spell),
                "no friendly minion: SW_023 cannot be played");
            Check(p.Options().Any(t => t is TradeCardTask && t.Source == spell) && TradeCardTask.IsValid(p, spell),
                "no friendly minion: SW_023 can still be traded");
            var allyA = OnBoard(p, "CS2_182");
            var allyB = OnBoard(p, "CS2_120");
            var enemyB = OnBoard(o, "CS2_120");
            var plays = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source == spell).ToArray();
            Check(plays.Length == 2 && plays.All(t => t.Target == allyA || t.Target == allyB) &&
                plays.Any(t => t.Target == allyA) && plays.Any(t => t.Target == allyB),
                "SW_023 offers exactly the friendly minions as targets");
            Check(plays.All(t => t.Target != enemyA && t.Target != enemyB && t.Target != p.Hero && t.Target != o.Hero),
                "SW_023 never targets enemies or either hero");
            Mana(p, 10);
            Check(!g.Process(PlayCardTask.Any(p, spell, enemyA)) && spell.Zone == p.HandZone,
                "playing SW_023 on an enemy minion is rejected");
            Check(!g.Process(PlayCardTask.Any(p, spell, null)) && spell.Zone == p.HandZone,
                "playing SW_023 without a target is rejected");
            Check(!g.Process(PlayCardTask.Any(p, spell, p.Hero)) && spell.Zone == p.HandZone,
                "playing SW_023 on a hero is rejected");
            Check(enemyA.Damage == 0 && enemyB.Damage == 0 && allyA.Damage == 0 && allyB.Damage == 0,
                "rejected plays resolve no attacks");

            // Trading the spell performs only the trade (no target needed, no attack).
            Mana(p, 1);
            int drawsBefore = p.NumCardsDrawnThisTurn;
            Check(g.Process(TradeCardTask.Any(p, spell)), "SW_023 traded");
            Check(spell.Zone == p.DeckZone && p.UsedMana == 10 && p.NumCardsDrawnThisTurn == drawsBefore + 1 &&
                p.Choice == null && !g.Resolution.HasSuspendedEffect && g.HistoryFacts.Query.AttacksStarted().Count() == 0 &&
                enemyA.Damage == 0 && enemyB.Damage == 0 && allyA.Damage == 0 && allyB.Damage == 0 && allyA.Zone == p.BoardZone && allyB.Zone == p.BoardZone,
                "traded SW_023 shuffles and draws without forcing any attack");
        }

        // Sequential combat, oldest-to-newest by entry order (not board position), deaths and retaliation.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var old = OnBoard(o, "CS2_120");                     // 2/3, entered first
            var middle = OnBoard(o, "CS2_182");                  // 4/5, entered second
            var newest = OnBoard(o, "CS2_171", 0);               // 1/1 Charge, entered last but inserted leftmost
            Check(o.BoardZone.Select(m => m.Id).SequenceEqual(new[] { newest.Id, old.Id, middle.Id }),
                "fixture board order differs from entry order");
            var ally = OnBoard(p, "CS2_182");                    // 4/5; survives with 30 max health
            ally.BaseHealth = 30; ally.Health = 30;
            g.DeathProcessingAndAuraUpdate();
            int armorBefore = p.Hero.Armor;
            Core2026Proof.Play(g, p, Provoke, ally);
            var starts = g.HistoryFacts.Query.AttacksStarted().ToArray();
            var finishes = g.HistoryFacts.Query.AttacksFinished().ToArray();
            Check(starts.Select(a => a.AttackerId).SequenceEqual(new[] { old.Id, middle.Id, newest.Id }),
                "enemy minions attack in entry order oldest to newest");
            Check(starts.All(a => a.TargetId == ally.Id) && finishes.Length == 3 &&
                finishes.All(a => a.Origin == HistoryAttackOrigin.Forced && a.ReachedCombat && a.TargetId == ally.Id),
                "every enemy minion resolves one forced attack on the chosen friendly minion");
            Check(ally.Damage == 7 && ally.Health == 23, "chosen minion takes 2 + 4 + 1 combat damage");
            Check(old.Damage == 4 && old.Zone == o.GraveyardZone && middle.Damage == 4 && middle.Health == 1 &&
                newest.Zone == o.GraveyardZone, "attacking minions take retaliation and die where lethal");
            Check(old.NumAttacksThisTurn == 0 && middle.NumAttacksThisTurn == 0 && newest.NumAttacksThisTurn == 0,
                "forced attacks do not consume the attackers' normal attack allowance");
            Check(p.Hero.Armor == armorBefore && p.Hero.Health == 30 && o.Hero.Health == 30 && p.NumFriendlyMinionsThatAttackedThisTurn == 0,
                "SW_023 itself deals no damage or Armor and the caster's minions did not attack");
        }

        // Frozen, summoning-sick, Can't attack and 0-Attack minions are still forced to attack.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            Core2026Proof.End(g);                                // Player2's turn: minions summoned now are exhausted
            var sick = OnBoard(o, "CS2_182");
            var watcher = OnBoard(o, "EX1_045");                 // 4/5 Can't attack
            Core2026Proof.End(g);                                // back to Player1
            var frozen = OnBoard(o, "CS2_120");
            frozen.IsFrozen = true;
            var zero = OnBoard(o, "EX1_341");                    // 0/5 Lightwell, survives via test health
            zero.BaseHealth = 20; zero.Health = 20;
            var ally = OnBoard(p, "CS2_200");                    // 6/7 Boulderfist Ogre
            ally.BaseHealth = 30; ally.Health = 30;
            Check(sick.IsExhausted && !sick.CanAttack, "summoning-sick minion cannot make a normal attack");
            Check(watcher.CantAttack && !watcher.CanAttack, "Ancient Watcher cannot make a normal attack");
            Check(frozen.IsFrozen && !frozen.CanAttack, "Frozen minion cannot make a normal attack");
            Check(zero.AttackDamage == 0 && !zero.CanAttack, "0-Attack Lightwell cannot make a normal attack");
            Core2026Proof.Play(g, p, Provoke, ally);
            Check(sick.Damage == 6 && sick.Zone == o.GraveyardZone, "summoning-sick 4/5 attacks and dies to 6 retaliation");
            Check(watcher.Damage == 6 && watcher.Zone == o.GraveyardZone, "Can't attack 4/5 attacks and dies to 6 retaliation");
            Check(frozen.Damage == 6 && frozen.Zone == o.GraveyardZone && frozen.IsFrozen, "Frozen 2/3 attacks (and stays frozen)");
            Check(zero.Damage == 6 && zero.Health == 14 && zero.Zone == o.BoardZone,
                "0-Attack minion attacks for 0 and still takes 6 retaliation");
            Check(ally.Damage == 4 + 4 + 2 + 0, "chosen minion takes the attackers' damage only (4+4+2+0)");
            Check(sick.NumAttacksThisTurn == 0 && watcher.NumAttacksThisTurn == 0 && frozen.NumAttacksThisTurn == 0 && zero.NumAttacksThisTurn == 0,
                "none of the forced attackers spends a normal attack");
            Check(g.HistoryFacts.Query.AttacksStarted().Count() == 4, "all four enemy minions attempt a forced attack, including the 0-Attack one");
        }

        // Deathrattle summons during the sequence do not join it.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var golem = OnBoard(o, "EX1_556");                   // Harvest Golem 2/3, Deathrattle: summon 2/1
            var croc = OnBoard(o, "CS2_120");                    // 2/3
            var ally = OnBoard(p, "CS2_182");                    // 4/5
            Core2026Proof.Play(g, p, Provoke, ally);
            var token = o.BoardZone.SingleOrDefault(m => m.Card.Id == "skele21");
            Check(golem.Zone == o.GraveyardZone && croc.Zone == o.GraveyardZone,
                "both original attackers die to the 4-Attack defender's retaliation");
            Check(token != null && token.AttackDamage == 2 && token.Health == 1 && token.NumAttacksThisTurn == 0 && !token.IsExhausted,
                "Harvest Golem's new 2/1 token is summoned but does not attack");
            Check(g.HistoryFacts.Query.AttacksStarted().Select(a => a.AttackerId).SequenceEqual(new[] { golem.Id, croc.Id }),
                "only the enemy minions present at resolution attack");
            Check(ally.Damage == 4 && ally.Health == 1 && ally.Zone == p.BoardZone, "chosen minion survives with 1 Health");
        }

        // If the chosen minion dies (or is Poisonous-killed) the remaining enemies do not attack.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var first = OnBoard(o, "CS2_120");                   // 2/3, oldest
            var second = OnBoard(o, "CS2_182");                  // 4/5
            var third = OnBoard(o, "CS2_171");                   // 1/1
            var ally = OnBoard(p, "CS2_171");                    // 1/1 chosen minion
            Core2026Proof.Play(g, p, Provoke, ally);
            Check(ally.Zone == p.GraveyardZone && first.Damage == 1 && first.Zone == o.BoardZone,
                "first attacker kills the 1/1 chosen minion and survives with 1 Health");
            Check(second.Damage == 0 && third.Damage == 0 && second.NumAttacksThisTurn == 0 && third.NumAttacksThisTurn == 0,
                "remaining enemy minions stay unharmed and do not attack after the chosen minion dies");
            Check(g.HistoryFacts.Query.AttacksStarted().Select(a => a.AttackerId).SequenceEqual(new[] { first.Id }),
                "only one forced attack resolved once the target died");
        }
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var cobra = OnBoard(o, "EX1_170");                   // Emperor Cobra 2/3 Poisonous
            var other = OnBoard(o, "CS2_182");                   // 4/5
            var ally = OnBoard(p, "CS2_186");                    // War Golem 7/7
            Core2026Proof.Play(g, p, Provoke, ally);
            Check(ally.Zone == p.GraveyardZone && cobra.Zone == o.GraveyardZone,
                "Poisonous attacker destroys the 7/7 chosen minion, which kills the 2/3 in retaliation");
            Check(other.Damage == 0 && other.NumAttacksThisTurn == 0 &&
                g.HistoryFacts.Query.AttacksStarted().Select(a => a.AttackerId).SequenceEqual(new[] { cobra.Id }),
                "remaining enemy stays after its Poisonous ally killed the chosen minion");
        }

        // Divine Shield absorbs the first combat hit; the sequence continues to the next attackers.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var first = OnBoard(o, "CS2_120");                   // 2/3
            var second = OnBoard(o, "CS2_120");                  // 2/3
            var ally = OnBoard(p, "EX1_008");                    // Argent Squire 1/1 Divine Shield
            Check(ally.HasDivineShield, "Argent Squire starts with Divine Shield");
            Core2026Proof.Play(g, p, Provoke, ally);
            Check(!ally.HasDivineShield && ally.Damage == 2 && ally.Zone == p.GraveyardZone,
                "Divine Shield blocks the first hit, then the second attacker kills the 1/1");
            Check(first.Damage == 1 && second.Damage == 1 && first.Zone == o.BoardZone && second.Zone == o.BoardZone,
                "both 2/3 attackers survive the 1-Attack retaliation");
            Check(g.HistoryFacts.Query.AttacksStarted().Count() == 2, "both enemy minions attacked through Divine Shield");
        }

        // Taunt does not redirect the forced attacks: both the chosen friendly Taunt and enemy Taunts fight normally.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var enemyTaunt = OnBoard(o, "CS2_179");              // 3/5 Taunt
            var allyTaunt = OnBoard(p, "CS2_179");               // 3/5 Taunt, chosen
            Core2026Proof.Play(g, p, Provoke, allyTaunt);
            Check(enemyTaunt.Damage == 3 && enemyTaunt.Health == 2 && enemyTaunt.Zone == o.BoardZone &&
                allyTaunt.Damage == 3 && allyTaunt.Health == 2 && allyTaunt.Zone == p.BoardZone,
                "enemy Taunt minion and the chosen friendly Taunt minion attack and trade 3 damage each");
        }
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var enemy = OnBoard(o, "CS2_120");                   // 2/3
            var friendlyTaunt = OnBoard(p, "CS2_179");           // 3/5 Taunt, not chosen
            var chosen = OnBoard(p, "CS2_171");                  // 1/1, chosen
            Core2026Proof.Play(g, p, Provoke, chosen);
            Check(chosen.Zone == p.GraveyardZone && enemy.Damage == 1 && enemy.Zone == o.BoardZone &&
                friendlyTaunt.Damage == 0 && friendlyTaunt.Zone == p.BoardZone,
                "attacks go to the chosen minion even when another friendly Taunt is present");
        }

        // A stealthed enemy minion is still forced to attack and loses Stealth.
        {
            var g = Fight();
            var p = g.Player1;
            var o = p.Opponent;
            var stealth = OnBoard(o, "EX1_010");                 // 2/1 Stealth
            var ally = OnBoard(p, "CS2_182");                    // 4/5
            Check(stealth.HasStealth, "Worgen Infiltrator starts stealthed");
            Core2026Proof.Play(g, p, Provoke, ally);
            Check(!stealth.HasStealth && stealth.Damage == 4 && stealth.Zone == o.GraveyardZone && ally.Damage == 2 &&
                ally.Health == 3, "stealthed enemy attacks, loses Stealth and dies to 4 retaliation");
        }

        // Empty enemy board: the spell is still playable and does nothing.
        {
            var g = Fight();
            var p = g.Player1;
            var ally = OnBoard(p, "CS2_182");
            var spell = ToHand(p, Provoke);
            Core2026Proof.PlayEntity(g, p, spell, ally);
            Check(ally.Zone == p.BoardZone && ally.Damage == 0 && g.HistoryFacts.Query.AttacksStarted().Count() == 0,
                "no enemy minions: chosen ally is untouched and no attacks occur");
        }
    }

    // ---- ETC_417 黑石摇滚 --------------------------------------------------------------

    private static void BlackrockNRollCard()
    {
        var g = Fight();
        var p = g.Player1;
        var o = p.Opponent;
        ClearDeck(p);
        ClearDeck(o);

        // Own deck, bottom to top: 0-, 1-, 2-, 4-, 4-, 6-cost minions, then spell, weapon and location.
        var wisp = (Minion)ToDeck(p, "CS2_231");             // 0 cost 1/1
        var boar = (Minion)ToDeck(p, "CS2_171");             // 1 cost 1/1
        var croc = (Minion)ToDeck(p, "CS2_120");             // 2 cost 2/3
        var yeti = (Minion)ToDeck(p, "CS2_182");             // 4 cost 4/5
        var yeti2 = (Minion)ToDeck(p, "CS2_182");            // second copy, 4 cost 4/5
        var ogre = (Minion)ToDeck(p, "CS2_200");             // 6 cost 6/7
        var fireball = ToDeck(p, "CS2_029");                 // 4-cost spell
        var axe = ToDeck(p, "CS2_106");                      // 3-cost weapon 3/2
        var shack = ToDeck(p, "VAC_334");                    // 3-cost location
        var handOgre = (Minion)ToHand(p, "CS2_200");         // hand minion stays 6/7
        var boardYeti = OnBoard(p, "CS2_182");               // board minion stays 4/5
        var enemyOgre = (Minion)ToDeck(o, "CS2_200");        // opponent's deck minion stays 6/7
        var enemyHandOgre = (Minion)ToHand(o, "CS2_200");    // opponent's hand minion stays 6/7
        var enemyBoard = OnBoard(o, "CS2_182");
        var spell = ToHand(p, Blackrock);
        Check(wisp.Cost == 0 && boar.Cost == 1 && croc.Cost == 2 && yeti.Cost == 4 && ogre.Cost == 6 &&
            fireball.Cost == 4 && axe.Cost == 3 && shack.Cost == 3, "fixture cards have their printed Costs");
        Check(yeti.AppliedEnchantments == null && enemyOgre.AppliedEnchantments == null, "deck minions start unbuffed");

        var clone = g.CloneExact(history: true);
        int handBefore = p.HandZone.Count, deckBefore = p.DeckZone.Count;
        Core2026Proof.PlayEntity(g, p, spell);
        Check(p.UsedMana == 5 && spell.Zone == p.GraveyardZone && p.HandZone.Count == handBefore - 1 && p.DeckZone.Count == deckBefore,
            "ETC_417 costs 5 and does not draw or move cards");
        Check(p.Hero.Armor == 0 && o.Hero.Armor == 0 && p.Hero.Health == 30 && o.Hero.Health == 30,
            "ETC_417 deals no damage and grants no Armor");
        Check(wisp.AttackDamage == 1 && wisp.Health == 1, "0-cost Wisp gets +0/+0");
        Check(boar.AttackDamage == 2 && boar.Health == 2, "1-cost 1/1 becomes 2/2");
        Check(croc.AttackDamage == 4 && croc.Health == 5, "2-cost 2/3 becomes 4/5");
        Check(yeti.AttackDamage == 8 && yeti.Health == 9 && yeti2.AttackDamage == 8 && yeti2.Health == 9,
            "each 4-cost 4/5 copy becomes 8/9");
        Check(ogre.AttackDamage == 12 && ogre.Health == 13, "6-cost 6/7 becomes 12/13");
        foreach (var (minion, cost) in new[] { (wisp, 0), (boar, 1), (croc, 2), (yeti, 4), (yeti2, 4), (ogre, 6) })
        {
            Check(BuffCount(minion, BlackrockBuff) == 1, "one ETC_417e attachment on " + minion.Card.Id);
            var attachment = minion.AppliedEnchantments.Single(e => e.Card.Id == BlackrockBuff);
            Check(cost == 0 || (attachment.ScriptTag1 == cost && attachment.ScriptTag2 == cost),
                "ETC_417e stores the minion's Cost as its buff size (" + minion.Card.Id + " cost " + cost + ")");
        }
        Check(!HasBuff(fireball, BlackrockBuff) && fireball.Cost == 4 && !HasBuff(axe, BlackrockBuff) &&
            axe.Cost == 3 && ((Weapon)axe).AttackDamage == 3 && ((Weapon)axe).Durability == 2 &&
            !HasBuff(shack, BlackrockBuff) && shack.Cost == 3 && ((BoardObject)shack).Durability == 4,
            "spell, weapon and location in the same deck are unchanged");
        Check(handOgre.AttackDamage == 6 && handOgre.Health == 7 && handOgre.Cost == 6 && !HasBuff(handOgre, BlackrockBuff),
            "minion in hand is untouched");
        Check(boardYeti.AttackDamage == 4 && boardYeti.Health == 5 && boardYeti.BaseHealth == 5 && !HasBuff(boardYeti, BlackrockBuff),
            "friendly minion on board is untouched");
        Check(enemyOgre.AttackDamage == 6 && enemyOgre.Health == 7 && !HasBuff(enemyOgre, BlackrockBuff) &&
            enemyHandOgre.AttackDamage == 6 && enemyHandOgre.Health == 7 && !HasBuff(enemyHandOgre, BlackrockBuff) &&
            enemyBoard.AttackDamage == 4 && enemyBoard.Health == 5, "opponent's deck, hand and board are untouched");

        // Clone and snapshot after resolution keep every buff and its size.
        Check(Canonical.State(g) != Canonical.State(clone), "clone was taken before the cast");
        var cloneSpell = clone.Player1.HandZone.Single(c => c.Card.Id == Blackrock);
        Core2026Proof.PlayEntity(clone, clone.Player1, cloneSpell);
        Check(Canonical.State(g) == Canonical.State(clone), "ETC_417 resolution is clone-exact");
        var cloneYeti = (Minion)clone.IdEntityDic[yeti.Id];
        Check(cloneYeti.AttackDamage == 8 && cloneYeti.Health == 9 && BuffCount(cloneYeti, BlackrockBuff) == 1,
            "clone keeps the deck buff");
        var bytes = g.SaveSnapshot();
        var restored = Game.LoadSnapshot(bytes);
        Check(bytes.SequenceEqual(restored.SaveSnapshot()), "snapshot round-trips the buffed deck");
        var restoredYeti = (Minion)restored.IdEntityDic[yeti.Id];
        var restoredOgre = (Minion)restored.IdEntityDic[ogre.Id];
        var restoredWisp = (Minion)restored.IdEntityDic[wisp.Id];
        Check(restoredYeti.AttackDamage == 8 && restoredYeti.Health == 9 && BuffCount(restoredYeti, BlackrockBuff) == 1 &&
            restoredOgre.AttackDamage == 12 && restoredOgre.Health == 13 && restoredWisp.AttackDamage == 1 &&
            ((Minion)restored.IdEntityDic[handOgre.Id]).AttackDamage == 6 &&
            ((Minion)restored.IdEntityDic[enemyOgre.Id]).AttackDamage == 6,
            "snapshot preserves buffed and unbuffed cards");

        // Draw and play the buffed minions: stats persist on the board and buff-scaled combat damage applies.
        foreach (var (minion, atk, hp) in new[] { (yeti, 8, 9), (boar, 2, 2), (ogre, 12, 13), (wisp, 1, 1) })
        {
            Generic.Draw(p, minion);
            Check(minion.Zone == p.HandZone && minion.AttackDamage == atk && minion.Health == hp &&
                BuffCount(minion, BlackrockBuff) == 1, "drawn buffed minion keeps its stats in hand: " + minion.Card.Id);
            Core2026Proof.PlayEntity(g, p, minion);
            Check(minion.Zone == p.BoardZone && minion.AttackDamage == atk && minion.BaseHealth == hp && minion.Health == hp,
                "buffed minion enters play with its new stats: " + minion.Card.Id);
        }
        var restoredBoar = (Minion)restored.IdEntityDic[boar.Id];
        Generic.Draw(restored.Player1, restoredBoar);
        Core2026Proof.PlayEntity(restored, restored.Player1, restoredBoar);
        Check(restoredBoar.AttackDamage == 2 && restoredBoar.Health == 2 && restoredBoar.Zone == restored.Player1.BoardZone,
            "restored game keeps the buff through draw and play");
        Minion PlayedInClone(Minion original)
        {
            var copy = (Minion)clone.IdEntityDic[original.Id];
            if (copy.Zone == clone.Player1.DeckZone) Generic.Draw(clone.Player1, copy);
            Core2026Proof.PlayEntity(clone, clone.Player1, copy);
            return copy;
        }
        Check(PlayedInClone(yeti).AttackDamage == 8 && PlayedInClone(ogre).AttackDamage == 12 && PlayedInClone(wisp).AttackDamage == 1,
            "cloned game plays the buffed deck minions with the same stats");

        // Second cast stacks +Cost/+Cost again.
        {
            var g2 = Fight();
            var p2 = g2.Player1;
            ClearDeck(p2);
            var target = (Minion)ToDeck(p2, "CS2_182");      // 4/5
            var other = (Minion)ToDeck(p2, "CS2_200");       // 6/7
            var first = ToHand(p2, Blackrock);
            var second = ToHand(p2, Blackrock);
            Core2026Proof.PlayEntity(g2, p2, first);
            Check(target.AttackDamage == 8 && target.Health == 9 && other.AttackDamage == 12 && other.Health == 13,
                "first ETC_417 buffs each minion by its own Cost");
            Core2026Proof.PlayEntity(g2, p2, second);
            Check(target.AttackDamage == 12 && target.Health == 13 && other.AttackDamage == 18 && other.Health == 19 &&
                BuffCount(target, BlackrockBuff) == 2 && BuffCount(other, BlackrockBuff) == 2,
                "second ETC_417 stacks another +Cost/+Cost");
        }

        // Current Cost while in deck is used: reduced cards get a smaller buff; zero cost gets +0/+0.
        {
            var g2 = Fight();
            var p2 = g2.Player1;
            ClearDeck(p2);
            var reduced = (Minion)ToDeck(p2, "CS2_182");     // 4 -> 3
            var free = (Minion)ToDeck(p2, "CS2_120");        // 2 -> 0
            var costSpell = ToHand(p2, Blackrock);
            Generic.AddEnchantmentBlock(g2, Cards.FromId("DED_004e"), costSpell, reduced);   // -1 Cost
            Generic.AddEnchantmentBlock(g2, Cards.FromId("TSC_940e2"), costSpell, free);     // -3 Cost -> 0
            Check(reduced.Cost == 3 && free.Cost == 0, "deck cost reductions are reflected by Cost before ETC_417");
            Core2026Proof.PlayEntity(g2, p2, costSpell);
            Check(reduced.Cost == 3 && reduced.AttackDamage == 7 && reduced.Health == 8,
                "a 4-cost 4/5 currently costing 3 gets +3/+3 (7/8)");
            Check(free.Cost == 0 && free.AttackDamage == 2 && free.Health == 3,
                "a 2-cost 2/3 currently costing 0 gets +0/+0");
            var attachment = reduced.AppliedEnchantments.Single(e => e.Card.Id == BlackrockBuff);
            Check(attachment.ScriptTag1 == 3 && attachment.ScriptTag2 == 3, "buff size records the current Cost (3), not the printed 4");
        }

        // No minions in deck: spell resolves harmlessly.
        {
            var g2 = Fight();
            var p2 = g2.Player1;
            ClearDeck(p2);
            var spellCard = ToDeck(p2, "CS2_029");
            var weapon = ToDeck(p2, "CS2_106");
            var loc = ToDeck(p2, "VAC_334");
            Core2026Proof.Play(g2, p2, Blackrock);
            Check(spellCard.Cost == 4 && weapon.Cost == 3 && loc.Cost == 3 &&
                !HasBuff(spellCard, BlackrockBuff) && !HasBuff(weapon, BlackrockBuff) && !HasBuff(loc, BlackrockBuff),
                "non-minion deck is unaffected");
            ClearDeck(p2);
            Core2026Proof.Play(g2, p2, Blackrock);
            Check(p2.DeckZone.IsEmpty, "empty deck resolves without error");
        }
    }

    // ---- TID_714 火成熔岩吞食者 --------------------------------------------------------

    private static void IgneousLavagorgerCard()
    {
        // Each of the three bottom cards can be chosen: minion, weapon or spell; armor equals its Cost.
        foreach (int pick in new[] { 0, 1, 2 })
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var bottom = new[]
            {
                (IPlayable)ToDeck(p, "CS2_171"),   // 1-cost minion
                ToDeck(p, "CS2_106"),              // 3-cost weapon
                ToDeck(p, "CS2_029")               // 4-cost spell
            };
            ToDeck(p, "CS2_182");                  // above the bottom three
            var top = ToDeck(p, "CS2_120");        // actual top card
            int[] expectedCosts = { 1, 3, 4 };
            var lavaEntity = ToHand(p, Lavagorger);
            int handBefore = p.HandZone.Count, deckBefore = p.DeckZone.Count;
            Core2026Proof.PlayEntity(g, p, lavaEntity);
            var lava = p.BoardZone.Single(m => m.Card.Id == Lavagorger);
            Check(lava.AttackDamage == 3 && lava.Health == 5 && lava.BaseHealth == 5 && lava.HasTaunt && lava.Zone == p.BoardZone,
                "TID_714 enters play as a 3/5 Taunt minion");
            Check(p.HandZone.Count == handBefore - 1 && p.DeckZone.Count == deckBefore && p.UsedMana == 4,
                "TID_714 costs 4 and draws nothing");
            Check(p.Choice != null && g.GetPendingDecisions().Single().Options.Count == 3,
                "Dredge offers the three bottom cards as a choice");
            Check(p.Hero.Armor == 0, "no Armor is gained before the Dredge choice is answered");
            AnswerChoice(g, pick, "TID_714 pick " + pick);
            var chosen = bottom[pick];
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "Dredge choice completes");
            Check(p.DeckZone.Last() == chosen && p.DeckZone.Count == deckBefore, "chosen physical card is put on top of the deck");
            Check(p.Hero.Armor == expectedCosts[pick], "Armor equals the chosen card's Cost: " + expectedCosts[pick]);
            Check(g.HistoryFacts.Query.ArmorGains().Single().Amount == expectedCosts[pick] &&
                g.HistoryFacts.Query.ArmorGains().Single().EntityId == p.Hero.Id, "one Armor gain event for the chosen Cost");
            Check(top.Zone == p.DeckZone && p.HandZone.Count == handBefore - 1, "no card is drawn by Dredge or the Armor gain");
            if (pick == 0)
            {
                Check(chosen.Zone == p.DeckZone && chosen == p.DeckZone.Last(), "chosen minion stays in deck on top");
            }
            else if (pick == 1)
            {
                Check(((Weapon)chosen).Durability == 2 && ((Weapon)chosen).AttackDamage == 3, "chosen weapon keeps its stats in deck");
            }
            else
            {
                Check(((Spell)chosen).Card.Id == "CS2_029" && chosen.Cost == 4, "chosen spell stays in deck on top");
            }
        }

        // Higher Cost chosen card: 8-cost Ragnaros the Firelord gives 8 Armor.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var rag = ToDeck(p, "EX1_298");        // 8 cost
            ToDeck(p, "CS2_120");
            ToDeck(p, "CS2_182");
            Core2026Proof.Play(g, p, Lavagorger);
            AnswerChoice(g, 0, "TID_714 Ragnaros pick");
            Check(p.Hero.Armor == 8 && p.DeckZone.Last() == rag && rag.Cost == 8,
                "choosing an 8-cost card puts it on top and gains 8 Armor");
        }

        // 0-cost chosen card gives no Armor event.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var wisp = ToDeck(p, "CS2_231");       // 0 cost
            ToDeck(p, "CS2_120");
            ToDeck(p, "CS2_182");
            Core2026Proof.Play(g, p, Lavagorger);
            AnswerChoice(g, 0, "TID_714 Wisp pick");
            Check(p.Hero.Armor == 0 && p.DeckZone.Last() == wisp && g.HistoryFacts.Query.ArmorGains().Count() == 0,
                "choosing a 0-cost card gains 0 Armor and emits no Armor gain");
        }

        // Modified Cost in deck is used: a 4-cost card currently costing 3 gives 3 Armor.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var discount = ToHand(p, "CS2_029");   // any playable creator for the cost enchantment
            var reduced = ToDeck(p, "CS2_029");    // 4-cost spell -> 3
            ToDeck(p, "CS2_106");
            ToDeck(p, "CS2_120");
            Generic.AddEnchantmentBlock(g, Cards.FromId("DED_004e"), discount, reduced);
            Check(reduced.Cost == 3, "chosen card currently costs 3 in deck");
            Core2026Proof.Play(g, p, Lavagorger);
            AnswerChoice(g, 0, "TID_714 discounted pick");
            Check(p.Hero.Armor == 3 && p.DeckZone.Last() == reduced, "Armor uses the chosen card's current Cost (3)");
        }

        // Fewer than three cards in deck: only the existing bottom cards are offered.
        foreach (int count in new[] { 1, 2 })
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var cards = new List<IPlayable>();
            for (int i = 0; i < count; i++) cards.Add(ToDeck(p, i == 0 ? "CS2_200" : "CS2_029")); // 6-cost minion, 4-cost spell
            Core2026Proof.Play(g, p, Lavagorger);
            var decision = g.GetPendingDecisions().Single();
            Check(decision.Options.Count == count, "a " + count + "-card deck offers exactly " + count + " Dredge choices");
            AnswerChoice(g, count - 1, "TID_714 short deck " + count);
            int expected = count == 1 ? 6 : 4;
            Check(p.Hero.Armor == expected && p.DeckZone.Last() == cards[count - 1] && p.DeckZone.Count == count,
                "short deck: chosen card goes on top and grants its Cost in Armor (" + expected + ")");
        }

        // Empty deck: no Dredge choice, no Armor, no draw or fatigue; the Taunt body still enters play.
        {
            var g = Fight(history: true);
            var p = g.Player1;
            ClearDeck(p);
            int heroHealth = p.Hero.Health;
            Core2026Proof.Play(g, p, Lavagorger);
            var lava = p.BoardZone.Single(m => m.Card.Id == Lavagorger);
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && p.Hero.Armor == 0 && p.Hero.Health == heroHealth &&
                g.HistoryFacts.Query.ArmorGains().Count() == 0 && lava.HasTaunt && lava.Zone == p.BoardZone,
                "empty deck: Dredge offers nothing, no Armor, no fatigue, Taunt 3/5 still enters play");
        }

        // Clone, snapshot while the Dredge choice is pending, then finish all three identically.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var low = ToDeck(p, "CS2_171");        // 1-cost
            var axe = ToDeck(p, "CS2_106");        // 3-cost
            var fireball = ToDeck(p, "CS2_029");   // 4-cost
            ToDeck(p, "CS2_200");                  // top filler
            var lavaEntity = ToHand(p, Lavagorger);
            var clone = g.CloneExact(history: true);
            var cloneLava = (IPlayable)clone.IdEntityDic[lavaEntity.Id];
            Core2026Proof.PlayEntity(g, p, lavaEntity);
            Core2026Proof.PlayEntity(clone, clone.Player1, cloneLava);
            Check(p.Choice != null && clone.Player1.Choice != null && g.Resolution.HasSuspendedEffect && clone.Resolution.HasSuspendedEffect,
                "TID_714 Battlecry suspends on the Dredge choice in both games");
            var bytes = g.SaveSnapshot();
            var restored = Game.LoadSnapshot(bytes);
            Check(bytes.SequenceEqual(restored.SaveSnapshot()) && restored.GetPendingDecisions().Single().Options.Count == 3,
                "snapshot round-trips the pending Dredge decision");
            Check(clone.GetPendingDecisions().Single().Options.Select(o => o.OptionId).SequenceEqual(
                g.GetPendingDecisions().Single().Options.Select(o => o.OptionId)), "clone preserves the pending Dredge options");

            AnswerChoice(g, 2, "original TID_714 pick");
            AnswerChoice(clone, 2, "cloned TID_714 pick");
            AnswerChoice(restored, 2, "restored TID_714 pick");
            Check(p.Hero.Armor == 4 && p.DeckZone.Last() == fireball &&
                clone.Player1.Hero.Armor == 4 && clone.Player1.DeckZone.Last() == clone.IdEntityDic[fireball.Id] &&
                restored.Player1.Hero.Armor == 4 && restored.Player1.DeckZone.Last() == restored.IdEntityDic[fireball.Id],
                "original, exact clone and snapshot all finish Dredge and gain the same 4 Armor");
            Check(Canonical.State(g) == Canonical.State(clone), "resolving the pending Dredge+Battlecry is clone-exact");
            Check(Canonical.State(g) == Canonical.State(restored),
                "resolving the pending Dredge+Battlecry after snapshot restore matches the original");
            Check(low.Zone == p.DeckZone && axe.Zone == p.DeckZone && fireball.Zone == p.DeckZone,
                "unchosen bottom cards remain in the deck");
        }

        // Replayed/automatic battlecry resolves Dredge without a pending player choice (e.g. Shudderwock-style replay).
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var first = ToDeck(p, "CS2_200");      // 6-cost
            ToDeck(p, "CS2_120");
            ToDeck(p, "CS2_182");
            var lava = (Minion)ToHand(p, Lavagorger);
            Core2026Proof.PlayEntity(g, p, lava);
            Check(p.Choice != null, "first player Dredge is a normal choice");
            AnswerChoice(g, 0, "manual TID_714 pick");
            Check(p.Hero.Armor == 6 && p.DeckZone.Last() == first, "manual pick gives 6 Armor");
            // An automatic replay of the Battlecry (AutomaticDecisionTag) must resolve Dredge by itself.
            p[Generic.AutomaticDecisionTag] = 1;
            try
            {
                lava.ActivateTask(PowerActivation.POWER, null, 0, null, true);
                g.ProcessTasks();
                Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "automatic Battlecry resolves Dredge without a player choice");
            }
            finally { p[Generic.AutomaticDecisionTag] = 0; }
            Check(p.Hero.Armor > 6, "automatic replay of TID_714 gains Armor for its random Dredge pick");
        }
    }
}
