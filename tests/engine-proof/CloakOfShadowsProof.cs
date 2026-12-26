using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CloakOfShadowsProof
{
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);
    private static IPlayable Add(Controller player, string id) => Core2026Proof.Add(player, id);
    private static Minion Summon(Controller player, string id) => Core2026Proof.Summon(player, id);
    private static void Play(Game game, Controller player, string id, ICharacter target = null) => Core2026Proof.Play(game, player, id, target);
    private static void PlayEntity(Game game, Controller player, IPlayable source, ICharacter target = null) => Core2026Proof.PlayEntity(game, player, source, target);
    private static void End(Game game) => Core2026Proof.End(game);
    private static void Kill(Game game, Minion minion) => Core2026Proof.Kill(game, minion);

    private static Game NewGame(bool history)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 31,
            StartPlayer = 1,
            SkipMulligan = true,
            Shuffle = false,
            History = history,
            Logging = false,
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
            foreach (var opening in owner.HandZone.ToArray())
            {
                owner.HandZone.Remove(opening);
                owner.SetasideZone.Add(opening);
            }
            owner.BaseMana = 10;
            owner.UsedMana = 0;
            owner.TemporaryMana = 0;
        }
        return game;
    }

    private static void CheckDefinitions()
    {
        var card = Cards.FromId("DMF_512");
        var enchant = Cards.FromId("DMF_512e");
        Check(card != null && card.AssetId == 61154 && card.Id == "DMF_512", "DMF_512 resolves from DBF 61154");
        Check(card.Implemented && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Cost == 4
            && card.Rarity == Rarity.EPIC && card[GameTag.SPELL_SCHOOL] == 6,
            "DMF_512 is an implemented 4-cost epic Rogue Shadow spell");
        Check(card.Name == "Cloak of Shadows" && card.Text == "Give your hero <b>Stealth</b> until your next turn.",
            "DMF_512 uses the official card name and text");
        Check(WildCatalog.IsConstructed("DMF_512") && CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE)
            && Cards.IsFormatLegal(card, FormatType.FT_WILD),
            "DMF_512 is admitted to Wild Rogue decks");
        Check(enchant != null && enchant.AssetId == 61155 && enchant.Id == "DMF_512e" && enchant.Implemented
            && enchant.Type == CardType.ENCHANTMENT && enchant.Class == CardClass.ROGUE,
            "DMF_512e resolves as an implemented Rogue enchantment");
        Check(enchant.Power?.Enchant != null && enchant.Power.Trigger?.Type == TriggerType.TURN_START
            && !enchant.Power.Trigger.EitherTurn,
            "DMF_512e removes itself at the controller's turn start only");
    }

    private static void OneTurnStealth(bool history)
    {
        var game = NewGame(history);
        var owner = game.Player1;
        var enemy = game.Player2;
        var hero = owner.Hero;
        var enemyHero = enemy.Hero;
        Check(hero.Weapon == null, "no weapon is needed to cast DMF_512");
        Check(!hero.HasStealth && hero[GameTag.STEALTH] == 0, "hero starts without Stealth");

        // Before the cast, hostile targeting and attacks reach the hero normally.
        var enemySpell = Add(enemy, "CS2_029");
        Check(enemySpell.Card.TargetingRequirements(enemy, hero) && enemySpell.Card.GetValidPlayTargets(enemy).Contains(hero),
            "enemy Fireball can target the hero before Cloak of Shadows");
        Check(enemyHero.HeroPower.IsValidPlayTarget(hero), "enemy Fireblast can target the hero before Cloak of Shadows");
        var attacker = Summon(enemy, "CS2_182");
        attacker.IsExhausted = false;
        enemyHero.AttackDamage = 2;
        enemyHero.IsExhausted = false;
        Check(attacker.ValidAttackTargets.Contains(hero) && enemyHero.ValidAttackTargets.Contains(hero),
            "enemy minion and hero can attack the hero before Cloak of Shadows");
        enemyHero.AttackDamage = 0;

        // Cast DMF_512: it has no target requirement and enchants the caster's hero.
        var cloak = Add(owner, "DMF_512");
        Check(owner.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == cloak.Id && t.Target == null),
            "DMF_512 offers a targetless play option");
        PlayEntity(game, owner, cloak);
        Check(cloak.Zone == owner.GraveyardZone && owner.UsedMana == 4, "DMF_512 resolves for 4 mana");
        Check(hero.HasStealth && hero[GameTag.STEALTH] == 1, "hero gains Stealth after DMF_512 resolves");
        Check(!enemyHero.HasStealth && enemyHero[GameTag.STEALTH] == 0, "only the caster's hero gains Stealth");
        var attached = hero.AppliedEnchantments?.Where(e => e.Card.Id == "DMF_512e").ToArray() ?? Array.Empty<Enchantment>();
        Check(attached.Length == 1, "one DMF_512e is attached to the hero");
        var enchantment = attached[0];
        Check(enchantment.Target == hero && enchantment.Controller == owner, "DMF_512e belongs to the caster and targets their hero");
        if (history)
        {
            var changes = game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                .Where(c => c.EntityId == hero.Id && c.Tag == GameTag.STEALTH).ToArray();
            Check(changes.Length > 0 && changes[changes.Length - 1].Value == 1, "history publishes STEALTH=1 on the hero");
            Check(game.PowerHistory.Full.OfType<PowerHistoryFullEntity>().Any(f => f.Entity.Id == enchantment.Id),
                "history creates the DMF_512e entity");
            Check(game.PowerHistory.Full.OfType<PowerHistoryShowEntity>().Any(s => s.Entity.Name == "DMF_512e"),
                "history shows the DMF_512e enchantment");
        }

        // Stealth hides the hero from enemy targeting and attacks immediately.
        Check(!enemySpell.Card.TargetingRequirements(enemy, hero) && !enemySpell.Card.GetValidPlayTargets(enemy).Contains(hero),
            "enemy spell targeting rejects the stealthed hero");
        Check(!enemyHero.HeroPower.IsValidPlayTarget(hero), "enemy hero power targeting rejects the stealthed hero");
        Check(!attacker.ValidAttackTargets.Contains(hero) && !attacker.IsValidAttackTarget(hero)
            && !enemyHero.ValidAttackTargets.Contains(hero) && !enemyHero.IsValidAttackTarget(hero),
            "enemy minion and hero attacks exclude the stealthed hero");

        // The owner can still act. Attacking does not break hero Stealth (unlike minion Stealth).
        hero.AttackDamage = 3;
        hero.IsExhausted = false;
        int enemyHeroDamage = enemyHero.Damage;
        var heroAttack = owner.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == enemyHero.Id);
        Check(heroAttack != null && game.Process(heroAttack), "the stealthed hero can still attack the enemy hero");
        Check(enemyHero.Damage == enemyHeroDamage + 3, "the stealthed hero's attack deals damage");
        Check(hero.HasStealth && hero[GameTag.STEALTH] == 1 && hero.AppliedEnchantments.Any(e => e.Card.Id == "DMF_512e"),
            "hero Stealth survives attacking, unlike minion Stealth");
        Check(!enemySpell.Card.TargetingRequirements(enemy, hero) && !enemyHero.ValidAttackTargets.Contains(hero),
            "the hero stays hidden after attacking");
        hero.AttackDamage = 0;

        hero.Damage = 5;
        Play(game, owner, "CS2_089", hero);
        Check(hero.Damage == 0 && hero.HasStealth && hero[GameTag.STEALTH] == 1,
            "the owner can heal their own stealthed hero");

        var friendly = Summon(owner, "CS2_182");
        friendly.IsExhausted = false;
        enemyHeroDamage = enemyHero.Damage;
        var friendlyAttack = owner.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == friendly.Id && t.Target?.Id == enemyHero.Id);
        Check(friendlyAttack != null && game.Process(friendlyAttack), "a friendly minion can attack while only the hero is stealthed");
        Check(enemyHero.Damage == enemyHeroDamage + 4, "the friendly minion's attack deals damage");

        // Stealth lasts through the rest of the owner's turn and the whole opponent turn.
        End(game);
        Check(game.CurrentPlayer == enemy, "the opponent's turn begins");
        Check(hero.HasStealth && hero[GameTag.STEALTH] == 1 && hero.AppliedEnchantments.Any(e => e.Card.Id == "DMF_512e"),
            "Stealth remains active throughout the opponent's turn");

        var alexstrasza = Add(enemy, "EX1_561");
        var frostShock = Add(enemy, "CS2_037");
        foreach (var (enemyCard, label) in new[] { (enemySpell, "Fireball"), (frostShock, "Frost Shock"), (alexstrasza, "Alexstrasza") })
        {
            Check(!enemyCard.Card.TargetingRequirements(enemy, hero) && !enemyCard.Card.GetValidPlayTargets(enemy).Contains(hero),
                "enemy targeting rules reject the stealthed hero: " + label);
            Check(!enemy.Options().Any(t => t.Source?.Id == enemyCard.Id && t.Target?.Id == hero.Id),
                "enemy options omit the stealthed hero: " + label);
            Check(!game.Process(PlayCardTask.Any(enemy, enemyCard, hero)) && enemyCard.Zone == enemy.HandZone,
                "explicit hostile play is rejected without paying: " + label);
        }
        Check(!enemyHero.HeroPower.IsValidPlayTarget(hero), "enemy hero power still rejects the stealthed hero");
        Check(enemy.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER)
            && !enemy.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == hero.Id),
            "enemy hero power options are offered but omit the stealthed hero");
        int heroDamage = hero.Damage;
        Check(!game.Process(HeroPowerTask.Any(enemy, hero)) && hero.Damage == heroDamage && !enemyHero.HeroPower.IsExhausted,
            "explicit hostile hero power on the stealthed hero is rejected without paying");

        attacker.IsExhausted = false;
        enemyHero.AttackDamage = 2;
        enemyHero.IsExhausted = false;
        heroDamage = hero.Damage;
        Check(attacker.ValidAttackTargets.Contains(friendly) && !attacker.ValidAttackTargets.Contains(hero)
            && enemyHero.ValidAttackTargets.Contains(friendly) && !enemyHero.ValidAttackTargets.Contains(hero),
            "enemy attack targets contain the friendly minion but not the stealthed hero");
        Check(!enemy.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id && t.Target?.Id == hero.Id)
            && !enemy.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == hero.Id),
            "enemy minion and hero attack options omit the stealthed hero");
        Check(!game.Process(MinionAttackTask.Any(enemy, attacker, hero)) && hero.Damage == heroDamage && !attacker.IsExhausted,
            "explicit enemy minion attack on the stealthed hero is rejected");
        Check(!game.Process(HeroAttackTask.Any(enemy, hero)) && hero.Damage == heroDamage && !enemyHero.IsExhausted,
            "explicit enemy hero attack on the stealthed hero is rejected");
        Check(enemySpell.Card.GetValidPlayTargets(enemy).Contains(friendly),
            "enemy Fireball can still target a non-stealthed friendly minion");

        // Stealth does not make the hero immune to non-targeted damage.
        int enemyHeroDamageBeforeAoe = enemyHero.Damage;
        heroDamage = hero.Damage;
        Play(game, enemy, "CS2_062");
        Check(hero.Damage == heroDamage + 3 && enemyHero.Damage == enemyHeroDamageBeforeAoe + 3,
            "Hellfire still damages the stealthed hero and both heroes normally");
        Check(hero.HasStealth && hero[GameTag.STEALTH] == 1, "non-targeted damage leaves Stealth active");

        // The controller's next turn start removes the enchantment and restores targetability.
        End(game);
        Check(game.CurrentPlayer == owner, "the caster's next turn begins");
        Check(!hero.HasStealth && hero[GameTag.STEALTH] == 0, "Stealth expires at the start of the caster's next turn");
        Check(hero.AppliedEnchantments == null || !hero.AppliedEnchantments.Any(e => e.Card.Id == "DMF_512e"),
            "DMF_512e is removed from the hero on expiry");
        if (history)
        {
            var changes = game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                .Where(c => c.EntityId == hero.Id && c.Tag == GameTag.STEALTH).ToArray();
            Check(changes.Length >= 2 && changes[changes.Length - 1].Value == 0, "history publishes STEALTH=0 when Stealth expires");
            Check(game.PowerHistory.Full.OfType<PowerHistoryHideEntity>().Any(h => h.EntityID == enchantment.Id),
                "history hides the expired DMF_512e entity");
        }
        Check(enemySpell.Card.TargetingRequirements(enemy, hero) && enemySpell.Card.GetValidPlayTargets(enemy).Contains(hero),
            "enemy Fireball can target the hero again after expiry");
        Check(enemyHero.HeroPower.IsValidPlayTarget(hero), "enemy Fireblast can target the hero again after expiry");
        Check(attacker.ValidAttackTargets.Contains(hero) && enemyHero.ValidAttackTargets.Contains(hero),
            "enemy minion and hero can attack the hero again after expiry");

        // On the opponent's next turn, actual spells, attacks and hero powers land again.
        End(game);
        Check(game.CurrentPlayer == enemy, "the opponent's next turn begins after expiry");
        Check(enemy.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == enemySpell.Id && t.Target?.Id == hero.Id)
            && enemy.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == hero.Id),
            "enemy options include the hero again after expiry");
        int heroDamageBeforeBurst = hero.Damage;
        PlayEntity(game, enemy, enemySpell, hero);
        Check(hero.Damage == heroDamageBeforeBurst + 6 && enemySpell.Zone == enemy.GraveyardZone,
            "enemy Fireball hits the hero after expiry");

        enemyHero.AttackDamage = 2;
        enemyHero.IsExhausted = false;
        var enemyHeroAttack = enemy.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == hero.Id);
        Check(enemyHeroAttack != null && game.Process(enemyHeroAttack) && hero.Damage == heroDamageBeforeBurst + 8,
            "enemy hero attack is offered and deals damage after expiry");

        var enemyPower = enemy.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == hero.Id);
        Check(enemyPower != null && game.Process(enemyPower) && hero.Damage == heroDamageBeforeBurst + 9,
            "enemy hero power is offered and deals damage after expiry");

        attacker.IsExhausted = false;
        var enemyMinionAttack = enemy.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == attacker.Id && t.Target?.Id == hero.Id);
        Check(enemyMinionAttack != null && game.Process(enemyMinionAttack) && hero.Damage == heroDamageBeforeBurst + 13,
            "enemy minion attack is offered and deals damage after expiry");
        Check(!hero.HasStealth && hero[GameTag.STEALTH] == 0, "the hero remains targetable after expiry");
    }

    private static void CastTwice(bool history)
    {
        var game = NewGame(history);
        var owner = game.Player1;
        var enemy = game.Player2;
        var hero = owner.Hero;
        Check(hero.Weapon == null, "no weapon is needed for a repeated cast");
        var first = Add(owner, "DMF_512");
        var second = Add(owner, "DMF_512");
        PlayEntity(game, owner, first);
        Check(hero.HasStealth && hero[GameTag.STEALTH] == 1, "the first DMF_512 grants hero Stealth");
        var secondPlay = owner.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == second.Id && t.Target == null);
        Check(secondPlay != null && game.Process(secondPlay) && owner.UsedMana == 8, "the second DMF_512 resolves for 4 more mana");
        Check(hero.HasStealth && hero[GameTag.STEALTH] == 1
            && hero.AppliedEnchantments.Count(e => e.Card.Id == "DMF_512e") == 2,
            "two DMF_512e attachments share one visible Stealth state without crashing");
        End(game);
        Check(hero.HasStealth && hero[GameTag.STEALTH] == 1
            && hero.AppliedEnchantments.Count(e => e.Card.Id == "DMF_512e") == 2,
            "both Stealth effects remain through the opponent's turn");
        End(game);
        Check(!hero.HasStealth && hero[GameTag.STEALTH] == 0, "both one-turn Stealth effects expire together");
        Check(hero.AppliedEnchantments == null || !hero.AppliedEnchantments.Any(e => e.Card.Id == "DMF_512e"),
            "both DMF_512e enchantments are removed");
        var enemySpell = Add(enemy, "CS2_029");
        Check(enemySpell.Card.TargetingRequirements(enemy, hero) && enemySpell.Card.GetValidPlayTargets(enemy).Contains(hero),
            "the enemy can target the hero after both copies expire");
        if (history)
        {
            var changes = game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                .Where(c => c.EntityId == hero.Id && c.Tag == GameTag.STEALTH).ToArray();
            Check(changes.Count(c => c.Value == 1) >= 2 && changes.Count(c => c.Value == 0) >= 2,
                "history records both Stealth grants and both removals");
        }
    }

    private static void HeroStealthWithHeroAura(bool history)
    {
        var game = NewGame(history);
        var owner = game.Player1;
        var hero = owner.Hero;
        Play(game, owner, "DMF_512");
        var auraSource = Summon(owner, "CS2_182");
        new Aura(AuraType.HERO, Effects.Immune).Activate(auraSource);
        game.AuraUpdate();
        Check(hero.AuraEffects != null && hero.HasStealth && hero[GameTag.STEALTH] == 1,
            "hero Stealth stays readable alongside another hero aura without touching a minion-only Stealth slot");
        Kill(game, auraSource);
        Check(!hero.IsImmune && hero.HasStealth && hero[GameTag.STEALTH] == 1,
            "removing the unrelated aura leaves the hero's Stealth intact");
        End(game);
        End(game);
        Check(!hero.HasStealth && hero[GameTag.STEALTH] == 0, "hero Stealth still expires with an unrelated hero aura lifecycle");
    }

    internal static void Run()
    {
        CheckDefinitions();
        foreach (bool history in new[] { false, true })
        {
            OneTurnStealth(history);
            CastTwice(history);
            HeroStealthWithHeroAura(history);
        }
        Console.WriteLine("PASS DMF_512 Cloak of Shadows: hero Stealth through opponent turn, expiry at caster's next turn start, hostile spell/hero power/battlecry/attack rejection, own attack keeps hero Stealth, AoE damage, repeated cast, hero aura, history on/off");
    }
}
