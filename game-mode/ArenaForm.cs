using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace CapriDesktop
{
    internal sealed class ArenaForm : Form
    {
        private readonly WebView2 view = new WebView2 { Dock = DockStyle.Fill };
        private readonly bool benchmark;
        private readonly Timer timeout = new Timer { Interval = 200000 };
        private readonly Color mint = Color.FromArgb(104,240,202), pale = Color.FromArgb(219,230,243);
        private readonly Color dim = Color.FromArgb(154,175,199), card = Color.FromArgb(29,42,62);
        private readonly Panel side = new Panel { Dock = DockStyle.Right, Width = 304, AutoScroll = true };
        private Label game, status, numbers, delay, learning, feedback;
        private TextBox text;
        private Button run, open, coach, reset, teach;
        private ComboBox plans;
        private bool imitation, teaching;
        private string plan = "adapt", address, profileFile, stats = "Chưa có trận đấu.";
        private byte[] page;
        private bool playing, ready, closing;
        private int panelY = 13;
        private CoreWebView2 core;
        private static readonly string[] Modes = { "adapt","guard","rush" };

        internal ArenaForm(bool bench)
        {
            benchmark=bench;
            Text="Capri   /   Game Mode" + (bench ? "   ·   Benchmark" : "");
            StartPosition=FormStartPosition.CenterScreen;
            Size=new Size(Math.Min(1400,Screen.PrimaryScreen.WorkingArea.Width-20),
                Math.Min(850,Screen.PrimaryScreen.WorkingArea.Height-24));
            MinimumSize=new Size(900,570);
            BackColor=Color.FromArgb(13,21,34); ForeColor=pale;
            Font=new Font("Segoe UI",9.5f); AutoScaleMode=AutoScaleMode.Dpi;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Controls.Add(view); Controls.Add(side);
            LabelAt("CAPRI   /   GAME MODE",10,mint,26);
            game=LabelAt("Riftward",17,pale,39);
            status=LabelAt("Đang mở đấu trường…",10,pale,26);
            numbers=LabelAt("Đợt  —      HP  —      Hạ  —",9,dim,24);
            delay=LabelAt("Phản ứng     — ms",11,mint,29);
            learning=LabelAt("Hồ sơ riêng theo từng game",9,dim,25);
            run=ButtonAt("Bắt đầu tự chơi",true);
            run.Click+=delegate { ControlGame(playing?"stop":"start"); };
            run.Enabled=false;
            plans=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, FlatStyle=FlatStyle.Flat,
                BackColor=card, ForeColor=pale, Font=new Font("Segoe UI",10f) };
            plans.Items.AddRange(new object[]{"Tự thích nghi","Phòng thủ","Tấn công"});
            Add(plans,29); plans.SelectedIndex=0;
            teach=new Button {Bounds=plans.Bounds,Visible=false,Text="Học cách bạn chơi",BackColor=card,ForeColor=pale,FlatStyle=FlatStyle.Flat};
            teach.Click+=delegate {
                Post(new {op=teaching?"stop":"teach"});view.Focus();
            };
            side.Controls.Add(teach);
            plans.Enabled=!bench;
            plans.SelectedIndexChanged+=delegate {
                plan=Modes[plans.SelectedIndex];
                Post(new {op="plan",plan});
            };
            panelY+=8;
            LabelAt("CỐ VẤN CHIẾN THUẬT",9,mint,26);
            text=new TextBox { Multiline=true, ScrollBars=ScrollBars.Vertical, BackColor=card, ForeColor=pale,
                BorderStyle=BorderStyle.FixedSingle, MaxLength=600 };
            Add(text,78);
            feedback=LabelAt("Bot phản xạ trên máy. Hỏi Luna khi cần tư vấn.",8.5f,dim,65);
            coach=ButtonAt("Hỏi GPT-6-Luna   ↗",false);
            coach.Click+=delegate { AskCoach(); }; coach.Enabled=!bench;
            panelY+=5;
            open=ButtonAt("Mở game HTML khác…",false);
            open.Click+=delegate { ChooseGame(); };
            reset=ButtonAt("Quên chiến thuật đã học",false);
            reset.Click+=delegate { ResetMemory(); };
            open.Enabled=reset.Enabled=false;
            LabelAt("Esc  ·  Dừng bot",8.8f,dim,27);
            timeout.Tick+=delegate {Error("Hết thời gian thử.");};
            Shown+=delegate { Boot(); };
            FormClosing+=delegate {
                closing=true; timeout.Stop();
                if(!benchmark) GameEntry.Exit=0;
            };
            FormClosed+=delegate {timeout.Dispose();};
        }

        private void Add(Control c,int height)
        {
            c.SetBounds(15,panelY,side.Width-35,height);
            side.Controls.Add(c); panelY+=height+4;
        }
        private Label LabelAt(string title,float size,Color color,int height)
        {
            var label=new Label {Text=title,AutoEllipsis=true,ForeColor=color,Font=new Font("Segoe UI",size,
                size>=10?FontStyle.Bold:FontStyle.Regular)};
            Add(label,height);return label;
        }
        private Button ButtonAt(string title,bool primary)
        {
            var button=new Button {Text=title,FlatStyle=FlatStyle.Flat,BackColor=primary?mint:card,
                ForeColor=primary?BackColor:pale,Cursor=Cursors.Hand,Font=new Font("Segoe UI",9.5f,FontStyle.Bold)};
            button.FlatAppearance.BorderSize=0;
            button.EnabledChanged+=delegate {button.BackColor=button.Enabled?(primary?mint:card):Color.FromArgb(122,142,163);};
            Add(button,primary?39:34); panelY+=4;
            return button;
        }
        private string FileInProfile(string name) {return Path.Combine(GameEntry.Home,name);}
        private static string Script(string name)
        {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Lab."+name+".js"))
            using(var reader=new StreamReader(stream)) return reader.ReadToEnd();
        }
        private void Error(string message)
        {
            if(closing) return;
            status.Text="Không thể tiếp tục"; feedback.Text=message;
            Toggle(false);
            if(benchmark) {
                File.WriteAllText(FileInProfile("bench-error.txt"),message);
                GameEntry.Exit=3;Close();
            }
        }
        private async void Boot()
        {
            try {
                if (benchmark) timeout.Start();
                var env=await CoreWebView2Environment.CreateAsync(null,FileInProfile("Browser"));
                if(closing)return;
                await view.EnsureCoreWebView2Async(env);
                if(closing)return;
                core=view.CoreWebView2;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.AreBrowserAcceleratorKeysEnabled=false;
                core.Settings.AreDefaultScriptDialogsEnabled=false;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.NewWindowRequested+=(s,e)=>e.Handled=true;
                core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(s,e)=>e.Cancel=true;
                core.NavigationStarting+=(s,e)=>e.Cancel=e.Uri!=address;
                core.FrameNavigationStarting+=(s,e)=>e.Cancel=true;
                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested+=(s,e)=>{
                    // The only served resource is the selected in-memory file. No filesystem mapping.
                    bool allow=e.Request.Uri==address && e.ResourceContext==CoreWebView2WebResourceContext.Document;
                    e.Response=env.CreateWebResourceResponse(allow?new MemoryStream(page,false):Stream.Null,
                        allow?200:403,allow?"OK":"Forbidden",
                        "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\n"+
                        "Content-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; "+
                        "img-src data: blob:; font-src data:; media-src data: blob:; connect-src 'none'; "+
                        "base-uri 'none'; form-action 'none'; frame-src 'none'; object-src 'none'\r\n");
                };
                core.WebMessageReceived+=Receive;
                core.ProcessFailed+=(s,e)=>Error("WebView2: "+e.ProcessFailedKind);
                core.NavigationCompleted+=async (s,e)=>{
                    if(closing || core.Source!=address)return;
                    if(!e.IsSuccess) {Error("WebView2: "+e.WebErrorStatus);return;}
                    try {await core.ExecuteScriptAsync("(()=>{"+Script("pilot")+"\n"+Script("imitation")+"\n"+Script("bridge")+"\n})()");}
                    catch(Exception x){Error(x.Message);}
                };
                LoadGame(Path.Combine(GameEntry.Root,"games","Riftward.html"));
            } catch(Exception x){Error(x.Message);}
        }
        private void ChooseGame()
        {
            using(var dialog=new OpenFileDialog{Filter="HTML tự chứa, gameAPI Arena v1|*.html;*.htm",
                InitialDirectory=Path.Combine(GameEntry.Root,"games"),Title="Chọn trò chơi tin cậy"})
                if(dialog.ShowDialog(this)==DialogResult.OK)
                    try {LoadGame(dialog.FileName);} catch(Exception ex){Error(ex.Message);}
        }
        private void LoadGame(string path)
        {
            if(new FileInfo(path).Length>32000000) throw new IOException("Game lớn hơn 32 MB.");
            page=File.ReadAllBytes(path);
            string id;
            using(var digest=SHA256.Create())id=BitConverter.ToString(digest.ComputeHash(page)).Replace("-","").ToLowerInvariant();
            address="https://"+id.Substring(0,32)+".invalid/arena.html";
            profileFile=FileInProfile(id+".json");
            ready=false; teaching=imitation=false; teach.Visible=false; plans.Visible=true; Toggle(false); open.Enabled=false;
            status.Text="Đang kết nối…"; game.Text=Path.GetFileNameWithoutExtension(path);
            stats="Chưa có trận đấu."; numbers.Text="Đợt  —      HP  —      Hạ  —";delay.Text="Phản ứng     — ms";
            learning.Text="Hồ sơ riêng theo từng game";
            core.Navigate(address);
        }
        private void Post(object data)
        {
            if(ready && !closing) core.PostWebMessageAsJson(GameEntry.Json.Serialize(data));
        }
        private void Toggle(bool on)
        {
            playing=on;run.Enabled=ready && !benchmark && !teaching;
            teach.Enabled=!on || teaching;
            teach.Text=teaching?"Xong  /  Lưu mẫu":"Học cách bạn chơi";
            run.Text=on?"Dừng bot  /  Chơi tay":"Bắt đầu tự chơi";
            open.Enabled=!benchmark && !on && core!=null;
            reset.Enabled=ready && open.Enabled;
        }
        private void ControlGame(string cmd)
        {
            if(!ready || benchmark)return;
            if (cmd=="start" || cmd=="stop") {Post(new {op=cmd});view.Focus();}
            int idx=Array.IndexOf(Modes,cmd);
            if(idx>=0)plans.SelectedIndex=idx;
        }
        private void ResetMemory()
        {
            if(!playing && ready && MessageBox.Show("Đặt lại hồ sơ của game này?","Capri",MessageBoxButtons.YesNo)==DialogResult.Yes) {
                try {File.WriteAllText(profileFile,"{}");Post(new {op="forget"});learning.Text="Đã đặt lại hồ sơ";}
                catch(Exception ex){feedback.Text=ex.Message;}
            }
        }
        private static string ActionName(string key)
        {
            switch(key) {
            case "BOSS":return "Thoát vùng đỏ";
            case "ORB":return "Né đạn";
            case "EVADE":return "Lùi tránh đòn";
            case "HUNT":return "Áp sát";
            case "COMBO":return "Đánh liên hoàn";
            case "HEAL":return "Tìm hồi máu";
            case "NOVA":return "Xung kích";
            case "ZONE":return "Giữ khoảng cách";
            default:return "Về trung tâm";
            }
        }
        private static int Number(Dictionary<string,object> d,string k)
        {
            return Math.Max(-1,Math.Min(1000000,Convert.ToInt32(d[k])));
        }
        private void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            if(closing || args.Source!=address || core.Source!=address)return;
            try {
                string raw=args.WebMessageAsJson;
                if(raw.Length>240000)return;
                var d=GameEntry.Json.Deserialize<Dictionary<string,object>>(raw);
                switch(d["type"] as string)
                {
                case "ready":
                    if(ready)return;
                    ready=true; Toggle(false);status.Text="Đã kết nối  ·  gameAPI";
                    if(d.ContainsKey("vision")) {
                        if(benchmark){Error("Thiếu gameAPI");return;}
                        imitation=true;teach.Visible=true;plans.Visible=false;
                        status.Text="Học từ màn hình";
                        learning.Text=Number(d,"count")+" mẫu · trò chơi Canvas";
                        feedback.Text="Nhấn Học, chơi mẫu bằng WASD, phím mũi tên hoặc chuột rồi lưu.";
                        break;
                    }
                    var prior=new Dictionary<string,object>();
                    if(File.Exists(profileFile)) {
                        try {prior=GameEntry.Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(profileFile));}
                        catch {prior=new Dictionary<string,object>();}
                    }
                    if(prior.ContainsKey("waves"))learning.Text="Đã học từ "+Number(prior,"waves")+" đợt";
                    Post(new {op="init",profile=prior,plan,start=benchmark});
                    break;
                case "vision":
                    if(!imitation)return;
                    teaching=(bool)d["teaching"];Toggle(true);
                    status.Text=teaching?"Đang học từ bạn":(bool)d["uncertain"]?"Đang quan sát":"Làm theo mẫu";
                    numbers.Text="Mẫu đã ghi   "+Number(d,"count");
                    delay.Text="Xử lý    "+Number(d,"ms")+" ms";
                    learning.Text="Canvas  ·  "+Number(d,"confidence")+"% tương đồng";
                    break;
                case "live":
                    if(!playing) Toggle(true);
                    int wave=Number(d,"wave"),hp=Number(d,"hp"),kills=Number(d,"kills"),target=Number(d,"target");
                    status.Text=ActionName(d["state"] as string)+(target>0?"   ·   #"+target:"");
                    numbers.Text="Đợt "+wave+"    HP "+hp+"    Hạ "+kills;
                    if(Number(d,"events")>0)delay.Text="Phản ứng    "+Number(d,"lastMs")+" ms";
                    learning.Text="Đã học từ "+Number(d,"learned")+" đợt";
                    stats=numbers.Text+", mất tổng "+Number(d,"loss")+" HP. "+status.Text;
                    break;
                case "stopped":
                    teaching=false;Toggle(false);status.Text=Convert.ToString(d["reason"]);
                    if(benchmark)Error(status.Text);
                    break;
                case "error":Error(Convert.ToString(d["message"]));break;
                case "result":
                    Toggle(false);
                    var result=(Dictionary<string,object>)d["profile"];
                    var safe=new Dictionary<string,double>();
                    foreach(string k in new[]{"waves","wins","caution","range","samples","speed"}) {
                        double v=Convert.ToDouble(result[k]); if(v>=0 && v<1e7)safe.Add(k,v);
                    }
                    File.WriteAllText(profileFile,GameEntry.Json.Serialize(safe));
                    File.WriteAllText(FileInProfile(benchmark?"benchmark.json":"last-match.json"),raw);
                    status.Text=(string)d["result"]=="VICTORY"?"Chiến thắng":"Trận đấu kết thúc";
                    var measures=(Dictionary<string,object>)d["threatMs"];
                    delay.Text="P95    "+measures["p95"]+" ms";
                    numbers.Text="Đợt "+Number(d,"cleared")+"    HP "+Number(d,"hp")+"    Hạ "+Number(d,"kills");
                    learning.Text="Đã học từ "+Number(result,"waves")+" đợt";
                    stats=status.Text+" · "+numbers.Text+" · "+delay.Text;
                    if(benchmark) {GameEntry.Exit=(bool)d["pass"]?0:2;Close();}
                    break;
                }
            } catch(Exception x) {Error(x.Message);}
        }
        // An explicit one-shot text consultation. The API key and answer never enter WebView2.
        private async void AskCoach()
        {
            string context=stats, words=text.Text.Trim();
            if(words.Length>600) words=words.Substring(0,600);
            using(var box=new Form{Text="Hỏi GPT-6-Luna  ·  OpenAI API",Size=new Size(490,330),
                StartPosition=FormStartPosition.CenterParent,BackColor=BackColor,ForeColor=pale,Font=Font,MaximizeBox=false,MinimizeBox=false}) {
                var note=new Label{Text="Gửi nội dung dưới đây cho OpenAI. API có thể tính phí.",Bounds=new Rectangle(15,12,435,48)};
                var msg=new TextBox{Text=context+Environment.NewLine+words,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(15,65,435,80)};
                var title=new Label{Text="Khóa OpenAI API riêng, dùng một lần",Bounds=new Rectangle(15,156,435,24)};
                var keyBox=new TextBox{UseSystemPasswordChar=true,Bounds=new Rectangle(15,182,435,26)};
                var send=new Button{Text="Gửi yêu cầu",Bounds=new Rectangle(290,224,160,36),BackColor=card,DialogResult=DialogResult.OK};
                box.Controls.AddRange(new Control[]{note,msg,title,keyBox,send});
                if(box.ShowDialog(this)!=DialogResult.OK)return;
                string key=keyBox.Text.Trim();keyBox.Clear();
                if(Cloud.KindOf(key)!="openai"){feedback.Text="Cần khóa OpenAI API hợp lệ.";return;}
                coach.Enabled=false;feedback.Text="Luna đang trả lời…";
                try {
                    string question=msg.Text;
                    string reply=await Task.Run(delegate {
                        const string model="gpt-6-luna";
                        var brain=new Brain {Remote=new Cloud(key,model), Model=model};
                        var messages=new List<ChatMessage> {
                            new ChatMessage("system","Trả lời ngắn bằng tiếng Việt. Nếu được hỏi chiến thuật đấu trường, chọn Tấn công, Phòng thủ hoặc Tự thích nghi và nêu lý do. Bạn chỉ tư vấn, không thực hiện lệnh."),
                            new ChatMessage("user",question)
                        };
                        return brain.Think(model,messages,false,new List<KeyValuePair<string,ToolArguments>>(),limit:300,plain:true);
                    });
                    if(!closing) {
                        feedback.Text="Luna chỉ tư vấn. Bạn chọn chiến thuật phía trên.";
                        MessageBox.Show(this,reply,"GPT-6-Luna");
                    }
                } catch {if(!closing)feedback.Text="Không gọi được Luna. Kiểm tra quyền dùng model và khóa API.";}
                finally {if(!closing)coach.Enabled=true;}
            }
        }
    }
}
