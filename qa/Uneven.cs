using System.Windows;

partial class Line {
    async Task CheckUneven(nint[] ids){
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(850);
        var (a,b,c,d,e)=(ids[0],ids[1],ids[2],ids[3],ids[4]);
        Rect[] scene=[new(0,268,800,955),new(809,117,1240,1275),new(2058,117,502,1275)];
        Rect small=new(974,267,478,954);
        var original=new[]{a,b,c};
        Rect[] Read()=>original.Select(Win.Frame).ToArray();
        void Trace(string name)=>Log($"CASE {name} "+string.Join(" | ",Active.Select(Win.Frame)));
        foreach(var h in original){AddCard(h);await Task.Delay(460);}
        async Task SetUp(bool fill){
            ResetMotion();History.Clear();refillHistory.Clear();vacancies.Clear();columnRestores.Clear();
            for(int i=0;i<3;i++){
                var r=fill&&i==1?small:scene[i];
                Win.Place(original[i],r);positions[original[i]]=r;
            }
            await Task.Delay(380);
            if(fill){ToggleColumn(b);await Task.Delay(350);}
            Trace("three before");
            Check(Read().SequenceEqual(scene),"initial uneven columns");
        }
        void CheckFour(nint extra){
            Trace("four");
            var now=Read();
            Check(Active.Count==4&&Active.Contains(extra)&&!Win.IsIconic(extra),"fourth visible");
            Check(now[1].Top==scene[1].Top&&now[1].Height==scene[1].Height,"middle stays full height");
            Check(now.Select((r,i)=>r.Top==scene[i].Top&&r.Height==scene[i].Height).All(x=>x),"all old vertical bounds preserved");
            Check(Admission.Clear(Active.Select(Win.Frame).ToArray(),1)&&Active.Select(Win.Frame).All(BoundsForGesture.Contains),"within workspace and separate");
        }
        async Task Restored(string label){
            await Task.Delay(680);
            Trace(label);
            Check(Active.SequenceEqual(original)&&Read().SequenceEqual(scene),"restore exact "+label);
            Check(original.All(h=>positions[h]==Win.Frame(h)),"stored frames match "+label);
        }
        await SetUp(true);
        Check(BeforeAdmission(b,Win.Frame(b))==scene[1],"join keeps visible double-click fill");
        Check(BeforeFill(b,Win.Frame(b))==small,"explicit undo still knows prior frame");
        restoreFrames[b]=(Win.Pid(b),scene[1],BoundsForGesture);
        Check(BeforeAdmission(b,BoundsForGesture)==small,"nested global maximize still unwinds both fills");
        restoreFrames.Remove(b);
        AddCard(d);await Task.Delay(660);
        CheckFour(d);
        var joined=Active.Select(Win.Frame).ToArray();
        Win.ShowWindowAsync(d,7);await Restored("minimize");
        AddCard(d);await Task.Delay(660);
        Check(Active.Select(Win.Frame).SequenceEqual(joined),"reopen recovers four exact slots");
        Win.ShowWindowAsync(d,7);await Restored("repeat minimize");
        await SetUp(false);
        AddCard(d);await Task.Delay(660);
        CheckFour(d);
        Hang(d);await Restored("hang");
        await SetUp(true);
        Point point=new(1780,750);
        ShowDropOutline(d,point);
        var preview=dropMap!;
        var prediction=preview.Select(point,out var side);
        Check(side==DropKind.Right&&prediction!=null,"right split preview");
        HideDrop();
        AddCard(d,point,preview);await Task.Delay(660);
        CheckFour(d);
        Check(prediction!=null&&Active.Select(Win.Frame).SequenceEqual(prediction),"drop matches preview");
        Win.ShowWindowAsync(d,7);await Restored("drop and minimize");
        await SetUp(true);
        AddCard(d);await Task.Delay(660);
        AddCard(e);await Task.Delay(400);
        Check(picker!=null,"replacement regions ready");
        picker?.Close();
        ReplaceWindow(e,d);await Task.Delay(650);
        CheckFour(e);
        Win.ShowWindowAsync(e,7);await Restored("replace and minimize");
        AddCard(e);await Task.Delay(660);
        CheckFour(e);
        var edited=Read();
        edited[1].Y+=60;edited[1].Height-=90;
        Win.Place(b,edited[1]);await Task.Delay(400);
        Check(Win.Frame(b)==edited[1],"edited middle accepted");
        Win.ShowWindowAsync(e,7);await Task.Delay(700);
        Check(Active.SequenceEqual(original)&&Read().SequenceEqual(edited),"preserve edit made while four visible");
        await SetUp(true);
        AddCard(d);await Task.Delay(660);
        CheckFour(d);
        PostMessageW(d,16,0,0);await Task.Delay(400);
        await Restored("close");
        Check(!Win.IsWindowAlive(d)&&!cards.Contains(d),"closed fourth gone");
        await Task.Delay(1650);Check(Read().SequenceEqual(scene),"stable after refresh");
        Log("COMPLETE failures="+failures);
    }
}
