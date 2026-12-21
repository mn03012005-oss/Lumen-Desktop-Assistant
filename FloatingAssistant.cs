using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class FloatingAssistant:Form {
  public readonly TextBox Input=new TextBox();
  public Action<string> RunTask;
  public Action StopTask,OpenWorkspace,ToggleMic;
  readonly Label state=new Label();
  readonly Panel wave=new Panel();
  readonly Button mic,run,stop;
  readonly Timer animation=new Timer();
  readonly ToolTip tips=new ToolTip();
  int phase;
  public bool Listening {get;private set;}
  public bool Working {get;private set;}
  static readonly Color Surface=Color.FromArgb(22,28,43), Ink=Color.FromArgb(237,241,255), Blue=Color.FromArgb(156,178,255);
  [DllImport("user32.dll")] static extern bool ReleaseCapture();
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,int w,int l);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,string l);
  public FloatingAssistant(){
    Text="Lumen floating assistant";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
    BackColor=Surface;Size=new Size(690,78);StartPosition=FormStartPosition.Manual;
    Rectangle area=Screen.PrimaryScreen.WorkingArea;Location=new Point(area.Left+(area.Width-Width)/2,area.Bottom-Height-24);
    using(var path=new GraphicsPath()){
      int d=24;path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d-1,0,d,d,270,90);
      path.AddArc(Width-d-1,Height-d-1,d,d,0,90);path.AddArc(0,Height-d-1,d,d,90,90);path.CloseFigure();Region=new Region(path);
    }
    wave.SetBounds(12,11,48,54);Controls.Add(wave);
    wave.Paint+=delegate(object sender,PaintEventArgs e){
      var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
      using(var b=new SolidBrush(Color.FromArgb(50,63,103)))g.FillEllipse(b,0,4,46,46);
      using(var p=new Pen(Blue,2)){
        for(int i=0;i<7;i++){
          double h=Listening||Working?8+22*Math.Abs(Math.Sin(phase*.23+i*.8)):5+15*Math.Abs(Math.Sin(i*.9));
          int x=10+i*4;g.DrawLine(p,x,(float)(27-h/2),x,(float)(27+h/2));
        }
      }
    };
    state.SetBounds(70,7,420,22);state.ForeColor=Blue;state.Font=new Font("Segoe UI",10,FontStyle.Bold);state.Text="Lumen · Ready";Controls.Add(state);
    Input.SetBounds(70,33,305,29);Input.BackColor=Color.FromArgb(34,43,64);Input.ForeColor=Ink;
    Input.BorderStyle=BorderStyle.FixedSingle;Input.Font=new Font("Segoe UI",11);Input.AccessibleName="Task command";Controls.Add(Input);
    Input.HandleCreated+=delegate{SendMessage(Input.Handle,0x1501,IntPtr.Zero,"Describe a task…");};
    mic=Make("Mic",384,50,"Record or finish voice input");
    run=Make("Run",440,52,"Run task");
    run.BackColor=Blue;run.ForeColor=Surface;
    stop=Make("Stop",498,55,"Stop current task");
    var expand=Make("Desk",559,57,"Open workspace and provider settings");
    var close=Make("×",622,52,"Exit Lumen");
    mic.Click+=delegate{if(ToggleMic!=null)ToggleMic();};
    run.Click+=delegate{Submit();};
    stop.Click+=delegate{if(StopTask!=null)StopTask();};
    expand.Click+=delegate{if(OpenWorkspace!=null)OpenWorkspace();};
    close.Click+=delegate{Application.Exit();};
    Input.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Submit();}};
    MouseDown+=Drag;wave.MouseDown+=Drag;state.MouseDown+=Drag;
    animation.Interval=90;animation.Tick+=delegate{phase++;wave.Invalidate();};animation.Start();
    FormClosed+=delegate{animation.Stop();animation.Dispose();tips.Dispose();};
  }
  Button Make(string text,int x,int width,string tip){
    var b=new Button{Text=text,Bounds=new Rectangle(x,30,width,34),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(39,49,74),ForeColor=Ink,Cursor=Cursors.Hand,TabStop=true};
    b.FlatAppearance.BorderSize=0;
    using(var path=new GraphicsPath()){
      int d=14,w=width-1,h=33;
      path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
      path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);path.CloseFigure();b.Region=new Region(path);
    }
    Controls.Add(b);tips.SetToolTip(b,tip);return b;
  }
  protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);
    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
    using(var pen=new Pen(Color.FromArgb(69,82,115),1)){
      using(var path=new GraphicsPath()){
        int w=Width-2,h=Height-2,d=24;
        path.AddArc(1,1,d,d,180,90);path.AddArc(w-d,1,d,d,270,90);
        path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(1,h-d,d,d,90,90);path.CloseFigure();
        e.Graphics.DrawPath(pen,path);
      }
    }
  }
  void Drag(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,2,0);}}
  void Submit(){if(!Working&&!Listening&&RunTask!=null)RunTask(Input.Text);}
  public void SetState(string text,bool listening,bool working){
    state.Text="Lumen · "+text;Listening=listening;Working=working;
    mic.Text=listening?"Done":"Mic";run.Enabled=!listening&&!working;
    wave.Invalidate();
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
    using(var outer=new Pen(Color.FromArgb(156,178,255),3))
    using(var inner=new Pen(Color.White,2)){
      g.DrawEllipse(outer,7,7,56,56);g.DrawEllipse(inner,27,27,16,16);
    }
    base.OnPaint(e);
  }
}
