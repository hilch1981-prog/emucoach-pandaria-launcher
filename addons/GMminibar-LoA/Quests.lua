local A=GMMPanda;local N=A.UI
function A:CurrentQuest()
 local index=GetQuestLogSelection();if not index or index<=0 then return end
 local title,_,_,_,header,_,_,_,id=GetQuestLogTitle(index)
 if header or not id or id<=0 then return end
 return id,index,title or ''
end
-- 5.4.8에는 UnitPosition이 없어 현재 지도 좌표를 월드 좌표로 바꾼다.
-- 맵 번호는 항상 알 수 있고, 지도에 좌표가 없는 곳에서는 x, y가 nil이다.
function A:Position()
 local map=select(8,GetInstanceInfo());local shown=GetCurrentMapAreaID();local level=GetCurrentMapDungeonLevel and GetCurrentMapDungeonLevel()or 0
 SetMapToCurrentZone();local px,py=GetPlayerMapPosition('player');local _,left,top,right,bottom=GetCurrentMapZone();local x,y
 if px and px>0 and left and right and left~=right and top~=bottom then y=left+px*(right-left);x=top+py*(bottom-top)end
 if WorldMapFrame and WorldMapFrame:IsShown()and shown and shown~=GetCurrentMapAreaID()then SetMapByID(shown);if level>0 and SetDungeonMapLevel then SetDungeonMapLevel(level)end end
 return x,y,nil,map
end
function A:QuestParty()
 local members={};if IsInRaid()then return members end
 local id,index=self:CurrentQuest()
 for i=1,4 do
  local unit='party'..i
  local same=id and (IsUnitOnQuestByQuestID and IsUnitOnQuestByQuestID(id,unit)or not IsUnitOnQuestByQuestID and IsUnitOnQuest and index and IsUnitOnQuest(index,unit))
  if UnitExists(unit)and UnitIsConnected(unit)and same then
   members[#members+1]={unit=unit,name=UnitName(unit),guid=UnitGUID(unit)}
  end
 end
 return members
end
-- Resolve the giver against the running server instead of using a quest POI's
-- terrain height or the first arbitrary spawn of an NPC template.
function A:QuestGivers(id,side)
 if not id or not self:RequireData('Quests')then return {}end
 if not self.giverCache or self.giverCache.id~=id then self.giverCache={id=id}end
 if self.giverCache[side]then return self.giverCache[side]end
 local raw=self.data.questGivers and self.data.questGivers[id]
 local out={};self.giverCache[side]=out;if not raw then return out end
 local start,finish=raw:match('^(.-);(.-)$')
 for value in (side=='start'and start or finish or ''):gmatch('%-?%d+')do out[#out+1]=tonumber(value)end
 return out
end
-- Decode only the selected quest; the catalogue remains compact strings.
function A:QuestObjectiveDefinitions(id)
 if self.objectiveCache and self.objectiveCache.id==id then return self.objectiveCache.rows end
 local rows={};local raw=self.data.questObjectives and self.data.questObjectives[id]
 for value in (raw or ''):gmatch('[^;]+')do
  local oid,kind,object,amount,flags=value:match('^(%d+):(%d+):(%-?%d+):(%-?%d+):(%d+)$')
  if oid then
   flags=tonumber(flags)
   -- Hidden/progress-bar components do not have matching visible leaderboard rows.
   if bit.band(flags,72)==0 then rows[#rows+1]={id=tonumber(oid),kind=tonumber(kind),object=tonumber(object),amount=tonumber(amount),flags=flags}end
  end
 end
 self.objectiveCache={id=id,rows=rows};return rows
end
function A:QuestObjectiveState(id)
 local index=id and GetQuestLogIndexByID(id)
 local definitions=self:QuestObjectiveDefinitions(id);local rows={}
 if not index or index<=0 or #definitions==0 then return rows,'questObjectiveMissing' end
 local count=GetNumQuestLeaderBoards(index)
 -- Public SPP forks can differ. Never associate a different live objective by guesswork.
 if count~=#definitions then return rows,'questObjectiveMismatch' end
 for i,definition in ipairs(definitions)do
  local text,kind,finished=GetQuestLogLeaderBoard(i,index)
  if not text or text=='' or (definition.kind==1 and kind~='item')or (definition.kind==2 and kind~='object')then return {},'questObjectiveMismatch' end
  rows[#rows+1]={id=definition.id,kind=definition.kind,object=definition.object,amount=definition.amount,flags=definition.flags,text=text,finished=finished and true or false}
 end
 return rows
end
function A:QuestObjectiveEntries(row)
 local raw=self.data.questObjectiveOverrides and self.data.questObjectiveOverrides[row.id]
 if not raw then
  if row.kind==0 or row.kind==3 then raw=self.data.questKillCredits[row.object]or tostring(row.object)
  elseif row.kind==2 then raw=tostring(-row.object)
  elseif row.kind==1 then raw=self.data.questItemSources[row.object]end
 end
 local entries={};local seen={}
 for value in (raw or ''):gmatch('%-?%d+')do local entry=tonumber(value);if entry~=0 and not seen[entry]then entries[#entries+1]=entry;seen[entry]=true end end
 return entries
end
local function questPanel()
 local f=A.frames.QuestPanel
 if f and f:IsShown()then return f end
end
local function activeHelper()
 return questPanel() or A.frames.Quests
end
function A:ChooseQuestObjective(rows,isSource,callback)
 local panel=questPanel()
 if panel then
  panel:Choose(isSource and 'questChooseSource'or 'questChooseObjective',rows,callback)
  return
 end
 local f=self.frames.QuestObjectives
 if not f then
  f=N:Frame('QuestObjectives',self:L('questChooseObjective'),450,320);f:SetFrameStrata('DIALOG')
  f.list=N:List(f,12,-44,426,254,43)
  f.list.render=function(b,r)b.icon:Hide();b.title:ClearAllPoints();b.title:SetPoint('LEFT',8,0);b.title:SetWidth(393);b.title:SetText(r.text)end
  f.list.onSelect=function(row)
   if A:Combat()or A:CurrentQuest()~=f.quest then A:CancelQuestTravel('questTravelCancelled');return end
   local action=f.action;A.questChoice=nil;f:Hide();action(row)
  end
  f:HookScript('OnHide',function()if A.questChoice==f then A.questChoice=nil end end)
 end
 f.quest=self:CurrentQuest();f.action=callback;self.questChoice=f
 f.list:SetData(rows);f:Show();N:BringToFront(f)
 self:QuestTravelNote(isSource and 'questChooseSource'or 'questChooseObjective')
end
function A:StartObjectiveTravel(row,chosenEntry)
 local id=self:CurrentQuest();local live,reason=self:QuestObjectiveState(id);local current
 for _,r in ipairs(live)do if r.id==row.id and not r.finished then current=r end end
 if not current then self:QuestTravelNote(reason or 'questObjectivesDone');return end
 local entries=self:QuestObjectiveEntries(current)
 if chosenEntry then
  local valid=false;for _,entry in ipairs(entries)do if entry==chosenEntry then valid=true end end
  if not valid then return end;entries={chosenEntry}
 end
 if #entries==0 then self:QuestTravelNote('questObjectiveMissing',current.text);return end
 if #entries>8 then
  local sources={};for _,entry in ipairs(entries)do sources[#sources+1]={entry=entry,text=(self.data.questSourceNames[entry]or self:L(entry>0 and 'questCreature'or 'questObject'))..', '..math.abs(entry)}end
  table.sort(sources,function(a,b)return a.text<b.text end)
  self:ChooseQuestObjective(sources,true,function(source)A:StartObjectiveTravel(current,source.entry)end);return
 end
 self:StartQuestTravel('objective',entries,current)
end
function A:FindQuestObjective()
 GameTooltip:Hide()
 if not self:RequireData('Quests')then return end
 if self:Combat()then self:Print(self:L('combat'),true);return end
 local id=self:CurrentQuest();if not id then self:Print(self:L('questMissing'),true);return end
 self:CancelQuestTravel();self.questArrival=nil
 local rows,reason=self:QuestObjectiveState(id);local pending={}
 GMMPandaDiagnostics.questObjectives={id=id,rows=rows,reason=reason,time=time()}
 if reason then self:QuestTravelNote(reason);return end
 for _,row in ipairs(rows)do if not row.finished then pending[#pending+1]=row end end
 if #pending==0 then self:QuestTravelNote('questObjectivesDone')
 elseif #pending==1 then self:StartObjectiveTravel(pending[1])
 else self:ChooseQuestObjective(pending,false,function(row)A:StartObjectiveTravel(row)end)end
end
function A:QuestTravelNote(key,name)
 local f=activeHelper();if f then f.note:SetText(self:L(key)..(name and '\n'..name or ''))end
end
function A:CancelQuestTravel(key)
 self.questTravel=nil
 local panel=self.frames.QuestPanel;if panel and panel.choice then panel:EndChoice()end
 self.questChoice=nil;local choice=self.frames.QuestObjectives;if choice then choice:Hide()end
 local picker=self.frames.QuestDestinations;if picker then picker:Hide()end
 if key then self:QuestTravelNote(key)end
 local f=activeHelper();if f and not self:Combat()then f:RefreshButtons()end
end
function A:QuestTravelValid(job)
 if self.questTravel~=job then return false end
 local x,y,z,map=A:Position()
 if self:Combat()or UnitIsDeadOrGhost('player')or self:CurrentQuest()~=job.id or
  map~=job.before[4]or (x and job.before[1]and (x-job.before[1])^2+(y-job.before[2])^2>225)then
  self:CancelQuestTravel('questTravelCancelled');return false
 end
 if job.objective then
  local rows,reason=self:QuestObjectiveState(job.id);local pending=false
  for _,row in ipairs(rows)do if row.id==job.objective.id and not row.finished then pending=true end end
  if reason or not pending then self:CancelQuestTravel(reason or 'questObjectivesDone');return false end
 end
 return true
end
function A:ParseQuestSpawn(message,kind)
 if type(message)~='string'then return end
 local link=kind=='creature'and 'creature'or 'gameobject'
 local guid=message:match('|H'..link..':(%d+)')
 if not guid then return end
 -- A bare [Yy]: also matches the last two characters of "Entry:" in SPP's
 -- object rows, mistaking a template ID for Y. Require a label boundary.
 local x=tonumber(message:match('%f[%a][Xx]:%s*([%+%-%.%deE]+)'))
 local y=tonumber(message:match('%f[%a][Yy]:%s*([%+%-%.%deE]+)'))
 local z=tonumber(message:match('%f[%a][Zz]:%s*([%+%-%.%deE]+)'))
 local map=tonumber(message:lower():match('mapid:%s*(%d+)')or message:match('맵ID:%s*(%d+)'))
 if not x or not y or not z or not map or math.abs(x)>17067 or math.abs(y)>17067 or math.abs(z)>20000 or tonumber(guid)==0 then return end
 local name=message:match('|h%[(.-)%s+[Xx]:')or message:match('|h%[(.-)%]')or (kind..' '..guid)
 return {kind=kind,guid=guid,x=x,y=y,z=z,map=map,name=name,entry=tonumber(message:match('%(Entry:%s*(%d+)%)')or message:match('%(항목:%s*(%d+)%)'))}
end
function A:FinishQuestLookup(job)
 if not self:QuestTravelValid(job)then return end
 table.sort(job.rows,function(a,b)
  local am,bm=a.map==job.before[4],b.map==job.before[4]
  if am~=bm then return am end
  if not job.before[1]then return a.order<b.order end
  local da=(a.x-job.before[1])^2+(a.y-job.before[2])^2
  local db=(b.x-job.before[1])^2+(b.y-job.before[2])^2
  if da~=db then return da<db end
  return a.kind..a.guid<b.kind..b.guid
 end)
 local first=job.rows[1]
 if not first then self:CancelQuestTravel('questSpawnMissing');return end
 if first.map==job.before[4]or #job.rows==1 then self:GoQuestSpawn(job,first);return end
 -- Do not guess between several destinations on other maps.
 local panel=questPanel()
 if panel then
  panel:Choose('questChooseDestination',job.rows,function(row)A:GoQuestSpawn(job,row)end)
  return
 end
 local f=self.frames.QuestDestinations
 if not f then
  f=N:Frame('QuestDestinations',self:L('questChooseDestination'),420,306);f:SetFrameStrata('DIALOG')
  f.list=N:List(f,12,-44,396,242,38)
  f.list.render=function(b,r)b.icon:Hide();b.title:ClearAllPoints();b.title:SetPoint('LEFT',8,0);b.title:SetWidth(363);b.title:SetText(r.name..', Map '..r.map)end
  f.list.onSelect=function(r)if f.job then A:GoQuestSpawn(f.job,r)end end
  f:HookScript('OnHide',function()if A.questTravel and A.questTravel==f.job then A:CancelQuestTravel('questTravelCancelled')end end)
 end
 f.job=job;f.list:SetData(job.rows);f:Show();N:BringToFront(f);self:QuestTravelNote('questChooseDestination')
end
function A:GoQuestSpawn(job,row)
 if not self:QuestTravelValid(job)then return end
 self.questTravel=nil
 local picker=self.frames.QuestDestinations;if picker then picker:Hide()end
 -- 좌표를 아는 곳은 서버 응답을 기다리지 않고 바로 이동한다.
 local command=row.direct and ('.go xyz %.1f %.1f %.1f %d'):format(row.x,row.y,row.z,row.map)or '.go '..row.kind..' '..row.guid
 if not self:Send(command)then self:CancelQuestTravel('questSpawnMissing');return end
 self:QuestTravelNote('questTravelling',row.name)
 local f=activeHelper();if f then f:RefreshButtons()end
 local check={id=job.id,side=job.side,objective=job.objective,spawn=row,before=job.before,command=command,status='sent',time=time()}
 self.questArrival=check;GMMPandaDiagnostics.questTravel=check
 local history=GMMPandaDiagnostics.questTravelHistory or {};GMMPandaDiagnostics.questTravelHistory=history
 history[#history+1]=check;if #history>12 then table.remove(history,1)end
 local attempts=0
 local function verify()
  if A.questArrival~=check then return end
  local x,y,z,map=A:Position();attempts=attempts+1
  check.observed={x,y,z,map}
  -- 5.4.8 reports zero for UnitPosition's Z component. Server spawn
  -- height is used by .go; the client can confirm the map and horizontal position.
  local distance=x and map==row.map and (x-row.x)^2+(y-row.y)^2
  local moved=x and (map~=job.before[4]or not job.before[1]or (x-job.before[1])^2+(y-job.before[2])^2>36)
  -- SPP can land beside a creature rather than exactly on its database spawn.
  -- Report that separately; a failed command with no movement cannot pass it.
  local nearby=distance and row.kind=='creature'and moved and distance<=225
  if distance and (distance<=36 or nearby)then
   check.status=distance<=36 and 'arrived'or 'nearby';check.after={x,y,z,map};check.distance=math.sqrt(distance)
   A.questArrival=nil;A:QuestTravelNote(check.status=='arrived'and 'questArrived'or 'questArrivedNearby',row.name)
   for _,m in ipairs(job.members)do
    if not A:Combat()and UnitGUID(m.unit)==m.guid and UnitIsConnected(m.unit)and A:ValidName(m.name)then A:Send('.summon '..m.name)end
   end
  elseif attempts<35 then A:After(.2,verify)
  else check.status='unconfirmed';A.questArrival=nil;A:QuestTravelNote('questArrivalUnknown')end
 end
 self:After(.2,verify)
end
-- 서버 DB에서 미리 뽑아 둔 배치 위치 (Data/QuestSpawns.lua)
function A:QuestSpawnRows(id,side,entries)
 local rows={}
 local function add(raw,entry,name)
  for m,x,y,z in (raw or ''):gmatch('(%d+):(%-?[%d%.]+):(%-?[%d%.]+):(%-?[%d%.]+)')do
   rows[#rows+1]={direct=true,kind=entry<0 and 'object'or 'creature',entry=math.abs(entry),guid=tostring(#rows+1),map=tonumber(m),x=tonumber(x),y=tonumber(y),z=tonumber(z),name=name,order=#rows+1}
  end
 end
 for _,entry in ipairs(entries)do
  add(self.data.questSpawns and self.data.questSpawns[entry],entry,self.data.questSourceNames[entry]or self:L(entry>0 and 'questCreature'or 'questObject')..' '..math.abs(entry))
 end
 if #rows==0 and side=='finish'then add(self.data.questEndPoints and self.data.questEndPoints[id],1,self:L('finish'))end
 return rows
end
function A:NextQuestLookup(job)
 if not self:QuestTravelValid(job)then return end
 job.index=job.index+1
 local entry=job.givers[job.index]
 if not entry then self:FinishQuestLookup(job);return end
 local query={entry=math.abs(entry),kind=entry>0 and 'creature'or 'object',rows=0}
 GMMPandaDiagnostics.questLookup={kind=query.kind,entry=query.entry,samples={}}
 job.query=query
 job.sending=true;local sent=self:Send('.list '..query.kind..' '..query.entry..' 50');job.sending=false
 if not sent then self:CancelQuestTravel('questSpawnMissing');return end
 -- A timeout is bounded and never invents a destination when no rows arrive.
 self:After(2.5,function()if A.questTravel==job and job.query==query then job.query=nil;A:NextQuestLookup(job)end end)
end
function A:StartQuestTravel(side,entries,objective)
 GameTooltip:Hide()
 if not self:RequireData('Quests')then return end
 if self:Combat()then self:Print(self:L('combat'),true);return end
 local id=self:CurrentQuest();if not id then self:Print(self:L('questMissing'),true);return end
 local givers=entries or self:QuestGivers(id,side);local before={A:Position()}
 if UnitIsDeadOrGhost('player')then self:QuestTravelNote('questTravelDead');return end
 local rows=self:QuestSpawnRows(id,side,givers)
 if #givers==0 and #rows==0 then self:QuestTravelNote('locationUnknown');return end
 self:CancelQuestTravel();self.questArrival=nil
 local f=activeHelper()
 local job={id=id,side=side,objective=objective,before=before,givers=givers,index=0,rows={},seen={},members=f and f.party:GetChecked()and self:QuestParty()or {}}
 self.questTravel=job;self:QuestTravelNote('questFinding');if f then f:RefreshButtons()end
 if #rows>0 then job.rows=rows;self:FinishQuestLookup(job);return end
 self:NextQuestLookup(job)
end
A:On('CHAT_MSG_SYSTEM',function(message)
 local job=A.questTravel;local q=job and job.query
 if not q or not A:QuestTravelValid(job)then return end
 local sample=GMMPandaDiagnostics.questLookup
 if sample and #sample.samples<2 then sample.samples[#sample.samples+1]=message end
 local row=A:ParseQuestSpawn(message,q.kind)
 if row and (not row.entry or row.entry==q.entry)then
  local key=row.kind..row.guid
  if not job.seen[key]then job.seen[key]=true;row.entry=q.entry;row.order=#job.rows+1;job.rows[#job.rows+1]=row;q.rows=q.rows+1 end
 end
 -- SPP sends these English terminators even on koKR. Other locales use the
 -- bounded timeout above; only structurally parsed server rows are accepted.
 local found=message:match('Found creatures (%d+):')or message:match('Found gameobjects (%d+):')
 if tonumber(found)==q.entry then
  job.query=nil;A:After(.15,function()if A.questTravel==job then A:NextQuestLookup(job)end end)
 end
end)
A:On('CHAT_MSG_SYSTEM',function(message)
 if A.IsTravelGPS and A:IsTravelGPS(message)then return end
 local c=A.questArrival;if c and type(message)=='string'then c.replies=c.replies or {};if #c.replies<4 then c.replies[#c.replies+1]=message:sub(1,300)end end
end)
A:On('GMM_COMMAND_SENT',function()
 A.questArrival=nil
 if A.questChoice then A:CancelQuestTravel('questTravelCancelled')end
 local job=A.questTravel;if job and not job.sending then A:CancelQuestTravel('questTravelCancelled')end
end)
-- Decorate the visible rows only. Keep group counts, the optional quest ID,
-- native difficulty colours and the original quest titles used by commands.
local function showQuestLevels()
 if not QuestLogFrame:IsShown() or not QuestLogScrollFrame.buttons then return end
 for _,row in ipairs(QuestLogScrollFrame.buttons)do
  if row:IsShown() and row:GetID()>0 then
   local title,level,_,_,header=GetQuestLogTitle(row:GetID())
   local text=row:GetText()
   if not header and title and title~='' and level and level>0 and text and text:sub(-#title)==title then
    local prefix=text:sub(1,#text-#title)
    if not prefix:find('%[%d+%]%s*$')then
     row:SetText(prefix..'['..level..'] '..title)
     if row:GetLeft() and QuestLogTitleButton_Resize then QuestLogTitleButton_Resize(row)end
    end
   end
  end
 end
end

-- The NPC frame and the right pane use the same 338 x 496 layout. Keep the
-- actual NPC scroll frame, reward buttons and click handlers together.
local dock,questGossip
local layers={'BACKGROUND','BORDER','ARTWORK','OVERLAY'}
local function place(frame,...)
 frame:ClearAllPoints();frame:SetPoint(...)
end
local function releaseNPC()
 local saved=dock;dock=nil
 local n=saved.frame
 if saved.point[1]then place(n,unpack(saved.point))else place(n,'TOPLEFT',UIParent,'TOPLEFT',16,-116)end
 n:SetFrameStrata(saved.strata);n:EnableMouse(saved.mouse)
 for _,layer in ipairs(layers)do n:EnableDrawLayer(layer)end
 if saved.inset then saved.inset:Show()end
 if saved.name then
  saved.name:ClearAllPoints()
  for _,point in ipairs(saved.points)do saved.name:SetPoint(unpack(point))end
 end
end
local function syncNPC()
 local q=QuestLogFrame
 if not QuestFrame or A:Locked()then return end
 local n=QuestFrame:IsShown() and QuestFrame or (questGossip and GossipFrame:IsShown() and GossipFrame)
 if dock and (not q:IsShown() or dock.frame~=n)then
  releaseNPC()
  QuestLogDetailScrollFrame:Show()
  if q:IsShown() and not n and GetQuestLogSelection()>0 then QuestLog_UpdateQuestDetails(false)end
 end
 if q:IsShown() and n then
  if not dock then
   local inset,name=QuestFrameInset,QuestNpcNameFrame
   if n==GossipFrame then inset,name=GossipFrameInset,GossipNpcNameFrame end
   dock={frame=n,point={n:GetPoint()},strata=n:GetFrameStrata(),mouse=n:IsMouseEnabled(),
    inset=inset and inset:IsShown() and inset,name=name,points={}}
   n:SetFrameStrata('HIGH');n:EnableMouse(false)
   for _,layer in ipairs(layers)do n:DisableDrawLayer(layer)end
   if dock.inset then inset:Hide()end
   if name then
    for i=1,name:GetNumPoints()do dock.points[i]={name:GetPoint(i)}end
    place(name,'TOPLEFT',n,'TOPLEFT',8,-34)
    name:SetPoint('TOPRIGHT',n,'TOPRIGHT',-122,-34)
   end
  end
  local point,parent=n:GetPoint()
  if point~='TOPRIGHT' or parent~=q then place(n,'TOPRIGHT',q,'TOPRIGHT',0,0)end
  if QuestLogDetailScrollFrame:IsShown()then QuestLogDetailScrollFrame:Hide()end
  -- Both windows use the same QuestInfo widgets. Reclaim them only when
  -- the log has actually redrawn, never on a normal reward selection.
  if n==QuestFrame and QuestInfoFrame.questLog then
   if QuestFrameRewardPanel:IsShown()then QuestFrameRewardPanel_OnShow()
   elseif QuestFrameDetailPanel and QuestFrameDetailPanel:IsShown()then QuestFrameDetailPanel_OnShow(QuestFrameDetailPanel)end
  end
 end
end

-- Follow the native dialog through greeting, offer, progress and turn-in.
-- Background quest updates must not reopen a manually closed log.
local questDialogs={
 QUEST_GREETING='QuestFrameGreetingPanel',QUEST_DETAIL='QuestFrameDetailPanel',
 QUEST_PROGRESS='QuestFrameProgressPanel',QUEST_COMPLETE='QuestFrameRewardPanel'
}
local pendingNPC
local function openQuestLog(frame)
 if not frame:IsShown()then return end
 if A:Locked()then pendingNPC=frame;return end
 if not QuestLogFrame:IsShown()then ShowUIPanel(QuestLogFrame)end
 syncNPC()
end
local function onQuestDialog(frame,event)
 if event=='GOSSIP_SHOW' then
  questGossip=frame:IsShown() and (GetNumGossipAvailableQuests()>0 or GetNumGossipActiveQuests()>0)
  if not questGossip then
   if pendingNPC==frame then pendingNPC=nil end
   syncNPC();return
  end
 else
  local panel=_G[questDialogs[event]]
  if not panel or not panel:IsShown()then return end
 end
 openQuestLog(frame)
end
local function onNPCClosed(frame)
 if pendingNPC==frame then pendingNPC=nil end
 if frame==GossipFrame then questGossip=nil end
 syncNPC()
end

-- Track the title separately so the log buttons retain their handlers.
local drag,original
local function syncQuestLog()
 local q=QuestLogFrame
 if not q:IsShown() or A:Locked() then drag=nil;return end
 local left,bottom=q:GetLeft(),q:GetBottom()
 if not left or not bottom then return end
 local ui=UIParent:GetEffectiveScale()
 local scale=q:GetEffectiveScale()/ui
 local p=GMMPandaDB.points.QuestLog
 if drag then
  local mx,my=GetCursorPosition()
  if drag.moved or mx~=drag.mx or my~=drag.my then
   drag.moved=true
   p=p or {'BOTTOMLEFT'}
   p[2]=drag.x+(mx-drag.mx)/ui;p[3]=drag.y+(my-drag.my)/ui
   GMMPandaDB.points.QuestLog=p
  end
 end
 if not p then return end
 local x=math.max(0,math.min(p[2],UIParent:GetWidth()-q:GetWidth()*scale))
 local y=math.max(0,math.min(p[3],UIParent:GetHeight()-q:GetHeight()*scale))
 if drag then p[2]=x;p[3]=y end
 if math.abs(left*scale-x)<.5 and math.abs(bottom*scale-y)<.5 then return end
 if not original then original={q:GetPoint()}end
 q:ClearAllPoints();q:SetPoint('BOTTOMLEFT',UIParent,'BOTTOMLEFT',x/scale,y/scale)
 local f=A.frames.Quests
 if f and f:IsShown()then f:Dock()end
end
local function beginQuestDrag(_,button)
 if button~='LeftButton' or A:Locked()then return end
 local q=QuestLogFrame
 if not q:IsShown() or not q:GetLeft() or not q:GetBottom()then return end
 local scale=q:GetEffectiveScale()/UIParent:GetEffectiveScale()
 local mx,my=GetCursorPosition()
 drag={mx=mx,my=my,x=q:GetLeft()*scale,y=q:GetBottom()*scale}
end
local function endQuestDrag(_,button)
 if drag and button=='LeftButton'then syncQuestLog();drag=nil end
end
function A:ResetQuestLogPosition()
 drag=nil
 GMMPandaDB.points.QuestLog=nil
 local q=QuestLogFrame
 if original and original[1] and q and q:IsShown() and not self:Locked()then
  q:ClearAllPoints();q:SetPoint(unpack(original))
  local f=self.frames.Quests;if f and f:IsShown()then f:Dock()end
 end
 original=nil
end
-- Both the L companion and the GM page use identical targeting and travel rules.
local function questControls(f,parent,expanded)
 local y=expanded and -358 or -74
 local x2=expanded and 157 or 173
 local w=expanded and 133 or 147
 f.party=N:Check(parent,A:L('party'),expanded and 15 or 164,expanded and -322 or -42,function()f:Refresh()end)
 f.questTitle=N:Text(parent,'',15,expanded and -14 or -35,expanded and 272 or 145,not expanded)
 f.find=N:Button(parent,A:L('find'),15,y,w,26,function()A:FindQuestObjective()end)
 N:Hint(f.find,A:L('find'),A:L('questObjectiveHint'))
 f.complete=N:Button(parent,A:L('complete'),x2,y,w-1,26,nil,true);f.complete:RegisterForClicks('LeftButtonUp')
 f.complete:SetScript('OnEnter',function(b)if A.cover.owner~=b then A:PrepareActionCover(b)end end)
 local function completeSelf()
  local id=A:CurrentQuest();if not id then return end
  if not UnitIsUnit('target','player')then A:Print(A:L('selfTargetFail'),true);return end
  if A:Send('.quest complete '..id)then f.note:SetText(A:L('pending'))end
 end
 f.complete.gmPost=function(b,mouse)
  if mouse~='LeftButton'then return end
  if b.gmMacro then f.note:SetText(A:L('pending'))else completeSelf()end
 end
 f.complete:SetScript('OnClick',function(b,mouse)
  if mouse~='LeftButton'then return end
  if A:Locked()then A:Print(A:L('combat'),true);return end
  if not b.gmMacro then completeSelf()end
 end)
 f.start=N:Button(parent,A:L('start'),15,y-33,w,26,function()A:StartQuestTravel('start')end)
 f.finish=N:Button(parent,A:L('finish'),x2,y-33,w-1,26,function()A:StartQuestTravel('finish')end)
 if A.TravelButton then A:TravelButton(f.find);A:TravelButton(f.start);A:TravelButton(f.finish)end
 N:Hint(f.start,A:L('start'),A:L('questLocationHint'));N:Hint(f.finish,A:L('finish'),A:L('questLocationHint'))
 f.note=N:Text(parent,'',15,y-74,expanded and 272 or 300,true);f.note:SetHeight(expanded and 75 or 38)
 function f:RefreshButtons()
  if A:Combat()then return end
  local id=A:CurrentQuest()
  if id and not A.questTravel then self.find:Enable()else self.find:Disable()end
  if not A.questTravel and #A:QuestGivers(id,'start')>0 then self.start:Enable()else self.start:Disable()end
  if not A.questTravel and (#A:QuestGivers(id,'finish')>0 or A.data.questEndPoints and A.data.questEndPoints[id])then self.finish:Enable()else self.finish:Disable()end
 end
 function f:Refresh()
  if A:Combat()then return end
  local id,index,title=A:CurrentQuest()
  if expanded then self:RefreshLog(id,index,title)
  else self.questTitle:SetText(id and (title..', '..id)or A:L('questMissing'))end
  -- With party mode off the secure button targets unit "player" before PostClick.
  if id and self.party:GetChecked()then
   local macro={'/stopmacro [combat]','/target [@player]','/say .quest complete '..id}
   for _,member in ipairs(A:QuestParty())do macro[#macro+1]='/target [@'..member.unit..']';macro[#macro+1]='/say .quest complete '..id end
   macro[#macro+1]='/target [@player]';self.complete.gmMacro=table.concat(macro,'\n')
  else self.complete.gmMacro=nil end
  A:SetSecureEnabled(self.complete,id~=nil)
  A:PrepareActionCover(self.complete)
  if A.questTravel and A.questTravel.id~=id then A:CancelQuestTravel('questTravelCancelled')end
  if A.questChoice and A.questChoice.quest~=id then A:CancelQuestTravel('questTravelCancelled')end
  self:RefreshButtons()
  if self.lastQuest~=id then self.lastQuest=id;self.note:SetText((#A:QuestGivers(id,'start')+#A:QuestGivers(id,'finish')>0 or A.data.questEndPoints and A.data.questEndPoints[id])and A:L('questLocationHint')or A:L('locationUnknown'))end
  if expanded then
   if not id then self.note:SetText('')end
  else self:Dock()end
 end
 f:HookScript('OnHide',function()
  f.party:SetChecked(false);f.complete.gmMacro=nil
  A:PrepareActionCover(f.complete);A:CancelQuestTravel()
  if expanded then A:UpdateQuestCompanion()else drag=nil end
 end)
 if QuestLog_SetSelection then hooksecurefunc('QuestLog_SetSelection',function()if f:IsShown()then f:Refresh()end end)end
end
function A:CreateQuests()
 local f=N:Frame('Quests',self:L('quests'),334,195);f:SetFrameStrata('DIALOG')
 questControls(f,f,false)
 function f:Dock()
  if A:Combat()or not QuestLogFrame or not QuestLogFrame:IsShown()then return end
  local left,bottom=QuestLogFrame:GetLeft(),QuestLogFrame:GetBottom();if not left or not bottom then return end
  local ratio=QuestLogFrame:GetEffectiveScale()/UIParent:GetEffectiveScale()
  local right=(left+QuestLogFrame:GetWidth())*ratio;local y=bottom*ratio
  N:FitFrame(self);self:ClearAllPoints()
  local width,height=self:GetWidth()*self:GetScale(),self:GetHeight()*self:GetScale()
  if right-4+width<=UIParent:GetWidth()then
   self:SetPoint('BOTTOMLEFT',UIParent,'BOTTOMLEFT',(right-4)/self:GetScale(),y/self:GetScale())
  elseif left*ratio+4>=width then
   self:SetPoint('BOTTOMRIGHT',UIParent,'BOTTOMLEFT',(left*ratio+4)/self:GetScale(),y/self:GetScale())
  elseif y>=height+8 then
   self:SetPoint('TOPRIGHT',UIParent,'BOTTOMLEFT',right/self:GetScale(),(y+4)/self:GetScale())
  else
   -- The small quest log can occupy almost the whole screen. Keep the title,
   -- party checkbox and actions visible above its lower-right corner.
   self:SetPoint('BOTTOMRIGHT',UIParent,'BOTTOMLEFT',math.min(UIParent:GetWidth()-4,right-4)/self:GetScale(),math.max(4,y+4)/self:GetScale())
  end
 end
 f:RegisterForDrag()
 f:SetScript('OnMouseDown',beginQuestDrag);f:SetScript('OnMouseUp',endQuestDrag)
 f:EnableMouse(true);f:SetScript('OnEnter',function()f:Refresh()end)
 f:Refresh()
end
function A:CreateQuestPanel()
 local f=N:Frame('QuestPanel',self:L('questPanel'));N:Menu(f)
 local detail=CreateFrame('Frame',nil,f);detail:SetPoint('TOPLEFT',286,-45);detail:SetSize(304,552);N:Panel(detail,true)
 questControls(f,detail,true)
 f.questTitle:SetHeight(48);f.questTitle:SetJustifyV('TOP')
 f.note:SetJustifyV('TOP')
 local heading=N:Text(f,A:L('questList'),18,-51,256)
 local list=N:List(f,14,-76,264,521,38)
 f.list=list
 local description=N:Text(detail,'',15,-70,272,true);description:SetHeight(102);description:SetJustifyV('TOP')
 local goals=N:Text(detail,'',15,-180,272,true);goals:SetHeight(132);goals:SetJustifyV('TOP')
 local back=N:Button(detail,A:L('questBack'),15,-503,274,29,function()A:CancelQuestTravel('questTravelCancelled')end)
 back:Hide()
 local entries={}
 list.render=function(b,r)
  local selected=not f.choice and r.id==f.selected
  b.icon:Hide();b.title:ClearAllPoints();b.title:SetPoint('LEFT',9,0);b.title:SetWidth(229)
  b.title:SetText(r.text or (r.name..', Map '..r.map))
  b:SetBackdropBorderColor(selected and 1 or .5,selected and .82 or .45,selected and .1 or .3,1)
  if selected then b:LockHighlight()else b:UnlockHighlight()end
 end
 function f:Choose(key,rows,action)
  self.choice={quest=A:CurrentQuest(),action=action,page=list.page}
  A.questChoice=self.choice
  heading:SetText(A:L(key));back:Show();list:SetData(rows)
  A:QuestTravelNote(key)
 end
 function f:EndChoice()
  list.page=self.choice.page;self.choice=nil;A.questChoice=nil
  heading:SetText(A:L('questList'));back:Hide();list.data=entries;list:Refresh()
 end
 list.onSelect=function(row,mouse)
  if mouse~='LeftButton' or A:Combat()then return end
  local choice=f.choice
  if choice then
   if choice.quest~=A:CurrentQuest()then A:CancelQuestTravel('questTravelCancelled');return end
   f:EndChoice();choice.action(row);return
  end
  local index=GetQuestLogIndexByID(row.id)
  if index and index>0 then
   if QuestLogFrame and QuestLogFrame:IsShown() and QuestLog_SetSelection then QuestLog_SetSelection(index)
   else SelectQuestLogEntry(index)end
  end
  f:Refresh()
 end
 function f:RefreshLog(id,index,title)
  local count,selected=0
  for i=1,GetNumQuestLogEntries()do
   local name,level,_,_,header,_,done,_,qid=GetQuestLogTitle(i)
   if not header and name and qid and qid>0 then
    count=count+1
    local row=entries[count]or {};entries[count]=row
    row.id=qid
    row.text=(level and level>0 and ('['..level..'] ')or '')..name..(done==1 and (' |cff70ff80('..A:L('questDone')..')|r')or '')
    if qid==id then selected=count end
   end
  end
  for i=#entries,count+1,-1 do entries[i]=nil end
  if not self.choice then
   if selected and id~=self.selected then list.page=math.ceil(selected/list.perPage)end
   list.data=entries;self.selected=id;list:Refresh()
  end
  if not id then
   self.questTitle:SetText(A:L(count==0 and 'questEmpty'or 'questMissing'))
   description:SetText('');goals:SetText('');return
  end
  self.questTitle:SetText(title..'\n|cffffffffID '..id..'|r')
  local _,objective=GetQuestLogQuestText()
  description:SetText(objective or '')
  local lines={}
  for i=1,GetNumQuestLeaderBoards(index)or 0 do
   local text,_,done=GetQuestLogLeaderBoard(i,index)
   if text then lines[#lines+1]=(done and '|cff70ff80'or '|cffffffff')..text..'|r'end
  end
  goals:SetText(#lines>0 and ('|cffffd100'..A:L('questGoals')..'|r\n'..table.concat(lines,'\n'))or '')
 end
 local function open()
  A:UpdateQuestCompanion()
  f:Refresh()
 end
 f:HookScript('OnShow',open);open()
end
function A:UpdateQuestCompanion()
 if self:Combat()then return end
 local f=self.frames.Quests
 if not questPanel() and GMMPandaDB.questCompanion and QuestLogFrame and QuestLogFrame:IsShown()then
  if not f then self:CreateQuests();f=self.frames.Quests end
  f:Show();f:Refresh()
 elseif f then f:Hide()end
end
function A:InstallQuestCompanion()
 if self.questCompanionHooked or not QuestLogFrame then return end
 self.questCompanionHooked=true
 local grip=CreateFrame('Frame',nil,QuestLogFrame)
 grip:SetPoint('TOPLEFT',60,0);grip:SetPoint('TOPRIGHT',-32,0);grip:SetHeight(24)
 grip:EnableMouse(true)
 grip:SetScript('OnMouseDown',beginQuestDrag)
 grip:SetScript('OnMouseUp',endQuestDrag)
 if QuestFrame and QuestLogDetailScrollFrame then
  -- The doublewide panel slot normally closes the log for every NPC.
  QuestLogFrame:SetAttribute('UIPanelLayout-defined',true)
  QuestLogFrame:SetAttribute('UIPanelLayout-area',nil)
  if QuestLogFrame:GetNumPoints()==0 then place(QuestLogFrame,'TOPLEFT',UIParent,'TOPLEFT',16,-116)end
  tinsert(UISpecialFrames,'QuestLogFrame')
  QuestFrame:HookScript('OnShow',syncNPC)
  QuestFrame:HookScript('OnHide',onNPCClosed)
  QuestFrame:HookScript('OnEvent',onQuestDialog)
  if GossipFrame then
   GossipFrame:HookScript('OnEvent',onQuestDialog)
   GossipFrame:HookScript('OnHide',onNPCClosed)
  end
  hooksecurefunc('QuestLog_UpdateQuestDetails',syncNPC)
 end
 if QuestLogScrollFrame and QuestLog_Update then
  hooksecurefunc('QuestLog_Update',showQuestLevels)
  -- HybridScrollFrame retains its own reference to the original update.
  if QuestLogScrollFrame.update then hooksecurefunc(QuestLogScrollFrame,'update',showQuestLevels)end
  showQuestLevels()
 end
 local elapsed=0
 grip:SetScript('OnUpdate',function(_,dt)
  elapsed=elapsed+dt
  if not drag and elapsed<.15 then return end
  elapsed=0;syncQuestLog();if dock then syncNPC()end
 end)
 QuestLogFrame:HookScript('OnShow',function()syncQuestLog();syncNPC();A:UpdateQuestCompanion()end)
 QuestLogFrame:HookScript('OnHide',function()
  drag=nil;pendingNPC=nil
  -- Closing L should not send the attached dialog back to the top left.
  if dock and dock.frame:IsShown() and not A:Locked()then HideUIPanel(dock.frame)end
  syncNPC();A:UpdateQuestCompanion()
 end)
 self:UpdateQuestCompanion()
end
A:On('PLAYER_LOGIN',function()A:InstallQuestCompanion()end)
A:On('ADDON_LOADED',function()if A.ready then A:InstallQuestCompanion()end end)
A:On('PLAYER_REGEN_ENABLED',function()
 local frame=pendingNPC;pendingNPC=nil
 if frame then openQuestLog(frame)end
 syncNPC();A:UpdateQuestCompanion()
end)
for _,event in ipairs({'QUEST_LOG_UPDATE','QUEST_ACCEPTED','QUEST_REMOVED','PLAYER_REGEN_ENABLED'})do
 A:On(event,function()local f=activeHelper();if f and f:IsShown()then f:Refresh()end end)
end
