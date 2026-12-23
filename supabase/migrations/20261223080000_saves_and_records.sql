-- 진행 중인 판과 최고 기록. 게임은 표를 직접 만지지 못하고 아래 함수만 부른다
begin;

create table public.saves (
  id uuid primary key references public.profiles (id) on delete cascade,
  version integer not null,
  state json not null check (octet_length(state::text) <= 1000000),
  saved_at timestamptz not null default now()
);

create table public.records (
  id uuid primary key references public.profiles (id) on delete cascade,
  survived real not null check (survived > 0),
  achieved_at timestamptz not null default now()
);

create index records_survived_idx on public.records (survived desc, achieved_at);

alter table public.saves enable row level security;
revoke all on public.saves from anon, authenticated;
alter table public.records enable row level security;
revoke all on public.records from anon, authenticated;

-- state를 주면 판을 저장하고, 주지 않으면 진 것이라 저장을 지운다. 어느 쪽이든 더 오래 버텼으면 기록을 고친다
create function public.save_run(survived real, version integer default null, state json default null) returns void
language plpgsql security definer set search_path = '' as $$
declare
  me uuid := auth.uid();
  joined timestamptz;
begin
  select p.created_at into joined from public.profiles p where p.id = me;
  if joined is null then
    raise exception 'no profile';
  end if;
  -- 브라우저가 보낸 값이라 다 믿을 수는 없다. 가입한 뒤 내내 2배속으로 해도 안 되는 시간만 거른다
  if save_run.survived > extract(epoch from now() - joined) * 2 + 60 then
    raise exception 'survived is too long';
  end if;

  if save_run.state is null then
    delete from public.saves s where s.id = me;
  else
    insert into public.saves as s (id, version, state) values (me, save_run.version, save_run.state)
    on conflict (id) do update set version = excluded.version, state = excluded.state, saved_at = now();
  end if;

  if save_run.survived > 0 then
    insert into public.records as r (id, survived) values (me, save_run.survived)
    on conflict (id) do update set survived = excluded.survived, achieved_at = now()
    where r.survived < excluded.survived;
  end if;
end;
$$;
revoke execute on function public.save_run(real, integer, json) from public, anon;
grant execute on function public.save_run(real, integer, json) to authenticated;

-- 저장이 없으면 빈 객체를 돌려준다
create function public.load_run() returns json
language sql stable security definer set search_path = '' as $$
  select coalesce((select json_build_object('version', s.version, 'state', s.state) from public.saves s where s.id = auth.uid()), '{}'::json);
$$;
revoke execute on function public.load_run() from public, anon;
grant execute on function public.load_run() to authenticated;

-- 닉네임과 시간만 내보낸다. 로그인하기 전 시작 화면에서도 본다
create function public.top_records() returns json
language sql stable security definer set search_path = '' as $$
  select json_build_object('rows', coalesce(
    json_agg(json_build_object('nickname', t.nickname, 'survived', t.survived) order by t.survived desc, t.achieved_at), '[]'::json))
  from (
    select p.nickname, r.survived, r.achieved_at
    from public.records r join public.profiles p on p.id = r.id
    order by r.survived desc, r.achieved_at
    limit 10
  ) t;
$$;
revoke execute on function public.top_records() from public;
grant execute on function public.top_records() to anon, authenticated;

commit;
