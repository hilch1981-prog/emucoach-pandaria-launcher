using System;
using System.IO;
using System.Runtime.CompilerServices;

// Streaming decoder for the two pinned archives only. The compressed header
// and every data chunk use lc=3, lp=0, pb=2. Unknown profiles fail closed.
// No executable, DLL, shell association or download is needed for this path.
sealed class MediaLzma {
  const int Window=1<<25;
  readonly byte[] history;
  readonly ushort[] probs=new ushort[8192];
  // 12 LZMA states, 4 position states, 8 literal contexts.
  const int Match=0,Rep=48,G0=60,G1=72,G2=84,Short=96,Slot=144,Special=400,
    Align=528,NormalLen=544,RepeatLen=866,Literal=1188;
  int state,a,b,c,d,pos,available,flushed;
  byte[] coded;
  int index,limit;
  uint range,code;
  readonly Action<byte[],int,int> output;

  internal static void Require(bool ok) {
    if(!ok)throw new InvalidDataException("압축 데이터의 구조나 검사값이 맞지 않습니다.");
  }
  internal static void Fill(Stream source,byte[] data,int start,int count){
    while(count>0){
      int n=source.Read(data,start,count);
      if(n<=0)throw new InvalidDataException("압축 데이터가 중간에 끝났습니다.");
      start+=n;count-=n;
    }
  }
  MediaLzma(int bytes,Action<byte[],int,int> write) {
    history=new byte[bytes];output=write;
  }
  void Reset() {
    state=0;a=b=c=d=1;
    for(int i=0;i<probs.Length;++i)probs[i]=1024;
  }
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  void Normalize(){
    if(range<(1u<<24)){
      if(index>=limit)Require(false);
      range<<=8;code=(code<<8)|coded[index++];
    }
  }
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  int Bit(int at) {
    int p=probs[at];
    uint cut=(range>>11)*(uint)p;
    int value;
    if(code<cut){
      value=0;range=cut;probs[at]=(ushort)(p+((2048-p)>>5));
    }else{
      value=1;range-=cut;code-=cut;probs[at]=(ushort)(p-(p>>5));
    }
    Normalize();
    return value;
  }
  int Tree(int start,int bits) {
    int n=1,stop=1<<bits;
    do{n=(n<<1)+Bit(start+n);}while(n<stop);
    return n-stop;
  }
  int Reverse(int start,int bits) {
    int n=1,value=0;
    for(int i=0;i<bits;i++){
      int v=Bit(start+n);
      n=n*2+v;value|=v<<i;
    }
    return value;
  }
  int Length(int start,int ps) {
    if(Bit(start)==0)return 2+Tree(start+2+(ps<<3),3);
    if(Bit(start+1)==0)return 10+Tree(start+34+(ps<<3),3);
    return 18+Tree(start+66,8);
  }
  int Distance(int length) {
    int slot=Tree(Slot+(Math.Min(3,length-2)<<6),6);
    if(slot<4)return slot+1;
    int bits=(slot>>1)-1,baseValue=(2+(slot&1))<<bits;
    if(slot<14)return 1+baseValue+Reverse(Special+baseValue-slot-1,bits);
    int high=0;
    for(int i=4;i<bits;i++){
      range>>=1;high<<=1;
      if(code>=range){code-=range;high++;}
      Normalize();
    }
    return 1+baseValue+(high<<4)+Reverse(Align,4);
  }
  void Flush(){
    if(flushed<pos)output(history,flushed,pos-flushed);
    if(pos==history.Length)pos=0;
    flushed=pos;
  }
  void Decode(byte[] input,int size,int bytes) {
    Require(size>=5&&input[0]==0);
    coded=input;index=5;limit=size;range=uint.MaxValue;
    code=((uint)input[1]<<24)|((uint)input[2]<<16)|((uint)input[3]<<8)|input[4];
    int mask=history.Length-1;
    while(bytes>0){
      int ps=pos&3,key=(state<<2)+ps;
      if(Bit(Match+key)==0){
        int prev=available==0?0:history[(pos-1)&mask];
        int start=Literal+(prev>>5)*768,n=1;
        if(state>=7){
          int pattern=history[(pos-a)&mask];
          while(n<256){
            int pick=(pattern>>7)&1;
            int v=Bit(start+256+(pick<<8)+n);
            n=(n<<1)+v;pattern<<=1;
            if(v!=pick)break;
          }
        }
        while(n<256)n=(n<<1)+Bit(start+n);
        history[pos++]=(byte)n;
        state=state<4?0:state<10?state-3:state-6;
        if(available<history.Length)available++;
        if(pos==history.Length)Flush();
        bytes--;continue;
      }

      int run=0;
      if(Bit(Rep+state)==0){
        run=Length(NormalLen,ps);
        d=c;c=b;b=a;a=Distance(run);
        state=state<7?7:10;
      }else{
        if(Bit(G0+state)==0){
          if(Bit(Short+key)==0)run=1;
        }else{
          int selected;
          if(Bit(G1+state)==0)selected=b;
          else{
            if(Bit(G2+state)==0)selected=c;
            else{selected=d;d=c;}
            c=b;
          }
          b=a;a=selected;
        }
        if(run==1)state=state<7?9:11;
        else{run=Length(RepeatLen,ps);state=state<7?8:11;}
      }
      Require(a>0&&a<=available&&run<=bytes);
      bytes-=run;
      if(available<history.Length)available=Math.Min(history.Length,available+run);
      int src=(pos-a)&mask,end=pos+run;
      if(end<=history.Length&&src+run<=history.Length){
        if(a==1){
          byte repeated=history[src];
          while(pos<end)history[pos++]=repeated;
        }else if(run>=32&&a>=run){
          Buffer.BlockCopy(history,src,history,pos,run);pos=end;
        }else{
          while(pos<end)history[pos++]=history[src++];
        }
        if(pos==history.Length)Flush();
      }else{
        while(run-->0){
          history[pos]=history[(pos-a)&mask];
          if(++pos==history.Length)Flush();
        }
      }
    }
    Require(index==limit&&code==0);
  }

  internal static byte[] Header(byte[] encoded,int size) {
    using(var dest=new MemoryStream(size)){
      var decoder=new MediaLzma(1<<20,dest.Write);
      decoder.Reset();decoder.Decode(encoded,encoded.Length,size);decoder.Flush();
      return dest.ToArray();
    }
  }
  static int Big16(Stream input){
    int hi=input.ReadByte(),lo=input.ReadByte();
    Require(hi>=0&&lo>=0);
    return (hi<<8)|lo;
  }
  internal static void Block(Stream input,long packed,long expanded,Action<byte[],int,int> write,WorkReport work) {
    var lz=new MediaLzma(Window,write);
    byte[] buf=new byte[65536];
    long end=checked(input.Position+packed);
    bool initialized=false;
    while(input.Position<end){
      work.Check();
      int flag=input.ReadByte();
      if(flag==0){
        Require(initialized&&expanded==0&&input.Position==end);
        lz.Flush();return;
      }
      Require(flag==1||flag==2||flag>=128);
      int bytes=1+Big16(input);
      if(flag>=128)bytes+=((flag&31)<<16);
      Require(bytes<=expanded);
      expanded-=bytes;
      if(flag==1||flag>=224){
        lz.Flush();lz.available=lz.pos=lz.flushed=0;
        initialized=false;
      }
      if(flag<128){
        while(bytes>0){
          int n=Math.Min(bytes,Window-lz.pos);
          Fill(input,lz.history,lz.pos,n);
          lz.pos+=n;lz.available=Math.Min(Window,lz.available+n);
          if(lz.pos==Window)lz.Flush();
          bytes-=n;
        }
      }else{
        int size=1+Big16(input);
        if(flag>=192){Require(input.ReadByte()==0x5d);initialized=true;}
        Require(initialized&&input.Position+size<end);
        if(flag>=160)lz.Reset();
        Fill(input,buf,0,size);lz.Decode(buf,size,bytes);
      }
      if(lz.pos-lz.flushed>=524288)lz.Flush();
    }
    Require(false);
  }
}

// BCJ x86 is a continuous filter on a solid block, not a per-file transform.
// Preserve the last partial instruction and the original LZMA history.
sealed class MediaBranch {
  readonly Action<byte[],int,int> write;
  readonly byte[] buf=new byte[(1<<20)+4];
  int tail,address,last=-5,flags;
  static readonly int[] Shift={0,1,2,2,3,3,3,3};
  internal MediaBranch(Action<byte[],int,int> sink){write=sink;}
  static bool Sign(int b){return b==0||b==255;}
  int Transform(int count){
    int i=0;
    while(i+4<count){
      if((buf[i]&254)!=232){i++;continue;}
      int here=address+i,step=here-last;
      last=here;
      flags=step>3?0:(flags<<(step-1))&7;
      if(!Sign(buf[i+4])||(flags!=0&&((flags&(flags-1))!=0||Sign(buf[i+4-Shift[flags]])))){
        flags=(flags<<1)|1;i++;continue;
      }
      uint source=BitConverter.ToUInt32(buf,i+1);
      uint target;
      for(;;){
        target=unchecked(source-(uint)(here+5));
        if(flags==0)break;
        int bit=24-8*Shift[flags];
        if(!Sign((byte)(target>>bit)))break;
        source=target^((1u<<(bit+8))-1u);
      }
      buf[i+1]=(byte)target;buf[i+2]=(byte)(target>>8);buf[i+3]=(byte)(target>>16);
      buf[i+4]=(byte)((target&0x1000000)!=0?255:0);
      i+=5;
    }
    return i;
  }
  internal void Write(byte[] source,int offset,int length){
    while(length>0){
      int n=Math.Min(length,buf.Length-tail);
      Buffer.BlockCopy(source,offset,buf,tail,n);
      offset+=n;length-=n;tail+=n;
      int done=Transform(tail);
      if(done>0){
        write(buf,0,done);address+=done;
        tail-=done;Buffer.BlockCopy(buf,done,buf,0,tail);
      }
    }
  }
  internal void Finish(){if(tail>0)write(buf,0,tail);tail=0;}
}
