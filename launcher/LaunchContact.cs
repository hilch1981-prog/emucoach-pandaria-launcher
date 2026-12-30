using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

static partial class TcpOwners {
  static int ReadPort(IntPtr rows,int at){
    return (Marshal.ReadByte(rows,at)<<8)|Marshal.ReadByte(rows,at+1);
  }
  // Only the exact two loopback addresses (including v4-mapped v6).
  static int Loopback(IntPtr rows,int at,bool v6){
    if(v6){
      for(int j=0;j<10;j++)if(Marshal.ReadByte(rows,at+j)!=0)return 0;
      int marker=ReadPort(rows,at+10);
      if(marker==0)return Marshal.ReadInt32(rows,at+12)==0x01000000?2:0;
      if(marker!=65535)return 0;
      at+=12;
    }
    return Marshal.ReadInt32(rows,at)==0x0100007f?1:0;
  }
  // An established socket owned by the launched process AND the reverse
  // socket owned by the expected service. A listener or another player's
  // successful login alone can never set a flag. No endpoint is persisted.
  internal static int GameContact(int game,int auth,int loginPort,int world,int worldPort){
    var outbound=new HashSet<long>();
    var inbound=new HashSet<long>();
    if(game<=0||auth<=0||world<=0||loginPort==worldPort)return 0;
    foreach(int family in new[]{2,23}){
      int size=0;
      for(int pass=0;;pass++){
        if(size<0||size>16777216)throw new InvalidDataException();
        int capacity=size;
        var rows=size==0?IntPtr.Zero:Marshal.AllocHGlobal(size);
        try{
          uint code=GetExtendedTcpTable(rows,ref size,false,family,4,0); // TCP_TABLE_OWNER_PID_CONNECTIONS
          if(code==122&&pass<4)continue;
          if(family==23&&code==50)break;
          if(code!=0)throw new Win32Exception((int)code);
          if(capacity<4)throw new InvalidDataException();
          bool v6=family==23;
          int len=v6?56:24,count=Marshal.ReadInt32(rows);
          if(count<0||count>(capacity-4)/len)throw new InvalidDataException();
          for(int i=0;i<count;i++){
            int at=4+i*len,owner=Marshal.ReadInt32(rows,at+len-4);
            if(owner!=game&&owner!=auth&&owner!=world)continue;
            if(Marshal.ReadInt32(rows,at+(v6?48:0))!=5)continue; // ESTABLISHED
            int local=ReadPort(rows,at+(v6?20:8)),remote=ReadPort(rows,at+(v6?44:16));
            bool fromGame=owner==game&&(remote==loginPort||remote==worldPort);
            bool toGame=owner==auth&&local==loginPort||owner==world&&local==worldPort;
            if(!fromGame&&!toGame)continue;
            int address=Loopback(rows,at+(v6?0:4),v6),peer=Loopback(rows,at+(v6?24:12),v6);
            if(address==0||address!=peer)continue;
            long familyKey=(long)address<<32;
            if(fromGame)outbound.Add(familyKey|((long)local<<16)|(uint)remote);
            if(toGame)inbound.Add(familyKey|((long)remote<<16)|(uint)local);
          }
          break;
        }finally{if(rows!=IntPtr.Zero)Marshal.FreeHGlobal(rows);}
      }
    }
    int result=0;
    foreach(long key in outbound)if(inbound.Contains(key))result|=(key&65535)==loginPort?1:2;
    return result;
  }
  internal static string AtCheck(int game,Service login,Service world){
    const string label="점검 시점의 로컬 통신  ·  ";
    if(game<=0||!login.Ready||!world.Ready)return null;
    try{
      int flags=GameContact(game,login.Pid,login.Port,world.Pid,world.Port);
      if(flags==0)return label+"현재 연결 미확인";
      return label+((flags&1)!=0?"로그인 연결 확인":"로그인 미확인")+" · "+((flags&2)!=0?"월드 연결 확인":"월드 미확인")+"  (인증과 별개)";
    }catch{return label+"측정 불가";}
  }
}
