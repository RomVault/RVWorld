#!/bin/bash
# Run from the repository root after a Release build of RomVaultCmd.
set -euo pipefail
export LC_ALL=C
unset TEST_GROUP
lab=$(mktemp -d)
cleanup() {
    if mountpoint -q "$lab/RomRoot"; then
        fusermount3 -u "$lab/RomRoot" || return 1
    fi
    if [[ -n ${pid:-} ]]; then wait "$pid" || true; fi
    rm -rf --one-file-system -- "$lab"
}
trap cleanup EXIT
cp -R RomVaultCmd/bin/Release/net10.0 "$lab/bin"
install -m 700 Tests/NkdsFixture.sh "$lab/bin/nkds"
source_file=Tests/NkdsFuse.c
if [[ ${1:-} == --kernel ]]; then source_file=RomVaultCmd/Nkds/rvfuse.c; fi
cc -std=c11 -O2 -Wall -Wextra -Werror -fPIC -shared -o "$lab/bin/librvnkds.so" "$source_file" -lfuse3
cd "$lab"
export PATH="$lab/bin:$PATH" TMPDIR="$lab/tmp"
mkdir -p tmp 'source/Set A/Empty' 'source/Set B' view/Directories store RomRoot
printf 'original data' > 'source/Set A/file.bin'
cp 'source/Set A/file.bin' 'source/Set B/温泉.bin'
touch -d @1600000000 'source/Set A/file.bin'
touch -d @1700000000.123456700 'source/Set B/温泉.bin'
touch source/zero
refuse() {
    local rc=0
    RomVaultCmd nkds mount "$@" || rc=$?
    test "$rc" = 1 || { echo "Unexpected mount exit $rc"; exit 1; }
}
RomVaultCmd nkds pack "$PWD/source" "$PWD/store"
refuse store/*.pending RomRoot
cp -R store/*.nkds/* view/Directories/
RomVaultCmd nkds verify store/*.pending view
printf 'unsaved edit' > 'source/Set B/温泉.bin'
touch RomRoot/original
refuse store/*.json RomRoot
mv RomRoot/original kept
ln -s RomRoot alias
refuse store/*.json alias
mkdir store/inside
refuse store/*.json store/inside
refuse store/*.json RomRoot --gid -1
if [[ ${1:-} == --kernel ]]; then
    RomVaultCmd nkds mount store/*.json RomRoot &
    pid=$!
    for i in {1..100}; do
        mountpoint -q RomRoot && break
        kill -0 "$pid" 2>/dev/null || break
        sleep .1
    done
    mountpoint -q RomRoot
    test "$(stat -c '%F' 'RomRoot/Set B/温泉.bin')" = 'regular file'
    test "$(cat 'RomRoot/Set B/温泉.bin')" = 'original data'
    test -d 'RomRoot/Set A/Empty'
    if touch RomRoot/write; then exit 1; fi
    fusermount3 -u "$lab/RomRoot"
    wait "$pid"
    unset pid
else
    RomVaultCmd nkds mount store/*.json RomRoot
    TEST_GROUP=1 RomVaultCmd nkds mount store/*.json RomRoot --gid 4567
fi
test -z "$(ls -A RomRoot)"
test -z "$(find tmp -name 'rv-nkds-view-*' -print -quit)"

# A missing or ambiguous name must never turn a complete set into a partial one.
blob=$(find store -type f -size 13c -print -quit)
mv "$blob" removed
refuse store/*.json RomRoot
mv removed "$blob"
mkdir ambiguous
touch source/Zero
RomVaultCmd nkds pack "$PWD/source" "$PWD/ambiguous"
cp -R ambiguous/*.nkds/* view/Directories/
RomVaultCmd nkds verify ambiguous/*.pending view
refuse ambiguous/*.json RomRoot
echo "NKDS mount checks passed."
