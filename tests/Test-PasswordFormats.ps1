param([string]$AssemblyPath = "$PSScriptRoot\..\bin\Release\net8.0-windows\win-x64\MobaXtermPasswordRecovery.dll")
$ErrorActionPreference = 'Stop'
# Synthetic fixtures only. Never load real configuration in regression tests.
$resolvedAssembly = (Resolve-Path $AssemblyPath).Path
$assemblyDir = Split-Path -Parent $resolvedAssembly
$protectedDataDll = Join-Path $assemblyDir 'System.Security.Cryptography.ProtectedData.dll'
if (Test-Path -LiteralPath $protectedDataDll) {
    $null = [Reflection.Assembly]::LoadFrom($protectedDataDll)
}
$assembly = [Reflection.Assembly]::LoadFrom($resolvedAssembly)
$mobaType = $assembly.GetType('MobaXtermPasswordRecovery.Softwares.MobaXterm')
$loggerType = $assembly.GetType('MobaXtermPasswordRecovery.Utils.Logger')
$method = $mobaType.GetMethod('DecryptMasterCiphertext', [Reflection.BindingFlags]'Static,NonPublic')
$aes = [Security.Cryptography.Aes]::Create()
$key = [byte[]](0..31)
$aes.Key = $key
$oldIV = $aes.EncryptEcb([byte[]]::new(16), [Security.Cryptography.PaddingMode]::None)
$salt = 'AbCdEf0123456789+X'
$newIV = [Text.Encoding]::ASCII.GetBytes($salt.Substring(0,16))
$passed = 0
foreach ($plain in @('a', 'synthetic-password-123!', '中文密码-测试', '  spaces  ', ('x' * 64))) {
    foreach ($newFormat in @($false, $true)) {
        $iv = if ($newFormat) { $newIV } else { $oldIV }
        $ct = $aes.EncryptCfb([Text.Encoding]::UTF8.GetBytes($plain), $iv, [Security.Cryptography.PaddingMode]::None, 8)
        $record = [Convert]::ToBase64String($ct)
        if ($newFormat) { $record = '_@' + $salt + $record }
        $actual = $method.Invoke($null, [object[]]@($record, $key))
        if ($actual -cne $plain) { throw 'Synthetic round-trip mismatch.' }
        $passed++
    }
}
foreach ($record in @('_@', '_@short', ('_@' + ('!' * 18) + 'AAAA'), ('_@' + $salt + '???'), '???')) {
    $rejected = $false
    try { $null = $method.Invoke($null, [object[]]@($record, $key)) } catch { $rejected = $true }
    if (!$rejected) { throw 'Malformed record was accepted.' }
    $passed++
}

# Synthetic INI tests: case-mismatched [Sesspass] / SessionP, duplicate [Macros], and case-distinct [Passwords]
function Invert-AsciiCase([string]$text) {
    $chars = $text.ToCharArray()
    for ($i = 0; $i -lt $chars.Length; $i++) {
        if ($chars[$i] -ge 'a' -and $chars[$i] -le 'z') { $chars[$i] = [char]::ToUpperInvariant($chars[$i]) }
        elseif ($chars[$i] -ge 'A' -and $chars[$i] -le 'Z') { $chars[$i] = [char]::ToLowerInvariant($chars[$i]) }
    }
    return -join $chars
}

$sessionP = '123456789012'
$principalExact = "$env:USERNAME@$env:COMPUTERNAME"
$principalCaseVariant = "$(Invert-AsciiCase $env:USERNAME)@$(Invert-AsciiCase $env:COMPUTERNAME)"
$keyBase64Bytes = [Text.Encoding]::UTF8.GetBytes([Convert]::ToBase64String($key))
$protectedBlob = [Security.Cryptography.ProtectedData]::Protect(
    $keyBase64Bytes,
    [Text.Encoding]::UTF8.GetBytes($sessionP),
    [Security.Cryptography.DataProtectionScope]::CurrentUser
)
$strippedMaster = [Convert]::ToBase64String($protectedBlob[20..($protectedBlob.Length - 1)])

$oldPassPlain = 'old-v20-pass!'
$newPassPlain = 'new-v26-pass!'
$credPassPlain = 'cred-pass-123'
$oldPassCt = [Convert]::ToBase64String($aes.EncryptCfb([Text.Encoding]::UTF8.GetBytes($oldPassPlain), $oldIV, [Security.Cryptography.PaddingMode]::None, 8))
$newPassCt = '_@' + $salt + [Convert]::ToBase64String($aes.EncryptCfb([Text.Encoding]::UTF8.GetBytes($newPassPlain), $newIV, [Security.Cryptography.PaddingMode]::None, 8))
$credPassCt = [Convert]::ToBase64String($aes.EncryptCfb([Text.Encoding]::UTF8.GetBytes($credPassPlain), $oldIV, [Security.Cryptography.PaddingMode]::None, 8))

$tempIni = [IO.Path]::Combine([IO.Path]::GetTempPath(), "moba-synth-$([Guid]::NewGuid().ToString('N')).ini")
try {
    @(
        '[Macros]'
        'dup=first'
        'dup=second'
        '[Misc]'
        "sessionp=$sessionP"
        '[Sesspass]'
        "$principalCaseVariant=$strippedMaster"
        'other12chars=AAAA'
        '[Passwords]'
        "SyntheticUser@demo-host=$oldPassCt"
        "syntheticuser@demo-host=$newPassCt"
        '[Credentials]'
        "synth-cred=demo:$credPassCt"
    ) | Set-Content -LiteralPath $tempIni -Encoding UTF8

    $parseIni = $mobaType.GetMethod('ParseIniFile', [Reflection.BindingFlags]'Static,NonPublic')
    $findSection = $mobaType.GetMethod('FindSection', [Reflection.BindingFlags]'Static,NonPublic')
    $findKey = $mobaType.GetMethod('FindKeyValue', [Reflection.BindingFlags]'Static,NonPublic')

    $iniData = $parseIni.Invoke($null, [object[]]@($tempIni))
    $pwSection = $findSection.Invoke($null, [object[]]@($iniData, 'Passwords'))
    if ($pwSection.Count -ne 2) { throw "Case-distinct [Passwords] entries were collapsed (count=$($pwSection.Count))." }
    $passed++

    $sessSection = $findSection.Invoke($null, [object[]]@($iniData, 'Sesspass'))
    $matchedMaster = $findKey.Invoke($null, [object[]]@($sessSection, $principalExact))
    if ($matchedMaster -cne $strippedMaster) { throw 'Case-insensitive [Sesspass] lookup failed.' }
    $passed++

    $miscSection = $findSection.Invoke($null, [object[]]@($iniData, 'Misc'))
    $matchedSessionP = $findKey.Invoke($null, [object[]]@($miscSection, 'SessionP'))
    if ($matchedSessionP -cne $sessionP) { throw 'Case-insensitive SessionP lookup failed.' }
    $passed++

    $captured = [Collections.Generic.List[string]]::new()
    $handler = [Action[string]]{ param($line) $captured.Add($line) }
    $loggerType.GetEvent('MessageLogged').AddEventHandler($null, $handler)
    try {
        $loggerType.GetMethod('Initialize').Invoke($null, [object[]]@($false, $null))
        $instance = [Activator]::CreateInstance($mobaType)
        $mobaType.GetMethod('Run').Invoke($instance, [object[]]@(,[string[]]@($tempIni)))
    } finally {
        $loggerType.GetEvent('MessageLogged').RemoveEventHandler($null, $handler)
    }

    $failures = @($captured | Where-Object { $_.StartsWith('[-]') })
    if ($failures.Count -ne 0) { throw "Synthetic INI Run produced failure lines: $($failures -join ' | ')" }
    foreach ($expected in @($oldPassPlain, $newPassPlain, $credPassPlain)) {
        if (-not ($captured | Where-Object { $_ -like "*Password: $expected" })) {
            throw "Synthetic INI Run did not recover expected password."
        }
        $passed++
    }
} finally {
    if (Test-Path -LiteralPath $tempIni) { Remove-Item -LiteralPath $tempIni -Force }
}

# Synthetic MainForm portable INI history detection tests
$mainFormType = $assembly.GetType('MobaXtermPasswordRecovery.MainForm')
$extractExe = $mainFormType.GetMethod('ExtractExePathFromHistoryEntry', [Reflection.BindingFlags]'Static,NonPublic')
$selectIni = $mainFormType.GetMethod('SelectIniFromExecutableHistory', [Reflection.BindingFlags]'Static,NonPublic')

if ($null -ne $extractExe.Invoke($null, [object[]]@('C:\Tools\MobaXtermPasswordRecovery.exe.FriendlyAppName'))) {
    throw 'Recovery tool executable was not excluded from MobaXterm history detection.'
}
$passed++
if ($null -ne $extractExe.Invoke($null, [object[]]@('C:\Users\demo\AppData\Local\Temp\mxt264\MobaXterm_Personal_26.4.exe'))) {
    throw 'Temp folder executable was not excluded from MobaXterm history detection.'
}
$passed++

$detectRoot = Join-Path (Resolve-Path "$PSScriptRoot\..\obj").Path "moba-detect-$([Guid]::NewGuid().ToString('N'))"
$dirOld = Join-Path $detectRoot 'v20'
$dirNew = Join-Path $detectRoot 'v26'
try {
    $null = New-Item -ItemType Directory -Path $dirOld, $dirNew -Force
    $iniOld = Join-Path $dirOld 'MobaXterm.ini'
    $iniNew = Join-Path $dirNew 'MobaXterm.ini'
    Set-Content -LiteralPath $iniOld -Value '[Misc]' -Encoding UTF8
    Set-Content -LiteralPath $iniNew -Value '[Misc]' -Encoding UTF8
    [IO.File]::SetLastWriteTimeUtc($iniOld, [DateTime]::UtcNow.AddDays(-2))
    [IO.File]::SetLastWriteTimeUtc($iniNew, [DateTime]::UtcNow.AddMinutes(-1))

    $entries = [string[]]@(
        'C:\Tools\MobaXtermPasswordRecovery.exe'
        "$dirOld\MobaXterm_Personal_20.2.exe"
        "$dirNew\MobaXterm_Personal_26.4.exe.FriendlyAppName"
    )
    $selected = $selectIni.Invoke($null, [object[]]@(,$entries))
    if ($selected -ine $iniNew) {
        throw "History detection did not pick newest MobaXterm.ini (got: $selected)."
    }
    $passed++
} finally {
    if (Test-Path -LiteralPath $detectRoot) { Remove-Item -LiteralPath $detectRoot -Recurse -Force }
}

$aes.Dispose()
"Synthetic tests passed: $passed"
