#!/usr/bin/env bash
# Linux integration checks. All ROMs, profiles, stores and mounts are temporary.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ $(uname -s) != Linux ]]; then
    echo "The full integration suite requires Linux. For desktop checks run dotnet run --project Tests/NkdsPortable." >&2
    exit 1
fi

dotnet build RomVaultCmd -c Release -m:1 -p:NkdsFuse=true
dotnet build ROMVaultAv -c Release -m:1
dotnet run --project Tests/NkdsPortable -p:BuildInParallel=false
dotnet run --file Tests/FixResults.cs -p:BuildInParallel=false
for test in Links Snapshots Workspace Health Storage Manager AutoSave Reclaim Tree; do
    echo "Running Nkds$test"
    dotnet run --file "Tests/Nkds$test.cs" -p:BuildInParallel=false
done
bash Tests/NkdsFuse.sh
