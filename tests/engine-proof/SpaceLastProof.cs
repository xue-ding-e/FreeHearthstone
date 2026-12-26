using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

// SPACE last (`--space-last-only`): the remaining SPACE gaps after the integrated WildSpaceBatch / WildStarshipSpaces /
// WildSpacePackage / WildSpaceTailBatch / WildSpaceFinalBatch baseline. Official data: facts/violet-hold-2026-09.json
// overlay + zhCN-258741.json + wiki.gg card notes.
//   GDB_447 预言者努波顿 (Farseer Nobundo) + GDB_136t 星系投影 (The Galaxy's Lens)
//   SC_013 玛润 (Grunty)
internal static class SpaceLastProof
{
    private const string Uluu = "GDB_854";
    private const string Velen = "GDB_131";
    private const string Kiljaeden = "GDB_145";
    private const string PortalActor = "GDB_145e";
    private const string LegionPower = "GDB_145e2";
    private const string Nobundo = "GDB_447";
    private const string Lens = "GDB_136t";
    private const string Grunty = "SC_013";
    private const string Yeti = "CS2_182";       // 4/5 vanilla
    private const string Croc = "CS2_120";       // 2/3 vanilla
    private const string Shieldbearer = "EX1_405"; // 0/4 Taunt
    private const string Wisp = "CS2_231";       // 1/1
    private const string Elusive = "CORE_NEW1_023"; // 3/2 Elusive (can't be targeted by spells)
    private const string Fireball = "CS2_029";   // 4-mana Fire spell, 6 damage to any character
    private const string Frostbolt = "CS2_024";  // 2-mana Frost spell, 3 damage + Freeze
    private const string ArcaneIntellect = "CS2_023"; // 3-mana Arcane spell, draw 2
    private const string Hex = "EX1_246";        // 3-mana Shaman spell, transform a minion into a 0/1 Taunt Frog
    private const string Rockbiter = "CS2_045";  // 1-mana Shaman spell, give a friendly character +3 Attack this turn
    private const int Space = 1935;
    private const GameTag ColossalTag = (GameTag)2247;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("space-last: " + message);
    }

    internal static void Run()
    {
        Case(Registration, "registration, official data, Wild admission and out-of-Standard");
        Case(UluuEverdrifter, "GDB_854 rolls two random legal Choose One options each turn in hand, excludes transform/Fatespinner, plays branches/Fandral without Spell Damage, clone/snapshot");
        Case(VelenReplay, "GDB_131 replays other Draenei Battlecries and Deathrattles from play history (Velen excluded, non-Draenei ignored, after-Velen plays included)");
        Case(KiljaedenPortal, "GDB_145 replaces the deck with 30 portal Demons, draws random Demons, refills, buffs +2/+2 each turn, second KJ keeps portal");
        Case(NobundoOpensLens, "GDB_447 deathrattle opens GDB_136t ready with full durability; empty activation does nothing");
        Case(LensAbsorbUntargeted, "GDB_136t absorbs the next friendly spell once; activation casts an untargeted spell for 0");
        Case(LensAbsorbTargeted, "GDB_136t absorbed Fireball offers spell-legal targets only, casts Fireball on activation, two uses");
        Case(LensTargetingRules, "GDB_136t absorbed Hex/Rockbiter follow the absorbed spell's targeting rules");
        Case(LensSecondSpellNotAbsorbed, "GDB_136t Spellburst spends once; a later spell does not replace the absorbed spell");
        Case(LensCloneSnapshot, "GDB_136t absorbed payload survives clone/snapshot and casts the absorbed spell");
        Case(GruntyAllFourShots, "SC_013 summons four random Murlocs and fires four player-picked forced attacks left to right");
        Case(GruntyEdges, "SC_013 no enemies, full board, repeated target, combat deaths and original attack budget untouched");
        Case(GruntyCloneSnapshot, "SC_013 summoned Murlocs and pending target choices survive clone/snapshot");
        Console.WriteLine("PASS space-last: GDB_854 Uluu, the Everdrifter (two random legal Choose One options each turn "
            + "in hand, transform/Fatespinner excluded, branch play, Fandral both, no Spell Damage), "
            + "GDB_131 Velen, Leader of the Exiled (replays other Draenei Battlecries and "
            + "Deathrattles from play history; Velen excluded, non-Draenei ignored, random-target Battlecry), "
            + "GDB_145 Kil'jaeden + GDB_145e/GDB_145e2 (endless 30-Demon portal, portal draws "
            + "and refill, +2/+2 end-of-turn stacks), GDB_447 Farseer Nobundo + GDB_136t The Galaxy's Lens (Spellburst "
            + "absorb, absorbed-spell targeting, Cast {0} location activation) and SC_013 Grunty (four random Murlocs, "
            + "player-picked forced attacks left to right), with clone/snapshot/history state");
    }

    private static void Case(Action proof, string name)
    {
        try { proof(); }
        catch (Exception e) { throw new Exception("FAIL space-last [" + name + "]: " + e.Message, e); }
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.SHAMAN, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, int p1Deck = 30, int p2Deck = 30,
        FormatType format = FormatType.FT_WILD, GenerationFormat poolFormat = GenerationFormat.Wild)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = format, PoolFormat = poolFormat, RandomSeed = seed,
            Player1StartingHand = new[] { Yeti }, Player2StartingHand = new[] { Croc },
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.SetasideZone.Add(player.DeckZone.Remove(card));
            player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        }
        FillDeck(game.Player1, Yeti, p1Deck);
        FillDeck(game.Player2, Croc, p2Deck);
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddHand(game.Player2, id);
        return game;
    }

    private static void FillDeck(Controller player, string id, int count)
    {
        for (int i = 0; i < count; i++) player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(id)));
    }

    private static IPlayable AddHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static Minion Place(Controller player, string id, int position = -1)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void SetMana(Controller player, int baseMana, int used = 0)
    {
        player.BaseMana = baseMana; player.UsedMana = used; player.TemporaryMana = 0;
    }

    private static void End(Game game) => Core2026Proof.End(game);

    private static void EndRound(Game game)
    {
        Controller start = game.CurrentPlayer;
        for (int i = 0; i < 4; i++)
        {
            End(game);
            if (game.CurrentPlayer == start) break;
        }
    }

    private static PlayCardTask FindPlay(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        return player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            ReferenceEquals(t.Source, card) && (target == null ? t.ActionTarget == null : t.ActionTarget?.Id == target.Id));
    }

    private static IPlayable PlayAny(Game game, Controller player, string id, ICharacter target = null, int baseMana = 10)
    {
        var card = AddHand(player, id);
        SetMana(player, baseMana);
        var task = FindPlay(game, player, card, target);
        Check(task != null, "legal play option for " + id + " [turn=" + game.CurrentPlayer.Id + "/" + player.Id + " state=" + game.State
            + " mana=" + player.RemainingMana + " hand=" + player.HandZone.Count
            + " options=" + string.Join(" | ", player.Options().OfType<PlayCardTask>().Select(t => t.FullPrint())) + "]");
        Check(game.Process(task), "play accepted for " + id);
        return card;
    }

    private static void PlayHand(Game game, Controller player, IPlayable card, ICharacter target = null, int baseMana = 10)
    {
        SetMana(player, baseMana);
        var task = FindPlay(game, player, card, target);
        Check(task != null, "legal play option for " + card.Card.Id + (target == null ? "" : " targeting " + target.Id));
        Check(game.Process(task), "play accepted for " + card.Card.Id);
    }

    private static void Kill(Game game, Minion minion)
    {
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static BoardObject[] Locations(Controller player) => player.BoardZone.GetLocations();

    private static BoardObject OpenLens(Game game, Controller player)
    {
        var nobundo = Place(player, Nobundo);
        Check(nobundo.Zone == player.BoardZone, "fixture: Nobundo on board");
        Kill(game, nobundo);
        var lens = Locations(player).SingleOrDefault();
        Check(lens != null && lens.Card.Id == Lens, "Nobundo's Deathrattle opened GDB_136t The Galaxy's Lens");
        return lens;
    }

    private static ActivateLocationTask[] Activations(Controller player, string lensId = Lens) =>
        player.Options().OfType<ActivateLocationTask>().Where(t => t.Source?.Card.Id == lensId).ToArray();

    private static bool Activate(Game game, Controller player, IPlayable target = null, string lensId = Lens)
    {
        var options = Activations(player, lensId);
        var task = options.FirstOrDefault(t => (t.ActionTarget?.Id ?? 0) == (target?.Id ?? 0));
        Check(task != null, "activation option for " + lensId + " target=" + (target?.Card.Id ?? "<none>")
            + " (options: " + string.Join(",", options.Select(t => t.ActionTarget?.Card.Id ?? "<none>")) + ")");
        return game.Process(task);
    }

    private static int StoredSpellId(IPlayable lens)
    {
        var entry = PayloadRules.Entries(lens, 1).FirstOrDefault();
        return entry == null ? 0 : entry.Card.AssetId;
    }

    private static bool HasStoredSpell(IPlayable lens, string id) =>
        PayloadRules.Entries(lens, 1).Any(e => e.Card.Id == id);

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    private static bool IsPortalDemon(IPlayable card) => card.Card.Type == CardType.MINION
        && card.Card.IsRace(Race.DEMON) && card.Card.Id != Kiljaeden;

    private static int LegionStacks(IPlayable card) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == LegionPower) ?? 0;

    private static void CheckPortalDeck(Controller owner, int stacks, string what)
    {
        Check(KiljaedenRules.PortalActive(owner) && KiljaedenRules.PortalStacks(owner) == stacks,
            what + ": portal active with " + stacks + " +2/+2 stack(s) (active=" + KiljaedenRules.PortalActive(owner)
            + ", stacks=" + KiljaedenRules.PortalStacks(owner) + ")");
        Check(owner.DeckZone.Count == 30 && owner.DeckZone.All(c => IsPortalDemon(c) && c.Card.Implemented
            && c.Card.Id != Kiljaeden), what + ": the portal is a full 30-card deck of implemented Demons, never Kil'jaeden");
        foreach (IPlayable card in owner.DeckZone)
        {
            var minion = card as Minion;
            Check(minion != null && minion.AttackDamage == card.Card.ATK + 2 * stacks && minion.Health == card.Card.Health + 2 * stacks
                && LegionStacks(card) == stacks, what + ": every portal Demon has " + stacks + " Legion's Power (+2/+2) stack(s): "
                + card.Card.Id + " atk=" + (minion?.AttackDamage ?? -1) + "/hp=" + (minion?.Health ?? -1)
                + " printed=" + card.Card.ATK + "/" + card.Card.Health + " stacks=" + LegionStacks(card));
        }
    }

    private static void PlayBranch(Game game, Controller player, IPlayable card, int chooseOne, ICharacter target = null, int baseMana = 10)
    {
        SetMana(player, baseMana);
        var task = player.Options().OfType<PlayCardTask>().FirstOrDefault(t => ReferenceEquals(t.Source, card)
            && t.ChooseOne == chooseOne && (target == null ? t.ActionTarget == null : t.ActionTarget?.Id == target.Id));
        Check(task != null, "legal branch " + chooseOne + " play for " + card.Card.Id + " target=" + (target?.Card.Id ?? "<none>")
            + " options=" + string.Join(";", player.Options().OfType<PlayCardTask>().Where(t => ReferenceEquals(t.Source, card))
                .Select(t => t.ChooseOne + ":" + (t.ActionTarget?.Card.Id ?? "-"))));
        Check(game.Process(task), "branch " + chooseOne + " play accepted for " + card.Card.Id);
    }

    // ------------------------------------------------------------------ GDB_854 Uluu, the Everdrifter

    private static void UluuEverdrifter()
    {
        // (a) Option pool: executable legal collectible Choose One option spells; transform-self forms and Fatespinner's
        // ChangeEntity options excluded; Wild and Standard pools respect the game's format.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Card[] wild = UluuRules.OptionPool(g, g.Player1);
            Check(wild.Length > 20 && wild.All(c => c.Type == CardType.SPELL && c.Power?.PowerTask != null),
                "Wild option pool holds executable Choose One option spells (" + wild.Length + ")");
            Check(wild.Any(c => c.Id == "AT_037a") && wild.Any(c => c.Id == "EX1_154a"),
                "Wild option pool includes classic Wild Choose One options (Living Roots / Wrath branches)");
            Check(wild.All(c => c.Id != "EX1_165a" && c.Id != "EX1_165b" && c.Id != "ICC_047a" && c.Id != "ICC_047b"),
                "transform-self options (Druid of the Claw forms) and Fatespinner's ChangeEntity options are excluded");
            Check(wild.Any(UluuRules.RequiresTarget) && wild.Any(c => !UluuRules.RequiresTarget(c)),
                "pool contains both targeted and untargeted options");
            var sg = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37, format: FormatType.FT_STANDARD, poolFormat: GenerationFormat.Standard);
            Card[] standard = UluuRules.OptionPool(sg, sg.Player1);
            Check(standard.Length > 0 && standard.All(c => c.Type == CardType.SPELL && c.Power?.PowerTask != null),
                "Standard option pool holds executable Standard Choose One option spells (" + standard.Length + ")");
            Check(standard.Length < wild.Length && standard.All(s => wild.Any(w => w.Identity == s.Identity)),
                "the Standard pool is a strict subset of the Wild pool (" + standard.Length + " vs " + wild.Length + ")");
            Check(wild.Any(w => standard.All(s => s.Identity != w.Identity)),
                "the format filter drops Wild-only Choose One options from the Standard pool");
        }

        // (b) Turn-start roll while in hand: plain 5/4 before the roll, two legal distinct options at the owner's turn
        // start, script tags 1/2 referencing them, branch options in the controller's play options, reroll next turn.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var ulul = AddHand(p1, Uluu);
            Check(!ulul.ChooseOne && ulul.ChooseOnePlayables == null, "before the roll Uluu is a plain 5/4, not a Choose One card");
            Check(p1.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == ulul.Id).All(t => t.ChooseOne <= 0),
                "before the roll Uluu offers only a plain play option");
            End(g); End(g);
            Check(g.CurrentPlayer == p1, "fixture: back to the owner's turn; the turn-start roll fired");
            Check(ulul.ChooseOne && ulul.ChooseOnePlayables != null && ulul.ChooseOnePlayables.Length == 2,
                "the turn-start trigger gave Uluu two Choose One options and made it a Choose One card");
            IPlayable optionA = ulul.ChooseOnePlayables[0], optionB = ulul.ChooseOnePlayables[1];
            Check(optionA != null && optionB != null && optionA.Id != optionB.Id && optionA.Card.Id != optionB.Card.Id
                && optionA.Card.Type == CardType.SPELL && optionB.Card.Type == CardType.SPELL
                && optionA.Zone == p1.SetasideZone && optionB.Zone == p1.SetasideZone
                && optionA[GameTag.PARENT_CARD] == ulul.Id && optionB[GameTag.PARENT_CARD] == ulul.Id,
                "the two options are distinct spell entities in set-aside linked to Uluu");
            Check(ulul[GameTag.TAG_SCRIPT_DATA_NUM_1] == optionA.Id && ulul[GameTag.TAG_SCRIPT_DATA_NUM_2] == optionB.Id,
                "script tags 1/2 reference the two option entities for the choice text builder");
            Check(!(UluuRules.RequiresTarget(optionA.Card) && UluuRules.RequiresTarget(optionB.Card)),
                "the roll never gives two options that both require a target");
            Card[] pool = UluuRules.OptionPool(g, p1);
            Check(pool.Any(c => c.Id == optionA.Card.Id) && pool.Any(c => c.Id == optionB.Card.Id),
                "both rolled options come from the legal option pool");
            var branchOpts = p1.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == ulul.Id).ToArray();
            Check(branchOpts.Any(t => t.ChooseOne == 1) && branchOpts.Any(t => t.ChooseOne == 2)
                && branchOpts.All(t => t.ChooseOne == 1 || t.ChooseOne == 2),
                "the controller now has play options for both Choose One branches");
            Check(branchOpts.Where(t => t.ChooseOne == 1).All(t => UluuRules.RequiresTarget(optionA.Card) ? t.ActionTarget != null : t.ActionTarget == null),
                "branch 1 options follow option 1's own targeting rules");
            Check(branchOpts.Where(t => t.ChooseOne == 2).All(t => UluuRules.RequiresTarget(optionB.Card) ? t.ActionTarget != null : t.ActionTarget == null),
                "branch 2 options follow option 2's own targeting rules");
            var oldA = optionA; var oldB = optionB;
            End(g); End(g);
            Check(g.CurrentPlayer == p1 && ulul.ChooseOnePlayables.Length == 2
                && ulul.ChooseOnePlayables[0].Id != oldA.Id && ulul.ChooseOnePlayables[1].Id != oldB.Id,
                "the next turn start rerolled two new option entities");
            Check(oldA.Zone != p1.SetasideZone && oldB.Zone != p1.SetasideZone
                && p1.SetasideZone.Count(c => c[GameTag.PARENT_CARD] == ulul.Id) == 2,
                "the previous option entities were retired from set-aside; exactly the two current options remain linked to Uluu");
        }

        // (c) Known option pair pinned through SetChoices: AT_037a 缠人根须 (Deal 2 damage) and AT_037b 并蒂树苗
        // (Summon two 1/1 Saplings). Branch 1 is targeted and deals 2; branch 2 is untargeted and summons two Saplings.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var enemy = Place(p2, Yeti);
            var ulul = AddHand(p1, Uluu);
            UluuRules.SetChoices(p1, ulul, Cards.FromId("AT_037a"), Cards.FromId("AT_037b"));
            var branches = p1.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == ulul.Id).ToArray();
            Check(branches.Any(t => t.ChooseOne == 1 && t.ActionTarget?.Id == enemy.Id)
                && branches.Any(t => t.ChooseOne == 2 && t.ActionTarget == null)
                && branches.All(t => t.ChooseOne == 1 || t.ChooseOne == 2),
                "known pair: branch 1 (2 damage) offers the enemy Yeti target; branch 2 (two Saplings) is untargeted");
            PlayBranch(g, p1, ulul, 1, enemy);
            Check(p1.UsedMana == 4 && ulul.Zone == p1.BoardZone && enemy.Damage == 2 && enemy.Zone == p2.BoardZone,
                "playing branch 1 paid 4 mana, put Uluu on the board and dealt 2 damage to the chosen enemy Yeti");
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Id == ulul.Id, "branch 1 did not summon Saplings");
        }
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var ulul = AddHand(p1, Uluu);
            UluuRules.SetChoices(p1, ulul, Cards.FromId("AT_037a"), Cards.FromId("AT_037b"));
            PlayBranch(g, p1, ulul, 2);
            var saplings = p1.BoardZone.Where(m => m.Card.Id == "AT_037t").ToArray();
            Check(p1.UsedMana == 4 && ulul.Zone == p1.BoardZone && saplings.Length == 2
                && saplings.All(m => m.AttackDamage == 1 && m.Health == 1),
                "playing branch 2 paid 4 mana and summoned two 1/1 Saplings without targeting anything");
        }

        // (d) Spell Damage does not increase Uluu's Choose One effect (official patch 31.2 bug fix).
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var enemy = Place(p2, Yeti);
            Place(p1, "CS2_142"); // Kobold Geomancer: Spell Damage +1
            Check(p1.CurrentSpellPower >= 1, "fixture: Spell Damage +1 from Kobold Geomancer");
            var ulul = AddHand(p1, Uluu);
            UluuRules.SetChoices(p1, ulul, Cards.FromId("AT_037a"), Cards.FromId("AT_037b"));
            PlayBranch(g, p1, ulul, 1, enemy);
            Check(enemy.Damage == 2, "Uluu's Choose One 2-damage effect is not increased by Spell Damage (got " + enemy.Damage + ")");
        }

        // (e) Fandral Staghelm's Choose Both combines the two rolled effects into a single play: 2 damage to the chosen
        // enemy Yeti and two 1/1 Saplings from the same play.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var enemy = Place(p2, Yeti);
            string fandralId = Cards.FromId("OG_044")?.Implemented == true ? "OG_044" : "CORE_OG_044";
            var fandral = Place(p1, fandralId);
            Check(fandral != null && p1.ChooseBoth && Cards.FromId(fandralId).Implemented,
                "fixture: Fandral Staghelm is on the board and Choose Both is active (" + fandralId + ")");
            var ulul = AddHand(p1, Uluu);
            UluuRules.SetChoices(p1, ulul, Cards.FromId("AT_037a"), Cards.FromId("AT_037b"));
            var options = p1.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == ulul.Id).ToArray();
            Check(options.Length > 0 && options.All(t => t.ChooseOne <= 0),
                "with Fandral, Uluu's combined play has no separate Choose One branches");
            var combined = options.FirstOrDefault(t => t.ActionTarget?.Id == enemy.Id);
            Check(combined != null, "with Fandral, the combined play offers the enemy Yeti target (from the targeted option)");
            SetMana(p1, 10);
            Check(g.Process(combined), "Fandral combined Uluu play accepted");
            var saplings = p1.BoardZone.Where(m => m.Card.Id == "AT_037t").ToArray();
            Check(enemy.Damage == 2 && saplings.Length == 2 && p1.UsedMana == 4,
                "Fandral activated both of Uluu's Choose One effects: 2 damage to the Yeti and two 1/1 Saplings (dmg="
                + enemy.Damage + " saplings=" + saplings.Length + ")");
        }

        // (f) Clone/snapshot: Uluu's dynamic options and Choose One state survive CloneExact and Save/LoadSnapshot.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var ulul = AddHand(p1, Uluu);
            UluuRules.SetChoices(p1, ulul, Cards.FromId("AT_037a"), Cards.FromId("AT_037b"));
            Check(ulul.ChooseOne && ulul.ChooseOnePlayables.Length == 2, "fixture: Uluu has two known options before cloning");
            var snapshot = g.SaveSnapshot();
            foreach (var next in new[] { g.CloneExact(history: true), Game.LoadSnapshot(snapshot), g })
            {
                Controller owner = next.Player1;
                var nextUluu = (Minion)next.IdEntityDic[ulul.Id];
                Check(nextUluu.Zone == owner.HandZone && nextUluu.ChooseOne && nextUluu.ChooseOnePlayables != null
                    && nextUluu.ChooseOnePlayables.Length == 2
                    && nextUluu.ChooseOnePlayables[0].Card.Id == "AT_037a" && nextUluu.ChooseOnePlayables[1].Card.Id == "AT_037b",
                    "clone/snapshot keeps Uluu's two rolled options and its Choose One state");
                PlayBranch(next, owner, nextUluu, 2);
                Check(nextUluu.Zone == owner.BoardZone && owner.BoardZone.Count(m => m.Card.Id == "AT_037t") == 2,
                    "clone/snapshot Uluu can play its branch and summon the two Saplings");
            }
        }
    }

    // ------------------------------------------------------------------ GDB_131 Velen, Leader of the Exiled

    private static void VelenReplay()
    {
        // (a) Velen alone (and two Velens): "all other Draenei" excludes Velen itself. Killing Velen must not recurse or
        // replay another Velen's Deathrattle.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var velen1 = PlayAny(g, p1, Velen);
            var m1 = (Minion)velen1;
            Check(m1.Zone == p1.BoardZone && m1.AttackDamage == 7 && m1.Health == 7 && m1[GameTag.TAUNT] == 1
                && p1.UsedMana == 7, "Velen enters as a 7/7 Taunt for 7 mana");
            Kill(g, m1);
            Check(m1.Zone == p1.GraveyardZone && p1.BoardZone.Count == 0 && Locations(p1).Length == 0
                && p1.HandZone.Count == 0 && p1.GraveyardZone.OfType<Minion>().Count(m => m.Card.Id == Velen) == 1,
                "with no other Draenei played, Velen's Deathrattle does nothing and does not replay itself");
            // Two Velens: the second Velen's Deathrattle still excludes Velen cards (no recursion, first Velen untouched).
            var va = PlayAny(g, p1, Velen);
            var vb = PlayAny(g, p1, Velen);
            Check(va.Zone == p1.BoardZone && vb.Zone == p1.BoardZone, "fixture: two Velens on the board");
            Kill(g, (Minion)vb);
            Check(vb.Zone == p1.GraveyardZone && va.Zone == p1.BoardZone && ((Minion)va).Health == 7
                && Locations(p1).Length == 0, "killing one Velen does not replay the other Velen's Deathrattle");
            Kill(g, (Minion)va);
            Check(va.Zone == p1.GraveyardZone && p1.BoardZone.Count == 0 && Locations(p1).Length == 0,
                "killing the last Velen with only Velens played still does nothing");
        }

        // (b) Crimson Commander (GDB_722, Neutral 3-mana 4/3 Draenei): Battlecry and Deathrattle: Give all Draenei in
        // your hand +2/+1. Velen replays both, so an in-hand Draenei receives +4/+2 from the replay on top of the
        // Commander's own Battlecry.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var inHand = (Minion)AddHand(p1, "GDB_720"); // Starry Wanderer 2/1 Draenei
            var commander = PlayAny(g, p1, "GDB_722");
            Check(commander.Zone == p1.BoardZone && p1.UsedMana == 3, "Crimson Commander entered the board for 3 mana");
            Check(inHand.AttackDamage == 4 && inHand.Health == 2 && LegionStacks(inHand) == 0,
                "the Commander's own Battlecry gave the in-hand Draenei +2/+1 (2/1 -> 4/2)");
            var velen = PlayAny(g, p1, Velen);
            Check(velen.Zone == p1.BoardZone && ((Minion)velen).AttackDamage == 7, "fixture: Velen on the board");
            Kill(g, (Minion)velen);
            Check(velen.Zone == p1.GraveyardZone && p1.BoardZone.Count == 1 && p1.BoardZone[0].Id == commander.Id,
                "Velen's Deathrattle resolves without removing the living Crimson Commander");
            Check(inHand.AttackDamage == 8 && inHand.Health == 4,
                "Velen replayed the Commander's Battlecry and Deathrattle: the in-hand Draenei got another +4/+2 (4/2 -> 8/4; got "
                + inHand.AttackDamage + "/" + inHand.Health + ")");
            Check(commander is Minion cm && cm.AttackDamage == 4 && cm.Health == 3,
                "the Commander itself was not buffed by its own hand-only effect");
        }

        // (c) Draenei played after Velen still count ("played this game"): Velen first, then the Commander, then Velen dies.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var inHand = (Minion)AddHand(p1, "GDB_720");
            var velen = PlayAny(g, p1, Velen);
            var commander = PlayAny(g, p1, "GDB_722");
            Check(velen.Zone == p1.BoardZone && commander.Zone == p1.BoardZone && p1.PlayHistory.Count == 2,
                "fixture: Velen was played before the Crimson Commander");
            Check(inHand.AttackDamage == 4 && inHand.Health == 2, "fixture: Commander Battlecry buffed the in-hand Draenei");
            Kill(g, (Minion)velen);
            Check(inHand.AttackDamage == 8 && inHand.Health == 4,
                "a Draenei played after Velen is still replayed by Velen's Deathrattle (4/2 -> 8/4; got "
                + inHand.AttackDamage + "/" + inHand.Health + ")");
        }

        // (d) Non-Draenei played this game are ignored: Harvest Golem's Deathrattle must not summon its Damaged Golem.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var golem = PlayAny(g, p1, "EX1_556"); // Harvest Golem 2/3 non-Draenei Mech, Deathrattle: summon a 2/1
            var velen = PlayAny(g, p1, Velen);
            Check(golem.Zone == p1.BoardZone && p1.PlayHistory.Count == 2, "fixture: Harvest Golem and Velen were played");
            Kill(g, (Minion)velen);
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Id == golem.Id && Locations(p1).Length == 0
                && p1.GraveyardZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556") == 0,
                "a non-Draenei Deathrattle (Harvest Golem) is not replayed by Velen");
        }

        // (e) Multiple other Draenei in play order: Nobundo (Deathrattle: open The Galaxy's Lens) and Crimson Commander
        // (Battlecry+Deathrattle: +2/+1 to hand Draenei). Killing Velen opens the Lens without Nobundo dying, and the
        // in-hand Draenei receives the Commander's Battlecry+Deathrattle replay.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var inHand = (Minion)AddHand(p1, "GDB_720");
            var nobundo = PlayAny(g, p1, Nobundo);
            var commander = PlayAny(g, p1, "GDB_722");
            var velen = PlayAny(g, p1, Velen);
            Check(nobundo.Zone == p1.BoardZone && commander.Zone == p1.BoardZone && Locations(p1).Length == 0,
                "fixture: Nobundo and the Commander live on the board with no Lens yet");
            Check(inHand.AttackDamage == 4 && inHand.Health == 2, "fixture: Commander Battlecry applied once");
            Kill(g, (Minion)velen);
            var lens = Locations(p1).SingleOrDefault();
            Check(lens != null && lens.Card.Id == Lens && lens.Durability == 2 && lens[GameTag.SPELLBURST] == 1,
                "Velen's Deathrattle replayed Nobundo's Deathrattle, opening a live 2-Durability Galaxy's Lens");
            Check(nobundo.Zone == p1.BoardZone && ((Minion)nobundo).Health == 4,
                "the original Nobundo stays on the board alive; only its Deathrattle was replayed");
            Check(inHand.AttackDamage == 8 && inHand.Health == 4,
                "Velen also replayed the Commander's Battlecry and Deathrattle (in-hand Draenei 4/2 -> 8/4; got "
                + inHand.AttackDamage + "/" + inHand.Health + ")");
        }

        // (f) Targeted Battlecry: Windspeaker (EX1_587, Shaman Draenei): Battlecry: Give a friendly minion Windfury.
        // Velen is the Battlecry's source and the card's own targeting rules pick a random valid friendly minion
        // (Velen itself excluded). With one other friendly minion alive, that minion deterministically gains Windfury.
        {
            Check(Cards.FromId("EX1_587") != null && Cards.FromId("EX1_587").Implemented,
                "fixture: EX1_587 Windspeaker is implemented");
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var croc0 = Place(p1, Croc);
            var speaker = PlayAny(g, p1, "EX1_587", croc0);
            Check(speaker.Zone == p1.BoardZone && croc0.HasWindfury,
                "fixture: playing Windspeaker on the friendly Croc gave it Windfury");
            Kill(g, croc0);
            Kill(g, (Minion)speaker);
            var croc1 = Place(p1, Croc);
            var velen = PlayAny(g, p1, Velen);
            Check(croc1.HasWindfury == false && p1.BoardZone.Count == 2
                && p1.BoardZone.Any(m => m.Id == croc1.Id && m.Card.Id == Croc)
                && p1.BoardZone.Any(m => m.Id == velen.Id),
                "fixture: the second friendly Croc is the only other friendly minion beside Velen and has no Windfury yet");
            Kill(g, (Minion)velen);
            Check(croc1.HasWindfury, "Velen replayed Windspeaker's targeted Battlecry onto the only other friendly minion");
        }

        // (g) Clone/snapshot: play history and the replay outcome survive CloneExact and SaveSnapshot/LoadSnapshot.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var inHand = (Minion)AddHand(p1, "GDB_720");
            var commander = PlayAny(g, p1, "GDB_722");
            var velen = PlayAny(g, p1, Velen);
            Check(inHand.AttackDamage == 4 && inHand.Health == 2 && p1.PlayHistory.Count == 2,
                "fixture: Commander + Velen in history, in-hand Draenei at 4/2");
            var snapshot = g.SaveSnapshot();
            foreach (var next in new[] { g.CloneExact(history: true), Game.LoadSnapshot(snapshot), g })
            {
                Controller owner = next.Player1;
                var nextHand = (Minion)next.IdEntityDic[inHand.Id];
                var nextVelen = (Minion)next.IdEntityDic[velen.Id];
                Check(nextHand.AttackDamage == 4 && nextHand.Health == 2, "clone/snapshot keeps the buffed in-hand Draenei");
                Kill(next, nextVelen);
                Check(nextVelen.Zone == owner.GraveyardZone && nextHand.AttackDamage == 8 && nextHand.Health == 4,
                    "clone/snapshot Velen replays the Commander's Battlecry and Deathrattle (4/2 -> 8/4; got "
                    + nextHand.AttackDamage + "/" + nextHand.Health + ")");
            }
        }
    }

    // ------------------------------------------------------------------ GDB_145 Kil'jaeden

    private static void KiljaedenPortal()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        Check(!KiljaedenRules.PortalActive(p1) && p1.DeckZone.Count == 30 && p1.DeckZone.All(c => c.Card.Id == Yeti),
            "fixture: normal 30-Yeti deck before Kil'jaeden");
        int setasideYetiBefore = p1.SetasideZone.Count(c => c.Card.Id == Yeti);
        var kj = PlayAny(g, p1, Kiljaeden);
        Check(kj.Zone == p1.BoardZone && p1.UsedMana == 7, "Kil'jaeden entered the board for 7 mana");
        Check(KiljaedenRules.PortalActive(p1) && !KiljaedenRules.PortalActive(p2) && KiljaedenRules.PortalStacks(p1) == 0,
            "the portal is active for the controller with zero +2/+2 stacks");
        CheckPortalDeck(p1, 0, "after Battlecry");
        Check(p1.SetasideZone.Count(c => c.Card.Id == Yeti) == setasideYetiBefore + 30
            && !p1.DeckZone.Any(c => c.Card.Id == Yeti) && p1.GraveyardZone.OfType<Minion>().All(m => m.Card.Id != Yeti),
            "the original 30-card deck was removed to set-aside, not destroyed");
        Check(p1.AppliedEnchantments?.Count(e => e.Card.Id == PortalActor) == 1,
            "GDB_145e Kil'jaeden's Portal is attached to the controller");

        // A normal draw from the portal: a random Demon enters the hand, the portal is refilled to 30 Demons.
        int hand = p1.HandZone.Count;
        var drawn = Generic.Draw(p1);
        Check(drawn != null && drawn.Zone == p1.HandZone && p1.HandZone.Count == hand + 1,
            "a portal draw puts a Demon into the hand");
        Check(drawn.Card.Type == CardType.MINION && drawn.Card.IsRace(Race.DEMON) && drawn.Card.Id != Kiljaeden,
            "the drawn card is a random Demon (not Kil'jaeden)");
        var drawnMinion = (Minion)drawn;
        Check(drawnMinion.AttackDamage == drawn.Card.ATK && drawnMinion.Health == drawn.Card.Health
            && LegionStacks(drawn) == 0, "a first-turn portal Demon has its printed stats and no buff");
        CheckPortalDeck(p1, 0, "after a portal draw");

        // End of the controller's first turn: one stack. Every Demon still in the portal gains +2/+2; the already-drawn
        // Demon keeps its printed stats. The turn-start draw on the next turn also comes from the portal with +2/+2.
        int p2DeckStart = p2.DeckZone.Count;
        End(g);
        Check(g.CurrentPlayer == p2 && KiljaedenRules.PortalStacks(p1) == 1 && p2.DeckZone.Count == p2DeckStart - 1,
            "end of the controller's turn added one +2/+2 stack; the opponent drew from their normal deck");
        CheckPortalDeck(p1, 1, "after first turn end");
        Check(drawnMinion.AttackDamage == drawn.Card.ATK && drawnMinion.Health == drawn.Card.Health && LegionStacks(drawn) == 0,
            "a Demon already drawn before the turn end does not receive the new +2/+2");
        var handIds = new HashSet<int>(p1.HandZone.Select(c => c.Id));
        End(g);
        Check(g.CurrentPlayer == p1 && p2.DeckZone.Count == p2DeckStart - 1,
            "fixture: back to the controller's turn; the opponent's deck stays at its normal size");
        var turnDrawn = p1.HandZone.Where(c => !handIds.Contains(c.Id)).ToArray();
        Check(turnDrawn.Length == 1 && turnDrawn[0].Card.IsRace(Race.DEMON) && turnDrawn[0].Card.Id != Kiljaeden,
            "the normal turn-start draw comes from the portal as a Demon");
        var turnMinion = (Minion)turnDrawn[0];
        Check(turnMinion.AttackDamage == turnDrawn[0].Card.ATK + 2 && turnMinion.Health == turnDrawn[0].Card.Health + 2
            && LegionStacks(turnDrawn[0]) == 1, "the turn-start drawn Demon carries one Legion's Power (+2/+2) stack");
        CheckPortalDeck(p1, 1, "after the turn-start portal draw");

        // A multi-draw spell (Arcane Intellect): both draws are portal Demons with +2/+2; the portal stays at 30.
        var arcane = AddHand(p1, ArcaneIntellect);
        int handBeforeIntellect = p1.HandZone.Count;
        var intellectIds = new HashSet<int>(p1.HandZone.Select(c => c.Id));
        PlayHand(g, p1, arcane);
        var intellectDrawn = p1.HandZone.Where(c => !intellectIds.Contains(c.Id)).ToArray();
        Check(intellectDrawn.Length == 2 && p1.HandZone.Count == handBeforeIntellect - 1 + 2
            && intellectDrawn.All(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.DEMON) && c.Card.Id != Kiljaeden),
            "Arcane Intellect drew two Demons from the portal");
        Check(intellectDrawn.All(c => c is Minion m && m.AttackDamage == c.Card.ATK + 2 && m.Health == c.Card.Health + 2
            && LegionStacks(c) == 1), "both Demons drawn by Arcane Intellect carry one +2/+2 stack");
        CheckPortalDeck(p1, 1, "after Arcane Intellect");

        // Second turn end: another +2/+2 stack for the portal and all future Demons (now +4/+4).
        End(g);
        Check(g.CurrentPlayer == p2 && KiljaedenRules.PortalStacks(p1) == 2, "the second turn end added a second +2/+2 stack");
        CheckPortalDeck(p1, 2, "after second turn end");
        Check(drawnMinion.AttackDamage == drawn.Card.ATK && turnMinion.AttackDamage == turnDrawn[0].Card.ATK + 2,
            "already drawn Demons keep the buffs they had when drawn (0 and +2/+2)");
        handIds = new HashSet<int>(p1.HandZone.Select(c => c.Id));
        End(g);
        var laterDrawn = p1.HandZone.Where(c => !handIds.Contains(c.Id)).ToArray();
        Check(laterDrawn.Length == 1 && laterDrawn[0] is Minion lm && lm.AttackDamage == laterDrawn[0].Card.ATK + 4
            && lm.Health == laterDrawn[0].Card.Health + 4 && LegionStacks(laterDrawn[0]) == 2,
            "a Demon drawn on the third turn carries two +2/+2 stacks (+4/+4)");
        CheckPortalDeck(p1, 2, "after third-turn draw");

        // Playing another Kil'jaeden while the portal is active does not replace the deck or the stacks: the same
        // Demon entities stay, keep their buffs, and no second GDB_145e is attached.
        int[] deckIds = p1.DeckZone.Select(c => c.Id).ToArray();
        var kj2 = PlayAny(g, p1, Kiljaeden);
        Check(kj2.Zone == p1.BoardZone && KiljaedenRules.PortalStacks(p1) == 2,
            "a second Kil'jaeden leaves the portal stacks at 2");
        Check(p1.DeckZone.Select(c => c.Id).SequenceEqual(deckIds) && p1.AppliedEnchantments.Count(e => e.Card.Id == PortalActor) == 1,
            "a second Kil'jaeden does not replace the existing portal Demons or attach a second GDB_145e");
        CheckPortalDeck(p1, 2, "after a second Kil'jaeden");

        // Clone/snapshot: portal state, attached enchantments, buffed deck Demons and future draws all survive.
        var snapshot = g.SaveSnapshot();
        foreach (var next in new[] { g.CloneExact(history: true), Game.LoadSnapshot(snapshot), g })
        {
            Controller owner = next.Player1;
            CheckPortalDeck(owner, 2, "clone/snapshot");
            Check(owner.AppliedEnchantments?.Count(e => e.Card.Id == PortalActor) == 1, "clone/snapshot keeps GDB_145e on the controller");
            int idsBefore = owner.HandZone.Count;
            var nextDrawn = Generic.Draw(owner);
            Check(nextDrawn != null && nextDrawn.Zone == owner.HandZone && owner.HandZone.Count == idsBefore + 1
                && nextDrawn is Minion nm && nm.AttackDamage == nextDrawn.Card.ATK + 4 && nm.Health == nextDrawn.Card.Health + 4
                && LegionStacks(nextDrawn) == 2, "clone/snapshot portal draw yields a +4/+4 Demon");
            CheckPortalDeck(owner, 2, "after clone/snapshot draw");
            End(next);
            Check(next.CurrentPlayer == next.Player2 && KiljaedenRules.PortalStacks(owner) == 3,
                "clone/snapshot end-of-turn trigger adds another stack");
            CheckPortalDeck(owner, 3, "after clone/snapshot turn end");
        }
    }

    // ------------------------------------------------------------------ GDB_447 / GDB_136t

    private static int[] AttackPairs(Game game) =>
        game.HistoryFacts.Query.AttacksStarted().Select(f => f.AttackerId).ToArray();

    private static (int Attacker, int Target)[] AttackEvents(Game game) =>
        game.HistoryFacts.Query.AttacksStarted().Select(f => (f.AttackerId, f.TargetId)).ToArray();

    private static void Pick(Game g, Controller c, IEntity entity)
    {
        Check(c.Choice != null && c.Choice.Choices.Contains(entity.Id),
            "target choice offers " + entity.Card?.Id + " (offers: "
            + string.Join(",", c.Choice?.Choices.Select(id => g.IdEntityDic[id].Card?.Id) ?? Enumerable.Empty<string>()) + ")");
        PlayerDecisionProof.Answer(g, entity.Id);
    }

    // ------------------------------------------------------------------ registration (official data)

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf, int Cost, int Atk, int Health, CardClass Class, Rarity Rarity,
            string Name, Race Race, GameTag Keyword)[]
        {
            ("GDB_131", 111306, 7, 7, 7, CardClass.NEUTRAL, Rarity.LEGENDARY, "Velen, Leader of the Exiled", Race.DRAENEI, GameTag.DEATHRATTLE),
            ("GDB_145", 112361, 7, 7, 7, CardClass.NEUTRAL, Rarity.LEGENDARY, "Kil'jaeden", Race.DEMON, GameTag.BATTLECRY),
            ("GDB_447", 110876, 5, 6, 4, CardClass.SHAMAN, Rarity.LEGENDARY, "Farseer Nobundo", Race.DRAENEI, GameTag.DEATHRATTLE),
            ("SC_013", 113249, 8, 3, 4, CardClass.NEUTRAL, Rarity.LEGENDARY, "Grunty", Race.MURLOC, GameTag.BATTLECRY),
        };
        foreach (var row in collectibles)
        {
            Card card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf),
                row.Id + " implemented and registered at dbf " + row.Dbf);
            Check(card.AssetId == row.Dbf, row.Id + " DBF " + row.Dbf);
            Check(card.Name == row.Name, row.Id + " official English name " + row.Name + " (got " + card.Name + ")");
            Check(card.Type == CardType.MINION && card.Cost == row.Cost && card.ATK == row.Atk && card.Health == row.Health
                && card.Class == row.Class && card.Rarity == row.Rarity && card.Collectible && (int)card.Set == Space,
                row.Id + " printed row");
            Check(card.IsRace(row.Race), row.Id + " printed race " + row.Race);
            Check(card[row.Keyword] == 1 && card[GameTag.ELITE] == 1, row.Id + " printed keyword and Elite");
            Check(card.ExcludeFromLegacyRandomPools, row.Id + " kept out of the frozen legacy random pools");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(row.Id) && Cards.IsFormatLegal(card, FormatType.FT_WILD)
                && NotStandard(card), row.Id + " is Wild constructed-legal, admitted and not Standard-legal");
        }

        Card uluu = Cards.FromId(Uluu);
        Check(uluu != null && uluu.Implemented && EffectModules.ByDbfId.ContainsKey(110940) && uluu.AssetId == 110940
            && uluu.Name == "Uluu, the Everdrifter" && uluu.Cost == 4 && uluu.ATK == 5 && uluu.Health == 4
            && uluu.Class == CardClass.DRUID && uluu.Rarity == Rarity.LEGENDARY && uluu.IsRace(Race.BEAST)
            && uluu[GameTag.ELITE] == 1 && uluu[GameTag.CHOOSE_ONE] == 0 && uluu.Power?.Trigger != null
            && uluu.Text == "[x]Each turn this is in your\nhand, gain two random\n<b>Choose One</b> choices.@<b>Choose One -</b> {0}; or {1}.",
            "GDB_854 Uluu, the Everdrifter official row");
        Check(uluu.ExcludeFromLegacyRandomPools && WildCatalog.IsPrinting(uluu) && WildCatalog.IsConstructed(Uluu)
            && Cards.IsFormatLegal(uluu, FormatType.FT_WILD) && NotStandard(uluu),
            "GDB_854 is Wild constructed-legal, admitted, kept out of legacy pools and not Standard-legal");
        Check(Cards.FromId("GDB_131")[GameTag.TAUNT] == 1 && Cards.FromId("GDB_131")[GameTag.BATTLECRY] == 0
            && Cards.FromId("GDB_131").Text == "[x]<b>Taunt</b>. <b>Deathrattle:</b> Trigger the\n<b>Battlecries</b> and <b>Deathrattles</b>\nof all other Draenei you\nplayed this game.",
            "GDB_131 Taunt + Deathrattle official text");

        // GDB_136t 星系投影 (The Galaxy's Lens): official 5-Cost 2-Durability Shaman Elite Location token, Spellburst.
        Card lens = Cards.FromId(Lens);
        Check(lens != null && lens.Implemented && EffectModules.ByDbfId.ContainsKey(111894), "GDB_136t implemented at dbf 111894");
        Check(lens.AssetId == 111894 && lens.Name == "The Galaxy's Lens" && lens.Type == CardType.LOCATION
            && lens.Cost == 5 && lens.Class == CardClass.SHAMAN && lens.Health == 2 && lens.Rarity == Rarity.INVALID
            && !lens.Collectible && (int)lens.Set == Space && lens[GameTag.ELITE] == 1 && lens[GameTag.SPELLBURST] == 1,
            "GDB_136t printed non-collectible 5-Cost 2-Durability Spellburst Shaman Location token");
        Check(lens.ExcludeFromLegacyRandomPools && NotStandard(lens) && !WildCatalog.IsConstructed(Lens),
            "GDB_136t is an out-of-Standard non-constructed token");
        Check(lens.Power?.LocationActivation != null && lens.Power.Trigger != null,
            "GDB_136t carries both the Spellburst trigger and the location activation");

        // GDB_145e 基尔加丹的传送门 (Kil'jaeden's Portal) and GDB_145e2 军团之力 (Legion's Power): printed non-collectible
        // Neutral enchantments from the overlay. GDB_145e is a player-bound controller actor with a TURN_END trigger;
        // GDB_145e2 is the +2/+2 stat actor.
        Card portalActor = Cards.FromId(PortalActor);
        Check(portalActor != null && portalActor.Implemented && EffectModules.ByDbfId.ContainsKey(112362)
            && portalActor.AssetId == 112362 && portalActor.Name == "Kil'jaeden's Portal" && portalActor.Type == CardType.ENCHANTMENT
            && portalActor.Class == CardClass.NEUTRAL && !portalActor.Collectible && (int)portalActor.Set == Space
            && portalActor.Text == "Your deck is replaced with an endless portal of Demons. Each turn they gain and additional +2/+2."
            && portalActor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && portalActor.Power?.Trigger != null,
            "GDB_145e printed non-collectible portal controller actor with a TURN_END trigger");
        Card legion = Cards.FromId(LegionPower);
        Check(legion != null && legion.Implemented && EffectModules.ByDbfId.ContainsKey(112363)
            && legion.AssetId == 112363 && legion.Name == "Legion's Power" && legion.Type == CardType.ENCHANTMENT
            && legion.Class == CardClass.NEUTRAL && !legion.Collectible && (int)legion.Set == Space
            && legion.Text == "Increased stats." && legion.Power?.Enchant != null && legion.Power.Trigger == null,
            "GDB_145e2 printed non-collectible +2/+2 Legion's Power actor");
        Check(NotStandard(portalActor) && NotStandard(legion) && !WildCatalog.IsConstructed(PortalActor)
            && !WildCatalog.IsConstructed(LegionPower), "GDB_145e/GDB_145e2 are out-of-Standard non-constructed tokens");
        Check(Cards.FromId(Kiljaeden).Text == "[x]<b>Battlecry:</b> Replace your deck\nwith an endless portal of\nDemons. Each turn, they gain\nan additional +2/+2.",
            "GDB_145 official Battlecry text");
        Check(Cards.FromId(Nobundo).Text == "<b>Deathrattle:</b> Open the\nGalaxy's Lens. It absorbs the power of the next spell you cast.",
            "GDB_447 official Deathrattle text");
        Check(Cards.FromId(Grunty).Text == "[x]<b>Battlecry:</b> Summon four\nrandom Murlocs, then shoot\nthem at enemy minions.\n_<i>(You pick the targets!)</i>",
            "SC_013 official Battlecry text");
        Check(Cards.FromId(Grunty)[GameTag.TAG_SCRIPT_DATA_NUM_2] == 4, "SC_013 printed four shots");
        Check(Cards.FromId(Grunty)[(GameTag)1824] == 1, "SC_013 is a Heroes of StarCraft mini-set card");
    }

    // ------------------------------------------------------------------ GDB_447 / GDB_136t

    private static void NobundoOpensLens()
    {
        // Nobundo dies: the printed GDB_136t location enters play with 2 Durability, ready this turn, without a player
        // play of the location. Activating it before absorbing any spell does nothing but spends a Durability.
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var enemy = Place(p2, Yeti);
        var lens = OpenLens(g, p1);
        Check(lens.Controller == p1 && lens.Zone == p1.BoardZone && lens.Durability == 2 && lens.Card.Id == Lens,
            "Nobundo's Deathrattle opened GDB_136t at full 2 Durability on the controller's board");
        Check(p1.GraveyardZone.OfType<Minion>().Any(m => m.Card.Id == Nobundo), "Nobundo is in the graveyard");
        Check(lens[GameTag.SPELLBURST] == 1 && lens.Power.Trigger != null, "the freshly opened Lens carries a live Spellburst");
        Check(!HasStoredSpell(lens, Fireball) && StoredSpellId(lens) == 0, "an empty Lens has no absorbed spell");
        Check(Activations(p1).Length == 1 && Activations(p1)[0].ActionTarget == null,
            "an empty Lens offers exactly one untargeted activation option");
        Check(!p2.Options().OfType<ActivateLocationTask>().Any(), "the opponent cannot activate this Lens");

        // Before any spell is cast the location does nothing: damage, hand, deck and mana are unchanged.
        int hand = p1.HandZone.Count, deck = p1.DeckZone.Count, used = p1.UsedMana;
        Check(Activate(g, p1), "empty Lens activation accepted");
        Check(enemy.Damage == 0 && p2.Hero.Damage == 0 && p1.HandZone.Count == hand && p1.DeckZone.Count == deck
            && p1.UsedMana == used, "an empty Lens activation resolves to nothing");
        Check(lens.Durability == 1 && lens.Zone == p1.BoardZone && lens.IsExhausted,
            "the empty activation still spends one Durability and exhausts the location for this turn");
        Check(Activations(p1).Length == 0, "the used Lens is on cooldown until the controller's next turn");
        Check(!HasStoredSpell(lens, Fireball) && StoredSpellId(lens) == 0, "a no-op activation absorbs nothing");

        // Owner's next turn: the non-final use is still on cooldown (repo location rule #193). The controller's turn
        // after next reopens it; still empty, another activation spends the final Durability and retires the location.
        EndRound(g);
        Check(g.CurrentPlayer == p1, "fixture: back to the controller's turn");
        Check(lens.Durability == 1 && lens.IsExhausted && lens[GameTag.LOCATION_ACTION_COOLDOWN] == 0
            && lens[GameTag.EXHAUSTED] == 1 && Activations(p1).Length == 0,
            "the used Lens is still ajar on the controller's next turn (cooldown cleared, EXHAUSTED remains)");
        EndRound(g);
        Check(!lens.IsExhausted && lens[GameTag.EXHAUSTED] == 0 && lens[GameTag.LOCATION_ACTION_COOLDOWN] == 0
            && Activations(p1).Length == 1, "the Lens reopens on the controller's turn after next");
        Check(Activate(g, p1), "final empty activation accepted");
        Check(Locations(p1).Length == 0 && lens.Zone == p1.GraveyardZone,
            "the final empty activation expires the Lens at 0 Durability");
    }

    private static void LensAbsorbUntargeted()
    {
        // Casting a spell before Nobundo dies must not be absorbed by a Lens that does not exist yet.
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        PlayAny(g, p1, ArcaneIntellect);
        Check(p1.HandZone.Count == 2 && p1.DeckZone.Count == 28, "fixture: Arcane Intellect drew 2 cards");
        var lens = OpenLens(g, p1);
        Check(StoredSpellId(lens) == 0 && lens[GameTag.SPELLBURST] == 1,
            "a spell cast before the Lens opened was not absorbed; the new Lens Spellburst is live");

        // Cast Arcane Intellect: it resolves normally (draws 2) and the Lens absorbs its power.
        var intellect = AddHand(p1, ArcaneIntellect);
        int handBefore = p1.HandZone.Count;
        PlayHand(g, p1, intellect);
        Check(p1.DeckZone.Count == 26 && p1.HandZone.Count == handBefore - 1 + 2,
            "the cast Arcane Intellect resolved normally and drew 2");
        Check(lens[GameTag.SPELLBURST] == 0 && StoredSpellId(lens) == Cards.FromId(ArcaneIntellect).AssetId
            && lens[GameTag.TAG_SCRIPT_DATA_NUM_1] == PayloadRules.Entries(lens, 1).Single().Id,
            "Spellburst spent once and stored the Arcane Intellect definition on the Lens");
        Check(p1.UsedMana == 3 && lens.Durability == 2, "the cast cost its 3 mana; the Lens is still at 2 Durability");

        // Activating the Lens casts a fresh Arcane Intellect for 0 mana: draw 2 more.
        int used = p1.UsedMana;
        handBefore = p1.HandZone.Count;
        Check(Activate(g, p1), "absorbed Arcane Intellect activation accepted");
        Check(p1.DeckZone.Count == 24 && p1.HandZone.Count == handBefore + 2 && p1.UsedMana == used,
            "the Lens cast Arcane Intellect for 0 mana: 2 more cards drawn");
        Check(lens.Durability == 1 && lens.Zone == p1.BoardZone,
            "the first cast activation spends one Durability and keeps the Lens");
        Check(HasStoredSpell(lens, ArcaneIntellect), "the absorbed spell stays on the Lens for its second use");

        // Owner's next turn the location is still ajar; the turn after next it reopens and the second activation casts
        // the stored spell again, spending the final Durability.
        EndRound(g);
        Check(g.CurrentPlayer == p1 && lens.IsExhausted && Activations(p1).Length == 0,
            "the cast Lens is still ajar on the controller's next turn");
        EndRound(g);
        Check(g.CurrentPlayer == p1 && !lens.IsExhausted && Activations(p1).Length == 1,
            "the cast Lens reopens on the controller's turn after next");
        handBefore = p1.HandZone.Count;
        int deckBeforeSecond = p1.DeckZone.Count;
        Check(Activate(g, p1), "second absorbed Arcane Intellect activation accepted");
        Check(p1.DeckZone.Count == deckBeforeSecond - 2 && p1.HandZone.Count == handBefore + 2,
            "the second Lens activation casts the stored Arcane Intellect again");
        Check(Locations(p1).Length == 0 && lens.Zone == p1.GraveyardZone,
            "the final charge retires the Lens at 0 Durability");
    }

    private static void LensAbsorbTargeted()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var ally = Place(p1, Yeti);
        var enemyYeti = Place(p2, Yeti);
        var enemyCroc = Place(p2, Croc);
        var enemyWisp = Place(p2, Wisp);
        enemyWisp.HasStealth = true;
        var enemyElusive = Place(p2, Elusive);
        var lens = OpenLens(g, p1);
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Id == ally.Id && lens.Card.Id == Lens,
            "fixture: Nobundo died, Lens opened, friendly Yeti survives");

        // Cast Fireball at the enemy Croc: the original spell kills it (6 damage) and the Lens absorbs Fireball.
        var fireball = AddHand(p1, Fireball);
        PlayHand(g, p1, fireball, enemyCroc);
        Check(enemyCroc.Zone == p2.GraveyardZone, "the cast Fireball killed the enemy Croc");
        Check(HasStoredSpell(lens, Fireball) && lens[GameTag.SPELLBURST] == 0,
            "the Lens absorbed Fireball and spent its Spellburst");
        Check(p1.UsedMana == 4, "the original Fireball cost 4 mana");

        // The Lens now offers one activation per Fireball-legal target: both heroes and every targetable minion on either
        // board, excluding the Stealthed Wisp and the Elusive minion. No untargeted activation is offered.
        var activations = Activations(p1);
        var targets = activations.Select(t => t.ActionTarget).ToArray();
        Check(activations.All(t => t.ActionTarget != null), "an absorbed targeted spell offers no untargeted activation");
        Check(targets.Contains(p1.Hero) && targets.Contains(p2.Hero), "Fireball's Lens offers both heroes");
        Check(targets.Contains(ally) && targets.Contains(enemyYeti), "Fireball's Lens offers friendly and enemy targetable minions");
        Check(!targets.Contains(enemyWisp), "a Stealthed enemy minion is not offered");
        Check(!targets.Contains(enemyElusive), "an Elusive enemy minion is not offered by the absorbed spell's targeting rules");
        Check(!targets.Contains(enemyCroc), "the dead Croc is not offered");
        Check(targets.Length == 4, "Fireball's Lens offers exactly the two heroes and the two targetable minions (got "
            + string.Join(",", targets.Select(t => t == null ? "<none>" : t.Card.Id)) + ")");

        // First activation: the player picks the enemy Yeti; 6 damage kills it and no extra mana is paid.
        int used = p1.UsedMana;
        Check(Activate(g, p1, enemyYeti), "absorbed Fireball activation on the enemy Yeti accepted");
        Check(enemyYeti.Zone == p2.GraveyardZone, "the Lens Fireball killed the chosen enemy Yeti");
        Check(ally.Damage == 0 && enemyElusive.Damage == 0 && enemyWisp.Damage == 0 && p2.Hero.Damage == 0
            && p1.Hero.Damage == 0, "the unchosen minions and heroes take no damage");
        Check(p1.UsedMana == used, "the Lens cast the absorbed Fireball for 0 mana");
        Check(lens.Durability == 1 && lens.Zone == p1.BoardZone && lens.IsExhausted,
            "the first cast activation spends one Durability and exhausts the Lens for this turn");
        Check(Activations(p1).Length == 0, "the used Lens waits for the controller's next turn");

        // Owner's next turn the Lens is still ajar; the turn after next it casts Fireball again at the chosen enemy
        // hero and retires at 0 Durability.
        EndRound(g);
        Check(g.CurrentPlayer == p1 && lens.IsExhausted && Activations(p1).Length == 0,
            "the cast Lens is still ajar on the controller's next turn");
        EndRound(g);
        Check(g.CurrentPlayer == p1 && !lens.IsExhausted && Activations(p1).Length > 0,
            "the cast Lens reopens on the controller's turn after next");
        var second = Activations(p1).Select(t => t.ActionTarget).ToArray();
        Check(second.Contains(p1.Hero) && second.Contains(p2.Hero) && second.Contains(ally) && second.Length == 3,
            "after the Yeti died the second activation offers both heroes and the friendly Yeti only (got "
            + string.Join(",", second.Select(t => t == null ? "<none>" : t.Card.Id)) + ")");
        Check(!second.Contains(enemyElusive) && !second.Contains(enemyWisp), "Stealth and Elusive stay excluded on the second use");
        Check(Activate(g, p1, p2.Hero), "second absorbed Fireball activation on the enemy hero accepted");
        Check(p2.Hero.Health == 24 && p2.Hero.Damage == 6, "the second Lens Fireball dealt 6 damage to the enemy hero (30 -> " + p2.Hero.Health + ")");
        Check(ally.Damage == 0 && p1.Hero.Damage == 0, "the other characters stay untouched");
        Check(Locations(p1).Length == 0 && lens.Zone == p1.GraveyardZone,
            "the second activation spends the final Durability and retires the Lens");
    }

    private static void LensTargetingRules()
    {
        // Hex (minion-only): the absorbed Hex offers only minion targets, never heroes; an Elusive minion is excluded by
        // Hex's own targeting rules. Casting it from the Lens transforms the chosen friendly Yeti into a 0/1 Taunt Frog.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var ally = Place(p1, Yeti);
            var enemy = Place(p2, Croc);
            var elusive = Place(p2, Elusive);
            var lens = OpenLens(g, p1);
            PlayHand(g, p1, AddHand(p1, Hex), enemy);
            Check(HasStoredSpell(lens, Hex), "the Lens absorbed Hex");
            Check(enemy.Card.Id == "hexfrog", "the cast Hex transformed the enemy Croc into a 0/1 Frog");
            var targets = Activations(p1).Select(t => t.ActionTarget).ToArray();
            Check(targets.All(t => t != null && t is Minion), "Hex's Lens offers minion targets only and no untargeted activation");
            Check(targets.Contains(ally) && targets.Contains(enemy), "Hex's Lens offers the friendly Yeti and the enemy Frog");
            Check(!targets.Contains(elusive), "Hex's Lens excludes the Elusive enemy minion");
            Check(!targets.Contains(p1.Hero) && !targets.Contains(p2.Hero), "Hex's Lens never offers a hero");
            Check(targets.Length == 2, "Hex's Lens offers exactly the two targetable minions (got "
                + string.Join(",", targets.Select(t => t == null ? "<none>" : t.Card.Id)) + ")");
            Check(Activate(g, p1, ally), "Hex's Lens activation on the friendly Yeti accepted");
            Check(ally.Card.Id == "hexfrog" && ally.Zone == p1.BoardZone && ally.Health == 1 && ally[GameTag.TAUNT] == 1,
                "the Lens Hex transformed the chosen friendly Yeti into a 0/1 Taunt Frog");
            Check(enemy.Card.Id == "hexfrog" && lens.Durability == 1, "the untouched enemy Frog remains and the Lens spent one charge");
        }

        // Rockbiter Weapon (friendly character only): the absorbed spell's Lens offers the friendly hero and friendly
        // minions only, never enemy characters. Activating on the friendly hero gives the hero +3 Attack this turn.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var ally = Place(p1, Yeti);
            var enemy = Place(p2, Yeti);
            var lens = OpenLens(g, p1);
            PlayHand(g, p1, AddHand(p1, Rockbiter), ally);
            Check(HasStoredSpell(lens, Rockbiter), "the Lens absorbed Rockbiter Weapon");
            Check(ally.AttackDamage == 7, "the cast Rockbiter gave the friendly Yeti +3 Attack (4 -> " + ally.AttackDamage + ")");
            var targets = Activations(p1).Select(t => t.ActionTarget).ToArray();
            Check(targets.Contains(p1.Hero) && targets.Contains(ally), "Rockbiter's Lens offers the friendly hero and friendly minion");
            Check(!targets.Contains(p2.Hero) && !targets.Contains(enemy), "Rockbiter's Lens excludes enemy characters");
            Check(targets.Length == 2, "Rockbiter's Lens offers exactly the two friendly characters (got "
                + string.Join(",", targets.Select(t => t == null ? "<none>" : t.Card.Id)) + ")");
            int usedBeforeActivation = p1.UsedMana;
            Check(Activate(g, p1, p1.Hero), "Rockbiter's Lens activation on the friendly hero accepted");
            Check(p1.Hero.AttackDamage == 3 && enemy.AttackDamage == 4 && p1.UsedMana == usedBeforeActivation,
                "the Lens Rockbiter gave the friendly hero +3 Attack this turn for 0 additional mana (heroAtk="
                + p1.Hero.AttackDamage + " enemyAtk=" + enemy.AttackDamage + " used=" + p1.UsedMana + " before=" + usedBeforeActivation + ")");
        }
    }

    private static void LensSecondSpellNotAbsorbed()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var enemy = Place(p2, Yeti);
        var lens = OpenLens(g, p1);

        // First spell is absorbed: Arcane Intellect.
        PlayHand(g, p1, AddHand(p1, ArcaneIntellect));
        Check(HasStoredSpell(lens, ArcaneIntellect) && lens[GameTag.SPELLBURST] == 0, "first spell Arcane Intellect absorbed");

        // Second spell (Frostbolt at the enemy Yeti) resolves normally but must not replace the absorbed spell.
        PlayHand(g, p1, AddHand(p1, Frostbolt), enemy);
        Check(enemy.Damage == 3 && enemy.Zone == p2.BoardZone, "the second spell Frostbolt resolved normally (3 damage to the Yeti)");
        Check(HasStoredSpell(lens, ArcaneIntellect) && StoredSpellId(lens) != Cards.FromId(Frostbolt).AssetId,
            "the spent Spellburst did not absorb the second spell; the Lens still holds Arcane Intellect");
        int handBefore = p1.HandZone.Count, deckBefore = p1.DeckZone.Count;
        Check(Activate(g, p1), "Lens activation after a later spell accepted");
        Check(p1.HandZone.Count == handBefore + 2 && p1.DeckZone.Count == deckBefore - 2 && enemy.Damage == 3,
            "the activation casts the originally absorbed Arcane Intellect, not the later Frostbolt");
    }

    private static void LensCloneSnapshot()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var ally = Place(p1, Yeti);
        var enemy = Place(p2, Yeti);
        var lens = OpenLens(g, p1);
        PlayHand(g, p1, AddHand(p1, Fireball), enemy, baseMana: 10);
        // The original Fireball killed the enemy Yeti; place a fresh target so the absorbed cast has a victim.
        var victim = Place(p2, Yeti);
        Check(HasStoredSpell(lens, Fireball), "fixture: Lens holds Fireball");

        var snapshot = g.SaveSnapshot();
        foreach (var next in new[] { g.CloneExact(history: true), Game.LoadSnapshot(snapshot), g })
        {
            var owner = next.Player1;
            var nextLens = Locations(owner).Single(l => l.Id == lens.Id);
            Check(HasStoredSpell(nextLens, Fireball), "absorbed Fireball survives clone/snapshot");
            Check(nextLens[GameTag.SPELLBURST] == 0, "spent Spellburst survives clone/snapshot");
            var nextVictim = (Minion)next.IdEntityDic[victim.Id];
            var options = Activations(owner);
            Check(options.Length == 4 && options.All(t => t.ActionTarget != null)
                && options.Any(t => t.ActionTarget.Id == nextVictim.Id), "Fireball target options match after clone/snapshot");
            Check(next.Process(options.First(t => t.ActionTarget.Id == nextVictim.Id)),
                "absorbed Fireball activation accepted after clone/snapshot");
            Check(nextVictim.Zone == next.Player2.GraveyardZone && nextVictim.Damage == 6,
                "clone/snapshot Lens cast Fireball on the chosen target (6 damage, lethal)");
            Check(nextLens.Durability == 1 && nextLens.Zone == owner.BoardZone, "clone/snapshot Lens charge accounted");
        }
    }

    // ------------------------------------------------------------------ SC_013 Grunty

    private static void GruntyAllFourShots()
    {
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var ally = Place(p1, Yeti);
        var shield1 = Place(p2, Shieldbearer); shield1.BaseHealth = 100;
        var shield2 = Place(p2, Shieldbearer); shield2.BaseHealth = 100;
        var shield3 = Place(p2, Shieldbearer); shield3.BaseHealth = 100;
        Check(shield1.AttackDamage == 0 && shield1.Health == 100, "fixture: Shieldbearers have 0 Attack and 100 Health");

        int attacksBefore = g.HistoryFacts.Query.AttacksStarted().Count();
        var grunty = PlayAny(g, p1, Grunty);
        Check(grunty.Zone == p1.BoardZone && grunty.Card.Id == Grunty && p1.UsedMana == 8,
            "Grunty entered the board for 8 mana");
        var board = p1.BoardZone.ToArray();
        var murlocs = board.Where(m => m.Id != grunty.Id && m.Id != ally.Id).ToArray();
        Check(board.Length == 6 && murlocs.Length == 4 && board.Skip(2).Select(m => m.Id).SequenceEqual(murlocs.Select(m => m.Id)),
            "fixture: Grunty + Yeti + four summoned Murlocs at the right of the board (board " + board.Length + ": "
            + string.Join(",", board.Select(m => m.Id + ":" + m.Card.Id)) + ")");
        Check(murlocs.Length == 4 && murlocs.All(m => m.Card.Type == CardType.MINION && m.Card.IsRace(Race.MURLOC)
            && m.Card.Implemented && m.Card[ColossalTag] == 0 && m.Card.Id != Grunty && m.Card.Id != Nobundo),
            "the four bodies to the right of Grunty are implemented random Murlocs, not Colossal and not Grunty itself");
        int[] murlocAttack = murlocs.Select(m => m.AttackDamage).ToArray();

        // First target prompt: exactly the three living enemy minions. Nothing has attacked yet.
        Check(p1.Choice != null && p1.Choice.Choices.Count == 3
            && p1.Choice.Choices.OrderBy(id => id).SequenceEqual(new[] { shield1.Id, shield2.Id, shield3.Id }.OrderBy(id => id)),
            "the first target choice offers the three enemy minions and no hero");
        Check(AttackEvents(g).Length == attacksBefore, "no attack happens before the first target is chosen");

        // Shot 1: pick the first Shieldbearer. The left-most summoned Murloc attacks it in a forced attack.
        Pick(g, p1, shield1);
        var events = AttackEvents(g).Skip(attacksBefore).ToArray();
        Check(events.Length == 1 && events[0].Attacker == murlocs[0].Id && events[0].Target == shield1.Id,
            "shot 1: the left-most summoned Murloc attacked the picked Shieldbearer");
        Check(shield1.Zone == p2.BoardZone && shield1.Damage >= murlocAttack[0] && shield1.Health == 100 - shield1.Damage,
            "shot 1 dealt the attacker's Attack to the Shieldbearer, which survives at 100 Health minus damage");
        Check(murlocs[0].Zone == p1.BoardZone && murlocs[0].Damage == 0 && murlocs[0].NumAttacksThisTurn == 0,
            "the forced attack did not spend the Murloc's normal attack budget; the 0-Attack Shieldbearer dealt no retaliation");
        Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "the second target choice still offers all three living enemy minions");

        // Shot 2: the same Shieldbearer may be chosen again; the second Murloc attacks it.
        int damageAfterFirst = shield1.Damage;
        Pick(g, p1, shield1);
        events = AttackEvents(g).Skip(attacksBefore).ToArray();
        Check(events.Length == 2 && events[1].Attacker == murlocs[1].Id && events[1].Target == shield1.Id,
            "shot 2: the second summoned Murloc attacked the same picked Shieldbearer");
        Check(shield1.Damage == damageAfterFirst + murlocAttack[1] && shield1.Zone == p2.BoardZone,
            "the same enemy minion can be chosen again and takes the second Murloc's Attack");
        Check(murlocs[1].NumAttacksThisTurn == 0, "the second Murloc's forced attack also leaves its normal budget untouched");

        // Shots 3 and 4: the remaining Murlocs fire at the other picked targets in left-to-right order.
        Pick(g, p1, shield2);
        events = AttackEvents(g).Skip(attacksBefore).ToArray();
        Check(events.Length == 3 && events[2].Attacker == murlocs[2].Id && events[2].Target == shield2.Id,
            "shot 3: the third summoned Murloc attacked the second Shieldbearer");
        Pick(g, p1, shield3);
        events = AttackEvents(g).Skip(attacksBefore).ToArray();
        Check(events.Length == 4 && events[3].Attacker == murlocs[3].Id && events[3].Target == shield3.Id,
            "shot 4: the fourth summoned Murloc attacked the third Shieldbearer");
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect,
            "after the fourth shot the Battlecry settles with no further prompt");
        Check(events.Select(e => e.Attacker).SequenceEqual(murlocs.Select(m => m.Id)),
            "the attacks were performed by the four summoned Murlocs left to right, each exactly once");
        Check(events.Select(e => e.Target).SequenceEqual(new[] { shield1.Id, shield1.Id, shield2.Id, shield3.Id }),
            "the attack targets are the player's picks in order (same target allowed twice)");
        Check(events.All(e => g.HistoryFacts.Query.AttacksStarted().First(f => f.AttackerId == e.Attacker).Origin == HistoryAttackOrigin.Forced),
            "all four Grunty attacks are recorded as forced attacks");
        Check(ally.Damage == 0 && ally.NumAttacksThisTurn == 0 && p2.Hero.Damage == 0 && p1.Hero.Damage == 0,
            "the pre-existing friendly Yeti and both heroes do not attack or take damage");
        Check(p1.BoardZone.Count == 6 && p1.GraveyardZone.OfType<Minion>().All(m => m.Card.Id != Grunty),
            "Grunty and all four summoned Murlocs remain on the board");
    }

    private static void GruntyEdges()
    {
        // (a) No enemy minions: four random Murlocs are still summoned, no target prompt and no attack follows.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var ally = Place(p1, Yeti);
            var grunty = PlayAny(g, p1, Grunty);
            Check(p1.BoardZone.Count == 6 && p1.BoardZone.ToArray().Skip(2).All(m => m.Card.IsRace(Race.MURLOC)),
                "with no enemy minions Grunty still summons four random Murlocs");
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect && g.HistoryFacts.Query.AttacksStarted().Count() == 0,
                "with no enemy minion there is no target prompt and no attack");
            Check(grunty.Zone == p1.BoardZone && ally.Zone == p1.BoardZone, "Grunty and the pre-existing Yeti stay on the board");
        }

        // (b) Only one free board slot: one Murloc is summoned, one target prompt and one attack happen, then the
        // Battlecry ends even though two enemy minions remain.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            for (int i = 0; i < 5; i++) Place(p1, Yeti);
            var shield1 = Place(p2, Shieldbearer); shield1.BaseHealth = 100;
            var shield2 = Place(p2, Shieldbearer); shield2.BaseHealth = 100;
            var grunty = PlayAny(g, p1, Grunty);
            var board = p1.BoardZone.ToArray();
            Check(board.Length == 7 && board[6].Card.IsRace(Race.MURLOC) && board[6].Id != grunty.Id,
                "with one free slot only one random Murloc is summoned (board " + board.Length + ")");
            var onlyMurloc = board[6];
            Check(p1.Choice != null && p1.Choice.Choices.Count == 2
                && p1.Choice.Choices.OrderBy(id => id).SequenceEqual(new[] { shield1.Id, shield2.Id }.OrderBy(id => id)),
                "the single summoned Murloc offers both enemy minions");
            Pick(g, p1, shield2);
            var events = AttackEvents(g);
            Check(events.Length == 1 && events[0].Attacker == onlyMurloc.Id && events[0].Target == shield2.Id,
                "the single summoned Murloc attacked the chosen Shieldbearer");
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect && shield2.Zone == p2.BoardZone,
                "after the one available Murloc attacked, the Battlecry ends with no further prompt");
        }

        // (c) Combat deaths settle between shots: the first Murloc attacks an Explosive Sheep (1/1, Deathrattle: deal 2
        // damage to all minions). The chain kills three of the four summoned Murlocs before their turn; the surviving
        // fourth Murloc is the only one that still attacks, and dead enemy minions leave the offer.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var sheep = Place(p2, "GVG_076"); // Explosive Sheep 1/1, Deathrattle: deal 2 damage to all minions
            var shield1 = Place(p2, Shieldbearer); shield1.BaseHealth = 100;
            var shield2 = Place(p2, Shieldbearer); shield2.BaseHealth = 100;
            var grunty = AddHand(p1, Grunty);
            // The random pool grows as cards are implemented. Pin the four health
            // profiles that exercise the lethal wave, independent of pool order.
            var pool = Cards.RandomPool(g, PoolDestination.Summon, grunty, p1);
            var candidates = pool.WithoutSource(pool.All.Where(c => c.Type == CardType.MINION &&
                c.IsRace(Race.MURLOC) && c.Implemented && !c.HideStat).ToArray(), grunty).ToArray();
            int Body(int health) => Array.FindIndex(candidates, c => c.ATK > 0 && c.Health == health &&
                !c.DivineShield && c[GameTag.REBORN] == 0 && !c.Deathrattle && !c.Poisonous &&
                c.Power?.Trigger == null && c.Power?.Aura == null && c.Dormant == null);
            int small = Body(1), survivor = Body(3);
            Check(small >= 0 && survivor >= 0, "Grunty pool must supply one- and three-Health Murlocs");
            g.Random.ConfigurePuzzle(Enumerable.Repeat(candidates.Length, 4).ToArray(), new[] { small, small, small, survivor });
            PlayHand(g, p1, grunty);
            Check(g.Random.PuzzleRollsUsed == 4, "Grunty draws all four shots from the actual summon pool");
            var murlocs = p1.BoardZone.ToArray().Skip(1).ToArray();
            Check(murlocs.Length == 4 && murlocs.All(m => m.Card.IsRace(Race.MURLOC)), "fixture: four Murlocs around Grunty");
            Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "the first prompt offers the Sheep and both Shieldbearers");
            Pick(g, p1, sheep);
            var events = AttackEvents(g);
            Check(events.Length == 1 && events[0].Attacker == murlocs[0].Id && events[0].Target == sheep.Id,
                "the first summoned Murloc attacked the Explosive Sheep");
            Check(sheep.Zone == p2.GraveyardZone && shield1.Damage == 2 && shield2.Damage == 2,
                "the Explosive Sheep died and its Deathrattle dealt 2 damage to all other surviving minions");
            Check(murlocs[0].Zone == p1.GraveyardZone && murlocs[1].Zone == p1.GraveyardZone
                && murlocs[2].Zone == p1.GraveyardZone,
                "the sheep retaliation and 2-damage Deathrattle killed the first three summoned Murlocs before their turns");
            Check(murlocs[3].Zone == p1.BoardZone && murlocs[3].Health == 1,
                "the fourth summoned Murloc survives the Deathrattle at 1 Health");
            Check(p1.Choice != null && p1.Choice.Choices.Count == 2
                && p1.Choice.Choices.OrderBy(id => id).SequenceEqual(new[] { shield1.Id, shield2.Id }.OrderBy(id => id)),
                "the next prompt offers only the two living Shieldbearers, not the dead Sheep or the dead Murlocs");
            Pick(g, p1, shield1);
            events = AttackEvents(g);
            Check(events.Length == 2 && events[1].Attacker == murlocs[3].Id && events[1].Target == shield1.Id,
                "the surviving fourth Murloc attacked the picked Shieldbearer, skipping the three dead Murlocs");
            Check(shield1.Damage == 2 + murlocs[3].AttackDamage && shield1.Zone == p2.BoardZone,
                "the Shieldbearer took the Sheep's 2 damage plus the surviving Murloc's Attack");
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect,
                "the Battlecry settles after the only surviving Murloc fired");
            Check(events.Select(e => e.Attacker).SequenceEqual(new[] { murlocs[0].Id, murlocs[3].Id }),
                "only the two Murlocs alive at their turn attacked, in left-to-right order");
        }

        // (d) Normal attack budget is untouched: a friendly minion that could attack before Grunty still has its normal
        // attack options, and the summoned Murlocs do not become ready attackers.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var charger = Place(p1, "CS2_171"); // Stonetusk Boar: 1/1 Charge
            var shield = Place(p2, Shieldbearer); shield.BaseHealth = 100;
            int attackOptionsBefore = p1.Options().OfType<MinionAttackTask>().Count(t => t.Source?.Id == charger.Id);
            Check(attackOptionsBefore == 1, "fixture: the Charged Boar has a normal attack option before Grunty");
            var grunty = PlayAny(g, p1, Grunty);
            var murlocs = p1.BoardZone.ToArray().Where(m => m.Id != charger.Id && m.Id != grunty.Id).ToArray();
            Check(murlocs.Length == 4, "fixture: four Murlocs summoned next to the Boar");
            Pick(g, p1, shield); Pick(g, p1, shield); Pick(g, p1, shield); Pick(g, p1, shield);
            Check(p1.Choice == null && AttackEvents(g).Length == 4, "fixture: all four Murlocs fired");
            int attackOptionsAfter = p1.Options().OfType<MinionAttackTask>().Count(t => t.Source?.Id == charger.Id);
            Check(attackOptionsAfter == attackOptionsBefore, "the forced Murloc attacks did not consume the charged Boar's normal attack option");
            Check(murlocs.All(m => m.NumAttacksThisTurn == 0), "summoned Murlocs did not gain or spend normal attack counts");
            Check(p1.Options().OfType<MinionAttackTask>().All(t => t.Source?.Id != murlocs[0].Id) || murlocs[0].Card[GameTag.CHARGE] == 1 || murlocs[0].Card[GameTag.RUSH] == 1,
                "a Murloc without Charge/Rush that was force-attacked is not offered as a normal attacker solely because of Grunty");
        }
    }

    private static void GruntyCloneSnapshot()
    {
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var shield1 = Place(p2, Shieldbearer); shield1.BaseHealth = 100;
        var shield2 = Place(p2, Shieldbearer); shield2.BaseHealth = 100;
        var grunty = PlayAny(g, p1, Grunty);
        var murlocs = p1.BoardZone.ToArray().Where(m => m.Id != grunty.Id).ToArray();
        Check(murlocs.Length == 4 && p1.Choice != null, "fixture: four Murlocs summoned and the first target choice is pending");

        var snapshot = g.SaveSnapshot();
        var variants = new[] { g.CloneExact(history: true), Game.LoadSnapshot(snapshot), g };
        foreach (var next in variants)
        {
            var owner = next.Player1;
            var enemy = next.Player2;
            Check(owner.Choice != null && owner.Choice.Choices.Count == 2
                && owner.Choice.Choices.Contains(shield1.Id) && owner.Choice.Choices.Contains(shield2.Id),
                "clone/snapshot keeps the pending first target choice");
            var nextMurlocs = murlocs.Select(m => next.IdEntityDic[m.Id]).ToArray();
            Check(nextMurlocs.All(m => m is Minion mi && mi.Zone == owner.BoardZone && mi.Card.IsRace(Race.MURLOC)),
                "clone/snapshot keeps the four summoned Murlocs on the board");
            var s1 = (Minion)next.IdEntityDic[shield1.Id];
            var s2 = (Minion)next.IdEntityDic[shield2.Id];
            int before = next.HistoryFacts.Query.AttacksStarted().Count();
            Pick(next, owner, s1);
            Pick(next, owner, s2);
            Pick(next, owner, s1);
            Pick(next, owner, s2);
            Check(owner.Choice == null && !next.Resolution.HasSuspendedEffect, "clone/snapshot Grunty settles after four shots");
            var events = AttackEvents(next).Skip(before).ToArray();
            Check(events.Length == 4, "clone/snapshot Grunty produced four attacks (got " + events.Length + ")");
            Check(events.Select(e => e.Attacker).SequenceEqual(nextMurlocs.Select(m => m.Id)),
                "clone/snapshot attacks came from the four original summoned Murlocs left to right");
            Check(events.Select(e => e.Target).SequenceEqual(new[] { s1.Id, s2.Id, s1.Id, s2.Id }),
                "clone/snapshot attacks reached the targets picked in order");
            Check(s1.Zone == enemy.BoardZone && s2.Zone == enemy.BoardZone && s1.Damage > 0 && s2.Damage > 0,
                "clone/snapshot both Shieldbearers took damage");
        }
    }
}
