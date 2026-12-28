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
# O app lê este arquivo para saber da versão nova, sem depender do limite de consultas da API do GitHub.
$exe = Get-Item "$PSScriptRoot\PCTurbo.exe"
$info = @{ tag_name = $tag; body = $Notas; assets = @(@{ name = 'PCTurbo.exe'; size = $exe.Length; digest = 'sha256:' + (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower(); browser_download_url = "https://github.com/Tiosamx1/PCturbo/releases/download/$tag/PCTurbo.exe" }) }
$json = Join-Path ([IO.Path]::GetTempPath()) 'versao.json'
[IO.File]::WriteAllText($json, ($info | ConvertTo-Json -Depth 5))
gh release create $tag "$PSScriptRoot\PCTurbo.exe" $json --repo Tiosamx1/PCturbo --target main --title "PC Turbo $($tag.Substring(1))" --notes $Notas
exit $LASTEXITCODE
