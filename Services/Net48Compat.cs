using System.Diagnostics;
using System.Reflection;

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}

namespace WinPulse.Services
{
    internal static class Net48Compat
    {
        public static bool Contains(this string source, string value, StringComparison comparison)
            => source is not null && value is not null && source.IndexOf(value, comparison) >= 0;

        public static string[] SplitLines(this string source, bool removeEmpty = false)
            => source.Split(new[] { '\n' }, removeEmpty ? StringSplitOptions.RemoveEmptyEntries : StringSplitOptions.None);

        public static TValue? GetValueOrDefault<TKey, TValue>(this IDictionary<TKey, TValue> dict, TKey key)
            => dict.TryGetValue(key, out var val) ? val : default;

        public static string GetCurrentExecutablePath()
        {
            try
            {
                var mainMod = Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(mainMod)) return mainMod!;
            }
            catch { }
            return Assembly.GetEntryAssembly()?.Location ?? string.Empty;
        }

        public static Task WaitForExitCompatAsync(this Process process, CancellationToken ct = default)
        {
            if (process.HasExited) return Task.CompletedTask;

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            process.EnableRaisingEvents = true;
            process.Exited += (_, _) => tcs.TrySetResult(true);

            if (process.HasExited)
            {
                tcs.TrySetResult(true);
                return tcs.Task;
            }

            if (ct.CanBeCanceled)
            {
                var reg = ct.Register(() => tcs.TrySetCanceled(ct));
                tcs.Task.ContinueWith(_ => reg.Dispose(), TaskScheduler.Default);
            }

            return tcs.Task;
        }
    }
}
