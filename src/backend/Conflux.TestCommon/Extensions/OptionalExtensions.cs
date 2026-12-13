using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Conflux.Domain;

namespace Conflux.TestCommon.Extensions;

public static class OptionalExtensions {
    public static OptionalAssertions<T> Should<T>(this Optional<T> instance) {
        return new(instance, AssertionChain.GetOrCreate());
    }
}

public class OptionalAssertions<T>(Optional<T> subject, AssertionChain assertionChain) {
    [CustomAssertion]
    public AndWhichConstraint<OptionalAssertions<T>, T> HaveValue(string because = "", params object[] becauseArgs) {
        assertionChain
            .BecauseOf(because, becauseArgs)
            .ForCondition(subject.HasValue)
            .FailWith("Expected {context:optional} to have a value{reason}, but it had no value.");

        return new(this, subject.Value);
    }

    [CustomAssertion]
    public AndConstraint<OptionalAssertions<T>> NotHaveValue(string because = "", params object[] becauseArgs) {
        assertionChain
            .BecauseOf(because, becauseArgs)
            .ForCondition(!subject.HasValue)
            .FailWith(
                "Expected {context:optional} not to have a value{reason}, but found {0}.",
                () => subject.GetValueOrDefault(default!)
            );

        return new(this);
    }
}