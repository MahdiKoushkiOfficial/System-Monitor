// =====================================================================
//  SystemSampler.cs - everything about reading live data:
//  native calls, data classes (snapshot / history) and the sampler
//  that reads CPU / RAM / disk / network / processes every second
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace SystemMonitor
{
    // =================================================================
    //  NATIVE CALLS (CPU times, RAM)
    // =================================================================
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct NativeFileTime
        {
            public uint Low;
            public uint High;
            public ulong ToUInt64()
            {
                return ((ulong)High << 32) | Low;
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class MemoryStatusEx
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MemoryStatusEx()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetSystemTimes(out NativeFileTime idle, out NativeFileTime kernel, out NativeFileTime user);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx lpBuffer);

        // ---- PDH (performance counters, language independent) ----
        public const uint PDH_FMT_DOUBLE = 0x00000200;

        [StructLayout(LayoutKind.Explicit, Size = 16)]
        public struct PdhFmtCounterValue
        {
            [FieldOffset(0)]
            public uint CStatus;
            [FieldOffset(8)]
            public double DoubleValue;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhOpenQuery(string dataSource, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhAddEnglishCounter(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        public static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll")]
        public static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out PdhFmtCounterValue value);

        [DllImport("pdh.dll")]
        public static extern uint PdhCloseQuery(IntPtr query);
    }

    // Disk active time + read/write speed (same data Task Manager uses)
    internal sealed class DiskCounters
    {
        private IntPtr query = IntPtr.Zero;
        private IntPtr idleCounter = IntPtr.Zero;
        private IntPtr readCounter = IntPtr.Zero;
        private IntPtr writeCounter = IntPtr.Zero;
        private bool isAvailable;

        public DiskCounters()
        {
            try
            {
                if (Native.PdhOpenQuery(null, IntPtr.Zero, out query) != 0) return;
                if (Native.PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\% Idle Time", IntPtr.Zero, out idleCounter) != 0) return;
                if (Native.PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\Disk Read Bytes/sec", IntPtr.Zero, out readCounter) != 0) return;
                if (Native.PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\Disk Write Bytes/sec", IntPtr.Zero, out writeCounter) != 0) return;
                Native.PdhCollectQueryData(query);
                isAvailable = true;
            }
            catch (Exception)
            {
                isAvailable = false;
            }
        }

        public void Read(out double active, out double readBps, out double writeBps)
        {
            active = 0;
            readBps = 0;
            writeBps = 0;
            if (!isAvailable) return;
            try
            {
                if (Native.PdhCollectQueryData(query) != 0) return;
                double counterValue;
                if (Get(idleCounter, out counterValue)) active = Math.Max(0.0, Math.Min(100.0, 100.0 - counterValue));
                if (Get(readCounter, out counterValue)) readBps = Math.Max(0.0, counterValue);
                if (Get(writeCounter, out counterValue)) writeBps = Math.Max(0.0, counterValue);
            }
            catch (Exception)
            {
            }
        }

        private static bool Get(IntPtr counter, out double value)
        {
            value = 0;
            uint type;
            Native.PdhFmtCounterValue formattedValue;
            if (Native.PdhGetFormattedCounterValue(counter, Native.PDH_FMT_DOUBLE, out type, out formattedValue) != 0) return false;
            if (formattedValue.CStatus != 0) return false;
            value = formattedValue.DoubleValue;
            return true;
        }

        public void Close()
        {
            try
            {
                if (query != IntPtr.Zero) Native.PdhCloseQuery(query);
            }
            catch (Exception)
            {
            }
            query = IntPtr.Zero;
            isAvailable = false;
        }
    }

    // =================================================================
    //  DATA: SNAPSHOT + HISTORY
    // =================================================================
    internal sealed class ProcInfo
    {
        public string Name;
        public double Cpu;
        public long Ram;
    }

    internal sealed class Snapshot
    {
        public double Cpu;
        public double RamPercent;
        public long RamUsed;
        public long RamTotal;
        public double DiskPercent;   // used space
        public double DiskActive;    // active time %
        public double DiskRead;      // bytes/s
        public double DiskWrite;     // bytes/s
        public long DiskUsed;
        public long DiskTotal;
        public double NetDown;
        public double NetUp;
        public List<ProcInfo> Processes; // null when not refreshed this second
    }

    internal sealed class History
    {
        public const int Max = 62;
        public readonly List<double> Cpu = new List<double>();
        public readonly List<double> Ram = new List<double>();
        public readonly List<double> DiskActive = new List<double>();
        public readonly List<double> DiskRead = new List<double>();
        public readonly List<double> DiskWrite = new List<double>();
        public readonly List<double> Down = new List<double>();
        public readonly List<double> Up = new List<double>();

        public void Add(Snapshot snapshot)
        {
            Push(Cpu, snapshot.Cpu);
            Push(Ram, snapshot.RamPercent);
            Push(DiskActive, snapshot.DiskActive);
            Push(DiskRead, snapshot.DiskRead);
            Push(DiskWrite, snapshot.DiskWrite);
            Push(Down, snapshot.NetDown);
            Push(Up, snapshot.NetUp);
        }

        private static void Push(List<double> list, double value)
        {
            list.Add(value);
            while (list.Count > Max) list.RemoveAt(0);
        }
    }

    // =================================================================
    //  SAMPLER: reads CPU / RAM / disk / network / processes every second
    // =================================================================
    internal sealed class SystemSampler
    {
        public event Action<Snapshot> Updated;

        private readonly Dispatcher dispatcher;
        private Thread thread;
        private volatile bool running;
        private int tick;
        private DiskCounters diskCounters;

        // cpu
        private bool hasPrevCpu;
        private ulong prevIdle, prevKernel, prevUser;

        // network
        private bool hasPrevNet;
        private long prevReceivedBytes, prevSentBytes;
        private readonly Stopwatch netWatch = Stopwatch.StartNew();

        // processes
        private readonly Dictionary<int, TimeSpan> prevProcCpu = new Dictionary<int, TimeSpan>();
        private readonly Stopwatch procWatch = Stopwatch.StartNew();

        public SystemSampler(Dispatcher dispatcher)
        {
            this.dispatcher = dispatcher;
        }

        public void Start()
        {
            running = true;
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Name = "SystemSampler";
            thread.Start();
        }

        public void Stop()
        {
            running = false;
        }

        private void Loop()
        {
            diskCounters = new DiskCounters();
            while (running)
            {
                Stopwatch stopwatch = Stopwatch.StartNew();
                Snapshot snapshot = null;
                try
                {
                    snapshot = Sample();
                }
                catch (Exception)
                {
                }

                Action<Snapshot> handler = Updated;
                if (snapshot != null && handler != null)
                {
                    Snapshot toSend = snapshot;
                    dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate { handler(toSend); }));
                }

                int wait = 1000 - (int)stopwatch.ElapsedMilliseconds;
                if (wait < 50) wait = 50;
                Thread.Sleep(wait);
            }
            diskCounters.Close();
        }

        private Snapshot Sample()
        {
            Snapshot snapshot = new Snapshot();
            snapshot.Cpu = SampleCpu();
            SampleMemory(snapshot);
            SampleDisk(snapshot);
            diskCounters.Read(out snapshot.DiskActive, out snapshot.DiskRead, out snapshot.DiskWrite);
            SampleNetwork(snapshot);
            if (tick % 2 == 0) snapshot.Processes = SampleProcesses();
            tick++;
            return snapshot;
        }

        private double SampleCpu()
        {
            double cpu = 0;
            Native.NativeFileTime idle, kernel, user;
            if (Native.GetSystemTimes(out idle, out kernel, out user))
            {
                ulong idleTime = idle.ToUInt64();
                ulong kernelTime = kernel.ToUInt64();
                ulong userTime = user.ToUInt64();
                if (hasPrevCpu)
                {
                    ulong idleDelta = idleTime - prevIdle;
                    ulong kernelDelta = kernelTime - prevKernel;
                    ulong userDelta = userTime - prevUser;
                    ulong total = kernelDelta + userDelta; // kernel time already includes idle time
                    if (total > 0) cpu = (double)(total - idleDelta) * 100.0 / (double)total;
                }
                prevIdle = idleTime;
                prevKernel = kernelTime;
                prevUser = userTime;
                hasPrevCpu = true;
            }
            return Math.Max(0, Math.Min(100, cpu));
        }

        private static void SampleMemory(Snapshot snapshot)
        {
            Native.MemoryStatusEx memoryStatus = new Native.MemoryStatusEx();
            if (Native.GlobalMemoryStatusEx(memoryStatus))
            {
                snapshot.RamTotal = (long)memoryStatus.ullTotalPhys;
                snapshot.RamUsed = snapshot.RamTotal - (long)memoryStatus.ullAvailPhys;
                snapshot.RamPercent = snapshot.RamTotal > 0 ? snapshot.RamUsed * 100.0 / snapshot.RamTotal : 0;
            }
        }

        private static void SampleDisk(Snapshot snapshot)
        {
            long total = 0;
            long free = 0;
            foreach (System.IO.DriveInfo drive in System.IO.DriveInfo.GetDrives())
            {
                try
                {
                    if (drive.DriveType == System.IO.DriveType.Fixed && drive.IsReady)
                    {
                        total += drive.TotalSize;
                        free += drive.TotalFreeSpace;
                    }
                }
                catch (Exception)
                {
                }
            }
            snapshot.DiskTotal = total;
            snapshot.DiskUsed = total - free;
            snapshot.DiskPercent = total > 0 ? (total - free) * 100.0 / total : 0;
        }

        private void SampleNetwork(Snapshot snapshot)
        {
            long receivedBytes = 0;
            long sentBytes = 0;
            try
            {
                foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    try
                    {
                        if (networkInterface.OperationalStatus != OperationalStatus.Up) continue;
                        if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                        IPv4InterfaceStatistics statistics = networkInterface.GetIPv4Statistics();
                        receivedBytes += statistics.BytesReceived;
                        sentBytes += statistics.BytesSent;
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }

            double elapsedSeconds = netWatch.Elapsed.TotalSeconds;
            netWatch.Restart();
            if (hasPrevNet && elapsedSeconds > 0)
            {
                snapshot.NetDown = Math.Max(0, receivedBytes - prevReceivedBytes) / elapsedSeconds;
                snapshot.NetUp = Math.Max(0, sentBytes - prevSentBytes) / elapsedSeconds;
            }
            prevReceivedBytes = receivedBytes;
            prevSentBytes = sentBytes;
            hasPrevNet = true;
        }

        private List<ProcInfo> SampleProcesses()
        {
            double elapsedSeconds = procWatch.Elapsed.TotalSeconds;
            procWatch.Restart();
            int cores = Math.Max(1, Environment.ProcessorCount);

            Dictionary<int, TimeSpan> nextPrevProcCpu = new Dictionary<int, TimeSpan>();
            Dictionary<string, ProcInfo> groupsByName = new Dictionary<string, ProcInfo>(StringComparer.OrdinalIgnoreCase);

            Process[] allProcesses = Process.GetProcesses();
            foreach (Process process in allProcesses)
            {
                try
                {
                    int processId = process.Id;
                    if (processId == 0) continue; // System Idle Process

                    string displayName = process.ProcessName;
                    if (displayName.Length > 0) displayName = char.ToUpperInvariant(displayName[0]) + displayName.Substring(1);
                    if (displayName.IndexOf(' ') < 0 && displayName != "System" && displayName != "Registry") displayName += ".exe";

                    long ram = 0;
                    try { ram = process.WorkingSet64; }
                    catch (Exception) { }

                    double cpu = 0;
                    try
                    {
                        TimeSpan totalCpuTime = process.TotalProcessorTime;
                        nextPrevProcCpu[processId] = totalCpuTime;
                        TimeSpan previousCpuTime;
                        if (elapsedSeconds > 0 && prevProcCpu.TryGetValue(processId, out previousCpuTime))
                        {
                            double deltaSeconds = (totalCpuTime - previousCpuTime).TotalSeconds;
                            if (deltaSeconds > 0) cpu = deltaSeconds / (elapsedSeconds * cores) * 100.0;
                        }
                    }
                    catch (Exception)
                    {
                        // access denied for protected processes: CPU stays 0
                    }

                    ProcInfo info;
                    if (!groupsByName.TryGetValue(displayName, out info))
                    {
                        info = new ProcInfo();
                        info.Name = displayName;
                        groupsByName[displayName] = info;
                    }
                    info.Ram += ram;
                    info.Cpu += cpu;
                }
                catch (Exception)
                {
                }
                finally
                {
                    process.Dispose();
                }
            }

            prevProcCpu.Clear();
            foreach (KeyValuePair<int, TimeSpan> pair in nextPrevProcCpu) prevProcCpu[pair.Key] = pair.Value;

            return groupsByName.Values.OrderByDescending(procInfo => procInfo.Ram).Take(10).ToList();
        }
    }
}
