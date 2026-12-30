using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// 런처와 패치 프로그램이 같은 파일명, 같은 설정 저장 규칙을 사용한다.
static class ServerFiles {
  internal static bool IsStageName(string stage){return System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(stage),@"^\.(?:pandaria-|p)[a-f0-9]{12}\z");}
  internal const string World = "worldserver_patched.exe";
  internal const string PatchedHash = "C20B0AD6FCF63C1A05463C241F000FDBF89333BAF7CCF0E5E5CDC60F7E5C59B8";
  internal const string BeforeShutdownFix = "C612BE03BB88C64FCADAEA55A727291E6B66BEC571BE0C6BD528DDAD02C54FF4";
  const string OriginalHash = "81DC10ED6247F591991001829BFE3CCD238077209D7AD6E9AA7762D655B61627";
  internal const string AuthHash = "8509914A32AF069542E7C766B7789007D73F88B373472DF205F969888F75C70C";
  internal static void RequireBase(string root,bool original) {
    var rep=Path.Combine(root,"Repack");
    string auth=Path.Combine(rep,"authserver.exe"),stock=Path.Combine(rep,"worldserver.exe");
    if(!File.Exists(auth)||Hash(auth)!=AuthHash)throw new InvalidDataException("대상 서버가 EmuCoach Premium 8.1 배포본과 다릅니다. 폴더를 다시 선택하세요.");
    if(original&&(!File.Exists(stock)||Hash(stock)!=OriginalHash))throw new InvalidDataException("8.1 원본 서버의 확인값이 달라 설치를 중단합니다. 기존 실행 파일을 유지했습니다.");
  }
  internal static bool SamePath(string a, string b) {
    return !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
      string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
  }
  internal static string Hash(Stream stream) {
    using (var sha = new SHA256Cng()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
  }
  internal static string Hash(string f) {
    using (var stream = File.OpenRead(f)) return Hash(stream);
  }
  internal static string CheckWorld(string repack) {
    string path = Path.Combine(repack, World);
    if (!File.Exists(path)) return @"Repack\" + World + " 파일이 없습니다.";
    try {
      string hash = Hash(path);
      if (hash == BeforeShutdownFix) return "종료 충돌 수정 전 월드 파일입니다. 8.1 종료 수정본을 설치하세요.";
      if (hash != PatchedHash) return World + " 확인값이 다릅니다. 8.1 종료 수정본을 확인하세요.";
    } catch (Exception x) { return World + " 확인 실패 · " + x.Message; }
    return null;
  }
  // 기존 지도의 두 가지 알려진 8.1 파일만 이름과 전체 SHA-256으로 구분한다.
  internal static bool KnownMapBuild(string f, string sha) {
    string name = Path.GetFileName(f);
    return (name.Equals(World, StringComparison.OrdinalIgnoreCase) && sha == PatchedHash) ||
           (name.Equals("worldserver.exe", StringComparison.OrdinalIgnoreCase) && sha == OriginalHash);
  }

  internal static Dictionary<string, string> Settings(string path) {
    var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var line in File.ReadAllLines(path, Encoding.UTF8)) {
      var s = line.TrimStart();
      if (s.Length == 0 || s[0] == '#' || s[0] == ';') continue;
      int pos = s.IndexOf('=');
      if (pos < 1) continue;
      var value = s.Substring(pos + 1).Trim();
      if (value.StartsWith("\"")) {
        int end = value.IndexOf('"', 1);
        if (end > 0) value = value.Substring(1, end - 1);
      } else if (s.IndexOf('#', pos) > 0 && path.EndsWith(".conf", StringComparison.OrdinalIgnoreCase))
        value = s.Substring(pos + 1, s.IndexOf('#', pos) - pos - 1).Trim();
      dict[s.Substring(0, pos).Trim()] = value;
    }
    return dict;
  }
  internal static string Value(Dictionary<string, string> dict, string name, string otherwise) {
    string s;
    return dict.TryGetValue(name, out s) ? s : otherwise;
  }
  // client가 null이면 기존 경로를 보존한다. 배경, 주석, 다른 버전의 항목도 보존한다.
  internal static void SaveIni(string ini, string client) {
    bool exists = File.Exists(ini);
    var lines = exists ? File.ReadAllLines(ini, new UTF8Encoding(false, true)).ToList() : new List<string>();
    var output = new List<string>();
    bool serverSeen = false, clientSeen = false;
    foreach (var line in lines) {
      int eq = line.IndexOf('=');
      string key = eq > 0 ? line.Substring(0, eq).Trim() : "";
      if (key.Equals("server", StringComparison.OrdinalIgnoreCase)) {
        if (!serverSeen) output.Add("server=" + World);
        serverSeen = true;
      } else if (key.Equals("client", StringComparison.OrdinalIgnoreCase) && client != null) {
        if (!clientSeen) output.Add("client=" + client);
        clientSeen = true;
      } else output.Add(line);
    }
    if (!serverSeen) output.Add("server=" + World);
    if (!clientSeen && client != null) output.Add("client=" + client);
    if (exists && lines.SequenceEqual(output)) return;
    string temp = ini + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try {
      File.WriteAllLines(temp, output.ToArray(), new UTF8Encoding(false));
      if (exists) File.Replace(temp, ini, null);
      else File.Move(temp, ini);
    } finally { if (File.Exists(temp)) File.Delete(temp); }
  }
}
