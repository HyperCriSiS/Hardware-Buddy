using System.Runtime.InteropServices;

namespace LibreHardwareMonitor.KernelDriver.PawnIo;

internal sealed class HardwareDriver : IHardwareDriver
{
    public string Name => "PawnIO";

    public bool TryOpen()
    {
        if (Software.OperatingSystem.IsUnix)
            return false;

        if (RuntimeInformation.OSArchitecture != Architecture.X64)
            return PawnIo.CanOpenDevice();

        PawnIo module = PawnIo.LoadModuleFromResource(typeof(LpcPort).Assembly, LpcPort.ModuleResourceName);

        try
        {
            return module.IsLoaded;
        }
        finally
        {
            module.Close();
        }
    }

    public IIntelMsr CreateIntelMsr() => new IntelMsr();

    public IAmdFamily0F CreateAmdFamily0F() => new AmdFamily0F();

    public IAmdFamily10 CreateAmdFamily10() => new AmdFamily10();

    public IAmdFamily17 CreateAmdFamily17() => new AmdFamily17();

    public ILpcPort CreateLpcPort() => new LpcPort();

    public ILpcAcpiEc CreateLpcAcpiEc() => new LpcAcpiEc();

    public IChromeOsEc CreateChromeOsEc() => new LpcCrOSEc();

    public IIsaBridgeEc CreateIsaBridgeEc() => new IsaBridgeEc();

    public IGigabyteIteController CreateGigabyteIteController() => null;

    public IRyzenSmu CreateRyzenSmu() => new RyzenSmu();

    public INvidiaTemperatureAccess CreateNvidia() => new Nvidia();

    // Memory modules are read through RAMSPDToolkit, which loads its own PawnIO modules.
    public void Dispose()
    { }
}
