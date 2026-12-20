using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace QuietScreenSettings.Services
{
    internal sealed class SystemPowerService
    {
        private static readonly Guid VideoSubgroupGuid =
            new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        private static readonly Guid DisplayTimeoutGuid =
            new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");

        private const byte NoSystemBatteryFlag = 128;
        private const byte UnknownBatteryFlag = 255;

        [StructLayout(LayoutKind.Sequential)]
        private struct SystemPowerStatus
        {
            internal byte AcLineStatus;
            internal byte BatteryFlag;
            internal byte BatteryLifePercent;
            internal byte SystemStatusFlag;
            internal int BatteryLifeTime;
            internal int BatteryFullLifeTime;
        }

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(
            IntPtr userRootPowerKey,
            out IntPtr activePolicyGuid);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(
            IntPtr rootPowerKey,
            ref Guid schemeGuid,
            ref Guid subgroupGuid,
            ref Guid settingGuid,
            out uint valueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(
            IntPtr rootPowerKey,
            ref Guid schemeGuid,
            ref Guid subgroupGuid,
            ref Guid settingGuid,
            out uint valueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerWriteACValueIndex(
            IntPtr rootPowerKey,
            ref Guid schemeGuid,
            ref Guid subgroupGuid,
            ref Guid settingGuid,
            uint valueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerWriteDCValueIndex(
            IntPtr rootPowerKey,
            ref Guid schemeGuid,
            ref Guid subgroupGuid,
            ref Guid settingGuid,
            uint valueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerSetActiveScheme(
            IntPtr userRootPowerKey,
            ref Guid schemeGuid);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr handle);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemPowerStatus(
            out SystemPowerStatus status);

        internal bool IsBatteryPresent()
        {
            SystemPowerStatus status;
            if (!GetSystemPowerStatus(out status))
            {
                return false;
            }

            return status.BatteryFlag != NoSystemBatteryFlag &&
                status.BatteryFlag != UnknownBatteryFlag;
        }

        internal bool IsOnBattery()
        {
            SystemPowerStatus status;
            if (!GetSystemPowerStatus(out status))
            {
                return false;
            }

            return status.AcLineStatus == 0;
        }

        internal int GetDisplayTurnOffMinutes(bool onBattery)
        {
            Guid scheme = GetActiveScheme();
            Guid subgroup = VideoSubgroupGuid;
            Guid setting = DisplayTimeoutGuid;
            uint value;
            uint result = onBattery
                ? PowerReadDCValueIndex(
                    IntPtr.Zero,
                    ref scheme,
                    ref subgroup,
                    ref setting,
                    out value)
                : PowerReadACValueIndex(
                    IntPtr.Zero,
                    ref scheme,
                    ref subgroup,
                    ref setting,
                    out value);

            ThrowIfFailed(result, "读取 Windows 关闭屏幕时间失败");
            return (int)Math.Round(value / 60.0);
        }

        internal void SetDisplayTurnOffMinutes(
            bool onBattery,
            int minutes)
        {
            if (minutes < 0 || minutes > 24 * 60)
            {
                throw new ArgumentOutOfRangeException("minutes");
            }

            Guid scheme = GetActiveScheme();
            Guid subgroup = VideoSubgroupGuid;
            Guid setting = DisplayTimeoutGuid;
            uint seconds = (uint)minutes * 60u;
            uint result = onBattery
                ? PowerWriteDCValueIndex(
                    IntPtr.Zero,
                    ref scheme,
                    ref subgroup,
                    ref setting,
                    seconds)
                : PowerWriteACValueIndex(
                    IntPtr.Zero,
                    ref scheme,
                    ref subgroup,
                    ref setting,
                    seconds);

            ThrowIfFailed(result, "写入 Windows 关闭屏幕时间失败");

            uint activate = PowerSetActiveScheme(
                IntPtr.Zero,
                ref scheme);
            ThrowIfFailed(activate, "应用 Windows 电源计划失败");
        }

        private static Guid GetActiveScheme()
        {
            IntPtr pointer;
            uint result = PowerGetActiveScheme(
                IntPtr.Zero,
                out pointer);
            ThrowIfFailed(result, "读取 Windows 当前电源计划失败");

            if (pointer == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "Windows 未返回当前电源计划。");
            }

            try
            {
                return (Guid)Marshal.PtrToStructure(
                    pointer,
                    typeof(Guid));
            }
            finally
            {
                LocalFree(pointer);
            }
        }

        private static void ThrowIfFailed(uint result, string message)
        {
            if (result == 0)
            {
                return;
            }

            throw new Win32Exception(
                unchecked((int)result),
                message + "。");
        }
    }
}
