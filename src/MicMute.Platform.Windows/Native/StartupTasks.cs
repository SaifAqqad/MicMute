using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Native;

/// <summary>
/// Windows.ApplicationModel.StartupTask through raw WinRT vtable calls, so NativeAOT needs no
/// projection assembly. Only works with package identity. Method slots follow the interfaces'
/// metadata order; 0–5 are IUnknown and IInspectable.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class StartupTasks
{
    private const string ClassName = "Windows.ApplicationModel.StartupTask";
    private static readonly Guid IID_IStartupTaskStatics = new("EE5B60BD-A148-41A7-B26E-E8B88A1E62F8");
    private static readonly Guid IID_IAsyncInfo = new("00000036-0000-0000-C000-000000000046");
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // IStartupTaskStatics: GetForCurrentPackageAsync, GetAsync
    private const int StaticsGetAsync = 7;

    // IStartupTask: RequestEnableAsync, Disable, get_State, get_TaskId
    private const int TaskRequestEnableAsync = 6;
    private const int TaskDisable = 7;
    private const int TaskGetState = 8;

    // IAsyncOperation<T>: put_Completed, get_Completed, GetResults
    private const int OperationGetResults = 8;

    // IAsyncInfo: get_Id, get_Status, get_ErrorCode
    private const int InfoGetStatus = 7;
    private const int InfoGetErrorCode = 8;

    private const int AsyncStarted = 0;
    private const int AsyncCompleted = 1;
    private const int AsyncError = 3;

    public static StartupTaskState GetState(string taskId) => WithTask(taskId, task =>
    {
        int state;
        Check(((delegate* unmanaged<nint, int*, int>)Slot(task, TaskGetState))(task, &state));
        return (StartupTaskState)state;
    });

    /// <summary>A packaged desktop app gets no consent prompt. The user's "disabled" in Task Manager stays.</summary>
    public static StartupTaskState RequestEnable(string taskId) => WithTask(taskId, task =>
    {
        nint operation;
        Check(((delegate* unmanaged<nint, nint*, int>)Slot(task, TaskRequestEnableAsync))(task, &operation));
        try
        {
            Await(operation);
            int state;
            Check(((delegate* unmanaged<nint, int*, int>)Slot(operation, OperationGetResults))(operation, &state));
            return (StartupTaskState)state;
        }
        finally
        {
            Marshal.Release(operation);
        }
    });

    public static void Disable(string taskId) => WithTask(taskId, task =>
    {
        Check(((delegate* unmanaged<nint, int>)Slot(task, TaskDisable))(task));
        return 0;
    });

    /// <summary>
    /// Runs on a thread of its own in the multithreaded apartment: waiting for an async operation on
    /// the UI thread's single-threaded apartment could block the call it waits for.
    /// </summary>
    private static T WithTask<T>(string taskId, Func<nint, T> use)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            var initialized = RoInitialize(1 /* RO_INIT_MULTITHREADED */) >= 0;
            try
            {
                var task = GetTask(taskId);
                try
                {
                    result = use(task);
                }
                finally
                {
                    Marshal.Release(task);
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                if (initialized)
                {
                    RoUninitialize();
                }
            }
        })
        { IsBackground = true, Name = "StartupTask" };
        thread.Start();
        if (!thread.Join(Timeout))
        {
            throw new TimeoutException("Windows didn't answer about the startup task.");
        }

        return error is null ? result : throw error;
    }

    private static nint GetTask(string taskId)
    {
        var statics = ActivationFactory();
        try
        {
            var id = CreateString(taskId);
            nint operation;
            try
            {
                Check(((delegate* unmanaged<nint, nint, nint*, int>)Slot(statics, StaticsGetAsync))(statics, id, &operation));
            }
            finally
            {
                WindowsDeleteString(id);
            }

            try
            {
                Await(operation);
                nint task;
                Check(((delegate* unmanaged<nint, nint*, int>)Slot(operation, OperationGetResults))(operation, &task));
                return task != 0 ? task : throw new InvalidOperationException($"The package has no startup task \"{taskId}\".");
            }
            finally
            {
                Marshal.Release(operation);
            }
        }
        finally
        {
            Marshal.Release(statics);
        }
    }

    private static nint ActivationFactory()
    {
        var name = CreateString(ClassName);
        try
        {
            Check(RoGetActivationFactory(name, IID_IStartupTaskStatics, out var factory));
            return factory;
        }
        finally
        {
            WindowsDeleteString(name);
        }
    }

    /// <summary>Polls the operation's IAsyncInfo until it finishes; these complete within milliseconds.</summary>
    private static void Await(nint operation)
    {
        Check(Marshal.QueryInterface(operation, IID_IAsyncInfo, out var info));
        try
        {
            var deadline = Environment.TickCount64 + (long)Timeout.TotalMilliseconds;
            int status;
            while (true)
            {
                Check(((delegate* unmanaged<nint, int*, int>)Slot(info, InfoGetStatus))(info, &status));
                if (status != AsyncStarted || Environment.TickCount64 > deadline)
                {
                    break;
                }

                Thread.Sleep(10);
            }

            if (status == AsyncError)
            {
                int code;
                Check(((delegate* unmanaged<nint, int*, int>)Slot(info, InfoGetErrorCode))(info, &code));
                Check(code);
            }
            else if (status != AsyncCompleted)
            {
                throw new TimeoutException("Windows didn't answer about the startup task.");
            }
        }
        finally
        {
            Marshal.Release(info);
        }
    }

    private static void* Slot(nint instance, int index) => (*(void***)instance)[index];

    private static void Check(int hresult) => Marshal.ThrowExceptionForHR(hresult);

    private static nint CreateString(string value)
    {
        fixed (char* chars = value)
        {
            Check(WindowsCreateString(chars, (uint)value.Length, out var handle));
            return handle;
        }
    }

    [LibraryImport("combase.dll")]
    private static partial int RoInitialize(int type);

    [LibraryImport("combase.dll")]
    private static partial void RoUninitialize();

    [LibraryImport("combase.dll")]
    private static partial int RoGetActivationFactory(nint activatableClassId, in Guid iid, out nint factory);

    [LibraryImport("combase.dll")]
    private static partial int WindowsCreateString(char* source, uint length, out nint handle);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(nint handle);
}