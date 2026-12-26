using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using HsSim;
using SabberStoneCore.Config;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class AlteracBatchProof
{
    private static class CompleteValleyProof
    {
        [GroupProof("complete-valley")]
        internal static void Run()
        {
            var failures = new List<Exception>();
            foreach (Action test in new Action[]
            {
                Catalogue, Pathmaker, BranchHistory, IceTrap, Marshal, Rune, Balinda, ZeroCostSwap, Fleetrunner, Lieutenant,
                Kazakusan, DestroyAndHeal, Buffs, Pets, Spells, Weapons, Copies, Deathrattles, Damage
            })
            {
                try { test(); }
                catch (Exception error) { failures.Add(new Exception(test.Method.Name, error)); }
            }
            if (failures.Count > 0) throw new AggregateException(failures);
            Console.WriteLine("PASS complete-valley: 8 collectibles, 28 treasure choices, assembled weapon and dependencies");
        }

        private static readonly int[] Shared =
        {
            75790, 75801, 75853, 75804, 75794, 75796, 75797, 75798, 75799, 75854, 75806, 75829, 75830,
            81895, 75816, 75821, 75822, 75824, 75826, 75827, 75831, 75832, 75833, 82089, 82090, 82091
        };

        private static void Catalogue()
        {
            foreach (var (id, dbf) in new[] { ("AV_210", 67207), ("AV_226", 67243), ("AV_283", 70011),
                ("AV_284", 70015), ("AV_135", 70239), ("AV_403", 70523), ("ONY_005", 71684), ("AV_601", 76041) })
            {
                var card = Cards.FromId(id);
                Check(card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools &&
                    WildCatalog.IsConstructed(id), id + " printed identity and Wild admission");
            }
            foreach (int dbf in Shared.Concat(new[] { 75791, 75795, 75802, 81861, 75835, 80534, 75792, 81909, 75807,
                81896, 75825, 81907, 81897, 82095, 67208, 67813, 75815, 81871, 81874, 73041, 76043, 82098, 62044, 2235 }))
            {
                var card = Cards.FromAssetId(dbf);
                Check(card.Implemented && !card.Collectible, card.Id + " token " + dbf);
            }
            foreach (int dbf in new[] { 92254, 2053, 48993, 38526, 90695 })
                Check(Cards.FromAssetId(dbf).Implemented, "Annoy-o Horn dependency " + dbf);
        }

        private static Game Restore(Game g)
        {
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            Check(Canonical.State(g) == Canonical.State(restored), "snapshot preserves canonical state");
            return restored;
        }

        private static void Pathmaker()
        {
            foreach (int branch in new[] { 1, 2 })
            {
                var g = NewGame(CardClass.DRUID);
                var p = g.Player1;
                var victim = Summon(p.Opponent, "CS2_182");
                Choose(g, p, "EX1_154", branch, victim);
                Play(g, p, "CS2_023");
                g = Restore(g);
                p = g.Player1;
                int before = p.HandZone.Count;
                Play(g, p, "AV_210");
                var cast = g.HistoryFacts.Query.Casts().Last(f => f.Outcome == HistoryCastOutcome.Completed);
                Check(cast.CasterKind == HistoryCastKind.Effect && cast.DbfId == (branch == 1 ? 137 : 253)
                    && p.HandZone.Count == before + (branch == 1 ? 1 : 0), "cast exactly the unchosen Wrath branch");
                Check(p.BoardZone.Interactable.Concat(p.Opponent.BoardZone.Interactable).Sum(m => m.Damage) == 4,
                    "both Wrath branches dealt damage");
            }
        }

        private static void BranchHistory()
        {
            var g = NewGame(CardClass.DRUID);
            var p = g.Player1;
            var victim = Summon(p.Opponent, "CS2_182");
            Generic.CastSpell(p, g, (Spell)Entity.FromCard(p, Cards.FromId("EX1_154")), victim, 1);
            Play(g, p, "AV_210");
            Check(p.HandZone.Count == 1, "Pathmaker remembers an automatic Choose One spell");
            Summon(p, "CORE_OG_044");
            Play(g, p, "EX1_154", Summon(p.Opponent, "CS2_182"));
            int count = g.HistoryFacts.Query.Casts().Count();
            Play(g, p, "AV_210");
            Check(g.HistoryFacts.Query.Casts().Count() == count, "Choose Both leaves no unchosen spell");
        }

        private static void IceTrap()
        {
            var g = NewGame(CardClass.HUNTER);
            Play(g, g.Player1, "AV_226");
            End(g);
            var p = g.Player2;
            var spell = Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(spell.Zone == p.HandZone && spell.Cost == 5 && p.Opponent.SecretZone.Count == 0
                && p.Opponent.Hero.Health == 30 && g.HistoryFacts.Query.Casts().Last().Outcome == HistoryCastOutcome.Countered,
                "the secret returns the same countered spell and increases its cost once");
            g = Restore(g);
            PlayEntity(g, g.Player2, g.IdEntityDic[spell.Id], g.Player1.Hero);
            Check(g.Player1.Hero.Health == 24 && g.Player2.UsedMana == 5, "returned spell can resolve on replay");
        }

        private static void Marshal()
        {
            var g = NewGame();
            var p = g.Player1;
            var marshal = ToHand(p, "AV_135");
            Ping(g, p.Hero, p.Hero, 5);
            End(g);
            p.Hero.Armor = 3;
            Ping(g, p.Opponent.Hero, p.Hero, 2);
            Ping(g, p.Opponent.Hero, p.Hero, 3);
            End(g);
            Check(marshal.Cost == 1, "five damage including armor");
            g = Restore(g);
            p = g.Player1;
            Check(ToHand(p, "AV_135").Cost == 1, "new copy reads last turn");
            End(g);
            Ping(g, g.Player2.Hero, p.Hero, 4);
            End(g);
            Check(g.IdEntityDic[marshal.Id].Cost == 4, "four damage and no carry-over");
        }

        private static void Rune()
        {
            // Keep the eligible spell fixed as other sets are admitted. The second row is a non-Mage minion.
            var xml = OfflinePoolFixtures.Catalog();
            xml.Root.Element("Members").Elements("Card").Where(row =>
                (string)row.Attribute("cardId") is not ("CORE_CS2_029" or "CORE_EX1_096")).Remove();
            var g = new Game(new GameConfig
            {
                RandomSeed = 32, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true,
                FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Standard, History = true,
                ReplayPools = OfflinePoolFixtures.Manifest(xml),
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
                Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList()
            });
            g.StartGame();
            var p = g.Player1;
            var ally = Summon(p, "CS2_182");
            p.Opponent.Hero.Armor = 20;
            Play(g, p, "AV_283");
            var casts = g.HistoryFacts.Query.Casts().Where(f => f.Outcome == HistoryCastOutcome.Completed
                && f.CasterKind == HistoryCastKind.Effect).ToArray();
            Check(casts.Length == 5 && casts.All(x => x.DbfId == 69501) && p.Opponent.Hero.Health == 20
                && p.Opponent.Hero.Armor == 0 && ally.Health == 5 && p.Hero.Health == 30,
                "five four-Mana Fireballs prefer the enemy to both friendly targets");
        }

        private static void Balinda()
        {
            var g = NewGame();
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_029", "CS2_023");
            var m = (Minion)Play(g, p, "AV_284");
            var spells = p.HandZone.ToArray();
            Check(spells.Length == 2 && spells.All(x => x.Cost == 5) && p.DeckZone.Single() is Minion &&
                m.AttackDamage == spells[0].Card.Cost && m.Health == spells[1].Card.Cost, "first attack, second health");
            g = NewGame();
            SetDeck(g.Player1, "CS2_023");
            m = (Minion)Play(g, g.Player1, "AV_284");
            Check(m.AttackDamage == 3 && m.Health == 5 && g.Player1.Hero.Health == 30, "one spell swaps only attack");
        }

        private static void ZeroCostSwap()
        {
            var g = NewGame();
            var p = g.Player1;
            SetDeck(p, "CS2_008", "CS2_008");
            var body = Play(g, p, "AV_284");
            Check(body.Zone == p.GraveyardZone && p.HandZone.Count(x => x.Cost == 5) == 2, "zero health kills Balinda");
        }

        private static void Fleetrunner()
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            SetDeck(p, "CS2_182", "CS2_023");
            var oldHand = ToHand(p, "CS2_182");
            var oldDeck = p.DeckZone.First();
            var held = ToHand(p, "CS2_029");
            Play(g, p, "AV_403");
            Check(oldHand.Zone == p.SetasideZone && oldDeck.Zone == p.SetasideZone &&
                p.HandZone.Last() == held, "replacements get fresh identities and preserve neighboring cards");
            Check(held.Zone == p.HandZone && held.Cost == 4 && p.DeckZone.Last() is Spell, "non-minions stay put");
            g = Restore(g);
            p = g.Player1;
            Generic.Draw(p, p.DeckZone.OfType<Minion>().Single());
            var minions = p.HandZone.OfType<Minion>().ToArray();
            Check(minions.Length == 2 && minions.All(m => m.Card.Class is not (CardClass.NEUTRAL or CardClass.ROGUE)
                && m.Cost == Math.Max(0, m.Card.Cost - 2)), "other-class replacements retain discounts through draw");
        }

        private static void Lieutenant()
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            var m = (Minion)Play(g, p, "AV_601");
            Summon(p, "EX1_096");
            Play(g, p, "CS2_182");
            Check(m.HasStealth && m.Card.AssetId == 76041, "summon and ordinary play ignored");
            Play(g, p, "EX1_096");
            Check(m.Card.AssetId == 251 && m.IsRush && m.AttackDamage == 2 && m.Health == 2 && !m.HasStealth,
                "Lieutenant copies text with 2/2 Rush");
            g = Restore(g);
            Kill(g, (Minion)g.IdEntityDic[m.Id]);
            Check(g.Player1.HandZone.Count == 1, "copied Deathrattle draws");
        }

        private static Game Dragons(int count, int seed)
        {
            var g = NewGame(seed: seed);
            for (int i = 0; i < count; i++) Play(g, g.Player1, "NEW1_023");
            Play(g, g.Player1, "ONY_005");
            return g;
        }

        private static void Kazakusan()
        {
            var failed = Dragons(3, 53);
            Check(failed.Player1.Choice == null && failed.Player1.DeckZone.All(x => x.Card.AssetId == 90),
                "Kazakusan cannot count its own play");
            Craft(53, forge: true);
            Craft(31, forge: false);
        }

        private static void Craft(int seed, bool forge)
        {
            var g = Dragons(4, seed);
            var p = g.Player1;
            Check(p.Choice != null && p.DeckZone.Count == 0, "four prior Dragons start crafting");
            var picked = new List<int>();
            for (int index = 0; index < 5; index++)
            {
                if (index == 2)
                {
                    var clone = g.CloneExact(history: true);
                    g = Restore(g);
                    Check(Canonical.State(g) == Canonical.State(clone), "third choice clone and snapshot");
                    p = g.Player1;
                }
                var ids = p.Choice.Choices.ToArray();
                var offers = ids.Select(id => g.IdEntityDic[id].Card.AssetId).ToArray();
                Check(offers.Distinct().Count() == 3 && offers.All(dbf => !picked.Contains(dbf) && dbf != 82091
                    && (Shared.Contains(dbf) || dbf is 75791 or 75795 or 75802)), "three distinct remaining offers");
                int pick = forge ? Array.FindIndex(offers, x => x is 82089 or 82090)
                    : Array.FindIndex(offers, x => x is not (82089 or 82090));
                if (pick < 0) pick = (index + 1) % 3;
                picked.Add(offers[pick]);
                PlayerDecisionProof.Answer(g, ids[pick]);
            }
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "craft ends after five answers");
            Check(!g.HistoryFacts.Query.Discoveries().Any(), "crafting does not activate Discover effects");
            Check(!g.HistoryFacts.Query.Shuffles().Any(), "deck replacement does not count as individual shuffles");
            Check(forge == (picked.Contains(82089) && picked.Contains(82090)), "fixed seed covers weapon assembly");
            if (forge)
            {
                picked.Remove(82089);
                picked.Remove(82090);
                picked.Add(82091);
            }
            Check(p.DeckZone.Select(x => x.Card.AssetId).Order().SequenceEqual(picked.Concat(picked).Order()),
                "two copies of each selected treasure");
            var restored = Restore(g);
            Check(restored.Player1.DeckZone.Count == (forge ? 8 : 10), "completed treasure deck survives snapshot");
            if (forge)
            {
                p = restored.Player1;
                var weapon = Generic.Draw(p, p.DeckZone.First(x => x.Card.AssetId == 82091));
                PlayEntity(restored, p, weapon);
                Check(p.Hero.Weapon.AttackDamage == 4 && p.Hero.Weapon.Durability == 4 &&
                    restored.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.Opponent.Hero.Damage == 8,
                    "assembled weapon is playable with its final attack trigger");
            }
        }

        private static IPlayable Treasure(Game g, string suffix, ICharacter target = null) =>
            Play(g, g.Player1, "ONY_005" + suffix, target);

        private static void DestroyAndHeal()
        {
            var g = NewGame();
            var p = g.Player1;
            var op = p.Opponent;
            Treasure(g, "ta1", Summon(op, "EX1_096"));
            Check(op.HandZone.Count == 1, "poison destroys without silencing");
            Treasure(g, "ta6", Summon(op, "EX1_096"));
            var copy = p.BoardZone.Interactable.Single();
            Check(copy.Card.AssetId == 251 && copy.HasDeathrattle && !copy.IsSilenced && copy.AttackDamage == 10
                && copy.Health == 10 && op.HandZone.Count == 1, "Holy Book silences the original only");
            Kill(g, copy);
            Check(p.HandZone.Count == 1, "Holy Book copy retains text");
            var injured = Summon(op, "CS2_182");
            Ping(g, p.Hero, injured, 2);
            var crab = (Minion)Treasure(g, "ta7", injured);
            Check(crab.AttackDamage == 7 && crab.Health == 6 && injured.Zone == op.GraveyardZone, "gain current stats");
            p.Hero.Damage = 8;
            Treasure(g, "tb14", Summon(op, "CS2_182"));
            Check(p.Hero.Damage == 3 && !op.BoardZone.AnyInteractable(), "restore victim health");
            Summon(op, "EX1_096");
            Summon(op, "ONY_005tb13");
            Treasure(g, "tb4");
            Check(op.HandZone.Count == 1 && !op.BoardZone.AnyInteractable() && crab.Zone == p.BoardZone,
                "wand denies opposing deathrattles");
        }

        private static void Buffs()
        {
            var g = NewGame();
            var p = g.Player1;
            var m = Summon(p, "CS2_182");
            Treasure(g, "ta2", m);
            Check(m.HasTaunt && m.AttackDamage == 8 && m.Health == 9, "injection");
            Treasure(g, "tc6", m);
            Check(m.AttackDamage == 11 && m.Health == 12, "hilt buff");
            m = Summon(p, "CS2_182");
            Treasure(g, "tb2", m);
            Check(m.IsRush && m.HasWindfury && m.HasDivineShield && m.HasLifeSteal && m.Poisonous && m.HasTaunt
                && m.HasStealth, "knife grants seven keywords");
            p.Hero.Damage = 7;
            Attack(g, m, Summon(p.Opponent, "CS2_182"));
            Check(!m.HasDivineShield && !m.HasStealth && p.Hero.Damage == 3 && !p.Opponent.BoardZone.AnyInteractable(),
                "shield, stealth, lifesteal and poison resolve in combat");
        }

        private static void Pets()
        {
            var g = NewGame();
            var p = g.Player1;
            Treasure(g, "ta5");
            Check(p.BoardZone.CountInteractable(m => m.Card.AssetId == 81861) == 6, "no enemy leaves six Bloodhounds");
            g = NewGame();
            p = g.Player1;
            var victim = Summon(p.Opponent, "CS2_182");
            Treasure(g, "ta5", victim);
            Check(victim.Zone == p.Opponent.GraveyardZone && p.BoardZone.CountInteractable() == 2 &&
                p.BoardZone.AnyInteractable(m => m.Card.AssetId == 81861 && m.IsRush),
                "six hounds stop after five forced attacks");
            g = NewGame();
            p = g.Player1;
            var beauty = (Minion)Treasure(g, "ta9");
            Check(beauty.IsRush, "Beastly Beauty printed Rush");
            Attack(g, beauty, Summon(p.Opponent, "EX1_096"));
            Check(p.BoardZone.AnyInteractable(m => m.Card.AssetId == 75835 && m.Health == 8 && m.AttackDamage == 8),
                "surviving beauty transforms");
            g = NewGame();
            p = g.Player1;
            Treasure(g, "tb5");
            Check(p.BoardZone.CountInteractable(m => m.Card.AssetId == 80534 && m.Poisonous && m.IsRush) == 3, "three snakes");
            var snake = p.BoardZone.FirstInteractable;
            Kill(g, snake);
            Check(p.BoardZone.CountInteractable() == 3 && p.BoardZone.FirstInteractable != snake, "snake reborn");
            Kill(g, p.BoardZone.FirstInteractable);
            Check(p.BoardZone.CountInteractable() == 2, "reborn consumed");
        }

        private static void Spells()
        {
            var g = NewGame();
            var p = g.Player1;
            var original = ToHand(p.Opponent, "CS2_029");
            Treasure(g, "ta10");
            var copied = p.HandZone.Single();
            Check(copied != original && copied.Card.AssetId == original.Card.AssetId && copied.Cost == 1 && original.Cost == 4,
                "Spyglass copies and discounts only the copy");
            var assistant = (Minion)Treasure(g, "ta11");
            Check(assistant.AttackDamage == 2 && assistant.Health == 2, "past spell bonus");
            Treasure(g, "ta8");
            Check(p.HandZone.Count == 3 && p.Hero.Armor == 4 && assistant.AttackDamage == 3 && assistant.Health == 3,
                "two draws, four armor, dynamic spell bonus");
            Summon(p.Opponent, "CS2_182");
            Treasure(g, "ta13");
            Check(p.BoardZone.Interactable.Any(x => x.Card.Cost == 6) &&
                p.Opponent.BoardZone.Interactable.Any(x => x.Card.Cost == 7), "Puzzle Box evolves both sides by three");
            g = NewGame();
            Treasure(g, "tc3");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.AssetId is 92254 or 2053 or 48993 or 38526 or 90695) == 7,
                "horn fills board from its five-card pool");
        }

        private static void Weapons()
        {
            var g = NewGame();
            var p = g.Player1;
            var target = Summon(p.Opponent, "EX1_096");
            Treasure(g, "ta3");
            Check(g.Process(HeroAttackTask.Any(p, target)) && target.Zone == p.Opponent.GraveyardZone
                && p.Opponent.HandZone.Count == 0, "Exorcisor silences before lethal combat");
            g = NewGame();
            p = g.Player1;
            target = Summon(p.Opponent, "CS2_182");
            Treasure(g, "tb1");
            Check(g.Process(HeroAttackTask.Any(p, target)) && target.Zone == p.Opponent.GraveyardZone
                && p.Hero.Health == 30 && !p.Hero.IsImmune, "Hyperblaster poison and combat-only immunity");
            Ping(g, p.Opponent.Hero, p.Hero, 1);
            Check(p.Hero.Health == 29, "vulnerable after combat");
            g = NewGame();
            p = g.Player1;
            Treasure(g, "tc5");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.Hero.Weapon.Durability == 1
                && p.Opponent.Hero.Health == 28, "blade is a playable 2/2 weapon");
            g = NewGame();
            p = g.Player1;
            target = Summon(p.Opponent, "CS2_182");
            Treasure(g, "tc7");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.Opponent.Hero.Health == 22 && target.Health == 1,
                "Quel'Delar deals four additional damage to all enemies");
        }

        private static void Copies()
        {
            var g = NewGame();
            var p = g.Player1;
            var patron = (Minion)Treasure(g, "ta12");
            Treasure(g, "tc6", patron);
            End(g);
            Check(p.BoardZone.CountInteractable(m => m.Health == 6 && m.AttackDamage == 6) == 2, "end-turn exact copy");
            End(g);
            Check(p.BoardZone.CountInteractable() == 2, "opponent's end ignored");
            End(g);
            Check(p.BoardZone.CountInteractable() == 4, "copies also trigger next owner turn");

            g = NewGame();
            p = g.Player1;
            var original = Summon(p, "EX1_096");
            Treasure(g, "tb9", original);
            Check(p.BoardZone.CountInteractable(m => m.HasDeathrattle && m.AttackDamage == 4 && m.Health == 3) == 3,
                "Banana Split buffs before making two copies");
            var opposing = Summon(p.Opponent, "EX1_096");
            Treasure(g, "tb8", opposing);
            Check(p.BoardZone.CountInteractable(m => m.HasDeathrattle && m.AttackDamage == 1 && m.Health == 1) == 4
                && opposing.AttackDamage == 2, "Ancient Reflections fills only remaining slots");
            g = Restore(g);
            Kill(g, g.Player1.BoardZone.LastInteractable);
            Check(g.Player1.HandZone.Count == 1 && g.Player2.HandZone.Count == 0, "copied deathrattle belongs to new controller");
        }

        private static void Deathrattles()
        {
            var g = NewGame();
            var p = g.Player1;
            Treasure(g, "tb12");
            Check(p.BoardZone.CountInteractable(m => m.Card.AssetId == 2235 && m.HasDeathrattle) == 7, "seven Boom Bots");
            Kill(g, p.BoardZone.FirstInteractable);
            Check(p.Opponent.Hero.Damage is >= 1 and <= 4, "Boom Bot death damage");
            g = NewGame();
            p = g.Player1;
            var rager = (Minion)Treasure(g, "tb13");
            Kill(g, rager);
            var returned = p.BoardZone.Interactable.Single();
            Check(returned != rager && returned.Card.AssetId == 75830 && returned.HasDeathrattle, "Wax Rager resummons");
            Treasure(g, "tb7");
            g = Restore(g);
            Kill(g, (Minion)g.IdEntityDic[returned.Id]);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Rarity == Rarity.LEGENDARY)
                && g.Player1.BoardZone.AnyInteractable(m => m.Card.AssetId == 75830), "granted and printed Deathrattles stack");
        }

        private static void Damage()
        {
            var g = NewGame();
            var p = g.Player1;
            Treasure(g, "ta4");
            Check(p.Opponent.Hero.Damage == 8 && p.Opponent.Hero.IsFrozen, "Pure Cold");
            g = NewGame();
            p = g.Player1;
            Treasure(g, "tc1");
            Check(p.Opponent.Hero.Damage == 24 && g.HistoryFacts.Query.Damage().Count(x => x.Amount == 8) == 3,
                "three separate fireballs");
            g = NewGame();
            p = g.Player1;
            var book = ToHand(p, "ONY_005tc2");
            for (int i = 0; i < 4; i++) Kill(g, Summon(i % 2 == 0 ? p : p.Opponent, "CS2_182"));
            Summon(p.Opponent, "CS2_182");
            Check(book.Cost == 10, "both sides' dead minions reduce cost");
            PlayEntity(g, p, book);
            Check(!p.Opponent.BoardZone.AnyInteractable() && p.Opponent.Hero.Damage == 7, "book hits all enemies");
        }
    }
}
