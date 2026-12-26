// Copyright © Erickson Lopez. MIT License.
using EricksonLopez.Mediator;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public record IntResultCommand(int Quantity) : ICommand<Result<int>>;
