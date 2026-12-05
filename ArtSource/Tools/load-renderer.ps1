Add-Type -AssemblyName System.Drawing, PresentationCore, WindowsBase, System.Xaml
$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.cs) + @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Core') -Filter *.cs)
# The dynamic-stage skin atlas layout is shared with the game, which reads the atlas by it.
$sources += Get-Item -LiteralPath (Join-Path $PSScriptRoot '..\..\Assets\Game\Runtime\OpenSekai.Core\NextSekai\NextSekaiSkinLayout.cs')
Add-Type -Path $sources.FullName -ReferencedAssemblies System.Drawing, PresentationCore, WindowsBase, System.Xaml, System.Core
