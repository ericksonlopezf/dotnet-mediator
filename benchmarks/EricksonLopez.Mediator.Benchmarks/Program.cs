// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Generated;
using Microsoft.Extensions.DependencyInjection;

namespace EricksonLopez.Mediator.Benchmarks;


/// <summary>
/// Represents a basic ping command used to measure baseline mediator dispatch latency.
/// </summary>
public class PingCommand : ICommand<string> { }

/// <summary>
/// Handles execution of the <see cref="PingCommand"/> with a static response.
/// </summary>
[ServiceLifetime(HandlerLifetime.Singleton)]
public class PingCommandHandler : ICommandHandler<PingCommand, string>
{
    /// <summary>
    /// Executes the ping command.
    /// </summary>
    /// <param name="command">The command instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value task containing the result string.</returns>
    public ValueTask<string> Handle(PingCommand command, CancellationToken cancellationToken) => new("Pong");
}

/// <summary>
/// Represents a ping command configured with a single pipeline behavior.
/// </summary>
[UseBehavior(typeof(Logging1Behavior))]
public class PingWithOneBehaviorCommand : ICommand<string> { }

/// <summary>
/// Handles execution of the <see cref="PingWithOneBehaviorCommand"/>.
/// </summary>
[ServiceLifetime(HandlerLifetime.Singleton)]
public class PingWithOneBehaviorCommandHandler : ICommandHandler<PingWithOneBehaviorCommand, string>
{
    /// <summary>
    /// Executes the single-behavior ping command.
    /// </summary>
    /// <param name="command">The command instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value task containing the result string.</returns>
    public ValueTask<string> Handle(PingWithOneBehaviorCommand command, CancellationToken cancellationToken) => new("Pong");
}

/// <summary>
/// Represents a ping command configured with five pipeline behaviors to measure pipeline overhead.
/// </summary>
[UseBehavior(typeof(BenchB5), 5)]
[UseBehavior(typeof(BenchB4), 4)]
[UseBehavior(typeof(BenchB3), 3)]
[UseBehavior(typeof(BenchB2), 2)]
[UseBehavior(typeof(BenchB1), 1)]
public class PingWithFiveBehaviorsCommand : ICommand<string> { }

/// <summary>
/// Handles execution of the <see cref="PingWithFiveBehaviorsCommand"/>.
/// </summary>
[ServiceLifetime(HandlerLifetime.Singleton)]
public class PingWithFiveBehaviorsCommandHandler : ICommandHandler<PingWithFiveBehaviorsCommand, string>
{
    /// <summary>
    /// Executes the five-behavior ping command.
    /// </summary>
    /// <param name="command">The command instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value task containing the result string.</returns>
    public ValueTask<string> Handle(PingWithFiveBehaviorsCommand command, CancellationToken cancellationToken) => new("Pong");
}

/// <summary>
/// Represents a ping query evaluating mediator query dispatch pipelines.
/// </summary>
public class GetPingQuery : IQuery<string> { }

/// <summary>
/// Handles execution of the <see cref="GetPingQuery"/>.
/// </summary>
[ServiceLifetime(HandlerLifetime.Singleton)]
public class GetPingQueryHandler : IQueryHandler<GetPingQuery, string>
{
    /// <summary>
    /// Executes the ping query.
    /// </summary>
    /// <param name="query">The query instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value task containing the result string.</returns>
    public ValueTask<string> Handle(GetPingQuery query, CancellationToken cancellationToken) => new("Pong");
}

/// <summary>
/// Represents an integration notification dispatched to a single handler.
/// </summary>
public class MyNotification : INotification { }

/// <summary>
/// Handles execution of the <see cref="MyNotification"/>.
/// </summary>
public class MyNotificationHandler1 : INotificationHandler<MyNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(MyNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Represents an integration notification dispatched to multiple handlers.
/// </summary>
public class ManyNotification : INotification { }

/// <summary>
/// Handles execution of the <see cref="ManyNotification"/> for the first subscriber.
/// </summary>
public class ManyNotificationHandler1 : INotificationHandler<ManyNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ManyNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Handles execution of the <see cref="ManyNotification"/> for the second subscriber.
/// </summary>
public class ManyNotificationHandler2 : INotificationHandler<ManyNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ManyNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Handles execution of the <see cref="ManyNotification"/> for the third subscriber.
/// </summary>
public class ManyNotificationHandler3 : INotificationHandler<ManyNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ManyNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Handles execution of the <see cref="ManyNotification"/> for the fourth subscriber.
/// </summary>
public class ManyNotificationHandler4 : INotificationHandler<ManyNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ManyNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Handles execution of the <see cref="ManyNotification"/> for the fifth subscriber.
/// </summary>
public class ManyNotificationHandler5 : INotificationHandler<ManyNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ManyNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Represents a notification configured with parallel publish strategy.
/// </summary>
[PublishStrategy(PublishStrategy.Parallel)]
public class ParallelNotification : INotification { }

/// <summary>
/// Handles execution of the parallel notification for the first subscriber.
/// </summary>
public class ParallelNotificationHandler1 : INotificationHandler<ParallelNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ParallelNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Handles execution of the parallel notification for the second subscriber.
/// </summary>
public class ParallelNotificationHandler2 : INotificationHandler<ParallelNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ParallelNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Handles execution of the parallel notification for the third subscriber.
/// </summary>
public class ParallelNotificationHandler3 : INotificationHandler<ParallelNotification>
{
    /// <summary>
    /// Executes the notification handler.
    /// </summary>
    /// <param name="notification">The notification instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A completed value task.</returns>
    public ValueTask Handle(ParallelNotification notification, CancellationToken cancellationToken) => default;
}

/// <summary>
/// Represents an outer command evaluated in nested mediator dispatch scenarios.
/// </summary>
public class OuterCommand : ICommand<string> { }

/// <summary>
/// Handles execution of the outer command by dispatching an inner <see cref="PingCommand"/>.
/// </summary>
[ServiceLifetime(HandlerLifetime.Scoped)]
public class OuterCommandHandler : ICommandHandler<OuterCommand, string>
{
    private readonly IMediator _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="OuterCommandHandler"/> class.
    /// </summary>
    /// <param name="mediator">The mediator instance to use for nested dispatch.</param>
    public OuterCommandHandler(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Executes the outer command handler.
    /// </summary>
    /// <param name="command">The command instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the nested execution result string.</returns>
    public async ValueTask<string> Handle(OuterCommand command, CancellationToken cancellationToken)
    {
        return await _mediator.Send(new PingCommand(), cancellationToken);
    }
}


/// <summary>
/// Provides a pipeline behavior step for single-behavior benchmark scenarios.
/// </summary>
public class Logging1Behavior : IPipelineBehavior<PingWithOneBehaviorCommand, string>
{
    /// <summary>
    /// Executes the pipeline behavior.
    /// </summary>
    /// <typeparam name="TNext">The delegate continuation type.</typeparam>
    /// <param name="request">The incoming command request.</param>
    /// <param name="next">The next continuation delegate in the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the execution result string.</returns>
    public async ValueTask<string> Handle<TNext>(PingWithOneBehaviorCommand request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<string>
        => await next.InvokeAsync();
}

/// <summary>
/// Provides the first pipeline behavior step in five-behavior benchmark scenarios.
/// </summary>
public class BenchB1 : IPipelineBehavior<PingWithFiveBehaviorsCommand, string>
{
    /// <summary>
    /// Executes the pipeline behavior.
    /// </summary>
    /// <typeparam name="TNext">The delegate continuation type.</typeparam>
    /// <param name="request">The incoming command request.</param>
    /// <param name="next">The next continuation delegate in the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the execution result string.</returns>
    public async ValueTask<string> Handle<TNext>(PingWithFiveBehaviorsCommand request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<string> => await next.InvokeAsync();
}

/// <summary>
/// Provides the second pipeline behavior step in five-behavior benchmark scenarios.
/// </summary>
public class BenchB2 : IPipelineBehavior<PingWithFiveBehaviorsCommand, string>
{
    /// <summary>
    /// Executes the pipeline behavior.
    /// </summary>
    /// <typeparam name="TNext">The delegate continuation type.</typeparam>
    /// <param name="request">The incoming command request.</param>
    /// <param name="next">The next continuation delegate in the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the execution result string.</returns>
    public async ValueTask<string> Handle<TNext>(PingWithFiveBehaviorsCommand request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<string> => await next.InvokeAsync();
}

/// <summary>
/// Provides the third pipeline behavior step in five-behavior benchmark scenarios.
/// </summary>
public class BenchB3 : IPipelineBehavior<PingWithFiveBehaviorsCommand, string>
{
    /// <summary>
    /// Executes the pipeline behavior.
    /// </summary>
    /// <typeparam name="TNext">The delegate continuation type.</typeparam>
    /// <param name="request">The incoming command request.</param>
    /// <param name="next">The next continuation delegate in the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the execution result string.</returns>
    public async ValueTask<string> Handle<TNext>(PingWithFiveBehaviorsCommand request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<string> => await next.InvokeAsync();
}

/// <summary>
/// Provides the fourth pipeline behavior step in five-behavior benchmark scenarios.
/// </summary>
public class BenchB4 : IPipelineBehavior<PingWithFiveBehaviorsCommand, string>
{
    /// <summary>
    /// Executes the pipeline behavior.
    /// </summary>
    /// <typeparam name="TNext">The delegate continuation type.</typeparam>
    /// <param name="request">The incoming command request.</param>
    /// <param name="next">The next continuation delegate in the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the execution result string.</returns>
    public async ValueTask<string> Handle<TNext>(PingWithFiveBehaviorsCommand request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<string> => await next.InvokeAsync();
}

/// <summary>
/// Provides the fifth pipeline behavior step in five-behavior benchmark scenarios.
/// </summary>
public class BenchB5 : IPipelineBehavior<PingWithFiveBehaviorsCommand, string>
{
    /// <summary>
    /// Executes the pipeline behavior.
    /// </summary>
    /// <typeparam name="TNext">The delegate continuation type.</typeparam>
    /// <param name="request">The incoming command request.</param>
    /// <param name="next">The next continuation delegate in the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the execution result string.</returns>
    public async ValueTask<string> Handle<TNext>(PingWithFiveBehaviorsCommand request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<string> => await next.InvokeAsync();
}


/// <summary>
/// Provides direct handler execution bypassing DI and pipeline infrastructure for baseline benchmarking.
/// </summary>
public class DirectPingCommandHandler
{
    /// <summary>
    /// Executes direct handling of the ping command.
    /// </summary>
    /// <param name="command">The command instance to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value task containing the result string.</returns>
    public ValueTask<string> Handle(PingCommand command, CancellationToken cancellationToken) => new("Pong");
}


/// <summary>
/// Benchmarks mediator dispatch latency, allocation overhead, pipeline behavior scaling, and publish strategies.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class MediatorBenchmarks
{
    private ServiceProvider _serviceProvider = null!;
    private IServiceScope _scope = null!;
    private IMediator _mediator = null!;
    private readonly PingCommand _pingCommand = new();
    private readonly GetPingQuery _getPingQuery = new();
    private readonly PingWithOneBehaviorCommand _oneBehaviorCommand = new();
    private readonly PingWithFiveBehaviorsCommand _fiveBehaviorsCommand = new();
    private readonly MyNotification _notification = new();
    private readonly ManyNotification _manyNotification = new();
    private readonly ParallelNotification _parallelNotification = new();
    private readonly OuterCommand _outerCommand = new();
    private readonly DirectPingCommandHandler _directHandler = new();

    /// <summary>
    /// Configures the dependency injection container and mediator services for the benchmark suite.
    /// Resolves <see cref="IMediator"/> from an active <see cref="IServiceScope"/> per ADR-037.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        var services = new ServiceCollection();
        services.AddEricksonLopezMediator();
        // Register behavior dependencies as singleton for benchmark stability
        services.AddSingleton<Logging1Behavior>();
        services.AddSingleton<BenchB1>();
        services.AddSingleton<BenchB2>();
        services.AddSingleton<BenchB3>();
        services.AddSingleton<BenchB4>();
        services.AddSingleton<BenchB5>();
        _serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
        _scope = _serviceProvider.CreateScope();
        _mediator = _scope.ServiceProvider.GetRequiredService<IMediator>();
    }

    /// <summary>
    /// Disposes the benchmark service scope and root service provider.
    /// </summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _scope?.Dispose();
        _serviceProvider?.Dispose();
    }

    /// <summary>
    /// Executes direct method invocation as baseline reference.
    /// </summary>
    /// <returns>A value task containing the direct call result string.</returns>
    [Benchmark(Baseline = true)]
    public ValueTask<string> DirectCall()
        => _directHandler.Handle(_pingCommand, CancellationToken.None);

    /// <summary>
    /// Executes command dispatch without pipeline behaviors.
    /// </summary>
    /// <returns>A value task containing the command result string.</returns>
    [Benchmark]
    public ValueTask<string> SendCommand_NoBehaviors()
        => _mediator.Send(_pingCommand, CancellationToken.None);

    /// <summary>
    /// Executes query dispatch without pipeline behaviors.
    /// </summary>
    /// <returns>A value task containing the query result string.</returns>
    [Benchmark]
    public ValueTask<string> SendQuery_NoBehaviors()
        => _mediator.Send(_getPingQuery, CancellationToken.None);

    /// <summary>
    /// Executes command dispatch through a single pipeline behavior.
    /// </summary>
    /// <returns>A value task containing the command result string.</returns>
    [Benchmark]
    public ValueTask<string> SendCommand_OneBehavior()
        => _mediator.Send(_oneBehaviorCommand, CancellationToken.None);

    /// <summary>
    /// Executes command dispatch through five pipeline behaviors.
    /// </summary>
    /// <returns>A value task containing the command result string.</returns>
    [Benchmark]
    public ValueTask<string> SendCommand_FiveBehaviors()
        => _mediator.Send(_fiveBehaviorsCommand, CancellationToken.None);

    /// <summary>
    /// Executes notification publish to a single sequential handler.
    /// </summary>
    /// <returns>A completed value task.</returns>
    [Benchmark]
    public ValueTask PublishNotification_OneHandler()
        => _mediator.Publish(_notification, CancellationToken.None);

    /// <summary>
    /// Executes notification publish to five sequential handlers.
    /// </summary>
    /// <returns>A completed value task.</returns>
    [Benchmark]
    public ValueTask PublishNotification_FiveHandlers()
        => _mediator.Publish(_manyNotification, CancellationToken.None);

    /// <summary>
    /// Executes notification publish to parallel handlers.
    /// </summary>
    /// <returns>A completed value task.</returns>
    [Benchmark]
    public ValueTask PublishNotification_Parallel()
        => _mediator.Publish(_parallelNotification, CancellationToken.None);

    /// <summary>
    /// Executes nested command dispatch within an active command handler.
    /// </summary>
    /// <returns>A value task containing the nested command result string.</returns>
    [Benchmark]
    public ValueTask<string> NestedSend()
        => _mediator.Send(_outerCommand, CancellationToken.None);
}

/// <summary>
/// Defines the benchmark runner entry point.
/// </summary>
public static class Program
{
    /// <summary>
    /// Executes benchmark suites matching command-line arguments.
    /// </summary>
    /// <param name="args">The command-line arguments passed to the runner.</param>
    public static void Main(string[] args)
    {
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
