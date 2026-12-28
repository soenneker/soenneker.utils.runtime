using System;
using System.Diagnostics.Contracts;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Soenneker.Extensions.String;
using Soenneker.Extensions.ValueTask;
using Soenneker.Utils.AsyncSingleton;
using Soenneker.Atomics.ValueNullableBools;


using Microsoft.Win32;

namespace Soenneker.Utils.Runtime;

/// <summary>
/// A collection of helpful runtime-based environment and platform detection utilities.
/// </summary>
public static class RuntimeUtil
{
    /// <summary>
    /// Determines whether the current operating system is Windows.
    /// </summary>
    /// <returns>true if the current operating system is Windows; otherwise, false.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsWindows() => OperatingSystem.IsWindows();

    /// <summary>
    /// Determines whether the current process is running on macOS.
    /// </summary>
    /// <returns>True on macOS.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsMacOs() => OperatingSystem.IsMacOS();

    /// <summary>
    /// Determines whether the current process is running on Linux.
    /// </summary>
    /// <returns>True on Linux.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsLinux() => OperatingSystem.IsLinux();

    /// <summary>
    /// Determines whether the current process is running on Android.
    /// </summary>
    /// <returns>True on Android.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsAndroid() => OperatingSystem.IsAndroid();

    /// <summary>
    /// Determines whether the current process is running in a browser-hosted .NET runtime.
    /// </summary>
    /// <returns>True in a browser runtime.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsBrowser() => OperatingSystem.IsBrowser();

    /// <summary>
    /// Determines whether the current process is running on iOS.
    /// </summary>
    /// <returns>True on iOS.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsIos() => OperatingSystem.IsIOS();

    // ValueAtomicNullableBool.Read returns -1 for unknown, 0 for false and 1 for true.
    private static ValueAtomicNullableBool _isGitHubAction = new();
    private static ValueAtomicNullableBool _isAzureFunction = new();
    private static ValueAtomicNullableBool _isAzureAppService = new();

    /// <summary>
    /// Gets a value indicating whether the current process is running within a GitHub Actions environment.
    /// </summary>
    /// <remarks>This property checks for the presence of environment variables commonly set by GitHub
    /// Actions, such as "GITHUB_ACTIONS" or "CI". Returns <see langword="true"/> if the process is detected to be
    /// running in a GitHub Actions workflow; otherwise, <see langword="false"/>.</remarks>
    public static bool IsGitHubAction
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            int cached = _isGitHubAction.Read();
            if (cached >= 0)
                return cached == 1;

            string? actionStr = Environment.GetEnvironmentVariable("GITHUB_ACTIONS");

            bool value = actionStr is not null && actionStr.EqualsIgnoreCase("true");

            _isGitHubAction.TrySet(value);
            return value;
        }
    }

    /// <summary>
    /// Gets a value indicating whether the current process is running within an Azure Functions environment.
    /// </summary>
    /// <remarks>This property determines the environment by checking for the presence of the
    /// "FUNCTIONS_WORKER_RUNTIME" environment variable. It is useful for conditionally enabling features or behaviors
    /// specific to Azure Functions.</remarks>
    public static bool IsAzureFunction
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            int cached = _isAzureFunction.Read();
            if (cached >= 0)
                return cached == 1;

            bool value = Environment.GetEnvironmentVariable("FUNCTIONS_WORKER_RUNTIME")
                                    .HasContent();

            _isAzureFunction.TrySet(value);
            return value;
        }
    }

    /// <summary>
    /// Gets a value indicating whether the current process is running within an Azure App Service environment.
    /// </summary>
    /// <remarks>This property determines the hosting environment by checking for specific environment
    /// variables set by Azure App Service. It can be used to conditionally enable or disable features that are specific
    /// to Azure App Service deployments.</remarks>
    public static bool IsAzureAppService
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            int cached = _isAzureAppService.Read();
            if (cached >= 0)
                return cached == 1;

            bool value = (Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME") ?? Environment.GetEnvironmentVariable("WEBSITE_INSTANCE_ID")).HasContent();

            _isAzureAppService.TrySet(value);
            return value;
        }
    }

    private static ValueAtomicNullableBool _isFlyIo = new();
    private static ValueAtomicNullableBool _isFlyMachine = new();

    /// <summary>
    /// Determines whether the process is running on Fly.io by checking <c>FLY_APP_NAME</c>.
    /// The result is cached on first use.
    /// </summary>
    [Pure]
    public static bool IsFlyIo() => HasEnvironmentValue(ref _isFlyIo, "FLY_APP_NAME");

    /// <summary>
    /// Determines whether the process is running on a Fly Machine by checking <c>FLY_MACHINE_ID</c>.
    /// The result is cached on first use.
    /// </summary>
    [Pure]
    public static bool IsFlyMachine() => HasEnvironmentValue(ref _isFlyMachine, "FLY_MACHINE_ID");

    /// <summary>
    /// Gets the Fly.io region code from <c>FLY_REGION</c>, or <see langword="null"/> if missing or blank.
    /// </summary>
    [Pure]
    public static string? GetFlyRegion()
    {
        string? region = Environment.GetEnvironmentVariable("FLY_REGION");
        return string.IsNullOrWhiteSpace(region) ? null : region;
    }

    /// <summary>
    /// Returns the conventional Soenneker data directory on Fly.io, or <see langword="null"/> outside Fly.io.
    /// This does not check whether the directory exists or a volume is mounted.
    /// </summary>
    [Pure]
    public static string? GetFlyDataDirectory() => IsFlyMachine() || IsFlyIo() ? "/app/App_Data" : null;

    private static bool HasEnvironmentValue(ref ValueAtomicNullableBool flag, string variable)
    {
        int cached = flag.Read();
        if (cached >= 0)
            return cached == 1;

        bool value = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable));
        flag.TrySet(value);
        return value;
    }

    /// <summary>
    /// Async singleton that determines whether the current process is running inside a container.
    /// The result is cached after the first evaluation.
    /// </summary>
    private static readonly AsyncSingleton<bool> _isContainer = new(DetectIsContainer);

    /// <summary>
    /// Determines whether the current process is running inside a container
    /// (for example Docker or Kubernetes).
    /// </summary>
    /// <returns><see langword="true"/> when the current process is running inside a container (for example Docker or Kubernetes); otherwise <see langword="false"/>.</returns>
    [Pure]
    public static ValueTask<bool> IsContainer(CancellationToken cancellationToken = default)
    {
        return _isContainer.Get(cancellationToken);
    }

    private static async ValueTask<bool> DetectIsContainer(CancellationToken cancellationToken = default)
    {
        // Fast-path environment variable hints
        string? inContainer = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") ??
                              Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINERS");

        if (inContainer is not null && inContainer.EqualsIgnoreCase("true"))
            return true;

        if (OperatingSystem.IsLinux())
        {
            // Docker-specific marker file
            if (File.Exists("/.dockerenv"))
                return true;

            const string cgroupPath = "/proc/1/cgroup";

            if (!File.Exists(cgroupPath))
                return false;

            // Stream line-by-line to avoid allocating the entire file contents
            await using var fs = new FileStream(cgroupPath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096,
                options: FileOptions.Asynchronous | FileOptions.SequentialScan);

            using var reader = new StreamReader(fs);

            while (true)
            {
                string? line = await reader.ReadLineAsync(cancellationToken)
                                           .NoSync();
                if (line is null)
                    break;

                if (line.Contains("docker", StringComparison.OrdinalIgnoreCase) || line.Contains("kubepods", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("containerd", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        if (OperatingSystem.IsWindows())
        {
            // Most Windows containers run as ContainerAdministrator under "User Manager"
            if (Environment.UserName == "ContainerAdministrator" && Environment.UserDomainName == "User Manager")
                return true;

            try
            {
                using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control");
                object? val = key?.GetValue("ContainerType");

                if (val is 2)
                    return true;
            }
            catch
            {
                // Ignore registry read failures
            }
        }

        return false;
    }
}
