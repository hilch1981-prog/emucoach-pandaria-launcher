# 미니바 GM 명령 권한표

EmuCoach Premium 8.1 · 판다리아 5.4.8 (18414) · 런처 3.9.14 · GM 미니바 1.2.9

이 표는 기본 월드 DB의 명령별 최소 등급을 보여 줍니다. 서버와 상위 명령의 권한, 선택 대상 등 추가 조건이 있을 수 있습니다. 명령이 실제 동작하는지는 서버가 결정합니다.

7등급이 있는 기본 단일 월드를 런처에서 시작하면 관리 명령 222개와 이전 시야 명령 3개를 제한합니다. 이미 8등급보다 높은 관리 명령은 그대로 유지합니다. 같은 월드에 속한 다른 계정에도 동일한 최소 등급이 적용됩니다. 개인 GM의 등급을 일괄 변경하지 않습니다.

게임에서 로그아웃한 뒤 런처와 미니바를 업데이트하고, 런처에서 월드를 정상 종료 후 다시 켜세요. 원복용 SQL은 서버의 KO_Patch/backup/GMView 아래에 저장됩니다. 적용 중인 정책은 다음 월드 시작 시 다시 검사합니다. 기존 7등급 계정은 재생성할 필요가 없습니다.

## 관리 명령 222개

| 명령 | 미니바 표시 | 8.1 기본 | 적용 후 |
|---|---|---:|---:|
| `.account addon` | 계정 확장팩 설정 | 6 | 8 |
| `.account set password` | 비밀번호 지정 | 7 | 8 |
| `.arena disband` | 투기장 팀 해체 | 6 | 8 |
| `.ban` | 접속 차단 | 4 | 8 |
| `.ban account` | 계정 차단 | 4 | 8 |
| `.ban character` | 캐릭터 차단 | 6 | 8 |
| `.ban ip` | IP 차단 | 6 | 8 |
| `.ban playeraccount` | 플레이어 계정 차단 | 4 | 8 |
| `.bf enable` | 전장 활성화 | 7 | 8 |
| `.bf start` | 전장 시작 | 7 | 8 |
| `.bf stop` | 전장 정지 | 7 | 8 |
| `.bf switch` | 전장 전환 | 7 | 8 |
| `.bf timer` | 전장 시간 설정 | 7 | 8 |
| `.bnetaccount` | 배틀넷 계정 | 7 | 8 |
| `.bnetaccount create` | 배틀넷 계정 생성 | 7 | 8 |
| `.bnetaccount password` | 배틀넷 암호 변경 | 7 | 8 |
| `.bnetaccount set` | 배틀넷 설정 | 7 | 8 |
| `.bnetaccount set password` | 배틀넷 암호 지정 | 7 | 8 |
| `.channel set ownership` | 채널 소유권 설정 | 6 | 8 |
| `.character changeaccount` | 캐릭터 계정 이전 | 7 | 8 |
| `.character deleted delete` | 삭제 캐릭터 영구 제거 | 6 | 8 |
| `.character deleted old` | 오래된 캐릭터 영구 제거 | 6 | 8 |
| `.character deleted restore` | 캐릭터 복구 | 6 | 8 |
| `.character erase` | 캐릭터 영구 삭제 | 6 | 8 |
| `.debug bg` | 전장 디버그 | 7 | 8 |
| `.debug ratedbg` | 평점제 전장 디버그 | 7 | 8 |
| `.disable add achievement_criteria` | 업적 조건 비활성화 | 7 | 8 |
| `.disable add battleground` | 전장 비활성화 | 7 | 8 |
| `.disable add map` | 지도 비활성화 | 7 | 8 |
| `.disable add mmap` | 이동망 비활성화 | 7 | 8 |
| `.disable add outdoorpvp` | 야외 PvP 비활성화 | 7 | 8 |
| `.disable add quest` | 퀘스트 비활성화 | 7 | 8 |
| `.disable add spell` | 주문 비활성화 | 7 | 8 |
| `.disable add vmap` | 시야 지도 비활성화 | 7 | 8 |
| `.disable remove achievement_criteria` | 업적 조건 비활성 해제 | 7 | 8 |
| `.disable remove battleground` | 전장 비활성 해제 | 7 | 8 |
| `.disable remove map` | 지도 비활성 해제 | 7 | 8 |
| `.disable remove mmap` | 이동망 비활성 해제 | 7 | 8 |
| `.disable remove outdoorpvp` | 야외 PvP 비활성 해제 | 7 | 8 |
| `.disable remove quest` | 퀘스트 비활성 해제 | 7 | 8 |
| `.disable remove spell` | 주문 비활성 해제 | 7 | 8 |
| `.disable remove vmap` | 시야 지도 비활성 해제 | 7 | 8 |
| `.event start` | 이벤트 시작 | 6 | 8 |
| `.event stop` | 이벤트 종료 | 6 | 8 |
| `.freeze` | 플레이어 동결 | 4 | 8 |
| `.gobject add` | 오브젝트 추가 | 6 | 8 |
| `.gobject add temp` | 임시 오브젝트 추가 | 7 | 8 |
| `.gobject delete` | 오브젝트 삭제 | 6 | 8 |
| `.gobject move` | 오브젝트 이동 | 6 | 8 |
| `.gobject set phase` | 오브젝트 위상 | 7 | 8 |
| `.gobject turn` | 오브젝트 회전 | 6 | 8 |
| `.group disband` | 파티 해산 | 7 | 8 |
| `.guard delete` | 신고 삭제 | 6 | 8 |
| `.guard global` | 전체 신고 통계 | 4 | 8 |
| `.guard handle` | 부정행위 감지 설정 | 6 | 8 |
| `.guard player` | 플레이어 신고 조회 | 4 | 8 |
| `.guild delete` | 길드 삭제 | 6 | 8 |
| `.itemdelete` | 아이템 삭제·복구 | 6 | 8 |
| `.kick` | 접속 종료시키기 | 4 | 8 |
| `.lfg options` | 파티 찾기 설정 | 7 | 8 |
| `.linkgrave` | 무덤 연결 | 6 | 8 |
| `.lookup player account` | 계정으로 플레이어 검색 | 4 | 8 |
| `.lookup player email` | 이메일로 플레이어 검색 | 4 | 8 |
| `.lookup player ip` | IP로 플레이어 검색 | 4 | 8 |
| `.npc add` | NPC 추가 | 6 | 8 |
| `.npc add formation` | NPC 대형 추가 | 7 | 8 |
| `.npc add item` | 판매 아이템 추가 | 7 | 8 |
| `.npc add move` | NPC 이동 지점 추가 | 7 | 8 |
| `.npc add temp` | 임시 NPC 추가 | 7 | 8 |
| `.npc delete` | NPC 삭제 | 6 | 8 |
| `.npc delete item` | 판매 아이템 삭제 | 7 | 8 |
| `.npc follow` | NPC 따라오기 | 6 | 8 |
| `.npc follow stop` | NPC 따라오기 중지 | 7 | 8 |
| `.npc move` | NPC 이동 | 6 | 8 |
| `.npc set allowmove` | NPC 이동 허용 | 7 | 8 |
| `.npc set data` | NPC 데이터 변경 | 7 | 8 |
| `.npc set entry` | NPC 종류 변경 | 7 | 8 |
| `.npc set factionid` | NPC 진영 변경 | 7 | 8 |
| `.npc set flag` | NPC 플래그 설정 | 7 | 8 |
| `.npc set level` | NPC 레벨 설정 | 7 | 8 |
| `.npc set link` | NPC 연결 설정 | 7 | 8 |
| `.npc set model` | NPC 모델 설정 | 7 | 8 |
| `.npc set movetype` | NPC 이동 유형 | 7 | 8 |
| `.npc set phase` | NPC 위상 설정 | 7 | 8 |
| `.npc set spawndist` | NPC 이동 반경 | 7 | 8 |
| `.npc set spawntime` | NPC 재생성 시간 | 7 | 8 |
| `.pdump` | 캐릭터 데이터 | 6 | 8 |
| `.pdump load` | 캐릭터 불러오기 | 6 | 8 |
| `.pdump write` | 캐릭터 내보내기 | 6 | 8 |
| `.reload` | 데이터 다시 불러오기 | 7 | 8 |
| `.reload access_requirement` | 리로드 · 입장 조건 | 7 | 8 |
| `.reload achievement_criteria_data` | 리로드 · 업적 조건 데이터 | 7 | 8 |
| `.reload achievement_reward` | 리로드 · 업적 보상 | 7 | 8 |
| `.reload all` | 리로드 · 전체 | 7 | 8 |
| `.reload all achievement` | 리로드 · 업적 전체 | 7 | 8 |
| `.reload all area` | 리로드 · 지역 전체 | 7 | 8 |
| `.reload all gossips` | 리로드 · 대화 전체 | 7 | 8 |
| `.reload all item` | 리로드 · 아이템 전체 | 7 | 8 |
| `.reload all locales` | 리로드 · 번역 전체 | 7 | 8 |
| `.reload all loot` | 리로드 · 전리품 전체 | 7 | 8 |
| `.reload all npc` | 리로드 · NPC 전체 | 7 | 8 |
| `.reload all quest` | 리로드 · 퀘스트 전체 | 7 | 8 |
| `.reload all scripts` | 리로드 · 스크립트 전체 | 7 | 8 |
| `.reload all spell` | 리로드 · 주문 전체 | 7 | 8 |
| `.reload areatrigger_involvedrelation` | 리로드 · 지역 트리거 조건 | 7 | 8 |
| `.reload areatrigger_tavern` | 리로드 · 여관 트리거 | 7 | 8 |
| `.reload areatrigger_teleport` | 리로드 · 지역 이동 트리거 | 7 | 8 |
| `.reload auctions` | 리로드 · 경매장 | 7 | 8 |
| `.reload autobroadcast` | 리로드 · 자동 공지 | 7 | 8 |
| `.reload command` | 리로드 · 명령어 | 7 | 8 |
| `.reload conditions` | 리로드 · 조건 | 7 | 8 |
| `.reload config` | 리로드 · 서버 설정 | 7 | 8 |
| `.reload creature_linked_respawn` | 리로드 · NPC 연동 부활 | 7 | 8 |
| `.reload creature_loot_template` | 리로드 · NPC 전리품 | 7 | 8 |
| `.reload creature_onkill_reputation` | 리로드 · NPC 처치 평판 | 7 | 8 |
| `.reload creature_questender` | 리로드 · NPC 퀘스트 종료 | 7 | 8 |
| `.reload creature_queststarter` | 리로드 · NPC 퀘스트 시작 | 7 | 8 |
| `.reload creature_summon_groups` | 리로드 · NPC 소환 그룹 | 7 | 8 |
| `.reload creature_template` | 리로드 · NPC 기본 정보 | 7 | 8 |
| `.reload creature_text` | 리로드 · NPC 대사 | 7 | 8 |
| `.reload disables` | 리로드 · 비활성 항목 | 7 | 8 |
| `.reload disenchant_loot_template` | 리로드 · 마력 추출 전리품 | 7 | 8 |
| `.reload event_scripts` | 리로드 · 이벤트 스크립트 | 7 | 8 |
| `.reload fishing_loot_template` | 리로드 · 낚시 전리품 | 7 | 8 |
| `.reload gameobject_loot_template` | 리로드 · 오브젝트 전리품 | 7 | 8 |
| `.reload gameobject_questender` | 리로드 · 오브젝트 퀘스트 종료 | 7 | 8 |
| `.reload gameobject_queststarter` | 리로드 · 오브젝트 퀘스트 시작 | 7 | 8 |
| `.reload game_graveyard_zone` | 리로드 · 무덤 지역 | 7 | 8 |
| `.reload game_tele` | 리로드 · 순간이동 위치 | 7 | 8 |
| `.reload gm_tickets` | 리로드 · GM 문의 | 7 | 8 |
| `.reload gossip_menu` | 리로드 · 대화 메뉴 | 7 | 8 |
| `.reload gossip_menu_option` | 리로드 · 대화 선택지 | 7 | 8 |
| `.reload item_enchantment_template` | 리로드 · 아이템 마법부여 | 7 | 8 |
| `.reload item_loot_template` | 리로드 · 아이템 전리품 | 7 | 8 |
| `.reload lfg_dungeon_rewards` | 리로드 · 던전 찾기 보상 | 7 | 8 |
| `.reload locales_creature` | 리로드 · NPC 번역 | 7 | 8 |
| `.reload locales_creature_text` | 리로드 · NPC 대사 번역 | 7 | 8 |
| `.reload locales_gameobject` | 리로드 · 오브젝트 번역 | 7 | 8 |
| `.reload locales_gossip_menu_option` | 리로드 · 대화 선택지 번역 | 7 | 8 |
| `.reload locales_item` | 리로드 · 아이템 번역 | 7 | 8 |
| `.reload locales_npc_text` | 리로드 · NPC 문구 번역 | 7 | 8 |
| `.reload locales_page_text` | 리로드 · 책 번역 | 7 | 8 |
| `.reload locales_points_of_interest` | 리로드 · 관심 지점 번역 | 7 | 8 |
| `.reload locales_quest` | 리로드 · 퀘스트 번역 | 7 | 8 |
| `.reload mail_level_reward` | 리로드 · 레벨 보상 우편 | 7 | 8 |
| `.reload mail_loot_template` | 리로드 · 우편 전리품 | 7 | 8 |
| `.reload milling_loot_template` | 리로드 · 제분 전리품 | 7 | 8 |
| `.reload npc_trainer` | 리로드 · 기술 전문가 | 7 | 8 |
| `.reload npc_vendor` | 리로드 · 상인 목록 | 7 | 8 |
| `.reload page_text` | 리로드 · 책 내용 | 7 | 8 |
| `.reload pickpocketing_loot_template` | 리로드 · 훔치기 전리품 | 7 | 8 |
| `.reload points_of_interest` | 리로드 · 관심 지점 | 7 | 8 |
| `.reload prospecting_loot_template` | 리로드 · 보석 추출 전리품 | 7 | 8 |
| `.reload quest_poi` | 리로드 · 퀘스트 지점 | 7 | 8 |
| `.reload quest_template` | 리로드 · 퀘스트 기본 정보 | 7 | 8 |
| `.reload reference_loot_template` | 리로드 · 참조 전리품 | 7 | 8 |
| `.reload reputation_reward_rate` | 리로드 · 평판 배율 | 7 | 8 |
| `.reload reputation_spillover_template` | 리로드 · 평판 분배 | 7 | 8 |
| `.reload reserved_name` | 리로드 · 예약 이름 | 7 | 8 |
| `.reload scenes` | 리로드 · 장면 | 7 | 8 |
| `.reload skill_discovery_template` | 리로드 · 기술 발견 | 7 | 8 |
| `.reload skill_extra_item_template` | 리로드 · 추가 제작 | 7 | 8 |
| `.reload skill_fishing_base_level` | 리로드 · 낚시 숙련도 | 7 | 8 |
| `.reload skinning_loot_template` | 리로드 · 무두질 전리품 | 7 | 8 |
| `.reload smart_scripts` | 리로드 · 스마트 스크립트 | 7 | 8 |
| `.reload spell_area` | 리로드 · 주문 지역 | 7 | 8 |
| `.reload spell_bonus_data` | 리로드 · 주문 보너스 | 7 | 8 |
| `.reload spell_group` | 리로드 · 주문 그룹 | 7 | 8 |
| `.reload spell_group_stack_rules` | 리로드 · 주문 중첩 규칙 | 7 | 8 |
| `.reload spell_learn_spell` | 리로드 · 주문 습득 | 7 | 8 |
| `.reload spell_linked_spell` | 리로드 · 연결 주문 | 7 | 8 |
| `.reload spell_loot_template` | 리로드 · 주문 전리품 | 7 | 8 |
| `.reload spell_pet_auras` | 리로드 · 소환수 오라 | 7 | 8 |
| `.reload spell_proc` | 리로드 · 주문 발동 | 7 | 8 |
| `.reload spell_proc_event` | 리로드 · 주문 발동 조건 | 7 | 8 |
| `.reload spell_required` | 리로드 · 주문 요구 조건 | 7 | 8 |
| `.reload spell_scripts` | 리로드 · 주문 스크립트 | 7 | 8 |
| `.reload spell_target_position` | 리로드 · 주문 대상 위치 | 7 | 8 |
| `.reload spell_threats` | 리로드 · 주문 위협 수준 | 7 | 8 |
| `.reload trinity_string` | 리로드 · 서버 문자열 | 7 | 8 |
| `.reload vehicle_accessory` | 리로드 · 탈것 부속 | 7 | 8 |
| `.reload vehicle_template_accessory` | 리로드 · 탈것 부속 정보 | 7 | 8 |
| `.reload warden_action` | 리로드 · 워든 동작 | 7 | 8 |
| `.reload waypoint_data` | 리로드 · 이동 경로 | 7 | 8 |
| `.reload waypoint_scripts` | 리로드 · 경로 스크립트 | 7 | 8 |
| `.server corpses` | 시체 정리 | 6 | 8 |
| `.server exit` | 서버 즉시 종료 | 6 | 8 |
| `.server idlerestart` | 무접속 시 재시작 | 6 | 8 |
| `.server idlerestart cancel` | 무접속 재시작 취소 | 6 | 8 |
| `.server idleshutdown` | 무접속 시 종료 | 6 | 8 |
| `.server idleshutdown cancel` | 무접속 종료 취소 | 6 | 8 |
| `.server plimit` | 접속 인원 제한 | 6 | 8 |
| `.server restart` | 서버 재시작 | 6 | 8 |
| `.server restart cancel` | 재시작 취소 | 6 | 8 |
| `.server set closed` | 서버 개방 설정 | 6 | 8 |
| `.server set loglevel` | 로그 등급 설정 | 6 | 8 |
| `.server set motd` | 접속 공지 설정 | 6 | 8 |
| `.server shutdown` | 서버 종료 예약 | 6 | 8 |
| `.server shutdown cancel` | 서버 종료 취소 | 6 | 8 |
| `.tele add` | 이동 장소 추가 | 6 | 8 |
| `.tele del` | 이동 장소 삭제 | 6 | 8 |
| `.ticket delete` | 문의 삭제 | 6 | 8 |
| `.ticket reset` | 문의 초기화 | 6 | 8 |
| `.unban` | 접속 차단 해제 | 6 | 8 |
| `.unban account` | 계정 차단 해제 | 6 | 8 |
| `.unban character` | 캐릭터 차단 해제 | 6 | 8 |
| `.unban ip` | IP 차단 해제 | 6 | 8 |
| `.unfreeze` | 동결 해제 | 4 | 8 |
| `.warden` | 워든 관리 | 5 | 8 |
| `.warden check` | 워든 검사 | 5 | 8 |
| `.warden direct` | 워든 직접 명령 | 7 | 8 |
| `.warden disable` | 워든 중지 | 5 | 8 |
| `.warden enable` | 워든 시작 | 5 | 8 |
| `.warden group` | 워든 그룹 | 5 | 8 |
| `.warden info endscene` | 워든 상태 | 5 | 8 |
| `.warden list` | 워든 목록 | 5 | 8 |
| `.warden reload` | 워든 새로고침 | 7 | 8 |
| `.warden toggle` | 워든 전환 | 5 | 8 |
| `.wp add` | 경로 지점 추가 | 7 | 8 |
| `.wp load` | 경로 불러오기 | 6 | 8 |
| `.wp reload` | 경로 다시 불러오기 | 7 | 8 |
| `.wp unload` | 경로 해제 | 6 | 8 |

## 기존 시야 명령 3개

| 명령 | 미니바 표시 | 8.1 기본 | 적용 후 |
|---|---|---:|---:|
| `.gm` | 관리자 시야 | 4 | 8 |
| `.gm visible` | GM 공개 설정 | 4 | 8 |
| `.wp show` | 경로 표시 | 6 | 8 |

## 기본 등급을 유지한 명령 310개

| 명령 | 미니바 표시 | 8.1 기본 | 적용 후 |
|---|---|---:|---:|
| `.account` | 내 계정 권한 | 0 | 0 |
| `.account create` | 계정 생성 | 8 | 8 |
| `.account delete` | 계정 삭제 | 8 | 8 |
| `.account email` | 이메일 변경 | 8 | 8 |
| `.account lock ip` | 계정 IP 잠금 | 8 | 8 |
| `.account onlinelist` | 접속 계정 목록 | 9 | 9 |
| `.account password` | 비밀번호 변경 | 8 | 8 |
| `.account set` | 계정 설정 | 8 | 8 |
| `.account set addon` | 계정 확장팩 지정 | 8 | 8 |
| `.account set gmlevel` | GM 권한 지정 | 8 | 8 |
| `.account set sec email` | 보안 이메일 지정 | 8 | 8 |
| `.achievement` | 업적 관리 | 6 | 6 |
| `.achievement add` | 업적 추가 | 6 | 6 |
| `.additem` | 아이템 추가 | 5 | 5 |
| `.additemset` | 아이템 세트 추가 | 6 | 6 |
| `.announce` | 전체 공지 | 6 | 6 |
| `.appear` | 대상으로 순간이동 | 4 | 4 |
| `.arena captain` | 투기장 팀장 변경 | 6 | 6 |
| `.arena create` | 투기장 팀 생성 | 6 | 6 |
| `.arena info` | 투기장 팀 정보 | 4 | 4 |
| `.arena lookup` | 투기장 팀 검색 | 4 | 4 |
| `.arena rename` | 투기장 팀 이름 변경 | 6 | 6 |
| `.aura` | 오라 부여 | 6 | 6 |
| `.baninfo` | 차단 정보 | 4 | 4 |
| `.baninfo account` | 계정 차단 정보 | 4 | 4 |
| `.baninfo character` | 캐릭터 차단 정보 | 4 | 4 |
| `.baninfo ip` | IP 차단 정보 | 6 | 6 |
| `.bank` | 은행 열기 | 3 | 3 |
| `.banlist` | 차단 목록 | 4 | 4 |
| `.banlist account` | 차단 계정 목록 | 4 | 4 |
| `.banlist character` | 차단 캐릭터 목록 | 4 | 4 |
| `.banlist ip` | 차단 IP 목록 | 6 | 6 |
| `.battlepet add` | 전투 애완동물 추가 | 7 | 7 |
| `.battlepet add npcid` | NPC로 애완동물 추가 | 7 | 7 |
| `.battlepet mod level` | 애완동물 레벨 변경 | 4 | 4 |
| `.battlepet mod quality` | 애완동물 품질 변경 | 4 | 4 |
| `.bindsight` | 대상 시야 공유 | 4 | 4 |
| `.cast` | 주문 시전 | 6 | 6 |
| `.cast back` | 대상이 내게 주문 시전 | 6 | 6 |
| `.cast dest` | 지정 좌표에 시전 | 6 | 6 |
| `.cast dist` | 지정 거리에 시전 | 6 | 6 |
| `.cast self` | 자신에게 시전 | 6 | 6 |
| `.cast target` | 대상의 대상에게 시전 | 6 | 6 |
| `.character changeclass` | 직업 변경 | 6 | 6 |
| `.character changefaction` | 진영 변경 | 5 | 5 |
| `.character changerace` | 종족 변경 | 5 | 5 |
| `.character customize` | 외형 변경 허용 | 5 | 5 |
| `.character deleted list` | 삭제 캐릭터 목록 | 4 | 4 |
| `.character level` | 캐릭터 레벨 지정 | 7 | 7 |
| `.character rename` | 캐릭터 이름 변경 | 6 | 6 |
| `.character reputation` | 캐릭터 평판 | 6 | 6 |
| `.character titles` | 캐릭터 칭호 | 6 | 6 |
| `.cheat` | 치트 명령 | 6 | 6 |
| `.cheat casttime` | 즉시 시전 | 6 | 6 |
| `.cheat cooldown` | 재사용 대기시간 무시 | 6 | 6 |
| `.cheat explore` | 지도 탐험 설정 | 6 | 6 |
| `.cheat god` | 무적 | 6 | 6 |
| `.cheat power` | 자원 소모 해제 | 6 | 6 |
| `.cheat status` | 치트 상태 | 6 | 6 |
| `.cheat taxi` | 비행 경로 해제 | 6 | 6 |
| `.cheat waterwalk` | 수면 보행 | 6 | 6 |
| `.combatstop` | 전투 중지 | 5 | 5 |
| `.cometome` | NPC 불러오기 | 6 | 6 |
| `.commands` | 사용 가능 명령어 | 0 | 0 |
| `.cooldown` | 재사용 시간 초기화 | 5 | 5 |
| `.damage` | 피해 주기 | 5 | 5 |
| `.debug` | 디버그 명령 | 8 | 8 |
| `.debug areatriggers` | 지역 트리거 디버그 | 7 | 7 |
| `.debug arena` | 투기장 디버그 | 8 | 8 |
| `.debug Mod32Value` | 32비트 필드 변경 | 8 | 8 |
| `.debug moveflags` | 이동 플래그 | 7 | 7 |
| `.debug phase` | 위상 디버그 | 7 | 7 |
| `.debug play cinematic` | 시네마틱 재생 | 8 | 8 |
| `.debug play movie` | 영상 재생 | 8 | 8 |
| `.debug play sound` | 소리 재생 | 8 | 8 |
| `.debug transport` | 운송 수단 제어 | 7 | 7 |
| `.deleteditem` | 삭제 아이템 | 6 | 6 |
| `.deleteditem list` | 삭제 아이템 목록 | 6 | 6 |
| `.deleteditem restore` | 삭제 아이템 복구 | 6 | 6 |
| `.demorph` | 외형 복원 | 5 | 5 |
| `.deserter bg add` | 전장 탈영병 부여 | 6 | 6 |
| `.deserter bg remove` | 전장 탈영병 해제 | 6 | 6 |
| `.deserter instance add` | 던전 탈영병 부여 | 6 | 6 |
| `.deserter instance remove` | 던전 탈영병 해제 | 6 | 6 |
| `.dev` | 개발자 모드 | 8 | 8 |
| `.die` | 대상 처치 | 6 | 6 |
| `.dismount` | 탈것 내리기 | 5 | 5 |
| `.distance` | 대상과 거리 | 6 | 6 |
| `.event` | 이벤트 정보 | 6 | 6 |
| `.event activelist` | 진행 중 이벤트 | 6 | 6 |
| `.gm chat` | GM 채팅 | 3 | 3 |
| `.gm fly` | 비행 모드 | 4 | 4 |
| `.gm ingame` | 접속 중인 GM | 0 | 0 |
| `.gm list` | GM 목록 | 6 | 6 |
| `.gmannounce` | GM 공지 | 5 | 5 |
| `.gmnameannounce` | 이름 포함 GM 공지 | 5 | 5 |
| `.gmnotify` | GM 화면 알림 | 6 | 6 |
| `.go` | 좌표 이동 | 4 | 4 |
| `.go creature` | NPC로 이동 | 4 | 4 |
| `.go graveyard` | 무덤으로 이동 | 4 | 4 |
| `.go grid` | 격자로 이동 | 4 | 4 |
| `.go object` | 오브젝트로 이동 | 4 | 4 |
| `.go taxinode` | 비행 지점으로 이동 | 4 | 4 |
| `.go ticket` | 문의 위치로 이동 | 4 | 4 |
| `.go trigger` | 트리거로 이동 | 4 | 4 |
| `.go xyz` | XYZ 좌표로 이동 | 4 | 4 |
| `.go zonexy` | 지역 좌표로 이동 | 4 | 4 |
| `.gobject` | 오브젝트 관리 | 6 | 6 |
| `.gobject activate` | 오브젝트 작동 | 6 | 6 |
| `.gobject info` | 오브젝트 정보 | 6 | 6 |
| `.gobject near` | 주변 오브젝트 | 6 | 6 |
| `.gobject target` | 오브젝트 선택 | 6 | 6 |
| `.gps` | 현재 위치 및 좌표 | 4 | 4 |
| `.group` | 파티 관리 | 7 | 7 |
| `.group join` | 파티 참가 | 7 | 7 |
| `.group leader` | 파티장 변경 | 7 | 7 |
| `.group list` | 파티원 목록 | 6 | 6 |
| `.group remove` | 파티원 추방 | 7 | 7 |
| `.group summon` | 파티 소환 | 6 | 6 |
| `.guid` | 대상 GUID | 4 | 4 |
| `.guild` | 길드 관리 | 5 | 5 |
| `.guild create` | 길드 생성 | 6 | 6 |
| `.guild invite` | 길드 초대 | 5 | 5 |
| `.guild rank` | 길드 등급 변경 | 5 | 5 |
| `.guild rename` | 길드 이름 변경 | 6 | 6 |
| `.guild uninvite` | 길드 추방 | 5 | 5 |
| `.help` | 명령어 도움말 | 0 | 0 |
| `.hidearea` | 지역 숨기기 | 6 | 6 |
| `.honor` | 명예 관리 | 6 | 6 |
| `.honor add` | 명예 점수 추가 | 6 | 6 |
| `.honor add kill` | 명예 승수 추가 | 7 | 7 |
| `.honor update` | 명예 갱신 | 6 | 6 |
| `.instance` | 인스턴스 관리 | 5 | 5 |
| `.instance listbinds` | 귀속 목록 | 5 | 5 |
| `.instance savedata` | 인스턴스 저장 | 6 | 6 |
| `.instance stats` | 인스턴스 통계 | 5 | 5 |
| `.instance unbind` | 귀속 해제 | 5 | 5 |
| `.isengard daily` | 일일 처리 | 0 | 0 |
| `.itemlog` | 아이템 기록 | 7 | 7 |
| `.itemmove` | 아이템 이동 | 6 | 6 |
| `.learn` | 주문 습득 | 6 | 6 |
| `.learn all crafts` | 전문기술 전체 습득 | 6 | 6 |
| `.learn all default` | 기본 주문 습득 | 6 | 6 |
| `.learn all gm` | GM 주문 전체 습득 | 6 | 6 |
| `.learn all lang` | 모든 언어 습득 | 6 | 6 |
| `.learn all my class` | 직업 주문 전체 습득 | 6 | 6 |
| `.learn all my pettalents` | 소환수 특성 습득 | 6 | 6 |
| `.learn all my spells` | 내 주문 전체 습득 | 6 | 6 |
| `.learn all my talents` | 특성 전체 습득 | 6 | 6 |
| `.learn all recipes` | 모든 조리법 배우기 | 6 | 6 |
| `.levelup` | 레벨 변경 | 7 | 7 |
| `.lfg bug` | 파티 찾기 오류 | 0 | 0 |
| `.lfg clean` | 파티 찾기 정리 | 9 | 9 |
| `.lfg group` | 대기 파티 정보 | 7 | 7 |
| `.lfg player` | 대기 플레이어 정보 | 7 | 7 |
| `.lfg queue` | 대기열 정보 | 7 | 7 |
| `.list` | 목록 조회 | 4 | 4 |
| `.list aggro` | 어그로 목록 | 1 | 1 |
| `.list auras` | 오라 목록 | 4 | 4 |
| `.list creature` | NPC 배치 목록 | 6 | 6 |
| `.list hostiles` | 적대 대상 목록 | 1 | 1 |
| `.list item` | 아이템 목록 | 6 | 6 |
| `.list mail` | 우편 목록 | 6 | 6 |
| `.list object` | 오브젝트 배치 목록 | 6 | 6 |
| `.list scenes` | 장면 목록 | 7 | 7 |
| `.list threat` | 위협 수준 목록 | 4 | 4 |
| `.listfreeze` | 동결 대상 목록 | 4 | 4 |
| `.lookup` | 검색 명령 | 4 | 4 |
| `.lookup area` | 지역 검색 | 6 | 6 |
| `.lookup creature` | NPC 검색 | 6 | 6 |
| `.lookup event` | 이벤트 검색 | 6 | 6 |
| `.lookup faction` | 평판 세력 검색 | 6 | 6 |
| `.lookup item` | 아이템 검색 | 6 | 6 |
| `.lookup itemset` | 아이템 세트 검색 | 6 | 6 |
| `.lookup map` | 지도 검색 | 6 | 6 |
| `.lookup object` | 오브젝트 검색 | 6 | 6 |
| `.lookup quest` | 퀘스트 검색 | 6 | 6 |
| `.lookup skill` | 기술 검색 | 6 | 6 |
| `.lookup spell` | 주문 검색 | 6 | 6 |
| `.lookup spell id` | 주문 ID 검색 | 6 | 6 |
| `.lookup taxinode` | 비행 지점 검색 | 6 | 6 |
| `.lookup tele` | 순간이동 위치 검색 | 6 | 6 |
| `.lookup title` | 칭호 검색 | 6 | 6 |
| `.maxskill` | 숙련도 최대 | 6 | 6 |
| `.mmap` | 이동망 관리 | 7 | 7 |
| `.mmap loadedtiles` | 불러온 이동망 타일 | 7 | 7 |
| `.mmap loc` | 이동망 위치 | 7 | 7 |
| `.mmap path` | 이동 경로 조회 | 7 | 7 |
| `.mmap stats` | 이동망 통계 | 7 | 7 |
| `.mmap testarea` | 이동망 구역 검사 | 7 | 7 |
| `.modify` | 수치 변경 | 5 | 5 |
| `.modify bit` | 필드 비트 변경 | 6 | 6 |
| `.modify currency` | 화폐 변경 | 5 | 5 |
| `.modify drunk` | 취기 변경 | 6 | 6 |
| `.modify energy` | 기력 변경 | 6 | 6 |
| `.modify faction` | 진영 플래그 변경 | 6 | 6 |
| `.modify gender` | 성별 변경 | 6 | 6 |
| `.modify honor` | 명예 변경 | 6 | 6 |
| `.modify hp` | 생명력 변경 | 5 | 5 |
| `.modify mana` | 마나 변경 | 5 | 5 |
| `.modify money` | 소지금 변경 | 5 | 5 |
| `.modify mount` | 탈것 변경 | 6 | 6 |
| `.modify phase` | 위상 변경 | 6 | 6 |
| `.modify rage` | 분노 변경 | 6 | 6 |
| `.modify reputation` | 평판 변경 | 5 | 5 |
| `.modify runicpower` | 룬 마력 변경 | 6 | 6 |
| `.modify scale` | 크기 변경 | 5 | 5 |
| `.modify speed` | 이동 속도 설정 | 4 | 4 |
| `.modify speed all` | 전체 속도 변경 | 6 | 6 |
| `.modify speed backwalk` | 후진 속도 변경 | 6 | 6 |
| `.modify speed fly` | 비행 속도 변경 | 6 | 6 |
| `.modify speed swim` | 수영 속도 변경 | 7 | 7 |
| `.modify speed walk` | 걷기 속도 변경 | 6 | 6 |
| `.modify spell` | 주문 변경 | 6 | 6 |
| `.modify standstate` | 자세 변경 | 6 | 6 |
| `.morph` | 외형 변신 | 6 | 6 |
| `.movegens` | 이동 상태 정보 | 6 | 6 |
| `.mute` | 채팅 금지 | 3 | 3 |
| `.mutelist` | 채팅 금지 목록 | 3 | 3 |
| `.mutelist account` | 계정 채팅 금지 기록 | 4 | 4 |
| `.mutelist character` | 캐릭터 채팅 금지 기록 | 3 | 3 |
| `.nameannounce` | 이름 포함 공지 | 5 | 5 |
| `.nearareatrigger` | 주변 지역 트리거 | 6 | 6 |
| `.neargrave` | 가까운 무덤 | 6 | 6 |
| `.notify` | 화면 알림 | 6 | 6 |
| `.npc` | NPC 관리 | 4 | 4 |
| `.npc info` | NPC 정보 | 4 | 4 |
| `.npc playemote` | NPC 감정 표현 | 6 | 6 |
| `.npc say` | NPC 말하기 | 6 | 6 |
| `.npc textemote` | NPC 감정 문구 | 6 | 6 |
| `.npc whisper` | NPC 귓속말 | 6 | 6 |
| `.npc yell` | NPC 외치기 | 6 | 6 |
| `.pet` | 소환수 관리 | 6 | 6 |
| `.pet create` | 소환수 생성 | 6 | 6 |
| `.pet learn` | 소환수 주문 습득 | 6 | 6 |
| `.pet unlearn` | 소환수 주문 삭제 | 6 | 6 |
| `.pinfo` | 플레이어 정보 | 4 | 4 |
| `.playall` | 전체 소리 재생 | 6 | 6 |
| `.possess` | 대상 조종 | 6 | 6 |
| `.quest` | 퀘스트 관리 | 1 | 1 |
| `.quest add` | 퀘스트 추가 | 5 | 5 |
| `.quest broken` | 오류 퀘스트 관리 | 1 | 1 |
| `.quest broken add` | 오류 퀘스트 추가 | 1 | 1 |
| `.quest broken reload` | 오류 퀘스트 새로고침 | 1 | 1 |
| `.quest broken remove` | 오류 퀘스트 제외 | 1 | 1 |
| `.quest complete` | 퀘스트 조건 완료 | 5 | 5 |
| `.quest remove` | 퀘스트 제거 | 5 | 5 |
| `.quest reward` | 퀘스트 보상 | 6 | 6 |
| `.recall` | 이전 위치 복귀 | 4 | 4 |
| `.removeitem` | 아이템 제거 | 6 | 6 |
| `.repairitems` | 아이템 수리 | 6 | 6 |
| `.replace skill` | 기술 교체 | 8 | 8 |
| `.reset` | 초기화 명령 | 6 | 6 |
| `.reset achievements` | 업적 초기화 | 6 | 6 |
| `.reset all` | 모든 캐릭터 초기화 | 8 | 8 |
| `.reset honor` | 명예 초기화 | 6 | 6 |
| `.reset level` | 레벨 초기화 | 6 | 6 |
| `.reset spells` | 주문 초기화 | 6 | 6 |
| `.reset stats` | 능력치 초기화 | 6 | 6 |
| `.reset talents` | 특성 초기화 | 6 | 6 |
| `.respawn` | 주변 리스폰 | 6 | 6 |
| `.revive` | 부활 | 5 | 5 |
| `.save` | 캐릭터 저장 | 0 | 0 |
| `.saveall` | 전체 저장 | 9 | 9 |
| `.scene` | 장면 관리 | 7 | 7 |
| `.scene cancel` | 장면 취소 | 7 | 7 |
| `.scene debug` | 장면 디버그 | 7 | 7 |
| `.scene play` | 장면 재생 | 7 | 7 |
| `.scene play package` | 장면 묶음 재생 | 7 | 7 |
| `.send items` | 아이템 우편 | 5 | 5 |
| `.send mail` | 우편 발송 | 5 | 5 |
| `.send message` | 플레이어 메시지 | 6 | 6 |
| `.send money` | 골드 우편 | 5 | 5 |
| `.server` | 서버 관리 | 0 | 0 |
| `.server info` | 서버 정보 | 0 | 0 |
| `.server motd` | 접속 공지 | 5 | 5 |
| `.server stats mapupdate` | 지도 갱신 통계 | 8 | 8 |
| `.setskill` | 숙련도 지정 | 6 | 6 |
| `.showarea` | 지역 공개 | 6 | 6 |
| `.spectate` | 관전 관리 | 6 | 6 |
| `.spectate restoreviewpoint` | 관전 시점 복원 | 6 | 6 |
| `.spectate setviewpoint` | 관전 시점 설정 | 6 | 6 |
| `.summon` | 대상 소환 | 4 | 4 |
| `.tele` | 지정 장소 이동 | 4 | 4 |
| `.tele group` | 파티 장소 이동 | 4 | 4 |
| `.tele name` | 플레이어 장소 이동 | 4 | 4 |
| `.ticket` | 문의 관리 | 6 | 6 |
| `.ticket assign` | 문의 배정 | 6 | 6 |
| `.ticket close` | 문의 닫기 | 6 | 6 |
| `.ticket closedlist` | 종료된 문의 | 6 | 6 |
| `.ticket comment` | 문의 메모 | 6 | 6 |
| `.ticket list` | 문의 목록 | 6 | 6 |
| `.ticket onlinelist` | 접속자 문의 | 6 | 6 |
| `.ticket unassign` | 문의 배정 해제 | 6 | 6 |
| `.ticket viewid` | 번호로 문의 조회 | 6 | 6 |
| `.ticket viewname` | 이름으로 문의 조회 | 6 | 6 |
| `.titles add` | 칭호 추가 | 6 | 6 |
| `.titles current` | 현재 칭호 변경 | 6 | 6 |
| `.titles remove` | 칭호 제거 | 6 | 6 |
| `.titles set mask` | 칭호 마스크 설정 | 6 | 6 |
| `.unaura` | 오라 제거 | 6 | 6 |
| `.unbindsight` | 시야 공유 해제 | 6 | 6 |
| `.unlearn` | 주문 삭제 | 7 | 7 |
| `.unmute` | 채팅 금지 해제 | 3 | 3 |
| `.unpossess` | 대상 조종 해제 | 6 | 6 |
| `.unstuck` | 캐릭터 탈출 | 4 | 4 |
| `.wchange` | 날씨 변경 | 6 | 6 |
| `.whispers` | 귓속말 설정 | 4 | 4 |
| `.wp event` | 경로 이벤트 | 6 | 6 |
| `.wpgps` | 경로 좌표 기록 | 7 | 7 |
