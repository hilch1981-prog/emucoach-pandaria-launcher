local A=GMMPanda
local EN={
 title='GM MINI BAR, Pandaria / EmuCoach',menu='GM menu',utilities='GM Utilities',travel='Teleport',items='Items',spells='Spell search',professions='Professions',commands='GM Commands',island='GM Island',bags='Unified bags',quests='GM Quest Helper',settings='Settings',
 search='Search',nameid='Name or ID',all='All',previous='Previous',next='Next',level='Level',myLevel='At or below my level',hideKnown='Hide learned',known='Learned',learn='Learn spell',unlearn='Unlearn',learned='Learned',unlearned='Not learned',rank='Spell rank',select='Select an entry.',id='ID',class='Class',quality='Quality',count='Count',add='Add item',itemlevel='Item level',detail='Details',
 empty='No results',pending='Request sent. Waiting for server/client confirmation.',combat='The game blocks this one during combat (bar size, position and key bindings).',invalid='Invalid command or input.',selfTargetFail='Another target is selected. Click your own portrait and try again.',unavailable='This action is not available.',loaded='Pandaria edition loaded.',wrongVersion='This addon requires 5.4.8 / Interface 50400.',
 selfOther='Left: self, Right: selected player / enter name',enterName='Enter the player name',apply='Apply',cancel='Cancel',notFound='Select an online player nearby. No command was sent.',
 drag='Drag here to move the mini bar',scaleUp='Increase size by 5%',scaleDown='Decrease size by 5%',bindings='Key binding',bindHint='Press a key combination. Escape cancels; Delete clears.',
 repair='Repair items',cooldown='Reset cooldowns',combatStop='Stop combat',unstuck='Unstuck character',dismount='Dismount',demorph='Restore appearance',waterwalk='Water walking',save='Save character',revive='Resurrect',gm='Staff view',god='Invulnerability',stealth='Stealth',kill='Kill target',fly='Flight',speed='Movement speed',on='ON',off='OFF',unknown='Unknown',
 up1='Level +1',down1='Level -1',up10='Level +10',down10='Level -10',explore='Reveal maps',taxi='Unlock flight paths',gold='Add 1,000 gold',cast='Instant cast',power='No power cost',access='Ignore instance requirements',gmskills='Learn GM spells',crafts='Learn professions / recipes',myclass='Learn class spells',talents='Learn talents',summon='Summon player',appear='Teleport to player',respawn='Respawn nearby',maxskill='Maximize skills',recipes='Learn all recipes',expansion='Account expansion',difficulty='Difficulty',normal='Normal',heroic='Heroic',mythic='Mythic',legacy='Legacy',dungeon='Dungeon',raid='Raid',battleground='Battleground',city='City',zone='Zone',inn='Inn',flight='Flight master',classhall='Class hall',outdoor='Outdoor entrance',favorite='Favorite',move='Teleport',recall='Return',continent='Continent',destination='Destination',faction='Faction',neutral='Neutral',
 skill='Skill',train='Learn rank',maximize='Maximize skill',professionRank='Profession rank',reagents='Reagents in bags',required='Required',liveSkill='Current skill',onlyKnown='Learned only',recipeRanks='Recipe ranks',
 bagSlots='Equipped bags (drag a bag here)',free='Free slots',money='Money',sort='Sort bags',nativeBags='Default bags',bank='Bank',
 find='Find objective',complete='Complete',start='Quest start',finish='Quest end',party='Apply to party',questMissing='Select a quest in the quest log.',locationUnknown='No server location is available. Open quest map or request server lookup.',openMap='Quest map',targetQuest='Selected quest',serverLookup='Server lookup',questID='Quest ID',
 language='Language',auto='Automatic',reload='Reload UI',diagnostics='Diagnostics',clear='Clear',run='Run',arguments='Command arguments',serverReply='Server reply',confirmKnown='Already learned.',noRecipe='Select a profession.',unsupported='Support depends on your EmuCoach server command permissions.',
 pendingDifficulty='Waiting for difficulty update before teleporting.',difficultyDenied='Difficulty did not change. Teleport cancelled.',landingNote='Outdoor portal coordinates; landing must be verified on your server.',
 repairNote='Repairs equipped and bag items.',loot='Loot target',moved='Position saved.',spellSource='5.4.8 spell database',itemsSource='5.4.8 item database',
 }
local KO={title='GM MINI BAR, 판다리아 / 애뮬코치',menu='GM 메뉴',utilities='GM 편의 기능',travel='순간이동',items='아이템',spells='주문 검색',professions='전문기술',commands='GM 명령어',island='GM의 섬',bags='통합 가방',quests='GM 퀘스트 도우미',settings='설정',
 search='검색',nameid='이름 또는 ID',all='전체',previous='이전',next='다음',level='레벨',myLevel='내 레벨 이하',hideKnown='습득한 주문 제외',known='습득',learn='스킬 습득',unlearn='습득 취소',learned='습득 완료',unlearned='미습득',rank='주문 단계',select='목록에서 선택하세요.',id='ID',class='클래스',quality='품질',count='수량',add='아이템 추가',itemlevel='아이템 레벨',detail='상세 정보',
 empty='검색 결과 없음',pending='요청을 보냈습니다. 서버, 클라이언트 응답 후 반영됩니다.',combat='이 기능만 게임이 전투 중에 막습니다. 전투가 끝난 뒤 사용하세요.',invalid='올바르지 않은 명령 또는 입력입니다.',selfTargetFail='나에게 쓰는 명령인데 다른 대상이 선택되어 있습니다. 왼쪽 위 내 초상화를 클릭한 뒤 다시 누르세요.',unavailable='현재 사용할 수 없는 기능입니다.',loaded='판다리아 버전을 불러왔습니다.',wrongVersion='판다리아 5.4.8 / Interface 50400 전용입니다.',
 selfOther='왼쪽: 본인, 오른쪽: 선택 플레이어 / 이름 입력',enterName='캐릭터 이름 입력',apply='적용',cancel='취소',notFound='근처의 온라인 플레이어를 선택하세요. 명령을 보내지 않았습니다.',drag='여기를 잡고 미니바를 이동하세요',scaleUp='크기 5% 확대',scaleDown='크기 5% 축소',bindings='단축키 설정',bindHint='조합키를 누르세요. ESC: 취소 / Delete: 해제',
 repair='아이템 수리',cooldown='재사용 시간 초기화',combatStop='전투 중지',unstuck='캐릭터 탈출',dismount='탈것 내리기',demorph='외형 복원',waterwalk='수면 보행',save='캐릭터 저장',revive='부활',gm='관리자 시야',god='무적',stealth='은신',kill='대상 즉사',fly='비행 모드',speed='이동 속도',on='ON',off='OFF',unknown='확인 전',
 up1='레벨 1 상승',down1='레벨 1 감소',up10='레벨 10 상승',down10='레벨 10 감소',explore='지도 개방',taxi='비행 경로 해제',gold='1000 골드 추가',cast='즉시 시전',power='자원 소모 해제',access='인던 입장 조건 해제',gmskills='GM 스킬 습득',crafts='전문기술 / 조리법 배우기',myclass='직업 주문 배우기',talents='특성 배우기',summon='대상 소환',appear='대상으로 순간이동',respawn='주변 리스폰',maxskill='숙련도 최대',recipes='모든 조리법 배우기',expansion='계정 확장팩 수준',difficulty='난이도',normal='일반',heroic='영웅',mythic='신화',legacy='이전 확장팩',dungeon='던전',raid='공격대',battleground='전장',city='도시',zone='지역',inn='여관',flight='비행 조련사',classhall='직업 전당',outdoor='외부 입구',favorite='즐겨찾기',move='순간이동',recall='이전 위치',continent='대륙',destination='목적지',faction='진영',neutral='중립',
 skill='숙련도',train='등급 습득',maximize='숙련 최대',professionRank='숙련 등급',reagents='가방 내 재료',required='필요',liveSkill='현재 숙련도',onlyKnown='습득만',recipeRanks='조리법 단계',
 bagSlots='장착 가방 (가방을 끌어다 놓으세요)',free='빈칸',money='소지금',sort='가방 정렬',nativeBags='기본 가방',bank='은행',find='조건 찾기',complete='조건 완료',start='시작 위치',finish='종료 위치',party='파티원 적용',questMissing='퀘스트 목록에서 퀘스트를 선택하세요.',locationUnknown='서버 위치 정보가 없습니다. 퀘스트 지도 또는 서버 검색을 이용하세요.',openMap='퀘스트 지도',targetQuest='선택 퀘스트',serverLookup='서버 검색',questID='퀘스트 ID',
 language='언어',auto='자동',reload='UI 다시 불러오기',diagnostics='진단',clear='초기화',run='실행',arguments='명령 인수',serverReply='서버 응답',confirmKnown='이미 습득한 주문입니다.',noRecipe='전문기술을 선택하세요.',unsupported='현재 애뮬코치 서버의 명령 지원, 권한에 따라 작동합니다.',
 pendingDifficulty='난이도 변경 확인 후 이동합니다.',difficultyDenied='난이도가 변경되지 않아 이동을 취소했습니다.',landingNote='외부 포탈 좌표입니다. 실제 서버의 착지를 확인해야 합니다.',repairNote='장착 장비와 가방 속 아이템을 수리합니다.',loot='대상 전리품',moved='위치를 저장했습니다.',spellSource='판다리아 5.4.8 주문 자료',itemsSource='판다리아 5.4.8 아이템 자료'}
EN.islandTaxi='Wait for the flight to finish before visiting GM Island.'
KO.islandTaxi='비행 경로 이용을 마친 뒤 GM의 섬으로 이동하세요.'
A.locales={enUS=EN,koKR=KO}
local browserLabels={
 reviveClick={'GM Lv.5\nClick to revive yourself, your party and the selected ally.\nShift-click for the selected ally only.','GM Lv.5\n클릭  ·  본인, 파티원 전원(봇 포함), 선택한 아군 부활\nShift + 클릭  ·  선택한 아군만 부활'},
 reviveMini={'Middle-click or a binding with Shift also revives only the selected ally.','휠 클릭 또는 Shift가 포함된 단축키도 선택한 아군만 부활'},
 reviveSelect={'Select a dead friendly player or bot.','사망한 아군 플레이어나 봇을 선택하세요.'},
 reviveEmpty={'No dead allies to revive.','부활할 아군이 없습니다.'},
 reviveBusy={'Checking resurrection.','부활을 확인하고 있습니다.'},
 reviveDone={'Alive %d/%d','생존 확인 %d/%d명'},
 revivePartial={'Alive %d/%d. Check GM Lv.5 and the server response.','생존 확인 %d/%d명 · GM Lv.5 권한과 서버 응답을 확인하세요.'},
 recall={'Previous location','이전 위치 복귀'},
 backSteps={'GM Lv.4   %d stops left\nNext stop: %s','GM Lv.4   남은 기록 %d개\n다음 복귀 위치  %s'},
 backEmpty={'No earlier locations saved.','더 이상 복귀할 이전 위치가 없습니다.'},
 backTaxi={'Wait for your flight to end before returning.','비행 경로 이용을 마친 뒤 이전 위치로 복귀하세요.'},
 backBusy={'Checking arrival.','이동 중입니다. 도착하면 다음 복귀 위치가 표시됩니다.'},
 backFailed={'Could not verify arrival. The previous location is still saved.','도착이 확인되지 않아 이전 위치 기록을 유지했습니다.'},
 backDone={'Returned. %d stops left.','이전 위치로 복귀했습니다. 남은 기록 %d개'},
 backLegacy={'Saved coordinates','기존 이동 로그'},
 largestBag={'Largest bag (36 slots)','가장 큰 가방 (36칸)'},
 largestBagHint={'GM Lv.5   .additem 1100 1\nGive yourself one 36-slot bag.','GM Lv.5   .additem 1100 1\n한 번에 본인에게 36칸 일반 가방 1개를 지급합니다.'},
 maxRep={'Max reputation','평판 경험치 최대'},
 maxRepHint={'GM Lv.5   .modify reputation\nChoose one or more factions to raise to 42,999 for yourself.','GM Lv.5   .modify reputation\n본인의 일반 평판 중 원하는 세력을 골라 42,999로 올립니다.'},
 repChoose={'Reputation  ·  42,999','평판 세력 선택  ·  최대 42,999'},
 repAll={'Select all','전체 선택'},repNone={'Clear all','선택 해제'},repApply={'Apply (%d)','선택 적용 (%d)'},
 repNote={'Choose one or more factions. ★ marks your tracked faction. Friendships are excluded.','본인에게 적용할 세력을 선택하세요. ★는 추적 중인 평판입니다.\n개인 친밀도는 제외됩니다.'},
 repSent={'Requested maximum reputation for %d factions.','선택한 세력 %d곳의 평판을 최대로 요청했습니다.'},
 repEmpty={'No regular reputations discovered.','발견한 일반 평판이 없습니다.'},
 repAtMax={'Already at maximum reputation.','이미 평판이 최대입니다.'},
 npcInfo={'Target NPC info','대상 NPC 정보'},
 npcInfoHint={'GM Lv.4   .npc info\nSelect an NPC to see its details in chat.','GM Lv.4   .npc info\nNPC를 선택하면 대화창에 해당 NPC의 정보를 표시합니다.'},
 selectNpc={'Select an NPC first.','정보를 확인할 NPC를 먼저 선택하세요.'},
 summonHint={'GM Lv.4   .summon\nSummon the selected player or enter a name.','GM Lv.4   .summon\n선택한 플레이어를 내 위치로 소환합니다. 대상이 없으면 이름을 입력하세요.'},
 appearHint={'GM Lv.4   .appear\nGo to the selected player or enter a name.','GM Lv.4   .appear\n선택한 플레이어 위치로 이동합니다. 대상이 없으면 이름을 입력하세요.'},
 menuInventory={'Inventory','소지품'},menuTravel={'Travel','이동'},
 menuCharacter={'Character','캐릭터'},menuTools={'GM tools','GM 도구'},
 raid10n={'10 normal','10인 일반'},raid25n={'25 normal','25인 일반'},raid10h={'10 heroic','10인 영웅'},raid25h={'25 heroic','25인 영웅'},raidflex={'Flex','탄력'},
 gmskills={'GM spell search (all spells)','GM 주문 검색 (전체)'},crafts={'Choose professions / recipes','전문기술 / 조리법 선택'},myclass={'Choose class spells','직업 주문 선택'},talents={'Choose talent spells','특성 주문 선택'},recipePicker={'Show unlearned recipes','미습득 조리법 보기'},
 utilityPickerHint={'Left: open the learning list. Select a spell, then learn it for yourself.','왼쪽: 습득 목록 열기. 주문을 선택한 뒤 본인에게 습득합니다.'},
 talentPickerHint={'Choose individual talent spells for your class. Learning a spell does not select a talent in the talent panel.','내 직업의 특성 주문을 개별 선택합니다. 주문 습득은 특성창의 특성 선택과 별개입니다.'},
 utilityPickerNote={'Select a spell, then click Learn spell.','주문 선택 후 스킬 습득을 누르세요.'},talentPickerNote={'Spell learning does not select or activate a talent.','주문 습득은 특성창의 선택, 활성화와 별개입니다.'},
 maxSkillsHint={'Maximize your learned professions to their current rank caps. Does not learn professions or unlock later ranks.','본인이 배운 전문기술을 현재 등급의 최대 숙련도로 올립니다. 새 기술이나 다음 등급은 배우지 않습니다.'},
 skillsAlreadyMax={'No learned professions need skill points. Learn a profession rank first if needed.','올릴 숙련도가 없습니다. 필요한 전문기술 등급을 먼저 배우세요.'},
 mapRevealHint={'Left: reveal map artwork and open the map.\nRight: restore normal unexplored fog.\nLocal display only; exploration credit, XP and flight paths are unchanged.','왼쪽: 미탐험 지형 표시, 지도 열기\n오른쪽: 원래 지도 표시로 복원\n지도 표시 전용이며 탐험 실적, 경험치, 비행 경로는 변경하지 않습니다.'},
 mapRevealOn={'Map terrain is revealed. Exploration progress is unchanged.','미탐험 지형을 표시합니다. 탐험 진행도는 변경하지 않습니다.'},
 mapRevealOff={'Normal map fog restored.','기본 지도 표시로 복원했습니다.'},
 selfOnly={'Applies to your character. Left click to use.','본인 전용 기능입니다. 왼쪽 클릭으로 사용하세요.'},
 respawnHint={'Left: clear target and respawn nearby creatures / objects.\nRight: respawn the selected dead creature.','왼쪽: 대상을 해제하고 주변 몬스터, 오브젝트 리스폰\n오른쪽: 선택한 죽은 몬스터만 리스폰'},
 respawnSelect={'Select a dead creature. Players and pets cannot be respawned here.','죽은 몬스터를 선택하세요. 플레이어, 소환수는 리스폰 대상이 아닙니다.'},
 respawnClearFailed={'Target clearing failed; no respawn command was sent.','대상 해제에 실패해 리스폰 명령을 보내지 않았습니다.'},
 respawnSent={'Respawn requested. Check the creature / object or the server reply.','리스폰을 요청했습니다. 몬스터, 오브젝트 상태 또는 서버 응답을 확인하세요.'},
 respawnConfirmed={'The selected creature is alive again.','선택한 몬스터가 다시 살아난 것을 확인했습니다.'},
 equippedBags={'Equipped bags','장착 가방'},emptyBagSlot={'Empty bag slot','빈 가방칸'},bagEquipHint={'Drop a bag here to equip or replace it.','가방을 끌어 놓아 장착 / 교체'},bagClickHint={'Click: open bag, Drag: pick up bag','클릭: 개별 가방 열기, 드래그: 가방 꺼내기'},bagGrow={'Increase bag height','가방 높이 늘리기'},bagShrink={'Decrease bag height','가방 높이 줄이기'},bagResizeHint={'Add/remove one row, 8 columns, Minimum 3 rows','세로 한 줄 조절, 가로 8칸, 최소 3줄'},bagWheel={'Mouse wheel: scroll','마우스 휠: 스크롤'},
 professionHint={'Crafting list, Search / learned filters, Spell learning, Materials in bags','제작 목록, 분류/검색/습득 필터, 주문 습득/삭제, 실시간 재료 확인'},craftedItems={'Crafted items','제작 아이템'},
 menuCaption={'Menu','메뉴'},lockWindow={'Lock / unlock window movement and resizing','창 이동 및 크기 조절 잠금 / 해제'},spellQuery={'Spell name or ID','주문 이름 또는 ID'},spellInfo={'Spell information','주문 정보'},searchFilters={'Search / filters','검색 / 필터'},minLevel={'Min level','최소 레벨'},maxLevel={'Max level','최대 레벨'},learnLevel={'Learn level','습득 레벨'},baseTalent={'Base / talent','기본/특성'},castTime={'Cast','시전'},instant={'Instant','즉시'},range={'Range','사거리'},none={'None','없음'},currentRank={'Current learned rank','현재 습득 단계'},singleRank={'Single rank','단일 단계'},myClass={'My class','내 직업'},badLevels={'Enter a valid level range from 0 to 110.','레벨 범위를 0~110 사이로 입력하세요.'},
 category={'Category','분류'},advanced={'Advanced filters','상세 필터'},hideAdvanced={'Hide filters','상세 필터 접기'},itemHint={'Left click: quantity / add, Right click: server lookup, Mouse wheel: pages','왼쪽 클릭: 수량 지정 / 지급, 오른쪽 클릭: 서버 조회, 마우스 휠: 페이지'},currentFilter={'Current category','현재 분류'},sets={'Item sets','세트 아이템'},weapon={'Weapons','무기'},armor={'Armor','방어구'},consumable={'Consumables','소모품'},material={'Materials','재료'},recipe={'Recipes','조리법'},container={'Bags','가방'},other={'Other','기타'},
 travelHint={'Search / continent / category / faction, Click a header to sort, Right click: favorite','필터: 검색/대륙/분류/내 진영, 머리글 클릭: 정렬, 우클릭: 즐겨찾기'},allRegions={'All regions','전체 지역'},areaCity={'Zone / city','지역, 도시'},myFaction={'My faction only','내 진영만'},mapFavorites={'Map favorites','지도 즐겨찾기'},type={'Type','유형'},recommendedLevel={'Recommended level','권장 레벨'},travelClick={'Left click a destination to teleport, Right click to toggle favorite','목적지 왼쪽 클릭: 순간이동, 오른쪽 클릭: 즐겨찾기'},
 class1={'Warrior','전사'},class2={'Paladin','성기사'},class3={'Hunter','사냥꾼'},class4={'Rogue','도적'},class5={'Priest','사제'},class6={'Death Knight','죽음의 기사'},class7={'Shaman','주술사'},class8={'Mage','마법사'},class9={'Warlock','흑마법사'},class10={'Monk','수도사'},class11={'Druid','드루이드'},class12={'Demon Hunter','악마사냥꾼'},
 quality0={'Poor','하급'},quality1={'Common','일반'},quality2={'Uncommon','고급'},quality3={'Rare','희귀'},quality4={'Epic','영웅'},quality5={'Legendary','전설'},quality6={'Artifact','유물'},quality7={'Heirloom','계승품'},playerCount={'%d players','%d인'},
 skillTier1={'Apprentice','초급'},skillTier2={'Journeyman','수습'},skillTier3={'Expert','숙련'},skillTier4={'Artisan','전문'},skillTier5={'Master','대가'},skillTier6={'Grand Master','거장'},skillTier7={'Cataclysm','대격변'},skillTier8={'Pandaria','판다리아'},skillTier9={'Draenor','드레노어'},skillTier10={'Legion','군단'},
}
for k,v in pairs(browserLabels)do EN[k]=v[1];KO[k]=v[2]end
KO.commands='GM명령어(전체)';EN.commands='GM commands (all)'
local commandLabels={
 noReplies={'No server replies yet.','아직 받은 서버 응답이 없습니다.'},
 commandList={'Command list','명령어 목록'},commandHint={'Click to run. Use the wheel to scroll.','클릭으로 실행합니다. 마우스 휠로 목록을 이동하세요.'},
 cmdGroup={'Browse subcommands','하위 명령 보기'},cmdRun={'Run now','즉시 실행'},cmdInput={'Enter arguments','추가 입력'},cmdConfirm={'Confirm before running','확인 후 실행'},
 cmdOptional={'Right click to enter optional arguments','우클릭으로 선택 인수 입력'},cmdEmpty={'No matching commands.','일치하는 명령어가 없습니다.'},
 cmdCheck={'Run %s?','%s 명령을 실행할까요?'},cmdSearch={'Name, command or GM level','이름, 명령어 또는 GM 레벨로 검색'},
 cmdMissing={'Enter the required arguments.','필요한 값을 입력해 주세요.'},cmdManual={'Manual','직접 입력'},cmdPrivate={'Account information is hidden.','계정 정보는 숨김 처리됩니다.'},
 cmdExtra={'Shortcuts','바로가기'},cmdLevel={'Required GM level','필요 GM 레벨'},cmdArgHint={'Type only the arguments, then press Enter.','추가 값만 입력한 뒤 Enter를 누르세요.'},
 lookupQuest={'Find quest','퀘스트 검색'},lookupItem={'Find item','아이템 검색'},lookupSpell={'Find spell','주문 검색'},
 lookupTele={'Find teleport location','순간이동 위치 검색'},lookupSkill={'Find skill','기술 검색'},
 learnClass={'Learn all class spells','직업 주문 전체 습득'},learnTalents={'Learn all talents','특성 전체 습득'},
 learnGM={'Learn all GM spells','GM 주문 전체 습득'},learnCrafts={'Learn all crafts','전문기술 전체 습득'},
 setSkill={'Set skill level','숙련도 지정'},commandHelp={'Command help','명령어 도움말'},
}
for k,v in pairs(commandLabels)do EN[k]=v[1];KO[k]=v[2]end
EN.cheatHelp='Supported cheat commands';KO.cheatHelp='서버 치트 명령 확인'
EN.rightBinding='Right-click: key binding';KO.rightBinding='오른쪽 클릭: 단축키 설정'
EN.controlBags='Ctrl-click: unified bags';KO.controlBags='Ctrl+클릭: 통합 가방'
EN.alliance='Alliance';KO.alliance='얼라이언스';EN.horde='Horde';KO.horde='호드'
local bagLabels={
 bagSelect={'Select','선택'},bagSelecting={'Select…','선택 중'},bagSelectHint={'Select slots, then choose Sell or Destroy. Clicking a selected slot clears it.','아이템 칸 선택 후 판매 / 파괴, 다시 클릭하면 선택 해제'},
 bagPin={'Pin items','아이템 고정'},bagPinning={'Pinning…','고정 설정 중'},bagPinHint={'Click an item to pin or unpin its position. Pinned items cannot be moved, used, sorted, sold or destroyed here.','아이템 클릭: 위치 고정 / 해제, 고정한 아이템은 이동, 사용, 정렬, 판매, 파괴에서 제외'},bagPinned={'Pinned item. Use Pin items to unlock it.','고정된 아이템입니다. 아이템 고정 버튼으로 해제해 주세요.'},
 bagDestroy={'Destroy','파괴'},bagSell={'Sell','판매'},bagSort={'Sort','정렬'},close={'Close','닫기'},
 bagSellConditions={'Bulk sell, Conditions','일괄 판매, 조건 선택'},bagDestroyConditions={'Bulk destroy, Conditions','일괄 파괴, 조건 선택'},bagPreview={'Review items / Execute','대상 확인 / 실행'},
 bagquest={'Quest items','퀘스트 아이템'},bagconsumable={'Consumables / Healing','소모품, 회복템'},
 bagFilterHint={'Match quality OR item type.\nQuest items are never sold. Pinned items are excluded.\nIn selection mode, only selected slots are processed.\nConditions are saved immediately.','품질 또는 종류에 해당하면 포함합니다.\n퀘스트템 판매 제외, 고정 아이템 제외\n선택 모드에서는 선택한 칸만 처리합니다.\n선택 조건은 즉시 저장됩니다.'},
 bagNeedMerchant={'Open a merchant on the Buy tab to sell.','상인 거래창의 구입 탭에서 판매할 수 있습니다.'},bagNoMatches={'No eligible items match these conditions.','선택 조건에 해당하는 처리 가능한 아이템이 없습니다.'},bagBusy={'Finish the current item operation first.','현재 아이템 처리가 끝난 뒤 다시 눌러주세요.'},bagStopped={'Item processing stopped. Check the cursor and item positions.','아이템 처리를 중단했습니다. 커서와 아이템 위치를 확인해 주세요.'},
 bagConfirmSell={'Sell %s item stacks?\n%s','아이템 %s칸을 판매합니까?\n%s'},bagConfirmDestroy={'Permanently destroy %s item stacks? This cannot be undone.\n%s','아이템 %s칸을 영구 파괴합니까? 복구할 수 없습니다.\n%s'},bagProcessed={'Processed %d slots; skipped %d changed slots.','%d칸 처리 완료, 변경된 %d칸 제외'},bagMore={'… and %d more slots','… 외 %d칸'},bagSelected={'Selected: %d','%d칸 선택'},
 bagQuestProtected={'Quest items cannot be sold from this bag.','퀘스트 아이템은 판매할 수 없습니다.'},bagSortHint={'Left click: sort by type, keeping pinned slots.\nRight click: toggle automatic sorting.','왼쪽 클릭: 종류별 정렬, 고정 위치 유지\n오른쪽 클릭: 자동 정렬 켜기 / 끄기'},bagSorted={'Bags sorted by type. Pinned slots were kept.','종류별 정렬 완료, 고정한 위치는 유지했습니다.'},bagAutoOn={'Automatic bag sorting: ON','가방 자동 정렬: 켜짐'},bagAutoOff={'Automatic bag sorting: OFF','가방 자동 정렬: 꺼짐'},bagSearchHint={'Type an item name. Escape clears the search.','아이템 이름 검색, Esc: 검색어 지우기'},
}
for key,v in pairs(bagLabels)do EN[key]=v[1];KO[key]=v[2]end
local settingsLabels={
 settingsWindowScale={'Window size','창 크기'},settingsMiniScale={'Minibar size','미니바 크기'},
 resizeHint={'Drag to resize all GM panels together.','드래그하면 왼쪽 메뉴와 GM 창의 크기가 함께 조절됩니다.'},
 settingsDisplay={'Display','화면 설정'},settingsOptions={'Gameplay','게임 설정'},
 settingsQuest={'Link quest helper to quest map','퀘스트 창에 도우미 연결'},settingsQuestHint={'Automatically show the helper when the quest map opens.','퀘스트 지도를 열 때 도우미를 자동으로 표시합니다.'},
 settingsCombat={'Hide GM windows during combat','전투 중 GM 창 숨기기'},settingsCombatHint={'Off: GM panels stay usable during combat. On: hide them in combat and restore them afterwards.','끄면 전투 중에도 GM 창을 그대로 씁니다. 켜면 전투 중에 숨겼다가 끝나면 다시 표시합니다.'},
 settingsLoot={'Automatically loot items','전리품 자동 획득'},settingsLootHint={'Uses the game auto-loot setting; changes apply immediately.','게임 기본 자동 루팅 설정과 연동하며 즉시 반영됩니다.'},
 settingsSort={'Automatically sort bags by type','가방 종류별 자동 정렬'},settingsSortHint={'Sort after inventory changes, preserving pinned slots. Waits while trading or moving items.','아이템 변경 후 고정 칸을 유지하며 종류별로 정렬합니다. 거래, 아이템 이동 중에는 기다립니다.'},settingsSortNow={'Sort now','지금 정렬'},
 settingsBags={'Use unified bags','통합 가방 사용'},settingsBagsHint={'OFF restores Blizzard bag keys and merchant/bank bag behavior.','끄면 가방 단축키와 상인, 은행 창에서 블리자드 기본 가방을 사용합니다.'},
 settingsSell={'Sell gray junk when visiting merchants','상인 방문 시 회색 잡템 자동 판매'},settingsSellHint={'Sell only gray items with vendor value. Pinned and quest items are excluded. Initially OFF.','판매가 있는 회색 아이템만 판매합니다. 고정, 퀘스트 아이템은 제외합니다. 처음에는 꺼져 있습니다.'},
 settingsRestore={'Restore window positions','창 정위치 복원'},settingsImmediate={'Options are saved and applied immediately.\nLanguage changes require Reload UI.','옵션은 즉시 저장, 적용됩니다.\n언어 변경 후에는 UI를 다시 불러오세요.'},languageReload={'Language saved. Reload UI to update all panels.','언어를 저장했습니다. UI를 다시 불러오면 모든 창에 반영됩니다.'},
 killSelect={'Select a living target other than yourself.','본인 이외의 살아 있는 대상을 선택하세요.'},killPending={'The target is still alive. Check the server reply and Die.Command.Mode setting.','대상이 아직 살아 있습니다. 서버 응답과 Die.Command.Mode 설정을 확인하세요.'},
}
for key,v in pairs(settingsLabels)do EN[key]=v[1];KO[key]=v[2]end
local questLabels={
 questPanel={'Quest Helper','퀘스트 도우미'},questList={'Quest log','퀘스트 목록'},questGoals={'Objectives','완료 조건'},
 questEmpty={'No active quests.','진행 중인 퀘스트가 없습니다.'},questDone={'Complete','완료'},questBack={'Back to quests','목록으로'},
 questTravelDead={'You are dead. Revive first.','죽은 상태에서는 이동할 수 없습니다. 먼저 부활하세요.'},
 questFinding={'Looking up destination spawns on the server...','서버에서 대상의 배치 위치를 확인하고 있습니다.'},
 questLocationHint={'Move to the quest giver. Prefer the nearest location on the current map.','퀘스트 제공자에게 이동합니다. 현재 지도에서 가까운 위치를 우선합니다.'},
 questTravelCancelled={'Quest travel cancelled. Select the quest and try again.','이동이 취소되었습니다. 퀘스트를 선택하고 다시 눌러주세요.'},
 questSpawnMissing={'No spawn found. Check the server reply and GM permissions.','서버에서 배치 위치를 찾지 못했습니다. 서버 응답과 GM 권한을 확인하세요.'},
 questChooseDestination={'Choose a quest destination','퀘스트 이동 위치 선택'},
 questTravelling={'Moving to the quest destination...','퀘스트 대상 위치로 이동 중입니다.'},
 questArrived={'Arrived at the quest destination.','퀘스트 대상 위치에 도착했습니다.'},
 questArrivedNearby={'Arrived near the creature spawn (within 15 yards).','대상 배치 위치 근처에 도착했습니다. (15미터 이내)'},
 questArrivalUnknown={'Arrival not confirmed. Check the server reply.','도착을 확인하지 못했습니다. 서버 응답을 확인하세요.'},
 locationUnknown={'No location data for this quest/action. Item and automatic quests may have no giver.','이 퀘스트, 동작의 위치 정보가 없습니다. 아이템, 자동 퀘스트에는 제공자가 없을 수 있습니다.'},
 questObjectiveHint={'Find an unfinished objective: creature, object or item source. Choose when there are several objectives.','미완료 목표의 몬스터, 오브젝트, 아이템 출처로 이동합니다. 목표가 여럿이면 선택합니다.'},
 questChooseObjective={'Choose an unfinished objective','미완료 조건 선택'},
 questChooseSource={'Many item sources. Select a creature or object from the list.','출처가 많습니다. 목록에서 몬스터, 오브젝트를 선택하세요.'},
 questObjectivesDone={'All visible objectives are complete. Use Quest end.','표시된 조건을 모두 완료했습니다. 종료 위치를 이용하세요.'},
 questObjectiveMissing={'No mapped location for this objective (event, currency or missing source data). Use the quest map.','이 조건의 이동 자료가 없습니다. 이벤트, 화폐, 미등록 출처는 퀘스트 지도를 확인하세요.'},
 questObjectiveMismatch={'Server objectives differ from the catalogue. No teleport was sent.','서버의 조건 목록이 자료와 달라 이동하지 않았습니다.'},
 questCreature={'Creature','몬스터'},questObject={'Object','오브젝트'},
}
for key,v in pairs(questLabels)do EN[key]=v[1];KO[key]=v[2]end
local travelText={
 trField={'Field','필드'},trFlight={'Hubs','마을·거점'},
 trLevel={'Leveling','추천 사냥터'},trSpecial={'Quests','특수 퀘스트'},trPvP={'PvP','PvP'},
 trArena={'Arena quests','투기장 퀘스트'},trIsles={'Islands','섬 지역'},trTemple={'Temple','사원'},
 trFront={'War camps','전쟁 거점'},trOutdoor={'World PvP','야외 PvP'},trAttack={'Enemy cities','대도시 침공'},
 trClosed={'Unavailable','이동 제한'},trSea={'Vashj’ir outdoor travel is disabled on EmuCoach 8.1.','EmuCoach 8.1에서 바쉬르 야외 지역 이동이 제한됩니다.'},
 trDanger={'Hostile city! Click again within 5 seconds to travel.','적대 도시입니다. 이동하려면 5초 안에 같은 곳을 다시 클릭하세요.'},
 trInRange={'My level','적정 레벨만'},trHubSearch={'Flight village outpost','비행 지점 마을 거점'},trDungeon={'5-player','5인 던전'},
 trMine={'My faction + neutral','내 진영 + 중립'},trUnknown={'Unverified','미확인'},
 trAll={'All destinations','전체 검색'},trLand={'Continent','대륙·권역'},trOther={'Other','기타 지역'},
 trExpansion={'Expansion','확장팩'},trFav={'Favorites','즐겨찾기'},trPlace={'%d places','%d곳'},
 trArea={'Area','세부 지역'},trSearch={'Search all names and zones. Enter never teleports.','전체 목적지와 지역을 검색합니다. 엔터로는 이동하지 않습니다.'},
 trHint={'Click a destination or difficulty to travel. Right-click to favorite.','목적지 또는 난이도 클릭으로 이동 · 우클릭으로 즐겨찾기'},
 trEmpty={'No matching destinations.','해당하는 목적지가 없습니다.'},trNoFav={'Right-click a destination or difficulty to add it here.','목적지나 난이도를 우클릭하면 즐겨찾기에 추가됩니다.'},
 trEntry={'Skip requirements','입장 조건 해제'},trScope={'Lv.4 · Self ×1','GM 4 · 본인 1회'},
 trParty={'Party + bots','파티·봇 포함'},trPartyScope={'GM 4–7 · ×1','GM 4~7 · 1회'},
 trPartyHelp={'After entry, summon current party members. Bot-only groups may temporarily transfer leadership (GM 7). Server entry checks still apply to companions.','입장 후 같은 파티의 인원만 소환합니다. 봇만 동행할 때는 파티장을 잠시 넘겨받아 복원합니다(GM 7). 동행자는 서버 입장 검사를 받습니다.'},
 trPartyArmed={'Summon companions once. Bot leadership is restored after summoning.','동행자도 1회 소환합니다. 봇이 파티장이면 잠시 넘겨받아 소환 후 돌려줍니다.'},
 trLeader={'Party leader required. Taking the lead from a bot requires GM 7.','파티장만 동행 소환을 할 수 있습니다. 봇 파티장 임시 위임은 GM 7이 필요합니다.'},
 trBotLead={'Waiting for temporary party leadership.','봇에게서 임시로 파티장을 넘겨받는 중입니다.'},
 trLeadFail={'Could not confirm restoration of bot leadership. Check the party.','봇 파티장 복원을 확인하지 못했습니다. 파티장을 확인하세요.'},
 trPartyStop={'Party travel stopped. Check the roster, instance and combat status.','파티 동행을 중단했습니다. 파티 구성과 던전, 전투 상태를 확인하세요.'},
 trPartyWait={'Checking party arrival in the instance.','던전 안에서 파티원과 봇의 도착을 확인하고 있습니다.'},
 trTogether={'Party nearby %d/%d','파티·봇 합류 확인 %d/%d명'},
 trPartial={'Nearby %d/%d. Check levels, lockouts and connection.','합류 확인 %d/%d명 · 미확인 인원의 입장 레벨, 귀속, 접속 상태를 확인하세요.'},
 trHelp={'Temporarily enable GM mode for one entry, then restore the original mode. Your lockouts remain intact.','5인 던전 입장 중에만 GM 모드를 켜고 원래 상태로 복원합니다. 본인의 기존 귀속은 유지합니다.'},
 trCheck={'Checking current GM mode.','서버에서 기존 GM 모드 상태를 확인하고 있습니다.'},
 trRestoreFail={'GM mode restore unconfirmed. Check .gm and turn it off with .gm off.','GM 모드 복원을 확인하지 못했습니다. .gm 으로 상태를 확인하고 필요하면 .gm off 를 입력하세요.'},
 trArmed={'Temporary GM mode for one entry. Choose the difficulty.','이번 입장에만 GM 모드를 사용한 뒤 복원합니다. 난이도를 선택하세요.'},
 trWait={'Direct entry requested. Checking the instance.','직접 입장 요청 중입니다. 던전과 난이도를 확인합니다.'},
 trEntered={'Entered the selected dungeon and difficulty.','선택한 던전과 난이도에 입장했습니다.'},
 trFailed={'Entry not confirmed. Check the server response.','던전 입장을 확인하지 못했습니다. 서버 응답을 확인하세요.'},
 trWrong={'The server selected a different difficulty.','서버에서 적용한 난이도가 다릅니다. 던전 정보를 확인하세요.'},
 trMin={'Server minimum level','서버 입장 레벨'},trOnce={'Direct entry','직접 입장'},
 trClassic={'Classic','오리지널'},trBC={'Outland','불타는 성전'},trLK={'Wrath','리치 왕의 분노'},trCata={'Cataclysm','대격변'},trMoP={'Pandaria','판다리아'},
}
for key,v in pairs(travelText)do EN[key]=v[1];KO[key]=v[2]end
EN.reviveHint=EN.reviveClick..'\nRight-click for the selected ally only or enter a name without a target.'
KO.reviveHint=KO.reviveClick..'\n우클릭  ·  선택한 아군만 부활, 대상이 없으면 이름 입력'
KO.staffViewOn='관리자 시야 켜짐 · 평소 숨은 스폰 지점과 트리거가 보일 수 있습니다.'
KO.staffViewOff='일반 시야로 돌아왔습니다.'
KO.staffViewLimit='GM 모드를 확인하지 못했습니다. 시야 제한 서버에서는 8등급부터 가능합니다.'
EN.staffViewOn='Staff view enabled. Hidden spawns and triggers may be visible.'
EN.staffViewOff='Normal view restored.'
EN.staffViewLimit='GM mode unconfirmed. Restricted servers require level 8.'
function A:L(key)
 local code=GMMPandaDB and GMMPandaDB.locale or 'auto';if code=='auto' then code=GetLocale() end
 return (self.locales[code] and self.locales[code][key]) or EN[key] or key
end
BINDING_HEADER_GMMPANDA='GM MINI BAR, Pandaria'
BINDING_NAME_GMMPANDA_BAGS=A:L('bags')
BINDING_NAME_GMMPANDA_MENU=A:L('menu')
