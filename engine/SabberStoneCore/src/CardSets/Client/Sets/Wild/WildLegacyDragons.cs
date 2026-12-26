using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Iconic LEGACY / CORE_HIDDEN dragons and their Dream support:
    ///   CS3_031 Alexstrasza the Life-Binder, CS3_032 Onyxia the Broodmother, CS3_033 Ysera the Dreamer,
    ///   CS3_034 Malygos the Spellweaver, CS3_036 Deathwing the Destroyer (each also printed as LEG_CS3_*),
    ///   CS3_001 Aegwynn, the Guardian (also LEG_CS3_001) and CORE_VAN_EX1_572 Ysera.
    /// The five Dream cards (DREAM_01..05) already have executable scripts in the EMERALD_DREAM module;
    /// the Whelp token EX1_116t is the classic 1/1 Whelp.
    /// </summary>
    internal static class WildLegacyDragons
    {
        private static readonly string[] DreamCards = { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" };

        // The live 37.0/37.2 Dream tokens are the pinned overlay snapshots, not the frozen legacy XML rows: DREAM_01
        // 欢笑的姐妹 is the cost-2 3/5 Elusive Laughing Sister (Elusive tag 1211), while the base legacy row still
        // carries the historical 3-Cost targeting text. Same DREAM_* identity and DBF; Shaladrassil and HopefulDryad
        // already generate from these snapshots. The snapshot's behaviour is bound from the registered base card at
        // resolution time, after every card module (including StandardCardAttribute's DREAM_* scripts) has been applied.
        private static Card LiveDream(string id)
        {
            Card dream = ClientOverlay.Snapshot(id);
            dream.UseBehaviourFrom(Cards.FromId(id));
            return dream;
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

            void Twin(int dbf, string id, int twinDbf, string twinId, Action<Card> configure = null)
            {
                Add(dbf, id, configure);
                Add(twinDbf, twinId, configure);
            }

            // CS3_031 Alexstrasza the Life-Binder — 9-mana 8/8 Dragon Legendary: Battlecry: Choose a character.
            // If it's friendly, restore #8 Health. If it's an enemy, deal 8 damage.
            Twin(66864, "CS3_031", 113183, "LEG_CS3_031", ConfigureAlexstrasza);

            // CS3_032 Onyxia the Broodmother — 9-mana 8/8 Dragon Legendary:
            // At the end of each turn, fill your board with 1/1 Whelps.
            Twin(66866, "CS3_032", 120581, "LEG_CS3_032", ConfigureOnyxia);

            // CS3_033 Ysera the Dreamer — 9-mana 4/12 Dragon Legendary:
            // Battlecry: Add one of each Dream card to your hand.
            Twin(66868, "CS3_033", 113184, "LEG_CS3_033", ConfigureYseraTheDreamer);

            // CS3_034 Malygos the Spellweaver — 9-mana 4/12 Dragon Legendary:
            // Battlecry: Draw spells until your hand is full.
            Twin(66869, "CS3_034", 120580, "LEG_CS3_034", ConfigureMalygos);

            // CS3_036 Deathwing the Destroyer — 10-mana 12/12 Dragon Legendary:
            // Battlecry: Destroy all other minions. Discard a card for each destroyed.
            Twin(66872, "CS3_036", 120579, "LEG_CS3_036", ConfigureDeathwing);

            // CS3_001 Aegwynn, the Guardian — 5-mana 5/5 Mage Legendary:
            // Spell Damage +2. Deathrattle: The next minion you draw inherits these powers.
            Twin(62347, "CS3_001", 113180, "LEG_CS3_001", ConfigureAegwynn);
            // Guardian's Legacy (minion enchant): Spell Damage +2 and the passing Deathrattle.
            Add(62849, "CS3_001e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)),
                DeathrattleTask = new CustomTask(PassGuardianLegacy)
            });
            // Guardian's Legacy (player enchant): waits for the next minion drawn by its controller.
            Add(62861, "CS3_001e2", card => card.Power = new Power());

            // CORE_VAN_EX1_572 Ysera — 9-mana 4/12 Dragon Legendary: At the end of your turn, get two random Dream cards.
            Add(111465, "CORE_VAN_EX1_572", ConfigureYsera);
        }

        // ---------------------------------------------------------------- CS3_031 Alexstrasza the Life-Binder

        private static void ConfigureAlexstrasza(Card card)
        {
            // "Choose a character": any hero or minion, friendly or enemy. The arrow text is
            // "Restore #8 Health or deal 8 damage."
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (t == null) return;
                if (t.Controller == c)
                    // Restore goes through HealingRules: healing bonuses, prevents-healing locks, Auchenai conversions
                    // and Overheal all apply, and a friendly target at full Health is simply not overhealed here.
                    new HealTask(8, EntityType.TARGET).Process(g, c, s, t, stack);
                else
                    // Plain "8 damage" (not "$8"): no Spell Damage bonus is added to a Battlecry.
                    new DamageTask(8, EntityType.TARGET).Process(g, c, s, t, stack);
            }) };
        }

        // ---------------------------------------------------------------- CS3_032 Onyxia the Broodmother

        private static void ConfigureOnyxia(Card card)
        {
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask(FillBoardWithWhelps)
                }
            };
        }

        private static void FillBoardWithWhelps(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            for (int i = 0; i < 7 && !c.BoardZone.IsFull; i++)
                ctx.Summon("EX1_116t");
        }

        // ---------------------------------------------------------------- CS3_033 Ysera the Dreamer

        private static void ConfigureYseraTheDreamer(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (string id in DreamCards)
                {
                    var dream = Entity.FromCard(c, LiveDream(id), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Generic.AddHandPhase(c, dream);
                }
            }) };
        }

        // ---------------------------------------------------------------- CS3_034 Malygos the Spellweaver

        private static void ConfigureMalygos(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                // Tutor spells one by one while the hand has room; no spell left in the deck simply ends the draw.
                for (int i = 0; i < 20 && g.State == State.RUNNING && c.HandZone.Count < 10; i++)
                {
                    var spells = c.DeckZone.OfType<Spell>().ToArray();
                    if (spells.Length == 0) break;
                    var chosen = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                    if (spells.Length > 1) g.OnRandomHappened(true);
                    Generic.Draw(c, chosen);
                }
            }) };
        }

        // ---------------------------------------------------------------- CS3_036 Deathwing the Destroyer

        private static void ConfigureDeathwing(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => m.Id != s.Id && !m.IsDead && !m.Untouchable).ToArray();
                if (victims.Length == 0) return;
                var destroy = new DestroyTask(EntityType.TARGET);
                foreach (var victim in victims)
                    destroy.Process(g, c, s, victim, stack);
                g.DeathProcessingAndAuraUpdate();
                // One random card is discarded for every other minion destroyed, up to the cards actually in hand.
                for (int i = 0; i < victims.Length && c.HandZone.Count > 0 && g.State == State.RUNNING; i++)
                {
                    int index = c.HandZone.Count == 1 ? 0 : g.Random.Next(c.HandZone.Count);
                    if (c.HandZone.Count > 1) g.OnRandomHappened(true);
                    Generic.DiscardBlock(c, c.HandZone[index]);
                }
            }) };
        }

        // ---------------------------------------------------------------- CS3_001 Aegwynn, the Guardian

        private static void ConfigureAegwynn(Card card)
        {
            // The client prints SPELLPOWER as a presence flag (1); the card text "+2" supplies the second point,
            // exactly like AlgetharInstructor (TIME_856). The controller aura disappears with Aegwynn.
            card.Power = new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    Generic.AddEnchantmentBlock(g, Cards.FromId("CS3_001e2"), (IPlayable)s, c))
            };
        }

        private static void PassGuardianLegacy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // Enchantment-granted Deathrattles run with the dead minion as source and the enchantment as target.
            if (s is not IPlayable dead) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("CS3_001e2"), dead, c);
        }

        /// <summary>
        /// Hooked from Generic.CompleteDraw (only for a draw that entered the controller's hand after the opening).
        /// Every pending "Guardian's Legacy (player)" enchantment is consumed by the next minion drawn: that minion
        /// receives one Guardian's Legacy enchant (+2 Spell Damage and the passing Deathrattle) per pending legacy.
        /// Drawing a spell, weapon or location leaves the legacy waiting for the next minion.
        /// </summary>
        internal static void OnCardDrawn(Controller controller)
        {
            if (controller?.Game == null) return;
            var legacies = controller.AppliedEnchantments?.Where(e => e.Card.Id == "CS3_001e2").ToArray();
            if (legacies == null || legacies.Length == 0) return;
            Game game = controller.Game;
            if (!game.IdEntityDic.TryGetValue(controller.LastCardDrawn, out var entity) || entity is not Minion drawn
                || drawn.Controller != controller || drawn.Zone != controller.HandZone) return;
            var legacyCard = Cards.FromId("CS3_001e");
            foreach (var legacy in legacies)
            {
                Generic.AddEnchantmentBlock(game, legacyCard, legacy, drawn);
                legacy.Remove();
            }
        }

        // ---------------------------------------------------------------- CORE_VAN_EX1_572 Ysera

        internal static void AddRandomDream(Game g, Controller c, IEntity s)
        {
            g.OnRandomHappened(DreamCards.Length > 1);
            // Random Dream cards are the same live 37.2 tokens (e.g. the cost-2 Elusive Laughing Sister).
            var dream = Entity.FromCard(c, LiveDream(DreamCards[g.Random.Next(DreamCards.Length)]),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.AddHandPhase(c, dream);
        }

        private static void ConfigureYsera(Card card)
        {
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    // Two independent random Dream cards; duplicates are possible, as with any two random draws.
                    for (int i = 0; i < 2; i++)
                        AddRandomDream(g, c, s);
                }) }
            };
        }
    }
}
