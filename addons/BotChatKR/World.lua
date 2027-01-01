-- 게임의 기본 공개 채널("공개 - 지역"). 봇의 말은 서버로 보내지 않고 그 채널이 나오는 창에만 그린다.
local _,B=...
local ZONE=1 -- 게임이 정한 공개 채널의 번호
local W={epoch=0}
B.world=W
local function base(name) return type(name)=="string" and (name:match("^%s*(.-)%s+%-%s") or name) end
local function word(b) return b=="공개" or b=="General" end
-- 게임의 공개 채널은 늘 "공개 - 지역"이다. 손으로 만든 "공개" 채널과 섞지 않는다.
local function general(name) return type(name)=="string" and name:find("%s%-%s")~=nil and word(base(name)) end
local function slots()
    local list={}
    if not GetChannelName then return list end
    for i=1,MAX_WOW_CHAT_CHANNELS or 10 do
        local id,name=GetChannelName(i)
        if type(id)=="number" and id>0 and type(name)=="string" and name~="" then list[#list+1]={id=id,name=name} end
    end
    return list
end
-- 번호는 바뀔 수 있으므로 항상 이름으로 찾는다.
local function slot()
    for _,c in ipairs(slots()) do if general(c.name) then return c.id,c.name end end
end
local function tabs()
    local frames={}
    for i=1,NUM_CHAT_WINDOWS do
        local f=_G["ChatFrame"..i]
        if f and f.channelList and f:IsEventRegistered("CHAT_MSG_CHANNEL") then
            for k,n in pairs(f.channelList) do
                if f.zoneChannelList and f.zoneChannelList[k]==ZONE or word(base(n)) then frames[#frames+1]=f;break end
            end
        end
    end
    return frames
end
-- 서버의 공개 채널에 들어가지 못했다는 결과가 나온 뒤인지. 직접 나갔거나 아직 들어가는 중이면 아니다.
local function outside(id) return not id and B.db~=nil and B.db.on and W.failed~=nil and not W.left end
local function here()
    local z=GetRealZoneText and GetRealZoneText() or ""
    if z=="" and GetZoneText then z=GetZoneText() or "" end
    return z=="" and "공개" or "공개 - "..z:gsub("|","")
end
function W.check()
    local id,name=slot()
    if id then
        -- 기다리지 않는 사이에 들어가졌다. 보이는 탭이 없으면 붙이고 결과를 알리는 일은 W.tick이 한다.
        if W.failed and not W.due and not W.deadline then W.due=GetTime();W.back=true end
        W.failed=nil;W.retry=nil;W.wait=nil;W.hard=nil;W.area=nil;W.why=nil;W.before=nil;W.blank=nil
    end
    local place=outside(id) and here() or nil
    -- 지역을 옮기면 이름이 바뀐다. 이전 지역에서 시작한 대화는 이어 가지 않는다.
    if W.id~=id or W.name~=name or W.place~=place then
        if W.id and not id then
            W.gone={id=W.id,name=W.name,at=GetTime()}
            -- 들어가 있던 채널이 알림 없이 사라졌다. 잠시 뒤 다시 확인한다. 직접 나간 것이면 훅이 거둔다.
            if B.db and B.db.on and not W.left and not W.due and not W.deadline then W.tries=0;W.due=GetTime()+3 end
        end
        -- 화면에만 그리다가 같은 지역의 실제 채널에 들어갔다. 하던 대화는 그리던 자리에서 끝낸다.
        local same=id and W.place and W.place:match("%s%-%s(.+)$")==name:match("%s%-%s(.+)$")
        W.tail=same and {epoch=W.epoch,next=W.epoch+1,place=W.place} or nil
        W.id=id;W.name=name;W.place=place;W.epoch=W.epoch+1
    end
    return id,id and tabs() or {}
end
-- 판단은 둘로 나눈다.
-- W.joined() : 서버의 공개 채널에 실제로 들어가 있는가. 내가 쓴 글과 남의 글을 다룰 때 쓴다.
-- W.canShow() : 봇의 말을 내 화면에 그릴 수 있는가. 서버 채널이 없어도 참일 수 있다.
function W.joined() return (W.check()) end
local function canvas()
    local id,frames=W.check()
    if id then return frames,id end
    if not outside(id) or not DEFAULT_CHAT_FRAME then return {} end
    return {DEFAULT_CHAT_FRAME}
end
function W.canShow() return #canvas()>0 end
-- W.live(epoch) : 그때 시작한 대화를 아직 이어 가도 되는가.
local function tail(epoch) local a=W.tail;return a and a.epoch==epoch and a.next==W.epoch and DEFAULT_CHAT_FRAME and a or nil end
function W.live(epoch)
    if W.canShow() and epoch==W.epoch then return true end
    return tail(epoch)~=nil
end
W.ready=W.canShow
function W.incoming(zone,n,name)
    local id=W.check()
    return id~=nil and id==n and (zone==ZONE or general(name))
end
local busyWith="공개 채널에 들어가는 중입니다. 결과를 곧 알려 드립니다."
function W.summary()
    local id,frames=W.check()
    if not id then
        if W.pending() then return busyWith end
        if W.left then return "직접 나간 공개 채널입니다. 다시 들어가려면 /봇대화 복구" end
        return "공개 채널에 들어가지 못했습니다. "..(W.why or W.before or "")..(outside(id) and " 지금은 공개 채널에 글을 쓸 수 없"..
            (B.db.ambient~=false and "지만, 봇의 대화는 기본 채팅 탭에 나옵니다." or "습니다.")..
            ((W.retry or W.back) and " 들어가기는 가끔 다시 해 봅니다." or " 다시 들어가려면 /봇대화 복구") or "")
    end
    if #frames==0 then return "공개 채널에 있지만 표시하는 채팅 탭이 없습니다. /봇대화 복구 를 입력하세요." end
    return "공개 채널 참여 중 · /"..id.." 로 입력"
end
-- 대화 탭의 한 줄 칸에 들어가는 짧은 말.
function W.brief()
    local id=W.check()
    if id then return end
    -- "후퇴 켜짐 5명 · "이 앞에 붙어도 한 줄에 들어가야 한다. 자세한 까닭은 /봇대화 상태가 말한다.
    if W.pending() then return "공개 채널에 들어가는 중입니다." end
    if W.left then return "직접 나갔습니다. ‘채널 입장’을 누르세요." end
    return outside(id) and B.db.ambient~=false and "공개 봇 대화는 기본 채팅 탭에 나옵니다." or "공개 채널에 들어가지 못했습니다."
end
function W.channels()
    local list={}
    for _,c in ipairs(slots()) do list[#list+1]="/"..c.id.." "..c.name:gsub("|","") end
    return "들어간 채널  "..(#list>0 and table.concat(list," · ") or "없음")
end
-- 들어가지 못한 까닭. 서버가 보낸 알림마다 뜻과 할 일을 적는다.
local bad={WRONG_PASSWORD="비밀번호가 걸린 채널입니다.",BANNED="이 채널에서 차단되어 있습니다.",
    NOT_IN_AREA="이 지역에는 공개 채널이 없습니다. 다른 지역에서 다시 들어갑니다.",NOT_IN_LFG="파티 찾기를 해야 들어갈 수 있는 채널입니다.",
    THROTTLED="요청이 너무 잦습니다. 잠시 뒤 /봇대화 복구",WRONG_FACTION="다른 진영의 채널입니다.",
    INVALID_NAME="서버가 채널 이름을 받지 않았습니다.",MUTED="채널에서 말할 수 없는 상태입니다."}
-- 다시 해도 같은 답이 오는 까닭. 이 접속 동안은 복구를 입력할 때만 다시 한다.
local hard={WRONG_PASSWORD=1,BANNED=1,WRONG_FACTION=1,INVALID_NAME=1}
local silent="서버가 답하지 않았습니다."
local blank="서버가 참여했다고 알렸지만 채널 목록에는 공개 채널이 없습니다."
function W.notice(code,zone,name)
    local ours=zone==ZONE or word(base(name))
    local waiting=W.due or W.deadline
    -- 다시 할 때를 기다리는 사이에 늦게 온 답도 받는다.
    if bad[code] and ours and (waiting or W.retry and not slot()) then
        W.why="서버의 답: "..bad[code]
        W.hard=hard[code] and true or nil
        W.area=code=="NOT_IN_AREA" or nil
        if W.hard then
            W.retry=nil
            if waiting then W.tries=4;W.due=nil;W.deadline=GetTime() end
        end
    end
    -- 참여했다는 알림은 왔는데 목록에는 공개 채널이 없다. 이름이 빈 채널로 넣는 서버가 있다.
    if code=="YOU_JOINED" and ours and not slot() then
        W.blank=true
        if W.why==silent then W.why=blank end
        if W.before==silent then W.before=blank end
    end
    W.check()
    -- 지역을 옮기는 사이에 서버가 이전 지역의 채널에서 내보낸 경우. 직접 나간 것은 W.left로 안다.
    if ours and (code=="YOU_LEFT" or code=="SUSPENDED") then W.start(false) end
end
local function clear() W.due=nil;W.deadline=nil;W.manual=nil;W.quiet=nil;W.back=nil end
-- 뒤에서 조용히 다시 해 보는 것(W.back)은 "들어가는 중"으로 치지 않는다.
function W.pending() return not W.back and (W.due or W.deadline) or nil end
function W.hush() if W.pending() then W.manual=nil;W.quiet=true end end
function W.start(manual)
    if not B.db.on or not EmuCoachBotLocale81.supported() then return end
    if manual then W.quiet=nil end
    W.check()
    if manual then W.left=nil;W.hard=nil
    elseif W.left or W.hard then return end
    if manual and W.back then clear() end
    -- 이미 한 번 실패했다. 봇의 대화는 계속 그리면서, 마지막 실패에서 1분이 지나면 조용히 다시 한다.
    -- 이미 잡아 둔 때가 있으면 지역을 옮겨도 당기지 않는다. 그 지역에 채널이 없어서 실패한 때만 당긴다.
    if not manual and W.failed then
        if not W.due and not W.deadline and (not W.retry or W.area) then
            W.retry=math.min(W.retry or math.huge,math.max(GetTime()+3,W.failed+60))
        end
        return
    end
    if W.due or W.deadline then
        W.manual=W.manual or manual
        if manual and W.due then W.due=GetTime()
        -- 첫 확인을 기다리는 중에 또 지역을 옮겼다. 마지막 이동을 기준으로 본다.
        elseif W.due and W.tries==0 then W.due=math.max(W.due,GetTime()+3) end
        return
    end
    -- 지금 들어가 있어도 지역을 옮긴 직후에는 빠질 수 있다. 3초 뒤에 한 번 더 본다.
    W.tries=0;W.manual=manual;W.why=nil
    W.due=GetTime()+(manual and 0 or 3)
    if manual then W.wait=nil end
end
-- 직접 나갔으면 그 접속 동안은 다시 넣지 않는다.
local function mine(name)
    if general(name) or word(name) then return true end
    local id=slot()
    return id~=nil and tonumber(name)==id
end
local joining
function W.login()
    if hooksecurefunc and not W.hooked then
        W.hooked=true
        -- 이 훅은 나간 뒤에 불린다. 그래서 마지막으로 본 번호와 이름도 견준다.
        if LeaveChannelByName then hooksecurefunc("LeaveChannelByName",function(name)
            local g=W.gone and GetTime()-W.gone.at<2 and W.gone
            if mine(name) or W.id and (tonumber(name)==W.id or name==W.name) or g and (tonumber(name)==g.id or name==g.name) then W.left=true;W.due=nil;W.deadline=nil end
        end) end
        if JoinPermanentChannel then hooksecurefunc("JoinPermanentChannel",function(name)
            if not joining and word(base(name)) then W.left=nil end
        end) end
    end
    W.start(false)
end
function W.repair()
    W.start(true);W.tick(GetTime())
    -- 이미 들어가 있으면 W.tick이 결과를 알렸다.
    if W.due or W.deadline then B.notice(busyWith) end
end
function W.off() clear();W.retry=nil;W.epoch=W.epoch+1 end
-- 게임에 실제로 있는 명령만 안내한다. 한글 명령을 먼저 고르고, 없으면 nil.
local function command(key)
    local first
    for i=1,20 do
        local s=_G["SLASH_"..key..i]
        if type(s)~="string" then break end
        first=first or s
        if s:find("[\234-\237]") then return s end
    end
    return first
end
-- 서버가 알려 주는 기본 채널 목록에서 이름을 고른다. 다른 언어의 이름을 넣으면
-- 공개 채널이 아니라 같은 이름의 새 채널이 만들어지므로 번갈아 시도하지 않는다.
local function wanted()
    if EnumerateServerChannels then
        for _,name in ipairs({EnumerateServerChannels()}) do if word(base(name)) then return name end end
    end
    return GetLocale()=="koKR" and "공개" or "General"
end
function W.tick(t)
    -- 봇 대사를 꺼 두어도, 들어가 있던 채널이 사라졌는지 10초마다 본다.
    if W.id and not W.due and not W.deadline and t>=(W.look or 0) then W.look=t+10;W.check() end
    if not W.due and not W.deadline then
        if not W.retry or t<W.retry or W.left or W.hard then return end
        W.retry=nil;W.back=true;W.tries=3;W.due=t;W.before=W.why;W.why=nil;W.area=nil
    end
    if W.due and t<W.due then return end
    local id,frames=W.check()
    if id then
        if #frames==0 and not W.attached and DEFAULT_CHAT_FRAME and ChatFrame_AddChannel then
            W.attached=true
            if ChatFrame_AddMessageGroup and not DEFAULT_CHAT_FRAME:IsEventRegistered("CHAT_MSG_CHANNEL") then
                pcall(ChatFrame_AddMessageGroup,DEFAULT_CHAT_FRAME,"CHANNEL")
            end
            pcall(ChatFrame_AddChannel,DEFAULT_CHAT_FRAME,base(W.name))
            frames=tabs()
        end
        if not W.quiet and (W.manual or W.back or #frames==0) then B.notice(W.summary()) end
        W.attached=nil;W.failed=nil;W.told=nil;clear();return
    end
    if W.deadline then
        if t<W.deadline then return end
        W.deadline=nil
        if W.tries<4 then W.due=t+2;return end
        local quiet,asked=W.quiet or W.back,W.manual
        if not W.why then
            local leave=command("LEAVE")
            W.why=#slots()>=(MAX_WOW_CHAT_CHANNELS or 10) and "채널 10개를 모두 쓰고 있습니다."..(leave and " "..leave.." 번호 로 하나를 비우세요." or " 하나를 비우세요.") or
                W.refused and "게임이 채널 이름을 받지 않았습니다." or
                W.blank and blank or silent
        end
        clear()
        W.failed=t
        -- 다음에는 간격을 두 배로 늘린다. 1분에서 시작해 15분까지.
        W.wait=W.wait and math.min(900,W.wait*2) or 60
        W.retry=not W.hard and t+W.wait or nil
        W.check()
        -- 스스로 다시 해 본 결과가 전과 같으면 되풀이해 적지 않는다.
        if not quiet and (asked or W.told~=W.why) then W.told=W.why;B.notice(W.summary()) end
        return
    end
    W.tries=W.tries+1;W.due=nil;W.deadline=t+4
    if JoinPermanentChannel and DEFAULT_CHAT_FRAME then
        joining=true
        local ok,zone,name=pcall(JoinPermanentChannel,wanted(),nil,DEFAULT_CHAT_FRAME:GetID(),1)
        joining=nil
        W.refused=not ok or not zone
        -- 게임의 /참가 명령처럼 참여한 채널을 기본 창의 목록에도 적는다.
        local f=DEFAULT_CHAT_FRAME
        local listed
        for k,n in pairs(f.channelList or {}) do if f.zoneChannelList and f.zoneChannelList[k]==ZONE or word(base(n)) then listed=true end end
        if ok and zone and not listed and word(base(name)) and f.channelList and f.zoneChannelList and #tabs()==0 then
            local i=1
            while f.channelList[i] do i=i+1 end
            f.channelList[i]=base(name);f.zoneChannelList[i]=zone
        end
    end
end
local function safe(s) return (s:gsub("|","||"):gsub("[\r\n]+"," ")) end
function W.show(speaker,line,epoch)
    local frames,id=canvas()
    local place,old=W.place,tail(epoch)
    if old then frames,id,place={DEFAULT_CHAT_FRAME},nil,old.place
    elseif epoch~=W.epoch or #frames==0 then return end
    local c=ChatTypeInfo and (ChatTypeInfo["CHANNEL"..(id or 1)] or ChatTypeInfo.CHANNEL) or {}
    local who=speaker:gsub("|","")
    -- 들어가 있지 않으면 채널 번호와 누르는 링크를 붙이지 않는다. 없는 채널로 글을 쓰게 하지 않는다.
    local head=id and "|Hchannel:CHANNEL:"..id.."|h["..id..". "..W.name:gsub("^General","공개"):gsub("|","").."]|h" or "["..place.."]"
    local msg=head.." [봇] |Hplayer:"..who.."|h["..who.."]|h: "..safe(line)
    for _,f in ipairs(frames) do f:AddMessage(msg,c.r or 1,c.g or .75,c.b or .75) end
end
function W.guild(speaker,line)
    if not IsInGuild() then return end
    local c=ChatTypeInfo and ChatTypeInfo.GUILD or {}
    local who=speaker:gsub("|","")
    local msg="|Hchannel:GUILD|h[길드]|h [봇] |Hplayer:"..who.."|h["..who.."]|h: "..safe(line)
    for i=1,NUM_CHAT_WINDOWS do
        local f=_G["ChatFrame"..i]
        if f and f:IsEventRegistered("CHAT_MSG_GUILD") then f:AddMessage(msg,c.r or .25,c.g or 1,c.b or .25) end
    end
end
