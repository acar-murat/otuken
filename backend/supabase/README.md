# Supabase setup

1. Create a free project at supabase.com.
2. In the SQL editor, run `schema.sql`.
3. Authentication → Providers: enable **Google** and **Apple**, with their client IDs and secrets.
4. Authentication → URL configuration: add `http://127.0.0.1:53682/cb` to the redirect URLs.
5. Copy the project URL and the **anon public** key into `backend.cfg` at the project root:

   ```ini
   [supabase]
   url="https://<project>.supabase.co"
   anon_key="<anon public key>"
   ```

   The anon key is public by design; the row-level security rules in `schema.sql` decide what it can
   do. Never put the `service_role` key in the game.
6. Make yourself admin, once, in the SQL editor. Before your first sign-in:
   `insert into pending_roles (email, role) values ('<your email>', 'admin');`
   After it: `update profiles set role = 'admin' where id = '<your user id>';`
   The SQL editor may set any role; through the API only an admin can.
