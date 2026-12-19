# Otuken.Online

Accounts and backend over HTTPS (Supabase GoTrue + PostgREST + Edge Functions, SPEC 13) and career stats on
the device (SPEC 7.7). Implements `IAccountService` and `IStatsStore`. UnityWebRequest + Newtonsoft (JObject only,
no SDK, no reflection-based serialisation).

## Layout

- `Logic/` pure C# (no UnityEngine): `AccountService`, `LocalStatsStore`, `SupabaseApi` (request building),
  `AuthSession`, `AuthErrors`, `NameRule`, `CareerStats`, `StatsUploadQueue`, `BackendConfig`, storage.
  HTTP, files and the clock are injected; `Tests/` drives every flow through a fake HTTP seam.
- `Unity/` `UnityHttpTransport` and `OnlineRunner` (builds the services, ticks token refresh, flushes uploads).

App wiring:

```csharp
var online = OnlineRunner.Create();
Services.Register<IAccountService>(online.Account);
Services.Register<IStatsStore>(online.Stats);
```

Extra account calls not yet in the contract (use the concrete `AccountService`): `DeleteAccountAsync`,
`UpdateProfileAsync`, `ConfirmSignUpAsync`, `ResendConfirmationAsync`, `SendPasswordResetAsync`, `LastError`
(Loc key via `AuthErrors.LocKey`), `NeedsUsername`, `AwaitingConfirmation`, `IsStaff`, `Avatar`.

## Configuration and keys

- Nothing is committed. CI runs `.github/scripts/online-config.sh` before each build and writes
  `Resources/Otuken/online-config.json` from the secrets `SUPABASE_URL` and `SUPABASE_PUBLISHABLE_KEY`
  (optional variables `SUPABASE_CONFIRM_REDIRECT`, `OTUKEN_STATS_UPLOAD`). `Resources/` here is git-ignored
  as a whole: do not put real assets in it.
- Only client keys are accepted (`sb_publishable_…` or a legacy JWT whose role is `anon`), both by the script and
  at run time. Anything else leaves the build offline.
- No config, or a broken one: `Configured` is false, no request is made, stats stay on the device.
- Log lines carry status and error codes only, never tokens, passwords, keys or e-mail addresses. Tokens never
  go into URLs.

For a local run with a backend, write the JSON by hand (it stays ignored).

## Session storage and its limits

The access token stays in memory. The refresh token, user id, name and avatar live in
`persistentDataPath/account.bin`, AES-256-CBC + HMAC-SHA256 with keys from PBKDF2 over the device id, the app id
and a per-file salt. The role is never stored; it is read from the server profile each session.

This is device-bound obfuscation, not secure storage: code running as the user on the same device can derive
the key. It does stop a copied file from working elsewhere, casual reading and tampering (a bad MAC drops the
session). Platform stores (DPAPI, Keychain, Keystore; SPEC 19.7.11) need native plugins and are still open.

## Backend pieces the client expects

- `profiles` as in SPEC 13.3.5 (`GET ?select=username,avatar,role`, `PATCH {username, avatar}`).
- Edge Function `delete-account` (POST, caller's bearer token) that deletes the auth user (SPEC 13.3.6).
- `feedback` insert (anonymous allowed).
- Optional, only when `stats_upload` is true: table `match_results` (map, mode, hero, result, kills, deaths,
  assists, best_streak, dealt, healed, seconds; `user_id default auth.uid()`, insert-own RLS). SPEC 13.4.1 needs
  no server stats, so builds ship with uploads off. There is no leaderboard.
