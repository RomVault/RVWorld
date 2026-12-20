#!/usr/bin/env bash
# Opt-in storage-host drill. The local path must be the root of an EMPTY test
# share. The SMB client only reads, and the datastore stays outside the export.
set -euo pipefail
if (( $# < 2 )); then
    echo "Usage: bash Tests/NkdsSmb.sh /path/to/empty-test-share //server/share [smbclient options]" >&2
    exit 2
fi
parent=$(realpath -e "$1")
share=$2
shift 2
contents=$(ls -A -- "$parent")
[[ -d $parent && $parent != / && $share == //*/* && -z $contents ]] || {
    echo "Choose a dedicated empty test share." >&2
    exit 2
}
rv=$(realpath -e "${RVCLI:-RomVaultCmd/bin/Release/net10.0/RomVaultCmd}")
for tool in nkds smbclient fusermount3 mountpoint; do command -v "$tool" >/dev/null; done
client=(smbclient "$share" "$@")
access=()
if [[ -n ${RV_GROUP_ID:-} ]]; then access=(--gid "$RV_GROUP_ID"); fi
lab=$(mktemp -d)
lab=$(realpath "$lab")
[[ $lab != "$parent/"* ]] || { rmdir "$lab"; echo "Keep TMPDIR outside the share." >&2; exit 2; }
target=$(mktemp -d "$parent/rv-test.XXXXXXXX")
folder=${target##*/}
cd "$lab"
mkdir -p tmp store view "source/Set A" "source/Set B"
export TMPDIR="$lab/tmp"

stop_tree() {
    if [[ -n ${tree_pid:-} ]]; then
        if mountpoint -q "$target"; then fusermount3 -u "$target" || return 1; fi
        wait "$tree_pid" || return 1
        unset tree_pid
    fi
}
stop_view() {
    if [[ -n ${view_pid:-} ]]; then
        if [[ -n ${RAW[1]:-} ]]; then echo >&"${RAW[1]}"; fi
        wait "$view_pid" || return 1
        unset view_pid
    fi
}
cleanup() {
    stop_view || true
    stop_tree || true
    rmdir "$target" || true
    if mountpoint -q view || find tmp -name 'rv-nkds-view-*' -print -quit | grep -q .; then
        echo "Check temporary mounts under $lab before removing it." >&2
        return 1
    fi
    cd /
    rm -rf --one-file-system -- "$lab"
}
trap cleanup EXIT
start_view() {
    coproc RAW { nkds mount --datastore "$lab/store" --mount "$lab/view" -fs > mount.log 2>&1; }
    view_pid=$RAW_PID
    for i in {1..300}; do
        if [[ -d view/Directories ]]; then return; fi
        kill -0 "$view_pid" 2>/dev/null || break
        sleep .1
    done
    cat mount.log >&2
    return 1
}
start_tree() {
    "$rv" nkds mount "$1" "$target" "${access[@]}" &
    tree_pid=$!
    for i in {1..300}; do
        if mountpoint -q "$target"; then return; fi
        kill -0 "$tree_pid" 2>/dev/null || break
        sleep .1
    done
    return 1
}
fetch() {
    "${client[@]}" -c "get \"$folder/$1\" $2"
    cmp "$2" "$3"
}

head -c 6291461 /dev/urandom > "source/Set A/game.bin"
cp "source/Set A/game.bin" "source/Set B/copy.bin"
"$rv" nkds pack source store
start_view
first=(store/*.pending)
"$rv" nkds verify "${first[0]}" view
first=${first[0]%.pending}.json
"$rv" nkds checkout "$first" view work
printf 'updated DAT\n' > work/new.bin
"$rv" nkds pack work store "$first" view
stop_view
start_view
second=(store/*.pending)
"$rv" nkds verify "${second[0]}" view
second=${second[0]%.pending}.json
"$rv" nkds health store view --fresh
"$rv" nkds space store work
"$rv" nkds restore "$second" view restored
diff -r work restored
stop_view

start_tree "$first"
fetch "Set A/game.bin" original "source/Set A/game.bin"
fetch "Set B/copy.bin" duplicate "source/Set A/game.bin"
[[ ! -e $target/new.bin ]]
if touch "$target/write-test" 2>/dev/null; then echo "Tree is writable!" >&2; exit 1; fi
stop_tree
[[ -z $(ls -A -- "$target") ]]
start_tree "$second"
fetch new.bin added work/new.bin
fetch "Set A/game.bin" reused "source/Set A/game.bin"
stop_tree
start_tree "$first"
[[ ! -e $target/new.bin ]]
fetch "Set A/game.bin" rollback "source/Set A/game.bin"
stop_tree
echo "NKDS SMB revision, restore and rollback checks passed."
