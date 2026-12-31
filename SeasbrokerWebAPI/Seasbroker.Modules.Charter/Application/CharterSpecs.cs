using System.Globalization;
using System.Text.Json;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

/// <summary>One technical specification a vessel type can carry. Kind: number, bool, text or choice.</summary>
public record SpecField(string Key, string Label, string Kind, string? Unit = null, string[]? Options = null);

/// <summary>
/// The technical data the review asked for, per vessel type. The same catalog drives the owner form,
/// server-side validation and the marketplace filters, so adding a field is a one-line change here.
/// </summary>
public static class CharterSpecs
{
    private static SpecField N(string k, string l, string? u = null) => new(k, l, "number", u);
    private static SpecField B(string k, string l) => new(k, l, "bool");
    private static SpecField T(string k, string l) => new(k, l, "text");
    private static SpecField C(string k, string l, params string[] o) => new(k, l, "choice", null, o);

    private static readonly string[] Dp = ["None", "DP1", "DP2", "DP3"];

    private static readonly string[] PropellerTypes =
    [
        "Fixed pitch (FPP)", "Controllable pitch (CPP)", "Kort nozzle (ducted)", "ASD (azimuth stern drive)", "ATD (azimuth tractor drive)",
        "Voith Schneider (VSP)", "Z-drive", "Contra-rotating", "Water jet", "Other",
    ];

    private const double HpPerKw = 1.34102;

    public static readonly IReadOnlyDictionary<string, SpecField[]> ByType = new Dictionary<string, SpecField[]>
    {
        [CharterVesselTypes.SupplyBoat] =
        [
            N("clearDeckArea", "Clear deck area", "m²"), N("clearDeckLength", "Clear deck length", "m"), N("deckLoad", "Deck load capacity", "t/m²"),
            N("liquidMudCapacity", "Liquid mud tank capacity", "m³"), N("cementCapacity", "Cement tank capacity", "m³"),
            N("fuelOilCapacity", "Fuel oil (MGO) tank capacity", "m³"), N("freshWaterCapacity", "Fresh water tank capacity", "m³"),
            C("dpClass", "Dynamic positioning", Dp), B("fifi", "Fire-fighting (FiFi)"),
            N("powerKw", "Installed power", "kW"), N("powerHp", "Installed power", "hp"), N("berths", "Berths for personnel"),
            N("draft", "Draft", "m"), N("serviceSpeed", "Service speed", "kn"), N("fuelConsumption", "Fuel consumption", "t/day"),
        ],
        [CharterVesselTypes.Tugboat] =
        [
            N("bollardPull", "Bollard pull", "t"), N("powerHp", "Installed power", "hp"),
            N("mainEngines", "Number of main engines"), C("propellerType", "Propeller type", PropellerTypes),
            B("towingWinch", "Towing winch"), N("towWireLength", "Towing wire length", "m"), N("towWireDiameter", "Towing wire diameter", "mm"),
            B("fifi", "Fire-fighting system"), B("oceanTowingCert", "Ocean towing certificate"), N("draft", "Draft", "m"),
        ],
        [CharterVesselTypes.CrewBoat] =
        [
            N("passengerCapacity", "Certified passenger capacity"), N("serviceSpeed", "Service speed", "kn"), N("maxSpeed", "Maximum speed", "kn"),
            N("aftDeckArea", "Aft deck area", "m²"), T("transferSystem", "Personnel transfer system"),
            N("maxWaveHeight", "Maximum operating wave height", "m"), N("range", "Range", "nm"),
        ],
        [CharterVesselTypes.AccommodationBarge] =
        [
            N("berths", "Number of berths"), T("cabinTypes", "Cabin types"), B("messRoom", "Mess room"), B("clinic", "Clinic"),
            B("freshWaterPlant", "Fresh water plant"), B("sewageSystem", "Sewage system"), T("generators", "Generators"),
            B("crane", "Crane"), N("craneSwl", "Crane SWL", "t"), B("gangway", "Gangway"),
            C("stationKeeping", "Station-keeping system", "Anchor mooring", "DP"),
        ],
        [CharterVesselTypes.FlatTopBarge] =
        [
            N("length", "Length", "m"), N("breadth", "Breadth", "m"), N("depth", "Depth", "m"), N("deadweight", "Total deadweight", "t"),
            N("deckLoad", "Deck load capacity", "t/m²"), B("lashingPoints", "Lashing points"),
            N("lightDraft", "Light draft", "m"), N("loadedDraft", "Loaded draft", "m"), B("loadLineCert", "Load line certificate"),
            C("propulsion", "Propulsion", "Self-propelled", "Requires a tug"),
        ],
        [CharterVesselTypes.JackUp] =
        [
            N("legCount", "Number of legs"), N("legLength", "Leg length", "m"), N("maxWaterDepth", "Maximum operating water depth", "m"),
            N("deckLoad", "Deck load capacity", "t/m²"), N("craneSwl", "Crane SWL", "t"), N("jackingSpeed", "Jacking speed", "m/h"),
            N("pob", "Personnel on board (POB)"),
        ],
        [CharterVesselTypes.Ahts] =
        [
            N("bollardPull", "Bollard pull", "t"), N("winchCapacity", "Anchor-handling winch capacity", "t"), N("winchLinePull", "Winch line pull", "t"),
            N("wireLength", "Wire length", "m"), N("wireDiameter", "Wire diameter", "mm"), T("controlArms", "Control arms (shark jaws / towing pins)"),
            N("liquidTanks", "Liquid tanks capacity", "m³"), C("dpClass", "Dynamic positioning", Dp),
        ],
        [CharterVesselTypes.Multicat] =
        [
            N("craneSwl", "Crane SWL", "t"), N("craneOutreach", "Crane outreach", "m"), N("bollardPull", "Bollard pull", "t"),
            N("draft", "Shallow draft", "m"), N("deckArea", "Deck area", "m²"), B("spuds", "Spuds"),
        ],
        [CharterVesselTypes.CraneBarge] =
        [
            N("craneSwl", "Crane SWL", "t"), T("loadChart", "Crane SWL at each radius (load chart)"), N("liftingHeight", "Lifting height", "m"),
            C("craneType", "Crane type", "Fixed", "Revolving"), T("stability", "Barge stability during lifting"), T("mooringSystem", "Mooring system"),
        ],
        [CharterVesselTypes.Dsv] =
        [
            C("divingSystem", "Diving system", "Surface-supplied", "Saturation"), N("diverCount", "Number of divers"),
            B("decompressionChamber", "Decompression chamber"), B("rov", "ROV system"),
            C("dpClass", "Dynamic positioning", Dp), N("deckArea", "Deck area", "m²"),
        ],
        [CharterVesselTypes.BunkerBarge] =
        [
            N("capacity", "Capacity", "m³"), N("pumpingRate", "Pumping rate", "m³/h"), N("hoseConnections", "Number of hose connections"),
            T("hoseTypes", "Hose connection types"), B("petroleumCert", "Certificate for carrying petroleum products"),
        ],
    };

    public static SpecField[] For(string? type) => type is not null && ByType.TryGetValue(type, out var f) ? f : [];

    /// <summary>Parses stored specs; bad or missing JSON reads as empty.</summary>
    public static Dictionary<string, JsonElement> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>
    /// Stored specs for a vessel of this type. Tugs used to carry kW as well; the ones that only have kW
    /// keep their power, shown in hp.
    /// </summary>
    public static Dictionary<string, JsonElement> ForVessel(string? type, string? json)
    {
        var specs = Parse(json);
        if (type == CharterVesselTypes.Tugboat && specs.Remove("powerKw", out var kw)
            && !specs.ContainsKey("powerHp") && kw.ValueKind == JsonValueKind.Number)
            specs["powerHp"] = JsonSerializer.SerializeToElement(Math.Round(kw.GetDouble() * HpPerKw));
        return specs;
    }

    /// <summary>
    /// Validates user input against the type's fields and returns the normalized JSON. Unknown keys and
    /// blank values are dropped; wrong kinds are reported.
    /// </summary>
    public static string? Normalize(string type, IReadOnlyDictionary<string, JsonElement>? input, List<string> errors)
    {
        if (input is null || input.Count == 0) return null;
        var fields = For(type).ToDictionary(f => f.Key);
        var clean = new Dictionary<string, object>();

        foreach (var (key, el) in input)
        {
            if (!fields.TryGetValue(key, out var f)) continue;
            if (el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) continue;
            if (el.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(el.GetString())) continue;

            switch (f.Kind)
            {
                case "number":
                    var d = 0d;
                    var ok = el.ValueKind == JsonValueKind.Number ? el.TryGetDouble(out d)
                        : double.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out d);
                    if (!ok || d < 0 || double.IsInfinity(d)) errors.Add($"{f.Label} must be a positive number.");
                    else clean[key] = d;
                    break;
                case "bool":
                    if (el.ValueKind is JsonValueKind.True or JsonValueKind.False) clean[key] = el.GetBoolean();
                    else errors.Add($"{f.Label} must be yes or no.");
                    break;
                case "choice":
                    var c = el.ValueKind == JsonValueKind.String ? el.GetString() : null;
                    if (c is null || !f.Options!.Contains(c)) errors.Add($"{f.Label} must be one of: {string.Join(", ", f.Options!)}.");
                    else clean[key] = c;
                    break;
                default:
                    var t = el.ValueKind == JsonValueKind.String ? el.GetString()!.Trim() : el.ToString();
                    if (t.Length > 300) errors.Add($"{f.Label} is too long.");
                    else clean[key] = t;
                    break;
            }
        }

        return clean.Count == 0 ? null : JsonSerializer.Serialize(clean);
    }

    /// <summary>
    /// Marketplace spec filter: numbers mean "at least", yes/no means "equals", text/choice means "contains".
    /// A filter on a field the vessel's type doesn't have excludes the vessel.
    /// </summary>
    public static bool Matches(string? specsJson, string type, IReadOnlyDictionary<string, string> wanted)
    {
        if (wanted.Count == 0) return true;
        var specs = ForVessel(type, specsJson);
        var fields = For(type).ToDictionary(f => f.Key);

        foreach (var (key, want) in wanted)
        {
            if (!fields.TryGetValue(key, out var f)) return false;
            if (!specs.TryGetValue(key, out var have)) return false;

            switch (f.Kind)
            {
                case "number":
                    if (!double.TryParse(want, NumberStyles.Float, CultureInfo.InvariantCulture, out var min)
                        || have.ValueKind != JsonValueKind.Number || have.GetDouble() < min) return false;
                    break;
                case "bool":
                    if (have.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                        || have.GetBoolean() != string.Equals(want, "true", StringComparison.OrdinalIgnoreCase)) return false;
                    break;
                default:
                    if (have.ValueKind != JsonValueKind.String
                        || !have.GetString()!.Contains(want, StringComparison.OrdinalIgnoreCase)) return false;
                    break;
            }
        }

        return true;
    }
}
