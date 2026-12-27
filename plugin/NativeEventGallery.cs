#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using SoloStone.MatchLink;
using UnityEngine;

// Only native Actor instances are displayed. No texture readback, exported artwork,
// custom card frames or additional input surfaces. Lifetime is the current menu page.
internal sealed class NativeEventGallery : IDisposable
{
    private sealed class Tile
    {
        internal UIBButton Button;
        internal LobbyPicture Picture;
        internal GameObject Model;
        internal bool Attempted;
        internal int Width,Height;
        internal bool Large;
    }
    private readonly List<Tile> tiles=new List<Tile>();
    private int selected=-1;
    private Tile enlarged;

    internal void Bind(UIBButton button,LobbyPicture picture)
    {
        if(tiles.Count<5)tiles.Add(new Tile {Button=button,Picture=picture});
    }

    private static void Remove(Tile tile)
    {
        if(tile.Model!=null)
        {
            tile.Model.SetActive(false);
            UnityEngine.Object.Destroy(tile.Model);
            tile.Model=null;
        }
    }

    private static void Load(Tile tile,Transform owner)
    {
        tile.Attempted=true;
        var art=tile.Picture;
        if(GameUtils.TranslateCardIdToDbId(art.CardId)!=art.Dbf ||
            GameUtils.TranslateDbIdToCardId(art.Dbf)!=art.CardId)return;
        var model=NativeCardHistory.Spawn(art.CardId,tile.Button.gameObject.layer,art.Hero,true);
        if(model==null)return;
        tile.Model=model;
        model.transform.SetParent(owner,true);
        NativeUiTree.MountInRenderPass(model,tile.Button);
        model.GetComponent<Actor>().UpdateMaterials();
    }

    internal void Tick(GameObject menu,Transform owner)
    {
        if(tiles.Count==0 || menu==null)return;
        var eye=NativeUiTree.PhoneOrLayerCameraOf(menu);
        if(eye==null)return;
        var pass=NativeUiTree.PhoneRenderPassOf(menu);
        bool loaded=false;
        for(int i=0;i<tiles.Count;i++)
        {
            var tile=tiles[i];
            if(tile.Button==null)continue;
            var row=NativeButtonKit.PlankBounds(tile.Button,eye,pass);
            if(row.width<=0 || row.height<=0)continue;
            if(row.Contains(Input.mousePosition) || selected<0)selected=i;
        }
        if(selected<0)return;
        if(enlarged?.Picture!=tiles[selected].Picture)
        {
            if(enlarged!=null)Remove(enlarged);
            enlarged=new Tile {Button=tiles[selected].Button,Picture=tiles[selected].Picture};
        }
        // The large preview is a separate native actor. Hovering never moves the
        // original thumbnail away from its row or changes the user's selection.
        for(int i=-1;i<tiles.Count;i++)
        {
            var tile=i<0?enlarged:tiles[i];
            if(tile.Button==null)continue;
            try
            {
                if(!loaded && !tile.Attempted)
                {
                    loaded=true;
                    Load(tile,owner);
                }
                bool large=i<0;
                if(tile.Model==null || tile.Width==Screen.width && tile.Height==Screen.height && tile.Large==large)continue;
                var row=NativeButtonKit.PlankBounds(tile.Button,eye,pass);
                var bounds=DeckLayout.ScreenRect(menu,eye,pass);
                float edge=Screen.height*.025f;
                float space=large ? Screen.width-bounds.xMax-2*edge : bounds.xMin-2*edge;
                if(space<32f || row.height<8f || row.width<=0 || bounds.width<=0)
                {tile.Model.SetActive(false);continue;}
                var pose=tile.Model.transform;
                tile.Model.SetActive(true);
                var origin=NativeUiTree.ProjectPoint(tile.Button.transform.position,eye,pass);
                if(origin.z<=0)continue;
                origin.z*=.96f;
                origin.x=large ? bounds.xMax+edge+space*.5f : row.xMin-row.height*.53f;
                origin.y=large ? Screen.height*.54f : row.center.y;
                pose.position=NativeUiTree.UnprojectPoint(origin,eye,pass);
                pose.rotation=Quaternion.LookRotation(eye.transform.up,-eye.transform.forward);
                var actor=tile.Model.GetComponent<Actor>();
                var mesh=actor.GetMeshRenderer();
                if(mesh==null || actor.GetPortraitTexture()==null)
                {pose.position=new Vector3(1000,-1000,-1000);continue;}
                var box=DeckLayout.Project(mesh.bounds,eye,pass:pass);
                if(box.height<=0 || box.width<=0)continue;
                float height=large ? Screen.height*.42f : row.height*.95f;
                float scale=Mathf.Min(height/box.height,space/box.width);
                pose.localScale*=scale;
                box=DeckLayout.Project(mesh.bounds,eye,pass:pass);
                NativeUiTree.MoveOnScreen(pose,eye,pass,box.center,new Vector2(origin.x,origin.y));
                tile.Width=Screen.width;tile.Height=Screen.height;tile.Large=large;
            }
            catch(Exception ex) when(ex is not OutOfMemoryException)
            {
                Remove(tile);
                NativeProfileSelector.Log("EVENT_PREVIEW unavailable "+ex.GetType().Name);
            }
        }
    }

    public void Dispose()
    {
        if(enlarged!=null)Remove(enlarged);
        enlarged=null;
        foreach(var tile in tiles)Remove(tile);
        tiles.Clear();
    }
}
#endif
