using System.Net;
using System.Security.Cryptography;
using SoloStone.MatchLink;
using SoloStone.Server.Protocol;

namespace SoloStone.MatchLab;

// Runs four disposable Windows companions, using the production command parser
// and a local F6 channel. No installed game, user identity or player save is read.
internal sealed partial class SeatForm
{
    internal static async Task TournamentWindows(SeatForm a,SeatForm b,IPEndPoint endpoint,string root,CancellationToken token)
    {
        SeatForm Guest() => new(endpoint,true,true,device:new FriendIdentity(true,ECDsa.Create(ECCurve.NamedCurves.nistP256)))
            {ShowInTaskbar=false,Opacity=0};
        using var x=Guest();
        using var y=Guest();
        x.Show();y.Show();
        var group=new[]{a,b,x,y};
        async Task Wait(Func<bool> ok,string label)
        {
            for(int i=0;i<900;i++){if(ok())return;await Task.Delay(20,token);}
            throw new TimeoutException(label+" "+string.Join("/",group.Select(p=>p.eventState?.Stage+" "+p.eventHint)));
        }
        await Wait(()=>group.All(p=>p.connected && p.deck.Items.Count>1),"connect");
        foreach(var p in group)await p.RegisterPlayer();
        await Wait(()=>group.All(p=>p.self!=null),"roster");
        async Task<TournamentView> Ask(SeatForm p,params string[] args)
        {
            var old=p.eventState;
            p.eventHint="";
            await p.EventAction(["event",..args]);
            await Wait(()=>p.eventRequest==null,"event "+args[0]);
            if(p.eventState==null || ReferenceEquals(old,p.eventState) || p.eventHint!="")throw new InvalidDataException("event "+args[0]+" "+p.eventHint);
            return p.eventState;
        }
        string[] Button(SeatForm p,string action,string keys="")
        {
            var v=p.eventState!;
            return [action,v.Room!.Id,v.Round.ToString(),(v.Panel?.Step??-1).ToString(),v.Room.Revision.ToString(),keys];
        }
        var first=await Ask(a,"create","twin");
        var id=first.Room!.Id;
        for(int i=1;i<4;i++){await Ask(group[i],"view");await Ask(group[i],"join",id,(i+1).ToString());}
        foreach(var p in group)await Ask(p,Button(p,"ready"));
        var start=await Ask(a,"view");
        using var link=new SeatLink(Path.Combine(root,"f6-event"));
        await a.NativeEventView(link);
        var native=SeatChannel.ReadLobby(link.Location);
        if(native.Page!=LobbyPage.Tournament || native.Pictures is not {Length:>=2})throw new Exception("missing hero rows");
        var picture=native.Pictures!.First();
        SeatChannel.SendLobby(link.Location,native,LobbyIntent.EventRow,picture.Row);
        await a.NativeEventView(link);
        await a.NativeEventView(link);
        var marked=SeatChannel.ReadLobby(link.Location);
        int confirm=Array.IndexOf(marked.Targets,"确认锁定");
        if(confirm<0 || marked.Nonce==native.Nonce)throw new Exception("F6 selection not bound");
        SeatChannel.SendLobby(link.Location,marked,LobbyIntent.EventRow,confirm);
        await a.NativeEventView(link);
        await Wait(()=>a.eventRequest==null && a.eventState?.Panel?.Step==1,"F6 lock");
        var second=await Ask(x,"view");
        await Ask(x,Button(x,"move",second.Panel!.Choices.First().Key));
        var blind=await Ask(a,"view");
        var same=blind.Panel!.Candidates!.First();
        await Ask(a,Button(a,"move",same));
        await Ask(x,"view");await Ask(x,Button(x,"move",same));
        foreach(var captain in new[]{a,x})
        {
            var build=await Ask(captain,"view");
            await Ask(captain,Button(captain,"build",build.Pool!.First().Key));
        }
        foreach(var p in group)
        {
            await Ask(p,"view");
            await p.EventAction(["event",..Button(p,"confirm")]);
            await Wait(()=>p.eventRequest==null,"final confirmation");
        }
        await Wait(()=>group.All(p=>p.saved!=null && p.client?.State?.Phase=="mulligan"),"parallel boards");
        if(a.saved!.MatchId!=x.saved!.MatchId || a.saved.MatchId==b.saved!.MatchId)throw new Exception("wrong table");
        await a.Submit(ProtocolMessageTypes.Action,new ClientActionDto {Kind=ClientActionKind.Concede});
        await Wait(()=>a.ended && x.ended,"first terminal");
        a.ReturnToLobby();
        await Wait(()=>a.connected&&a.deck.Items.Count>0,"new connection");
        if(a.self==null)await a.RegisterPlayer();
        await Wait(()=>a.self!=null,"welcome back");
        var handoff=await Ask(a,"view");
        if(handoff.Watch==null)throw new Exception("teammate unavailable");
        await a.EventAction(["watch",handoff.Watch,"-1","0"]);
        await Wait(()=>a.watchState?.Frame!=null,"live teammate");
        var f=a.watchState!.Frame!;
        if(f.Two.Hand==null || f.One.Hand!=null)throw new Exception("wrong team mask");
        await y.Submit(ProtocolMessageTypes.Action,new ClientActionDto {Kind=ClientActionKind.Concede});
        await Wait(()=>y.ended && b.ended,"second terminal");
        var barrier=await Ask(a,"view");
        if(barrier.Games!=2 || barrier.Watch!=null || barrier.Stage!="break")throw new Exception("wrong score");
        Console.WriteLine("PASS four Windows companions: F6 lock, Rune commands, two boards, result return, teammate handoff and score");
        y.Close();x.Close();
    }
}
