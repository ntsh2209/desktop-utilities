using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WavePair
{
    internal sealed class Endpoint
    {
        internal readonly string Id;
        internal readonly string Name;
        internal readonly bool IsDefault;

        internal Endpoint(string id, string name, bool isDefault)
        {
            Id = id;
            Name = name;
            IsDefault = isDefault;
        }

        public override string ToString()
        {
            return Name + (IsDefault ? "  (Windows default)" : "");
        }
    }

    internal static class WindowsAudio
    {
        internal const uint Silent = 2;
        internal const uint Loopback = 0x00020000;
        internal const uint ConvertPcm = 0x88000000;
        private static readonly Guid EnumeratorClass = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");

        internal static IDeviceEnumerator OpenEnumerator()
        {
            return (IDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(EnumeratorClass));
        }

        internal static List<Endpoint> GetOutputs()
        {
            var result = new List<Endpoint>();
            var enumerator = OpenEnumerator();
            IDeviceCollection devices = null;
            try
            {
                string defaultId = GetDefaultOutputId(enumerator);
                enumerator.EnumAudioEndpoints(0, 1, out devices);
                uint count;
                devices.GetCount(out count);
                for (uint index = 0; index < count; index++)
                {
                    IDevice device = null;
                    IPropertyStore store = null;
                    var value = new PropertyValue();
                    try
                    {
                        devices.Item(index, out device);
                        string id;
                        device.GetId(out id);
                        device.OpenPropertyStore(0, out store);
                        var key = new PropertyKey
                        {
                            Format = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
                            Id = 14
                        };
                        store.GetValue(ref key, out value);
                        string name = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null;
                        result.Add(new Endpoint(id, name ?? "Audio output " + (index + 1), id == defaultId));
                    }
                    finally
                    {
                        PropVariantClear(ref value);
                        Release(store);
                        Release(device);
                    }
                }
                result.Sort((left, right) =>
                    left.IsDefault == right.IsDefault
                        ? StringComparer.CurrentCultureIgnoreCase.Compare(left.Name, right.Name)
                        : left.IsDefault ? -1 : 1);
                return result;
            }
            finally
            {
                Release(devices);
                Release(enumerator);
            }
        }

        internal static string GetDefaultOutputId(IDeviceEnumerator enumerator)
        {
            IDevice device;
            int result = enumerator.GetDefaultAudioEndpoint(0, 1, out device);
            if (result == unchecked((int)0x80070490))
                return null;
            Marshal.ThrowExceptionForHR(result);
            try
            {
                string id;
                device.GetId(out id);
                return id;
            }
            finally { Release(device); }
        }

        internal static IAudioClient OpenClient(IDeviceEnumerator enumerator, string id)
        {
            IDevice device;
            enumerator.GetDevice(id, out device);
            try
            {
                Guid iid = typeof(IAudioClient).GUID;
                object client;
                device.Activate(ref iid, 23, IntPtr.Zero, out client);
                return (IAudioClient)client;
            }
            finally { Release(device); }
        }

        internal static T GetService<T>(IAudioClient client) where T : class
        {
            Guid iid = typeof(T).GUID;
            object service;
            client.GetService(ref iid, out service);
            return (T)service;
        }

        internal static void Release(object instance)
        {
            if (instance != null)
                Marshal.ReleaseComObject(instance);
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropertyValue value);

        [DllImport("avrt.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr AvSetMmThreadCharacteristics(string taskName, out uint taskIndex);

        [DllImport("avrt.dll")]
        internal static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);

        [DllImport("winmm.dll")]
        internal static extern uint timeBeginPeriod(uint milliseconds);

        [DllImport("winmm.dll")]
        internal static extern uint timeEndPeriod(uint milliseconds);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyKey
    {
        internal Guid Format;
        internal uint Id;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct PropertyValue
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal IntPtr Pointer;
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, uint stateMask, out IDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice
    {
        void Activate(ref Guid iid, uint context, IntPtr parameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore(uint access, out IPropertyStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropertyValue value);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioClient
    {
        void Initialize(int shareMode, uint flags, long bufferDuration, long period,
            IntPtr format, IntPtr sessionGuid);
        void GetBufferSize(out uint frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closestMatch);
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr handle);
        void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ICaptureClient
    {
        void GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong position, out ulong timestamp);
        void ReleaseBuffer(uint frames);
        void GetNextPacketSize(out uint frames);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IRenderClient
    {
        void GetBuffer(uint frames, out IntPtr data);
        void ReleaseBuffer(uint frames, uint flags);
    }
}
