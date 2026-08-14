#!/usr/bin/env bash
# Delete old GitHub Actions artifacts to free storage quota.
# Requires: gh CLI authenticated (gh auth login) with repo scope.
#
# Usage:
#   ./cleanup-artifacts.sh                 # delete all artifacts older than 7 days
#   ./cleanup-artifacts.sh --days 0        # delete ALL artifacts
#   ./cleanup-artifacts.sh --keep-latest N # keep newest N artifacts per name, delete rest
set -euo pipefail

REPO="zhmdff/nuget-auth"
DAYS=7
KEEP_LATEST=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    --days) DAYS="$2"; shift 2 ;;
    --keep-latest) KEEP_LATEST="$2"; shift 2 ;;
    *) echo "Unknown arg: $1" >&2; exit 1 ;;
  esac
done

command -v gh >/dev/null || { echo "gh CLI not found. Install: https://cli.github.com/" >&2; exit 1; }
command -v jq >/dev/null || { echo "jq not found." >&2; exit 1; }

CUTOFF=$(date -u -d "-${DAYS} days" +%Y-%m-%dT%H:%M:%SZ 2>/dev/null || date -u -v-"${DAYS}"d +%Y-%m-%dT%H:%M:%SZ)

echo "Repo: $REPO"
echo "Cutoff: artifacts created before $CUTOFF will be deleted"
[[ "$KEEP_LATEST" -gt 0 ]] && echo "Keeping latest $KEEP_LATEST per artifact name (overrides age cutoff)"

PAGE=1
TOTAL_DELETED=0
TOTAL_BYTES=0

declare -A SEEN_COUNT

while :; do
  RESP=$(gh api "repos/${REPO}/actions/artifacts?per_page=100&page=${PAGE}")
  COUNT=$(echo "$RESP" | jq '.artifacts | length')
  [[ "$COUNT" -eq 0 ]] && break

  while IFS=$'\t' read -r id name created size; do
    DELETE=false

    if [[ "$KEEP_LATEST" -gt 0 ]]; then
      SEEN_COUNT[$name]=$(( ${SEEN_COUNT[$name]:-0} + 1 ))
      if [[ ${SEEN_COUNT[$name]} -gt $KEEP_LATEST ]]; then
        DELETE=true
      fi
    else
      if [[ "$created" < "$CUTOFF" ]]; then
        DELETE=true
      fi
    fi

    if [[ "$DELETE" == "true" ]]; then
      echo "Deleting artifact id=$id name=$name created=$created size=${size}B"
      gh api -X DELETE "repos/${REPO}/actions/artifacts/${id}" >/dev/null
      TOTAL_DELETED=$((TOTAL_DELETED + 1))
      TOTAL_BYTES=$((TOTAL_BYTES + size))
    fi
  done < <(echo "$RESP" | jq -r '.artifacts[] | [.id, .name, .created_at, .size_in_bytes] | @tsv')

  PAGE=$((PAGE + 1))
done

echo "Done. Deleted $TOTAL_DELETED artifacts, freed $((TOTAL_BYTES / 1024 / 1024)) MB."
