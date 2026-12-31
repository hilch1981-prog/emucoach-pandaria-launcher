-- EmuCoach 8.1 / 18414. No fallback into Say, General or Trade.
local _,B=...
local W=B.world
local L=EmuCoachBotLocale81
local F=CreateFrame("Frame","BotChatKRFrame")
local DB,me
local bots,mates,verified,pending,queue={},{},{},{},{}
local whoAt,whoWait,reRegister,nextTalk,lastAsk
local asked,got,took=0,0,0
local gm,asked9,lastCmd,sentAt,fails=nil,nil,-10,-10,0
local function hash(s) local h=5381;for i=1,#s do h=(h*33+s:byte(i))%4294967 end;return h end
function B.notice(s) DEFAULT_CHAT_FRAME:AddMessage("|cff85c6dc[봇 대화]|r "..s) end
local KO={General="공개",Trade="거래",LocalDefense="지역 수비",WorldDefense="전쟁 수비",LookingForGroup="파티 찾기 채널",GuildRecruitment="길드 모집"}
local now=GetTime

local function koChannel(s)
  if type(s)~="string" then return end
  local num,base,zone=s:match("^(%d+%. )(%a+)( %- .+)$")
  if not num then num,base=s:match("^(%d+%. )(%a+)$") end
  if not num then num,base,zone="",s:match("^(%a+)( %- .+)$") end
  if not base then num,base,zone="",s,nil end
  if not KO[base] then return end
  if zone then
    if base=="Trade" or base=="GuildRecruitment" then zone=" - 대도시"
    else local z=GetRealZoneText(); zone=(z and z~="") and " - "..z or "" end
  end
  return num..KO[base]..(zone or "")
end

local function channelFilter(_,_,a1,a2,a3,a4,...)
  local k=koChannel(a4)
  if k then return false,a1,a2,a3,k,... end
  return false
end
for _,e in ipairs{"CHAT_MSG_CHANNEL","CHAT_MSG_CHANNEL_NOTICE","CHAT_MSG_CHANNEL_NOTICE_USER","CHAT_MSG_CHANNEL_JOIN","CHAT_MSG_CHANNEL_LEAVE"} do ChatFrame_AddMessageEventFilter(e,channelFilter) end

hooksecurefunc("ChatEdit_UpdateHeader",function(box)
  if box:GetAttribute("chatType")~="CHANNEL" then return end
  local id,name,inst=GetChannelName(box:GetAttribute("channelTarget"))
  local k=name and koChannel(name)
  local header=k and _G[box:GetName().."Header"]
  if not header then return end
  if inst and inst>0 then k=k.." "..inst end
  header:SetWidth(0); header:SetFormattedText(CHAT_CHANNEL_SEND,id,k)
  box:SetTextInsets(15+header:GetWidth(),13,0,0)
end)

local function short(n) return n and (n:match("^([^%-]+)") or n) end

-- 서버 AI에게 보낼 때만 뒤에 붙이는 짧은 지시문. 내 화면에는 보이지 않는다. 봇마다 말투가 정해져 있다.
local MARK=" (친구한테 카톡하듯 "
local TONE={"짧은 반말로","짧은 반말로","장난스런 반말로","짧은 존댓말로","퉁명스런 반말로"}
local function strip(m) local i=type(m)=="string" and m:find(MARK,1,true); return i and m:sub(1,i-1) or m end
local function dress(m,bot) m=strip(m); local x=MARK..TONE[hash(bot)%#TONE+1].." 한마디만)"; return #m+#x<=250 and m..x or m end

-- AI 답 다듬기: 이모지, 괄호, 상담원 말투, 끊긴 끝 문장을 없애고 두 문장까지만 남긴다
local HELP={"도와","도움","언제든","필요하","필요한","궁금","말씀해","말투","카톡","항상 건강","응원","행복","무엇을","찾아주","감사드"}
local function chars(x) local _,n=x:gsub("[^\128-\191]","") return n end
local function tidy(t)
  for _,q in ipairs{"“","”","‘","’",'"',"*","#"} do t=t:gsub(q:gsub("%p","%%%0"),"") end
  t=t:gsub("%b()",""):gsub("%(.*$","")
  t=t:gsub("[\240-\244][\128-\191]+",""):gsub("\239\184[\128-\191]",""):gsub("\226[\152-\158][\128-\191]",""):gsub("\226\128\141","")
  t=t:gsub("[\228-\233][\128-\191][\128-\191]",""):gsub("%s+"," ")
  local S={}
  for x,p in (t.."\1"):gmatch("([^%.!%?~\1]+)([%.!%?~\1]*)") do
    x=x:gsub("^[%s,]+",""):gsub("%s+$","")
    if x~="" then S[#S+1]={x..p:gsub("\1",""):sub(1,2),p:find("[%.!%?~]") or x:find("ㅋ$") or x:find("ㅎ$") or x:find("요$") or x:find("야$") or x:find("어$") or x:find("지$")} end
  end
  local out,n={},0
  for _,x in ipairs(S) do
    local bad=not x[2] or not x[1]:find("[\227\234-\237][\128-\191]")
    for _,h in ipairs(HELP) do if x[1]:find(h,1,true) then bad=true end end
    local c=chars(x[1]); if not bad and #out<2 and (n==0 and c<=60 or n+c<=45) then out[#out+1]=x[1]; n=n+c end
  end
  if #out==0 then return end
  return (table.concat(out," "):gsub("%.$",""))
end

local SYS={
  {"Welcome to the EmuCoach MoP Repack v([%d%.]+)!","EmuCoach 판다리아 리팩 %1에 오신 것을 환영합니다!"},
  {"Patch notes, guides & support: ","패치 내역, 안내, 지원: "},{" %- type (.-) to list your commands%."," - %1 입력: 명령 목록"},
  {"Emucoach%.com %- (|c%x+)Version %- ","Emucoach.com - %1버전 - "},{"%[Message from administrator%]:","[운영자 공지]:"},
}
local hardMap
local function hardText(s)
  if not hardMap then hardMap={}; for a,b in (BotChatKRHard or ""):gmatch("([^\n=]+)=([^\n]+)") do hardMap[a]=b end end
  return hardMap[(s:gsub("^%s+",""):gsub("[%s\r]+$",""))]
end
-- 서버가 보낸 시스템 링크만 처리한다. 한국어 클라이언트가 같은 ID의
-- 이름을 돌려줄 때만 표시 문구를 교체하고 링크 대상과 나머지 문장은 유지한다.
-- 클라이언트의 DBC나 이름 목록을 포함하지 않는다. 서버 검색은 변경하지 않는다.
local function hangul(name)
  return name:find("\234[\176-\191][\128-\191]") or name:find("[\235\236][\128-\191][\128-\191]")
      or name:find("\237[\128-\158][\128-\191]") or name:find("\237\159[\128-\163]")
end
local function localizedLink(target,caption)
  if not caption:match("^%[.-%]$") or not caption:find("%a") or caption:find("[\128-\255]") then return end
  local kind,id,extra=target:match("^(%a+):(%d+)(.*)$")
  if not id or #id>9 or tonumber(id)<1 or #extra>128 then return end
  local lookup,argument
  if kind=="spell" and extra=="" then
    lookup,argument=GetSpellInfo,tonumber(id)
  elseif kind=="item" and (extra=="" or (extra:sub(1,1)==":" and not extra:find("[^:%d%-]"))) then
    lookup,argument=GetItemInfo,target
  end
  if type(lookup)~="function" then return end
  local ok,name=pcall(lookup,argument)
  if not ok or type(name)~="string" or #name>200 or name:find("[%z\001-\031\127|%[%]]") or not hangul(name) then return end
  return "|H"..target.."|h["..name.."]|h"
end
local function localizedSystemLinks(msg)
  if not msg:find("|H",1,true) or msg:find("||H",1,true) or type(GetLocale)~="function" or GetLocale()~="koKR" then return msg end
  return (msg:gsub("|H([^|]+)|h(%[[^|%]]+%])|h",localizedLink))
end

ChatFrame_AddMessageEventFilter("CHAT_MSG_SYSTEM",function(_,_,msg,...)
  if not L.supported() or type(msg)~="string" then return false end
  if asked9 and now()-asked9<5 and msg:find("%d") and (msg:find("계정 등급") or msg:find("account level")) then return true end
  -- 자동 길드 배정에 대한 서버 응답은 숨긴다 (여러 줄로 나뉘어 오고, 빈 줄도 있다)
  if now()-sentAt<2 and (msg:find("guild invite",1,true) or msg:find("$GuildName",1,true) or msg:find("$CharacterName",1,true) or msg:find("길드에 초대합니다",1,true) or not msg:find("%S")) then return true end
  local hd=hardText(msg); if hd then return false,hd,... end
  local m=msg; for _,x in ipairs(SYS) do m=m:gsub(x[1],x[2]) end
  m=localizedSystemLinks(m)
  if m~=msg then return false,m,... end
  return false
end)


-- LLM은 서버가 알려 준 영어 지역명을 그대로 쓰므로 한글로 바꾼다
local area,areaMax
local J={["은"]="는",["는"]="은",["이"]="가",["가"]="이",["을"]="를",["를"]="을",["과"]="와",["와"]="과"}
local withB={["은"]=1,["이"]=1,["을"]=1,["과"]=1}
local function batchim(w)
  local a,b,c=w:byte(-3,-1); if not c or a<234 or a>237 then return end
  return ((a-224)*4096+(b-128)*64+(c-128)-44032)%28
end
-- AI가 지역명을 반만 번역했을 때 남는 낱말
local WORDS={Valley="계곡",Forest="숲",Woods="숲",Mountain="산",Mountains="산맥",Village="마을",Lake="호수",River="강",Island="섬",Camp="야영지",Tower="탑",Mine="광산",Farm="농장",City="도시",Hills="언덕",Hill="언덕",Keep="요새",Gate="관문",Road="길",Bridge="다리",Coast="해안",Shore="해안",Marsh="늪",Swamp="늪",Desert="사막",Plains="평원",Highlands="고원",Ruins="폐허",Temple="사원",Abbey="수도원",Crossroads="십자로",Town="마을",Harbor="항구",Level="레벨",Quest="퀘스트",Alliance="얼라이언스",Horde="호드",Azeroth="아제로스",Pandaria="판다리아",Kalimdor="칼림도어",Outland="아웃랜드",Northrend="노스렌드",Warcraft="워크래프트"}
local koNames
function koNames(t)
  if not t:find("%u%l") then return t end
  if not area then area,areaMax={},0; for e,k in BotChatKRAreas:gmatch("([^\n=]+)=([^\n]+)") do area[e]=k; if #e>areaMax then areaMax=#e end end for e,k in pairs(WORDS) do area[e]=area[e] or k end end
  local out,i={},1
  while i<=#t do
    local hit
    if t:find("^%u",i) and not (i>1 and t:find("^%a",i-1)) then
      for n=math.min(areaMax,#t-i+1),4,-1 do
        local k=area[t:sub(i,i+n-1)]
        if k and not t:find("^%a",i+n) then
          i=i+n; hit=k
          local bc=batchim(k); local two=t:sub(i,i+5); local one=t:sub(i,i+2)
          if bc then
            if two=="으로" then if bc==0 or bc==8 then i=i+3 end
            elseif one=="로" and not t:find("^로[\234-\237]",i) then if bc~=0 and bc~=8 then hit=hit.."으" end
            elseif J[one] and not t:find("^[\234-\237]",i+3) and ((bc~=0)~=(withB[one]==1)) then hit=hit..J[one]; i=i+3 end
          end
          break
        end
      end
    end
    if hit then out[#out+1]=hit else out[#out+1]=t:sub(i,i); i=i+1 end
  end
  return table.concat(out)
end
local function clean(t) t=koNames(t); t=t:gsub("[\r\n]+"," "):gsub("^%s+",""):gsub("%s+$",""); return t:find("[\234-\237][\128-\191][\128-\191]") and t or nil end
local function noHello(t) local r=t:gsub("^안녕하세요[%s%p]*",""):gsub("^반갑습니다[%s%p]*",""); return #r>=18 and r or t end

local HORDE={["오크"]=1,["언데드"]=1,["타우렌"]=1,["트롤"]=1,["고블린"]=1,["블러드 엘프"]=1}
local ALLY={["인간"]=1,["드워프"]=1,["나이트 엘프"]=1,["노움"]=1,["드레나이"]=1,["늑대인간"]=1}

-- A WHO name is only a local speaker candidate. Any real whisper or optional
-- guild operation additionally needs a player GUID observed in this session.
local names
local function candidate(n)
    if not n or n=="" or n==me or DB.human[n] then return false end
    if verified[n] then return true end
    if not names then
        names={}
        for name in (BotChatKRNames or ""):gmatch("[^|]+") do names[name]=true end
    end
    return names[n]
end
local function learn(n,guid)
    if not n or n=="" or n==me or not L.playerID(guid) then return end
    if L.bot(guid,n) then verified[n]=guid;return true end
    verified[n]=nil;pending[n]=nil
    -- Respect previous exclusions. Do not store newly seen player names on disk.
    B.people[n]=true
end
local function eligible(n) return candidate(n) and not B.people[n] end
local function confirmed(n)
    -- Byte 0x80 is a valid UTF-8 continuation byte, but some locales classify it as %c.
    return eligible(n) and verified[n] and not n:find("[%z\001-\032\127|%.%/%-\"]")
end
local function candidates(list,strict)
    local options={}
    for _,b in ipairs(list) do
        if eligible(b.name) and (not strict or confirmed(b.name)) then options[#options+1]=b.name end
    end
    return options
end
local function readGuild()
    mates={}
    if not IsInGuild() then return end
    for i=1,(GetNumGuildMembers()) do
        local name,_,_,_,_,_,_,_,online=GetGuildRosterInfo(i)
        if name and online and name~="" then mates[#mates+1]={name=short(name)} end
    end
end
local function askWho()
    if whoWait or not FriendsFrame or FriendsFrame:IsShown() then return end
    reRegister=FriendsFrame:IsEventRegistered("WHO_LIST_UPDATE")
    if reRegister then FriendsFrame:UnregisterEvent("WHO_LIST_UPDATE") end
    SetWhoToUI(1);whoWait=now()
    local low=math.random(0,8)*10+1
    SendWho(#bots<5 and "" or low.."-"..math.min(90,low+14))
end
local function endWho()
    if not whoWait then return end
    whoWait=nil;SetWhoToUI(0)
    if reRegister then FriendsFrame:RegisterEvent("WHO_LIST_UPDATE") end
end
local function readWho()
    local seen={}
    bots={};B.seen=now()
    for i=1,(GetNumWhoResults()) do
        local n,guild,lv,race=GetWhoInfo(i)
        n=short(n)
        if n and not seen[n] and n~=me and n~="" then
            seen[n]=true
            bots[#bots+1]={name=n,guild=guild,race=race,level=lv}
        end
    end
end
local attempted={}
local function guildStep(t)
    if not DB.guild or fails>=3 or not DB.on then return end
    if not asked9 then
        asked9=t;pcall(SendChatMessage,".account","SAY")
        return
    end
    if not gm or gm<5 or t-lastCmd<3 then return end
    for _,b in ipairs(bots) do
        local n=b.name
        if (not b.guild or b.guild=="") and not attempted[n] and confirmed(n) then
            attempted[n]=true
            local list=HORDE[b.race] and BotChatKRGuilds.H or ALLY[b.race] and BotChatKRGuilds.A
            local h=hash(n)
            if list and #list>0 and h%100>=40 then
                local guild=h%100<48 and list[1] or list[math.floor(h/100)%#list+1]
                if guild and not guild:find('[%z\001-\031\127|"]') then
                    lastCmd=t;sentAt=t
                    pcall(SendChatMessage,'.guild invite '..n..' "'..guild..'"',"SAY")
                    return
                end
            end
        end
    end
end
local lastVoice,thread,untilTime
local function busy() return UnitIsAFK("player") or UnitAffectingCombat("player") end
local function localLine(n,s,isGuild,epoch)
    if busy() or not DB.on or DB.ambient==false or not eligible(n) then return end
    if isGuild then W.guild(n,s) else W.show(n,s,epoch) end
end
local function freshGuild(n)
    if not IsInGuild() then return false end
    for _,b in ipairs(mates) do if b.name==n then return true end end
    return false
end
local function sendQuestion(text,n,guild,auto)
    if not confirmed(n) or pending[n] or #text>210 then return end
    local msg=DB.dress==false and text or dress(text,n)
    pending[n]={at=now(),epoch=W.epoch,guild=guild,sent=msg,guid=verified[n],auto=auto}
    if pcall(SendChatMessage,msg,"WHISPER",nil,n) then asked=asked+1;return true end
    pending[n]=nil
end
local function talk(t)
    if busy() or DB.ambient==false or #queue>0 then return end
    local useGuild=DB.joke~=false and IsInGuild() and #candidates(mates)>=2 and (not W.ready() or math.random(5)==1)
    if not useGuild and not W.ready() then return end
    local pool=candidates(useGuild and mates or bots)
    if #pool<2 then return end
    local index=math.random(#pool)
    if lastVoice==pool[index] and #pool>2 then index=index%#pool+1 end
    local a=table.remove(pool,index)
    local b=pool[math.random(#pool)]
    local lines=B.topic(useGuild,a,b)
    local at=t
    local useAI=DB.llm and #lines==2 and lines[1]:find("?",1,true) and confirmed(b) and
        (not lastAsk or t-lastAsk>15) and sendQuestion(lines[1],b,useGuild,true)
    if useAI then lastAsk=t end
    for i,s in ipairs(lines) do
        if i>1 and useAI then break end
        local n=(i%2==1 and a or b)
        queue[#queue+1]={time=at,text=s,speaker=n,guild=useGuild,epoch=W.epoch}
        at=at+math.random(4,7)
        lastVoice=n
    end
    untilTime=at
end
local function advance(t)
    if t>=nextTalk then
        talk(t)
        nextTalk=(untilTime and math.max(t,untilTime) or t)+DB.gap*(.8+.4*math.random())
        if #queue==0 then nextTalk=t+5 end
    end
    if #queue>0 and busy() then queue={} end
    local q=queue[1]
    if not q or t<q.time then return end
    table.remove(queue,1)
    if q.guild and not freshGuild(q.speaker) then return end
    if not q.guild and (not B.seen or not W.ready() or W.epoch~=q.epoch) then return end
    localLine(q.speaker,q.text,q.guild,q.epoch)
end
local function ask(text,guild)
    if type(text)~="string" or #text>210 or text:find("[|\r\n]") or text:match("^%s*[%./!]") or busy() then return end
    if not DB.on or DB.ambient==false or (not guild and not W.ready()) then return end
    local answer=B.answer(text)
    if answer then B.notice(answer);return end
    if not DB.userAI or (lastAsk and now()-lastAsk<5) then return end
    local pool=candidates(guild and mates or bots,true)
    if #pool==0 then return end
    local n=pool[math.random(#pool)]
    for _,name in ipairs(pool) do
        if thread and thread.at+90>now() and thread.n==name and thread.guild==guild then n=name end
        if text:find(name,1,true) then n=name;break end
    end
    if pending[n] then return end
    lastAsk=now()
    thread={n=n,at=lastAsk,guild=guild}
    sendQuestion(text,n,guild,false)
end

-- AI answers are local, never re-broadcast. Incoming human whispers and
-- outgoing text edited by the player stay on the game's original route.
local consumed={}
-- Party talk. What the player types in party chat goes to ONE party bot as a whisper,
-- and its answer is printed as a party line on this screen only. AddMessage raises no
-- chat event, so an answer can never be read as a command.
local say,lastTalk,turn={},nil,0
local roleWords={["힐러"]="HEALER",["치유"]="HEALER",["탱커"]="TANK",["탱"]="TANK",["방어"]="TANK",["딜러"]="DAMAGER"}
local classKO={WARRIOR="전사",PALADIN="성기사",HUNTER="사냥꾼",ROGUE="도적",PRIEST="사제",DEATHKNIGHT="죽음의 기사",
    SHAMAN="주술사",MAGE="마법사",WARLOCK="흑마법사",MONK="수도사",DRUID="드루이드"}
local small={
    {"안녕/하이/ㅎㅇ/반가/반갑","안녕하세요!/반가워요. 오늘 잘 부탁드려요./어서 오세요, 준비되면 말씀 주세요."},
    {"고마/감사/땡큐/ㄳ/ㄱㅅ","별말씀을요./저도 덕분에 편했어요./헤헤, 다음에도 불러 주세요."},
    {"잘하/잘했/최고/멋지/굿/나이스/ㄴㅇㅅ","호흡이 잘 맞네요!/칭찬 들으니까 힘 나요./다 같이 잘한 거죠."},
    {"미안/죄송/실수/ㅈㅅ","괜찮아요, 다시 하면 되죠./누구나 그럴 때 있어요./신경 쓰지 마세요."},
    {"배고/밥/먹","저도 슬슬 출출하네요./한 판 끝나고 뭐 좀 드세요./밥은 챙겨 드셔야죠."},
    {"심심/지루","그럼 던전 한 바퀴 돌까요?/낚시라도 하러 갈까요?/퀘스트 하나 잡고 가죠."},
    {"던전/인던/어디 갈/어디로","길 아는 곳이면 어디든 좋아요./가까운 데부터 가볍게 돌아요./장비 필요한 데로 골라 보세요."},
    {"힘들/피곤/졸려/어렵","잠깐 쉬었다 가요./천천히 해도 괜찮아요./무리하지 말고 마나 채우고 가죠."},
    {"수고/잘자/잘 자/바이/나갈게/끝","수고하셨어요!/오늘 재밌었어요./푹 쉬세요, 다음에 봐요."},
    {"뭐해/뭐 해/뭐 하","다음 전투 기다리고 있었어요./장비 보고 있었어요./주변 구경하고 있었죠."},
    {"ㅋㅋ/ㅎㅎ","ㅎㅎ/저도 웃겼어요./분위기 좋네요."},
}
local other={question="글쎄요, 저도 잘 모르겠네요./음, 어떻게 생각하세요?/그건 가 봐야 알 것 같아요.",
    plain="그러게요./그렇죠./네, 듣고 있어요."}
local function choose(list)
    local t={}
    for x in list:gmatch("[^/]+") do t[#t+1]=x end
    turn=turn+1
    return t[turn%#t+1]
end
local function scripted(text)
    for _,v in ipairs(small) do
        for w in v[1]:gmatch("[^/]+") do if text:find(w,1,true) then return choose(v[2]) end end
    end
    return choose(text:find("?",1,true) and other.question or other.plain)
end
local function is(word) local b=batchim(word);return b and b>0 and "이에요" or "예요" end
-- The model invents its class and level, so questions about the bot use the game's own numbers.
local function fact(text,unit)
    local function part(now,max) return max and max>0 and math.floor(now*100/max) end
    if text:find("직업",1,true) or text:find("클래스",1,true) then
        local name=classKO[select(2,UnitClass(unit)) or ""]
        return name and "저 "..name..is(name).."."
    elseif text:find("레벨",1,true) or text:find("몇 렙",1,true) then return "저 "..UnitLevel(unit).."레벨이에요."
    elseif text:find("마나",1,true) then
        if UnitPowerType(unit)~=0 then return "저는 마나를 안 써요." end
        local p=part(UnitPower(unit,0),UnitPowerMax(unit,0))
        return p and "마나 "..p.."% 남았어요."
    elseif text:find("생명력",1,true) or text:find("피 얼마",1,true) or text:find("피 몇",1,true) then
        local p=part(UnitHealth(unit),UnitHealthMax(unit))
        return p and "생명력 "..p.."%예요."
    end
end
local function partyLine(n,s)
    local color=ChatTypeInfo and ChatTypeInfo.PARTY or {}
    local line="|Hchannel:PARTY|h[파티]|h |Hplayer:"..n.."|h["..n.."]|h: "..s:gsub("|","")
    for i=1,NUM_CHAT_WINDOWS do
        local f=_G["ChatFrame"..i]
        if f and f:IsEventRegistered("CHAT_MSG_PARTY") then f:AddMessage(line,color.r or .67,color.g or .67,color.b or 1) end
    end
end
local function later(n,s,delay) say[#say+1]={n=n,text=s,at=now()+delay} end
local function flush(t)
    for i=#say,1,-1 do
        local v=say[i]
        if t>=v.at then
            table.remove(say,i)
            if not UnitAffectingCombat("player") then partyLine(v.n,v.text) end
        end
    end
end
function B.chat(text,event)
    if DB.partyTalk==false or busy() or #say>0 then return end
    if event~="CHAT_MSG_PARTY" and event~="CHAT_MSG_PARTY_LEADER" and not event:find("INSTANCE_CHAT",1,true) then return end
    -- Bots obey some English whispers, so only Korean talk is passed on.
    if text:match("^%s*[%./!]") or not (hangul(text) or text:find("[\227][\132-\134]")) then return end
    if IsInRaid() then return end
    local list,people,named,typed={},false,nil,nil
    for i=1,GetNumSubgroupMembers() do
        local unit="party"..i
        local n,guid=short(UnitName(unit)),UnitGUID(unit)
        if n and UnitIsPlayer(unit) then
            if L.bot(guid,n) then
                if UnitIsConnected(unit) then
                    learn(n,guid)
                    local v={n=n,unit=unit};list[#list+1]=v
                    if text:find(n,1,true) then named=named or v end
                    local class=classKO[select(2,UnitClass(unit)) or ""]
                    local role=UnitGroupRolesAssigned(unit)
                    local hit=class and text:find(class,1,true)
                    for w,r in pairs(roleWords) do if r==role and text:find(w,1,true) then hit=true end end
                    if hit then typed=typed or v end
                end
            else people=true end
        end
    end
    if #list==0 then return end
    local pick=named or typed
    -- With real people in the party, only a bot that was called by name or role answers.
    if not pick and people then return end
    if not pick and lastTalk and now()-lastTalk.at<90 then
        for _,v in ipairs(list) do if v.n==lastTalk.n then pick=v end end
    end
    pick=pick or list[math.random(#list)]
    lastTalk={n=pick.n,at=now()}
    local known=fact(text,pick.unit)
    if known then later(pick.n,known,1);return end
    -- An order in other words is not carried out. Saying "네" to it would be a lie.
    if not text:find("?",1,true) and not (text:find("았",1,true) or text:find("었",1,true) or text:find("했",1,true) or text:find("워",1,true)) then
        for _,w in ipairs({"공격","후퇴","따라","선공","멈춰","기다려"}) do
            if text:find(w,1,true) then later(pick.n,"지시는 ‘공격’, ‘따라와’, ‘후퇴’처럼 짧게 말해 주세요.",1);return end
        end
    end
    -- This server drops most answers written only in Korean. In the test an answer that
    -- starts with OK arrived 6 of 8 times instead of 1 of 8; the OK is removed again.
    local msg=#text<=150 and text.." (대답 맨 앞에 OK를 쓰고 짧은 존댓말 한 문장)"
    if DB.partyAI==false or not msg or msg==text or pending[pick.n] or not confirmed(pick.n) then later(pick.n,scripted(text),1.5);return end
    local p={at=now(),sent=msg,guid=verified[pick.n],party=true,text=text}
    pending[pick.n]=p
    if pcall(SendChatMessage,msg,"WHISPER",nil,pick.n) then asked=asked+1
    else pending[pick.n]=nil;later(pick.n,scripted(text),1) end
end
local function incoming(m,n,guid,line)
    local p=pending[n]
    if not p or p.guid~=guid or not L.bot(guid,n) or L.response(m) then return end
    pending[n]=nil
    if p.party then
        if line and line~=0 then consumed[line]=now() end
        got=got+1;took=took+now()-p.at
        if p.done or DB.partyTalk==false then return end
        local t=clean((m:gsub("^%s*[Oo][Kk][%s,!%.]*",""):gsub("World of Warcraft","아제로스")))
        -- Answers in English are the model going its own way.
        if t and not hangul(t) then t=nil end
        t=t and tidy(noHello(t))
        later(n,t or scripted(p.text),0)
        return
    end
    if p.at+15<now() then return end
    if line and line~=0 then consumed[line]=now() end
    local t=clean(m)
    if t then t=tidy(noHello(t)) end
    got=got+1;took=took+now()-p.at
    if t and (not p.guild or freshGuild(n)) then
        if p.auto then
            queue[#queue+1]={time=math.max(now(),p.at+3),text=t,speaker=n,guild=p.guild,epoch=p.epoch}
        else localLine(n,t,p.guild,p.epoch) end
    elseif not p.auto then B.notice("봇의 답변을 표시할 수 없습니다.") end
end
ChatFrame_AddMessageEventFilter("CHAT_MSG_WHISPER_INFORM",function(_,_,m,who)
    local p=pending[short(who)]
    return p and p.sent==m or false
end)
ChatFrame_AddMessageEventFilter("CHAT_MSG_WHISPER",function(_,_,m,who,...)
    if not DB or not L.supported() then return false end
    local line,guid=select(9,...)
    local n=short(who)
    if not n or not L.bot(guid,n) or type(m)~="string" or m:find("|",1,true) then return false end
    local req=pending[n]
    if consumed[line] or (req and req.guid==guid and not L.response(m) and req.at+15>=now()) then return true end
    if not DB.on or L.response(m) then return false end
    local t=koNames(m)
    if t~=m then return false,t,who,... end
    return false
end)
local function login()
    if type(BotChatKRDB)~="table" then BotChatKRDB={} end
    DB=BotChatKRDB;B.db=DB;B.people={}
    DB.human=type(DB.human)=="table" and DB.human or {}
    DB.rotation=type(DB.rotation)=="table" and DB.rotation or {}
    if DB.on==nil then DB.on=true end
    DB.gap=math.max(10,math.min(600,tonumber(DB.gap) or 40))
    DB.v=5
    me=UnitName("player")
    if not L.supported() then B.notice("지원 대상은 5.4.8 빌드 18414입니다.");return end
    whoAt=now()+4;nextTalk=now()+10
    W.login()
    if DB.on then B.notice("공쳇 확인은 /봇대화 상태 · 봇 대사는 내 화면에만 표시됩니다.") end
end
local partyEvents={"CHAT_MSG_PARTY","CHAT_MSG_PARTY_LEADER","CHAT_MSG_INSTANCE_CHAT","CHAT_MSG_INSTANCE_CHAT_LEADER","CHAT_MSG_RAID","CHAT_MSG_RAID_LEADER"}
local party={}
for _,e in ipairs(partyEvents) do party[e]=true;F:RegisterEvent(e) end
for _,e in ipairs({"PLAYER_LOGIN","PLAYER_ENTERING_WORLD","CHAT_SERVER_RECONNECTED","PLAYER_LOGOUT",
    "CHAT_MSG_CHANNEL_NOTICE","PLAYER_TARGET_CHANGED","UPDATE_MOUSEOVER_UNIT","WHO_LIST_UPDATE",
    "CHAT_MSG_CHANNEL","CHAT_MSG_GUILD","GUILD_ROSTER_UPDATE","CHAT_MSG_SYSTEM","CHAT_MSG_WHISPER",
    "CHAT_MSG_WHISPER_INFORM","GROUP_ROSTER_UPDATE"}) do F:RegisterEvent(e) end
F:SetScript("OnEvent",function(_,e,...)
    if e=="PLAYER_LOGIN" then login();return end
    if not DB or not whoAt or not L.supported() then return end
    local m,who,_,_,_,_,zone,id,name,_,line,guid=...
    if party[e] then
        B.party(e,m,who,guid,line)
    elseif e=="PLAYER_ENTERING_WORLD" or e=="CHAT_SERVER_RECONNECTED" then
        if e=="CHAT_SERVER_RECONNECTED" then W.tried=0 end
        W.start(false)
    elseif e=="PLAYER_LOGOUT" then endWho();W.off()
    elseif e=="CHAT_MSG_CHANNEL_NOTICE" then W.notice(m,zone,id,name)
    elseif e=="PLAYER_TARGET_CHANGED" or e=="UPDATE_MOUSEOVER_UNIT" then
        local unit=e=="PLAYER_TARGET_CHANGED" and "target" or "mouseover"
        if UnitExists(unit) and UnitIsPlayer(unit) then learn(short(UnitName(unit)),UnitGUID(unit)) end
    elseif e=="GROUP_ROSTER_UPDATE" then
        for i=1,GetNumSubgroupMembers() do
            local unit="party"..i
            if UnitExists(unit) and UnitIsPlayer(unit) then learn(short(UnitName(unit)),UnitGUID(unit)) end
        end
    elseif e=="WHO_LIST_UPDATE" then
        if DB.on then readWho() end
        endWho()
    elseif e=="CHAT_MSG_CHANNEL" then
        if W.incoming(zone,id,name,guid) then
            if guid and guid==UnitGUID("player") and short(who)==me then ask(m,false)
            elseif who and candidate(short(who)) then learn(short(who),guid) end
        end
    elseif e=="CHAT_MSG_GUILD" then
        if IsInGuild() and guid and guid==UnitGUID("player") and short(who)==me then ask(m,true) end
    elseif e=="CHAT_MSG_SYSTEM" and type(m)=="string" then
        if asked9 and not gm and now()-asked9<5 and (m:find("계정 등급") or m:find("account level")) then gm=tonumber(m:match("(%d+)%D*$")) end
        if now()-lastCmd<2 and m:find("guild invite",1,true) then fails=fails+1;lastCmd=0 end
    elseif e=="GUILD_ROSTER_UPDATE" then readGuild()
    elseif e=="CHAT_MSG_WHISPER" and type(m)=="string" then
        local n=short(who)
        if learn(n,guid) then incoming(m,n,guid,line) end
    elseif e=="CHAT_MSG_WHISPER_INFORM" then
        local n=short(who)
        if pending[n] and pending[n].sent~=m then pending[n]=nil end
    end
end)
local function talkTick(t)
    flush(t)
    for n,p in pairs(pending) do
        if p.party and not p.done and t-p.at>3.5 then p.done=true;later(n,scripted(p.text),0) end
    end
end
local elapsed=0
F:SetScript("OnUpdate",function(_,dt)
    elapsed=elapsed+dt;if elapsed<.5 then return end
    elapsed=0
    if not whoAt or not L.supported() then return end
    local t=now()
    if whoWait and t-whoWait>6 then endWho() end
    talkTick(t)
    for line,at in pairs(consumed) do if t-at>2 then consumed[line]=nil end end
    for n,p in pairs(pending) do if p.party and t-p.at>8 then pending[n]=nil end end
    if not DB.on then return end
    W.tick(t)
    if B.seen and t-B.seen>190 then B.seen=nil;bots={};queue={} end
    for n,p in pairs(pending) do
        if t-p.at>15 then
            pending[n]=nil
            if not p.auto and not p.party then B.notice("봇 응답을 확인하지 못했습니다. 자동으로 다시 보내지 않습니다.") end
        end
    end
    if t>=whoAt and not busy() and (DB.guild or (DB.ambient~=false and (W.ready() or IsInGuild()))) then
        askWho()
        if IsInGuild() then GuildRoster() end
        whoAt=t+(#candidates(bots)<2 and 25 or 90)
    end
    guildStep(t)
    advance(t)
end)
local function flag(v) return v and "켜짐" or "꺼짐" end
local function status()
    B.notice(W.summary())
    B.notice(("대화 %s · 내 화면 대사 %s · 약 %d초 간격 · %s"):format(flag(DB.on),flag(DB.ambient~=false),DB.gap,
        B.seen and "후보 "..#candidates(bots).."명" or "후보 미확인"))
    B.notice("파티 연동 "..flag(B.linked()).." · 대사 번역 "..flag(L.settings().replies~=false)..
        " · 길드 잡담 "..flag(DB.joke~=false).." · 길드 배정 "..flag(DB.guild))
    B.notice("파티 채팅 대화 "..flag(DB.partyTalk~=false).." · 서버 AI 사용 "..flag(DB.partyAI~=false))
    B.notice(("봇끼리 AI %s · 내 질문 전달 %s · 답변 %d/%d회 · 평균 %.1f초"):format(flag(DB.llm),flag(DB.userAI),got,asked,got>0 and took/got or 0))
end
function B.slash(msg)
    local s=(msg or ""):match("^%s*(.-)%s*$")
    if s=="버전" or s=="version" then B.notice("봇 대화 5.3.0 · 애뮬코치 8.1 · 빌드 18414");return end
    if not whoAt or not L.supported() then B.notice("판다리아 5.4.8 빌드 18414가 필요합니다.");return end
    if L.options(s) then B.notice("표시 설정 변경 · "..s);return end
    if s:find("^퀘스트%s+") or s:find("^퀘%s+") then B.notice(B.quest(s:match("^%S+%s+(.+)$")));return end
    local m=s:gsub("%s+",""):lower()
    if m=="상태" or m=="status" then status();return end
    if m=="복구" or m=="repair" or m=="자동켜기" then
        if not DB.on then B.notice("먼저 /봇대화 켜기 를 입력하세요.");return end
        W.start(true);W.tick(now());B.notice(W.summary());return
    elseif m=="자동끄기" then W.stop(false)
    elseif m=="로컬끄기" or m=="로컬켜기" then DB.ambient=m=="로컬켜기";queue={}
    elseif m=="켜기" or m=="on" or m:match("^%d+$") then
        if tonumber(m) then DB.gap=math.min(600,math.max(10,tonumber(m))) end
        DB.on=true;W.start(false);whoAt=now()+1
    elseif m=="끄기" or m=="off" then
        DB.on=false;W.off();endWho();queue={};pending={}
    elseif m=="말투" then DB.dress=DB.dress==false;B.notice("AI 질문 말투 안내 "..flag(DB.dress))
    elseif m=="농담" then DB.joke=DB.joke==false;queue={}
    elseif m=="길드" then DB.guild=not DB.guild;asked9=nil;gm=nil;fails=0
    elseif m=="연동" or m=="연동켜기" or m=="연동끄기" then
        DB.link=m=="연동켜기" or m=="연동" and DB.link==false
        if not DB.link and MoPBotControlKR81 and MoPBotControlKR81.cancel then MoPBotControlKR81.cancel() end
        if DB.link and not B.linked() then B.notice("봇 제어 1.3.0 이상을 켜세요.") end
    elseif m=="llm" or m=="ai" then
        DB.llm=not DB.llm
        if DB.llm then B.notice("준비된 봇 질문만 확인된 봇에게 보냅니다. 내 글 전달은 별도 설정입니다.")
        else for n,p in pairs(pending) do if p.auto then pending[n]=nil end end end
    elseif m=="파티대화" or m=="파티대화켜기" or m=="파티대화끄기" then
        DB.partyTalk=m=="파티대화켜기" or m=="파티대화" and DB.partyTalk==false
        if DB.partyTalk then B.notice("파티 채팅의 글을 파티 봇 한 명에게 귓속말로 전달합니다. 대답은 내 화면에만 보입니다.") end
    elseif m=="파티ai" then DB.partyAI=DB.partyAI==false
    elseif m=="질문켜기" or m=="질문끄기" then
        DB.userAI=m=="질문켜기"
        if DB.userAI then B.notice("내 공쳇과 길드 글을 확인된 봇 한 명에게 귓속말로 전달합니다. 개인 정보는 입력하지 마세요.")
        else for n,p in pairs(pending) do if not p.auto and not p.party then pending[n]=nil end end end
    else
        B.notice("/봇대화 상태 · 복구 · 자동끄기 · 켜기 · 끄기 · 로컬끄기 · 연동 · 파티대화 · 파티ai · 퀘스트 제목 · 60")
        B.notice("표시 설정  한글 · 병기 · 원문 · 대사 켜기 · 대사 끄기 / 선택 기능  농담 · 길드 · ai · 말투 · 질문 켜기 · 질문 끄기")
    end
    status()
end
SLASH_BOTCHATKR1="/봇대화"
SLASH_BOTCHATKR2="/botchat"
SlashCmdList.BOTCHATKR=B.slash
