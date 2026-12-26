using System;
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
    /// Token Demon Hunter batch from the 37.2 sample decks:
    /// 敏捷咒符 (SW_041, Sigil of Alacrity), 处理证据 (REV_507, Dispose of Evidence),
    /// 飞行员帕奇斯 (VAC_933, Patches the Pilot) with 降落伞 (VAC_933t, Parachute) and
    /// 坠落的伊利达雷 (VAC_926t, Falling Illidari), 跳虫 (SC_010, Zergling) and
    /// 孵化池 (SC_000, Spawning Pool) with its Zerg Rush enchantments.
    /// Registered by <see cref="WildModules"/> as Wild effect modules.
    /// </summary>
    internal static class WildDemonHunterTokenBatch
    {
        internal const string SigilOfAlacrityId = "SW_041";
        internal const string LightAsAFeatherId = "SW_041e2";
        internal const string DisposeOfEvidenceId = "REV_507";
        internal const string DisposeOfEvidenceAttackId = "REV_507e";
        internal const string PatchesThePilotId = "VAC_933";
        internal const string ParachuteId = "VAC_933t";
        internal const string FallingIllidariId = "VAC_926t";
        internal const string SpawningPoolId = "SC_000";
        internal const string ZergRushId = "SC_000te";
        internal const string ZergRushGrantedId = "SC_000te2";
        internal const string ZerglingId = "SC_010";
        internal const string ArannaId = "VAC_501";

        /// <summary>Printed ZERG faction tag (3457); Zerg is a faction, not a minion type.</summary>
        internal const GameTag ZergTag = (GameTag)3457;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [SW_041] 敏捷咒符 (Sigil of Alacrity) — 1-mana Demon Hunter Rare Shadow Sigil spell, STORMWIND.
            // At the start of your next turn, draw a card and reduce its Cost by (1).
            register(64394, SigilOfAlacrityId, ConfigureSigilOfAlacrity);
            register(71167, LightAsAFeatherId, ConfigureLightAsAFeather);

            // [REV_507] 处理证据 (Dispose of Evidence) — 0-mana Demon Hunter Rare spell, REVENDRETH.
            // Give your hero +3 Attack this turn. Pick from 3 cards in your hand to shuffle into your deck.
            register(78117, DisposeOfEvidenceId, ConfigureDisposeOfEvidence);
            register(78187, DisposeOfEvidenceAttackId, ConfigureDisposeOfEvidenceAttack);

            // [VAC_933] 飞行员帕奇斯 (Patches the Pilot) — 1-mana 1/1 Demon Hunter Legendary Demon/Pirate, ISLAND_VACATION.
            // Battlecry: Shuffle six Parachutes into your deck. When drawn, a Parachute summons a 1/1 Pirate with Charge.
            register(106620, PatchesThePilotId, ConfigurePatchesThePilot);
            register(106621, ParachuteId, ConfigureParachute);
            register(107830, FallingIllidariId, ConfigureFallingIllidari);

            // [SC_000] 孵化池 (Spawning Pool) — 1-mana 2-Durability Location, SPACE, multi-class DK/Hunter/Warlock/DH.
            // Get a 1/1 Zergling. Deathrattle: Your Zerg minions have Rush this turn.
            register(112799, SpawningPoolId, ConfigureSpawningPool);
            register(112803, ZergRushId, ConfigureZergRush);
            register(113656, ZergRushGrantedId, ConfigureZergRushGranted);

            // [SC_010] 跳虫 (Zergling) — 1-mana 1/1 Zerg minion, SPACE, multi-class DK/Hunter/Warlock/DH.
            // Battlecry: Summon a 1/1 Zergling.
            register(112867, ZerglingId, ConfigureZergling);

            // [VAC_501] 极限追逐者阿兰娜 (Aranna, Thrill Seeker) — 5-mana 5/6 Demon Hunter Legendary minion, ISLAND_VACATION.
            // Priest Tourist. Damage your hero takes on your turn is redirected to a random enemy.
            register(105540, ArannaId, ConfigureAranna);
        }

        // ---------------------------------------------------------------- SW_041 敏捷咒符

        private static void ConfigureSigilOfAlacrity(Card card)
        {
            if (card.AssetId != 64394 || card.Id != SigilOfAlacrityId || card.Name != "Sigil of Alacrity"
                || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.RARE
                || card.Cost != 1 || (int)card.Set != 1578 || !card.Collectible
                || card[GameTag.SPELL_SCHOOL] != 6 || card[SigilRules.Sigil] != 1 || card.Races.Count != 0
                || card[GameTag.ELITE] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card.Text != "[x]At the start of your next\nturn, draw a card and\n_reduce its Cost by (1).")
                throw new InvalidOperationException("Unexpected printed data for " + SigilOfAlacrityId + " (DBF 64394).");
            Ready(card);
            // A Sigil waits in its controller's SECRET zone (SigilRules.Install) and fires at the start of its
            // controller's next turn: a one-shot TURN_START trigger, retired from the zone by SigilRules.FireThenRetire.
            // Start-of-turn effects resolve before the natural draw, so the controller draws this extra card, has its
            // Cost reduced, and then draws the normal turn card. Every copy carries its own trigger.
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask(DrawAndDiscount)
                }
            };
        }

        private static void ConfigureLightAsAFeather(Card card)
        {
            if (card.AssetId != 71167 || card.Id != LightAsAFeatherId || card.Name != "Light as a Feather"
                || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.DEMONHUNTER
                || card.Rarity != Rarity.INVALID || (int)card.Set != 1578 || card.Collectible
                || card.Races.Count != 0 || card.Text != "Costs (1) less."
                || card[GameTag.TAG_ONE_TURN_EFFECT] != 0)
                throw new InvalidOperationException("Unexpected printed data for " + LightAsAFeatherId + " (DBF 71167).");
            Ready(card);
            // Attached only to the card drawn by this Sigil; CostRules floors the resulting cost at 0 and the
            // enchantment persists in hand/deck after it is drawn.
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }

        private static void DrawAndDiscount(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // Generic.Draw returns the entity this effect actually drew: null on an empty deck (fatigue) and a burned
            // card when the hand is full, neither of which can be discounted.
            IPlayable drawn = Generic.Draw(controller);
            if (drawn != null && drawn.Zone == controller.HandZone)
                Generic.AddEnchantmentBlock(game, Cards.FromId(LightAsAFeatherId), (IPlayable)source, drawn);
        }

        // ---------------------------------------------------------------- REV_507 处理证据

        private static void ConfigureDisposeOfEvidence(Card card)
        {
            if (card.AssetId != 78117 || card.Id != DisposeOfEvidenceId || card.Name != "Dispose of Evidence"
                || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.RARE
                || card.Cost != 0 || (int)card.Set != 1691 || !card.Collectible
                || card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.ELITE] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card.Races.Count != 0
                || card.Text != "Give your hero +3 Attack this turn. Pick from 3 cards in your hand to shuffle into your deck.")
                throw new InvalidOperationException("Unexpected printed data for " + DisposeOfEvidenceId + " (DBF 78117).");
            Ready(card);
            // 处理证据 (REV_507e) is the one-turn +3 Attack enchantment on the hero. The hand pick reuses the shared
            // private hand selection (same recipe as 盗用身份/WON_103): up to three random real hand cards are offered to
            // their owner, and the chosen physical entity is shuffled into the deck as a fresh entry.
            card.Power = new Power
            {
                PowerTask = StateTaskList.Suspendable("wild/REV_507/v1",
                    new AddEnchantmentTask(DisposeOfEvidenceAttackId, EntityType.HERO),
                    new DiscoverThenContinueTask(DiscoverEntitySource.Hand),
                    new CustomTask(ShuffleChosenIntoDeck))
            };
        }

        private static void ConfigureDisposeOfEvidenceAttack(Card card)
        {
            if (card.AssetId != 78187 || card.Id != DisposeOfEvidenceAttackId || card.Name != "Dispose of Evidence"
                || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.DEMONHUNTER
                || card.Rarity != Rarity.INVALID || (int)card.Set != 1691 || card.Collectible
                || card.Races.Count != 0 || card.Text != "+3 Attack this turn."
                || card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                throw new InvalidOperationException("Unexpected printed data for " + DisposeOfEvidenceAttackId + " (DBF 78187).");
            Ready(card);
            card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true }
            };
        }

        private static void ShuffleChosenIntoDeck(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // The Discover resolve leaves the selected real hand entity in stack.Playables. A hand-to-deck move is a
            // fresh entry: handbuffs and other play-state wash off (Glide/MoveToDeck precedent), and a full deck sends
            // the card to the graveyard instead.
            IPlayable chosen = stack.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != controller.HandZone) return;
            IPlayable moved = controller.HandZone.Remove(chosen);
            moved.Reset();
            if (!Generic.ShuffleIntoDeck(controller, (IPlayable)source, moved))
                controller.GraveyardZone.Add(moved);
        }

        // ---------------------------------------------------------------- VAC_933 飞行员帕奇斯

        private static void ConfigurePatchesThePilot(Card card)
        {
            if (card.AssetId != 106620 || card.Id != PatchesThePilotId || card.Name != "Patches the Pilot"
                || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.LEGENDARY
                || card.Cost != 1 || card.ATK != 1 || card.Health != 1 || (int)card.Set != 1905 || !card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.BATTLECRY] != 1
                || card.Races.Count != 2 || !card.IsRace(Race.DEMON) || !card.IsRace(Race.PIRATE)
                || card.Text != "[x]<b>Battlecry:</b> Shuffle six\nParachutes into your deck\nthat summon a 1/1 Pirate\n_____with <b>Charge</b> when drawn.___")
                throw new InvalidOperationException("Unexpected printed data for " + PatchesThePilotId + " (DBF 106620).");
            Ready(card);
            // Six separate 降落伞 (VAC_933t) entities are shuffled into the controller's deck. Each copy is a
            // Casts-When-Drawn spell whose TopdeckTask summons 坠落的伊利达雷 (VAC_926t, the 1/1 Pirate with Charge
            // related to Parachute) and then draws its replacement card after the summon.
            card.Power = new Power
            {
                PowerTask = new AddCardTo(ParachuteId, EntityType.DECK, 6)
            };
        }

        private static void ConfigureParachute(Card card)
        {
            if (card.AssetId != 106621 || card.Id != ParachuteId || card.Name != "Parachute"
                || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER
                || card.Rarity != Rarity.INVALID || card.Cost != 1 || card.ATK != 1 || card.Health != 1
                || (int)card.Set != 1905 || card.Collectible || card[GameTag.ELITE] != 1
                || card[GameTag.CASTSWHENDRAWN] != 1 || card.Races.Count != 0
                || card.Text != "<b>Casts When Drawn</b>\nSummon a 1/1 Pirate with <b>Charge</b>.")
                throw new InvalidOperationException("Unexpected printed data for " + ParachuteId + " (DBF 106621).");
            Ready(card);
            // TopdeckTask runs only for a successful gameplay draw into the hand; overdraw never reaches it and the
            // burned Parachute therefore summons nothing. Draw.cs moves the card out of the hand before the task runs,
            // so it is not kept in hand, and ComplexTask.DrawAfter draws the replacement even when the board is full.
            card.Power = new Power
            {
                PowerTask = new SummonTask(FallingIllidariId),
                TopdeckTask = ComplexTask.DrawAfter(new SummonTask(FallingIllidariId))
            };
        }

        private static void ConfigureFallingIllidari(Card card)
        {
            if (card.AssetId != 107830 || card.Id != FallingIllidariId || card.Name != "Falling Illidari"
                || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER
                || card.Rarity != Rarity.INVALID || card.Cost != 1 || card.ATK != 1 || card.Health != 1
                || (int)card.Set != 1905 || card.Collectible || card[GameTag.ELITE] != 0
                || card.Races.Count != 1 || !card.IsRace(Race.PIRATE) || card[GameTag.CHARGE] != 1
                || card.Text != "<b>Charge</b>")
                throw new InvalidOperationException("Unexpected printed data for " + FallingIllidariId + " (DBF 107830).");
            Ready(card);
            card.Power = new Power();
        }

        // ---------------------------------------------------------------- SC_000 孵化池 / SC_010 跳虫

        private static void ConfigureSpawningPool(Card card)
        {
            if (card.AssetId != 112799 || card.Id != SpawningPoolId || card.Name != "Spawning Pool"
                || card.Type != CardType.LOCATION || card.Class != CardClass.INVALID || card.Rarity != Rarity.COMMON
                || card.Cost != 1 || card.Health != 2 || card[GameTag.DAMAGE] != 0 || (int)card.Set != 1935
                || !card.Collectible || card[GameTag.DEATHRATTLE] != 1 || card[GameTag.MULTIPLE_CLASSES] != 8453
                || card[ZergTag] != 1 || card[GameTag.ELITE] != 0 || card.Races.Count != 0
                || card.Text != "[x]Get a 1/1 Zergling.\n<b>Deathrattle:</b> Your Zerg\nminions have <b>Rush</b>\nthis turn.")
                throw new InvalidOperationException("Unexpected printed data for " + SpawningPoolId + " (DBF 112799).");
            Ready(card);
            // 1-durability left: the final activation retires the Location before its effect; Complete then processes
            // its Deathrattle through the normal location death path. Activation adds one base 跳虫 (SC_010) to hand:
            // the 1/1 Zergling is the collectible card itself, and a summoned Zergling's Battlecry does not trigger.
            card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = ComplexTask.Create(
                        new AddCardTo(ZerglingId, EntityType.HAND),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                },
                DeathrattleTask = new CustomTask(ApplyZergRush)
            };
        }

        private static void ConfigureZergRush(Card card)
        {
            if (card.AssetId != 112803 || card.Id != ZergRushId || card.Name != "Zerg Rush"
                || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.NEUTRAL
                || card.Rarity != Rarity.INVALID || (int)card.Set != 1935 || card.Collectible
                || card[GameTag.AURA] != 1 || card[GameTag.TAG_ONE_TURN_EFFECT] != 1 || card.Races.Count != 0
                || card.Text != "Your Zerg minions have <b>Rush</b> this turn.")
                throw new InvalidOperationException("Unexpected printed data for " + ZergRushId + " (DBF 112803).");
            Ready(card);
            // A one-turn player aura: every friendly Zerg minion on the board and every Zerg minion summoned later
            // this turn receives 虫族速推 (SC_000te2, Rush) until the controller's turn ends. Restless re-evaluates the
            // Zerg tag on aura updates, so a transformed minion loses Rush and a newly printed Zerg gains it.
            card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD, ZergRushGrantedId)
                {
                    Restless = true,
                    Condition = new SelfCondition(p => p is Minion && p.Card[ZergTag] != 0)
                }
            };
        }

        private static void ConfigureZergRushGranted(Card card)
        {
            if (card.AssetId != 113656 || card.Id != ZergRushGrantedId || card.Name != "Zerg Rush!"
                || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.NEUTRAL
                || card.Rarity != Rarity.INVALID || (int)card.Set != 1935 || card.Collectible
                || card.Races.Count != 0 || card.Text != "Granted <b>Rush</b> this turn from Spawning Pool."
                || card[GameTag.TAG_ONE_TURN_EFFECT] != 0)
                throw new InvalidOperationException("Unexpected printed data for " + ZergRushGrantedId + " (DBF 113656).");
            Ready(card);
            card.Power = new Power { Enchant = new Enchant(Effects.Rush) };
        }

        private static void ApplyZergRush(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // The player-scoped aura is removed with the other one-turn enchantments at the end of this turn.
            Generic.AddEnchantmentBlock(game, Cards.FromId(ZergRushId), (IPlayable)source, controller);
        }

        private static void ConfigureZergling(Card card)
        {
            if (card.AssetId != 112867 || card.Id != ZerglingId || card.Name != "Zergling"
                || card.Type != CardType.MINION || card.Class != CardClass.INVALID || card.Rarity != Rarity.RARE
                || card.Cost != 1 || card.ATK != 1 || card.Health != 1 || (int)card.Set != 1935
                || !card.Collectible || card[GameTag.BATTLECRY] != 1 || card[GameTag.MULTIPLE_CLASSES] != 8453
                || card[ZergTag] != 1 || card[GameTag.ELITE] != 0 || card.Races.Count != 0
                || card.Text != "<b>Battlecry:</b> Summon a\n1/1 Zergling.")
                throw new InvalidOperationException("Unexpected printed data for " + ZerglingId + " (DBF 112867).");
            Ready(card);
            // A fresh base Zergling enters play; being summoned rather than played, its Battlecry does not trigger,
            // so this cannot chain. Buffs on the played Zergling are not copied.
            card.Power = new Power
            {
                PowerTask = new SummonTask(ZerglingId)
            };
        }

        // ---------------------------------------------------------------- VAC_501 极限追逐者阿兰娜

        private static void ConfigureAranna(Card card)
        {
            if (card.AssetId != 105540 || card.Id != ArannaId || card.Name != "Aranna, Thrill Seeker"
                || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.LEGENDARY
                || card.Cost != 5 || card.ATK != 5 || card.Health != 6 || (int)card.Set != 1905 || !card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.TRIGGER_VISUAL] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card.Races.Count != 0
                || card.Text != "[x]<b>Priest Tourist</b>\nDamage your hero takes\non your turn is redirected\nto a random enemy.")
                throw new InvalidOperationException("Unexpected printed data for " + ArannaId + " (DBF 105540).");
            Ready(card);
            // The hero's PREDAMAGE event is the engine's pre-damage hook (the one Bolf Ramshield uses). It is raised only
            // when our hero would take damage; while it is our turn and Aranna is in play, the damage is dealt to one
            // random enemy character instead and the hero's event is zeroed so no health damage reaches the hero.
            // As with Bolf, the event carries the amount that would reach Health after Armor: Armor absorbs its share
            // first, and only the remainder is redirected. Damage to enemy minions takes whatever the enemy's own
            // prevention allows (Divine Shield, Immune); the source and fatigue flag are preserved on the redirected hit.
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.HERO,
                    Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller
                        && p.Game.CurrentEventData is { EventNumber: > 0 }),
                    SingleTask = new FuncNumberTask(RedirectHeroDamage)
                }
            };
        }

        private static int RedirectHeroDamage(IPlayable aranna)
        {
            Game game = aranna.Game;
            Controller controller = aranna.Controller;
            EventMetaData data = game.CurrentEventData;
            if (data == null || data.EventNumber <= 0 || game.CurrentPlayer != controller) return 0;
            Hero enemyHero = controller.Opponent.Hero;
            Minion[] minions = controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
            int heroCount = enemyHero != null && !enemyHero.IsDead ? 1 : 0;
            int total = heroCount + minions.Length;
            if (total == 0) return data.EventNumber;
            int pick = total == 1 ? 0 : game.Random.Next(total);
            if (total > 1) game.OnRandomHappened(true);
            ICharacter victim = pick < heroCount ? enemyHero : minions[pick - heroCount];
            int damage = data.EventNumber;
            IPlayable source = data.EventSource;
            bool fatigue = data.IsFatigue;
            data.EventNumber = 0;
            victim.TakeDamage(source, damage, combat: false, outgoingApplied: true, fatigue: fatigue);
            return 0;
        }

        private static void Ready(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
