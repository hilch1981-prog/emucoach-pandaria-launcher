local _,C=...
local L=EmuCoachBotLocale81
C.roles={TANK="방어",HEALER="치유",DAMAGER="공격",NONE="미지정"}
C.order={"TANK","HEALER","DAMAGER","NONE"}
C.classes={"선호 없음","전사","성기사","사냥꾼","도적","사제","죽음의 기사","주술사","마법사","흑마법사","수도사","드루이드"}
C.className={WARRIOR="전사",PALADIN="성기사",HUNTER="사냥꾼",ROGUE="도적",PRIEST="사제",DEATHKNIGHT="죽음의 기사",
    SHAMAN="주술사",MAGE="마법사",WARLOCK="흑마법사",MONK="수도사",DRUID="드루이드"}
local areas={party="던전",raid="공격대",pvp="전장",arena="투기장",scenario="시나리오",none="필드"}
local function grouped(which)
    return which and IsInGroup and IsInGroup(which) and true or false
end
local function pct(value,maximum)
    if not value or not maximum or maximum<=0 or value<0 then return end
    return math.min(100,math.floor(value*100/maximum))
end
function C.percent(n) return n and n.."%" or "미확인" end
local function record(unit)
    if not UnitExists(unit) then return {unit=unit,name="파티원",missing=true,role="NONE",class="미확인"} end
    local role=UnitGroupRolesAssigned(unit)
    local _,token=UnitClass(unit)
    local name=UnitName(unit)
    local guid=UnitGUID(unit)
    local player=UnitIsUnit("player",unit)
    local power=UnitPowerType(unit)
    local m={unit=unit,role=C.roles[role] and role or "NONE",class=C.className[token] or "미확인",
        name=name or "이름 미확인",guid=guid,token=token,level=UnitLevel(unit),bot=L.bot(guid,name),me=player,
        offline=not UnitIsConnected(unit),dead=UnitIsDeadOrGhost(unit),combat=UnitAffectingCombat(unit),
        hp=pct(UnitHealth(unit),UnitHealthMax(unit)),mana=power==0,unknownPower=power==nil}
    if m.mana then m.mp=pct(UnitPower(unit,0),UnitPowerMax(unit,0)) end
    return m
end
-- This realm can report role NONE for every slot, including a just-added
-- bot. Keep the last unambiguous manual choice for this roster only.
local hints,pending={},nil
local choice={["add tank"]="TANK",["add healer"]="HEALER",["add dps"]="DAMAGER",
    ["tank by spec"]="TANK",["healer by spec"]="HEALER",["dps by spec"]="DAMAGER"}
function L.onPick(kind,k,bot,branch,to)
    pending=nil
    -- 돌아온 메뉴가 전체 읽기의 답처럼 보일 수 있다.
    if k=="back" and (to==nil or to=="selected") then C.backAt=GetTime();C.backMixed=nil;C.backBot=bot or UnitGUID("target") end
    if kind=="party" and C.menuPicked then C.menuPicked(k) end
    local key=kind=="selected" and bot and (k:match("^flee") or k:match("^follow") or k:match("^aggressive"))
    if key and C.forgetFlags then C.forgetFlags(bot,key) end
    local role
    if kind=="role" and k:match("^add ") then role=choice[k]
    elseif kind=="spec" and L.spec[k] then role=choice[branch] end
    if not role then return end
    local s=C.snapshot()
    if s.block or s.raid or s.n>=5 then return end
    local prior={}
    for _,m in ipairs(s.rows) do
        if not m.guid then return end
        prior[m.guid]=true
    end
    pending={prior=prior,role=role,count=s.n,untilAt=GetTime()+5}
end
local function applyRoles(s)
    local present,fresh={},{}
    for _,m in ipairs(s.rows) do
        if m.guid then
            present[m.guid]=true
            if pending and not pending.prior[m.guid] then fresh[#fresh+1]=m end
        end
    end
    for guid in pairs(hints) do if not present[guid] then hints[guid]=nil end end
    if pending then
        if s.block or s.raid or GetTime()>pending.untilAt or s.n<pending.count or s.n>pending.count+1 then
            pending=nil
        elseif #fresh>0 then
            local m=fresh[1]
            if #fresh==1 and s.n==pending.count+1 and m.bot and not m.me then
                local intact=true
                for guid in pairs(pending.prior) do if not present[guid] then intact=false end end
                if intact then hints[m.guid]=pending.role end
            end
            pending=nil
        end
    end
    for _,m in ipairs(s.rows) do
        if m.guid and (not m.bot or m.role~="NONE") then hints[m.guid]=nil end
        if m.bot and hints[m.guid] then m.role=hints[m.guid];m.inferred=true;s.inferred=true end
    end
end
local function inspect(s,m)
    local list={}
    local function mark(reason,busy)
        list[#list+1]=reason
        -- 공격을 미룰 까닭은 회복과 인원뿐이다. 싸우는 중이라는 것은 까닭이 아니다.
        if not busy then s.hold=s.hold or m.name.." · "..reason end
        s.reasons[#s.reasons+1]=m.name.." · "..reason
    end
    if m.combat then s.combat=true end
    if m.missing or not m.guid then mark("인원 미확인")
    elseif m.offline then mark("접속 끊김")
    elseif m.dead then mark("사망")
    else
        if m.combat then mark("전투 중",true) end
        if not m.hp then mark("생명력 미확인")
        elseif m.hp<65 then mark("생명력 "..C.percent(m.hp)) end
        local needsMana=m.role=="HEALER" or m.me or m.role=="NONE"
        if needsMana and m.unknownPower then mark("자원 미확인");s.manaLow=true end
        if m.mana and needsMana then
            if not m.mp or m.mp<35 then
                s.manaLow=true
                mark("마나 "..C.percent(m.mp))
            end
        end
        if m.class=="마법사" then s.mage=m.bot and "봇" or s.mage or "파티원" end
    end
    m.reason=table.concat(list," · ")
end
function C.snapshot()
    local inside,kind=IsInInstance()
    kind=inside and kind or "none"
    local title,_,difficulty,_,_,_,_,map=GetInstanceInfo()
    local raid=IsInRaid() and true or false
    local n=raid and GetNumGroupMembers() or (GetNumSubgroupMembers()+1)
    local inst,home=grouped(LE_PARTY_CATEGORY_INSTANCE),grouped(LE_PARTY_CATEGORY_HOME)
    local s={kind=kind,raid=raid,n=n,inst=inst,overlap=inst and home,leader=UnitIsGroupLeader("player") or inst and home and UnitIsGroupLeader("player",LE_PARTY_CATEGORY_HOME) or false,bots=0,
        zone=inside and (title or areas[kind]) or (GetRealZoneText() or "필드"),
        area=areas[kind] or "기타 지역",rows={},counts={TANK=0,HEALER=0,DAMAGER=0,NONE=0},classes={},reasons={}}
    -- 공격대에서도 서버는 같은 명령을 받는다(5인 공격대로 확인). 전장과 투기장만 모두 막는다.
    if kind=="pvp" or kind=="arena" then s.block=s.area.."에서는 파티 제어를 사용할 수 없습니다."
    elseif s.overlap then s.soft=true;s.block="파티가 둘로 겹칩니다. 한쪽에서 나가세요. ‘후퇴 꺼’ 같은 끄기는 됩니다."
    elseif kind~="party" and kind~="none" and kind~="raid" then s.soft=true;s.block=s.area.."에서는 끄기 지시만 됩니다." end
    local ids={}
    for i=1,n do
        local u=raid and "raid"..i or (i==1 and "player" or "party"..(i-1))
        local m=record(u)
        ids[#ids+1]=m.guid or "?"..u
        s.rows[i]=m
    end
    applyRoles(s)
    for _,m in ipairs(s.rows) do
        if m.bot and not m.me and not m.offline then s.bots=s.bots+1 end
        s.counts[m.role]=s.counts[m.role]+1
        s.classes[m.class]=(s.classes[m.class] or 0)+1
        inspect(s,m)
    end
    table.sort(ids)
    s.id=table.concat({kind,raid and "r" or "p",inst and "i" or "-",home and "h" or "-",
        tostring(map or ""),tostring(difficulty or ""),s.zone or "",table.concat(ids,",")},"/")
    if C.group~=s.id then
        C.group=s.id
        C.rest=nil;C.manaWait=nil;C.reported=nil
    end
    if C.rest then table.insert(s.reasons,1,"휴식 중 · 재개를 누르세요.") end
    if not C.rest and #s.reasons>0 then s.lacking=true end
    local count=s.counts
    s.summary=("방어 %d   치유 %d   공격 %d   미지정 %d"):format(count.TANK,count.HEALER,count.DAMAGER,count.NONE)
    if s.inferred then s.summary=s.summary.."  ·  선택 기준 포함" end
    s.wait=s.block or (n<2 and "파티를 먼저 구성하세요.") or s.reasons[1]
    return s
end

function C.status(s)
    local text=s.area.." · "..s.summary
    if s.block then return text.." · "..s.block end
    if s.n<2 then return text.." · 파티를 먼저 구성하세요." end
    if #s.reasons==0 then return text.." · 생명력과 회복 상태 양호" end
    local list={}
    for i=1,math.min(3,#s.reasons) do list[i]=s.reasons[i] end
    return text.." · "..table.concat(list," / ")..(#s.reasons>3 and " 외 "..(#s.reasons-3).."건" or "")
end
-- The footer has one line. Retain the roster and all detail in chat.
function C.brief(s)
    if s.block then return s.block end
    if s.n<2 then return "파티를 먼저 구성하세요." end
    local n=#s.reasons
    if n==0 then return "생명력과 회복 상태 양호" end
    return s.reasons[1]..(n>1 and " 외 "..(n-1).."건" or "")
end
function C.pause(key,s)
    if key=="rest" then
        C.rest=true
        C.notice("휴식 중 · 새 공격 요청을 보류합니다. 이미 시작한 전투는 계속될 수 있습니다.")
    elseif key=="mana" then
        C.manaWait=true
        C.notice("마나 확인 · "..C.status(s),"마나 확인 · "..C.brief(s))
    elseif key=="resume" then
        C.rest=nil
        local ready=C.snapshot()
        local off=C.release(ready)
        C.notice("휴식 해제 · "..off..C.status(ready).." · 공격은 직접 요청하세요.","휴식 해제 · "..off..C.brief(ready))
    end
    C.refresh()
end
function C.tickParty(s)
    if s.block or s.n<2 or s.combat then return end
    local watched=C.db.tab=="dungeon" and C.main:IsShown() and s.kind=="party"
    if not watched then C.reported=nil end
    if C.manaWait and not s.manaLow then
        local valid=true
        for _,m in ipairs(s.rows) do
            if m.missing or m.dead or m.offline or not m.guid then valid=false end
        end
        if valid then
            C.manaWait=nil
            C.notice("마나 회복 기준 충족 · "..(C.rest and "수동 휴식은 유지합니다." or C.status(s)),
                "마나 회복 · "..(C.rest and "수동 휴식은 유지합니다." or C.brief(s)))
            if not s.lacking then C.reported=nil end
        end
    end
    if not watched or C.rest then return end
    if s.lacking and not C.reported then
        C.reported=true
        if not C.manaWait then C.notice("회복 대기 · "..C.status(s),"회복 대기 · "..C.brief(s)) end
    elseif C.reported and not s.lacking then
        C.reported=nil;C.notice(C.status(s),C.brief(s))
    end
end
