using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Kettle;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;

internal static partial class Program
{
    [GroupProof("wild-release-native", ProofKind.Native)]
    private static void WildReleaseHistory()
    {
        var ids = new[] { "TTN_922", "TSC_916", "JAM_022", "ETC_418", "ETC_075", "ETC_717",
            "BAR_318", "BAR_321", "WORK_005", "SCH_305", "SCH_623", "LOOT_542", "NX2_050",
            "TOY_518", "VAC_938", "ETC_372", "DEEP_014", "TOY_605", "TSC_940", "VAC_419", "BAR_910",
            "TSC_909", "TSC_915", "SW_095", "WON_012", "WON_062", "BE_EVENT_103", "BE_EVENT_106",
            "BE_EVENT_107", "BE_EVENT_108", "GDB_310", "NX2_019", "SW_012", "SW_444", "SW_446",
            "TOY_381", "WW_331", "DMF_515", "DMF_519", "RLK_573", "VAC_460", "TOY_510", "ETC_076",
            "REV_938", "TOY_519", "WC_017", "DED_004", "CS3_002", "MIS_027", "SW_075", "TTN_463",
            "WW_092", "WW_441", "REV_290", "WON_103", "GDB_452", "YOP_031", "ETC_357" };
        foreach (bool bot in new[] { false, true })
        foreach (string id in ids)
        {
            var (match,capture)=AnimationMatch(botTurn:bot);
            var owner=match.Game.CurrentPlayer;
            if (id is "BAR_318" or "BAR_321" or "WORK_005" or "ETC_717")
                owner.Hero.AddWeapon((Weapon)EngineEntity.FromCard(owner,Cards.FromId("LOOT_542")));
            ICharacter target=null;
            if (id is "ETC_717" or "JAM_022" or "BAR_910" or "NX2_019" or "RLK_573" or "VAC_460" or "ETC_076" or "CS3_002" or "MIS_027")
            {
                var side=id is "BAR_910" or "ETC_076" or "CS3_002"?owner:owner.Opponent;
                target=(Minion)EngineEntity.FromCard(side,Cards.FromId("CS2_200"),zone:side.BoardZone);
            }
            var source=EngineEntity.FromCard(owner,Cards.FromId(id),zone:owner.HandZone);
            SendDec20Batch2Play(match,capture,source,target,source is Minion or BoardObject?1:0,bot);
            Check(source.Zone!=owner.HandZone,id+" leaves hand");
            capture.SerializeAll();
            match.StopNpc();
        }
        Console.WriteLine($"PASS native R7, public ID & packet round-trip: {ids.Length} cards x two seats");

        var sample = new NativeMatch((_,__)=>{},Cards.FromId("HERO_03"),
            Enumerable.Repeat(Cards.FromId("CS2_231"),30),319);
        sample.Start();
        var one=sample.Game.Player1.Hero;
        var two=sample.Game.Player2.Hero;
        sample.PresentLinkedHeroes("HERO_03bg","HERO_08a");
        var project=typeof(NativeMatch).GetMethod("ToNativeHistoryEntity",BindingFlags.NonPublic|BindingFlags.Instance);
        string Sent(IPlayable e) => ((PegasusGame.PowerHistoryEntity)project.Invoke(sample,new object[] {
            PowerHistoryBuilder.ShowEntity(e).Entity,true,true,null,false })).Name;
        Check(Sent(one)=="HERO_03bg" && Sent(two)=="HERO_08a" && Sent(one.HeroPower)=="HERO_03bghp"
            && one.Card.Id=="HERO_03" && two.Card.Id=="HERO_08","linked skins and powers without engine hero mutation");
        sample.PresentLinkedHeroes("HERO_08a","HERO_08_future");
        Check(Sent(one)=="HERO_03" && Sent(two)=="HERO_08","unavailable presentation falls back safely");
        sample.StopNpc();
        Console.WriteLine("PASS linked portrait and skill presentation isolation");
    }
}
