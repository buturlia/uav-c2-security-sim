using Aeromonitoring.Application;
using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Tests;

public class MissionJsonSerializerTests
{
    private readonly MissionJsonSerializer serializer = new();

    [Fact]
    public void Serialize_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => serializer.Serialize(null!));
    }

    [Fact]
    public void Serialize_ProducesReadableJsonWithMissionFields()
    {
        Mission mission = CreateMission();

        string json = serializer.Serialize(mission);

        Assert.Contains("\"name\": \"Облёт ЛЭП\"", json);
        Assert.Contains("\"departureTime\": \"2026-12-20T09:30:00+03:00\"", json);
        Assert.Contains("\"priority\": \"High\"", json);
        Assert.Contains("\"points\"", json);
        Assert.Contains("\"altitude\": 50", json);
        Assert.DoesNotContain("\\u", json);
    }

    [Fact]
    public void RoundTrip_PreservesAllFields()
    {
        Mission mission = CreateMission();

        string json = serializer.Serialize(mission);
        Mission restored = serializer.Deserialize(json);

        Assert.Equal(mission.Name, restored.Name);
        Assert.Equal(mission.DepartureTime, restored.DepartureTime);
        Assert.Equal(mission.DepartureTime.Offset, restored.DepartureTime.Offset);
        Assert.Equal(mission.Priority, restored.Priority);
        Assert.Equal(mission.Points.Count, restored.Points.Count);

        for (int i = 0; i < mission.Points.Count; i++)
        {
            Assert.Equal(mission.Points[i].X, restored.Points[i].X);
            Assert.Equal(mission.Points[i].Y, restored.Points[i].Y);
            Assert.Equal(mission.Points[i].Altitude, restored.Points[i].Altitude);
        }
    }

    [Fact]
    public void Deserialize_WithoutPriority_DefaultsToNormal()
    {
        const string json = """
            {
              "name": "Без приоритета",
              "departureTime": "2026-12-20T09:30:00+03:00",
              "points": [
                { "x": 10, "y": 20, "altitude": 30 }
              ]
            }
            """;

        Mission mission = serializer.Deserialize(json);

        Assert.Equal(MissionPriority.Normal, mission.Priority);
        Assert.Single(mission.Points);
    }

    [Fact]
    public void Deserialize_CaseInsensitivePropertyNames_Works()
    {
        const string json = """
            {
              "Name": "Регистр",
              "DepartureTime": "2026-12-20T09:30:00+03:00",
              "Priority": "Low",
              "Points": [
                { "X": 1, "Y": 2, "Altitude": 3 }
              ]
            }
            """;

        Mission mission = serializer.Deserialize(json);

        Assert.Equal("Регистр", mission.Name);
        Assert.Equal(MissionPriority.Low, mission.Priority);
        Assert.Equal(1, mission.Points[0].X);
    }

    [Theory]
    [InlineData("", "пуст")]
    [InlineData("{", "Некорректный JSON")]
    [InlineData("null", "не содержит объект")]
    public void Deserialize_BrokenJson_ThrowsFormatException(string json, string expectedMessagePart)
    {
        var exception = Assert.Throws<MissionFormatException>(() => serializer.Deserialize(json));

        Assert.Contains(expectedMessagePart, exception.Message);
    }

    [Theory]
    [InlineData("""{"departureTime":"2026-12-20T09:30:00+03:00","points":[{"x":1,"y":2,"altitude":3}]}""", "название")]
    [InlineData("""{"name":"Тест","points":[{"x":1,"y":2,"altitude":3}]}""", "время вылета")]
    [InlineData("""{"name":"Тест","departureTime":"2026-12-20T09:30:00+03:00"}""", "хотя бы одна точка")]
    [InlineData("""{"name":"Тест","departureTime":"2026-12-20T09:30:00+03:00","points":[]}""", "хотя бы одна точка")]
    [InlineData("""{"name":"Тест","departureTime":"2026-12-20T09:30:00+03:00","points":[{"x":1,"y":2}]}""", "должна содержать")]
    [InlineData("""{"name":"Тест","departureTime":"2026-12-20T09:30:00+03:00","points":[null]}""", "не содержит координат")]
    [InlineData("""{"name":"Тест","departureTime":"2026-12-20T09:30:00+03:00","points":[{"x":1,"y":2,"altitude":-5}]}""", "отрицательной")]
    [InlineData("""{"name":"Тест","departureTime":"2026-12-20T09:30:00+03:00","priority":99,"points":[{"x":1,"y":2,"altitude":3}]}""", "неизвестный приоритет")]
    public void Deserialize_InvalidMissionData_ThrowsFormatException(string json, string expectedMessagePart)
    {
        var exception = Assert.Throws<MissionFormatException>(() => serializer.Deserialize(json));

        Assert.Contains(expectedMessagePart, exception.Message);
    }

    [Fact]
    public void Deserialize_InvalidPriorityName_ThrowsFormatException()
    {
        const string json = """
            {
              "name": "Тест",
              "departureTime": "2026-12-20T09:30:00+03:00",
              "priority": "Срочно",
              "points": [
                { "x": 1, "y": 2, "altitude": 3 }
              ]
            }
            """;

        Assert.Throws<MissionFormatException>(() => serializer.Deserialize(json));
    }

    private static Mission CreateMission()
    {
        var mission = new Mission(
            "Облёт ЛЭП",
            new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.FromHours(3)),
            MissionPriority.High);

        mission.AddPoint(new RoutePoint(60, 40, 50));
        mission.AddPoint(new RoutePoint(160.5, 40, 60));
        mission.AddPoint(new RoutePoint(260, 40, 50));

        return mission;
    }
}
