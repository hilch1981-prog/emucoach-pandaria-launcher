-- Spread about 300 bots over every bot zone (original: only zone 10 Duskwood was always on).
CREATE TABLE IF NOT EXISTS playerbot_zone_original AS SELECT * FROM playerbot_zone;
UPDATE playerbot_zone SET force_enable=1, min_player_amount=2, max_player_amount=4 WHERE zone_type_flags=1;
UPDATE playerbot_zone SET min_player_amount=4, max_player_amount=6 WHERE zone_type_flags=1 AND max_level<=10 AND min_level>=4;
UPDATE playerbot_zone SET force_enable=1 WHERE zone_type_flags IN (16,32);
