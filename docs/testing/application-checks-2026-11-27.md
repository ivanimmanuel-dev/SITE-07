# Application checks November 27 2026

Application source: `d631609`. Environment: Windows, .NET SDK 11.0.100, Release configuration targeting .NET 10.

## Controller and SQLite results

**351 passed, 0 failed, 0 skipped** in the full automated suite.

```powershell
dotnet test FiveStack.slnx -c Release --logger "trx;LogFileName=documentation-check.trx" --results-directory TestResults/documentation-check
```

| Check | Result |
|---|---|
| Unknown/read-only targets, unsupported actions and invalid payloads | Explained, correlated rejections; passed |
| Offline targets and commands before the first reading | Rejected without changing settings; passed |
| Generator/lighting command isolation | Only the target changes; passed |
| Nine-device startup, initial settings and CSV replay | Passed |
| One failed source or subscriber | Other sources/publications still attempted; passed |
| Controller and host disposal | Subscriptions released and repeat disposal safe; passed |
| Storage fault, queued messages and close | Polling/actions paused, close refused with unsaved writes; passed |
| Storage restored and explicit retry | Queue saved before operation resumes; passed |
| Known 16-message batch | 10 telemetry, 2 commands, 2 results and 2 alarm events saved; passed |
| Reopen and repeat the same IDs | 16 distinct rows, original metadata and complete JSON retained; passed |
| Actual SQLite lock, concurrent producers and status callback failure | Passed |

## Console integration evidence

Run the [WPF checks](../../tools/WpfChecks/Program.cs) on Windows from the repository root:

```powershell
dotnet run --project tools/WpfChecks -c Release -- functional
dotnet run --project tools/WpfChecks -c Release --no-build -- presentation
```

Each run creates an isolated SQLite database and a console capture under `TestResults/wpf-checks`. Functional mode runs 22 assertions; presentation mode runs 51. A failure returns a nonzero exit code.

The WPF/backend check passed 22 cases using an isolated SQLite database. Coverage included Step and Run/Hold handlers, all nine rows, initial settings, door controls, generator and lighting commands, manual/automatic ventilation, suppression confirmation callbacks, stale readings, unavailable controls, alarm acknowledgement/reset and queued message storage.

During a 4.2-second timed scan, the WPF dispatcher delivered 38 heartbeat callbacks. The complete 120-sample scenario was also exercised with accelerated polls.

The published `Release/FiveStack.wpf.exe` opened a SITE-07 window and closed with exit code 0. Publishing with the installed SDK 11 emitted NETSDK1236 about an excluded referenced-project runtime configuration file.

Manual checks covered keyboard access, visible focus, door controls, activation confirmation/cancellation and resizing. Automation covered the confirmation callback; dialog interaction was checked manually.

## Minimum window and update timings

The WPF window was loaded off-screen at 1280 by 720 with its real bindings and layout. Its content was rendered for inspection. All nine device names fit their allocated width.

| Measurement | Samples | Maximum |
|---|---|---|
| Poll request through all nine row updates and layout | 20 cycles | 180.76 ms |
| Door command through accepted feedback, setting update and layout | 20 alternating Lock/Unlock actions | 58.13 ms |

Timing covers request handling, WPF bindings and layout completion. Both maxima were below two seconds, and displayed values and outcomes matched the telemetry and command results.

## Coverage

Automated integration and manual functional checks are recorded above. A first-time participant completed the three REQ-USE-007 tasks: identifying a device reading and alarm, operating a device and verifying its setting, and acknowledging/resetting a cleared alarm. The team confirmed that each task was completed without assistance within two minutes.
