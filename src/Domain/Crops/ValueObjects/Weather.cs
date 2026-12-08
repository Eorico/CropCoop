namespace Domain.Crops.ValueObjects;

// Server-side weather for a UTC day. Rain waters crops; heat dries soil twice as fast.
public enum Weather
{
    Sunny = 0,
    Cloudy = 1,
    Rainy = 2,
    Hot = 3
}

// What the crop rules need to know about the weather right now.
public sealed record WeatherReading(Weather Today, DateTime? LastRainUtc)
{
    public static WeatherReading Clear(Weather today = Weather.Sunny) => new(today, null);
}
