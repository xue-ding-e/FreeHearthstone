using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Last Forge gap batch: the five remaining collectible Forge cards that need a real script rather than only a
    /// tag-driven transform, together with their official forged tokens, printed support tokens and enchantments.
    /// Official DBF ids, English names/texts, stats, classes and tags come from facts/violet-hold-2026-09.json; names
    /// and texts were cross-checked against the pinned 37.2.0.258741 zhCN catalog (暗石守卫 / 萨格拉斯的信徒 /
    /// 泰坦锻造陷阱 / 造物协议 / 提尔之涕 and their printed tokens 邪焰小鬼 / 邪能灌注 / 哭哭提提).
    ///
    /// All five use the shared tag-driven <see cref="Actions.ForgeRules"/> / <see cref="PlayerTasks.ForgeCardTask"/>
    /// transform: a FORGE=1 card with FORGES_INTO spends its printed DECK_ACTION_COST (2 Mana) and becomes its forged
    /// definition in the same hand slot, keeping entity id and enchantments. Every base is registered from its own
    /// official DBF row, including the two whose naming is inverted relative to their role:
    ///
    ///   DEEP_027 暗石守卫 (Gloomstone Guardian) -4-mana Druid/Warlock Rare 6/8 Elemental with Taunt and Choose One:
    ///     DEEP_027a 碎裂形态 "Discard 2 cards." (two random hand cards) or DEEP_027b 法力裂解 "Destroy one of your
    ///     Mana Crystals." (an empty crystal first, else a full one: ManaCrystalEmptyTask(-1) + UsedMana clamp, the
    ///     printed EDR_483 rule). Forged DEEP_027t is the printed plain 4-mana 6/8 Elemental with Taunt, so forging
    ///     removes the Choose One drawback ("Forge: Do NEITHER.").
    ///   TTN_490 萨格拉斯的信徒 (Disciple of Sargeras) -4-mana Warlock Rare 3/3: Battlecry: Discard a spell to summon
    ///     two 3/2 Imps. The discard is one random spell from hand (Generic.DiscardBlock, so discard triggers and the
    ///     history ledger see it); without a spell nothing is discarded or summoned. The Imps are the printed token
    ///     dbf 101511 Felblaze Imp (邪焰小鬼), a 2-mana Warlock 3/2 Demon. Forged TTN_490t is still a 3/3; its Battlecry
    ///     gives the summoned Imps the printed buff actor TTN_960t4e (Fel Infusion) "+2 Health and Taunt" -> 3/4 Taunt
    ///     Imps, as the official "with +2 Health and Taunt" text and zhCN "两个3/2并具有+2生命值和嘲讽的小鬼" state.
    ///   TTN_302 泰坦锻造陷阱 (Titanforged Traps) -2-mana Hunter Rare spell: Discover and cast a Secret. Base opens one
    ///     semantic Discover over the controller's Hunter Secrets and casts the pick into the SecretZone for free; the
    ///     forged TTN_302t runs the same Discover-and-cast twice, i.e. two sequential Discover offers. A Secret already
    ///     active cannot be cast again (SecretZone.HasSameCard; the game only allows one copy of each Secret active),
    ///     so active Secrets are not offered; the second forged Discover therefore offers only Secrets other than the
    ///     first pick. Casting still goes through Generic.CastSpell, so a full SecretZone fizzles the chosen Secret to
    ///     the graveyard exactly like any other free cast of a Secret; the Discover itself still completes.
    ///   TTN_430 造物协议 (Creation Protocol) -2-mana Priest Rare Holy spell: Discover a copy of a minion in your deck.
    ///     The shared DeckMinions source samples up to three distinct card identities from the actual deck minions
    ///     (duplicate copies collapse to one offer, no removable cards means no Discover), binds each offer to its
    ///     physical deck entity and CopyToHand makes one fresh copy in hand while the original stays in the deck. The
    ///     forged TTN_430t performs the same Discover, then gets another copy of the chosen card (Generic.Copy of the
    ///     delivered copy); a full hand burns whichever copy overflows through the ordinary AddHandPhase path.
    ///   TTN_855t 提尔之涕 (Tyr's Tears) -5-mana Paladin Rare Holy spell: Resurrect 3 different minions from your
    ///     class. Set their stats to 2/2. The controller's recorded friendly deaths are filtered with the shared
    ///     CardClassRules.IsClassCard predicate (class cards of the hero's class, including multi-class cards, never
    ///     Neutral), collapsed to distinct printed card identities and sampled without replacement; each chosen death
    ///     is summoned through ComplexTask.SummonRecordedDeath with the printed TTN_855e1 "Tyrful" 2/2 stat-set actor
    ///     as the entry enchantment, so a full board stops further resurrections. The forged TTN_855 token (dbf 98057;
    ///     the official ids are inverted: TTN_855t is the collectible Forge base and TTN_855 the forged token) resurrects
    ///     4 instead of 3.
    ///
    /// Registered by <see cref="WildModules"/> beside WildForgeTailBatch and excluded from the frozen legacy random
    /// pools. The random/Discover effects declare their pools through <c>[OfflinePool]</c> (TTN_302/TTN_302t Discover
    /// Hunter Secrets); TTN_430/TTN_430t and TTN_855/TTN_855t draw no random pool: their offers/deaths come from the
    /// deck and the friendly-death ledger.
    /// </summary>
    internal static class WildForgeBlockedBatch
    {
        internal const int Titans = 1858;
        internal const int WildWest = 1892;

        // ---- DEEP_027 / DEEP_027a / DEEP_027b / DEEP_027t ----
        internal const string GloomstoneGuardianId = "DEEP_027";
        internal const int GloomstoneGuardianDbf = 102427;
        internal const string SplinteredFormId = "DEEP_027a";
        internal const int SplinteredFormDbf = 102428;
        internal const string ManaDisintegrationId = "DEEP_027b";
        internal const int ManaDisintegrationDbf = 102430;
        internal const string ForgedGloomstoneGuardianId = "DEEP_027t";
        internal const int ForgedGloomstoneGuardianDbf = 102431;

        // ---- TTN_490 / TTN_490t + printed Felblaze Imp token + printed Fel Infusion actor ----
        internal const string DiscipleOfSargerasId = "TTN_490";
        internal const int DiscipleOfSargerasDbf = 98394;
        internal const string ForgedDiscipleOfSargerasId = "TTN_490t";
        internal const int ForgedDiscipleOfSargerasDbf = 98395;
        internal const string FelblazeImpId = "TTN_960t6";
        internal const int FelblazeImpDbf = 101511;
        internal const string FelInfusionId = "TTN_960t4e";
        internal const int FelInfusionDbf = 100112;
        internal const string FelInfusionName = "Fel Fueled";

        // ---- TTN_302 / TTN_302t ----
        internal const string TitanforgedTrapsId = "TTN_302";
        internal const int TitanforgedTrapsDbf = 95967;
        internal const string ForgedTitanforgedTrapsId = "TTN_302t";
        internal const int ForgedTitanforgedTrapsDbf = 95968;

        // ---- TTN_430 / TTN_430t ----
        internal const string CreationProtocolId = "TTN_430";
        internal const int CreationProtocolDbf = 97261;
        internal const string ForgedCreationProtocolId = "TTN_430t";
        internal const int ForgedCreationProtocolDbf = 97264;

        // ---- TTN_855t (collectible base, dbf 98626) / TTN_855 (forged token, dbf 98057) + TTN_855e1 Tyrful ----
        internal const string TyrsTearsId = "TTN_855t";
        internal const int TyrsTearsDbf = 98626;
        internal const string ForgedTyrsTearsId = "TTN_855";
        internal const int ForgedTyrsTearsDbf = 98057;
        internal const string TyrfulId = "TTN_855e1";
        internal const int TyrfulDbf = 100922;

        private const int MiniSetTag = 1824;
        private const int MultiClassDruidWarlock = 258; // 1 << (Druid 2 - 1) | 1 << (Warlock 9 - 1)

        // ---- official printed texts (English 37.0 facts rows; zhCN rows cross-checked in the proof) ----
        private const string GloomstoneText = "[x]<b>Taunt</b>. <b>Choose One -</b>\nDiscard 2 cards; or Destroy\none of your Mana Crystals.\n<b>Forge:</b> Do NEITHER.";
        private const string SplinteredFormText = "Discard 2 cards.";
        private const string ManaDisintegrationText = "Destroy one of your Mana Crystals.";
        private const string ForgedGloomstoneText = "<b>Forged</b>\n<b>Taunt</b>";
        private const string DiscipleText = "<b>Battlecry:</b> Discard a spell\nto summon two 3/2 Imps. <b>Forge:</b> Give them\n+2 Health and <b>Taunt</b>.";
        private const string ForgedDiscipleText = "[x]<b>Forged</b>\n<b>Battlecry:</b> Discard a spell to\nsummon two 3/2 Imps with\n+2 Health and <b>Taunt</b>.";
        private const string FelInfusionText = "+2 Health and <b>Taunt</b>.";
        private const string TrapsText = "<b>Discover</b> and\ncast a <b>Secret</b>.\n<b>Forge:</b> Do it twice.";
        private const string ForgedTrapsText = "<b>Forged</b>\n<b>Discover</b> and cast\ntwo <b>Secrets</b>.";
        private const string CreationText = "<b>Discover</b> a copy of a minion in your deck. <b>Forge:</b> Get another copy.";
        private const string ForgedCreationText = "<b>Forged</b>\n<b>Discover</b> a copy of a minion in your deck.\nGet another copy of it.";
        private const string TyrsTearsText = "[x]Resurrect 3 different\n minions from your class.\nSet their stats to 2/2.\n<b>Forge:</b> Resurrect another.";
        private const string ForgedTyrsTearsText = "<b>Forged</b>\nResurrect 4 different minions from your class.\nSet their stats to 2/2.";
        private const string TyrfulText = "2/2.";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // ================================================================ DEEP_027 / DEEP_027a / DEEP_027b / DEEP_027t
            // [DEEP_027] 暗石守卫 (Gloomstone Guardian) -4-mana Druid/Warlock Rare 6/8 Elemental, Taunt, Choose One.
            // The parent only carries the printed tags and Taunt; playing it with branch 1/2 activates the matching
            // printed option card (DEEP_027a / DEEP_027b) through the engine's ChooseOnePlayables path.
            register(GloomstoneGuardianDbf, GloomstoneGuardianId, card =>
            {
                RequireMinion(card, GloomstoneGuardianId, "Gloomstone Guardian", CardClass.DRUID, Rarity.RARE, 4, 6, 8, WildWest, true, GloomstoneText);
                Require(card.IsRace(Race.ELEMENTAL) && card.Taunt && card[GameTag.TAUNT] == 1
                    && card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1
                    && card[GameTag.MULTIPLE_CLASSES] == MultiClassDruidWarlock && card[(GameTag)MiniSetTag] == 1
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedGloomstoneGuardianDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedGloomstoneGuardianDbf
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0,
                    GloomstoneGuardianId, "Taunt Choose One Elemental, Druid/Warlock (258), mini-set, Forge/ForgesInto=102431/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });
            // [DEEP_027a] 碎裂形态 (Splintered Form) -Druid/Warlock noncollectible 4-mana option spell: Discard 2 cards.
            register(SplinteredFormDbf, SplinteredFormId, card =>
            {
                RequireSpell(card, SplinteredFormId, "Splintered Form", CardClass.DRUID, Rarity.INVALID, 4, WildWest, 0, false, SplinteredFormText);
                Require(card[GameTag.MULTIPLE_CLASSES] == MultiClassDruidWarlock && !card.ChooseOne
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == 0,
                    SplinteredFormId, "Druid/Warlock (258) noncollectible Choose One option spell without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(DiscardTwoRandomCards) };
            });
            // [DEEP_027b] 法力裂解 (Mana Disintegration) -Druid/Warlock noncollectible 4-mana option spell:
            // Destroy one of your Mana Crystals.
            register(ManaDisintegrationDbf, ManaDisintegrationId, card =>
            {
                RequireSpell(card, ManaDisintegrationId, "Mana Disintegration", CardClass.DRUID, Rarity.INVALID, 4, WildWest, 0, false, ManaDisintegrationText);
                Require(card[GameTag.MULTIPLE_CLASSES] == MultiClassDruidWarlock && !card.ChooseOne
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == 0,
                    ManaDisintegrationId, "Druid/Warlock (258) noncollectible Choose One option spell without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(DestroyManaCrystal) };
            });
            // [DEEP_027t] 暗石守卫 (Gloomstone Guardian) -the printed forged token: plain 4-mana 6/8 Elemental with Taunt.
            register(ForgedGloomstoneGuardianDbf, ForgedGloomstoneGuardianId, card =>
            {
                RequireMinion(card, ForgedGloomstoneGuardianId, "Gloomstone Guardian", CardClass.DRUID, Rarity.RARE, 4, 6, 8, WildWest, false, ForgedGloomstoneText);
                Require(card.IsRace(Race.ELEMENTAL) && card.Taunt && card[GameTag.TAUNT] == 1
                    && !card.ChooseOne && card[GameTag.CHOOSE_ONE] == 0
                    && card[GameTag.MULTIPLE_CLASSES] == MultiClassDruidWarlock
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedGloomstoneGuardianId, "forged plain Taunt Elemental token without Choose One/Forge tags, Druid/Warlock (258)");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });

            // ================================================================ TTN_490 / TTN_490t / Felblaze Imp / TTN_960t4e
            // [TTN_490] 萨格拉斯的信徒 (Disciple of Sargeras) -4-mana Warlock Rare 3/3:
            // Battlecry: Discard a spell to summon two 3/2 Imps. Forge: Give them +2 Health and Taunt.
            register(DiscipleOfSargerasDbf, DiscipleOfSargerasId, card =>
            {
                RequireMinion(card, DiscipleOfSargerasId, "Disciple of Sargeras", CardClass.WARLOCK, Rarity.RARE, 4, 3, 3, Titans, true, DiscipleText);
                Require(card[GameTag.BATTLECRY] == 1 && !card.Taunt && card[GameTag.TAUNT] == 0
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedDiscipleOfSargerasDbf
                    && card[GameTag.DECK_ACTION_COST] == 2
                    && card[GameTag.MULTIPLE_CLASSES] == 0 && card.Races.Count == 0,
                    DiscipleOfSargerasId, "Battlecry 3/3 without Taunt + Forge/ForgesInto=98395/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(DiscipleBattlecry) };
            });
            // [TTN_490t] 萨格拉斯的信徒 (Disciple of Sargeras) -the printed forged token: 4-mana Warlock Rare 3/3:
            // Battlecry: Discard a spell to summon two 3/2 Imps with +2 Health and Taunt.
            register(ForgedDiscipleOfSargerasDbf, ForgedDiscipleOfSargerasId, card =>
            {
                RequireMinion(card, ForgedDiscipleOfSargerasId, "Disciple of Sargeras", CardClass.WARLOCK, Rarity.RARE, 4, 3, 3, Titans, false, ForgedDiscipleText);
                Require(card[GameTag.BATTLECRY] == 1 && !card.Taunt && card[GameTag.TAUNT] == 0
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedDiscipleOfSargerasId, "forged Battlecry token without Forge tags (the Imps, not the Disciple, get the Forge buff)");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(ForgedDiscipleBattlecry) };
            });
            // [dbf 101511] 邪焰小鬼 (Felblaze Imp) -2-mana Warlock noncollectible 3/2 Demon token summoned by TTN_490 /
            // TTN_490t (and by the Sargeras portal). Plain body, no keywords and no text.
            register(FelblazeImpDbf, FelblazeImpId, card =>
            {
                RequireMinion(card, FelblazeImpId, "Felblaze Imp", CardClass.WARLOCK, Rarity.INVALID, 2, 3, 2, Titans, false, "");
                Require(card.IsRace(Race.DEMON) && card[GameTag.TAUNT] == 0 && card[GameTag.FORGE] == 0
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0,
                    FelblazeImpId, "plain 2-mana Warlock 3/2 Demon token");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });
            // [TTN_960t4e] 邪能灌注 (Fel Infusion) -TITANS noncollectible Neutral enchantment: "+2 Health and Taunt."
            // The printed buff actor used by the forged Disciple of Sargeras on the Imps it summons (the same printed
            // actor Sargeras' "Legion Invasion!" uses for future Demons). Text "+2 Health and Taunt." -> +2 Health
            // and the ordinary Taunt aura effect.
            register(FelInfusionDbf, FelInfusionId, card =>
            {
                RequireEnchant(card, FelInfusionId, FelInfusionName, CardClass.NEUTRAL, FelInfusionText);
                Require(card[GameTag.HEALTH] == 0 && card[GameTag.ATK] == 0 && card[GameTag.TAUNT] == 0
                    && card[GameTag.MULTIPLE_CLASSES] == 0,
                    FelInfusionId, "Neutral noncollectible +2 Health/Taunt buff actor");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2), Effects.TauntEff) };
            });

            // ================================================================ TTN_302 / TTN_302t
            // [TTN_302] 泰坦锻造陷阱 (Titanforged Traps) -2-mana Hunter Rare spell:
            // Discover and cast a Secret. Forge: Do it twice.
            register(TitanforgedTrapsDbf, TitanforgedTrapsId, card =>
            {
                RequireSpell(card, TitanforgedTrapsId, "Titanforged Traps", CardClass.HUNTER, Rarity.RARE, 2, Titans, 0, true, TrapsText);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.USE_DISCOVER_VISUALS] == 1 && !card.IsSecret
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedTitanforgedTrapsDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedTitanforgedTrapsDbf,
                    TitanforgedTrapsId, "Discover Hunter spell + Forge/ForgesInto=95968/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = TrapsPowerTask(repeats: 1, key: "wild/TTN_302/v1") };
            });
            // [TTN_302t] 泰坦锻造陷阱 (Titanforged Traps) -the printed forged token: 2-mana Hunter Rare spell:
            // Discover and cast two Secrets (two sequential Discover-and-cast resolutions).
            register(ForgedTitanforgedTrapsDbf, ForgedTitanforgedTrapsId, card =>
            {
                RequireSpell(card, ForgedTitanforgedTrapsId, "Titanforged Traps", CardClass.HUNTER, Rarity.RARE, 2, Titans, 0, false, ForgedTrapsText);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.USE_DISCOVER_VISUALS] == 1 && !card.IsSecret
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedTitanforgedTrapsId, "forged Discover Hunter spell token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = TrapsPowerTask(repeats: 2, key: "wild/TTN_302t/v1") };
            });

            // ================================================================ TTN_430 / TTN_430t
            // [TTN_430] 造物协议 (Creation Protocol) -2-mana Priest Rare Holy spell:
            // Discover a copy of a minion in your deck. Forge: Get another copy.
            register(CreationProtocolDbf, CreationProtocolId, card =>
            {
                RequireSpell(card, CreationProtocolId, "Creation Protocol", CardClass.PRIEST, Rarity.RARE, 2, Titans, 5, true, CreationText);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.USE_DISCOVER_VISUALS] == 1
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedCreationProtocolDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedCreationProtocolDbf,
                    CreationProtocolId, "Holy Discover spell + Forge/ForgesInto=97264/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = CreationProtocolTask(forged: false) };
            });
            // [TTN_430t] 造物协议 (Creation Protocol) -the printed forged token: same Discover; get another copy of it.
            register(ForgedCreationProtocolDbf, ForgedCreationProtocolId, card =>
            {
                RequireSpell(card, ForgedCreationProtocolId, "Creation Protocol", CardClass.PRIEST, Rarity.RARE, 2, Titans, 5, false, ForgedCreationText);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.USE_DISCOVER_VISUALS] == 1
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedCreationProtocolId, "forged Holy Discover spell token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = CreationProtocolTask(forged: true) };
            });

            // ================================================================ TTN_855t / TTN_855 / TTN_855e1
            // [TTN_855t] 提尔之涕 (Tyr's Tears) -the official collectible Forge BASE (dbf 98626; the ids are inverted):
            // 5-mana Paladin Rare Holy spell: Resurrect 3 different minions from your class. Set their stats to 2/2.
            // Forge: Resurrect another.
            register(TyrsTearsDbf, TyrsTearsId, card =>
            {
                RequireSpell(card, TyrsTearsId, "Tyr's Tears", CardClass.PALADIN, Rarity.RARE, 5, Titans, 5, true, TyrsTearsText);
                Require(card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedTyrsTearsDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedTyrsTearsDbf
                    && card[GameTag.DISCOVER] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0,
                    TyrsTearsId, "collectible Holy Paladin Forge base + ForgesInto=98057/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(TyrsTearsBase) };
            });
            // [TTN_855] 提尔之涕 (Tyr's Tears) -the printed forged token (dbf 98057), noncollectible:
            // Resurrect 4 different minions from your class. Set their stats to 2/2.
            register(ForgedTyrsTearsDbf, ForgedTyrsTearsId, card =>
            {
                RequireSpell(card, ForgedTyrsTearsId, "Tyr's Tears", CardClass.PALADIN, Rarity.RARE, 5, Titans, 5, false, ForgedTyrsTearsText);
                Require(card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0,
                    ForgedTyrsTearsId, "forged Holy Paladin spell token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(ForgedTyrsTears) };
            });
            // [TTN_855e1] 哭哭提提 (Tyrful) -Paladin noncollectible TITANS enchantment: "2/2."
            // The printed stat-set actor attached by both Tyr's Tears sides to every resurrected minion; SETS Attack
            // and Health to 2/2 like the other printed "X/Y." actors (ETC_110e).
            register(TyrfulDbf, TyrfulId, card =>
            {
                RequireEnchant(card, TyrfulId, "Tyrful", CardClass.PALADIN, TyrfulText);
                Require(card[GameTag.HEALTH] == 0 && card[GameTag.ATK] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0,
                    TyrfulId, "Paladin noncollectible 2/2 stat-set actor");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(2)) };
            });
        }

        // ---------------------------------------------------------------- declared offline pools

        /// <summary>Secrets for TTN_302 / TTN_302t: the controller's class Secrets plus Neutral (there are none),
        /// sampled through the pinned offline pool exactly like every other modern Discover.</summary>
        internal static OfflinePoolFilter SecretPool() => OfflinePoolFilter.Discover(type: CardType.SPELL, keyword: GameTag.SECRET);

        [OfflinePool(TitanforgedTrapsId, TitanforgedTrapsDbf)]
        internal static PoolRequirement[] TitanforgedTrapsPools() => new[]
        {
            new PoolRequirement("discover-secret", SecretPool(), new[] { "HUNTER" })
        };

        [OfflinePool(ForgedTitanforgedTrapsId, ForgedTitanforgedTrapsDbf)]
        internal static PoolRequirement[] ForgedTitanforgedTrapsPools() => new[]
        {
            new PoolRequirement("discover-secret", SecretPool(), new[] { "HUNTER" })
        };

        // ---------------------------------------------------------------- scripts

        // DEEP_027a: "Discard 2 cards." Two distinct random cards from the controller's actual hand, in a random order
        // chosen before any discard trigger runs (a discard trigger that returns a card to hand cannot be picked again
        // by the same effect). Fewer than two cards: discards what is there; an empty hand discards nothing.
        private static void DiscardTwoRandomCards(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var hand = controller.HandZone.ToArray();
            if (hand.Length == 0) return;
            int count = Math.Min(2, hand.Length);
            if (hand.Length > 1)
            {
                game.OnRandomHappened(true);
                for (int i = 0; i < count; i++)
                {
                    int j = i + game.Random.Next(hand.Length - i);
                    (hand[i], hand[j]) = (hand[j], hand[i]);
                }
            }
            for (int i = 0; i < count; i++)
                if (hand[i].Zone == controller.HandZone)
                    Generic.DiscardBlock.Invoke(controller, hand[i]);
        }

        // DEEP_027b: "Destroy one of your Mana Crystals." ManaCrystalEmptyTask(-1) routes through the shared
        // ChangeManaCrystal(c, -1, fill:false): it removes one empty (spent) crystal first and only reduces current
        // Mana when all crystals are full; clamping UsedMana to zero is the same rule the printed EDR_483 applies
        // (without it an empty spent-crystal count would leave UsedMana at -1).
        private static void DestroyManaCrystal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new ManaCrystalEmptyTask(-1).Process(game, controller, source, target, stack);
            controller.UsedMana = Math.Max(0, controller.UsedMana);
        }

        // TTN_490: "Discard a spell to summon two 3/2 Imps." The discarded card is one random spell in hand. Without a
        // spell nothing is discarded and no Imp is summoned; with a spell the discard resolves first (so discard
        // triggers, e.g. a returned Clutchmother or a summoned Silverware Golem, complete), then up to two Imps enter
        // as far as the board has room.
        private static void DiscipleBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!TryDiscardRandomSpell(game, controller)) return;
            SummonImps(game, controller, source, stack, buffed: false);
        }

        // TTN_490t: "Discard a spell to summon two 3/2 Imps with +2 Health and Taunt." Same discard gate; each Imp that
        // enters play receives the printed TTN_960t4e "+2 Health and Taunt." actor, becoming a 3/4 Taunt Demon.
        private static void ForgedDiscipleBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!TryDiscardRandomSpell(game, controller)) return;
            SummonImps(game, controller, source, stack, buffed: true);
        }

        private static bool TryDiscardRandomSpell(Game game, Controller controller)
        {
            var spells = controller.HandZone.Where(p => p.Card.Type == CardType.SPELL && p is Spell).ToArray();
            if (spells.Length == 0) return false;
            var victim = spells.Length == 1 ? spells[0] : spells[game.Random.Next(spells.Length)];
            if (spells.Length > 1) game.OnRandomHappened(true);
            return Generic.DiscardBlock.Invoke(controller, victim);
        }

        private static void SummonImps(Game game, Controller controller, IEntity source, TaskStack stack, bool buffed)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, stack: stack);
            for (int i = 0; i < 2; i++)
            {
                int summonedId = ctx.Summon(FelblazeImpId);
                if (summonedId == 0) break;
                if (!buffed) continue;
                if (game.IdEntityDic.TryGetValue(summonedId, out IPlayable summoned) && summoned is Minion imp
                    && imp.Zone == controller.BoardZone && !imp.IsDead)
                    Generic.AddEnchantmentBlock(game, Cards.FromId(FelInfusionId), (IPlayable)source, imp);
            }
        }

        // TTN_302 / TTN_302t: a DecisionSpellTask recipe of one (base) or two (forged) "Discover a Secret and cast it"
        // steps. Each step opens one semantic Discover over the declared Hunter-Secret pool minus the Secrets already
        // active; the chosen offer is then cast through Generic.CastSpell (free, no play/payment, entering the
        // SecretZone and activating its trigger). The second forged Discover runs only after the first secret has been
        // cast (or has fizzled), so it sees the first pick as active and will not offer it again.
        private static ISimpleTask TrapsPowerTask(int repeats, string key)
        {
            var steps = new List<ISimpleTask>();
            for (int i = 0; i < repeats; i++)
            {
                steps.Add(new DiscoverThenContinueTask(SecretOffers, DiscoverRealRules.PrepareDiscover));
                steps.Add(new CustomTask(CastChosenSecret));
            }
            return new DecisionSpellTask(key, steps.ToArray());
        }

        // Candidate Secrets: every collectible implemented Hunter Secret in the match's pinned pool (the declared
        // SecretPool), except the ones already active for the controller. Up to three distinct identities are offered
        // in a uniformly random order (partial Fisher-Yates using Game.Random, so a fixed seed is reproducible).
        private static Card[] SecretOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var filter = SecretPool();
            var candidates = OfflineCardPools.Candidates(game, controller.HeroClass, filter, source.Card.AssetId,
                    PoolDestination.Hand, sourceClassMask: OfflineCardPools.PrintedClassMask(source.Card), controller: controller)
                .Where(card => card.Type == CardType.SPELL && card.IsSecret && !card.IsQuest
                    && !controller.SecretZone.HasSameCard(card))
                .ToArray();
            candidates = CardIdentity.Distinct(candidates);
            if (candidates.Length <= 3) return candidates;
            var offers = new Card[3];
            for (int i = 0; i < offers.Length; i++)
            {
                int j = i + game.Random.Next(candidates.Length - i);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                offers[i] = candidates[i];
            }
            return offers;
        }

        // Cast the chosen Secret offer (a SETASIDE proxy owned by the Discover) for free, exactly like the legacy
        // ChoiceAction.CAST path: leave SETASIDE, then Generic.CastSpell. CastSpell owns the SecretZone placement,
        // trigger activation, exhaustion and the failed-Secret fizzle when the zone is already full.
        private static void CastChosenSecret(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (!(chosen is Spell secret) || !secret.IsSecret) return;
            if (secret.Zone != null) Generic.RemoveFromZone(controller, secret);
            Generic.CastSpell.Invoke(controller, game, secret, null, 0);
        }

        // TTN_430 / TTN_430t: Discover a copy of a minion in your deck. The shared DeckMinions source samples up to
        // three distinct card identities from the real deck minions, binds each offer to its physical deck entity (no
        // card is removed) and CopyToHand makes one fresh copy in hand. The forged token then copies the delivered
        // card once more ("Get another copy of it"); no choice made (empty deck of minions) means no extra copy.
        private static ISimpleTask CreationProtocolTask(bool forged)
        {
            var steps = new List<ISimpleTask>
            {
                new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions, DiscoverEntityAction.CopyToHand)
            };
            if (forged) steps.Add(new CustomTask(AddAnotherCreationProtocolCopy));
            return new DecisionSpellTask(forged ? "client/TTN_430t/v1" : "client/TTN_430/v1", steps.ToArray());
        }

        private static void AddAnotherCreationProtocolCopy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            // A full hand burns this extra copy through Generic.Copy -> AddHandPhase; the first copy is untouched.
            Generic.Copy(controller, source, chosen, Zone.HAND);
        }

        // TTN_855t: "Resurrect 3 different minions from your class. Set their stats to 2/2."
        private static void TyrsTearsBase(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
            => ResurrectClassMinions(game, controller, source, count: 3);

        // TTN_855: the forged token's "Resurrect 4 different minions from your class. Set their stats to 2/2."
        private static void ForgedTyrsTears(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
            => ResurrectClassMinions(game, controller, source, count: 4);

        // The controller's friendly deaths this game whose printed card is a minion from the controller's class
        // (CardClassRules.IsClassCard: class cards, multi-class cards that list the class, never Neutral) are collapsed
        // to one record per distinct printed identity. When more identities exist than the effect can bring back, the
        // identities are chosen uniformly without replacement and the random event is recorded; otherwise every
        // distinct identity returns. Each chosen death is summoned with the printed TTN_855e1 "Tyrful" 2/2 actor as
        // its entry enchantment, and a full board stops the remaining resurrections.
        private static void ResurrectClassMinions(Game game, Controller controller, IEntity source, int count)
        {
            var distinct = new List<MinionDiedFact>();
            foreach (var death in game.HistoryFacts.Query.FriendlyDeaths(controller.Id))
            {
                Card card = death.Definition.ReadDefinition();
                if (card == null || card.Type != CardType.MINION || !CardClassRules.IsClassCard(card, controller.HeroClass))
                    continue;
                int existing = distinct.FindIndex(prior => prior.Definition.ReadDefinition().IsSameCardAs(card));
                if (existing >= 0) distinct[existing] = death; // keep the latest death record for this identity
                else distinct.Add(death);
            }
            if (distinct.Count == 0) return;
            var chosen = new List<MinionDiedFact>(count);
            if (distinct.Count > count)
            {
                game.OnRandomHappened(true);
                while (chosen.Count < count && distinct.Count > 0)
                {
                    int pick = game.Random.Next(distinct.Count);
                    chosen.Add(distinct[pick]);
                    distinct.RemoveAt(pick);
                }
            }
            else chosen.AddRange(distinct);
            foreach (var death in chosen)
            {
                if (controller.BoardZone.IsFull) break;
                ComplexTask.SummonRecordedDeath(controller, source, death, entryEnchantment: TyrfulId);
            }
        }

        // ---------------------------------------------------------------- printed-data validation

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireMinion(Card card, string id, string name, CardClass cls, Rarity rarity, int cost,
            int attack, int health, int set, bool collectible, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.MINION
                && card.Class == cls && card.Rarity == rarity && card.Cost == cost && card.ATK == attack && card.Health == health
                && (int)card.Set == set && card.Collectible == collectible && card.Text == text,
                id, "minion data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }

        private static void RequireSpell(Card card, string id, string name, CardClass cls, Rarity rarity, int cost,
            int set, int spellSchool, bool collectible, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.SPELL
                && card.Class == cls && card.Rarity == rarity && card.Cost == cost && card.ATK == 0 && card.Health == 0
                && (int)card.Set == set && card.Collectible == collectible && card[GameTag.SPELL_SCHOOL] == spellSchool
                && card.Text == text,
                id, "spell data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }

        private static void RequireEnchant(Card card, string id, string name, CardClass cls, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.ENCHANTMENT
                && card.Class == cls && card.Rarity == Rarity.INVALID && (int)card.Set == Titans && !card.Collectible
                && card[GameTag.SPELL_SCHOOL] == 0 && card.Text == text,
                id, "enchantment data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }
    }
}
