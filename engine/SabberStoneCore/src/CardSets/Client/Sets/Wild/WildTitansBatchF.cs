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
    /// TITANS (set 1858) sixth collectible batch, disjoint from the fifth batch (WildTitansBatchE): Magnetic cards and
    /// their merge actors (Absorbent Parasite's Beast hosts, Furious Furnace's Cleave, Mecha-Leaper's chained
    /// Deathrattle and X-21 Repairbot's return of attached Mechs), history-driven draw/summon (Sharp-Eyed Seeker,
    /// Ra-den), Discover recipes (Discovery of Magic, Lightning Reflexes, Grace of the Highfather), Tar Slick's global
    /// double damage, Disguised K'thir's recurring in-hand disguise and SP-3Y3-D3R's one-turn Stealth.
    /// Built on existing primitives plus the Magnetic host-race tag 2859 in MagneticTask and a chained
    /// DamageToMinion hook in WildModules. Official 37.2.0.258741 zhCN names: 吸附寄生体 / 愤怒焚炉 / 机甲跳蛙 /
    /// 修理机器人X-21 / 锐目搜寻者 / 莱登 / 魔法新发现 / 焦油飞溅 / 闪电反射 / 伪装的克熙尔 / 众神之父的恩赐 /
    /// SP-3Y3-D3R蛛型机.
    /// </summary>
    internal static class WildTitansBatchF
    {
        internal const int Titans = 1858;

        // Printed tag 2787: dbfId of the official Magnetic merge actor.
        private const GameTag MagneticActorTag = (GameTag)2787;
        // Printed client tag 853 on merge actors: dbfId of the Magnetic minion that merged.
        private const GameTag MagneticSourceTag = (GameTag)853;
        // Printed client tag 2859: extra race the Magnetic minion may attach to (TTN_087: 20 = Beast).
        private const GameTag MagnetizeHostRaceTag = (GameTag)2859;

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

            void RequireEnchant(Card card, string name, CardClass cls, string text)
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != name || card.Class != cls || card.Text != text)
                    throw new InvalidOperationException("Unexpected printed enchantment: " + (card?.Id ?? "<null>")
                        + " got " + card?.Name + "/" + card?.Class + "/" + card?.Type + "/" + card?.Collectible + "/" + card?.Text);
            }

            void Target(Card card, params PlayReq[] reqs) =>
                card.SetPlayRequirements(reqs.ToDictionary(r => r, r => 0));

            // ============================================================ HUNTER

            // [TTN_087] Absorbent Parasite — dbf 97380, 2-mana Hunter Epic 3/1, Magnetic + Rush.
            // Can Magnetize to Mechs and Beasts (printed tag 2859 = 20): MagneticTask reads the host's extra race.
            Add(97380, "TTN_087", card =>
            {
                Require(card, "Absorbent Parasite", CardType.MINION, CardClass.HUNTER, Rarity.EPIC, 2, 3, 1);
                if (card.Modular != true || card[GameTag.MODULAR] != 1 || card[GameTag.RUSH] != 1
                    || card.Text != "<b>Magnetic</b>, <b>Rush</b>\nCan <b>Magnetize</b> to\nMechs and Beasts."
                    || card[MagneticActorTag] != 97381 || card[MagnetizeHostRaceTag] != (int)Race.BEAST
                    || card.Races.Any())
                    throw new InvalidOperationException("Unexpected printed card: TTN_087");
                card.Power = new Power { PowerTask = new MagneticTask() };
            });
            // [TTN_087e] Absorbent Parasite — dbf 97381: official Magnetic merge actor (script stats +3/+1; Rush).
            Add(97381, "TTN_087e", card =>
            {
                RequireEnchant(card, "Absorbent Parasite", CardClass.HUNTER, "<b>Rush</b>");
                if (card[GameTag.MODULAR] != 1 || card[MagneticSourceTag] != 97380)
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_087e");
                card.Power = new Power
                {
                    Enchant = new Enchant(GameTag.RUSH, EffectOperator.SET, 1).WithScriptStats()
                };
            });

            // ============================================================ WARRIOR

            // [TTN_471] Furious Furnace — dbf 97739, 2-mana Warrior Epic 1/3 Mechanical, Magnetic.
            // Also damages minions next to whomever this attacks: the shared CombatRules.Cleave tag (31366) and the
            // official TTN_471e merge actor carry the rule onto a magnetized host.
            Add(97739, "TTN_471", card =>
            {
                Require(card, "Furious Furnace", CardType.MINION, CardClass.WARRIOR, Rarity.EPIC, 2, 1, 3);
                if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                    || card[MagneticActorTag] != 101865 || card[GameTag.DEATHRATTLE] != 0
                    || card.Text != "[x]<b>Magnetic</b>\nAlso damages minions next\nto whomever this attacks.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_471");
                card.Tags[CombatRules.Cleave] = 1;
                card.Power = new Power { PowerTask = new MagneticTask() };
            });
            // [TTN_471e] Furious Furnace — dbf 101865: official Magnetic merge actor (script stats +1/+3; Cleave).
            Add(101865, "TTN_471e", card =>
            {
                RequireEnchant(card, "Furious Furnace", CardClass.WARRIOR,
                    "Also damages minions next to whomever this attacks.");
                if (card[GameTag.MODULAR] != 1 || card[MagneticSourceTag] != 97739)
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_471e");
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(CombatRules.Cleave, EffectOperator.ADD, 1)).WithScriptStats()
                };
            });

            // ============================================================ NEUTRAL

            // [TTN_712] Sharp-Eyed Seeker — dbf 97572, 3-mana Neutral Common 3/3 Beast.
            // Battlecry: If there is a card in your deck that didn't start there, draw it. HistoryFacts records each
            // deck card's starting origin by entity id; generated/shuffled-in cards are not in the starting deck.
            Add(97572, "TTN_712", card =>
            {
                Require(card, "Sharp-Eyed Seeker", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 3, 3);
                if (!card.IsRace(Race.BEAST) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> If there is a card in your deck that didn't start there, draw it.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_712");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(SharpEyedSeeker) };
            });

            // [TTN_741] Disguised K'thir — dbf 98389, 5-mana Neutral Rare 3/3.
            // Each turn this is in your hand, transform into a random card in your opponent's deck. The TURN_START
            // trigger is active in hand; the official TTN_741e "Disguise Shift" held-form actor keeps the recurring
            // transform attached across turns and expires when the card leaves hand.
            Add(98389, "TTN_741", card =>
            {
                Require(card, "Disguised K'thir", CardType.MINION, CardClass.NEUTRAL, Rarity.RARE, 5, 3, 3);
                if (card[GameTag.BATTLECRY] != 0 || card[GameTag.DEATHRATTLE] != 0 || card.Modular
                    || card.Text != "Each turn this is in your hand, transform into a random card in your opponent's deck.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_741");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask(DisguisedKthirShift)
                    }
                };
            });
            // [TTN_741e] Disguise Shift — dbf 104876: held-form actor (defining enchantment 469 -> TTN_741).
            Add(104876, "TTN_741e", card =>
            {
                RequireEnchant(card, "Disguise Shift", CardClass.NEUTRAL,
                    "Transforming into random card from your opponent's deck.");
                if (card[(GameTag)469] != 98389)
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_741e");
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power
                {
                    RetainInHeldForm = true,
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.PLAY,
                        SingleTask = new CustomTask(DisguisedKthirShift)
                    }
                };
            });

            // [TTN_734] Mecha-Leaper — dbf 98182, 3-mana Neutral Epic 2/2 Mechanical, Magnetic.
            // Deathrattle: Give a friendly Mech +2/+2 and this Deathrattle. Standalone, the card's own DeathrattleTask
            // resolves; when magnetized, the official TTN_734e merge actor carries the same Deathrattle onto the host.
            Add(98182, "TTN_734", card =>
            {
                Require(card, "Mecha-Leaper", CardType.MINION, CardClass.NEUTRAL, Rarity.EPIC, 3, 2, 2);
                if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                    || card[MagneticActorTag] != 105049 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "<b>Magnetic</b>\n<b>Deathrattle:</b> Give a\nfriendly Mech +2/+2\nand this <b>Deathrattle</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_734");
                card.Power = new Power
                {
                    PowerTask = new MagneticTask(),
                    DeathrattleTask = new CustomTask(MechaLeaperDeathrattle)
                };
            });
            // [TTN_734e] Mecha-Leaper — dbf 105049: official Magnetic merge actor (script stats +2/+2; Deathrattle).
            Add(105049, "TTN_734e", card =>
            {
                RequireEnchant(card, "Mecha-Leaper", CardClass.NEUTRAL,
                    "Deathrattle: Give a friendly Mech +2/+2 and this Deathrattle.");
                if (card[GameTag.MODULAR] != 1 || card[MagneticSourceTag] != 98182)
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_734e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(0)).WithScriptStats(),
                    DeathrattleTask = new CustomTask(MechaLeaperDeathrattle)
                };
            });
            // [TTN_734e2] Mecha-Leaping — dbf 101993: +2/+2 and "Give a friendly Mech +2/+2 and this Deathrattle."
            // The recursive DeathrattleTask re-applies this same actor to the next random friendly Mech on each death.
            Add(101993, "TTN_734e2", card =>
            {
                RequireEnchant(card, "Mecha-Leaping", CardClass.NEUTRAL,
                    "+2/+2. <b>Deathrattle:</b> Give a friendly Mech +2/+2 and this <b>Deathrattle</b>.");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.AttackHealth_N(2)),
                    DeathrattleTask = new CustomTask(MechaLeaperDeathrattle)
                };
            });

            // ============================================================ PALADIN

            // [TTN_906] X-21 Repairbot — dbf 96910, 1-mana Paladin Rare 1/3 Mechanical.
            // Deathrattle: Return any Mechs Magnetized to this to your hand. Each merge leaves the official actor on
            // the host; its printed tag 853 names the Magnetic minion that merged, so the base Mechs are returned.
            Add(96910, "TTN_906", card =>
            {
                Require(card, "X-21 Repairbot", CardType.MINION, CardClass.PALADIN, Rarity.RARE, 1, 1, 3);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.DEATHRATTLE] != 1 || card.Modular
                    || card[GameTag.MODULAR] != 0 || card.Text != "<b>Deathrattle:</b> Return any Mechs <b>Magnetized</b> to this to your hand.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_906");
                card.Power = new Power { DeathrattleTask = new CustomTask(ReturnMagnetizedMechs) };
            });

            // ============================================================ PRIEST

            // [TTN_481] Ra-den — dbf 98223, 6-mana Priest Legendary 5/5 with Taunt.
            // Deathrattle: Summon each other minion you've played this game that did not start in your deck. The
            // recorded plays carry each card's frozen definition and whether it started in the deck.
            Add(98223, "TTN_481", card =>
            {
                Require(card, "Ra-den", CardType.MINION, CardClass.PRIEST, Rarity.LEGENDARY, 6, 5, 5);
                if (card[GameTag.TAUNT] != 1 || card[GameTag.DEATHRATTLE] != 1 || card.Modular
                    || card.Text != "[x]<b>Taunt</b>. <b>Deathrattle:</b> Summon\neach other minion you've\nplayed this game that did\nnot start in your deck.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_481");
                card.ConsumesHistory = true;
                card.Power = new Power { DeathrattleTask = new CustomTask(RadenDeathrattle) };
            });

            // ============================================================ MAGE

            // [TTN_476] Discovery of Magic — dbf 98111, 1-mana Mage Rare spell.
            // Discover a spell from a spell school you haven't cast this game (from any class). Completed Player /
            // Repeat casts of the controller decide the excluded schools; offers come from every Wild-legal class.
            Add(98111, "TTN_476", card =>
            {
                Require(card, "Discovery of Magic", CardType.SPELL, CardClass.MAGE, Rarity.RARE, 1, 0, 0);
                if (card[GameTag.DISCOVER] != 1 || card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "<b>Discover</b> a spell from a spell school you haven't cast this game <i>(from any class)</i>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_476");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TTN_476/v1",
                        new DiscoverThenContinueTask(DiscoveryOfMagicOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(AddDiscoveredCard))
                };
            });

            // [TTN_745] Grace of the Highfather — dbf 98434, 3-mana Priest Common Holy spell.
            // Restore 8 Health. Discover a card that costs the amount Overhealed. The heal runs as the Discover opens;
            // offers are Wild-legal collectible implemented Priest/Neutral cards whose printed Cost equals the
            // Overheal amount (heal actually restored beyond the target's missing Health, 0..8).
            Add(98434, "TTN_745", card =>
            {
                Require(card, "Grace of the Highfather", CardType.SPELL, CardClass.PRIEST, Rarity.COMMON, 3, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 5 || card[GameTag.DISCOVER] != 1
                    || card.Text != "Restore #8 Health.\n<b>Discover</b> a card that costs the amount <b>Overhealed</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_745");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TTN_745/v1",
                        new DiscoverThenContinueTask(GraceOfTheHighfatherOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(AddDiscoveredCard))
                };
            });

            // ============================================================ ROGUE

            // [TTN_726] Tar Slick — dbf 97736, 1-mana Rogue Epic spell.
            // Minions take double damage this turn. Deal $1 damage. The printed TTN_726e "Oily" actor is attached to
            // the caster for the turn; WildEffectHooks.DamageToMinion doubles every damage event hitting a minion
            // while any Oily actor is live. The 1 damage is spell damage and hits any character.
            Add(97736, "TTN_726", card =>
            {
                Require(card, "Tar Slick", CardType.SPELL, CardClass.ROGUE, Rarity.EPIC, 1, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card.Text != "Minions take double damage this turn.\nDeal $1 damage.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_726");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power { PowerTask = new CustomTask(TarSlick) };
            });
            // [TTN_726e] Oily — dbf 97734: "Minions take double damage until end of turn." Removed at the turn end.
            Add(97734, "TTN_726e", card =>
            {
                RequireEnchant(card, "Oily", CardClass.NEUTRAL, "Minions take double damage until end of turn.");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        RemoveAfterTriggered = true,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [TTN_923] SP-3Y3-D3R — dbf 97318, 3-mana Rogue Common 3/4 Mechanical, Magnetic + Stealth for 1 turn.
            // Printed STEALTH makes it stealthed on entry; the card's own TURN_START trigger clears HasStealth at the
            // controller's next turn (aggregated onto the host when magnetized). TTN_923e grants the host Stealth.
            Add(97318, "TTN_923", card =>
            {
                Require(card, "SP-3Y3-D3R", CardType.MINION, CardClass.ROGUE, Rarity.COMMON, 3, 3, 4);
                if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                    || card[MagneticActorTag] != 98179 || card[GameTag.STEALTH] != 1
                    || card[GameTag.DEATHRATTLE] != 0
                    || card.Text != "<b>Magnetic</b>\n<b>Stealth</b> for 1 turn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_923");
                card.Power = new Power
                {
                    PowerTask = new MagneticTask(),
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask(ExpireOneTurnStealth)
                    }
                };
            });
            // [TTN_923e] SP-3Y3-D3R — dbf 98179: official Magnetic merge actor (script stats +3/+4; Stealth).
            Add(98179, "TTN_923e", card =>
            {
                RequireEnchant(card, "SP-3Y3-D3R", CardClass.ROGUE, "<b>Stealth</b> for 1 turn.");
                if (card[GameTag.MODULAR] != 1 || card[MagneticSourceTag] != 97318)
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_923e");
                card.Power = new Power { Enchant = new Enchant(Effects.StealthEff).WithScriptStats() };
            });

            // ============================================================ SHAMAN

            // [TTN_317] Lightning Reflexes — dbf 96077, 1-mana Shaman Rare Nature spell.
            // Discover a Nature spell. If you play it this turn, Discover another. The official TTN_317e
            // "one-turn" actor rides the discovered card; AFTER_PLAY_CARD on that card opens the second Discover.
            Add(96077, "TTN_317", card =>
            {
                Require(card, "Lightning Reflexes", CardType.SPELL, CardClass.SHAMAN, Rarity.RARE, 1, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.DISCOVER] != 1
                    || card.Text != "[x]<b>Discover</b> a Nature spell.\nIf you play it this turn,\n<b>Discover</b> another.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_317");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TTN_317/v1",
                        new DiscoverThenContinueTask(LightningReflexesOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(AddDiscoveredReflexes))
                };
            });
            // [TTN_317e] Lightning Reflexes — dbf 100100: "If played this turn, Discover a Nature spell."
            // "If you play it this turn" is tracked by the official actor attached to the caster: script data 1 stores
            // the chosen card's entity id, AFTER_PLAY_CARD on a friendly card compares it, and TURN_END expires it.
            Add(100100, "TTN_317e", card =>
            {
                RequireEnchant(card, "Lightning Reflexes", CardClass.SHAMAN,
                    "If played this turn, <b>Discover</b> a Nature spell.");
                if (card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_317e");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_PLAY_CARD)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(SecondLightningReflexes)
                        },
                        new Trigger(TriggerType.TURN_END)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(ExpireLightningReflexes)
                        })
                };
            });
        }

        // ---------------------------------------------------------------- history + helpers

        private static Card[] SampleOffers(Game g, IEnumerable<Card> candidates, int count)
        {
            Card[] distinct = candidates.Where(card => card != null)
                .GroupBy(card => card.Identity).Select(group => group.First())
                .OrderBy(card => card.AssetId).ToArray();
            int take = Math.Min(count, distinct.Length);
            for (int i = 0; i < take; i++)
            {
                int j = i + g.Random.Next(distinct.Length - i);
                (distinct[i], distinct[j]) = (distinct[j], distinct[i]);
            }
            if (distinct.Length > 1) g.OnRandomHappened(true);
            return distinct.Take(take).ToArray();
        }

        private static HashSet<int> CastSpellSchools(Game g, Controller c) => new HashSet<int>(g.HistoryFacts.Query.Casts()
            .Where(f => f.ControllerId == c.Id && f.Outcome == HistoryCastOutcome.Completed
                && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat) && f.SpellSchool != 0)
            .Select(f => f.SpellSchool));

        // ---------------------------------------------------------------- TTN_712 Sharp-Eyed Seeker

        private static void SharpEyedSeeker(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var history = g.HistoryFacts.Query;
            var candidates = c.DeckZone.GetAll()
                .Where(card => !card.ToBeDestroyed
                    && !(history.KnownOrigin(card.Id, c.Id) == true && history.StartedInDeck(card.Id, c.Id)))
                .ToArray();
            if (candidates.Length == 0) return;
            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Generic.Draw(c, pick);
        }

        // ---------------------------------------------------------------- TTN_734 Mecha-Leaper

        // TTN_734 / TTN_734e / TTN_734e2: give one uniformly random other friendly Mech +2/+2 and this Deathrattle
        // (the official TTN_734e2 actor). At deathrattle time the dying minion is no longer an eligible Mech.
        private static void MechaLeaperDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var mechs = c.BoardZone.Interactable
                .Where(m => m.Card.IsRace(Race.MECHANICAL) && !m.IsDead && !m.ToBeDestroyed
                    && !(s is Minion dying && m.Id == dying.Id))
                .OrderBy(m => m.Id).ToArray();
            if (mechs.Length == 0) return;
            var pick = mechs.Length == 1 ? mechs[0] : mechs[g.Random.Next(mechs.Length)];
            if (mechs.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_734e2"), (IPlayable)s, pick);
        }

        // ---------------------------------------------------------------- TTN_906 X-21 Repairbot

        // Every Magnetic merge leaves its official actor in the host's AppliedEnchantments. Printed tag 853 names the
        // Magnetic minion's DBF id; each such minion returns from play to its owner's hand as a fresh base card.
        private static void ReturnMagnetizedMechs(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is IPlayable host) || host.AppliedEnchantments == null) return;
            int[] mergedDbfs = host.AppliedEnchantments
                .Where(e => e.Card != null && e.Card[GameTag.MODULAR] == 1 && e.Card[MagneticSourceTag] > 0)
                .Select(e => e.Card[MagneticSourceTag]).ToArray();
            foreach (int dbf in mergedDbfs)
            {
                if (c.HandZone.IsFull) break;
                Card card = Cards.FromAssetId(dbf);
                if (card == null || card.Type != CardType.MINION || !card.IsRace(Race.MECHANICAL)) continue;
                var returned = Entity.FromCard(c, card, new EntityData
                {
                    [GameTag.DISPLAYED_CREATOR] = s.Id, [GameTag.CREATOR] = s.Id
                });
                Generic.AddHandPhase(c, returned);
            }
        }

        // ---------------------------------------------------------------- TTN_481 Ra-den

        // Summon each minion the controller played this game that did not start in the deck, in play order, excluding
        // Ra-den itself (even when Ra-den was generated rather than drawn from the deck).
        private static void RadenDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var history = g.HistoryFacts.Query;
            var played = history.Plays()
                .Where(f => f.ControllerId == c.Id && f.CardType == CardType.MINION && f.DefinitionKnown
                    && f.OriginKnown && !f.StartedInDeck && f.EntityId != s.Id)
                .ToArray();
            foreach (var play in played)
            {
                if (g.State != State.RUNNING || c.BoardZone.IsFull) break;
                Card card = play.Definition.ReadDefinition();
                if (card == null || card.Type != CardType.MINION) continue;
                var summoned = (Minion)Entity.FromCard(c, card, new EntityData
                {
                    [GameTag.DISPLAYED_CREATOR] = s.Id, [GameTag.CREATOR] = s.Id
                });
                Generic.SummonBlock(g, summoned, -1, s);
            }
        }

        // ---------------------------------------------------------------- TTN_476 Discovery of Magic

        private static Card[] DiscoveryOfMagicOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var cast = CastSpellSchools(g, c);
            var candidates = Cards.All.Where(card => card != null && card.Type == CardType.SPELL
                && card.Collectible && card.Implemented && WildCatalog.IsConstructed(card.Id)
                && card[GameTag.SPELL_SCHOOL] != 0 && !cast.Contains(card[GameTag.SPELL_SCHOOL]));
            return SampleOffers(g, candidates, 3);
        }

        // ---------------------------------------------------------------- TTN_741 Disguised K'thir

        // TURN_START (HAND for the original; PLAY for the retained TTN_741e actor): transform the held card into a
        // random card from the opponent's current deck. The opponent's deck is not modified.
        private static void DisguisedKthirShift(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var recurrence = s as Enchantment;
            var card = (recurrence == null ? s : recurrence.Target) as IPlayable;
            if (card == null || card.Zone != c.HandZone) return;
            if (recurrence == null && card.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_741e") == true) return;
            var deck = c.Opponent.DeckZone.GetAll().Where(p => !p.ToBeDestroyed && p.Card != null).ToArray();
            if (deck.Length == 0) return;
            var pick = deck.Length == 1 ? deck[0] : deck[g.Random.Next(deck.Length)];
            if (deck.Length > 1) g.OnRandomHappened(true);
            var changed = HandProgressRules.TransformHeld(card, pick.Card, recurrence);
            if (changed == null) return;
            if (recurrence == null) HandProgressRules.EnrollHeldForm(changed, "TTN_741e");
        }

        // ---------------------------------------------------------------- TTN_745 Grace of the Highfather

        // Heal the chosen character for 8 (scaled by the shared healing rules), measure the Overheal from the Health
        // actually restored, then open a Discover of class/neutral cards whose printed Cost equals that Overheal.
        private static Card[] GraceOfTheHighfatherOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            int overheal = 0;
            if (s is IPlayable spell && g.IdEntityDic.TryGetValue(spell.CardTarget, out var targetEntity)
                && targetEntity is ICharacter target)
            {
                int amount = HealingRules.Amount(spell, 8, c);
                int missing = Math.Max(0, target.Damage);
                new HealTask(8, EntityType.TARGET).Process(g, c, spell, target, stack ?? new TaskStack());
                int after = Math.Max(0, target.Damage);
                // Converted healing raises Damage (no Overheal); prevented healing leaves Damage unchanged.
                if (after > missing || missing > 0 && after == missing) overheal = 0;
                else overheal = Math.Max(0, amount - (missing - after));
            }
            var candidates = Cards.All.Where(card => card != null && card.Collectible && card.Implemented
                && WildCatalog.IsConstructed(card.Id) && card.Cost == overheal
                && (card.Class == CardClass.PRIEST || card.Class == CardClass.NEUTRAL)
                && card.Type != CardType.HERO && card.Type != CardType.ENCHANTMENT && card.Type != CardType.INVALID);
            return SampleOffers(g, candidates, 3);
        }

        // ---------------------------------------------------------------- TTN_317 Lightning Reflexes

        private static Card[] LightningReflexesOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var candidates = Cards.All.Where(card => card != null && card.Type == CardType.SPELL
                && card.Collectible && card.Implemented && WildCatalog.IsConstructed(card.Id)
                && card[GameTag.SPELL_SCHOOL] == 4
                && (card.Class == CardClass.SHAMAN || card.Class == CardClass.NEUTRAL));
            return SampleOffers(g, candidates, 3);
        }

        // Move the chosen Discover offer from the private offer area into the controller's hand.
        private static IPlayable AddChosenOffer(Game g, Controller c, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return null;
            if (chosen.Zone != c.HandZone)
            {
                if (!Generic.RemoveFromZone(c, chosen)) return null;
                Generic.AddHandPhase(c, chosen);
            }
            return chosen.Zone == c.HandZone ? chosen : null;
        }

        private static void AddDiscoveredCard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
            => AddChosenOffer(g, c, stack);

        private static void AddDiscoveredReflexes(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = AddChosenOffer(g, c, stack);
            if (chosen == null) return;
            // TTN_317e: one-turn caster actor remembering the chosen card; it opens the second Nature-spell Discover
            // after that card is played this turn.
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_317e"), (IPlayable)s, c);
            var actor = c.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "TTN_317e");
            if (actor != null) actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = chosen.Id;
        }

        // TTN_317e: after a friendly card is played, open the second Discover only when it is the stored chosen card.
        private static void SecondLightningReflexes(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment actor) || !(t is IPlayable played)
                || actor[GameTag.TAG_SCRIPT_DATA_NUM_1] != played.Id) return;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
            actor.Remove();
            new DiscoverTask(CardType.SPELL, CardClass.SHAMAN, (GameTag.SPELL_SCHOOL, RelaSign.EQ, 4))
                .Process(g, c, s, t, stack);
        }

        // End-of-turn expiry for an unplayed TTN_317e actor (only at the actor owner's turn end).
        private static void ExpireLightningReflexes(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment actor) || g.CurrentPlayer != actor.Controller) return;
            actor.Remove();
        }

        // ---------------------------------------------------------------- TTN_726 Tar Slick

        private static void TarSlick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // TTN_726e "Oily" first: the spell's own 1 damage already benefits from the doubling on minion targets.
            new AddEnchantmentTask("TTN_726e", EntityType.CONTROLLER).Process(g, c, s, t, stack);
            new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
        }

        // Called from the chained WildEffectHooks.DamageToMinion after WildIslandBatch's Octo-masseuse modifier.
        // While any controller carries a live TTN_726e "Oily" actor, every damage event to a minion is doubled;
        // heroes and non-damage effects are untouched. The actor is removed at its controller's turn end.
        internal static int ModifyDamageToMinion(int damage, Minion target)
        {
            if (damage <= 0 || target == null) return damage;
            Game g = target.Game;
            if (g == null || !(OilyActive(g.Player1) || OilyActive(g.Player2))) return damage;
            return (int)Math.Min(int.MaxValue, (long)damage * 2);
        }

        private static bool OilyActive(Controller controller) =>
            controller?.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_726e") == true;

        // ---------------------------------------------------------------- TTN_923 SP-3Y3-D3R

        // "Stealth for 1 turn": the printed/granted Stealth ends at the start of the controller's next turn even if the
        // minion never attacked (an attack already clears HasStealth in the combat rule). On a merged host the card's
        // TURN_START trigger was aggregated onto the host, so s is the host Minion.
        private static void ExpireOneTurnStealth(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minion = s as Minion ?? (s as Enchantment)?.Target as Minion;
            if (minion == null || minion.Controller != c || minion.Zone != c.BoardZone || minion.IsDead) return;
            minion.HasStealth = false;
        }
    }
}
