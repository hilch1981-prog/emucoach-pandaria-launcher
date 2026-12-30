local _,B=...
local L=EmuCoachBotLocale81
local W=B.world
local function paired()
    return MoPBotControlKR81 and MoPBotControlKR81.revision==1 and type(MoPBotControlKR81.receive)=="function"
end
function B.linked() return B.db and B.db.link~=false and paired() and L.supported() end
local switches={["상태"]=true,["연동"]=true,["복구"]=true,["자동켜기"]=true,["자동끄기"]=true,
    ["로컬켜기"]=true,["로컬끄기"]=true,["켜기"]=true,["끄기"]=true}
BotChatKRBridge81={revision=1,enabled=B.linked,
    status=function()
        if not B.db or not W.pref then return end
        return {summary=W.summary(),on=B.db.on,auto=W.pref.auto,ambient=B.db.ambient~=false,
            link=B.linked(),gap=B.db.gap,ai=B.db.llm,received=W.received}
    end,
    options=function(s)
        if not B.db or not W.pref then return end
        if switches[s] then B.slash(s)
        elseif s=="slower" or s=="faster" then
            B.db.gap=math.max(10,math.min(600,B.db.gap+(s=="slower" and 10 or -10)))
        end
    end}
local intents={}
local function words(kind,values)
    for s in values:gmatch("[^/]+") do intents[s:gsub("%s+","")]=kind end
end
words("rest","쉬자/잠깐/잠깐만/잠시만/기다려/화장실 좀/화장실/휴식/공격하지 마/공격 금지/아직 치지 마/치지 마/공격 중지/멈춰")
words("mana","엠탐/엠탐 좀/마나탐/마나 좀/마나 딸려/마나 딸린다/마나 부족/마나 없어요/엠 좀")
words("resume","가자/준비됐어/준비 됐어요/재개/출발하자")
words("status","상태/상태 확인/파티 상태/마나 확인/준비 확인/준비됐어?/준비됐나요?/힐러 마나?/지금 상태는?")
words("food","물빵/물빵 좀/물빵 주세요/법사님 물 주세요/물 좀 주세요/식탁 좀/빵 좀")
words("attack","공격/공격해/저거 쳐/저거 공격/대상 공격")
words("follow","따라와/따라오기/따라오기 켜/따라 와요")
words("followOff","따라오기 꺼/따라오지 마/따라오기 해제")
words("flee","후퇴/후퇴해/후퇴 켜")
words("fleeOff","후퇴 꺼/후퇴 해제")
words("aggro","선공 켜/공격 태세 켜")
words("aggroOff","선공 꺼/공격 태세 꺼/선공 해제")
words("party","파티 관리/봇 관리")
words("selected","선택 봇/선택 봇 관리")
words("add","봇 추가/파티 봇 추가")
words("pull","풀링해/풀링/끌어오기")
words("guide","탱만 공격/힐러만 따라와/탱커만 힐/달 메즈/법사 차단/나 힐/부활 좀")
words("unclear","시작/공격할까?/왜 공격했어?")
words("attack","지금 대상 잡자")
words("mana","물 마실게")
words("rest","지금 공격하지 마/공격하면 안 돼/아직 공격하지 마/때리지 마/공격 안 돼/공격 취소/공격 멈춰/공격 ㄴㄴ/아직 하지 마")
words("resume","휴식 끝")
words("follow","다들 따라와")
words("followOff","따라오기 풀어")
words("flee","다들 빠져")
words("fleeOff","그만 빠져")
words("aggro","먼저 공격해도 돼")
words("aggroOff","먼저 치지 마")
words("resources","마나 괜찮아?/다들 준비됐어?")
words("roster","뒤처진 사람 있어?/누구 죽었어?/죽었어/전멸했네")
words("progress","보스 잡았다/인던 끝?")
words("add","힐러 추가/탱 한 명/딜러 둘/특성별로 추가/보호기사 넣자/전장 장비로/PvP 장비")
words("party","파티 관리 열어")
words("selected","이 봇 설정/이 봇은 징표 대상을 쳐/달 징표 메즈 담당/장비 입어/물건 거래하자/특성 좀 바꾸자")
words("pull","탱이 당겨")
words("help","봇 명령어 알려줘")
words("mark","징표 찍어/차단 순서 정하자")
words("noStop","여기 고정/모든 행동 멈춰")
words("noTarget","탱만 계속 힐해")
words("noToggle","이 주문 자동 사용 꺼/다시 켜")
words("roleOnly","탱만 공격/방어 담당 먼저 쳐/딜러만 공격/힐러만 후퇴/딜러만 선공 꺼/힐러만 따라와")
words("food","법사님 식탁 좀/물빵 깔아줘/법사님 빵 만들어줘")
words("healing","나 힐/나 힐 좀/탱커 힐/단일힐/큰 힐/회개/파티힐/광역힐/보호막 좀/고치 줘/힐러 외생기/탱 살려")
words("revive","사제님 부활/부활 좀/전부 줘/전투부활")
words("dispel","해제해/디버프 풀어/적 버프 지워/마훔/대무/대규모 무효화")
words("interrupt","법사 차단/킥/짤/펫 차단/주문 잠금")
words("crowd","양변/사술/스턴/기절/침묵/얼려/공포/실명/절/덫/겨울잠/속박/참회/마비")
words("utility","재집결/방벽/정신 고리/자축/보축/구손 줘/도발해/탱 어글 잡아/법사 지능/인내/왕축/야징/검의/수도사 버프")
words("utility","자극 줘/환기 써/블러드/영웅심/시간 왜곡/생석 깔아/소환문 열어/눈속/속거/소실/은폐/점멸/공포의 수호물/흡혈/흡혈의 선물")
local recent={}
local lastKey,lastAt
function B.party(event,text,who,guid,line)
    if not L.supported() or not B.db or B.db.link==false or not guid or guid~=UnitGUID("player") then return end
    if type(text)~="string" or #text>96 or text:find("[|\r\n]") then return end
    if not who or who:match("^[^%-]+")~=UnitName("player") then return end
    local k=text:gsub("%s+",""):gsub("[!.]+$","")
    local kind=intents[k]
    if not kind then return end
    local t=GetTime()
    for id,seen in pairs(recent) do if t-seen>10 then recent[id]=nil end end
    local route=event:gsub("_LEADER$","")
    local marker=route..":"..tostring(line)
    if line and line~=0 and recent[marker] then return end
    if line and line~=0 then recent[marker]=t end
    local request=route..":"..kind
    if request==lastKey and t-lastAt<.35 then return end
    lastKey,lastAt=request,t
    if not paired() then
        if kind=="status" or kind=="mana" or kind=="rest" then B.notice("파티 대화 연동은 봇 제어 1.3.0 이상을 켜야 합니다.") end
        return
    end
    -- Never pass a sentence, a target string, or a command supplied by a chat message.
    MoPBotControlKR81.receive(kind,event:sub(10),guid)
end

-- Speaker-independent topics. No zone, loot, invitation or quest-progress simulation.
local common={
    {"초행이라고 미리 말해도 괜찮을까요?","그럼요. 갈림길에서 한 번씩 기다리면 되잖아요.","설명은 짧게, 출발은 천천히요."},
    {"다들 징표는 어떻게 맞춰요?","해골부터 잡기로 먼저 약속해요.","저도 헷갈릴 때는 파티장 대상부터 봐요."},
    {"새로 파티 꾸릴 때 뭘 먼저 보세요?","방어랑 치유 맡을 분부터요.","희망 역할도 먼저 물어보면 좋더라고요."},
    {"둘이 동시에 차단 쓰면 좀 아깝죠?","첫 번째, 두 번째 순서 정하면 편해요."},
    {"물 마실 시간은 어떻게 맞춰요?","다음 무리 앞에서 치유 담당 마나부터 봐요."},
    {"누가 길 알려줄 때 제일 잘 알아듣는 설명은요?","지도에 보이는 길이랑 큰 건물 기준이요."},
    {"가방 한 칸 남으면 뭘 버리세요?","버리기 전에 퀘스트 물건인지부터 확인해요."},
    {"파티 모집 글에 뭘 적어야 잘 보여요?","던전 이름이랑 빈 역할, 출발 시간 정도요."},
    {"첫 던전은 딜이 제일 걱정돼요.","바닥 피하고 대상 맞추는 게 먼저예요."},
    {"긴 전투 끝나면 제일 먼저 보는 게 뭐예요?","다 살아 있는지부터요.","전 마나부터 봅니다."},
    {"다들 전투 전에 음식 챙기세요?","가방에 있는지 보고 없으면 미리 말해요."},
    {"죽고 나서 바로 무덤으로 갈까요?","부활 가능한 분이 있는지 물어보고요."},
    {"낚시할 때 뭐가 제일 힘들어요?","가방 빈칸을 남겨 두는 일이요."},
    {"같은 던전 또 가도 재미있어요?","역할 바꾸면 보이는 게 달라서요."},
    {"공략 처음 볼 때 어디부터 보세요?","제 역할이랑 꼭 피할 기술만 먼저 봐요."},
    {"탈것 고를 때 속도 말고 중요한 건요?","좁은 문을 지나갈 때 시야 안 가리는 거요."},
    {"수리랑 가방 정리 중 자꾸 잊는 건?","둘 다요. 준비할 때 목록이 필요해요."},
    {"보스 앞에서 잠깐 쉬어 가도 되죠?","시작하기 전에 얘기해 주면 오히려 좋죠."},
    {"지도 보고도 길 잃어본 적 있어요?","입구랑 출구가 같을 줄 알았죠."},
    {"처음 같이 가는 분들이랑 뭐부터 맞춰요?","진행 속도요. 천천히 볼지 빨리 갈지 정해요."},
}
local guild={
    {"길드 일정 잡을 때 시간대는 어떻게 써요?","날짜랑 저녁 몇 시인지 같이 적어요."},
    {"다음에 같이 해 볼 만한 건 뭐가 있을까요?","예전 던전을 가볍게 한 바퀴 도는 건 어때요?"},
    {"길드원한테 제일 고마울 때가 언제예요?","처음 가는 길에서 기다려 줄 때요."},
    {"초보분들이 질문하기 편하려면요?","줄임말보다 이름을 그대로 써 주면 좋죠."},
    {"길드 모임 기념 사진은 어디가 좋을까요?","다들 오기 쉬운 곳이요. 꾸미는 건 그다음에요."},
    {"길드에 장인이 많으면 좋은 점은요?","재료부터 물어볼 수 있잖아요."},
}
local function pool()
    if B.pool then return B.pool end
    local p={}
    for _,pair in ipairs(BotChatKRQuestions or {}) do
        local body=table.concat(pair," ")
        if #pair==2 and not body:find("[{}|]") and not body:find("방금") and not body:find("초대") and not body:find("희귀") then
            p[#p+1]=pair
        end
    end
    B.pool=p
    return p
end
local lastSpeaker={}
function B.topic(isGuild,a,b)
    local small=pool()
    local source=isGuild and guild or common
    if not isGuild and #small>0 and math.random(3)==1 then source=small end
    local id=source==guild and "guild" or source==common and "world" or "small"
    local d=B.db.rotation
    local start=tonumber(d[id]) or math.random(#source)
    local pick,idx
    for i=1,#source do
        idx=(start+i-1)%#source+1
        pick=source[idx]
        if lastSpeaker[a]~=pick and lastSpeaker[b]~=pick then break end
    end
    d[id]=idx;lastSpeaker[a]=pick;lastSpeaker[b]=pick
    return pick
end
function B.quest(q)
    q=q and q:match("^%s*(.-)%s*$")
    if not q or #q<3 or #q>110 or q:find("[|\r\n]") then return "찾을 퀘스트 제목을 입력하세요." end
    local faction=UnitFactionGroup("player")
    local side=faction=="Horde" and "H" or faction=="Alliance" and "A" or "-"
    local found={}
    for zone,area in pairs(BotChatKRQ or {}) do
        if area[3]:find(q,1,true) then
            for line in area[3]:gmatch("[^\n]+") do
                if line:find(q,1,true) then
                    local col={}
                    for v in (line.."\t"):gmatch("([^\t]*)\t") do col[#col+1]=v end
                    if col[4] and (col[2]=="" or col[2]==side) and col[4]:find(q,1,true) then
                        local goal=(col[5] or "")~="" and " · 목표 "..col[5] or ""
                        local dest=(col[12] or "")~="" and " · 완료 "..col[12] or ""
                        local pos=tonumber(col[13]) and tonumber(col[14]) and " ("..col[13]..", "..col[14]..")" or ""
                        local label=zone.." · "..col[4]..goal..dest..pos
                        if col[4]==q then return label end
                        found[#found+1]=label
                    end
                end
            end
        end
    end
    if #found==0 then return "현재 진영 자료에서 일치하는 퀘스트를 찾지 못했습니다." end
    table.sort(found)
    return found[1]..(#found>1 and " 외 "..(#found-1).."건 · 제목을 더 입력하세요." or "")
end
function B.answer(text)
    local q=text:match("^퀘스트%s+(.+)$") or text:match("^퀘%s+(.+)$")
    if q then return B.quest(q) end
    local normalized=text:gsub("%s+","")
    if normalized=="공쳇사용법" or normalized=="공쳇어떻게써요?" then return W.summary() end
    if normalized=="봇추가어떻게해요?" then return "/봇 파티 에서 봇 추가를 누르고 원하는 역할을 직접 고르세요." end
    if normalized=="던전준비어떻게해요?" then return "/봇 던전 에서 대기 사유를 확인하고 적을 선택하세요." end
end
