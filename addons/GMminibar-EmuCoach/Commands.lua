local A=GMMPanda;local N=A.UI
-- EmuCoach 8.1 command levels with the 3.9.14 launcher policy. Server enforces access.
A.actions={
 {key='repair',icon='Interface\\Icons\\Trade_BlackSmithing',command='.repairitems'},
 {key='cooldown',icon='Interface\\Icons\\Spell_Nature_TimeStop',command='.cooldown'},
 {key='combatStop',icon='Interface\\Icons\\Ability_Rogue_Feint',command='.combatstop',named=true},
 {key='unstuck',icon='Interface\\Icons\\INV_Misc_Rune_01',command='.unstuck',self=true,playerName=true},
 {key='dismount',icon='Interface\\Icons\\Ability_Mount_RidingHorse',command='.dismount',self=true},
 {key='demorph',icon='Interface\\Icons\\Spell_Shadow_Twilight',command='.demorph'},
 {key='waterwalk',icon='Interface\\Icons\\Spell_Frost_WindWalkOn',command='.cheat waterwalk',toggle=true},
 {key='save',icon='Interface\\Icons\\INV_Misc_Book_09',command='.save',self=true},
 {key='revive',icon='Interface\\Icons\\Spell_Holy_Resurrection',command='.revive',named=true,keepTarget=true,hint='reviveHint'},
 {key='gm',icon='Interface\\Icons\\INV_Misc_Food_54',command='.gm',toggle=true,self=true},
 {key='god',icon='Interface\\Icons\\Spell_Holy_PowerWordShield',command='.cheat god',toggle=true,self=true},
 {key='fly',icon='Interface\\Icons\\Spell_Magic_FeatherFall',command='.gm fly',toggle=true},
 {key='up1',icon='Interface\\Icons\\Spell_Holy_InnerFire',command='.levelup 1',named=true,delta=1},
 {key='down1',icon='Interface\\Icons\\Spell_Shadow_EnslaveDemon',command='.levelup -1',named=true,delta=-1},
 {key='up10',icon='Interface\\Icons\\Spell_Holy_InnerFire',command='.levelup 10',named=true,delta=10},
 {key='down10',icon='Interface\\Icons\\Spell_Shadow_EnslaveDemon',command='.levelup -10',named=true,delta=-10},
 {key='explore',icon='Interface\\Icons\\INV_MISC_MAP_01',command='',localMap=true},
 {key='taxi',icon='Interface\\Icons\\ABILITY_MOUNT_GYROCOPTORELITE',command='.cheat taxi',toggle=true},
 {key='gold',icon='Interface\\Icons\\INV_MISC_COIN_02',command='.modify money 10000000'},
 {key='maxskill',icon='Interface\\Icons\\TRADE_BLACKSMITHING',command='',maxSkills=true,self=true},
 {key='cast',icon='Interface\\Icons\\SPELL_NATURE_ASTRALRECALGROUP',command='.cheat casttime',toggle=true,self=true},
 {key='power',icon='Interface\\Icons\\SPELL_NATURE_LIGHTNING',command='.cheat power',toggle=true,self=true},
 {key='largestBag',icon='Interface\\Icons\\INV_Misc_Bag_08',command='.additem 1100 1',self=true,hint='largestBagHint'},
 {key='maxRep',icon='Interface\\Icons\\INV_BannerPVP_02',command='',self=true,hint='maxRepHint'},
 {key='npcInfo',icon='Interface\\Icons\\INV_Misc_Book_09',command='.npc info',npc=true,hint='npcInfoHint'},
 {key='respawn',icon='Interface\\Icons\\SPELL_NATURE_REINCARNATION',command='.respawn',creature=true},
 {key='summon',icon='Interface\\Icons\\SPELL_NATURE_GROUNDINGTOTEM',command='.summon',playerRequired=true,named=true,hint='summonHint'},
 {key='appear',icon='Interface\\Icons\\SPELL_ARCANE_BLINK',command='.appear',playerRequired=true,named=true,hint='appearHint'},
}
A.byAction={};for _,r in ipairs(A.actions)do A.byAction[r.key]=r end
-- Read the character's actual faction list only on demand. Restore collapsed
-- sections inside out. Selections use faction IDs, never transient row indices.
local function reputationRows()
 local rows,seen,opened={},{},{}
 local i=1
 while i<=GetNumFactions()do
  local name,_,_,_,_,value,_,_,header,collapsed,hasRep,watched,_,id=GetFactionInfo(i)
  if header and collapsed and ExpandFactionHeader and CollapseFactionHeader then
   ExpandFactionHeader(i);opened[#opened+1]=i
  end
  if name and id and id>0 and value and not seen[id]and (not header or hasRep)
   and not (GetFriendshipReputation and (GetFriendshipReputation(id)or 0)>0)then
   rows[#rows+1]={id=id,name=name,value=value,watched=watched};seen[id]=true
  end
  i=i+1
 end
 for j=#opened,1,-1 do CollapseFactionHeader(opened[j])end
 return rows
end
function A:MaxReputation(entry)
 local f=self.frames.Utilities;if not f then return end
 GameTooltip:Hide()
 local rows=reputationRows()
 if #rows==0 then self:Print(self:L('repEmpty'));return end
 local p=f.repPicker
 if not p then
  p=CreateFrame('Frame',nil,f);f.repPicker=p;p:SetPoint('TOPLEFT',14,-47);p:SetSize(576,522)
  p:SetFrameLevel(f:GetFrameLevel()+8);p:EnableMouse(true);N:Panel(p)
  N:Text(p,self:L('repChoose'),17,-19,255)
  p.list=N:List(p,12,-45,552,420,35,2)
  function p:update()
   local count=0
   for _ in pairs(self.selected)do count=count+1 end
   self.apply:SetText(A:L('repApply'):format(count))
   A:SetSecureEnabled(self.apply,count>0 and not self.running)
   self.list:Refresh()
  end
  p.all=N:Button(p,self:L('repAll'),267,-12,95,25,function()
   if p.running then return end
   for _,r in ipairs(p.list.data)do if r.value<42999 then p.selected[r.id]=true end end
   p:update()
  end)
  p.none=N:Button(p,self:L('repNone'),366,-12,98,25,function()
   if not p.running then p.selected={};p:update()end
  end)
  N:Button(p,self:L('cancel'),468,-12,92,25,function()p:Hide()end)
  p.note=N:Text(p,'',18,-478,366,true);p.note:SetMaxLines(2)
  p.apply=N:Button(p,'',390,-475,168,29)
  for _,b in ipairs(p.list.rows)do
   b.icon:SetTexture('Interface\\Buttons\\UI-CheckBox-Check')
   b.title:ClearAllPoints();b.title:SetPoint('LEFT',30,0);b.title:SetWidth(164);b.title:SetMaxLines(1)
   b.value=N:Text(b,'',195,-10,56,true);b.value:SetJustifyH('RIGHT')
  end
  p.list.render=function(b,r)
   local on=p.selected[r.id]
   if on then b.icon:Show()else b.icon:Hide()end
   b:SetBackdropBorderColor(on and 1 or .4,on and .82 or .4,on and .1 or .4,1)
   b.title:SetText((r.watched and '|cffffd200★ |r'or '')..r.name)
   b.value:SetText(r.value>=42999 and '|cff77ee88MAX|r'or tostring(r.value))
   A:SetSecureEnabled(b,not p.running and r.value<42999)
  end
  p.list.onSelect=function(r,mouse)
   if p.running or r.value>=42999 or mouse~='LeftButton'then return end
   p.selected[r.id]=not p.selected[r.id]or nil;p:update()
  end
  self:SecureAction(p.apply,function()
   if p.running or not UnitIsUnit('target','player')then A:Print(A:L('selfTargetFail'),true);return end
   local queue={}
   for _,r in ipairs(reputationRows())do
    if p.selected[r.id]and r.value<42999 then queue[#queue+1]=r end
   end
   if #queue==0 then A:Print(A:L('repAtMax'));p:Hide();return end
   p.running=queue;p.all:Disable();p.none:Disable();p:update()
   local function send(i)
    if p.running~=queue then return end
    if not UnitIsUnit('target','player')then p:Hide();A:Print(A:L('selfTargetFail'),true);return end
    local r=queue[i]
    if not A:SendUtility(entry,'.modify reputation '..r.id..' 42999','LeftButton')then p:Hide();return end
    p.note:SetText(('%d / %d   %s'):format(i,#queue,r.name))
    if i<#queue then A:After(.4,function()send(i+1)end)
    else p:Hide();A:Print(A:L('repSent'):format(i))end
   end
   send(1)
  end)
  p:SetScript('OnHide',function()p.running=nil end)
  f:HookScript('OnHide',function()p:Hide()end)
 end
 p.selected={};p.note:SetText(self:L('repNote'));p.all:Enable();p.none:Enable()
 p.list:SetData(rows);p:update();p:Show()
end
-- EmuCoach has no group revive command. Snapshot the clicked party by GUID,
-- then recheck each unit immediately before sending its own named command.
local reviveBatch
local function reviveUnit(m)
 if m.party or (m.unit=='target' and UnitGUID('target')~=m.guid)then
  for i=1,4 do
   local u='party'..i
   if UnitGUID(u)==m.guid then return u end
  end
 elseif UnitGUID(m.unit)==m.guid then return m.unit end
end
local function reviveName(u)
 if not u or not UnitExists(u) or not UnitIsPlayer(u) or not UnitIsConnected(u) then return end
 if u=='target' and not UnitIsFriend('player',u)then return end
 local name,realm=UnitName(u)
 if realm and realm~='' and realm:gsub('%s','')~=GetRealmName():gsub('%s','')then return end
 if A:ValidName(name) and name~=UNKNOWNOBJECT and name~=UNKNOWN then return name end
end
local function reviveNote(msg,err)
 local f=A.frames.Utilities
 if f and f:IsShown()then f.note:SetText(msg)end
 A:Print(msg,err)
end
A:On('PLAYER_LEAVING_WORLD',function()reviveBatch=nil end)
function A:ReviveAllies(single,mouse)
 if reviveBatch then reviveNote(self:L('reviveBusy'));return end
 local queue,seen={},{}
 local function add(u,party)
  local name=reviveName(u)
  if not name or not UnitIsDeadOrGhost(u)then return end
  local guid=UnitGUID(u)
  if not guid then return end
  if seen[guid]then
   if party then seen[guid].party=true end
   return
  end
  local m={unit=u,guid=guid,name=name,party=party}
  seen[guid]=m;queue[#queue+1]=m
 end
 if not single then add('player')end
 add('target')
 if not single then for i=1,4 do add('party'..i,true)end end
 if #queue==0 then reviveNote(self:L(single and 'reviveSelect' or 'reviveEmpty'),true);return end
 reviveBatch=queue
 local function confirm()
  if reviveBatch~=queue then return end
  reviveBatch=nil
  local alive=0
  for _,m in ipairs(queue)do
   local u=reviveUnit(m)
   if reviveName(u)==m.name and not UnitIsDeadOrGhost(u)then alive=alive+1 end
  end
  local ok=alive==#queue
  reviveNote(A:L(ok and 'reviveDone' or 'revivePartial'):format(alive,#queue),not ok)
 end
 local function step(i)
  if reviveBatch~=queue then return end
  local m=queue[i]
  local u=reviveUnit(m)
  if reviveName(u)==m.name and UnitIsDeadOrGhost(u)then
   A:SendUtility(A.byAction.revive,'.revive '..m.name,mouse)
  end
  if i<#queue then A:After(.35,function()step(i+1)end)
  else A:After(1.5,confirm)end
 end
 step(1)
end
-- The server owns this state. Never flip a saved button value before a reply.
local modeCheck
local function readMode(first,second)
 local request=modeCheck
 if not request then return end
 local s=A:Trim(type(first)=='string' and first or second):gsub('|c%x%x%x%x%x%x%x%x',''):gsub('|r',''):lower()
 local on=s=='gm mode is on' or s=='gm 모드: 켬'
 if not on and s~='gm mode is off' and s~='gm 모드: 끔' then return end
 A.toggles.gm=on
 if request.phase=='read' then
  request.phase='queued';request.goal=not on
  A:After(0,function()
   if modeCheck~=request then return end
   request.phase='write'
   if not A:SendUtility(request.entry,request.goal and '.gm on' or '.gm off',request.mouse) then modeCheck=nil end
  end)
 elseif request.phase=='write' and request.goal==on then
  modeCheck=nil
  A:Print(A:L(on and 'staffViewOn' or 'staffViewOff'))
 end
end
for _,event in ipairs({'CHAT_MSG_SYSTEM','UI_INFO_MESSAGE','UI_ERROR_MESSAGE'})do A:On(event,readMode)end
A:On('PLAYER_LEAVING_WORLD',function()modeCheck=nil end)
local function toggleView(entry,mouse)
 if modeCheck then return end
 if A.EntryBusy and A:EntryBusy() then A:Print(A:L('trCheck'),true);return end
 local request={phase='read',entry=entry,mouse=mouse}
 modeCheck=request
 if not A:SendUtility(entry,'.gm',mouse) then modeCheck=nil;return end
 A:After(5,function()
  if modeCheck==request then modeCheck=nil;A:Print(A:L('staffViewLimit'),true)end
 end)
end
function A:ViewBusy()return modeCheck~=nil end
function A:ExecuteAction(entry,mouse,name)
 if not entry then return end
 if entry.key=='gm' then toggleView(entry,mouse);return end
 if entry.key=='revive' then
  if name then
   if self:ValidName(name)then self:SendUtility(entry,'.revive '..name,mouse)end
  elseif mouse=='RightButton' and not UnitExists('target')then self:NamePrompt(entry)
  else self:ReviveAllies(mouse=='RightButton' or mouse=='MiddleButton' or IsShiftKeyDown(),mouse)end
  return
 end
 if entry.localMap then self:SetMapReveal(mouse~='RightButton');return end
 if entry.key=='maxRep' then self:MaxReputation(entry);return end
 if mouse=='RightButton' and entry.self then self:Print(self:L('selfOnly'),true);return end
 if entry.key=='largestBag' and not UnitIsUnit('target','player')then self:Print(self:L('selfTargetFail'),true);return end
 if entry.npc then
  if not self:IsCreature(UnitGUID('target'))then self:Print(self:L('selectNpc'),true);return end
  self:SendUtility(entry,entry.command,mouse);return
 end
 if entry.maxSkills then self:MaximizeLearnedSkills(entry);return end
 if entry.creature then
  if mouse=='RightButton' then
   local guid=UnitGUID('target')or ''
   if not A:IsCreature(guid)or not UnitIsDeadOrGhost('target')then self:Print(self:L('respawnSelect'),true);return end
  elseif UnitExists('target')then self:Print(self:L('respawnClearFailed'),true);return end
  self:SendUtility(entry,entry.command,mouse);return
 end
 local other=mouse=='RightButton' and not entry.self
 if entry.playerRequired or other then
  name=name or (UnitIsPlayer('target') and not UnitIsUnit('target','player') and UnitName('target'))
  if not name then self:NamePrompt(entry);return end
 end
 local cmd=entry.command
 if entry.playerName then cmd=cmd..' '..self:PlayerName()end
 if entry.toggle then
  local unit=other and (UnitGUID('target') or name) or UnitGUID('player')
  local key=tostring(unit)..':'..entry.key
  local nextValue=not self.toggles[key];self.toggles[key]=nextValue
  cmd=cmd..' '..(nextValue and 'on' or 'off')
 end
 if entry.delta and name then cmd='.levelup '..name..' '..entry.delta
 elseif entry.named and name then cmd=cmd..' '..name end
 self:SendUtility(entry,cmd,mouse)
end
-- 5.4.8의 대상 번호는 0xF13... 형식이다
function A:IsCreature(guid)local t=tonumber((guid or ''):sub(5,5),16);return t~=nil and bit.band(t,7)==3 end
function A:MaximizeLearnedSkills(entry)
 if self:Combat()then self:Print(self:L('combat'),true);return end
 if not UnitIsUnit('target','player')then self:Print(self:L('selfTargetFail'),true);return end
 if not self:RequireData('Professions')then return end
 local count=0
 for _,p in ipairs(self.data.professions)do
  local rank,cap=self:ProfessionState(p.id)
  if cap>0 and rank<cap then self:SendUtility(entry,'.setskill '..p.id..' '..cap..' '..cap,'LeftButton');count=count+1 end
 end
 if count==0 then self:Print(self:L('skillsAlreadyMax'));if self.frames.Utilities then self.frames.Utilities.note:SetText(self:L('skillsAlreadyMax'))end end
end
function A:SendUtility(entry,command,mouse)
 local record={key=entry.key,command=command,mouse=mouse,time=time(),version=self.version,replies={},status='sent'}
 if entry.creature then record.creatureGUID=UnitGUID('target');record.deadBefore=UnitIsDeadOrGhost('target')or false end
 self.utilityRequest={record=record,expires=GetTime()+3}
 GMMPandaDiagnostics.utilityHistory=GMMPandaDiagnostics.utilityHistory or {}
 local history=GMMPandaDiagnostics.utilityHistory;history[#history+1]=record;if #history>20 then table.remove(history,1)end
 self.sendingUtility=true;local sent=self:Send(command);self.sendingUtility=nil
 if not sent then record.status='notSent';self.utilityRequest=nil;return false end
 if self.frames.Utilities then self.frames.Utilities.note:SetText(self:L(entry.creature and 'respawnSent'or 'pending'))end
 if entry.creature and record.creatureGUID then self:After(.8,function()
  if UnitGUID('target')==record.creatureGUID then
   record.deadAfter=UnitIsDeadOrGhost('target')or false
   if record.deadBefore and not record.deadAfter then record.status='confirmed';if A.frames.Utilities then A.frames.Utilities.note:SetText(A:L('respawnConfirmed'))end end
  end
 end)end
 return true
end
A:On('GMM_SERVER_REPLY',function(message)
 local request=A.utilityRequest;if not request or GetTime()>request.expires then return end
 local record=request.record;if #record.replies>=8 then return end
 local text=tostring(message):gsub('[\r\n]+',' '):sub(1,600);record.replies[#record.replies+1]=text;record.status='reply'
 if A.frames.Utilities then A.frames.Utilities.note:SetText(A:L('serverReply')..': '..text)end
end)
function A:NamePrompt(entry)
 if self:Combat() then return end
 local f=self.frames.NamePrompt
 if not f then
  f=N:Frame('NamePrompt',self:L('enterName'),360,150);f:SetFrameStrata('DIALOG')
  f.edit=N:Edit(f,18,-45,324);f.hint=N:Text(f,'',18,-113,324,true)
  f.ok=N:Button(f,self:L('apply'),18,-80,155,25,nil,true)
  N:Button(f,self:L('cancel'),187,-80,155,25,function()f:Hide()end)
  f.ok.gmPost=function()
   if A:Combat() then return end
   local name=A:Trim(f.edit:GetText());if not A:ValidName(name)then A:Print(A:L('invalid'),true);return end
   if not f.entry.named and (not UnitIsPlayer('target') or UnitName('target')~=name)then A:Print(A:L('notFound'),true);return end
   A:ExecuteAction(f.entry,'RightButton',name);f:Hide()
  end;f.ok.gmPlain=true;f.ok:SetScript('OnClick',function(b)b.gmPost(b)end)
  f.edit:SetScript('OnTextChanged',function(e)
   if A:Combat() then return end
   local name=A:Trim(e:GetText())
   if A:ValidName(name) and f.entry and not f.entry.named then
    f.ok.gmMacro='/targetexact '..name
   else f.ok.gmMacro=nil end
  end)
 end
 f.entry=entry;f.ok.travel=entry.key=='appear';f.edit:SetText('');f.hint:SetText(entry.named and '' or self:L('notFound'));f:Show();f.edit:SetFocus()
end
-- Both menus share the same outer bounds and columns.
local width,pad,gap,top=N.mainWidth,16,6,47
local cardWidth=(width-2*pad-gap)/2
local footer=N.mainHeight-42
local function cardMenu(key,title)
 local f=N:Frame(key,A:L(title),width,footer+42);N:Menu(f)
 f.title:SetWidth(140);f.cards={}
 return f
end
local function menuCard(f,i,entry,pitch,space)
 local w=cardWidth-(space or 0)/2
 local x=pad+((i-1)%2)*(w+gap);local y=-top-math.floor((i-1)/2)*pitch
 local b=N:Card(f,'',entry and entry.icon,x,y,w,pitch-2,false,entry and 21 or 0)
 f.cards[i]=b
 return b
end
local function utilityClick(button,mouse,foreign)
 local e=button.entry
 if foreign and e.named then A:ExecuteAction(e,mouse,A:PlayerName());return end
 if foreign and not (e.self and not e.maxSkills)and not (e.toggle and not UnitIsPlayer('target'))then A:Print(A:L('selfTargetFail'),true);return end
 A:ExecuteAction(e,mouse,button.travelName)
end
-- WOW Legends hatchling 26119, menu 47000/6. Last four replace retired Wrath ranks.
A.mainWindows.Phoenix=true
function A:CreatePhoenix()
 local list={34410,29235,16609,24425,22888,15366,65761,64582,68882,66065,1459,20217,1126,21562}
 local ko=A:L('phoenix')=='버프류'
 local function tr(k,e)return ko and k or e end
 local f=cardMenu('Phoenix','phoenix')
 f.title:SetText(tr('불사조 버프','Phoenix buffs'))
 local note=N:Text(f,'',pad,-footer-5,width-2*pad,true)
 local count=N:Text(f,'',pad,-top,width-2*pad,true)
 local active,owned={},{}
 local busy=false
 local function refresh()
  wipe(active)
  for i=1,40 do
   local name,_,_,_,_,_,_,_,_,_,id=UnitBuff('player',i)
   if not name then break end
   if id then active[id]=true end
  end
  local n=0
  for i,id in ipairs(list)do
   local b=f.cards[i]
   if active[id]then n=n+1 end
   b.state:SetText(active[id]and tr('|cff70ef92적용 중|r','|cff70ef92On|r')or tr('|cffaaa697적용|r','|cffaaa697Apply|r'))
  end
  count:SetText(tr('본인 전용    ·    GM Lv.6    ·    적용 중  ','Self only    ·    GM Lv.6    ·    Active  ')..n..' / '..#list)
 end
 local function run(ids,remove)
  if busy then return end
  local i=0
  busy=true
  local function step()
   if not f:IsVisible()or A:Locked()or not A:SelfTargeted()or UnitIsDeadOrGhost('player')then
    busy=false;note:SetText(tr('중단됨 · 전투 밖에서 본인을 선택하세요.','Stopped. Select yourself out of combat.'));return
   end
   refresh()
   repeat i=i+1 until not ids[i]or (remove and active[ids[i]] and (#ids==1 or owned[ids[i]]))or (not remove and not active[ids[i]])
   local id=ids[i]
   if not id then
    busy=false;note:SetText(tr('클릭으로 적용 또는 해제 · 전체 해제는 이 창에서 추가한 버프만 해제합니다.','Click to toggle. Clear removes only buffs added here.'));return
   end
   note:SetText((remove and tr('해제 요청  ','Removing  ')or tr('적용 요청  ','Applying  '))..(GetSpellInfo(id)or id)..'   '..i..' / '..#ids)
   if not A:Send((remove and '.unaura 'or '.aura ')..id,'phoenix')then busy=false;return end
   if remove then owned[id]=nil else owned[id]=true end
   A:After(.65,step)
  end
  step()
 end
 local function action(text,x,w,fn)
  local b=N:Button(f,text,x,-12,w,25)
  A:SecureAction(b,fn)
  return b
 end
 action(tr('전체 적용','Apply all'),164,106,function()run(list,false)end)
 action(tr('전체 해제','Clear mine'),278,106,function()run(list,true)end)
 local sickness=action(tr('부활 후유증 제거','Clear sickness'),392,136,function()
  if not busy and not A:Locked()then A:Send('.unaura 15007','phoenix')end
 end)
 N:Hint(sickness,GetSpellInfo(15007)or '15007','.unaura 15007')
 for i,id in ipairs(list)do
  local name,_,icon=GetSpellInfo(id)
  local x=pad+((i-1)%2)*(cardWidth+gap)
  local y=-top-26-math.floor((i-1)/2)*70
  local b=N:Card(f,name or tostring(id),icon,x,y,cardWidth,62,false,28)
  f.cards[i]=b
  b.label:ClearAllPoints();b.label:SetPoint('TOPLEFT',14,-12)
  b.state=N:Text(b,'',14,-35,74,true)
  N:Text(b,'|cffad9c79'..id..(i>10 and tr('  ·  판다리아','  ·  MoP')or '')..'|r',92,-35,142,true)
  N:Hint(b,name or tostring(id),tr('본인에게 적용 · 다시 클릭하면 해제','Click to toggle on yourself')..'\nGM Lv.6   .aura '..id)
  A:SecureAction(b,function()refresh();run({id},active[id])end)
 end
 f:HookScript('OnShow',refresh)
 f:HookScript('OnHide',function()f:UnregisterEvent('UNIT_AURA')end)
 f:HookScript('OnShow',function()f:RegisterUnitEvent('UNIT_AURA','player')end)
 f:RegisterUnitEvent('UNIT_AURA','player')
 f:HookScript('OnEvent',function(_,event,unit)if event=='UNIT_AURA' and unit=='player'then refresh()end end)
 note:SetText(tr('버프를 클릭하면 적용되고 다시 클릭하면 해제됩니다. 전체 적용은 기존 버프를 건너뜁니다.','Click to toggle. Apply all skips active buffs.'))
 refresh()
end

function A:CreateUtilities()
 local f=cardMenu('Utilities','utilities')
 f.note=N:Text(f,self:L('selfOther'),pad+4,-footer-5,width-2*pad-8,true)
 f.note:SetMaxLines(2)
 local pitch=math.floor((footer-top)/math.ceil(#A.actions/2))
 for i,entry in ipairs(A.actions)do
  local b=menuCard(f,i,entry,pitch)
  if entry.key=='maxRep'then
   b:RegisterForClicks('LeftButtonUp','RightButtonUp')
   b:SetScript('OnClick',function(s)A:MaxReputation(s.entry)end)
  else A:SecureAction(b,utilityClick,true,true)end
 end
 function f:Refresh()
  for i,b in ipairs(self.cards)do
   b.entry=A.actions[i]
   if b.entry then
    b.requirePlayer=b.entry.keepTarget or b.entry.playerRequired or b.entry.creature or b.entry.localMap or b.entry.npc
    b.clearTarget=b.entry.creature
    b:Show();local r=b.entry;b.icon:SetTexture(r.icon);b.label:SetText(A:L(r.key)..(r.toggle and ' ON/OFF' or ''))
    N:Hint(b,A:L(r.key),r.hint and A:L(r.hint)or r.localMap and A:L('mapRevealHint')or r.maxSkills and A:L('maxSkillsHint')or r.command..'\n'..(r.creature and A:L('respawnHint')or r.self and A:L('selfOnly')or A:L('selfOther')))
   else b:Hide()end
  end
 end
 f:Refresh()
 local coins=N:Edit(f,226,-12,78,'')
 coins:SetNumeric(true);coins:SetMaxLetters(7)
 N:Text(f,'배틀코인',163,-19,61,true)
 local function charge()
  coins:ClearFocus()
  if A:Locked() then A:Print('전투 종료 후 사용하세요.');return end
  local amount=tonumber(coins:GetText())
  if not amount or amount<1 or amount>999999 or amount~=math.floor(amount) then A:Print('1~999999 사이의 정수를 입력하세요.');return end
  local name,realm,guid=UnitName('player'),GetRealmName(),UnitGUID('player')
  if not name or not realm or not guid then A:Print('접속 정보를 확인할 수 없습니다.');return end
  StaticPopupDialogs.GMMPANDA_COINS={
   text=name..' · 배틀코인 '..amount..'개 충전\n현재 GM 계정에 바로 충전할까요?\n확인하면 UI가 다시 로드됩니다.',
   button1=ACCEPT,button2=CANCEL,timeout=0,whileDead=true,hideOnEscape=true,
   OnAccept=function()
    if A:Locked() or guid~=UnitGUID('player') then return end
    GMMPandaDB.coinRequest82=table.concat({time(),math.floor(GetTime()*1000),amount,guid:sub(-8),name,realm},'|')
    ReloadUI()
   end}
  StaticPopup_Show('GMMPANDA_COINS')
 end
 coins:SetScript('OnEnterPressed',charge)
 local request=N:Button(f,'내 계정 충전',310,-12,108,25,charge)
 N:Hint(request,'배틀코인','통합 런처 3.8.3 이상에서 로컬 게임 시작 · GM 7 이상 · Enter → 게임 안에서 확인')
 local d=N:Button(f,self:L('difficulty'),436,-12,86,25,function()A:Show('Difficulty')end)
end
function A:CreateDifficulty()
 local f=N:Frame('Difficulty',self:L('difficulty'),480,290)
 local specs={{'dungeon',1,'normal'},{'dungeon',2,'heroic'},{'raid',3,'raid10n'},{'raid',4,'raid25n'},{'raid',5,'raid10h'},{'raid',6,'raid25h'},{'raid',14,'raidflex'}}
 for i,r in ipairs(specs)do
  N:Button(f,self:L(r[1])..', '..self:L(r[3]),18+((i-1)%2)*232,-50-math.floor((i-1)/2)*39,220,29,function()
   if A:Combat() then return end
   if r[1]=='dungeon' then SetDungeonDifficultyID(r[2]) else SetRaidDifficultyID(r[2])end
  end)
 end
end
-- AreaTable 876. Only the separate history button can initiate a return.
local islandNames={
 ['GM의 안식처']=true,['GM의 섬']=true,['GM Island']=true,
 ['Game Master Island']=true,['GMIsland']=true,['Остров ГМ']=true
}
function A:AtGMIsland()
 return islandNames[GetRealZoneText()] or islandNames[GetZoneText()]
     or islandNames[GetSubZoneText()] or islandNames[GetMinimapZoneText()] or false
end
local islandReadyAt=0
function A:GoIsland()
 if self:Combat() then self:Print(self:L('combat'),true);return end
 if self:AtGMIsland() or GetTime()<islandReadyAt then return end
 if UnitOnTaxi('player')then self:Print(self:L('islandTaxi'),true);return end
 if self:Send('.go xyz 16222.1 16252.1 13.1872 1','travel')then islandReadyAt=GetTime()+1 end
end
-- BEGIN 8.1 command catalog
local commandData=[=[
account	0	run	내 계정 권한	
account addon	8	input	계정 확장팩 설정	#addon
account create	8	input	계정 생성	$account $password
account delete	8	input!	계정 삭제	$account
account email	8	input	이메일 변경	$oldemail $currentpassword $newemail $newemailconfirmation
account lock ip	8	input	계정 IP 잠금	on/off
account onlinelist	9	run	접속 계정 목록	
account password	8	input	비밀번호 변경	$old_password $new_password $new_password [$email]
account set	8	group	계정 설정	$subcommand
account set addon	8	input	계정 확장팩 지정	[$account] #addon
account set gmlevel	8	input!	GM 권한 지정	[$account] #level [#realmid]
account set password	8	input	비밀번호 지정	$account $password $password
account set sec email	8	input	보안 이메일 지정	$accountname $email $emailconfirmation
achievement	6	group	업적 관리	$subcommand
achievement add	6	input	업적 추가	$achievement
additem	5	input	아이템 추가	#itemid/[#itemname]/#shift-click-item-link #itemcount
additemset	6	input	아이템 세트 추가	#itemsetid
announce	6	input	전체 공지	$MessageToBroadcast
appear	4	input	대상으로 순간이동	$charactername
arena captain	6	input	투기장 팀장 변경	#TeamID $name
arena create	6	input	투기장 팀 생성	$name "arena name" #type
arena disband	8	input!	투기장 팀 해체	#TeamID
arena info	4	input	투기장 팀 정보	#TeamID
arena lookup	4	input	투기장 팀 검색	$name
arena rename	6	input	투기장 팀 이름 변경	"oldname" "newname"
aura	6	input	오라 부여	#spellid
ban	8	group	접속 차단	$subcommand
ban account	8	input!	계정 차단	$Name $bantime $reason
ban character	8	input!	캐릭터 차단	$Name $bantime $reason
ban ip	8	input!	IP 차단	$Ip $bantime $reason
ban playeraccount	8	input!	플레이어 계정 차단	$Name $bantime $reason
baninfo	4	group	차단 정보	$subcommand
baninfo account	4	input	계정 차단 정보	$accountid
baninfo character	4	input	캐릭터 차단 정보	$charactername
baninfo ip	6	input	IP 차단 정보	$ip
bank	3	run	은행 열기	
banlist	4	group	차단 목록	$subcommand
banlist account	4	run	차단 계정 목록	[$Name]
banlist character	4	input	차단 캐릭터 목록	$Name
banlist ip	6	run	차단 IP 목록	[$Ip]
battlepet add	7	input	전투 애완동물 추가	#speciesId
battlepet add npcid	7	input	NPC로 애완동물 추가	#creatureEntry
battlepet mod level	4	input	애완동물 레벨 변경	#level
battlepet mod quality	4	input	애완동물 품질 변경	#quality
bf enable	8	input	전장 활성화	#battleid
bf start	8	input	전장 시작	#battleid
bf stop	8	input	전장 정지	#battleid
bf switch	8	input	전장 전환	#battleid
bf timer	8	input	전장 시간 설정	#battleid #timer
bindsight	4	run	대상 시야 공유	
bnetaccount	8	group	배틀넷 계정	$subcommand
bnetaccount create	8	input	배틀넷 계정 생성	$account $password
bnetaccount password	8	input	배틀넷 암호 변경	$old_password $new_password $new_password
bnetaccount set	8	group	배틀넷 설정	$subcommand
bnetaccount set password	8	input	배틀넷 암호 지정	$account $password $password
cast	6	input	주문 시전	#spellid [triggered]
cast back	6	input	대상이 내게 주문 시전	#spellid [triggered]
cast dest	6	input	지정 좌표에 시전	#spellid #x #y #z [triggered]
cast dist	6	input	지정 거리에 시전	#spellid [#dist [triggered]]
cast self	6	input	자신에게 시전	#spellid [triggered]
cast target	6	input	대상의 대상에게 시전	#spellid [triggered]
channel set ownership	8	input	채널 소유권 설정	$channel [on/off]
character changeaccount	8	input	캐릭터 계정 이전	$name $newaccount
character changeclass	6	input	직업 변경	[$name] #classID
character changefaction	5	input	진영 변경	$name
character changerace	5	input	종족 변경	$name
character customize	5	run	외형 변경 허용	[$name]
character deleted delete	8	input!	삭제 캐릭터 영구 제거	#guid|$name
character deleted list	4	run	삭제 캐릭터 목록	[#guid|$name]
character deleted old	8	run!	오래된 캐릭터 영구 제거	[#keepDays]
character deleted restore	8	input	캐릭터 복구	#guid|$name [$newname] [#new account]
character erase	8	input!	캐릭터 영구 삭제	$name
character level	7	run	캐릭터 레벨 지정	[$playername] [#level]
character rename	6	run	캐릭터 이름 변경	[$name] [$newName]
character reputation	6	run	캐릭터 평판	[$player_name]
character titles	6	run	캐릭터 칭호	[$player_name]
cheat	6	group	치트 명령	$subcommand
cheat casttime	6	run	즉시 시전	[on/off]
cheat cooldown	6	toggle	재사용 대기시간 무시	[on/off]
cheat explore	6	input	지도 탐험 설정	#flag
cheat god	6	run	무적	[on/off]
cheat power	6	run	자원 소모 해제	[on/off]
cheat status	6	run	치트 상태	
cheat taxi	6	run	비행 경로 해제	on/off
cheat waterwalk	6	run	수면 보행	on/off
combatstop	5	run	전투 중지	[$playername]
cometome	6	input	NPC 불러오기	$parameter
commands	0	run	사용 가능 명령어	
cooldown	5	run	재사용 시간 초기화	[#spell_id]
damage	5	input	피해 주기	$damage_amount [$school [$spellid]]
debug	8	group	디버그 명령	$subcommand
debug areatriggers	7	run	지역 트리거 디버그	
debug arena	8	run	투기장 디버그	
debug bg	8	run	전장 디버그	
debug Mod32Value	8	input	32비트 필드 변경	#field #value
debug moveflags	7	run	이동 플래그	[$newMoveFlags [$newMoveFlags2]]
debug phase	7	run	위상 디버그	
debug play cinematic	8	input	시네마틱 재생	#cinematicid
debug play movie	8	input	영상 재생	#movieid
debug play sound	8	input	소리 재생	#soundid
debug ratedbg	8	run	평점제 전장 디버그	
debug transport	7	input	운송 수단 제어	[start/stop]
deleteditem	6	group	삭제 아이템	$subcommand
deleteditem list	6	input	삭제 아이템 목록	$name
deleteditem restore	6	input	삭제 아이템 복구	$name $type
demorph	5	run	외형 복원	
deserter bg add	6	input	전장 탈영병 부여	$time
deserter bg remove	6	run	전장 탈영병 해제	
deserter instance add	6	input	던전 탈영병 부여	$time
deserter instance remove	6	run	던전 탈영병 해제	
dev	8	toggle	개발자 모드	[on/off]
die	6	run!	대상 처치	
disable add achievement_criteria	8	input	업적 조건 비활성화	$entry $flag $comment
disable add battleground	8	input	전장 비활성화	$entry $flag $comment
disable add map	8	input	지도 비활성화	$entry $flag $comment
disable add mmap	8	input	이동망 비활성화	$entry $flag $comment
disable add outdoorpvp	8	input	야외 PvP 비활성화	$entry $flag $comment
disable add quest	8	input	퀘스트 비활성화	$entry $flag $comment
disable add spell	8	input	주문 비활성화	$entry $flag $comment
disable add vmap	8	input	시야 지도 비활성화	$entry $flag $comment
disable remove achievement_criteria	8	input	업적 조건 비활성 해제	$entry
disable remove battleground	8	input	전장 비활성 해제	$entry
disable remove map	8	input	지도 비활성 해제	$entry
disable remove mmap	8	input	이동망 비활성 해제	$entry
disable remove outdoorpvp	8	input	야외 PvP 비활성 해제	$entry
disable remove quest	8	input	퀘스트 비활성 해제	$entry
disable remove spell	8	input	주문 비활성 해제	$entry
disable remove vmap	8	input	시야 지도 비활성 해제	$entry
dismount	5	run	탈것 내리기	
distance	6	run	대상과 거리	
event	6	input	이벤트 정보	#event_id
event activelist	6	run	진행 중 이벤트	
event start	8	input	이벤트 시작	#event_id
event stop	8	input	이벤트 종료	#event_id
freeze	8	run	플레이어 동결	[#player] [#duration]
gm	8	run	관리자 시야	[on/off]
gm chat	3	toggle	GM 채팅	[on/off]
gm fly	4	run	비행 모드	[on/off]
gm ingame	0	run	접속 중인 GM	
gm list	6	run	GM 목록	
gm visible	8	toggle	GM 공개 설정	on/off
gmannounce	5	input	GM 공지	$announcement
gmnameannounce	5	input	이름 포함 GM 공지	$announcement
gmnotify	6	input	GM 화면 알림	$notification
go	4	group	좌표 이동	$subcommand
go creature	4	input	NPC로 이동	#creature_guid
go graveyard	4	input	무덤으로 이동	#graveyardId
go grid	4	input	격자로 이동	#gridX #gridY [#mapId]
go object	4	input	오브젝트로 이동	#object_guid
go taxinode	4	input	비행 지점으로 이동	#taxinode
go ticket	4	input	문의 위치로 이동	#ticketid
go trigger	4	input	트리거로 이동	#trigger_id
go xyz	4	input	XYZ 좌표로 이동	#x #y [#z [#mapid [#orientation]]]
go zonexy	4	input	지역 좌표로 이동	#x #y [#zone]
gobject	6	group	오브젝트 관리	$subcommand
gobject activate	6	input	오브젝트 작동	#guid
gobject add	8	input	오브젝트 추가	#id <spawntimeSecs>
gobject add temp	8	input	임시 오브젝트 추가	#entry
gobject delete	8	input!	오브젝트 삭제	#go_guid
gobject info	6	run	오브젝트 정보	[#entry]
gobject move	8	input	오브젝트 이동	#goguid [#x #y #z]
gobject near	6	run	주변 오브젝트	[#distance]
gobject set phase	8	input	오브젝트 위상	#guid #phasemask
gobject target	6	run	오브젝트 선택	[#go_id|#go_name_part]
gobject turn	8	input	오브젝트 회전	#goguid
gps	4	run	현재 위치 및 좌표	[$name|$shift-link]
group	7	group	파티 관리	$subcommand
group disband	8	run!	파티 해산	[$characterName]
group join	7	input	파티 참가	$AnyCharacterNameFromGroup [$CharacterName]
group leader	7	run	파티장 변경	[$characterName]
group list	6	run	파티원 목록	[$CharacterName]
group remove	7	run	파티원 추방	[$characterName]
group summon	6	run	파티 소환	[$charactername]
guard delete	8	input!	신고 삭제	deleteall|$name
guard global	8	run	전체 신고 통계	
guard handle	8	input	부정행위 감지 설정	on/off
guard player	8	input	플레이어 신고 조회	$name
guid	4	run	대상 GUID	
guild	5	group	길드 관리	$subcommand
guild create	6	input	길드 생성	[$GuildLeaderName] "$GuildName"
guild delete	8	input!	길드 삭제	"$GuildName"
guild invite	5	input	길드 초대	[$CharacterName] "$GuildName"
guild rank	5	input	길드 등급 변경	[$CharacterName] #Rank
guild rename	6	input	길드 이름 변경	"$GuildName" "$NewGuildName"
guild uninvite	5	run	길드 추방	[$CharacterName]
help	0	run	명령어 도움말	[$command]
hidearea	6	input	지역 숨기기	#areaid
honor	6	group	명예 관리	$subcommand
honor add	6	input	명예 점수 추가	$amount
honor add kill	7	run	명예 승수 추가	
honor update	6	run	명예 갱신	
instance	5	group	인스턴스 관리	$subcommand
instance listbinds	5	run	귀속 목록	
instance savedata	6	run	인스턴스 저장	
instance stats	5	run	인스턴스 통계	
instance unbind	5	input	귀속 해제	<mapid|all> [difficulty]
isengard daily	0	run	일일 처리	
itemdelete	8	input!	아이템 삭제·복구	[revert] #guid
itemlog	7	input	아이템 기록	$account on/off
itemmove	6	input	아이템 이동	#sourceslotid #destinationslotid
kick	8	run	접속 종료시키기	[$charactername] [$reason]
learn	6	input	주문 습득	#spell [all]
learn all crafts	6	run	전문기술 전체 습득	
learn all default	6	run	기본 주문 습득	[$playername]
learn all gm	6	run	GM 주문 전체 습득	
learn all lang	6	run	모든 언어 습득	
learn all my class	6	run	직업 주문 전체 습득	
learn all my pettalents	6	run	소환수 특성 습득	
learn all my spells	6	run	내 주문 전체 습득	
learn all my talents	6	run	특성 전체 습득	
learn all recipes	6	input	모든 조리법 배우기	$profession
levelup	7	run	레벨 변경	[$playername] [#numberoflevels]
lfg bug	0	run	파티 찾기 오류	
lfg clean	9	run!	파티 찾기 정리	
lfg group	7	run	대기 파티 정보	
lfg options	8	run	파티 찾기 설정	[new value]
lfg player	7	run	대기 플레이어 정보	
lfg queue	7	run	대기열 정보	
linkgrave	8	input	무덤 연결	#graveyard_id [alliance|horde]
list	4	group	목록 조회	$subcommand
list aggro	1	run	어그로 목록	
list auras	4	run	오라 목록	
list creature	6	input	NPC 배치 목록	#creature_id [#max_count]
list hostiles	1	run	적대 대상 목록	
list item	6	input	아이템 목록	#item_id [#max_count]
list mail	6	input	우편 목록	$character
list object	6	input	오브젝트 배치 목록	#gameobject_id [#max_count]
list scenes	7	run	장면 목록	
list threat	4	run	위협 수준 목록	
listfreeze	4	run	동결 대상 목록	
lookup	4	group	검색 명령	$subcommand
lookup area	6	input	지역 검색	$namepart
lookup creature	6	input	NPC 검색	$namepart
lookup event	6	input	이벤트 검색	$name
lookup faction	6	input	평판 세력 검색	$name
lookup item	6	input	아이템 검색	$itemname
lookup itemset	6	input	아이템 세트 검색	$itemname
lookup map	6	input	지도 검색	$namepart
lookup object	6	input	오브젝트 검색	$objname
lookup player account	8	input	계정으로 플레이어 검색	$account ($limit)
lookup player email	8	input	이메일로 플레이어 검색	$email ($limit)
lookup player ip	8	input	IP로 플레이어 검색	$ip ($limit)
lookup quest	6	input	퀘스트 검색	$namepart
lookup skill	6	input	기술 검색	$namepart
lookup spell	6	input	주문 검색	$namepart
lookup spell id	6	input	주문 ID 검색	#spellid
lookup taxinode	6	input	비행 지점 검색	$substring
lookup tele	6	input	순간이동 위치 검색	$substring
lookup title	6	input	칭호 검색	$namepart
maxskill	6	run	숙련도 최대	
mmap	7	group	이동망 관리	$subcommand
mmap loadedtiles	7	run	불러온 이동망 타일	
mmap loc	7	run	이동망 위치	
mmap path	7	run	이동 경로 조회	
mmap stats	7	run	이동망 통계	
mmap testarea	7	run	이동망 구역 검사	
modify	5	group	수치 변경	$subcommand
modify bit	6	input	필드 비트 변경	#field #bit
modify currency	5	input	화폐 변경	#id #value
modify drunk	6	input	취기 변경	#value
modify energy	6	input	기력 변경	#energy
modify faction	6	input	진영 플래그 변경	#factionid #flagid #npcflagid #dynamicflagid
modify gender	6	input	성별 변경	male/female
modify honor	6	input	명예 변경	$amount
modify hp	5	input	생명력 변경	#newhp
modify mana	5	input	마나 변경	#newmana
modify money	5	input	소지금 변경	#money
modify mount	6	input	탈것 변경	#id #speed
modify phase	6	input	위상 변경	#phasemask
modify rage	6	input	분노 변경	#newrage
modify reputation	5	input	평판 변경	#repId (#repvalue | $rankname [#delta])
modify runicpower	6	input	룬 마력 변경	#newrunicpower
modify scale	5	input	크기 변경	#scale
modify speed	4	input	이동 속도 설정	$speedtype #rate
modify speed all	6	input	전체 속도 변경	#rate
modify speed backwalk	6	input	후진 속도 변경	#rate
modify speed fly	6	input	비행 속도 변경	#rate
modify speed swim	7	input	수영 속도 변경	#rate
modify speed walk	6	input	걷기 속도 변경	#rate
modify spell	6	input	주문 변경	$args
modify standstate	6	input	자세 변경	#emoteid
morph	6	input	외형 변신	#displayid
movegens	6	run	이동 상태 정보	
mute	3	input	채팅 금지	[$playerName] $timeInMinutes [$reason]
mutelist	3	group	채팅 금지 목록	$subcommand
mutelist account	4	input	계정 채팅 금지 기록	[full] $AccountName
mutelist character	3	input	캐릭터 채팅 금지 기록	[full] $CharacterName
nameannounce	5	input	이름 포함 공지	$announcement
nearareatrigger	6	run	주변 지역 트리거	[#distance]
neargrave	6	run	가까운 무덤	[alliance|horde]
notify	6	input	화면 알림	$MessageToBroadcast
npc	4	group	NPC 관리	$subcommand
npc add	8	input	NPC 추가	#creatureid
npc add formation	8	input	NPC 대형 추가	$leader
npc add item	8	input	판매 아이템 추가	#itemID [#maxcount] [#incrtime] [#extendedcost]
npc add move	8	input	NPC 이동 지점 추가	#creature_guid [#waittime]
npc add temp	8	input	임시 NPC 추가	#entry
npc delete	8	run!	NPC 삭제	[#guid]
npc delete item	8	input!	판매 아이템 삭제	#itemId
npc follow	8	run	NPC 따라오기	
npc follow stop	8	run	NPC 따라오기 중지	
npc info	4	run	NPC 정보	
npc move	8	run	NPC 이동	[#creature_guid]
npc playemote	6	input	NPC 감정 표현	#emoteid
npc say	6	input	NPC 말하기	$message
npc set allowmove	8	run	NPC 이동 허용	
npc set data	8	input	NPC 데이터 변경	$field $data
npc set entry	8	input	NPC 종류 변경	$entry
npc set factionid	8	input	NPC 진영 변경	#factionid
npc set flag	8	input	NPC 플래그 설정	#npcflag
npc set level	8	input	NPC 레벨 설정	#level
npc set link	8	input	NPC 연결 설정	$creatureGUID
npc set model	8	input	NPC 모델 설정	#displayid
npc set movetype	8	input	NPC 이동 유형	[#creature_guid] stay/random/way [NODEL]
npc set phase	8	input	NPC 위상 설정	#phasemask
npc set spawndist	8	input	NPC 이동 반경	#dist
npc set spawntime	8	input	NPC 재생성 시간	#time
npc textemote	6	input	NPC 감정 문구	#emoteid
npc whisper	6	input	NPC 귓속말	#playerguid #text
npc yell	6	input	NPC 외치기	$message
pdump	8	group	캐릭터 데이터	$subcommand
pdump load	8	input	캐릭터 불러오기	$filename $account [$newname] [$newguid]
pdump write	8	input	캐릭터 내보내기	$filename $playerNameOrGUID
pet	6	group	소환수 관리	$subcommand
pet create	6	run	소환수 생성	
pet learn	6	input	소환수 주문 습득	#spellid
pet unlearn	6	input	소환수 주문 삭제	#spellid
pinfo	4	run	플레이어 정보	[$player_name/#GUID]
playall	6	input	전체 소리 재생	#soundid
possess	6	run	대상 조종	
quest	1	group	퀘스트 관리	$subcommand
quest add	5	input	퀘스트 추가	#quest_id
quest broken	1	group	오류 퀘스트 관리	$subcommand
quest broken add	1	input	오류 퀘스트 추가	#quest_id
quest broken reload	1	run	오류 퀘스트 새로고침	
quest broken remove	1	input	오류 퀘스트 제외	#quest_id
quest complete	5	input	퀘스트 조건 완료	#questid
quest remove	5	input	퀘스트 제거	#quest_id
quest reward	6	input	퀘스트 보상	#questId
recall	4	run	이전 위치 복귀	[$playername]
reload	8	group	데이터 다시 불러오기	$subcommand
reload access_requirement	8	run	리로드 · 입장 조건	
reload achievement_criteria_data	8	run	리로드 · 업적 조건 데이터	
reload achievement_reward	8	run	리로드 · 업적 보상	
reload all	8	run!	리로드 · 전체	
reload all achievement	8	run	리로드 · 업적 전체	
reload all area	8	run	리로드 · 지역 전체	
reload all gossips	8	run	리로드 · 대화 전체	
reload all item	8	run	리로드 · 아이템 전체	
reload all locales	8	run	리로드 · 번역 전체	
reload all loot	8	run	리로드 · 전리품 전체	
reload all npc	8	run	리로드 · NPC 전체	
reload all quest	8	run	리로드 · 퀘스트 전체	
reload all scripts	8	run	리로드 · 스크립트 전체	
reload all spell	8	run	리로드 · 주문 전체	
reload areatrigger_involvedrelation	8	run	리로드 · 지역 트리거 조건	
reload areatrigger_tavern	8	run	리로드 · 여관 트리거	
reload areatrigger_teleport	8	run	리로드 · 지역 이동 트리거	
reload auctions	8	run	리로드 · 경매장	
reload autobroadcast	8	run	리로드 · 자동 공지	
reload command	8	run	리로드 · 명령어	
reload conditions	8	run	리로드 · 조건	
reload config	8	run	리로드 · 서버 설정	
reload creature_linked_respawn	8	run	리로드 · NPC 연동 부활	
reload creature_loot_template	8	run	리로드 · NPC 전리품	
reload creature_onkill_reputation	8	run	리로드 · NPC 처치 평판	
reload creature_questender	8	run	리로드 · NPC 퀘스트 종료	
reload creature_queststarter	8	run	리로드 · NPC 퀘스트 시작	
reload creature_summon_groups	8	run	리로드 · NPC 소환 그룹	
reload creature_template	8	input	리로드 · NPC 기본 정보	$entry
reload creature_text	8	run	리로드 · NPC 대사	
reload disables	8	run	리로드 · 비활성 항목	
reload disenchant_loot_template	8	run	리로드 · 마력 추출 전리품	
reload event_scripts	8	run	리로드 · 이벤트 스크립트	
reload fishing_loot_template	8	run	리로드 · 낚시 전리품	
reload gameobject_loot_template	8	run	리로드 · 오브젝트 전리품	
reload gameobject_questender	8	run	리로드 · 오브젝트 퀘스트 종료	
reload gameobject_queststarter	8	run	리로드 · 오브젝트 퀘스트 시작	
reload game_graveyard_zone	8	run	리로드 · 무덤 지역	
reload game_tele	8	run	리로드 · 순간이동 위치	
reload gm_tickets	8	run	리로드 · GM 문의	
reload gossip_menu	8	run	리로드 · 대화 메뉴	
reload gossip_menu_option	8	run	리로드 · 대화 선택지	
reload item_enchantment_template	8	run	리로드 · 아이템 마법부여	
reload item_loot_template	8	run	리로드 · 아이템 전리품	
reload lfg_dungeon_rewards	8	run	리로드 · 던전 찾기 보상	
reload locales_creature	8	run	리로드 · NPC 번역	
reload locales_creature_text	8	run	리로드 · NPC 대사 번역	
reload locales_gameobject	8	run	리로드 · 오브젝트 번역	
reload locales_gossip_menu_option	8	run	리로드 · 대화 선택지 번역	
reload locales_item	8	run	리로드 · 아이템 번역	
reload locales_npc_text	8	run	리로드 · NPC 문구 번역	
reload locales_page_text	8	run	리로드 · 책 번역	
reload locales_points_of_interest	8	run	리로드 · 관심 지점 번역	
reload locales_quest	8	run	리로드 · 퀘스트 번역	
reload mail_level_reward	8	run	리로드 · 레벨 보상 우편	
reload mail_loot_template	8	run	리로드 · 우편 전리품	
reload milling_loot_template	8	run	리로드 · 제분 전리품	
reload npc_trainer	8	run	리로드 · 기술 전문가	
reload npc_vendor	8	run	리로드 · 상인 목록	
reload page_text	8	run	리로드 · 책 내용	
reload pickpocketing_loot_template	8	run	리로드 · 훔치기 전리품	
reload points_of_interest	8	run	리로드 · 관심 지점	
reload prospecting_loot_template	8	run	리로드 · 보석 추출 전리품	
reload quest_poi	8	run	리로드 · 퀘스트 지점	
reload quest_template	8	run	리로드 · 퀘스트 기본 정보	
reload reference_loot_template	8	run	리로드 · 참조 전리품	
reload reputation_reward_rate	8	run	리로드 · 평판 배율	
reload reputation_spillover_template	8	run	리로드 · 평판 분배	
reload reserved_name	8	run	리로드 · 예약 이름	
reload scenes	8	run	리로드 · 장면	
reload skill_discovery_template	8	run	리로드 · 기술 발견	
reload skill_extra_item_template	8	run	리로드 · 추가 제작	
reload skill_fishing_base_level	8	run	리로드 · 낚시 숙련도	
reload skinning_loot_template	8	run	리로드 · 무두질 전리품	
reload smart_scripts	8	run	리로드 · 스마트 스크립트	
reload spell_area	8	run	리로드 · 주문 지역	
reload spell_bonus_data	8	run	리로드 · 주문 보너스	
reload spell_group	8	run	리로드 · 주문 그룹	
reload spell_group_stack_rules	8	run	리로드 · 주문 중첩 규칙	
reload spell_learn_spell	8	run	리로드 · 주문 습득	
reload spell_linked_spell	8	run	리로드 · 연결 주문	
reload spell_loot_template	8	run	리로드 · 주문 전리품	
reload spell_pet_auras	8	run	리로드 · 소환수 오라	
reload spell_proc	8	run	리로드 · 주문 발동	
reload spell_proc_event	8	run	리로드 · 주문 발동 조건	
reload spell_required	8	run	리로드 · 주문 요구 조건	
reload spell_scripts	8	run	리로드 · 주문 스크립트	
reload spell_target_position	8	run	리로드 · 주문 대상 위치	
reload spell_threats	8	run	리로드 · 주문 위협 수준	
reload trinity_string	8	run	리로드 · 서버 문자열	
reload vehicle_accessory	8	run	리로드 · 탈것 부속	
reload vehicle_template_accessory	8	run	리로드 · 탈것 부속 정보	
reload warden_action	8	run	리로드 · 워든 동작	
reload waypoint_data	8	run	리로드 · 이동 경로	
reload waypoint_scripts	8	run	리로드 · 경로 스크립트	
removeitem	6	input	아이템 제거	#itemid #itemcount
repairitems	6	run	아이템 수리	
replace skill	8	input	기술 교체	$name &oldSkill $newSkill $skillValue
reset	6	group	초기화 명령	$subcommand
reset achievements	6	run!	업적 초기화	[$playername]
reset all	8	input!	모든 캐릭터 초기화	spells|talents
reset honor	6	run!	명예 초기화	[Playername]
reset level	6	run!	레벨 초기화	[Playername]
reset spells	6	run!	주문 초기화	[Playername]
reset stats	6	run!	능력치 초기화	[Playername]
reset talents	6	run!	특성 초기화	[Playername]
respawn	6	run	주변 리스폰	
revive	5	run	부활	
save	0	run	캐릭터 저장	
saveall	9	run	전체 저장	
scene	7	group	장면 관리	$subcommand
scene cancel	7	input	장면 취소	#scenePackageId
scene debug	7	run	장면 디버그	
scene play	7	input	장면 재생	#sceneId
scene play package	7	input	장면 묶음 재생	#scenePackageId #playbackFlags
send items	5	input	아이템 우편	#playername "#subject" "#text" itemid1[:count1] itemid2[:count2] ... itemidN[:countN]
send mail	5	input	우편 발송	#playername "#subject" "#text"
send message	6	input	플레이어 메시지	$playername $message
send money	5	input	골드 우편	#playername "#subject" "#text" #money
server	0	group	서버 관리	$subcommand
server corpses	8	run	시체 정리	
server exit	8	run!	서버 즉시 종료	
server idlerestart	8	input!	무접속 시 재시작	#delay [#exit_code] [reason]
server idlerestart cancel	8	run	무접속 재시작 취소	
server idleshutdown	8	input!	무접속 시 종료	#delay [#exit_code] [reason]
server idleshutdown cancel	8	run	무접속 종료 취소	
server info	0	run	서버 정보	
server motd	5	run	접속 공지	
server plimit	8	run	접속 인원 제한	[#num|-1|-2|-3|reset|player|moderator|gamemaster|administrator]
server restart	8	input!	서버 재시작	#delay [#exit_code] [reason]
server restart cancel	8	run	재시작 취소	
server set closed	8	input!	서버 개방 설정	on/off
server set loglevel	8	input	로그 등급 설정	$facility $name $loglevel
server set motd	8	input	접속 공지 설정	$MOTD
server shutdown	8	input!	서버 종료 예약	#delay [#exit_code] [reason]
server shutdown cancel	8	run	서버 종료 취소	
server stats mapupdate	8	run	지도 갱신 통계	
setskill	6	input	숙련도 지정	#skill #level [#max]
showarea	6	input	지역 공개	#areaid
spectate	6	group	관전 관리	$subcommand
spectate restoreviewpoint	6	run	관전 시점 복원	
spectate setviewpoint	6	run	관전 시점 설정	
summon	4	input	대상 소환	$charactername
tele	4	input	지정 장소 이동	#location
tele add	8	input	이동 장소 추가	$name
tele del	8	input	이동 장소 삭제	$name
tele group	4	input	파티 장소 이동	#location
tele name	4	input	플레이어 장소 이동	[#playername] #location
ticket	6	group	문의 관리	$subcommand
ticket assign	6	input	문의 배정	$ticketid $gmname
ticket close	6	input	문의 닫기	$ticketid
ticket closedlist	6	run	종료된 문의	
ticket comment	6	input	문의 메모	$ticketid $comment
ticket delete	8	input!	문의 삭제	$ticketid
ticket list	6	run	문의 목록	
ticket onlinelist	6	run	접속자 문의	
ticket reset	8	run!	문의 초기화	
ticket unassign	6	input	문의 배정 해제	$ticketid
ticket viewid	6	input	번호로 문의 조회	$ticketid
ticket viewname	6	input	이름으로 문의 조회	$creatorname
titles add	6	input	칭호 추가	#title
titles current	6	input	현재 칭호 변경	#title
titles remove	6	input	칭호 제거	#title
titles set mask	6	input	칭호 마스크 설정	#mask
unaura	6	input	오라 제거	#spellid
unban	8	group	접속 차단 해제	$subcommand
unban account	8	input	계정 차단 해제	$Name
unban character	8	input	캐릭터 차단 해제	$Name
unban ip	8	input	IP 차단 해제	$Ip
unbindsight	6	run	시야 공유 해제	
unfreeze	8	run	동결 해제	[$player]
unlearn	7	input	주문 삭제	#spell [all]
unmute	3	run	채팅 금지 해제	[$playerName]
unpossess	6	run	대상 조종 해제	
unstuck	4	run	캐릭터 탈출	$playername [inn/graveyard/startzone]
warden	8	group	워든 관리	$subcommand
warden check	8	input	워든 검사	#id
warden direct	8	input	워든 직접 명령	#type "$data" "$str" #address #length "$result"
warden disable	8	run!	워든 중지	
warden enable	8	run	워든 시작	
warden group	8	input	워든 그룹	$group
warden info endscene	8	run	워든 상태	[$name]
warden list	8	run	워든 목록	
warden reload	8	run	워든 새로고침	
warden toggle	8	run!	워든 전환	
wchange	6	input	날씨 변경	#weathertype #status
whispers	4	toggle	귓속말 설정	on|off
wp add	8	run	경로 지점 추가	
wp event	6	input	경로 이벤트	$subcommand
wp load	8	input	경로 불러오기	$pathid
wp reload	8	input	경로 다시 불러오기	$pathid
wp show	8	input	경로 표시	$option
wp unload	8	run	경로 해제	
wpgps	7	run	경로 좌표 기록	
]=]
-- Only parse the catalog when the command window is first opened.
local function commandRows()
 local rows,byName,used={},{},{}
 local korean=A:L('search')=='검색'
 for name,lv,mode,label,args in commandData:gmatch('([^\t\n]+)\t(%d+)\t([^\t]+)\t([^\t]+)\t([^\n]*)\n')do
  local r={name=name,level=tonumber(lv),mode=mode:gsub('!',''),confirm=mode:find('!',1,true)~=nil,
   title=korean and label or name,ko=label,args=args,command='.'..name}
  byName[name]=r
 end
 -- Keep familiar one-click actions first. Presets inherit their base command's security.
 for _,e in ipairs(A.actions)do
  if e.command~=''then
   local name=e.command:sub(2)
   local base=byName[name] or byName[name:gsub(' %-?%d+$','')] or byName[name:match('^%S+')]
   if base then
    local r={name=base.name,level=base.level,command=e.command,title=A:L(e.key),ko=e.key=='largestBag'and A.locales.koKR.largestBag or base.ko,
     action=e,mode='run',args=base.args,preset=name~=base.name}
    if e.toggle then r.title=r.title..' ON/OFF'end
    if not r.preset then used[name]=true end
    rows[#rows+1]=r
   end
  end
 end
 local count=0
 for name in commandData:gmatch('([^\t\n]+)\t[^\n]*\n')do
  count=count+1
  if not used[name]then rows[#rows+1]=byName[name]end
 end
 for _,r in ipairs(rows)do
  r.rank='GM Lv.'..r.level
  r.find=(r.command..' '..r.title..' '..r.ko..' '..r.rank):lower()
  r.syntax=r.command..(r.args~='' and not r.preset and ' '..r.args or '')
  r.private=r.name:find('password',1,true)or r.name:find('email',1,true)or r.name=='account create'or r.name=='bnetaccount create'
 end
 return rows,count,byName
end
local function sendCommand(r,text)
 if not r or not r.confirm then return A:Send(text)end
 -- Use a confirmation (no extra typing) for destructive and server-wide actions.
 StaticPopupDialogs.GMMPANDA_CONFIRM_COMMAND={
  text=A:L('cmdCheck'),button1=ACCEPT,button2=CANCEL,timeout=0,whileDead=true,hideOnEscape=true,
  OnAccept=function(_,data)
   if data and data.target==UnitGUID('target')then A:Send(data.command)
   else A:Print(A:L('invalid'),true)end
  end}
 StaticPopup_Show('GMMPANDA_CONFIRM_COMMAND',r.command,nil,{command=text,target=UnitGUID('target')})
end
function A:CreateCommands()
 local f=cardMenu('Commands','commands')
 f.rows,f.count,f.byName=commandRows()
 f.results={};f.offset=0
 local visible=math.floor((footer-top)/35)
 local header=CreateFrame('Frame',nil,f);header:SetPoint('TOPLEFT');header:SetSize(526,42)
 local editor=CreateFrame('Frame',nil,f);editor:SetPoint('TOPLEFT');editor:SetSize(526,42);editor:Hide()
 f.query=N:Edit(header,181,-12,194,'')
 N:Text(header,self:L('search'),135,-19,45,true)
 N:Hint(f.query,self:L('cmdSearch'),'.npc   /   GM Lv.6')
 f.edit=N:Edit(editor,152,-12,242,'');f.edit:SetMaxLetters(240)
 local function stopEditing()
  f.edit:ClearFocus();f.edit:SetText('');f.edit:SetPassword(false);editor:Hide()
  header:Show();f.editing=nil;f.title:SetText(A:L('commands'))
  f.reply:SetText(f.lastReply or A:L('commandHint'))
 end
 local function edit(r)
  f.query:ClearFocus();header:Hide();editor:Show();f.editing=r
  f.title:SetText(r and r.rank or A:L('cmdManual'))
  f.edit:SetPassword(r and r.private and true or false);f.edit:SetText(r and '' or '.')
  f.edit:SetFocus();f.edit:SetCursorPosition(r and 0 or 1)
  f.reply:SetText(r and (r.syntax..'\n'..A:L('cmdArgHint'))or A:L('unsupported'))
 end
 local function run()
  local r=f.editing;local value=A:Trim(f.edit:GetText())
  if value==''or value=='.'then A:Print(A:L('cmdMissing'),true);return end
  local text=r and (r.command..' '..value)or value
  if not r then
   local name=text:lower():sub(2)
   while name and not f.byName[name]do name=name:match('^(.+) %S+$')end
   r=f.byName[name]
  end
  stopEditing();sendCommand(r,text)
 end
 f.edit:SetScript('OnEnterPressed',run);f.edit:SetScript('OnEscapePressed',stopEditing)
 N:Button(editor,self:L('run'),398,-12,60,25,run)
 N:Button(editor,self:L('cancel'),462,-12,62,25,stopEditing)
 N:Button(header,self:L('all'),378,-12,56,25,function()f:ResetFilter()end)
 N:Button(header,self:L('cmdManual'),438,-12,86,25,function()edit(nil)end)
 local bottom=footer+42
 f.reply=N:Text(f,self:L('commandHint'),pad+3,-bottom+32,338,true);f.reply:SetMaxLines(2)
 f.status=N:Text(f,'',357,-bottom+29,118,true);f.status:SetJustifyH('RIGHT')
 f.output=CreateFrame('ScrollingMessageFrame',nil,f);f.output:SetPoint('TOPLEFT',pad+4,-top);f.output:SetSize(width-2*pad-8,footer-top)
 f.output:SetFontObject(ChatFontNormal);f.output:SetJustifyH('LEFT');f.output:SetFading(false);f.output:SetMaxLines(100)
 f.output:EnableMouseWheel(true);f.output:SetScript('OnMouseWheel',function(s,d)if d>0 then s:ScrollUp()else s:ScrollDown()end end)
 f.output:Hide()
 local bar=CreateFrame('Slider','GMMPandaCommandScroll',f,'UIPanelScrollBarTemplate')
 bar:SetPoint('TOPRIGHT',-17,-top-17);bar:SetSize(16,visible*35-36);bar:SetValueStep(1);bar:SetMinMaxValues(0,1);bar:SetValue(0)
 f.bar=bar
 local function wheel(_,d)
  if not f.output:IsShown()then bar:SetValue(math.max(0,math.min(f.limit,f.offset-d*3)))end
 end
 f:EnableMouseWheel(true);f:SetScript('OnMouseWheel',wheel)
 local function hint(b)
  local r=b.row;if not r then return end
  local mode=r.mode=='group'and 'cmdGroup'or r.mode=='input'and 'cmdInput'or r.confirm and 'cmdConfirm'or 'cmdRun'
  GameTooltip:SetOwner(b,'ANCHOR_RIGHT');GameTooltip:SetText(r.title,1,.82,0)
  GameTooltip:AddLine(A:L('cmdLevel')..'  '..r.rank,1,.82,0)
  GameTooltip:AddLine(r.syntax,1,1,1,true)
  GameTooltip:AddLine(A:L(mode),.5,1,.6,true)
  if r.action then GameTooltip:AddLine(A:L(r.action.hint or (r.action.self and 'selfOnly'or 'selfOther')),1,1,1,true)
  elseif r.mode=='run' and r.args~='' then GameTooltip:AddLine(A:L('cmdOptional'),1,1,1,true)end
  GameTooltip:Show()
 end
 local function click(b,mouse,foreign)
  local r=b.row;if not r then return end
  f.query:ClearFocus()
  if editor:IsShown()then stopEditing()end
  if r.action then utilityClick(b,mouse,foreign);return end
  if r.mode=='group'then
   f.group=r.name;f.query:SetText('.'..r.name);f:Filter();return
  end
  if r.mode=='input'or (mouse=='RightButton' and r.args~='')then edit(r);return end
  if mouse=='RightButton'then return end
  if r.mode=='toggle'then
   local state=not A.toggles[r.name]
   if A:Send(r.command..(state and ' on'or ' off'))then A.toggles[r.name]=state end
   return
  end
  sendCommand(r,r.name=='npc follow'and '.npc follow start'or r.command)
 end
 for i=1,visible*2 do
  local b=menuCard(f,i,nil,35,22)
  b.label:ClearAllPoints();b.label:SetPoint('TOPLEFT',10,-4);b.label:SetWidth(190);b.label:SetMaxLines(1)
  b.code=N:Text(b,'',10,-18,252,true);b.code:SetTextColor(.75,.8,.86);b.code:SetMaxLines(1)
  b.rank=N:Text(b,'',204,-5,58,true);b.rank:SetJustifyH('RIGHT')
  b:SetScript('OnEnter',hint);b:SetScript('OnLeave',function()GameTooltip:Hide()end)
  b:EnableMouseWheel(true);b.commandWheel=wheel;b:SetScript('OnMouseWheel',wheel)
  A:SecureAction(b,click,true,true)
 end
 function f:Paint()
  A:ReleaseCommandCover()
  local first=self.offset*2
  for i,b in ipairs(self.cards)do
   local r=not self.output:IsShown()and self.results[first+i]or nil
   b.row=r;b.entry=r and r.action
   if r then
    local e=r.action
    b.requirePlayer=not e or e.keepTarget or e.playerRequired or e.creature or e.npc
    b.clearTarget=e and e.creature
    b.label:SetText(r.title);b.rank:SetText(r.rank)
    local mark=r.mode=='group'and '  >'or r.mode=='input'and '  ...'or r.confirm and '  !'or ''
    b.code:SetText(r.command..mark);b:Show()
    if b:IsMouseOver()and b:IsVisible()then hint(b)end
   else b:Hide()end
  end
  if self.output:IsShown()then self.bar:Hide();self.status:SetText('');return end
  if self.limit>0 then self.bar:Show()else self.bar:Hide()end
  local n=#self.results
  self.status:SetText(n>0 and ((first+1)..'-'..math.min(n,first+#self.cards)..' / '..n)or '0')
 end
 bar:SetScript('OnValueChanged',function(_,v)
  local pos=math.floor(v+.5)
  if pos~=f.offset then f.offset=pos;f:Paint()end
 end)
 function f:Filter()
  local q=A:Trim(self.query:GetText()):lower()
  if self.group and q~='.'..self.group then self.group=nil end
  local level=q:match('^gm%s*lv%.?%s*(%d+)$')or q:match('^lv%.?%s*(%d+)$')or q:match('^(%d)$')
  local out=self.results;local n=0
  for _,r in ipairs(self.rows)do
   local match
   if self.group then match=r.name:sub(1,#self.group+1)==self.group..' '
   elseif level then match=r.level==tonumber(level)
   else match=q==''or r.find:find(q,1,true)end
   if match then n=n+1;out[n]=r end
  end
  for i=#out,n+1,-1 do out[i]=nil end
  self.offset=0;self.limit=math.max(0,math.ceil(n/2)-visible)
  bar:SetMinMaxValues(0,math.max(1,self.limit));bar:SetValue(0)
  self.output:Hide();self.replies:SetText(A:L('serverReply'))
  self.reply:SetText(n==0 and A:L('cmdEmpty')or A:L('commandHint'))
  self:Paint()
 end
 function f:ResetFilter()
  self.group=nil;self.query:ClearFocus();self.query:SetText('');self:Filter()
 end
 f.query:SetScript('OnTextChanged',function(_,user)if user then f:Filter()end end)
 f.query:SetScript('OnEscapePressed',function()f:ResetFilter()end)
 f.query:SetScript('OnEnterPressed',function(e)e:ClearFocus()end)
 local function showReplies(button)
  if not f.lastReply then f.reply:SetText(A:L('noReplies'));return end
  local open=not f.output:IsShown()
  if open then f.output:Show();f.output:ScrollToBottom()else f.output:Hide()end
  button:SetText(A:L(open and 'commandList'or 'serverReply'))
  if not editor:IsShown()then f.reply:SetText(open and A:L('unsupported')or f.lastReply)end
  f:Paint()
 end
 f.replies=N:Button(f,self:L('serverReply'),width-pad-105,-bottom+36,105,24,showReplies)
 f:HookScript('OnHide',function()
  stopEditing();f.query:ClearFocus()
  if f.output:IsShown()then showReplies(f.replies)end
 end)
 f:Filter()
end
A:On('CHAT_MSG_SYSTEM',function(message)
 if A.ReadTravelGPS and A:ReadTravelGPS(message) then return end
 local f=A.frames.Commands
 if f and f:IsShown()then
  for line in tostring(message):gmatch('[^\r\n]+')do f.output:AddMessage(line);f.lastReply=line end
  if not f.output:IsShown()and not f.editing and f.lastReply then f.reply:SetText(f.lastReply)end
 end
 local audit=A.utilityAudit
 if audit and audit.current and #audit.current.responses<200 then audit.current.responses[#audit.current.responses+1]=tostring(message):sub(1,8192)end
 A:Emit('GMM_SERVER_REPLY',message)
end)
-- Read-only audit of this server's own command help. No gameplay commands run.
function A:AuditUtilityCommands()
 if self:Combat()then self:Print(self:L('combat'),true);return end
 local queries={'','cheat','character','modify','showarea','hidearea','explore','learn','learn all','unstuck'};local seen={}
 for _,query in ipairs(queries)do seen[query]=true end
 for _,entry in ipairs(self.actions)do
  local query=entry.command:gsub('^%.',''):gsub(' %-?%d+$','')
  if not seen[query]then queries[#queries+1]=query;seen[query]=true end
 end
 local audit={version=self.version,time=time(),queries={},index=0}
 self.utilityAudit=audit;GMMPandaDiagnostics.utilityAudit=audit
 local function nextQuery()
  if A.utilityAudit~=audit then return end
  if A:Combat()then A.utilityAudit=nil;audit.cancelled=true;return end
  audit.index=audit.index+1;local query=queries[audit.index]
  if not query then audit.complete=true;A.utilityAudit=nil;A:Print('Command help audit: '..#audit.queries);return end
  audit.current={query=query,responses={}};audit.queries[#audit.queries+1]=audit.current
  audit.sending=true;A:Send(query=='' and '.commands'or '.help '..query);audit.sending=false
  A:After(.8,nextQuery)
 end
 nextQuery()
end
A:On('GMM_COMMAND_SENT',function()
 local audit=A.utilityAudit;if audit and not audit.sending then audit.cancelled=true;A.utilityAudit=nil end
 if not A.sendingUtility then A.utilityRequest=nil end
end)

-- Optional map artwork overlay. Native exploration APIs and server flags stay
-- untouched. Reuse one texture pool and decode only the currently viewed map.
function A:UpdateMapReveal()
 local pool=self.mapRevealTextures or {};self.mapRevealTextures=pool
 for _,texture in ipairs(pool)do texture:Hide()end
 if not GMMPandaDB.mapReveal or not WorldMapDetailFrame or not WorldMapFrame or not WorldMapFrame:IsShown()then return end
 if GetCurrentMapDungeonLevel and GetCurrentMapDungeonLevel()>0 then return end
 local id=GetCurrentMapAreaID();local packed=self.data.mapFog and self.data.mapFog[id]
 if not packed then return end
 local mapName,rows=packed:match('^([^|]+)|(.+)$')
 if not mapName or not rows or GetMapInfo()~=mapName then return end
 local n=0;local visible=0
 for row in rows:gmatch('[^;]+')do
  local name,w,h,x,y=row:match('^([^,]+),(%d+),(%d+),(%-?%d+),(%-?%d+)$')
  w,h,x,y=tonumber(w),tonumber(h),tonumber(x),tonumber(y)
  if name and w and h and x and y then
   local columns=math.ceil(w/256);local height=math.ceil(h/256)
   for iy=0,height-1 do for ix=0,columns-1 do
    n=n+1;if n>512 then return end
    local texture=pool[n]
    if not texture then texture=WorldMapDetailFrame:CreateTexture(nil,'ARTWORK',nil,-1);pool[n]=texture end
    local widthPixels=math.min(256,w-ix*256);local heightPixels=math.min(256,h-iy*256)
    local fileWidth,fileHeight=16,16
    while fileWidth<widthPixels do fileWidth=fileWidth*2 end
    while fileHeight<heightPixels do fileHeight=fileHeight*2 end
    texture:ClearAllPoints();texture:SetPoint('TOPLEFT',WorldMapDetailFrame,'TOPLEFT',x+ix*256,-y-iy*256)
    texture:SetSize(widthPixels,heightPixels);texture:SetTexCoord(0,widthPixels/fileWidth,0,heightPixels/fileHeight)
    local loaded=texture:SetTexture('Interface\\WorldMap\\'..mapName..'\\'..name..(iy*columns+ix+1))
    if loaded~=false then texture:Show();visible=visible+1 end
   end end
  end
 end
 GMMPandaDiagnostics.mapReveal={mapID=id,tiles=visible,enabled=true,version=self.version,time=time(),serverExplorationChanged=false}
end
function A:SetMapReveal(enabled)
 if self:Locked()then self:Print(self:L('combat'),true);return end
 if not WorldMapDetailFrame or not GetCurrentMapAreaID or not GetMapInfo then self:Print(self:L('unavailable'),true);return end
 GMMPandaDB.mapReveal=enabled and true or false
 if enabled then
  if self.frames.Utilities then self.frames.Utilities:Hide()end
  if not WorldMapFrame:IsShown()then ToggleWorldMap()end
 end
 self:UpdateMapReveal()
 if not enabled then GMMPandaDiagnostics.mapReveal={enabled=false,time=time(),version=self.version,serverExplorationChanged=false}end
 self:Print(self:L(enabled and 'mapRevealOn'or 'mapRevealOff'))
end
local function queueMapReveal()
 if A.mapRevealQueued or not GMMPandaDB or not GMMPandaDB.mapReveal or not WorldMapFrame or not WorldMapFrame:IsShown()then return end
 A.mapRevealQueued=true;A:After(0,function()A.mapRevealQueued=nil;A:UpdateMapReveal()end)
end
A:On('WORLD_MAP_UPDATE',queueMapReveal)
A:On('PLAYER_LOGIN',function()
 if WorldMapFrame then WorldMapFrame:HookScript('OnShow',queueMapReveal)end
end)
do
 local function grouped(n)
  return (tostring(n):reverse():gsub('(%d%d%d)','%1,'):reverse():gsub('^,',''))
 end
 A:On('PLAYER_LOGIN',function()
  local request=GMMPandaDB.coinRequest82
  GMMPandaDB.coinRequest81=nil;GMMPandaDB.coinRequest82=nil
  if type(request)~='string' then return end
  local stamp,nonce,amount,guid=request:match('^(%d+)|(%d+)|(%d+)|(%x+)|')
  if not stamp or math.abs(time()-tonumber(stamp))>60 or guid~=UnitGUID('player'):sub(-8) then return end
  A:After(5,function()
   local loaded=LoadAddOn('EC81CoinReceipt')
   local key,id,qty,balance=tostring(EC81CoinResult):match('^(%d+%-%d+)|(%d+)|(%d+)|(%d+)$')
   EC81CoinResult=nil
   if loaded and key==stamp..'-'..nonce and tonumber(id)==tonumber(guid,16) and qty==amount then
    A:Print('|cff55ff88배틀코인 충전 완료|r  +'..grouped(qty)..'개  ·  현재 잔액 |cffffd200'..grouped(balance)..'개|r')
   else
    A:Print('배틀코인 결과를 받지 못했습니다. 다시 충전하기 전에 런처에서 잔액을 확인하세요.',true)
   end
  end)
 end)
end

-- Native language can be stale. Some 18414 clients deliver Latin keys in Korean mode, or report
-- ROMAN after a language switch. Only compose single-key edits in chat.
do
 local initial={'r','R','s','e','E','f','a','q','Q','t','T','d','w','W','c','z','x','v','g'}
 local vowel={'k','o','i','O','j','p','u','P','h','hk','ho','hl','y','n','nj','np','nl','b','m','ml','l'}
 local final={'','r','R','rt','s','sw','sg','e','f','fr','fa','fq','ft','fx','fv','fg','a','q','qt','t','T','d','w','c','z','x','v','g'}
 local function index(list)
  local t={};for i,k in ipairs(list)do t[k]=i-1 end;return t
 end
 local L,V,T=index(initial),index(vowel),index(final)
 local function utf(n)
  return string.char(224+math.floor(n/4096),128+math.floor(n/64)%64,128+n%64)
 end
 local function compose(keys)
  keys=keys:gsub('[A-Z]',function(c)return c:find('[REQTWOP]') and c or c:lower()end)
  local out,i={},1
  local function key(j)return keys:sub(j,j)end
  while i<=#keys do
   local a=key(i);local l=L[a]
   if l and V[key(i+1)] then
    i=i+1
    local v=V[key(i)];if key(i+1)~='' and V[key(i)..key(i+1)] then v=V[key(i)..key(i+1)];i=i+1 end
    i=i+1
    local t=0
    if i<=#keys and T[key(i)] and not V[key(i+1)] then
     t=T[key(i)];i=i+1
     if i<=#keys and T[key(i-1)..key(i)] and not V[key(i+1)] then t=T[key(i-1)..key(i)];i=i+1 end
    end
    out[#out+1]=utf(44032+(l*21+v)*28+t)
   elseif l then
    out[#out+1]=utf(12593+({0,1,3,6,7,8,16,17,18,20,21,22,23,24,25,26,27,28,29})[l+1]);i=i+1
   else out[#out+1]=utf(12623+V[a]);i=i+1 end
  end
  return table.concat(out)
 end
 -- Reconstruct the last syllable from the visible UTF-8 text. EditBox
 -- callbacks can fire again after SetText, even on the following frame.
 local jamo={}
 for _,k in ipairs(initial) do jamo[compose(k)]=k end
 local function splitLast(text)
  local last=text:sub(-3)
  if jamo[last] then return text:sub(1,-4),jamo[last] end
  local a,b,c=last:byte(1),last:byte(2),last:byte(3)
  if c and a>=234 and a<=237 and b>=128 and b<192 and c>=128 and c<192 then
   local n=(a-224)*4096+(b-128)*64+c-128-44032
   if n>=0 and n<11172 then
    return text:sub(1,-4),initial[math.floor(n/588)+1]..vowel[math.floor(n/28)%21+1]..final[n%28+1]
   end
  end
  return text,''
 end
 -- Keep the existing English reload and minibar commands usable even
 -- if the edit box opens in Korean. Match only the complete command.
 local commands={}
 for _,word in ipairs({'reload','gmkr','gmbar','gmminibar','gmmop','gmcmd'}) do
  commands['/'..compose(word)]='/'..word
 end
 -- A slash command typed in Latin keys must stay usable in Korean mode.
 -- Recover the typed keys from the visible word, so no state can go stale.
 for _,k in ipairs(vowel)do if #k==1 then jamo[compose(k)]=k end end
 local function typedKeys(word)
  local keys=''
  while word~='' do
   local head,k=splitLast(word)
   if k=='' then
    local c=word:sub(-1)
    if c:byte()>=128 then return end
    head,k=word:sub(1,-2),c
   end
   word,keys=head,k..keys
  end
  return keys
 end
 local function registered(command)
  command=command:upper()
  if (hash_ChatTypeInfoList and hash_ChatTypeInfoList[command]) or (hash_SlashCmdList and hash_SlashCmdList[command])
    or (hash_EmoteTokenList and hash_EmoteTokenList[command]) then return true end
  -- Commands of other addons reach the tables above only after the chat
  -- box parses a line. Read the source lists; never import them here.
  for _,list in ipairs({SlashCmdList or {},ChatTypeInfo or {}})do
   for name in pairs(list)do
    local i=1
    local tag=_G['SLASH_'..tostring(name)..i]
    while tag do
     if tag:upper()==command then return true end
     i=i+1;tag=_G['SLASH_'..tostring(name)..i]
    end
   end
  end
  return false
 end
 -- '/ㅔ' and '/파티' are commands and stay Korean. '/ㅔㅁㄱ쇼' is not,
 -- while its keys '/party' are. Only the first word is ever changed.
 local function slash(text)
  local word=text:match('^/([^%s]+)$')
  local keys=word and typedKeys(word)
  if not keys then return text end
  local korean='/'..keys:gsub('%a+',compose)
  if registered(korean)then return korean end
  if registered('/'..keys)then return '/'..keys end
  return korean
 end
 local button,active,mode,observed,press,lastChange,held,lastRelease
 local function native(e)
  local lang=e.GetInputLanguage and e:GetInputLanguage()
  if lang=='KOREAN' or lang=='ROMAN' then return lang end
 end
 local function other(lang)return lang=='KOREAN' and 'ROMAN' or 'KOREAN'end
 local function display()
  local label=mode=='KOREAN' and '한' or '영'
  button:SetText(active and label or '한/영')
  local b=active and active.gmmLanguageButton
  if b and b.SetText then b:SetText(label) end
 end
 local function sync(e)
  local lang=native(e)
  if lang and lang~=observed then
   observed=lang;mode=lang;lastChange=GetTime();display()
  end
 end
 local function selectMode(e,want,request)
  if e~=active or not e:HasFocus()then return end
  press=nil;lastChange=GetTime()
  if request and native(e)~=want and e.ToggleInputLanguage then e:ToggleInputLanguage()end
  observed=native(e);mode=want;display()
 end
 local function hook(box)
  if not box or box.gmmKorean then return end
  box.gmmKorean=true
  local prev,busy=box:GetText(),false
  local function reset(e)prev=e:GetText() end
  box:HookScript('OnEditFocusLost',reset)
  box:HookScript('OnEditFocusGained',reset)
  box:HookScript('OnTextChanged',function(e,user)
   if busy then return end
   local s=e:GetText()
   if s==prev then return end
   local old=prev;prev=s
   if not user or not e:HasFocus() or e~=active then return end
   sync(e)
   if e.IsInIMECompositionMode and e:IsInIMECompositionMode() then return end
   -- Some keyboards send no modifier events to a focused chat box.
   -- Two grave accents switch modes without sending the current draft.
   if old:sub(-1)=='`' and s==old..'`' then
    prev=old:sub(1,-2);busy=true;e:SetText(prev);e:SetCursorPosition(#prev);busy=false
    selectMode(e,other(mode),true)
    return
   end
   if mode~='KOREAN' or s:match('^%s*[%.!]') then return end
   local result
   if #s==#old+1 and s:sub(1,-2)==old and s:match('[A-Za-z]$') then
    local prefix,keys=splitLast(old)
    local k=s:sub(-1)
    if IsShiftKeyDown then k=IsShiftKeyDown() and k:upper() or k:lower() end
    result=prefix..compose(keys..k)
    if old:match('^/[^%s]*$')then
     -- A word already turned back into Latin keys continues as typed.
     local typed=typedKeys(old:sub(2))
     result=typed and slash('/'..typed..k) or result
    end
    result=commands[result] or result
   elseif #old-#s==3 and s==old:sub(1,-4) then
    local prefix,keys=splitLast(old)
    if #keys<2 then return end
    result=prefix..compose(keys:sub(1,-2))
   else return end
   if #result>255 then result=old end
   prev=result;busy=true;e:SetText(result);e:SetCursorPosition(#result);busy=false
  end)
 end
 local function toggle()
  local box=ChatEdit_GetActiveWindow and ChatEdit_GetActiveWindow()
  if not box or not box:HasFocus() then
   if GetCurrentKeyBoardFocus and GetCurrentKeyBoardFocus() then return end
   box=ChatEdit_ChooseBoxForSend and ChatEdit_ChooseBoxForSend() or ChatFrame1EditBox
   if not box then return end
   ChatEdit_ActivateChat(box)
  end
  if box==active then sync(box);selectMode(box,other(mode),true)end
 end
 -- Only observe keys while a Blizzard chat edit box has focus. No global
 -- bindings: right Alt still works for movement and action-bar shortcuts.
 local function modified()
  return IsShiftKeyDown() or IsControlKeyDown() or (IsLeftAltKeyDown and IsLeftAltKeyDown())
 end
 local function finish(e)
  local p=press
  if not p or p.queued then return end
  p.queued=true
  -- The IME can notify the edit box before or after the key event.
  A:After(0,function()
   if press~=p then return end
   press=nil
   if e~=active or not e:HasFocus() then return end
   selectMode(e,other(p.lang),true)
  end)
 end
 local function languageKey(e,key,down)
  if not e or e~=active or not e:HasFocus() then return end
  if key~='RALT' and key~='HANGUL' and key~='KANJI_HANGUL' and key~='LANG1' and key~='HANGEUL' and key~='VK_HANGUL' then
   if down and press and not press.queued then press=nil end
   return
  end
  if not down then
   -- Some keyboard layouts deliver only the release. A cancelled chord
   -- or a key already held on focus must not be interpreted as a tap.
   local now=GetTime()
   if not held and not press and not modified() and (not lastChange or now-lastChange>=.12)
     and (not lastRelease or now-lastRelease>=.12) then
    press={lang=mode}
   end
   lastRelease=now;held=nil;finish(e);return
  end
  if key=='RALT' then
   if held then return end
   held=true
  end
  if press or modified() or (lastChange and GetTime()-lastChange<.06) then return end
  press={lang=mode}
  if key~='RALT' then finish(e) end
 end
 A:On('MODIFIER_STATE_CHANGED',function(key,state)
  if active then languageKey(active,key,state==1 or state=='1' or state==true) end
 end)
 -- Some 5.4.8 clients omit modifier events while an EditBox has focus.
 -- Observe just the right Alt state, only for the lifetime of that focus.
 local monitor,wasRight
 if IsRightAltKeyDown then
  monitor=CreateFrame('Frame')
  monitor:Hide()
  monitor:SetScript('OnUpdate',function(f)
   if not active or not active:HasFocus() then f:Hide();return end
   sync(active)
   local right=not not IsRightAltKeyDown()
   if right~=wasRight or (held and press and not press.queued and not right) then
    wasRight=right
    languageKey(active,'RALT',right)
   end
  end)
 end
 local function watch(box)
  if not box or box.gmmLanguageWatch then return end
  box.gmmLanguageWatch=true
  hook(box)
  local name=box.GetName and box:GetName()
  local langButton=name and _G[name..'Language']
  if langButton then
   box.gmmLanguageButton=langButton
   local want
   langButton:HookScript('PreClick',function()
    if active==box then sync(box);want=other(mode) end
   end)
   langButton:HookScript('PostClick',function()
    if want then selectMode(box,want,false);want=nil end
   end)
  end
  local function gained(e)
   active=e;press=nil;lastChange=nil;lastRelease=nil
   local lang=native(e)
   if not mode or lang~=observed then mode=lang or mode or 'ROMAN' end
   observed=lang;display()
   held=nil
   if monitor then wasRight=not not IsRightAltKeyDown();held=wasRight;monitor:Show() end
  end
  box:HookScript('OnEditFocusGained',gained)
  box:HookScript('OnInputLanguageChanged',function(e)
   if active==e and e:HasFocus() then sync(e);display() end
  end)
  box:HookScript('OnEditFocusLost',function(e)
   if active==e then active=nil;press=nil;display();if monitor then monitor:Hide() end end
  end)
  box:HookScript('OnKeyDown',function(e,key)languageKey(e,key,true)end)
  box:HookScript('OnKeyUp',function(e,key)languageKey(e,key,false)end)
  if box:HasFocus() then gained(box) end
 end
 A:On('PLAYER_LOGIN',function()
  GMMPandaDB.koreanChat=nil
  button=N:Button(A.mini,'한/영',480,-4,54,29,toggle)
  A.mini:SetWidth(538)
  N:Hint(button,'한/영 전환','대화창에서 한/영 키 또는 오른쪽 Alt로 전환합니다. 반응이 없으면 숫자 1 왼쪽의 ` 키를 두 번 누르세요. 영문 /reload 또는 한글 /리로드로 UI를 다시 불러옵니다.')
  for i=1,NUM_CHAT_WINDOWS or 10 do watch(_G['ChatFrame'..i..'EditBox'])end
  if ChatEdit_ActivateChat then hooksecurefunc('ChatEdit_ActivateChat',watch)end
 end)
 SLASH_GMMKR1='/gmkr'
 SlashCmdList.GMMKR=function()A:After(.05,toggle)end
 SLASH_GMMKRRELOAD1='/리로드'
 SlashCmdList.GMMKRRELOAD=function()ReloadUI()end
end
