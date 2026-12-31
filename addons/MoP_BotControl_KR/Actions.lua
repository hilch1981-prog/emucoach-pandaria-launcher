local _,C=...
local L=EmuCoachBotLocale81
local order,list,alias={},{},{}
C.actions,C.orderActions,C.alias=list,order,alias
C.history={}
local function define(id,caption,short,suffix,help,kind)
    local cmd=".bots "..suffix
    order[#order+1]=id
    list[id]={id=id,caption=caption,short=short,cmd=cmd,help=help,menu=kind}
    if not alias[cmd] then alias[cmd]=id;alias[".bot "..suffix]=id end
end
define("add","봇 추가","추가","addRoleBotsToGroup","게임 메뉴에서 빈자리와 역할을 직접 선택합니다.","role")
define("party","파티 관리","관리","manageparty","파티 봇의 행동을 선택하는 서버 메뉴를 엽니다.","party")
define("selected","선택 봇","선택 봇","manageselectedbot","선택한 같은 파티의 봇 한 명을 관리합니다. 이름만으로 봇을 판단하지 않습니다.","selected")
define("attack","선택 대상 공격","공격","control attack","파티장이 공격 가능한 적을 선택해야 합니다. 회복과 휴식 상태를 확인하고 한 번 요청합니다.")
define("pull","끌어오기 안내","끌기 안내","manageparty","파티 관리 메뉴를 엽니다. 끌어오기 항목이 있으면 직접 선택하세요.","party")
local follow="파티장 기준으로 파티 봇 전체에 요청합니다. 특정 봇만 따라오게 할 수는 없습니다."
local scope="파티 봇을 선택하면 그 봇에게, 대상을 지우면 파티 전체에 요청합니다. 선택 봇에서 실제 값을 확인하세요."
define("follow","따라오기 켜기","따라오기","control follow 1",follow)
define("followOff","따라오기 끄기","따르기 끔","control follow 0",follow)
define("flee","후퇴 켜기","후퇴","control flee 1",scope)
define("fleeOff","후퇴 끄기","후퇴 끔","control flee 0",scope)
define("aggro","공격 태세 켜기","선공","control aggressive 1",scope.." 먼저 공격할 수 있습니다.")
define("aggroOff","공격 태세 끄기","선공 끔","control aggressive 0",scope)
for _,s in ipairs({"add","addRoleBotsToGroup 3 1","addRoleBotsToGroup 1 1","addRoleBotsToGroup 2 1","addRoleBotsToGroup 2 5"}) do
    alias[".bot "..s]="add"
end
alias[".bot control pulling"]="pull"
for key,id in pairs({
    ["추가"]="add",["봇 추가"]="add",["관리"]="party",["파티 관리"]="party",["선택"]="selected",
    ["선택 봇"]="selected",["공격"]="attack",["따라와"]="follow",["따라오기"]="follow",
    ["따라오기 켜기"]="follow",["따라오기 끄기"]="followOff",["후퇴"]="flee",["후퇴 켜기"]="flee",
    ["후퇴 끄기"]="fleeOff",["선공"]="aggro",["선공 켜기"]="aggro",["선공 끄기"]="aggroOff"
}) do alias[key]=id end
for _,id in ipairs({"follow","flee","aggressive"}) do alias[".bot control "..id]=id=="aggressive" and "aggro" or id end

local function member(s,id)
    if not id then return end
    for _,m in ipairs(s.rows) do if m.guid==id and m.bot and not m.offline then return m end end
end
local function enemy()
    return UnitExists("target") and UnitGUID("target") and UnitCanAttack("player","target") and
        not UnitIsDeadOrGhost("target") and (UnitHealth("target") or 0)>0
end
function C.guard(id,s,dungeon,speech)
    if not L.supported() then return "판다리아 5.4.8 빌드 18414에서만 사용할 수 있습니다." end
    if not list[id] then return "지원하지 않는 요청입니다." end
    if s.block then return s.block end
    if C.edit then return "즐겨찾기 편집을 먼저 마치세요." end
    if dungeon and s.kind~="party" then return "던전 밖입니다. 파티 탭에서 상태를 확인하세요." end
    if speech and (s.n<2 or not s.leader) then return "현재 파티장만 대화로 요청할 수 있습니다." end
    if id=="add" and s.n>=5 then return "파티에 빈자리가 없습니다. 파티 관리에서 행동을 선택하세요." end
    if id=="add" or id=="party" or id=="pull" then return end
    if s.n<2 then return "파티를 먼저 구성하세요." end
    local target=UnitGUID("target")
    if id=="selected" then
        if not UnitIsPlayer("target") or not member(s,target) then return "같은 파티의 봇을 선택하세요." end
        return
    end
    if not s.leader then return "파티장만 행동을 요청할 수 있습니다." end
    if s.bots==0 then return "접속 중인 파티 봇이 없습니다. 봇을 추가하거나 파티 상태를 확인하세요." end
    if id=="attack" then
        -- Only a direct combat assist can change target mid-fight. Retain
        -- all ready checks for a new pull.
        local assist=not dungeon and not C.rest and s.combat and UnitAffectingCombat("target")
        if s.wait and not assist then return s.wait end
        if UnitIsDeadOrGhost("player") then return "사망 중에는 공격을 요청할 수 없습니다." end
        if not enemy() then return "살아 있는 적을 선택하세요." end
    elseif id~="follow" and id~="followOff" then
        if id=="aggro" and s.wait then return s.wait end
        if target and UnitIsPlayer("target") and not member(s,target) then
            return "일반 플레이어가 선택되어 있습니다. 대상을 지우거나 파티 봇을 선택하세요."
        end
    end
end
function C.range(id,s)
    if id=="selected" or id=="attack" then return UnitName("target") or "대상 없음" end
    if list[id].menu then return "메뉴 열기" end
    if id=="follow" or id=="followOff" then return "파티 전체" end
    local m=member(s,UnitGUID("target"))
    return m and m.name or "파티 전체"
end
function C.notice(msg,brief)
    C.feedback=brief or msg;C.feedbackAt=GetTime()
    if DEFAULT_CHAT_FRAME then DEFAULT_CHAT_FRAME:AddMessage("|cff7cdad1[봇 제어]|r "..msg) end
end
local current,lastSend
local samples={}
local keys={follow="follow",followOff="follow",aggro="aggressive",aggroOff="aggressive",flee="flee",fleeOff="flee"}
function C.forgetFlags(guid)
    samples[guid]=nil
    for _,item in ipairs(C.history) do
        if item.pending then item.pending[guid]=nil end
    end
end
function C.flags(m)
    local sample=m.bot and samples[m.guid]
    if sample and not m.offline and GetTime()-sample.time<=600 then return sample end
end
function C.ago(at)
    local n=math.floor(GetTime()-at)
    return n<60 and n.."초 전" or math.floor(n/60).."분 전"
end
-- What the bots themselves last reported, with its age after a minute. A sent request is not
-- a state, and OFF is never assumed for a bot that has not been read.
function C.state(id,s)
    local key=keys[id]
    local pick
    if id~="follow" then pick=member(s,UnitGUID("target")) end
    local on,off,none,old=0,0,0,nil
    for _,m in ipairs(s.rows) do
        if m.bot and not m.me and not m.offline and (not pick or m==pick) then
            local flags=C.flags(m)
            if flags and (not old or flags.time<old) then old=flags.time end
            if not flags then none=none+1 elseif flags[key] then on=on+1 else off=off+1 end
        end
    end
    local total=on+off+none
    if total==0 then return "unknown","봇 없음" end
    local age=old and GetTime()-old>=60 and "|cffaec5d1  ·  "..C.ago(old).."|r" or ""
    if on==total then return "on","켜짐"..age end
    if off==total then return "off","꺼짐"..age end
    if none<total then
        local parts={}
        if on>0 then parts[#parts+1]="켜짐 "..on end
        if off>0 then parts[#parts+1]="꺼짐 "..off end
        if none>0 then parts[#parts+1]="미확인 "..none end
        return "mixed",table.concat(parts," · ")
    end
    for _,item in ipairs(C.history) do
        if item.key==key and item.group==s.id then
            if item.state~="거절" and GetTime()-item.time<=60 then
                return "ask",(item.desired and "켜기" or "끄기").." 요청함",item.desired
            end
            break
        end
    end
    return "unknown","미확인"
end
local function recordFlags(guid,flags,ordered)
    if not guid or not ordered and guid~=UnitGUID("target") or not flags or flags.follow==nil or flags.aggressive==nil or flags.flee==nil then return end
    local s=C.snapshot()
    if not member(s,guid) or s.block then return end
    local now=GetTime()
    flags.time=now
    samples[guid]=flags
    for _,item in ipairs(C.history) do
        if item.pending and item.pending[guid] and item.group==s.id and now-item.time<=60 then
            item.pending[guid]=nil
            if flags[item.key]==item.desired then item.hits=item.hits+1 else item.misses=item.misses+1 end
            if item.misses>0 then item.state="상태 다름"
            elseif item.hits==item.total then item.state="상태 일치"
            else item.state="일치 "..item.hits.."/"..item.total end
        end
    end
end
C.recordFlags=recordFlags
local function track(item,s)
    local key=keys[item.id]
    if not key then return end
    local pick
    if key~="follow" then pick=member(s,UnitGUID("target")) end
    item.key=key;item.desired=not item.id:find("Off$")
    item.pending={};item.total=0;item.hits=0;item.misses=0
    for _,m in ipairs(s.rows) do
        if m.bot and m.guid and not m.offline and (not pick or m==pick) then
            samples[m.guid]=nil
            item.pending[m.guid]=true;item.total=item.total+1
            for _,other in ipairs(C.history) do
                if other.key==key and other.pending then other.pending[m.guid]=nil end
            end
        end
    end
end
function C.expire()
    if current and GetTime()-current.time>8 then
        -- A partial match read back meanwhile is a real answer: keep it.
        if not current.state:find("일치",1,true) then current.state="확인 안 됨" end
        current=nil
    end
end
local function finish(status)
    C.expire()
    if current then current.state=status;current=nil end
end
C.finish=function() finish("확인 안 됨") end
local match={following="follow",["stop following"]="followOff",fleeing="flee",["stop fleeing"]="fleeOff",
    aggressive="aggro",["not aggressive"]="aggroOff",attack="attack",invite="add"}
function C.reply(e,m,who,...)
    C.expire()
    if not current then return end
    local system=e=="CHAT_MSG_SYSTEM"
    if not system then
        local id=select(10,...)
        if not L.bot(id,who) or (current.id~="add" and not current.members[id]) then return end
    end
    local _,tag,name=L.response(m,system)
    if not tag then return end
    if tag=="denied" or (tag=="my group is already full" and current.id=="add") or
        (tag=="i'm in combat already" and current.id=="attack") then finish("거절")
    elseif match[tag]==current.id and (tag~="attack" or name==current.target) then finish("응답 확인") end
end
function L.onMenu(kind,summary,legacy,bot,flags)
    -- One of several answers to the read-all key: Quick.lua sorts those by order.
    if C.batching and C.batching() then return end
    if C.peekGuid then
        -- Close only the menu opened by our own question.
        C.closeMenu=kind=="selected" and bot==C.peekGuid or nil
        C.peekGuid=nil;C.missed=0
    end
    if current and list[current.id].menu==kind then finish("응답 확인") end
    if kind=="selected" then recordFlags(bot,flags) end
    if legacy then C.notice("이전 봇 대화 사용 중 · "..table.concat(summary," / ")) end
    C.refresh()
end
function C.checkAttack()
    if not current or current.id~="attack" then return end
    C.expire()
    if not current or not current.enemy then return end
    for unit,guid in pairs(current.watch) do
        if UnitGUID(unit)==guid and UnitGUID(unit.."target")==current.enemy then
            finish("대상 일치");return
        end
    end
end
function C.send(id,dungeon,speech)
    local s=C.snapshot()
    local a=list[id]
    local reason=C.guard(id,s,dungeon,speech)
    local now=GetTime()
    C.peekGuid=nil;C.closeMenu=nil;C.peekAt=nil
    if not reason and lastSend and now-lastSend<.5 then reason="직전 요청과 너무 가깝습니다. 잠시 후 다시 누르세요." end
    if reason then C.notice(reason);C.refresh(s);return end
    lastSend=now
    local ok=pcall(SendChatMessage,a.cmd,"SAY")
    if not ok then C.notice("요청을 전송하지 못했습니다. 자동 재시도하지 않습니다.");C.refresh(s);return end
    finish("확인 안 됨")
    local people={}
    for _,m in ipairs(s.rows) do if m.guid and m.bot then people[m.guid]=true end end
    current={id=id,caption=a.caption,stamp=date("%H:%M:%S"),time=now,scope=C.range(id,s),
        target=UnitName("target"),members=people,group=s.id,state="요청 전송"}
    track(current,s)
    if id=="attack" then
        current.enemy=UnitGUID("target")
        current.watch={}
        for _,m in ipairs(s.rows) do
            if m.bot and not m.offline and m.guid then current.watch[m.unit]=m.guid end
        end
    end
    table.insert(C.history,1,current)
    if #C.history>12 then table.remove(C.history) end
    C.feedback=id=="pull" and "파티 관리에서 끌어오기를 직접 선택하세요." or
        (a.caption.." · 요청 전송".."")
    C.feedbackAt=now
    if keys[id] then C.askSoon(true) end
    C.refresh(s)
    return true
end
-- Ask the bot the player has just picked for its settings: the same request as
-- the 선택 봇 button, never repeated on a timer and never during combat.
function C.stopPeek() C.peekGuid=nil;C.closeMenu=nil;C.peekAt=nil end
function C.askSoon(force)
    -- The one-press keys change the target for a moment.
    if not force and C.quiet and C.quiet() then return end
    C.peekAt=GetTime()+(force and 1.2 or .4);C.peekForce=force
end
function C.peek()
    local now=GetTime()
    if C.peekGuid then
        if now-C.peekTime<=3 then return end
        C.peekGuid=nil;C.missed=(C.missed or 0)+1
        if C.missed>1 then C.peekOff=true end
    end
    if not C.peekAt or now<C.peekAt or C.batching and C.batching() then return end
    local force=C.peekForce
    C.peekAt=nil;C.peekForce=nil
    if C.peekOff or C.db.autoRead==false or L.legacy() or not (C.main:IsShown() or C.mini:IsShown()) or
        UnitAffectingCombat("player") or UnitExists("npc") or C.menuOpen() or GossipFrame and GossipFrame:IsShown() then return end
    local s=C.snapshot()
    local guid=UnitGUID("target")
    if C.guard("selected",s) then return end
    local sample=samples[guid]
    if sample and not force and now-sample.time<60 then return end
    C.peekGuid,C.peekTime=guid,now
    if not pcall(SendChatMessage,list.selected.cmd,"SAY") then C.peekGuid=nil end
end
function C.invalidate(s)
    for guid in pairs(samples) do if not member(s,guid) then samples[guid]=nil end end
    for _,item in ipairs(C.history) do if item.group~=s.id then item.pending=nil end end
    if current and current.group~=s.id then finish("확인 안 됨");L.reset() end
end
function C.linked()
    local bridge=BotChatKRBridge81
    return bridge and bridge.revision==1 and type(bridge.enabled)=="function" and bridge.enabled()
end
local routes={PARTY="home",PARTY_LEADER="home",INSTANCE_CHAT="inst",INSTANCE_CHAT_LEADER="inst",RAID="raid",RAID_LEADER="raid"}
local guidance={
    guide="역할별 지시와 주문은 파티 관리에서 직접 확인하세요.",
    help="/봇 파티 · /봇 던전 · 쉬자 · 엠탐 · 가자 · 공격 · 따라와 · 후퇴 · 선공 꺼",
    mark="징표와 차단 순서는 파티에서 정하세요. 파티 봇의 대상 지정은 선택 봇 메뉴에서 확인하세요.",
    progress="처치와 던전 완료 여부는 게임의 진행 상황에서 확인하세요. 다음 전투는 직접 요청합니다.",
    noTarget="치유 대상 고정은 서버 메뉴에서 미구현으로 표시됩니다.",
    noToggle="주문 자동 사용 전환은 지원하지 않습니다. 봇의 현재 상태는 바꾸지 않았습니다.",
    roleOnly="역할별 요청은 아직 만들지 않았습니다. 파티 전체에 요청하지 않았습니다. 한 명이면 그 봇을 선택하고 요청하세요.",
    dispel="효과와 대상을 확인하고 직접 해제하세요. 봇에게 해제 주문을 요청하지 않았습니다.",
    interrupt="현재 대상의 시전을 보고 직접 차단하세요. 봇과의 자동 차단 순서는 지원하지 않습니다.",
    crowd="군중 제어 대상을 정하려면 파티 봇을 선택하고 선택 봇 메뉴를 확인하세요.",
    utility="대화로는 직업 기술을 요청하지 않습니다. 버프와 음식은 빠른 단추의 출발 준비를 누르세요.",
    unclear="명확한 행동을 지정하세요. 적 선택 후 ‘공격’이라고 입력하면 바로 요청합니다."
}
local function resources(s)
    local items={}
    for _,m in ipairs(s.rows) do
        if m.me or m.role=="HEALER" then
            local value=m.reason~="" and m.reason or (m.mana and "마나 "..C.percent(m.mp) or "마나 미사용")
            items[#items+1]=m.name.." "..value
        end
    end
    return table.concat(items," · ")
end
local function casualties(s)
    local dead={}
    for _,m in ipairs(s.rows) do if m.dead then dead[#dead+1]=m.name end end
    if #dead==s.n then return "파티 전원 사망 · 부활 후 재정비하세요." end
    return #dead>0 and ("사망 확인 · "..table.concat(dead,", ")) or "확인된 사망자 없음"
end
function C.speech(key,source,guid)
    if not C.db or not C.linked() or not L.supported() or not routes[source] or not guid or guid~=UnitGUID("player") then return end
    local s=C.snapshot()
    if s.n<2 or s.overlap then return end
    if s.raid or s.kind=="raid" then
        if key=="status" or key=="resources" or key=="roster" then C.notice(C.status(s),C.brief(s)) end
        return
    end
    if s.block or routes[source]~=(s.inst and "inst" or "home") then return end
    if key=="status" then C.notice(C.status(s),C.brief(s));return end
    if key=="resources" then C.notice(resources(s).." · "..C.status(s),"자원 확인 · "..C.brief(s));return end
    if key=="roster" then C.notice(casualties(s).." · 파티원과의 거리는 직접 확인하세요.");return end
    if key=="food" then
        local mage=s.mage=="봇" and "마법사 봇이 있습니다." or s.mage and "마법사 파티원이 있습니다." or "활동 가능한 마법사가 없습니다."
        C.notice(mage..(UnitAffectingCombat("player") and " 전투 후에 확인하세요." or s.mage=="봇" and " 빠른 단추의 출발 준비를 누르세요." or " 식탁과 거래는 직접 확인하세요."))
        return
    end
    if key=="rest" or key=="mana" or key=="resume" then C.pause(key,s);return end
    if key=="noStop" then
        C.pause("rest",s);C.notice("서버의 이동이나 진행 중인 행동은 강제로 중지할 수 없습니다.");return
    end
    if key=="revive" then C.notice(casualties(s).." · 부활 제안과 수락은 직접 확인하세요.");return end
    if key=="healing" then C.notice("내 치유는 빠른 단추의 살려줘나 단축키를 누르세요. "..C.status(s),"살려줘 단추 · "..C.brief(s));return end
    if guidance[key] then C.notice(guidance[key]);return end
    local a=list[key]
    if not a then return end
    -- B.party only passes whole phrases typed by this player, so a request
    -- goes out at once. C.send repeats every check used by the buttons.
    if C.send(key,false,true) then C.notice("파티 대화 · "..a.caption.." · "..C.range(key,s)) end
end
