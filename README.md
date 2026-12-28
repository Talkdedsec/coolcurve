<img src="assets/coolcurve.png" width="96" alt="CoolCurve logo">

# CoolCurve

Fan control for Windows laptops. Pick Quiet, Balanced or Cool, draw your own curve, or leave it to the laptop. English and Turkish. [Türkçe](README.tr.md)

![CoolCurve window](docs/img/window.png)

## Features

- One-click choices: Automatic, Quiet, Balanced, Cool, Full speed and your own curve
- Live temperatures, fan speeds and a five-minute history
- Optional: switch to Quiet on battery and back with the charger, warn at 95°, change mode with Ctrl+Alt+F, start with Windows
- Lives in the tray; no account, no telemetry

## Supported laptops

| Laptop | How | State |
|---|---|---|
| Uniwill / Tongfang boards (some Monster, XMG and Tuxedo models) | Found automatically, no driver needed | Developed on a Monster Abra A5 V19.3 |
| Others | Open a profile for your model: CoolCurve `.json` or an NBFC `.xml` | Experimental, tested only against a simulated controller |

Profiles need the [PawnIO](https://pawnio.eu) driver and its `LpcACPIEC.bin` module in `%APPDATA%\coolcurve`. CoolCurve ships neither of them, and no laptop profiles.

## Safety

- Nothing is written to the hardware until you pick a mode.
- The curve cannot go below a minimum speed, and above 90° the fans always run at full speed.
- The fans return to automatic when you exit, when the temperature cannot be read and when the fan does not respond.
- If Windows ends the program by force, a Uniwill laptop keeps following the curve by itself. A laptop driven by a profile keeps its last speed until CoolCurve is opened again or the laptop restarts.
- A profile for the wrong model can stop the fan. Use only one made for your exact model.
- Do not run it together with another fan control program.

## Build

Needs the .NET 10 SDK.

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

Checks without hardware: `dotnet build`, then `coolcurve.exe --selftest report.txt`. Interface without hardware: `coolcurve.exe --demo`.

## Credits

Register addresses for Uniwill boards were checked against the public [tuxedo-drivers](https://github.com/tuxedocomputers/tuxedo-drivers) sources. CoolCurve contains no NBFC code or profiles; it only reads the same file layout.

[Website](https://talkdedsec.github.io/coolcurve/) · [talkdedsec.com](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec) · MIT License
