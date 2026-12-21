#!/bin/sh
set -eu
test "$2" = --datastore
case "$1" in
  adddir)
    mkdir -p "$3"
    cp -R "$4" "$3/"
    ;;
  mount)
    test "$4" = --mount
    test "$6" = -fs
    mkdir "$5/loading"
    for batch in "$3"/*.nkds/*; do cp -R "$batch" "$5/loading/"; done
    mv "$5/loading" "$5/Directories"
    read -r line
    mv "$5/Directories" "$5/../closed-$$"
    ;;
  *) exit 1 ;;
esac
