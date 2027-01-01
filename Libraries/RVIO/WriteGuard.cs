using System;
using System.Threading;

namespace RVIO
{
    // Restrict checks to the current operation, including its parallel workers.
    public sealed class WriteGuard : IDisposable
    {
        private static readonly AsyncLocal<Action> Current = new AsyncLocal<Action>();
        private readonly Action previous;

        public WriteGuard(Action verify)
        {
            previous = Current.Value;
            Current.Value = previous + verify;
        }

        internal static void Verify() => Current.Value?.Invoke();

        public void Dispose() => Current.Value = previous;
    }
}
