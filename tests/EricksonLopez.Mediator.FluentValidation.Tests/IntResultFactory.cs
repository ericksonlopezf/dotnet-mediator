// Copyright © Erickson Lopez. MIT License.
using EricksonLopez.Mediator.Result;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public class IntResultFactory : EricksonLopez.Mediator.Result.IResultFactory<Result<int>>
{
    public Result<int> CreateFailure(Error error) => Result<int>.Failure(error);
}
