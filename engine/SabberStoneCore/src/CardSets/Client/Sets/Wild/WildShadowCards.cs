using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WildShadowCards
    {
        private static bool HeroDamaged(IPlayable source)
        {
            var history=source.Game.HistoryFacts.Query;
            return history.HeroTookDamage(source.Controller.Id,history.ThisTurn) ||
                history.HeroTookDamage(source.Controller.Opponent.Id,history.ThisTurn);
        }

        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power,Action<Card> configure=null)
            {
                register(dbf,id,c=>{
                    c.ExcludeFromLegacyRandomPools=true;
                    c.Power=power;
                    configure?.Invoke(c);
                    c.Implemented=true;
                });
            }
            void Target(Card c) => c.SetPlayRequirements(new Dictionary<PlayReq,int> { {PlayReq.REQ_TARGET_TO_PLAY,0} });
            void MinionTarget(Card c) => c.SetPlayRequirements(new Dictionary<PlayReq,int> {
                {PlayReq.REQ_MINION_TARGET,0}, {PlayReq.REQ_TARGET_TO_PLAY,0} });
            // Shadow of Demise (RLK_567) is the Wild printing of CORE_RLK_567: one held-form module,
            // enrolled on hand entry and transformed by the shared RLK_567e2 defining enchantment.
            register(86092,"RLK_567",Sets.ShadowOfDemise.Configure);
            Add(111972,"GDB_310",new Power {
                Trigger=SpellburstRules.AfterSpell(ComplexTask.DrawFromDeck(2,SelfCondition.IsSpell))
            });
            Add(86621,"NX2_019",new Power { PowerTask=new CustomTask((g,c,s,t,k)=>{
                if (!(t is Minion victim)) return;
                new DamageTask(2,EntityType.TARGET,true).Process(g,c,s,t,k);
                if (victim.IsDead || victim.ToBeDestroyed)
                    new DamageTask(3,EntityType.OP_HERO,true).Process(g,c,s,t,k);
            }) },MinionTarget);
            Add(82312,"REV_290e",new Power {Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(1))});
            Add(82310,"REV_290",new Power { LocationActivation = new LocationActivation {
                Target=LocationTargetKind.Minion,
                Task=ComplexTask.Create(new AddEnchantmentTask("REV_290e",EntityType.TARGET),
                    new DrawTask(),new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN,1,EntityType.SOURCE))
            }});
            var shadow=new SelfCondition(v=>v is Spell && v.Card[GameTag.SPELL_SCHOOL]==6);
            Add(63732,"SW_012",new Power {Trigger=new Trigger(TriggerType.AFTER_CAST){
                TriggerSource=TriggerSource.FRIENDLY,Condition=shadow,
                SingleTask=ComplexTask.Create(new DamageTask(1,EntityType.ENEMIES),new CustomTask((g,c,s,t,k)=>{
                    if (s is Weapon weapon && c.Hero.Weapon==weapon) weapon.Damage++;
                }))
            }});
            Add(64419,"SW_444",new Power { PowerTask=new CustomTask((g,c,s,t,k)=>{
                if (HeroDamaged((IPlayable)s)) ComplexTask.DrawFromDeck(1,shadow).Process(g,c,s,t,k);
            }) },c=>{c.PoweredUpWhen(HeroDamaged);c.ConsumesHistory=true;});
            // Both players' auras are read at the damage event. Nothing is attached to
            // a hero permanently, so silencing, death and hero replacement are safe.
            Add(64429,"SW_446",new Power(),c=>CombatRules.DeclareHeroDamageAura(c));
            Add(103492,"TOY_381",new Power { Aura=new Aura(AuraType.HEROPOWER,Effects.SetCost(0)) });
            Add(100101,"WW_331",new Power {DeathrattleTask=new AddCardTo("WW_331t",EntityType.HAND)});
            Add(100102,"WW_331t",new Power {PowerTask=new CustomTask((g,c,s,t,k)=>{
                int amount=SpellDamageRules.Amount((IPlayable)s,0);
                if (amount>0) new DamageTask(amount,EntityType.TARGET).Process(g,c,s,t,k);
            })},Target);

            // DMF_512 Cloak of Shadows: Give your hero Stealth until your next turn.
            // The shared one-turn Stealth enchantment applies through Character._modifiedStealth and removes itself
            // on the controller's next TURN_START, so it stays active through the opponent's turn like Conceal.
            Add(61154,"DMF_512",new Power {
                PowerTask=new AddEnchantmentTask("DMF_512e",EntityType.HERO) });
            Add(61155,"DMF_512e",Power.OneTurnStealthEnchantmentPower);

            Add(61159,"DMF_515",new Power {
                PowerTask=ComplexTask.DrawFromDeck(1,SelfCondition.IsSpell),
                ComboTask=ComplexTask.Create(ComplexTask.DrawFromDeck(1,SelfCondition.IsSpell),
                    ComplexTask.DrawFromDeck(1,SelfCondition.IsMinion)) });
            Add(61171,"DMF_519",new Power {ComboTask=new CustomTask((g,c,s,t,k)=>{
                if(t is Minion) new DamageTask(Math.Max(0,c.NumCardsPlayedThisTurn-1),EntityType.TARGET).Process(g,c,s,t,k);
            })},c=>c.SetPlayRequirements(new Dictionary<PlayReq,int> {
                {PlayReq.REQ_TARGET_FOR_COMBO,0},{PlayReq.REQ_MINION_TARGET,0}
            }));
            Add(86209,"RLK_573",new Power {PowerTask=new DamageTask(1,EntityType.TARGET,true),
                ComboTask=ComplexTask.Create(new DamageTask(1,EntityType.TARGET,true),new DrawTask())},Target);
            Add(109324,"VAC_460",new Power {PowerTask=new DamageTask(2,EntityType.TARGET,true),
                ComboTask=ComplexTask.Create(new DamageTask(2,EntityType.TARGET,true),new AddCardTo("GAME_005",EntityType.HAND))},Target);
            Add(103341,"TOY_510",new Power {PowerTask=new CustomTask((g,c,s,t,k)=>{
                var ctx=new EffectContext(g,c.Id,s.Id,stack:k);
                var drawn=ctx.DrawWhere(p=>p.Card.Type==CardType.MINION);
                if (drawn!=null && drawn.Card.IsRace(Race.PIRATE)) ctx.AddToHand("GAME_005");
            })});
            Add(90593,"ETC_076t",new Power(),c=>{
                if (!c.Rush) throw new InvalidOperationException("Missing printed Rush.");
            });
            Add(90591,"ETC_076",new Power {PowerTask=new CustomTask((g,c,s,t,k)=>{
                if (!(t is Minion victim) || victim.Zone!=c.BoardZone) return;
                int attack=victim.AttackDamage,health=victim.Health;
                Generic.ReturnToHandFromEffect(s,victim);
                if(c.BoardZone.IsFull || health<=0)return;
                var dancer=(Minion)Entity.FromCard(c,Cards.FromId("ETC_076t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR]=s.Id,[GameTag.CREATOR]=s.Id });
                dancer.AttackDamage=attack;
                dancer.BaseHealth=health;
                Generic.SummonBlock(g,dancer,-1,s);
            })},c=>c.SetPlayRequirements(new Dictionary<PlayReq,int> {
                {PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_FRIENDLY_TARGET,0}
            }));
            Add(77556,"REV_938",new Power {PowerTask=ComplexTask.DrawFromDeck(1,SelfCondition.IsSpell)},
                c=>c.HandProgress=new HandProgressDefinition("REV_938t",2,HandProgressMode.FriendlyMinionDeaths));
            Add(80814,"REV_938t",new Power {PowerTask=new CustomTask((g,c,s,t,k)=>{
                var drawn=new EffectContext(g,c.Id,s.Id,stack:k).DrawWhere(p=>p is Spell);
                if (drawn!=null && drawn.Zone==c.HandZone)
                    Generic.Copy(c,s,drawn,Zone.HAND,initialize:card=>TemporaryRules.Make(card));
            })});
            Add(104864,"TOY_519",new Power {
                Aura=new AdaptiveCostEffect(p=>p.Controller.NumCardsDrawnThisTurn),
                PowerTask=ComplexTask.Create(ComplexTask.SummonRandomMinion(GameTag.COST,4),
                    ComplexTask.SummonRandomMinion(GameTag.COST,4))
            });
            Add(63359,"WC_017",new Power {PowerTask=new CustomTask((g,c,s,t,k)=>{
                var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c);
                var choices=pool.All.Where(v=>v.Type==CardType.MINION && (v.Stealth || v.IsRace(Race.PIRATE))).ToArray();
                if (choices.Length==0) return;
                foreach (var side in new[]{c,c.Opponent})
                {
                    var eligible=side.HandZone.Where(v=>v is Minion).ToArray();
                    if (eligible.Length==0)continue;
                    g.OnRandomHappened(true);
                    var card=eligible.Length==1?eligible[0]:eligible[g.Random.Next(eligible.Length)];
                    Generic.ChangeEntityBlock(side,card,choices[g.Random.Next(choices.Length)],true);
                }
            })});
            Add(71166,"DED_004e",new Power {Enchant=new Enchant(Effects.ReduceCost(1))});
            Add(65597,"DED_004",new Power(),c=>TradeCardTask.RegisterSpellDiscount(c,"DED_004e"));
        }
    }
}
