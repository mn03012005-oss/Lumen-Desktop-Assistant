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
      ok=ok&&ProviderClient.Test()&&LiveSession.Test();
      File.WriteAllText(args.Length>1?args[1]:"lumen-test.txt",ok?"PASS: validation, provider adapters and live protocol checks":"FAIL");
      Environment.ExitCode=ok?0:1;return;
    }
    ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    if(args.Length==2&&args[0]=="--preview"){
      using(var window=new Window()){
        window.Show();Application.DoEvents();
        using(var bitmap=new Bitmap(window.ClientSize.Width,window.ClientSize.Height)){
          window.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(args[1],ImageFormat.Png);
        }
        window.Close();
      }
      return;
    }
    if(args.Length==2&&args[0]=="--preview-floating"){
      using(var window=new FloatingAssistant()){
        window.Show();Application.DoEvents();
        using(var bitmap=new Bitmap(window.ClientSize.Width,window.ClientSize.Height)){
          window.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(args[1],ImageFormat.Png);
        }
        window.Close();
      }
      return;
    }
    Application.Run(new Window(!(args.Length>0&&args[0]=="--workspace")));
  }
  class Window:Form {
    TextBox task=new TextBox(), key=new TextBox(), log=new TextBox();
    Label keyLabel;
    string provider="OpenRouter Free",model="openrouter/free";
    Button run,stop; Label status;
    FloatingAssistant floating;
    LiveSession live;
    ActionMarker guideMarker;
    System.Windows.Forms.Timer guideTimer;
    string liveCaption="";
    readonly VoiceInput voiceInput=new VoiceInput();
    readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer();
    bool startFloating,floatingMode,transcribing,escapeDown;
    bool watchMouse;
    Point mouseAnchor;
    int voiceVersion,recordTicks;
    string voiceConsent="";
    DateTime lastEscape=DateTime.MinValue;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowDisplayAffinity(IntPtr h,uint affinity);
    volatile int generation=0;
    bool busy=false;
    Color bg=Color.FromArgb(15,19,31),panel=Color.FromArgb(25,32,48),accent=Color.FromArgb(156,178,255);
    Color rail=Color.FromArgb(19,24,38),muted=Color.FromArgb(161,174,196),line=Color.FromArgb(47,58,80);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    protected override void OnShown(EventArgs e){
      base.OnShown(e);
      try{int dark=1,corner=2;DwmSetWindowAttribute(Handle,20,ref dark,4);DwmSetWindowAttribute(Handle,33,ref corner,4);}catch{}
      if(startFloating){startFloating=false;BeginInvoke(new Action(ActivateFloating));}
    }
    static void Wave(System.Drawing.Graphics g,Rectangle r,Color color){
      g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      using(var pen=new Pen(color,2)){
        float[] heights={5,12,22,12,32,44,25,13,7};
        float step=r.Width/11f;
        for(int i=0;i<heights.Length;i++){
          float x=r.Left+(i+1)*step,cy=r.Top+r.Height/2f,h=heights[i]*r.Height/50f;
          g.DrawLine(pen,x,cy-h/2,x,cy+h/2);
        }
      }
    }
    static Label LabelText(string text,float size,Color color,FontStyle style){
      return new Label{Text=text,Font=new Font("Segoe UI",size,style),ForeColor=color,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    }
    static void Round(Control c,int radius){
      Action resize=delegate{
        if(c.Width<2||c.Height<2)return;
        int d=radius*2;
        using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
          var r=new Rectangle(0,0,c.Width-1,c.Height-1);
          path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
          path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();
          var old=c.Region;c.Region=new Region(path);if(old!=null)old.Dispose();
        }
      };
      c.Resize+=delegate{resize();};resize();
    }
    public Window(bool floatOnStart=false){
      startFloating=floatOnStart;
      Text="Lumen Desktop";Size=new Size(990,735);MinimumSize=new Size(820,650);StartPosition=FormStartPosition.CenterScreen;
      BackColor=bg;ForeColor=Color.White;Font=new Font("Segoe UI",10);
      var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=bg,Margin=Padding.Empty,Padding=Padding.Empty};
      root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,205));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(root);
      var sidebar=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=rail,Padding=new Padding(18,24,18,18),ColumnCount=1,RowCount=6,Margin=Padding.Empty};
      sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,78));sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
      sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,48));sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
      sidebar.RowStyles.Add(new RowStyle(SizeType.Percent,100));sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,68));root.Controls.Add(sidebar,0,0);
      var brand=new Panel{Dock=DockStyle.Fill};
      var emblem=new Panel{Size=new Size(40,40),Location=new Point(0,17)};
      emblem.Paint+=delegate(object sender,PaintEventArgs e){
        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var brush=new SolidBrush(Color.FromArgb(63,78,125)))e.Graphics.FillEllipse(brush,1,1,37,37);
        Wave(e.Graphics,new Rectangle(5,6,30,28),accent);
      };
      brand.Controls.Add(emblem);
      brand.Controls.Add(new Label{Text="Lumen",Font=new Font("Segoe UI",21,FontStyle.Bold),ForeColor=Color.White,AutoSize=true,Location=new Point(47,18)});
      sidebar.Controls.Add(brand,0,0);
      sidebar.Controls.Add(LabelText("Desktop assistant",10,muted,FontStyle.Regular),0,1);
      var selected=LabelText("   Workspace",11,accent,FontStyle.Bold);selected.BackColor=Color.FromArgb(39,49,76);Round(selected,8);sidebar.Controls.Add(selected,0,2);
      var settings=Button("Provider settings",panel,Color.White);settings.Dock=DockStyle.Fill;settings.Margin=new Padding(0,4,0,0);sidebar.Controls.Add(settings,0,3);
      settings.Click+=delegate{ChooseProvider();};
      var floatButton=Button("Float assistant",panel,Color.White);floatButton.Dock=DockStyle.Top;sidebar.Controls.Add(floatButton,0,4);
      floatButton.Click+=delegate{ActivateFloating();};
      sidebar.Controls.Add(LabelText("Ctrl + Alt + Space to float\nCtrl + Alt + F12 to stop",9,muted,FontStyle.Regular),0,5);
      var main=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=bg,Padding=new Padding(30,23,30,24),ColumnCount=1,RowCount=8,Margin=Padding.Empty};
      main.RowStyles.Add(new RowStyle(SizeType.Absolute,36));main.RowStyles.Add(new RowStyle(SizeType.Absolute,91));
      main.RowStyles.Add(new RowStyle(SizeType.Absolute,65));main.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
      main.RowStyles.Add(new RowStyle(SizeType.Absolute,124));main.RowStyles.Add(new RowStyle(SizeType.Absolute,55));
      main.RowStyles.Add(new RowStyle(SizeType.Absolute,41));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(main,1,0);
      status=LabelText("Ready for a task",10,accent,FontStyle.Bold);main.Controls.Add(status,0,0);
      var hero=new Panel{Dock=DockStyle.Fill};
      var signal=new Panel{Size=new Size(100,64),Anchor=AnchorStyles.Top|AnchorStyles.Right};
      signal.Location=new Point(Math.Max(0,hero.ClientSize.Width-100),5);
      hero.Resize+=delegate{signal.Left=Math.Max(0,hero.ClientSize.Width-100);signal.Visible=hero.ClientSize.Width>=590;};
      signal.Paint+=delegate(object sender,PaintEventArgs e){Wave(e.Graphics,signal.ClientRectangle,Color.FromArgb(105,130,218));};
      hero.Controls.Add(signal);
      hero.Controls.Add(new Label{Text="What should we do?",Font=new Font("Segoe UI",27,FontStyle.Bold),ForeColor=Color.White,Location=new Point(0,0),AutoSize=true});
      hero.Controls.Add(new Label{Text="Describe a task. Review each action before Lumen runs it.",Font=new Font("Segoe UI",10),ForeColor=muted,Location=new Point(2,52),AutoSize=true});main.Controls.Add(hero,0,1);
      var keyArea=new Panel{Dock=DockStyle.Fill};
      keyLabel=new Label{Text=provider+" API key  ·  session only",ForeColor=muted,Location=new Point(0,0),AutoSize=true};
      key.UseSystemPasswordChar=true;key.BackColor=panel;key.ForeColor=Color.White;key.BorderStyle=BorderStyle.FixedSingle;
      key.SetBounds(0,24,400,26);key.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;
      keyArea.Controls.Add(keyLabel);keyArea.Controls.Add(key);keyArea.Resize+=delegate{key.Width=Math.Max(100,keyArea.ClientSize.Width);};main.Controls.Add(keyArea,0,2);
      var taskHeading=new Panel{Dock=DockStyle.Fill};
      taskHeading.Controls.Add(LabelText("Task",11,Color.White,FontStyle.Bold));
      var example=new Button{Text="Try an example",FlatStyle=FlatStyle.Flat,ForeColor=accent,BackColor=bg,Dock=DockStyle.Right,Width=112,Cursor=Cursors.Hand,TabStop=true};
      example.FlatAppearance.BorderSize=0;
      example.Click+=delegate{task.Text="Open Notepad and type a short meeting agenda.";task.Focus();task.SelectionStart=task.TextLength;};
      taskHeading.Controls.Add(example);main.Controls.Add(taskHeading,0,3);
      var composer=new Panel{Dock=DockStyle.Fill,BackColor=panel,Padding=new Padding(13)};
      task.Multiline=true;task.Dock=DockStyle.Fill;task.BackColor=panel;task.ForeColor=Color.White;task.BorderStyle=BorderStyle.None;task.MaxLength=4000;
      composer.Controls.Add(task);
      var hint=new Label{Text="e.g. Open Notepad and type a meeting agenda…",ForeColor=muted,BackColor=panel,AutoSize=true,Location=new Point(15,14),Cursor=Cursors.IBeam};
      composer.Controls.Add(hint);hint.BringToFront();hint.Click+=delegate{task.Focus();};
      task.TextChanged+=delegate{hint.Visible=task.TextLength==0;};
      Round(composer,12);main.Controls.Add(composer,0,4);
      var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,8,0,0)};
      run=Button("Run task",accent,bg);stop=Button("Stop",panel,Color.Salmon);
      var voice=Button("Record / finish",panel,Color.White);
      bar.Controls.Add(run);bar.Controls.Add(voice);bar.Controls.Add(stop);main.Controls.Add(bar,0,5);
      run.Click+=delegate{StartTask();};stop.Click+=delegate{StopTask();};voice.Click+=delegate{ToggleVoice();};
      main.Controls.Add(LabelText("Session activity",13,Color.White,FontStyle.Bold),0,6);
      var activity=new Panel{Dock=DockStyle.Fill,BackColor=panel,Padding=new Padding(12)};
      log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;log.Dock=DockStyle.Fill;log.BackColor=panel;log.ForeColor=muted;log.BorderStyle=BorderStyle.None;
      activity.Controls.Add(log);Round(activity,12);main.Controls.Add(activity,0,7);
      Log("Ready. Select a provider and enter its API key to begin.");
      Log("Screenshots go to your selected provider.");
      pulse.Interval=50;pulse.Tick+=delegate{
        Point cursor;
        if(busy&&watchMouse&&GetCursorPos(out cursor)&&
           (Math.Abs(cursor.X-mouseAnchor.X)>8||Math.Abs(cursor.Y-mouseAnchor.Y)>8)){
          StopTask();return;
        }
        bool down=(GetAsyncKeyState(27)&0x8000)!=0;
        if((busy||live!=null||voiceInput.Recording||transcribing)&&down&&!escapeDown){
          if((DateTime.UtcNow-lastEscape).TotalMilliseconds<600){StopTask();lastEscape=DateTime.MinValue;}
          else lastEscape=DateTime.UtcNow;
        }
        escapeDown=down;
        if(voiceInput.Recording&&++recordTicks>=600)FinishVoice();
      };
      pulse.Start();
      FormClosed+=delegate{ClearGuide();voiceVersion++;if(live!=null){live.Dispose();live=null;}voiceInput.Dispose();pulse.Stop();pulse.Dispose();if(floating!=null&&!floating.IsDisposed)floating.Dispose();};
    }
    void EnsureFloating(){
      if(floating!=null&&!floating.IsDisposed)return;
      floating=new FloatingAssistant();
      floating.RunTask+=delegate(string command){
        if(live!=null){live.Text(command);return;}
        task.Text=command;
        if(String.IsNullOrWhiteSpace(key.Text)){ShowWorkspace();Log("Enter your provider API key before running a task.");return;}
        StartTask();
      };
      floating.StopTask+=StopTask;
      floating.OpenWorkspace+=ShowWorkspace;
      floating.ToggleMic+=ToggleVoice;
      floating.ToggleLive+=ToggleLiveSession;
      floating.FormClosed+=delegate{if(!IsDisposed)Close();};
    }
    void ActivateFloating(){
      EnsureFloating();
      if(floatingMode){floating.Show();floating.Activate();floating.Input.Focus();return;}
      floating.Input.Text=task.Text;floatingMode=true;Hide();
      floating.SetState(transcribing?"Transcribing":busy?"Working":voiceInput.Recording?"Listening":"Ready",voiceInput.Recording,busy||transcribing);floating.Show();
    }
    void ShowWorkspace(){
      if(live!=null)StopTask();
      if(floating!=null&&!floating.IsDisposed){task.Text=floating.Input.Text;floating.Hide();}
      floatingMode=false;Show();Activate();
    }
    void HideSurfaces(){Hide();if(floating!=null&&!floating.IsDisposed)floating.Hide();}
    void Present(){
      if(floatingMode){EnsureFloating();floating.SetState(busy?"Working":"Ready",voiceInput.Recording,busy);floating.Show();}
      else {Show();Activate();}
    }
    IWin32Window DialogOwner(){return floatingMode&&floating!=null?(IWin32Window)floating:this;}
    void ToggleVoice(){
      if(live!=null){
        live.Muted=!live.Muted;floating.SetLive(live.Muted,live.Muted?"Microphone muted":"Listening");return;
      }
      if(provider=="Gemini"&&!busy&&!transcribing&&!voiceInput.Recording){ToggleLiveSession();return;}
      if(voiceInput.Recording){FinishVoice();return;}
      if(transcribing)return;
      if(String.IsNullOrWhiteSpace(key.Text)){ShowWorkspace();Log("Enter a provider API key before recording.");return;}
      if(busy)StopTask();
      string disclosure="Record up to 30 seconds and send audio to "+provider+" for transcription? This may incur API charges.";
      if(provider=="OpenRouter Free")disclosure="Record up to 30 seconds and send audio to OpenRouter's paid Whisper transcription service? Free chat routing does not cover audio. Use Gemini or Groq if you prefer their eligible free tiers.";
      if(voiceConsent!=provider){
        if(MessageBox.Show(DialogOwner(),disclosure,"Voice input",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        voiceConsent=provider;
      }
      try{voiceInput.Start();recordTicks=0;EnsureFloating();if(floatingMode)floating.SetState("Listening",true,false);status.Text="Listening";}
      catch(Exception ex){Log(ex.Message);ShowWorkspace();}
    }
    void FinishVoice(){
      if(!voiceInput.Recording)return;
      byte[] wav;
      try{wav=voiceInput.Finish();}
      catch(Exception ex){Log(ex.Message);ShowWorkspace();return;}
      transcribing=true;int version=++voiceVersion;string p=provider,k=key.Text;
      if(floatingMode)floating.SetState("Transcribing",false,true);
      var thread=new Thread(delegate(){
        try{
          string transcript=VoiceInput.Transcribe(p,k,wav);
          UI(delegate{
            if(version!=voiceVersion)return;
            transcribing=false;task.Text=transcript;
            if(floatingMode){floating.Input.Text=transcript;floating.SetState("Review voice command",false,false);floating.Show();floating.Activate();floating.Input.Focus();}
            else {status.Text="Review voice command";task.Focus();}
            Log("Voice command ready for review.");
          });
        }catch(Exception ex){UI(delegate{if(version!=voiceVersion)return;transcribing=false;Log(ex.Message);Present();MessageBox.Show(DialogOwner(),ex.Message,"Voice input failed",MessageBoxButtons.OK,MessageBoxIcon.Warning);});}
        finally{Array.Clear(wav,0,wav.Length);}
      });thread.IsBackground=true;thread.Start();
    }
    void OnUI(Action action){
      if(IsDisposed||!IsHandleCreated)return;
      try{BeginInvoke(action);}catch(InvalidOperationException){}
    }
    void ToggleLiveSession(){
      if(live!=null){StopTask();return;}
      if(busy||voiceInput.Recording||transcribing){Log("Stop the current task first.");return;}
      if(provider!="Gemini"||String.IsNullOrWhiteSpace(key.Text)){
        ShowWorkspace();Log("Choose Gemini and enter its API key to start a live session.");
        MessageBox.Show(this,"Choose Gemini in Provider settings and enter your API key, then open Live from the floating menu.","Gemini Live");
        return;
      }
      if(MessageBox.Show(DialogOwner(),"Start a live Gemini session? Your microphone and primary display will be streamed to Google until you stop. API charges may apply. Close sensitive windows first.","Start live session",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
      ActivateFloating();
      if(!SetWindowDisplayAffinity(floating.Handle,0x11)){
        MessageBox.Show(floating,"This Windows session cannot exclude the floating bar from screen capture. Live mode was not started.","Capture unavailable");return;
      }
      var session=new LiveSession();live=session;liveCaption="";floating.SetLive(false,"Connecting…");
      session.Status+=delegate(string s){OnUI(delegate{if(live==session){liveCaption="";floating.SetLive(session.Muted,s);}});};
      session.Caption+=delegate(string s){OnUI(delegate{
        if(live!=session)return;
        liveCaption+=s;if(liveCaption.Length>80)liveCaption=liveCaption.Substring(liveCaption.Length-80);
        floating.SetLive(session.Muted,liveCaption);
      });};
      session.Failed+=delegate(string s){OnUI(delegate{
        if(live!=session)return;StopTask();MessageBox.Show(DialogOwner(),s,"Live session ended",MessageBoxButtons.OK,MessageBoxIcon.Warning);
      });};
      session.Proposed+=delegate(string id,Dictionary<string,object> a){OnUI(delegate{ReviewLive(session,id,a);});};
      session.Start(key.Text);Log("Gemini Live session started.");
    }
    void ReviewLive(LiveSession session,string id,Dictionary<string,object> a){
      if(live!=session||session.IsCancelled(id))return;
      if(a.ContainsKey("action")&&Convert.ToString(a["action"])=="guide"){
        var target=new Dictionary<string,object>(a);target["action"]="click";
        if(!Valid(target)){session.Respond(id,"Invalid guide target.");return;}
        ClearGuide();session.PauseFrames=true;
        Rectangle r=Screen.PrimaryScreen.Bounds;
        guideMarker=new ActionMarker(new Point(r.X+(int)(Convert.ToDouble(a["x"])*(r.Width-1)/1000),r.Y+(int)(Convert.ToDouble(a["y"])*(r.Height-1)/1000)));
        guideMarker.Show();
        floating.SetLive(session.Muted,a.ContainsKey("reason")?"Guide: "+Convert.ToString(a["reason"]):"Target highlighted");
        guideTimer=new System.Windows.Forms.Timer{Interval=5000};
        guideTimer.Tick+=delegate{
          ClearGuide();
          if(live==session){session.PauseFrames=false;if(!session.IsCancelled(id))session.Respond(id,"Target highlighted without clicking.");floating.SetLive(session.Muted,"Listening");}
        };guideTimer.Start();return;
      }
      if(!Valid(a)){session.Respond(id,"Unsupported action.");return;}
      string kind=Convert.ToString(a["action"]);
      if(kind=="done"){session.Respond(id,"Task marked complete.");return;}
      session.PauseFrames=true;
      ActionMarker marker=null;
      bool approved=false;
      try{
        floating.SetLive(session.Muted,"Review "+kind);
        if(kind=="click"){
          Rectangle r=Screen.PrimaryScreen.Bounds;
          marker=new ActionMarker(new Point(r.X+(int)(Convert.ToDouble(a["x"])*(r.Width-1)/1000),r.Y+(int)(Convert.ToDouble(a["y"])*(r.Height-1)/1000)));
          marker.Show();
        }
        approved=MessageBox.Show(floating,json.Serialize(a),"Approve live action?",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
      }finally{if(marker!=null)marker.Dispose();}
      if(live!=session)return;
      if(!approved||session.IsCancelled(id)){session.Respond(id,"Action declined or cancelled.");session.PauseFrames=false;return;}
      floating.Hide();
      var delay=new System.Windows.Forms.Timer{Interval=350};
      delay.Tick+=delegate{
        delay.Stop();delay.Dispose();
        if(live!=session||session.IsCancelled(id)){if(live==session){floating.Show();session.PauseFrames=false;}return;}
        try{Act(a);session.Respond(id,"Action performed.");}
        catch(Exception){session.Respond(id,"Action failed.");}
        finally{if(live==session){floating.Show();session.PauseFrames=false;floating.SetLive(session.Muted,"Listening");}}
      };delay.Start();
    }
    void ClearGuide(){
      if(guideTimer!=null){guideTimer.Stop();guideTimer.Dispose();guideTimer=null;}
      if(guideMarker!=null){guideMarker.Dispose();guideMarker=null;}
    }
    Button Button(string text,Color back,Color fore){
      var b=new Button{Text=text,AutoSize=true,Height=36,FlatStyle=FlatStyle.Flat,BackColor=back,ForeColor=fore,Padding=new Padding(10,0,10,0),Margin=new Padding(0,2,8,0),Cursor=Cursors.Hand};
      b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(Math.Min(255,back.R+12),Math.Min(255,back.G+12),Math.Min(255,back.B+12));Round(b,8);return b;
    }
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
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);RegisterHotKey(Handle,1,3,123);RegisterHotKey(Handle,2,3,32);}
    protected override void OnHandleDestroyed(EventArgs e){UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);base.OnHandleDestroyed(e);}
    protected override void WndProc(ref Message m){
      if(m.Msg==0x312&&m.WParam.ToInt32()==1)StopTask();
      if(m.Msg==0x312&&m.WParam.ToInt32()==2)ActivateFloating();
      base.WndProc(ref m);
    }
    void StopTask(){
      ClearGuide();
      if(live!=null){var session=live;live=null;session.Dispose();liveCaption="";if(floating!=null)SetWindowDisplayAffinity(floating.Handle,0);}
      generation++;voiceVersion++;busy=false;transcribing=false;watchMouse=false;voiceInput.Dispose();
      run.Enabled=true;status.Text="Stopped";Log("Task stopped.");Present();
      if(floatingMode)floating.SetState("Stopped",false,false);
    }
    void StartTask(){
      if(busy||live!=null||transcribing||voiceInput.Recording)return;
      string k=key.Text,t=task.Text;
      if(String.IsNullOrWhiteSpace(k)||String.IsNullOrWhiteSpace(t)){Log("Enter an API key and task first.");return;}
      if(!ProviderClient.ValidModel(provider,model)){Log("Invalid provider model.");return;}
      if(MessageBox.Show(DialogOwner(),"Send screenshots of your primary display to "+provider+" for this task? Close sensitive windows first.","Screen access",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
      busy=true;run.Enabled=false;status.Text="Task in progress";int id=++generation;
      if(floatingMode)floating.SetState("Working",false,true);
      Log("Started: "+t);
      string p=provider,m=model;
      var worker=new Thread(delegate(){Work(id,k,t,p,m);});worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }
    void Work(int id,string k,string t,string p,string m){
      var history=new List<object>();
      try{
        for(int step=0;step<15&&id==generation;step++){
          UI(delegate{HideSurfaces();});Thread.Sleep(450);
          if(id!=generation)break;
          string image=Screenshot();
          UI(delegate{if(id==generation){Present();GetCursorPos(out mouseAnchor);watchMouse=true;}});
          Dictionary<string,object> a=ProviderClient.Plan(p,m,k,t,image,history);
          UI(delegate{if(id==generation){watchMouse=false;Present();}});
          if(id!=generation)break;
          if(!Valid(a))throw new Exception("Model returned an unsupported action.");
          string kind=Convert.ToString(a["action"]);
          UI(delegate{Log(a.ContainsKey("reason")?Convert.ToString(a["reason"]):kind);});
          if(kind=="done")break;
          bool approved=false;
          UI(delegate{
            ActionMarker marker=null;
            try{
              if(floatingMode)floating.SetState("Review "+kind,false,true);
              if(kind=="click"){
                Rectangle r=Screen.PrimaryScreen.Bounds;
                var target=new Point(r.X+(int)(Convert.ToDouble(a["x"])*(r.Width-1)/1000),r.Y+(int)(Convert.ToDouble(a["y"])*(r.Height-1)/1000));
                marker=new ActionMarker(target);marker.Show();
              }
              approved=MessageBox.Show(DialogOwner(),json.Serialize(a),"Approve desktop action?",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
            }finally{if(marker!=null)marker.Dispose();}
          });
          if(!approved||id!=generation)break;
          UI(delegate{HideSurfaces();});Thread.Sleep(400);
          if(id!=generation)break;
          Act(a);history.Add(a);
        }
      }catch(Exception ex){UI(delegate{
        if(id!=generation)return;
        Log(ex.Message);Present();
        MessageBox.Show(DialogOwner(),ex.Message,"Task failed",MessageBoxButtons.OK,MessageBoxIcon.Warning);
      });}
      finally{UI(delegate{if(id==generation){watchMouse=false;busy=false;run.Enabled=true;status.Text="Ready for a task";Present();Log("Task ended.");}});}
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
