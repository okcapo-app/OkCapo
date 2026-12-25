# Costruisce OkCapo.exe con il compilatore gia presente in Windows. Non scarica niente.
# -Prova: la versione per i controlli, che non si da a nessuno.
param([switch]$Prova)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot $(if ($Prova) { 'prova' } else { 'pronto' })
$name = if ($Prova) { 'OkCapoProva' } else { 'OkCapo' }
$exe = Join-Path $out "$name.exe"
$null = New-Item -ItemType Directory -Force $out
$ico = Join-Path $src 'icona.ico'
Write-Host '=== COSTRUISCO OKCAPO ===' -ForegroundColor Cyan
# I caratteri viaggiano dentro il programma: nel XAML si chiamano pack://application:,,,/caratteri/#Nome
$res = Join-Path $out "$name.g.resources"; Add-Type -AssemblyName System.Windows.Forms
$w = New-Object Resources.ResourceWriter $res
try { Get-ChildItem (Join-Path $src 'caratteri') -Filter *.ttf -ErrorAction SilentlyContinue | ForEach-Object { $w.AddResource("caratteri/$($_.Name.ToLowerInvariant())", (New-Object IO.MemoryStream (, [IO.File]::ReadAllBytes($_.FullName))), $true) }; $w.Generate() } finally { $w.Close() }
# Le novita stanno dentro il programma (pagina "Novita"). Se manca la versione che si sta costruendo ci si ferma: ogni aggiornamento deve dire cosa cambia.
$news = 'NOVITA.md' | ForEach-Object { Join-Path $PSScriptRoot $_ } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
$v = [regex]::Match([IO.File]::ReadAllText((Join-Path $src 'Core.cs')), 'AssemblyVersion\("(\d+\.\d+)\.').Groups[1].Value
if (-not $news -or [regex]::Match([IO.File]::ReadAllText($news), '(?m)^## (\d+\.\d+)\s*$').Groups[1].Value -ne $v) { Remove-Item -LiteralPath $res -Confirm:$false; Write-Host "MANCANO LE NOVITA DELLA $v" -ForegroundColor Red; exit 1 }
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$ref = 'System.Core', 'System.Management', 'System.Security', 'System.Xml', 'System.Xaml', 'WindowsBase', 'PresentationCore', 'PresentationFramework', 'UIAutomationTypes', 'UIAutomationProvider', 'System.Web.Extensions', 'System.Windows.Forms', 'System.Drawing', 'Microsoft.CSharp', 'System.ServiceProcess', 'System.IO.Compression' | ForEach-Object { "/r:$_.dll" }
$files = Get-ChildItem $src -Filter *.cs | Where-Object { ($Prova -or $_.Name -notlike 'Prova*.cs') } | ForEach-Object FullName
$extra = if ($Prova) { '/define:PROVA' } else { @() }
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /debug- /codepage:65001 /utf8output /warn:3 "/out:$exe" "/lib:$fw,$fw\WPF" $ref $extra "/win32icon:$ico" "/win32manifest:$src\app.manifest" "/resource:$src\Ui.xaml,Ui.xaml" "/resource:$ico,icona.ico" "/resource:$news,novita.md" "/resource:$res,$name.g.resources" $files
$code = $LASTEXITCODE; Remove-Item -LiteralPath $res -Confirm:$false
if ($code -ne 0) { Write-Host 'COSTRUZIONE NON RIUSCITA' -ForegroundColor Red; exit 1 }
Write-Host "OK: $(Split-Path $exe -Leaf) pronto, $([math]::Round((Get-Item $exe).Length / 1KB)) KB" -ForegroundColor Green
