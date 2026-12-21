using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

// Windows PCM capture and playback. Native buffers remain pinned until the driver returns them.
sealed class LiveAudio:IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct Format {
    public ushort tag,channels;public uint rate,bytesPerSec;public ushort align,bits,extra;
  }
  [StructLayout(LayoutKind.Sequential)] struct Header {
    public IntPtr data;public uint length,recorded;public UIntPtr user;public uint flags,loops;public IntPtr next;public UIntPtr reserved;
  }
  [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr h,uint id,ref Format f,IntPtr cb,IntPtr instance,uint flags);
  [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr h);
  [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr h);
  [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr h);
  [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr h,uint id,ref Format f,IntPtr cb,IntPtr instance,uint flags);
  [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
  [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
  static readonly uint Size=(uint)Marshal.SizeOf(typeof(Header));
  static Format Pcm(uint rate){return new Format{tag=1,channels=1,rate=rate,bytesPerSec=rate*2,align=2,bits=16};}
  static IntPtr Allocate(int count,byte[] source){
    IntPtr data=Marshal.AllocHGlobal(count),ptr=Marshal.AllocHGlobal((int)Size);
    if(source!=null)Marshal.Copy(source,0,data,count);
    Marshal.StructureToPtr(new Header{data=data,length=(uint)count},ptr,false);return ptr;
  }
  static Header Read(IntPtr p){return (Header)Marshal.PtrToStructure(p,typeof(Header));}
  static void Free(IntPtr p){var h=Read(p);Marshal.FreeHGlobal(h.data);Marshal.FreeHGlobal(p);}
  volatile bool stopped,muted,flush;
  readonly Queue<byte[]> playback=new Queue<byte[]>();
  readonly object gate=new object();
  public bool Muted {get{return muted;}set{muted=value;}}
  public Action<byte[]> Captured;
  public Action<string> Failed;
  public void Start(){
    var input=new Thread(CaptureLoop){IsBackground=true};input.Start();
    var output=new Thread(OutputLoop){IsBackground=true};output.Start();
  }
  void CaptureLoop(){
    IntPtr h=IntPtr.Zero;var buffers=new List<IntPtr>();
    try{
      var f=Pcm(16000);Check(waveInOpen(out h,UInt32.MaxValue,ref f,IntPtr.Zero,IntPtr.Zero,0),"Microphone");
      for(int i=0;i<4;i++){
        IntPtr p=Allocate(3200,null);buffers.Add(p);
        Check(waveInPrepareHeader(h,p,Size),"Microphone buffer");Check(waveInAddBuffer(h,p,Size),"Microphone buffer");
      }
      Check(waveInStart(h),"Microphone");
      while(!stopped){
        foreach(IntPtr p in buffers){
          var b=Read(p);if((b.flags&1)==0)continue;
          if(!muted&&b.recorded>0&&Captured!=null){
            var bytes=new byte[b.recorded];Marshal.Copy(b.data,bytes,0,bytes.Length);Captured(bytes);
          }
          if(!stopped)Check(waveInAddBuffer(h,p,Size),"Microphone buffer");
        }
        Thread.Sleep(12);
      }
    }catch(Exception e){if(!stopped&&Failed!=null)Failed(e.Message);}
    finally{if(h!=IntPtr.Zero){waveInReset(h);foreach(var p in buffers)waveInUnprepareHeader(h,p,Size);waveInClose(h);}foreach(var p in buffers)Free(p);}
  }
  public void Play(byte[] data){
    lock(gate){if(playback.Count>=40){playback.Clear();flush=true;}playback.Enqueue(data);}
  }
  public void Flush(){lock(gate){playback.Clear();flush=true;}}
  void OutputLoop(){
    IntPtr h=IntPtr.Zero;var pending=new List<IntPtr>();
    try{
      var f=Pcm(24000);Check(waveOutOpen(out h,UInt32.MaxValue,ref f,IntPtr.Zero,IntPtr.Zero,0),"Speaker");
      while(!stopped){
        bool reset;byte[] chunk=null;
        lock(gate){reset=flush;flush=false;if(!reset&&playback.Count>0&&pending.Count<12)chunk=playback.Dequeue();}
        if(reset){waveOutReset(h);foreach(var p in pending){waveOutUnprepareHeader(h,p,Size);Free(p);}pending.Clear();}
        for(int i=pending.Count-1;i>=0;i--){
          var p=pending[i];if((Read(p).flags&1)==0)continue;
          waveOutUnprepareHeader(h,p,Size);Free(p);pending.RemoveAt(i);
        }
        if(chunk!=null){
          IntPtr p=Allocate(chunk.Length,chunk);
          uint result=waveOutPrepareHeader(h,p,Size);
          if(result!=0){Free(p);Check(result,"Speaker buffer");}
          result=waveOutWrite(h,p,Size);
          if(result!=0){waveOutUnprepareHeader(h,p,Size);Free(p);Check(result,"Speaker playback");}
          pending.Add(p);
        }
        Thread.Sleep(12);
      }
    }catch(Exception e){if(!stopped&&Failed!=null)Failed(e.Message);}
    finally{if(h!=IntPtr.Zero){waveOutReset(h);foreach(var p in pending){waveOutUnprepareHeader(h,p,Size);Free(p);}waveOutClose(h);}}
  }
  static void Check(uint result,string name){if(result!=0)throw new Exception(name+" unavailable (Windows audio error "+result+").");}
  public void Dispose(){stopped=true;}
}
