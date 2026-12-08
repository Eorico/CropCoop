using Application.Abstractions.Services;
using Domain.Crops.ValueObjects;

namespace Infrastructure.Simulation;

// One weather per UTC day, the same for everyone and stable across restarts: it is a pure
// function of the date, so it never needs storing or a background job.
public sealed class DailyWeatherService : IWeatherService
{
    private const int RainLookbackDays = 7;

    public WeatherReading ReadingAt(DateTime nowUtc)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        var weather = For(today);
        if (weather == Weather.Rainy) return new WeatherReading(weather, nowUtc);

        // The soil remembers the most recent rain: it counts as watering at the end of that day.
        for (var back = 1; back <= RainLookbackDays; back++)
        {
            var day = today.AddDays(-back);
            if (For(day) == Weather.Rainy)
                return new WeatherReading(weather, day.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        }
        return new WeatherReading(weather, null);
    }

    // Rough mix: 40% sunny, 25% cloudy, 20% rainy, 15% hot.
    public static Weather For(DateOnly day)
    {
        var roll = (int)(Mix((uint)day.DayNumber) % 100);
        return roll < 40 ? Weather.Sunny
             : roll < 65 ? Weather.Cloudy
             : roll < 85 ? Weather.Rainy
             : Weather.Hot;
    }

    // Small integer hash (stable across processes, unlike string.GetHashCode).
    private static uint Mix(uint x)
    {
        x ^= x >> 16; x *= 0x7feb352d;
        x ^= x >> 15; x *= 0x846ca68b;
        x ^= x >> 16;
        return x;
    }
}
