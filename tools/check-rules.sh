#!/usr/bin/env bash
# Code rules that need no engine (docs/SPEC.md 4.6.1, 17.4.5, 1.5). Exit 1 on any violation.
#  1. Gameplay code never changes global or per-actor time dilation: feel is local and cosmetic.
#  2. No keys, tokens or private key material in the repo.
#  3. No engine source or engine binaries committed.
set -u
cd "$(dirname "$0")/.."
fail=0

echo "== time dilation in gameplay code"
if grep -rnE "SetGlobalTimeDilation|CustomTimeDilation" Source --include=*.h --include=*.cpp; then
  echo "FAIL: time dilation is not allowed in game code (spec 4.6.1)"; fail=1
fi

echo "== secrets"
patterns='-----BEGIN (RSA |EC |OPENSSH |)PRIVATE KEY-----|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z_-]{35}|ghp_[0-9A-Za-z]{36}|xox[baprs]-[0-9A-Za-z-]{10,}|sk_live_[0-9A-Za-z]{20,}|eyJhbGciOi[0-9A-Za-z_-]{20,}\.[0-9A-Za-z_-]{20,}'
if git ls-files -z | xargs -0 grep -nIE -- "$patterns" 2>/dev/null; then
  echo "FAIL: something that looks like a key or token is committed"; fail=1
fi
if git ls-files | grep -iE '\.(keystore|jks|p12|mobileprovision|pem)$|(^|/)\.env'; then
  echo "FAIL: secret files are committed"; fail=1
fi

echo "== engine files"
if git ls-files | grep -E '^(Engine/|Binaries/|Intermediate/|DerivedDataCache/|Saved/)|\.(dll|pdb|lib|exe)$'; then
  echo "FAIL: engine or build output is committed"; fail=1
fi
if git ls-files | grep -E '^Content/Private/'; then
  echo "FAIL: private content is committed"; fail=1
fi

[ $fail -eq 0 ] && echo "OK: code rules pass"
exit $fail
