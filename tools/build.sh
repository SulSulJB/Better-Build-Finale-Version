#!/bin/sh
# Compiles the Better Build DLL with Mono's compiler (mcs), for a machine without Visual Studio.
#   sh tools/build.sh [output.dll]
# Needs mono-mcs and mono-devel, and the game's DLLs and MonoPatcher.dll in src/References
# (never committed: see .gitignore), or in the folder BB_REFS names. The source files are the
# ones the Visual Studio project compiles (src/BetterBuildByJojobou.csproj). The placement
# module it calls is libs/BetterBuild.PlacementFix.dll (tools/build_placement.sh makes it).
set -e
root="$(cd "$(dirname "$0")/.." && pwd)"
refs_dir="${BB_REFS:-$root/src/References}"
cd "$root/src"
out="${1:-bin/BetterBuildByJojobou.dll}"
mkdir -p "$(dirname "$out")"
refs=""
for name in mscorlib System System.Xml SimIFace UI Sims3GameplaySystems \
    Sims3GameplayObjects Sims3Metadata Sims3StoreObjects MonoPatcher; do
    refs="$refs -r:$refs_dir/$name.dll"
done
files=$(python3 ../tools/csproj_files.py BetterBuildByJojobou.csproj)
mcs -nostdlib -noconfig -target:library -optimize+ -debug- -nowarn:0169,0414,0649,0219,0168,0429,0618,0612 \
    -out:"$out" $refs -r:"$root/libs/BetterBuild.PlacementFix.dll" $files
echo "built $out"
