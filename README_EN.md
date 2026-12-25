# MobaXtermPasswordRecovery

[简体中文](./README.md) | English

A Windows GUI utility with **instant Simplified Chinese / English switching** for recovering saved MobaXterm credentials from either the installed edition (Windows Registry) or the portable edition (`MobaXterm.ini`). Download and double-click to run—no separate .NET installation or command-line usage required.

This project is modified and maintained based on [h0ny/MobaXtermDecryptor](https://github.com/h0ny/MobaXtermDecryptor). Original copyright belongs to the upstream author; this project is distributed under the MIT License.

## Highlights & Improvements

- **Runtime Bilingual UI (Chinese / English)**: Switch between Simplified Chinese and English on the fly from the top-right language selector (covers all titles, buttons, labels, dialogs, status bar messages, and staged diagnostic prompts), with lightweight per-user language preference persistence (no credential files written).
- **Resilient INI Parsing**: Safely handles configurations missing `[Credentials]` or `[Passwords]`, and tolerates duplicate keys in non-credential sections such as `[Macros]`.
- **MobaXterm 26.4 & Legacy Compatibility**: Supports the `_@` ciphertext format introduced in MobaXterm 26.4 while preserving legacy Master Password decryption.
- **MobaXterm 20.2 Portable Case-Insensitivity**: Matches `[Sesspass]` (`UserName@MachineName`) and `[Misc]` (`SessionP`) case-insensitively (preferring exact non-empty matches first) while keeping `[Passwords]` and `[Credentials]` connection names case-distinct.
- **Smarter Portable INI Auto-Detection**: Detects `MobaXterm.ini` from running MobaXterm processes, standard directories, and the current user's Windows execution history even when MobaXterm is not running, preferring the most recently modified INI.
- **Clear Staged Diagnostics & Error Isolation**: Reports explicit reasons for missing protection entries, DPAPI unlock failures, malformed ciphertexts, or invalid decryption outputs without falling back to garbled output or aborting remaining records.
- **Safe-by-Default GUI**: Passwords are masked by default until explicitly revealed; output stays in memory and is never automatically written to disk.
- **Self-Contained Single-File EXE**: Built for Windows x64 (`MobaXtermPasswordRecovery.exe`) with no external runtime prerequisites.

## Scope & Limitations

This tool is intended strictly for recovering credentials you own or are explicitly authorized to administer. Master Password entries protected by Windows DPAPI must normally be recovered on the original computer under the same Windows user account that saved them.

Recovered output may contain plaintext passwords. Do not capture screenshots, upload, share, or store output in public locations.

## Download & Usage

Download the latest release (`v2.1.0`) from [Releases](https://github.com/MushGrowth/MobaXtermPasswordRecovery/releases):

```text
MobaXtermPasswordRecovery.exe
```

After double-clicking the executable:

1. Switch between `简体中文` and `English` anytime using the selector in the top-right corner.
2. For the installed edition, select **Auto-detect installed edition or Windows registry**.
3. For the portable edition, select **Portable MobaXterm.ini**, then click **Browse...** or **Auto-Detect**.
4. Click **Start Recovery**.
5. Passwords are hidden by default; check **Show Plaintext Passwords** when you need to view them.
6. Use **Copy Displayed Output** or **Clear** as needed.

The application never writes recovered credentials to files automatically.

## Build from Source

Requires the .NET 8 SDK:

```powershell
git clone https://github.com/MushGrowth/MobaXtermPasswordRecovery.git
cd MobaXtermPasswordRecovery
dotnet publish .\MobaXtermPasswordRecovery.csproj -c Release
```

The default single-file output is generated at:

```text
bin\Release\publish\MobaXtermPasswordRecovery.exe
```

After building, run the synthetic regression test suite in PowerShell 7 (uses synthetic data only; never reads real configurations):

```powershell
.\tests\Test-PasswordFormats.ps1
```

## Security Recommendations

- Review the source code and build locally whenever possible.
- Never commit `MobaXterm.ini`, logs, terminal outputs, or any real credential data.
- Rotate recovered passwords promptly and prefer SSH keys over stored passwords.
- Credential recovery tools may be flagged by security software; evaluate based on the source code, build provenance, and your environment.

## Credits

- Upstream project: [h0ny/MobaXtermDecryptor](https://github.com/h0ny/MobaXtermDecryptor)
- Reference research: [HyperSine/how-does-MobaXterm-encrypt-password](https://github.com/HyperSine/how-does-MobaXterm-encrypt-password)

## License

MIT License. Retain the upstream copyright notice and license text whenever redistributing this project or modified versions.
