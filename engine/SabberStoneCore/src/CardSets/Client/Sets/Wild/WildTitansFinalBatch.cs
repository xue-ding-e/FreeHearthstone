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
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// TITANS (set 1858) final collectible batch: the last twenty TITANS / Yogg-Saron mini-set gaps.
    ///
    /// Official 37.2.0.258741 zhCN names: 元素激励 (TTN_480), 星辰的学生 (TTN_482), 星辰排列 (TTN_485),
    /// 栽培 (TTN_954), 饥饿的海怪 (TTN_754), 伪信徒 (TTN_484), 牵星短弓 (TTN_088), 天才米米尔隆 (TTN_920),
    /// 符文装饰 (TTN_845), 永恒者尤顿 (TTN_842), 晶石雕像 (TTN_840), 尤格-萨隆的监狱 (TTN_090), 托林尼尔幼龙 (TTN_727),
    /// 血肉诅咒 (YOG_503), 科隆加恩 (TTN_330), 电流导联 (YOG_522), 观察者奥尔加隆 (TTN_717), 混乱吞噬 (TTN_932),
    /// 永恒之火伊格尼斯 (TTN_751), 暮光头领古加尔 (YOG_530).
    /// English names/texts/DBFs/classes/rarities/stats/tags come from facts/violet-hold-2026-09.json.
    /// </summary>
    internal static class WildTitansFinalBatch
    {
        internal const int Titans = 1858;

        internal const string TreantId = "TTN_950t2"; // shared TITANS 2/2 Treant token (WildTitansBatch)
        internal const int TreantDbf = 99806;

        // Private durable bookkeeping (controller tags > 1000 are never published to PowerHistory; Controller._data is
        // cloned and snapshotted; HsSim.Canonical.RecordedState excludes the two controller counters like TTN_459's).
        internal const GameTag FriendlySecretsTriggered = (GameTag)32456; // TTN_088: friendly Secrets triggered this game.
        internal const GameTag LastFirstSpellDrawnTurn = (GameTag)32457;  // TTN_842: global turn of the last "first spell drawn".
        private const GameTag DormantDraws = (GameTag)32458;              // TTN_840e1 helper: draws since the Statue fell asleep.
        private const GameTag SwitchFirstPick = (GameTag)32459;           // TTN_920t7: first chosen minion of the stats swap.

        // The six official Mimiron's Gadgets (hearthstone.wiki.gg Mimiron, the Mastermind "Related cards"): t5..t10.
        internal static readonly string[] GadgetIds =
        {
            "TTN_920t5", "TTN_920t6", "TTN_920t7", "TTN_920t8", "TTN_920t9", "TTN_920t10"
        };

        // TTN_845 Runic Adornment: Discover a spell costing (3) or less from the controller's class + Neutral. Same
        // Standard-scope recipe shape as YOG_507/YOG_476 (in a Wild game the Standard scope is Standard + Wild extras).
        internal static readonly OfflinePoolFilter RunicSpellPool = new OfflinePoolFilter(scope: PoolScope.Standard,
            classMode: PoolClassMode.ControllerAndNeutral, type: CardType.SPELL, maxCost: 3);

        [OfflinePool("TTN_845", 97527)]
        internal static PoolRequirement[] Pools845() => new[]
        {
            new PoolRequirement("spell-cost-3-or-less", RunicSpellPool, new[] { "DEMONHUNTER" })
        };

        internal static readonly string[] VortexIds =
        {
            "TTN_480t", "TTN_480t1", "TTN_480t2", "TTN_480t3", "TTN_480t4", "TTN_480t5", "TTN_480t6", "TTN_480t7"
        };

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

            void Target(Card card, params PlayReq[] reqs) =>
                card.SetPlayRequirements(reqs.ToDictionary(r => r, r => 0));

            void RequireEnchant(Card card, string id, CardClass cls, string name, string text)
            {
                if (card == null || card.AssetId <= 0 || card.Type != CardType.ENCHANTMENT || card.Collectible
                    || (int)card.Set != Titans || card.Class != cls || card.Name != name || card.Text != text)
                    throw new InvalidOperationException("Unexpected printed enchantment: " + id + " got " + card?.Name + "/"
                        + card?.Class + "/" + card?.Type + "/'" + card?.Text + "'");
            }

            // ============================================================ MAGE

            // [TTN_480] 元素激励 (Elemental Inspiration) — dbf 98212, 7-mana Mage Epic spell.
            // For each spell school you have cast this game, summon a 4/5 Vortex with a random Bonus Effect.
            // Distinct completed Player/Repeat casts with a nonzero school decide the count (same ledger as
            // TTN_478 Inquisitive Creation / TTN_085 Wisdom of Norgannon); each summon picks uniformly from the
            // eight official Primordial Vortex tokens TTN_480t..TTN_480t7 (Divine Shield, Taunt, Rush, Windfury,
            // Elusive, Poisonous, Lifesteal, Reborn).
            Add(98212, "TTN_480", card =>
            {
                Require(card, "Elemental Inspiration", CardType.SPELL, CardClass.MAGE, Rarity.EPIC, 7, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.DISCOVER] != 0
                    || card.Text != "[x]For each spell school\nyou have cast this game,\nsummon a 4/5 Vortex with\na random <b>Bonus Effect</b>.@ <i>(@)</i>")
                    throw new InvalidOperationException("Unexpected printed card: TTN_480");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(ElementalInspiration) };
            });

            void Vortex(int dbf, string id, string text, GameTag keyword)
            {
                Add(dbf, id, card =>
                {
                    Require(card, "Primordial Vortex", CardType.MINION, CardClass.MAGE, Rarity.INVALID, 4, 4, 5, false);
                    if (card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.TAUNT] != (keyword == GameTag.TAUNT ? 1 : 0)
                        || card[GameTag.RUSH] != (keyword == GameTag.RUSH ? 1 : 0)
                        || card[GameTag.WINDFURY] != (keyword == GameTag.WINDFURY ? 1 : 0)
                        || card[GameTag.DIVINE_SHIELD] != (keyword == GameTag.DIVINE_SHIELD ? 1 : 0)
                        || card[GameTag.LIFESTEAL] != (keyword == GameTag.LIFESTEAL ? 1 : 0)
                        || card[GameTag.POISONOUS] != (keyword == GameTag.POISONOUS ? 1 : 0)
                        || card[GameTag.REBORN] != (keyword == GameTag.REBORN ? 1 : 0)
                        || card[(GameTag)1211] != (keyword == (GameTag)1211 ? 1 : 0)
                        || !card.IsRace(Race.ELEMENTAL) || card.Text != text)
                        throw new InvalidOperationException("Unexpected printed token: " + id + " (" + card.Name + "/" + card.Text + ")");
                    card.Power = new Power();
                });
            }
            Vortex(98357, "TTN_480t", "<b>Divine Shield</b>", GameTag.DIVINE_SHIELD);
            Vortex(102137, "TTN_480t1", "<b>Taunt</b>", GameTag.TAUNT);
            Vortex(102138, "TTN_480t2", "<b>Rush</b>", GameTag.RUSH);
            Vortex(102139, "TTN_480t3", "<b>Windfury</b>", GameTag.WINDFURY);
            Vortex(102140, "TTN_480t4", "<b>Elusive</b>", (GameTag)1211);
            Vortex(102141, "TTN_480t5", "<b>Poisonous</b>", GameTag.POISONOUS);
            Vortex(102142, "TTN_480t6", "<b>Lifesteal</b>", GameTag.LIFESTEAL);
            Vortex(102143, "TTN_480t7", "<b>Reborn</b>", GameTag.REBORN);

            // ============================================================ PRIEST

            // [TTN_482] 星辰的学生 (Student of the Stars) — dbf 98224, 3-mana Priest Common 4/3.
            // Deathrattle: Shuffle a copy of this into your deck with permanent +3/+3. The official export has no
            // enchant row for TTN_482: like TOY_897 Floppy Hydra, the copy is a fresh deck entity whose printed stats
            // are raised to the dying body's current Attack and maximum Health plus 3 (so the buff is part of the
            // copy's own stats and persists when drawn and played, and its own Deathrattle raises it again).
            Add(98224, "TTN_482", card =>
            {
                Require(card, "Student of the Stars", CardType.MINION, CardClass.PRIEST, Rarity.COMMON, 3, 4, 3);
                if (card[GameTag.DEATHRATTLE] != 1 || card[GameTag.BATTLECRY] != 0
                    || card.Text != "<b>Deathrattle:</b> Shuffle a copy of this into your deck with permanent +3/+3.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_482");
                card.Power = new Power { DeathrattleTask = new CustomTask(StudentOfTheStars) };
            });

            // [TTN_485] 星辰排列 (The Stars Align) — dbf 98253, 3-mana Priest Epic Arcane spell.
            // Transform minions in your hand into ones that cost (3) more. They keep their original Cost.
            // The official TTN_485e1 "Fate of the Stars" actor is the DEEP_999t5e Azerite Shimmer shape: a SET(0)
            // cost enchant whose script tag stores the pre-transform Cost. Each hand minion rolls a uniform
            // implemented match-pool minion with printed Cost == original + 3; with no such bucket it stays unchanged.
            Add(98253, "TTN_485", card =>
            {
                Require(card, "The Stars Align", CardType.SPELL, CardClass.PRIEST, Rarity.EPIC, 3, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 1 || card[GameTag.DISCOVER] != 0
                    || card.Text != "Transform minions in your hand into ones that cost (3) more. <i>(They keep their original Cost.)</i>")
                    throw new InvalidOperationException("Unexpected printed card: TTN_485");
                card.Power = new Power { PowerTask = new CustomTask(StarsAlign) };
            });

            // [TTN_485e1] 上应群星 (Fate of the Stars) — dbf 100166, Neutral noncollectible enchantment: "Cost adjusted."
            Add(100166, "TTN_485e1", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Fate of the Stars" || card.Class != CardClass.NEUTRAL || card.Text != "Cost adjusted.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_485e1 got " + card?.Name + "/" + card?.Text);
                // Script-tag value is the preserved original Cost assigned to the transformed hand minion.
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };
            });

            // [TTN_484] 伪信徒 (False Disciple) — dbf 98252, 2-mana Priest Rare 2/2.
            // Battlecry: Discover a Legendary Priest minion from the past. "From the past" follows GDB_857 Final
            // Frontier / GDB_336: implemented, collectible, Wild-constructed Legendary Priest minions that are not
            // Standard-legal at 37.2 (plus no Neutral cards: the printed class is Priest). Three distinct offers;
            // the chosen card enters hand through the shared Discover recipe.
            Add(98252, "TTN_484", card =>
            {
                Require(card, "False Disciple", CardType.MINION, CardClass.PRIEST, Rarity.RARE, 2, 2, 2);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 0
                    || card.Text != "<b>Battlecry:</b> <b>Discover</b> a <b>Legendary</b> Priest minion from the past.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_484");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TTN_484/v1",
                        new DiscoverThenContinueTask(FalseDiscipleOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(AddDiscoveredCard))
                };
            });

            // ============================================================ DRUID

            // [TTN_954] 栽培 (Cultivation) — dbf 98265, 8-mana Druid Common Nature spell.
            // Give your minions +2/+2. Costs (1) less for each Treant you've summoned this game.
            // The shared TTN_954e "Cultivated" (+2/+2) actor lands on every friendly minion; the in-hand cost aura
            // reads HistoryFacts' MinionSummonedFact ledger for the controller's Treant summons (TITANS Treant token
            // TTN_950t2 or any card carrying the printed Treant tag 2831), floored at zero by the cost manager.
            Add(98265, "TTN_954", card =>
            {
                Require(card, "Cultivation", CardType.SPELL, CardClass.DRUID, Rarity.COMMON, 8, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.DISCOVER] != 0
                    || card.Text != "Give your minions +2/+2. Costs (1) less\nfor each Treant you've summoned this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_954");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("TTN_954e", EntityType.MINIONS),
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Summons()
                        .Count(f => f.ControllerId == p.Controller.Id && f.DefinitionKnown
                            && IsTreantCard(f.Definition.ReadDefinition())))
                };
            });

            // [TTN_954e] 栽树育人 (Cultivated) — dbf 101091, Druid noncollectible Nature enchantment: +2/+2.
            Add(101091, "TTN_954e", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Cultivated" || card.Class != CardClass.DRUID || card[GameTag.SPELL_SCHOOL] != 4
                    || card.Text != "+2/+2")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_954e got " + card?.Name + "/" + card?.Text);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // ============================================================ NEUTRAL

            // [TTN_754] 饥饿的海怪 (Ravenous Kraken) — dbf 98680, 3-mana Neutral Common 2/5 Beast.
            // Battlecry: Destroy a friendly minion. Deathrattle: Summon a copy of it.
            // The Battlecry captures the chosen friendly minion's full board state as a private PayloadRules entry
            // (Generic.Copy preserveCapturedState into SETASIDE, the Expired Merchant / Clutch of Corruption shape)
            // before destroying it; the Deathrattle copies that stored entry back onto the board with its captured
            // stats, damage and enchantments (board space permitting) through the shared Generic.Copy release path.
            Add(98680, "TTN_754", card =>
            {
                Require(card, "Ravenous Kraken", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 2, 5);
                if (!card.IsRace(Race.BEAST) || card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "<b>Battlecry:</b> Destroy\na friendly minion. <b>Deathrattle:</b> Summon a copy of it.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_754");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_FRIENDLY_TARGET, PlayReq.REQ_MINION_TARGET);
                card.Power = new Power
                {
                    PowerTask = new CustomTask(RavenousKrakenBattlecry),
                    DeathrattleTask = new CustomTask(RavenousKrakenDeathrattle)
                };
            });

            // [TTN_754e] 饥饿的海怪 (Ravenous Kraken) — dbf 104536, Neutral noncollectible enchantment: "Destroyed {0}."
            Add(104536, "TTN_754e", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Ravenous Kraken" || card.Class != CardClass.NEUTRAL || card.Text != "Destroyed {0}.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_754e got " + card?.Name + "/" + card?.Text);
                card.Power = new Power();
            });

            // ============================================================ HUNTER

            // [TTN_088] 牵星短弓 (Starstrung Bow) — dbf 97404, 6-mana Hunter Epic 6/2 weapon.
            // Costs (1) less for each friendly Secret that has triggered this game. MoveToGraveYard raises
            // WildEffectHooks.SecretRevealed when a REVEALED Secret leaves play; OnSecretRevealed increments the
            // controller's private counter and the in-hand AdaptiveCostEffect reads it (floored at zero by the manager).
            Add(97404, "TTN_088", card =>
            {
                Require(card, "Starstrung Bow", CardType.WEAPON, CardClass.HUNTER, Rarity.EPIC, 6, 6, 2);
                if (card[GameTag.TRIGGER_VISUAL] != 0 || card[GameTag.DEATHRATTLE] != 0
                    || card.Text != "[x]Costs (1) less for each\n_friendly <b>Secret</b> that has_\n_triggered this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_088");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => Math.Max(0, p.Controller[FriendlySecretsTriggered]))
                };
            });

            // ============================================================ DEMON HUNTER

            // [TTN_845] 符文装饰 (Runic Adornment) — dbf 97527, 2-mana Demon Hunter Epic spell, Discover.
            // Discover a spell that costs (3) or less. Shuffle 2 copies into your deck that Cast When Drawn.
            // The chosen spell enters hand through the shared Discover recipe; two fresh copies of its definition are
            // shuffled into the deck, each carrying the official TTN_845e "Jotun's Haste" Cast-When-Drawn actor
            // (RetainEnchantmentActor). Draw.cs consults WildEffectHooks.DrawnSpellAutoCast for the drawn spell; the
            // chained TryAutoCastDrawnSpell consumes the actor and Draw.cs casts the spell at random enemies and
            // draws a replacement card (the VAC_443 Surfalopod draw-cast-redraw shape).
            Add(97527, "TTN_845", card =>
            {
                Require(card, "Runic Adornment", CardType.SPELL, CardClass.DEMONHUNTER, Rarity.EPIC, 2, 0, 0);
                if (card[GameTag.DISCOVER] != 1 || card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "<b>Discover</b> a spell that costs (3) or less. Shuffle 2 copies into your deck that <b>Cast When Drawn</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_845");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TTN_845/v1",
                        new DiscoverThenContinueTask(RunicSpellPool, recipeDbfId: 97527),
                        new CustomTask(RunicAdornmentPick))
                };
            });

            // [TTN_845e] 尤顿的迅疾 (Jotun's Haste) — dbf 101039, Demon Hunter noncollectible enchantment: Cast When Drawn.
            Add(101039, "TTN_845e", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Jotun's Haste" || card.Class != CardClass.DEMONHUNTER || card.Text != "<b>Cast When Drawn</b>.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_845e got " + card?.Name + "/" + card?.Text);
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // [TTN_845e1] 尤顿的祝福 (Jotun's Blessing) — dbf 105196, Demon Hunter noncollectible enchantment: Cast When Drawn.
            Add(105196, "TTN_845e1", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Jotun's Blessing" || card.Class != CardClass.DEMONHUNTER || card.Text != "<b>Cast When Drawn</b>.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_845e1 got " + card?.Name + "/" + card?.Text);
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // [TTN_842] 永恒者尤顿 (Jotun, the Eternal) — dbf 97478, 5-mana Demon Hunter Legendary 4/5.
            // Battlecry: For the rest of the game, cast a copy of the first spell you draw each turn at enemies.
            // Installs the official TTN_842t1 "Jotun's Swiftness" actor on the caster's hero (once; replaying Jotun
            // does not stack). The actor's friendly DRAW trigger copies the first spell that reaches the hand each
            // global turn and casts it through AutoPlayRules.Play(..., preferEnemies: true).
            Add(97478, "TTN_842", card =>
            {
                Require(card, "Jotun, the Eternal", CardType.MINION, CardClass.DEMONHUNTER, Rarity.LEGENDARY, 5, 4, 5);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 0
                    || card.Text != "[x]<b>Battlecry:</b> For the rest of\nthe game, cast a copy of\nthe first spell you draw\neach turn at enemies.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_842");
                card.Power = new Power { PowerTask = new CustomTask(JotunBattlecry) };
            });

            // [TTN_842t1] 尤顿的迅捷 (Jotun's Swiftness) — dbf 101096, Demon Hunter noncollectible hero actor.
            Add(101096, "TTN_842t1", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Jotun's Swiftness" || card.Class != CardClass.DEMONHUNTER
                    || card.Text != "Casts a copy of the first spell you draw each turn at enemies.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_842t1 got " + card?.Name + "/" + card?.Text);
                card.Power = new Power
                {
                    RetainEnchantmentActor = true,
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(JotunFirstSpellDrawn)
                    }
                };
            });

            // [TTN_840] 晶石雕像 (Crystalline Statue) — dbf 97475, 2-mana Demon Hunter Rare 5/4 Elemental, Rush.
            // Rush. Starts Dormant. After you draw 4 cards, this awakens. The official TTN_840e1 "Still as a Statue"
            // dormant condition enchantment (printed DORMANT_AWAKEN_CONDITION_ENCHANT, script count 4) is the helper
            // created by DormantRules.Make for this intrinsic condition; its friendly DRAW trigger counts successful
            // draws into the controller's hand in the helper's private tag and calls DormantRules.Awaken on the 4th.
            Add(97475, "TTN_840", card =>
            {
                Require(card, "Crystalline Statue", CardType.MINION, CardClass.DEMONHUNTER, Rarity.RARE, 2, 5, 4);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.RUSH] != 1 || card[(GameTag)1652] != 1
                    || card[GameTag.DORMANT] != 0
                    || card.Text != "<b>Rush</b>. Starts <b>Dormant</b>.\nAfter you draw 4 cards,\nthis awakens.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_840");
                card.Dormant = new DormantDefinition(null, "TTN_840e1");
                card.Power = new Power();
            });

            // [TTN_840e1] 静如石像 (Still as a Statue) — dbf 101038, Demon Hunter noncollectible dormant condition.
            Add(101038, "TTN_840e1", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Still as a Statue" || card.Class != CardClass.DEMONHUNTER
                    || card[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] != 1 || card[(GameTag)451] != 4
                    || card.Text != "<b>Dormant</b>. Awaken after you draw @ cards.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_840e1 got " + card?.Name + "/" + card?.Text);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(DormantStatueDraw)
                    }
                };
            });

            // ============================================================ SHAMAN

            // [TTN_727] 托林尼尔幼龙 (Thorignir Drake) — dbf 97738, 7-mana Shaman Rare 6/6 Dragon, Rush.
            // Whenever this attacks, summon two 3/1 Whelps to attack the target first. The ATTACK trigger resolves at
            // attack declaration (before combat, the Turalyon timing); both official TTN_727t Juvenile Thorignir
            // tokens are summoned into free board slots and each living Whelp is forced to attack the declared target
            // through the shared AttackTask. If the Whelps remove the target, the outer attack is cancelled by the
            // engine's normal preparation check; otherwise the Drake's combat proceeds against the surviving target.
            Add(97738, "TTN_727", card =>
            {
                Require(card, "Thorignir Drake", CardType.MINION, CardClass.SHAMAN, Rarity.RARE, 7, 6, 6);
                if (!card.IsRace(Race.DRAGON) || card[GameTag.RUSH] != 1 || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]<b>Rush</b>\nWhenever this attacks,\nsummon two 3/1 Whelps to\nattack the target first.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_727");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(ThorignirAttack)
                    }
                };
            });

            // [TTN_727t] 托林尼尔龙崽 (Juvenile Thorignir) — dbf 97737, 2-mana Shaman noncollectible 3/1 Dragon token.
            Add(97737, "TTN_727t", card =>
            {
                Require(card, "Juvenile Thorignir", CardType.MINION, CardClass.SHAMAN, Rarity.INVALID, 2, 3, 1, false);
                if (!card.IsRace(Race.DRAGON) || card.Text != "")
                    throw new InvalidOperationException("Unexpected printed token: TTN_727t");
                card.Power = new Power();
            });

            // ============================================================ WARLOCK

            // [YOG_503] 血肉诅咒 (Curse of Flesh) — dbf 100887, 1-mana Warlock Rare Shadow spell.
            // Enemy minions cost Health instead of Mana next turn. Attaches the official YOG_503e1 actor to the
            // opponent's hero for the opponent's next turn only (cast turn stored in its script tag; a TURN_END
            // listener on the actor removes it at the end of that turn). CostRules.Quote asks WildEffectHooks.
            // CardCostsHealth for in-hand minion cards of the actor's owner while game.Turn == castTurn + 1, so cards
            // already in hand and cards drawn during that turn both pay Health (CostPaymentKind.Health) instead of Mana.
            Add(100887, "YOG_503", card =>
            {
                Require(card, "Curse of Flesh", CardType.SPELL, CardClass.WARLOCK, Rarity.RARE, 1, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6 || card[GameTag.DISCOVER] != 0
                    || card.Text != "Enemy minions cost Health instead of Mana next turn.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_503");
                card.Power = new Power { PowerTask = new CustomTask(CurseOfFlesh) };
            });

            // [YOG_503e1] 血肉诅咒 (Curse of Flesh) — dbf 101512, Warlock noncollectible enchantment.
            Add(101512, "YOG_503e1", card =>
            {
                if (card == null || card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Curse of Flesh" || card.Class != CardClass.WARLOCK
                    || card.Text != "Your cards cost Health instead of Mana this turn.")
                    throw new InvalidOperationException("Unexpected printed enchantment: YOG_503e1 got " + card?.Name + "/" + card?.Text);
                card.Power = new Power
                {
                    RetainEnchantmentActor = true,
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask(ExpireCurseOfFlesh)
                    }
                };
            });

            // ============================================================ LOCATION

            // [TTN_090] 尤格-萨隆的监狱 (Prison of Yogg-Saron) — dbf 97406, 7-mana Neutral Legendary Location, 3 Durability.
            // Choose a character. Cast 4 random spells (targeting it if possible). The shared LocationActivation takes
            // any character (hero or minion) as its target; the task casts four random spells through the shared
            // CastRandomSpellTask (the engine's Yogg random-cast primitive), passing the chosen character as the
            // preferred target so each spell targets it whenever it is a legal target and otherwise rolls as before.
            Add(97406, "TTN_090", card =>
            {
                Require(card, "Prison of Yogg-Saron", CardType.LOCATION, CardClass.NEUTRAL, Rarity.LEGENDARY, 7, 0, 3);
                if (card[GameTag.DORMANT] != 0 || card[GameTag.COLLECTIBLE] != 1
                    || card.Text != "[x]Choose a character.\nCast 4 random spells\n<i>(targeting it if possible)</i>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_090");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.Character,
                        Task = new CustomTask(PrisonOfYoggSaron)
                    }
                };
            });

            // ============================================================ ROGUE — MIMIRON

            // [TTN_920] 天才米米尔隆 (Mimiron, the Mastermind) — dbf 97078, 3-mana Rogue Legendary 2/5 Mech.
            // After you play a Mech, get a random one of Mimiron's Gadgets. AFTER_PLAY_MINION (friendly) sees every
            // friendly Mech played, including Mimiron himself; the task adds one uniformly random token from the six
            // official gadgets TTN_920t5..TTN_920t10 to the controller's hand (no card on a full hand).
            Add(97078, "TTN_920", card =>
            {
                Require(card, "Mimiron, the Mastermind", CardType.MINION, CardClass.ROGUE, Rarity.LEGENDARY, 3, 2, 5);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.TRIGGER_VISUAL] != 1 || card[GameTag.BATTLECRY] != 0
                    || card.Text != "[x]After you play a Mech,\nget a random one of\nMimiron's Gadgets.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_920");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(MimironGadget)
                    }
                };
            });

            // [TTN_920t5] Mimiron's Coolant — dbf 97690, 0-mana Rogue spell: The next card you play this turn costs (2) less.
            // One-use controller reduction expiring at end of turn; the official one-turn TTN_920e2 "Cooled Down" actor
            // is attached and retired with the rule (CostRules.AddNextCardRule enchantmentId).
            Add(97690, "TTN_920t5", card =>
            {
                Require(card, "Mimiron's Coolant", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 0, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card.Text != "The next card you play this turn costs (2) less.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_920t5");
                card.Power = new Power { PowerTask = new CustomTask(MimironCoolant) };
            });

            // [TTN_920t6] Mimiron's Cloakfield — dbf 97691, 1-mana Rogue spell:
            // Give a friendly minion +3 Attack. It gains Stealth until your next turn.
            // Uses the official TTN_920e1 "+3 Attack" and TTN_920t6e1 "Cloaked" one-turn Stealth actors.
            Add(97691, "TTN_920t6", card =>
            {
                Require(card, "Mimiron's Cloakfield", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "Give a friendly minion +3 Attack.\nIt gains <b>Stealth</b> until\nyour next turn.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_920t6");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
                card.Power = new Power { PowerTask = new CustomTask(MimironCloakfield) };
            });

            // [TTN_920t7] Mimiron's Switch — dbf 97692, 1-mana Rogue spell: Choose two minions. They swap stats.
            // Suspendable recipe with two sequential board-minion selectors (the TOY_101 Huntress group/exclusion shape);
            // the official TTN_920t7e "Body Swap" set-stat actor (script tags: Attack, Health) lands on both bodies.
            Add(97692, "TTN_920t7", card =>
            {
                Require(card, "Mimiron's Switch", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card.Text != "Choose two minions. They swap stats.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_920t7");
                const string group = "ttn-920t7-switch";
                var pick = new SelectorSpec(SelectorSource.Board, SelectorSide.Both, cardType: CardType.MINION,
                    groupKey: group, excludeEarlierPicks: true);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TTN_920t7/v1",
                        new SelectEntityThenContinueTask(pick),
                        new CustomTask(RecordSwitchFirstPick),
                        new SelectEntityThenContinueTask(pick),
                        new CustomTask(SwitchSwapStats))
                };
            });

            // [TTN_920t8] Mimiron's Horn — dbf 97693, 1-mana Rogue spell: Give a minion Taunt and Divine Shield.
            Add(97693, "TTN_920t8", card =>
            {
                Require(card, "Mimiron's Horn", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card.Text != "Give a minion <b>Taunt</b> and <b>Divine Shield</b>.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_920t8");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
                card.Power = new Power { PowerTask = new CustomTask(MimironHorn) };
            });

            // [TTN_920t9] Mimiron's Rewinder — dbf 97694, 1-mana Rogue spell: Return a minion to its owner's hand.
            Add(97694, "TTN_920t9", card =>
            {
                Require(card, "Mimiron's Rewinder", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card.Text != "Return a minion to its owner's hand.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_920t9");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
                card.Power = new Power { PowerTask = new ReturnHandTask(EntityType.TARGET) };
            });

            // [TTN_920t10] Mimiron's Blades — dbf 97695, 1-mana Rogue spell: Deal $3 damage.
            Add(97695, "TTN_920t10", card =>
            {
                Require(card, "Mimiron's Blades", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 1, 0, 0, false);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card.Text != "Deal $3 damage.")
                    throw new InvalidOperationException("Unexpected printed token: TTN_920t10");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power { PowerTask = new DamageTask(3, EntityType.TARGET, spellDmg: true) };
            });

            // [TTN_920e1] Element of Surprise — dbf 97714, Rogue noncollectible enchantment: +3 Attack.
            Add(97714, "TTN_920e1", card =>
            {
                RequireEnchant(card, "TTN_920e1", CardClass.ROGUE, "Element of Surprise", "+3 Attack.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) };
            });
            // [TTN_920e2] Cooled Down — dbf 97715, Rogue noncollectible one-turn cost actor.
            Add(97715, "TTN_920e2", card =>
            {
                RequireEnchant(card, "TTN_920e2", CardClass.ROGUE, "Cooled Down", "The next card you play this turn costs (2) less.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });
            // [TTN_920e3] Cooled Down — dbf 97716, Rogue noncollectible cost actor variant.
            Add(97716, "TTN_920e3", card =>
            {
                RequireEnchant(card, "TTN_920e3", CardClass.ROGUE, "Cooled Down", "Your next card this turn costs (2) less.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });
            // [TTN_920t4e] Reinforced Plating — dbf 97713, Rogue noncollectible enchantment: +3 Health and Taunt.
            Add(97713, "TTN_920t4e", card =>
            {
                RequireEnchant(card, "TTN_920t4e", CardClass.ROGUE, "Reinforced Plating", "+3 Health and <b>Taunt</b>.");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(3), Effects.TauntEff) };
            });
            // [TTN_920t6e1] Cloaked — dbf 105053, Neutral noncollectible one-turn Stealth enchantment.
            Add(105053, "TTN_920t6e1", card =>
            {
                RequireEnchant(card, "TTN_920t6e1", CardClass.NEUTRAL, "Cloaked", "Stealthed until your next turn.");
                card.Power = Power.OneTurnStealthEnchantmentPower;
            });
            // [TTN_920t7e] Body Swap — dbf 105054, Neutral noncollectible set-stat actor (script tags: Attack, Health).
            Add(105054, "TTN_920t7e", card =>
            {
                RequireEnchant(card, "TTN_920t7e", CardClass.NEUTRAL, "Body Swap", "Swapped stats.");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true } };
            });

            // ============================================================ KOLOGARN

            // [TTN_330] 科隆加恩 (Kologarn) — dbf 100929, 8-mana Neutral Legendary 6/10 with Rush.
            // Rush. Whenever this attacks a minion, put it in your hand. Deathrattle: Move any in your hand to your
            // opponent's. The AFTER_ATTACK trigger fires after the combat exchange: a defender that survived is moved
            // from the opponent's board into the controller's hand (the DEEP_021 Shadow Word: Steal bounce-reset shape:
            // remove, Reset(), controller change, hand-entry history) and remembered as a private PayloadRules value on
            // Kologarn. The Deathrattle walks those remembered entity ids and moves any still in the controller's hand
            // to the opponent's hand (bounced-then-replayed cards keep the same entity id, so they are still returned;
            // cards left on the board or dead are not in hand and are skipped).
            Add(100929, "TTN_330", card =>
            {
                Require(card, "Kologarn", CardType.MINION, CardClass.NEUTRAL, Rarity.LEGENDARY, 8, 6, 10);
                if (card[GameTag.RUSH] != 1 || card[GameTag.TRIGGER_VISUAL] != 1 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Rush</b>. Whenever this attacks\na minion, put it in your hand.\n<b>Deathrattle:</b> Move any in your\n__hand to your opponent's.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_330");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(KologarnAfterAttack)
                    },
                    DeathrattleTask = new CustomTask(KologarnDeathrattle)
                };
            });
        }

        // ---------------------------------------------------------------- shared helpers

        private static bool IsTreantCard(Card def) => def != null
            && (def.IsSameCardAs(Cards.FromAssetId(TreantDbf)) || def[(GameTag)2831] != 0 || def.Name == "Treant");

        private static int DistinctSpellSchoolsThisGame(Controller controller) =>
            controller.Game.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == controller.Id && f.Outcome == HistoryCastOutcome.Completed
                    && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat)
                    && f.SpellSchool != 0)
                .Select(f => f.SpellSchool).Distinct().Count();

        // ---------------------------------------------------------------- TTN_480 Elemental Inspiration

        private static void ElementalInspiration(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int schools = DistinctSpellSchoolsThisGame(c);
            for (int i = 0; i < schools && !c.BoardZone.IsFull && g.State == State.RUNNING; i++)
            {
                string token = VortexIds[g.Random.Next(VortexIds.Length)];
                g.OnRandomHappened(true);
                new SummonTask(token).Process(g, c, s, t, stack ?? new TaskStack());
            }
        }

        // ---------------------------------------------------------------- TTN_482 Student of the Stars

        private static void StudentOfTheStars(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion dying)) return;
            int attack = Math.Max(0, dying.AttackDamage) + 3;
            int health = Math.Max(1, dying.BaseHealth) + 3;
            Generic.Copy(c, s, dying, Zone.DECK, initialize: copy =>
            {
                if (copy is Minion minion)
                {
                    minion.AttackDamage = attack;
                    minion.BaseHealth = health;
                    minion.Damage = 0;
                }
            });
        }

        // ---------------------------------------------------------------- TTN_485 The Stars Align

        private static void StarsAlign(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card[] pool = RandomCardTask.GetCardList(s, CardType.MINION, controller: c).ToArray();
            if (pool.Length == 0) return;
            Card enchant = Cards.FromId("TTN_485e1");
            foreach (Minion held in c.HandZone.OfType<Minion>().ToArray())
            {
                if (held.Zone != c.HandZone) continue;
                int originalCost = held.Cost;
                Card[] eligible = pool.Where(candidate => candidate.Cost == originalCost + 3).ToArray();
                if (eligible.Length == 0) continue;
                Card chosen = eligible.Length == 1 ? eligible[0] : eligible[g.Random.Next(eligible.Length)];
                if (eligible.Length > 1) g.OnRandomHappened(true);
                IPlayable transformed = Generic.ChangeEntityBlock(c, held, chosen, true);
                Generic.AddEnchantmentBlock(g, enchant, (IPlayable)s, transformed, originalCost);
            }
        }

        // ---------------------------------------------------------------- TTN_484 False Disciple

        private static Card[] FalseDiscipleOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var candidates = Cards.All.Where(card => card != null && card.Type == CardType.MINION
                && card.Collectible && card.Implemented && card.Class == CardClass.PRIEST
                && card.Rarity == Rarity.LEGENDARY && WildCatalog.IsConstructed(card.Id)
                && !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD));
            Card[] distinct = candidates.GroupBy(card => card.Identity).Select(group => group.First())
                .OrderBy(card => card.AssetId).ToArray();
            if (distinct.Length == 0) return Array.Empty<Card>();
            int take = Math.Min(3, distinct.Length);
            for (int i = 0; i < take; i++)
            {
                int j = i + g.Random.Next(distinct.Length - i);
                (distinct[i], distinct[j]) = (distinct[j], distinct[i]);
            }
            g.OnRandomHappened(true);
            return distinct.Take(take).ToArray();
        }

        private static void AddDiscoveredCard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            if (chosen.Zone != c.HandZone)
            {
                if (!Generic.RemoveFromZone(c, chosen)) return;
                Generic.AddHandPhase(c, chosen);
            }
        }

        // ---------------------------------------------------------------- TTN_754 Ravenous Kraken

        private static void RavenousKrakenBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion kraken) || !(t is Minion victim) || victim.Controller != c
                || victim.Zone != c.BoardZone || victim.IsDead || victim.ToBeDestroyed) return;
            PayloadRules.Store(kraken, 1, victim, PayloadPolicy.Copy | PayloadPolicy.Silence);
            victim.Destroy();
            g.DeathProcessingAndAuraUpdate();
        }

        private static void RavenousKrakenDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion kraken) || kraken.Zone != c.GraveyardZone) return;
            foreach (var stored in PayloadRules.Entries(kraken, 1))
            {
                if (c.BoardZone.IsFull || g.State != State.RUNNING) break;
                Generic.Copy(c, kraken, stored, Zone.PLAY, preserveCapturedState: true);
            }
        }

        // ================================================================ shared hooks

        /// <summary>TTN_088: one friendly Secret was revealed (triggered); raised by MoveToGraveYard.</summary>
        internal static void OnSecretRevealed(Controller controller)
        {
            if (controller == null) return;
            controller[FriendlySecretsTriggered] = controller[FriendlySecretsTriggered] + 1;
        }

        /// <summary>YOG_503: whether the payer's in-hand minion card must be paid with Health this turn.</summary>
        internal static bool CostsHealth(Controller payer, IPlayable source)
        {
            if (payer == null || source?.Card == null || source.Card.Type != CardType.MINION
                || source.Zone != payer.HandZone) return false;
            int turn = payer.Game.Turn;
            foreach (var applied in new[] { payer.AppliedEnchantments, payer.Hero?.AppliedEnchantments })
            {
                if (applied == null || applied.Count == 0) continue;
                for (int i = 0; i < applied.Count; i++)
                    if (applied[i].Card.Id == "YOG_503e1" && applied[i][GameTag.TAG_SCRIPT_DATA_NUM_1] + 1 == turn) return true;
            }
            return false;
        }

        /// <summary>TTN_845: consume the Cast-When-Drawn actor on a just-drawn spell (chained after VAC_443).</summary>
        internal static bool TryAutoCastDrawnSpell(Controller controller, Spell spell)
        {
            if (controller == null || spell?.AppliedEnchantments == null || spell.AppliedEnchantments.Count == 0) return false;
            Enchantment[] actors = spell.AppliedEnchantments
                .Where(e => e.Card.Id == "TTN_845e" || e.Card.Id == "TTN_845e1").ToArray();
            if (actors.Length == 0) return false;
            foreach (var actor in actors) actor.Remove();
            return true;
        }

        // ---------------------------------------------------------------- TTN_845 Runic Adornment

        // The chosen spell enters hand through the normal Discover flow; two fresh copies of its definition are then
        // shuffled into the deck, each prepared with the official TTN_845e Cast-When-Drawn actor before the shuffle.
        private static void RunicAdornmentPick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Controller != c) return;
            Card definition = chosen.Card;
            if (chosen.Zone != c.HandZone)
            {
                if (!Generic.RemoveFromZone(c, chosen)) return;
                Generic.AddHandPhase(c, chosen);
                g.ProcessTasks();
            }
            Card enchant = Cards.FromId("TTN_845e");
            for (int i = 0; i < 2; i++)
            {
                if (c.DeckZone.IsFull || g.State != State.RUNNING) break;
                c.DeckZone.AddGenerated(definition, (IPlayable)s, shuffle: true, prepare: entity =>
                    Generic.AddEnchantmentBlock(g, enchant, (IPlayable)s, entity));
            }
        }

        // ---------------------------------------------------------------- TTN_842 Jotun, the Eternal

        private static void JotunBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is IPlayable self) || c.Hero == null) return;
            if (c.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_842t1") == true
                || c.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_842t1") == true) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_842t1"), self, c.Hero);
        }

        // First spell that reaches the controller's hand each global turn: the private LastFirstSpellDrawnTurn tag
        // remembers the turn of the previous trigger. A copy of the drawn spell is cast through AutoPlayRules.Play
        // with preferEnemies: true; non-spell draws do not consume the turn's first spell.
        private static void JotunFirstSpellDrawn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment actor) || actor.Controller != c || !(actor.Target is Hero hero) || hero != c.Hero) return;
            if (!(t is Spell drawn) || drawn.Controller != c || drawn.Zone != c.HandZone || drawn.ToBeDestroyed) return;
            if (c[LastFirstSpellDrawnTurn] == g.Turn) return;
            c[LastFirstSpellDrawnTurn] = g.Turn;
            var copy = Entity.FromCard(c, drawn.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = actor.Id });
            AutoPlayRules.Play(copy, actor, preferEnemies: true);
        }

        // ---------------------------------------------------------------- TTN_840 Crystalline Statue

        private static void DormantStatueDraw(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment helper) || !(helper.Target is Minion statue)) return;
            // untouchable-ok: membership of the Dormant parent body whose condition helper is listening, not a read of other minions.
            if (statue.Controller != c || statue.Zone != c.BoardZone || statue.IsSilenced || !statue.IsDormant) return;
            if (!(t is IPlayable drawn) || drawn.Controller != c || drawn.Zone != c.HandZone) return;
            int count = helper[DormantDraws] + 1;
            helper[DormantDraws] = count;
            if (count >= 4) DormantRules.Awaken(statue);
        }

        // ---------------------------------------------------------------- TTN_727 Thorignir Drake

        private static bool AttackableTarget(Game g, ICharacter target)
        {
            if (target == null || target.Game != g) return false;
            if (target is Minion m) return m.Zone == m.Controller.BoardZone && !m.IsDead && !m.ToBeDestroyed;
            return target is Hero h && !h.ToBeDestroyed && h.Health > 0;
        }

        private static void ThorignirAttack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion drake) || drake.Zone != c.BoardZone || drake.IsSilenced || drake.IsDead || drake.ToBeDestroyed) return;
            if (!(g.CurrentEventData?.EventTarget is ICharacter target)) return;
            var whelps = new List<Minion>();
            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
            {
                var whelp = (Minion)Entity.FromCard(c, Cards.FromId("TTN_727t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.SummonBlock(g, whelp, c.BoardZone.SlotCount, s);
                whelps.Add(whelp);
            }
            foreach (var whelp in whelps)
            {
                if (g.State != State.RUNNING) break;
                if (whelp.Zone != c.BoardZone || whelp.IsDead || whelp.ToBeDestroyed) continue;
                if (!AttackableTarget(g, target)) break;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, whelp, target, stack ?? new TaskStack());
            }
        }

        // ---------------------------------------------------------------- YOG_503 Curse of Flesh

        private static void CurseOfFlesh(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Controller opponent = c.Opponent;
            if (opponent?.Hero == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("YOG_503e1"), opponent.Hero, opponent.Hero, g.Turn);
            var actor = opponent.Hero.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "YOG_503e1");
            if (actor != null) actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = g.Turn;
        }

        private static void ExpireCurseOfFlesh(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment actor)) return;
            int castTurn = actor[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (castTurn == 0 || g.Turn < castTurn + 1) return;
            actor.Remove();
        }

        // ---------------------------------------------------------------- TTN_090 Prison of Yogg-Saron

        private static void PrisonOfYoggSaron(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            ICharacter preferred = t as ICharacter;
            for (int i = 0; i < 4 && g.State == State.RUNNING; i++)
                new CastRandomSpellTask(preferredTarget: preferred).Process(g, c, s, null, stack ?? new TaskStack());
        }

        // ---------------------------------------------------------------- TTN_920 Mimiron, the Mastermind

        private static void MimironGadget(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion mimiron) || mimiron.IsSilenced || mimiron.IsDead || mimiron.ToBeDestroyed) return;
            // untouchable-ok: membership of the Mimiron body that owns this trigger, not a read of other board minions.
            if (mimiron.Zone != c.BoardZone) return;
            // AFTER_PLAY_MINION passes the played minion as the task target; only friendly Mechs trigger.
            if (!(t is Minion played) || played.Controller != c || !played.Card.IsRace(Race.MECHANICAL)) return;
            // Mimiron's own play is handled by OnMinionPlayed (the AFTER_PLAY_MINION sequence validates only minions
            // already in play when the played minion enters); later friendly Mechs are handled by this trigger.
            if (ReferenceEquals(played, mimiron)) return;
            GiveRandomGadget(g, c, mimiron);
        }

        // TTN_920 self-play: WildEffectHooks.MinionPlayed fires once for the played minion after its Battlecry. Only a
        // played Mimiron itself triggers here; other friendly Mechs are handled by the AFTER_PLAY_MINION trigger above.
        internal static void OnMinionPlayed(Minion minion)
        {
            if (minion == null || minion.Card.Id != "TTN_920" || minion.IsDead || minion.ToBeDestroyed || minion.IsSilenced) return;
            if (!minion.Card.IsRace(Race.MECHANICAL)) return;
            GiveRandomGadget(minion.Game, minion.Controller, minion);
        }

        private static void GiveRandomGadget(Game g, Controller c, IEntity creator)
        {
            if (g.State != State.RUNNING || c.HandZone.IsFull) return;
            string id = GadgetIds[g.Random.Next(GadgetIds.Length)];
            g.OnRandomHappened(true);
            var gadget = Entity.FromCard(c, Cards.FromId(id), new EntityData { [GameTag.DISPLAYED_CREATOR] = creator.Id });
            Generic.AddHandPhase(c, gadget);
        }

        private static void MimironCoolant(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is IPlayable self)) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_920e2"), self, c);
            var actor = c.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "TTN_920e2");
            CostRules.AddNextCardRule(c, reduction: 2, expiryTurn: g.Turn, enchantmentId: actor?.Id ?? 0);
        }

        private static void MimironCloakfield(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion minion) || minion.Controller != c || minion.IsDead || minion.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_920e1"), (IPlayable)s, minion);
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_920t6e1"), (IPlayable)s, minion);
        }

        private static void RecordSwitchFirstPick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is IPlayable spell) spell[SwitchFirstPick] = g.Resolution.CurrentEffect.LastSelectionEntityId;
        }

        private static void SwitchSwapStats(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int first = s is IPlayable spell ? spell[SwitchFirstPick] : 0;
            int second = g.Resolution.CurrentEffect.LastSelectionEntityId;
            if (first == 0 || second == 0 || first == second) return;
            if (!g.IdEntityDic.TryGetValue(first, out var firstEntity) || !(firstEntity is Minion a)
                || a.IsDead || a.ToBeDestroyed) return;
            if (!g.IdEntityDic.TryGetValue(second, out var secondEntity) || !(secondEntity is Minion b)
                || b.IsDead || b.ToBeDestroyed) return;
            int aAttack = a.AttackDamage, aHealth = a.Health, bAttack = b.AttackDamage, bHealth = b.Health;
            if (aAttack == bAttack && aHealth == bHealth) return;
            var actor = Cards.FromId("TTN_920t7e");
            Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, a, bAttack, bHealth);
            Generic.AddEnchantmentBlock(g, actor, (IPlayable)s, b, aAttack, aHealth);
        }

        private static void MimironHorn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion minion) || minion.IsDead || minion.ToBeDestroyed) return;
            minion.HasTaunt = true;
            minion.HasDivineShield = true;
        }

        // ---------------------------------------------------------------- TTN_330 Kologarn

        private static void KologarnAfterAttack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion kologarn) || kologarn.Controller != c || kologarn.IsSilenced || kologarn.IsDead || kologarn.ToBeDestroyed) return;
            if (!(g.CurrentEventData?.EventTarget is Minion defender)) return;
            if (defender.Controller != c.Opponent || defender.IsDead || defender.ToBeDestroyed) return;
            // untouchable-ok: the AFTER_ATTACK defender itself, which must still be on the opponent's board to be taken.
            if (defender.Zone != defender.Controller.BoardZone) return;
            if (c.HandZone.IsFull)
            {
                defender.Destroy();
                return;
            }
            // Remember the stolen card's entity id as a private payload on Kologarn before moving it.
            int key = PayloadRules.Entries(kologarn).Length + 1;
            PayloadRules.StoreValue(kologarn, key, defender.Id, PayloadPolicy.Copy);
            Zone fromZone = defender.Zone.Type;
            if (!Generic.RemoveFromZone.Invoke(defender.Controller, defender)) return;
            defender.Reset();
            defender.Controller = c;
            defender[GameTag.CONTROLLER] = c.PlayerId;
            using var historyReturn = g.Facts.HandEntry(defender, HistoryHandEntryKind.Other, fromZone);
            Generic.AddHandPhase.Invoke(c, defender);
            g.AuraUpdate();
        }

        private static void KologarnDeathrattle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion kologarn) || kologarn.Zone != c.GraveyardZone) return;
            int[] remembered = PayloadRules.Entries(kologarn).Select(e => e[PayloadRules.Value])
                .Where(id => id > 0).Distinct().ToArray();
            if (remembered.Length == 0) return;
            Controller opponent = c.Opponent;
            foreach (var card in c.HandZone.ToArray())
            {
                if (Array.IndexOf(remembered, card.Id) < 0) continue;
                c.HandZone.Remove(card);
                card.Controller = opponent;
                card[GameTag.CONTROLLER] = opponent.PlayerId;
                using var historyReturn = g.Facts.HandEntry(card, HistoryHandEntryKind.Other, Zone.HAND);
                Generic.AddHandPhase.Invoke(opponent, card);
            }
        }
    }
}
