using System.Text.Json;
using System.Text.Json.Serialization;

namespace StatStudio.Core.Data;

/// <summary>Serializable snapshot of a worksheet (the StatStudio .ssproj format).</summary>
public sealed class ProjectDto
{
    public string Name { get; set; } = "Worksheet 1";
    [JsonRequired]
    public List<ColumnDto> Columns { get; set; } = new();
}

public sealed class ColumnDto
{
    public string Name { get; set; } = "";
    public ColumnType Type { get; set; } = ColumnType.Numeric;
    [JsonRequired]
    public List<string?> Cells { get; set; } = new();
}

/// <summary>Reads/writes a worksheet as a JSON .ssproj project file.</summary>
public static class ProjectStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static void Save(Worksheet ws, string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        WorksheetIo.RequireDimensions(ws.RowCount, ws.ColumnCount);
        var dto = new ProjectDto { Name = ws.Name };
        if (string.IsNullOrWhiteSpace(ws.Name)) throw new InvalidDataException("Project name cannot be empty.");
        foreach (var c in ws.Columns)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(c.Name) || !Enum.IsDefined(c.Type))
                throw new InvalidDataException("Project contains an invalid column.");
            dto.Columns.Add(new ColumnDto { Name = c.Name, Type = c.Type, Cells = c.Cells.ToList() });
        }
        string temporaryPath = AtomicFile.CreateTemporaryPath(path);
        try
        {
            // Stream the document rather than materialising the whole indented JSON as one string,
            // which doubles peak memory and lands a large worksheet on the LOH.
            using (var stream = File.Create(temporaryPath))
                JsonSerializer.SerializeAsync(stream, dto, Options, cancellationToken).GetAwaiter().GetResult();
            cancellationToken.ThrowIfCancellationRequested();
            WorksheetIo.RequireFileSize(new FileInfo(temporaryPath).Length);
            AtomicFile.Commit(temporaryPath, path);
        }
        finally
        {
            AtomicFile.DeleteIfPresent(temporaryPath);
        }
    }

    public static Worksheet Load(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = File.OpenRead(path);
        WorksheetIo.RequireFileSize(stream.Length);
        var sourceEncoding = WorksheetIo.ReadEncoding(stream);
        using var utf8 = System.Text.Encoding.CreateTranscodingStream(stream, sourceEncoding,
            new System.Text.UTF8Encoding(false, true), leaveOpen: true);
        var dto = JsonSerializer.DeserializeAsync<ProjectDto>(utf8, Options, cancellationToken)
                      .AsTask().GetAwaiter().GetResult()
                  ?? throw new InvalidDataException("Project root cannot be null.");
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidDataException("Project name cannot be empty.");
        if (dto.Columns is null)
            throw new InvalidDataException("Project columns cannot be null.");

        var ws = new Worksheet { Name = dto.Name };
        foreach (var cd in dto.Columns)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (cd is null || string.IsNullOrWhiteSpace(cd.Name) || cd.Cells is null || !Enum.IsDefined(cd.Type))
                throw new InvalidDataException("Project contains an invalid column.");
            WorksheetIo.RequireDimensions(cd.Cells.Count, dto.Columns.Count);
            var col = ws.AddColumn(cd.Name, cd.Type);
            for (int i = 0; i < cd.Cells.Count; i++)
            {
                if (i % 4096 == 0) cancellationToken.ThrowIfCancellationRequested();
                col.Add(cd.Cells[i]);
            }
        }
        return ws;
    }
}
