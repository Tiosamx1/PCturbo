# Compila e publica a versão que está em src\Programa.cs. Os apps instalados passam a oferecer a atualização.
param([Parameter(Mandatory)][string]$Notas)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (git status --porcelain) { throw 'Há mudanças sem commit.' }
git fetch -q origin
if ((git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw 'Envie o código com git push antes de publicar.' }
& "$PSScriptRoot\compilar.ps1"
if ($LASTEXITCODE -ne 0) { throw 'Não compilou.' }
$v = [Reflection.AssemblyName]::GetAssemblyName("$PSScriptRoot\PCTurbo.exe").Version
$tag = if ($v.Build -gt 0) { "v$($v.ToString(3))" } else { "v$($v.ToString(2))" }
gh release create $tag "$PSScriptRoot\PCTurbo.exe" --repo Tiosamx1/PCturbo --target main --title "PC Turbo $($tag.Substring(1))" --notes $Notas
exit $LASTEXITCODE
