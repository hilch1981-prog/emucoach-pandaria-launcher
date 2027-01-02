local A=GMMPanda;local N=A.UI
local COLUMNS,STEP,SIZE=8,42,36
local function active(v)return v==true or v==1 end
local function slotKey(b,s)return b..':'..s end
local function itemID(link)return link and tonumber(link:match('item:(%d+)'))end
local function merchant()return MerchantFrame and MerchantFrame:IsShown()and MerchantFrame.selectedTab~=2 end
local function copy(t)local out={};for k,v in pairs(t or {})do out[k]=v end;return out end
local B={}
function B:Pins()
 GMMPandaDB.bagPins=GMMPandaDB.bagPins or {}
 local who=(GetRealmName()or '')..':'..(UnitGUID('player')or UnitName('player'))
 GMMPandaDB.bagPins[who]=GMMPandaDB.bagPins[who]or {};return GMMPandaDB.bagPins[who]
end
function B:IsPinned(b,s)
 local id=itemID(GetContainerItemLink(b,s));return id~=nil and self:Pins()[slotKey(b,s)]==id
end
function B:Busy()return A:Locked()or GetCursorInfo()or self.job or self.preview or self.sortJob end
function B:TogglePin(b,s)
 if self:Busy()then return end
 local link=GetContainerItemLink(b,s);local _,_,locked=GetContainerItemInfo(b,s)
 if not link or active(locked)then return end
 local key=slotKey(b,s);self:Pins()[key]=not self:IsPinned(b,s)and itemID(link)or nil
 self.selected[key]=nil;self:Refresh()
end
function B:IsQuest(b,s)
 local quest,qid=GetContainerItemQuestInfo(b,s)
 return active(quest)or (tonumber(qid)or 0)>0
end
function B:SetMode(mode)
 if self:Busy()then return end
 self.mode=self.mode~=mode and mode or nil;self.selected={};self:Refresh()
end
function B:Filters(mode)
 GMMPandaDB.bagFilters=GMMPandaDB.bagFilters or {}
 GMMPandaDB.bagFilters[mode]=GMMPandaDB.bagFilters[mode]or {q0=true};return GMMPandaDB.bagFilters[mode]
end
function B:Matches(b,s,mode,filters,selection)
 if self:IsPinned(b,s)then return end
 local link=GetContainerItemLink(b,s);if not link then return end
 local _,count,locked=GetContainerItemInfo(b,s);if active(locked)then return end
 if selection then local v=selection[slotKey(b,s)];if not v or v.link~=link or v.count~=(count or 1)then return end end
 local name,_,quality,_,_,kind,_,_,_,_,price=GetItemInfo(link)
 if not name or quality==nil then return end
 local quest=self:IsQuest(b,s)
 if mode=='sell'and (quest or not price or price<=0)then return end
 if quest then if not filters.quest then return end
 elseif not filters['q'..quality]and not (filters.consumable and kind==select(4,GetAuctionItemClasses()))then return end
 return link,count or 1
end
function B:StopJob(message)
 self.job=nil;self.preview=nil
 if StaticPopup_Hide then StaticPopup_Hide('GMMPANDA_BAG_BULK')end
 if message then A:Print(message)end
 if self:IsShown()then self:Refresh()end
end
function B:StepJob(job)
 if self.job~=job then return end
 if A:Locked()or GetCursorInfo()or (not self:IsShown()and not job.automatic)or (job.automatic and not GMMPandaDB.autoSellJunk)or (job.mode=='sell'and (not merchant()or (InRepairMode and InRepairMode())))then self:StopJob(A:L('bagStopped'));return end
 local now=GetTime()
 if job.pending then
  local v=job.pending;local link=GetContainerItemLink(v.b,v.s);local _,count=GetContainerItemInfo(v.b,v.s)
  if link~=v.link or (count or 1)~=v.count then job.done=job.done+1;job.pending=nil
  elseif now>job.deadline then self:StopJob(A:L('bagStopped'));return end
 end
 if not job.pending then
  local v=job.queue[job.index]
  if not v then self:StopJob(string.format(A:L('bagProcessed'),job.done,job.skipped));return end
  job.index=job.index+1
  local link,count=self:Matches(v.b,v.s,job.mode,job.filters,job.selection)
  if link==v.link and count==v.count then
   -- Selling uses the merchant's cursor-drop path, never an insecure item-use call.
   -- The snapshot and cursor identity are checked immediately before every operation.
   PickupContainerItem(v.b,v.s)
   local kind,id=GetCursorInfo()
   if kind~='item'or id~=itemID(v.link)then if kind then ClearCursor()end;self:StopJob(A:L('bagStopped'));return end
   if job.mode=='sell'then PickupMerchantItem(0)else DeleteCursorItem()end
   if GetCursorInfo()then ClearCursor();self:StopJob(A:L('bagStopped'));return end
   job.pending=v;job.deadline=now+3
  else job.skipped=job.skipped+1 end
 end
 A:After(.15,function()self:StepJob(job)end)
end
function B:QueueBulk(mode)
 if self:Busy()then A:Print(A:L('bagBusy'));return end
 if mode=='sell'and not merchant()then A:Print(A:L('bagNeedMerchant'));return end
 local filters=copy(self:Filters(mode));local selection=self.mode=='select'and copy(self.selected)or nil
 local queue,lines={},{}
 for b=0,4 do for s=1,GetContainerNumSlots(b)do
  local link,count=self:Matches(b,s,mode,filters,selection)
  if link then queue[#queue+1]={b=b,s=s,link=link,count=count};if #lines<8 then lines[#lines+1]=link..' ×'..count end end
 end end
 if #queue==0 then A:Print(A:L('bagNoMatches'));return end
 if #queue>8 then lines[#lines+1]=string.format(A:L('bagMore'),#queue-8)end
 local preview={mode=mode,queue=queue,filters=filters,selection=selection};self.preview=preview
 StaticPopupDialogs.GMMPANDA_BAG_BULK={text=A:L(mode=='sell'and 'bagConfirmSell'or 'bagConfirmDestroy'),button1=A:L(mode=='sell'and 'bagSell'or 'bagDestroy'),button2=A:L('cancel'),timeout=0,whileDead=true,hideOnEscape=true,preferredIndex=3,
  OnAccept=function()
   if self.preview~=preview then return end;self.preview=nil
   if self:Busy()or not self:IsShown()or (mode=='sell'and not merchant())then return end
   preview.index=1;preview.done=0;preview.skipped=0;self.job=preview;self.selected={}
   if self.bulkPanel then self.bulkPanel:Hide()end
   self:Refresh();self:StepJob(preview)
  end,
  OnCancel=function()if self.preview==preview then self.preview=nil;self:Refresh()end end,
  OnHide=function()if self.preview==preview then self.preview=nil;self:Refresh()end end}
 StaticPopup_Show('GMMPANDA_BAG_BULK',#queue,table.concat(lines,'\n'));self:Refresh()
end
function B:BulkPanel(mode)
 if self:Busy()then return end
 local p=self.bulkPanel
 if not p then
  local parent=self.mainWindow and self or UIParent
  p=CreateFrame('Frame',self:GetName()..'Conditions',parent);self.bulkPanel=p;p:SetSize(350,345);p:SetPoint('CENTER',parent,'CENTER');p:SetFrameStrata('DIALOG');p:EnableMouse(true);p:SetClampedToScreen(true);N:Panel(p)
  p.title=N:Text(p,'',15,-16,320);p.checks={}
  local opts={'q0','q1','q2','q3','q4','q5','q6','q7','quest','consumable'}
  for i,key in ipairs(opts)do
   local quality=key:match('^q(%d)$');local label=quality and A:L('quality'..quality)or A:L('bag'..key)
   local b=N:Check(p,label,12+((i-1)%2)*170,-45-math.floor((i-1)/2)*34,function(on)self:Filters(p.mode)[key]=on end)
   b.label:SetWidth(140);if quality then local r,g,blue=GetItemQualityColor(tonumber(quality));b.label:SetTextColor(r,g,blue)end;p.checks[key]=b
  end
  p.hint=N:Text(p,A:L('bagFilterHint'),15,-222,320,true)
  p.run=N:Button(p,A:L('bagPreview'),15,-305,190,26,function()self:QueueBulk(p.mode)end)
  p.close=N:Button(p,A:L('close'),225,-305,110,26,function()p:Hide()end)
  table.insert(UISpecialFrames,p:GetName())
 end
 p.mode=mode;p.title:SetText(A:L(mode=='sell'and 'bagSellConditions'or 'bagDestroyConditions'))
 for key,b in pairs(p.checks)do b:SetChecked(self:Filters(mode)[key]);b:Enable()end
 if mode=='sell'then p.checks.quest:SetChecked(false);p.checks.quest:Disable()end
 p:Show();p:Raise()
end
local function sortBlocked(f)
 if A:Locked()or GetCursorInfo()or f.job or f.preview or f.mode or f.search:GetText()~=''then return true end
 for _,name in ipairs({'LootFrame','TradeFrame','MailFrame','AuctionFrame','MerchantFrame','BankFrame','GuildBankFrame'})do if _G[name]and _G[name]:IsShown()then return true end end
end
function B:StopSort(message)
 self.sortDue=nil
 if not self.sortJob then return end
 self.sortJob=nil;if message then A:Print(message)end
 if self:IsShown()then self:Refresh()end
end
function B:RequestSort(manual)
 self.sortDue=nil
 if not manual and not GMMPandaDB.autoSortBags then return end
 if self.sortJob or not self:IsShown()or sortBlocked(self)then return end
 self.selected={};local job={started=GetTime(),moves=0,manual=manual};self.sortJob=job;self:Refresh()
 A:After(.2,function()self:StepSort(job)end)
end
function B:StepSort(job)
 if self.sortJob~=job then return end
 if not self:IsShown()or sortBlocked(self)or GetTime()-job.started>30 or job.moves>400 then self:StopSort(job.manual and A:L('bagStopped'));return end
 if job.pending then
  local p=job.pending
  if itemID(GetContainerItemLink(p.a.b,p.a.s))==p.b.id and itemID(GetContainerItemLink(p.b.b,p.b.s))==p.a.id then job.pending=nil
  elseif GetTime()>p.deadline then self:StopSort(A:L('bagStopped'));return
  else A:After(.15,function()self:StepSort(job)end);return end
 end
 local groups={};local waiting=false
 for b=0,4 do
  local _,family=GetContainerNumFreeSlots(b);family=family or 0;groups[family]=groups[family]or {}
  for s=1,GetContainerNumSlots(b)do if not self:IsPinned(b,s)then
   local link=GetContainerItemLink(b,s);local id=itemID(link);local _,_,locked=GetContainerItemInfo(b,s);local key='\255'
   if active(locked)then waiting=true end
   if id then
    local name,_,_,_,_,class,subclass=GetItemInfo(link)
    if not name or not class or not subclass then waiting=true else key=class..'\031'..subclass..'\031'..name..'\031'..string.format('%010d',id)end
   end
   groups[family][#groups[family]+1]={b=b,s=s,id=id,key=key}
  end end
 end
 if waiting then A:After(.2,function()self:StepSort(job)end);return end
 for _,group in pairs(groups)do for i,a in ipairs(group)do
  local best=i;for j=i+1,#group do if group[j].key<group[best].key then best=j end end
  if best~=i then
   local b=group[best];if not a.id then a,b=b,a end
   PickupContainerItem(a.b,a.s);local kind,id=GetCursorInfo()
   if kind~='item'or id~=a.id then if kind then ClearCursor()end;self:StopSort(A:L('bagStopped'));return end
   PickupContainerItem(b.b,b.s);if GetCursorInfo()then PickupContainerItem(a.b,a.s)end
   if GetCursorInfo()then ClearCursor();self:StopSort(A:L('bagStopped'));return end
   job.moves=job.moves+1;job.pending={a=a,b=b,deadline=GetTime()+3};A:After(.15,function()self:StepSort(job)end);return
  end
 end end
 self:StopSort(job.manual and A:L('bagSorted'))
end
-- Keep native container buttons under their original parent. Only one of
-- the two layouts is visible and receives inventory updates at a time.
function A:BagView()
 local panel=self.frames.BagPanel
 if panel and panel:IsShown()then return panel end
 return self.frames.Bags
end
function A:OpenBags()
 for key in pairs(self.mainWindows)do
  local owner=self.frames[key]
  if owner and owner:IsShown()then
   if key~='BagPanel'then
    self:Show('BagPanel')
    self.frames.BagPanel.returnTo=key
   end
   return self.frames.BagPanel
  end
 end
 self:Show('Bags')
 return self.frames.Bags
end
local function closeBags(f)
 if f.returnTo then A:Show(f.returnTo)else f:Hide()end
end
function A:ToggleBags(fromMenu)
 if self:Combat()then self:Print(self:L('combat'),true);return end
 -- The explicit sidebar shortcut does not change bag key or vendor preferences.
 if not fromMenu and GMMPandaDB.unifiedBags==false then ToggleAllBags();return end
 local f=self:BagView()
 if f and f:IsShown()then closeBags(f)else self:OpenBags()end
end
local function sortClick(f,mouse)
 if mouse=='RightButton'then A:SetOption('autoSortBags',not GMMPandaDB.autoSortBags);A:Print(A:L(GMMPandaDB.autoSortBags and 'bagAutoOn'or 'bagAutoOff'));return end
 f:RequestSort(true)
end
local function compactControls(f)
 f.title:SetWidth(108)
 f.visibleRows=math.max(3,math.min(12,tonumber(GMMPandaDB.bagRows)or 3))
 if not GMMPandaDB.points.Bags then f:ClearAllPoints();f:SetPoint('TOPRIGHT',UIParent,'TOPRIGHT',-8,-65)end
 f:SetScript('OnDragStart',function(s)if not A:Combat()and not GMMPandaDB.bagLocked then s:StartMoving()end end)
 f.viewport:SetPoint('TOPLEFT',14,-46);f.viewport:SetWidth(COLUMNS*STEP)
 f.select=N:Button(f,A:L('bagSelect'),128,-10,45,22,function()f:SetMode('select')end)
 f.grow=N:Button(f,'▼',180,-10,22,22,function()f:ChangeRows(1)end)
 f.shrink=N:Button(f,'▲',206,-10,22,22,function()f:ChangeRows(-1)end)
 N:Hint(f.grow,A:L('bagGrow'),A:L('bagResizeHint'));N:Hint(f.shrink,A:L('bagShrink'),A:L('bagResizeHint'))
 local function tool(key,texture,x,fn)
  local b=CreateFrame('Button',nil,f);b:SetSize(24,24);b:SetPoint('TOPLEFT',x,-8);b:SetNormalTexture(texture);b:SetHighlightTexture('Interface\\Buttons\\ButtonHilight-Square','ADD')
  b:SetScript('OnClick',fn);local label=N:Text(b,A:L(key),0,-17,28,true);label:SetJustifyH('CENTER');label:SetTextColor(1,.85,.2);return b
 end
 f.destroy=tool('bagDestroy','Interface\\Icons\\INV_Misc_Bone_01',236,function()f:BulkPanel('destroy')end)
 f.sort=tool('bagSort','Interface\\Icons\\INV_Misc_Bag_08',267,function(_,mouse)sortClick(f,mouse)end)
 f.sell=tool('bagSell','Interface\\Icons\\INV_Misc_Bag_10_Blue',298,function()f:BulkPanel('sell')end)
 f.lock=CreateFrame('Button',nil,f);f.lock:SetSize(22,22);f.lock:SetPoint('TOPRIGHT',-34,-10)
 function f:RefreshLock()self.lock:SetNormalTexture(GMMPandaDB.bagLocked and 'Interface\\Buttons\\LockButton-Locked-Up'or 'Interface\\Buttons\\LockButton-Unlocked-Up')end
 f.lock:RegisterForDrag('LeftButton');f.lock:SetScript('OnMouseDown',function(s)s.dragged=false end)
 f.lock:SetScript('OnDragStart',function(s)if not A:Combat()and not GMMPandaDB.bagLocked then s.dragged=true;f:StartMoving()end end)
 f.lock:SetScript('OnDragStop',function()f:StopMovingOrSizing();A:SavePoint(f,'Bags')end)
 f.lock:SetScript('OnClick',function(s)if s.dragged then s.dragged=false;return end;if not A:Combat()then GMMPandaDB.bagLocked=not GMMPandaDB.bagLocked;f:RefreshLock()end end)
 f:RefreshLock();N:Hint(f.lock,A:L('lockWindow'))
 f.up=N:Button(f,'▲',354,-46,22,23,function()f:Scroll(1)end)
 f.down=N:Button(f,'▼',0,0,22,23,function()f:Scroll(-1)end);f.down:ClearAllPoints();f.down:SetPoint('BOTTOMRIGHT',-8,130)
 f.searchLabel=N:Text(f,A:L('search'),0,0,34,true);f.searchLabel:ClearAllPoints();f.searchLabel:SetPoint('BOTTOMLEFT',14,102)
 f.search=N:Edit(f,0,0,204);f.search:ClearAllPoints();f.search:SetPoint('BOTTOMLEFT',52,93)
 f.pin=N:Button(f,A:L('bagPin'),0,0,94,24,function()f:SetMode('pin')end)
 f.pin:ClearAllPoints();f.pin:SetPoint('BOTTOMRIGHT',-14,93)
 f.status=N:Text(f,'',0,0,354,true);f.status:ClearAllPoints();f.status:SetPoint('BOTTOMLEFT',14,74)
 f.money=N:Text(f,'',0,0,354,true);f.money:ClearAllPoints();f.money:SetPoint('BOTTOMLEFT',14,55)
 f.bagLabel=N:Text(f,A:L('equippedBags'),0,0,150,true);f.bagLabel:ClearAllPoints();f.bagLabel:SetPoint('BOTTOMLEFT',14,23)
 f.empty=N:Text(f,A:L('empty'),12,-62,310,true);f.empty:Hide()
end
local function panelControls(f)
 N:Menu(f)
 f.title:SetWidth(110)
 f.searchLabel=N:Text(f,A:L('search'),137,-19,48,true)
 f.search=N:Edit(f,185,-12,254)
 f.clear=N:Button(f,A:L('clear'),447,-12,78,25,function()f.search:SetText('');f.search:ClearFocus()end)
 local function action(index,key,fn)
  return N:Button(f,A:L(key),16+index*116,-47,108,28,fn)
 end
 f.select=action(0,'bagSelect',function()f:SetMode('select')end)
 f.pin=action(1,'bagPin',function()f:SetMode('pin')end)
 f.sort=action(2,'bagSort',function(_,mouse)sortClick(f,mouse)end)
 f.sell=action(3,'bagSell',function()f:BulkPanel('sell')end)
 f.destroy=action(4,'bagDestroy',function()f:BulkPanel('destroy')end)
 f.columns=10;f.visibleRows=8;f.capacity=f.columns*f.visibleRows
 f.viewport:SetPoint('TOPLEFT',16,-86);f.viewport:SetSize(N.mainWidth-32,432);N:Panel(f.viewport,true)
 f.up=N:Button(f.viewport,'▲',539,-13,23,25,function()f:Scroll(1)end)
 f.down=N:Button(f.viewport,'▼',539,-394,23,25,function()f:Scroll(-1)end)
 f.empty=N:Text(f.viewport,A:L('empty'),20,-24,510,true);f.empty:Hide()
 f.status=N:Text(f,'',22,-534,330,true)
 f.money=N:Text(f,'',356,-534,222,true);f.money:SetJustifyH('RIGHT')
 f.bagLabel=N:Text(f,A:L('equippedBags'),22,-572,250)
end
local function buildInventory(f)
 f.slots={};f.offset=0;f.columns=COLUMNS;f.selected={}
 for key,fn in pairs(B)do f[key]=fn end
 f.viewport=CreateFrame('Frame',nil,f)
 f.viewport:EnableMouseWheel(true);f.viewport:SetScript('OnMouseWheel',function(_,d)f:Scroll(d)end)
 if f.mainWindow then panelControls(f)else compactControls(f)end
 f.sort:RegisterForClicks('LeftButtonUp','RightButtonUp')
 N:Hint(f.select,A:L('bagSelect'),A:L('bagSelectHint'))
 N:Hint(f.destroy,A:L('bagDestroyConditions'),A:L('bagPreview'));N:Hint(f.sell,A:L('bagSellConditions'),A:L('bagNeedMerchant'));N:Hint(f.sort,A:L('sort'),A:L('bagSortHint'))
 N:Hint(f.pin,A:L('bagPin'),A:L('bagPinHint'));N:Hint(f.search,A:L('search'),A:L('bagSearchHint'))
 f.bagButtons={}
 for bag=1,4 do
  local size=f.mainWindow and 38 or 30
  local b=CreateFrame('Button',nil,f);b:SetPoint('BOTTOMRIGHT',f.mainWindow and -26-(4-bag)*52 or -18-(4-bag)*40,f.mainWindow and 17 or 12);b:SetSize(size,size);N:Panel(b,true)
  local inv,empty=GetInventorySlotInfo('Bag'..(bag-1)..'Slot');b.inv=inv or ContainerIDToInventoryID(bag);b.bag=bag
  b.emptyTexture=empty or 'Interface\\PaperDoll\\UI-PaperDoll-Slot-Bag'
  b.icon=N:Icon(b,b.emptyTexture,2,-2,size-4)
  b.number=N:Text(b,tostring(bag),0,1,12,true);b.number:SetTextColor(.4,1,1)
  b.count=N:Text(b,'',size-22,11-size,22,true);b.count:SetJustifyH('RIGHT')
  b:RegisterForClicks('LeftButtonUp','RightButtonUp');b:RegisterForDrag('LeftButton')
  local function drop()if not A:Locked()and CursorHasItem()then PutItemInBag(b.inv)end end
  b:SetScript('OnClick',function()if A:Locked()then return end;if CursorHasItem()then drop()elseif ToggleBag then ToggleBag(bag)end end)
  b:SetScript('OnDragStart',function()if not A:Locked()then PickupBagFromSlot(b.inv)end end);b:SetScript('OnReceiveDrag',drop)
  b:SetScript('OnEnter',function(s)
   GameTooltip:SetOwner(s,'ANCHOR_LEFT')
   if not GameTooltip:SetInventoryItem('player',s.inv)then GameTooltip:SetText(A:L('emptyBagSlot')..' '..bag,1,.82,0)end
   local total=GetContainerNumSlots(bag)or 0
   if total>0 then GameTooltip:AddLine(A:L('free')..' '..(GetContainerNumFreeSlots(bag)or 0)..' / '..total,1,1,1)end
   GameTooltip:AddLine(A:L('bagEquipHint'),.3,1,.3,true);GameTooltip:AddLine(A:L('bagClickHint'),.7,.7,.7,true);GameTooltip:Show()
  end)
  b:SetScript('OnLeave',function()GameTooltip:Hide()end);f.bagButtons[bag]=b
 end
 function f:MakeSlot(i)
  local size,step=self.mainWindow and 44 or SIZE,self.mainWindow and 52 or STEP
  local x,y=self.mainWindow and 16 or 0,self.mainWindow and 12 or 0
  local holder=CreateFrame('Frame',nil,self.viewport);holder:SetSize(size,size)
  holder:SetPoint('TOPLEFT',x+((i-1)%self.columns)*step,-y-math.floor((i-1)/self.columns)*step)
  -- Inherited Blizzard XML is the secure entry point. Do not wrap OnClick or drag
  -- handlers: that taints potion/food use and loses merchant/bank click behavior.
  local b=CreateFrame('Button',(self.mainWindow and 'GMMPandaBagPanelItem'or 'GMMPandaBagItem')..i,holder,'ContainerFrameItemButtonTemplate')
  b.holder=holder;b:SetSize(size,size);b:ClearAllPoints();b:SetPoint('TOPLEFT',0,0);N:Panel(b,true)
  b:SetNormalTexture('Interface\\Buttons\\UI-Quickslot2');b:SetPushedTexture('Interface\\Buttons\\UI-Quickslot-Depress');b:SetHighlightTexture('Interface\\Buttons\\ButtonHilight-Square','ADD')
  for _,key in ipairs({'ExtendedSlot','ExtendedOverlay','ExtendedOverlay2','NewItemTexture','BattlepayItemTexture','flash','UpgradeIcon','JunkIcon','BagStaticTop','BagStaticBottom'})do if b[key]then b[key]:Hide()end end
  b.icon=b.icon or _G[b:GetName()..'IconTexture'];b.cd=_G[b:GetName()..'Cooldown']
  b.overlay=CreateFrame('Frame',nil,b);b.overlay:SetAllPoints(b);b.overlay:SetFrameLevel(b:GetFrameLevel()+3)
  b.countText=_G[b:GetName()..'Count']or b.Count
  b.bagNumber=N:Text(b.overlay,'',0,12-size,10,true);b.bagNumber:SetTextColor(.4,1,1)
  b.itemLevel=N:Text(b.overlay,'',0,1,size,true);b.itemLevel:SetJustifyH('CENTER');b.itemLevel:SetTextColor(1,.85,.1)
  b.questMark=N:Icon(b.overlay,'Interface\\GossipFrame\\AvailableQuestIcon',0,-8,20);b.questMark:Hide()
  b.glow=b.overlay:CreateTexture(nil,'OVERLAY');b.glow:SetTexture('Interface\\Buttons\\UI-ActionButton-Border');b.glow:SetBlendMode('ADD');b.glow:SetVertexColor(.1,.5,1);b.glow:SetSize(size*1.6,size*1.6);b.glow:SetPoint('CENTER');b.glow:Hide()
  local function tip(s)
   if b.bag==nil then return end
   GameTooltip:SetOwner(s,'ANCHOR_LEFT');GameTooltip:SetBagItem(b.bag,b.slot)
   if f:IsPinned(b.bag,b.slot)then GameTooltip:AddLine(A:L('bagPinned'),.3,.7,1,true)end
   if f.mode then GameTooltip:AddLine(A:L(f.mode=='pin'and 'bagPinHint'or 'bagSelectHint'),.3,1,.5,true)end
   GameTooltip:Show()
  end
  b:SetScript('OnEnter',tip)
  b:SetScript('OnLeave',function()GameTooltip:Hide()end)
  b:EnableMouseWheel(true);b:SetScript('OnMouseWheel',function(_,d)f:Scroll(d)end)
  b.guard=CreateFrame('Button',nil,b);b.guard:SetAllPoints(b);b.guard:SetFrameLevel(b:GetFrameLevel()+6);b.guard:RegisterForClicks('LeftButtonUp','RightButtonUp');b.guard:RegisterForDrag('LeftButton')
  b.check=N:Icon(b.guard,'Interface\\Buttons\\UI-CheckBox-Check',1,-1,size-2);b.check:Hide()
  b.guard:SetScript('OnClick',function(_,mouse)
   if b.bag==nil or A:Locked()or f.job or f.preview or f.sortJob then return end
   if f.mode=='pin'then f:TogglePin(b.bag,b.slot)
   elseif f:IsPinned(b.bag,b.slot)then A:Print(A:L('bagPinned'))
   elseif f.mode=='select'then
    local link=GetContainerItemLink(b.bag,b.slot);local _,count,locked=GetContainerItemInfo(b.bag,b.slot);local key=slotKey(b.bag,b.slot)
    if link and not active(locked)then f.selected[key]=not f.selected[key]and {link=link,count=count or 1}or nil;f:Refresh()end
   elseif mouse=='RightButton'then A:Print(A:L('bagQuestProtected'))end
  end)
  b.guard:SetScript('OnEnter',tip);b.guard:SetScript('OnLeave',function()GameTooltip:Hide()end)
  b.guard:EnableMouseWheel(true);b.guard:SetScript('OnMouseWheel',function(_,d)f:Scroll(d)end)
  -- A transparent native left-click-only sibling protects quest sales while
  -- retaining pickup, links and native dragging at a merchant.
  b.questGuard=CreateFrame('Button',b:GetName()..'QuestGuard',holder,'ContainerFrameItemButtonTemplate')
  b.questGuard:SetAllPoints(b);b.questGuard:SetAlpha(0);b.questGuard:SetFrameLevel(b:GetFrameLevel()+4);b.questGuard:RegisterForClicks('LeftButtonUp');b.questGuard:Hide()
  b.questGuard:HookScript('OnMouseDown',function(_,mouse)if mouse=='RightButton'then A:Print(A:L('bagQuestProtected'))end end)
  b.questGuard:EnableMouseWheel(true);b.questGuard:SetScript('OnMouseWheel',function(_,d)f:Scroll(d)end)
  self.slots[i]=b;return b
 end
 function f:RefreshMoney()
  self.money:SetText(A:L('money')..': '..GetCoinTextureString(GetMoney()))
 end
 local function cooldown(b)
  local start,duration,enable=GetContainerItemCooldown(b.bag,b.slot)
  CooldownFrame_SetTimer(b.cd,start or 0,duration or 0,enable or 0)
 end
 function f:RefreshCooldowns()
  for _,b in ipairs(self.slots)do if b.bag~=nil and b.hasItem then cooldown(b)end end
 end
 function f:RefreshVisuals()
  local pins=self:Pins()
  local atMerchant=merchant()
  for _,b in ipairs(self.slots)do
   if b.bag~=nil then
    local texture,count,locked,quality,readable=GetContainerItemInfo(b.bag,b.slot)
    b.hasItem=texture~=nil;b.count=count;b.readable=readable
    SetItemButtonTexture(b,texture);SetItemButtonCount(b,count or 0);SetItemButtonDesaturated(b,active(locked));b.bagNumber:SetText(texture and tostring(b.bag)or '')
    local link=texture and GetContainerItemLink(b.bag,b.slot)
    local level=link and ((GetDetailedItemLevelInfo and GetDetailedItemLevelInfo(link))or select(4,GetItemInfo(link)))
    if link and not level then self.waitingInfo=true end
    b.itemLevel:SetText(level and tostring(level)or '')
    if texture and quality and quality>1 then local r,g,blue=GetItemQualityColor(quality);b:SetBackdropBorderColor(r,g,blue,1)else b:SetBackdropBorderColor(.7,.63,.42,1)end
    cooldown(b)
    local key=b.slotKey
    local pinned=pins[key] and pins[key]==itemID(link);local quest=texture and self:IsQuest(b.bag,b.slot)
    if pinned then b.glow:Show()else b.glow:Hide()end
    if quest then b.questMark:Show()else b.questMark:Hide()end
    local selected=self.selected[key]
    if selected and (selected.link~=link or selected.count~=(count or 1))then self.selected[key]=nil;selected=nil end
    if self.mode=='pin'and pinned or self.mode=='select'and selected then b.check:Show()else b.check:Hide()end
    if pinned or self.mode or self.job or self.preview or self.sortJob then b.guard:Show();b.questGuard:Hide()
    else b.guard:Hide();if quest and atMerchant then b.questGuard:Show()else b.questGuard:Hide()end end
    b.questGuard.hasItem=b.hasItem;b.questGuard.count=count;b.questGuard.readable=readable
   end
  end
  for _,b in ipairs(self.bagButtons)do
   local texture=GetInventoryItemTexture('player',b.inv);b.icon:SetTexture(texture or b.emptyTexture)
   b.count:SetText(texture and tostring(GetContainerNumSlots(b.bag)or 0)or '')
   b.icon:SetDesaturated(IsInventoryItemLocked and active(IsInventoryItemLocked(b.inv))or false)
  end
  self:RefreshMoney()
  self.select:SetText(A:L(self.mode=='select'and 'bagSelecting'or 'bagSelect'));self.pin:SetText(A:L(self.mode=='pin'and 'bagPinning'or 'bagPin'))
 end
 function f:Layout()
  if self.mainWindow then return end
  local width,height=UIParent:GetWidth(),UIParent:GetHeight()
  if self.layoutRows==self.visibleRows and self.layoutW==width and self.layoutH==height then return end
  local maximum=math.max(3,math.min(12,math.floor((UIParent:GetHeight()-204)/STEP)))
  self.visibleRows=math.max(3,math.min(maximum,self.visibleRows));self.capacity=self.visibleRows*COLUMNS
  self.layoutRows,self.layoutW,self.layoutH=self.visibleRows,width,height
  self.viewport:SetHeight(self.visibleRows*STEP);self:SetHeight(self.visibleRows*STEP+176)
  self.fitHeight=self:GetHeight();N:FitFrame(self)
  if self.visibleRows>3 then self.shrink:Enable()else self.shrink:Disable()end
  if self.visibleRows<maximum then self.grow:Enable()else self.grow:Disable()end
 end
 function f:ChangeRows(delta)
  if self.mainWindow or A:Combat()then return end
  self.visibleRows=self.visibleRows+delta;self:Layout();GMMPandaDB.bagRows=self.visibleRows;self:Refresh()
 end
 function f:Scroll(delta)
  if A:Combat()then return end
  local offset=math.max(0,math.min(self.maxOffset or 0,self.offset-delta))
  if offset~=self.offset then self.offset=offset;self:Refresh()end
 end
 function f:Refresh()
  if A:Combat()then self.dirty=true;self:RefreshVisuals();return end
  self.dirty=false;self.waitingInfo=false;self:Layout()
  local rows=self.rows or {};self.rows=rows
  local n,free,total=0,0,0;local query=A:Trim(self.search:GetText()):lower()
  for bag=0,4 do
   local slots=GetContainerNumSlots(bag)or 0;local unused=GetContainerNumFreeSlots(bag)or 0
   free=free+math.max(0,unused);total=total+slots
   for slot=1,slots do
    local match=query==''
    if not match then
     local link=GetContainerItemLink(bag,slot);local name=link and GetItemInfo(link)
     if link and not name then self.waitingInfo=true end
     match=name and name:lower():find(query,1,true)
    end
    if match then n=n+1;rows[n]=bag*256+slot end
   end
  end
  self.maxOffset=math.max(0,math.ceil(n/self.columns)-self.visibleRows);self.offset=math.min(self.offset,self.maxOffset)
  for i=#self.slots+1,math.min(n,self.capacity)do self:MakeSlot(i)end
  for i,b in ipairs(self.slots)do
   local index=self.offset*self.columns+i
   local r=i<=self.capacity and index<=n and rows[index] or nil
   if r~=b.location or not b.initialized then
    b.initialized=true;b.location=r
    if StackSplitFrame and (StackSplitFrame.owner==b or StackSplitFrame.owner==b.questGuard)then StackSplitFrame:Hide()end
    if r then
     b.bag,b.slot=math.floor(r/256),r%256;b.slotKey=slotKey(b.bag,b.slot)
     b.holder:SetID(b.bag);b:SetID(b.slot);b.questGuard:SetID(b.slot);b:Show();b.holder:Show()
    else b.bag,b.slot,b.slotKey=nil,nil,nil;b.holder:Hide();b:Hide();b.guard:Hide();b.questGuard:Hide()end
   end
  end
  local suffix=query~=''and (', '..A:L('search')..' '..n)or (', '..A:L('bagWheel'))
  self.status:SetText(A:L('free')..' '..free..' / '..total..suffix)
  if n==0 then self.empty:Show()else self.empty:Hide()end
  if self.offset>0 then self.up:Enable()else self.up:Disable()end
  if self.offset<self.maxOffset then self.down:Enable()else self.down:Disable()end
  self:RefreshVisuals()
  if self.mode=='select'then local n=0;for _ in pairs(self.selected)do n=n+1 end;self.status:SetText(A:L('free')..' '..free..' / '..total..', '..string.format(A:L('bagSelected'),n))end
 end
 f.search:SetScript('OnTextChanged',function()f.offset=0;f:Refresh()end)
 f.search:SetScript('OnEscapePressed',function(s)s:SetText('');s:ClearFocus()end)
 f.search:SetScript('OnEnterPressed',function(s)s:ClearFocus()end)
 f:HookScript('OnHide',function()
  f.search:ClearFocus();GameTooltip:Hide();f:StopMovingOrSizing();f:StopJob();f:StopSort()
  f.mode=nil;f.selected={};f.openedByBank=nil;f.returnTo=nil
  if f.bulkPanel then f.bulkPanel:Hide()end
 end)
 f:SetScript('OnShow',function()f:Refresh()end);f:Refresh()
end
function A:CreateBags()
 buildInventory(N:Frame('Bags',self:L('bags'),384,302))
end
function A:CreateBagPanel()
 buildInventory(N:Frame('BagPanel',self:L('bags')))
end
-- Coalesce bursts without scanning the inventory on a money or cooldown tick.
local full,balances,cooldowns
local function flushBags()
 local f=A:BagView()
 local all,money,cd=full,balances,cooldowns
 full,balances,cooldowns=nil,nil,nil
 if not f or not f:IsShown()then return end
 if all then f:Refresh();return end
 if money then f:RefreshMoney()end
 if cd then f:RefreshCooldowns()end
end
local function bagsChanged(kind)
 local f=A:BagView()
 if not f or not f:IsShown() or full then return end
 if not balances and not cooldowns then A:After(.08,flushBags)end
 if kind=='money'then balances=true elseif kind=='cd'then cooldowns=true else full=true end
end
for _,ev in ipairs({'BAG_UPDATE_DELAYED','ITEM_LOCK_CHANGED','PLAYER_EQUIPMENT_CHANGED','MERCHANT_SHOW','MERCHANT_CLOSED','DISPLAY_SIZE_CHANGED','UI_SCALE_CHANGED'})do A:On(ev,bagsChanged)end
A:On('PLAYER_MONEY',function()bagsChanged('money')end)
A:On('BAG_UPDATE_COOLDOWN',function()bagsChanged('cd')end)
A:On('GET_ITEM_INFO_RECEIVED',function()
 local f=A:BagView();if f and f.waitingInfo then bagsChanged()end
end)
local function sortWhenIdle(f)
 f.sortQueued=nil
 if not f.sortDue or not f:IsShown()or not GMMPandaDB.autoSortBags then return end
 local remaining=f.sortDue-GetTime()
 if remaining>0 then f.sortQueued=true;A:After(remaining,function()sortWhenIdle(f)end)
 else f:RequestSort(false)end
end
A:On('BAG_UPDATE_DELAYED',function()
 if not GMMPandaDB or not GMMPandaDB.autoSortBags then return end
 local f=A:BagView()
 if not f or not f:IsShown()or f.sortJob or f.job or f.preview or f.mode then return end
 f.sortDue=GetTime()+.7
 if not f.sortQueued then f.sortQueued=true;A:After(.7,function()sortWhenIdle(f)end)end
end)
A:On('PLAYER_REGEN_DISABLED',function()
 local f=A:BagView()
 if f then if f.job or f.preview then f:StopJob()end;f:StopSort()end
end)
A:On('MERCHANT_CLOSED',function()local f=A:BagView();if f and (f.preview or f.job)and (f.preview or f.job).mode=='sell'then f:StopJob(A:L('bagStopped'))end end)
-- Keep Blizzard's global bag functions unmodified; override only the user's
-- backpack/all-bags keys, with lower priority than explicit minibar bindings.
local bagBindings=CreateFrame('Frame');local bindingUpdate=false
local bagToggle=CreateFrame('Button','GMMPandaBagToggle',UIParent)
bagToggle:SetSize(1,1);bagToggle:SetPoint('TOPLEFT');bagToggle:SetAlpha(0);bagToggle:EnableMouse(false);bagToggle:RegisterForClicks('AnyUp')
bagToggle:SetScript('OnClick',function()A:ToggleBags()end)
function A:UpdateBagBindings()
 if self:Locked()or bindingUpdate then return end;bindingUpdate=true
 ClearOverrideBindings(bagBindings)
 if GMMPandaDB.unifiedBags~=false then
  for _,action in ipairs({'OPENALLBAGS','TOGGLEBACKPACK'})do
   for _,key in ipairs({GetBindingKey(action)})do SetOverrideBindingClick(bagBindings,false,key,bagToggle:GetName(),'LeftButton')end
  end
 end
 bindingUpdate=false
end
for _,ev in ipairs({'PLAYER_LOGIN','UPDATE_BINDINGS','PLAYER_REGEN_ENABLED'})do A:On(ev,function()A:UpdateBagBindings()end)end
local menuBankUntil
function A:ToggleMenuBank()
 if BankFrame and BankFrame:IsShown()then HideUIPanel(BankFrame);return end
 if self:Send('.bank')then menuBankUntil=GetTime()+3 end
end
local function showInventoryWithService(menuBank)
 A:After(.1,function()
  if GMMPandaDB.unifiedBags==false or A:Combat()or not ((MerchantFrame and MerchantFrame:IsShown())or (BankFrame and BankFrame:IsShown()))then return end
  local bags=A:BagView()
  local temporary=menuBank and BankFrame:IsShown()and not (bags and bags:IsShown())
  bags=A:OpenBags()
  if temporary then bags.openedByBank=true end
  for i=1,(NUM_CONTAINER_FRAMES or 13)do
   local frame=_G['ContainerFrame'..i];local bag=frame and frame:GetID()
   if frame and frame:IsShown()and bag>=0 and bag<=4 then frame:Hide()end
  end
 end)
end
A:On('MERCHANT_SHOW',function()showInventoryWithService(false)end)
A:On('BANKFRAME_OPENED',function()
 showInventoryWithService(menuBankUntil and GetTime()<=menuBankUntil)
 menuBankUntil=nil
end)
A:On('BANKFRAME_CLOSED',function()
 local bags=A:BagView()
 if bags and bags.openedByBank then bags.openedByBank=nil;closeBags(bags)end
end)
-- Automatic sales always use gray-only eligibility, never the manual sale filter.
-- Wait briefly for uncached items and slot unlocks; never retry a dispatched sale.
local autoSellGeneration=0
function A:StopAutoSell()
 autoSellGeneration=autoSellGeneration+1
 local f=self:BagView()
 if f and f.job and f.job.automatic then f:StopJob()end
end
function B:TryAutoSell(generation,deadline)
 if generation~=autoSellGeneration or self~=A:BagView()or not GMMPandaDB.autoSellJunk or not merchant()or A:Locked()then return end
 if self:Busy()or self.mode or (InRepairMode and InRepairMode())then return end
 local queue,waiting={},false;local filters={q0=true}
 for b=0,4 do for s=1,GetContainerNumSlots(b)do
  local link=GetContainerItemLink(b,s)
  if link and not self:IsPinned(b,s)then
   local _,_,locked=GetContainerItemInfo(b,s)
   if not GetItemInfo(link)or active(locked)then waiting=true end
   local item,count=self:Matches(b,s,'sell',filters)
   if item then queue[#queue+1]={b=b,s=s,link=item,count=count}end
  end
 end end
 if waiting and GetTime()<deadline then A:After(.25,function()self:TryAutoSell(generation,deadline)end);return end
 if #queue==0 then return end
 local job={mode='sell',automatic=true,queue=queue,filters=filters,index=1,done=0,skipped=0};self.job=job;self:StepJob(job)
end
A:On('MERCHANT_SHOW',function()
 if not GMMPandaDB.autoSellJunk or A:Locked()then return end
 autoSellGeneration=autoSellGeneration+1
 local generation=autoSellGeneration
 A:After(.3,function()
  if generation~=autoSellGeneration or not merchant()or A:Locked()then return end
  local f=A:BagView()
  if not f then A:CreateBags();f=A.frames.Bags;f:Hide()end
  f:TryAutoSell(generation,GetTime()+10)
 end)
end)
A:On('MERCHANT_CLOSED',function()A:StopAutoSell()end)

