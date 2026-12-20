using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace QuietScreen.Rendering.Tests;

internal static class StaTestRunner
{
    public static T Run<T>(Func<T> action)
    {
        T result = default!;
        Exception? error = null;
        Thread thread = new(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }

        return result;
    }

    public static void Run(Action action)
    {
        Run(() =>
        {
            action();
            return true;
        });
    }
}
