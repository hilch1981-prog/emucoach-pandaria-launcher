-- Loaded by either package. Exactly one live observer, regardless of TOC order.
local addon=...
local L=EmuCoachBotLocale81
L.owners[addon]=true
-- EmuCoach 8.1 sends player GUIDs with a 0x07000000 high word on the
-- Korean realm. Parse only the low word as a number (Lua 5.1 doubles).
-- Keep old zero-prefix clients working without accepting creature GUIDs.
if not L.playerID then
    function L.playerID(guid)
        if type(guid)~="string" or #guid>18 then return end
        local high,low=guid:match("^0[xX](%x*)(%x%x%x%x%x%x%x%x)$")
        if not high or not (high:match("^0*$") or high=="07000000" or high=="7000000") then return end
        return tonumber(low,16)
    end
    function L.bot(guid,name)
        local people=type(BotChatKRDB)=="table" and BotChatKRDB.human
        if type(people)=="table" and type(name)=="string" and people[name:match("^[^%-]+") or ""] then return false end
        local id=L.playerID(guid)
        return id~=nil and id>=400000000 and id<400100000
    end
end
if L.active then return end
L.active=true
L.menuRevision=2

local function supported()
    local v,b,_,i=GetBuildInfo()
    return v=="5.4.8" and tonumber(b)==18414 and tonumber(i)==50400
end
L.supported=supported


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
    local gear,mode=body:match("^(.-)%s+(%a+)$")
    if gear and key(gear)=="pvp gear" and states[key(mode)] then return gear," ("..states[key(mode)]..")" end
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
    local owner=L.owners.MoP_BotControl_KR and "봇 제어 1.6.0" or "봇 대화 5.5.0"
    for k,n in pairs(data) do
        rows[#rows+1]=owner.." · "..k.." · "..n.."회"
    end
    table.sort(rows)
    return table.concat(rows,"\n")
end
-- 짧은 끄기 말. 문장 전체가 아래 낱말로만 이루어질 때만 명령이 된다.
local topics={{"후퇴","fleeOff"},{"따라오기","followOff"},{"따라다니기","followOff"},{"따라다니","followOff"},
    {"따라오","followOff"},{"따라와","followOff"},{"선공","aggroOff"},{"공격태세","aggroOff"}}
local offs={"꺼","끄기","끄자","끄","끔","그만","멈춰","멈추","중지","중단","정지","종료","끝","해제","취소","풀어","풀기","풀자","풀","금지"}
local nots={"하지마","하지말","지마","지말","말고","말자"}
local fills={"해줘","해주세요","하자","하세요","해","하기","좀","줘","주세요","줘요","줄래","세요","요","라","자","이제","다들","다","모두","전부","빨리","제발","지금","봐","봐요"}
local lead={"이제","다들","모두","전부","빨리","제발","지금","봇들","봇","얘들아","그만","좀"}
local function starts(s,w) return s:sub(1,#w)==w end
-- 끄라는 낱말은 꼭 하나여야 한다. 취소 금지, 그만 꺼, 끄지 마처럼 겹치면 뜻이 뒤집힐 수 있다.
local function rest(s,off)
    if s=="" then return off end
    if not off then
        for _,list in ipairs({offs,nots}) do
            for _,w in ipairs(list) do if starts(s,w) and rest(s:sub(#w+1),true) then return true end end
        end
    end
    for _,w in ipairs(fills) do if starts(s,w) and rest(s:sub(#w+1),off) then return true end end
    return false
end
local function flat(text)
    return (text:gsub("%s+",""):gsub("…",""):gsub("ㅡ",""):gsub("[~!%.,;]+",""))
end
function L.off(text)
    if type(text)~="string" or #text>90 or text:find("?",1,true) or text:find("？",1,true) then return end
    local s=flat(text)
    local stop=false
    local again=true
    while again do
        again=false
        for _,w in ipairs(lead) do
            if starts(s,w) then s=s:sub(#w+1);stop=stop or w=="그만";again=true;break end
        end
    end
    for _,t in ipairs(topics) do
        if starts(s,t[1]) then
            local tail=s:sub(#t[1]+1)
            for _,w in ipairs({"","를","을","는","은","도"}) do
                if starts(tail,w) and rest(tail:sub(#w+1),stop) then return t[2] end
            end
        end
    end
end
-- 알아듣지 못한 지시에 붙이는 안내. 끄려는 사람에게 ‘후퇴’를 치라고 하지 않는다.
function L.hint(text)
    if type(text)~="string" or text:find("?",1,true) or text:find("？",1,true) then return end
    for _,w in ipairs({"았","었","했","워","졌","껐","켰","됐","줬","렸","났"}) do if text:find(w,1,true) then return end end
    local s=flat(text)
    local function has(...)
        for i=1,select("#",...) do if s:find(select(i,...),1,true) then return true end end
    end
    local no=has("지마","지말","말고","말아","말자","금지")
    -- 끄지 마, 취소 금지: 그대로 두라는 말이므로 끄는 법을 알려 주지 않는다.
    if no and has("꺼","끄","해제","취소","풀","멈","그만","중지","중단","정지","종료","끝") then return end
    if has("취소") and has("꺼","끄","해제") then return end
    local off=no or has("꺼","끄","끔","그만","해제","취소","풀","멈","중지","중단","정지","종료","끝")
    if has("후퇴") then return off and "후퇴를 끄려면 ‘후퇴 꺼’라고만 말해 주세요." or "‘후퇴’ 또는 ‘후퇴 꺼’라고만 말해 주세요." end
    if has("따라") then return off and "따라오기를 끄려면 ‘따라오기 꺼’라고만 말해 주세요." or "‘따라와’ 또는 ‘따라오기 꺼’라고만 말해 주세요." end
    if has("선공","공격태세") then return off and "선공을 끄려면 ‘선공 꺼’라고만 말해 주세요." or "‘선공 켜’ 또는 ‘선공 꺼’라고만 말해 주세요." end
    if has("멈춰","기다려") then return "쉬게 하려면 ‘쉬자’라고만 말해 주세요." end
    if has("공격") and off then return "싸움을 멈추려면 ‘후퇴’라고만 말해 주세요." end
    if has("공격") then return "공격하려면 적을 고르고 ‘공격’이라고만 말해 주세요." end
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
-- Order of menu events, for finding a missed translation. Fixed words and counts only.
local function trace(what)
    local db=L.settings()
    local log=type(db.trace)=="table" and db.trace or {}
    db.trace=log
    log[#log+1]=("%.2f %s w=%s a=%s"):format(GetTime(),what,waiting and waiting.kind or "-",active and active.kind or "-")
    while #log>80 do table.remove(log,1) end
end
function L.reset()
    waiting,active,lastDraw=nil,nil,nil
end
function L.observe(cmd,channel)
    if channel~="SAY" or not supported() or type(cmd)~="string" or not cmd:match("^%.bots ") then return end
    L.reset()
    local kind=requests[cmd]
    systemTag=expected[cmd] or cmd:match("^%.bots control botcast ") and "cast" or nil
    systemTarget=systemTag=="attack" and UnitName("target") or nil
    systemUntil=(kind or systemTag) and GetTime()+6 or nil
    if kind then waiting={kind=kind,expires=GetTime()+8,bot=kind=="selected" and UnitGUID("target") or nil} end
end
local function follow(i)
    trace("pick "..tostring(i))
    -- Blizzard repeats SelectGossipOption after the user accepts a popup.
    if waiting and waiting.pick==i and GetTime()<=waiting.expires then return end
    if not active or GetTime()>active.expires then L.reset();return end
    local k=active.keys[i]
    if not k then L.reset();return end
    local kind=active.kind
    if k=="development" then kind="advanced"
    elseif k=="party management" then kind="role"
    elseif k:match(" by spec$") or k=="talent management" then kind="spec"
    elseif k=="back" then kind=kind=="role" and "party" or active.parent or kind end
    local menu=active
    if L.onPick then L.onPick(menu.kind,k,menu.bot,menu.role,kind) end
    -- 여기서 다른 요청을 보냈으면 이 메뉴는 이미 끝났다.
    if active~=menu then return end
    local role=active.role
    if active.kind=="role" and kind=="spec" then role=k end
    if kind~="spec" then role=nil end
    waiting={kind=kind,expires=GetTime()+8,npc=active.npc,child=true,parent=kind==active.kind and active.parent or active.kind,
        pick=i,label=k,bot=active.bot,role=role}
    active,lastDraw=nil,nil
    systemUntil=GetTime()+6
end
local function safeOptions()
    if not GetGossipOptions then return end
    local ok,items=pcall(function() return {GetGossipOptions()} end)
    if ok and #items>0 and #items%2==0 then return items end
end
-- The window title of a bot menu is the player, or a bot. Its options are then
-- enough to know the page, however it was opened and whatever closed before it.
local function recognize(options)
    local npc,name=UnitGUID("npc"),UnitName("npc")
    local own=(npc and (npc==UnitGUID("player") or L.bot(npc,name))) or (name and name==UnitName("player"))
    if npc and not own then return end
    local best,top,most
    for _,kind in ipairs({"party","role","selected","spec","advanced"}) do
        local known,hits,seen=0,0,{}
        for n=1,#options,2 do
            local ko,k,group=L.translate(options[n],kind)
            if ko then
                known=known+1
                if not seen[k] and (group==kind or (kind=="spec" and group=="class")) then seen[k]=true;hits=hits+1 end
            end
        end
        if (own and hits>0 or hits>4 and known==#options/2) and (not best or hits>top or hits==top and known>most) then
            best,top,most=kind,hits,known
        end
    end
    return best
end
local function paint(options,translations,kind)
    local changed=0
    if L.legacy() or not GossipFrame then return changed end
    local bound=math.min((GossipFrame.buttonIndex or 1)-1,NUMGOSSIPBUTTONS or 32)
    for i=1,bound do
        local b=_G["GossipTitleButton"..i]
        if b and b.type=="Gossip" and b.GetID then
            local id=b:GetID()
            local original=type(id)=="number" and options[2*id-1]
            if original and translations[id] and b:GetText()==original then
                local new=formatted(original,translations[id])
                if new~=original then
                    b:SetText(new);changed=changed+1
                    if GossipResize then GossipResize(b) end
                end
            end
        end
    end
    if GossipGreetingText and GossipGreetingText.GetText then
        local s=GossipGreetingText:GetText()
        local ko=L.translate(s,kind)
        if ko and formatted(s,ko)~=s then GossipGreetingText:SetText(formatted(s,ko)) end
    end
    return changed
end
local function attempt(req,redraw,options)
    local target=UnitGUID("npc")
    if GetTime()>req.expires or (req.npc and target~=req.npc) or
       (req.closed and target and target~=req.npc and target~=UnitGUID("player")) or
       (req.bot and req.bot~=UnitGUID("target")) then return end
    local fingerprint=table.concat(options,"\001")
    if redraw and req.fingerprint~=fingerprint then return end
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
    local emptyTalent=req.child and req.label=="talent management" and #options==2 and keys[1]=="back"
    if count<(req.child and 1 or 2) and not emptyTalent then return end
    active={kind=req.kind,keys=keys,expires=redraw and req.expires or GetTime()+90,npc=target,
        child=req.child,parent=req.parent,fingerprint=fingerprint,translations=translations,bot=req.bot,role=req.role,label=req.label}
    waiting=nil
    local legacy=L.legacy()
    for n=1,#options,2 do
        local ko=translations[(n+1)/2]
        if ko then summary[#summary+1]=formatted(options[n],ko)
        elseif not redraw then missing(labels[req.kind],options[n]) end
    end
    local changed=paint(options,translations,req.kind)
    if not redraw and not legacy and GossipGreetingText and GossipGreetingText.GetText then
        local s=GossipGreetingText:GetText()
        if s and s~=UnitName("npc") and s:find("%a") and not L.translate(s,req.kind) then missing("인사말",s) end
    end
    lastDraw=GetTime()
    if L.onMenu and not redraw and not req.found then
        local flags={}
        if req.kind=="selected" and req.bot then
            for i,k in pairs(keys) do
                if k=="aggressive" or k=="follow" or k=="flee" then
                    local plain=options[2*i-1]:lower():gsub("|c%x%x%x%x%x%x%x%x",""):gsub("|r","")
                    local value=plain:match("%((%a+)%)%s*$")
                    if value=="on" or value=="off" then flags[k]=value=="on" end
                end
            end
        end
        L.onMenu(req.kind,summary,legacy,req.bot,flags)
    end
    if not redraw or changed>0 then trace((req.found and "found " or "drawn ")..changed.."/"..#options/2) end
    return true
end
local function draw()
    if not supported() then return end
    local options=safeOptions()
    if options and (waiting or active) and attempt(waiting or active,not waiting,options) then return end
    if waiting or active then trace("missed");L.reset() end
    local kind=options and recognize(options)
    if kind then attempt({kind=kind,expires=GetTime()+90,child=true,found=true},false,options) end
end
if GossipFrameOptionsUpdate then hooksecurefunc("GossipFrameOptionsUpdate",draw) end
if SelectGossipOption then hooksecurefunc("SelectGossipOption",follow) end
hooksecurefunc("SendChatMessage",L.observe)
local function popup(which,id,message)
    if L.legacy() or not StaticPopup_Visible or not supported() or not waiting or waiting.closed or waiting.pick~=id then return end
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
-- Another redraw or a late event can put the English text back, so keep checking
-- while the window is visible. It only relabels; options are never selected here.
local skipped
if GossipFrame then
    local due=0
    CreateFrame("Frame",nil,GossipFrame):SetScript("OnUpdate",function(_,dt)
        due=due-dt
        if due>0 then return end
        due=.1
        if not supported() or waiting and GetTime()<=waiting.expires then return end
        local options=safeOptions()
        if not options then return end
        local fingerprint=table.concat(options,"\001")
        if active and active.fingerprint==fingerprint then
            active.expires=GetTime()+90
            local n=paint(options,active.translations,active.kind)
            if n>0 then trace("repaired "..n) end
        elseif skipped~=fingerprint then
            draw()
            skipped=not active and fingerprint or nil
        end
    end)
end
local watcher=CreateFrame("Frame")
for _,e in ipairs({"GOSSIP_SHOW","GOSSIP_CLOSED","GOSSIP_CONFIRM","GOSSIP_ENTER_CODE","GOSSIP_CONFIRM_CANCEL","PLAYER_ENTERING_WORLD"}) do watcher:RegisterEvent(e) end
watcher:SetScript("OnEvent",function(_,e,...)
    if e~="PLAYER_ENTERING_WORLD" then trace(e) end
    -- 18414 reports this inside every SelectGossipOption call, before our post-hook.
    -- Treating it as a cancelled menu lost the page the player had just used.
    if e=="GOSSIP_CONFIRM_CANCEL" then return end
    if e=="GOSSIP_CONFIRM" or e=="GOSSIP_ENTER_CODE" then popup(e,...);return end
    -- This core sends CLOSE followed by SHOW even for a child page. Keep
    -- only a known, explicitly selected transition for a short round trip.
    -- GossipFrame's OnHide then calls CloseGossip, so the event arrives twice.
    if e=="GOSSIP_CLOSED" and waiting and waiting.child then
        if not waiting.closed then
            waiting.closed=true
            waiting.expires=math.min(waiting.expires,GetTime()+2)
        end
        return
    end
    if e=="GOSSIP_SHOW" then
        skipped=nil
        if not waiting and active and lastDraw and GetTime()-lastDraw>.1 then L.reset() end
        if waiting or not active then draw() end
    else L.reset() end
end)

local errors={
    ["you do not have permission to use this command."]="이 명령을 사용할 권한이 없습니다.",
    ["you don't have permission to use this command."]="이 명령을 사용할 권한이 없습니다.",
    ["you do not have access to that command."]="이 명령을 사용할 권한이 없습니다.",
    ["there is no such command."]="지원하지 않는 명령입니다.",
    ["there is no such subcommand."]="지원하지 않는 세부 명령입니다.",
    ["incorrect syntax."]="대상과 봇 명령을 확인하세요.",
    ["incorrect syntax"]="대상과 봇 명령을 확인하세요.",
    ["incorrect values."]="봇이 배우지 않았거나 지금 쓸 수 없는 주문입니다.",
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
    n=b:match("^loaded (%d+) actions from the db$")
    if n then return a.."행동 "..n.."개를 불러왔어요."..z,"loaded" end
    -- Movement reports end in zone numbers or coordinates: keep those.
    for _,v in ipairs(L.route) do
        if k:sub(1,#v[1])==v[1] then
            local rest={}
            for x in b:sub(#v[1]+1):gmatch("%-?%d[%d%.]*") do rest[#rest+1]=x end
            return a..v[2]..(#rest>0 and " ("..table.concat(rest,", ")..")" or "")..z,"route"
        end
    end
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
-- Speech bubbles are unnamed WorldFrame children that ignore the chat filters.
-- Relabel only the exact sentence that a party bot has just said.
if WorldFrame then
    local said,untilAt,due={},0,0
    local function relabel(...)
        for i=1,select("#",...) do
            local f=select(i,...)
            local back=not f:GetName() and f:IsShown() and f.GetBackdrop and f:GetBackdrop()
            if back and type(back.bgFile)=="string" and back.bgFile:find("ChatBubble",1,true) then
                for n=1,f:GetNumRegions() do
                    local r=select(n,f:GetRegions())
                    local ko=r:GetObjectType()=="FontString" and said[r:GetText() or ""]
                    if ko then
                        r:SetText(ko)
                        -- The bubble was sized for the English text.
                        if r.GetStringWidth then r:SetWidth(math.max(r:GetWidth(),math.min(r:GetStringWidth()+4,300))) end
                    end
                end
            end
        end
    end
    local bubbles=CreateFrame("Frame")
    for _,e in ipairs({"CHAT_MSG_SAY","CHAT_MSG_YELL","CHAT_MSG_PARTY","CHAT_MSG_PARTY_LEADER"}) do bubbles:RegisterEvent(e) end
    bubbles:SetScript("OnEvent",function(_,_,m,who,...)
        if not supported() or L.legacy() or L.settings().replies==false or not L.bot(select(10,...),who) then return end
        local ko=L.response(m,false)
        if not ko then return end
        if GetTime()>untilAt then said={} end
        said[m]=ko;untilAt=GetTime()+2;due=0
    end)
    bubbles:SetScript("OnUpdate",function(_,dt)
        if GetTime()>untilAt then return end
        due=due-dt
        if due<=0 then due=.05;relabel(WorldFrame:GetChildren()) end
    end)
end
