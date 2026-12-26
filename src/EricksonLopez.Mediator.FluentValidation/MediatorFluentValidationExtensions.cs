// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.FluentValidation;
using EricksonLopez.Mediator.Result;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Provides extension methods for configuring <see cref="ValidationPipelineBehavior{TRequest, TResponse}"/>,
/// FluentValidation validators, and vendor-neutral validation contracts in dependency injection.
/// </summary>
public static class MediatorFluentValidationExtensions
{
    /// <summary>
    /// Registers the open generic <see cref="ValidationPipelineBehavior{TRequest, TResponse}"/>
    /// and non-generic <see cref="global::EricksonLopez.Result.Result"/> validation failure factory
    /// in the service collection.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddMediatorFluentValidation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(ValidationPipelineBehavior<,>)));
        services.TryAddTransient(typeof(ValidationPipelineBehavior<,>));
        services.TryAddSingleton<global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result>, ResultValidationFailureFactory>();
        services.TryAddSingleton<IResultFactory<global::EricksonLopez.Result.Result>, ResultValidationFailureFactory>();
        return services;
    }

    /// <summary>
    /// Discovers and registers all FluentValidation validators found in the specified assembly into the service collection.
    /// </summary>
    /// <param name="services">The service collection to register validators into.</param>
    /// <param name="assembly">The assembly to scan for <see cref="global::FluentValidation.IValidator{T}"/> implementations.</param>
    /// <param name="lifetime">
    /// The service lifetime applied to discovered validators. Defaults to <see cref="ServiceLifetime.Scoped"/>.
    /// </param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="services"/> or <paramref name="assembly"/> is <see langword="null"/>.
    /// </exception>
    [RequiresUnreferencedCode("Assembly scanning relies on dynamic reflection. Use AddMediatorFluentValidationValidator<TValidator, TRequest>() for Native AOT compatibility.")]
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Validators discovered via AssemblyScanner are registered into DI; callers must ensure types are preserved.")]
    public static IServiceCollection AddMediatorFluentValidatorsFromAssembly(
        this IServiceCollection services,
        Assembly assembly,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        global::FluentValidation.AssemblyScanner.FindValidatorsInAssembly(assembly).ForEach(scanResult =>
        {
            services.Add(new ServiceDescriptor(scanResult.InterfaceType, scanResult.ValidatorType, lifetime));
        });

        services.AddMediatorFluentValidation();
        return services;
    }

    /// <summary>
    /// Registers a single FluentValidation validator explicitly, without assembly scanning (Native AOT compatible).
    /// </summary>
    /// <typeparam name="TValidator">The concrete FluentValidation validator type to register.</typeparam>
    /// <typeparam name="TRequest">The request type that <typeparamref name="TValidator"/> validates.</typeparam>
    /// <param name="services">The service collection to register the validator into.</param>
    /// <param name="lifetime">
    /// The service lifetime applied to the validator. Defaults to <see cref="ServiceLifetime.Scoped"/>.
    /// </param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddMediatorFluentValidationValidator<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TValidator, TRequest>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TValidator : class, global::FluentValidation.IValidator<TRequest>
    {
        ArgumentNullException.ThrowIfNull(services);

        services.Add(new ServiceDescriptor(typeof(global::FluentValidation.IValidator<TRequest>), typeof(TValidator), lifetime));
        services.AddMediatorFluentValidation();
        return services;
    }

    /// <summary>
    /// Registers a single vendor-neutral <see cref="global::EricksonLopez.Validation.IValidator{TRequest}"/> explicitly
    /// without assembly scanning (Native AOT compatible).
    /// </summary>
    /// <typeparam name="TValidator">The concrete validator type to register.</typeparam>
    /// <typeparam name="TRequest">The request type that <typeparamref name="TValidator"/> validates.</typeparam>
    /// <param name="services">The service collection to register the validator into.</param>
    /// <param name="lifetime">The service lifetime applied to the validator. Defaults to <see cref="ServiceLifetime.Scoped"/>.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddMediatorValidationValidator<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TValidator, TRequest>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TValidator : class, global::EricksonLopez.Validation.IValidator<TRequest>
    {
        ArgumentNullException.ThrowIfNull(services);

        services.Add(new ServiceDescriptor(typeof(global::EricksonLopez.Validation.IValidator<TRequest>), typeof(TValidator), lifetime));
        services.AddMediatorFluentValidation();
        return services;
    }

    /// <summary>
    /// Explicitly registers zero-reflection validation and result failure factories for <see cref="EricksonLopez.Result.Result{TValue}"/>
    /// (Native AOT compatible).
    /// </summary>
    /// <typeparam name="TValue">The value type wrapped by <see cref="EricksonLopez.Result.Result{TValue}"/>.</typeparam>
    /// <param name="services">The service collection to register the factories into.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddMediatorValidationFailureFactory<TValue>(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result<TValue>>, ResultValidationFailureFactory<TValue>>();
        services.TryAddSingleton<IResultFactory<global::EricksonLopez.Result.Result<TValue>>, ResultValidationFailureFactory<TValue>>();
        return services;
    }
}
