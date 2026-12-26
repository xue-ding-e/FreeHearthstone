using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// TITANS last-gap batch (WildTitansLastBatch): 混乱吞噬 TTN_932 + TTN_932e, 观察者奥尔加隆 TTN_717 + TTN_717t/t1/t2/t3,
// and 电流导联 YOG_522 + YOG_522e (ConductivityRules).
internal static class TitansLastProof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";              // Chillwind Yeti 4/5
    private const string Croc = "CS2_120";              // River Crocolisk 2/3
    private const string Ogre = "CS2_200";              // Boulderfist Ogre 6/7
    private const string Wisp = "CS2_231";              // Wisp 1/1
    private const string Elusive = "NEW1_023";          // Faerie Dragon 3/2, Can't be targeted by spells or Hero Powers
    private const string HarvestGolem = "EX1_556";      // Harvest Golem 2/3, Deathrattle: summon a 2/1 Damaged Golem
    private const string UnstableGhoul = "FP1_024";     // Unstable Ghoul 1/3 Taunt, Deathrattle: deal 1 damage to all minions
    private const string Brann = "LOE_077";             // Brann Bronzebeard: Battlecries trigger twice
    private const string ChaoticConsumption = "TTN_932";
    private const string Algalon = "TTN_717";
    private const string AlgalonVision = "TTN_717t";
    private const string KeepOnTop = "TTN_717t2";
    private const string PutOnBottom = "TTN_717t3";
    private const string NewReality = "TTN_717t1";
    // The official 37.2 overlay keeps the masked English word for Hero Power exactly as exported in facts.
    private const string AlgalonText = "<b>Battlecry:</b> Replace\nyour Hero Power with\nAlgalon's Vision.";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "titans-last: " + message);

    [GroupProof("titans-last")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_932 Chaotic Consumption", ChaoticConsumptionTargeting),
            ("TTN_932 deathrattle order and fizzle", ChaoticConsumptionDeathrattles),
            ("TTN_932 playability and target restrictions", ChaoticConsumptionRestrictions),
            ("TTN_932 clone, snapshot and canonical state", ChaoticConsumptionCanonical),
            ("TTN_717 Algalon the Observer / Algalon's Vision", AlgalonBattlecryAndChoice),
            ("TTN_717 Put on Bottom, empty deck, next turn and Brann", AlgalonPutOnBottomAndReuse),
            ("TTN_717 clone, snapshot and canonical state", AlgalonCanonical),
            ("YOG_522 Conductivity adjacent casts", ConductivityAdjacentCasts),
            ("YOG_522 one use, untargeted spell, hero target and turn expiry", ConductivityOneUseAndExpiry),
            ("YOG_522 restrictions and decision-spell snapshot", ConductivityRestrictionsAndCanonical),
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-last " + failure);
            throw new Exception("titans-last: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-last: TITANS last-gap batch registered and proven (TTN_932 Chaotic Consumption + TTN_932e Shattered; TTN_717 Algalon the Observer + TTN_717t Algalon's Vision + TTN_717t1/t2/t3; YOG_522 Conductivity + YOG_522e Conductive)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.WARLOCK, CardClass p2 = CardClass.MAGE)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        return game;
    }

    private static Card Body(string id)
    {
        var card = Cards.FromId(id);
        Check(card != null, "card definition missing: " + id);
        return card;
    }

    private static void PlayEntity(Game g, Controller p, IPlayable card, ICharacter target = null)
    {
        p.BaseMana = Math.Max(p.BaseMana, 10);
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing for " + card.Card.Id + (target == null ? "" : " -> " + target.Card?.Id));
        Check(g.Process(task), "play rejected for " + card.Card.Id);
    }

    private static PlayerTask[] PlayOptions(Controller p, IPlayable card) =>
        p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();

    private static PlayerTask HeroPowerOption(Controller p) =>
        p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);

    private static void ActivateHeroPower(Game g, Controller p, int expectedCost = 1)
    {
        var task = HeroPowerOption(p);
        Check(task != null, "hero power option is available");
        int used = p.UsedMana;
        Check(g.Process(task), "hero power activation accepted");
        Check(p.UsedMana == used + expectedCost, "hero power paid " + expectedCost + " Mana (used " + used + " -> " + p.UsedMana + ")");
    }

    private static int OfferId(Game g, Controller p, string cardId)
    {
        Check(p.Choice != null, "a choice is pending");
        var offer = p.Choice.Choices.Select(id => g.IdEntityDic[id]).FirstOrDefault(o => o.Card.Id == cardId);
        Check(offer != null, "choice offers " + cardId + " (offers: "
            + string.Join(",", p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id)) + ")");
        return offer.Id;
    }

    private static void Answer(Game g, Controller p, string cardId) => PlayerDecisionProof.Answer(g, OfferId(g, p, cardId));

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.SetasideZone.Add(c.DeckZone.Remove(card));
        for (int i = 0; i < ids.Length; i++) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        // Official 37.2.0.258741 zhCN catalog + facts/violet-hold-2026-09.json overlay:
        //   TTN_932  混乱吞噬 (Chaotic Consumption)  dbf 98030  1-mana Warlock Epic spell
        //   TTN_932e 破碎 (Shattered)                dbf 98031  Neutral enchantment, "Increased stats."
        //   TTN_717  观察者奥尔加隆 (Algalon the Observer) dbf 97617 4-mana Neutral Legendary 4/4
        //   TTN_717t 奥尔加隆的预见 (Algalon's Vision)     dbf 100045 1-mana Neutral Hero Power
        //   TTN_717t1 新的命运 (A New Reality)        dbf 100046 0-mana Neutral choice spell (legacy token)
        //   TTN_717t2 留在顶上！(Keep on Top!)        dbf 105643 0-mana Neutral choice spell
        //   TTN_717t3 放到底下！(Put on Bottom!)      dbf 105644 0-mana Neutral choice spell
        var consumption = Body(ChaoticConsumption);
        Check(consumption.AssetId == 98030 && consumption.Name == "Chaotic Consumption"
            && consumption.Type == CardType.SPELL && consumption.Class == CardClass.WARLOCK
            && consumption.Rarity == Rarity.EPIC && consumption.Cost == 1 && consumption.Collectible
            && (int)consumption.Set == Titans, "TTN_932 printed identity");
        Check(consumption.Implemented && consumption.ExcludeFromLegacyRandomPools
            && consumption[GameTag.SPELL_SCHOOL] == 0 && consumption[GameTag.DISCOVER] == 0
            && consumption[GameTag.BATTLECRY] == 0 && consumption[GameTag.DEATHRATTLE] == 0
            && consumption.Text == "Destroy a friendly minion to destroy an enemy minion.", "TTN_932 official text and implementation flags");
        Check(consumption.Power?.PowerTask is DecisionSpellTask && consumption.Power.Aura == null && consumption.Power.Trigger == null,
            "TTN_932 runs the registered DecisionSpellTask recipe only");
        Check(consumption.PlayRequirements.Count == 3
            && consumption.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && consumption.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && consumption.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET)
            && consumption.PlayAvailabilityPredicate != null,
            "TTN_932 requires a friendly minion play target and (via the availability predicate) a targetable enemy minion");
        Check(Cards.IsFormatLegal(consumption, FormatType.FT_WILD) && !Cards.IsFormatLegal(consumption, FormatType.FT_STANDARD),
            "TTN_932 is Wild-legal and Standard-illegal at 37.2");
        Check(CardClassRules.IsAllowedInDeck(consumption, CardClass.WARLOCK) && !CardClassRules.IsAllowedInDeck(consumption, CardClass.MAGE),
            "TTN_932 is Warlock-only");

        var shattered = Body("TTN_932e");
        Check(shattered.AssetId == 98031 && shattered.Name == "Shattered" && shattered.Type == CardType.ENCHANTMENT
            && shattered.Class == CardClass.NEUTRAL && !shattered.Collectible && (int)shattered.Set == Titans
            && shattered.Text == "Increased stats." && shattered.Implemented && shattered.ExcludeFromLegacyRandomPools
            && shattered.Power?.Enchant != null, "TTN_932e Shattered noncollectible script-tag stats enchantment registered");

        var algalon = Body(Algalon);
        Check(algalon.AssetId == 97617 && algalon.Name == "Algalon the Observer"
            && algalon.Type == CardType.MINION && algalon.Class == CardClass.NEUTRAL
            && algalon.Rarity == Rarity.LEGENDARY && algalon.Cost == 4 && algalon.ATK == 4 && algalon.Health == 4
            && algalon.Collectible && (int)algalon.Set == Titans, "TTN_717 printed identity");
        Check(algalon.Implemented && algalon.ExcludeFromLegacyRandomPools && algalon[GameTag.BATTLECRY] == 1
            && algalon[GameTag.ELITE] == 1 && algalon[GameTag.TRIGGER_VISUAL] == 0 && algalon.Text == AlgalonText
            && algalon.Power?.PowerTask is ReplaceHeroPower, "TTN_717 Battlecry replaces the hero power");
        Check(Cards.IsFormatLegal(algalon, FormatType.FT_WILD) && !Cards.IsFormatLegal(algalon, FormatType.FT_STANDARD),
            "TTN_717 is Wild-legal and Standard-illegal at 37.2");
        Check(CardClassRules.IsAllowedInDeck(algalon, CardClass.WARRIOR) && CardClassRules.IsAllowedInDeck(algalon, CardClass.WARLOCK)
            && CardClassRules.IsAllowedInDeck(algalon, CardClass.SHAMAN) && CardClassRules.IsAllowedInDeck(algalon, CardClass.MAGE),
            "TTN_717 is Neutral and may be played by every class");

        var vision = Body(AlgalonVision);
        Check(vision.AssetId == 100045 && vision.Name == "Algalon's Vision" && vision.Type == CardType.HERO_POWER
            && vision.Class == CardClass.NEUTRAL && vision.Rarity == Rarity.INVALID && vision.Cost == 1
            && !vision.Collectible && (int)vision.Set == Titans
            && vision.Text == "Look at the top card of\nyour opponent's deck.\nYou may put it on the bottom of their deck."
            && vision.Implemented && vision.ExcludeFromLegacyRandomPools
            && vision.Power?.PowerTask is SuspendableTask && vision.Power.Aura == null && vision.Power.Trigger == null,
            "TTN_717t Algalon's Vision 1-mana Neutral hero power with the registered suspendable choice recipe");

        var keep = Body(KeepOnTop);
        Check(keep.AssetId == 105643 && keep.Name == "Keep on Top!" && keep.Type == CardType.SPELL
            && keep.Class == CardClass.NEUTRAL && keep.Rarity == Rarity.INVALID && keep.Cost == 0 && !keep.Collectible
            && (int)keep.Set == Titans && keep.Text == "Keep <b>{0}</b> on the top of the opponent's deck."
            && keep.Implemented && keep.ExcludeFromLegacyRandomPools && keep.Power?.PowerTask == null,
            "TTN_717t2 Keep on Top! noncollectible choice card");
        var bottom = Body(PutOnBottom);
        Check(bottom.AssetId == 105644 && bottom.Name == "Put on Bottom!" && bottom.Type == CardType.SPELL
            && bottom.Class == CardClass.NEUTRAL && bottom.Rarity == Rarity.INVALID && bottom.Cost == 0 && !bottom.Collectible
            && (int)bottom.Set == Titans && bottom.Text == "Put <b>{0}</b> on the bottom of the opponent's deck."
            && bottom.Implemented && bottom.ExcludeFromLegacyRandomPools && bottom.Power?.PowerTask == null,
            "TTN_717t3 Put on Bottom! noncollectible choice card");
        var newReality = Body(NewReality);
        Check(newReality.AssetId == 100046 && newReality.Name == "A New Reality" && newReality.Type == CardType.SPELL
            && newReality.Class == CardClass.NEUTRAL && newReality.Rarity == Rarity.INVALID && newReality.Cost == 0
            && !newReality.Collectible && (int)newReality.Set == Titans
            && newReality.Text == "Put {0} on the bottom of the opponent's deck." && newReality.Implemented
            && newReality.ExcludeFromLegacyRandomPools && newReality.Power?.PowerTask == null,
            "TTN_717t1 A New Reality legacy choice token registered inert");
        var conductivity = Body("YOG_522");
        Check(conductivity.AssetId == 101097 && conductivity.Name == "Conductivity" && conductivity.Type == CardType.SPELL
            && conductivity.Class == CardClass.SHAMAN && conductivity.Rarity == Rarity.RARE && conductivity.Cost == 2
            && conductivity.Collectible && (int)conductivity.Set == Titans, "YOG_522 printed identity");
        Check(conductivity.Implemented && conductivity.ExcludeFromLegacyRandomPools && conductivity[GameTag.SPELL_SCHOOL] == 4
            && conductivity[GameTag.DISCOVER] == 0
            && conductivity.Text == "The next spell you cast\nthis turn also targets\nadjacent minions."
            && conductivity.Power?.PowerTask != null, "YOG_522 is a 2-mana Shaman Rare Nature spell with its script installed");
        Check(Cards.IsFormatLegal(conductivity, FormatType.FT_WILD) && !Cards.IsFormatLegal(conductivity, FormatType.FT_STANDARD),
            "YOG_522 is Wild-legal and Standard-illegal at 37.2");
        Check(CardClassRules.IsAllowedInDeck(conductivity, CardClass.SHAMAN) && !CardClassRules.IsAllowedInDeck(conductivity, CardClass.MAGE),
            "YOG_522 is Shaman-only");
        var conductive = Body("YOG_522e");
        Check(conductive.AssetId == 101098 && conductive.Name == "Conductive" && conductive.Type == CardType.ENCHANTMENT
            && conductive.Class == CardClass.SHAMAN && conductive.Rarity == Rarity.INVALID && !conductive.Collectible
            && (int)conductive.Set == Titans && conductive[GameTag.TRIGGER_VISUAL] == 1
            && conductive.Text == "Your next spell casts on adjacent minions."
            && conductive.Implemented && conductive.ExcludeFromLegacyRandomPools, "YOG_522e Conductive actor registered");
        Console.WriteLine("titans-last: registration ok for 3 collectible cards + 6 tokens/enchantments");
    }

    // ---------------------------------------------------------------- TTN_932 Chaotic Consumption

    private static void ChaoticConsumptionTargeting()
    {
        // Normal play: friendly Yeti is the play target; it is destroyed first and its death settles before the
        // enemy target is chosen. The second choice offers only the surviving targetable enemy minions.
        {
            var g = NewGame(seed: 101, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var ally = Summon(p, Yeti);
            var foe = Summon(enemy, Ogre);
            var bystander = Summon(enemy, Croc);
            var spell = Add(p, ChaoticConsumption);
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target?.Id == ally.Id,
                "Chaotic Consumption offers exactly one play target: the friendly minion (not the enemy minions or heroes)");
            PlayEntity(g, p, spell, ally);
            Check(ally.Zone == p.GraveyardZone && ally.IsDead && p.BoardZone.Count == 0,
                "the friendly Yeti is destroyed immediately");
            Check(p.UsedMana == 1 && spell.Zone != p.HandZone,
                "the 1-mana spell is paid and out of hand while its second target is chosen");
            Check(p.Choice != null && p.Choice.ChoiceType == ChoiceType.TARGET && p.Choice.Choices.Count == 2
                && p.Choice.Choices.Contains(foe.Id) && p.Choice.Choices.Contains(bystander.Id)
                && !p.Choice.Choices.Contains(ally.Id), "the second choice offers exactly the two surviving enemy minions");
            Check(foe.Zone == enemy.BoardZone && foe.Damage == 0 && bystander.Zone == enemy.BoardZone && bystander.Damage == 0
                && enemy.Hero.Damage == 0 && p.Hero.Damage == 0, "the enemy minions are untouched while the choice is open");
            PlayerDecisionProof.Answer(g, foe.Id);
            Check(foe.Zone == enemy.GraveyardZone && foe.IsDead, "the chosen enemy Ogre is destroyed");
            Check(bystander.Zone == enemy.BoardZone && bystander.Health == 3 && bystander.Damage == 0 && enemy.Hero.Damage == 0
                && p.Hero.Damage == 0, "the unchosen enemy Croc and both heroes are untouched");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && enemy.BoardZone.Count == 1,
                "the spell settles after the second destroy and leaves the unchosen enemy alive");
            Check(p.GraveyardZone.Contains(spell) && p.GraveyardZone.Contains(ally) && enemy.GraveyardZone.Contains(foe),
                "spell and both destroyed minions are in their owners' graveyards");
        }

        // Deathrattle of the sacrificed friendly minion resolves before the enemy target choice: Harvest Golem's
        // 2/1 Damaged Golem is already on the board when the enemy minion is chosen, and is never offered.
        {
            var g = NewGame(seed: 102, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var golem = Summon(p, HarvestGolem);
            var foe = Summon(enemy, Yeti);
            var spell = Add(p, ChaoticConsumption);
            PlayEntity(g, p, spell, golem);
            Check(golem.Zone == p.GraveyardZone && p.BoardZone.Count == 1,
                "the sacrificed Harvest Golem died and its Deathrattle summoned a token before the second target is chosen");
            var token = p.BoardZone[0];
            Check(token.Card.Id != HarvestGolem && token.AttackDamage == 2 && token.Health == 1 && token.Zone == p.BoardZone,
                "the summoned 2/1 Damaged Golem token is on the friendly board");
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == foe.Id,
                "the friend-only token is not offered: the only enemy Yeti is the second target");
            PlayerDecisionProof.Answer(g, foe.Id);
            Check(foe.Zone == enemy.GraveyardZone && token.Zone == p.BoardZone && token.Health == 1 && p.Choice == null,
                "the enemy Yeti is destroyed after the Deathrattle; the friendly token remains");
        }

        // Enemy Deathrattle: the destroyed enemy Harvest Golem summons its 2/1 Damaged Golem for the enemy.
        {
            var g = NewGame(seed: 103, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var ally = Summon(p, Yeti);
            var golem = Summon(enemy, HarvestGolem);
            var spell = Add(p, ChaoticConsumption);
            PlayEntity(g, p, spell, ally);
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == golem.Id,
                "the enemy Harvest Golem is the only enemy target");
            PlayerDecisionProof.Answer(g, golem.Id);
            Check(golem.Zone == enemy.GraveyardZone && enemy.BoardZone.Count == 1 && enemy.BoardZone[0].AttackDamage == 2
                && enemy.BoardZone[0].Health == 1 && enemy.BoardZone[0].Controller == enemy && p.Choice == null,
                "the destroyed enemy Harvest Golem's Deathrattle summons its 2/1 token for the enemy");
        }
    }

    private static void ChaoticConsumptionDeathrattles()
    {
        // A friendly Deathrattle that kills every enemy minion leaves no legal second target: the second destroy
        // fizzles, no target choice opens, and the spell still retires after resolving the first destroy.
        {
            var g = NewGame(seed: 111, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var ghoul = Summon(p, UnstableGhoul);
            var wisp = Summon(enemy, Wisp);
            var spell = Add(p, ChaoticConsumption);
            Check(PlayOptions(p, spell).Length == 1, "fixture: Unstable Ghoul + enemy Wisp is a legal play");
            PlayEntity(g, p, spell, ghoul);
            Check(ghoul.Zone == p.GraveyardZone && wisp.Zone == enemy.GraveyardZone && enemy.BoardZone.Count == 0,
                "the sacrificed Unstable Ghoul's Deathrattle killed the 1/1 Wisp before the second target is chosen");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && enemy.BoardZone.Count == 0,
                "with no enemy minion left the second destroy fizzles: no target prompt opens and the spell settles");
            Check(spell.Zone == p.GraveyardZone && p.UsedMana == 1 && p.BoardZone.Count == 0,
                "the spell is still spent and retired to the graveyard");
        }

        // A friendly Deathrattle that leaves an enemy minion alive: the surviving enemy (not the dead one) is the
        // second choice, and only the chosen one is destroyed.
        {
            var g = NewGame(seed: 112, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var ghoul = Summon(p, UnstableGhoul); // 1/3 Taunt, deathrattle 1 to all minions
            var weak = Summon(enemy, Wisp);       // 1/1 dies to the deathrattle
            var sturdy = Summon(enemy, Yeti);     // 4/5 survives with 1 damage
            var spell = Add(p, ChaoticConsumption);
            PlayEntity(g, p, spell, ghoul);
            Check(weak.Zone == enemy.GraveyardZone && sturdy.Zone == enemy.BoardZone && sturdy.Damage == 1,
                "the ghoul's Deathrattle killed the Wisp and damaged the Yeti before the second target choice");
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == sturdy.Id,
                "the second choice offers only the surviving enemy Yeti; the dead Wisp is not offered");
            PlayerDecisionProof.Answer(g, sturdy.Id);
            Check(sturdy.Zone == enemy.GraveyardZone && enemy.BoardZone.Count == 0 && p.Choice == null
                && p.GraveyardZone.Contains(ghoul), "the surviving enemy Yeti is destroyed by the second step");
        }
    }

    private static void ChaoticConsumptionRestrictions()
    {
        // No friendly minion: no play option.
        {
            var g = NewGame(seed: 121, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            Summon(enemy, Yeti);
            var spell = Add(p, ChaoticConsumption);
            Check(PlayOptions(p, spell).Length == 0, "with no friendly minion Chaotic Consumption has no play option");
            Check(!g.Process(PlayCardTask.Any(p, spell, target: enemy.BoardZone[0])),
                "forcing the spell without a friendly target is rejected");
            Check(p.UsedMana == 0 && spell.Zone == p.HandZone, "the rejected play costs no Mana and leaves the spell in hand");
        }

        // No enemy minion: no play option even with a friendly minion.
        {
            var g = NewGame(seed: 122, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var ally = Summon(p, Yeti);
            var spell = Add(p, ChaoticConsumption);
            Check(PlayOptions(p, spell).Length == 0, "with no enemy minion Chaotic Consumption has no play option even with a friendly minion");
        }

        // Enemy only Elusive: no targetable enemy minion, so no play option (the friendly target alone is not enough).
        {
            var g = NewGame(seed: 123, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var ally = Summon(p, Yeti);
            var elusive = Summon(enemy, Elusive);
            var spell = Add(p, ChaoticConsumption);
            Check(elusive.CantBeTargetedBySpells, "fixture: Faerie Dragon is Elusive");
            Check(PlayOptions(p, spell).Length == 0, "an Elusive-only enemy board gives Chaotic Consumption no play option");
        }

        // Friendly only Elusive: the friendly target cannot be chosen either, so no play option.
        {
            var g = NewGame(seed: 124, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var elusive = Summon(p, Elusive);
            var foe = Summon(enemy, Yeti);
            var spell = Add(p, ChaoticConsumption);
            Check(PlayOptions(p, spell).Length == 0, "an Elusive-only friendly board gives Chaotic Consumption no play option");
        }

        // Friendly Yeti + enemy Yeti + enemy Elusive: the play target is only the friendly Yeti; after it dies the
        // second choice offers only the targetable enemy Yeti, never the Elusive Faerie Dragon.
        {
            var g = NewGame(seed: 125, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var ally = Summon(p, Yeti);
            var foe = Summon(enemy, Yeti);
            var elusive = Summon(enemy, Elusive);
            var spell = Add(p, ChaoticConsumption);
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target?.Id == ally.Id,
                "only the friendly minion is a legal play target; enemy minions and heroes are not");
            PlayEntity(g, p, spell, ally);
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == foe.Id
                && !p.Choice.Choices.Contains(elusive.Id),
                "the Elusive enemy Faerie Dragon is never offered as the second target");
            PlayerDecisionProof.Answer(g, foe.Id);
            Check(foe.Zone == enemy.GraveyardZone && elusive.Zone == enemy.BoardZone && elusive.Damage == 0,
                "only the chosen targetable enemy Yeti is destroyed; the Elusive Faerie Dragon is untouched");
        }

        // A second copy of the spell still works normally (no stale per-card recipe state) and the enemy target
        // prompt is a fresh TARGET choice.
        {
            var g = NewGame(seed: 126, p1: CardClass.WARLOCK);
            var p = g.Player1;
            var enemy = g.Player2;
            var a1 = Summon(p, Yeti);
            var a2 = Summon(p, Croc);
            var e1 = Summon(enemy, Yeti);
            var e2 = Summon(enemy, Ogre);
            var first = Add(p, ChaoticConsumption);
            PlayEntity(g, p, first, a1);
            Check(p.Choice != null && p.Choice.Choices.Count == 2, "first spell offers both enemies");
            PlayerDecisionProof.Answer(g, e1.Id);
            Check(a1.Zone == p.GraveyardZone && e1.Zone == enemy.GraveyardZone && p.Choice == null, "first spell resolved");
            var second = Add(p, ChaoticConsumption);
            PlayEntity(g, p, second, a2);
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == e2.Id,
                "the second copy offers only the remaining enemy");
            PlayerDecisionProof.Answer(g, e2.Id);
            Check(a2.Zone == p.GraveyardZone && e2.Zone == enemy.GraveyardZone && p.Choice == null
                && p.BoardZone.Count == 0 && enemy.BoardZone.Count == 0, "both copies destroyed one friendly and one enemy each");
        }
    }

    private static void ChaoticConsumptionCanonical()
    {
        var g = NewGame(seed: 131, p1: CardClass.WARLOCK);
        var p = g.Player1;
        var enemy = g.Player2;
        var ally = Summon(p, Yeti);
        var foe = Summon(enemy, Ogre);
        var other = Summon(enemy, Croc);
        var spell = Add(p, ChaoticConsumption);
        PlayEntity(g, p, spell, ally);
        Check(p.Choice != null && p.Choice.Choices.Count == 2 && ally.Zone == p.GraveyardZone,
            "fixture: spell suspended on the second target after destroying the friendly Yeti");
        string state = Canonical.State(g), recorded = Canonical.RecordedState(g);
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g),
            ("CloneExact", g.CloneExact(history: true)),
            ("snapshot", Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools)),
        };
        foreach (var (label, copy) in branches.Skip(1))
        {
            Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                label + ": pending Chaotic Consumption target choice keeps canonical and recorded state byte-identical");
            Check(copy.Player1.Choice != null && copy.Player1.Choice.Choices.Count == 2
                && copy.Player1.Choice.Choices.Contains(foe.Id) && copy.Player1.Choice.Choices.Contains(other.Id),
                label + ": the copied pending choice offers the same two enemy minions");
        }
        foreach (var (label, copy) in branches)
        {
            PlayerDecisionProof.Answer(copy, foe.Id);
            Check(copy.Player2.GraveyardZone.Any(m => m.Id == foe.Id) && copy.Player2.BoardZone.Count == 1
                && copy.Player2.BoardZone[0].Id == other.Id && copy.Player1.GraveyardZone.Any(m => m.Id == ally.Id)
                && copy.Player1.Choice == null, label + ": answering the copied choice destroys the same enemy Ogre");
        }
        Check(branches.All(b => Canonical.State(b.Copy) == Canonical.State(g) && Canonical.RecordedState(b.Copy) == Canonical.RecordedState(g)),
            "original, CloneExact and snapshot reach the same canonical/recorded state after the same second-target answer");
    }

    // ---------------------------------------------------------------- TTN_717 Algalon the Observer

    private static void AlgalonBattlecryAndChoice()
    {
        // Battlecry replaces the Warrior's Tank Up! with the 1-mana Neutral Algalon's Vision; the old power is set
        // aside. Activating it offers exactly Keep on Top! and Put on Bottom! (never the legacy A New Reality).
        var g = NewGame(seed: 141, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
        var p = g.Player1;
        var enemy = g.Player2;
        SetDeck(enemy, Wisp, Croc, Yeti, Ogre); // index 0 bottom = Wisp, TopCard = Ogre
        var top = enemy.DeckZone.TopCard;
        var second = enemy.DeckZone[enemy.DeckZone.Count - 2];
        Check(top.Card.Id == Ogre && second.Card.Id == Yeti && enemy.DeckZone.Count == 4, "fixture: opponent deck top Ogre, second Yeti, bottom Wisp");
        Check(p.Hero.HeroPower.Card.Id != AlgalonVision && p.Hero.HeroPower.Cost == 2, "fixture: Warrior begins with Tank Up! (2 Mana)");
        var algalon = Add(p, Algalon);
        PlayEntity(g, p, algalon);
        Check(p.UsedMana == 4 && algalon.Zone == p.BoardZone, "Algalon is a 4-mana 4/4 on the board");
        Check(p.Hero.HeroPower.Card.Id == AlgalonVision && p.Hero.HeroPower.Card.Type == CardType.HERO_POWER
            && p.Hero.HeroPower.Card.Class == CardClass.NEUTRAL && p.Hero.HeroPower.Cost == 1
            && p.Hero.HeroPower.Controller == p, "Battlecry replaced the hero power with the 1-mana Neutral Algalon's Vision");
        Check(p.SetasideZone.Any(e => e.Card.Type == CardType.HERO_POWER && e.Card.Id != AlgalonVision),
            "the old Tank Up! hero power was set aside, not destroyed");
        Check(p.HeroPowers.Count() == 1 && p.HeroPowers.Single().Card.Id == AlgalonVision,
            "only one hero power is installed after the replacement");
        Check(enemy.DeckZone.TopCard.Id == top.Id && enemy.DeckZone.Count == 4, "the opponent deck is untouched by the Battlecry");

        var hpOption = HeroPowerOption(p);
        Check(hpOption != null && p.Hero.HeroPower.IsPlayable && !p.Hero.HeroPower.IsExhausted,
            "Algalon's Vision is an available, unexhausted hero power option");
        ActivateHeroPower(g, p);
        Check(p.UsedMana == 5, "hero power cost 1 Mana after the 4-mana Algalon");
        Check(p.Hero.HeroPower.IsExhausted && HeroPowerOption(p) == null, "the hero power is exhausted and cannot be used twice this turn");
        Check(p.Choice != null && p.Choice.Choices.Count == 2, "Algalon's Vision opens a two-card choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToArray();
        Check(offers.Contains(KeepOnTop) && offers.Contains(PutOnBottom) && !offers.Contains(NewReality),
            "the choice offers exactly Keep on Top! and Put on Bottom!; the legacy A New Reality is not offered");
        Check(enemy.DeckZone.TopCard.Id == top.Id && enemy.DeckZone.Count == 4,
            "looking at the top card does not move it before the choice is answered");
        int keepId = OfferId(g, p, KeepOnTop);
        PlayerDecisionProof.Answer(g, keepId);
        Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "the choice settles after answering Keep on Top!");
        Check(enemy.DeckZone.TopCard.Id == top.Id && enemy.DeckZone[enemy.DeckZone.Count - 2].Id == second.Id
            && enemy.DeckZone.Count == 4, "Keep on Top! leaves the looked-at Ogre on top and the deck order unchanged");
        Check(enemy.DeckZone[0].Card.Id == Wisp && enemy.DeckZone[1].Card.Id == Croc && enemy.DeckZone[2].Card.Id == Yeti
            && enemy.DeckZone[3].Card.Id == Ogre, "the deck still holds the same four cards in the same order");
        Check(p.GraveyardZone.Count(c => c.Card.Id == KeepOnTop || c.Card.Id == PutOnBottom) == 2,
            "both private choice offers are moved to the graveyard when the answer resolves");
        Check(p.Hero.HeroPower.Card.Id == AlgalonVision, "the replaced hero power remains Algalon's Vision");
    }

    private static void AlgalonPutOnBottomAndReuse()
    {
        // Put on Bottom! moves the looked-at physical card to DeckZone index 0 (the bottom); the card behind it
        // becomes the new top, deck count/other cards are unchanged, and the card is not drawn/discarded.
        {
            var g = NewGame(seed: 151, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            SetDeck(enemy, Wisp, Croc, Yeti, Ogre); // bottom Wisp, ..., top Ogre
            var top = enemy.DeckZone.TopCard;
            int topId = top.Id;
            var algalon = Add(p, Algalon);
            PlayEntity(g, p, algalon);
            ActivateHeroPower(g, p);
            Check(p.Choice != null, "Put on Bottom! scenario: choice is pending");
            Answer(g, p, PutOnBottom);
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "the Put on Bottom! choice settles");
            Check(enemy.DeckZone.Count == 4 && enemy.DeckZone[0].Id == topId && enemy.DeckZone[0].Card.Id == Ogre,
                "the looked-at Ogre is now the bottom card (DeckZone index 0), same physical entity");
            Check(enemy.DeckZone.TopCard.Card.Id == Yeti && enemy.DeckZone.TopCard.Id == enemy.DeckZone[3].Id,
                "the card that was behind it (Yeti) is now the top card");
            Check(enemy.DeckZone[1].Card.Id == Wisp && enemy.DeckZone[2].Card.Id == Croc,
                "the other deck cards keep their relative order");
            Check(enemy.HandZone.All(c => c.Id != topId) && enemy.GraveyardZone.All(c => c.Id != topId),
                "the bottomed card was neither drawn nor discarded/burned");
            Check(p.GraveyardZone.Count(c => c.Card.Id == KeepOnTop || c.Card.Id == PutOnBottom) == 2,
                "both private offers are in the graveyard after Put on Bottom!");
            Check(p.Hero.HeroPower.IsExhausted, "the hero power remains exhausted for this turn");
        }

        // Each turn the replaced power refreshes and can be used again; the second use sees the new top card.
        {
            var g = NewGame(seed: 152, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            SetDeck(enemy, Wisp, Croc, Yeti, Ogre); // top Ogre
            PlayEntity(g, p, Add(p, Algalon));
            ActivateHeroPower(g, p);
            Answer(g, p, KeepOnTop);
            Check(p.Hero.HeroPower.IsExhausted && HeroPowerOption(p) == null, "the hero power is spent this turn");
            Check(enemy.DeckZone.TopCard.Card.Id == Ogre, "Keep on Top! kept the Ogre on top before the opponent's turn");
            End(g); // Warrior ends; Mage turn starts (Mage draws the Ogre at turn start unless hand full)
            End(g); // Mage ends; Warrior turn starts
            Check(g.CurrentPlayer == p, "fixture: back to the Warrior's turn");
            Check(p.Hero.HeroPower.Card.Id == AlgalonVision && !p.Hero.HeroPower.IsExhausted,
                "Algalon's Vision persists across turns and refreshes at the start of the next turn");
            var hpOption = HeroPowerOption(p);
            Check(hpOption != null, "the refreshed hero power is offered again next turn");
            var currentTop = enemy.DeckZone.TopCard;
            int deckBefore = enemy.DeckZone.Count;
            Check(currentTop != null, "fixture: opponent has cards left after their turn-start draw");
            ActivateHeroPower(g, p);
            Check(p.Choice != null && p.Choice.Choices.Count == 2, "the second activation opens the same two-card choice");
            Answer(g, p, PutOnBottom);
            Check(enemy.DeckZone.Count == deckBefore && enemy.DeckZone[0].Id == currentTop.Id && p.Choice == null,
                "the second turn's Put on Bottom! moves that turn's looked-at top card to the bottom");
        }

        // Empty opponent deck: the hero power can still be activated for 1 Mana; nothing is offered or moved, the
        // power still exhausts and no hero power/offer entity leaks into a graveyard.
        {
            var g = NewGame(seed: 153, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            SetDeck(enemy);
            Check(enemy.DeckZone.IsEmpty, "fixture: opponent deck is empty");
            PlayEntity(g, p, Add(p, Algalon));
            Check(p.Hero.HeroPower.Card.Id == AlgalonVision && p.Hero.HeroPower.Cost == 1,
                "Algalon replaced the Shaman's hero power with the 1-mana Neutral Algalon's Vision");
            var task = HeroPowerOption(p);
            Check(task != null, "the hero power is available even with an empty opponent deck");
            int used = p.UsedMana;
            Check(g.Process(task), "activating Algalon's Vision with an empty opponent deck is accepted");
            Check(p.UsedMana == used + 1 && p.Hero.HeroPower.IsExhausted, "it still costs 1 Mana and exhausts");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && p.Hero.HeroPower.Card.Id == AlgalonVision,
                "an empty opponent deck shows no choice and leaves the hero power installed");
            Check(p.GraveyardZone.All(c => c.Card.Id != KeepOnTop && c.Card.Id != PutOnBottom),
                "no choice offer entity is created for an empty deck");
        }

        // Brann repeats the Battlecry: a second ReplaceHeroPower installs a fresh copy of the same power, never two
        // active powers or two choices; one activation still offers exactly two cards.
        {
            var g = NewGame(seed: 154, p1: CardClass.WARLOCK, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            Summon(p, Brann);
            SetDeck(enemy, Wisp, Croc, Yeti, Ogre);
            PlayEntity(g, p, Add(p, Algalon));
            Check(p.Hero.HeroPower.Card.Id == AlgalonVision && p.HeroPowers.Count() == 1
                && p.HeroPowers.Single().Card.Id == AlgalonVision, "Brann's repeated Battlecry leaves exactly one Algalon's Vision installed");
            Check(p.SetasideZone.Count(e => e.Card.Type == CardType.HERO_POWER) == 2,
                "both replaced powers (the Warlock's original Life Tap and the first copy of Algalon's Vision) are set aside");
            Check(p.Hero.HeroPower.Cost == 1 && p.Hero.HeroPower.IsPlayable, "the final installed power is a fresh, playable 1-mana copy");
            ActivateHeroPower(g, p);
            Check(p.Choice != null && p.Choice.Choices.Count == 2, "one activation opens exactly one two-card choice");
            var top = enemy.DeckZone.TopCard;
            Answer(g, p, PutOnBottom);
            Check(p.Choice == null && enemy.DeckZone[0].Id == top.Id && enemy.DeckZone.TopCard.Card.Id == Yeti,
                "the single choice resolves normally after the repeated Battlecry");
        }
    }

    private static void AlgalonCanonical()
    {
        // After Battlecry replacement the hero power/clone/snapshot are equivalent.
        {
            var g = NewGame(seed: 161, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            SetDeck(enemy, Wisp, Croc, Yeti, Ogre);
            PlayEntity(g, p, Add(p, Algalon));
            string before = Canonical.State(g), beforeRecorded = Canonical.RecordedState(g);
            foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools)) })
            {
                Check(copy.Player1.Hero.HeroPower.Card.Id == AlgalonVision && copy.Player1.Hero.HeroPower.Cost == 1,
                    label + ": the replaced hero power survives cloning/snapshot");
                Check(Canonical.State(copy) == before && Canonical.RecordedState(copy) == beforeRecorded,
                    label + ": state after the hero-power replacement is canonical/recorded byte-identical");
            }
        }

        // Pending hero-power choice: clone/snapshot while the two-card choice is open; every branch answers Put on
        // Bottom! and bottoms the same looked-at card, reaching the same canonical/recorded state.
        {
            var g = NewGame(seed: 162, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            SetDeck(enemy, Wisp, Croc, Yeti, Ogre);
            var top = enemy.DeckZone.TopCard;
            PlayEntity(g, p, Add(p, Algalon));
            ActivateHeroPower(g, p);
            Check(p.Choice != null && p.Choice.Choices.Count == 2, "fixture: pending Algalon's Vision choice");
            string state = Canonical.State(g), recorded = Canonical.RecordedState(g);
            var branches = new List<(string Label, Game Copy)>
            {
                ("original", g),
                ("CloneExact", g.CloneExact(history: true)),
                ("snapshot", Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools)),
            };
            foreach (var (label, copy) in branches.Skip(1))
            {
                Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                    label + ": pending Algalon's Vision choice keeps canonical and recorded state byte-identical");
                Check(copy.Player1.Choice != null && copy.Player1.Choice.Choices.Count == 2
                    && copy.Player1.Choice.Choices.Select(id => copy.IdEntityDic[id].Card.Id).OrderBy(id => id)
                        .SequenceEqual(new[] { KeepOnTop, PutOnBottom }.OrderBy(id => id)),
                    label + ": the copied pending hero-power choice offers the same two cards");
                Check(copy.Player1.Hero.HeroPower.Card.Id == AlgalonVision && copy.Player1.Hero.HeroPower.IsExhausted,
                    label + ": Algalon's Vision is installed and exhausted in the copy");
            }
            foreach (var (label, copy) in branches)
            {
                PlayerDecisionProof.Answer(copy, OfferId(copy, copy.Player1, PutOnBottom));
                Check(copy.Player2.DeckZone.Count == 4 && copy.Player2.DeckZone[0].Id == top.Id
                    && copy.Player2.DeckZone.TopCard.Card.Id == Yeti && copy.Player1.Choice == null
                    && !copy.Resolution.HasSuspendedEffect, label + ": answering the copied choice bottoms the same Ogre");
            }
            Check(branches.All(b => Canonical.State(b.Copy) == Canonical.State(g) && Canonical.RecordedState(b.Copy) == Canonical.RecordedState(g)),
                "original, CloneExact and snapshot reach the same canonical/recorded state after the same hero-power answer");
        }
    }

    // ---------------------------------------------------------------- YOG_522 Conductivity

    private const string Bolt = "EX1_238"; // Lightning Bolt (Lightning Bolt): 1-mana Shaman spell, Deal $3 damage. Overload: (1).

    private static bool HasConductiveActor(Controller c) =>
        c.AppliedEnchantments?.Any(e => e.Card.Id == "YOG_522e") == true;

    private static void ConductivityAdjacentCasts()
    {
        // Normal: Conductivity arms the controller; the next spell (Lightning Bolt on the middle Ogre) also hits the
        // two adjacent minions (left Yeti and right Croc) for the same 3 damage. The actor is consumed by that spell.
        {
            var g = NewGame(seed: 201, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);   // 4/5
            var mid = Summon(enemy, Ogre);    // 6/7, middle target
            var right = Summon(enemy, Croc);  // 2/3
            var conductivity = Add(p, "YOG_522");
            var bolt = Add(p, Bolt);
            PlayEntity(g, p, conductivity);
            Check(conductivity.Zone == p.GraveyardZone && p.UsedMana == 2, "Conductivity costs 2 Mana and retires to the graveyard");
            Check(HasConductiveActor(p) && g.OneTurnEffectEnchantments.Any(e => e.Card.Id == "YOG_522e"),
                "YOG_522e Conductive is attached to the controller and scheduled to expire at the end of the turn");
            var actor = p.AppliedEnchantments.First(e => e.Card.Id == "YOG_522e");
            Check(actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == g.Turn, "the actor is stamped with the cast turn");
            Check(left.Damage == 0 && mid.Damage == 0 && right.Damage == 0, "no minion is damaged before the next spell");

            PlayEntity(g, p, bolt, mid);
            Check(mid.Damage == 3 && mid.Health == 4 && mid.Zone == enemy.BoardZone, "the chosen middle Ogre takes 3 damage (6/7 -> 6/4)");
            Check(left.Damage == 3 && left.Health == 2 && left.Zone == enemy.BoardZone, "the left-adjacent Yeti also takes 3 damage (4/5 -> 4/2)");
            Check(right.Zone == enemy.GraveyardZone && right.IsDead, "the right-adjacent 2/3 Croc also takes 3 damage and dies");
            Check(enemy.Hero.Damage == 0 && p.Hero.Damage == 0, "neither hero is hit by the extra casts");
            Check(bolt.Zone == p.GraveyardZone && !HasConductiveActor(p),
                "the Lightning Bolt retired and consumed the Conductivity actor");
            Check(enemy.BoardZone.Count == 2 && enemy.BoardZone.ToArray().Select(m => m.Id).OrderBy(id => id)
                .SequenceEqual(new[] { left.Id, mid.Id }.OrderBy(id => id)), "the two surviving enemies remain on the board");

            // One use only: the following spell this turn hits only its own target.
            var second = Add(p, Bolt);
            PlayEntity(g, p, second, left);
            Check(left.Zone == enemy.GraveyardZone, "the second Lightning Bolt kills the Yeti (it had 2 Health left)");
            Check(mid.Damage == 3 && mid.Health == 4, "the second spell is not conducted: the adjacent Ogre takes no further damage");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "no prompt or suspended effect is left behind");
        }

        // Spell Damage applies to each of the three hits (the recast copies keep the same controller and card).
        {
            var g = NewGame(seed: 202, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);
            var mid = Summon(enemy, Ogre);
            var right = Summon(enemy, Croc);
            p[GameTag.SPELLPOWER] = 1;
            PlayEntity(g, p, Add(p, "YOG_522"));
            PlayEntity(g, p, Add(p, Bolt), mid);
            Check(mid.Damage == 4 && left.Damage == 4 && right.Zone == enemy.GraveyardZone,
                "Spell Damage +1 scales the original hit and both adjacent recasts: 4 to Ogre, 4 to Yeti, lethal 4 to Croc");
        }

        // Edge neighbours: an end minion has only one adjacent minion; the other side of the board is never crossed.
        {
            var g = NewGame(seed: 203, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);
            var mid = Summon(enemy, Ogre);
            PlayEntity(g, p, Add(p, "YOG_522"));
            PlayEntity(g, p, Add(p, Bolt), mid); // rightmost: only the left Yeti is adjacent
            Check(mid.Damage == 3 && left.Damage == 3, "an end-position target conducts only to its single adjacent minion");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "the end-position cast settles cleanly");

            var g2 = NewGame(seed: 204, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p2 = g2.Player1;
            var enemy2 = g2.Player2;
            var ally = Summon(p2, Yeti);
            var e1 = Summon(enemy2, Croc);
            var e2 = Summon(enemy2, Ogre);
            PlayEntity(g2, p2, Add(p2, "YOG_522"));
            PlayEntity(g2, p2, Add(p2, Bolt), e1); // leftmost enemy: only the Ogre is adjacent; the friendly Yeti is not
            Check(e1.Zone == enemy2.GraveyardZone && e2.Damage == 3 && ally.Damage == 0,
                "adjacency never crosses the board: a friendly minion on the other side is not hit");
        }
    }

    private static void ConductivityOneUseAndExpiry()
    {
        // The next spell may be untargeted: it consumes the actor but has no minion target to conduct to.
        {
            var g = NewGame(seed: 211, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);
            var mid = Summon(enemy, Ogre);
            var right = Summon(enemy, Croc);
            PlayEntity(g, p, Add(p, "YOG_522"));
            var whirlwind = Add(p, "EX1_400");
            var options = PlayOptions(p, whirlwind);
            Check(options.Length == 1 && options[0].Target == null, "fixture: Whirlwind is an untargeted spell option");
            PlayEntity(g, p, whirlwind);
            Check(!HasConductiveActor(p), "the next spell (untargeted Whirlwind) consumes the Conductive actor");
            Check(left.Damage == 1 && mid.Damage == 1 && right.Damage == 1, "Whirlwind itself hits every minion once for 1");
            var bolt = Add(p, Bolt);
            PlayEntity(g, p, bolt, mid);
            Check(mid.Damage == 4 && left.Damage == 1 && right.Damage == 1 && right.Zone == enemy.BoardZone,
                "the spell after an untargeted next spell is not conducted: only the Ogre takes the 3 damage");
        }

        // A hero is not a minion: the next spell targets only the enemy hero; the actor is consumed and no adjacent
        // minions are damaged. The following spell is not conducted either.
        {
            var g = NewGame(seed: 212, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);
            var mid = Summon(enemy, Ogre);
            var right = Summon(enemy, Croc);
            PlayEntity(g, p, Add(p, "YOG_522"));
            PlayEntity(g, p, Add(p, Bolt), enemy.Hero);
            Check(enemy.Hero.Health == 27 && left.Damage == 0 && mid.Damage == 0 && right.Damage == 0,
                "a spell aimed at the enemy hero deals 3 to the hero and nothing to the minions around it");
            Check(!HasConductiveActor(p), "a hero target still consumes the actor");
            PlayEntity(g, p, Add(p, Bolt), mid);
            Check(mid.Damage == 3 && left.Damage == 0 && right.Damage == 0,
                "the next spell after a hero-targeted spell is not conducted");
        }

        // "This turn": the actor expires at the end of the caster's turn even without another spell being cast.
        {
            var g = NewGame(seed: 213, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);
            var mid = Summon(enemy, Ogre);
            var right = Summon(enemy, Croc);
            PlayEntity(g, p, Add(p, "YOG_522"));
            Check(HasConductiveActor(p), "fixture: the actor is armed on the Shaman's turn");
            End(g);
            Check(!HasConductiveActor(p) && g.OneTurnEffectEnchantments.All(e => e.Card.Id != "YOG_522e"),
                "the Conductive actor is removed at the end of the Shaman's turn");
            End(g);
            Check(g.CurrentPlayer == p && !HasConductiveActor(p), "fixture: back to the Shaman's next turn with no actor");
            PlayEntity(g, p, Add(p, Bolt), mid);
            Check(mid.Damage == 3 && left.Damage == 0 && right.Damage == 0,
                "a spell cast on the next turn is not conducted: the previous turn's actor expired");
        }

        // Casting Conductivity a second time: the first actor is consumed by the second Conductivity itself (a spell
        // with no minion target), and the second resolution arms one fresh actor for the next spell.
        {
            var g = NewGame(seed: 214, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);
            var mid = Summon(enemy, Ogre);
            var right = Summon(enemy, Croc);
            PlayEntity(g, p, Add(p, "YOG_522"));
            PlayEntity(g, p, Add(p, "YOG_522"));
            Check(p.AppliedEnchantments.Count(e => e.Card.Id == "YOG_522e") == 1,
                "casting Conductivity twice leaves exactly one Conductive actor armed");
            PlayEntity(g, p, Add(p, Bolt), mid);
            Check(mid.Damage == 3 && left.Damage == 3 && right.Zone == enemy.GraveyardZone,
                "the next spell is conducted exactly once (no stacked double cast)");
            Check(!HasConductiveActor(p), "the single actor is consumed by that spell");
        }
    }

    private static void ConductivityRestrictionsAndCanonical()
    {
        // Adjacent Elusive minion: it is not a legal target for the spell and is skipped; the other neighbour is hit.
        {
            var g = NewGame(seed: 221, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var left = Summon(enemy, Yeti);
            var mid = Summon(enemy, Ogre);
            var elusive = Summon(enemy, Elusive); // NEW1_023 Faerie Dragon, Can't be targeted by spells or Hero Powers
            PlayEntity(g, p, Add(p, "YOG_522"));
            PlayEntity(g, p, Add(p, Bolt), mid);
            Check(mid.Damage == 3 && left.Damage == 3, "the target and its targetable left neighbour both take 3");
            Check(elusive.Damage == 0 && elusive.Health == 2 && elusive.Zone == enemy.BoardZone,
                "the adjacent Elusive Faerie Dragon is not a legal target and takes no damage");
            Check(!HasConductiveActor(p) && p.Choice == null, "the illegal neighbour is simply skipped and the spell settles");
        }

        // Snapshot before the original spell resolves: the 2/3 middle Croc dies to the original 3 damage, but its two
        // neighbours (Yeti left, Ogre right) were adjacent when the spell was cast and both still take 3.
        {
            var g = NewGame(seed: 222, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var yeti = Summon(enemy, Yeti);
            var croc = Summon(enemy, Croc);
            var ogre = Summon(enemy, Ogre);
            PlayEntity(g, p, Add(p, "YOG_522"));
            PlayEntity(g, p, Add(p, Bolt), croc);
            Check(croc.Zone == enemy.GraveyardZone && croc.IsDead, "the original Lightning Bolt kills the middle 2/3 Croc");
            Check(yeti.Damage == 3 && yeti.Zone == enemy.BoardZone && ogre.Damage == 3 && ogre.Zone == enemy.BoardZone,
                "the neighbours snapshotted before the Croc died both take 3 damage (4/5 -> 4/2 and 6/7 -> 6/4)");
            Check(enemy.BoardZone.Count == 2 && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "the dead centre is gone and the conducted spell settles with the two survivors");
        }

        // A decision spell as the next spell: Flame Shock BE_302 on the middle enemy Yeti applies its first 2 damage,
        // then waits for the second target choice. The adjacency snapshot (Ogre left, Wisp right) is stored on the
        // resolving spell entity as private tags; CloneExact and SaveSnapshot/LoadSnapshot while the choice is open
        // preserve it. After the answer, the original spell finishes and the recasts hit the surviving neighbours.
        {
            var g = NewGame(seed: 223, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
            var p = g.Player1;
            var enemy = g.Player2;
            var ogre = Summon(enemy, Ogre);  // left neighbour 6/7
            var yeti = Summon(enemy, Yeti);  // middle target 4/5
            var wisp = Summon(enemy, Wisp);  // right neighbour 1/1
            PlayEntity(g, p, Add(p, "YOG_522"));
            Check(HasConductiveActor(p), "fixture: Conductivity armed before the decision spell");
            var flame = Add(p, "BE_302");
            PlayEntity(g, p, flame, yeti);
            Check(!HasConductiveActor(p), "the decision spell consumed the Conductive actor");
            Check(yeti.Damage == 2 && yeti.Health == 3, "Flame Shock's first hit deals 2 damage to the chosen middle Yeti");
            Check(p.Choice != null && g.Resolution.HasSuspendedEffect, "fixture: Flame Shock waits for its second target choice");
            Check(ogre.Damage == 0 && wisp.Damage == 0 && wisp.Zone == enemy.BoardZone,
                "the adjacent neighbours are untouched while the second target is being chosen");
            string state = Canonical.State(g), recorded = Canonical.RecordedState(g);
            var branches = new List<(string Label, Game Copy)>
            {
                ("original", g),
                ("CloneExact", g.CloneExact(history: true)),
                ("snapshot", Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools)),
            };
            foreach (var (label, copy) in branches.Skip(1))
            {
                Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                    label + ": pending Flame Shock after Conductivity keeps canonical and recorded state byte-identical");
                Check(copy.Player1.Choice != null && copy.Player1.Choice.Choices.Contains(wisp.Id),
                    label + ": the copied pending choice still offers the same second targets");
            }
            foreach (var (label, copy) in branches)
            {
                // Answer the original Flame Shock's second target with the right-adjacent Wisp: it dies to the second
                // 2-damage hit. The copied spell then automatically resolves on the surviving left neighbour (Ogre).
                var answer = copy.Player1.Choice.Choices.Contains(wisp.Id) ? wisp.Id : copy.Player1.Choice.Choices[0];
                PlayerDecisionProof.Answer(copy, answer);
                Check(copy.Player1.Choice == null && !copy.Resolution.HasSuspendedEffect,
                    label + ": the decision spell and its automatic neighbour recast finish with no prompt left");
                Check(copy.Player2.GraveyardZone.Any(m => m.Id == wisp.Id),
                    label + ": the Wisp (answered second target / right neighbour) is destroyed");
                Check(copy.Player2.BoardZone.SingleOrDefault(m => m.Id == ogre.Id) is Minion ogreAfter
                    && ogreAfter.Damage >= 2 && ogreAfter.Zone == copy.Player2.BoardZone,
                    label + ": the left-adjacent Ogre is hit by the conducted copy of Flame Shock");
                Check(copy.Player2.BoardZone.SingleOrDefault(m => m.Id == yeti.Id) is Minion yetiAfter && yetiAfter.Damage >= 2,
                    label + ": the original target Yeti took at least the original 2 damage");
                Check(!HasConductiveActor(copy.Player1) && copy.Player1.GraveyardZone.Any(c => c.Id == flame.Id),
                    label + ": the copy consumed the actor and the original spell retired");
            }
            Check(branches.All(b => Canonical.State(b.Copy) == Canonical.State(g) && Canonical.RecordedState(b.Copy) == Canonical.RecordedState(g)),
                "original, CloneExact and snapshot reach the same canonical/recorded state after the conducted decision spell");
        }
    }
}
