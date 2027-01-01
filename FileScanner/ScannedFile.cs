using Compress.StructuredZip;
using SortMethods;
using System;
using System.Collections.Generic;

namespace FileScanner;

public class ScannedFile
{
    // common

    public string Name;
    public long FileModTimeStamp;
    public FileType FileType;
    public GotStatus GotStatus;

    // directory or archived directory 

    public ZipStructure ZipStruct;
    public string Comment;
    private List<ScannedFile> _scannedFiles;


    // file or archived file 
    public ulong? LocalHeaderOffset;

    public bool DeepScanned;
    public FileStatus StatusFlags;

    public int Index;

    public HeaderFileType HeaderFileType;
    public ulong? Size;
    public byte[] CRC;
    public byte[] SHA1;
    public byte[] MD5;
    public byte[] SHA256;

    public ulong? AltSize;
    public byte[] AltCRC;
    public byte[] AltSHA1;
    public byte[] AltMD5;
    public byte[] AltSHA256;

    public uint? CHDVersion;

    public bool SearchFound = false;

    public ScannedFile(FileType ft)
    {
        FileType = ft;
        if (IsDirectory)
            _scannedFiles = [];
    }

    public void Add(ScannedFile child)
    {
        _scannedFiles.Add(child);
    }
    public void AddRange(List<ScannedFile> list)
    {
        _scannedFiles.AddRange(list);
    }

    public int Count => _scannedFiles.Count;

    public ScannedFile this[int index] => _scannedFiles[index];

    public void FileStatusSet(FileStatus flag)
    {
        StatusFlags |= flag;
    }

    public bool IsDirectory => FileType == FileType.Dir || FileType == FileType.Zip || FileType == FileType.SevenZip;

    public void Sort()
    {
        if (FileType == FileType.Dir)
        {
            if (Count < 32)
            {
                _scannedFiles.Sort(CompareNameDir);
                return;
            }

            // Match DirectoryNameCompareCase, but lowercase each name only once.
            var names = new (ScannedFile File, string Key)[Count];
            for (int i = 0; i < names.Length; i++)
                names[i] = (this[i], this[i].Name.ToLower());

            Array.Sort(names, (a, b) =>
            {
                int result = string.CompareOrdinal(a.Key, b.Key);
                return result != 0 ? result : string.CompareOrdinal(a.File.Name, b.File.Name);
            });
            for (int i = 0; i < names.Length; i++)
                _scannedFiles[i] = names[i].File;
            return;
        }

        Comparison<ScannedFile> compare = FileType switch
        {
            FileType.SevenZip => CompareName7Zip,
            FileType.Zip => CompareNameTrrntZip,
            _ => throw new Exception("Unknown Archive Type in SortArchive")
        };

        // Torrent-ordered archives are already sorted. Equal names still need
        // the reverse input order produced by inserting before the first match.
        for (int i = 1; i < Count; i++)
        {
            if (compare(this[i - 1], this[i]) < 0)
                continue;

            var entries = new (ScannedFile File, int Position)[Count];
            for (int j = 0; j < entries.Length; j++)
                entries[j] = (this[j], j);

            Array.Sort(entries, (a, b) =>
            {
                int result = compare(a.File, b.File);
                return result != 0 ? result : b.Position.CompareTo(a.Position);
            });
            for (int j = 0; j < entries.Length; j++)
                _scannedFiles[j] = entries[j].File;
            break;
        }
    }

    private static int CompareNameDir(ScannedFile var1, ScannedFile var2)
    {
        return Sorters.DirectoryNameCompareCase(var1.Name, var2.Name);
    }
    private static int CompareNameTrrntZip(ScannedFile var1, ScannedFile var2)
    {
        return Sorters.TrrntZipStringCompareCase(var1.Name, var2.Name);
    }
    private static int CompareName7Zip(ScannedFile var1, ScannedFile var2)
    {
        return Sorters.Trrnt7ZipStringCompare(var1.Name, var2.Name);
    }

}