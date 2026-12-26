using System;
using System.Runtime.CompilerServices;

namespace SortMethods
{
    /*
     * (trrnt)Zips are case sensitive, but have a strange sort order.
     * They are sorted first case insensitive (for A to Z only), 
     * then if that matches they are sorted case sensitive.
     * 
     * SevenZip files are sorted case sensitive by extension, then name, then path.
     * 
     * 
     * When sorting FileStore objects they should be stored as follows:
     * 
     * Dirs:
     * Sorted by DirectoryNameCompareCase (case sensitive)  (For merging case insensitive should be used.)
     * 
     * Zip:
     * Sorted by TrrntZipStringCompareCase (case insensitive first, then case sensitive)
     * 
     * SevenZip:
     * Sorted by Trrnt7ZipStringCompare  (which is case sensistive)
     * 
     */


    public static class Sorters
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int StringCompare(string string1, string string2)
        {
            return Math.Sign(string.Compare(string1, string2, StringComparison.Ordinal));
        }


        public static int TrrntZipStringCompare(string string1, string string2)
        {
            int pos1 = 0;
            int pos2 = 0;

            for (; ; )
            {
                if (pos1 == string1.Length)
                    return pos2 == string2.Length ? 0 : -1;
                if (pos2 == string2.Length)
                    return 1;

                char byte1 = string1[pos1++];
                char byte2 = string2[pos2++];

                if (byte1 >= 65 && byte1 <= 90)
                    byte1 += (char)0x20;
                if (byte2 >= 65 && byte2 <= 90)
                    byte2 += (char)0x20;

                if (byte1 < byte2)
                    return -1;
                if (byte1 > byte2)
                    return 1;
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TrrntZipStringCompareCase(string string1, string string2)
        {
            int res = TrrntZipStringCompare(string1, string2);
            return res != 0 ? res : Math.Sign(string.Compare(string1, string2, StringComparison.Ordinal));
        }




        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int DirectoryNameCompare(string string1, string string2)
        {
            return Math.Sign(string.Compare(string1.ToLower(), string2.ToLower(), StringComparison.Ordinal));
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int DirectoryNameCompareCase(string string1, string string2)
        {
            int res = DirectoryNameCompare(string1, string2);
            return res != 0 ? res : Math.Sign(string.Compare(string1, string2, StringComparison.Ordinal));
        }


        public static int Trrnt7ZipStringCompare(string string1, string string2)
        {

            SplitFilename(string1, out int name1, out int end1, out int ext1);
            SplitFilename(string2, out int name2, out int end2, out int ext2);

            int res = ComparePart(string1, ext1, string1.Length - ext1, string2, ext2, string2.Length - ext2);
            if (res != 0)
                return res;

            res = ComparePart(string1, name1, end1 - name1, string2, name2, end2 - name2);
            if (res != 0)
                return res;

            return ComparePart(string1, 0, Math.Max(0, name1 - 1), string2, 0, Math.Max(0, name2 - 1));
        }

        private static int ComparePart(string left, int start1, int length1, string right, int start2, int length2)
        {
            int res = string.CompareOrdinal(left, start1, right, start2, Math.Min(length1, length2));
            return res != 0 ? Math.Sign(res) : length1.CompareTo(length2);
        }

        private static void SplitFilename(string filename, out int nameStart, out int nameEnd, out int extStart)
        {
            nameStart = filename.LastIndexOf('/') + 1;
            int dot = filename.LastIndexOf('.');
            nameEnd = dot >= nameStart ? dot : filename.Length;
            extStart = dot >= nameStart ? dot + 1 : filename.Length;
        }

        public delegate void ErrorOut(string message);

    }
}