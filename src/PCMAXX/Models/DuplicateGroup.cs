using System;
using System.Collections.Generic;
using System.Linq;

namespace PCMAXX
{
    // İçeriği aynı olan dosyalar
    public sealed class DuplicateGroup
    {
        public List<DuplicateFile> Files { get; private set; }
        public long Size;                // Tek bir kopyanın boyutu

        public string Name { get { return Files[0].Name; } }
        public long Wasted { get { return Size * (Files.Count - 1); } }
        public string Detail { get { return Lang.T("{0} kopya, her biri {1}", Files.Count, Format.Bytes(Size)); } }
        public string WastedText { get { return Format.Bytes(Wasted); } }

        public DuplicateGroup(long size, IEnumerable<DuplicateFile> files)
        {
            Size = size;
            // En eskisi başta durur: özgün dosya çoğunlukla odur.
            Files = files.OrderBy(f => f.Modified).ThenBy(f => f.Path.Length).ToList();
        }

        public void SelectCopies()
        {
            for (int i = 0; i < Files.Count; i++) Files[i].Selected = i > 0;
        }
    }

    public sealed class DuplicateFile : SelectableItem
    {
        public string Path { get; set; }
        public DateTime Modified;        // Tarama anındaki, UTC

        public string Name { get { return System.IO.Path.GetFileName(Path); } }
        public string Folder { get { return System.IO.Path.GetDirectoryName(Path); } }
        public string DateText { get { return Format.Date(Modified.ToLocalTime()); } }
    }
}
