#!/usr/bin/env bash
# Every Moonbreak plugin must build warning-free in all 8 combos (they compile into games with different
# csproj settings). Example: tools/compile_matrix.sh tuning ../moonbreak-core ../moonbreak-tuning
# Usage: matrix.sh <name> <addon dir>...   builds the addons alone in a throwaway Godot.NET.Sdk 4.7.1 project
# under Nullable x ImplicitUsings x {Debug, ExportRelease}; prints one line per combo.
set -u
name=$1; shift
root="${TMPDIR:-/tmp}/moonbreak-matrix/proj_$name"
rm -rf "$root"; mkdir -p "$root/addons"
for src in "$@"; do
  d=$(basename "$src"); d=${d//-/_}
  rsync -a --exclude .git "$src/" "$root/addons/$d/"
done
printf '[application]\nconfig/name="M"\n' > "$root/project.godot"
for nul in enable disable; do for imp in enable disable; do
  cat > "$root/M.csproj" <<CS
<Project Sdk="Godot.NET.Sdk/4.7.1">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <Nullable>$nul</Nullable>
    <ImplicitUsings>$imp</ImplicitUsings>
    <RootNamespace>M</RootNamespace>
  </PropertyGroup>
</Project>
CS
  for cfg in Debug ExportRelease; do
    out=$root/build_${nul}_${imp}_$cfg.log
    (cd "$root" && dotnet build M.csproj -c $cfg --no-incremental -nologo -clp:NoSummary > "$out" 2>&1)
    rc=$?
    w=$(grep -E "warning [A-Z]+[0-9]+" "$out" | sort -u | wc -l)
    e=$(grep -E "error [A-Z]+[0-9]+" "$out" | sort -u | wc -l)
    echo "$name nullable=$nul implicit=$imp $cfg rc=$rc warnings=$w errors=$e"
    [ "$w$e" != "00" ] && grep -E "(warning|error) [A-Z]+[0-9]+" "$out" | sort -u | sed 's#.*/addons/#  addons/#' | head -8
  done
done; done
