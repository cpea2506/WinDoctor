using System.Text.Json;
using WinDoctor.Core.Platform;

namespace WinDoctor.Core.Restore;

public sealed record RestorePointInfo(int Sequence, string Description, DateTime CreatedLocal, string Type);

public enum RestoreStatus { Ok, Declined, Failed }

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

    public RestoreStatus Status { get; }

    public IReadOnlyList<RestorePointInfo> Points { get; }

    public string Message { get; }

    public bool IsSuccess => Status == RestoreStatus.Ok;

    public static RestoreReadResult Read(IReadOnlyList<RestorePointInfo> points) => new(RestoreStatus.Ok, points, "");

    public static RestoreReadResult Declined() =>
        new(RestoreStatus.Declined, [], "Administrator approval was declined, so nothing was read.");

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

    public RestoreStatus Status { get; }

    public string Message { get; }

    public bool IsSuccess => Status == RestoreStatus.Ok;

    public static RestoreCreateResult Created() => new(RestoreStatus.Ok, "Restore point created.");

    public static RestoreCreateResult Declined() =>
        new(RestoreStatus.Declined, "Administrator approval was declined, so no restore point was made.");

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

    public static string TypeText(string type) => type switch
    {
        "APPLICATION_INSTALL" => "App install",
        "APPLICATION_UNINSTALL" => "App uninstall",
        "DEVICE_DRIVER_INSTALL" => "Driver install",
        "MODIFY_SETTINGS" => "Settings change",
        "CANCELLED_OPERATION" => "Cancelled operation",
        _ => type.Length > 0 ? type : "Restore point",
    };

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
