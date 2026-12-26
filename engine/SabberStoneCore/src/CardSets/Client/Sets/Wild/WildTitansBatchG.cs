using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// TITANS (set 1858) seventh collectible batch: the complete Death Knight Plague package. Six collectibles
    /// (TTN_450 Distressed Kvaldir, TTN_454 Down with the Ship, TTN_455 Tomb Traitor, TTN_459 Chained Guardian,
    /// TTN_736 Staff of the Primus, TTN_850 Helya), the three Casts-When-Drawn Plague spells TTN_450t Blood Plague /
    /// TTN_450t2 Unholy Plague / TTN_450t3 Frost Plague, and the official enchantments TTN_450e, TTN_450e2 and
    /// TTN_850e1. Shared shuffle/draw/destroy/cost rules live in <see cref="PlagueRules"/>; the Unholy Plague's 2/2
    /// Undead is the existing RLK_070t Neutral token.
    ///
    /// Official 37.2.0.258741 zhCN names/texts: 困苦的克瓦迪尔 (TTN_450) "亡语：随机将两张疫病牌洗入你对手的牌库。";
    /// 殉船 (TTN_454) "造成$3点伤害。随机将两张疫病牌洗入你对手的牌库。"; 墓地叛徒 (TTN_455) "战吼：摧毁你对手牌库中的一张疫病牌，
    /// 对所有敌方随从造成3点伤害。"; 链缚守护者 (TTN_459) "突袭，复生。在本局对战中，每有一张疫病牌被洗入敌方牌库，本牌的法力值消耗便减少（1）点。";
    /// 兵主之杖 (TTN_736) "在你的英雄攻击后，随机将一张疫病牌洗入你对手的牌库。"; 海拉 (TTN_850) "战吼：将全部三种疫病牌洗入你对手的
    /// 牌库。在本局对战中，对手抽到的疫病不会终结。"; 霜冷伤寒 (TTN_450e / TTN_450e2); 鲜血疫病 (TTN_450t); 邪恶疫病 (TTN_450t2);
    /// 冰霜疫病 (TTN_450t3). DBF ids, English names/texts, classes, rarities, stats, races, runes and keyword tags were
    /// checked against facts/violet-hold-2026-09.json and cross-checked against the pinned 37.2.0.258741 zhCN catalog.
    /// </summary>
    internal static class WildTitansBatchG
    {
        internal const string Name = "WildTitansBatchG";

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
                    || card.Collectible != collectible || (int)card.Set != PlagueRules.Titans)
                    throw new InvalidOperationException("Unexpected printed card: " + (card?.Id ?? "<null>") + " got "
                        + card?.AssetId + "/" + card?.Name + "/" + card?.Type + "/" + card?.Class + "/" + card?.Rarity
                        + "/" + card?.Cost + "/" + card?.ATK + "/" + card?.Health + "/" + card?.Collectible + "/" + (int?)card?.Set
                        + " expected " + name + "/" + type + "/" + cls + "/" + rarity + "/" + cost + "/" + attack
                        + "/" + health + "/" + collectible + "/" + PlagueRules.Titans);
            }

            void RequireEnchant(Card card, string name, string text)
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible
                    || (int)card.Set != PlagueRules.Titans || card.Name != name || card.Class != CardClass.DEATHKNIGHT
                    || card.Text != text)
                    throw new InvalidOperationException("Unexpected printed enchantment: " + (card?.Id ?? "<null>")
                        + " got " + card?.AssetId + "/" + card?.Name + "/" + card?.Class + "/" + card?.Type + "/"
                        + card?.Collectible + "/'" + card?.Text + "' expected " + name + "/" + text);
            }

            void Target(Card card, params PlayReq[] reqs) =>
                card.SetPlayRequirements(reqs.ToDictionary(r => r, r => 0));

            // ============================================================ DEATH KNIGHT — PLAGUE PACKAGE

            // [TTN_450] 困苦的克瓦迪尔 (Distressed Kvaldir) — dbf 97269, 2-mana DK Epic 3/2 Undead (2 Unholy runes).
            // Deathrattle: Shuffle two random Plagues into your opponent's deck. Two independent random picks from
            // Blood/Unholy/Frost with replacement; each is shuffled at a random deck position through the shared
            // ShuffleIntoDeck path (a full deck rejects it), and each successful shuffle credits TTN_459.
            Add(97269, "TTN_450", card =>
            {
                Require(card, "Distressed Kvaldir", CardType.MINION, CardClass.DEATHKNIGHT, Rarity.EPIC, 2, 3, 2);
                if (!card.IsRace(Race.UNDEAD) || card[GameTag.DEATHRATTLE] != 1 || card[GameTag.BATTLECRY] != 0
                    || card[GameTag.COST_UNHOLY] != 2 || card[GameTag.COST_FROST] != 0 || card[GameTag.COST_BLOOD] != 0
                    || card.Text != "<b>Deathrattle:</b> Shuffle two random Plagues into your opponent's deck.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_450");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        // Deathrattle tasks run with the dying minion as source and its controller as caster.
                        PlagueRules.ShuffleTwoRandomPlagues(g, c, s as IPlayable);
                    })
                };
            });

            // [TTN_454] 殉船 (Down with the Ship) — dbf 97282, 2-mana DK Rare Shadow spell (1 Unholy rune).
            // Deal $3 damage (any character; scales with Spell Damage). Shuffle two random Plagues into your
            // opponent's deck regardless of what the damage hit or whether it was prevented.
            Add(97282, "TTN_454", card =>
            {
                Require(card, "Down with the Ship", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.RARE, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6 || card[GameTag.COST_UNHOLY] != 1 || card[GameTag.COST_FROST] != 0
                    || card[GameTag.COST_BLOOD] != 0
                    || card.Text != "Deal $3 damage. Shuffle two random Plagues into your opponent's deck.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_454");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        PlagueRules.ShuffleTwoRandomPlagues(g, c, s as IPlayable);
                    })
                };
            });

            // [TTN_455] 墓地叛徒 (Tomb Traitor) — dbf 97394, 4-mana DK Rare 4/3 (1 Unholy rune).
            // Battlecry: Destroy a Plague in your opponent's deck to deal 3 damage to all enemy minions. The AoE is
            // conditional on actually destroying a Plague: with no Plague in the opponent's deck the Battlecry does
            // nothing. Which Plague is destroyed is uniformly random (the deck is hidden); it moves to the opponent's
            // graveyard, is not drawn or cast, and does not trigger Helya or count as a shuffle. Battlecry damage is
            // not spell damage.
            Add(97394, "TTN_455", card =>
            {
                Require(card, "Tomb Traitor", CardType.MINION, CardClass.DEATHKNIGHT, Rarity.RARE, 4, 4, 3);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 0 || card[GameTag.COST_UNHOLY] != 1
                    || card[GameTag.COST_FROST] != 0 || card[GameTag.COST_BLOOD] != 0
                    || card.Text != "<b>Battlecry:</b> Destroy a Plague in your opponent's deck to deal 3 damage to all enemy minions.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_455");
                card.Power = new Power { PowerTask = new CustomTask(TombTraitor) };
            });

            // [TTN_459] 链缚守护者 (Chained Guardian) — dbf 97467, 11-mana DK Epic 8/5 (1 Unholy rune). Rush, Reborn.
            // Costs (1) less for each Plague shuffled into the enemy deck this game: the in-hand cost aura reads its
            // controller's private PlagueRules counter, refreshed through the shared AdaptiveCostEffect evaluation
            // (floored at 0 by the cost manager). Keyword behaviour comes from the printed RUSH/REBORN tags.
            Add(97467, "TTN_459", card =>
            {
                Require(card, "Chained Guardian", CardType.MINION, CardClass.DEATHKNIGHT, Rarity.EPIC, 11, 8, 5);
                if (card[GameTag.RUSH] != 1 || card[GameTag.REBORN] != 1 || card[GameTag.BATTLECRY] != 0
                    || card[GameTag.DEATHRATTLE] != 0 || card[GameTag.COST_UNHOLY] != 1 || card[GameTag.COST_FROST] != 0
                    || card[GameTag.COST_BLOOD] != 0
                    || card.Text != "[x]<b><b>Rush</b>, Reborn</b>\nCosts (1) less for each\nPlague shuffled into the\n_enemy deck this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_459");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => PlagueRules.ShuffledIntoEnemyDeck(p.Controller))
                };
            });

            // [TTN_736] 兵主之杖 (Staff of the Primus) — dbf 98283, 1-mana DK Common 1/3 weapon (2 Unholy runes).
            // After your hero attacks, shuffle a random Plague into your opponent's deck. The AFTER_ATTACK HERO
            // trigger fires once per hero attack while this weapon is the equipped one (the TTN_467/725 pattern),
            // picks one of the three Plagues at random and credits TTN_459.
            Add(98283, "TTN_736", card =>
            {
                Require(card, "Staff of the Primus", CardType.WEAPON, CardClass.DEATHKNIGHT, Rarity.COMMON, 1, 1, 3);
                if (card[GameTag.TRIGGER_VISUAL] != 1 || card[GameTag.COST_UNHOLY] != 2 || card[GameTag.COST_FROST] != 0
                    || card[GameTag.COST_BLOOD] != 0
                    || card.Text != "After your hero attacks, shuffle a random\nPlague into your opponent's deck.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_736");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                            PlagueRules.ShuffleRandomPlague(g, c, s as IPlayable ?? c.Hero))
                    }
                };
            });

            // [TTN_850] 海拉 (Helya) — dbf 97683, 4-mana DK Legendary 4/4 (1 Unholy rune).
            // Battlecry: Shuffle all three Plagues (one Blood, one Unholy, one Frost) into your opponent's deck; each
            // counts toward TTN_459. Plagues they draw this game are unending: attach the official playerbound
            // enchantment TTN_850e1 to the opponent; it stays for the rest of the game even if Helya leaves play and
            // could otherwise be Silenced, and replaying Helya does not stack it (the unending rule is a flag).
            Add(97683, "TTN_850", card =>
            {
                Require(card, "Helya", CardType.MINION, CardClass.DEATHKNIGHT, Rarity.LEGENDARY, 4, 4, 4);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.ELITE] != 1 || card[GameTag.COST_UNHOLY] != 1
                    || card[GameTag.COST_FROST] != 0 || card[GameTag.COST_BLOOD] != 0
                    || card.Text != "[x]<b>Battlecry:</b> Shuffle all three\nPlagues into your opponent's\ndeck. Plagues they draw this\ngame are unending.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_850");
                card.Power = new Power { PowerTask = new CustomTask(HelaBattlecry) };
            });

            // [TTN_850e1] 海拉 (Helya) — dbf 102033: official playerbound enchantment "Diseases are unending."
            // Attached to the opponent (target) by the Helya player (controller). Its ENEMY-source DRAW trigger fires
            // when the marked opponent draws any card; the task filters for the three Plague spells and immediately
            // shuffles a fresh copy of the drawn Plague into that opponent's deck (credited to the Helya player).
            Add(102033, "TTN_850e1", card =>
            {
                RequireEnchant(card, "Helya", "Diseases are unending.");
                if (card[GameTag.TRIGGER_VISUAL] != 1)
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_850e1 trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is IPlayable drawn) PlagueRules.UnendingOnDraw(g, c, s, drawn);
                        })
                    }
                };
            });

            // ---- The three Casts-When-Drawn Plague spells (noncollectible 1-mana DK spells, ImmuneToSpellpower).
            // The shared Draw pipeline casts a CASTSWHENDRAWN spell through its TopdeckTask while the drawn card is
            // still in hand: the task resolves the plague and then draws the replacement card (DrawTask(1)), so the
            // draw is not wasted. PowerTask performs the same effect without the replacement draw if the spell is
            // ever cast directly. Ordering: Helya's DRAW trigger runs before this TOPDECK task, so the unending copy
            // is already in the deck when the plague resolves and the replacement card is drawn.

            // [TTN_450t] 鲜血疫病 (Blood Plague) — dbf 101924. Casts When Drawn: Take 2 damage (the drawing player's
            // hero, not Spell Damage scaled). Restore 2 Health to the enemy hero (the opposing hero; capped by max
            // Health and routed through the shared healing pipeline).
            Add(101924, "TTN_450t", card =>
            {
                Require(card, "Blood Plague", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.CASTSWHENDRAWN] != 1 || card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "<b>Casts When Drawn</b>\nTake 2 damage.\nRestore 2 Health\nto the enemy hero.")
                    throw new InvalidOperationException("Unexpected printed token: TTN 101924 Blood Plague");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(BloodPlagueEffect),
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        BloodPlagueEffect(g, c, s, t, stack);
                        new DrawTask(1).Process(g, c, s, t, stack);
                    })
                };
            });

            // [TTN_450t2] 邪恶疫病 (Unholy Plague) — dbf 101927. Casts When Drawn: Take 2 damage. Summon a 2/2 Undead
            // for your opponent: the existing RLK_070t Undead Peasant token on the opposing board (SummonOpTask; a full
            // enemy board simply summons nothing).
            Add(101927, "TTN_450t2", card =>
            {
                Require(card, "Unholy Plague", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.CASTSWHENDRAWN] != 1 || card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "<b>Casts When Drawn</b>\nTake 2 damage.\nSummon a 2/2 Undead for your opponent. ")
                    throw new InvalidOperationException("Unexpected printed token: TTN 101927 Unholy Plague");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(UnholyPlagueEffect),
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        UnholyPlagueEffect(g, c, s, t, stack);
                        new DrawTask(1).Process(g, c, s, t, stack);
                    })
                };
            });

            // [TTN_450t3] 冰霜疫病 (Frost Plague) — dbf 101928. Casts When Drawn: Take 2 damage. Your next card costs
            // (1) more (up to 10): the drawing player's next card from hand carries one persistent one-use surcharge
            // through CostRules.AddNextCardSurcharge (WW_403 Pocket Sand's printed "next card costs (1) more" rule),
            // with pending surcharges on that player capped at 10.
            Add(101928, "TTN_450t3", card =>
            {
                Require(card, "Frost Plague", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.CASTSWHENDRAWN] != 1 || card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "[x]<b>Casts When Drawn</b>\nTake 2 damage.\nYour next card costs\n(1) more <i>(up to 10)</i>.")
                    throw new InvalidOperationException("Unexpected printed token: TTN 101928 Frost Plague");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(FrostPlagueEffect),
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        FrostPlagueEffect(g, c, s, t, stack);
                        new DrawTask(1).Process(g, c, s, t, stack);
                    })
                };
            });

            // [TTN_450e] 霜冷伤寒 (Frost Fever) — dbf 97359: the printed playerbound "Your next card costs (1) more."
            // actor. Like WW_403e Pocket Sand's identical actor, the one-use tax is carried by the shared controller
            // surcharge rule rather than by instantiating this entity; it is registered as the +1 cost enchantment
            // so cards carrying the marker directly still cost (1) more.
            Add(97359, "TTN_450e", card =>
            {
                RequireEnchant(card, "Frost Fever", "Your next card costs (1) more.");
                card.Power = new Power { Enchant = new Enchant(Effects.AddCost(1)) };
            });

            // [TTN_450e2] 霜冷伤寒 (Frost Fever) — dbf 105047: the printed card-layer enchantment "Costs (1) more."
            Add(105047, "TTN_450e2", card =>
            {
                RequireEnchant(card, "Frost Fever", "Costs (1) more.");
                card.Power = new Power { Enchant = new Enchant(Effects.AddCost(1)) };
            });
        }

        // ================================================================ helpers

        // TTN_850 Helya Battlecry: shuffle one of each Plague, then mark the opponent with the unending enchantment.
        // With a doubled Battlecry (Brann) the second resolution shuffles the three Plagues again and credits three more
        // TTN_459 points; the unending flag is only attached once.
        private static void HelaBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var self = s as IPlayable;
            PlagueRules.ShuffleAllThreePlagues(g, c, self);
            PlagueRules.MarkUnending(g, self, c, c.Opponent);
        }

        // TTN_455 Tomb Traitor Battlecry: destroy one random Plague in the opponent's deck; only if one was actually
        // destroyed, deal 3 damage to all enemy minions (not Spell Damage).
        private static void TombTraitor(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!PlagueRules.DestroyRandomPlague(g, c.Opponent)) return;
            new DamageTask(3, EntityType.OP_MINIONS).Process(g, c, s, null, stack);
        }

        private static void BloodPlagueEffect(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new DamageTask(2, EntityType.HERO).Process(g, c, s, t, stack);
            new HealTask(2, EntityType.OP_HERO).Process(g, c, s, t, stack);
        }

        private static void UnholyPlagueEffect(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new DamageTask(2, EntityType.HERO).Process(g, c, s, t, stack);
            new SummonOpTask(PlagueRules.UndeadPeasantId).Process(g, c, s, t, stack);
        }

        private static void FrostPlagueEffect(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new DamageTask(2, EntityType.HERO).Process(g, c, s, t, stack);
            // c is the player who drew/cast the Plague; "Your next card" is that player's next card from hand.
            PlagueRules.AddFrostFever(c);
        }
    }
}
