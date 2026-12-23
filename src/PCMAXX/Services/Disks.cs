using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PCMAXX
{
    public interface IDisks
    {
        byte[] NvmeHealth(int disk);        // NVMe sağlık kaydı (512 bayt); disk NVMe değilse ya da vermiyorsa null
        long FreeSpace(string folder);
    }

    public sealed class WindowsDisks : IDisks
    {
        // NVMe standardındaki 02h kaydı. Yalnızca okuyan bu sorgu yönetici izni istemez.
        public byte[] NvmeHealth(int disk)
        {
            const uint queryProperty = 0x2D1400;
            const int header = 8, protocol = 40, log = 512;
            using (SafeFileHandle device = NativeMethods.CreateFile(@"\\.\PhysicalDrive" + disk, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (device.IsInvalid) return null;
                byte[] question = new byte[header + protocol + log], answer = new byte[question.Length];
                int[] values = { 50, 0, 3, 2, 2, 0, protocol, log };    // NVMe kaydı, standart sorgu, NVMe, kayıt sayfası, 02h, -, verinin yeri, uzunluğu
                for (int i = 0; i < values.Length; i++) BitConverter.GetBytes(values[i]).CopyTo(question, 4 * i);
                int length;
                if (!NativeMethods.DeviceIoControl(device, queryProperty, question, question.Length, answer, answer.Length, out length, IntPtr.Zero) || length < answer.Length) return null;
                byte[] result = new byte[log];
                Array.Copy(answer, header + protocol, result, 0, log);
                return result;
            }
        }

        public long FreeSpace(string folder) { return new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace; }
    }
}
