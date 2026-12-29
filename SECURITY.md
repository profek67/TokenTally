# Privacy and security

TokenTally uses the official Codex CLI for OpenAI browser sign-in, workspace selection and profile usage. It does not request passwords, import chat logs, or send prompts. Opening an interactive CLI launches Codex separately. Only use authorized accounts and trusted project folders.

- Local files live under `%LOCALAPPDATA%\TokenTally`. The Windows host encrypts cached profile identity and usage history with current-user DPAPI. Codex manages credentials and session data in the default or isolated Codex homes. UI settings including nicknames, colors, rates and thresholds are local WebView2 preferences. The selected CLI path is stored locally.
- Never share the profile directory. The EXE contains no personal data from the builder. Review PDF printouts, CSV files and usage numbers before sharing. Hide details masks dashboard labels, while the original identity remains available in the account provider.
- The app contacts GitHub for release metadata and downloads. It checks the expected repository and URL, stable version, file size, SHA-256 digest, assembly name and file version before replacement. It does not install Codex. The unsigned updater trusts HTTPS, GitHub and the publisher account. The digest is supplied by the same release service and cannot protect against a compromised publisher.
- An update needs write access to the EXE folder. If a check fails, retry from the tray. To restore the previous build, close the app, preserve the files and rename the .previous copy to a separate EXE. It will also check for updates when launched.

For problems, report the app version, CLI version, Windows version and sanitized reproduction steps. Never post cookies, sign-in links, email addresses, workspace IDs, session files or credentials. Use GitHub private vulnerability reporting if available for sensitive issues.
