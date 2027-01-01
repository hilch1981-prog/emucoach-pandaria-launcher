using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ChatOverlay {
    // Only the three known, unencrypted, zlib-compressed records for koKR
    // Fonts\2002.TTF in client 18414. Validate each record before decoding
    // and the final font before it reaches Windows. Never extract it to disk.
    internal sealed class GameChatFont : IDisposable {
        internal const string ClientVariable="EC81_LOUNGE_GAME";
        const string FontHash="248642F9AE0490F31C900E795949F6AE91F78C012617B433F1CCECE44B0B17CA";
        static void Require(bool ok){if(!ok)throw new InvalidDataException();}
        static int Word(byte[] a,int p){return BitConverter.ToInt32(a,p);}
        static void Fill(Stream s,byte[] dst,int start,int count){
            while(count>0){
                int n=s.Read(dst,start,count);
                if(n==0)throw new EndOfStreamException();
                start+=n;count-=n;
            }
        }
        static byte[] Record(string path,int offset,int length,string hash,int header,int size){
            var raw=new byte[length];
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                file.Position=offset;
                Fill(file,raw,0,length);
            }
            Require(ServerFiles.Hash(new MemoryStream(raw))==hash);
            const int sector=16384;
            var data=new byte[size];
            for(int i=0,pos=0;pos<size;i++,pos+=sector){
                int start=header+Word(raw,header+i*4),end=header+Word(raw,header+i*4+4);
                Require(raw[start]==2 && end>start+7 && end<=raw.Length);
                // Skip MPQ compression marker, zlib header and Adler trailer.
                using(var input=new MemoryStream(raw,start+3,end-start-7,false))
                using(var inflate=new DeflateStream(input,CompressionMode.Decompress)){
                    Fill(inflate,data,pos,Math.Min(sector,size-pos));
                    Require(inflate.ReadByte()==-1);
                }
            }
            return data;
        }
        static byte[] Patch(byte[] original,byte[] record,int outputSize){
            // Blizzard BSD0 patches use zero runs, then BSDIFF40 with 12-byte control triples.
            Require(Word(record,8)==original.Length && Word(record,12)==outputSize);
            int len=Word(record,68);
            Require(len>32 && len<3000000);
            var diff=new byte[len];
            int j=0;
            for(int p=72;p<record.Length;){
                int run=record[p++],n=(run&127)+1;
                if((run&128)!=0){Buffer.BlockCopy(record,p,diff,j,n);p+=n;}
                j+=n;
            }
            Require(j==len && Word(diff,24)==outputSize);
            int bound=32+Word(diff,8),delta=bound,extra=bound+Word(diff,16);
            int old=0,at=0;
            var result=new byte[outputSize];
            for(int p=32;p<bound;p+=12){
                int add=Word(diff,p),copy=Word(diff,p+4),move=Word(diff,p+8);
                for(int i=0;i<add;i++)
                    result[at++]=unchecked((byte)(diff[delta++]+original[old++]));
                Buffer.BlockCopy(diff,extra,result,at,copy);
                extra+=copy;at+=copy;
                old+=move<0?-(move&int.MaxValue):move;
            }
            Require(at==outputSize&&extra==diff.Length&&delta==bound+Word(diff,16));
            return result;
        }
        static byte[] ReadGameFont(string folder){
            var data=Path.Combine(folder,"Data");
            var v=Record(Path.Combine(data,"interface.MPQ"),232705732,714771,
                "92CE68185AF2519448EAE06AEA5EC4ACE22658B519520CB9D9950E0D7A7BB3AF",0,1988220);
            v=Patch(v,Record(Path.Combine(data,"wow-update-base-16016.MPQ"),343441754,14247,
                "E1729E4836A2B6C554ADB2F6B586FAA99B59CCC98AAA6E64FF8E16BF66E470AB",28,26624),1988220);
            v=Patch(v,Record(Path.Combine(data,"wow-update-base-17645.MPQ"),26026625,781764,
                "561664EE96245720CF7ED7694022256CB357E4FEA101300BEBFD58E3159DFDB7",28,1979935),2135984);
            Require(ServerFiles.Hash(new MemoryStream(v))==FontHash);
            return v;
        }

        // GDI+ renders the message history, GDI renders the native edit control.
        [DllImport("gdi32.dll")]
        static extern IntPtr AddFontMemResourceEx(IntPtr font,uint size,IntPtr reserved,out uint count);
        [DllImport("gdi32.dll")]
        static extern bool RemoveFontMemResourceEx(IntPtr handle);
        IntPtr memory,handle;
        PrivateFontCollection fonts;
        FontFamily family;
        internal static GameChatFont Load(string exe){
            var result=new GameChatFont();
            try{
                if(string.IsNullOrEmpty(exe)||exe.StartsWith(@"\\")||!Path.IsPathRooted(exe))return result;
                var bytes=ReadGameFont(Path.GetDirectoryName(exe));
                result.memory=Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes,0,result.memory,bytes.Length);
                uint count;
                result.handle=AddFontMemResourceEx(result.memory,(uint)bytes.Length,IntPtr.Zero,out count);
                Require(result.handle!=IntPtr.Zero&&count!=0);
                result.fonts=new PrivateFontCollection();
                result.fonts.AddMemoryFont(result.memory,bytes.Length);
                result.family=result.fonts.Families[0];
                Require(result.family.IsStyleAvailable(FontStyle.Regular));
            }catch(Exception){
                result.Dispose();
            }
            return result;
        }
        internal bool Loaded {get{return family!=null;}}
        internal Font Create(int pixels){
            return Loaded?new Font(family,pixels,FontStyle.Regular,GraphicsUnit.Pixel):
                new Font("Malgun Gothic",pixels,FontStyle.Bold,GraphicsUnit.Pixel);
        }
        public void Dispose(){
            if(family!=null){family.Dispose();family=null;}
            if(fonts!=null){fonts.Dispose();fonts=null;}
            if(handle!=IntPtr.Zero){RemoveFontMemResourceEx(handle);handle=IntPtr.Zero;}
            if(memory!=IntPtr.Zero){Marshal.FreeHGlobal(memory);memory=IntPtr.Zero;}
        }
    }
}
