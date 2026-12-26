using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ConstructedPrintingsProof;
using static Core2026Proof;

internal static class ConstructedEarlyProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, message);

    [GroupProof("verify-classicsets")]
    internal static void Run()
    {
        var failures = new List<Exception>();
        foreach (var proof in new Action[] { Overheal, Recruits, Costs, Goya, Timing, Lifesteal, Ritual, Printings,
            Reprints, Discover, DrawAndSummon, Buffs, Discard, SpellEffects, Choices, OtherClass, Providers })
        {
            try { proof(); }
            catch (Exception e) { failures.Add(e); }
        }
        if (failures.Count != 0) throw new AggregateException(failures);
        Console.WriteLine("PASS 258741 early constructed effects, original printings, copy and restore");
    }

    private static Game[] Branches(Game game) => new[] { game, game.CloneExact(history: true),
        Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools) };

    private static void Power(Game game, ICharacter target = null)
    {
        var player = game.Player1;
        var task = player.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id);
        Check(game.Process(task), "hero power accepted");
    }

    private static void ClearDeck(Controller owner)
    {
        foreach (var card in owner.DeckZone.ToArray()) owner.SetasideZone.Add(owner.DeckZone.Remove(card));
    }

    private static IPlayable Deck(Controller owner, string id) =>
        Entity.FromCard(owner, Cards.FromId(id), zone: owner.DeckZone);

    private static void Overheal()
    {
        var game = Start(CardClass.PRIEST);
        var p = game.Player1;
        var champion = (Minion)Play(game, p, "AT_011");
        var geode = (Minion)Play(game, p, "CFM_606");
        Check(champion.Card.AssetId == 2555 && champion.Cost == 2 && champion.Health == 4 &&
            geode.Card.AssetId == 40381, "current priest bodies");
        p.Hero.Damage = 2;
        Play(game, p, "CS2_007", p.Hero);
        champion.Damage = geode.Damage = 2;
        champion.TakeHeal(p.Hero.HeroPower, 2);
        Power(game, geode);
        Check(champion.Damage == 0 && geode.Damage == 0 && champion.AttackDamage == 1 && p.BoardZone.Count == 2,
            "another character and exact heals do not trigger Overheal");
        Play(game, p, "CS2_007", champion);
        foreach (var branch in Branches(game))
        {
            var owner = branch.Player1;
            var a = (Minion)branch.IdEntityDic[champion.Id];
            var b = (Minion)branch.IdEntityDic[geode.Id];
            Check(a.AttackDamage == 3, "full-health Overheal survives snapshot");
            a.Damage = b.Damage = 1;
            a.TakeHeal(branch.Player2.Hero.HeroPower, 2);
            Play(branch, owner, "CS2_007", b);
            Play(branch, owner, "CS2_007", b);
            var crystals = owner.BoardZone.Where(m => m.Card.Id == "CFM_606t").ToArray();
            Check(a.AttackDamage == 5 && crystals.Length == 2 && crystals.All(m => m.Card.AssetId == 42053 &&
                m.AttackDamage == 2 && m.Health == 2 && m.Card.IsRace(Race.ELEMENTAL)),
                "one proc per excess heal, correct controller and Crystal printing");
            a.Silence();
            b.Silence();
            Play(branch, owner, "CS2_007", a);
            Play(branch, owner, "CS2_007", b);
            Check(a.AttackDamage == 1 && owner.BoardZone.Count == 4, "silence disables both abilities");
        }

        var old = Start(CardClass.PRIEST, current: false);
        var historical = Summon(old.Player1, "AT_011");
        var stone = Summon(old.Player1, "CFM_606");
        Play(old, old.Player1, "CS2_007", stone);
        Check(historical.AttackDamage == 3 && old.Player1.BoardZone.Count == 2, "old full-health heal");
        stone.Damage = 2;
        Power(old, stone);
        Check(historical.AttackDamage == 5 && old.Player1.BoardZone.Count == 3, "old ordinary heal triggers both");
    }

    private static void Recruits()
    {
        foreach (bool current in new[] { true, false })
        {
            var game = Start(CardClass.PALADIN, current: current);
            var p = game.Player1;
            var recruit = Summon(p, "CS2_101t2");
            var enemy = Summon(game.Player2, "CS2_101t");
            var trainer = (Minion)Play(game, p, "AT_075");
            Power(game);
            Check(recruit.AttackDamage == (current ? 3 : 2) && recruit.HasTaunt == current &&
                p.BoardZone.Last().HasTaunt == current && enemy.AttackDamage == 1 && !enemy.HasTaunt &&
                !trainer.HasTaunt && trainer.AttackDamage == (current ? 3 : 2), "friendly Recruits only");
            foreach (var copy in Branches(game))
            {
                var owner = copy.Player1;
                var unit = (Minion)copy.IdEntityDic[recruit.Id];
                var extra = (Minion)Play(copy, owner, "AT_075");
                Check(unit.AttackDamage == (current ? 5 : 3), "independent stacked recruit auras");
                Kill(copy, extra);
                Check(unit.AttackDamage == (current ? 3 : 2) && unit.HasTaunt == current, "remaining aura");
                Kill(copy, (Minion)copy.IdEntityDic[trainer.Id]);
                Check(unit.AttackDamage == 1 && !unit.HasTaunt, "last provider removed");
            }
        }
    }

    private static void Costs()
    {
        foreach (bool current in new[] { true, false })
        {
            var game = Start(CardClass.PRIEST, current: current);
            var p = game.Player1;
            Play(game, p, "CFM_020");
            Check(p.Hero.HeroPower.Cost == 2, "duplicates block Raza");
            ClearDeck(p);
            Deck(p, "CS2_182");
            Play(game, p, "CFM_020");
            foreach (var copy in Branches(game))
            {
                var owner = copy.Player1;
                owner.Hero.Damage = 3;
                int mana = owner.UsedMana;
                Power(copy, owner.Hero);
                Check(owner.UsedMana == mana + (current ? 0 : 1) && owner.Hero.Damage == 1 &&
                    copy.Player2.Hero.HeroPower.Cost == 2, "Raza cost paid by owner only");
            }

            game = Start(current: current);
            p = game.Player1;
            var secret = Add(p, "EX1_287");
            Play(game, p, "CFM_066");
            foreach (var copy in Branches(game))
            {
                var owner = copy.Player1;
                var first = copy.IdEntityDic[secret.Id];
                var second = Add(owner, "EX1_294");
                copy.DeathProcessingAndAuraUpdate();
                Check(first.Cost == (current ? 1 : 0) && second.Cost == first.Cost, "next Secret discount");
                PlayEntity(copy, owner, first);
                Check(second.Cost == 3, "only the next Secret");
                Play(copy, owner, "CFM_066");
                End(copy);
                End(copy);
                Check(second.Cost == 3, "unused discount expires");
            }
        }
    }

    private static void Goya()
    {
        var game = Start();
        var p = game.Player1;
        ClearDeck(p);
        var target = Summon(p, "CS2_182");
        target.Damage = 1;
        var first = Deck(p, "CORE_CS2_182");
        var other = Deck(p, "CS2_120");
        var second = Deck(p, "CS2_182");
        Play(game, p, "CFM_672", target);
        Check(target.Zone == p.BoardZone && target.Damage == 1 && first.Zone == p.BoardZone &&
            second.Zone == p.BoardZone && p.DeckZone.Single() == other, "summons actual copies without swapping");
        var last = Deck(p, "CS2_182");
        Play(game, p, "CFM_672", target);
        Check(last.Zone == p.BoardZone, "another summon");
        var overflow = Deck(p, "CS2_182");
        Play(game, p, "CFM_672", target);
        Check(p.BoardZone.IsFull && overflow.Zone == p.DeckZone && other.Zone == p.DeckZone, "no room leaves deck intact");
        var old = Start(current: false);
        var unit = Summon(old.Player1, "CS2_120");
        Play(old, old.Player1, "CFM_672", unit);
        Check(unit.Zone == old.Player1.DeckZone, "historical swap");
    }

    private static void Timing()
    {
        foreach (bool current in new[] { true, false })
        {
            var game = Start(current: current);
            var unit = (Minion)Play(game, game.Player1, "KAR_036");
            Play(game, game.Player1, "CS2_008", unit);
            Check(current ? unit.Zone == game.Player1.GraveyardZone : unit.Health == 1 && !unit.IsDead,
                "Arcane Anomaly gains Health after resolution only in the current build");
        }
    }

    private static void Lifesteal()
    {
        var game = Start(CardClass.SHAMAN);
        var p = game.Player1;
        p.Hero.Damage = 20;
        var provider = Summon(p, "OG_209");
        var enemy = Summon(game.Player2, "CS2_182");
        Play(game, p, "ICC_055", enemy);
        Check(enemy.Damage == 4 && p.Hero.Damage == 16, "native Lifesteal does not heal twice");
        Play(game, p, "CS2_024", game.Player2.Hero);
        Check(game.Player2.Hero.Damage == 4 && p.Hero.Damage == 12, "spell damage and Lifesteal");
        provider.Silence();
        Play(game, p, "CS2_024", game.Player2.Hero);
        Check(p.Hero.Damage == 12, "silence removes Lifesteal");
    }

    private static void Ritual()
    {
        var game = Start();
        var p = game.Player1;
        var cthun = (Minion)Add(p, "OG_280");
        Play(game, p, "OG_284");
        Play(game, p, "OG_283");
        Play(game, p, "OG_293");
        var proxy = game.IdEntityDic[p.ProxyCthun];
        Check(proxy.Card.AssetId == 38856 && proxy.Cost == 8 && cthun.AttackDamage == 14 &&
            cthun.HasTaunt && cthun.Cost == 8, "ritual proxy and original C'Thun share the current buffs");
        var weaver = (Minion)Play(game, p, "OG_188");
        Check(weaver.HasTaunt && weaver.Health == weaver.Card.Health + 5, "ritual threshold");
        var acolyte = Summon(p, "OG_334");
        Summon(p, "OG_302");
        var enemy = Summon(game.Player2, "CS2_120");
        enemy.Damage = 1;
        Play(game, p, "CS2_007", enemy);
        Check(acolyte.HasTaunt && cthun.AttackDamage == 15, "healing an enemy advances the ritual");
        Kill(game, enemy);
        Check(cthun.AttackDamage == 16, "Usher counts enemy minion deaths");
        PlayEntity(game, p, cthun);
        Check(game.Player2.Hero.Damage == 16, "current original ritual battlecry");
    }

    private static void Printings()
    {
        var game = Start(CardClass.ROGUE);
        var p = game.Player1;
        var blade = Play(game, p, "AT_034");
        Power(game);
        Check(p.Hero.Weapon == blade && p.Hero.Weapon.AttackDamage == 2, "original Poisoned Blade upgraded");
        Play(game, p, "AT_053");
        Check(p.OverloadOwed == 1 && p.HandZone.Count == 2, "printed Overload applies");
        p.Hero.Damage = 15;
        Play(game, p, "CFM_604", p.Hero);
        Check(p.Hero.Damage == 3 && p.HandZone.Count == 3, "CORE healing and draw");
        Play(game, p, "CFM_707", game.Player2.Hero);
        Check(game.Player2.Hero.Damage == 3 && p.BoardZone.Single().AttackDamage == 1, "Jade Lightning");
        Play(game, p, "AT_062");
        Check(p.BoardZone.Count == 4, "three Webspinners");
        Kill(game, p.BoardZone.Last());
        Check(p.HandZone.Count == 4 && p.HandZone.Last().Card.IsRace(Race.BEAST), "Webspinner Beast");
        Play(game, p, "LOE_105", p.BoardZone.Last());
        Kill(game, p.BoardZone.Last());
        Check(p.HandZone.Any(c => c.Card.Id == "LOE_105"), "Hat returns to hand on death");
    }

    private static void Reprints()
    {
        var game = Start(CardClass.PRIEST);
        var p = game.Player1;
        var champion = Summon(p, "CORE_AT_011");
        var geode = Summon(p, "CORE_CFM_606");
        Play(game, p, "CS2_007", champion);
        Play(game, p, "CS2_007", geode);
        Check(champion.Card.AssetId == 102275 && champion.AttackDamage == 3 && geode.Card.AssetId == 97608 &&
            p.BoardZone.Last().Card.AssetId == 42053, "equivalent printings retain identity and Overheal");
        var enemy = Summon(game.Player2, "AT_011");
        Play(game, p, "AT_015", enemy);
        var copy = (Minion)p.HandZone.Single();
        Check(copy.Card.AssetId == 2555 && copy.Cost == 1 && enemy.Zone == game.Player2.BoardZone,
            "Convert copies the original printing with a cost override");
        PlayEntity(game, p, copy);
        Play(game, p, "CS2_007", copy);
        Check(copy.AttackDamage == 3 && champion.AttackDamage == 3 && enemy.AttackDamage == 1,
            "the copied minion retains its own Overheal");

        game = Start(CardClass.PALADIN);
        p = game.Player1;
        Play(game, p, "CORE_AT_075");
        Play(game, p, "GVG_061");
        Check(p.BoardZone.Count == 4 && p.BoardZone.Skip(1).All(m => m.AttackDamage == 3 && m.HasTaunt) &&
            p.Hero.Weapon is { AttackDamage: 1, Durability: 4 }, "Muster recruits and weapon");
        Play(game, p, "OG_273");
        Check(p.BoardZone.IsFull && p.BoardZone.Skip(1).All(m => m.AttackDamage == 3 && m.HasTaunt),
            "Stand Against Darkness respects available slots");
    }

    private static void Discover()
    {
        var game = Start(CardClass.PRIEST);
        var p = game.Player1;
        ClearDeck(game.Player2);
        var original = Deck(game.Player2, "AT_011");
        Deck(game.Player2, "CS2_120");
        Deck(game.Player2, "CS2_182");
        Add(p, "EX1_284");
        var operative = (Minion)Play(game, p, "CFM_605");
        Check(operative.Cost == 4 && operative.AttackDamage == 4 && operative.Health == 5,
            "Drakonid Operative current body");
        foreach (var branch in Branches(game))
        {
            var owner = branch.Player1;
            int offer = owner.Choice.Choices.Single(id => branch.IdEntityDic[id].Card.Id == "AT_011");
            Check(branch.Process(ChooseTask.Pick(owner, offer)) && branch.IdEntityDic[offer].Zone == owner.HandZone &&
                branch.IdEntityDic[offer].Cost == 2 && branch.IdEntityDic[original.Id].Zone == branch.Player2.DeckZone,
                "pending Discover grants a current copy and keeps the opponent's original");
        }
    }

    private static void DrawAndSummon()
    {
        var game = Start();
        var p = game.Player1;
        var mech = Summon(p, "GVG_110t");
        var enemy = Summon(game.Player2, "CS2_120");
        Generic.Draw(p, Deck(p, "GVG_007"));
        game.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Single().Card.Rush && p.Hero.Damage == 2 && game.Player2.Hero.Damage == 2 &&
            mech.Damage == 0 && enemy.Damage == 2, "drawn Leviathan spares Mechs");
        var shadow = Deck(p, "GVG_015");
        Play(game, p, "GVG_015", enemy);
        Check(shadow.Zone == p.HandZone, "lethal Darkbomb draws a Shadow spell");
        Play(game, p, "GVG_004");
        Check(game.Player2.Hero.Damage == 8, "Blastmage splits six damage");
        Play(game, p, "BRM_013", game.Player2.Hero);
        Check(game.Player2.Hero.Damage == 11 && p.HandZone.Count == 2, "Quick Shot with a nonempty hand");

        game = Start();
        p = game.Player1;
        var alone = (Minion)Play(game, p, "LOE_073");
        Check(!alone.HasTaunt, "Fossilized Devilsaur cannot count itself");
        Summon(p, "CS2_120");
        Check(((Minion)Play(game, p, "LOE_073")).HasTaunt, "another Beast grants Taunt");
        var spinner = Summon(p, "FP1_011");
        Kill(game, spinner);
        Check(p.HandZone.Single().Card.IsRace(Race.BEAST), "original Webspinner deathrattle");
    }

    private static void Buffs()
    {
        var game = Start();
        var p = game.Player1;
        var enemy = Summon(game.Player2, "CS2_182");
        Play(game, p, "GVG_011", enemy);
        Check(enemy.AttackDamage == 1 && enemy.AppliedEnchantments.Any(e => e.Card.AssetId == 2166),
            "Shrinkmeister removes three Attack with its own enchantment");
        var rider = (Minion)Play(game, p, "AT_028");
        Check(rider.AttackDamage == rider.Card.ATK + 4 && rider.AppliedEnchantments.Any(e => e.Card.AssetId == 2859),
            "Rider Combo uses the original enchantment");
        var beast = Summon(p, "CS2_120");
        Play(game, p, "CFM_816", beast);
        Check(beast.AttackDamage == 5 && beast.Health == 6 && beast.AppliedEnchantments.Any(e => e.Card.AssetId == 40640),
            "Virmen Sensei grants +3/+3 with its own enchantment");
        End(game);
        Check(enemy.AttackDamage == 4, "temporary Attack reduction expires");

        game = Start();
        p = game.Player1;
        var taunt = (Minion)Deck(p, "OG_284");
        Play(game, p, "CFM_752");
        Check(taunt.Zone == p.HandZone && taunt.AttackDamage == taunt.Card.ATK + 2 &&
            taunt.Health == taunt.Card.Health + 2, "Stolen Goods draws and buffs a Taunt minion");
        var deckUnit = (Minion)p.DeckZone.First();
        Play(game, p, "CFM_643");
        Check(deckUnit.AttackDamage == 4, "no equipped weapon, no buff");
        Play(game, p, "AT_034");
        Play(game, p, "CFM_643");
        Check(deckUnit.AttackDamage == 6 && taunt.AttackDamage == taunt.Card.ATK + 4,
            "Grapplehammer buffs minions in hand and deck");
    }

    private static void Discard()
    {
        var game = Start(CardClass.WARLOCK);
        var p = game.Player1;
        var knight = (Minion)Play(game, p, "AT_021");
        var first = Add(p, "CS2_120");
        var second = Add(p, "CS2_182");
        Generic.DiscardBlock(p, first);
        Generic.DiscardBlock(p, second);
        game.DeathProcessingAndAuraUpdate();
        Check(knight.AttackDamage == knight.Card.ATK + 4 && knight.Health == knight.Card.Health + 2,
            "Tiny Knight gains +2/+1 per discard");
        Play(game, p, "OG_121");
        Check(first.Zone == p.HandZone && second.Zone == p.HandZone, "Cho'gall returns both discards");
        int mana = p.UsedMana;
        var play = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == first.Id);
        Check(game.Process(play) && p.Hero.Damage == 2 && p.UsedMana == mana, "returned minion costs Health");
    }

    private static void SpellEffects()
    {
        var game = Start(CardClass.MAGE);
        var p = game.Player1;
        var aspirant = (Minion)Play(game, p, "AT_006");
        Check(aspirant[GameTag.SPELLPOWER] == 1, "Aspirant starts with Spell Damage");
        Power(game, game.Player2.Hero);
        Check(aspirant[GameTag.SPELLPOWER] == 2, "Inspire adds Spell Damage");
        Play(game, p, "CFM_039");
        Play(game, p, "CS2_024", game.Player2.Hero);
        Check(game.Player2.Hero.Damage == 8, "Street Trickster adds two more Spell Damage");
        Play(game, p, "AT_007");
        var spell = p.HandZone.Single();
        Check(spell.Cost == Math.Max(0, spell.Card.Cost - 2) && game.Player2.HandZone.Single().Cost ==
            game.Player2.HandZone.Single().Card.Cost, "Spellslinger discounts only the friendly spell");

        game = Start(CardClass.SHAMAN);
        p = game.Player1;
        p.Hero.Damage = 20;
        Play(game, p, "AT_048", p.Hero);
        Check(p.Hero.Damage == 4, "winning Healing Wave restores sixteen");
        ClearDeck(p);
        Deck(p, "CS2_231");
        p.Hero.Damage = 20;
        Play(game, p, "AT_048", p.Hero);
        Check(p.Hero.Damage == 12, "losing Healing Wave restores eight");

        game = Start();
        p = game.Player1;
        var friend = Summon(p, "CS2_120");
        var enemy = Summon(game.Player2, "CS2_120");
        Play(game, p, "AT_063t");
        End(game);
        Check(friend.Damage == 0 && enemy.Damage == 1 && game.Player2.Hero.Damage == 1,
            "Dreadscale damages only enemies, including the hero");
    }

    private static void Choices()
    {
        var game = Start();
        var p = game.Player1;
        Play(game, p, "LOE_006");
        var choice = game.IdEntityDic[p.Choice.Choices.First()];
        Check(choice.HasDeathrattle && game.Process(ChooseTask.Pick(p, choice.Id)) &&
            choice.Cost == Math.Max(0, choice.Card.Cost - 1), "Museum Curator discount");
        Play(game, p, "CFM_940");
        var unit = (Minion)game.IdEntityDic[p.Choice.Choices.First()];
        Check(unit.HasTaunt && game.Process(ChooseTask.Pick(p, unit.Id)) && unit.AttackDamage == unit.Card.ATK + 1 &&
            unit.Health == unit.Card.Health + 2, "I Know a Guy buffs the discovered Taunt minion");
    }

    private static void OtherClass()
    {
        var game = Start(CardClass.ROGUE);
        var p = game.Player1;
        Play(game, p, "KAR_069");
        var shaku = (Minion)Play(game, p, "CFM_781");
        Attack(game, shaku, game.Player2.Hero);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Class != CardClass.ROGUE),
            "CORE generation recipes run from both original Rogue printings");
        Play(game, p, "AT_033");
        Check(p.HandZone.Count == 5 && p.HandZone.Skip(2).All(c => c.Card.Class == CardClass.WARRIOR ||
            c.Card[GameTag.MULTIPLE_CLASSES] != 0), "Burgle adds three opponent-class cards");
    }

    private static void Providers()
    {
        var game = Start(CardClass.HUNTER);
        var p = game.Player1;
        var king = (Minion)Play(game, p, "GVG_046");
        var beast = Summon(p, "CS2_120");
        Check(king.AttackDamage == king.Card.ATK + 1, "King of Beasts counts new Beasts");
        Kill(game, beast);
        Check(king.AttackDamage == king.Card.ATK, "dynamic Beast bonus expires");
        Play(game, p, "AT_061");
        Play(game, p, "CS2_023");
        Check(p.HandZone.Count == 3, "Lock and Load grants one card in addition to two draws");

        game = Start(CardClass.WARLOCK);
        p = game.Player1;
        game.Player2.BaseMana = 3;
        var demon = Summon(p, "CS2_065");
        Play(game, p, "AT_024", demon);
        Check(demon.AttackDamage == 4 && demon.Health == 6 && game.Player2.BaseMana == 3,
            "Demonfuse no longer gives the opponent Mana");
        var dragon = Summon(game.Player2, "EX1_563");
        Play(game, p, "AT_001", dragon);
        Check(dragon.IsDead, "the current spell kills a minion with more than eight Health");
    }
}
