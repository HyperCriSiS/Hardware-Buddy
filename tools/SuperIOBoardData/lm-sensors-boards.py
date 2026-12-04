"""Writes table entries for thirteen boards from their lm-sensors files, transcribed by hand.

Each entry is the generic configuration the board had before, with the inputs the file names renamed and scaled, so
nothing a board showed is lost. Voltage factors are those of the file; the Linux driver doubles inputs 2, 3, 7 and 8
itself, which the generic configuration does with 34/34. Temperatures: the file's temp1 to temp6 are SYSTIN, CPUTIN and
AUXTIN0 to AUXTIN3, which are indices 2, 1 and 3 to 6 here; temp7 and above depend on the firmware and are not taken.
"""
import sys

TEMP = {1: 2, 2: 1, 3: 3, 4: 4, 5: 5, 6: 6}
FANS = {"NCT6779D": 5, "NCT6791D": 6, "NCT6792D": 6, "NCT6792DA": 6, "NCT6793D": 6, "NCT6795D": 6, "NCT6797D": 7, "NCT6798D": 7}
# Ri and Rf for a factor of 1 + Ri / Rf.
R = {1: ("0", "1"), 2: ("10", "10"), 3: ("20", "10"), 4: ("30", "10"), 5: ("40", "10"), 5.04: ("4.04", "1"), 6.6: ("56", "10"), 6.625: ("45", "8"), 12: ("11", "1"), 3.327: ("768", "330")}

# name: (chips, manufacturer, voltages {input: (name, factor of the file)}, temperatures {tempN: name}, fans {fanN: name})
B = {
    "A300M-STX": ("NCT6793D", "ASRock", {0: ("Vcore", 2), 2: ("AVCC", 1), 3: ("+3.3V", 1), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1), 9: ("+12V", 6.625), 13: ("+5V", 3)},
                  {2: "VRM", 3: "Motherboard"}, {1: "CPU_FAN2", 2: "CPU_FAN1"}),
    "B450 Gaming-ITX/ac": ("NCT6792D,NCT6792DA", "ASRock", {0: ("Vcore", 2), 2: ("AVCC", 1), 3: ("+3.3V", 1), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1), 9: ("+12V", 6.625), 13: ("+5V", 3)},
                           {2: "VRM", 3: "Motherboard"}, {1: "CHA_FAN1", 2: "CPU_FAN1", 3: "CHA_FAN2"}),
    "X370 Gaming K4": ("NCT6779D", "ASRock", {0: ("Vcore", 2), 1: ("VPPM", 2), 2: ("AVCC", 1), 3: ("+3.3V", 1), 4: ("+12V", 6.6), 5: ("VDDCR SoC", 1), 6: ("DRAM", 1), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1),
                                              10: ("DRAM VTT", 1), 12: ("+5V", 3), 13: ("VDDP", 1), 14: ("+1.8V", 1)},
                       {1: "Motherboard", 2: "CPU", 3: "Auxiliary", 4: "VRM"}, {1: "Chassis Fan 3", 2: "CPU Fan 1", 3: "CPU Fan 2", 4: "Chassis Fan 1", 5: "Chassis Fan 2"}),
    "Z390 Extreme4": ("NCT6791D", "ASRock", {0: ("Vcore", 2), 1: ("+5V", 3), 4: ("+12V", 12), 6: ("PCH +1.0V", 1), 9: ("VCCST", 1), 11: ("VCCIO", 1), 12: ("DRAM", 1), 13: ("DRAM VPP", 2), 14: ("VCCSA", 1)},
                      {1: "Motherboard", 2: "CPU"}, {1: "CHA Fan 3/WP", 2: "CPU Fan 1", 3: "CPU Fan 2/WP", 4: "CHA Fan 1/WP", 5: "CHA Fan 2/WP"}),
    "Z390M-ITX/ac": ("NCT6793D", "ASRock", {0: ("Vcore", 2), 2: ("AVCC", 1), 3: ("+3.3V", 1), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1), 9: ("VTT", 1), 12: ("+12V", 6.6), 13: ("+5V", 3)},
                     {2: "CPU", 3: "Motherboard"}, {1: "Chassis Fan 1/Pump", 2: "CPU Fan 1", 5: "Chassis Fan 2"}),
    "Z390 Taichi": ("NCT6791D", "ASRock", {0: ("Vcore", 2), 1: ("+5V", 3), 3: ("+3.3V", 1), 4: ("+12V", 12), 5: ("CPU PLL2", 1), 6: ("PCH +1.0V", 1), 11: ("VCCIO", 1), 12: ("DRAM", 1), 13: ("DRAM VPP", 2), 14: ("VCCSA", 1)},
                    {1: "Motherboard"}, {1: "Chassis Fan 3", 2: "CPU Fan 1", 3: "CPU Fan 2", 4: "Chassis Fan 1", 5: "Chassis Fan 2"}),
    "PRIME Z370-A": ("NCT6793D", "ASUS", {0: ("Vcore", 2), 1: ("+5V", 5), 2: ("AVCC", 1), 3: ("+3.3V", 1), 4: ("+12V", 12), 6: ("CPU Graphics", 2), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1), 9: ("CPU Sustain", 1),
                                          10: ("DRAM", 2), 11: ("CPU System Agent", 1), 12: ("PCH Core", 1), 14: ("CPU I/O", 1)},
                     {1: "Motherboard"}, {1: "CHA_FAN1", 2: "CPU_FAN", 3: "M.2_FAN", 5: "AIO_PUMP", 6: "CHA_FAN2"}),
    "B450M MORTAR (MS-7B89)": ("NCT6797D", "MSI", {0: ("Vcore", 1), 1: ("+5V", 5), 2: ("AVCC", 1), 3: ("+3.3V", 1), 4: ("+12V", 12), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1), 9: ("CPU 1.8V", 1), 10: ("CPU VDDP", 1),
                                                   12: ("CPU SoC", 1), 13: ("DRAM", 2), 14: ("+5V Standby", 3.327)},
                               {1: "System", 2: "SoC VRM", 3: "CPU VRM", 5: "Chipset"}, {2: "CPU Fan", 3: "System Fan 1", 4: "System Fan 2", 5: "System Fan 3"}),
    "X470 GAMING PRO (MS-7B79)": ("NCT6795D", "MSI", {0: ("Vcore", 1), 1: ("+5V", 5.04), 2: ("AVCC", 1), 3: ("+3.3V", 1), 4: ("+12V", 12), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1), 9: ("CPU 1.8V", 1), 12: ("CPU SoC", 1), 13: ("DRAM", 2)},
                                  {1: "System", 2: "SoC VRM", 3: "CPU VRM", 5: "Chipset"}, {1: "Pump Fan", 2: "CPU Fan", 3: "System Fan 1", 4: "System Fan 2", 5: "System Fan 3", 6: "System Fan 4"}),
    "X570-A PRO (MS-7C37)": ("NCT6797D", "MSI", {0: ("Vcore", 1), 1: ("+5V", 5), 2: ("AVCC", 1), 3: ("+3.3V", 1), 4: ("+12V", 12), 7: ("+3V Standby", 1), 8: ("CMOS Battery", 1), 9: ("VTT", 1), 12: ("CPU SoC", 1), 13: ("DRAM", 2)},
                             {1: "System", 3: "VRM MOS", 5: "Chipset"}, {1: "Pump Fan", 2: "CPU Fan", 3: "System Fan 1", 4: "System Fan 2", 5: "System Fan 3", 6: "System Fan 4", 7: "Chipset Fan"}),
}
B["X370 Taichi"] = B["X370 Gaming K4"]
B["B450M MORTAR TITANIUM (MS-7B89)"] = B["B450M MORTAR (MS-7B89)"]

DOUBLED = (2, 3, 7, 8)
out = []
groups = {}
for name, data in B.items():
    groups.setdefault(id(data), (data, []))[1].append(name)
for data, names in groups.values():
    chips, manufacturer, volts, temps, fans = data
    rows = []
    for n in range(15):
        if n in volts:
            text, factor = volts[n]
            factor = factor * 2 if n in DOUBLED else factor
            rows.append("v\t%s\t%d\t%s\t%s\t0\t0" % (text, n, *(("34", "34") if n in DOUBLED and factor == 2 else R[factor])))
        elif n == 0:
            rows.append("v\tVcore\t0\t%s\t0\t0" % ("10\t10" if manufacturer == "ASRock" else "0\t1"))
        elif n in DOUBLED:
            rows.append("v\t%s\t%d\t34\t34\t0\t0" % ({2: "AVCC", 3: "+3.3V", 7: "+3V Standby", 8: "CMOS Battery"}[n], n))
        elif n == 9:
            rows.append("v\tCPU Termination\t9\t0\t1\t0\t0")
        else:
            rows.append("v\tVoltage #%d\t%d\t0\t1\t0\t1" % (n + 1, n))
    index_name = {TEMP[n]: text for n, text in temps.items()}
    rows.append("t\tCPU Core\t0")
    for i in range(1, 7):
        rows.append("t\t%s\t%d" % (index_name.get(i, "Temperature #%d" % i), i))
    count = min(FANS[c] for c in chips.split(","))
    for letter in "fc":
        for n in range(1, count + 1):
            rows.append("%s\t%s\t%d" % (letter, fans.get(n, "Fan #%d" % n), n - 1))
    out.append("board\t%s\t%s\t0,1\t%s\n%s\n" % (chips, manufacturer, ",".join('"%s"' % n for n in names), "\n".join(rows)))
open(sys.argv[1], "w", encoding="utf-8", newline="\n").write("".join(out))
print(len(B), "boards,", len(out), "entries")
