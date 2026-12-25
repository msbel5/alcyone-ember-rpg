using System;
using System.Runtime.InteropServices;
using EmberCrpg.Domain.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Forge
{
    /// <summary>
    /// Asks Windows how much of the graphics card this game may use right now, and how much it uses. The answer changes while
    /// other programs come and go. Where the system does not tell, the answer is unknown and no guess.
    /// </summary>
    public static class GraphicsMemory
    {
        private static readonly object Gate = new object();
        private static IntPtr _adapter;
        private static long _card;
        private static bool _asked;

        public static VideoMemory Read()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            lock (Gate)
            {
                try
                {
                    if (!_asked)
                    {
                        _asked = true;
                        Open();
                    }
                    if (_adapter == IntPtr.Zero) return default;
                    var info = new MemoryInfo();
                    return Method<QueryVideoMemoryInfo>(_adapter, 14)(_adapter, 0u, 0, ref info) < 0 ? default
                        : new VideoMemory(_card, (long)(info.Budget >> 20), (long)(info.CurrentUsage >> 20), Unclaimed());
                }
                catch (Exception problem) // no DXGI on this system: then nobody knows
                {
                    Debug.Log("[Forge] the memory of the graphics card cannot be read: " + problem.GetType().Name);
                    _adapter = IntPtr.Zero;
                    return default;
                }
            }
#else
            return default;
#endif
        }

        // The card the game is drawn on. Without a window (a test, a build) it is the largest one.
        private static void Open()
        {
            var factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
            var adapterId = new Guid("645967a4-1392-4310-a798-8053ce3e93fd"); // IDXGIAdapter3
            if (CreateDXGIFactory1(ref factoryId, out var factory) < 0) return;
            int wanted = SystemInfo.graphicsDeviceID;
            for (uint i = 0; Method<EnumAdapters>(factory, 7)(factory, i, out var adapter) >= 0; i++)
            {
                var about = new AdapterDescription();
                bool better = Method<GetDescription>(adapter, 8)(adapter, ref about) >= 0
                    && ((int)about.DeviceId == wanted || _adapter == IntPtr.Zero && (long)about.DedicatedVideoMemory >> 20 > _card);
                if (better && Method<QueryInterface>(adapter, 0)(adapter, ref adapterId, out var newer) >= 0)
                {
                    _adapter = newer; // kept for as long as the game runs
                    _card = (long)about.DedicatedVideoMemory >> 20;
                }
                Marshal.Release(adapter);
                if ((int)about.DeviceId == wanted && _adapter != IntPtr.Zero) break;
            }
            Marshal.Release(factory);
        }

        // The driver of the only cards the painter works on knows what is really left. Windows promises its budget first and
        // finds out later that another program holds the room.
        private static long Unclaimed()
        {
            if (_driver == 0) _driver = OpenTheDriver() ? 1 : -1;
            if (_driver < 0) return long.MaxValue;
            return nvmlDeviceGetMemoryInfo(_device, out var card) == 0 ? (long)(card.Free >> 20) : long.MaxValue;
        }

        private static int _driver;
        private static IntPtr _device;

        private static bool OpenTheDriver()
        {
            try { return nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0u, out _device) == 0; }
            catch (Exception) { return false; } // another maker's card
        }

        [DllImport("nvml.dll", ExactSpelling = true)]
        private static extern int nvmlInit_v2();
        [DllImport("nvml.dll", ExactSpelling = true)]
        private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll", ExactSpelling = true)]
        private static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out CardMemory memory);

        [StructLayout(LayoutKind.Sequential)]
        private struct CardMemory
        {
            public ulong Total, Free, Used;
        }

        private static T Method<T>(IntPtr on, int slot) where T : Delegate
            => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(on), slot * IntPtr.Size));

        [DllImport("dxgi.dll", ExactSpelling = true)]
        private static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryInterface(IntPtr self, ref Guid id, out IntPtr found);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumAdapters(IntPtr self, uint index, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDescription(IntPtr self, ref AdapterDescription about);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryVideoMemoryInfo(IntPtr self, uint node, int group, ref MemoryInfo info);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDescription
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Name;
            public uint VendorId, DeviceId, SubSystem, Revision;
            public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public long Luid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryInfo
        {
            public ulong Budget, CurrentUsage, AvailableForReservation, CurrentReservation;
        }
    }
}
