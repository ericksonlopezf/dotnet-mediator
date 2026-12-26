// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace EricksonLopez.Mediator.Testing;

/// <summary>
/// Provides a fitness verifier asserting parity and deterministic execution ordering between assembly-level
/// <see cref="UseGlobalBehaviorAttribute"/> declarations (consumed by <c>GeneratedMediator</c>) and
/// open-generic <see cref="IPipelineBehavior{TRequest, TResponse}"/> registrations in <see cref="IServiceCollection"/>.
/// </summary>
public static class MediatorPipelineParityVerifier
{
    /// <summary>
    /// Verifies that every open-generic <see cref="IPipelineBehavior{TRequest, TResponse}"/> registered in <paramref name="services"/>
    /// has a matching <see cref="UseGlobalBehaviorAttribute"/> on <paramref name="applicationAssembly"/> (and vice-versa),
    /// with strictly unique execution orders and optional exact sequence matching.
    /// </summary>
    /// <param name="applicationAssembly">The assembly declaring <see cref="UseGlobalBehaviorAttribute"/> attributes.</param>
    /// <param name="services">The configured <see cref="IServiceCollection"/>.</param>
    /// <param name="expectedOrderedOpenGenericBehaviors">Optional expected ordered list of open-generic behavior types.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="applicationAssembly"/> or <paramref name="services"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="FakeAssertionException">Parity or execution order invariants are violated.</exception>
    public static void AssertParity(
        Assembly applicationAssembly,
        IServiceCollection services,
        IReadOnlyList<Type>? expectedOrderedOpenGenericBehaviors = null)
        => AssertGlobalBehaviorsMatchServiceRegistrations(applicationAssembly, services, expectedOrderedOpenGenericBehaviors);

    /// <summary>
    /// Verifies that assembly-level <see cref="UseGlobalBehaviorAttribute"/> declarations match <see cref="IServiceCollection"/>
    /// open-generic <see cref="IPipelineBehavior{TRequest, TResponse}"/> registrations and optional expected execution order.
    /// </summary>
    /// <param name="applicationAssembly">The assembly declaring <see cref="UseGlobalBehaviorAttribute"/> attributes.</param>
    /// <param name="services">The configured <see cref="IServiceCollection"/>.</param>
    /// <param name="expectedOrderedOpenGenericBehaviors">Optional expected ordered list of open-generic behavior types.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="applicationAssembly"/> or <paramref name="services"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="FakeAssertionException">Parity or execution order invariants are violated.</exception>
    public static void AssertGlobalBehaviorsMatchServiceRegistrations(
        Assembly applicationAssembly,
        IServiceCollection services,
        IReadOnlyList<Type>? expectedOrderedOpenGenericBehaviors = null)
    {
        ArgumentNullException.ThrowIfNull(applicationAssembly);
        ArgumentNullException.ThrowIfNull(services);

        List<UseGlobalBehaviorAttribute> globalAttrs = applicationAssembly
            .GetCustomAttributes<UseGlobalBehaviorAttribute>()
            .OrderBy(static a => a.Order)
            .ToList();

        var duplicateOrders = globalAttrs
            .GroupBy(static a => a.Order)
            .Where(static g => g.Count() > 1)
            .Select(static g => $"Order {g.Key}: [{string.Join(", ", g.Select(static x => x.BehaviorType.Name))}]")
            .ToList();

        if (duplicateOrders.Count > 0)
        {
            throw new FakeAssertionException(
                $"Duplicate [UseGlobalBehavior] Order values detected in '{applicationAssembly.GetName().Name}': {string.Join("; ", duplicateOrders)}.");
        }

        List<Type> orderedAttrTypes = globalAttrs
            .Select(static a => NormalizeOpenGeneric(a.BehaviorType))
            .ToList();

        HashSet<Type> diOpenGenericTypes = services
            .Where(static d => d.ServiceType.IsGenericType &&
                               d.ServiceType.GetGenericTypeDefinition() == typeof(IPipelineBehavior<,>) &&
                               d.ImplementationType is { IsGenericTypeDefinition: true })
            .Select(static d => d.ImplementationType!)
            .ToHashSet();

        HashSet<Type> attrTypeSet = orderedAttrTypes.ToHashSet();

        List<string> missingInAttributes = diOpenGenericTypes
            .Where(t => !attrTypeSet.Contains(t))
            .Select(static t => t.FullName ?? t.Name)
            .OrderBy(static n => n, StringComparer.Ordinal)
            .ToList();

        List<string> missingInDi = attrTypeSet
            .Where(t => !diOpenGenericTypes.Contains(t))
            .Select(static t => t.FullName ?? t.Name)
            .OrderBy(static n => n, StringComparer.Ordinal)
            .ToList();

        if (missingInAttributes.Count > 0 || missingInDi.Count > 0)
        {
            throw new FakeAssertionException(
                $"Mediator pipeline parity mismatch in '{applicationAssembly.GetName().Name}'. " +
                $"Registered in DI but missing [UseGlobalBehavior]: [{string.Join(", ", missingInAttributes)}]. " +
                $"Declared in [UseGlobalBehavior] but missing in DI: [{string.Join(", ", missingInDi)}].");
        }

        if (expectedOrderedOpenGenericBehaviors is not null)
        {
            List<Type> normalizedExpected = expectedOrderedOpenGenericBehaviors
                .Select(NormalizeOpenGeneric)
                .ToList();

            if (!orderedAttrTypes.SequenceEqual(normalizedExpected))
            {
                string actualList = string.Join(" -> ", orderedAttrTypes.Select(static t => t.Name));
                string expectedList = string.Join(" -> ", normalizedExpected.Select(static t => t.Name));
                throw new FakeAssertionException(
                    $"Mediator [UseGlobalBehavior] execution order mismatch. Expected: [{expectedList}], Actual: [{actualList}].");
            }
        }
    }

    private static Type NormalizeOpenGeneric(Type type)
        => type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericTypeDefinition() : type;
}
