using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("weapon-lifetime")]
    internal static void VerifyWeaponLifetime()
    {
        const string poison = LeechingPoisonRules.SpellId;
        const string effect = LeechingPoisonRules.EnchantmentId;
        Check(Cards.FromId(poison).Cost==1 && Cards.FromId(poison).AssetId==42665 &&
            Cards.FromId(effect).AssetId==42664 && ConstructedIds.DeckCard(95721).Id==poison,
            "one mana, real spell and attachment, historical core code");
        foreach (string id in new[]{poison,"CORE_ICC_221",effect})
        {
            bool spell=id!=effect;
            Check(LocalNativeText.TryGetOverride(true,id,s=>s,"zhCN",out var normal) &&
                normal==(spell?"使你的武器获得<b>吸血</b>。":"拥有<b>吸血</b>。"),"default localized "+id);
            Check(LocalNativeText.TryGetOverride(true,id,s=>s,"zhCN",out var limited,false) &&
                limited.Contains("在本回合中"),"override matches timed rule "+id);
            Check(LocalNativeText.TryGetOverride(true,id,s=>s,"zhCN",out var next) && next==normal,
                "a room cannot poison the next description "+id);
            Check(LocalNativeText.TryGetOverride(true,id,s=>s,"enUS",out var english) &&
                !english.Contains("this turn") && english.Contains("<b>Lifesteal</b>"),"unlimited English "+id);
            Check(!LocalNativeText.TryGetOverride(false,id,s=>s,"zhCN",out _),"inactive context "+id);
        }
        Console.WriteLine("PASS weapon description, enchantment, core, default / explicit timed / next default");

        static void Advance(Game game)
        {
            var me=game.Player1;
            Check(game.Process(EndTurnTask.Any(me)) && game.Process(EndTurnTask.Any(me.Opponent)), "both turn transitions");
        }
        foreach (bool history in new[]{true,false})
        {
            var game=HeroFight("HERO_03",history:history,wildPool:true);
            var p=game.Player1;
            var blocked=PlayToHand(p,poison);
            GiveMana(p);
            Check(!p.Options().Any(a=>a.Source?.Id==blocked.Id),"no weapon still illegal");
            PlayCard(game,p,PlayToHand(p,"CS2_106"));
            PlayCard(game,p,blocked);
            PlayCard(game,p,PlayToHand(p,poison));
            p.Hero.Damage=12;
            Check(game.LastingLeechingPoison && p.Hero.Weapon.HasLifeSteal,"default enabled");
            if(history)
            {
                var buffs=p.Hero.Weapon.AppliedEnchantments.Where(e=>e.Card.Id==effect).ToArray();
                Check(buffs.Length>0 && buffs.All(e=>!e.IsOneTurnActive && e[GameTag.TAG_ONE_TURN_EFFECT]==0),
                    "no expiring native marker on the weapon");
            }
            foreach(var branch in new[]{game,game.CloneExact(history:history),Game.LoadSnapshot(game.SaveSnapshot())})
            {
                var owner=branch.Player1;
                Advance(branch);
                var weapon=owner.Hero.Weapon;
                int hp=owner.Hero.Health;
                Check(weapon.HasLifeSteal && branch.Process(HeroAttackTask.Any(owner,owner.Opponent.Hero)) &&
                    owner.Hero.Health==hp+3,"repeated grants do not multiply healing");
                Advance(branch);
                Check(branch.Process(HeroAttackTask.Any(owner,owner.Opponent.Hero)) && owner.Hero.Health==hp+6 &&
                    owner.Hero.Weapon==null,"last charge heals before destruction");
                Advance(branch);
                PlayCard(branch,owner,PlayToHand(owner,"CS2_106"));
                Check(!owner.Hero.Weapon.HasLifeSteal && branch.Process(HeroAttackTask.Any(owner,owner.Opponent.Hero))
                    && owner.Hero.Health==hp+6,"no lifesteal transfer to the next weapon");
            }
        }
        Console.WriteLine("PASS offline default, two copies, last charge, replacement, clone, saved snapshot, with/without history");

        foreach (bool preserve in new[]{true,false})
        {
            var game=HeroFight("HERO_03",wildPool:true);
            var p=game.Player1;
            string id=preserve?"LOOT_542":"CS2_106";
            PlayCard(game,p,PlayToHand(p,id));
            PlayCard(game,p,PlayToHand(p,poison));
            var first=p.Hero.Weapon;
            PlayCard(game,p,PlayToHand(p,"ICC_233"),PutOnBoard(p.Opponent,"CS2_200"));
            Advance(game);
            Check(first.Zone==p.HandZone && first.HasLifeSteal==preserve,"only keep-enchantment weapon retains on bounce "+id);
            PlayCard(game,p,first);
            Check(first.HasLifeSteal==preserve,"re-equipping respects retention rule "+id);
            if(!preserve)continue;
            PlayCard(game,p,PlayToHand(p,"CS2_106"));
            Advance(game);
            var recycled=p.DeckZone.Cast<IPlayable>().Concat(p.HandZone).Single(v=>v.Card.Id==id);
            if(recycled.Zone==p.DeckZone)Generic.Draw(p,recycled);
            PlayCard(game,p,recycled);
            p.Hero.Damage=6;
            int life=p.Hero.Health;
            Check(p.Hero.Weapon.HasLifeSteal,"Kingsbane was re-equipped with Lifesteal");
            Check(game.Process(HeroAttackTask.Any(p,p.Opponent.Hero)), "Kingsbane attacks after re-equipping");
            Check(p.Hero.Health==life+1,$"Kingsbane heal after shuffle {life} -> {p.Hero.Health}");
            Console.WriteLine($"PASS Kingsbane re-equipped, actual HP {life} -> {p.Hero.Health}");
        }
        Console.WriteLine("PASS ordinary weapon reset, Kingsbane bounce, shuffle, redraw and actual healing");
    }
}
