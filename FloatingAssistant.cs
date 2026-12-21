using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class FloatingAssistant:Form {
  public readonly TextBox Input=new TextBox();
  public Action<string> RunTask;
  public Action StopTask,OpenWorkspace,ToggleMic,ToggleLive;
  public bool Listening {get;private set;}
  public bool Working {get;private set;}
  public bool Live {get;private set;}
  bool typing;
  ToolStripItem liveItem,typeItem;
  readonly Label state=new Label();
  readonly WaveControl wave=new WaveControl();
  readonly IconButton mic,send,more;
  readonly Timer animation=new Timer();
  readonly ToolTip tips=new ToolTip();
  readonly ContextMenuStrip menu=new ContextMenuStrip();
  int phase;
  internal static readonly Color Surface=Color.FromArgb(34,35,40), Ink=Color.FromArgb(238,239,246),
    Muted=Color.FromArgb(161,165,181), Accent=Color.FromArgb(194,199,255);
  [DllImport("user32.dll")] static extern bool ReleaseCapture();
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,int w,int l);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,string l);
  internal static GraphicsPath Capsule(Rectangle r){
    var p=new GraphicsPath();int d=Math.Min(r.Height,r.Width);
    p.AddArc(r.Left,r.Top,d,d,90,180);p.AddArc(r.Right-d,r.Top,d,d,270,180);p.CloseFigure();return p;
  }
  public FloatingAssistant(){
    Text="Lumen floating assistant";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
    BackColor=Surface;Size=new Size(490,62);StartPosition=FormStartPosition.Manual;
    Rectangle area=Screen.PrimaryScreen.WorkingArea;Location=new Point(area.Left+(area.Width-Width)/2,area.Bottom-Height-30);
    using(var p=Capsule(new Rectangle(0,0,Width,Height)))Region=new Region(p);
    wave.SetBounds(10,8,46,46);Controls.Add(wave);
    Input.SetBounds(65,19,270,26);Input.BackColor=Surface;Input.ForeColor=Ink;
    Input.BorderStyle=BorderStyle.None;Input.Font=new Font("Segoe UI",12);Input.AccessibleName="Task command";Controls.Add(Input);
    Input.HandleCreated+=delegate{SendMessage(Input.Handle,0x1501,IntPtr.Zero,"Ask Lumen…");};
    state.SetBounds(65,11,270,40);state.BackColor=Surface;state.ForeColor=Ink;state.Font=new Font("Segoe UI",12);
    state.TextAlign=ContentAlignment.MiddleLeft;state.Visible=false;Controls.Add(state);
    send=Make("Run","send",340,32,32);
    mic=Make("Record voice","mic",379,42,42);mic.Primary=true;
    more=Make("Options","more",432,32,32);
    send.Click+=delegate{if(Live&&typing)Submit();else if(Working||Listening||Live){if(StopTask!=null)StopTask();}else Submit();};
    mic.Click+=delegate{if(ToggleMic!=null)ToggleMic();};
    more.Click+=delegate{menu.Show(more,new Point(0,more.Height));};
    menu.Renderer=new ToolStripProfessionalRenderer(new DarkColors());menu.BackColor=Surface;menu.ForeColor=Ink;
    var desk=menu.Items.Add("Workspace");desk.Click+=delegate{if(OpenWorkspace!=null)OpenWorkspace();};
    liveItem=menu.Items.Add("Start Gemini Live");liveItem.Click+=delegate{if(ToggleLive!=null)ToggleLive();};
    typeItem=menu.Items.Add("Type a live command");typeItem.Click+=delegate{if(Live){typing=true;Input.Visible=true;state.Visible=false;Input.Focus();send.Icon="send";send.Invalidate();}};
    var halt=menu.Items.Add("Stop task");halt.Click+=delegate{if(StopTask!=null)StopTask();};
    menu.Items.Add(new ToolStripSeparator());
    var exit=menu.Items.Add("Exit Lumen");exit.Click+=delegate{Application.Exit();};
    Input.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Submit();}};
    MouseDown+=Drag;wave.MouseDown+=Drag;state.MouseDown+=Drag;
    animation.Interval=75;animation.Tick+=delegate{phase++;wave.Phase=phase;if(Listening||Working)wave.Invalidate();};
    animation.Start();
    FormClosed+=delegate{animation.Stop();animation.Dispose();tips.Dispose();menu.Dispose();};
  }
  IconButton Make(string name,string icon,int x,int width,int height){
    var b=new IconButton(icon){Bounds=new Rectangle(x,(Height-height)/2,width,height),Text=name,AccessibleName=name,Cursor=Cursors.Hand};
    Controls.Add(b);tips.SetToolTip(b,name);return b;
  }
  void Drag(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,2,0);}}
  void Submit(){
    if(Live&&typing){
      if(!String.IsNullOrWhiteSpace(Input.Text)&&RunTask!=null){RunTask(Input.Text);Input.Clear();typing=false;Input.Visible=false;state.Visible=true;send.Icon="stop";send.Invalidate();}
    }else if(!Working&&!Listening&&RunTask!=null)RunTask(Input.Text);
  }
  public void SetState(string text,bool listening,bool working){
    Live=false;typing=false;liveItem.Text="Start Gemini Live";typeItem.Enabled=false;
    Listening=listening;Working=working;
    bool active=listening||working;
    Input.Visible=!active;state.Visible=active;
    state.Text=text;wave.Active=active;wave.Listening=listening;
    mic.Icon=listening?"check":"mic";mic.AccessibleName=listening?"Finish recording":"Record voice";
    tips.SetToolTip(mic,mic.AccessibleName);
    send.Icon=active?"stop":"send";send.AccessibleName=active?"Stop":"Run";
    tips.SetToolTip(send,send.AccessibleName);
    wave.Invalidate();send.Invalidate();mic.Invalidate();
  }
  public void SetLive(bool muted,string caption){
    Live=true;Working=false;Listening=true;liveItem.Text="End live session";typeItem.Enabled=true;
    wave.Active=true;wave.Listening=true;
    if(!typing){Input.Visible=false;state.Visible=true;state.Text=String.IsNullOrWhiteSpace(caption)?(muted?"Microphone muted":"Listening"):caption;}
    mic.Icon=muted?"mute":"mic";mic.AccessibleName=muted?"Unmute microphone":"Mute microphone";
    send.Icon=typing?"send":"stop";send.AccessibleName=typing?"Send command":"End live session";
    tips.SetToolTip(mic,mic.AccessibleName);tips.SetToolTip(send,send.AccessibleName);
    wave.Invalidate();mic.Invalidate();send.Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
    using(var p=Capsule(new Rectangle(1,1,Width-2,Height-2)))
    using(var pen=new Pen(Color.FromArgb(70,72,83),1))e.Graphics.DrawPath(pen,p);
  }
  sealed class DarkColors:ProfessionalColorTable {
    public override Color ToolStripDropDownBackground {get{return Surface;}}
    public override Color ImageMarginGradientBegin {get{return Surface;}}
    public override Color ImageMarginGradientMiddle {get{return Surface;}}
    public override Color ImageMarginGradientEnd {get{return Surface;}}
    public override Color MenuItemSelected {get{return Color.FromArgb(52,54,65);}}
    public override Color MenuItemBorder {get{return Surface;}}
    public override Color ToolStripBorder {get{return Color.FromArgb(70,72,83);}}
  }
  sealed class WaveControl:Control {
    public int Phase;public bool Active,Listening;
    public WaveControl(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);BackColor=Surface;}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
      using(var b=new SolidBrush(Active?Color.FromArgb(65,67,94):Color.FromArgb(46,47,57)))g.FillEllipse(b,1,1,44,44);
      using(var p=new Pen(Accent,2.4f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
        for(int i=0;i<7;i++){
          double h=Active?6+21*Math.Abs(Math.Sin(Phase*.22+i*.8)):new double[]{5,12,19,25,17,10,5}[i];
          float x=9+i*4.6f;g.DrawLine(p,x,(float)(23-h/2),x,(float)(23+h/2));
        }
      }
    }
  }
  sealed class IconButton:Button {
    public string Icon;public bool Primary;
    public IconButton(string icon){
      Icon=icon;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Surface);
      Color fill=Primary?Accent:Color.FromArgb(49,50,59),ink=Primary?Surface:Ink;
      if(!Enabled)ink=Muted;
      using(var b=new SolidBrush(fill))g.FillEllipse(b,1,1,Width-2,Height-2);
      using(var p=new Pen(ink,1.9f)){
        p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
        g.TranslateTransform(Width/2f,Height/2f);
        switch(Icon){
          case "mic":
          case "mute":
            using(var path=Capsule(new Rectangle(-4,-10,8,13)))g.DrawPath(p,path);
            g.DrawArc(p,-8,-5,16,13,0,180);g.DrawLine(p,0,8,0,11);g.DrawLine(p,-4,11,4,11);
            if(Icon=="mute")g.DrawLine(p,-10,-10,10,10);break;
          case "check":g.DrawLines(p,new[]{new Point(-8,0),new Point(-2,6),new Point(9,-7)});break;
          case "stop":using(var b=new SolidBrush(ink))g.FillRectangle(b,-5,-5,10,10);break;
          case "more":using(var b=new SolidBrush(ink)){for(int x=-6;x<=6;x+=6)g.FillEllipse(b,x-1.5f,-1.5f,3,3);}break;
          default:g.DrawLine(p,0,7,0,-7);g.DrawLines(p,new[]{new Point(-6,-1),new Point(0,-7),new Point(6,-1)});break;
        }
        g.ResetTransform();
      }
      if(Focused&&ShowFocusCues){using(var p=new Pen(Ink,1))g.DrawEllipse(p,2,2,Width-5,Height-5);}
    }
  }
}

sealed class ActionMarker:Form {
  protected override bool ShowWithoutActivation {get{return true;}}
  protected override CreateParams CreateParams {
    get{var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x80|0x08000000;return p;}
  }
  public ActionMarker(Point center){
    FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;Size=new Size(70,70);
    BackColor=Color.Magenta;TransparencyKey=Color.Magenta;StartPosition=FormStartPosition.Manual;
    Location=new Point(center.X-35,center.Y-35);
  }
  protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var outer=new Pen(FloatingAssistant.Accent,3))
    using(var inner=new Pen(Color.White,2)){
      g.DrawEllipse(outer,7,7,56,56);g.DrawEllipse(inner,27,27,16,16);
    }
    base.OnPaint(e);
  }
}
