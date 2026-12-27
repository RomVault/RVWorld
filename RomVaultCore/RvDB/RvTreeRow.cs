/******************************************************
 *     ROMVault3 is written by Gordon J.              *
 *     Contact gordon@romvault.com                    *
 *     Copyright 2026                                 *
 ******************************************************/

using System.IO;
using System.Text;

namespace RomVaultCore.RvDB
{
    public class RvTreeRow
    {
        public enum TreeSelect
        {
            UnSelected,
            Selected,
            Locked
        }

        private long _filePointer = -1;
        private bool _pTreeExpanded;
        private TreeSelect _pChecked;

        public object UiObject;

        public RvTreeRow()
        {
            _pTreeExpanded = true;
            _pChecked = TreeSelect.Selected;
        }

        public RvTreeRow(BinaryReader br)
        {
            _filePointer = br.BaseStream.Position;
            _pTreeExpanded = br.ReadBoolean();
            _pChecked = (TreeSelect)br.ReadByte();
        }


        public bool TreeExpanded
        {
            get => _pTreeExpanded;
        }

        public void SetTreeExpanded(bool value, bool CoreActive)
        {
            if (_pTreeExpanded == value) return;
            _pTreeExpanded = value;

            if (!CoreActive)
            {
                CacheUpdate();
                DesktopCache.Active?.RecordExpansion(_filePointer, value);
            }
        }

        public TreeSelect Checked
        {
            get => _pChecked;
        }

        public void SetChecked(TreeSelect value, bool CoreActive)
        {
            if (_pChecked == value) return;
            _pChecked = value;
            if (!CoreActive)
            CacheUpdate();
        }

        public void Write(BinaryWriter bw)
        {
            // The live tree must retain its old offsets until publication.
            bool expanded = _pTreeExpanded;
            if (bw is DesktopCache.PageWriter writer)
            {
                if (writer.Pages != null && writer.Pages.Expansion.TryGetValue(_filePointer, out bool current))
                    expanded = current;
            }
            else _filePointer = bw.BaseStream.Position;
            bw.Write(expanded);
            bw.Write((byte)_pChecked);
        }


        private static FileStream fsl;
        private static BinaryWriter bwl;

        public static void OpenStream()
        {
            if (!RVIO.File.Exists(Settings.rvSettings.CacheFile))
            {
                fsl = null;
                bwl = null;
                return;
            }
            DesktopCache.Active?.CheckSnapshot();
            fsl = new FileStream(Settings.rvSettings.CacheFile, FileMode.Open, FileAccess.Write, FileShare.Read);
            bwl = new BinaryWriter(fsl, Encoding.UTF8, true);
        }

        public static void CloseStream()
        {
            bwl?.Flush();
            bwl?.Close();
            bwl?.Dispose();
            fsl?.Close();
            fsl?.Dispose();
            if (fsl != null) DesktopCache.Active?.AcceptTreeEdits();
            bwl = null;
            fsl = null;
        }

        private void CacheUpdate()
        {
            if (_filePointer < 0)
                return;


            if (fsl != null && bwl != null)
            {
                fsl.Position = _filePointer;
                bwl.Write(_pTreeExpanded);
                bwl.Write((byte)_pChecked);
                return;
            }

            DesktopCache.Active?.CheckSnapshot();
            using (FileStream fs = new FileStream(Settings.rvSettings.CacheFile, FileMode.Open, FileAccess.Write, FileShare.Read))
            {
                using (BinaryWriter bw = new BinaryWriter(fs, Encoding.UTF8, true))
                {
                    fs.Position = _filePointer;
                    bw.Write(_pTreeExpanded);
                    bw.Write((byte)_pChecked);

                    bw.Flush();
                    bw.Close();
                }

                fs.Close();
            }
            DesktopCache.Active?.AcceptTreeEdits();
        }
    }
}