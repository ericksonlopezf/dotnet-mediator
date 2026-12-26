// Copyright © Erickson Lopez. MIT License.
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mediator.Generator.Analyzers;

/// <summary>
/// Centralized diagnostic descriptors for the EricksonLopez.Mediator analyzer and generator suite.
/// Fixes DEFECT-GEN-05 by caching all descriptors in static readonly instances.
/// </summary>
public static class DiagnosticDescriptors
{
    private const string DesignCategory = "Design";
    private const string RulesBaseUrl = "https://github.com/ericksonlopezf/dotnet-mediator/blob/main/docs/rules/";

    /// <summary>ELM001: Handler Not Found.</summary>
    public static readonly DiagnosticDescriptor ELM001 = new(
        "ELM001",
        "Handler Not Found",
        "No handler found for {0}",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm001.md");

    /// <summary>ELM002: Multiple Command Handlers.</summary>
    public static readonly DiagnosticDescriptor ELM002 = new(
        "ELM002",
        "Multiple Handlers",
        "Multiple command handlers found for {0}",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm002.md");

    /// <summary>ELM003: Multiple Query Handlers.</summary>
    public static readonly DiagnosticDescriptor ELM003 = new(
        "ELM003",
        "Multiple Handlers",
        "Multiple query handlers found for {0}",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm003.md");

    /// <summary>ELM004: Invalid Command/Query Handler Signature.</summary>
    public static readonly DiagnosticDescriptor ELM004Handler = new(
        "ELM004",
        "Invalid Handler Signature",
        "Handler {0} must have a method 'ValueTask<{1}> Handle({2} command, CancellationToken cancellationToken)'.",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm004.md");

    /// <summary>ELM004: Invalid Notification Handler Signature.</summary>
    public static readonly DiagnosticDescriptor ELM004NotificationHandler = new(
        "ELM004",
        "Invalid Handler Signature",
        "Notification handler {0} must have a method 'ValueTask Handle({1} notification, CancellationToken cancellationToken)'.",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm004.md");

    /// <summary>ELM004: Invalid Behavior Signature.</summary>
    public static readonly DiagnosticDescriptor ELM004Behavior = new(
        "ELM004",
        "Invalid Behavior Signature",
        "Behavior {0} must have a method 'ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>'.",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm004.md");

    /// <summary>ELM005: Open Generic Handler Not Supported.</summary>
    public static readonly DiagnosticDescriptor ELM005 = new(
        "ELM005",
        "Open Generic Handler Not Supported",
        "Handler '{0}' is an open generic type and will NOT be registered by the source generator. Only concrete (closed) handler types are supported. Create a concrete handler that inherits from or wraps this generic handler if needed.",
        DesignCategory,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm005.md");

    /// <summary>ELM006: Notification Handler Not Found.</summary>
    public static readonly DiagnosticDescriptor ELM006 = new(
        "ELM006",
        "Notification Handler Not Found",
        "No handler found for notification {0}. It will be ignored when published.",
        DesignCategory,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm006.md");

    /// <summary>ELM007: Unsupported Open Generic Request Behavior.</summary>
    public static readonly DiagnosticDescriptor ELM007Request = new(
        "ELM007",
        "Unsupported Open Generic Behavior",
        "Behavior {0} has {1} type parameters. Only 2 are supported (TRequest, TResponse).",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm007.md");

    /// <summary>ELM007: Unsupported Open Generic Notification Behavior.</summary>
    public static readonly DiagnosticDescriptor ELM007Notification = new(
        "ELM007",
        "Unsupported Open Generic Behavior",
        "Behavior {0} has {1} type parameters. Only 1 is supported (TNotification) for notifications.",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm007.md");

    /// <summary>ELM008: Behavior Order Conflict.</summary>
    public static readonly DiagnosticDescriptor ELM008 = new(
        "ELM008",
        "Behavior Order Conflict",
        "Behaviors {0} have the same order ({1}). The execution order between them is not deterministic.",
        DesignCategory,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm008.md");

    /// <summary>ELM009: Stream Handler Not Found.</summary>
    public static readonly DiagnosticDescriptor ELM009 = new(
        "ELM009",
        "Stream Handler Not Found",
        "No stream handler found for {0}",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm009.md");

    /// <summary>ELM010: Multiple Stream Handlers.</summary>
    public static readonly DiagnosticDescriptor ELM010 = new(
        "ELM010",
        "Multiple Handlers",
        "Multiple stream handlers found for {0}",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm010.md");

    /// <summary>ELM011: Invalid Stream Handler Signature.</summary>
    public static readonly DiagnosticDescriptor ELM011 = new(
        "ELM011",
        "Invalid Stream Handler Signature",
        "Stream Handler {0} must have a method 'IAsyncEnumerable<{1}> Handle({2} request, CancellationToken cancellationToken)'.",
        DesignCategory,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm011.md");

    /// <summary>
    /// ELM012: Captive Scoped Dependency or Disposable Handler in StaticMediator.
    /// </summary>
    public static readonly DiagnosticDescriptor ELM012 = new(
        "ELM012",
        "Captive Scoped Dependency or Disposable Handler in StaticMediator",
        "Handler '{0}' registered with StaticMediator {1}. StaticMediator retains handlers as process-wide singletons and does not manage lifetimes, risking captive dependencies, concurrency crashes, or resource leaks.",
        DesignCategory,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm012.md",
        description: "StaticMediator stores handlers in static, process-wide concurrent dictionaries without service scope isolation or disposal lifecycle management. Registering handlers that implement IDisposable/IAsyncDisposable, inject DbContext instances, or depend on scoped services causes multi-tenant data leaks and concurrency collisions (BREAK-002).");

    /// <summary>
    /// ELM013: Message Contract Must Be Immutable.
    /// </summary>
    public static readonly DiagnosticDescriptor ELM013 = new(
        "ELM013",
        "Message Contract Must Be Immutable",
        "Message contract '{0}' is mutable: {1}. Message contracts implementing ICommand, IQuery, or INotification must be immutable to prevent in-flight state tampering.",
        DesignCategory,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm013.md",
        description: "Message contracts (ICommand<T>, IQuery<T>, INotification, IStreamRequest<T>) represent domain events and intents. They must be immutable (using readonly structs, positional records, or init-only properties) to guarantee thread safety and prevent in-flight payload tampering by pipeline behaviors (BREAK-010).");

    /// <summary>
    /// ELM014: Pipeline Behavior Registered in DI Without Matching [UseGlobalBehavior] Attribute.
    /// </summary>
    public static readonly DiagnosticDescriptor ELM014 = new(
        "ELM014",
        "Pipeline Behavior Registered in DI Without [UseGlobalBehavior]",
        "Open-generic pipeline behavior '{0}' is registered in IServiceCollection without a matching [assembly: UseGlobalBehavior(typeof({0}), order)] attribute, so GeneratedMediator will bypass it at runtime",
        DesignCategory,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RulesBaseUrl + "elm014.md",
        description: "When compile-time [UseGlobalBehavior] pipeline generation is active in an assembly, every open-generic IPipelineBehavior<,> registered in DI should also declare [assembly: UseGlobalBehavior] so GeneratedMediator invokes it.");
}
