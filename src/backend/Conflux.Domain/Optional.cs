using Conflux.Domain.Converters;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Conflux.Domain;

[JsonConverter(typeof(OptionalConverterFactory))]
public readonly struct Optional<T>(T value) : IEquatable<Optional<T>>, IOptional {
    public static Optional<T> Undefined => default;
    
    public bool HasValue { get; } = true;

    public T Value {
        get {
            return !HasValue ? throw new InvalidOperationException("Optional does not have a value.") : field;
        }
    } = value;

    public T GetValueOrDefault(T defaultValue) {
        return HasValue ? Value : defaultValue;
    }

    public bool Equals(Optional<T> other) {
        if (!HasValue && !other.HasValue) {
            return true;
        }

        return HasValue == other.HasValue && EqualityComparer<T>.Default.Equals(Value, other.Value);
    }

    public override bool Equals([NotNullWhen(true)] object? obj) {
        return obj is Optional<T> other && Equals(other);
    }

    public override int GetHashCode() {
        if (!HasValue)
            return 0;
        
        return Value == null ? 1 : EqualityComparer<T>.Default.GetHashCode(Value);
    }

    public override string ToString() {
        return HasValue ? Value?.ToString() ?? "null" : "undefined";
    }
    
    public static implicit operator Optional<T>(T value) => new(value);

    public static bool operator ==(Optional<T> lhs, Optional<T> rhs) => lhs.Equals(rhs);
    public static bool operator !=(Optional<T> lhs, Optional<T> rhs) => !(lhs == rhs);
}