using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// TITANS remaining ten Titans, all three abilities each:
//   TTN_415 卡兹格罗斯 (Khaz'goroth, Warrior 6 4/5), TTN_075 诺甘农 (Norgannon, Mage 6 3/8),
//   TTN_800 雷霆之神高戈奈斯 (Golganneth, the Thunderer, Shaman 6 5/7),
//   TTN_092 复仇者阿格拉玛 (Aggramar, the Avenger, Hunter 6 3/7),
//   TTN_721 终极V-07-TR-0N (V-07-TR-0N Prime, Rogue 6 3/5),
//   TTN_960 灭世泰坦萨格拉斯 (Sargeras, the Destroyer, Warlock 9 6/12),
//   TTN_858 维和者阿米图斯 (Amitus, the Peacekeeper, Paladin 7 1/8 Taunt),
//   TTN_737 兵主 (The Primus, Death Knight 8 7/9),
//   TTN_862 翠绿之星阿古斯 (Argus, the Emerald Star, Demon Hunter 7 5/9),
//   YOG_516 脱困古神尤格-萨隆 (Yogg-Saron, Unleashed, Neutral 9 7/5).
//
// Official data: facts/violet-hold-2026-09.json (37.0.0.254477 English names/text/DBF/tags; the TITANS rows are in
// the overlay) and zhCN 37.2.0.258741 (names/text/print values). Nothing is invented: every dbf/id/name/text below is
// asserted against the installed card definitions and the facts values. Support actors owned by TitanographerOsk or
// WildForgeBlockedBatch are reused rather than re-registered.
internal static class TitanAbilitiesProof
{
    private const string Khaz = "TTN_415";
    private const string KhazT = "TTN_415t";     // 泰坦锻造
    private const string KhazT2 = "TTN_415t2";   // 升温回火
    private const string KhazT3 = "TTN_415t3";   // 烈焰之心
    private const string Norgannon = "TTN_075";
    private const string NorgT = "TTN_075t";     // 元尊之力
    private const string NorgT2 = "TTN_075t2";   // 远古知识
    private const string NorgT3 = "TTN_075t3";   // 无限潜能
    private const string Golganneth = "TTN_800";
    private const string GolgT = "TTN_800t";     // 狂海怒涛
    private const string GolgT2 = "TTN_800t2";   // 天空之王
    private const string GolgT3 = "TTN_800t3";   // 沙加恩之怒
    private const string Aggramar = "TTN_092";
    private const string AgrT = "TTN_092t1";     // 守护秩序
    private const string AgrT2 = "TTN_092t2";    // 统帅风范
    private const string AgrT3 = "TTN_092t3";    // 迅疾挥剑
    private const string Voltron = "TTN_721";
    private const string VoltT = "TTN_721t";     // 加装火炮！
    private const string VoltT2 = "TTN_721t1";   // 动力全开！
    private const string VoltT3 = "TTN_721t2";   // 防御拉满！
    private const string Sargeras = "TTN_960";
    private const string SargT = "TTN_960t2";    // 打入虚空！
    private const string SargT2 = "TTN_960t3";   // 地狱火！
    private const string SargT3 = "TTN_960t4";   // 军团进攻！
    private const string Portal = "TTN_960t"; // 扭曲虚空
    private const string FelblazeImp = "TTN_960t6"; // 邪焰小鬼
    private const string Infernal = "TTN_960t5"; // 邪焰地狱火
    private const string Amitus = "TTN_858";
    private const string AmitT = "TTN_858t1";    // 增援
    private const string AmitT2 = "TTN_858t2";   // 强化
    private const string AmitT3 = "TTN_858t3";   // 平静
    private const string Primus = "TTN_737";
    private const string PrimT = "TTN_737t";     // 鲜血符文
    private const string PrimT2 = "TTN_737t1";   // 邪恶符文
    private const string PrimT3 = "TTN_737t3";   // 冰霜符文
    private const string PrimServant = "TTN_737t2"; // 兵主的仆从
    private const string Argus = "TTN_862";
    private const string ArgT = "TTN_862t1";     // 雕琢晶石
    private const string ArgT2 = "TTN_862t2";    // 力量展现
    private const string ArgT3 = "TTN_862t3";    // 阿古尼特大军
    private const string CrystalElemental = "TTN_862t4"; // 晶石元素
    private const string Yogg = "YOG_516";
    private const string YoggT = "YOG_516t";     // 混沌统治
    private const string YoggT2 = "YOG_516t2";   // 诱引狂乱
    private const string YoggT3 = "YOG_516t3";   // 触须攒聚
    private const string Yeti = "CS2_182";
    private const string Ogre = "CS2_200";
    private const string Croc = "CS2_120";
    private const string Wisp = "CS2_231";
    private const string Fireball = "CS2_029";
    private const string ArcaneIntellect = "CORE_CS2_023";
    private const string CoreFireball = "CORE_CS2_029";
    private static readonly GameTag UsedTag = (GameTag)33140;
    private const int DoubledBit = 1 << 3;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("titan-abilities: " + message);
    }

    internal static void Run()
    {
        Registration();
        GenericRulesAndHistory();
        Khazgoroth();
        NorgannonCards();
        GolgannethCards();
        AggramarCards();
        VoltronCards();
        SargerasCards();
        AmitusCards();
        PrimusCards();
        ArgusCards();
        YoggCards();
        CopySnapshotAndCanonical();
        Console.WriteLine("PASS titan-abilities: TTN_415 卡兹格罗斯, TTN_075 诺甘农, TTN_800 雷霆之神高戈奈斯, TTN_092 复仇者阿格拉玛, TTN_721 终极V-07-TR-0N, TTN_960 灭世泰坦萨格拉斯, TTN_858 维和者阿米图斯, TTN_737 兵主, TTN_862 翠绿之星阿古斯, YOG_516 脱困古神尤格-萨隆 (10 Titans, 30 abilities, tokens/actors, rules, copy/snapshot/canonical)");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, RandomSeed = seed,
            Player1StartingHand = new[] { Yeti }, Player2StartingHand = new[] { Croc },
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddHand(game.Player2, id);
        foreach (string id in p1Deck ?? Enumerable.Repeat(Yeti, 20).ToArray()) AddDeck(game.Player1, id);
        foreach (string id in p2Deck ?? Enumerable.Repeat(Croc, 20).ToArray()) AddDeck(game.Player2, id);
        return game;
    }

    private static IPlayable AddHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable AddDeck(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(entity);
        return entity;
    }

    private static Minion OnBoard(Controller player, string id) =>
        (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });

    private static Minion Place(Controller player, string id, int position = -1)
    {
        var minion = OnBoard(player, id);
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static Minion Play(Game game, Controller player, string id)
    {
        // Reuse an existing physical hand card of this id (tests seed the Titan in p1Hand) instead of duplicating it.
        var card = player.HandZone.FirstOrDefault(c => c.Card.Id == id) ?? AddHand(player, id);
        return PlayExisting(game, player, card);
    }

    private static Minion PlayExisting(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        int cost = card.Cost;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, card) && (target == null ? t.ActionTarget == null : t.ActionTarget?.Id == target.Id));
        Check(task != null, "legal play option for " + card.Card.Id + (target != null ? " -> " + target.Card.Id : ""));
        Check(game.Process(task), "play accepted for " + card.Card.Id);
        Check(player.UsedMana == cost, card.Card.Id + " paid its current cost " + cost + " (paid " + player.UsedMana + ")");
        return card as Minion;
    }

    private static void End(Game game) => Core2026Proof.End(game);

    private static void Pick(Game game, int entityId) => CoreCostProof.Answer(game, entityId);

    private static int[] Offers(Game game) => game.GetPendingDecisions().Single().Options.Select(o => o.EntityId).ToArray();

    private static int OfferOf(Game game, string cardId) => Offers(game).Single(id => game.IdEntityDic[id].Card.Id == cardId);

    private static int FirstOffer(Game game) => Offers(game).First();

    private static bool TryActivate(Game game, int titanId)
    {
        var player = game.CurrentPlayer;
        var task = player.Options().OfType<ActivateTitanAbilityTask>().FirstOrDefault(t => t.Source.Id == titanId);
        return task != null && game.Process(task);
    }

    private static void Activate(Game game, int titanId)
    {
        Check(TryActivate(game, titanId), "Titan activation accepted for body " + titanId);
    }

    private static void PickAbility(Game game, string abilityId) => Pick(game, OfferOf(game, abilityId));

    private static void Use(Game game, int titanId, string abilityId)
    {
        Activate(game, titanId);
        PickAbility(game, abilityId);
    }

    private static int[] AttackOptionSources(Game game) => game.CurrentPlayer.Options()
        .OfType<MinionAttackTask>().Select(t => t.Source.Id).Distinct().ToArray();

    private static void AttackWithOption(Game game, Minion attacker, ICharacter target)
    {
        var task = game.CurrentPlayer.Options().OfType<MinionAttackTask>()
            .FirstOrDefault(t => t.Source?.Id == attacker.Id && t.Target?.Id == target.Id);
        Check(task != null, "legal minion attack option for " + attacker.Card.Id);
        Check(game.Process(task), "minion attack accepted for " + attacker.Card.Id);
    }

    private static void AttackHero(Game game, Controller player, ICharacter target)
    {
        var task = player.Options().OfType<HeroAttackTask>().FirstOrDefault(t => t.Target?.Id == target.Id);
        Check(task != null, "legal hero attack option -> " + target.Card.Id);
        Check(game.Process(task), "hero attack accepted -> " + target.Card.Id);
    }

    private static void Hit(Game game, Controller owner, IEntity source, Minion victim, int amount) =>
        new EffectContext(game, owner.Id, source.Id, stack: new TaskStack()).Damage(victim.Id, amount);

    // ------------------------------------------------------------------ data / registration

    private static void Registration()
    {
        // Collectible Titans (DBF/name/text/type/class/rarity/cost/stats/set/collectible from the official facts).
        AssertCard(Khaz, 96710, "Khaz'goroth", "[x]<b>Titan</b>\nAfter this uses an ability, gain\n<b>Immune</b> this turn and attack a\nrandom enemy minion.",
            CardType.MINION, CardClass.WARRIOR, 6, 4, 5, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Norgannon, 96903, "Norgannon", "<b>Titan</b>\nAfter this uses an ability, double the power of the other abilities.",
            CardType.MINION, CardClass.MAGE, 6, 3, 8, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Golganneth, 96909, "Golganneth, the Thunderer", "<b>Titan</b>\nYour first spell each turn costs (3) less.",
            CardType.MINION, CardClass.SHAMAN, 6, 5, 7, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Aggramar, 97495, "Aggramar, the Avenger", "<b>Titan</b>\n<b>Battlecry:</b> Equip a\n3/3 Taeshalach.",
            CardType.MINION, CardClass.HUNTER, 6, 3, 7, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Voltron, 97642, "V-07-TR-0N Prime", "[x]<b>T1T4N</b>\nThis minion's abilities\nrepeat on another random\nfriendly minion.",
            CardType.MINION, CardClass.ROGUE, 6, 3, 5, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Sargeras, 97702, "Sargeras, the Destroyer", "[x]<b>Titan</b>\n<b>Battlecry:</b> Open a portal\nthat summons two 3/2\nImps each turn.",
            CardType.MINION, CardClass.WARLOCK, 9, 6, 12, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Amitus, 98061, "Amitus, the Peacekeeper", "<b>Titan</b>\n<b>Taunt</b>. Your minions\ncan't take more than 2_damage at a time.",
            CardType.MINION, CardClass.PALADIN, 7, 1, 8, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Primus, 98285, "The Primus", "<b>Titan</b>\nAfter this uses an ability, <b>Discover</b> a card with that Rune.",
            CardType.MINION, CardClass.DEATHKNIGHT, 8, 7, 9, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Argus, 98344, "Argus, the Emerald Star", "[x]<b>Titan</b>\nMinions to the left of this\nhave <b>Rush</b>, and ones to the\nright have <b>Lifesteal</b>.",
            CardType.MINION, CardClass.DEMONHUNTER, 7, 5, 9, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Yogg, 101033, "Yogg-Saron, Unleashed", "[x]<b>Titan</b>\nAfter this uses an ability,\ncast two random spells.",
            CardType.MINION, CardClass.NEUTRAL, 9, 7, 5, (CardSet)1858, true, rarity: Rarity.LEGENDARY);

        // All three ability tokens per Titan, in catalog order.
        AssertCard(KhazT, 96715, "Titanforge", "Gain +2/+2.\nDraw a weapon.", CardType.SPELL, CardClass.WARRIOR, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(KhazT2, 96720, "Tempering", "Gain +5 Attack.\nGive your hero +5 Attack this turn.", CardType.SPELL, CardClass.WARRIOR, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(KhazT3, 96722, "Heart of Flame", "Gain +5 Health.\nGive your hero 5 Armor.", CardType.SPELL, CardClass.WARRIOR, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(NorgT, 96904, "Progenitor's Power", "Deal @ damage.", CardType.SPELL, CardClass.MAGE, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(NorgT2, 96905, "Ancient Knowledge", "Enemy cards cost\n(@) more next turn.", CardType.SPELL, CardClass.MAGE, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(NorgT3, 96906, "Unlimited Potential", "[x]Cast @ random\nMage |4(<b>Secret</b>, <b>Secrets</b>).", CardType.SPELL, CardClass.MAGE, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(GolgT, 96911, "Roaring Oceans", "Deal 3 damage\nto all enemies and\nrestore 6_Health to all\nfriendly characters.", CardType.SPELL, CardClass.SHAMAN, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(GolgT2, 96912, "Lord of Skies", "Deal 20 damage\nto another minion.", CardType.SPELL, CardClass.SHAMAN, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(GolgT3, 96913, "Shargahn's Wrath", "Draw 3 <b>Overload</b> cards.", CardType.SPELL, CardClass.SHAMAN, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AgrT, 97519, "Maintain Order", "Give your weapon\n\"After your hero attacks,\ndraw a card.\"", CardType.SPELL, CardClass.HUNTER, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AgrT2, 97520, "Commanding Presence", "Give your weapon\n\"After your hero attacks,\nsummon a 3/3 Enforcer with <b>Taunt</b>.\"", CardType.SPELL, CardClass.HUNTER, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AgrT3, 97521, "Swift Slash", "[x]Give your weapon +2\nAttack and \"Your hero is\n<b>Immune</b> while attacking.\"", CardType.SPELL, CardClass.HUNTER, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(VoltT, 97643, "Attach the Cannons!", "Gain +2/+1.\nDeal 4 damage to a random enemy.", CardType.SPELL, CardClass.ROGUE, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(VoltT2, 97645, "Full Power!", "Gain +1/+2.\nDraw a card.", CardType.SPELL, CardClass.ROGUE, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(VoltT3, 97646, "Maximize Defenses!", "Gain +3 Health\nand <b>Elusive</b>.", CardType.SPELL, CardClass.ROGUE, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(SargT, 97706, "To the Void!", "[x]Send all other minions\ninto the Twisting Nether.", CardType.SPELL, CardClass.WARLOCK, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(SargT2, 97708, "Inferno!", "Summon two 6/6 Infernals from the Twisting Nether.", CardType.SPELL, CardClass.WARLOCK, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(SargT3, 97709, "Legion Invasion!", "Future Demons summoned from the Twisting Nether have\n+2 Health and <b>Taunt</b>.", CardType.SPELL, CardClass.WARLOCK, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AmitT, 98062, "Reinforced", "Draw 2 minions. Set their Attack, Health, and Cost to 2.", CardType.SPELL, CardClass.PALADIN, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AmitT2, 98063, "Empowered", "Give your other\nminions +2/+2.", CardType.SPELL, CardClass.PALADIN, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AmitT3, 98064, "Pacified", "Set the Attack and Health of all enemy minions to 2.", CardType.SPELL, CardClass.PALADIN, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(PrimT, 98286, "Runes of Blood", "Destroy an enemy minion. This minion and your hero gain its Health.", CardType.SPELL, CardClass.DEATHKNIGHT, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(PrimT2, 98287, "Runes of the Unholy", "Summon two 3/3 Undead with <b>Taunt</b>\nand <b>Reborn</b>.", CardType.SPELL, CardClass.DEATHKNIGHT, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(PrimT3, 98289, "Runes of Frost", "The next spell you cast\ncosts (3) less and has <b>Spell_Damage_+3</b>.", CardType.SPELL, CardClass.DEATHKNIGHT, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(ArgT, 98345, "Crystal Carving", "[x]<b>Discover</b> a <b>Deathrattle</b>\nminion. It costs (3) less.", CardType.SPELL, CardClass.DEMONHUNTER, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(ArgT2, 98346, "Show of Force", "Reduce the Cost\nof all minions in your hand by (2).", CardType.SPELL, CardClass.DEMONHUNTER, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(ArgT3, 98347, "Argunite Army", "Summon four 2/2 Elementals with <b>Taunt</b>.", CardType.SPELL, CardClass.DEMONHUNTER, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(YoggT, 101035, "Reign of Chaos", "Take control of an enemy minion.", CardType.SPELL, CardClass.NEUTRAL, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(YoggT2, 101036, "Induce Insanity", "Force each enemy minion to attack a random enemy minion.", CardType.SPELL, CardClass.NEUTRAL, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(YoggT3, 101037, "Tentacle Swarm", "Fill your hand with\n1/1 Chaotic Tendrils.", CardType.SPELL, CardClass.NEUTRAL, 0, 0, 0, (CardSet)1858, false, hideStats: true);

        // New support tokens / actors registered by this batch.
        AssertCard("TTN_415e", 101999, "Heat Treatment", "<b>Immune</b> this turn.", CardType.ENCHANTMENT, CardClass.NEUTRAL, 0, 0, 0, (CardSet)1858, false);
        AssertCard("TTN_092t", 97496, "Taeshalach", "", CardType.WEAPON, CardClass.HUNTER, 3, 3, 3, (CardSet)1858, false);
        AssertCard("TTN_092e2t", 97524, "Vry'kul Enforcer", "<b>Taunt</b>", CardType.MINION, CardClass.HUNTER, 3, 3, 3, (CardSet)1858, false);
        AssertCard("TTN_092e", 97522, "Scouring", "Draws a card after attacking.", CardType.ENCHANTMENT, CardClass.HUNTER, 0, 0, 0, (CardSet)1858, false);
        AssertCard("TTN_092e2", 97523, "Commanding", "Summon a 3/3 Enforcer with <b>Taunt</b> after your hero attacks.", CardType.ENCHANTMENT, CardClass.HUNTER, 0, 0, 0, (CardSet)1858, false);
        AssertCard("TTN_092e3", 97525, "Swiftness", "+2 Attack and <b>Immune</b> while attacking.", CardType.ENCHANTMENT, CardClass.HUNTER, 0, 0, 0, (CardSet)1858, false);
        AssertCard(Portal, 97703, "The Twisting Nether", "At the end of your turn, summon two 3/2 Imps.", CardType.MINION, CardClass.WARLOCK, 11, 0, 1, (CardSet)1858, false, hideStats: true);
        AssertCard("TTN_960t4e2", 105567, "Fel Fueled", "Demons summoned from this have +2 Health and <b>Taunt</b>.", CardType.ENCHANTMENT, CardClass.NEUTRAL, 0, 0, 0, (CardSet)1858, false);
        AssertCard("TTN_800e2", 101937, "Storm of the Titan", "Costs (3) less.", CardType.ENCHANTMENT, CardClass.NEUTRAL, 0, 0, 0, (CardSet)1858, false);
        Check(Cards.FromId("TTN_092e2t").Taunt && Cards.FromId(Portal)[GameTag.UNTOUCHABLE] == 1 && Cards.FromId(Portal)[GameTag.TRIGGER_VISUAL] == 1,
            "Enforcer Taunt and portal Untouchable/trigger tags");
        Check(Cards.FromId(FelblazeImp).IsRace(Race.DEMON) && Cards.FromId(Infernal).IsRace(Race.DEMON), "Felblaze Imp and Felblaze Infernal are Demons");
        Check(Cards.FromId("TTN_960t4e") != null && Cards.FromId("TTN_960t4e").Name == "Fel Fueled", "existing Fel Infusion actor reused");

        // Catalog order: the official ability ids on each Titan.
        string[][] expected =
        {
            new[] { KhazT, KhazT2, KhazT3 }, new[] { NorgT, NorgT2, NorgT3 }, new[] { GolgT, GolgT2, GolgT3 },
            new[] { AgrT, AgrT2, AgrT3 }, new[] { VoltT, VoltT2, VoltT3 }, new[] { SargT, SargT2, SargT3 },
            new[] { AmitT, AmitT2, AmitT3 }, new[] { PrimT, PrimT2, PrimT3 }, new[] { ArgT, ArgT2, ArgT3 },
            new[] { YoggT, YoggT2, YoggT3 },
        };
        string[] titans = { Khaz, Norgannon, Golganneth, Aggramar, Voltron, Sargeras, Amitus, Primus, Argus, Yogg };
        for (int i = 0; i < titans.Length; i++)
        {
            Check(TitanRules.Catalog(titans[i]).SequenceEqual(expected[i]), titans[i] + " catalog is its three printed ability tokens in order");
            Card titan = Cards.FromId(titans[i]);
            Check(titan[(GameTag)2772] == 1 && titan[(GameTag)4786] == 1, titans[i] + " carries TITAN (2772) and ACTIVATABLE_MINION (4786)");
            Check(GenerationBans.AlwaysBanned(titan), titans[i] + " is banned from random generation/Discover");
            Check(!Cards.StandardSets.Contains((CardSet)1858) && !OfflinePoolPolicy.Load().IsStandard(titan), titans[i] + " is Wild-only");
            Check(WildCatalog.IsPrinting(titan) && WildCatalog.IsConstructed(titans[i]) && LocalDecks.IsLegalWildCard(titans[i]) && LocalDecks.IsAdmittedWildCard(titans[i]),
                titans[i] + " Wild printing, constructed admission and legal Wild deck card");
            foreach (string abilityId in expected[i])
            {
                Card ability = Cards.FromId(abilityId);
                Check(ability != null && !ability.Collectible && !WildCatalog.IsPrinting(ability) && !WildCatalog.IsConstructed(abilityId),
                    abilityId + " is an uncollectible ability token, not a deck card");
            }
        }
        Check(TitanRules.Catalog("TTN_429").Length == 3 && TitanRules.Catalog("TTN_903").Length == 3, "Aman'Thul and Eonar catalogs remain intact");
        Check(Cards.FromId(Voltron)[TitanRules.Titan] == 1, "T1T4N keyword uses the regular TITAN tag");
    }

    private static void AssertCard(string id, int dbf, string name, string text, CardType type, CardClass cls,
        int cost, int atk, int health, CardSet set, bool collectible, bool hideStats = false, Rarity rarity = (Rarity)0)
    {
        Card card = Cards.FromId(id);
        Check(card != null && card.Id == id && card.AssetId == dbf, id + " dbf " + dbf);
        Check(card.Name == name && card.Text == text, id + " official facts name/text (got " + card.Name + " / " + card.Text + ")");
        Check(card.Type == type && card.Class == cls && card.Cost == cost && card.ATK == atk && card.Health == health,
            id + " type/class/cost/stats (got " + card.Type + "/" + card.Class + "/" + card.Cost + "/" + card.ATK + "/" + card.Health + ")");
        Check(card.Rarity == rarity, id + " rarity " + rarity + " (actual " + card.Rarity + ")");
        Check(card.Set == set && card.Collectible == collectible && card.HideStat == hideStats, id + " set/collectible/hide-stats");
        Check(card.Implemented && card.ExcludeFromLegacyRandomPools, id + " implemented and excluded from legacy random pools");
    }

    // ------------------------------------------------------------------ generic Titan rules + history

    private static void GenericRulesAndHistory()
    {
        // Played Kaz'goroth on turn 1: three abilities; one action per turn; attack blocked until all three are spent.
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, 37, p1Hand: new[] { Khaz });
        var p = g.Player1;
        var titan = Play(g, p, Khaz);
        var offers = p.Options();
        Check(offers.OfType<ActivateTitanAbilityTask>().Count(t => t.Source.Id == titan.Id) == 1, "one ActivateTitanAbilityTask per Titan body");
        Check(p.Options().OfType<MinionAttackTask>().All(t => t.Source.Id != titan.Id) && !titan.CanAttack && TitanRules.BlocksAttack(titan),
            "a Titan with abilities left cannot attack normally");
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { KhazT, KhazT2, KhazT3 }), "all three abilities are offered in catalog order");
        PickAbility(g, KhazT);
        Check(TitanRules.UsedAbilities(titan) == 1 && TitanRules.CanActivate(p, titan) == false && titan.IsExhausted,
            "one ability spends the single action of the turn");
        Check(g.HistoryFacts.Query.PlayerActions().Any(a => a.Kind == HistoryPlayerActionKind.ActivateTitanAbility && a.SourceId == titan.Id),
            "history records ActivateTitanAbility for the Titan body");
        Check(!p.Options().OfType<ActivateTitanAbilityTask>().Any(), "no second Titan action this turn");
        End(g); End(g);
        Check(TitanRules.CanActivate(p, titan) && titan.NumAttacksThisTurn == 0 && !titan.IsExhausted, "next turn the Titan refreshes its action budget");
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { KhazT2, KhazT3 }), "an already-used ability is not offered again");
        PickAbility(g, KhazT2);
        End(g); End(g);
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { KhazT3 }), "the last remaining ability alone is offered");
        PickAbility(g, KhazT3);
        Check(TitanRules.AllAbilitiesUsed(titan) && !TitanRules.BlocksAttack(titan) && !TitanRules.CanActivate(p, titan), "all three used: no further activation, attack block lifted");
        End(g); End(g);
        Check(titan.CanAttack && AttackOptionSources(g).Contains(titan.Id), "after all three abilities and a refreshed turn the Titan may attack normally");
        AttackWithOption(g, titan, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage > 0 && titan.NumAttacksThisTurn == 1, "the all-used Titan attacked normally");

        // A second Titan body has its own used mask and action budget; once its three abilities are spent it attacks normally.
        var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var p2 = g2.Player1;
        var amitus = Play(g2, p2, Amitus);
        for (int turn = 0; turn < 3; turn++)
        {
            Activate(g2, amitus.Id);
            string[] available = Offers(g2).Select(id => g2.IdEntityDic[id].Card.Id).ToArray();
            PickAbility(g2, available[0]);
            if (turn < 2) { End(g2); End(g2); }
        }
        Check(TitanRules.AllAbilitiesUsed(amitus) && TitanRules.UsedAbilities(amitus) == 7 && !amitus.CanAttack,
            "Amitus used each of its abilities once; the third use spent this turn's action");
        End(g2); End(g2);
        Check(amitus.CanAttack && AttackOptionSources(g2).Contains(amitus.Id), "a Titan that has used all three abilities attacks on a later turn");
    }

    // ------------------------------------------------------------------ TTN_415 卡兹格罗斯

    private static void Khazgoroth()
    {
        // Titanforge +2/+2 and draw a weapon; after-ability immune this turn + attack a random enemy minion.
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, 37, p1Hand: new[] { Khaz }, p1Deck: new[] { "CS2_106", Croc, "CS2_106", Yeti });
        var p = g.Player1;
        var e1 = Place(p.Opponent, Croc);
        var e2 = Place(p.Opponent, Croc);
        var titan = Play(g, p, Khaz);
        Use(g, titan.Id, KhazT);
        Check(titan.AttackDamage == 6 && titan.Health == 7 && titan.BaseHealth == 7, "Titanforge grants +2/+2 (4/5 -> 6/7)");
        Check(p.HandZone.Count(c => c.Card.Id == "CS2_106") == 1, "Titanforge draws a weapon from the deck");
        Check(e1.Zone == p.Opponent.GraveyardZone ^ e2.Zone == p.Opponent.GraveyardZone,
            "after the ability Kaz'goroth attacks exactly one random enemy minion (one Croc dies to 6 Attack)");
        Check(titan.Damage == 0 && titan.Health == 7 && titan[TitanRules.Titan] == 1 && titan.IsImmune, "Kaz'goroth is Immune this turn during the forced attack (no retaliation damage)");
        Check(!titan.CanAttack && TitanRules.BlocksAttack(titan), "the forced attack is not a normal attack and abilities still block attacking");
        End(g); End(g);
        Check(!titan.IsImmune || g.CurrentPlayer == p.Opponent, "the one-turn Immunity expires at the end of the turn");

        // Tempering: +5 Attack and +5 hero Attack this turn only; no enemy minion means immune but no attack.
        Check(!titan.IsImmune, "Immunity expired by the next turn");
        Use(g, titan.Id, KhazT2);
        Check(titan.AttackDamage == 11 && titan.Health == 7, "Tempering grants +5 permanent Attack to Kaz'goroth");
        Check(p.Hero.AttackDamage == 5, "Tempering gives the hero +5 Attack this turn");
        Check(titan.IsImmune && p.Opponent.Hero.Damage == 0, "with no enemy minion the after-ability still grants Immunity and does not attack the hero");
        End(g); End(g);

        // Heart of Flame: +5 Health and 5 Armor; then all three abilities used.
        Use(g, titan.Id, KhazT3);
        Check(titan.AttackDamage == 11 && titan.Health == 12 && titan.BaseHealth == 12, "Heart of Flame grants +5 Health (7 -> 12)");
        Check(p.Hero.Armor == 5, "Heart of Flame gives the hero 5 Armor");
        Check(titan.IsImmune && TitanRules.AllAbilitiesUsed(titan) && !TitanRules.BlocksAttack(titan), "all three abilities used; Immunity from the third after-ability");
        Check(p.Hero.AttackDamage == 0, "the hero Attack grant from Tempering expired at the end of its turn");
        End(g);
        Check(p.Hero.AttackDamage == 0 && !titan.IsImmune, "Tempering's hero Attack grant and Kaz'goroth's one-turn Immunity have both expired");
        End(g);
        Check(p.Hero.AttackDamage == 0 && p.Hero.Armor == 5 && titan.AttackDamage == 11 && titan.Health == 12, "Heart of Flame/Armor/Tempering buffs persist; hero Attack expired");
        AttackWithOption(g, titan, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 11 && titan.NumAttacksThisTurn == 1, "after all three abilities the 11-Attack Kaz'goroth attacks the enemy hero for 11");
    }

    // ------------------------------------------------------------------ TTN_075 诺甘农

    private static void NorgannonCards()
    {
        // First ability at printed power: 5 damage to any character (the offer includes both heroes and minions).
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, 37, p1Hand: new[] { Norgannon }, p2Hand: new[] { Ogre, Yeti }, p1Deck: new[] { Fireball, ArcaneIntellect, "CS2_032", Yeti, Croc });
        var p = g.Player1;
        var enemyHero = p.Opponent.Hero;
        var friendlyMinion = Place(p, Yeti);
        var enemyMinion = Place(p.Opponent, Croc);
        var titan = Play(g, p, Norgannon);
        Use(g, titan.Id, NorgT);
        int[] targets = Offers(g);
        Check(targets.Contains(p.Hero.Id) && targets.Contains(enemyHero.Id) && targets.Contains(friendlyMinion.Id) && targets.Contains(enemyMinion.Id),
            "Progenitor's Power offers any character: both heroes and both sides' minions");
        Pick(g, enemyHero.Id);
        Check(enemyHero.Damage == 5 && ((int)titan[UsedTag] & 7) == 1 && ((int)titan[UsedTag] & DoubledBit) != 0,
            "the first ability resolves at printed 5 damage; the doubling flag is armed afterwards for the remaining abilities");
        Check(p.Opponent.HandZone.Single(c => c.Card.Id == Ogre).Cost == 6, "Ancient Knowledge has not taxed the opponent yet");

        // Second ability (doubled): enemy cards cost (2) more next turn.
        End(g); End(g);
        Use(g, titan.Id, NorgT2);
        Check(p.Opponent.HandZone.Single(c => c.Card.Id == Ogre).Cost == 8, "doubled Ancient Knowledge makes enemy cards cost (2) more (6 -> 8)");
        End(g);
        Check(p.Opponent.HandZone.Single(c => c.Card.Id == Ogre).Cost == 8, "the enemy-turn tax persists through the opponent's turn");
        End(g);
        Check(p.Opponent.HandZone.Single(c => c.Card.Id == Ogre).Cost == 6, "the tax expires after the opponent's turn");

        // Third ability (doubled): cast 2 random Mage Secrets, free, distinct and not already active.
        Use(g, titan.Id, NorgT3);
        Check(p.SecretZone.Count == 2 && p.SecretZone.Select(s => s.Card.Id).Distinct().Count() == 2, "doubled Unlimited Potential casts two distinct Mage Secrets");
        Check(p.SecretZone.All(s => s.Card.Class == CardClass.MAGE && s.Card.IsSecret), "both random Secrets are Mage Secrets");
        Check(p.UsedMana == 0, "the random Secrets are cast for free (no hand payment)");
        Check(TitanRules.AllAbilitiesUsed(titan) && ((int)titan[UsedTag] & DoubledBit) != 0, "all three abilities used; Norgannon stays in the doubled state");

        // Different order: Ancient Knowledge first at +1; then the other abilities are doubled (10 damage; 2 Secrets).
        var g2 = NewGame(CardClass.MAGE, CardClass.WARRIOR, 37, p1Hand: new[] { Norgannon }, p2Hand: new[] { Ogre }, p1Deck: new[] { ArcaneIntellect, Fireball, Yeti, Croc });
        var p2 = g2.Player1;
        var n2 = Play(g2, p2, Norgannon);
        Use(g2, n2.Id, NorgT2);
        Check(p2.Opponent.HandZone.Single(c => c.Card.Id == Ogre).Cost == 7, "Ancient Knowledge used first taxes enemy cards by only (1)");
        End(g2); End(g2);
        Use(g2, n2.Id, NorgT);
        int[] targets2 = Offers(g2);
        Check(targets2.Contains(p2.Hero.Id) && targets2.Contains(p2.Opponent.Hero.Id), "doubled Progenitor's Power can still target any character");
        Pick(g2, p2.Opponent.Hero.Id);
        Check(p2.Opponent.Hero.Damage == 10, "the second used ability is doubled: Progenitor's Power deals 10 damage");
        End(g2); End(g2);
        Use(g2, n2.Id, NorgT3);
        Check(p2.SecretZone.Count == 2 && p2.SecretZone.Select(s => s.Card.Id).Distinct().Count() == 2, "the third used ability is doubled: two random Mage Secrets");
        Check(TitanRules.AllAbilitiesUsed(n2), "all three abilities used in the alternate order");
    }

    // ------------------------------------------------------------------ TTN_800 雷霆之神高戈奈斯

    private static void GolgannethCards()
    {
        Check(Cards.FromId("AT_053").HasOverload && Cards.FromId("CORE_EX1_238").HasOverload, "Overload test cards carry the printed Overload tag");

        // Passive: your first spell each turn costs (3) less; the second pays full; the discount returns next turn.
        var g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, 37, p1Hand: new[] { Golganneth, Fireball, Fireball, ArcaneIntellect }, p2Hand: new[] { Fireball }, p1Deck: new[] { Yeti, Croc });
        var p = g.Player1;
        var titan = Play(g, p, Golganneth);
        g.AuraUpdate();
        var first = p.HandZone.First(c => c.Card.Id == Fireball);
        var second = p.HandZone.Where(c => c.Card.Id == Fireball).Skip(1).First();
        Check(first.Cost == 1 && second.Cost == 1, "while no spell has been played this turn every spell in hand shows the first-spell -3 discount");
        Check(p.Opponent.HandZone.Single(c => c.Card.Id == Fireball).Cost == 4, "the opponent's hand is not discounted by Golganneth");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        PlayExisting(g, p, first, p.Opponent.Hero);
        Check(p.UsedMana == 1 && p.Opponent.Hero.Damage == 6, "the first spell pays its discounted cost (4 -> 1) and resolves for 6");
        g.AuraUpdate();
        Check(second.Cost == 4, "the second spell this turn pays full cost after the first spell consumed the window");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        PlayExisting(g, p, second, p.Opponent.Hero);
        Check(p.UsedMana == 4 && p.Opponent.Hero.Damage == 12, "the second spell pays 4 and resolves for 6");
        End(g); End(g);
        var third = AddHand(p, Fireball);
        g.AuraUpdate();
        Check(third.Cost == 1, "the first-spell discount returns on the controller's next turn");
        Check(p.Opponent.HandZone.Single(c => c.Card.Id == Fireball).Cost == 4, "the opponent's spell stays full cost");
        titan.Silence();
        g.AuraUpdate();
        Check(third.Cost == 4, "silencing Golganneth removes the first-spell aura");

        // Roaring Oceans: 3 damage to all enemies, restore 6 Health to all friendly characters (capped at max Health).
        var g2 = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, 37, p1Hand: new[] { Golganneth });
        var p2 = g2.Player1;
        var friend = Place(p2, Yeti); friend.Damage = 4; // 4/5 -> current 1 Health
        var enemyHigh = Place(p2.Opponent, Ogre); // 6/7 -> 6/4 after 3
        var enemyCroc = Place(p2.Opponent, Wisp); // 1/1 -> dies to 3
        p2.Hero.Damage = 10;
        var golg = Play(g2, p2, Golganneth);
        Use(g2, golg.Id, GolgT);
        Check(p2.Opponent.Hero.Damage == 3 && enemyHigh.Damage == 3 && enemyCroc.Zone == p2.Opponent.GraveyardZone,
            "Roaring Oceans deals 3 to the enemy hero, every enemy minion and kills a 1-Health minion");
        Check(p2.Hero.Health == 26 && friend.Health == 5 && golg.Health == 7,
            "Roaring Oceans restores 6 to the friendly hero (capped where needed), the damaged Yeti (full 5) and Golganneth");

        // Lord of Skies: 20 damage to another minion; never self; friendly or enemy minions are legal.
        var g3 = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, 37, p1Hand: new[] { Golganneth });
        var p3 = g3.Player1;
        var ally = Place(p3, Yeti);
        var victim = Place(p3.Opponent, Ogre);
        var golg3 = Play(g3, p3, Golganneth);
        Activate(g3, golg3.Id);
        Check(Offers(g3).Select(id => g3.IdEntityDic[id].Card.Id).SequenceEqual(new[] { GolgT, GolgT2, GolgT3 }), "with another minion present all three abilities are offered");
        PickAbility(g3, GolgT2);
        int[] lordTargets = Offers(g3);
        Check(lordTargets.Contains(ally.Id) && lordTargets.Contains(victim.Id) && !lordTargets.Contains(golg3.Id),
            "Lord of Skies offers every other minion (friendly and enemy) and never Golganneth itself");
        Pick(g3, victim.Id);
        Check(victim.Zone == p3.Opponent.GraveyardZone && ally.Health == 5 && golg3.Health == 7,
            "20 damage destroys the chosen enemy Ogre; no other minion is damaged");
        var g4 = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, 37, p1Hand: new[] { Golganneth });
        var p4 = g4.Player1;
        var solo = Play(g4, p4, Golganneth);
        Activate(g4, solo.Id);
        Check(Offers(g4).Select(id => g4.IdEntityDic[id].Card.Id).SequenceEqual(new[] { GolgT, GolgT3 }),
            "with no other minion Lord of Skies is not offered (target-requiring ability unavailable)");
        while (g4.GetPendingDecisions().Any()) Pick(g4, FirstOffer(g4));

        // Shargahn's Wrath: draw 3 Overload cards, skipping non-Overload cards.
        var deck = new[] { Yeti, "AT_053", Fireball, "CORE_EX1_238", Croc, "AT_053", Ogre, ArcaneIntellect };
        var g5 = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, 37, p1Hand: new[] { Golganneth }, p1Deck: deck);
        var p5 = g5.Player1;
        var golg5 = Play(g5, p5, Golganneth);
        Use(g5, golg5.Id, GolgT3);
        Check(p5.HandZone.Count(c => c.Card.HasOverload) == 3 && p5.HandZone.All(c => c.Card.HasOverload),
            "Shargahn's Wrath draws exactly three physical Overload cards");
        Check(p5.HandZone.Select(c => c.Card.Id).OrderBy(id => id).SequenceEqual(new[] { "AT_053", "AT_053", "CORE_EX1_238" }.OrderBy(id => id)),
            "the three Overload cards in hand are the three that were in the deck");
        Check(p5.DeckZone.Count == 5 && p5.DeckZone.All(c => !c.Card.HasOverload),
            "all five non-Overload cards remain in the deck");
        var g6 = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, 37, p1Hand: new[] { Golganneth }, p1Deck: new[] { Yeti, Fireball, Croc, ArcaneIntellect });
        var p6 = g6.Player1;
        var golg6 = Play(g6, p6, Golganneth);
        Use(g6, golg6.Id, GolgT3);
        Check(p6.HandZone.Count == 0 && p6.DeckZone.Count == 4, "with no Overload card in the deck Shargahn's Wrath draws nothing");
    }

    // ------------------------------------------------------------------ TTN_092 复仇者阿格拉玛

    private static void AggramarCards()
    {
        // Battlecry equips 3/3 Taeshalach; each ability grants the weapon its printed enchantment.
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, 37, p1Hand: new[] { Aggramar }, p1Deck: new[] { Yeti, Croc, Ogre, Wisp, Yeti });
        var p = g.Player1;
        var enemyOgre = Place(p.Opponent, Ogre);
        var titan = Play(g, p, Aggramar);
        Weapon weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "TTN_092t" && weapon.AttackDamage == 3 && weapon.Durability == 3,
            "Battlecry equips a 3/3 Taeshalach");
        Check(p.HandZone.Count == 0 && p.BoardZone.Count == 1, "no draw or summon from the Battlecry itself");

        // Turn 1: Commanding Presence -> weapon gets TTN_092e2; attacking summons a 3/3 Taunt Enforcer.
        Use(g, titan.Id, AgrT2);
        Check(weapon.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_092e2") == true, "Commanding Presence attaches TTN_092e2 to the equipped weapon");
        AttackHero(g, p, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "the 3-Attack Taeshalach deals 3 to the enemy hero");
        Minion enforcer = p.BoardZone.FirstOrDefault(m => m.Card.Id == "TTN_092e2t");
        Check(enforcer != null && enforcer.AttackDamage == 3 && enforcer.Health == 3 && enforcer.HasTaunt && enforcer.Controller == p,
            "after the hero attacks TTN_092e2 summons a friendly 3/3 Taunt Vry'kul Enforcer");
        Check(p.HandZone.Count == 0 && weapon.Durability == 2, "the trigger draws nothing and the weapon lost one Durability");
        End(g); End(g);

        // Turn 2: Swift Slash -> weapon +2 Attack and Immune while attacking; the hero takes no retaliation while attacking.
        Use(g, titan.Id, AgrT3);
        Check(weapon.AttackDamage == 5 && weapon.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_092e3") == true, "Swift Slash gives the weapon +2 Attack (+3 -> 5) and TTN_092e3");
        AttackHero(g, p, enemyOgre);
        Check(p.Hero.Damage == 0 && enemyOgre.Damage == 5 && enemyOgre.Health == 2,
            "the hero is Immune while attacking (takes 0 retaliation from the 6-Attack Ogre) and deals 5 to it");
        Check(p.BoardZone.Count(m => m.Card.Id == "TTN_092e2t") == 2, "the earlier Commanding trigger still summons an Enforcer on the second attack");
        End(g); End(g);

        // Turn 3: Maintain Order -> weapon gets TTN_092e; the final-durability attack still draws before the weapon breaks.
        Use(g, titan.Id, AgrT);
        Check(weapon.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_092e") == true, "Maintain Order attaches TTN_092e to the equipped weapon");
        int deckBefore = p.DeckZone.Count;
        int handBefore = p.HandZone.Count;
        AttackHero(g, p, p.Opponent.Hero);
        Check(p.HandZone.Count == handBefore + 1 && p.DeckZone.Count == deckBefore - 1 && p.HandZone.All(c => c.Card.Id != "TTN_092t" && c.Card.Id != Aggramar),
            "after the hero attacks TTN_092e draws a deck card even on the weapon's final Durability point");
        Check(p.Opponent.Hero.Damage == 8 && p.Hero.Weapon == null && weapon.Durability <= 0,
            "the 5-Attack hero hits for 5 and the 1-Durability weapon breaks after the attack");
        Check(TitanRules.AllAbilitiesUsed(titan) && !TitanRules.BlocksAttack(titan), "all three Aggramar abilities used");

        // No weapon equipped: the abilities still resolve (spend their slot/action) but grant nothing and create no weapon.
        var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE, 37, p1Hand: new[] { Aggramar }, p1Deck: new[] { Yeti, Croc });
        var p2 = g2.Player1;
        var a2 = Play(g2, p2, Aggramar);
        p2.Hero.RemoveWeapon();
        Check(p2.Hero.Weapon == null, "weapon removed before activating the abilities");
        Use(g2, a2.Id, AgrT);
        End(g2); End(g2);
        Use(g2, a2.Id, AgrT2);
        End(g2); End(g2);
        Use(g2, a2.Id, AgrT3);
        Check(p2.Hero.Weapon == null && TitanRules.AllAbilitiesUsed(a2) && p2.BoardZone.Count == 1,
            "without a weapon each ability is usable and fizzles: no weapon, no Enforcer, no draw");
        End(g2); End(g2);
        AttackWithOption(g2, a2, p2.Opponent.Hero);
        Check(p2.Opponent.Hero.Damage == 3, "the 3-Attack Aggramar can attack normally after using all three abilities");

        // Full board: the attack trigger fires but cannot summon an Enforcer.
        var g3 = NewGame(CardClass.HUNTER, CardClass.MAGE, 37, p1Hand: new[] { Aggramar });
        var p3 = g3.Player1;
        var a3 = Play(g3, p3, Aggramar);
        for (int i = 0; i < 6; i++) Place(p3, Wisp);
        Use(g3, a3.Id, AgrT2);
        AttackHero(g3, p3, p3.Opponent.Hero);
        Check(p3.BoardZone.Count == 7 && p3.BoardZone.Count(m => m.Card.Id == "TTN_092e2t") == 0,
            "with a full friendly board Commanding's attack trigger does not summon an Enforcer");
    }

    // ------------------------------------------------------------------ TTN_721 终极V-07-TR-0N

    private static void VoltronCards()
    {
        // Attach the Cannons! repeats in full on one other random friendly minion: both gain +2/+1 and two 4-damage
        // random-enemy hits resolve; total enemy health lost is 8 (no friendly damage).
        var g = NewGame(CardClass.ROGUE, CardClass.MAGE, 37, p1Hand: new[] { Voltron });
        var p = g.Player1;
        var ally1 = Place(p, Yeti);  // 4/5
        var ally2 = Place(p, Croc);  // 2/3
        var enemy1 = Place(p.Opponent, "EX1_298"); // Ragnaros 8/8
        var enemy2 = Place(p.Opponent, "EX1_298");
        var volt = Play(g, p, Voltron);
        int enemyHpBefore = p.Opponent.Hero.Health + enemy1.Health + enemy2.Health;
        Use(g, volt.Id, VoltT);
        Check(volt.AttackDamage == 5 && volt.Health == 6, "Voltron gains +2/+1 from Attach the Cannons! (3/5 -> 5/6)");
        int buffed = (ally1.AttackDamage == 6 && ally1.Health == 6 && ally2.AttackDamage == 2 && ally2.Health == 3 ? 1 : 0)
            + (ally2.AttackDamage == 4 && ally2.Health == 4 && ally1.AttackDamage == 4 && ally1.Health == 5 ? 1 : 0);
        Check(buffed == 1, "exactly one random other friendly minion also gained +2/+1; the other is unchanged");
        int enemyHpAfter = p.Opponent.Hero.Health + (enemy1.IsDead ? 0 : enemy1.Health) + (enemy2.IsDead ? 0 : enemy2.Health);
        Check(enemy1.Damage + enemy2.Damage + p.Opponent.Hero.Damage == 8 && enemyHpBefore - enemyHpAfter == 8,
            "the repeated ability deals 4 twice to random enemies (total 8 damage; 8-Health enemies take no overkill)");
        Check(ally1.Damage == 0 && ally2.Damage == 0 && volt.Damage == 0 && p.Hero.Damage == 0, "no friendly character was damaged by the random enemy hits");
        Check(TitanRules.UsedAbilities(volt) == 1 && volt.IsExhausted, "the ability spent Voltron's action");

        // No other friendly minion: the ability resolves once only (single +2/+1, single 4-damage hit = 4).
        var g2 = NewGame(CardClass.ROGUE, CardClass.MAGE, 37, p1Hand: new[] { Voltron });
        var p2 = g2.Player1;
        var v2 = Play(g2, p2, Voltron);
        Use(g2, v2.Id, VoltT);
        Check(v2.AttackDamage == 5 && v2.Health == 6 && p2.Opponent.Hero.Damage == 4 && p2.BoardZone.Count == 1,
            "with no other friendly minion Attach the Cannons! resolves only once (4 damage to the lone enemy hero)");

        // Full Power!: +1/+2 and draw a card, repeated on one random other friendly minion (two draws total).
        var g3 = NewGame(CardClass.ROGUE, CardClass.MAGE, 37, p1Hand: new[] { Voltron }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray());
        var p3 = g3.Player1;
        var a = Place(p3, Croc);
        var b = Place(p3, Ogre);
        var v3 = Play(g3, p3, Voltron);
        Use(g3, v3.Id, VoltT2);
        Check(v3.AttackDamage == 4 && v3.Health == 7, "Full Power! gives Voltron +1/+2 (5/6 -> 4/7 from base 3/5)");
        int buffedOther = (a.AttackDamage == 3 && a.Health == 5 ? 1 : 0) + (b.AttackDamage == 7 && b.Health == 9 ? 1 : 0);
        Check(buffedOther == 1, "exactly one other random friendly minion gained +1/+2");
        Check(p3.HandZone.Count == 2 && p3.DeckZone.Count == 6, "Full Power! draws twice because the draw clause repeats");
        var g4 = NewGame(CardClass.ROGUE, CardClass.MAGE, 37, p1Hand: new[] { Voltron }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray());
        var p4 = g4.Player1;
        var v4 = Play(g4, p4, Voltron);
        Use(g4, v4.Id, VoltT2);
        Check(v4.AttackDamage == 4 && v4.Health == 7 && p4.HandZone.Count == 1, "no other friendly minion: Full Power! draws once only");

        // Maximize Defenses!: +3 Health and Elusive, repeated on one random other friendly minion.
        var g5 = NewGame(CardClass.ROGUE, CardClass.MAGE, 37, p1Hand: new[] { Voltron });
        var p5 = g5.Player1;
        var c1 = Place(p5, Croc);
        var c2 = Place(p5, Ogre);
        var v5 = Play(g5, p5, Voltron);
        Use(g5, v5.Id, VoltT3);
        Check(v5.AttackDamage == 3 && v5.Health == 8 && BonusEffects.Active(v5, BonusEffects.Elusive), "Maximize Defenses! gives Voltron +3 Health and Elusive (3/5 -> 3/8)");
        bool elusive1 = BonusEffects.Active(c1, BonusEffects.Elusive), elusive2 = BonusEffects.Active(c2, BonusEffects.Elusive);
        Check(elusive1 ^ elusive2, "exactly one other random friendly minion gained Elusive");
        Minion chosen = elusive1 ? c1 : c2;
        Check(chosen.Health == (elusive1 ? 6 : 9) && !c1.HasLifeSteal, "the repeated Maximize Defenses! also gave the chosen ally +3 Health");
        var g6 = NewGame(CardClass.ROGUE, CardClass.MAGE, 37, p1Hand: new[] { Voltron });
        var p6 = g6.Player1;
        var v6 = Play(g6, p6, Voltron);
        Use(g6, v6.Id, VoltT3);
        Check(v6.Health == 8 && BonusEffects.Active(v6, BonusEffects.Elusive), "no other friendly minion: Maximize Defenses! applies once");
    }

    // ------------------------------------------------------------------ TTN_960 灭世泰坦萨格拉斯

    private static void SargerasCards()
    {
        // Battlecry opens The Twisting Nether: a 0/1 Untouchable portal that summons two 3/2 Imps at the end of its
        // controller's turn (and only that turn).
        var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, 37, p1Hand: new[] { Sargeras }, p1Deck: new[] { Yeti, Croc });
        var p = g.Player1;
        var titan = Play(g, p, Sargeras);
        Minion portal = p.BoardZone.FirstOrDefault(m => m.Card.Id == Portal);
        Check(portal != null && portal.Untouchable && portal.AttackDamage == 0 && portal.Health == 1, "Battlecry opens a 0/1 Untouchable The Twisting Nether");
        End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == FelblazeImp) == 2 && p.BoardZone.Where(m => m.Card.Id == FelblazeImp).All(m => m.AttackDamage == 3 && m.Health == 2 && m.IsRace(Race.DEMON) && !m.HasTaunt),
            "at the end of Sargeras's controller's turn the portal summons two 3/2 Demon Imps without Taunt");
        End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == FelblazeImp) == 2, "the opponent's turn end does not trigger the portal");
        End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == FelblazeImp) == 4, "the portal triggers again at the end of the next controller turn");
        titan.Destroy();
        g.DeathProcessingAndAuraUpdate();
        End(g);
        End(g);
        Check(!p.BoardZone.Contains(titan) && p.BoardZone.Contains(portal) && p.BoardZone.Count(m => m.Card.Id == FelblazeImp) == 6,
            "the portal persists after Sargeras dies and keeps summoning two Imps each turn");

        // Full board: the portal trigger summons nothing.
        var gFull = NewGame(CardClass.WARLOCK, CardClass.MAGE, 37, p1Hand: new[] { Sargeras });
        var pFull = gFull.Player1;
        Play(gFull, pFull, Sargeras);
        for (int i = 0; i < 5; i++) Place(pFull, Wisp);
        Check(pFull.BoardZone.Count == 7, "board full: Sargeras + portal + five Wisps");
        End(gFull);
        Check(pFull.BoardZone.Count == 7 && pFull.BoardZone.Count(m => m.Card.Id == FelblazeImp) == 0, "a full board prevents both Imp summons but the portal remains");

        // To the Void!: send all other minions into the Twisting Nether (removed from game, no deaths/Deathrattles);
        // Sargeras and the Untouchable portal stay.
        var gVoid = NewGame(CardClass.WARLOCK, CardClass.MAGE, 37, p1Hand: new[] { Sargeras });
        var pVoid = gVoid.Player1;
        var ally = Place(pVoid, Yeti);
        var enemy = Place(pVoid.Opponent, Ogre);
        var leper = Place(pVoid.Opponent, "EX1_029"); // Leper Gnome: Deathrattle deal 2 to enemy hero
        int enemyHeroHealth = pVoid.Opponent.Hero.Health;
        var sVoid = Play(gVoid, pVoid, Sargeras);
        Minion portalVoid = pVoid.BoardZone.Single(m => m.Card.Id == Portal);
        Use(gVoid, sVoid.Id, SargT);
        Check(pVoid.BoardZone.Count == 2 && pVoid.BoardZone.Contains(sVoid) && pVoid.BoardZone.Contains(portalVoid) && pVoid.Opponent.BoardZone.IsEmpty,
            "To the Void! leaves only Sargeras and the Untouchable portal on the board");
        Check(new[] { ally, enemy, leper }.All(m => m.Zone == m.Controller.SetasideZone && m[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME),
            "all other minions are removed from the game (setaside + REMOVEDFROMGAME)");
        Check(pVoid.GraveyardZone.IsEmpty && pVoid.Opponent.GraveyardZone.IsEmpty && pVoid.Opponent.Hero.Health == enemyHeroHealth,
            "no minion died and the Leper Gnome Deathrattle did not trigger");

        // Inferno! without Legion Invasion summons two 6/6 Infernals (Demons, no Taunt).
        var gInf = NewGame(CardClass.WARLOCK, CardClass.MAGE, 37, p1Hand: new[] { Sargeras });
        var pInf = gInf.Player1;
        var sInf = Play(gInf, pInf, Sargeras);
        Use(gInf, sInf.Id, SargT2);
        Minion[] infernals = pInf.BoardZone.Where(m => m.Card.Id == Infernal).ToArray();
        Check(infernals.Length == 2 && infernals.All(m => m.AttackDamage == 6 && m.Health == 6 && m.IsRace(Race.DEMON) && !m.HasTaunt),
            "Inferno! summons two 6/6 Demon Infernals without Taunt before Legion Invasion");
        Check(pInf.BoardZone.Count == 4, "Sargeras + portal + two Infernals fill the board without displacing anything");

        // Legion Invasion!: future Demons summoned from the Twisting Nether get +2 Health and Taunt. The portal's next
        // end-of-turn Imps become 3/4 Taunt Demons, and Inferno!'s Infernals become 6/8 Taunt Demons.
        var gLeg = NewGame(CardClass.WARLOCK, CardClass.MAGE, 37, p1Hand: new[] { Sargeras });
        var pLeg = gLeg.Player1;
        var sLeg = Play(gLeg, pLeg, Sargeras);
        Use(gLeg, sLeg.Id, SargT3);
        Check(pLeg.AppliedEnchantments.Any(e => e.Card.Id == "TTN_960t4e2"), "Legion Invasion! attaches the persistent TTN_960t4e2 marker to the controller");
        End(gLeg);
        Minion[] imps = pLeg.BoardZone.Where(m => m.Card.Id == FelblazeImp).ToArray();
        Check(imps.Length == 2 && imps.All(m => m.AttackDamage == 3 && m.Health == 4 && m.HasTaunt && m.IsRace(Race.DEMON) && m.AppliedEnchantments.Any(e => e.Card.Id == "TTN_960t4e")),
            "Legion Invasion! buffs the next portal Imps to 3/4 Taunt Demons with TTN_960t4e");
        End(gLeg);
        Check(pLeg.BoardZone.Count(m => m.Card.Id == FelblazeImp) == 2, "only controller turn ends summon from the portal");
        // Now it is pLeg's turn again: two Imps + Sargeras + portal = 4 bodies, room for two Infernals.
        Use(gLeg, sLeg.Id, SargT2);
        Minion[] buffedInfernals = pLeg.BoardZone.Where(m => m.Card.Id == Infernal).ToArray();
        Check(buffedInfernals.Length == 2 && buffedInfernals.All(m => m.AttackDamage == 6 && m.Health == 8 && m.HasTaunt),
            "Legion Invasion! also buffs Inferno!'s Infernals to 6/8 Taunt Demons");
        End(gLeg);
        Check(pLeg.BoardZone.Count == 7 && pLeg.BoardZone.Count(m => m.Card.Id == FelblazeImp) == 3 && pLeg.BoardZone.Last().Card.Id == FelblazeImp,
            "with one free slot the buffed portal summons only one more 3/4 Taunt Imp and fills the board");

        // Brann: the Battlecry repeats and opens a second portal.
        var gBrann = NewGame(CardClass.WARLOCK, CardClass.MAGE, 37, p1Hand: new[] { Sargeras });
        var pBrann = gBrann.Player1;
        Place(pBrann, "LOE_077"); // Brann Bronzebeard
        Play(gBrann, pBrann, Sargeras);
        Check(pBrann.BoardZone.Count(m => m.Card.Id == Portal) == 2, "Brann repeats Sargeras's Battlecry: two portals open");
    }

    // ------------------------------------------------------------------ TTN_858 维和者阿米图斯

    private static void AmitusCards()
    {
        // Passive damage cap: friendly minions take at most 2 per damage event; enemy minions are uncapped.
        var g = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var p = g.Player1;
        var friendYeti = Place(p, Yeti);          // 4/5
        var friendOgre = Place(p, Ogre);          // 6/7
        var friendCroc = Place(p, Croc);          // 2/3
        var enemyOgre = Place(p.Opponent, Ogre);  // 6/7
        var amitus = Play(g, p, Amitus);
        Hit(g, p, amitus, friendYeti, 5);
        Check(friendYeti.Damage == 2 && friendYeti.Health == 3, "a 5-damage hit on a friendly Yeti is capped to 2 (Health 5 -> 3)");
        Hit(g, p, amitus, friendYeti, 1);
        Check(friendYeti.Damage == 3, "a 1-damage hit is unchanged (not rounded up to 2)");
        Hit(g, p, amitus, friendOgre, 3);
        Hit(g, p, amitus, friendOgre, 3);
        Check(friendOgre.Damage == 4, "two separate 3-damage hits each cap to 2 (total 4, not 6): the cap is per damage event");
        Hit(g, p, amitus, friendCroc, 10);
        Check(friendCroc.Damage == 2 && friendCroc.Health == 1, "a 10-damage hit is capped to 2 on a 2/3 friendly minion");
        Hit(g, p, amitus, enemyOgre, 5);
        Check(enemyOgre.Damage == 5 && enemyOgre.Health == 2, "enemy minions are not capped by Amitus (5 damage to enemy Ogre)");
        Hit(g, p, amitus, amitus, 5);
        Check(amitus.Damage == 2 && amitus.Health == 6, "Amitus's own minion body is capped to 2 as well (1/8 -> 1/6)");

        // AoE: every friendly minion is capped separately; the enemy Ogre takes the full 5.
        var gAoe = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var pAoe = gAoe.Player1;
        var aY = Place(pAoe, Yeti); var aO = Place(pAoe, Ogre); var eO = Place(pAoe.Opponent, Ogre);
        var aT = Play(gAoe, pAoe, Amitus);
        new DamageTask(5, EntityType.ALLMINIONS).Process(gAoe, pAoe, aT, null, new TaskStack());
        gAoe.DeathProcessingAndAuraUpdate();
        Check(aT.Damage == 2 && aY.Damage == 2 && aO.Damage == 2 && eO.Damage == 5,
            "an AoE 5-damage wave is capped to 2 for every friendly minion and deals full 5 to the enemy minion");

        // Silence removes the cap; killing Amitus removes the cap; a copied Amitus still provides it.
        var gSil = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var pSil = gSil.Player1;
        var target = Place(pSil, Ogre);
        var silAmitus = Play(gSil, pSil, Amitus);
        Hit(gSil, pSil, silAmitus, target, 5);
        Check(target.Damage == 2, "cap active before Silence");
        silAmitus.Silence();
        gSil.AuraUpdate();
        Hit(gSil, pSil, silAmitus, target, 5);
        Check(target.Damage == 7, "after Amitus is Silenced the next 5-damage hit is uncapped");
        var gDead = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var pDead = gDead.Player1;
        var targetDead = Place(pDead, Ogre);
        var deadAmitus = Play(gDead, pDead, Amitus);
        deadAmitus.Destroy();
        gDead.DeathProcessingAndAuraUpdate();
        Hit(gDead, pDead, deadAmitus, targetDead, 5);
        Check(targetDead.Damage == 5, "after Amitus dies the damage cap is gone");

        // Combat damage is also a single damage event and is capped on friendly minions.
        var gCombat = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var pCombat = gCombat.Player1;
        var defender = Place(pCombat.Opponent, Ogre); // 6/7 attacks into our Yeti
        var yeti = Place(pCombat, Yeti);              // 4/5
        Place(pCombat, Amitus);                       // Amitus on board; Yeti is the only attack target? Ogre is enemy, Yeti friendly
        // Make the enemy Ogre attack our Yeti: a minion can attack a friendly minion only if forced, so let our Yeti
        // attack the enemy Ogre instead: the Ogre's 6 retaliation is capped to 2 on our Yeti.
        End(gCombat); End(gCombat); // Yeti has summoning sickness on the turn it is placed; attack on our next turn
        AttackWithOption(gCombat, yeti, defender);
        Check(yeti.Damage == 2 && defender.Damage == 4, "combat retaliation of 6 to our attacking Yeti is capped to 2; the enemy Ogre takes the full 4");

        // Reinforced: draw 2 physical minions (skipping non-minions) and set their Attack, Health and Cost to 2.
        var deck = new[] { Fireball, Yeti, Croc, ArcaneIntellect, Ogre, "CS2_106" };
        var gR = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus }, p1Deck: deck);
        var pR = gR.Player1;
        var aR = Play(gR, pR, Amitus);
        Minion[] deckMinions = pR.DeckZone.OfType<Minion>().ToArray();
        var rng = gR.Random.Clone();
        Minion expectFirst = deckMinions[rng.Next(deckMinions.Length)];
        Minion[] remaining = deckMinions.Where(m => m.Id != expectFirst.Id).ToArray();
        Minion expectSecond = remaining[rng.Next(remaining.Length)];
        Use(gR, aR.Id, AmitT);
        Check(pR.HandZone.Count == 2 && pR.HandZone.OfType<Minion>().Select(m => m.Id).OrderBy(id => id).SequenceEqual(new[] { expectFirst.Id, expectSecond.Id }.OrderBy(id => id)),
            "Reinforced draws two random physical minions from the deck, skipping spells/weapons");
        Check(pR.HandZone.OfType<Minion>().All(m => m.AttackDamage == 2 && m.Health == 2 && m.Cost == 2 && m.BaseHealth == 2),
            "the two drawn minions have Attack 2, Health 2 and Cost 2 in hand");
        Check(pR.DeckZone.Count == 4 && pR.DeckZone.Any(c => c.Card.Id == Fireball) && pR.DeckZone.Any(c => c.Card.Id == ArcaneIntellect) && pR.DeckZone.Any(c => c.Card.Id == "CS2_106"),
            "the four non-minion cards remain in the deck");
        var gFullHand = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus }, p1Deck: new[] { Ogre, Ogre, Yeti });
        var pFH = gFullHand.Player1;
        var aFH = Play(gFullHand, pFH, Amitus);
        while (pFH.HandZone.Count < 10) AddHand(pFH, Yeti);
        Use(gFullHand, aFH.Id, AmitT);
        Check(pFH.HandZone.Count == 10 && pFH.DeckZone.Count == 1 && pFH.GraveyardZone.Count == 2 && pFH.HandZone.All(c => c.Card.Id == Yeti),
            "a full hand burns both drawn minions without overflowing (no modified card enters hand)");

        // Empowered: other friendly minions +2/+2; Amitus itself and enemy minions are excluded.
        var gE = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var pE = gE.Player1;
        var eAlly = Place(pE, Yeti); var eAlly2 = Place(pE, Croc); var eEnemy = Place(pE.Opponent, Ogre);
        var aE = Play(gE, pE, Amitus);
        Use(gE, aE.Id, AmitT2);
        Check(eAlly.AttackDamage == 6 && eAlly.Health == 7 && eAlly2.AttackDamage == 4 && eAlly2.Health == 5, "Empowered gives other friendly minions +2/+2 (Yeti 4/5 -> 6/7, Croc 2/3 -> 4/5)");
        Check(aE.AttackDamage == 1 && aE.Health == 8 && eEnemy.AttackDamage == 6 && eEnemy.Health == 7, "Empowered excludes Amitus itself and enemy minions");

        // Pacified: set all enemy minions' Attack and Health to 2 (damage cleared); friendly minions untouched.
        var gP = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var pP = gP.Player1;
        var pac1 = Place(pP.Opponent, Ogre); pac1.Damage = 3; // 6/7 with 3 damage -> current 4
        var pac2 = Place(pP.Opponent, Yeti);
        var pAlly = Place(pP, Ogre);
        var aP = Play(gP, pP, Amitus);
        Use(gP, aP.Id, AmitT3);
        Check(pac1.AttackDamage == 2 && pac1.Health == 2 && pac1.Damage == 0 && pac2.AttackDamage == 2 && pac2.Health == 2,
            "Pacified sets every enemy minion to 2/2 and clears the damaged Ogre's damage");
        Check(pAlly.AttackDamage == 6 && pAlly.Health == 7 && aP.AttackDamage == 1 && aP.Health == 8, "Pacified leaves friendly minions untouched");
    }

    // ------------------------------------------------------------------ TTN_737 兵主

    private static void PrimusCards()
    {
        // Blood Rune: destroy an enemy minion, Primus and our hero gain its current Health; then Discover a Blood-rune card.
        var g = NewGame(CardClass.DEATHKNIGHT, CardClass.WARRIOR, 37, p1Hand: new[] { Primus }, p2Hand: new[] { Ogre }, p1Deck: new[] { Yeti, Croc });
        var p = g.Player1;
        var victim = Place(p.Opponent, Ogre);
        victim.Damage = 2; // current Health 5
        var titan = Play(g, p, Primus);
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { PrimT, PrimT2, PrimT3 }), "with an enemy minion all three rune abilities are offered");
        PickAbility(g, PrimT);
        Check(Offers(g).SequenceEqual(new[] { victim.Id }), "Runes of Blood targets the enemy minion");
        Pick(g, victim.Id);
        int[] bloodOffers = Offers(g);
        Check(bloodOffers.Length == 3 && bloodOffers.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3,
            "after Blood Rune, Discover offers three distinct cards");
        Check(bloodOffers.All(id => g.IdEntityDic[id].Card[GameTag.COST_BLOOD] > 0 && g.IdEntityDic[id].Card.Class == CardClass.DEATHKNIGHT),
            "every Blood-rune Discover offer is a Death Knight card carrying the Blood rune");
        int bloodChosenId = bloodOffers[0]; string bloodChosenCard = g.IdEntityDic[bloodChosenId].Card.Id;
        Pick(g, bloodChosenId);
        Check(p.HandZone.Any(c => c.Card.Id == bloodChosenCard), "the discovered Blood-rune card is added to hand");
        Check(victim.Zone == p.Opponent.GraveyardZone, "Runes of Blood destroys the chosen enemy minion");
        Check(titan.BaseHealth == 14 && titan.Health == 14, "Runes of Blood gives the Primus the destroyed minion's current 5 Health (9 -> 14)");
        Check(p.Hero.BaseHealth == 35 && p.Hero.Health == 35, "Runes of Blood gives our hero the destroyed minion's current 5 Health (30 -> 35)");

        // Next turn: Unholy rune summons two 3/3 Taunt Reborn Undead and Discovers an Unholy-rune card.
        End(g); End(g);
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { PrimT2, PrimT3 }), "the used Blood Rune is no longer offered");
        PickAbility(g, PrimT2);
        Minion[] servants = p.BoardZone.Where(m => m.Card.Id == PrimServant).ToArray();
        Check(servants.Length == 2 && servants.All(m => m.AttackDamage == 3 && m.Health == 3 && m.HasTaunt && m[GameTag.REBORN] == 1 && m.IsRace(Race.UNDEAD)),
            "Runes of the Unholy summons two 3/3 Undead with Taunt and Reborn");
        int[] unholyOffers = Offers(g);
        Check(unholyOffers.Length == 3 && unholyOffers.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3, "Unholy Rune Discover offers three distinct cards");
        Check(unholyOffers.All(id => g.IdEntityDic[id].Card[GameTag.COST_UNHOLY] > 0 && g.IdEntityDic[id].Card.Class == CardClass.DEATHKNIGHT),
            "every Unholy-rune Discover offer is a Death Knight card carrying the Unholy rune");
        string unholyChosen = g.IdEntityDic[unholyOffers[0]].Card.Id;
        Pick(g, unholyOffers[0]);
        Check(p.HandZone.Any(c => c.Card.Id == unholyChosen), "the discovered Unholy-rune card is added to hand");

        // Next turn: Frost rune gives the next spell -3 Cost and Spell Damage +3 and Discovers a Frost-rune card.
        End(g); End(g);
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { PrimT3 }), "only the remaining Frost Rune is offered");
        PickAbility(g, PrimT3);
        int[] frostOffers = Offers(g);
        Check(frostOffers.Length == 3 && frostOffers.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3, "Frost Rune Discover offers three distinct cards");
        Check(frostOffers.All(id => g.IdEntityDic[id].Card[GameTag.COST_FROST] > 0 && g.IdEntityDic[id].Card.Class == CardClass.DEATHKNIGHT),
            "every Frost-rune Discover offer is a Death Knight card carrying the Frost rune");
        Pick(g, frostOffers[0]);
        var fireball = AddHand(p, Fireball);
        g.AuraUpdate();
        Check(fireball.Cost == 1, "Runes of Frost makes the next spell cost (3) less (Fireball 4 -> 1)");
        var enemyHero = p.Opponent.Hero;
        int enemyBefore = enemyHero.Health;
        PlayExisting(g, p, fireball, enemyHero);
        Check(enemyBefore - enemyHero.Health == 9, "the next spell deals 6 + Spell Damage 3 = 9 damage");
        var secondSpell = AddHand(p, Fireball);
        g.AuraUpdate();
        Check(secondSpell.Cost == 4, "the Frost discount/Spell Damage is consumed by the next spell");
        PlayExisting(g, p, secondSpell, enemyHero);
        Check(enemyHero.Damage == 15, "the following Fireball deals the normal 6 damage (total 15)");
        Check(TitanRules.AllAbilitiesUsed(titan), "all three Primus runes used");

        // No enemy minion: Blood Rune is unavailable; only Unholy and Frost are offered.
        var g2 = NewGame(CardClass.DEATHKNIGHT, CardClass.WARRIOR, 37, p1Hand: new[] { Primus }, p1Deck: new[] { Yeti, Croc });
        var p2 = g2.Player1;
        var p2Titan = Play(g2, p2, Primus);
        Activate(g2, p2Titan.Id);
        Check(Offers(g2).Select(id => g2.IdEntityDic[id].Card.Id).SequenceEqual(new[] { PrimT2, PrimT3 }), "without an enemy minion Runes of Blood is not offered");
        PickAbility(g2, PrimT2);
        Check(Offers(g2).Length == 3 && Offers(g2).All(id => g2.IdEntityDic[id].Card[GameTag.COST_UNHOLY] > 0), "Unholy Rune still Discovers an Unholy-rune card");
    }

    // ------------------------------------------------------------------ TTN_862 翠绿之星阿古斯

    private static void ArgusCards()
    {
        var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, 37);
        var p = g.Player1;
        var farLeft = Place(p, Yeti);
        var left = Place(p, Ogre);
        var argus = Place(p, Argus);
        var right = Place(p, Croc);
        var farRight = Place(p, Wisp);
        Check(left.IsRush && !left.HasLifeSteal && !farLeft.IsRush && !farLeft.HasLifeSteal,
            "only the immediate left neighbour has Rush (the far-left minion has neither keyword)");
        Check(right.HasLifeSteal && !right.IsRush && !farRight.HasLifeSteal && !farRight.IsRush,
            "only the immediate right neighbour has Lifesteal (the far-right minion has neither keyword)");
        Check(!argus.IsRush && !argus.HasLifeSteal, "Argus does not grant itself Rush or Lifesteal");

        // Dynamic positions: inserting a minion immediately left of Argus moves Rush to it and removes it from the old neighbour.
        var inserted = Place(p, Croc, 2); // [farLeft, left, inserted, argus, right, farRight]
        Check(inserted.IsRush && !left.IsRush && right.HasLifeSteal && !farRight.HasLifeSteal,
            "after inserting a minion between left and Argus, only the new immediate left neighbour has Rush; the right side is unchanged");
        // Death of the right neighbour passes Lifesteal to the next minion on the right.
        right.Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(farRight.HasLifeSteal && !inserted.HasLifeSteal, "when the right neighbour dies, the next minion on the right inherits Lifesteal");
        // Silence of Argus removes its positional aura.
        argus.Silence();
        g.DeathProcessingAndAuraUpdate();
        Check(!inserted.IsRush && !farRight.HasLifeSteal, "a Silenced Argus no longer grants Rush or Lifesteal");

        // Death of Argus removes the aura; a copied Argus carries its own aura.
        var g2 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, 37);
        var p2 = g2.Player1;
        var l2 = Place(p2, Yeti); var a2 = Place(p2, Argus); var r2 = Place(p2, Croc);
        Check(l2.IsRush && r2.HasLifeSteal, "positional aura active before Argus dies");
        var copy = (Minion)Generic.Copy(p2, p2.Hero, a2, Zone.PLAY, preserveBoardMinionState: true);
        g2.DeathProcessingAndAuraUpdate();
        Check(copy != null && copy.Card.Id == Argus && copy.Id != a2.Id, "a second Argus body can be copied onto the board");
        Check(r2.IsRush && r2.HasLifeSteal, "the copied Argus enters to the right of r2: r2 is its left neighbour (Rush) and still the original's right neighbour (Lifesteal)");
        a2.Destroy();
        g2.DeathProcessingAndAuraUpdate();
        Check(!l2.IsRush && r2.IsRush && !r2.HasLifeSteal && copy.Zone == p2.BoardZone,
            "after the original Argus dies the old left neighbour loses Rush; the copy keeps its own left-side Rush aura and the original's Lifesteal is gone");
        var tail = Place(p2, Wisp);
        Check(tail.HasLifeSteal, "a new minion to the right of the copied Argus gains Lifesteal from the copy");
        copy.Destroy();
        g2.DeathProcessingAndAuraUpdate();
        Check(!r2.IsRush && !tail.HasLifeSteal && !l2.IsRush, "when the last Argus dies all positional keywords disappear");

        // Crystal Carving: Discover a Deathrattle minion (DH or Neutral) and discount it by 3 in hand.
        var g3 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, 37, p1Hand: new[] { Argus });
        var p3 = g3.Player1;
        var a3 = Play(g3, p3, Argus);
        Use(g3, a3.Id, ArgT);
        int[] drOffers = Offers(g3);
        Check(drOffers.Length == 3 && drOffers.Select(id => g3.IdEntityDic[id].Card.Id).Distinct().Count() == 3,
            "Crystal Carving offers three distinct Discover choices");
        foreach (int id in drOffers)
        {
            Card c = g3.IdEntityDic[id].Card;
            Check(c.Type == CardType.MINION && c[GameTag.DEATHRATTLE] > 0 && (c.Class == CardClass.DEMONHUNTER || c.Class == CardClass.NEUTRAL),
                "Crystal Carving offers only Deathrattle minions legal for Demon Hunter (class + Neutral): " + c.Id + "/" + c.Class);
        }
        int drPickId = drOffers[0];
        int baseCost = g3.IdEntityDic[drPickId].Card.Cost;
        string drCardId = g3.IdEntityDic[drPickId].Card.Id;
        Pick(g3, drPickId);
        IPlayable drInHand = p3.HandZone.Single(c => c.Card.Id == drCardId);
        Check(p3.HandZone.Count(c => c.Card.Id == drCardId) == 1 && drInHand.Cost == Math.Max(0, baseCost - 3),
            "the discovered Deathrattle minion enters hand with its Cost reduced by (3) (TTN_862t1e)");

        // Show of Force: reduce all minion cards in hand by 2; spells/weapons and the opponent's hand are untouched.
        var g4 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, 37, p1Hand: new[] { Argus, Ogre, Yeti, Fireball });
        var p4 = g4.Player1;
        var heldOgre = p4.HandZone.Single(c => c.Card.Id == Ogre);
        var heldYeti = p4.HandZone.Single(c => c.Card.Id == Yeti);
        var heldFireball = p4.HandZone.Single(c => c.Card.Id == Fireball);
        var enemyHeld = AddHand(p4.Opponent, Ogre);
        var a4 = Play(g4, p4, Argus);
        Use(g4, a4.Id, ArgT2);
        Check(heldOgre.Cost == 4 && heldYeti.Cost == 2 && heldFireball.Cost == 4 && enemyHeld.Cost == 6,
            "Show of Force reduces friendly hand minions by (2) only (Ogre 6->4, Yeti 4->2; Fireball and enemy Ogre unchanged)");

        // Argunite Army: fill free slots with 2/2 Taunt Elementals; never displace existing minions.
        var g5 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, 37, p1Hand: new[] { Argus });
        var p5 = g5.Player1;
        var a5 = Play(g5, p5, Argus);
        for (int i = 0; i < 4; i++) Place(p5, Wisp);
        Check(p5.BoardZone.Count == 5, "Argus + four Wisps = 2 free slots");
        Use(g5, a5.Id, ArgT3);
        Minion[] els = p5.BoardZone.Where(m => m.Card.Id == CrystalElemental).ToArray();
        Check(p5.BoardZone.Count == 7 && els.Length == 2 && els.All(m => m.AttackDamage == 2 && m.Health == 2 && m.HasTaunt) && p5.BoardZone.Count(m => m.Card.Id == Wisp) == 4,
            "Argunite Army summons only as many 2/2 Taunt Elementals as there are free slots, preserving all existing minions");
        var g6 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, 37, p1Hand: new[] { Argus });
        var p6 = g6.Player1;
        var a6 = Play(g6, p6, Argus);
        Use(g6, a6.Id, ArgT3);
        Minion[] els6 = p6.BoardZone.Where(m => m.Card.Id == CrystalElemental).ToArray();
        Check(els6.Length == 4 && els6.All(m => m.AttackDamage == 2 && m.Health == 2 && m.HasTaunt && m.IsRace(Race.ELEMENTAL)),
            "on an empty board Argunite Army summons four 2/2 Taunt Elementals");
    }

    // ------------------------------------------------------------------ YOG_516 脱困古神尤格-萨隆

    // A game whose random-spell pool contains exactly the listed implemented spells (all other pool members removed),
    // so the two random spells cast after every Yogg ability are deterministic for the test.
    private static Game YoggSpellFixture(int seed, string[] hand, params string[] spellPool)
    {
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed, p1Hand: hand, p1Deck: Enumerable.Repeat(ArcaneIntellect, 14).ToArray());
        var xml = OfflinePoolFixtures.FixtureCatalog(spellPool);
        var rows = xml.Root.Element("Members");
        var selected = rows.Elements("Card").Where(r => spellPool.Contains((string)r.Attribute("cardId"))).ToList();
        Check(selected.Count == spellPool.Distinct().Count(), "spell fixture manifest has every requested spell");
        rows.ReplaceNodes(selected);
        typeof(Game).GetProperty(nameof(Game.OfflinePools)).SetValue(g, OfflinePoolFixtures.Manifest(xml));
        return g;
    }

    private static void YoggCards()
    {
        Check(Cards.FromId(ArcaneIntellect).Type == CardType.SPELL && Cards.FromId(ArcaneIntellect).Implemented, "Arcane Intellect is a targetless implemented spell fixture");

        // Induce Insanity: enemy minions fight each other (Ogre 6/7 attacks Yeti 4/5: Yeti dies, Ogre survives at 3);
        // the friendly side is untouched. After the ability Yogg casts two random spells (two Arcane Intellect draws).
        var g = YoggSpellFixture(37, new[] { Yogg }, ArcaneIntellect);
        var p = g.Player1;
        var enemyOgre = Place(p.Opponent, Ogre);
        var enemyYeti = Place(p.Opponent, Yeti);
        var friendlyYeti = Place(p, Yeti);
        var yogg = Play(g, p, Yogg);
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == 14, "before Induce Insanity the hand is empty and the deck has 14 cards");
        Use(g, yogg.Id, YoggT2);
        Check(enemyOgre.Damage == 4 && enemyOgre.Health == 3 && enemyYeti.Zone == p.Opponent.GraveyardZone,
            "Induce Insanity forces the enemy Ogre to attack the other enemy Yeti (Yeti dies, Ogre drops from 7 to 3 Health)");
        Check(friendlyYeti.Damage == 0 && friendlyYeti.Health == 5 && p.Hero.Damage == 0, "friendly minions and heroes are untouched by Induce Insanity");
        Check(p.HandZone.Count == 4 && p.HandZone.All(c => c.Card.Id == ArcaneIntellect) && p.DeckZone.Count == 10,
            "after the ability Yogg casts two random spells: two Arcane Intellect casts draw 4 cards total");
        Check(p.GraveyardZone.Count(c => c.Card.Id == ArcaneIntellect) == 2, "both random spells went through the real cast path (two Arcane Intellects in the graveyard)");
        Check(TitanRules.UsedAbilities(yogg) == 2 && yogg.Zone == p.BoardZone, "Induce Insanity was slot 2 and Yogg remains on the board");

        // Reign of Chaos: take control of an enemy minion; the chosen minion moves to our board with stats intact.
        var g2 = YoggSpellFixture(37, new[] { Yogg }, ArcaneIntellect);
        var p2 = g2.Player1;
        var victim = Place(p2.Opponent, Ogre);
        var y2 = Play(g2, p2, Yogg);
        Activate(g2, y2.Id);
        Check(Offers(g2).Select(id => g2.IdEntityDic[id].Card.Id).SequenceEqual(new[] { YoggT, YoggT2, YoggT3 }), "with an enemy minion all three Yogg abilities are offered");
        PickAbility(g2, YoggT);
        Check(Offers(g2).SequenceEqual(new[] { victim.Id }), "Reign of Chaos targets the enemy minion");
        Pick(g2, victim.Id);
        Check(victim.Controller == p2 && victim.Zone == p2.BoardZone && victim.AttackDamage == 6 && victim.Health == 7 && p2.Opponent.BoardZone.IsEmpty,
            "Reign of Chaos moves the chosen enemy minion to our board with its stats intact");
        Check(p2.HandZone.Count == 4 && p2.HandZone.All(c => c.Card.Id == ArcaneIntellect), "the after-ability still casts two random spells after taking control");

        // Tentacle Swarm: fill hand with 1/1 Chaotic Tendrils (YOG_514); existing cards stay; then two random spells burn.
        var g3 = YoggSpellFixture(37, new[] { Yogg, Fireball, Yeti }, ArcaneIntellect);
        var p3 = g3.Player1;
        var y3 = Play(g3, p3, Yogg);
        Use(g3, y3.Id, YoggT3);
        Check(p3.HandZone.Count == 10 && p3.HandZone.Count(c => c.Card.Id == "YOG_514") == 8,
            "Tentacle Swarm fills the eight free hand slots with Chaotic Tendrils (the two existing cards stay)");
        Check(p3.HandZone.Where(c => c.Card.Id == "YOG_514").All(c => c.Card.Type == CardType.MINION && ((Minion)c).AttackDamage == 1 && ((Minion)c).Health == 1),
            "Chaotic Tendrils are 1/1 minions");
        Check(p3.HandZone.Any(c => c.Card.Id == Fireball) && p3.HandZone.Any(c => c.Card.Id == Yeti),
            "the pre-existing hand cards are preserved by Tentacle Swarm");
        Check(p3.DeckZone.Count == 10 && p3.GraveyardZone.Count(c => c.Card.Id == ArcaneIntellect) == 6,
            "the two after-ability random spells still cast (2 cards in graveyard) and burn their four drawn cards on a full hand (10 left in deck)");

        // No enemy minion: Reign of Chaos is unavailable; Induce Insanity with a lone enemy minion does nothing.
        var g4 = YoggSpellFixture(37, new[] { Yogg }, ArcaneIntellect);
        var p4 = g4.Player1;
        var y4 = Play(g4, p4, Yogg);
        Activate(g4, y4.Id);
        Check(Offers(g4).Select(id => g4.IdEntityDic[id].Card.Id).SequenceEqual(new[] { YoggT2, YoggT3 }), "without an enemy minion Reign of Chaos is not offered");
        PickAbility(g4, YoggT2);
        Check(p4.HandZone.Count == 4 && p4.Opponent.BoardZone.IsEmpty, "Induce Insanity with no enemy minion still completes and Yogg casts its two random spells");

        // Two spell types in the pool: exactly two random spells are cast, each one of the pool, no target requirement.
        var g5 = YoggSpellFixture(37, new[] { Yogg }, ArcaneIntellect, CoreFireball);
        var p5 = g5.Player1;
        Place(p5.Opponent, Ogre); Place(p5.Opponent, Yeti);
        var y5 = Play(g5, p5, Yogg);
        Use(g5, y5.Id, YoggT2);
        int castSpells = p5.GraveyardZone.Count(c => c.Card.Id == ArcaneIntellect || c.Card.Id == CoreFireball);
        Check(castSpells == 2, "two random spells from the mixed pool are cast (Arcane Intellect / Fireball), including targetless ones");
        Check(TitanRules.UsedAbilities(y5) == 2, "the mixed-pool after-ability did not disturb the Titan used mask");
    }

    // ------------------------------------------------------------------ copy / snapshot / canonical

    private static void CopySnapshotAndCanonical()
    {
        // Norgannon: CloneExact and snapshot preserve the used mask and the doubling flag; the clone's remaining
        // abilities are still doubled and stay independent of the original.
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, 37, p1Hand: new[] { Norgannon }, p2Hand: new[] { Ogre }, p2Deck: Enumerable.Repeat(Croc, 6).ToArray());
        var p = g.Player1;
        var titan = Play(g, p, Norgannon);
        Use(g, titan.Id, NorgT2); // Ancient Knowledge first: not doubled (enemy hand cost 7), arms the flag
        Check(p.Opponent.HandZone.Single(c => c.Card.Id == Ogre).Cost == 7 && ((int)titan[UsedTag] & DoubledBit) != 0,
            "Norgannon used Ancient Knowledge first: +1 tax and the doubling flag is set");
        var clone = g.CloneExact(history: true);
        var cloneTitan = (Minion)clone.IdEntityDic[titan.Id];
        Check(TitanRules.UsedAbilities(cloneTitan) == 2 && ((int)cloneTitan[UsedTag] & DoubledBit) != 0,
            "CloneExact preserves Norgannon's used mask and doubling state bit");
        End(g); End(g); End(clone); End(clone);
        Use(g, titan.Id, NorgT);
        Pick(g, p.Opponent.Hero.Id);
        Use(clone, cloneTitan.Id, NorgT);
        Pick(clone, clone.Player1.Opponent.Hero.Id);
        Check(p.Opponent.Hero.Damage == 10 && clone.Player1.Opponent.Hero.Damage == 10 && TitanRules.UsedAbilities(cloneTitan) == 3 && TitanRules.UsedAbilities(titan) == 3
            && ((int)cloneTitan[UsedTag] & DoubledBit) != 0 && ((int)titan[UsedTag] & DoubledBit) != 0,
            "the clone and original each resolve their doubled 10-damage ability independently");
        End(g); End(g); End(clone); End(clone);
        Use(g, titan.Id, NorgT3);
        Use(clone, cloneTitan.Id, NorgT3);
        Check(p.SecretZone.Count == 2 && clone.Player1.SecretZone.Count == 2 && p.SecretZone.Select(s => s.Card.Id).SequenceEqual(clone.Player1.SecretZone.Select(s => s.Card.Id)),
            "both games cast two random Secrets from the same seeded state");
        byte[] snapshot = g.SaveSnapshot();
        var loaded = Game.LoadSnapshotWithPools(snapshot, g.OfflinePools);
        var loadedTitan = (Minion)loaded.IdEntityDic[titan.Id];
        Check(TitanRules.UsedAbilities(loadedTitan) == 7 && ((int)loadedTitan[UsedTag] & DoubledBit) != 0 && loaded.Player1.SecretZone.Count == 2,
            "snapshot round trip keeps Norgannon's used mask, doubling bit and the two cast Secrets");
        Check(Canonical.State(g) == Canonical.State(loaded), "original and loaded Norgannon state are canonically equal");

        // Argus: snapshot preserves the asymmetric positional aura on both sides; canonical state equals the clone.
        var ag = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, 37);
        var ap = ag.Player1;
        var aLeft = Place(ap, Yeti); var aArgus = Place(ap, Argus); var aRight = Place(ap, Croc);
        Check(aLeft.IsRush && aRight.HasLifeSteal && Canonical.State(ag) == Canonical.State(ag.CloneExact()),
            "Argus's asymmetric aura state is canonically reproducible");
        byte[] argusSnapshot = ag.SaveSnapshot();
        var agLoaded = Game.LoadSnapshotWithPools(argusSnapshot, ag.OfflinePools);
        var loadedLeft = (Minion)agLoaded.IdEntityDic[aLeft.Id];
        var loadedRight = (Minion)agLoaded.IdEntityDic[aRight.Id];
        Check(loadedLeft.IsRush && !loadedLeft.HasLifeSteal && loadedRight.HasLifeSteal && !loadedRight.IsRush,
            "snapshot round trip reconstructs the left Rush / right Lifesteal positional aura");
        End(ag); End(agLoaded); End(ag); End(agLoaded);
        Check(Canonical.State(ag) == Canonical.State(agLoaded), "Argus original and snapshot-loaded game remain canonically equal after two turn ends");

        // Amitus: a copied Amitus keeps the damage cap; silencing the copy removes only the copy's cap.
        var amg = NewGame(CardClass.PALADIN, CardClass.MAGE, 37, p1Hand: new[] { Amitus });
        var amp = amg.Player1;
        var amTarget = Place(amp, Ogre);
        var amOriginal = Play(amg, amp, Amitus);
        var amCopy = (Minion)Generic.Copy(amp, amp.Hero, amOriginal, Zone.PLAY, preserveBoardMinionState: true);
        amg.DeathProcessingAndAuraUpdate();
        Hit(amg, amp, amOriginal, amTarget, 5);
        Check(amTarget.Damage == 2, "a copied Amitus still caps friendly damage at 2");
        amCopy.Silence();
        amg.AuraUpdate();
        Hit(amg, amp, amOriginal, amTarget, 5);
        Check(amTarget.Damage == 4, "silencing the copied Amitus leaves the original's cap active (0 -> 2 damage per hit)");
    }
}
