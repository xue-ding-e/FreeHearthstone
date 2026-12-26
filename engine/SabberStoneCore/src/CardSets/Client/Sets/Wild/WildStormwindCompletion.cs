using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class WildStormwindCompletion
    {
        // Stored only on the active stage or played entity. The game-level future-turn queue owns game tags.
        private const GameTag FirstIdentity = (GameTag)40380, SecondIdentity = (GameTag)40381,
            Schools = (GameTag)40382, DamageCounted = (GameTag)40383, PlayStage = (GameTag)40384;
        private enum Line { Pirates, Attack, OneCost, Overload, SI7, DamageTaken, DamageSpells, Schools }
        private static readonly Dictionary<int, Line> Lines = new Dictionary<int, Line>();

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    if (card.AssetId != dbf || card.Id != id || (int)card.Set != 1578)
                        throw new InvalidOperationException("Stormwind identity mismatch " + id);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Power = new Power();
                    configure(card);
                });
            }

            void Stage(Line line, int dbf, string id, int total, string reward, Action<Spell> grant = null)
            {
                Add(dbf, id, card =>
                {
                    if (!card.IsQuest || card[QuestRules.QuestlineTag] != 1 ||
                        card[GameTag.QUEST_REWARD_DATABASE_ID] != Cards.FromId(reward).AssetId)
                        throw new InvalidOperationException("Unexpected quest chain " + id);
                    Lines.Add(dbf, line);
                    QuestDefinition.Register(new QuestDefinition(dbf, total, QuestRewardKind.CardToHand, reward));
                    if (grant != null) QuestRules.RegisterCustomReward(dbf, grant);
                });
            }

            Stage(Line.Overload, 64322, "SW_031", 3, "SW_031t", q =>
            {
                q.Controller.OverloadLocked = 0;
                q.Controller.OverloadOwed = 0;
            });
            Stage(Line.Overload, 64323, "SW_031t", 3, "SW_031t2", q =>
                new SummonTask("SW_031t8").Process(q.Game, q.Controller, q, null));
            Stage(Line.Overload, 64324, "SW_031t2", 2, "SW_031t7");
            Add(68136, "SW_031t8", card =>
            {
                if (card.ATK != 3 || card.Health != 3 || !card.IsRace(Race.ELEMENTAL) || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException(card.Name);
            });
            Add(70170, "SW_031t7e", Retain);
            Add(67752, "SW_031t7", card => card.Power.PowerTask = PlayerEffect("SW_031t7e"));
            WildEffectHooks.SpellRepeatSource = c => Active(c, "SW_031t7e");

            Stage(Line.Pirates, 64280, "SW_028", 3, "SW_028t", q => Tutor(q, CardType.WEAPON));
            Stage(Line.Pirates, 64281, "SW_028t", 3, "SW_028t2", Cannons);
            Stage(Line.Pirates, 64282, "SW_028t2", 3, "SW_028t5");
            Add(67551, "SW_028t5", card => card.Power.PowerTask = new SummonTask("SW_028t6"));
            Add(71431, "SW_028t6", card => card.Power.Trigger = new Trigger(TriggerType.TURN_START)
            {
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!c.BoardZone.IsFull)
                    {
                        var pirates = Pool(CardType.MINION).Where(p => p.IsRace(Race.PIRATE)).ToArray();
                        if (pirates.Length != 0) new SummonTask(pirates.Choose(g.Random).Id).Process(g, c, s, t, stack);
                    }
                    var weapons = Pool(CardType.WEAPON).Where(p => CardClassRules.IsClassCard(p, CardClass.WARRIOR)).ToArray();
                    if (weapons.Length != 0) new WeaponTask(weapons.Choose(g.Random).Id).Process(g, c, s, t, stack);
                    Cannons((IPlayable)s);
                })
            });

            Stage(Line.Attack, 64291, "SW_428", 4, "SW_428t", q => q.Controller.Hero.GainArmor(q, 5));
            Stage(Line.Attack, 64333, "SW_428t", 5, "SW_428t2", q =>
            {
                q.Controller.Hero.GainArmor(q, 5);
                Generic.Draw(q.Controller);
            });
            Stage(Line.Attack, 64335, "SW_428t2", 6, "SW_428t4");
            Add(67884, "SW_428t4", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId("SW_428t4e"), (IPlayable)s, c.Hero);
                c.Hero.GainArmor((IPlayable)s, 8);
            }));
            Add(67889, "SW_428t4e", card => card.Power.Enchant = new Enchant(Effects.Attack_N(8)) { IsOneTurnEffect = true });
            Add(64384, "SW_436", card =>
            {
                WildEffectHooks.HeroGainedAttack = (c, gain) =>
                {
                    foreach (var m in c.BoardZone.Interactable.Where(m => m.Card.IsSameCardAs(card) &&
                        !m.IsSilenced && !m.ToBeDestroyed).ToArray())
                        Generic.AddEnchantmentBlock(c.Game, Cards.FromId("SW_436e"), m, m);
                    Progress(c, Line.Attack, gain);
                };
            });
            Add(64389, "SW_436e", card => card.Power.Enchant = new Enchant(Effects.Attack_N(2)));

            Stage(Line.OneCost, 64308, "SW_313", 3, "SW_313t", q =>
                new WeaponTask("CS2_091").Process(q.Game, q.Controller, q, null));
            Stage(Line.OneCost, 64309, "SW_313t", 3, "SW_313t2", q =>
                SpecificTask.JusticarTrueheart.Process(q.Game, q.Controller, q, null, new TaskStack()));
            Stage(Line.OneCost, 64310, "SW_313t2", 3, "SW_313t4");
            Add(67610, "SW_313t4", card => card.Power.PowerTask = PlayerAura("SW_313t4e"));
            Add(67611, "SW_313t4e", card => card.Power.Aura =
                new Aura(AuraType.BOARD, "SW_313t4ee") { Condition = SelfCondition.IsSilverHandRecruit });
            Add(67612, "SW_313t4ee", card => card.Power.Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)));

            Stage(Line.DamageTaken, 64900, "SW_091", 12, "SW_091t", Drain);
            Stage(Line.DamageTaken, 64901, "SW_091t", 12, "SW_091t3", Drain);
            Stage(Line.DamageTaken, 65160, "SW_091t3", 12, "SW_091t4");
            Add(67547, "SW_091t4", card => card.Power.PowerTask = PlayerEffect("SW_091t5"));
            Add(67548, "SW_091t5", Retain);
            WildEffectHooks.RedirectHeroDamage = hero => hero.Game.CurrentPlayer == hero.Controller
                && hero.Controller.Hero == hero && Active(hero.Controller, "SW_091t5") != null;

            Stage(Line.DamageSpells, 64637, "SW_322", 3, "SW_322t", q =>
                PlayerAura("SW_322e3").Process(q.Game, q.Controller, q, null));
            Stage(Line.DamageSpells, 64635, "SW_322t", 2, "SW_322t2", q =>
                Generic.AddEnchantmentBlock(q.Game, Cards.FromId("SW_322e"), q, q.Controller.Hero.HeroPower));
            Stage(Line.DamageSpells, 64636, "SW_322t2", 2, "SW_322t4");
            Add(70127, "SW_322e3", card => card.Power.Aura =
                new Aura(AuraType.CONTROLLER, new Effect(GameTag.STEADY_SHOT_CAN_TARGET, EffectOperator.SET, 1)));
            Add(65471, "SW_322e", card => card.Power.Enchant = new Enchant(Effects.SetCost(0)));
            Add(67560, "SW_322t4", card => card.Power.PowerTask = PlayerEffect("SW_322e2"));
            Add(67561, "SW_322e2", Retain);
            WildEffectHooks.DamageDealt = OnDamage;

            Stage(Line.Schools, 64488, "SW_450", 3, "SW_450t", q => Tutor(q, CardType.SPELL));
            Stage(Line.Schools, 64490, "SW_450t", 3, "SW_450t2", DiscoverSchool);
            Stage(Line.Schools, 64491, "SW_450t2", 3, "SW_450t4");
            Add(67550, "SW_450t4", card => card.Power.PowerTask = PlayerAura("SW_450t4e"));
            Add(67552, "SW_450t4e", card => card.Power.Aura =
                new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 3)));

            Stage(Line.SI7, 64678, "SW_052", 2, "SW_052t", GrantGizmo);
            Stage(Line.SI7, 64679, "SW_052t", 2, "SW_052t2", GrantGizmo);
            Stage(Line.SI7, 64680, "SW_052t2", 2, "SW_052t3");
            RegisterGizmos(Add);
            RegisterOther(Add);
            WildEffectHooks.PlayFinished = PlayFinished;
        }

        private static void Retain(Card card) => card.Power.RetainEnchantmentActor = true;

        private static Enchantment Active(Controller c, string id) =>
            c.AppliedEnchantments?.FirstOrDefault(e => e.Card.IsSameCardAs(Cards.FromId(id)));

        private static CustomTask PlayerEffect(string id) => new CustomTask((g, c, s, t, stack) =>
            QuestRules.AddPlayerEffect(c, (IPlayable)s, id));

        private static CustomTask PlayerAura(string id) => new CustomTask((g, c, s, t, stack) =>
        {
            var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId(id));
            actor.Power.Aura.Activate(actor);
        });

        private static IEnumerable<Card> Pool(CardType type) => Cards.All.Where(card =>
            card.Collectible && card.Type == type && card.Implemented && !card.IsQuest && WildCatalog.IsConstructed(card.Id))
            .GroupBy(card => card.Identity).Select(group => group.First());

        private static void Tutor(Spell quest, CardType type)
        {
            var pool = quest.Controller.DeckZone.Where(p => p.Card.Type == type).ToArray();
            if (pool.Length != 0) Generic.Draw(quest.Controller, pool.Choose(quest.Game.Random));
        }

        private static void Drain(Spell q) =>
            Generic.DamageCharacter(q, q.Controller.Opponent.Hero, 3, true, null);

        private static void Cannons(IPlayable source)
        {
            for (int i = 0; i < 2; ++i)
            {
                var enemy = source.Controller.Opponent;
                var victims = enemy.BoardZone.Interactable.Cast<ICharacter>().Append(enemy.Hero)
                    .Where(p => p.Health > 0 && !p.ToBeDestroyed).ToArray();
                if (victims.Length > 0)
                    Generic.DamageCharacter(source, victims.Choose(source.Game.Random), 2, source is Spell, null);
            }
        }

        private static void DiscoverSchool(Spell q)
        {
            var spells = Pool(CardType.SPELL).Where(p => CardClassRules.IsClassCard(p, q.Controller.HeroClass)
                && p[GameTag.SPELL_SCHOOL] is 1 or 2 or 3).ToArray();
            if (spells.Length == 0) return;
            var offers = DiscoverTask.GetChoices(new[] { spells }, 3, q.Game.Random);
            Generic.CreateChoiceCards(q.Controller, q, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null);
            if (q.Controller.Choice?.SourceId == q.Id) q.Game.Facts.MarkDiscover(q.Controller.Choice);
        }


        private static void Advance(Spell quest, int amount = 1)
        {
            var owner = quest.Controller;
            if (!QuestRules.Advance(quest, amount) || quest.Zone != owner.GraveyardZone) return;
            int reward = quest.Card[GameTag.QUEST_REWARD_DATABASE_ID];
            if (!Lines.ContainsKey(reward)) return;
            var next = (Spell)Entity.FromCard(owner, Cards.FromAssetId(reward), new EntityData
            {
                [GameTag.ZONE] = (int)Zone.SECRET, [GameTag.DISPLAYED_CREATOR] = quest.Id
            });
            if (!QuestRules.InstallNext(quest, next)) owner.GraveyardZone.Add(next);
        }

        private static void Progress(Controller owner, Line line, int amount)
        {
            if (owner.SecretZone.ModernQuests.Count == 0) return;
            foreach (var q in owner.SecretZone.ModernQuests.ToArray())
                if (Lines.TryGetValue(q.Card.AssetId, out var kind) && kind == line) Advance(q, amount);
        }

        private static void OnDamage(IPlayable source, Character victim, int dealt)
        {
            if (victim is Hero hero && hero.Game.CurrentPlayer == hero.Controller && hero == hero.Controller.Hero)
                Progress(hero.Controller, Line.DamageTaken, dealt);
            // A single spell may deal several hits or damage both sides. The witness stays on the source
            // through the last hit, including when the first one installed a new quest stage.
            if (source is Spell spell && spell[DamageCounted] == 0 &&
                spell.Controller.SecretZone.ModernQuests.Any(q => Lines.TryGetValue(q.Card.AssetId, out var line)
                    && line == Line.DamageSpells))
            {
                spell[DamageCounted] = 1;
                Progress(spell.Controller, Line.DamageSpells, 1);
            }
        }

        internal static void PlayStarted(Controller owner, IPlayable played, int cost)
        {
            if (CardClassRules.IsClassCard(played.Card, CardClass.ROGUE)) Unmask(owner);
            played.NativeTags.Remove(DamageCounted);
            if (owner.SecretZone.ModernQuests.Count == 0) return;
            foreach (var q in owner.SecretZone.ModernQuests)
            {
                if (!Lines.TryGetValue(q.Card.AssetId, out var line)) continue;
                bool matches = line switch
                {
                    Line.Pirates => played.Card.IsRace(Race.PIRATE),
                    Line.Overload => played.Card.HasOverload,
                    // The frozen legacy SI:7 Agent predates the family's membership tag.
                    Line.SI7 => played.Card[(GameTag)1678] != 0 || played.Card.IsSameCardAs(Cards.FromId("EX1_134")),
                    Line.OneCost => cost == 1,
                    Line.Schools => played is Spell && played.Card[GameTag.SPELL_SCHOOL] is 1 or 2 or 3,
                    _ => false
                };
                // Only the stage present when this card left hand can count this play. A quest cannot
                // advance itself; a suspended play retains its stage and pre-payment cost qualification.
                if (matches) played[PlayStage] = q.Id;
            }
        }

        private static void PlayFinished(Controller owner, IPlayable played)
        {
            int stage = played[PlayStage];
            played.NativeTags.Remove(PlayStage);
            if (played is Spell { IsCountered: true } || owner.Game.State == State.COMPLETE) return;
            // A counter that returned the spell to hand cleared its counter tag so it can be replayed.
            if (played is Spell && played.Zone == owner.HandZone &&
                owner.Game.HistoryFacts.Query.Casts().LastOrDefault(f => f.EntityId == played.Id &&
                    f.CasterKind == HistoryCastKind.Player)?.Outcome == HistoryCastOutcome.Countered) return;
            if (played is Spell && Active(owner, "SW_322e2") != null) owner.Hero.HeroPower.IsExhausted = false;
            if (stage == 0 || !owner.Game.IdEntityDic.TryGetValue(stage, out var actor) ||
                actor is not Spell q || q.Zone != owner.SecretZone || !Lines.TryGetValue(q.Card.AssetId, out var line)) return;

            if (line == Line.OneCost)
            {
                int key = played.Card.Identity;
                if (key == q[FirstIdentity] || key == q[SecondIdentity]) return;
                if (q.QuestProgress < 2) q[q.QuestProgress == 0 ? FirstIdentity : SecondIdentity] = key;
            }
            if (line == Line.Schools)
            {
                int bit = 1 << played.Card[GameTag.SPELL_SCHOOL];
                if ((q[Schools] & bit) != 0) return;
                q[Schools] |= bit;
            }
            Advance(q);
        }
    }
}
