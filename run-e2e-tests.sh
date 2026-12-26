#!/usr/bin/env bash
# Publishes the game and runs the E2E tests against the published files.
# Usage: ./run-e2e-tests.sh [--smoke-only]
set -euo pipefail
cd "$(dirname "$0")"

filter=()
case "${1:-}" in
  "") ;;
  --smoke-only) filter=(--filter "TestCategory!=RequiresBrowser") ;;
  *) echo "Usage: $0 [--smoke-only]"; exit 1 ;;
esac

dotnet publish Games -c Release -o publish
dotnet build Games.E2ETests

# The tests use Google Chrome on Linux and Edge on Windows; elsewhere Playwright needs its own browser
if [[ ! -x /usr/bin/google-chrome && "${OS:-}" != "Windows_NT" ]]; then
  pwsh Games.E2ETests/bin/Debug/net10.0/playwright.ps1 install chromium
fi

dotnet test Games.E2ETests --no-build ${filter[@]+"${filter[@]}"}
