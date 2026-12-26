// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator.Result;
using EricksonLopez.Result;
using Xunit;

internal sealed record GlobalNamespaceUnsafeDto(string Html);

namespace EricksonLopez.Mediator.Result.Tests
{
    public sealed class InputSafetyForensicTests
    {
        private sealed record PlainUnsafeCommand(string Content) : ICommand<string>;
        private sealed record ResultWithoutFactoryCommand(string Content) : ICommand<Result<string>>;

        private sealed class CyclicGraphNode
        {
            public CyclicGraphNode? Left { get; set; }
            public CyclicGraphNode? Right { get; set; }
            public string Payload { get; set; } = "clean";
        }

        private readonly struct TestContinuation<T>(Func<ValueTask<T>> callback) : INext<T>
        {
            public ValueTask<T> InvokeAsync() => callback();
        }

        [Fact]
        public async Task Handle_WhenInputIsUnsafeAndResponseHasNoResultFactory_FailsClosedWithValidationException()
        {
            var behavior = new InputSafetyPipelineBehavior<PlainUnsafeCommand, string>(resultFactory: null);
            bool handlerExecuted = false;
            var next = new TestContinuation<string>(() =>
            {
                handlerExecuted = true;
                return new ValueTask<string>("UNSAFE_REACHED_HANDLER");
            });

            Func<Task> act = async () => await behavior.Handle(
                new PlainUnsafeCommand("bad\0<script>alert(1)</script>"),
                next,
                CancellationToken.None);

            await act.Should().ThrowAsync<MediatorValidationException>();
            handlerExecuted.Should().BeFalse();
        }

        [Fact]
        public async Task Handle_WhenResultOfTHasNoRegisteredResultFactory_FailsClosedWithValidationException()
        {
            var behavior = new InputSafetyPipelineBehavior<ResultWithoutFactoryCommand, Result<string>>(resultFactory: null);
            bool handlerExecuted = false;
            var next = new TestContinuation<Result<string>>(() =>
            {
                handlerExecuted = true;
                return new ValueTask<Result<string>>(Result<string>.Success("BYPASSED"));
            });

            Func<Task> act = async () => await behavior.Handle(
                new ResultWithoutFactoryCommand("<script>evil()</script>"),
                next,
                CancellationToken.None);

            await act.Should().ThrowAsync<MediatorValidationException>();
            handlerExecuted.Should().BeFalse();
        }

        [Fact]
        public void TryFindUnsafeInput_WhenDictionaryContainsScriptValue_DetectsUnsafeMarkup()
        {
            var payload = new Dictionary<string, string>
            {
                ["safe"] = "normal",
                ["attack"] = "<script>alert(1)</script>"
            };

            bool unsafeFound = InputSafetyScanner.TryFindUnsafeInput(payload, out Error error);

            unsafeFound.Should().BeTrue();
            error.Code.Should().Be("Input.UnsafeMarkup");
        }

        [Fact]
        public void TryFindUnsafeInput_WhenValueTupleContainsControlCharacter_DetectsControlCharacter()
        {
            var wrapper = new { Pair = ("header", "null\0byte") };

            bool unsafeFound = InputSafetyScanner.TryFindUnsafeInput(wrapper, out Error error);

            unsafeFound.Should().BeTrue();
            error.Code.Should().Be("Input.ControlCharacters");
        }

        [Fact]
        public void TryFindUnsafeInput_WhenGlobalNamespaceDtoContainsScript_DetectsUnsafeMarkup()
        {
            var wrapper = new { Nested = new GlobalNamespaceUnsafeDto("<script>global()</script>") };

            bool unsafeFound = InputSafetyScanner.TryFindUnsafeInput(wrapper, out Error error);

            unsafeFound.Should().BeTrue();
            error.Code.Should().Be("Input.UnsafeMarkup");
        }

        [Fact]
        public void TryFindUnsafeInput_WhenGraphHasSelfReferencingBranches_TerminatesWithoutExponentialBlowup()
        {
            var root = new CyclicGraphNode();
            root.Left = root;
            root.Right = root;

            // Warm up reflection metadata cache once before timing cyclic traversal under Coverlet instrumentation
            _ = InputSafetyScanner.TryFindUnsafeInput(root, out _, maxDepth: 4);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool unsafeFound = InputSafetyScanner.TryFindUnsafeInput(root, out _, maxDepth: 18);
            sw.Stop();

            unsafeFound.Should().BeFalse();
            sw.ElapsedMilliseconds.Should().BeLessThan(250);
        }

        private sealed record NonGenericResultCommand(string Content) : ICommand<EricksonLopez.Result.Result>;

        private sealed class FakeResultFactory<TValue> : EricksonLopez.Mediator.Result.IResultFactory<Result<TValue>>
        {
            public Result<TValue> CreateFailure(Error error) => Result<TValue>.Failure(error);
        }

        private sealed class SkippableSubPayload
        {
            public string Script { get; set; } = "<script>skip()</script>";
        }

        private sealed class DtoWithIndexerAndWriteOnly
        {
            private string _secret = "ok";
            public string WriteOnly { set => _secret = value; }
            public string this[int index] => _secret + index;
            public string SafeText { get; set; } = "hello";
            public SkippableSubPayload? Nested { get; set; }
            public Uri? Endpoint { get; set; }
        }

        [Fact]
        public async Task Handle_WhenInputIsUnsafeAndResultFactoryIsRegistered_ShortCircuitsViaFactory()
        {
            var behavior = new InputSafetyPipelineBehavior<ResultWithoutFactoryCommand, Result<string>>(
                resultFactory: new FakeResultFactory<string>());
            bool handlerExecuted = false;
            var next = new TestContinuation<Result<string>>(() =>
            {
                handlerExecuted = true;
                return new ValueTask<Result<string>>(Result<string>.Success("BYPASSED"));
            });

            var response = await behavior.Handle(
                new ResultWithoutFactoryCommand("<script>evil()</script>"),
                next,
                CancellationToken.None);

            handlerExecuted.Should().BeFalse();
            response.IsFailure.Should().BeTrue();
            response.Error.Code.Should().Be("Input.UnsafeMarkup");
        }

        [Fact]
        public async Task Handle_WhenInputIsUnsafeAndResponseIsNonGenericResult_ShortCircuitsDirectly()
        {
            var behavior = new InputSafetyPipelineBehavior<NonGenericResultCommand, EricksonLopez.Result.Result>();
            bool handlerExecuted = false;
            var next = new TestContinuation<EricksonLopez.Result.Result>(() =>
            {
                handlerExecuted = true;
                return new ValueTask<EricksonLopez.Result.Result>(EricksonLopez.Result.Result.Success());
            });

            var response = await behavior.Handle(
                new NonGenericResultCommand("<iframe src='x'></iframe>"),
                next,
                CancellationToken.None);

            handlerExecuted.Should().BeFalse();
            response.IsFailure.Should().BeTrue();
            response.Error.Code.Should().Be("Input.UnsafeMarkup");
        }

        [Fact]
        public async Task Handle_WhenInputIsSafe_InvokesNextAndReturnsResponse()
        {
            var behavior = new InputSafetyPipelineBehavior<PlainUnsafeCommand, string>();
            var next = new TestContinuation<string>(() => new ValueTask<string>("OK"));

            var response = await behavior.Handle(new PlainUnsafeCommand("safe text"), next, CancellationToken.None);

            response.Should().Be("OK");
        }

        [Fact]
        public void TryValidateString_WhenNullEmptyOrAllowedWhitespace_ReturnsFalse()
        {
            InputSafetyScanner.TryValidateString(null, out Error err1).Should().BeFalse();
            err1.Should().Be(Error.None);

            InputSafetyScanner.TryValidateString(string.Empty, out Error err2).Should().BeFalse();
            err2.Should().Be(Error.None);

            InputSafetyScanner.TryValidateString("line1\tline2\r\nline3 with spaces", out Error err3).Should().BeFalse();
            err3.Should().Be(Error.None);
        }

        [Fact]
        public void IsScalar_WhenNullOrSupportedPrimitivesOrCustomType_ReturnsExpectedResult()
        {
            Action nullAct = () => InputSafetyScanner.IsScalar(null!);
            nullAct.Should().Throw<ArgumentNullException>().WithParameterName("type");

            InputSafetyScanner.IsScalar(typeof(int)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(int?)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(DayOfWeek)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(string)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(decimal)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(Guid)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(DateTime)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(DateTimeOffset)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(DateOnly)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(TimeOnly)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(TimeSpan)).Should().BeTrue();
            InputSafetyScanner.IsScalar(typeof(CyclicGraphNode)).Should().BeFalse();
        }

        [Fact]
        public void TryFindUnsafeInput_WhenHashtableKeyValueOrShouldRecursePredicateUsed_InspectsCorrectly()
        {
            var tableWithNullAndSafe = new Hashtable
            {
                ["safe"] = "normal",
                ["nullable"] = null
            };
            InputSafetyScanner.TryFindUnsafeInput(tableWithNullAndSafe, out _).Should().BeFalse();

            var tableWithUnsafeNested = new Hashtable
            {
                ["nested"] = new SkippableSubPayload()
            };
            InputSafetyScanner.TryFindUnsafeInput(tableWithUnsafeNested, out Error nestedErr).Should().BeTrue();
            nestedErr.Code.Should().Be("Input.UnsafeMarkup");

            var pair = new DictionaryEntry("k", "<script>x</script>");
            InputSafetyScanner.TryFindUnsafeInput(pair, out Error entryErr).Should().BeTrue();
            entryErr.Code.Should().Be("Input.UnsafeMarkup");

            var kvp = new KeyValuePair<string, object?>("k", new SkippableSubPayload());
            InputSafetyScanner.TryFindUnsafeInput(kvp, out Error kvpErr).Should().BeTrue();
            kvpErr.Code.Should().Be("Input.UnsafeMarkup");

            var dto = new DtoWithIndexerAndWriteOnly
            {
                WriteOnly = "<script>ignored</script>",
                SafeText = "clean",
                Nested = new SkippableSubPayload(),
                Endpoint = new Uri("https://example.com")
            };

            // Custom predicate skips SkippableSubPayload
            bool skipped = InputSafetyScanner.TryFindUnsafeInput(
                dto,
                out _,
                shouldRecurse: t => t != typeof(SkippableSubPayload));
            skipped.Should().BeFalse();

            // Default predicate skips System.Uri (System.* namespace) and recurses into SkippableSubPayload
            bool detected = InputSafetyScanner.TryFindUnsafeInput(dto, out Error dtoErr);
            detected.Should().BeTrue();
            dtoErr.Code.Should().Be("Input.UnsafeMarkup");

            // Depth boundary check: Nested is skipped when maxDepth = 0
            InputSafetyScanner.TryFindUnsafeInput(new Hashtable { ["n"] = new SkippableSubPayload() }, out _, maxDepth: 0)
                .Should().BeFalse();
        }
    }
}
