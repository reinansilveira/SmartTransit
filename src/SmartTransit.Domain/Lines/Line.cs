using System.Text.RegularExpressions;
using SmartTransit.Domain.Common;

namespace SmartTransit.Domain.Lines;

public partial class Line
{
    private readonly List<LineStop> _stops = [];

    public long Id { get; private set; }

    /// <summary>Número da linha que aparece no letreiro, ex.: "101".</summary>
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    /// <summary>Cor em hexadecimal sem "#", como no GTFS (route_color).</summary>
    public string? Color { get; private set; }

    public string? GtfsId { get; private set; }

    public IReadOnlyList<LineStop> Stops => _stops.OrderBy(s => s.Sequence).ToList();

    private Line() { }

    public Line(string code, string name, string? color = null, string? gtfsId = null)
    {
        Update(code, name, color);
        GtfsId = Guard.Optional(gtfsId, "GtfsId", 64);
    }

    public void Update(string code, string name, string? color)
    {
        Code = Guard.NotBlank(code, "Código da linha", 32);
        Name = Guard.NotBlank(name, "Nome da linha", 200);
        Color = NormalizeColor(color);
    }

    /// <summary>Substitui o itinerário inteiro, mantendo a ordem recebida.</summary>
    public void SetStops(IReadOnlyList<long> stopIds)
    {
        var duplicated = stopIds.GroupBy(id => id).FirstOrDefault(g => g.Count() > 1);
        if (duplicated is not null)
            throw new DomainException($"A parada {duplicated.Key} aparece mais de uma vez no itinerário.");

        Resequence(stopIds.ToList());
    }

    /// <summary>Insere uma parada no itinerário. Sem posição, vai para o final.</summary>
    public void AddStop(long stopId, int? position = null)
    {
        if (_stops.Any(s => s.StopId == stopId))
            throw new DomainException($"A parada {stopId} já faz parte da linha.");

        var ordered = Stops.Select(s => s.StopId).ToList();
        var index = position is null ? ordered.Count : Math.Clamp(position.Value - 1, 0, ordered.Count);
        ordered.Insert(index, stopId);
        Resequence(ordered);
    }

    public void RemoveStop(long stopId)
    {
        if (_stops.All(s => s.StopId != stopId))
            throw new DomainException($"A parada {stopId} não faz parte da linha.");

        Resequence(Stops.Select(s => s.StopId).Where(id => id != stopId).ToList());
    }

    public bool Serves(long stopId) => _stops.Any(s => s.StopId == stopId);

    // Reaproveita as instâncias existentes para o EF gerar UPDATE de sequência em vez de DELETE + INSERT.
    private void Resequence(List<long> orderedStopIds)
    {
        var byStop = _stops.ToDictionary(s => s.StopId);
        _stops.Clear();
        for (var i = 0; i < orderedStopIds.Count; i++)
        {
            var stopId = orderedStopIds[i];
            if (byStop.TryGetValue(stopId, out var existing))
            {
                existing.Sequence = i + 1;
                _stops.Add(existing);
            }
            else
            {
                _stops.Add(new LineStop(stopId, i + 1));
            }
        }
    }

    private static string? NormalizeColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
            return null;

        var hex = color.Trim().TrimStart('#').ToUpperInvariant();
        if (!HexColor().IsMatch(hex))
            throw new DomainException("Cor deve estar no formato hexadecimal RRGGBB.");
        return hex;
    }

    [GeneratedRegex("^[0-9A-F]{6}$")]
    private static partial Regex HexColor();
}
