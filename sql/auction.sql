-- Auction house bot: seller/buyer character (stock character, never played) and stock levels.
SET NAMES utf8mb4;
CREATE TABLE IF NOT EXISTS auctionhousebot_en AS SELECT * FROM auctionhousebot;
UPDATE characters SET name='경매상인' WHERE guid=43566 AND account=3 AND name='Menandros';
UPDATE auctionhousebot SET minitems=600, maxitems=800, buyerbiddinginterval=1, buyerbidsperinterval=3 WHERE auctionhouse IN (2,6,7);
