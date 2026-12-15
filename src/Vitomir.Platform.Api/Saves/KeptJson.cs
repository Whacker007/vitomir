// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Saves;

/// <summary>
/// How a save writes a value from the world: a struct by its public fields, a fixed run of values (an inline array, such as a
/// person's quick slots) as a list, float infinities by name, and a "not a number" by name with its exact bits when they aren't
/// .NET's own (a NaN whose sign was flipped by a negation or a mirroring, which the world's digest sees). The world's section writes
/// its components this way, and a service or a module's section can write its own values the same way (<see cref="Node{T}"/>,
/// <see cref="Value{T}"/>).
/// </summary>
[Preview]
public static class KeptJson
{
    /// <summary>The options: fields included, named floating-point literals, inline arrays as lists, and indented output.</summary>
    public static JsonSerializerOptions Options { get; } = Make();

    static JsonSerializerOptions Make()
    {
        var o = new JsonSerializerOptions
        {
            IncludeFields = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            WriteIndented = true,
        };
        o.Converters.Add(new InlineArrays());
        o.Converters.Add(new ExactFloat());
        o.Converters.Add(new ExactDouble());
        o.MakeReadOnly(populateMissingResolver: true);
        return o;
    }

    /// <summary>Returns <paramref name="value"/> as a node.</summary>
    public static JsonNode Node<T>(T value) => JsonSerializer.SerializeToNode(value, Options) ?? JsonValue.Create((string?)null)!;

    /// <summary>Reads a node back as a <typeparamref name="T"/>.</summary>
    public static T Value<T>(JsonNode? node) => node is null ? default! : node.Deserialize<T>(Options)!;

    /// <summary>Writes a float as a number, its infinities by name, and a NaN as <c>NaN</c>, or as <c>NaN:</c> plus its bits when they aren't <see cref="float.NaN"/>'s.</summary>
    sealed class ExactFloat : JsonConverter<float>
    {
        static readonly int Canonical = BitConverter.SingleToInt32Bits(float.NaN);

        public override float Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number) return reader.GetSingle();
            var text = reader.GetString() ?? throw new JsonException("a float was expected");
            if (text.StartsWith("NaN:", StringComparison.Ordinal))
                return BitConverter.Int32BitsToSingle(int.Parse(text.AsSpan(4), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture));
            return text switch
            {
                "NaN" => float.NaN,
                "Infinity" => float.PositiveInfinity,
                "-Infinity" => float.NegativeInfinity,
                _ => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture),
            };
        }

        public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
        {
            if (float.IsNaN(value))
            {
                int bits = BitConverter.SingleToInt32Bits(value);
                writer.WriteStringValue(bits == Canonical ? "NaN" : "NaN:" + bits.ToString("X8", System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (float.IsPositiveInfinity(value)) writer.WriteStringValue("Infinity");
            else if (float.IsNegativeInfinity(value)) writer.WriteStringValue("-Infinity");
            else writer.WriteNumberValue(value);
        }
    }

    /// <summary>Writes a double the way <see cref="ExactFloat"/> writes a float.</summary>
    sealed class ExactDouble : JsonConverter<double>
    {
        static readonly long Canonical = BitConverter.DoubleToInt64Bits(double.NaN);

        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number) return reader.GetDouble();
            var text = reader.GetString() ?? throw new JsonException("a double was expected");
            if (text.StartsWith("NaN:", StringComparison.Ordinal))
                return BitConverter.Int64BitsToDouble(long.Parse(text.AsSpan(4), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture));
            return text switch
            {
                "NaN" => double.NaN,
                "Infinity" => double.PositiveInfinity,
                "-Infinity" => double.NegativeInfinity,
                _ => double.Parse(text, System.Globalization.CultureInfo.InvariantCulture),
            };
        }

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            if (double.IsNaN(value))
            {
                long bits = BitConverter.DoubleToInt64Bits(value);
                writer.WriteStringValue(bits == Canonical ? "NaN" : "NaN:" + bits.ToString("X16", System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (double.IsPositiveInfinity(value)) writer.WriteStringValue("Infinity");
            else if (double.IsNegativeInfinity(value)) writer.WriteStringValue("-Infinity");
            else writer.WriteNumberValue(value);
        }
    }

    /// <summary>Writes an inline array (<see cref="InlineArrayAttribute"/>) as the list of its elements and reads it back from that list.</summary>
    sealed class InlineArrays : JsonConverterFactory
    {
        public override bool CanConvert(Type t) => t.IsValueType && t.GetCustomAttribute<InlineArrayAttribute>() is not null;

        public override JsonConverter CreateConverter(Type t, JsonSerializerOptions options)
        {
            int length = t.GetCustomAttribute<InlineArrayAttribute>()!.Length;
            var element = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)[0].FieldType;
            return (JsonConverter)Activator.CreateInstance(typeof(Run<,>).MakeGenericType(t, element), length)!;
        }

        sealed class Run<T, E>(int length) : JsonConverter<T> where T : struct
        {
            public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException($"{typeof(T).Name}: a list was expected");
                T value = default;
                var span = MemoryMarshal.CreateSpan(ref Unsafe.As<T, E>(ref value), length);
                int i = 0;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (i >= length) throw new JsonException($"{typeof(T).Name}: more than {length} values");
                    span[i++] = JsonSerializer.Deserialize<E>(ref reader, options)!;
                }
                return value;
            }

            public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
            {
                var span = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<T, E>(ref value), length);
                writer.WriteStartArray();
                foreach (var e in span) JsonSerializer.Serialize(writer, e, options);
                writer.WriteEndArray();
            }
        }
    }
}
