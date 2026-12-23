-- 박격포를 넣는다. 박격포가 들어간 빌드와 함께 적용해야 한다.

begin;

alter table public.building_stats drop constraint building_stats_type_check;
alter table public.building_stats add constraint building_stats_type_check
  check (type in ('Gun', 'Solar', 'Cooler', 'Radar', 'RepairBay', 'Depot', 'LandingPad', 'Battery', 'Relay', 'Hq', 'Mortar'));

alter table public.building_stats add column "splash" real not null default 0 check ("splash" >= 0);
alter table public.building_stats add column "reload" real not null default 0 check ("reload" >= 0);
alter table public.building_stats add column "minRange" real not null default 0 check ("minRange" >= 0);

insert into public.building_stats (type, ore, power, hp, "buildTime", "upgradeOre", "upgradeCrystal", "upgradePower", range, dps, "upgradeDps", "splash", "reload", "minRange") values
  ('Mortar', 150, 3, 100, 8, 120, 3, 1, 45, 6, 9, 4, 8, 10);

commit;
