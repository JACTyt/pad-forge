using System.Text.Json;
using System.Text.Json.Serialization;

namespace PadForge.Core.Profiles;

public enum CurveKind
{
    Linear,
    Exponent,
    Points,
}

/// <summary>
/// Response curve on 0..1 magnitude. JSON forms:
/// <c>"linear"</c>, <c>{ "exp": 1.6 }</c>, <c>{ "points": [[0,0],[0.5,0.3],[1,1]] }</c>.
/// </summary>
[JsonConverter(typeof(CurveSpecConverter))]
public sealed class CurveSpec
{
    public static CurveSpec Linear { get; } = new(CurveKind.Linear, 1f, []);

    public CurveKind Kind { get; }
    public float Exponent { get; }
    /// <summary>Sorted by X, X and Y in 0..1.</summary>
    public IReadOnlyList<(float X, float Y)> Points => _points;

    private readonly (float X, float Y)[] _points;

    private CurveSpec(CurveKind kind, float exponent, (float X, float Y)[] points)
    {
        Kind = kind;
        Exponent = exponent;
        _points = points;
    }

    public static CurveSpec Exp(float exponent)
    {
        if (!(exponent > 0f) || float.IsInfinity(exponent))
            throw new ArgumentOutOfRangeException(nameof(exponent), "Exponent must be > 0.");
        return new CurveSpec(CurveKind.Exponent, exponent, []);
    }

    public static CurveSpec FromPoints(IEnumerable<(float X, float Y)> points)
    {
        var list = points.ToList();
        if (list.Any(p => p.X is < 0f or > 1f || p.Y is < 0f or > 1f))
            throw new ArgumentOutOfRangeException(nameof(points), "Curve points must be within 0..1.");
        if (!list.Any(p => p.X == 0f)) list.Add((0f, 0f));
        if (!list.Any(p => p.X == 1f)) list.Add((1f, 1f));
        var sorted = list.OrderBy(p => p.X).ToArray();
        for (var i = 1; i < sorted.Length; i++)
        {
            if (sorted[i].X == sorted[i - 1].X)
                throw new ArgumentException("Curve points must have distinct X.", nameof(points));
        }
        return new CurveSpec(CurveKind.Points, 1f, sorted);
    }

    /// <summary>Maps magnitude 0..1 to 0..1.</summary>
    public float Evaluate(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        switch (Kind)
        {
            case CurveKind.Exponent:
                return MathF.Pow(x, Exponent);
            case CurveKind.Points:
                var pts = _points;
                for (var i = 1; i < pts.Length; i++)
                {
                    if (x <= pts[i].X)
                    {
                        var (x0, y0) = pts[i - 1];
                        var (x1, y1) = pts[i];
                        return y0 + (y1 - y0) * (x - x0) / (x1 - x0);
                    }
                }
                return pts[^1].Y;
            default:
                return x;
        }
    }
}

internal sealed class CurveSpecConverter : JsonConverter<CurveSpec>
{
    public override CurveSpec Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var s = reader.GetString();
            return string.Equals(s, "linear", StringComparison.OrdinalIgnoreCase)
                ? CurveSpec.Linear
                : throw new JsonException($"Unknown curve '{s}'. Expected \"linear\", {{\"exp\":k}} or {{\"points\":[...]}}.");
        }

        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Curve must be a string or an object.");

        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        try
        {
            if (TryGet(root, "exp", out var exp))
                return CurveSpec.Exp(exp.GetSingle());

            if (TryGet(root, "points", out var pts))
            {
                var points = pts.EnumerateArray()
                    .Select(p => p.GetArrayLength() == 2
                        ? (p[0].GetSingle(), p[1].GetSingle())
                        : throw new JsonException("Each curve point must be [x, y]."));
                return CurveSpec.FromPoints(points);
            }
        }
        catch (ArgumentException ex)
        {
            throw new JsonException(ex.Message, ex);
        }

        throw new JsonException("Curve object must contain \"exp\" or \"points\".");
    }

    private static bool TryGet(JsonElement e, string name, out JsonElement value)
    {
        foreach (var p in e.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    public override void Write(Utf8JsonWriter writer, CurveSpec value, JsonSerializerOptions options)
    {
        switch (value.Kind)
        {
            case CurveKind.Exponent:
                writer.WriteStartObject();
                writer.WriteNumber("exp", value.Exponent);
                writer.WriteEndObject();
                break;
            case CurveKind.Points:
                writer.WriteStartObject();
                writer.WritePropertyName("points");
                writer.WriteStartArray();
                foreach (var (x, y) in value.Points)
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(x);
                    writer.WriteNumberValue(y);
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
                break;
            default:
                writer.WriteStringValue("linear");
                break;
        }
    }
}
