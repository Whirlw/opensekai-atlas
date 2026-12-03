#Requires -Version 7.2
<#
.SYNOPSIS
Draws every medal of an achievement series to a PNG without Unity, and checks the drawings.

.DESCRIPTION
Compiles the App's runtime code (Assets/Game/Runtime/OpenSekai) together with Tools/medal-lab/MedalLab.cs
with the Roslyn that ships in PowerShell, then draws each medal of the series the way the pages place it:
the reward panel's large plate, the profile's and picker's (one 400x80 plate, also locked), the home chip, the reward
thumbnail, the band's emblem and the disc. Rare levels add their motions at each -Times. The report lists
each level's vertices per layer, its face's mean OKLab lightness and chroma (face L, C), its frame's
lightness (frame L) and anything past the bounds AchievementMedalArtTests checks.

It reads the references and defines from OpenSekai.App.csproj, which the open editor generates, and the
compiled OpenSekai.Core/Game from Library/ScriptAssemblies. It never touches the editor, so several can
run at once. Text is not drawn: bars in the text's colours stand where the label and the grade go.

.EXAMPLE
pwsh -NoProfile -File Tools/medal-lab.ps1 -Series HOLD -Out $env:TEMP/hold.png

.EXAMPLE
pwsh -NoProfile -File Tools/medal-lab.ps1 -Series GREAT -Levels 4 -Only large,motion -Scale 2 -Out $env:TEMP/great-top.png
#>
[CmdletBinding()]
param(
    [string]$Series,
    [string]$Out,
    # Only compiles the App's runtime code, as a quick check without Unity: every error fails it (no stubs).
    [switch]$CompileOnly,
    [float]$Scale = 1.25,
    # Seconds to draw a rare medal's motions at; a comma-separated list works too.
    [string[]]$Times = @('0', '0.9', '1.8', '2.7'),
    # Levels within the series (1 = its lowest medal); all when left out.
    [string[]]$Levels = @(),
    # Any of large, profile, picker, locked, chip, thumb, emblem, disc, motion.
    [string[]]$Only = @()
)

$ErrorActionPreference = 'Stop'
# Under -File a list arrives as one "1,2" string.
function Split-List([string[]]$Items) { @($Items | ForEach-Object { $_ -split ',' } | ForEach-Object Trim | Where-Object { $_ }) }
$Times = Split-List $Times
$Levels = Split-List $Levels
$Only = Split-List $Only
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'OpenSekai.App.csproj'
if (-not (Test-Path $project)) { throw "OpenSekai.App.csproj is missing; open the project in Unity once so it generates it." }

Add-Type -Path (Join-Path $PSHOME 'Microsoft.CodeAnalysis.dll')
Add-Type -Path (Join-Path $PSHOME 'Microsoft.CodeAnalysis.CSharp.dll')

# ---------------------------------------------------------------- references and defines, as Unity compiles the App
$xml = [xml](Get-Content -Raw $project)
$hints = $xml.GetElementsByTagName('HintPath') | ForEach-Object { $_.InnerText }
$skip = 'UnityEditor|[\\/]NetStandard[\\/]|Facades|Microsoft\.CSharp|Mono\.Cecil|ReportGenerator|Unity\.Android|[\\/]mscorlib|[\\/]System\.'
$unityRefs = foreach ($hint in $hints) {
    if ($hint -match $skip) { continue }
    $path = if ([IO.Path]::IsPathRooted($hint)) { $hint } else { Join-Path $repoRoot $hint }
    if (Test-Path $path) { (Resolve-Path $path).Path }
}
$unityRefs = @($unityRefs) + @('OpenSekai.Core.dll', 'OpenSekai.Game.dll' | ForEach-Object { Join-Path $repoRoot "Library/ScriptAssemblies/$_" })
$unityRefs = $unityRefs | Select-Object -Unique
$runtimeRefs = ([string][AppContext]::GetData('TRUSTED_PLATFORM_ASSEMBLIES')).Split([IO.Path]::PathSeparator) |
    Where-Object { (Split-Path -Leaf $_) -match '^(System\.|netstandard|mscorlib|Microsoft\.Win32\.Primitives|Microsoft\.VisualBasic)' -and $_ -notmatch 'System\.Management\.Automation' }
$defines = ($xml.GetElementsByTagName('DefineConstants') | Select-Object -First 1).InnerText.Split(';') |
    Where-Object { $_ -and $_ -notmatch '^UNITY_EDITOR' }

# ---------------------------------------------------------------- compile
$sources = @(Get-ChildItem (Join-Path $repoRoot 'Assets/Game/Runtime/OpenSekai') -Recurse -Filter *.cs) +
    @(Get-ChildItem (Join-Path $PSScriptRoot 'medal-lab') -Filter *.cs)
$parse = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::new([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::CSharp9,
    [Microsoft.CodeAnalysis.DocumentationMode]::None, [Microsoft.CodeAnalysis.SourceCodeKind]::Regular, [string[]]$defines)
$trees = [Microsoft.CodeAnalysis.SyntaxTree[]]@(foreach ($file in $sources) {
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName), $parse, $file.FullName,
        [Text.Encoding]::UTF8)
})
$refs = [Microsoft.CodeAnalysis.MetadataReference[]]@(foreach ($path in @($unityRefs) + @($runtimeRefs)) {
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path)
})
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).
    WithAllowUnsafe($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).
    WithAssemblyIdentityComparer([Microsoft.CodeAnalysis.DesktopAssemblyIdentityComparer]::Default)
$compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('OpenSekai.App', $trees, $refs, $options)
$work = Join-Path ([IO.Path]::GetTempPath()) 'medal-lab'
New-Item -ItemType Directory -Force $work | Out-Null
# The assembly is loaded from its bytes and its file deleted at once; sweep any an older version left.
Get-ChildItem $work -Filter 'OpenSekai.App.*.dll' | Where-Object LastWriteTime -lt (Get-Date).AddHours(-1) |
    Remove-Item -ErrorAction SilentlyContinue
$dll = Join-Path $work ("OpenSekai.App.{0}.dll" -f [Guid]::NewGuid().ToString('N'))
$emit = [Microsoft.CodeAnalysis.FileSystemExtensions]::Emit($compilation, $dll)
$errors = $emit.Diagnostics | Where-Object { $_.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Error }
if (-not $emit.Success -and -not $CompileOnly) {
    # Several series are drawn at once, each in its own SpecialPlateArt.<Name>.cs. When only such files fail, they are
    # probably half written by someone else: each stands in as a stub whose factories return null, and the rest is drawn.
    $failing = @($errors | ForEach-Object { $_.Location.SourceTree.FilePath } | Select-Object -Unique)
    $stubs = @{}
    foreach ($path in $failing) {
        if (-not $path -or (Split-Path -Leaf $path) -notmatch '^SpecialPlateArt\.\w+\.cs$') { $stubs = $null; break }
        $names = @([regex]::Matches([IO.File]::ReadAllText($path), 'private static SpecialPlateArt (\w+)\(in MedalStep step\)') |
            ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
        if ($names.Count -eq 0) { $stubs = $null; break }
        $stubs[$path] = 'namespace OpenSekai.App.UI { internal abstract partial class SpecialPlateArt { ' +
            (($names | ForEach-Object { "private static SpecialPlateArt $_(in MedalStep step) => null;" }) -join ' ') + ' } }'
    }

    if ($stubs -and $stubs.Count -gt 0) {
        foreach ($path in $stubs.Keys) {
            $old = $trees | Where-Object { $_.FilePath -eq $path }
            $compilation = $compilation.ReplaceSyntaxTree($old,
                [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($stubs[$path], $parse, $path, [Text.Encoding]::UTF8))
            $first = $errors | Where-Object { $_.Location.SourceTree.FilePath -eq $path } | Select-Object -First 1
            $line = $first.Location.GetLineSpan().StartLinePosition.Line + 1
            Write-Host ("stubbed {0} (it does not compile: line {1}: {2}); its series draws nothing this run" -f
                [IO.Path]::GetRelativePath($repoRoot, $path), $line, $first.GetMessage())
        }

        $emit = [Microsoft.CodeAnalysis.FileSystemExtensions]::Emit($compilation, $dll)
        $errors = $emit.Diagnostics | Where-Object { $_.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Error }
    }
}

if (-not $emit.Success) {
    foreach ($diagnostic in $errors | Select-Object -First 40) {
        $span = $diagnostic.Location.GetLineSpan()
        $file = if ($span.Path) { [IO.Path]::GetRelativePath($repoRoot, $span.Path) } else { '(no file)' }
        Write-Host ("{0}:{1}: {2}: {3}" -f $file, ($span.StartLinePosition.Line + 1), $diagnostic.Id, $diagnostic.GetMessage())
    }
    Remove-Item $dll -ErrorAction SilentlyContinue
    exit 1
}

if ($CompileOnly) {
    Write-Host 'compiled'
    Remove-Item $dll -ErrorAction SilentlyContinue
    exit 0
}

if (-not $Series -or -not $Out) { throw '-Series and -Out are needed unless -CompileOnly.' }

# ---------------------------------------------------------------- draw
$byName = @{}
foreach ($path in $unityRefs) { $byName[[IO.Path]::GetFileNameWithoutExtension($path)] = $path }
[AppDomain]::CurrentDomain.add_AssemblyResolve({
    param($sender, $e)
    $name = ([Reflection.AssemblyName]$e.Name).Name
    if ($byName.ContainsKey($name)) { return [Reflection.Assembly]::LoadFrom($byName[$name]) }
    return $null
})
try {
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
    Remove-Item $dll -ErrorAction SilentlyContinue
    $lab = $assembly.GetType('OpenSekai.App.UI.MedalLab')
    $report = $lab.GetMethod('Run').Invoke($null, @($Series, [IO.Path]::GetFullPath($Out), [float]$Scale,
        [float[]]@($Times | ForEach-Object { [float]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) }),
        [int[]]@($Levels | ForEach-Object { [int]$_ }), [string[]]$Only))
    Write-Host $report
}
catch {
    $inner = $_.Exception
    while ($inner.InnerException) { $inner = $inner.InnerException }
    Write-Host ("medal lab failed: {0}`n{1}" -f $inner.Message, $inner.StackTrace)
    exit 1
}
finally {
    Remove-Item $dll -ErrorAction SilentlyContinue
}
