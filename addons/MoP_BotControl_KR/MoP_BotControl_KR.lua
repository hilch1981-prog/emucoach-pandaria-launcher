-- The 50400 adapter keeps the user's old /botui aliases and position.
-- The player must click for each request. Never touch the chat edit box.
local db
local f = CreateFrame("Frame", "MoPBotControlKRFrame", UIParent)
f:SetSize(326, 244)
f:SetPoint("CENTER")
f:SetMovable(true)
f:SetClampedToScreen(true)
f:EnableMouse(true)
f:RegisterForDrag("LeftButton")
f:SetScript("OnDragStart", f.StartMoving)
f:SetScript("OnDragStop", function(self)
    self:StopMovingOrSizing()
    if not db then return end
    local point, _, relativePoint, x, y = self:GetPoint()
    db.point, db.relativePoint, db.x, db.y = point, relativePoint, x, y
end)
local bg=f:CreateTexture(nil,"BACKGROUND")
bg:SetAllPoints(true)
bg:SetTexture(0.035,0.055,0.065,0.95)
local edge=f:CreateTexture(nil,"ARTWORK")
edge:SetSize(300,1)
edge:SetPoint("TOPLEFT",13,-33)
edge:SetTexture(0.82,0.64,0.33,0.65)
local function text(parent, y, style, title)
    local t=parent:CreateFontString(nil,"OVERLAY",style)
    t:SetPoint("TOPLEFT",14,-y)
    t:SetWidth(298)
    t:SetJustifyH("LEFT")
    t:SetText(title or "")
    return t
end
text(f,10,"GameFontNormalLarge","봇 제어   |cffacbdbf·   판다리아 8.1|r")
local close=CreateFrame("Button",nil,f,"UIPanelCloseButton")
close:SetPoint("TOPRIGHT",-2,-2)
local feedback=text(f,207,"GameFontHighlightSmall","/봇   창 열기 및 닫기     /봇 던전   전투 준비")
local function hide()
    if db then db.hideOnLogin=true end
    f:Hide()
end
close:SetScript("OnClick",hide)
local function printInfo(s)
    DEFAULT_CHAT_FRAME:AddMessage("|cffe3bc78봇 제어|r   "..s)
end
local function button(parent,label,x,y,w,callback,tip)
    local b=CreateFrame("Button",nil,parent,"UIPanelButtonTemplate")
    b:SetSize(w,25)
    b:SetPoint("TOPLEFT",x,-y)
    b:SetText(label)
    b:SetScript("OnClick",callback)
    b:SetScript("OnEnter",function(self)
        GameTooltip:SetOwner(self,"ANCHOR_RIGHT")
        GameTooltip:SetText(label)
        GameTooltip:AddLine(tip,0.95,0.90,0.75,true)
        GameTooltip:Show()
    end)
    b:SetScript("OnLeave",function() GameTooltip:Hide() end)
    return b
end
local function panel()
    local p=CreateFrame("Frame",nil,f)
    p:SetAllPoints(true)
    return p
end
local party, dungeon = panel(),panel()
local place=text(dungeon,76,"GameFontNormal")
local roster=text(dungeon,99,"GameFontHighlight")
local note=text(dungeon,122,"GameFontHighlightSmall")
local function instance()
    local inside,kind=IsInInstance()
    if not inside or (kind~="party" and kind~="raid") then return nil end
    local name,_,_,difficulty=GetInstanceInfo()
    return (name or "이름 확인 불가")..(difficulty and difficulty~="" and " · "..difficulty or "")
end
local function readiness()
    local title=instance()
    if not title then return nil,"일반 던전이나 공격대에 들어가세요." end
    local raid=IsInRaid()
    local n=raid and GetNumGroupMembers() or GetNumSubgroupMembers()+1
    if n<2 then return nil,"먼저 파티를 구성하세요." end
    local reason
    local tanks,healers,dealer,unknown=0,0,0,0
    for i=1,n do
        local u=raid and ("raid"..i) or (i==n and "player" or "party"..i)
        local role=UnitGroupRolesAssigned(u)
        if role=="TANK" then tanks=tanks+1
        elseif role=="HEALER" then healers=healers+1
        elseif role=="DAMAGER" then dealer=dealer+1
        else unknown=unknown+1 end
        if not UnitExists(u) or not UnitIsConnected(u) then reason=reason or "접속이나 파티원 상태 확인 필요"
        elseif UnitIsDeadOrGhost(u) then reason=reason or "사망한 파티원이 있습니다."
        elseif UnitAffectingCombat(u) then reason=reason or "현재 전투가 끝날 때까지 기다리세요."
        elseif (UnitHealthMax(u) or 0)<=0 or (UnitHealth(u) or 0)<=0 then reason=reason or "파티원 생명력 확인 필요"
        elseif UnitHealth(u)<UnitHealthMax(u)*0.65 then reason=reason or "생명력 65% 미만 · 회복 대기"
        elseif role=="HEALER" and UnitPowerType(u)==0 then
            local maxMana=UnitPowerMax(u,0) or 0
            if maxMana<=0 then reason=reason or "힐러 마나 확인 필요"
            elseif (UnitPower(u,0) or 0)<maxMana*0.35 then reason=reason or "힐러 마나 35% 미만 · 회복 대기" end
        end
    end
    local group=("전체 %d   탱 %d   힐 %d   딜 %d   미지정 %d"):format(n,tanks,healers,dealer,unknown)
    return group,reason
end
local function refresh()
    local group,reason=readiness()
    place:SetText(instance() or "던전 밖")
    roster:SetText(group or "파티 정보 대기")
    note:SetText(reason or "파티 상태 확인 · 공격할 적을 선택하세요.")
    return reason
end
local function compatible()
    local version,build=GetBuildInfo()
    return version=="5.4.8" and tonumber(build)==18414
end
local last=-10
local function send(cmd, label, guard)
    if not compatible() then feedback:SetText("5.4.8 빌드 18414에서만 사용할 수 있습니다.") return end
    if guard=="enemy" and (not UnitExists("target") or not UnitCanAttack("player","target") or UnitIsDeadOrGhost("target")) then
        feedback:SetText("공격 가능한 적을 먼저 선택하세요.") return
    end
    if guard=="player" and (not UnitExists("target") or not UnitIsPlayer("target") or UnitIsUnit("target","player")) then
        feedback:SetText("관리할 플레이어봇을 먼저 선택하세요.") return
    end
    local now=GetTime()
    if now-last<0.5 then feedback:SetText("잠시 후 다시 눌러 주세요.") return end
    last=now
    local ok=pcall(SendChatMessage,cmd,"SAY")
    feedback:SetText(ok and label.." 요청 전송 · 결과는 서버 응답을 확인하세요." or "명령을 전송하지 못했습니다.")
end
local entries={
    {"봇 추가","add","게임 내 봇 선택 창을 요청합니다."},
    {"파티 관리","manageparty","파티 관리 창에서 행동과 따라오기를 확인하세요."},
    {"선택 봇","manageselectedbot","선택한 봇의 장비와 행동을 관리합니다.","player"},
    {"탱커 +1","addRoleBotsToGroup 3 1","방어 담당 1명"},
    {"힐러 +1","addRoleBotsToGroup 1 1","치유 담당 1명"},
    {"딜러 +1","addRoleBotsToGroup 2 1","공격 담당 1명"},
    {"공격","control attack","선택한 적을 공격하도록 요청합니다.","enemy"},
    {"따라오기","control follow","파티 봇에게 따라오기 명령을 보냅니다."},
    {"후퇴","control flee","봇에게 후퇴 명령을 보냅니다."},
    {"공격 태세","control aggressive","공격 태세 변경을 요청합니다."},
    {"끌어오기","control pulling","현재 적을 상대로 풀링을 요청합니다.","enemy"},
    {"딜러 +5","addRoleBotsToGroup 2 5","공격대에 공격 담당 5명 추가 요청"}
}
local allowed={}
for i,item in ipairs(entries) do
    local cmd=".bot "..item[2]
    local function act() send(cmd,item[1],item[4]) end
    allowed[cmd]=act
    button(party,item[1],12+101*((i-1)%3),74+31*math.floor((i-1)/3),99,act,item[3].."\n"..cmd)
end
button(dungeon,"다음 전투",12,163,99,function()
    local reason=refresh()
    if reason then feedback:SetText(reason) return end
    allowed[".bot control attack"]()
end,"파티원 상태를 다시 확인한 뒤 현재 적 공격을 한 번 요청합니다. 경로나 보스를 자동 진행하지 않습니다.")
button(dungeon,"따라오기",113,163,99,allowed[".bot control follow"],"파티 봇 따라오기 요청")
button(dungeon,"파티 관리",214,163,99,allowed[".bot manageparty"],"게임 내 파티 관리 열기")
local a,b
local function tab(d)
    if db then db.dungeon=d end
    if d then
        party:Hide();dungeon:Show();a:Enable();b:Disable();refresh()
        feedback:SetText("직접 대상을 선택하고 전투마다 눌러 주세요.")
    else
        party:Show();dungeon:Hide();b:Enable();a:Disable()
        feedback:SetText("버튼 위에 마우스를 올리면 명령을 볼 수 있습니다.")
    end
end
a=button(f,"파티 봇",12,40,149,function() tab(false) end,"봇 추가와 제어")
b=button(f,"던전 진행",165,40,148,function() tab(true) end,"파티 전체를 확인합니다. 유저와 봇을 추정해 나누지 않습니다.")
local elapsed=0
dungeon:SetScript("OnUpdate",function(_,dt)
    elapsed=elapsed+dt
    if elapsed>=1 then elapsed=0;refresh() end
end)
local function show(d)
    if db then db.hideOnLogin=false end
    f:Show()
    tab(d==true)
end
SLASH_MOPBOTCONTROLKR1="/botui"
SLASH_MOPBOTCONTROLKR2="/봇"
SLASH_MOPBOTCONTROLKR3="/mbot"
SlashCmdList.MOPBOTCONTROLKR=function(s)
    local msg=(s or ""):match("^%s*(.-)%s*$")
    if msg=="" then if f:IsShown() then hide() else show(db and db.dungeon) end
    elseif msg=="던전" or msg=="dungeon" then show(true)
    elseif msg=="파티" or msg=="party" then show(false)
    elseif allowed[msg] then allowed[msg]()
    else printInfo("/봇 파티 · /봇 던전 · 등록된 .bot 명령만 사용할 수 있습니다.") end
end
f:Hide()
local event=CreateFrame("Frame")
event:RegisterEvent("PLAYER_LOGIN")
event:SetScript("OnEvent",function()
    if type(MoPBotControlKRDB)~="table" then MoPBotControlKRDB={} end
    db=MoPBotControlKRDB
    local anchors={CENTER=true,TOP=true,BOTTOM=true,LEFT=true,RIGHT=true,TOPLEFT=true,TOPRIGHT=true,BOTTOMLEFT=true,BOTTOMRIGHT=true}
    if anchors[db.point] and anchors[db.relativePoint] and type(db.x)=="number" and type(db.y)=="number" then
        f:ClearAllPoints()
        f:SetPoint(db.point,UIParent,db.relativePoint,db.x,db.y)
    end
    if not db.hideOnLogin and compatible() then show(db.dungeon) end
    printInfo(compatible() and "/봇 파티 · /봇 던전" or "지원 대상은 5.4.8 빌드 18414입니다.")
end)
