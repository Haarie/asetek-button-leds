using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AsetekButtonLeds.Transport
{
    /// <summary>Minimal Windows HID access (SetupAPI + hid.dll), opened shared so RaceHub keeps working.</summary>
    public sealed class HidDevice : IDisposable
    {
        public string Path { get; }
        public int OutputReportLength { get; private set; }
        public int FeatureReportLength { get; private set; }
        SafeFileHandle _handle;

        HidDevice(string path) { Path = path; }

        public static List<string> Enumerate(string vidHex, string pidHex, string interfaceHint)
        {
            var result = new List<string>();
            HidD_GetHidGuid(out var hidGuid);
            IntPtr set = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (set == INVALID_HANDLE_VALUE) return result;
            try
            {
                var ifData = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref ifData); i++)
                {
                    SetupDiGetDeviceInterfaceDetail(set, ref ifData, IntPtr.Zero, 0, out int size, IntPtr.Zero);
                    IntPtr detail = Marshal.AllocHGlobal(size);
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref ifData, detail, size, out _, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(detail + 4);
                        string p = path.ToLowerInvariant();
                        if (!string.IsNullOrEmpty(vidHex) && !p.Contains("vid_" + vidHex.ToLowerInvariant())) continue;
                        if (!string.IsNullOrEmpty(pidHex) && !p.Contains("pid_" + pidHex.ToLowerInvariant())) continue;
                        if (!string.IsNullOrEmpty(interfaceHint) && !p.Contains(interfaceHint.ToLowerInvariant())) continue;
                        result.Add(path);
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return result;
        }

        public static HidDevice Open(string path)
        {
            var dev = new HidDevice(path);
            dev._handle = CreateFile(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                                     IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (dev._handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot open HID device " + path);

            if (HidD_GetPreparsedData(dev._handle, out IntPtr pre))
            {
                try
                {
                    if (HidP_GetCaps(pre, out var caps) == HIDP_STATUS_SUCCESS)
                    {
                        dev.OutputReportLength = caps.OutputReportByteLength;
                        dev.FeatureReportLength = caps.FeatureReportByteLength;
                    }
                }
                finally { HidD_FreePreparsedData(pre); }
            }
            return dev;
        }

        /// <summary>Writes an output report. buffer[0] is the report ID; length is padded to the device's report size.</summary>
        public void WriteOutputReport(byte[] buffer)
        {
            var report = Pad(buffer, OutputReportLength);
            if (!WriteFile(_handle, report, report.Length, out _, IntPtr.Zero))
                throw new IOException("HID write failed", Marshal.GetLastWin32Error());
        }

        public void SetFeatureReport(byte[] buffer)
        {
            var report = Pad(buffer, FeatureReportLength);
            if (!HidD_SetFeature(_handle, report, report.Length))
                throw new IOException("HID SetFeature failed", Marshal.GetLastWin32Error());
        }

        static byte[] Pad(byte[] buffer, int length)
        {
            if (length <= 0 || buffer.Length >= length) return buffer;
            var r = new byte[length];
            Buffer.BlockCopy(buffer, 0, r, 0, buffer.Length);
            return r;
        }

        public void Dispose() => _handle?.Dispose();

        // ---- interop ----
        const int DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10;
        const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;
        const int HIDP_STATUS_SUCCESS = 0x00110000;
        static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                          NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                          NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, out HIDP_CAPS caps);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int len);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, uint idx, ref SP_DEVICE_INTERFACE_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int required, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, byte[] buf, int len, out int written, IntPtr overlapped);
    }
}
