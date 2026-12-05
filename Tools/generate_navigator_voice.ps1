param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Run this script with Windows PowerShell 5.1 (powershell.exe).'
}

Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
$streamType = [Windows.Media.SpeechSynthesis.SpeechSynthesisStream, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() |
    Where-Object {
        $_.Name -eq 'AsTask' -and $_.IsGenericMethodDefinition -and
        $_.GetGenericArguments().Length -eq 1 -and $_.GetParameters().Length -eq 1 -and
        $_.GetParameters()[0].ParameterType.GetGenericTypeDefinition().FullName -eq
            'Windows.Foundation.IAsyncOperation`1'
    } | Select-Object -First 1
if ($null -eq $asTask) { throw 'WinRT async bridge is unavailable.' }

function Await-WinRt($operation, [Type]$resultType) {
    $task = $asTask.MakeGenericMethod($resultType).Invoke($null, @($operation))
    if (-not $task.Wait(15000)) { throw 'Speech operation timed out.' }
    return $task.GetAwaiter().GetResult()
}
$voice = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices |
    Where-Object { $_.Language -eq 'ko-KR' } | Select-Object -First 1
if ($null -eq $voice) { throw 'A Korean Windows speech voice is required.' }

$synth = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$synth.Voice = $voice
Write-Output "Using voice: $($voice.DisplayName)"
$folder = Join-Path $ProjectRoot 'Assets/AlmostDelivered/Resources/Navigator'
$lines = (Get-Content -LiteralPath (Join-Path $folder 'lines.json') -Raw -Encoding UTF8 |
    ConvertFrom-Json).lines

foreach ($line in $lines) {
    if ($line.id -notmatch '^[A-Za-z0-9]+$') { throw "Invalid cue ID: $($line.id)" }
    $operation = $synth.SynthesizeTextToStreamAsync([string]$line.text)
    $stream = Await-WinRt $operation $streamType
    try {
        $reader = New-Object Windows.Storage.Streams.DataReader($stream.GetInputStreamAt(0))
        try {
            $count = [uint32]$stream.Size
            $load = $reader.LoadAsync($count)
            $null = Await-WinRt $load ([uint32])
            $bytes = New-Object byte[] $count
            $reader.ReadBytes($bytes)
            [System.IO.File]::WriteAllBytes((Join-Path $folder ($line.id + '.wav')), $bytes)
        }
        finally { $reader.Dispose() }
    }
    finally { $stream.Dispose() }
    Write-Output "Generated: $($line.id)"
}

$synth.Dispose()
