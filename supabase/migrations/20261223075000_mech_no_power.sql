-- 메카는 전력을 쓰지 않는다. 값만 바꾸므로 예전 빌드도 그대로 로그인된다
update public.mech_stats set power = 0 where type in ('Kestrel', 'Bastion', 'Cinder');
