using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// [TSC_926] Smothering Starfish (DBF 72333), 3-mana 2/4 Neutral Epic Beast:
/// "Battlecry: Silence ALL other minions."
/// Proves the Battlecry uses ALLMINIONS_NOSOURCE: both boards are silenced, the source keeps its own
/// 2/4 body and Battlecry, buffs/keywords/Deathrattles/auras are removed, dormant (Untouchable) minions
/// are left alone, and normal Battlecry semantics apply (fires on play from hand, not on a bare summon).
/// </summary>
internal static class SmotheringStarfishProof
{
    private const string StarfishId = "TSC_926";
    private const int StarfishDbf = 72333;
    private const int SunkenCityCardSet = 1658;

    internal static void Run()
    {
        RegistrationAndMetadata();
        foreach (bool history in new[] { true, false })
        {
            SilencesBothSidesAndKeepsSelf(history);
            DeathrattlesSuppressedOnBothSides(history);
            AuraStopsWhenProviderSilenced(history);
            EdgeBoardsAndNormalSummonSemantics(history);
            DormantMinionIsNotSilenced(history);
        }
        Console.WriteLine("PASS Smothering Starfish (TSC_926): Battlecry silences all other minions on both sides; "
            + "source keeps 2/4 + Battlecry; buffs/keywords/Taunt/Divine Shield/Spell Damage stripped; silenced "
            + "Deathrattles and auras stop; dormant skipped; play-from-hand vs summon; history on/off");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "SmotheringStarfish: " + message);

    private static Game NewGame(bool history)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 17,
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            Logging = false,
            History = history,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.ROGUE,
            Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList()
        });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            EmptyHand(owner);
            owner.BaseMana = 10;
        }
        return game;
    }

    private static void EmptyHand(Controller owner)
    {
        foreach (var card in owner.HandZone.ToArray())
        {
            owner.HandZone.Remove(card);
            owner.SetasideZone.Add(card);
        }
    }

    private static IPlayable AddToHand(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static Minion Summon(Game game, Controller player, string cardId)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(cardId));
        Generic.SummonBlock(game, minion, -1, null);
        game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static string BoardText(Controller owner) =>
        string.Join(", ", owner.BoardZone.Select(m => m.Card.Id + ":" + m.AttackDamage + "/" + m.Health + (m.IsSilenced ? " silenced" : "")));

    private static void GiveMana(Controller player)
    {
        player.BaseMana = Math.Max(player.BaseMana, 10);
        player.UsedMana = 0;
    }

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        GiveMana(card.Controller);
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "legal play of " + card.Card.Id);
    }

    private static void EndTurn(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted");

    private static Minion OnBoard(Controller owner, string cardId) =>
        owner.BoardZone.Single(m => m.Card.Id == cardId);

    private static bool CanAttack(Minion minion, ICharacter target) => minion.Controller.Options().Any(t =>
        t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == minion.Id && t.Target?.Id == target.Id);

    private static void RegistrationAndMetadata()
    {
        var card = Cards.FromId(StarfishId);
        Check(card != null, "TSC_926 card definition loads at the pinned facts version");
        Check(card.AssetId == StarfishDbf, "DBF id is 72333");
        Check(card.Name == "Smothering Starfish", "official English name comes from the card facts");
        Check(card.Class == CardClass.NEUTRAL, "Neutral");
        Check(card.Type == CardType.MINION, "minion");
        Check(card.Cost == 3 && card.ATK == 2 && card.Health == 4, "printed body is 3 mana 2/4");
        Check(card.IsRace(Race.BEAST), "Beast (CARDRACE=20)");
        Check(card.Rarity == Rarity.EPIC, "Epic");
        Check((int)card.Set == SunkenCityCardSet, "Voyage to the Sunken City (CARD_SET=1658)");
        Check(card.Collectible, "COLLECTIBLE=1");
        Check(card[GameTag.BATTLECRY] == 1, "BATTLECRY=1 printed tag");
        Check(card.Text.Contains("Battlecry") && card.Text.Contains("Silence") && card.Text.Contains("ALL other minions"),
            "official English text: Battlecry: Silence ALL other minions.");
        Check(card.Implemented, "Implemented=true");
        Check(card.ExcludeFromLegacyRandomPools, "ExcludeFromLegacyRandomPools=true");
        Check(card.Power?.PowerTask is SilenceTask silence && silence.Type == EntityType.ALLMINIONS_NOSOURCE,
            "Battlecry PowerTask is SilenceTask(EntityType.ALLMINIONS_NOSOURCE)");
        Check(WildCatalog.IsPrinting(card), "counts as a Wild-collection printing");
        Check(WildCatalog.IsConstructed(StarfishId), "usable in Wild constructed decks (WildCatalog.IsConstructed)");
        Check(CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE) && CardClassRules.IsAllowedInDeck(card, CardClass.DRUID),
            "Neutral card is legal in a Wild Rogue deck and other class decks");
        Check(LocalDecks.IsLegalWildCard(StarfishId) && LocalDecks.IsAdmittedWildCard(StarfishId)
            && LocalDecks.IsPlayableWildCard(StarfishId),
            "Wild collection and playability gates (LocalDecks.IsLegalWildCard / IsPlayableWildCard) accept TSC_926");
        Console.WriteLine("PASS TSC_926 metadata: DBF 72333, 3m 2/4 Neutral Epic Beast, TSC 1658, "
            + "shown with Battlecry; implemented, collectible and playable in Wild Rogue; SilenceTask(ALLMINIONS_NOSOURCE)");
    }

    private static void SilencesBothSidesAndKeepsSelf(bool history)
    {
        var game = NewGame(history);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var friendlyChampion = Summon(game, p1, "CS2_222");    // Stormwind Champion 6/6: your other minions +1/+1
        var friendlyYeti = Summon(game, p1, "CS2_182");        // 4/5
        var friendlyThalnos = Summon(game, p1, "EX1_012");     // 1/1, Spell Damage +1, Deathrattle: Draw
        var enemyYeti = Summon(game, p2, "CS2_182");           // 4/5
        var enemyWickerflame = Summon(game, p2, "CFM_815");    // 3/3, Divine Shield, Taunt, Lifesteal
        var enemyVoidlord = Summon(game, p2, "LOOT_368");      // 3/9, Taunt, Deathrattle: summon 3 Voidwalkers

        // Blessing of Kings (+4/+4) on one minion each side; the friendly Champion adds another +1/+1 to the friendly board.
        Generic.AddEnchantmentBlock(game, Cards.FromId("CS2_092e"), p1.Hero, friendlyYeti);
        Generic.AddEnchantmentBlock(game, Cards.FromId("CS2_092e"), p1.Hero, enemyYeti);
        game.DeathProcessingAndAuraUpdate();

        Check(friendlyYeti.AttackDamage == 9 && friendlyYeti.Health == 10,
            "fixture: friendly Yeti is 9/10 with Kings + Champion aura; board=" + BoardText(p1));
        Check(enemyYeti.AttackDamage == 8 && enemyYeti.Health == 9, "fixture: enemy Yeti is 8/9 with Kings");
        Check(friendlyChampion.AttackDamage == 6 && friendlyChampion.Health == 6, "fixture: Stormwind Champion is 6/6");
        Check(enemyWickerflame.HasTaunt && enemyWickerflame.HasDivineShield && enemyWickerflame.HasLifeSteal,
            "fixture: Wickerflame has Taunt, Divine Shield and Lifesteal");
        Check(friendlyThalnos.SpellPower == 1 && friendlyThalnos.HasDeathrattle,
            "fixture: friendly Thalnos has Spell Damage +1 and Deathrattle");
        Check(enemyVoidlord.HasTaunt && enemyVoidlord.HasDeathrattle, "fixture: enemy Voidlord has Taunt and Deathrattle");
        Check(!friendlyChampion.IsSilenced && !friendlyYeti.IsSilenced && !friendlyThalnos.IsSilenced
            && !enemyYeti.IsSilenced && !enemyWickerflame.IsSilenced && !enemyVoidlord.IsSilenced,
            "fixture: nobody is silenced before the battlecry");

        // Taunt really restricts attacks before the silence.
        friendlyYeti.IsExhausted = false;
        Check(CanAttack(friendlyYeti, enemyWickerflame) && !CanAttack(friendlyYeti, p2.Hero),
            "fixture: enemy Taunt blocks the friendly Yeti from attacking the enemy hero");

        var starfishInHand = AddToHand(p1, StarfishId);
        Check(starfishInHand.Cost == 3 && starfishInHand.Zone == p1.HandZone, "fixture: Starfish sits in hand at cost 3");
        Play(game, starfishInHand);
        var starfish = OnBoard(p1, StarfishId);
        Check(ReferenceEquals(starfish, starfishInHand), "the played hand entity is the Starfish now in play");
        Check(p1.HandZone.Count == 0 && p1.BoardZone.Count == 4 && p2.BoardZone.Count == 3,
            "Starfish left hand and entered play; board=" + BoardText(p1) + " | " + BoardText(p2));

        // The source is not silenced: it keeps its printed 2/4 and its Battlecry power.
        Check(!starfish.IsSilenced && starfish.Zone == p1.BoardZone, "source is not silenced and is in play");
        Check(starfish.AttackDamage == 2 && starfish.Health == 4,
            "source keeps printed 2/4 (the friendly Champion aura it briefly had is gone too)");
        Check(starfish.Card[GameTag.BATTLECRY] == 1 && starfish.Power?.PowerTask is SilenceTask && starfish.Power.PowerTask != null,
            "source still has the printed Battlecry and its SilenceTask power");

        // Every other minion, friendly and enemy, is silenced.
        Check(friendlyChampion.IsSilenced && friendlyYeti.IsSilenced && friendlyThalnos.IsSilenced,
            "all other friendly minions are silenced");
        Check(enemyYeti.IsSilenced && enemyWickerflame.IsSilenced && enemyVoidlord.IsSilenced,
            "all enemy minions are silenced");
        var selected = IncludeTask.GetEntities(EntityType.ALLMINIONS_NOSOURCE, p1, starfish, null, null);
        var expectedSelectedIds = new[] { friendlyChampion, friendlyYeti, friendlyThalnos, enemyYeti, enemyWickerflame, enemyVoidlord }
            .Select(m => m.Id).OrderBy(id => id).ToArray();
        Check(selected.Count == 6 && !selected.Contains(starfish)
            && selected.Select(e => e.Id).OrderBy(id => id).SequenceEqual(expectedSelectedIds),
            "IncludeTask.GetEntities(ALLMINIONS_NOSOURCE) returns exactly the six other minions from both boards and excludes the source");

        // Buffs and auras are stripped, restoring printed stats.
        Check(friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5,
            "friendly Yeti returns to printed 4/5 (Kings + Champion aura removed)");
        Check(friendlyThalnos.AttackDamage == 1 && friendlyThalnos.Health == 1, "friendly Thalnos returns to printed 1/1");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5, "enemy Yeti returns to printed 4/5 (Kings removed)");
        Check(friendlyChampion.AttackDamage == 6 && friendlyChampion.Health == 6, "silenced Champion keeps printed 6/6");
        Check(!(friendlyYeti.AppliedEnchantments?.Any(e => e.Card.Id == "CS2_092e") ?? false),
            "Kings enchantment removed from friendly Yeti");
        Check(!(enemyYeti.AppliedEnchantments?.Any(e => e.Card.Id == "CS2_092e") ?? false),
            "Kings enchantment removed from enemy Yeti");

        // Keywords, Spell Damage and Deathrattle text are removed.
        Check(!enemyWickerflame.HasTaunt && !enemyWickerflame.HasDivineShield && !enemyWickerflame.HasLifeSteal,
            "Wickerflame loses Taunt, Divine Shield and Lifesteal");
        Check(enemyWickerflame.AttackDamage == 3 && enemyWickerflame.Health == 3, "Wickerflame stays at printed 3/3");
        Check(friendlyThalnos.SpellPower == 0 && !friendlyThalnos.HasDeathrattle,
            "friendly Thalnos loses Spell Damage +1 and Deathrattle");
        Check(!enemyVoidlord.HasTaunt && !enemyVoidlord.HasDeathrattle,
            "enemy Voidlord loses Taunt and Deathrattle");
        Check(enemyVoidlord.AttackDamage == 3 && enemyVoidlord.Health == 9, "enemy Voidlord stays at printed 3/9");

        // The silenced Taunt no longer blocks the hero.
        friendlyYeti.IsExhausted = false;
        Check(CanAttack(friendlyYeti, p2.Hero), "after Silence the enemy hero is attackable past the removed Taunt");

        // The surviving source is not silenced; the enemy board still counts the Starfish only on p1.
        Check(!starfish.IsSilenced && starfish.AttackDamage == 2 && starfish.Health == 4,
            "source remains unsilenced at 2/4 after all battlecry effects resolve");
        Console.WriteLine($"PASS TSC_926 battlecry silences both sides (history={history}): friendly Champion/Yeti/Thalnos and "
            + "enemy Yeti/Wickerflame/Voidlord silenced; source stays 2/4 with Battlecry; Kings, Stormwind aura, Taunt, "
            + "Divine Shield, Lifesteal, Spell Damage and Deathrattle removed");
    }

    private static void DeathrattlesSuppressedOnBothSides(bool history)
    {
        // Starfish first: the silenced Deathrattles do not fire and Thalnos no longer boosts Fireball.
        {
            var game = NewGame(history);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var friendlyThalnos = Summon(game, p1, "EX1_012");
            var friendlyVoidlord = Summon(game, p1, "LOOT_368");
            var enemyVoidlord = Summon(game, p2, "LOOT_368");
            Check(friendlyThalnos.SpellPower == 1 && friendlyThalnos.HasDeathrattle
                && friendlyVoidlord.HasDeathrattle && enemyVoidlord.HasDeathrattle,
                "fixture: Thalnos and both Voidlords carry their Deathrattles");

            Play(game, AddToHand(p1, StarfishId));
            var starfish = OnBoard(p1, StarfishId);
            Check(friendlyThalnos.IsSilenced && friendlyVoidlord.IsSilenced && enemyVoidlord.IsSilenced && !starfish.IsSilenced,
                "Starfish silences the Deathrattle minions on both sides and not itself");
            Check(friendlyThalnos.SpellPower == 0 && !friendlyThalnos.HasDeathrattle,
                "silenced friendly Thalnos no longer grants Spell Damage +1 or keeps a Deathrattle");
            Check(!friendlyVoidlord.HasDeathrattle && !enemyVoidlord.HasDeathrattle, "silenced Voidlords have no Deathrattle left");

            Play(game, AddToHand(p1, "CS2_029"), p2.Hero);
            Check(p2.Hero.Health == 24, "Fireball hits for 6 (not 7) once friendly Thalnos is silenced; hero=" + p2.Hero.Health);

            Play(game, AddToHand(p1, "CS2_029"), friendlyThalnos);
            Check(friendlyThalnos.IsDead, "friendly silenced Thalnos dies to Fireball");
            Check(p1.HandZone.Count == 0, "silenced Thalnos's Deathrattle draws no card; hand=" + p1.HandZone.Count);

            Play(game, AddToHand(p1, "EX1_279"), enemyVoidlord);
            Check(enemyVoidlord.IsDead && p2.BoardZone.Count == 0,
                "silenced enemy Voidlord dies without summoning Voidwalkers; enemy board=" + BoardText(p2));

            Play(game, AddToHand(p1, "EX1_279"), friendlyVoidlord);
            Check(friendlyVoidlord.IsDead && p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == StarfishId,
                "silenced friendly Voidlord dies without summoning Voidwalkers; friendly board=" + BoardText(p1));
            Check(!p1.BoardZone.Any(m => m.Card.Id == "CS2_065") && !p2.BoardZone.Any(m => m.Card.Id == "CS2_065"),
                "no Voidwalkers exist on either board after the silenced Voidlords die");
            Check(!starfish.IsSilenced && starfish.AttackDamage == 2 && starfish.Health == 4,
                "the source survives the trades at 2/4 and is still not silenced");
        }

        // Control: the same triggers fire when they are not silenced.
        {
            var game = NewGame(history);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var friendlyThalnos = Summon(game, p1, "EX1_012");
            var friendlyVoidlord = Summon(game, p1, "LOOT_368");
            var enemyVoidlord = Summon(game, p2, "LOOT_368");

            Play(game, AddToHand(p1, "CS2_029"), p2.Hero);
            Check(p2.Hero.Health == 23, "control: unsilenced friendly Thalnos boosts Fireball to 7; hero=" + p2.Hero.Health);
            Play(game, AddToHand(p1, "CS2_029"), friendlyThalnos);
            Check(friendlyThalnos.IsDead && p1.HandZone.Count == 1,
                "control: unsilenced Thalnos draws a card on death; hand=" + p1.HandZone.Count);
            Check(p1.HandZone[0].Card.Id != StarfishId, "control: the drawn card is a deck card, not a Starfish");

            Play(game, AddToHand(p1, "EX1_279"), enemyVoidlord);
            Check(enemyVoidlord.IsDead && p2.BoardZone.Count == 3
                && p2.BoardZone.All(m => m.Card.Id == "CS2_065" && m.AttackDamage == 1 && m.Health == 3 && m.HasTaunt),
                "control: unsilenced enemy Voidlord summons three 1/3 Taunt Voidwalkers; enemy board=" + BoardText(p2));
            Play(game, AddToHand(p1, "EX1_279"), friendlyVoidlord);
            Check(friendlyVoidlord.IsDead && p1.BoardZone.Count == 3
                && p1.BoardZone.All(m => m.Card.Id == "CS2_065" && m.AttackDamage == 1 && m.Health == 3 && m.HasTaunt),
                "control: unsilenced friendly Voidlord summons three 1/3 Taunt Voidwalkers; friendly board=" + BoardText(p1));
        }
        Console.WriteLine($"PASS TSC_926 silenced Deathrattles never fire (history={history}): Thalnos draws 0 and Fireball is 6; "
            + "both Voidlords summon 0 Voidwalkers; control draws 1 / boosts to 7 / summons 3+3 Voidwalkers");
    }

    private static void AuraStopsWhenProviderSilenced(bool history)
    {
        var game = NewGame(history);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var friendlyChampion = Summon(game, p1, "CS2_222");
        var friendlyYeti = Summon(game, p1, "CS2_182");
        var enemyChampion = Summon(game, p2, "CS2_222");
        var enemyYeti = Summon(game, p2, "CS2_182");
        Check(friendlyYeti.AttackDamage == 5 && friendlyYeti.Health == 6,
            "fixture: friendly Champion aura makes Yeti 5/6");
        Check(enemyYeti.AttackDamage == 5 && enemyYeti.Health == 6,
            "fixture: enemy Champion aura makes Yeti 5/6");
        Check(friendlyChampion.AttackDamage == 6 && friendlyChampion.Health == 6
            && enemyChampion.AttackDamage == 6 && enemyChampion.Health == 6,
            "fixture: both Champions are 6/6 and do not buff themselves");

        Play(game, AddToHand(p1, StarfishId));
        var starfish = OnBoard(p1, StarfishId);

        // No explicit DeathProcessingAndAuraUpdate here: the battlecry's own finish path must already drop both auras.
        Check(friendlyChampion.IsSilenced && enemyChampion.IsSilenced, "both aura providers are silenced by the battlecry");
        Check(friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5,
            "friendly Champion's aura stops applying immediately; Yeti=" + friendlyYeti.AttackDamage + "/" + friendlyYeti.Health);
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5,
            "enemy Champion's aura stops applying immediately; Yeti=" + enemyYeti.AttackDamage + "/" + enemyYeti.Health);
        Check(!starfish.IsSilenced && starfish.AttackDamage == 2 && starfish.Health == 4,
            "source is 2/4 immediately: the friendly Champion's aura on it is gone, but the source itself is not silenced");
        Check(friendlyChampion.AttackDamage == 6 && friendlyChampion.Health == 6
            && enemyChampion.AttackDamage == 6 && enemyChampion.Health == 6,
            "silenced Champions keep their printed 6/6");

        game.DeathProcessingAndAuraUpdate();
        Check(friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5
            && enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5,
            "auras stay removed after an explicit aura update");

        EndTurn(game);
        EndTurn(game);
        Check(game.CurrentPlayer == p1, "back on Player1's turn");
        Check(friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5
            && enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5,
            "silenced auras stay gone on later turns");
        Check(friendlyChampion.IsSilenced && enemyChampion.IsSilenced && !starfish.IsSilenced
            && starfish.AttackDamage == 2 && starfish.Health == 4,
            "silence state and source body persist on later turns");
        Console.WriteLine($"PASS TSC_926 auras stop when silenced (history={history}): friendly + enemy Stormwind Champion auras "
            + "drop immediately; Yetis 5/6 -> 4/5; source 3/5 -> 2/4 without being silenced; persists on later turns");
    }

    private static void EdgeBoardsAndNormalSummonSemantics(bool history)
    {
        // Empty board: only the Starfish is in play.
        {
            var game = NewGame(history);
            Play(game, AddToHand(game.Player1, StarfishId));
            var starfish = OnBoard(game.Player1, StarfishId);
            Check(game.Player1.BoardZone.Count == 1 && game.Player2.BoardZone.Count == 0,
                "empty board: only the Starfish is in play");
            Check(!starfish.IsSilenced && starfish.AttackDamage == 2 && starfish.Health == 4,
                "empty board: source keeps printed 2/4 and is not silenced");
            Check(IncludeTask.GetEntities(EntityType.ALLMINIONS_NOSOURCE, game.Player1, starfish, null, null).Count == 0,
                "ALLMINIONS_NOSOURCE selects nobody when the board only holds the source");
        }

        // Only the source on its side of the board; enemy minions still get silenced.
        {
            var game = NewGame(history);
            var enemyYeti = Summon(game, game.Player2, "CS2_182");
            Play(game, AddToHand(game.Player1, StarfishId));
            var starfish = OnBoard(game.Player1, StarfishId);
            Check(enemyYeti.IsSilenced && game.Player1.BoardZone.Count == 1,
                "source-only friendly side: enemy Yeti is silenced");
            Check(!starfish.IsSilenced && starfish.AttackDamage == 2 && starfish.Health == 4,
                "source-only friendly side: source keeps 2/4 and is not silenced");
            var selected = IncludeTask.GetEntities(EntityType.ALLMINIONS_NOSOURCE, game.Player1, starfish, null, null);
            Check(selected.Count == 1 && selected[0].Id == enemyYeti.Id,
                "ALLMINIONS_NOSOURCE selects only the enemy Yeti when the source is the sole friendly minion");
        }

        // No enemy minions at all: only the friendly other minion is silenced.
        {
            var game = NewGame(history);
            var friendlyYeti = Summon(game, game.Player1, "CS2_182");
            Play(game, AddToHand(game.Player1, StarfishId));
            var starfish = OnBoard(game.Player1, StarfishId);
            Check(friendlyYeti.IsSilenced && !starfish.IsSilenced && game.Player2.BoardZone.Count == 0,
                "no enemy minions: friendly Yeti is silenced and the source is untouched");
            Check(friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5 && starfish.AttackDamage == 2 && starfish.Health == 4,
                "no enemy minions: both keep their printed bodies");
            var selected = IncludeTask.GetEntities(EntityType.ALLMINIONS_NOSOURCE, game.Player1, starfish, null, null);
            Check(selected.Count == 1 && selected[0].Id == friendlyYeti.Id,
                "ALLMINIONS_NOSOURCE excludes the source and selects the friendly Yeti when no enemy minion exists");
        }

        // Normal Battlecry semantics: being summoned without being played does not fire the Battlecry.
        {
            var game = NewGame(history);
            var friendlyYeti = Summon(game, game.Player1, "CS2_182");
            var enemyYeti = Summon(game, game.Player2, "CS2_182");
            var summoned = (Minion)Entity.FromCard(game.Player1, Cards.FromId(StarfishId));
            Generic.SummonBlock(game, summoned, -1, null);
            game.DeathProcessingAndAuraUpdate();
            Check(summoned.Zone == game.Player1.BoardZone && !summoned.IsSilenced
                && summoned.AttackDamage == 2 && summoned.Health == 4,
                "summoned Starfish is in play, unsilenced, at 2/4");
            Check(summoned.Card[GameTag.BATTLECRY] == 1 && summoned.Power?.PowerTask is SilenceTask,
                "summoned Starfish keeps its printed Battlecry power");
            Check(!friendlyYeti.IsSilenced && !enemyYeti.IsSilenced,
                "a bare summon is not a play: the Battlecry does not fire on either side");
        }

        // The opponent can play it too: all other minions on both sides are silenced.
        {
            var game = NewGame(history);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var friendlyYeti = Summon(game, p1, "CS2_182");
            var friendlyWickerflame = Summon(game, p1, "CFM_815");
            var enemyYeti = Summon(game, p2, "CS2_182");
            var enemyChampion = Summon(game, p2, "CS2_222");
            Generic.AddEnchantmentBlock(game, Cards.FromId("CS2_092e"), p2.Hero, enemyYeti);
            game.DeathProcessingAndAuraUpdate();
            Check(enemyYeti.AttackDamage == 9 && enemyYeti.Health == 10,
                "opponent fixture: enemy Yeti is 9/10 with Kings + its own Champion aura");
            EndTurn(game);
            Check(game.CurrentPlayer == p2, "opponent's turn");
            Play(game, AddToHand(p2, StarfishId));
            var starfish = OnBoard(p2, StarfishId);
            Check(!starfish.IsSilenced && starfish.AttackDamage == 2 && starfish.Health == 4,
                "opponent-played source is 2/4, not silenced, and loses its own Champion aura");
            Check(friendlyYeti.IsSilenced && friendlyWickerflame.IsSilenced && enemyYeti.IsSilenced && enemyChampion.IsSilenced,
                "opponent-played Starfish silences every other minion on both sides");
            Check(!friendlyWickerflame.HasTaunt && !friendlyWickerflame.HasDivineShield && !friendlyWickerflame.HasLifeSteal,
                "opponent's battlecry also strips Taunt, Divine Shield and Lifesteal from the other player's minions");
            Check(friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5 && enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5,
                "opponent's battlecry strips Kings and the enemy Champion aura, restoring printed 4/5 bodies");
            Check(enemyChampion.AttackDamage == 6 && enemyChampion.Health == 6,
                "opponent's Champion is silenced at printed 6/6");
        }
        Console.WriteLine($"PASS TSC_926 edge boards + normal Battlecry semantics (history={history}): empty board, only-self, "
            + "no-enemy and opponent-played cases; bare summon puts a 2/4 Starfish in play without firing the Battlecry");
    }

    private static void DormantMinionIsNotSilenced(bool history)
    {
        var game = NewGame(history);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var dormant = Summon(game, p2, "TIME_046"); // Cyborg Patriarch 3/12: Dormant for 3 turns, Taunt
        var enemyYeti = Summon(game, p2, "CS2_182");
        var friendlyYeti = Summon(game, p1, "CS2_182");
        Check(dormant.IsDormant && dormant.Untouchable && dormant.Card.Id == "TIME_046",
            "fixture: TIME_046 is Dormant and Untouchable");
        Check(dormant.HasTaunt && dormant.AppliedEnchantments?.Any(e => e.Card.Id == "TIME_046e") == true,
            "fixture: dormant minion carries printed Taunt and the sleep enchantment");
        int dormantAttack = dormant.AttackDamage;
        int dormantHealth = dormant.Health;

        Play(game, AddToHand(p1, StarfishId));
        var starfish = OnBoard(p1, StarfishId);
        Check(!starfish.IsSilenced && starfish.AttackDamage == 2 && starfish.Health == 4,
            "dormant board: source is not silenced and stays 2/4");
        Check(enemyYeti.IsSilenced && friendlyYeti.IsSilenced,
            "dormant board: the interactable friendly and enemy minions are silenced");
        var selected = IncludeTask.GetEntities(EntityType.ALLMINIONS_NOSOURCE, p1, starfish, null, null);
        Check(selected.Count == 2 && selected.Any(e => e.Id == enemyYeti.Id) && selected.Any(e => e.Id == friendlyYeti.Id)
            && selected.All(e => e.Id != dormant.Id && e.Id != starfish.Id),
            "ALLMINIONS_NOSOURCE selects only the two interactable minions and skips the dormant minion and the source");
        Check(dormant.IsDormant && dormant.Untouchable && !dormant.IsSilenced,
            "ALLMINIONS_NOSOURCE skips the Untouchable dormant minion: it is never marked silenced");
        Check(dormant.HasTaunt && dormant.AppliedEnchantments?.Any(e => e.Card.Id == "TIME_046e") == true
            && dormant.AttackDamage == dormantAttack && dormant.Health == dormantHealth,
            "dormant minion keeps Taunt, its sleep enchantment and its 3/12 stats");

        Check(DormantRules.Awaken(dormant), "the dormant minion can still awaken");
        game.DeathProcessingAndAuraUpdate();
        Check(!dormant.IsDormant && !dormant.IsSilenced && dormant.HasTaunt
            && dormant.AttackDamage == dormant.Card.ATK && dormant.Health == dormant.Card.Health,
            "awakened minion still has Taunt and printed stats and was never silenced");
        Check(!starfish.IsSilenced && enemyYeti.IsSilenced && friendlyYeti.IsSilenced,
            "the other minions' silence state is unchanged by the awakening");
        Console.WriteLine($"PASS TSC_926 dormant/Untouchable minion excluded (history={history}): TIME_046 stays unsilenced with "
            + "Taunt and sleep enchantment, then awakens at printed stats while the interactable minions stay silenced");
    }
}
