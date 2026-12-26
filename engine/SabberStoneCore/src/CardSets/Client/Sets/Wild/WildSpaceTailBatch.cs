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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// THE_GREAT_DARK_BEYOND (set 1935, SPACE) tail batch: the remaining collectible GDB cards that were still missing
    /// executable scripts after WildSpaceBatch, WildStarshipSpaces and WildSpacePackage. Registered by
    /// <see cref="WildModules"/> as Wild effect modules; every collectible is marked implemented and kept out of the
    /// frozen legacy random pools, and all printed tokens/enchantments are registered as non-collectible.
    ///
    ///  - GDB_343 Perplexing Anomaly (3-mana 2/5 Neutral Elemental): printed Rush, Taunt and "...Stealth?" body.
    ///  - GDB_113 Airlock Breach (6-mana DK spell): summon GDB_113t Unfortunate Soul (5/5 Taunt Undead) and give your
    ///    hero +5 Health (printed GDB_113e "Breached Air"); spend 5 Corpses through CorpseRules.TrySpend to repeat once.
    ///  - GDB_144 Lumia (6-mana 9/9 Paladin Lifesteal): TAKE_DAMAGE listener on both heroes; after any hero takes
    ///    damage it receives the printed one-turn GDB_144e "Lumia's Protection" (Immune) for the rest of the turn.
    ///  - GDB_479 Nebula (9-mana Shaman spell): Discover two 8-Cost minions over the implemented match pool and summon
    ///    each one with Taunt and Elusive (CantBeTargetedBySpells).
    ///  - GDB_857 Final Frontier (7-mana Druid spell): Discover a 10-Cost minion from the past (PoolScope.Past), set
    ///    its Cost to (1) in hand through the shared cost overlay.
    ///  - GDB_851 Astral Phaser (2-mana Druid Choose One spell): GDB_851a Lethal Rays deals $2 to two random enemy
    ///    minions (BT_740 recipe); GDB_851b Stunning Star makes an enemy minion Dormant for 2 turns (GDB_851e Stunned).
    ///  - GDB_842 Gorm the Worldeater (3-mana 12/12 Hunter Beast): Dormant 5 turns through DormantRules with the printed
    ///    GDB_842e2 timer and GDB_842e3 while-dormant listener; at the controller's end of turn destroy the minion in
    ///    the slot to the right to accelerate 2 turns.
    ///  - GDB_448 Murmur (9-mana 6/6 Shaman Elemental): Battlecry minion cards in the controller's hand cost (1)
    ///    (HAND SetCost(1) aura); Battlecry minions played while a living Murmur is in play die after their Battlecry.
    ///  - GDB_873 Lucky Comet (2-mana Rogue spell): Discover a Combo minion and attach the printed GDB_873e "Combo
    ///    Comet" controller actor; the next Combo minion played with Combo active triggers its Combo twice.
    ///  - GDB_129 Doommaiden (4-mana 4/4 Neutral Demon): Battlecry steals a random card from the opponent's deck into
    ///    the controller's hand with the printed GDB_129e "Doom Interrogation"; at the end of that turn, if it is still
    ///    in hand, it is shuffled back into the opponent's deck.
    ///  - GDB_143 Nexus-Prince Shaffar (3-mana 3/3 Neutral Legendary): Spellburst gives a random minion in hand that
    ///    does not already carry Shaffar's effect the printed GDB_143e "Shaffar's Beacon" (+3/+3 and this Spellburst).
    ///    When a minion carrying GDB_143e is played it gains the Spellburst keyword and fires the same hand-grant.
    ///  - GDB_469 Auchenai Death-Speaker (1-mana 1/3 DK Draenei): Reborn listener; after another friendly minion is
    ///    Reborn, summon a copy of the Reborn minion (SummonCopyTask).
    ///  - GDB_116 Eldritch Being (1-mana 1/3 DH): Outcast and Spellburst shuffle the controller's hand into their deck.
    ///
    /// Runtime proofs: tests/engine-proof/SpaceTailProof.cs (`--space-tail-only`).
    /// </summary>
    internal static class WildSpaceTailBatch
    {
        private const int Space = 1935;

        internal const string GormId = "GDB_842";
        internal const string MurmurId = "GDB_448";
        private const string ShaffarBeaconId = "GDB_143e";
        private const string CometActorId = "GDB_873e";
        private const string DoomActorId = "GDB_129e";
        private const string DeathSpeakerId = "GDB_469";

        private const string AirlockTokenId = "GDB_113t";
        private const string AirlockBuffId = "GDB_113e";
        private const string LumiaBuffId = "GDB_144e";
        private const string StunnedId = "GDB_851e";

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

            // ================================================================ GDB_343 Perplexing Anomaly

            // [GDB_343] 混蒙畸体 (Perplexing Anomaly) - 3-mana 2/5 Neutral Rare Elemental:
            // Rush, Taunt, "...Stealth?" (the printed Stealth keyword is simply active; no script needed).
            Add(112084, "GDB_343", card =>
            {
                Require(card, "GDB_343", CardType.MINION, 3, 2, 5, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.Name == "Perplexing Anomaly" && card.IsRace(Race.ELEMENTAL)
                    && card[GameTag.RUSH] == 1 && card[GameTag.TAUNT] == 1 && card[GameTag.STEALTH] == 1
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_343", "Rush/Taunt/Stealth Elemental body");
                card.Power = new Power();
            });

            // ================================================================ GDB_113 Airlock Breach

            // [GDB_113] 气闸破损 (Airlock Breach) - 6-mana DK Rare spell:
            // Summon a 5/5 Undead with Taunt (GDB_113t) and give your hero +5 Health (GDB_113e). Spend 5 Corpses to
            // repeat once; with fewer than 5 available Corpses the spell resolves only its first iteration.
            Add(110880, "GDB_113", card =>
            {
                Require(card, "GDB_113", CardType.SPELL, 6, 0, 0, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card.Name == "Airlock Breach" && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.DISCOVER] == 0
                    && card[GameTag.COLLECTIBLE] == 1, "GDB_113", "Airlock Breach spell");
                card.Power = new Power { PowerTask = new CustomTask(AirlockBreach) };
            });
            // [GDB_113t] 不幸之魂 (Unfortunate Soul) - 5-mana 5/5 DK Undead token with Taunt.
            Add(111679, "GDB_113t", card =>
            {
                Require(card, "GDB_113t", CardType.MINION, 5, 5, 5, CardClass.DEATHKNIGHT, Rarity.INVALID, collectible: false);
                Require(card.Name == "Unfortunate Soul" && card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1
                    && card[GameTag.BATTLECRY] == 0, "GDB_113t", "5/5 Taunt Undead token");
                card.Power = new Power();
            });
            // [GDB_113e] 破损漏气 (Breached Air) - "+5 Health." attached to the controller's hero.
            Add(114614, AirlockBuffId, card =>
            {
                RequireEnchant(card, "GDB_113e", CardClass.DEATHKNIGHT, "Breached Air", "+5 Health.");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(5)) };
            });

            // ================================================================ GDB_144 Lumia

            // [GDB_144] 露米娅 (Lumia) - 6-mana 9/9 Paladin Lifesteal Legendary:
            // After a hero takes damage, they become Immune for the rest of the turn. One TAKE_DAMAGE listener on any
            // character; when the damaged EventTarget is a living hero, attach the printed one-turn GDB_144e actor.
            Add(111918, "GDB_144", card =>
            {
                Require(card, "GDB_144", CardType.MINION, 6, 9, 9, CardClass.PALADIN, Rarity.LEGENDARY);
                Require(card.Name == "Lumia" && card[GameTag.LIFESTEAL] == 1 && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.BATTLECRY] == 0, "GDB_144", "Lifesteal hero-damage listener body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask(LumiaProtect)
                    }
                };
            });
            // [GDB_144e] 露米娅的守护 (Lumia's Protection) - "<b>Immune</b>." one-turn hero enchantment.
            Add(114644, LumiaBuffId, card =>
            {
                RequireEnchant(card, "GDB_144e", CardClass.PALADIN, "Lumia's Protection", "<b>Immune</b>.");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "GDB_144e", "one-turn effect");
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });

            // ================================================================ GDB_479 Nebula

            // [GDB_479] 星云 (Nebula) - 9-mana Shaman Epic Arcane spell:
            // Discover two 8-Cost minions to summon with Taunt and Elusive. Two sequential three-offer Discovers over
            // the implemented match pool's exact-Cost minions (Azerite Ox recipe); each pick is summoned by
            // ChoiceAction.SUMMON and the after-choose task grants Taunt and Elusive to the summoned minion.
            Add(114348, "GDB_479", card =>
            {
                Require(card, "GDB_479", CardType.SPELL, 9, 0, 0, CardClass.SHAMAN, Rarity.EPIC);
                Require(card.Name == "Nebula" && card[GameTag.DISCOVER] == 1 && card[GameTag.SPELL_SCHOOL] == 1,
                    "GDB_479", "Arcane Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(Nebula) };
            });

            // ================================================================ GDB_857 Final Frontier

            // [GDB_857] 究极边境 (Final Frontier) - 7-mana Druid Epic Arcane spell:
            // Discover a 10-Cost minion from the past. Set its Cost to (1). Three distinct offers sampled from the
            // declared PoolScope.Past manifest (class + neutral 10-Cost minions); the chosen card enters hand normally
            // and receives a permanent SET(1) cost overlay.
            Add(111008, "GDB_857", card =>
            {
                Require(card, "GDB_857", CardType.SPELL, 7, 0, 0, CardClass.DRUID, Rarity.EPIC);
                Require(card.Name == "Final Frontier" && card[GameTag.DISCOVER] == 1 && card[GameTag.SPELL_SCHOOL] == 1,
                    "GDB_857", "Arcane Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(FinalFrontier) };
            });

            // ================================================================ GDB_851 Astral Phaser (Choose One)

            // [GDB_851] 星域相变射线 (Astral Phaser) - 2-mana Druid Rare Arcane Choose One spell:
            // Option tokens GDB_851a Lethal Rays / GDB_851b Stunning Star resolve through ChooseOneOptions' default
            // parent+"a"/"b" lookup. The parent only carries the printed tags; branch b alone requires an enemy minion
            // target, so the parent uses REQ_TARGET_IF_AVAILABLE with the enemy-minion restriction (Warmaul precedent).
            Add(110891, "GDB_851", card =>
            {
                Require(card, "GDB_851", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.RARE);
                Require(card.Name == "Astral Phaser" && card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1
                    && card[GameTag.SPELL_SCHOOL] == 1, "GDB_851", "Arcane Choose One spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power();
            });
            // [GDB_851a] 致命射线 (Lethal Rays) - option spell: Deal $2 damage to two random enemy minions.
            Add(113436, "GDB_851a", card =>
            {
                Require(card, "GDB_851a", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.INVALID, collectible: false);
                Require(card.Name == "Lethal Rays" && card[GameTag.SPELL_SCHOOL] == 1 && card[GameTag.CHOOSE_ONE] == 0,
                    "GDB_851a", "Lethal Rays option spell");
                card.Power = new Power
                {
                    // Shared BT_740 recipe: up to two distinct enemy minions, $2 scales with Spell Damage.
                    PowerTask = ComplexTask.DamageRandomTargets(2, EntityType.OP_MINIONS, 2, spellDmg: true)
                };
            });
            // [GDB_851b] 晕击星光 (Stunning Star) - option spell: Choose an enemy minion. It goes Dormant for 2 turns.
            Add(114206, "GDB_851b", card =>
            {
                Require(card, "GDB_851b", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.INVALID, collectible: false);
                Require(card.Name == "Stunning Star" && card[GameTag.SPELL_SCHOOL] == 1 && card[GameTag.CHOOSE_ONE] == 0,
                    "GDB_851b", "Stunning Star option spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(StunningStar) };
            });
            // [GDB_851e] 击晕 (Stunned) - printed 2-turn Dormant condition enchantment (tag 451 = 2).
            Add(113435, StunnedId, card =>
            {
                Require(card.Id == "GDB_851e" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && card.Name == "Stunned" && card.Rarity == Rarity.INVALID && (int)card.Set == Space && !card.Collectible,
                    "GDB_851e", "Stunned Dormant condition enchantment");
                Require(card[(GameTag)451] == 2 && card[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] == 1
                    && card[GameTag.TRIGGER_VISUAL] == 1, "GDB_851e", "2-turn Dormant timer tags");
                card.Power = new Power();
            });

            // ================================================================ GDB_842 Gorm the Worldeater

            // [GDB_842] 吞世巨虫戈姆 (Gorm the Worldeater) - 3-mana 12/12 Hunter Legendary Beast:
            // Dormant for 5 turns. At the end of your turn, destroy the minion to the right of this to awaken 2 turns
            // sooner. DormantRules attaches GDB_842e2 as the printed 5-turn timer and GDB_842e3 as the while-dormant
            // listener; its TURN_END trigger destroys the right neighbour and calls DormantRules.Accelerate(this, 2).
            Add(110870, GormId, card =>
            {
                Require(card, "GDB_842", CardType.MINION, 3, 12, 12, CardClass.HUNTER, Rarity.LEGENDARY);
                Require(card.Name == "Gorm the Worldeater" && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 0
                    && card[GameTag.TRIGGER_VISUAL] == 0, "GDB_842", "Dormant Beast body");
                card.Dormant = new DormantDefinition(5, "GDB_842e2", "GDB_842e3");
                card.Power = new Power();
            });
            // [GDB_842e2] 星体盛宴 (Planetary Feast) - printed 5-turn Dormant timer (tag 451 = 5).
            Add(114227, "GDB_842e2", card =>
            {
                Require(card.Id == "GDB_842e2" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.HUNTER
                    && card.Name == "Planetary Feast" && card.Rarity == Rarity.INVALID && (int)card.Set == Space
                    && !card.Collectible, "GDB_842e2", "Planetary Feast Dormant timer");
                Require(card[(GameTag)451] == 5 && card[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] == 1
                    && card[GameTag.TRIGGER_VISUAL] == 1, "GDB_842e2", "5-turn Dormant timer tags");
                card.Power = new Power();
            });
            // [GDB_842e3] Gorm Eating Enchant - hidden while-dormant listener: end of controller's turn destroy the
            // minion to the right and accelerate Gorm's timer by 2 turns.
            Add(114229, "GDB_842e3", card =>
            {
                Require(card.Id == "GDB_842e3" && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.HUNTER
                    && card.Name == "Gorm Eating Enchant" && card.Rarity == Rarity.INVALID && (int)card.Set == Space
                    && !card.Collectible, "GDB_842e3", "Gorm while-dormant listener");
                Require(card[GameTag.ENCHANTMENT_INVISIBLE] == 1 && card[GameTag.TRIGGER_VISUAL] == 1,
                    "GDB_842e3", "invisible triggering listener");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(GormEndTurn)
                    }
                };
            });

            // ================================================================ GDB_448 Murmur

            // [GDB_448] 摩摩尔 (Murmur) - 9-mana 6/6 Shaman Legendary Elemental:
            // Your Battlecry minions cost (1), but immediately die after being played. The HAND SetCost(1) aura applies
            // to Battlecry minion cards in the controller's hand while Murmur is alive; WildSpaceTailBatch.OnMinionPlayed
            // (chained from FinishMinionPlay) destroys each Battlecry minion after its Battlecry resolved.
            Add(110881, MurmurId, card =>
            {
                Require(card, "GDB_448", CardType.MINION, 9, 6, 6, CardClass.SHAMAN, Rarity.LEGENDARY);
                Require(card.Name == "Murmur" && card.IsRace(Race.ELEMENTAL) && card[GameTag.AURA] == 1
                    && card[GameTag.BATTLECRY] == 0, "GDB_448", "Battlecry-cost aura Elemental body");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card[GameTag.BATTLECRY] == 1)
                    }
                };
            });
            // [GDB_448e] Murmuring - printed invisible "Costs (1)." cost enchantment for completeness.
            Add(119091, "GDB_448e", card =>
            {
                RequireEnchant(card, "GDB_448e", CardClass.NEUTRAL, "Murmuring", "Costs (1).");
                Require(card[GameTag.ENCHANTMENT_INVISIBLE] == 1, "GDB_448e", "invisible cost enchantment");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) };
            });

            // ================================================================ GDB_873 Lucky Comet

            // [GDB_873] 幸运彗星 (Lucky Comet) - 2-mana Rogue Epic spell:
            // Discover a Combo minion. The next one you play triggers its Combo twice. The Discover uses the Combo
            // keyword pool; the after-choose task attaches the printed GDB_873e "Combo Comet" controller actor.
            Add(111292, "GDB_873", card =>
            {
                Require(card, "GDB_873", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.EPIC);
                Require(card.Name == "Lucky Comet" && card[GameTag.DISCOVER] == 1 && card[GameTag.SPELL_SCHOOL] == 0,
                    "GDB_873", "Lucky Comet Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(LuckyComet) };
            });
            // [GDB_873e] 彗星连击 (Combo Comet) - "Your next Combo minion triggers its Combo twice."
            Add(111335, CometActorId, card =>
            {
                RequireEnchant(card, "GDB_873e", CardClass.ROGUE, "Combo Comet", "Your next Combo minion triggers its Combo twice.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // ================================================================ GDB_129 Doommaiden

            // [GDB_129] 末日女武神 (Doommaiden) - 4-mana 4/4 Neutral Epic Demon:
            // Battlecry: Draw a card from your opponent's deck. If you don't play it this turn, put it back. The stolen
            // physical card is transferred to the controller's hand with the printed GDB_129e hand actor; its TURN_END
            // trigger shuffles the still-held card back into the opponent's deck (leaving hand removes the actor).
            Add(111303, "GDB_129", card =>
            {
                Require(card, "GDB_129", CardType.MINION, 4, 4, 4, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.Name == "Doommaiden" && card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.TRIGGER_VISUAL] == 0, "GDB_129", "Demon Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Doommaiden) };
            });
            // [GDB_129e] 末日审讯 (Doom Interrogation) - hand actor: at end of turn return to opponent's deck.
            Add(114405, DoomActorId, card =>
            {
                RequireEnchant(card, "GDB_129e", CardClass.NEUTRAL, "Doom Interrogation",
                    "If not played this turn, return this to your opponent's deck.");
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        // HandZone activates CopyHandTrigger actors with TriggerActivation.PLAY (the actor only exists
                        // while attached to a hand card and is removed on hand exit), so accept both here.
                        TriggerActivation = TriggerActivation.HAND_OR_PLAY,
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ReturnDoomCard)
                    }
                };
            });

            // ================================================================ GDB_143 Nexus-Prince Shaffar

            // [GDB_143] 节点亲王沙法尔 (Nexus-Prince Shaffar) - 3-mana 3/3 Neutral Legendary:
            // Spellburst: Give a minion in your hand +3/+3 and this Spellburst (unless it already has these effects).
            // The Spellburst listener is SpellburstRules.AfterSpell; it picks a random hand minion with no GDB_143e
            // attachment and attaches the printed GDB_143e actor (effects +3/+3 and the same Spellburst when played).
            Add(111915, "GDB_143", card =>
            {
                Require(card, "GDB_143", CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.Name == "Nexus-Prince Shaffar" && card[GameTag.SPELLBURST] == 1
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0, "GDB_143", "Spellburst body");
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(new CustomTask(ShaffarBeacon))
                };
            });
            // [GDB_143e] 沙法尔的道标 (Shaffar's Beacon) - +3/+3 and Spellburst: give a hand minion this enchantment.
            // Stats are the Enchant's AttackHealth_N(3); the Spellburst itself is installed on the played minion by
            // WildSpaceTailBatch.OnMinionPlayed when it enters play carrying this attachment.
            Add(111916, ShaffarBeaconId, card =>
            {
                RequireEnchant(card, "GDB_143e", CardClass.NEUTRAL, "Shaffar's Beacon",
                    "+3/+3 and <b>Spellburst</b>: Give a minion in your hand this enchantment.");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });

            // ================================================================ GDB_469 Auchenai Death-Speaker

            // [GDB_469] 奥金尼亡语者 (Auchenai Death-Speaker) - 1-mana 1/3 DK Epic Draenei:
            // After another friendly minion is Reborn, summon a copy of it. WildEffectHooks.MinionReborn is invoked
            // by Game.ResolveReborns after each Reborn summon; the listener summons a SummonCopyTask copy of it.
            Add(111680, DeathSpeakerId, card =>
            {
                Require(card, "GDB_469", CardType.MINION, 1, 1, 3, CardClass.DEATHKNIGHT, Rarity.EPIC);
                Require(card.Name == "Auchenai Death-Speaker" && card.IsRace(Race.DRAENEI)
                    && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_469", "Draenei Reborn listener body");
                card.Power = new Power();
            });

            // ================================================================ GDB_116 Eldritch Being

            // [GDB_116] 怪异奇物 (Eldritch Being) - 1-mana 1/3 DH Epic:
            // Outcast and Spellburst: Shuffle your hand. Both printed keywords share the shuffle-hand effect: the
            // primary power shuffles when played from an Outcast edge position; the Spellburst trigger shuffles after
            // a friendly spell is cast while the minion is in play.
            Add(110886, "GDB_116", card =>
            {
                Require(card, "GDB_116", CardType.MINION, 1, 1, 3, CardClass.DEMONHUNTER, Rarity.EPIC);
                Require(card.Name == "Eldritch Being" && card[GameTag.OUTCAST] == 1 && card[GameTag.SPELLBURST] == 1
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_116", "Outcast Spellburst body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(EldritchOutcast),
                    Trigger = SpellburstRules.AfterSpell(new CustomTask(EldritchSpellburst))
                };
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

        // ================================================================ GDB_113 Airlock Breach

        // One iteration: summon GDB_113t (board space permitting through SummonTask) and attach GDB_113e (+5 Health)
        // to the controller's hero. Then spend 5 Corpses through CorpseRules.TrySpend to run the iteration once more.
        // Corpse spending is only available when the game enables Corpses (EnableCorpses) and at least 5 are unspent.
        private static void AirlockBreach(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spell = source as IPlayable;
            AirlockIteration(game, controller, source, target, stack);
            if (game.State != State.RUNNING) return;
            if (!controller.Game.EnableCorpses || !CorpseRules.TrySpend(controller, 5, source)) return;
            AirlockIteration(game, controller, source, target, stack);
        }

        private static void AirlockIteration(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new SummonTask(AirlockTokenId).Process(game, controller, source, target, stack ?? new TaskStack());
            Hero hero = controller.Hero;
            if (hero == null || hero.IsDead || hero.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId(AirlockBuffId), source as IPlayable ?? hero, hero);
        }

        // ================================================================ GDB_144 Lumia

        // TAKE_DAMAGE fires for every character (Character.TakeDamage -> TriggerManager.OnDamageTrigger); EventTarget is
        // the damaged character. Only a living hero becomes Immune; the printed GDB_144e is a one-turn effect so it
        // expires at the end of the current turn regardless of which hero was hit.
        private static void LumiaProtect(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // untouchable-ok: listener-owner liveness check; Dormant sleepers are Untouchable and their triggers do not fire.
            if (!(source is Minion lumia) || lumia.Controller != controller || lumia.Zone != controller.BoardZone
                || lumia.IsDead || lumia.ToBeDestroyed || lumia.IsDormant || lumia.IsSilenced) return; // untouchable-ok: listener-owner liveness; sleepers do not fire triggers
            if (game.State != State.RUNNING) return;
            if (!(game.CurrentEventData?.EventTarget is Hero hero)) return;
            if (hero.IsDead || hero.ToBeDestroyed || hero.Health <= 0) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId(LumiaBuffId), lumia, hero);
        }

        // ================================================================ GDB_479 Nebula

        // Two sequential Discovers over the implemented match pool's 8-Cost minions. Discover(offers, ChoiceAction.SUMMON)
        // appends the next prompt to the open choice chain, so the loop opens both prompts before the first answer.
        private static void Nebula(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] pool = RandomCardTask.GetCardList(source, CardType.MINION, controller: controller)
                .Where(card => card.Cost == 8).ToArray();
            if (pool.Length == 0) return;
            for (int i = 0; i < 2 && game.State == State.RUNNING; i++)
            {
                Card[] offers = pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
                if (offers.Length == 0) break;
                if (!new EffectContext(game, controller.Id, source.Id, stack: stack).Discover(offers, ChoiceAction.SUMMON,
                        afterChoose: new CustomTask(NebulaGrant))) break;
            }
        }

        // Applied to each summoned 8-Cost minion: Taunt and Elusive (cannot be targeted by spells or hero powers).
        private static void NebulaGrant(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone
                || minion.IsDead || minion.ToBeDestroyed) return;
            minion.HasTaunt = true;
            minion.CantBeTargetedBySpells = true;
        }

        // ================================================================ GDB_857 Final Frontier

        // Discover a 10-Cost minion from the past. "From the past" = the implemented, Wild-constructed, collectible
        // 10-Cost minions that are not Standard-legal (the caster's class plus Neutral). The generic offline Past
        // manifest only exposes two 10-Cost minions (Deathwing, TID_712), too narrow for a three-offer Discover, so
        // this explicit past pool samples the full printed past catalog; offers are three distinct card identities.
        private static Card[] FinalFrontierPool(Controller controller)
        {
            return Cards.All
                .Where(c => c != null && c.Type == CardType.MINION && c.Cost == 10 && c.Collectible && c.Implemented
                    && WildCatalog.IsConstructed(c.Id) && (c.Class == controller.HeroClass || c.Class == CardClass.NEUTRAL)
                    && !Cards.StandardSets.Contains(c.Set) && !Cards.IsFormatLegal(c, FormatType.FT_STANDARD))
                .GroupBy(c => c.Identity).Select(g => g.OrderBy(c => c.AssetId).First())
                .OrderBy(c => c.AssetId).ToArray();
        }

        private static void FinalFrontier(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] pool = FinalFrontierPool(controller);
            if (pool.Length == 0) return;
            Card[] offers = pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
            if (offers.Length == 0) return;
            new EffectContext(game, controller.Id, source.Id, stack: stack).Discover(offers, ChoiceAction.HAND,
                afterChoose: new CustomTask(FinalFrontierPick));
        }

        // The chosen 10-Cost minion is already in hand; set its Cost to (1) permanently through the cost overlay.
        private static void FinalFrontierPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Playable chosen) || chosen.Controller != controller || chosen.Zone != controller.HandZone) return;
            CostRules.AddModifier(chosen, EffectOperator.SET, 1);
        }

        // ================================================================ GDB_851 Astral Phaser

        // GDB_851b Stunning Star: the targeted enemy minion goes Dormant for 2 turns via the shared DormantRules timer,
        // with the printed GDB_851e "Stunned" condition enchantment carrying tag 451 = 2.
        private static void StunningStar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion enemy) || enemy.Controller != controller.Opponent || enemy.Zone != controller.Opponent.BoardZone
                || enemy.IsDead || enemy.ToBeDestroyed || enemy.Untouchable) return;
            DormantRules.Make(enemy, 2, StunnedId, source as IPlayable ?? controller.Hero);
        }

        // ================================================================ GDB_842 Gorm the Worldeater

        // GDB_842e3 TURN_END listener: while Gorm is still Dormant on its controller's board, destroy the minion in the
        // physical slot immediately to its right (ZonePosition + 1; other dormant/untouchable minions cannot be
        // destroyed) and advance Gorm's timer by 2 turns, awakening immediately when it reaches 0.
        private static void GormEndTurn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment actor) || !(actor.Target is Minion gorm)) return;
            // untouchable-ok: Gorm is the Dormant sleeper this while-dormant listener belongs to; only its own state is read.
            if (gorm.Controller != controller || gorm.Zone != controller.BoardZone || !gorm.IsDormant || gorm.IsDead
                || gorm.ToBeDestroyed) return;
            if (game.State != State.RUNNING) return;
            // untouchable-ok: physical slot lookup around the Dormant Gorm (GetSlot next); the candidate right neighbour is
            // untouchable-ok: separately required below to be awake and destroyable before anything happens to it.
            var board = controller.BoardZone;
            int next = gorm.ZonePosition + 1;
            // Only eating a destroyable minion to the right accelerates the timer; with no right neighbour (or an
            // Untouchable/Dormant one) nothing happens.
            // untouchable-ok: an Untouchable/Dormant right neighbour is exactly the case that must NOT be eaten.
            if (next < 0 || next >= board.SlotCount || !(board.GetSlot(next) is Minion right) || right.IsDead
                || right.ToBeDestroyed || right.Untouchable || right.IsDormant) return; // untouchable-ok: Untouchable/Dormant right neighbour is never eaten
            right.Destroy();
            game.DeathProcessingAndAuraUpdate();
            if (game.State != State.RUNNING) return;
            // untouchable-ok: only the Dormant Gorm's own timer is accelerated after its right neighbour was destroyed.
            if (gorm.Zone == controller.BoardZone && gorm.IsDormant)
                DormantRules.Accelerate(gorm, 2);
        }

        // ================================================================ GDB_873 Lucky Comet

        // Discover a Combo minion (implemented, Wild-constructed collectible Combo minions of the caster's class plus
        // Neutral) and attach the printed GDB_873e controller actor. Offers are three distinct card identities; the
        // EffectContext Discover marks the choice as a real Discover for the history facts.
        private static Card[] LuckyCometPool(Controller controller)
        {
            return Cards.All
                .Where(c => c != null && c.Type == CardType.MINION && c.Collectible && c.Implemented && c[GameTag.COMBO] == 1
                    && WildCatalog.IsConstructed(c.Id) && (c.Class == controller.HeroClass || c.Class == CardClass.NEUTRAL))
                .GroupBy(c => c.Identity).Select(g => g.OrderBy(c => c.AssetId).First())
                .OrderBy(c => c.AssetId).ToArray();
        }

        private static void LuckyComet(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] pool = LuckyCometPool(controller);
            if (pool.Length == 0) return;
            Card[] offers = pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
            if (offers.Length == 0) return;
            new EffectContext(game, controller.Id, source.Id, stack: stack).Discover(offers, ChoiceAction.HAND,
                afterChoose: new CustomTask(GrantCometActor));
        }

        // Attach GDB_873e to the controller: "Your next Combo minion triggers its Combo twice."
        private static void GrantCometActor(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(CometActorId), source as IPlayable ?? controller.Hero, controller);
        }

        /// <summary>
        /// WildEffectHooks.DoubleCombo: called from PlayCard's minion Combo dispatch when a Combo minion is played with
        /// Combo active. While the controller carries a printed GDB_873e actor, every GDB_873e attachment is consumed
        /// and the Combo task runs a second time. Without the actor nothing changes.
        /// </summary>
        internal static bool DoubleCombo(Minion minion)
        {
            if (minion == null || minion.Controller?.AppliedEnchantments == null) return false;
            Card actor = Cards.FromId(CometActorId);
            var applied = minion.Controller.AppliedEnchantments;
            var matches = applied.Where(e => e.Card.IsSameCardAs(actor)).ToArray();
            if (matches.Length == 0) return false;
            foreach (var match in matches) match.Remove();
            return true;
        }

        // ================================================================ GDB_129 Doommaiden

        // Steal one random card from the opponent's deck: remove it from the deck, transfer ownership to the
        // controller, attach the printed GDB_129e hand actor before hand entry (so HandZone.Add activates its
        // CopyHandTrigger) and add it to the controller's hand. A full hand burns the stolen card through the normal
        // hand admission path.
        private static void Doommaiden(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var deck = controller.Opponent.DeckZone.ToArray();
            if (deck.Length == 0) return;
            IPlayable stolen = deck.Length == 1 ? deck[0] : deck[game.Random.Next(deck.Length)];
            if (deck.Length > 1) game.OnRandomHappened(true);
            controller.Opponent.DeckZone.Remove(stolen);
            stolen.Controller = controller;
            stolen[GameTag.CONTROLLER] = controller.PlayerId;
            Generic.AddEnchantmentBlock(game, Cards.FromId(DoomActorId), source as IPlayable ?? controller.Hero, stolen);
            Generic.AddHandPhase.Invoke(controller, stolen);
        }

        // GDB_129e TURN_END (hand) task: the stolen card is still in the thief's hand at the end of the turn, so put it
        // back into its original owner's deck (shuffled). Leaving hand expired the actor via ExpiresOnHandExit; a card
        // that was played (or otherwise left hand) no longer reaches this task.
        private static void ReturnDoomCard(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment actor) || !(actor.Target is IPlayable card)) return;
            Controller thief = card.Controller;
            if (thief == null || card.Zone != thief.HandZone) return;
            Controller owner = thief.Opponent;
            if (owner.DeckZone.IsFull) return;
            var moved = thief.HandZone.Remove(card);
            moved.Reset();
            moved.Controller = owner;
            moved[GameTag.CONTROLLER] = owner.PlayerId;
            if (!Generic.ShuffleIntoDeck(owner, card, moved))
                owner.GraveyardZone.Add(moved);
        }

        // ================================================================ GDB_143 Nexus-Prince Shaffar

        // Spellburst (Shaffar itself, or a minion carrying GDB_143e): give one random hand minion that does not already
        // carry GDB_143e "this effect" — +3/+3 and the same Spellburst — through the printed GDB_143e attachment. When
        // every hand minion already carries it (or there is no minion in hand) nothing happens.
        private static void ShaffarBeacon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card beacon = Cards.FromId(ShaffarBeaconId);
            Minion[] candidates = controller.HandZone.OfType<Minion>()
                .Where(m => m.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(beacon)) != true).ToArray();
            if (candidates.Length == 0) return;
            Minion chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(game, beacon, source as IPlayable ?? controller.Hero, chosen);
        }

        // ================================================================ GDB_469 Auchenai Death-Speaker

        /// <summary>
        /// WildEffectHooks.MinionReborn: called by Game.ResolveReborns after each Reborn minion was summoned. Every
        /// living, unsilenced, awake Auchenai Death-Speaker of the same controller other than the Reborn minion itself
        /// summons a copy of the Reborn minion (SummonCopyTask copies the body and its attachments; the copy enters
        /// with the Reborn minion's current state, so it does not itself Reborn again).
        /// </summary>
        internal static void OnMinionReborn(Minion reborn)
        {
            if (reborn == null || reborn.Game == null || reborn.Game.State != State.RUNNING) return;
            Controller owner = reborn.Controller;
            if (owner?.BoardZone == null || reborn.Zone != owner.BoardZone || reborn.IsDead || reborn.ToBeDestroyed) return;
            Card speaker = Cards.FromId(DeathSpeakerId);
            Minion[] listeners = owner.BoardZone.Interactable
                .Where(m => m.Card.IsSameCardAs(speaker) && !ReferenceEquals(m, reborn) && !m.IsDead && !m.ToBeDestroyed
                    && !m.IsSilenced).ToArray();
            if (listeners.Length == 0) return;
            foreach (var listener in listeners)
            {
                if (owner.BoardZone.IsFull) break;
                // The listener must still be on the board when its triggered effect resolves.
                if (listener.Zone != owner.BoardZone || listener.IsDead || listener.ToBeDestroyed) continue;
                new SummonCopyTask(EntityType.TARGET, false, true).Process(reborn.Game, owner, listener, reborn, new TaskStack());
            }
        }

        // ================================================================ GDB_448 / GDB_143 played-minion hook

        /// <summary>
        /// WildEffectHooks.MinionPlayed: called once from FinishMinionPlay for each minion played from hand (after its
        /// Battlecry resolved and before the post-play death processing / After Play triggers). Two independent rules:
        ///  - GDB_448 Murmur: while its controller has a living, unsilenced, awake Murmur in play, any other Battlecry
        ///    minion is destroyed immediately after being played.
        ///  - GDB_143e Shaffar's Beacon: a minion played while carrying the beacon gains the Spellburst keyword and an
        ///    ancillary Spellburst trigger that runs the same ShaffarBeacon hand-grant after the controller's next spell.
        /// </summary>
        internal static void OnMinionPlayed(Minion minion)
        {
            if (minion == null || minion.Game == null || minion.IsDead || minion.ToBeDestroyed) return;
            Controller controller = minion.Controller;
            if (controller?.BoardZone == null) return;
            Game game = minion.Game;

            // GDB_143e: install the granted Spellburst once the carrier is on the board.
            Card beacon = Cards.FromId(ShaffarBeaconId);
            if (minion.Zone == controller.BoardZone && !minion.IsSilenced && minion[GameTag.SPELLBURST] == 0
                && minion.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(beacon)) == true)
            {
                minion[GameTag.SPELLBURST] = 1;
                var trigger = SpellburstRules.AfterSpell(new CustomTask(ShaffarBeacon));
                trigger.Activate(minion, asAncillary: minion.ActivatedTrigger != null);
            }

            // GDB_448: Battlecry minions die right after being played while a living Murmur is in play.
            // Murmur itself prints no Battlecry, so the plain Battlecry test covers "any other Battlecry minion".
            if (minion.Card[GameTag.BATTLECRY] == 1)
            {
                Card murmur = Cards.FromId(MurmurId);
                bool hasMurmur = controller.BoardZone.Interactable.Any(m => m.Card.IsSameCardAs(murmur)
                    && !m.IsDead && !m.ToBeDestroyed && !m.IsSilenced);
                if (hasMurmur && minion.Zone == controller.BoardZone && !minion.IsDead && !minion.ToBeDestroyed)
                    minion.Destroy();
            }
        }

        // ================================================================ GDB_116 Eldritch Being

        // Shuffle every other card in the controller's hand into their deck (Uniform shuffle through Generic.ShuffleIntoDeck,
        // which also emits the shuffle history and drawn triggers; no cards are drawn). The Eldritch Being itself has
        // already left hand when its primary power runs. A full deck keeps the remaining cards in hand.
        private static void ShuffleHand(Game game, Controller controller, IEntity source)
        {
            if (controller?.HandZone == null) return;
            foreach (var card in controller.HandZone.ToArray())
            {
                if (controller.DeckZone.IsFull) break;
                var moved = controller.HandZone.Remove(card);
                moved.Reset();
                if (!Generic.ShuffleIntoDeck(controller, source as IPlayable ?? controller.Hero, moved))
                {
                    controller.HandZone.Add(moved);
                    break;
                }
            }
        }

        // Outcast branch: only when this minion was actually played from an Outcast edge position.
        private static void EldritchOutcast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING || !(source is IPlayable self) || !OutcastRules.PlayedFromEdge(self)) return;
            ShuffleHand(game, controller, source);
        }

        // Spellburst branch: one-shot after a friendly spell; SpellburstRules has already spent the keyword.
        private static void EldritchSpellburst(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            ShuffleHand(game, controller, source);
        }
    }
}
