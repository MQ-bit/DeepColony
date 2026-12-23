-- 기획 수치 표. 열 이름은 C# 필드 이름과 같다(대문자가 있어 따옴표가 필요하다).
-- 여기 값은 처음 한 번 넣는 값이고, 그 뒤로는 대시보드에서 고친 값이 최종이다.

begin;

create table public.hq_stats (
  id integer primary key default 1 check (id = 1),
  hp real not null default 0 check (hp > 0),
  power integer not null default 0 check (power >= 0),
  "powerRange" real not null default 0 check ("powerRange" >= 0),
  dps real not null default 0 check (dps >= 0),
  range real not null default 0 check (range >= 0)
);

insert into public.hq_stats (id, hp, power, "powerRange", dps, range) values
  (1, 300, 6, 24, 3, 8.5);

create table public.building_stats (
  type text primary key check (type in ('Gun', 'Solar', 'Cooler', 'Radar', 'RepairBay', 'Depot', 'LandingPad', 'Battery', 'Relay', 'Hq')),
  ore real not null default 0 check (ore >= 0),
  power integer not null default 0 check (power >= 0),
  hp real not null default 0 check (hp > 0),
  "buildTime" real not null default 0 check ("buildTime" > 0),
  "upgradeOre" real not null default 0 check ("upgradeOre" >= 0),
  "upgradeCrystal" integer not null default 0 check ("upgradeCrystal" >= 0),
  "upgradePower" integer not null default 0 check ("upgradePower" >= 0),
  "powerRange" real not null default 0 check ("powerRange" >= 0),
  range real not null default 0 check (range >= 0),
  dps real not null default 0 check (dps >= 0),
  "upgradeDps" real not null default 0 check ("upgradeDps" >= 0),
  "solarDay" integer not null default 0 check ("solarDay" >= 0),
  "solarNight" integer not null default 0 check ("solarNight" >= 0),
  "batteryCapacity" real not null default 0 check ("batteryCapacity" >= 0),
  "batteryOutput" integer not null default 0 check ("batteryOutput" >= 0),
  "noiseCut" real not null default 0 check ("noiseCut" >= 0),
  "alarmBonus" real not null default 0 check ("alarmBonus" >= 0),
  "repairHps" real not null default 0 check ("repairHps" >= 0),
  "digSpeed" real not null default 0 check ("digSpeed" >= 0),
  "crewCap" integer not null default 0 check ("crewCap" >= 0)
);

insert into public.building_stats (type, ore, power, hp, "buildTime", "upgradeOre", "upgradeCrystal", "upgradePower", "powerRange", range, dps, "upgradeDps", "solarDay", "solarNight", "batteryCapacity", "batteryOutput", "noiseCut", "alarmBonus", "repairHps", "digSpeed", "crewCap") values
  ('Gun', 100, 2, 80, 5.7, 75, 2, 1, 0, 12, 8, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0),
  ('Solar', 50, 0, 80, 7.1, 90, 0, 0, 14, 0, 0, 0, 4, 1, 0, 0, 0, 0, 0, 0, 0),
  ('Cooler', 125, 1, 170, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0.15, 0, 0, 0, 0),
  ('Radar', 100, 1, 40, 3.6, 0, 0, 0, 0, 60, 0, 0, 0, 0, 0, 0, 0, 5, 0, 0, 0),
  ('RepairBay', 150, 2, 250, 8.6, 0, 0, 0, 0, 6, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0),
  ('Depot', 150, 1, 150, 9.3, 0, 0, 0, 0, 14, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1.3, 0),
  ('LandingPad', 100, 1, 80, 4.3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4),
  ('Battery', 50, 0, 80, 3.6, 0, 0, 0, 14, 0, 0, 0, 0, 0, 160, 3, 0, 0, 0, 0, 0),
  ('Relay', 20, 0, 30, 4, 0, 0, 0, 16, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
  ('Hq', 400, 0, 300, 14.2, 0, 0, 0, 24, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

create table public.miner_stats (
  type text primary key check (type in ('Miner', 'CrystalMiner')),
  ore real not null default 0 check (ore >= 0),
  power integer not null default 0 check (power >= 0),
  hp real not null default 0 check (hp > 0),
  "buildTime" real not null default 0 check ("buildTime" > 0),
  "crystalInterval" real not null default 0 check ("crystalInterval" > 0),
  "upgradeOre" real not null default 0 check ("upgradeOre" >= 0),
  "upgradePower" integer not null default 0 check ("upgradePower" >= 0),
  "upgradeOutputMul" real not null default 0 check ("upgradeOutputMul" >= 0),
  "upgradeNoiseMul" real not null default 0 check ("upgradeNoiseMul" >= 0),
  "upgradeYieldMul" real not null default 0 check ("upgradeYieldMul" >= 0)
);

insert into public.miner_stats (type, ore, power, hp, "buildTime", "crystalInterval", "upgradeOre", "upgradePower", "upgradeOutputMul", "upgradeNoiseMul", "upgradeYieldMul") values
  ('Miner', 75, 2, 100, 4.3, 30, 60, 1, 2, 2, 1.5),
  ('CrystalMiner', 75, 3, 100, 4.3, 5, 0, 0, 0, 0, 0);

create table public.mech_stats (
  type text primary key check (type in ('Kestrel', 'Bastion', 'Cinder')),
  ore real not null default 0 check (ore >= 0),
  crystal integer not null default 0 check (crystal >= 0),
  crew integer not null default 0 check (crew >= 0),
  power integer not null default 0 check (power >= 0),
  "buildTime" real not null default 0 check ("buildTime" > 0),
  hp real not null default 0 check (hp > 0),
  dps real not null default 0 check (dps >= 0),
  range real not null default 0 check (range >= 0),
  splash real not null default 0 check (splash >= 0),
  block real not null default 0 check (block >= 0),
  speed real not null default 0 check (speed > 0),
  radius real not null default 0 check (radius > 0)
);

insert into public.mech_stats (type, ore, crystal, crew, power, "buildTime", hp, dps, range, splash, block, speed, radius) values
  ('Kestrel', 70, 0, 1, 1, 8, 40, 6, 9, 0, 0, 4.5, 0.85),
  ('Bastion', 100, 0, 2, 2, 12, 240, 6, 4, 0, 3, 4.5, 1.2),
  ('Cinder', 130, 3, 2, 2, 12, 80, 14, 7, 3.5, 0, 4.5, 1);

create table public.monster_stats (
  type text primary key check (type in ('Nibbler', 'Spitter', 'Stomper', 'Flapper')),
  "hpMul" real not null default 0 check ("hpMul" > 0),
  speed real not null default 0 check (speed > 0),
  dps real not null default 0 check (dps >= 0),
  range real not null default 0 check (range >= 0),
  crystals integer not null default 0 check (crystals >= 0),
  share real not null default 0 check (share >= 0),
  "shareFrom" integer not null default 0 check ("shareFrom" >= 0)
);

insert into public.monster_stats (type, "hpMul", speed, dps, range, crystals, share, "shareFrom") values
  ('Nibbler', 1, 2, 2, 1.2, 0, 0, 1),
  ('Spitter', 1.25, 1.6, 3, 7, 1, 0.3, 2),
  ('Stomper', 5, 1.2, 8, 2.8, 2, 0.1, 3),
  ('Flapper', 0.9, 2.4, 2.5, 4, 1, 0.2, 3);

create table public.research_stats (
  type text primary key check (type in ('Mining', 'Turret', 'Mech', 'Armor', 'Work', 'Solar', 'Barrage', 'Bounty')),
  step real not null default 0 check (step > 0),
  "unlockRank" integer not null default 0 check ("unlockRank" >= 0)
);

insert into public.research_stats (type, step, "unlockRank") values
  ('Mining', 0.25, 0),
  ('Turret', 0.25, 0),
  ('Mech', 0.25, 0),
  ('Armor', 0.25, 0),
  ('Work', 0.25, 1),
  ('Solar', 0.25, 2),
  ('Barrage', 0.5, 3),
  ('Bounty', 0.25, 4);

create table public.tier_stats (
  tier integer primary key check (tier between 0 and 2),
  "oreRate" real not null default 0 check ("oreRate" > 0),
  noise real not null default 0 check (noise > 0),
  "claimCost" real not null default 0 check ("claimCost" >= 0),
  "claimDefenses" integer not null default 0 check ("claimDefenses" >= 0)
);

insert into public.tier_stats (tier, "oreRate", noise, "claimCost", "claimDefenses") values
  (0, 2, 1, 0, 0),
  (1, 4, 1.5, 160, 1),
  (2, 8, 2, 400, 3);

-- 0이면 나눗셈이나 반복이 깨질 수 있는 값은 0을 막는다
create table public.game_settings (
  key text primary key,
  value double precision not null,
  note text not null default '',
  check (value > 0 or (value = 0 and key in ('startOre', 'startCrew', 'freeCrew', 'crewPower', 'researchFreeLevels', 'researchCrystalStep', 'rocksPerRegion', 'veinsPerRegion', 'crystalMinTier', 'groundSpread', 'salvageFraction', 'maxExtraScouts', 'waveReward', 'waveRewardSeconds', 'structureRepairHps', 'clockGrace', 'waveCountPerMinute', 'disasterFromDefense', 'disasterWarn', 'nightWarn', 'crewCost', 'repairCost', 'scoutDamage', 'spawnSpread', 'spawnMargin')))
);

insert into public.game_settings (key, value, note) values
  ('researchCost', 80, '업그레이드 첫 단계 광물'),
  ('researchCostMul', 1.5, '단계마다 광물 값에 곱하는 수'),
  ('researchFreeLevels', 3, '이 단계까지는 광물만 든다'),
  ('researchCrystalStep', 5, '그 뒤 단계마다 더 드는 결정'),
  ('rankOre', 500, '채굴 등급 1에 필요한 누적 채굴량'),
  ('rankOreMul', 3, '다음 등급마다 필요량에 곱하는 수'),
  ('rankBonus', 1.25, '등급마다 광물에 곱하는 수'),
  ('startOre', 75, '시작 광물'),
  ('rocksPerRegion', 10, '구역마다 지표 돌 수'),
  ('rockOre', 30, '돌 하나의 광물'),
  ('rockRate', 0.6, '로봇이 돌에서 초당 캐는 광물'),
  ('dayLength', 120, '낮 길이(초)'),
  ('nightLength', 40, '밤 길이(초)'),
  ('nightWarn', 10, '밤 예고(초 전)'),
  ('veinsPerRegion', 3, '구역마다 광맥 수'),
  ('crystalMinTier', 2, '결정맥이 생기는 최소 구역 등급'),
  ('groundTime', 120, '일반 땅 한 자리를 다 캐는 시간(초)'),
  ('veinGroundTime', 300, '광맥 한 자리를 다 캐는 시간(초)'),
  ('crystalGround', 40, '결정맥 한 자리의 결정 수'),
  ('groundSpread', 0.3, '자리마다 매장량이 달라지는 비율'),
  ('veinBonus', 1.5, '광맥 생산 배수'),
  ('oreBeltBonus', 1.8, '광석 지대 생산 배수'),
  ('ridgeNoiseScale', 0.75, '능선 구역 진동 배수'),
  ('salvageFraction', 0.25, '철거할 때 돌려받는 비율'),
  ('sightRange', 18, '아군이 적을 알아보는 거리'),
  ('startCrew', 3, '시작 로봇 수'),
  ('baseCrewCap', 6, '기본 인구 상한'),
  ('crewCost', 50, '로봇 광물'),
  ('crewTime', 12, '로봇 생산 시간(초)'),
  ('crewQueueMax', 5, '로봇 예약 최대 수'),
  ('freeCrew', 3, '전력 없이 움직이는 로봇 수'),
  ('crewPower', 1, '그 뒤 로봇 하나가 쓰는 전력'),
  ('mechQueueMax', 3, '메카 예약 최대 수'),
  ('repairCost', 35, '본부 수리 광물'),
  ('repairHp', 45, '본부 수리로 차는 체력'),
  ('repairCooldown', 15, '본부 수리 대기(초)'),
  ('emergencyDamage', 12, '긴급 사격 피해'),
  ('emergencyCooldown', 20, '긴급 사격 대기(초)'),
  ('emergencyRadius', 4, '긴급 사격 반경'),
  ('workerSpeed', 4.2, '로봇 걷는 속도'),
  ('alarmThreshold', 100, '경보가 울리는 진동'),
  ('envAlarmTime', 120, '진동이 없어도 경보가 울리는 시간(초)'),
  ('alarmDuration', 15, '경보 길이(초)'),
  ('maintenanceDuration', 15, '정비 시간(초)'),
  ('maxExtraScouts', 3, '추가 정찰병 최대 수'),
  ('extraScoutMinActive', 5, '추가 정찰병 계산에 쓰는 최소 가동 시간(초)'),
  ('waveReward', 30, '방어 보상 광물'),
  ('waveRewardSeconds', 20, '방어 보상에 더하는 수입(초)'),
  ('monsterHqRange', 3, '본부를 때리는 거리. 본부 포 사거리보다 짧아야 한다'),
  ('structureRepairHps', 2, '시설이 초당 회복하는 체력'),
  ('spawnMargin', 5, '적이 나오는 가장자리 여유'),
  ('approachSpeed', 8, '적 접근 속도'),
  ('spawnSpread', 10, '적이 나오는 폭'),
  ('scoutDamage', 5, '정찰병 피해'),
  ('spawnInterval', 1.5, '적이 나오는 간격(초)'),
  ('clockGrace', 60, '침공 시계가 저절로 도는 시각(초)'),
  ('waveHp', 12, '침공 기본 체력'),
  ('waveHpGrowth', 1.15, '1분마다 체력에 곱하는 수'),
  ('combatLimit', 90, '전투가 이보다 길면 다음 경보(초)'),
  ('waveCount', 5, '침공 기본 마릿수'),
  ('waveCountPerMinute', 1, '1분마다 느는 마릿수'),
  ('waveCountMax', 20, '침공 마릿수 상한'),
  ('disasterFromDefense', 2, '재난이 시작되는 방어 횟수'),
  ('disasterDelay', 25, '재난까지 시간(초)'),
  ('disasterDuration', 20, '재난 길이(초)'),
  ('disasterWarn', 10, '재난 예고(초)'),
  ('disasterNoiseMul', 2, '재난 중 진동 배수');

-- 게임은 로그인한 뒤 읽기만 한다. 고치는 일은 대시보드에서 한다
alter table public.hq_stats enable row level security;
revoke all on public.hq_stats from anon, authenticated;
grant select on public.hq_stats to authenticated;
create policy "read" on public.hq_stats for select to authenticated using (true);
alter table public.building_stats enable row level security;
revoke all on public.building_stats from anon, authenticated;
grant select on public.building_stats to authenticated;
create policy "read" on public.building_stats for select to authenticated using (true);
alter table public.miner_stats enable row level security;
revoke all on public.miner_stats from anon, authenticated;
grant select on public.miner_stats to authenticated;
create policy "read" on public.miner_stats for select to authenticated using (true);
alter table public.mech_stats enable row level security;
revoke all on public.mech_stats from anon, authenticated;
grant select on public.mech_stats to authenticated;
create policy "read" on public.mech_stats for select to authenticated using (true);
alter table public.monster_stats enable row level security;
revoke all on public.monster_stats from anon, authenticated;
grant select on public.monster_stats to authenticated;
create policy "read" on public.monster_stats for select to authenticated using (true);
alter table public.research_stats enable row level security;
revoke all on public.research_stats from anon, authenticated;
grant select on public.research_stats to authenticated;
create policy "read" on public.research_stats for select to authenticated using (true);
alter table public.tier_stats enable row level security;
revoke all on public.tier_stats from anon, authenticated;
grant select on public.tier_stats to authenticated;
create policy "read" on public.tier_stats for select to authenticated using (true);
alter table public.game_settings enable row level security;
revoke all on public.game_settings from anon, authenticated;
grant select on public.game_settings to authenticated;
create policy "read" on public.game_settings for select to authenticated using (true);

-- 표 전체를 한 번에 돌려준다. JsonUtility는 맨 바깥이 배열인 JSON을 읽지 못한다
create function public.game_tables() returns json
language sql stable set search_path = '' as $$
  select json_build_object(
    'hq', (select json_agg(t) from public.hq_stats t),
    'buildings', (select json_agg(t) from public.building_stats t),
    'miners', (select json_agg(t) from public.miner_stats t),
    'mechs', (select json_agg(t) from public.mech_stats t),
    'monsters', (select json_agg(t) from public.monster_stats t),
    'research', (select json_agg(t) from public.research_stats t),
    'tiers', (select json_agg(t) from public.tier_stats t),
    'settings', (select json_agg(t) from public.game_settings t)
  );
$$;
revoke execute on function public.game_tables() from public, anon;
grant execute on function public.game_tables() to authenticated;

commit;
