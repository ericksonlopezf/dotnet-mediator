// Copyright © Erickson Lopez. MIT License.
using EricksonLopez.Mediator.Result;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public class ExplicitVoidResultFactory : EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result>
{
    public bool FactoryWasCalled { get; private set; }

    public global::EricksonLopez.Result.Result CreateFailure(Error error)
    {
        FactoryWasCalled = true;
        return global::EricksonLopez.Result.Result.Failure(Error.Validation("Explicit.Override", error.Message));
    }
}
