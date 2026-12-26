using System;
using System.Linq;
using System.Collections.Generic;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static BlackTempleProof;

internal static class IslandCompletionProof
{
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "complete-isle: " + message);
    private const string Yeti = "CS2_182", Croc = "CS2_120", Gnome = "EX1_029", Wisp = "CS2_231";
    private static bool Is(IPlayable p, string id) => p.Card.IsSameCardAs(Cards.FromId(id));

    [GroupProof("complete-isle")]
    internal static void Run()
    {
        var errors = new List<Exception>();
        void Prove(string id, Action run)
        {
            try { run(); }
            catch (Exception error) { errors.Add(new Exception(id, error)); }
        }
        Prove("catalog", Catalog);
        Prove("VAC_503", Darkmarrow);
        Prove("VAC_941", Darkness);
        Prove("VAC_923", Castle);
        Prove("VAC_449", Carress);
        Prove("WORK_027", Tours);
        Prove("VAC_464", Quest);
        foreach (int n in Enumerable.Range(2, 29).Where(n => n != 13).Append(31))
            Prove("VAC_464t" + n, () => Treasure(n));
        if (errors.Count > 0) throw new AggregateException(errors);
        Console.WriteLine("PASS complete-isle: 6 collectibles, 21 forms, 3 tours, 2 Discovers, 28 treasures and forged weapon");
    }

    private static void Catalog()
    {
        foreach (var (id, dbf) in new[] { ("VAC_503", 105543), ("VAC_923", 106449), ("VAC_941", 107807),
            ("VAC_449", 108964), ("VAC_464", 109463), ("WORK_027", 110796) })
        {
            var card = Cards.FromId(id);
            Check(card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools &&
                WildCatalog.IsConstructed(id) && Cards.IsFormatLegal(card, FormatType.FT_WILD), id + " Wild");
        }
        foreach (string id in new[] { "ONY_005tb5t", "ONY_005tb7e", "ONY_005tb8e", "ONY_005ta5t", "GILA_804e", "ONY_005tb9e",
            "ONY_005tc6e", "GVG_110t", "ETC_109", "GVG_085", "BOT_911", "OG_145", "ETC_321" })
            Check(Cards.FromId(id).Implemented, "loot dependency " + id);
    }

    private static void Answer(Game g, int index)
    {
        var d = g.GetPendingDecisions().Single();
        Check(d.Options.Count == 3 && d.ControllerId == g.Player1.Id, "three choices for owner");
        Check(g.TryAnswer(new DecisionAnswer(d.Id, d.ControllerId, new[] { d.Options[index].OptionId }), out var error), error);
    }

    private static void End(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "turn ends");

    private static void Darkmarrow()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var aura = AddToHand(p, "VAC_503");
        Play(g, aura);
        var summoned = Summon(p, Gnome);
        Play(g, AddToHand(p, Wisp));
        Check(summoned.Zone == p.BoardZone && p.Opponent.Hero.Damage == 0, "only a played Deathrattle");
        VerifyCloneAndSnapshot(g, "Darkmarrow aura", branch =>
        {
            var owner = branch.Player1;
            var played = AddToHand(owner, Gnome);
            Play(branch, played);
            Check(played.Zone == owner.GraveyardZone && owner.Opponent.Hero.Damage == 4, "destroy and double");
        });
        ((Minion)aura).Silence();
        g.DeathProcessingAndAuraUpdate();
        var survivor = AddToHand(p, Gnome);
        Play(g, survivor);
        summoned.Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(survivor.Zone == p.BoardZone && p.Opponent.Hero.Damage == 6, "silence stops both effects");
        var duplicate = NewGame(CardClass.WARLOCK);
        var owner = duplicate.Player1;
        Summon(owner, "VAC_503");
        Summon(owner, "VAC_503");
        Play(duplicate, AddToHand(owner, Gnome));
        Check(owner.Opponent.Hero.Damage == 4, "two base doublers do not stack");
    }

    private static void Darkness()
    {
        var g = NewGame(CardClass.MAGE);
        var c = g.Player1;
        var kept = AddToHand(c, "CS2_057");
        AddToHand(c, Yeti);
        AddToHand(c, "CS2_029");
        var deckKept = Entity.FromCard(c, Cards.FromId("CS2_057"), zone: c.DeckZone);
        int size = c.DeckZone.Count;
        Play(g, AddToHand(c, "VAC_941"));
        Check(c.Hero.HeroPower.Card.AssetId == 300 && c.Hero.HeroPower.Cost == 1, "discounted Life Tap");
        Check(c.HandZone.Count == 3 && c.DeckZone.Count == size && kept.Cost == kept.Card.Cost &&
            deckKept.Cost == deckKept.Card.Cost, "retain originals and sizes");
        foreach (var p in c.HandZone.Concat(c.DeckZone).Where(p => p != kept && p != deckKept))
            Check(CardClassRules.IsClassCard(p.Card, CardClass.WARLOCK) && p.Card.Implemented &&
                p.Cost == Math.Max(0, p.Card.Cost - 1), "replacement " + p.Card.Id + " cost " + p.Cost);
        VerifyCloneAndSnapshot(g, "replacements", branch =>
        {
            var owner = branch.Player1;
            int spent = owner.UsedMana;
            Check(branch.Process(HeroPowerTask.Any(owner)) && owner.UsedMana == spent + 1 &&
                owner.Hero.Damage == 2 && owner.HandZone.Count == 4, "Life Tap resolves");
        });
    }

    private static void Castle()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var friend = Summon(p, Croc);
        var body = (Minion)AddToHand(p, "VAC_923");
        Play(g, body);
        Summon(p, Wisp);
        Play(g, AddToHand(p, "CS2_092"), body);
        int slot = body.ZonePosition;
        var target = Summon(p.Opponent, Yeti);
        var next = Summon(p.Opponent, Croc);
        Check(g.Process(MinionAttackTask.Any(p, body, target)), "Rush attack");
        var loc = p.BoardZone.GetLocations().Single();
        Check(Is(loc, "VAC_923t") && loc.ZonePosition == slot && loc.Durability == 8 &&
            !LocationRules.CanActivate(p, loc, next) && LocationRules.CanActivate(p, loc, friend), $"slot {loc.ZonePosition}/{slot}, durability {loc.Durability}, legal {LocationRules.CanActivate(p, loc, friend)}");
        var fork = g.CloneExact(history: true);
        var copied = (BoardObject)Generic.Copy(fork.Player1, fork.Player1.Hero, fork.IdEntityDic[loc.Id], Zone.PLAY);
        Check(copied.Durability == 8 && copied[GameTag.TAG_SCRIPT_DATA_NUM_1] == 7, "copy keeps scaled attack and durability");
        Check(LocationRules.Activate(fork.Player1, copied, fork.IdEntityDic[friend.Id]), "activate scaled location copy");
        VerifyCloneAndSnapshot(fork, "direct activation while another location remains");
        int summons = g.HistoryFacts.Query.Summons().Count();
        VerifyCloneAndSnapshot(g, "location", branch =>
        {
            var owner = branch.Player1;
            var task = owner.Options().OfType<ActivateLocationTask>().Single(a => a.ActionTarget.Id == friend.Id);
            Check(branch.Process(task), "activate");
            var ally = (Minion)branch.IdEntityDic[friend.Id];
            var back = owner.BoardZone.Interactable.Single(m => Is(m, "VAC_923"));
            Check(branch.HistoryFacts.Query.Summons().Count() == summons, "transformation is not a summon");
            Check(ally.AttackDamage == 9 && ally.IsRush && back.ZonePosition == slot && back.Health == 7
                && back.AttackDamage == 7 && back.IsRush, "buff and transform back");
        });
        var delayed = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        End(delayed); End(delayed);
        var d = delayed.Player1;
        var waiting = d.BoardZone.Interactable.Single(m => Is(m, "VAC_923"));
        Check(delayed.Process(MinionAttackTask.Any(d, waiting, d.Opponent.Hero)), "delayed attack");
        Check(!d.Options().OfType<ActivateLocationTask>().Any(), "one turn still on cooldown");
        End(delayed); End(delayed);
        Check(d.Options().OfType<ActivateLocationTask>().Any(), "cooldown progressed in minion form");
        var returned = p.BoardZone.Interactable.Single(m => Is(m, "VAC_923"));
        Check(g.Process(MinionAttackTask.Any(p, returned, next)), "second Rush");
        loc = p.BoardZone.GetLocations().Single();
        Check(loc.Durability == 5 && !LocationRules.CanActivate(p, loc, friend), "closed after second attack");
        VerifyCloneAndSnapshot(g, "closed after second attack");
        End(g); End(g);
        Check(!LocationRules.CanActivate(p, loc, friend), "normal location cooldown skips one owner turn");
        End(g); End(g);
        Check(LocationRules.CanActivate(p, loc, friend), "opens on second owner turn");
        loc[GameTag.DAMAGE] = loc[GameTag.HEALTH] - 1;
        Check(g.Process(p.Options().OfType<ActivateLocationTask>().First()) && loc.Zone == p.GraveyardZone &&
            !p.BoardZone.AnyInteractable(m => Is(m, "VAC_923")), "last charge leaves no zero-health body");
    }

    private static void Carress()
    {
        string[] spells = { "", "CS2_023", "CS2_029", "CS2_024", "EX1_169", "CS2_089", "DS1_233", "BT_035" };
        for (int first = 1, index = 0; first <= 6; first++)
        for (int second = first + 1; second <= 7; second++, index++)
        {
            var g = NewGame(CardClass.SHAMAN);
            var p = g.Player1;
            var star = AddToHand(p, "VAC_449");
            void Cast(int n)
            {
                p.UsedMana = 0;
                Play(g, AddToHand(p, spells[n]), n is 2 or 3 ? p.Opponent.Hero : n == 5 ? p.Hero : null);
            }
            p.Hero.Damage = 12;
            Cast(second);
            if (index == 0)
            {
                Cast(second);
                Play(g, AddToHand(p, "GAME_005"));
                Check(Is(star, "VAC_449") && star[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "same school does not count");
                End(g); End(g);
                VerifyCloneAndSnapshot(g, "one school", branch =>
                {
                    var hero = branch.Player1;
                    hero.UsedMana = 0;
                    Play(branch, AddToHand(hero, "CS2_023"));
                    Check(Is(branch.IdEntityDic[star.Id], "VAC_449t"), "same transformation on resume");
                });
                var copy = Generic.Copy(p, p.Hero, star, Zone.HAND);
                Check(copy.Id != star.Id && Is(copy, "VAC_449t"), "copy keeps completed battlecry");
                Play(g, copy);
                Check(p.Opponent.Hero.Damage == 18 && p.HandZone.Count == 6, "copy resolves both schools");
                continue;
            }
            Cast(first);
            string id = index == 0 ? "VAC_449t" : "VAC_449t" + index;
            Check(Is(star, id) && star.Card.Implemented, "transformation " + id + " got " + star.Card.Id);
            for (int j = 0; j < 5; j++) Summon(p.Opponent, Yeti);
            int before = p.HandZone.Count, damage = p.Opponent.Hero.Damage;
            p.Hero.Damage = 12;
            p.UsedMana = 0;
            Play(g, star);
            var live = p.Opponent.BoardZone.Interactable.ToArray();
            bool Has(int n) => n == first || n == second;
            Check(p.HandZone.Count == before - 1 + (Has(1) ? 2 : 0) && p.Opponent.Hero.Damage == damage + (Has(2) ? 6 : 0)
                && live.Count(m => m.IsFrozen) == (Has(3) ? 3 : 0) && ((Minion)star).HasTaunt == Has(4)
                && ((Minion)star).Health == (Has(4) ? 5 : 3) && p.Hero.Damage == (Has(5) ? 6 : 12)
                && live.Length == (Has(6) ? 3 : 5) && live.All(m => m.Damage == (Has(7) ? 2 : 0)), id + " paired effects");
        }
    }

    private static void Tours()
    {
        int[][] dbfs =
        {
            new[] {629,587,1004,859,476,86,196,1100,147,75,220,1366,60070,756,457,64,841,766,77,906,1363},
            new[] {777,890,8,1721,36,1080,594,1186,920,374,192,365,993,1141,95,630,420,810,60071},
            new[] {315,662,1174,742,904,505,864,51,974,804,338,559,32,545,239,1171,352,1144,1087}
        };
        for (int i = 0; i < 3; i++)
        {
            var g = NewGame(CardClass.ROGUE);
            var c = g.Player1;
            Play(g, AddToHand(c, "WORK_027"));
            Check(c.HandZone.Count == 0 && g.GetPendingDecisions().Single().Options.Select(o =>
                g.IdEntityDic[o.EntityId].Card.AssetId).SequenceEqual(new[] {110820,110821,110822}), "choose before generation");
            VerifyCloneAndSnapshot(g, "tour " + i, branch => Answer(branch, i));
            Check(c.HandZone.Count == 2 && c.HandZone.All(p => p.Card.Implemented && dbfs[i].Contains(p.Card.AssetId)),
                "only chosen pool " + i);
            foreach (int dbf in dbfs[i])
                Check(Cards.All.Any(card => card.AssetId == dbf && card.Implemented), "tour dependency " + dbf);
        }
    }

    private static void Quest()
    {
        var g = NewGame(CardClass.ROGUE);
        var c = g.Player1;
        Play(g, AddToHand(c, "VAC_464"));
        Play(g, AddToHand(c, "VAC_464"));
        Play(g, AddToHand(c, Wisp));
        Play(g, AddToHand(c, "CS2_075"));
        var quest = c.SecretZone.ModernQuests.Single();
        Check(quest.QuestProgress == 0, "Neutral and own class ignored");
        Play(g, AddToHand(c, "EX1_169"));
        Play(g, AddToHand(c, "EX1_169"));
        Check(quest.QuestProgress == 2 && c.Choice == null, "two other-class plays");
        End(g); End(g);
        VerifyCloneAndSnapshot(g, "sidequest progress", branch =>
            Play(branch, AddToHand(branch.Player1, "EX1_169")));
        Check(quest.Zone == c.GraveyardZone && c.SecretZone.ModernQuests.Count == 0, "complete once");
        for (int i = 0; i < 2; i++)
        {
            var options = g.GetPendingDecisions().Single().Options.Select(o => g.IdEntityDic[o.EntityId].Card).ToArray();
            Check(options.Distinct().Count() == 3 && options.All(card => card.Implemented &&
                card.Id.StartsWith("VAC_464t", StringComparison.Ordinal)), "three loot choices");
            VerifyCloneAndSnapshot(g, "loot " + i, branch => Answer(branch, 2 - i));
            Check(c.HandZone.Any(p => p.Card.IsSameCardAs(options[2 - i])), "picked reward delivered");
        }
        Check(c.Choice == null && c.HandZone.Count == 3 && g.HistoryFacts.Query.Discoveries().Count() == 2, "two recorded rewards");
    }

    private static void Treasure(int n)
    {
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var other = p.Opponent;
        var card = AddToHand(p, "VAC_464t" + (n == 31 ? 29 : n));
        Check(card.Card.Implemented, "treasure implemented");
        Minion Enemy(string id = Yeti) => Summon(other, id);
        Minion[] Board() => p.BoardZone.Interactable.ToArray();
        void Use(ICharacter target = null) => Play(g, card, target);
        void Strike(ICharacter target) => Check(g.Process(HeroAttackTask.Any(p, target)), "weapon attack");
        switch (n)
        {
            case 2:
                var victim = Enemy();
                Use(victim);
                Check(victim.Zone == other.GraveyardZone, "destroy");
                break;
            case 3:
                var guard = Summon(p, Croc);
                Use(guard);
                Check(guard.HasTaunt && guard.Health == 7 && guard.AttackDamage == 6, "mutate");
                break;
            case 4:
                var gnome = Enemy(Gnome);
                Use();
                Strike(gnome);
                Check(gnome.Zone == other.GraveyardZone && p.Hero.Damage == 2, "silence before death");
                break;
            case 5:
                Use();
                Check(other.Hero.Damage == 8 && other.Hero.IsFrozen, "freeze hero");
                break;
            case 6:
                var prey = Enemy(Croc);
                Use(prey);
                Check(prey.Zone == other.GraveyardZone && Board().Count(m => m.IsRush && Is(m, "ONY_005ta5t")) == 3, "six hounds, three strikes");
                break;
            case 7:
                var original = Enemy(Gnome);
                Use(original);
                var holy = Board().Single();
                Check(holy.Health == 10 && holy.AttackDamage == 10 && holy.HasDeathrattle && Is(holy, Gnome)
                    && p.Hero.Damage == 0 && original.Zone == other.GraveyardZone, "clean 10/10 copy");
                break;
            case 8:
                var food = Enemy();
                food.Damage = 2;
                Use(food);
                Check(food.Zone == other.GraveyardZone && Board().Single().AttackDamage == 7 && Board().Single().Health == 6,
                    "eat current stats");
                break;
            case 9:
                Use();
                Check(p.HandZone.Count == 2 && p.Hero.Armor == 4, "draw and armor");
                break;
            case 10:
                var held = AddToHand(other, Yeti);
                Use();
                var spy = p.HandZone.Single();
                Check(spy.Id != held.Id && Is(spy, Yeti) && spy.Cost == 1 && held.Cost == 4, "independent discounted copy");
                break;
            case 11:
                Play(g, AddToHand(p, "EX1_169"));
                Use();
                Check(Board().Single().Health == 2, "counts earlier spells");
                Play(g, AddToHand(p, "EX1_169"));
                Check(Board().Single().Health == 3 && Board().Single().AttackDamage == 3, "updates after another spell");
                break;
            case 12:
                Summon(p, Croc);
                Enemy();
                Use();
                Check(Board().Single().Card.Cost == 5 && other.BoardZone.Interactable.Single().Card.Cost == 7, "both sides evolve");
                break;
            case 14:
                var big = Enemy();
                Use();
                Strike(big);
                Check(big.Zone == other.GraveyardZone && !p.Hero.IsImmune && p.Hero.Damage == 0, "poison and temporary immunity");
                break;
            case 15:
                var knife = Summon(p, Croc);
                Use(knife);
                Check(knife.HasWindfury && knife.IsRush && knife.HasDivineShield && knife.HasTaunt && knife.HasStealth
                    && knife.Poisonous && knife.HasLifeSteal, "all seven keywords");
                break;
            case 16:
                Summon(p, Croc);
                Enemy(Gnome);
                Enemy();
                Use();
                Check(!other.BoardZone.AnyInteractable() && p.Hero.Damage == 0 && Board().Length == 1, "enemy silence and destroy");
                break;
            case 17:
                Use();
                Check(Board().Length == 3 && Board().All(m => Is(m, "ONY_005tb5t") && m.IsRush && m.Poisonous && m[GameTag.REBORN] == 1), "snakes");
                Board()[0].Destroy();
                g.DeathProcessingAndAuraUpdate();
                Check(Board().Length == 3 && Board().Count(m => m[GameTag.REBORN] == 1) == 2, "reborn once");
                break;
            case 18:
                var jar = Summon(p, Croc);
                Use();
                jar.Destroy();
                g.DeathProcessingAndAuraUpdate();
                Check(Board().Single().Card.Rarity == Rarity.LEGENDARY, "legendary deathrattle");
                break;
            case 19:
                var reflection = Enemy(Yeti);
                reflection.Damage = 2;
                Use(reflection);
                Check(Board().Length == 7 && Board().All(m => m.Health == 1 && m.AttackDamage == 1 && Is(m, Yeti)), "seven small copies");
                break;
            case 20:
                var split = Summon(p, Croc);
                Use(split);
                Check(Board().Length == 3 && Board().All(m => m.Health == 5 && m.AttackDamage == 4), "buff before copy");
                break;
            case 21:
                Use();
                Check(Board().Length == 7 && Board().All(m => Is(m, "GVG_110t")), "seven bots");
                Board()[0].Destroy();
                g.DeathProcessingAndAuraUpdate();
                Check(other.Hero.Damage is >= 1 and <= 4, "bot explodes");
                break;
            case 22:
                Use();
                Board().Single().Destroy();
                g.DeathProcessingAndAuraUpdate();
                Check(Board().Single().Id != card.Id && Is(Board().Single(), "VAC_464t22"), "resummon");
                break;
            case 23:
                Use();
                Check(other.Hero.Damage == 24, "three hits");
                break;
            case 24:
                for (int i = 0; i < 4; i++)
                {
                    Summon(i % 2 == 0 ? p : other, Croc).Destroy();
                    g.DeathProcessingAndAuraUpdate();
                }
                Check(card.Cost == 10, "both players' deaths");
                var doomed = Enemy();
                Use();
                Check(other.Hero.Damage == 7 && doomed.Zone == other.GraveyardZone, "all enemies");
                break;
            case 25:
                Use();
                Check(Board().Length == 7 && Board().All(m => new[] { "ETC_109", "GVG_085", "BOT_911", "OG_145", "ETC_321" }
                    .Any(id => Is(m, id))), "annoyances");
                break;
            case 26:
                Use();
                End(g);
                Check(Board().Length == 2, "end turn copy");
                End(g);
                Check(Board().Length == 2, "opposing turn ignored");
                break;
            case 27:
                var opponent = Enemy(Croc);
                Use();
                Check(g.Process(MinionAttackTask.Any(p, (Minion)card, opponent)) &&
                    Board().Single().Health == 8 && Board().Single().AttackDamage == 8, "surviving attack transforms");
                break;
            case 28:
                p.Hero.Damage = 8;
                var soul = Enemy();
                soul.Damage = 1;
                Use(soul);
                Check(soul.Zone == other.GraveyardZone && p.Hero.Damage == 4, "heal remaining health");
                break;
            case 29:
                Use();
                Strike(other.Hero);
                Check(other.Hero.Damage == 2 && p.Hero.Weapon.Durability == 1, "blade alone");
                break;
            case 30:
                var armed = Summon(p, Croc);
                Use(armed);
                Check(armed.AttackDamage == 5 && armed.Health == 6, "hilt alone");
                break;
            case 31:
                var reverse = NewGame(CardClass.ROGUE).Player1;
                AddToHand(reverse, "VAC_464t30");
                AddToHand(reverse, "VAC_464t29");
                Check(Is(reverse.HandZone.Single(), "VAC_464t31"), "reverse assembly");
                VerifyCloneAndSnapshot(g, "blade held", branch => AddToHand(branch.Player1, "VAC_464t30"));
                card = p.HandZone.Single();
                Check(Is(card, "VAC_464t31"), "combine halves");
                var bystander = Enemy();
                Use();
                Strike(other.Hero);
                Check(other.Hero.Damage == 8 && bystander.Damage == 4, "forged weapon cleave");
                End(g); End(g);
                p.Hero.Weapon.Damage = 3;
                Strike(other.Hero);
                Check(other.Hero.Damage == 16 && bystander.Zone == other.GraveyardZone && p.Hero.Weapon == null, "final cleave");
                break;
        }
        if (n is 11 or 15 or 19 or 20 or 26 or 31) VerifyCloneAndSnapshot(g, "loot " + n);
    }
}
