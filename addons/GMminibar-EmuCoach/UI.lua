local A=GMMPanda
local N={mainWidth=604,mainHeight=614,menuWidth=154};A.UI=N
local window={bgFile='Interface\\Buttons\\WHITE8X8',edgeFile='Interface\\DialogFrame\\UI-DialogBox-Border',tile=true,tileSize=32,edgeSize=24,insets={left=7,right=7,top=7,bottom=7}}
local inset={bgFile='Interface\\ChatFrame\\ChatFrameBackground',edgeFile='Interface\\Tooltips\\UI-Tooltip-Border',tile=true,tileSize=16,edgeSize=12,insets={left=3,right=3,top=3,bottom=3}}
function N:Panel(f,inner)
 f:SetBackdrop(inner and inset or window);f:SetBackdropColor(.025,.035,.045,1);f:SetBackdropBorderColor(.7,.63,.42,1)
end
function N:Text(parent,text,x,y,width,small)
 local f=parent:CreateFontString(nil,'OVERLAY',small and 'GameFontHighlightSmall' or 'GameFontNormal')
 f:SetPoint('TOPLEFT',parent,'TOPLEFT',x or 0,y or 0);if width then f:SetWidth(width) end
 f:SetJustifyH('LEFT');f:SetText(text or '');return f
end
function N:Button(parent,text,x,y,width,height,callback,secure,name)
 local b=CreateFrame('Button',name,parent,'UIPanelButtonTemplate')
 b:SetPoint('TOPLEFT',parent,'TOPLEFT',x or 0,y or 0);b:SetSize(width or 100,height or 24);b:SetText(text or '')
 if callback then b:SetScript('OnClick',callback) end
 return b
end
function N:Edit(parent,x,y,width,text)
 local e=CreateFrame('EditBox',nil,parent);e:SetAutoFocus(false);e:ClearFocus();e:SetSize(width,25);e:SetPoint('TOPLEFT',x,y);N:Panel(e,true)
 e:SetFontObject(ChatFontNormal);e:SetTextInsets(6,6,0,0);e:SetAutoFocus(false);e:SetMaxLetters(120)
 e:SetScript('OnEscapePressed',function(s)s:ClearFocus()end);e:SetScript('OnHide',function(s)s:ClearFocus()end);e:SetText(text or '');return e
end
function N:Check(parent,text,x,y,fn)
 local b=CreateFrame('CheckButton',nil,parent,'UICheckButtonTemplate');b:SetPoint('TOPLEFT',x,y);b:SetSize(24,24)
 b.label=N:Text(b,text,27,-5,215,true);b:SetScript('OnClick',function(s)fn(s:GetChecked() and true or false)end);return b
end
function N:Hint(b,title,body)
 b:SetScript('OnEnter',function(s)GameTooltip:SetOwner(s,'ANCHOR_RIGHT');GameTooltip:SetText(title,1,.82,0);if body then GameTooltip:AddLine(body,1,1,1,true)end;GameTooltip:Show()end)
 b:SetScript('OnLeave',function()GameTooltip:Hide()end)
end
function N:Icon(parent,texture,x,y,size)
 local t=parent:CreateTexture(nil,'ARTWORK');t:SetPoint('TOPLEFT',x,y);t:SetSize(size or 24,size or 24);t:SetTexture(texture or 'Interface\Icons\INV_Misc_QuestionMark');t:SetTexCoord(.07,.93,.07,.93);return t
end
local totalWidth=N.mainWidth+N.menuWidth
local function scaleLimit()
 return math.min(A.maxWindowScale,(UIParent:GetWidth()-20)/totalWidth,(UIParent:GetHeight()-28)/N.mainHeight)
end
function N:FitFrame(f)
 if f.mainWindow then
  local scale=math.min(GMMPandaDB.windowScale or 1,scaleLimit())
  if scale>0 and f:GetScale()~=scale then f:SetScale(scale)end
  return
 end
 local widthLimit,heightLimit=(UIParent:GetWidth()-175)/f.fitWidth,(UIParent:GetHeight()-28)/f.fitHeight
 f:SetScale(math.min(1,widthLimit,heightLimit))
end
-- 보통 틀이라 전투 중에도 창을 열고 닫을 수 있다. 숨기기는 설정에서 켰을 때만 한다.
local combatWindows=CreateFrame('Frame','GMMPandaCombatWindows',UIParent)
combatWindows:SetAllPoints(UIParent);N.combatWindows=combatWindows
function N:ApplyCombatVisibility(fighting)
 if fighting==nil then fighting=A:Locked()end
 if GMMPandaDB.hideCombat and fighting then combatWindows:Hide()else combatWindows:Show()end
end
A:On('PLAYER_LOGIN',function()N:ApplyCombatVisibility()end)
A:On('PLAYER_REGEN_DISABLED',function()N:ApplyCombatVisibility(true)end)
A:On('PLAYER_REGEN_ENABLED',function()N:ApplyCombatVisibility(false)end)
function N:BringToFront(f)
 -- 숨겨진 창의 레벨까지 누적하면 검색창 배경이 버튼과 입력칸을 덮는다.
 -- 자식 프레임의 순서는 유지하고 클라이언트가 최상위 창만 정렬하게 한다.
 f:Raise()
end
local function fitWindows()
 if A:Combat()then return end
 for _,f in pairs(A.frames)do if f.fitWidth then N:FitFrame(f)end end
end
A:On('DISPLAY_SIZE_CHANGED',fitWindows);A:On('UI_SCALE_CHANGED',fitWindows);A:On('PLAYER_REGEN_ENABLED',fitWindows)
-- Map transfers close UISpecialFrames. Exclude only the current GM panel
-- during a requested trip, without reopening anything the player closed.
local trip
local function endTrip(t)
 if not t or t~=trip then return end
 trip=nil
 for _,name in ipairs(UISpecialFrames)do if name==t.name then return end end
 table.insert(UISpecialFrames,math.min(t.index,#UISpecialFrames+1),t.name)
end
local function panelHidden(f)
 if trip and trip.frame==f then endTrip(trip)end
end
A:On('GMM_COMMAND_SENT',function(_,source)
 if source~='travel' then return end
 endTrip(trip)
 for key in pairs(A.mainWindows)do
  local f=A.frames[key]
  if f and f:IsShown()then
   local name=f:GetName()
   for i,v in ipairs(UISpecialFrames)do
    if v==name then
     table.remove(UISpecialFrames,i)
     local t={frame=f,name=name,index=i}
     trip=t
     -- Same-map moves and failed requests may have no world transition.
     A:After(2,function()
      if trip~=t then return end
      if t.loading then A:After(60,function()endTrip(t)end)else endTrip(t)end
     end)
     return
    end
   end
   return
  end
 end
end)
local function loading()
 if trip then trip.loading=true end
end
local function arrived()
 local t=trip
 if t then A:After(0,function()endTrip(t)end)end
end
A:On('PLAYER_LEAVING_WORLD',loading)
A:On('LOADING_SCREEN_ENABLED',loading)
A:On('PLAYER_ENTERING_WORLD',arrived)
A:On('LOADING_SCREEN_DISABLED',arrived)
A:On('ZONE_CHANGED_NEW_AREA',function()if trip and not trip.loading then arrived()end end)
-- Keep the top left of the side menu still while scaling the whole window.
local function resizeGrip(f)
 local b=CreateFrame('Button',nil,f)
 b:SetSize(17,17);b:SetPoint('BOTTOMRIGHT',-1,1)
 local texture='Interface\\ChatFrame\\UI-ChatIM-SizeGrabber-'
 b:SetNormalTexture(texture..'Up');b:SetHighlightTexture(texture..'Highlight');b:SetPushedTexture(texture..'Down')
 N:Hint(b,A:L('settingsWindowScale'),A:L('resizeHint'))
 local startX,startY,startScale,left,top
 local function finish()
  if not startScale then return end
  b:SetScript('OnUpdate',nil)
  local changed=f:GetScale()~=startScale
  startScale=nil
  if changed then
   A:SavePoint(f,'main')
   A:SetOption('windowScale',f:GetScale())
  end
 end
 local function updateScale()
  local x,y=GetCursorPosition()
  if x==startX and y==startY and f:GetScale()==startScale then return end
  local delta=((x-startX)*totalWidth+(startY-y)*N.mainHeight)/(totalWidth^2+N.mainHeight^2)/UIParent:GetEffectiveScale()
  local scale=math.min(scaleLimit(),math.max(A.minWindowScale,math.floor((startScale+delta)*100+.5)/100))
  if scale<=0 or math.abs(scale-f:GetScale())<.00001 then return end
  f:ClearAllPoints();f:SetScale(scale)
  f:SetPoint('TOPLEFT',UIParent,'TOPLEFT',left/scale+N.menuWidth,top/scale)
 end
 local function update()
  if GMMPandaDB.windowLocked then finish();return end
  updateScale()
  if not IsMouseButtonDown('LeftButton') then finish()end
 end
 b:SetScript('OnMouseDown',function(_,button)
  if button~='LeftButton' or GMMPandaDB.windowLocked or A:Combat() then return end
  GameTooltip:Hide()
  startX,startY=GetCursorPosition()
  -- A fast drag may already report the release position on mouse down.
  local cx,cy=b:GetCenter()
  local unit=b:GetEffectiveScale()
  if math.abs(startX/unit-cx)>b:GetWidth()/2 or math.abs(startY/unit-cy)>b:GetHeight()/2 then
   startX,startY=cx*unit,cy*unit
  end
  startScale=f:GetScale()
  left=(f:GetLeft()-N.menuWidth)*startScale
  top=f:GetTop()*startScale-UIParent:GetHeight()
  b:SetScript('OnUpdate',update)
 end)
 b:SetScript('OnMouseUp',function(_,button)
  if startScale and button=='LeftButton' then updateScale();finish()end
 end)
 b:SetScript('OnHide',finish)
 return b
end
function N:Frame(key,title,width,height)
 local mainWindow=A.mainWindows[key]
 if mainWindow then width,height=N.mainWidth,N.mainHeight end
 local gmWindow=mainWindow or key=='Quests'or key=='Difficulty'or key=='NamePrompt'
 local f=CreateFrame('Frame','GMMPanda'..key,gmWindow and combatWindows or UIParent);f:SetSize(width,height);f:SetFrameStrata('HIGH');f:SetClampedToScreen(true);N:Panel(f)
 if mainWindow then f:SetClampRectInsets(-N.menuWidth,0,0,0)end
 f:SetToplevel(true)
 f.fitWidth=width;f.fitHeight=height
 f:SetMovable(true);f:EnableMouse(true);f:RegisterForDrag('LeftButton')
 f.mainWindow=mainWindow
 f:SetScript('OnDragStart',function(s)if not A:Combat() and not (s.mainWindow and GMMPandaDB.windowLocked) then s:StartMoving()end end)
 f:SetScript('OnDragStop',function(s)s:StopMovingOrSizing();A:SavePoint(s,s.mainWindow and 'main' or key)end)
 f.title=N:Text(f,title,18,-16,width-80)
 f.close=CreateFrame('Button',nil,f,'UIPanelCloseButton');f.close:SetPoint('TOPRIGHT',-4,-4);f.close:SetScript('OnClick',function()if not A:Combat() then f:Hide()end end)
 if f.mainWindow then
  f.lock=N:Button(f,'',-51,-8,22,23,function()GMMPandaDB.windowLocked=not GMMPandaDB.windowLocked;f:RefreshLock()end)
  f.lock:ClearAllPoints();f.lock:SetPoint('TOPRIGHT',-37,-8)
  f.lock.icon=N:Icon(f.lock,'Interface\\Buttons\\LockButton-Unlocked-Up',1,-1,20)
  f.resize=resizeGrip(f)
  function f:RefreshLock()
   self.lock.icon:SetTexture(GMMPandaDB.windowLocked and 'Interface\\Buttons\\LockButton-Locked-Up' or 'Interface\\Buttons\\LockButton-Unlocked-Up')
   if GMMPandaDB.windowLocked then self.resize:Hide()else self.resize:Show()end
  end
  f:RefreshLock();N:Hint(f.lock,A:L('lockWindow'))
 end
 N:FitFrame(f)
 A:RestorePoint(f,f.mainWindow and 'main' or key,'CENTER',f.mainWindow and 78 or 0,0)
 A.frames[key]=f
 A:WatchActions(f,key)
 -- The quest helper contains a secure completion button and follows the map.
 -- Blizzard's generic Escape list can call Hide in combat even while its
 -- combat parent is already hidden. Let the guarded map hook close it instead.
 if key~='Quests'then table.insert(UISpecialFrames,f:GetName())end
 if mainWindow then f:HookScript('OnHide',panelHidden)end
 N:BringToFront(f)
 return f
end
-- A heading, when present, belongs immediately above its first action.
A.locales.koKR.phoenix='버프류'
A.locales.enUS.phoenix='Buffs'
local menu={
 {'settings','Settings'},
 {'bags','BagPanel','menuInventory'},{'bank','Bank'},{'lookupItem','Items'},
 {'travel','Travel','menuTravel'},{'island','Island'},{'recall','TravelBack'},
 {'questPanel','QuestPanel','menuCharacter'},{'spells','Spells'},{'professions','Professions'},{'phoenix','Phoenix'},
 {'utilities','Utilities','menuTools'},{'commands','Commands'},
}
local pad,gap,heading=12,6,38
local available=N.mainHeight-2*pad+gap
for _,v in ipairs(menu)do if v[3]then available=available-heading end end
local pitch=available/#menu
local function menuHeading(m,key,y)
 local mid=y+math.floor((heading-gap)/2)
 local label=N:Text(m,'|cffddc28b'..A:L(key)..'|r',10,-mid+6,N.menuWidth-20,true)
 label:SetJustifyH('CENTER')
 for _,x in ipairs({14,N.menuWidth-40})do
  local line=m:CreateTexture(nil,'ARTWORK')
  line:SetTexture('Interface\\Buttons\\WHITE8X8');line:SetVertexColor(.66,.52,.27,.8)
  line:SetPoint('TOPLEFT',x,-mid);line:SetSize(26,1)
 end
end
local function setIslandState(button,onIsland)
 if onIsland then
  button:Disable()
  if A.cover and A.cover.owner==button then A:PrepareActionCover(button)end
 else button:Enable()end
end
local function refreshIslandMenus()
 local onIsland=A:AtGMIsland()
 for _,frame in pairs(A.frames)do
  local button=frame.menu and frame.menu.buttons and frame.menu.buttons.Island
  if button then setIslandState(button,onIsland)end
 end
end
for _,event in ipairs({'PLAYER_ENTERING_WORLD','ZONE_CHANGED_NEW_AREA','ZONE_CHANGED','ZONE_CHANGED_INDOORS'})do
 A:On(event,refreshIslandMenus)
end
function N:Menu(owner)
 local m=CreateFrame('Frame',nil,owner);m:SetSize(N.menuWidth,N.mainHeight);N:Panel(m);m:SetPoint('TOPRIGHT',owner,'TOPLEFT',0,0)
 m:EnableMouse(true)
 m.buttons={}
 local y=pad
 for _,v in ipairs(menu)do
  local key,dest,group=v[1],v[2],v[3]
  if group then menuHeading(m,group,y);y=y+heading end
  local b=N:Button(m,A:L(key),9,-y,N.menuWidth-18,pitch-gap,function()
   if A:Combat() then return end
   if dest=='BagPanel' then A:ToggleBags(true);return end
   if dest=='Bank' then A:ToggleMenuBank();return end
   if dest=='Island' then A:GoIsland();return end
   if dest=='TravelBack' then A:TravelBack();return end
   if A.frames[dest]~=owner then A:Show(dest)end
  end);m.buttons[dest]=b
  if A.frames[dest]==owner then b:LockHighlight()end
  if dest=='Bank' then N:Hint(b,A:L('bank'),'GM Lv.3   .bank')end
  if (dest=='Island'or dest=='TravelBack')and A.TravelButton then A:TravelButton(b)end
  if dest=='TravelBack' then
   b.gmmBackHint=function(s,here)
    GameTooltip:SetOwner(s,'ANCHOR_RIGHT');GameTooltip:SetText(A:L('recall'),1,.82,0)
    GameTooltip:AddLine(A:TravelBackHint(here),1,1,1,true);GameTooltip:Show()
   end
   b:SetScript('OnEnter',b.gmmBackHint)
   b:SetScript('OnLeave',function()GameTooltip:Hide()end)
  end
  y=y+pitch
 end
 owner.menu=m
 local island=m.buttons.Island
 local function refreshIsland()
  island:SetText(A:L('island'))
  setIslandState(island,A:AtGMIsland())
 end
 island:HookScript('OnShow',refreshIsland)
 refreshIsland()
end
function N:Card(parent,label,texture,x,y,width,height,secure,iconSize)
 local b=CreateFrame('Button',nil,parent);b:SetPoint('TOPLEFT',x,y);b:SetSize(width,height);N:Panel(b,true)
 iconSize=iconSize or 30
 if iconSize>0 then b.icon=N:Icon(b,texture,width-iconSize-13,-(height-iconSize)/2,iconSize)end
 b.label=N:Text(b,label,14,-(height-14)/2,width-iconSize-38)
 b:SetHighlightTexture('Interface\\QuestFrame\\UI-QuestTitleHighlight','ADD')
 return b
end
function N:List(parent,x,y,width,height,rowheight,columns,secure)
 columns=columns or 1
 local f=CreateFrame('Frame',nil,parent);f:SetPoint('TOPLEFT',x,y);f:SetSize(width,height);N:Panel(f,true);f.rows={};f.page=1;f.data={};f.columns=columns;f.perPage=math.floor((height-62)/rowheight)*columns
 local rw=(width-16-(columns-1)*10)/columns
 for i=1,f.perPage do
  local b=CreateFrame('Button',nil,f);b:SetPoint('TOPLEFT',8+((i-1)%columns)*(rw+10),-8-math.floor((i-1)/columns)*rowheight);b:SetSize(rw,rowheight-4);N:Panel(b,true)
  b.icon=N:Icon(b,'Interface\Icons\INV_Misc_QuestionMark',5,-5,math.min(34,rowheight-14));b.title=N:Text(b,'',rowheight-3,-5,rw-rowheight-8,true);b.title:SetHeight(rowheight-12)
  b:SetHighlightTexture('Interface\\QuestFrame\\UI-QuestTitleHighlight','ADD')
  b:SetScript('OnClick',function(_,mouse)if b.entry and f.onSelect then f.onSelect(b.entry,mouse)end end);b:RegisterForClicks('LeftButtonUp','RightButtonUp');f.rows[i]=b
 end
 local nav=width<350 and 65 or 80
 f.prev=N:Button(f,A:L('previous'),8,-height+30,nav,22,function()f.page=math.max(1,f.page-1);f:Refresh()end)
 f.next=N:Button(f,A:L('next'),width-8-nav,-height+30,nav,22,function()f.page=math.min(math.max(1,math.ceil(#f.data/f.perPage)),f.page+1);f:Refresh()end)
 f.status=N:Text(f,'',nav+11,-height+25,width-2*nav-22,true);f.status:SetJustifyH('CENTER')
 function f:Refresh()
  local pages=math.max(1,math.ceil(#self.data/self.perPage));self.page=math.min(self.page,pages)
  for i,b in ipairs(self.rows) do
   local entry=i<=self.perPage and self.data[(self.page-1)*self.perPage+i];b.entry=entry and (self.resolve and self.resolve(entry) or entry)
   if b.entry then b:Show();if self.render then self.render(b,b.entry)end else b:Hide()end
  end
  self.status:SetText(#self.data..'   '..self.page..' / '..pages)
  if self.page>1 then self.prev:Enable() else self.prev:Disable()end
  if self.page<pages then self.next:Enable() else self.next:Disable()end
 end
 function f:SetData(data)self.data=data or {};self.page=1;self:Refresh()end
 f:EnableMouseWheel(true);f:SetScript('OnMouseWheel',function(s,d)s.page=math.max(1,math.min(math.max(1,math.ceil(#s.data/s.perPage)),s.page-d));s:Refresh()end)
 return f
end
function N:Choice(parent,text,icon,x,y,width,height,callback)
 local b=N:Card(parent,text,icon,x,y,width,height,false)
 b.icon:ClearAllPoints();b.icon:SetPoint('RIGHT',-5,0);b.icon:SetSize(height-8,height-8)
 b.label:ClearAllPoints();b.label:SetPoint('LEFT',8,0);b.label:SetWidth(width-height-6);b.label:SetFontObject(GameFontHighlightSmall)
 b:SetScript('OnClick',callback)
 function b:SetSelected(on)self:SetBackdropBorderColor(on and 1 or .4,on and .82 or .4,on and .1 or .4,1)end
 return b
end
-- A selectable dropdown, never a hidden sequence of cycle-button states.
function N:DropDown(parent,x,y,width,values,fn,maxRows)
 maxRows=maxRows or 11
 local b=CreateFrame('Button',nil,parent);b:SetPoint('TOPLEFT',x,y);b:SetSize(width,24);N:Panel(b,true)
 b.label=N:Text(b,'',8,-5,width-29,true);N:Text(b,'▼',width-22,-5,18,true);b.values=values;b.value=false
 function b:Refresh()
  local name=A:L('all');for _,v in ipairs(self.values)do if v.value==self.value then name=v.label;break end end;self.label:SetText(name)
 end
 function b:SetValues(v)self.values=v;self:Refresh()end
 function b:SetValue(v,silent)self.value=v or false;self:Refresh();if not silent then fn(self.value)end end
 b:SetScript('OnClick',function()
  if b.popup and b.popup:IsShown()then b.popup:Hide();return end
  if N.openDropdown then N.openDropdown:Hide()end
  if not b.popup then
   local p=CreateFrame('Frame',nil,b);b.popup=p;p:SetPoint('TOPLEFT',b,'BOTTOMLEFT',0,-2);p:SetSize(width,276);p:SetFrameStrata('TOOLTIP');p:SetClampedToScreen(true);p:EnableMouse(true);N:Panel(p,true);p.buttons={}
   for i=1,maxRows do local entry=N:Button(p,'',4,-4-(i-1)*24,width-8,23,function(s)if s.option then b:SetValue(s.option.value);p:Hide()end end);p.buttons[i]=entry end
   function p:Refresh()
    for i,v in ipairs(self.buttons)do v.option=b.values[self.offset+i];if v.option then v:SetText(v.option.label);v:Show()else v:Hide()end end
    self:SetHeight(math.min(maxRows,#b.values)*24+8)
   end
   p:EnableMouseWheel(true);p:SetScript('OnMouseWheel',function(s,d)s.offset=math.max(0,math.min(math.max(0,#b.values-maxRows),s.offset-d*3));s:Refresh()end)
  end
  N.openDropdown=b.popup;b.popup.offset=0;b.popup:Refresh();b.popup:Show()
 end)
 parent:HookScript('OnHide',function()if b.popup then b.popup:Hide()end end);b:Refresh();return b
end
function N:Cycle(parent,label,values,x,y,width,fn)
 local b=N:Button(parent,'',x,y,width,25);b.index=1
 function b:Refresh()self:SetText(label..': '..tostring(values[self.index].label))end
 b:RegisterForClicks('LeftButtonUp','RightButtonUp');b:SetScript('OnClick',function(s,mouse)s.index=((s.index-1+(mouse=='RightButton' and -1 or 1))%#values)+1;s:Refresh();fn(values[s.index].value)end);b:Refresh();return b
end
function A:RefreshSettings()
 local f=self.frames.Settings;if f then f:Refresh()end
end
function A:SetOption(key,value)
 if key=='scale'and self:Locked()then self:Print(self:L('combat'),true);self:RefreshSettings();return false end
 if key=='autoLoot'then SetCVar('autoLootDefault',value and '1'or '0')
 elseif key=='windowScale'or key=='scale'then
  local low,high=key=='scale'and .65 or A.minWindowScale,key=='scale'and 1.6 or A.maxWindowScale
  GMMPandaDB[key]=math.floor(math.max(low,math.min(high,tonumber(value)or 1))*100+.5)/100
  if key=='scale'then if self.mini then self.mini:SetScale(GMMPandaDB.scale)end else fitWindows()end
 elseif key=='questCompanion'or key=='hideCombat'or key=='unifiedBags'or key=='autoSortBags'or key=='autoSellJunk'then
  GMMPandaDB[key]=value and true or false
  if key=='questCompanion'then self:UpdateQuestCompanion()
  elseif key=='hideCombat'then N:ApplyCombatVisibility()
  elseif key=='unifiedBags'then
   local bags=self.frames.Bags;if bags then bags:Hide()end;self:UpdateBagBindings()
  elseif key=='autoSortBags'then
   local bags=self:BagView();if bags then if value then bags:RequestSort(false)else bags:StopSort()end end
  elseif key=='autoSellJunk'and not value then
   self:StopAutoSell()
  end
 else return false end
 self:RefreshSettings();return true
end
function A:RestoreWindowPositions()
 if self:Combat()then return end
 self:ResetQuestLogPosition()
 GMMPandaDB.points.main=nil;GMMPandaDB.points.Bags=nil;GMMPandaDB.windowLocked=false;GMMPandaDB.bagLocked=false
 for _,f in pairs(self.frames)do if f.mainWindow then self:RestorePoint(f,'main','CENTER',78,0);f:RefreshLock()end end
 local bags=self.frames.Bags;if bags then bags:ClearAllPoints();bags:SetPoint('TOPRIGHT',UIParent,'TOPRIGHT',-8,-65);bags:RefreshLock()end
 self:RefreshSettings()
end
function A:CreateSettings()
 local f=N:Frame('Settings',self:L('settings'));N:Menu(f)
 f.checks={};f.languageButtons={}
 local function section(key,y,h)
  local p=CreateFrame('Frame',nil,f);p:SetPoint('TOPLEFT',16,y);p:SetSize(N.mainWidth-32,h);N:Panel(p,true)
  N:Text(p,A:L(key),14,-14,400)
  return p
 end
 local display=section('settingsDisplay',-43,157)
 local options=section('settingsOptions',-210,262)
 N:Text(display,self:L('language'),16,-48,156,true)
 for i,v in ipairs({{'auto','AUTO'},{'koKR','한국어'},{'enUS','English'}})do
  local code=v[1];local b=N:Button(display,v[2],190+(i-1)*124,-41,118,26,function()
   if A:Combat()then return end;GMMPandaDB.locale=code;f:Refresh();f.note:SetText(A:L('languageReload'))
  end);f.languageButtons[code]=b
 end
 local function scaleRow(key,label,y)
  N:Text(display,A:L(label),16,y,210,true);local number=N:Text(display,'',368,y,66,true)
  local less=N:Button(display,'−',442,y+7,54,26,function()A:SetOption(key,GMMPandaDB[key]-.05)end)
  local more=N:Button(display,'+',502,y+7,54,26,function()A:SetOption(key,GMMPandaDB[key]+.05)end)
  return {value=number,less=less,more=more}
 end
 f.windowScale=scaleRow('windowScale','settingsWindowScale',-86);f.miniScale=scaleRow('scale','settingsMiniScale',-124)
 local rows={{'questCompanion','settingsQuest'},{'hideCombat','settingsCombat'},{'autoLoot','settingsLoot'},{'autoSortBags','settingsSort'},{'unifiedBags','settingsBags'},{'autoSellJunk','settingsSell'}}
 for i,r in ipairs(rows)do local key=r[1]
  local b=N:Check(options,self:L(r[2]),13,-38-(i-1)*36,function(on)A:SetOption(key,on)end);b.label:SetWidth(key=='autoSortBags'and 370 or 506);f.checks[key]=b
  N:Hint(b,self:L(r[2]),self:L(r[2]..'Hint'))
 end
 f.sortNow=N:Button(options,self:L('settingsSortNow'),423,-145,133,26,function()
  if A:Combat()then return end
  if GMMPandaDB.unifiedBags==false then SortBags();return end
  local bags=A:OpenBags();if bags then bags:RequestSort(true)end
 end)
 f.restore=N:Button(f,self:L('settingsRestore'),16,-489,200,28,function()A:RestoreWindowPositions()end)
 f.reload=N:Button(f,self:L('reload'),223,-489,190,28,function()if A:Locked()then A:Print(A:L('combat'),true)else ReloadUI()end end)
 f.diagnostics=N:Button(f,self:L('diagnostics'),420,-489,168,28,function()A:RunDiagnostics()end)
 f.note=N:Text(f,self:L('settingsImmediate'),30,-536,540,true);f.note:SetHeight(50)
 function f:Refresh()
  for key,b in pairs(self.checks)do b:SetChecked(key=='autoLoot'and GetCVar('autoLootDefault')=='1'or key~='autoLoot'and GMMPandaDB[key]==true)end
  for code,b in pairs(self.languageButtons)do if code==GMMPandaDB.locale then b:Disable()else b:Enable()end end
  self.windowScale.value:SetText(string.format('%d%%',GMMPandaDB.windowScale*100+.5));self.miniScale.value:SetText(string.format('%d%%',GMMPandaDB.scale*100+.5))
 end
 f:SetScript('OnShow',function()f:Refresh()end);f:Refresh()
end
A:On('CVAR_UPDATE',function()local f=A.frames.Settings;if f and f:IsShown()then f:Refresh()end end)
