using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

sealed class VoiceInput:IDisposable {
  [DllImport("winmm.dll",CharSet=CharSet.Unicode)] static extern int mciSendString(string command,StringBuilder result,int length,IntPtr callback);
  [DllImport("winmm.dll",CharSet=CharSet.Unicode)] static extern bool mciGetErrorString(int error,StringBuilder text,int length);
  readonly string alias="lumenvoice"+System.Diagnostics.Process.GetCurrentProcess().Id;
  public bool Recording {get;private set;}
  void Command(string command){
    int error=mciSendString(command,null,0,IntPtr.Zero);
    if(error!=0){var msg=new StringBuilder(256);mciGetErrorString(error,msg,256);throw new Exception("Microphone: "+msg);}
  }
  public void Start(){
    if(Recording)return;
    Command("open new type waveaudio alias "+alias);
    try{Command("record "+alias);Recording=true;}catch{Close();throw;}
  }
  void Close(){mciSendString("close "+alias,null,0,IntPtr.Zero);Recording=false;}
  public byte[] Finish(){
    if(!Recording)throw new Exception("No recording is active.");
    string file=Path.Combine(Path.GetTempPath(),"lumen-"+Guid.NewGuid().ToString("N")+".wav");
    try{
      Command("stop "+alias);Command("save "+alias+" \""+file+"\"");Close();
      byte[] audio=File.ReadAllBytes(file);
      if(audio.Length<45||audio.Length>15000000)throw new Exception("Recording is empty or too large.");
      return audio;
    }finally{if(Recording)Close();try{File.Delete(file);}catch{}}
  }
  public void Dispose(){if(Recording)Close();}
  static string Post(string url,string header,string value,string contentType,byte[] body){
    var req=(HttpWebRequest)WebRequest.Create(url);req.Method="POST";req.ContentType=contentType;
    req.AllowAutoRedirect=false;req.Timeout=60000;req.ReadWriteTimeout=60000;req.Headers[header]=value;req.ContentLength=body.Length;
    try{
      using(var s=req.GetRequestStream())s.Write(body,0,body.Length);
      using(var res=req.GetResponse())using(var r=new StreamReader(res.GetResponseStream()))return r.ReadToEnd();
    }catch(WebException ex){
      var res=ex.Response as HttpWebResponse;
      throw new Exception(res==null?"Voice connection failed.":"Voice provider returned HTTP "+(int)res.StatusCode+". Check key, billing and quota.");
    }
  }
  public static string Transcribe(string provider,string key,byte[] wav){
    var json=new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue};
    string response;
    if(provider=="Gemini"){
      var body=new{contents=new object[]{new{role="user",parts=new object[]{
        new{text="Transcribe the spoken audio verbatim. Return only the transcript."},
        new{inlineData=new{mimeType="audio/wav",data=Convert.ToBase64String(wav)}}}}}};
      response=Post("https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent","x-goog-api-key",key,"application/json",Encoding.UTF8.GetBytes(json.Serialize(body)));
      var root=json.Deserialize<Dictionary<string,object>>(response);
      var candidates=(System.Collections.IList)root["candidates"];
      var content=(Dictionary<string,object>)((Dictionary<string,object>)candidates[0])["content"];
      var parts=(System.Collections.IList)content["parts"];var text=new StringBuilder();
      foreach(object p in parts){var part=(Dictionary<string,object>)p;if(part.ContainsKey("text")&&!part.ContainsKey("thought"))text.Append(part["text"]);}
      return text.ToString().Trim();
    }
    if(provider=="OpenRouter Free"){
      var body=new{model="openai/whisper-large-v3-turbo",input_audio=new{data=Convert.ToBase64String(wav),format="wav"}};
      response=Post("https://openrouter.ai/api/v1/audio/transcriptions","Authorization","Bearer "+key,"application/json",Encoding.UTF8.GetBytes(json.Serialize(body)));
    }else{
      string url=provider=="Groq"?"https://api.groq.com/openai/v1/audio/transcriptions":"https://api.openai.com/v1/audio/transcriptions";
      string model=provider=="Groq"?"whisper-large-v3-turbo":"whisper-1";
      string boundary="Lumen"+Guid.NewGuid().ToString("N");
      using(var ms=new MemoryStream()){
        Action<string> write=delegate(string s){byte[] b=Encoding.UTF8.GetBytes(s);ms.Write(b,0,b.Length);};
        write("--"+boundary+"\r\nContent-Disposition: form-data; name=\"model\"\r\n\r\n"+model+"\r\n");
        write("--"+boundary+"\r\nContent-Disposition: form-data; name=\"file\"; filename=\"voice.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
        ms.Write(wav,0,wav.Length);write("\r\n--"+boundary+"--\r\n");
        response=Post(url,"Authorization","Bearer "+key,"multipart/form-data; boundary="+boundary,ms.ToArray());
      }
    }
    var result=json.Deserialize<Dictionary<string,object>>(response);
    return Convert.ToString(result["text"]).Trim();
  }
}
