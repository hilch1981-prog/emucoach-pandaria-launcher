local A=GMMPanda;local N=A.UI
-- The ordinary command log is shared, newest first and only 30 entries long.
-- Keep a separate stack of numeric waypoints per character, oldest first.
local function point(x,y,z,map,o)
 x,y,z,map,o=tonumber(x),tonumber(y),tonumber(z),tonumber(map),tonumber(o)or 0
 if not x or not y or not z or not map or map<0 or map>65535 or map%1~=0
   or math.abs(x)>17067 or math.abs(y)>17067 or math.abs(z)>100000 then return end
 return {x=x,y=y,z=z,map=map,o=math.abs(o)<7 and o or 0}
end
local function xyz(command)
 local x,y,z,m,o=command:match('^%.go%s+xyz%s+([%d%.%-]+)%s+([%d%.%-]+)%s+([%d%.%-]+)%s+(%d+)%s*([%d%.%-]*)%s*$')
 return point(x,y,z,m,o)
end
local function near(a,b,r)
 return a and b and a.map==b.map and a.x and b.x and
  (a.x-b.x)^2+(a.y-b.y)^2<=r*r and (not a.z or not b.z or math.abs(a.z-b.z)<=r)
end
local function island(p)
 return p and p.map==1 and math.abs(p.x-16222.1)<3 and math.abs(p.y-16252.1)<3
end
local function push(list,p)
 if near(list[#list],p,1)then list[#list]=p;return end
 list[#list+1]=p
 if #list>200 then table.remove(list,1)end
end
local function importLog(list)
 -- Old .recall / .appear commands have no stable coordinates. Never replay
 -- a player name or an arbitrary command stored by an older addon version.
 local rows={}
 local function collect(r)
  if type(r)~='table'or type(r.command)~='string'then return end
  local p=xyz(r.command:lower())
  if p then p.time=tonumber(r.time)or 0;p.seq=#rows+1;rows[p.seq]=p end
 end
 local h=GMMPandaDB.history
 for i=#h,1,-1 do collect(h[i])end
 for _,r in ipairs(GMMPandaDiagnostics.questTravelHistory or {})do
  if r.status=='arrived'or r.status=='nearby'then collect(r)end
 end
 table.sort(rows,function(a,b)return a.time<b.time or a.time==b.time and a.seq<b.seq end)
 for _,p in ipairs(rows)do p.seq=nil;push(list,p)end
end
local function travelLog()
 local guid=UnitGUID and UnitGUID('player')
 if not guid then return end
 local db=GMMPandaDB
 db.travelLogs=db.travelLogs or {}
 local key=GetRealmName()..':'..guid
 local log=db.travelLogs[key]
 if not log then
  log={steps={}};db.travelLogs[key]=log
  if not db.travelLogImported then
   importLog(log.steps);db.travelLogImported=true
  end
 end
 return log
end
A:On('PLAYER_LOGIN',travelLog)
local function position()
 local x,y,z,map=A:Position()
 return {x=x,y=y,z=z,map=map}
end
local function nextStep(log,here)
 local steps=log.steps
 local i=#steps
 while i>0 and (near(here,steps[i],1)or here.map==1 and not here.x and island(steps[i])and A:AtGMIsland())do i=i-1 end
 return i,steps[i]
end
local flight,gate
function A:EntryBusy()return gate~=nil end
local function status(key,notify)
 local text=A:L(key)
 local f=A.frames.Travel
 if f and f.note then f.note:SetText(text)end
 if notify then A:Print(text,true)end
end
-- A stock 8.1 instance still enforces access requirements for .go xyz.
-- Query the server before changing GM mode. A saved toggle is not proof.
local function owner()
 local guid=UnitGUID('player')
 return guid and GetRealmName()..':'..guid
end
-- Only an ordinary party that existed when the difficulty was clicked.
-- The bot GUID interval is specific to EmuCoach 8.1. Never take leadership
-- from another player, or act on a replacement in a reused party slot.
local partyTrip
local function botGUID(guid)
 local low=type(guid)=='string' and tonumber(guid:sub(-8),16)
 return low and low>=400000000 and low<400100000
end
local function normalParty()
 if not IsInGroup() or IsInRaid()then return false end
 -- EmuCoach also creates all-bot parties through the dungeon finder.
 -- Never include a human stranger from automatic matchmaking.
 if IsPartyLFG and IsPartyLFG() then
  for i=1,GetNumSubgroupMembers()do if not botGUID(UnitGUID('party'..i))then return false end end
 end
 return true
end
local function partySlot(guid)
 for i=1,4 do
  local unit='party'..i
  if UnitGUID(unit)==guid then return unit end
 end
end
local function giveBack()
 local db=GMMPandaDB.leadRestore
 local key=owner()
 local guid=db and key and db[key]
 if not guid then return end
 local unit=partySlot(guid)
 if not normalParty() or not unit or not botGUID(guid) or not UnitIsGroupLeader('player') then
  db[key]=nil;return
 end
 if UnitIsConnected(unit) then PromoteToLeader(unit)end
 A:After(2,function()
  if db[key]~=guid then return end
  if UnitIsGroupLeader('player') and partySlot(guid) then status('trLeadFail',true)
  else db[key]=nil end
 end)
end
local function endParty(p,reason)
 if not p or p~=partyTrip then return end
 partyTrip=nil
 if p.lead then giveBack()end
 if reason then status(reason,true)end
end
A:On('PLAYER_LOGIN',function()
 if GMMPandaDB.leadRestore then A:After(1.5,giveBack)end
end)
A:On('PLAYER_LOGOUT',function()endParty(partyTrip)end)
local function unchanged(p)
 if p~=partyTrip or p.token~=A.travelToken or not normalParty() or UnitAffectingCombat('player')
  or UnitIsDeadOrGhost('player') or GetNumSubgroupMembers()~=#p.members then return false end
 for _,m in ipairs(p.members)do
  local u=partySlot(m.guid)
  if not u or UnitName(u)~=m.name then return false end
 end
 return true
end
local function beginParty(token,proceed)
 if not normalParty() or not owner() or not A:ValidName(A:PlayerName())then status('trPartyStop',true);return end
 local p={token=token,members={}}
 local bots=true
 for i=1,GetNumSubgroupMembers()do
  local u='party'..i
  local guid=UnitGUID(u)
  local name,realm=UnitName(u)
  if not guid or not A:ValidName(name) or (realm and realm~=''and realm~=GetRealmName())then status('trPartyStop',true);return end
  if not botGUID(guid)then bots=false end
  if UnitIsGroupLeader(u)then p.lead=guid end
  p.members[#p.members+1]={guid=guid,name=name,online=UnitIsConnected(u)}
 end
 if #p.members==0 or #p.members>4 then status('trPartyStop',true);return end
 if UnitIsGroupLeader('player')then p.lead=nil
 elseif not p.lead or not bots or not PromoteToLeader then status('trLeader',true);return end
 partyTrip=p
 A:After(35,function()endParty(p,'trPartyStop')end)
 if not p.lead then return proceed(p)end
 GMMPandaDB.leadRestore=GMMPandaDB.leadRestore or {}
 GMMPandaDB.leadRestore[owner()]=p.lead
 status('trBotLead')
 A:Send('.group leader '..A:PlayerName())
 local function wait(n)
  if not unchanged(p)then endParty(p,'trPartyStop');return end
  if UnitIsGroupLeader('player')then return proceed(p)end
  if n==0 then endParty(p,'trLeader');return end
  A:After(.2,function()wait(n-1)end)
 end
 wait(18)
end
local function gather(p,map,diff)
 if not p or p~=partyTrip then return end
 p.inside=true
 status('trPartyWait')
 local function step(i)
  if p~=partyTrip then return end
  local _,kind,mode,_,_,_,_,now=GetInstanceInfo()
  if not unchanged(p) or not UnitIsGroupLeader('player') or kind~='party' or now~=map or mode~=diff then
   endParty(p,'trPartyStop');return
  end
  local here=1
  for j,m in ipairs(p.members)do
   local u=partySlot(m.guid)
   if UnitIsVisible(u) and CheckInteractDistance(u,4) then
    here=here+1
   elseif i==j and m.online and UnitIsConnected(u) and not UnitIsDeadOrGhost(u)
     and not UnitAffectingCombat(u) and not UnitOnTaxi(u) then
    A:Send('.summon '..m.name)
   end
  end
  local total=1+#p.members
  if here==total or i>=#p.members+16 then
   local text=A:L(here==total and 'trTogether' or 'trPartial'):format(here,total)
   local f=A.frames.Travel
   if f and f.note then f.note:SetText(text)end
   A:Print(text,here<total)
   endParty(p);return
  end
  A:After(i<=#p.members and .35 or .5,function()step(i+1)end)
 end
 A:After(.65,function()step(1)end)
end
A:On('PLAYER_LEAVING_WORLD',function()
 if partyTrip and partyTrip.inside then endParty(partyTrip)end
end)
local function restore(g)
 if not g or gate~=g or g.phase=='restore'then return end
 if not g.changed then gate=nil;return end
 g.phase='restore'
 SendChatMessage('.gm off','SAY')
 A:After(2,function()
  if gate~=g then return end
  SendChatMessage('.gm off','SAY')
  A:After(2,function()
   if gate==g then gate=nil;status('trRestoreFail',true)end
  end)
 end)
end
local function abort(g)
 if gate~=g then return end
 restore(g);endParty(g.party);status('trFailed',true)
end
local function modeReply(msg,alternate)
 local g=gate
 if not g then return end
 local text=A:Trim(type(msg)=='string' and msg or alternate):gsub('|c%x%x%x%x%x%x%x%x',''):gsub('|r',''):lower()
 local on=text=='gm mode is on'or text=='gm 모드: 켬'
 if not on and text~='gm mode is off' and text~='gm 모드: 끔'then return end
 A.toggles.gm=on
 if g.phase=='restore'then
  if not on then GMMPandaDB.entryRestore[g.owner]=nil;gate=nil end
  return
 end
 if g.phase=='query' and not on then
  g.phase='enabling';g.changed=true
  GMMPandaDB.entryRestore=GMMPandaDB.entryRestore or {}
  GMMPandaDB.entryRestore[g.owner]=true
  SendChatMessage('.gm on','SAY')
 elseif on and (g.phase=='query'or g.phase=='enabling')then
  g.phase='moving'
  A:After(0,function()
   if gate~=g or g.phase~='moving'then return end
   local ok,result=pcall(g.send)
   if not ok or not result then abort(g)end
   if not ok then A:Error(result)end
  end)
 end
end
for _,event in ipairs({'CHAT_MSG_SYSTEM','UI_INFO_MESSAGE','UI_ERROR_MESSAGE'})do A:On(event,modeReply)end
A:On('PLAYER_LOGIN',function()
 local key=owner()
 if key and GMMPandaDB.entryRestore and GMMPandaDB.entryRestore[key]then
  gate={owner=key,changed=true};restore(gate)
 end
end)
A:On('PLAYER_LOGOUT',function()restore(gate)end)
local function directRequest(send,p)
 local key=owner()
 if A.ViewBusy and A:ViewBusy()then endParty(p);status('trCheck');return end
 if not key or gate or GMMPandaDB.entryRestore and GMMPandaDB.entryRestore[key]then endParty(p);status('trFailed',true);return end
 local g={phase='query',owner=key,send=send,party=p}
 gate=g;status('trCheck')
 A:After(5,function()
  if gate==g and g.phase=='query'then gate=nil;endParty(g.party);status('staffViewLimit',true)
  elseif gate==g and g.phase~='moving' and g.phase~='restore'then abort(g)end
 end)
 A:After(15,function()if gate==g then restore(g)end end)
 SendChatMessage('.gm','SAY')
end
local function refreshBackHint(here)
 local b=GameTooltip and GameTooltip.GetOwner and GameTooltip:GetOwner()
 if b and b.gmmBackHint and GameTooltip:IsShown()then b:gmmBackHint(here)end
end
function A:TravelBackHint(here)
 local log=travelLog()
 if flight then return self:L('backBusy')end
 if log and #log.steps>0 then
  local i,p=nextStep(log,type(here)=='table'and here or position())
  if p then
   local loc=('%s  (%d, %.1f, %.1f)'):format(p.zone or self:L(island(p)and 'island'or 'backLegacy'),p.map,p.x,p.y)
   return self:L('backSteps'):format(i,loc)
  end
 end
 return self:L('backEmpty')
end
function A:TravelBack()
 if flight then self:Print(self:L('backBusy'));return end
 local log=travelLog()
 if log then
  local i,p=nextStep(log,position())
  if p then
   if UnitOnTaxi('player')then self:Print(self:L('backTaxi'),true);return end
   if IsMounted and IsMounted()then Dismount()end
   self.travelToken=(self.travelToken or 0)+1
   return self:Send(('.go xyz %.5f %.5f %.5f %d %.5f'):format(p.x,p.y,p.z,p.map,p.o),{back=i})
  end
 end
 self:Print(self:L('backEmpty'))
end
local function finish(t,here)
 if t~=flight or not t.origin or not here then return end
 local from=t.origin
 if t.dest and not near(here,t.dest,4)then return end
 if t.entry then
  -- Only the instance actually reported by the client confirms entry.
  local _,kind,mode,_,_,_,_,map=GetInstanceInfo()
  if map~=t.entry or kind~='party' or t.before.map==map then return end
  restore(t.gate)
  if mode~=t.difficulty then endParty(t.party);status('trWrong',true)
  elseif t.party then gather(t.party,map,mode)
  else status('trEntered')end
 elseif near(here,from,1)or not here.x then return end
 local log=t.log
 if t.back then
  -- Commit only on arrival. A denied transfer must leave the stack intact.
  status('trHint')
  for i=#log.steps,t.back,-1 do log.steps[i]=nil end
  A:Print(A:L('backDone'):format(#log.steps))
 elseif not t.recall and from.z then
  push(log.steps,from)
 end
 log.last=point(here.x,here.y,here.z,here.map,here.o)or t.dest
 -- The previous zone name may persist until ZONE_CHANGED_NEW_AREA.
 flight=nil;refreshBackHint(here)
end
-- Only left-click travel clears a foreign target. Right click still toggles
-- favorites. PostClick forwards the normal button handler exactly once.
function A:TravelButton(b,allowRight)
 local click=b:GetScript('OnClick')
 if not click then return end
 b.travel=true
 b.gmPost=function(s,mouse)
  if allowRight or mouse=='LeftButton'then click(s,mouse)end
 end
end
-- The 5.4.8 map does not supply height. EmuCoach resolves bare .gps to
-- the selected unit, falling back to the current player with no target.
local gpsUntil=0
local function gps(t,which)
 if not A:SelfTargeted()then return end
 t.sample=which;t.map=nil;gpsUntil=GetTime()+3
 SendChatMessage('.gps','SAY')
end
local function gpsLine(s)
 if GetTime()>=gpsUntil then return end
 s=s:gsub('|c%x%x%x%x%x%x%x%x',''):gsub('|r',''):gsub('^%s+','')
 if s:match('^Map:%s*%d')or s:match('^맵:%s*%d')or s:match('^X:%s*[%d%-]')or s:match('^grid%[')
  or s:match('^ZoneX:')or s:match('^지역X:')or s:match('^GroundZ:')or s:match('^지면Z:')
  or s:find('Player area (swap-aware, TerrainSwap.PlayerAreaMaps)',1,true)or s=='outdoors'or s=='indoors'
  or s:match('^You are outdoors')or s:match('^You are indoors')or s:match('^야외에 있습니다')
  or s:match('^실외에 있습니다')or s:match('^실내에 있습니다')then return s end
end
if ChatFrame_AddMessageEventFilter then
 ChatFrame_AddMessageEventFilter('CHAT_MSG_SYSTEM',function(_,_,s)return gpsLine(s)~=nil end)
end
function A:IsTravelGPS(message)return gpsLine(message)~=nil end
function A:ReadTravelGPS(message)
 local s=gpsLine(message);if not s then return end
 local t=flight
 if t and t.sample then
  t.map=tonumber(s:match('^Map:%s*(%d+)')or s:match('^맵:%s*(%d+)'))or t.map
  local x,y,z=s:match('X:%s*([%d%.%-]+)%s+Y:%s*([%d%.%-]+)%s+Z:%s*([%d%.%-]+)')
  local p=point(x,y,z,t.map,s:match('Orientation:%s*([%d%.%-]+)')or s:match('방향:%s*([%d%.%-]+)'))
  if p then
   local sample=t.sample;t.sample=nil
   if sample=='from'then
    p.zone=t.zone;p.time=t.time;t.origin=p
   else finish(t,p)end
  end
 end
 return true
end
local function checkArrival(t)
 if flight~=t or t.loading then return end
 local here=position()
 if not t.origin and t.log.last and near(t.before,t.log.last,3)then t.origin=t.log.last end
 if not t.origin and (t.back or t.entry and t.entry==here.map or not t.sample)then t.origin=t.before end
 if t.entry and t.before.map~=here.map or t.dest and near(here,t.dest,4)then finish(t,here)end
 if flight~=t then return end
 if t.origin and not t.sample and not t.checked then t.checked=true;gps(t,'to')end
end
A:On('PLAYER_LEAVING_WORLD',function() if flight then flight.loading=true end end)
A:On('PLAYER_ENTERING_WORLD',function()
 local t=flight
 if t then t.loading=nil;t.checked=nil;A:After(.15,function()checkArrival(t)end)end
end)
function A:PrepareTravel(command,source)
 local cmd=command:lower()
 if cmd:match('^%.gps%f[%s%z]')then gpsUntil=0;return end
 local verb,arg=cmd:match('^%.(%a+)%s*(.-)$')
 if verb~='go' and verb~='tele' and verb~='appear' and verb~='recall'then return end
 if verb=='tele' and ({add=true,del=true,name=true,group=true})[arg:match('^%S+')]then return end
 if arg=='' and verb~='recall'then return end
 local player=self:PlayerName()
 if not self:ValidName(player)then return end
 if verb=='recall'and arg~=player:lower()and not (arg==''and self:SelfTargeted())then return end
 if not self.Position then return true end
 local log=travelLog();if not log then return true end
 if flight or gate and not (type(source)=='table'and source.entry and gate.phase=='moving')then self:Print(self:L('backBusy'));return false end
 local t={log=log,time=time(),before=position(),zone=GetRealZoneText(),
  dest=xyz(cmd),back=type(source)=='table'and source.back,recall=verb=='recall'}
 if type(source)=='table' and source.entry then
  t.entry=source.entry;t.difficulty=source.difficulty;t.dest=nil;t.gate=gate;t.party=source.party
 elseif partyTrip then endParty(partyTrip)
 end
 flight=t
 gps(t,'from')
 self:After(.4,function()checkArrival(t)end)
 self:After(1.5,function()checkArrival(t)end)
 local function timeout()
  if flight~=t then return end
  if t.loading and not t.waited then t.waited=true;A:After(60,timeout);return end
  checkArrival(t)
  if flight==t then
   flight=nil;refreshBackHint()
   if t.back then A:Print(A:L('backFailed'),true)end
   if t.entry then restore(t.gate);endParty(t.party);status('trFailed',true)end
  end
 end
 self:After(5,timeout)
 return true
end
local diffKeys={[1]='normal',[2]='heroic',[3]='normal',[4]='normal',[5]='heroic',[6]='heroic',[9]='normal',[14]='normal',[15]='heroic',[16]='mythic',[23]='mythic'}
function A:TravelLabel(r)
 local label=self:DataName(r)
 if r.difficulty and r.difficulty>0 then
  label=label..' ('..self:L(diffKeys[r.difficulty]or 'normal')
  if (r.players or 0)>0 then label=label..' '..string.format(self:L('playerCount'),r.players) end
  label=label..')'
 end
 return label
end
local function entrance(r)
 local key=tonumber((r.id or ''):match('^portal:(%d+):'))
 local info=key and A.data.entrances and A.data.entrances[key]
 if info and info.map==r.instance then return info end
end
local function blocked()
 return A:Locked() or A:Combat() or UnitAffectingCombat and UnitAffectingCombat('player')
end
local function restricted(r)
 return (r.kind=='zone' or r.kind=='flight') and A:TravelRegion(r).area==5146
end
function A:Teleport(r,direct,withParty)
 if r and restricted(r)then status('trSea',true);return end
 if not r or not r.map or not r.x or not r.y or not r.z then return end
 if blocked()then status('combat',true);return end
 if flight or gate or partyTrip then status('backBusy',true);return end
 if UnitOnTaxi('player')then status('backTaxi',true);return end
 local diff=r.difficulty or 0
 local source='travel'
 local cmd=string.format('.go xyz %.5f %.5f %.5f %d %.5f',r.x,r.y,r.z,r.map,r.o or 0)
 if direct then
  local e=entrance(r)
  if not e or not e.trigger or r.kind~='dungeon' or (diff~=1 and diff~=2)
   or UnitIsDeadOrGhost('player') or select(8,GetInstanceInfo())==e.map then
   status('trFailed',true);return
  end
  -- The server's .go trigger lands on the outdoor side. Use the matching
  -- areatrigger_teleport destination inside the selected instance.
  cmd=string.format('.go xyz %.5f %.5f %.5f %d %.5f',e.x,e.y,e.z,e.map,e.o)
  source={entry=e.map,difficulty=diff}
 end
 self.travelToken=(self.travelToken or 0)+1
 local token=self.travelToken
 local party
 local get,set
 if r.kind=='dungeon' and diff>0 then get,set=GetDungeonDifficultyID,SetDungeonDifficultyID
 elseif r.kind=='raid' and diff>=3 and diff~=9 then get,set=GetRaidDifficultyID,SetRaidDifficultyID end
 local function send()
  if token~=A.travelToken then return end
  if blocked()then status('combat',true);return end
  if direct and (not A:SelfTargeted() or get()~=diff or UnitIsDeadOrGhost('player') or UnitOnTaxi('player'))then status('trFailed',true);return end
  if party and (not unchanged(party) or not UnitIsGroupLeader('player'))then return end
  if IsMounted and IsMounted()then Dismount()end
  if A:Send(cmd,source)then status(direct and 'trWait'or 'pending');return true end
 end
 local function ready()
  if direct then directRequest(send,party)else send()end
 end
 if direct and not get then status('difficultyDenied',true);return end
 local tries=0
 local function verify()
  if token~=A.travelToken then endParty(party);return end
  if blocked()then endParty(party);status('combat',true);return end
  if party and not unchanged(party)then endParty(party,'trPartyStop');return end
  if get()==diff then ready()
  elseif tries<30 then tries=tries+1;A:After(.2,verify)
  else endParty(party);status('difficultyDenied',true)end
 end
 local function start(p)
  party=p
  if p then source.party=p end
  if not get or get()==diff then return ready() end
  if not set or IsInGroup() and not UnitIsGroupLeader('player')then endParty(p);status('difficultyDenied',true);return end
  set(diff);status('pendingDifficulty');A:After(.2,verify)
 end
 if direct and withParty then return beginParty(token,start)end
 return start()
end
function A:TravelRegion(r)
 return (self.data.travelRegions or {})[r.id] or r
end
function A:TravelLevel(r)
 local e=entrance(r)
 return e and e[r.difficulty] or self:TravelRegion(r).level or r.level
end

-- One lightweight index per open travel panel. A choice keeps its original
-- database ID; merging the display never merges favorites or difficulties.
local types={'city','flight','level','zone','dungeon','raid','battleground','special'}
-- Suggested outdoor leveling bands in MoP, independent of entry restrictions.
local bands={
 [323]={1,10},[291]={1,10},[328]={1,10},[296]={1,10},[281]={1,10},[314]={1,10},[283]={1,10},[310]={1,10},
 [286]={10,20},[289]={10,20},[292]={10,20},[317]={10,20},[322]={10,20},[332]={10,15},[282]={10,20},[311]={10,20},
 [327]={15,20},[290]={20,25},[321]={20,25},[316]={20,25},[331]={20,25},[294]={25,30},[335]={25,30},[318]={25,30},
 [334]={30,35},[315]={30,35},[297]={30,35},[293]={30,35},[313]={35,40},[299]={35,40},[295]={35,40},
 [312]={40,45},[298]={40,45},[325]={44,48},[300]={45,50},[287]={45,50},[326]={47,51},[301]={50,55},
 [284]={50,55},[329]={52,54},[333]={54,60},[302]={55,60},[337]={58,63},[338]={60,64},[342]={62,65},
 [340]={64,67},[343]={65,68},[339]={67,70},[341]={67,70},[346]={68,72},[355]={68,72},[351]={71,75},
 [354]={73,75},[353]={74,77},[347]={76,78},[349]={77,80},[350]={77,80},[288]={80,82},
 [411]={82,83},[303]={83,84},[320]={84,85},[363]={85,86},[365]={86,87},[367]={86,87},[362]={87,88},[364]={88,89},
 [366]={89,90},[368]={90,90},[361]={90,90}
}
local capitals={[277]=true,[278]=true,[279]=true,[280]=true,[305]=true,[306]=true,[307]=true,[308]=true}
local shortcuts={['taxi:1195']={'battleground','trFront'},['taxi:1018']={'special','trTemple'},['spp:368']={'special','trIsles'},['spp:348']={'battleground','trOutdoor'}}
local factionTabs={city=true,zone=true,flight=true,level=true}
local colors={alliance='|cff75baff',horde='|cffff7768',neutral='|cff9ae7ad',trUnknown='|cffc5cbd1'}
local function factionTag(r)
 if (not factionTabs[r.kind] and r.section~='trFront') or r.id=='spp:406' then return end
 local key=colors[r.faction] and r.faction or 'trUnknown'
 return colors[key]..A:L(key)..'|r'
end
local labels={city='city',zone='trField',flight='trFlight',dungeon='trDungeon',raid='raid',battleground='trPvP',level='trLevel',special='trSpecial'}
local lands={'Eastern Kingdoms','Kalimdor','Outland','Northrend','Pandaria'}
local eras={'trClassic','trBC','trLK','trCata','trMoP'}
local function normalize(s)return (s:lower():gsub("[%s%,%:%-%.%(%)']",""))end
local function placeName(en,ko)return A:DataName({name=en,ko=ko})end
local function subheading(kind)
 if kind=='dungeon'or kind=='raid'then return 'trExpansion' end
 return (kind=='battleground'or kind=='special')and 'type'or 'trLand'
end
local function makeIndex(f)
 local side=(UnitFactionGroup('player')or ''):lower()
 local areaBands={}
 for id,band in pairs(bands)do
  local region=(A.data.travelRegions or {})['spp:'..id]
  if region and region.area then areaBands[region.area]=band end
 end
 local index,landIndex,kindIndex,byTitle={},{},{},{}
 for i,name in ipairs(lands)do landIndex[name]=i end
 for i,kind in ipairs(types)do kindIndex[kind]=i end
 for _,r in ipairs(A.data.travel)do
  local m=A:TravelRegion(r)
  local e=entrance(r)
  local name=A:DataName(r)
  local land,zone=placeName(m.continent,m.continentKo),placeName(m.zone,m.zoneKo)
  local kind=r.kind
  local order=landIndex[m.continent]or 6
  local section=order==6 and A:L('trOther')or land
  local group=r.id
  local id=tonumber(r.id:match('^spp:(%d+)$'))
  local band=bands[id] or (kind=='flight' and r.id~='taxi:1195' and areaBands[m.area])
  local attack=capitals[id] and (side=='alliance' or side=='horde') and r.faction~=side
  local link=attack and {'battleground','trAttack'} or shortcuts[r.id]
  local level=r.id=='taxi:1195' and 90 or band and band[1] or A:TravelLevel(r)
  if e then
   local era=r.difficulty==2 and e.heroic or e.era
   order=era+1;section=A:L(eras[order])
   group=r.id:match('^portal:%d+')..':'..r.instance..':'..r.map..':'..r.x..':'..r.y..':'..r.z..':'..r.o
  elseif r.section then section=A:L(r.section);order=2
  elseif kind=='battleground'then section=A:L('battleground');order=1 end
  local title=name
  if r.id=='spp:406'then title=A:L('island')
  elseif kind=='city'then title=name:gsub('^%(얼라이언스%)%s*',''):gsub('^%(호드%)%s*','')
  elseif kind=='flight'and zone~=''then
   for _,sep in ipairs({' - ',', '})do
    local tail=sep..zone
    if name:sub(-#tail)==tail then title=name:sub(1,-#tail-1);break end
   end
  end
  local part=kind..'/'..title
  local key=kindIndex[kind]or 99
  local mode=e and A:L(diffKeys[r.difficulty]or 'normal')or ''
  local tag=factionTag(r)
  local words=table.concat({r.name,r.ko,land,zone,m.continent,m.zone,section,title,A:L(labels[kind]),tag and A:L(r.faction) or '',mode,
   (r.players or 0)>0 and tostring(r.players)..'인'or '',A:TravelLabel(r),tostring(level),kind=='flight' and A:L('trHubSearch') or '',
   link and A:L(link[2]) or '',kind=='zone' and band and A:L('trLevel') or ''},' ')
  local d={r=r,g=group,name=title,kind=kind,key=key,sub=section,order=order,land=land,zone=zone,
   closed=restricted(r),band=band,link=link,attack=attack,words=normalize(words),tag=tag,mode=mode,level=level,part=part}
  index[#index+1]=d
  local first=byTitle[part]
  if first and first~=group then byTitle[part]=true else byTitle[part]=group end
 end
 for _,d in ipairs(index)do d.duplicate=byTitle[d.part]==true end
 table.sort(index,function(a,b)
  if a.key~=b.key then return a.key<b.key end
  if a.name~=b.name then return a.name<b.name end
  if a.g~=b.g then return a.g<b.g end
  return (a.r.difficulty or 0)<(b.r.difficulty or 0)
 end)
 f.index=index
end
local function hasWords(d,terms)
 for _,term in ipairs(terms)do if not d.words:find(term,1,true)then return false end end
 return true
end
local function remember(f)
 local state={kind=f.category,sections={},offsets={},mine=f.factionOnly:GetChecked()and true or false,area=f.area}
 for _,k in ipairs(types)do state.sections[k]=f.sections[k];state.offsets[k]=f.offsets[k]end
 GMMPandaDB.travelView=state
end
local function resetEntry(f)
 f.pendingCity=nil
 f.access:SetChecked(false)
 f.party:SetChecked(false);f.party:Hide()
 f.scope:SetText(A:L('trScope'))
 f.armed=nil
end
local function setPosition(f,offset)
 f.offset=math.max(0,math.min(f.limit,offset or 0))
 if not f.global then f.offsets[f.category]=f.offset end
 f.bar:SetValue(f.offset)
 f:Paint()
end
local function grouped(f)
 local terms={}
 for s in f.query:gmatch('%S+')do local t=normalize(s);if #t>0 then terms[#terms+1]=t end end
 local fav=f.favorite:GetChecked()
 local all=#terms>0 or fav
 f.global=all and true or false
 local flightTab=not all and f.category=='flight'
 local leveling=not all and f.category=='level'
 local lv=UnitLevel('player')
 local mine=not all and factionTabs[f.category] and f.factionOnly:GetChecked()
 local side=(UnitFactionGroup('player')or ''):lower()
 local sub
 if all then sub=f.filter else sub=f.sections[f.category]end
 local groups,rows,counts,sections,seen,zones,zoneList={},{},{},{},{},{},{}
 local total=0
 for _,d in ipairs(f.index)do
  local r=d.r
  local linked=not all and d.link and d.link[1]==f.category
  local inRange=d.kind=='zone' and d.band and lv>=d.band[1] and lv<=d.band[2]
  if (all or linked or leveling and d.kind=='zone' and d.band and (not f.inRange:GetChecked() or inRange)
     or d.kind==f.category and r.id~='spp:406') and (not fav or GMMPandaDB.favorites[r.id])
    and (not mine or r.faction=='neutral'or r.faction==side) and hasWords(d,terms)then
   local part=all and d.kind or linked and A:L(d.link[2]) or d.sub
   if not counts[part]then
    local v={id=part,name=all and A:L(labels[d.kind])or part,n=0,order=all and d.key or linked and 3 or d.order}
    sections[#sections+1]=v;counts[part]=v
   end
   if not seen[d.g]then total=total+1;seen[d.g]={}end
   if not seen[d.g][part]then counts[part].n=counts[part].n+1;seen[d.g][part]=true end
   if not sub or part==sub then
    if flightTab and d.zone~=''and not zones[d.zone]then
     zones[d.zone]=true;zoneList[#zoneList+1]={label=d.zone,value=d.zone}
    end
    local row=groups[d.g]
    if not row then
     row={d=d,parts={},rank=all and d.key or leveling and d.level or counts[part].order}
     rows[#rows+1]=row;groups[d.g]=row
    end
    row.parts[#row.parts+1]=d
   end
  end
 end
 if sub and not counts[sub]then
  if all then f.filter=nil else f.sections[f.category]=nil end
  return grouped(f)
 end
 if flightTab then
  table.sort(zoneList,function(a,b)return a.label<b.label end)
  table.insert(zoneList,1,{label=A:L('allRegions'),value=false})
  if not zones[f.area]then f.area=nil end
  f.zoneDrop:SetValues(zoneList);f.zoneDrop:SetValue(f.area,true)
  if f.area then
   local narrowed={}
   for _,row in ipairs(rows)do if row.d.zone==f.area then narrowed[#narrowed+1]=row end end
   rows=narrowed
  end
 end
 table.sort(sections,function(a,b)if a.order~=b.order then return a.order<b.order end;return a.name<b.name end)
 table.insert(sections,1,{name=A:L('all'),n=total})
 table.sort(rows,function(a,b)
  if a.rank~=b.rank then return a.rank<b.rank end
  local x,y=a.d,b.d
  if flightTab and x.zone~=y.zone then return x.zone<y.zone end
  if x.name~=y.name then return x.name<y.name end
  return x.r.id<y.r.id
 end)
 return rows,sections,sub,flightTab
end

local function highlight(b,on)
 b:SetBackdropBorderColor(on and 1 or .45,on and .82 or .37,on and .1 or .21,1)
 b:SetBackdropColor(on and .21 or .026,on and .15 or .035,on and .035 or .045,1)
end
local function selectButton(parent,x,y,w,h,title,cb)
 local b=CreateFrame('Button',nil,parent)
 b:SetPoint('TOPLEFT',x,y);b:SetSize(w,h);N:Panel(b,true)
 b.label=N:Text(b,title,4,-math.floor((h-13)/2),w-8,true)
 b.label:SetJustifyH('CENTER');b.label:SetMaxLines(1)
 b:SetHighlightTexture('Interface\\QuestFrame\\UI-QuestTitleHighlight','ADD')
 b:SetScript('OnClick',cb)
 return b
end
local function clearInput(f)
 f.editToken=f.editToken+1;f.silent=true;f.search:SetText('');f.silent=nil
 f.search:ClearFocus();f.query='';f.filter=nil;f.favorite:SetChecked(false)
end
local function travelTip(b)
 local d=b.choice;if not d then return end
 local r=d.r
 GameTooltip:SetOwner(b,'ANCHOR_RIGHT');GameTooltip:SetText(A:TravelLabel(r),1,.82,0)
 GameTooltip:AddLine(A:L(labels[d.kind])..' · '..d.land..' · '..d.zone,1,1,1,true)
 if d.closed then GameTooltip:AddLine(A:L('trSea'),1,.45,.35,true)end
 if d.tag then GameTooltip:AddLine(A:L('faction')..'  '..d.tag,1,1,1)end
 if r.kind=='dungeon' then
  local info=entrance(r)
  if info and info[r.difficulty] then GameTooltip:AddLine(A:L('trMin')..' '..info[r.difficulty],1,1,1)end
  if A.frames.Travel.armed then GameTooltip:AddLine(A:L('trHelp'),1,.84,.3,true)end
 end
 GameTooltip:AddLine(A:L('trHint'),.7,.85,1,true);GameTooltip:Show()
end
local function choose(b,mouse)
 local d=b.choice
 if not d then return end
 local f=A.frames.Travel
 if f.query~=A:Trim(f.search:GetText()) then f:ApplyQuery();return end
 f.search:ClearFocus()
 local r=d.r
 if mouse=='RightButton' or b.starOnly then
  GMMPandaDB.favorites[r.id]=not GMMPandaDB.favorites[r.id] or nil
  if f.favorite:GetChecked()then f:RefreshList(f.offset)else f:Paint()end
  return
 end
 if d.closed then status('trSea',true);return end
 if d.attack and (f.pendingCity~=r.id or GetTime()>f.deadline)then
  f.pendingCity=r.id;f.deadline=GetTime()+5;status('trDanger',true);return
 end
 local direct=f.armed and r.kind=='dungeon'
 local withParty=direct and f.party:GetChecked()
 resetEntry(f)
 if r.id=='spp:406' then A:GoIsland();return end
 f.selected=r;A:Teleport(r,direct,withParty)
end
local function wheel(_,d)
 local f=A.frames.Travel
 f.bar:SetValue(math.max(0,math.min(f.limit,f.offset-3*d)))
end
local function destinationButton(p)
 local b=CreateFrame('Button',nil,p)
 b:RegisterForClicks('LeftButtonUp','RightButtonUp')
 b:SetHighlightTexture('Interface\\QuestFrame\\UI-QuestTitleHighlight','ADD')
 b:SetScript('OnClick',choose);b:SetScript('OnEnter',travelTip)
 b:SetScript('OnLeave',function()GameTooltip:Hide()end)
 b.commandWheel=wheel;b:EnableMouseWheel(true);b:SetScript('OnMouseWheel',wheel)
 A:TravelButton(b,true)
 return b
end
local function makeRow(f,i)
 local p=CreateFrame('Frame',nil,f);p:SetSize(400,39);p:SetPoint('TOPLEFT',159,-130-(i-1)*44)
 N:Panel(p,true)
 p.name=N:Text(p,'',9,-5,332);p.name:SetMaxLines(1)
 p.faction=N:Text(p,'',250,-5,102,true);p.faction:SetJustifyH('RIGHT');p.faction:SetMaxLines(1)
 p.sub=N:Text(p,'',9,-21,332,true);p.sub:SetMaxLines(1)
 p.go=destinationButton(p);p.go:SetPoint('TOPLEFT',2,-1);p.go:SetSize(359,37)
 p.star=selectButton(p,363,-3,33,33,'',choose);p.star.starOnly=true
 p.star:EnableMouseWheel(true);p.star:SetScript('OnMouseWheel',wheel)
 p.star:RegisterForClicks('LeftButtonUp','RightButtonUp')
 p.modes={}
 for j=1,4 do
  local b=destinationButton(p);N:Panel(b,true)
  b.text=N:Text(b,'',1,-4,45,true);b.text:SetHeight(26);b.text:SetJustifyH('CENTER')
  b.mark=N:Text(b,'|cffffd200★|r',0,-1,13,true)
  p.modes[j]=b
 end
 return p
end
local function paintRow(p,row,global)
 local d=row.d
 local r=d.r
 local inst=d.kind=='raid'or d.kind=='dungeon'
 local width=inst and 377-#row.parts*50 or 346
 local above=d.level>UnitLevel('player')
 local details={}
 if global then details[#details+1]='|cffe8c878'..A:L(labels[d.kind])..'|r'end
 if d.kind~='city' and d.kind~='dungeon' and (d.kind~='battleground' or r.section)then
  details[#details+1]=(above and '|cffff7668'or '')..'Lv.'..d.level..(d.band and d.band[2]~=d.level and '–'..d.band[2] or '')..(above and '|r'or '')
 end
 if not d.duplicate or d.kind=='battleground'then details[#details+1]=d.land end
 if d.zone~='' and d.zone~=d.name and d.kind~='zone' and not d.name:find(d.zone,1,true)then details[#details+1]=d.zone end
 if d.duplicate then details[#details+1]=('%.0f, %.0f'):format(r.x,r.y)end
 p.faction:SetText(d.tag or '')
 p.name:SetWidth(d.tag and 237 or width);p.sub:SetWidth(width)
 p.name:SetText(d.closed and '|cffaaaaaa'..d.name..' · '..A:L('trClosed')..'|r' or d.attack and '|cffff6666'..d.name..' · '..A:L('trAttack')..'|r' or d.name);p.sub:SetText('|cffc5cbd1'..table.concat(details,' · ')..'|r')
 if inst then
  p.go.choice=nil;p.go:Hide();p.star:Hide()
 else
  p.go.choice=d;p.star.choice=d;p.go:Show();p.star:Show()
  local fav=GMMPandaDB.favorites[r.id]
  p.star.label:SetText(fav and '|cffffd200★|r'or '☆');highlight(p.star,fav)
 end
 for j,b in ipairs(p.modes)do
  local item=inst and row.parts[j]
  b.choice=item
  if item then
   local mode=item.r
   b:ClearAllPoints();b:SetPoint('TOPRIGHT',-4-(#row.parts-j)*50,-2);b:SetSize(47,35)
   local line=d.kind=='dungeon'and 'Lv.'..item.level or string.format(A:L('playerCount'),mode.players or 0)
   local heroic=diffKeys[mode.difficulty]=='heroic'
   b.text:SetText((heroic and '|cffffd37a'or '|cffaedbff')..item.mode..'\n'..line..'|r')
   if GMMPandaDB.favorites[mode.id]then b.mark:Show()else b.mark:Hide()end
   highlight(b,heroic);b:Show()
  else b:Hide()end
 end
 p:Show()
end

function A:CreateTravel()
 local f=N:Frame('Travel',self:L('travel'));N:Menu(f)
 local prev=GMMPandaDB.travelView or {}
 f.category=labels[prev.kind] and prev.kind or 'city'
 f.sections=prev.sections or {};f.offsets=prev.offsets or {};f.area=prev.area
 f.offset=0;f.limit=0;f.query='';f.editToken=0;f.tabs={};f.nav={};f.rows={}
 makeIndex(f)
 f.title:SetWidth(80)
 f.search=N:Edit(f,98,-12,233)
 N:Hint(f.search,A:L('trAll'),A:L('trSearch'))
 f.searchPrompt=N:Text(f.search,A:L('trAll'),8,-6,194,true)
 f.searchPrompt:SetTextColor(.65,.68,.7)
 N:Button(f,A:L('clear'),337,-12,75,25,function()
  clearInput(f);f.inRange:SetChecked(true);f.area=nil;f.factionOnly:SetChecked(false)
  f.category='city';f.sections={};f.offsets={};f:RefreshList(0)
 end)
 f.favorite=N:Check(f,A:L('trFav'),420,-12,function()f.filter=nil;f:RefreshList()end)
 f.favorite.label:SetWidth(77)
 for i,key in ipairs(types)do
  f.tabs[key]=selectButton(f,16+(i-1)*72,-45,69,27,'|cffffdb68'..A:L(labels[key])..'|r',function()
   clearInput(f);f.category=key;f:RefreshList()
  end)
 end
 f.heading=N:Text(f,'',20,-86,132)
 f.path=N:Text(f,'',162,-86,280)
 f.count=N:Text(f,'',454,-87,126,true);f.count:SetJustifyH('RIGHT')
 for i=1,#types+1 do
  local b=selectButton(f,16,-108-(i-1)*35,134,31,'',function(s)
   if f.global then f.filter=s.key else f.sections[f.category]=s.key;f.area=nil end
   f.search:ClearFocus();f:RefreshList(0)
  end)
  b.label:ClearAllPoints();b.label:SetPoint('LEFT',7,0);b.label:SetWidth(91);b.label:SetJustifyH('LEFT')
  b.total=N:Text(b,'',98,-9,30,true);b.total:SetJustifyH('RIGHT')
  f.nav[i]=b
 end
 f.zoneDrop=N:DropDown(f,160,-108,231,{},function(v)f.area=v;f:RefreshList(0)end)
 f.inRange=N:Check(f,A:L('trInRange'),161,-106,function()f:RefreshList(0)end)
 f.inRange:SetChecked(true)
 f.factionOnly=N:Check(f,A:L('trMine'),400,-106,function()f:RefreshList(0)end)
 f.factionOnly.label:SetWidth(133);f.factionOnly:SetChecked(prev.mine or false)
 local function partyNote(on)
  f.scope:SetText(A:L(on and 'trPartyScope'or 'trScope'))
  status(on and 'trPartyArmed'or 'trArmed')
 end
 f.party=N:Check(f,A:L('trParty'),329,-106,partyNote)
 f.party.label:SetWidth(101);f.party:Hide()
 N:Hint(f.party,A:L('trParty'),A:L('trPartyHelp'))
 f.access=N:Check(f,A:L('trEntry'),161,-106,function(on)
  if not on then resetEntry(f);status('trHint');return end
  f.armed=true
  if normalParty()then f.party:SetChecked(true);f.party:Show();partyNote(true)
  else partyNote(false)end
 end)
 f.access.label:SetWidth(141);f.scope=N:Text(f,A:L('trScope'),455,-111,102,true)
 f.scope:SetJustifyH('RIGHT');f.scope:SetTextColor(1,.83,.42)
 N:Hint(f.access,A:L('trEntry'),A:L('trHelp'))
 f.empty=N:Text(f,'',166,-193,383,true);f.empty:SetJustifyH('CENTER')
 f.note=N:Text(f,'',20,-579,560,true);f.note:SetJustifyH('CENTER');f.note:SetHeight(22)
 for i=1,10 do f.rows[i]=makeRow(f,i) end
 local bar=CreateFrame('Slider','GMMPandaTravelScroll',f,'UIPanelScrollBarTemplate')
 bar:SetPoint('TOPRIGHT',-19,-151);bar:SetSize(16,400);bar:SetValueStep(1);f.bar=bar
 bar:SetMinMaxValues(0,1);bar:SetValue(0)
 bar:SetScript('OnValueChanged',function(_,v)
  local offset=math.floor(v+.5)
  if offset~=f.offset and not f.setting then setPosition(f,offset)end
 end)
 f:EnableMouseWheel(true);f:SetScript('OnMouseWheel',wheel)
 function f:Paint()
  A:ReleaseCommandCover()
  for i,p in ipairs(self.rows)do
   local row=self.results[self.offset+i]
   if row then paintRow(p,row,self.global)else p:Hide()end
  end
  local n=#self.results
  self.count:SetText(n>0 and ('%d–%d / %d'):format(self.offset+1,math.min(n,self.offset+#self.rows),n)or '0')
 end
 function f:RefreshList(offset)
  resetEntry(self)
  local rows,sections,sub,flightTab=grouped(self)
  self.results=rows
  local hasDungeon=false
  for _,row in ipairs(rows)do if row.d.kind=='dungeon'then hasDungeon=true;break end end
  if not self.global and self.category=='level' then self.inRange:Show()else self.inRange:Hide()end
  if flightTab then self.zoneDrop:Show()else self.zoneDrop:Hide()end
  if not self.global and factionTabs[self.category]then self.factionOnly:Show()else self.factionOnly:Hide()end
  if hasDungeon then self.access:Show();self.scope:Show()else self.access:Hide();self.scope:Hide()end
  if self.search:GetText()==''then self.searchPrompt:Show()else self.searchPrompt:Hide()end
  local route=self.global and A:L(self.favorite:GetChecked()and 'trFav'or 'trAll')or A:L(labels[self.category])
  self.heading:SetText(A:L(self.global and 'type'or subheading(self.category)))
  self.path:SetText(route..'  >  '..(sub and (self.global and A:L(labels[sub])or sub)or A:L('all')))
  for k,b in pairs(self.tabs)do highlight(b,not self.global and self.category==k)end
  for i,b in ipairs(self.nav)do
   local part=sections[i]
   if part then
    b.key=part.id;b.label:SetText(part.name);b.total:SetText(part.n)
    highlight(b,part.id==sub);b:Show()
   else b:Hide()end
  end
  if #rows==0 then self.empty:SetText(A:L(self.favorite:GetChecked()and 'trNoFav'or 'trEmpty'));self.empty:Show()
  else self.empty:Hide()end
  self.limit=math.max(0,#rows-#self.rows)
  self.setting=true;bar:SetMinMaxValues(0,math.max(1,self.limit));self.setting=nil
  if self.limit>0 then bar:Show()else bar:Hide()end
  status('trHint')
  setPosition(self,offset or not self.global and self.offsets[self.category] or 0)
  remember(self)
 end
 function f:ApplyQuery()
  self.editToken=self.editToken+1
  local q=A:Trim(self.search:GetText())
  if self.query~=q then self.query=q;self.filter=nil;self:RefreshList()end
 end
 f.search:SetScript('OnTextChanged',function(e)
  if f.silent then return end
  f.searchPrompt:Hide();resetEntry(f)
  f.editToken=f.editToken+1;local token=f.editToken
  local function commit()
   if token~=f.editToken or not f:IsShown()then return end
   if e.IsInIMECompositionMode and e:IsInIMECompositionMode()then A:After(.15,commit);return end
   f:ApplyQuery()
  end
  A:After(.15,commit)
 end)
 f.search:SetScript('OnEnterPressed',function(e)e:ClearFocus();f:ApplyQuery()end)
 f.search:SetScript('OnEscapePressed',function(e)e:SetText('');e:ClearFocus();f:ApplyQuery()end)
 f:HookScript('OnHide',function()
  resetEntry(f);f.editToken=f.editToken+1;remember(f)
 end)
 f:HookScript('OnShow',function()f:ApplyQuery();f:RefreshList()end)
 A:On('PLAYER_LEVEL_UP',function()A:After(.5,function()if f:IsShown() and f.category=='level' then f:RefreshList(0)end end)end)
 A:On('PLAYER_LOGOUT',function()remember(f)end)
 f:RefreshList()
end
