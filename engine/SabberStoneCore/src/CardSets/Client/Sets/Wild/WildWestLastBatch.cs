using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// SHOWDOWN IN THE BADLANDS (WILD_WEST, set 1892) final batch: the last two collectibles in the 37.2 catalog.
    /// <list type="bullet">
    /// <item>误炸 (WW_348, Misfire) — 2-mana Warrior Epic spell, Quickdraw:
    /// "Deal $3, $2, and $1 damage to random minions. Quickdraw: Choose the targets."
    /// The three damage instances are separate spell-damage-scaled hits. Without the Quickdraw bonus the spell is
    /// untargeted and each hit picks its own random (surviving) minion on either board; choosing a target is the
    /// Quickdraw bonus. With Quickdraw active the play target is the 3-damage target and the 2- and 1-damage targets
    /// are chosen through the shared TARGET-choice recipe (the same SelectEntityThenContinueTask pipeline as Flame
    /// Shock BE_302 and Night Elf Huntress TOY_101). Every pick is made among the minions still alive and targetable
    /// at that moment; the same minion may be chosen again for a later hit, and when no minion remains the rest of
    /// the spell fizzles. An indirect cast never gets the Quickdraw targeting or any Quickdraw effect.</item>
    /// <item>枪手库尔特鲁斯 (WW_401, Gunslinger Kurtrus) — 5-mana 4/6 Demon Hunter Legendary minion:
    /// "Battlecry: If your deck started with no duplicates, fire six 2 damage shots at minions in the enemy's hand."
    /// The Highlander condition is the shared Controller.StartedWithoutDuplicates flag. Six independent shots each
    /// pick one random Minion in the opponent's hand; 2 damage is subtracted from its remaining Health without using
    /// the battlefield damage pipeline (no Divine Shield, Poisonous, Enrage/damage triggers, Spell Damage or damage
    /// doubling; the minion stays in hand, and a non-lethal hit persists as DAMAGE on that held card so it enters the
    /// board already damaged). A shot that brings a hand minion to 0 or less removes it from the hand: it is not
    /// destroyed or discarded, records no death/discard/corpse facts and triggers no Deathrattle or other on-board
    /// ability; the card is moved to its owner's graveyard so it is never offered again by later shots. A card cast
    /// by another card or a Battlecry replay still runs the same Battlecry; Brann repeats it as a second volley.</item>
    /// </list>
    /// Registered by <see cref="WildModules"/> as Wild effect modules and kept out of the frozen legacy random pools.
    /// Runtime proofs: tests/engine-proof/WildWestLastProof.cs.
    /// </summary>
    internal static class WildWestLastBatch
    {
        private const int WildWest = 1892;

        internal const string MisfireId = "WW_348";
        internal const string GunslingerKurtrusId = "WW_401";
        internal const string MisfireRecipeKey = "client/WW_348/v1";

        // "Deal 3, 2, and 1 damage": three separate hits in this order.
        private static readonly int[] MisfireDamage = { 3, 2, 1 };

        // "fire six 2 damage shots": six independent fixed 2-damage shots.
        private const int KurtrusShots = 6;
        private const int KurtrusShotDamage = 2;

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

            // ================================================================ WW_348 误炸 (Misfire)

            // [WW_348] Misfire — dbf 100540, 2-mana Warrior Epic spell, Quickdraw.
            // Official facts overlay text: "Deal $3, $2, and $1 damage to random minions. <b>Quickdraw:</b> Choose the
            // targets." (zhCN: 对随机随从分别造成$3点，$2点和$1点伤害。快枪：可以选择目标。)
            // Conditional targeting has the same shape as the other Wild West Quickdraw cards (WW_377 Heat Wave,
            // WW_434 Sunspot Dragon): REQ_TARGET_IF_AVAILABLE requires a target whenever a legal minion exists, and
            // the per-entity predicate rejects every target while Quickdraw is inactive (or on an indirect cast), so
            // the only legal play is then the untargeted random mode. An empty board still allows an untargeted play
            // in either mode (the spell fizzles).
            Add(100540, MisfireId, card =>
            {
                if (card == null || card.Name != "Misfire" || card.Type != CardType.SPELL || card.Cost != 2
                    || card.Class != CardClass.WARRIOR || card.Rarity != Rarity.EPIC || (int)card.Set != WildWest
                    || !card.Collectible || card[GameTag.SPELL_SCHOOL] != 0
                    || card[(GameTag)QuickdrawRules.QuickdrawTagId] != 1
                    || card.Text != "Deal $3, $2, and $1 damage to random minions. <b>Quickdraw:</b> Choose the targets.")
                    throw new InvalidOperationException("Unexpected printed card: WW_348 got " + card?.AssetId + "/"
                        + card?.Name + "/" + card?.Type + "/" + card?.Cost + "/" + card?.Class + "/" + card?.Rarity
                        + "/" + (int?)card?.Set + "/" + card?[GameTag.SPELL_SCHOOL] + "/"
                        + card?[(GameTag)QuickdrawRules.QuickdrawTagId] + "/" + card?.Text);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                // Elusive minions ("Can't be targeted by spells") are never offered: the shared GetTargets/selector
                // filter drops them, and repeating the check here keeps HasAnyValidPlayTargets consistent with that
                // list so an elusive-only board still lets the Quickdraw play land untargeted and fizzle.
                card.SourceTargetingPredicate = (source, target) =>
                    QuickdrawRules.IsActive(source) && !target.CantBeTargetedBySpells;
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask(MisfireRecipeKey,
                        // Branch once: non-Quickdraw resolves the random 3/2/1 hits and ends the recipe; Quickdraw
                        // continues to the three sequential target steps below.
                        new CustomTask(MisfireOpen),
                        new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)),
                        // Quickdraw hit 1 (3 damage): consumes the play target as the first chosen target. The shared
                        // selector auto-accepts frame.TargetId when it is still a legal minion (PlayTargetOrBoard).
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.PlayTargetOrBoard,
                            SelectorSide.Both, cardType: CardType.MINION)),
                        MisfireHit(3),
                        new CustomTask((game, controller, source, target, stack) => game.DeathProcessingAndAuraUpdate()),
                        // Quickdraw hit 2 (2 damage): any minion alive and targetable after deaths settled, the
                        // already-hit first target included.
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,
                            SelectorSide.Both, cardType: CardType.MINION)),
                        MisfireHit(2),
                        new CustomTask((game, controller, source, target, stack) => game.DeathProcessingAndAuraUpdate()),
                        // Quickdraw hit 3 (1 damage): the same fresh pool; no minion left means no prompt and no hit.
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,
                            SelectorSide.Both, cardType: CardType.MINION)),
                        MisfireHit(1))
                };
            });

            // ================================================================ WW_401 枪手库尔特鲁斯 (Gunslinger Kurtrus)

            // [WW_401] Gunslinger Kurtrus — dbf 98652, 5-mana 4/6 Demon Hunter Legendary minion, Elite, Battlecry.
            // Official facts overlay text: "[x]<b>Battlecry:</b> If your deck started\nwith no duplicates, fire six\n2
            // damage shots at minions\nin the enemy's hand." (zhCN: 战吼：如果你的套牌里没有相同的牌，则对敌方手牌中的
            // 随从开六枪，每枪造成2点伤害。)
            // PoweredUpWhen(StartedWithoutDuplicates) is already registered for this id in LegacyPoweredUpCards.
            Add(98652, GunslingerKurtrusId, card =>
            {
                if (card == null || card.Name != "Gunslinger Kurtrus" || card.Type != CardType.MINION || card.Cost != 5
                    || card.ATK != 4 || card.Health != 6 || card.Class != CardClass.DEMONHUNTER
                    || card.Rarity != Rarity.LEGENDARY || (int)card.Set != WildWest || !card.Collectible
                    || card[GameTag.BATTLECRY] != 1 || card[GameTag.ELITE] != 1 || card[(GameTag)2589] != 1
                    || card.Text != "[x]<b>Battlecry:</b> If your deck started\nwith no duplicates, fire six\n2 damage shots at minions\nin the enemy's hand.")
                    throw new InvalidOperationException("Unexpected printed card: WW_401 got " + card?.AssetId + "/"
                        + card?.Name + "/" + card?.Type + "/" + card?.Cost + "/" + card?.ATK + "/" + card?.Health
                        + "/" + card?.Class + "/" + card?.Rarity + "/" + (int?)card?.Set + "/" + card?.Text);
                card.Power = new Power { PowerTask = new CustomTask(GunslingerKurtrus) };
            });
        }

        // ---------------------------------------------------------------- WW_348 helpers

        // The hand play that opened the current DecisionCompletion is the only play that gets Quickdraw's "Choose the
        // targets": a spell cast by another card resolves its Battlecry/spell body automatically and, per the Quickdraw
        // rule ("Quickdraw spells that are cast by other cards will not trigger their Quickdraw effects"), must use
        // the random mode even when the printed card entered its owner's hand this turn.
        private static bool MisfireQuickdrawMode(Game game, Controller controller, IPlayable spell)
        {
            if (spell == null || game == null || controller == null || !QuickdrawRules.IsActive(spell)) return false;
            var completion = game.SpellCompletion;
            return controller[Generic.AutomaticDecisionTag] == 0
                && completion != null && completion.SourceId == spell.Id && !completion.ThroughPower;
        }

        // First recipe step. Sets stack.Flag for the following FlagTask(false -> STOP): Quickdraw leaves it true and
        // continues to the target steps; every other mode performs the complete random 3/2/1 resolution here and stops.
        private static void MisfireOpen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            bool quickdraw = MisfireQuickdrawMode(game, controller, source as IPlayable);
            stack.Flag = quickdraw;
            if (!quickdraw) MisfireRandom(game, controller, source, stack);
        }

        // Base mode ("Deal 3, 2, and 1 damage to random minions"): three separate hits in printed order. Each hit
        // independently picks one random interactable (not Untouchable/Dormant) living minion on either board, deals
        // its spell-damage-scaled amount through the normal damage pipeline (Divine Shield, immunity, Mo'arg-style spell
        // doubling, Lifesteal, damage triggers and deaths apply normally), then settles deaths before the next pick.
        // A dead minion can therefore never be picked again; no minions left ends the remaining hits.
        private static void MisfireRandom(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            foreach (int baseDamage in MisfireDamage)
            {
                if (game.State != State.RUNNING) break;
                var pool = new List<Minion>();
                foreach (var minion in controller.BoardZone.Interactable)
                    if (!minion.IsDead && !minion.ToBeDestroyed) pool.Add(minion);
                foreach (var minion in controller.Opponent.BoardZone.Interactable)
                    if (!minion.IsDead && !minion.ToBeDestroyed) pool.Add(minion);
                if (pool.Count == 0) break;
                Minion victim = pool.Count == 1 ? pool[0] : pool[game.Random.Next(pool.Count)];
                if (pool.Count > 1) game.OnRandomHappened(true);
                new DamageTask(baseDamage, EntityType.TARGET, spellDmg: true).Process(game, controller, source, victim, stack);
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // Quickdraw hit: the seed is fixed to the target the player just chose (frame.LastSelectionEntityId, set by the
        // shared selector for both the auto-accepted play target and each TARGET-choice answer). 0 means the selector
        // found no minion and the hit fizzles. Spell Damage scales each chosen hit just like a random hit.
        private static ISimpleTask MisfireHit(int amount) => new CustomTask((game, controller, source, target, stack) =>
        {
            int id = game.Resolution.CurrentEffect?.LastSelectionEntityId ?? 0;
            if (id == 0) return;
            new EffectContext(game, controller.Id, source.Id, stack: stack).Damage(id, amount, spellDamage: true);
        });

        // ---------------------------------------------------------------- WW_401 helpers

        // Battlecry: "If your deck started with no duplicates, fire six 2 damage shots at minions in the enemy's hand."
        // Runs for every Battlecry activation (including Brann's repeat and Battlecry replays): each activation is an
        // independent volley of up to six shots over the opponent's hand as it stands at that moment.
        private static void GunslingerKurtrus(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            if (!(source is IPlayable kurtrus)) return;
            Controller owner = kurtrus.Controller;
            if (owner == null || !owner.StartedWithoutDuplicates) return;
            Controller opponent = owner.Opponent;
            for (int shot = 0; shot < KurtrusShots && game.State == State.RUNNING; shot++)
            {
                // "minions in the enemy's hand": only Minion cards still in the opponent's hand; spells, weapons,
                // locations and other card types are never candidates. Cards removed by an earlier shot are gone.
                var held = new List<Minion>();
                foreach (var card in opponent.HandZone)
                    if (card is Minion minion && minion.Zone == opponent.HandZone && !minion.IsDead && !minion.ToBeDestroyed)
                        held.Add(minion);
                if (held.Count == 0) break;
                Minion victim = held.Count == 1 ? held[0] : held[game.Random.Next(held.Count)];
                if (held.Count > 1) game.OnRandomHappened(true);
                HandShot(opponent, victim);
            }
        }

        // One 2-damage shot at a minion in the opponent's hand.
        // Non-lethal: subtract from remaining Health by accumulating the ordinary DAMAGE tag on the held entity. The
        // entity stays in hand; when played it enters the board with that damage (so it counts as damaged only once it
        // is on the battlefield) and no battlefield damage trigger fires while it is held.
        // Lethal (remaining Health <= 2): the shot removes the card from the hand. It is NOT destroyed or discarded:
        // ToBeDestroyed stays false, no death/discard/corpse facts are recorded, and Divine Shield, Poisonous, Reborn,
        // Deathrattle and every other battlefield ability/keyword is bypassed (the card is on no board). Moving it to
        // its owner's graveyard takes it out of the hand so later shots cannot pick it again.
        private static void HandShot(Controller opponent, Minion victim)
        {
            if (victim == null || victim.Zone != opponent.HandZone || victim.IsDead) return;
            if (victim.Health > KurtrusShotDamage)
            {
                victim.Damage = victim.Damage + KurtrusShotDamage;
                return;
            }
            opponent.GraveyardZone.Add(opponent.HandZone.Remove(victim));
        }
    }
}
