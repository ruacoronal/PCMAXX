using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace PCMAXX
{
    // Büyük dosyalar ve Geri Dönüşüm Kutusu
    public partial class SystemTools
    {
        public const long LargeSize = 100L * 1024 * 1024;

        // Kullanıcı klasöründeki en büyük dosyalar. Programların veri klasörü ve buluttaki kopyalar atlanır.
        public virtual List<LargeFile> FindLargeFiles()
        {
            return FindLargeFiles(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), LargeSize);
        }

        public static List<LargeFile> FindLargeFiles(string root, long least)
        {
            const FileAttributes onlyInCloud = FileAttributes.Offline | (FileAttributes)0x440000;
            return FileTools.Files(root, d => !d.Name.StartsWith(".", StringComparison.Ordinal) && !d.Name.Equals("AppData", StringComparison.OrdinalIgnoreCase))
                .Where(f => (f.Attributes & (onlyInCloud | FileAttributes.System)) == 0 && f.Length >= least)
                .OrderByDescending(f => f.Length).Take(60)
                .Select(f => new LargeFile
                {
                    Path = f.FullName,
                    Size = f.Length,
                    Detail = f.DirectoryName + "  ·  " + Format.Date(f.LastWriteTime)
                }).ToList();
        }

        // Kalıcı silmez. Kutuya sığmayacak kadar büyükse Windows ayrıca sorar.
        public virtual void Recycle(string path)
        {
            const ushort allowUndo = 0x40, noConfirmation = 0x10, silent = 0x4, warnIfPermanent = 0x4000;
            NativeMethods.FileOperation operation = new NativeMethods.FileOperation
            {
                Function = 3,    // FO_DELETE
                From = path + "\0\0",
                Flags = allowUndo | noConfirmation | silent | warnIfPermanent
            };
            int error = NativeMethods.SHFileOperation(ref operation);
            if (error != 0 || operation.Aborted || File.Exists(path) || Directory.Exists(path)) throw new UserException(Lang.T("Dosya taşınamadı. Başka bir program kullanıyor olabilir."));
        }
    }
}
