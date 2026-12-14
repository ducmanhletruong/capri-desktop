// Compile with Framework64 csc.exe /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll.
// Build this helper next to the test copy of CapriVN.exe and its ears/vi pack.
// Run: Check-VietnameseVoice.exe <path-to-CapriVN.exe>. No account, real mic or API calls.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Text;

class VoiceCheck
{
    const BindingFlags Flags=BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
    static Assembly client;
    static Type Find(string name){return client.GetType("CapriDesktop."+name,true);}
    static object Read(object o,string name){return o.GetType().GetField(name,Flags).GetValue(o);}
    static void Set(object o,string name,object value){o.GetType().GetField(name,Flags).SetValue(o,value);}
    static object Make(string type,params object[] args){return Activator.CreateInstance(Find(type),Flags,null,args,null);}
    static object Call(object o,string name,params object[] args){
        foreach(var m in o.GetType().GetMethods(Flags))
            if(m.Name==name && m.GetParameters().Length==args.Length)return m.Invoke(o,args);
        throw new MissingMethodException(name);
    }

    // Respond like a local Codex CLI. Require the caller's isolated check folder.
    static int Simulate(string[] args)
    {
        string root=Environment.GetEnvironmentVariable("CAPRI_VOICE_CHECK");
        if(string.IsNullOrEmpty(root) || !string.Equals(Directory.GetParent(Directory.GetCurrentDirectory()).FullName,root,StringComparison.OrdinalIgnoreCase))return 2;
        string line;
        using(var reader=new StreamReader(Console.OpenStandardInput(),Encoding.UTF8))line=reader.ReadToEnd();
        int i=Array.IndexOf(args,"-o");
        if(i<0 || Path.GetFullPath(args[i+1])!=Path.Combine(Directory.GetCurrentDirectory(),"reply.txt"))return 3;
        bool fast=Array.IndexOf(args,"model_reasoning_effort=low")>=0;
        bool isolated=Array.IndexOf(args,"--ignore-user-config")>=0;
        bool readOnly=Array.IndexOf(args,"read-only")>=0 && Array.IndexOf(args,"--ephemeral")>=0;
        bool luna=Array.IndexOf(args,"gpt-6-luna")>=0;
        if(!readOnly || fast!=isolated || fast!=luna || fast!=line.Contains("<voice>") || !line.Contains("ngày"))return 4;
        File.AppendAllText(Path.Combine(root,"actual.txt"),fast?"Q":"S");
        File.WriteAllText(args[i+1],"Một tuần có bảy ngày.",Encoding.UTF8);
        return 0;
    }

    static void Turn(object app,bool spoken,string expected,string dir)
    {
        const string input="Một tuần có bao nhiêu ngày?";
        Call(app,"Hear",input,input,"> you: ",0,false,null,spoken,null,null,null);
        var watch=Stopwatch.StartNew();
        string file=Path.Combine(dir,"actual.txt");
        while(watch.ElapsedMilliseconds<12000){
            Application.DoEvents();
            if(File.Exists(file) && File.ReadAllText(file)==expected && Read(app,"reply")!=null)break;
            Thread.Sleep(10);
        }
        string trace=File.Exists(file)?File.ReadAllText(file):"-";
        if(trace!=expected || !Convert.ToString(Read(app,"reply")).Contains("bảy"))
            throw new Exception("Unexpected voice routing, expected "+expected+" actual "+trace+" state="+Read(app,"talkState"));
        Console.WriteLine("PASS "+expected+" ("+watch.ElapsedMilliseconds+" ms, simulated CLI)");
    }

    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length>0 && args[0]=="exec")return Simulate(args);
        if(args.Length!=1)return 2;
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string path=Path.GetFullPath(args[0]);
            client=Assembly.LoadFrom(path);
            var dir=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"checks",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            Environment.SetEnvironmentVariable("CAPRI_VOICE_CHECK",dir);
            Find("PlanBrain").GetField("FolderOverride",Flags).SetValue(null,dir);
            Find("PlanBrain").GetField("CodexOverride",Flags).SetValue(null,Assembly.GetExecutingAssembly().Location);
            Find("Mods").GetField("NoneThisRun",Flags).SetValue(null,true);
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var shown=new EventWaitHandle(false,EventResetMode.ManualReset))
            using(var app=(Form)Make("Companion",dir,signal,shown,true,null)){
                IntPtr forceHandle=app.Handle;
                var prefs=Find("Preferences").GetMethod("Fresh",Flags).Invoke(null,null);
                Set(prefs,"Language","English");Set(prefs,"Silent",true);Set(prefs,"ListenCapri",true);
                Set(app,"preferences",prefs);
                Call(app,"PointReplies");Call(app,"PointEars");
                var brain=Read(app,"brain");
                brain.GetType().GetProperty("Remote",Flags).SetValue(brain,Make("Cloud","plan:codex","default"),null);
                Set(brain,"Model","default");
                Call(app,"ToggleVoiceChat");
                if(!(bool)Read(app,"chatting") || !(bool)Read(app,"local") || !(bool)Read(app,"earsReady"))
                    throw new Exception("Vietnamese microphone path is not ready");
                Turn(app,true,"Q",dir);
                Turn(app,false,"QS",dir);
                Set(prefs,"StandardVoicePace",true);
                Turn(app,true,"QSS",dir);
                Call(app,"StopChat");
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.GetBaseException());return 1;}
    }
}
