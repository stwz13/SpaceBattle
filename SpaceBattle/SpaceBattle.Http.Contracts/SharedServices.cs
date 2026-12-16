using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpaceBattle.Http;

/// <summary>Registers services shared for the lifetime of the root service provider.</summary>
public static class SharedServices
{
    private const ServiceLifetime SharedLifetime = ServiceLifetime.Singleton;

    public static IServiceCollection AddShared<TService>(this IServiceCollection services) where TService : class =>
        services.AddShared<TService, TService>();

    public static IServiceCollection AddShared<TService, TImplementation>(this IServiceCollection services)
        where TService : class where TImplementation : class, TService =>
        ServiceCollectionDescriptorExtensions.Add(services, Describe<TService, TImplementation>());

    public static IServiceCollection AddShared<TService>(this IServiceCollection services,
        Func<IServiceProvider, TService> factory) where TService : class =>
        ServiceCollectionDescriptorExtensions.Add(services, Describe(factory));

    public static IServiceCollection AddShared<TService>(this IServiceCollection services, TService instance)
        where TService : class =>
        ServiceCollectionDescriptorExtensions.Add(services, new ServiceDescriptor(typeof(TService), instance));

    public static void TryAddShared<TService>(this IServiceCollection services) where TService : class =>
        services.TryAddShared<TService, TService>();

    public static void TryAddShared<TService, TImplementation>(this IServiceCollection services)
        where TService : class where TImplementation : class, TService =>
        services.TryAdd(Describe<TService, TImplementation>());

    public static void TryAddShared<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
        where TService : class =>
        services.TryAdd(Describe(factory));

    public static void TryAddShared<TService>(this IServiceCollection services, TService instance) where TService : class =>
        services.TryAdd(new ServiceDescriptor(typeof(TService), instance));

    public static ServiceDescriptor Describe<TService, TImplementation>()
        where TService : class where TImplementation : class, TService =>
        ServiceDescriptor.Describe(typeof(TService), typeof(TImplementation), SharedLifetime);

    public static ServiceDescriptor Describe<TService>(Func<IServiceProvider, TService> factory) where TService : class =>
        Describe<TService, TService>(factory);

    public static ServiceDescriptor Describe<TService, TImplementation>(Func<IServiceProvider, TImplementation> factory)
        where TService : class where TImplementation : class, TService =>
        ServiceDescriptor.Describe(typeof(TService), factory, SharedLifetime);
}
