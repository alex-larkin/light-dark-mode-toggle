# Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
# Copyright © 2026 SIL Global
# SPDX-License-Identifier: MIT

<#
.SYNOPSIS
Draws the app's icon file, using the drawing code in the built app.
.DESCRIPTION
Run this after changing the icon design: build, run this script, then build again so that the exe
carries the new icon. Uses Windows PowerShell 5.1 and shows no prompts.
.PARAMETER ExePath
The built LightDarkToggle.exe; the Debug build by default. It is read into memory, so it is not locked.
.PARAMETER OutputPath
The .ico file to write; the project's Assets\app.ico by default.
.PARAMETER Color
The accent color, as "#RRGGBB" or the Windows color number.
.EXAMPLE
.\New-AppIcon.ps1
#>
[CmdletBinding()]
param(
    [string]$ExePath,
    [string]$OutputPath,
    [string]$Color = '#0078D7'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Set here, because Windows PowerShell 5.1 leaves $PSScriptRoot empty in parameter defaults.
$projectFolder = Join-Path -Path $PSScriptRoot -ChildPath '..\src\LightDarkToggle'
if (-not $ExePath) {
    $ExePath = Join-Path -Path $projectFolder -ChildPath 'bin\Debug\net48\LightDarkToggle.exe'
}
if (-not $OutputPath) {
    $OutputPath = Join-Path -Path $projectFolder -ChildPath 'Assets\app.ico'
}

Add-Type -AssemblyName PresentationCore, WindowsBase

# .NET resolves relative paths against the process folder, not the PowerShell location.
$exeFullPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ExePath)
$outputFullPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if (-not (Test-Path -LiteralPath $exeFullPath -PathType Leaf)) {
    throw "Build the app first. Not found: $exeFullPath"
}

$assembly = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($exeFullPath))
$rgbType = $assembly.GetType('LightDarkToggle.Core.Rgb', $true)
$iconWriterType = $assembly.GetType('LightDarkToggle.UI.IconWriter', $true)

$parseArguments = [object[]]@($Color, $null)
if (-not $rgbType.GetMethod('TryParse').Invoke($null, $parseArguments)) {
    throw "Not a color: $Color"
}

$iconWriterType.GetMethod('Write').Invoke($null, [object[]]@($outputFullPath, $parseArguments[1]))
Write-Output "Wrote $outputFullPath"
