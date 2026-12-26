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
    /// THE_GREAT_DARK_BEYOND / Heroes of StarCraft (set 1935, SPACE): the shared Starship mechanic's Paladin cards,
    /// the class Starship tokens and the Starship Piece assembly scripts for the pieces registered in this branch.
    ///
    /// Cards:
    ///  - SC_405 超级电容器 / Ultra-Capacitor (2-mana 1/1 Paladin Mech, Rare, Starship Piece): Battlecry: Gain +1/+1
    ///    for each other friendly minion. Also triggers on launch. The Battlecry counts real friendly minions only
    ///    (BoardZone.CountInteractable excludes the waiting Starship Permanent: per-minion scalers do not count
    ///    permanents, wiki "Permanent"); the same script runs once for every copy of SC_405 in the launched Starship.
    ///  - SC_412 恶火 / Hellion (4-mana 4/4 Paladin Mech, Rare, AURA): Your other minions have +1 Attack.
    ///    (Transforms if you launched a Starship this game.) Transform in hand (wiki category "Transform in hand"):
    ///    once the controller has launched a Starship this game, SC_412 in hand becomes SC_412t during the hand-state
    ///    refresh that follows every action (same hook as GennCursedKing). On-board Hellion keeps its printed form.
    ///  - SC_412t 恶蝠 / Hellbat (4-mana 4/4 uncollectible upgraded form): Your other minions have +2 Attack and Rush.
    ///    Its own body does NOT have Rush; the aura grants it to the other friendly minions through SC_412e2.
    ///  - SC_999t 战列巡洋舰 / Battlecruiser: the Paladin/Shaman/Warrior Starship token (Permanent while waiting,
    ///    launched minion afterwards). The other classes' cosmetic variants (GDB_100t4..t9, neutral GDB_100t2) are
    ///    registered with the same token Power so that Starship building works for every class that can play a
    ///    registered Starship Piece.
    ///  - SC_405e / SC_412e1 / SC_412e2: the printed enchantments (+1/+1; +1 Attack; +2 Attack and Rush).
    ///
    /// Piece assembly: StarshipRules reads original printed stats and printed keywords (Taunt, Divine Shield, Rush,
    /// Windfury, Lifesteal, ...) directly from each dead piece's card. The scripted contributions registered below
    /// cover SC_405 and every Starship Piece already admitted by WildSpaceBatch (GDB_100, GDB_101, GDB_104, GDB_105,
    /// GDB_109, GDB_110, GDB_111, GDB_112). A Starship Piece with no registered script still contributes its original
    /// printed stats and printed keywords; its non-keyword text is not invented.
    /// Runtime proofs: tests/engine-proof/StarshipBatchProof.cs.
    /// </summary>
    internal static class WildStarshipPaladin
    {
        private const int Space = 1935;
        private const string StarshipTokenText =
            "<b>Starship</b>\n<i>(Costs (5) Mana to launch.)</i>@<b>Starship</b>\n<i>(Made of {0} |4(piece, pieces).)</i>";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Ready(Card card)
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            }
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card => { Ready(card); configure?.Invoke(card); });
            }

            // ================================================================ Ultra-Capacitor (SC_405)

            Add(112866, "SC_405", card =>
            {
                RequireBody(card, "SC_405", 2, 1, 1, CardClass.PALADIN, Rarity.RARE, collectible: true);
                Require(card.IsRace(Race.MECHANICAL), "SC_405", "Mech race");
                Require(StarshipRules.IsStarshipPiece(card), "SC_405", "Starship Piece tag");
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.DEATHRATTLE] == 0,
                    "SC_405", "Battlecry/trigger visual only");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => UltraCapacitor(g, c, s as Minion, stack)) };
            });
            // [SC_405e] Self Replicating: +1/+1.
            Add(113854, "SC_405e", card =>
            {
                RequireEnchant(card, "SC_405e", CardClass.PALADIN, "Self Replicating", "+1/+1.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // ================================================================ Hellion (SC_412) / Hellbat (SC_412t)

            Add(113855, "SC_412", card =>
            {
                RequireBody(card, "SC_412", 4, 4, 4, CardClass.PALADIN, Rarity.RARE, collectible: true);
                Require(card.IsRace(Race.MECHANICAL), "SC_412", "Mech race");
                Require(card[GameTag.AURA] == 1 && card[GameTag.BATTLECRY] == 0 && card[GameTag.DEATHRATTLE] == 0 &&
                    card[GameTag.TRIGGER_VISUAL] == 0, "SC_412", "Aura body without battlecry/deathrattle/trigger");
                // "Your other minions have +1 Attack." Official enchantment: SC_412e1. Restless: the friendly board is
                // re-evaluated every aura update, so a waiting Permanent that launches under this aura starts receiving
                // it the moment it becomes a real minion (and a minion that turns Untouchable stops receiving it).
                card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "SC_412e1") { Restless = true, Condition = new SelfCondition(_ => true) } };
            });
            // [SC_412e1] Smart Servos: +1 Attack.
            Add(113856, "SC_412e1", card =>
            {
                RequireEnchant(card, "SC_412e1", CardClass.PALADIN, "Smart Servos", "+1 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });
            // [SC_412e2] Smarter Servos: +2 Attack and Rush.
            Add(113857, "SC_412e2", card =>
            {
                RequireEnchant(card, "SC_412e2", CardClass.PALADIN, "Smarter Servos", "+2 Attack and <b>Rush</b>.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Rush) };
            });
            Add(113858, "SC_412t", card =>
            {
                RequireBody(card, "SC_412t", 4, 4, 4, CardClass.PALADIN, Rarity.RARE, collectible: false);
                Require(card.Name == "Hellbat" && card.IsRace(Race.MECHANICAL), "SC_412t", "Hellbat Mech token");
                Require(card[GameTag.AURA] == 1 && card[GameTag.RUSH] == 0 && card[GameTag.BATTLECRY] == 0 &&
                    card[GameTag.DEATHRATTLE] == 0, "SC_412t", "Aura body that grants Rush to other minions (not itself)");
                // "Your other minions have +2 Attack and Rush." Official enchantment: SC_412e2. Restless for the same
                // reason as Hellion: a Starship launching into the +2 Attack/Rush aura must receive it immediately.
                card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "SC_412e2") { Restless = true, Condition = new SelfCondition(_ => true) } };
            });

            // ================================================================ Starship tokens

            // [SC_999t] Battlecruiser: Paladin / Shaman / Warrior multi-class Starship token (the Mech Starship).
            AddStarshipToken(Add, 114363, "SC_999t", "Battlecruiser", CardClass.INVALID, multiClass: true);
            // Neutral Starship (The Exile's Hope) used by Mage and Priest.
            AddStarshipToken(Add, 110094, "GDB_100t2", "The Exile's Hope", CardClass.NEUTRAL);
            // Cosmetic class variants of the Starship.
            AddStarshipToken(Add, 113706, "GDB_100t4", "The Spirits' Passage", CardClass.DEATHKNIGHT);
            AddStarshipToken(Add, 113707, "GDB_100t5", "The Legion's Bane", CardClass.DEMONHUNTER);
            AddStarshipToken(Add, 113708, "GDB_100t6", "The Celestial Archive", CardClass.DRUID);
            AddStarshipToken(Add, 113709, "GDB_100t7", "The Astral Compass", CardClass.HUNTER);
            AddStarshipToken(Add, 113710, "GDB_100t8", "The Scavenger's Will", CardClass.ROGUE);
            AddStarshipToken(Add, 113711, "GDB_100t9", "The Nether's Eye", CardClass.WARLOCK);

            RegisterPieceEffects();
        }

        private static void AddStarshipToken(Action<int, string, Action<Card>> add, int dbf, string id, string name,
            CardClass cardClass, bool multiClass = false)
        {
            add(dbf, id, card =>
            {
                Require(card.Id == id && card.Type == CardType.MINION && card.Name == name && card.Text == StarshipTokenText,
                    id, "official Starship token row");
                Require(!card.Collectible && (int)card.Set == Space && card.Rarity == Rarity.INVALID &&
                    card.Cost == 0 && card.ATK == 0 && card.Health == 0, id, "uncollectible 0/0 Starship token");
                Require(!StarshipRules.IsStarshipPiece(card), id, "Starship token is not itself a Starship Piece");
                Require(multiClass ? card.Class == CardClass.INVALID && card[(GameTag)476] == 656 : card.Class == cardClass,
                    id, "Starship class identity");
                card.Power = StarshipTokenPower();
            });
        }

        /// <summary>
        /// Token Power shared by every class Starship. The Permanent Starship also carries it, so its ActivatedTrigger is
        /// already installed when the same entity launches:
        ///  - AFTER_ATTACK (self): StarshipRules.AfterAttack replays the "After this attacks" scripts in the ledger.
        ///  - Spellburst: the shared SpellburstRules.AfterSpell trigger is live only while the launched minion still has
        ///    the SPELLBURST tag and is not Untouchable; StarshipRules.AfterSpell replays the ledger's Spellburst scripts.
        /// Because these triggers are part of the card definition, their delegates are registered in
        /// ContinuationRegistry and survive CloneExact / SaveSnapshot; no runtime trigger is built at launch.
        /// </summary>
        internal static Power StarshipTokenPower()
        {
            var triggers = new List<Trigger>
            {
                new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask(StarshipRules.AfterAttack)
                },
                SpellburstRules.AfterSpell(new CustomTask(StarshipRules.AfterSpell))
            };
            return new Power { Trigger = new MultiTrigger(triggers.ToArray()) };
        }

        // ---------------------------------------------------------------- Starship assembly recipes

        /// <summary>
        /// Scripted contributions for the Starship Pieces this branch can play. Printed stats and printed keywords need
        /// no entry here; only non-keyword text is registered. Keep this list in sync with the Starship Pieces whose
        /// cards are marked Implemented by WildSpaceBatch.
        /// </summary>
        private static void RegisterPieceEffects()
        {
            // SC_405 Ultra-Capacitor: Battlecry also triggers on launch (once per copy in the launched Starship).
            StarshipRules.RegisterPiece("SC_405", new StarshipPieceEffect { OnLaunch = UltraCapacitor });

            // GDB_100 Arkonite Defense Crystal: Taunt (printed) + Deathrattle: Gain 4 Armor.
            StarshipRules.RegisterPiece("GDB_100", new StarshipPieceEffect
            {
                OnDeathrattle = (g, c, starship, stack) => new ArmorTask(4).Process(g, c, starship, null, new TaskStack())
            });
            // GDB_101 Dimensional Core: Divine Shield only (printed keyword).
            StarshipRules.RegisterPiece("GDB_101", new StarshipPieceEffect());
            // GDB_104 Felfire Thrusters: Spellburst: Deal this minion's Attack damage to 2 random enemy minions.
            StarshipRules.RegisterPiece("GDB_104", new StarshipPieceEffect { OnSpellburst = FelfireThrusters });
            // GDB_105 Shattershard Turret: Rush, Windfury only (printed keywords).
            StarshipRules.RegisterPiece("GDB_105", new StarshipPieceEffect());
            // GDB_109 Heart of the Legion: Lifesteal only (printed keyword).
            StarshipRules.RegisterPiece("GDB_109", new StarshipPieceEffect());
            // GDB_110 Felfused Battery: After this attacks, give your other minions +1 Attack.
            StarshipRules.RegisterPiece("GDB_110", new StarshipPieceEffect
            {
                OnAfterAttack = (g, c, starship, stack) =>
                    new AddEnchantmentTask("GDB_110e2", EntityType.MINIONS_NOSOURCE).Process(g, c, starship, starship, new TaskStack())
            });
            // GDB_111 Biopod: Deathrattle: Deal damage equal to this minion's Attack to a random enemy.
            StarshipRules.RegisterPiece("GDB_111", new StarshipPieceEffect { OnDeathrattle = Biopod });
            // GDB_112 Soulbound Spire: Deathrattle: Summon a minion with Cost equal to this minion's Attack (up to 10).
            StarshipRules.RegisterPiece("GDB_112", new StarshipPieceEffect { OnDeathrattle = SoulboundSpire });
        }

        // ---------------------------------------------------------------- Starship Piece scripts

        /// <summary>
        /// SC_405 Ultra-Capacitor: "Battlecry: Gain +1/+1 for each other friendly minion. Also triggers on launch."
        /// "Each other friendly minion" is counted through BoardZone.CountInteractable, so the waiting Starship
        /// Permanent (Untouchable, not a minion for per-minion scalers) never counts; the source itself is excluded.
        /// Each counted minion applies the official SC_405e +1/+1 enchantment to the source (or launched Starship).
        /// </summary>
        private static void UltraCapacitor(Game game, Controller controller, Minion source, TaskStack stack)
        {
            if (source == null || source.Controller != controller) return;
            int others = controller.BoardZone.CountInteractable(m => m.Id != source.Id);
            if (others <= 0) return;
            Card enchantment = Cards.FromId("SC_405e");
            for (int i = 0; i < others; i++)
                Generic.AddEnchantmentBlock(game, enchantment, source, source);
        }

        // GDB_104 Felfire Thrusters on the launched Starship: Spellburst deals the Starship's current Attack to two
        // random enemy minions. Same shape as the standalone WildSpaceBatch script; no minions or no Attack does nothing.
        private static void FelfireThrusters(Game game, Controller controller, Minion starship, TaskStack stack)
        {
            int damage = Math.Max(0, starship.AttackDamage);
            if (damage <= 0) return;
            ComplexTask.DamageRandomTargets(2, EntityType.OP_MINIONS, damage)
                .Process(game, controller, starship, starship, new TaskStack());
        }

        // GDB_111 Biopod on the launched Starship: one random enemy character (hero or minion) takes damage equal to the
        // dying Starship's Attack. ENEMIES is the shared enemy-character selector; dead picks are filtered before the draw.
        private static void Biopod(Game game, Controller controller, Minion starship, TaskStack stack)
        {
            int damage = Math.Max(0, starship.AttackDamage);
            if (damage <= 0) return;
            var picks = new TaskStack();
            new IncludeTask(EntityType.ENEMIES).Process(game, controller, starship, starship, picks);
            new FilterStackTask(SelfCondition.IsNotDead).Process(game, controller, starship, starship, picks);
            new RandomTask(1, EntityType.STACK).Process(game, controller, starship, starship, picks);
            if (picks.Playables == null || picks.Playables.Count == 0) return;
            new DamageTask(damage, EntityType.STACK).Process(game, controller, starship, starship, picks);
        }

        // GDB_112 Soulbound Spire on the launched Starship: summon a random minion with Cost equal to the Starship's
        // Attack, clamped to 0..10. RandomMinionTask picks from the match summon pool; SummonTask puts it on the board.
        private static void SoulboundSpire(Game game, Controller controller, Minion starship, TaskStack stack)
        {
            int cost = Math.Max(0, Math.Min(10, starship.AttackDamage));
            var pick = new TaskStack();
            new RandomMinionTask(GameTag.COST, cost).Process(game, controller, starship, starship, pick);
            if (pick.Playables == null || pick.Playables.Count == 0) return;
            new SummonTask().Process(game, controller, starship, starship, pick);
        }

        // ---------------------------------------------------------------- transform in hand

        /// <summary>
        /// "Transforms if you launched a Starship this game." hand refresh, once the controller has launched a Starship
        /// this game: Hellion -> Hellbat (SC_412 -> SC_412t), Siege Tank -> Siege Tank, Deployed (SC_413 -> SC_413t) and
        /// Thor -> Thor, Explosive Payload (SC_414 -> SC_414t). Hooked from Game.RefreshHistoryDisplays
        /// (WildEffectHooks.StarshipHandRefresh) after every action and aura update, so it also covers a card
        /// drawn/generated/copied into hand after the launch. Every transformed card keeps cost/stat enchantments
        /// (removeEnchantments: false, the GennCursedKing.Refresh precedent). Cards still in deck or already on the board
        /// are not touched: the official mechanic is "Transform in hand" (wiki mechanic tag "Transform in hand").
        /// </summary>
        internal static void RefreshHand(Controller controller)
        {
            if (controller == null || !StarshipRules.LaunchedThisGame(controller)) return;
            for (int i = 0; i < controller.HandZone.Count; i++)
            {
                IPlayable card = controller.HandZone[i];
                string upgraded = card.Card.Id switch
                {
                    "SC_412" => "SC_412t",
                    "SC_413" => "SC_413t",
                    "SC_414" => "SC_414t",
                    _ => null,
                };
                if (upgraded == null) continue;
                Card replacement = Cards.FromId(upgraded);
                if (replacement == null) continue;
                Generic.ChangeEntityBlock(controller, card, replacement, false);
            }
        }

        // ---------------------------------------------------------------- data assertions

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireBody(Card card, string id, int cost, int atk, int health, CardClass cardClass, Rarity rarity,
            bool collectible)
        {
            if (card.Id != id || card.Type != CardType.MINION || card.Cost != cost || card.ATK != atk || card.Health != health ||
                card.Class != cardClass || card.Rarity != rarity || (int)card.Set != Space || card.Collectible != collectible)
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name, string text)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != Space || card.Collectible || card.Text != text)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
