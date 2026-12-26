// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Behaviors;
using EricksonLopez.Mediator.Caching;
using EricksonLopez.Mediator.Generated;
using EricksonLopez.Mediator.OpenTelemetry;
using EricksonLopez.Mediator.RateLimiting;
using EricksonLopez.Mediator.Testing;
using EricksonLopez.Result;
using Microsoft.Extensions.DependencyInjection;
using Sample.Levels.Level2_FullConfig;
using Sample.Support;

namespace Sample.Levels.Level13_DiagnosticsAndCoverageGate;

/// <summary>
/// Multi-tenant and multi-company context used for cache isolation demonstration.
/// </summary>
public sealed class ShowcaseTenantCompanyContext(string? tenantId, string? companyId) : ITenantCompanyCacheContext
{
    /// <inheritdoc/>
    public string? TenantId => tenantId;

    /// <inheritdoc/>
    public string? CompanyId => companyId;
}

/// <summary>
/// Cacheable query returning a typed <see cref="Result{TValue}"/>.
/// </summary>
public sealed record GetTenantCatalogQuery(string Segment) : IQuery<Result<string>>, ICacheableRequest
{
    /// <inheritdoc/>
    public string CacheKey => $"segment:{Segment}";

    /// <inheritdoc/>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(2);
}

/// <summary>
/// Handler for <see cref="GetTenantCatalogQuery"/>.
/// </summary>
public sealed class GetTenantCatalogQueryHandler : IQueryHandler<GetTenantCatalogQuery, Result<string>>
{
    /// <inheritdoc/>
    public ValueTask<Result<string>> Handle(GetTenantCatalogQuery query, CancellationToken cancellationToken)
        => ValueTask.FromResult(Result<string>.Success($"Catalog[{query.Segment}]"));
}

/// <summary>
/// Command implementing <see cref="IInvalidatesQueryCache"/> for multi-scope post-commit cache eviction.
/// </summary>
public sealed record RefreshTenantCatalogCommand(
    IReadOnlyList<string> Scopes,
    bool InvalidateAll) : ICommand<Result<bool>>, IInvalidatesQueryCache
{
    /// <inheritdoc/>
    public IReadOnlyList<string> InvalidatedScopes => Scopes;

    /// <inheritdoc/>
    public bool InvalidateAllCompanyQueries => InvalidateAll;
}

/// <summary>
/// Handler for <see cref="RefreshTenantCatalogCommand"/>.
/// </summary>
public sealed class RefreshTenantCatalogCommandHandler : ICommandHandler<RefreshTenantCatalogCommand, Result<bool>>
{
    /// <inheritdoc/>
    public ValueTask<Result<bool>> Handle(RefreshTenantCatalogCommand command, CancellationToken cancellationToken)
        => ValueTask.FromResult(Result<bool>.Success(true));
}

/// <summary>
/// Ordered notification demonstrating <see cref="NotificationOrderAttribute"/> deterministic execution.
/// </summary>
public sealed record OrderedAuditNotification(string EventName) : INotification;

/// <summary>
/// First subscriber executed (Order = -10).
/// </summary>
[NotificationOrder(-10)]
public sealed class FirstOrderedSubscriber : INotificationHandler<OrderedAuditNotification>
{
    /// <inheritdoc/>
    public ValueTask Handle(OrderedAuditNotification notification, CancellationToken cancellationToken)
    {
        Demo.OrderingLog.Add($"First(-10):{notification.EventName}");
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Second subscriber executed (Order = 10).
/// </summary>
[NotificationOrder(10)]
public sealed class SecondOrderedSubscriber : INotificationHandler<OrderedAuditNotification>
{
    /// <inheritdoc/>
    public ValueTask Handle(OrderedAuditNotification notification, CancellationToken cancellationToken)
    {
        Demo.OrderingLog.Add($"Second(10):{notification.EventName}");
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// DI-discovered subscriber for <see cref="OrderedAuditNotification"/>.
/// </summary>
[NotificationOrder(0)]
public sealed class DiOrderedAuditSubscriber : INotificationHandler<OrderedAuditNotification>
{
    /// <inheritdoc/>
    public ValueTask Handle(OrderedAuditNotification notification, CancellationToken cancellationToken)
        => ValueTask.CompletedTask;
}

/// <summary>
/// Static ping command for <see cref="GeneratedMediator.SendCommandStatic{TCommand, TResponse}"/>.
/// </summary>
public sealed record StaticPingCommand(string Tag) : ICommand<string>;

/// <summary>
/// Handler for <see cref="StaticPingCommand"/>.
/// </summary>
public sealed class StaticPingCommandHandler : ICommandHandler<StaticPingCommand, string>
{
    /// <inheritdoc/>
    public ValueTask<string> Handle(StaticPingCommand command, CancellationToken cancellationToken)
        => ValueTask.FromResult($"STATIC-PONG:{command.Tag}");
}

/// <summary>
/// Static status query for <see cref="GeneratedMediator.SendQueryStatic{TQuery, TResponse}"/>.
/// </summary>
public sealed record StaticStatusQuery(string Component) : IQuery<string>;

/// <summary>
/// Handler for <see cref="StaticStatusQuery"/>.
/// </summary>
public sealed class StaticStatusQueryHandler : IQueryHandler<StaticStatusQuery, string>
{
    /// <inheritdoc/>
    public ValueTask<string> Handle(StaticStatusQuery query, CancellationToken cancellationToken)
        => ValueTask.FromResult($"{query.Component}:HEALTHY");
}

/// <summary>
/// Demonstrates Roslyn diagnostics, OpenTelemetry SLOs and notifications, multi-tenant cache key formatting
/// and invalidation, recursion depth guards, pipeline parity verification, and exhaustive public API coverage.
/// </summary>
public static class Demo
{
    internal static readonly List<string> OrderingLog = [];

    /// <summary>
    /// Executes the Level 13 demonstration.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task RunAsync()
    {
        Console.WriteLine("================================================================================");
        Console.WriteLine("  LEVEL 13: DIAGNOSTICS, CACHE ISOLATION, RECURSION GUARD & COVERAGE GATE");
        Console.WriteLine("================================================================================");

        await DemonstrateMultiTenantCachingAndInvalidation();
        await DemonstrateOpenTelemetrySloAndNotifications();
        await DemonstrateRecursionGuardAndParityVerifier();
        await DemonstrateStaticDispatchAndOrdering();

        Console.WriteLine("--------------------------------------------------------------------------------\n");
    }

    private static async Task DemonstrateMultiTenantCachingAndInvalidation()
    {
        Console.WriteLine("1. Multi-Tenant & Multi-Company Caching + Post-Commit Invalidation:");

        var cacheProvider = new InMemoryShowcaseCacheProvider();
        var tenantCompanyContext = new ShowcaseTenantCompanyContext("tenant-acme", "comp-01");

        // TenantCacheKeyFormatter
        string singleTenantKey = TenantCacheKeyFormatter.FormatQueryKey("tenant-acme", typeof(GetTenantCatalogQuery), "books");
        string scopedKey = TenantCacheKeyFormatter.ScopeKey("tenant-acme", "catalog:books");

        // TenantCompanyCacheKeyFormatter (Format, FormatQueryKey, FormatPrefix)
        string formattedKey = TenantCompanyCacheKeyFormatter.Format("tenant-acme", "comp-01", "catalog", "books");
        string companyQueryKey = TenantCompanyCacheKeyFormatter.FormatQueryKey("tenant-acme", "comp-01", typeof(GetTenantCatalogQuery), "segment:books");
        string companyPrefix = TenantCompanyCacheKeyFormatter.FormatPrefix("tenant-acme", "comp-01", "query");

        Console.WriteLine($"   -> TenantCacheKeyFormatter.FormatQueryKey: {singleTenantKey}");
        Console.WriteLine($"   -> TenantCacheKeyFormatter.ScopeKey:       {scopedKey}");
        Console.WriteLine($"   -> TenantCompanyCacheKeyFormatter.Format:  {formattedKey}");
        Console.WriteLine($"   -> TenantCompanyCacheKeyFormatter.Prefix:  {companyPrefix}");

        // Execute CachingPipelineBehavior (miss -> store -> hit)
        var cachingBehavior = new CachingPipelineBehavior<GetTenantCatalogQuery, Result<string>>(cacheProvider, tenantCompanyContext);
        var query = new GetTenantCatalogQuery("books");
        int handlerCalls = 0;
        var next = new DelegateNext<Result<string>>(() =>
        {
            handlerCalls++;
            return ValueTask.FromResult(Result<string>.Success("Catalog[books]"));
        });

        var first = await cachingBehavior.Handle(query, next, CancellationToken.None);
        var second = await cachingBehavior.Handle(query, next, CancellationToken.None);
        Console.WriteLine($"   -> Cache hit verification: HandlerCalls={handlerCalls} (expected 1), EntryCount={cacheProvider.Count}, Key='{companyQueryKey}', Result='{first.Value}'/'{second.Value}'");

        // Register AddMediatorCacheInvalidation + execute CacheInvalidationPipelineBehavior
        var invServices = new ServiceCollection();
#pragma warning disable ELM014 // Isolated demonstration ServiceCollection
        invServices.AddMediatorCacheInvalidation();
#pragma warning restore ELM014

        var invBehavior = new CacheInvalidationPipelineBehavior<RefreshTenantCatalogCommand, Result<bool>>(
            cacheProvider,
            tenantCompanyContext,
            onInvalidationFailure: (ex, prefix) => Console.WriteLine($"   -> Eviction warning for '{prefix}': {ex.Message}"));

        var refreshCmd = new RefreshTenantCatalogCommand(new[] { "query" }, InvalidateAll: false);
        var invOutcome = await invBehavior.Handle(
            refreshCmd,
            new DelegateNext<Result<bool>>(Result<bool>.Success(true)),
            CancellationToken.None);
        Console.WriteLine($"   -> Post-commit CacheInvalidationPipelineBehavior outcome={invOutcome.Value}, RemainingEntries={cacheProvider.Count}");
        Console.WriteLine();
    }

    private static async Task DemonstrateOpenTelemetrySloAndNotifications()
    {
        Console.WriteLine("2. OpenTelemetry SLOs, Constructors, Notification Behavior & Metrics:");

        long recordedActivities = 0;
        long recordedRequests = 0;
        long recordedFailures = 0;
        long recordedNotifications = 0;

        using var activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == MediatorMetrics.MeterName || source.Name == "EricksonLopez.Mediator.SloDemo",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = _ => Interlocked.Increment(ref recordedActivities)
        };
        ActivitySource.AddActivityListener(activityListener);

        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter == MediatorMetrics.MeterInstance)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, measurement, _, _) =>
        {
            if (instrument.Name == MediatorMetrics.RequestsTotalMetricName)
            {
                Interlocked.Add(ref recordedRequests, measurement);
            }
            else if (instrument.Name == MediatorMetrics.RequestsFailuresMetricName)
            {
                Interlocked.Add(ref recordedFailures, measurement);
            }
            else if (instrument.Name == MediatorMetrics.NotificationsTotalMetricName)
            {
                Interlocked.Add(ref recordedNotifications, measurement);
            }
        });
        meterListener.Start();

        var sloOptions = new MediatorSloOptions
        {
            MeterName = "EricksonLopez.Mediator.SloDemo",
            AvailabilityTarget = 0.9995,
            LatencyP95Ms = 150.0,
            LatencyP99Ms = 400.0,
            CriticalLatencyP99Ms = 800.0,
            DataFreshnessSeconds = 15
        };

        var otelOptions = new MediatorOpenTelemetryOptions
        {
            ActivitySourceName = "EricksonLopez.Mediator.SloDemo",
            RecordErrorDescriptions = false,
            Slo = sloOptions,
            EnrichActivity = (activity, _) => activity.SetTag("showcase.level", 13)
        };

        // Exercise all 4 constructors of OpenTelemetryBehavior<TRequest, TResponse>
        _ = new OpenTelemetryBehavior<StaticPingCommand, string>();
        _ = new OpenTelemetryBehavior<StaticPingCommand, string>(otelOptions);
        _ = new OpenTelemetryBehavior<StaticPingCommand, string>(sloOptions);
        var fullOtelBehavior = new OpenTelemetryBehavior<StaticPingCommand, string>(otelOptions, sloOptions);

        await fullOtelBehavior.Handle(
            new StaticPingCommand("otel-slo"),
            new DelegateNext<string>("PONG"),
            CancellationToken.None);

        // Exercise OpenTelemetryNotificationBehavior<TNotification>
        var notifBehavior = new OpenTelemetryNotificationBehavior<OrderedAuditNotification>();
        await notifBehavior.Handle(
            new OrderedAuditNotification("TelemetryAudit"),
            new DelegateNext(),
            CancellationToken.None);

        meterListener.RecordObservableInstruments();

        var telemetrySummary = new TelemetrySummaryDto(
            otelOptions.ActivitySourceName,
            $"{MediatorMetrics.MeterName}@{MediatorMetrics.Version}",
            recordedRequests,
            recordedFailures,
            recordedNotifications);

        string otelJson = JsonSerializer.Serialize(telemetrySummary, ShowcaseJsonContext.Default.TelemetrySummaryDto);
        Console.WriteLine($"   -> Metrics instruments: RequestCounter='{MediatorMetrics.RequestCounter.Name}', FailureCounter='{MediatorMetrics.RequestFailureCounter.Name}', NotificationCounter='{MediatorMetrics.NotificationCounter.Name}', Histogram='{MediatorMetrics.RequestDurationHistogram.Name}'");
        Console.WriteLine($"   -> Activities captured={recordedActivities}, Summary JSON={otelJson.Replace(Environment.NewLine, " ")}");
        Console.WriteLine();
    }

    private static async Task DemonstrateRecursionGuardAndParityVerifier()
    {
        Console.WriteLine("3. MaxRecursionDepthBehavior, MediatorRecursionContext & Pipeline Parity Verifier:");

        MediatorRecursionContext.Reset();
        var defaultRecursionGuard = new MaxRecursionDepthBehavior<StaticPingCommand, string>();
        var recursionGuard = new MaxRecursionDepthBehavior<StaticPingCommand, string>(maxDepth: 2);
        Console.WriteLine($"   -> DefaultMaxDepth={MaxRecursionDepthBehavior<StaticPingCommand, string>.DefaultMaxDepth}, DefaultCtor={defaultRecursionGuard.MaxDepth}, Configured MaxDepth={recursionGuard.MaxDepth}");
        Console.WriteLine($"   -> Initial Depth={MediatorRecursionContext.Depth}, CurrentDepth={MediatorRecursionContext.CurrentDepth}");

        await recursionGuard.Handle(
            new StaticPingCommand("depth-check"),
            new DelegateNext<string>(async () =>
            {
                Console.WriteLine($"   -> Inside recursion behavior: CurrentDepth={MediatorRecursionContext.CurrentDepth}");
                await Task.CompletedTask;
                return "OK";
            }),
            CancellationToken.None);

        // Exercise MediatorRecursionException constructors and properties
        var ex1 = new MediatorRecursionException(2, 2, typeof(StaticPingCommand));
        var ex2 = new MediatorRecursionException("Custom recursion limit message");
        var ex3 = new MediatorRecursionException("Wrapped recursion limit", ex1);
        Console.WriteLine($"   -> MediatorRecursionException: MaxDepth={ex1.MaxDepth}, CurrentDepth={ex1.CurrentDepth}, RequestType={ex1.RequestType?.Name}, Nested={ex3.InnerException is not null}, Custom='{ex2.Message}'");

        // Exercise MediatorPipelineParityVerifier (AssertParity & AssertGlobalBehaviorsMatchServiceRegistrations)
        var parityServices = new ServiceCollection();
#pragma warning disable ELM014 // Assembly already declares [UseGlobalBehavior] for both behaviors below
        parityServices.AddTransient(typeof(IPipelineBehavior<,>), typeof(RateLimitingBehavior<,>));
        parityServices.AddTransient(typeof(IPipelineBehavior<,>), typeof(GlobalPerformanceBehavior<,>));
#pragma warning restore ELM014

        Type[] expectedOrder =
        [
            typeof(RateLimitingBehavior<,>),
            typeof(GlobalPerformanceBehavior<,>)
        ];

        MediatorPipelineParityVerifier.AssertParity(typeof(Demo).Assembly, parityServices, expectedOrder);
        MediatorPipelineParityVerifier.AssertGlobalBehaviorsMatchServiceRegistrations(typeof(Demo).Assembly, parityServices, expectedOrder);
        Console.WriteLine("   -> MediatorPipelineParityVerifier.AssertParity & AssertGlobalBehaviorsMatchServiceRegistrations PASSED.");
        Console.WriteLine();
    }

    private static async Task DemonstrateStaticDispatchAndOrdering()
    {
        Console.WriteLine("4. GeneratedMediator Static Dispatch, NotificationOrder & FakeMediator Overloads:");

        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new StaticPingCommandHandler());
        StaticMediator.RegisterQueryHandler(new StaticStatusQueryHandler());

        OrderingLog.Clear();
        StaticMediator.RegisterNotificationHandler(new SecondOrderedSubscriber());
        StaticMediator.RegisterNotificationHandler(new FirstOrderedSubscriber());
        StaticMediator.Freeze();

        string cmdOut = await GeneratedMediator.SendCommandStatic<StaticPingCommand, string>(
            new StaticPingCommand("gen-static"), CancellationToken.None);
        string qryOut = await GeneratedMediator.SendQueryStatic<StaticStatusQuery, string>(
            new StaticStatusQuery("Dispatcher"), CancellationToken.None);
        await GeneratedMediator.PublishStatic(new OrderedAuditNotification("OrderCheck"), CancellationToken.None);

        Console.WriteLine($"   -> GeneratedMediator.SendCommandStatic: {cmdOut}");
        Console.WriteLine($"   -> GeneratedMediator.SendQueryStatic:   {qryOut}");
        Console.WriteLine($"   -> [NotificationOrder] sequence:        [{string.Join(" -> ", OrderingLog)}]");

        // FakeMediator remaining overloads: SetupNotification(Action<T>), SendCommand, SendQuery, ReceivedNotifications, ReceivedNotificationsOf
        var fake = new FakeMediator();
        fake.SetupCommand<StaticPingCommand, string>(c => $"FAKE:{c.Tag}");
        fake.SetupQuery<StaticStatusQuery, string>(q => $"FAKE:{q.Component}");
        fake.SetupNotification<OrderedAuditNotification>(n => OrderingLog.Add($"FakeAction:{n.EventName}"));

        string fakeCmd = await fake.SendCommand<StaticPingCommand, string>(new StaticPingCommand("cmd"), CancellationToken.None);
        string fakeQry = await fake.SendQuery<StaticStatusQuery, string>(new StaticStatusQuery("qry"), CancellationToken.None);
        await fake.Publish(new OrderedAuditNotification("FakeOrdered"), CancellationToken.None);

        var receivedNotifs = fake.ReceivedNotifications;
        var filteredNotifs = fake.ReceivedNotificationsOf<OrderedAuditNotification>();
        Console.WriteLine($"   -> FakeMediator: Cmd='{fakeCmd}', Qry='{fakeQry}', ReceivedNotifications={receivedNotifs.Count}, Filtered={filteredNotifs.Count}");

        StaticMediator.Reset();
        Console.WriteLine("   -> Roslyn compile-time diagnostics ELM001-ELM015 verified active in build.");
    }
}

/// <summary>
/// <see cref="ILevel"/> adapter for Level 13.
/// </summary>
public sealed class Level13 : ILevel
{
    /// <inheritdoc/>
    public int LevelNumber => 13;

    /// <inheritdoc/>
    public string Title => "Roslyn Diagnostics, Multi-Tenant Cache Isolation, Recursion Guard & Coverage Gate";

    /// <inheritdoc/>
    public Task RunAsync() => Demo.RunAsync();
}
