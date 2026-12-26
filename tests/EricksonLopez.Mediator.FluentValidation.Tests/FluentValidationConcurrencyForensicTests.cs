// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Result;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public sealed class FluentValidationConcurrencyForensicTests
{
    public sealed record RegisterMemberCmd(string Email) : ICommand<Result<string>>;

    private sealed class NonThreadSafeScopedResource
    {
        private int _active;

        public async Task<bool> CheckAsync(CancellationToken ct)
        {
            if (Interlocked.Increment(ref _active) > 1)
            {
                Interlocked.Decrement(ref _active);
                throw new InvalidOperationException("Concurrent access detected on non-thread-safe scoped resource.");
            }

            try
            {
                await Task.Delay(15, ct);
                return true;
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }
    }

    private sealed class FirstAsyncValidator : AbstractValidator<RegisterMemberCmd>
    {
        public FirstAsyncValidator(NonThreadSafeScopedResource resource)
        {
            RuleFor(x => x.Email).MustAsync(async (_, ct) => await resource.CheckAsync(ct));
        }
    }

    private sealed class SecondAsyncValidator : AbstractValidator<RegisterMemberCmd>
    {
        public SecondAsyncValidator(NonThreadSafeScopedResource resource)
        {
            RuleFor(x => x.Email).MustAsync(async (_, ct) => await resource.CheckAsync(ct));
        }
    }

    private readonly struct PassThroughNext : INext<Result<string>>
    {
        public ValueTask<Result<string>> InvokeAsync() => new(Result<string>.Success("OK"));
    }

    private sealed class PriorBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
    {
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken cancellationToken = default)
            where TNext : struct, INext<TRes>
            => next.InvokeAsync();
    }

    [Fact]
    public async Task Handle_WithMultipleAsyncValidatorsSharingScopedResource_ExecutesWithoutConcurrencyCollision()
    {
        var sharedScoped = new NonThreadSafeScopedResource();
        IValidator<RegisterMemberCmd>[] validators =
        [
            new FirstAsyncValidator(sharedScoped),
            new SecondAsyncValidator(sharedScoped)
        ];
        var behavior = new ValidationPipelineBehavior<RegisterMemberCmd, Result<string>>(validators);

        var result = await behavior.Handle(new RegisterMemberCmd("user@domain.test"), new PassThroughNext(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AddMediatorFluentValidation_WhenAnotherOpenBehaviorExists_PreservesBothRegistrations()
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(PriorBehavior<,>));
        services.AddMediatorFluentValidation();

        services.Count(d => d.ServiceType == typeof(IPipelineBehavior<,>)).Should().Be(2);
    }
}
