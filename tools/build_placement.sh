#!/bin/sh
# Compiles the placement module (src/Placement) into libs/BetterBuild.PlacementFix.dll.
#   sh tools/build_placement.sh
# Needs the .NET SDK (its C# compiler: the module is written in C# 10) and the game's DLLs
# in src/References, or in the folder BB_REFS names. The module reads members of the game
# that are not public: it is compiled against copies of the game's DLLs with everything
# made public (the game does not check access at run time), and the game's clone interface
# is added to its carrier afterwards (tools/placement/Program.cs does both).
set -e
root="$(cd "$(dirname "$0")/.." && pwd)"
refs_dir="${BB_REFS:-$root/src/References}"
work="${TMPDIR:-/tmp}/betterbuild-placement"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
rm -rf "$work"
mkdir -p "$work/tool" "$work/public" "$root/libs"
dotnet build "$root/tools/placement/PlacementBuild.csproj" -c Release -o "$work/tool" -v quiet
dotnet "$work/tool/PlacementBuild.dll" publicize "$refs_dir" "$work/public"
csc="$(ls "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)"
refs=""
for name in mscorlib System System.Xml SimIFace Sims3GameplayObjects \
    Sims3GameplaySystems Sims3Metadata UI; do
    refs="$refs -r:$work/public/$name.dll"
done
dotnet "$csc" -nologo -noconfig -nostdlib -target:library -platform:x86 -langversion:10 -nowarn:CS0618,CS0612,CS0169,CS0414 \
    $refs -out:"$work/BetterBuild.PlacementFix.dll" "$root"/src/Placement/*.cs
dotnet "$work/tool/PlacementBuild.dll" clone "$work/BetterBuild.PlacementFix.dll" "$work/public" \
    "$root/libs/BetterBuild.PlacementFix.dll"
echo "built libs/BetterBuild.PlacementFix.dll"
