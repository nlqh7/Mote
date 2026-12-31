using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// One producer (painted frames), one worker. No file, device or sample allocation on mouse input.
internal sealed class ActionAudio : IDisposable {
 internal struct State {
  public string Kind;
  public bool Held, Hit, Ginger, Effects, Purr, Pat;
 }
 readonly object gate=new object();
 readonly AutoResetEvent changed=new AutoResetEvent(false);
 readonly Queue<State> events=new Queue<State>();
 readonly Thread worker;
 State last;
 volatile bool closed;
 public int Errors,Starts;
 public ActionAudio(){
  worker=new Thread(Run){Name="Mote action sounds",IsBackground=true};
  worker.Start();
 }
 public void Frame(string kind,bool held,bool hit,bool ginger,bool effects,bool purr,bool pat){
  if(!effects&&!purr&&!pat){kind=null;held=hit=ginger=false;}
  if(last.Kind==kind&&last.Held==held&&last.Hit==hit&&last.Ginger==ginger&&last.Effects==effects&&last.Purr==purr&&last.Pat==pat)return;
  last=new State{Kind=kind,Held=held,Hit=hit,Ginger=ginger,Effects=effects,Purr=purr,Pat=pat};
  lock(gate){
   if(closed)return;
   if(kind==null||events.Count>=12)events.Clear();
   events.Enqueue(last);
   changed.Set();
  }
 }
 public void Stop(){Frame(null,false,false,false,false,false,false);}
 void Run(){
  Mixer mixer=null;
  while(!closed){
   changed.WaitOne();
   if(closed)break;
   try{
    if(mixer==null)mixer=new Mixer();
    Consume(mixer);
    if(!mixer.Active)continue;
    using(var sink=new WaveSink()){
     Starts++;
     short[] pcm=new short[441]; // 20 ms
     while(!closed){
      Consume(mixer);
      if(!mixer.Active){
       if(sink.Drained)break;
       sink.Wait();
       continue;
      }
      if(!sink.Ready){sink.Wait();continue;}
      mixer.Render(pcm);
      sink.Write(pcm);
     }
    }
   }catch(Exception){Errors++;mixer=null;Thread.Sleep(100);}
  }
 }
 void Consume(Mixer mixer){
  lock(gate){while(events.Count!=0)mixer.Update(events.Dequeue());}
 }
 public void Dispose(){
  lock(gate){if(closed)return;closed=true;changed.Set();}
  if(worker.Join(900))changed.Dispose();
 }

 internal sealed class Mixer {
  const int Hz=22050;
  readonly short[] pat=Clip("pat"),rub=Clip("rub"),drop=Clip("drop"),roll=Clip("roll"),fall=Clip("fall"),purr=Clip("purr");
  static short[] Clip(string name){
   byte[] b=MeowClips.Load(name);
   short[] data=new short[(b.Length-44)/2];
   Buffer.BlockCopy(b,44,data,0,data.Length*2);
   return data;
  }
  sealed class Voice {
   public short[] Data;
   public double Position,Rate,Gain,Target,Step;
   public int Limit;
   public bool Loop,IsPurr;
   public void Fade(double seconds){
    Target=0;Step=Gain/Math.Max(1,Hz*seconds);
    if(Gain==0)Data=null;
   }
   public double Read(){
    if(Data==null)return 0;
    if(Position<0){Position++;return 0;}
    if(Limit>0&&--Limit==0)Fade(1.6);
    if(Gain<Target)Gain=Math.Min(Target,Gain+Step);
    else if(Gain>Target)Gain=Math.Max(Target,Gain-Step);
    if(Gain<=0&&Target<=0){Data=null;return 0;}
    int i=(int)Position;
    int j=i+1<Data.Length?i+1:0;
    double v=(Data[i]+(Data[j]-Data[i])*(Position-i))*Gain;
    Position+=Rate;
    if(Position>=Data.Length){if(Loop)Position-=Data.Length;else Data=null;}
    return v;
   }
  }
  readonly List<Voice> voices=new List<Voice>(8);
  State prev;
  public bool Active{get{return voices.Count>0;}}
  public int Hits,Grabs,Drops,Falls,Rolls,Purrs,Sleeps;
  void Add(short[] data,double gain,double rate=1,double delay=0,double rise=0,int limit=0){
   if(voices.Count>=10)voices.RemoveAt(0);
   voices.Add(new Voice{Data=data,Rate=rate,Gain=rise>0?0:gain,Target=gain,
    Position=-delay*Hz,Step=rise>0?gain/(rise*Hz):0,Loop=rise>0,Limit=limit,IsPurr=data==purr});
  }
  public void Update(State s){
   if(!s.Effects&&!s.Purr&&!s.Pat){foreach(var v in voices)v.Fade(.025);prev=s;return;}
   bool enter=prev.Kind!=s.Kind;
   bool startPurr=enter||!prev.Purr;
   foreach(var v in voices){
    if(v.IsPurr?!s.Purr:v.Data==pat?!s.Pat:!s.Effects)v.Fade(.025);
    else if(enter&&v.Loop&&v.Target>0)v.Fade(v.IsPurr?(prev.Kind=="sleep"?.35:.60):.12);
    else if(enter&&v.Data==fall)v.Fade(.04);
    else if(!s.Held&&v.Data==rub)v.Fade(.05);
   }
   if(s.Pat&&s.Hit&&!prev.Hit&&!s.Held){
    Hits++;
    Add(pat,.156,s.Kind=="pawRight"?.91:1.04);
    if(s.Kind=="pawBoth")Add(pat,.125,.87,.046);
   }
   if(s.Effects){
    if(s.Held&&!prev.Held){Grabs++;Add(rub,.145);}
    if(!s.Held&&prev.Held&&s.Kind!="meow"&&s.Kind!="spinFall"){Drops++;Add(drop,.165,.94);}
    if(enter&&s.Kind=="spinFall"){Falls++;Add(fall,.225);}
    if((enter||!prev.Effects)&&s.Kind=="roll"){Rolls++;Add(roll,.093,1,0,.08);}
   }
   if(s.Purr&&startPurr){
    double rate=s.Ginger?.94:1;
    if(s.Kind=="purr360"){Purrs++;Add(purr,.235,rate,0,.35);}
    if(s.Kind=="sleep"){Sleeps++;Add(purr,.145,.84*rate,0,1.2,14*Hz);}
   }
   prev=s;
  }
  public void Render(short[] pcm){
   for(int i=0;i<pcm.Length;i++){
    double sample=0;
    for(int k=0;k<voices.Count;k++)sample+=voices[k].Read();
    pcm[i]=(short)Math.Max(-32767,Math.Min(32767,sample));
   }
   for(int k=voices.Count-1;k>=0;k--)if(voices[k].Data==null)voices.RemoveAt(k);
  }
 }

 // Default shared Windows output, three short reusable buffers. Closed promptly when silent.
 sealed class WaveSink : IDisposable {
  [StructLayout(LayoutKind.Sequential,Pack=2)]
  struct Format {public ushort tag,channels;public uint hz,bytes;public ushort align,bits,extra;}
  [StructLayout(LayoutKind.Sequential)]
  struct Header {public IntPtr data;public uint len,used;public IntPtr user;public uint flags,loops;public IntPtr next,reserved;}
  [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr h,uint device,ref Format fmt,IntPtr callback,IntPtr instance,uint flags);
  [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr header,int bytes);
  [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h,IntPtr header,int bytes);
  [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr header,int bytes);
  [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
  [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
  readonly AutoResetEvent done=new AutoResetEvent(false);
  readonly IntPtr[] headers=new IntPtr[3];
  readonly int size=Marshal.SizeOf(typeof(Header)),offset=(int)Marshal.OffsetOf(typeof(Header),"flags");
  int index,prepared;
  IntPtr handle;
  static void Check(uint result){if(result!=0)throw new IOException("Wave output "+result);}
  public WaveSink(){
   var fmt=new Format{tag=1,channels=1,hz=22050,bytes=44100,align=2,bits=16};
   try{
    Check(waveOutOpen(out handle,uint.MaxValue,ref fmt,done.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,0x50000));
    for(int i=0;i<headers.Length;i++){
     IntPtr p=headers[i]=Marshal.AllocHGlobal(size+882);
     Marshal.StructureToPtr(new Header{data=IntPtr.Add(p,size),len=882},p,false);
     Check(waveOutPrepareHeader(handle,p,size));prepared++;
    }
   }catch{Dispose();throw;}
  }
  bool InQueue(IntPtr p){return (Marshal.ReadInt32(p,offset)&16)!=0;}
  public bool Ready{get{return !InQueue(headers[index]);}}
  public bool Drained{get{foreach(var p in headers)if(InQueue(p))return false;return true;}}
  public void Wait(){if(!done.WaitOne(400)&&!Drained)throw new IOException("Wave output stalled");}
  public void Write(short[] pcm){
   IntPtr p=headers[index];
   Marshal.Copy(pcm,0,IntPtr.Add(p,size),pcm.Length);
   Check(waveOutWrite(handle,p,size));index=(index+1)%headers.Length;
  }
  public void Dispose(){
   if(handle!=IntPtr.Zero)waveOutReset(handle);
   for(int i=0;i<headers.Length;i++){
    if(headers[i]==IntPtr.Zero)continue;
    if(i<prepared&&waveOutUnprepareHeader(handle,headers[i],size)!=0)continue;
    Marshal.FreeHGlobal(headers[i]);
   }
   if(handle!=IntPtr.Zero)waveOutClose(handle);
   done.Dispose();
  }
 }
}
