-- Ötüken on Supabase: profiles (username, avatar, role) and feedback.
-- Run once in the Supabase SQL editor. Row-level security keeps the public anon key safe:
-- players read profiles and edit only their own name and avatar; only admins change roles.

create type public.user_role as enum ('player', 'developer', 'maintainer', 'admin');

create table public.profiles (
  id         uuid primary key references auth.users on delete cascade,
  username   text unique check (char_length(username) between 3 and 20
                                and username ~ '^[A-Za-z0-9_ÇĞİÖŞÜçğıöşü]+$'),
  avatar     int  not null default 0 check (avatar between 0 and 63),
  role       public.user_role not null default 'player',
  name_changed_at timestamptz,
  created_at timestamptz not null default now()
);
alter table public.profiles enable row level security;

create policy "profiles are readable" on public.profiles for select using (true);
create policy "own profile is editable" on public.profiles for update
  using (auth.uid() = id) with check (auth.uid() = id);

-- players may not raise their own role: only an admin's change to role goes through
create function public.guard_role() returns trigger language plpgsql set search_path = public as $$
begin
  -- the dashboard SQL editor and service role run outside the API roles and may set any role
  if new.role <> old.role and current_user in ('anon', 'authenticated') and not exists (
      select 1 from public.profiles where id = auth.uid() and role = 'admin') then
    raise exception 'only admins change roles';
  end if;
  if new.username is distinct from old.username then
    if old.name_changed_at is not null and old.name_changed_at > now() - interval '7 days' then
      raise exception 'username can change once a week';
    end if;
    new.name_changed_at := now();
  end if;
  return new;
end $$;
create trigger guard_role before update on public.profiles
  for each row execute function public.guard_role();

-- roles waiting for an email to sign up; filled by hand in the SQL editor, never readable from the API
create table public.pending_roles (
  email text primary key,
  role  public.user_role not null
);
alter table public.pending_roles enable row level security;

-- a profile for every new account, with a pending role if one waits for its email
create function public.new_profile() returns trigger language plpgsql security definer set search_path = public as $$
begin
  insert into public.profiles (id, role) values (new.id,
    coalesce((select role from public.pending_roles where lower(email) = lower(new.email)), 'player'));
  delete from public.pending_roles where lower(email) = lower(new.email);
  return new;
end $$;
create trigger on_auth_user_created after insert on auth.users
  for each row execute function public.new_profile();

create table public.feedback (
  id         bigint generated always as identity primary key,
  user_id    uuid default auth.uid() references auth.users on delete set null,
  kind       text not null check (kind in ('bug', 'idea', 'other')),
  rating     int  not null default 0 check (rating between 0 and 5),
  text       text not null default '' check (char_length(text) <= 4000),
  info       jsonb,
  created_at timestamptz not null default now()
);
alter table public.feedback enable row level security;
create policy "anyone can send feedback" on public.feedback for insert with check (true);
create policy "staff read feedback" on public.feedback for select using (
  exists (select 1 from public.profiles where id = auth.uid() and role in ('maintainer', 'admin')));

-- The project does not expose new tables to the API automatically, so grant exactly what the game
-- needs; row-level security above still decides which rows each player may touch.
grant usage on schema public to anon, authenticated;
grant select on public.profiles to anon, authenticated;
grant update (username, avatar) on public.profiles to authenticated;
grant insert (kind, rating, text, info) on public.feedback to anon, authenticated;
grant select on public.feedback to authenticated;

-- Phones' Google sign-in relay: the auth-relay function stores the PKCE code under a one-time
-- nonce; the game takes it (and it is deleted) with take_code. Codes are useless without the
-- verifier that stays in the game; anything older than 10 minutes is dropped.
create table if not exists public.auth_relay (
  nonce text primary key,
  code text not null,
  at timestamptz not null default now()
);
alter table public.auth_relay enable row level security;
grant insert on public.auth_relay to anon;
drop policy if exists relay_insert on public.auth_relay;
create policy relay_insert on public.auth_relay for insert to anon
  with check (length(nonce) between 16 and 64 and length(code) < 200);

create or replace function public.take_code(n text) returns text
language plpgsql security definer set search_path = public as $$
declare c text;
begin
  delete from auth_relay where at < now() - interval '10 minutes';
  delete from auth_relay where nonce = n returning code into c;
  return c;
end $$;
revoke all on function public.take_code(text) from public;
grant execute on function public.take_code(text) to anon, authenticated;
