-- 결정 제조와 끝없는 채굴에 맞춰 기획 표를 고친다.

begin;

delete from public.game_settings where key in ('groundTime', 'veinGroundTime', 'crystalGround', 'groundSpread');

insert into public.game_settings (key, value, note) values
  ('crystalCraftOre', 200, '결정 한 묶음을 제조하는 광물'),
  ('crystalCraftMul', 1.1, '제조할 때마다 광물 값에 곱하는 수'),
  ('crystalCraftCount', 5, '한 묶음의 결정 수');

-- 대시보드에서 이미 고친 값은 그대로 둔다
update public.game_settings set value = 4 where key = 'rankOreMul' and value = 3;
update public.game_settings set value = 1.25 where key = 'waveHpGrowth' and value = 1.15;

alter table public.miner_stats drop column "upgradeYieldMul";

commit;
