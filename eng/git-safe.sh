# Allow Git to inspect the current checkout without changing global configuration.
# Source after ROOT has been set by the calling verification script.
if [[ -z "${ROOT:-}" ]]; then
  printf 'error: eng/git-safe.sh requires ROOT to be set first\n' >&2
  exit 2
fi
export GIT_CONFIG_COUNT=1
export GIT_CONFIG_KEY_0=safe.directory
export GIT_CONFIG_VALUE_0="$ROOT"
