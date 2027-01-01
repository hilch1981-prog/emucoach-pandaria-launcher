-- UI for the 5.4.8 client. No protected templates or changes to Blizzard click handlers.
local _,C=...
local L=EmuCoachBotLocale81
local amber="|cffffd682"
local green="|cff83e1cb"
local pale="|cffaec5d1"
local warn="|cffffa778"
local W=340
-- Each tab is only as tall as its content. The top edge stays where it is.
local heights={party=306,dungeon=344,plan=298,bots=344,history=318,settings=349,chat=232}
local H=375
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
-- Only art that ships with the 18414 client: released launchers accept Lua
-- and TOC files in an addon package, so no image may be added here.
local WHITE="Interface\\Buttons\\WHITE8X8"
local art={
    plus="Interface\\PaperDollInfoFrame\\Character-Plus",
    gear="Interface\\Buttons\\UI-OptionsButton",
    target="Interface\\Minimap\\Tracking\\Target",
    swords={"Interface\\CharacterFrame\\UI-StateIcon",.5,1,0,.49},
    alert="Interface\\DialogFrame\\UI-Dialog-Icon-AlertNew",
    on="Interface\\COMMON\\Indicator-Green",off="Interface\\COMMON\\Indicator-Red",
    ask="Interface\\COMMON\\Indicator-Yellow",unknown="Interface\\COMMON\\Indicator-Gray",
    locked="Interface\\Buttons\\LockButton-Locked-Up",unlocked="Interface\\Buttons\\LockButton-Unlocked-Up",
    TANK={"Interface\\LFGFrame\\UI-LFG-ICON-PORTRAITROLES",0,19/64,22/64,41/64},
    HEALER={"Interface\\LFGFrame\\UI-LFG-ICON-PORTRAITROLES",20/64,39/64,1/64,20/64},
    DAMAGER={"Interface\\LFGFrame\\UI-LFG-ICON-PORTRAITROLES",20/64,39/64,22/64,41/64},
    NONE="Interface\\RAIDFRAME\\ReadyCheck-Waiting",
}
local function picture(t,key)
    if t.key==key then return end
    t.key=key
    local a=art[key]
    if type(a)=="table" then t:SetTexture(a[1]);t:SetTexCoord(a[2],a[3],a[4],a[5])
    else t:SetTexture(a);t:SetTexCoord(0,1,0,1) end
end
local function icon(f,x,y,size,key)
    local t=f:CreateTexture(nil,"OVERLAY")
    t:SetSize(size,size);t:SetPoint("TOPLEFT",x,-y)
    picture(t,key)
    return t
end
local function skin(f,bg,edge,size)
    f:SetBackdrop({bgFile=WHITE,edgeFile="Interface\\Tooltips\\UI-Tooltip-Border",edgeSize=size or 12,
        insets={left=3,right=3,top=3,bottom=3}})
    f:SetBackdropColor(bg[1],bg[2],bg[3],bg[4] or 1)
    f:SetBackdropBorderColor(edge[1],edge[2],edge[3],1)
end
local function shade(f,h,r,g,b,a)
    local t=f:CreateTexture(nil,"ARTWORK")
    t:SetPoint("TOPLEFT",3,-3);t:SetPoint("TOPRIGHT",-3,-3);t:SetHeight(h)
    t:SetTexture(WHITE);t:SetGradientAlpha("VERTICAL",r,g,b,0,r,g,b,a)
end
C.ui={skin=skin,text=text}
local function bar(f,x,y,w) rect(f,x,y,w,1,.38,.51,.54,.45,"ARTWORK") end
-- Cards sit one level below the panel, so its text and buttons stay on top.
local function block(f,x,y,w,h,accent)
    local b=CreateFrame("Frame",nil,f)
    b:SetPoint("TOPLEFT",x,-y);b:SetSize(w,h);b:SetFrameLevel(math.max(0,f:GetFrameLevel()-1))
    skin(b,{.055,.105,.13,.96},{.24,.38,.43})
    shade(b,h/2,.35,.75,.75,.07)
    accent=accent or {.31,.7,.64}
    rect(b,3,4,3,h-8,accent[1],accent[2],accent[3],1,"OVERLAY")
    return b
end
local function frame(name,w,h,dx,dy)
    local f=CreateFrame("Frame",name,UIParent)
    f:SetSize(w,h);f:SetPoint("CENTER",UIParent,"CENTER",dx,dy)
    f:SetClampedToScreen(true);f:EnableMouse(true);f:SetMovable(true)
    f:SetFrameStrata("DIALOG")
    f:RegisterForDrag("LeftButton")
    f:SetScript("OnDragStart",function(self)
        if not C.db or C.db.locked or C.edit then return end
        if C.quickOn(self) and InCombatLockdown() then C.notice("창은 전투가 끝난 뒤에 옮기세요.");C.refresh();return end
        self.moving=true;self:StartMoving()
    end)
    f:SetScript("OnDragStop",function(self)
        if not self.moving then return end
        self.moving=nil
        self:StopMovingOrSizing()
        if self.storage then
            local p,_,r,x,y=self:GetPoint()
            if self.GetTop and self:GetTop() then
                p,r,x,y="TOPLEFT","BOTTOMLEFT",self:GetLeft(),self:GetTop()
                self:ClearAllPoints();self:SetPoint(p,UIParent,r,x,y)
            end
            local d=self.storage
            d.point,d.relativePoint,d.x,d.y=p,r,x,y
            self.home=nil
        end
        C.syncQuick()
    end)
    skin(f,{.024,.052,.068,.985},{.86,.68,.36},16)
    f:Hide()
    return f
end
local function button(f,x,y,w,h,label,fn,help,pic)
    local b=CreateFrame("Button",nil,f)
    b:SetPoint("TOPLEFT",x,-y);b:SetSize(w,h)
    skin(b,{.11,.19,.235},{.27,.43,.48},10)
    shade(b,h/2,.6,.85,.95,.09)
    local glow=b:CreateTexture(nil,"HIGHLIGHT")
    glow:SetPoint("TOPLEFT",3,-3);glow:SetPoint("BOTTOMRIGHT",-3,3);glow:SetTexture(1,.8,.4,.16)
    local font=b:CreateFontString(nil,"OVERLAY","GameFontHighlight")
    font:SetPoint("CENTER",pic and 9 or 0,0);font:SetJustifyH("CENTER")
    if pic then
        b.pic=icon(b,0,0,16,pic)
        b.pic:ClearAllPoints();b.pic:SetPoint("RIGHT",font,"LEFT",-4,0)
    else font:SetWidth(w-5) end
    b:SetFontString(font)
    b:SetNormalFontObject("GameFontHighlight")
    b:SetText(label)
    b:SetScript("OnClick",function(self)
        -- 지시 단추는 마지막으로 그린 뒤에 사정이 바뀔 수 있다. 보낼지는 누른 순간에 다시 본다.
        if self.reason and not self.key then
            -- 대화 탭의 이유는 창 아래 줄에만 쓴다.
            if self.quiet then C.feedback=self.reason;C.feedbackAt=GetTime() else C.notice(self.reason) end
            C.refresh();return
        end
        fn(self)
    end)
    b.info=help
    b:SetScript("OnEnter",function(self)
        local tip=type(self.info)=="function" and self.info(self) or self.info
        if not tip and not self.reason then return end
        GameTooltip:SetOwner(self,"ANCHOR_RIGHT")
        GameTooltip:AddLine(self.caption or self:GetText(),1,.85,.5,true)
        if type(tip)=="string" then GameTooltip:AddLine(tip,.86,.92,.96,true) end
        if self.reason then GameTooltip:AddLine(self.reason,1,.63,.4,true) end
        GameTooltip:Show()
    end)
    b:SetScript("OnLeave",function() GameTooltip:Hide() end)
    function b:paint(active,reason)
        if self.painted and self.active==active and self.reason==reason then return end
        self.painted=true;self.active=active;self.reason=reason
        -- "off" and "ask" keep a confirmed OFF and an unanswered request apart
        -- from a plain button, whose state is not known.
        local c=reason and {.05,.078,.093,.15,.21,.24,.5,.56,.6} or
            active=="off" and {.27,.105,.10,.86,.42,.36,1,.84,.8} or
            active=="idle" and {.085,.1,.11,.24,.28,.3,.62,.67,.7} or
            active=="ask" and {.20,.16,.07,.92,.70,.30,1,.90,.66} or
            active and {.05,.33,.33,.38,.90,.84,1,.95,.80} or {.09,.165,.205,.27,.43,.48,.95,.965,.98}
        b:SetBackdropColor(c[1],c[2],c[3],1);b:SetBackdropBorderColor(c[4],c[5],c[6],1)
        font:SetTextColor(c[7],c[8],c[9])
        if b.pic then b.pic:SetAlpha(reason and .35 or 1) end
        if b.mark then if active and active~="idle" then b.mark:Show() else b.mark:Hide() end end
    end
    return b
end
C.ui.button=button
local function set(f,v) if f:GetText()~=v then f:SetText(v) end end
local function visible(f,on) if on then f:Show() else f:Hide() end end
local main=frame("MoPBotControlKRFrame",W,heights.party,0,0)
local mini=frame("MoPBotMini81",W,56,0,-180)
C.main,C.mini=main,mini
local function resize(tab)
    local h=heights[tab]
    if main.high==h then return end
    local row=C.quickRow()
    -- Remember the place chosen by the player: clamping a tall tab to the
    -- screen must not push the short one upwards.
    if main.high and not main.home and main.GetTop and main:GetTop() then main.home={main:GetLeft(),main:GetTop()} end
    if C.quickOn(main) and InCombatLockdown() then
        -- The quick buttons may not move in a fight, so the bottom edge stays and the
        -- top follows the tab. C.settle puts the top back afterwards.
        local left,bottom=main:GetLeft(),main:GetBottom()
        main:SetHeight(h+row);main.high=h
        main:ClearAllPoints();main:SetPoint("BOTTOMLEFT",UIParent,"BOTTOMLEFT",left,bottom)
        main.lifted=true
        return
    end
    main:SetHeight(h+row);main.high=h
    C.settle(true)
end
function C.settle(force)
    if main.home and (force or main.lifted) then
        main:ClearAllPoints();main:SetPoint("TOPLEFT",UIParent,"BOTTOMLEFT",main.home[1],main.home[2])
    end
    main.lifted=nil
    C.syncQuick()
end
-- Last row of both windows, where Quick.lua lays its secure buttons.
for _,f in ipairs({main,mini}) do
    f.row=CreateFrame("Frame",nil,f)
    f.row:SetPoint("BOTTOMLEFT",0,0);f.row:SetSize(W,34)
    rect(f.row,8,0,W-16,1,.86,.68,.36,.45,"OVERLAY")
    f.row.hint=text(f.row,12,4,W-24,24,"빠른 단추는 전투가 끝나면 나타납니다. 단축키는 쓸 수 있습니다.","GameFontDisableSmall")
    f.row.hint:SetJustifyH("CENTER");f.row.hint:Hide()
end
local head=main:CreateTexture(nil,"ARTWORK")
head:SetPoint("TOPLEFT",4,-4);head:SetSize(W-8,26);head:SetTexture(WHITE)
head:SetGradientAlpha("VERTICAL",.05,.13,.16,.5,.10,.27,.30,.9)
rect(main,5,30,W-10,1,.86,.68,.36,.55,"OVERLAY")
for _,p in ipairs({{"TOPLEFT",1,-1},{"TOPRIGHT",-1,-1},{"BOTTOMLEFT",1,1},{"BOTTOMRIGHT",-1,1}}) do
    for i=1,2 do
        local t=main:CreateTexture(nil,"OVERLAY")
        t:SetTexture(.93,.75,.42,.9);t:SetSize(i==1 and 11 or 1,i==1 and 1 or 11);t:SetPoint(p[1],p[2]*6,p[3]*6)
    end
end
text(main,13,7,90,20,"봇 제어","GameFontNormal")
local linkDot=icon(main,104,10,14,"unknown")
local linkLabel=text(main,121,7,120,20,nil,"GameFontHighlightSmall")
local lockButton=button(main,251,6,25,22,"",function() C.slash("잠금") end,"전체 창, 소형 바, 미니맵 아이콘의 이동 잠금을 전환합니다.","locked")
lockButton.pic:ClearAllPoints();lockButton.pic:SetPoint("CENTER",0,0);lockButton.pic:SetSize(24,24)
local small=button(main,279,6,25,22,"",function() C.view(true) end,"즐겨찾기만 있는 작은 막대로 바꿉니다.")
small.caption="소형";rect(small,8,13,9,2,.95,.85,.6,1,"OVERLAY")
local shut=button(main,307,6,25,22,"×",function() C.hide() end)
shut.caption="닫기"
local panels,tabs={},{}
local order={"party","dungeon","bots","chat","plan","history","settings"}
local names={"파티","던전","상태","대화","구성","내역","설정"}
for i,tab in ipairs(order) do
    local value=tab
    local b=button(main,8+(i-1)*46,34,48,24,names[i],function() C.open(value) end)
    b.mark=rect(b,6,20,36,2,.96,.78,.42,1,"OVERLAY");b.mark:Hide()
    tabs[value]=b
    local panel=CreateFrame("Frame",nil,main)
    panel:SetPoint("TOPLEFT",8,-62);panel:SetSize(324,heights[tab]-86)
    panel:SetFrameLevel(main:GetFrameLevel()+3)
    panels[value]=panel;panel:Hide()
end
local infoIcon=icon(main,11,0,14,"unknown")
infoIcon:ClearAllPoints();infoIcon:SetPoint("BOTTOMLEFT",11,7)
local info=text(main,0,0,302,18,nil,"GameFontHighlightSmall")
info:ClearAllPoints();info:SetPoint("BOTTOMLEFT",29,5)
local function help(id,s)
    local a=C.actions[id]
    return a.help.."\n적용 범위  "..C.range(id,s)..(C.db.commands and "\n"..a.cmd or "")
end
local controls={}
local function action(f,x,y,w,id,label,dungeon,pic,h)
    local a=C.actions[id]
    local b=button(f,x,y,w,h or 26,label or a.caption,function() C.send(id,dungeon) end,function() return help(id,C.snapshot()) end,pic)
    if label=="켜기" or label=="끄기" or label=="끌어오기" then b.caption=a.caption end
    b.key,b.dungeon=id,dungeon;controls[#controls+1]=b
    return b
end
-- Most used first: whom it applies to, attack, the three switches.
local party=panels.party
block(party,0,0,324,28,{.93,.75,.42})
local selected=text(party,12,2,214,24,nil,"GameFontHighlightSmall")
action(party,230,2,92,"selected",nil,nil,"target",24)
action(party,0,31,324,"attack",nil,nil,"swords",32)
-- The lamp and text show what the bots reported. The two buttons only ask.
local toggles={}
for i,v in ipairs({{"follow","따라오기"},{"flee","후퇴"},{"aggro","공격 태세"}}) do
    local y=66+(i-1)*31
    block(party,0,y,324,29)
    local t={id=v[1],lamp=icon(party,74,y+7,15,"unknown"),label=text(party,91,y+2,121,25,nil,"GameFontHighlightSmall")}
    text(party,12,y+2,62,25,v[2],"GameFontHighlightSmall")
    t.on=action(party,214,y+2,53,v[1],"켜기",nil,nil,25)
    t.off=action(party,269,y+2,53,v[1].."Off","끄기",nil,nil,25)
    toggles[i]=t
end
local chips={}
for i,v in ipairs({{"TANK",.10,.19,.30,.36,.60,.88},{"HEALER",.07,.21,.13,.33,.72,.43},{"DAMAGER",.27,.10,.10,.85,.38,.34},{"NONE",.15,.16,.18,.50,.54,.58}}) do
    local f=CreateFrame("Frame",nil,party)
    f:SetPoint("TOPLEFT",(i-1)*82,-160);f:SetSize(78,23)
    skin(f,{v[2],v[3],v[4]},{v[5],v[6],v[7]},10)
    icon(f,5,4,15,v[1])
    chips[v[1]]=text(f,23,1,53,21,nil,"GameFontHighlightSmall")
end
action(party,0,186,106,"add",nil,nil,"plus")
action(party,109,186,106,"party",nil,nil,"gear")
action(party,218,186,106,"pull","끌어오기")

local dungeon=panels.dungeon
local zone=text(dungeon,3,0,216,22,nil,"GameFontNormalSmall")
local roleIndex,page=0,1
local roleBtn=button(dungeon,224,0,100,22,"역할 전체",function()
    roleIndex=(roleIndex+1)%5;page=1;C.refresh()
end,"표시하는 역할만 바꿉니다. 준비 검사에는 모든 파티원이 포함됩니다.")
local counts=text(dungeon,3,23,320,18,nil,"GameFontHighlightSmall")
local rows={}
for i=1,5 do
    local y=43+(i-1)*24
    rect(dungeon,0,y,324,23,.07,.13,.16,i%2==1 and .98 or .58,"BORDER")
    rows[i]={text(dungeon,5,y,88,23,nil,"GameFontHighlightSmall"),text(dungeon,95,y,96,23,nil,"GameFontHighlightSmall"),
        text(dungeon,193,y,130,23,nil,"GameFontHighlightSmall")}
end
local function flip(step) page=page+step;C.refresh() end
local pager={button(dungeon,220,166,28,24,"<",function() flip(-1) end),text(dungeon,251,166,42,24,nil,"GameFontHighlightSmall"),
    button(dungeon,296,166,28,24,">",function() flip(1) end)}
local counter=pager[2]
local moreBtn=button(dungeon,0,166,110,24,"대기 사유",function() C.details() end,"숨겨진 행을 포함해 전체 대기 사유를 내 화면에 표시합니다.")
local pause=button(dungeon,113,166,104,24,"휴식",function() C.pause(C.rest and "resume" or "rest",C.snapshot()) end)
local wait=text(dungeon,3,193,320,30,nil,"GameFontHighlightSmall")
action(dungeon,0,226,130,"attack","다음 전투",true)
action(dungeon,133,226,94,"follow")
action(dungeon,230,226,94,"party")

local plan=panels.plan
text(plan,3,0,320,20,"본인 포함 목표 인원  "..pale.."·  봇 추가에서 역할을 직접 고르세요.|r","GameFontHighlightSmall")
local needs={}
for i=1,3 do
    local role=C.order[i]
    local y=23+(i-1)*31
    block(plan,0,y,324,29)
    icon(plan,11,y+6,17,role)
    needs[i]=text(plan,33,y+1,205,27,nil,"GameFontHighlightSmall")
    local function change(n)
        C.db.plan[role]=math.max(0,math.min(5,C.db.plan[role]+n));C.refresh()
    end
    button(plan,246,y+2,37,25,"−",function() change(-1) end)
    button(plan,285,y+2,37,25,"+",function() change(1) end)
end
local classBtn=button(plan,0,119,160,26,"선호 없음",function()
    C.db.prefer=C.db.prefer%#C.classes+1;C.refresh()
end,"클릭할 때마다 선호 직업을 바꿉니다. /봇 선호 마법사처럼 입력해도 됩니다.")
local classInfo=text(plan,166,119,158,26,nil,"GameFontHighlightSmall")
local total=text(plan,3,148,320,30,nil,"GameFontHighlightSmall")
button(plan,0,181,160,28,"기본 구성 복원",function() C.db.plan={TANK=1,HEALER=1,DAMAGER=3};C.db.prefer=1;C.refresh() end)
action(plan,163,181,161,"add",nil,nil,"plus",28)

local history=panels.history
local logPage=1
text(history,3,0,320,20,"최근 요청 최대 12개  "..pale.."·  접속 중에만 보관|r","GameFontHighlightSmall")
local logs={}
for i=1,6 do
    local y=22+(i-1)*24
    rect(history,0,y,324,23,.07,.13,.16,i%2==1 and .98 or .58,"BORDER")
    logs[i]={text(history,4,y,52,23,nil,"GameFontHighlightSmall"),text(history,58,y,92,23,nil,"GameFontHighlightSmall"),
        text(history,152,y,94,23,nil,"GameFontHighlightSmall"),text(history,248,y,75,23,nil,"GameFontHighlightSmall")}
end
text(history,3,169,320,30,"응답은 행동 완료와 다를 수 있습니다. 자동으로 다시 보내지 않습니다.","GameFontHighlightSmall")
local logBtn=button(history,0,203,160,26,"이전 요청",function() logPage=3-logPage;C.refresh() end)
button(history,163,203,161,26,"내역 비우기",function() C.history={};logPage=1;C.refresh() end)

local settings=panels.settings
local opts={}
local function option(i,fn,tip)
    opts[i]=button(settings,((i-1)%2)*163,math.floor((i-1)/2)*27,161,25,"",function() fn();C.refresh() end,tip)
end
option(1,function()
    local v=L.settings().mode;C.slash(v=="both" and "원문" or v=="original" and "한글" or "병기")
end,"다음에 여는 봇 메뉴부터 한국어, 한·영 병기, 원문 순서로 전환합니다.")
option(2,function() C.slash(L.settings().replies==false and "대사 켜기" or "대사 끄기") end,"확인된 봇의 서버 응답 번역만 전환합니다.")
option(3,function() C.db.commands=not C.db.commands end,"버튼 도움말에서 실제 전송할 서버 명령을 확인합니다.")
option(4,function() C.db.autoMini=not C.db.autoMini end,"전투를 시작할 때 전체 창을 소형으로 바꾸고 전투 후 복원합니다.")
option(5,function() C.slash("크기 "..(C.db.scale<=.8 and 80 or math.floor(C.db.scale*100+.5)-5)) end)
option(6,function() C.slash("크기 "..math.min(125,math.floor(C.db.scale*100+.5)+5)) end)
option(7,function() C.slash("위치 초기화") end,"전체 창, 소형 바, 미니맵 아이콘을 기본 위치로 되돌립니다.")
option(8,function() C.slash(L.settings().diagnostic and "진단 끄기" or "진단 켜기") end,"봇 메뉴의 미번역 문구 유형만 셉니다. 이름과 원문은 기록하지 않습니다.")
option(9,function() C.preview() end,"선택한 내용을 복사하려면 Ctrl+C를 누르세요. 자동으로 전송하지 않습니다.")
option(10,function() C.slash("진단 초기화") end)
local function toggleParty()
    local bridge=BotChatKRBridge81
    if bridge and bridge.revision==1 and type(bridge.toggleParty)=="function" then
        bridge.toggleParty()
    elseif bridge then C.notice("이전 봇 대화에서는 /봇대화 연동 으로 전환하세요.")
    else C.notice("파티에서 쓴 말을 연결하려면 봇 대화를 켜세요. 수동 제어는 그대로 쓸 수 있습니다.") end
end
option(11,function()
    if C.db.openAtLogin==nil then C.db.openAtLogin=not C.db.hideOnLogin
    elseif C.db.openAtLogin then C.db.openAtLogin=false
    else C.db.openAtLogin=nil end
end,"마지막 상태 기억, 항상 열기, 항상 숨기기를 선택합니다. /봇 파티로 다시 열 수 있습니다.")
option(12,toggleParty,"내 파티 대화를 인식할지 선택합니다. ‘따라와’처럼 정해진 말은 확인 창 없이 바로 요청합니다.")
option(13,function() C.db.autoRead=C.db.autoRead==false or false;C.peekOff=nil end,
    "같은 파티의 봇을 고르면 그 봇의 설정을 한 번 물어보고 창은 바로 닫습니다. 전투 중이거나 다른 대화창이 열려 있으면 묻지 않습니다.")
option(14,function() C.toggleQuick() end,"창 맨 아래 줄의 살려줘, 출발 준비, 봇 상태 읽기 단추입니다. 전투 중에는 켜고 끌 수 없습니다.")
option(15,function() C.keySlash("") end,"지정한 단축키를 봅니다. 빠른 단추를 오른쪽 클릭하면 키를 지정합니다.")
local settingInfo=text(settings,166,189,158,25,nil,"GameFontHighlightSmall")
local settingHelp=text(settings,3,217,320,72,nil,"GameFontHighlightSmall")
settingHelp:SetJustifyV("TOP")
local function yn(b) return b and "켜짐" or "꺼짐" end
local bots=panels.bots
local botsTitle=text(bots,3,0,320,20,nil,"GameFontHighlightSmall")
local botRows={}
for i=1,4 do
    local y=22+(i-1)*42
    block(bots,0,y,324,40)
    botRows[i]={text(bots,12,y+2,306,18,nil,"GameFontHighlightSmall"),text(bots,12,y+20,306,18,nil,"GameFontHighlightSmall")}
end
local botHint=text(bots,3,192,320,32,nil,"GameFontHighlightSmall")
action(bots,0,227,130,"selected","선택 봇 메뉴")
action(bots,133,227,94,"add")
action(bots,230,227,94,"party")
local function stateLabel(v)
    if v then return green.."켜짐|r" end
    return "|cffee8a80꺼짐|r"
end
local function drawBots(s)
    local botList={}
    for _,m in ipairs(s.rows) do if m.bot and not m.me then botList[#botList+1]=m end end
    local total=#botList
    -- 네 줄뿐이므로 고른 봇이 뒤에 있으면 마지막 줄에 보인다.
    for i=#botRows+1,total do if botList[i].guid==UnitGUID("target") then botList[#botRows]=botList[i] end end
    set(botsTitle,amber.."파티 봇  "..total.."명|r   "..pale..(total>#botRows and "네 명까지 보입니다. 다른 봇은 초상화로 고르세요.|r" or "초상화로 고르면 상태를 읽습니다.|r"))
    for i,row in ipairs(botRows) do
        local m=botList[i]
        local name,value="",""
        if m then
            name=(UnitGUID("target")==m.guid and amber.."▶ "..m.name.."|r" or m.name).."   "..pale..C.roles[m.role].." · "..m.class
                ..(m.inferred and " (선택 기준)" or "").."|r"
            local flags=C.flags(m)
            if m.offline then value=warn.."접속 끊김|r"
            elseif flags then
                value="따라오기 "..stateLabel(flags.follow).."   후퇴 "..stateLabel(flags.flee).."   선공 "..stateLabel(flags.aggressive)
                    .."   "..pale..C.ago(flags.time).."|r"
            else
                local parts,any={},false
                for _,v in ipairs({{"따라오기","follow"},{"후퇴","flee"},{"선공","aggressive"}}) do
                    local k=m.guid and C.known(m.guid,v[2])
                    any=any or k
                    parts[#parts+1]=v[1].." "..(not k and pale.."모름|r" or stateLabel(k.v)..(k.seen and "" or pale.."(요청함)|r"))
                end
                value=any and table.concat(parts,"  ") or pale.."모름|r"
            end
        elseif i==1 then name="봇 없음";value="봇 추가에서 필요한 역할을 선택하세요." end
        set(row[1],name);set(row[2],value)
    end
    set(botHint,s.block or "명령을 보내면 고른 봇의 상태를 다시 읽습니다. 한 번에 읽으려면 빠른 단추의 봇 읽기를 누르세요.")
end

-- 봇 대화 애드온의 설정. 값과 동작은 그 애드온이 맡고 여기서는 단추만 그린다.
-- 처음에는 분위기 단추 세 개와 자주 쓰는 것만 보이고, 나머지는 같은 창 안에서 펼친다.
local talk=panels.chat
local talkBox=CreateFrame("Frame",nil,talk)
talkBox:SetPoint("TOPLEFT",0,0);talkBox:SetSize(324,289)
local talkNone=text(talk,12,60,300,60,"봇 대화 5.5.0 이상을 켜면 여기서 설정할 수 있습니다.")
talkNone:SetJustifyH("CENTER")
local function talkApi()
    local bridge=BotChatKRBridge81
    return type(bridge)=="table" and type(bridge.chat)=="table" and type(bridge.chat.mood)=="function" and bridge.chat or nil
end
local talkPage="main"
local pageHigh={main=232,more=375,words=375}
local function talkDo(name,value)
    local api=talkApi()
    if api then api[name](value) end
    C.refresh()
end
local function turn(page) talkPage=page;heights.chat=pageHigh[page];C.refresh() end
local pages={}
for k in pairs(pageHigh) do
    pages[k]=CreateFrame("Frame",nil,talkBox)
    pages[k]:SetPoint("TOPLEFT",0,0);pages[k]:SetSize(324,289)
end
block(talkBox,0,0,324,28,{.93,.75,.42})
local talkLamp=icon(talkBox,10,7,15,"unknown")
local talkState=text(talkBox,28,2,196,24,nil,"GameFontHighlightSmall")
local talkJoin=button(talkBox,230,2,92,24,"채널 입장",function() talkDo("join") end,"기본 공개 채널에 다시 들어가고 이 채팅창에 표시합니다.")
local moods={}
for i,v in ipairs({{"quiet","조용히","잡담은 아주 가끔만 하고, 도와 달라는 말과 결과는 그대로 합니다. 길드 잡담과 전투 뒤 이야기는 끕니다."},
    {"normal","보통","기본 설정입니다."},{"loud","왁자지껄","공개 채널과 파티의 잡담이 자주 나옵니다."}}) do
    local id=v[1]
    local b=button(pages.main,(i-1)*109,33,106,30,v[2],function() talkDo("mood",id) end,v[3].." AI 설정과 대화 종류는 바꾸지 않습니다.")
    b.id=id;b.quiet=true;moods[i]=b
end
local talkOpts={}
local function option(page,x,y,w,id,label,help)
    local b=button(pages[page],x,y,w,25,"",function()
        if id=="auto" then C.toggleAuto();C.refresh() elseif id=="aid" then C.toggleAid();C.refresh() else talkDo("toggle",id) end
    end,help)
    b.id,b.label,b.caption,b.quiet=id,label,label,true;talkOpts[#talkOpts+1]=b
end
option("main",0,68,161,"on","봇 대화 전체","봇의 말을 모두 켜거나 끕니다. 봇의 말은 내 화면에만 보입니다.")
option("main",163,68,161,"state","파티 상태 알림","파티 봇이 실제 생명력과 마나, 생존기, 치유 결과를 확인하고 말합니다. 전투 중에도 나옵니다.")
option("main",0,95,161,"auto","자동 요청","치유 성기사의 신의 가호와 치유 주술사의 마나 해일 토템을 전투마다 봇당 한 번 대신 요청합니다. 내 대상이 없으면 요청하지 않습니다.")
option("main",163,95,161,"aid","구조 단추","봇마다 치유를 요청하는 단추 줄입니다. 전투 밖에서만 켜고 끕니다.")
option("more",0,33,161,"ambient","공개 채널","봇들이 공개 채널과 길드에서 나누는 대화입니다.")
option("more",163,33,161,"party","파티 대화","파티 봇의 잡담과 대답입니다. 켜면 파티에 쓴 글을 봇 한 명에게 귓속말로 전달합니다.")
option("more",0,60,161,"tale","전투 뒤 이야기","전투에서 실제로 본 것을 파티 봇이 두세 줄로 이야기합니다.")
option("more",163,60,161,"partyAI","파티 AI 대답","서버 AI가 파티 봇의 대답을 만듭니다. 끄면 준비된 대답을 씁니다.")
option("more",0,87,107,"guild","길드 잡담","길드에 가입했을 때 길드 봇의 잡담을 섞습니다.")
option("more",109,87,107,"user","내 말 전달","내 공개 채널과 길드 글을 봇 한 명에게 귓속말로 전달해 AI 대답을 받습니다. 개인 정보는 입력하지 마세요.")
option("more",218,87,106,"llm","봇끼리 AI","준비된 질문을 봇에게 귓속말로 보내 AI 대답을 대화에 섞습니다.")
local more=pages.more
local slower=button(more,0,114,28,25,"−",function() talkDo("step",-1) end,"봇들이 더 자주 말합니다.")
slower.caption="간격 줄이기"
local talkGap=text(more,29,114,266,25,nil,"GameFontHighlightSmall");talkGap:SetJustifyH("CENTER")
local faster=button(more,296,114,28,25,"+",function() talkDo("step",1) end,"봇들이 더 뜸하게 말합니다.")
faster.caption="간격 늘리기"
text(more,3,140,320,19,"나오는 대화 종류  "..pale.."·  눌러서 켜고 끕니다.|r","GameFontHighlightSmall")
local talkKinds={}
for i=1,15 do
    local b=button(more,((i-1)%4)*82,160+math.floor((i-1)/4)*25,78,23,"",function(self) talkDo("kind",self.kind) end)
    b:GetFontString():SetFontObject("GameFontHighlightSmall")
    talkKinds[i]=b
end
local talkAll=button(more,246,235,78,23,"모두 켜기",function() talkDo("kind") end,"꺼 둔 종류를 모두 다시 켭니다.")
talkAll:GetFontString():SetFontObject("GameFontHighlightSmall")
talkJoin.quiet=true;talkAll.quiet=true
button(pages.main,0,122,161,25,"명령어 보기",function() turn("words") end,"파티에 쓰면 알아듣는 말을 봅니다.")
button(pages.main,163,122,161,25,"자세히",function() turn("more") end,"채널, 길드, AI, 간격, 대화 종류를 정합니다.")
button(more,0,262,324,25,"간단히",function() turn("main") end,"자주 쓰는 설정만 봅니다.")
button(pages.words,0,262,324,25,"돌아가기",function() turn("main") end,"대화 설정으로 돌아갑니다.")
local wordRows
local function drawWords()
    if wordRows then return end
    local data=BotChatKRBridge81.commands
    if type(data)~="table" then return end
    wordRows=true
    local y=32
    local function row(a,b,c,color)
        text(pages.words,4,y,58,17,(color or amber)..a.."|r","GameFontHighlightSmall")
        text(pages.words,64,y,196,17,b,"GameFontHighlightSmall")
        text(pages.words,262,y,62,17,c,"GameFontHighlightSmall");y=y+17
    end
    row("말","봇이 실제로 움직이는 것","되돌리기",green)
    for _,v in ipairs(data.moves) do row(v[1],v[2],v[3]=="없음" and pale.."-|r" or v[3]) end
    y=y+6
    row("말","확인하거나 막기만 하는 것","되돌리기",green)
    for _,v in ipairs(data.checks) do row(v[1],v[2],v[3]=="없음" and pale.."-|r" or v[3]) end
    text(pages.words,4,y+4,320,17,pale..data.note.."|r","GameFontHighlightSmall")
end
local function drawTalk()
    local api=talkApi()
    local v=api and api.view()
    visible(talkBox,v);visible(talkNone,not v)
    if not v then return end
    for k,p in pairs(pages) do visible(p,k==talkPage) end
    if talkPage=="words" then drawWords() end
    picture(talkLamp,not v.on and "unknown" or v.shown and "on" or "ask")
    set(talkState,not v.on and "봇 대화가 꺼져 있습니다." or not v.id and warn..(v.busy and "공개 채널에 들어가는 중" or "공개 채널에 없습니다.").."|r" or
        not v.shown and warn.."공개 채널을 보는 채팅창이 없습니다.|r" or
        "공개 채널 /"..v.id.."   "..pale..(v.bots and "말할 봇 "..v.bots.."명" or "봇 찾는 중").."|r")
    talkJoin:paint(v.on and not v.shown,not v.on and "봇 대화 전체를 먼저 켜세요." or v.shown and "이미 들어가 있습니다." or nil)
    local mood=api.moodNow()
    for _,b in ipairs(moods) do b:paint(b.id==mood) end
    v.auto=C.db.autoAid~=false;v.aid=C.db.aidBar~=false
    local needsParty={partyAI=true,state=true,tale=true}
    for _,b in ipairs(talkOpts) do
        local on=v[b.id]
        local own=b.id=="auto" or b.id=="aid"
        set(b,b.label.."  ·  "..yn(on))
        b:paint(on or "idle",not own and (needsParty[b.id] and not v.party and "파티 대화를 먼저 켜세요." or b.id~="on" and not v.on and "봇 대화 전체를 먼저 켜세요.")
            or b.id=="aid" and C.db.quickBar==false and "설정에서 빠른 단추를 먼저 켜세요." or nil)
    end
    set(talkGap,"봇끼리 대화  ·  약 "..(v.gap<60 and v.gap.."초" or v.gap%60==0 and (v.gap/60).."분" or math.floor(v.gap/60).."분 "..(v.gap%60).."초").."마다")
    local missing
    local list=api.kinds()
    for i,b in ipairs(talkKinds) do
        local k=list[i]
        visible(b,k)
        if k then
            b.kind=k.name;set(b,k.name);b:paint(k.on or "idle")
            missing=missing or not k.on
        end
    end
    talkAll:paint(nil,not missing and "꺼 둔 종류가 없습니다." or nil)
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

local miniState=text(mini,9,5,222,20,nil,"GameFontHighlightSmall")
local fewer=button(mini,187,5,22,20,"−",function()
    local f=C.db.favorites;if #f>4 then table.remove(f) end;C.refresh()
end)
local more=button(mini,211,5,22,20,"+",function()
    local f=C.db.favorites
    if #f<6 then
        local used={};for _,id in ipairs(f) do used[id]=true end
        for _,id in ipairs(C.orderActions) do if not used[id] then f[#f+1]=id;break end end
    end
    C.refresh()
end)
local miniEdit=button(mini,236,5,47,20,"편집",function() C.edit=not C.edit;C.refresh() end)
button(mini,285,5,48,20,"전체",function() C.view(false) end)
local favorites={}
for i=1,6 do
    local index=i
    favorites[i]=button(mini,0,0,75,25,"",function()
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

local function drawRoster(s)
    set(zone,s.kind=="party" and ("던전  ·  "..s.zone) or ("던전 밖 · "..s.zone))
    set(counts,s.summary:gsub("  ·  선택 기준 포함","").."   "..pale..(s.inferred and "* 고른 역할" or "기준 65% · 35%").."|r")
    local role=C.order[roleIndex]
    set(roleBtn,role and ("표시  ·  "..C.roles[role]) or "역할 전체")
    local filtered={}
    for _,m in ipairs(s.rows) do if not role or m.role==role then filtered[#filtered+1]=m end end
    local pages=math.max(1,math.ceil(#filtered/5))
    page=math.min(pages,math.max(1,page))
    set(counter,page.." / "..pages)
    for _,f in ipairs(pager) do visible(f,pages>1) end
    for i=1,5 do
        local m=filtered[(page-1)*5+i]
        local col=rows[i]
        set(col[1],m and ((m.me and amber or m.bot and green or pale)..m.name.."|r") or "")
        set(col[2],m and (C.roles[m.role]..(m.inferred and "*" or "").." · "..m.class) or "")
        local data=""
        if m then
            data=m.reason~="" and (warn..m.reason.."|r") or ("생명력 "..C.percent(m.hp)..(m.mana and "  마나 "..C.percent(m.mp) or ""))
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
        set(needs[i],C.roles[r].."   현재 "..have.." / 목표 "..want.."   "..value.."|r")
    end
    local cls=C.classes[d.prefer]
    set(classBtn,d.prefer==1 and "선호 없음" or "선호  ·  "..cls)
    set(classInfo,d.prefer==1 and "눌러서 직업 선택" or cls.."  "..(s.classes[cls] or 0).."명 참여 중")
    set(total,(sum>5 and warn or pale).."목표 "..sum.."명 · 빈자리 "..math.max(0,5-s.n).."개 · "..
        (sum>5 and "5인에 맞게 목표를 줄이세요." or s.inferred and "직접 선택한 역할도 포함됩니다." or "미지정 역할은 따로 확인하세요.").."|r")
end
local function drawLog()
    set(logBtn,logPage==1 and "이전 요청" or "최근 요청")
    for i=1,6 do
        local item=C.history[(logPage-1)*6+i]
        local row=logs[i]
        set(row[1],item and item.stamp or "")
        set(row[2],item and item.caption or (i==1 and "표시할 요청 없음" or ""))
        set(row[3],item and item.scope or "")
        set(row[4],item and (((item.state=="응답 확인" or item.state=="상태 일치" or item.state=="대상 일치" or item.state=="시전 확인") and green or item.state=="요청 전송" and amber or warn)..item.state.."|r") or "")
    end
end
local function drawSettings(d)
    local cfg=L.settings()
    local labels={"메뉴  ·  "..(cfg.mode=="original" and "원문" or cfg.mode=="both" and "한·영 병기" or "한국어"),
      "대사 번역  ·  "..yn(cfg.replies~=false),"명령어 표시  ·  "..yn(d.commands),"전투 시 소형  ·  "..yn(d.autoMini),
      "창 축소  ·  "..math.floor(d.scale*100+.5).."%","창 확대","위치 초기화","미번역 진단  ·  "..yn(cfg.diagnostic),
      "진단 미리보기","진단 초기화","로그인  ·  "..(d.openAtLogin==nil and "마지막 상태 기억" or d.openAtLogin and "항상 열기" or "항상 숨기기"),"파티 대화 연동  ·  "..yn(C.linked()),"고르면 상태 읽기  ·  "..yn(d.autoRead~=false),
      "빠른 단추  ·  "..yn(d.quickBar~=false),"단축키 보기"}
    for i,v in ipairs(labels) do set(opts[i],v) end
    local link=L.legacy() and "이전 봇 대화가 메뉴 번역을 맡습니다. 5.2.0 이상으로 갱신하세요." or
        (C.linked() and "내 파티 대화에서 엠탐, 쉬자, 가자, 상태, 공격 등을 인식합니다." or "파티 대화는 봇 대화 5.2.0 이상을 켜고 연동을 선택하세요.")
    set(settingInfo,pale.."버전 1.6.0|r")
    set(settingHelp,link.."\n/봇 소형 · 휴식 · 재개 · 상태 · 확인 · 복구\n"..pale.."진단은 가린 문구 유형만 저장하며 보내지 않습니다.|r")
end
local function drawMini(s,d,last)
    local n=#d.favorites
    local w=math.floor(328/n)
    miniState:SetWidth(C.edit and 174 or 222)
    local flee=C.fleeing(s)
    set(miniState,C.edit and (flee>0 and warn.."후퇴 켜짐 "..flee.."명|r · 편집 중" or "눌러서 변경 · 4~6개") or flee>0 and warn.."후퇴 켜짐 "..flee.."명|r · "..(last and not last:find("후퇴 켜",1,true) and last or warn.."풀려면 ‘후퇴 꺼’|r") or last or (s.wait and warn.."대기 · "..s.wait.."|r" or green.."봇 "..s.bots.."명 · "..(UnitName("target") or "대상 없음").."|r"))
    set(miniEdit,C.edit and "완료" or "편집")
    visible(fewer,C.edit);visible(more,C.edit)
    for i,b in ipairs(favorites) do
        local id=d.favorites[i]
        visible(b,id)
        if id then
            if b.columns~=n then
                b:ClearAllPoints();b:SetPoint("TOPLEFT",7+(i-1)*w,-27)
                b:SetWidth(w-2);b.columns=n
                b:GetFontString():SetWidth(w-6)
            end
            b.key=id
            set(b,C.actions[id].short)
            b:paint(C.edit,not C.edit and C.guard(id,s) or nil)
        end
    end
end
function C.refresh(s)
    local d=C.db
    if not d or (not main:IsShown() and not mini:IsShown()) then return end
    s=s or C.snapshot()
    local r=C.history[1]
    -- One line: the answer to the latest request, then what holds an attack.
    local now=GetTime()
    local fresh=C.feedback and now-(C.feedbackAt or 0)<5 and C.feedback
    if r and now-r.time<10 and (C.feedbackAt or 0)<=r.time then fresh=r.caption.."  ·  "..r.state end
    if mini:IsShown() then drawMini(s,d,fresh);return end
    resize(panels[d.tab] and d.tab or "party")
    for k,v in pairs(panels) do visible(v,d.tab==k);tabs[k]:paint(d.tab==k) end
    picture(lockButton.pic,d.locked and "locked" or "unlocked")
    lockButton.caption=d.locked and "해제" or "잠금"
    picture(linkDot,C.linked() and "on" or "unknown")
    set(linkLabel,C.linked() and green.."파티 대화 연결|r" or pale.."버튼으로만 제어|r")
    if d.tab=="party" then
        local hint=C.guard("selected",s)
        local name=UnitName("target")
        set(selected,not name and "봇 "..s.bots.."명 전체  "..pale.."·  대상 없음|r" or
            not hint and amber..name.."|r  "..pale.."·  후퇴·태세는 이 봇만|r" or
            UnitCanAttack("player","target") and warn..name.."|r  "..pale.."·  적|r" or name.."  "..pale.."·  파티 봇 아님|r")
        for role,f in pairs(chips) do set(f,(role=="NONE" and "미지정" or C.roles[role]).." "..s.counts[role]) end
        for _,t in ipairs(toggles) do
            local state,label,want=C.state(t.id,s)
            picture(t.lamp,state=="mixed" and "ask" or state)
            set(t.label,label)
            t.on.lit=state=="on" or state=="ask" and want and "ask" or nil
            t.off.lit=state=="off" and "off" or state=="ask" and not want and "ask" or nil
        end
    elseif d.tab=="dungeon" then drawRoster(s)
    elseif d.tab=="plan" then drawPlan(s,d)
    elseif d.tab=="bots" then drawBots(s)
    elseif d.tab=="history" then drawLog()
    elseif d.tab=="chat" then drawTalk()
    else drawSettings(d) end
    for _,b in ipairs(controls) do
        if b:IsVisible() then b:paint(b.key=="attack" or b.lit,C.guard(b.key,s,b.dungeon)) end
    end
    local why=C.guard("attack",s)
    local guidance
    if d.tab=="bots" then guidance=C.guard("selected",s) or ("선택한 봇  ·  "..(UnitName("target") or "미확인"))
    elseif d.tab=="plan" then guidance="목표를 바꿔도 파티원은 그대로입니다."
    elseif d.tab=="settings" then guidance="메뉴 표시는 다음에 여는 메뉴부터 바뀝니다."
    elseif d.tab=="chat" then
        local api=talkApi();local v=api and api.view()
        guidance=v and v.on and not v.id and v.note or "봇의 말은 내 화면에만 보입니다."
        -- 채널에 들어가지 못한 까닭은 여기에만 나온다. 이 탭에서는 후퇴 경고보다 먼저 적는다.
        if v and v.on and not v.id then fresh="후퇴 켜짐 "..C.fleeing(s).."명 · "..v.note;if C.fleeing(s)==0 then fresh=v.note end end
    elseif d.tab=="history" then guidance="봇 설정은 요청 뒤 60초 안에 확인합니다."
    elseif d.tab=="dungeon" then guidance=UnitName("target") and ("현재 대상  ·  "..UnitName("target")) or "다음 전투를 요청하려면 적을 선택하세요." end
    if s.block then guidance=nil;why=s.block end
    local flee,sure=C.fleeing(s)
    if flee>0 then
        -- 다른 안내가 나와도 후퇴가 켜져 있다는 말은 남는다.
        local head=warn.."후퇴 켜짐 "..flee.."명"..(sure and "" or "(요청함)")
        guidance=nil
        if fresh and not fresh:find("후퇴 켜",1,true) then fresh=head.."|r · "..fresh
        elseif not fresh then
            local off=C.guard("fleeOff",s)
            fresh=head..(off and " · 지금 못 누름 · "..off or " · 풀려면 ‘공격’이나 ‘후퇴 꺼’").."|r"
        end
    end
    local all=C.guard("fleeOff",s)
    picture(infoIcon,flee>0 and "alert" or (fresh or guidance) and "unknown" or why and "alert" or "on")
    set(info,fresh or guidance or
        (why and warn..(all and "지금 못 누름  ·  " or "공격 보류  ·  ")..why.."|r" or green.."선택한 적에게 공격 요청 가능|r"))
end
local points={TOP=1,TOPLEFT=1,TOPRIGHT=1,BOTTOM=1,BOTTOMLEFT=1,BOTTOMRIGHT=1,LEFT=1,RIGHT=1,CENTER=1}
local function position(f,store,dy)
    f.storage=store
    f:ClearAllPoints()
    if points[store.point] and points[store.relativePoint] and type(store.x)=="number" and type(store.y)=="number" then
        f:SetPoint(store.point,UIParent,store.relativePoint,store.x,store.y)
    else f:SetPoint("CENTER",UIParent,"CENTER",0,dy) end
end
-- Keep access to both windows even when they were closed before login.
local mapButton
local function placeButton()
    -- Stay clear of tracking, the GM menu and the clock on the 18414 minimap.
    local a=math.rad(C.db.minimapLower==true and 240 or 140)
    mapButton:ClearAllPoints()
    mapButton:SetPoint("CENTER",Minimap,"CENTER",
        math.cos(a)*(Minimap:GetWidth()/2+10),math.sin(a)*(Minimap:GetHeight()/2+10))
end
function C.layoutMinimap()
    if not Minimap or not L.supported() then return end
    if mapButton then placeButton();return end
    local b=CreateFrame("Button","MoPBotControlKRMinimapButton",Minimap)
    mapButton=b
    b:SetSize(32,32)
    b:SetFrameStrata("MEDIUM")
    b:SetFrameLevel(Minimap:GetFrameLevel()+9)
    b:RegisterForClicks("LeftButtonUp","RightButtonUp","MiddleButtonUp")
    local icon=b:CreateTexture(nil,"ARTWORK")
    icon:SetTexture("Interface\\Icons\\INV_Misc_Head_ClockworkGnome_01")
    icon:SetTexCoord(.07,.93,.07,.93)
    icon:SetSize(21,21)
    icon:SetPoint("CENTER",0,0)
    local ring=b:CreateTexture(nil,"OVERLAY")
    ring:SetTexture("Interface\\Minimap\\MiniMap-TrackingBorder")
    ring:SetSize(54,54)
    ring:SetPoint("TOPLEFT",0,0)
    b:SetHighlightTexture("Interface\\Minimap\\UI-Minimap-ZoomButton-Highlight","ADD")
    b:SetScript("OnEnter",function(self)
        GameTooltip:SetOwner(self,"ANCHOR_LEFT")
        GameTooltip:SetText("봇 제어",1,.82,.2)
        GameTooltip:AddLine("왼쪽 클릭  ·  제어창 열기/닫기",1,1,1)
        GameTooltip:AddLine("오른쪽 클릭  ·  소형 바 열기/닫기",1,1,1)
        GameTooltip:AddLine(C.db.locked and "위치 잠김  ·  /봇 잠금으로 해제" or "휠 클릭  ·  아이콘 위아래 이동",.55,.85,1)
        GameTooltip:Show()
    end)
    b:SetScript("OnLeave",function() GameTooltip:Hide() end)
    b:SetScript("OnClick",function(_,key)
        if key=="MiddleButton" then
            if C.db.locked then return end
            C.db.minimapLower=C.db.minimapLower~=true or nil
            GameTooltip:Hide()
            placeButton()
            return
        end
        local small=key=="RightButton"
        if (small and mini or main):IsShown() then C.hide() else C.view(small) end
    end)
    placeButton()
end

function C.layout(reset)
    local d=C.db
    if InCombatLockdown() and C.quick:IsShown() then
        -- The buttons could not follow. Size and place are applied after the fight.
        C.later=(reset or C.later=="reset") and "reset" or "size"
        return
    end
    if reset then
        d.point,d.relativePoint,d.x,d.y=nil,nil,nil,nil
        d.miniPos={}
        d.minimapLower=nil
    end
    C.layoutMinimap()
    local tab=heights[d.tab] and d.tab or "party"
    local row=C.quickRow()
    main.home=nil;main.lifted=nil;main.high=heights[tab];main:SetHeight(main.high+row);mini:SetHeight(56+row)
    infoIcon:ClearAllPoints();infoIcon:SetPoint("BOTTOMLEFT",11,7+row)
    info:ClearAllPoints();info:SetPoint("BOTTOMLEFT",29,5+row)
    for _,f in ipairs({main,mini}) do if row>0 then f.row:Show() else f.row:Hide() end end
    position(main,d,0);position(mini,d.miniPos,-180)
    local scale=math.min(d.scale,(UIParent:GetWidth()-12)/W,(UIParent:GetHeight()-12)/(H+C.quickRow()))
    main:SetScale(scale);mini:SetScale(scale)
    C.layoutQuick()
end
function C.hide()
    C.db.hideOnLogin=true;C.edit=false;C.auto=nil
    main:Hide();mini:Hide();preview:Hide();L.reset()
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
    C.closeBotMenu()
    C.db.tab=panels[tab] and tab or "party"
    C.db.dungeon=C.db.tab=="dungeon"
    C.view(false)
end
