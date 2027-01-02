// 통합 패치 빌드 도구. 1_빌드.bat이 이 파일을 먼저 컴파일한 뒤 실행한다.
// 한글 자료, 설치 도구와 런처를 하나의 실행 파일에 넣는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

static class Build {
  const string LauncherName = "판다리아 통합 런처.exe";
  static readonly string Out = "build_" + Guid.NewGuid().ToString("N").Substring(0, 12);
  static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
  static string csc;

  static byte[] Strip(byte[] b) { return b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? b.Skip(3).ToArray() : b; }

  // 글자가 깨진 파일(UTF-8이 아닌 파일)은 넣지 않고 멈춘다.
  static byte[] Text(string f, bool keepBom) {
    if (!File.Exists(f)) throw new Exception("파일이 없습니다: " + f);
    var b = File.ReadAllBytes(f);
    try { Utf8.GetString(b); } catch (DecoderFallbackException) { throw new Exception("UTF-8이 아닌 파일입니다. UTF-8로 다시 저장하세요: " + f); }
    return keepBom ? b : Strip(b);
  }

  static void Gz(string name, byte[] data) {
    using (var o = File.Create(Path.Combine(Out, "res", name + ".gz"))) using (var g = new GZipStream(o, CompressionMode.Compress)) g.Write(data, 0, data.Length);
  }

  static void Compile(string output, string icon, IEnumerable<string> resources, params string[] sources) {
    var a = new List<string> { "-nologo", "-codepage:65001", "-optimize+", "-langversion:5", "-target:winexe", "-define:REL", "-win32icon:" + icon, "-out:" + output };
    a.Add("-platform:x64");
    foreach (var r in new[] { "System.dll", "System.Core.dll", "System.Runtime.Serialization.dll", "System.Security.dll", "System.Web.Extensions.dll", "System.Xml.dll", "System.Drawing.dll", "System.Windows.Forms.dll", "System.IO.Compression.dll", "System.IO.Compression.FileSystem.dll" }) a.Add("-r:" + r);
    a.AddRange(resources.Select(x => "-resource:" + x)); a.AddRange(sources);
    var rsp = Path.Combine(Out, "args.rsp"); File.WriteAllLines(rsp, a.Select(x => "\"" + x.Replace('/', Path.DirectorySeparatorChar) + "\"").ToArray(), new UTF8Encoding(false));
    var p = Process.Start(new ProcessStartInfo(csc, "-noconfig @" + rsp) { UseShellExecute = false }); p.WaitForExit();
    if (p.ExitCode != 0) throw new Exception("컴파일 실패: " + string.Join(", ", sources) + "\n위의 error CS 줄을 복사해서 ChatGPT에 붙여 넣으세요.");
  }

  // Reject a missing or wrongly named embedded image before replacing a working build.
  static void VerifyArtwork(string program) {
    var assembly = System.Reflection.Assembly.ReflectionOnlyLoad(File.ReadAllBytes(program));
    foreach (var name in new[] { "dungeon.png", "raid.png", "brand-ko.png", "chat-art.png" }) {
      using (var embedded = assembly.GetManifestResourceStream(name))
      using (var source = File.OpenRead(Path.Combine("launcher", name)))
      using (var hash = SHA256.Create()) {
        if (embedded == null || embedded.Length < 8 || embedded.Length != source.Length ||
            !hash.ComputeHash(embedded).SequenceEqual(hash.ComputeHash(source)))
          throw new InvalidDataException("런처 이미지 누락 또는 불일치  " + name);
      }
    }
  }

  static int Main(string[] arg) {
    try {
      csc = arg[0];
      if (!File.Exists("launcher/Launcher.cs") || !File.Exists("patch/Patch.cs") || Directory.Exists(Out))
        throw new Exception("소스 폴더 및 빌드 경로를 확인하세요.");
      Directory.CreateDirectory(Path.Combine(Out, "res"));
      Console.WriteLine("1/3 한글 패치와 애드온을 준비합니다.");
      foreach (var f in Directory.GetFiles("sql", "*.sql")) Gz(Path.GetFileNameWithoutExtension(f), Text(f, false));
      Gz("my", Text("내수정.sql", false));
      foreach (var n in new[] { "worldserver", "authserver" }) Gz(n, Text("conf/" + n + ".conf", true));
      Gz("area", File.ReadAllBytes("dbc/AreaTable.dbc")); Gz("family", File.ReadAllBytes("dbc/CreatureFamily.dbc"));

      // addons 폴더에 있는 파일은 모두 들어간다. 새 파일을 만들면 그 애드온의 .toc에도 적어야 한다.
      var list = new List<string>(); int k = 0;
      foreach (var f in Directory.GetFiles("addons", "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal)) {
        var e = Path.GetExtension(f).ToLower(); if (e == ".lua" || e == ".toc" || e == ".xml") Text(f, true);
        var rel = f.Substring("addons".Length + 1).Replace('\\', '/');
        // Preserve installed addon identity, saved variables and the signed 8.1 update channel.
        const string source="GMminibar-EmuCoach/";
        if(rel.StartsWith(source,StringComparison.Ordinal)){
          rel="GMminibar-LoA/"+rel.Substring(source.Length);
          if(rel=="GMminibar-LoA/GMminibar-EmuCoach.toc")rel="GMminibar-LoA/GMminibar-LoA.toc";
        }
        list.Add("A/" + rel + "|f" + k); Gz("f" + k++, File.ReadAllBytes(f));
      }
      Gz("list", new UTF8Encoding(false).GetBytes(string.Join("\n", list.ToArray())));

      Console.WriteLine("2/3 통합 런처를 컴파일합니다.");
      var assets = Directory.GetFiles(Out + "/res","*.gz").Select(x => x + "," + Path.GetFileName(x))
        .Concat(new[]{"launcher/chat-art.png,chat-art.png","launcher/dungeon.png,dungeon.png","launcher/raid.png,raid.png","launcher/brand-ko.png,brand-ko.png","launcher/names.txt,names.txt","setup/koKR.list,koKR.list","setup/Client18414.list,Client18414.list","setup/World81.tsv,World81.tsv","setup/Shutdown81.r1,Shutdown81.r1","publisher/public.xml,E81.pub"});
      var files = new[]{"launcher","setup","patch"}.SelectMany(d => Directory.GetFiles(d,"*.cs")).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
      // Only the public Firebase web client configuration is embedded in official builds.
      var lounge=Environment.GetEnvironmentVariable("EC81_LOUNGE_CONFIG");
      if(!String.IsNullOrEmpty(lounge)){
        var data=File.ReadAllBytes(lounge);
        using(var hash=SHA256.Create())
          if(BitConverter.ToString(hash.ComputeHash(data)).Replace("-","")!="354DD9B2772B00D7A670EFC57F8FFFEC958849626EB495A620E88FB58E37BEFF")
            throw new InvalidDataException("통합 채팅 공개 설정 파일이 일치하지 않습니다.");
        File.WriteAllBytes(Path.Combine(Out,"lounge.json"),data);
        assets=assets.Concat(new[]{Out+"/lounge.json,lounge.json"});
      }
      Compile(Out + "/launcher.exe","launcher/app.ico",assets,files);
      VerifyArtwork(Out + "/launcher.exe");
      Console.WriteLine("3/3 결과와 SHA-256을 저장합니다.");
      Directory.CreateDirectory("완성");
      var launcher = Path.Combine("완성", LauncherName);
      File.Copy(Out + "/launcher.exe", launcher, true);
      string h = "";
      foreach (var f in new[] { launcher })
        using (var s = SHA256.Create()) h += BitConverter.ToString(s.ComputeHash(File.ReadAllBytes(f))).Replace("-", "").ToLower() + "  " + Path.GetFileName(f) + "\r\n";
      File.WriteAllText(Path.Combine("완성", "확인값.txt"), "SHA-256\r\n" + h, new UTF8Encoding(true)); Directory.Delete(Out, true);
      Console.WriteLine("\n[완성] 폴더에서 판다리아 통합 런처.exe를 확인하세요."); return 0;
    } catch (Exception e) { Console.WriteLine("\n실패했습니다.\n" + e.Message); return 1; }
  }
}
