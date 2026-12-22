using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace PCMAXX
{
    // Yinelenen dosyalar
    public partial class SystemTools
    {
        public const long DuplicateSize = 1024 * 1024;

        public virtual List<DuplicateGroup> FindDuplicates(Action<string> progress, CancellationToken cancel)
        {
            return DuplicateFinder.Find(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), DuplicateSize, progress, cancel);
        }

        public virtual List<DriveSpace> ReadDrives()
        {
            return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => new DriveSpace
            {
                Name = d.Name,
                Used = d.TotalSize - d.TotalFreeSpace,
                IsSystem = Environment.SystemDirectory.StartsWith(d.Name, StringComparison.OrdinalIgnoreCase)
            }).ToList();
        }

        public virtual DiskAnalyzer CreateAnalyzer() { return new DiskAnalyzer(); }

        // Seçilen kopyaları Geri Dönüşüm Kutusu'na taşır, taşınan boyutu döndürür.
        public long RecycleCopies(DuplicateGroup group)
        {
            DuplicateFinder.Check(group);
            List<DuplicateFile> chosen = group.Files.Where(f => f.Selected).ToList();
            foreach (DuplicateFile file in chosen) Recycle(file.Path);
            return group.Size * chosen.Count;
        }
    }
}
