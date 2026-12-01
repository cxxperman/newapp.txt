# Пересобирает картинки README в docs\: гифки сцен (--record), снимок окна (--demo --shot) и значок (--icon).
# Исходники не трогает; кадры пишутся во временную папку и потом убираются. Нужны собранный NewApp.exe и ffmpeg.
#   powershell -ExecutionPolicy Bypass -File tools\gifs.ps1 путь\к\kit.txt
param([Parameter(Mandatory = $true)][string]$Kit)
$ErrorActionPreference = 'Stop'
$name   = 'NewApp'                # имя файла программы
$scenes = @('hero', 'hub')        # те же, что Recorder.Scenes в src\Recorder.cs
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$exe  = Join-Path $root "$name.exe"
$docs = Join-Path $root 'docs'
$gif  = Join-Path $Kit 'tools\gif.ps1'
if (-not (Test-Path $gif)) { throw "Это не папка kit.txt: $Kit" }
if (-not (Test-Path $exe)) { throw "Сначала соберите программу: build.ps1" }
New-Item -ItemType Directory -Force $docs | Out-Null

# Программа — оконная: ждём её выхода и смотрим код
function Invoke-App([string[]]$arguments) {
    $p = Start-Process $exe -ArgumentList $arguments -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "$name.exe $($arguments -join ' ') — код выхода $($p.ExitCode)" }
}

$tmp = Join-Path ([IO.Path]::GetTempPath()) "${name}Gifs_$PID"
try {
    foreach ($s in $scenes) {
        $frames = Join-Path $tmp $s
        Invoke-App @('--record', "`"$frames`"", '--scene', $s)
        & powershell -NoProfile -ExecutionPolicy Bypass -File $gif -Frames $frames -Out (Join-Path $docs "$s.gif")
        if ($LASTEXITCODE -ne 0) { throw "Гифка $s не собралась" }
    }
    Invoke-App @('--demo', '--shot', "`"$(Join-Path $docs 'screenshot.png')`"")
    Invoke-App @('--icon', "`"$(Join-Path $docs 'icon.png')`"")
    "OK: docs\" + (($scenes | ForEach-Object { "$_.gif" }) -join ', ') + ', screenshot.png, icon.png'
}
finally { Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }
