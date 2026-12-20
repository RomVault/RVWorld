namespace RomVaultCore.FixFile
{
    public static class Report

    {
        private static ThreadWorker _thWrk;
        internal static bool Changed { get; set; }
        internal static bool HasErrors { get; private set; }

        public static bool Set(ThreadWorker thWrk)
        {
            Changed = false;
            HasErrors = false;
            _thWrk = thWrk;
            return _thWrk != null;
        }

        public static void ReportProgress(object prog)
        {
            if (prog is bgwShowFix)
                Changed = true;
            if (prog is bgwShowError || prog is bgwShowFixError || prog is bgwTextError)
                HasErrors = true;
            _thWrk?.Report(prog);
        }

        public static bool CancellationPending()
        {
            return _thWrk.CancellationPending;
        }

    }
}
