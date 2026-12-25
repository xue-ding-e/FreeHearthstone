using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    internal static class WildConstructed
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Effect(int dbf, string id, Power power, Action<Card> configure = null)
            {
                register(dbf,id,c => {
                    c.Power = power;
                    configure?.Invoke(c);
                    c.ExcludeFromLegacyRandomPools = true;
                    c.Implemented = true;
                });
            }

            // Verified textless bodies and printed all-type minion. A missing script
            // elsewhere never implies a textless minion. Refuse any tag drift here.
            void Body(int dbf,string id,int cost,int attack,int health,Race race)
            {
                register(dbf,id,c => {
                    if (c.Type != CardType.MINION || c.Cost != cost || c.ATK != attack || c.Health != health ||
                        (race == Race.INVALID ? c.Races.Count != 0 : !c.IsRace(race)))
                        throw new InvalidOperationException("Unexpected printed body: " + id);
                    c.ExcludeFromLegacyRandomPools = true;
                    c.Implemented = true;
                });
            }
            Body(87317, "NX2_050", 1,1,3,Race.ALL);
            Body(97570, "TTN_710", 0,0,3,Race.TOTEM);
            Body(106578,"WON_366",4,6,5,Race.INVALID);
            Body(120970,"CORE_CS2_231",0,1,1,Race.UNDEAD);
            // These definitions consist entirely of engine-native keywords. An
            // arbitrary unsupported minion or weapon never inherits this treatment.
            void Keywords(int dbf, string id, Func<Card,bool> complete)
            {
                register(dbf,id,c => {
                    if (!complete(c)) throw new InvalidOperationException("Missing built-in keywords: " + id);
                    c.ExcludeFromLegacyRandomPools = true;
                    c.Implemented = true;
                });
            }
            Keywords(103215,"WON_312",c=>c.Taunt && c.DivineShield && c.LifeSteal);
            Keywords(110973,"GDB_452",c=>c.Taunt && c.DivineShield && c.LifeSteal);
            Keywords(61206,"DMF_114",c=>c.Taunt);
            Keywords(60916,"DMF_044",c=>c.Taunt);
            Keywords(61460,"DMF_059",c=>c.Taunt && c.Rush);
            Keywords(92225,"ETC_357",c=>c.Taunt && c.Rush && c.DivineShield && c.Windfury);
            Keywords(101461,"WW_376",c=>c.Poisonous);
            Keywords(63632,"WC_037",c=>c.Poisonous && c[GameTag.DURABILITY]==2);
            Keywords(113350,"LEG_CS3_037",c=>c.Rush);
            Keywords(72648,"TSC_053",c=>c.SpellPower==1);
            Keywords(89150,"CS3_030",c=>c.Rush);
            Keywords(72248,"CS3_037",c=>c.Rush);
            Keywords(61969,"YOP_031",c=>c.Rush && c.Windfury);
            Keywords(61298,"DMF_190",c=>c.Windfury);

            Effect(72105,"TSC_909",new Power { PowerTask = new DecisionBattlecryTask("wild/72105/v1",
                DredgeRules.Choose(),DredgeRules.PutOnTop()) });
            Effect(72117,"TSC_915",new Power { PowerTask = new DecisionBattlecryTask("wild/72117/v1",
                DredgeRules.Choose(),DredgeRules.PutOnTop()) });
            Effect(66288,"SW_095",new Power {PowerTask=ComplexTask.DrawFromDeck(1,
                new SelfCondition(p=>p.Card.HasOverload))});

            Trigger Pirate(TriggerType when, string buff) => new Trigger(when) {
                TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.PIRATE)),
                SingleTask = new AddEnchantmentTask(buff,EntityType.TARGET)
            };
            Effect(107190,"TOY_518e",new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            Effect(103548,"TOY_518",new Power { Trigger = Pirate(TriggerType.AFTER_SUMMON,"TOY_518e") });
            Effect(107182,"VAC_938e",new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            Effect(107181,"VAC_938",new Power { Trigger = Pirate(TriggerType.ATTACK,"VAC_938e") });
            Effect(92340,"ETC_372",new Power { PowerTask = new CustomTask((g,c,s,t,k) => {
                int count=1+MenagerieMug.DifferentTypes(c);
                new DrawTask(count).Process(g,c,s,t,k);
            }) });
            Effect(102254,"DEEP_014",new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO, SingleTask = new DrawTask()
            }});
            Effect(103441,"TOY_605",new Power { PowerTask = ComplexTask.DrawFromDeck(2,SelfCondition.HasTaunt) });
            Effect(106709,"VAC_419",new Power { PowerTask = new DamageTask(4,EntityType.HEROES,spellDmg:true) });
            Effect(74747,"TSC_940e2",new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });
            Effect(72588,"TSC_940",new Power { PowerTask = StateTaskList.Suspendable("wild/72588/v1",
                new CustomTask((g,c,s,t,k) => {
                    foreach(var item in c.DeckZone.Take(5).ToArray())
                        Generic.AddEnchantmentBlock(g,Cards.FromId("TSC_940e2"),(IPlayable)s,item);
                }),DredgeRules.Choose(),DredgeRules.PutOnTop()) });
            Effect(63191,"BAR_910",new Power { PowerTask = ComplexTask.Create(
                new DestroyTask(EntityType.TARGET),new DamageTask(2,EntityType.OP_MINIONS,spellDmg:true))
            }, c=>c.SetPlayRequirements(new Dictionary<PlayReq,int> {
                { PlayReq.REQ_TARGET_TO_PLAY,0 }, { PlayReq.REQ_MINION_TARGET,0 }, { PlayReq.REQ_FRIENDLY_TARGET,0 }
            }));
        }
    }
}
