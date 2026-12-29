using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// Deliberately not a general-purpose archive reader. Package.Open must hold the
// SHA-256 verified source open throughout. Reject anything outside the exact
// 8.1 layouts (one BCJ block, or three solid LZMA2 blocks and one BCJ block).
// Format reference: https://github.com/ip7z/7zip/blob/main/DOC/7zFormat.txt
sealed partial class ServerArchive {
  sealed class Entry {
    internal string Relative;
    internal bool Directory;
    internal DateTime Modified;
    internal long Size;
    internal uint Crc;
  }
  sealed class Block {
    internal long Packed,Size;
    internal int Count;
    internal bool Branch;
  }
  readonly List<Entry> entries=new List<Entry>();
  readonly List<Block> blocks=new List<Block>();
  readonly Package package;
  readonly FileStream source;
  readonly long total;

  static void Need(bool ok){MediaLzma.Require(ok);}
  static byte[] Read(Stream input,int size) {
    var result=new byte[size];
    MediaLzma.Fill(input,result,0,size);
    return result;
  }
  static readonly uint[] Table=MakeTable();
  static uint[] MakeTable(){
    var t=new uint[1024];
    for(uint i=0;i<256;i++){
      uint c=i;
      for(int j=0;j<4;j++){
        for(int k=0;k<8;k++)c=(c&1)==0?c>>1:(c>>1)^0xedb88320U;
        t[i+256*j]=c;
      }
    }
    return t;
  }
  static uint Crc(uint c,byte[] b,int offset,int count){
    int end=offset+count;
    var t=Table;
    while(offset+4<=end){
      c^=(uint)(b[offset]|(b[offset+1]<<8)|(b[offset+2]<<16)|(b[offset+3]<<24));
      c=t[768+(c&255)]^t[512+((c>>8)&255)]^t[256+((c>>16)&255)]^t[c>>24];
      offset+=4;
    }
    while(offset<end)c=t[(c^b[offset++])&255]^(c>>8);
    return c;
  }
  static void Checked(byte[] b,uint crc){Need(~Crc(uint.MaxValue,b,0,b.Length)==crc);}
  sealed class Header : BinaryReader {
    internal Header(byte[] data):base(new MemoryStream(data,false)){}
    internal void Expect(params byte[] bytes){foreach(byte b in bytes)Need(ReadByte()==b);}
    internal long Number(){
      int first=ReadByte(),mask=128;
      long n=0;
      for(int i=0;i<=5;i++,mask>>=1){
        if((first&mask)==0)return n|((long)(first&(mask-1))<<(8*i));
        n|=(long)ReadByte()<<(8*i);
      }
      throw new InvalidDataException("압축 정보가 허용 범위를 벗어났습니다.");
    }
    internal void End(){Need(BaseStream.Position==BaseStream.Length);}
  }
  byte[] GetHeader(out long payload) {
    source.Position=0;
    var signature=Read(source,32);
    Checked(signature.Skip(12).ToArray(),BitConverter.ToUInt32(signature,8));
    using(var r=new Header(signature))r.Expect(0x37,0x7a,0xbc,0xaf,0x27,0x1c,0,4);
    payload=BitConverter.ToInt64(signature,12);
    long n=BitConverter.ToInt64(signature,20);
    Need(n>0&&n<=512&&payload==source.Length-32-n);
    source.Position=32+payload;
    var bytes=Read(source,(int)n);
    Checked(bytes,BitConverter.ToUInt32(signature,28));
    if(package==Package.World)return bytes;
    using(var r=new Header(bytes)){
      r.Expect(0x17,6);
      long at=r.Number();
      r.Expect(1,9);
      long packed=r.Number();
      Need(at+packed==payload&&packed>0&&packed<=1<<20);
      r.Expect(0,7,11,1,0,1,0x23,3,1,1,5,0x5d,0,0,16,0,12);
      long size=r.Number();Need(size>0&&size<=8<<20);
      r.Expect(10,1);
      uint crc=r.ReadUInt32();
      r.Expect(0,0);r.End();
      payload=at;
      source.Position=32+at;
      byte[] plain=MediaLzma.Header(Read(source,(int)packed),(int)size);
      Checked(plain,crc);return plain;
    }
  }
  Entry[] Streams(Header r,long payload) {
    r.Expect(1,4,6,0);
    int n=package==Package.World?1:4;
    Need(r.Number()==n);
    r.Expect(9);
    for(int i=0;i<n;i++)blocks.Add(new Block{Packed=r.Number(),Branch=i==n-1,Count=1});
    Need(blocks.All(x=>x.Packed>0)&&blocks.Sum(x=>x.Packed)==payload);
    r.Expect(0,7,11,(byte)n,0);
    foreach(var b in blocks){
      r.Expect((byte)(b.Branch?2:1),0x21,0x21,1,0x1a);
      if(b.Branch)r.Expect(4,3,3,1,3,1,0);
    }
    r.Expect(12);
    foreach(var b in blocks){
      b.Size=r.Number();
      if(b.Branch)Need(b.Size==r.Number());
    }
    Need(blocks.Sum(x=>x.Size)==total);
    r.Expect(0,8);
    if(n>1){
      r.Expect(13);
      foreach(var b in blocks){
        long count=r.Number();Need(count>=1&&count<=40000);b.Count=(int)count;
      }
      r.Expect(9);
    }
    var data=new List<Entry>();
    foreach(var b in blocks){
      long remaining=b.Size;
      for(int i=1;i<=b.Count;i++){
        long size=i==b.Count?remaining:r.Number();
        Need(size>0&&size<=remaining);
        data.Add(new Entry{Size=size});remaining-=size;
      }
    }
    r.Expect(10,1);
    foreach(var file in data)file.Crc=r.ReadUInt32();
    r.Expect(0,0,5);
    return data.ToArray();
  }
  static bool Marked(byte[] bits,int pos){return (bits[pos/8]&(128>>(pos&7)))!=0;}
  static void ValidName(string relative,Package pkg) {
    Need(!string.IsNullOrEmpty(relative)&&relative.Length<=134&&!Path.IsPathRooted(relative));
    if(pkg==Package.World)Need(relative==ServerFiles.World);
    else Need(relative=="MOPPREMIUM"||relative.StartsWith("MOPPREMIUM\\",StringComparison.Ordinal));
    foreach(string part in relative.Split('\\'))
      Need(part!=""&&!part.EndsWith(".")&&!part.EndsWith(" ")&&part.IndexOfAny(Path.GetInvalidFileNameChars())<0);
  }
  void Names(Header r,Entry[] streams) {
    int count=package==Package.World?1:39717;
    Need(r.Number()==count);
    var fields=new Dictionary<int,byte[]>();
    for(int id=r.ReadByte();id!=0;id=r.ReadByte()){
      long len=r.Number();Need(len<=r.BaseStream.Length-r.BaseStream.Position);
      if(id==25){r.BaseStream.Position+=len;continue;}
      Need((id==14||id==15||id==17||id==20||id==21)&&!fields.ContainsKey(id));
      fields.Add(id,r.ReadBytes((int)len));
    }
    r.Expect(0);r.End();
    int blanks=count-streams.Length;
    Need(blanks>=0&&fields.ContainsKey(17)&&fields.ContainsKey(20)&&fields.ContainsKey(21));
    if(blanks>0)Need(fields.ContainsKey(14)&&fields.ContainsKey(15)&&fields[14].Length==(count+7)/8&&fields[15].Length==(blanks+7)/8);
    Need(fields[17].Length>=3&&fields[17][0]==0);
    var names=new UnicodeEncoding(false,false,true).GetString(fields[17],1,fields[17].Length-1).Split('\0');
    Need(names.Length==count+1&&names[count]=="");
    int empty=0,data=0;
    var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    using(var time=new Header(fields[20]))using(var attr=new Header(fields[21])){
      time.Expect(1,0);attr.Expect(1,0);
      for(int i=0;i<count;i++){
        bool blank=blanks>0&&Marked(fields[14],i);
        Need(blank?empty<blanks:data<streams.Length);
        var file=blank?new Entry{Directory=!Marked(fields[15],empty++)}:streams[data++];
        file.Relative=names[i].Replace('/','\\');
        ValidName(file.Relative,package);Need(unique.Add(file.Relative));
        file.Modified=DateTime.FromFileTimeUtc(time.ReadInt64());
        var flags=(FileAttributes)attr.ReadUInt32();
        Need((flags&FileAttributes.ReparsePoint)==0&&file.Directory==((flags&FileAttributes.Directory)!=0));
        entries.Add(file);
      }
      time.End();attr.End();
    }
    Need(empty==blanks&&data==streams.Length);
  }
  // The same read-only handle remains open from the initial SHA check to the last block.
  ServerArchive(Package pkg,FileStream verified){
    Need(pkg==Package.World||pkg==Package.Server);
    package=pkg;source=verified;total=pkg==Package.World?38254080L:Package.ServerExpanded;
    long payload;
    var raw=GetHeader(out payload);
    using(var header=new Header(raw)){
      var data=Streams(header,payload);
      Names(header,data);
    }
  }
}
