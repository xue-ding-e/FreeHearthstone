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
    // Modern constructed effects. Each registration pins the physical printing, including
    // enchantments and alternate hand forms. No generated or temporary form enters a pack.
    internal static class WildWeaponPackage
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Define(int dbf,string id,Action<Card> set)
            {
                register(dbf,id,card=>{
                    card.Implemented=true;
                    card.ExcludeFromLegacyRandomPools=true;
                    set(card);
                });
            }
            void WeaponSpell(int dbf,string id)
            {
                Define(dbf,id,card=>{
                    card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_WEAPON_EQUIPPED,0}});
                    card.Power=new Power {PowerTask=new AddEnchantmentTask(id+"e",EntityType.WEAPON)};
                });
            }
            void Attack(int dbf,string id,int amount) => Define(dbf,id,card=>
                card.Power=new Power {Enchant=new Enchant(Effects.Attack_N(amount))});

            WeaponSpell(62889,"BAR_318");
            Define(62896,"BAR_318e",c=>c.Power=new Power {RetainEnchantmentActor=true});
            WeaponSpell(62892,"BAR_321");
            Define(62900,"BAR_321e",c=>c.Power=new Power {
                RetainEnchantmentActor=true,Enchant=new Enchant(Effects.Attack_N(1))});
            WeaponAttachmentRules.DeclareDraw(62896);
            WeaponAttachmentRules.DeclareProtection(62900);
            WeaponSpell(110756,"WORK_005");
            Define(117637,"WORK_005e",c=>c.Power=new Power {
                Enchant=new Enchant(Effects.Attack_N(2),new Effect(GameTag.DURABILITY,EffectOperator.ADD,2))});

            // Choose the physical bottom-deck entity. The combo draw must run AFTER the
            // choice resumes, including an empty deck (normal fatigue).
            Define(72119,"TSC_916",c=>c.Power=new Power {
                PowerTask=StateTaskList.Suspendable("wild/72119/dredge/v1",DredgeRules.Choose(),DredgeRules.PutOnTop()),
                ComboTask=StateTaskList.Suspendable("wild/72119/combo/v1",DredgeRules.Choose(),DredgeRules.PutOnTop(),new DrawTask())
            });
            Define(98377,"JAM_022",c=>{
                c.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0}});
                c.Power=new Power {
                    PowerTask=new SilenceTask(EntityType.TARGET),
                    ComboTask=ComplexTask.Create(new SilenceTask(EntityType.TARGET),new DamageTask(2,EntityType.TARGET,spellDmg:true))
                };
            });
            Define(90808,"ETC_418",c=>c.Power=new Power{PowerTask=ComplexTask.DrawFromDeck(1,SelfCondition.IsWeapon)});
            Attack(97861,"ETC_075e",2);
            Define(90586,"ETC_075",c=>c.Power=new Power {PowerTask=new CustomTask((g,owner,s,t,stack)=>{
                bool finale=owner.RemainingMana==0;
                new DrawTask(2).Process(g,owner,s,t,stack);
                if (finale && owner.Hero.Weapon is Weapon weapon)
                    Generic.AddEnchantmentBlock(g,Cards.FromId("ETC_075e"),(IPlayable)s,weapon);
            })});
            Attack(88404,"ETC_717e",3);
            Attack(90841,"ETC_717te",1);
            Define(88403,"ETC_717",c=>Harmonic(c,1,"ETC_717e","ETC_717t"));
            Define(90921,"ETC_717t",c=>Harmonic(c,3,"ETC_717te","ETC_717"));
            Define(97215,"TTN_922",c=>c.Power=new Power{PowerTask=new CustomTask(GearShift)});
        }

        private static void Harmonic(Card card,int damage,string enchantment,string other)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}});
            card.Power=new Power {
                PowerTask=ComplexTask.Create(new DamageTask(damage,EntityType.TARGET,spellDmg:true),
                    new AddEnchantmentTask(enchantment,EntityType.WEAPON)),
                Trigger=new Trigger(TriggerType.TURN_END) {
                    TriggerActivation=TriggerActivation.HAND,
                    SingleTask=new CustomTask((g,c,s,t,stack)=>{
                        if (s.Zone==c.HandZone && s.Card.IsSameCardAs(card))
                            Generic.ChangeEntityBlock(c,(IPlayable)s,Cards.FromId(other),false);
                    })
                }
            };
        }

        private static void GearShift(Game game,Controller owner,IEntity source,IPlayable target,TaskStack stack)
        {
            // The source already left hand. Snapshot the two physical entities before
            // mutation. A short hand still draws three and fatigue uses the ordinary path.
            using (owner.HandZone.BeginCardStateMutation())
            {
                foreach(var card in owner.HandZone.Take(2).ToArray())
                {
                    var moved=owner.HandZone.Remove(card);
                    if (moved[GameTag.KEEP_ENCHANTMENTS] != 1) moved.Reset();
                    if (!Generic.ShuffleIntoDeck(owner,(IPlayable)source,moved))owner.GraveyardZone.Add(moved);
                }
            }
            new DrawTask(3).Process(game,owner,source,target,stack);
        }
    }
}
