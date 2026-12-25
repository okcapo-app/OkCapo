# Prepara lo zip per gli amici: programma, foglio con versione e dimensione vere, licenze dei caratteri. Poi lo riapre e controlla.
$ErrorActionPreference = 'Stop'; $r = $PSScriptRoot; $utf = New-Object Text.UTF8Encoding $true
$exe = Join-Path $r 'pronto\OkCapo.exe'; $out = Join-Path $r 'per-gli-amici'; $tmp = Join-Path $out 'OkCapo'; $zip = Join-Path $out 'OkCapo.zip'
if (Test-Path $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Confirm:$false }; if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Confirm:$false }
$null = New-Item -ItemType Directory -Force $tmp; Copy-Item $exe $tmp
$ver = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion -replace '\.0\.0$', ''; $len = (Get-Item $exe).Length; $sha = (Get-FileHash $exe -Algorithm SHA256).Hash
$t = [IO.File]::ReadAllText((Join-Path $r 'LEGGIMI.txt')).Replace('%VERSIONE%', $ver).Replace('%DATA%', (Get-Date).ToString('dd/MM/yyyy')).Replace('%BYTE%', $len.ToString('N0', [Globalization.CultureInfo]::GetCultureInfo('it-IT'))).Replace('%IMPRONTA%', $sha)
if ($t -cmatch '%(?!LOCALAPPDATA%|APPDATA%)[A-Z]+%') { throw "Resta un segnaposto: $($Matches[0])" }
[IO.File]::WriteAllText((Join-Path $tmp 'LEGGIMI.txt'), ($t -replace "`r?`n", "`r`n"), $utf)
$c = Join-Path $r 'src\caratteri'; $l = "I caratteri usati da OkCapo e la loro licenza.`n`n===== BARLOW =====`n`n" + [IO.File]::ReadAllText("$c\barlow-licenza.txt").Trim() + "`n`n`n===== IBM PLEX MONO =====`n`n" + [IO.File]::ReadAllText("$c\ibmplexmono-licenza.txt").Trim() + "`n"
[IO.File]::WriteAllText((Join-Path $tmp 'CARATTERI-LICENZA.txt'), ($l -replace "`r?`n", "`r`n"), $utf)
Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory($tmp, $zip, 'Optimal', $false)
$z = [IO.Compression.ZipFile]::OpenRead($zip); try { foreach ($e in $z.Entries) { "  $($e.FullName)  $($e.Length) byte" }; $s = $z.GetEntry('OkCapo.exe').Open(); $h = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($s)).Replace('-', ''); $s.Close() } finally { $z.Dispose() }
if ($h -ne $sha) { throw 'Il programma dentro lo zip non e uguale' }
Remove-Item -LiteralPath $tmp -Recurse -Confirm:$false
"OK: $zip  $((Get-Item $zip).Length) byte. Versione $ver, programma $len byte, impronta $sha"
