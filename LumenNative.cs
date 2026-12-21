using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Lumen {
  static JavaScriptSerializer json = new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue};
  static HashSet<string> keys = new HashSet<string>(new[]{"ENTER","TAB","ESC","CTRL+A","CTRL+C","CTRL+V","CTRL+L","ALT+TAB","DOWN","UP"});
  static HashSet<string> apps = new HashSet<string>(new[]{"notepad","calculator","paint"});
  static bool Valid(Dictionary<string,object> a) {
    if(a==null||!a.ContainsKey("action"))return false;
    string kind=Convert.ToString(a["action"]);
    if(kind=="done")return true;
    if(kind=="click"){
      double x,y;return a.ContainsKey("x")&&a.ContainsKey("y")&&double.TryParse(Convert.ToString(a["x"]),out x)&&double.TryParse(Convert.ToString(a["y"]),out y)&&x>=0&&x<=1000&&y>=0&&y<=1000;
    }
    if(kind=="type"){
      string s=a.ContainsKey("text")?a["text"] as string:null;
      if(String.IsNullOrEmpty(s)||s.Length>4000)return false;
      foreach(char c in s)if(Char.IsControl(c))return false;
      return true;
    }
    if(kind=="key")return a.ContainsKey("key")&&keys.Contains(Convert.ToString(a["key"]));
    if(kind=="open")return a.ContainsKey("app")&&apps.Contains(Convert.ToString(a["app"]));
    return false;
  }
  [STAThread] static void Main(string[] args) {
    if(args.Length>0&&args[0]=="--self-test"){
      bool ok=Valid(new Dictionary<string,object>{{"action","click"},{"x",500},{"y",1000}})
        &&Valid(new Dictionary<string,object>{{"action","type"},{"text","Hello नमस्ते"}})
        &&!Valid(new Dictionary<string,object>{{"action","open"},{"app","cmd"}})
        &&!Valid(new Dictionary<string,object>{{"action","click"},{"x",-1},{"y",0}})
        &&!Valid(new Dictionary<string,object>{{"action","type"},{"text","bad\n"}});
      try {
        var sample=json.Deserialize<Dictionary<string,object>>("{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}");
        var choices=(System.Collections.IList)sample["choices"];
        ok=ok&&Convert.ToString(((Dictionary<string,object>)choices[0])["message"]).Length>0;
      } catch {ok=false;}
      ok=ok&&ProviderClient.Test();
      File.WriteAllText(args.Length>1?args[1]:"lumen-test.txt",ok?"PASS: validation, JSON and four provider adapter checks":"FAIL");
      Environment.ExitCode=ok?0:1;return;
    }
    ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    Application.Run(new Window());
  }
  class Window:Form {
    TextBox task=new TextBox(), key=new TextBox(), log=new TextBox();
    Label keyLabel;
    string provider="OpenRouter Free",model="openrouter/free";
    Button run,stop; Label status;
    volatile int generation=0;
    bool busy=false;
    Color bg=Color.FromArgb(16,23,31),panel=Color.FromArgb(25,38,48),accent=Color.FromArgb(129,228,195);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    public Window(){
      Text="Lumen Desktop";Size=new Size(850,680);MinimumSize=new Size(680,550);StartPosition=FormStartPosition.CenterScreen;
      BackColor=bg;ForeColor=Color.White;Font=new Font("Segoe UI",10);
      var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(28),ColumnCount=1,RowCount=9,BackColor=bg};
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,54));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,65));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,105));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
      layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
      Controls.Add(layout);
      var title=new Label{Text="Lumen  /  Desktop assistant",Font=new Font("Segoe UI",22,FontStyle.Bold),ForeColor=accent,Dock=DockStyle.Fill};
      layout.Controls.Add(title,0,0);
      status=new Label{Text="Ready for a task  •  Primary display  •  Approval required",ForeColor=Color.Silver,Dock=DockStyle.Fill};
      layout.Controls.Add(status,0,1);
      keyLabel=new Label{Text=provider+" API key  ·  kept in memory for this session",Dock=DockStyle.Fill};
      layout.Controls.Add(keyLabel,0,2);
      key.UseSystemPasswordChar=true;key.Dock=DockStyle.Top;key.BackColor=panel;key.ForeColor=Color.White;key.BorderStyle=BorderStyle.FixedSingle;
      layout.Controls.Add(key,0,3);
      layout.Controls.Add(new Label{Text="Your task",Dock=DockStyle.Fill},0,4);
      task.Multiline=true;task.Dock=DockStyle.Fill;task.BackColor=panel;task.ForeColor=Color.White;task.MaxLength=4000;
      layout.Controls.Add(task,0,5);
      var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
      run=Button("Run task",accent,bg);stop=Button("Stop",panel,Color.Salmon);
      var voice=Button("Windows voice typing",panel,Color.White);
      var settings=Button("Provider settings",panel,Color.White);
      bar.Controls.Add(run);bar.Controls.Add(voice);bar.Controls.Add(stop);bar.Controls.Add(settings);layout.Controls.Add(bar,0,6);
      settings.Click+=delegate{ChooseProvider();};
      run.Click+=delegate{StartTask();};stop.Click+=delegate{StopTask();};
      voice.Click+=delegate{task.Focus(); WinVoice();};
      layout.Controls.Add(new Label{Text="Session activity",Dock=DockStyle.Fill,ForeColor=accent},0,7);
      log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;log.Dock=DockStyle.Fill;log.BackColor=panel;log.ForeColor=Color.Silver;
      layout.Controls.Add(log,0,8);
      Log("Default: OpenRouter Free. Enter a key and task. Screenshots go to the selected provider.");
      Log("Stop shortcut: Ctrl+Alt+F12.");
    }
    Button Button(string text,Color back,Color fore){return new Button{Text=text,AutoSize=true,Height=36,FlatStyle=FlatStyle.Flat,BackColor=back,ForeColor=fore,Padding=new Padding(9,0,9,0),Margin=new Padding(0,2,8,0)};}
    void ChooseProvider(){
      using(var dialog=new Form{Text="Provider settings",Size=new Size(470,245),StartPosition=FormStartPosition.CenterParent,BackColor=bg,ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
        var panelLayout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=5};
        dialog.Controls.Add(panelLayout);
        panelLayout.Controls.Add(new Label{Text="Provider",AutoSize=true},0,0);
        var choice=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top};
        choice.Items.AddRange(new object[]{"OpenRouter Free","Gemini","Groq","OpenAI"});choice.SelectedItem=provider;
        panelLayout.Controls.Add(choice,0,1);
        panelLayout.Controls.Add(new Label{Text="Vision model ID",AutoSize=true},0,2);
        var modelBox=new TextBox{Text=model,Dock=DockStyle.Top};panelLayout.Controls.Add(modelBox,0,3);
        choice.SelectedIndexChanged+=delegate{modelBox.Text=ProviderClient.DefaultModel(Convert.ToString(choice.SelectedItem));};
        var save=Button("Save",accent,bg);panelLayout.Controls.Add(save,0,4);
        save.Click+=delegate{
          string selected=Convert.ToString(choice.SelectedItem),m=modelBox.Text.Trim();
          if(!ProviderClient.ValidModel(selected,m)){MessageBox.Show(dialog,"Enter a valid model ID. OpenRouter Free accepts openrouter/free or IDs ending in :free.");return;}
          if(selected!=provider)key.Clear();
          provider=selected;model=m;keyLabel.Text=provider+" API key  ·  kept in memory for this session";
          Log("Provider selected: "+provider+" / "+model);dialog.DialogResult=DialogResult.OK;
        };
        dialog.ShowDialog(this);
      }
    }
    void Log(string s){log.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+s+Environment.NewLine);}
    void UI(Action a){if(IsDisposed)return;try{Invoke(a);}catch(InvalidOperationException){}}
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);RegisterHotKey(Handle,1,3,123);}
    protected override void OnHandleDestroyed(EventArgs e){UnregisterHotKey(Handle,1);base.OnHandleDestroyed(e);}
    protected override void WndProc(ref Message m){if(m.Msg==0x312&&m.WParam.ToInt32()==1)StopTask();base.WndProc(ref m);}
    void StopTask(){generation++;busy=false;run.Enabled=true;status.Text="Stopped";Log("Task stopped.");Show();Activate();}
    void StartTask(){
      if(busy)return;
      string k=key.Text,t=task.Text;
      if(String.IsNullOrWhiteSpace(k)||String.IsNullOrWhiteSpace(t)){Log("Enter an API key and task first.");return;}
      if(!ProviderClient.ValidModel(provider,model)){Log("Invalid provider model.");return;}
      if(MessageBox.Show(this,"Send screenshots of your primary display to "+provider+" for this task? Close sensitive windows first.","Screen access",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
      busy=true;run.Enabled=false;status.Text="Task in progress";int id=++generation;
      Log("Started: "+t);
      string p=provider,m=model;
      var worker=new Thread(delegate(){Work(id,k,t,p,m);});worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }
    void Work(int id,string k,string t,string p,string m){
      var history=new List<object>();
      try{
        for(int step=0;step<15&&id==generation;step++){
          UI(delegate{Hide();});Thread.Sleep(450);
          string image=Screenshot();
          Dictionary<string,object> a=ProviderClient.Plan(p,m,k,t,image,history);
          UI(delegate{Show();Activate();});
          if(id!=generation)break;
          if(!Valid(a))throw new Exception("Model returned an unsupported action.");
          string kind=Convert.ToString(a["action"]);
          UI(delegate{Log(a.ContainsKey("reason")?Convert.ToString(a["reason"]):kind);});
          if(kind=="done")break;
          bool approved=false;
          UI(delegate{approved=MessageBox.Show(this,json.Serialize(a),"Approve desktop action?",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;});
          if(!approved||id!=generation)break;
          UI(delegate{Hide();});Thread.Sleep(400);
          if(id!=generation)break;
          Act(a);history.Add(a);
        }
      }catch(Exception ex){UI(delegate{if(id==generation)Log(ex.Message);});}
      finally{UI(delegate{if(id==generation){busy=false;run.Enabled=true;status.Text="Ready for a task";Show();Activate();Log("Task ended.");}});}
    }
  }
  static string Screenshot(){
    Rectangle r=Screen.PrimaryScreen.Bounds;
    using(var bmp=new Bitmap(r.Width,r.Height))
    using(var g=Graphics.FromImage(bmp))
    using(var ms=new MemoryStream()){
      g.CopyFromScreen(r.Location,Point.Empty,r.Size);bmp.Save(ms,ImageFormat.Jpeg);
      return "data:image/jpeg;base64,"+Convert.ToBase64String(ms.ToArray());
    }
  }
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
  [DllImport("user32.dll")] static extern void mouse_event(uint f,uint x,uint y,uint d,UIntPtr e);
  [DllImport("user32.dll")] static extern void keybd_event(byte k,byte scan,uint flags,UIntPtr extra);
  static void Key(byte k,bool up){keybd_event(k,0,up?2u:0u,UIntPtr.Zero);}
  static void WinVoice(){Key(91,false);Key(72,false);Key(72,true);Key(91,true);}
  static void Act(Dictionary<string,object> a){
    if(!Valid(a))throw new Exception("Invalid action.");
    string kind=Convert.ToString(a["action"]);
    if(kind=="click"){
      Rectangle r=Screen.PrimaryScreen.Bounds;
      SetCursorPos(r.X+(int)(Convert.ToDouble(a["x"])*(r.Width-1)/1000),r.Y+(int)(Convert.ToDouble(a["y"])*(r.Height-1)/1000));
      mouse_event(2,0,0,0,UIntPtr.Zero);mouse_event(4,0,0,0,UIntPtr.Zero);
    }else if(kind=="open"){
      var map=new Dictionary<string,string>{{"notepad","notepad.exe"},{"calculator","calc.exe"},{"paint","mspaint.exe"}};
      System.Diagnostics.Process.Start(map[Convert.ToString(a["app"])]);
    }else if(kind=="type"){
      string text=Convert.ToString(a["text"]);var sb=new StringBuilder();
      foreach(char c in text){if("+^%~(){}[]".IndexOf(c)>=0)sb.Append('{').Append(c).Append('}');else sb.Append(c);}
      SendKeys.SendWait(sb.ToString());
    }else if(kind=="key"){
      var map=new Dictionary<string,byte>{{"ENTER",13},{"TAB",9},{"ESC",27},{"CTRL+A",65},{"CTRL+C",67},{"CTRL+V",86},{"CTRL+L",76},{"ALT+TAB",9},{"DOWN",40},{"UP",38}};
      string k=Convert.ToString(a["key"]);byte mod=k.StartsWith("CTRL+")?(byte)17:k.StartsWith("ALT+")?(byte)18:(byte)0;
      try{if(mod!=0)Key(mod,false);Key(map[k],false);Key(map[k],true);}finally{if(mod!=0)Key(mod,true);}
    }
  }
}
