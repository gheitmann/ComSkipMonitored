# ComSkip Monitored for MediaPortal 1.39 TV Server

## Original project

- Original repository: https://forum.team-mediaportal.com/threads/comskipmonitored-tvserver-plugin.107127
- Original author(s): johns11
- Licence: No licence restrictions apply to this clean-room rebuild; the original source is not public and all rights remain with the original author.
- This repository is an unofficial MediaPortal 1.39 port maintained by the
  Mediaportal-Plugin-Team. All credit for the original work remains with its authors.

A MediaPortal **TV Server plugin** that watches the TV Server recording list,
queues finished recordings and runs **Comskip** (`comskip.exe`) on them to mark
commercials (Comskip writes the `.txt` control file next to the recording).

This is a **clean-room rebuild** of the old plugin "ComSkip Monitored" by
johns11 (2013; no public source, no version number) for MediaPortal 1.39.

## Version and package

| Item | Value |
|---|---|
| Version | **1.0.2.999** |
| Package | `dist/ComSkipMonitored-1.0.2.999-MP139.mpe1` - 1 payload file, 10.310 B, SHA-256 `7e3018a166e57b8174d724b2876b2e84aaf3d346cbee224818255420761f02ba` |
| Plugin | `%TvServerPlugins%\ComSkipMonitored.dll` - AnyCPU, 15.872 B, .NET Framework 4.7.2 (plugin + SetupTV section) |

Comskip is **not** included; put `comskip.exe` (and `comskip.ini`) into
`C:\ProgramData\Team MediaPortal\MediaPortal TV Server\comskip\` or set the path
in the plugin settings.

## Settings (TV Server database `Setting` table)

Edited in **TV Server Configuration > Plugins > ComSkip Monitored**:

| Setting | Default | Meaning |
|---|---|---|
| `ComSkipMonitored_Enabled` | true | master switch |
| `ComSkipMonitored_ScanDatabase` | true | on each scan, queue finished recordings from the `recording` table (file exists, `isRecording = 0`, no `.txt` yet, not already queued) |
| `ComSkipMonitored_ComskipExe` | `…\MediaPortal TV Server\comskip\comskip.exe` | path of `comskip.exe` |
| `ComSkipMonitored_Parameters` | (empty) | extra arguments placed before the quoted recording path (e.g. `--output-folder="D:\out"`) |
| `ComSkipMonitored_IntervalSeconds` | 60 | scan interval |
| `ComSkipMonitored_QueueFile` | `…\MediaPortal TV Server\comskip\queue.txt` | text file with one recording path per line |

## How it works

- `ITvServerPlugin` (`MasterOnly = true`), `Start(controller)` subscribes to
  `OnTvServerEvent` and starts a 1-second timer.
- On `RecordingEnded` the handler **only queues** (fast DB scan) so the TV Server
  event thread is not blocked.
- The timer worker (single run via `Interlocked` busy flag) scans the database
  every `IntervalSeconds` and processes the queue: for each entry it starts
  `comskip.exe "<recording>"` (working directory = recording folder), waits for
  exit (up to 5 min) and removes the entry on exit code 0.
- Recordings with an existing `<name>.txt` are skipped, so a second run does not
  process a recording twice.
- Diagnostic log: `C:\ProgramData\Team MediaPortal\MediaPortal TV Server\log\ComSkipMonitored.log`.

## Verification

Tested in the project's TV Server test host (`TvServerHost`) against the 1.39
TV Server libraries and a **cloned TV Server database** (`mptvdb_hermes_test`),
production TV Server / `MpTvDb` untouched. Comskip was replaced by the test
double `test/fakeskip.cs` (logs its arguments, writes the `.txt` file).

| Check | Result |
|---|---|
| Build (MSBuild 18, .NET 4.7.2, AnyCPU) | 0 errors, `ComSkipMonitored.dll` 15.872 B |
| Host: load plugin | `ITvServerPlugin: ComSkipMonitored.ComSkipMonitoredPlugin`, `Name=ComSkip Monitored Version=1.0.0.999 Author=johns11; MediaPortal 1.39 rebuild by gheitmann MasterOnly=True`; Setup section `ComSkipMonitored.ComSkipMonitoredSetup` |
| Host: `Start(controller)` / `Stop()` | no exception |
| Host: event `RecordingEnded` + timer (interval 1 s) | synthetic finished recording (`HERMES_COMSKIP_TEST`, existing `.ts`) queued: `queued for comskip: …/fake_recording.ts`, `scan: 1 new recording(s) queued (73 recordings in database)` |
| comskip start | `running comskip: "…/fakeskip.exe" --test-param "…/fake_recording.ts"` - **exactly once** per run, exit 0, `comskip finished ok`, queue emptied (`0` lines), `fakeskip.out` shows `args=--test-param | …/fake_recording.ts`, `.txt` created |
| Second run with `.txt` present | nothing queued, fakeskip not started |
| Race fix found by test | first version ran comskip twice (event handler and timer scanned concurrently); event handler now only queues under the same `Interlocked` busy guard |

Not verified: a real `comskip.exe` run on a real recording and the SetupTV
dialog UI; the plugin was not loaded into the production TV Server service.

Origin: see `NOTICE.md`.

## Real TV Server verification (1.39 x64, 1.0.1/1.0.2.999)

Two issues found in the real service and fixed:

* 1.0.1.999: `[assembly: CompatibleVersion("1.39.0.0", "1.1.8.0")]` added (the TV Server PluginLoader
  rejects plugins without the attribute: `is incompatible with the current tvserver version`).
* 1.0.2.999: the first scan queued every existing recording (72 in the production DB) and the missing
  comskip.exe was logged every second. Now a baseline of existing recordings is remembered on start
  (`ComSkipMonitored_SkipExisting`, default true) and the missing-exe message is throttled to 10 minutes.

| Check | Result |
|---|---|
| TVService x64 v1.39.0.0 | `Loaded ComSkip Monitored version:1.0.2.999`; `Plugin: ComSkip Monitored started` |
| Plugin log | `baseline: 72 existing recording(s) remembered (not queued)`; `ComSkipMonitored 1.0.2.999 started`; no repeated log lines; queue stays empty |
| Stop | `ComSkipMonitored stopped`; service stops cleanly |
| 1.0.0.999/1.0.1.999 | already started in the real service (once the attribute was present) |
| Restore | production Plugins folder, MpTvDb dump and comskip queue restored/removed after the test |
