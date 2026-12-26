using System.Collections.Generic;
using System.Diagnostics;
using RomVaultCore.RvDB;

namespace RomVaultCore.FixFile.Utils
{
    public static partial class FixFileUtils
    {
        public static void CheckFilesUsedForFix(List<RvFile> lstFixRomTable, List<RvFile> fileProcessQueue, bool checkingAFile)
        {
            //Check to see if the files used for fix, can now be set to delete
            List<RvFile> parentCheckList = new List<RvFile>();
            // Keep the processing order, but avoid repeated linear searches for
            // large repairs with many distinct source files and archives.
            HashSet<RvFile> parents = null;
            HashSet<RvFile> queued = null;

            void AddOnce(List<RvFile> list, ref HashSet<RvFile> seen, RvFile file)
            {
                if (seen == null && list.Count >= 32 && lstFixRomTable.Count >= 32)
                    seen = new HashSet<RvFile>(list);
                if (seen != null ? seen.Add(file) : !list.Contains(file))
                    list.Add(file);
            }

            foreach (RvFile fixRom in lstFixRomTable)
            {
                //check NeededForFix files, and Rename files if checkRename==true
                if (fixRom.RepStatus != RepStatus.NeededForFix && (!checkingAFile || fixRom.RepStatus != RepStatus.Rename)) 
                    continue;

                //if this dir is locked in the tree, just set the fixRom back to InToSort or Unknown
                if (RvFile.treeType(fixRom) == RvTreeRow.TreeSelect.Locked)
                {
                    fixRom.RepStatus = fixRom.IsInToSort ? RepStatus.InToSort : RepStatus.Unknown;
                    continue;
                }

                // check to see if we are really finished with this file or if there are more files needed to be fixed from this file
                bool foundCanBeFixed = false;
                foreach (RvFile gFile in fixRom.FileGroup.Files)
                {
                    if (gFile.RepStatus == RepStatus.CanBeFixed)
                    {
                        foundCanBeFixed = true;
                        break;
                    }
                }
                if (foundCanBeFixed)
                    continue;

                // now set the fixRom to delete, as this fixRom has now been moved to its correct location.
                fixRom.RepStatus = RepStatus.Delete;
                ReportError.LogOut("Setting File Status to Delete:");
                ReportError.LogOut(fixRom);

                switch (fixRom.FileType)
                {
                    // if this is a real fixRom (not zipped) and it has just been set to delete status,
                    // then add it to fileProcessQueue to that it is next to be deleted.
                    case FileType.File:
                        if (fixRom.RepStatus == RepStatus.Delete)
                            AddOnce(fileProcessQueue, ref queued, fixRom);
                        break;
                    case FileType.FileZip:
                    case FileType.FileSevenZip:
                        // if this is a compressed fixRom and adds its parent to the parentCheckList to see if the parent can now be reprocessed
                        AddOnce(parentCheckList, ref parents, fixRom.Parent);
                        break;
                    default:
                        ReportError.SendAndShow("Unknown repair fixRom type recheck.");
                        break;
                }

            }


            foreach (RvFile checkFile in parentCheckList)
            {
                // Status changes already update these counts. Rescanning all siblings
                // after each extracted file makes large source archives quadratic.
                ReportStatus status = checkFile.DirStatus;
                if (status.Get(RepStatus.Delete) <= 0 || status.FixCheckHasNeededForFix() ||
                    status.Get(RepStatus.Rename) > 0)
                    continue;

                // else add the zip file to the reprocess queue to get cleaned up next
                Debug.WriteLine(checkFile.FullName + " adding to process list.");
                AddOnce(fileProcessQueue, ref queued, checkFile);
            }
        }
    }
}
