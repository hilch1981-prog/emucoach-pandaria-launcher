-- Bot menus inside the control window. The server sends them as an NPC dialogue whose
-- speaker is the player or one of the party bots, so the game opens its parchment window.
-- That window is put away without ending the dialogue and the same options are listed here.
-- Dialogues of real NPCs, quests and unknown menus keep the game's window.
local _,C=...
local L=EmuCoachBotLocale81
local kinds={"party","role","selected","spec","advanced"}
local titles={party="파티 관리",role="봇 추가",selected="선택한 봇 관리",spec="전문화와 특성",advanced="고급 설정"}
local ask={[".bots addRoleBotsToGroup"]="role",[".bots manageparty"]="party",[".bots manageselectedbot"]="selected"}
local expected,shown,live,closeAt,picked
local page=1
local f=CreateFrame("Frame","MoPBotMenu81",UIParent)
f:EnableMouse(true);f:Hide()
C.ui.skin(f,{.024,.052,.068,1},{.86,.68,.36},12)
C.menu=f
local title=C.ui.text(f,10,5,304,18,nil,"GameFontNormalSmall")
local buttons={}
local function plain(s)
    return (s:gsub("|T.-|t",""):gsub("|c%x%x%x%x%x%x%x%x",""):gsub("|r",""):gsub("|H.-|h(.-)|h","%1"))
end
local function options()
    if not GetGossipOptions then return end
    local ok,items=pcall(function() return {GetGossipOptions()} end)
    return ok and #items>0 and #items%2==0 and items or nil
end
-- Which page this is: the one just asked for, else the one most options belong to.
local function classify(items,hint)
    local best,top=nil,0
    for _,kind in ipairs(kinds) do
        local n=0
        for i=1,#items,2 do
            local ko,_,group=L.translate(items[i],kind)
            if ko then n=n+1+(group==kind and 1 or 0)+(kind==hint and .5 or 0) end
        end
        if n>top then best,top=kind,n end
    end
    return best,top
end
local function mine(items)
    if GetNumGossipAvailableQuests and GetNumGossipAvailableQuests()>0 or
        GetNumGossipActiveQuests and GetNumGossipActiveQuests()>0 then return end
    local guid,name=UnitGUID("npc"),UnitName("npc")
    if guid and guid~=UnitGUID("player") and not L.bot(guid,name) then return end
    local hint=expected and GetTime()<=expected.untilAt and expected.kind
    local kind,score=classify(items,hint)
    if hint then return kind or hint end
    -- Opened some other way: other menus of this server also speak as the player.
    if kind and score>#items/2 then return kind end
end
-- Hiding the game's window normally ends the dialogue in its OnHide script.
local function putAway()
    local g=GossipFrame
    if not g or not g:IsShown() then return end
    local old=g:GetScript("OnHide")
    g:SetScript("OnHide",nil)
    if HideUIPanel then HideUIPanel(g) end
    if g:IsShown() then g:Hide() end
    g:SetScript("OnHide",old)
end
local function rows() return math.max(1,math.floor((f.high-54)/28)) end
local function place(count)
    local host=C.main:IsShown() and C.main or C.mini:IsShown() and C.mini or UIParent
    f:SetParent(host);f:ClearAllPoints();f:SetFrameStrata("DIALOG")
    f:SetFrameLevel(host:GetFrameLevel()+30)
    f:SetScale(host==UIParent and C.db.scale or 1)
    if host==C.main then
        f.high=C.main.high-86
        f:SetPoint("TOPLEFT",8,-61)
    else
        f.high=54+28*math.max(1,math.min(7,math.ceil(count/2)))
        local low=host==C.mini and C.mini.GetBottom and C.mini:GetBottom()
        if host==UIParent then f:SetPoint("CENTER",UIParent,"CENTER",0,60)
        elseif low and low<f.high+10 then f:SetPoint("BOTTOM",C.mini,"TOP",0,2)
        else f:SetPoint("TOP",C.mini,"BOTTOM",0,-2) end
    end
    f:SetSize(324,f.high)
end
local function pick(id)
    if not live or not shown or picked and GetTime()-picked<.4 then return end
    local e=shown[id]
    if not e then return end
    picked=GetTime()
    local order=C.menuPick(f.kind,e.key)
    if order then f:Hide();C.send(order);return end
    local kind=e.key=="development" and "advanced" or e.key=="party management" and "role" or
        e.key and (e.key:match(" by spec$") or e.key=="talent management") and "spec" or
        e.key~="back" and f.kind or nil
    expected={kind=kind or f.parentKind or f.kind,untilAt=GetTime()+8}
    f.parentKind=f.kind
    SelectGossipOption(id)
end
for i=1,14 do
    local b
    b=C.ui.button(f,8+((i-1)%2)*155,26+math.floor((i-1)/2)*28,153,26,"",function() pick(b.id) end)
    buttons[i]=b
end
local back=C.ui.button(f,8,0,74,22,"뒤로",function() pick(f.back) end)
local before=C.ui.button(f,120,0,28,22,"<",function() page=page-1;C.drawMenu() end)
local where=C.ui.text(f,152,0,42,22,nil,"GameFontHighlightSmall")
where:SetJustifyH("CENTER")
local after=C.ui.button(f,198,0,28,22,">",function() page=page+1;C.drawMenu() end)
local shut=C.ui.button(f,242,0,74,22,"닫기",function() f:Hide() end)
shut.caption="메뉴 닫기"
function C.drawMenu()
    local list,keep={},{}
    f.back=nil
    for id,e in ipairs(shown) do
        if e.key=="back" then f.back=id else list[#list+1]=id end
    end
    place(#list)
    local size=math.min(14,rows()*2)
    local pages=math.max(1,math.ceil(#list/size))
    page=math.max(1,math.min(page,pages))
    for i,b in ipairs(buttons) do
        local id=i<=size and list[(page-1)*size+i]
        if id then
            local e=shown[id]
            b.id=id;b.caption=plain(e.label);b.info=e.label~=e.raw and plain(e.raw) or nil
            b:SetText(e.label);b:paint(e.on)
            b:Show()
        else b:Hide() end
    end
    local y=-(f.high-26)
    for _,v in ipairs({{back,8},{before,120},{where,152},{after,198},{shut,242}}) do
        v[1]:ClearAllPoints();v[1]:SetPoint("TOPLEFT",v[2],y)
    end
    for _,v in ipairs({{back,f.back},{before,pages>1},{where,pages>1},{after,pages>1}}) do
        if v[2] then v[1]:Show() else v[1]:Hide() end
    end
    where:SetText(page.." / "..pages)
    title:SetText(f.heading)
    f:Show()
end
function C.menuOpen() return live and f:IsShown() or false end
function C.closeBotMenu() if f:IsShown() then f:Hide() end end
f:SetScript("OnHide",function(self)
    -- Also reached when the window around it is hidden.
    self:Hide()
    closeAt,picked=nil,nil
    if live then live=false;CloseGossip() end
end)
-- Escape closes it like any other window.
if UISpecialFrames then UISpecialFrames[#UISpecialFrames+1]="MoPBotMenu81" end
hooksecurefunc("SendChatMessage",function(cmd)
    local kind=type(cmd)=="string" and ask[cmd]
    if kind then expected={kind=kind,untilAt=GetTime()+8};f.parentKind=nil end
end)
local events=CreateFrame("Frame")
for _,e in ipairs({"GOSSIP_SHOW","GOSSIP_CLOSED","GOSSIP_CONFIRM","GOSSIP_ENTER_CODE"}) do events:RegisterEvent(e) end
events:SetScript("OnEvent",function(_,e)
    if not C.db or not L.supported() then return end
    if e=="GOSSIP_CLOSED" then
        live=false
        -- The server closes and reopens the dialogue between two pages.
        if f:IsShown() then
            if picked and GetTime()-picked<2 then closeAt=GetTime()+.8 else f:Hide() end
        end
    elseif e=="GOSSIP_SHOW" then
        local items=options()
        local kind=items and mine(items)
        -- 물은 뒤에 다른 봇을 골랐다. 앞 봇의 메뉴를 새 봇의 이름으로 보여 주지 않는다.
        if kind=="selected" and not (C.batching and C.batching()) and C.strayAnswer() then
            live=false;C.closeBotMenu();CloseGossip();return
        end
        if C.db.gameMenu==true then kind=nil end
        if not kind then
            live=false
            C.closeBotMenu()
            return
        end
        putAway()
        -- Our own status questions are read and closed without showing anything.
        if C.batching and C.batching() or C.closeMenu then return end
        expected=nil;closeAt=nil;picked=nil;live=true
        local mode=L.settings().mode
        shown={}
        for i=1,#items,2 do
            local ko,key=L.translate(items[i],kind)
            local value=plain(items[i]):lower():match("%((%a+)%)%s*$") or key=="pvp gear" and plain(items[i]):lower():match("(%a+)%s*$")
            shown[#shown+1]={raw=items[i],key=key,label=mode~="original" and ko or items[i],
                on=value=="on" and true or value=="off" and "off" or nil}
        end
        local who=kind=="selected" and UnitName("target")
        f.kind=kind;f.heading=titles[kind]..(who and "  ·  "..who or "")
        page=1
        C.drawMenu()
    end
end)
events:SetScript("OnUpdate",function()
    if closeAt and GetTime()>=closeAt then closeAt=nil;if not live then f:Hide() end end
end)
