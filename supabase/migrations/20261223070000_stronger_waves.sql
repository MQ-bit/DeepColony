-- 인구와 화력이 는 만큼 적의 체력도 더 빨리 키운다. 직접 고친 값은 건드리지 않는다
update public.game_settings set value = 1.3 where key = 'waveHpGrowth' and value = 1.25;
