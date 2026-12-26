using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Conditions;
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
    /// TITANS (set 1858) remaining ten Titans — Khaz'goroth (Warrior), Norgannon (Mage), Golganneth (Shaman),
    /// Aggramar (Hunter), V-07-TR-0N Prime (Rogue), Sargeras (Warlock), Amitus (Paladin), The Primus (Death Knight),
    /// Argus (Demon Hunter) and Yogg-Saron, Unleashed (Neutral) — with their three ability tokens each and the printed
    /// support tokens/enchantments not already registered by TitanographerOsk / WildForgeBlockedBatch.
    /// Official data: facts/violet-hold-2026-09.json (English names/text/DBF/tags; the 37.0 export predates the
    /// 37.2.0.258741 zhCN rows used for Chinese names/text and the TITANS-only print values, which are identical to the
    /// existing TITANS batches' convention; no id or text is invented here).
    ///
    /// The shared Titan rules live in <see cref="TitanRules"/>: one ability action per turn, each of the three
    /// abilities once per Titan, attack blocked until all three are spent, effective Charge for ability use, Silence
    /// removing abilities, copies keeping the used mask. The ability effects mirror the already-proven
    /// TitanographerOsk variants for the same printed ability scripts; Osk's registered enchantment/token actors
    /// (TTN_415te/t2e/t2e2, TTN_721te/t1e/t2e2, TTN_858t1e/t1e1/t2e1/t3e, TTN_862t1e/t3e, TTN_737e/te/t2,
    /// TTN_075t2e, TTN_960t5, TTN_862t4) and WildForgeBlockedBatch's Felblaze Imp and TTN_960t4e are reused.
    /// </summary>
    internal static class WildTitanAbilitiesBatch
    {
        internal const int Titans = 1858;

        // Norgannon's persistent "an ability has been used, so the other abilities are doubled" flag lives in bit 3 of
        // TitanRules.Used (the low three bits stay the used-ability mask); it is copied by CopyState and reset by Reset.
        private const int DoubledBit = 1 << 3;

        // Already registered elsewhere: TitanographerOsk's ability actors/tokens, WildForgeBlockedBatch's imp actor.
        private const string FelblazeImp = WildForgeBlockedBatch.FelblazeImpId;   // TTN_960t6, 3/2 Demon
        private const string FelInfusion = WildForgeBlockedBatch.FelInfusionId;   // TTN_960t4e, +2 Health and Taunt
        private const string FelInfusionMark = "TTN_960t4e2";                     // "Demons summoned from this ..."
        private const string Infernal = "TTN_960t5";                              // 6/6 Demon, registered by Osk
        private const string PrimusServant = "TTN_737t2";                         // 3/3 Taunt Reborn, registered by Osk
        private const string CrystalElemental = "TTN_862t4";            // 2/2 Taunt Elemental, registered by Osk
        private const string ChaoticTendril = "YOG_514";                          // 1/1 Tendril, registered by ChaoticTendril

        // ---------------------------------------------------------------- common helpers

        private static void Buff(Game g, IEntity source, IEntity target, string id, int amount = 0) =>
            Generic.AddEnchantmentBlock(g, Cards.FromId(id), (IPlayable)source, target, amount);

        /// <summary>Deal 4 damage to a random enemy (enemy hero or an interactable enemy minion), as Attach the Cannons!.</summary>
        private static void DamageRandomEnemy(Game g, Controller c, IEntity source, TaskStack stack, int amount)
        {
            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable)
                .Cast<ICharacter>().Append(c.Opponent.Hero).Where(e => e != null && !e.IsDead).ToArray();
            if (enemies.Length == 0) return;
            ICharacter victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
            if (enemies.Length > 1) g.OnRandomHappened(true);
            new EffectContext(g, c.Id, source.Id, stack: stack).Damage(victim.Id, amount);
        }

        private static Minion RandomOtherFriendly(Game g, Controller c, Minion source)
        {
            var candidates = c.BoardZone.Interactable.Where(m => m.Id != source.Id && !m.IsDead && !m.ToBeDestroyed && !m.Untouchable).ToArray();
            if (candidates.Length == 0) return null;
            if (candidates.Length > 1) g.OnRandomHappened(true);
            return candidates[g.Random.Next(candidates.Length)];
        }

        // ================================================================ TTN_415 卡兹格罗斯
        // "在本随从使用一个技能后，在本回合中获得免疫并随机攻击一个敌方随从。"

        // Heat Treatment (already registered by Osk? no: TTN_415e is ours) = Immune this turn.
        private const string HeatTreatment = "TTN_415e";

        private static readonly ISimpleTask[] KhazgorothAfterAbility =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(s is Minion body) || body.Controller != c || body.Zone != c.BoardZone || body.IsDead || body.ToBeDestroyed) return;
                // "gain Immune this turn and attack a random enemy minion": the immunity precedes the forced attack, so
                // Kaz'goroth deals its Attack to the defender while the retaliation is prevented. No enemy minion means
                // the immunity is still gained and no attack happens.
                Buff(g, body, body, HeatTreatment);
                Minion[] enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable).ToArray();
                if (enemies.Length == 0) return;
                Minion pick = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                if (enemies.Length > 1) g.OnRandomHappened(true);
                var previous = g.CurrentEventData;
                try { Generic.AttackBlock.Invoke(c, body, pick, true, false); }
                finally { g.CurrentEventData = previous; }
            })
        };

        // TTN_415t 泰坦锻造: Gain +2/+2. Draw a weapon. A deck without a weapon still gets the buff and draws nothing.
        private static readonly ISimpleTask[] TitanforgeTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                Buff(g, s, s, "TTN_415te");
                new EffectContext(g, c.Id, s.Id, stack: stack).DrawWhere(card => card.Card.Type == CardType.WEAPON);
            })
        };

        // TTN_415t2 升温回火: Gain +5 Attack. Give your hero +5 Attack this turn (one-turn hero enchantment, not a weapon).
        private static readonly ISimpleTask[] TemperingTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                Buff(g, s, s, "TTN_415t2e");
                Effects.Attack_N(5).ApplyTo(c.Hero, true);
            })
        };

        // TTN_415t3 烈焰之心: Gain +5 Health. Give your hero 5 Armor.
        private static readonly ISimpleTask[] HeartOfFlameTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                Buff(g, s, s, "TTN_415t2e2");
                new ArmorTask(5).Process(g, c, s, t, stack);
            })
        };

        internal static readonly SuspendableTask KhazgorothAbilities = TitanRules.Recipe("engine/titan/khazgoroth/v1", WildCardIds.Khazgoroth, KhazgorothAfterAbility,
            TitanRules.Branch("engine/titan/khazgoroth/titanforge/v1", 0, TitanforgeTasks),
            TitanRules.Branch("engine/titan/khazgoroth/tempering/v1", 1, TemperingTasks),
            TitanRules.Branch("engine/titan/khazgoroth/heart/v1", 2, HeartOfFlameTasks));

        // ================================================================ TTN_075 诺甘农
        // "在本随从使用一个技能后，其他技能的效果翻倍。" The first ability resolves at printed power; afterwards bit 3
        // of TitanRules.Used marks that every remaining (other) ability is doubled: 5 -> 10 damage, enemy cards cost
        // (1) -> (2) more next turn, cast 1 -> 2 random Mage Secrets. A copy keeps the flag; bounce/transform reset it.

        private static readonly ISimpleTask[] NorgannonAfterAbility =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (s is Minion body && body.Controller == c && body.Zone == c.BoardZone && !body.IsDead && !body.ToBeDestroyed)
                    body[TitanRules.Used] |= DoubledBit;
            })
        };

        // TTN_075t 元尊之力: Deal 5 damage to any character (hero or minion), or 10 when doubled.
        private static readonly ISimpleTask[] ProgenitorsPowerTasks =
        {
            new CustomTask((g, c, s, t, stack) => g.Resolution.CurrentEffect.CapturedCandidateIds =
                TitanRules.AnyCharacterTargets(c).Select(e => e.Id).ToArray()),
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.CapturedBoard, SelectorSide.Both, includeHeroes: true)),
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(stack.Playables.LastOrDefault() is IPlayable target)) return;
                bool doubled = (s[TitanRules.Used] & DoubledBit) != 0;
                new EffectContext(g, c.Id, s.Id, stack: stack).Damage(target.Id, doubled ? 10 : 5);
            }, targeted: true)
        };

        // TTN_075t2 远古知识: Enemy cards cost (1) more next turn; doubled, the tax enchantment is attached twice (+2).
        private static readonly ISimpleTask[] AncientKnowledgeTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                bool doubled = (s[TitanRules.Used] & DoubledBit) != 0;
                Buff(g, s, c.Opponent, "TTN_075t2e");
                if (doubled) Buff(g, s, c.Opponent, "TTN_075t2e");
            })
        };

        // TTN_075t3 无限潜能: Cast 1 random Mage Secret, or 2 when doubled. Already-active Secrets are not offered again
        // and a full Secret zone casts no further Secret; the cast is free (AutoPlayRules.Play, not a hand payment).
        private static readonly ISimpleTask[] UnlimitedPotentialTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                int casts = (s[TitanRules.Used] & DoubledBit) != 0 ? 2 : 1;
                for (int i = 0; i < casts; i++) CastRandomMageSecret(g, c, s, stack);
            })
        };

        private static void CastRandomMageSecret(Game g, Controller c, IEntity source, TaskStack stack)
        {
            if (c.SecretZone.IsFull) return;
            Card[] secrets = OfflineCardPools.Candidates(g, c.HeroClass, MageSecrets, 96903, PoolDestination.Other, controller: c)
                .Where(card => !c.SecretZone.HasSameCard(card)).ToArray();
            if (secrets.Length == 0) return;
            Card pick = secrets.Length == 1 ? secrets[0] : secrets[g.Random.Next(secrets.Length)];
            if (secrets.Length > 1) g.OnRandomHappened(true);
            AutoPlayRules.Play(Entity.FromCard(c, pick), source);
        }

        /// <summary>All implemented collectible Mage Secrets in the Wild card pool (not just the Standard/Extra slice).</summary>
        internal static readonly OfflinePoolFilter MageSecrets = new OfflinePoolFilter(scope: PoolScope.Wild, classMode: PoolClassMode.Exact,
            exactClass: CardClass.MAGE, type: CardType.SPELL, keyword: GameTag.SECRET);

        internal static readonly SuspendableTask NorgannonAbilities = TitanRules.Recipe("engine/titan/norgannon/v1", WildCardIds.Norgannon, NorgannonAfterAbility,
            TitanRules.Branch("engine/titan/norgannon/power/v1", 0, ProgenitorsPowerTasks),
            TitanRules.Branch("engine/titan/norgannon/knowledge/v1", 1, AncientKnowledgeTasks),
            TitanRules.Branch("engine/titan/norgannon/potential/v1", 2, UnlimitedPotentialTasks));

        // ================================================================ TTN_800 雷霆之神高戈奈斯
        // Passive: "你每回合使用的第一张法术牌的法力值消耗减少（3）点。" A Restless HAND aura applies -3 to spells in the
        // controller's hand while no spell has been played this turn (the GDB_103 / VAC_435 first-spell window).

        private static Aura FirstSpellAura() => new Aura(AuraType.HAND, Effects.ReduceCost(3))
        {
            Restless = true,
            Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL &&
                p.Controller.CardsPlayedThisTurn.All(card => card.Type != CardType.SPELL))
        };

        // TTN_800t 狂海怒涛: Deal 3 damage to all enemies and restore 6 Health to all friendly characters.
        private static readonly ISimpleTask[] RoaringOceansTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                foreach (var enemy in c.Opponent.BoardZone.Interactable.Where(m => !m.Untouchable).Cast<ICharacter>().Append(c.Opponent.Hero).ToArray())
                    if (enemy != null && !enemy.IsDead) ctx.Damage(enemy.Id, 3);
                foreach (var ally in c.BoardZone.Interactable.Where(m => !m.Untouchable).Cast<ICharacter>().Append(c.Hero).ToArray())
                    if (ally != null && !ally.IsDead) ctx.Heal(ally.Id, 6);
            })
        };

        // TTN_800t2 天空之王: Deal 20 damage to another minion (friendly or enemy, never Golganneth itself).
        private static readonly ISimpleTask[] LordOfSkiesTasks =
        {
            new CustomTask((g, c, s, t, stack) => g.Resolution.CurrentEffect.CapturedCandidateIds =
                TitanRules.AnotherMinionTargets(c, (Minion)s).Select(m => m.Id).ToArray()),
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.CapturedBoard, SelectorSide.Both, cardType: CardType.MINION)),
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(stack.Playables.LastOrDefault() is Minion target) || target.Id == s.Id) return;
                new EffectContext(g, c.Id, s.Id, stack: stack).Damage(target.Id, 20);
            }, targeted: true)
        };

        // TTN_800t3 沙加恩之怒: Draw 3 Overload cards (physical Overload cards in deck, one at a time; non-Overload cards
        // are skipped; fewer than three in deck draws what exists; a full hand burns the drawn card).
        private static readonly ISimpleTask[] ShargahnsWrathTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                for (int i = 0; i < 3; i++)
                {
                    if (!c.DeckZone.Any(card => IsOverloadCard(card))) break;
                    ctx.DrawWhere(IsOverloadCard);
                }
            })
        };

        private static bool IsOverloadCard(IPlayable card) => card.Card.HasOverload || card.Card[GameTag.OVERLOAD] > 0;

        internal static readonly SuspendableTask GolgannethAbilities = TitanRules.Recipe("engine/titan/golganneth/v1", WildCardIds.Golganneth, Array.Empty<ISimpleTask>(),
            TitanRules.Branch("engine/titan/golganneth/oceans/v1", 0, RoaringOceansTasks),
            TitanRules.Branch("engine/titan/golganneth/skies/v1", 1, LordOfSkiesTasks),
            TitanRules.Branch("engine/titan/golganneth/wrath/v1", 2, ShargahnsWrathTasks));

        // ================================================================ TTN_092 复仇者阿格拉玛
        // Battlecry: Equip a 3/3 Taeshalach (TTN_092t). The three abilities grant the equipped weapon the printed
        // TTN_092e / TTN_092e2 / TTN_092e3 enchantments. Without a weapon equipped the ability still resolves
        // (spending its slot/action) and simply grants nothing: none of the three asks for a target or a weapon.
        // TTN_092e is counted by WeaponAttachmentRules.Draws (captured before durability/death removes the weapon);
        // TTN_092e2 is a HERO AFTER_ATTACK trigger on the weapon enchantment; TTN_092e3 is declared as a protection
        // actor (Hero.IsImmune while attacking) and adds +2 weapon Attack.

        private static readonly ISimpleTask[] MaintainOrderTasks =
        {
            TitanRules.Power((g, c, s, t, stack) => GrantWeapon(g, c, s, "TTN_092e"))
        };

        private static readonly ISimpleTask[] CommandingPresenceTasks =
        {
            TitanRules.Power((g, c, s, t, stack) => GrantWeapon(g, c, s, "TTN_092e2"))
        };

        private static readonly ISimpleTask[] SwiftSlashTasks =
        {
            TitanRules.Power((g, c, s, t, stack) => GrantWeapon(g, c, s, "TTN_092e3"))
        };

        private static void GrantWeapon(Game g, Controller c, IEntity source, string enchantmentId)
        {
            Weapon weapon = c.Hero?.Weapon;
            if (weapon == null || weapon.ToBeDestroyed || weapon.Durability <= 0) return;
            Buff(g, source, weapon, enchantmentId);
        }

        private static void SummonEnforcer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // The trigger belongs to TTN_092e2 on the equipped weapon; a full board leaves the attack trigger spent
            // without a summon (the weapon already attacked and the trigger is not queued again).
            if (c.BoardZone.IsFull) return;
            new EffectContext(g, c.Id, s.Id, stack: stack ?? new TaskStack()).Summon("TTN_092e2t");
        }

        internal static readonly SuspendableTask AggramarAbilities = TitanRules.Recipe("engine/titan/aggramar/v1", WildCardIds.Aggramar, Array.Empty<ISimpleTask>(),
            TitanRules.Branch("engine/titan/aggramar/order/v1", 0, MaintainOrderTasks),
            TitanRules.Branch("engine/titan/aggramar/presence/v1", 1, CommandingPresenceTasks),
            TitanRules.Branch("engine/titan/aggramar/slash/v1", 2, SwiftSlashTasks));

        // ================================================================ TTN_721 终极V-07-TR-0N
        // "本随从的技能会在另一个随机友方随从身上重复。" Each ability resolves once with Voltron as the recipient and
        // then repeats in full with one other random friendly minion as the recipient (same buff; the damage / draw
        // clause resolves a second time). With no other friendly minion the repeat does nothing and the ability
        // resolves only once. The repeat target is chosen at ability resolution, excluding Voltron itself.

        private static readonly ISimpleTask[] AttachTheCannonsTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(s is Minion body) || body.Zone != c.BoardZone || body.IsDead || body.ToBeDestroyed) return;
                Minion repeat = RandomOtherFriendly(g, c, body);
                Buff(g, body, body, "TTN_721te");
                DamageRandomEnemy(g, c, body, stack, 4);
                if (repeat == null) return;
                // The repeat is a second, full resolution of the ability on the chosen ally: the same +2/+1 and its
                // own "deal 4 damage to a random enemy" (possibly a different enemy, chosen with the shared RNG).
                if (repeat.Zone == c.BoardZone && !repeat.IsDead && !repeat.ToBeDestroyed) Buff(g, body, repeat, "TTN_721te");
                DamageRandomEnemy(g, c, body, stack, 4);
            })
        };

        private static readonly ISimpleTask[] FullPowerTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(s is Minion body) || body.Zone != c.BoardZone || body.IsDead || body.ToBeDestroyed) return;
                Minion repeat = RandomOtherFriendly(g, c, body);
                Buff(g, body, body, "TTN_721t1e");
                Generic.Draw(c);
                if (repeat == null) return;
                if (repeat.Zone == c.BoardZone && !repeat.IsDead && !repeat.ToBeDestroyed) Buff(g, body, repeat, "TTN_721t1e");
                Generic.Draw(c);
            })
        };

        private static readonly ISimpleTask[] MaximizeDefensesTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(s is Minion body) || body.Zone != c.BoardZone || body.IsDead || body.ToBeDestroyed) return;
                Minion repeat = RandomOtherFriendly(g, c, body);
                Buff(g, body, body, "TTN_721t2e2");
                if (repeat == null) return;
                if (repeat.Zone == c.BoardZone && !repeat.IsDead && !repeat.ToBeDestroyed) Buff(g, body, repeat, "TTN_721t2e2");
            })
        };

        internal static readonly SuspendableTask VoltronAbilities = TitanRules.Recipe("engine/titan/voltron/v1", WildCardIds.Voltron, Array.Empty<ISimpleTask>(),
            TitanRules.Branch("engine/titan/voltron/cannons/v1", 0, AttachTheCannonsTasks),
            TitanRules.Branch("engine/titan/voltron/power/v1", 1, FullPowerTasks),
            TitanRules.Branch("engine/titan/voltron/defenses/v1", 2, MaximizeDefensesTasks));

        // ================================================================ TTN_960 灭世泰坦萨格拉斯
        // Battlecry: open The Twisting Nether (TTN_960t), a 0/1 Untouchable portal that summons two 3/2 Felblaze
        // Imps at the end of its controller's turn. TTN_960t4e2 is the persistent "Legion Invasion!" marker on the
        // controller: while present, every Demon summoned from the Twisting Nether (portal end-of-turn, Inferno!, and
        // future portals opened by another Sargeras) receives TTN_960t4e (+2 Health and Taunt).
        // TTN_960t2 sends all other non-Untouchable minions into the Twisting Nether (removed from the game, no
        // Deathrattles, no graveyard; the portal is Untouchable and stays). TTN_960t3 summons two 6/6 Infernals.

        private const string TheTwistingNether = "TTN_960t";

        private static void PortalEndTurn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion portal) || portal.Controller != c || portal.Zone != c.BoardZone || portal.IsDead || portal.ToBeDestroyed) return;
            bool buffed = LegionInvasionActive(c);
            for (int i = 0; i < 2; i++)
            {
                int id = new EffectContext(g, c.Id, s.Id, stack: stack ?? new TaskStack()).Summon(FelblazeImp);
                if (id == 0) break;
                if (!buffed) continue;
                if (g.IdEntityDic.TryGetValue(id, out IPlayable summoned) && summoned is Minion imp
                    && imp.Controller == c && imp.Zone == c.BoardZone && !imp.IsDead)
                    Buff(g, s, imp, FelInfusion);
            }
        }

        private static bool LegionInvasionActive(Controller c) =>
            c?.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(Cards.FromId(FelInfusionMark))) == true;

        private static void SummonFromTwistingNether(Game g, Controller c, IEntity source, TaskStack stack, string cardId, int count)
        {
            bool buffed = LegionInvasionActive(c);
            for (int i = 0; i < count; i++)
            {
                int id = new EffectContext(g, c.Id, source.Id, stack: stack ?? new TaskStack()).Summon(cardId);
                if (id == 0) break;
                if (!buffed) continue;
                if (g.IdEntityDic.TryGetValue(id, out IPlayable summoned) && summoned is Minion demon
                    && demon.Controller == c && demon.Zone == c.BoardZone && !demon.IsDead)
                    Buff(g, source, demon, FelInfusion);
            }
        }

        // TTN_960t2 打入虚空！: Send all other minions into the Twisting Nether (removed from game, not killed).
        private static readonly ISimpleTask[] ToTheVoidTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                Minion[] victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => m.Id != s.Id && !m.Untouchable && !m.IsDead && !m.ToBeDestroyed).ToArray();
                foreach (Minion minion in victims)
                {
                    Controller owner = minion.Controller;
                    Generic.RemoveMinionFromGame(minion);
                    owner.Game.AuraUpdate();
                }
            })
        };

        // TTN_960t3 地狱火！: Summon two 6/6 Infernals from the Twisting Nether.
        private static readonly ISimpleTask[] InfernoTasks =
        {
            TitanRules.Power((g, c, s, t, stack) => SummonFromTwistingNether(g, c, s, stack, Infernal, 2))
        };

        // TTN_960t4 军团进攻！: Future Demons summoned from the Twisting Nether have +2 Health and Taunt.
        private static readonly ISimpleTask[] LegionInvasionTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!LegionInvasionActive(c)) Buff(g, s, c, FelInfusionMark);
            })
        };

        internal static readonly SuspendableTask SargerasAbilities = TitanRules.Recipe("engine/titan/sargeras/v1", WildCardIds.Sargeras, Array.Empty<ISimpleTask>(),
            TitanRules.Branch("engine/titan/sargeras/void/v1", 0, ToTheVoidTasks),
            TitanRules.Branch("engine/titan/sargeras/inferno/v1", 1, InfernoTasks),
            TitanRules.Branch("engine/titan/sargeras/legion/v1", 2, LegionInvasionTasks));

        // ================================================================ TTN_858 维和者阿米图斯
        // Passive: "你的随从每次受到伤害不会超过2点。" The shared WildEffectHooks.DamageToMinion chain ends in
        // ModifyDamageToMinion below: any damage event hitting a minion whose controller has an unsilenced Amitus in
        // play is capped at 2 after source/Tar Slick multipliers (each hit of a multi-hit or AoE wave is one event).
        // Taunt is printed. Abilities mirror Osk cases 18, 17, 16.

        // TTN_858t1 增援: Draw 2 minions from the deck (random physical minions, skipping non-minions) and set their
        // Attack, Health and Cost to 2 while they are in hand (TTN_858t1e + TTN_858t1e1). A full hand burns them.
        private static readonly ISimpleTask[] ReinforcedTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    Minion[] minions = c.DeckZone.OfType<Minion>().ToArray();
                    if (minions.Length == 0) break;
                    Minion drawn = minions[g.Random.Next(minions.Length)];
                    Generic.Draw(c, drawn);
                    if (drawn.Zone == c.HandZone)
                    {
                        Buff(g, s, drawn, "TTN_858t1e");
                        Buff(g, s, drawn, "TTN_858t1e1");
                    }
                }
            })
        };

        // TTN_858t2 强化: Give your other minions +2/+2 (Amitus itself is excluded).
        private static readonly ISimpleTask[] EmpoweredTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                foreach (Minion ally in c.BoardZone.Interactable.Where(m => m.Id != s.Id && !m.Untouchable && !m.IsDead && !m.ToBeDestroyed).ToArray())
                    Buff(g, s, ally, "TTN_858t2e1");
            })
        };

        // TTN_858t3 平静: Set the Attack and Health of all enemy minions to 2 (TTN_858t3e; damage is cleared by the
        // SetAttack/SetMaxHealth enchantment, as in Osk's proven t16).
        private static readonly ISimpleTask[] PacifiedTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                foreach (Minion enemy in c.Opponent.BoardZone.Interactable.Where(m => !m.Untouchable && !m.IsDead && !m.ToBeDestroyed).ToArray())
                    Buff(g, s, enemy, "TTN_858t3e");
            })
        };

        internal static readonly SuspendableTask AmitusAbilities = TitanRules.Recipe("engine/titan/amitus/v1", WildCardIds.Amitus, Array.Empty<ISimpleTask>(),
            TitanRules.Branch("engine/titan/amitus/reinforced/v1", 0, ReinforcedTasks),
            TitanRules.Branch("engine/titan/amitus/empowered/v1", 1, EmpoweredTasks),
            TitanRules.Branch("engine/titan/amitus/pacified/v1", 2, PacifiedTasks));

        /// <summary>TTN_858 Amitus: minions of the controller with an unsilenced Amitus on the board take at most 2 per hit.</summary>
        internal static int ModifyDamageToMinion(int damage, Minion target)
        {
            if (damage <= 2 || target == null) return damage;
            Controller owner = target.Controller;
            if (owner?.BoardZone == null) return damage;
            if (owner.BoardZone.Interactable.Any(m => m.Card.IsSameCardAs(Cards.FromId(WildCardIds.Amitus)) && m.Controller == owner && m.Zone == owner.BoardZone
                && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed)) return 2;
            return damage;
        }

        // ================================================================ TTN_737 兵主
        // "在本随从使用一个技能后，发现一张对应符文的牌。" After an ability resolves, Discover a Wild Death Knight card
        // whose printed Rune cost includes that ability's Rune (Blood -> TTN_737t, Unholy -> TTN_737t1, Frost ->
        // TTN_737t3), delivered to hand. The Rune pool is the curated set of implemented collectible cards carrying
        // GameTag.COST_BLOOD / COST_FROST / COST_UNHOLY, restricted by the game's regular Discover pool admission.

        private static readonly ConcurrentDictionary<GameTag, OfflinePoolFilter> RuneFilters = new ConcurrentDictionary<GameTag, OfflinePoolFilter>();

        private static OfflinePoolFilter RuneFilter(GameTag rune) => RuneFilters.GetOrAdd(rune, tag =>
            new OfflinePoolFilter(scope: PoolScope.Wild, classMode: PoolClassMode.Any,
                cardIds: Cards.All.Where(card => card[tag] > 0).Select(card => card.Id).ToArray()));

        private static readonly string[] PrimusRuneOrder = { WildCardIds.PrimusBlood, WildCardIds.PrimusUnholy, WildCardIds.PrimusFrost };
        private static readonly GameTag[] PrimusRuneTags = { GameTag.COST_BLOOD, GameTag.COST_UNHOLY, GameTag.COST_FROST };

        private static readonly ISimpleTask[] PrimusAfterAbility =
        {
            new DiscoverThenContinueTask((g, c, s, stack) =>
            {
                int index = stack.Number1 >= 0 && stack.Number1 < PrimusRuneTags.Length ? stack.Number1 : 0;
                // Semantic Discover over the implemented Rune-tagged Wild cards for this ability's Rune.
                return OfflineCardPools.SampleDistinct(g, RuneFilter(PrimusRuneTags[index]), c.HeroClass, 98285, controller: c);
            }, DiscoverRealRules.PrepareDiscover),
            new CustomTask((g, c, s, t, stack) =>
            {
                var chosen = stack.Playables.LastOrDefault();
                if (chosen != null && chosen.Zone == c.SetasideZone)
                    Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            })
        };

        // TTN_737t 鲜血符文: Destroy an enemy minion. This minion and your hero gain its Health (its current Health
        // before destruction, as the Osk precedent proves): TTN_737te carries a scripted +Health amount on both.
        private static readonly ISimpleTask[] RunesOfBloodTasks =
        {
            new CustomTask((g, c, s, t, stack) => g.Resolution.CurrentEffect.CapturedCandidateIds =
                TitanRules.StrikeTargets(c).Select(m => m.Id).ToArray()),
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.CapturedBoard, SelectorSide.Enemy, cardType: CardType.MINION)),
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(stack.Playables.LastOrDefault() is Minion victim)) return;
                if (victim.Controller != c.Opponent || victim.Zone != c.Opponent.BoardZone || victim.IsDead || victim.ToBeDestroyed || victim.Untouchable) return;
                int health = victim.Health;
                victim.Destroy();
                Buff(g, s, s, "TTN_737te", health);
                Buff(g, s, c.Hero, "TTN_737te", health);
            }, targeted: true)
        };

        // TTN_737t1 邪恶符文: Summon two 3/3 Undead with Taunt and Reborn (TTN_737t2), respecting board space.
        private static readonly ISimpleTask[] RunesOfTheUnholyTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                ctx.Summon(PrimusServant);
                ctx.Summon(PrimusServant);
            })
        };

        // TTN_737t3 冰霜符文: Your next spell costs (3) less and has Spell Damage +3 (TTN_737e, already registered
        // and scripted by Osk; attached to the controller and consumed by the next spell).
        private static readonly ISimpleTask[] RunesOfFrostTasks =
        {
            TitanRules.Power((g, c, s, t, stack) => Buff(g, s, c, "TTN_737e"))
        };

        internal static readonly SuspendableTask PrimusAbilities = TitanRules.Recipe("engine/titan/primus/v1", WildCardIds.Primus, PrimusAfterAbility,
            TitanRules.Branch("engine/titan/primus/blood/v1", 0, RunesOfBloodTasks),
            TitanRules.Branch("engine/titan/primus/unholy/v1", 1, RunesOfTheUnholyTasks),
            TitanRules.Branch("engine/titan/primus/frost/v1", 2, RunesOfFrostTasks));

        // ================================================================ TTN_862 翠绿之星阿古斯
        // Passive: "本随从左边的随从均拥有突袭，本随从右边的随从均拥有吸血。" An asymmetric AdjacentAura gives the
        // immediate left neighbour Effects.Rush and the immediate right neighbour Effects.Lifesteal. Board changes
        // recompute both sides (summon, death, movement, silence/death of Argus); a copy carries its own aura.

        /// <summary>All implemented collectible Deathrattle minions legal for the controller's class in Wild (Demon Hunter + Neutral).</summary>
        internal static readonly OfflinePoolFilter DeathrattleMinions = OfflinePoolFilter.Discover(
            type: CardType.MINION, keyword: GameTag.DEATHRATTLE, scope: PoolScope.Wild);

        private static readonly ISimpleTask[] CrystalCarvingTasks =
        {
            // Discover a Deathrattle minion (class + neutral, regular Discover rules) and discount it by 3 in hand.
            // TTN_862t1e "From the Earth" is the Rogue-class printed cost actor registered by TitanographerOsk.
            new DiscoverThenContinueTask(DeathrattleMinions, recipeDbfId: 98344),
            new CustomTask((g, c, s, t, stack) =>
            {
                var chosen = stack.Playables.LastOrDefault();
                if (chosen == null || chosen.Zone != c.SetasideZone) return;
                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_862t1e"), (IPlayable)s, chosen);
                Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            })
        };

        // TTN_862t2 力量展现: Reduce the Cost of all minion cards in your hand by (2).
        private static readonly ISimpleTask[] ShowOfForceTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                foreach (Minion held in c.HandZone.OfType<Minion>().ToArray()) Buff(g, s, held, "TTN_862t3e");
            })
        };

        // TTN_862t3 阿古尼特大军: Summon four 2/2 Elementals with Taunt (Crystal Elemental, already registered by Osk),
        // filling at most the free board slots and preserving existing minions.
        private static readonly ISimpleTask[] ArguniteArmyTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                for (int i = 0; i < 4; i++) ctx.Summon(CrystalElemental);
            })
        };

        internal static readonly SuspendableTask ArgusAbilities = TitanRules.Recipe("engine/titan/argus/v1", WildCardIds.Argus, Array.Empty<ISimpleTask>(),
            TitanRules.Branch("engine/titan/argus/carving/v1", 0, CrystalCarvingTasks),
            TitanRules.Branch("engine/titan/argus/force/v1", 1, ShowOfForceTasks),
            TitanRules.Branch("engine/titan/argus/army/v1", 2, ArguniteArmyTasks));

        // ================================================================ YOG_516 脱困古神尤格-萨隆
        // "在本随从使用一个技能后，随机施放两个法术。" After each ability resolves, cast two random spells through the
        // shared CastRandomSpellTask (the engine's Yogg random-cast primitive: random target, random Choose One,
        // automatic decisions, phase shift/death processing). A spell that ends the game skips the second cast.

        private static readonly ISimpleTask[] YoggAfterAbility =
        {
            new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 2 && g.State == State.RUNNING; i++)
                    new CastRandomSpellTask().Process(g, c, s, null, stack ?? new TaskStack());
            })
        };

        // YOG_516t 混沌统治: Take control of an enemy minion (ControlTask; the chosen target moves to our board with its
        // stats/damage/enchantments intact; a full friendly board cannot take it).
        private static readonly ISimpleTask[] ReignOfChaosTasks =
        {
            new CustomTask((g, c, s, t, stack) => g.Resolution.CurrentEffect.CapturedCandidateIds =
                TitanRules.StrikeTargets(c).Select(m => m.Id).ToArray()),
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.CapturedBoard, SelectorSide.Enemy, cardType: CardType.MINION)),
            TitanRules.Power((g, c, s, t, stack) =>
            {
                if (!(stack.Playables.LastOrDefault() is Minion target) || target.Controller != c.Opponent) return;
                new ControlTask(EntityType.TARGET).Process(g, c, s, target, stack);
            }, targeted: true)
        };

        // YOG_516t2 诱引狂乱: Force each enemy minion to attack a random other enemy minion (the enemy minions fight
        // among themselves; friendly minions are untouched). Attackers act in play order; a dead or removed attacker
        // is skipped; a lone enemy minion has no defender and does nothing; each forced combat runs the real
        // AttackBlock (retaliation, deaths) without consuming the ordinary attack budget.
        private static readonly ISimpleTask[] InduceInsanityTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                Minion[] cohort = c.Opponent.BoardZone.Interactable.Where(m => !m.Untouchable).OrderBy(m => m.OrderOfPlay).ToArray();
                foreach (Minion attacker in cohort)
                {
                    if (attacker.Zone != c.Opponent.BoardZone || attacker.IsDead || attacker.ToBeDestroyed || attacker.Untouchable) continue;
                    Minion[] defenders = c.Opponent.BoardZone.Interactable
                        .Where(m => m.Id != attacker.Id && !m.IsDead && !m.ToBeDestroyed && !m.Untouchable).ToArray();
                    if (defenders.Length == 0) continue;
                    Minion defender = defenders.Length == 1 ? defenders[0] : defenders[g.Random.Next(defenders.Length)];
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, attacker.Controller, attacker, defender, new TaskStack());
                    g.DeathProcessingAndAuraUpdate();
                }
            })
        };

        // YOG_516t3 触须攒聚: Fill your hand with 1/1 Chaotic Tendrils (YOG_514, already registered and implemented).
        private static readonly ISimpleTask[] TentacleSwarmTasks =
        {
            TitanRules.Power((g, c, s, t, stack) =>
            {
                while (!c.HandZone.IsFull)
                    Generic.DrawCard(c, Cards.FromId(ChaoticTendril));
            })
        };

        internal static readonly SuspendableTask YoggAbilities = TitanRules.Recipe("engine/titan/yogg/v1", WildCardIds.Yogg, YoggAfterAbility,
            TitanRules.Branch("engine/titan/yogg/reign/v1", 0, ReignOfChaosTasks),
            TitanRules.Branch("engine/titan/yogg/insanity/v1", 1, InduceInsanityTasks),
            TitanRules.Branch("engine/titan/yogg/swarm/v1", 2, TentacleSwarmTasks));

        // ================================================================ registration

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

            void Body(int dbf, string id, string name, CardType type, CardClass cls, Rarity rarity, int cost, int atk, int health,
                bool collectible, Action<Card> bind = null, bool hideStats = false)
            {
                Add(dbf, id, card =>
                {
                    // Let the owner restore 37.2 printed metadata that the 37.0 facts export lacks before validating.
                    bind?.Invoke(card);
                    if (card == null || card.AssetId != dbf || card.Name != name || card.Type != type || card.Class != cls
                        || card.Rarity != rarity || card.Cost != cost || card.ATK != atk || card.Health != health
                        || card.Collectible != collectible || card.HideStat != hideStats || (int)card.Set != Titans)
                        throw new InvalidOperationException("Unexpected printed card: " + id + " got dbf=" + card?.AssetId
                            + " name=" + card?.Name + " type=" + card?.Type + " class=" + card?.Class + " rarity=" + card?.Rarity
                            + " cost=" + card?.Cost + " atk=" + card?.ATK + " health=" + card?.Health + " collectible=" + card?.Collectible
                            + " hideStats=" + card?.HideStat + " set=" + (int?)card?.Set);
                });
            }

            void Enchant(int dbf, string id, string name, CardClass cls, string text, Action<Card> bind = null)
            {
                Add(dbf, id, card =>
                {
                    if (card == null || card.AssetId != dbf || card.Name != name || card.Type != CardType.ENCHANTMENT
                        || card.Collectible || (int)card.Set != Titans || card.Class != cls || card.Text != text)
                        throw new InvalidOperationException("Unexpected printed enchantment: " + id + " got dbf=" + card?.AssetId
                            + " name=" + card?.Name + " class=" + card?.Class + " type=" + card?.Type + " collectible=" + card?.Collectible
                            + " set=" + (int?)card?.Set + " text=" + card?.Text);
                    bind?.Invoke(card);
                });
            }

            // ------------------------------------------------------------ collectible Titans
            Body(96710, WildCardIds.Khazgoroth, "Khaz'goroth", CardType.MINION, CardClass.WARRIOR, Rarity.LEGENDARY, 6, 4, 5, true,
                card => { card.Power = new Power(); }, hideStats: false);
            Body(96903, WildCardIds.Norgannon, "Norgannon", CardType.MINION, CardClass.MAGE, Rarity.LEGENDARY, 6, 3, 8, true,
                card => { card.Power = new Power(); }, hideStats: false);
            Body(96909, WildCardIds.Golganneth, "Golganneth, the Thunderer", CardType.MINION, CardClass.SHAMAN, Rarity.LEGENDARY, 6, 5, 7, true,
                card => { card.Power = new Power { Aura = FirstSpellAura() }; }, hideStats: false);
            Body(97495, WildCardIds.Aggramar, "Aggramar, the Avenger", CardType.MINION, CardClass.HUNTER, Rarity.LEGENDARY, 6, 3, 7, true,
                card =>
                {
                    if (card[GameTag.BATTLECRY] != 1 || card[TitanRules.Titan] != 1) throw new InvalidOperationException("Unexpected printed card: TTN_092 Battlecry/Titan");
                    card.Power = new Power { PowerTask = new WeaponTask("TTN_092t") };
                }, hideStats: false);
            Body(97642, WildCardIds.Voltron, "V-07-TR-0N Prime", CardType.MINION, CardClass.ROGUE, Rarity.LEGENDARY, 6, 3, 5, true,
                card => { card.Power = new Power(); }, hideStats: false);
            Body(97702, WildCardIds.Sargeras, "Sargeras, the Destroyer", CardType.MINION, CardClass.WARLOCK, Rarity.LEGENDARY, 9, 6, 12, true,
                card =>
                {
                    if (card[GameTag.BATTLECRY] != 1 || card[TitanRules.Titan] != 1 || !card.IsRace(Race.DEMON))
                        throw new InvalidOperationException("Unexpected printed card: TTN_960 Battlecry/Titan/Demon");
                    card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion body) || body.Zone != c.BoardZone) return;
                        if (c.BoardZone.IsFull) return;
                        new EffectContext(g, c.Id, s.Id, stack: stack ?? new TaskStack()).Summon(TheTwistingNether);
                    }) };
                }, hideStats: false);
            Body(98061, WildCardIds.Amitus, "Amitus, the Peacekeeper", CardType.MINION, CardClass.PALADIN, Rarity.LEGENDARY, 7, 1, 8, true,
                card =>
                {
                    if (!card.Taunt || card[TitanRules.Titan] != 1) throw new InvalidOperationException("Unexpected printed card: TTN_858 Taunt/Titan");
                    card.Power = new Power();
                }, hideStats: false);
            Body(98285, WildCardIds.Primus, "The Primus", CardType.MINION, CardClass.DEATHKNIGHT, Rarity.LEGENDARY, 8, 7, 9, true,
                card => { card.Power = new Power(); }, hideStats: false);
            Body(98344, WildCardIds.Argus, "Argus, the Emerald Star", CardType.MINION, CardClass.DEMONHUNTER, Rarity.LEGENDARY, 7, 5, 9, true,
                card =>
                {
                    // Left neighbour: Rush. Right neighbour: Lifesteal. Both keyword effects are attached with the shared
                    // SET operator so an aura grant on a minion that already prints the keyword is removed cleanly.
                    card.Power = new Power { Aura = new AdjacentAura(new IEffect[] { Effects.Rush }, new IEffect[] { Effects.Lifesteal }) };
                }, hideStats: false);
            Body(101033, WildCardIds.Yogg, "Yogg-Saron, Unleashed", CardType.MINION, CardClass.NEUTRAL, Rarity.LEGENDARY, 9, 7, 5, true,
                card => { card.Power = new Power(); }, hideStats: false);

            // ------------------------------------------------------------ TTN_415 卡兹格罗斯 ability tokens + actor
            Body(96715, WildCardIds.KhazgorothTitanforge, "Titanforge", CardType.SPELL, CardClass.WARRIOR, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(96720, WildCardIds.KhazgorothTempering, "Tempering", CardType.SPELL, CardClass.WARRIOR, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(96722, WildCardIds.KhazgorothHeart, "Heart of Flame", CardType.SPELL, CardClass.WARRIOR, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Enchant(101999, HeatTreatment, "Heat Treatment", CardClass.NEUTRAL, "<b>Immune</b> this turn.",
                card => card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } });

            // ------------------------------------------------------------ TTN_075 诺甘农 ability tokens
            // 37.2 zhCN 258741 prints hideStats:true on all three Norgannon ability tokens; the 37.0 facts overlay only
            // lacks HIDE_STATS (tag 402) on these three rows, so restore the printed flag from the newer official export.
            Body(96904, WildCardIds.NorgannonPower, "Progenitor's Power", CardType.SPELL, CardClass.MAGE, Rarity.INVALID, 0, 0, 0, false, card => { card.HideStat = true; card.Power = new Power(); }, hideStats: true);
            Body(96905, WildCardIds.NorgannonKnowledge, "Ancient Knowledge", CardType.SPELL, CardClass.MAGE, Rarity.INVALID, 0, 0, 0, false, card => { card.HideStat = true; card.Power = new Power(); }, hideStats: true);
            Body(96906, WildCardIds.NorgannonPotential, "Unlimited Potential", CardType.SPELL, CardClass.MAGE, Rarity.INVALID, 0, 0, 0, false, card => { card.HideStat = true; card.Power = new Power(); }, hideStats: true);

            // ------------------------------------------------------------ TTN_800 雷霆之神高戈奈斯 ability tokens + cost actor
            Body(96911, WildCardIds.GolgannethOceans, "Roaring Oceans", CardType.SPELL, CardClass.SHAMAN, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(96912, WildCardIds.GolgannethSkies, "Lord of Skies", CardType.SPELL, CardClass.SHAMAN, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(96913, WildCardIds.GolgannethWrath, "Shargahn's Wrath", CardType.SPELL, CardClass.SHAMAN, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Enchant(101937, "TTN_800e2", "Storm of the Titan", CardClass.NEUTRAL, "Costs (3) less.",
                card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });

            // ------------------------------------------------------------ TTN_092 复仇者阿格拉玛 ability tokens, weapon, actors
            Body(97496, "TTN_092t", "Taeshalach", CardType.WEAPON, CardClass.HUNTER, Rarity.INVALID, 3, 3, 3, false, card => card.Power = new Power());
            Body(97519, WildCardIds.AggramarOrder, "Maintain Order", CardType.SPELL, CardClass.HUNTER, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(97520, WildCardIds.AggramarPresence, "Commanding Presence", CardType.SPELL, CardClass.HUNTER, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(97521, WildCardIds.AggramarSlash, "Swift Slash", CardType.SPELL, CardClass.HUNTER, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(97524, "TTN_092e2t", "Vry'kul Enforcer", CardType.MINION, CardClass.HUNTER, Rarity.INVALID, 3, 3, 3, false,
                card =>
                {
                    if (!card.Taunt) throw new InvalidOperationException("Unexpected printed token for enforcer");
                    card.Power = new Power();
                });
            Enchant(97522, "TTN_092e", "Scouring", CardClass.HUNTER, "Draws a card after attacking.",
                card => card.Power = new Power { RetainEnchantmentActor = true });
            Enchant(97523, "TTN_092e2", "Commanding", CardClass.HUNTER, "Summon a 3/3 Enforcer with <b>Taunt</b> after your hero attacks.",
                card => card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(SummonEnforcer)
                    }
                });
            Enchant(97525, "TTN_092e3", "Swiftness", CardClass.HUNTER, "+2 Attack and <b>Immune</b> while attacking.",
                card => card.Power = new Power
                {
                    RetainEnchantmentActor = true,
                    Enchant = new Enchant(Effects.Attack_N(2), new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.SET, 1))
                });
            WeaponAttachmentRules.DeclareDraw(97522);
            WeaponAttachmentRules.DeclareProtection(97525);

            // ------------------------------------------------------------ TTN_721 终极V-07-TR-0N ability tokens (actors from Osk)
            Body(97643, WildCardIds.VoltronCannons, "Attach the Cannons!", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(97645, WildCardIds.VoltronPower, "Full Power!", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(97646, WildCardIds.VoltronDefenses, "Maximize Defenses!", CardType.SPELL, CardClass.ROGUE, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);

            // ------------------------------------------------------------ TTN_960 灭世泰坦萨格拉斯 ability tokens, portal, marker
            Body(97703, TheTwistingNether, "The Twisting Nether", CardType.MINION, CardClass.WARLOCK, Rarity.INVALID, 11, 0, 1, false,
                card =>
                {
                    if (card[GameTag.UNTOUCHABLE] != 1 || card[GameTag.TRIGGER_VISUAL] != 1 || card[TitanRules.Titan] != 0)
                        throw new InvalidOperationException("Unexpected printed token for portal");
                    card.Power = new Power
                    {
                        Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(PortalEndTurn) }
                    };
                }, hideStats: true);
            Body(97706, WildCardIds.SargerasVoid, "To the Void!", CardType.SPELL, CardClass.WARLOCK, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(97708, WildCardIds.SargerasInferno, "Inferno!", CardType.SPELL, CardClass.WARLOCK, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(97709, WildCardIds.SargerasLegion, "Legion Invasion!", CardType.SPELL, CardClass.WARLOCK, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Enchant(105567, FelInfusionMark, "Fel Fueled", CardClass.NEUTRAL, "Demons summoned from this have +2 Health and <b>Taunt</b>.",
                card => card.Power = new Power { RetainEnchantmentActor = true });

            // ------------------------------------------------------------ TTN_858 维和者阿米图斯 ability tokens (actors from Osk)
            Body(98062, WildCardIds.AmitusReinforced, "Reinforced", CardType.SPELL, CardClass.PALADIN, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(98063, WildCardIds.AmitusEmpowered, "Empowered", CardType.SPELL, CardClass.PALADIN, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(98064, WildCardIds.AmitusPacified, "Pacified", CardType.SPELL, CardClass.PALADIN, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);

            // ------------------------------------------------------------ TTN_737 兵主 ability tokens (actors/token from Osk)
            Body(98286, WildCardIds.PrimusBlood, "Runes of Blood", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(98287, WildCardIds.PrimusUnholy, "Runes of the Unholy", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(98289, WildCardIds.PrimusFrost, "Runes of Frost", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);

            // ------------------------------------------------------------ TTN_862 翠绿之星阿古斯 ability tokens (actors/token from Osk)
            Body(98345, WildCardIds.ArgusCarving, "Crystal Carving", CardType.SPELL, CardClass.DEMONHUNTER, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(98346, WildCardIds.ArgusForce, "Show of Force", CardType.SPELL, CardClass.DEMONHUNTER, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(98347, WildCardIds.ArgusArmy, "Argunite Army", CardType.SPELL, CardClass.DEMONHUNTER, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);

            // ------------------------------------------------------------ YOG_516 脱困古神尤格-萨隆 ability tokens
            Body(101035, WildCardIds.YoggReign, "Reign of Chaos", CardType.SPELL, CardClass.NEUTRAL, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(101036, WildCardIds.YoggInsanity, "Induce Insanity", CardType.SPELL, CardClass.NEUTRAL, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
            Body(101037, WildCardIds.YoggSwarm, "Tentacle Swarm", CardType.SPELL, CardClass.NEUTRAL, Rarity.INVALID, 0, 0, 0, false, card => card.Power = new Power(), hideStats: true);
        }
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class WildTitanAbilitiesPools
    {
        // TTN_862 Argus: Crystal Carving opens a regular class+Neutral Deathrattle-minion Discover over the Wild pool.
        [OfflinePool("TTN_862", 98344)]
        internal static PoolRequirement[] ArgusPools() => new[]
        {
            new PoolRequirement("argus-deathrattle", Sets.Wild.WildTitanAbilitiesBatch.DeathrattleMinions, new[] { "DEMONHUNTER" })
        };
    }
}
