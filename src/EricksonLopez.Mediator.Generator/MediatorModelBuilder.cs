// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using EricksonLopez.Mediator.Generator.Analyzers;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Provides analysis and model building capabilities for mediator components in a Roslyn compilation.
/// </summary>
public static class MediatorModelBuilder
{
    /// <summary>
    /// Builds the mediator model and collects diagnostics directly from the Roslyn compilation.
    /// Returns symbol-free, value-equatable records for incremental caching.
    /// </summary>
    internal static MediatorGeneratorResult Build(Compilation compilation, CancellationToken cancellationToken = default)
    {
        var diagnostics = new List<DiagnosticInfo>();
        var model = BuildInternal(compilation, null, diag => diagnostics.Add(diag), cancellationToken);
        return new MediatorGeneratorResult(model, new EquatableArray<DiagnosticInfo>(diagnostics.ToArray()));
    }

    /// <summary>
    /// Builds the mediator model from the specified compilation and discovered types.
    /// Preserved for backward compatibility with generator test drivers.
    /// </summary>
    /// <param name="compilation">The Roslyn compilation unit.</param>
    /// <param name="types">The list of candidate message and handler type symbols.</param>
    /// <param name="context">The source production context for reporting diagnostics.</param>
    /// <returns>The constructed <see cref="MediatorModel"/>, or <see langword="null"/> if model generation should abort.</returns>
    public static MediatorModel? Build(Compilation compilation, List<INamedTypeSymbol> types, SourceProductionContext context)
    {
        return BuildInternal(compilation, types, diag => context.ReportDiagnostic(diag.ToDiagnostic()), context.CancellationToken);
    }

    private static MediatorModel? BuildInternal(
        Compilation compilation,
        List<INamedTypeSymbol>? explicitTypes,
        Action<DiagnosticInfo> reportDiagnostic,
        CancellationToken cancellationToken)
    {
        var globalBehaviors = GetGlobalBehaviors(compilation);
        var externalTypes = GetExternalTypes(compilation);

        List<INamedTypeSymbol> allTypes;
        if (explicitTypes != null)
        {
            allTypes = explicitTypes.Concat(externalTypes).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToList();
        }
        else
        {
            var localTypes = new List<INamedTypeSymbol>();
            CollectTypes(compilation.Assembly.GlobalNamespace, localTypes);
            allTypes = localTypes.Concat(externalTypes).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToList();
        }

        var hasDiscoverHandlers = compilation.Assembly.GetAttributes().Any(a => GetAttributeClassName(a) == "DiscoverHandlersAttribute");
        var hasMediatorTypes = allTypes.Any(t =>
            t.AllInterfaces.Any(i => i.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator")
        );

        if (!hasMediatorTypes && !hasDiscoverHandlers)
        {
            return null;
        }

        var requestTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var commandHandlers = new List<HandlerDefinition>();
        var queryHandlers = new List<HandlerDefinition>();
        var notificationHandlers = new List<(HandlerDefinition Handler, int Order)>();
        var streamHandlers = new List<HandlerDefinition>();
        var allBehaviors = new Dictionary<string, (INamedTypeSymbol Symbol, string Lifetime)>(StringComparer.Ordinal);
        var resultResponseTypes = new HashSet<string>(StringComparer.Ordinal);
        var typeDepthByFullName = new Dictionary<string, int>(StringComparer.Ordinal);
        var invalidMultiContractRequestTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var candidateType in allTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            typeDepthByFullName[candidateType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)] = GetInheritanceDepth(candidateType);

            if (candidateType.IsAbstract)
            {
                continue;
            }

            int commandContractCount = 0;
            int queryContractCount = 0;
            int streamContractCount = 0;
            foreach (var candidateIface in candidateType.AllInterfaces)
            {
                if (candidateIface.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator")
                {
                    if (candidateIface.Name == "ICommand" && candidateIface.TypeArguments.Length == 1)
                    {
                        commandContractCount++;
                    }
                    else if (candidateIface.Name == "IQuery" && candidateIface.TypeArguments.Length == 1)
                    {
                        queryContractCount++;
                    }
                    else if (candidateIface.Name == "IStreamRequest" && candidateIface.TypeArguments.Length == 1)
                    {
                        streamContractCount++;
                    }
                }
            }

            if (commandContractCount > 1 || queryContractCount > 1 || streamContractCount > 1 ||
                (commandContractCount > 0 && queryContractCount > 0))
            {
                invalidMultiContractRequestTypes.Add(candidateType);
                reportDiagnostic(DiagnosticInfo.Create(
                    DiagnosticDescriptors.ELM004Handler,
                    GetLocation(candidateType, compilation),
                    candidateType.ToDisplayString(),
                    "TResponse",
                    candidateType.Name));
            }
        }

        foreach (var type in allTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (type.IsAbstract)
            {
                continue;
            }

            // Skip private and protected types — they cannot be registered in DI or referenced
            // from generated code (would produce CS0122 inaccessible due to protection level).
            if (type.DeclaredAccessibility == Accessibility.Private ||
                type.DeclaredAccessibility == Accessibility.Protected ||
                type.DeclaredAccessibility == Accessibility.ProtectedAndInternal)
            {
                continue;
            }

            // ELM005: Open generic handlers are skipped — emit a warning so the developer is informed.
            if (type.IsGenericType)
            {
                var implementsMediatorHandler = type.AllInterfaces.Any(i =>
                    i.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator" &&
                    (i.Name == "ICommandHandler" || i.Name == "IQueryHandler" || i.Name == "IRequestHandler" || i.Name == "INotificationHandler" || i.Name == "IStreamRequestHandler"));
                if (implementsMediatorHandler)
                {
                    ValidateOpenGenericHandler(type, reportDiagnostic);
                }
                continue;
            }

            foreach (var iface in type.AllInterfaces)
            {
                if (iface.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator")
                {
                    if (iface.Name == "ICommand" && iface.TypeArguments.Length == 1)
                    {
                        requestTypes.Add(type);
                    }
                    else if (iface.Name == "IQuery" && iface.TypeArguments.Length == 1)
                    {
                        requestTypes.Add(type);
                    }
                    else if (iface.Name == "ICommandHandler" && iface.TypeArguments.Length == 2)
                    {
                        var reqType = (INamedTypeSymbol)iface.TypeArguments[0];
                        var resType = (INamedTypeSymbol)iface.TypeArguments[1];
                        if (invalidMultiContractRequestTypes.Contains(reqType))
                        {
                            continue;
                        }
                        typeDepthByFullName[reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)] = GetInheritanceDepth(reqType);
                        TrackResultResponse(resultResponseTypes, resType);

                        if (ValidateHandlerSignature(type, reqType, resType, reportDiagnostic))
                        {
                            var behaviors = GetBehaviorsForHandler(type, reqType, resType, globalBehaviors, allBehaviors, reportDiagnostic);
                            var lifetime = GetLifetime(type);
                            var validations = GetPropertyValidations(reqType);
                            var safeReqName = GetSafeStructName(reqType);
                            commandHandlers.Add(new HandlerDefinition(
                                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                resType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                new EquatableArray<string>(behaviors.Select(b => b.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).ToArray()),
                                lifetime,
                                validations,
                                safeReqName));
                        }
                    }
                    else if (iface.Name == "IQueryHandler" && iface.TypeArguments.Length == 2)
                    {
                        var reqType = (INamedTypeSymbol)iface.TypeArguments[0];
                        var resType = (INamedTypeSymbol)iface.TypeArguments[1];
                        if (invalidMultiContractRequestTypes.Contains(reqType))
                        {
                            continue;
                        }
                        typeDepthByFullName[reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)] = GetInheritanceDepth(reqType);
                        TrackResultResponse(resultResponseTypes, resType);

                        if (ValidateHandlerSignature(type, reqType, resType, reportDiagnostic))
                        {
                            var behaviors = GetBehaviorsForHandler(type, reqType, resType, globalBehaviors, allBehaviors, reportDiagnostic);
                            var lifetime = GetLifetime(type);
                            var validations = GetPropertyValidations(reqType);
                            var safeReqName = GetSafeStructName(reqType);
                            queryHandlers.Add(new HandlerDefinition(
                                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                resType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                new EquatableArray<string>(behaviors.Select(b => b.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).ToArray()),
                                lifetime,
                                validations,
                                safeReqName));
                        }
                    }
                    else if (iface.Name == "IRequestHandler" && iface.TypeArguments.Length == 2)
                    {
                        var reqType = (INamedTypeSymbol)iface.TypeArguments[0];
                        var resType = (INamedTypeSymbol)iface.TypeArguments[1];
                        if (invalidMultiContractRequestTypes.Contains(reqType))
                        {
                            continue;
                        }
                        typeDepthByFullName[reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)] = GetInheritanceDepth(reqType);
                        TrackResultResponse(resultResponseTypes, resType);

                        if (ValidateHandlerSignature(type, reqType, resType, reportDiagnostic))
                        {
                            var behaviors = GetBehaviorsForHandler(type, reqType, resType, globalBehaviors, allBehaviors, reportDiagnostic);
                            var lifetime = GetLifetime(type);
                            var validations = GetPropertyValidations(reqType);
                            var safeReqName = GetSafeStructName(reqType);
                            var handlerDef = new HandlerDefinition(
                                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                resType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                new EquatableArray<string>(behaviors.Select(b => b.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).ToArray()),
                                lifetime,
                                validations,
                                safeReqName);

                            var isQuery = reqType.AllInterfaces.Any(i =>
                                i.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator" && i.Name == "IQuery");

                            if (isQuery)
                            {
                                queryHandlers.Add(handlerDef);
                            }
                            else
                            {
                                commandHandlers.Add(handlerDef);
                            }
                        }
                    }
                    else if (iface.Name == "INotificationHandler" && iface.TypeArguments.Length == 1)
                    {
                        var reqType = (INamedTypeSymbol)iface.TypeArguments[0];
                        typeDepthByFullName[reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)] = GetInheritanceDepth(reqType);
                        if (ValidateNotificationHandlerSignature(type, reqType, reportDiagnostic))
                        {
                            var lifetime = GetLifetime(type);
                            var safeReqName = GetSafeStructName(reqType);
                            var order = GetNotificationOrder(type);
                            notificationHandlers.Add((new HandlerDefinition(
                                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                EquatableArray<string>.Empty,
                                lifetime,
                                default,
                                safeReqName), order));
                        }
                    }
                    else if (iface.Name == "IPipelineBehavior" && iface.TypeArguments.Length == 2)
                    {
                        ValidateBehaviorSignature(type, (INamedTypeSymbol)iface.TypeArguments[0], (INamedTypeSymbol)iface.TypeArguments[1], reportDiagnostic);
                    }
                    else if (iface.Name == "IStreamRequest")
                    {
                        requestTypes.Add(type);
                    }
                    else if (iface.Name == "IStreamRequestHandler")
                    {
                        var reqType = (INamedTypeSymbol)iface.TypeArguments[0];
                        var resType = (INamedTypeSymbol)iface.TypeArguments[1];
                        if (invalidMultiContractRequestTypes.Contains(reqType))
                        {
                            continue;
                        }
                        typeDepthByFullName[reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)] = GetInheritanceDepth(reqType);

                        if (ValidateStreamHandlerSignature(type, reqType, resType, reportDiagnostic))
                        {
                            var lifetime = GetLifetime(type);
                            var safeReqName = GetSafeStructName(reqType);
                            streamHandlers.Add(new HandlerDefinition(
                                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                reqType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                resType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                EquatableArray<string>.Empty,
                                lifetime,
                                default,
                                safeReqName));
                        }
                    }
                }
            }
        }

        var orderedNotificationHandlerPairs = notificationHandlers
            .OrderBy(p => p.Order)
            .ToList();
        var flatNotificationHandlers = orderedNotificationHandlerPairs.Select(p => p.Handler).ToList();

        var notificationGroups = orderedNotificationHandlerPairs.GroupBy(p => p.Handler.RequestType, StringComparer.Ordinal);
        var notifications = new List<NotificationDefinition>();
        foreach (var group in notificationGroups)
        {
            var reqTypeStr = group.Key;
            var reqTypeSymbol = allTypes.FirstOrDefault(t => t.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == reqTypeStr);
            var behaviors = reqTypeSymbol != null
                ? GetBehaviorsForNotification(reqTypeSymbol, globalBehaviors, allBehaviors, reportDiagnostic)
                : new List<INamedTypeSymbol>();
            var strategy = reqTypeSymbol != null ? GetPublishStrategy(reqTypeSymbol) : "Sequential";
            var safeReqName = reqTypeSymbol != null ? GetSafeStructName(reqTypeSymbol) : group.First().Handler.RequestSafeName;

            notifications.Add(new NotificationDefinition(
                reqTypeStr,
                new EquatableArray<string>(behaviors.Select(b => b.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).ToArray()),
                strategy,
                new EquatableArray<HandlerDefinition>(group.Select(p => p.Handler).ToArray()),
                safeReqName));
        }

        ValidateSingleHandler(commandHandlers, allTypes, compilation, reportDiagnostic, "ELM002");
        ValidateSingleHandler(queryHandlers, allTypes, compilation, reportDiagnostic, "ELM003");

        ValidateMissingHandlers(commandHandlers, compilation, requestTypes.Where(t => !invalidMultiContractRequestTypes.Contains(t) && t.AllInterfaces.Any(i => i.Name == "ICommand")), reportDiagnostic, "ELM001");
        ValidateMissingHandlers(queryHandlers, compilation, requestTypes.Where(t => !invalidMultiContractRequestTypes.Contains(t) && t.AllInterfaces.Any(i => i.Name == "IQuery")), reportDiagnostic, "ELM001");
        ValidateMissingNotificationHandlers(flatNotificationHandlers, compilation, allTypes.Where(t => t.AllInterfaces.Any(i => i.Name == "INotification")), reportDiagnostic);
        ValidateSingleHandler(streamHandlers, allTypes, compilation, reportDiagnostic, "ELM010");
        ValidateMissingStreamHandlers(streamHandlers, compilation, requestTypes.Where(t => !invalidMultiContractRequestTypes.Contains(t) && t.AllInterfaces.Any(i => i.Name == "IStreamRequest")), reportDiagnostic);

        var safeNameOverrides = ComputeSafeNameCollisionOverrides(commandHandlers, queryHandlers, notifications, streamHandlers);
        if (safeNameOverrides.Count > 0)
        {
            commandHandlers = ApplySafeNameOverrides(commandHandlers, safeNameOverrides);
            queryHandlers = ApplySafeNameOverrides(queryHandlers, safeNameOverrides);
            flatNotificationHandlers = ApplySafeNameOverrides(flatNotificationHandlers, safeNameOverrides);
            streamHandlers = ApplySafeNameOverrides(streamHandlers, safeNameOverrides);
            notifications = notifications
                .Select(n => safeNameOverrides.TryGetValue(n.NotificationType, out var newSafe)
                    ? n with { NotificationSafeName = newSafe, Handlers = new EquatableArray<HandlerDefinition>(ApplySafeNameOverrides(n.Handlers.ToList(), safeNameOverrides).ToArray()) }
                    : n)
                .ToList();
        }

        var allBehaviorsList = allBehaviors
            .Select(kv => new BehaviorDefinition(kv.Key, kv.Value.Lifetime))
            .OrderBy(b => b.BehaviorType, StringComparer.Ordinal)
            .ToArray();

        bool hasResultFactoryContract = compilation.GetTypeByMetadataName("EricksonLopez.Mediator.Result.IResultFactory`1") != null;
        bool hasValidationFailureFactoryContract =
            compilation.GetTypeByMetadataName("EricksonLopez.Validation.IValidationFailureFactory`1") != null &&
            compilation.GetTypeByMetadataName("EricksonLopez.Result.Error") != null;

        return new MediatorModel(
            new EquatableArray<HandlerDefinition>(commandHandlers
                .OrderByDescending(h => GetDepth(h.RequestType, typeDepthByFullName))
                .ThenBy(h => h.RequestType, StringComparer.Ordinal)
                .ToArray()),
            new EquatableArray<HandlerDefinition>(queryHandlers
                .OrderByDescending(h => GetDepth(h.RequestType, typeDepthByFullName))
                .ThenBy(h => h.RequestType, StringComparer.Ordinal)
                .ToArray()),
            new EquatableArray<HandlerDefinition>(flatNotificationHandlers
                .OrderByDescending(h => GetDepth(h.RequestType, typeDepthByFullName))
                .ThenBy(h => h.RequestType, StringComparer.Ordinal)
                .ToArray()),
            new EquatableArray<NotificationDefinition>(notifications
                .OrderByDescending(n => GetDepth(n.NotificationType, typeDepthByFullName))
                .ThenBy(n => n.NotificationType, StringComparer.Ordinal)
                .ToArray()),
            new EquatableArray<HandlerDefinition>(streamHandlers
                .OrderByDescending(h => GetDepth(h.RequestType, typeDepthByFullName))
                .ThenBy(h => h.RequestType, StringComparer.Ordinal)
                .ToArray()),
            new EquatableArray<BehaviorDefinition>(allBehaviorsList),
            new EquatableArray<string>(resultResponseTypes.OrderBy(r => r, StringComparer.Ordinal).ToArray()),
            hasResultFactoryContract,
            hasValidationFailureFactoryContract
        );
    }

    /// <summary>
    /// Traverses containing types to synthesize unique, collision-free struct identifiers.
    /// </summary>
    /// <param name="typeSymbol">The named type symbol whose identifier is synthesized.</param>
    /// <returns>A collision-free struct identifier string.</returns>
    public static string GetSafeStructName(INamedTypeSymbol typeSymbol)
    {
        var sb = new System.Text.StringBuilder();
        if (typeSymbol.ContainingNamespace?.IsGlobalNamespace == false)
        {
            sb.Append(typeSymbol.ContainingNamespace.ToDisplayString().Replace(".", "_")).Append('_');
        }
        var outer = typeSymbol.ContainingType;
        var outers = new System.Collections.Generic.Stack<string>();
        while (outer != null)
        {
            outers.Push(FormatTypeComponent(outer));
            outer = outer.ContainingType;
        }
        while (outers.Count > 0)
        {
            sb.Append(outers.Pop()).Append('_');
        }
        sb.Append(FormatTypeComponent(typeSymbol));
        return sb.ToString();
    }

    private static string FormatTypeComponent(INamedTypeSymbol symbol)
    {
        if (!symbol.IsGenericType || symbol.TypeArguments.Length == 0)
        {
            return symbol.Name;
        }

        var sb = new System.Text.StringBuilder(symbol.Name);
        foreach (var arg in symbol.TypeArguments)
        {
            sb.Append('_').Append(SanitizeTypeArgument(arg));
        }
        return sb.ToString();
    }

    private static string SanitizeTypeArgument(ITypeSymbol arg)
    {
        var raw = arg.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        if (raw.StartsWith("global::", StringComparison.Ordinal))
        {
            raw = raw.Substring(8);
        }
        return raw
            .Replace(".", "_")
            .Replace("+", "_")
            .Replace("<", "_")
            .Replace(">", "_")
            .Replace(",", "_")
            .Replace(":", "_")
            .Replace(" ", "")
            .Replace("[", "_")
            .Replace("]", "_")
            .Replace("?", "_Nullable");
    }

    private static int GetInheritanceDepth(INamedTypeSymbol? symbol)
    {
        int depth = 0;
        for (var cur = symbol?.BaseType; cur != null; cur = cur.BaseType)
        {
            depth++;
        }
        return depth;
    }

    private static int GetDepth(string fullTypeName, Dictionary<string, int> depthMap) =>
        depthMap.TryGetValue(fullTypeName, out int depth) ? depth : 0;

    private static int GetNotificationOrder(INamedTypeSymbol handlerType)
    {
        foreach (var attr in handlerType.GetAttributes())
        {
            if (GetAttributeClassName(attr) == "NotificationOrderAttribute" &&
                attr.ConstructorArguments.Length == 1 &&
                attr.ConstructorArguments[0].Value is int order)
            {
                return order;
            }
        }
        return 0;
    }

    private static Dictionary<string, string> ComputeSafeNameCollisionOverrides(
        List<HandlerDefinition> commandHandlers,
        List<HandlerDefinition> queryHandlers,
        List<NotificationDefinition> notifications,
        List<HandlerDefinition> streamHandlers)
    {
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var h in commandHandlers) pairs[h.RequestType] = h.RequestSafeName ?? h.RequestType;
        foreach (var h in queryHandlers) pairs[h.RequestType] = h.RequestSafeName ?? h.RequestType;
        foreach (var n in notifications) pairs[n.NotificationType] = n.NotificationSafeName ?? n.NotificationType;
        foreach (var h in streamHandlers) pairs[h.RequestType] = h.RequestSafeName ?? h.RequestType;

        var overrides = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var collisionGroup in pairs.GroupBy(kv => kv.Value, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            var ordered = collisionGroup.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
            for (int idx = 1; idx < ordered.Count; idx++)
            {
                overrides[ordered[idx].Key] = $"{collisionGroup.Key}_{idx + 1}";
            }
        }
        return overrides;
    }

    private static List<HandlerDefinition> ApplySafeNameOverrides(
        List<HandlerDefinition> handlers,
        Dictionary<string, string> overrides) =>
        handlers
            .Select(h => overrides.TryGetValue(h.RequestType, out var newSafe) ? h with { RequestSafeName = newSafe } : h)
            .ToList();

    private static bool ValidateHandlerSignature(INamedTypeSymbol handlerType, INamedTypeSymbol reqType, INamedTypeSymbol resType, Action<DiagnosticInfo> reportDiagnostic)
    {
        var handleMethod = handlerType.GetMembers("Handle")
            .OfType<IMethodSymbol>()
            .FirstOrDefault(m =>
                m.Parameters.Length == 2 &&
                SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, reqType) &&
                m.Parameters[1].Type.Name == "CancellationToken" &&
                m.ReturnType.Name == "ValueTask" &&
                ((INamedTypeSymbol)m.ReturnType).TypeArguments.Length == 1 &&
                SymbolEqualityComparer.Default.Equals(((INamedTypeSymbol)m.ReturnType).TypeArguments[0], resType)
            );

        if (handleMethod == null)
        {
            reportDiagnostic(DiagnosticInfo.Create(
                DiagnosticDescriptors.ELM004Handler,
                GetLocation(handlerType),
                handlerType.ToDisplayString(),
                resType.Name,
                reqType.Name));
            return false;
        }
        return true;
    }

    private static bool ValidateNotificationHandlerSignature(INamedTypeSymbol handlerType, INamedTypeSymbol reqType, Action<DiagnosticInfo> reportDiagnostic)
    {
        var handleMethod = handlerType.GetMembers("Handle")
            .OfType<IMethodSymbol>()
            .FirstOrDefault(m =>
                m.Parameters.Length == 2 &&
                SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, reqType) &&
                m.Parameters[1].Type.Name == "CancellationToken" &&
                m.ReturnType.Name == "ValueTask" &&
                ((INamedTypeSymbol)m.ReturnType).TypeArguments.Length == 0
            );

        if (handleMethod == null)
        {
            reportDiagnostic(DiagnosticInfo.Create(
                DiagnosticDescriptors.ELM004NotificationHandler,
                GetLocation(handlerType),
                handlerType.ToDisplayString(),
                reqType.Name));
            return false;
        }
        return true;
    }

    private static void ValidateBehaviorSignature(INamedTypeSymbol behaviorType, INamedTypeSymbol reqType, INamedTypeSymbol resType, Action<DiagnosticInfo> reportDiagnostic)
    {
        var handleMethods = behaviorType.GetMembers("Handle")
            .OfType<IMethodSymbol>()
            .Where(m => m.Parameters.Length == 3)
            .ToList();

        if (handleMethods.Count == 0)
        {
            reportDiagnostic(DiagnosticInfo.Create(
                DiagnosticDescriptors.ELM004Behavior,
                GetLocation(behaviorType),
                behaviorType.ToDisplayString()));
        }
    }

    private static void TrackResultResponse(HashSet<string> resultResponseTypes, INamedTypeSymbol responseType)
    {
        if (GetContainingNamespace(responseType) == "EricksonLopez.Result" && responseType.Name == "Result")
        {
            resultResponseTypes.Add(responseType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }
    }

    private static string GetLifetime(INamedTypeSymbol handlerClass)
    {
        foreach (var attr in handlerClass.GetAttributes())
        {
            if (GetAttributeClassName(attr) == "ServiceLifetimeAttribute" && attr.ConstructorArguments.Length == 1)
            {
                var val = (int)attr.ConstructorArguments[0].Value!;
                return val switch
                {
                    0 => "Singleton",
                    1 => "Scoped",
                    _ => "Transient"
                };
            }
        }
        return "Transient";
    }

    private static string GetPublishStrategy(INamedTypeSymbol requestType)
    {
        foreach (var attr in requestType.GetAttributes())
        {
            if (GetAttributeClassName(attr) == "PublishStrategyAttribute" && attr.ConstructorArguments.Length == 1)
            {
                var val = (int)attr.ConstructorArguments[0].Value!;
                return val switch
                {
                    1 => "Parallel",
                    2 => "SequentialAggregateExceptions",
                    _ => "Sequential"
                };
            }
        }
        return "Sequential";
    }

    private static void ValidateMissingHandlers(
        List<HandlerDefinition> handlers,
        Compilation compilation,
        IEnumerable<INamedTypeSymbol> requests,
        Action<DiagnosticInfo> reportDiagnostic,
        string diagnosticId)
    {
        var handledRequestTypes = new HashSet<string>(handlers.Select(h => h.RequestType), StringComparer.Ordinal);

        foreach (var req in requests)
        {
            var reqTypeStr = req.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (!handledRequestTypes.Contains(reqTypeStr))
            {
                var descriptor = diagnosticId == "ELM009" ? DiagnosticDescriptors.ELM009 : DiagnosticDescriptors.ELM001;
                reportDiagnostic(DiagnosticInfo.Create(
                    descriptor,
                    GetLocation(req, compilation),
                    req.ToDisplayString()));
            }
        }
    }

    private static void ValidateMissingNotificationHandlers(
        List<HandlerDefinition> handlers,
        Compilation compilation,
        IEnumerable<INamedTypeSymbol> requests,
        Action<DiagnosticInfo> reportDiagnostic)
    {
        var handledRequestTypes = new HashSet<string>(handlers.Select(h => h.RequestType), StringComparer.Ordinal);

        foreach (var req in requests)
        {
            var reqTypeStr = req.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (!handledRequestTypes.Contains(reqTypeStr))
            {
                reportDiagnostic(DiagnosticInfo.Create(
                    DiagnosticDescriptors.ELM006,
                    GetLocation(req, compilation),
                    req.ToDisplayString()));
            }
        }
    }

    private static void ValidateMissingStreamHandlers(
        List<HandlerDefinition> handlers,
        Compilation compilation,
        IEnumerable<INamedTypeSymbol> requests,
        Action<DiagnosticInfo> reportDiagnostic)
    {
        ValidateMissingHandlers(handlers, compilation, requests, reportDiagnostic, "ELM009");
    }

    private static List<INamedTypeSymbol> GetBehaviorsForHandler(
        INamedTypeSymbol handlerType,
        INamedTypeSymbol requestType,
        INamedTypeSymbol responseType,
        List<(INamedTypeSymbol Behavior, int Order)> globalBehaviors,
        Dictionary<string, (INamedTypeSymbol Symbol, string Lifetime)> allBehaviors,
        Action<DiagnosticInfo> reportDiagnostic)
    {
        var behaviors = new List<(INamedTypeSymbol Behavior, int Order)>();

        foreach (var gb in globalBehaviors)
        {
            var closed = CloseBehaviorType(gb.Behavior, requestType, responseType, reportDiagnostic);
            if (closed != null) behaviors.Add((closed, gb.Order));
        }

        foreach (var sb in GetSpecificBehaviors(requestType))
        {
            var closed = CloseBehaviorType(sb.Behavior, requestType, responseType, reportDiagnostic);
            if (closed != null) behaviors.Add((closed, sb.Order));
        }

        var sorted = behaviors.OrderBy(b => b.Order).ToList();

        // Detect ELM008: ordering conflict
        var groups = sorted.GroupBy(b => b.Order).Where(g => g.Count() > 1);
        foreach (var group in groups)
        {
            var conflictTypes = string.Join(", ", group.Select(b => b.Behavior.ToDisplayString()));
            reportDiagnostic(DiagnosticInfo.Create(
                DiagnosticDescriptors.ELM008,
                GetLocation(requestType),
                conflictTypes,
                group.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        var result = sorted.Select(b => b.Behavior).ToList();

        foreach (var b in result)
        {
            var key = b.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (!allBehaviors.ContainsKey(key))
            {
                var lifetime = GetLifetime(b);
                allBehaviors.Add(key, (b, lifetime));
            }
        }

        return result;
    }

    private static INamedTypeSymbol? CloseBehaviorType(
        INamedTypeSymbol behavior,
        INamedTypeSymbol request,
        INamedTypeSymbol response,
        Action<DiagnosticInfo> reportDiagnostic)
    {
        if (behavior.TypeParameters.Length > 0)
        {
            var original = behavior.OriginalDefinition;
            if (original.TypeParameters.Length == 2)
            {
                var substitutionMap = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(SymbolEqualityComparer.Default)
                {
                    [original.TypeParameters[0]] = request,
                    [original.TypeParameters[1]] = response
                };

                if (!SatisfiesTypeParameterConstraints(original.TypeParameters[0], request, substitutionMap) ||
                    !SatisfiesTypeParameterConstraints(original.TypeParameters[1], response, substitutionMap))
                {
                    return null;
                }

                return original.Construct(request, response);
            }
            else if (original.TypeParameters.Length == 1)
            {
                var substitutionMap = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(SymbolEqualityComparer.Default)
                {
                    [original.TypeParameters[0]] = request
                };

                if (!SatisfiesTypeParameterConstraints(original.TypeParameters[0], request, substitutionMap))
                {
                    return null;
                }

                return original.Construct(request);
            }
            else
            {
                reportDiagnostic(DiagnosticInfo.Create(
                    DiagnosticDescriptors.ELM007Request,
                    GetLocation(behavior),
                    behavior.ToDisplayString(),
                    original.TypeParameters.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                return null;
            }
        }
        else
        {
            if (behavior.AllInterfaces.Any(i => i.Name == "IPipelineBehavior"))
            {
                return behavior;
            }
            return null;
        }
    }

    private static INamedTypeSymbol? CloseNotificationBehaviorType(
        INamedTypeSymbol behavior,
        INamedTypeSymbol notification,
        bool isGlobal,
        Action<DiagnosticInfo> reportDiagnostic)
    {
        if (behavior.TypeParameters.Length > 0)
        {
            var original = behavior.OriginalDefinition;
            if (original.TypeParameters.Length == 1)
            {
                var substitutionMap = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(SymbolEqualityComparer.Default)
                {
                    [original.TypeParameters[0]] = notification
                };

                if (!SatisfiesTypeParameterConstraints(original.TypeParameters[0], notification, substitutionMap))
                {
                    return null;
                }

                return original.Construct(notification);
            }
            else
            {
                if (!isGlobal)
                {
                    reportDiagnostic(DiagnosticInfo.Create(
                        DiagnosticDescriptors.ELM007Notification,
                        GetLocation(behavior),
                        behavior.ToDisplayString(),
                        original.TypeParameters.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                }
                return null;
            }
        }
        else
        {
            if (behavior.AllInterfaces.Any(i => i.Name == "INotificationBehavior"))
            {
                return behavior;
            }
            return null;
        }
    }

    private static bool SatisfiesTypeParameterConstraints(
        ITypeParameterSymbol typeParameter,
        ITypeSymbol candidate,
        IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol> substitutionMap)
    {
        if (typeParameter.HasReferenceTypeConstraint && !candidate.IsReferenceType)
        {
            return false;
        }

        if ((typeParameter.HasValueTypeConstraint || typeParameter.HasUnmanagedTypeConstraint) && !candidate.IsValueType)
        {
            return false;
        }

        if (typeParameter.HasConstructorConstraint && !candidate.IsValueType)
        {
            if (candidate is not INamedTypeSymbol namedCandidate ||
                namedCandidate.IsAbstract ||
                !namedCandidate.InstanceConstructors.Any(c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0))
            {
                return false;
            }
        }

        foreach (var rawConstraint in typeParameter.ConstraintTypes)
        {
            var substitutedConstraint = SubstituteTypeParameters(rawConstraint, substitutionMap);
            if (!IsAssignableToConstraint(candidate, substitutedConstraint))
            {
                return false;
            }
        }

        return true;
    }

    private static ITypeSymbol SubstituteTypeParameters(
        ITypeSymbol typeSymbol,
        IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol> substitutionMap)
    {
        if (typeSymbol is ITypeParameterSymbol tp && substitutionMap.TryGetValue(tp, out var replacement))
        {
            return replacement;
        }

        if (typeSymbol is INamedTypeSymbol named && named.IsGenericType)
        {
            var args = named.TypeArguments;
            var substitutedArgs = new ITypeSymbol[args.Length];
            bool changed = false;
            for (int i = 0; i < args.Length; i++)
            {
                substitutedArgs[i] = SubstituteTypeParameters(args[i], substitutionMap);
                if (!SymbolEqualityComparer.Default.Equals(substitutedArgs[i], args[i]))
                {
                    changed = true;
                }
            }

            if (changed)
            {
                return named.OriginalDefinition.Construct(substitutedArgs);
            }
        }

        return typeSymbol;
    }

    private static bool IsAssignableToConstraint(ITypeSymbol candidate, ITypeSymbol constraint)
    {
        if (SymbolEqualityComparer.Default.Equals(candidate, constraint))
        {
            return true;
        }

        for (var baseType = candidate.BaseType; baseType != null; baseType = baseType.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(baseType, constraint))
            {
                return true;
            }
        }

        if (candidate.AllInterfaces.Contains(constraint, SymbolEqualityComparer.Default))
        {
            return true;
        }

        return false;
    }

    private static List<INamedTypeSymbol> GetBehaviorsForNotification(
        INamedTypeSymbol notificationType,
        List<(INamedTypeSymbol Behavior, int Order)> globalBehaviors,
        Dictionary<string, (INamedTypeSymbol Symbol, string Lifetime)> allBehaviors,
        Action<DiagnosticInfo> reportDiagnostic)
    {
        var behaviors = new List<(INamedTypeSymbol Behavior, int Order, bool IsGlobal)>();
        foreach (var gb in globalBehaviors)
        {
            behaviors.Add((gb.Behavior, gb.Order, true));
        }

        foreach (var sb in GetSpecificBehaviors(notificationType))
        {
            behaviors.Add((sb.Behavior, sb.Order, false));
        }

        var sorted = behaviors.OrderBy(b => b.Order).ToList();
        var result = new List<INamedTypeSymbol>();

        foreach (var b in sorted)
        {
            var closed = CloseNotificationBehaviorType(b.Behavior, notificationType, b.IsGlobal, reportDiagnostic);
            if (closed != null)
            {
                result.Add(closed);
                var key = closed.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                if (!allBehaviors.ContainsKey(key))
                {
                    var lifetime = GetLifetime(b.Behavior);
                    allBehaviors.Add(key, (closed, lifetime));
                }
            }
        }

        return result;
    }

    private static List<(INamedTypeSymbol Behavior, int Order)> GetGlobalBehaviors(Compilation compilation)
    {
        var behaviors = new List<(INamedTypeSymbol, int)>();
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (GetAttributeClassName(attribute) == "UseGlobalBehaviorAttribute" &&
                attribute.ConstructorArguments.ElementAtOrDefault(0).Value is INamedTypeSymbol behaviorType)
            {
                int order = attribute.ConstructorArguments.ElementAtOrDefault(1).Value is int o ? o : 0;
                behaviors.Add((behaviorType, order));
            }
        }
        return behaviors;
    }

    private static List<(INamedTypeSymbol Behavior, int Order)> GetSpecificBehaviors(INamedTypeSymbol requestType)
    {
        var behaviors = new List<(INamedTypeSymbol, int)>();
        foreach (var attribute in requestType.GetAttributes())
        {
            if (GetAttributeClassName(attribute) == "UseBehaviorAttribute" &&
                attribute.ConstructorArguments.ElementAtOrDefault(0).Value is INamedTypeSymbol behaviorType)
            {
                int order = attribute.ConstructorArguments.ElementAtOrDefault(1).Value is int o ? o : 0;
                behaviors.Add((behaviorType, order));
            }
        }
        return behaviors;
    }

    private static void ValidateSingleHandler(
        List<HandlerDefinition> handlers,
        List<INamedTypeSymbol> allTypes,
        Compilation compilation,
        Action<DiagnosticInfo> reportDiagnostic,
        string diagnosticId)
    {
        var grouped = handlers.GroupBy(h => h.RequestType, StringComparer.Ordinal);
        foreach (var group in grouped)
        {
            if (group.Count() > 1)
            {
                var reqTypeStr = group.Key;
                var reqTypeSymbol = allTypes.FirstOrDefault(t => t.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == reqTypeStr);
                var location = reqTypeSymbol != null ? GetLocation(reqTypeSymbol, compilation) : Location.None;
                var displayString = reqTypeSymbol != null ? reqTypeSymbol.ToDisplayString() : reqTypeStr;

                var descriptor = diagnosticId switch
                {
                    "ELM002" => DiagnosticDescriptors.ELM002,
                    "ELM003" => DiagnosticDescriptors.ELM003,
                    _ => DiagnosticDescriptors.ELM010
                };

                reportDiagnostic(DiagnosticInfo.Create(descriptor, location, displayString));
            }
        }
    }

    internal static void ValidateOpenGenericHandler(INamedTypeSymbol handlerType, Action<DiagnosticInfo> reportDiagnostic)
    {
        reportDiagnostic(DiagnosticInfo.Create(
            DiagnosticDescriptors.ELM005,
            GetLocation(handlerType),
            handlerType.ToDisplayString()));
    }

    private static bool ValidateStreamHandlerSignature(INamedTypeSymbol handlerType, INamedTypeSymbol reqType, INamedTypeSymbol resType, Action<DiagnosticInfo> reportDiagnostic)
    {
        var handleMethod = handlerType.GetMembers("Handle")
            .OfType<IMethodSymbol>()
            .FirstOrDefault(m =>
                m.Parameters.Length == 2 &&
                SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, reqType) &&
                m.Parameters[1].Type.Name == "CancellationToken" &&
                m.ReturnType.Name == "IAsyncEnumerable" &&
                ((INamedTypeSymbol)m.ReturnType).TypeArguments.Length == 1 &&
                SymbolEqualityComparer.Default.Equals(((INamedTypeSymbol)m.ReturnType).TypeArguments[0], resType)
            );

        if (handleMethod == null)
        {
            reportDiagnostic(DiagnosticInfo.Create(
                DiagnosticDescriptors.ELM011,
                GetLocation(handlerType),
                handlerType.ToDisplayString(),
                resType.Name,
                reqType.Name));
            return false;
        }
        return true;
    }

    private static List<INamedTypeSymbol> GetExternalTypes(Compilation compilation)
    {
        var externalTypes = new List<INamedTypeSymbol>();
        var visitedAssemblies = new HashSet<IAssemblySymbol>(SymbolEqualityComparer.Default);

        foreach (var attr in compilation.Assembly.GetAttributes())
        {
            if (GetAttributeClassName(attr) == "DiscoverHandlersAttribute" &&
                attr.ConstructorArguments.ElementAtOrDefault(0).Value is INamedTypeSymbol markerType &&
                markerType.ContainingAssembly is { } assembly &&
                visitedAssemblies.Add(assembly))
            {
                CollectTypes(assembly.GlobalNamespace, externalTypes);
            }
        }

        return externalTypes;
    }

    private static void CollectTypes(INamespaceSymbol namespaceSymbol, List<INamedTypeSymbol> collected)
    {
        foreach (var type in namespaceSymbol.GetTypeMembers())
        {
            if (type.AllInterfaces.Any(i => i.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator"))
            {
                collected.Add(type);
            }
            CollectTypes(type, collected);
        }

        foreach (var ns in namespaceSymbol.GetNamespaceMembers())
        {
            CollectTypes(ns, collected);
        }
    }

    private static void CollectTypes(INamedTypeSymbol parentType, List<INamedTypeSymbol> collected)
    {
        foreach (var nestedType in parentType.GetTypeMembers())
        {
            if (nestedType.AllInterfaces.Any(i => i.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator"))
            {
                collected.Add(nestedType);
            }
            CollectTypes(nestedType, collected);
        }
    }

    [ExcludeFromCodeCoverage]
    private static string? GetAttributeClassName(AttributeData attribute)
        => attribute.AttributeClass?.Name;

    [ExcludeFromCodeCoverage]
    private static string? GetContainingNamespace(ISymbol symbol)
        => symbol.ContainingNamespace?.ToDisplayString();

    private static EquatableArray<PropertyValidation> GetPropertyValidations(INamedTypeSymbol requestType)
    {
        var validations = new List<PropertyValidation>();

        var primaryCtorParams = requestType.InstanceConstructors
            .OrderByDescending(c => c.Parameters.Length)
            .FirstOrDefault()?.Parameters ?? System.Collections.Immutable.ImmutableArray<IParameterSymbol>.Empty;

        var properties = requestType.GetMembers().OfType<IPropertySymbol>();
        foreach (var prop in properties)
        {
            var propType = prop.Type.ToDisplayString();
            var propName = prop.Name;

            bool isGuid = prop.Type.ToDisplayString() == "System.Guid" || prop.Type.ToDisplayString() == "System.Guid?";
            bool hasLength = prop.Type.SpecialType == SpecialType.System_String ||
                             prop.Type.TypeKind == TypeKind.Array ||
                             prop.Type.GetMembers("Length").OfType<IPropertySymbol>().Any(p => p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic) ||
                             (prop.Type is INamedTypeSymbol lnts && lnts.OriginalDefinition.GetMembers("Length").OfType<IPropertySymbol>().Any(p => p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic));

            bool hasCount = prop.Type.GetMembers("Count").OfType<IPropertySymbol>().Any(p => p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic) ||
                            (prop.Type is INamedTypeSymbol cnts && cnts.OriginalDefinition.GetMembers("Count").OfType<IPropertySymbol>().Any(p => p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic)) ||
                            prop.Type.AllInterfaces.Any(i => i.Name == "ICollection" || i.Name == "IReadOnlyCollection") ||
                            prop.Type.Name.IndexOf("Stack", StringComparison.Ordinal) >= 0 ||
                            prop.Type.Name.IndexOf("Queue", StringComparison.Ordinal) >= 0 ||
                            prop.Type.Name.IndexOf("List", StringComparison.Ordinal) >= 0 ||
                            prop.Type.Name.IndexOf("Set", StringComparison.Ordinal) >= 0 ||
                            prop.Type.Name.IndexOf("Collection", StringComparison.Ordinal) >= 0 ||
                            prop.Type.Name.IndexOf("Dictionary", StringComparison.Ordinal) >= 0;

            var propAttrs = prop.GetAttributes().ToList();
            var matchingParam = primaryCtorParams.FirstOrDefault(p => string.Equals(p.Name, propName, StringComparison.Ordinal));
            if (matchingParam != null)
            {
                foreach (var paramAttr in matchingParam.GetAttributes())
                {
                    var paramAttrName = GetAttributeClassName(paramAttr);
                    if (!propAttrs.Any(a => GetAttributeClassName(a) == paramAttrName))
                    {
                        propAttrs.Add(paramAttr);
                    }
                }
            }

            foreach (var attr in propAttrs)
            {
                var attrName = GetAttributeClassName(attr);

                if (attrName == "ValidateNotNullAttribute")
                {
                    string? msg = GetErrorMessage(attr, 0);
                    validations.Add(new PropertyValidation(propName, propType, "NotNull", msg, 0, 0, 0, 0, null, isGuid, hasLength, hasCount));
                }
                else if (attrName == "ValidateNotEmptyAttribute")
                {
                    string? msg = GetErrorMessage(attr, 0);
                    validations.Add(new PropertyValidation(propName, propType, "NotEmpty", msg, 0, 0, 0, 0, null, isGuid, hasLength, hasCount));
                }
                else if (attrName == "ValidateRangeAttribute")
                {
                    double min = attr.ConstructorArguments.ElementAtOrDefault(0).Value is double d1 ? d1 : 0;
                    double max = attr.ConstructorArguments.ElementAtOrDefault(1).Value is double d2 ? d2 : 0;
                    string? msg = GetErrorMessage(attr, 2);
                    validations.Add(new PropertyValidation(propName, propType, "Range", msg, min, max, 0, 0, null, isGuid, hasLength, hasCount));
                }
                else if (attrName == "ValidateLengthAttribute")
                {
                    int min = attr.ConstructorArguments.ElementAtOrDefault(0).Value is int i1 ? i1 : 0;
                    int max = attr.ConstructorArguments.ElementAtOrDefault(1).Value is int i2 ? i2 : 0;
                    string? msg = GetErrorMessage(attr, 2);
                    validations.Add(new PropertyValidation(propName, propType, "Length", msg, 0, 0, min, max, null, isGuid, hasLength, hasCount));
                }
                else if (attrName == "ValidateRegexAttribute")
                {
                    string? pattern = attr.ConstructorArguments.ElementAtOrDefault(0).Value as string;
                    string? msg = GetErrorMessage(attr, 1);
                    validations.Add(new PropertyValidation(propName, propType, "Regex", msg, 0, 0, 0, 0, pattern, isGuid, hasLength, hasCount));
                }
            }
        }

        return new EquatableArray<PropertyValidation>(validations.ToArray());
    }

    private static string? GetErrorMessage(AttributeData attr, int ctorIndex)
    {
        if (attr.NamedArguments.FirstOrDefault(kv => kv.Key == "ErrorMessage").Value.Value is string namedMsg)
        {
            return namedMsg;
        }
        return attr.ConstructorArguments.ElementAtOrDefault(ctorIndex).Value as string;
    }

    [ExcludeFromCodeCoverage]
    private static Location GetLocation(ISymbol symbol, Compilation? compilation = null)
    {
        var syntaxRef = symbol.DeclaringSyntaxReferences.FirstOrDefault();
        if (syntaxRef != null && (compilation == null || compilation.ContainsSyntaxTree(syntaxRef.SyntaxTree)))
        {
            return syntaxRef.GetSyntax().GetLocation();
        }
        var loc = symbol.Locations.FirstOrDefault(l => l.IsInSource && l.SourceTree != null && (compilation == null || compilation.ContainsSyntaxTree(l.SourceTree)));
        return loc ?? Location.None;
    }
}
