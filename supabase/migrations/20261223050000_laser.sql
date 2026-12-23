-- 레이저포를 넣는다. 레이저포가 들어간 빌드와 함께 적용해야 한다.

begin;

alter table public.building_stats drop constraint building_stats_type_check;
alter table public.building_stats add constraint building_stats_type_check
  check (type in ('Gun', 'Solar', 'Cooler', 'Radar', 'RepairBay', 'Depot', 'LandingPad', 'Battery', 'Relay', 'Hq', 'Mortar', 'Laser'));

alter table public.building_stats add column "chargeCapacity" real not null default 0 check ("chargeCapacity" >= 0);
alter table public.building_stats add column "chargeUse" real not null default 0 check ("chargeUse" >= 0);

insert into public.building_stats (type, ore, power, hp, "buildTime", "upgradeOre", "upgradeCrystal", "upgradePower", range, dps, "upgradeDps", "chargeCapacity", "chargeUse") values
  ('Laser', 150, 0, 100, 8, 120, 3, 0, 16, 24, 36, 40, 4);

commit;
