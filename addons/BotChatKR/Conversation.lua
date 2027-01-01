local _,B=...
local L=EmuCoachBotLocale81
local W=B.world
local function paired()
    return MoPBotControlKR81 and MoPBotControlKR81.revision==1 and type(MoPBotControlKR81.receive)=="function"
end
function B.linked() return B.db and B.db.link~=false and paired() and L.supported() end
-- Expose only the optional party link. All channel and conversation
-- settings belong to BotChatKR's own slash command.
local function toggleParty()
    if not B.db then return end
    B.db.link=B.db.link==false
    if not B.db.link and MoPBotControlKR81 and MoPBotControlKR81.cancel then MoPBotControlKR81.cancel() end
    B.notice("파티 대화 연동 "..(B.linked() and "켜짐" or "꺼짐"))
end
BotChatKRBridge81={revision=1,enabled=B.linked,toggleParty=toggleParty,
    options=function(s) if s=="연동" then toggleParty() end end}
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
words("fleeOff","후퇴 꺼/후퇴 해제/후퇴 취소/후퇴 끝")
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
words("healing","살려줘/살려 줘/나 살려줘/나 힐/나 힐 좀/탱커 힐/단일힐/큰 힐/회개/파티힐/광역힐/보호막 좀/고치 줘/힐러 외생기/탱 살려")
words("revive","사제님 부활/부활 좀/전부 줘/전투부활")
words("dispel","해제해/디버프 풀어/적 버프 지워/마훔/대무/대규모 무효화")
words("interrupt","법사 차단/킥/짤/펫 차단/주문 잠금")
words("crowd","양변/사술/스턴/기절/침묵/얼려/공포/실명/절/덫/겨울잠/속박/참회/마비")
words("utility","재집결/방벽/정신 고리/자축/보축/구손 줘/도발해/탱 어글 잡아/법사 지능/인내/왕축/야징/검의/수도사 버프")
words("utility","자극 줘/환기 써/블러드/영웅심/시간 왜곡/생석 깔아/소환문 열어/눈속/속거/소실/은폐/점멸/공포의 수호물/흡혈/흡혈의 선물")
-- 5.5.0에서 더한 말. 위의 낱말은 그대로 두고, 역할을 붙인 말은 서버가 실제로 하는 범위에 맞게 안내만 나눈다.
words("roleAll","힐러만 따라와")
words("roleAttack","탱만 공격/방어 담당 먼저 쳐/딜러만 공격")
words("mana","마탐/마탐 좀")
words("followOff","대기/대기해/여기서 대기")
words("commands","명령어/명령어 목록/명령어 보기")
-- 파티에 쓰는 말의 목록. 봇 제어의 대화 탭도 이것을 그린다.
B.commandList={
    moves={{"공격","선택한 적을 함께 공격","없음"},{"따라와","파티 전체가 나를 따라옴","대기"},{"대기","제자리에 남음. 싸움은 계속함","따라와"},
        {"후퇴","후퇴 설정을 켬","후퇴 꺼"},{"선공 켜","적을 먼저 공격할 수 있음","선공 꺼"}},
    checks={{"휴식","새 공격 요청만 막음. 봇은 안 멈춤","가자"},{"마탐","마나가 차면 알려 줌","없음"},
        {"상태","생명력과 마나를 확인","없음"},{"물빵","마법사가 있는지 확인","없음"}},
    note="봇을 선택하고 후퇴나 선공을 치면 그 봇만 합니다."}
function B.commands()
    local function line(list)
        local t={}
        for i,v in ipairs(list) do t[i]="‘"..v[1].."’ "..v[2]..(v[3]~="없음" and " (되돌리기 ‘"..v[3].."’)" or "") end
        return table.concat(t," · ")
    end
    B.notice("봇이 움직이는 말  "..line(B.commandList.moves))
    B.notice("확인만 하는 말  "..line(B.commandList.checks))
    B.notice(B.commandList.note)
end
BotChatKRBridge81.commands=B.commandList
local recent={}
local lastKey,lastAt,toldAt
-- 이 지시들의 중복은 봇 제어의 C.send가 가린다. 단추와 /봇으로 보낸 것까지 알기 때문이다.
local shared={attack=1,follow=1,followOff=1,flee=1,fleeOff=1,aggro=1,aggroOff=1,add=1,party=1,selected=1,pull=1}
function B.party(event,text,who,guid,line)
    if not L.supported() or not B.db or not guid or guid~=UnitGUID("player") then return end
    if type(text)~="string" or #text>200 or text:find("[|\r\n]") then return end
    if not who or who:match("^[^%-]+")~=UnitName("player") then return end
    local k=text:gsub("%s+",""):gsub("[!.]+$","")
    local kind=intents[k] or L.off(text)
    -- Fixed command words stay commands. Everything else is talk and never becomes a command.
    if not kind then if B.chat then B.chat(text,event) end;return end
    local t=GetTime()
    if B.db.link==false and kind~="commands" then
        if t-(toldAt or -9)>5 then
            toldAt=t;B.notice("파티 대화 연동이 꺼져 있어 지시를 보내지 않았습니다. 켜려면 /봇대화 연동")
        end
        return
    end
    for id,seen in pairs(recent) do if t-seen>10 then recent[id]=nil end end
    local route=event:gsub("_LEADER$","")
    local marker=route..":"..tostring(line)
    if line and line~=0 and recent[marker] then return end
    if line and line~=0 then recent[marker]=t end
    -- 줄 번호가 없을 때만 같은 말이 두 번 전달된 것으로 본다. 잇달아 한 지시는 봇 제어가 가린다.
    local request=route..":"..kind
    if (not line or line==0) and not shared[kind] and request==lastKey and t-lastAt<.05 then return end
    lastKey,lastAt=request,t
    if kind=="commands" then B.commands();return end
    if not paired() then
        B.notice("파티 대화 연동은 봇 제어 1.3.0 이상을 켜야 합니다.")
        return
    end
    -- Never pass a sentence, a target string, or a command supplied by a chat message.
    MoPBotControlKR81.receive(kind,event:sub(10),guid)
end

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
-- 질문 하나와 답 하나. "봇끼리 AI"를 켠 경우에만 쓴다.
function B.topic()
    local source=pool()
    local i=#source>0 and B.draw("small",#source)
    return i and source[i]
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
    if normalized=="공개채널사용법" then return W.summary() end
    if normalized=="봇추가어떻게해요?" then return "/봇 파티 에서 봇 추가를 누르고 원하는 역할을 직접 고르세요." end
    if normalized=="던전준비어떻게해요?" then return "/봇 던전 에서 대기 사유를 확인하고 적을 선택하세요." end
end
