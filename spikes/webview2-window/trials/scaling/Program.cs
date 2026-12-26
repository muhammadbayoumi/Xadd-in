using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Threading.Tasks; using System.Windows.Forms; using Microsoft.Web.WebView2.Core; using Microsoft.Web.WebView2.WinForms;
static class P {
 [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
 [DllImport("user32")] static extern IntPtr GetThreadDpiAwarenessContext();
 [DllImport("user32")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
 [DllImport("user32")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
 [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32")] static extern uint GetDpiForSystem();
 [DllImport("user32")] static extern bool EnumChildWindows(IntPtr h, EP p, IntPtr l); delegate bool EP(IntPtr h, IntPtr l);
 [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
 [DllImport("user32")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, ref RECT l);
 [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
 [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RECT r);
 static string Name(IntPtr c){ for(int i=1;i<=5;i++) if(AreDpiAwarenessContextsEqual(c,new IntPtr(-i))) return new[]{"","UNAWARE","SYSTEM","PMv1","PMv2","GDISCALED"}[i]; return "?"; }
 static void L(string s){ Console.WriteLine(s); Console.Out.Flush(); }
 static string dir = AppDomain.CurrentDomain.BaseDirectory, udf;
 class F: Form { protected override bool ShowWithoutActivation => true; public int Dpis; public F(string t){ Text=t; ShowInTaskbar=false; StartPosition=FormStartPosition.Manual; Location=new Point(-4000,100); AutoScaleMode=AutoScaleMode.None; ClientSize=new Size(900,600);} 
  protected override void WndProc(ref Message m){ if(m.Msg==0x2E0) Dpis++; base.WndProc(ref m);} protected override void OnDpiChanged(DpiChangedEventArgs e){ L("   OnDpiChanged "+e.DeviceDpiOld+"->"+e.DeviceDpiNew); base.OnDpiChanged(e);} }
 static CoreWebView2Controller Ctl(WebView2 v)=>(CoreWebView2Controller)typeof(WebView2).GetField("_coreWebView2Controller",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(v);
 static void Tree(Form f){ L($"   form ctx={Name(GetWindowDpiAwarenessContext(f.Handle))} dpi={GetDpiForWindow(f.Handle)} DeviceDpi={f.DeviceDpi}"); EnumChildWindows(f.Handle,(h,l)=>{var s=new StringBuilder(200);GetClassName(h,s,200);L($"   child {s} ctx={Name(GetWindowDpiAwarenessContext(h))} dpi={GetDpiForWindow(h)}");return true;},IntPtr.Zero); }
 static async Task<F> Open(string name, int ctx, Task<CoreWebView2Environment> env, bool blockOnlyCreate){
  L("== "+name); IntPtr old=IntPtr.Zero; F f; WebView2 v; Task t;
  if(ctx!=0) old=SetThreadDpiAwarenessContext(new IntPtr(ctx));
  try { f=new F(name); v=new WebView2{Dock=DockStyle.Fill}; f.Controls.Add(v); f.Tag=v; f.Show(); t=v.EnsureCoreWebView2Async(await env); }
  finally { if(ctx!=0) SetThreadDpiAwarenessContext(old); }
  try { await t; } catch(Exception e){ L("   FAILED "+e.GetType().Name+" 0x"+e.HResult.ToString("X8")+" "+e.Message.Split('\n')[0]); return f; }
  L("   thread after await="+Name(GetThreadDpiAwarenessContext()));
  var c=Ctl(v); L($"   controller scale={c.RasterizationScale} detect={c.ShouldDetectMonitorScaleChanges} mode={c.BoundsMode} bounds={c.Bounds}");
  var done=new TaskCompletionSource<bool>(); v.CoreWebView2.NavigationCompleted+=(s,e)=>done.TrySetResult(true); v.CoreWebView2.NavigateToString("<body>x"); await done.Task;
  L("   page "+await v.CoreWebView2.ExecuteScriptAsync("innerWidth+'x'+innerHeight+' @'+devicePixelRatio")); Tree(f); return f; }
 static async Task Run(){
  L($"process {(Environment.Is64BitProcess?64:32)}-bit thread={Name(GetThreadDpiAwarenessContext())} systemDpi={GetDpiForSystem()} runtime={CoreWebView2Environment.GetAvailableBrowserVersionString()}");
  var env=CoreWebView2Environment.CreateAsync(null,udf); await env;
  var a=await Open("A: PMv2 block, as DpiContext",-4,env,false);
  // simulated WM_DPICHANGED 
  RECT r; GetWindowRect(a.Handle,out r); var before=a.Bounds; var s2=new RECT{L=r.L,T=r.T,R=r.L+(r.R-r.L)*3/2,B=r.T+(r.B-r.T)*3/2};
  SendMessage(a.Handle,0x2E0,(IntPtr)(144|(144<<16)),ref s2); L($"   sent WM_DPICHANGED 144: bounds {before} -> {a.Bounds}, DeviceDpi={a.DeviceDpi}, controller scale={Ctl((WebView2)a.Tag).RasterizationScale}");
  a.WindowState=FormWindowState.Minimized; await Task.Delay(300); L("   minimized: controller bounds="+Ctl((WebView2)a.Tag).Bounds+" visible="+Ctl((WebView2)a.Tag).IsVisible); a.WindowState=FormWindowState.Normal; await Task.Delay(300); L("   restored: controller bounds="+Ctl((WebView2)a.Tag).Bounds+" page "+await ((WebView2)a.Tag).CoreWebView2.ExecuteScriptAsync("innerWidth+'x'+innerHeight+' @'+devicePixelRatio+' '+document.visibilityState"));
  { var v=(WebView2)a.Tag; var c=Ctl(v); string js="innerWidth+'x'+innerHeight+' @'+devicePixelRatio+' resizes='+window.n+' mq='+window.q"; await v.CoreWebView2.ExecuteScriptAsync("n=0;q=0;addEventListener('resize',()=>n++);matchMedia('(resolution: '+devicePixelRatio+'dppx)').addEventListener('change',()=>q++)"); c.RasterizationScale=2.0; await Task.Delay(500); L("   RasterizationScale=2 by code: page "+await v.CoreWebView2.ExecuteScriptAsync(js)+" bounds="+c.Bounds+" detect="+c.ShouldDetectMonitorScaleChanges); c.RasterizationScale=1.25; await Task.Delay(300); L("   back to 1.25: "+await v.CoreWebView2.ExecuteScriptAsync(js)); }
  var b=await Open("B: no block, same environment (first one still open)",0,env,false);
  a.Close(); b.Close(); 
  var env2=CoreWebView2Environment.CreateAsync(null,udf+"2"); await env2;
  var d=await Open("C: no block, own environment",0,env2,false); d.Close();
  SetThreadDpiAwarenessContext(new IntPtr(-3)); L("thread now PMv1, as Microsoft says Excel's main thread is"); var env3=CoreWebView2Environment.CreateAsync(null,udf+"3"); await env3; var e1=await Open("D: PMv1 thread, no block",0,env3,false); var e2=await Open("E: PMv2 block beside D, same environment",-4,env3,false); e1.Close(); e2.Close(); //: same folder as system-aware, after close
 }
 [STAThread] static int Main(string[] args){ udf=Path.Combine(dir,"udf"+(Environment.Is64BitProcess?"64":"32")); Application.EnableVisualStyles();
  if(args.Length>0){ return Bench(args); }
  SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); var t=Run(); t.ContinueWith(x=>{ if(x.IsFaulted) L(x.Exception.ToString()); Application.ExitThread(); },TaskScheduler.FromCurrentSynchronizationContext()); Application.Run(); return 0; }
 static int Bench(string[] a){ SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); Func<Task> go=async()=>{ SetThreadDpiAwarenessContext(new IntPtr(-4)); var o=new CoreWebView2EnvironmentOptions("--disable-features=CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows"); var env=await CoreWebView2Environment.CreateAsync(null,udf+"b",o); var f=new F("bench"); f.ClientSize=new Size(1600,900); var v=new WebView2{Dock=DockStyle.Fill}; f.Controls.Add(v); f.Show(); await v.EnsureCoreWebView2Async(env); v.CoreWebView2.SetVirtualHostNameToFolderMapping("bench.invalid",a[0],CoreWebView2HostResourceAccessKind.Deny); var done=new TaskCompletionSource<string>(); v.CoreWebView2.WebMessageReceived+=(s,e)=>{ var m=e.TryGetWebMessageAsString(); L(m); if(m=="END") done.TrySetResult(m);}; v.CoreWebView2.Navigate("https://bench.invalid/bench.html"); await done.Task; f.Close(); }; go().ContinueWith(x=>{ if(x.IsFaulted) L(x.Exception.ToString()); Application.ExitThread(); },TaskScheduler.FromCurrentSynchronizationContext()); Application.Run(); return 0; }
}
