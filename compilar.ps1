param([switch]$Teste, [switch]$Nova)
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$saida = if ($Teste) { "$PSScriptRoot\teste\PCTurbo-teste.exe" } else { "$PSScriptRoot\PCTurbo.exe" }
$def = if ($Teste) { if ($Nova) { '/define:TESTE;NOVA' } else { '/define:TESTE' } } else { '/define:FINAL' }
if ($Nova) { $saida = "$PSScriptRoot\teste\nova\PCTurbo.exe" }
$man = if ($Teste) { 'teste.manifest' } else { 'app.manifest' }
New-Item -ItemType Directory -Force (Split-Path $saida) | Out-Null
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ "/win32icon:$PSScriptRoot\src\icone.ico" /codepage:65001 /nowarn:618 $def "/out:$saida" "/win32manifest:$PSScriptRoot\src\$man" `
  "/resource:$PSScriptRoot\src\Janela.xaml,Janela.xaml" "/lib:$fw,$fw\WPF" /r:System.dll /r:System.Core.dll /r:System.Management.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll /r:System.Xaml.dll `
  /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -eq 0) { "Pronto: $saida" }
exit $LASTEXITCODE
