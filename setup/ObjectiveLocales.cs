using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Keep a first install or a base translation repair from recreating the rows
// handled by ko 2.4.2 / 0001. Never replay that DB fix after its receipt.
// Only the two known 8.1 legacy scripts are interpreted. Future releases can
// provide changed objective text without being rewritten by an old rule.
partial class Core {
  const string More81="67D83C42C03735DEFD2682AA9EB41FD10A83CC011B898E8AE6C9296BC7041FC3";
  const string Text81="45D5D62DA8BA8E36FEFB3834FA4AA502D41272214D99B1A50F7AF4DAD77B0365";

  // 90 disabled quest objectives and 3 absent objects, with exact 8.1 identities.
  // Keep the four stock rows and any saved player edits in this set too.
  const string ProtectedObjectiveIds=@"SELECT id FROM world.quest_objective
    WHERE (id,questId,type,objectId,`index`,amount,flags) IN (
    (251679,25446,0,40218,0,12,0),(252153,25480,0,40387,0,1,0),(252182,25393,0,39901,0,1,0),(252418,25283,0,1268,0,1,0),
         (252419,25283,0,7955,1,1,0),(252420,25283,0,6119,2,1,0),(252581,10097,0,18956,1,1,0),(252924,287,10,0,1,0,0),
         (252929,25461,0,40257,0,5,0),(252930,25461,0,40260,1,5,0),(252943,25443,2,202765,0,1,0),(252944,25443,2,202764,1,
         1,0),(252945,25443,2,202763,2,1,0),(254514,924,2,3525,0,1,0),(254951,13190,0,31105,0,1,0),(255253,25285,0,39683,0,
         1,0),(255463,25445,0,40428,0,1,0),(255884,28754,0,49809,0,1,0),(256407,25444,0,40188,0,5,0),(256487,25498,0,40430,
         0,1,0),(256899,27498,0,46000,0,1,0),(257173,9525,0,17296,0,1,0),(257334,9524,0,17290,0,1,0),(258724,10284,0,20156,
         0,1,0),(260061,8167,0,15005,0,1,0),(260062,8167,0,15004,1,1,0),(260063,8167,0,15002,2,1,0),(260064,8167,0,15003,3,
         1,0),(260206,8166,0,15005,0,1,0),(260207,8166,0,15004,1,1,0),(260208,8166,0,15002,2,1,0),(260209,8166,0,15003,3,1,
         0),(260311,8168,0,15005,0,1,0),(260312,8168,0,15004,1,1,0),(260313,8168,0,15002,2,1,0),(260314,8168,0,15003,3,1,
         0),(260335,8171,0,15005,0,1,0),(260336,8171,0,15004,1,1,0),(260337,8171,0,15002,2,1,0),(260338,8171,0,15001,3,1,
         0),(260402,8170,0,15005,0,1,0),(260403,8170,0,15004,1,1,0),(260404,8170,0,15002,2,1,0),(260405,8170,0,15001,3,1,
         0),(260439,25212,0,39420,0,3,0),(260468,8169,0,15005,0,1,0),(260469,8169,0,15004,1,1,0),(260470,8169,0,15002,2,1,
         0),(260471,8169,0,15001,3,1,0),(261812,10872,0,22112,0,1,0),(263144,12602,0,28248,0,1,0),(263155,12601,0,28248,0,
         1,0),(264008,29773,0,55545,0,1,0),(264424,13109,0,28587,0,1,0),(264639,13096,0,29306,0,1,0),(264829,25229,0,39623,
         0,5,0),(264830,25229,0,39466,1,5,0),(265012,26104,0,42116,0,5,0),(265046,25199,0,39355,0,1,0),(265047,25199,0,
         39356,1,1,0),(265048,25199,0,39362,2,1,0),(265049,25199,0,39361,3,1,0),(265406,25295,0,39703,0,3,0),(265504,25289,
         0,39691,0,3,0),(265505,25289,0,39692,1,3,0),(265506,25289,0,39695,2,3,0),(265507,25632,0,40877,0,10,0),(265617,
         25738,0,41183,0,1,0),(265997,25455,0,40133,0,1,0),(266052,26123,0,42116,0,5,0),(266593,25634,0,40963,0,1,0),
         (266594,25634,0,40964,1,1,0),(266595,25634,0,40965,2,1,0),(267163,25961,2,203210,0,1,0),(267164,25961,2,203212,1,
         1,0),(267165,25961,2,203213,2,1,0),(267166,25961,2,203211,3,1,0),(267200,25750,2,203210,0,1,0),(267201,25750,2,
         203212,1,1,0),(267202,25750,2,203213,2,1,0),(267203,25750,2,203211,3,1,0),(267651,25474,0,40855,0,15,0),(267730,
         30934,2,211679,0,1,0),(268034,30974,2,212375,0,8,0),(270013,32268,0,69560,0,1,0),(270021,32268,0,69605,1,1,0),
         (270022,32268,0,69607,2,1,0),(270174,32628,0,69560,0,1,0),(270175,32628,0,69605,1,1,0),(270176,32628,0,69607,2,1,
         0),(270224,32262,0,70217,0,5,0),(270225,32636,0,70220,0,5,0),(272423,30759,2,223458,0,1,0)
  )
    AND questId IN (SELECT id FROM world.quest_template)
    AND ((id IN (251679,252153,252182,252418,252419,252420,252581,252924,252929,252930,252943,252944,252945,254514,254951,
         255253,255463,255884,256407,256487,256899,257173,257334,258724,260061,260062,260063,260064,260206,260207,260208,
         260209,260311,260312,260313,260314,260335,260336,260337,260338,260402,260403,260404,260405,260439,260468,260469,
         260470,260471,261812,263144,263155,264008,264424,264639,264829,264830,265012,265046,265047,265048,265049,265406,
         265504,265505,265506,265507,265617,265997,266052,266593,266594,266595,267163,267164,267165,267166,267200,267201,
         267202,267203,267651,270013,270021,270022,270174,270175,270176,270224,270225)
          AND questId IN (SELECT entry FROM world.disables WHERE sourceType=1 AND flags=0))
      OR (id IN (267730,268034,272423) AND type=2
          AND EXISTS (SELECT 1 FROM world.gameobject_template)
          AND objectId NOT IN (SELECT entry FROM world.gameobject_template)))
    AND id IN (SELECT id FROM world.quest_objective WHERE id IN (251679,252153,252182,252418,252419,252420,252581,252924,
         252929,252930,252943,252944,252945,254514,254951,255253,255463,255884,256407,256487,256899,257173,257334,258724,
         260061,260062,260063,260064,260206,260207,260208,260209,260311,260312,260313,260314,260335,260336,260337,260338,
         260402,260403,260404,260405,260439,260468,260469,260470,260471,261812,263144,263155,264008,264424,264639,264829,
         264830,265012,265046,265047,265048,265049,265406,265504,265505,265506,265507,265617,265997,266052,266593,266594,
         266595,267163,267164,267165,267166,267200,267201,267202,267203,267651,267730,268034,270013,270021,270022,270174,
         270175,270176,270224,270225,272423) GROUP BY id HAVING COUNT(*)=1)
UNION SELECT id FROM world.quest_objective
    WHERE type=0 AND (id,questId,objectId) IN ((280563,11997,99418),(280564,11997,100290),(284684,8149,108639),(284686,8150,108644))
      AND EXISTS (SELECT 1 FROM world.creature_template)
      AND objectId NOT IN (SELECT entry FROM world.creature_template)
UNION SELECT id FROM world.locales_quest_objective WHERE locale=1 AND id IN (251679,252153,252182,252418,252419,252420,
         252581,252924,252929,252930,252943,252944,252945,254514,254951,255253,255463,255884,256407,256487,256899,257173,
         257334,258724,260061,260062,260063,260064,260206,260207,260208,260209,260311,260312,260313,260314,260335,260336,
         260337,260338,260402,260403,260404,260405,260439,260468,260469,260470,260471,261812,263144,263155,264008,264424,
         264639,264829,264830,265012,265046,265047,265048,265049,265406,265504,265505,265506,265507,265617,265997,266052,
         266593,266594,266595,267163,267164,267165,267166,267200,267201,267202,267203,267651,267730,268034,270013,270021,
         270022,270174,270175,270176,270224,270225,272423,280563,280564,284684,284686)";

  byte[] SqlFor(string key){
    var data=Res(key);
    if(key!="ko_more"&&key!="ko_patch_81")return data;
    if(E81Bundle.Digest(data)!=(key=="ko_more"?More81:Text81))return data;
    string result=Q(ProtectedObjectiveIds);
    if(result==null)throw new IOException("퀘스트 목표 번역의 적용 대상을 확인할 수 없습니다. "+Error);
    var keep=new HashSet<string>(result.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries),StringComparer.Ordinal);
    if(keep.Count==0)return data;
    foreach(string id in keep){
      int number;
      if(!int.TryParse(id,out number)||number<1||number.ToString(System.Globalization.CultureInfo.InvariantCulture)!=id)
        throw new InvalidDataException("퀘스트 목표 번호를 확인할 수 없습니다.");
    }
    int skipped;
    byte[] sql=FilterObjectives(data,keep,out skipped);
    if(skipped>0)Tell("퀘스트 목표 번역   ·   기존 문구 또는 비활성 목표 "+skipped+"건 유지");
    return sql;
  }

  // The pinned scripts have LF-only, one tuple per line. Rebuild separators
  // within affected INSERTs only. A whole omitted group leaves no empty VALUES.
  internal static byte[] FilterObjectives(byte[] data,HashSet<string> keep,out int skipped){
    const string single="INSERT INTO locales_quest_objective (id,locale,description) VALUES (";
    const string multi="INSERT INTO `locales_quest_objective` (`id`,`locale`,`description`) VALUES";
    skipped=0;
    string text=E81Bundle.Utf.GetString(data);
    var output=new StringBuilder(text.Length);
    using(var reader=new StringReader(text)){
      string line;
      while((line=reader.ReadLine())!=null){
        if(line.StartsWith(single,StringComparison.Ordinal)){
          if(KeepObjective(line,single.Length,keep)){skipped++;continue;}
        }else if(line==multi){
          var rows=new List<string>();
          while((line=reader.ReadLine())!=null&&line.StartsWith("(",StringComparison.Ordinal)){
            if(KeepObjective(line,1,keep))skipped++;
            else rows.Add(line.TrimEnd(','));
          }
          if(line==null||!line.StartsWith("ON DUPLICATE KEY UPDATE ",StringComparison.Ordinal))
            throw new InvalidDataException("퀘스트 목표 번역의 입력 형식을 확인할 수 없습니다.");
          if(rows.Count==0)continue;
          output.Append(multi).Append('\n').Append(string.Join(",\n",rows)).Append('\n');
        }
        output.Append(line).Append('\n');
      }
    }
    return skipped==0?data:E81Bundle.Utf.GetBytes(output.ToString());
  }

  static bool KeepObjective(string line,int start,HashSet<string> keep){
    int comma=line.IndexOf(',',start);
    if(comma<=start||line.IndexOf(",1,'",comma,StringComparison.Ordinal)!=comma)
      throw new InvalidDataException("한국어 퀘스트 목표 키가 올바르지 않습니다.");
    return keep.Contains(line.Substring(start,comma-start));
  }
}
