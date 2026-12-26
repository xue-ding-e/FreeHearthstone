using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// RLK_567 Shadow of Demise (Wild). The Wild original shares the CORE_RLK_567 held-form module and the
// RLK_567e2 defining enchantment ("Transforming into recent spells"): the original in hand is hidden and
// unplayable, each friendly spell cast transforms that same hand entity into a copy of the spell cast, and
// the held enchantment keeps listening until the copy is played or otherwise leaves the hand.
internal static class ShadowOfDemiseProof
{
    // Program.cs declares a top-level local Check helper; shadow it with Core2026Proof.Check here.
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    internal static void Run()
    {
        DefinitionAndAdmission();
        OriginalIsUnplayable();
        NonSpellsAndOpponentSpellsAreIgnored();
        ZeroCostSpellCopiesInPlace();
        NonZeroCostSpellCopiesAndIsCast();
        RecurrenceFollowsEachSpellUntilPlayed();
        CopiesOfOtherZonesAreInert();
        MultipleCopiesTransformIndependently();
        FullHandTransformsInPlace();
        CompositionIsCopied();
        CostModifierLimitation();
        Console.WriteLine("PASS Shadow of Demise RLK_567: admission, hidden original, in-hand spell copies, recurrence, independent copies, compositions and cost edge");
    }

    private static Game NewGame() => HeraldProof.New(CardClass.ROGUE);

    private static void DefinitionAndAdmission()
    {
        var card = Cards.FromId("RLK_567");
        Check(card != null && card.AssetId == 86092 && card.Id == "RLK_567", "RLK_567 resolves to DBF 86092");
        Check(card.Implemented && card.Collectible && card.ExcludeFromLegacyRandomPools,
            "RLK_567 is an implemented, collectible Wild card outside legacy random pools");
        Check(card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Cost == 0 && card.HideStat
            && card[GameTag.SPELL_SCHOOL] == 6 && card[(GameTag)1544] == 1,
            "RLK_567 is the 0-Cost Rogue Shadow spell with HIDE_STATS and LITERALLY_UNPLAYABLE");
        Check(card.Power?.HandEntryTask != null && card.Power.PowerTask == null && card.Power.Trigger == null
            && card.Power.Aura == null && card.Power.Enchant == null,
            "the original only enrolls its held form; it has no spell body of its own");
        Check(WildCatalog.IsConstructed("RLK_567") && Cards.IsFormatLegal(card, FormatType.FT_WILD)
            && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD) && !WildCatalog.IsAdmitted("RLK_567"),
            "RLK_567 is Wild-constructed legal without joining the historical pack waves");
        var actor = Cards.FromId("RLK_567e2");
        Check(actor.Implemented && actor.Type == CardType.ENCHANTMENT && !actor.Collectible
            && actor.Power?.RetainInHeldForm == true && actor.Power?.Trigger != null && actor.CopyHandTrigger && actor.ExpiresOnHandExit,
            "RLK_567e2 is the existing non-collectible recurring hand enchantment");
        Check(actor[GameTag.DEFINING_ENCHANTMENT] == 86092 && actor.Power.Enchant?.Effects?.Length == 1
            && actor.Power.Enchant.Effects[0].Tag == GameTag.SHIFTING_SPELL,
            "RLK_567e2 is the defining enchantment of RLK_567 and marks the shifting spell visual");
        Check(Cards.FromId("RLK_567e") is { Implemented: false }, "unused RLK_567e is not silently implemented");
        var core = Cards.FromId("CORE_RLK_567");
        Check(core.Implemented && core.Power?.HandEntryTask != null && core.HideStat && core.Cost == 0,
            "CORE_RLK_567 remains the same shared module on the CORE reprint");
    }

    private static void OriginalIsUnplayable()
    {
        var g = NewGame(); var p = g.Player1;
        var held = Add(p, "RLK_567");
        Check(held.Zone == p.HandZone && held.Card.Id == "RLK_567" && held is Spell, "original Shadow sits in hand as a Spell entity");
        Check(!held.IsPlayable && !held.IsPlayableByPlayer && held.IsPlayableByCardReq,
            "HIDE_STATS alone gates the original: no target requirement, but not playable");
        Check(!p.Options().OfType<PlayCardTask>().Any(t => t.Source?.Id == held.Id),
            "auto-play/AI options never offer the unplayable original");
        int hand = p.HandZone.Count; int mana = p.UsedMana;
        Check(!g.Process(PlayCardTask.Any(p, held)), "forcing PlayCardTask on the original is rejected");
        Check(held.Zone == p.HandZone && p.HandZone.Count == hand && p.UsedMana == mana && g.State == State.RUNNING,
            "rejected play leaves the original in hand and spends nothing");
    }

    private static void NonSpellsAndOpponentSpellsAreIgnored()
    {
        var g = NewGame(); var p = g.Player1; var opponent = p.Opponent;
        var held = Add(p, "RLK_567"); int slot = held.ZonePosition;
        Play(g, p, "CS2_182");
        Check(held.Card.Id == "RLK_567" && held.Zone == p.HandZone && held.ZonePosition == slot && !held.IsPlayable,
            "playing a friendly minion does not transform Shadow");
        End(g);
        var enemyFireball = Add(opponent, "CS2_029");
        PlayEntity(g, opponent, enemyFireball, p.Hero);
        Check(held.Card.Id == "RLK_567" && held.Zone == p.HandZone && !held.IsPlayable,
            "an opponent's spell does not transform Shadow");
        Check(p.Hero.Damage == 6, "opponent's Fireball still resolved");
    }

    private static void ZeroCostSpellCopiesInPlace()
    {
        var g = NewGame(); var p = g.Player1; var opponent = p.Opponent;
        var shadow = Add(p, "RLK_567"); int entityId = shadow.Id; int slot = shadow.ZonePosition;
        var first = Summon(opponent, "CS2_200"); var second = Summon(opponent, "CS2_200");
        var actor = shadow.AppliedEnchantments.Single(e => e.Card.Id == "RLK_567e2");
        int actors = g.IdEntityDic.Values.OfType<Enchantment>().Count(e => e.Card.Id == "RLK_567e2");
        var backstab = Add(p, "CS2_072");
        int entities = g.IdEntityDic.Count;
        int cursor = g.PowerHistory.Full.Count;
        Check(backstab.Cost == 0, "fixture Backstab is a 0-Cost spell");
        PlayEntity(g, p, backstab, first);
        Check(first.Damage == 2, "original Backstab dealt 2 damage");
        Check(shadow.Card.Id == "CS2_072" && shadow.Zone == p.HandZone && shadow.Id == entityId
            && shadow.ZonePosition == slot, "Shadow transformed in place into Backstab and stayed in its hand slot");
        Check(shadow.Cost == 0 && !shadow.Card.HideStat && ReferenceEquals(shadow.Power, Cards.FromId("CS2_072").Power)
            && !ReferenceEquals(shadow.Power, Cards.FromId("RLK_567").Power),
            "copied Backstab is a normal, playable 0-Cost spell running Backstab's power");
        Check(shadow.AppliedEnchantments?.Count(e => e.Card.Id == "RLK_567e2") == 1
            && shadow.AppliedEnchantments.Single(e => e.Card.Id == "RLK_567e2").Id == actor.Id
            && g.IdEntityDic.Values.OfType<Enchantment>().Count(e => e.Card.Id == "RLK_567e2") == actors,
            "the single recurring actor is retained without a duplicate or orphan enchantment");
        Check(g.IdEntityDic.Count == entities, "transformation creates no orphan entity");
        Check(g.PowerHistory.Full.Skip(cursor).OfType<SabberStoneCore.Kettle.PowerHistoryChangeEntity>()
            .Any(e => e.Entity.Id == entityId && e.CardId == "CS2_072"),
            "transformation is published as CHANGE_ENTITY for the held entity");
        Check(shadow.IsPlayable && p.Options().OfType<PlayCardTask>()
            .Any(t => t.Source?.Id == shadow.Id && t.Target?.Id == second.Id)
            && !p.Options().OfType<PlayCardTask>()
                .Any(t => t.Source?.Id == shadow.Id && t.Target?.Id == first.Id),
            "copied Backstab uses its own undamaged-minion targeting, not Shadow's hidden state");
        PlayEntity(g, p, shadow, second);
        Check(second.Damage == 2 && p.UsedMana == 0, "casting the copied Backstab paid 0 mana and repeated its 2 damage");
        Check(shadow.Zone == p.GraveyardZone && !p.HandZone.Contains(shadow) && p.HandZone.Count == 0,
            "the copy is consumed normally to the graveyard");
        Check(shadow.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_567e2") != true,
            "the recurring actor expires when the copy leaves the hand");
    }

    private static void NonZeroCostSpellCopiesAndIsCast()
    {
        var g = NewGame(); var p = g.Player1; var enemy = p.Opponent;
        var shadow = Add(p, "RLK_567");
        PlayEntity(g, p, Add(p, "CS2_029"), enemy.Hero);
        Check(enemy.Hero.Damage == 6 && p.UsedMana == 4, "original Fireball was cast for its 4 mana and dealt 6");
        Check(shadow.Card.Id == "CS2_029" && shadow.Zone == p.HandZone && shadow.Cost == 4 && shadow.IsPlayable,
            "Shadow copies the non-zero-cost Fireball with its printed 4 cost and is playable");
        Check(ReferenceEquals(shadow.Power, Cards.FromId("CS2_029").Power), "copied Fireball runs Fireball's power");
        PlayEntity(g, p, shadow, enemy.Hero);
        Check(enemy.Hero.Damage == 12 && p.UsedMana == 4,
            "copied Fireball paid its own 4 mana and dealt 6 more damage");
        Check(shadow.Zone == p.GraveyardZone && p.HandZone.Count == 0, "copied Fireball was consumed normally");
    }

    private static void RecurrenceFollowsEachSpellUntilPlayed()
    {
        var g = NewGame(); var p = g.Player1; var enemy = p.Opponent;
        var shadow = Add(p, "RLK_567"); int entityId = shadow.Id;
        int actorId = shadow.AppliedEnchantments.Single(e => e.Card.Id == "RLK_567e2").Id;
        PlayEntity(g, p, Add(p, "GAME_005"));
        Check(shadow.Card.Id == "GAME_005" && shadow.Cost == 0 && shadow.Zone == p.HandZone && shadow.Id == entityId,
            "a first 0-Cost spell (the Coin) transforms Shadow into that spell");
        PlayEntity(g, p, Add(p, "CS2_029"), enemy.Hero);
        Check(shadow.Card.Id == "CS2_029" && shadow.Cost == 4 && shadow.Zone == p.HandZone && shadow.Id == entityId,
            "a later spell transforms the same held entity again, following the latest cast");
        Check(shadow.AppliedEnchantments?.Count(e => e.Card.Id == "RLK_567e2") == 1
            && shadow.AppliedEnchantments.Single(e => e.Card.Id == "RLK_567e2").Id == actorId,
            "recurrence reuses the same single actor while held");
        int heroDamage = enemy.Hero.Damage;
        PlayEntity(g, p, shadow, enemy.Hero);
        Check(enemy.Hero.Damage == heroDamage + 6 && shadow.Zone == p.GraveyardZone,
            "casting the latest copy resolves Fireball and consumes the card");
        Check(shadow.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_567e2") != true,
            "the actor is gone once the copy is played");
        PlayEntity(g, p, Add(p, "GAME_005"));
        Check(shadow.Card.Id == "CS2_029" && shadow.Zone == p.GraveyardZone && p.HandZone.Count == 0,
            "a later spell cannot re-transform the already played copy or create another Shadow");
    }

    private static void CopiesOfOtherZonesAreInert()
    {
        var g = NewGame(); var p = g.Player1;
        var inDeck = Entity.FromCard(p, Cards.FromId("RLK_567"));
        p.DeckZone.Add(inDeck, 0);
        var inSetaside = Entity.FromCard(p, Cards.FromId("RLK_567"));
        p.SetasideZone.Add(inSetaside);
        var discarded = Add(p, "RLK_567");
        p.HandZone.Remove(discarded); p.GraveyardZone.Add(discarded);
        Play(g, p, "GAME_005");
        Check(inDeck.Card.Id == "RLK_567" && inDeck.Zone == p.DeckZone && inSetaside.Card.Id == "RLK_567"
            && inSetaside.Zone == p.SetasideZone && discarded.Card.Id == "RLK_567" && discarded.Zone == p.GraveyardZone,
            "Shadow outside the hand (deck, setaside, discarded) never transforms or copies a friendly spell");
    }

    private static void MultipleCopiesTransformIndependently()
    {
        var g = NewGame(); var p = g.Player1; var enemy = p.Opponent;
        var left = Add(p, "RLK_567"); var right = Add(p, "RLK_567");
        int leftId = left.Id; int rightId = right.Id;
        int leftActor = left.AppliedEnchantments.Single(e => e.Card.Id == "RLK_567e2").Id;
        int rightActor = right.AppliedEnchantments.Single(e => e.Card.Id == "RLK_567e2").Id;
        Check(leftActor != rightActor && left.Id != right.Id, "each Shadow owns a distinct entity and actor");
        PlayEntity(g, p, Add(p, "GAME_005"));
        Check(left.Card.Id == "GAME_005" && right.Card.Id == "GAME_005" && left.Zone == p.HandZone
            && right.Zone == p.HandZone && left.Id == leftId && right.Id == rightId,
            "both held Shadows transform on the same friendly spell");
        PlayEntity(g, p, left);
        Check(left.Zone == p.GraveyardZone && right.Zone == p.HandZone && right.Card.Id == "GAME_005",
            "playing one copy leaves the other copy held");
        PlayEntity(g, p, Add(p, "CS2_029"), enemy.Hero);
        Check(right.Card.Id == "CS2_029" && right.Cost == 4 && right.Zone == p.HandZone && right.Id == rightId
            && right.AppliedEnchantments?.Count(e => e.Card.Id == "RLK_567e2") == 1
            && right.AppliedEnchantments.Single(e => e.Card.Id == "RLK_567e2").Id == rightActor,
            "the remaining copy keeps its own actor and transforms into the next spell");
        Check(left.Card.Id == "GAME_005" && left.Zone == p.GraveyardZone,
            "the already played copy is unaffected by the later spell");
        PlayEntity(g, p, right, enemy.Hero);
        Check(enemy.Hero.Damage == 12 && right.Zone == p.GraveyardZone && left.Zone == p.GraveyardZone,
            "each transformed copy casts independently for 6 damage");
    }

    private static void FullHandTransformsInPlace()
    {
        var g = NewGame(); var p = g.Player1;
        var held = Add(p, "RLK_567");
        while (p.HandZone.Count < 9) Add(p, "CS2_182");
        var spell = Add(p, "GAME_005");
        int before = p.HandZone.Count;
        PlayEntity(g, p, spell);
        Check(p.HandZone.Count == before - 1 && held.Zone == p.HandZone && held.Card.Id == "GAME_005"
            && held.ZonePosition == 0, "full hand: in-place transformation consumes no extra hand slot");
    }

    private static void CompositionIsCopied()
    {
        foreach (string length in new[] { "CAP_405tb1", "CAP_405tb2", "CAP_405tb3" })
        {
            var g = OfflinePoolTestRecipes.NewGame(); var p = g.Player1;
            var shadow = Generic.DrawCard(p, Cards.FromId("RLK_567"));
            var trial = Generic.DrawCard(p, Cards.FromId(length));
            trial[GameTag.MODULAR_ENTITY_PART_1] = Cards.FromId("CAP_405t5").AssetId;
            trial[GameTag.MODULAR_ENTITY_PART_2] = Cards.FromId("CAP_405t8").AssetId;
            Check(g.Process(PlayCardTask.Any(p, trial)), "composed trial cast " + length);
            var copy = g.IdEntityDic[shadow.Id];
            Check(copy.Card.Id == length && copy.Zone == p.HandZone
                && copy[GameTag.MODULAR_ENTITY_PART_1] == Cards.FromId("CAP_405t5").AssetId
                && copy[GameTag.MODULAR_ENTITY_PART_2] == Cards.FromId("CAP_405t8").AssetId,
                "Shadow copies the chosen trial components in order: " + length);
        }
    }

    private static void CostModifierLimitation()
    {
        // Shared limitation of the existing CORE_RLK_567 module (B15HeldFormCardsProof.ShadowOfDemise also
        // asserts "recurs without discounts"): the held transform copies the cast spell's Card definition and
        // composition, not the consumed spell entity's cost overlay/enchantments, so a reduced spell's copy
        // returns at its printed cost. Kept explicit here instead of pretending an exact cost copy.
        var g = NewGame(); var p = g.Player1; var enemy = p.Opponent;
        var shadow = Add(p, "RLK_567");
        var discounted = Add(p, "CS2_029");
        Effects.ReduceCost(2).ApplyTo(discounted);
        Check(discounted.Cost == 2, "fixture Fireball is reduced from 4 to 2");
        PlayEntity(g, p, discounted, enemy.Hero);
        Check(p.UsedMana == 2 && enemy.Hero.Damage == 6, "the discounted original paid 2 mana");
        Check(shadow.Card.Id == "CS2_029" && shadow.Zone == p.HandZone && shadow.Cost == 4,
            "known limitation (same as CORE_RLK_567): entity cost modifier is not copied; copy uses printed 4 cost");
    }
}
