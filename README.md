<div align="center">

<img src="assets/coolcurve.png" width="112" alt="CoolCurve logo: a green five-blade fan">

# CoolCurve

**Your laptop's fan, on your terms.**<br>
Pick Quiet, Balanced or Cool, draw your own curve, or leave it to the laptop.

[![Build](https://github.com/Talkdedsec/coolcurve/actions/workflows/build.yml/badge.svg)](https://github.com/Talkdedsec/coolcurve/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/Talkdedsec/coolcurve?label=release&color=b6ff00&labelColor=141414)](https://github.com/Talkdedsec/coolcurve/releases/latest)
![Windows x64](https://img.shields.io/badge/Windows-x64-b6ff00?labelColor=141414)
![.NET 10](https://img.shields.io/badge/.NET-10-b6ff00?labelColor=141414)
[![MIT license](https://img.shields.io/badge/license-MIT-b6ff00?labelColor=141414)](LICENSE)

[**Download**](https://github.com/Talkdedsec/coolcurve/releases/latest) · [**Try the curve online**](https://talkdedsec.github.io/coolcurve/) · [Will it work on mine?](#will-it-work-on-my-laptop) · [FAQ](#faq) · [Türkçe](README.tr.md)

<img src="docs/img/window.png" width="860" alt="The CoolCurve window: temperatures, fan speeds and a five-minute history on the left, fan modes and the curve on the right">

</div>

## Why CoolCurve

- **One click is enough.** Six choices, from Automatic to Full speed. No registers and no tables to fill in.
- **Your curve is yours.** Drag five points. Trying a preset never overwrites them.
- **It gives the fan back.** On exit, on an error, or when a sensor stops answering, the laptop takes over again.
- **It stays small.** One 750 KB file that lives in the tray, with no account, no telemetry and no network connection.

## Get started

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64), or run:

   ```powershell
   winget install Microsoft.DotNet.DesktopRuntime.10
   ```

2. Download `coolcurve.exe` from the [latest release](https://github.com/Talkdedsec/coolcurve/releases/latest) and put it in a folder it can stay in. There is no installer.
3. Open it and accept the admin prompt. Windows allows fan control only with admin rights.
4. Pick a mode. Until you do, CoolCurve only reads.

> [!NOTE]
> The file is not code-signed yet, so Windows SmartScreen may warn about it. Every release lists the file's SHA-256, and you can always [build it yourself](#build-it-yourself).

## Pick a mode

| Mode | What it does |
|---|---|
| **Automatic** | The laptop runs its own fans |
| **Quiet** | Speeds up late. Less noise, a little warmer |
| **Balanced** | A middle way between noise and heat |
| **Cool** | Speeds up early. Cooler but louder |
| **Full speed** | Everything the fans have, all the time |
| **Custom** | Your own curve |

<img src="docs/img/presets.svg" width="760" alt="Fan speed at each temperature for the Quiet, Balanced and Cool presets. All three reach full speed above 90 degrees.">

## Extras

<img align="right" src="docs/img/settings.png" width="300" alt="The CoolCurve settings panel">

All of these are in **Settings**:

- **Start with Windows**, straight to the tray
- **Use Quiet on battery**, then return to your mode with the charger
- **Warn at 95°** when the CPU stays that hot
- **Change mode with Ctrl+Alt+F** from any program
- **English or Turkish**

The tray icon shows the CPU temperature. Right-click it to change mode without opening the window.

<br clear="right">

## Will it work on my laptop?

| Laptop | What you need | State |
|---|---|---|
| **Uniwill / Tongfang boards**: some Monster, XMG and Tuxedo models | Nothing, it is found by itself | ✅ Developed on a Monster Abra A5 V19.3 |
| **Other laptops** | A profile for your exact model and the PawnIO driver | 🧪 Experimental, tested only against a simulated controller |

The quickest way to find out is to open it. If your laptop is not recognised, CoolCurve says so and writes nothing.

<details>
<summary><b>Using a profile on another laptop</b></summary>

<br>

1. Install the [PawnIO](https://pawnio.eu) driver.
2. Put its `LpcACPIEC.bin` module in `%APPDATA%\coolcurve`.
3. In CoolCurve choose **Open laptop profile** and pick a CoolCurve `.json` or an NBFC `.xml` made for your exact model.

CoolCurve ships neither the driver nor any profiles.

> [!WARNING]
> A profile decides which hardware registers are written. One for the wrong model can stop the fan. Watch the temperature the first time, and go back to Automatic if anything looks odd.

</details>

## How it protects your laptop

- Nothing is written until you pick a mode.
- The curve has a minimum speed at every temperature and never falls as it gets hotter.
- Above 90° the fans always run at full speed.
- If it is hot and the fan does not follow, or the temperature cannot be read, control goes back to the laptop.
- On Uniwill boards only a short, fixed list of addresses can be written. See `Ec.CanWrite` in [src/Ec.cs](src/Ec.cs).

**If Windows ends the program by force**, a Uniwill laptop keeps following the curve by itself, because the curve is stored in its controller. A laptop driven by a profile keeps its last fan speed until CoolCurve is opened again or the laptop restarts.

## FAQ

<details>
<summary><b>Can I use it with another fan control program?</b></summary>

No. Two programs writing to the same fan get in each other's way. Close the other one first.
</details>

<details>
<summary><b>Why does the first curve take so long?</b></summary>

The curve is written to the laptop's controller one value at a time. The first time can take half a minute.
</details>

<details>
<summary><b>Does it slow the laptop down?</b></summary>

It reads the sensors every two seconds, and every six when the window is closed and the mode is Automatic. In demo mode, with the window closed, it used about 14 MB of private memory and almost no CPU.
</details>

<details>
<summary><b>How do I remove it?</b></summary>

Turn off **Start with Windows**, choose **Exit** from the tray icon, then delete `coolcurve.exe` and the `%APPDATA%\coolcurve` folder.
</details>

<details>
<summary><b>It does not work on my laptop. What should I send?</b></summary>

[Open an issue](https://github.com/Talkdedsec/coolcurve/issues) with your laptop's exact model and the message CoolCurve shows. For a security problem, follow [SECURITY.md](SECURITY.md) instead.
</details>

## Build it yourself

You need the .NET 10 SDK.

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

You can test it without touching any hardware:

```powershell
dotnet build
bin\Debug\net10.0-windows\coolcurve.exe --selftest report.txt   # checks, written to report.txt
bin\Debug\net10.0-windows\coolcurve.exe --demo                  # the interface with a made-up laptop
```

## Credits

Uniwill register addresses were checked against the public [tuxedo-drivers](https://github.com/tuxedocomputers/tuxedo-drivers) sources. CoolCurve was inspired by [NBFC](https://github.com/hirschmann/nbfc) and can read its profile layout, but contains none of its code or profiles.

---

<div align="center">

<a href="https://talkdedsec.com"><img src="docs/img/talkdedsec.png" width="72" alt="Talkdedsec"></a>

Made by **Talkdedsec**<br>
[talkdedsec.com](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec) · [MIT License](LICENSE)

</div>
