-- Loaded by either package. Exactly one live observer, regardless of TOC order.
local addon=...
local L=EmuCoachBotLocale81
L.owners[addon]=true
if L.active then return end
L.active=true

local function supported()
    local v,b,_,i=GetBuildInfo()
    return v=="5.4.8" and tonumber(b)==18414 and tonumber(i)==50400
end
L.supported=supported

-- Player GUID, not a creature GUID with a similar low word. A name is never proof.
function L.bot(guid,name)
    local people=type(BotChatKRDB)=="table" and BotChatKRDB.human
    if type(people)=="table" and type(name)=="string" and people[name:match("^[^%-]+") or ""] then return false end
    if type(guid)~="string" or not guid:match("^0[xX]0*%x%x%x%x%x%x%x%x$") or #guid>18 then return false end
    local id=tonumber(guid:sub(-8),16)
    return id and id>=400000000 and id<400100000
end

local defaults={}
function L.settings()
    local root=(L.owners.MoP_BotControl_KR and MoPBotControlKRDB) or BotChatKRDB
    if type(root)~="table" then return defaults end
    if type(root.locale81)~="table" then root.locale81={} end
    return root.locale81
end
function L.legacy()
    return IsAddOnLoaded and IsAddOnLoaded("BotChatKR") and not L.owners.BotChatKR
end
local function trim(s) return (s:match("^%s*(.-)%s*$")) end
local function key(s) return (trim(s):lower():gsub("%s+"," "):gsub("%s*:$","")) end
local function wrap(s)
    local lead,body,tail=s:match("^(%s*)(.-)(%s*)$")
    -- Preserve outer markup exactly. Unrecognized inner text stays intact.
    for i=1,6 do
        local icon,rest=body:match("^(|T.-|t%s*)(.+)$")
        local color,inner,finish=body:match("^(|c%x%x%x%x%x%x%x%x)(.-)(|r)$")
        local front,last=body:match("^(.-)(%s*|T[^|]-|t)$")
        if icon then lead,body=lead..icon,rest
        elseif color then lead,body,tail=lead..color,inner,finish..tail
        elseif last then body,tail=front,last..tail
        else break end
    end
    return lead,body,tail
end
local states={on="켜짐",off="꺼짐",active="사용 중",inactive="사용 안 함",
              enabled="사용",disabled="사용 안 함",yes="예",no="아니요",["true"]="예",["false"]="아니요"}
local titles={
    ["playerbot"]="플레이어 봇",["playerbots"]="플레이어 봇",["bot management"]="봇 관리",
    ["manage party"]="파티 관리",["manage selected bot"]="선택한 봇 관리",
    ["bot control"]="봇 제어",["add bot"]="봇 추가",["add bots"]="봇 추가",
    ["select a role"]="역할 선택",["select a specialization"]="전문화 선택",
    ["choose a specialization"]="전문화 선택",["select a class"]="직업 선택",
    ["enter a number"]="숫자를 입력하세요",["enter spell id"]="주문 번호를 입력하세요",
    ["enter a valid number"]="올바른 숫자를 입력하세요",["apply"]="적용",["save"]="저장",
    ["next"]="다음",["previous"]="이전",["close"]="닫기",["cancel"]="취소",
    ["yes"]="예",["no"]="아니요",["back to main menu"]="처음으로",["main menu"]="첫 화면",
    ["are you sure?"]="계속하시겠습니까?",["select a target"]="대상을 선택하세요",
    ["actions"]="행동",["conditions"]="조건",["add action"]="행동 추가",
    ["add condition"]="조건 추가",["remove action"]="행동 삭제",["remove condition"]="조건 삭제",
    ["edit action"]="행동 편집",["edit condition"]="조건 편집",["delete"]="삭제",
}
local classes={}
for name,ko in pairs(L.classes) do classes[name:lower()]=ko end
local function lookup(k,context)
    local label,group=L.menu[k],L.group[k]
    if label then return label,group end
    if context=="spec" or context=="advanced" or context=="role" or context=="selected" then
        local spec=L.spec[k] or L.spec[(k:gsub("%s*[%-%:/]%s*"," "))]
        if spec then return spec,"spec" end
        if classes[k] then return classes[k],"class" end
    end
    if titles[k] then return titles[k],"nav" end
    if context=="advanced" then
        local value=L.advanced[k]
        if value and k:sub(-1)=="|" then value=value.." ("..k:upper()..")" end
        if value then return value,"advanced" end
    end
end
local function stateOf(body)
    local label,start,word,finish=body:match("^(.-)%s*(|c%x%x%x%x%x%x%x%x)%((%a+)%)%s*(|r)$")
    if label and states[key(word)] then return label," "..start.."("..states[key(word)]..")"..finish end
    local head,s=body:match("^(.-)%s*%((.-)%)$")
    if not s then return body,"" end
    local a,b,d=wrap(s)
    local value=states[key(b)]
    if not value then return body,"" end
    return head," ("..a..value..d..")"
end
function L.translate(raw,context)
    if type(raw)~="string" or #raw>2048 then return end
    local prefix,body,suffix=wrap(raw)
    local head,state=stateOf(body)
    local before,plain,after=wrap(head)
    local k=key(plain)
    local ko,group=lookup(k,context)
    local ending=plain:match("(%s*:%s*)$") or ""
    if not ko and context=="advanced" then
        local field,sep,value=plain:match("^([^:|]+)(%s*:%s*)(.+)$")
        if not field then field,sep,value=plain:match("^(.-)(%s+)([%-%+%%%.%d].*)$") end
        if field then
            k=key(field)
            ko,group=lookup(k,context)
            local left,v,right=wrap(value)
            local val=states[key(v)] or L.spec[key(v)] or L.menu[key(v)] or L.advanced[key(v)] or v
            ending=sep..left..val..right
        end
    end
    if ko then return prefix..before..ko..ending..after..state..suffix,k,group end
end
local function formatted(raw,ko)
    local mode=L.settings().mode
    if mode=="original" or not ko then return raw end
    if mode=="both" then return ko.."  ("..raw..")" end
    return ko
end

-- Diagnostics consist only of fixed categories. No raw tokens, GUIDs or message text are kept.
local function missing(kind,text,event)
    local db=L.settings()
    if not db.diagnostic or type(text)~="string" or not text:find("%a") then return end
    local data=type(db.missing)=="table" and db.missing or {}
    db.missing=data
    local tag=text:find("|H",1,true) and "[링크]" or text:find("%d") and "[문구] [숫자]" or
        text:match("%(.+%)") and "[문구] ([상태])" or "[문구]"
    local id=(event or "GOSSIP_SHOW").." · "..kind.." · "..tag
    data[id]=math.min((tonumber(data[id]) or 0)+1,9999)
end
function L.preview()
    local rows={}
    local data=L.settings().missing
    if type(data)~="table" then return "" end
    local owner=L.owners.MoP_BotControl_KR and "봇 제어 1.3.0" or "봇 대화 5.2.0"
    for k,n in pairs(data) do
        rows[#rows+1]=owner.." · "..k.." · "..n.."회"
    end
    table.sort(rows)
    return table.concat(rows,"\n")
end
function L.options(s)
    local d=L.settings()
    if s=="한글" or s=="한국어" then d.mode="ko"
    elseif s=="병기" then d.mode="both"
    elseif s=="원문" then d.mode="original"
    elseif s=="대사 켜기" or s=="대사 끄기" then d.replies=s=="대사 켜기"
    elseif s=="진단 켜기" or s=="진단 끄기" then d.diagnostic=s=="진단 켜기"
    elseif s=="진단 초기화" then d.missing=nil
    else return false end
    return true
end
local requests={
    [".bots addRoleBotsToGroup"]="role",[".bots manageparty"]="party",[".bots manageselectedbot"]="selected"
}
local labels={role="봇 추가",party="파티 관리",selected="선택 봇",spec="전문화",advanced="고급 설정"}
local expected={
    [".bots control follow 1"]="following",[".bots control follow 0"]="stop following",
    [".bots control flee 1"]="fleeing",[".bots control flee 0"]="stop fleeing",
    [".bots control aggressive 1"]="aggressive",[".bots control aggressive 0"]="not aggressive",
    [".bots control attack"]="attack",[".bots addRoleBotsToGroup"]="invite"
}
local waiting,active,lastDraw,systemUntil,systemTag,systemTarget
function L.reset()
    waiting,active,lastDraw=nil,nil,nil
end
function L.observe(cmd,channel)
    if channel~="SAY" or not supported() or type(cmd)~="string" or not cmd:match("^%.bots ") then return end
    L.reset()
    local kind=requests[cmd]
    systemTag=expected[cmd]
    systemTarget=systemTag=="attack" and UnitName("target") or nil
    systemUntil=(kind or systemTag) and GetTime()+6 or nil
    if kind then waiting={kind=kind,expires=GetTime()+8} end
end
local function follow(i)
    -- Blizzard repeats SelectGossipOption after the user accepts a popup.
    if waiting and waiting.pick==i and GetTime()<=waiting.expires then return end
    if not active or GetTime()>active.expires then L.reset();return end
    local k=active.keys[i]
    if not k then L.reset();return end
    local kind=active.kind
    if k=="development" then kind="advanced"
    elseif k=="party management" then kind="party"
    elseif k:match(" by spec$") or k=="talent management" then kind="spec"
    elseif k=="back" then kind=active.parent or kind end
    waiting={kind=kind,expires=GetTime()+8,npc=active.npc,child=true,parent=active.kind,pick=i,label=k}
    active,lastDraw=nil,nil
    systemUntil=GetTime()+6
end
local function safeOptions()
    if not GetGossipOptions then return end
    local ok,items=pcall(function() return {GetGossipOptions()} end)
    if ok and #items>0 and #items%2==0 then return items end
end
local function draw()
    if not (waiting or active) or not supported() then return end
    local req=waiting or active
    local redraw=not waiting
    local target=UnitGUID("npc")
    if GetTime()>req.expires or (req.npc and target~=req.npc) then L.reset();return end
    local options=safeOptions()
    if not options then L.reset();return end
    local fingerprint=table.concat(options,"\001")
    if redraw and req.fingerprint~=fingerprint then L.reset();return end
    local count,seen,keys,translations,summary=0,{},{},{},{}
    for n=1,#options,2 do
        local i=(n+1)/2
        local ko,k,group=L.translate(options[n],req.kind)
        if ko then
            keys[i],translations[i]=k,ko
            if not seen[k] and (group==req.kind or (req.kind=="spec" and group=="class")) then
                seen[k]=true;count=count+1
            end
        end
    end
    if count<(req.child and 1 or 2) then L.reset();return end
    active={kind=req.kind,keys=keys,expires=redraw and req.expires or GetTime()+90,npc=target,
        child=req.child,parent=req.parent,fingerprint=fingerprint}
    waiting=nil
    local legacy=L.legacy()
    for n=1,#options,2 do
        local ko=translations[(n+1)/2]
        if ko then summary[#summary+1]=formatted(options[n],ko)
        elseif not redraw then missing(labels[req.kind],options[n]) end
    end
    if not legacy and GossipFrame then
        local bound=math.min((GossipFrame.buttonIndex or 1)-1,NUMGOSSIPBUTTONS or 32)
        for i=1,bound do
            local b=_G["GossipTitleButton"..i]
            if b and b.type=="Gossip" and b.GetID then
                local id=b:GetID()
                local original=type(id)=="number" and options[2*id-1]
                if original and translations[id] and b:GetText()==original then
                    local new=formatted(original,translations[id])
                    if new~=original then
                        b:SetText(new)
                        if GossipResize then GossipResize(b) end
                    end
                end
            end
        end
        if GossipGreetingText and GossipGreetingText.GetText then
            local s=GossipGreetingText:GetText()
            local ko=L.translate(s,req.kind)
            if ko then GossipGreetingText:SetText(formatted(s,ko))
            elseif not redraw and s and s~=UnitName("npc") then missing("인사말",s) end
        end
    end
    lastDraw=GetTime()
    if L.onMenu and not redraw then L.onMenu(req.kind,summary,legacy) end
end
if GossipFrameOptionsUpdate then hooksecurefunc("GossipFrameOptionsUpdate",draw) end
if SelectGossipOption then hooksecurefunc("SelectGossipOption",follow) end
hooksecurefunc("SendChatMessage",L.observe)
local function popup(which,id,message)
    if L.legacy() or not StaticPopup_Visible or not supported() or not waiting or waiting.pick~=id then return end
    if GetTime()>waiting.expires or (waiting.npc and UnitGUID("npc")~=waiting.npc) then L.reset();return end
    local name,dialog=StaticPopup_Visible(which)
    if not dialog or dialog.data~=id then return end
    local title=_G[name.."Text"]
    if not title then return end
    local raw=title:GetText()
    local ko
    if which=="GOSSIP_ENTER_CODE" then
        local field=L.advanced[waiting.label] or L.menu[waiting.label]
        ko=field and (field.." 입력") or "값을 입력하세요."
    elseif message==raw then
        ko=L.translate(raw,waiting.kind)
    end
    if ko and L.settings().mode~="original" then
        title:SetText(formatted(raw,ko))
        if StaticPopup_Resize then StaticPopup_Resize(dialog,which) end
    elseif not ko then missing("확인창",raw,which) end
end
local watcher=CreateFrame("Frame")
for _,e in ipairs({"GOSSIP_SHOW","GOSSIP_CLOSED","GOSSIP_CONFIRM","GOSSIP_ENTER_CODE","GOSSIP_CONFIRM_CANCEL","PLAYER_ENTERING_WORLD"}) do watcher:RegisterEvent(e) end
watcher:SetScript("OnEvent",function(_,e,...)
    if e=="GOSSIP_CONFIRM" or e=="GOSSIP_ENTER_CODE" then popup(e,...);return end
    if e=="GOSSIP_SHOW" then
        if waiting then draw()
        elseif active and lastDraw and GetTime()-lastDraw>.1 then L.reset() end
    else L.reset() end
end)

local errors={
    ["you do not have permission to use this command."]="이 명령을 사용할 권한이 없습니다.",
    ["you don't have permission to use this command."]="이 명령을 사용할 권한이 없습니다.",
    ["you do not have access to that command."]="이 명령을 사용할 권한이 없습니다.",
    ["there is no such command."]="지원하지 않는 명령입니다.",
    ["there is no such subcommand."]="지원하지 않는 세부 명령입니다.",
    ["invalid argument"]="입력값이 올바르지 않습니다.",
    ["invalid target/source selection."]="대상을 올바르게 선택하세요.",
    ["player not found or is not in a group"]="플레이어를 찾지 못했거나 파티에 속하지 않았습니다.",
    ["you are not in a group."]="파티에 속하지 않았습니다.",
    ["you are not the group leader."]="파티장만 요청할 수 있습니다.",
    ["you must select a player."]="플레이어를 선택하세요.",
    ["please enter a valid number."]=L.reply["please enter a valid number."],
    ["invalid spell id format. please enter a valid number."]=L.reply["invalid spell id format. please enter a valid number."],
}
function L.response(msg,system)
    if type(msg)~="string" or #msg>768 then return end
    local a,b,z=wrap(msg)
    local k=key(b)
    if system then
        if not systemUntil or GetTime()>systemUntil then return end
        if errors[k] then return a..errors[k]..z,"denied" end
        if not systemTag then return end
        local ko,tag,name=L.response(msg,false)
        if tag==systemTag and (tag~="attack" or systemTarget and name==systemTarget) then return ko,tag,name end
        if systemTag=="invite" and tag=="my group is already full" then return ko,tag end
        if systemTag=="attack" and tag=="i'm in combat already" then return ko,tag end
        return
    end
    if L.reply[k] then return a..L.reply[k]..z,k end
    local n=b:match("^Attacking (.+)$")
    if n then return a..n.." 공격!"..z,"attack",n end
    n=b:match("^Inviting (.+) to group$")
    if n then return a..n.." 님을 파티에 초대할게요."..z,"invite",n end
end
L.events={"CHAT_MSG_WHISPER","CHAT_MSG_SAY","CHAT_MSG_YELL","CHAT_MSG_PARTY","CHAT_MSG_PARTY_LEADER",
    "CHAT_MSG_RAID","CHAT_MSG_RAID_LEADER","CHAT_MSG_INSTANCE_CHAT","CHAT_MSG_INSTANCE_CHAT_LEADER","CHAT_MSG_SYSTEM"}
local function filter(_,e,m,who,...)
    if not supported() or L.legacy() or L.settings().replies==false then return false end
    local sys=e=="CHAT_MSG_SYSTEM"
    if not sys and not L.bot(select(10,...),who) then return false end
    local result=L.response(m,sys)
    if result then return false,result,who,... end
    return false
end
for _,e in ipairs(L.events) do ChatFrame_AddMessageEventFilter(e,filter) end
