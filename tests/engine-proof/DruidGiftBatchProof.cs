using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// Miracle-Druid completion batch:
//   TTN_955  生命缚誓者的礼物 — 2-mana Druid Choose One Nature spell; options TTN_955A 生命缚誓者的绽放 /
//                                TTN_955B 生命缚誓者的生长 and cost enchantment TTN_955Be.
//   VAC_519  米斯塔·维斯塔     — 5-mana 5/5 Druid Legendary minion: Battlecry installs the 3-turn Scenic Vista
//                                objective VAC_519t3, which replays the controller's paid spells in cast order.
//   SC_753   光子炮台           — 2-mana Protoss Druid/Mage/Priest/Rogue spell: Deal $3 damage; if it kills a minion,
//                                each SC_755e controller attachment makes friendly Protoss minions cost (1) less.
//   SC_755   建造水晶塔         — 0-mana Druid Protoss spell: the next Protoss card this turn costs (2) less; one-turn
//                                SC_755e2 controller attachment read/consumed by CostRules.
internal static class DruidGiftBatchProof
{
    private const string Gift = "TTN_955";
    private const string Bloom = "TTN_955A";
    private const string Growth = "TTN_955B";
    private const string GrowthEnchant = "TTN_955Be";
    private const string Vistah = "VAC_519";
    private const string Vista = "VAC_519t3";
    private const string Cannon = "SC_753";
    private const string Pylons = "SC_755";
    private const string PsionicPower = "SC_755e";
    private const string PsionicMatrix = "SC_755e2";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "druid2-batch: " + message);

    internal static void Run()
    {
        Registration();
        LifebindersBloomCard();
        LifebindersGrowthCard();
        LifebindersGiftChooseBoth();
        PhotonCannonCard();
        ConstructPylonsCard();
        MistahVistahCard();
        NoHistoryMode();
        Console.WriteLine("PASS druid2-batch: TTN_955 生命缚誓者的礼物 (TTN_955A 生命缚誓者的绽放 / TTN_955B 生命缚誓者的生长, TTN_955Be), " +
            "VAC_519 米斯塔·维斯塔 (VAC_519t3 美丽远景), SC_753 光子炮台 (SC_755e 灵能之力), SC_755 建造水晶塔 (SC_755e2 灵能矩阵)");
    }

    // ---- fixture helpers ----------------------------------------------------------------

    private static Game Fight(CardClass hero = CardClass.DRUID, int seed = 37, bool history = true)
    {
        CardClass opponent = hero == CardClass.MAGE ? CardClass.DRUID : CardClass.MAGE;
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = history, Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = hero, Player2HeroClass = opponent,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        }
        game.DeathProcessingAndAuraUpdate();
        return game;
    }

    private static IPlayable ToHand(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(card);
        return card;
    }

    private static void Mana(Controller player, int remaining)
    {
        player.BaseMana = 10;
        player.UsedMana = 10 - Math.Clamp(remaining, 0, 10);
        player.TemporaryMana = 0;
    }

    // Ends the current turn. Returns nothing; pair two calls to finish a full round.
    private static void EndTurn(Game game) => Core2026Proof.End(game);

    // Plays an existing hand entity with a fresh mana pool (10 minus remainingMana already spent) and returns the
    // Mana actually paid. branch: -1 for a normal card, 1/2 for the two Choose One branches, 0 for Choose Both.
    private static int Play(Game game, Controller player, IPlayable source, ICharacter target = null, int branch = -1,
        int remainingMana = 10)
    {
        Mana(player, remainingMana);
        int before = player.UsedMana;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.Target?.Id == target?.Id
            && (branch <= 0 ? t.ChooseOne <= 0 : t.ChooseOne == branch));
        Check(task != null, "legal play missing: " + source.Card.Id + " branch " + branch + " at " + remainingMana + " Mana");
        Check(game.Process(task), "legal play rejected: " + source.Card.Id + " branch " + branch + " at " + remainingMana + " Mana");
        return player.UsedMana - before;
    }

    private static IPlayable Cast(Game game, Controller player, string id, ICharacter target = null, int branch = -1,
        int remainingMana = 10)
    {
        var source = ToHand(player, id);
        Play(game, player, source, target, branch, remainingMana);
        return source;
    }

    private static bool HasBuff(IPlayable card, string buffId) =>
        card.AppliedEnchantments != null && card.AppliedEnchantments.Any(e => e.Card.Id == buffId);

    private static int BuffCount(IPlayable card, string buffId) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == buffId) ?? 0;

    private static int ControlCount(Controller player, string enchantmentId) =>
        player.AppliedEnchantments?.Count(e => e.Card.Id == enchantmentId) ?? 0;

    private static string[] CastIds(Game game, HistoryCastKind kind, int controllerId) =>
        game.HistoryFacts.Query.Casts()
            .Where(f => f.ControllerId == controllerId && f.CasterKind == kind && f.Outcome == HistoryCastOutcome.Completed)
            .OrderBy(f => f.Sequence)
            .Select(f => f.DefinitionKnown ? Cards.FromAssetId(f.DbfId)?.Id ?? "?" : "?")
            .ToArray();

    private static IReadOnlyList<Card> NaturePool(Game game, Controller player) =>
        // The branch task runs with the played TTN_955 parent as its source entity, so the pool excludes that source
        // (DBF 100093) exactly as OfflineCardPools.Pick does for EffectContext.Source.Card.AssetId.
        OfflineCardPools.Candidates(game, CardClass.DRUID, OfflinePoolDeclarations.NatureSpell(), 100093,
            destination: PoolDestination.Hand, controller: player);

    // ---- registration, official pinned definitions and Wild admission --------------------

    private static void Registration()
    {
        var gift = Cards.FromId(Gift);
        Check(gift != null && gift.AssetId == 100093 && gift.Id == Gift && gift.Name == "Lifebinder's Gift" &&
            gift.Type == CardType.SPELL && gift.Cost == 2 && gift.Class == CardClass.DRUID && gift.Rarity == Rarity.COMMON &&
            (int)gift.Set == 1858 && gift.Collectible && gift.Implemented && gift.ExcludeFromLegacyRandomPools &&
            gift.Text == "<b>Choose One -</b> Get 2 random Nature spells; or Reduce the Cost of spells in your hand by (1)." &&
            gift.ChooseOne && gift[GameTag.CHOOSE_ONE] == 1 && gift[GameTag.SPELL_SCHOOL] == 4 &&
            gift[GameTag.MULTIPLE_CLASSES] == 0 && gift[GameTag.BATTLECRY] == 0,
            "TTN_955 registered with the official 37.2.0.258741 stats/tags");
        var bloom = Cards.FromId(Bloom);
        Check(bloom != null && bloom.AssetId == 100094 && bloom.Name == "Lifebinder's Bloom" && bloom.Type == CardType.SPELL &&
            bloom.Cost == 2 && bloom.Class == CardClass.DRUID && bloom.Rarity == Rarity.INVALID && (int)bloom.Set == 1858 &&
            !bloom.Collectible && bloom.Implemented && bloom.ExcludeFromLegacyRandomPools &&
            bloom.Text == "Get 2 random\nNature spells." && !bloom.ChooseOne && bloom[GameTag.SPELL_SCHOOL] == 4 &&
            bloom[GameTag.MULTIPLE_CLASSES] == 0,
            "TTN_955A registered with the official option stats/tags");
        var growth = Cards.FromId(Growth);
        Check(growth != null && growth.AssetId == 100095 && growth.Name == "Lifebinder's Growth" && growth.Type == CardType.SPELL &&
            growth.Cost == 2 && growth.Class == CardClass.DRUID && growth.Rarity == Rarity.INVALID && (int)growth.Set == 1858 &&
            !growth.Collectible && growth.Implemented && growth.ExcludeFromLegacyRandomPools &&
            growth.Text == "Reduce the Cost\nof spells in your\nhand by (1)." && !growth.ChooseOne &&
            growth[GameTag.SPELL_SCHOOL] == 4 && growth[GameTag.MULTIPLE_CLASSES] == 0,
            "TTN_955B registered with the official option stats/tags");
        var growthEnchant = Cards.FromId(GrowthEnchant);
        Check(growthEnchant != null && growthEnchant.AssetId == 101995 && growthEnchant.Name == "Lifebinder's Growth" &&
            growthEnchant.Type == CardType.ENCHANTMENT && growthEnchant.Class == CardClass.DRUID &&
            growthEnchant.Rarity == Rarity.INVALID && (int)growthEnchant.Set == 1858 && !growthEnchant.Collectible &&
            growthEnchant.Implemented && growthEnchant.ExcludeFromLegacyRandomPools && growthEnchant.Text == "Costs (1) less" &&
            growthEnchant[GameTag.SPELL_SCHOOL] == 0 && growthEnchant[GameTag.MULTIPLE_CLASSES] == 0,
            "TTN_955Be registered as the official cost enchantment");
        var branches = ChooseOneOptions.Resolve(gift);
        Check(branches.Length == 2 && branches[0].Id == Bloom && branches[1].Id == Growth,
            "TTN_955 Choose One resolves to the official upper-case option IDs TTN_955A / TTN_955B");

        var vistah = Cards.FromId(Vistah);
        Check(vistah != null && vistah.AssetId == 105893 && vistah.Id == Vistah && vistah.Name == "Mistah Vistah" &&
            vistah.Type == CardType.MINION && vistah.Cost == 5 && vistah.ATK == 5 && vistah.Health == 5 &&
            vistah.Class == CardClass.DRUID && vistah.Rarity == Rarity.LEGENDARY && (int)vistah.Set == 1905 &&
            vistah.Collectible && vistah.Implemented && vistah.ExcludeFromLegacyRandomPools && vistah.Races.Count == 0 &&
            vistah[GameTag.ELITE] == 1 && vistah[GameTag.BATTLECRY] == 1 && vistah[GameTag.SPELL_SCHOOL] == 0 &&
            vistah[GameTag.MULTIPLE_CLASSES] == 0 && vistah[(GameTag)3228] == 4 && vistah[(GameTag)3606] == 1 &&
            vistah[(GameTag)2589] == 1 && vistah[(GameTag)2936] == 1 && vistah[(GameTag)4357] == 1 &&
            vistah[(GameTag)1724] == 1 &&
            vistah.Text == "[x]<b>Mage Tourist</b>\n<b>Battlecry:</b> In 3 turns, replay\nevery spell you've cast\n__between now and then.",
            "VAC_519 registered with the official Mage Tourist / Battlecry stats/tags");
        var vista = Cards.FromId(Vista);
        Check(vista != null && vista.AssetId == 107900 && vista.Id == Vista && vista.Name == "Scenic Vista" &&
            vista.Type == CardType.SPELL && vista.Cost == 0 && vista.Class == CardClass.DRUID &&
            vista.Rarity == Rarity.INVALID && (int)vista.Set == 1905 && !vista.Collectible && vista.Implemented &&
            vista.ExcludeFromLegacyRandomPools &&
            vista.Text == "In 3 turns, recast every spell you played while this was in play." &&
            vista[GameTag.SPELL_SCHOOL] == 0 && vista[GameTag.MULTIPLE_CLASSES] == 0 &&
            vista[GameTag.QUEST_PROGRESS_TOTAL] == 3 && vista[GameTag.HIDE_STATS] == 1 && vista[(GameTag)2311] == 1 &&
            vista[GameTag.TAG_SCRIPT_DATA_NUM_2] == 9239875,
            "VAC_519t3 registered as the official 3-turn Objective token");

        var cannon = Cards.FromId(Cannon);
        Check(cannon != null && cannon.AssetId == 113168 && cannon.Id == Cannon && cannon.Name == "Photon Cannon" &&
            cannon.Type == CardType.SPELL && cannon.Cost == 2 && cannon.Class == CardClass.INVALID &&
            cannon.Rarity == Rarity.COMMON && (int)cannon.Set == 1935 && cannon.Collectible && cannon.Implemented &&
            cannon.ExcludeFromLegacyRandomPools &&
            cannon.Text == "Deal $3 damage.\nIf this kills a minion, your Protoss minions cost (1) less this game." &&
            cannon[GameTag.SPELL_SCHOOL] == 0 && cannon[GameTag.MULTIPLE_CLASSES] == 106 && !cannon.ChooseOne &&
            cannon[GameTag.BATTLECRY] == 0 && cannon[(GameTag)3469] == 1 && cannon[(GameTag)1824] == 1 &&
            cannon[(GameTag)1724] == 1 && cannon.MustHaveTargetToPlay,
            "SC_753 registered with the official Protoss multi-class spell stats/tags and a required target");
        var pylons = Cards.FromId(Pylons);
        Check(pylons != null && pylons.AssetId == 113173 && pylons.Id == Pylons && pylons.Name == "Construct Pylons" &&
            pylons.Type == CardType.SPELL && pylons.Cost == 0 && pylons.Class == CardClass.DRUID &&
            pylons.Rarity == Rarity.COMMON && (int)pylons.Set == 1935 && pylons.Collectible && pylons.Implemented &&
            pylons.ExcludeFromLegacyRandomPools && pylons.Text == "Your next Protoss card this turn costs (2) less." &&
            pylons[GameTag.SPELL_SCHOOL] == 0 && pylons[GameTag.MULTIPLE_CLASSES] == 0 && !pylons.ChooseOne &&
            pylons[GameTag.BATTLECRY] == 0 && pylons[(GameTag)3469] == 1 && pylons[(GameTag)1824] == 1 &&
            pylons[(GameTag)1724] == 1 && !pylons.MustHaveTargetToPlay,
            "SC_755 registered with the official Protoss Druid spell stats/tags");
        var power = Cards.FromId(PsionicPower);
        Check(power != null && power.AssetId == 113235 && power.Id == PsionicPower && power.Name == "Psionic Power" &&
            power.Type == CardType.ENCHANTMENT && power.Class == CardClass.NEUTRAL && power.Rarity == Rarity.INVALID &&
            (int)power.Set == 1935 && !power.Collectible && power.Implemented && power.ExcludeFromLegacyRandomPools &&
            power.Text == "Your Protoss minions cost (1) less this game." && power[GameTag.SPELL_SCHOOL] == 0 &&
            power[GameTag.MULTIPLE_CLASSES] == 0 && power[GameTag.TAG_ONE_TURN_EFFECT] == 0,
            "SC_755e registered as the official permanent Protoss-minion cost enchantment");
        var matrix = Cards.FromId(PsionicMatrix);
        Check(matrix != null && matrix.AssetId == 118197 && matrix.Id == PsionicMatrix && matrix.Name == "Psionic Matrix" &&
            matrix.Type == CardType.ENCHANTMENT && matrix.Class == CardClass.DRUID && matrix.Rarity == Rarity.INVALID &&
            (int)matrix.Set == 1935 && !matrix.Collectible && matrix.Implemented && matrix.ExcludeFromLegacyRandomPools &&
            matrix.Text == "Your next Protoss card this turn costs (2) less." && matrix[GameTag.SPELL_SCHOOL] == 0 &&
            matrix[GameTag.MULTIPLE_CLASSES] == 0 && matrix[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            "SC_755e2 registered as the official one-turn next-Protoss-card cost enchantment");

        foreach (string id in new[] { Gift, Vistah, Cannon, Pylons })
        {
            var card = Cards.FromId(id);
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD), id + " is Wild deck legal");
            Check(!Cards.IsFormatLegal(card, FormatType.FT_STANDARD), id + " is not Standard deck legal");
        }
        Check(CardClassRules.IsAllowedInDeck(gift, CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(gift, CardClass.MAGE) &&
            !CardClassRules.IsAllowedInDeck(gift, CardClass.PRIEST) && !CardClassRules.IsAllowedInDeck(gift, CardClass.ROGUE) &&
            CardClassRules.IsAllowedInDeck(pylons, CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(pylons, CardClass.SHAMAN) &&
            CardClassRules.IsAllowedInDeck(vistah, CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(vistah, CardClass.MAGE),
            "TTN_955 / SC_755 / VAC_519 are Druid cards");
        var cannonClasses = new Dictionary<CardClass, bool>
        {
            [CardClass.DRUID] = true, [CardClass.MAGE] = true, [CardClass.PRIEST] = true, [CardClass.ROGUE] = true,
            [CardClass.HUNTER] = false, [CardClass.PALADIN] = false, [CardClass.SHAMAN] = false,
            [CardClass.WARLOCK] = false, [CardClass.WARRIOR] = false, [CardClass.DEATHKNIGHT] = false,
            [CardClass.DEMONHUNTER] = false
        };
        foreach (var pair in cannonClasses)
            Check(CardClassRules.IsAllowedInDeck(cannon, pair.Key) == pair.Value,
                "SC_753 deck membership for " + pair.Key + " is " + pair.Value);
        Check(CardClassRules.IsClassCard(cannon, CardClass.DRUID) && CardClassRules.IsClassCard(cannon, CardClass.MAGE) &&
            CardClassRules.IsClassCard(cannon, CardClass.PRIEST) && CardClassRules.IsClassCard(cannon, CardClass.ROGUE) &&
            !CardClassRules.IsClassCard(cannon, CardClass.NEUTRAL) && !CardClassRules.IsClassCard(cannon, CardClass.HUNTER),
            "SC_753 is a Protoss class card for its four printed classes");
        Check(!Cards.IsFormatLegal(bloom, FormatType.FT_WILD) && !Cards.IsFormatLegal(growth, FormatType.FT_WILD) &&
            !Cards.IsFormatLegal(vista, FormatType.FT_WILD) && !Cards.IsFormatLegal(power, FormatType.FT_WILD) &&
            !Cards.IsFormatLegal(matrix, FormatType.FT_WILD),
            "option, objective and enchantment tokens are not deck legal");

        // The random Nature spell pool is declared for TTN_955A and admitted by the pinned offline pool manifest.
        var declaration = OfflinePoolDeclarations.Cards.SingleOrDefault(d => d.CardId == Bloom);
        Check(declaration != null && declaration.DbfId == 100094 && declaration.Pools.Count == 1 &&
            declaration.Pools[0].Name == "nature-spell" && declaration.Pools[0].Filter == OfflinePoolDeclarations.NatureSpell() &&
            declaration.Pools[0].Destination == PoolDestination.Hand &&
            declaration.Pools[0].ClassDomain.SequenceEqual(new[] { "DRUID" }),
            "TTN_955A declares one Nature-spell random pool using the shared filter");
        {
            var g = Fight();
            var p = g.Player1;
            var report = OfflinePoolAdmission.Evaluate(g.OfflinePools, new[] { declaration });
            var card = report.Cards.Single();
            Check(card.Registered && card.CardId == Bloom && card.DbfId == 100094 && card.PoolRequirements.Count == 1,
                "TTN_955A pool declaration is registered against EffectModules");
            var standardCount = card.PoolRequirements[0].Count;
            Check(standardCount >= OfflinePoolAdmission.MinimumCandidates,
                "TTN_955A standard-format candidate pool has at least three cards: " + standardCount);
            report.ValidateRegistered();
            var wild = NaturePool(g, p);
            Check(wild.Count >= standardCount && wild.Count > 0,
                "Wild generation pool covers the standard Nature spells and more: standard=" + standardCount + " wild=" + wild.Count);
            Check(wild.All(c => c.Collectible && c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == 4),
                "every random Nature-spell candidate is a collectible Nature spell");
            Check(wild.All(c => c.Id != Gift), "the played Lifebinder's Gift is excluded as the source card of its random pool");
            Check(wild.Any(c => c.Class != CardClass.DRUID),
                "the random Nature-spell pool spans all classes, not only Druid");
            var vistaProbe = ToHand(p, Vista);
            Check(ObjectiveRules.IsObjective(vistaProbe) && !ObjectiveRules.IsActive(vistaProbe),
                "VAC_519t3 is a declared Objective that is only active once installed in the Secret zone");
            Console.WriteLine("druid2-batch: random Nature spell pool standard=" + standardCount + " wild=" + wild.Count);
        }
    }

    // ---- TTN_955A 生命缚誓者的绽放 --------------------------------------------------------

    private static void LifebindersBloomCard()
    {
        // Branch 1 offers exactly the two official option entities and adds two independent random Nature spells.
        {
            var g = Fight();
            var p = g.Player1;
            var pool = NaturePool(g, p);
            var poolIds = new HashSet<string>(pool.Select(c => c.Id));
            var source = ToHand(p, Gift);
            Check(source.ChooseOnePlayables != null && source.ChooseOnePlayables.Length == 2 &&
                source.ChooseOnePlayables[0].Card.Id == Bloom && source.ChooseOnePlayables[1].Card.Id == Growth,
                "TTN_955 hand entity creates the two official option branches");
            Mana(p, 10);
            var options = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == source.Id).ToArray();
            Check(options.Length == 2 && options.Any(t => t.ChooseOne == 1) && options.Any(t => t.ChooseOne == 2),
                "both Choose One branches are offered as play options");
            p.SetasideZone.Add(p.HandZone.Remove(source));

            int duplicates = 0;
            int casts = 0;
            for (; casts < 500 && duplicates == 0; casts++)
            {
                var gift = ToHand(p, Gift);
                int paid = Play(g, p, gift, branch: 1);
                Check(paid == 2 && p.UsedMana == 2 && gift.Zone == p.GraveyardZone,
                    "Gift branch Bloom costs 2 and resolves to the graveyard");
                var added = p.HandZone.ToArray();
                Check(added.Length == 2, "Bloom adds exactly two cards to hand; cast " + casts + " had " + added.Length);
                foreach (var card in added)
                {
                    Check(card.Card.Type == CardType.SPELL && card.Card[GameTag.SPELL_SCHOOL] == 4 && card.Card.Collectible &&
                        poolIds.Contains(card.Card.Id), "Bloom returns a collectible Nature spell from the pool: " + card.Card.Id);
                    Check(card[GameTag.DISPLAYED_CREATOR] == gift.Id, "generated Nature spells credit the Gift play");
                }
                Check(added[0].Card.IsSameCardAs(added[1].Card) == false || added[0].Card.Id == added[1].Card.Id,
                    "same-identity duplicate detection");
                if (added[0].Card.IsSameCardAs(added[1].Card)) duplicates++;
                foreach (var card in added.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
            }
            Check(casts > 1 && duplicates > 0,
                "two independent draws from the " + pool.Count + "-card Nature-spell pool can return the same spell twice (casts=" + casts + ")");
            Console.WriteLine("druid2-batch: Bloom duplicate pair observed after " + casts + " casts (pool=" + pool.Count + ")");
        }

        // A full hand burns the overflow Nature spell: first fills the last slot, second goes to the graveyard.
        {
            var g = Fight();
            var p = g.Player1;
            var poolIds = new HashSet<string>(NaturePool(g, p).Select(c => c.Id));
            for (int i = 0; i < 9; i++) ToHand(p, "CS2_182");
            var gift = ToHand(p, Gift);
            Check(p.HandZone.Count == 10, "fixture hand is full with nine Yetis and the Gift");
            int paid = Play(g, p, gift, branch: 1);
            Check(paid == 2, "Bloom still costs 2 with a full hand");
            var hand = p.HandZone.ToArray();
            Check(hand.Length == 10, "hand stays at ten cards after the two draws");
            var generatedInHand = hand.Where(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 4).ToArray();
            Check(generatedInHand.Length == 1 && poolIds.Contains(generatedInHand[0].Card.Id) &&
                generatedInHand[0][GameTag.DISPLAYED_CREATOR] == gift.Id,
                "first random Nature spell fills the hand's tenth slot");
            var burned = p.GraveyardZone.Where(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 4 &&
                c[GameTag.DISPLAYED_CREATOR] == gift.Id && poolIds.Contains(c.Card.Id)).ToArray();
            Check(burned.Length == 1, "second random Nature spell is burned when the hand is full");
        }
    }

    // ---- TTN_955B 生命缚誓者的生长 --------------------------------------------------------

    private static void LifebindersGrowthCard()
    {
        var g = Fight();
        var p = g.Player1;
        var fireball = ToHand(p, "CS2_029");       // 4-mana spell
        var intellect = ToHand(p, "CS2_023");      // 3-mana spell
        var frostShock = ToHand(p, "CS2_037");     // 1-mana spell
        var zeroSpell = ToHand(p, "SC_755");       // 0-mana spell (Protoss)
        var secondGift = ToHand(p, Gift);          // 2-mana spell
        var yeti = ToHand(p, "CS2_182");           // 4-mana minion
        var carrier = ToHand(p, "SC_756");         // 12-mana minion
        Check(fireball.Cost == 4 && intellect.Cost == 3 && frostShock.Cost == 1 && zeroSpell.Cost == 0 &&
            secondGift.Cost == 2 && yeti.Cost == 4 && carrier.Cost == 12, "fixture cards start at printed cost");

        var gift = ToHand(p, Gift);
        Check(Play(g, p, gift, branch: 2) == 2, "Gift branch Growth costs 2");
        Check(fireball.Cost == 3 && intellect.Cost == 2 && frostShock.Cost == 0 && zeroSpell.Cost == 0 && secondGift.Cost == 1,
            "Growth reduces every spell in hand by (1), floored at zero, including another Gift");
        Check(yeti.Cost == 4 && carrier.Cost == 12, "Growth leaves minions in hand untouched");
        foreach (var spell in new[] { fireball, intellect, frostShock, zeroSpell, secondGift })
            Check(HasBuff(spell, GrowthEnchant) && BuffCount(spell, GrowthEnchant) == 1,
                "Growth attaches one official TTN_955Be enchantment to each spell in hand: " + spell.Card.Id);
        Check(!HasBuff(yeti, GrowthEnchant) && !HasBuff(carrier, GrowthEnchant), "no TTN_955Be on minions");
        Check(!p.HandZone.Contains(gift), "the played Gift is no longer in hand");

        // Second cast: the second Gift itself costs the reduced 1, and all remaining hand spells drop another 1.
        Check(Play(g, p, secondGift, branch: 2) == 1, "a discounted Gift pays its reduced cost of 1");
        Check(fireball.Cost == 2 && intellect.Cost == 1 && frostShock.Cost == 0 && zeroSpell.Cost == 0,
            "a second Growth stacks another -1 on every spell in hand");
        Check(BuffCount(fireball, GrowthEnchant) == 2 && BuffCount(intellect, GrowthEnchant) == 2,
            "two Growth casts stack two official TTN_955Be enchantments on a spell");
        Check(yeti.Cost == 4 && carrier.Cost == 12, "minions remain untouched after a second Growth");

        // Spells that enter the hand after resolution are not affected.
        var late = ToHand(p, "CS2_029");
        Check(late.Cost == 4 && !HasBuff(late, GrowthEnchant), "a spell added after resolution is not reduced");
        var lateGift = ToHand(p, Gift);
        Check(lateGift.Cost == 2 && !HasBuff(lateGift, GrowthEnchant), "a Gift added after resolution is not reduced");

        // The reduction is permanent for the enchanted hand spells, not a this-turn discount.
        EndTurn(g);
        EndTurn(g);
        Check(g.CurrentPlayer == p, "back on the caster's next turn");
        Check(fireball.Cost == 2 && intellect.Cost == 1 && zeroSpell.Cost == 0 && late.Cost == 4,
            "Growth cost reductions persist across turn boundaries; late cards stay unreduced");
        Check(BuffCount(fireball, GrowthEnchant) == 2, "official enchantments persist across turn boundaries");
        int enemyHealth = p.Opponent.Hero.Health;
        Check(Play(g, p, fireball, p.Opponent.Hero) == 2, "the reduced Fireball pays 2 Mana");
        Check(enemyHealth - p.Opponent.Hero.Health == 6, "the discounted Fireball still deals 6 damage");
        Check(fireball.Zone == p.GraveyardZone, "played Fireball leaves the hand");

        // Snapshot and exact clone keep the hand spells' reductions and enchantments.
        {
            var g2 = Fight();
            var p2 = g2.Player1;
            var fb = ToHand(p2, "CS2_029");
            var ai = ToHand(p2, "CS2_023");
            Check(Play(g2, p2, ToHand(p2, Gift), branch: 2) == 2, "snapshot fixture Growth cast");
            Check(fb.Cost == 3 && ai.Cost == 2 && BuffCount(fb, GrowthEnchant) == 1 && BuffCount(ai, GrowthEnchant) == 1,
                "snapshot fixture reductions applied");
            var restored = Game.LoadSnapshot(g2.SaveSnapshot());
            var clone = g2.CloneExact(history: true);
            foreach (var (owner, label) in new[] { (restored.Player1, "snapshot"), (clone.Player1, "clone") })
            {
                var rfb = owner.HandZone.Single(c => c.Card.Id == "CS2_029");
                var rai = owner.HandZone.Single(c => c.Card.Id == "CS2_023");
                Check(rfb.Cost == 3 && rai.Cost == 2 && BuffCount(rfb, GrowthEnchant) == 1 && BuffCount(rai, GrowthEnchant) == 1,
                    "Growth reduction survives " + label);
            }
        }
    }

    // ---- TTN_955 with Fandral (Choose Both) ----------------------------------------------

    private static void LifebindersGiftChooseBoth()
    {
        var g = Fight();
        var p = g.Player1;
        Core2026Proof.Summon(p, "CORE_OG_044"); // Fandral Staghelm: your Choose One cards have both effects combined
        Check(p.ChooseBoth, "Fandral grants Choose Both through the controller aura");
        var poolIds = new HashSet<string>(NaturePool(g, p).Select(c => c.Id));
        var fireball = ToHand(p, "CS2_029");
        var yeti = ToHand(p, "CS2_182");
        var gift = ToHand(p, Gift);
        int paid = Play(g, p, gift, branch: 0);
        Check(paid == 2, "Choose Both Gift still costs 2");
        var hand = p.HandZone.ToArray();
        Check(hand.Length == 4, "Choose Both applies both branches: Fireball, Yeti, and two generated Nature spells");
        var generated = hand.Where(c => c.Card.Id != "CS2_029" && c.Card.Id != "CS2_182").ToArray();
        Check(generated.Length == 2 && generated.All(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 4 &&
            poolIds.Contains(c.Card.Id)), "Bloom branch still generated two random Nature spells under Choose Both");
        Check(fireball.Cost == 3 && HasBuff(fireball, GrowthEnchant) && BuffCount(fireball, GrowthEnchant) == 1,
            "Growth branch reduced spells in hand under Choose Both");
        Check(generated.All(c => HasBuff(c, GrowthEnchant) && BuffCount(c, GrowthEnchant) == 1),
            "under Choose Both the generated Nature spells enter hand before Growth and are reduced too");
        Check(yeti.Cost == 4 && !HasBuff(yeti, GrowthEnchant), "Choose Both leaves the minion untouched");
    }

    // ---- SC_753 光子炮台 -----------------------------------------------------------------

    private static void PhotonCannonCard()
    {
        // It is a targeted spell that may target any character (both heroes and any minion, friendly or enemy).
        {
            var g = Fight();
            var p = g.Player1;
            var enemyMinion = Core2026Proof.Summon(p.Opponent, "CS2_182");
            var ownMinion = Core2026Proof.Summon(p, "CS2_182");
            var cannon = ToHand(p, Cannon);
            Mana(p, 10);
            var targets = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == cannon.Id)
                .Select(t => t.Target?.Id ?? 0).ToHashSet();
            Check(targets.Contains(p.Opponent.Hero.Id) && targets.Contains(p.Hero.Id) &&
                targets.Contains(enemyMinion.Id) && targets.Contains(ownMinion.Id),
                "Photon Cannon offers enemy hero, friendly hero, enemy minion and friendly minion as targets");
        }

        // Enemy hero: 3 damage, no minion killed, no Protoss discount.
        {
            var g = Fight();
            var p = g.Player1;
            int before = p.Opponent.Hero.Health;
            Cast(g, p, Cannon, p.Opponent.Hero);
            Check(p.UsedMana == 2, "Photon Cannon costs 2");
            Check(before - p.Opponent.Hero.Health == 3 && ControlCount(p, PsionicPower) == 0,
                "hero target takes 3 damage; killing no minion grants no discount");
        }
        // Own hero: also a legal target, 3 damage, no discount.
        {
            var g = Fight();
            var p = g.Player1;
            int before = p.Hero.Health;
            Cast(g, p, Cannon, p.Hero);
            Check(p.UsedMana == 2, "Photon Cannon can target the caster's own hero");
            Check(before - p.Hero.Health == 3 && ControlCount(p, PsionicPower) == 0,
                "own hero takes 3 damage; killing no minion grants no discount");
        }
        // Surviving enemy minion: no discount.
        {
            var g = Fight();
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
            Cast(g, p, Cannon, yeti);
            Check(yeti.Zone == p.Opponent.BoardZone && yeti.Health == 2 && ControlCount(p, PsionicPower) == 0,
                "a surviving 4/5 takes 3 and grants no discount");
        }
        // Divine Shield absorbs the damage; no death, no discount.
        {
            var g = Fight();
            var p = g.Player1;
            var shielded = Core2026Proof.Summon(p.Opponent, "CS2_182");
            shielded.HasDivineShield = true;
            Cast(g, p, Cannon, shielded);
            Check(shielded.Zone == p.Opponent.BoardZone && shielded.Health == 5 && !shielded.HasDivineShield &&
                ControlCount(p, PsionicPower) == 0,
                "Divine Shield prevents the damage: shield pops, minion survives, no discount");
        }
        // Killing an enemy minion grants one SC_755e and discounts Protoss minions only, wherever they are.
        {
            var g = Fight();
            var p = g.Player1;
            var enemy = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3 River Crocolisk
            var carrier = ToHand(p, "SC_756");       // 12-cost Protoss Druid minion
            var interceptor = ToHand(p, "SC_756t");  // 2-cost Protoss Druid minion token
            var zealot = ToHand(p, "SC_751t");       // 3-cost Protoss minion token
            var colossus = ToHand(p, "SC_758");      // 12-cost Protoss Mage minion
            var deckCarrier = Entity.FromCard(p, Cards.FromId("SC_756"));
            p.DeckZone.Add(deckCarrier);
            var yeti = ToHand(p, "CS2_182");         // 4-cost non-Protoss minion
            var enemyCarrier = ToHand(p.Opponent, "SC_756"); // opponent's Protoss minion
            var cannon2 = ToHand(p, Cannon);         // 2-cost Protoss spell
            var chrono = ToHand(p, "SC_750");        // 4-cost Protoss spell
            var gate = ToHand(p, "SC_751");          // 4-cost Protoss location
            var normalSpell = ToHand(p, "CS2_029");  // 4-cost non-Protoss spell
            Check(carrier.Cost == 12 && interceptor.Cost == 2 && zealot.Cost == 3 && colossus.Cost == 12 &&
                deckCarrier.Cost == 12 && yeti.Cost == 4 && enemyCarrier.Cost == 12 &&
                cannon2.Cost == 2 && chrono.Cost == 4 && gate.Cost == 4 && normalSpell.Cost == 4,
                "fixture cards start at printed cost");
            var source = Cast(g, p, Cannon, enemy);
            Check(enemy.Zone == p.Opponent.GraveyardZone && p.UsedMana == 2, "Photon Cannon kills the 2/3 Crocolisk");
            Check(ControlCount(p, PsionicPower) == 1, "a minion kill attaches exactly one SC_755e controller enchantment");
            Check(carrier.Cost == 11 && interceptor.Cost == 1 && zealot.Cost == 2 && colossus.Cost == 11 &&
                deckCarrier.Cost == 11,
                "friendly Protoss minions in hand and deck cost (1) less");
            Check(yeti.Cost == 4 && normalSpell.Cost == 4, "non-Protoss minion and spell keep their printed costs");
            Check(enemyCarrier.Cost == 12, "the opponent's Protoss minion is not discounted");
            var hero = ToHand(p, "SC_754");          // 7-cost Protoss hero card, checked after the first kill
            Check(cannon2.Cost == 2 && chrono.Cost == 4 && gate.Cost == 4 && hero.Cost == 7,
                "Protoss spells, location and hero are not discounted by the minion-only SC_755e");

            // A newly drawn Protoss minion is discounted as soon as it enters hand.
            p.SetasideZone.Add(p.HandZone.Remove(hero)); // free a hand slot after checking the hero card's cost
            var drawnCarrier = Entity.FromCard(p, Cards.FromId("SC_756"));
            p.DeckZone.Add(drawnCarrier);
            Generic.Draw(p, drawnCarrier);
            Check(drawnCarrier.Zone == p.HandZone && drawnCarrier.Cost == 11,
                "a Protoss minion drawn after the kill costs 11 in hand");

            // Second kill: stacks another SC_755e (-2 total; 2-cost minions reach zero).
            p.SetasideZone.Add(p.HandZone.Remove(normalSpell)); // free a slot for the second Photon Cannon
            var enemy2 = Core2026Proof.Summon(p.Opponent, "CS2_120");
            Cast(g, p, Cannon, enemy2);
            Check(ControlCount(p, PsionicPower) == 2 && enemy2.Zone == p.Opponent.GraveyardZone,
                "a second kill attaches a second SC_755e");
            Check(carrier.Cost == 10 && interceptor.Cost == 0 && zealot.Cost == 1 && colossus.Cost == 10 &&
                drawnCarrier.Cost == 10 && deckCarrier.Cost == 10,
                "two SC_755e attachments give -2 to Protoss minions, floored at zero");
            Check(yeti.Cost == 4 && enemyCarrier.Cost == 12 && chrono.Cost == 4,
                "two kills still leave non-Protoss minions, opponent cards and Protoss spells untouched");

            // Third kill: -3 total across the board and a 0-cost Protoss minion stays at zero.
            var enemy3 = Core2026Proof.Summon(p.Opponent, "CS2_120");
            Cast(g, p, Cannon, enemy3);
            Check(ControlCount(p, PsionicPower) == 3 && carrier.Cost == 9 && colossus.Cost == 9 &&
                interceptor.Cost == 0 && zealot.Cost == 0 && drawnCarrier.Cost == 9,
                "three SC_755e attachments give -3 and clamp 2/3-cost Protoss minions at zero");
            Check(Play(g, p, carrier) == 9 && carrier.Zone == p.BoardZone && ControlCount(p, PsionicPower) == 3,
                "a discounted Protoss minion pays its reduced 9 Mana; the permanent discount stays");

            // Clone and snapshot keep the attachments and the discounted costs.
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            var clone = g.CloneExact(history: true);
            foreach (var (owner, label) in new[] { (restored.Player1, "snapshot"), (clone.Player1, "clone") })
            {
                var rcolossus = owner.HandZone.Single(c => c.Card.Id == "SC_758");
                var ryeti = owner.HandZone.Single(c => c.Card.Id == "CS2_182");
                Check(ControlCount(owner, PsionicPower) == 3 && rcolossus.Cost == 9 && ryeti.Cost == 4,
                    "permanent Protoss-minion discount survives " + label);
            }

            // Persists across turns and applies to a later-acquired Protoss minion.
            EndTurn(g);
            EndTurn(g);
            Check(g.CurrentPlayer == p && ControlCount(p, PsionicPower) == 3, "SC_755e attachments persist across turns");
            var lateInterceptor = ToHand(p, "SC_756t");
            Check(lateInterceptor.Cost == 0 && colossus.Cost == 9 && yeti.Cost == 4,
                "Protoss minions acquired in later turns keep the persistent discount");
        }

        // Friendly minion kills also count: the printed text says "a minion", not "an enemy minion".
        {
            var g = Fight();
            var p = g.Player1;
            var own = Core2026Proof.Summon(p, "CS2_120");
            Cast(g, p, Cannon, own);
            Check(own.Zone == p.GraveyardZone && ControlCount(p, PsionicPower) == 1,
                "killing a friendly minion also attaches one SC_755e");
        }

        // Spell Damage scales the $3 damage, and a kill that only happens with Spell Damage still counts.
        {
            var g = Fight();
            var p = g.Player1;
            Core2026Proof.Summon(p, "CS2_142"); // Kobold Geomancer: Spell Damage +1
            Check(p.CurrentSpellPower == 1, "Kobold Geomancer gives Spell Damage +1");
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
            yeti.Damage = 1; // 4 Health before the spell; exactly lethal for 3 + 1 Spell Damage
            Cast(g, p, Cannon, yeti);
            Check(yeti.Zone == p.Opponent.GraveyardZone && ControlCount(p, PsionicPower) == 1,
                "Spell Damage turns $3 into 4; killing the 4-Health minion grants the discount");
        }
        // Without Spell Damage the same 4-Health minion survives a 3-damage Photon Cannon.
        {
            var g = Fight();
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
            yeti.Damage = 1;
            Cast(g, p, Cannon, yeti);
            Check(yeti.Zone == p.Opponent.BoardZone && yeti.Health == 1 && ControlCount(p, PsionicPower) == 0,
                "without Spell Damage a 4-Health minion survives at 1 and grants no discount");
        }

        // A Deathrattle minion still counts once for its own death; the summoned Golem does not add another discount.
        {
            var g = Fight();
            var p = g.Player1;
            var golem = Core2026Proof.Summon(p.Opponent, "EX1_556"); // Harvest Golem 2/3, Deathrattle: summon 2/1 Damaged Golem
            Cast(g, p, Cannon, golem);
            Check(golem.Zone == p.Opponent.GraveyardZone, "Harvest Golem dies to Photon Cannon");
            Check(p.Opponent.BoardZone.Any(m => m.Card.Id == "skele21" && m.Health == 1),
                "its Deathrattle summons the 2/1 Damaged Golem");
            Check(ControlCount(p, PsionicPower) == 1,
                "the spell killed exactly one minion: one SC_755e, not one per board death");
        }
    }

    // ---- SC_755 建造水晶塔 ---------------------------------------------------------------

    private static void ConstructPylonsCard()
    {
        // The next Protoss card of any type gets -2; non-Protoss plays do not consume it; the first Protoss card paid consumes it.
        {
            var g = Fight();
            var p = g.Player1;
            var interceptor = ToHand(p, "SC_756t");  // 2-cost Protoss minion token
            var cannon = ToHand(p, Cannon);          // 2-cost Protoss spell
            var chrono = ToHand(p, "SC_750");        // 4-cost Protoss spell
            var gate = ToHand(p, "SC_751");          // 4-cost Protoss location
            var carrier = ToHand(p, "SC_756");       // 12-cost Protoss minion
            var yeti = ToHand(p, "CS2_182");         // 4-cost non-Protoss minion
            var enemyCarrier = ToHand(p.Opponent, "SC_756"); // opponent's Protoss card
            Check(interceptor.Cost == 2 && cannon.Cost == 2 && chrono.Cost == 4 && gate.Cost == 4 &&
                carrier.Cost == 12 && yeti.Cost == 4 && enemyCarrier.Cost == 12, "fixture cards start at printed cost");

            var pylon = Cast(g, p, Pylons);
            Check(p.UsedMana == 0 && ControlCount(p, PsionicMatrix) == 1,
                "Construct Pylons costs 0 and attaches one official one-turn SC_755e2");
            Check(interceptor.Cost == 0 && cannon.Cost == 0 && chrono.Cost == 2 && gate.Cost == 2 && carrier.Cost == 10,
                "the next Protoss minion, spell and location each cost (2) less; the 2-cost cards clamp at zero");
            Check(yeti.Cost == 4 && enemyCarrier.Cost == 12, "non-Protoss and opponent cards are untouched");

            // Playing a non-Protoss card in between neither uses nor consumes the pending discount.
            Check(Play(g, p, yeti) == 4 && yeti.Zone == p.BoardZone && ControlCount(p, PsionicMatrix) == 1,
                "a non-Protoss minion pays 4 and leaves the pending Protoss discount");
            Check(interceptor.Cost == 0 && chrono.Cost == 2 && carrier.Cost == 10,
                "the pending discount is still available after a non-Protoss play");

            // The next Protoss card consumes the discount even though its discounted cost is zero.
            Check(Play(g, p, interceptor) == 0 && interceptor.Zone == p.BoardZone && ControlCount(p, PsionicMatrix) == 0,
                "a Protoss minion is the next Protoss card: pays its reduced 0 and consumes SC_755e2");
            Check(cannon.Cost == 2 && chrono.Cost == 4 && gate.Cost == 4 && carrier.Cost == 12 && yeti.Cost == 4,
                "remaining cards revert to their normal costs once the next Protoss card is paid");
        }

        // A discounted non-zero Protoss card pays the reduced cost, including one drawn after the spell.
        {
            var g = Fight();
            var p = g.Player1;
            var carrier = ToHand(p, "SC_756"); // 12 mana -> 10
            Cast(g, p, Pylons);
            Check(carrier.Cost == 10, "Carrier costs 10 with the pending SC_755e2");
            Check(Play(g, p, carrier) == 10 && carrier.Zone == p.BoardZone && p.UsedMana == 10 &&
                ControlCount(p, PsionicMatrix) == 0, "Carrier is played for its discounted 10 Mana and consumes the discount");
        }
        {
            var g = Fight();
            var p = g.Player1;
            var drawn = Entity.FromCard(p, Cards.FromId("SC_751t")); // Zealot 3-cost Protoss minion
            p.DeckZone.Add(drawn);
            Cast(g, p, Pylons);
            Check(drawn.Zone == p.DeckZone && drawn.Cost == 3,
                "a Protoss minion still in the deck is only discounted once it reaches the hand");
            Generic.Draw(p, drawn);
            Check(drawn.Zone == p.HandZone && drawn.Cost == 1, "drawn after Construct Pylons: Zealot costs 1");
            Check(Play(g, p, drawn) == 1 && drawn.Zone == p.BoardZone && ControlCount(p, PsionicMatrix) == 0,
                "the drawn Zealot pays 1 and consumes the pending discount");
            var later = ToHand(p, "SC_750");
            Check(later.Cost == 4, "a Protoss card acquired after consumption costs full price");
        }

        // Back-to-back Construct Pylons: the second Pylons is itself the next Protoss card, so it consumes the
        // first copy's discount (on a 0-cost card) and leaves only its own -2 for the following Protoss card.
        {
            var g = Fight();
            var p = g.Player1;
            var chrono = ToHand(p, "SC_750");
            var first = ToHand(p, Pylons);
            var second = ToHand(p, Pylons);
            Check(Play(g, p, first) == 0 && ControlCount(p, PsionicMatrix) == 1 && chrono.Cost == 2,
                "first Construct Pylons leaves one pending -2");
            Check(Play(g, p, second) == 0 && ControlCount(p, PsionicMatrix) == 1 && chrono.Cost == 2,
                "second Construct Pylons consumes the first pending copy and adds its own: still one -2, not -4");
            Check(Play(g, p, chrono) == 2 && chrono.Zone == p.GraveyardZone && ControlCount(p, PsionicMatrix) == 0,
                "the next Protoss spell pays 2 and consumes the remaining copy");
        }

        // Two pending SC_755e2 copies on one card without an intervening Protoss play stack to -4 and are both consumed.
        {
            var g = Fight();
            var p = g.Player1;
            var chrono = ToHand(p, "SC_750");
            var carrier = ToHand(p, "SC_756");
            var carrier2 = ToHand(p, "SC_756t");
            var anchor = ToHand(p, "CS2_182");
            // Emulate a second pending copy (e.g. a future release that repeats Construct Pylons without playing a
            // Protoss card in between): the official one-turn actor is the entire pending state.
            Enchantment.GetInstance(p, anchor, p, Cards.FromId(PsionicMatrix));
            Enchantment.GetInstance(p, anchor, p, Cards.FromId(PsionicMatrix));
            Check(ControlCount(p, PsionicMatrix) == 2 && chrono.Cost == 0 && carrier.Cost == 8 && carrier2.Cost == 0,
                "two pending SC_755e2 copies apply -4, floored at zero");
            Check(Play(g, p, chrono) == 0 && ControlCount(p, PsionicMatrix) == 0 && carrier.Cost == 12,
                "the next Protoss card consumes every pending SC_755e2 copy");
        }

        // The discount expires at the end of the turn: it is not a persistent reduction.
        {
            var g = Fight();
            var p = g.Player1;
            var chrono = ToHand(p, "SC_750");
            var carrier = ToHand(p, "SC_756");
            Cast(g, p, Pylons);
            Check(ControlCount(p, PsionicMatrix) == 1 && chrono.Cost == 2 && carrier.Cost == 10,
                "Construct Pylons discount active on its turn");
            EndTurn(g);
            Check(ControlCount(p, PsionicMatrix) == 0 && chrono.Cost == 4 && carrier.Cost == 12,
                "at end of turn the one-turn SC_755e2 expires and Protoss cards return to full cost");
            EndTurn(g);
            Check(g.CurrentPlayer == p && chrono.Cost == 4 && carrier.Cost == 12,
                "no discount remains on the caster's next turn");
            Check(Play(g, p, chrono) == 4, "a Protoss card played on the next turn pays full 4 Mana");
        }

        // Snapshot and exact clone keep the pending one-turn attachment and consume it correctly.
        {
            var g = Fight();
            var p = g.Player1;
            var interceptor = ToHand(p, "SC_756t");
            var chrono = ToHand(p, "SC_750");
            Cast(g, p, Pylons);
            Check(interceptor.Cost == 0 && chrono.Cost == 2 && ControlCount(p, PsionicMatrix) == 1,
                "snapshot fixture has a pending SC_755e2");
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            var clone = g.CloneExact(history: true);
            foreach (var (game, label) in new[] { (restored, "snapshot"), (clone, "clone") })
            {
                var owner = game.Player1;
                var ri = owner.HandZone.Single(c => c.Card.Id == "SC_756t");
                var rc = owner.HandZone.Single(c => c.Card.Id == "SC_750");
                Check(ControlCount(owner, PsionicMatrix) == 1 && ri.Cost == 0 && rc.Cost == 2,
                    "pending one-turn Protoss discount survives " + label);
                Check(Play(game, owner, ri) == 0 && ri.Zone == owner.BoardZone && ControlCount(owner, PsionicMatrix) == 0,
                    "restored " + label + " consumes the pending discount on the next Protoss card");
                Check(rc.Cost == 4, "restored " + label + " reverts remaining Protoss cards after consumption");
            }
        }
    }

    // ---- VAC_519 米斯塔·维斯塔 -----------------------------------------------------------

    private static void MistahVistahCard()
    {
        // Three-turn window: nothing replays until the start of the owner's third turn after the Battlecry, then every
        // paid spell cast in the window replays in cast order; the pre-Vistah spell of the same turn is excluded.
        {
            var g = Fight(seed: 53);
            var p = g.Player1;
            var e = p.Opponent;
            var yeti = Core2026Proof.Summon(e, "CS2_182"); // 4/5

            // Pre-Vistah spell on the same turn: must NOT enter the replay window.
            Cast(g, p, "CS2_026"); // Frost Nova: freezes the enemy Yeti
            Check(yeti.IsFrozen, "pre-Vistah Frost Nova freezes the Yeti");

            var vistah = Cast(g, p, Vistah);
            Check(p.UsedMana == 5 && vistah.Zone == p.BoardZone &&
                p.BoardZone.Any(m => m.Card.Id == Vistah && m.AttackDamage == 5 && m.Health == 5),
                "Mistah Vistah costs 5 and enters as a 5/5");
            var vista = p.SecretZone.SingleOrDefault(s => s.Card.Id == Vista);
            Check(vista != null && ObjectiveRules.IsActive(vista) && ObjectiveRules.Remaining(vista) == 3 &&
                vista[GameTag.QUEST_PROGRESS] == 0, "Battlecry installs Scenic Vista with three turns remaining");
            Check(CastIds(g, HistoryCastKind.Player, p.Id).SequenceEqual(new[] { "CS2_026" }),
                "the pre-Vistah spell is a player cast fact, but the window marker starts after it");

            // Turn T (after Vistah): first in-window spell.
            Cast(g, p, "CS2_025"); // Arcane Explosion: 1 damage to the enemy Yeti
            Check(yeti.Health == 4 && ObjectiveRules.Remaining(vista) == 3,
                "in-window Arcane Explosion resolves; the objective does not tick on the turn it was played");

            // End T -> opponent's turn: the controller's objective does not tick.
            EndTurn(g);
            Check(g.CurrentPlayer == e && ObjectiveRules.IsActive(vista) && vista[GameTag.QUEST_PROGRESS] == 0 &&
                yeti.Health == 4, "the opponent's turn start does not tick Scenic Vista and nothing replays");
            // End opponent -> owner's turn T+1: tick 1 of 3.
            EndTurn(g);
            Check(g.CurrentPlayer == p && ObjectiveRules.Remaining(vista) == 2 && vista[GameTag.QUEST_PROGRESS] == 1 &&
                yeti.Health == 4 && CastIds(g, HistoryCastKind.Repeat, p.Id).Length == 0,
                "one turn later: progress 1/3, still nothing replayed");
            Check(!yeti.IsFrozen, "the enemy Yeti thawed at the end of its controller's turn");

            // T+1: second in-window spell.
            Cast(g, p, "CS2_026"); // Frost Nova: freezes the enemy Yeti again
            Check(yeti.IsFrozen, "in-window Frost Nova freezes the enemy Yeti");

            // End T+1 and opponent's turn -> owner's turn T+2: tick 2 of 3.
            EndTurn(g);
            EndTurn(g);
            Check(g.CurrentPlayer == p && ObjectiveRules.Remaining(vista) == 1 && vista[GameTag.QUEST_PROGRESS] == 2 &&
                yeti.Health == 4 && CastIds(g, HistoryCastKind.Repeat, p.Id).Length == 0 && !yeti.IsFrozen,
                "two turns later: progress 2/3, the Yeti thawed again, still nothing replayed");

            // T+2: third in-window spell.
            Cast(g, p, "CS2_025"); // Arcane Explosion: 1 damage to the enemy Yeti
            Check(yeti.Health == 3 && CastIds(g, HistoryCastKind.Repeat, p.Id).Length == 0,
                "third in-window spell resolves; still no replay during the casting turn");

            // End T+2 -> opponent's turn: still pending.
            EndTurn(g);
            Check(g.CurrentPlayer == e && ObjectiveRules.IsActive(vista) && yeti.Health == 3 &&
                CastIds(g, HistoryCastKind.Repeat, p.Id).Length == 0, "opponent's last turn keeps the objective pending");
            // End opponent -> owner's turn T+3: tick 3 of 3 -> Scenic Vista fires at start of turn.
            EndTurn(g);
            Check(g.CurrentPlayer == p && p.SecretZone.SingleOrDefault(s => s.Card.Id == Vista) == null && vista.Zone == p.GraveyardZone &&
                !ObjectiveRules.IsActive(vista), "at the start of the third turn after Vistah, Scenic Vista fires and retires");
            Check(CastIds(g, HistoryCastKind.Repeat, p.Id).SequenceEqual(new[] { "CS2_025", "CS2_026", "CS2_025" }),
                "replayed exactly the three in-window spells in cast order: Arcane Explosion, Frost Nova, Arcane Explosion (pre-Vistah Frost Nova excluded)");
            Check(yeti.Health == 1 && yeti.IsFrozen,
                "replay resolved in order: 4 -> 3 (Arcane Explosion), Frozen (Frost Nova), 3 -> 2 (Arcane Explosion)");
            Check(CastIds(g, HistoryCastKind.Player, p.Id).SequenceEqual(new[] { "CS2_026", "CS2_025", "CS2_026", "CS2_025" }),
                "replayed casts are recorded as Repeat, not as new player casts");
            Check(ObjectiveRules.Remaining(vista) == 0, "the retired objective has no remaining turns");
        }

        // A spell cast before Vistah in the same turn is not replayed even when another spell is in the window.
        {
            var g = Fight(seed: 59);
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
            Cast(g, p, "CS2_026"); // pre-Vistah Frost Nova: freezes Yeti, must not be replayed
            Cast(g, p, Vistah);
            Cast(g, p, "CS2_025"); // the only in-window player cast
            Check(yeti.Health == 4 && yeti.IsFrozen, "pre-Vistah Frost Nova and in-window Arcane Explosion resolved");
            for (int i = 0; i < 3; i++) { EndTurn(g); EndTurn(g); }
            Check(g.CurrentPlayer == p && yeti.Health == 3 && !yeti.IsFrozen,
                "only the in-window Arcane Explosion replayed (Yeti 4 -> 3, not re-frozen by the pre-Vistah Frost Nova)");
            Check(CastIds(g, HistoryCastKind.Repeat, p.Id).SequenceEqual(new[] { "CS2_025" }),
                "the pre-Vistah spell is outside the Scenic Vista window");
        }

        // No spells in the window: the objective still fires after three turns, replaying nothing.
        {
            var g = Fight(seed: 61);
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
            Cast(g, p, Vistah);
            var vista = p.SecretZone.Single(s => s.Card.Id == Vista);
            Check(ObjectiveRules.Remaining(vista) == 3, "no-spell fixture objective installed");
            for (int i = 0; i < 3; i++) { EndTurn(g); EndTurn(g); }
            Check(g.CurrentPlayer == p && p.SecretZone.SingleOrDefault(s => s.Card.Id == Vista) == null && vista.Zone == p.GraveyardZone &&
                CastIds(g, HistoryCastKind.Repeat, p.Id).Length == 0 && yeti.Health == 5 && yeti.Zone == p.Opponent.BoardZone,
                "an empty window fires cleanly after three turns and replays nothing");
        }

        // Killing Mistah Vistah does not cancel the already-started Scenic Vista objective.
        {
            var g = Fight(seed: 67);
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
            var vistah = Cast(g, p, Vistah);
            Core2026Proof.Kill(g, (Minion)vistah);
            Check(vistah.Zone == p.GraveyardZone && p.BoardZone.Count == 0, "Mistah Vistah is dead");
            Cast(g, p, "CS2_025");
            var vista = p.SecretZone.Single(s => s.Card.Id == Vista);
            Check(ObjectiveRules.IsActive(vista), "the objective survives its creator's death");
            for (int i = 0; i < 3; i++) { EndTurn(g); EndTurn(g); }
            Check(yeti.Health == 3 && CastIds(g, HistoryCastKind.Repeat, p.Id).SequenceEqual(new[] { "CS2_025" }),
                "the replay still fires after Vistah died");
        }

        // The opponent's spells in the window are not replayed by the controller's Scenic Vista.
        {
            var g = Fight(seed: 71);
            var p = g.Player1;
            var e = p.Opponent;
            var yeti = Core2026Proof.Summon(e, "CS2_182");
            Cast(g, p, Vistah);
            Cast(g, p, "CS2_025"); // controller's in-window spell: Yeti 5 -> 4
            EndTurn(g); // opponent turn T+1
            Check(g.CurrentPlayer == e, "opponent's turn in the window");
            int opponentDeckBefore = e.DeckZone.Count;
            Cast(g, e, "CS2_023"); // opponent's Arcane Intellect: draws 2 for the opponent
            Check(e.DeckZone.Count == opponentDeckBefore - 2 && yeti.Health == 4,
                "opponent cast Arcane Intellect during the window");
            int opponentDeckAfterCast = e.DeckZone.Count;
            EndTurn(g); // opponent ends -> owner's next turn: tick 1 of 3
            EndTurn(g); // owner ends -> opponent's next turn (normal turn-start draw)
            EndTurn(g); // opponent ends -> owner's next turn: tick 2 of 3
            EndTurn(g); // owner ends -> opponent's next turn (normal turn-start draw)
            EndTurn(g); // opponent ends -> owner's next turn: tick 3 of 3 -> due
            Check(g.CurrentPlayer == p, "back on the caster's turn T+3");
            Check(yeti.Health == 3 && CastIds(g, HistoryCastKind.Repeat, p.Id).SequenceEqual(new[] { "CS2_025" }),
                "only the controller's Arcane Explosion replayed");
            Check(CastIds(g, HistoryCastKind.Repeat, e.Id).Length == 0 &&
                e.DeckZone.Count == opponentDeckAfterCast - 2,
                "the opponent's Arcane Intellect was not replayed; only their two normal turn-start draws reduced their deck");
        }

        // Replayed targeted spells choose their target at random again rather than reusing the original target.
        {
            bool redirectedToOwnHero = false;
            int tested = 0;
            for (int seed = 1; seed <= 60 && !redirectedToOwnHero; seed++)
            {
                tested = seed;
                var g = Fight(seed: seed);
                var p = g.Player1;
                var e = p.Opponent;
                var vistah = Cast(g, p, Vistah);
                Core2026Proof.Kill(g, (Minion)vistah); // leave only the two heroes as legal Fireball targets
                Cast(g, p, "CS2_029", e.Hero); // original Fireball was aimed at the enemy hero: 30 -> 24
                Check(e.Hero.Health == 24 && p.Hero.Health == 30, "original Fireball hit only the enemy hero (seed " + seed + ")");
                for (int i = 0; i < 3; i++) { EndTurn(g); EndTurn(g); }
                Check(g.CurrentPlayer == p && CastIds(g, HistoryCastKind.Repeat, p.Id).SequenceEqual(new[] { "CS2_029" }),
                    "Fireball replayed once (seed " + seed + ")");
                int totalLost = (30 - p.Hero.Health) + (24 - e.Hero.Health);
                Check(totalLost == 6, "the replayed Fireball dealt exactly 6 damage across both heroes (seed " + seed + ")");
                redirectedToOwnHero = p.Hero.Health == 24 && e.Hero.Health == 24;
            }
            Check(redirectedToOwnHero, "across " + tested + " seeds the replayed Fireball chose the caster's own hero at least once, proving retargeting");
        }

        // Snapshot and exact clone preserve the installed objective, the window marker, the elapsed progress and the ledger.
        {
            var g = Fight(seed: 73);
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
            Cast(g, p, Vistah);
            Cast(g, p, "CS2_025"); // first in-window spell; Yeti 5 -> 4
            Check(yeti.Health == 4 && p.SecretZone.SingleOrDefault(s => s.Card.Id == Vista) != null,
                "snapshot fixture has one in-window spell");
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            var clone = g.CloneExact(history: true);
            foreach (var (game, label) in new[] { (restored, "snapshot"), (clone, "clone") })
            {
                var rp = game.Player1;
                var re = rp.Opponent;
                var ryeti = re.BoardZone.Single(m => m.Card.Id == "CS2_182");
                var rvista = rp.SecretZone.SingleOrDefault(s => s.Card.Id == Vista);
                Check(rvista != null && ObjectiveRules.Remaining(rvista) == 3 && ryeti.Health == 4,
                    "Scenic Vista objective and elapsed state survive " + label);
                EndTurn(game); EndTurn(game); // T+1: tick 1
                Check(game.CurrentPlayer == rp && ObjectiveRules.Remaining(rvista) == 2 && ryeti.Health == 4,
                    "restored " + label + " ticks to 1/3 without replaying");
                Cast(game, rp, "CS2_026"); // in-window Frost Nova on T+1
                Check(ryeti.IsFrozen, "restored " + label + " resolves a new in-window spell");
                EndTurn(game); EndTurn(game); // T+2: tick 2
                Check(game.CurrentPlayer == rp && ObjectiveRules.Remaining(rvista) == 1 && !ryeti.IsFrozen && ryeti.Health == 4,
                    "restored " + label + " ticks to 2/3 without replaying");
                Cast(game, rp, "CS2_025"); // in-window Arcane Explosion on T+2; Yeti 4 -> 3
                Check(ryeti.Health == 3, "restored " + label + " resolves the third in-window spell");
                EndTurn(game); EndTurn(game); // T+3: tick 3 -> due
                Check(ryeti.Health == 1 && ryeti.IsFrozen &&
                    CastIds(game, HistoryCastKind.Repeat, rp.Id).SequenceEqual(new[] { "CS2_025", "CS2_026", "CS2_025" }),
                    "restored " + label + " fires Scenic Vista at T+3 and replays all three spells in order");
                Check(rp.SecretZone.SingleOrDefault(s => s.Card.Id == Vista) == null && rvista.Zone == rp.GraveyardZone,
                    "restored " + label + " retires the Scenic Vista objective");
            }
        }
    }

    // ---- all four cards also work without PowerHistory recording (AI / simulation mode) ------------------

    private static void NoHistoryMode()
    {
        // TTN_955 Bloom and Growth.
        {
            var g = Fight(history: false);
            var p = g.Player1;
            var poolIds = new HashSet<string>(NaturePool(g, p).Select(c => c.Id));
            var gift = ToHand(p, Gift);
            Check(Play(g, p, gift, branch: 1) == 2, "history=False: Gift Bloom costs 2");
            Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Type == CardType.SPELL &&
                c.Card[GameTag.SPELL_SCHOOL] == 4 && poolIds.Contains(c.Card.Id)),
                "history=False: Bloom still generates two random Nature spells");
        }
        {
            var g = Fight(history: false);
            var p = g.Player1;
            var fireball = ToHand(p, "CS2_029");
            var yeti = ToHand(p, "CS2_182");
            Check(Play(g, p, ToHand(p, Gift), branch: 2) == 2, "history=False: Gift Growth costs 2");
            Check(fireball.Cost == 3 && yeti.Cost == 4, "history=False: Growth reduces hand spells only");
            int before = p.Opponent.Hero.Health;
            Check(Play(g, p, fireball, p.Opponent.Hero) == 3 && before - p.Opponent.Hero.Health == 6,
                "history=False: reduced Fireball pays 3 and deals 6");
        }

        // SC_753 kill discount and SC_755 next-card discount.
        {
            var g = Fight(history: false);
            var p = g.Player1;
            var enemy = Core2026Proof.Summon(p.Opponent, "CS2_120");
            var carrier = ToHand(p, "SC_756");
            Cast(g, p, Cannon, enemy);
            Check(enemy.Zone == p.Opponent.GraveyardZone && ControlCount(p, PsionicPower) == 1 && carrier.Cost == 11,
                "history=False: Photon Cannon kill still attaches SC_755e and discounts Protoss minions");
        }
        {
            var g = Fight(history: false);
            var p = g.Player1;
            var interceptor = ToHand(p, "SC_756t");
            var chrono = ToHand(p, "SC_750");
            Cast(g, p, Pylons);
            Check(ControlCount(p, PsionicMatrix) == 1 && interceptor.Cost == 0 && chrono.Cost == 2,
                "history=False: Construct Pylons attaches the one-turn SC_755e2 and discounts the next Protoss card");
            Check(Play(g, p, chrono) == 2 && chrono.Zone == p.GraveyardZone && ControlCount(p, PsionicMatrix) == 0,
                "history=False: the next Protoss card pays 2 and consumes the pending discount");
            EndTurn(g);
            EndTurn(g);
            var later = ToHand(p, "SC_750");
            Check(later.Cost == 4 && ControlCount(p, PsionicMatrix) == 0, "history=False: the one-turn discount expires");
        }

        // VAC_519 still records paid casts in HistoryFacts and replays them after three turns without PowerHistory.
        {
            var g = Fight(seed: 83, history: false);
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
            Cast(g, p, Vistah);
            Cast(g, p, "CS2_025");
            var vista = p.SecretZone.SingleOrDefault(s => s.Card.Id == Vista);
            Check(vista != null && ObjectiveRules.Remaining(vista) == 3 && yeti.Health == 4,
                "history=False: Mistah Vistah installs Scenic Vista; Arcane Explosion resolves");
            for (int i = 0; i < 3; i++) { EndTurn(g); EndTurn(g); }
            Check(g.CurrentPlayer == p && yeti.Health == 3 &&
                CastIds(g, HistoryCastKind.Repeat, p.Id).SequenceEqual(new[] { "CS2_025" }),
                "history=False: Scenic Vista replays the in-window spell after three turns");
            Check(p.SecretZone.SingleOrDefault(s => s.Card.Id == Vista) == null && vista.Zone == p.GraveyardZone,
                "history=False: Scenic Vista retires after firing");
        }
    }
}
