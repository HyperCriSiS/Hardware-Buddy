<p align="center"><img src="docs/images/icon.png" alt="Hardware Buddy icon" width="128"></p>

# Hardware Buddy

**A hardware monitor for Windows, forked from LibreHardwareMonitor and adapted to my own needs.**

[![Build](https://github.com/HyperCriSiS/Hardware-Buddy/actions/workflows/master.yml/badge.svg)](https://github.com/HyperCriSiS/Hardware-Buddy/actions/workflows/master.yml)
[![Release](https://img.shields.io/github/v/release/HyperCriSiS/Hardware-Buddy?label=Release)](https://github.com/HyperCriSiS/Hardware-Buddy/releases)
[![License](https://img.shields.io/github/license/HyperCriSiS/Hardware-Buddy?label=License)](LICENSE)
[![Windows](https://img.shields.io/badge/Windows-x64%20%7C%20x86%20%7C%20ARM64-0078D4?logo=windows&logoColor=white)](#-installation)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Languages](https://img.shields.io/badge/Languages-55-2EA44F)](#%EF%B8%8F-configuration)

This is an independent fork of [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor). It started from upstream commit [9e2d677](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/commit/9e2d677cefff5c614ecc38da88fbc447eb478e2a) of November 11, 2026, and is developed on its own from there. Hardware Buddy is its desktop app. It grew out of upstream's Avalonia app, which was still marked as in development at that point and showed only the sensor tree with value, minimum and maximum. I adapted it to my own needs, wherever the original got in my way: drives get a health verdict in plain words, sensors warn at their limits, memory timings and module profiles are readable at a glance, and the sensor tree can be grouped, sorted, filtered, renamed and pinned to a dashboard.

Hardware Buddy does not take over the settings of LibreHardwareMonitor's Windows Forms app, so renamed or hidden sensors have to be set again. Files and folders keep the old names: the program file is still `LibreHardwareMonitor.Avalonia.exe`, and settings, logs and other data are still stored in folders named `LibreHardwareMonitor`. No NuGet package is published from here. Upstream changes after the fork point are not pulled in automatically; a weekly check lists new upstream commits in its run summary for review, and a few open upstream pull requests were adopted by hand. This fork is not affiliated with the LibreHardwareMonitor project.

> [!IMPORTANT]
> Hardware Buddy needs the [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) and administrator rights. The CPU, motherboard and memory sensors also need the [PawnIO](https://pawnio.eu) driver, version 2.0 or newer.

## ✨ Features

- Reads motherboards, Intel and AMD processors, NVIDIA, AMD and Intel graphics cards, memory, drives, network adapters, power supplies, batteries, fan and pump controllers and power monitors through the LibreHardwareMonitor library
- Sensor tree with value, minimum, maximum and average, grouped by hardware or by sensor type, to sort, filter, rename and hide
- Details pane with a summary of each device, its properties and the history of the selected sensor
- Dashboard with tiles of pinned sensors, a gadget that stays on top and an icon in the notification area whose tooltip shows the sensors you choose
- Warnings above and below limits of your own and at the limits the hardware reports
- Health verdict for drives from their SMART values, with a SMART window and a daily history
- Memory window with the timings in use on AMD Ryzen, Threadripper and EPYC CPUs and the build and rated profiles of DDR4 and DDR5 modules
- CSV log of the pinned sensors and a read-only web server for other apps
- Sensor mapping assistant and board files to name the sensors of a motherboard
- Hardware report for support requests, with serial numbers and names removed
- Start with Windows, start minimized, temperatures in °F
- 55 languages, among them Arabic, Hebrew, Persian and Urdu from right to left
- Optional automatic updates from the GitHub releases, checked against their SHA-256 hash
- Two designs, Golden Times and Classic, each light, dark or like Windows, with a font of your choice

## 📦 Installation

1. Install the [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) and [PawnIO](https://pawnio.eu). The app can also install PawnIO for you, with the button in its status bar.
2. Download the zip for your system from the [releases](https://github.com/HyperCriSiS/Hardware-Buddy/releases), for most PCs the `win-x64` one. Pre-releases are test builds of `master`.
3. Unpack it into any folder and start `LibreHardwareMonitor.Avalonia.exe`.

To update, replace the files in that folder. Settings and logs are kept elsewhere.

> [!TIP]
> If you turn on **Start with Windows**, the app starts with administrator rights at every sign-in without asking. A folder that only administrators can change, such as `C:\Program Files\Hardware Buddy`, then keeps other programs from swapping the file for their own.

## 🚀 Usage

![Hardware Buddy with the sensor tree and the details pane](docs/images/sensors.png)

Right-click a sensor to pin it to the dashboard, to show it in the tooltip of the notification area icon, to set a limit with **Warn above** or **Warn below**, or to rename or hide it, and right-click a column header to choose the columns. **Sensors** and **Dashboard** switch the view, next to the filter box in the middle of the title bar. In the toolbar below, **Group by** shows the current choice and changes it, and **Sort by** switches the devices or sensor types at the top between the default order and A to Z with each click. The eye button shows the hidden sensors, also those that are hidden by default, the next one expands or collapses the whole tree, and the arrow resets min, max and average. **Details** shows the pane on the right; on memory modules and on AMD CPUs that report their memory timings it offers **Memory details**, on drives **SMART values**. **Options** holds the settings below, and the **⋯** menu at the right end **Map sensors**, **Create report**, **Reload hardware**, **About** and **Exit**.

![The dashboard with pinned sensors](docs/images/dashboard.png)

## ⚙️ Configuration

The settings below are in **Options**, in its sections from Appearance to Other apps, and are kept between sessions. Hover an option for its explanation.

| Option | Default | Effect |
|---|---|---|
| Language | Like Windows | One of 55 languages, or the language of Windows if the app has it; applies from the next start. All but English and German are machine translated |
| Theme | Golden Times | Golden Times, or Classic, the upstream look |
| Color mode | Like Windows | Shows the design light or dark, or like the mode of Windows |
| Font | Default | A font and a font size for the whole program |
| Temperatures in °F | off | Shows temperatures in degrees Fahrenheit; the web server keeps Celsius |
| Update every | 1 s | How often the sensors are read, from 0.5 to 5 seconds |
| History covers | 5 min | How far back the history in the details pane reaches, from 1 minute to 1 hour |
| Read drive data | At every update | How often drives are asked for their SMART data, including the temperature of most drives: at every update or every 10th to 100th |
| Read hardware | All | Which kinds of hardware the app opens: motherboard, CPU, memory, graphics cards, drives, network, cooling controllers (fan hubs, pumps, AIO coolers), power supplies, batteries and power monitors. Switched off hardware is not accessed at all |
| Leave out USB drives | off | Drives connected through USB are not read |
| Start view | Last used | The view after the start: the last one used, the sensors or the dashboard |
| Start with Windows | off | Starts the app with administrator rights at sign-in through a scheduled task, without asking. It replaces the autostart of LibreHardwareMonitor's Windows Forms app, which uses the same task |
| Start minimized | off | Starts minimized, in the notification area when minimizing goes there |
| Minimize on close | off | The close button and Alt+F4 minimize the window instead, into the notification area when minimizing goes there; **Exit** ends the app |
| Icon in the notification area | on | Shows sensor values as tooltip: the sensors chosen with **Show in the notification area tooltip** in their context menu, else the pinned ones; **Sensors in the tooltip** sorts or removes them, with a preview |
| Minimize to the notification area | off | Minimizing hides the window in the notification area |
| Show gadget | off | A small window with the pinned sensors that stays on top |
| CSV log | off | Writes the pinned sensors at every update or every 5 s to 1 h, with a new file per day or per session and when the pinned sensors change, in `Documents\LibreHardwareMonitor\Logs` or a folder of your choice |
| Automatic hardware limits | on | Warns when a sensor crosses a limit its hardware reports |
| Web server | off | Serves `data.json` on port 8085 or the port set below it, only to this computer while **Only from this computer** is on |
| Require sign-in | off | The web server answers only clients that send this user name and password (HTTP Basic); the password is stored as a hash |
| Install new versions automatically | off | Looks for a newer release on GitHub at the chosen interval (every 6 or 12 hours, daily, weekly or a number of hours), checks it against the SHA-256 hash of the release, replaces the app and starts it again; settings and Start with Windows stay. **Update now** looks right away |
| Include pre-releases | off | Pre-releases count as newer versions too |

## 🔀 Differences from upstream

I adapted the app to my own needs. Everything below differs from upstream commit 9e2d677, the point where this fork started. The [changelog](CHANGELOG.md) describes the changes in more detail.

### Added to the app

| Feature | What it does |
|---|---|
| Title bar and toolbar | Sensors and Dashboard switch and filter box in the middle of the title bar; in the toolbar below Group by with the current choice on the button and Sort by, which switches between Default and Name with a click, icon buttons with tooltips for Show hidden, Expand or collapse all and Reset min, max and average, then Details, Options with the settings in sections, and the ⋯ menu with Map sensors, Create report, Reload hardware, About and Exit; in narrow windows the toolbar wraps onto more rows |
| Grouping | By hardware or by sensor type, the types with the most watched first. Network adapters, drives and memory are gathered in groups, the adapters by kind (physical, virtual, filter and system drivers) and the drives by kind (SSD, HDD, storage pools, removable, virtual, other) |
| Sorting | Sort by orders the devices or sensor types at the top from A to Z, or back in the default order, with a click. The sensors of a group sort by value, minimum, maximum or average with a click on the column captions of a category row, or of a device row when grouped by sensor type |
| Average column | The average of each sensor since the start |
| Columns | Show or hide the Value, Min, Max and Average columns with a right click on a column header; the tree keeps the width you give a column |
| Reset and reload | Reset min, max and average starts these three values of every sensor over at the current reading. Reload hardware opens all devices again, for example after you connected one, and starts them over as well |
| Hide and rename | Hide sensors; Show hidden shows them dimmed, and Show in the context menu brings them back. Rename sensors and devices, with Default name to go back |
| Correct readings | Correct reading in the context menu of a sensor changes the numbers behind its value where the library offers them, such as the offset of a motherboard temperature, the divider (Ri, Rf, Vf) of a motherboard voltage, TjMax and slope of Intel CPUs. Default brings the original numbers back |
| Hidden by default | Sensors that are hidden by default, such as the NVIDIA throttle reasons and PCIe link values, show only with Show hidden; details such as the PCIe link maximum are listed under Advanced in the details |
| Expand and collapse | One button in the toolbar expands or collapses the whole tree, with a plus while any node is collapsed and a minus otherwise, Expand all below and Collapse all below in the context menu; the tree remembers expanded and collapsed nodes between sessions, after hardware changes and for hardware that was gone for a while |
| Fan duty cycle | Each fan with a matching control shows it as Duty cycle below its speed; other controls stay under Controls |
| Fan control | The context menu of a fan or pump on the motherboard or graphics card fixes the duty cycle at a percentage after a warning, or leaves it to the hardware with Automatic control. Exiting hands it back, the next start fixes it again; after a crash, or when a hanging device delays the exit, it can stay fixed until the computer restarts. AMD cards that take no fan speed from the driver interface do not offer it. There are no fan curves |
| Details pane | Properties of the selected device or sensor, a summary of each device with its current load, temperatures and power, an overview of a sensor type with its highest and lowest reading per device and the sensors outside their limits, and the history of the selected sensor over 1 minute to 1 hour as a line with its lowest and highest reading. Drag its edge to resize it; in narrow windows it moves below the tree |
| Dashboard | Pin sensors from the context menu and see them as tiles with the current value and the last 60 updates as a line, a minute at the default interval; arrange the tiles in categories of your own and move them by drag and drop |
| Gadget | A small window with the pinned sensors that stays on top; drag it anywhere, its place is kept |
| Notification area | An icon with sensor values as tooltip, those you choose in the context menu, in an order you set in Options, or else the pinned ones, as many whole lines as fit in the 127 characters Windows shows; a menu to show or hide the window and to exit, and minimizing to the notification area |
| Minimize on close | The close button and Alt+F4 minimize the window instead, into the notification area when minimizing goes there, and the app keeps running; Exit in the ⋯ menu ends it |
| About | In the ⋯ menu: the version, the copyright and links to the project and to the license, which open in the browser without administrator rights |
| Warnings | Warn above and Warn below for every sensor except data amounts, throughput, durations and health states, and automatic limits where the hardware reports one, such as drives, memory modules, NVIDIA cards and Corsair power supplies. A small window in the corner of the screen and the status bar name the sensors outside their limits. The details of a sensor show its automatic limit and, where it differs, its critical limit |
| Drive health | A verdict of good, caution or critical from the SMART values, with the reasons in plain words; transfer errors count as a cable matter, not against the drive |
| SMART window | Each SMART value with its unit and a description. A daily history in `Documents\LibreHardwareMonitor\SmartHistory` shows how far each value moved in 30 days and, for NVMe drives, estimates the years left; a drive that is not rated good raises a warning |
| Memory window | The timings in use with a description of each, and every DDR4 and DDR5 module with its build and rated profiles; the CPU details keep one line such as DDR4-3600 16-20-20-36 1T |
| Start options | Start view, Start minimized and Start with Windows |
| Fahrenheit | Temperatures in °F in the tree, the details, the dashboard and the tooltip |
| CSV log | The pinned sensors at every update or every 5 s to 1 h, with a new file per day or per session and when the pinned sensors change |
| Web server | A read-only `data.json` in the format of LibreHardwareMonitor's Windows Forms app on port 8085 or a port of your choice, with data sizes scaled to their unit and an optional sign-in by user name and password |
| Hardware report | Shown for review first, then copied or saved; serial numbers, asset tags, UUIDs, MAC addresses, the computer name and the user name are removed |
| Sensor mapping | For boards whose temperatures have no names, and offered only while there are such temperatures: Map sensors measures the unnamed motherboard temperatures at idle and under full CPU load, suggests what each one is, and renames or hides it right away |
| Board files | JSON files in `Documents\LibreHardwareMonitor\Boards` name or hide the sensors of a motherboard; your own renames win. See [docs/board-files.md](docs/board-files.md) |
| Hints | A moving bar until the first readings arrive, and a warning in the status bar when PawnIO is missing or older than 2.0, with a button that downloads the signed official setup and runs it |
| Font | A font and a font size for the whole program |
| Golden Times | A second design and the default: blue-gray surfaces with gold as the accent, light or dark. The upstream look stays available as Classic |
| Color mode | Light, dark or like Windows, for Golden Times and for Classic |
| Language | 55 languages instead of English and German, chosen in the options instead of always the language of Windows; right to left for Arabic, Hebrew, Persian and Urdu |
| Updates | Looks for a newer release on GitHub every 6 or 12 hours, daily, weekly or at an interval of your own, checks the download against the SHA-256 hash of the release, replaces itself and starts again; off by default, with pre-releases as an option |
| Settings | The view, the pinned sensors, the sensors of the tooltip, the limits, the column widths, the width of the details pane and the window's place, size and maximized state are kept between sessions; a window whose place is on no screen any more opens centered |

### Added to the hardware library

| Hardware | What is added |
|---|---|
| AMD memory timings, DDR4 | On every Zen, Zen+, Zen 2 and Zen 3 CPU with DDR4, among them Ryzen 1000 to 5000, the APUs up to Cezanne and Threadripper: the main timings, tRFC, tRFC2 and tRFC4, tREFI, the turnaround timings (tRDRD and tWRWR with SCL, SC, SD and DD, tRDWR, tWRRD), the PHY delays, power down and bank group swap. Laptops with soldered LPDDR4 are left out |
| AMD memory timings, DDR5 | On Zen 4 and Zen 5 with DDR5, among them Ryzen 7000, 8000G and 9000, laptops with DDR5 modules, Threadripper 7000 and 9000 and EPYC 8004, 9004 and 9005: the main, secondary and tertiary timings, tRFC, tRFC2 and tRFCsb, tREFI, the mode register and PHY delays, power down, command rate and gear down, from the memory P-state in use |
| AMD memory settings | ProcODT, RttNom, RttWr, RttPark, the drive strengths and the setup times from the firmware, on boards with DDR4 |
| Memory modules | Module type, ranks, chip width and density, the standard speed and the rated profiles of DDR4 and DDR5 modules (XMP on DDR4, XMP 3.0 and EXPO on DDR5), each as speed, main timings and voltage |
| AMD Ryzen 3000 and 5000 desktop CPUs | With the SMU table versions 0x240903, 0x380805 and 0x380905: CLDO VDDP and CLDO VDDG (on Ryzen 5000 split into IOD and CCD); with 0x380905 (Ryzen 5000 with one CCD, such as the Ryzen 7 5800X) also CPU PPT, core and SoC power, TDC, the fabric, uncore and memory clocks, the SoC temperature and, with eight cores, a temperature per core |
| Device properties | CPU (vendor, family, model, stepping, cores, threads, preferred core ranking from AMD CPPC2 or Intel Turbo Boost Max 3.0), memory modules, drives, NVIDIA driver, motherboard and BIOS, network adapters and their driver |
| Kinds | Network adapters as physical, virtual or filter driver, drives as SSD, HDD, removable or virtual |
| NVIDIA | PCIe link generation and width as sensors, hidden by default, and the PCIe link maximum and the power limits as properties |
| Limits | Drives, memory modules with a thermal sensor and NVIDIA cards report limits for warnings: drives their warning temperature, else their critical one, else 60 °C for hard disks and 70 °C for SSDs; memory modules the limit programmed into them or the JEDEC limit of 85 °C; NVIDIA cards the temperature at which they cut their clock sharply |
| Sensor names | `ISensor.DefaultName`, the name the library gives a sensor, which a rename does not change |
| MSI MPG Ai1300TS PCIE5 | Rail currents, the twelve 12V-2x6 pin currents, output power, efficiency, temperature and fan of this power supply |
| Gigabyte boards | Named voltages with their scaling, temperatures, fans and fan controls for 592 more boards, from A320 and B350 up to X870, B850, Z890 and B860, taken from the it87 driver fork |
| ASUS boards | The embedded controller sensors of 29 more boards, as the Linux driver asus-ec-sensors knows them, and the Super I/O sensors of the ROG STRIX X570-E GAMING |
| More boards | Named sensors for eleven board models from their lm-sensors files, for the ASUS ROG STRIX B860-I GAMING WIFI, ASRock Z97 Extreme6, ASRock W790 WS R2.0 and MSI PRO Z690-A DDR4, and the temperatures of the MSI MEG Z690 Unify |
| Board data file | Super I/O boards are described in `LibreHardwareMonitorLib/Resources/SuperIOBoards.txt` instead of code, except boards that need their own read code; a new board takes a few lines and can be matched by its product name |
| Hardware choice | Kinds of hardware switched off in the options are not opened at all, and USB drives can be left out, without a restart |
| Public types | `SensorType.Health` for health states, `HardwareType.StorageSpaces` for Storage Spaces pools and spaces, and `SMBios.HasIpmiDevice`, whether the board has a management controller |

### Changed behavior

| Area | Upstream | This fork |
|---|---|---|
| Name and icon | LibreHardwareMonitor | Hardware Buddy, with a chip icon of its own; the program file, settings, logs and the autostart task keep their names |
| Administrator rights | The Avalonia app starts without them | The app asks for them at the start, since many sensors need them |
| Update timing | One second plus the time the update takes | Every second, or every 0.5 to 5 seconds as chosen, on a fixed schedule |
| Factor group | Factors | Multipliers on a CPU, Counts and ratios elsewhere |
| Unnamed Nuvoton temperatures | Temperature #3 | Temperature #3 (AUXTIN0), with the input of the chip |
| GPU engines | Engines of the same type share one name | They are numbered |
| NVIDIA fan | The fan speed from the tachometer is called GPU | GPU Fan, like its control |
| NVIDIA PCIe throughput | Both directions on every update | One direction per update, so reading the card takes about half the time |
| Hardware report | Values can show in scientific notation | Plain numbers; SMART raw values as whole numbers and NVIDIA thermal limits below zero as negative values |
| Boards with a management controller | Searched for memory modules over the SMBus | Not searched, as a precaution, since the search cut the standby power of some of them; memory load and usage still show |
| Super I/O boards | Defined in code, about 6300 lines | Read from a data file, except boards with their own read code; the code shrank to about 1150 lines |
| MSI MEG Z790 GODLIKE MAX | Voltage input 8 is called AVCC3 | +3.3V |

### Fixed

- ROG Strix X670E-A/E/F: Vcore no longer doubled, CPU Termination no longer halved.
- TUF GAMING X570-PLUS and X570-PLUS_BR use the sensor names of the Wi-Fi model, with chipset temperature and fan.
- AMD Zen CPUs group their SMT threads by core.
- AMD core clocks fall back to the P0 clock and APERF/MPERF when the current P-state reads 0, and missing AMD clocks and multipliers and missing network loads show as unavailable instead of NaN.
- The effective clocks of AMD Ryzen CPUs no longer record a minimum of 0 MHz from the first reading.
- AMD Ryzen CPUs whose core VIDs cannot be read no longer show an empty VID sensor per core.
- The core VIDs of Zen 4 CPUs from family 19h model 60h on, such as the Ryzen 7000 desktop CPUs, and of Zen 5 CPUs use the SVI3 encoding and no longer read far too low and inverse to the load.
- Intel CPUs that are not known yet read TjMax from the processor instead of assuming 100 °C.
- Intel CPU power is read on its own package, so systems with several CPUs no longer show hundreds of thousands of watts.
- CPU load sensors get unique identifiers and correct values with more than 64 logical processors, and every CPU of a multi-socket system shows its thread loads.
- AMD GPUs ignore voltages above 5 V, which the driver can report as nonsense.
- NVIDIA GPU fans show no value instead of speeds above 20000 RPM.
- The 12VHPWR pin voltages of ASUS Astral graphics cards no longer share an identifier with the GPU core voltage.
- Nuvoton NCT6683D, NCT6686D and NCT6687D fans show no value instead of 65535 RPM while the chip has no reading.
- Six more temperature registers of the Nuvoton NCT6798D and NCT6799D show half degrees.
- The ASUS PRIME X470-PRO shows its T Sensor temperature instead of the VRM temperature twice.
- Reading the embedded controller is much faster where it answers quickly, because a wait now checks the controller every 0.1 ms for the first 2 ms, instead of sleeping up to 15 ms after each check that finds it busy.
- The extra NVMe temperature sensors no longer read 0.15 °C lower than the composite temperature.
- Network adapters are listed once: the filter drivers Windows binds to them no longer show up as extra adapters.
- Network adapters without a link speed no longer get a utilization sensor that shows NaN or 100 %.
- IPMI no longer fails when the board controller answers the SDR repository request with a completion code only.
- Searching the memory modules at the start is faster, because the library asks Windows for a 1 ms timer during the search.
- A kind of hardware that fails while the library opens it no longer leaves the kinds opened before it open, so opening again does not add them twice.
- After the computer wakes from sleep, Hardware Buddy opens the hardware again, so fans no longer stay at 0 RPM and full duty. LibreHardwareMonitor's Windows Forms app already did this.
- The selected sensor stays selected when hardware appears above it.

### Adopted from upstream

Changes taken from open pull requests of LibreHardwareMonitor. Credit goes to their authors.

| Change | Upstream PR | Author |
|---|---|---|
| Support the WireView Pro II Noctua Edition | [2644](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2644) | geretti |
| Add the MOS fan on the ASRock X870E Taichi | [2641](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2641) | Betalos |
| Ignore zero core temperature readings on NVIDIA Blackwell GPUs | [2624](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2624) | st7105 |
| Read the Intel Meteor Lake iGPU temperature from MCHBAR, with the PawnIO module IntelMCHBAR | [2551](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2551) | orizaruk |
| Show why an NVIDIA GPU limits its clocks (NVML throttle reasons, hidden by default as advanced values) | [2600](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2600) | i-rinat |
| Decode NCT6792D temperatures like the newer Nuvoton chips and add the ASRock B550M-ITX/ac | [2590](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2590) | umbertotechnopreneur |
| Add the ASUS ProArt Z490-CREATOR 10G (adapted: fan names written out) | [2604](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2604) | Slion |
| Fall back to the WDDM temperature when ADL reports no AMD GPU core temperature (adapted: only until ADL has delivered a value) | [2593](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2593) | tauCross |
| Add or update the MSI MAG B650 Tomahawk WiFi, ASUS ROG Crosshair VI Hero, ROG Crosshair X870E Glacial, ROG Crosshair X670E Hero and Gene and ROG Strix B850-I (adapted: the X670E thermistor kept, two Nuvoton temperatures named clearly) | [2645](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2645) | irusanov |
| Add the Gigabyte Z890 Aorus Master | [2512](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2512) | ForgiveForGit |
| Read the Cooler Master XG750 Plus Platinum PSU over USB | [2643](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2643) | loredavid |
| Move hardware access behind a driver layer (adapted: PawnIO stays the only driver, without HAWK; memory modules and drives keep RAMSPDToolkit and DiskInfoToolkit) | [2666](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2666) | Blacktempel |
| Monitor Windows Storage Spaces: pools with health, capacity, missing disks and repair progress, member disks under their pool (adapted: shown in Hardware Buddy and its web server, the Windows Forms parts left out) | [2541](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2541) | scardus |
| Name the second chipset temperature of the MSI X870E Carbon WiFi and Godlike (adapted: "Chipset #2" like the X870E Ace Max) | [2617](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2617) | igor-tkachev |
| Choose the folder for the CSV logs, or go back to the default folder (adapted: written for the Hardware Buddy options) | [2548](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2548) | sguergachi-tdy |
| Restoring the default name of a sensor or device removes the custom name from the settings (adapted: library part only) | [2605](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2605) | ageorge95 |
| Do not report an ITE chip that is detected right after as an unknown Winbond, Nuvoton or Fintek chip | [2660](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2660) | gameshack |
| Add the PM table 0x00620205 of Granite Ridge desktop CPUs: power, current, voltage and temperature sensors from the SMU | [2653](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2653) | ElSerda |
| Support the ASUS TUF GAMING A620M-PLUS | [2671](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2671) | fernandoaugusto21 |

### Project

- `tools/SensorDump` records every device with its properties and sensors and compares two recordings, to check a library change on real hardware.
- `tools/SuperIOBoardData` formats and checks the board data file and records the board configuration before and after a refactor; the pull request build runs its check. Two scripts in the same folder generated the Gigabyte and lm-sensors board data.
- [CHANGELOG.md](CHANGELOG.md) lists the changes, [docs/board-files.md](docs/board-files.md) describes the board files, [docs/hawk-port.md](docs/hawk-port.md) what is left to adopt upstream's HAWK driver.
- Releases and test builds, as pre-releases, are published on GitHub. `packaging/symenu` describes the current release for the portable program launcher SyMenu.
- Dependabot keeps the packages and actions current, a weekly workflow lists new upstream commits in its run summary and ports motherboards that are new to the board data, which merge and ship as a pre-release on their own when nothing else changed, and issue and pull request templates and `AGENTS.md` describe how to contribute.
- The Windows Forms app and its Aga.Controls tree view are removed, along with its browser page and its build artifacts. Hardware Buddy is the only app in this repository.

## 🛠️ Development

The library also targets .NET 11, so building needs the .NET 11 SDK:

```powershell
dotnet build LibreHardwareMonitor.Avalonia\LibreHardwareMonitor.Avalonia\LibreHardwareMonitor.Avalonia.csproj -c Release -p:Platform=x64
```

With only the .NET 10 SDK installed, add `-p:TargetFrameworks=net10.0`. Start the result as administrator.

## 🩺 Troubleshooting

- **CPU, motherboard or memory sensors stay empty.** Click Install PawnIO or Update PawnIO in the status bar, or install PawnIO from pawnio.eu and restart the app. The status bar says when it is missing or outdated.
- **Other devices cannot reach the web server.** Turn off **Only from this computer** and allow the port, 8085 by default, in an inbound rule of Windows Defender Firewall; Windows does not ask for it on its own.
- **Windows asks for administrator rights at every start.** The app needs them. With **Start with Windows** it starts at sign-in without asking.
- **A sensor has a wrong name or reads nonsense on your board.** Rename or hide it in the context menu, let **Map sensors** suggest names, or write a [board file](docs/board-files.md).
- **A server board shows no memory modules.** Boards with a management controller are not searched for them, as a precaution.

## 💬 Support

Report problems and ideas in the [issues](https://github.com/HyperCriSiS/Hardware-Buddy/issues); for a sensor problem, add the report from **Create report**. Report security problems privately, see [SECURITY.md](SECURITY.md). Problems that also occur in LibreHardwareMonitor belong [upstream](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/issues) as well.

## 🙏 Credits

Hardware Buddy builds on [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) and its contributors, which in turn builds on Open Hardware Monitor. All credit for the hardware library goes there. The authors of the adopted pull requests are named in the table above. Board data comes in part from the [it87 driver fork](https://github.com/frankcrawford/it87) by Frank Crawford, from lm-sensors configuration files and from the Linux driver asus-ec-sensors.

## 📄 License

MPL-2.0, the same as upstream. Some parts are licensed under other terms, see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). See [LICENSE](LICENSE).
