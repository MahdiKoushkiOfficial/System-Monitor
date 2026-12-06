// =====================================================================
//  SpecsLoader.cs - system specifications (WMI + registry):
//  CPU, memory, GPU, storage and network adapters
//  Needs a reference to System.Management.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;

namespace SystemMonitor
{
    internal sealed class SpecItem
    {
        public string Headline;
        public List<KeyValuePair<string, string>> Rows = new List<KeyValuePair<string, string>>();

        public SpecItem(string headline)
        {
            Headline = headline;
        }

        public void Add(string label, string value)
        {
            Rows.Add(new KeyValuePair<string, string>(label, value));
        }
    }

    internal sealed class SpecsData
    {
        public List<SpecItem> Cpu;
        public List<SpecItem> Memory;
        public List<SpecItem> Gpu;
        public List<SpecItem> Storage;
        public List<SpecItem> Network;
    }

    internal static class SpecsLoader
    {
        public static SpecsData Load()
        {
            SpecsData data = new SpecsData();
            data.Cpu = Safe(LoadCpu);
            data.Memory = Safe(LoadMemory);
            data.Gpu = Safe(LoadGpu);
            data.Storage = Safe(LoadStorage);
            data.Network = Safe(LoadNetwork);
            return data;
        }

        private static List<SpecItem> Safe(Func<List<SpecItem>> loader)
        {
            List<SpecItem> result = null;
            try { result = loader(); }
            catch (Exception) { }
            if (result == null || result.Count == 0)
            {
                result = new List<SpecItem>();
                result.Add(new SpecItem("Not available"));
            }
            return result;
        }

        private static object Prop(ManagementBaseObject wmiObject, string name)
        {
            try { return wmiObject[name]; }
            catch (Exception) { return null; }
        }

        private static string Str(object value)
        {
            return value == null ? "-" : value.ToString().Trim();
        }

        private static double Num(object value)
        {
            if (value == null) return 0;
            try { return Convert.ToDouble(value, Fmt.Inv); }
            catch (Exception) { return 0; }
        }

        private static string CacheText(double kb)
        {
            if (kb <= 0) return null;
            double mb = kb / 1024.0;
            if (mb >= 1) return mb.ToString("0.#", Fmt.Inv) + " MB";
            return kb.ToString("0", Fmt.Inv) + " KB";
        }

        private static List<SpecItem> LoadCpu()
        {
            List<SpecItem> list = new List<SpecItem>();
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Processor"))
            {
                foreach (ManagementObject wmiObject in searcher.Get())
                {
                    SpecItem item = new SpecItem(Str(Prop(wmiObject, "Name")));
                    item.Add("Cores", Str(Prop(wmiObject, "NumberOfCores")));
                    item.Add("Threads", Str(Prop(wmiObject, "NumberOfLogicalProcessors")));
                    double mhz = Num(Prop(wmiObject, "MaxClockSpeed"));
                    if (mhz > 0) item.Add("Clock Speed", (mhz / 1000.0).ToString("0.0#", Fmt.Inv) + " GHz");
                    string l2CacheText = CacheText(Num(Prop(wmiObject, "L2CacheSize")));
                    if (l2CacheText != null) item.Add("L2 Cache", l2CacheText);
                    string l3CacheText = CacheText(Num(Prop(wmiObject, "L3CacheSize")));
                    if (l3CacheText != null) item.Add("L3 Cache", l3CacheText);
                    list.Add(item);
                }
            }
            return list;
        }

        private static string MemType(int code)
        {
            switch (code)
            {
                case 20: return "DDR";
                case 21: return "DDR2";
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 27: return "LPDDR";
                case 28: return "LPDDR2";
                case 29: return "LPDDR3";
                case 30: return "LPDDR4";
                case 34: return "DDR5";
                case 35: return "LPDDR5";
                default: return null;
            }
        }

        private static List<SpecItem> LoadMemory()
        {
            List<SpecItem> list = new List<SpecItem>();
            double total = 0;
            int count = 0;
            double speed = 0;
            int typeCode = 0;
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT * FROM Win32_PhysicalMemory"))
            {
                foreach (ManagementObject wmiObject in searcher.Get())
                {
                    total += Num(Prop(wmiObject, "Capacity"));
                    count++;
                    double moduleSpeed = Num(Prop(wmiObject, "ConfiguredClockSpeed"));
                    if (moduleSpeed <= 0) moduleSpeed = Num(Prop(wmiObject, "Speed"));
                    if (moduleSpeed > speed) speed = moduleSpeed;
                    int moduleTypeCode = (int)Num(Prop(wmiObject, "SMBIOSMemoryType"));
                    if (moduleTypeCode > 0) typeCode = moduleTypeCode;
                }
            }
            if (count == 0) return list;

            string type = MemType(typeCode);
            SpecItem item = new SpecItem(Fmt.Bytes(total) + (type == null ? "" : " " + type));
            item.Add("Type", type ?? "Unknown");
            if (speed > 0) item.Add("Speed", speed.ToString("0", Fmt.Inv) + " MHz");
            item.Add("Capacity", Fmt.Bytes(total));
            item.Add("Modules", count.ToString(Fmt.Inv));
            list.Add(item);
            return list;
        }

        // The registry holds the real VRAM size (WMI AdapterRAM is limited to 4 GB)
        private static double RegistryVram(string adapterName)
        {
            try
            {
                using (RegistryKey classKey = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11cd-bfc1-08002be10318}"))
                {
                    if (classKey == null) return 0;
                    foreach (string subKeyName in classKey.GetSubKeyNames())
                    {
                        int dummy;
                        if (!int.TryParse(subKeyName, out dummy)) continue;
                        using (RegistryKey adapterKey = classKey.OpenSubKey(subKeyName))
                        {
                            if (adapterKey == null) continue;
                            object driverDescription = adapterKey.GetValue("DriverDesc");
                            if (driverDescription == null) continue;
                            if (!string.Equals(driverDescription.ToString(), adapterName, StringComparison.OrdinalIgnoreCase)) continue;
                            object memorySize = adapterKey.GetValue("HardwareInformation.qwMemorySize");
                            if (memorySize is long) return (long)memorySize;
                            byte[] bytes = memorySize as byte[];
                            if (bytes != null && bytes.Length >= 8) return BitConverter.ToInt64(bytes, 0);
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return 0;
        }

        private static List<SpecItem> LoadGpu()
        {
            List<SpecItem> list = new List<SpecItem>();
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT * FROM Win32_VideoController"))
            {
                foreach (ManagementObject wmiObject in searcher.Get())
                {
                    string name = Str(Prop(wmiObject, "Name"));
                    if (name.IndexOf("Microsoft Basic", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (name.IndexOf("Remote", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (list.Count >= 3) break;

                    SpecItem item = new SpecItem(name);
                    double vram = RegistryVram(name);
                    if (vram > 0)
                    {
                        item.Add("VRAM", Fmt.Bytes(vram));
                    }
                    else
                    {
                        double reported = Num(Prop(wmiObject, "AdapterRAM"));
                        if (reported > 0) item.Add("VRAM (approx.)", Fmt.Bytes(reported));
                    }
                    item.Add("Driver", Str(Prop(wmiObject, "DriverVersion")));
                    list.Add(item);
                }
            }
            return list;
        }

        private static string BusName(int code)
        {
            switch (code)
            {
                case 17: return "NVMe";
                case 11: return "SATA";
                case 3: return "ATA";
                case 7: return "USB";
                case 8: return "RAID";
                case 10: return "SAS";
                case 1: return "SCSI";
                default: return null;
            }
        }

        private static List<SpecItem> LoadStorage()
        {
            List<SpecItem> list = new List<SpecItem>();

            // Preferred source (Windows 8 and newer): knows SSD / HDD and NVMe / SATA
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                scope.Connect();
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope,
                    new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk")))
                {
                    foreach (ManagementObject wmiObject in searcher.Get())
                    {
                        if (list.Count >= 4) break;
                        SpecItem item = new SpecItem(Str(Prop(wmiObject, "FriendlyName")));
                        double size = Num(Prop(wmiObject, "Size"));
                        if (size > 0) item.Add("Capacity", Fmt.Bytes(size));

                        int media = (int)Num(Prop(wmiObject, "MediaType"));
                        string mediaText = media == 4 ? "SSD" : (media == 3 ? "HDD" : null);
                        string bus = BusName((int)Num(Prop(wmiObject, "BusType")));
                        string type = mediaText;
                        if (bus != null) type = type == null ? bus : type + " (" + bus + ")";
                        if (type != null) item.Add("Type", type);
                        list.Add(item);
                    }
                }
            }
            catch (Exception)
            {
                list.Clear();
            }
            if (list.Count > 0) return list;

            // Fallback
            using (ManagementObjectSearcher fallbackSearcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive"))
            {
                foreach (ManagementObject wmiObject in fallbackSearcher.Get())
                {
                    if (list.Count >= 4) break;
                    SpecItem item = new SpecItem(Str(Prop(wmiObject, "Model")));
                    double size = Num(Prop(wmiObject, "Size"));
                    if (size > 0) item.Add("Capacity", Fmt.Bytes(size));
                    item.Add("Interface", Str(Prop(wmiObject, "InterfaceType")));
                    list.Add(item);
                }
            }
            return list;
        }

        private static List<SpecItem> LoadNetwork()
        {
            List<SpecItem> withGateway = new List<SpecItem>();
            List<SpecItem> others = new List<SpecItem>();

            foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if (networkInterface.OperationalStatus != OperationalStatus.Up) continue;
                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    IPInterfaceProperties ipProperties = networkInterface.GetIPProperties();
                    string ipAddress = null;
                    foreach (UnicastIPAddressInformation unicastAddress in ipProperties.UnicastAddresses)
                    {
                        if (unicastAddress.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            ipAddress = unicastAddress.Address.ToString();
                            break;
                        }
                    }
                    if (ipAddress == null) continue;

                    string connectionType;
                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) connectionType = "Wi-Fi";
                    else if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                             networkInterface.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet) connectionType = "Ethernet";
                    else connectionType = networkInterface.NetworkInterfaceType.ToString();

                    SpecItem item = new SpecItem(networkInterface.Description);
                    item.Add("Connection", connectionType);
                    item.Add("Speed", Fmt.LinkSpeed(networkInterface.Speed));
                    item.Add("IPv4", ipAddress);

                    if (ipProperties.GatewayAddresses.Count > 0) withGateway.Add(item);
                    else others.Add(item);
                }
                catch (Exception)
                {
                }
            }

            List<SpecItem> result = new List<SpecItem>();
            result.AddRange(withGateway);
            result.AddRange(others);
            if (result.Count > 2) result = result.GetRange(0, 2);
            return result;
        }
    }
}
