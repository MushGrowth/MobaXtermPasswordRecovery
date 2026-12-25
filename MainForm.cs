using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using MobaXtermPasswordRecovery.Softwares;
using MobaXtermPasswordRecovery.Utils;

namespace MobaXtermPasswordRecovery;

internal sealed class MainForm : Form
{
    private enum StatusKind
    {
        Ready,
        ConfigFound,
        Busy,
        Completed,
        Error,
        CopiedPlaintext,
        CopiedMasked,
    }

    private readonly Label _titleLabel = new();
    private readonly Label _languageLabel = new();
    private readonly ComboBox _languageComboBox = new();
    private readonly Label _descriptionLabel = new();
    private readonly GroupBox _sourceGroup = new();
    private readonly RadioButton _autoModeRadio = new();
    private readonly RadioButton _iniModeRadio = new();
    private readonly TextBox _iniPathTextBox = new();
    private readonly Button _browseButton = new();
    private readonly Button _detectButton = new();
    private readonly Label _hintLabel = new();
    private readonly GroupBox _resultGroup = new();
    private readonly Button _recoverButton = new();
    private readonly Button _copyButton = new();
    private readonly Button _clearButton = new();
    private readonly CheckBox _showPasswordsCheckBox = new();
    private readonly RichTextBox _resultTextBox = new();
    private readonly Label _statusLabel = new();
    private readonly Label _safetyLabel = new();
    private readonly List<string> _rawLines = new();
    private readonly object _resultLock = new();

    private bool _updatingLanguageCombo;
    private bool _hasRunRecovery;
    private StatusKind _statusKind = StatusKind.Ready;
    private int _lastPasswordCount;
    private int _lastFailedCount;

    public MainForm()
    {
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(880, 620);
        Size = new Size(980, 700);
        Font = new Font("Microsoft YaHei UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;

        BuildInterface();
        ApplyLanguage(AppStrings.LoadSavedLanguage(), persist: false);
        UpdateModeControls();
        SizeChanged += (_, _) => UpdateWrappingWidths();
    }

    private void BuildInterface()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 5,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var headerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6),
        };
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.Controls.Add(headerLayout, 0, 0);

        _titleLabel.AutoSize = true;
        _titleLabel.Font = new Font(Font.FontFamily, 17F, FontStyle.Bold);
        _titleLabel.Margin = new Padding(0);
        headerLayout.Controls.Add(_titleLabel, 0, 0);

        var languagePanel = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(12, 4, 0, 0),
        };
        headerLayout.Controls.Add(languagePanel, 1, 0);

        _languageLabel.Text = AppStrings.LanguageLabel;
        _languageLabel.AutoSize = true;
        _languageLabel.ForeColor = Color.FromArgb(70, 70, 70);
        _languageLabel.Margin = new Padding(0, 5, 6, 0);
        languagePanel.Controls.Add(_languageLabel);

        _languageComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _languageComboBox.Width = 115;
        _languageComboBox.Margin = new Padding(0, 1, 0, 0);
        _languageComboBox.Items.AddRange(new object[] { "简体中文", "English" });
        _languageComboBox.SelectedIndexChanged += LanguageComboBox_SelectedIndexChanged;
        languagePanel.Controls.Add(_languageComboBox);

        _descriptionLabel.AutoSize = true;
        _descriptionLabel.Dock = DockStyle.Fill;
        _descriptionLabel.ForeColor = Color.FromArgb(70, 70, 70);
        _descriptionLabel.Margin = new Padding(0, 0, 0, 14);
        root.Controls.Add(_descriptionLabel, 0, 1);

        _sourceGroup.Dock = DockStyle.Top;
        _sourceGroup.AutoSize = true;
        _sourceGroup.Padding = new Padding(12);
        _sourceGroup.Margin = new Padding(0, 0, 0, 12);
        root.Controls.Add(_sourceGroup, 0, 2);

        var sourceLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 3,
        };
        sourceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        sourceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        sourceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        sourceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _sourceGroup.Controls.Add(sourceLayout);

        _autoModeRadio.Checked = true;
        _autoModeRadio.AutoSize = true;
        _autoModeRadio.Margin = new Padding(3, 6, 3, 6);
        _autoModeRadio.CheckedChanged += (_, _) => UpdateModeControls();
        sourceLayout.Controls.Add(_autoModeRadio, 0, 0);
        sourceLayout.SetColumnSpan(_autoModeRadio, 4);

        _iniModeRadio.AutoSize = true;
        _iniModeRadio.Margin = new Padding(3, 8, 10, 8);
        _iniModeRadio.CheckedChanged += (_, _) => UpdateModeControls();
        sourceLayout.Controls.Add(_iniModeRadio, 0, 1);

        _iniPathTextBox.Dock = DockStyle.Fill;
        _iniPathTextBox.Margin = new Padding(3, 5, 8, 5);
        sourceLayout.Controls.Add(_iniPathTextBox, 1, 1);

        _browseButton.AutoSize = true;
        _browseButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _browseButton.MinimumSize = new Size(80, 0);
        _browseButton.Padding = new Padding(6, 2, 6, 2);
        _browseButton.Click += BrowseButton_Click;
        sourceLayout.Controls.Add(_browseButton, 2, 1);

        _detectButton.AutoSize = true;
        _detectButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _detectButton.MinimumSize = new Size(88, 0);
        _detectButton.Padding = new Padding(6, 2, 6, 2);
        _detectButton.Click += DetectButton_Click;
        sourceLayout.Controls.Add(_detectButton, 3, 1);

        _hintLabel.AutoSize = true;
        _hintLabel.Dock = DockStyle.Fill;
        _hintLabel.ForeColor = Color.FromArgb(95, 95, 95);
        _hintLabel.Margin = new Padding(3, 4, 3, 4);
        sourceLayout.Controls.Add(_hintLabel, 0, 2);
        sourceLayout.SetColumnSpan(_hintLabel, 4);

        _resultGroup.Dock = DockStyle.Fill;
        _resultGroup.Padding = new Padding(12);
        _resultGroup.Margin = new Padding(0, 0, 0, 10);
        root.Controls.Add(_resultGroup, 0, 3);

        var resultLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
        };
        resultLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _resultGroup.Controls.Add(resultLayout);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 8),
        };
        resultLayout.Controls.Add(toolbar, 0, 0);

        _recoverButton.AutoSize = true;
        _recoverButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _recoverButton.Font = new Font(Font, FontStyle.Bold);
        _recoverButton.Padding = new Padding(10, 3, 10, 3);
        _recoverButton.Click += RecoverButton_Click;
        toolbar.Controls.Add(_recoverButton);

        _showPasswordsCheckBox.AutoSize = true;
        _showPasswordsCheckBox.Margin = new Padding(16, 8, 5, 5);
        _showPasswordsCheckBox.CheckedChanged += (_, _) => RenderResults();
        toolbar.Controls.Add(_showPasswordsCheckBox);

        _copyButton.AutoSize = true;
        _copyButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _copyButton.Padding = new Padding(8, 2, 8, 2);
        _copyButton.Margin = new Padding(16, 3, 6, 3);
        _copyButton.Click += CopyButton_Click;
        toolbar.Controls.Add(_copyButton);

        _clearButton.AutoSize = true;
        _clearButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _clearButton.MinimumSize = new Size(70, 0);
        _clearButton.Padding = new Padding(8, 2, 8, 2);
        _clearButton.Click += (_, _) => ClearResults();
        toolbar.Controls.Add(_clearButton);

        _resultTextBox.Dock = DockStyle.Fill;
        _resultTextBox.ReadOnly = true;
        _resultTextBox.BackColor = Color.White;
        _resultTextBox.Font = new Font("Consolas", 10F);
        _resultTextBox.WordWrap = false;
        resultLayout.Controls.Add(_resultTextBox, 0, 1);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.Controls.Add(footer, 0, 4);

        _statusLabel.AutoSize = true;
        _statusLabel.ForeColor = Color.FromArgb(65, 105, 160);
        footer.Controls.Add(_statusLabel, 0, 0);

        _safetyLabel.AutoSize = true;
        _safetyLabel.Anchor = AnchorStyles.Right;
        _safetyLabel.ForeColor = Color.FromArgb(120, 80, 40);
        _safetyLabel.Margin = new Padding(12, 0, 0, 0);
        footer.Controls.Add(_safetyLabel, 1, 0);
    }

    private void LanguageComboBox_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_updatingLanguageCombo)
        {
            return;
        }

        AppLanguage selected = _languageComboBox.SelectedIndex == 1
            ? AppLanguage.EnUs
            : AppLanguage.ZhCn;
        ApplyLanguage(selected, persist: true);
    }

    internal void SetLanguageForTesting(AppLanguage language)
    {
        ApplyLanguage(language, persist: false);
    }

    private void ApplyLanguage(AppLanguage language, bool persist)
    {
        AppStrings.CurrentLanguage = language;
        if (persist)
        {
            AppStrings.SaveLanguagePreference(language);
        }

        SuspendLayout();
        try
        {
            _updatingLanguageCombo = true;
            _languageComboBox.SelectedIndex = language == AppLanguage.EnUs ? 1 : 0;
            _updatingLanguageCombo = false;

            Text = AppStrings.WindowTitle;
            _titleLabel.Text = AppStrings.HeaderTitle;
            _languageLabel.Text = AppStrings.LanguageLabel;
            _descriptionLabel.Text = AppStrings.Description;
            _sourceGroup.Text = AppStrings.SourceGroupTitle;
            _autoModeRadio.Text = AppStrings.AutoModeRadioText;
            _iniModeRadio.Text = AppStrings.IniModeRadioText;
            _iniPathTextBox.PlaceholderText = AppStrings.IniPathPlaceholder;
            _browseButton.Text = AppStrings.BrowseButtonText;
            _detectButton.Text = AppStrings.DetectButtonText;
            _hintLabel.Text = AppStrings.SourceHint;
            _resultGroup.Text = AppStrings.ResultGroupTitle;
            _recoverButton.Text = AppStrings.RecoverButtonText;
            _showPasswordsCheckBox.Text = AppStrings.ShowPasswordsCheckBoxText;
            _copyButton.Text = AppStrings.CopyButtonText;
            _clearButton.Text = AppStrings.ClearButtonText;
            _safetyLabel.Text = AppStrings.SafetyLabelText;

            UpdateStatusText();

            lock (_resultLock)
            {
                if (!_hasRunRecovery && _rawLines.Count == 0)
                {
                    _resultTextBox.Text = AppStrings.NoRecoveryYetText + "\r\n";
                }
            }

            UpdateWrappingWidths();
        }
        finally
        {
            _updatingLanguageCombo = false;
            ResumeLayout(performLayout: true);
        }
    }

    private void UpdateWrappingWidths()
    {
        int descriptionMaxWidth = Math.Max(360, ClientSize.Width - 40);
        int hintMaxWidth = Math.Max(360, ClientSize.Width - 76);
        _descriptionLabel.MaximumSize = new Size(descriptionMaxWidth, 0);
        _hintLabel.MaximumSize = new Size(hintMaxWidth, 0);
    }

    private void SetStatus(StatusKind kind, int passwordCount = 0, int failedCount = 0)
    {
        _statusKind = kind;
        _lastPasswordCount = passwordCount;
        _lastFailedCount = failedCount;
        UpdateStatusText();
    }

    private void UpdateStatusText()
    {
        _statusLabel.Text = _statusKind switch
        {
            StatusKind.Ready => AppStrings.StatusReady,
            StatusKind.ConfigFound => AppStrings.StatusConfigFound,
            StatusKind.Busy => AppStrings.StatusBusy,
            StatusKind.Completed => _lastFailedCount > 0
                ? AppStrings.StatusCompletedWithFailures(_lastPasswordCount, _lastFailedCount)
                : _lastPasswordCount > 0
                    ? AppStrings.StatusCompletedSuccess(_lastPasswordCount)
                    : AppStrings.StatusCompletedEmpty,
            StatusKind.Error => AppStrings.StatusError,
            StatusKind.CopiedPlaintext => AppStrings.StatusCopiedPlaintext,
            StatusKind.CopiedMasked => AppStrings.StatusCopiedMasked,
            _ => AppStrings.StatusReady,
        };
    }

    private void UpdateModeControls()
    {
        bool portableMode = _iniModeRadio.Checked;
        _iniPathTextBox.Enabled = portableMode;
        _browseButton.Enabled = portableMode;
        _detectButton.Enabled = portableMode;
    }

    private void BrowseButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = AppStrings.BrowseDialogTitle,
            Filter = AppStrings.BrowseDialogFilter,
            CheckFileExists = true,
            Multiselect = false,
        };

        if (File.Exists(_iniPathTextBox.Text))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(_iniPathTextBox.Text);
            dialog.FileName = Path.GetFileName(_iniPathTextBox.Text);
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _iniPathTextBox.Text = dialog.FileName;
        }
    }

    private void DetectButton_Click(object? sender, EventArgs e)
    {
        string? detectedPath = DetectIniPath();
        if (detectedPath is null)
        {
            MessageBox.Show(
                this,
                AppStrings.DetectNotFoundMessage,
                AppStrings.DetectNotFoundTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
            return;
        }

        _iniPathTextBox.Text = detectedPath;
        SetStatus(StatusKind.ConfigFound);
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(
        IntPtr processHandle,
        int flags,
        StringBuilder exeName,
        ref int size
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    private static string? DetectIniPath()
    {
        int currentPid = Environment.ProcessId;
        foreach (Process process in Process.GetProcesses())
        {
            try
            {
                if (
                    process.Id == currentPid
                    || !process.ProcessName.StartsWith("MobaXterm", StringComparison.OrdinalIgnoreCase)
                    || process.ProcessName.StartsWith(
                        "MobaXtermPasswordRecovery",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    continue;
                }

                string? executablePath = TryGetProcessExecutablePath(process);
                if (IsMobaXtermExecutablePath(executablePath))
                {
                    string candidate = Path.Combine(
                        Path.GetDirectoryName(executablePath)!,
                        "MobaXterm.ini"
                    );
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
            catch
            {
                // Some processes do not allow querying process metadata.
            }
            finally
            {
                process.Dispose();
            }
        }

        string[] standardCandidates =
        {
            Path.Combine(AppContext.BaseDirectory, "MobaXterm.ini"),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "MobaXterm",
                "MobaXterm.ini"
            ),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Documents",
                "MobaXterm",
                "MobaXterm.ini"
            ),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "MobaXterm",
                "MobaXterm.ini"
            ),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MobaXterm",
                "MobaXterm.ini"
            ),
        };
        string? standardHit = standardCandidates.FirstOrDefault(File.Exists);
        if (standardHit is not null)
        {
            return standardHit;
        }

        return SelectIniFromExecutableHistory(GetRecordedExecutableEntries());
    }

    private static string? TryGetProcessExecutablePath(Process process)
    {
        try
        {
            string? path = process.MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(path))
            {
                return path;
            }
        }
        catch
        {
            // Fall back to QueryFullProcessImageName for elevated or 32/64-bit processes.
        }

        IntPtr handle = OpenProcess(ProcessQueryLimitedInformation, false, process.Id);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            int capacity = 1024;
            var buffer = new StringBuilder(capacity);
            return QueryFullProcessImageName(handle, 0, buffer, ref capacity)
                ? buffer.ToString(0, capacity)
                : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static IEnumerable<string> GetRecordedExecutableEntries()
    {
        string[] registrySubKeys =
        {
            @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store",
            @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache",
        };

        var entries = new List<string>();
        foreach (string subKeyPath in registrySubKeys)
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(subKeyPath);
                if (key is not null)
                {
                    entries.AddRange(key.GetValueNames());
                }
            }
            catch
            {
                // Ignore inaccessible registry views.
            }
        }

        return entries;
    }

    internal static string? ExtractExePathFromHistoryEntry(string? rawEntry)
    {
        if (string.IsNullOrWhiteSpace(rawEntry))
        {
            return null;
        }

        string trimmed = rawEntry.Trim().Trim('"');
        int exeIndex = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex < 0)
        {
            return null;
        }

        string candidate = trimmed[..(exeIndex + 4)];
        return IsMobaXtermExecutablePath(candidate) ? candidate : null;
    }

    internal static bool IsMobaXtermExecutablePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
        {
            return false;
        }

        string fileName = Path.GetFileName(path);
        if (
            !fileName.StartsWith("MobaXterm", StringComparison.OrdinalIgnoreCase)
            || !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("MobaXtermPasswordRecovery", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        if (path.Contains(@"\AppData\Local\Temp\", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    internal static string? SelectIniFromExecutableHistory(IEnumerable<string> rawEntries)
    {
        var iniPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string rawEntry in rawEntries)
        {
            string? exePath = ExtractExePathFromHistoryEntry(rawEntry);
            if (exePath is null)
            {
                continue;
            }

            string? directory = Path.GetDirectoryName(exePath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            string iniPath = Path.Combine(directory, "MobaXterm.ini");
            if (File.Exists(iniPath))
            {
                iniPaths.Add(iniPath);
            }
        }

        return iniPaths
            .OrderByDescending(path =>
            {
                try
                {
                    return File.GetLastWriteTimeUtc(path);
                }
                catch
                {
                    return DateTime.MinValue;
                }
            })
            .FirstOrDefault();
    }

    private async void RecoverButton_Click(object? sender, EventArgs e)
    {
        string[] arguments;
        if (_iniModeRadio.Checked)
        {
            string iniPath = _iniPathTextBox.Text.Trim().Trim('"');
            if (!File.Exists(iniPath))
            {
                MessageBox.Show(
                    this,
                    AppStrings.InvalidIniMessage,
                    AppStrings.InvalidIniTitle,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }
            arguments = new[] { iniPath };
        }
        else
        {
            arguments = Array.Empty<string>();
        }

        ClearResults();
        _hasRunRecovery = true;
        SetBusy(true);
        SetStatus(StatusKind.Busy);

        void CaptureMessage(string line)
        {
            lock (_resultLock)
            {
                _rawLines.Add(line);
            }
            if (!IsDisposed && IsHandleCreated)
            {
                BeginInvoke(RenderResults);
            }
        }

        Logger.MessageLogged += CaptureMessage;
        try
        {
            await Task.Run(() =>
            {
                Logger.Initialize(false);
                new MobaXterm().Run(arguments);
            });

            string[] lines;
            lock (_resultLock)
            {
                lines = _rawLines.ToArray();
            }
            int passwordCount = lines.Count(IsPasswordLine);
            int failedCount = lines.Count(line => line.StartsWith("[-]", StringComparison.Ordinal));
            SetStatus(StatusKind.Completed, passwordCount, failedCount);
        }
        catch (Exception exception)
        {
            Exception rootCause = exception.GetBaseException();
            CaptureMessage($"[-] {rootCause.GetType().Name}: {rootCause.Message}");
            SetStatus(StatusKind.Error);
            MessageBox.Show(
                this,
                AppStrings.RecoveryFailedMessage(rootCause.Message),
                AppStrings.RecoveryFailedTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
        finally
        {
            Logger.MessageLogged -= CaptureMessage;
            RenderResults();
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _recoverButton.Enabled = !busy;
        _autoModeRadio.Enabled = !busy;
        _iniModeRadio.Enabled = !busy;
        _languageComboBox.Enabled = !busy;
        if (busy)
        {
            _iniPathTextBox.Enabled = false;
            _browseButton.Enabled = false;
            _detectButton.Enabled = false;
            UseWaitCursor = true;
        }
        else
        {
            UseWaitCursor = false;
            UpdateModeControls();
        }
    }

    private void ClearResults()
    {
        lock (_resultLock)
        {
            _rawLines.Clear();
        }
        _hasRunRecovery = false;
        _resultTextBox.Clear();
        SetStatus(StatusKind.Ready);
    }

    private void RenderResults()
    {
        if (InvokeRequired)
        {
            BeginInvoke(RenderResults);
            return;
        }

        string[] lines;
        lock (_resultLock)
        {
            lines = _rawLines.ToArray();
        }

        var builder = new StringBuilder();
        foreach (string line in lines)
        {
            builder.AppendLine(
                _showPasswordsCheckBox.Checked || !IsPasswordLine(line)
                    ? line
                    : MaskPassword(line)
            );
        }
        _resultTextBox.Text = builder.ToString();
    }

    private static bool IsPasswordLine(string line)
    {
        int markerIndex = line.IndexOf("Password:", StringComparison.OrdinalIgnoreCase);
        return markerIndex >= 0
            && !line.Contains("Passwords:", StringComparison.OrdinalIgnoreCase);
    }

    private static string MaskPassword(string line)
    {
        int markerIndex = line.IndexOf("Password:", StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return line;
        }
        return line[..(markerIndex + "Password:".Length)] + " ••••••••";
    }

    private void CopyButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_resultTextBox.Text))
        {
            MessageBox.Show(this, AppStrings.NothingToCopyMessage, AppStrings.NoticeTitle);
            return;
        }

        Clipboard.SetText(_resultTextBox.Text);
        SetStatus(_showPasswordsCheckBox.Checked ? StatusKind.CopiedPlaintext : StatusKind.CopiedMasked);
    }
}
