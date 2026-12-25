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

# Synthetic i18n catalog, preference parsing, bilingual diagnostics, and WinForms layout tests
$appStringsType = $assembly.GetType('MobaXtermPasswordRecovery.Utils.AppStrings')
$appLanguageType = $assembly.GetType('MobaXtermPasswordRecovery.Utils.AppLanguage')
$zhEnum = [Enum]::Parse($appLanguageType, 'ZhCn')
$enEnum = [Enum]::Parse($appLanguageType, 'EnUs')

$getCatalog = $appStringsType.GetMethod('GetStaticCatalog', [Reflection.BindingFlags]'Static,NonPublic')
$zhCatalog = $getCatalog.Invoke($null, [object[]]@($zhEnum))
$enCatalog = $getCatalog.Invoke($null, [object[]]@($enEnum))
if ($zhCatalog.Count -lt 40 -or $zhCatalog.Count -ne $enCatalog.Count) {
    throw "i18n static catalog size mismatch (zh=$($zhCatalog.Count), en=$($enCatalog.Count))."
}
foreach ($keyName in $zhCatalog.Keys) {
    $zhVal = $zhCatalog[$keyName]
    $enVal = $enCatalog[$keyName]
    if ([string]::IsNullOrWhiteSpace($zhVal) -or [string]::IsNullOrWhiteSpace($enVal)) {
        throw "Empty i18n string for key $keyName."
    }
    if ($zhVal -ceq $enVal) {
        throw "Untranslated i18n key detected: $keyName"
    }
}
$passed++

$parseLang = $appStringsType.GetMethod('ParseLanguageCode', [Reflection.BindingFlags]'Static,NonPublic')
if ($parseLang.Invoke($null, [object[]]@('en-US', $zhEnum)) -ne $enEnum) { throw 'ParseLanguageCode en-US failed.' }
if ($parseLang.Invoke($null, [object[]]@('zh-CN', $enEnum)) -ne $zhEnum) { throw 'ParseLanguageCode zh-CN failed.' }
if ($parseLang.Invoke($null, [object[]]@('unknown', $enEnum)) -ne $enEnum) { throw 'ParseLanguageCode fallback failed.' }
$passed++

# Verify bilingual diagnostics in MobaXterm.Run (English mode)
$currentLangProp = $appStringsType.GetProperty('CurrentLanguage', [Reflection.BindingFlags]'Static,Public')
$savedLang = $currentLangProp.GetValue($null)
$tempEnIni = [IO.Path]::Combine([IO.Path]::GetTempPath(), "moba-synth-en-$([Guid]::NewGuid().ToString('N')).ini")
try {
    $currentLangProp.SetValue($null, $enEnum)
    @(
        '[Misc]'
        "SessionP=$sessionP"
        '[Sesspass]'
        "$principalCaseVariant=$strippedMaster"
        '[Passwords]'
        "en-test@demo=$oldPassCt"
    ) | Set-Content -LiteralPath $tempEnIni -Encoding UTF8

    $enCaptured = [Collections.Generic.List[string]]::new()
    $enHandler = [Action[string]]{ param($line) $enCaptured.Add($line) }
    $loggerType.GetEvent('MessageLogged').AddEventHandler($null, $enHandler)
    try {
        $loggerType.GetMethod('Initialize').Invoke($null, [object[]]@($false, $null))
        $instEn = [Activator]::CreateInstance($mobaType)
        $mobaType.GetMethod('Run').Invoke($instEn, [object[]]@(,[string[]]@($tempEnIni)))
    } finally {
        $loggerType.GetEvent('MessageLogged').RemoveEventHandler($null, $enHandler)
    }

    if (-not ($enCaptured | Where-Object { $_ -like '*INI loaded | SessionP: present; found protected entry*' })) {
        throw 'English diagnostic line was not produced in EnUs mode.'
    }
    if (-not ($enCaptured | Where-Object { $_ -like "*Password: $oldPassPlain" })) {
        throw 'English mode recovery did not recover expected password.'
    }
    $passed++
} finally {
    $currentLangProp.SetValue($null, $savedLang)
    if (Test-Path -LiteralPath $tempEnIni) { Remove-Item -LiteralPath $tempEnIni -Force }
}

# Verify MainForm runtime switching and layout geometry (no overlap, no right-edge clipping)
$formCheckScript = {
    param($mainFormType, $zhEnum, $enEnum)
    $form = [Activator]::CreateInstance($mainFormType)
    try {
        $form.CreateControl()
        $setLang = $mainFormType.GetMethod('SetLanguageForTesting', [Reflection.BindingFlags]'Instance,NonPublic')

        foreach ($pair in @(
            @{ Lang = $zhEnum; Title = 'MobaXterm 密码恢复工具'; Recover = '开始恢复'; Detect = '自动查找'; NoRun = '尚未执行恢复。'; Ready = '就绪' },
            @{ Lang = $enEnum; Title = 'MobaXterm Password Recovery'; Recover = 'Start Recovery'; Detect = 'Auto-Detect'; NoRun = 'No recovery has been run yet.'; Ready = 'Ready' },
            @{ Lang = $zhEnum; Title = 'MobaXterm 密码恢复工具'; Recover = '开始恢复'; Detect = '自动查找'; NoRun = '尚未执行恢复。'; Ready = '就绪' }
        )) {
            $setLang.Invoke($form, [object[]]@($pair.Lang))
            $form.PerformLayout()

            if ($form.Text -cne $pair.Title) { throw "Window title mismatch for $($pair.Lang): $($form.Text)" }

            $recoverBtn = $mainFormType.GetField('_recoverButton', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $detectBtn = $mainFormType.GetField('_detectButton', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $browseBtn = $mainFormType.GetField('_browseButton', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $resultBox = $mainFormType.GetField('_resultTextBox', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $statusLbl = $mainFormType.GetField('_statusLabel', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $safetyLbl = $mainFormType.GetField('_safetyLabel', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $copyBtn = $mainFormType.GetField('_copyButton', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $clearBtn = $mainFormType.GetField('_clearButton', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
            $langCombo = $mainFormType.GetField('_languageComboBox', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)

            if ($recoverBtn.Text -cne $pair.Recover) { throw "Recover button text mismatch: $($recoverBtn.Text)" }
            if ($detectBtn.Text -cne $pair.Detect) { throw "Detect button text mismatch: $($detectBtn.Text)" }
            if ($resultBox.Text.Trim() -cne $pair.NoRun) { throw "Initial result text mismatch: $($resultBox.Text)" }
            if ($statusLbl.Text -cne $pair.Ready) { throw "Status text mismatch: $($statusLbl.Text)" }

            $expectedIndex = if ($pair.Lang -eq $enEnum) { 1 } else { 0 }
            if ($langCombo.SelectedIndex -ne $expectedIndex) {
                throw "Language ComboBox index mismatch: $($langCombo.SelectedIndex)"
            }

            # Verify toolbar buttons and source buttons do not overlap and stay within parent width
            $toolbar = $recoverBtn.Parent
            foreach ($btn in @($recoverBtn, $copyBtn, $clearBtn)) {
                if ($btn.Width -le 0 -or $btn.Height -le 0) { throw "Control has zero size: $($btn.Text)" }
                if ($btn.Right -gt $toolbar.ClientSize.Width + 2) {
                    throw "Control clipped past toolbar width in $($pair.Lang): $($btn.Text) ($($btn.Right) > $($toolbar.ClientSize.Width))"
                }
            }
            if ($browseBtn.Bounds.IntersectsWith($detectBtn.Bounds)) {
                throw "Browse and Auto-Detect buttons overlap in $($pair.Lang)."
            }
            if ($statusLbl.Bounds.IntersectsWith($safetyLbl.Bounds)) {
                throw "Footer status and safety labels overlap in $($pair.Lang)."
            }
        }
    } finally {
        $form.Dispose()
    }
}

if ([Threading.Thread]::CurrentThread.GetApartmentState() -eq [Threading.ApartmentState]::STA) {
    & $formCheckScript $mainFormType $zhEnum $enEnum
} else {
    $rs = [RunspaceFactory]::CreateRunspace()
    $rs.ApartmentState = [Threading.ApartmentState]::STA
    $rs.ThreadOptions = [Management.Automation.Runspaces.PSThreadOptions]::ReuseThread
    $rs.Open()
    try {
        $ps = [PowerShell]::Create()
        $ps.Runspace = $rs
        $null = $ps.AddScript($formCheckScript).AddArgument($mainFormType).AddArgument($zhEnum).AddArgument($enEnum)
        $null = $ps.Invoke()
        if ($ps.HadErrors) {
            throw ($ps.Streams.Error[0].Exception)
        }
    } finally {
        $rs.Close()
        $rs.Dispose()
    }
}
$passed++

$aes.Dispose()
"Synthetic tests passed: $passed"
