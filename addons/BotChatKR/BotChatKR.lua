-- 공개창 봇 대화 (EmuCoach 8.1 / 5.4.8)
-- 8.1 서버의 봇 AI는 귓속말에만 답합니다. 이 애드온은
--  1) 접속 중인 봇 이름으로 준비된 한글 대사를 내 화면의 공개창에 보여 주고
--  2) 내가 공개창에 쓴 말을 봇 한 명에게 귓속말로 전해, 돌아온 AI 답을 공개창에 보여 주며
--  3) 봇끼리의 잡담에도 질문을 봇에게 귓속말로 보내 LLM이 만든 답을 보여 주며
--  4) 영어로 오는 채널 이름을 한글로 바꿉니다.
local F=CreateFrame("Frame","BotChatKRFrame")
local DB,bots,queue,pending={}, {}, {}, {}
local me,lastBot,whoAt,whoWait,nextTalk,lastAsk,lastUser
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

local whoTurn,ding
-- The zone channel is channel type 1. Its slot can change on travel.
-- Real membership and the tabs that display the channel are different.
local channel={last=-100,waiting=false,manual=false,checked=false}
local function notice(s) DEFAULT_CHAT_FRAME:AddMessage("|cffffd200봇 대화|r  "..s) end
local function isGeneral(name)
  if type(name)~="string" then return false end
  local base,zone=name:match("^([^%-]+)%s+%-%s+(.+)$")
  base=(base or name):gsub("%s+$",""):lower()
  if base~="general" and base~="공개" then return false end
  local here=GetRealZoneText()
  if zone and here and here~="" and zone:lower()~=here:lower() then
    -- Do not carry the old area across a loading screen. On mixed-language
    -- servers GetRealZoneText and the received suffix can use different scripts.
    if (zone:find("[\128-\255]")~=nil)==(here:find("[\128-\255]")~=nil) then return false end
    if channel.previous==name then return false end
  end
  return true
end
local function general()
  if not GetChannelName then return end
  local unnamed=false
  local function at(i)
    local id,name=GetChannelName(i)
    if type(id)=="number" and id>0 then
      -- 8.1 can return a positive slot with an empty name (even /chatlist
      -- prints "[1. ]"). The slot and tab settings do not identify its type.
      if type(name)~="string" or name:match("^%s*$") then unnamed=true
      elseif isGeneral(name) then return id,name,1 end
    end
  end
  for i=1,10 do local id,n,z=at(i);if id then return id,n,z end end
  if GetChannelList then
    local items={GetChannelList()}
    for i=1,#items,2 do
      if type(items[i])=="number" and items[i]>10 then
        local id,n,z=at(items[i]);if id then return id,n,z end
      end
    end
  end
  return nil,nil,nil,unnamed
end
local function trade()
  if not GetChannelName then return end
  for i=1,10 do local id,name=GetChannelName(i); if id and id>0 and name and (name=="Trade" or name:match("^Trade %- ") or name=="거래" or name:match("^거래 %- ")) then return id,name end end
end
local function routes(f,id,name,zone)
  if not f or not f.IsEventRegistered or not f:IsEventRegistered("CHAT_MSG_CHANNEL") or
    type(f.channelList)~="table" or not id or not name or not ChatTypeInfo or not ChatTypeInfo["CHANNEL"..id] then return false end
  for k,v in pairs(f.channelList) do
    if type(v)=="string" and #v<#(id..". "..name) and
       ((zone and zone>0 and f.zoneChannelList and f.zoneChannelList[k]==zone) or v:lower()==name:lower()) then return true end
  end
  return false
end
local function visibleCount(id,name)
  local n=0
  for i=1,NUM_CHAT_WINDOWS or 0 do if routes(_G["ChatFrame"..i],id,name,1) then n=n+1 end end
  return n
end
local function show(bot,text,id,name,zoneID)
  local delivered=false
  text=text:gsub("|","||")
  if id and name then
    for i=1,NUM_CHAT_WINDOWS do
      local f=_G["ChatFrame"..i]
      if routes(f,id,name,zoneID) then
        local message=text:gsub("%%","%%%%")
        ChatFrame_MessageEventHandler(f,"CHAT_MSG_CHANNEL",message,bot,"",id..". "..name,"","",zoneID,id,name,0,0)
        delivered=true
      end
    end
  end
  -- A local line is never a server chat message. Respect channel filters,
  -- never replay a suppressed line, and don't change the user's tab layout.
  if not delivered and DB.localChat~=false and DEFAULT_CHAT_FRAME then
    local here=GetRealZoneText()
    local suffix=type(here)=="string" and here:find("%S") and " · "..here:gsub("|","||") or ""
    DEFAULT_CHAT_FRAME:AddMessage("|cff78cbb9[봇 대화 · 로컬"..suffix.."]|r ["..bot.."] "..text)
  end
end
local function repairDone(s)
  if channel.manual then notice(s) end
  channel.manual=false;channel.waiting=false;channel.bound=false;channel.due=nil
end
local function settleChannel(t)
  local id,name,_,unnamed=general()
  if id then
    if visibleCount(id,name)==0 and not channel.bound and (channel.manual or (channel.requested and DB.watchGeneral)) and
       ChatFrame_AddChannel and type(DEFAULT_CHAT_FRAME.channelList)=="table" then
      channel.bound=true
      pcall(ChatFrame_AddChannel,DEFAULT_CHAT_FRAME,name:match("^[^%s]+"))
    end
    if visibleCount(id,name)>0 then
      channel.current=name
      if channel.manual then DB.watchGeneral=true end
      repairDone("공개 채널 복구 완료 · "..id..". "..name);return
    end
  end
  if t>=channel.untilTime then
    if id then repairDone("채널 참여 중 · 대화창 표시 미확인")
    elseif unnamed then repairDone("공개 채널 참여 미확인 · 이름이 비어 있는 채널이 있습니다."..(DB.localChat~=false and " 잡담은 내 화면에만 표시합니다." or " 로컬 표시 꺼짐"))
    else repairDone("공개 채널 참여 미확인 · /봇대화 상태") end
  end
end
local function repair(manual)
  local t=now()
  if channel.waiting or t-channel.last<4 then
    if manual then notice("채널 확인 중입니다. 잠시 뒤 /봇대화 상태로 확인하세요.") end
    return
  end
  channel.due=nil;channel.requested=false;channel.waiting=true;channel.manual=manual;channel.untilTime=t+8;channel.last=t
  if general() then settleChannel(t);return end
  local locale=GetLocale and GetLocale()
  local base=locale=="koKR" and "공개" or ((locale=="enUS" or locale=="enGB") and "General")
  if not base or not JoinPermanentChannel or not DEFAULT_CHAT_FRAME or not DEFAULT_CHAT_FRAME.GetID then
    repairDone("공개 채널 참여 기능 확인 불가");return
  end
  local ok,z=pcall(JoinPermanentChannel,base,nil,DEFAULT_CHAT_FRAME:GetID(),1)
  if not ok or z~=1 then repairDone("공개 채널 요청 실패 · 채팅 설정을 확인하세요.");return end
  channel.requested=true
  if manual then notice("공개 채널 참여 요청 · 서버 응답과 대화창을 확인 중입니다.") end
  settleChannel(t)
end
local function zoneChanged()
  if not whoAt or not DB.on then return end
  local new=GetRealZoneText()
  if channel.area==new and channel.area then return end
  channel.area=new;channel.previous=channel.current;channel.current=nil
  local t=now()
  if DB.watchGeneral and not channel.waiting then channel.due=math.max(t+3,channel.last+5) end
  whoAt=math.min(whoAt,t+4);whoTurn=0
end

-- 길드창: 지금 접속 중인 길드원 이름으로 보여 준다
local mates={}
local function readGuild()
  mates={}
  if not IsInGuild() then return end
  for i=1,(GetNumGuildMembers()) do
    local n,_,_,lv,class,zone,_,_,online=GetGuildRosterInfo(i)
    if n and online and short(n)~=me then mates[#mates+1]={name=short(n),class=class or "",zone=zone or "",level=lv} end
  end
end
local function showGuild(bot,text)
  if not IsInGuild() then return end
  text=text:gsub("|","||"):gsub("%%","%%%%")
  for i=1,NUM_CHAT_WINDOWS do
    local f=_G["ChatFrame"..i]
    if f and f:IsEventRegistered("CHAT_MSG_GUILD") then ChatFrame_MessageEventHandler(f,"CHAT_MSG_GUILD",text,bot,"","","","",0,0,"",0,0) end
  end
end

-- 봇 이름: 누구 목록을 조용히 읽는다
local lvOf={}
local function askWho()
  if FriendsFrame:IsShown() or whoWait then return end
  FriendsFrame:UnregisterEvent("WHO_LIST_UPDATE"); SetWhoToUI(1); whoWait=now()
  local lo=math.random(0,8)*10+1
  whoTurn=(whoTurn or 0)+1; local z=GetRealZoneText()
  -- 번갈아 가며 지금 내가 있는 지역의 봇도 찾는다
  SendWho(whoTurn%2==1 and z and z~="" and 'z-"'..z..'"' or #bots<5 and "" or lo.."-"..(lo+14))
end
local function endWho() whoWait=nil; SetWhoToUI(0); FriendsFrame:RegisterEvent("WHO_LIST_UPDATE") end
-- 길드 배정: 서버는 진영당 길드 하나에만 자동 가입시키므로, GM 명령으로 봇을 여러 길드에 나눈다.
-- 약 40%는 길드 없이 둔다. 이름으로 정하므로 같은 이름은 늘 같은 길드다.
local gm,asked9,tried,todo,cmdAt,fails,lastCmd,sentAt=nil,nil,{},{},0,0,0,-9
local HORDE={["오크"]=1,["언데드"]=1,["타우렌"]=1,["트롤"]=1,["고블린"]=1,["블러드 엘프"]=1}
local ALLY={["인간"]=1,["드워프"]=1,["나이트 엘프"]=1,["노움"]=1,["드레나이"]=1,["늑대인간"]=1}
local function hash(s) local h=5381; for i=1,#s do h=(h*33+s:byte(i))%4294967 end return h end
local function assign(n,guild,race)
  if DB.guild==false or tried[n] or (guild and guild~="") then return end
  local L=HORDE[race] and BotChatKRGuilds.H or ALLY[race] and BotChatKRGuilds.A
  tried[n]=true; if not L then return end
  local h=hash(n); local p=h%100
  if p<40 then return end
  todo[#todo+1]={n,p<48 and L[1] or L[math.floor(h/100)%#L+1]}
end
local isBot
local function guildStep(t)
  if not gm or gm<5 or fails>=3 or #todo==0 or t<cmdAt then return end
  cmdAt=t+3; lastCmd=t; sentAt=now()
  local x=table.remove(todo,1); if DB.guild==false or not isBot(x[1]) then return end; SendChatMessage('.guild invite '..x[1]..' "'..x[2]..'"',"SAY")
end
-- 서버 AI에게 보낼 때만 뒤에 붙이는 짧은 지시문. 내 화면에는 보이지 않는다. 봇마다 말투가 정해져 있다.
local MARK=" (친구한테 카톡하듯 "
local TONE={"짧은 반말로","짧은 반말로","장난스런 반말로","짧은 존댓말로","퉁명스런 반말로"}
local function strip(m) local i=type(m)=="string" and m:find(MARK,1,true); return i and m:sub(1,i-1) or m end
local function dress(m,bot) m=strip(m); local x=MARK..TONE[hash(bot)%#TONE+1].." 한마디만)"; return #m+#x<=250 and m..x or m end
-- 플레이어봇인지는 캐릭터 고유 번호로 안다 (4억번대). 진짜 사람에게는 아무것도 붙이지 않는다.
local function learn(name,guid)
  if type(guid)~="string" or not name or name=="" then return end
  local n=tonumber(guid:sub(-8),16); if not n or n==0 then return end
  if n<400000000 or n>=400100000 then DB.human=DB.human or {}; DB.human[name]=1; return end   -- 사람이면 앞으로 말을 걸지 않는다
  DB.known=DB.known or {}; if not DB.known[name] then
    if (DB.nKnown or 0)>=3000 then DB.known={}; DB.nKnown=0 end
    DB.known[name]=1; DB.nKnown=(DB.nKnown or 0)+1 end
  return true
end
-- 캐릭터 번호를 아직 못 봤으면 서버의 봇 이름 목록으로 판단한다
isBot=function(name)
  if not name or name=="" or name==me or (DB.human and DB.human[name]) then return false end
  if DB.known and DB.known[name] then return true end
  if not channel.index and BotChatKRNames then
    channel.index={}
    for n in BotChatKRNames:gmatch("[^|]+") do channel.index[n]=true end
  end
  return channel.index and channel.index[name] or false
end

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
-- AI가 지키지 못할 약속을 하거나 엉뚱한 답을 하기 쉬운 말은 준비된 답을 쓴다
local INTENT={
  {{"골드","돈"},{"빌려","좀 줘","좀줘","주세요","꿔"},{"저도 거지예요 ㅋㅋ","수리비 내고 나니 은화 몇 개 남았어","나도 누가 좀 줬으면","가방 사느라 다 썼어","골드는 가족끼리도 안 빌려준대","경매장에 뭐 좀 올려 봐 금방 벌어","빌려주면 도망갈 거잖아 ㅋㅋ","지금 전 재산이 빵 다섯 개야"}},
  {{"봇"},{"이지","이야","이냐","이죠","이에요","인가","맞지","아냐"},{"봇이 이렇게 자주 죽겠냐 ㅋㅋ","너야말로 봇 아니야?","봇이면 길이나 안 잃었지","삐빅 사람입니다","그 말 오늘만 세 번째 듣네","봇이라니 상처다","봇이었으면 벌써 만렙이지"}},
}
local FILL={"잠만 지금 싸우는 중","어 미안 딴 데 보고 있었어","몹 좀 잡고 답할게","지금 정신없어 이따 얘기하자","아 방금 뭐라고 했어?","잠깐 가방 정리 중","달리는 중이라 채팅이 느려","ㅇㅇ 듣고 있어","잠시만 물 좀 마시고","나 지금 죽을 뻔했어 잠깐만"}
local lastFill
local function fromList(L) local x; for _=1,5 do x=L[math.random(#L)]; if x~=lastFill then break end end; lastFill=x; return x end
local function intent(q)
  if type(q)~="string" then return end
  for _,r in ipairs(INTENT) do local a,b; for _,w in ipairs(r[1]) do a=a or q:find(w,1,true) end; for _,w in ipairs(r[2]) do b=b or q:find(w,1,true) end; if a and b then return fromList(r[3]) end end
end
local told={}   -- 봇에게 마지막으로 한 말과 시각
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
  if not ok or type(name)~="string" or #name>200 or name:find("[%c|%[%]]") or not hangul(name) then return end
  return "|H"..target.."|h["..name.."]|h"
end
local function localizedSystemLinks(msg)
  if not msg:find("|H",1,true) or msg:find("||H",1,true) or type(GetLocale)~="function" or GetLocale()~="koKR" then return msg end
  return (msg:gsub("|H([^|]+)|h(%[[^|%]]+%])|h",localizedLink))
end

ChatFrame_AddMessageEventFilter("CHAT_MSG_SYSTEM",function(_,_,msg,...)
  if type(msg)~="string" then return false end
  if asked9 and now()-asked9<5 and msg:find("%d") and (msg:find("계정 등급") or msg:find("account level")) then return true end
  -- 자동 길드 배정에 대한 서버 응답은 숨긴다 (여러 줄로 나뉘어 오고, 빈 줄도 있다)
  if now()-sentAt<2 and (msg:find("guild invite",1,true) or msg:find("$GuildName",1,true) or msg:find("$CharacterName",1,true) or msg:find("길드에 초대합니다",1,true) or not msg:find("%S")) then return true end
  local hd=hardText(msg); if hd then return false,hd,... end
  local m=msg; for _,x in ipairs(SYS) do m=m:gsub(x[1],x[2]) end
  m=localizedSystemLinks(m)
  if m~=msg then return false,m,... end
  return false
end)

-- 봇 메뉴와 봇 대답은 서버 실행 파일 안에 영어로 들어 있어서 여기서 바꿔 보여 준다
local BOT={
  ["My group is already full"]="제 파티는 이미 가득 찼어요.",["fleeing"]="도망칠게요!",["stop fleeing"]="이제 도망치지 않을게요.",
  ["following"]="따라갈게요.",["stop following"]="그만 따라갈게요.",["not aggressive"]="먼저 공격하지 않을게요.",["aggressive"]="먼저 공격할게요.",
  ["I'm in combat already"]="저는 이미 전투 중이에요.",["already moving"]="이미 이동 중이에요.",["Please enter a valid number."]="올바른 숫자를 입력하세요.",
  ["Invalid spell ID format. Please enter a valid number."]="주문 번호 형식이 잘못되었습니다. 올바른 숫자를 입력하세요.",
}
local MENU={
  ["Attack"]="공격",["Flee on"]="도망 켜기",["Flee off"]="도망 끄기",["Follow on"]="따라오기 켜기",["Follow off"]="따라오기 끄기",["Aggressive on"]="선제공격 켜기",["Aggressive off"]="선제공격 끄기",
  ["Aggressive"]="선제공격",["Follow"]="따라오기",["Flee"]="도망",["Party management"]="파티 관리",["Development"]="개발용 메뉴",["Add DPS"]="공격 담당 추가",["Add healer"]="치유 담당 추가",["Add tank"]="방어 담당 추가",
  ["PvP Gear"]="PvP 장비",["Tank by spec"]="전문화별 방어 담당",["DPS by spec"]="전문화별 공격 담당",["Healer by spec"]="전문화별 치유 담당",
  ["reload spell/action stores"]="주문과 행동 자료 다시 읽기",["reload selected bot rotation"]="선택한 봇의 기술 순서 다시 읽기",["Equip item"]="아이템 착용",["Trade item"]="아이템 거래",
  ["Talent management"]="특성 관리",["Set attack target"]="공격 대상 지정",["Set healing target [NYI]"]="치유 대상 지정 (미구현)",["Set healing target"]="치유 대상 지정",["Set cc target"]="군중 제어 대상 지정",
}
local STATE={on="켜짐",off="꺼짐",active="사용 중",inactive="사용 안 함"}
local function botSay(m)
  local s=m:match("^%s*(.-)%s*$"); if BOT[s] then return BOT[s] end
  local n=s:match("^Attacking (.+)$"); if n then return n.." 공격!" end
  n=s:match("^Inviting (.+) to group$"); if n then return n.." 님을 파티에 초대할게요." end
end
local function menu(m)
  local pre,s,post=m:match("^(|c%x%x%x%x%x%x%x%x)(.-)(|r)$"); if not pre then pre,s,post="",m,"" end
  s=s:match("^%s*(.-)%s*$")
  if MENU[s] then return pre..MENU[s]..post end
  local hd=hardText(s); if hd then return pre..hd..post end
  local a,b=s:match("^(.-)%s*%((%a+)%)$")
  if a and STATE[b] then return pre..(MENU[a] or a).." ("..STATE[b]..")"..post end
end
for _,e in ipairs{"CHAT_MSG_WHISPER","CHAT_MSG_SAY","CHAT_MSG_YELL","CHAT_MSG_PARTY","CHAT_MSG_PARTY_LEADER","CHAT_MSG_RAID","CHAT_MSG_RAID_LEADER","CHAT_MSG_INSTANCE_CHAT","CHAT_MSG_INSTANCE_CHAT_LEADER"} do
  ChatFrame_AddMessageEventFilter(e,function(_,_,m,...)
    local k=type(m)=="string" and botSay(m)
    if k then return false,k,... end
    return false
  end)
end
if GossipFrameOptionsUpdate then
  hooksecurefunc("GossipFrameOptionsUpdate",function()
    for i=1,NUMGOSSIPBUTTONS or 32 do
      local b=_G["GossipTitleButton"..i]; local t=b and b.type=="Gossip" and b:GetText(); local k=t and menu(t)
      if k then b:SetText(k); GossipResize(b) end
    end
  end)
end

local function candidates()
  local n,seen=0,{}
  for _,b in ipairs(bots) do
    if isBot(b.name) and not seen[b.name] then seen[b.name]=true;n=n+1 end
  end
  return n
end
local function status()
  local id,name,_,unnamed=general()
  local zone=GetRealZoneText()
  local part=not GetChannelName and "확인 불가" or id and (id..". "..name.." 참여 중 · 표시 탭 "..visibleCount(id,name).."개") or
    channel.waiting and "참여 확인 중" or unnamed and "확인 불가 · 이름이 비어 있는 채널 있음" or "미참여"
  local n=candidates()
  notice((DB.on and "켜짐" or "꺼짐").." · "..(zone and zone~="" and zone or "지역 확인 불가").." · 공개 채널 "..part)
  notice((channel.checked and "대화 후보 "..n.."명" or whoWait and "대화 후보 확인 중" or "대화 후보 미확인")..
    (n<2 and " · 잡담에는 봇 2명 이상이 필요합니다." or " · 최근 누구 목록 기준")..
    " · 로컬 표시 "..(DB.localChat==false and "꺼짐" or "켜짐"))
  notice("/봇대화 복구  ·  /봇대화 로컬끄기 또는 로컬켜기  ·  /봇대화 자동끄기")
end
local function readWho()
  channel.checked=true;channel.whoStamp=now()
  local new,seen={},{}
  for i=1,(GetNumWhoResults()) do
    local n,gname,lv,race,class,zone=GetWhoInfo(i)
    n=short(n)
    if n and n~="" and n~=me and not seen[n] then
      seen[n]=true
      new[#new+1]={name=n,class=class or "",zone=zone or "",level=lv,seen=now()}
      if isBot(n) then
        local o=lvOf[n]; if o and lv and lv>o then ding={n,lv} end
        lvOf[n]=lv; assign(n,gname,race)
      end
    end
  end
  -- Alternate area-wide and broad searches. Do not keep offline candidates forever.
  for _,b in ipairs(bots) do
    if not seen[b.name] and #new<150 and b.seen and now()-b.seen<=190 then new[#new+1]=b end
  end
  bots=new
end

local function pick(skip,g)
  local L={}; for _,b in ipairs(g and mates or bots) do if isBot(b.name) then L[#L+1]=b end end   -- 사람 이름으로는 말하지 않는다
  if #L==0 then return end
  for _=1,6 do local b=L[math.random(#L)]; if not skip or not skip[b.name] then return b end end
  return L[math.random(#L)]
end
local FALL={["지역"]="여기",["직업"]="이 직업"}
local josa
local function fill(s,b,ctx)
  s=s:gsub("{([^}]+)}",function(k)
    if k=="지역" then return b.zone~="" and b.zone or FALL[k] elseif k=="직업" then return b.class~="" and b.class or FALL[k]
    elseif k=="레벨" then return tostring(b.level or 10) end
    if ctx[k] then return ctx[k] end
    local v
    if k=="던전" then
      local c,lv={},math.max(15,b.level or 15); for _,d in ipairs(BotChatKRDungeons) do if lv>=d[1] and lv<=d[2] then c[#c+1]=d[3] end end
      v=c[math.random(#c)]
    else local L=k=="도시" and (UnitFactionGroup("player")=="Horde" and BotChatKRCities.H or BotChatKRCities.A) or BotChatKRWords[k]; v=L and L[math.random(#L)] or "그거" end
    ctx[k]=v; return v
  end)
  return josa(s)
end

-- 한 번 쓴 대사는 전부 다 쓸 때까지 다시 쓰지 않는다. 남은 순서는 저장되어 재접속해도 이어진다.
local function deck(key,list,ok)
  DB.deck=DB.deck or {}
  local d=DB.deck[key]
  if not d or d.n~=#list then d={n=#list,left={},used={}}; DB.deck[key]=d end
  for try=1,2 do
    for i=#d.left,1,-1 do local x=d.left[i]
      if list[x] and ok(list[x]) then table.remove(d.left,i); d.used[#d.used+1]=x; if #d.used>120 then table.remove(d.used,1) end return list[x] end
    end
    if try==2 then return end
    local late,seen={},{}; for i=math.max(1,#d.used-math.min(120,math.floor(#list/2))+1),#d.used do seen[d.used[i]]=true end   -- 최근에 쓴 것은 맨 뒤로
    for _,x in ipairs(d.left) do seen[x]=nil end
    local new={}; for x=1,#list do if seen[x] then late[#late+1]=x else new[#new+1]=x end end
    for i=#new,2,-1 do local j=math.random(i); new[i],new[j]=new[j],new[i] end
    d.left=late; for _,x in ipairs(new) do d.left[#d.left+1]=x end
    d.used={}
  end
end
-- LLM 답도 최근 200개와 비슷하게 시작하면 다시 보여 주지 않는다
local function fresh(t)
  local k=t:gsub("[%s%p]",""):sub(1,36); DB.said=DB.said or {}
  for _,x in ipairs(DB.said) do if x==k then return false end end
  DB.said[#DB.said+1]=k; if #DB.said>200 then table.remove(DB.said,1) end
  return true
end

local function live(n) local p=pending[n]; if p and now()-p.t<90 then return p end end
-- LLM은 서버가 알려 준 영어 지역명을 그대로 쓰므로 한글로 바꾼다
local area,areaMax
local J={["은"]="는",["는"]="은",["이"]="가",["가"]="이",["을"]="를",["를"]="을",["과"]="와",["와"]="과"}
local withB={["은"]=1,["이"]=1,["을"]=1,["과"]=1}
local function batchim(w)
  local a,b,c=w:byte(-3,-1); if not c or a<234 or a>237 then return end
  return ((a-224)*4096+(b-128)*64+(c-128)-44032)%28
end
local BASE={["을(를)"]={"을","를"},["은(는)"]={"은","는"},["이(가)"]={"이","가"},["과(와)"]={"과","와"}}
function josa(s)
  for k,v in pairs(BASE) do
    while true do local a,b=s:find(k,1,true); if not a then break end
      local c=batchim(s:sub(1,a-1)); s=s:sub(1,a-1)..((c and c~=0) and v[1] or v[2])..s:sub(b+1) end
  end
  while true do local a,b=s:find("(으)로",1,true); if not a then break end
    local c=batchim(s:sub(1,a-1)); s=s:sub(1,a-1)..((c and c~=0 and c~=8) and "으로" or "로")..s:sub(b+1) end
  return s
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
-- 봇에게 직접 받은 말: 지역명을 한글로 바꾸고, 귓속말이면 다듬는다. 채팅창마다 한 번씩 불리므로 결과를 기억해 둔다.
local shown={}
local function polish(e,m,who,line,guid)
  local key=(line and line~=0) and line or who..m
  if shown[key] then return shown[key] end
  local k=koNames(m)
  if e=="CHAT_MSG_WHISPER" and (learn(who,guid) or isBot(who)) and not botSay(m) then
    local q=told[who]; k=(q and intent(q.text)) or tidy(k) or fromList(FILL)
  end
  shown[key]=k; shown.n=(shown.n or 0)+1; if shown.n>200 then shown={[key]=k,n=1} end
  return k
end
for _,e in ipairs{"CHAT_MSG_WHISPER","CHAT_MSG_SAY","CHAT_MSG_YELL","CHAT_MSG_PARTY","CHAT_MSG_PARTY_LEADER","CHAT_MSG_RAID","CHAT_MSG_GUILD","CHAT_MSG_INSTANCE_CHAT"} do
  ChatFrame_AddMessageEventFilter(e,function(_,_,m,who,...)
    local n=short(who)
    if type(m)=="string" and n~=me and not m:find("|",1,true) and (m:find("[\234-\237][\128-\191]") or e=="CHAT_MSG_WHISPER" and isBot(n)) then
      local line,guid=select(9,...); local k=polish(e,m,n,line,guid); if k~=m then return false,k,who,... end
    end
    return false
  end)
end

-- 질문하는 봇의 말은 화면에 보여 주고, 답은 다른 봇의 LLM에게 받는다
local asked,got,took=0,0,0
local function llmTalk(g)
  if #(g and mates or bots)<2 or UnitIsAFK("player") or (lastAsk and now()-lastAsk<20) then return end
  local id,name,z=general(); if not id and not g then return end
  local a=pick(nil,g); local b=a and pick({[a.name]=true},g); if not b or a.name==b.name or live(b.name) then return end
  local t=deck("Q",BotChatKRQuestions,function() return true end); if not t then return end
  local ctx={}; local q=fill(t[1],a,ctx); lastAsk=now()
  queue[#queue+1]={at=now(),bot=a.name,text=q,id=id,name=name,zone=z,guild=g}
  pending[b.name]={text=q,t=now(),id=id,name=name,zone=z,guild=g,auto=true,fallback=fill(t[2],b,ctx),showAt=now()+math.random(4,7)}
  asked=asked+1; SendChatMessage(dress(q,b.name),"WHISPER",nil,b.name)
  return true
end

-- 대화 만들기: 서버 DB의 실제 퀘스트, 몹 위치, 던전 자료로 빈칸을 채운다
local topics,byName
local function load()
  topics,byName={},{}
  local t
  for x in BotChatKRTopics:gmatch("[^\n]+") do
    if x:sub(1,1)=="#" then
      local n,k,lv,f=x:match("^#([^;]+);?([^;]*);?([^;]*);?([^;]*)$"); local lo,hi=lv:match("(%d+)%-(%d+)")
      t={name=n,kind=k~="" and k or nil,lo=tonumber(lo) or 1,hi=tonumber(hi) or 90,trade=f:find("t") and true,g=f:find("g") and true,p=f:find("p") and true,j=f:find("j") and true,O={},M={},E={}}
      topics[#topics+1]=t; byName[k~="" and #k==1 and k or n]=byName[k~="" and #k==1 and k or n] or t
    else local k=x:sub(1,1); t[k][#t[k]+1]=x:sub(3) end
  end
end
local parsed={}
local COL={K="KSVTONXYWDPEFGHZ"}
-- 지역 자료를 읽는다. 내 진영이 할 수 없는 퀘스트는 뺀다
local function facts(zone)
  if not zone or zone=="" then return end
  local key=BotChatKRQ[zone] and zone
  if not key then for k in pairs(BotChatKRQ) do if #k>9 and zone:find(k,1,true) then key=k end end end
  if not key then return end
  if parsed[key] then return parsed[key],BotChatKRQ[key] end
  local side=UnitFactionGroup("player")=="Horde" and "H" or "A"
  local L={key=key}
  for x in BotChatKRQ[key][3]:gmatch("[^\n]+") do
    local c={}; for v in (x.."\t"):gmatch("([^\t]*)\t") do c[#c+1]=v end
    if c[2]=="" or c[2]==side then L[#L+1]=c end
  end
  parsed[key]=L; return L,BotChatKRQ[key]
end
local function R(a) return a[math.random(#a)] end
local function place(x,y,sub)
  if not x or x=="" then return end
  local xy=x..", "..y
  return function()
    local r=math.random(10)
    if sub and sub~="" then if r<=4 then return sub.." "..xy elseif r<=6 then return sub end end
    return r%2==0 and "좌표 "..xy or xy
  end
end
local function questCtx(c)
  local n=tonumber(c[6]); local pc=tonumber(c[11])
  local k={["퀘"]=c[4],["렙"]=c[3],["몹"]=c[5]~="" and c[5] or nil,["템"]=c[5]~="" and c[5] or nil,["수"]=n and tostring(n),["위치"]=place(c[7],c[8],c[9]),
    ["드랍"]=c[10]~="" and c[10] or nil,["완료"]=c[12],["완위치"]=place(c[13],c[14],c[15]),["다음"]=c[16] and c[16]~="" and c[16] or nil}
  if n and n>2 then local d=math.random(1,n-1); k["한"]=tostring(d); k["남은"]=tostring(n-d) end
  if c[1]=="X" then k["남은"]=tostring(math.random(1,3)); k["한"]=nil end
  if pc and pc>0 then k["확률"]=pc>=90 and "잡으면 거의 다 줘요" or pc>=50 and "두 마리에 하나는 나와요" or pc>=25 and "세네 마리에 하나 나와요" or "좀 안 나와요 많이 잡아야 돼요" end
  return k
end
local function dungeonCtx(raid,lv)
  local L={}; for _,d in ipairs(BotChatKRDg) do if raid==(d[3]==1) and lv>=d[1] and lv<=d[2] then L[#L+1]=d end end
  if #L==0 then return end
  local d=R(L); local k={["던"]=d[4],["최소"]=tostring(d[1]),["최대"]=tostring(d[2]),["수"]=tostring(#d[5]),["남"]=tostring(raid and math.random(5,9) or math.random(2,4))}
  for _=1,5 do local b=R(d[5]); if b then k["보스"]=b[1]; if #b>2 then local i=math.random((#b-1)/2)*2; k["템"],k["종"]=b[i],b[i+1]; break end end end
  return k
end
-- 틀 하나를 실제 말로 바꾼다. 채울 수 없는 칸이 있으면 쓰지 않는다
local OWN={["렙"]=1,["직"]=1,["지역"]=1,["재"]=1,["전문"]=1,["도시"]=1}
local function usable(x,ctx) for k in x:gmatch("{([^}]+)}") do if not ctx[k] and not OWN[k] then return false end end return true end
local function say(s,b,ctx)
  for _=1,2 do s=s:gsub("<([^<>]*)>",function(a) local tie=a:sub(1,1)=="#"; if tie then a=a:sub(2) end local L={}; for v in (a.."/"):gmatch("([^/]*)/") do L[#L+1]=v end return tie and L[(ctx.tie or 0)%#L+1] or R(L) end) end
  s=s:gsub("{([^}]+)}",function(k)
    local v=ctx[k]; if type(v)=="function" then v=v() end
    if not v then
      if k=="렙" then return tostring(b.level or 20) elseif k=="직" then return b.class~="" and b.class or "전사" elseif k=="지역" then return b.zone~="" and b.zone or "여기" end
      local L=k=="재" and BotChatKRWords["재료"] or k=="전문" and BotChatKRWords["전문"] or k=="도시" and (UnitFactionGroup("player")=="Horde" and BotChatKRCities.H or BotChatKRCities.A)
      v=L and R(L) or ""; ctx[k]=v
    end
    return v
  end)
  while true do local a,e=s:find("(이)",1,true); if not a then break end
    local w=s:sub(1,a-1); local c=batchim(w); if not c then c=w:find("[013678]$") and 1 or 0 end
    local rest=s:sub(e+1)
    if rest:find("^에요") then s=w..(c~=0 and "이에요" or "예요")..rest:sub(7) elseif rest:find("^가") then s=w..(c~=0 and "이" or "가")..rest:sub(4) else s=w..(c~=0 and "이" or "")..rest end
  end
  s=josa(s):gsub("%s+"," "):gsub("^%s",""):gsub("%s$","")
  return s
end
-- 봇마다 치는 버릇이 조금씩 다르다
local function habit(s,bot,joke)
  local h=hash(bot.."버릇")%12
  if h==0 then s=s:gsub("감사합니다$","감사합니다~"):gsub("네$","네~") elseif h==1 then s=s:gsub("감사합니다$","ㄱㅅㄱㅅ"):gsub("수고하셨어요$","ㅅㄱㅇ")
  elseif h==2 then s=s:gsub("감사합니다$","감사해요 ㅎㅎ") elseif h==3 then s=s:gsub("%?$","??") elseif h==4 then s=s:gsub("^네 ","넵 ") elseif h==5 then s=s:gsub("%?$","") end
  return s
end
local endAt=0
-- 고른 사람들로 한 주제를 이어 간다
local function run(t,ctx,A,B,C,g,tag)
  local lv=A.level or 20
  local function ok(x) local a,b=x:match("^%[(%d+)%-(%d+)%]"); if a and (lv<tonumber(a) or lv>tonumber(b)) then return false end
    return usable(x,ctx) and (C or not x:find("3:",1,true)) end
  local o=deck("O"..t.name,t.O,ok); if not o then return end
  o=o:gsub("^%[.-%]","")
  local stop=o:sub(1,1)=="."; if stop then o=o:sub(2) end   -- 거기서 끝나는 말
  local flip=o:sub(1,1)=="~"; if flip then o=o:sub(2) end   -- 글을 올린 사람이 아니라 상대가 묻는 쪽
  local quest=t.kind and #t.kind==1 and t.kind~="I" and t.kind~="W"
  local ok0=ok; ok=function(x) return ok0(x) and (flip or x:sub(1,1)~="~") end
  local beats={o}
  -- 모집이나 판매 글은 답이 없을 때도 있다
  local alone=(t.trade or t.name=="던전모집" or t.name=="길드구함") and math.random(6)==1
  if not alone and not stop then
    for i=1,(t.j and 2 or t.kind=="E" and math.random(0,1) or quest and math.random(1,3) or math.random(0,2)) do local m=#t.M>0 and deck("M"..t.name,t.M,ok); if m then beats[#beats+1]=(m:gsub("^%[.-%]","")) end end
    local e=math.random(10)>2 and deck("E"..t.name,t.E,ok); if e then beats[#beats+1]=e end
  end
  local P={a=A,b=B,c=C}; local at=now(); local last; local seen={}
  for n,x in ipairs(beats) do
    local keep=x:sub(1,1)=="~"; if keep then x=x:sub(2) end
    local who=flip and n>1 and not keep and "b" or "a"; if x:sub(1,2)=="b:" then who=who=="a" and "b" or "a"; x=x:sub(3) end
    ctx.tie=math.random(0,99)
    if n>1 then at=at+math.random(6,20) end
    local first,prev3=true,false
    for s in x:gmatch("[^|]+") do
      local sp
      if s:sub(1,2)=="3:" then s=s:sub(3); sp="c"; prev3=true
      elseif s:sub(1,1)=="+" then s=s:sub(2); sp=last or who
      else if not first and not prev3 then who=who=="a" and "b" or "a" end; sp=who; first=false; prev3=false end
      local p=P[sp] or B; s=habit(say(s,p,ctx),p.name,t.j)
      if s~="" and not seen[p.name..s] then
        seen[p.name..s]=true
        if last then at=at+(sp==last and 1.5 or 2.5)+math.min(8,#s/3*.18)+math.random()*4 end
        queue[#queue+1]={at=at,bot=p.name,text=s,guild=g,talk=true,trade=t.trade}
        last=sp
      end
      if alone then break end
    end
  end
  endAt=at
  return true
end
local GZ={["자잘한공개"]=1,["지역도착"]=1}
local function chat(g)
  if not topics then load() end
  local pool,had={},{}; for _,b in ipairs(g and mates or bots) do if isBot(b.name) and not had[b.name] then had[b.name]=true; pool[#pool+1]=b end end
  if #pool<2 then return end
  for i=#pool,2,-1 do local j=math.random(i); pool[i],pool[j]=pool[j],pool[i] end
  -- 방금 레벨이 오른 봇이 있으면 그 얘기부터
  if ding and not g then local d=ding; ding=nil
    if math.random(3)==1 then for i,b in ipairs(pool) do if b.name==d[1] then
      local o=pool[i==1 and 2 or 1]; local at=now()
      for _,l in ipairs{{b,R{"{렙} 찍었다","드디어 {렙}","{렙}렙 됐네요","아 {렙} 힘들었다"}},{o,R{"ㅊㅊ","ㅊㅋㅊㅋ","축하해요","오 ㅊㅋ"}},{b,R{"감사합니다","ㄳㄳ","네 감사해요"}}} do
        queue[#queue+1]={at=at,bot=l[1].name,text=(l[2]:gsub("{렙}",d[2])),talk=true}; at=at+math.random(4,8) end
      endAt=at; return true end end end
  end
  local zone=GetRealZoneText()
  local A,B,C
  if g then A=pool[1]; zone=A.zone end
  local F,Z=facts(zone)
  -- 공개창은 지역 채널이므로 같은 지역에 있는 봇이 먼저 말한다. 없으면 레벨이 맞는 봇
  local near={}
  if not g then
    for _,b in ipairs(pool) do if b.zone==zone then near[#near+1]=b end end
    if #near<2 and Z and Z[2]>0 then for _,b in ipairs(pool) do if b.zone~=zone and (b.level or 0)>=Z[1]-1 and (b.level or 0)<=Z[2]+3 then near[#near+1]=b end end end
    if #near<2 then near=pool end
    A,B,C=near[1],near[2],near[3]
  else B,C=pool[2],pool[3] end
  local r=math.random(100)
  if g and r<=(DB.joke==false and 0 or 18) then
    local t=deck("J",topics,function(x) return x.j end); return t and run(t,{},A,B,C,g)
  end
  -- 이 지역의 실제 퀘스트와 장소 이야기
  if F and #F>0 and r<=(g and 45 or 68) then
    local lv=A.level or 0
    local c=deck("Q"..F.key,F,function(x)
      local l=tonumber(x[3]) or 0
      if x[1]=="F" or x[1]=="H" then return math.random(3)==1 end
      if x[1]=="R" then return not g end
      if x[1]=="E" and math.random(6)>1 then return false end
      return not g or math.abs(l-lv)<=6 end)
    if c then
      local t=byName[c[1]]; local ctx
      if c[1]=="R" then ctx={["희귀"]=c[4],["몹렙"]=c[3],["위치"]=place(c[5],c[6],c[7])}
      elseif c[1]=="F" then ctx={["비행"]=c[4],["위치"]=place(c[5],c[6],c[7])}
      elseif c[1]=="H" then ctx={["여관"]=c[4],["위치"]=place(c[5],c[6],c[7])}
      else ctx=questCtx(c) end
      if t and run(t,ctx,A,B,C,g) then return true end
    end
  end
  local city=not (Z and Z[2]>0)
  local lv=A.level or 20
  for _=1,4 do
    local t=deck(g and "TG" or "TP",topics,function(x)
      if x.j or x.kind and #x.kind==1 and x.kind~="I" and x.kind~="W" then return false end
      if g and (x.p or x.trade or GZ[x.name]) or not g and x.g then return false end
      if x.trade and not (city or trade()) then return false end
      if x.kind=="W" and lv<90 or x.kind=="I" and lv<15 or x.name=="지역도착" and city then return false end
      return lv>=x.lo and lv<=x.hi end)
    if not t then break end
    local ctx=(t.kind=="I" or t.kind=="W" or t.name=="길던전후") and dungeonCtx(t.kind=="W",lv) or {}
    if run(t,ctx,A,B,C,g) then return true end
  end
end

local talking
local turn=0
local function talk()
  turn=turn+1; endAt=now()
  local g=#mates>1 and turn%5>=3 or nil  -- 공개창 세 번, 길드창 두 번
  if chat(g) then return end
  if #BotChatKRLines<5 then return end
  if DB.llm and math.random(#BotChatKRLines+#BotChatKRQuestions)<=#BotChatKRQuestions and llmTalk(g) then return end
  local t=deck("L",BotChatKRLines,function(x) return g or not x.g end); if not t then return end
  local used,at,first,ctx={},now(),nil,{}
  for i,s in ipairs(t) do
    local b=pick(used,g); if not b then return end
    used[b.name]=true; first=first or b
    queue[#queue+1]={at=at,bot=b.name,text=fill(s,b,ctx),guild=g}
    at=at+math.random(4,9)
  end
  endAt=at
end

local function askBot(text,id,name,zoneID,g)
  local L={}; for _,b in ipairs(g and mates or bots) do if isBot(b.name) then L[#L+1]=b end end
  if #L==0 or (lastUser and now()-lastUser<5) or text:match("^[%./!]") then return end
  local b
  if lastBot and lastBot.g==g and lastBot.t and now()-lastBot.t<120 then b=lastBot.b end
  local cur; for _,q in ipairs(queue) do if q.talk and q.guild==g then q.at=q.at+12; cur=true end end
  if cur and talking then for _,x in ipairs(L) do if x.name==talking then b=x end end end
  for _,x in ipairs(L) do if text:find(x.name,1,true) then b=x end end
  b=b or pick(nil,g); if not b then return end
  lastAsk=now(); lastUser=lastAsk; lastBot={b=b,t=now(),g=g}
  pending[b.name]={text=text,t=now(),id=id,name=name,zone=zoneID,guild=g}
  asked=asked+1; SendChatMessage(dress(text,b.name),"WHISPER",nil,b.name)
end

ChatFrame_AddMessageEventFilter("CHAT_MSG_WHISPER_INFORM",function(_,_,msg,who,...) local p=live(short(who)); if p and p.text==strip(msg) then return true end; local x=strip(msg); if x~=msg then return false,x,who,... end; return false end)
ChatFrame_AddMessageEventFilter("CHAT_MSG_WHISPER",function(_,_,_,who) return live(short(who)) and true or false end)

F:SetScript("OnEvent",function(_,e,...)
  if e=="PLAYER_LOGIN" then
    BotChatKRDB=BotChatKRDB or {}; DB=BotChatKRDB
    DB.on=true; if DB.v~=5 then DB.v=5; DB.llm=false; DB.deck=nil end  -- 봇끼리 묻고 답하던 짧은 질문은 끈다. 내가 말을 걸면 받는 AI 답은 그대로다  -- 접속할 때는 항상 켜진 채 시작
    DB.gap=DB.gap or 40; if DB.said and #DB.said>200 then DB.said={} end; me=UnitName("player"); whoAt=now()+4; nextTalk=now()+10
    channel.area=nil;zoneChanged()
  elseif e=="PLAYER_ENTERING_WORLD" or e=="ZONE_CHANGED_NEW_AREA" then zoneChanged()
  elseif e=="CHAT_MSG_CHANNEL_NOTICE" then
    local what,_,_,_,_,_,kind,_,name=...
    if kind==1 and what=="YOU_LEFT" then
      DB.watchGeneral=false;channel.due=nil;channel.manual=false;channel.waiting=false;channel.bound=false
    elseif kind==1 and what=="YOU_JOINED" then channel.current=name end
  elseif e=="PLAYER_TARGET_CHANGED" or e=="UPDATE_MOUSEOVER_UNIT" then
    local u=e=="PLAYER_TARGET_CHANGED" and "target" or "mouseover"; if DB and UnitIsPlayer(u) then learn(short((UnitName(u))),UnitGUID(u)) end
  elseif e=="WHO_LIST_UPDATE" then
    readWho(); if whoWait then endWho() end
  elseif e=="CHAT_MSG_CHANNEL" then
    local text,who,_,_,_,_,zoneID,id,name=...
    if DB.on and zoneID==1 and short(who)==me then askBot(text,id,name,zoneID) end
  elseif e=="CHAT_MSG_GUILD" then
    local text,who=...
    if DB.on and short(who)==me then askBot(text,nil,nil,nil,true) end
  elseif e=="CHAT_MSG_SYSTEM" then
    local m=...
    if asked9 and not gm and now()-asked9<5 and (m:find("계정 등급") or m:find("account level")) then gm=tonumber(m:match("(%d+)%D*$")) end
    if now()-lastCmd<2 and m:find("guild invite",1,true) then fails=fails+1; lastCmd=0 end
    if not m:find("[\234-\237]") and m:find("%a%a%a%a") then  -- 아직 영어인 메시지를 모아 둔다
      DB.english=DB.english or {}; local k=m:gsub("%d+","#")
      if not DB.english[k] and (DB.nEnglish or 0)<200 then DB.english[k]=m; DB.nEnglish=(DB.nEnglish or 0)+1 end
    end
  elseif e=="GUILD_ROSTER_UPDATE" then readGuild()
  elseif e=="CHAT_MSG_WHISPER" then
    local text,who=...; local p=live(short(who)); learn(short(who),(select(12,...))); if told[short(who)] then told[short(who)].wait=nil end
    if p then
      local c=clean(text); if c then c=(not p.auto and intent(p.text)) or tidy(c) end
      if not p.got then p.got=true; got=got+1; took=took+(now()-p.t) end
      if p.auto then
        if c then c=noHello(c); if not fresh(c) then c=p.fallback end end
        if c then p.done=true; queue[#queue+1]={at=math.max(now(),p.showAt),bot=short(who),text=c,id=p.id,name=p.name,zone=p.zone,guild=p.guild} end
      else p.done=true; queue[#queue+1]={at=now(),bot=short(who),text=c or fromList(FILL),id=p.id,name=p.name,zone=p.zone,guild=p.guild} end
    end
  elseif e=="CHAT_MSG_WHISPER_INFORM" then
    local text,who=...; local p=live(short(who))
    local n,x=short(who),strip(text); told[n]={text=x,t=now()}
    if p and p.text~=x then pending[n]=nil; p=nil end
    if not p and isBot(n) then told[n].wait=true end  -- 직접 귓속말을 건 상대는 그대로 귓속말로
  end
end)
for _,e in ipairs{"PLAYER_LOGIN","PLAYER_ENTERING_WORLD","ZONE_CHANGED_NEW_AREA","CHAT_MSG_CHANNEL_NOTICE","PLAYER_TARGET_CHANGED","UPDATE_MOUSEOVER_UNIT","WHO_LIST_UPDATE","CHAT_MSG_CHANNEL","CHAT_MSG_GUILD","GUILD_ROSTER_UPDATE","CHAT_MSG_SYSTEM","CHAT_MSG_WHISPER","CHAT_MSG_WHISPER_INFORM"} do F:RegisterEvent(e) end

-- 내가 직접 쓴 귓속말: 상대가 봇일 때만 보내기 직전에 지시문을 붙인다
hooksecurefunc("ChatEdit_ParseText",function(box,send)
  if send~=1 or not DB or DB.dress==false or box:GetAttribute("chatType")~="WHISPER" then return end
  local n=short(box:GetAttribute("tellTarget")); local t=box:GetText()
  if n and isBot(n) and t and t:find("%S") and not t:match("^[/%.]") then box:SetText(dress(t,n)) end
end)

local el=0
F:SetScript("OnUpdate",function(_,dt)
  el=el+dt; if el<.3 then return end; el=0
  if not whoAt then return end
  local t=now()
  if whoWait and t-whoWait>6 then endWho() end
  if channel.whoStamp and t-channel.whoStamp>190 then
    bots={};channel.checked=false;channel.whoStamp=nil;ding=nil
    for i=#queue,1,-1 do if not queue[i].guild and not queue[i].id then table.remove(queue,i) end end
  end
  if channel.waiting then settleChannel(t)
  elseif channel.due and DB.watchGeneral and DB.on and t>=channel.due then repair(false) end
  if not asked9 and t>whoAt-3 then asked9=t; SendChatMessage(".account","SAY") end
  guildStep(t)
  if not DB.on then return end
  for n,q in pairs(told) do   -- 봇이 끝내 답하지 않으면 준비된 말로 대신한다
    if q.wait and t-q.t>15 then q.wait=nil; local x=(intent(q.text) or fromList(FILL)); shown[n..x]=x; for i=1,NUM_CHAT_WINDOWS do local f=_G["ChatFrame"..i]; if f and f:IsEventRegistered("CHAT_MSG_WHISPER") then ChatFrame_MessageEventHandler(f,"CHAT_MSG_WHISPER",x,n,"","","","",0,0,"",0,0) end end end
    if t-q.t>600 then told[n]=nil end
  end
  for n,p in pairs(pending) do
    if p.auto and not p.done and t-p.t>15 then p.done=true; if p.fallback then queue[#queue+1]={at=t,bot=n,text=p.fallback,id=p.id,name=p.name,zone=p.zone,guild=p.guild} end end
    if not p.auto and not p.done and t-p.t>15 then p.done=true; queue[#queue+1]={at=t,bot=n,text=intent(p.text) or fromList(FILL),id=p.id,name=p.name,zone=p.zone,guild=p.guild} end
    if t-p.t>95 then pending[n]=nil end
  end
  if t>whoAt then askWho(); if IsInGuild() then GuildRoster() end whoAt=t+(candidates()<2 and 20 or (gm and asked9 and t-asked9<900) and 30 or 90) end
  if t>nextTalk then if candidates()<2 then nextTalk=t+3 else nextTalk=t+DB.gap*(.6+math.random()*.8); if #queue==0 then talk(); nextTalk=math.max(t,endAt)+DB.gap*(.6+math.random()*.8) end end end
  local i; for k,q in ipairs(queue) do if t>=q.at and (not i or q.at<queue[i].at) then i=k end end   -- 한 번에 하나씩, 말한 순서대로
  do local q=i and queue[i]
    if q then
      table.remove(queue,i); if q.talk then talking=q.bot end
      if q.guild then showGuild(q.bot,q.text) end
      local id,name,z=general()
      if q.trade then local i,n=trade(); if i then id,name,z=i,n,2 end end
      if not q.guild and isBot(q.bot) then show(q.bot,q.text,id,name,z) end
    end
  end
end)

SLASH_BOTCHATKR1="/봇대화"; SLASH_BOTCHATKR2="/botchat"
SlashCmdList.BOTCHATKR=function(m)
  m=(m or ""):gsub("%s","")
  if m=="버전" or m:lower()=="version" then
    local version=(GetAddOnMetadata and GetAddOnMetadata("BotChatKR","Version")) or "5.1.4"
    DEFAULT_CHAT_FRAME:AddMessage("|cffffd200Bot Chat KR|r   "..version.."   /   EmuCoach 8.1   /   18414")
    return
  end
  if m=="상태" or m:lower()=="status" then status();return end
  if m=="복구" or m:lower()=="repair" then
    if not DB.on then notice("대화가 꺼져 있습니다. 먼저 /봇대화 켜기");return end
    repair(true);if whoAt then whoAt=math.min(whoAt,now()+2) end;return
  end
  if m=="자동끄기" then
    DB.watchGeneral=false;channel.due=nil;channel.waiting=false;channel.manual=false;channel.bound=false
    notice("지역 이동 시 자동 복구를 껐습니다. 기존 채널은 유지합니다.");return
  end
  if m=="로컬끄기" or m=="로컬켜기" then DB.localChat=m=="로컬켜기";status();return end
  local n=tonumber(m)
  if n then DB.gap=math.max(10,math.min(600,n)); DB.on=true
  elseif m=="끄기" or m=="off" then DB.on=false; queue={};channel.waiting=false;channel.bound=false;channel.due=nil;channel.manual=false
  elseif m=="켜기" or m=="on" then DB.on=true
  elseif m=="말투" then DB.dress=DB.dress==false
    DEFAULT_CHAT_FRAME:AddMessage("|cffffd200봇 말투 지시문:|r "..(DB.dress==false and "꺼짐" or "켜짐"))
  elseif m=="농담" then DB.joke=DB.joke==false
  elseif m=="길드" then DB.guild=DB.guild==false
  elseif m=="llm" or m=="LLM" or m=="ai" then DB.llm=not DB.llm end
  if not topics then load() end
  status()
  local nm,here=0,facts(GetRealZoneText()); for _,t in ipairs(topics) do nm=nm+#t.O+#t.M+#t.E end
  DEFAULT_CHAT_FRAME:AddMessage(("|cffffd200봇 대화:|r %s, 주제 %d개, 대화 조각 %d개, 이 지역 퀘스트와 장소 %d개, 간격 약 %d초, 길드 농담 %s, 아는 봇 %d명, 접속한 길드원 %d명  (/봇대화 켜기, 끄기, 농담, 숫자)"):format(DB.on and "켜짐" or "꺼짐",#topics,nm,here and #here or 0,DB.gap,DB.joke==false and "꺼짐" or "가끔",#bots,#mates))
  DEFAULT_CHAT_FRAME:AddMessage(("|cffffd200LLM 응답:|r 질문 %d번 중 %d번 답함, 평균 %.1f초"):format(asked,got,got>0 and took/got or 0))
  local g=0; for _ in pairs(tried) do g=g+1 end
  DEFAULT_CHAT_FRAME:AddMessage(("|cffffd200봇 길드 배정:|r %s, 확인한 봇 %d명, 남은 가입 %d명%s  (/봇대화 길드: 켜기/끄기)"):format(DB.guild==false and "꺼짐" or "켜짐",g,#todo,(gm and gm<5) and ", GM 등급 부족" or fails>=3 and ", 길드를 찾지 못해 멈춤" or ""))
end
