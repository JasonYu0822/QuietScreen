using System;
using System.Threading;

namespace QuietScreen
{
    internal static class MutexNames
    {
        internal const string Engine =
            QuietScreenRuntime.EngineMutexName;
        internal const string Settings =
            QuietScreenRuntime.SettingsMutexName;
        internal const string Presentation =
            QuietScreenRuntime.PresentationMutexName;
    }

    internal sealed class NamedMutexGuard : IDisposable
    {
        private Mutex _mutex;
        private bool _acquired;

        private NamedMutexGuard(Mutex mutex, bool acquired)
        {
            _mutex = mutex;
            _acquired = acquired;
        }

        internal bool Acquired
        {
            get { return _acquired; }
        }

        internal static NamedMutexGuard TryAcquire(string name)
        {
            Mutex mutex = null;

            try
            {
                mutex = new Mutex(false, name);
                bool acquired;

                try
                {
                    acquired = mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }

                if (!acquired)
                {
                    mutex.Dispose();
                    return new NamedMutexGuard(null, false);
                }

                return new NamedMutexGuard(mutex, true);
            }
            catch
            {
                if (mutex != null)
                {
                    try
                    {
                        mutex.Dispose();
                    }
                    catch
                    {
                    }
                }

                return new NamedMutexGuard(null, false);
            }
        }

        public void Dispose()
        {
            if (_mutex == null)
            {
                return;
            }

            if (_acquired)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch
                {
                }
            }

            try
            {
                _mutex.Dispose();
            }
            catch
            {
            }

            _mutex = null;
            _acquired = false;
        }
    }

    internal static class ProcessMutex
    {
        internal static bool IsPresent(string name)
        {
            try
            {
                using (Mutex mutex = Mutex.OpenExisting(name))
                {
                    return true;
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
