-- 이 폴더의 SQL은 파일 이름 순서대로 Supabase SQL Editor에서 실행한다.
-- 확인 메일은 SQL로 끌 수 없다: Authentication > Sign In / Providers > Email > Confirm email

create table public.profiles (
  id uuid primary key references auth.users (id) on delete cascade,
  nickname text not null check (nickname ~ '^[가-힣A-Za-z0-9_]{2,12}$'),
  created_at timestamptz not null default now()
);

create unique index profiles_nickname_key on public.profiles (lower(nickname));

alter table public.profiles enable row level security;
revoke all on public.profiles from anon, authenticated;
grant select on public.profiles to authenticated;

create policy "read own profile" on public.profiles
  for select to authenticated using ((select auth.uid()) = id);

-- 가입과 닉네임 등록을 한 트랜잭션으로 묶는다. 닉네임이 겹치면 가입도 취소된다
create function public.handle_new_user() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
  insert into public.profiles (id, nickname)
  values (new.id, new.raw_user_meta_data ->> 'nickname');
  return new;
end;
$$;
revoke execute on function public.handle_new_user() from public, anon, authenticated;

create trigger on_auth_user_created
  after insert on auth.users
  for each row execute function public.handle_new_user();

-- 가입 전에는 profiles를 읽을 수 없어서 겹치는지만 알려 준다
create function public.nickname_taken(name text) returns boolean
language sql stable security definer set search_path = '' as $$
  select exists (select 1 from public.profiles where lower(nickname) = lower(name));
$$;
revoke execute on function public.nickname_taken(text) from public, authenticated;
grant execute on function public.nickname_taken(text) to anon;
