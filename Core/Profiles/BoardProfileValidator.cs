using System.Text.Json;

namespace JandaliCnc4Axis.Core.Profiles;

/// <summary>
/// Validates profile file structure independently from physical controller readiness.
/// This validator never authorizes hardware motion.
/// </summary>
public static class BoardProfileValidator
{
    private static readonly HashSet<string> KnownAxes =
        new(StringComparer.OrdinalIgnoreCase) { "X", "Y", "Z", "A", "B" };

    public static BoardProfileValidationResult Validate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Failure("Board profile JSON is empty.");

        try
        {
            using var document = JsonDocument.Parse(json);
            return ValidateDocument(document.RootElement);
        }
        catch (JsonException ex)
        {
            return Failure($"Board profile JSON is invalid: {ex.Message}");
        }
    }

    private static BoardProfileValidationResult ValidateDocument(JsonElement root)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (root.ValueKind != JsonValueKind.Object)
            return Failure("Board profile root must be a JSON object.");

        if (!root.TryGetProperty("schemaVersion", out var schema) ||
            !schema.TryGetInt32(out var schemaVersion) || schemaVersion != 1)
            errors.Add("Board profile schemaVersion must be 1.");

        var id = ReadRequiredString(root, "id", errors);
        var displayName = ReadObject(root, "displayName", errors);
        var englishName = displayName is { } names
            ? ReadRequiredString(names, "en", errors)
            : string.Empty;
        var arabicName = displayName is { } namesAr
            ? ReadRequiredString(namesAr, "ar", errors)
            : string.Empty;

        var connection = ReadObject(root, "connection", errors);
        var connectionType = connection is { } connectionObject
            ? ReadRequiredString(connectionObject, "type", errors)
            : string.Empty;
        var connectionStatus = connection is { } statusObject
            ? ReadRequiredString(statusObject, "status", errors)
            : string.Empty;

        var controller = ReadObject(root, "controller", errors);
        var supportedAxes = ReadAxes(controller, errors);

        var pins = ReadObject(root, "pins", errors);
        var axisPins = pins is { } pinsObject
            ? ReadObject(pinsObject, "axes", errors)
            : null;

        var allAxisPinsConfigured = true;
        if (axisPins is { } axisPinsObject)
        {
            foreach (var axis in supportedAxes)
            {
                if (!axisPinsObject.TryGetProperty(axis, out var mapping) ||
                    mapping.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"pins.axes must contain an object for supported axis '{axis}'.");
                    allAxisPinsConfigured = false;
                    continue;
                }

                if (!mapping.TryGetProperty("step", out var step) ||
                    !mapping.TryGetProperty("dir", out var direction))
                {
                    errors.Add($"Axis '{axis}' must define both step and dir fields (null is allowed for unassigned pins).");
                    allAxisPinsConfigured = false;
                    continue;
                }

                if (!IsSupportedPinValue(step) || !IsSupportedPinValue(direction))
                {
                    errors.Add($"Axis '{axis}' step/dir pins must be strings, non-negative finite numbers, or null.");
                    continue;
                }

                if (!IsAssigned(step) || !IsAssigned(direction))
                    allAxisPinsConfigured = false;
            }
        }
        else
        {
            allAxisPinsConfigured = false;
        }

        var safety = ReadObject(root, "safety", errors);
        if (safety is { } safetyObject)
        {
            if (!safetyObject.TryGetProperty("motionEnabled", out var motion) ||
                motion.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                errors.Add("safety.motionEnabled must be an explicit boolean.");
            else if (motion.GetBoolean())
                errors.Add("Unsafe profile rejected: safety.motionEnabled must remain false in Phase 6.");
        }

        if (supportedAxes.Count == 0)
            errors.Add("controller.supportedAxes must contain at least one supported axis.");

        if (errors.Count > 0)
            return new BoardProfileValidationResult(null, errors, warnings);

        // A complete pin map is still unverified until the exact hardware, wiring,
        // firmware and independent safety chain have been physically validated.
        var readiness = allAxisPinsConfigured
            ? BoardProfileReadiness.Unverified
            : BoardProfileReadiness.Incomplete;

        warnings.Add(readiness == BoardProfileReadiness.Incomplete
            ? "Profile structure is valid, but one or more supported axes have unassigned pins."
            : "Pin assignments are present but not physically verified against the exact board and wiring.");
        warnings.Add("Hardware motion remains disabled; profile validity does not establish hardware readiness.");

        var profile = new BoardProfile(
            id, englishName, arabicName, connectionType, connectionStatus,
            supportedAxes, readiness);

        return new BoardProfileValidationResult(profile, errors, warnings);
    }

    private static string ReadRequiredString(JsonElement parent, string property, ICollection<string> errors)
    {
        if (!parent.TryGetProperty(property, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            errors.Add($"Required string '{property}' is missing or empty.");
            return string.Empty;
        }

        return value.GetString()!;
    }

    private static JsonElement? ReadObject(JsonElement parent, string property, ICollection<string> errors)
    {
        if (!parent.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"Required object '{property}' is missing.");
            return null;
        }

        return value;
    }

    private static IReadOnlyList<string> ReadAxes(JsonElement? controller, ICollection<string> errors)
    {
        if (controller is null ||
            !controller.Value.TryGetProperty("supportedAxes", out var axes) ||
            axes.ValueKind != JsonValueKind.Array)
        {
            errors.Add("controller.supportedAxes must be an array.");
            return Array.Empty<string>();
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in axes.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                errors.Add("controller.supportedAxes may contain only axis names.");
                continue;
            }

            var axis = item.GetString() ?? string.Empty;
            if (!KnownAxes.Contains(axis))
                errors.Add($"Unknown supported axis '{axis}'.");
            else if (!seen.Add(axis))
                errors.Add($"Duplicate supported axis '{axis}'.");
            else
                result.Add(axis.ToUpperInvariant());
        }

        return result;
    }

    private static bool IsSupportedPinValue(JsonElement pin) =>
        pin.ValueKind switch
        {
            JsonValueKind.Null => true,
            JsonValueKind.String => true,
            JsonValueKind.Number => pin.TryGetDouble(out var value) && double.IsFinite(value) && value >= 0,
            _ => false
        };

    private static bool IsAssigned(JsonElement pin) =>
        pin.ValueKind switch
        {
            JsonValueKind.String => !string.IsNullOrWhiteSpace(pin.GetString()),
            JsonValueKind.Number => pin.TryGetDouble(out var value) && double.IsFinite(value) && value >= 0,
            _ => false
        };

    private static BoardProfileValidationResult Failure(string error) =>
        new(null, new[] { error }, Array.Empty<string>());
}
