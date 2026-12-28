-- Two bot guilds. Bots join guild 1 (Alliance) or guild 2 (Horde) by themselves when they log in.
SET NAMES utf8mb4;
SET @a=43777, @h=43654;
START TRANSACTION;
INSERT INTO guild (guildid,name,leaderguid,EmblemStyle,EmblemColor,BorderStyle,BorderColor,BackgroundColor,info,motd,createdate,BankMoney,level,experience) VALUES
(1,'판다리아의안개',@a,20,14,2,4,30,'얼라이언스 길드입니다.','판다리아의안개에 오신 것을 환영합니다!',UNIX_TIMESTAMP(),0,1,0),
(2,'강철호드',@h,40,14,3,0,5,'호드 길드입니다.','강철호드에 오신 것을 환영합니다!',UNIX_TIMESTAMP(),0,1,0);
INSERT INTO guild_rank (guildid,rindex,rid,rname,rights,BankMoneyPerDay) VALUES
(1,0,0,'길드장',14548927,4294967295),
(1,1,1,'부길드장',14548927,0),
(1,2,2,'고참',67,0),
(1,3,3,'길드원',67,0),
(1,4,4,'새내기',67,0),
(2,0,0,'길드장',14548927,4294967295),
(2,1,1,'부길드장',14548927,0),
(2,2,2,'고참',67,0),
(2,3,3,'길드원',67,0),
(2,4,4,'새내기',67,0);
INSERT INTO guild_member (guildid,guid,`rank`) VALUES (1,@a,0),(2,@h,0);
COMMIT;
