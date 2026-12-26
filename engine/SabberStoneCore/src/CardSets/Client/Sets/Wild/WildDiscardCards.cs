using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WildDiscardCards
    {
        private static int Boars(IPlayable source) => source.Game.HistoryFacts.Query.Deaths()
            .Count(e=>e.ControllerId==source.Controller.Id && e.Definition.ReadDefinition().Id=="SW_075");

        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power,Action<Card> configure=null)
            {
                register(dbf,id,card=>{
                    card.Power=power;
                    configure?.Invoke(card);
                    card.ExcludeFromLegacyRandomPools=true;
                    card.Implemented=true;
                });
            }
            Add(63157,"CS3_002t",new Power(),card=>{
                if(card.Health!=5 || card.ATK!=5 || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Missing summoned demon.");
            });
            Add(89144,"CS3_002",new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                if (t is not Minion victim || victim.Zone!=c.BoardZone) return;
                bool summon=c.BoardZone.CountInteractable()>=5;
                new DestroyTask(EntityType.TARGET).Process(g,c,s,t,k);
                if (summon)
                {
                    g.DeathProcessingAndAuraUpdate();
                    new SummonTask("CS3_002t").Process(g,c,s,t,k);
                }
            })},c=>c.SetPlayRequirements(new Dictionary<PlayReq,int>{
                {PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_FRIENDLY_TARGET,0}
            }));
            Add(104853,"MIS_027",new Power{PowerTask=new CustomTask(Domino)},c=>c.SetPlayRequirements(
                new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0}}));
            Add(64723,"SW_075",new Power { DeathrattleTask=new CustomTask((g,c,s,t,k)=>{
                if (Boars((IPlayable)s)>=10) new WeaponTask("SW_075t").Process(g,c,s,t,k);
            })},card=>{
                card.ConsumesHistory=true;
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,Boars);
            });
            Add(64772,"SW_075t",new Power{Trigger=new Trigger(TriggerType.AFTER_ATTACK){
                TriggerSource=TriggerSource.HERO,
                SingleTask=new CustomTask((g,c,s,t,k)=>{
                    c.Opponent.UsedMana=0;
                    c.Opponent.BaseMana=0;
                })
            }});
            Add(97619,"TTN_463",new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                if(c.HandZone.Count==0)return;
                int cost=c.HandZone.Max(p=>p.Cost);
                var candidates=c.HandZone.Where(p=>p.Cost==cost).ToArray();
                if (candidates.Length>1) g.OnRandomHappened(true);
                var discard=candidates.Length==1?candidates[0]:candidates[g.Random.Next(candidates.Length)];
                Generic.DiscardBlock(c,discard);
                int damage=SpellDamageRules.Amount((IPlayable)s,cost);
                if(damage>0)new DamageTask(damage,EntityType.ALLMINIONS).Process(g,c,s,t,k);
            })});
            Add(102646,"WON_103",new Power{LocationActivation=new LocationActivation {
                Task=StateTaskList.Suspendable("wild/102646/v1",
                    new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN,1,EntityType.SOURCE),
                    new DiscoverThenContinueTask(DiscoverEntitySource.Hand),
                    new CustomTask((g,c,s,t,k)=>{
                        var chosen=k.Playables?.LastOrDefault();
                        if (chosen!=null && chosen.Zone==c.HandZone) Generic.DiscardBlock(c,chosen);
                    }),new DrawTask(2))
            }});
            Add(102148,"WW_092",new Power{PowerTask=StateTaskList.Suspendable("wild/102148/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.DeckBottom,DiscoverEntityAction.Draw,
                    RejectedOfferAction.Destroy))});
            Add(102903,"WW_441",new Power{PowerTask=new DrawTask(2),DeathrattleTask=new DrawTask(2)});
        }

        private static void Domino(Game g,Controller c,IEntity source,IPlayable target,TaskStack stack)
        {
            if(target is not Minion minion || minion.Zone!=minion.Controller.BoardZone)return;
            var slots=minion.Controller.BoardZone.Slots.ToArray(); // untouchable-ok: Domino needs physical slot adjacency; Hit() explicitly stops at Untouchable minions
            int start=Array.IndexOf(slots,minion);
            bool Hit(int i)=>i>=0 && i<slots.Length && slots[i] is Minion {Untouchable:false};
            bool left=Hit(start-1), right=Hit(start+1);
            int step=left?-1:1;
            if (left && right)
            {
                g.OnRandomHappened(true);
                step=g.Random.Next(2)==0?-1:1;
            }
            int damage=SpellDamageRules.Amount((IPlayable)source,2);
            for (int i=start;Hit(i);i+=step)
                new DamageTask(damage++,EntityType.TARGET).Process(g,c,source,slots[i],stack);
        }
    }
}
