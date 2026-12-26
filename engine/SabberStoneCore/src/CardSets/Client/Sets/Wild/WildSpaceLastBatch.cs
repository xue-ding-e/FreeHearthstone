using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// THE_GREAT_DARK_BEYOND (SPACE, set 1935) last batch: the remaining collectible SPACE cards with executable
    /// scripts after WildSpaceBatch / WildStarshipSpaces / WildSpacePackage / WildSpaceTailBatch / WildSpaceFinalBatch.
    /// Registered by <see cref="WildModules"/> as Wild effect modules; every collectible is marked implemented and kept
    /// out of the frozen legacy random pools, and every printed token/enchantment is registered as non-collectible.
    ///
    ///  - GDB_854 乌鲁，泛天巨兽 (Uluu, the Everdrifter, 4-mana 5/4 Druid Legendary Beast): Each turn this is in your
    ///    hand, gain two random Choose One choices. Rules live in <see cref="UluuRules"/>: a HAND TURN_START trigger rolls
    ///    two legal collectible Choose One option spells (transform-self options / Fatespinner excluded, never two
    ///    target-requiring choices) into ChooseOnePlayables and marks the entity as Choose One for the standard play
    ///    pipeline (including Fandral's Choose Both and no Spell Damage on its choice effects).
    ///  - GDB_131 维伦，流亡者领袖 (Velen, Leader of the Exiled, 7-mana 7/7 Neutral Legendary Draenei): Taunt. Deathrattle:
    ///    Trigger the Battlecries and Deathrattles of all other Draenei you played this game. Rules live in
    ///    <see cref="VelenRules"/>: the controller's committed PlayHistory is walked in play order and every other
    ///    Draenei's Battlecry (source = Velen, random legal target) and Deathrattle (source = the original minion) is
    ///    replayed; Velen itself is never replayed and a re-entrancy guard stops nested replays.
    ///  - GDB_145 基尔加丹 (Kil'jaeden, 7-mana 7/7 Neutral Legendary Demon): Battlecry: Replace your deck with an endless
    ///    portal of Demons. Each turn, they gain an additional +2/+2. Rules live in <see cref="KiljaedenRules"/>: the deck
    ///    becomes 30 portal Demons, every draw from it yields a random Demon (foreign cards purged, portal refilled to 30),
    ///    the printed GDB_145e controller actor adds one GDB_145e2 +2/+2 stack at the end of the owner's turns to every
    ///    Demon in the portal and to future Demons, and a second Kil'jaeden keeps the existing portal and stacks.
    ///  - GDB_447 预言者努波顿 (Farseer Nobundo, 5-mana 6/4 Shaman Legendary Draenei): Deathrattle: Open the Galaxy's Lens.
    ///    The printed GDB_136t 星系投影 (The Galaxy's Lens) is a 5-Cost 2-Durability Shaman Location token: Spellburst:
    ///    Absorb the spell's power! 0 Cast {0}. Nobundo's Deathrattle opens it into play through the shared automatic
    ///    PlayLocation entry (full durability, ready this turn, no OnPlay/AfterPlay events). The first spell cast by its
    ///    controller fires the shared SpellburstRules one-shot trigger, copies that spell into the location's private
    ///    payload and changes the activation into Cast {spell}. Activating the location casts a fresh copy of the
    ///    absorbed spell: a targeted spell uses the same targeting rules as the taught-spell / Nagaling rule (the player
    ///    picks any legal target the spell could target when cast, through the regular location targeting arrow) and an
    ///    untargeted spell casts with no target. Before a spell is absorbed the activation does nothing. Each activation
    ///    spends one Durability through LocationRules.
    ///  - SC_013 玛润 (Grunty, 8-mana 3/4 Neutral Legendary Murloc, Heroes of StarCraft mini-set): Battlecry: Summon four
    ///    random Murlocs, then shoot them at enemy minions. (You pick the targets!). The four random Murlocs come from the
    ///    Wild Summon random pool (implemented, non-Hidden Murloc minions; the shared pool excludes Colossal bodies such as
    ///    Gigafin and the source Grunty itself), summoned one at a time while board room remains. The player then picks
    ///    one enemy minion per living summoned Murloc, in left-to-right order; each pick is followed immediately by a
    ///    forced attack from that Murloc through the shared AttackTask (no normal attack budget is spent or refreshed),
    ///    so deaths from combat and triggers settle before the next target is offered. Dead summoned Murlocs are skipped,
    ///    a dead or untargetable enemy minion is never offered, and once no summoned Murloc or no enemy minion remains
    ///    the rest of the Battlecry ends. The four summoned entity ids ride on the Grunty agent in SpaceLastRules private
    ///    tags so a target-choice suspension survives clone/snapshot.
    ///
    /// Runtime proofs: tests/engine-proof/SpaceLastProof.cs (`--space-last-only`).
    /// </summary>
    internal static class WildSpaceLastBatch
    {
        private const int Space = 1935;

        internal const string KiljaedenId = "GDB_145";
        internal const string PortalActorId = "GDB_145e";
        internal const string LegionPowerId = "GDB_145e2";
        internal const string VelenId = "GDB_131";
        internal const string UluuId = "GDB_854";
        internal const string NobundoId = "GDB_447";
        internal const string LensId = "GDB_136t";
        internal const string GruntyId = "SC_013";
        internal const string GruntyRecipeKey = "client/SC_013/v1";

        private const int GruntyMurlocs = 4;

        // SC_013: summon the four random Murlocs, then one target choice + forced attack per living summoned Murloc.
        // The DecisionBattlecryTask wrapper owns the saved play completion and sequential target choices; a bare
        // SuspendableTask as the Battlecry would be re-enqueued while its first selector opens.
        private static readonly DecisionBattlecryTask GruntyRecipe = BuildGruntyRecipe();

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

            // ================================================================ GDB_854 乌鲁，泛天巨兽 (Uluu, the Everdrifter)

            // [GDB_854] 乌鲁，泛天巨兽 (Uluu, the Everdrifter) - 4-mana 5/4 Druid Legendary Beast:
            // Each turn this is in your hand, gain two random Choose One choices. Choose One - {0}; or {1}.
            // A HAND TURN_START trigger rolls two legal Choose One option spells into ChooseOnePlayables and marks the
            // entity as Choose One for the turn (see UluuRules); the standard Choose One play pipeline runs the branch.
            Add(110940, UluuId, card =>
            {
                Require(card, UluuId, CardType.MINION, 4, 5, 4, CardClass.DRUID, Rarity.LEGENDARY);
                Require(card.Name == "Uluu, the Everdrifter" && card.IsRace(Race.BEAST) && card[GameTag.ELITE] == 1
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.CHOOSE_ONE] == 0
                    && card.Text.StartsWith("[x]Each turn this is in your", StringComparison.Ordinal)
                    && card.Text.Contains("<b>Choose One</b>"),
                    UluuId, "Beast in-hand Choose One roll body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask(UluuRules.Roll)
                    }
                };
            });

            // ================================================================ GDB_131 维伦，流亡者领袖 (Velen, Leader of the Exiled)

            // [GDB_131] 维伦，流亡者领袖 (Velen, Leader of the Exiled) - 7-mana 7/7 Neutral Legendary Draenei:
            // Taunt. Deathrattle: Trigger the Battlecries and Deathrattles of all other Draenei you played this game.
            // The replay walks the controller's committed PlayHistory in play order (Velen itself excluded); see
            // VelenRules for the Battlecry-as-Velen / Deathrattle-as-original source semantics.
            Add(111306, VelenId, card =>
            {
                Require(card, VelenId, CardType.MINION, 7, 7, 7, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.Name == "Velen, Leader of the Exiled" && card.IsRace(Race.DRAENEI) && card.Taunt
                    && card.Deathrattle && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1
                    && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 0,
                    VelenId, "Draenei Taunt Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(VelenRules.ReplayDraenei) };
            });

            // ================================================================ GDB_145 基尔加丹 (Kil'jaeden)

            // [GDB_145] 基尔加丹 (Kil'jaeden) - 7-mana 7/7 Neutral Legendary Demon:
            // Battlecry: Replace your deck with an endless portal of Demons. Each turn, they gain an additional +2/+2.
            Add(112361, KiljaedenId, card =>
            {
                Require(card, KiljaedenId, CardType.MINION, 7, 7, 7, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.Name == "Kil'jaeden" && card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.ELITE] == 1 && card[GameTag.DEATHRATTLE] == 0 && card[GameTag.TAUNT] == 0,
                    KiljaedenId, "Demon Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(KiljaedenRules.OpenPortal) };
            });
            // [GDB_145e] 基尔加丹的传送门 (Kil'jaeden's Portal) - printed player-bound enchantment:
            // "Your deck is replaced with an endless portal of Demons. Each turn they gain and additional +2/+2."
            // Attached to the controller when the portal opens; its TURN_END trigger grants one GDB_145e2 stack to every
            // Demon currently in the portal and raises the buff for future Demons. Drakkari Enchanter doubles the trigger.
            Add(112362, PortalActorId, card =>
            {
                RequireEnchant(card, PortalActorId, CardClass.NEUTRAL, "Kil'jaeden's Portal",
                    "Your deck is replaced with an endless portal of Demons. Each turn they gain and additional +2/+2.");
                Require(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, PortalActorId, "printed player-bound portal actor");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        FastExecution = true,
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask(KiljaedenRules.PortalTurnEnd)
                    }
                };
            });
            // [GDB_145e2] 军团之力 (Legion's Power) - printed +2/+2 actor: "Increased stats."
            Add(112363, LegionPowerId, card =>
            {
                RequireEnchant(card, LegionPowerId, CardClass.NEUTRAL, "Legion's Power", "Increased stats.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
            });

            // ================================================================ GDB_447 预言者努波顿 (Farseer Nobundo)

            // [GDB_447] 预言者努波顿 (Farseer Nobundo) - 5-mana 6/4 Shaman Legendary Draenei:
            // Deathrattle: Open the Galaxy's Lens. It absorbs the power of the next spell you cast.
            Add(110876, NobundoId, card =>
            {
                Require(card, NobundoId, CardType.MINION, 5, 6, 4, CardClass.SHAMAN, Rarity.LEGENDARY);
                Require(card.Name == "Farseer Nobundo" && card.IsRace(Race.DRAENEI) && card.Deathrattle
                    && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 0,
                    NobundoId, "Draenei Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(OpenGalaxysLens) };
            });

            // [GDB_136t] 星系投影 (The Galaxy's Lens) - 5-mana 0/2 Shaman Elite Location token (non-collectible):
            // Spellburst: Absorb the spell's energy! 0 Cast {0}.
            // The shared SpellburstRules one-shot trigger stores the cast spell on the location; the activation casts
            // a fresh copy of the stored spell and spends a Durability through LocationRules.
            Add(111894, LensId, card =>
            {
                Require(card, LensId, CardType.LOCATION, 5, 0, 0, CardClass.SHAMAN, Rarity.INVALID, collectible: false);
                Require(card.Name == "The Galaxy's Lens" && card.Health == 2 && card[GameTag.ELITE] == 1
                    && card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0 && card[GameTag.DEATHRATTLE] == 0,
                    LensId, "2-Durability Spellburst Shaman Location");
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(new CustomTask(AbsorbGalaxySpell)),
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.None,
                        Task = new CustomTask(ActivateGalaxysLens)
                    }
                };
            });

            // ================================================================ SC_013 玛润 (Grunty)

            // [SC_013] 玛润 (Grunty) - 8-mana 3/4 Neutral Legendary Murloc (Heroes of StarCraft mini-set):
            // Battlecry: Summon four random Murlocs, then shoot them at enemy minions. (You pick the targets!)
            Add(113249, GruntyId, card =>
            {
                Require(card, GruntyId, CardType.MINION, 8, 3, 4, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.Name == "Grunty" && card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.ELITE] == 1 && card[GameTag.TAG_SCRIPT_DATA_NUM_2] == GruntyMurlocs,
                    GruntyId, "Murloc Battlecry body with four printed shots");
                card.Power = new Power { PowerTask = GruntyRecipe };
            });
        }

        // ================================================================ registration helpers

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity, bool collectible = true)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost || card.Class != cardClass || card.Rarity != rarity ||
                (int)card.Set != Space || card.Collectible != collectible ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)) ||
                (type != CardType.MINION && (atk != 0 || health != 0)))
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name, string text)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != Space || card.Collectible || card.Text != text)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }

        // ================================================================ GDB_447 / GDB_136t scripts

        // Nobundo's Deathrattle: open the printed GDB_136t location directly into its controller's board through the
        // shared automatic PlayLocation entry (full Durability, ready this turn, triggers/auras armed, no OnPlay events).
        private static void OpenGalaxysLens(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var lens = (BoardObject)Entity.FromCard(controller, Cards.FromId(LensId),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0, [GameTag.CREATOR] = source?.Id ?? 0 },
                controller.SetasideZone);
            Generic.RemoveFromZone(controller, lens);
            Generic.PlayLocation(controller, game, lens, -1, automatic: true);
        }

        // Spellburst: "Absorb the spell's power!" Copy the spell that was just cast into the location's private payload
        // (the same stored-spell entry the taught-spell / Nagaling rule reads) and point script tag 1 at it. The trigger
        // itself is one-shot and spent by SpellburstRules; the location keeps casting the absorbed spell on activation.
        private static void AbsorbGalaxySpell(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is BoardObject lens) || !lens.Card.IsSameCardAs(Cards.FromId(LensId))) return;
            var cast = game.CurrentEventData?.EventSource as Spell ?? target as Spell;
            if (cast == null || cast.Controller != controller) return;
            var taught = PayloadRules.StoreCard(lens, 1, cast.Card, PayloadPolicy.Copy | PayloadPolicy.Silence | PayloadPolicy.ShowOwner);
            lens[GameTag.TAG_SCRIPT_DATA_NUM_1] = taught.Id;
        }

        // Location activation: cast a fresh copy of the absorbed spell, targeting the chosen activation target when the
        // spell needs one. Before any spell was absorbed there is no payload and the activation does nothing (the shared
        // LocationRules accounting still spends the Durability / cooldown).
        private static void ActivateGalaxysLens(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is BoardObject lens) || !lens.Card.IsSameCardAs(Cards.FromId(LensId)) || game.State != State.RUNNING) return;
            var taught = PayloadRules.Entries(lens, 1).FirstOrDefault();
            if (taught == null) return;
            var spell = Entity.FromCard(controller, taught.Card, new EntityData
            {
                [GameTag.DISPLAYED_CREATOR] = lens.Id,
                [GameTag.CREATOR] = lens.Id
            });
            new PlayTask(PlayType.SPELL, EntityType.TARGET).ProcessWithMode(game, controller, lens, target,
                new TaskStack { Playables = new[] { spell } }, null);
        }

        // WildEffectHooks.LocationTargetKind: GDB_136t's activation target depends on the absorbed spell. An empty lens
        // or a spell that can be cast without a target activates untargeted; a spell that needs a target offers the
        // regular location targeting arrow, and its target condition is the absorbed spell's own targeting rules.
        internal static LocationTargetKind? LensTargetKind(Controller controller, IPlayable location)
        {
            if (location == null || !location.Card.IsSameCardAs(Cards.FromId(LensId))) return null;
            Card stored = StoredLensSpell(location);
            if (stored == null) return LocationTargetKind.None;
            var profile = new Spell(controller, stored, costProbe: true);
            return profile.IsValidPlayTarget(null) ? LocationTargetKind.None : LocationTargetKind.Character;
        }

        internal static bool? LensTargetAllowed(Controller controller, IPlayable location, IPlayable target)
        {
            if (location == null || !location.Card.IsSameCardAs(Cards.FromId(LensId))) return null;
            Card stored = StoredLensSpell(location);
            if (stored == null) return target == null;
            var profile = new Spell(controller, stored, costProbe: true);
            if (target == null) return profile.IsValidPlayTarget(null);
            return target is ICharacter character
                && profile.IsValidPlayTarget(character)
                && profile.ValidPlayTargets.Any(candidate => ReferenceEquals(candidate, character));
        }

        private static Card StoredLensSpell(IPlayable lens) => PayloadRules.Entries(lens, 1).FirstOrDefault()?.Card;

        // ================================================================ SC_013 Grunty scripts

        private static DecisionBattlecryTask BuildGruntyRecipe()
        {
            var steps = new List<ISimpleTask> { new CustomTask(GruntySummon) };
            for (int shot = 0; shot < GruntyMurlocs; shot++)
            {
                steps.Add(new CustomTask(GruntyArmNext));
                steps.Add(new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)));
                steps.Add(new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy,
                    cardType: CardType.MINION)));
                steps.Add(new CustomTask(GruntyAttack));
            }
            return new DecisionBattlecryTask(GruntyRecipeKey, steps.ToArray());
        }

        // Battlecry step 1: summon the four random Murlocs (as many as fit) from the Wild Summon pool and remember the
        // exact entity ids on the Grunty agent. The shared pool already drops Colossal bodies (Gigafin) and non-minions;
        // WithoutSource excludes Grunty itself and Hidden-Stat cards; the loop stops early once the board is full.
        private static void GruntySummon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable grunty)) return;
            for (int i = 0; i < GruntyMurlocs; i++) grunty[(GameTag)(SpaceLastRules.GruntyBase + i)] = 0;
            grunty[SpaceLastRules.GruntyNext] = 0;
            grunty[SpaceLastRules.GruntyCurrent] = 0;
            if (game.State != State.RUNNING) return;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            var murlocs = pool.WithoutSource(pool.All.Where(card => card.Type == CardType.MINION
                && card.IsRace(Race.MURLOC) && card.Implemented && !card.HideStat).ToArray(), source);
            if (murlocs.Count == 0) return;
            for (int i = 0; i < GruntyMurlocs && !controller.BoardZone.IsFull; i++)
            {
                Card card = murlocs.Count == 1 ? murlocs[0] : murlocs[game.Random.Next(murlocs.Count)];
                if (murlocs.Count > 1) game.OnRandomHappened(true);
                var minion = (Minion)Entity.FromCard(controller, card, new EntityData
                {
                    [GameTag.DISPLAYED_CREATOR] = source.Id,
                    [GameTag.CREATOR] = source.Id
                });
                Generic.SummonBlock(game, minion, -1, source);
                game.DeathProcessingAndAuraUpdate();
                if (minion.Zone == controller.BoardZone && !minion.IsDead && !minion.ToBeDestroyed)
                    grunty[(GameTag)(SpaceLastRules.GruntyBase + i)] = minion.Id;
            }
        }

        // Before each target pick: find the next summoned Murloc (left to right) that is still alive on the board. With
        // no such Murloc or no living enemy minion to shoot at, stop the rest of the Battlecry. The chosen attacker id
        // rides on the Grunty agent so the following attack step does not depend on stack state across the suspension.
        private static void GruntyArmNext(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            stack.Flag = false;
            if (!(source is IPlayable grunty) || game.State != State.RUNNING) return;
            grunty[SpaceLastRules.GruntyCurrent] = 0;
            int start = Math.Max(0, Math.Min(GruntyMurlocs, grunty[SpaceLastRules.GruntyNext]));
            for (int i = start; i < GruntyMurlocs; i++)
            {
                int id = grunty[(GameTag)(SpaceLastRules.GruntyBase + i)];
                if (id == 0 || !game.IdEntityDic.TryGetValue(id, out IPlayable entity)) continue;
                var minion = entity as Minion;
                if (minion == null || minion.Controller != controller || minion.Zone != controller.BoardZone
                    || minion.IsDead || minion.ToBeDestroyed) continue;
                grunty[SpaceLastRules.GruntyNext] = i + 1;
                if (!HasEnemyTarget(game, controller)) return;
                grunty[SpaceLastRules.GruntyCurrent] = minion.Id;
                stack.Flag = true;
                return;
            }
            grunty[SpaceLastRules.GruntyNext] = GruntyMurlocs;
        }

        private static bool HasEnemyTarget(Game game, Controller controller)
        {
            foreach (var minion in controller.Opponent.BoardZone.Interactable)
                if (!minion.IsDead && !minion.ToBeDestroyed) return true;
            return false;
        }

        // Attack step: the player's picked enemy minion (the shared selector's LastSelectionEntityId) is attacked by the
        // pending summoned Murloc through the shared AttackTask forced-attack entry. Deaths and triggers settle before
        // the next target is offered. A vanished attacker or target simply ends this shot.
        private static void GruntyAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable grunty) || game.State != State.RUNNING) return;
            int attackerId = grunty[SpaceLastRules.GruntyCurrent];
            grunty[SpaceLastRules.GruntyCurrent] = 0;
            int targetId = game.Resolution.CurrentEffect?.LastSelectionEntityId ?? 0;
            if (attackerId == 0 || targetId == 0) return;
            if (!game.IdEntityDic.TryGetValue(attackerId, out IPlayable attackerEntity)) return;
            if (!game.IdEntityDic.TryGetValue(targetId, out IPlayable targetEntity)) return;
            var attacker = attackerEntity as Minion;
            var victim = targetEntity as Minion;
            if (attacker == null || victim == null || attacker.Controller != controller || attacker.Zone != controller.BoardZone
                || attacker.IsDead || attacker.ToBeDestroyed) return;
            if (victim.Controller != controller.Opponent || victim.Zone != controller.Opponent.BoardZone
                || victim.IsDead || victim.ToBeDestroyed) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, attacker, victim, new TaskStack());
            game.DeathProcessingAndAuraUpdate();
        }
    }
}
