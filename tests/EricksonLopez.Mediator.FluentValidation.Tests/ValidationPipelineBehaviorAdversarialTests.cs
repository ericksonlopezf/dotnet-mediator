// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.FluentValidation;
using EricksonLopez.Mediator.Result;
using EricksonLopez.Mediator.Testing;
using EricksonLopez.Result;
using FluentValidation;
using Xunit;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public class ValidationPipelineBehaviorAdversarialTests
{
    [Fact]
    public async Task Handle_InvalidNonGenericResult_ShortCircuitsWithoutException_AndDoesNotCallNext()
    {
        bool nextWasCalled = false;
        var validator = new VoidCommandValidator();
        var behavior = new ValidationPipelineBehavior<VoidCommand, global::EricksonLopez.Result.Result>(new[] { validator });
        var command = new VoidCommand("");
        var next = new DelegateNext<global::EricksonLopez.Result.Result>(() =>
        {
            nextWasCalled = true;
            return ValueTask.FromResult(global::EricksonLopez.Result.Result.Success());
        });

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Validation.Failed");
        result.Error.InnerErrors.Should().Contain(e => e.Description == "Name is required.");
        nextWasCalled.Should().BeFalse("Next pipeline handler must NOT be invoked when validation fails");
    }

    [Fact]
    public async Task Handle_ValidNonGenericResult_PassesThroughToNext()
    {
        bool nextWasCalled = false;
        var validator = new VoidCommandValidator();
        var behavior = new ValidationPipelineBehavior<VoidCommand, global::EricksonLopez.Result.Result>(new[] { validator });
        var command = new VoidCommand("ValidPayload");
        var next = new DelegateNext<global::EricksonLopez.Result.Result>(() =>
        {
            nextWasCalled = true;
            return ValueTask.FromResult(global::EricksonLopez.Result.Result.Success());
        });

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        nextWasCalled.Should().BeTrue("Next pipeline handler must be invoked when validation succeeds");
    }

    [Fact]
    public async Task Handle_InvalidNonGenericResult_WithExplicitFactory_ExplicitFactoryTakesPrecedence()
    {
        var factory = new ExplicitVoidResultFactory();
        var validator = new VoidCommandValidator();
        var behavior = new ValidationPipelineBehavior<VoidCommand, global::EricksonLopez.Result.Result>(
            new[] { validator }, factory);
        var command = new VoidCommand("");
        var next = new DelegateNext<global::EricksonLopez.Result.Result>(() =>
            ValueTask.FromResult(global::EricksonLopez.Result.Result.Success()));

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Explicit.Override");
        factory.FactoryWasCalled.Should().BeTrue("Registered IResultFactory must take precedence over default Result fallback");
    }

    [Fact]
    public async Task Handle_InvalidGenericResult_WithFactory_ReturnsFailureWithoutException()
    {
        bool nextWasCalled = false;
        var validator = new IntResultValidator();
        var factory = new IntResultFactory();
        var behavior = new ValidationPipelineBehavior<IntResultCommand, Result<int>>(
            new[] { validator }, factory);
        var command = new IntResultCommand(-10);
        var next = new DelegateNext<Result<int>>(() =>
        {
            nextWasCalled = true;
            return ValueTask.FromResult(Result<int>.Success(100));
        });

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Validation.Failed");
        nextWasCalled.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_InvalidGenericResult_WithoutFactory_ThrowsValidationExceptionWithoutReflection()
    {
        var validator = new IntResultValidator();
        var behavior = new ValidationPipelineBehavior<IntResultCommand, Result<int>>(
            new[] { validator }, resultFactory: null);
        var command = new IntResultCommand(2000); // exceeds 1000
        var next = new DelegateNext<Result<int>>(() =>
            ValueTask.FromResult(Result<int>.Success(2000)));

        var act = async () => await behavior.Handle(command, next, CancellationToken.None).AsTask();
        await act.Should().ThrowAsync<global::FluentValidation.ValidationException>();
    }

    [Fact]
    public async Task Handle_InvalidGenericResult_WithResultValidationFailureFactory_ReturnsFailureWithoutException()
    {
        var validator = new IntResultValidator();
        var failureFactory = new ResultValidationFailureFactory<int>();
        var behavior = new ValidationPipelineBehavior<IntResultCommand, Result<int>>(
            new[] { validator },
            resultFactory: null,
            validationFailureFactory: failureFactory);
        var command = new IntResultCommand(2000);
        var next = new DelegateNext<Result<int>>(() =>
            ValueTask.FromResult(Result<int>.Success(2000)));

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Validation.Failed");
    }

    [Fact]
    public async Task Handle_ValidGenericResult_PassesThroughToNext()
    {
        bool nextWasCalled = false;
        var validator = new IntResultValidator();
        var factory = new IntResultFactory();
        var behavior = new ValidationPipelineBehavior<IntResultCommand, Result<int>>(
            new[] { validator }, factory);
        var command = new IntResultCommand(500);
        var next = new DelegateNext<Result<int>>(() =>
        {
            nextWasCalled = true;
            return ValueTask.FromResult(Result<int>.Success(500));
        });

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(500);
        nextWasCalled.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ConcurrentStress_1000ParallelRequests_ProducesAccurateIsolatedOutcomes()
    {
        var validator = new VoidCommandValidator();
        var behavior = new ValidationPipelineBehavior<VoidCommand, global::EricksonLopez.Result.Result>(new[] { validator });

        var tasks = Enumerable.Range(0, 1000).Select(async i =>
        {
            bool isValid = (i % 2 == 0);
            var cmd = new VoidCommand(isValid ? $"Valid_{i}" : "");
            var next = new DelegateNext<global::EricksonLopez.Result.Result>(() =>
                ValueTask.FromResult(global::EricksonLopez.Result.Result.Success()));

            var res = await behavior.Handle(cmd, next, CancellationToken.None);

            if (isValid)
            {
                res.IsSuccess.Should().BeTrue();
            }
            else
            {
                res.IsFailure.Should().BeTrue();
                res.Error.Code.Should().Be("Validation.Failed");
            }
        });

        await Task.WhenAll(tasks);
    }

    [Fact]
    public async Task Handle_PreCanceledToken_ThrowsOperationCanceledException()
    {
        var validator = new VoidCommandValidator();
        var behavior = new ValidationPipelineBehavior<VoidCommand, global::EricksonLopez.Result.Result>(new[] { validator });
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var command = new VoidCommand("Valid");
        bool nextCalled = false;
        var next = new DelegateNext<global::EricksonLopez.Result.Result>(() =>
        {
            nextCalled = true;
            return ValueTask.FromResult(global::EricksonLopez.Result.Result.Success());
        });

        var act = async () => await behavior.Handle(command, next, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        nextCalled.Should().BeFalse();
    }
}
