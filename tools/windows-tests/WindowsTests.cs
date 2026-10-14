using System;
using System.Collections;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

// Runs against the built application, on the real .NET Framework and interactive desktop.
internal static class WindowsTests
{
    private static readonly Assembly Product = typeof(rattlepop.App).Assembly;
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static readonly List<object> Results = new List<object>();
    private static ApplicationSettingsBase Settings;
    private static TestApp App;
    private static rattlepop.SettingsWindow Window;
    private static object Detector;
    private static string Output;
    private static int Assertions;
    private static int Failures;

    private sealed class TestApp : rattlepop.App
    {
        protected override void OnStartup(StartupEventArgs e) { }
        protected override void OnExit(ExitEventArgs e) { }
    }
    private static Type T(string name) { return Product.GetType("rattlepop." + name, true); }
    private static object Call(object target, string name, params object[] args)
    {
        var type = target as Type ?? (target is rattlepop.App ? typeof(rattlepop.App) : target.GetType());
        var method = type.GetMethods(Flags).Single(m => m.Name == name && m.GetParameters().Length == args.Length && m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsByRef || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
        try { return method.Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    private static object Get(object target, string name)
    {
        var type = target as Type ?? (target is rattlepop.App ? typeof(rattlepop.App) : target.GetType());
        var instance = target is Type ? null : target;
        var field = type.GetField(name, Flags);
        return field != null ? field.GetValue(instance) : type.GetProperty(name, Flags).GetValue(instance, null);
    }
    private static void Set(object target, string name, object value)
    {
        var type = target as Type ?? (target is rattlepop.App ? typeof(rattlepop.App) : target.GetType());
        var field = type.GetField(name, Flags);
        if (field != null) field.SetValue(target is Type ? null : target, value);
        else type.GetProperty(name, Flags).SetValue(target is Type ? null : target, value, null);
    }
    private static object AppCall(string name, params object[] args) { return Call(typeof(rattlepop.App), name, args); }
    private static void A(bool value, string message) { Assertions++; if (!value) throw new Exception(message); }
    private static void Test(string name, Action action)
    {
        var watch = Stopwatch.StartNew();
        string error = null;
        try { action(); Console.WriteLine("PASS " + name); }
        catch (Exception e) { Failures++; error = e.ToString(); Console.WriteLine("FAIL " + name + ": " + e.Message); }
        Results.Add(new { name, passed = error == null, milliseconds = watch.ElapsedMilliseconds, error });
        WriteReport();
    }
    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame);
    }
    private static object Await(object value)
    {
        var task = (Task)value;
        var watch = Stopwatch.StartNew();
        while (!task.IsCompleted && watch.ElapsedMilliseconds < 10000) Pump(10);
        if (!task.IsCompleted) throw new TimeoutException("Operation did not finish in ten seconds.");
        task.GetAwaiter().GetResult();
        return task.GetType().GetProperty("Result") == null ? null : Get(task, "Result");
    }
    private static void Hook(object source, string eventName, string methodName)
    {
        var info = source.GetType().GetEvent(eventName, Flags);
        info.GetAddMethod(true).Invoke(source, new object[] { Delegate.CreateDelegate(info.EventHandlerType, App, typeof(rattlepop.App).GetMethod(methodName, Flags)) });
    }
    private static void AppSet(string name, object value) { typeof(rattlepop.App).GetField(name, Flags).SetValue(App, value); }
    private static void AppInvoke(string name, params object[] args)
    {
        try { typeof(rattlepop.App).GetMethod(name, Flags).Invoke(App, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        Output = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "rattlepop-windows-results");
        Directory.CreateDirectory(Output);
        Settings = (ApplicationSettingsBase)Get(T("Properties.Settings"), "Default");
        if (args.Length > 1 && args[1] == "--verify-persisted")
            return !(bool)Settings["SettingsUpgradeRequired"] && (bool)Settings["HasRunBefore"] && (string)Settings["ThemeMode"] == "System" ? 0 : 1;
        POINT originalPoint; GetCursorPos(out originalPoint);
        var originalWindow = GetForegroundWindow();
        try
        {
            A(Process.GetCurrentProcess().SessionId != 0 && Environment.UserInteractive, "An interactive desktop is required.");
            App = new TestApp { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(App.Dispatcher));
            var xaml = new System.Xml.XmlDocument();
            xaml.Load(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","App.xaml")));
            var resources = xaml.DocumentElement.ChildNodes.OfType<System.Xml.XmlElement>().Single(n => n.LocalName == "Application.Resources");
            App.Resources = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse("<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:local=\"clr-namespace:rattlepop;assembly=rattlepop\">" + resources.InnerXml.Replace("pack://application:,,,/Resources/Fonts/", "pack://application:,,,/rattlepop;component/Resources/Fonts/") + "</ResourceDictionary>");
            Pump(20);
            Call(T("Licensing.LicenseState"), "Initialize");
            Call(T("AppTheme"), "Initialize");
            Call(T("Cursors.CursorCollectionManager"), "InitializeDefaults");
            AppSet("_screenInfos", Call(App, "GetScreenInfos"));
            AppInvoke("CreateOverlayWindows");
            Settings.PropertyChanged += (s, e) => AppInvoke("SettingsOnPropertyChanged", s, e);
            Test("existing application self-checks", SelfChecks);
            Test("cold decode of every bundled cursor and preview", BundledCursors);
            Test("72-DPI image size, calibration and cache write failure", CustomCursor);
            Test("cursor size refresh while the native cursor is hidden", CursorResize);
            Test("native cursor replacement and restoration", () => {
                A((bool)Call(T("Cursors.SystemCursorOverride"), "ApplyScaledCursors"), "Apply native cursors");
                A((bool)Get(T("Cursors.SystemCursorOverride"), "IsActive"), "Track cursor replacement");
                A((bool)Call(T("Cursors.SystemCursorOverride"), "Restore"), "Restore native cursors");
                A(!(bool)Get(T("Cursors.SystemCursorOverride"), "IsActive"), "Clear restored state");
            });
            Window = new rattlepop.SettingsWindow { Topmost = true }; AppSet("_settingsWindow", Window); Window.Show(); Pump(200);
            Test("System theme settings package round trip", SettingsPackage);
            Test("cursor tile selection, preview and export option", SettingsControls);
            Test("hotspot save failure stays in the adjustment dialog", HotspotFailure);
            Test("reset flags and settings survive a new process", ResetAndRestart);
            Test("duplicate-process shutdown does not signal Settings", SingleInstanceSignal);
            Detector = Activator.CreateInstance(T("Mouse.MouseShakeDetector")); AppSet("_detector", Detector);
            foreach (var pair in new[] {new[]{"MouseMove","OnMouseMove"},new[]{"MouseShake","OnMouseShake"},new[]{"MouseDown","OnMouseDown"},new[]{"MouseUp","OnMouseUp"},new[]{"MouseWheel","OnMouseWheel"},new[]{"LaserToggleRequested","OnLaserToggleRequested"},new[]{"LaserHoldChanged","OnLaserHoldChanged"},new[]{"LaserCancelRequested","OnLaserCancelRequested"}}) Hook(Detector, pair[0], pair[1]);
            Test("real Ctrl and Shift hooks preserve the other held side", ModifierHooks);
            Test("native AltGr does not activate the Ctrl shortcut", AltGr);
            Test("native mouse movement activates shake detection", Shake);
            Test("real Double Ctrl toggles on and off", DoubleControl);
            Test("recorded key stays suppressed until release", Recording);
            Test("real mouse release pairing across Laser changes", MousePairing);
            Test("license loss and desktop switch clear activation", ActivationReset);
            Test("actual Framework HTTP cancellation and verified downloads", Network);
            Test("activation rollback retains its instance ID", ActivationRollback);
        }
        catch (Exception e) { Failures++; Results.Add(new { name = "test setup", passed = false, error = e.ToString() }); Console.WriteLine(e); }
        finally
        {
            if (App != null)
            {
                try { AppInvoke("SetLaserPointerActive", false); AppInvoke("CloseLaserOverlayWindows"); } catch { }
                try { if (Detector != null) ((IDisposable)Detector).Dispose(); } catch { }
                try { if (Window != null) Window.Close(); } catch { }
                try { foreach (System.Windows.Window w in App.Windows.Cast<System.Windows.Window>().ToArray()) w.Close(); } catch { }
                try { Call(T("Cursors.SystemCursorOverride"), "ForceRestore"); } catch { }
            }
            foreach (var key in new ushort[]{0x41,0xA2,0xA3,0xA0,0xA1,0xA5}) InputKey(key,true);
            InputMouse(4); SetCursorPos(originalPoint.X,originalPoint.Y); SetForegroundWindow(originalWindow);
            WriteReport();
        }
        return Failures == 0 ? 0 : 1;
    }

    private static void WriteReport()
    {
        File.WriteAllText(Path.Combine(Output,"windows-tests.json"), new JavaScriptSerializer().Serialize(new { assertions=Assertions, failures=Failures, sessionId=Process.GetCurrentProcess().SessionId, tests=Results }));
    }

    private static void SelfChecks()
    {
        foreach (var type in new[]{"Util.UpdateCheck","Cursors.CursorCollectionManager","Cursors.CursorVisualCache","OverlayWindow","LaserOverlayWindow","LaserTrailSurface","LaserTrailState","Util.DebugLog","Licensing.LicenseService","Licensing.LicenseState"}) { Call(T(type),"RunDebugSelfCheck"); Assertions++; }
        AppCall("RunLaserPointerUiSelfCheck"); Assertions++;
    }
    private static void BundledCursors()
    {
        foreach (var name in new[]{"Standard","Standard Black","Adwaita","Adwaita Yellow"})
        foreach (var role in (IEnumerable)Get(T("Cursors.CursorCollectionManager"),"Roles"))
        {
            var key=(string)Get(role,"Key");
            var visual=Call(T("Cursors.CursorVisualCache"),"GetRuntimeVisual",name,key);
            A((bool)Get(visual,"HasBitmap"),name+"/"+key+" must decode");
            A(((BitmapSource)Get(visual,"Bitmap")).PixelHeight==254,"Runtime height");
            var file=(string)Call(T("Cursors.CursorCollectionManager"),"ResolveRoleFilePath",name,key);
            A(Call(T("Cursors.CursorVisualCache"),"GetPreview",file)!=null,"Preview must decode");
        }
    }
    private static string MakePng(string name)
    {
        var bytes=new byte[128*128*4];
        for(int i=0;i<bytes.Length;i+=4){bytes[i+1]=160;bytes[i+2]=230;bytes[i+3]=255;}
        var image=BitmapSource.Create(128,128,72,72,PixelFormats.Bgra32,null,bytes,128*4);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        var path=Path.Combine(Output,name);using(var stream=File.Create(path)) encoder.Save(stream);return path;
    }
    private static void CustomCursor()
    {
        var path=MakePng("cursor-72dpi.png");
        var settings=Activator.CreateInstance(T("Cursors.CursorRoleRenderSettings"));Set(settings,"HotspotOffsetX",5d);Set(settings,"HotspotOffsetY",7d);
        var visual=Call(T("Cursors.CursorVisualCache"),"GetRuntimeVisual","test","arrow",path,settings);
        A((bool)Get(visual,"HasBitmap"),"72-DPI cursor decoded");A((Point)Get(visual,"Hotspot")==new Point(5,7),"Calibration preserved");
        var overlay=(rattlepop.OverlayWindow)((IList)Get(App,"_overlayWindows"))[0];
        Call(overlay,"SetCursorVisual",visual);Pump(20);
        A(((Image)Get(overlay,"CursorImage")).Stretch==Stretch.Fill,"Runtime image uses pixel bounds");
        var dialog=new rattlepop.CursorRoleAdjustWindow("Standard","arrow",path);dialog.Show();Pump(150);
        A(((Image)Get(dialog,"PreviewImage")).Stretch==Stretch.Fill && ((Image)Get(dialog,"SystemCursorImage")).Stretch==Stretch.Fill,"Both calibration images scale");
        dialog.UpdateLayout();var preview=(Image)Get(dialog,"PreviewImage");
        A(Math.Abs(preview.RenderSize.Width-preview.Width)<0.1 && Math.Abs(preview.RenderSize.Height-preview.Height)<0.1,"Calibration image renders at its calculated size");
        Screenshot(dialog,"adjustment.png");dialog.Close();
        try { Call(T("Cursors.CursorVisualCache"),"ValidateBitmapDimensions",5000,5000); throw new Exception("Large image accepted"); } catch(InvalidDataException){Assertions++;}
        Call(T("Cursors.CursorVisualCache"),"ClearMemory");
        var cache=(string)Call(T("Cursors.CursorVisualCache"),"GetDiskCacheRoot");
        if(Directory.Exists(cache)) Directory.Delete(cache,true);File.WriteAllText(cache,"blocks directory creation");
        try { visual=Call(T("Cursors.CursorVisualCache"),"GetRuntimeVisual","test","arrow",path,settings);A((bool)Get(visual,"HasBitmap"),"Valid image survives cache write error"); }
        finally { File.Delete(cache);Directory.CreateDirectory(cache); }
    }
    private static void CursorResize()
    {
        Settings["CursorSourceMode"]="Collection";Settings["CursorCollectionName"]="Standard";Settings["HideBuiltInCursor"]=true;Settings["CursorSize"]=6d;
        AppSet("_detectorShaking",true);AppInvoke("ApplyCurrentCursorVisual",true);AppInvoke("UpdateSystemCursorVisibility");
        var list=(IList)typeof(rattlepop.App).GetField("_overlayWindows",Flags).GetValue(App);var overlay=list[0];
        var before=(int)Get(overlay,"_followBoxHeight");Settings["CursorSize"]=10d;Pump(20);
        A((int)Get(overlay,"_followBoxHeight")>before,"Hidden cursor window grows");
        AppSet("_detectorShaking",false);Settings["HideBuiltInCursor"]=false;AppInvoke("UpdateSystemCursorVisibility");
    }
    private static void SettingsPackage()
    {
        Settings["ThemeMode"]="System";Settings["LaserTrailDurationMilliseconds"]=1750;
        var path=Path.Combine(Output,"settings.zip");Call(T("Cursors.CursorCollectionManager"),"ExportSettingsPackage",path,false);
        Settings["ThemeMode"]="Dark";Settings["LaserTrailDurationMilliseconds"]=1000;
        Call(T("Cursors.CursorCollectionManager"),"ImportSettingsPackage",path,false);
        A((string)Settings["ThemeMode"]=="System" && (int)Settings["LaserTrailDurationMilliseconds"]==1750,"Package keeps theme and trail duration");
    }
    private static void SettingsControls()
    {
        Call(Window,"SelectSection",Enum.Parse(T("SettingsSection"),"Cursor"));Pump(100);
        A(((Image)Get(Window,"CurrentSelectionImage")).Source!=null,"Cursor page preview is visible");
        Call(Window,"ManageCollectionsButton_OnClick",null,new RoutedEventArgs());Pump(150);
        var list=(ListBox)Get(Window,"CursorRoleListBox");var item=(ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);item.BringIntoView();Pump(100);Click(item);
        A(Equals(list.SelectedItem,item.Content),"Click selects the role");Screenshot(Window,"cursor-settings.png");
        Settings["CursorSourceMode"]="System";Call(Window,"LoadCursorSettingsToControls");Pump(30);
        A(((CheckBox)Get(Window,"IncludeCollectionsCheckBox")).IsVisible,"Export checkbox remains visible in System mode");
        Settings["CursorSourceMode"]="Collection";Call(Window,"LoadCursorSettingsToControls");
    }
    private static System.Threading.Timer Dismiss(string title,int button)
    {
        var processId=(uint)Process.GetCurrentProcess().Id;
        return new System.Threading.Timer(s=>EnumWindows((h,l)=>{
            uint owner;GetWindowThreadProcessId(h,out owner);
            if(owner!=processId)return true;
            var text=new System.Text.StringBuilder(256);GetWindowText(h,text,256);
            if(text.ToString()!=title)return true;
            try {
                var dialog=System.Windows.Automation.AutomationElement.FromHandle(h);
                var controls=dialog.FindAll(System.Windows.Automation.TreeScope.Descendants,new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Button));
                foreach(System.Windows.Automation.AutomationElement control in controls){
                    var info=control.Current;
                    if(info.AutomationId==button.ToString() || info.Name.Replace("&","")==(button==6?"Yes":"OK")){
                        ((System.Windows.Automation.InvokePattern)control.GetCurrentPattern(System.Windows.Automation.InvokePattern.Pattern)).Invoke();break;
                    }
                }
            } catch(System.Windows.Automation.ElementNotAvailableException) { }
            return true;
        },IntPtr.Zero),null,50,50);
    }
    private static void HotspotFailure()
    {
        var file=(string)Call(T("Cursors.CursorCollectionManager"),"GetRoleSettingsPath","Standard");var attributes=File.GetAttributes(file);File.SetAttributes(file,attributes|FileAttributes.ReadOnly);
        var cursor=(string)Call(T("Cursors.CursorCollectionManager"),"ResolveRoleFilePath","Standard","arrow");
        var dialog=new rattlepop.CursorRoleAdjustWindow("Standard","arrow",cursor){Owner=Window};var timer=Dismiss("Save cursor position",1);
        var action=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};Exception failure=null;
        action.Tick+=(s,e)=>{action.Stop();Console.WriteLine("RUN hotspot Save handler");try{Call(dialog,"SaveButton_OnClick",null,new RoutedEventArgs());A(dialog.IsVisible,"Save error keeps dialog open");}catch(Exception x){failure=x;}finally{dialog.Close();}};
        try{action.Start();Console.WriteLine("RUN hotspot modal window");dialog.ShowDialog();if(failure!=null)throw failure;}finally{timer.Dispose();action.Stop();File.SetAttributes(file,attributes);}
    }
    private static void ResetAndRestart()
    {
        var timer=Dismiss("Reset defaults",6);try{Call(Window,"ResetDefaultsButton_OnClick",null,new RoutedEventArgs());}finally{timer.Dispose();}
        A(!(bool)Settings["SettingsUpgradeRequired"] && (bool)Settings["HasRunBefore"],"Reset preserves migration flags");Settings["ThemeMode"]="System";Settings.Save();
        using(var process=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"\""+Output+"\" --verify-persisted"){UseShellExecute=false})){
            A(process.WaitForExit(10000),"Settings reload finished");A(process.ExitCode==0,"Settings survive process restart");}
    }
    private static void SingleInstanceSignal()
    {
        AppInvoke("CreateSingleInstanceSignalEvents");var handle=(EventWaitHandle)typeof(rattlepop.App).GetField("_singleInstanceOpenSettingsEvent",Flags).GetValue(App);
        var name=(string)typeof(rattlepop.App).GetField("SingleInstanceOpenSettingsEventName",Flags).GetRawConstantValue();
        using(var other=EventWaitHandle.OpenExisting(name)){AppInvoke("StopSingleInstanceSignalListener");A(!other.WaitOne(0),"No false Settings signal");}
    }
    private static void Shortcut(string modifiers,string method="Shortcut",string mode="Hold")
    {
        Call(Detector,"CancelActivation","test reset");Settings["ShakeActivationEnabled"]=false;Settings["HotkeyActivationEnabled"]=true;Settings["HotkeyActivationMode"]=mode;Settings["HotkeyActivationMethod"]=method;Settings["HotkeyModifiers"]=modifiers;Settings["HotkeyKey"]="None";Pump(40);
    }
    private static Forms.Form Target()
    {
        var f=new Forms.Form{Text="rattlepop input test",Left=40,Top=40,Width=320,Height=180,TopMost=true,StartPosition=Forms.FormStartPosition.Manual};f.Show();f.Activate();SetForegroundWindow(f.Handle);Pump(50);SetCursorPos(f.Left+160,f.Top+80);InputMouse(2);InputMouse(4);Pump(50);RequireTestFocus();return f;
    }
    private static void Key(ushort key,bool up=false,int delay=40){InputKey(key,up);Pump(delay);}
    private static void ModifierHooks()
    {
        using(var target=Target()){
            Shortcut("Control+Shift");Key(0xA2);Key(0xA0);A((bool)Get(Detector,"_hotkeyHeld"),"Ctrl+Shift held");Key(0xA3);Key(0xA1);Key(0xA2,true);Key(0xA0,true);
            A((bool)Get(Detector,"_hotkeyHeld"),"Other Ctrl and Shift sides stay active");Key(0xA3,true);Key(0xA1,true);A(!(bool)Get(Detector,"_hotkeyHeld"),"All modifiers released");
        }
    }
    private static void DoubleControl()
    {
        using(var target=Target()){
            Shortcut("Control","DoubleLeftControl","Toggle");
            for(int i=0;i<2;i++){Key(0xA2);Key(0xA2,true,120);Key(0xA2);Key(0xA2,true,120);A((bool)Get(Detector,"_toggleActive")== (i==0),"Double Ctrl toggle");}
        }
    }
    private static void AltGr()
    {
        using(var target=Target()){
            Shortcut("Control");
            InputKey(0xA2,false);InputKey(0xA5,false);Pump(80);
            A((bool)Get(Detector,"_rightAltKeyDown") && !(bool)Get(Detector,"_hotkeyHeld"),"AltGr suppresses the synthetic Ctrl press");
            InputKey(0xA5,true);InputKey(0xA2,true);Pump(60);
            A(!(bool)Get(Detector,"_hotkeyHeld"),"AltGr release does not leave Ctrl active");
        }
    }
    private static void Shake()
    {
        using(var target=Target()){
            Call(Detector,"CancelActivation","shake test");Settings["ShakeActivationEnabled"]=true;Settings["HotkeyActivationEnabled"]=false;
            Settings["ShakeTrackingInterval"]=1000;Settings["ShakeMinimumSpeed"]=0.5;Settings["ShakeMinimumTurns"]=2;
            for(int i=0;i<16;i++){MoveMouse(target.Left+100+(i%2)*100,target.Top+100);Pump(25);}
            A((bool)typeof(rattlepop.App).GetField("_detectorShaking",Flags).GetValue(App),"Native shake shows the enlarged cursor; samples="+Get(Get(Detector,"_mousePositions"),"Count"));
            Call(Detector,"CancelActivation","shake test finished");
            Settings["ShakeTrackingInterval"]=200;
        }
    }
    private static void Recording()
    {
        Shortcut("Control");Call(Window,"LoadSettingsToControls");Set(Window,"_loading",false);
        Window.Activate();SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(Window).Handle);
        Call(Window,"SelectSection",Enum.Parse(T("SettingsSection"),"Triggers"));Call(Window,"StartHotkeyRecording",false);Pump(100);Click((FrameworkElement)Get(Window,"HotkeyDisplayTextBox"));
        Key(0x41,false,100);Key(0x41,false,100);A((bool)Get(Window,"_recordingHotkey"),"Recording waits for release");A(!(bool)Get(Detector,"_hotkeyHeld"),"Repeat does not activate");Key(0x41,true,100);
        A(!(bool)Get(Window,"_recordingHotkey") && (string)Settings["HotkeyKey"]=="A","Recording completes after release");
    }
    private static void MousePairing()
    {
        using(var target=Target()){
            int down=0,up=0;target.MouseDown+=(s,e)=>{down++;target.Capture=true;};target.MouseUp+=(s,e)=>{up++;target.Capture=false;};
            SetCursorPos(target.Left+100,target.Top+100);Pump(50);InputMouse(2);Pump(50);A(down==1,"Underlying press arrived");AppInvoke("SetLaserPointerActive",true);Pump(30);InputMouse(4);Pump(100);A(up==1,"Pre-Laser release arrived");
            InputMouse(2);Pump(50);AppInvoke("SetLaserPointerActive",false);InputMouse(4);Pump(100);A(down==1 && up==1,"Laser press and release are both suppressed");
        }
    }
    private static void ActivationReset()
    {
        Set(Detector,"_toggleActive",true);Call(Detector,"ApplyEffectiveState",DateTime.Now);Set(T("Licensing.LicenseState"),"_isAllowed",false);AppInvoke("LicenseStateOnChanged",null,EventArgs.Empty);Pump(30);
        A(!(bool)Get(Detector,"_toggleActive"),"Lost license cancels cursor Toggle");Set(T("Licensing.LicenseState"),"_isAllowed",true);
        AppInvoke("SetLaserPointerActive",true);Call(Detector,"OnDesktopSwitched");Pump(100);A(!(bool)typeof(rattlepop.App).GetProperty("IsLaserPointerActive",Flags).GetValue(App,null),"Desktop switch clears Laser");
    }
    private static HttpClient Client(Func<HttpRequestMessage,HttpResponseMessage> response,int timeout=300){return new HttpClient(new FakeHandler(response)){Timeout=TimeSpan.FromMilliseconds(timeout)};}
    private static string Hash(byte[] data){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","").ToLowerInvariant();}
    private static void Network()
    {
        var type=T("Util.UpdateCheck");var original=Get(type,"Client");var data=new byte[4096];var update=Activator.CreateInstance(T("Util.UpdateInfo"),new object[]{new Version(99,0,1),"test",Hash(data)});
        try{
            foreach(bool slow in new[]{false,true}){
                Set(type,"Client",Client(r=>new HttpResponseMessage(HttpStatusCode.OK){Content=slow ? (HttpContent)new StreamContent(new SlowStream(data)) : new ByteArrayContent(data)}));
                var file=(string)Await(Call(type,"DownloadInstallerAsync",update,null,CancellationToken.None));A(File.ReadAllBytes(file).SequenceEqual(data),"Verified download completes, including slow progress");Call(type,"DeleteDownloadedInstaller",file);
            }
            var stalled=new StalledStream();Set(type,"Client",Client(r=>new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(stalled)}));bool failed=false;
            try{Await(Call(type,"DownloadInstallerAsync",update,null,CancellationToken.None));}catch(Exception e){if(e is TimeoutException)throw;failed=true;}
            A(failed && stalled.Disposed,"Framework aborts a stalled body");
            var bad=Activator.CreateInstance(T("Util.UpdateInfo"),new object[]{new Version(99,0,2),"bad hash",new string('a',64)});
            Set(type,"Client",Client(r=>new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(data)}));failed=false;
            try{Await(Call(type,"DownloadInstallerAsync",bad,null,CancellationToken.None));}catch(InvalidDataException){failed=true;}A(failed,"Bad checksum is rejected");
            var listener=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);listener.Start();
            var cancel=new CancellationTokenSource();
            var server=Task.Run(async()=>{
                using(var peer=await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                using(var stream=peer.GetStream()){
                    await stream.ReadAsync(new byte[4096],0,4096).ConfigureAwait(false);
                    var headers=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 4096\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(headers,0,headers.Length).ConfigureAwait(false);
                    try{await Task.Delay(5000,cancel.Token).ConfigureAwait(false);}catch(OperationCanceledException){}
                }
            });
            try{
                var url=new Uri("http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/");
                using(var client=new HttpClient(new LoopbackHandler(url)){Timeout=TimeSpan.FromMilliseconds(500)}){
                    Set(type,"Client",client);failed=false;var elapsed=Stopwatch.StartNew();
                    try{Await(Call(type,"DownloadInstallerAsync",update,null,CancellationToken.None));}catch(Exception e){if(e is TimeoutException)throw;failed=true;}
                    A(failed && elapsed.ElapsedMilliseconds<2000,"Actual Framework socket body stops on idle timeout");
                }
            }finally{cancel.Cancel();listener.Stop();server.Wait(2000);cancel.Dispose();}
        }finally{Set(type,"Client",original);}
    }
    private static void ActivationRollback()
    {
        var service=T("Licensing.LicenseService");var state=T("Licensing.LicenseState");var original=Get(service,"Client");var calls=new List<string>();
        string json="{\"activated\":true,\"license_key\":{\"status\":\"active\"},\"instance\":{\"id\":\"test-instance\"},\"meta\":{\"store_id\":445857,\"product_id\":1284326,\"variant_id\":2008206}}";
        Set(service,"Client",Client(r=>{calls.Add(r.RequestUri.AbsolutePath+" "+r.Content.ReadAsStringAsync().GetAwaiter().GetResult());return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(r.RequestUri.AbsolutePath.EndsWith("activate") && !r.RequestUri.AbsolutePath.EndsWith("deactivate") ? json : "{\"deactivated\":true}")};},3000));
        var path=(string)Get(state,"LicensePath");var attributes=File.GetAttributes(path);File.SetAttributes(path,attributes|FileAttributes.ReadOnly);
        try{var result=Await(Call(state,"ActivateAsync","synthetic-test-key"));A(!(bool)Get(result,"IsSuccess"),"Failed local save reported");A(calls.Count==2 && calls[1].Contains("instance_id=test-instance"),"Rollback uses the activated instance");}
        finally{File.SetAttributes(path,attributes);Set(service,"Client",original);}
    }
    private static void Screenshot(System.Windows.Window window,string name)
    {
        window.UpdateLayout();var image=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(window);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(Path.Combine(Output,name)))encoder.Save(file);
    }
    private static void Click(FrameworkElement element){var p=element.PointToScreen(new Point(element.ActualWidth/2,element.ActualHeight/2));SetCursorPos((int)p.X,(int)p.Y);Pump(40);InputMouse(2);Pump(40);InputMouse(4);Pump(60);}
    private sealed class FakeHandler:HttpMessageHandler{private readonly Func<HttpRequestMessage,HttpResponseMessage> Response;internal FakeHandler(Func<HttpRequestMessage,HttpResponseMessage> response){Response=response;}protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){return Task.FromResult(Response(request));}}
    private sealed class LoopbackHandler:DelegatingHandler{
        private readonly Uri Url;internal LoopbackHandler(Uri url):base(new HttpClientHandler{UseProxy=false}){Url=url;}
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){request.RequestUri=Url;return base.SendAsync(request,token);}
    }
    private sealed class SlowStream:MemoryStream{internal SlowStream(byte[] bytes):base(bytes){}public override async Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token){await Task.Delay(100,token).ConfigureAwait(false);return await base.ReadAsync(buffer,offset,Math.Min(count,1024),token).ConfigureAwait(false);}}
    private sealed class StalledStream:Stream{
        private readonly TaskCompletionSource<int> Pending=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);internal bool Disposed;
        public override Task<int> ReadAsync(byte[] b,int o,int c,CancellationToken t){return Pending.Task;}protected override void Dispose(bool d){Disposed=true;Pending.TrySetException(new IOException("Stream closed"));base.Dispose(d);}
        public override bool CanRead{get{return true;}}public override bool CanSeek{get{return false;}}public override bool CanWrite{get{return false;}}public override long Length{get{throw new NotSupportedException();}}public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}public override void Flush(){throw new NotSupportedException();}public override int Read(byte[] b,int o,int c){throw new NotSupportedException();}public override long Seek(long o,SeekOrigin s){throw new NotSupportedException();}public override void SetLength(long l){throw new NotSupportedException();}public override void Write(byte[] b,int o,int c){throw new NotSupportedException();}}
    private static void RequireTestFocus(){uint owner;GetWindowThreadProcessId(GetForegroundWindow(),out owner);if(owner!=(uint)Process.GetCurrentProcess().Id)throw new Exception("The test window does not have focus; input was not sent.");}
    [StructLayout(LayoutKind.Sequential)]private struct POINT{public int X,Y;}
    [StructLayout(LayoutKind.Sequential)]private struct INPUT{public uint Type;public INPUTDATA Data;}
    [StructLayout(LayoutKind.Explicit)]private struct INPUTDATA{[FieldOffset(0)]public MOUSEINPUT Mouse;[FieldOffset(0)]public KEYBDINPUT Keyboard;}
    [StructLayout(LayoutKind.Sequential)]private struct MOUSEINPUT{public int X,Y;public uint MouseData,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)]private struct KEYBDINPUT{public ushort Key,Scan;public uint Flags,Time;public UIntPtr Extra;}
    private static void InputKey(ushort key,bool up){if(!up)RequireTestFocus();var input=new INPUT{Type=1,Data=new INPUTDATA{Keyboard=new KEYBDINPUT{Key=key,Scan=(ushort)MapVirtualKey(key,0),Flags=(up?2u:0u)|(key==0xA3 || key==0xA5?1u:0u)}}};if(SendInput(1,new[]{input},Marshal.SizeOf(typeof(INPUT)))!=1)throw new Exception("Keyboard injection failed");}
    private static void InputMouse(uint flags){if(flags==2){POINT p;GetCursorPos(out p);uint owner;GetWindowThreadProcessId(WindowFromPoint(p),out owner);if(owner!=(uint)Process.GetCurrentProcess().Id)throw new Exception("The test control is obscured; input was not sent.");}var input=new INPUT{Data=new INPUTDATA{Mouse=new MOUSEINPUT{Flags=flags}}};if(SendInput(1,new[]{input},Marshal.SizeOf(typeof(INPUT)))!=1)throw new Exception("Mouse injection failed");}
    private static void MoveMouse(int x,int y){RequireTestFocus();var screen=Forms.SystemInformation.VirtualScreen;var input=new INPUT{Data=new INPUTDATA{Mouse=new MOUSEINPUT{X=(x-screen.Left)*65535/(screen.Width-1),Y=(y-screen.Top)*65535/(screen.Height-1),Flags=0xC001}}};if(SendInput(1,new[]{input},Marshal.SizeOf(typeof(INPUT)))!=1)throw new Exception("Mouse movement injection failed");}
    [DllImport("user32.dll")]private static extern uint SendInput(uint count,INPUT[] inputs,int size);
    [DllImport("user32.dll")]private static extern uint MapVirtualKey(uint code,uint map);
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(POINT point);
    [DllImport("user32.dll")]private static extern bool SetCursorPos(int x,int y);
    private delegate bool WindowCallback(IntPtr handle,IntPtr parameter);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowCallback callback,IntPtr parameter);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr handle,System.Text.StringBuilder text,int count);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr handle,out uint processId);
    [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(IntPtr handle);
}
