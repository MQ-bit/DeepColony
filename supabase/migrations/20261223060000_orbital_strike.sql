-- 긴급 사격을 궤도 폭격으로 바꾸면서 반경을 넓힌다. 피해는 기지 화력에 비례하고 표의 값은 최솟값이다
update public.game_settings set value = 7 where key = 'emergencyRadius';
