# Avionics Communication Simulator & Test Automation

![.NET](https://img.shields.io/badge/.NET-8-512BD4) ![C%23](https://img.shields.io/badge/C%23-12-239120) ![WPF](https://img.shields.io/badge/UI-WPF-blue) ![Platform](https://img.shields.io/badge/Platform-Windows-blue) ![Transport](https://img.shields.io/badge/Transport-TCP%20%2F%20UDP-orange)

A desktop avionics communication simulation and test automation system built with C#, .NET 8 and WPF. The project demonstrates binary protocol processing, asynchronous socket communication, transport abstraction, telemetry processing and configurable automated testing.

The solution consists of two desktop applications:

- **Avionics Unit Simulator:** Generates telemetry, processes incoming commands and settings, and returns feedback packets.
- **Operator Interface:** Connects to the simulator, displays telemetry, sends commands and settings, executes communication tests and generates reports.

Both applications share the same communication and protocol libraries.

> This is a simulation and software engineering demonstration, not certified avionics software. Source identifiers and UI labels retain their original Turkish naming conventions. JSON configuration keys and enum values must be used exactly as documented.

## Contents

- [Features](#features)
- [Architecture](#architecture)
- [Technical design](#technical-design)
- [Requirements](#requirements)
- [Getting started](#getting-started)
- [Commands and settings](#commands-and-settings)
- [Test automation](#test-automation)
- [PDF reports](#pdf-reports)
- [Telemetry recording](#telemetry-recording)
- [Telemetry playback](#telemetry-playback)
- [MATLAB export](#matlab-export)
- [Runtime files](#runtime-files)
- [Technology stack](#technology-stack)

## Features

- TCP and UDP communication
- Binary packet serialization and deserialization using little-endian byte order
- CRC-8/ATM packet integrity validation
- Byte-by-byte packet parsing using a state machine
- Valid and invalid packet counters
- Two telemetry packet types generated at 200 ms intervals
- Command and setting operations with feedback validation
- Asynchronous telemetry recording in JSON Lines (JSONL) format
- Timestamp-based telemetry playback with pause, resume and stop controls
- MATLAB MAT-File v5 export
- Configurable JSON-based automated test scenarios
- Test execution with start, pause, resume and cancellation controls
- PDF test execution reports

## Architecture

The solution separates presentation, transport and protocol responsibilities into four projects.

```mermaid
flowchart TD
    UI[Operator Interface<br/>WPF / MVVM]
    SIM[Avionics Unit Simulator<br/>WPF / MVVM]
    COM[Shared Communication Library<br/>Transport lifecycle and coordination]
    PRO[Shared Protocol Library<br/>Serialization, parser and CRC]
    UI --> COM
    SIM --> COM
    COM --> PRO
    UI --> PRO
    SIM --> PRO
```

The diagram represents logical component usage, rather than a verified MSBuild project-reference graph. At runtime, the two applications communicate through TCP or UDP sockets.

| Project | Responsibility |
|---|---|
| `Aviyonik.Simulator` | Telemetry generation, command and setting processing |
| `Aviyonik.KullaniciArayuzu` | Operator controls, telemetry visualization and application workflows |
| `Aviyonik.Haberlesme` | TCP/UDP transports and communication lifecycle management |
| `Aviyonik.Protokol` | Packet models, enums, serialization, parsing and CRC validation |

### Key components

| Area | Component | Responsibility |
|---|---|---|
| Protocol | `PaketYakalayici` | State-machine-based byte-by-byte packet parsing |
| Protocol | `CRC8Hesaplayici` | CRC-8/ATM calculation |
| Protocol | Packet serializers | Binary packet encoding and decoding |
| Communication | `IHaberlesmeTasiyici` | Common transport contract |
| Communication | `TcpIstemciTasiyici` | TCP client transport |
| Communication | `TcpSunucuTasiciyi` | TCP server transport |
| Communication | `UdpTasiyici` | UDP transport |
| Communication | `HaberlesmeYoneticisi` | Transport and packet parser coordination |
| Automation | `TestYurutucu` | Sequential test execution |
| Automation | `TestSenaryoOkyucusu` | JSON scenario loading |
| Automation | `TestSenaryoDogrulayici` | Scenario validation |
| Automation | `TestPaketGozlemcisi` | Telemetry and feedback observation |
| Automation | `PdfTestRaporOlusturucu` | PDF report generation |
| Telemetry | `TelemetriLogKaydedici` | JSONL recording |
| Telemetry | `TelemetriLogOynatici` | Recorded telemetry playback |
| Export | `TelemetriMatlabDonusturucu` | JSONL-to-MAT conversion |
| Export | `MatFileV5Yazici` | MAT-File v5 generation |

## Technical design

### Separation of responsibilities

Transport implementations are responsible for byte transmission and reception. Packet parsing, CRC validation and application-specific rules are handled by separate components. This keeps protocol processing independent of the underlying transport.

### TCP and UDP semantics

TCP is stream-oriented: a read may contain a partial packet or multiple packets. The parser retains its state across read operations to handle fragmentation and coalescence.

UDP is datagram-oriented. Incomplete packets at the end of a datagram are treated as invalid, and the parser state is reset.

### Binary protocol and CRC

Packet integrity is validated using CRC-8/ATM with the following parameters:

| Parameter | Value |
|---|---|
| Polynomial | `0x07` |
| Initial value | `0x00` |
| RefIn / RefOut | `false` |
| XorOut | `0x00` |

The CRC is calculated over the two synchronization bytes, packet identifier, payload length and payload. The CRC field itself is excluded from the calculation. Multi-byte data uses little-endian byte order.

### Asynchronous execution and resource management

The applications use `async/await`, `CancellationToken`, `Channel<T>` and `PeriodicTimer`. Long-running operations and communication lifecycles support controlled termination. UI updates are dispatched through the WPF Dispatcher.

During shutdown, cancellation is requested, background tasks are awaited and associated resources are released.

### MVVM

The presentation layer uses `CommunityToolkit.Mvvm` for observable properties and relay commands, separating UI state and application actions from view definitions.

## Requirements

- Windows 10 or 11
- .NET 8 SDK for building from source
- Visual Studio 2022, JetBrains Rider or another .NET 8-compatible IDE with WPF support
- .NET 8 Desktop Runtime for framework-dependent published applications

## Getting started

Open the solution in a compatible IDE, restore NuGet dependencies and build the solution. Alternatively, from the solution directory on Windows:

```powershell
dotnet restore
dotnet build -c Release
```

### 1. Start the simulator

Run `Aviyonik.Simulator.exe` from the build or publish output, or start the simulator project from the IDE.

1. Select TCP or UDP.
2. Verify the port configuration.
3. Click **Başlat** (Start).
4. Verify that communication has started successfully.

| Parameter | Default |
|---|---|
| TCP server port | 5000 |
| UDP simulator local port | 5000 |
| UDP simulator destination port | 5001 |

The active simulator generates two telemetry packet types at 200 ms intervals.

### 2. Start the operator interface

Run `Aviyonik.KullaniciArayuzu.exe` or start the corresponding project from the IDE.

1. Set the IP address to `127.0.0.1`.
2. Select the same transport as the simulator.
3. Verify the port configuration.
4. Click **Bağlan** (Connect).
5. Verify the connection status and incoming packets.

| Parameter | Default |
|---|---|
| IP address | `127.0.0.1` |
| TCP destination port | 5000 |
| UDP destination port | 5000 |
| UDP operator interface local port | 5001 |

The default configuration is intended for running both applications on the same computer.

## Commands and settings

The operator interface supports lighting controls, setting changes and queries for current setting states.

### Commands

Connect to the simulator, activate the relevant command button and verify the returned feedback. Following command execution, the relevant state is queried to update the UI.

### Settings

1. Use the relevant setting control.
2. The setting packet is sent to the simulator.
3. The simulator validates the submitted value and returns feedback.
4. The operator interface updates the setting state according to the received feedback.

Settings accept `0` and `1`. Invalid values are not applied. Repeated submissions for the same setting are prevented while feedback is pending.

## Test automation

Test scenarios are defined in JSON. The runner locates WPF controls using their `AutomationId`, executes the associated MVVM commands and validates the resulting communication packets.

> This is application-integrated, command-level automation. It does not simulate physical mouse clicks or provide external UI automation coverage.

### Supported step types

| Type | Description |
|---|---|
| `HaberlesmeKontrol` | Verifies that expected telemetry packets arrive within the timeout |
| `KomutGonder` | Executes a command identified by `AutomationId` and validates feedback |
| `AyarGonder` | Sends a setting value and validates feedback |

### Default scenario

The default scenario is stored in `Test/varsayilan-test.json` and contains three steps:

| Step | Operation | Expected result |
|---|---|---|
| T01 | Communication check | Both telemetry packet types received |
| T02 | Turn on landing lights (`BtnLandingLightsOn`) | `Komut1`, `1.0` |
| T03 | Turn on taxi lights (`ChkTaxiLights`) | `Ayar2`, `1.0` |

### Running tests

1. Start the simulator and connect the operator interface.
2. Navigate to the automation section.
3. Click **Test Başlat** (Start Test).
4. Monitor individual step results.
5. Review the overall result and generated PDF report.

Manual controls are disabled during test execution to prevent interference.

| Control | Behavior |
|---|---|
| Start | Loads and validates the default scenario, then executes it |
| Pause | Allows the current step to finish before pausing between steps |
| Resume | Continues with subsequent steps |
| Stop | Requests cancellation of test execution |

Failed steps are recorded and subsequent steps continue. Completed step results are retained when execution is cancelled.

### Editing the JSON scenario

Modify `Test/varsayilan-test.json` to change, add or remove steps. The file is reloaded whenever a test starts, so restarting the application is unnecessary.

The following example uses English descriptions while preserving the actual configuration schema:

```json
{
  "TestAdi": "Avionics Communication Test",
  "Adimlar": [
    {
      "Id": "T01",
      "Tip": "HaberlesmeKontrol",
      "Aciklama": "Verify incoming telemetry packets",
      "BeklenenPaketler": [3, 4],
      "ZamanAsimiMs": 5000
    },
    {
      "Id": "T02",
      "Tip": "KomutGonder",
      "Aciklama": "Turn on landing lights",
      "AutomationId": "BtnLandingLightsOn",
      "BeklenenGeriBesleme": {
        "CevapTipi": "Komut1",
        "CevapDegeri": 1.0
      },
      "ZamanAsimiMs": 3000
    },
    {
      "Id": "T03",
      "Tip": "AyarGonder",
      "Aciklama": "Turn on taxi lights",
      "AutomationId": "ChkTaxiLights",
      "GonderilenDeger": 1.0,
      "BeklenenGeriBesleme": {
        "CevapTipi": "Ayar2",
        "CevapDegeri": 1.0
      },
      "ZamanAsimiMs": 3000
    }
  ]
}
```

### Configuration reference

| Field | Accepted values | Description |
|---|---|---|
| `TestAdi` | Non-empty string | Scenario name |
| `Adimlar` | Array containing at least one step | Ordered test steps |
| `Id` | Unique, non-empty string | Step identifier |
| `Tip` | `HaberlesmeKontrol`, `KomutGonder`, `AyarGonder` | Step type |
| `Aciklama` | String | Description displayed in results |
| `AutomationId` | Existing WPF AutomationId | Target command or setting control |
| `BeklenenPaketler` | Integer array, e.g. `[3, 4]` | Expected telemetry packet identifiers |
| `BeklenenGeriBesleme` | Object containing `CevapTipi` and `CevapDegeri` | Expected feedback |
| `GonderilenDeger` | `0` or `1` | Setting value |
| `ZamanAsimiMs` | Positive integer | Timeout in milliseconds |

#### Communication check (`HaberlesmeKontrol`)

```json
{
  "Id": "T01",
  "Tip": "HaberlesmeKontrol",
  "Aciklama": "Verify both telemetry packet types",
  "BeklenenPaketler": [3, 4],
  "ZamanAsimiMs": 5000
}
```

Packet ID `3` identifies Communication Packet 1; ID `4` identifies Communication Packet 2. Use `[3]` or `[4]` to check only one type. With `[3, 4]`, both distinct types must arrive. Repeated reception of one type does not satisfy the other requirement.

#### Command execution (`KomutGonder`)

```json
{
  "Id": "T02",
  "Tip": "KomutGonder",
  "Aciklama": "Turn on landing lights",
  "AutomationId": "BtnLandingLightsOn",
  "BeklenenGeriBesleme": {
    "CevapTipi": "Komut1",
    "CevapDegeri": 1.0
  },
  "ZamanAsimiMs": 3000
}
```

The runner locates the specified button, executes its asynchronous command and waits for matching feedback. The step succeeds only when both the feedback type and value match. Otherwise, it fails if matching feedback does not arrive within the timeout.

The `AutomationId` must match the value defined in XAML.

#### Setting execution (`AyarGonder`)

```json
{
  "Id": "T04",
  "Tip": "AyarGonder",
  "Aciklama": "Turn off taxi lights",
  "AutomationId": "ChkTaxiLights",
  "GonderilenDeger": 0.0,
  "BeklenenGeriBesleme": {
    "CevapTipi": "Ayar2",
    "CevapDegeri": 0.0
  },
  "ZamanAsimiMs": 3000
}
```

Use `0` or `0.0` to disable a setting and `1` or `1.0` to enable it. The expected feedback value should correspond to the intended operation.

#### Expected feedback (`BeklenenGeriBesleme`)

```json
{
  "CevapTipi": "Ayar2",
  "CevapDegeri": 1.0
}
```

- `CevapTipi`: A member of the protocol's feedback type enum, such as `Komut1`, `Komut2`, `Komut3` or `Ayar1` through `Ayar4`.
- `CevapDegeri`: Expected numeric feedback value.

The simulator can return `0.0` or `1.0` for valid operations and `-1.0` for invalid commands or settings. Both fields must match exactly for a feedback check to pass.

#### Timeouts

| `ZamanAsimiMs` | Duration |
|---|---|
| 1000 | 1 second |
| 3000 | 3 seconds |
| 5000 | 5 seconds |
| 10000 | 10 seconds |

Timeouts govern waiting for expected telemetry or feedback. A timed-out step is recorded as failed, and subsequent steps continue.

#### Scenario validation

Execution does not start if any of the following conditions apply:

- Empty scenario name
- Missing or empty step collection
- Empty or duplicate step identifiers
- Unsupported step type
- Zero or negative timeout
- Missing `AutomationId` for command or setting steps
- Setting value other than `0` or `1`

During execution, a missing or disabled target control or missing expected feedback causes the corresponding step to fail.

JSON scenarios can only invoke existing application controls and supported step types. Adding an unknown `Tip` or `AutomationId` does not introduce new application functionality.

## PDF reports

The automation runner generates a PDF report containing:

- Scenario name and execution identifier
- Start and end timestamps
- Overall result and planned steps
- Individual step results, errors and descriptions
- Successful and failed step counts

Reports are saved in `Test/Raporlar/`. Failed or cancelled executions can still produce reports containing available results. Invalid scenarios are not executed. If PDF generation fails, execution results are retained and the user is notified.

## Telemetry recording

1. Connect to the simulator.
2. Select **Kaydı Başlat** (Start Recording).
3. Allow incoming telemetry to be recorded.
4. Select **Kaydı Durdur** (Stop Recording).

Records are stored in JSON Lines (`.jsonl`) format. Each line represents a telemetry record containing a timestamp, packet identifier and packet data.

An asynchronous queue separates file writing from the packet reception flow, avoiding direct blocking on file I/O.

## Telemetry playback

1. Disconnect from live communication.
2. Select a `.jsonl` file using **Log Dosyası Seç** (Select Log File).
3. Select **Log Oynat** (Play Log).
4. Observe the telemetry updates in the UI.

Playback supports play, pause, resume and stop. Recorded timestamps preserve the timing intervals between packets. Live communication and playback cannot run simultaneously.

## MATLAB export

Recorded telemetry can be converted to MATLAB MAT-File v5 format.

1. Select the MATLAB conversion operation in the operator interface.
2. Choose a JSONL telemetry file.
3. Wait for conversion to finish.
4. Open the generated `.mat` file in MATLAB.

The conversion reuses the shared telemetry packet deserializers.

## Runtime files

| Path | Purpose |
|---|---|
| `Test/varsayilan-test.json` | Editable default automation scenario |
| `Test/Raporlar/` | Generated PDF test reports |
| `Log Kayitlari/` | JSONL telemetry recordings |
| `Matlab Donusumleri/` | Converted MATLAB files |

## Technology stack

| Technology | Purpose |
|---|---|
| C# / .NET 8 | Application platform |
| WPF | Windows desktop UI |
| CommunityToolkit.Mvvm | MVVM infrastructure |
| TCP / UDP sockets | Network communication |
| System.Threading.Channels | Asynchronous producer-consumer processing |
| System.Text.Json | JSON serialization |
| PDFsharp / MigraDoc | PDF report generation |
| MatFileHandler | MATLAB MAT-File generation |

Third-party dependencies remain subject to their respective license terms. Refer to the licenses associated with the package versions used by the solution.
