using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Infrastructure;

public class MissionJsonSerializer : IMissionSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public string Serialize(Mission mission)
    {
        if (mission is null)
            throw new ArgumentNullException(nameof(mission));

        var dto = new MissionDto
        {
            Name = mission.Name,
            DepartureTime = mission.DepartureTime,
            Priority = mission.Priority,
            Points = mission.Points
                .Select(point => new RoutePointDto
                {
                    X = point.X,
                    Y = point.Y,
                    Altitude = point.Altitude
                })
                .ToList()
        };

        return JsonSerializer.Serialize(dto, Options);
    }

    public Mission Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new MissionFormatException("Файл задания пуст");

        MissionDto? dto;

        try
        {
            dto = JsonSerializer.Deserialize<MissionDto>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new MissionFormatException($"Некорректный JSON задания: {ex.Message}", ex);
        }

        if (dto is null)
            throw new MissionFormatException("Файл задания не содержит объект задания");

        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new MissionFormatException("В файле не указано название задания");

        if (dto.DepartureTime is null || dto.DepartureTime == default(DateTimeOffset))
            throw new MissionFormatException("В файле не указано время вылета задания");

        MissionPriority priority = dto.Priority ?? MissionPriority.Normal;

        if (!Enum.IsDefined(priority))
            throw new MissionFormatException("В файле указан неизвестный приоритет задания");

        if (dto.Points is null || dto.Points.Count == 0)
            throw new MissionFormatException("В задании должна быть хотя бы одна точка маршрута");

        var mission = new Mission(dto.Name, dto.DepartureTime.Value, priority);

        for (int i = 0; i < dto.Points.Count; i++)
        {
            RoutePointDto? point = dto.Points[i];
            int number = i + 1;

            if (point is null)
                throw new MissionFormatException($"Точка {number} не содержит координат");

            if (point.X is null || point.Y is null || point.Altitude is null)
                throw new MissionFormatException($"Точка {number} должна содержать x, y и altitude");

            double x = point.X.Value;
            double y = point.Y.Value;
            double altitude = point.Altitude.Value;

            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(altitude))
                throw new MissionFormatException($"Точка {number} содержит недопустимые координаты");

            if (altitude < 0)
                throw new MissionFormatException($"Точка {number}: высота не может быть отрицательной");

            mission.AddPoint(new RoutePoint(x, y, altitude));
        }

        return mission;
    }

    private sealed class MissionDto
    {
        public string? Name { get; set; }
        public DateTimeOffset? DepartureTime { get; set; }
        public MissionPriority? Priority { get; set; }
        public List<RoutePointDto>? Points { get; set; }
    }

    private sealed class RoutePointDto
    {
        public double? X { get; set; }
        public double? Y { get; set; }
        public double? Altitude { get; set; }
    }
}
