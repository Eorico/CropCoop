namespace Domain.Crops.ValueObjects;

// Worked out from the last watering (or rain), never stored.
public enum SoilMoisture
{
    Wet = 0,
    Moist = 1,
    Dry = 2,
    Wilting = 3
}
