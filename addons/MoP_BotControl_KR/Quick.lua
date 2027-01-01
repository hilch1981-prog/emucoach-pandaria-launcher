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
-- 구조 줄은 켜고 끌 수 있다. 높이는 전투 밖에서만 바뀐다.
local function aiding() return C.db and C.db.aidBar~=false end
function C.quickRow() return wanted() and (aiding() and 58 or 32) or 0 end
-- 반짝임은 보안 단추의 자식이 아닌 보통 프레임이다. 전투 중에는 이것의 투명도만 바꾼다.
local glows={}
for i=1,4 do
    local g=CreateFrame("Frame",nil,UIParent)
    g:SetSize(79,24);g:SetFrameStrata("DIALOG");g:EnableMouse(false);g:SetAlpha(0)
    local t=g:CreateTexture(nil,"OVERLAY");t:SetAllPoints(g);t:SetTexture(1,.45,.25,.55)
    g:Hide();glows[i]=g
end
local function placeGlows()
    for i,g in ipairs(glows) do
        if bar:IsShown() and aiding() then
            g:SetScale(bar.size or 1);g:SetFrameLevel((bar.level or 20)+10)
            g:ClearAllPoints();g:SetPoint("BOTTOMLEFT",UIParent,"BOTTOMLEFT",bar.x+(i-1)*81.67,bar.y)
            g:Show()
        else g:Hide() end
    end
end
function C.quickOn(host) return bar:IsShown() and bar.host==host end
function C.syncQuick()
    if not C.db then return end
    local host=C.main:IsShown() and C.main or C.mini:IsShown() and C.mini or nil
    if not locked() then
        local left,bottom
        if wanted() and host then left,bottom=host:GetLeft(),host:GetBottom() end
        if left and bottom then
            local x,y,scale,level=left+8,bottom+6,host:GetScale(),host:GetFrameLevel()+20
            local high=aiding() and 50 or 24
            if bar.host~=host or bar.x~=x or bar.y~=y or bar.size~=scale or bar.high~=high then
                bar.host,bar.x,bar.y,bar.size,bar.high,bar.level=host,x,y,scale,high,level
                bar:SetHeight(high)
                bar:SetScale(scale);bar:SetFrameLevel(level)
                bar:ClearAllPoints();bar:SetPoint("BOTTOMLEFT",UIParent,"BOTTOMLEFT",x,y)
            end
            bar:Show()
        else bar:Hide();bar.host=nil end
        placeGlows()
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
-- 구조 단추 네 개. 파티 번호가 아니라 봇 이름으로 고른다. 먼저 대상을 비우므로 그 봇을 못 찾으면
-- 대상이 없는 채로 요청이 나가고, 대상이 없는 요청은 이 서버에서 시전되지 않는다.
local aidOrder={"aid1","aid2","aid3","aid4"}
for i,id in ipairs(aidOrder) do
    local b=secure("MoPBotQuick81"..id,bar)
    buttons[id]=b;names[id]="구조"
    b:SetSize(79,24);b:SetPoint("TOPLEFT",(i-1)*81.67,-26)
    b:RegisterForClicks("LeftButtonUp")
    C.ui.skin(b,{.07,.21,.13},{.33,.72,.43},10)
    local shine=b:CreateTexture(nil,"HIGHLIGHT")
    shine:SetPoint("TOPLEFT",3,-3);shine:SetPoint("BOTTOMRIGHT",-3,3);shine:SetTexture(1,.8,.4,.16)
    b.label=b:CreateFontString(nil,"OVERLAY","GameFontHighlightSmall")
    b.label:SetPoint("CENTER",0,0);b.label:SetSize(74,20)
    b:SetScript("OnEnter",function(self)
        GameTooltip:SetOwner(self,"ANCHOR_RIGHT")
        GameTooltip:AddLine("구조  ·  "..(plan[id] and plan[id].name or "봇 없음"),1,.85,.5,true)
        GameTooltip:AddLine("치유 봇에게 이 봇을 치유하라고 요청하고 원래 대상으로 돌아옵니다. 생명력이 낮으면 반짝입니다.",.86,.92,.96,true)
        if why[id] then GameTooltip:AddLine(why[id],1,.63,.4,true)
        elseif plan[id] and plan[id].text then GameTooltip:AddLine(plan[id].text,.55,.9,.8,true) end
        GameTooltip:Show()
    end)
    b:SetScript("OnLeave",function() GameTooltip:Hide() end)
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
    local common=not L.supported() and "빌드 18414에서만 쓸 수 있습니다." or (s.raid or s.kind=="raid") and "공격대에서는 이 단추를 쓸 수 없습니다. 공격, 후퇴 같은 지시는 됩니다." or
        s.block or s.n<2 and "파티를 먼저 구성하세요." or
        not s.leader and "파티장만 요청할 수 있습니다." or s.bots==0 and "접속 중인 파티 봇이 없습니다." or nil
    for _,id in ipairs(order) do why[id]=common;plan[id]={} end
    for _,id in ipairs(aidOrder) do why[id]=common;plan[id]={} end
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
        for i,id in ipairs(aidOrder) do
            local m
            for _,r in ipairs(s.rows) do if r.unit=="party"..i then m=r end end
            plan[id]={};why[id]=nil
            if m and m.bot and not m.me and m.guid and safe(m.name) then
                plan[id].name=m.name;plan[id].target=m.guid
                if #list==0 then why[id]=why.heal
                else
                    lines[id]={"/cleartarget","/targetexact "..m.name}
                    for k=1,math.min(2,#list) do
                        lines[id][#lines[id]+1]=cast(list[k].m,list[k].spell)
                        plan[id][k]={guid=list[k].m.guid,name=list[k].m.name,spell=list[k].spell}
                    end
                    plan[id].text="치유 요청  "..table.concat(who,", ")
                end
            end
        end
        plan.heal.text=#who>0 and "치유 요청  "..table.concat(who,", ")
        local asked,busy={},{}
        -- Measured on this server: a bot given two spells at once casts only the last one.
        local function add(m,spell,label)
            if busy[m.guid] then return end
            busy[m.guid]=true
            if #lines.ready==0 then lines.ready[1]="/stopmacro [combat]";lines.ready[2]="/target player" end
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
    for _,id in ipairs(aidOrder) do
        local b=buttons[id]
        write(id,lines[id] or {})
        b.label:SetText(plan[id].name or "");b.label:SetAlpha(why[id] and .45 or 1)
        if aiding() and plan[id].name then b:Show() else b:Hide() end
    end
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
    if b.vague then
        C.lostAt=GetTime()
        local left=C.waitLeft()
        C.notice("앞서 물은 답이 늦게 올 수 있어 이번 답은 기록하지 않았습니다. "..left.."초 뒤에 다시 누르세요.","상태 읽기 · "..left.."초 뒤에 다시")
        C.refresh();return
    end
    if #b.answers<n then C.lostAt=GetTime() end
    if #b.answers<n or n==0 then
        local left=C.waitLeft()
        C.notice(("봇 %d명 중 %d명만 답했습니다. 누구의 답인지 알 수 없어 기록하지 않았습니다. %d초 뒤에 다시 누르세요."):format(n,#b.answers,left),"상태 읽기 · "..left.."초 뒤에 다시")
        C.refresh();return
    end
    for i,guid in ipairs(b.asked) do C.recordFlags(guid,b.answers[i],true,b.turn) end
    -- 묻고 나서 바꾼 설정의 답은 버려진다. 그래서 답이 아니라 지금 아는 값으로 적는다.
    local on,asked,once={follow=0,flee=0,aggressive=0},{},{}
    n=0
    for i,guid in ipairs(b.asked) do
        if not once[guid] then
            once[guid]=true;n=n+1
            for k in pairs(on) do
                local v=C.known(guid,k) or {v=b.answers[i][k],seen=true}
                if v.v then on[k]=on[k]+1 end
                if not v.seen then asked[k]=true end
            end
        end
    end
    local function part(label,k)
        return label.." "..(on[k]==n and "모두 켜짐" or on[k]==0 and "모두 꺼짐" or on[k].."명 켜짐")..(asked[k] and "(요청함)" or "")
    end
    local line=part("따라오기","follow").." · "..part("후퇴","flee").." · "..part("선공","aggressive")
    C.notice("봇 "..n.."명 확인 · "..line,line)
    C.refresh()
end
local waiting={}
local hold={}
local checkAt,foodAsked
local press={}
-- 같은 사람을 살리라고 다시 누르면 앞 요청은 더 기다리지 않는다.
local function again(target)
    for k=#waiting,1,-1 do
        local v=waiting[k]
        if v.aid==target then table.remove(waiting,k);if v.item.state=="요청 전송" then v.item.state="확인 안 됨";v.item.told=true end end
    end
end
function press.read()
    C.stopPeek()
    -- 매크로는 멈출 수 없으므로 아직 답을 기다리는 중이면 같은 읽기에 이어 붙인다. 차례는 먼저 물은 때의 것이다.
    if batch then batch.closed=nil;batch.untilAt=GetTime()+3;return end
    -- 먼저 물은 선택 봇의 답이 앞에 온다. 그 수만큼은 이 읽기의 답으로 세지 않는다.
    batch={asked={},answers={},untilAt=GetTime()+3,turn=C.turn(),skip=#C.asked(),vague=C.unsure() or C.backing()}
end
hooksecurefunc("SendChatMessage",function(cmd,channel)
    if not batch or not C.isAsk(cmd) then return end
    -- 읽는 도중에 다른 곳에서 또 물었으면 답이 섞이므로 이번 읽기는 기록하지 않는다.
    if batch.closed then batch.vague=true else batch.asked[#batch.asked+1]=UnitGUID("target") or "?" end
end)
local function note(id,scope)
    local item={id="quick",caption=names[id],stamp=date("%H:%M:%S"),time=GetTime(),scope=scope,state="요청 전송",group=C.group}
    table.insert(C.history,1,item)
    if #C.history>12 then table.remove(C.history) end
    return item
end
-- 요청과 누른 순간의 사실을 봇 대화에 넘긴다. 말할지는 그쪽이 확인한 뒤에 정한다.
local function tellChat(p,target,hp)
    local bridge=BotChatKRBridge81
    if not target or type(bridge)~="table" or type(bridge.aidRequested)~="function" then return end
    local casters={}
    for i,v in ipairs(p) do casters[i]={guid=v.guid,spell=v.spell} end
    bridge.aidRequested({target=target,hp=hp,casters=casters})
end
local function percentOf(unit)
    local full=UnitHealthMax(unit)
    return full and full>0 and math.floor(UnitHealth(unit)*100/full) or nil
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
        if why[kind] then C.notice(names[kind].." · "..why[kind]);C.refresh();return end
        local p=plan[kind] or {}
        if #p>0 then
            local who,item={},nil
            local me=kind=="heal" and UnitGUID("player") or nil
            if me then again(me) end
            for i,v in ipairs(p) do who[i]=(v.label and v.label.." " or "")..v.name end
            item=note(kind,p[1].name..(#p>1 and " 외 "..(#p-1) or ""))
            for _,v in ipairs(p) do
                hold[v.guid]=GetTime()+6
                waiting[#waiting+1]={guid=v.guid,spell=v.spell,name=v.name,label=v.label,item=item,kind=kind,aid=me,untilAt=GetTime()+6}
            end
            if kind=="heal" then tellChat(p,UnitGUID("player"),percentOf("player")) end
            C.feedback=names[kind].." · "..table.concat(who,", ").." 요청";C.feedbackAt=GetTime()
        end
        if kind=="ready" then foodAsked=p.foodNow and p.food;checkAt=GetTime()+(#p>0 and 5 or 0) end
        C.refresh()
    end)
end
for i,id in ipairs(aidOrder) do
    local before,hp
    buttons[id]:SetScript("PreClick",function()
        quiet=GetTime()+1
        C.finish()
        before=UnitGUID("target")
        -- 전투 중 파티 순서가 바뀌었을 수 있으니 이름이 아니라 GUID로 찾는다.
        hp=nil
        for k=1,4 do if plan[id].target and UnitGUID("party"..k)==plan[id].target then hp=percentOf("party"..k) end end
    end)
    buttons[id]:SetScript("PostClick",function()
        local p=plan[id]
        if UnitGUID("target")~=before and not C.returnTold then
            C.returnTold=true;C.notice("구조 뒤 원래 대상으로 돌아오지 못했습니다. 대상을 확인하세요.")
        end
        if why[id] or not p.target then C.notice("구조 · "..(why[id] or "이 자리에 봇이 없습니다."));return end
        if not hp then C.notice("구조 · "..p.name.." 님이 파티에 없습니다.");return end
        again(p.target)
        local item=note(id,p.name)
        for _,v in ipairs(p) do
            hold[v.guid]=GetTime()+6
            waiting[#waiting+1]={guid=v.guid,spell=v.spell,name=v.name,item=item,kind="aid",aid=p.target,untilAt=GetTime()+6}
        end
        C.feedback="구조 · "..p.name.." 치유 요청";C.feedbackAt=GetTime()
        tellChat(p,p.target,hp)
        C.refresh()
    end)
end
-- 봇 생명력이 낮고 치유 봇이 살아 있을 때만 반짝인다.
local lit={}
local function glowStep()
    local t=GetTime()
    for i,g in ipairs(glows) do
        local p=plan["aid"..i]
        local unit
        for k=1,4 do if p and p.target and UnitGUID("party"..k)==p.target then unit="party"..k end end
        local on=false
        if unit and p[1] and bar:IsShown() and aiding() and UnitAffectingCombat("player") and not UnitIsDeadOrGhost(unit) then
            local hp=percentOf(unit) or 100
            local healer
            for _,v in ipairs(p) do
                for k=1,4 do if UnitGUID("party"..k)==v.guid and UnitIsConnected("party"..k) and not UnitIsDeadOrGhost("party"..k) then healer=true end end
            end
            if hp>=50 then lit[i]=nil elseif hp<35 and not lit[i] then lit[i]=t end
            on=healer and lit[i] and t-lit[i]<10
        else lit[i]=nil end
        g:SetAlpha(on and .35+.65*math.abs(math.sin(t*5)) or 0)
    end
end
-- 봇이 스스로 쓰지 않는 두 주문만 대신 요청한다. 대상이 없으면 시전되지 않으므로 그때는 요청하지 않는다.
local auto={PALADIN={498,26,"hp",40,"신의 가호"},SHAMAN={16190,56,"mp",45,"마나 해일 토템"}}
local done={}
local function autoStep()
    -- 나만 잠깐 전투에서 빠진 것은 새 전투가 아니다. 파티 모두 전투가 끝나야 다시 요청할 수 있다.
    local fighting=UnitAffectingCombat("player")
    for k=1,4 do fighting=fighting or UnitExists("party"..k) and UnitAffectingCombat("party"..k) end
    if not fighting then done={};return end
    if not UnitAffectingCombat("player") or C.db.autoAid==false or UnitIsDeadOrGhost("player") or not UnitExists("target") or not UnitGUID("target") or GetTime()<quiet then return end
    local s=C.snapshot()
    -- 결과를 확인할 수 있는 파티에서만 스스로 요청한다. 공격대에서는 직접 누른 것만 보낸다.
    if IsInRaid() or s.block or not s.leader or s.n<2 then return end
    for _,m in ipairs(s.rows) do if not m.me and (not m.bot or m.missing or not m.guid) then return end end
    for _,m in ipairs(s.rows) do
        local a=not m.me and m.role=="HEALER" and auto[m.token]
        local value=a and m[a[3]]
        if value and value<a[4] and (m.level or 0)>=a[2] and active(s,m) and not m.dead and m.combat and UnitIsVisible(m.unit)
            and not done[m.guid] and GetTime()>=(hold[m.guid] or 0) then
            local name=GetSpellInfo(a[1])
            if name and not UnitAura(m.unit,name) then
                done[m.guid]=true
                if pcall(SendChatMessage,".bots control botcast "..m.name.." "..a[1],"SAY") then
                    local item=note("auto",m.name.." "..a[5]..(m.inferred and " (고른 역할)" or ""))
                    waiting[#waiting+1]={guid=m.guid,spell=a[1],name=m.name,item=item,kind="auto",untilAt=GetTime()+6}
                end
                return
            end
        end
    end
end
names.auto="자동 요청"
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
local applyKeys
-- 후퇴가 켜져 있으면 빠른 단추의 마지막 칸에도 적는다. 글자만 바꾸므로 전투 중에도 된다.
function C.markRetreat(s)
    local on=C.fleeing(s)>0
    if on==(C.retreat or false) then return end
    C.retreat=on
    local b=buttons.read
    if b and b.label then
        local key=C.db and C.db.keys.read
        b.label:SetText((on and "|cffee8a80후퇴 켜짐|r" or "봇 읽기")..(key and "  |cffffd682"..key.."|r" or ""))
    end
end
function applyKeys()
    if locked() then owner.late=true;return end
    owner.late=nil
    ClearOverrideBindings(owner)
    for id,key in pairs(C.db.keys) do
        if buttons[id] and type(key)=="string" and key~="" then SetOverrideBindingClick(owner,false,key,"MoPBotQuick81"..id,"LeftButton") end
    end
    for _,id in ipairs(order) do
        local key=C.db.keys[id]
        buttons[id].label:SetText((id=="read" and (C.retreat and "|cffee8a80후퇴 켜짐|r" or "봇 읽기") or names[id])..(key and "  |cffffd682"..key.."|r" or ""))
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
function C.toggleAid()
    if locked() then C.notice("구조 단추는 전투가 끝난 뒤에 바꾸세요.");return end
    C.db.aidBar=C.db.aidBar==false
    C.layout()
end
function C.toggleAuto() C.db.autoAid=C.db.autoAid==false end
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
        -- 뒤로 가기의 답으로 볼 수 있는 메뉴가 왔을 때만 기다림을 끝낸다.
        if not batch then if flagsOf() and not C.backMixed and #C.asked()==0 and (not C.backBot or C.backBot==UnitGUID("target")) then C.backAt=nil end;return end
        local flags=flagsOf()
        if not flags then return end
        if batch.skip>0 then batch.skip=batch.skip-1;table.remove(C.asked(),1);CloseGossip();return end
        batch.answers[#batch.answers+1]=flags
        CloseGossip()
        if batch.closed and #batch.answers>=#batch.asked then finishBatch() end
    elseif e=="UNIT_SPELLCAST_SUCCEEDED" then
        local guid=#waiting>0 and UnitGUID(unit)
        if not guid then return end
        -- 시전 한 번은 가장 먼저 한 요청 하나에만 센다. 시전만으로는 누구에게 쓴 것인지 모른다.
        local hit,others
        for i,v in ipairs(waiting) do
            if v.guid==guid and v.spell==spell and GetTime()<=v.untilAt then
                if not hit then hit=i elseif v.item~=waiting[hit].item then others=true end
            end
        end
        if hit then
            local v=table.remove(waiting,hit)
            do
                v.item.state=others and "시전 확인 · 대상 모름" or "시전 확인"
                if v.kind=="heal" or v.kind=="aid" then C.feedback=(v.kind=="aid" and "구조 · " or "살려줘 · ")..v.name.." 치유 시전";C.feedbackAt=GetTime();C.refresh() end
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
local blink=0
events:SetScript("OnUpdate",function(_,dt)
    blink=blink+dt
    if blink>=.05 then blink=0;if C.db then glowStep() end end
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
    C.syncQuick();C.prepare();autoStep()
end)
