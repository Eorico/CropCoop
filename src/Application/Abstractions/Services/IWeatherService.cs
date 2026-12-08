using Domain.Crops.ValueObjects;

namespace Application.Abstractions.Services;

// Server-side weather. Same answer for everyone at the same moment; the client never sends it.
public interface IWeatherService
{
    WeatherReading ReadingAt(DateTime nowUtc);
}
