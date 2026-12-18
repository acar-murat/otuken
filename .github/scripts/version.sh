#!/usr/bin/env bash
# Prints the artifact version: VERSION, plus "+<run number>" unless this is the release tag unity-v<VERSION>.
# Same rule as Assets/Otuken/Editor/BuildVersion.cs. Release tags must match VERSION or the build fails.
set -euo pipefail
V=$(tr -d ' \r\n' < VERSION)
if [[ "${GITHUB_REF_TYPE:-}" == "tag" && "${GITHUB_REF_NAME:-}" == unity-v* ]]; then
  if [[ "${GITHUB_REF_NAME}" != "unity-v${V}" ]]; then
    echo "::error::Tag ${GITHUB_REF_NAME} does not match VERSION ${V}" >&2
    exit 1
  fi
  echo "${V}"
elif [[ -n "${GITHUB_RUN_NUMBER:-}" ]]; then
  echo "${V}+${GITHUB_RUN_NUMBER}"
else
  echo "${V}"
fi
