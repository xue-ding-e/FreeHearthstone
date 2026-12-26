using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Fractured in Alterac Valley + Onyxia's Lair batch, fourth slice: Frozen Mammoth's freeze-until-Fire state,
    /// Korrak's defensive Honorable Kill deathrattle, Spring the Trap, Reflecto Engineer, Frostbite's next-spell
    /// tax, Wildpaw Gnoll's history-based cost, Revive Pet's dead-Beast Discover, Saidan's stat-gain doubling
    /// (StatGainRules listener), Raid Boss Onyxia's Whelp-gated Immunity, Wings of Hate Rank 1/2/3 upgrades and
    /// Smokescreen's drawn-Deathrattle triggers. Proofs live in AlteracBatchProof.More3.cs.
    /// </summary>
    internal static class WildAlteracBatch4
    {
        private const int Alterac = 1626;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
        }

        private static bool IsOtherClass(Card card) =>
            card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID && card.Class != CardClass.ROGUE;

        // Rank 1 -> Rank 2 at 5 Mana Crystals; Rank 2 -> Rank 3 at 10 Mana Crystals. Absent = final rank.
        private static readonly Dictionary<string, (int Mana, string Next)> RankUpgrades =
            new Dictionary<string, (int Mana, string Next)>(StringComparer.Ordinal)
            {
                { "ONY_016", (5, "ONY_016t") }, { "ONY_016t", (10, "ONY_016t2") },
            };

        /// <summary>WildEffectHooks.HandEntered: a card arrived in its controller's hand (draw, generate, Discover,
        /// bounce, opening hand). Rank cards upgrade immediately when the controller already has 5/10 Mana Crystals.</summary>
        internal static void OnHandEntered(IPlayable playable) => UpgradeRank(playable);

        /// <summary>WildEffectHooks.ManaCrystalsChanged: turn-start growth, ramp or destruction changed the
        /// controller's Mana Crystals. Rank cards already held in hand re-check their threshold; never downgrade.</summary>
        internal static void OnManaCrystalsChanged(Controller controller)
        {
            if (controller?.HandZone == null) return;
            foreach (var card in controller.HandZone.ToArray())
                UpgradeRank(card);
        }

        private static void UpgradeRank(IPlayable card)
        {
            if (card is not Playable playable || playable.Controller == null || playable.Zone != playable.Controller.HandZone)
                return;
            for (int step = 0; step < 2; step++)
            {
                if (!RankUpgrades.TryGetValue(playable.Card.Id, out var upgrade)
                    || playable.Controller.BaseMana < upgrade.Mana) return;
                var next = Cards.FromId(upgrade.Next);
                if (next == null) return;
                Generic.ChangeEntityBlock(playable.Controller, playable, next, false);
                if (!playable.Card.IsSameCardAs(next)) return;
            }
        }

        private static void TriggerDrawnDeathrattle(Game g, IPlayable drawn)
        {
            if (drawn.HasDeathrattle) drawn.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
            if (drawn.AppliedEnchantments == null) return;
            foreach (Enchantment enchantment in drawn.AppliedEnchantments.ToArray())
                if (enchantment.Power?.DeathrattleTask != null)
                    g.TaskQueue.Enqueue(enchantment.Power.DeathrattleTask, enchantment.Target.Controller,
                        enchantment.Target, enchantment, triggerKeyword: (int)GameTag.DEATHRATTLE);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            void TargetMinion(Card card) => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });

            // ============================================================ ALTERAC VALLEY

            // [AV_128] Frozen Mammoth — 4-mana 6/7 Neutral Epic Beast: This is Frozen until you cast a Fire spell.
            // Its own AFTER_SUMMON freezes every copy that enters play; a friendly Fire-school spell (school 2)
            // unfreezes it and retires the cast listener. Other schools leave it Frozen.
            Add(70228, "AV_128", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 6 && card.Health == 7
                    && card.IsRace(Race.BEAST) && (int)card.Set == Alterac, "AV_128", "card data");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_SUMMON)
                        {
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask((g, c, s, t, stack) =>
                            {
                                if (s is Character mammoth) mammoth.IsFrozen = true;
                            })
                        },
                        new Trigger(TriggerType.CAST_SPELL)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            Condition = new SelfCondition(p => p is Spell spell && spell.Card[GameTag.SPELL_SCHOOL] == 2),
                            RemoveAfterTriggered = true,
                            SingleTask = new CustomTask((g, c, s, t, stack) =>
                            {
                                if (s is Character mammoth) mammoth.IsFrozen = false;
                            })
                        })
                };
            });

            // [AV_143] Korrak the Bloodrager — 4-mana 3/5 Neutral Legendary: Deathrattle: If this wasn't Honorably
            // Killed, resummon Korrak. The newest MinionDiedFact gives the killing source's controller and the turn's
            // active player; the doomed minion's Health is 0 only for exact lethal damage (overkill is negative,
            // Destroy/poison deaths keep Health). Exact lethal by the opponent on the opponent's turn therefore
            // suppresses the resummon; every other death resummons a fresh Korrak in the dying slot.
            Add(70258, "AV_143", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 3 && card.Health == 5
                    && (int)card.Set == Alterac, "AV_143", "card data");
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is not Minion korrak) return;
                        var death = g.HistoryFacts.Query.Deaths().LastOrDefault(f => f.EntityId == korrak.Id);
                        bool honorablyKilled = death != null && death.SourceControllerId == c.Opponent.Id
                            && death.ActiveControllerId == c.Opponent.Id && korrak.Health == 0;
                        if (!honorablyKilled)
                            new SummonTask("AV_143", SummonSide.DEATHRATTLE).Process(g, c, s, t, stack);
                    })
                };
            });

            // [AV_224] Spring the Trap — 4-mana Hunter Epic spell: Deal $3 damage to a minion and cast a Secret from
            // your deck. Honorable Kill: Cast 2. Spell-damage aware damage; exact lethal on a minion casts a second
            // Secret from the deck (each random among deck Secrets not already active).
            Add(67241, "AV_224", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.HUNTER && card.Cost == 4
                    && (int)card.Set == Alterac, "AV_224", "card data");
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        bool honorablyKilled = (target.IsDead || target.ToBeDestroyed) && target.Health == 0;
                        int casts = honorablyKilled ? 2 : 1;
                        for (int i = 0; i < casts && !c.SecretZone.IsFull; i++)
                        {
                            var secrets = c.DeckZone.OfType<Spell>()
                                .Where(spell => spell.IsSecret && !c.SecretZone.HasSameCard(spell.Card)).ToArray();
                            if (secrets.Length == 0) break;
                            var secret = secrets.Length == 1 ? secrets[0] : secrets[g.Random.Next(secrets.Length)];
                            if (secrets.Length > 1) g.OnRandomHappened(true);
                            ComplexTask.PlaceSecretFromDeck(secret);
                        }
                    })
                };
            });

            // [AV_256] Reflecto Engineer — 3-mana 2/4 Neutral Common: Battlecry: Swap the Attack and Health of all
            // minions in both players' hands. Spells and minions already on the board are untouched; each hand
            // minion's current Attack and Health trade places.
            Add(79979, "AV_256", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && (int)card.Set == Alterac, "AV_256", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var hand in new[] { c.HandZone, c.Opponent.HandZone })
                            foreach (var entity in hand.ToArray())
                            {
                                if (entity is not Minion handMinion) continue;
                                int attack = handMinion.AttackDamage;
                                int health = handMinion.Health;
                                handMinion.AttackDamage = health;
                                handMinion.BaseHealth = attack;
                            }
                    })
                };
            });

            // [AV_259] Frostbite — 2-mana Shaman Common Frost spell: Deal $3 damage. Honorable Kill: Your opponent's
            // next spell costs (2) more. The tax is the printed AV_259e controller enchantment: its OP_HAND aura adds
            // (2) to the opponent's spells, and the one-shot enemy CAST_SPELL trigger removes the enchantment when
            // the taxed spell is cast (non-spell cards do not consume it).
            Add(67833, "AV_259", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN && card.Cost == 2
                    && card[GameTag.SPELL_SCHOOL] == 3 && (int)card.Set == Alterac, "AV_259", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t == null) return;
                        new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (t is Minion victim && (victim.IsDead || victim.ToBeDestroyed) && victim.Health == 0)
                            new AddEnchantmentTask("AV_259e", EntityType.CONTROLLER).Process(g, c, s, t, stack);
                    })
                };
            });
            Add(81891, "AV_259e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_259e", "enchantment data");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2)) { Condition = SelfCondition.IsSpell },
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is Enchantment e)
                                RemoveEnchantmentTask.Task.Process(g, e.Controller, e, null, new TaskStack());
                        })
                    }
                };
            });

            // [AV_298] Wildpaw Gnoll — 6-mana 3/5 Rogue Rare with Rush (printed): Costs (1) less for each non-Rogue
            // Class card added to your hand this game. HandEnteredFact records every hand entry with its definition;
            // opening-hand entries (Turn 0) are excluded, and cards of another class count regardless of how they
            // arrived (draw, generate, Discover, bounce).
            Add(70395, "AV_298", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.ROGUE && card.Cost == 6
                    && card.ATK == 3 && card.Health == 5 && card[GameTag.RUSH] == 1 && (int)card.Set == Alterac,
                    "AV_298", "card data");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.HandEntries()
                        .Count(f => f.ControllerId == p.Controller.Id && f.Turn >= 1
                            && p.Game.IdEntityDic.TryGetValue(f.EntityId, out var entity) && IsOtherClass(entity.Card)))
                };
            });

            // [AV_333] Revive Pet — 3-mana Hunter Rare Nature spell: Discover a friendly Beast that died this game.
            // Summon it. The Discover offers come from recorded friendly Beast deaths (distinct card identities,
            // up to 3); ChoiceAction.SUMMON puts the chosen Beast directly onto the board. Enemy and non-Beast
            // deaths are excluded.
            Add(70103, "AV_333", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.HUNTER && card.Cost == 3
                    && card[GameTag.SPELL_SCHOOL] == 4 && (int)card.Set == Alterac, "AV_333", "card data");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        var dead = ctx.History.Deaths().Where(f => f.ControllerId == c.Id
                            && (f.Races.Contains(Race.BEAST) || f.Races.Contains(Race.ALL))).ToArray();
                        var beasts = dead.GroupBy(f => CardIdentity.OfDbf(f.DbfId))
                            .Select(group => group.First().Definition.Materialize()).ToArray();
                        if (beasts.Length == 0) return;
                        if (!ctx.Discover(ctx.SampleDistinct(beasts, 3), ChoiceAction.SUMMON)) return;
                        var tail = c.Choice;
                        while (tail.NextChoice != null) tail = tail.NextChoice;
                        foreach (int offer in tail.Choices)
                            g.IdEntityDic[offer][Generic.PrivateDecisionOfferTag] = c.PlayerId;
                    })
                };
            });

            // [AV_345] Saidan the Scarlet — 3-mana 2/2 Paladin Legendary with Rush (printed): Whenever this minion gains
            // Attack or Health, double that amount (wherever this is). StatGainRules listener on Saidan's own gains;
            // it adds the same Attack and Health again as a direct effect. Non-Saidan recipients do not trigger it,
            // and the listener is keyed by card identity so it works in hand, deck and board.
            Add(72810, "AV_345", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.PALADIN && card.Cost == 3
                    && card.ATK == 2 && card.Health == 2 && card[GameTag.RUSH] == 1 && card[GameTag.ELITE] == 1
                    && (int)card.Set == Alterac, "AV_345", "card data");
                card.Power = new Power();
                StatGainRules.DeclareListener(card, (body, gain) =>
                {
                    // The duplicate's own ApplyEffectTask reports EffectId "AV_345"; skip it to terminate the doubling.
                    if (gain.TargetId != body.Id || gain.EffectId == "AV_345"
                        || (gain.Attack <= 0 && gain.Health <= 0)) return;
                    new ApplyEffectTask(EntityType.SOURCE, Effects.Attack_N(gain.Attack), Effects.Health_N(gain.Health))
                        .Process(body.Game, body.Controller, body, null, new TaskStack());
                });
            });

            // ============================================================ ONYXIA'S LAIR

            // [ONY_004] Raid Boss Onyxia — 10-mana 8/8 Neutral Legendary Dragon with Rush (printed):
            // Immune while you control a Whelp. Battlecry: Summon six 2/1 Whelps with Rush (ONY_001t, already
            // registered by Scale of Onyxia). Self-only AdaptiveEffect IMMUNE reads live friendly Whelps.
            Add(71333, "ONY_004", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 10 && card.ATK == 8 && card.Health == 8
                    && card[GameTag.RUSH] == 1 && card.IsRace(Race.DRAGON) && (int)card.Set == Alterac,
                    "ONY_004", "card data");
                card.Power = new Power
                {
                    PowerTask = new SummonTask("ONY_001t", 6),
                    Aura = new AdaptiveEffect(new SelfCondition(p => p.Controller.BoardZone.AnyInteractable(
                        m => m.Card.Id == "ONY_001t" && !m.IsDead)), GameTag.IMMUNE)
                };
            });

            // [ONY_016] Wings of Hate (Rank 1) — 1-mana Demon Hunter Rare spell: Summon two 1/1 Felwings. (Upgrades
            // when you have 5 Mana.) Rank 2 (ONY_016t) summons three; Rank 3 (ONY_016t2) summons four. The upgraded
            // prints share the 1-Cost body; the Rank rule upgrades the hand card at 5/10 Mana Crystals.
            Add(71239, "ONY_016", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER && card.Cost == 1
                    && (int)card.Set == Alterac, "ONY_016", "card data");
                card.Power = new Power { PowerTask = new SummonTask("BT_922t", 2) };
            });
            Add(72808, "ONY_016t", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER && card.Cost == 1
                    && !card.Collectible && (int)card.Set == Alterac, "ONY_016t", "token data");
                card.Power = new Power { PowerTask = new SummonTask("BT_922t", 3) };
            });
            Add(72809, "ONY_016t2", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.DEMONHUNTER && card.Cost == 1
                    && !card.Collectible && (int)card.Set == Alterac, "ONY_016t2", "token data");
                card.Power = new Power { PowerTask = new SummonTask("BT_922t", 4) };
            });

            // [ONY_031] Smokescreen — 8-mana Rogue Rare spell: Draw 5 cards. Trigger any Deathrattles drawn.
            // Five ordinary draws; a drawn card with a printed/instance Deathrattle activates it as a triggered
            // (non-death) Deathrattle, and attached granted Deathrattle tasks are enqueued the same way.
            Add(71293, "ONY_031", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Cost == 8
                    && (int)card.Set == Alterac, "ONY_031", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            var drawn = Generic.Draw(c);
                            if (drawn == null) break;
                            TriggerDrawnDeathrattle(g, drawn);
                        }
                    })
                };
            });
        }
    }
}
