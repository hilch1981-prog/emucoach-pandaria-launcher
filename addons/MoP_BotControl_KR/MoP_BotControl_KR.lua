local _,C=...
local L=EmuCoachBotLocale81
local function tableOrNew(v) return type(v)=="table" and v or {} end
local function clamp(n,lo,hi,default)
    n=tonumber(n)
    if not n or n~=n then return default end
    return math.max(lo,math.min(n,hi))
end
local function migrate()
    local d=tableOrNew(MoPBotControlKRDB)
    C.db=d;MoPBotControlKRDB=d
    d.tab=d.tab or (d.dungeon and "dungeon" or "party")
    d.scale=clamp(d.scale,.8,1.25,1)
    d.miniPos=tableOrNew(d.miniPos)
    d.quickPos=nil;d.keys=tableOrNew(d.keys)
    d.plan=tableOrNew(d.plan)
    for k,n in pairs({TANK=1,HEALER=1,DAMAGER=3}) do d.plan[k]=math.floor(clamp(d.plan[k],0,5,n)) end
    d.prefer=math.floor(clamp(d.prefer,1,#C.classes,1))
    local fav,seen={},{}
    for _,id in ipairs(tableOrNew(d.favorites)) do
        if C.actions[id] and not seen[id] and #fav<6 then fav[#fav+1]=id;seen[id]=true end
    end
    d.favorites=#fav>=4 and fav or {"attack","follow","flee","aggroOff","party"}
    d.schema=2
    C.layout()
    if d.openAtLogin~=nil and type(d.openAtLogin)~="boolean" then d.openAtLogin=nil end
    if (d.openAtLogin or (d.openAtLogin==nil and not d.hideOnLogin)) and L.supported() then
        if d.mini then C.view(true) else C.open(d.tab) end
    end
end

local open={["파티"]="party",party="party",["던전"]="dungeon",dungeon="dungeon",
            ["구성"]="plan",["봇 상태"]="bots",["봇상태"]="bots",["확인"]="bots",["대화"]="chat",["내역"]="history",["설정"]="settings"}
local rest={["엠탐"]="mana",["휴식"]="rest",["쉬자"]="rest",["재개"]="resume",["가자"]="resume"}
function C.slash(s)
    if not C.db or type(s)~="string" or s:find("[\r\n]") then return end
    local d=C.db
    local m=s:match("^%s*(.-)%s*$")
    if m=="" then
        if C.main:IsShown() or C.mini:IsShown() then C.hide() else C.view(d.mini or false) end
    elseif open[m] then C.open(open[m])
    elseif C.alias[m] then C.send(C.alias[m])
    elseif L.off(m) then C.send(L.off(m))
    elseif m=="소형" then C.view(true)
    elseif m=="전체" then C.view(false)
    elseif m=="상태" then C.details()
    elseif m=="게임 메뉴" then
        d.gameMenu=not d.gameMenu
        C.notice(d.gameMenu and "봇 메뉴를 게임의 대화창에 표시합니다." or "봇 메뉴를 봇 제어 창 안에 표시합니다.")
    elseif m=="빠른" or m=="빠른 단추" then C.toggleQuick()
    elseif m=="구조" or m=="구조 단추" then C.toggleAid()
    elseif m=="자동 요청" then C.toggleAuto();C.notice("자동 요청 "..(C.db.autoAid~=false and "켜짐" or "꺼짐"))
    elseif m:match("^단축키") then C.keySlash(m:match("^단축키%s*(.*)$"))
    elseif rest[m] then C.pause(rest[m],C.snapshot())
    elseif m=="잠금" then d.locked=not d.locked
    elseif m=="위치 초기화" then C.layout(true)
    elseif m=="복구" then
        d.scale=1;d.locked=false
        C.layout(true);C.open("party")
        C.notice("파티 창을 기본 위치와 크기로 열었습니다. 즐겨찾기와 계획은 유지됩니다.")
    elseif m=="진단" or m=="진단 미리보기" then C.preview()
    elseif m:match("^크기 %d+$") then d.scale=clamp(tonumber(m:match("%d+$"))/100,.8,1.25,1);C.layout()
    elseif m:match("^선호 ") then
        local cls=m:match("^선호 (.+)$")
        for i,name in ipairs(C.classes) do if cls==name or (i==1 and cls=="없음") then d.prefer=i;C.open("plan");return end end
        C.notice("직업 이름을 확인하세요. 예시는 /봇 선호 마법사 입니다.")
    elseif L.options(m) then C.notice("표시 설정 변경 · "..m)
    else C.notice("/봇 파티 · 추가 · 관리 · 선택 · 공격 · 봇 상태 · 대화 · 던전 · 소형 · 구성 · 내역 · 설정 · 복구 · 휴식 · 재개 · 빠른 · 구조 · 자동 요청 · 단축키") end
    C.refresh()
end
SLASH_MOPBOTCONTROLKR1="/botui"
SLASH_MOPBOTCONTROLKR2="/봇"
SLASH_MOPBOTCONTROLKR3="/mbot"
SlashCmdList.MOPBOTCONTROLKR=C.slash
MoPBotControlKR81={revision=1,receive=C.speech,openChat=function() if C.db then C.open("chat") end end}
local events=CreateFrame("Frame")
events:RegisterEvent("UNIT_TARGET")
for _,e in ipairs({"PLAYER_LOGIN","PLAYER_ENTERING_WORLD","GROUP_ROSTER_UPDATE","PLAYER_TARGET_CHANGED",
    "ZONE_CHANGED_NEW_AREA","PLAYER_REGEN_DISABLED","PLAYER_REGEN_ENABLED","UI_SCALE_CHANGED","DISPLAY_SIZE_CHANGED"}) do events:RegisterEvent(e) end
for _,e in ipairs(L.events) do events:RegisterEvent(e) end
events:SetScript("OnEvent",function(_,e,...)
    if e=="PLAYER_LOGIN" then
        migrate()
        if not L.supported() then C.notice("지원 대상은 5.4.8 빌드 18414입니다.")
        elseif L.legacy() then C.notice("이전 봇 대화가 메뉴를 표시합니다. 5.2.0 이상으로 업데이트하세요.")
        elseif DEFAULT_CHAT_FRAME then
            local hint=not C.main:IsShown() and not C.mini:IsShown() and "창 숨김  ·  미니맵 로봇 아이콘 또는 /봇 파티로 열기  ·  /봇 복구로 위치 초기화" or
                "/봇 추가 · /봇 선택 · /봇 확인 · /봇 소형 · /봇 설정"
            DEFAULT_CHAT_FRAME:AddMessage("|cff83e1cb[봇 제어]|r  "..hint)
        end
        return
    end
    if not C.db or not L.supported() then return end
    if e=="PLAYER_ENTERING_WORLD" then C.layoutMinimap() end
    if e=="UNIT_TARGET" then C.checkAttack();return end
    if e:find("^CHAT_MSG_") then C.reply(e,...);return end
    if e=="PLAYER_REGEN_DISABLED" then
        if C.fleeing(C.snapshot())>0 then
            C.notice("후퇴가 켜져 있어 봇이 싸우지 않습니다. 풀려면 ‘공격’이나 ‘후퇴 꺼’","후퇴 켜짐 · 봇이 싸우지 않습니다")
        end
        if C.db.autoMini and C.main:IsShown() then C.auto=true;C.view(true,true) end
    elseif e=="PLAYER_REGEN_ENABLED" then
        if C.auto then C.auto=nil;C.view(false,true) end
    elseif e=="PLAYER_TARGET_CHANGED" then C.askSoon()
    elseif e=="UI_SCALE_CHANGED" or e=="DISPLAY_SIZE_CHANGED" then C.layout() end
    local s=C.snapshot();C.invalidate(s);C.refresh(s)
end)
local elapsed=0
events:SetScript("OnUpdate",function(_,dt)
    if C.closeMenu then C.closeMenu=nil;CloseGossip() end
    if C.db and (C.peekAt or C.peekGuid) then C.peek() end
    elapsed=elapsed+dt
    if elapsed<1 then return end
    elapsed=0
    if not C.db or not L.supported() then return end
    C.expire();C.checkAttack()
    if C.main:IsShown() or C.mini:IsShown() or C.manaWait or C.rest then
        local s=C.snapshot()
        C.invalidate(s);C.tickParty(s);C.refresh(s)
    end
end)
