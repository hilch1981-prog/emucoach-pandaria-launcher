-- UI for the 5.4.8 client. No protected templates or changes to Blizzard click handlers.
local _,C=...
local L=EmuCoachBotLocale81
local amber="|cffffd682"
local green="|cff83e1cb"
local pale="|cffaec5d1"
local warn="|cffffa778"
local W,H=532,456
local function rect(f,x,y,w,h,r,g,b,a,layer)
    local t=f:CreateTexture(nil,layer or "BACKGROUND")
    t:SetPoint("TOPLEFT",x,-y);t:SetSize(w,h)
    t:SetTexture(r,g,b,a or 1)
    return t
end
local function text(f,x,y,w,h,s,font)
    local t=f:CreateFontString(nil,"OVERLAY",font or "GameFontHighlight")
    t:SetPoint("TOPLEFT",x,-y);t:SetSize(w,h)
    t:SetJustifyH("LEFT");t:SetJustifyV("MIDDLE")
    t:SetText(s or "")
    return t
end
local function bar(f,x,y,w) rect(f,x,y,w,1,.38,.51,.54,.55,"BORDER") end
local function block(f,x,y,w,h)
    rect(f,x,y,w,h,.076,.13,.16,.96,"BORDER")
    rect(f,x,y,3,h,.31,.7,.64,1,"ARTWORK")
end
local function frame(name,w,h,dx,dy)
    local f=CreateFrame("Frame",name,UIParent)
    f:SetSize(w,h);f:SetPoint("CENTER",UIParent,"CENTER",dx,dy)
    f:SetClampedToScreen(true);f:EnableMouse(true);f:SetMovable(true)
    f:SetFrameStrata("DIALOG")
    f:RegisterForDrag("LeftButton")
    f:SetScript("OnDragStart",function(self)
        if C.db and not C.db.locked and not C.edit then self:StartMoving() end
    end)
    f:SetScript("OnDragStop",function(self)
        self:StopMovingOrSizing()
        if self.storage then
            local p,_,r,x,y=self:GetPoint()
            local d=self.storage
            d.point,d.relativePoint,d.x,d.y=p,r,x,y
        end
    end)
    rect(f,0,0,w,h,.35,.44,.48,1)
    rect(f,1,1,w-2,h-2,.029,.054,.072,.995,"BORDER")
    rect(f,1,1,w-2,2,.83,.62,.29,1,"ARTWORK")
    f:Hide()
    return f
end
local function button(f,x,y,w,h,label,fn,help)
    local b=CreateFrame("Button",nil,f)
    b:SetPoint("TOPLEFT",x,-y);b:SetSize(w,h)
    local bg=rect(b,0,0,w,h,.11,.19,.235,1)
    b.surfaces={bg,rect(b,0,h-1,w,1,.33,.51,.54,.75,"BORDER"),
        rect(b,0,0,w,h,1,.8,.4,.16,"HIGHLIGHT")}
    local font=b:CreateFontString(nil,"OVERLAY","GameFontHighlight")
    font:SetPoint("CENTER");font:SetWidth(w-5);font:SetJustifyH("CENTER")
    b:SetFontString(font)
    b:SetNormalFontObject("GameFontHighlight")
    b:SetText(label)
    b:SetScript("OnClick",function(self)
        if not self.reason then fn(self) end
    end)
    b.info=help
    b:SetScript("OnEnter",function(self)
        local tip=type(self.info)=="function" and self.info(self) or self.info
        if not tip and not self.reason then return end
        GameTooltip:SetOwner(self,"ANCHOR_RIGHT")
        GameTooltip:AddLine(self:GetText(),1,.85,.5,true)
        if type(tip)=="string" then GameTooltip:AddLine(tip,.86,.92,.96,true) end
        if self.reason then GameTooltip:AddLine(self.reason,1,.63,.4,true) end
        GameTooltip:Show()
    end)
    b:SetScript("OnLeave",function() GameTooltip:Hide() end)
    function b:paint(active,reason)
        if self.painted and self.active==active and self.reason==reason then return end
        self.painted=true;self.active=active;self.reason=reason
        if reason then bg:SetTexture(.073,.105,.124,1);font:SetTextColor(.58,.64,.68)
        elseif active then bg:SetTexture(.085,.32,.305,1);font:SetTextColor(1,.94,.77)
        else bg:SetTexture(.11,.19,.235,1);font:SetTextColor(.95,.965,.98) end
    end
    return b
end
local function set(f,v) if f:GetText()~=v then f:SetText(v) end end
local function visible(f,on) if on then f:Show() else f:Hide() end end
local main=frame("MoPBotControlKRFrame",W,H,0,0)
local mini=frame("MoPBotMini81",500,90,0,-180)
local prompt=frame("MoPBotConfirm81",388,148,0,145)
C.main,C.mini,C.prompt=main,mini,prompt
prompt:SetFrameStrata("FULLSCREEN_DIALOG")
text(prompt,14,8,360,21,"파티 대화  ·  10초 안에 직접 확인","GameFontNormal")
local confirmTitle=text(prompt,14,31,360,24,nil,"GameFontNormalLarge")
local confirmHelp=text(prompt,14,56,360,48,nil,"GameFontHighlightSmall")
button(prompt,14,109,173,28,"요청 보내기",C.confirm):paint(true)
button(prompt,193,109,180,28,"취소",C.cancel)
function C.ask(title,scope,help)
    set(confirmTitle,title.."   "..green..scope.."|r")
    set(confirmHelp,help)
    prompt:Show()
end
text(main,16,10,240,23,"봇 제어  "..pale.."·  1.3.0|r","GameFontNormalLarge")
local linkLabel=text(main,212,11,145,22)
local lockButton=button(main,362,9,56,26,"잠금",function() C.slash("잠금") end,"전체 창과 소형 바의 이동 잠금을 전환합니다.")
button(main,423,9,54,26,"소형",function() C.view(true) end,"마지막 탭을 기억하고 즐겨찾기만 표시합니다.")
button(main,482,9,36,26,"닫기",function() C.hide() end)
local panels,tabs={},{}
local order={"party","dungeon","plan","chat","history","settings"}
local names={"파티","던전","구성","대화","내역","설정"}
for i,tab in ipairs(order) do
    local value=tab
    tabs[value]=button(main,14+(i-1)*85,43,79,30,names[i],function() C.open(value) end)
    local panel=CreateFrame("Frame",nil,main)
    panel:SetPoint("TOPLEFT",14,-83);panel:SetSize(504,310)
    panels[value]=panel;panel:Hide()
end
bar(main,14,396,504)
local info=text(main,16,400,500,26)
local note=text(main,16,427,500,19,nil,"GameFontHighlightSmall")
local function help(id,s)
    local a=C.actions[id]
    return a.help.."\n적용 범위  "..C.range(id,s)..(C.db.commands and "\n"..a.cmd or "")
end
local controls={}
local function action(f,x,y,w,id,label,dungeon)
    local a=C.actions[id]
    local b=button(f,x,y,w,32,label or a.caption,function() C.send(id,dungeon) end,function() return help(id,C.snapshot()) end)
    b.key,b.dungeon=id,dungeon;controls[#controls+1]=b
    return b
end
local party=panels.party
block(party,0,0,504,61)
local selected=text(party,13,4,480,25)
local selectedReason=text(party,13,29,480,25,nil,"GameFontHighlightSmall")
for i,id in ipairs({"add","party","selected"}) do action(party,(i-1)*170,70,164,id) end
action(party,0,109,249,"attack")
action(party,255,109,249,"pull")
local partyState=text(party,3,146,500,24)
bar(party,0,175,504)
text(party,3,179,500,24,pale.."따라오기는 파티 전체에, 후퇴와 공격 태세는 선택에 따라 적용됩니다.|r","GameFontHighlightSmall")
for i,id in ipairs({"follow","flee","aggro"}) do
    action(party,(i-1)*170,208,164,id)
    action(party,(i-1)*170,246,164,id.."Off")
end
local partyBottom=text(party,2,283,500,26,nil,"GameFontHighlightSmall")

local dungeon=panels.dungeon
local zone=text(dungeon,2,0,352,24,nil,"GameFontNormal")
local roleIndex,page=0,1
local roleBtn=button(dungeon,364,0,140,24,"역할 전체",function()
    roleIndex=(roleIndex+1)%5;page=1;C.refresh()
end,"표시하는 역할만 바꿉니다. 준비 검사에는 모든 파티원이 포함됩니다.")
local counts=text(dungeon,2,25,500,20,nil,"GameFontHighlightSmall")
local rows={}
for i=1,5 do
    local y=48+(i-1)*31
    rect(dungeon,0,y,504,29,.07,.13,.16,i%2==1 and .98 or .58,"BORDER")
    rows[i]={text(dungeon,7,y,145,29),text(dungeon,155,y,100,29,nil,"GameFontHighlightSmall"),
        text(dungeon,259,y,237,29,nil,"GameFontHighlightSmall")}
end
local function flip(step) page=page+step;C.refresh() end
button(dungeon,0,205,44,24,"이전",function() flip(-1) end)
local counter=text(dungeon,53,205,61,24)
button(dungeon,112,205,44,24,"다음",function() flip(1) end)
local moreBtn=button(dungeon,163,205,155,24,"대기 사유",function() C.details() end,"숨겨진 행을 포함해 전체 대기 사유를 내 화면에 표시합니다.")
local pause=button(dungeon,325,205,179,24,"휴식",function() C.pause(C.rest and "resume" or "rest",C.snapshot()) end)
local wait=text(dungeon,2,233,500,38)
action(dungeon,0,277,164,"attack","다음 전투",true)
action(dungeon,170,277,164,"follow")
action(dungeon,340,277,164,"party")

local plan=panels.plan
text(plan,2,2,502,24,"선호 파티 구성","GameFontNormalLarge")
text(plan,2,31,500,24,"본인 포함 목표 인원입니다. 봇 추가 메뉴에서 역할을 직접 골라 주세요.","GameFontHighlightSmall")
local needs={}
for i=1,3 do
    local role=C.order[i]
    local y=62+(i-1)*44
    block(plan,0,y,504,38)
    needs[i]=text(plan,13,y,350,38)
    local function change(n)
        C.db.plan[role]=math.max(0,math.min(5,C.db.plan[role]+n));C.refresh()
    end
    button(plan,373,y+5,54,28,"−",function() change(-1) end)
    button(plan,433,y+5,60,28,"+",function() change(1) end)
end
local classBtn=button(plan,0,202,196,30,"선호 없음",function()
    C.db.prefer=C.db.prefer%#C.classes+1;C.refresh()
end,"클릭할 때마다 선호 직업을 바꿉니다. /봇 선호 마법사처럼 입력해도 됩니다.")
local classInfo=text(plan,207,202,294,30)
local total=text(plan,2,236,500,34)
button(plan,0,277,249,32,"기본 구성 복원",function() C.db.plan={TANK=1,HEALER=1,DAMAGER=3};C.db.prefer=1;C.refresh() end)
action(plan,255,277,249,"add")

local history=panels.history
local logPage=1
text(history,2,0,500,28,"최근 요청   "..pale.."·   현재 접속 중 최대 12개만 보관|r","GameFontNormal")
local logs={}
for i=1,6 do
    local y=36+(i-1)*35
    bar(history,0,y,504)
    logs[i]={text(history,1,y+1,68,33,nil,"GameFontHighlightSmall"),text(history,75,y+1,166,33),
        text(history,245,y+1,143,33,nil,"GameFontHighlightSmall"),text(history,391,y+1,112,33)}
end
text(history,1,246,500,30,"서버 응답은 행동 완료와 다를 수 있습니다. 자동 재시도는 하지 않습니다.","GameFontHighlightSmall")
local logBtn=button(history,0,279,249,30,"이전 요청",function() logPage=3-logPage;C.refresh() end)
button(history,255,279,249,30,"내역 비우기",function() C.history={};logPage=1;C.refresh() end)

local settings=panels.settings
local opts={}
local function option(i,fn,tip)
    opts[i]=button(settings,((i-1)%2)*255,math.floor((i-1)/2)*38,249,32,"",function() fn();C.refresh() end,tip)
end
option(1,function()
    local v=L.settings().mode;C.slash(v=="both" and "원문" or v=="original" and "한글" or "병기")
end,"다음에 여는 봇 메뉴부터 한국어, 한·영 병기, 원문 순서로 전환합니다.")
option(2,function() C.slash(L.settings().replies==false and "대사 켜기" or "대사 끄기") end,"확인된 봇의 서버 응답 번역만 전환합니다.")
option(3,function() C.db.commands=not C.db.commands end,"버튼 도움말에서 실제 전송할 서버 명령을 확인합니다.")
option(4,function() C.db.autoMini=not C.db.autoMini end,"전투를 시작할 때 전체 창을 소형으로 바꾸고 전투 후 복원합니다.")
option(5,function() C.slash("크기 "..(C.db.scale<=.8 and 80 or math.floor(C.db.scale*100+.5)-5)) end)
option(6,function() C.slash("크기 "..math.min(125,math.floor(C.db.scale*100+.5)+5)) end)
option(7,function() C.slash("위치 초기화") end,"전체 창과 소형 바를 기본 위치로 되돌립니다.")
option(8,function() C.slash(L.settings().diagnostic and "진단 끄기" or "진단 켜기") end,"봇 메뉴의 미번역 문구 유형만 셉니다. 이름과 원문은 기록하지 않습니다.")
option(9,function() C.preview() end,"선택한 내용을 복사하려면 Ctrl+C를 누르세요. 자동으로 전송하지 않습니다.")
option(10,function() C.slash("진단 초기화") end)
local function chat(s)
    if BotChatKRBridge81 and BotChatKRBridge81.revision==1 then BotChatKRBridge81.options(s)
    else C.notice("공쳇과 파티 대화는 봇 대화 5.2.0 이상을 켜야 사용할 수 있습니다.") end
end
option(11,function() chat("상태") end)
option(12,function() chat("연동") end,"내 파티 대화를 인식할지 선택합니다. 행동 요청은 반드시 버튼으로 확인해야 합니다.")
local settingInfo=text(settings,2,234,502,72,nil,"GameFontHighlightSmall")
local function yn(b) return b and "켜짐" or "꺼짐" end
local talk=panels.chat
block(talk,0,0,504,69)
local worldStatus=text(talk,13,3,477,40,nil,"GameFontHighlight")
local talkStatus=text(talk,13,43,477,22,nil,"GameFontHighlightSmall")
local talkButtons={}
local talkTips={
    "내 파티·인스턴스 대화를 읽어 확인창과 준비 안내를 표시합니다.",
    "공쳇 가입 상태와 표시 탭을 확인합니다. 수동 퇴장 후에는 자동 참여도 다시 켭니다.",
    "자동 참여를 꺼도 현재 참여 중인 채널에서는 나가지 않습니다.",
    "내 화면의 봇 잡담만 전환합니다. 실제 이용자 채팅은 유지됩니다.",
    "잡담 사이의 평균 대기 시간을 10초 줄입니다. 최솟값은 10초입니다.",
    "잡담 사이의 평균 대기 시간을 10초 늘립니다. 최댓값은 600초입니다.",
    "공쳇 대화와 길드 잡담을 전환합니다. 파티 제어 연동은 별도입니다.",
    "참여 상태, 봇 후보 수, 실제 채널 글 수신 여부를 내 대화창에 표시합니다."
}
for i=1,8 do
    talkButtons[i]=button(talk,((i-1)%2)*255,79+math.floor((i-1)/2)*37,249,31,"",
        function(self) chat(self.option);C.refresh() end,talkTips[i])
end
local examples=text(talk,3,230,498,78,nil,"GameFontHighlightSmall")
local function drawChat()
    local bridge=BotChatKRBridge81
    local s=bridge and bridge.revision==1 and bridge.status and bridge.status()
    set(worldStatus,s and s.summary or "봇 대화 5.2.0 이상이 필요합니다.")
    set(talkStatus,s and (pale.."잡담 간격 약 "..s.gap.."초   ·   서버 AI "..yn(s.ai).."   ·   봇 대사는 내 화면 전용|r") or "런처에서 봇 대화를 설치한 뒤 캐릭터 선택 화면에서 켜세요.")
    local model=s and {
        {s.link and "연동 끄기" or "연동 켜기","연동"},
        {"공쳇 복구","복구"},
        {s.auto and "자동 참여 끄기" or "자동 참여 켜기",s.auto and "자동끄기" or "자동켜기"},
        {s.ambient and "잡담 끄기" or "잡담 켜기",s.ambient and "로컬끄기" or "로컬켜기"},
        {"간격 −10초","faster"},{"간격 +10초","slower"},
        {s.on and "봇 대화 끄기" or "봇 대화 켜기",s.on and "끄기" or "켜기"},
        {"상태 자세히","상태"}}
    for i,b in ipairs(talkButtons) do
        visible(b,s)
        if s then
            set(b,model[i][1]);b.option=model[i][2]
            b:paint(i==2,not s.on and (i==2 or (i==3 and not s.auto)) and "먼저 봇 대화를 켜세요." or nil)
        end
    end
    set(examples,s and ("내 파티 대화  ·  쉬자 / 엠탐 / 가자 / 상태 / 물빵 좀\n공격과 후퇴는 대상과 범위를 확인한 뒤 요청 보내기를 누르세요.\n공쳇에서 하는 말은 파티 행동으로 연결되지 않습니다.") or
        "봇 대화가 없어도 메뉴 번역과 수동 제어를 사용할 수 있습니다.\n/봇 휴식 · /봇 재개 · /봇 상태")
end

local preview=frame("MoPBotPreview81",506,308,0,0)
preview:SetFrameStrata("FULLSCREEN_DIALOG")
text(preview,12,8,470,23,"진단 미리보기  ·  선택한 내용을 Ctrl+C로 복사","GameFontNormal")
local edit=CreateFrame("EditBox",nil,preview)
edit:SetPoint("TOPLEFT",14,-40);edit:SetSize(475,210);edit:SetFontObject("GameFontHighlightSmall")
edit:SetAutoFocus(false);edit:SetMultiLine(true);edit:SetScript("OnEscapePressed",function() preview:Hide() end)
local diagPage=1
local function showPreview()
    local lines={}
    for line in L.preview():gmatch("[^\n]+") do lines[#lines+1]=line end
    local pages=math.max(1,math.ceil(#lines/8))
    diagPage=math.max(1,math.min(diagPage,pages))
    local section={diagPage.." / "..pages.."\n"}
    for i=1,8 do section[#section+1]=lines[(diagPage-1)*8+i] end
    if #lines==0 then section[2]="기록된 미번역 유형이 없습니다." end
    preview:Show()
    edit:SetText(table.concat(section,"\n"));edit:SetFocus();edit:HighlightText()
end
button(preview,14,262,155,30,"이전",function() diagPage=diagPage-1;showPreview() end)
button(preview,175,262,155,30,"다음",function() diagPage=diagPage+1;showPreview() end)
button(preview,336,262,154,30,"닫기",function() preview:Hide() end)
function C.preview() diagPage=1;showPreview() end

local miniState=text(mini,9,6,290,22,nil,"GameFontHighlightSmall")
local miniEdit=button(mini,309,5,52,23,"편집",function() C.edit=not C.edit;C.refresh() end)
local fewer=button(mini,365,5,29,23,"−",function()
    local f=C.db.favorites;if #f>4 then table.remove(f) end;C.refresh()
end)
local more=button(mini,397,5,29,23,"+",function()
    local f=C.db.favorites
    if #f<6 then
        local used={};for _,id in ipairs(f) do used[id]=true end
        for _,id in ipairs(C.orderActions) do if not used[id] then f[#f+1]=id;break end end
    end
    C.refresh()
end)
button(mini,432,5,60,23,"전체",function() C.view(false) end)
local favorites={}
for i=1,6 do
    local index=i
    favorites[i]=button(mini,0,0,75,30,"",function()
        local f=C.db.favorites
        if not C.edit then C.send(f[index]);return end
        local used,start={},0
        for k,id in ipairs(f) do if k~=index then used[id]=true end end
        for k,id in ipairs(C.orderActions) do if id==f[index] then start=k end end
        for j=1,#C.orderActions do
            local id=C.orderActions[(start+j-1)%#C.orderActions+1]
            if not used[id] then f[index]=id;break end
        end
        C.refresh()
    end,function()
        if C.edit then return "한 번 누를 때마다 다른 행동으로 바꿉니다. 편집 중에는 명령이 나가지 않습니다." end
        return help(C.db.favorites[index],C.snapshot())
    end)
end
local miniNote=text(mini,10,64,480,22,nil,"GameFontHighlightSmall")

local function drawRoster(s)
    set(zone,s.kind=="party" and ("던전  ·  "..s.zone) or ("던전 밖  ·  "..s.area.."  ·  "..s.zone))
    set(counts,s.summary.."     "..pale.."기준  생명력 65% · 마나 35%|r")
    local role=C.order[roleIndex]
    set(roleBtn,role and ("표시  ·  "..C.roles[role]) or "역할 전체")
    local filtered={}
    for _,m in ipairs(s.rows) do if not role or m.role==role then filtered[#filtered+1]=m end end
    local pages=math.max(1,math.ceil(#filtered/5))
    page=math.min(pages,math.max(1,page))
    set(counter,page.." / "..pages)
    for i=1,5 do
        local m=filtered[(page-1)*5+i]
        local col=rows[i]
        set(col[1],m and ((m.me and amber or m.bot and green or pale)..m.name.."|r") or "")
        set(col[2],m and (C.roles[m.role].." · "..m.class) or "")
        local data=""
        if m then
            data=m.reason~="" and (warn..m.reason.."|r") or ("생명력 "..C.percent(m.hp)..(m.mana and "    마나 "..C.percent(m.mp) or ""))
        end
        set(col[3],data)
    end
    set(moreBtn,"대기 사유  "..#s.reasons.."건")
    set(pause,C.rest and "재개" or "휴식")
    local why=C.guard("attack",s,true)
    set(wait,why and (warn..why.."|r") or (green.."준비 확인  ·  "..(UnitName("target") or "적").."  ·  다음 전투를 직접 누르세요.|r"))
end
function C.details()
    local s=C.snapshot()
    local brief=C.brief(s)
    C.notice(C.status(s),brief)
    for i=4,#s.reasons do C.notice(s.reasons[i],brief) end
end
local function drawPlan(s,d)
    local sum=0
    for i=1,3 do
        local r=C.order[i]
        local want,have=d.plan[r],s.counts[r]
        sum=sum+want
        local value=want>have and warn.."부족 "..(want-have) or green.."충족"
        set(needs[i],C.roles[r].." 담당      현재 "..have.."명     목표 "..want.."명     "..value.."|r")
    end
    local cls=C.classes[d.prefer]
    set(classBtn,d.prefer==1 and "선호 없음" or "선호  ·  "..cls)
    set(classInfo,d.prefer==1 and "왼쪽을 눌러 직업을 선택하세요." or cls.."  "..(s.classes[cls] or 0).."명 참여 중")
    set(total,(sum>5 and warn or pale).."목표 "..sum.."명    ·    빈자리 "..math.max(0,5-s.n).."개    ·    "..
        (sum>5 and "5인에 맞게 목표를 줄이세요." or "미지정 역할은 따로 확인하세요.").."|r")
end
local function drawLog()
    set(logBtn,logPage==1 and "이전 요청" or "최근 요청")
    for i=1,6 do
        local item=C.history[(logPage-1)*6+i]
        local row=logs[i]
        set(row[1],item and item.stamp or "")
        set(row[2],item and item.caption or (i==1 and "표시할 요청 없음" or ""))
        set(row[3],item and item.scope or "")
        set(row[4],item and ((item.state=="응답 확인" and green or item.state=="요청 전송" and amber or warn)..item.state.."|r") or "")
    end
end
local function drawSettings(d)
    local cfg=L.settings()
    local labels={"메뉴  ·  "..(cfg.mode=="original" and "원문" or cfg.mode=="both" and "한·영 병기" or "한국어"),
      "대사 번역  ·  "..yn(cfg.replies~=false),"명령어 표시  ·  "..yn(d.commands),"전투 시 소형  ·  "..yn(d.autoMini),
      "창 축소  ·  "..math.floor(d.scale*100+.5).."%","창 확대","위치 초기화","미번역 진단  ·  "..yn(cfg.diagnostic),
      "진단 미리보기","진단 초기화","공쳇 상태 확인","파티 대화 연동  ·  "..yn(C.linked())}
    for i,v in ipairs(labels) do set(opts[i],v) end
    local link=L.legacy() and "이전 봇 대화가 메뉴 번역을 맡습니다. 5.2.0 이상으로 갱신하세요." or
        (C.linked() and "내 파티 대화에서 엠탐, 쉬자, 가자, 상태, 공격 등을 인식합니다." or "파티 대화는 봇 대화 5.2.0 이상을 켜고 연동을 선택하세요.")
    set(settingInfo,link.."\n/봇 소형 · /봇 휴식 · /봇 재개 · /봇 상태 · /봇대화 상태\n진단은 화면 종류와 가린 문구 유형만 저장합니다. 자동 전송하지 않습니다.")
end
local function drawMini(s,d,last)
    local n=#d.favorites
    local w=math.floor(486/n)
    set(miniState,C.edit and "버튼을 눌러 변경  ·  4~6개" or (s.wait and warn.."대기  ·  "..s.wait.."|r" or green.."봇 제어   "..s.n.."명   ·   "..(UnitName("target") or "대상 없음").."|r"))
    set(miniEdit,C.edit and "완료" or "편집")
    visible(fewer,C.edit);visible(more,C.edit)
    for i,b in ipairs(favorites) do
        local id=d.favorites[i]
        visible(b,id)
        if id then
            if b.columns~=n then
                b:ClearAllPoints();b:SetPoint("TOPLEFT",7+(i-1)*w,-31)
                b:SetWidth(w-4);b.columns=n
                b:GetFontString():SetWidth(w-8)
                for _,tex in ipairs(b.surfaces) do tex:SetWidth(w-4) end
            end
            set(b,C.actions[id].short)
            b:paint(C.edit,not C.edit and C.guard(id,s) or nil)
        end
    end
    set(miniNote,C.edit and "편집 중에는 요청이 전송되지 않습니다." or last)
end
function C.refresh(s)
    local d=C.db
    if not d or (not main:IsShown() and not mini:IsShown()) then return end
    s=s or C.snapshot()
    local r=C.history[1]
    local last=r and ("최근  ·  "..r.stamp.."  "..r.caption.."  ·  "..r.state) or "전송 내역 없음  ·  도움말은 버튼 위에 마우스를 올리세요."
    if mini:IsShown() then drawMini(s,d,last);return end
    for k,v in pairs(panels) do visible(v,d.tab==k);tabs[k]:paint(d.tab==k) end
    set(lockButton,d.locked and "해제" or "잠금")
    set(linkLabel,C.linked() and green.."파티 대화 연결|r" or pale.."수동 제어|r")
    if d.tab=="party" then
        local tid=UnitGUID("target")
        local hint=C.guard("selected",s)
        local name=UnitName("target") or "없음"
        set(selected,"선택  ·  "..amber..name.."|r   "..(not tid and "" or not hint and green.."파티 봇 확인|r" or ""))
        local guide=hint and UnitCanAttack("player","target") and "공격할 적입니다. 선택 봇 관리는 파티 봇을 대상으로 합니다."
        set(selectedReason,guide or hint or "선택 봇 메뉴에서 장비와 행동을 직접 관리하세요.")
        set(partyState,s.summary)
        set(partyBottom,s.block or "켜기와 끄기는 각각 요청입니다. 버튼 색은 서버의 현재 상태를 뜻하지 않습니다.")
    elseif d.tab=="dungeon" then drawRoster(s)
    elseif d.tab=="plan" then drawPlan(s,d)
    elseif d.tab=="chat" then drawChat()
    elseif d.tab=="history" then drawLog()
    else drawSettings(d) end
    for _,b in ipairs(controls) do
        if b:IsVisible() then b:paint(b.key=="attack",C.guard(b.key,s,b.dungeon)) end
    end
    local why=C.guard("attack",s)
    local feedback=C.feedback and GetTime()-(C.feedbackAt or 0)<5 and C.feedback
    local guidance
    if d.tab=="chat" then guidance="지역 공개 채널에는 자동으로 말하지 않습니다."
    elseif d.tab=="plan" then guidance="구성을 바꿔도 파티원이 자동으로 추가되거나 빠지지 않습니다."
    elseif d.tab=="settings" then guidance="표시 설정은 다음에 여는 봇 메뉴부터 반영됩니다."
    elseif d.tab=="history" then guidance="8초 안에 응답을 확인하지 못하면 ‘확인 안 됨’으로 표시합니다."
    elseif d.tab=="dungeon" then guidance=UnitName("target") and ("현재 대상  ·  "..UnitName("target")) or "다음 전투를 요청하려면 적을 선택하세요." end
    set(info,feedback or guidance or (why and warn.."공격 보류  ·  "..why.."|r" or green.."선택한 적에게 공격 요청 가능|r"))
    set(note,pale..last.."|r")
end
local points={TOP=1,TOPLEFT=1,TOPRIGHT=1,BOTTOM=1,BOTTOMLEFT=1,BOTTOMRIGHT=1,LEFT=1,RIGHT=1,CENTER=1}
local function position(f,store,dy)
    f.storage=store
    f:ClearAllPoints()
    if points[store.point] and points[store.relativePoint] and type(store.x)=="number" and type(store.y)=="number" then
        f:SetPoint(store.point,UIParent,store.relativePoint,store.x,store.y)
    else f:SetPoint("CENTER",UIParent,"CENTER",0,dy) end
end
function C.layout(reset)
    local d=C.db
    if reset then
        d.point,d.relativePoint,d.x,d.y=nil,nil,nil,nil
        d.miniPos={}
    end
    position(main,d,0);position(mini,d.miniPos,-180)
    local scale=math.min(d.scale,(UIParent:GetWidth()-12)/W,(UIParent:GetHeight()-12)/H)
    main:SetScale(scale);mini:SetScale(scale)
end
function C.hide()
    C.db.hideOnLogin=true;C.edit=false;C.auto=nil
    main:Hide();mini:Hide();preview:Hide();C.cancel();L.reset()
end
function C.view(small,temporary)
    C.edit=false
    if not temporary then C.db.mini=small;C.auto=nil end
    C.db.hideOnLogin=false
    visible(main,not small);visible(mini,small)
    C.refresh()
end
function C.open(tab)
    L.reset()
    C.db.tab=panels[tab] and tab or "party"
    C.db.dungeon=C.db.tab=="dungeon"
    C.view(false)
end
