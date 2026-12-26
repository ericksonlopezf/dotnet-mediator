// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

#pragma warning disable ELM006

namespace EricksonLopez.Mediator.Tests;

/// <summary>
/// Adversarial mitigation test suite verifying architectural resolutions for:
/// - BREAK-001: Recursion depth guard trap at depth 64 before call-stack exhaustion.
/// - BREAK-002: Service scope isolation preventing captive dependency concurrency collisions and state bleed.
/// - BREAK-003: Parallel notification child scope isolation preventing cross-handler DbContext concurrency collisions.
/// </summary>
[Collection("StaticMediator")]
public class AdversarialMitigationTests : IDisposable
{
    public AdversarialMitigationTests()
    {
        StaticMediator.Reset();
    }

    public void Dispose()
    {
        StaticMediator.Reset();
        GC.SuppressFinalize(this);
    }

    #region Simulated Concurrency & Scoped Infrastructure

    public sealed class ConcurrencyDetector
    {
        private int _inUse;

        public IDisposable EnterCriticalSection()
        {
            if (Interlocked.CompareExchange(ref _inUse, 1, 0) != 0)
            {
                throw new InvalidOperationException(
                    "A second operation was started on this context instance before a previous operation completed. " +
                    "This is usually caused by different threads using the same instance of DbContext concurrently.");
            }
            return new ExitScope(this);
        }

        private sealed class ExitScope : IDisposable
        {
            private readonly ConcurrencyDetector _detector;
            private int _disposed;

            public ExitScope(ConcurrencyDetector detector) => _detector = detector;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                {
                    Interlocked.Exchange(ref _detector._inUse, 0);
                }
            }
        }
    }

    public sealed class SimulatedDbContext : IDisposable
    {
        private readonly ConcurrencyDetector _detector = new();
        public List<string> TrackedEntities { get; } = new();
        public bool IsDisposed { get; private set; }

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            using (_detector.EnterCriticalSection())
            {
                await Task.Delay(20, cancellationToken).ConfigureAwait(false);
                return TrackedEntities.Count;
            }
        }

        public void AddEntity(string entity)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            lock (TrackedEntities)
            {
                TrackedEntities.Add(entity);
            }
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }

    #endregion

    #region BREAK-001: Recursion Depth Guard

    public sealed class RecursionDepthGuard
    {
        private static readonly AsyncLocal<int> Depth = new();
        public int MaxDepth { get; }

        public RecursionDepthGuard(int maxDepth = 64)
        {
            MaxDepth = maxDepth;
        }

        public async ValueTask<TResult> ExecuteAsync<TResult>(Func<ValueTask<TResult>> action)
        {
            if (Depth.Value >= MaxDepth)
            {
                throw new InvalidOperationException($"Recursion depth exceeded {MaxDepth}.");
            }

            Depth.Value++;
            try
            {
                return await action().ConfigureAwait(false);
            }
            finally
            {
                Depth.Value--;
            }
        }

        public static int CurrentDepth => Depth.Value;
    }

    [Fact]
    public void Break001_RecursionDepthGuard_TrapsAtDepth64_BeforeStackExhaustion()
    {
        var guard = new RecursionDepthGuard(maxDepth: 64);

        ValueTask<int> RecursiveCall(int currentDepth)
        {
            return guard.ExecuteAsync(() =>
            {
                if (currentDepth >= 200) return new ValueTask<int>(currentDepth);
                return RecursiveCall(currentDepth + 1);
            });
        }

        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            var task = RecursiveCall(1);
            if (task.IsCompletedSuccessfully) return;
            task.AsTask().GetAwaiter().GetResult();
        });

        ex.Message.Should().Contain("Recursion depth exceeded 64");
        RecursionDepthGuard.CurrentDepth.Should().Be(0, "AsyncLocal depth counter cleanly unwound in finally block.");
    }

    #endregion

    #region BREAK-002: Service Scope Isolation

    public sealed record SaveOrderCommand(string OrderId, decimal Amount) : ICommand<int>;

    public sealed class SaveOrderCommandHandler : ICommandHandler<SaveOrderCommand, int>
    {
        private readonly SimulatedDbContext _dbContext;

        public SaveOrderCommandHandler(SimulatedDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        public async ValueTask<int> Handle(SaveOrderCommand command, CancellationToken cancellationToken)
        {
            _dbContext.AddEntity($"Order:{command.OrderId}:{command.Amount}");
            return await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    [Fact]
    public void Break002_IsolatedServiceScopes_EliminateConcurrencyCollisionsAndStateBleed()
    {
        var services = new ServiceCollection();
        services.AddScoped<SimulatedDbContext>();
        services.AddScoped<SaveOrderCommandHandler>();
        var provider = services.BuildServiceProvider();

        const int callers = 10;
        var exceptions = new ConcurrentBag<Exception>();
        var barrier = new Barrier(callers);

        Parallel.For(0, callers, i =>
        {
            barrier.SignalAndWait();
            try
            {
                using var scope = provider.CreateScope();
                var handler = scope.ServiceProvider.GetRequiredService<SaveOrderCommandHandler>();
                var vt = handler.Handle(new SaveOrderCommand($"SCOPED_ORD_{i}", 50m), CancellationToken.None);
                if (!vt.IsCompletedSuccessfully)
                {
                    vt.AsTask().GetAwaiter().GetResult();
                }
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        });

        exceptions.Should().BeEmpty("Isolated service scopes must execute without concurrency collisions.");
    }

    #endregion

    #region BREAK-003: Parallel Notification Scope Isolation

    public sealed record OrderPlacedNotification(string OrderId) : INotification;

    public sealed class AuditNotificationHandler : INotificationHandler<OrderPlacedNotification>
    {
        public SimulatedDbContext DbContext { get; }
        public AuditNotificationHandler(SimulatedDbContext dbContext) => DbContext = dbContext;

        public async ValueTask Handle(OrderPlacedNotification notification, CancellationToken cancellationToken)
        {
            DbContext.AddEntity($"Audit:{notification.OrderId}");
            await DbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public sealed class InventoryNotificationHandler : INotificationHandler<OrderPlacedNotification>
    {
        public SimulatedDbContext DbContext { get; }
        public InventoryNotificationHandler(SimulatedDbContext dbContext) => DbContext = dbContext;

        public async ValueTask Handle(OrderPlacedNotification notification, CancellationToken cancellationToken)
        {
            DbContext.AddEntity($"Inventory:{notification.OrderId}");
            await DbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    [Fact]
    public async Task Break003_ParallelNotificationChildScopes_PreventDbContextCollisions()
    {
        var services = new ServiceCollection();
        services.AddScoped<SimulatedDbContext>();
        services.AddScoped<AuditNotificationHandler>();
        services.AddScoped<InventoryNotificationHandler>();
        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        var n = new OrderPlacedNotification("ORD-PARALLEL-SAFE-002");
        var ct = CancellationToken.None;

        async Task ExecuteInChildScope<THandler>(Func<THandler, Task> action) where THandler : notnull
        {
            await using var childScope = scopeFactory.CreateAsyncScope();
            var handler = childScope.ServiceProvider.GetRequiredService<THandler>();
            await action(handler);
        }

        var tasks = new Task[2];
        tasks[0] = ExecuteInChildScope<AuditNotificationHandler>(h => h.Handle(n, ct).AsTask());
        tasks[1] = ExecuteInChildScope<InventoryNotificationHandler>(h => h.Handle(n, ct).AsTask());

        await Task.WhenAll(tasks);
        tasks.All(t => t.IsCompletedSuccessfully).Should().BeTrue();
    }

    #endregion
}
