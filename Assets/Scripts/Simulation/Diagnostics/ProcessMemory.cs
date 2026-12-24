using System;
using System.Runtime.InteropServices;

namespace EmberCrpg.Simulation.Diagnostics
{
    /// <summary>
    /// What this process really holds, local models included. Mono answers 0 for Process.WorkingSet64, so
    /// Windows is asked directly. Other systems report 0.
    /// </summary>
    public static class ProcessMemory
    {
        public static long MegaBytes()
        {
            try
            {
                var counters = new Counters { Size = (uint)Marshal.SizeOf<Counters>() };
                return GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.Size)
                    ? (long)((ulong)counters.WorkingSet >> 20) : 0;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                return 0;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Counters // PROCESS_MEMORY_COUNTERS
        {
            public uint Size;
            public uint PageFaults;
            public UIntPtr PeakWorkingSet;
            public UIntPtr WorkingSet;
            public UIntPtr PeakPagedPool;
            public UIntPtr PagedPool;
            public UIntPtr PeakNonPagedPool;
            public UIntPtr NonPagedPool;
            public UIntPtr Pagefile;
            public UIntPtr PeakPagefile;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessMemoryInfo(IntPtr process, ref Counters counters, uint size);
    }
}
