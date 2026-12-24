-- 적은 많이 오고 하나하나는 약해진다. 마리 수와 체력이 한 벌이라 일부만 바뀌면 판이 무너지므로, 직접 고친 값도 함께 덮는다
begin;

update public.game_settings set value = 8 where key = 'waveCount';
update public.game_settings set value = 7 where key = 'waveCountPerMinute';
update public.game_settings set value = 80 where key = 'waveCountMax';
update public.game_settings set value = 0.2 where key = 'spawnInterval';
update public.game_settings set value = 3.5 where key = 'waveHp';
update public.game_settings set value = 1.06 where key = 'monsterDamageGrowth';
update public.game_settings set value = 1 where key = 'scoutDamage';

update public.monster_stats set dps = 0.5 where type = 'Nibbler';
update public.monster_stats set "hpMul" = 3, share = 0.07 where type = 'Spitter';
update public.monster_stats set "hpMul" = 12, share = 0.02 where type = 'Stomper';
update public.monster_stats set "hpMul" = 2.5, share = 0.05 where type = 'Flapper';

commit;
