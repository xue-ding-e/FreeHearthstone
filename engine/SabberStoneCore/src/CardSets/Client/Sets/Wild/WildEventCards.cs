using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    // The 37.2 event does not alter the pinned Standard pack or historical draws.
    // Missing dependency graphs (corrupted pool and wheel) remain collection-only.
    internal static class WildEventCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf, string id, Power power)
            {
                register(dbf,id,card => {
                    card.Power=power;
                    card.ExcludeFromLegacyRandomPools=true;
                    card.Implemented=true;
                });
            }
            Add(129818,"BE_EVENT_103",new Power { PowerTask=new CustomTask((game,c,s,t,stack) => {
                var first=Generic.Draw(c);
                var second=Generic.Draw(c);
                if (first?.Zone!=c.HandZone || second?.Zone!=c.HandZone) return;
                // A single pair of physical entities. Two copies of the same printing
                // remain distinguishable and selecting one pair does not touch another.
                Generic.AddEnchantmentBlock(game,Cards.FromId("BE_EVENT_103e"),(IPlayable)s,c,num1:first.Id,num2:second.Id);
            }) });
            Add(130664,"BE_EVENT_103e",new Power { Trigger=new Trigger(TriggerType.AFTER_PLAY_CARD) {
                TriggerSource=TriggerSource.FRIENDLY,
                SingleTask=new CustomTask((g,c,s,played,stack) => {
                    int a=s[GameTag.TAG_SCRIPT_DATA_NUM_1], b=s[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    if (played==null || (played.Id!=a && played.Id!=b)) return;
                    ((Enchantment)s).Remove();
                    if (g.IdEntityDic.TryGetValue(played.Id==a?b:a,out var other) && other.Zone==c.HandZone)
                        Generic.DiscardBlock(c,other);
                })
            }});
            Add(132663,"BE_EVENT_106",new Power { PowerTask=StateTaskList.Suspendable("event/132663/v1",
                new ManaCrystalEmptyTask(1),
                new ConditionTask(EntityType.SOURCE,new SelfCondition(SpawnOfCthun.Ready)),
                new FlagTask(false,EffectContext.Task(_=>TaskState.STOP)),
                CthunRules.ExternalAbility("event/132663/ability/v1")) });
            Add(132533,"BE_EVENT_107",new Power { PowerTask=new DecisionBattlecryTask("event/132533/v1",
                new ConditionTask(EntityType.SOURCE,new SelfCondition(p=>p.Controller.Hero.Armor>=3)),
                new FlagTask(false,EffectContext.Task(_=>TaskState.STOP)),
                new CustomTask((g,c,s,t,k)=>c.Hero.Armor-=3),
                CthunRules.ExternalAbility("event/132533/ability/v1")) });
            Add(134972,"BE_EVENT_108e",new Power { RetainEnchantmentActor=true });
            Add(132536,"BE_EVENT_108",new Power { PowerTask=ComplexTask.Create(
                new CustomTask((game,c,s,t,stack)=>{
                    var held=c.HandZone.Where(p=>p.Card[(GameTag)4754]!=0).Select(p=>(p,p.Cost)).ToArray();
                    Generic.AddEnchantmentBlock(game,Cards.FromId("BE_EVENT_108e"),(IPlayable)s,c);
                    foreach (var row in held)
                        if (game.History && row.p.Cost!=row.Cost)
                            game.PowerHistory.Add(PowerHistoryBuilder.TagChange(row.p.Id,GameTag.COST,row.p.Cost));
                }),new DrawTask(2)) });
        }
    }
}
