-- 파티 봇이 실제로 한 일만 모은다. 전투 기록, 효과, 생명력에서 본 것이 없으면 아무 말도 만들지 않는다.
-- 전투 기록이 오지 않아도 효과와 생명력만으로 일부는 계속 나온다.
local _,B=...
local L=EmuCoachBotLocale81
local S={}
B.witness=S
local now=GetTime
-- 효과 번호. 강화주와 공격 저지는 시전 번호와 효과 번호가 다르다.
local guards={[871]="방패의 벽",[12975]="최후의 저항",[498]="신의 가호",[48792]="얼음같은 인내력",[22812]="나무 껍질",
    [120954]="강화주",[5277]="회피",[148467]="공격 저지",[19263]="공격 저지",[45438]="얼음 방패",[104773]="영원한 결의",[31224]="그림자 망토"}
-- 시전 성공으로 확인하는 마나 회복기.
local springs={[12051]="환기",[34433]="어둠의 마귀",[16190]="마나 해일 토템"}
local meals={[104934]=true,[104269]=true}
local seen,total,last,near={},0,{},{}
local fight,aids,meal,eaten={},{},nil,false
local spokeAt,storyAt,first=-999,-999,true
local function pct(v,m) return v and m and m>0 and math.floor(v*100/m) or nil end
function S.hp(unit) return unit and not UnitIsDeadOrGhost(unit) and pct(UnitHealth(unit),UnitHealthMax(unit)) or nil end
function S.mp(unit) return unit and UnitPowerType(unit)==0 and pct(UnitPower(unit,0),UnitPowerMax(unit,0)) or nil end
local function short(n) return n and (n:match("^([^%-]+)") or n) end
-- 파티원이 모두 확인된 봇일 때만 목록을 준다. 한 명이라도 모르면 nil이다.
function S.party()
    if IsInRaid() then return end
    local n=GetNumSubgroupMembers()
    if n<1 then return end
    local list,ids={},{}
    for i=1,n do
        local unit="party"..i
        local name,guid=short(UnitName(unit)),UnitGUID(unit)
        if not name or not guid or not UnitIsPlayer(unit) or not L.bot(guid,name) then return end
        list[i]={n=name,unit=unit,guid=guid};ids[i]=guid
    end
    table.sort(ids)
    return list,table.concat(ids,",")
end
local function find(guid)
    for _,v in ipairs(S.party() or {}) do if v.guid==guid then return v end end
end
S.find=find
local function able(v) return v and UnitIsConnected(v.unit) and not UnitIsDeadOrGhost(v.unit) end
S.able=able
local function battle()
    if UnitAffectingCombat("player") then return true end
    for _,v in ipairs(S.party() or {}) do if able(v) and UnitAffectingCombat(v.unit) then return true end end
end
local function effects(unit)
    local guard,food
    if not UnitAura then return end
    for i=1,40 do
        local name,_,_,_,_,_,_,_,_,_,id=UnitAura(unit,i)
        if not name then break end
        guard=guard or guards[id] and id
        food=food or meals[id]
    end
    return guard,food
end
S.effects=effects
function S.has(unit,spell)
    for i=1,40 do
        local name,_,_,_,_,_,_,_,_,_,id=UnitAura(unit,i)
        if not name then return false end
        if id==spell then return true end
    end
    return false
end
local function fresh() return {low={},died={},alive={},guard={},spring={},heal={},kick={}} end
fight=fresh()
local function person(guid) return guid==UnitGUID("player") and {n=UnitName("player"),unit="player",guid=guid,me=true} or find(guid) end

-- 대사를 만드는 함수는 내보내기 직전에 불린다. 그때 사실이 아니면 nil을 돌려주어 말하지 않는다.
local function speak(v,make,o)
    o=o or {}
    o.make=make;o.guid=v.guid;o.state=not o.tale
    return B.partySay(v.n,o)
end
local function announce(v,kind,label,still)
    local t=now()
    if B.db.partyState==false or t-spokeAt<15 then return end
    if speak(v,function() return (not still or still()) and B.partyLine(kind,v.n,{["주문"]=label}) or nil end,{delay=.6,urgent=true,untilAt=t+4}) then spokeAt=t end
end
-- 기록이 1초 검사보다 먼저 오면 그 자리에서 새 전투를 연다. 첫 차단이나 생존기를 놓치지 않는다.
local function begin(t)
    if S.fighting then return true end
    if not battle() then return end
    S.fighting=true;S.quietAt=nil
    -- 첫 이야기를 아직 못 했으면 앞 전투에서 본 것을 이어서 모은다.
    if not first or fight.told or not fight.at then fight=fresh() end
    fight.at=fight.at or t;eaten=false;meal=nil
    B.dropTales()
    return true
end
local function guarded(guid,spell)
    local v=find(guid)
    if not v or not begin(now()) or fight.guard[guid] then return end
    fight.guard[guid]=guards[spell]
    announce(v,"guard",guards[spell])
end
local function healed(from,to,spell,amount)
    for _,a in pairs(aids) do
        if a.target==to and not a.landed and spell and a.casters[from]==spell and now()<=a.untilAt then a.landed=now();a.by=from;break end
    end
    if find(from) and person(to) and begin(now()) and from~=to then
        fight.heal[from]=fight.heal[from] or {}
        fight.heal[from][to]=(fight.heal[from][to] or 0)+amount
    end
end
-- 5.4.8 순서: 종류, 숨김, 보낸이 4개, 받는이 4개, 주문 번호, 이름, 속성, 양, 초과량.
function S.combat(sub,_,from,_,_,_,to,_,_,_,spell,_,_,amount,over)
    if type(sub)~="string" or type(from)~="string" or type(to)~="string" then return end
    if not (near[from] or near[to]) then return end
    seen[sub]=(seen[sub] or 0)+1;total=total+1
    if not B.db or not B.db.on or B.db.partyTalk==false then return end
    if sub=="SPELL_AURA_APPLIED" and guards[spell] then guarded(to,spell)
    elseif sub=="SPELL_HEAL" and type(spell)=="number" and type(amount)=="number" then
        -- 초과량을 모르면 실제로 찼는지도 모르므로 치유로 세지 않는다.
        local real=type(over)=="number" and amount-over or 0
        last.heal=amount.." / 초과 "..tostring(over)
        if real>0 then healed(from,to,spell,real) end
    elseif sub=="SPELL_INTERRUPT" and find(from) and begin(now()) then fight.kick[from]=true end
end
local lastCast={}
function S.cast(unit,spell)
    local guid=type(unit)=="string" and unit:find("^party%d$") and UnitGUID(unit)
    if not guid or not find(guid) then return end
    last.cast=(UnitName(unit) or "?").." "..tostring(spell);seen.CAST=(seen.CAST or 0)+1
    if type(spell)~="number" or not B.db or not B.db.on or B.db.partyTalk==false then return end
    -- 봇 제어와 같게 가장 먼저 한 요청 하나에만 센다.
    local old
    for _,a in pairs(aids) do
        if not a.cast and a.casters[guid]==spell and now()<=a.untilAt and (not old or a.turn<old.turn) then old=a end
    end
    if old then old.cast=true end
    if springs[spell] and now()-(lastCast[guid] or -99)>5 then
        lastCast[guid]=now();fight.spring[guid]=springs[spell]
        announce(find(guid),"spring",springs[spell])
    end
end
-- 봇 제어의 살려줘와 구조 단추가 누른 순간의 사실을 넘긴다.
local turn,newest=0,{}
function S.aid(a)
    if not B.db or not B.db.on or B.db.partyTalk==false or type(a)~="table" or type(a.target)~="string" or type(a.casters)~="table" or not S.party() or not person(a.target) then return end
    local casters={}
    for _,c in ipairs(a.casters) do casters[c.guid]=c.spell end
    turn=turn+1;newest[a.target]=turn
    aids[a.target]={turn=turn,target=a.target,hp=a.hp,at=now(),untilAt=now()+6,casters=casters}
end
-- 결과는 말하기 직전에 지금 생명력으로 다시 정한다. 그사이 다시 떨어졌으면 고맙다는 말은 하지 않는다.
local function verdict(a,hp,t)
    local up=hp-a.hp
    return a.landed and up>=10 and "saved" or a.landed and "landed" or up>=10 and "risen" or "still"
end
local function result(a,t)
    local v=person(a.target)
    local hp=v and S.hp(v.unit)
    if not hp or not a.hp then aids[a.target]=nil;return end
    local kind=verdict(a,hp,t)
    if kind=="landed" and t-a.landed<=1.5 or (kind=="still" or kind=="risen" and not a.cast) and t<=a.untilAt then return end
    aids[a.target]=nil
    if B.db.partyState==false then return end
    local healer=a.by and find(a.by)
    local who=v
    if v.me then
        who=healer
        for _,b in ipairs(S.party() or {}) do if not who and a.casters[b.guid] then who=b end end
    end
    if not able(who) then return end
    local name=who.n
    speak(who,function()
        -- 그사이 같은 사람을 다시 부탁했으면 앞 결과는 말하지 않는다.
        if newest[a.target]~=a.turn then return end
        local p=person(a.target)
        local hp=p and S.hp(p.unit)
        if not hp then return end
        local kind=verdict(a,hp,now())
        if kind=="saved" and a.by==a.target then kind="risen" end
        return B.partyLine(v.me and "me_"..kind or kind,name,{["값"]=hp,["이름"]=healer and healer.n})
    end,{delay=.3,urgent=true,clear=true,aid=a.target,untilAt=t+4})
end

-- 전투 뒤 이야기. 센 것 가운데 확실한 것만 두세 줄.
local function story(list)
    local lines,used={},{}
    local function add(v,kind,o,make)
        if #lines>=3 or not able(v) or used[v.guid] then return end
        used[v.guid]=true
        lines[#lines+1]={v=v,make=make or function() return B.partyLine(kind,v.n,o) end}
    end
    local function other(guid) for _,v in ipairs(list) do if v.guid~=guid and able(v) and not used[v.guid] then return v end end end
    local worst
    for _,v in ipairs(list) do
        local d=fight.died[v.guid]
        if d then local w=other(v.guid);if w then add(w,"tale_died",{["이름"]=v.n}) end;break end
    end
    for guid,p in pairs(fight.low) do if p<50 and not fight.died[guid] and find(guid) and (not worst or p<fight.low[worst]) then worst=guid end end
    if worst then
        add(find(worst),"tale_low",{["값"]=fight.low[worst]})
        local w=other(worst)
        if w then add(w,"tale_saw",{["이름"]=find(worst).n}) end
    end
    for _,v in ipairs(list) do if fight.guard[v.guid] then add(v,"tale_guard",{["주문"]=fight.guard[v.guid]}) end end
    for _,v in ipairs(list) do if fight.kick[v.guid] then add(v,"tale_kick",{}) end end
    for _,v in ipairs(list) do
        local best
        for to,n in pairs(fight.heal[v.guid] or {}) do if person(to) and (not best or n>fight.heal[v.guid][best]) then best=to end end
        if best then local p=person(best);add(v,p.me and "tale_healme" or "tale_heal",{["이름"]=p.n}) end
    end
    local w=other()
    if w then
        add(w,nil,nil,function()
            local low=S.hp("player")
            if not low then return end
            for _,v in ipairs(S.party() or {}) do local p=S.hp(v.unit);if not p then return end;low=math.min(low,p) end
            low=math.floor(low/10)*10
            if low>=100 then return B.partyLine("tale_full",w.n,{}) end
            if low>=60 then return B.partyLine("tale_now",w.n,{["값"]=low}) end
            local me=find(w.guid)
            local p=me and S.hp(me.unit)
            return p and B.partyLine("tale_me",w.n,{["값"]=p}) or nil
        end)
    end
    return lines
end
local function tell(list,t)
    local lines=story(list)
    if #lines==0 then return end
    local at,id=.3,fight
    for i,x in ipairs(lines) do
        speak(x.v,function() return not S.fighting and not battle() and x.make() or nil end,
            {delay=at,urgent=true,clear=i==1,untilAt=t+at+6,tale=true,done=function() first=false;storyAt=now();id.told=true end})
        at=at+math.random(25,40)/10
    end
    return true
end
local function hungry(list,t)
    if B.db.partyState==false then meal=nil;return end
    for _,v in ipairs(list) do
        local _,food=effects(v.unit)
        if meal and meal.guid==v.guid and not food then
            meal=nil
            if (S.hp(v.unit) or 0)>=90 then speak(v,function(u) local p=u and S.hp(u.unit);return p and p>=90 and B.partyLine("fed",v.n,{["값"]=p}) or nil end,{delay=.5,untilAt=t+6}) end
        elseif food and not meal and not eaten and not S.fighting then
            eaten=true;meal={guid=v.guid}
            speak(v,function(u) local _,f;if u then _,f=effects(u.unit) end;return f and not S.fighting and B.partyLine("eat",v.n,{}) or nil end,{delay=1,untilAt=t+10})
        end
    end
end
function S.changed()
    S.reset();newest={};near={}
    for _,v in ipairs(S.party() or {}) do near[v.guid]=true end
end
function S.reset() fight=fresh();aids={};meal=nil;eaten=false;S.fighting=false end
function S.tick(t)
    local list=S.party()
    if not list then return end
    local me=UnitAffectingCombat("player") and not UnitIsDeadOrGhost("player")
    local any,bot=me,false
    for _,v in ipairs(list) do if able(v) and UnitAffectingCombat(v.unit) then any=true;bot=true end end
    if any then
        begin(t)
        S.quietAt=nil
        fight.bot=fight.bot or bot
        for _,v in ipairs(list) do
            local p=S.hp(v.unit)
            if p and p<(fight.low[v.guid] or 101) then fight.low[v.guid]=p end
            -- 싸우는 동안 살아 있던 봇이 쓰러진 것만 센다.
            if not UnitIsDeadOrGhost(v.unit) then fight.alive[v.guid]=true elseif fight.alive[v.guid] then fight.died[v.guid]=true end
            local guard=not fight.guard[v.guid] and effects(v.unit)
            if guard then guarded(v.guid,guard) end
        end
    elseif S.fighting then
        S.quietAt=S.quietAt or t
        if t-S.quietAt>=1.5 then
            S.fighting=false
            local long=S.quietAt-(fight.at or t)
            if B.db.tale~=false and fight.bot and (first and long>=3 or not first and long>=8 and t-storyAt>=90) then tell(list,t) end
        end
    end
    -- 먼저 부탁한 것부터 말한다.
    local order={}
    for _,a in pairs(aids) do order[#order+1]=a end
    table.sort(order,function(a,b) return a.turn<b.turn end)
    for _,a in ipairs(order) do result(a,t) end
    hungry(list,t)
end
function S.report()
    local list={}
    for k,n in pairs(seen) do list[#list+1]=k.." "..n end
    table.sort(list)
    B.notice("목격 기록 · "..(S.party() and "봇 전용 파티" or "봇 전용 파티 아님").." · 전투 기록 "..total.."건")
    B.notice(#list>0 and table.concat(list," · ") or "아직 받은 기록이 없습니다. 파티 봇과 한 번 싸운 뒤 다시 입력하세요.")
    B.notice("마지막 치유 "..(last.heal or "없음").." · 마지막 시전 "..(last.cast or "없음"))
end
