using SampSharp.Entities;
using SampSharp.Entities.Extensions.Inspector;
using SampSharp.OpenMp.Core;

namespace TestMode.Inspector;

public class Startup : IEcsStartup
{
    public void Initialize(IStartupContext context)
    {
        context.UseEntities()
            .UseInspector(options => options.AllowModifications = true);
    }

    public void ConfigureServices(Microsoft.Extensions.DependencyInjection.IServiceCollection services,
        Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
    }

    public void Configure(IEcsBuilder builder)
    {
    }
}
