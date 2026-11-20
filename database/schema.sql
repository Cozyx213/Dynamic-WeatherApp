-- Dynamic WeatherApp · Supabase PostgreSQL Schema
-- Run this in Supabase Dashboard -> SQL Editor -> New query -> Run.

-- ============================================================
-- 1. SAVED LOCATIONS (Soft Delete pattern via deleted_at)
-- ============================================================
create table if not exists public.saved_locations (
  id bigint generated always as identity primary key,
  name text not null,
  country text not null default '',
  admin1 text not null default '',
  latitude double precision not null check (latitude >= -90 and latitude <= 90),
  longitude double precision not null check (longitude >= -180 and longitude <= 180),
  timezone text not null default 'auto',
  is_default boolean not null default false,
  deleted_at timestamptz,                         -- soft delete
  created_at timestamptz not null default now()
);

create index if not exists idx_saved_locations_name on public.saved_locations (name);
create index if not exists idx_saved_locations_active on public.saved_locations (deleted_at);

-- ============================================================
-- 2. CUSTOM ALERT RULES (Soft Delete pattern via deleted_at)
-- ============================================================
create table if not exists public.alert_rules (
  id bigint generated always as identity primary key,
  saved_location_id bigint not null references public.saved_locations(id) on delete cascade,
  label text not null,
  metric text not null check (metric in ('Temperature', 'FeelsLike', 'RainProbability', 'WindSpeed', 'UvIndex', 'Humidity')),
  operator text not null check (operator in ('GreaterOrEqual', 'LessOrEqual')),
  threshold double precision not null,
  severity text not null default 'Warning' check (severity in ('Info', 'Warning', 'Critical')),
  is_enabled boolean not null default true,
  deleted_at timestamptz,                         -- soft delete
  created_at timestamptz not null default now()
);

create index if not exists idx_alert_rules_location on public.alert_rules (saved_location_id);
create index if not exists idx_alert_rules_active on public.alert_rules (deleted_at);

-- ============================================================
-- 3. ALERT LOGS (Append-only history log + soft archive)
-- ============================================================
create table if not exists public.alert_logs (
  id bigint generated always as identity primary key,
  saved_location_id bigint references public.saved_locations(id) on delete set null,
  location_name text not null,
  title text not null,
  message text not null,
  severity text not null default 'Warning' check (severity in ('Info', 'Warning', 'Critical')),
  source text not null default 'System',
  rule_key text not null default '',
  is_acknowledged boolean not null default false,
  deleted_at timestamptz,                         -- soft delete
  triggered_at timestamptz not null default now()
);

create index if not exists idx_alert_logs_triggered on public.alert_logs (triggered_at desc);
create index if not exists idx_alert_logs_rule_key on public.alert_logs (rule_key);

-- ============================================================
-- 4. USER PREFERENCES (Update-in-place settings)
-- ============================================================
create table if not exists public.user_preferences (
  id bigint generated always as identity primary key,
  temperature_unit text not null default 'C' check (temperature_unit in ('C', 'F')),
  wind_unit text not null default 'kmh' check (wind_unit in ('kmh', 'mph')),
  animations_enabled boolean not null default true,
  theme_override text not null default 'auto',
  updated_at timestamptz not null default now()
);

-- ============================================================
-- LOCK 1 · GRANT permissions to anon role (Data API)
-- ============================================================
grant select, insert, update, delete on public.saved_locations to anon;
grant select, insert, update, delete on public.alert_rules to anon;
grant select, insert, update, delete on public.alert_logs to anon;
grant select, insert, update, delete on public.user_preferences to anon;

-- ============================================================
-- LOCK 2 · Row Level Security (RLS) policies (Class project)
-- ============================================================
alter table public.saved_locations enable row level security;
alter table public.alert_rules enable row level security;
alter table public.alert_logs enable row level security;
alter table public.user_preferences enable row level security;

-- saved_locations policies
drop policy if exists "read_all" on public.saved_locations;
drop policy if exists "insert_all" on public.saved_locations;
drop policy if exists "update_all" on public.saved_locations;
drop policy if exists "delete_all" on public.saved_locations;
create policy "read_all"   on public.saved_locations for select to anon using (true);
create policy "insert_all" on public.saved_locations for insert to anon with check (true);
create policy "update_all" on public.saved_locations for update to anon using (true) with check (true);
create policy "delete_all" on public.saved_locations for delete to anon using (true);

-- alert_rules policies
drop policy if exists "read_all" on public.alert_rules;
drop policy if exists "insert_all" on public.alert_rules;
drop policy if exists "update_all" on public.alert_rules;
drop policy if exists "delete_all" on public.alert_rules;
create policy "read_all"   on public.alert_rules for select to anon using (true);
create policy "insert_all" on public.alert_rules for insert to anon with check (true);
create policy "update_all" on public.alert_rules for update to anon using (true) with check (true);
create policy "delete_all" on public.alert_rules for delete to anon using (true);

-- alert_logs policies
drop policy if exists "read_all" on public.alert_logs;
drop policy if exists "insert_all" on public.alert_logs;
drop policy if exists "update_all" on public.alert_logs;
drop policy if exists "delete_all" on public.alert_logs;
create policy "read_all"   on public.alert_logs for select to anon using (true);
create policy "insert_all" on public.alert_logs for insert to anon with check (true);
create policy "update_all" on public.alert_logs for update to anon using (true) with check (true);
create policy "delete_all" on public.alert_logs for delete to anon using (true);

-- user_preferences policies
drop policy if exists "read_all" on public.user_preferences;
drop policy if exists "insert_all" on public.user_preferences;
drop policy if exists "update_all" on public.user_preferences;
drop policy if exists "delete_all" on public.user_preferences;
create policy "read_all"   on public.user_preferences for select to anon using (true);
create policy "insert_all" on public.user_preferences for insert to anon with check (true);
create policy "update_all" on public.user_preferences for update to anon using (true) with check (true);
create policy "delete_all" on public.user_preferences for delete to anon using (true);

-- ============================================================
-- OPTIONAL STARTER SEED DATA
-- ============================================================
insert into public.saved_locations (name, country, admin1, latitude, longitude, timezone, is_default)
select 'Cebu City', 'Philippines', 'Central Visayas', 10.3157, 123.8854, 'Asia/Manila', true
where not exists (select 1 from public.saved_locations where deleted_at is null);

insert into public.saved_locations (name, country, admin1, latitude, longitude, timezone, is_default)
select 'Manila', 'Philippines', 'Metro Manila', 14.5995, 120.9842, 'Asia/Manila', false
where not exists (select 1 from public.saved_locations where name = 'Manila' and deleted_at is null);

insert into public.saved_locations (name, country, admin1, latitude, longitude, timezone, is_default)
select 'Tokyo', 'Japan', 'Tokyo', 35.6762, 139.6503, 'Asia/Tokyo', false
where not exists (select 1 from public.saved_locations where name = 'Tokyo' and deleted_at is null);
