partial class Line {
    static int CheckJumpLists(){
        var dir=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var fallback=new Launcher("Spotify",System.IO.Path.Combine(dir,@"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\Spotify.lnk"),System.IO.Path.Combine(dir,@"Spotify\Spotify.exe"),null);
        var apps=TaskbarPins.Read() is {Length:>1} bytes?TaskbarPins.Resolve(bytes):new[]{fallback};
        foreach(var app in apps){
            var name=System.IO.Path.GetFileName(app.Executable)?.ToLowerInvariant();
            var list=JumpLists.Read(app);
            if(name is "spotify.exe" or "chrome.exe" or "msedge.exe")
                Console.WriteLine($"{name} entries={list.Count}, groups={list.Select(e=>e.Group).Distinct().Count()}, tasks={list.Count(e=>e.Group=="任务")}, recentlyPlayed={list.Count(e=>e.Group=="Recently Played")}");
        }
        Console.WriteLine($"PASS inspected {apps.Length} app menus");
        return 0;
    }
}
