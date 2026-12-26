using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace StorageList
{
    public delegate bool FindOn<T>(T fileGroup);
    public delegate int SortOn<T>(T fileGroup1, T fileGroup2);

    public static class FastArraySort
    {
        public static void SortWithFilter<T>(T[] arrToSort, FindOn<T> find, SortOn<T> sort, out T[] outArray)
        {
            List<T> outList = new List<T>();
            foreach (T fm in arrToSort)
            {
                if (find(fm))
                    outList.Add(fm);
            }

            outArray = outList.ToArray();

            SortArray(0, outArray.Length, outArray, new T[outArray.Length], sort, 0, 2);
        }

        public static T[] SortArray<T>(T[] arrToSort, SortOn<T> sortFunction, int parallelDepth = 2)
        {
            T[] sorted = new T[arrToSort.Length];
            arrToSort.CopyTo(sorted, 0);
            SortArray(0, sorted.Length, sorted, new T[sorted.Length], sortFunction, 0, parallelDepth);
            return sorted;
        }


        public static List<T> SortList<T>(List<T> arrToSort, SortOn<T> sortFunction, int parallelDepth = 2)
        {
            T[] sorted = new T[arrToSort.Count];
            arrToSort.CopyTo(sorted, 0);
            SortArray(0, sorted.Length, sorted, new T[sorted.Length], sortFunction, 0, parallelDepth);
            return sorted.ToList();
        }


        private static void SortArray<T>(int intBase, int intTop, T[] arrToSort, T[] scratch, SortOn<T> sortFunction, int depth, int parallelDepth)
        {
            int sortSize = intTop - intBase;
            if (sortSize <= 1) return;

            // if just 2 tests 
            if (sortSize == 2)
            {
                // compare the 2 files
                T t0 = arrToSort[intBase];
                T t1 = arrToSort[intBase + 1];
                if (sortFunction(t0, t1) < 1)
                {
                    return;
                }
                // swap them
                arrToSort[intBase] = t1;
                arrToSort[intBase + 1] = t0;
                return;
            }

            int intMiddle = intBase + sortSize / 2;

            // Starting two dedicated threads costs more than sorting a small
            // range inline, especially for sparse Find Fixes indexes.
            if (depth < parallelDepth && sortSize >= 8192)
            {
                SortParallel(intBase, intMiddle, intTop, arrToSort, scratch, sortFunction, depth + 1, parallelDepth);
            }
            else
            {
                SortArray(intBase, intMiddle, arrToSort, scratch, sortFunction, depth + 1, parallelDepth);
                SortArray(intMiddle, intTop, arrToSort, scratch, sortFunction, depth + 1, parallelDepth);
            }

            // Parallel branches use disjoint ranges. Only the left half can be overwritten
            // before it is read, and any unconsumed right tail is already in place.
            Array.Copy(arrToSort, intBase, scratch, intBase, intMiddle - intBase);
            int left = intBase;
            int right = intMiddle;
            int dest = intBase;
            while (left < intMiddle && right < intTop)
            {
                if (sortFunction(scratch[left], arrToSort[right]) <= 0)
                    arrToSort[dest++] = scratch[left++];
                else
                    arrToSort[dest++] = arrToSort[right++];
            }

            if (left < intMiddle)
                Array.Copy(scratch, left, arrToSort, dest, intMiddle - left);
        }

        private static void SortParallel<T>(int start, int middle, int end, T[] items, T[] scratch, SortOn<T> sort, int depth, int parallelDepth)
        {
            Thread t0 = new Thread(() => SortArray(start, middle, items, scratch, sort, depth, parallelDepth));
            Thread t1 = new Thread(() => SortArray(middle, end, items, scratch, sort, depth, parallelDepth));
            t0.Start();
            t1.Start();
            t0.Join();
            t1.Join();
        }
    }
}