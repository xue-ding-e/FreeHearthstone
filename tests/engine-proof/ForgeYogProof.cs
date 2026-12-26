using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Shared Forge mechanic (TITANS) and YOG_502 Sanitize (清理污染) / YOG_502t Sanitize (Forged).
///
/// Official Forge rules (Wiki "Forge" + pinned facts): dragging a Forge card from hand to the deck slot spends (2)
/// Mana, is not playing the card, does not shuffle it, returns it to the same hand position, transforms it
/// permanently into its forged version and keeps in-hand enchantments. There is no once-per-turn limit; multiple
/// cards can be forged with enough Mana. Only Storm Giant's forged token (TTN_724t) keeps Forge/ForgesInto and
/// can be forged endlessly, so eligibility is driven by the printed tags rather than a hard-coded card list.
///
/// YOG_502: 4 Mana Warrior spell, deal damage equal to your Armor to all minions. Forge: gain 3 Armor first.
/// YOG_502t: Forged. Gain 3 Armor, then deal damage equal to your Armor to all minions. Neither damage amount
/// carries "$", so Spell Damage never scales it.
/// </summary>
internal static class ForgeYogProof
{
    private const string Sanitize = "YOG_502";
    private const string ForgedSanitize = "YOG_502t";
    private const string Crusher = "TTN_042";
    private const string ForgedCrusher = "TTN_042t";
    private const string StormGiant = "TTN_724";
    private const string ForgedStormGiant = "TTN_724t";

    internal static void Run()
    {
        DataAndAdmission();
        OptionEligibility();
        ForgeMechanics();
        ForgeKeepsInHandEnchantments();
        ForgeOnPreviousTurnAndMultipleForges();
        GenericForgeCards();
        SanitizeBaseDamage();
        SanitizeForgedDamage();
        SanitizeSpellDamageIsIgnored();
        Console.WriteLine("PASS forge-yog: tag-driven Forge (2 Mana, not a play, same hand slot/entity, keeps cost enchantment and spell-cost aura, "
            + "no deck shuffle, no reforge of YOG_502t, previous-turn and multiple same-turn forges, Storm Giant endless reforge, generic minion stat rebase); "
            + "YOG_502/YOG_502t registered and admitted; base and forged Sanitize damage for Armor 0/5/8, both boards, Divine Shield, deaths/Deathrattles, "
            + "Spell Damage ignored, clone/snapshot before and after forging, history ledger and DECK_ACTION power history");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "ForgeYog: " + message);

    private static Game NewGame(bool history = true, int seed = 131) =>
        BlackTempleProof.NewGame(CardClass.WARRIOR, seed, history: history);

    private static IPlayable Hold(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static Minion Summon(Controller player, string cardId) =>
        (Minion)Entity.FromCard(player, Cards.FromId(cardId), zone: player.BoardZone);

    private static ForgeCardTask ForgeOption(Controller player, IPlayable card) =>
        player.Options().OfType<ForgeCardTask>().FirstOrDefault(task => task.Source == card);

    private static bool Cast(Game game, IPlayable card)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source == card && t.ActionTarget == null);
        return task != null && game.Process(task);
    }

    private static bool Forge(Game game, IPlayable card)
    {
        var task = ForgeOption(card.Controller, card);
        return task != null && game.Process(task);
    }

    // Official 37.2 facts (facts/violet-hold-2026-09.json) and admission through WildCatalog/LocalDecks.
    private static void DataAndAdmission()
    {
        var sanitize = Cards.FromId(Sanitize);
        var forged = Cards.FromId(ForgedSanitize);
        Check(sanitize != null && sanitize.AssetId == 100875 && sanitize.Id == Sanitize
            && sanitize.Name == "Sanitize" && sanitize.Cost == 4 && sanitize.Type == CardType.SPELL
            && sanitize.Class == CardClass.WARRIOR && sanitize.Rarity == Rarity.COMMON
            && (int)sanitize.Set == 1858 && sanitize.Collectible
            && sanitize[GameTag.SPELL_SCHOOL] == 0 && sanitize[GameTag.MULTIPLE_CLASSES] == 0
            && sanitize[GameTag.FORGE] == 1 && sanitize[GameTag.FORGED] == 0
            && sanitize[GameTag.FORGES_INTO] == 100876 && sanitize[GameTag.DECK_ACTION_COST] == 2
            && sanitize[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == 100876,
            "YOG_502 official DBF 100875 tags FORGE=2785, FORGES_INTO=100876, DECK_ACTION_COST=2");
        Check(forged != null && forged.AssetId == 100876 && forged.Id == ForgedSanitize
            && forged.Name == "Sanitize" && forged.Cost == 4 && forged.Type == CardType.SPELL
            && forged.Class == CardClass.WARRIOR && forged.Rarity == Rarity.COMMON && (int)forged.Set == 1858
            && !forged.Collectible && forged[GameTag.FORGED] == 1 && forged[GameTag.FORGE] == 0
            && forged[GameTag.FORGES_INTO] == 0 && forged[GameTag.DECK_ACTION_COST] == 0
            && forged[GameTag.SPELL_SCHOOL] == 0 && forged[GameTag.MULTIPLE_CLASSES] == 0,
            "YOG_502t official DBF 100876 is the non-collectible FORGED=3011 token without Forge/ForgesInto");
        Check(sanitize.Implemented && forged.Implemented && sanitize.ExcludeFromLegacyRandomPools
            && forged.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(100875, out string moduleA) && moduleA == Sanitize
            && EffectModules.ByDbfId.TryGetValue(100876, out string moduleB) && moduleB == ForgedSanitize,
            "YOG_502 and YOG_502t registered as implemented, excluded from legacy random pools");
        Check(sanitize.Power?.PowerTask is CustomTask && forged.Power?.PowerTask is StateTaskList,
            "YOG_502 reads Armor at resolution; YOG_502t gains 3 Armor before the Armor-based damage");
        Check(WildCatalog.IsPrinting(sanitize) && WildCatalog.IsConstructed(Sanitize)
            && !WildCatalog.IsConstructed(ForgedSanitize) && LocalDecks.IsLegalWildCard(Sanitize)
            && LocalDecks.IsAdmittedWildCard(Sanitize) && LocalDecks.IsPlayableWildCard(Sanitize)
            && Cards.IsFormatLegal(sanitize, FormatType.FT_WILD) && !Cards.IsFormatLegal(sanitize, FormatType.FT_STANDARD)
            && !Cards.IsFormatLegal(forged, FormatType.FT_WILD)
            && CardClassRules.IsAllowedInDeck(sanitize, CardClass.WARRIOR)
            && !CardClassRules.IsAllowedInDeck(sanitize, CardClass.MAGE),
            "YOG_502 admitted to Wild constructed/playability as a Warrior spell; forged token not deckable");

        // Other Forge rows prove the mechanic is driven by printed tags; they stay outside this batch's scope.
        var crusher = Cards.FromId(Crusher);
        var crusherToken = Cards.FromId(ForgedCrusher);
        Check(crusher != null && crusher[GameTag.FORGE] == 1 && crusher[GameTag.FORGES_INTO] == 95936
            && crusher[GameTag.DECK_ACTION_COST] == 2 && crusherToken != null
            && crusherToken.AssetId == 95936 && crusherToken[GameTag.FORGED] == 1
            && crusherToken[GameTag.FORGE] == 0 && crusherToken[GameTag.FORGES_INTO] == 0
            && crusher.Implemented && crusherToken.Implemented,
            "TTN_042/TTN_042t rows carry Forge/ForgesInto/Forged/DECK_ACTION_COST=2 and are implemented by the Forge tail batch");
        var giant = Cards.FromId(StormGiant);
        var giantToken = Cards.FromId(ForgedStormGiant);
        Check(giant != null && giant[GameTag.FORGE] == 1 && giant[GameTag.FORGES_INTO] == 101596
            && giant[GameTag.DECK_ACTION_COST] == 2 && giant.Cost == 8
            && giantToken != null && giantToken.AssetId == 101596 && giantToken[GameTag.FORGED] == 1
            && giantToken[GameTag.FORGE] == 1 && giantToken[GameTag.FORGES_INTO] == 101596
            && giantToken[GameTag.DECK_ACTION_COST] == 2 && giantToken.Cost == 6
            && giant.Implemented && giantToken.Implemented,
            "TTN_724/TTN_724t rows: only the endless-reforge token keeps FORGE=1 and FORGES_INTO=itself; both are implemented by the Forge tail batch");
    }

    private static void OptionEligibility()
    {
        var game = NewGame();
        var p = game.Player1;
        var o = game.Player2;
        var left = Hold(p, "CS2_182");
        var y = Hold(p, Sanitize);
        var right = Hold(p, "CS2_186");
        var token = Hold(p, ForgedSanitize);
        var enemyForge = Hold(o, Sanitize);
        p.BaseMana = 2;
        p.UsedMana = 0;
        p.TemporaryMana = 0;

        Check(ForgeRules.ForgedCard(y) == Cards.FromId(ForgedSanitize) && ForgeRules.ForgedCard(token) == null
            && ForgeRules.ForgedCard(left) == null && ForgeRules.ForgedCard(enemyForge) == Cards.FromId(ForgedSanitize),
            "ForgedCard reads FORGE/FORGES_INTO: YOG_502 yes, YOG_502t no, ordinary card no");
        var option = ForgeOption(p, y);
        Check(option != null && option.Source == y && option.Controller == p && !option.HasTarget
            && ForgeCardTask.IsValid(p, y) && ForgeOption(p, left) == null && ForgeOption(p, token) == null
            && ForgeOption(p, enemyForge) == null,
            "Forge option offered only for the current player's forgeable YOG_502 in hand (not token/ordinary/opponent card)");
        var options = PowerOptionsBuilder.AllOptions(game, p.Options());
        var forgeOption = options.PowerOptionList.SingleOrDefault(o2 => o2.MainOption != null
            && o2.MainOption.EntityId == y.Id && o2.MainOption.PowerKeyword == (int)GameTag.FORGE);
        Check(forgeOption != null && forgeOption.OptionType == OptionType.POWER && forgeOption.SubOptions.Count == 0
            && forgeOption.MainOption.Targets == null && y[GameTag.FORGE] == 1 && y[GameTag.FORGED] == 0,
            "native power option uses keyword FORGE=2785 with no target/sub-options");

        // Less than 2 Mana: no option, action rejected, no state mutation (mana, card, position, history).
        p.BaseMana = 10;
        p.UsedMana = 9;
        string handBefore = string.Join(",", p.HandZone.Select(c => c.Card.Id + "@" + c.ZonePosition));
        Check(p.RemainingMana == 1 && ForgeOption(p, y) == null && !ForgeCardTask.IsValid(p, y)
            && !game.Process(ForgeCardTask.Any(p, y)) && p.UsedMana == 9 && y.Card.Id == Sanitize
            && string.Join(",", p.HandZone.Select(c => c.Card.Id + "@" + c.ZonePosition)) == handBefore,
            "1 Mana cannot forge: no option, rejected without payment or mutation");
        p.UsedMana = 8;
        Check(p.RemainingMana == 2 && ForgeOption(p, y) != null && ForgeCardTask.IsValid(p, y),
            "exactly 2 Mana enables Forge");

        // Wrong seat, wrong phase, wrong controller and removed hand entities are rejected without payment.
        Check(!ForgeCardTask.IsValid(o, enemyForge) && !game.Process(ForgeCardTask.Any(o, enemyForge))
            && !game.Process(ForgeCardTask.Any(p, enemyForge)) && enemyForge.Card.Id == Sanitize,
            "opponent cannot forge their own card on P1's turn or P1 forge the opponent's card");
        Check(!ForgeCardTask.IsValid(p, token) && !game.Process(ForgeCardTask.Any(p, token)) && token.Card.Id == ForgedSanitize,
            "forged token YOG_502t cannot be forged again");
        var stale = Hold(p, Sanitize);
        p.HandZone.Remove(stale);
        p.SetasideZone.Add(stale);
        Check(!ForgeCardTask.IsValid(p, stale) && ForgeOption(p, stale) == null
            && !game.Process(ForgeCardTask.Any(p, stale)) && p.UsedMana == 8,
            "stale/removed hand card rejected without payment");
        Check(!ForgeCardTask.IsValid(null, y) && !ForgeCardTask.IsValid(p, null) && !game.Process(ForgeCardTask.Any(p, null)),
            "null controller/source rejected");
        var phase = NewGame();
        var q = phase.Player1;
        var held = Hold(q, Sanitize);
        q.BaseMana = 10;
        Check(ForgeCardTask.IsValid(q, held) && phase.Process(EndTurnTask.Any(q))
            && !ForgeCardTask.IsValid(q, held) && !phase.Process(ForgeCardTask.Any(q, held)) && held.Card.Id == Sanitize,
            "Forge unavailable outside the controller's own main action");
        Check(!ForgeCardTask.IsValid(q, (IPlayable)null), "null source guard");
    }

    private static void ForgeMechanics()
    {
        foreach (bool history in new[] { true, false })
        {
            var game = NewGame(history);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            p.TemporaryMana = 0;
            var left = Hold(p, "CS2_182");
            var y = Hold(p, Sanitize);
            var right = Hold(p, "CS2_186");
            int id = y.Id, position = y.ZonePosition, handCount = p.HandZone.Count;
            string[] deckBefore = p.DeckZone.Select(c => c.Card.Id).ToArray();
            int enemyHand = o.HandZone.Count;
            string[] enemyDeck = o.DeckZone.Select(c => c.Card.Id).ToArray();
            int pDraws = p.NumCardsDrawnThisTurn, pPlays = p.NumCardsPlayedThisTurn;

            Check(Forge(game, y), $"Forge accepted (history={history})");
            Check(p.UsedMana == 2 && p.TemporaryMana == 0 && p.RemainingMana == 8 && p.TotalManaSpentThisGame == 2,
                $"Forge charges exactly 2 Mana (history={history})");
            Check(y.Zone == p.HandZone && p.HandZone.Count == handCount && y.ZonePosition == position
                && ReferenceEquals(p.HandZone[position], y) && ReferenceEquals(left, p.HandZone[0])
                && ReferenceEquals(right, p.HandZone[2]) && left.Card.Id == "CS2_182" && right.Card.Id == "CS2_186",
                $"forged card returns to the same hand slot; neighbours keep order (history={history})");
            Check(y.Id == id && ReferenceEquals(game.IdEntityDic[id], y), "same entity id retained");
            Check(y.Card.Id == ForgedSanitize && y.Card.AssetId == 100876 && y.Card.Implemented
                && y[GameTag.FORGED] == 1 && y[GameTag.FORGE] == 0 && y[GameTag.FORGES_INTO] == 0
                && y[GameTag.DECK_ACTION_COST] == 0 && y.Cost == 4 && y[GameTag.COST] == 4,
                "card transformed permanently into YOG_502t with Forged=1, no Forge tags, printed cost 4");
            Check(p.NumCardsPlayedThisTurn == pPlays && p.NumCardsDrawnThisTurn == pDraws
                && y.Zone == p.HandZone && !p.GraveyardZone.Contains(y) && !p.BoardZone.Contains(y)
                && !p.DeckZone.Contains(y) && !p.SecretZone.Contains(y),
                "forging is not playing: no play/draw counter, not in graveyard/board/deck/secrets");
            Check(p.DeckZone.Count == deckBefore.Length && p.DeckZone.Select(c => c.Card.Id).SequenceEqual(deckBefore)
                && o.HandZone.Count == enemyHand && o.DeckZone.Select(c => c.Card.Id).SequenceEqual(enemyDeck),
                "forge does not shuffle or move any card into the deck; opponent zones untouched");
            Check(p.Hero.Armor == 0 && p.Hero.Damage == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0,
                "forging YOG_502 alone gains no Armor and deals no damage");
            if (!history)
            {
                Check(game.PowerHistory == null || game.PowerHistory.Last.Count == 0, "history-off Forge writes no power history");
            }
            else
            {
                var entries = game.PowerHistory.Last;
                int start = entries.FindIndex(e => e is PowerHistoryBlockStart b
                    && b.BlockType == BlockType.DECK_ACTION && b.Source == id);
                int end = entries.FindLastIndex(e => e is PowerHistoryBlockEnd);
                Check(start >= 0 && end > start && entries[start] is PowerHistoryBlockStart, "DECK_ACTION block wraps the forge");
                Check(!entries.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.PLAY),
                    "forge emits no PLAY block (not a play)");
                Check(entries.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == id
                    && t.Tag == GameTag.IS_USING_FORGE_OPTION && t.Value == 1)
                    && entries.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == id
                    && t.Tag == GameTag.IS_USING_FORGE_OPTION && t.Value == 0),
                    "IS_USING_FORGE_OPTION toggles 1 -> 0 around the action");
                var change = entries.OfType<PowerHistoryChangeEntity>().SingleOrDefault(c => c.Entity.Id == id);
                Check(change != null && change.CardId == ForgedSanitize
                    && change.Entity.Tags[GameTag.FORGED] == 1 && change.Entity.Tags[GameTag.FORGE] == 0
                    && change.Entity.Tags[GameTag.FORGES_INTO] == 0 && change.Entity.Tags[GameTag.COST] == 4,
                    "CHANGE_ENTITY on the same id publishes YOG_502t, Forged=1, no Forge tags and retained Cost");
                Check(!entries.OfType<PowerHistoryShowEntity>().Any(s => s.Entity.Id == id)
                    && !entries.OfType<PowerHistoryHideEntity>().Any(h => h.EntityID == id),
                    "in-hand forge emits no SHOW/HIDE reveal of the source");
                Check(entries.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == p.Id
                    && t.Tag == GameTag.RESOURCES_USED && t.Value == 2),
                    "public RESOURCES_USED TagChange reports the 2 Mana spent");
                Check(game.HistoryFacts.EvidenceValid, "history ledger evidence valid after Forge");
                var action = game.HistoryFacts.Query.PlayerActions().LastOrDefault(a => a.SourceId == id);
                Check(action != null && action.Kind == HistoryPlayerActionKind.ForgeCard && action.ControllerId == p.Id
                    && action.TargetId == 0, "history ledger records one ForgeCard player action");
                var payment = game.HistoryFacts.Query.Payments().LastOrDefault(x => x.EntityId == id);
                Check(payment != null && payment.ActionKind == HistoryPaymentKind.Forge && payment.Mana == 2
                    && payment.ControllerId == p.Id && payment.RelatedPlayId == 0,
                    "history ledger records a 2-Mana Forge payment, not a play payment");
                Check(game.HistoryFacts.Query.Plays().All(play => play.EntityId != id),
                    "history ledger records no CardPlayed for the forged card");
            }
            Check(p.Options().OfType<ForgeCardTask>().All(task => task.Source != y) && !ForgeCardTask.IsValid(p, y)
                && !game.Process(ForgeCardTask.Any(p, y)) && p.UsedMana == 2 && y.Card.Id == ForgedSanitize,
                "forged YOG_502t cannot be reforged or un-forged and charges nothing");
            Check(!Forge(game, y) && p.UsedMana == 2, "second Forge of the same card rejected");

            // Clone/snapshot with the forged card in hand, then cast the resumed forged spell.
            BlackTempleProof.VerifyCloneAndSnapshot(game, $"forged YOG_502 in hand (history={history})", branch =>
            {
                var resumed = branch.Player1.HandZone[position];
                Check(resumed.Card.Id == ForgedSanitize && resumed[GameTag.FORGED] == 1 && resumed[GameTag.FORGE] == 0
                    && resumed.Cost == 4 && resumed.ZonePosition == position && resumed.Id == id,
                    "clone/snapshot keeps forged definition, tag, cost, id and hand position");
                Check(branch.Process(HeroPowerTask.Any(branch.Player1)), "Armor Up! on resumed branch");
                Check(Cast(branch, resumed), "resumed forged YOG_502t cast");
                Check(branch.Player1.Hero.Armor == 5 && branch.Player1.UsedMana == 8
                    && resumed.Zone == branch.Player1.GraveyardZone,
                    "resumed forged spell gains 3 Armor on top of 2 (5 total) and costs 4");
            });
        }

        // Temporary Mana is spent before used Mana, like other deck actions.
        var temp = NewGame();
        var tp = temp.Player1;
        tp.BaseMana = 10;
        tp.UsedMana = 4;
        tp.TemporaryMana = 1;
        var tempCard = Hold(tp, Sanitize);
        Check(Forge(temp, tempCard) && tp.TemporaryMana == 0 && tp.UsedMana == 5 && tp.RemainingMana == 5
            && tp.TotalManaSpentThisGame == 2 && tempCard.Card.Id == ForgedSanitize,
            "Forge spends 1 temporary Mana then 1 used Mana and still counts 2 total");
    }

    private static void ForgeKeepsInHandEnchantments()
    {
        // (1) Real in-hand cost-reduction enchantment: Far Sight draws YOG_502 and attaches CS2_053e (-3 Cost).
        {
            var game = NewGame();
            var p = game.Player1;
            p.BaseMana = 10;
            p.UsedMana = 0;
            var drawn = Entity.FromCard(p, Cards.FromId(Sanitize)); // top of deck (Far Sight draws the last added card)
            p.DeckZone.Add(drawn);
            Check(Cast(game, Hold(p, "CS2_053")), "Far Sight accepted");
            Check(drawn.Zone == p.HandZone && drawn.Card.Id == Sanitize && drawn.Cost == 1 && drawn[GameTag.COST] == 1,
                "Far Sight's cost reduction enchantment puts YOG_502 in hand at 1 Cost");
            var discount = drawn.AppliedEnchantments?.SingleOrDefault(e => e.Card.Id == "CS2_053e");
            Check(discount != null && discount.Target == drawn, "CS2_053e attached to YOG_502");
            int enchantId = discount.Id, position = drawn.ZonePosition;
            p.UsedMana = 0; // isolate Forge from Far Sight's 3 Mana for the arithmetic below
            Check(Forge(game, drawn), "Forge accepted with retained cost enchantment");
            Check(drawn.Card.Id == ForgedSanitize && drawn.Cost == 1 && drawn[GameTag.COST] == 1
                && drawn.ZonePosition == position && drawn.Zone == p.HandZone,
                "forged YOG_502t keeps the in-hand -3 enchantment: Cost 1, same hand slot");
            Check(drawn.AppliedEnchantments?.Any(e => e.Id == enchantId && e.Card.Id == "CS2_053e" && e.Target == drawn) == true,
                "same CS2_053e enchantment entity stays attached after the transform");
            var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().Last(c => c.Entity.Id == drawn.Id);
            Check(change.Entity.Tags[GameTag.COST] == 1, "CHANGE_ENTITY publishes the retained effective Cost 1, not printed 4");
            Check(p.UsedMana == 2 && p.RemainingMana == 8, "Forge still charges 2 Mana (not the discounted card cost)");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged YOG_502t with retained cost enchantment", branch =>
            {
                var copy = branch.Player1.HandZone[position];
                var kept = copy.AppliedEnchantments?.SingleOrDefault(e => e.Card.Id == "CS2_053e");
                Check(copy.Card.Id == ForgedSanitize && copy[GameTag.FORGED] == 1 && copy.Cost == 1
                    && kept != null && kept.Id == enchantId && kept.Target == copy,
                    "clone/snapshot keeps the retained enchantment entity and discounted Cost 1");
                Check(Cast(branch, copy), "resumed discounted forged YOG_502t cast");
                Check(branch.Player1.UsedMana == 3 && branch.Player1.RemainingMana == 7 && branch.Player1.Hero.Armor == 3
                    && copy.Zone == branch.Player1.GraveyardZone,
                    "discounted forged YOG_502t charges 1 and resolves (gain 3 Armor)");
            });
        }

        // (2) In-hand spell-cost aura stays active on the new definition: Sorcerer's Apprentice gives YOG_502t Cost 3.
        {
            var game = NewGame();
            var p = game.Player1;
            p.BaseMana = 10;
            p.UsedMana = 0;
            Summon(p, "EX1_608"); // Sorcerer's Apprentice: Your spells cost (1) less, but not less than 1
            var y = Hold(p, Sanitize);
            game.AuraUpdate();
            Check(y.Cost == 3 && y[GameTag.COST] == 3, "Sorcerer's Apprentice aura puts held YOG_502 at Cost 3");
            Check(Forge(game, y), "Forge accepted under spell-cost aura");
            Check(y.Card.Id == ForgedSanitize && y.Cost == 3 && y[GameTag.COST] == 3
                && p.UsedMana == 2 && p.RemainingMana == 8,
                "forged YOG_502t is still a spell affected by the aura (Cost 3); Forge itself charged 2 Mana");
            var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().Last(c => c.Entity.Id == y.Id);
            Check(change.Entity.Tags[GameTag.COST] == 3, "CHANGE_ENTITY publishes the aura-adjusted Cost 3");
            Check(Cast(game, y) && p.UsedMana == 5 && p.RemainingMana == 5 && p.Hero.Armor == 3
                && y.Zone == p.GraveyardZone,
                "aura-adjusted forged YOG_502t casts for 3 Mana and resolves");
        }

        // (3) Generic forgeable minion: TTN_042 -> TTN_042t with an in-hand +4/+4 enchantment and new base stats.
        {
            var game = NewGame(seed: 139);
            var p = game.Player1;
            p.BaseMana = 10;
            p.UsedMana = 0;
            var crusher = (Minion)Hold(p, Crusher);
            int id = crusher.Id, position = crusher.ZonePosition;
            Check(crusher.AttackDamage == 3 && crusher.BaseHealth == 3 && crusher.Cost == 3,
                "fixture: TTN_042 is a 3/3 for 3");
            Generic.AddEnchantmentBlock(game, Cards.FromId("CS2_092e"), crusher, crusher);
            var buff = crusher.AppliedEnchantments?.SingleOrDefault(e => e.Card.Id == "CS2_092e");
            Check(buff != null && crusher.AttackDamage == 7 && crusher.BaseHealth == 7,
                "in-hand Blessing of Kings enchantment gives TTN_042 +4/+4 (7/7)");
            int buffId = buff.Id;
            Check(Forge(game, crusher), "generic minion forge accepted");
            var forged = (Minion)game.IdEntityDic[id];
            Check(crusher.Card.Id == ForgedCrusher && forged.Card.Id == ForgedCrusher && forged.Card.AssetId == 95936
                && forged[GameTag.FORGED] == 1 && forged[GameTag.FORGE] == 0 && forged[GameTag.FORGES_INTO] == 0,
                "TTN_042 transformed into TTN_042t (the forged 6/5 token: Forge +3/+2 on the 3/3 body)");
            Check(forged.AttackDamage == 10 && forged.BaseHealth == 9 && forged.Health == 9,
                $"forged minion rebases to TTN_042t's 6/5 base plus the retained +4/+4 (10/9), actual {forged.AttackDamage}/{forged.BaseHealth} health {forged.Health}");
            Check(forged.AppliedEnchantments?.Any(e => e.Id == buffId && e.Card.Id == "CS2_092e" && e.Target == forged) == true
                && forged.Zone == p.HandZone && forged.ZonePosition == position && forged.Id == id
                && forged.Cost == 3 && p.UsedMana == 2,
                "minion forge keeps the same enchantment entity, hand slot and id, charges 2 Mana");
            var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().Last(c => c.Entity.Id == id);
            Check(change.CardId == ForgedCrusher && change.Entity.Tags[GameTag.ATK] == 10
                && change.Entity.Tags[GameTag.HEALTH] == 9 && change.Entity.Tags[GameTag.COST] == 3,
                "minion CHANGE_ENTITY publishes rebased 10/9 stats and Cost 3");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_042t with retained +4/+4 in hand");
        }
    }

    private static void ForgeOnPreviousTurnAndMultipleForges()
    {
        var game = NewGame(seed: 149);
        var p = game.Player1;
        var o = game.Player2;
        // Turn 1 normally has one crystal; model a two-Mana turn with 8 already spent so later turns keep full Mana.
        p.BaseMana = 10;
        p.UsedMana = 8;
        p.TemporaryMana = 0;
        var first = Hold(p, Sanitize);
        Check(Forge(game, first) && p.UsedMana == 10 && p.RemainingMana == 0 && p.Hero.Armor == 0
            && first.Card.Id == ForgedSanitize, "turn-1 Forge spends the last two Mana and keeps the forged card in hand");
        Check(!Forge(game, first) && first.Card.Id == ForgedSanitize, "no Mana left on turn 1 for another Forge");
        Check(game.Process(EndTurnTask.Any(p)) && game.CurrentPlayer == o, "turn passes to opponent");
        var second = Hold(p, Sanitize);
        Check(!ForgeCardTask.IsValid(p, second) && !Forge(game, second) && second.Card.Id == Sanitize,
            "controller cannot forge during the opponent's turn");
        Check(game.Process(EndTurnTask.Any(o)) && game.CurrentPlayer == p && p.UsedMana == 0,
            "back to controller's next turn");
        Check(game.Process(HeroPowerTask.Any(p)) && p.Hero.Armor == 2 && p.UsedMana == 2, "Armor Up! before the forges");
        var third = Hold(p, Sanitize);
        int secondPos = second.ZonePosition, thirdPos = third.ZonePosition;
        Check(Forge(game, second) && Forge(game, third) && p.UsedMana == 6 && p.RemainingMana == 4
            && second.Card.Id == ForgedSanitize && third.Card.Id == ForgedSanitize
            && second.ZonePosition == secondPos && third.ZonePosition == thirdPos && second.Zone == p.HandZone,
            "two separate Forge cards can be forged in the same turn (no once-per-turn limit): 2+2 Mana");
        var enemyYeti = Summon(o, "CS2_182"); // 4/5
        var friendlyOgre = Summon(p, "CS2_200"); // 6/7
        Check(Cast(game, first) && first.Zone == p.GraveyardZone && p.UsedMana == 10 && p.RemainingMana == 0,
            "forged on turn 1, cast on a later turn for its printed 4 Mana");
        Check(p.Hero.Armor == 5 && p.Hero.Damage == 0 && o.Hero.Damage == 0,
            "forged spell gains 3 Armor on top of Armor Up!'s 2 (5 total); heroes take no damage");
        Check(enemyYeti.Zone == o.GraveyardZone && friendlyOgre.Damage == 5 && friendlyOgre.Health == 2
            && friendlyOgre.Zone == p.BoardZone,
            "forged spell cast later deals 5 (Armor 2+3) to all minions: 4/5 dies, 6/7 survives at 2");
        Check(second.Card.Id == ForgedSanitize && third.Card.Id == ForgedSanitize && second.Zone == p.HandZone
            && third.Zone == p.HandZone, "the other forged copies stay forged in hand for later turns");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "after turn-1 forge resolved later with another forged copy in hand");
    }

    private static void GenericForgeCards()
    {
        // Storm Giant (TTN_724 -> TTN_724t): the printed endless reforge exception keeps FORGE/FORGES_INTO on the token.
        var game = NewGame(seed: 157);
        var p = game.Player1;
        p.BaseMana = 10;
        p.UsedMana = 0;
        var giant = Hold(p, StormGiant);
        int id = giant.Id, position = giant.ZonePosition;
        Check(giant.Cost == 8 && giant[GameTag.FORGE] == 1 && giant[GameTag.FORGES_INTO] == 101596,
            "fixture: Storm Giant is an 8-Cost forgeable card");
        Check(Forge(game, giant) && giant.Card.Id == ForgedStormGiant && giant.Cost == 6 && giant[GameTag.COST] == 6
            && giant[GameTag.FORGE] == 1 && giant[GameTag.FORGES_INTO] == 101596 && giant[GameTag.FORGED] == 1
            && giant.Zone == p.HandZone && giant.ZonePosition == position && giant.Id == id && p.UsedMana == 2,
            "first Forge: Storm Giant becomes the 6-Cost forged token which keeps FORGE/FORGES_INTO=itself");
        Check(ForgeOption(p, giant) != null && Forge(game, giant) && giant.Card.Id == ForgedStormGiant
            && giant.Cost == 6 && giant.ZonePosition == position && p.UsedMana == 4,
            "TTN_724t can be forged again (endless reforge), staying the same token and hand slot, paying 2 more");
        Check(Forge(game, giant) && giant.Card.Id == ForgedStormGiant && p.UsedMana == 6 && p.RemainingMana == 4,
            "third reforge is also accepted with enough Mana (no once-per-turn or per-card cap)");
        Check(giant.Card.Implemented && Cards.FromId(StormGiant).Implemented
            && Cards.FromId(ForgedStormGiant).Implemented
            && giant.Card.Taunt && Cards.FromId(ForgedStormGiant).Taunt,
            "Storm Giant's printed Taunt/endless-reforge card is now implemented by the Forge tail batch; the shared Forge transform above is unchanged");
        Check(!game.HistoryFacts.Query.Plays().Any(play => play.EntityId == id) && game.HistoryFacts.EvidenceValid,
            "reforging Storm Giant records Forge actions, never plays");
    }

    private static void SanitizeBaseDamage()
    {
        // Armor 0: the un-forged spell deals 0: no minion takes damage or dies.
        {
            var game = NewGame(seed: 163);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            var friendly = Summon(p, "CS2_200"); // 6/7
            var enemy = Summon(o, "CS2_182"); // 4/5
            var shield = Summon(o, "EX1_008"); // 1/1 Divine Shield
            var spell = Hold(p, Sanitize);
            Check(p.Hero.Armor == 0 && Cast(game, spell), "un-forged YOG_502 cast with 0 Armor");
            Check(p.UsedMana == 4 && p.RemainingMana == 6 && p.Hero.Armor == 0 && spell.Zone == p.GraveyardZone,
                "YOG_502 costs 4 and gains no Armor when un-forged");
            Check(friendly.Damage == 0 && friendly.Health == 7 && friendly.Zone == p.BoardZone
                && enemy.Damage == 0 && enemy.Health == 5 && enemy.Zone == o.BoardZone
                && shield.Damage == 0 && shield[GameTag.DIVINE_SHIELD] == 1 && shield.Zone == o.BoardZone,
                "0 Armor: no minion takes damage, nothing dies, Divine Shield is not popped");
            Check(p.Hero.Damage == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0, "heroes untouched");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "YOG_502 at 0 Armor after casting");
        }

        // Armor 5: deal 5 to every minion on both sides; deaths, Deathrattles and Divine Shield resolve after the wave.
        {
            var game = NewGame(seed: 167);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            p.Hero.Armor = 5;
            var friendlyOgre = Summon(p, "CS2_200"); // 6/7 -> takes 5, survives at 2
            var friendlyHoarder = Summon(p, "EX1_096"); // 2/1, Deathrattle: Draw a card -> dies, draws
            var enemyYeti = Summon(o, "CS2_182"); // 4/5 -> dies
            var shield = Summon(o, "EX1_008"); // 1/1 Divine Shield -> shield pops, no damage
            var voidlord = Summon(o, "LOOT_368"); // 3/9, Deathrattle: summon three 1/3 Voidwalkers with Taunt
            voidlord.Damage = 4; // 5 Health left -> dies exactly to 5
            var enemyGolem = Summon(o, "CS2_186"); // 7/7 -> takes 5, survives at 2
            int pHandBefore = p.HandZone.Count, oHandBefore = o.HandZone.Count, oDeckBefore = o.DeckZone.Count;
            int pDeckBefore = p.DeckZone.Count;
            var spell = Hold(p, Sanitize);
            Check(Cast(game, spell), "un-forged YOG_502 cast with 5 Armor");
            Check(p.UsedMana == 4 && p.RemainingMana == 6 && p.Hero.Armor == 5 && p.Hero.Damage == 0
                && spell.Zone == p.GraveyardZone,
                "YOG_502 charges 4, keeps the 5 existing Armor (no gain, no Armor loss) and hits no hero");
            Check(friendlyOgre.Damage == 5 && friendlyOgre.Health == 2 && friendlyOgre.Zone == p.BoardZone,
                "friendly 6/7 takes exactly 5 and survives at 2");
            Check(enemyGolem.Damage == 5 && enemyGolem.Health == 2 && enemyGolem.Zone == o.BoardZone,
                "enemy 7/7 takes exactly 5 and survives at 2");
            Check(enemyYeti.Zone == o.GraveyardZone, "enemy 4/5 dies to 5");
            Check(shield.Zone == o.BoardZone && shield.Damage == 0 && shield[GameTag.DIVINE_SHIELD] == 0,
                "Divine Shield absorbs the 5-damage hit; the 1/1 survives undamaged with its shield gone");
            Check(friendlyHoarder.Zone == p.GraveyardZone && p.HandZone.Count == pHandBefore + 1
                && p.HandZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Count == pDeckBefore - 1,
                "friendly Loot Hoarder dies and its Deathrattle draws one card (held spell cast and drawn card added)");
            Check(voidlord.Zone == o.GraveyardZone, "the 5-Health-remaining Voidlord dies to 5");
            var walkers = o.BoardZone.Where(m => m.Card.Id == "CS2_065").ToArray();
            Check(walkers.Length == 3 && walkers.All(m => m.Damage == 0 && m.Health == 3 && m.Zone == o.BoardZone),
                "Voidlord's three 1/3 Voidwalkers are summoned by the Deathrattle after the wave and take no damage");
            Check(o.HandZone.Count == oHandBefore && o.DeckZone.Count == oDeckBefore && o.Hero.Damage == 0
                && o.Hero.Armor == 0, "enemy hero and zones are untouched by the damage");
            Check(p.Hero.Damage == 0 && p.Hero.Armor == 5, "friendly hero untouched by the minion-only damage");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "YOG_502 at 5 Armor after deaths and Deathrattles");
        }
    }

    private static void SanitizeForgedDamage()
    {
        // Forged with 0 Armor: gain 3 first, then deal the new 3 Armor as damage to all minions.
        {
            var game = NewGame(seed: 173);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            var friendly = Summon(p, "CS2_200"); // 6/7
            var enemy = Summon(o, "CS2_182"); // 4/5
            var spell = Hold(p, Sanitize);
            Check(Forge(game, spell) && p.UsedMana == 2 && p.Hero.Armor == 0 && spell.Card.Id == ForgedSanitize,
                "YOG_502 forged at 0 Armor for 2 Mana");
            Check(Cast(game, spell) && p.UsedMana == 6 && p.RemainingMana == 4 && spell.Zone == p.GraveyardZone,
                "forged YOG_502t costs 4 to cast after the 2-Mana Forge");
            Check(p.Hero.Armor == 3 && p.Hero.Damage == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0,
                "forged spell gains 3 Armor first (0 -> 3); heroes take no damage");
            Check(friendly.Damage == 3 && friendly.Health == 4 && friendly.Zone == p.BoardZone
                && enemy.Damage == 3 && enemy.Health == 2 && enemy.Zone == o.BoardZone,
                "with Armor 0 the forged spell gains 3 then deals exactly 3 to every minion (both sides)");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged YOG_502 at 0 Armor after resolution");
        }

        // Forged with 5 Armor: gain 3 -> 8 Armor, then deal 8 to all minions.
        {
            var game = NewGame(seed: 179);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            p.Hero.Armor = 5;
            var voidlord = Summon(o, "LOOT_368"); // 3/9 -> takes 8, survives at 1 (if 5 or 9 it dies)
            var enemyGolem = Summon(o, "CS2_186"); // 7/7 -> dies to 8
            var friendlyOgre = Summon(p, "CS2_200"); // 6/7 -> dies to 8
            var spell = Hold(p, Sanitize);
            Check(Forge(game, spell) && p.Hero.Armor == 5 && spell.Card.Id == ForgedSanitize,
                "forged at 5 Armor: forging itself gains nothing and keeps 5 Armor");
            Check(Cast(game, spell) && p.UsedMana == 6 && p.RemainingMana == 4 && p.Hero.Armor == 8,
                "forged YOG_502t gains 3 Armor (5 -> 8) before dealing damage");
            Check(voidlord.Zone == o.BoardZone && voidlord.Damage == 8 && voidlord.Health == 1,
                "a 9-Health minion takes exactly 8 (the new Armor) and survives at 1 Health");
            Check(enemyGolem.Zone == o.GraveyardZone && friendlyOgre.Zone == p.GraveyardZone,
                "7/7 bodies on both sides die to 8 damage");
            Check(p.Hero.Damage == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0 && spell.Zone == p.GraveyardZone,
                "heroes are untouched by the minion-only 8 damage");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged YOG_502 at 5 Armor after resolution");
        }

        // The forged token itself, created directly in hand (e.g. generated), has the same effect.
        {
            var game = NewGame(seed: 181);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            var enemy = Summon(o, "CS2_182"); // 4/5 -> takes 3, survives at 2
            var token = Hold(p, ForgedSanitize);
            Check(token.Card.Id == ForgedSanitize && token.Cost == 4 && token[GameTag.FORGED] == 1
                && Cast(game, token) && p.UsedMana == 4 && p.Hero.Armor == 3
                && enemy.Damage == 3 && enemy.Health == 2 && enemy.Zone == o.BoardZone,
                "YOG_502t played directly from hand (not forged this game) costs 4, gains 3 Armor and deals 3");
        }
    }

    private static void SanitizeSpellDamageIsIgnored()
    {
        // Un-forged at 5 Armor with Spell Damage +1 on board: damage stays exactly 5 (no "$" in the text).
        {
            var game = NewGame(seed: 191);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            p.Hero.Armor = 5;
            var totem = Summon(p, "CS2_052"); // 0/2, Spell Damage +1
            var friendlyOgre = Summon(p, "CS2_200"); // 6/7 -> 5 damage leaves 2 Health (scaled 6 would leave 1)
            var enemyGolem = Summon(o, "CS2_186"); // 7/7 -> 5 damage leaves 2 Health
            var enemyVoidlord = Summon(o, "LOOT_368"); // 3/9 -> 5 damage leaves 4 Health (scaled 6 would leave 3)
            Check(Cast(game, Hold(p, Sanitize)), "un-forged YOG_502 with Spell Damage +1 on board");
            Check(totem.Zone == p.GraveyardZone, "the 0/2 Spell Damage totem dies to the 5-damage wave");
            Check(friendlyOgre.Damage == 5 && friendlyOgre.Health == 2 && enemyGolem.Damage == 5
                && enemyGolem.Health == 2 && enemyVoidlord.Damage == 5 && enemyVoidlord.Health == 4
                && enemyVoidlord.Zone == o.BoardZone,
                "Spell Damage +1 does not scale Armor-based damage: 5 damage, not 6");
            Check(p.Hero.Armor == 5 && p.Hero.Damage == 0 && o.Hero.Damage == 0, "heroes and Armor unaffected");
        }

        // Forged at 5 Armor with Spell Damage +1: gains 3 -> 8 Armor, deals exactly 8 (not 8 + Spell Damage).
        {
            var game = NewGame(seed: 193);
            var p = game.Player1;
            var o = game.Player2;
            p.BaseMana = 10;
            p.UsedMana = 0;
            p.Hero.Armor = 5;
            var totem = Summon(p, "CS2_052"); // 0/2 Spell Damage +1
            var friendlyOgre = Summon(p, "CS2_200"); // 6/7 dies to 8
            var voidlord = Summon(o, "LOOT_368"); // 3/9 -> 8 damage leaves 1 (scaled 9 would kill it)
            var spell = Hold(p, Sanitize);
            Check(Forge(game, spell) && Cast(game, spell), "forge and cast with Spell Damage +1 on board");
            Check(p.Hero.Armor == 8 && totem.Zone == p.GraveyardZone && friendlyOgre.Zone == p.GraveyardZone
                && voidlord.Zone == o.BoardZone && voidlord.Damage == 8 && voidlord.Health == 1,
                "forged Armor-based 8 damage is not raised to 9 by Spell Damage +1");
            Check(p.Hero.Damage == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0, "heroes untouched");
        }
    }
}
