-- A named, non-zone channel. Only the game handles player traffic.
local _,B=...
local NAME="공쳇"
local W={epoch=0,name=NAME}
B.world=W
local function slot()
    if not GetChannelName then return end
    -- A numeric slot can change after reconnect. Never infer membership from a slot alone.
    for i=1,MAX_WOW_CHAT_CHANNELS or 10 do
        local id,name=GetChannelName(i)
        if id==i and name==NAME then return i end
    end
end
local function tabs()
    local frames={}
    for i=1,NUM_CHAT_WINDOWS do
        local f=_G["ChatFrame"..i]
        if f and f.channelList and f:IsEventRegistered("CHAT_MSG_CHANNEL") then
            for k,n in pairs(f.channelList) do
                local zone=f.zoneChannelList and f.zoneChannelList[k]
                if n==NAME and (zone==nil or zone==0) then frames[#frames+1]=f;break end
            end
        end
    end
    return frames
end
function W.check()
    local id=slot()
    if W.id~=id then
        W.id=id;W.epoch=W.epoch+1
        W.received=nil;W.echo=nil
    end
    if W.left then return nil,{} end
    return id,id and tabs() or {}
end
function W.ready()
    local id,frames=W.check()
    return id and #frames>0
end
function W.incoming(zone,n,name,guid)
    local id=W.check()
    if not id or zone~=0 or name~=NAME or id~=n then return false end
    if guid and guid~="" then
        if guid==UnitGUID("player") then W.echo=true
        else W.received=true end
    end
    return true
end
function W.summary()
    local id,frames=W.check()
    local msg=id and (id..". 공쳇 참여 중 · 표시 탭 "..#frames.."개") or "공쳇 참여 미확인"
    if id and #frames>0 then
        msg=msg.." · /"..id.." 로 입력 · "..(W.received and "채널 글 수신 확인" or W.echo and "내 글만 수신" or "수신 미확인")
    elseif not id and W.failure then msg=msg.." · "..W.failure end
    return msg.." · 자동 참여 "..(W.pref.auto and "켜짐" or "꺼짐")
end
local function clear()
    W.due=nil;W.deadline=nil;W.manual=nil;W.attach=nil
end
function W.stop(left)
    clear()
    W.pref.auto=false
    if left then W.epoch=W.epoch+1;W.left=true;W.received=nil;W.echo=nil end
end
function W.start(manual)
    if not B.db.on or not EmuCoachBotLocale81.supported() then return end
    if manual then W.pref.auto=true;W.left=nil end
    if not W.pref.auto then return end
    if W.deadline or W.due then
        if manual then W.manual=true end
        return
    end
    if not manual and W.tried and W.tried>=2 then return end
    if manual then W.tried=0 end
    W.due=GetTime()+(manual and 0 or 2)
    W.manual=manual
end
function W.login()
    local d=type(BotChatKRChannel81)=="table" and BotChatKRChannel81 or {}
    BotChatKRChannel81=d;W.pref=d
    if d.auto==nil then d.auto=true end
    W.tried=0
    W.start(false)
end
function W.off()
    clear()
    W.epoch=W.epoch+1
end
function W.notice(what,zone,id,name)
    if name~=NAME or zone~=0 then return end
    if what=="YOU_LEFT" then
        W.stop(true)
        B.notice("공쳇에서 나왔습니다. 자동 참여도 껐습니다. /봇대화 복구 로 다시 참여하세요.")
    elseif what=="YOU_JOINED" then
        W.left=nil;W.check()
    elseif what=="WRONG_PASSWORD" or what=="BANNED" or what=="CHANNEL_FULL" or what=="INVALID_NAME" then
        W.failure="가입 거절 · 채널 설정을 확인하세요."
        clear()
    end
end
local function attach()
    if not DEFAULT_CHAT_FRAME then return end
    -- JoinPermanentChannel can already have updated the persistent window list.
    -- Mirror only the matching entry. Never replace other tabs or chat settings.
    if GetChatWindowChannels and DEFAULT_CHAT_FRAME.channelList and DEFAULT_CHAT_FRAME.zoneChannelList then
        local f=DEFAULT_CHAT_FRAME
        local saved={GetChatWindowChannels(f:GetID())}
        for i=1,#saved,2 do
            if saved[i]==NAME and saved[i+1]==0 then
                for _,value in pairs(f.channelList) do if value==NAME then return end end
                local at=1
                while f.channelList[at] do at=at+1 end
                f.channelList[at]=NAME;f.zoneChannelList[at]=0
                return
            end
        end
    end
    if ChatFrame_AddChannel then pcall(ChatFrame_AddChannel,DEFAULT_CHAT_FRAME,NAME) end
end
function W.tick(t)
    if not B.db.on or not W.pref.auto or (not W.deadline and not W.due) then return end
    if W.due and t<W.due then return end
    local id,frames=W.check()
    if id then
        if #frames==0 and (W.manual or not W.pref.seen) and not W.attach then
            W.attach=true;attach();frames=tabs()
        end
        if #frames>0 then
            W.pref.seen=true
            if W.manual then B.notice("공쳇 참여와 표시 탭 확인 · /"..id.." 로 입력하세요.") end
        else B.notice("공쳇 참여 중 · 표시 탭 0개 · 원하는 탭의 채널 설정 또는 /봇대화 복구 를 확인하세요.") end
        W.tried=0;W.failure=nil;clear();return
    end
    if W.deadline then
        if t<W.deadline then return end
        W.deadline=nil
        if W.tried<2 then W.due=t+5;return end
        clear()
        B.notice("공쳇 참여 미확인 · 자동 재시도를 마쳤습니다. /봇대화 상태 로 확인하세요.")
        return
    end
    W.tried=W.tried+1;W.due=nil;W.deadline=t+8
    if not DEFAULT_CHAT_FRAME or not JoinPermanentChannel then W.failure="채널 기능 없음";clear();return end
    local ok,kind=pcall(JoinPermanentChannel,NAME,nil,DEFAULT_CHAT_FRAME:GetID(),1)
    -- Zero is the valid zone id for a custom channel. The return value is not confirmation.
    if not ok or kind==nil or kind==false then W.failure="가입 요청 실패" end
end
local function safe(s) return (s:gsub("|","||"):gsub("[\r\n]+"," ")) end
function W.show(speaker,line,epoch)
    local id,frames=W.check()
    if not id or epoch~=W.epoch or #frames==0 then return end
    local msg="|cff85c6dc["..id..". 공쳇]|r |cffb0d790[봇 · 내 화면]|r |cffffd79c"..safe(speaker).."|r  "..safe(line)
    for _,f in ipairs(frames) do f:AddMessage(msg) end
end
function W.guild(speaker,line)
    if not IsInGuild() then return end
    local msg="|cff72d68e[길드 · 봇 · 내 화면]|r "..safe(speaker).."  "..safe(line)
    for i=1,NUM_CHAT_WINDOWS do
        local f=_G["ChatFrame"..i]
        if f and f:IsEventRegistered("CHAT_MSG_GUILD") then f:AddMessage(msg) end
    end
end
