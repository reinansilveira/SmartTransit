using System.Text;

namespace SmartTransit.Application.Gtfs;

/// <summary>Linha de um arquivo GTFS com acesso às colunas pelo nome do cabeçalho.</summary>
public sealed class GtfsRow(IReadOnlyDictionary<string, int> columns, IReadOnlyList<string> values)
{
    public string? this[string column] =>
        columns.TryGetValue(column, out var index) && index < values.Count && values[index].Length > 0
            ? values[index]
            : null;
}

/// <summary>
/// Leitor CSV no padrão RFC 4180 usado pelo GTFS: aspas, vírgulas e quebras de linha dentro de aspas, BOM e CRLF.
/// Lê em streaming porque o stop_times.txt de uma capital passa de um milhão de linhas.
/// </summary>
public static class GtfsCsvReader
{
    public static IEnumerable<GtfsRow> Read(TextReader reader)
    {
        var header = ReadRecord(reader);
        if (header is null)
            yield break;

        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < header.Count; i++)
            columns.TryAdd(header[i].Trim().TrimStart('﻿'), i);

        while (ReadRecord(reader) is { } record)
        {
            if (record is [""])
                continue; // linha em branco
            yield return new GtfsRow(columns, record);
        }
    }

    private static List<string>? ReadRecord(TextReader reader)
    {
        var next = reader.Peek();
        if (next == -1)
            return null;

        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        while (true)
        {
            var c = reader.Read();
            if (c == -1)
            {
                fields.Add(field.ToString());
                return fields;
            }

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (reader.Peek() == '"')
                    {
                        reader.Read();
                        field.Append('"');
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append((char)c);
                }
                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    if (reader.Peek() == '\n')
                        reader.Read();
                    fields.Add(field.ToString());
                    return fields;
                case '\n':
                    fields.Add(field.ToString());
                    return fields;
                default:
                    field.Append((char)c);
                    break;
            }
        }
    }
}
