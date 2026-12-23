-- 메카는 전력을 쓰지 않는다. 예전 빌드는 전력이 모자랄 때 소모량이 0인 메카부터 끄므로 새 빌드를 올린 뒤에 실행한다
update public.mech_stats set power = 0 where type in ('Kestrel', 'Bastion', 'Cinder');
