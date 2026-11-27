# Application checks November 27 2026

Tested code: `a56c1cb` on `master`. Environment: Windows, .NET SDK 11.0.100, Release configuration targeting .NET 10.

## Controller and SQLite results

**37 passed, 0 failed, 0 skipped.**

```powershell
dotnet test FiveStack.slnx -c Release --filter "FullyQualifiedName~SCADAControllerTests|FullyQualifiedName~FailureHandlingTests|FullyQualifiedName~PrototypeIntegrationTests|FullyQualifiedName~LoggerIntegrationTests|FullyQualifiedName~DataLoggerAcceptanceTests|FullyQualifiedName~SqliteDataLoggerTests"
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

The local execution produced `sprint2-readiness.trx` in the temporary readiness output folder.

## Console integration evidence

The WPF/backend check passed 22 cases using an isolated SQLite database. Coverage included Step and Run/Hold handlers, all nine rows, initial settings, door controls, generator and lighting commands, manual/automatic ventilation, suppression confirmation callbacks, stale readings, unavailable controls, alarm acknowledgement/reset and queued message storage.

During a 4.2-second timed scan, the WPF dispatcher delivered 38 heartbeat callbacks. This checks responsiveness during scanning; it is not an end-to-end two-second presentation measurement. The complete 120-sample scenario was also exercised with accelerated polls.

The published `Release/FiveStack.wpf.exe` opened a SITE-07 window and closed with exit code 0. Publishing with the installed SDK 11 emitted NETSDK1236 about an excluded referenced-project runtime configuration file.

Manual checks covered keyboard access, visible focus, door controls, activation confirmation/cancellation and resizing. Automation covered the confirmation callback; dialog interaction was checked manually.

## Minimum window and update timings

The WPF window was loaded off-screen at 1280 by 720 with its real bindings and layout. Its content was rendered for inspection. All nine device names fit their allocated width.

| Measurement | Samples | Maximum |
|---|---|---|
| Poll request through all nine row updates and layout | 20 cycles | 214.64 ms |
| Door command through accepted feedback, setting update and layout | 20 alternating Lock/Unlock actions | 39.34 ms |

Both maxima were below two seconds. These are software binding/layout timings from the test window, not physical display measurements. All sample values and command outcomes matched the received telemetry/results.


## Coverage

Coverage: automated integration checks and manual functional checks by a familiar operator. Timed testing with an unfamiliar participant has not been completed.
