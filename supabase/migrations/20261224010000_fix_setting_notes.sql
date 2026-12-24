-- 설명만 실제 쓰임에 맞춘다. 값은 그대로라 게임에는 영향이 없다
update public.game_settings set note = '추락선 칸을 개척하면 돌려받는 개척 비용의 비율' where key = 'salvageFraction';
update public.game_settings set note = '엔지니어 한 기가 시설을 초당 고치는 체력' where key = 'structureRepairHps';
