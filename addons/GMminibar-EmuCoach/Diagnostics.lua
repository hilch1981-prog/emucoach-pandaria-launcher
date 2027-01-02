local A=GMMPanda
function A:RunDiagnostics()
 local report={version=self.version,time=time(),client=self.client or {},checks={},errors=GMMPandaDiagnostics.errors or {},sessionErrors=self.sessionErrors or {},gameActionsVerified=false}
 local function check(name,ok,detail)report.checks[#report.checks+1]={name=name,ok=ok and true or false,detail=detail}end
 check('Client Interface 50400',select(4,GetBuildInfo())==50400)
 for _,name in ipairs({'GetProfessions','GetProfessionInfo','SetDungeonDifficultyID','GetDungeonDifficultyID','SetRaidDifficultyID','GetItemIcon','GetCurrentMapZone','PickupBagFromSlot','PutItemInBag','GetSpellInfo','IsPlayerSpell'})do check('API '..name,type(_G[name])=='function')end
 check('Main addon',GetAddOnInfo('GMminibar-LoA')~=nil)
 for key,validate in pairs(self.packs)do
  local name=self:PackName(key)
  if self.catalogs[key]then check(name,true,'deferred')
  elseif IsAddOnLoaded(name) or validate(self.data)then check(name,validate(self.data),'loaded')
  else
   local found,_,_,enabled,_,reason=GetAddOnInfo(name)
   check(name,found and enabled and reason~='DISABLED' and reason~='MISSING' and IsAddOnLoadOnDemand(name),reason or 'on demand')
  end
 end
 check('Minibar created',self.mini~=nil)
 if self.mini then
  local count=0;for _ in pairs(self.mini.buttons)do count=count+1 end
  check('Eleven minibar slots',count==11)
 end
 if UpdateAddOnMemoryUsage then
  UpdateAddOnMemoryUsage();report.memoryKB=GetAddOnMemoryUsage('GMminibar-LoA')or 0
  for key in pairs(self.packs)do
   local name=self:PackName(key)
   if IsAddOnLoaded(name)then report.memoryKB=report.memoryKB+(GetAddOnMemoryUsage(name)or 0)end
  end
 end
 GMMPandaDiagnostics.last=report
 local pass=0;for _,c in ipairs(report.checks)do if c.ok then pass=pass+1 end end
 self:Print(self:L('diagnostics')..': '..pass..'/'..#report.checks..', '..string.format('%.1f MiB',(report.memoryKB or 0)/1024))
 for _,c in ipairs(report.checks)do if not c.ok then self:Print(c.name..' FAILED',true)end end
 return report
end
for _,event in ipairs({'ADDON_ACTION_BLOCKED','ADDON_ACTION_FORBIDDEN'})do
 A:On(event,function(addon,func)
  if addon=='GMminibar-LoA' then A:Error(event..': '..tostring(func))end
 end)
end
A:On('PLAYER_LOGIN',function()A:After(3,function()A:RunDiagnostics()end)end)
A:On('PLAYER_LOGOUT',function()if GMMPandaDiagnostics.last then GMMPandaDiagnostics.last.sessionErrors=A.sessionErrors or {}end end)
