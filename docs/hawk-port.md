# Porting the HAWK driver

Upstream commit e96bbe3 (upstream PR 2666) added HAWK, a second kernel driver from the NuGet package BlackSharp.Driver, next to PawnIO and made it the default. This fork has adopted the driver layer of that commit with PawnIO as the only driver. This file lists what is left if HAWK is adopted later.

## Already adopted

- The interfaces in `LibreHardwareMonitorLib/KernelDriver` (`IHardwareDriver`, `ILpcPort`, `IMsr`, `IAmdFamily17`, `ISuperIoRegister` and the others) and the static `HardwareDriver` that counts computer sessions and opens `Mutexes` and `OpCode`.
- The PawnIO modules under `KernelDriver/PawnIo`, including the fork's `IntelMchbar`, which is not behind an interface yet.
- The callers: CPU, GPU, Super I/O chip classes (register access through `ISuperIoRegister`), embedded controllers, Ryzen SMU, and the category based session handling of `Computer`.
- `Amd10Cpu`, `AmdLegacyClockDecoder` and `GigabyteController` are in the code but unused, because family 10h to 16h CPUs and the Gigabyte ITE controller only work with HAWK.

Kept on purpose:

- `HardwareDriverKind` has only `PawnIo`. `Computer.SwitchHardwareDriver`, `HardwareDriver.GetStorageDeviceHost` and `HardwareDriver.ResetFailedOpen` were left out.
- `IHardwareDriver` has no `CreateMemory()`. Memory modules still go through RAMSPDToolkit (`RAMSPDToolkitDriver.cs`) and drives through DiskInfoToolkit.
- Fork behavior that differs from e96bbe3: `Amd17Cpu` shows the clock from the P0 state when the current P-state reads 0 (upstream hides it), decodes the VID with SVI3 on Zen 4 and Zen 5, and reads SMN for the memory timings under the PCI bus lock (`ReadSmnLocked` throws on a failed read). `NvidiaGpu` keeps the Blackwell core temperature handling. `Nct677X` keeps half degrees and the 0xFFFF fan check. `LpcIO` reports an unknown Winbond chip only after the ITE check.

## Step 3: HAWK

1. Take `KernelDriver/Hawk/*` from e96bbe3, add `Hawk` to `HardwareDriverKind` (after `PawnIo`, so PawnIO stays the default until decided otherwise) and the `Hawk.HardwareDriver` case in `HardwareDriver.CreateDriver`.
2. Add the package `BlackSharp.Driver`. It requires `BlackSharp.Core` 1.3.3; the Avalonia projects reference 1.2.6 and must be raised with it (NuGet refuses a downgrade). Check that RAMSPDToolkit-NDD and DiskInfoToolkit still restore and work next to `BlackSharp.Core` 1.3.3.
3. Take `GetCurrentProcessorNumberEx` (NativeMethods.txt) and `LibC.sched_getcpu`, both used by `Hawk/ProcessorTarget.cs`.
4. Enable `Amd10Cpu` in `CpuGroup` when `HardwareDriver.Kind == HardwareDriverKind.Hawk`.
5. Take `Computer.SwitchHardwareDriver` and the related members of `HardwareDriver`, then add a driver choice to the Options of Hardware Buddy (with German translation) and decide what the PawnIO status bar warning and install button mean when HAWK is selected.
6. Put `IntelMchbar` behind an interface; HAWK has its own MCHBAR read.
7. Memory: with HAWK, RAMSPDToolkit still needs PawnIO for the SMBus. Reading memory modules through HAWK needs the package swap below.

## Step 4, optional: memory and storage packages

Upstream replaced RAMSPDToolkit-NDD and DiskInfoToolkit with `BlackSharp.Hardware.Memory` and `BlackSharp.Hardware.Storage`.

- Memory: `DimmMemory` and `MemoryGroup` are rewritten upstream. The fork's additions must be ported onto `MemoryHardware`: SPD profile properties (JEDEC, XMP, EXPO), the thermal limits of `SpdThermalSensor` (deleted upstream), the BMC check before the SMBus is searched, and the invariant culture report. Upstream gains DDR5 PMIC sensors, more timing sensors and hot plug events. Pin `HardwareLocalization.Culture` to en-US, since the DIMM sensor names come from localized strings and Hardware Buddy has a language option. Module identifiers change from `memory/dimm/{accessor index}` to `memory/dimm/{slot index}`.
- Storage: mostly a rename of the types. Confirm that `WearLevelingCount`, `NandWrites`, `IsUsbConnected`, `IsRemovable` and `StorageBusType.Spaces`, which the fork uses, exist in `BlackSharp.Hardware.Storage`. Keep the fork's Storage Spaces model in `StorageGroup`.

## Checking

`tools/SensorDump` records all sensors before and after a change on real hardware. The driver layer was checked that way on an AMD Ryzen 7 5800X with an ASUS ROG Strix X570-E Gaming (Nuvoton NCT6798D and embedded controller) and an NVIDIA GTX 1080 Ti: the same devices and sensors with the same names, and only load, clock and throughput values differed. Fan control writes were not tried.
