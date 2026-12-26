using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// TITANS (set 1858) third collectible batch: remaining non-Forge Yogg-Saron mini-set cards and the remaining
    /// straightforward TTN cards — Choose One pairs, Earthen/Treant token synergy, resurrect, fatigue, Secrets,
    /// Temporary copies, spell-damage next-spell and Discover/Corpses. Built on existing shared primitives and
    /// registered by <see cref="WildModules"/>; excluded from legacy random pools.
    /// </summary>
    internal static class WildTitansBatchC
    {
        internal const int Titans = 1858;
        internal const int TreantDbf = 99806;       // TTN_950t2 Treant token (registered by WildTitansBatch)
        internal const int TimelessAncientDbf = 97457; // TTN_903t4 Timeless Ancient token (registered by WildTitanBatch)
        internal const int EarthenDbf = 101547;     // TTN_900t Earthen Golem token
        internal const string EarthenId = "TTN_900t";
        private const GameTag EarthenCounter = (GameTag)32450;

        /// <summary>YOG_511 Runes of Darkness shares the any-class weapon pool proven by TTN_714.</summary>
        [OfflinePool("YOG_511", 101012)]
        internal static PoolRequirement[] Pools511() => new[]
        {
            new PoolRequirement("any-class-weapon", WildTitansBatch.AnyClassWeapon, new[] { "DEATHKNIGHT" })
        };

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

            void Target(Card card, params PlayReq[] reqs) =>
                card.SetPlayRequirements(reqs.ToDictionary(r => r, r => 0));

            void Enchantment(int dbf, string name, params IEffect[] effects) => Add(dbf, name, card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans)
                    throw new InvalidOperationException("Unexpected printed enchantment: " + name);
                card.Power = new Power { Enchant = new Enchant(effects) };
            });

            // ============================================================ MAGE

            // [TTN_071] Sif — dbf 96875, 6-mana Mage Legendary 4/6.
            // Spell Damage +1 (Improved by each spell school you've cast this game!).
            // The printed script value is 1; each distinct completed/ongoing friendly spell school adds one. Sif's
            // SPELLPOWER tag is refreshed on entry and after every friendly spell cast.
            Add(96875, "TTN_071", card =>
            {
                Require(card, "Sif", CardType.MINION, CardClass.MAGE, Rarity.LEGENDARY, 6, 4, 6);
                if (card[GameTag.ELITE] != 1 || card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 1
                    || card.Text != "<b>Spell Damage +@</b>\n<i>(Improved by each\nspell school you've cast this game!)</i>")
                    throw new InvalidOperationException("Unexpected printed card: TTN_071");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask(RefreshSif),
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(RefreshSif)
                    }
                };
            });

            // ============================================================ HUNTER

            // [TTN_504] Bait and Switch — dbf 101869, 2-mana Hunter Common Secret spell.
            // Secret: When a friendly minion is attacked, give it +3/+3.
            Add(101869, "TTN_504", card =>
            {
                Require(card, "Bait and Switch", CardType.SPELL, CardClass.HUNTER, Rarity.COMMON, 2, 0, 0);
                if (card[GameTag.SECRET] != 1 || card.Text != "<b>Secret:</b> When a friendly minion is attacked, give it +3/+3.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_504");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion defender
                            && defender.Controller == p.Controller),
                        SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is Minion defender && defender.Controller == c
                                && defender.Zone == c.BoardZone && !defender.IsDead && !defender.ToBeDestroyed)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_504e"), (IPlayable)s, defender);
                        }))
                    }
                };
            });
            Enchantment(101870, "TTN_504e", Effects.AttackHealth_N(3));

            // [YOG_082] Celestial Shot — dbf 97098, 3-mana Hunter Common Arcane spell.
            // Deal $3 damage. Your next spell has Spell Damage +2.
            Add(97098, "YOG_082", card =>
            {
                Require(card, "Celestial Shot", CardType.SPELL, CardClass.HUNTER, Rarity.COMMON, 3, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 1
                    || card.Text != "Deal $3 damage.\nYour next spell has <b>Spell Damage +2</b>.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_082");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, spellDmg: true),
                        new AddEnchantmentTask("YOG_082e", EntityType.CONTROLLER))
                };
            });
            // [YOG_082e] Celestial Embrace — dbf 101868: +2 Spell Damage for the next spell; removed after that spell.
            Add(101868, "YOG_082e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Celestial Embrace"
                    || card.Text != "You have <b>Spell Damage +2</b> for your next spell.")
                    throw new InvalidOperationException("Unexpected printed enchantment: YOG_082e");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)),
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            // Ignore the Celestial Shot that created this actor; consume on the next friendly spell.
                            if (s is Enchantment e && !ReferenceEquals(e.Creator, g.CurrentEventData?.EventSource))
                                RemoveEnchantmentTask.Task.Process(g, c, s, t);
                        })
                    }
                };
            });

            // ============================================================ WARRIOR

            // [TTN_803] Smelt — dbf 97052, 2-mana Warrior Rare Fire spell.
            // Give a random minion in your hand +3/+3. Lose 3 Armor to do it again.
            Add(97052, "TTN_803", card =>
            {
                Require(card, "Smelt", CardType.SPELL, CardClass.WARRIOR, Rarity.RARE, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 2
                    || card.Text != "[x]Give a random minion in\nyour hand +3/+3. Lose\n3 Armor to do it again.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_803");
                card.Power = new Power { PowerTask = new CustomTask(Smelt) };
            });
            Enchantment(97063, "TTN_803e", Effects.AttackHealth_N(3));

            // [YOG_500] General Vezax — dbf 100870, 7-mana Warrior Legendary 7/6 with Rush.
            // Battlecry: Gain 4 Armor. Deathrattle: Lose 4 Armor to resummon this.
            Add(100870, "YOG_500", card =>
            {
                Require(card, "General Vezax", CardType.MINION, CardClass.WARRIOR, Rarity.LEGENDARY, 7, 7, 6);
                if (card[GameTag.RUSH] != 1 || card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Rush</b>\n<b>Battlecry:</b> Gain 4 Armor.\n<b>Deathrattle:</b> Lose 4 Armor\nto resummon this.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_500");
                card.Power = new Power
                {
                    PowerTask = new ArmorTask(4),
                    DeathrattleTask = new CustomTask(VezaxDeathrattle)
                };
            });

            // ============================================================ PALADIN

            // [TTN_857] Tyr — dbf 98059, 6-mana Paladin Legendary 4/5.
            // Battlecry: Resurrect a 2, 3, and 4-Attack minion from your class.
            Add(98059, "TTN_857", card =>
            {
                Require(card, "Tyr", CardType.MINION, CardClass.PALADIN, Rarity.LEGENDARY, 6, 4, 5);
                if (card[GameTag.ELITE] != 1 || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Resurrect a\n2, 3, and 4-Attack minion from your class.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_857");
                card.Power = new Power { PowerTask = new CustomTask(TyrBattlecry) };
            });

            // [TTN_900] Stoneheart King — dbf 95470, 4-mana Paladin Rare 3/2.
            // Deathrattle: Summon an Earthen that gains +2/+2 for each other Earthen you've summoned this game.
            Add(95470, "TTN_900", card =>
            {
                Require(card, "Stoneheart King", CardType.MINION, CardClass.PALADIN, Rarity.RARE, 4, 3, 2);
                if (card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Deathrattle:</b> Summon a 2/2\nEarthen that gains +2/+2 for\neach other Earthen you've\nsummoned this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_900");
                card.Power = new Power { DeathrattleTask = new SummonTask(EarthenId) };
            });
            // [TTN_900t] Earthen Golem — dbf 101547, 2-mana Paladin noncollectible 2/2 token.
            // After this is summoned, gain +2/+2 for each other Earthen you've summoned this game.
            Add(101547, EarthenId, card =>
            {
                Require(card, "Earthen Golem", CardType.MINION, CardClass.PALADIN, Rarity.INVALID, 2, 2, 2, false);
                if (card.Text != "[x]After this is summoned,\ngain +2/+2 for each other\nEarthen you've summoned\nthis game.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_900t");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(EarthenSummoned)
                    }
                };
            });
            Enchantment(101084, "TTN_900e2", Effects.AttackHealth_N(2));

            // [TTN_856] Disciple of Amitus — dbf 98058, 5-mana Paladin Epic 4/5.
            // At the end of your turn, summon a 2/2 Earthen that gains +2/+2 for each other Earthen you've summoned.
            Add(98058, "TTN_856", card =>
            {
                Require(card, "Disciple of Amitus", CardType.MINION, CardClass.PALADIN, Rarity.EPIC, 5, 4, 5);
                if (card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]At the end of your turn, summon\na 2/2 Earthen that gains +2/+2\nfor each other Earthen you've\nsummoned this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_856");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new SummonTask(EarthenId) }
                };
            });

            // ============================================================ DRUID

            // [TTN_927] Conservator Nymph — dbf 98087, 3-mana Druid Rare 3/4.
            // Battlecry: Transform a friendly Treant into a 5/5 Ancient with Taunt.
            Add(98087, "TTN_927", card =>
            {
                Require(card, "Conservator Nymph", CardType.MINION, CardClass.DRUID, Rarity.RARE, 3, 3, 4);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Transform a friendly Treant into a 5/5 Ancient with <b>Taunt</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_927");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion treant && treant.Controller == c && treant.Zone == c.BoardZone
                            && !treant.IsDead && !treant.ToBeDestroyed && IsTreant(treant))
                            new TransformTask(Cards.FromAssetId(TimelessAncientDbf), EntityType.TARGET)
                                .Process(g, c, s, treant, stack);
                    })
                };
            });

            // [TTN_926] Ancient of Growth — dbf 98017, 7-mana Druid Epic 5/5 Choose One.
            ChooseOneOptions.Overrides["TTN_926"] = new[] { "TTN_926a", "TTN_926b" };
            Add(98017, "TTN_926", card =>
            {
                Require(card, "Ancient of Growth", CardType.MINION, CardClass.DRUID, Rarity.EPIC, 7, 5, 5);
                if (card[GameTag.CHOOSE_ONE] != 1
                    || card.Text != "[x]<b>Choose One -</b> Summon\nthree 2/2 Treants; or\n__Transform your Treants into__\n_5/5 Ancients with <b>Taunt</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_926");
                card.Power = new Power();
            });
            // [TTN_926a] Treant Growth — dbf 98360, 7-mana Druid noncollectible Choose One branch spell.
            Add(98360, "TTN_926a", card =>
            {
                Require(card, "Treant Growth", CardType.SPELL, CardClass.DRUID, Rarity.INVALID, 7, 0, 0, false);
                if (card.Text != "Summon three\n2/2 Treants.")
                    throw new InvalidOperationException("Unexpected printed branch: TTN_926a");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                        {
                            var treant = (Minion)Entity.FromCard(c, Cards.FromAssetId(TreantDbf));
                            Generic.SummonBlock(g, treant, c.BoardZone.SlotCount, s);
                        }
                    })
                };
            });
            // [TTN_926b] Ancient Growth — dbf 98362, 7-mana Druid noncollectible Choose One branch spell.
            Add(98362, "TTN_926b", card =>
            {
                Require(card, "Ancient Growth", CardType.SPELL, CardClass.DRUID, Rarity.INVALID, 7, 0, 0, false);
                if (card.Text != "Transform your Treants into 5/5 Ancients\nwith <b>Taunt</b>.")
                    throw new InvalidOperationException("Unexpected printed branch: TTN_926b");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var treant in c.BoardZone.Interactable.Where(IsTreant).ToArray())
                            new TransformTask(Cards.FromAssetId(TimelessAncientDbf), EntityType.TARGET)
                                .Process(g, c, s, treant, stack);
                    })
                };
            });

            // [TTN_940] Freya, Keeper of Nature — dbf 97629, 8-mana Druid Legendary 4/6 Choose One.
            ChooseOneOptions.Overrides["TTN_940"] = new[] { "TTN_940a", "TTN_940b" };
            Add(97629, "TTN_940", card =>
            {
                Require(card, "Freya, Keeper of Nature", CardType.MINION, CardClass.DRUID, Rarity.LEGENDARY, 8, 4, 6);
                if (card[GameTag.ELITE] != 1 || card[GameTag.CHOOSE_ONE] != 1
                    || card.Text != "[x]<b>Choose One -</b> Duplicate your\nhand; or Summon copies of\nall other friendly minions.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_940");
                card.Power = new Power();
            });
            // [TTN_940a] Guardians of Life — dbf 98375, 8-mana Druid noncollectible branch: summon copies of all other
            // friendly minions (Freya herself is excluded).
            Add(98375, "TTN_940a", card =>
            {
                Require(card, "Guardians of Life", CardType.SPELL, CardClass.DRUID, Rarity.INVALID, 8, 0, 0, false);
                if (card.Text != "Summon copies of all other friendly minions.")
                    throw new InvalidOperationException("Unexpected printed branch: TTN_940a");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var others = c.BoardZone.GetAll()
                            .Where(m => m.Card.Id != "TTN_940" && !m.IsDead && !m.ToBeDestroyed).ToArray();
                        foreach (var m in others)
                        {
                            if (c.BoardZone.IsFull) break;
                            if (m.Zone == c.BoardZone) Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true);
                        }
                    })
                };
            });
            // [TTN_940b] Seeds of the Future — dbf 98376, 8-mana Druid noncollectible branch: duplicate your hand.
            Add(98376, "TTN_940b", card =>
            {
                Require(card, "Seeds of the Future", CardType.SPELL, CardClass.DRUID, Rarity.INVALID, 8, 0, 0, false);
                if (card.Text != "Duplicate your hand.")
                    throw new InvalidOperationException("Unexpected printed branch: TTN_940b");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var held in c.HandZone.ToArray())
                        {
                            if (c.HandZone.IsFull) break;
                            if (held.Zone == c.HandZone) Generic.Copy(c, s, held, Zone.HAND);
                        }
                    })
                };
            });

            // ============================================================ NEUTRAL

            // [TTN_718] Starlight Whelp — dbf 97626, 3-mana Neutral Rare 4/3 Dragon.
            // Battlecry: Get a random card from your starting hand.
            Add(97626, "TTN_718", card =>
            {
                Require(card, "Starlight Whelp", CardType.MINION, CardClass.NEUTRAL, Rarity.RARE, 3, 4, 3);
                if (!card.IsRace(Race.DRAGON) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Get a\nrandom card from your starting hand.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_718");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var opening = c.OpeningHand;
                        if (opening == null || opening.Count == 0) return;
                        var chosen = opening.Count == 1 ? opening[0] : opening[g.Random.Next(opening.Count)];
                        if (opening.Count > 1) g.OnRandomHappened(true);
                        Generic.AddHandPhase(c, Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                    })
                };
            });

            // [TTN_742] Celestial Projectionist — dbf 98403, 2-mana Neutral Rare 3/2.
            // Battlecry: Choose a friendly minion. Add a Temporary copy of it to your hand.
            Add(98403, "TTN_742", card =>
            {
                Require(card, "Celestial Projectionist", CardType.MINION, CardClass.NEUTRAL, Rarity.RARE, 2, 3, 2);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Battlecry:</b> Choose a\nfriendly minion. Add a\n<b>Temporary</b> copy of it\nto your hand.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_742");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion target && target.Controller == c && target.Zone == c.BoardZone
                            && !target.IsDead && !target.ToBeDestroyed && !c.HandZone.IsFull)
                            Generic.Copy(c, s, target, Zone.HAND, initialize: copy => TemporaryRules.Make(copy));
                    })
                };
            });

            // ============================================================ YOGG-SARON MINI-SET

            // [YOG_301] Encroaching Insanity — dbf 101513, 3-mana Warlock Rare Shadow spell.
            // Both players take Fatigue damage, twice.
            Add(101513, "YOG_301", card =>
            {
                Require(card, "Encroaching Insanity", CardType.SPELL, CardClass.WARLOCK, Rarity.RARE, 3, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6 || card.Text != "Both players take\nFatigue damage, twice.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_301");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            Generic.ApplyFatigue(c.Hero);
                            Generic.ApplyFatigue(c.Opponent.Hero);
                        }
                    })
                };
            });

            // [YOG_511] Runes of Darkness — dbf 101012, 1-mana Death Knight Common Shadow spell.
            // Discover a weapon. Spend 3 Corpses to give it +1/+1.
            Add(101012, "YOG_511", card =>
            {
                Require(card, "Runes of Darkness", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.COMMON, 1, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6 || card[GameTag.DISCOVER] != 1
                    || card.Text != "<b>Discover</b> a weapon. Spend 3 <b>Corpses</b> to give it +1/+1.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_511");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/YOG_511/v1",
                        new DiscoverThenContinueTask(WildTitansBatch.AnyClassWeapon, recipeDbfId: 101012),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables.SingleOrDefault();
                            if (chosen == null || !Generic.RemoveFromZone(c, chosen)) return;
                            Generic.AddHandPhase(c, chosen);
                            if (chosen.Zone == c.HandZone && CorpseRules.Available(c) >= 3 && CorpseRules.TrySpend(c, 3, s))
                                Generic.AddEnchantmentBlock(g, Cards.FromId("YOG_511e"), (IPlayable)s, chosen);
                        }))
                };
            });
            // [YOG_511e] Dark Design — dbf 101839: +1 Attack and +1 Durability (weapons track durability in DURABILITY).
            Enchantment(101839, "YOG_511e", Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1));
        }

        // ================================================================ helpers

        private static bool IsTreant(Minion m) => m.Card.IsSameCardAs(Cards.FromAssetId(TreantDbf)) || m.Card[(GameTag)2831] != 0;

        // Number of distinct nonzero spell schools this controller has cast this game, counting the spell currently
        // resolving on its AFTER_CAST (outcome Started is accepted; countered casts never count).
        private static int DistinctSpellSchoolsForSif(Controller c) => c.Game.HistoryFacts.Query.Casts()
            .Where(f => f.ControllerId == c.Id && f.Outcome != HistoryCastOutcome.Countered
                && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat) && f.SpellSchool != 0)
            .Select(f => f.SpellSchool).Distinct().Count();

        // TTN_071 Sif: printed base +1 plus one per distinct spell school cast this game.
        private static void RefreshSif(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is Minion sif) sif.SpellPower = 1 + DistinctSpellSchoolsForSif(c);
        }

        // TTN_803 Smelt: buff one random minion in the controller's hand by +3/+3; then, if at least 3 Armor is
        // available, lose 3 Armor and buff one random minion in hand again (one repeat).
        private static void Smelt(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Minion Pick()
            {
                var minions = c.HandZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
                if (minions.Length == 0) return null;
                var pick = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                if (minions.Length > 1) g.OnRandomHappened(true);
                return pick;
            }
            var enchant = Cards.FromId("TTN_803e");
            var first = Pick();
            if (first == null) return;
            Generic.AddEnchantmentBlock(g, enchant, (IPlayable)s, first);
            if (c.Hero.Armor >= 3)
            {
                c.Hero.Armor -= 3;
                var second = Pick();
                if (second != null) Generic.AddEnchantmentBlock(g, enchant, (IPlayable)s, second);
            }
        }

        // YOG_500 General Vezax: with 4+ Armor and board space, lose 4 Armor and resummon a fresh plain copy in the
        // dying minion's board slot (no Battlecry; the fresh copy keeps its own Deathrattle).
        private static void VezaxDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.Hero.Armor < 4 || c.BoardZone.IsFull) return;
            c.Hero.Armor -= 4;
            var copy = (Minion)Entity.FromCard(c, Cards.FromAssetId(100870), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.SummonBlock(g, copy, EffectContext.DeathrattlePosition(c, s), s);
        }

        // TTN_857 Tyr: resurrect one 2-, one 3-, and one 4-Attack Paladin minion from the controller's graveyard.
        // Each Attack tier picks uniformly at random among its dead class minions; missing tiers are skipped.
        private static void TyrBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (int attack in new[] { 2, 3, 4 })
            {
                if (c.BoardZone.IsFull) break;
                var candidates = c.GraveyardZone.OfType<Minion>()
                    .Where(m => m.Card.Class == CardClass.PALADIN && m.Card.ATK == attack).ToArray();
                if (candidates.Length == 0) continue;
                var chosen = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                if (candidates.Length > 1) g.OnRandomHappened(true);
                var copy = (Minion)Entity.FromCard(c, chosen.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.SummonBlock(g, copy, c.BoardZone.SlotCount, s);
            }
        }

        // TTN_900t Earthen Golem: after it is summoned, gain +2/+2 (TTN_900e2) once for each other Earthen the
        // controller summoned earlier this game, then count this one. The count is a clone-safe controller tag.
        private static void EarthenSummoned(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion self) || !self.Card.IsSameCardAs(Cards.FromAssetId(EarthenDbf))) return;
            int others = c[EarthenCounter];
            for (int i = 0; i < others; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_900e2"), (IPlayable)s, self);
            c[EarthenCounter] = others + 1;
        }
    }
}
