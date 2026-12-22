using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace PCMAXX
{
    // Windows'un komut satırı araçlarını pencere açmadan çalıştırır.
    internal static class Shell
    {
        public static int Run(string program, string arguments, out string output)
        {
            ProcessStartInfo start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, program),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.GetEncoding(NativeMethods.GetOEMCP())
            };
            using (Process process = Process.Start(start))
            {
                output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                return process.ExitCode;
            }
        }
    }
}
