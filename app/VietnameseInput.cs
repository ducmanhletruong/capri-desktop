// Optional desktop companion feature, compiled with -CapriVN. Independent of Game Mode.
using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace CapriDesktop
{
    // The desktop brain runs chat on a worker. Keep shortcuts scoped to that
    // call, even when another job or a text conversation starts concurrently.
    internal static class VoiceLatency
    {
        [ThreadStatic] private static bool spoken;
        [ThreadStatic] private static bool fast;
        internal static bool Spoken { get {return spoken;} }
        internal static int EndChunks(bool quick) {return quick?5:9;}
        internal static int BubbleWait(int normal) {return Math.Min(300,normal);}
        internal static string DuringSpeech(Func<string> answer)
        {
            bool saved=spoken;
            try {spoken=true;return answer();}
            finally {spoken=saved;}
        }
        internal static string Run(bool quick,Func<string> answer)
        {
            bool saved=fast;
            try {fast=quick;return answer();}
            finally {fast=saved;}
        }
        internal static bool Configure(List<string> args,ref string model,int pictures)
        {
            if(!fast || pictures>0)return false;
            if(String.IsNullOrEmpty(model) || model=="default")model="gpt-6-luna";
            if(model!="gpt-6-luna")return false;
            args.Add("-c");args.Add("model_reasoning_effort=low");
            // A spoken ChatGPT turn uses the existing ChatGPT sign-in without
            // booting the user's coding workspace, plugins or configured MCP servers.
            args.Add("--ignore-user-config");
            args.Add("-c");args.Add("web_search=disabled");
            args.Add("-c");args.Add("features.multi_agent=false");
            return true;
        }
        internal static string ForSpeech(string prompt)
        {
            return "<voice>Speak directly. Prefer one or two short sentences unless the question needs more detail. Keep essential qualifications and the requested language.</voice>\n"+prompt;
        }
        internal static void Check()
        {
            string model="default";var args=new List<string>();
            if(Spoken || Configure(args,ref model,0))throw new Exception("Unexpected voice mode");
            DuringSpeech(delegate {
                return Run(Spoken,delegate {
                    string explicitChoice="gpt-6.3-astra";
                    if(Configure(args,ref explicitChoice,0) || Configure(args,ref model,1) || model!="default")
                        throw new Exception("Model selection");
                    if(!Configure(args,ref model,0) || model!="gpt-6-luna" || !args.Contains("--ignore-user-config") ||
                       !args.Contains("model_reasoning_effort=low"))
                        throw new Exception("Fast voice parameters");
                    return "";
                });
            });
            try {DuringSpeech(delegate{return Run(true,delegate{throw new OperationCanceledException();});});}
            catch(OperationCanceledException){}
            if(Spoken || Configure(args,ref model,0) || EndChunks(true)!=5 || EndChunks(false)!=9 ||
                BubbleWait(3000)!=300 || BubbleWait(100)!=100)throw new Exception("Voice settings leaked");
        }
    }

    internal sealed partial class Companion
    {
        private readonly Stopwatch voiceTimer=new Stopwatch();
        private int quickVoiceTicket=-1,timedVoiceTicket=-1,pendingHearingMs=-1,lastHearingMs=-1,lastBrainMs=-1,lastSynthesisMs=-1;
        private bool FastVietnamese { get { return VietnameseChat && !preferences.StandardVoicePace; } }
        private void BeginVoiceTiming(int ticket,bool quick)
        {
            timedVoiceTicket=ticket;quickVoiceTicket=quick?ticket:-1;
            lastHearingMs=System.Threading.Interlocked.Exchange(ref pendingHearingMs,-1);
            lastBrainMs=lastSynthesisMs=-1;voiceTimer.Restart();
        }
        private static string Timing(int n) {return n<0?"—":n+" ms";}
        private string VoiceTimings()
        {
            return "Nhận dạng    "+Timing(lastHearingMs)+
                "\nXử lý câu hỏi    "+Timing(lastBrainMs)+"\nTạo giọng nói    "+Timing(lastSynthesisMs);
        }
        private void AddVietnameseMenu(ContextMenuStrip menu)
        {
            var vn = new ToolStripMenuItem("Capri VN  ·  Micro tiếng Việt");
            var enabled = new ToolStripMenuItem("Nghe tiếng Việt khi trò chuyện");
            var speed = new ToolStripMenuItem("Phản hồi nhanh khi nói");
            vn.DropDownOpening += delegate {
                enabled.Checked=VietnameseChat;
                speed.Checked=FastVietnamese;speed.Enabled=VietnameseChat;
            };
            speed.Click+=delegate{
                preferences.StandardVoicePace=!preferences.StandardVoicePace;
                SavePreferences();
            };
            enabled.Click += delegate {
                if (chatting) StopChat();
                preferences.VietnameseMic = !VietnameseChat;
                if (preferences.VietnameseMic) {
                    preferences.Hearing = 0;
                    preferences.ListenCapri = false;
                    preferences.ListenCapriTold = true;
                }
                PointEars();
                SavePreferences();
                mainframe.Sync();
            };
            vn.DropDownItems.Add(enabled);
            vn.DropDownItems.Add(speed);
            vn.DropDownItems.Add("Thời gian xử lý gần nhất…",null,delegate{
                MessageBox.Show(VoiceTimings(),"Capri VN · Độ trễ",MessageBoxButtons.OK,MessageBoxIcon.Information);
            });
            vn.DropDownItems.Add("Thử micro tại chỗ…", null, delegate {
                if (chatting) StopChat();
                using (var test = new MicPreview(parakeet, preferences.Mic)) {
                    if (test.ShowDialog() == DialogResult.OK) {
                        preferences.Mic=test.Selected;
                        ears.Chosen=preferences.Mic;
                        SavePreferences();
                        RefreshHearingDevices();
                    }
                }
            });
            vn.DropDownItems.Add("Bật / tắt trò chuyện", null, delegate { ToggleVoiceChat(); });
            menu.Items.Insert(0,vn);
            string host=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"CapriGame.exe");
            if(File.Exists(host))menu.Items.Insert(1,new ToolStripMenuItem("Game Mode",null,delegate {
                try {Process.Start(new ProcessStartInfo(host) { UseShellExecute=false });}
                catch(Exception) { Tell("Game Mode","Không mở được CapriGame.exe."); }
            }));
        }
        // Construct the real companion, using upstream's fake desktop and mic mode.
        // No settings file, remote keys or assistant request are needed.
        internal static int CheckVietnameseChat()
        {
            string dir=Path.Combine(VietnameseInput.Root,"checks",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string report=Path.Combine(VietnameseInput.Root,"companion-check.txt");
            try {
                VoiceLatency.Check();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Mods.NoneThisRun=true;
                using(var restore=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset))
                using(var shown=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset))
                using(var app=new Companion(dir,restore,shown,true,null)){
                    app.preferences=Preferences.Fresh();
                    app.preferences.Language="English";
                    app.PointReplies();
                    app.PointEars();
                    if(!app.FastVietnamese)throw new InvalidOperationException("Fast voice not selected.");
                    app.preferences.StandardVoicePace=true;
                    if(app.FastVietnamese)throw new InvalidOperationException("Standard mode unavailable.");
                    app.preferences.StandardVoicePace=false;
                    if(!app.VietnameseChat || !app.parakeet.Ready || app.parakeet.Language!="vi")
                        throw new InvalidOperationException("Vietnamese routing missing.");
                    app.ToggleVoiceChat();
                    if(!app.chatting || !app.local || !app.earsReady || Hearing.Own!=app.parakeet || app.NameOnly)
                        throw new InvalidOperationException("Chat has not selected Vietnamese input.");
                    string path=Path.Combine(VietnameseInput.Root,"ears","vi","test_wavs","1.wav");
                    string heard=Hearing.Text(VietnameseInput.ReadPcm(path));
                    app.ToggleVoiceChat();
                    if(app.chatting || heard.Length<5) throw new InvalidOperationException("Chat verification failed.");
                    app.preferences.VietnameseMic=false;
                    app.PointEars();
                    if(app.VietnameseChat || app.parakeet.Language!="en")throw new InvalidOperationException("Switch off failed.");
                    File.WriteAllText(report,"PASS English UI / Vietnamese mic / local chat / quick replies / switch off\n"+heard);
                }
                return 0;
            } catch(Exception ex){File.WriteAllText(report,ex.ToString());return 1;}
        }
    }

    internal static class VietnameseInput
    {
        internal static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        internal static LocalEars Create(string data) {return new LocalEars(data,Root) {Language="vi"};}
        internal static string Language(Preferences prefs,string fallback) {return prefs.VietnameseMic?"vi":fallback;}

        internal static int MicTest()
        {
            Application.EnableVisualStyles();
            using (var recognizer=Create(Root))
            using (var dialog=new MicPreview(recognizer,null))dialog.ShowDialog();
            return 0;
        }

        // Public WAV fixtures go through the same Ears -> Hearing -> LocalEars
        // path as conversation. No microphone, account or network is opened.
        internal static int Check()
        {
            string report=Path.Combine(Root,"speech-check.json");
            try {
                var pref=Preferences.Fresh();
                string home=Packaged.Home(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                if (Path.GetFileName(home)!="Capri-VN-Preview" || Language(pref,"en")!="vi" ||
                    pref.ListenCapri || !HearingStatus.Own(pref.Hearing,true))throw new InvalidOperationException("Companion defaults");
                var list = new List<object>();
                var clock=Stopwatch.StartNew();
                int count=0;
                using(var vi=Create(home))
                using(var source=new Ears()) {
                    vi.Language=Language(pref,"en");
                    if(!vi.Ready) throw new IOException("Missing Vietnamese pack");
                    Hearing.Own=vi;
                    vi.Warm();
                    long warm=clock.ElapsedMilliseconds;
                    var received=new List<short>();
                    source.Heard+=received.AddRange;
                    var files=Directory.GetFiles(Path.Combine(Root,"ears","vi","test_wavs"),"*.wav");
                    Array.Sort(files,StringComparer.Ordinal);
                    foreach(var file in files){
                        var buffer=ReadPcm(file);
                        received.Clear();
                        for(int i=0;i<buffer.Length;i+=Ears.Chunk){
                            short[] part=new short[Math.Min(Ears.Chunk,buffer.Length-i)];
                            Array.Copy(buffer,i,part,0,part.Length);
                            source.Feed(part);
                        }
                        clock.Restart();
                        string heard=Hearing.Text(received.ToArray());
                        long ms=clock.ElapsedMilliseconds;
                        bool accented=heard.Normalize(NormalizationForm.FormD).Length>heard.Length;
                        bool pass=received.Count==buffer.Length && heard.Length>1 && accented;
                        if(pass)count++;
                        list.Add(new {file=Path.GetFileName(file),seconds=buffer.Length/(double)Ears.Rate,ms,heard,pass});
                    }
                    Hearing.Own=null;
                    var output=new {language=vi.Language,profile=Path.GetFileName(home),warm,passed=count,samples=list};
                    File.WriteAllText(report,new JavaScriptSerializer().Serialize(output));
                    return count>=3 && list.Count==count ? 0:2;
                }
            } catch(Exception x) {File.WriteAllText(report,x.ToString());return 1;}
        }
        internal static short[] ReadPcm(string file)
        {
            using (BinaryReader r = new BinaryReader(File.OpenRead(file)))
            {
                if (r.ReadUInt32() != 0x46464952) throw new InvalidDataException("RIFF");
                r.ReadUInt32();
                if (r.ReadUInt32() != 0x45564157) throw new InvalidDataException("WAVE");
                bool ok = false;
                while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
                {
                    string id = new string(r.ReadChars(4));
                    int n = r.ReadInt32();
                    if (n < 0 || n > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException();
                    long next = r.BaseStream.Position + n + n % 2;
                    if (id == "fmt " && n >= 16)
                    {
                        ok = r.ReadInt16()==1 && r.ReadInt16()==1 && r.ReadInt32()==Ears.Rate;
                        r.BaseStream.Position = next - n % 2 - n + 14;
                        ok = ok && r.ReadInt16()==16;
                    }
                    if (id == "data" && ok && n < 3200000 && n % 2 == 0)
                    {
                        var samples = new short[n / 2];
                        Buffer.BlockCopy(r.ReadBytes(n), 0, samples, 0, n);
                        return samples;
                    }
                    r.BaseStream.Position = next;
                }
                throw new InvalidDataException("Expected 16 kHz mono PCM16");
            }
        }
    }

    // An explicit private microphone preview with the companion's capture stack.
    // Only the device selection can be saved, never samples or transcripts.
    internal sealed class MicPreview : Form
    {
        private readonly ComboBox devices=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly TextBox transcript=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
        private readonly Button record=new Button{Text="Bắt đầu thử mic"};
        private readonly Button save=new Button{Text="Dùng mic này",DialogResult=DialogResult.OK};
        private readonly List<Mic> mics=Ears.List();
        private readonly Ears source=new Ears();
        private readonly List<short> buffer=new List<short>();
        private readonly LocalEars model;
        private readonly Timer timer=new Timer{Interval=15000};
        private bool recording,closed;
        internal string Selected {get{return devices.SelectedIndex>0?mics[devices.SelectedIndex-1].Id:null;}}

        internal MicPreview(LocalEars shared,string selected)
        {
            model=shared;
            Text="Capri VN  ·  Kiểm tra micro";
            Font=new Font("Segoe UI",10f);AutoScaleMode=AutoScaleMode.Font;
            ClientSize=new Size(506,321);StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
            var title=new Label{Text="Nhận dạng tiếng Việt trên máy",AutoSize=true,Font=new Font("Segoe UI",13f,FontStyle.Bold),Location=new Point(16,15)};
            var note=new Label{Text="Tối đa 15 giây. Không gửi âm thanh cho AI.",AutoSize=true,Location=new Point(18,50)};
            devices.SetBounds(20,90,465,32);devices.DropDownWidth=600;
            devices.Items.Add("Mic mặc định của Windows");devices.SelectedIndex=0;
            foreach(var m in mics){int n=devices.Items.Add(m.Name);if(m.Id==selected)devices.SelectedIndex=n;}
            transcript.SetBounds(20,133,465,104);
            record.SetBounds(20,255,220,42);save.SetBounds(280,255,205,42);
            Controls.AddRange(new Control[]{title,note,devices,record,save,transcript});
            source.Heard+=delegate(short[] chunk){lock(buffer) if(recording && buffer.Count<16*Ears.Rate)buffer.AddRange(chunk);};
            timer.Tick+=delegate{Finish();};
            record.Click+=delegate{
                if(recording){Finish();return;}
                try{
                    if(model.Language!="vi" || !model.Ready)throw new IOException("Hãy bật Nghe tiếng Việt và kiểm tra gói ears/vi.");
                    source.Chosen=Selected;
                    if(Selected!=null && Ears.Opens(Selected)!=Selected)throw new IOException("Mic đã ngắt kết nối.");
                    lock(buffer){buffer.Clear();recording=true;}
                    source.Start();
                    if(Selected!=null && source.OpenedId!=Selected)throw new IOException("Không mở được mic đã chọn.");
                    timer.Start();devices.Enabled=save.Enabled=false;
                    transcript.Text="Đang nghe…";record.Text="Kết thúc và xem lời nói";
                }catch(Exception ex){recording=false;source.Stop();transcript.Text=ex.Message;}
            };
            FormClosed+=delegate {closed=true;recording=false;timer.Dispose();source.Dispose();lock(buffer)buffer.Clear();};
        }
        private async void Finish()
        {
            if(!recording)return;
            recording=false;timer.Stop();source.Stop();record.Enabled=false;
            short[] samples;
            lock(buffer){samples=buffer.ToArray();buffer.Clear();}
            transcript.Text="Đang nhận dạng…";
            try{
                string heard=samples.Length<2000?"":await Task.Run(()=>Hearing.Text(samples,model));
                if(!closed) transcript.Text=heard.Length>0?heard:"Chưa nhận được lời nói.";
            }catch(Exception ex){if(!closed)transcript.Text=ex.Message;}
            finally{if(!closed){save.Enabled=devices.Enabled=record.Enabled=true;record.Text="Thử lại";}}
        }
    }
}
