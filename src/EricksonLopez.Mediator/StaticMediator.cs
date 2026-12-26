// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace EricksonLopez.Mediator;

/// <summary>
/// Provides static mediator dispatching capabilities without requiring a dependency injection container.
/// </summary>
/// <remarks>
/// <para>This type is thread-safe, reflection-minimal, Native AOT compatible, and intended for high-performance,
/// embedded, or constrained runtime environments. The primary dispatch path (<see cref="SendCommand{TCommand, TResponse}"/>
/// and <see cref="SendQuery{TQuery, TResponse}"/>) uses compile-time type keys and performs zero reflection.
/// The polymorphic fallback path (activated when the runtime type of the argument differs from the compile-time type)
/// uses <c>object.GetType()</c> for dictionary lookup — it does NOT use <c>MethodInfo.Invoke</c> or emit dynamic code.</para>
/// <para>Notification Handler Order: Notification handlers are invoked in the order they were
/// registered (FIFO), unless ordered by <see cref="NotificationOrderAttribute"/>.</para>
/// <para>Cancellation: All dispatch methods honor a pre-canceled
/// <see cref="CancellationToken"/> by throwing <see cref="OperationCanceledException"/> before invoking
/// any handler, consistent with the behavior of the DI-based <c>GeneratedMediator</c>.</para>
/// <para>Scoped handlers: Unlike the DI-based mediator, <see cref="StaticMediator"/>
/// holds direct references to handler instances. Handlers that hold scoped resources (for example, a
/// <c>DbContext</c>) must be managed by the caller. Call <see cref="Reset"/> between test cases or
/// application restarts to avoid stale handler references.</para>
/// </remarks>
public static class StaticMediator
{
    private static readonly ConcurrentDictionary<Type, object> CommandHandlers = new();
    private static readonly ConcurrentDictionary<Type, object> QueryHandlers = new();

    // PERF-001: Changed from ConcurrentQueue<object> to object[] snapshot array.
    // ConcurrentQueue.GetEnumerator() allocates a 32-byte enumerator on every Publish call.
    // An immutable array snapshot preserves FIFO ordering, is thread-safe without locks during reads,
    // and produces 0 bytes of heap allocation during Publish loops.
    private static readonly ConcurrentDictionary<Type, object[]> NotificationHandlers = new();
    private static readonly Lock StateLock = new();

    private static volatile bool _isFrozen;

    /// <summary>
    /// Gets a value indicating whether handler registrations in <see cref="StaticMediator"/> have been frozen.
    /// </summary>
    public static bool IsFrozen => _isFrozen;

    /// <summary>
    /// Freezes all handler registrations, rendering <see cref="StaticMediator"/> immutable.
    /// Once frozen, any subsequent call to registration methods will throw an <see cref="InvalidOperationException"/>.
    /// </summary>
    public static void Freeze()
    {
        lock (StateLock)
        {
            _isFrozen = true;
        }
    }

    private static void ThrowIfFrozen()
    {
        if (_isFrozen)
        {
            throw new InvalidOperationException(
                "ELM015: StaticMediator is frozen. Handler registrations cannot be modified after Freeze() has been invoked.");
        }
    }

    private static class NotificationMetadata<TNotification>
    {
        public static readonly PublishStrategy Strategy =
            (Attribute.GetCustomAttribute(typeof(TNotification), typeof(PublishStrategyAttribute)) as PublishStrategyAttribute)?.Strategy
            ?? PublishStrategy.Sequential;
    }

    private interface ICommandInvoker<in TCommand, TResponse>
    {
        ValueTask<TResponse> Invoke(TCommand command, CancellationToken cancellationToken);
    }

    private interface ICommandInvoker<TResponse>
    {
        ValueTask<TResponse> Invoke(object command, CancellationToken cancellationToken);
    }

    private sealed class CommandInvoker<TCommand, TResponse> : ICommandInvoker<TCommand, TResponse>, ICommandInvoker<TResponse>
        where TCommand : ICommand<TResponse>
    {
        private readonly ICommandHandler<TCommand, TResponse> _handler;
        public CommandInvoker(ICommandHandler<TCommand, TResponse> handler) => _handler = handler;
        public ValueTask<TResponse> Invoke(TCommand command, CancellationToken cancellationToken) =>
            _handler.Handle(command, cancellationToken);
        public ValueTask<TResponse> Invoke(object command, CancellationToken cancellationToken) =>
            _handler.Handle((TCommand)command, cancellationToken);
    }

    private interface IQueryInvoker<in TQuery, TResponse>
    {
        ValueTask<TResponse> Invoke(TQuery query, CancellationToken cancellationToken);
    }

    private interface IQueryInvoker<TResponse>
    {
        ValueTask<TResponse> Invoke(object query, CancellationToken cancellationToken);
    }

    private sealed class QueryInvoker<TQuery, TResponse> : IQueryInvoker<TQuery, TResponse>, IQueryInvoker<TResponse>
        where TQuery : IQuery<TResponse>
    {
        private readonly IQueryHandler<TQuery, TResponse> _handler;
        public QueryInvoker(IQueryHandler<TQuery, TResponse> handler) => _handler = handler;
        public ValueTask<TResponse> Invoke(TQuery query, CancellationToken cancellationToken) =>
            _handler.Handle(query, cancellationToken);
        public ValueTask<TResponse> Invoke(object query, CancellationToken cancellationToken) =>
            _handler.Handle((TQuery)query, cancellationToken);
    }

    /// <summary>
    /// Registers a command handler instance for static dispatching.
    /// </summary>
    /// <typeparam name="TCommand">The type of command handled.</typeparam>
    /// <typeparam name="TResponse">The type of response produced by the command.</typeparam>
    /// <param name="handler">The command handler instance to register.</param>
    /// <exception cref="ArgumentNullException"><paramref name="handler"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><see cref="StaticMediator"/> has been frozen via <see cref="Freeze"/>.</exception>
    /// <remarks>
    /// If a handler for <typeparamref name="TCommand"/> is already registered, it is silently replaced.
    /// This is intentional to support re-registration scenarios in tests; call <see cref="Reset"/> between
    /// test cases for clean isolation.
    /// </remarks>
    public static void RegisterCommandHandler<TCommand, TResponse>(ICommandHandler<TCommand, TResponse> handler)
        where TCommand : ICommand<TResponse>
    {
        lock (StateLock)
        {
            ThrowIfFrozen();
            ArgumentNullException.ThrowIfNull(handler);
            CommandHandlers[typeof(TCommand)] = new CommandInvoker<TCommand, TResponse>(handler);
        }
    }

    /// <summary>
    /// Registers a query handler instance for static dispatching.
    /// </summary>
    /// <typeparam name="TQuery">The type of query handled.</typeparam>
    /// <typeparam name="TResponse">The type of response produced by the query.</typeparam>
    /// <param name="handler">The query handler instance to register.</param>
    /// <exception cref="ArgumentNullException"><paramref name="handler"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><see cref="StaticMediator"/> has been frozen via <see cref="Freeze"/>.</exception>
    public static void RegisterQueryHandler<TQuery, TResponse>(IQueryHandler<TQuery, TResponse> handler)
        where TQuery : IQuery<TResponse>
    {
        lock (StateLock)
        {
            ThrowIfFrozen();
            ArgumentNullException.ThrowIfNull(handler);
            QueryHandlers[typeof(TQuery)] = new QueryInvoker<TQuery, TResponse>(handler);
        }
    }

    /// <summary>
    /// Registers a notification handler instance for static dispatching.
    /// </summary>
    /// <typeparam name="TNotification">The type of notification handled.</typeparam>
    /// <param name="handler">The notification handler instance to register.</param>
    /// <exception cref="ArgumentNullException"><paramref name="handler"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><see cref="StaticMediator"/> has been frozen via <see cref="Freeze"/>.</exception>
    /// <remarks>
    /// Multiple handlers may be registered for the same notification type. They are invoked in
    /// registration order (FIFO) when <see cref="Publish{TNotification}"/> is called,
    /// unless ordered by <see cref="NotificationOrderAttribute"/>.
    /// </remarks>
    public static void RegisterNotificationHandler<TNotification>(INotificationHandler<TNotification> handler)
        where TNotification : INotification
    {
        lock (StateLock)
        {
            ThrowIfFrozen();
            ArgumentNullException.ThrowIfNull(handler);
            NotificationHandlers.AddOrUpdate(
                typeof(TNotification),
                _ => new object[] { handler },
                (_, existing) =>
                {
                    var updated = new object[existing.Length + 1];
                    Array.Copy(existing, updated, existing.Length);
                    updated[existing.Length] = handler;
                    SortHandlers(updated);
                    return updated;
                });
        }
    }

    private static void SortHandlers(object[] handlers)
    {
        // Stable insertion sort to maintain FIFO order for equal orders
        for (int i = 1; i < handlers.Length; i++)
        {
            var key = handlers[i];
            int keyOrder = GetHandlerOrder(key);
            int j = i - 1;
            while (j >= 0 && GetHandlerOrder(handlers[j]) > keyOrder)
            {
                handlers[j + 1] = handlers[j];
                j--;
            }
            handlers[j + 1] = key;
        }
    }

    private static int GetHandlerOrder(object handler)
    {
        var attr = (NotificationOrderAttribute?)Attribute.GetCustomAttribute(handler.GetType(), typeof(NotificationOrderAttribute));
        return attr?.Order ?? 0;
    }

    /// <summary>
    /// Dispatches a strongly typed command directly to its registered static handler without reflection.
    /// </summary>
    /// <typeparam name="TCommand">The concrete type of the command.</typeparam>
    /// <typeparam name="TResponse">The type of response returned by the command handler.</typeparam>
    /// <param name="command">The command instance to dispatch.</param>
    /// <param name="cancellationToken">A token that can be used to cancel the operation.</param>
    /// <returns>
    /// A value task representing the asynchronous operation that yields the response from the handler.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is already canceled.</exception>
    /// <exception cref="InvalidOperationException">No static command handler is registered for <typeparamref name="TCommand"/>.</exception>
    /// <remarks>
    /// <para>Polymorphic Dispatch: Dispatch is keyed by the compile-time type <typeparamref name="TCommand"/>.
    /// If invoking via an interface reference (such as <see cref="ICommand{TResponse}"/>), the runtime type must match a registered handler
    /// or be dispatched via the DI-based <see cref="IMediator"/> which generates exhaustive runtime type switches.</para>
    /// </remarks>
    public static ValueTask<TResponse> SendCommand<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken = default)
        where TCommand : ICommand<TResponse>
    {
        // FIX CONC-002: Check cancellation before dispatch, consistent with GeneratedMediator behaviour.
        cancellationToken.ThrowIfCancellationRequested();
        if (default(TCommand) is null && command is null)
        {
            throw new ArgumentNullException(nameof(command));
        }

        if (CommandHandlers.TryGetValue(typeof(TCommand), out var handlerObj) &&
            handlerObj is ICommandInvoker<TCommand, TResponse> invoker)
        {
            return invoker.Invoke(command, cancellationToken);
        }

        // Polymorphic fallback path (ADR-032): when invoked via interface reference
        if (CommandHandlers.TryGetValue(command.GetType(), out handlerObj) &&
            handlerObj is ICommandInvoker<TResponse> fallbackInvoker)
        {
            return fallbackInvoker.Invoke(command, cancellationToken);
        }

        throw new InvalidOperationException($"No static command handler registered for {typeof(TCommand).FullName}");
    }

    /// <summary>
    /// Dispatches a strongly typed query directly to its registered static handler without reflection.
    /// </summary>
    /// <typeparam name="TQuery">The concrete type of the query.</typeparam>
    /// <typeparam name="TResponse">The type of response returned by the query handler.</typeparam>
    /// <param name="query">The query instance to dispatch.</param>
    /// <param name="cancellationToken">A token that can be used to cancel the operation.</param>
    /// <returns>
    /// A value task representing the asynchronous operation that yields the response from the handler.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is already canceled.</exception>
    /// <exception cref="InvalidOperationException">No static query handler is registered for <typeparamref name="TQuery"/>.</exception>
    public static ValueTask<TResponse> SendQuery<TQuery, TResponse>(TQuery query, CancellationToken cancellationToken = default)
        where TQuery : IQuery<TResponse>
    {
        // FIX CONC-002: Check cancellation before dispatch, consistent with GeneratedMediator behaviour.
        cancellationToken.ThrowIfCancellationRequested();
        if (default(TQuery) is null && query is null)
        {
            throw new ArgumentNullException(nameof(query));
        }

        if (QueryHandlers.TryGetValue(typeof(TQuery), out var handlerObj) &&
            handlerObj is IQueryInvoker<TQuery, TResponse> invoker)
        {
            return invoker.Invoke(query, cancellationToken);
        }

        // Polymorphic fallback path (ADR-032): when invoked via interface reference
        if (QueryHandlers.TryGetValue(query.GetType(), out handlerObj) &&
            handlerObj is IQueryInvoker<TResponse> fallbackInvoker)
        {
            return fallbackInvoker.Invoke(query, cancellationToken);
        }

        throw new InvalidOperationException($"No static query handler registered for {typeof(TQuery).FullName}");
    }


    /// <summary>
    /// Publishes a notification to all registered static handlers in registration order (FIFO).
    /// </summary>
    /// <typeparam name="TNotification">The type of notification being published.</typeparam>
    /// <param name="notification">The notification instance to publish.</param>
    /// <param name="cancellationToken">A token that can be used to cancel the operation.</param>
    /// <returns>A value task representing the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="notification"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is already canceled.</exception>
    /// <exception cref="NotificationHandlerAggregateException">
    /// One or more handlers threw an exception while using <see cref="PublishStrategy.SequentialAggregateExceptions"/>
    /// or <see cref="PublishStrategy.Parallel"/>.
    /// </exception>
    /// <remarks>
    /// Honors <see cref="PublishStrategyAttribute"/> declared on <typeparamref name="TNotification"/>:
    /// <see cref="PublishStrategy.Sequential"/> (default fail-fast), <see cref="PublishStrategy.SequentialAggregateExceptions"/>,
    /// and <see cref="PublishStrategy.Parallel"/> (concurrent execution aggregating handler failures in <see cref="NotificationHandlerAggregateException"/>).
    /// </remarks>
    public static async ValueTask Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification
    {
        // FIX CONC-002: Check cancellation before dispatch, consistent with GeneratedMediator behaviour.
        cancellationToken.ThrowIfCancellationRequested();
        if (default(TNotification) is null && notification is null)
        {
            throw new ArgumentNullException(nameof(notification));
        }

        if (NotificationHandlers.TryGetValue(typeof(TNotification), out var handlers))
        {
            if (NotificationMetadata<TNotification>.Strategy == PublishStrategy.SequentialAggregateExceptions)
            {
                List<Exception>? exceptions = null;
                for (int i = 0; i < handlers.Length; i++)
                {
                    if (handlers[i] is INotificationHandler<TNotification> handler)
                    {
                        try
                        {
                            await handler.Handle(notification, cancellationToken).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            exceptions ??= new List<Exception>();
                            exceptions.Add(ex);
                        }
                    }
                }

                if (exceptions is not null)
                {
                    throw new NotificationHandlerAggregateException(exceptions);
                }
            }
            else if (NotificationMetadata<TNotification>.Strategy == PublishStrategy.Parallel)
            {
                var tasks = new Task[handlers.Length];
                for (int i = 0; i < handlers.Length; i++)
                {
                    if (handlers[i] is INotificationHandler<TNotification> handler)
                    {
                        tasks[i] = Task.Run(async () => await handler.Handle(notification, cancellationToken).ConfigureAwait(false), cancellationToken);
                    }
                    else
                    {
                        tasks[i] = Task.CompletedTask;
                    }
                }

                var allTasks = Task.WhenAll(tasks);
                try
                {
                    await allTasks.ConfigureAwait(false);
                }
                catch
                {
                    if (allTasks.Exception is { InnerExceptions.Count: > 0 } agg)
                    {
                        throw new NotificationHandlerAggregateException(agg.InnerExceptions);
                    }

                    throw;
                }
            }
            else
            {
                // PERF-001: Zero-allocation indexed loop over array snapshot in strict FIFO order
                for (int i = 0; i < handlers.Length; i++)
                {
                    if (handlers[i] is INotificationHandler<TNotification> handler)
                    {
                        await handler.Handle(notification, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Removes all statically registered command, query, and notification handlers.
    /// </summary>
    /// <remarks>
    /// Call this method between test cases or application restarts to ensure clean handler state.
    /// </remarks>
    public static void Reset()
    {
        lock (StateLock)
        {
            CommandHandlers.Clear();
            QueryHandlers.Clear();
            NotificationHandlers.Clear();
            _isFrozen = false;
        }
    }
}
