# Windows Ground Zero

**Windows Ground Zero** (Ground Zero) is a C# GUI utility designed to strip Windows down to its bare essentials. Take control over your operating system by removing bloatware, killing telemetry, silencing AI and ads, disabling unnecessary services, and installing software from one interface.

> Disclaimer & Warning:
>
> Ground Zero applies deep system-level modifications, including the ability to permanently disable Windows Defender and Windows Updates. Always create a System Restore Point (built into the app) before applying aggressive presets like Ground Zero. Use at your own risk.

## Key Features

* 198 built-in tweaks covering optimizations, debloating scripts, and privacy controls.

* Smart presets:

  * **Essentials:** Safe, recommended tweaks for everyday users looking to speed up Windows and remove common bloat.

  * **Ground Zero:** Aggressive preset for maximum performance, minimal background processes, and total debloating.

* Fully customizable selection so you can pick the exact tweaks you want to apply.

* Dark Mode and Light Mode support.

* Built-in System Restore Point creation before making changes.

* Activity Tracker and logging with support for exporting detailed activity logs.

## What It Does

### Debloat and Clean

* Remove default preinstalled Windows UWP apps and bloatware.

* Strip out AI features and system-wide ads or suggestions.

* Remove resource-hungry background programs and unnecessary Windows services.

### Privacy and System Control

* Disable Windows telemetry, diagnostics, and data tracking.

* Permanently disable Windows Defender (optional).

* Permanently disable Windows Updates (optional).

### Performance and Visuals

* Disable unnecessary visual effects and animations for snappier UI responsiveness.

* Reduce idle RAM and CPU usage.

### Package Management and Tools

* **Winget Installer:** Automatically install `winget` (Windows Package Manager) if it is missing from your system.

* **App Installer:** Browse and batch-install third-party applications directly via `winget`.

* **Windows Activation:** Integrated support utilizing [Microsoft Activation Scripts (MAS)](https://github.com/massgravel/Microsoft-Activation-Scripts/tree/master).

## Previews

### 1. Debloat

![Debloat](previews/preview1.png)

### 2. Installing Apps

![Installing Apps](previews/preview2.png)

### 3. Activating

![Activating](previews/preview3.png)

### 4. Startup Apps

![Startup Apps](previews/preview4.png)

### 5. Restore

![Restore](previews/preview5.png)

### 6. Activity

![Activity](previews/preview6.png)

## Getting Started

### Prerequisites

* **OS:** Windows 10 or Windows 11 (64-bit recommended)

* **Permissions:** Administrator privileges (required to modify system services, registry keys, and packages)

* **.NET Runtime:** [.NET Desktop Runtime](https://dotnet.microsoft.com/download)

### Installation and Usage

1. Download the latest release from the [Releases](../../releases) page.

2. Right-click `GroundZero.exe` and select **Run as administrator**.

3. Click **Create Restore Point** before applying any tweaks.

4. Choose a preset (**Essentials** or **Ground Zero**) or manually select from the 198 tweaks.

5. Review your selections in the **Activity Tracker** and apply.

6. Restart your computer for all changes to take effect.

## Releases

You can find the program in my [releases](../../releases).

## Credits and Acknowledgments

* Activation integration powered by [Microsoft Activation Scripts (MAS)](https://github.com/massgravel/Microsoft-Activation-Scripts/tree/master) by massgravel.

* App installations powered by [Windows Package Manager (`winget`)](https://github.com/microsoft/winget-cli).

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
