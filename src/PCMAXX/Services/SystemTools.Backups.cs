using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX
{
    // Yedek klasöründeki sürücü yedekleri
    public partial class SystemTools
    {
        // En yenisi başta, programın almadığı klasörler sonda. Sürücü paketi içermeyenler gösterilmez.
        public virtual List<BackupSet> ReadBackups(string parent)
        {
            List<BackupSet> sets = new List<BackupSet>();
            if (!Directory.Exists(parent)) return sets;
            foreach (DirectoryInfo folder in new DirectoryInfo(parent).GetDirectories().Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0))
            {
                List<FileInfo> files = FileTools.Files(folder.FullName).ToList();
                int packages = files.Count(f => f.Extension.Equals(".inf", StringComparison.OrdinalIgnoreCase));
                if (packages > 0) sets.Add(new BackupSet { Path = folder.FullName, Name = folder.Name, Date = folder.CreationTime, Packages = packages, Size = files.Sum(f => f.Length), State = BackupMark.Read(folder.FullName) });
            }
            return sets.OrderBy(s => s.State == BackupState.Foreign).ThenByDescending(s => s.Date).ToList();
        }
    }
}
