-- 폭격 반경, 엔지니어 생산 시간, 격납고 인구를 늘린다. 값만 바꾸므로 예전 빌드도 그대로 로그인된다
begin;

update public.game_settings set value = 7, note = '궤도 폭격 반경' where key = 'emergencyRadius';
update public.game_settings set note = '궤도 폭격 최소 피해' where key = 'emergencyDamage';
update public.game_settings set note = '궤도 폭격 대기(초)' where key = 'emergencyCooldown';
update public.game_settings set value = 6, note = '엔지니어 생산 시간(초)' where key = 'crewTime';
update public.building_stats set "crewCap" = 10 where type = 'LandingPad';

commit;
