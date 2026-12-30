<img src="src/mark.svg" alt="" width="48">

# TokenTally 4

[![Windows release](https://github.com/profek67/TokenTally/actions/workflows/release.yml/badge.svg)](https://github.com/profek67/TokenTally/actions/workflows/release.yml)
[![Latest release](https://img.shields.io/github/v/release/profek67/TokenTally?color=9d85ee)](https://github.com/profek67/TokenTally/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/profek67/TokenTally/total?color=208570)](https://github.com/profek67/TokenTally/releases)

**One lifetime token count across your personal and work profiles.** See where your usage comes from, compare profiles, and make a share card without exposing your email.

### [Download TokenTally.exe for Windows x64](https://github.com/profek67/TokenTally/releases/latest/download/TokenTally.exe)

[Release notes](CHANGELOG.md) · [Animated tour](docs/tour.gif) · [Privacy and security](SECURITY.md)

![TokenTally overview with three fictional profiles and combined daily activity](docs/overview.png)

## Get started

1. Put the unsigned EXE in a writable folder on Windows x64. You need Microsoft Edge WebView2, .NET Framework 4.8 and an existing [Codex CLI](https://developers.openai.com/codex/cli/) or a compatible Codex Desktop installation. TokenTally never downloads or bundles Codex.
2. Open TokenTally. It looks for the CLI through PowerShell, npm, Windows paths and Codex Desktop. If needed, use **How it works → Locate Codex**. **This PC** follows the current Codex CLI sign-in.
3. Choose **Add profile** and sign in through the OpenAI browser window for each additional account or workspace. Organizational restrictions still apply. If you sign into a profile already connected, TokenTally offers other accessible workspaces when Codex supplies them.
4. The total refreshes on startup and every ten minutes. Minimize to the Windows tray for background tracking. Right-click the tray icon for usage, Analytics and refresh shortcuts. Click the icon to restore the window. Close the app or choose **Quit** to exit.

Open **Settings** from the top bar or press **Ctrl+,**. Themes apply immediately. Alert thresholds and rates save when you leave the field. Choose **Done** or press **Esc** to return. From Analytics, click the rate to edit it directly.

## Which switch do I use?

| Goal | Control | Effect |
|---|---|---|
| Inspect one account | **All profiles** or click a row | Filters Overview, Analytics, model costs, Records and Wrapped. |
| Switch ChatGPT accounts | **ChatGPT** beside a profile, the header speech bubble, or **Ctrl+Shift+G** | Opens ChatGPT on the web in that profile’s own browser window. Codex stays unchanged. |
| Check available limits | **Overview** or **Profiles** → click the quota beside a name | See reset times and local usage for that account. Open **Account limits & live usage** in Profiles to compare accounts. |
| Tune the app | **Settings** | Choose the chart range at launch, refresh cadence, tray privacy, low-quota alerts, pointer highlight and close behavior. |
| Change the active workspace | **Switch Codex** on Overview or Profiles, or **Ctrl+Shift+S** from any tab | Shows the choices offered by your CLI. Confirm before switching. Restart existing Codex sessions to pick up changes. |
| Work under a different linked account | **Open Codex** under a linked profile on Overview or Profiles | Confirm to open that profile in its own desktop window. Check the displayed account before working. |
| Rename, recolor or remove a profile | **…** on the row | Removing This PC leaves Codex signed in. Removing an added profile signs out its separate connection. |

**Desktop windows are experimental.** Use the Microsoft Store ChatGPT desktop app with the chatgpt-desktop.exe alias enabled. TokenTally checks that the linked login matches, then launches the Windows app with a separate Codex home and desktop data directory. Your usual window stays open. Switch back with Alt+Tab. Each profile has its own history, settings and project list. The desktop app may ask you to sign in or open Codex mode. If it shows another account, close that window and verify the link. Desktop updates may change this behavior. An optional terminal launcher remains in the profile menu.

**ChatGPT windows.** Select a profile in the ChatGPT picker, sign in at chatgpt.com and choose the matching workspace. Repeat once for each profile. Select the same profile again to bring its window forward or reopen it with its browser data. Your browser can keep you signed in between visits. Check the account shown in ChatGPT before sending a message. TokenTally cannot verify the web account, and ChatGPT or your organization may require another sign-in.

TokenTally uses the first available system installation of Chrome, Brave or Edge, then keeps that browser for the profile. Your regular browser windows are separate. To sign out, log out inside that ChatGPT window **before** removing the profile. Removing a profile leaves its local browser data on disk. See [privacy and security](SECURITY.md).

The **This PC** row changes with the active CLI login. Its previous count leaves the total unless separately connected. Previously observed daily history is retained locally for when you return. Global switching across multiple logins is offered only on CLI versions that report support. Workspace selection uses experimental Codex features.

Search and sort on Profiles to find an account. Click a chart bar, calendar day or top day in Records to see the contribution from each profile. Overview and Analytics compare the selected range to the previous period using only matching days with complete coverage across counted profiles. Wrapped can also copy an anonymous text summary.

## What is measured?

TokenTally reads [account/usage/read](https://learn.chatgpt.com/docs/app-server#7-token-usage-chatgpt). The [OpenAI profile metric](https://help.openai.com/en/articles/20001539-shareable-profiles-in-chatgpt) covers Work and Codex. Ordinary Chat messages have a separate count. TokenTally never estimates tokens from message text.

- **Overview** adds the latest lifetime reading once per distinct user and workspace. It keeps saved readings clearly labeled when offline and excludes unavailable profiles without readings. IDs are preferred. If unavailable, matching falls back to email, plan type and workspace name.
- **Analytics** groups saved daily readings by day, Monday-based week or month. Mint bars have full profile coverage. Purple bars are partial. A gap means no report. A refresh replaces each date and keeps older observations. Missing dates never count as zero. History starts with whatever the service returns.
- **Account limits** shows the Codex windows each account reports. Overview highlights the lowest remaining percentage across the selected profiles. An expired window needs a fresh reading. Offline, missing and stale limits are unavailable. Each window has its own allowance, so percentages are kept separate.
- **On this PC** checks linked local sessions every 30 seconds. Today starts at midnight UTC. The latest session can span several days and shows its most recent model. Local counts never increase the official lifetime total.
- **Forecast** uses at least three reported days, including partial ones. The optional custom estimate uses your own blended rate for profile totals. The weekly comparison pairs the same weekday for the same profile in consecutive weeks.
- **Models & cost** uses the same profiles and dates as Reported usage. It scans connected Codex folders on this PC and matches each session to the user and workspace in its first header. Copies of a session count once. Use **Refresh** above or below the model table to rescan. This never changes the lifetime counter.
- **Records** shows the peak day, active days, longest observed streak and token milestones. Unknown dates break streaks. Select a top day to expand its account breakdown inline. The activity calendar lives in Analytics and covers 52 weeks through the latest reading.
- **Cost inspector** opens from **Models & cost → Review daily counts**. Expand a date to check model usage, cached input, output and API cost. Conflicts shows where local counts exceed a daily report. Gaps shows missing counts and prices. Local costs overlap the projected total. Never add the two together.
- **Wrapped** lets you share a lifetime, 7-day, 28-day, month, year or all-reported recap. Use the arrows to browse periods. Choose from six artworks including Bloom and Ribbon. Cards and copied summaries include the peak date and mark partial coverage while keeping emails, names and workspaces private.
- **Alerts** use the combined reported total for the UTC day or month. They depend on refresh timing, reporting delays and Windows notification settings. Settings also offers dark, light and system themes.
- **Exports** include daily CSV, Print / PDF through the system print dialog, and a 1080 × 1350 PNG under Wrapped. Printouts can include account labels. Hide details first if sharing.

![TokenTally Wrapped with sample data](docs/wrapped.png)

## How model costs work

**Priced tokens + missing tokens = reported tokens** for the selected period. TokenTally reads both plain and Zstandard-compressed session files on this PC. The same session counts once, even if a plain copy and an archive both exist. Missing tokens are already included in reported usage. They lack matching request details, a published API rate, or a consistent daily count.

**Projected API cost = matched cost + estimated gap.** TokenTally estimates the gap using each profile’s average cost per token for that day. If there are no priced requests that day, it uses that profile’s total local cost divided by its priced tokens on reporting days in the selected period. This assumes similar models, cache use and output proportions. Profiles without a usable sample stay unestimated. No rates are borrowed from another profile.

If local tokens exceed the reported count for a profile and date, TokenTally uses only the daily rate to estimate the reported number of tokens. Local requests on dates without a profile report do not contribute to the projection. **All local requests** under **OpenAI rates & calculation** is a separate comparison. Do not add it to the projection.

TokenTally uses [OpenAI Standard API prices](https://developers.openai.com/api/docs/pricing) and the [ChatGPT Plus, Pro and Business rate card](https://help.openai.com/en/articles/12642688-chatgpt-rate-card-for-plus-pro-and-business) checked December 30, 2026. The rates ship with the app for offline calculations. The app subtracts cached tokens from total input and prices uncached input, cached input and output separately. For supported models, requests above 272,000 input tokens use long-context API rates. Unpriced models are excluded and marked with a dash.

These are estimates using current listed rates, independent of historical prices, tools, speed, regional charges and included plan allowances. Only your billing records can show actual charges.

![Models and cost with sample data](docs/models.png)

## Updates

Download 4.0 once if you have an older version. Keep your existing Windows user and profile folder. From 4.0 onward, the app checks GitHub at startup and every six hours. You can check manually from the tray menu. A verified newer stable build replaces the EXE on normal exit. The next launch uses that version. A `.previous` backup stays alongside it. See [security details](SECURITY.md) for the trust model.

## Roadmap

- Verify more CLI versions and workspace sign-in configurations.
- Explore signed Windows releases and improved coverage for sparse histories.
- Add more reporting options as OpenAI exposes additional metrics.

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
./tests/UpdaterTest.ps1
```

The output is `native\TokenTally.exe`. The intermediate HTML needs the native bridge. The first Windows build downloads and verifies pinned Microsoft WebView2 and Zstandard dependencies. The EXE includes the archive decoder and its license.

Run the simulated account tests separately.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /out:build\ProfilesTest.exe /r:System.Web.Extensions.dll,System.Security.dll native\Profiles.cs native\ChatWindows.cs tests\ProfilesTest.cs
./build/ProfilesTest.exe
```

For an optional live test, sign in to Codex CLI first. This checks usage on the current account, writes the test cache under `native\TestProfile` and saves a masked screenshot locally. Run only on your own test PC.

```powershell
./native/build.ps1 -Smoke
Push-Location native
try { node app-test.mjs } finally { Pop-Location }
```
