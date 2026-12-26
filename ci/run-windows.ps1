# Runs every case and checks what the server inside the app received
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force results | Out-Null
$exe = (Get-ChildItem -Recurse -Filter Repro.exe bin/Release | Select-Object -First 1).FullName

# Following a link loses the new cookie, the other cases send and keep it
$expected = [ordered]@{
	'link' = 'sent=no inContainer=no'
	'changed' = 'sent=no inContainer=no'
	'source' = 'sent=yes inContainer=yes'
	'workaround' = 'sent=yes inContainer=yes'
}
$failed = $false

foreach ($case in $expected.Keys) {
	$log = Join-Path $PWD "results/windows-$case.log"
	$env:REPRO_CASE = $case
	$env:REPRO_LOG = $log
	# Every case starts without stored cookies
	$env:WEBVIEW2_USER_DATA_FOLDER = Join-Path ([System.IO.Path]::GetTempPath()) "cookierepro-$case-$([guid]::NewGuid())"
	$app = Start-Process $exe -PassThru

	foreach ($attempt in 1..90) {
		Start-Sleep -Seconds 1
		if ($app.HasExited -or ((Test-Path $log) -and (Select-String -Path $log -SimpleMatch "case=$case DONE" -Quiet))) { break }
	}

	$text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
	$actual = if ($text -match "case=$case DONE (sent=(yes|no) inContainer=(yes|no))") { $Matches[1] } else { 'unknown' }

	if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force }

	Write-Host "--- $case"
	Write-Host $text
	"RESULT windows case=$case $actual, expected $($expected[$case])" | Tee-Object -FilePath results/windows-results.txt -Append
	if ($actual -ne $expected[$case]) { $failed = $true }
}

if ($failed) { exit 1 }
