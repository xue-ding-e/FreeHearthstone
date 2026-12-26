using System;
using System.Collections.Generic;
using System.Linq;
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
    /// TITANS (set 1858) eighth collectible batch: the two "Seedling" in-hand growers.
    /// TTN_950 Forest Seedlings (林木幼苗) — 1-mana Druid Common spell: Summon two 1/1 Saplings. (Blossoms in 2 turns.)
    /// TTN_930 Frost Lotus Seedling (雪莲幼苗) — 3-mana Druid Rare Nature spell: Draw 1 card. Gain 5 Armor. (Blossoms in 3 turns.)
    /// Each is a spell that transforms while held in hand after the printed number of the controller's turn ends
    /// (hearthstone.wiki.gg Forest Seedlings / Frost Lotus Seedling: "After N turns while in the player's hand, this
    /// transforms into ..."), using the shared HandProgressRules OwnerTurnEnds counter (TAG_SCRIPT_DATA_NUM_1 = printed
    /// 2 / 3). The grown spells are the official noncollectible tokens TTN_950t3 Forest Blossoms (1-mana Druid Common:
    /// Summon two 2/2 Treants — the shared TITANS Treant token TTN_950t2) and TTN_930t Frost Lotus Blossom
    /// (3-mana Druid Rare Nature: Draw 2 cards. Gain 10 Armor.). The 1/1 Sapling token is TTN_950t
    /// (dbf 97585, 1-mana Druid Common noncollectible 1/1).
    ///
    /// Official 37.2.0.258741 zhCN text: 林木幼苗 "召唤两个1/1的树苗。（2回合后长成）"; 林木成株 "召唤两个2/2的树人。";
    /// 雪莲幼苗 "抽一张牌。获得5点护甲值。（3回合后长成。）"; 雪莲成株 "抽两张牌。获得10点护甲值。"; 树苗 (token).
    /// English names/texts/DBFs/classes/rarities/stats/tags come from facts/violet-hold-2026-09.json.
    /// </summary>
    internal static class WildTitansBatchH
    {
        internal const int Titans = 1858;
        internal const string SaplingId = "TTN_950t";
        internal const int SaplingDbf = 97585;
        internal const string TreantId = "TTN_950t2";
        internal const string ForestSeedlingsId = "TTN_950";
        internal const string ForestBlossomsId = "TTN_950t3";
        internal const string FrostLotusSeedlingId = "TTN_930";
        internal const string FrostLotusBlossomId = "TTN_930t";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            void Require(Card card, string name, CardType type, CardClass cls, Rarity rarity, int cost,
                int attack, int health, bool collectible = true)
            {
                if (card == null || card.AssetId <= 0 || card.Name != name || card.Type != type || card.Class != cls
                    || card.Rarity != rarity || card.Cost != cost || card.ATK != attack || card.Health != health
                    || card.Collectible != collectible || (int)card.Set != Titans)
                    throw new InvalidOperationException("Unexpected printed card: " + (card?.Id ?? "<null>") + " got "
                        + card?.AssetId + "/" + card?.Name + "/" + card?.Type + "/" + card?.Class + "/" + card?.Rarity
                        + "/" + card?.Cost + "/" + card?.ATK + "/" + card?.Health + "/" + card?.Collectible + "/" + (int?)card?.Set
                        + " expected " + name + "/" + type + "/" + cls + "/" + rarity + "/" + cost + "/" + attack
                        + "/" + health + "/" + collectible + "/" + Titans);
            }

            // ============================================================ DRUID — SEEDLINGS

            // [TTN_950] 林木幼苗 (Forest Seedlings) — dbf 97584, 1-mana Druid Common spell.
            // Summon two 1/1 Saplings. (Blossoms in 2 turns.) The spell is cast immediately (resolves into two Saplings);
            // a copy held in hand counts down two of its controller's turn ends and then transforms into TTN_950t3.
            // The printed countdown lives in TAG_SCRIPT_DATA_NUM_1 = 2 and is enforced by HandProgressRules.
            Add(97584, "TTN_950", card =>
            {
                Require(card, "Forest Seedlings", CardType.SPELL, CardClass.DRUID, Rarity.COMMON, 1, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 2
                    || card.Text != "Summon two\n1/1 Saplings.\n<i>(Blossoms in @ |4(turn, turns).)</i>")
                    throw new InvalidOperationException("Unexpected printed card: TTN_950");
                card.HandProgress = new HandProgressDefinition(ForestBlossomsId, 2, HandProgressMode.OwnerTurnEnds);
                card.Power = new Power { PowerTask = new SummonTask(SaplingId, 2) };
            });

            // [TTN_950t] 树苗 (Sapling) — dbf 97585, 1-mana Druid noncollectible 1/1 minion token.
            Add(97585, SaplingId, card =>
            {
                Require(card, "Sapling", CardType.MINION, CardClass.DRUID, Rarity.INVALID, 1, 1, 1, false);
                if (card.Text != "" || card[GameTag.TAUNT] != 0 || card.Races.Any())
                    throw new InvalidOperationException("Unexpected printed token: TTN_950 Sapling (dbf 97585)");
                card.Power = new Power();
            });

            // [TTN_950t3] 林木成株 (Forest Blossoms) — dbf 100985, 1-mana Druid Common noncollectible spell token.
            // The grown form of Forest Seedlings: Summon two 2/2 Treants (the shared TITANS Treant token 99806).
            Add(100985, "TTN_950t3", card =>
            {
                Require(card, "Forest Blossoms", CardType.SPELL, CardClass.DRUID, Rarity.COMMON, 1, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card.Text != "Summon two\n2/2 Treants.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_950t3 Forest Blossoms (dbf 100985)");
                card.Power = new Power { PowerTask = new SummonTask(TreantId, 2) };
            });

            // [TTN_930] 雪莲幼苗 (Frost Lotus Seedling) — dbf 97627, 3-mana Druid Rare Nature spell.
            // Draw 1 card. Gain 5 Armor. (Blossoms in 3 turns.) Same in-hand transform rule with printed counter 3;
            // the immediate resolution draws one card then gains 5 Armor for the controller's hero.
            Add(97627, "TTN_930", card =>
            {
                Require(card, "Frost Lotus Seedling", CardType.SPELL, CardClass.DRUID, Rarity.RARE, 3, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 3
                    || card.Text != "Draw 1 card.\nGain 5 Armor.\n<i>(Blossoms in @ |4(turn, turns).)</i>")
                    throw new InvalidOperationException("Unexpected printed card: TTN_930");
                card.HandProgress = new HandProgressDefinition(FrostLotusBlossomId, 3, HandProgressMode.OwnerTurnEnds);
                card.Power = new Power { PowerTask = ComplexTask.Create(new DrawTask(1), new ArmorTask(5)) };
            });

            // [TTN_930t] 雪莲成株 (Frost Lotus Blossom) — dbf 97628, 3-mana Druid Rare noncollectible Nature spell token.
            // The grown form of Frost Lotus Seedling: Draw 2 cards. Gain 10 Armor.
            Add(97628, "TTN_930t", card =>
            {
                Require(card, "Frost Lotus Blossom", CardType.SPELL, CardClass.DRUID, Rarity.RARE, 3, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card.Text != "Draw 2 cards.\nGain 10 Armor.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_930t Frost Lotus Blossom (dbf 97628)");
                card.Power = new Power { PowerTask = ComplexTask.Create(new DrawTask(2), new ArmorTask(10)) };
            });
        }
    }
}
