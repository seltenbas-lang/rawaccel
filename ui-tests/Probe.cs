using System; using System.Diagnostics; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading;
static class P {
 delegate bool E(IntPtr h, IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, E e, IntPtr l);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 struct R { public int L,T,Rt,B; }
 static void Look(Process p, string tag) {
  p.Refresh();
  EnumChildWindows(p.MainWindowHandle, (h,l) => { var s=new StringBuilder(200); GetClassName(h,s,200);
   if (s.ToString().ToLower().Contains("listbox") && !s.ToString().ToLower().Contains("combo")) { R r; GetWindowRect(h,out r);
    using (var b=new Bitmap(1,1)) { string px=""; if (r.Rt>r.L) foreach (var y in new[]{r.T+25,(r.T+r.B)/2,r.B-20}) { using (var g=Graphics.FromImage(b)) g.CopyFromScreen(r.L+12,y,0,0,new Size(1,1)); px+=b.GetPixel(0,0).Name+" "; }
    Console.WriteLine(tag+" "+s+" visible="+((GetWindowLong(h,-16)&0x10000000)!=0)+" count="+SendMessage(h,0x18B,IntPtr.Zero,IntPtr.Zero)+" rect="+r.L+","+r.T+","+r.Rt+","+r.B+" pixels="+px); } }
   return true; }, IntPtr.Zero);
  using (var b=new Bitmap(1920,1080)) { using (var g=Graphics.FromImage(b)) g.CopyFromScreen(0,0,0,0,b.Size); Directory.CreateDirectory("../screenshots"); b.Save("../screenshots/"+tag+".png",ImageFormat.Png); }
 }
 static void Main(string[] a) {
  SetProcessDPIAware();
  for (int run=1; run<=4; run++) {
   if (run==3) { // several profiles
    var j=Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText("settings.json")); var ps=(Newtonsoft.Json.Linq.JArray)j["profiles"];
    for (int i=0;i<5;i++) { var c=ps[0].DeepClone(); c["name"]="Extra "+i; ps.Add(c); } File.WriteAllText("settings.json", j.ToString()); }
   SetCursorPos(1900,1000);
   var p=Process.Start(new ProcessStartInfo(Path.GetFullPath(a[0])){WorkingDirectory=Environment.CurrentDirectory,UseShellExecute=false});
   Thread.Sleep(5000); SetForegroundWindow(p.MainWindowHandle); Look(p,"run"+run+"-start");
   Thread.Sleep(1500); Look(p,"run"+run+"-later");
   p.CloseMainWindow(); if (!p.WaitForExit(5000)) { Look(p,"run"+run+"-stuck"); p.Kill(); p.WaitForExit(); }
  }
 }
}
