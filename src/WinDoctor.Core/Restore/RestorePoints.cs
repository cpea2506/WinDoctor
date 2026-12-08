using System.Text.Json;
using WinDoctor.Core.Platform;

namespace WinDoctor.Core.Restore;

/// <summary>
/// One System Restore point.
/// </summary>
/// <param name="Sequence">The restore point sequence number.</param>
/// <param name="Description">The description given when the point was created.</param>
/// <param name="CreatedLocal">When the point was created, in local time.</param>
/// <param name="Type">A readable name for the kind of restore point.</param>
public sealed record RestorePointInfo(int Sequence, string Description, DateTime CreatedLocal, string Type);

/// <summary>
/// How a restore point operation ended.
/// </summary>
public enum RestoreStatus
{
    /// <summary>
    /// The operation completed.
    /// </summary>
    Ok,

    /// <summary>
    /// The user declined the administrator prompt.
    /// </summary>
    Declined,

    /// <summary>
    /// The operation did not complete.
    /// </summary>
    Failed,
}

/// <summary>
/// The outcome of listing restore points. Made only through the factory methods.
/// </summary>
public sealed record RestoreReadResult
{
    private RestoreReadResult(RestoreStatus status, IReadOnlyList<RestorePointInfo> points, string message)
    {
        Status = status;
        Points = points;
        Message = message;
    }

    /// <summary>
    /// How the read ended.
    /// </summary>
    public RestoreStatus Status { get; }

    /// <summary>
    /// The restore points found, newest first; empty unless the read succeeded.
    /// </summary>
    public IReadOnlyList<RestorePointInfo> Points { get; }

    /// <summary>
    /// A message for the user; empty when the read succeeded.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Whether the read succeeded.
    /// </summary>
    public bool IsSuccess => Status == RestoreStatus.Ok;

    /// <summary>
    /// A successful result carrying the restore points.
    /// </summary>
    public static RestoreReadResult Read(IReadOnlyList<RestorePointInfo> points) => new(RestoreStatus.Ok, points, "");

    /// <summary>
    /// The result when the user declined the administrator prompt.
    /// </summary>
    public static RestoreReadResult Declined() =>
        new(RestoreStatus.Declined, [], "Administrator approval was declined, so nothing was read.");

    /// <summary>
    /// The result when the read did not complete.
    /// </summary>
    public static RestoreReadResult Failed(string message) => new(RestoreStatus.Failed, [], message);
}

/// <summary>
/// The outcome of creating a restore point. Made only through the factory methods.
/// </summary>
public sealed record RestoreCreateResult
{
    private RestoreCreateResult(RestoreStatus status, string message)
    {
        Status = status;
        Message = message;
    }

    /// <summary>
    /// How the creation ended.
    /// </summary>
    public RestoreStatus Status { get; }

    /// <summary>
    /// A message for the user about the outcome.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Whether the restore point was created.
    /// </summary>
    public bool IsSuccess => Status == RestoreStatus.Ok;

    /// <summary>
    /// The result when the restore point was created.
    /// </summary>
    public static RestoreCreateResult Created() => new(RestoreStatus.Ok, "Restore point created.");

    /// <summary>
    /// The result when the user declined the administrator prompt.
    /// </summary>
    public static RestoreCreateResult Declined() =>
        new(RestoreStatus.Declined, "Administrator approval was declined, so no restore point was made.");

    /// <summary>
    /// The result when the restore point was not created.
    /// </summary>
    public static RestoreCreateResult Failed(string message) => new(RestoreStatus.Failed, message);
}

/// <summary>
/// Lists and creates System Restore points. Windows restricts both to administrators, so each runs behind one UAC prompt.
/// </summary>
public static class RestorePoints
{
    /// <summary>
    /// Pure: parses the JSON written by Get-ComputerRestorePoint (one object or an array).
    /// </summary>
    public static IReadOnlyList<RestorePointInfo> ParseJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var list = new List<RestorePointInfo>();

        if (string.IsNullOrWhiteSpace(json))
        {
            return list;
        }

        try
        {
            using var doc = JsonDocument.Parse(json.TrimStart('﻿'));
            var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];

            foreach (var p in items)
            {
                if (!p.TryGetProperty("Created", out var c) || !DateTime.TryParse(c.GetString(), null, System.Globalization.DateTimeStyles.RoundtripKind, out var when))
                {
                    continue;
                }

                var seq = p.TryGetProperty("Sequence", out var s) && s.TryGetInt32(out var n) ? n : 0;
                var desc = p.TryGetProperty("Description", out var d) ? d.GetString() ?? "" : "";
                var type = p.TryGetProperty("Type", out var t) ? t.GetString() ?? "" : "";
                list.Add(new RestorePointInfo(seq, desc, when, TypeText(type)));
            }
        }
        catch
        {
        }

        return list.OrderByDescending(p => p.CreatedLocal).ToList();
    }

    /// <summary>
    /// Turns a Windows restore point type code into readable text.
    /// </summary>
    public static string TypeText(string type) => type switch
    {
        "APPLICATION_INSTALL" => "App install",
        "APPLICATION_UNINSTALL" => "App uninstall",
        "DEVICE_DRIVER_INSTALL" => "Driver install",
        "MODIFY_SETTINGS" => "Settings change",
        "CANCELLED_OPERATION" => "Cancelled operation",
        _ => type.Length > 0 ? type : "Restore point",
    };

    /// <summary>
    /// Lists the restore points, after one administrator prompt.
    /// </summary>
    public static async Task<RestoreReadResult> ReadAsync(CancellationToken ct = default)
    {
        var file = Path.Combine(Path.GetTempPath(), "windoctor-rp-" + Guid.NewGuid().ToString("N") + ".json");

        try
        {
            var script = "Get-ComputerRestorePoint | ForEach-Object { [pscustomobject]@{ Sequence=$_.SequenceNumber; Description=$_.Description; " +
                "Type=$_.RestorePointType.ToString(); Created=[Management.ManagementDateTimeConverter]::ToDateTime($_.CreationTime).ToString('o') } } | " +
                $"ConvertTo-Json -Compress | Out-File -LiteralPath {Elevation.Quote(file)} -Encoding utf8";
            var r = await Elevation.RunPowerShellAsync(script, ct).ConfigureAwait(false);

            if (r == Elevation.Result.Declined)
            {
                return RestoreReadResult.Declined();
            }

            if (r == Elevation.Result.Failed)
            {
                return RestoreReadResult.Failed("The read did not complete.");
            }
            // An empty or missing file means Windows has no restore points (or System Protection is off).
            var json = File.Exists(file) ? await File.ReadAllTextAsync(file, ct).ConfigureAwait(false) : "";

            return RestoreReadResult.Read(ParseJson(json));
        }
        finally
        {
            try
            {
                File.Delete(file);
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// Creates a restore point with the given description, after one administrator prompt.
    /// </summary>
    public static async Task<RestoreCreateResult> CreateAsync(RestorePointDescription description, CancellationToken ct = default)
    {

        var file = Path.Combine(Path.GetTempPath(), "windoctor-rpc-" + Guid.NewGuid().ToString("N") + ".txt");

        try
        {
            var script = $"& {{ try {{ Checkpoint-Computer -Description {Elevation.Quote(description.Value)} -RestorePointType MODIFY_SETTINGS -ErrorAction Stop; 'OK' }} " +
                $"catch {{ $_.Exception.Message }} }} | Out-File -LiteralPath {Elevation.Quote(file)} -Encoding utf8";
            var r = await Elevation.RunPowerShellAsync(script, ct).ConfigureAwait(false);

            if (r == Elevation.Result.Declined)
            {
                return RestoreCreateResult.Declined();
            }

            var text = File.Exists(file) ? (await File.ReadAllTextAsync(file, ct).ConfigureAwait(false)).Trim() : "";

            if (text == "OK")
            {
                return RestoreCreateResult.Created();
            }

            return RestoreCreateResult.Failed(text.Length > 0
                ? $"Windows did not create it: {text}"
                : "Windows did not confirm the restore point. System Protection may be off for the system drive.");
        }
        finally
        {
            try
            {
                File.Delete(file);
            }
            catch
            {
            }
        }
    }
}
