using System.Globalization;
using Microsoft.Win32;

namespace MobaXtermPasswordRecovery.Utils;

internal enum AppLanguage
{
    ZhCn,
    EnUs,
}

internal static class AppStrings
{
    private const string PreferenceRegistryPath = @"Software\MobaXtermPasswordRecovery";
    private const string LanguageValueName = "Language";

    private static AppLanguage _currentLanguage = LoadSavedLanguage();

    public static AppLanguage CurrentLanguage
    {
        get => _currentLanguage;
        set => _currentLanguage = value;
    }

    public static bool IsEnglish => _currentLanguage == AppLanguage.EnUs;

    internal static AppLanguage GetDefaultLanguageForCulture(CultureInfo? culture)
    {
        string name = culture?.Name ?? string.Empty;
        return name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.ZhCn
            : AppLanguage.EnUs;
    }

    internal static AppLanguage ParseLanguageCode(string? code, AppLanguage fallback)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return fallback;
        }

        string trimmed = code.Trim();
        if (trimmed.StartsWith("en", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.EnUs;
        }

        if (trimmed.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.ZhCn;
        }

        return fallback;
    }

    internal static string ToLanguageCode(AppLanguage language) =>
        language == AppLanguage.EnUs ? "en-US" : "zh-CN";

    public static AppLanguage LoadSavedLanguage()
    {
        AppLanguage fallback = GetDefaultLanguageForCulture(CultureInfo.CurrentUICulture);
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PreferenceRegistryPath);
            string? saved = key?.GetValue(LanguageValueName) as string;
            return ParseLanguageCode(saved, fallback);
        }
        catch
        {
            return fallback;
        }
    }

    public static void SaveLanguagePreference(AppLanguage language)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.CreateSubKey(PreferenceRegistryPath);
            key?.SetValue(LanguageValueName, ToLanguageCode(language), RegistryValueKind.String);
        }
        catch
        {
            // Persisting UI language preference is best-effort and must not block the app.
        }
    }

    private static string T(string zh, string en) => IsEnglish ? en : zh;

    // MainForm static UI strings
    public static string WindowTitle => T("MobaXterm 密码恢复工具", "MobaXterm Password Recovery");
    public static string HeaderTitle => T("MobaXterm 密码恢复工具", "MobaXterm Password Recovery");
    public static string LanguageLabel => "语言 / Language:";
    public static string Description => T(
        "请选择配置来源，然后点击“开始恢复”。结果只显示在当前窗口，不会写入日志文件。",
        "Select a configuration source and click \"Start Recovery\". Results are shown only in this window and are never written to files."
    );
    public static string SourceGroupTitle => T("1. 选择配置来源", "1. Configuration Source");
    public static string AutoModeRadioText => T(
        "自动检测安装版或注册表配置",
        "Auto-detect installed edition or Windows registry"
    );
    public static string IniModeRadioText => T(
        "便携版 MobaXterm.ini",
        "Portable MobaXterm.ini"
    );
    public static string IniPathPlaceholder => T(
        "请选择 MobaXterm.ini 文件",
        "Select a MobaXterm.ini file"
    );
    public static string BrowseButtonText => T("浏览...", "Browse...");
    public static string DetectButtonText => T("自动查找", "Auto-Detect");
    public static string SourceHint => T(
        "提示：便携版的 INI 通常与 MobaXterm.exe 位于同一目录。使用 DPAPI 时必须在原电脑、原 Windows 用户下运行。",
        "Tip: Portable INI is usually next to MobaXterm.exe. DPAPI-protected data must be recovered on the original PC and Windows user account."
    );
    public static string ResultGroupTitle => T("2. 恢复结果", "2. Recovery Results");
    public static string RecoverButtonText => T("开始恢复", "Start Recovery");
    public static string ShowPasswordsCheckBoxText => T("显示明文密码", "Show Plaintext Passwords");
    public static string CopyButtonText => T("复制当前显示内容", "Copy Displayed Output");
    public static string ClearButtonText => T("清空", "Clear");
    public static string NoRecoveryYetText => T("尚未执行恢复。", "No recovery has been run yet.");
    public static string SafetyLabelText => T(
        "仅用于本人拥有或已获授权管理的凭据",
        "For your own or explicitly authorized credentials only"
    );

    // MainForm status messages
    public static string StatusReady => T("就绪", "Ready");
    public static string StatusConfigFound => T("已找到配置文件", "Configuration file found");
    public static string StatusBusy => T("正在读取并恢复凭据...", "Reading and recovering credentials...");
    public static string StatusCompletedWithFailures(int passwordCount, int failedCount) => IsEnglish
        ? $"Done: {passwordCount} recovered, {failedCount} skipped (see details above)"
        : $"处理结束：显示 {passwordCount} 条，失败 {failedCount} 条；请查看原因";
    public static string StatusCompletedSuccess(int passwordCount) => IsEnglish
        ? $"Done: {passwordCount} password record(s) recovered"
        : $"完成：找到 {passwordCount} 条密码记录";
    public static string StatusCompletedEmpty => T(
        "完成，但没有找到可显示的密码记录",
        "Done: no displayable password records were found"
    );
    public static string StatusError => T(
        "恢复失败，请查看结果区域中的错误信息",
        "Recovery failed; see the error details in the results area"
    );
    public static string StatusCopiedPlaintext => T(
        "已复制包含明文密码的内容，请注意保护剪贴板",
        "Copied output containing plaintext passwords; please protect your clipboard"
    );
    public static string StatusCopiedMasked => T(
        "已复制当前显示的脱敏内容",
        "Copied the currently displayed masked output"
    );

    // MainForm dialogs
    public static string BrowseDialogTitle => T("选择 MobaXterm.ini", "Select MobaXterm.ini");
    public static string BrowseDialogFilter => T(
        "MobaXterm 配置文件 (MobaXterm.ini)|MobaXterm.ini|INI 文件 (*.ini)|*.ini|所有文件 (*.*)|*.*",
        "MobaXterm Config (MobaXterm.ini)|MobaXterm.ini|INI Files (*.ini)|*.ini|All Files (*.*)|*.*"
    );
    public static string DetectNotFoundMessage => T(
        "没有自动找到 MobaXterm.ini。请点击“浏览...”手动选择文件。",
        "Could not automatically locate MobaXterm.ini. Click \"Browse...\" to select the file manually."
    );
    public static string DetectNotFoundTitle => T("未找到配置文件", "Configuration File Not Found");
    public static string InvalidIniMessage => T(
        "请选择一个有效的 MobaXterm.ini 文件。",
        "Please select a valid MobaXterm.ini file."
    );
    public static string InvalidIniTitle => T("配置文件无效", "Invalid Configuration File");
    public static string RecoveryFailedMessage(string detail) => IsEnglish
        ? $"Recovery failed:\r\n{detail}"
        : $"恢复失败：\r\n{detail}";
    public static string RecoveryFailedTitle => T("发生错误", "Error");
    public static string NothingToCopyMessage => T(
        "当前没有可复制的内容。",
        "There is currently nothing to copy."
    );
    public static string NoticeTitle => T("提示", "Notice");

    // Softwares/MobaXterm diagnostic strings
    public static string DiagMissingSessionP => T(
        "配置检查｜缺少 SessionP，旧版处理流程无法开始。",
        "Config check | Missing SessionP; legacy decryption cannot proceed."
    );
    public static string DiagMasterKeyDataDesc => T(
        "密钥数据检查｜当前 Windows 用户对应的保护数据",
        "Key data check | Protected Master Password data for the current Windows user"
    );
    public static string DiagDpapiUnlockFailed => T(
        "Windows 解锁｜DPAPI 无法访问保护数据。请确认使用保存时的电脑、Windows 用户及原配置。",
        "Windows unlock | DPAPI could not unprotect the key data. Confirm you are on the original PC, Windows user, and configuration."
    );
    public static string DiagDpapiReturnedDataDesc => T(
        "密钥数据检查｜Windows 解锁返回的数据",
        "Key data check | Data returned by Windows DPAPI unlock"
    );
    public static string DiagMasterKeyTooShort => T(
        "密钥数据检查｜Windows 解锁成功，但返回的密钥数据长度不足。",
        "Key data check | Windows unlock succeeded, but the returned key data is too short."
    );
    public static string DiagNewHeaderInvalid => T(
        "记录格式检查｜新版记录头不符合预期格式。",
        "Record format check | New-format record header is malformed."
    );
    public static string DiagSessionCiphertextDesc => T(
        "记录格式检查｜会话密文",
        "Record format check | Session ciphertext"
    );
    public static string DiagValueEmpty(string description) => IsEnglish
        ? $"{description} is empty."
        : $"{description}为空。";
    public static string DiagInvalidBase64(string description) => IsEnglish
        ? $"{description} is not valid Base64."
        : $"{description}不是有效的 Base64 格式。";
    public static string DiagIniReadFailed(string exceptionType) => IsEnglish
        ? $"INI read | Unable to read or parse configuration ({exceptionType})."
        : $"INI 读取｜无法读取或解析配置（{exceptionType}）。";
    public static string DiagNoSesspassSection => T(
        "无 [Sesspass] 节",
        "no [Sesspass] section"
    );
    public static string DiagSesspassNoMatch => T(
        "[Sesspass] 无当前 Windows 用户及电脑对应的非空条目",
        "[Sesspass] has no non-empty entry matching the current Windows user and machine"
    );
    public static string DiagSesspassMatched => T(
        "找到当前 Windows 用户及电脑对应的保护条目",
        "found protected entry for the current Windows user and machine"
    );
    public static string DiagIniReadSuccess(bool hasSessionP, string protectionStatus) => IsEnglish
        ? $"INI loaded | SessionP: {(hasSessionP ? "present" : "missing or empty")}; {protectionStatus}."
        : $"INI 读取成功｜SessionP：{(hasSessionP ? "已读取" : "缺失或为空")}；{protectionStatus}。";
    public static string DiagRecordTypeCredential => T("凭据记录", "Credential record");
    public static string DiagRecordTypeSession => T("会话记录", "Session record");
    public static string DiagRouteNotSelected => T("尚未选择", "not selected");
    public static string DiagRouteNewFormat => T("新版 _@", "new _@ format");
    public static string DiagRouteLegacyMaster => T("旧版 Master Password", "legacy Master Password");
    public static string DiagRouteLegacyNoMaster => T(
        "旧版无匹配 Master Password",
        "legacy without matching Master Password"
    );
    public static string DiagCiphertextEmpty => T(
        "记录格式检查｜记录的密文字段为空。",
        "Record format check | Record ciphertext field is empty."
    );
    public static string DiagNewFormatMissingMaster => T(
        "保护条目检查｜缺少当前 Windows 用户及电脑对应的 Master Password 数据。",
        "Protection entry check | Missing Master Password data for the current Windows user and machine."
    );
    public static string DiagMasterCiphertextInvalidBase64 => T(
        "记录格式检查｜找到 Master Password 保护条目，但此记录不是有效的 Base64。",
        "Record format check | Master Password entry was found, but this record is not valid Base64."
    );
    public static string DiagOutputEmpty => T(
        "结果校验｜所选流程返回空结果。",
        "Output check | Selected decryption flow returned an empty result."
    );
    public static string DiagOutputControlChars => T(
        "结果校验｜输出含控制字符，无法确认密码正确。",
        "Output check | Decrypted text contains control characters; cannot verify validity."
    );
    public static string DiagOutputReplacementChar => T(
        "结果校验｜输出含乱码替代符，无法确认密码正确。",
        "Output check | Decrypted text contains replacement characters; cannot verify validity."
    );
    public static string DiagRecordSkipped(string recordType, string route, string detail) => IsEnglish
        ? $"{recordType} skipped ({route}) | {detail}"
        : $"{recordType}跳过（{route}）｜{detail}";
    public static string DiagRecordSkippedUtf8(string recordType, string route) => IsEnglish
        ? $"{recordType} skipped ({route}) | Text decode | Decrypted output is not valid UTF-8."
        : $"{recordType}跳过（{route}）｜文本解码｜输出不是有效的 UTF-8。";
    public static string DiagRecordSkippedException(string recordType, string route, string exceptionType) => IsEnglish
        ? $"{recordType} skipped ({route}) | Record processing | {exceptionType} occurred."
        : $"{recordType}跳过（{route}）｜记录处理｜发生 {exceptionType}。";
    public static string DiagMobaNotFound => T(
        "未在当前电脑找到 MobaXterm 配置。",
        "MobaXterm configuration was not found on this machine."
    );

    internal static IReadOnlyDictionary<string, string> GetStaticCatalog(AppLanguage language)
    {
        AppLanguage previous = _currentLanguage;
        try
        {
            _currentLanguage = language;
            return new Dictionary<string, string>
            {
                [nameof(WindowTitle)] = WindowTitle,
                [nameof(HeaderTitle)] = HeaderTitle,
                [nameof(Description)] = Description,
                [nameof(SourceGroupTitle)] = SourceGroupTitle,
                [nameof(AutoModeRadioText)] = AutoModeRadioText,
                [nameof(IniModeRadioText)] = IniModeRadioText,
                [nameof(IniPathPlaceholder)] = IniPathPlaceholder,
                [nameof(BrowseButtonText)] = BrowseButtonText,
                [nameof(DetectButtonText)] = DetectButtonText,
                [nameof(SourceHint)] = SourceHint,
                [nameof(ResultGroupTitle)] = ResultGroupTitle,
                [nameof(RecoverButtonText)] = RecoverButtonText,
                [nameof(ShowPasswordsCheckBoxText)] = ShowPasswordsCheckBoxText,
                [nameof(CopyButtonText)] = CopyButtonText,
                [nameof(ClearButtonText)] = ClearButtonText,
                [nameof(NoRecoveryYetText)] = NoRecoveryYetText,
                [nameof(SafetyLabelText)] = SafetyLabelText,
                [nameof(StatusReady)] = StatusReady,
                [nameof(StatusConfigFound)] = StatusConfigFound,
                [nameof(StatusBusy)] = StatusBusy,
                [nameof(StatusCompletedEmpty)] = StatusCompletedEmpty,
                [nameof(StatusError)] = StatusError,
                [nameof(StatusCopiedPlaintext)] = StatusCopiedPlaintext,
                [nameof(StatusCopiedMasked)] = StatusCopiedMasked,
                [nameof(BrowseDialogTitle)] = BrowseDialogTitle,
                [nameof(BrowseDialogFilter)] = BrowseDialogFilter,
                [nameof(DetectNotFoundMessage)] = DetectNotFoundMessage,
                [nameof(DetectNotFoundTitle)] = DetectNotFoundTitle,
                [nameof(InvalidIniMessage)] = InvalidIniMessage,
                [nameof(InvalidIniTitle)] = InvalidIniTitle,
                [nameof(RecoveryFailedTitle)] = RecoveryFailedTitle,
                [nameof(NothingToCopyMessage)] = NothingToCopyMessage,
                [nameof(NoticeTitle)] = NoticeTitle,
                [nameof(DiagMissingSessionP)] = DiagMissingSessionP,
                [nameof(DiagMasterKeyDataDesc)] = DiagMasterKeyDataDesc,
                [nameof(DiagDpapiUnlockFailed)] = DiagDpapiUnlockFailed,
                [nameof(DiagDpapiReturnedDataDesc)] = DiagDpapiReturnedDataDesc,
                [nameof(DiagMasterKeyTooShort)] = DiagMasterKeyTooShort,
                [nameof(DiagNewHeaderInvalid)] = DiagNewHeaderInvalid,
                [nameof(DiagSessionCiphertextDesc)] = DiagSessionCiphertextDesc,
                [nameof(DiagNoSesspassSection)] = DiagNoSesspassSection,
                [nameof(DiagSesspassNoMatch)] = DiagSesspassNoMatch,
                [nameof(DiagSesspassMatched)] = DiagSesspassMatched,
                [nameof(DiagRecordTypeCredential)] = DiagRecordTypeCredential,
                [nameof(DiagRecordTypeSession)] = DiagRecordTypeSession,
                [nameof(DiagRouteNotSelected)] = DiagRouteNotSelected,
                [nameof(DiagRouteNewFormat)] = DiagRouteNewFormat,
                [nameof(DiagRouteLegacyMaster)] = DiagRouteLegacyMaster,
                [nameof(DiagRouteLegacyNoMaster)] = DiagRouteLegacyNoMaster,
                [nameof(DiagCiphertextEmpty)] = DiagCiphertextEmpty,
                [nameof(DiagNewFormatMissingMaster)] = DiagNewFormatMissingMaster,
                [nameof(DiagMasterCiphertextInvalidBase64)] = DiagMasterCiphertextInvalidBase64,
                [nameof(DiagOutputEmpty)] = DiagOutputEmpty,
                [nameof(DiagOutputControlChars)] = DiagOutputControlChars,
                [nameof(DiagOutputReplacementChar)] = DiagOutputReplacementChar,
                [nameof(DiagMobaNotFound)] = DiagMobaNotFound,
            };
        }
        finally
        {
            _currentLanguage = previous;
        }
    }
}
