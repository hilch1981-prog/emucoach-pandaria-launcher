-- One-press keys. Choosing a target from a key needs Blizzard's secure macro
-- buttons, also in combat. Their text can only be written out of combat, so it is
-- prepared ahead of time. They look like the last row of the main or mini window, but
-- are neither its children nor anchored to it: either would lock that window in combat.
-- The row is followed by plain screen coordinates instead.
local _,C=...
local L=EmuCoachBotLocale81
-- Spell, learned at level (SpellLevels.dbc). Cast on request by level 90 bots in a fight.
local heal={PRIEST={{2061,7}},PALADIN={{19750,14}},SHAMAN={{8004,7}},DRUID={{8936,18},{774,4}},MONK={{116694,32},{115175,10}}}
-- Any of the listed auras already covers the same bonus, so nothing is cast over it.
local buffs={
    {name="체력",auras={21562,469,109773},from={{"PRIEST",21562,22}}},
    {name="지능",auras={1459,61316,109773},from={{"MAGE",1459,58}}},
    {name="능력치",auras={1126,20217,117666},from={{"DRUID",1126,62},{"PALADIN",20217,30},{"MONK",115921,22}}},
}
local food={{43987,72,"식탁"},{42955,38,"음식"}}
local order={"heal","ready","read"}
local names={heal="살려줘",ready="출발 준비",read="봇 상태 읽기"}
local help={
    heal="치유 봇에게 나를 치유하라고 요청합니다. 전투 중에도 누를 수 있고, 공격 봇의 행동은 바꾸지 않습니다.",
    ready="빠진 버프를 요청하고, 생명력이나 마나가 부족하면 마법사 봇에게 음식을 요청합니다. 전투 밖에서만 씁니다.",
    read="파티 봇 전체에게 따라오기, 후퇴, 선공 설정을 한 번에 물어봅니다."}
C.quickNames=names
local why,plan,made={},{},{}
local quiet=0
local function locked() return InCombatLockdown() and true or false end

local bar=CreateFrame("Frame","MoPBotQuick81",UIParent)
bar:SetSize(324,24);bar:SetFrameStrata("DIALOG")
C.ui.skin(bar,{.024,.052,.068},{.86,.68,.36},10)
bar:Hide()
C.quick=bar
local loose
-- Only when its window was closed during a fight does the row need a background of its own.
local function plate(on)
    if loose==on then return end
    loose=on
    bar:SetBackdropColor(.024,.052,.068,on and .985 or 0);bar:SetBackdropBorderColor(.86,.68,.36,on and 1 or 0)
end
local function wanted() return C.db and C.db.quickBar~=false and L.supported() end
function C.quickRow() return wanted() and 32 or 0 end
function C.quickOn(host) return bar:IsShown() and bar.host==host end
function C.syncQuick()
    if not C.db then return end
    local host=C.main:IsShown() and C.main or C.mini:IsShown() and C.mini or nil
    if not locked() then
        local left,bottom
        if wanted() and host then left,bottom=host:GetLeft(),host:GetBottom() end
        if left and bottom then
            local x,y,scale,level=left+8,bottom+6,host:GetScale(),host:GetFrameLevel()+20
            if bar.host~=host or bar.x~=x or bar.y~=y or bar.size~=scale then
                bar.host,bar.x,bar.y,bar.size=host,x,y,scale
                bar:SetScale(scale);bar:SetFrameLevel(level)
                bar:ClearAllPoints();bar:SetPoint("BOTTOMLEFT",UIParent,"BOTTOMLEFT",x,y)
            end
            bar:Show()
        else bar:Hide();bar.host=nil end
    end
    plate(bar:IsShown() and bar.host~=host)
    for _,f in ipairs({C.main,C.mini}) do
        if f==host and not C.quickOn(f) and locked() then f.row.hint:Show() else f.row.hint:Hide() end
    end
end
for _,f in ipairs({C.main,C.mini}) do
    f:HookScript("OnShow",function() C.syncQuick() end)
    f:HookScript("OnHide",function(self)
        if self.moving then self:GetScript("OnDragStop")(self) end
        C.syncQuick()
        if locked() and C.quickOn(self) then C.notice("빠른 단추는 전투가 끝나면 함께 닫힙니다.") end
    end)
    f:HookScript("OnUpdate",function(self) if self.moving then C.syncQuick() end end)
end

local function secure(name,parent)
    local b=CreateFrame("Button",name,parent,"SecureActionButtonTemplate")
    return b
end
local buttons,parts={},{}
for i,id in ipairs(order) do
    local kind=id
    local b=secure("MoPBotQuick81"..id,bar)
    buttons[id]=b
    b:SetSize(106,24);b:SetPoint("TOPLEFT",(i-1)*109,0)
    b:RegisterForClicks("LeftButtonUp","RightButtonUp")
    C.ui.skin(b,id=="heal" and {.07,.21,.13} or {.09,.165,.205},id=="heal" and {.33,.72,.43} or {.27,.43,.48},10)
    local glow=b:CreateTexture(nil,"HIGHLIGHT")
    glow:SetPoint("TOPLEFT",3,-3);glow:SetPoint("BOTTOMRIGHT",-3,3);glow:SetTexture(1,.8,.4,.16)
    b.label=b:CreateFontString(nil,"OVERLAY","GameFontHighlightSmall")
    b.label:SetPoint("CENTER",0,0);b.label:SetSize(102,20);b.label:SetText(names[id])
    b:SetScript("OnEnter",function(self)
        GameTooltip:SetOwner(self,"ANCHOR_RIGHT")
        GameTooltip:AddLine(names[kind],1,.85,.5,true)
        GameTooltip:AddLine(help[kind],.86,.92,.96,true)
        if why[kind] then GameTooltip:AddLine(why[kind],1,.63,.4,true)
        elseif plan[kind] and plan[kind].text then GameTooltip:AddLine(plan[kind].text,.55,.9,.8,true) end
        GameTooltip:AddLine("단축키  "..(C.db.keys[kind] or "없음").."  ·  오른쪽 클릭으로 지정",.68,.77,.82,true)
        GameTooltip:Show()
    end)
    b:SetScript("OnLeave",function() GameTooltip:Hide() end)
    -- The macro only picks one of two parts: go back to the previous target, or to no
    -- target when there was none. /targetlasttarget alone would dig up an old enemy.
    b:SetAttribute("type1","macro")
    parts[id]={secure("MoPBotQuick81"..id.."A",UIParent),secure("MoPBotQuick81"..id.."B",UIParent)}
    for _,p in ipairs(parts[id]) do p:SetAttribute("type","macro");p:Hide() end
end
local function write(id,lines)
    local body=table.concat(lines,"\n")
    if made[id]==body then return end
    made[id]=body
    local none=#lines==0
    parts[id][1]:SetAttribute("macrotext",none and "" or body.."\n/targetlasttarget")
    parts[id][2]:SetAttribute("macrotext",none and "" or body.."\n/cleartarget")
    buttons[id]:SetAttribute("macrotext1",none and "" or
        "/click [@target,exists] MoPBotQuick81"..id.."A; MoPBotQuick81"..id.."B")
end
local function known(list,level)
    for _,v in ipairs(list) do if (level or 0)>=v[2] then return v end end
end
local function safe(name) return type(name)=="string" and name~="" and #name<=48 and not name:find("[%z\001-\032\127|/;%[%]%-]") end
local function cast(m,spell) return "/s .bots control botcast "..m.name.." "..spell end
local function active(s,m) return m.bot and not m.me and not m.offline and m.guid and safe(m.name) end
local function healers(s)
    local sure,maybe={},{}
    for _,m in ipairs(s.rows) do
        local spell=active(s,m) and not m.dead and heal[m.token] and known(heal[m.token],m.level)
        if spell then
            local list=m.role=="HEALER" and sure or m.role=="NONE" and maybe
            if list then list[#list+1]={m=m,spell=spell[1]} end
        end
    end
    -- Without a role this realm often reports, a class that can heal is the best guess.
    return #sure>0 and sure or maybe
end
local function covered(m,b)
    for _,id in ipairs(b.auras) do
        local name=GetSpellInfo(id)
        if name and UnitAura(m.unit,name) then return true end
    end
end
local function lacking(s)
    local need={}
    for _,b in ipairs(buffs) do
        local who={}
        for _,m in ipairs(s.rows) do
            if not m.missing and not m.offline and not m.dead and UnitIsVisible(m.unit) and not covered(m,b) then who[#who+1]=m.name end
        end
        if #who>0 then
            for _,f in ipairs(b.from) do
                local giver
                for _,m in ipairs(s.rows) do
                    if m.token==f[1] and active(s,m) and not m.dead and (m.level or 0)>=f[3] then giver=giver or m end
                end
                if giver then need[#need+1]={b=b,m=giver,spell=f[2],who=who};break end
            end
        end
    end
    return need
end
local function hungry(s)
    for _,m in ipairs(s.rows) do
        if not m.dead and not m.offline and ((m.hp or 100)<80 or m.mana and (m.mp or 100)<80) then return true end
    end
end
-- Writes the three macros again when the party, its buffs or its health changed.
function C.prepare(s)
    if not C.db or locked() then return end
    s=s or C.snapshot()
    local common=not L.supported() and "빌드 18414에서만 쓸 수 있습니다." or s.block or s.n<2 and "파티를 먼저 구성하세요." or
        not s.leader and "파티장만 요청할 수 있습니다." or s.bots==0 and "접속 중인 파티 봇이 없습니다." or nil
    for _,id in ipairs(order) do why[id]=common;plan[id]={} end
    local lines={heal={},ready={},read={}}
    if not common then
        local list=healers(s)
        if #list==0 then why.heal="치유할 수 있는 봇이 없습니다." end
        local who={}
        for i=1,math.min(2,#list) do
            if i==1 then lines.heal[1]="/target player" end
            lines.heal[#lines.heal+1]=cast(list[i].m,list[i].spell)
            who[i]=list[i].m.name
            plan.heal[i]={guid=list[i].m.guid,name=list[i].m.name,spell=list[i].spell}
        end
        plan.heal.text=#who>0 and "치유 요청  "..table.concat(who,", ")
        local asked,busy={},{}
        -- Measured on this server: a bot given two spells at once casts only the last one.
        local function add(m,spell,label)
            if busy[m.guid] then return end
            busy[m.guid]=true
            if #lines.ready==0 then lines.ready[1]="/target player" end
            lines.ready[#lines.ready+1]=cast(m,spell)
            plan.ready[#plan.ready+1]={guid=m.guid,name=m.name,spell=spell,label=label}
            asked[#asked+1]=label.." "..m.name
        end
        for _,v in ipairs(lacking(s)) do add(v.m,v.spell,v.b.name) end
        if hungry(s) then
            for _,m in ipairs(s.rows) do
                local v=m.token=="MAGE" and active(s,m) and not m.dead and known(food,m.level)
                if v then
                    plan.ready.food=v[3];plan.ready.foodNow=not busy[m.guid]
                    add(m,v[1],v[3]);break
                end
            end
        end
        plan.ready.text=#asked>0 and "요청할 것  "..table.concat(asked," · ") or "지금 요청할 것이 없습니다. 누르면 준비 상태만 확인합니다."
        for _,m in ipairs(s.rows) do
            if active(s,m) then
                lines.read[#lines.read+1]="/target "..m.unit
                lines.read[#lines.read+1]="/s "..C.actions.selected.cmd
            end
        end
    end
    for _,id in ipairs(order) do write(id,lines[id]);buttons[id].label:SetAlpha(why[id] and .45 or 1) end
end

-- Four answers carry no bot name. They come back in the order of the questions, so they
-- are only used when every question was answered.
local batch
local function flagsOf()
    if not GetGossipOptions then return end
    local ok,items=pcall(function() return {GetGossipOptions()} end)
    if not ok then return end
    local flags,n={},0
    for i=1,#items,2 do
        local _,k=L.translate(items[i],"selected")
        if k=="follow" or k=="flee" or k=="aggressive" then
            local plain=items[i]:lower():gsub("|c%x%x%x%x%x%x%x%x",""):gsub("|r","")
            local v=plain:match("%((%a+)%)%s*$")
            if (v=="on" or v=="off") and flags[k]==nil then flags[k]=v=="on";n=n+1 end
        end
    end
    return n==3 and flags or nil
end
function C.batching() return batch and true or false end
local function finishBatch()
    local b=batch
    batch=nil
    local n=#b.asked
    if #b.answers<n or n==0 then
        C.notice(("봇 %d명 중 %d명만 답했습니다. 누구의 답인지 알 수 없어 기록하지 않았습니다."):format(n,#b.answers),"상태 읽기 · 다시 누르세요.")
        C.refresh();return
    end
    local on={follow=0,flee=0,aggressive=0}
    for i,guid in ipairs(b.asked) do
        for k in pairs(on) do if b.answers[i][k] then on[k]=on[k]+1 end end
        C.recordFlags(guid,b.answers[i],true)
    end
    local function part(label,k) return label.." "..(on[k]==n and "모두 켜짐" or on[k]==0 and "모두 꺼짐" or on[k].."명 켜짐") end
    local line=part("따라오기","follow").." · "..part("후퇴","flee").." · "..part("선공","aggressive")
    C.notice("봇 "..n.."명 확인 · "..line,line)
    C.refresh()
end
local waiting={}
local checkAt,foodAsked
local press={}
function press.read()
    batch={asked={},answers={},untilAt=GetTime()+3}
    C.stopPeek()
end
hooksecurefunc("SendChatMessage",function(cmd,channel)
    if batch and not batch.closed and channel=="SAY" and cmd==C.actions.selected.cmd then
        batch.asked[#batch.asked+1]=UnitGUID("target") or "?"
    end
end)
local function note(id,scope)
    local item={id="quick",caption=names[id],stamp=date("%H:%M:%S"),time=GetTime(),scope=scope,state="요청 전송",group=C.group}
    table.insert(C.history,1,item)
    if #C.history>12 then table.remove(C.history) end
    return item
end
for _,id in ipairs(order) do
    local kind=id
    buttons[id]:SetScript("PreClick",function(_,which)
        quiet=GetTime()+1
        if which=="RightButton" then return end
        C.finish()
        if press[kind] and not why[kind] then press[kind]() end
    end)
    buttons[id]:SetScript("PostClick",function(_,which)
        if which=="RightButton" then C.capture(kind);return end
        if batch then
            batch.closed=true
            if #batch.asked==0 then batch=nil;C.notice("봇에게 묻지 못했습니다. 잠시 후 다시 누르세요.");return end
        end
        if kind=="ready" and UnitAffectingCombat("player") then C.notice("출발 준비는 전투가 끝난 뒤에 누르세요.");return end
        if why[kind] then batch=nil;C.notice(names[kind].." · "..why[kind]);C.refresh();return end
        local p=plan[kind] or {}
        if #p>0 then
            local who,item={},nil
            for i,v in ipairs(p) do who[i]=(v.label and v.label.." " or "")..v.name end
            item=note(kind,p[1].name..(#p>1 and " 외 "..(#p-1) or ""))
            for _,v in ipairs(p) do waiting[#waiting+1]={guid=v.guid,spell=v.spell,name=v.name,label=v.label,item=item,kind=kind,untilAt=GetTime()+6} end
            C.feedback=names[kind].." · "..table.concat(who,", ").." 요청";C.feedbackAt=GetTime()
        end
        if kind=="ready" then foodAsked=p.foodNow and p.food;checkAt=GetTime()+(#p>0 and 5 or 0) end
        C.refresh()
    end)
end
local function readyCheck()
    local s=C.snapshot()
    local issues={}
    for _,v in ipairs(lacking(s)) do issues[#issues+1]=v.b.name.." 버프 없음 "..#v.who.."명" end
    if hungry(s) then issues[#issues+1]=foodAsked and foodAsked.."이 나오면 눌러서 드세요" or
        plan.ready.food and "한 번 더 누르면 "..plan.ready.food.."을 요청합니다" or "생명력이나 마나가 부족합니다" end
    if s.reasons[1] then issues[#issues+1]=C.brief(s) end
    if #issues==0 then C.notice("출발 준비 완료 · 버프와 생명력, 마나를 확인했습니다.","출발 준비 완료")
    else C.notice("출발 준비 · "..table.concat(issues," · "),"준비 확인 · "..issues[1]) end
    C.refresh()
end
function C.quiet() return GetTime()<quiet or batch~=nil end

-- Keys belong to this addon only. Clearing one gives the key back to the game.
local owner=CreateFrame("Frame",nil,UIParent)
local function applyKeys()
    if locked() then owner.late=true;return end
    owner.late=nil
    ClearOverrideBindings(owner)
    for id,key in pairs(C.db.keys) do
        if buttons[id] and type(key)=="string" and key~="" then SetOverrideBindingClick(owner,false,key,"MoPBotQuick81"..id,"LeftButton") end
    end
    for _,id in ipairs(order) do
        local key=C.db.keys[id]
        buttons[id].label:SetText((id=="read" and "봇 읽기" or names[id])..(key and "  |cffffd682"..key.."|r" or ""))
    end
end
function C.setKey(id,key)
    if locked() then C.notice("단축키는 전투가 끝난 뒤에 바꾸세요.");return end
    if key then
        for other,k in pairs(C.db.keys) do if k==key then C.db.keys[other]=nil end end
    end
    ClearOverrideBindings(owner)
    local old=key and GetBindingAction(key) or ""
    C.db.keys[id]=key
    applyKeys()
    if not key then C.notice(names[id].." 단축키를 지웠습니다.")
    else C.notice(names[id].." 단축키 · "..key..(old~="" and " · 원래 기능 ‘"..(_G["BINDING_NAME_"..old] or old).."’ 대신 작동합니다. 지우면 돌아옵니다." or "")) end
end
local grab=CreateFrame("Frame","MoPBotKey81",UIParent)
grab:SetSize(300,70);grab:SetPoint("CENTER",UIParent,"CENTER",0,120);grab:SetFrameStrata("FULLSCREEN_DIALOG")
C.ui.skin(grab,{.024,.052,.068,.985},{.86,.68,.36},14)
grab:EnableKeyboard(true);grab:Hide()
local grabText=grab:CreateFontString(nil,"OVERLAY","GameFontHighlight")
grabText:SetPoint("CENTER",0,0);grabText:SetSize(280,56)
local modifier={LSHIFT=1,RSHIFT=1,LCTRL=1,RCTRL=1,LALT=1,RALT=1,UNKNOWN=1}
grab:SetScript("OnKeyDown",function(self,key)
    if modifier[key] then return end
    self:Hide()
    if key=="ESCAPE" then return end
    if key=="DELETE" or key=="BACKSPACE" then C.setKey(self.id);return end
    C.setKey(self.id,(IsAltKeyDown() and "ALT-" or "")..(IsControlKeyDown() and "CTRL-" or "")..(IsShiftKeyDown() and "SHIFT-" or "")..key)
end)
function C.capture(id)
    if locked() then C.notice("단축키는 전투가 끝난 뒤에 바꾸세요.");return end
    grab.id=id
    grabText:SetText(names[id].." 단축키로 쓸 키를 누르세요.\nDelete 지우기  ·  Esc 취소")
    grab:Show()
end
local byName={["살려줘"]="heal",["출발준비"]="ready",["준비"]="ready",["읽기"]="read",["봇읽기"]="read",["봇상태읽기"]="read"}
function C.keySlash(rest)
    local name,key=rest:match("^(.-)%s+(%S+)$")
    local id=byName[((name or rest):gsub("%s+",""))]
    if not id and byName[(rest:gsub("%s+",""))] then id,key=byName[(rest:gsub("%s+",""))],nil end
    if not id then
        local list={}
        for i,k in ipairs(order) do list[i]=names[k].." "..(C.db.keys[k] or "없음") end
        C.notice("단축키 · "..table.concat(list," / ").." · 예시 /봇 단축키 살려줘 F5")
    elseif not key then C.capture(id)
    elseif key=="해제" or key=="지우기" then C.setKey(id)
    elseif key:find("^[%w%-`=%[%]\\;',%.]+$") then C.setKey(id,key:upper())
    else C.notice("키 이름을 확인하세요. 예시 F5, CTRL-H") end
end
function C.layoutQuick()
    if locked() then owner.layout=true;return end
    owner.layout=nil
    C.syncQuick()
    applyKeys();C.prepare()
end
function C.toggleQuick()
    if locked() then C.notice("빠른 단추는 전투가 끝난 뒤에 바꾸세요.");return end
    C.db.quickBar=C.db.quickBar==false
    C.layout()
end

local events=CreateFrame("Frame")
for _,e in ipairs({"GOSSIP_SHOW","PLAYER_REGEN_DISABLED","PLAYER_REGEN_ENABLED","GROUP_ROSTER_UPDATE","UNIT_SPELLCAST_SUCCEEDED"}) do events:RegisterEvent(e) end
events:SetScript("OnEvent",function(_,e,unit,_,_,_,spell)
    if not C.db or not L.supported() then return end
    if e=="GOSSIP_SHOW" then
        if not batch then return end
        local flags=flagsOf()
        if not flags then return end
        batch.answers[#batch.answers+1]=flags
        CloseGossip()
        if batch.closed and #batch.answers>=#batch.asked then finishBatch() end
    elseif e=="UNIT_SPELLCAST_SUCCEEDED" then
        local guid=#waiting>0 and UnitGUID(unit)
        if not guid then return end
        for i=#waiting,1,-1 do
            local v=waiting[i]
            if v.guid==guid and v.spell==spell then
                table.remove(waiting,i);v.item.state="시전 확인"
                if v.kind=="heal" then C.feedback="살려줘 · "..v.name.." 치유 시전";C.feedbackAt=GetTime();C.refresh() end
            end
        end
    elseif e=="PLAYER_REGEN_DISABLED" then
        -- Runs just before the lock: buffs and food must not be asked for in a fight.
        for _,f in ipairs({C.main,C.mini}) do if f.moving then f:GetScript("OnDragStop")(f) end end
        C.syncQuick();grab:Hide()
        if not locked() then write("ready",{}) end
        plan.ready={}
    elseif e=="PLAYER_REGEN_ENABLED" then
        C.settle()
        if C.later then local v=C.later;C.later=nil;C.layout(v=="reset")
        elseif owner.layout then C.layout() elseif owner.late then applyKeys() end
        C.prepare()
    else C.prepare() end
end)
local elapsed=0
events:SetScript("OnUpdate",function(_,dt)
    if batch and GetTime()>batch.untilAt then finishBatch() end
    elapsed=elapsed+dt
    if elapsed<1 then return end
    elapsed=0
    if not C.db or not L.supported() then return end
    for i=#waiting,1,-1 do
        local v=waiting[i]
        if GetTime()>v.untilAt then
            table.remove(waiting,i)
            if v.item.state=="요청 전송" then v.item.state="확인 안 됨" end
            if v.kind=="heal" and v.item.state=="확인 안 됨" and not v.item.told then
                v.item.told=true
                C.notice("살려줘 · 치유 시전을 확인하지 못했습니다. 거리와 치유 봇의 마나를 확인하세요.","살려줘 · 시전 미확인")
            end
        end
    end
    if checkAt and GetTime()>=checkAt then checkAt=nil;readyCheck() end
    C.syncQuick();C.prepare()
end)
