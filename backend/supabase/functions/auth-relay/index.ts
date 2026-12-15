// Phones' Google sign-in (Supabase Edge Function "auth-relay", JWT verification off).
// Supabase sends the browser here with ?n=<nonce>&code=<pkce code>; the code is kept under the
// nonce until the game takes it with rpc take_code(n). Without the game's PKCE verifier the code
// cannot be exchanged, so keeping it here is safe. Uses only the public (anon) key.
Deno.serve(async (req) => {
  const u = new URL(req.url);
  const n = u.searchParams.get("n") ?? "";
  const code = u.searchParams.get("code") ?? "";
  let ok = false;
  if (code && /^[A-Za-z0-9_-]{16,64}$/.test(n)) {
    const r = await fetch(Deno.env.get("SUPABASE_URL") + "/rest/v1/auth_relay", {
      method: "POST",
      headers: {
        apikey: Deno.env.get("SUPABASE_ANON_KEY")!,
        "Content-Type": "application/json",
        Prefer: "return=minimal",
      },
      body: JSON.stringify({ nonce: n, code }),
    });
    ok = r.ok;
  }
  const msg = ok
    ? "Signed in. Go back to Ötüken.\nGiriş yapıldı. Ötüken'e geri dön."
    : "Sign-in did not finish. Go back to Ötüken and try again.\nGiriş tamamlanmadı. Ötüken'e dönüp yeniden dene.";
  return new Response(msg, { headers: { "Content-Type": "text/plain; charset=utf-8" } });
});
