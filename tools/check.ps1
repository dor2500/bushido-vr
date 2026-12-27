# Compiles all runtime scripts against Unity's own DLLs. Needs the editor installed, not licensed.
# Scripts/Rig is replaced by a stub because it uses package types that only Unity resolves.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$managed = Get-ChildItem 'C:\Program Files\Unity*\Hub\Editor\6000.3.*\Editor\Data\Managed\UnityEngine', 'C:\Program Files\Unity*\6000.3.*\Editor\Data\Managed\UnityEngine' -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $managed) { Write-Output 'Unity editor is not installed yet'; exit 2 }

# Each caller gets its own folder so parallel runs do not collide
$tmp = Join-Path ([IO.Path]::GetTempPath()) "bushido-check-$PID"
New-Item -ItemType Directory -Force $tmp | Out-Null
try {
    @'
namespace Bushido {
  public class PlayerRig : UnityEngine.MonoBehaviour, IPlayerRig {
    public static PlayerRig Create() => null;
    public UnityEngine.Camera Head => null; public UnityEngine.Transform Hand(int h) => null; public bool IsVR => false;
    public float EyeHeight => 0; public UnityEngine.Vector3 Forward => default; public bool MenuPressed => false;
    public event System.Action<bool> FocusChanged; public event System.Action ModeChanged;
    public void Haptic(int h, float s, float t) { } public void Recenter() { } public void Shake(float s) { }
  }
}
'@ | Set-Content "$tmp\RigStub.cs"
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework><LangVersion>9.0</LangVersion><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>CS0649;CS0169;CS0414;CS1701;CS1702</NoWarn>
    <DefineConstants>UNITY_6000_3;UNITY_6000_0_OR_NEWER;UNITY_2023_1_OR_NEWER;ENABLE_VR</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$root\Assets\Bushido\Scripts\**\*.cs" Exclude="$root\Assets\Bushido\Scripts\Rig\**" />
    <Compile Include="$tmp\RigStub.cs" />
    <Reference Include="$($managed.FullName)\*.dll" Private="false" />
  </ItemGroup>
</Project>
"@ | Set-Content "$tmp\check.csproj"
    $out = dotnet build "$tmp\check.csproj" -nologo -v q -clp:NoSummary 2>&1 | Select-String ': error |warning CS' | ForEach-Object { ($_ -replace '\s*\[.*check\.csproj.*\]', '').Trim() } | Sort-Object -Unique
    $errors = @($out | Where-Object { $_ -match 'error' })
    $out
    Write-Output "errors: $($errors.Count)"
    exit [int]($errors.Count -gt 0)
} finally { Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue }
