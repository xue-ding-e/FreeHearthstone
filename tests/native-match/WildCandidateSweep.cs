using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;
using EngineGame = SabberStoneCore.Model.Game;

internal static partial class Program
{
    // Some legal inputs only become a playable option after a specific board,
    // death, resource payment or hand transformation. Exercise those transitions
    // on the actual engine while leaving the card's requirements intact.
    private static IPlayable PrepareWildPlay(NativeMatch match, Capture capture, SabberStoneCore.Model.Card card)
    {
        var game = match.Game;
        var owner = game.Player1;
        var enemy = game.Player2;
        var id = card.Id;
        void Place(Controller player, string key)
        {
            var minion = (Minion)EngineEntity.FromCard(player, Cards.FromId(key));
            Generic.SummonBlock(game, minion, -1, player.Hero);
            game.DeathProcessingAndAuraUpdate();
        }
        void Cast(string key)
        {
            var source = Generic.DrawCard(owner, Cards.FromId(key));
            var options = PublishOptions(match, capture);
            int index = options.Options.FindIndex(o => o.MainOption?.Id == source.Id && o.MainOption.PowerKeyword == 0);
            Check(index >= 0, "sweep setup cannot play " + key);
            match.SendOption(options.Id, index, 0, -1, source is BoardObject ? 1 : 0);
        }
        switch (id)
        {
            case "NEW1_003": case "BT_488": case "DMF_111": case "TOY_915":
                Place(owner, "CS2_065"); break;
            case "EX1_622": case "CORE_EX1_622": Place(enemy, "CS2_200"); break;
            case "CATA_203": case "AV_138": Place(enemy, "EX1_116"); break;
            case "OG_081": enemy.BoardZone[0].IsFrozen = true; break;
            case "GDB_340": Place(enemy, "GDB_101"); break;
            case "REV_842": case "CORE_REV_842": Place(owner, "CS2_101t"); break;
            case "EDR_804": Place(owner, "CS2_231"); break;
            case "ETC_320": case "TOY_881": Place(owner, "EX1_008"); break;
            case "SC_757": Place(owner, "SC_751t"); break;
            case "VAC_937": Place(owner, "NEW1_018"); break;
            case "TIME_EVENT_997": Cast("JAIL_877"); break;
            case "TLC_436": CorpseRules.Gain(owner, card.Cost); break;
            case "BE_042": owner.Hero.Armor = card.Cost; break;
            case "ICC_213": case "CORE_ICC_213": case "LOOT_187": case "GIL_571": case "BOT_912":
            case "TRL_566": case "DAL_377": case "DAL_724": case "BRM_017":
                foreach (var minion in owner.BoardZone.ToArray()) minion.Destroy();
                game.DeathProcessingAndAuraUpdate();
                Check(owner.GraveyardZone.OfType<Minion>().Count() >= 3, "missing death history");
                break;
        }
        var input = EngineEntity.FromCard(owner, card);
        Check(input.Card.Id == id && input.Card.AssetId == card.AssetId, "wrong input printing");
        Generic.AddHandPhase(owner, input);
        if (card.Shatter?.ParentId == id)
        {
            var parts = owner.HandZone.Where(c => c.Card.Shatter?.ParentId == id).ToArray();
            Check(parts.Select(c => c.Card.Id).Order().SequenceEqual(new[] { card.Shatter.FirstHalfId, card.Shatter.SecondHalfId }.Order()),
                "Shatter must deliver both halves");
            foreach (var other in owner.HandZone.Except(parts).ToArray())
                owner.SetasideZone.Add(owner.HandZone.Remove(other));
            ShatterRules.StabilizeHand(owner);
            var joined = owner.HandZone.Single();
            Check(joined.Card.Id == id && joined.Card.AssetId == card.AssetId && joined.Id != input.Id, "Shatter rejoin");
            return joined;
        }
        if (id is "RLK_567" or "CORE_RLK_567")
        {
            Cast("GAME_005");
            Check(input.Card.Id == "GAME_005" && input.AppliedEnchantments.Any(e => e.Card.Id == "RLK_567e2"),
                "Shadow of Demise copies a cast spell in place");
        }
        else if (id == "LOOT_104")
        {
            InvokeProcess(match, EndTurnTask.Any(owner));
            FlushFieldHistory(match);
            InvokeProcess(match, EndTurnTask.Any(enemy));
            Check(game.CurrentPlayer == owner && input.Card.Id != id && input.Card.Type == CardType.SPELL &&
                input.AppliedEnchantments.Any(e => e.Card.Id == "LOOT_104e"), "Shifting Scroll changes at turn start");
        }
        else if (input.Card.Id != id)
        {
            bool expected = id switch
            {
                "LOOT_278" or "LOOT_285" or "LOOT_286" or "DAL_366" => card.Entourage.Contains(input.Card.Id),
                "JAM_000" or "JAM_012" or "JAM_015" or "JAM_033" or "JAM_018" or "TLC_452" =>
                    input.Card.Id.StartsWith(id + "t", StringComparison.Ordinal),
                "CATA_615" => input.Card.Id == "CATA_615t",
                _ => (id.StartsWith("BAR_", StringComparison.Ordinal) || id == "ONY_016") && input.Card.Id == id + "t2"
            };
            Check(expected && input.Card.Implemented && Cards.FromAssetId(input.Card.AssetId)?.Id == input.Card.Id,
                id + " unexpected held form " + input.Card.Id);
        }
        return input;
    }

    // Pick from the installed definitions, never from a manually curated success list.
    // Partition in DBF order so separate processes can run non-overlapping shards.
    private static int RunPrintingSweep(string prefix, int shard, int count)
    {
        var printings = Cards.All.Where(WildCatalog.IsPrinting)
            .Concat(ConstructedIds.All.Where(row => row.Equivalent).Select(row => ConstructedIds.DeckPrinting(row.Dbf)))
            .OrderBy(c => c.AssetId).ToArray();
        Check(printings.Length == 7161 && printings.Select(c => c.AssetId).Distinct().Count() == printings.Length &&
            printings.Select(c => c.Id).Distinct().Count() == printings.Length, "258741 Wild printing census");
        if (count < 1 || count > printings.Length || shard < 0 || shard >= count)
            throw new ArgumentOutOfRangeException(nameof(shard));
        var ids = printings.Where((_, index) => index % count == shard).Select(c => c.Id).ToArray();
        string output = count == 1 ? prefix : prefix + "." + shard + "-of-" + count;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        return RunWildCandidateSweep(ids, output, strict: true);
    }

    private static int RunWildCandidateSweep(string[] ids, string outPath, bool strict)
    {
        NativeMatch.ClockFreeBot = true;
        var passed = new List<string>();
        var failed = new List<(string Id, string Reason)>();
        var skipped = new List<(string Id, string Reason)>();

        foreach (string id in ids)
        {
            try
            {
                var card = SabberStoneCore.CardSets.Client.ConstructedPrintings.Current(Cards.FromId(id));
                if (card == null) { failed.Add((id, "Cards.FromId null")); continue; }
                if (!card.Implemented) { failed.Add((id, "not implemented")); continue; }
                if (strict) Check(WildCatalog.IsConstructed(id), "printing is not admitted");

                // These are direct action fixtures, independent of the complete deck tests.
                var hero = LocalDecks.PlayerHeroes.Select(Cards.FromId).First(h => CardClassRules.IsAllowedInDeck(card, h.Class));
                var capture = new Capture();
                // Put one friendly minion of several tribes (GVG_078 Mech, CS2_120 Beast, FP1_012 Undead) + 2 enemy minions
                string enemyBoard = "CS2_182,CS2_120";
                if (card.PlayRequirements.TryGetValue(PlayReq.REQ_TARGET_WITH_RACE, out int race) && race == (int)Race.DEMON)
                    enemyBoard += ",CS2_065";
                var match = new NativeMatch(capture.Send, hero, Enumerable.Repeat(Cards.FromId("CS2_182"), 30), 777) {
                    IsWild = true,
                    DebugScenario = DebugScenario.Parse($"humanMana=10\nhumanSeat=first\nhumanBoard=GVG_078,CS2_120,FP1_012\nnpcBoard={enemyBoard}"),
                    BotTrace = _ => { },
                };
                match.Start();
                match.SendChoices(capture.Last<EntityChoices>(17).Id, new List<int>());

                var game = match.Game;
                Check(game.UsesCurrentPrintings && game.PoolFormat == GenerationFormat.Wild, "sweep requires current Wild rules");
                var human = game.Player1;
                var npc = game.Player2;

                // Ensure slightly damaged heroes & minions for heal/damaged-minion requirements
                human.Hero.Damage = 5;
                npc.Hero.Damage = 5;
                if (human.BoardZone.Count > 0) human.BoardZone[0].Damage = 1;
                if (npc.BoardZone.Count > 0) npc.BoardZone[0].Damage = 1;
                // Equip a weapon if card needs one
                if (card.PlayRequirements.ContainsKey(PlayReq.REQ_WEAPON_EQUIPPED))
                {
                    var axe = Generic.DrawCard(human, Cards.FromId("CS2_106"));
                    var wOpt = PublishOptions(match, capture);
                    int wIdx = wOpt.Options.FindIndex(o => o.MainOption?.Id == axe.Id);
                    Check(wIdx >= 0, "weapon prerequisite");
                    match.SendOption(wOpt.Id, wIdx, 0, -1, 0);
                    human.UsedMana = 0;
                }
                // Play a cheap Coin first if card has Combo
                if (card.Combo)
                {
                    var coin = Generic.DrawCard(human, Cards.FromId("GAME_005"));
                    var preOpt = PublishOptions(match, capture);
                    int coinIdx = preOpt.Options.FindIndex(o => o.MainOption?.Id == coin.Id);
                    Check(coinIdx >= 0, "Combo prerequisite");
                    match.SendOption(preOpt.Id, coinIdx, 0, -1, 0);
                }

                // Make sure hand has room and draw the candidate card
                while (human.HandZone.Count > 7)
                {
                    var drop = human.HandZone[0];
                    human.HandZone.Remove(drop);
                    human.SetasideZone.Add(drop);
                }
                var staged = PrepareWildPlay(match, capture, card);
                if (staged.Cost > 10)
                {
                    staged[GameTag.COST] = 10;
                    if (staged.Cost > 10) human.BaseMana = Math.Max(human.BaseMana, staged.Cost);
                }
                var options = PublishOptions(match, capture);
                int playIndex = -1;
                int subIndex = -1;
                int targetId = 0;
                for (int i = 0; i < options.Options.Count; i++)
                {
                    var opt = options.Options[i];
                    if (opt.MainOption?.Id != match.WireReturnId(staged.Id) || opt.MainOption.PowerKeyword is 1720 or 4354 or 2785) continue;
                    if (opt.SubOptions != null && opt.SubOptions.Count > 0)
                    {
                        for (int s = 0; s < opt.SubOptions.Count; s++)
                        {
                            var sub = opt.SubOptions[s];
                            if (sub.PlayError != 0) continue;
                            playIndex = i;
                            subIndex = s;
                            targetId = sub.Targets?.FirstOrDefault(t => t.PlayError == 0)?.Id ?? 0;
                            break;
                        }
                    }
                    else if (opt.MainOption.PlayError == 0)
                    {
                        playIndex = i;
                        targetId = opt.MainOption.Targets?.FirstOrDefault(t => t.PlayError == 0)?.Id ?? 0;
                    }
                    if (playIndex >= 0) break;
                }

                if (playIndex < 0)
                {
                    skipped.Add((id, "not playable on default sweep board"));
                    continue;
                }

                int position = (staged.Card.Type == CardType.MINION || staged.Card.Type == CardType.LOCATION) ? 1 : 0;
                int sourceId = staged.Id;
                match.SendOption(options.Id, playIndex, targetId, subIndex, position);

                void FinishChoices()
                {
                    for (int step = 0; human.Choice != null && game.State == State.RUNNING; step++)
                    {
                        Check(step < 32, "choice chain did not terminate");
                        var choices = capture.Last<EntityChoices>(17);
                        Check(choices.Id == match.HumanChoiceId && choices.PlayerId == human.PlayerId, "missing native prompt");
                        var pick = choices.Entities.Take(Math.Max(1, choices.CountMin)).ToList();
                        match.SendChoices(choices.Id, pick);
                    }
                }
                FinishChoices();
                Check(game.HistoryFacts.Query.Plays().Any(f => f.EntityId == sourceId && f.ControllerId == human.Id),
                    "native option did not result in the selected entity being played");

                // If played minion has Deathrattle and is on board, destroy it so Deathrattle + transport packets are tested too
                if (game.State == State.RUNNING && staged is Minion playedMinion && playedMinion.Zone == human.BoardZone && card.Deathrattle)
                {
                    playedMinion.Destroy();
                    game.DeathProcessingAndAuraUpdate();
                    FlushFieldHistory(match);
                    if (human.Choice != null) PublishOptions(match, capture);
                    FinishChoices();
                }

                capture.SerializeAll();
                var packetFaults = AdmitFixture("wild-sweep", id, human.PlayerId, capture.HistorySnapshots(), game);
                if (packetFaults.Count > 0)
                {
                    failed.Add((id, "ADMISSION: " + string.Join("; ", packetFaults.Take(3).Select(f => f.ToString()))));
                    continue;
                }

                // Compare both seats, all recorded entities, zone ordering, history and RNG.
                string fingerprint = MatchRecorder.Fingerprint(game), rng = MatchRecorder.RandomState(game);
                var clone = game.CloneExact(history: true);
                var snap = EngineGame.LoadSnapshot(game.SaveSnapshot());
                foreach (var variant in new[] { clone, snap })
                    Check(variant.ConstructedBuild == game.ConstructedBuild && variant.State == game.State &&
                        MatchRecorder.RandomState(variant) == rng && MatchRecorder.Fingerprint(variant) == fingerprint,
                        variant == clone ? "clone state/RNG mismatch" : "restored state/RNG mismatch");
                if (clone.Turn != game.Turn || snap.Turn != game.Turn
                    || clone.Player1.BoardZone.Count != game.Player1.BoardZone.Count
                    || snap.Player1.BoardZone.Count != game.Player1.BoardZone.Count
                    || clone.Player1.HandZone.Count != game.Player1.HandZone.Count
                    || snap.Player1.HandZone.Count != game.Player1.HandZone.Count)
                {
                    failed.Add((id, "clone/snapshot mismatch"));
                    continue;
                }

                passed.Add(id);
            }
            catch (Exception ex)
            {
                failed.Add((id, "EXCEPTION: " + ex.GetType().Name + ": " + ex.Message.Split('\n')[0]));
            }
        }

        Console.WriteLine($"WILD_SWEEP total={ids.Length} passed={passed.Count} skipped={skipped.Count} failed={failed.Count}");
        foreach (var (id, reason) in failed.Take(40))
            Console.WriteLine($"  FAIL {id}: {reason}");
        foreach (var (id, reason) in skipped.Take(30))
            Console.WriteLine($"  SKIP {id}: {reason}");
        if (outPath != null)
        {
            File.WriteAllLines(outPath + ".pass.txt", passed);
            File.WriteAllLines(outPath + ".skip.txt", skipped.Select(x => x.Id + "\t" + x.Reason));
            File.WriteAllLines(outPath + ".fail.txt", failed.Select(x => x.Id + "\t" + x.Reason));
        }
        return failed.Count + (strict ? skipped.Count : 0);
    }
}
