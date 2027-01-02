local A=GMMPanda;local N=A.UI
function A:ProfessionState(skill)
 if GetProfessions and GetProfessionInfo then
  local indices={GetProfessions()}
  for i=1,6 do local idx=indices[i]
   if idx then
    local name,icon,rank,maxRank,_,_,skillID=GetProfessionInfo(idx)
    if skillID==skill then return rank or 0,maxRank or 0,name,icon end
   end
  end
 end
 return 0,0
end
-- Retain expanded recipe tables only for the profession being browsed.
function A:DecodeRecipes(p)
 local rows={}
 for line in p.recipes:gmatch('[^\n]+')do
  local id,name,ko,skill,rank,materials=strsplit('\t',line)
  local reagents={}
  for item,n in (materials or ''):gmatch('(%d+):(%d+)')do reagents[#reagents+1]={tonumber(item),tonumber(n)}end
  rows[#rows+1]={id=tonumber(id),name=name,ko=ko,skill=tonumber(skill),rank=rank,reagents=reagents}
 end
 return rows
end
function A:CreateProfessions()
 local f=N:Frame('Professions',self:L('professions'));N:Menu(f);f.profession=self.data.professions[1]
 f.title:SetWidth(105)
 local options={}
 for i,p in ipairs(self.data.professions)do options[i]={value=p,label=A:DataName(p)}end
 f.professionDrop=N:DropDown(f,125,-12,211,options,function(p)
  if p then f.profession=p;f.selected=nil;f.feedback:SetText('');f.materials:SetText('');f:Refresh()end
 end,14)
 N:Hint(f.professionDrop,self:L('professions'),self:L('professionHint'))
 f.skillState=N:Text(f,'',348,-19,177,true)
 f.recipePanel=CreateFrame('Frame',nil,f);f.recipePanel:SetPoint('TOPLEFT',14,-45);f.recipePanel:SetSize(284,554);N:Panel(f.recipePanel,true)
 f.search=N:Edit(f.recipePanel,9,-10,190);N:Hint(f.search,self:L('craftedItems'))
 N:Button(f.recipePanel,self:L('search'),204,-10,71,25,function()f.search:ClearFocus();f:Refresh()end)
 f.search:SetScript('OnEnterPressed',function(e)e:ClearFocus();f:Refresh()end)
 f.only=N:Check(f.recipePanel,self:L('onlyKnown'),8,-42,function()f:Refresh()end);f.only.label:SetWidth(95)
 f.hide=N:Check(f.recipePanel,self:L('hideKnown'),130,-42,function()f:Refresh()end);f.hide.label:SetWidth(120)
 f.recipes=N:List(f.recipePanel,1,-71,282,481,39);f.recipes:SetBackdrop(nil)
 local panel=CreateFrame('Frame',nil,f);f.detailPanel=panel;panel:SetPoint('TOPLEFT',304,-45);panel:SetSize(286,554);N:Panel(panel,true)
 f.skillName=N:Text(panel,'',12,-13,260)
 f.tiers={}
 for i=1,8 do
  local y=-40-(i-1)*36
  local label=N:Text(panel,'',12,y,78,true)
  local b=N:Button(panel,self:L('train'),94,y,81,27,nil,true)
  local max=N:Button(panel,self:L('maximize'),178,y,98,27,nil,true)
  self:SecureAction(b,function()
   local t=b.tier;if not t then return end
   local rank,cap=A:ProfessionState(f.profession.id)
   local prev=f.profession.tiers[i-1]
   if cap>=t.cap or (prev and cap<prev.cap)then return end
   if t.skillOnly then A:Send('.setskill '..f.profession.id..' '..math.max(1,rank)..' '..t.cap)
   else A:Send('.learn '..t.id)end
   f.feedback:SetText(A:L('pending'))
  end)
  self:SecureAction(max,function()
   local rank,cap=A:ProfessionState(f.profession.id)
   if max.tier and cap==max.tier.cap and rank<cap then A:Send('.setskill '..f.profession.id..' '..cap..' '..cap);f.feedback:SetText(A:L('pending'))end
  end)
  f.tiers[i]={label=label,learn=b,max=max}
 end
 f.all=N:Button(panel,self:L('recipePicker'),11,-339,264,26,function()
  if A:Combat()then return end
  f.search:SetText('');f.only:SetChecked(false);f.hide:SetChecked(true);f:Refresh();f.feedback:SetText(A:L('utilityPickerNote'))
 end)
 f.learn=N:Button(panel,self:L('learn'),11,-371,129,26,nil,true)
 self:SecureAction(f.learn,function()
  local r=f.selected;if r and not A:Known(r.id)then A:Send('.learn '..r.id);f.feedback:SetText(A:L('pending'))end
 end)
 f.unlearn=N:Button(panel,self:L('unlearn'),146,-371,129,26,nil,true)
 self:SecureAction(f.unlearn,function()local r=f.selected;if r and A:Known(r.id)then A:Send('.unlearn '..r.id);f.feedback:SetText(A:L('pending'))end end)
 f.feedback=N:Text(panel,'',12,-407,260,true);f.feedback:SetMaxLines(3)
 f.materials=N:Text(panel,'',12,-458,260,true);f.materials:SetHeight(84);f.materials:SetJustifyV('TOP')
 f.recipes.render=function(b,r)
  b.icon:SetTexture(GetSpellTexture(r.id)or f.profession.icon)
  b.title:SetText((A:Known(r.id)and '|cff5ee799'or '|cffffffff')..A:DataName(r)..'|r\n'..'ID '..r.id..', '..A:L(A:Known(r.id)and 'learned'or 'unlearned'))
 end
 f.recipes.onSelect=function(r)
  f.selected=r;f.feedback:SetText(A:DataName(r)..', '..A:L('rank')..': '..(r.rank~=''and r.rank or '—'))
  A:SetSecureEnabled(f.learn,not A:Known(r.id));A:SetSecureEnabled(f.unlearn,A:Known(r.id))
  local parts={A:L('reagents')..': '}
  for _,re in ipairs(r.reagents or {})do
   local n=GetItemInfo(re[1])or ('#'..re[1]);local have=GetItemCount(re[1])or 0
   parts[#parts+1]=(have>=re[2]and '|cff5ee799'or '|cffff6666')..n..' '..have..'/'..re[2]..'|r'
  end
  f.materials:SetText(table.concat(parts,'  '))
 end
 function f:Refresh()
  if A:Combat()then return end
  local p=self.profession;local rank,cap=A:ProfessionState(p.id)
  self.skillName:SetText(A:DataName(p));self.skillState:SetText(A:L('liveSkill')..': '..rank..' / '..cap)
  for _,option in ipairs(options)do
   local r,c=A:ProfessionState(option.value.id)
   option.label=A:DataName(option.value)..'  '..(c>0 and (r..'/'..c)or A:L('unlearned'))
  end
  self.professionDrop:SetValue(p,true)
  for i,t in ipairs(self.tiers)do
   local tier=p.tiers[i];t.learn.tier=tier;t.max.tier=tier
   if tier then
    t.label:Show();t.learn:Show();t.max:Show();t.label:SetText((cap>=tier.cap and '|cff5ee799'or '|cffffd200')..A:L('skillTier'..i)..'|r\n'..(cap>=tier.cap and math.min(rank,tier.cap)or 0)..' / '..tier.cap)
    t.learn:SetText(A:L(cap>=tier.cap and 'learned'or 'train'))
    A:SetSecureEnabled(t.learn,cap<tier.cap and (i==1 or cap>=p.tiers[i-1].cap));A:SetSecureEnabled(t.max,cap==tier.cap and rank<cap)
   elseif not A:Combat()then t.label:Hide();t.learn:Hide();t.max:Hide()end
  end
  local q=A:Trim(self.search:GetText()):lower();local rows={}
  if self.currentSkill~=p.id then self.currentSkill=p.id;self.currentRecipes=A:DecodeRecipes(p)end
  local only,hide=self.only:GetChecked(),self.hide:GetChecked()
  for _,r in ipairs(self.currentRecipes)do
   local known=(only or hide)and A:Known(r.id)
   if (q==''or tostring(r.id)==q or r.name:lower():find(q,1,true)or r.ko:find(q,1,true))and (not only or known)and (not hide or not known)then rows[#rows+1]=r end
  end
  self.recipes:SetData(rows);A:SetSecureEnabled(self.learn,self.selected and not A:Known(self.selected.id));A:SetSecureEnabled(self.unlearn,self.selected and A:Known(self.selected.id))
 end
 f:Refresh()
end
A:On('TRADE_SKILL_UPDATE',function()local f=A.frames.Professions;if f and f:IsShown()then f:Refresh()end end)
