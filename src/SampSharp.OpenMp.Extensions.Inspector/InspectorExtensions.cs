using Microsoft.Extensions.DependencyInjection;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Extension methods for enabling the inspector.
/// </summary>
public static class InspectorExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Adds a web page on localhost which shows the entities, systems and events of the game mode.
        /// </summary>
        public IServiceCollection AddInspector(Action<InspectorOptions>? configure = null)
        {
            var options = new InspectorOptions();
            configure?.Invoke(options);

            return services
                .AddSingleton(options)
                .AddSystem<InspectorSystem>();
        }
    }

    extension(IEcsHostBuilder builder)
    {
        /// <summary>
        /// Enables the inspector.
        /// </summary>
        public IEcsHostBuilder UseInspector(Action<InspectorOptions>? configure = null)
        {
            return builder.ConfigureServices(services => services.AddInspector(configure));
        }
    }
}
