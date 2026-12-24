# TokenTally 3

**[Download TokenTally.exe for Windows x64](https://github.com/profek67/TokenTally/releases/latest/download/TokenTally.exe)** · [Release notes](https://github.com/profek67/TokenTally/releases/latest)

Open the EXE to get started. TokenTally automatically looks for an existing Codex installation. You can skip downloading the source code.

TokenTally combines the Lifetime tokens shown on your ChatGPT profiles. [OpenAI describes the metric](https://help.openai.com/en/articles/20001539-shareable-profiles-in-chatgpt) as Work and Codex token activity in the selected workspace. Chat message counts are separate. The app reads the totals from [Codex app server](https://learn.chatgpt.com/docs/app-server#7-token-usage-chatgpt) through `account/usage/read`. There is no browser extension, chat client, export step or token estimate.

## Get started

Use Windows x64 with .NET Framework 4.8, Microsoft Edge WebView2 Runtime and a current official Codex CLI that supports account usage. TokenTally checks PowerShell automatically using Get-Command with no shell profile, then checks the standard CLI installation, npm package folders, the current process and Windows PATH settings, and the official Codex Desktop package. If detection fails, **Locate Codex** lets you select your installation manually. For npm launchers TokenTally finds the native binary without running the launcher script. The selected binary path is saved locally. No Codex binary is included or downloaded. This build was tested with Codex CLI 0.179.0.

1. Open **TokenTally.exe**. The **This PC** row follows your current Codex CLI sign-in. If you change that account outside TokenTally, the row changes at the next successful refresh.
2. Choose **Add profile** for each additional sign-in. Pick the desired account and workspace in the OpenAI browser window, then return to TokenTally. You can also use this button when there is no account on this PC. Access depends on your account and organization settings.
3. The dashboard refreshes on launch and every ten minutes while open. **Refresh** checks immediately. **Hide details** conceals email and workspace labels. The copy button copies just the combined number.
4. The row menu lets you remove an account. Removing **This PC** stops including that row and keeps Codex signed in. Use **Include this PC** to restore it. Removing an added connection asks Codex to sign that separate session out.

Each refresh replaces the previous value. The counter can lag behind your latest activity. A failed read keeps a clearly marked saved count where available. Unavailable profiles without a saved count are excluded. The chart shows 28 calendar days ending on the latest reporting date. Partial bars sum available readings. A gray dot means no data. Hover or focus a bar to see its coverage. They are never added to the lifetime figure.

TokenTally checks the user and workspace IDs together. Existing connections pick up their workspace IDs on successful refresh. When an ID is unavailable, TokenTally checks the plan and workspace name. If browser sign-in returns an existing profile, TokenTally offers other accessible workspaces reported by Codex. This uses experimental workspace support and only changes the new, isolated connection. Some workspaces require a separate organization sign-in in your browser.

## Privacy and sharing

Share **TokenTally.exe** or this clean source package. The app is unsigned. Recipients need their own Codex installation and authorized accounts. Do not share the **%LOCALAPPDATA%\TokenTally** directory. It contains local app state and the separate Codex homes for added profiles. Codex handles browser authentication and its own credential storage. The Windows host protects cached identity and usage data with current-user DPAPI. The dashboard receives display data only. It does not read conversation contents or send prompts. Previous versions' local imports and chat records are left untouched and excluded from the total.

## Build and test

### Automatic publishing

On the maintainer PC, Git hooks increment the patch version for staged app changes on main and push completed commits to the official repository. Only committed files are pushed. For a new maintainer checkout, review the hooks before enabling them with `git config --local core.hooksPath .githooks`. Disable them with `git config --local --unset core.hooksPath`. A manual version increase takes precedence.

[Windows release runs](https://github.com/profek67/TokenTally/actions/workflows/release.yml) build and test app changes on main before publishing TokenTally.exe. Documentation-only pushes skip publishing. Without the hooks, increase the app version before pushing. If the push fails, the commit remains local. If a build fails, the previous public release remains available.

### Local builds

Use PowerShell 7, Node.js 22 or later, Chrome, the .NET Framework compiler and internet access for the build dependencies. Run in the extracted source directory.

```powershell
npm ci
npm run build
npm test
./native/build.ps1
```

The output is `native\TokenTally.exe`. The intermediate HTML needs the native bridge. The first Windows build downloads the pinned Microsoft WebView2 SDK and verifies its checksum.

Run the simulated account tests separately.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /out:build\ProfilesTest.exe /r:System.Web.Extensions.dll,System.Security.dll native\Profiles.cs tests\ProfilesTest.cs
./build/ProfilesTest.exe
```

For an optional live test, sign in to Codex CLI first. This checks usage on the current account, writes the test cache under `native\TestProfile` and saves a masked screenshot locally. Run only on your own test PC.

```powershell
./native/build.ps1 -Smoke
Push-Location native
try { node app-test.mjs } finally { Pop-Location }
```
