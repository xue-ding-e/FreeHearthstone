using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>
    /// Hooks the engine rules consult for Wild card effects, so core files never have to name a Wild set class.
    /// Entries are set once from <see cref="WildModules.Apply"/>.
    /// </summary>
    internal static class WildEffectHooks
    {
        internal static Action<Spell, int> ChooseOneCast;
        /// <summary>True while the controller's spells hit Poisonous (Professor Slate, SCH_539).</summary>
        internal static Func<Controller, bool> PoisonousSpells;

        /// <summary>GDB_142 鏃犵晫绌哄畤: one card was actually drawn for <paramref name="Controller"/>.</summary>
        internal static Action<Controller> CardDrawn;
        internal static Action<Controller> BeforeOpeningHand;
        internal static Action<Controller, IPlayable> PlayFinished;
        internal static Action<Controller, int> HeroGainedAttack;
        internal static Action<IPlayable, Character, int> DamageDealt;
        internal static Func<Hero, bool> RedirectHeroDamage;
        internal static Func<Controller, IPlayable> SpellRepeatSource;

        /// <summary>GDB_142 鏃犵晫绌哄畤: <paramref name="Controller"/> committed a card play.</summary>
        internal static Action<Controller> CardPlayed;

        /// <summary>DMF Corrupt: a committed play of Played whose cost before payment was Cost; runs after the source left hand.</summary>
        internal static Action<Controller, IPlayable, int> CardPlayedWithCost;

        /// <summary>GDB_142 鏃犵晫绌哄畤: a committed play was voided (Counterspell) and is not counted as played.</summary>
        internal static Action<Controller> CardPlayVoided;

        /// <summary>GDB_142 鏃犵晫绌哄畤: <paramref name="IPlayable"/> was destroyed (battlefield death, weapon/location break, burn or off-board destruction).</summary>
        internal static Action<IPlayable> CardDestroyed;

        /// <summary>MAW_032 鏃犺鐨勮瘉浜? true while the controller's Secrets can't be revealed (triggered).</summary>
        internal static Func<Controller, bool> SecretsLocked;

        /// <summary>AV_113t9 Improved Ice Trap: a countered spell was already returned to its owner's hand instead of being
        /// retired. PlayCard.PlaySpell's countered-spell branch asks this hook after the counter was recorded; returning
        /// true clears the counter tag so the returned card is playable again and skips the graveyard retirement.</summary>
        internal static Func<Spell, bool> CounteredSpellReturnedToHand;

        /// <summary>A friendly Secret was revealed (triggered) and left play for <paramref name="Controller"/>. Raised
        /// once by MoveToGraveYard for REVEALED Secrets; listeners: TITANS TTN_088 Starstrung Bow (cost counter) and
        /// DMF_109 Sayge (friendly Secrets triggered this game counter).</summary>
        internal static Action<Controller> SecretRevealed;

        /// <summary>TITANS YOG_503 血肉诅咒 (Curse of Flesh): true while the payer's next-turn Curse of Flesh actor makes
        /// the in-hand minion card cost Health instead of Mana. Read by CostRules.Quote; the actor expires at the end of
        /// the payer's next turn.</summary>
        internal static Func<Controller, IPlayable, bool> CardCostsHealth;

        /// <summary>CS3_014 璧ょ孩鏁欏＋: a heal of <c>Heal</c> reached <c>Target</c>, which was missing <c>Missing</c> Health.</summary>
        internal static Action<IPlayable, ICharacter, int, int> Overheal;
        /// <summary>WON_090 Pebbly Page: true while the controller can't be Overloaded this turn.</summary>
        internal static Func<Controller, IPlayable, bool> OverloadBlocked;

        /// <summary>
        /// Whizbang's Workshop Miniaturize/Gigantify: a minion card was played (not summoned from a deck or graveyard).
        /// The batch adds the printed Mini/Gigantic token to its controller's hand.
        /// </summary>
        internal static Action<Minion> MinigameMinionPlayed;

        /// <summary>BAR_305/BAR_314/BAR_319/BAR_880/BAR_034/BAR_536/BAR_044/BAR_842/BAR_914/BAR_891 (Rank):
        /// <c>playable</c> entered its controller's hand; Rank cards upgrade in hand when the controller has 5/10 Mana.</summary>
        internal static Action<IPlayable> HandEntered;

        /// <summary>Rank: the controller's Mana Crystals changed (turn-start growth, ramp, or destruction); cards in
        /// hand re-check their Rank upgrade threshold.</summary>
        internal static Action<Controller> ManaCrystalsChanged;

        /// <summary>ISLAND_VACATION: a location activation completed for <c>controller</c> (LocationRules.Complete);
        /// VAC_956 XB-931 Housekeeper listens for "After you use a location".</summary>
        internal static Action<Controller, BoardObject> LocationUsed;
        /// <summary>Starship: hand-state refresh (Hellion -> Hellbat once its controller has launched a Starship this game).</summary>
        internal static Action<Controller> StarshipHandRefresh;

        /// <summary>
        /// Whizbang's Workshop Wind-Up cards: a Tradeable card finished a Trade and was shuffled into its owner's deck.
        /// The batch increments that card's printed upgrade counter (TAG_SCRIPT_DATA_NUM_1) while it waits in the deck.
        /// </summary>
        internal static Action<IPlayable> CardTraded;

        /// <summary>
        /// Whizbang's Workshop Owlonius (TOY_807): while the controller has an unsilenced Owlonius on the board, spells
        /// get their Spell Damage bonus doubled (SpellDamageRules.Bonus).
        /// </summary>
        internal static Func<Controller, bool> DoubleSpellDamageBonus;

        /// <summary>
        /// SPACE GDB_304 Saruun: "Fire Spell Damage +1" carried by friendly minions in play (the printed GDB_304e
        /// "Heat of Saruun" enchantment). SpellDamageRules.Bonus adds this only to Fire-school spells, after the
        /// generic Spell Damage bonus and its doublings.
        /// </summary>
        internal static Func<Controller, int> FireSpellDamageBonus;

        // Paid hand play, before any board entry, summon or Battlecry.
        internal static Func<Minion, bool> CounterMinion;

        /// <summary>TITANS Magnetic: <c>host</c> received a magnetic minion merged by <c>controller</c> (TTN_732
        /// Invent-o-matic listens for "Whenever you Magnetize a minion"). Raised by MagneticTask.Attach.</summary>
        internal static Action<Controller, Minion> Magnetized;

        /// <summary>ISLAND_VACATION: outgoing damage from <paramref name="source"/> that is about to hit
        /// <paramref name="target"/> (a minion), after CombatRules.Outgoing. Returns the resolved amount; VAC_936
        /// Octo-masseuse multiplies its damage to minions by eight here.</summary>
        internal static Func<IPlayable, Minion, int, int> DamageToMinion;

        /// <summary>TITANS Forge payoff: a controller's hand card finished Forging into <c>forged</c> (ForgeRules.Forge).
        /// TTN_729 Melted Maker listens for "After you Forge a card, get a copy of it".</summary>
        internal static Action<IPlayable> CardForged;

        internal static Func<Controller, IPlayable> FirstDraw;
        internal static Func<Game, bool> GoldenCards;

        /// <summary>Showdown in the Badlands Excavate: <c>controller</c> completed an Excavate that yielded the
        /// treasure <c>treasure</c> at rarity tier <c>tier</c> (0 Common .. 3 Legendary). WildExcavateBatch
        /// listens for Pile of Bones' delayed respawn (WW_324e) and Slagmaw's Dormant acceleration.</summary>
        internal static Action<Game, Controller, IEntity, int, IPlayable> Excavated;

        /// <summary>
        /// Whizbang's Workshop Spinel Spellstone (TOY_825): a controller actually gained this many Corpses. The batch
        /// advances the in-hand Spinel Spellstone's 5-Corpse upgrade counter and transforms it on completion.
        /// </summary>
        internal static Action<Controller, int> CorpsesGained;
        internal static Action<Controller> CorpsesSpent;

        /// <summary>Per-source minimum Cost floor contributed by wild cards (e.g. AV_119 To the Front!).</summary>
        internal static Func<Playable, int> CostFloor;
        internal static Func<Playable, int, int> HandCost;
        internal static Func<Controller, bool> SpellHeroLock;
        internal static Action<Controller> BeforeTurnDraw;
        internal static Action<Controller> TurnStarted;
        internal static Action<IPlayable, IPlayable> CopyPolarity;

        /// <summary>ISLAND_VACATION: whether <paramref name="source"/> is a spell that has been granted Lifesteal for
        /// this cast by a controller effect (VAC_919 Lifeguard's VAC_919e Protection); read by HealingRules.BeginDamage.</summary>
        internal static Func<IPlayable, bool> GrantedSpellLifesteal;

        /// <summary>ISLAND_VACATION: whether the current hero attack must not spend one point of weapon Durability
        /// (Attack.cs); VAC_932 Climbing Hook returns true while its controller controls a minion with 5+ Attack.</summary>
        internal static Func<Weapon, Hero, bool> PreventWeaponDurabilityLoss;

        /// <summary>YOP_008 Lightsteed: a resolved heal from Source reached Target.</summary>
        internal static Action<IPlayable, ICharacter> Healed;

        /// <summary>ISLAND_VACATION: whether a spell just drawn into the controller's hand should be cast automatically as
        /// Cast When Drawn (Draw.cs); VAC_443 Surfalopod's VAC_443e Ride the Wave consumes itself and returns true.</summary>
        internal static Func<Controller, Spell, bool> DrawnSpellAutoCast;
        internal static Func<Controller, bool> ConsumeDrawnSpellCharge;

        /// <summary>YOP_012 Deathwarden: an active Deathwarden suppresses every Deathrattle activation.</summary>
        internal static Func<Game, bool> DeathrattlesBlocked;

        /// <summary>SPACE tail: a minion was played from hand and its Battlecry resolved (FinishMinionPlay). GDB_448
        /// Murmur destroys Battlecry minions here; GDB_143e Shaffar's Beacon installs the granted Spellburst here.</summary>
        internal static Action<Minion> MinionPlayed;

        /// <summary>SPACE tail: a minion was summoned by Reborn (Game.ResolveReborns). GDB_469 Auchenai Death-Speaker
        /// listens for another friendly minion's Rebirth and summons a copy of it.</summary>
        internal static Action<Minion> MinionReborn;

        /// <summary>SPACE tail: GDB_873 Lucky Comet's GDB_873e actor. PlayCard calls this for a Combo minion played
        /// with Combo active; returning true consumes the actor and triggers the Combo task a second time.</summary>
        internal static Func<Minion, bool> DoubleCombo;

        /// <summary>SPACE final: a card entered or left its owner's hand (HandZone.Add / HandZone.Remove).
        /// GDB_118 Xor'toth's two Stars collide once when they become adjacent in hand.</summary>
        internal static Action<Controller> HandChanged;

        /// <summary>DMF_224 Expendable Performers: a minion entered the graveyard during death processing.</summary>
        internal static Action<Minion> MinionDied;

        /// <summary>SPACE last: the activation target kind of a location for <paramref name="controller"/> when it is
        /// not the static <c>LocationActivation.Target</c>. GDB_136t The Galaxy's Lens offers the targeting arrow only
        /// once it absorbed a spell that needs a target; an empty lens or an untargeted absorbed spell activates
        /// untargeted. Read by <c>LocationRules.CanActivate</c> and the controller's location option generation.
        /// Null means the card's own static LocationActivation.Target rule applies.</summary>
        internal static Func<Controller, IPlayable, LocationTargetKind?> LocationTargetKind;

        /// <summary>SPACE last: target validity for a dynamic location target (see <see cref="LocationTargetKind"/>):
        /// when non-null it replaces the card's static <c>LocationActivation.TargetCondition</c> for this activation.
        /// GDB_136t The Galaxy's Lens accepts exactly the targets its absorbed spell could target when cast.</summary>
        internal static Func<Controller, IPlayable, IPlayable, bool?> LocationTargetAllowed;
    }

    /// <summary>
    /// Wild cards scripted for content outside the Standard metas, such as Dungeon Run loot. They register as effect modules
    /// only: unlike <see cref="StandardCardAttribute"/> cards they are not recorded in <see cref="StandardSets"/>, so they stay
    /// out of the Standard stress decks and the AI's card frequency tables, which model what Standard opponents hold.
    /// </summary>
    internal static class WildModules
    {
        // DH has no V1 entry. This is the implemented Demon Hunter class roster used to build the dynamic Wild DH
        // pool (Cards.Wild[DEMONHUNTER]); Black Temple and Scholomance DH cards keep their separate generation pools.
        private static readonly HashSet<string> LegacyDemonHunter = new HashSet<string>(StringComparer.Ordinal)
        {
            "AV_118", "AV_261", "AV_265", "AV_269", "BAR_325", "BAR_326", "BAR_327", "BAR_328",
            "BAR_329", "BAR_330", "BAR_333", "BE_230", "BE_262", "BE_264", "BE_265", "BE_564",
            "BE_565", "BE_566", "BE_771", "BE_873", "BE_877", "BT_173", "BT_175", "BT_187",
            "BT_427", "BT_429", "BT_430", "BT_490", "BT_601", "BT_753", "BT_814", "BT_937",
            "CATA_151", "CATA_525", "CATA_526", "CATA_527", "CATA_528", "CATA_529", "CATA_530", "CATA_533",
            "CATA_697", "CATA_699", "CORE_BT_035", "CORE_BT_187", "CORE_BT_321", "CORE_BT_351", "CORE_BT_416", "CORE_BT_480",
            "CORE_BT_491", "CORE_BT_493", "CORE_BT_510", "CORE_BT_801", "CORE_BT_921", "CORE_CATA_001", "CORE_TTN_843", "CORE_TTN_866",
            "CORE_WC_701", "CORE_YOP_001", "CS3_020", "DINO_136", "DINO_137", "DINO_138", "EDR_421", "EDR_493",
            "EDR_820", "EDR_840", "EDR_841", "EDR_842", "EDR_882", "EDR_890", "EDR_891", "EDR_892",
            "END_006", "FIR_902", "FIR_904", "FIR_952", "JAIL_206", "JAIL_719", "JAIL_721", "JAIL_730",
            "JAIL_732", "JAIL_733", "JAIL_734", "JAIL_890", "JAIL_891", "JAIL_892", "JAIL_EVENT_101", "SCH_357",
            "SCH_600", "TIME_020", "TIME_021", "TIME_022", "TIME_441", "TIME_442", "TIME_443", "TIME_444",
            "TIME_446", "TIME_448", "TIME_449", "TLC_630", "TLC_631", "TLC_633", "TLC_833", "TLC_840",
            "TLC_841", "TLC_900", "TLC_901", "TLC_902", "TLC_903", "TSC_219",
        };

        internal static bool IsLegacyDemonHunter(string id) => LegacyDemonHunter.Contains(id);

        // Both abilities contest the same paid play. Consume only the earliest
        // surviving counter, before the minion can affect play or quest counters.
        private static bool CounterMinion(Minion played)
        {
            var secret = CompleteRevendreth.MinionCounter(played);
            var actor = Sets.Wild.WildSunkenCompletion.MinionCounter(played);
            if (actor != null && (secret == null || actor.OrderOfPlay < secret.OrderOfPlay))
                actor.Remove();
            else if (secret != null)
            {
                secret.Power.PowerTask.Process(played.Game, secret.Controller, secret, played, new TaskStack());
                played.Game.DeathProcessingAndAuraUpdate();
            }
            else return false;
            return true;
        }

        /// <summary>Snapshot continuation recipes owned by Wild modules (DEEP_001's two Discover continuations and VAC_959 Griftah's).</summary>
        internal static void RegisterContinuations(Action<object, string> visit)
        {
            // The old Discover listener is no longer reachable through the live definition.
            visit(WildBattlecryUpdates.ForReplay(Cards.FromId("ULD_309")), "card/ULD_309/v1");
            Sets.Wild.WildWestTailBatch.RegisterContinuations(visit);
            Sets.Wild.WildIslandTailBatch.RegisterContinuations(visit);
        }

        // These Prime Deathrattles supply their own SpawnToDeckSpell for the matching token.
        internal static bool HasDeckSpawnDeathrattle(string source, Card generated) =>
            (source is "BT_019" or "BT_028" or "BT_109" or "BT_123"
                or "BT_136" or "BT_197" or "BT_210" or "BT_309" or "BT_713")
            && generated.IsSameCardAs(Cards.FromId(source + "t"));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            WildBattlecryUpdates.Apply(register);
            Sets.Wild.UldQuests.Apply(register);
            Sets.Wild.UldNeutralCards.Apply(register);
            Sets.Wild.UldHunterCards.Apply(register);
            Sets.Wild.UldWarriorCards.Apply(register);
            Sets.Wild.UldPaladinCards.Apply(register);
            Sets.Wild.UldPriestCards.Apply(register);
            Sets.Wild.UldDruidCards.Apply(register);
            Sets.Wild.UldShamanCards.Apply(register);
            Sets.Wild.UldMageCards.Apply(register);
            Sets.Wild.UldRogueCards.Apply(register);
            Sets.Wild.UldWarlockCards.Apply(register);
            Sets.Wild.UldNeutralSpecialCards.Apply(register);
            Sets.Wild.UldNeutralMoreCards.Apply(register);
            register(Sets.ZephrysTheGreat.DbfId, "ULD_003", Sets.ZephrysTheGreat.Configure);
            Sets.Wild.WildEtcBandManager.Apply(register);
            // Zilliax Deluxe 3000 (TOY_330): eight build-a-deck Modules, eight cosmetic Art Pieces and the combined card.
            Sets.Wild.WildZilliaxModules.Apply(register);
            // DAL_729 Madame Lazul - Battlecry: Discover a copy of a card in your opponent's hand.
            // The shared enemy-hand Discover binds each offer to the real hand entity, so the delivered copy keeps its
            // buffs and cost reductions instead of projecting to a base Card definition.
            register(52715, "DAL_729", card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/DAL_729/v2",
                        new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand, DiscoverEntityAction.CopyToHand,
                            markDiscover: true))
                };
            });
            Tasks.SpecificTask.ExtraUpgradedHeroPowers["HERO_10bp"] = "HERO_10bp2";
            Tasks.SpecificTask.ExtraUpgradedHeroPowers["HERO_11bp"] = "HERO_11bp2";
            Sets.Wild.WildDemonHunterCards.Apply(register);
            Sets.Wild.PathOfArthasCards.Apply(register);
            Sets.Wild.WildDeathKnightCards.Apply(register);
            Sets.Wild.ScholomancePaladinCards.Apply(register);
            Sets.Wild.ScholomanceNeutralBCards.Apply(register);
            Sets.Wild.WildModernIconsCards.Apply(register);
            Sets.Wild.WildWeaponPackage.Apply(register);
            Sets.Wild.WildWarriorWeapons.Apply(register);
            Sets.Wild.WildConstructed.Apply(register);
            Sets.Wild.WildWarriorArmorSpells.Apply(register);
            Sets.Wild.WildDruidDrawBatch.Apply(register);
            Sets.Wild.WildDruidGiftBatch.Apply(register);
            Sets.Wild.SmotheringStarfish.Apply(register);
            Sets.Wild.WildEventCards.Apply(register);
            Sets.Wild.WildShadowCards.Apply(register);
            Sets.Wild.WildDiscardCards.Apply(register);
            Sets.Wild.WildValeeraGift.Apply(register);
            Sets.Wild.BlackTemple.BlackTempleCards.Apply(register);
            Sets.Wild.Dragons.DragonsModules.Apply(register);
            Sets.Wild.WildQuickWinsCards.Apply(register);
            Sets.Wild.WildStormwindSpecial.Apply(register);
            // Gift cards family (GIFT_02..GIFT_12; GIFT_09 is handled by its own module).
            Sets.Wild.GiftCards.Apply(register);
            Sets.Wild.ScholomanceSpellburstPilot.Apply(register);
            Sets.Wild.ScholomanceSpellburst.Apply(register);
            Sets.Wild.ScholomanceDemonHunterCards.Apply(register);
            Sets.Wild.ScholomanceMagePriestCards.Apply(register);
            Sets.Wild.ScholomanceNeutralACards.Apply(register);
            Sets.Wild.ScholomanceRogueWarlockCards.Apply(register);
            Sets.Wild.ScholomanceDruidShaman.Apply(register);
            Sets.Wild.ScholomanceHunterWarrior.Apply(register);
            // Poisonous spells: Professor Slate's on-board aura plus TSC_946e Urchin Spines' one-turn controller actor.
            WildEffectHooks.PoisonousSpells = controller =>
                Sets.Wild.ScholomanceHunterWarrior.HasPoisonousSpells(controller) ||
                controller.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_946e") == true;
            Sets.Wild.WildWarriorSupport.Apply(register);
            Sets.Wild.WildWarriorMidBatch.Apply(register);
            Sets.Wild.WildPaladinSupportBatch.Apply(register);
            Sets.Wild.WildPaladinLibramBatch.Apply(register);
            Sets.Wild.WildRogueBatch.Apply(register);
            Sets.Wild.WildDemonHunterTokenBatch.Apply(register);
            // Quickdraw play rule and Wild West batch: 鎸佹灙瑕佹専 (WW_411) plus the other-class Quickdraw cards its
            // Discover pool draws from (WW_325, WW_365 + WW_365e, WW_377, WW_403, WW_823).
            Sets.Wild.WildQuickdrawBatch.Apply(register);
            // Whizbang's Workshop batch: Miniaturize/Gigantify token rule plus the first Whizbang cards.
            Sets.Wild.WildWhizbangBatch.Apply(register);
            Sets.Wild.WildDemonHunterQuestline.Apply(register);
            // Count actual successful draws for GDB_142 (and refresh SW_037's adaptive cost).
            WildEffectHooks.CardDrawn = controller =>
            {
                Sets.Wild.WildWarriorSupport.OnCardDrawn(controller);
                Sets.Wild.WildWarriorMidBatch.OnCardDrawn(controller);
                Sets.Wild.WildDemonHunterQuestline.OnCardDrawn(controller);
                Sets.Wild.WildLegacyBatch.OnCardDrawn(controller);
                Sets.Wild.WildBarrensBatch.OnCardDrawn(controller);
            };
            // Both support batches count committed card plays: GDB_142 counts every card, TID_077 (鍏夐硱) counts Paladin cards.
            WildEffectHooks.CardPlayed = c =>
            {
                Sets.Wild.WildWarriorSupport.OnCardPlayed(c);
                Sets.Wild.WildPaladinSupportBatch.OnCardPlayed(c);
            };
            // Darkmoon Faire Corrupt hand rule: played card, its pre-payment cost and the post-removal hand snapshot.
            WildEffectHooks.CardPlayedWithCost = Sets.Wild.WildDarkmoonBatch.OnCardPlayedWithCost;
            WildEffectHooks.CardPlayedWithCost += Sets.Wild.WildStormwindCompletion.PlayStarted;
            WildEffectHooks.CardPlayVoided = c =>
            {
                Sets.Wild.WildWarriorSupport.OnCardPlayVoided(c);
                Sets.Wild.WildPaladinSupportBatch.OnCardPlayVoided(c);
            };
            WildEffectHooks.CardDestroyed = Sets.Wild.WildWarriorSupport.OnCardDestroyed;
            WildEffectHooks.SecretsLocked = Sets.Wild.WildWarriorSupport.SecretsLocked;
            WildEffectHooks.OverloadBlocked = (controller, source) =>
                Sets.Wild.CompleteMoon.SkipOptionalOverload(source)
                || controller.AppliedEnchantments?.Any(e => e.Card.Id == "WON_090e") == true
                || Sets.Wild.WildWestBatch.OverloadBlocked(source);
            Sets.Wild.WildPriestSupportBatch.Apply(register);
            Sets.Wild.WildPriestControlBatch.Apply(register);
            // Madness at the Darkmoon Faire batch: self-contained DMF/YOP scripts built on shared engine rules.
            Sets.Wild.WildDarkmoonBatch.Apply(register);
            Sets.Wild.WildRevendrethBatch.Apply(register);
            Sets.Wild.WildLegacyBatch.Apply(register);
            // Forged in the Barrens batch: the shared Frenzy rule plus Battlecry / Deathrattle / spell / aura /
            // Watch Post / Sigil scripts. Registered as Wild effect modules and kept out of legacy random pools.
            Sets.Wild.WildBarrensBatch.Apply(register);
            // Overheal listeners: CS3_014 Crimson Clergy (legacy batch), the Festival of Legends Overheal cards
            // ETC_334 Heartbreaker Hedanis, ETC_339 Heartthrob and JAM_024 Ambient Lightspawn (battle batch), and
            // the WILD_WEST Overheal cards (round-8 wildwest batch).
            WildEffectHooks.Overheal = (source, target, heal, missing) =>
            {
                ConstructedPrintings.EarlyOverheal(target);
                Sets.Wild.WildLegacyBatch.OnOverheal(source, target, heal, missing);
                Sets.Wild.WildBattleBatch.OnOverheal(source, target, heal, missing);
                Sets.Wild.WildWestBatch.OnOverheal(source, target, heal, missing);
            };
            // Rank: upgrade Rank 1/2 cards in hand when they enter hand or the controller's Mana Crystals reach 5/10.
            // Special tail: BE_EVENT_104's "while holding this" window restarts on every hand entry.
            WildEffectHooks.HandEntered = playable =>
            {
                Sets.Wild.WildBarrensBatch.OnHandEntered(playable);
                Sets.Wild.WildSpecialTailBatch.OnHandEntered(playable);
                Sets.Wild.CompleteMusic.OnHandEntered(playable);
            };
            WildEffectHooks.ManaCrystalsChanged = Sets.Wild.WildBarrensBatch.OnManaCrystalsChanged;
            Sets.Wild.WildShortTailBatch.Apply(register);
            // The Sunken City batch: collectible TSC/TID cards missing executable scripts, with their tokens/enchantments.
            Sets.Wild.WildSunkenBatch.Apply(register);
            // The Great Dark Beyond batch: collectible SPACE cards (Starship Pieces, Draenei, spells and triggers)
            // built on existing shared primitives; kept out of legacy random pools.
            Sets.Wild.WildSpaceBatch.Apply(register);
            // Starship: Paladin's Ultra-Capacitor (SC_405) and Hellion/Hellbat (SC_412/SC_412t), the class Starship
            // tokens and the Starship Piece assembly scripts for the pieces registered above.
            Sets.Wild.WildStarshipPaladin.Apply(register);
            // Starship expansion: launch cost discounts (SC_401/404/407/411), launch-trigger Pieces (SC_406/409/GDB_466),
            // Starport/Lift Off tokens (SC_403/410 + SC_403a-f/t), transform-in-hand Siege Tank/Thor (SC_413/413t,
            // SC_414/414t), Ghost, Exarch Othaar, Starship Schematic, Star Vulpera, Sha'tari Cloakfield and Specimen Claw.
            Sets.Wild.WildStarshipSpaces.Apply(register);
            WildEffectHooks.StarshipHandRefresh = Sets.Wild.WildStarshipPaladin.RefreshHand;
            // SPACE package: Kerrigan/Artanis hero cards and their hero powers, Hive Queen/Larva, Creep Tumor, Warp Gate,
            // Hallucination, Shield Battery, and the remaining GDB Space cards (Discover/Rangari Scout, Parallax Cannon,
            // Exarch Naielle, Gravity Lapse, Talgath, Saruun, Healthstone, Archimonde, Foreboding Flame, Triangulate,
            // K'ara). Kept out of the frozen legacy random pools; tokens/enchantments stay non-collectible.
            Sets.Wild.WildSpacePackage.Apply(register);
            WildEffectHooks.FireSpellDamageBonus = c => Sets.Wild.WildSpacePackage.FireSpellDamageBonus(c)
                + Sets.Wild.WildSunkenCompletion.FireBonus(c);
            WildEffectHooks.CounterMinion = CounterMinion;
            // SPACE tail batch: the remaining GDB cards (Airlock Breach, Lumia, Nebula, Final Frontier, Astral Phaser,
            // Gorm, Murmur, Lucky Comet, Doommaiden, Shaffar, Auchenai Death-Speaker, Eldritch Being) and their actors.
            Sets.Wild.WildSpaceTailBatch.Apply(register);
            WildEffectHooks.MinionPlayed = Sets.Wild.WildSpaceTailBatch.OnMinionPlayed;
            WildEffectHooks.MinionReborn = Sets.Wild.WildSpaceTailBatch.OnMinionReborn;
            WildEffectHooks.DoubleCombo = Sets.Wild.WildSpaceTailBatch.DoubleCombo;
            // SPACE final batch: Starlight Reactor recast, Celestial Aura, Moldara Spores, Xor'toth Stars, Pocket Dimension,
            // Exarch Hataaru and The Exodar with its Protocols.
            Sets.Wild.WildSpaceFinalBatch.Apply(register);
            WildEffectHooks.HandChanged = Sets.Wild.WildSpaceFinalBatch.OnHandChanged;
            // SPACE last batch: GDB_447 Farseer Nobundo opening GDB_136t The Galaxy's Lens (Spellburst absorb, then
            // Cast {0} location activation) and SC_013 Grunty (four random Murlocs, then player-chosen forced attacks).
            Sets.Wild.WildSpaceLastBatch.Apply(register);
            WildEffectHooks.LocationTargetKind = Sets.Wild.WildSpaceLastBatch.LensTargetKind;
            WildEffectHooks.LocationTargetAllowed = Sets.Wild.WildSpaceLastBatch.LensTargetAllowed;
            // Fractured in Alterac Valley + Onyxia's Lair batch: timed objectives, Freeze/Honorable-Kill-free
            // Battlecry / Deathrattle / spell scripts and the Alterac printings of Core reprints.
            Sets.Wild.WildAlteracBatch.Apply(register);
            Sets.Wild.WildAlteracBatch2.Apply(register);
            Sets.Wild.WildAlteracBatch3.Apply(register);
            Sets.Wild.WildAlteracBatch4.Apply(register);
            Sets.Wild.WildAlteracBatch5.Apply(register);
            Sets.Wild.WildAlteracBatch6.Apply(register);
            Sets.Wild.WildAlteracBatch7.Apply(register);
            Sets.Wild.WildAlteracBatch8.Apply(register);
            // Cost floor (AV_119 To the Front!).
            WildEffectHooks.CostFloor = Sets.Wild.WildAlteracBatch5.CostFloor;
            Sets.Wild.WildWondersBatch.Apply(register);
            // WON_143 姘告亽铻嶅悎鎬?(Infinite Amalgam): the last WONDERS gap, all five keyword listeners on the shared
            // Inspire/Frenzy/Spellburst/Overkill rules plus the exact-lethal Honorable Kill listener.
            Sets.Wild.WildEventTailBatch.Apply(register);
            Sets.Wild.WildSampleTailBBatch.Apply(register);
            Sets.Wild.WildSampleTailA.Apply(register);
            Sets.Wild.WildSampleTailC.Apply(register);
            Sets.Wild.WildTitanBatch.Apply(register);
            // TITANS remaining ten Titans: all three abilities each for Khaz'goroth, Norgannon, Golganneth, Aggramar,
            // V-07-TR-0N Prime, Sargeras, Amitus, The Primus, Argus and Yogg-Saron, with their ability tokens and the
            // printed actors not owned by TitanographerOsk / WildForgeBlockedBatch.
            Sets.Wild.WildTitanAbilitiesBatch.Apply(register);
            // March of the Lich King batch: remaining RLK / NX2 cards built on Undead, Reborn, Manathirst and the
            // existing damage / Deathrattle / adaptive-cost primitives. Kept out of legacy random pools.
            Sets.Wild.WildRlkBatch.Apply(register);
            // United in Stormwind batch: Battlecry / Deathrattle / spell / trigger / aura scripts on shared primitives.
            Sets.Wild.WildStormwindBatch.Apply(register);
            // TITANS Sparkbot batch: TTN_860 drone dismantler, TTN_719 scrap recycling and the eight Magnetic sparkbot tokens.
            Sets.Wild.WildSparkbotBatch.Apply(register);
            // TITANS remaining-collectible batch: Battlecry / Deathrattle / spell / attack and summon triggers plus the
            // Yogg-Saron mini-set cards, built on shared primitives; kept out of legacy random pools.
            Sets.Wild.WildTitansBatch.Apply(register);
            // TITANS second collectible batch: draw/attack/summon/turn triggers, cost rules, Discover recipes, the
            // Summoned-When-Drawn giant token and the remaining non-Forge Yogg-Saron mini-set cards.
            Sets.Wild.WildTitansBatchB.Apply(register);
            // Forge tail batch: remaining collectible TITANS / Showdown in the Badlands Forge cards, their forged
            // tokens and printed support enchantments/summon tokens, on the shared ForgeRules/ForgeCardTask transform.
            Sets.Wild.WildForgeTailBatch.Apply(register);
            // TITANS third collectible batch: Choose One pairs, Earthen/Treant token synergy, resurrect, fatigue,
            // Secrets, Temporary copies, next-spell Spell Damage, Smelt and Runes of Darkness.
            Sets.Wild.WildTitansBatchC.Apply(register);
            // Last Forge gap batch: the five remaining collectible Forge cards with real scripts (DEEP_027 Choose One
            // discard/crystal, TTN_490 spell discard + buffed Imps, TTN_302 Discover-and-cast Secrets, TTN_430 deck
            // copy Discover, TTN_855t class resurrections set to 2/2), their forged tokens and printed support cards.
            Sets.Wild.WildForgeBlockedBatch.Apply(register);
            // Final Forge batch: the last two collectible Forge cards (YOG_525 Muscle-o-Tron with its YOG_525e/YOG_525e1
            // hand-buff actors; TTN_951 Embrace of Nature) and their forged tokens, on the shared ForgeRules transform.
            Sets.Wild.WildForgeLastBatch.Apply(register);
            // TITANS fourth collectible batch: draw scaling, Choose One combination, history cost, excess damage,
            // Magnetic cards/merge actors, deck Discover, hand locks, a location and remaining Yogg mini-set cards.
            Sets.Wild.WildTitansBatchD.Apply(register);
            // TITANS fifth collectible batch: next-turn/timed hand cost auras, Hodir's next-three-minions rule,
            // Forge payoff, 8/8 transform copy, random split damage, Astral
            // Automaton scaling, random Magnetic Mechs, Chill-o-matic and Yogg mini-set Void Scripture/Kvaldir.
            Sets.Wild.WildTitansBatchE.Apply(register);
            // TITANS sixth collectible batch (disjoint from E): Beast-host/Absorbent Parasite, Cleave Furious Furnace,
            // chained Mecha-Leaper Deathrattle, X-21 Repairbot, history draw/summon, Discovery of Magic, Tar Slick
            // and Lightning Reflexes.
            Sets.Wild.WildTitansBatchF.Apply(register);
            // TITANS seventh collectible batch: the complete Death Knight Plague package (TTN_450/454/455/459/736/850),
            // the three Casts-When-Drawn Plague spells (TTN_450t/t2/t3) and the official enchantments TTN_450e/450e2/850e1.
            // Shared shuffle/draw/destroy/cost rules live in Actions/PlagueRules.cs.
            Sets.Wild.WildTitansBatchG.Apply(register);
            // TITANS eighth collectible batch: the two in-hand Seedling spells TTN_950 Forest Seedlings / TTN_930 Frost
            // Lotus Seedling, their grown forms TTN_950t3 / TTN_930t and the 1/1 Sapling token, on HandProgressRules.
            Sets.Wild.WildTitansBatchH.Apply(register);
            // TITANS final collectible batch: the last twenty TITANS / Yogg-Saron mini-set gaps (TTN_480/482/484/485/
            // 954/754/088/920/845/842/840/090/727/330, YOG_503) with their official tokens and enchantments, on shared
            // primitives plus small shared hooks (DrawnSpellAutoCast chaining, SecretRevealed, CardCostsHealth, preferred
            // random-spell target).
            Sets.Wild.WildTitansFinalBatch.Apply(register);
            // TITANS last-gap batch: 混乱吞噬 TTN_932 (Chaotic Consumption: friendly play target destroyed first, then
            // the enemy target chosen through the shared TARGET selector; TTN_932e Shattered actor), 观察者 TTN_717
            // (Algalon the Observer: Battlecry replaces the hero power with its Vision TTN_717t; Keep on Top! /
            // Put on Bottom! choice cards TTN_717t2/t3 and the legacy TTN_717t1) and 电流导联 YOG_522 (Conductivity:
            // the next spell this turn also casts on the target's adjacent minions; YOG_522e Conductive actor,
            // Actions/ConductivityRules.cs). Kept out of legacy random pools.
            Sets.Wild.WildTitansLastBatch.Apply(register);
            // Perils in Paradise (ISLAND_VACATION) batch: VAC_/WORK_ collectible scripts with their tokens/enchantments.
            Sets.Wild.WildIslandBatch.Apply(register);
            // Perils in Paradise tail batch: the remaining executable VAC_/WORK_ gaps on shared primitives
            // (Under the Sea, Sleep Under the Stars, Number Cruncher, Soul Searching, Trust Fall, Marin the Manager)
            // with their tokens and enchantments. Kept out of the frozen legacy random pools.
            Sets.Wild.WildIslandTailBatch.Apply(register);
            // Showdown in the Badlands (WILD_WEST) batch: remaining collectible WW/DEEP cards on shared primitives
            // plus the Quickdraw hand-entry rule.
            Sets.Wild.WildWestBatch.Apply(register);
            // Showdown in the Badlands second batch: remaining non-Excavate collectible gaps (Elemental streak package,
            // Skeleton Cow, Trogg Gemtosser Finale, Fel Fissure Sigil echo, Tae'thelan cost aura, Blindeye Sharpshooter
            // alternating triggers and Snake Eyes dice Discover) with their tokens/enchantment.
            Sets.Wild.WildWestBatch2.Apply(register);
            // Showdown in the Badlands Excavate: shared tier/class treasure tables (ExcavateRules) and the remaining
            // Excavate collectibles, their 26 treasure tokens and enchantments.
            Sets.Wild.WildExcavateBatch.Apply(register);
            // Showdown in the Badlands tail: the last non-Excavate collectibles (Prosthetic Hand's Magnetic+Reborn merge,
            // Deputization Aura's left-most timed Aura, Howdyfin's hand-count Murlocs, Spirit of the Badlands' permanent
            // Mirage, Mes'Adune's Elemental split, Shadestone Skulker's borrowed weapon and Mismatched Fossils' stat swap).
            Sets.Wild.WildWestTailBatch.Apply(register);
            // Showdown in the Badlands final pair: 误炸 (WW_348, Misfire: Quickdraw multi-target selection / random
            // 3-2-1 hits) and 枪手库尔特鲁斯 (WW_401, Gunslinger Kurtrus: Highlander six-shot damage to minions in the
            // opponent's hand, with hand-card damage persistence and hand removal). Kept out of legacy random pools.
            Sets.Wild.WildWestLastBatch.Apply(register);
            // Festival of Legends / Battle of the Bands batch: ETC_/JAM_ Battlecry / Deathrattle / spell / Finale /
            // Combo / Overload / Cleave / adaptive-cost scripts. Kept out of legacy random pools.
            Sets.Wild.WildBattleBatch.Apply(register);
            WildEffectHooks.LocationUsed = Sets.Wild.WildIslandBatch.OnLocationUsed;
            WildEffectHooks.Magnetized = Sets.Wild.WildTitansBatchD.OnMagnetized;
            // Chain TTN_726 Tar Slick's global minion damage doubling after Octo-masseuse's source multiplier, then the
            // SPACE package's per-minion "takes double damage" rules (SC_757e Hallucination copy, GDB_472 Talgath's
            // undamaged enemy minions).
            WildEffectHooks.DamageToMinion = (source, target, damage) =>
                Sets.Wild.WildSpacePackage.ModifyDamageToMinion(source, target,
                    Sets.Wild.WildTitanAbilitiesBatch.ModifyDamageToMinion(
                        Sets.Wild.WildTitansBatchF.ModifyDamageToMinion(
                            Sets.Wild.WildIslandBatch.ModifyDamageToMinion(source, target, damage), target), target));
            // Chain the existing Miniaturize/Gigantify play notification so TTN_752 Hodir still lets WildWhizbangBatch run.
            var minigamePlayed = WildEffectHooks.MinigameMinionPlayed;
            WildEffectHooks.MinigameMinionPlayed = minion =>
            {
                minigamePlayed?.Invoke(minion);
                Sets.Wild.WildTitansBatchE.OnMinionPlayed(minion);
            };
            WildEffectHooks.CardForged = Sets.Wild.WildTitansBatchE.OnCardForged;
            WildEffectHooks.CardForged += Sets.Wild.WildTitansForge.RecordForge;
            WildEffectHooks.FirstDraw = Sets.Wild.WildTitansAnomalies.AffordableDraw;
            WildEffectHooks.GoldenCards = Sets.Wild.WildTitansAnomalies.GoldenCards;
            WildEffectHooks.GrantedSpellLifesteal = Sets.Wild.WildIslandBatch.HasGrantedSpellLifesteal;
            WildEffectHooks.PreventWeaponDurabilityLoss = Sets.Wild.WildIslandBatch.PreventWeaponDurabilityLoss;
            WildEffectHooks.Healed = Sets.Wild.WildDarkmoonBatch.OnHealed;
            // TITANS TTN_845 符文装饰 (Runic Adornment) chains its own Cast-When-Drawn enchantment check after the
            // existing VAC_443 Surfalopod Ride the Wave hook.
            WildEffectHooks.DrawnSpellAutoCast = (controller, spell) =>
                Sets.Wild.WildIslandBatch.TryAutoCastDrawnSpell(controller, spell)
                || Sets.Wild.WildTitansFinalBatch.TryAutoCastDrawnSpell(controller, spell);
            // Both listeners share the single MoveToGraveYard-raised SecretRevealed notification (DMF_109 Sayge and
            // TTN_088 Starstrung Bow); chain them instead of overwriting.
            Action<Controller> secretRevealed = Sets.Wild.WildDarkmoonBatch.OnSecretRevealed;
            secretRevealed += Sets.Wild.WildTitansFinalBatch.OnSecretRevealed;
            WildEffectHooks.SecretRevealed = secretRevealed;
            WildEffectHooks.CardCostsHealth = Sets.Wild.WildTitansFinalBatch.CostsHealth;
            // TITANS TTN_920 Mimiron, the Mastermind is itself a Mech: the PlayMinion sequence validates existing
            // AFTER_PLAY_MINION listeners before the played minion enters play, so a Mimiron's own trigger is not
            // validated for its own play. Chain the shared after-Battlecry played-minion notification so Mimiron gets
            // its gadget for playing itself too; later friendly Mechs still use the AFTER_PLAY_MINION trigger.
            var minionPlayed = WildEffectHooks.MinionPlayed;
            WildEffectHooks.MinionPlayed = minion =>
            {
                minionPlayed?.Invoke(minion);
                Sets.Wild.WildTitansFinalBatch.OnMinionPlayed(minion);
            };
            WildEffectHooks.DeathrattlesBlocked = Sets.Wild.WildDarkmoonBatch.DeathrattlesBlocked;
            // Special tail: BE_EVENT_104 (First Corrupted), its two missing CORRUPTED pool members DMF_105t /
            // SCH_199t26t, and BG31_BOB Bob the Bartender with its four printed Battlegrounds technique tokens.
            Sets.Wild.WildSpecialTailBatch.Apply(register);
            WildEffectHooks.MinionDied = Sets.Wild.WildDarkmoonBatch.OnMinionDied;
            WildEffectHooks.MinionDied += Sets.Wild.WildStormwindCompletion.FriendlyDeath;
            // Last HERO-type collectible gaps: AV_258 Bru'kan of the Elements (+ its Invocation hero powers and
            // choice cards), AV_207 Xyrella, the Devout (+ Holy Touch / Void Spike), TOY_829 The Headless Horseman
            // (+ Horseman's Head, with-head hero token and both Pulsing Pumpkins hero powers), AV_113 Beaststalker
            // Tavish (+ Summon Pet and the Improved Secrets he discovers and casts).
            Sets.Wild.WildHeroesLastBatch.Apply(register);
            WildEffectHooks.CounteredSpellReturnedToHand = Sets.Wild.WildHeroesLastBatch.CounteredSpellReturnedToHand;
        }
    }
}
