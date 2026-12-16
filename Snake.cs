using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Security.Cryptography;

[ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
interface ShellWindows {
    [DispId(0x60020008)] [return:MarshalAs(UnmanagedType.IDispatch)]
    object Find(ref object loc,ref object root,int kind,out int hwnd,int options);
}
[ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Services {
    void Query(ref Guid service,ref Guid iid,out Browser browser);
}
[ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Browser {
    void GetWindow(out IntPtr hwnd);void Help();void InsertMenus();void SetMenu();void RemoveMenus();
    void Status();void Enable();void Translate();void Browse();void Stream();void Control();void Send();
    void Active([MarshalAs(UnmanagedType.IUnknown)]out object view);
}
[ComImport,Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface View {
    void Mode();void SetMode();void Folder();
    void Item(int i,out IntPtr pidl);
    void Count(int flags,out int count);
    void Items();void Selection();void Focus();
    void Position(IntPtr pidl,out Point pos);
    void Spacing(out Point size);
    void DefaultSpacing();void AutoArrange();void Select(int i,int flags);
    void Place(int n,[MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)]IntPtr[] ids,[MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)]Point[] points,int flags);
    void Group();void GetGroup();void SetProperty();void Property();void Tiles();void ExtendedTiles();void Text();
    void SetFlags(int mask,int flags);
    void Flags(out int flags);
    void SortCount();void SetSort();void Sort();void GetItem();void Visible();void Selected();
    void GetSelection();void State();void Invoke();void SetSize();void Size();void SetSubset();void Subset();
    void SetRedraw(int enabled);
}
partial class Snake {
    [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(IntPtr id,uint mode,[MarshalAs(UnmanagedType.LPWStr)]out string path);
    static View view;

    static void Connect(){
        object loc=0,root=null;int hwnd;
        var windows=(ShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
        var service=(Services)windows.Find(ref loc,ref root,8,out hwnd,1);
        Guid top=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), iid=typeof(Browser).GUID;
        Browser browser;service.Query(ref top,ref iid,out browser);
        object v;browser.Active(out v);
        view=(View)v;
    }
}


partial class Snake {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w,int flag);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,Keys key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern void SHChangeNotify(int ev,int flags,string path,IntPtr unused);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr last,string type,string title);
    static IntPtr Desktop(){
        foreach(string type in new[]{"Progman","WorkerW"}){
            IntPtr w=IntPtr.Zero;
            while((w=FindWindowEx(IntPtr.Zero,w,type,null))!=IntPtr.Zero){
                IntPtr child=FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null);
                if(child!=IntPtr.Zero)return child;
            }
        }
        return IntPtr.Zero;
    }
    const string Bin="::{645FF040-5081-101B-9F08-00AA002F954E}";
    const int Arrange=1, Snap=4, NoIcons=0x1000, Position=0x80;
    static readonly string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    static readonly string state=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DesktopSnake.layout");
    static IntPtr host;
    static readonly Random rng=new Random();
    static readonly List<int> cells=new List<int>();
    static readonly List<IconItem> body=new List<IconItem>();
    static List<IconItem> menu, originals;
    static IconItem snack;
    static int cols,rows,food=-1,direction=1,next=1;
    static Point origin,step;
    static string session;

    class IconItem {
        public string Name;
        public IntPtr Id;
        public Point At;
        ~IconItem(){Marshal.FreeCoTaskMem(Id);}
    }
    static List<IconItem> Read(){
        int n;view.Count(2,out n);
        var result=new List<IconItem>();
        for(int i=0;i<n;i++){
            var item=new IconItem();
            view.Item(i,out item.Id);
            view.Position(item.Id,out item.At);
            Marshal.ThrowExceptionForHR(SHGetNameFromIDList(item.Id,0x80028000,out item.Name));
            result.Add(item);
        }
        return result;
    }
    static void Move(IEnumerable<IconItem> icons,Point[] points){
        var ids=icons.Select(i=>i.Id).ToArray();
        if(ids.Length==0)return;
        view.Place(ids.Length,ids,points,Position);
        // Explorer can defer painting indefinitely while positions keep changing.
        view.SetRedraw(1);
        GC.KeepAlive(icons);
    }
    static bool OnDesktop(){return host!=IntPtr.Zero && GetForegroundWindow()==host;}
    static void ShowDesktop(){
        IntPtr window=Desktop();if(window==IntPtr.Zero)throw new InvalidOperationException();
        host=GetAncestor(window,2);
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        shell.MinimizeAll();
        Thread.Sleep(350);
        for(int i=0;i<20 && !OnDesktop();i++){
            SetForegroundWindow(host);Thread.Sleep(50);
        }
        if(!OnDesktop() || !IsWindowVisible(window))throw new InvalidOperationException("Desktop unavailable");
    }

    // Persist positions before changing Explorer. The watcher can replay them after a crash.
    static void Save(int flags){
        session=Guid.NewGuid().ToString("N");
        using(var w=new BinaryWriter(File.Create(state+".tmp"))){
            w.Write(session);w.Write(flags);w.Write(originals.Count);
            foreach(var item in originals){w.Write(item.Name);w.Write(item.At.X);w.Write(item.At.Y);}
        }
        File.Move(state+".tmp",state);
    }
    static string CopyPath(int number){
        return Path.Combine(desktop,"Snake-"+session+"-"+number+".lnk");
    }
    static string Digest(string path){
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(file));
    }
    static bool Restore(){
        if(!File.Exists(state))return true;
        var saved=new Dictionary<string,Point>(StringComparer.OrdinalIgnoreCase);
        int flags;
        bool cleaned=true;
        using(var r=new BinaryReader(File.OpenRead(state))){
            session=Guid.ParseExact(r.ReadString(),"N").ToString("N");
            flags=r.ReadInt32();
            int count=r.ReadInt32();
            for(int i=0;i<count;i++)saved.Add(r.ReadString(),new Point(r.ReadInt32(),r.ReadInt32()));
            // An interrupted append cannot have created its shortcut yet.
            while(r.BaseStream.Length-r.BaseStream.Position>=49){
                string copy=CopyPath(r.ReadInt32()),hash=r.ReadString();
                try{
                    if(File.Exists(copy) && Digest(copy)==hash)File.Delete(copy);
                }catch(IOException){cleaned=false;}
                catch(UnauthorizedAccessException){cleaned=false;}
            }
        }
        var live=Read().Where(i=>saved.ContainsKey(i.Name)).ToList();
        Move(live,live.Select(i=>saved[i.Name]).ToArray());
        view.SetFlags(Arrange|Snap|NoIcons,flags&(Arrange|Snap|NoIcons));
        Thread.Sleep(600);
        var check=Read().Where(i=>saved.ContainsKey(i.Name)).ToList();
        int current;view.Flags(out current);
        bool ok=cleaned && ((current^flags)&(Arrange|Snap|NoIcons))==0 &&
            check.Count==saved.Count && check.All(i=>i.At==saved[i.Name]);
        Console.WriteLine("restored "+check.Count+"/"+saved.Count+" exact="+ok);
        if(ok)File.Delete(state);
        return ok;
    }
    static void Recover(){
        for(int i=0;i<4 && File.Exists(state);i++){
            try{Connect();if(Restore())return;}
            catch(Exception e){Console.WriteLine(e);}
            Thread.Sleep(400);
        }
    }
    static string Duplicate(IconItem source){
        string name=CopyPath(body.Count);
        string hash=Digest(source.Name);
        using(var w=new BinaryWriter(File.Open(state,FileMode.Append))){
            w.Write(body.Count);w.Write(hash);
        }
        File.Copy(source.Name,name,false);
        SHChangeNotify(2,5,name,IntPtr.Zero);
        return name;
    }
    static Point Cell(int n){
        return new Point(origin.X+n%cols*step.X,origin.Y+n/cols*step.Y);
    }
    static string pending;
    static void Feed(){
        if(pending!=null){
            snack=Read().FirstOrDefault(x=>String.Equals(x.Name,pending,StringComparison.OrdinalIgnoreCase));
            if(snack==null)return;
            pending=null;
        }else{
            snack=menu[rng.Next(menu.Count)];
            if(body.Contains(snack)){
                pending=Duplicate(snack);
                snack=null;
                food=-1;
                return;
            }
        }
        int skip=rng.Next(cols*rows-cells.Count);
        for(food=0;cells.Contains(food)||skip-- > 0;food++){}
        Move(new[]{snack},new[]{Cell(food)});
    }
    const int CellMs=300, FrameMs=32;
    static int Destination(int turn){
        int p=cells[0]+turn;
        if(p<0 || p>=cols*rows || turn==1 && p%cols==0 || turn==-1 && p%cols==cols-1)return -1;
        return p;
    }
    // Each segment follows the previous segment's path, including around corners.
    static void Slide(int target,int elapsed){
        Point end=Cell(target);
        var points=new Point[cells.Count];
        for(int i=0;i<cells.Count;i++){
            Point start=Cell(cells[i]);
            points[i]=new Point(start.X+(end.X-start.X)*elapsed/CellMs,
                                start.Y+(end.Y-start.Y)*elapsed/CellMs);
            end=start;
        }
        Move(body,points);
    }
    static bool Arrive(int p){
        if(p!=food)cells.RemoveAt(cells.Count-1);
        if(cells.Contains(p))return false;
        cells.Insert(0,p);
        if(p==food){
            body.Add(snack);snack=null;
            Move(new[]{body.Last()},new[]{Cell(cells.Last())});
            if(cells.Count==cols*rows)return false;
        }
        if(snack==null)Feed();
        return true;
    }
    // A message-only HWND keeps WM_HOTKEY deliverable during Explorer COM calls.
    sealed class Controls : NativeWindow, IDisposable {
        readonly Keys[] keys={Keys.Up,Keys.Left,Keys.Down,Keys.Right,Keys.W,Keys.A,Keys.S,Keys.D,Keys.Escape};
        readonly int[] turns={-cols,-1,cols,1};
        readonly HashSet<int> fallback=new HashSet<int>(),pressed=new HashSet<int>();
        int buffered;
        bool quit;
        public Controls(){
            CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
            for(int i=0;i<keys.Length;i++)
                if(!RegisterHotKey(Handle,i+1,0x4000,keys[i]))fallback.Add(i);
        }
        public void Dispose(){
            for(int i=0;i<keys.Length;i++)
                if(!fallback.Contains(i))UnregisterHotKey(Handle,i+1);
            DestroyHandle();
        }
        void Press(int i){
            if(i<0 || i>=keys.Length)return;
            if(keys[i]==Keys.Escape){quit=true;return;}
            int turn=turns[i%4];
            if(turn==next || turn==-next)return;
            if(next==direction)next=turn;
            else if(buffered==0)buffered=turn;
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x312)Press((int)m.WParam-1);
            else base.WndProc(ref m);
        }
        public void Run(Process guard){
            var clock=Stopwatch.StartNew();
            long due=500-CellMs, last=due;
            int elapsed=0,target=-1;
            while(OnDesktop() && !guard.HasExited){
                Application.DoEvents();
                foreach(int i in fallback){
                    if(GetAsyncKeyState((int)keys[i])>=0)pressed.Remove(i);
                    else if(pressed.Add(i))Press(i);
                }
                if(quit || !OnDesktop())return;
                long now=clock.ElapsedMilliseconds;
                if(now>=due){
                    if(target<0){
                        target=Destination(next);
                        // Give the player one turn interval at the edge.
                        if(target<0){
                            if(now-last>=CellMs)return;
                            Thread.Sleep(8);
                            continue;
                        }
                        direction=next;
                        if(buffered!=0){next=buffered;buffered=0;}
                        last=now;
                    }
                    // Bound the distance after a slow Explorer call instead of jumping ahead.
                    elapsed+= (int)Math.Min(now-last,2*FrameMs);
                    last=now;
                    if(elapsed>0)Slide(target,Math.Min(elapsed,CellMs));
                    if(elapsed>=CellMs){
                        if(!Arrive(target))return;
                        target=-1;
                        elapsed=0;
                        due=now;
                        continue;
                    }
                    due=Math.Min(due+FrameMs,now+CellMs-elapsed);
                    if(due<=now)due=now+FrameMs;
                }
                Thread.Sleep((int)Math.Max(1,Math.Min(8,due-clock.ElapsedMilliseconds)));
            }
        }
    }
    static void Play(Process guard){
        ShowDesktop();
        int flags;view.Flags(out flags);
        originals=Read();
        var bin=originals.FirstOrDefault(i=>i.Name.Equals(Bin,StringComparison.OrdinalIgnoreCase));
        menu=originals.Where(i=>i.Name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) && File.Exists(i.Name)).ToList();
        if(bin==null || menu.Count==0)throw new InvalidOperationException("Missing bin or shortcuts");
        view.Spacing(out step);
        var screen=Screen.PrimaryScreen.WorkingArea;
        cols=(screen.Width/step.X-1)|1;rows=(screen.Height/step.Y-1)|1;
        if(cols<3 || rows<3)return;
        origin=new Point(screen.Left-SystemInformation.VirtualScreen.Left+(screen.Width-cols*step.X)/2+bin.At.X%step.X,
                         screen.Top-SystemInformation.VirtualScreen.Top+(screen.Height-rows*step.Y)/2+bin.At.Y%step.Y);
        Save(flags);
        view.SetFlags(Arrange|Snap|NoIcons,0);
        view.Select(-1,4);
        cells.Add(rows/2*cols+cols/2);body.Add(bin);
        Move(originals,originals.Select((x,i)=>x==bin?Cell(cells[0]):new Point(-500-i*step.X,-500)).ToArray());
        using(var input=new Controls())input.Run(guard);
    }
    [STAThread]static void Main(string[] args){
        SetProcessDPIAware();
        try{
            using(var self=Process.GetCurrentProcess()){
                if(args.Length==1){
                    using(var parent=Process.GetProcessById(int.Parse(args[0]))){
                        if(parent.MainModule.FileName!=self.MainModule.FileName)return;
                        parent.WaitForExit();Recover();
                    }
                    return;
                }
                bool first;
                using(var mutex=new Mutex(true,@"Local\DesktopSnake.18c615b9",out first)){
                    if(!first)return;
                    Recover();if(File.Exists(state))return;
                    Connect();
                    using(var guard=Process.Start(self.MainModule.FileName,self.Id.ToString())){
                        try{Play(guard);}finally{Recover();}
                    }
                }
            }
        }catch(Exception e){Console.WriteLine(e);}
    }
}
