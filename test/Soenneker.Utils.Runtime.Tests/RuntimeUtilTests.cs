using Soenneker.Tests.Attributes.Local;
using System.Threading.Tasks;


namespace Soenneker.Utils.Runtime.Tests;

public class RuntimeUtilTests
{
    [Test]
    public void Cached_flags_match_the_environment_on_repeated_reads()
    {
        bool github = string.Equals(System.Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", System.StringComparison.OrdinalIgnoreCase);
        bool functions = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("FUNCTIONS_WORKER_RUNTIME"));
        bool appService = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME") ??
                                               System.Environment.GetEnvironmentVariable("WEBSITE_INSTANCE_ID"));

        for (int i = 0; i < 2; i++)
        {
            if (RuntimeUtil.IsGitHubAction != github || RuntimeUtil.IsAzureFunction != functions || RuntimeUtil.IsAzureAppService != appService)
                throw new System.InvalidOperationException("Unexpected runtime flags.");
        }
    }

    [LocalOnly]
    public void IsWindows()
    {
        bool result = RuntimeUtil.IsWindows();
    }

    [LocalOnly]
    public async ValueTask IsContainer()
    {
        bool result = await RuntimeUtil.IsContainer(System.Threading.CancellationToken.None);
    }
}
