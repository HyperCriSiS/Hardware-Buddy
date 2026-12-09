# Changelog

## Unreleased

### Added

- A new design, Golden Times, now the default: dark blue-gray surfaces, with gold only as the accent color: where something is selected, focused or switched on, for the history line and progress bars. The previous look stays available as Classic (Options, Theme) and follows the light or dark mode of Windows as before. The design changes right away, without a restart.
- Automatic warning limits: a sensor whose hardware reports a limit warns when it crosses that limit, with nothing to set. Drives warn above the warning temperature they report, else above their critical temperature, else above 60 °C (hard disks) or 70 °C (SSDs), and implausible values count as not reported; memory modules with a thermal sensor above the limit programmed into it, or above the JEDEC limit of 85 °C; NVIDIA graphics cards above the temperature at which their hardware cuts the clock sharply, if the card reports it; Corsair power supplies outside the critical limits they report. Options switch the automatic limits on or off for all sensors, the context menu of a sensor shows its automatic limit and switches it off for that sensor, and a limit of your own replaces the automatic one. Hidden sensors warn only at limits of your own. Warn below (context menu) sets a lower limit, for example for fans, pumps or voltages. Sensors that leave their limits at the same time share one warning window, and a sensor warns again only after it came back clearly within the limit it crossed. The status bar now says "Outside limits" and gives the direction of each value, such as "above 70 °C". The Windows Forms app shows the new drive, memory and NVIDIA limits in its tooltips. Checked on one NVIDIA card only, and not yet on memory modules with a thermal sensor or on power supplies with critical limits.
- A hint while the window waits for the first sensor readings, which can take several seconds: a moving bar with "Detecting hardware…" over the empty sensor tree and the dashboard.
- Reset min, max and average (toolbar) starts these three values of every sensor over at the current reading; a value that is read rarely, such as the warning temperature of a drive, counts as minimum and maximum until it is read again. Reload hardware (Options) opens all devices again, for example after you connected one, and starts min, max and average over as well. Expand all and Collapse all (toolbar) open or close the whole tree at once.
- A right click on a column header of the sensor tree shows or hides the Value, Min, Max and Average columns. The tree keeps the width you give a column, and the window keeps its place, its size and whether it is maximized; if its place is no longer on any screen, it opens centered. The details of a sensor name the limit its hardware reports for the automatic warning and, where it differs, the critical limit.
- Minimize on close (Options): the close button and Alt+F4 minimize the window instead, into the notification area when minimizing goes there, and the app keeps running. Exit, now also at the end of the options, ends the app, and so can other programs, such as an installer. Show/Hide in the menu of the notification area icon hides the window or brings it back as it was. About (Options) shows the version, the license and links to the project and the license, which open in the browser without the administrator rights of the app.
- Choose the sensors that the tooltip of the notification area icon shows: right-click sensors in the tree and pick Show in the notification area tooltip. Without a choice the tooltip shows the pinned sensors, as before. Windows shows at most 127 characters, about five values, so the tooltip shows whole lines only and ends with "…" when more sensors are chosen than fit; shorter names (Rename) fit more. Sensors that are not present are left out, and until the first readings arrive the tooltip shows the app name. The choice is kept between sessions.
- Sorting per device when grouped by sensor type: each device row shows the column captions, like the category rows when grouped by hardware, and a click on one sorts the sensors of that device. The sensor type rows above them no longer show captions.
- DDR5 memory modules show how they are built and what they are rated for, like DDR4 modules: module type, ranks, chip width and density, the standard speed and the XMP 3.0 and EXPO profiles, each as speed, main timings and voltage. The timings are rounded as JESD400-5 prescribes, checked against the SPD contents of real DDR5 modules and the 128 JEDEC speed bins, not yet on a computer with DDR5.
- The SMART and memory windows draw their values as tables: a shaded header, lines between the rows and columns, every second row tinted and a frame around it. The memory timings get column captions, and each memory module gets its own shaded header.
- Memory timings on AMD Zen 4 and Zen 5 with DDR5, in the memory window: Ryzen 7000 and 9000 desktop CPUs, Ryzen 8000G, laptops with DDR5 modules, Threadripper 7000 and 9000 and EPYC 8004, 9004 and 9005. They show the speed, the main, secondary and tertiary timings, tRFC, tRFC2 and tRFCsb, tREFI, the mode register and PHY delays, power down, command rate and gear down, from the memory P-state in use. Laptops with LPDDR5 show nothing, as those with LPDDR4. The DDR4 and DDR5 timings are now read under the PCI bus lock that other monitoring programs take as well, so a program reading at the same moment cannot mix up the values. Not yet checked on a computer with DDR5.
- More memory timings on AMD with DDR4, in the memory window: tRFC2 and tRFC4, tREFI, tCKE, tSTAG, tMOD and tMODPDA, tMRD and tMRDPDA, tWRMPR, tRCPAGE, the read and write bans, the PHY delays (tPHYWRD, tPHYWRL, tPHYRDL), power down and bank group swap (BGS, BGS alt). The timings are now read on every Zen, Zen+, Zen 2 and Zen 3 CPU with DDR4, among them Ryzen 1000 and 2000, the APUs up to Cezanne and Threadripper, not only on Ryzen 3000 and 5000. Laptops with soldered LPDDR4 are left out, and on Threadripper and EPYC the first channel in use is read. tRFC comes from the register of the module that is in use.
- The voltages of the internal regulators on Ryzen 3000 and 5000 desktop CPUs: CLDO VDDP and CLDO VDDG (on Ryzen 5000 split into IOD and CCD), from the SMU table versions 0x240903, 0x380805 and 0x380905.
- A switch between Sensors and Dashboard at the left of the toolbar, instead of a single Dashboard button. The details pane and its button belong to the sensor view and are hidden on the dashboard, which gets the full width.
- Start options (Options): the view after the start, either the last one used, the sensors or the dashboard, and starting minimized, which goes to the notification area when minimizing does.
- Start with Windows (Options): a scheduled task starts the app with administrator rights when you sign in, without asking for them. LibreHardwareMonitor's Windows Forms app uses the same task, so turning the option on replaces the autostart that app set up there, and turning it off removes only a task that starts this app. Keep the app in a folder that only administrators can change, such as Program Files. Not yet checked with the Administrator protection of Windows 11.
- Named sensors for four more boards: ASUS ROG STRIX B860-I GAMING WIFI (voltages, temperatures and fans), ASRock Z97 Extreme6 (voltages), ASRock W790 WS R2.0 (fans) and MSI PRO Z690-A DDR4 (voltages). None of them was tested on the board. The MSI MEG Z790 GODLIKE MAX now calls its voltage input 8 +3.3V instead of AVCC3.
- Named sensors for eleven more board models, from their lm-sensors files: ASRock A300M-STX, B450 Gaming-ITX/ac, X370 Gaming K4, X370 Taichi, Z390 Extreme4, Z390M-ITX/ac and Z390 Taichi, ASUS PRIME Z370-A, MSI B450M MORTAR (also as TITANIUM), X470 GAMING PRO and X570-A PRO. Voltages get their names and scaling, the board temperatures and fans their names; everything else stays as it was, and what the files mark as unsure is not used.
- Named sensors for 592 more Gigabyte boards, from the A320 and B350 generation up to X870, B850, Z890 and B860: voltages with their scaling, temperatures, fans and fan controls carry the names of the board instead of numbers; what a board does not name stays under its number, so no fan and no fan control is lost. The boards are recognized by their product name. The data comes from the sensor templates of the it87 driver fork by Frank Crawford.
- The embedded controller sensors of 29 more ASUS boards, as the Linux driver asus-ec-sensors knows them: chipset, VRM, T_Sensor and water temperatures, extra fans and the CPU current, depending on the board. Among them the ProArt X870E-CREATOR WIFI, ROG STRIX B850-I, ROG STRIX X670E-A and X670E-I, TUF GAMING X670E-PLUS, ROG MAXIMUS Z790 EXTREME and the Pro WS boards for Threadripper.
- A summary of each device in the details: load, temperature, power and the other values that say how it is doing right now, for drives with the health verdict. Selecting the computer or a group, or nothing, shows the summaries of all its devices. The details pane is wider by default.
- The electrical memory settings on AMD boards with DDR4, in the memory window: ProcODT, RttNom, RttWr, RttPark, the four drive strengths and the three setup times. They come from the firmware (WMI class AMD_ACPI), which is asked once with its own read function; boards without it show nothing.
- A window with the memory details (details pane, Memory details, on memory modules and on AMD CPUs that report their memory timings): the timings in use with a description of each, and every module with its build and rated profiles. The CPU details keep one line such as DDR4-3600 16-20-20-36 1T instead of the list of timings.
- A history of the SMART values of each drive, one line per day in Documents\LibreHardwareMonitor\SmartHistory. The SMART window shows how far each value moved in the last 30 days, and the verdict turns to caution when a counter that should stand still rises, such as reallocated sectors, even while its count is small. For NVMe drives the wear so far gives an estimate of the years left. A drive that is not rated good raises a warning window once and again when the reasons change, and is named in the status bar.
- DDR4 memory modules show how they are built and what they are rated for: module type, ranks, chip width and density, the standard speed and the XMP profiles, each as speed, main timings and voltage.
- A health verdict for drives with SMART values, in the details pane and the SMART window: good, caution or critical with the reasons in plain words, such as a value that reached its threshold, spare space running out or sectors a hard disk could not read. Transfer errors are named as a cable matter and do not count against the drive.
- A window with the SMART values of a drive (details pane, SMART values): each value with its unit, such as temperatures in degrees instead of Kelvin and data amounts instead of sector counts, and a description of what it means and when it matters. The window follows the values while it is open. The details pane keeps the summary and no longer lists the raw SMART table.
- The sensor tree remembers which nodes were expanded or collapsed: between sessions, after hardware was added or removed, and for hardware that was gone for a while.
- More memory timings on AMD Zen with DDR4, in the memory window: tRDRD and tWRWR (SCL, SC, SD, DD), tRDWR and tWRRD.
- Warnings for sensors (context menu, Warn above): when a sensor rises above its limit, a small window in the corner of the screen tells so, and the status bar lists the sensors outside their limits. The limit is entered in the unit shown and kept between sessions.
- tools/SensorDump records every device of a computer with its properties and sensors and compares two recordings, to check a library change on real hardware: it lists sensors that appeared, disappeared or changed their name and steady readings that moved a lot.
- Super I/O board configurations as data: the sensor lists of the boards moved from SuperIOHardware.cs (about 6600 lines at the time, now about 1150) to LibreHardwareMonitorLib/Resources/SuperIOBoards.txt, so a new board is a few lines there. A board that is the same for several manufacturers is written once, with * for all of them. A new board can be added by its SMBIOS product name in quotes, without a new model in the code. Boards with their own read functions, a mutex or GPIO access stay in code. tools/SuperIOBoardData checks the file in CI and can record the full board configuration before and after a refactor. No sensor changes.
- The details pane can be made wider or narrower by dragging its left edge; the width is kept between sessions.
- Board files: JSON files in Documents\LibreHardwareMonitor\Boards name or hide sensors of a motherboard without a new release; your own renames always win. See docs/board-files.md.
- CSV logging of the pinned sensors (Options), one line per poll in Documents\LibreHardwareMonitor\Logs, with a new file per day or when the pinned sensors change. No file is created while nothing is pinned, as upstream PR 2586 by Metaray proposed for the classic logger.
- A hardware report for support requests (Options, Create report): shown for review first, then saved or copied. Serial numbers, asset tags, UUIDs, MAC addresses, the computer name and the user name are removed.
- A gadget (Options): a small window that stays on top with the pinned sensors; drag it anywhere, its place is kept. Asked for in upstream issue 1768 and others.
- Temperatures in degrees Fahrenheit (Options), in the tree, the details, the dashboard and the tray tooltip. The web server keeps Celsius like the raw values.
- A history of the selected sensor in the details pane: the last five minutes as a line with the lowest and highest reading.
- An icon in the notification area with the pinned sensors as tooltip, a menu to show the window or exit, and an option to minimize to the notification area.
- A read-only web server for other apps (Options, off by default): data.json in the format of the classic app on port 8085, only from this computer unless that option is turned off. Data sizes and throughput are scaled to B, KB, MB, GB, TB or PB like in the app; the raw values stay in bytes. Asked for in upstream issue 1035 and others.
- A sensor mapping assistant for the motherboard temperatures (Options, Map sensors): it measures them for 20 seconds at idle and for 60 seconds with all CPU cores fully loaded, suggests from their reaction what each one is, renames a sensor right away, starting with a suggested name, and hides inputs that look unconnected.
- A dashboard: pin sensors from the tree (context menu) and see them as tiles with the current value and the last minute as a line. Pinned sensors and the view are kept between sessions.
- The MSI MPG Ai1300TS PCIE5 power supply: rail currents, the twelve 12V-2x6 pin currents (GPU Safeguard+), output power, efficiency, temperature and fan. Data from upstream issues 2647 and 2361.
- A warning in the status bar when PawnIO is missing or outdated, because CPU, motherboard and memory sensors then stay empty. Prompted by upstream issues 2348 and 2363.
- Temperature names for the MSI MEG Z690 Unify, including both T sensors, PCIe and M.2. Data from upstream issue 1306.
- The Super I/O sensors of the ASUS ROG STRIX X570-E GAMING: voltages, temperatures, and six named fans with their controls.
- Memory timings on Ryzen 3000 and 5000 desktop CPUs with DDR4: the speed, tCL, tRCD for read and write, tRP, tRAS, tRC, tRRD S and L, tFAW, tWTR S and L, tWR, tRTP, tCWL, tRFC, command rate and gear down.
- Each fan that has a matching control shows it, named Duty cycle, in a row below its speed.
- NVIDIA GPUs show their PCIe link generation and width as sensors, hidden by default, and the PCIe link maximum, the power limit and its default as properties.
- Advanced values (toolbar): sensors that are hidden by default, such as the NVIDIA throttle reasons and PCIe link values, and details such as the PCIe link maximum show only while this is on.
- Expand all below and Collapse all below in the context menu of the sensor tree.
- Column captions in the category rows, where a click sorts just that category.
- Network adapters, drives and memory get groups of their own in the sensor tree: the adapters by kind (physical, virtual, filter and system drivers), the drives by kind (SSD, HDD, removable, virtual, other).
- The library classifies network adapters as physical, virtual or filter driver and drives as SSD, HDD, removable or virtual.
- Renaming sensors and hardware (context menu, Rename), with Default name to go back.
- View settings are kept between sessions, such as the grouping and the sort order.
- Hiding selected sensors (context menu, Hide), with Show hidden to see them again.
- Sorting by name, by highest or lowest value, highest maximum or highest average (Sort by), a filter box and an Average column with the average since the start.
- A details pane with the properties of the selected device or sensor, such as its identifier and category; in narrow windows it moves below the tree.
- Grouping of the sensor tree by hardware or by sensor type (Group by).
- Device properties in the library, shown in the details pane: CPU (vendor, family, model, stepping, cores, threads and the preferred core ranking from AMD CPPC2 or Intel Turbo Boost Max 3.0), memory modules, drives, the NVIDIA driver, the motherboard and BIOS, and network adapters and their driver.

### Changed

- The Avalonia app is now called Hardware Buddy, in its windows, the notification area, the warning windows and the Windows task list, and has its own icon: a chip with a pulse line in the colors of Golden Times, with a dark edge so it stays visible on a light taskbar. Settings, logs, the autostart entry and the program file keep their names and places.
- The Details button makes the window narrower by the details pane when it hides the pane and wider again when it shows it, so the sensor values keep their place instead of spreading over the freed space. The window grows at most to the screen and moves left when it would reach past its edge; a maximized window keeps its size. Without the pane the window also opens narrower.
- The toolbar shows the tools of the sensor tree at a glance: Group by and Sort by are buttons that name the current choice and list the others, Advanced values and Show hidden switch on and off with a click, and three buttons with icons expand or collapse the whole tree and reset min, max and average. In narrow windows the toolbar wraps onto more rows. Map sensors moved to Options next to Create report.
- Options shows the explanations of Start with Windows and of the automatic limits as tooltips of these options instead of text below them, which makes the options shorter. Screen readers read them as help text.
- The Avalonia app asks for administrator rights at the start, which many sensors need.
- The factor group is named by its content: Multipliers on a CPU, Counts and ratios elsewhere, instead of Factors.
- Unnamed Nuvoton temperatures show the input of the chip, for example Temperature #3 (AUXTIN0).

### Fixed

- The anonymized hardware report also removes the raw SMBIOS table, which held the serial numbers and the UUID of the computer, board and memory modules as Base64.
- A device that fails to update, such as a USB power supply unplugged or not answering after sleep, no longer stops the readings and warnings of all other devices. Its sensors show no value until it works again.
- In Fahrenheit, temperature differences such as Distance to TjMax and the resolution of memory thermal sensors convert without the 32 degree offset, as does the rise under load in the sensor mapping, which no longer stays in Celsius. Limits of your own for these sensors that were entered in Fahrenheit before should be entered again. The hint of the automatic limits names its temperatures in Fahrenheit as well.
- The Windows Forms web server no longer fails on the health sensors of storage pools.
- Critical limits a device reports are used for automatic warnings only when they make sense: a limit of 0, or a low limit not below the high one, counts as not reported.
- A limit of 0 warns again after the value came back to 0, and a sensor that disappears, such as an unplugged drive, warns again when it returns outside its limit.
- Warnings in a row are added to the open warning window instead of opening windows on top of each other.
- A slow poll, such as one that creates a report, is no longer taken for sleep, which reopened every device.
- The web server, when open to the network, accepts the computer name alone or with a domain the computer belongs to (its own, one its network adapters got, or .local), no longer every name that starts with it.
- Closing the window ends the app also while the gadget or a warning window is open. Before, the app kept running with only these windows, and a click on the notification area icon failed, as the main window was gone.
- The window comes back from the notification area as it was before it went there: maximized only if it was maximized, and with Start minimized every time, not only the first time.
- Windows opened from the main window, such as SMART or the report, come back with it from the notification area instead of staying hidden until the app ends, and a report finished while the window is there no longer ends the app. With a dialog open the window goes to the taskbar instead, so the dialog stays open.
- The scroll bar of the details pane no longer covers the values at the right of the summaries: it takes a column of its own, like the scroll bar of the sensor tree.

- The app starts faster: searching for the memory modules and reading their SPD took 6 seconds with two DDR4 modules and now takes about 1, so the sensors show after under 3 seconds instead of 8. The SPD toolkit waits 1 ms after most accesses, which Windows stretches to 15.6 ms. The library now asks Windows for a 1 ms timer while it searches the modules, and reads the DDR4 details in blocks of 32 bytes, as for DDR5. The module details are the same as before. Computers with DDR3 or DDR5 modules should gain as well; not tested. Windows 11 can ignore the finer timer while the app is minimized, as when it starts minimized; the block reads alone take the search to about 4.5 seconds.
- The PRIME X470-PRO shows its T Sensor temperature instead of the VRM temperature twice.
- AMD GPUs no longer show a voltage of millions of volts when the driver reports nonsense for it (seen on the integrated GPU of a Ryzen 5 5600H, upstream issue 2652). Voltages above 5 V are ignored.
- As a precaution, boards with a management controller (BMC) are no longer searched for memory modules over the SMBus on Windows, so they show no memory modules and no module temperatures. On such boards the bus can be shared with the BMC and with power sequencing, and the search has left Supermicro TRX50 boards without standby power until mains power was removed (upstream issue 2649). A BMC is recognized by the IPMI entry of the firmware (SMBIOS type 38) or by the IPMI driver of Windows. Memory load and usage are still shown; the report says when the search was skipped. Not tested on such a board.
- Reading an NVIDIA GPU takes about half the time: the PCIe throughput, which the driver measures over 20 ms per direction, is read for one direction per update.
- AMD Ryzen 5000 CPUs with one CCD (SMU table version 0x380905) show CPU PPT, core power and SoC power from the SMU, and those with eight cores a temperature per core. The SMU sensors of these CPUs have fixed identifiers, so the identifiers of the core sensors are the same as without them.
- Drive details show host reads and writes in the same unit base as the sensors (powers of 1024), and NVMe SMART entries as raw values without the value, worst and threshold columns that only ATA drives have.
- Six more temperature registers of the Nuvoton NCT6798D and NCT6799D show half degrees.
- Network adapters without a link speed no longer carry a utilization sensor that shows NaN or 100 %.
- The hardware report prints sensor values as plain numbers instead of scientific notation.
- Reading the embedded controller is much faster where it answers quickly (144 ms down to 8 ms per update on an ASUS ROG Strix X570-E Gaming), because a wait now checks the controller every 0.1 ms for the first 2 ms, instead of sleeping up to 15 ms after each check that finds it busy.
- Intel CPUs that the app does not know yet read TjMax from the processor instead of assuming 100 °C, so their core temperatures are right.
- CPU load sensors get unique identifiers and correct values on systems with more than 64 logical processors, and every CPU of a multi-socket system shows its thread loads. Reported in upstream issue 1703.
- IPMI no longer fails when the board controller answers the SDR repository request with a completion code only. Reported in upstream issue 2599.
- Intel CPU power is read on its own package, so systems with several CPUs no longer show hundreds of thousands of watts. Reported in upstream issue 2018.
- After the computer wakes from sleep, the app opens the hardware again, so fans no longer stay at 0 RPM and full duty. LibreHardwareMonitor's Windows Forms app already did this. Reported in upstream issue 2636.
- The core VIDs of AMD Zen 4 CPUs from family 19h model 60h on, such as the Ryzen 7000 desktop CPUs, and of Zen 5 CPUs use the SVI3 encoding and no longer read far too low and inverse to the load. Reported in upstream issues 2084 and 1684.
- Nuvoton NCT6683D, NCT6686D and NCT6687D fans show no value instead of 65535 RPM while the chip has no reading. Reported in upstream issue 2640.
- NVIDIA GPU fans show no value instead of impossible speeds above 20000 RPM. Reported in upstream issue 1006.
- The voltage sensors of the 12VHPWR pins on ASUS Astral graphics cards no longer share an identifier with the GPU core voltage. Reported in upstream issue 2615.
- The sensor mapping no longer fails when two temperatures share an identifier.
- Network adapters are listed once: the filter drivers Windows binds to them (QoS, WFP, VPN, Hyper-V) no longer show up as extra adapters with the same traffic.
- AMD Ryzen CPUs whose core VIDs cannot be read no longer show a VID sensor per core that stays empty.
- The Vcore of the ASUS ROG Strix X570-E Gaming no longer reads twice the real voltage.
- The hardware report shows SMART raw values as whole numbers instead of rounded scientific notation, and NVIDIA default thermal limits below zero as negative values.
- The extra NVMe temperature sensors no longer read 0.15 °C lower than the composite temperature.
- The effective clocks of AMD Ryzen CPUs no longer record a minimum of 0 MHz from the first reading.
- AMD Ryzen 5000 CPUs with one CCD (SMU table version 0x380905), such as the Ryzen 7 5800X, show TDC, the fabric, uncore and memory clocks and the SoC temperature.
- A placeholder name such as "Fan #1" that an older version stored when a rename was reverted no longer hides the board's own sensor name.
- Sensors are read every second instead of every second plus the time the update takes, so the CSV log no longer skips seconds.
- The ASUS ROG Strix X570-E Gaming no longer shows two unconnected temperature inputs that always read about 91 °C. Its Super I/O chip now shows the CPU and chipset temperatures of the BIOS, and the input that was called CPU is named CPU Socket.
- GPU engines of the same type, such as two copy engines, are numbered instead of sharing one name, and the NVIDIA fan speed read from the tachometer is called "GPU Fan" like its control.
- The sensor tree keeps its selection when hardware appears above it.
- AMD core clocks fall back to the P0 clock and APERF/MPERF when the current P-state reads 0, and Vcore stays empty when the P-state status cannot be read.
- Missing AMD clocks and multipliers and missing network loads show as unavailable instead of NaN.
- AMD Zen CPUs group their SMT threads by core.

### Adopted from upstream

Changes taken from open pull requests of the original LibreHardwareMonitor project. Credit goes to their authors.

| Change | Upstream PR | Author |
|---|---|---|
| Support the WireView Pro II Noctua Edition | 2644 | geretti |
| Add the MOS fan on the ASRock X870E Taichi | 2641 | Betalos |
| Ignore zero core temperature readings on NVIDIA Blackwell GPUs | 2624 | st7105 |
| Read the Intel Meteor Lake iGPU temperature from MCHBAR (PawnIO module IntelMCHBAR from the official PawnIO.Modules 0.2.12 release) | 2551 | orizaruk |
| Show why an NVIDIA GPU limits its clocks (NVML throttle reasons, hidden by default as advanced values) | 2600 | i-rinat |
| Decode NCT6792D temperatures like the newer Nuvoton chips and add the ASRock B550M-ITX/ac | 2590 | umbertotechnopreneur |
| Add the ASUS ProArt Z490-CREATOR 10G (adapted: fan names written out) | 2604 | Slion |
| Fall back to the WDDM temperature when ADL reports no AMD GPU core temperature (adapted: only until ADL has delivered a value) | 2593 | tauCross |
| Add or update the MSI MAG B650 Tomahawk WiFi, ASUS ROG Crosshair VI Hero, ROG Crosshair X870E Glacial, ROG Crosshair X670E Hero and Gene, ROG Strix B850-I (adapted: the X670E thermistor kept, two Nuvoton temperatures named clearly) | 2645 | irusanov |
| Add the Gigabyte Z890 Aorus Master | 2512 | ForgiveForGit |
| Read the Cooler Master XG750 Plus Platinum PSU over USB | 2643 | loredavid |
| Monitor Windows Storage Spaces: pools with health, capacity, missing disks and repair progress, member disks under their pool, space details on the space's disk (adapted: shown in the Avalonia app and its web server, WinForms parts left out) | 2541 | scardus |
| Name the second chipset temperature of the MSI X870E Carbon WiFi and Godlike (adapted: "Chipset #2" like the X870E Ace Max) | 2617 | igor-tkachev |
| Choose the folder for the CSV logs, for example on a removable drive, or go back to the default folder (adapted: written for the Avalonia options) | 2548 | sguergachi-tdy |
| Restoring the default name of a sensor or device removes the custom name from the settings instead of storing the default, so later default names show (adapted: library part only, the app's rename dialog already restores the default) | 2605 | ageorge95 |
| Do not report an ITE chip that is detected right after as an unknown Winbond, Nuvoton or Fintek chip | 2660 | gameshack |
| Add the PM table 0x00620205 of Granite Ridge desktop CPUs (Ryzen 9 9950X3D): power, current, voltage and temperature sensors from the SMU | 2653 | ElSerda |
