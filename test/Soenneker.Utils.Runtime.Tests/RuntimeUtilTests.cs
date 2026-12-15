using Soenneker.Tests.Attributes.Local;
using System.Threading.Tasks;


namespace Soenneker.Utils.Runtime.Tests;

public class RuntimeUtilTests
{
    [Test]
    public void Default()
    {
    }

    [LocalOnly]
    [Test]
    [Skip("Manual")]
    public void IsWindows()
    {
        bool result = RuntimeUtil.IsWindows();
    }

    [LocalOnly]
    [Test]
    [Skip("Manual")]
    public async ValueTask IsContainer()
    {
        bool result = await RuntimeUtil.IsContainer(System.Threading.CancellationToken.None);
    }
}
