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
    ["후퇴 끄기"]="fleeOff",["후퇴 꺼"]="fleeOff",["후퇴 켜"]="flee",["따라오기 켜"]="follow",["따라오기 꺼"]="followOff",
    ["선공 켜"]="aggro",["선공 꺼"]="aggroOff",["선공"]="aggro",["선공 켜기"]="aggro",["선공 끄기"]="aggroOff"
}) do alias[key]=id end
for _,id in ipairs({"follow","flee","aggressive"}) do alias[".bot control "..id]=id=="aggressive" and "aggro" or id end

local function member(s,id)
    if not id then return end
    for _,m in ipairs(s.rows) do if m.guid==id and m.bot and not m.offline then return m end end
end
-- 내가 싸우는 중이거나 이미 싸우고 있는 적이면 새 전투가 아니다.
local function engaged() return UnitAffectingCombat("player") or UnitExists("target") and UnitAffectingCombat("target") end
local function enemy()
    return UnitExists("target") and UnitGUID("target") and UnitCanAttack("player","target") and
        not UnitIsDeadOrGhost("target") and (UnitHealth("target") or 0)>0
end
function C.guard(id,s,dungeon,speech)
    if not L.supported() then return "판다리아 5.4.8 빌드 18414에서만 사용할 수 있습니다." end
    if not list[id] then return "지원하지 않는 요청입니다." end
    -- 막힌 곳에서도 후퇴와 선공을 끄는 요청은 보낼 수 있어야 한다.
    if s.block and not (s.soft and (id=="fleeOff" or id=="aggroOff" or id=="followOff")) then return s.block end
    if C.edit then return "즐겨찾기 편집을 먼저 마치세요." end
    if dungeon and s.kind~="party" then return "던전 밖입니다. 파티 탭에서 상태를 확인하세요." end
    if speech and (s.n<2 or not s.leader) then return "현재 "..(s.raid and "공격대장" or "파티장").."만 대화로 요청할 수 있습니다." end
    if id=="add" and s.n>=5 then return "파티에 빈자리가 없습니다. 파티 관리에서 행동을 선택하세요." end
    if id=="add" or id=="party" or id=="pull" then return end
    if s.n<2 then return "파티를 먼저 구성하세요." end
    local target=UnitGUID("target")
    if id=="selected" then
        if not UnitIsPlayer("target") or not member(s,target) then return "같은 파티의 봇을 선택하세요." end
        return
    end
    if not s.leader then return (s.raid and "공격대장" or "파티장").."만 행동을 요청할 수 있습니다." end
    if s.bots==0 then return "접속 중인 파티 봇이 없습니다. 봇을 추가하거나 파티 상태를 확인하세요." end
    if id=="attack" then
        -- 새로 시작하는 전투에서만 회복 상태를 본다. 싸우는 중에는 막지 않는다.
        -- 휴식은 공격 요청이 풀어 주므로 이유가 되지 않는다.
        if s.hold and not engaged() then return s.hold end
        if UnitIsDeadOrGhost("player") then return "사망 중에는 공격을 요청할 수 없습니다." end
        if not enemy() then return "살아 있는 적을 선택하세요." end
    elseif id~="follow" and id~="followOff" then
        if id=="aggro" then
            if C.rest then return "휴식 중입니다. 먼저 ‘가자’로 휴식을 푸세요." end
            if s.hold and not engaged() then return s.hold end
        end
        -- 나를 선택한 것은 아무도 고르지 않은 것과 같다. 서버도 봇 모두에게 적용한다.
        if target and UnitIsPlayer("target") and not UnitIsUnit("target","player") and not member(s,target) then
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
local current,lastSend,lastId
-- 봇마다 마지막으로 알게 된 값. seen은 봇이 직접 알려 준 값이고, 아니면 내가 보낸 마지막 요청이다.
-- 공격대로 바뀌어도 남는다. 서버는 이 요청에 답하지 않으므로 요청을 확인으로 적지 않는다.
local known={}
-- 요청과 확인에 차례를 매긴다. 먼저 물은 답이 나중 요청을 덮어쓰지 못하게 한다.
local turn=0
function C.turn() return turn end
local keys={follow="follow",followOff="follow",aggro="aggressive",aggroOff="aggressive",flee="flee",fleeOff="flee"}
function C.forgetFlags(guid,key)
    if not key then known[guid]=nil elseif known[guid] then known[guid][key]=nil end
    for _,item in ipairs(C.history) do
        if item.pending and (not key or item.key==key) then item.pending[guid]=nil end
    end
end
-- 아직 답을 받지 못한 선택 봇 질문. 지시를 새로 보내도 답은 오므로 지우지 않는다.
local asks={}
function C.asked()
    -- 답이 오지 않은 질문은 지우되, 늦게 올 수도 있으므로 그때부터 10초 동안은 기록하지 않는다.
    while asks[1] and GetTime()-asks[1].at>10 do C.lostAt=math.max(C.lostAt or 0,table.remove(asks,1).at+10) end
    return asks
end
-- 단추, /봇, 자동 질문, 직접 친 매크로가 모두 여기를 지난다. 전체 읽기의 질문은 Quick.lua가 센다.
hooksecurefunc("SendChatMessage",function(cmd)
    if not C.isAsk(cmd) or C.batching and C.batching() then return end
    local guid=UnitGUID("target") or "?"
    local list=C.asked()
    -- 메뉴 뒤로 가기의 답도 아직 오지 않았다. 둘을 가를 수 없으므로 시간이 지날 때까지 기다린다.
    if C.backing() then C.backMixed=true;C.lostAt=GetTime() end
    -- 다른 봇의 답이 아직 오지 않았다. 어느 답이 누구의 것인지 모르므로 둘 다 기록하지 않는다.
    for _,a in ipairs(list) do if a.guid~=guid then C.lostAt=GetTime() end end
    list[#list+1]={turn=turn,at=GetTime(),guid=guid}
end)
function C.isAsk(cmd) return type(cmd)=="string" and cmd:lower():match("^%s*[%.!]bots%s+manageselectedbot")~=nil end
-- 받은 답의 주인이 지금 대상이 아니면 그 질문만 지우고 참을 돌려준다. 제대로 받은 답은 L.onMenu가 이미 지웠다.
function C.strayAnswer()
    -- 뒤로 가기를 누른 뒤 다른 봇을 골랐거나 다른 질문과 겹쳤으면 이 메뉴의 주인을 모른다.
    if C.backing() and (C.backMixed or C.backBot and C.backBot~=UnitGUID("target")) then
        C.peekGuid=nil;C.closeMenu=nil;L.reset()
        return true
    end
    local a=C.asked()[1]
    if not a or a.guid==(UnitGUID("target") or "?") then return end
    table.remove(asks,1);C.peekGuid=nil;C.closeMenu=nil
    L.reset()
    return true
end
-- 선택 봇 메뉴로 뒤로 가기를 누르고 그 답을 기다리는 중인가.
function C.backing() return C.backAt and GetTime()-C.backAt<8 or false end
-- 지금 이 봇에게 물어도 답의 주인이 분명한가.
function C.asking(guid)
    if C.unsure() or C.backing() then return true end
    for _,a in ipairs(C.asked()) do if a.guid~=guid then return true end end
end
-- 전체 읽기의 답이 덜 왔다. 늦은 답이 누구의 것인지 모르므로 10초 동안은 답을 기록하지 않는다.
function C.unsure() C.asked();return C.lostAt and GetTime()-C.lostAt<10 end
-- 더 묻지 않으면 늦어도 몇 초 뒤에 다시 기록할 수 있는가. 답이 오지 않은 질문은 10초를 기다리고, 그때부터 10초를 더 비워 둔다.
function C.waitLeft()
    local free=C.unsure() and C.lostAt+10 or 0
    for _,a in ipairs(asks) do free=math.max(free,a.at+20) end
    if C.backing() then free=math.max(free,C.backAt+8) end
    return math.max(1,math.ceil(free-GetTime()))
end
function C.flags(m)
    local k=m.bot and not m.offline and known[m.guid]
    if not k then return end
    local out={}
    for _,key in ipairs({"follow","flee","aggressive"}) do
        local v=k[key]
        if not v or not v.seen then return end
        out[key]=v.v;out.time=math.min(out.time or v.at,v.at)
    end
    return out
end
function C.ago(at)
    local n=math.floor(GetTime()-at)
    return n<60 and n.."초 전" or math.floor(n/60).."분 전"
end
local function note(guid,key,v,seen)
    local k=known[guid] or {}
    known[guid]=k
    turn=turn+1
    k[key]={v=v,at=GetTime(),seen=seen,turn=turn}
    return k[key]
end
function C.known(guid,key) return known[guid] and known[guid][key] end
-- 후퇴가 켜져 있다고 아는 봇의 수. 모르는 봇은 세지 않지만 꺼졌다고 보지도 않는다.
function C.fleeing(s)
    local n,sure=0,true
    for _,m in ipairs(s.rows) do
        local k=m.bot and not m.me and not m.offline and m.guid and C.known(m.guid,"flee")
        if k and k.v then n=n+1;sure=sure and k.seen end
    end
    return n,sure
end
-- 켜짐, 꺼짐, 모름. 봇이 알려 준 값은 확인됨, 그 뒤에 보낸 요청은 요청함으로 적는다.
function C.state(id,s)
    local key=keys[id]
    local pick
    if id~="follow" then pick=member(s,UnitGUID("target")) end
    local on,off,none,asked,seen,old=0,0,0,false,0,nil
    for _,m in ipairs(s.rows) do
        if m.bot and not m.me and not m.offline and (not pick or m==pick) then
            local k=m.guid and C.known(m.guid,key)
            if not k then none=none+1
            else
                if k.v then on=on+1 else off=off+1 end
                if not k.seen then asked=true else seen=seen+1;if not old or k.at<old then old=k.at end end
            end
        end
    end
    local total=on+off+none
    if total==0 then return "unknown","봇 없음" end
    if none==total then return "unknown","모름" end
    if on==total or off==total then
        local word=on==total and "켜짐" or "꺼짐"
        if asked then return "ask",word..(seen>0 and " (확인 "..seen.."/"..total..")" or " (요청함)"),on==total end
        return on==total and "on" or "off",word.." · "..(GetTime()-old>=60 and C.ago(old).." 확인" or "확인됨")
    end
    local parts={}
    if on>0 then parts[#parts+1]="켜짐 "..on end
    if off>0 then parts[#parts+1]="꺼짐 "..off end
    if none>0 then parts[#parts+1]="모름 "..none end
    return "mixed",table.concat(parts," · ")..(asked and " (요청함)" or "")
end
local function recordFlags(guid,flags,ordered,since)
    if not guid or not ordered and guid~=UnitGUID("target") or not flags or flags.follow==nil or flags.aggressive==nil or flags.flee==nil then return end
    local s=C.snapshot()
    if not member(s,guid) or s.block then return end
    local now=GetTime()
    local late={}
    for _,key in ipairs({"follow","flee","aggressive"}) do
        local k=C.known(guid,key)
        -- 물은 뒤에 다시 요청한 설정이다. 이 답은 그 전의 값이므로 버린다.
        if since and k and k.turn>since then late[key]=true else note(guid,key,flags[key],true) end
    end
    for _,item in ipairs(C.history) do
        if item.pending and item.pending[guid] and not late[item.key] and item.group==s.id and now-item.time<=60 then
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
            item.undo=item.undo or {}
            local old=C.known(m.guid,key)
            item.undo[#item.undo+1]={guid=m.guid,key=key,old=old,new=note(m.guid,key,item.desired)}
            item.pending[m.guid]=true;item.total=item.total+1
            for _,other in ipairs(C.history) do
                if other.key==key and other.pending then other.pending[m.guid]=nil end
            end
        end
    end
end
-- 공격과 선공 켜기는 후퇴를 먼저 끈다. 그 봇들의 후퇴 기록도 함께 바꾼다. 거절되면 되돌릴 값을 돌려준다.
local function released(s,all)
    local undo={}
    local pick=not all and member(s,UnitGUID("target"))
    for _,m in ipairs(s.rows) do
        if m.bot and m.guid and not m.offline and (not pick or m==pick) then
            local k=C.known(m.guid,"flee")
            undo[#undo+1]={guid=m.guid,key="flee",old=k,new=note(m.guid,"flee",false)}
            for _,other in ipairs(C.history) do
                if other.key=="flee" and other.pending then other.pending[m.guid]=nil end
            end
        end
    end
    return undo
end
function C.expire()
    if current and GetTime()-current.time>8 then
        -- A partial match read back meanwhile is a real answer: keep it.
        if not current.state:find("일치",1,true) and current.state~="상태 다름" then current.state="확인 안 됨" end
        current=nil
    end
end
local function finish(status)
    C.expire()
    if not current then return end
    -- 봇이 알려 준 결과가 이미 있으면 ‘확인 안 됨’으로 덮지 않는다.
    if status~="확인 안 됨" or not (current.state:find("일치",1,true) or current.state=="상태 다름") then current.state=status end
    if status=="거절" then
        -- 거절된 요청은 없던 일이다. 그 뒤에 새로 보낸 요청이 있으면 그것을 남긴다.
        for _,u in ipairs(current.undo or {}) do
            if known[u.guid] and known[u.guid][u.key]==u.new then known[u.guid][u.key]=u.old end
        end
        current.pending=nil
        if C.markRetreat then C.markRetreat(C.snapshot()) end
    end
    current=nil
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
    local since
    if kind=="selected" and C.asked()[1] then since=table.remove(asks,1).turn end
    if C.peekGuid then
        -- Close only the menu opened by our own question.
        C.closeMenu=kind=="selected" and bot==C.peekGuid or nil
        C.peekGuid=nil;C.missed=0
    end
    if current and list[current.id].menu==kind then finish("응답 확인") end
    if kind=="selected" and not C.unsure() then recordFlags(bot,flags,nil,since)
    elseif kind=="selected" and not C.closeMenu then
        -- 누구의 메뉴인지 모른다. 다른 봇의 이름으로 보여 주거나 누르게 하지 않는다.
        C.closeMenu=true
        C.notice("앞서 물은 답과 섞일 수 있어 이 메뉴를 닫았습니다. "..C.waitLeft().."초 뒤에 다시 여세요.")
    end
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
local function say(id) return pcall(SendChatMessage,list[id].cmd,"SAY") end
local freed="‘공격’이나 ‘후퇴 꺼’"
-- 같은 요청인지는 무엇을 누구에게 보냈는지로 가린다. 대상을 바꾸면 새 요청이다.
local function same(id,s)
    local a=list[id]
    if a.menu then return "menu" end
    if id=="attack" then return id..":"..tostring(UnitGUID("target")) end
    local m=id~="follow" and id~="followOff" and member(s,UnitGUID("target"))
    return id..":"..(m and m.guid or s.id)
end
local function open(id,s)
    local a=list[id]
    local people={}
    for _,m in ipairs(s.rows) do if m.guid and m.bot then people[m.guid]=true end end
    return {id=id,caption=a.caption,stamp=date("%H:%M:%S"),time=GetTime(),scope=C.range(id,s),
        target=UnitName("target"),members=people,group=s.id,state="요청 전송"}
end
local function keep(item)
    table.insert(C.history,1,item)
    if #C.history>12 then table.remove(C.history) end
end
-- 가자: 휴식과 후퇴를 함께 푼다. 보낸 경우에만 그렇게 적는다.
function C.release(s)
    local before=C.fleeing(s)
    local reason=C.guard("fleeOff",s)
    if reason then return before>0 and "후퇴는 켜진 그대로입니다("..reason:gsub("%.$","")..") · " or "" end
    if not say("fleeOff") then return "후퇴 끄기를 보내지 못했습니다 · " end
    lastSend,lastId=GetTime(),same("fleeOff",s)
    finish("확인 안 됨")
    current=open("fleeOff",s)
    track(current,s)
    keep(current)
    if C.markRetreat then C.markRetreat(s) end
    local pick=member(s,UnitGUID("target"))
    return pick and pick.name.."만 후퇴 꺼짐 · " or before>0 and "후퇴 꺼짐 · " or "",true
end
-- 파티 관리 메뉴에서 고른 항목. 서버 메뉴의 공격은 후퇴를 풀지 않는다(격리 서버에서 확인).
local picks={["attack"]="attack",["flee on"]="flee",["flee off"]="fleeOff",["follow on"]="follow",["follow off"]="followOff",
    ["aggressive on"]="aggro",["aggressive off"]="aggroOff"}
-- 내 메뉴에서는 서버 메뉴 대신 같은 요청을 보낸다.
function C.menuPick(kind,k) return kind=="party" and picks[k] or nil end
-- 서버 메뉴에서 고른 경우(끌어오기는 내 메뉴도 여기를 지난다). 이미 보낸 뒤이므로 기록을 맞추고 후퇴를 이어서 푼다.
-- 모르는 봇이 후퇴 중일 수도 있으므로 아는 값과 관계없이 보낸다.
function C.menuPicked(k)
    local id=picks[k]
    local s=(id or k=="pull") and C.snapshot()
    if not s then return end
    if k=="pull" or id=="attack" or id=="aggro" then
        local before=C.fleeing(s)
        local reason=C.guard("fleeOff",s)
        if reason then C.notice("후퇴 끄기는 보내지 못했습니다 · "..reason);return end
        local said,ok=C.release(s)
        if ok and before>0 then C.notice("후퇴 꺼짐(요청함) · 다시 싸웁니다")
        elseif not ok and said~="" then C.notice(said.."끄려면 ‘후퇴 꺼’") end
    end
    if keys[id] and not s.block then
        for _,m in ipairs(s.rows) do if m.bot and not m.me and m.guid then note(m.guid,keys[id],not id:find("Off$")) end end
        if C.markRetreat then C.markRetreat(s) end
    end
end
-- 단추, 대화, 즐겨찾기, 소형 창, /봇이 모두 여기를 지난다. 공격과 후퇴는 함께 켜지지 않는다.
function C.send(id,dungeon,speech)
    local s=C.snapshot()
    local a=list[id]
    local reason=C.guard(id,s,dungeon,speech)
    local now=GetTime()
    local before=C.fleeing(s)
    C.peekGuid=nil;C.closeMenu=nil;C.peekAt=nil
    if not reason and id=="selected" and C.batching and C.batching() then reason="봇 상태를 읽는 중입니다. 결과가 나온 뒤에 다시 누르세요." end
    if not reason and id=="selected" and C.asking(UnitGUID("target")) then reason="앞서 물은 봇의 답을 기다리는 중입니다. 늦어도 "..C.waitLeft().."초 뒤에는 풀립니다." end
    if reason and (id=="attack" or id=="aggro") then
        if reason==s.hold then reason=(id=="attack" and "공격" or "선공").." 보류 · "..reason.." · 회복한 뒤 다시 요청하세요." end
        if before>0 then reason=reason.." 후퇴는 켜져 있습니다. 끄려면 ‘후퇴 꺼’." end
    end
    -- 같은 요청을 잇달아 누른 것만 거른다. 반대 요청은 마지막 것이 이겨야 한다.
    local mark=not reason and same(id,s)
    if not reason and lastSend and (lastId==mark or a.menu) and now-lastSend<.5 then reason="직전 요청과 너무 가깝습니다. 잠시 후 다시 누르세요." end
    if reason then C.notice(reason);C.refresh(s);return end
    local frees=id=="attack" or id=="aggro"
    -- 서버는 잇달아 온 두 요청을 순서대로 처리한다. 사이를 두면 그동안 적이 바뀔 수 있다.
    local first=frees and say("fleeOff")
    local undo=first and released(s,id=="attack")
    if first then lastSend,lastId=now,same("fleeOff",s) end
    if frees and not first or not say(id) then
        C.notice(first and "후퇴 끄기는 보냈지만 "..a.caption.."는 보내지 못했습니다. 한 번 더 누르세요." or "요청을 전송하지 못했습니다. 자동 재시도하지 않습니다.")
        if first then
            finish("확인 안 됨")
            current=open("fleeOff",s);current.undo=undo;keep(current)
        end
        if C.markRetreat then C.markRetreat(s) end
        C.refresh(s);return
    end
    lastSend,lastId=now,mark
    finish(id=="flee" and current and current.id=="attack" and not member(s,UnitGUID("target")) and "후퇴로 바꿈" or "확인 안 됨")
    local rested=id=="attack" and C.rest
    if rested then C.rest=nil end
    current=open(id,s)
    current.undo=undo
    track(current,s)
    if id=="attack" then
        current.enemy=UnitGUID("target")
        current.watch={}
        for _,m in ipairs(s.rows) do
            if m.bot and not m.offline and m.guid then current.watch[m.unit]=m.guid end
        end
    end
    keep(current)
    C.feedback=id=="pull" and "파티 관리에서 끌어오기를 직접 선택하세요." or (a.caption.." · 요청 전송")
    C.feedbackAt=now
    local pick=(id=="flee" or id=="fleeOff" or id=="aggro") and member(s,UnitGUID("target"))
    local left=C.fleeing(s)
    if id=="flee" then
        C.notice((pick and pick.name.." " or "").."후퇴 켜짐(요청함) · 싸우지 않습니다 · 풀려면 "..(pick and "‘후퇴 꺼’" or freed),"후퇴 켜짐(요청함)")
    elseif id=="fleeOff" then
        C.notice((pick and pick.name.."만 " or "").."후퇴 꺼짐(요청함) · 다시 싸웁니다"..
            (pick and " · 모두 풀려면 Esc로 대상을 비우고 한 번 더" or ""),"후퇴 꺼짐(요청함)")
    elseif (before>left or rested) and not speech then
        C.notice((rested and "휴식 해제 · " or "")..(before>left and "후퇴 꺼짐 · " or "")..a.caption.." · 요청 전송")
    end
    current.freed=before>left;current.rested=rested
    if keys[id] then C.askSoon(true) end
    if C.markRetreat then C.markRetreat(s) end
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
    if not C.peekAt or now<C.peekAt or C.batching and C.batching() or C.unsure() or C.backing() or C.asked()[1] then return end
    local force=C.peekForce
    C.peekAt=nil;C.peekForce=nil
    if C.peekOff or C.db.autoRead==false or L.legacy() or not (C.main:IsShown() or C.mini:IsShown()) or
        UnitAffectingCombat("player") or UnitExists("npc") or C.menuOpen() or GossipFrame and GossipFrame:IsShown() then return end
    local s=C.snapshot()
    local guid=UnitGUID("target")
    if C.guard("selected",s) then return end
    local m=member(s,guid)
    local sample=m and C.flags(m)
    if sample and not force and now-sample.time<60 then return end
    C.peekGuid,C.peekTime=guid,now
    if not pcall(SendChatMessage,list.selected.cmd,"SAY") then C.peekGuid=nil end
end
function C.invalidate(s)
    -- 공격대로 바꾸는 순간에는 명단이 잠깐 빈다. 10초 넘게 없던 봇만 잊는다.
    local now=GetTime()
    for guid,k in pairs(known) do
        local here=member(s,guid)
        if k.gone and now-k.gone>10 then known[guid]=nil
        elseif here then k.gone=nil
        else k.gone=k.gone or now end
    end
    if C.markRetreat then C.markRetreat(s) end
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
    roleAll="따라오기와 대기는 봇을 선택해도 파티 전체가 바뀝니다. 아무 요청도 보내지 않았습니다.",
    roleAttack="역할별 공격 요청은 없습니다. 적을 선택하고 ‘공격’이라고 치면 파티 전체가 공격합니다. 아무 요청도 보내지 않았습니다.",
    roleOnly="역할별 요청은 아직 만들지 않았습니다. 파티 전체에 요청하지 않았습니다. 한 명이면 그 봇을 선택하고 요청하세요.",
    dispel="효과와 대상을 확인하고 직접 해제하세요. 봇에게 해제 주문을 요청하지 않았습니다.",
    interrupt="현재 대상의 시전을 보고 직접 차단하세요. 봇과의 자동 차단 순서는 지원하지 않습니다.",
    crowd="군중 제어 대상을 정하려면 파티 봇을 선택하고 선택 봇 메뉴를 확인하세요.",
    utility="대화로는 직업 기술을 요청하지 않습니다. 버프와 음식은 빠른 단추의 출발 준비를 누르세요.",
    unclear="명확한 행동을 지정하세요. 적 선택 후 ‘공격’이라고 입력하면 바로 요청합니다."
}
-- 켜지는 명령은 되돌리는 말을 함께 알려 준다.
local undo={flee=" · 끄려면 ‘후퇴 꺼’",aggro=" · 끄려면 ‘선공 꺼’",
    followOff=" · 봇이 제자리에 남습니다. 전투는 멈추지 않습니다. 다시 부르려면 ‘따라와’"}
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
    if s.n<2 then C.notice("파티가 없어 보내지 않았습니다. /봇 추가 로 먼저 봇을 부르세요.");return end
    -- 겹친 파티에서는 어느 채팅이든 받되, 보낼 수 있는지는 C.guard가 정한다.
    local route=routes[source]
    if not s.overlap and not (route=="raid" and s.raid) and route~=(s.inst and "inst" or "home") then
        C.notice("지금 파티의 채팅이 아니어서 보내지 않았습니다. "..(s.inst and "/인스턴스" or "/파티").." 채팅에 다시 쓰세요.");return
    end
    if key=="status" then C.notice(C.status(s),C.brief(s));return end
    if key=="resources" then C.notice(resources(s).." · "..C.status(s),"자원 확인 · "..C.brief(s));return end
    if key=="roster" then C.notice(casualties(s).." · 파티원과의 거리는 직접 확인하세요.");return end
    if s.block and not list[key] and not guidance[key] then C.notice(s.block);return end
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
    if C.send(key,false,true) and key~="flee" and key~="fleeOff" then
        C.notice("파티 대화 · "..(current.rested and "휴식 해제 · " or "")..(current.freed and "후퇴 꺼짐 · " or "")..a.caption.." · "..C.range(key,s)..(undo[key] or ""))
    end
end
