#!/usr/bin/env bash
# Rebuild the real TextMeshPro assemblies used for the offline type-check.
#
# Why: TextMeshPro is not on nuget.org, but its source is on Unity's own package
# registry and needs no account. We compile that real source, so the plugin is
# compiled against the real TextMeshPro API and not against a stub.
#
# Needs: bash, curl, tar, unzip, patch and a .NET SDK (dotnet 6 or newer).
# Usage: bash tools/refs/tmpro-real/build-real-tmpro.sh
# Output: tools/refs/tmpro-real/Unity.TextMeshPro.dll and UnityEngine.UI.dll
#
# TextMeshPro 3.0.6 is the version in use under Unity 2022.3.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/../../.." && pwd)"
DOTNET="${DOTNET:-dotnet}"
WORK="${TMPDIR:-/tmp}/liftoff-tmpro-build"
TMP_VER="3.0.6"
UGUI_URL="https://codeload.github.com/needle-mirror/com.unity.ugui/zip/refs/heads/master"
TMP_URL="https://download.packages.unity.com/com.unity.textmeshpro/-/com.unity.textmeshpro-${TMP_VER}.tgz"
REFS="$ROOT/tools/refs/lib"

DEFINES="UNITY_2019_2_OR_NEWER;UNITY_2019_4_OR_NEWER;UNITY_2020_1_OR_NEWER;UNITY_2020_2_OR_NEWER;UNITY_2020_3_OR_NEWER;UNITY_2021_1_OR_NEWER;UNITY_2021_2_OR_NEWER;UNITY_2021_3_OR_NEWER;UNITY_STANDALONE;UNITY_STANDALONE_WIN;ENABLE_LEGACY_INPUT_MANAGER"

rm -rf "$WORK"
mkdir -p "$WORK"

echo "== TextMeshPro $TMP_VER source from Unity's package registry"
curl -sSL -o "$WORK/tmp.tgz" "$TMP_URL"
tar xzf "$WORK/tmp.tgz" -C "$WORK"

echo "== Unity UI 1.0.0 source (the package mirror on GitHub)"
curl -sSL -o "$WORK/ugui.zip" "$UGUI_URL"
mkdir -p "$WORK/ugui"
unzip -q "$WORK/ugui.zip" -d "$WORK/ugui"
UGUI_SRC="$WORK/ugui/com.unity.ugui-master"

echo "== One local patch: Unity UI 1.0.0 stores vertex UVs as Vector2, Unity 2021.2+ as Vector4"
(cd "$UGUI_SRC" && patch -p1 --quiet < "$HERE/ugui-vertexhelper.patch")

echo "== Build UnityEngine.UI.dll from that source"
mkdir -p "$WORK/ugui-build"
cat > "$WORK/ugui-build/UnityEngine.UI.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <AssemblyName>UnityEngine.UI</AssemblyName>
    <LangVersion>9.0</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <AssemblyVersion>0.0.0.0</AssemblyVersion>
    <NoWarn>\$(NoWarn);CS0108;CS0114;CS0169;CS0649;CS0618;CS0672;CS1591;CS0414;CS0219;CS0067</NoWarn>
    <DefineConstants>$DEFINES</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$UGUI_SRC/Runtime/**/*.cs" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include="$REFS/UnityEngine*.dll"><Private>false</Private></Reference>
  </ItemGroup>
</Project>
EOF
"$DOTNET" build "$WORK/ugui-build/UnityEngine.UI.csproj" -c Release

echo "== Build Unity.TextMeshPro.dll from that source"
mkdir -p "$WORK/tmp-build"
cat > "$WORK/tmp-build/Unity.TextMeshPro.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <AssemblyName>Unity.TextMeshPro</AssemblyName>
    <LangVersion>9.0</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <AssemblyVersion>0.0.0.0</AssemblyVersion>
    <NoWarn>\$(NoWarn);CS0108;CS0114;CS0169;CS0649;CS0618;CS0672;CS1591;CS0414;CS0219;CS0067;CS0162</NoWarn>
    <DefineConstants>$DEFINES;TEXTCORE_1_0_OR_NEWER</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$WORK/package/Scripts/Runtime/**/*.cs" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include="$REFS/UnityEngine*.dll"><Private>false</Private></Reference>
    <Reference Include="$WORK/ugui-build/bin/Release/netstandard2.0/UnityEngine.UI.dll"><Private>false</Private></Reference>
  </ItemGroup>
</Project>
EOF
"$DOTNET" build "$WORK/tmp-build/Unity.TextMeshPro.csproj" -c Release

cp "$WORK/tmp-build/bin/Release/netstandard2.0/Unity.TextMeshPro.dll" "$HERE/Unity.TextMeshPro.dll"
cp "$WORK/ugui-build/bin/Release/netstandard2.0/UnityEngine.UI.dll" "$HERE/UnityEngine.UI.dll"

echo "== Done"
sha256sum "$HERE/Unity.TextMeshPro.dll" "$HERE/UnityEngine.UI.dll" 2>/dev/null || true
