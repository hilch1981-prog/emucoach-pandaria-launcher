-- 주술사 치유(8004)와 성기사 구원의 손길(1038)의 기술 종류가 0으로 적혀 있어 서버가 만들지 못하던 것
UPDATE playerbot_action SET action_type=1 WHERE id=708 AND action_param1=8004 AND action_type=0;
UPDATE playerbot_action SET action_type=1, target_type=0 WHERE id=26302 AND action_param1=8004 AND action_type=0;
UPDATE playerbot_action SET action_type=1, action_param2=1, action_flags=1 WHERE id IN (27018,27019) AND action_param1=1038 AND action_type=0;
