using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// TITANS (set 1858) Sparkbot batch, official zhCN names from the pinned 37.2.0.258741 catalog and English
    /// name/text from facts/violet-hold-2026-09.json:
    ///   TTN_860 无人机拆解器 (Drone Deconstructor), dbf 98105 — 1-mana Neutral Common 1/2 Mechanical minion:
    ///     Battlecry: Get a 1/1 Magnetic Sparkbot with a random Bonus Effect.
    ///   TTN_719 废料回收 (From the Scrapheap), dbf 97638 — 2-mana Rogue Common spell:
    ///     Get three 1/1 Magnetic Sparkbots with random Bonus Effects.
    ///   TTN_719t..TTN_719t7 火花机器人 (Sparkbot), dbf 97630..97637 — eight 1-mana Neutral noncollectible 1/1
    ///     Mechanical tokens printed with Magnetic and one Bonus Effect keyword each:
    ///     圣盾 (Divine Shield), 嘲讽 (Taunt), 突袭 (Rush), 风怒 (Windfury), 剧毒 (Poisonous), 扰魔 (Elusive),
    ///     复生 (Reborn), 吸血 (Lifesteal).
    /// Both generators pick independently and uniformly from exactly those eight tokens by game.Random, then add the
    /// chosen physical token through the normal hand-arrival path: a full hand burns the overflow card to the graveyard.
    /// The tokens are real Magnetic cards: playing one (or dropping it onto a friendly Mech on a full board) merges its
    /// printed +1/+1 and its official keyword enchantment into the host. The official merge enchantments are the shared
    /// 火花机器人 Bonus Effect actors TTN_719e..TTN_719e7, already registered by TheLostCityCards through
    /// <see cref="BonusEffects.ConfigureEnchantment"/>; the tokens name them in printed tag 2787.
    /// Registered by <see cref="WildModules"/> with the other Wild batches; excluded from the frozen legacy pools.
    /// </summary>
    internal static class WildSparkbotBatch
    {
        internal const int Titans = 1858;
        internal const string DroneDeconstructor = "TTN_860";
        internal const string FromTheScrapheap = "TTN_719";

        /// <summary>The eight printed Sparkbot tokens in official catalog order (TTN_719t, TTN_719t1..t7).</summary>
        internal static readonly string[] Sparkbots =
        {
            "TTN_719t", "TTN_719t1", "TTN_719t2", "TTN_719t3", "TTN_719t4", "TTN_719t5", "TTN_719t6", "TTN_719t7"
        };

        // Printed DBF ids in the same order as Sparkbots, and the dbfId of each token's official Magnetic enchantment
        // (printed tag 2787): TTN_719e, TTN_719e1..e7.
        private static readonly int[] SparkbotDbfs = { 97630, 97631, 97632, 97633, 97634, 97635, 97636, 97637 };
        private static readonly int[] SparkbotEnchantDbfs = { 97639, 104883, 104884, 104885, 104886, 104887, 104888, 104889 };

        // The one keyword each token prints besides Magnetic, in catalog order.
        private static readonly GameTag[] SparkbotKeywords =
        {
            GameTag.DIVINE_SHIELD, GameTag.TAUNT, GameTag.RUSH, GameTag.WINDFURY,
            GameTag.POISONOUS, BonusEffects.Elusive, GameTag.REBORN, GameTag.LIFESTEAL
        };

        // Raw English card text carried by the facts overlay, asserted at registration.
        private static readonly string[] SparkbotTexts =
        {
            "<b>Magnetic</b>\n<b>Divine Shield</b>",
            "<b>Magnetic</b>\n<b>Taunt</b>",
            "<b>Magnetic</b>\n<b>Rush</b>",
            "<b>Magnetic</b>\n<b>Windfury</b>",
            "<b>Magnetic</b>\n<b>Poisonous</b>",
            "<b>Magnetic</b>\n<b>Elusive</b>",
            "<b>Magnetic</b>\n<b>Reborn</b>",
            "<b>Magnetic</b>\n<b>Lifesteal</b>"
        };

        // Printed client tag 2787: dbfId of the enchantment a Magnetic minion merges into its host
        // (MagneticTask reads it; TTN_730t etc. use the same tag).
        internal const GameTag MagneticEnchantmentTag = (GameTag)2787;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [TTN_860] 无人机拆解器 (Drone Deconstructor) — dbf 98105, 1-mana Neutral Common 1/2 Mechanical minion.
            // 战吼：获取一张1/1并具有磁力和一项随机额外效果的火花机器人。
            register(98105, DroneDeconstructor, card =>
            {
                Require(card, "Drone Deconstructor", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 1, 1, 2, true);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 0
                    || card.Modular || card[GameTag.MODULAR] != 0 || card[(GameTag)2787] != 0
                    || card[(GameTag)1452] != 0
                    || card.Text != "[x]<b>Battlecry:</b> Get a 1/1\n<b>Magnetic</b> Sparkbot with a\nrandom <b>Bonus Effect</b>.")
                    throw new InvalidOperationException("Unexpected printed card: " + DroneDeconstructor);
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(DroneDeconstructorBattlecry) };
            });

            // [TTN_719] 废料回收 (From the Scrapheap) — dbf 97638, 2-mana Rogue Common spell.
            // 获取三张1/1并具有磁力和随机额外效果的火花机器人。
            register(97638, FromTheScrapheap, card =>
            {
                Require(card, "From the Scrapheap", CardType.SPELL, CardClass.ROGUE, Rarity.COMMON, 2, 0, 0, true);
                if (card[GameTag.BATTLECRY] != 0 || card[GameTag.DEATHRATTLE] != 0 || card[GameTag.SPELL_SCHOOL] != 0
                    || card.Modular || card[GameTag.MODULAR] != 0 || card[(GameTag)2787] != 0
                    || card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] != 97631
                    || card.Text != "Get three 1/1 <b>Magnetic</b> Sparkbots with random <b>Bonus Effects</b>.")
                    throw new InvalidOperationException("Unexpected printed card: " + FromTheScrapheap);
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(FromTheScrapheapSpell) };
            });

            // [TTN_719t..TTN_719t7] 火花机器人 (Sparkbot) — dbf 97630..97637, eight 1-mana Neutral noncollectible
            // 1/1 Mechanical tokens: Magnetic plus one printed keyword each. The noncollectible Rarity stays INVALID.
            for (int i = 0; i < Sparkbots.Length; i++)
            {
                int index = i;
                string id = Sparkbots[index];
                register(SparkbotDbfs[index], id, card =>
                {
                    Require(card, "Sparkbot", CardType.MINION, CardClass.NEUTRAL, Rarity.INVALID, 1, 1, 1, false);
                    if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                        || card[GameTag.BATTLECRY] != 0 || card[GameTag.DEATHRATTLE] != 0
                        || card[MagneticEnchantmentTag] != SparkbotEnchantDbfs[index]
                        || card.Text != SparkbotTexts[index])
                        throw new InvalidOperationException("Unexpected printed card: " + id);
                    // Every printed keyword and the native Card flags must match this token and no other:
                    // Divine Shield, Taunt, Rush, Windfury, Poisonous, Elusive, Reborn, Lifesteal.
                    for (int k = 0; k < SparkbotKeywords.Length; k++)
                        if (card[SparkbotKeywords[k]] != (k == index ? 1 : 0))
                            throw new InvalidOperationException("Unexpected printed keywords: " + id);
                    if (card.DivineShield != (index == 0) || card.Taunt != (index == 1) || card.Rush != (index == 2)
                        || card.Windfury != (index == 3) || card.Poisonous != (index == 4)
                        || card.CantBeTargetedBySpells != (index == 5) || card.CantBeTargetedByHeroPowers != (index == 5)
                        || card.LifeSteal != (index == 7))
                        throw new InvalidOperationException("Unexpected printed keywords: " + id);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    // The printed Magnetic PowerTask. Attach resolves the official merge enchantment through tag 2787.
                    card.Power = new Power { PowerTask = new MagneticTask() };
                });
            }
        }

        private static void Require(Card card, string name, CardType type, CardClass cls, Rarity rarity, int cost,
            int attack, int health, bool collectible)
        {
            if (card == null || card.AssetId <= 0 || card.Name != name || card.Type != type || card.Class != cls
                || card.Rarity != rarity || card.Cost != cost || card.ATK != attack || card.Health != health
                || card.Collectible != collectible || (int)card.Set != Titans)
                throw new InvalidOperationException("Unexpected printed card: " + (card?.Id ?? "<null>"));
        }

        // ---------------------------------------------------------------- generation

        // TTN_860 无人机拆解器 — Battlecry: add one random Sparkbot to the controller's hand. Brann (ExtraBattlecry)
        // repeats the PowerTask, so the two tokens are drawn independently.
        private static void DroneDeconstructorBattlecry(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            AddRandomSparkbot(game, controller, source);
        }

        // TTN_719 废料回收 — add three independently random Sparkbots to the controller's hand. The spell has no target
        // and Spell Damage is irrelevant; each card is added one at a time, so hand overflow burns the extras in order.
        private static void FromTheScrapheapSpell(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            for (int i = 0; i < 3; i++)
                AddRandomSparkbot(game, controller, source);
        }

        // One uniform draw from exactly the eight printed Sparkbot tokens (duplicates across separate draws are
        // allowed). The physical token enters the hand through Generic.AddHandPhase, the ordinary hand-arrival path:
        // it keeps its printed 1-Cost 1/1 stats and tags, credits the generating card as creator, records a Generated
        // hand entry in history, and is burned to the graveyard when the hand is already full.
        private static void AddRandomSparkbot(Game game, Controller controller, IEntity source)
        {
            int index = game.Random.Next(Sparkbots.Length);
            game.OnRandomHappened(true);
            IPlayable token = Entity.FromCard(controller, Cards.FromId(Sparkbots[index]), new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            Generic.AddHandPhase(controller, token);
        }
    }
}
