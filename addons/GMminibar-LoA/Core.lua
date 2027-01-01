-- 군단용 GM MINI BAR의 화면을 5.4.8 / EmuCoach 8.1용으로 옮긴 것
GMMPanda = {version='1.2.6',frames={},listeners={},data={},jobs={},toggles={}}
local A=GMMPanda
local driver=CreateFrame('Frame'); A.driver=driver
-- 5.4.8에는 C_Timer가 없어 한 프레임으로 대기열을 돌린다
local waits,clock={},CreateFrame('Frame');clock:Hide()
local function earlier(a,b)
 if a[1]~=b[1]then return a[1]<b[1]end
 return a[3]<b[3]
end
clock:SetScript('OnUpdate',function(self)
 local now=GetTime()
 if not waits[1] or waits[1][1]>now then return end
 local due={}
 while waits[1] and waits[1][1]<=now do due[#due+1]=table.remove(waits,1)end
 if #waits==0 then self:Hide()end
 for _,w in ipairs(due)do local ok,e=pcall(w[2]);if not ok then A:Error(e)end end
end)
local serial=0
function A.Timer(delay,fn)
 serial=serial+1
 local job={GetTime()+(delay or 0),fn,serial}
 local i=#waits+1
 while i>1 and earlier(job,waits[i-1])do waits[i]=waits[i-1];i=i-1 end
 waits[i]=job
 if #waits==1 then clock:Show()end
end
function A:On(event,fn)
 if not self.listeners[event] then self.listeners[event]={};if event:sub(1,4)~='GMM_' then pcall(driver.RegisterEvent,driver,event) end end
 table.insert(self.listeners[event],fn)
end
function A:Emit(event,...)
 for _,fn in ipairs(self.listeners[event] or {}) do
  local ok,err=pcall(fn,...)
  if not ok then self:Error(event..': '..tostring(err)) end
 end
end
driver:SetScript('OnEvent',function(_,event,...) A:Emit(event,...) end)
function A:Error(err)
 GMMPandaDiagnostics=GMMPandaDiagnostics or {errors={},events={}}
 local log=GMMPandaDiagnostics.errors;log[#log+1]=tostring(err)
 self.sessionErrors=self.sessionErrors or {};self.sessionErrors[#self.sessionErrors+1]=tostring(err)
 if #log>30 then table.remove(log,1) end
 self:Print(tostring(err),true)
end
function A:Print(text,err)
 if DEFAULT_CHAT_FRAME then DEFAULT_CHAT_FRAME:AddMessage((err and '|cffff6666' or '|cffffd200')..'GM MINI BAR:|r '..tostring(text)) end
end
function A:After(delay,fn) GMMPanda.Timer(delay,fn) end
-- 창과 명령은 전투 중에도 쓴다. Combat은 예전 검사 자리를 위해 남기고 항상 거짓을 돌려준다.
-- 게임이 전투 중에 정말로 막는 일(미니바 크기와 위치, 단축키, 가방 정리)만 Locked로 검사한다.
function A:Combat() return false end
function A:Locked() return InCombatLockdown and InCombatLockdown() and true or false end
function A:Trim(s) return tostring(s or ''):match('^%s*(.-)%s*$') end
function A:ValidName(s) return type(s)=='string' and #s>0 and #s<50 and not s:find('[%s%c%d%p]') end
function A:PlayerName() return UnitName('player') end
function A:Known(id)
 return (IsSpellKnown and IsSpellKnown(id)) or (IsPlayerSpell and IsPlayerSpell(id)) or false
end
function A:Send(command,source)
 command=self:Trim(command)
 if command:sub(1,1)~='.' or command:find('[\r\n]') or #command>240 then self:Print(self:L('invalid'),true);return false end
 if not self.ready then return false end
 if self.PrepareTravel then
  local moving=self:PrepareTravel(command,source)
  if moving==false then return false end
  if moving then source='travel' end
 end
 if UnitIsDeadOrGhost('player') and command:match('^%.revive') then
  SendChatMessage(command,'GUILD')
 else SendChatMessage(command,'SAY') end
 -- Account commands can contain passwords or email addresses.
 if not command:lower():match('^%.account%s')and not command:lower():match('^%.bnetaccount%s')then
  local h=GMMPandaDB.history;table.insert(h,1,{command=command,time=time()});if #h>30 then table.remove(h) end
 end
 self:Emit('GMM_COMMAND_SENT',command,source)
 return true
end
-- 창 안의 단추는 보안 단추가 아니다. 보안 단추가 하나라도 있으면 전투 중에 창 전체가 잠긴다.
-- 전투 밖에서는 투명한 보안 단추(cover) 하나를 마우스 아래 단추 위에 겹쳐 자동으로 자신을 대상으로 잡는다.
-- 전투 중에는 겹치지 않고, 아래의 보통 단추가 바로 명령을 보낸다.
function A:SelfTargeted() return not UnitExists('target') or UnitIsUnit('target','player') end
function A:RunAction(b,mouse)
 local act=b.gmAct;if not act then return end
 if mouse=='RightButton' and not act.right then return end
 local foreign=mouse~='RightButton' and not b.requirePlayer and not A:SelfTargeted()
 if foreign and not act.foreign then A:Print(A:L('selfTargetFail'),true);return end
 act.callback(b,mouse,foreign)
end
function A:SecureAction(button,callback,right,foreign)
 button:RegisterForClicks('LeftButtonUp','RightButtonUp')
 button.gmAct={callback=callback,right=right,foreign=foreign}
 button:SetScript('OnClick',function(b,mouse)A:RunAction(b,mouse or 'LeftButton')end)
 return true
end
function A:SetSecureEnabled(button,enabled)
 if enabled then button:Enable() else button:Disable() end
end
local cover=CreateFrame('Button','GMMPandaCover',UIParent,'SecureActionButtonTemplate');A.cover=cover
cover:Hide();cover:SetFrameStrata('TOOLTIP');cover:RegisterForClicks('LeftButtonUp','RightButtonUp')
local function uncover()
 local b=cover.owner;if not b then return end
 cover.owner=nil;cover:Hide()
 if b.UnlockHighlight then b:UnlockHighlight()end
 local leave=b:GetScript('OnLeave');if leave then leave(b)end
end
local function configureCover(b)
 if cover.commandWheel~=b.commandWheel then
  cover.commandWheel=b.commandWheel;cover:EnableMouseWheel(b.commandWheel~=nil)
 end
 local appear=b.entry and b.entry.key=='appear'
 local macro=b.gmMacro or (b.clearTarget or b.travel or appear)and '/cleartarget'or nil
 cover:SetAttribute('type1',macro and 'macro'or not b.requirePlayer and not b.gmPlain and 'target'or nil)
 cover:SetAttribute('macrotext1',macro);cover:SetAttribute('unit1','player')
 cover:SetAttribute('type2',appear and 'macro'or nil)
 cover:SetAttribute('macrotext2',appear and '/cleartarget'or nil)
end
local function coverOn(b)
 local left,bottom=b:GetLeft(),b:GetBottom();if not left or not bottom then return end
 local ratio=b:GetEffectiveScale()/UIParent:GetEffectiveScale()
 uncover();cover.owner=b
 configureCover(b)
 cover:ClearAllPoints();cover:SetPoint('BOTTOMLEFT',UIParent,'BOTTOMLEFT',left*ratio,bottom*ratio);cover:SetSize(b:GetWidth()*ratio,b:GetHeight()*ratio)
 cover:Show();if b.LockHighlight then b:LockHighlight()end
 local enter=b:GetScript('OnEnter');if enter then enter(b)end
end
-- Arm immediately on entry. Refresh the secure action if the quest or party
-- selection changes while the cursor is still over the button.
function A:PrepareActionCover(b)
 if self:Locked()then return end
 if cover.owner==b then
  if b:IsVisible() and b:IsEnabled()then configureCover(b)else uncover()end
 elseif b:IsVisible() and b:IsEnabled() and GetMouseFocus()==b then coverOn(b)end
end
function A:ReleaseCommandCover()
 if cover.owner and cover.owner.commandWheel and not self:Locked()then uncover()end
end
cover:SetScript('OnMouseWheel',function(_,delta)
 local b=cover.owner
 if b and b.commandWheel then b.commandWheel(b,delta)end
end)
-- This build's .gps ignores a player name. For .appear keep the chosen
-- player name before the secure button clears the target for the GPS read.
cover:SetScript('PreClick',function()
 local b=cover.owner
 if b then
  b.travelName=nil
  if b.entry and b.entry.key=='appear' and UnitIsPlayer('target')and not UnitIsUnit('target','player')then
   b.travelName=UnitName('target')
  end
 end
end)
cover:SetScript('PostClick',function(_,mouse)
 local b=cover.owner;if not b or not b:IsVisible()or not b:IsEnabled()then return end
 if b.gmPost then b.gmPost(b,mouse)else A:RunAction(b,mouse)end
 b.travelName=nil
end)
cover:SetScript('OnEnter',function()local b=cover.owner;local enter=b and b:GetScript('OnEnter');if enter then enter(b)end end)
local watch=CreateFrame('Frame');local wait=0
watch:Hide()
local actionWindows={NamePrompt=true,Quests=true,ItemQuantity=true}
function A:WatchActions(frame,key)
 if self.mainWindows[key]then actionWindows[key]=true end
 if not actionWindows[key]then return end
 frame:HookScript('OnShow',function()watch:Show()end)
 frame:HookScript('OnHide',function()
  if cover.owner and not A:Locked()and not cover.owner:IsVisible()then uncover()end
  for name in pairs(actionWindows)do
   local other=A.frames[name]
   if other and other~=frame and other:IsVisible()then return end
  end
  watch:Hide()
 end)
 if frame:IsVisible()then watch:Show()end
end
watch:SetScript('OnUpdate',function(_,dt)
 wait=wait+dt;if wait<.03 then return end;wait=0
 if A:Locked()then return end
 local b=cover.owner
 if b then if not b:IsVisible()or not b:IsEnabled()or not cover:IsMouseOver()or not b:IsMouseOver()then uncover()end;return end
 b=GetMouseFocus and GetMouseFocus()
 -- GetMouseFocus가 다른 애드온의 이름 없는 표를 돌려줄 수 있어 우리 표시가 있을 때만 다룬다
 if type(b)=='table'and (b.gmAct or b.gmPost)and b:IsVisible()and b:IsEnabled()then coverOn(b)end
end)
-- 이 이벤트는 잠기기 직전에 온다. 이때 치워 두면 전투 중에는 아래의 보통 단추가 눌린다.
A:On('PLAYER_REGEN_DISABLED',function()if not A:Locked()then uncover()end end)
function A:RestorePoint(frame,key,point,x,y)
 local p=GMMPandaDB.points[key]
 frame:ClearAllPoints()
 if p then frame:SetPoint(p[1],UIParent,p[1],p[2],p[3]) else frame:SetPoint(point or 'CENTER',UIParent,point or 'CENTER',x or 0,y or 0) end
end
function A:SavePoint(frame,key)
 local p,_,_,x,y=frame:GetPoint();GMMPandaDB.points[key]={p,x,y}
end
A.mainWindows={Settings=true,BagPanel=true,Travel=true,Items=true,Spells=true,Professions=true,QuestPanel=true,Utilities=true,Commands=true}
A.minWindowScale,A.maxWindowScale=.6,1.6
function A:Show(key)
 if self:Combat() then self:Print(self:L('combat'),true);return end
 if self.mainWindows[key]then
  if self.packs and self.packs[key] and not self:RequireData(key)then return end
  for k,f in pairs(self.frames)do if k~=key and (f.mainWindow or k=='Bags')then f:Hide()end end
 end
 if key=='Quests' then
  if self.frames.QuestPanel then self.frames.QuestPanel:Hide()end
  if QuestLogFrame and not QuestLogFrame:IsShown() then ShowUIPanel(QuestLogFrame)end
 end
 if self.frames[key] then local f=self.frames[key];if f.mainWindow then self:RestorePoint(f,'main','CENTER',78,0);f:RefreshLock()end;f:Show();self.UI:BringToFront(f);return end
 local fn=self['Create'..key]
 if fn then fn(self) else self:Print(self:L('unavailable'),true) end
end
A:On('ADDON_LOADED',function(name)
 if name~='GMminibar-LoA' then return end
 GMMPandaDB=type(GMMPandaDB)=='table' and GMMPandaDB or {}
 local d=GMMPandaDB
 -- Schema 1 stored true even for users who never chose automatic sorting.
 if (tonumber(d.schema)or 0)<2 then d.autoSortBags=false;d.schema=2 end
 d.points=d.points or {};d.history=d.history or {};d.favorites=d.favorites or {};d.bindings=d.bindings or {}
 d.scale=math.max(.65,math.min(1.60,tonumber(d.scale) or 1));d.locale=d.locale or 'auto'
 d.windowScale=math.max(A.minWindowScale,math.min(A.maxWindowScale,tonumber(d.windowScale)or 1))
 for key,value in pairs({questCompanion=true,hideCombat=false,unifiedBags=true,autoSortBags=false,autoSellJunk=false})do if d[key]==nil then d[key]=value end end
 if d.combatOpen==nil then d.combatOpen=true;d.hideCombat=false end
 GMMPandaDiagnostics=type(GMMPandaDiagnostics)=='table' and GMMPandaDiagnostics or {}
 GMMPandaDiagnostics.errors=GMMPandaDiagnostics.errors or {};GMMPandaDiagnostics.events=GMMPandaDiagnostics.events or {}
 A.ready=true
end)
A:On('PLAYER_LOGIN',function()
 A:CreateMiniBar()
 local ver,build,_,toc=GetBuildInfo()
 A.client={version=ver,build=build,interface=toc,locale=GetLocale()}
 A:Print(A:L('loaded')..' /gmbar')
 if tonumber(toc)~=50400 then A:Print(A:L('wrongVersion'),true) end
end)
SLASH_GMMPANDARAW1='/gmcmd';SlashCmdList.GMMPANDARAW=function(text)A:Send(text)end
SLASH_GMMPANDA1='/gmbar';SLASH_GMMPANDA2='/gmminibar';SLASH_GMMPANDA3='/gmmop'
SlashCmdList.GMMPANDA=function(text)
 local cmd=A:Trim(text):lower()
 if cmd=='version' or cmd=='버전' then A:Print('GM MINI BAR  '..A.version..'  /  EmuCoach 8.1  /  18414')
 elseif cmd=='reset' then
  if A:Locked() then A:Print(A:L('combat'),true);return end
  GMMPandaDB.points={};GMMPandaDB.scale=1;A:ResetMiniBar()
 elseif cmd=='bags' then
  if GMMPandaDB.unifiedBags==false then ToggleAllBags()else A:OpenBags()end
 elseif cmd=='quest' then A:Show('Quests')
 elseif cmd=='travel' or cmd=='순간이동' then A:Show('Travel')
 elseif cmd=='test' then A:RunDiagnostics()
 elseif cmd=='audit' then A:AuditUtilityCommands()
 elseif cmd=='auditstop' then A.utilityAudit=nil
 else A:Show('Utilities') end
end
