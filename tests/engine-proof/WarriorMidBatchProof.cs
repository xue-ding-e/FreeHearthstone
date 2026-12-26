using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// Warrior / Demon Hunter mid-set batch:
//   TTN_811  首席管理官奥丁              — Battlecry: for the rest of the game, after your hero gains Armor, they gain that much Attack this turn.
//   SW_037   怒缚蛮兵                    — Taunt. Costs (1) less for each card drawn this turn.
//   YOG_401  时间咒符                    — Sigil: at the start of your next turn, draw 3 additional cards.
//   MAW_014  公诉人梅尔特拉尼克斯        — Battlecry: your opponent can only play their left- and right-most cards on their next turn.
internal static class WarriorMidBatchProof
{
    private const string Odyn = "TTN_811";
    private const string OdynAura = "TTN_811e";
    private const string OdynAttack = "TTN_811e1";
    private const string Brute = "SW_037";
    private const string Sigil = "YOG_401";
    private const string Meltranix = "MAW_014";
    private const string MeltranixAura = "MAW_014e2";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "warrior-mid-batch: " + message);

    private static Game NewGame(string[] p1Deck = null, string[] p2Deck = null, string[] p1Hand = null,
        string[] p2Hand = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.WARRIOR, CardClass p2Class = CardClass.DEMONHUNTER, int seed = 31,
        bool openingDraws = false)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_120", 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            // Fixtures pin the staged hands exactly; the opening-draw case below opts back into the normal 3/4 deal.
            Player1SkipOpeningDraws = !openingDraws,
            Player2SkipOpeningDraws = !openingDraws,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = p1Hand,
            Player2StartingHand = p2Hand,
            Player1StartingBoard = p1Board,
            Player2StartingBoard = p2Board
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static IPlayable PlayToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
    }

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10)
    {
        GiveMana(c, mana);
        var task = c.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null || t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "play card accepted: " + card.Card.Id);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static void Attack(Game game, Controller c, Minion attacker, ICharacter target) =>
        Check(game.Process(MinionAttackTask.Any(c, attacker, target)), "attack accepted: " + attacker.Card.Id);

    private static bool HasPlayOption(Controller c, IPlayable card) =>
        c.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id);

    private static bool HasTask(Controller c, PlayerTaskType type) => c.Options().Any(t => t.PlayerTaskType == type);

    // "0" = allowed, "1" = blocked, one character per hand slot from left to right.
    private static string HandLockMask(Controller c) =>
        string.Concat(c.HandZone.Select(card => card[GameTag.CANT_PLAY] == 0 ? '0' : '1'));

    private static int CountAura(Controller c, string auraId) =>
        c.AppliedEnchantments?.Count(e => e.Card.Id == auraId) ?? 0;

    [GroupProof("warrior-mid-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration");
        RunCase(OdynArmorGainAndExpiry, "TTN_811 armor gain, weapon, attack and end-of-turn expiry");
        RunCase(OdynNonStacking, "TTN_811 non-stacking (second Odyn and Brann Bronzebeard)");
        RunCase(OdynScopeAndPersistence, "TTN_811 opponent scope, silence/death persistence");
        RunCase(OdynCloneAndSnapshot, "TTN_811 snapshot and clone");
        RunCase(IreboundCostFollowsDraws, "SW_037 draws, cost, turn reset and charged mana");
        RunCase(IreboundEdges, "SW_037 overdraw, zero floor and multi-draw spell");
        RunCase(IreboundCloneAndSnapshot, "SW_037 snapshot and clone");
        RunCase(SigilNextOwnTurnDraws, "YOG_401 one-shot 3 extra draws before the normal draw");
        RunCase(SigilStackingAndOverflow, "YOG_401 stacking, hand overflow and fatigue");
        RunCase(SigilCastDuringOpponentTurn, "YOG_401 cast during the opponent's turn");
        RunCase(SigilCloneAndSnapshot, "YOG_401 snapshot and clone");
        RunCase(MeltranixEdgesAndExpiry, "MAW_014 left/right restriction, shifts, non-hand actions and expiry");
        RunCase(MeltranixSmallHandsAndGeneratedCards, "MAW_014 small hands, added cards and non-play hand exits");
        RunCase(MeltranixReapplyAndCopy, "MAW_014 repeated Battlecries and independent expiry");
        RunCase(MeltranixCloneAndSnapshot, "MAW_014 snapshot and clone");
        Console.WriteLine("PASS warrior-mid-batch: TTN_811 SW_037 YOG_401 MAW_014 registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("warrior-mid-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        Card odyn = Cards.FromId(Odyn);
        Check(odyn != null && odyn.AssetId == 97061 && odyn.Id == Odyn && odyn.Name == "Odyn, Prime Designate",
            "TTN_811 dbf 97061 and official identity");
        Check(odyn.Type == CardType.MINION && odyn.Class == CardClass.WARRIOR && odyn.Rarity == Rarity.LEGENDARY
            && odyn.Cost == 8 && odyn.ATK == 8 && odyn.Health == 8 && (int)odyn.Set == 1858
            && odyn.Collectible && odyn[GameTag.ELITE] == 1 && odyn[GameTag.BATTLECRY] == 1 && odyn.Races.Count == 0,
            "TTN_811 Warrior legendary 8-mana 8/8 minion, TITANS, Battlecry, no minion type");
        Check(odyn.Implemented && odyn.ExcludeFromLegacyRandomPools && odyn.Power?.PowerTask != null,
            "TTN_811 implemented with its Battlecry outside legacy random pools");
        Check(WildCatalog.IsConstructed(Odyn) && !OfflinePoolPolicy.Load().IsStandard(odyn)
            && Cards.IsFormatLegal(odyn, FormatType.FT_WILD), "TTN_811 Wild-constructed, not Standard");

        Card aura = Cards.FromId(OdynAura);
        Check(aura != null && aura.AssetId == 100872 && aura.Name == "Impenetrable" && aura.Type == CardType.ENCHANTMENT
            && aura.Class == CardClass.WARRIOR && (int)aura.Set == 1858 && !aura.Collectible
            && aura.Rarity == Rarity.INVALID && aura.Races.Count == 0 && aura.Text == ""
            && aura[GameTag.TAG_ONE_TURN_EFFECT] == 0,
            "TTN_811e 牢不可破 is the Warrior TITANS enchantment");
        Check(aura.Implemented && aura.Power?.Trigger?.Type == TriggerType.ARMOR
            && aura.Power.Trigger.TriggerSource == TriggerSource.HERO && aura.Power.Trigger.FastExecution
            && !WildCatalog.IsConstructed(OdynAura), "TTN_811e listens to the controller's hero Armor gains");

        Card attack = Cards.FromId(OdynAttack);
        Check(attack != null && attack.AssetId == 103828 && attack.Name == "The Best Offense..."
            && attack.Type == CardType.ENCHANTMENT && attack.Class == CardClass.WARRIOR && (int)attack.Set == 1858
            && !attack.Collectible && attack.Text == "Increased Attack this turn."
            && attack[GameTag.TAG_ONE_TURN_EFFECT] == 1 && attack[GameTag.ENCHANTMENT_BIRTH_VISUAL] == 1,
            "TTN_811e1 最好的进攻…… is the one-turn Attack enchantment");
        Check(attack.Implemented && attack.Power?.Enchant != null && attack.Power.Enchant.IsOneTurnEffect
            && attack.Power.Enchant.UseScriptTag, "TTN_811e1 adds the scripted Armor amount as one-turn Attack");

        Card brute = Cards.FromId(Brute);
        Check(brute != null && brute.AssetId == 64373 && brute.Id == Brute && brute.Name == "Irebound Brute",
            "SW_037 dbf 64373 and official identity");
        Check(brute.Type == CardType.MINION && brute.Class == CardClass.DEMONHUNTER && brute.Rarity == Rarity.COMMON
            && brute.Cost == 7 && brute.ATK == 6 && brute.Health == 7 && (int)brute.Set == 1578 && brute.Collectible
            && brute.Taunt && brute[GameTag.TAUNT] == 1 && brute[GameTag.BATTLECRY] == 0
            && brute.IsRace(Race.DEMON) && brute.Races.Count == 1,
            "SW_037 Demon Hunter common 7-mana 6/7 Demon with Taunt, STORMWIND");
        Check(brute.Implemented && brute.ExcludeFromLegacyRandomPools && brute.ConsumesHistory
            && brute.Power?.Aura is AdaptiveCostEffect && brute.Power.PowerTask == null
            && !WildCatalog.IsConstructed(OdynAura), "SW_037 implemented with its adaptive draw-cost aura");
        Check(WildCatalog.IsConstructed(Brute) && !OfflinePoolPolicy.Load().IsStandard(brute)
            && Cards.IsFormatLegal(brute, FormatType.FT_WILD), "SW_037 Wild-constructed, not Standard");

        Card sigil = Cards.FromId(Sigil);
        Check(sigil != null && sigil.AssetId == 101660 && sigil.Id == Sigil && sigil.Name == "Sigil of Time",
            "YOG_401 dbf 101660 and official identity");
        Check(sigil.Type == CardType.SPELL && sigil.Class == CardClass.DEMONHUNTER && sigil.Rarity == Rarity.COMMON
            && sigil.Cost == 3 && (int)sigil.Set == 1858 && sigil.Collectible
            && sigil[GameTag.SPELL_SCHOOL] == 7 && sigil[SigilRules.Sigil] == 1 && sigil.Races.Count == 0,
            "YOG_401 Demon Hunter common 3-mana Fel Sigil spell, TITANS");
        Check(sigil.Implemented && sigil.ExcludeFromLegacyRandomPools && sigil.Power?.PowerTask == null
            && sigil.Power?.Trigger is { Type: TriggerType.TURN_START, RemoveAfterTriggered: true }
            && sigil.Power.Trigger.SingleTask is DrawTask,
            "YOG_401 implemented as a one-shot start-of-next-own-turn draw trigger");
        Check(WildCatalog.IsConstructed(Sigil) && !OfflinePoolPolicy.Load().IsStandard(sigil)
            && Cards.IsFormatLegal(sigil, FormatType.FT_WILD), "YOG_401 Wild-constructed, not Standard");

        Card maw = Cards.FromId(Meltranix);
        Check(maw != null && maw.AssetId == 79598 && maw.Id == Meltranix && maw.Name == "Prosecutor Mel'tranix",
            "MAW_014 dbf 79598 and official identity");
        Check(maw.Type == CardType.MINION && maw.Class == CardClass.DEMONHUNTER && maw.Rarity == Rarity.LEGENDARY
            && maw.Cost == 4 && maw.ATK == 2 && maw.Health == 6 && (int)maw.Set == 1691 && maw.Collectible
            && maw[GameTag.ELITE] == 1 && maw[GameTag.BATTLECRY] == 1
            && maw.IsRace(Race.DEMON) && maw.Races.Count == 1,
            "MAW_014 Demon Hunter legendary 4-mana 2/6 Demon minion, REVENDRETH, Battlecry");
        Check(maw.Implemented && maw.ExcludeFromLegacyRandomPools && maw.Power?.PowerTask != null
            && WildCatalog.IsConstructed(Meltranix) && !OfflinePoolPolicy.Load().IsStandard(maw)
            && Cards.IsFormatLegal(maw, FormatType.FT_WILD), "MAW_014 implemented, Wild-constructed, not Standard");

        Card mawAura = Cards.FromId(MeltranixAura);
        Check(mawAura != null && mawAura.AssetId == 86230 && mawAura.Name == "Literally Unplayable"
            && mawAura.Type == CardType.ENCHANTMENT && mawAura.Class == CardClass.DEMONHUNTER
            && (int)mawAura.Set == 1691 && !mawAura.Collectible && mawAura.Rarity == Rarity.INVALID
            && mawAura[GameTag.AURA] == 1 && mawAura.Races.Count == 0
            && mawAura.Text == "You can only play the left and right-most cards in your hand.",
            "MAW_014e2 真·无法使用 is the opponent hand-lock aura");
        Check(mawAura.Implemented && mawAura.Power?.Trigger?.Type == TriggerType.TURN_END
            && !WildCatalog.IsConstructed(MeltranixAura), "MAW_014e2 expires on the affected player's turn end");
    }

    // ------------------------------------------------------------------ TTN_811 首席管理官奥丁

    private static void OdynArmorGainAndExpiry()
    {
        var game = NewGame(p1Hand: new[] { Odyn, "EX1_606", "EX1_606", "CS2_106" }, p2Hand: new[] { "CS2_120" },
            p1Deck: Repeat("CS2_120", 10), p2Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        var p2 = game.Player2;

        // Armor gained before 奥丁 is played never becomes Attack.
        p1.Hero.GainArmor(p1.Hero.HeroPower, 3);
        Check(p1.Hero.Armor == 3 && p1.Hero.AttackDamage == 0
            && !(p1.Hero.AppliedEnchantments?.Any(e => e.Card.Id == OdynAttack) ?? false),
            "Armor gained before Odyn grants no Attack");

        PlayCard(game, p1, InHand(p1, Odyn));
        var odynMinion = p1.BoardZone.Single(m => m.Card.Id == Odyn);
        Check(odynMinion.AttackDamage == 8 && odynMinion.Health == 8 && odynMinion.Damage == 0,
            "Odyn enters as an undamaged 8/8");
        Check(CountAura(p1, OdynAura) == 1 && p1.AppliedEnchantments.Single(e => e.Card.Id == OdynAura).Controller == p1
            && CountAura(p2, OdynAura) == 0, "Odyn installs one player aura on the controller only");
        Check(p1.Hero.Armor == 3 && p1.Hero.AttackDamage == 0, "existing Armor is not converted retroactively");

        // Shield Block: gain 5 Armor and draw 1 -> hero gains 5 Attack this turn.
        PlayCard(game, p1, InHand(p1, "EX1_606"));
        Check(p1.Hero.Armor == 8 && p1.Hero.AttackDamage == 5 && p1.Hero[GameTag.ATK] == 5,
            "Shield Block's 5 Armor grants 5 hero Attack: armor=" + p1.Hero.Armor + " atk=" + p1.Hero.AttackDamage);
        Check(p1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 1
            && game.OneTurnEffectEnchantments.Any(e => e.Card.Id == OdynAttack),
            "each Armor gain creates its own one-turn TTN_811e1 enchantment");

        // Hero Power Armor Up!: +2 Armor -> another +2 Attack, cumulative.
        Check(game.Process(HeroPowerTask.Any(p1)), "Armor Up accepted");
        Check(p1.Hero.Armor == 10 && p1.Hero.AttackDamage == 7
            && p1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 2,
            "hero power's 2 Armor adds 2 more Attack on top: armor=" + p1.Hero.Armor + " atk=" + p1.Hero.AttackDamage);

        // A weapon adds to the hero's Attack; the temporary Odyn Attack sits on top of it.
        PlayCard(game, p1, InHand(p1, "CS2_106"));
        Check(p1.Hero.Weapon?.Card.Id == "CS2_106" && p1.Hero.AttackDamage == 10,
            "Fiery War Axe 3 + temporary 7 = 10 Attack: " + p1.Hero.AttackDamage);
        int healthBefore = p2.Hero.Health;
        Check(game.Process(HeroAttackTask.Any(p1, p2.Hero)), "boosted hero attack accepted");
        Check(p2.Hero.Health == healthBefore - 10 && p1.Hero.IsExhausted,
            "the attack deals the boosted 10 damage: " + (healthBefore - p2.Hero.Health));

        // Armor gained after attacking still adds Attack for this turn (already-exhausted hero just keeps the value).
        GiveMana(p1, 10);
        PlayCard(game, p1, InHand(p1, "EX1_606"));
        Check(p1.Hero.Armor == 15 && p1.Hero.AttackDamage == 15,
            "later Armor gain adds Attack again after attacking: armor=" + p1.Hero.Armor + " atk=" + p1.Hero.AttackDamage);

        // Opponent's Armor gain is unrelated: it gives the opponent no Attack and does not touch our hero.
        int ourAtk = p1.Hero.AttackDamage;
        p2.Hero.GainArmor(p2.Hero.HeroPower, 4);
        Check(p2.Hero.Armor == 4 && p2.Hero.AttackDamage == 0 && p1.Hero.AttackDamage == ourAtk
            && CountAura(p2, OdynAura) == 0, "the opponent's Armor gain grants no Attack through our Odyn");

        // End of turn: every temporary Attack buff and its actor expire; Armor, weapon and the player aura remain.
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0 && p1.Hero[GameTag.ATK] == 0
            && p1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 0
            && p1.Hero.Armor == 15 && p1.Hero.Weapon?.Card.Id == "CS2_106" && CountAura(p1, OdynAura) == 1,
            "end of turn expires the Attack buff but keeps Armor, weapon and the Odyn aura");

        EndTurn(game, p2);
        Check(p1.Hero.AttackDamage == 3 && p1.Hero.Weapon?.AttackDamage == 3,
            "next own turn: only the weapon's 3 Attack remains: " + p1.Hero.AttackDamage);
        Check(game.Process(HeroPowerTask.Any(p1)), "Armor Up accepted on the next own turn");
        Check(p1.Hero.Armor == 17 && p1.Hero.AttackDamage == 5,
            "the aura still works on later turns: armor=" + p1.Hero.Armor + " atk=" + p1.Hero.AttackDamage);
    }

    private static void OdynNonStacking()
    {
        // Patch 28.2.0.190416: playing Odyn multiple times no longer stacks the Battlecry.
        var game = NewGame(p1Hand: new[] { Odyn, Odyn, "EX1_606" }, p1Deck: Repeat("CS2_120", 10),
            p2Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Odyn));
        PlayCard(game, p1, InHand(p1, Odyn));
        Check(p1.BoardZone.Count(m => m.Card.Id == Odyn) == 2 && CountAura(p1, OdynAura) == 1,
            "a second Odyn Battlecry keeps a single TTN_811e aura: " + CountAura(p1, OdynAura));
        Check(game.Process(HeroPowerTask.Any(p1)), "Armor Up accepted");
        Check(p1.Hero.Armor == 2 && p1.Hero.AttackDamage == 2,
            "one Armor gain grants its Attack once, not once per Odyn: " + p1.Hero.AttackDamage);

        // Brann repeats the Battlecry: still one aura and one Attack bonus per Armor gain.
        var brannGame = NewGame(p1Hand: new[] { Odyn, "EX1_606" }, p1Board: new[] { "LOE_077" },
            p1Deck: Repeat("CS2_120", 10), p2Deck: Repeat("CS2_120", 10),
            p1Class: CardClass.WARRIOR, p2Class: CardClass.DEMONHUNTER);
        var b1 = brannGame.Player1;
        PlayCard(brannGame, b1, InHand(b1, Odyn));
        Check(b1.AppliedEnchantments.Count(e => e.Card.Id == OdynAura) == 1,
            "Brann's repeated Battlecry does not stack TTN_811e: " + CountAura(b1, OdynAura));
        Check(brannGame.Process(HeroPowerTask.Any(b1)), "Armor Up accepted with Brann");
        Check(b1.Hero.Armor == 2 && b1.Hero.AttackDamage == 2,
            "Brann + Odyn still grants 2 Attack for 2 Armor: " + b1.Hero.AttackDamage);
    }

    private static void OdynScopeAndPersistence()
    {
        // Aura belongs to the player who played Odyn; it survives silencing and killing the minion.
        var game = NewGame(p1Hand: new[] { Odyn, "EX1_606" }, p1Deck: Repeat("CS2_120", 10),
            p2Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Odyn));
        var odynMinion = p1.BoardZone.Single(m => m.Card.Id == Odyn);
        odynMinion.Silence();
        Check(odynMinion.IsSilenced && CountAura(p1, OdynAura) == 1, "silencing Odyn does not remove the player aura");
        Check(game.Process(HeroPowerTask.Any(p1)), "Armor Up accepted after silence");
        Check(p1.Hero.Armor == 2 && p1.Hero.AttackDamage == 2,
            "silenced Odyn aura still grants Attack: " + p1.Hero.AttackDamage);
        odynMinion.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(odynMinion.Zone == p1.GraveyardZone && CountAura(p1, OdynAura) == 1,
            "killing Odyn does not remove the player aura");
        GiveMana(p1, 10);
        PlayCard(game, p1, InHand(p1, "EX1_606"));
        Check(p1.Hero.Armor == 7 && p1.Hero.AttackDamage == 7,
            "dead Odyn's aura still converts 5 more Armor: " + p1.Hero.AttackDamage);

        // Opponent plays Odyn: only their own hero gains Attack from their Armor; our Armor gain is ignored.
        var other = NewGame(p1Hand: new[] { "CS2_120", "EX1_606" }, p2Hand: new[] { Odyn, "EX1_606" },
            p1Deck: Repeat("CS2_120", 10), p2Deck: Repeat("CS2_120", 10),
            p1Class: CardClass.WARRIOR, p2Class: CardClass.WARRIOR);
        var o1 = other.Player1;
        var o2 = other.Player2;
        EndTurn(other, o1);
        PlayCard(other, o2, InHand(o2, Odyn));
        Check(CountAura(o2, OdynAura) == 1 && CountAura(o1, OdynAura) == 0,
            "opponent's Odyn attaches the aura to the opponent only");
        PlayCard(other, o2, InHand(o2, "EX1_606"));
        Check(o2.Hero.Armor == 5 && o2.Hero.AttackDamage == 5 && o1.Hero.AttackDamage == 0,
            "opponent's own Armor gain gives them 5 Attack; our hero stays at 0");
        o1.Hero.GainArmor(o1.Hero.HeroPower, 3);
        Check(o1.Hero.Armor == 3 && o1.Hero.AttackDamage == 0 && o2.Hero.AttackDamage == 5,
            "our Armor gain during the opponent's turn gives us no Attack and leaves their Attack alone");
    }

    private static void OdynCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Odyn, "EX1_606" }, p1Deck: Repeat("CS2_120", 10),
            p2Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Odyn));
        PlayCard(game, p1, InHand(p1, "EX1_606"));
        Check(p1.Hero.Armor == 5 && p1.Hero.AttackDamage == 5 && p1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 1,
            "fixture: 5 Armor, 5 Attack and one one-turn enchantment");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        Check(CountAura(r1, OdynAura) == 1 && r1.Hero.Armor == 5 && r1.Hero.AttackDamage == 5
            && r1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 1,
            "snapshot restores the player aura, Armor and one-turn Attack");
        Check(r1.AppliedEnchantments.Single(e => e.Card.Id == OdynAura).ActivatedTrigger?.IsActive == true,
            "snapshot re-activates the aura's Armor trigger");
        Check(restored.Process(HeroPowerTask.Any(r1)), "restored Armor Up accepted");
        Check(r1.Hero.Armor == 7 && r1.Hero.AttackDamage == 7,
            "restored aura grants 2 more Attack for hero power: " + r1.Hero.AttackDamage);
        Check(p1.Hero.Armor == 5 && p1.Hero.AttackDamage == 5, "original game is unchanged by the restored copy");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        Check(CountAura(c1, OdynAura) == 1 && c1.Hero.Armor == 5 && c1.Hero.AttackDamage == 5
            && c1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 1,
            "CloneExact copies the aura and current Attack");
        Check(clone.Process(HeroPowerTask.Any(c1)), "clone Armor Up accepted");
        Check(c1.Hero.Armor == 7 && c1.Hero.AttackDamage == 7 && p1.Hero.AttackDamage == 5,
            "clone's Armor gain advances only the clone");
        EndTurn(clone, c1);
        Check(c1.Hero.AttackDamage == 0 && c1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 0
            && p1.Hero.AttackDamage == 5 && CountAura(p1, OdynAura) == 1,
            "clone's end of turn expires its Attack buffs without touching the original");
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0 && p1.Hero.AppliedEnchantments.Count(e => e.Card.Id == OdynAttack) == 0
            && CountAura(p1, OdynAura) == 1 && p1.Hero.Armor == 5,
            "original end of turn expires its own buff and keeps the aura");
    }

    // ------------------------------------------------------------------ SW_037 怒缚蛮兵

    private static void IreboundCostFollowsDraws()
    {
        var game = NewGame(p1Hand: new[] { Brute, "EX1_606" }, p2Hand: new[] { "CS2_120", "CS2_182" },
            p1Deck: Repeat("CS2_120", 20), p2Deck: Repeat("CS2_120", 20));
        var p1 = game.Player1;
        var p2 = game.Player2;
        var brute = InHand(p1, Brute);

        // The opening hand is dealt, not drawn; the first turn-start draw is the only draw so far.
        Check(brute.Cost == 6, "after the first turn-start draw the cost is 7 - 1 = 6: " + brute.Cost);
        Generic.Draw(p1);
        Check(brute.Cost == 5, "own draw lowers the cost immediately: " + brute.Cost);
        Generic.Draw(p2);
        Check(brute.Cost == 5, "the opponent's draw does not lower it: " + brute.Cost);

        var second = PlayToHand(p1, Brute);
        Check(second.Cost == 5 && brute.Cost == 5, "a second hand copy sees the same two draws: " + second.Cost);

        // Shield Block costs 3, gains 5 Armor and draws 1: the engine charges the printed cost, the draw lowers both copies.
        PlayCard(game, p1, InHand(p1, "EX1_606"));
        Check(p1.UsedMana == 3 && brute.Cost == 4 && second.Cost == 4,
            "a spell's draw lowers the cost right away: " + brute.Cost + "/" + second.Cost);

        // End turn: the count resets for the new turn.
        EndTurn(game, p1);
        Check(brute.Cost == 7 && second.Cost == 7, "the next turn resets both copies to 7: " + brute.Cost);
        Generic.Draw(p2);
        Check(brute.Cost == 7, "an opponent draw during their own turn still does not count");
        Generic.Draw(p1); // drawn for us during the opponent's turn: it is still the current turn's draw
        Check(brute.Cost == 6, "a card drawn for us during the current (opponent's) turn counts: " + brute.Cost);
        EndTurn(game, p2);
        Check(brute.Cost == 6 && second.Cost == 6,
            "new own turn resets the old count, then the turn-start draw applies: " + brute.Cost);

        // Play the second copy: 6 mana are charged and it enters as a Taunt 6/7.
        PlayCard(game, p1, second, mana: 10);
        var onBoard = (Minion)second;
        Check(p1.UsedMana == 6 && onBoard.Zone == p1.BoardZone && onBoard.AttackDamage == 6 && onBoard.Health == 7
            && onBoard.HasTaunt, "charged 6 mana and entered as a Taunting 6/7: spent=" + p1.UsedMana);
        Check(brute.Zone == p1.HandZone && brute.Cost == 6, "the other copy stays in hand at the same cost");
        EndTurn(game, p1);
        Check(brute.Cost == 7, "next turn the held copy is back to 7: " + brute.Cost);
    }

    private static void IreboundEdges()
    {
        // Opening-hand cards are dealt, not drawn: with the normal opening draw the three dealt cards do not count,
        // only the turn-start draw does. Overdraw (full hand) is not a card draw either and must not lower the cost.
        var overdraw = NewGame(p1Hand: new[] { Brute }, p1Deck: Repeat("CS2_182", 20),
            p2Deck: Repeat("CS2_120", 20), openingDraws: true);
        var o1 = overdraw.Player1;
        var oBrute = InHand(o1, Brute);
        Check(o1.HandZone.Count == 5 && o1.DeckZone.Count == 16 && oBrute.Cost == 6,
            "three dealt opening cards are not draws; only the turn-start draw counts: hand=" + o1.HandZone.Count
            + " deck=" + o1.DeckZone.Count + " cost=" + oBrute.Cost);
        while (o1.HandZone.Count < 10) PlayToHand(o1, "CS2_120");
        Check(oBrute.Cost == 6, "adding cards to hand is not drawing: " + oBrute.Cost);
        int oDeck = o1.DeckZone.Count;
        Generic.Draw(o1);
        Check(o1.HandZone.Count == 10 && o1.DeckZone.Count == oDeck - 1 && o1.GraveyardZone.Any(c => c.Card.Id == "CS2_182")
            && oBrute.Cost == 6, "an overdrawn card is burned, not drawn, so the cost stays 6: " + oBrute.Cost);

        // Minimum cost is zero, and a free copy charges zero mana.
        var floor = NewGame(p1Hand: new[] { Brute }, p1Deck: Repeat("CS2_120", 20),
            p2Deck: Repeat("CS2_120", 20));
        var f1 = floor.Player1;
        var free = InHand(f1, Brute);
        for (int i = 0; i < 5; i++) Generic.Draw(f1); // 1 turn-start + 5 = 6 draws -> cost 1
        Check(free.Cost == 1, "six draws leave cost 1: " + free.Cost);
        Generic.Draw(f1); // seven draws -> 0
        Check(free.Cost == 0, "seven draws floor the cost at zero: " + free.Cost);
        Generic.Draw(f1); // eight draws -> still 0
        Check(free.Cost == 0, "additional draws never push the cost below zero: " + free.Cost);
        PlayCard(floor, f1, free, mana: 0);
        Check(f1.UsedMana == 0 && f1.BoardZone.Single().Card.Id == Brute, "a zero-cost copy charges zero mana");

        // One spell that draws multiple cards discounts once per card.
        var multi = NewGame(p1Hand: new[] { Brute, "CS2_023" }, p1Deck: Repeat("CS2_120", 20),
            p2Deck: Repeat("CS2_120", 20));
        var m1 = multi.Player1;
        var mBrute = InHand(m1, Brute);
        Check(mBrute.Cost == 6, "fixture: one turn-start draw");
        PlayCard(multi, m1, InHand(m1, "CS2_023")); // Arcane Intellect: Draw 2 cards
        Check(mBrute.Cost == 4, "Arcane Intellect's two draws discount twice: " + mBrute.Cost);
        var third = PlayToHand(m1, Brute);
        Check(third.Cost == 4, "a copy entering the hand mid-turn already has the live discount: " + third.Cost);
    }

    private static void IreboundCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Brute, "EX1_606" }, p1Deck: Repeat("CS2_120", 20),
            p2Deck: Repeat("CS2_120", 20));
        var p1 = game.Player1;
        var brute = InHand(p1, Brute);
        Generic.Draw(p1);
        Check(brute.Cost == 5 && p1.HandZone.Count(c => c.Card.Id == Brute) == 1, "fixture: two draws, cost 5");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var rBrute = InHand(restored.Player1, Brute);
        Check(rBrute.Cost == 5, "snapshot restores the discounted cost: " + rBrute.Cost);
        Generic.Draw(restored.Player1);
        Check(rBrute.Cost == 4 && brute.Cost == 5,
            "restored game tracks new draws independently: " + rBrute.Cost + "/" + brute.Cost);

        var clone = game.CloneExact();
        var cBrute = InHand(clone.Player1, Brute);
        Check(cBrute.Cost == 5, "CloneExact copies the discounted cost: " + cBrute.Cost);
        Generic.Draw(clone.Player1);
        Check(cBrute.Cost == 4 && brute.Cost == 5, "clone tracks its own draws: " + cBrute.Cost);
        EndTurn(clone, clone.Player1);
        Check(cBrute.Cost == 7 && brute.Cost == 5, "clone's turn reset leaves the original discounted copy alone");
        Check(p1.HandZone.Count(c => c.Card.Id == Brute) == 1, "still one copy in the original hand");
    }

    // ------------------------------------------------------------------ YOG_401 时间咒符

    private static void SigilNextOwnTurnDraws()
    {
        var game = NewGame(p1Hand: new[] { Sigil }, p2Hand: new[] { "CS2_120" },
            p1Deck: Repeat("CS2_120", 10), p2Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        var sigil = InHand(p1, Sigil);
        Check(p1.HandZone.Count == 2 && p1.DeckZone.Count == 9, "fixture: opening hand, turn draw and 9 cards left");
        PlayCard(game, p1, sigil, mana: 3);
        Check(p1.UsedMana == 3 && sigil.Zone == p1.SecretZone && p1.SecretZone.OccupiedSecretSlots == 1
            && sigil.ActivatedTrigger?.IsActive == true && sigil.ActivatedTrigger.Type == TriggerType.TURN_START
            && p1.HandZone.Count == 1 && p1.DeckZone.Count == 9 && !p1.GraveyardZone.Contains(sigil),
            "time sigil waits armed in the SECRET zone without drawing immediately");
        // Opponent's turn start: the sigil belongs to us and must not fire.
        EndTurn(game, p1);
        Check(p1.HandZone.Count == 1 && p1.DeckZone.Count == 9 && p1.SecretZone.OccupiedSecretSlots == 1
            && sigil.Zone == p1.SecretZone, "the opponent's turn does not trigger our sigil");

        // Our next turn start: 3 sigil draws first, then the normal turn draw = 4 cards.
        EndTurn(game, p2);
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 5 && p1.SecretZone.OccupiedSecretSlots == 0
            && sigil.Zone == p1.GraveyardZone && p1.GraveyardZone.Contains(sigil),
            "next own turn draws 3 extra + 1 normal = 4 cards, and the sigil retires: hand=" + p1.HandZone.Count
            + " deck=" + p1.DeckZone.Count);
        Check(p1.HandZone.Count(c => c.Card.Id == "CS2_120") == 5, "all four draws and the held card are the deck's cards");

        // Following turns draw only the normal one card.
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(p1.HandZone.Count == 6 && p1.DeckZone.Count == 4 && p1.GraveyardZone.Count(c => c.Card.Id == Sigil) == 1,
            "later turns draw only the normal card: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
    }

    private static void SigilStackingAndOverflow()
    {
        // Two copies each schedule their own 3 extra draws.
        var stacked = NewGame(p1Hand: new[] { Sigil, Sigil, "CS2_120" }, p1Deck: Repeat("CS2_120", 15),
            p2Deck: Repeat("CS2_120", 15));
        var s1 = stacked.Player1;
        PlayCard(stacked, s1, s1.HandZone.First(c => c.Card.Id == Sigil));
        PlayCard(stacked, s1, s1.HandZone.First(c => c.Card.Id == Sigil));
        Check(s1.SecretZone.OccupiedSecretSlots == 2 && s1.HandZone.Count == 2 && s1.DeckZone.Count == 14,
            "two sigils wait independently: secret=" + s1.SecretZone.OccupiedSecretSlots);
        EndTurn(stacked, s1);
        EndTurn(stacked, stacked.Player2);
        Check(s1.HandZone.Count == 9 && s1.DeckZone.Count == 7 && s1.SecretZone.OccupiedSecretSlots == 0
            && s1.GraveyardZone.Count(c => c.Card.Id == Sigil) == 2,
            "two sigils draw 3 + 3 extra and the normal 1 = 7 cards: hand=" + s1.HandZone.Count + " deck=" + s1.DeckZone.Count);
        EndTurn(stacked, s1);
        EndTurn(stacked, stacked.Player2);
        Check(s1.HandZone.Count == 10 && s1.DeckZone.Count == 6,
            "after both fire, only the normal draw remains: hand=" + s1.HandZone.Count + " deck=" + s1.DeckZone.Count);

        // Hand overflow: draws beyond 10 cards are burned normally, the sigil still retires.
        var overflow = NewGame(p1Hand: new[] { Sigil, "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120" },
            p1Deck: Repeat("CS2_182", 10), p2Deck: Repeat("CS2_120", 10));
        var o1 = overflow.Player1;
        Check(o1.HandZone.Count == 9, "fixture: eight opening cards + turn draw");
        PlayCard(overflow, o1, InHand(o1, Sigil));
        Check(o1.HandZone.Count == 8 && o1.DeckZone.Count == 9, "fixture: sigil cast, 8 cards in hand, 9 in deck");
        EndTurn(overflow, o1);
        EndTurn(overflow, overflow.Player2);
        Check(o1.HandZone.Count == 10 && o1.DeckZone.Count == 5 && o1.SecretZone.OccupiedSecretSlots == 0
            && o1.GraveyardZone.Count(c => c.Card.Id == "CS2_182") == 2
            && o1.GraveyardZone.Count(c => c.Card.Id == Sigil) == 1,
            "four draws: two enter the hand, two are burned; sigil retires: hand=" + o1.HandZone.Count
            + " deck=" + o1.DeckZone.Count + " burned=" + o1.GraveyardZone.Count(c => c.Card.Id == "CS2_182"));

        // Fatigue: extra draws and the normal draw each take fatigue normally.
        var fatigue = NewGame(p1Hand: new[] { Sigil }, p1Deck: Repeat("CS2_182", 2),
            p2Deck: Repeat("CS2_120", 10));
        var f1 = fatigue.Player1;
        Check(f1.HandZone.Count == 2 && f1.DeckZone.Count == 1, "fixture: one card left in deck");
        PlayCard(fatigue, f1, InHand(f1, Sigil));
        EndTurn(fatigue, f1);
        EndTurn(fatigue, fatigue.Player2);
        // Draws: 1 real card, then fatigue 1 + 2 + 3 = 6 damage.
        Check(f1.HandZone.Count == 2 && f1.DeckZone.Count == 0 && f1.Hero.Health == 24
            && f1.SecretZone.OccupiedSecretSlots == 0 && f1.GraveyardZone.Count(c => c.Card.Id == Sigil) == 1,
            "extra draws fatigue normally: health=" + f1.Hero.Health + " hand=" + f1.HandZone.Count);
    }

    private static void SigilCastDuringOpponentTurn()
    {
        var game = NewGame(p1Hand: new[] { Sigil, "CS2_120" }, p2Hand: new[] { "CS2_120" },
            p1Deck: Repeat("CS2_120", 12), p2Deck: Repeat("CS2_120", 12));
        var p1 = game.Player1;
        var p2 = game.Player2;
        EndTurn(game, p1);
        var sigil = InHand(p1, Sigil);
        int p1Hand = p1.HandZone.Count;
        int p1Deck = p1.DeckZone.Count;
        // Automatic cast during the opponent's turn: the spell leaves our hand, arms in our SECRET zone and waits for
        // our next turn (not the opponent's current or next turn).
        Generic.CastSpell(p1, game, (Spell)sigil, null, 0);
        Check(sigil.Zone == p1.SecretZone && p1.SecretZone.OccupiedSecretSlots == 1 && p1.HandZone.Count == p1Hand - 1
            && p1.DeckZone.Count == p1Deck, "the sigil armed during the opponent's turn waits for our next turn");
        EndTurn(game, p2);
        Check(p1.HandZone.Count == p1Hand - 1 + 4 && p1.DeckZone.Count == p1Deck - 4
            && p1.SecretZone.OccupiedSecretSlots == 0 && sigil.Zone == p1.GraveyardZone,
            "our next turn draws 3 extra + 1 normal: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(p1.HandZone.Count == p1Hand - 1 + 4 + 1 && p1.DeckZone.Count == p1Deck - 5,
            "no later turn draws extra cards: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
    }

    private static void SigilCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Sigil }, p1Deck: Repeat("CS2_120", 12),
            p2Deck: Repeat("CS2_120", 12));
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Sigil));
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && p1.DeckZone.Count == 11 && p1.HandZone.Count == 1,
            "fixture: waiting sigil, 11 cards in deck");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        Check(r1.SecretZone.OccupiedSecretSlots == 1 && r1.SecretZone.Single().Card.Id == Sigil && r1.DeckZone.Count == 11
            && r1.HandZone.Count == 1 && r1.SecretZone.Single().ActivatedTrigger?.IsActive == true,
            "snapshot restores the waiting sigil and its armed trigger");
        EndTurn(restored, r1);
        EndTurn(restored, restored.Player2);
        Check(r1.HandZone.Count == 5 && r1.DeckZone.Count == 7 && r1.SecretZone.OccupiedSecretSlots == 0
            && r1.GraveyardZone.Any(c => c.Card.Id == Sigil),
            "restored sigil draws 4 on the next own turn: hand=" + r1.HandZone.Count + " deck=" + r1.DeckZone.Count);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && p1.DeckZone.Count == 11 && p1.HandZone.Count == 1,
            "original game keeps its waiting sigil untouched");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        Check(c1.SecretZone.OccupiedSecretSlots == 1 && c1.SecretZone.Single().Card.Id == Sigil, "CloneExact copies the waiting sigil");
        EndTurn(clone, c1);
        EndTurn(clone, clone.Player2);
        Check(c1.HandZone.Count == 5 && c1.DeckZone.Count == 7 && c1.SecretZone.OccupiedSecretSlots == 0,
            "clone's sigil fires independently: hand=" + c1.HandZone.Count + " deck=" + c1.DeckZone.Count);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && p1.DeckZone.Count == 11, "original is still waiting after the clone fired");

        EndTurn(game, p1);
        EndTurn(game, game.Player2);
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 7 && p1.SecretZone.OccupiedSecretSlots == 0,
            "original fires on its own next turn: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
    }

    // ------------------------------------------------------------------ MAW_014 公诉人梅尔特拉尼克斯

    private static void MeltranixEdgesAndExpiry()
    {
        var game = NewGame(p1Hand: new[] { Meltranix, "CS2_120" },
            p2Hand: new[] { "CS2_120", "CS2_182", "EX1_020", "EX1_096", "CS2_106" },
            p1Board: new[] { "CS2_120" }, p2Board: new[] { "CS2_182" },
            p1Deck: Repeat("CS2_120", 10), p2Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p2.HandZone.Count == 5 && HandLockMask(p2) == "00000" && HandLockMask(p1).All(ch => ch == '0'),
            "fixture: five cards each, no restriction yet");

        PlayCard(game, p1, InHand(p1, Meltranix), mana: 4);
        Check(p1.UsedMana == 4 && p1.BoardZone.Any(m => m.Card.Id == Meltranix), "MAW_014 played for 4 mana");
        Check(CountAura(p2, MeltranixAura) == 1 && CountAura(p1, MeltranixAura) == 0,
            "the Literally Unplayable aura is attached to the opponent only");
        Check(HandLockMask(p2) == "01110",
            "only the left-most and right-most cards are playable: " + HandLockMask(p2));
        Check(p2.HandZone[0][GameTag.CANT_PLAY] == 0 && p2.HandZone[4][GameTag.CANT_PLAY] == 0
            && p2.HandZone[1][GameTag.CANT_PLAY] == 1 && p2.HandZone[2][GameTag.CANT_PLAY] == 1
            && p2.HandZone[3][GameTag.CANT_PLAY] == 1, "CANT_PLAY tag matches the edge restriction");
        Check(p1.HandZone.All(c => c[GameTag.CANT_PLAY] == 0), "the caster's own hand is unrestricted");
        var middle = p2.HandZone[1];
        Check(!Generic.PlayCard(p2, middle), "a middle hand card is rejected by PlayCard even when forced");
        Check(middle.Zone == p2.HandZone && p2.BoardZone.Count == 1, "the rejected card stays in hand and nothing is summoned");

        // Battlecry is already applied: silencing and destroying the source changes nothing.
        var mawMinion = p1.BoardZone.Single(m => m.Card.Id == Meltranix);
        mawMinion.Silence();
        mawMinion.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(mawMinion.Zone == p1.GraveyardZone && CountAura(p2, MeltranixAura) == 1 && HandLockMask(p2) == "01110",
            "silencing and killing the source leaves the opponent's restriction in place");

        // Opponent's turn: the turn-start draw makes the previous right-most card a middle card; the new card is allowed.
        EndTurn(game, p1);
        Check(p2.HandZone.Count == 6 && HandLockMask(p2) == "011110",
            "after the turn-start draw only the new card and the old left-most card are edges: " + HandLockMask(p2));
        GiveMana(p2, 10);
        Check(p2.HandZone[0].IsPlayableByPlayer && !p2.HandZone[1].IsPlayableByPlayer
            && !p2.HandZone[2].IsPlayableByPlayer && !p2.HandZone[3].IsPlayableByPlayer
            && !p2.HandZone[4].IsPlayableByPlayer && p2.HandZone[5].IsPlayableByPlayer,
            "IsPlayableByPlayer allows only the two edges during the opponent's turn");
        Check(HasPlayOption(p2, p2.HandZone[0]) && !HasPlayOption(p2, p2.HandZone[1])
            && !HasPlayOption(p2, p2.HandZone[2]) && !HasPlayOption(p2, p2.HandZone[3])
            && !HasPlayOption(p2, p2.HandZone[4]) && HasPlayOption(p2, p2.HandZone[5]),
            "Options offers play tasks only for the two edges");
        int handBefore = p2.HandZone.Count;
        int boardBefore = p2.BoardZone.Count;
        Check(!game.Process(PlayCardTask.Minion(p2, p2.HandZone[1])), "PlayCardTask for a middle card is rejected");
        Check(p2.HandZone.Count == handBefore && p2.BoardZone.Count == boardBefore && p2.UsedMana == 0,
            "the rejected play changes neither hand, board nor mana");

        // Non-hand actions are untouched: hero power and a minion attack still work.
        Check(HasTask(p2, PlayerTaskType.HERO_POWER) && HasTask(p2, PlayerTaskType.MINION_ATTACK),
            "hero power and minion attack options remain available");
        Check(game.Process(HeroPowerTask.Any(p2)), "Demon Hunter hero power accepted during the restriction");
        var attacker = p2.BoardZone.First(m => m.Card.Id == "CS2_182");
        var victim = p1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        Attack(game, p2, attacker, victim);
        Check(victim.Zone == p1.GraveyardZone && p1.BoardZone.IsEmpty && HandLockMask(p2) == "011110",
            "the attack resolves normally and the hand restriction is unchanged");

        // Playing the left-most card shifts the allowed edge to the next card.
        var cards = p2.HandZone.ToArray();
        PlayCard(game, p2, cards[0], mana: 10);
        Check(cards[0].Zone == p2.BoardZone && p2.HandZone.Count == 5 && HandLockMask(p2) == "01110",
            "after playing the left-most card the new left-most card is playable: " + HandLockMask(p2));
        Check(HasPlayOption(p2, p2.HandZone[0]) && !HasPlayOption(p2, p2.HandZone[1])
            && !HasPlayOption(p2, p2.HandZone[2]) && !HasPlayOption(p2, p2.HandZone[3])
            && HasPlayOption(p2, p2.HandZone[4]), "options follow the shifted edges");
        Check(p2.HandZone[0].IsPlayableByPlayer && !p2.HandZone[1].IsPlayableByPlayer
            && p2.HandZone[4].IsPlayableByPlayer, "IsPlayableByPlayer follows the shifted edges");

        // Playing the right-most card shifts the other edge as well.
        var rightmost = p2.HandZone[4];
        PlayCard(game, p2, rightmost, mana: 10);
        Check(rightmost.Zone == p2.BoardZone && p2.HandZone.Count == 4 && HandLockMask(p2) == "0110",
            "after playing the right-most card the previous card becomes the right edge: " + HandLockMask(p2));
        var leftEdge = p2.HandZone[0];
        var inner = p2.HandZone[1];
        var rightEdge = p2.HandZone[3];
        Check(!HasPlayOption(p2, p2.HandZone[2]) && HasPlayOption(p2, leftEdge) && HasPlayOption(p2, rightEdge),
            "with four cards the single middle card stays blocked");

        // End of the opponent's turn: the restriction expires.
        EndTurn(game, p2);
        Check(CountAura(p2, MeltranixAura) == 0 && HandLockMask(p2) == "0000",
            "the aura expires at the end of the opponent's next turn and clears CANT_PLAY: " + HandLockMask(p2));

        // On the opponent's following turn every remaining hand card (including the former middle card) is playable.
        EndTurn(game, p1);
        GiveMana(p2, 10);
        var formerMiddle = p2.HandZone[2];
        Check(HandLockMask(p2) == "00000" && p2.HandZone.All(c => c.IsPlayableByPlayer),
            "all hand cards are playable again on the following turn: " + HandLockMask(p2));
        Check(HasPlayOption(p2, formerMiddle), "the former middle card is offered again");
        PlayCard(game, p2, formerMiddle, mana: 10);
        Check(formerMiddle.Zone == p2.BoardZone, "the former middle card can now be played");
    }

    private static void MeltranixSmallHandsAndGeneratedCards()
    {
        // One or two cards: every card is an edge card, so nothing is restricted (empty deck: the turn-start draw
        // is fatigue and does not change the hand).
        var small = NewGame(p1Hand: new[] { Meltranix }, p2Hand: new[] { "CS2_120", "CS2_182" },
            p2Deck: new string[0], p1Deck: Repeat("CS2_120", 10));
        var s1 = small.Player1;
        var s2 = small.Player2;
        PlayCard(small, s1, InHand(s1, Meltranix));
        Check(CountAura(s2, MeltranixAura) == 1 && HandLockMask(s2) == "00",
            "with two cards both are edges and both stay playable: " + HandLockMask(s2));
        EndTurn(small, s1);
        Check(s2.HandZone.Count == 2 && HandLockMask(s2) == "00", "the two-card hand remains unrestricted after fatigue");
        GiveMana(s2, 10);
        Check(s2.HandZone[0].IsPlayableByPlayer && s2.HandZone[1].IsPlayableByPlayer
            && HasPlayOption(s2, s2.HandZone[0]) && HasPlayOption(s2, s2.HandZone[1]),
            "both cards are offered and playable");
        PlayCard(small, s2, s2.HandZone[1], mana: 10);
        Check(HandLockMask(s2) == "0" && s2.HandZone[0].IsPlayableByPlayer,
            "with one card left it is still an edge");
        PlayCard(small, s2, s2.HandZone[0], mana: 10);
        Check(s2.HandZone.IsEmpty, "both cards could be played");

        // Adding cards mid-turn (generated or drawn) re-evaluates the edges; a non-play hand exit also re-evaluates.
        var dynamic = NewGame(p1Hand: new[] { Meltranix }, p2Hand: new[] { "CS2_120", "CS2_182", "EX1_020" },
            p2Deck: new string[0], p1Deck: Repeat("CS2_120", 10));
        var d1 = dynamic.Player1;
        var d2 = dynamic.Player2;
        PlayCard(dynamic, d1, InHand(d1, Meltranix));
        EndTurn(dynamic, d1);
        Check(d2.HandZone.Count == 3 && HandLockMask(d2) == "010", "three cards: middle blocked: " + HandLockMask(d2));
        var generated = PlayToHand(d2, "EX1_096");
        Check(d2.HandZone.Count == 4 && HandLockMask(d2) == "0110" && generated[GameTag.CANT_PLAY] == 0
            && d2.HandZone[2][GameTag.CANT_PLAY] == 1,
            "a generated card enters as the new right edge and pushes the old edge into the middle: " + HandLockMask(d2));
        SetDeck(d2, "CS2_120", "CS2_120");
        Generic.Draw(d2);
        Check(d2.HandZone.Count == 5 && HandLockMask(d2) == "01110" && d2.HandZone[4][GameTag.CANT_PLAY] == 0
            && generated[GameTag.CANT_PLAY] == 1, "a drawn card becomes the new right edge: " + HandLockMask(d2));
        // A non-play exit from the hand (discard/removal): positions close up and the mask is republished.
        var removed = d2.HandZone[1];
        d2.GraveyardZone.Add(d2.HandZone.Remove(removed));
        Check(d2.HandZone.Count == 4 && HandLockMask(d2) == "0110"
            && d2.HandZone[0][GameTag.CANT_PLAY] == 0 && d2.HandZone[1][GameTag.CANT_PLAY] == 1
            && d2.HandZone[2][GameTag.CANT_PLAY] == 1 && d2.HandZone[3][GameTag.CANT_PLAY] == 0,
            "removing a middle card from the hand re-evaluates the remaining edges: " + HandLockMask(d2));
    }

    private static void MeltranixReapplyAndCopy()
    {
        var game = NewGame(p1Hand: new[] { Meltranix, Meltranix }, p2Hand: new[] { "CS2_120", "CS2_182", "EX1_020" },
            p2Deck: Repeat("CS2_120", 2), p1Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, Meltranix));
        PlayCard(game, p1, InHand(p1, Meltranix));
        Check(p1.BoardZone.Count(m => m.Card.Id == Meltranix) == 2 && CountAura(p2, MeltranixAura) == 2,
            "a repeated Battlecry attaches a second aura: " + CountAura(p2, MeltranixAura));
        Check(HandLockMask(p2) == "010", "two auras still only restrict the middle card: " + HandLockMask(p2));

        // The opponent's turn: draw makes four cards; the restriction is still active before the turn ends.
        EndTurn(game, p1);
        Check(p2.HandZone.Count == 4 && HandLockMask(p2) == "0110" && CountAura(p2, MeltranixAura) == 2,
            "both auras survive our turn end and restrict the opponent's turn: " + HandLockMask(p2));
        GiveMana(p2, 10);
        PlayCard(game, p2, p2.HandZone[0], mana: 10);
        Check(p2.HandZone.Count == 3 && HandLockMask(p2) == "010", "after playing the left edge the new edge opens up: " + HandLockMask(p2));

        // Both auras expire at the same turn end and every tag is cleared (no leftover lock from the second aura).
        EndTurn(game, p2);
        Check(CountAura(p2, MeltranixAura) == 0 && HandLockMask(p2) == "000",
            "both auras expire together and clear all CANT_PLAY tags: " + HandLockMask(p2));

        // On the next opponent turn, every card (including the middle one) is playable again.
        EndTurn(game, p1);
        GiveMana(p2, 10);
        Check(p2.HandZone.Count == 4 && HandLockMask(p2) == "0000" && p2.HandZone.All(c => c.IsPlayableByPlayer && HasPlayOption(p2, c)),
            "restriction is fully gone on the opponent's following turn: " + HandLockMask(p2));
    }

    private static void MeltranixCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Meltranix },
            p2Hand: new[] { "CS2_120", "CS2_182", "EX1_020", "EX1_096", "CS2_106" },
            p1Deck: Repeat("CS2_120", 10), p2Deck: Repeat("CS2_120", 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, Meltranix));
        EndTurn(game, p1);
        Check(p2.HandZone.Count == 6 && HandLockMask(p2) == "011110" && CountAura(p2, MeltranixAura) == 1,
            "fixture: opponent's turn with six cards and the active aura");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r2 = restored.Player2;
        Check(restored.CurrentPlayer == r2 && CountAura(r2, MeltranixAura) == 1 && HandLockMask(r2) == "011110",
            "snapshot restores the opponent's aura and hand restriction: " + HandLockMask(r2));
        Check(r2.AppliedEnchantments.Single(e => e.Card.Id == MeltranixAura).ActivatedTrigger?.IsActive == true,
            "snapshot re-activates the aura's expiry trigger");
        GiveMana(r2, 10);
        Check(HasPlayOption(r2, r2.HandZone[0]) && !HasPlayOption(r2, r2.HandZone[1])
            && HasPlayOption(r2, r2.HandZone[5]), "restored options respect the edges");
        PlayCard(restored, r2, r2.HandZone[0]);
        Check(r2.HandZone.Count == 5 && HandLockMask(r2) == "01110"
            && HasPlayOption(r2, r2.HandZone[0]) && !HasPlayOption(r2, r2.HandZone[1]),
            "restored game shifts the edges after a play: " + HandLockMask(r2));
        EndTurn(restored, r2);
        Check(CountAura(r2, MeltranixAura) == 0 && HandLockMask(r2) == "00000",
            "the restored aura expires at the end of the opponent's turn: " + HandLockMask(r2));
        Check(CountAura(p2, MeltranixAura) == 1 && HandLockMask(p2) == "011110",
            "the original restriction is unaffected by the restored copy");

        var clone = game.CloneExact();
        var c2 = clone.Player2;
        Check(CountAura(c2, MeltranixAura) == 1 && HandLockMask(c2) == "011110",
            "CloneExact copies the aura and its CANT_PLAY state: " + HandLockMask(c2));
        GiveMana(c2, 10);
        Check(!HasPlayOption(c2, c2.HandZone[1]) && !HasPlayOption(c2, c2.HandZone[4])
            && HasPlayOption(c2, c2.HandZone[0]) && HasPlayOption(c2, c2.HandZone[5]),
            "clone evaluates the same restricted edges");
        EndTurn(clone, c2);
        Check(CountAura(c2, MeltranixAura) == 0 && HandLockMask(c2) == "000000"
            && CountAura(p2, MeltranixAura) == 1 && HandLockMask(p2) == "011110",
            "clone's aura expires independently; the original stays restricted (clone aura=" + CountAura(c2, MeltranixAura)
            + " mask=" + HandLockMask(c2) + "; original aura=" + CountAura(p2, MeltranixAura) + " mask=" + HandLockMask(p2) + ")");
    }
}
