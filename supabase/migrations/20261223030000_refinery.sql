-- 채굴 가속기(Depot)를 결정 정제소로 바꾸고, 결정 제조 수치를 지우고, 몬스터 피해 증가를 넣는다. 정제소가 들어간 빌드와 함께 적용해야 한다.

begin;

alter table public.building_stats add column "crystalOre" real not null default 0 check ("crystalOre" >= 0);
alter table public.building_stats add column "crystalInterval" real not null default 0 check ("crystalInterval" >= 0);
alter table public.building_stats drop column "digSpeed";

update public.building_stats
  set power = 2, range = 0, "upgradeOre" = 150, "upgradePower" = 1, "crystalOre" = 40, "crystalInterval" = 10
  where type = 'Depot';

delete from public.game_settings where key in ('crystalCraftOre', 'crystalCraftMul', 'crystalCraftCount');

insert into public.game_settings (key, value, note) values
  ('monsterDamageGrowth', 1.05, '1분마다 몬스터 피해에 곱하는 수');

commit;
