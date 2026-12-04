using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("삼분할 격자")]
[assembly: AssemblyDescription("영상 구도 확인용 삼분할 격자")]
[assembly: AssemblyProduct("삼분할 격자")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ThirdsOverlay
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool firstInstance;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset,
                @"Local\ThirdsOverlay.Show.4DD0F1B2"))
            using (var instance = new Mutex(true, @"Local\ThirdsOverlay.Instance.4DD0F1B2", out firstInstance))
            {
                if (!firstInstance)
                {
                    signal.Set();
                    return;
                }

                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var toolbar = new Toolbar(Preferences.Load()))
                    {
                        RegisteredWaitHandle wait = null;
                        toolbar.Shown += delegate
                        {
                            wait = ThreadPool.RegisterWaitForSingleObject(signal, delegate
                            {
                                try { toolbar.BeginInvoke(new Action(toolbar.RestoreToolbar)); }
                                catch (InvalidOperationException) { }
                            }, null, Timeout.Infinite, false);
                        };

                        try { Application.Run(toolbar); }
                        finally
                        {
                            if (wait != null)
                                wait.Unregister(null);
                        }
                    }
                }
                finally { instance.ReleaseMutex(); }
            }
        }
    }
}
