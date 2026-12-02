# Draws the πPhone's app icons (PiIcons.cs) into Assets/PiPhone/Resources/PiPhone/icons, or the folder you give it.
param([string]$dest = (Join-Path $PSScriptRoot "..\Assets\PiPhone\Resources\PiPhone\icons"))
Add-Type -Path (Join-Path $PSScriptRoot "PiIcons.cs") -ReferencedAssemblies System.Drawing
[PiIcons]::Run([System.IO.Path]::GetFullPath($dest), (Join-Path $PSScriptRoot "art\discord-logo-vecteezy.png"))
"Icons drawn in $dest"
