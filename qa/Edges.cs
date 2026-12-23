using System.Windows;

partial class Line {
    async Task CheckEdges(nint[] ids){
        var a=ids[0];
        Rect[] Read()=>ids.Select(Win.Frame).ToArray();
        Rect[] row=[new(0,150,530,1100),new(546,150,560,1100),new(1122,150,680,1100),new(1818,150,742,1100)];
        Rect[] grid=[new(0,150,590,540),new(606,150,600,540),new(1222,150,1338,540),new(606,706,600,540)];
        Rect[] corner=[new(470,117,521,1275),new(0,117,461,1275),new(1003,117,835,1275),new(1849,117,685,779)];
        async Task Reset(Rect[] rects){
            ResetMotion();
            if(cornerChrome&&testHandles.Contains(a)&&Win.AppName(a)=="chrome")RaiseTestBrowser(a,-1,0,0,0,0,0x13);
            if(Win.IsIconic(a)){Win.Restore(a);await Task.Delay(230);}
            if(!Active.Contains(a)){Active.Insert(0,a);cards.Remove(a);Draw();}
            for(int i=0;i<ids.Length;i++)Win.Place(ids[i],rects[i]);
            Win.SetForegroundWindow(a);await Task.Delay(345);
            if(!Read().SequenceEqual(rects))throw new Exception("reset mismatch "+string.Join(" | ",Read()));
        }
        async Task<Rect[]> Drag(string name,Point end,int grip=160,int steps=17,string mode="normal"){
            var frames=Read();
            var p=new Point(frames[0].X+(cornerChrome?325:grip),frames[0].Y+16);
            if(cornerChrome){
                var offsets=new[]{325,335,345,355,385,410,440};
                var valid=offsets.FirstOrDefault(n=>n<frames[0].Width-150&&Win.ResizeHit(a,new Point(frames[0].X+n,p.Y))==2);
                if(valid==0)throw new Exception("no usable Chrome caption");
                p.X=frames[0].X+valid;
            }
            if(Win.ControlDown||Win.PrimaryDown||Win.GetAsyncKeyState(27)<0||!testHandles.Contains(a))throw new Exception("input unavailable");
            Move(p);await Task.Delay(90);
            if(Win.RootAt(p)!=a||(p-Win.Cursor).Length>3||Win.ResizeHit(a,p)!=2)throw new Exception("title bar obscured");
            bool stable=true;
            LocalSplit? preview=null;
            Log("CASE "+name);
            keybd_event(0xA2,0x1D,0,0);
            try{
                mouse_event(2,0,0,0,0);
                await Task.Delay(38);
                for(int i=1;i<=steps;i++){
                    if(Win.GetAsyncKeyState(27)<0)throw new Exception("interrupted");
                    if(mode=="early"&&i==steps-4)keybd_event(0xA2,0x1D,2,0);
                    var q=mode=="detour"&&i<steps/2?new Point(872,510):end;
                    Move(mode=="detour"?q:p+(q-p)*((double)i/steps));
                    await Task.Delay(steps<10?9:17);
                    stable&=Read().Skip(1).SequenceEqual(frames.Skip(1));
                }
                if(steps>=10)await Task.Delay(72);
                preview=splitPreview;
                if(preview?.Action==DropAction.Swap)Check(ShowsDestination(preview),"single swap destination and marker");
                if(preview?.Action==DropAction.Insert)Check(ShowsDestination(preview),"single insertion destination and marker");
                if(mode=="detour")Check(preview?.Action==DropAction.Swap,"detour swap preview");
                Log("preview "+(preview==null?"none":string.Join(",",preview.Indices)+" "+string.Join(" | ",preview.Slots)));
            }finally{
                mouse_event(4,0,0,0,0);
                if(mode!="instant")await Task.Delay(90);
                keybd_event(0xA2,0x1D,2,0);
            }
            await Task.Delay(310);
            var result=Read();
            Check(stable&&moving==0&&splitPreview==null&&GuidesCleared(),"steady and released");
            Log("result "+string.Join(" | ",result));
            if(preview!=null)Check(preview.Indices.Select(i=>result[i]).SequenceEqual(preview.Slots),"preview matches");
            return result;
        }
        await Reset(corner);
        var f=await Drag("bottom right, left grip",new(1815,943),175);
        Check(f[0]==new Rect(1848,906,712,486)&&f[1..].SequenceEqual(corner[1..]),"bottom right");
        await Reset(corner);
        f=await Drag("fast diagonal",new(2080,950),310,6);
        Check(f[0]==new Rect(1848,906,712,486),"fast drop");
        await Reset(corner);
        f=await Drag("Ctrl up immediately after mouse",new(2080,950),250,20,"instant");
        Check(f[0]==new Rect(1848,906,712,486),"mouse first commits");
        await Reset(corner);
        f=await Drag("Ctrl up before mouse",new(2080,950),220,20,"early");
        Check(f[0].Size==corner[0].Size&&f[1..].SequenceEqual(corner[1..]),"Ctrl first cancels");
        await Reset(row);
        f=await Drag("body",new(1420,550));
        Check(f[0]==row[2]&&f[2]==row[0]&&f[1]==row[1]&&f[3]==row[3],"body swap");
        f=await Drag("swap back without reset",new(240,550),480);
        Check(f.SequenceEqual(row),"exact original slots after swap back");
        f=await Drag("change target midway",new(2150,640),300,20,"detour");
        Check(f[0]==row[3]&&f[3]==row[0]&&f[1]==row[1]&&f[2]==row[2],"last preview wins");
        f=await Drag("right to left gap without reset",new(538,500),490);
        Check(f[3]==row[0]&&f[0]==row[1]&&f[1]==row[2]&&f[2]==row[3],"reverse insertion");
        await Reset(row);
        f=await Drag("narrow gap",new(1114,590));
        Check(f[1].Right<f[0].Left&&f[0].Right<f[2].Left&&f[3]==row[3],"insert between B and C");
        await Reset(row);
        f=await Drag("distant gap",new(1810,590));
        Check(f[2].Right<f[0].Left&&f[0].Right<f[3].Left,"insert between C and D");
        await Reset(grid);
        f=await Drag("top-bottom gap",new(901,698));
        Check(f[1].Bottom<f[0].Top&&f[0].Bottom<f[3].Top&&f[2]==grid[2],"vertical insert");
        await Reset(row);
        f=await Drag("rope priority",new(1480,48));
        Check(Win.IsIconic(a)&&cards.Contains(a)&&!Active.Contains(a)&&Active.Count==3,"rope");
        Check(f[1..].SequenceEqual(row[1..]),"remaining three keep exact slots after hang");
        Log("COMPLETE failures="+failures);
    }
}
