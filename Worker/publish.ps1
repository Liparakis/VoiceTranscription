param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

function Get-VisualStudioInstallPath {
    $vsWhere = "C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe"
    if (!(Test-Path $vsWhere)) {
        throw "vswhere.exe not found. Install Visual Studio Installer / Build Tools first."
    }

    $installPath = & $vsWhere `
        -latest `
        -products * `
        -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 `
        -property installationPath

    if ([string]::IsNullOrWhiteSpace($installPath)) {
        throw "No Visual Studio installation with MSVC C++ x64/x86 tools was found. Install 'MSVC v143 C++ x64/x86 build tools'."
    }

    return $installPath.Trim()
}

function Get-NinjaPath {
    param(
        [string]$VisualStudioInstallPath
    )

    $bundledNinja = Join-Path $VisualStudioInstallPath "Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja\ninja.exe"
    if (Test-Path $bundledNinja) {
        return $bundledNinja
    }

    $pathNinja = Get-Command ninja.exe -ErrorAction SilentlyContinue
    if ($null -ne $pathNinja) {
        return $pathNinja.Source
    }

    throw "Ninja was not found. Install the Visual Studio CMake tools component or add ninja.exe to PATH."
}

function Invoke-VsDevCommand {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Commands,

        [Parameter(Mandatory = $true)]
        [string]$WorkingDirectory,

        [Parameter(Mandatory = $true)]
        [string]$VsDevCmd
    )

    $tempScript = [System.IO.Path]::Combine(
            [System.IO.Path]::GetTempPath(),
            "vt-worker-$([System.Guid]::NewGuid().ToString('N')).cmd"
    )

    $cmdExe = if ([string]::IsNullOrWhiteSpace($env:ComSpec)) {
        "C:\Windows\System32\cmd.exe"
    }
    else {
        $env:ComSpec
    }

    $checkedCommands = @()
    foreach ($command in $Commands) {
        if ([string]::IsNullOrWhiteSpace($command)) {
            continue
        }

        $checkedCommands += $command
        $checkedCommands += "if errorlevel 1 exit /b %errorlevel%"
    }

    $scriptLines = @(
        "@echo off",
        "setlocal",
        "call `"$VsDevCmd`" -arch=x64 -host_arch=x64",
        "if errorlevel 1 exit /b %errorlevel%",
        "where cl >nul 2>nul",
        "if errorlevel 1 echo ERROR: cl.exe was not found after VsDevCmd.bat initialized.",
        "if errorlevel 1 exit /b 2",
        "if not defined UniversalCRTSdkDir echo ERROR: UniversalCRTSdkDir is not defined. The Windows SDK/UCRT is probably missing from this VS install.",
        "if not defined UniversalCRTSdkDir exit /b 2",
        "if not defined UCRTVersion echo ERROR: UCRTVersion is not defined. The Windows SDK/UCRT is probably missing from this VS install.",
        "if not defined UCRTVersion exit /b 2",
        "if not exist `"`%UniversalCRTSdkDir`%Include\`%UCRTVersion`%\ucrt\crtdbg.h`" echo ERROR: crtdbg.h was not found in `"`%UniversalCRTSdkDir`%Include\`%UCRTVersion`%\ucrt`".",
        "if not exist `"`%UniversalCRTSdkDir`%Include\`%UCRTVersion`%\ucrt\crtdbg.h`" echo Install the Windows 10/11 SDK and the MSVC C++ tools from Visual Studio Installer.",
        "if not exist `"`%UniversalCRTSdkDir`%Include\`%UCRTVersion`%\ucrt\crtdbg.h`" exit /b 2",
        "cd /d `"$WorkingDirectory`"",
        "if errorlevel 1 exit /b %errorlevel%"
    ) + $checkedCommands + @(
        "exit /b %errorlevel%"
    )

    Set-Content -Path $tempScript -Value $scriptLines -Encoding ASCII

    try {
        & $cmdExe /d /c $tempScript
        if ($LASTEXITCODE -ne 0) {
            throw "Command failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        if (Test-Path $tempScript) {
            Remove-Item -LiteralPath $tempScript -Force
        }
    }
}

function Quote-CmdArg {
    param([Parameter(Mandatory = $true)][string]$Value)
    return "`"$Value`""
}

$workerRoot = $PSScriptRoot
$repoRoot = Join-Path (Split-Path -Parent $workerRoot) "VoiceTranscription"
$vendorRoot = Join-Path $repoRoot "vendor\whisper.cpp-1.8.2"
$vendorBuildDir = Join-Path "C:\tmp\vt-whisper-build" $Configuration
$buildDir = Join-Path $workerRoot "out\build\$Configuration"
$publishDir = Join-Path $workerRoot "out\publish\win-x64"
$nativeExe = Join-Path $buildDir "VoiceTranscription.NativeWorker.exe"
$sourceRoot = Join-Path $workerRoot "src"
$whisperIncludeDir = Join-Path $vendorRoot "include"
$ggmlIncludeDir = Join-Path $vendorRoot "ggml\include"

$vsInstallPath = Get-VisualStudioInstallPath
$vsDevCmd = Join-Path $vsInstallPath "Common7\Tools\VsDevCmd.bat"
$ninjaExe = Get-NinjaPath -VisualStudioInstallPath $vsInstallPath

if (!(Test-Path $vsDevCmd)) {
    throw "Visual Studio developer command script not found at '$vsDevCmd'."
}

if (!(Test-Path $vendorRoot)) {
    throw "Vendored whisper.cpp root not found at '$vendorRoot'."
}

if (!(Test-Path $sourceRoot)) {
    throw "Worker source directory not found at '$sourceRoot'."
}

if (!(Test-Path $whisperIncludeDir)) {
    throw "whisper.cpp include directory not found at '$whisperIncludeDir'."
}

if (!(Test-Path $ggmlIncludeDir)) {
    throw "ggml include directory not found at '$ggmlIncludeDir'."
}

New-Item -ItemType Directory -Force -Path $buildDir | Out-Null
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

$objectDir = Join-Path $buildDir "obj"
New-Item -ItemType Directory -Force -Path $objectDir | Out-Null

$cmakeBuildType = if ($Configuration -eq "Debug") { "Debug" } else { "Release" }

$cmakeConfigureCommand = @(
    "cmake",
    "-G Ninja",
    "-S $(Quote-CmdArg $vendorRoot)",
    "-B $(Quote-CmdArg $vendorBuildDir)",
    "-DCMAKE_MAKE_PROGRAM=$(Quote-CmdArg $ninjaExe)",
    "-DCMAKE_BUILD_TYPE=$cmakeBuildType",
    "-DCMAKE_C_COMPILER=cl",
    "-DCMAKE_CXX_COMPILER=cl",
    "-DGGML_VULKAN=ON",
    "-DBUILD_SHARED_LIBS=ON",
    "-DWHISPER_BUILD_TESTS=OFF",
    "-DWHISPER_BUILD_EXAMPLES=OFF",
    "-DWHISPER_BUILD_SERVER=OFF"
) -join " "

Invoke-VsDevCommand `
    -WorkingDirectory $workerRoot `
    -VsDevCmd $vsDevCmd `
    -Commands @(
    $cmakeConfigureCommand,
    "cmake --build $(Quote-CmdArg $vendorBuildDir) --config $Configuration"
)

$sourceRootFull = [System.IO.Path]::GetFullPath($sourceRoot).TrimEnd('\', '/')
$sourceFiles = @(Get-ChildItem -Path $sourceRoot -Recurse -Filter *.cpp |
        Sort-Object FullName |
        Select-Object -ExpandProperty FullName)

if ($sourceFiles.Count -eq 0) {
    throw "No C++ source files were found under '$sourceRoot'."
}

$objectFiles = @()
foreach ($sourceFile in $sourceFiles) {
    $sourceFull = [System.IO.Path]::GetFullPath($sourceFile)
    $relativeSource = $sourceFull.Substring($sourceRootFull.Length).TrimStart('\', '/')
    $relativeObject = [System.IO.Path]::ChangeExtension($relativeSource, ".obj")
    $objectFile = Join-Path $objectDir $relativeObject
    $objectParent = Split-Path -Parent $objectFile

    if (!(Test-Path $objectParent)) {
        New-Item -ItemType Directory -Force -Path $objectParent | Out-Null
    }

    $objectFiles += $objectFile
}

$commonCompileArgs = @(
    "/nologo",
    "/std:c++20",
    "/EHsc",
    "/W4",
    "/permissive-",
    "/c",
    "/DUNICODE",
    "/D_UNICODE",
    "/DWIN32_LEAN_AND_MEAN",
    "/DNOMINMAX",
    "/I $(Quote-CmdArg $sourceRoot)",
    "/I $(Quote-CmdArg $whisperIncludeDir)",
    "/I $(Quote-CmdArg $ggmlIncludeDir)"
)

if ($Configuration -eq "Release") {
    $commonCompileArgs += "/O2"
    $commonCompileArgs += "/DNDEBUG"
}
else {
    $commonCompileArgs += "/Od"
    $commonCompileArgs += "/Zi"
}

$compileCommands = @()
for ($i = 0; $i -lt $sourceFiles.Count; $i++) {
    $compileArgs = @($commonCompileArgs)
    $compileArgs += "/Fo$(Quote-CmdArg $objectFiles[$i])"
    $compileArgs += Quote-CmdArg $sourceFiles[$i]

    # One cl invocation per source file. MSVC does not allow one /Fo output per source
    # when multiple .cpp files are passed to the same cl.exe call.
    $compileCommands += "cl " + ($compileArgs -join " ")
}

$linkResponseFile = Join-Path $buildDir "worker-link.rsp"
$linkResponseLines = @(
    "/nologo",
    "/OUT:$(Quote-CmdArg $nativeExe)"
)

if ($Configuration -ne "Release") {
    $linkResponseLines += "/DEBUG"
}

$linkResponseLines += ($objectFiles | ForEach-Object { Quote-CmdArg $_ })
Set-Content -Path $linkResponseFile -Value $linkResponseLines -Encoding ASCII

$buildCommands = @()
$buildCommands += $compileCommands
$buildCommands += "link @$(Quote-CmdArg $linkResponseFile)"

Invoke-VsDevCommand `
    -WorkingDirectory $workerRoot `
    -VsDevCmd $vsDevCmd `
    -Commands $buildCommands

if (!(Test-Path $nativeExe)) {
    throw "Native worker executable not found at '$nativeExe'."
}

$runtimeDlls = @(Get-ChildItem -Path $vendorBuildDir -Recurse -Filter *.dll |
        Where-Object { $_.Name -match '^(whisper|ggml.*)\.dll$' } |
        Sort-Object FullName)

if ($runtimeDlls.Count -eq 0) {
    throw "No whisper.cpp runtime DLLs were found under '$vendorBuildDir'."
}

Copy-Item -LiteralPath $nativeExe -Destination (Join-Path $publishDir "VoiceTranscription.NativeWorker.exe") -Force
foreach ($runtimeDll in $runtimeDlls) {
    Copy-Item -LiteralPath $runtimeDll.FullName -Destination (Join-Path $publishDir $runtimeDll.Name) -Force
}

Write-Host "Published native worker to '$publishDir'."
