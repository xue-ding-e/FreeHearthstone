using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DalaranHeist;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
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
    /// The last four HERO-type collectible gaps (official data: facts/violet-hold-2026-09.json overlay, build
    /// 37.0.0.254477, and the zhCN-258741 rows for names/text):
    ///  - AV_258 元素使者布鲁坎 Bru'kan of the Elements (8-mana 30-Health 5-Armor Shaman Legendary hero): Battlecry:
    ///    Call upon the power of two Elements! The controller chooses two different invocations out of the four official
    ///    invocation tokens (AV_258t Earth, AV_258t2 Water, AV_258t3 Fire, AV_258t4 Lightning) and resolves each
    ///    immediately; the hero power is then replaced by one of the two remaining Invocation hero powers at random.
    ///    The installed power swaps randomly to a different Invocation hero power at the end of each of its owner's
    ///    turns (printed "Swaps each turn"; the placeholder AV_258pt7 Command the Elements points at HERO_POWER 82021).
    ///    Choice engine: DecisionBattlecryTask + DiscoverThenContinueTask custom offers, so the second choice cannot
    ///    repeat the first, Brann's extra Battlecry repeats the whole two-choice flow, and replayed Battlecries choose
    ///    automatically through the standard Resolution effect frames.
    ///  - AV_207 虔诚祭司泽瑞拉 Xyrella, the Devout (8-mana 30-Health 5-Armor Priest Legendary hero): Battlecry: Trigger
    ///    the Deathrattle of every friendly minion that died this game (history ledger's friendly Deathrattle death
    ///    facts, death order, capped at 30 as ruled on the wiki; each printed base DeathrattleTask is enqueued against
    ///    the hero source, the ETC_428 Boneshredder precedent). Hero power starts as AV_207p Holy Touch (2 mana: Restore
    ///    5 Health) and swaps to AV_207p2 Void Spike (2 mana: Deal 5 damage) at the end of every turn and back.
    ///  - TOY_829 无头骑士 The Headless Horseman (6-mana 30-Health 5-Armor Death Knight Legendary hero, 1 Blood + 1 Unholy
    ///    rune): Battlecry: Destroy the enemy minion with the most Attack! Shuffle my Head into your deck, you must get it
    ///    back! Ties among the highest Attack are broken uniformly at random. The shuffled TOY_829t Horseman's Head is a
    ///    Casts-When-Drawn spell: when actually drawn it casts, replaces the hero with the printed TOY_829t2
    ///    "The Headless Horseman" (with-head portrait, health/damage/armor/weapon/auras carried over) and upgrades the
    ///    hero power from AV_258-style placeholder TOY_829hp3 Pulsing Pumpkins (2 mana: Deal 3 damage) to TOY_829hp
    ///    Pulsing Pumpkins (2 mana: Deal 3 damage. Discover an Undead). The Undead Discover pool and delivery reuse the
    ///    WW_358 Farm Hand recipe (three distinct implemented Undead minions from the generation pool, chosen card to hand).
    ///  - AV_113 野兽追猎者塔维什 Beaststalker Tavish (6-mana 30-Health 5-Armor Hunter Legendary hero): Battlecry:
    ///    Discover and cast 2 Improved Secrets. A DecisionBattlecryTask recipe runs two sequential genuine Discovers
    ///    (PrepareDiscover) over the nine printed Improved Hunter Secrets (the six AV_113t* Alterac tokens plus
    ///    MAW_010t, NX2_013t2 and the existing TSC_929t), excluding Secrets already active; each pick is cast into the
    ///    Secret zone through ComplexTask.PlaceSecret before the next Discover opens, so Brann repeats the whole
    ///    two-Discover recipe and the second Discover (and extra Battlecry) never re-offers an active Secret. Hero power
    ///    AV_113p Summon Pet (2 mana): summon a random Animal Companion (Huffer/Leokk/Misha). The eight Improved Secrets
    ///    are implemented: Improved Explosive/Freezing/Snake/Pack Tactics/Open the Cages/Ice Trap + Improved Motion
    ///    Denied + Improved ZOMBEEEES!!! with printed tokens AV_113t3t2 Snake, NX2_013t3 Zombee and enchantments
    ///    AV_113t2e/AV_113t9e. Improved Ice Trap returns the countered spell to its owner's hand: its CAST_SPELL trigger
    ///    counters through CANT_PLAY and WildEffectHooks.CounteredSpellReturnedToHand lets PlayCard.PlaySpell keep the
    ///    returned card in hand (playable again, play still voided) instead of retiring it to the graveyard.
    ///
    /// Every printed token/hero power here is non-collectible and registered; collectibles are marked implemented and
    /// excluded from the frozen legacy random pools. Registered by <see cref="WildModules"/>.
    /// Runtime proofs: tests/engine-proof/HeroesLastProof.cs (`--heroes-last-only`).
    /// </summary>
    internal static class WildHeroesLastBatch
    {
        private const int Alterac = 1626;
        private const int Revendreth = 1691;
        private const int Rlk = 1776;
        private const int Whizbang = 1897;

        // Official texts (facts/violet-hold-2026-09.json overlay, 37.0.0.254477).
        private const string BrukanText = "[x]<b>Battlecry:</b> Call upon the\npower of two Elements!";
        private const string InvocationPowerText = "Call upon a different\nElement every turn!";
        private const string EarthPowerText = "Summon two 2/3\nElementals with <b>Taunt</b>.\nSwaps each turn.";
        private const string WaterPowerText = "Restore #6 Health to all friendly characters.\nSwaps each turn.";
        private const string FirePowerText = "Deal $6 damage\nto the enemy hero.\nSwaps each turn.";
        private const string LightningPowerText = "Deal $2 damage to\nall enemy minions.\nSwaps each turn.";
        private const string EarthChoiceText = "Summon two 2/3 Elementals with <b>Taunt</b>.";
        private const string WaterChoiceText = "Restore 6 Health to all friendly characters.";
        private const string FireChoiceText = "Deal 6 damage to the enemy hero.";
        private const string LightningChoiceText = "Deal 2 damage to all enemy minions.";
        private const string XyrellaText = "[x]<b>Battlecry:</b> Trigger the\n<b>Deathrattle</b> of every\nfriendly minion that\ndied this game.";
        private const string HolyTouchText = "[x]Restore #5 Health.\nFlip each turn.";
        private const string VoidSpikeText = "Deal $5 damage.\nFlip each turn.";
        private const string HorsemanText = "[x]<b>Battlecry:</b> Destroy the enemy\nminion with the most <i>Attack!</i>\nShuffle my Head into your\ndeck, you must get it <i>back!</i>";
        private const string PumpkinsBaseText = "[x]Deal $3 damage,\nwith crushing <i>brawn!</i>\nMy army shall be yours,\nif my Head is <i>drawn!</i>";
        private const string PumpkinsUpgradedText = "[x]Deal $3 damage,\nwith crushing <i>brawn!</i>\n<b>Discover</b> an Undead,\nto serve as your <i>pawn!</i>";
        private const string HeadText = "[x]<b>When Drawn, this Casts</b>\nand your enemy will <i>cower!</i>\nImbue the souls of Undead\ninto your <i>Hero Power!</i>";
        private const string TavishText = "[x]<b>Battlecry:</b> <b>Discover</b>\nand cast 2 Improved\n<b>Secrets</b>.";
        private const string SummonPetText = "Summon an Animal Companion.";
        private const string ImprovedExplosiveTrapText = "<b>Secret:</b> When your hero is attacked, deal $3 damage to all enemies.";
        private const string ImprovedFreezingTrapText = "<b>Secret:</b> When an enemy minion attacks, return it to its owner's hand. It costs (4) more.";
        private const string FreezingText = "Costs (4) more.";
        private const string ImprovedSnakeTrapText = "<b>Secret:</b> When one of your minions is attacked, summon three 2/2 Snakes.";
        private const string ImprovedPackTacticsText = "<b>Secret:</b> When a friendly minion is attacked, summon two 3/3 copies.";
        private const string ImprovedOpenTheCagesText = "[x]<b>Secret:</b> When your\nturn starts, if you control\n two minions, summon two\nAnimal Companions.";
        // Official 37.0.0.254477 text keeps a trailing space on Improved Ice Trap.
        private const string ImprovedIceTrapText = "<b>Secret:</b> When your opponent casts a spell, return it to their hand instead. It costs (2) more. ";
        private const string MegaFrostyText = "Costs (2) more.";
        private const string ImprovedMotionDeniedText = "[x]<b>Secret:</b> After your\nopponent plays three cards\nin a turn, deal $9 damage\nto the enemy hero.";
        private const string ImprovedZombeesText = "<b>Secret:</b> After your opponent plays a minion, summon four 2/2 Zombees to attack it.";

        // AV_113 Beaststalker Tavish: the Improved Hunter Secrets he can Discover and cast. The three non-Alterac
        // improved Secrets are printed non-collectible tokens too (MAW_010t, NX2_013t2, TSC_929t already registered by
        // WildSunkenBatch); the TSC_929t "Improved Emergency Maneuvers" implementation is reused as-is.
        private static readonly string[] ImprovedSecretPool =
        {
            "AV_113t1", "AV_113t2", "AV_113t3", "AV_113t7", "AV_113t8", "AV_113t9",
            "MAW_010t", "NX2_013t2", "TSC_929t"
        };

        // Private tag: the countered spell was returned to its owner's hand by AV_113t9 Improved Ice Trap (read back by
        // PlayCard.PlaySpell through WildEffectHooks.CounteredSpellReturnedToHand).
        private const GameTag IceTrapReturnedTag = (GameTag)32129;

        internal static bool CounteredSpellReturnedToHand(Spell spell)
        {
            if (spell == null || spell[IceTrapReturnedTag] == 0) return false;
            spell.NativeTags.Remove(IceTrapReturnedTag);
            return true;
        }

        // AV_258: the four printable Invocation choice cards and their Invocation hero-power counterparts, in the same
        // order (Earth, Water, Fire, Lightning). The hero power that starts after the Battlecry is one of the two
        // invocations that were NOT chosen; at the end of every owner turn it swaps randomly to a different one.
        private static readonly string[] InvocationChoices = { "AV_258t", "AV_258t2", "AV_258t3", "AV_258t4" };
        private static readonly string[] InvocationPowers = { "AV_258pt", "AV_258p2", "AV_258pt3", "AV_258pt4" };

        // Hero tag carrying (first chosen invocation index + 1) between the two suspended choices of AV_258. A public
        // script-data tag on the hero entity is clone/snapshot-safe; it is cleared when the Battlecry finishes.
        private const GameTag FirstInvocationTag = GameTag.TAG_SCRIPT_DATA_NUM_1;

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

            // ================================================================ AV_258 Bru'kan of the Elements

            // [AV_258] 元素使者布鲁坎 Bru'kan of the Elements - 8-mana 30-Health 5-Armor Shaman Legendary hero:
            // Battlecry: Call upon the power of two Elements!
            Add(67779, "AV_258", card =>
            {
                RequireHero(card, "AV_258", "Bru'kan of the Elements", 8, 30, 5, CardClass.SHAMAN, BrukanText);
                Require(card[GameTag.ELITE] == 1 && card[GameTag.HERO_POWER] == 82021,
                    "AV_258", "Shaman Battlecry hero with the printed HERO_POWER 82021 (Command the Elements)");
                // DecisionBattlecryTask owns the saved Battlecry completion: Brann repeats the whole recipe and replayed
                // Battlecries resolve their compulsory choices automatically. The recipe opens the two sequential
                // Invocation choices over the four printed choice cards; each chosen effect resolves before the next
                // choice, and the hero power is installed once both picks are complete.
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/AV_258/invoke-two/v1",
                        new DiscoverThenContinueTask(BrukanFirstOffers),
                        new CustomTask(ResolveFirstInvocation),
                        new DiscoverThenContinueTask(BrukanSecondOffers),
                        new CustomTask(ResolveSecondInvocation))
                };
            });
            // [AV_258p] Elemental Mastery - 2-mana Shaman hero power, unused version of the Battlecry placeholder
            // (wiki: "unused version of Bru'kan's hero power, Command the Elements"). Registered inert.
            Add(67802, "AV_258p", card =>
            {
                RequireHeroPower(card, "AV_258p", "Elemental Mastery", 2, CardClass.SHAMAN, InvocationPowerText);
            });
            // [AV_258pt7] Command the Elements - 2-mana Shaman hero power, the printed temporary HERO_POWER 82021 that
            // Bru'kan installs while his Battlecry resolves; the Battlecry immediately replaces it with one of the two
            // invocations that were not chosen (wiki note). Inert placeholder.
            Add(82021, "AV_258pt7", card =>
            {
                RequireHeroPower(card, "AV_258pt7", "Command the Elements", 2, CardClass.SHAMAN, InvocationPowerText);
            });
            RegisterInvocationPower(Add, 70519, "AV_258pt", "Earth Invocation", EarthPowerText, 0);
            RegisterInvocationPower(Add, 70520, "AV_258p2", "Water Invocation", WaterPowerText, 1);
            RegisterInvocationPower(Add, 70521, "AV_258pt3", "Fire Invocation", FirePowerText, 2);
            RegisterInvocationPower(Add, 70522, "AV_258pt4", "Lightning Invocation", LightningPowerText, 3);
            // Choice cards shown by the two Battlecry choices: the printed 0-mana non-collectible Invocation spells.
            // Each carries the same invocation effect so an indirect cast still resolves it.
            RegisterInvocationChoice(Add, 67815, "AV_258t", "Earth Invocation", EarthChoiceText, 0);
            RegisterInvocationChoice(Add, 67816, "AV_258t2", "Water Invocation", WaterChoiceText, 1);
            RegisterInvocationChoice(Add, 67817, "AV_258t3", "Fire Invocation", FireChoiceText, 2);
            RegisterInvocationChoice(Add, 67818, "AV_258t4", "Lightning Invocation", LightningChoiceText, 3);
            // [AV_258t6] Earthen Guardian - 2-mana 2/3 Elemental with Taunt, the token summoned by Earth Invocation.
            Add(70123, "AV_258t6", card =>
            {
                Require(card.Name == "Earthen Guardian" && card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2
                    && card.Health == 3 && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.INVALID && !card.Collectible
                    && (int)card.Set == Alterac && card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1
                    && card.Text == "<b>Taunt</b>", "AV_258t6", card);
            });

            // ================================================================ AV_207 Xyrella, the Devout

            // [AV_207] 虔诚祭司泽瑞拉 Xyrella, the Devout - 8-mana 30-Health 5-Armor Priest Legendary hero:
            // Battlecry: Trigger the Deathrattle of every friendly minion that died this game.
            Add(67048, "AV_207", card =>
            {
                RequireHero(card, "AV_207", "Xyrella, the Devout", 8, 30, 5, CardClass.PRIEST, XyrellaText);
                Require(card[GameTag.ELITE] == 1 && card[GameTag.HERO_POWER] == 67049,
                    "AV_207", "Priest Battlecry hero with the printed HERO_POWER 67049 (Holy Touch)");
                card.Power = new Power { PowerTask = new CustomTask(XyrellaBattlecry) };
            });
            // [AV_207p] Holy Touch - 2-mana Priest hero power: Restore 5 Health. Flip each turn.
            Add(67049, "AV_207p", card =>
            {
                RequireHeroPower(card, "AV_207p", "Holy Touch", 2, CardClass.PRIEST, HolyTouchText);
                Require(card[GameTag.HERO_POWER] == 0 && card[GameTag.DISCOVER] == 0, "AV_207p", "targeted healing hero power");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is ICharacter target)
                            new HealTask(5, EntityType.TARGET).Process(g, c, s, target, stack ?? new TaskStack());
                    }),
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(FlipXyrellaPower) }
                };
            });
            // [AV_207p2] Void Spike - 2-mana Priest hero power: Deal 5 damage. Flip each turn.
            Add(67050, "AV_207p2", card =>
            {
                RequireHeroPower(card, "AV_207p2", "Void Spike", 2, CardClass.PRIEST, VoidSpikeText);
                Require(card[GameTag.HERO_POWER] == 0 && card[GameTag.DISCOVER] == 0, "AV_207p2", "targeted damage hero power");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is ICharacter)
                            new DamageTask(5, EntityType.TARGET, spellDmg: false).Process(g, c, s, t, stack ?? new TaskStack());
                    }),
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(FlipXyrellaPower) }
                };
            });

            // ================================================================ TOY_829 The Headless Horseman

            // [TOY_829] 无头骑士 The Headless Horseman - 6-mana 30-Health 5-Armor Death Knight Legendary hero
            // (1 Blood + 1 Unholy rune): Battlecry: Destroy the enemy minion with the most Attack! Shuffle my Head into
            // your deck, you must get it back!
            Add(104637, "TOY_829", card =>
            {
                RequireHero(card, "TOY_829", "The Headless Horseman", 6, 30, 5, CardClass.DEATHKNIGHT, HorsemanText);
                Require(card[GameTag.ELITE] == 1 && card[GameTag.HERO_POWER] == 109196
                    && card[GameTag.COST_BLOOD] == 1 && card[GameTag.COST_UNHOLY] == 1 && card[GameTag.COST_FROST] == 0,
                    "TOY_829", "Death Knight Battlecry hero, 1 Blood + 1 Unholy rune, HERO_POWER 109196 (initial Pumpkins)");
                card.Power = new Power { PowerTask = new CustomTask(HeadlessHorsemanBattlecry) };
            });
            // [TOY_829hp3] Pulsing Pumpkins (initial) - 2-mana Death Knight hero power, the printed HERO_POWER 109196:
            // Deal 3 damage (with flavour text teasing the upgraded version). Target: any character.
            Add(109196, "TOY_829hp3", card =>
            {
                RequireHeroPower(card, "TOY_829hp3", "Pulsing Pumpkins", 2, CardClass.DEATHKNIGHT, PumpkinsBaseText);
                Require(card[GameTag.HERO_POWER] == 0 && card[GameTag.DISCOVER] == 0, "TOY_829hp3", "initial Pumpkins does not Discover");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is ICharacter)
                            new DamageTask(3, EntityType.TARGET, spellDmg: false).Process(g, c, s, t, stack ?? new TaskStack());
                    })
                };
            });
            // [TOY_829hp] Pulsing Pumpkins (upgraded) - 2-mana Death Knight hero power installed by the drawn Head
            // (printed HERO_POWER 104639 of TOY_829t2): Deal 3 damage. Discover an Undead. The damage resolves first;
            // the Discover opens a three-offer choice of implemented Undead minions and delivers the pick to hand
            // (WW_358 Farm Hand recipe).
            Add(104639, "TOY_829hp", card =>
            {
                RequireHeroPower(card, "TOY_829hp", "Pulsing Pumpkins", 2, CardClass.DEATHKNIGHT, PumpkinsUpgradedText);
                Require(card[GameTag.HERO_POWER] == 0 && card[GameTag.DISCOVER] == 1, "TOY_829hp", "upgraded Pumpkins prints Discover");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/TOY_829hp/v1",
                        new CustomTask(PumpkinsDamage),
                        new DiscoverThenContinueTask(UndeadOffers),
                        new CustomTask(UndeadPick))
                };
            });
            // [TOY_829t] Horseman's Head - 2-mana non-collectible Death Knight spell with printed CASTSWHENDRAWN:
            // When Drawn, this Casts. The draw pipeline runs TopdeckTask; the Head leaves the hand for its cast and
            // replaces the hero with the printed with-head form, upgrading the hero power to TOY_829hp.
            Add(104638, "TOY_829t", card =>
            {
                Require(card.Name == "Horseman's Head" && card.Type == CardType.SPELL && card.Cost == 2
                    && card.Class == CardClass.DEATHKNIGHT && card.Rarity == Rarity.INVALID && !card.Collectible
                    && (int)card.Set == Whizbang && card[GameTag.CASTSWHENDRAWN] == 1 && card[GameTag.ELITE] == 1
                    && card.Text == HeadText, "TOY_829t", card);
                var cast = new CustomTask(HorsemansHeadCast);
                card.Power = new Power { PowerTask = cast, TopdeckTask = cast };
            });
            // [TOY_829t2] The Headless Horseman (with head) - 6-mana 30-Health non-collectible Death Knight hero token
            // with printed HERO_POWER 104639. Cosmetic portrait change after the Head is drawn: no Armor is printed and
            // the transformation carries the current health, damage, armor and weapon over (PlayCard.InstallPlayedHero).
            Add(111901, "TOY_829t2", card =>
            {
                Require(card.Name == "The Headless Horseman" && card.Type == CardType.HERO && card.Cost == 6
                    && card.Health == 30 && card[GameTag.ARMOR] == 0 && card.Class == CardClass.DEATHKNIGHT
                    && card.Rarity == Rarity.LEGENDARY && !card.Collectible && (int)card.Set == Whizbang
                    && card.Text == HorsemanText && card[GameTag.HERO_POWER] == 104639 && card[GameTag.ELITE] == 1,
                    "TOY_829t2", card);
            });

            // ================================================================ AV_113 Beaststalker Tavish

            // [AV_113] 野兽追猎者塔维什 Beaststalker Tavish - 6-mana 30-Health 5-Armor Hunter Legendary hero:
            // Battlecry: Discover and cast 2 Improved Secrets.
            Add(67803, "AV_113", card =>
            {
                RequireHero(card, "AV_113", "Beaststalker Tavish", 6, 30, 5, CardClass.HUNTER, TavishText);
                Require(card[GameTag.ELITE] == 1 && card[GameTag.HERO_POWER] == 67807 && card[GameTag.DISCOVER] == 1,
                    "AV_113", "Hunter Battlecry Discover hero with HERO_POWER 67807 (Summon Pet)");
                // DecisionBattlecryTask: each Discover is a genuine Discover (PrepareDiscover marks the choice as
                // semantic Discover and notifies completion listeners); the chosen Improved Secret is then cast into the
                // Secret zone before the second Discover opens. Brann repeats the whole two-Discover recipe; the offers
                // exclude every Improved Secret already active for the controller, so a picked Secret is never offered
                // again in the same turn or the extra Battlecry.
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/AV_113/discover-cast-two/v1",
                        new DiscoverThenContinueTask(TavishImprovedSecretOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(CastDiscoveredImprovedSecret),
                        new DiscoverThenContinueTask(TavishImprovedSecretOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(CastDiscoveredImprovedSecret))
                };
            });
            // [AV_113p] Summon Pet - 2-mana Hunter hero power: Summon an Animal Companion (one of Huffer, Leokk or Misha at
            // random; shared HeistCardScripts.SummonCompanions recipe, the DMF_123 Open the Cages precedent).
            Add(67807, "AV_113p", card =>
            {
                RequireHeroPower(card, "AV_113p", "Summon Pet", 2, CardClass.HUNTER, SummonPetText);
                Require(card[GameTag.HERO_POWER] == 0 && card[GameTag.DISCOVER] == 0 && card[GameTag.SECRET] == 0, "AV_113p", "untargeted Summon Pet hero power");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => HeistCardScripts.SummonCompanions(c, s, 1)) };
            });

            // [AV_113t1] Improved Explosive Trap - 2-mana Hunter Secret:
            // When your hero is attacked, deal 3 damage to all enemies ($3 scales with the Secret owner's Spell Damage).
            Add(67804, "AV_113t1", card =>
            {
                RequireSecret(card, "AV_113t1", "Improved Explosive Trap", ImprovedExplosiveTrapText, Alterac);
                card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK)
                {
                    Condition = SelfCondition.IsProposedDefender(CardType.HERO),
                    SingleTask = ComplexTask.Secret(new DamageTask(3, EntityType.ENEMIES, spellDmg: true))
                } };
            });
            // [AV_113t2] Improved Freezing Trap - 2-mana Hunter Secret:
            // When an enemy minion attacks, return it to its owner's hand. It costs (4) more.
            Add(67805, "AV_113t2", card =>
            {
                RequireSecret(card, "AV_113t2", "Improved Freezing Trap", ImprovedFreezingTrapText, Alterac);
                card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.TARGET, SelfCondition.IsNotDead),
                        new FlagTask(true, ComplexTask.Secret(
                            new ReturnHandTask(EntityType.TARGET),
                            new AddAuraEffect(Effects.AddCost(4), EntityType.TARGET))))
                } };
            });
            // [AV_113t2e] Freezing - "Costs (4) more." (printed hand actor of Improved Freezing Trap).
            Add(67806, "AV_113t2e", card =>
            {
                RequireEnchant(card, "AV_113t2e", CardClass.HUNTER, "Freezing", FreezingText, Alterac);
                card.Power = new Power { Enchant = new Enchant(Effects.AddCost(4)) };
            });
            // [AV_113t3] Improved Snake Trap - 2-mana Hunter Secret:
            // When one of your minions is attacked, summon three 2/2 Snakes (AV_113t3t2).
            Add(67808, "AV_113t3", card =>
            {
                RequireSecret(card, "AV_113t3", "Improved Snake Trap", ImprovedSnakeTrapText, Alterac);
                card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    Condition = SelfCondition.IsProposedDefender(CardType.MINION),
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
                        new FlagTask(true, ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                            new SummonTask("AV_113t3t2", Math.Min(3, c.BoardZone.FreeSpace)).Process(g, c, s, t, stack)))))
                } };
            });
            // [AV_113t3t2] Snake - 2-mana 2/2 Hunter Beast token with no text.
            Add(75069, "AV_113t3t2", card =>
            {
                Require(card.Name == "Snake" && card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && card.Class == CardClass.HUNTER && !card.Collectible && (int)card.Set == Alterac && card.IsRace(Race.BEAST)
                    && card.Text == "", "AV_113t3t2", card);
            });
            // [AV_113t7] Improved Pack Tactics - 2-mana Hunter Secret:
            // When a friendly minion is attacked, summon two 3/3 copies (BT_203 Pack Tactics recipe with two copies).
            Add(70207, "AV_113t7", card =>
            {
                RequireSecret(card, "AV_113t7", "Improved Pack Tactics", ImprovedPackTacticsText, Alterac);
                card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(p => !p.Controller.BoardZone.IsFull
                        && p.Game.CurrentEventData?.EventTarget is Minion defender && defender.Controller == p.Controller),
                    SingleTask = ComplexTask.Secret(new CustomTask(SummonTwoPackCopies))
                } };
            });
            // [AV_113t8] Improved Open the Cages - 2-mana Hunter Secret:
            // When your turn starts, if you control two minions, summon two Animal Companions (DMF_123 recipe with two).
            Add(70208, "AV_113t8", card =>
            {
                RequireSecret(card, "AV_113t8", "Improved Open the Cages", ImprovedOpenTheCagesText, Alterac);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    OwnerCondition = new SelfCondition(p => p is Spell secret && secret.Zone == secret.Controller.SecretZone
                        && secret.Controller.BoardZone.Interactable.Length >= 2),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) => HeistCardScripts.SummonCompanions(c, s, 2)))
                } };
            });
            // [AV_113t9] Improved Ice Trap - 2-mana Hunter Secret:
            // When your opponent casts a spell, return it to their hand instead. It costs (2) more.
            // The CAST_SPELL trigger runs in the OnPlay phase (Counterspell timing): it counters the spell through the
            // shared CANT_PLAY tag (SpellCountered history fact, no resolution), stops its cast triggers, returns the
            // spell entity to its owner's hand with the printed AV_113t9e "Mega Frosty" (Costs (2) more) and marks
            // it for PlayCard.PlaySpell's countered branch, which keeps it in hand playable instead of retiring it.
            Add(71468, "AV_113t9", card =>
            {
                RequireSecret(card, "AV_113t9", "Improved Ice Trap", ImprovedIceTrapText, Alterac);
                card.Power = new Power { Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(p => p is Spell secret && secret.Zone == secret.Controller.SecretZone),
                    SingleTask = ComplexTask.Secret(new CustomTask(IceTrapReturn)),
                    FastExecution = true
                } };
            });
            // [AV_113t9e] "Mega Frosty" - "Costs (2) more." (printed hand actor of Improved Ice Trap; official
            // overlay name is masked as a person placeholder).
            Add(71469, "AV_113t9e", card =>
            {
                RequireEnchant(card, "AV_113t9e", CardClass.HUNTER, null, MegaFrostyText, Alterac);
                card.Power = new Power { Enchant = new Enchant(Effects.AddCost(2)) };
            });
            // [MAW_010t] Improved Motion Denied - 2-mana Hunter Secret token:
            // After your opponent plays three cards in a turn, deal 9 damage to the enemy hero (MAW_010 recipe, 9 and $9).
            Add(79785, "MAW_010t", card =>
            {
                RequireSecret(card, "MAW_010t", "Improved Motion Denied", ImprovedMotionDeniedText, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p.Controller.NumCardsPlayedThisTurn >= 3),
                    SingleTask = ComplexTask.Secret(new DamageTask(9, EntityType.OP_HERO, spellDmg: true))
                } };
            });
            // [NX2_013t2] Improved ZOMBEEEES!!! - 2-mana Hunter Secret token:
            // After your opponent plays a minion, summon four 2/2 Zombees (NX2_013t3) to attack it.
            Add(87910, "NX2_013t2", card =>
            {
                RequireSecret(card, "NX2_013t2", "Improved ZOMBEEEES!!!", ImprovedZombeesText, Rlk);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is Minion),
                    SingleTask = ComplexTask.Secret(new CustomTask(Zombees2Attack))
                } };
            });
            // [NX2_013t3] Zombee - 2-mana 2/2 Hunter Undead Beast token with no text.
            Add(87911, "NX2_013t3", card =>
            {
                Require(card.Name == "Zombee" && card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                    && card.Class == CardClass.HUNTER && !card.Collectible && (int)card.Set == Rlk
                    && card.IsRace(Race.BEAST) && card.IsRace(Race.UNDEAD) && card.Text == "", "NX2_013t3", card);
            });
        }

        // ================================================================ registration helpers

        private static void RegisterInvocationPower(Action<int, string, Action<Card>> add, int dbf, string id, string name,
            string text, int index)
        {
            add(dbf, id, card =>
            {
                RequireHeroPower(card, id, name, 2, CardClass.SHAMAN, text);
                Require(card[GameTag.HERO_POWER] == 0 && card[GameTag.DISCOVER] == 0, id, "Invocation hero power");
                // The Battlecry/hero-power effect is the printed Invocation token's effect; the power also swaps to a
                // different Invocation at the end of its owner's turn.
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => ResolveInvocation(g, c, s, stack, index)),
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(RotateInvocationPower) }
                };
            });
        }

        private static void RegisterInvocationChoice(Action<int, string, Action<Card>> add, int dbf, string id, string name,
            string text, int index)
        {
            add(dbf, id, card =>
            {
                Require(card.Name == name && card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.SHAMAN
                    && card.Rarity == Rarity.INVALID && !card.Collectible && (int)card.Set == Alterac
                    && card[GameTag.HIDE_COST] == 1 && card[GameTag.ImmuneToSpellpower] == 1 && card.Text == text,
                    id, card);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => ResolveInvocation(g, c, s, stack, index)) };
            });
        }

        private static void RequireHero(Card card, string id, string name, int cost, int health, int armor, CardClass cls, string text)
        {
            if (card.Id != id || card.Type != CardType.HERO || card.Name != name || card.Cost != cost || card.Health != health ||
                card[GameTag.ARMOR] != armor || card.Class != cls || card.Rarity != Rarity.LEGENDARY ||
                ((int)card.Set != Alterac && (int)card.Set != Whizbang) || !card.Collectible || card[GameTag.BATTLECRY] != 1
                || card.Text != text)
                throw new InvalidOperationException("heroes-last: unexpected printed hero card: " + id);
        }

        private static void RequireHeroPower(Card card, string id, string name, int cost, CardClass cls, string text)
        {
            if (card.Id != id || card.Type != CardType.HERO_POWER || card.Name != name || card.Cost != cost ||
                card.Rarity != Rarity.INVALID || ((int)card.Set != Alterac && (int)card.Set != Whizbang) ||
                card.Collectible || card.Class != cls || card.Text != text)
                throw new InvalidOperationException("heroes-last: unexpected printed hero power: " + id);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("heroes-last: " + id + ": " + what);
        }

        private static void Require(bool condition, string id, Card card)
        {
            if (!condition) throw new InvalidOperationException("heroes-last: unexpected printed card: " + id);
        }

        // ================================================================ AV_258 Bru'kan scripts

        // First choice: all four printed Invocation choice cards (Earth, Water, Fire, Lightning). Dynamic offers
        // through DiscoverThenContinueTask so the effect frame suspends and the chosen entity returns in stack.Playables.
        private static Card[] BrukanFirstOffers(Game game, Controller controller, IEntity source, TaskStack stack) =>
            InvocationChoices.Select(Cards.FromId).ToArray();

        // Second choice: the three Invocations that were not chosen first. The first pick is read back from the hero's
        // script tag (set by ResolveFirstInvocation) because DiscoverThenContinueTask clears stack.Playables when it
        // opens a choice.
        private static Card[] BrukanSecondOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            int first = source == null ? 0 : source[FirstInvocationTag];
            var offers = new List<Card>(3);
            for (int i = 0; i < InvocationChoices.Length; i++)
                if (i != first - 1) offers.Add(Cards.FromId(InvocationChoices[i]));
            return offers.ToArray();
        }

        // First chosen Invocation resolves immediately and its index (1-based) is remembered for the second choice.
        private static void ResolveFirstInvocation(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || s is not IPlayable hero) return;
            int index = Array.IndexOf(InvocationChoices, chosen.Card.Id);
            if (index < 0) return;
            hero[FirstInvocationTag] = index + 1;
            ResolveInvocation(g, c, s, stack, index);
        }

        // Second chosen Invocation resolves, then the hero power becomes one of the two Invocations that were not
        // chosen (uniformly at random; neither chosen Invocation can be the installed power).
        private static void ResolveSecondInvocation(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not IPlayable hero) return;
            int first = hero[FirstInvocationTag] - 1;
            hero[FirstInvocationTag] = 0;
            var chosen = stack?.Playables?.LastOrDefault();
            int second = chosen == null ? -1 : Array.IndexOf(InvocationChoices, chosen.Card.Id);
            if (second < 0) return;
            ResolveInvocation(g, c, s, stack, second);
            var remaining = Enumerable.Range(0, InvocationPowers.Length).Where(i => i != first && i != second).ToArray();
            if (remaining.Length == 0 || c.Hero == null || c.Hero.IsDead) return;
            int pick = remaining.Length == 1 ? remaining[0] : remaining[g.Random.Next(remaining.Length)];
            if (remaining.Length > 1) g.OnRandomHappened(true);
            new ReplaceHeroPower(Cards.FromId(InvocationPowers[pick])).Process(g, c, s, null, stack ?? new TaskStack());
        }

        private static void ResolveInvocation(Game g, Controller c, IEntity s, TaskStack stack, int index)
        {
            var tasks = stack ?? new TaskStack();
            switch (index)
            {
                case 0:
                    // Earth Invocation: Summon two 2/3 Elementals with Taunt (AV_258t6 Earthen Guardian).
                    new SummonTask("AV_258t6", 2).Process(g, c, s, null, tasks);
                    break;
                case 1:
                    // Water Invocation: Restore 6 Health to all friendly characters (hero and minions).
                    new HealTask(6, EntityType.FRIENDS).Process(g, c, s, null, tasks);
                    break;
                case 2:
                    // Fire Invocation: Deal 6 damage to the enemy hero.
                    new DamageTask(6, EntityType.OP_HERO, spellDmg: false).Process(g, c, s, null, tasks);
                    break;
                case 3:
                    // Lightning Invocation: Deal 2 damage to all enemy minions.
                    new DamageTask(2, EntityType.OP_MINIONS, spellDmg: false).Process(g, c, s, null, tasks);
                    break;
            }
        }

        // Invocation hero powers: at the end of its owner's turn the current power is replaced by one of the other
        // three Invocation hero powers chosen uniformly at random ("Swaps each turn", "Call upon a different Element
        // every turn"). A power that is no longer the installed hero power does nothing.
        private static void RotateInvocationPower(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not HeroPower power || c.Hero?.HeroPower != power) return;
            var options = InvocationPowers.Where(id => !power.Card.IsSameCardAs(Cards.FromId(id))).ToArray();
            if (options.Length == 0) return;
            string next = options.Length == 1 ? options[0] : options[g.Random.Next(options.Length)];
            if (options.Length > 1) g.OnRandomHappened(true);
            new ReplaceHeroPower(Cards.FromId(next)).Process(g, c, s, null, stack ?? new TaskStack());
        }

        // ================================================================ AV_207 Xyrella scripts

        // AV_207 Battlecry: trigger the printed base Deathrattle of every friendly Deathrattle minion that died this
        // game, in death order, capped at the first 30 (wiki ruling). The history ledger's FriendlyDeathrattles pool
        // is in death order and records actual friendly Deathrattle minion deaths; each fact's base definition
        // supplies the printed DeathrattleTask (so buffs/silences do not change which Deathrattle fires).
        // Each Deathrattle is enqueued against the dead minion's recorded graveyard body (ComplexTask.RecordedDeathBody):
        // that is the same source a natural death uses, so positional Deathrattle summons (SummonSide.DEATHRATTLE) land
        // in the minion's last board slot and "this minion" deathrattles refer to the minion, not to Xyrella. When the
        // body has left the graveyard (resurrected/returned), a temporary base-version ghost Minion of the printed
        // definition stands in as the source and is removed from the entity table once the queued Deathrattles drained.
        private const int XyrellaDeathrattleCap = 30;

        private static void XyrellaBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.Hero == null) return;
            var deaths = g.HistoryFacts.Query.FriendlyDeathrattles(c.Id).Take(XyrellaDeathrattleCap).ToArray();
            List<int> ghosts = null;
            foreach (var death in deaths)
            {
                Card definition = death.Definition.ReadDefinition();
                if (definition?.Power?.DeathrattleTask is not ISimpleTask trigger) continue;
                IEntity source = ComplexTask.RecordedDeathBody(c, death);
                if (source == null && definition.Type == CardType.MINION)
                {
                    // Base version of the dead minion (no enchantments/buffs), positioned at the left edge: only used
                    // when the real graveyard body is no longer available.
                    var ghost = (Minion)Entity.FromCard(c, definition);
                    ghost.LastBoardPosition = 0;
                    source = ghost;
                    (ghosts ??= new List<int>()).Add(ghost.Id);
                }
                g.TaskQueue.Enqueue(trigger, c, source ?? (IEntity)c.Hero, null);
            }
            if (ghosts != null)
            {
                var cleanup = ghosts;
                g.TaskQueue.Enqueue(new CustomTask((gg, cc, ss, tt, kk) =>
                {
                    foreach (int id in cleanup) gg.IdEntityDic.Remove(id);
                }), c, c.Hero, null);
            }
        }

        // AV_207p / AV_207p2: swap to the other hero power at the end of every owner turn ("Flip each turn"). A power
        // that has been replaced by another hero power no longer flips.
        private static void FlipXyrellaPower(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not HeroPower power || c.Hero?.HeroPower != power) return;
            string next = power.Card.Id == "AV_207p" ? "AV_207p2" : "AV_207p";
            new ReplaceHeroPower(Cards.FromId(next)).Process(g, c, s, null, stack ?? new TaskStack());
        }

        // ================================================================ TOY_829 The Headless Horseman scripts

        // TOY_829 Battlecry: destroy the enemy minion with the most Attack (uniform tie-break among tied highest;
        // untouchable/stealthed bodies are filtered by the shared interactable board helper), then shuffle the printed
        // TOY_829t Horseman's Head into the controller's deck (AddCardTo DECK -> Generic.ShuffleIntoDeck).
        private static void HeadlessHorsemanBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var tasks = stack ?? new TaskStack();
            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (enemies.Length > 0)
            {
                int max = enemies.Max(m => m.AttackDamage);
                var top = enemies.Where(m => m.AttackDamage == max).ToArray();
                var victim = top.Length == 1 ? top[0] : top[g.Random.Next(top.Length)];
                if (top.Length > 1) g.OnRandomHappened(true);
                victim.Destroy();
                g.DeathProcessingAndAuraUpdate();
            }
            new AddCardTo("TOY_829t", EntityType.DECK).Process(g, c, s, null, tasks);
        }

        // TOY_829t Horseman's Head Casts-When-Drawn effect: consumes the drawn Head and replaces the hero with the
        // printed with-head hero TOY_829t2. Generic.InstallPlayedHero carries the current base health, damage, armor,
        // attack state and weapon to the new hero (no extra Armor: TOY_829t2 prints none) and installs the printed
        // upgraded hero power 104639 TOY_829hp; auras/triggers are rebound through HeroSwapRules.
        private static void HorsemansHeadCast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.Hero == null || c.Hero.IsDead || c.PlayState != PlayState.PLAYING) return;
            if (s is IPlayable head)
            {
                if (head.Zone == c.SetasideZone) c.GraveyardZone.Add(c.SetasideZone.Remove(head));
                else if (head.Zone == c.HandZone) c.GraveyardZone.Add(c.HandZone.Remove(head));
            }
            if (c.Hero.Card.Id == "TOY_829t2") return;
            var hero = (Hero)Entity.FromCard(c, Cards.FromId("TOY_829t2"));
            Generic.InstallPlayedHero(c, hero);
        }

        // Upgraded Pulsing Pumpkins step 1: Deal 3 damage to the chosen character (hero power: not Spell Damage).
        private static void PumpkinsDamage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is ICharacter)
                new DamageTask(3, EntityType.TARGET, spellDmg: false).Process(g, c, s, t, stack ?? new TaskStack());
        }

        // Upgraded Pulsing Pumpkins: offers are three distinct implemented Undead minions from the shared generation
        // pool (WW_358 Farm Hand offers, restricted to Undead).
        private static Card[] UndeadOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.UNDEAD, controller: controller).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // Upgraded Pulsing Pumpkins: the chosen Undead goes to hand (WW_358 FarmHandPick).
        private static void UndeadPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var card = controller.SetasideZone.Remove(chosen);
            Generic.AddHandPhase.Invoke(controller, card);
        }

        // ================================================================ AV_113 Beaststalker Tavish scripts

        private static void RequireSecret(Card card, string id, string name, string text, int set)
        {
            Require(card.Name == name && card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.HUNTER
                && !card.Collectible && (int)card.Set == set && card[GameTag.SECRET] == 1 && card[GameTag.ELITE] == 1
                && card.Text == text, id, card);
        }

        private static void RequireEnchant(Card card, string id, CardClass cls, string name, string text, int set)
        {
            Require(card.Type == CardType.ENCHANTMENT && card.Class == cls && card.Rarity == Rarity.INVALID
                && !card.Collectible && (int)card.Set == set && card.Text == text && (name == null || card.Name == name), id, card);
        }

        // AV_113 first/second Discover: three distinct Improved Hunter Secrets from the printed nine-card pool that are
        // not already active for the controller (an active Secret cannot be cast a second time, and the second Discover
        // of the Battlecry therefore never offers the first pick). Implemented pool members only; TSC_929t Improved
        // Emergency Maneuvers is the WildSunkenBatch registration.
        private static Card[] TavishImprovedSecretOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = ImprovedSecretPool.Select(Cards.FromId)
                .Where(card => card != null && card.Implemented && card[GameTag.SECRET] == 1 && !card.Collectible
                    && !controller.SecretZone.HasSameCard(card)).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // AV_113: cast the chosen Improved Secret: a fresh Secret spell controlled by Tavish's controller enters the
        // Secret zone through the shared ComplexTask.PlaceSecret routine (trigger armed, exhausted for this turn). The
        // offer entity stays set aside like any other Discover offer. A full Secret zone or an already active copy
        // fails the cast without disturbing the Discover.
        private static void CastDiscoveredImprovedSecret(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen?.Card == null) return;
            Card card = chosen.Card;
            if (!card.IsSecret || c.SecretZone.IsFull || c.SecretZone.HasSameCard(card)) return;
            var secret = (Spell)Entity.FromCard(c, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            ComplexTask.PlaceSecret(secret);
        }

        // AV_113t9 Improved Ice Trap CAST_SPELL trigger (OnPlay phase, Counterspell timing): counter the opponent's
        // spell with the shared CANT_PLAY tag (records the SpellCountered history fact, the spell's body will not
        // resolve), stop the spell's cast triggers, return the spell entity to its owner's hand instead of the
        // graveyard and attach the printed AV_113t9e "(2) more" hand actor. PlayCard.PlaySpell's countered branch then
        // calls WildEffectHooks.CounteredSpellReturnedToHand: the card stays in hand, playable again at its new cost.
        private static void IceTrapReturn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
            => ReturnCounteredSpell(g, c, s, t, stack, "AV_113t9e");

        internal static void ReturnCounteredSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack, string enchantment)
        {
            var spell = t as Spell ?? g.CurrentEventData?.EventSource as Spell;
            if (spell == null || spell.Controller == c) return;
            new SetGameTagTask(GameTag.CANT_PLAY, 1, EntityType.TARGET).Process(g, c, s, spell, stack ?? new TaskStack());
            Trigger.InvalidateAll(g);
            var owner = spell.Controller;
            // Full hand: the returned spell cannot enter hand; it stays countered and is retired to the graveyard.
            if (owner.HandZone.IsFull) return;
            if (spell.Zone != null) spell.Zone.Remove(spell);
            owner.HandZone.Add(spell);
            Generic.AddEnchantmentBlock(g, Cards.FromId(enchantment), (IPlayable)s, spell);
            spell[IceTrapReturnedTag] = 1;
        }

        // AV_113t7 Improved Pack Tactics: the attacked friendly minion is the event target; summon two copies of it and
        // set each copy to 3/3 with the printed BT_203e Pack Tactics stat actor (BT_203 single-copy recipe, twice).
        private static void SummonTwoPackCopies(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.CurrentEventData?.EventTarget is not Minion defender
                || defender.Controller != c || defender.Zone != c.BoardZone || defender.IsDead) return;
            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
            {
                var copyStack = new TaskStack();
                new SummonCopyTask(EntityType.TARGET, addToStack: true).Process(game, c, source, defender, copyStack);
                new AddEnchantmentTask("BT_203e", EntityType.STACK).Process(game, c, source, defender, copyStack);
            }
        }

        // NX2_013t2 Improved ZOMBEEEES!!!: summon up to four 2/2 Zombees (NX2_013t3) and have each attack the minion the
        // opponent just played (NX2_013 recipe with the improved token).
        private static void Zombees2Attack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            if (g.CurrentEventData?.EventSource is not Minion played || played.Controller == c) return;
            if (played.Zone != played.Controller.BoardZone || played.IsDead) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var zombees = new List<Minion>();
            for (int i = 0; i < 4 && !c.BoardZone.IsFull; i++)
            {
                int id = ctx.Summon("NX2_013t3");
                if (id != 0 && g.IdEntityDic.TryGetValue(id, out var entity) && entity is Minion zombee) zombees.Add(zombee);
            }
            var attack = new AttackTask(EntityType.SOURCE, EntityType.TARGET);
            foreach (var zombee in zombees)
            {
                if (zombee.Zone != c.BoardZone || zombee.IsDead) continue;
                if (played.Zone != played.Controller.BoardZone || played.IsDead) break;
                attack.Process(g, c, zombee, played, stack);
            }
        }
    }
}
