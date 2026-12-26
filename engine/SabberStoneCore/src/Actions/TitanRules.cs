using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Titan (TITANS, tag 2772): three activated abilities, each usable once, one action per turn instead of
    /// attacking, effective Charge for using an ability and normal attacks only after all three are spent.
    /// Rules: https://hearthstone.wiki.gg/wiki/Titan. Ability scripts live in WildTitanBatch (Aman'Thul, Eonar) and
    /// WildTitanAbilitiesBatch (the remaining ten Titans); this class owns the shared action budget, the
    /// once-per-ability bitmask and the suspendable ability recipe.
    /// </summary>
    public static class TitanRules
    {
        internal const GameTag Used = (GameTag)33140;
        internal const GameTag Titan = Model.GenerationBans.Titan;
        internal const int AbilityCount = 3;

        private static readonly string[] AmanThulAbilities = { "TTN_429t", WildCardIds.AmanThulStrike, WildCardIds.AmanThulVision };
        private static readonly string[] EonarAbilities = { WildCardIds.EonarGrowth, WildCardIds.EonarHarvest, WildCardIds.EonarFlourish };
        private static readonly string[] KhazgorothAbilities = { WildCardIds.KhazgorothTitanforge, WildCardIds.KhazgorothTempering, WildCardIds.KhazgorothHeart };
        private static readonly string[] NorgannonAbilities = { WildCardIds.NorgannonPower, WildCardIds.NorgannonKnowledge, WildCardIds.NorgannonPotential };
        private static readonly string[] GolgannethAbilities = { WildCardIds.GolgannethOceans, WildCardIds.GolgannethSkies, WildCardIds.GolgannethWrath };
        private static readonly string[] AggramarAbilities = { WildCardIds.AggramarOrder, WildCardIds.AggramarPresence, WildCardIds.AggramarSlash };
        private static readonly string[] VoltronAbilities = { WildCardIds.VoltronCannons, WildCardIds.VoltronPower, WildCardIds.VoltronDefenses };
        private static readonly string[] SargerasAbilities = { WildCardIds.SargerasVoid, WildCardIds.SargerasInferno, WildCardIds.SargerasLegion };
        private static readonly string[] AmitusAbilities = { WildCardIds.AmitusReinforced, WildCardIds.AmitusEmpowered, WildCardIds.AmitusPacified };
        private static readonly string[] PrimusAbilities = { WildCardIds.PrimusBlood, WildCardIds.PrimusUnholy, WildCardIds.PrimusFrost };
        private static readonly string[] ArgusAbilities = { WildCardIds.ArgusCarving, WildCardIds.ArgusForce, WildCardIds.ArgusArmy };
        private static readonly string[] YoggAbilities = { WildCardIds.YoggReign, WildCardIds.YoggInsanity, WildCardIds.YoggSwarm };

        public static bool IsInternalTag(GameTag tag) => tag == Used;

        /// <summary>Ordered ability token ids; empty for a card that is not a supported Titan.</summary>
        public static string[] Catalog(string id) => id switch
        {
            WildCardIds.AmanThul => AmanThulAbilities,
            WildCardIds.Eonar => EonarAbilities,
            WildCardIds.Khazgoroth => KhazgorothAbilities,
            WildCardIds.Norgannon => NorgannonAbilities,
            WildCardIds.Golganneth => GolgannethAbilities,
            WildCardIds.Aggramar => AggramarAbilities,
            WildCardIds.Voltron => VoltronAbilities,
            WildCardIds.Sargeras => SargerasAbilities,
            WildCardIds.Amitus => AmitusAbilities,
            WildCardIds.Primus => PrimusAbilities,
            WildCardIds.Argus => ArgusAbilities,
            WildCardIds.Yogg => YoggAbilities,
            _ => Array.Empty<string>()
        };

        /// <summary>The card still has Titan abilities: the printed marker is present, scripts exist and it is not Silenced.</summary>
        public static bool HasAbilities(Minion source) => source != null && !source.IsSilenced
            && source.Card[Titan] != 0 && Catalog(source.Card.Id).Length == AbilityCount;

        /// <summary>Bitmask of ability slots already used (bits 0, 1 and 2).</summary>
        public static int UsedAbilities(Minion source) => source == null ? 0 : source[Used] & 7;

        public static bool AllAbilitiesUsed(Minion source) => (UsedAbilities(source) & 7) == 7;

        /// <summary>An unsilenced Titan with an ability left cannot attack normally, even when no ability has a legal target.</summary>
        public static bool BlocksAttack(Minion source) => HasAbilities(source) && !AllAbilitiesUsed(source);

        private static bool IsTargetableMinion(Controller owner, Minion minion, bool enemyOnly = false)
        {
            if (owner == null || minion == null || minion.Game != owner.Game) return false;
            if (enemyOnly ? minion.Controller != owner.Opponent : minion.Controller != owner && minion.Controller != owner.Opponent) return false;
            if (minion.Zone != minion.Controller.BoardZone || minion.IsDead || minion.ToBeDestroyed || minion.Untouchable || minion.IsDormant) return false;
            if (!owner.Game.IdEntityDic.TryGetValue(minion.Id, out var actual) || !ReferenceEquals(actual, minion)) return false;
            return minion.Controller == owner || !minion.HasStealth && !minion.IsImmune && !minion.CantBeTargetedByOpponents;
        }

        /// <summary>Shape the Stars: every targetable non-Titan minion, friendly left-to-right then enemy left-to-right.</summary>
        internal static Minion[] ShapeTheStarsTargets(Controller owner) => owner.BoardZone.Concat(owner.Opponent.BoardZone)
            .Where(m => m.Card[Titan] == 0 && IsTargetableMinion(owner, m)).ToArray();

        /// <summary>Strike from History: targetable enemy minions.</summary>
        internal static Minion[] StrikeTargets(Controller owner) => owner.Opponent.BoardZone
            .Where(m => IsTargetableMinion(owner, m, enemyOnly: true)).ToArray();

        /// <summary>Another minion: targetable friendly and enemy minions other than the Titan body itself.</summary>
        internal static Minion[] AnotherMinionTargets(Controller owner, Minion source) => owner.BoardZone.Concat(owner.Opponent.BoardZone)
            .Where(m => m.Id != source.Id && IsTargetableMinion(owner, m)).ToArray();

        /// <summary>Any character: targetable friendly and enemy minions plus the heroes (enemy hero only while targetable).</summary>
        internal static ICharacter[] AnyCharacterTargets(Controller owner)
        {
            var targets = new List<ICharacter>();
            foreach (Minion minion in owner.BoardZone.Concat(owner.Opponent.BoardZone))
                if (IsTargetableMinion(owner, minion)) targets.Add(minion);
            Hero own = owner.Hero;
            if (own != null && !own.IsDead) targets.Add(own);
            Hero enemy = owner.Opponent.Hero;
            if (enemy != null && !enemy.IsDead && !enemy.IsImmune) targets.Add(enemy);
            return targets.ToArray();
        }

        /// <summary>Does the ability at <paramref name="index"/> have everything it needs to be used right now?</summary>
        private static bool AbilityHasTargets(Controller owner, Minion source, int index)
        {
            if (source.Card.IsSameCardAs(Cards.FromId(WildCardIds.AmanThul)))
                return index switch
                {
                    0 => ShapeTheStarsTargets(owner).Length != 0,
                    1 => StrikeTargets(owner).Length >= 2,
                    _ => true
                };
            if (source.Card.IsSameCardAs(Cards.FromId(WildCardIds.Norgannon)))
                return index != 0 || AnyCharacterTargets(owner).Length != 0;
            if (source.Card.IsSameCardAs(Cards.FromId(WildCardIds.Golganneth)))
                return index != 1 || AnotherMinionTargets(owner, source).Length != 0;
            if (source.Card.IsSameCardAs(Cards.FromId(WildCardIds.Primus)))
                return index != 0 || StrikeTargets(owner).Length != 0;
            if (source.Card.IsSameCardAs(Cards.FromId(WildCardIds.Yogg)))
                return index != 0 || StrikeTargets(owner).Length != 0;
            // Eonar's three abilities need no target; any other catalog slot is also unconditional.
            return true;
        }

        /// <summary>Slots that are unused and have legal targets, in catalog order.</summary>
        internal static int[] AvailableIndices(Minion source)
        {
            if (!HasAbilities(source)) return Array.Empty<int>();
            var result = new List<int>(AbilityCount);
            for (int i = 0; i < AbilityCount; i++)
                if ((source[Used] & 1 << i) == 0 && AbilityHasTargets(source.Controller, source, i)) result.Add(i);
            return result.ToArray();
        }

        internal static Card[] AvailableCards(Minion source) =>
            AvailableIndices(source).Select(i => Cards.FromId(Catalog(source.Card.Id)[i])).ToArray();

        /// <summary>Can this Titan start an ability action now? Uses the attack action budget: one per turn, Windfury two, Mega-Windfury four.</summary>
        public static bool CanActivate(Controller owner, Minion source)
        {
            if (owner == null || source == null || source.Game != owner.Game) return false;
            Game game = owner.Game;
            if (game.CurrentPlayer != owner || game.State != State.RUNNING || game.Step != Step.MAIN_ACTION
                || game.Player1.Choice != null || game.Player2.Choice != null || game.Resolution.HasSuspendedEffect
                || source.Controller != owner || source.Zone != owner.BoardZone
                || !game.IdEntityDic.TryGetValue(source.Id, out var actual) || !ReferenceEquals(actual, source)) return false;
            if (!HasAbilities(source) || AllAbilitiesUsed(source) || AvailableIndices(source).Length == 0) return false;
            if (source.CantAttack || source.IsDead || source.ToBeDestroyed || source.Untouchable || source.IsFrozen) return false;
            return source.NumAttacksThisTurn < CombatRules.AttackLimit(source);
        }

        public static bool Activate(Controller owner, Minion source)
        {
            if (!CanActivate(owner, source)) return false;
            owner.Game.Facts.AcceptPlayerAction(source);
            owner.NumOptionsPlayedThisTurn++;
            var recipe = source.Card.Id switch
            {
                WildCardIds.AmanThul => WildCardIds.AmanThulAbilities,
                WildCardIds.Eonar => WildCardIds.EonarAbilities,
                WildCardIds.Khazgoroth => WildCardIds.KhazgorothAbilities,
                WildCardIds.Norgannon => WildCardIds.NorgannonAbilities,
                WildCardIds.Golganneth => WildCardIds.GolgannethAbilities,
                WildCardIds.Aggramar => WildCardIds.AggramarAbilities,
                WildCardIds.Voltron => WildCardIds.VoltronAbilities,
                WildCardIds.Sargeras => WildCardIds.SargerasAbilities,
                WildCardIds.Amitus => WildCardIds.AmitusAbilities,
                WildCardIds.Primus => WildCardIds.PrimusAbilities,
                WildCardIds.Argus => WildCardIds.ArgusAbilities,
                WildCardIds.Yogg => WildCardIds.YoggAbilities,
                _ => throw new InvalidOperationException("Unknown Titan.")
            };
            recipe.Process(owner.Game, owner, source, source, new TaskStack());
            return true;
        }

        internal static SuspendableTask Recipe(string key, string titanId, ISimpleTask[] afterAbility, params ISimpleTask[] branches) =>
            StateTaskList.Suspendable(key, new ISimpleTask[]
            {
                // Choose one of the still unused abilities that has legal targets. The offer is a STACK choice so the
                // picked ability entity is available to the next step, exactly like the Old God ability recipe.
                new DiscoverThenContinueTask((g, c, s, stack) => s is Minion body ? AvailableCards(body) : Array.Empty<Card>()),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var body = (Minion)s;
                    var ability = stack.Playables.LastOrDefault();
                    if (ability == null) return;
                    stack.Number1 = Array.IndexOf(Catalog(titanId), ability.Card.Id);
                    stack.Number2 = ability.Id;
                    body[Used] |= 1 << stack.Number1;
                    // Every ability use spends one attack action. Titans effectively have Charge for this purpose only:
                    // a freshly played or summoned Titan starts at zero actions and may use an ability immediately.
                    body.NumAttacksThisTurn++;
                    body.IsExhausted = body.NumAttacksThisTurn >= CombatRules.AttackLimit(body);
                    c.SetasideZone.Remove(ability);
                    ability[GameTag.ZONE] = (int)Zone.PLAY;
                    if (g.History) g.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(ability));
                    stack.Playables.Clear();
                })
            }.Concat(branches).Concat(new ISimpleTask[]
            {
                // "After this uses an ability": a triggered effect of the Titan body. It resolves after the chosen
                // ability (including all of its target choices) and only while the same Titan is still in play.
                new CustomTask((g, c, s, t, stack) => stack.Flag = AfterAbilitySourceReady(g, c, s)),
                new FlagTask(false, EffectContext.Task(_ => TaskState.STOP))
            }).Concat(afterAbility).Concat(new ISimpleTask[]
            {
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (stack.Number2 != 0 && g.IdEntityDic.TryGetValue(stack.Number2, out var ability))
                        ability[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                })
            }).ToArray());

        private static bool AfterAbilitySourceReady(Game game, Controller owner, IEntity source) =>
            source is Minion body && body.Game == game && body.Controller == owner && body.Zone == owner.BoardZone
            && !body.IsDead && !body.ToBeDestroyed && !body.IsSilenced && !body.Untouchable
            && body.Card[Titan] != 0 && Catalog(body.Card.Id).Length == AbilityCount
            && game.IdEntityDic.TryGetValue(body.Id, out var actual) && ReferenceEquals(actual, body);

        /// <summary>One branch of the ability choice; the same shape as OldGodRules.Branch.</summary>
        internal static SuspendableTask Branch(string key, int index, params ISimpleTask[] tasks) =>
            StateTaskList.Suspendable(key, new ISimpleTask[]
            {
                new CustomTask((g, c, s, t, stack) => stack.Number = stack.Number1),
                new NumberConditionTask(index, RelaSign.EQ),
                new FlagTask(false, EffectContext.Task(_ => TaskState.STOP))
            }.Concat(tasks).ToArray());

        /// <summary>An ability effect in the ability token's POWER history block (targeted abilities record the chosen target).</summary>
        internal static CustomTask Power(Action<Game, Controller, IEntity, IPlayable, TaskStack> effect, bool targeted = false) =>
            new CustomTask((g, c, s, t, stack) =>
            {
                var ability = g.IdEntityDic[stack.Number2];
                var target = targeted ? stack.Playables.LastOrDefault() : null;
                if (g.History)
                {
                    g.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, ability.Id, "", -1, target?.Id ?? 0));
                    if (target != null)
                        g.PowerHistory.Add(new PowerHistoryMetaData
                        {
                            Type = MetaDataType.TARGET,
                            Info = new List<int> { target.Id }
                        });
                }
                try { effect(g, c, s, t, stack); g.DeathProcessingAndAuraUpdate(); }
                finally { if (g.History) g.PowerHistory.Add(PowerHistoryBuilder.BlockEnd()); }
            });

        /// <summary>A board copy keeps the used-ability mask but gets its own action budget, like any new object.</summary>
        internal static void CopyState(IPlayable source, IPlayable copy)
        {
            if (Catalog(source.Card.Id).Length == 0) return;
            // Keep high state bits too: Norgannon stores "an ability was used, the rest are doubled" in bit 3.
            copy[Used] = source[Used];
            if (copy is Minion body) body.NumAttacksThisTurn = 0;
        }

        /// <summary>A copied Titan with every ability used has the bundled Charge effect available and can attack immediately.</summary>
        internal static void FinishCopy(IPlayable copy)
        {
            if (copy is Minion body && body.Zone == body.Controller.BoardZone && HasAbilities(body)
                && AllAbilitiesUsed(body) && body.Controller == body.Game.CurrentPlayer) body.IsExhausted = false;
        }

        /// <summary>A transform rebinds the definition: the new card's abilities start fresh.</summary>
        internal static void Reset(IPlayable body) => body.NativeTags.Remove(Used);
    }
}
