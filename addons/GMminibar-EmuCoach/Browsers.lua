local A=GMMPanda;local N=A.UI
local SUB={[2]={[0]={'Axe','도끼'},{'Two-Hand Axe','양손 도끼'},{'Bow','활'},{'Gun','총'},{'Mace','둔기'},{'Two-Hand Mace','양손 둔기'},{'Polearm','장창'},{'Sword','도검'},{'Two-Hand Sword','양손 도검'},[10]={'Staff','지팡이'},[13]={'Fist Weapon','장착 무기'},[14]={'Miscellaneous','기타'},[15]={'Dagger','단검'},[16]={'Thrown','투척 무기'},[18]={'Crossbow','석궁'},[19]={'Wand','마법봉'},[20]={'Fishing Pole','낚싯대'}},
 [4]={[0]={'Miscellaneous','기타'},{'Cloth','천'},{'Leather','가죽'},{'Mail','사슬'},{'Plate','판금'},{'Cosmetic','장식용'},{'Shield','방패'},[7]={'Libram','성서'},[8]={'Idol','우상'},[9]={'Totem','토템'},[10]={'Sigil','인장'},[11]={'Relic','유물'}},
 [0]={[0]={'Consumable','소비용품'},{'Potion','물약'},{'Elixir','비약'},{'Flask','영약'},{'Scroll','두루마리'},{'Food & Drink','음식과 음료'},{'Item Enhancement','아이템 강화'},{'Bandage','붕대'},{'Other','기타'}},
 [7]={[0]={'Trade Goods','직업용품'},{'Parts','부품'},{'Explosives','폭발물'},{'Devices','장치'},{'Jewelcrafting','보석세공'},{'Cloth','옷감'},{'Leather','가죽'},{'Metal & Stone','광물'},{'Cooking','요리'},{'Herb','약초'},{'Elemental','원소'},{'Other','기타'},{'Enchanting','마법부여'},{'Materials','재료'},{'Item Enchantment','아이템 마법부여'}},
 [9]={[0]={'Book','책'},{'Leatherworking','가죽세공'},{'Tailoring','재봉술'},{'Engineering','기계공학'},{'Blacksmithing','대장기술'},{'Cooking','요리'},{'Alchemy','연금술'},{'First Aid','응급치료'},{'Enchanting','마법부여'},{'Fishing','낚시'},{'Jewelcrafting','보석세공'},{'Inscription','주문각인'}},
 [1]={[0]={'Bag','가방'},{'Soul Bag','영혼의 가방'},{'Herb Bag','약초 가방'},{'Enchanting Bag','마법부여 가방'},{'Engineering Bag','기계공학 가방'},{'Gem Bag','보석 가방'},{'Mining Bag','채광 가방'},{'Leatherworking Bag','가죽세공 가방'},{'Inscription Bag','주문각인 가방'},{'Tackle Box','낚시 상자'},{'Cooking Bag','요리 가방'}}}
function A.ItemSubClass(class,sub)local v=SUB[class]and SUB[class][sub];return v and A:DataName({name=v[1],ko=v[2]})end
function A:DataName(row)
 local lang=(GMMPandaDB.locale=='auto' and GetLocale()) or GMMPandaDB.locale
 return lang=='koKR' and row.ko and row.ko~='' and row.ko or row.name or ''
end
function A:SpellName(r)local client=GetSpellInfo(r.id);return (GMMPandaDB.locale=='auto'or GMMPandaDB.locale==GetLocale())and client or self:DataName(r)end
-- Numeric references keep the complete result set small; only visible rows are decoded.
local BASE=16777216
function A:CatalogRow(kind,ref)
 if type(ref)=='table'then return ref end
 local ci=math.floor(ref/BASE);local pos=ref%BASE;local chunk=self.data[kind][ci]
 local line=chunk:sub(pos,(chunk:find('\n',pos,true)or (#chunk+1))-1)
 local f={strsplit('\t',line)};local r={id=tonumber(f[1]),name=f[2],ko=f[3],level=tonumber(f[4])or 0}
 if kind=='spells'then
  r.class=(self.data.playerSpellClasses or {})[r.id]or 0;r.icon=nil;r.rank=f[7]or ''
 else
  r.itemlevel=tonumber(f[5])or 0;r.quality=tonumber(f[6])or 0;r.class=tonumber(f[7]);r.subclass=tonumber(f[8]);r.icon=GetItemIcon(r.id);r.mask=tonumber(f[10]);r.bagSlots=tonumber(f[11])
 end
 return r
end
-- Filter compact records without building result tables or asking the game
-- for icons. CatalogRow is only needed for visible rows and non-ref clients.
function A:SearchCatalog(kind,query,options,callback)
 local items=kind=='items'
 if not self:RequireData(items and 'Items'or 'Spells')then callback({},0);return end
 local chunks=self.data[kind];query=self:Trim(query):lower();options=options or {}
 self.searches=self.searches or {};local token={};self.searches[kind]=token
 local exact=tonumber(query)
 local byName=query~='' and not exact
 local players=not items and options.playerOnly and not exact and self.data.playerRefs
 local ci,pos,offset,index,results=1,1,1,1,{}
 local needle=exact and (tostring(exact)..'\t')or byName and query
 local fold=byName and query:find('[a-z]')
 local haystack,hit
 local minLevel,maxLevel=options.minLevel or 0,options.maxLevel or math.huge
 local function matches(chunk,start,meta)
  if items then
   -- Five bytes per record: level (two nibbles), quality + internal
   -- flag, item class and subclass. Filter before touching either name.
   local a,b,quality,class,sub=meta:byte(offset,offset+4)
   local level=(a-48)*16+b-48
   if level<minLevel or level>maxLevel then return false end
   if quality>=56 and options.hideInternal and not exact then return false end
   quality=(quality-48)%8;class=class-48;sub=sub-48
   if (options.class and class~=options.class) or (options.subclass and sub~=options.subclass)
    or (options.quality and quality~=options.quality) or (options.qualities and options.qualities[quality]==false)
    or (options.types and options.types[class]==false)then return false end
   if not byName and not exact and not options.ids then return true end
  end
  local id,en,ko,lev=chunk:match('^(%d+)\t([^\t]*)\t([^\t]*)\t(%d+)\t',start)
  id=tonumber(id)
  if not id or (exact and id~=exact) or (options.ids and not options.ids[id])then return false end
  if not items then
   lev=tonumber(lev)
   if lev<minLevel or lev>maxLevel or (players and en:find('DND',1,true))then return false end
   if options.class and bit.band(A.data.playerSpellClasses[id]or 0,options.class)==0 then return false end
   if options.hideKnown and A:Known(id)then return false end
  end
  return not byName or en:lower():find(query,1,true) or ko:lower():find(query,1,true)
 end
 local function step()
  if A.searches[kind]~=token then return end
  local limit=debugprofilestop and debugprofilestop()+2
  local count=0
  while count<2400 do
   local ref,chunk,start,meta
   local candidate=true
   if players then
    ref=players[index];if not ref then break end
    chunk=chunks[math.floor(ref/BASE)];start=ref%BASE;index=index+1
   else
    chunk=chunks[ci];if not chunk then break end
    -- Reject entire chunks with no literal match. Resolve individual
    -- columns only for rows with a hit, including Korean substring search.
    if needle then
     if pos==1 then haystack=fold and chunk:lower()or chunk;hit=nil end
     if not hit or hit<pos then hit=haystack:find(needle,pos,true)end
    end
    if needle and not hit then
     pos=#chunk+1;candidate=false
    else
     start=pos;ref=ci*BASE+pos
     meta=items and A.data.itemFilters[ci]
     pos=chunk:find('\n',pos,true)+1
     candidate=not needle or hit<pos
    end
   end
   if candidate and matches(chunk,start,meta)then
    results[#results+1]=options.refs and ref or A:CatalogRow(kind,ref)
    if exact then ci=#chunks+1;break end
   end
   if not players and pos>#chunk then
    ci=ci+1;pos=1;offset=1
    if limit and debugprofilestop()>=limit then break end
   elseif items then offset=offset+5 end
   count=count+1
   if limit and count%128==0 and debugprofilestop()>=limit then break end
  end
  if (players and players[index]) or (not players and chunks[ci])then
   A.Timer(0,step)
  else
   A.searches[kind]=nil;callback(results,#results)
  end
 end
 step()
end
local function cancelHiddenSearch(f,kind)
 f:HookScript('OnHide',function()
  if A.searches and A.searches[kind]then A.searches[kind]=nil;f.searchPending=true end
 end)
 f:HookScript('OnShow',function()
  if f.searchPending then f.searchPending=nil;f:Search()end
 end)
end
local icons={'INV_Sword_27','Spell_Holy_SealOfMight','INV_Weapon_Bow_07','INV_ThrowingKnife_04','Spell_Holy_PowerWordShield','Spell_Deathknight_ClassIcon','Spell_Nature_BloodLust','INV_Staff_13','Spell_Nature_Drowsy','Ability_Monk_ChiWave','Ability_Druid_Maul'}
local function panel(f,x,y,w,h,title)
 local p=CreateFrame('Frame',nil,f);p:SetPoint('TOPLEFT',x,y);p:SetSize(w,h);N:Panel(p,true)
 if title then N:Text(p,A:L(title),12,-10,w-24)end;return p
end
local function tooltip(b,kind,id)
 GameTooltip:SetOwner(b,'ANCHOR_RIGHT')
 if kind=='spell'then GameTooltip:SetSpellByID(id)else GameTooltip:SetHyperlink('item:'..id)end
 GameTooltip:Show()
end
function A:CreateSpells()
 local f=N:Frame('Spells',self:L('spells'));N:Menu(f)
 cancelHiddenSearch(f,'spells')
 local _,_,cid=UnitClass('player');f.classMask=2^((cid or 1)-1);f.classes={}
 f.title:SetWidth(142);f.title:SetMaxLines(1)
 local classes={{label=self:L('all'),value=false}}
 for id=1,#icons do classes[#classes+1]={label=A:L('class'..id),value=2^(id-1)}end
 local function choose(mask)
  f.utilityMode=nil;f.utilitySpellIDs=nil;f.classMask=mask or nil;f:Search()
 end
 f.classDrop=N:DropDown(f,165,-12,145,classes,choose,12)
 N:Hint(f.classDrop,self:L('class'))
 N:Button(f,self:L('myClass'),316,-12,92,25,function()choose(2^((cid or 1)-1))end)
 N:Button(f,self:L('professions'),414,-12,108,25,function()A:Show('Professions')end)
 f.listPanel=panel(f,14,-109,300,490);f.detailPanel=panel(f,320,-109,270,490,'spellInfo')
 local p=f.listPanel;f.search=N:Edit(f,16,-45,218);N:Hint(f.search,self:L('spellQuery'))
 f.searchButton=N:Button(f,self:L('search'),239,-45,65,25,function()f:Search()end)
 N:Text(f,self:L('minLevel'),318,-52,74,true);f.minimum=N:Edit(f,396,-45,43,'0');f.minimum:SetNumeric(true)
 N:Text(f,self:L('maxLevel'),452,-52,77,true);f.maximum=N:Edit(f,536,-45,50,'90');f.maximum:SetNumeric(true)
 f.mine=N:Check(f,self:L('myLevel'),15,-76,function()f:Search()end);f.mine.label:SetWidth(152)
 f.hide=N:Check(f,self:L('hideKnown'),200,-76,function()f:Search()end);f.hide.label:SetWidth(180)
 f.reset=N:Button(f,self:L('clear'),502,-76,84,24,function()f.utilityMode=nil;f.utilitySpellIDs=nil;f.search:SetText('');f.minimum:SetText('0');f.maximum:SetText('90');f.mine:SetChecked(false);f.hide:SetChecked(false);f.classMask=nil;f:Search()end)
 for _,e in ipairs({f.search,f.minimum,f.maximum})do e:SetScript('OnEnterPressed',function(s)s:ClearFocus();f:Search()end)end
 f.list=N:List(p,1,-1,298,488,42);f.list:SetBackdrop(nil)
 f.list.resolve=function(ref)return A:CatalogRow('spells',ref)end
 f.list.render=function(b,r)
  local known=A:Known(r.id);b.icon:SetTexture(GetSpellTexture(r.id)or r.icon or 'Interface\Icons\INV_Misc_QuestionMark')
  b.title:SetText((known and '|cff55bbff'or '|cffffffff')..A:SpellName(r)..'|r\n|cff9fcce5'..(known and '['..A:L('known')..'], 'or '')..'ID: '..r.id..', '..A:L('learnLevel')..': '..(r.level>0 and r.level or A:L('baseTalent'))..'|r')
 end
 for _,b in ipairs(f.list.rows)do b:SetScript('OnEnter',function(s)if s.entry then tooltip(s,'spell',s.entry.id)end end);b:SetScript('OnLeave',function()GameTooltip:Hide()end)end
 local d=f.detailPanel;f.spellIcon=N:Icon(d,'Interface\Icons\INV_Misc_QuestionMark',12,-36,34);f.spellName=N:Text(d,self:L('select'),52,-31,204);f.spellName:SetHeight(45)
 f.detail=N:Text(d,'',13,-84,244,true);f.detail:SetHeight(113);f.detail:SetJustifyV('TOP')
 f.learn=N:Button(d,self:L('learn'),12,-202,120,26,nil,true)
 self:SecureAction(f.learn,function()local r=f.selected;if r and not A:Known(r.id)and A:Send('.learn '..r.id)then f.feedback:SetText(A:L('pending'))end end)
 f.unlearn=N:Button(d,self:L('unlearn'),138,-202,120,26,nil,true)
 self:SecureAction(f.unlearn,function()local r=f.selected;if r and A:Known(r.id)then A:Send('.unlearn '..r.id);f.feedback:SetText(A:L('pending'))end end)
 f.feedback=N:Text(d,'',13,-236,244,true);f.feedback:SetHeight(41)
 f.ranks=N:Text(d,self:L('rank'),13,-282,244,true);f.rankButtons={}
 for i=1,6 do
  local b=N:Choice(d,'','Interface\\Icons\\INV_Misc_Book_09',12,-304-(i-1)*29,246,26,function(s)if s.entry then f:Select(s.entry)end end)
  b.icon:Hide();b.label:SetWidth(228);f.rankButtons[i]=b
 end
 function f:Select(r)
  self.selected=r;if not r then self.spellName:SetText(A:L('select'));self.detail:SetText('');self.spellIcon:SetTexture(nil);self.ranks:SetText(A:L('rank'));self.feedback:SetText('');A:SetSecureEnabled(self.learn,false);A:SetSecureEnabled(self.unlearn,false);for _,b in ipairs(self.rankButtons)do b:Hide()end;return end
  self.spellIcon:SetTexture(GetSpellTexture(r.id)or r.icon or 'Interface\Icons\INV_Misc_QuestionMark');self.spellName:SetText(A:SpellName(r))
  local _,_,_,_,_,_,cast,minimum,maximum=GetSpellInfo(r.id)
  self.detail:SetText('ID: '..r.id..'\n\n'..A:L('learnLevel')..': '..(r.level>0 and r.level or A:L('baseTalent'))..'\n\n'..A:L('castTime')..': '..((cast or 0)==0 and A:L('instant')or tostring(cast/1000)..' s')..'\n\n'..A:L('range')..': '..tostring(minimum or 0)..'–'..tostring(maximum or 0)..'\n\n'..A:L(A:Known(r.id)and 'learned'or 'unlearned'))
  A:SetSecureEnabled(self.learn,not A:Known(r.id));A:SetSecureEnabled(self.unlearn,A:Known(r.id));self.feedback:SetText('')
  local groups=A.data.spellRanks or {};local related=groups['g'..tostring(groups[r.id])]or {r};local current=A:L('none')
  for _,entry in ipairs(related)do if A:Known(entry.id)then current=A:DataName({name=entry.rank,ko=entry.rankKo});if current==''then current=A:L('learned')end end end
  self.ranks:SetText(A:L('rank')..', '..A:L('currentRank')..' '..current)
  for i,b in ipairs(self.rankButtons)do b.entry=related[i];if b.entry then
   local e=b.entry;local rank=A:DataName({name=e.rank or '',ko=e.rankKo});if rank==''then rank=A:L('singleRank')end
   b.label:SetText((A:Known(e.id)and '|cff55bbff'or '|cffffd200')..rank..', ID '..e.id..'|r');b:SetSelected(e.id==r.id);b:Show()
  else b:Hide()end end
 end
 f.list.onSelect=function(r)f:Select(r)end
 function f:Search()
  local lo,hi=tonumber(self.minimum:GetText()),tonumber(self.maximum:GetText())
  if not lo or not hi or lo<0 or hi>90 or lo>hi then self.feedback:SetText(A:L('badLevels'));return end
  self.search:ClearFocus();self:Select(nil);self.list:SetData({});self.list.status:SetText(A:L('search')..'…')
  self.title:SetText(A:L(self.utilityMode and (self.utilityMode=='gm'and 'gmskills'or self.utilityMode=='talents'and 'talents'or 'myclass')or 'spells'))
  self.classDrop:SetValue(self.classMask,true)
  A:SearchCatalog('spells',self.search:GetText(),{refs=true,playerOnly=not self.utilitySpellIDs and self.utilityMode~='gm',ids=self.utilitySpellIDs,class=self.classMask,hideKnown=self.hide:GetChecked(),minLevel=lo,maxLevel=self.mine:GetChecked()and math.min(hi,UnitLevel('player'))or hi},function(rows)self.list:SetData(rows);self.feedback:SetText(self.utilityMode and A:L(self.utilityMode=='talents'and 'talentPickerNote'or 'utilityPickerNote')or '')end)
 end
 f:Search()
end
function A:OpenUtilityPicker(mode)
 if self:Combat()then self:Print(self:L('combat'),true);return end
 if not self:RequireData(mode=='professions'and 'Professions'or 'Spells')then return end
 if mode=='professions'then self:Show('Professions');self.frames.Professions.feedback:SetText(self:L('utilityPickerNote'));return end
 self:Show('Spells');local f=self.frames.Spells;local _,_,cid=UnitClass('player')
 f.utilityMode=mode;f.utilitySpellIDs=nil;f.classMask=nil
 if mode=='class'then f.classMask=2^((cid or 1)-1)
 elseif mode=='talents'then
  f.utilitySpellIDs={};local data=self.data.utilitySpells or {}
  local ids=(data.talents or {})[cid or 0]
  for _,id in ipairs(ids or {})do f.utilitySpellIDs[id]=true end
 end
 f.search:SetText('');f.minimum:SetText('0');f.maximum:SetText('90');f.mine:SetChecked(mode=='class');f.hide:SetChecked(false);f:Search()
end
function A:CreateItems()
 local f=N:Frame('Items',self:L('items'));N:Menu(f);f.category={};f.expanded={};f.categoryButtons={};f.qualities={}
 cancelHiddenSearch(f,'items')
 f.title:SetWidth(100)
 N:Text(f,self:L('category'),18,-52,148)
 N:Text(f,self:L('nameid'),110,-19,84,true)
 f.categoryScroll=CreateFrame('ScrollFrame',nil,f,'UIPanelScrollFrameTemplate');f.categoryScroll:SetPoint('TOPLEFT',16,-76);f.categoryScroll:SetSize(149,514)
 f.categoryChild=CreateFrame('Frame',nil,f.categoryScroll);f.categoryChild:SetSize(149,514);f.categoryScroll:SetScrollChild(f.categoryChild)
 f.categoryScroll:EnableMouseWheel(true);f.categoryScroll:SetScript('OnMouseWheel',function(s,d)s:SetVerticalScroll(math.max(0,math.min(s:GetVerticalScrollRange(),s:GetVerticalScroll()-d*69)))end)
 f.search=N:Edit(f,195,-12,185);N:Hint(f.search,self:L('nameid'),self:L('itemHint'))
 N:Button(f,self:L('search'),385,-12,65,25,function()f:Search()end)
 f.reset=N:Button(f,self:L('clear'),455,-12,68,25,function()f.category={};f.categoryLabel=nil;f.search:SetText('');f.qualities={};f.minimum:SetText('0');f.maximum:SetText('90');f.mine:SetChecked(false);for _,b in ipairs(f.filterChecks)do b:SetChecked(true)end;f:Search();f:RefreshCategories()end)
 f.advancedButton=N:Button(f,self:L('advanced'),451,-45,137,24,function()f.advancedVisible=not f.advancedVisible;f:LayoutFilters()end)
 f.currentLabel=N:Text(f,'',199,-51,247,true);f.currentLabel:SetMaxLines(1)
 f.filters=CreateFrame('Frame',nil,f);f.filters:SetPoint('TOPLEFT',196,-74);f.filters:SetSize(393,86);f.filterChecks={}

 for q=0,7 do
  local b=N:Check(f.filters,self:L('quality'..q),(q%4)*98,-math.floor(q/4)*26,function(on)f.qualities[q]=on;f:Search()end);b.label:SetWidth(66);b:SetChecked(true);f.filterChecks[#f.filterChecks+1]=b
 end
 N:Text(f.filters,self:L('minLevel'),3,-62,66,true);f.minimum=N:Edit(f.filters,71,-55,41,'0');f.minimum:SetNumeric(true)
 N:Text(f.filters,self:L('maxLevel'),122,-62,68,true);f.maximum=N:Edit(f.filters,192,-55,41,'90');f.maximum:SetNumeric(true)
 f.mine=N:Check(f.filters,self:L('myLevel'),240,-55,function()f:Search()end);f.mine.label:SetWidth(123)
 f.list=N:List(f,190,-73,406,528,42,1);f.list:SetBackdrop(nil);f.list.resolve=function(ref)return A:CatalogRow('items',ref)end
 f.list.render=function(b,r)
  local _,_,_,hex=GetItemQualityColor(r.quality);b.icon:SetTexture(r.icon or 'Interface\Icons\INV_Misc_QuestionMark')
  b.title:SetText('|c'..(hex or 'ffffffff')..A:DataName(r)..'|r\n|cff9fcce5ID: '..r.id..', '..A:L('level')..' '..r.level..', iLv '..r.itemlevel..'|r')
 end
 for _,b in ipairs(f.list.rows)do b:SetScript('OnEnter',function(s)if s.entry then tooltip(s,'item',s.entry.id)end end);b:SetScript('OnLeave',function()GameTooltip:Hide()end)end
 local popup=N:Frame('ItemQuantity',self:L('add'),370,222);popup:SetFrameStrata('DIALOG');f.quantityPopup=popup
 f.itemName=N:Text(popup,'',18,-48,333);f.itemName:SetHeight(42);f.itemInfo=N:Text(popup,'',18,-92,333,true)
 N:Text(popup,self:L('count'),18,-129,80);f.count=N:Edit(popup,111,-122,230,'1');f.count:SetNumeric(true)
 f.add=N:Button(popup,self:L('add'),18,-169,159,29,nil,true)
 self:SecureAction(f.add,function()
  local r=f.selected;local count=math.floor(tonumber(f.count:GetText())or 0)
  if not r or count<1 or count>1000 then A:Print(A:L('invalid'),true);return end
  if A:Send('.additem '..r.id..' '..count)then popup:Hide();f.note:SetText(A:L('pending'))end
 end)
 f.add.gmAct.foreign=true;local give=f.add.gmAct.callback
 f.add.gmAct.callback=function(b,mouse,foreign)if foreign and UnitIsPlayer('target')then A:Print(A:L('selfTargetFail'),true)else give(b,mouse)end end
 N:Button(popup,self:L('cancel'),192,-169,159,29,function()popup:Hide()end);popup:Hide()
 f.note=f.currentLabel
 f.list.onSelect=function(r,mouse)
  if mouse=='RightButton'then A:Send('.lookup item '..r.id);return end
  local link=select(2,GetItemInfo(r.id));if link and HandleModifiedItemClick and HandleModifiedItemClick(link)then return end
  f.selected=r;f.itemName:SetText(A:DataName(r));f.itemInfo:SetText('ID: '..r.id..', '..A:L('level')..' '..r.level..', iLv '..r.itemlevel);f.count:SetText('1');A:SetSecureEnabled(f.add,true);popup:Show();N:BringToFront(popup)
 end
 function f:LayoutFilters()
  if self.advancedVisible then self.filters:Show()else self.filters:Hide()end
  self.advancedButton:SetText(A:L(self.advancedVisible and 'hideAdvanced'or 'advanced'))
  local y=self.advancedVisible and 162 or 73
  local h=601-y
  local first=(self.list.page-1)*self.list.perPage
  self.list:ClearAllPoints();self.list:SetPoint('TOPLEFT',190,-y);self.list:SetHeight(h)
  self.list.perPage=math.floor((h-62)/42)
  self.list.page=math.floor(first/self.list.perPage)+1
  for _,b in ipairs({self.list.prev,self.list.next,self.list.status})do local _,_,_,x=b:GetPoint();b:ClearAllPoints();b:SetPoint('TOPLEFT',x,-h+(b==self.list.status and 25 or 30))end
  self.list:Refresh()
 end
 function f:RefreshCategories()
  local nodes={{label=A:L('all'),category={}}}
  for _,kind in ipairs({'raid','dungeon','sets','weapon','armor','consumable','material','recipe','container','other'})do
   nodes[#nodes+1]={label=(self.expanded[kind]and '− 'or '+ ')..A:L(kind),root=kind}
   if self.expanded[kind]then
    if kind=='raid'or kind=='dungeon'or kind=='sets'then
     for _,g in ipairs(A.data.itemGroups or {})do if g.kind==kind then nodes[#nodes+1]={label='  '..A:DataName(g),category={group=g}}end end
    else
     local id=({weapon=2,armor=4,consumable=0,material=7,recipe=9,container=1})[kind]
     nodes[#nodes+1]={label='  '..A:L('all'),category={class=id,other=kind=='other'}}
     if id and A.ItemSubClass then for sub=0,20 do local name=A.ItemSubClass(id,sub);if name and name~=''then nodes[#nodes+1]={label='  '..name,category={class=id,subclass=sub}}end end end
    end
   end
  end
  self.categoryChild:SetHeight(math.max(514,#nodes*23+8))
  for i,r in ipairs(nodes)do
   local b=self.categoryButtons[i]
   if not b then b=N:Choice(self.categoryChild,'',nil,2,-(i-1)*23,146,21,function(s)
    if s.node.root then local k=s.node.root;f.expanded[k]=not f.expanded[k];f:RefreshCategories()
    else f.category=s.node.category;f.categoryLabel=s.node.label;f:Search();f:RefreshCategories()end
   end);b.icon:Hide();b.label:SetWidth(132);b.label:SetMaxLines(1);self.categoryButtons[i]=b end
   b.node=r;b.label:SetText(r.label);N:Hint(b,r.label);b:SetSelected(r.category and ((r.category.group and self.category.group==r.category.group)or (not r.category.group and not self.category.group and r.category.class==self.category.class and r.category.subclass==self.category.subclass and r.category.other==self.category.other)));b:Show()
  end
  for i=#nodes+1,#self.categoryButtons do self.categoryButtons[i]:Hide()end
 end
 function f:Search()
  local lo,hi=tonumber(self.minimum:GetText()),tonumber(self.maximum:GetText());if not lo or not hi or lo<0 or hi>90 or lo>hi then self.note:SetText(A:L('badLevels'));return end
  self.search:ClearFocus();self.note:SetText(A:L('search')..'…');self.list:SetData({})
  local c=self.category;local ids;if c.group then ids={};for _,id in ipairs(c.group.ids)do ids[id]=true end end
  local types;if c.other then types={[0]=false,[1]=false,[2]=false,[4]=false,[7]=false,[9]=false}end
  A:SearchCatalog('items',self.search:GetText(),{refs=true,class=c.class,subclass=c.subclass,ids=ids,types=types,qualities=self.qualities,minLevel=lo,maxLevel=self.mine:GetChecked()and math.min(hi,UnitLevel('player'))or hi,hideInternal=true},function(rows)
   self.list:SetData(rows);self.note:SetText(A:L('currentFilter')..': '..(self.categoryLabel or A:L('all')))
  end)
 end
 for _,e in ipairs({f.search,f.minimum,f.maximum})do e:SetScript('OnEnterPressed',function(s)s:ClearFocus();f:Search()end)end
 self:SetSecureEnabled(f.add,false);f:LayoutFilters();f:RefreshCategories();f:Search()
end
local refreshQueued=false
local function refreshSpells()
 local spells,prof=A.frames.Spells,A.frames.Professions
 if not (spells and spells:IsShown() or prof and prof:IsShown())then return end
 if refreshQueued then return end;refreshQueued=true
 A:After(.2,function()
  refreshQueued=false;local f=A.frames.Spells
  if f and f:IsShown()then if f.selected then f:Select(f.selected)end;if f.hide:GetChecked()then f:Search()else f.list:Refresh()end end
  local p=A.frames.Professions;if p and p:IsShown()then p:Refresh()end
 end)
end
A:On('SPELLS_CHANGED',refreshSpells);A:On('LEARNED_SPELL_IN_TAB',refreshSpells);A:On('SKILL_LINES_CHANGED',refreshSpells);A:On('PLAYER_REGEN_ENABLED',refreshSpells);A:On('NEW_RECIPE_LEARNED',refreshSpells)

