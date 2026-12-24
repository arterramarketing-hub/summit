#!/bin/bash
# The characters as the game shows them now -> data/ (muted, no window). usage: export.sh [project folder to run Unity in]
here="$(cd "$(dirname "$0")" && pwd)"; P="${1:-$(cd "$here/../.." && pwd)}"
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
mkdir -p "$here/data"; cd "$P" || exit 1
STUDIO_OUT="$here/data" "$U" -batchmode -quit -projectPath "$P" -executeMethod StudioExport.Run -logFile "$here/data/export.log"
cp "$P"/Assets/Summit/Resources/Rider/*.png "$here/data/"
grep "^STUDIO\|error CS" "$here/data/export.log" | sort -u; grep -o "TESTHARNESS exit [0-9]*" "$here/data/export.log"
