-- The server uses three fixed auctioneer spawn numbers for the bot (Alliance 79707, Horde 4656, Neutral 23442).
-- Point them at real auctioneers: Chilton (Stormwind), Drezmit (Orgrimmar), Beardo (Gadgetzan). Safe to run twice.
SET @new := (SELECT GREATEST(MAX(guid)+1, 10253852) FROM creature);
SET @mob := (SELECT COUNT(*) FROM creature WHERE guid=79707 AND id=16156);
UPDATE linked_respawn SET guid=@new WHERE guid=79707 AND @mob=1;
UPDATE linked_respawn SET linkedGuid=@new WHERE linkedGuid=79707 AND @mob=1;
UPDATE creature SET guid=@new WHERE guid=79707 AND id=16156;
UPDATE creature SET guid=79707 WHERE guid=9857813 AND id=8670;
UPDATE creature SET guid=4656 WHERE guid=10021066 AND id=44866;
UPDATE creature SET guid=23442 WHERE guid=9917934 AND id=8661;
